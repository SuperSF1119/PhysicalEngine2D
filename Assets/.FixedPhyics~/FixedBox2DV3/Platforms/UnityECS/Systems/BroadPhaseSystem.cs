using Box2DSharp.Common;
using Unity.Collections;
using Unity.Entities;
using Unity.Jobs;

namespace FixedBox2DV3.Integration.ECS
{
    [UpdateInGroup(typeof(EcsPhysicsSystemGroup))]
    [UpdateAfter(typeof(EcsAABBSyncSystem))]
    public partial struct EcsBroadPhaseSystem : ISystem
    {
        EntityQuery _poolQuery;
        EntityQuery _nativePhysicsQuery;
        bool _initialized;

        ComponentLookup<ShapeSlotMeta> _shapeMetaLookup;
        ComponentLookup<ShapeAABBData> _shapeAabbLookup;
        ComponentLookup<ShapeFilterData> _shapeFilterLookup;
        ComponentLookup<ShapeProperties> _shapePropsLookup;
        ComponentLookup<ShapeEventFlags> _shapeEventFlagsLookup;
        ComponentLookup<PhysicsSlotMeta> _bodyMetaLookup;

        public void OnCreate(ref SystemState state)
        {
            _poolQuery = state.GetEntityQuery(ComponentType.ReadOnly<PhysicsPoolManagerSingleton>());
            _nativePhysicsQuery = state.GetEntityQuery(ComponentType.ReadWrite<NativePhysicsState>());

            _shapeMetaLookup = state.GetComponentLookup<ShapeSlotMeta>(true);
            _shapeAabbLookup = state.GetComponentLookup<ShapeAABBData>(true);
            _shapeFilterLookup = state.GetComponentLookup<ShapeFilterData>(true);
            _shapePropsLookup = state.GetComponentLookup<ShapeProperties>(true);
            _shapeEventFlagsLookup = state.GetComponentLookup<ShapeEventFlags>(true);
            _bodyMetaLookup = state.GetComponentLookup<PhysicsSlotMeta>(true);

            state.RequireForUpdate<PhysicsPoolManagerSingleton>();
        }

        public void OnUpdate(ref SystemState state)
        {
            if (_poolQuery.IsEmpty || _nativePhysicsQuery.IsEmpty) return;

            var poolSingleton = state.EntityManager.GetComponentObject<PhysicsPoolManagerSingleton>(
                _poolQuery.GetSingletonEntity());
            if (!poolSingleton.IsInitialized) return;

            var nativePhysics = state.EntityManager.GetComponentObject<NativePhysicsState>(
                _nativePhysicsQuery.GetSingletonEntity());
            if (!nativePhysics.IsCreated) return;

            _shapeMetaLookup.Update(ref state);
            _shapeAabbLookup.Update(ref state);
            _shapeFilterLookup.Update(ref state);
            _shapePropsLookup.Update(ref state);
            _shapeEventFlagsLookup.Update(ref state);
            _bodyMetaLookup.Update(ref state);

            ref var pool = ref poolSingleton.Pool;
            ref var bp = ref nativePhysics.BroadPhase;

            if (!_initialized)
            {
                RegisterAllShapes(ref pool, ref bp, state.EntityManager);
                _initialized = true;
            }

            RunBroadPhaseJobs(ref pool, ref bp, ref state);
        }

        void RunBroadPhaseJobs(ref PhysicsPoolManager pool, ref NativeBroadPhase bp, ref SystemState state)
        {
            int shapeCapacity = pool.ShapeCapacity;

            // ---- Phase 1A: Parallel collect moves ----
            var moveCommands = new NativeList<MoveCommand>(shapeCapacity, Allocator.TempJob);
            var collectHandle = new CollectMovesJob
            {
                ShapeEntities = pool.ShapeEntities,
                MetaLookup = _shapeMetaLookup,
                AabbLookup = _shapeAabbLookup,
                MoveCommands = moveCommands.AsParallelWriter()
            }.Schedule(shapeCapacity, 128);

            // ---- Phase 1B: Sequential apply moves + prepare moved proxy data ----
            var movedProxies = new NativeList<MovedProxyData>(shapeCapacity, Allocator.TempJob);

            var applyHandle = new ApplyMovesAndPrepareJob
            {
                MoveCommands = moveCommands,
                MovedProxies = movedProxies,
                StaticTree = bp.StaticTree,
                KinematicTree = bp.KinematicTree,
                DynamicTree = bp.DynamicTree,
                MoveArray = bp.MoveArray,
                MoveSet = bp.MoveSet
            }.Schedule(collectHandle);

            // Must complete here: we need movedProxies.Length for subsequent allocations,
            // and NativeMortonGrid pointer for the grid job.
            applyHandle.Complete();

            int moveCount = movedProxies.Length;
            if (moveCount == 0)
            {
                moveCommands.Dispose();
                movedProxies.Dispose();
                return;
            }

            // ---- Phase 2: Parallel grid span computation ----
            var gridUpdates = new NativeArray<GridUpdateOutput>(moveCount, Allocator.TempJob);
            var hasUpdate = new NativeArray<byte>(moveCount, Allocator.TempJob);

            new ComputeGridSpansJob
            {
                MovedProxies = movedProxies.AsArray(),
                SpanCacheSnapshot = bp.TemporalGrid.SpanCacheAsArray(),
                CellSizeRaw = bp.TemporalGrid.CellSizeRaw,
                MaxCellsPerShape = bp.TemporalGrid.MaxCellsPerShape,
                Updates = gridUpdates,
                HasUpdate = hasUpdate
            }.Schedule(moveCount, 64).Complete();

            // ---- Phase 3: Apply grid updates + finalize (sequential, main thread) ----
            // Grid mutation cannot go through a Burst Job easily due to managed-class pointer
            // constraints. Grid finalize is sequential anyway; the heavy parallel work was Phase 2.
            bp.TemporalGrid.BeginFrame();
            var compactUpdates = new NativeList<GridUpdateOutput>(moveCount, Allocator.Temp);
            for (int i = 0; i < moveCount; i++)
            {
                if (hasUpdate[i] != 0)
                    compactUpdates.Add(gridUpdates[i]);
            }
            if (compactUpdates.Length > 0)
                bp.TemporalGrid.ApplyPrecomputedUpdates(compactUpdates.AsArray(), compactUpdates.Length);
            bp.TemporalGrid.FinalizeFrame();
            compactUpdates.Dispose();

            int touchedCellCount = bp.TemporalGrid.TouchedCellCount;
            bool hasLargeProxies = bp.TemporalGrid.LargeProxyCount > 0;

            // ---- Phase 5A + 5B: Parallel cell candidates + tree queries ----
            NativeStream cellStream;
            NativeStream treeStream;
            JobHandle cellHandle = default;
            JobHandle treeHandle = default;

            if (touchedCellCount > 0)
            {
                cellStream = new NativeStream(touchedCellCount, Allocator.TempJob);
                cellHandle = new CellCandidateJob
                {
                    BaseRefs = bp.TemporalGrid.BaseRefsAsArray(),
                    CellRanges = bp.TemporalGrid.CellRangesAsArray(),
                    TouchedCellIndices = bp.TemporalGrid.TouchedIndicesAsArray(),
                    CellAdjacency8 = bp.TemporalGrid.AdjacencyAsArray(),
                    SparsePairwiseThreshold = bp.CellMicroBvh.SparsePairwiseThreshold,
                    LeafSize = bp.CellMicroBvh.LeafSize,
                    CandidateWriter = cellStream.AsWriter()
                }.Schedule(touchedCellCount, 1);
            }
            else
            {
                cellStream = new NativeStream(1, Allocator.TempJob);
            }

            if (moveCount > 0)
            {
                treeStream = new NativeStream(moveCount, Allocator.TempJob);
                treeHandle = new TreeQueryJob
                {
                    StaticTree = bp.StaticTree,
                    KinematicTree = bp.KinematicTree,
                    DynamicTree = bp.DynamicTree,
                    MovedProxies = movedProxies.AsArray(),
                    LargeProxySet = bp.TemporalGrid.LargeProxySetRef,
                    HasLargeProxies = hasLargeProxies,
                    PairWriter = treeStream.AsWriter()
                }.Schedule(moveCount, 1);
            }
            else
            {
                treeStream = new NativeStream(1, Allocator.TempJob);
            }

            // ---- Phase 6: Merge + dedup ----
            var mergeDepend = JobHandle.CombineDependencies(cellHandle, treeHandle);
            var newPairs = new NativeList<ShapePair>(64, Allocator.TempJob);

            var mergeHandle = new MergeDedupJob
            {
                CellStream = cellStream,
                TreeStream = treeStream,
                ExistingPairSet = bp.ExistingPairSet,
                NewPairs = newPairs
            }.Schedule(mergeDepend);

            mergeHandle.Complete();

            // ---- Phase 7 prefilter: Parallel validity check ----
            if (newPairs.Length > 0)
            {
                var validMask = new NativeArray<byte>(newPairs.Length, Allocator.TempJob);

                new PrefilterPairsJob
                {
                    RawPairs = newPairs.AsArray(),
                    ShapeEntities = pool.ShapeEntities,
                    BodyEntities = pool.BodyEntities,
                    ShapeMetaLookup = _shapeMetaLookup,
                    FilterLookup = _shapeFilterLookup,
                    PropsLookup = _shapePropsLookup,
                    EventFlagsLookup = _shapeEventFlagsLookup,
                    BodyMetaLookup = _bodyMetaLookup,
                    ShapeCapacity = pool.ShapeCapacity,
                    BodyCapacity = pool.BodyCapacity,
                    ValidMask = validMask
                }.Schedule(newPairs.Length, 32).Complete();

                // Phase 7: Create contacts on main thread (EntityManager required)
                CreateContactsForValidPairs(ref pool, ref bp, newPairs, validMask, state.EntityManager);
                validMask.Dispose();
            }

            // Clear move buffers
            bp.ClearMoveBuffers();

            // Dispose temporaries
            moveCommands.Dispose();
            movedProxies.Dispose();
            gridUpdates.Dispose();
            hasUpdate.Dispose();
            cellStream.Dispose();
            treeStream.Dispose();
            newPairs.Dispose();
        }

        static void RegisterAllShapes(ref PhysicsPoolManager pool, ref NativeBroadPhase bp, EntityManager em)
        {
            for (int i = 0; i < pool.ShapeCapacity; i++)
            {
                var shapeEntity = pool.ShapeEntities[i];
                var meta = em.GetComponentData<ShapeSlotMeta>(shapeEntity);
                if (meta.IsActive == 0) continue;

                var aabbData = em.GetComponentData<ShapeAABBData>(shapeEntity);
                var filterData = em.GetComponentData<ShapeFilterData>(shapeEntity);
                var props = em.GetComponentData<ShapeProperties>(shapeEntity);

                int bodySlot = props.OwnerBodySlot;
                if (bodySlot < 0 || bodySlot >= pool.BodyCapacity) continue;

                var bodyMeta = em.GetComponentData<PhysicsSlotMeta>(pool.BodyEntities[bodySlot]);
                var bodyType = (BodyType)bodyMeta.BodyType;

                int proxyKey = bp.CreateProxy(bodyType, aabbData.FatAABB, filterData.CategoryBits, i);
                meta.ProxyKey = proxyKey;
                em.SetComponentData(shapeEntity, meta);
            }
        }

        static void CreateContactsForValidPairs(
            ref PhysicsPoolManager pool, ref NativeBroadPhase bp,
            NativeList<ShapePair> pairs, NativeArray<byte> validMask, EntityManager em)
        {
            for (int i = 0; i < pairs.Length; i++)
            {
                if (validMask[i] == 0) continue;

                int slotA = pairs[i].ShapeSlotA;
                int slotB = pairs[i].ShapeSlotB;

                var eA = pool.ShapeEntities[slotA];
                var eB = pool.ShapeEntities[slotB];

                var propsA = em.GetComponentData<ShapeProperties>(eA);
                var propsB = em.GetComponentData<ShapeProperties>(eB);
                int bodySlotA = propsA.OwnerBodySlot;
                int bodySlotB = propsB.OwnerBodySlot;

                int contactSlot = pool.ContactIdPool.AllocId();
                if (contactSlot >= pool.ContactCapacity)
                {
                    pool.ContactIdPool.FreeId(contactSlot);
                    continue;
                }

                var contactEntity = pool.ContactEntities[contactSlot];
                var flagsA = em.GetComponentData<ShapeEventFlags>(eA);
                var flagsB = em.GetComponentData<ShapeEventFlags>(eB);

                em.SetComponentData(contactEntity, new ContactSlotMeta
                {
                    SlotIndex = contactSlot,
                    IsActive = 1,
                    IsMarked = 0,
                    SetIndex = 0,
                    ColorIndex = -1
                });

                em.SetComponentData(contactEntity, new ContactPairData
                {
                    BodySlotA = bodySlotA,
                    BodySlotB = bodySlotB,
                    ShapeSlotA = slotA,
                    ShapeSlotB = slotB,
                    BodySimIndexA = -1,
                    BodySimIndexB = -1
                });

                em.SetComponentData(contactEntity, new ContactManifoldData { Manifold = default });
                em.SetComponentData(contactEntity, new ContactCacheData { Cache = default });

                ContactSimFlags simFlags = 0;
                if (flagsA.EnableHitEvents != 0 || flagsB.EnableHitEvents != 0)
                    simFlags |= ContactSimFlags.EnableHitEvent;
                if (flagsA.EnablePreSolveEvents != 0 || flagsB.EnablePreSolveEvents != 0)
                    simFlags |= ContactSimFlags.EnablePreSolveEvents;

                FP friction = MixFriction(propsA.Friction, propsB.Friction);
                FP restitution = MixRestitution(propsA.Restitution, propsB.Restitution);

                em.SetComponentData(contactEntity, new ContactSolverData
                {
                    Friction = friction,
                    Restitution = restitution,
                    SimFlags = simFlags
                });

                em.SetComponentData(contactEntity, new ContactEdgesData());
                em.SetComponentData(contactEntity, new ContactIslandData
                {
                    IslandId = Core.NullIndex,
                    IslandPrev = Core.NullIndex,
                    IslandNext = Core.NullIndex
                });

                bp.AddExistingPair(slotA, slotB);
            }
        }

        static FP MixFriction(FP a, FP b) => FP.Sqrt(a * b);
        static FP MixRestitution(FP a, FP b) => a > b ? a : b;
    }
}
