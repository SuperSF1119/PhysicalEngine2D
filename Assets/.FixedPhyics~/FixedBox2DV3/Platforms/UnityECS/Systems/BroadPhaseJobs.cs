using Box2DSharp.Common;
using Unity.Burst;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Entities;
using Unity.Jobs;

namespace FixedBox2DV3.Integration.ECS
{
    // ========================================================================
    // Phase 1A: Parallel collect of shapes that need MoveProxy
    // ========================================================================

    [BurstCompile]
    struct CollectMovesJob : IJobParallelFor
    {
        [ReadOnly] public NativeArray<Entity> ShapeEntities;
        [ReadOnly] public ComponentLookup<ShapeSlotMeta> MetaLookup;
        [ReadOnly] public ComponentLookup<ShapeAABBData> AabbLookup;

        public NativeList<MoveCommand>.ParallelWriter MoveCommands;

        public void Execute(int i)
        {
            Entity entity = ShapeEntities[i];
            var meta = MetaLookup[entity];
            if (meta.IsActive == 0 || meta.ProxyKey == -1) return;

            var aabb = AabbLookup[entity];
            MoveCommands.AddNoResize(new MoveCommand
            {
                ProxyKey = meta.ProxyKey,
                FatAABB = aabb.FatAABB
            });
        }
    }

    // ========================================================================
    // Phase 1B: Sequential apply of MoveProxy (tree mutation, not parallelizable)
    // ========================================================================

    [BurstCompile]
    struct ApplyMovesAndPrepareJob : IJob
    {
        public NativeList<MoveCommand> MoveCommands;
        public NativeList<MovedProxyData> MovedProxies;

        public NativeDynamicTree StaticTree;
        public NativeDynamicTree KinematicTree;
        public NativeDynamicTree DynamicTree;

        public NativeList<int> MoveArray;
        public NativeHashSet<int> MoveSet;

        public void Execute()
        {
            for (int i = 0; i < MoveCommands.Length; i++)
            {
                var cmd = MoveCommands[i];
                BodyType type = NativeBroadPhase.DecodeBodyType(cmd.ProxyKey);
                int proxyId = NativeBroadPhase.DecodeProxyId(cmd.ProxyKey);

                bool moved;
                switch (type)
                {
                    case BodyType.StaticBody:
                        moved = StaticTree.MoveProxy(proxyId, cmd.FatAABB);
                        break;
                    case BodyType.KinematicBody:
                        moved = KinematicTree.MoveProxy(proxyId, cmd.FatAABB);
                        break;
                    default:
                        moved = DynamicTree.MoveProxy(proxyId, cmd.FatAABB);
                        break;
                }

                if (moved)
                {
                    if (MoveSet.Add(cmd.ProxyKey))
                        MoveArray.Add(cmd.ProxyKey);
                }
            }

            MovedProxies.Clear();
            for (int m = 0; m < MoveArray.Length; m++)
            {
                int proxyKey = MoveArray[m];
                if (!MoveSet.Contains(proxyKey)) continue;

                BodyType movedType = NativeBroadPhase.DecodeBodyType(proxyKey);
                int pid = NativeBroadPhase.DecodeProxyId(proxyKey);
                AABB fatAabb;
                int shapeSlot;

                switch (movedType)
                {
                    case BodyType.StaticBody:
                        fatAabb = StaticTree.GetAABB(pid);
                        shapeSlot = StaticTree.GetUserData(pid);
                        break;
                    case BodyType.KinematicBody:
                        fatAabb = KinematicTree.GetAABB(pid);
                        shapeSlot = KinematicTree.GetUserData(pid);
                        break;
                    default:
                        fatAabb = DynamicTree.GetAABB(pid);
                        shapeSlot = DynamicTree.GetUserData(pid);
                        break;
                }

                MovedProxies.Add(new MovedProxyData
                {
                    ProxyKey = proxyKey,
                    FatAabb = fatAabb,
                    ShapeSlot = shapeSlot,
                    MovedType = movedType
                });
            }
        }
    }

    // ========================================================================
    // Phase 2: Parallel grid span computation
    // ========================================================================

    [BurstCompile]
    struct ComputeGridSpansJob : IJobParallelFor
    {
        [ReadOnly] public NativeArray<MovedProxyData> MovedProxies;
        [ReadOnly] public NativeArray<NativeMortonGrid.ProxyGridSpanCache> SpanCacheSnapshot;
        public long CellSizeRaw;
        public int MaxCellsPerShape;

        public NativeArray<GridUpdateOutput> Updates;
        public NativeArray<byte> HasUpdate;

        public void Execute(int m)
        {
            var proxy = MovedProxies[m];
            if (proxy.MovedType == BodyType.StaticBody)
            {
                HasUpdate[m] = 0;
                return;
            }

            int shapeSlot = proxy.ShapeSlot;
            if (shapeSlot < 0 || shapeSlot >= SpanCacheSnapshot.Length)
            {
                HasUpdate[m] = 0;
                return;
            }

            bool valid = NativeMortonGrid.ComputeSpanStatic(
                in proxy.FatAabb, CellSizeRaw, out var newSpan, out int cellCount);
            if (!valid)
            {
                HasUpdate[m] = 0;
                return;
            }

            bool newIsLarge = cellCount > MaxCellsPerShape;
            newSpan.IsValid = 1;
            newSpan.IsLarge = (byte)(newIsLarge ? 1 : 0);

            var oldSpan = SpanCacheSnapshot[shapeSlot];
            bool oldValid = oldSpan.IsValid != 0;
            bool oldLarge = oldSpan.IsLarge != 0;

            bool spanChanged = !oldValid ||
                               !NativeMortonGrid.SpanEqualsStatic(in oldSpan, in newSpan) ||
                               oldLarge != newIsLarge;

            Updates[m] = new GridUpdateOutput
            {
                ShapeSlot = shapeSlot,
                ProxyKey = proxy.ProxyKey,
                FatAabb = proxy.FatAabb,
                NewSpan = newSpan,
                OldSpan = oldSpan,
                OldWasValid = oldSpan.IsValid,
                OldWasLarge = oldSpan.IsLarge,
                NewIsLarge = (byte)(newIsLarge ? 1 : 0),
                SpanChanged = (byte)(spanChanged ? 1 : 0)
            };
            HasUpdate[m] = 1;
        }
    }

    // ========================================================================
    // Phase 5A: Parallel cell candidate pair generation
    // ========================================================================

    [BurstCompile]
    struct CellCandidateJob : IJobParallelFor
    {
        [ReadOnly] public NativeArray<NativeMortonGrid.MortonCellRef> BaseRefs;
        [ReadOnly] public NativeArray<NativeMortonGrid.MortonCellRange> CellRanges;
        [ReadOnly] public NativeArray<int> TouchedCellIndices;
        [ReadOnly] public NativeArray<int> CellAdjacency8;
        public int SparsePairwiseThreshold;
        public int LeafSize;

        public NativeStream.Writer CandidateWriter;

        static readonly int FwdNeighbor0 = 4;
        static readonly int FwdNeighbor1 = 5;
        static readonly int FwdNeighbor2 = 6;
        static readonly int FwdNeighbor3 = 7;

        public void Execute(int t)
        {
            CandidateWriter.BeginForEachIndex(t);

            int rangeIndex = TouchedCellIndices[t];
            var rangeA = CellRanges[rangeIndex];

            if (rangeA.Count > SparsePairwiseThreshold)
                BuildMicroBvhPairs(in rangeA);
            else
                BuildPairwisePairs(in rangeA);

            EmitCrossCellPairs(t, in rangeA, FwdNeighbor0);
            EmitCrossCellPairs(t, in rangeA, FwdNeighbor1);
            EmitCrossCellPairs(t, in rangeA, FwdNeighbor2);
            EmitCrossCellPairs(t, in rangeA, FwdNeighbor3);

            CandidateWriter.EndForEachIndex();
        }

        void EmitCrossCellPairs(int touchedIndex, in NativeMortonGrid.MortonCellRange rangeA, int neighborOffset)
        {
            int adjIdx = touchedIndex * 8 + neighborOffset;
            if (adjIdx < 0 || adjIdx >= CellAdjacency8.Length) return;
            int neighborCellIndex = CellAdjacency8[adjIdx];
            if (neighborCellIndex == Core.NullIndex) return;

            var rangeB = CellRanges[neighborCellIndex];
            for (int i = 0; i < rangeA.Count; i++)
            {
                var a = BaseRefs[rangeA.Start + i];
                for (int j = 0; j < rangeB.Count; j++)
                {
                    var b = BaseRefs[rangeB.Start + j];
                    if (a.ShapeSlot == b.ShapeSlot) continue;
                    if (!AABB.Overlaps(a.FatAabb, b.FatAabb)) continue;
                    CandidateWriter.Write(new ShapePair(a.ShapeSlot, b.ShapeSlot));
                }
            }
        }

        void BuildPairwisePairs(in NativeMortonGrid.MortonCellRange range)
        {
            for (int i = 0; i < range.Count; i++)
            {
                var a = BaseRefs[range.Start + i];
                for (int j = i + 1; j < range.Count; j++)
                {
                    var b = BaseRefs[range.Start + j];
                    if (a.ShapeSlot == b.ShapeSlot) continue;
                    if (!AABB.Overlaps(a.FatAabb, b.FatAabb)) continue;
                    CandidateWriter.Write(new ShapePair(a.ShapeSlot, b.ShapeSlot));
                }
            }
        }

        void BuildMicroBvhPairs(in NativeMortonGrid.MortonCellRange range)
        {
            var outPairs = new NativeList<ShapePair>(range.Count * 2, Allocator.Temp);
            NativeCellMicroBvh.BuildCellPairsStatic(in range, BaseRefs, LeafSize, ref outPairs);
            for (int i = 0; i < outPairs.Length; i++)
                CandidateWriter.Write(outPairs[i]);
            outPairs.Dispose();
        }
    }

    // ========================================================================
    // Phase 5B: Parallel tree queries (static/large proxy interactions)
    // ========================================================================

    [BurstCompile]
    struct TreeQueryJob : IJobParallelFor
    {
        [NativeDisableContainerSafetyRestriction]
        public NativeDynamicTree StaticTree;
        [NativeDisableContainerSafetyRestriction]
        public NativeDynamicTree KinematicTree;
        [NativeDisableContainerSafetyRestriction]
        public NativeDynamicTree DynamicTree;
        [ReadOnly] public NativeArray<MovedProxyData> MovedProxies;
        [ReadOnly] public NativeHashSet<int> LargeProxySet;
        public bool HasLargeProxies;

        public NativeStream.Writer PairWriter;

        public void Execute(int m)
        {
            PairWriter.BeginForEachIndex(m);

            var proxy = MovedProxies[m];
            BodyType movedType = proxy.MovedType;
            AABB fatAabb = proxy.FatAabb;
            int movedShapeSlot = proxy.ShapeSlot;
            bool movedIsLarge = LargeProxySet.Contains(proxy.ProxyKey);

            var queryResults = new NativeList<int>(64, Allocator.Temp);

            if (movedType != BodyType.StaticBody)
            {
                QueryTreeForPairs(
                    ref StaticTree, BodyType.StaticBody,
                    fatAabb, movedShapeSlot, movedType, false,
                    ref queryResults);
            }

            if (movedType == BodyType.StaticBody || movedIsLarge || HasLargeProxies)
            {
                QueryTreeForPairs(
                    ref KinematicTree, BodyType.KinematicBody,
                    fatAabb, movedShapeSlot, movedType,
                    movedType != BodyType.StaticBody && !movedIsLarge,
                    ref queryResults);

                QueryTreeForPairs(
                    ref DynamicTree, BodyType.DynamicBody,
                    fatAabb, movedShapeSlot, movedType,
                    movedType != BodyType.StaticBody && !movedIsLarge,
                    ref queryResults);
            }

            queryResults.Dispose();
            PairWriter.EndForEachIndex();
        }

        void QueryTreeForPairs(
            ref NativeDynamicTree tree, BodyType treeType,
            AABB queryAabb, int movedShapeSlot, BodyType movedType,
            bool onlyLarge,
            ref NativeList<int> queryResults)
        {
            if (movedType == BodyType.StaticBody && treeType == BodyType.StaticBody)
                return;

            queryResults.Clear();
            tree.QueryProxyIds(queryAabb, ulong.MaxValue, ref queryResults);

            for (int i = 0; i < queryResults.Length; i++)
            {
                int otherProxyId = queryResults[i];
                int otherShapeSlot = tree.GetUserData(otherProxyId);
                if (otherShapeSlot == movedShapeSlot) continue;

                if (onlyLarge)
                {
                    int otherProxyKey = NativeBroadPhase.EncodeProxyKey(otherProxyId, treeType);
                    if (!LargeProxySet.Contains(otherProxyKey)) continue;
                }

                PairWriter.Write(new ShapePair(movedShapeSlot, otherShapeSlot));
            }
        }
    }

    // ========================================================================
    // Phase 6: Merge + dedup all candidate pairs (Burst, single-threaded)
    // ========================================================================

    [BurstCompile]
    struct MergeDedupJob : IJob
    {
        [ReadOnly] public NativeStream CellStream;
        [ReadOnly] public NativeStream TreeStream;
        [ReadOnly] public NativeHashSet<long> ExistingPairSet;

        public NativeList<ShapePair> NewPairs;

        public void Execute()
        {
            var allPairs = new NativeList<ShapePair>(256, Allocator.Temp);

            ReadStream(CellStream, ref allPairs);
            ReadStream(TreeStream, ref allPairs);

            allPairs.Sort();

            long lastKey = long.MinValue;
            for (int i = 0; i < allPairs.Length; i++)
            {
                long key = allPairs[i].Key;
                if (key == lastKey) continue;
                lastKey = key;
                if (ExistingPairSet.Contains(key)) continue;
                NewPairs.Add(allPairs[i]);
            }

            allPairs.Dispose();
        }

        static void ReadStream(NativeStream stream, ref NativeList<ShapePair> output)
        {
            var reader = stream.AsReader();
            for (int i = 0; i < reader.ForEachCount; i++)
            {
                reader.BeginForEachIndex(i);
                while (reader.RemainingItemCount > 0)
                    output.Add(reader.Read<ShapePair>());
                reader.EndForEachIndex();
            }
        }
    }

    // ========================================================================
    // Phase 7 prefilter: Parallel validity check for new pairs
    // ========================================================================

    [BurstCompile]
    struct PrefilterPairsJob : IJobParallelFor
    {
        [ReadOnly] public NativeArray<ShapePair> RawPairs;
        [ReadOnly] public NativeArray<Entity> ShapeEntities;
        [ReadOnly] public NativeArray<Entity> BodyEntities;
        [ReadOnly] public ComponentLookup<ShapeSlotMeta> ShapeMetaLookup;
        [ReadOnly] public ComponentLookup<ShapeFilterData> FilterLookup;
        [ReadOnly] public ComponentLookup<ShapeProperties> PropsLookup;
        [ReadOnly] public ComponentLookup<ShapeEventFlags> EventFlagsLookup;
        [ReadOnly] public ComponentLookup<PhysicsSlotMeta> BodyMetaLookup;
        public int ShapeCapacity;
        public int BodyCapacity;

        public NativeArray<byte> ValidMask;

        public void Execute(int i)
        {
            var pair = RawPairs[i];
            int slotA = pair.ShapeSlotA;
            int slotB = pair.ShapeSlotB;

            if (slotA >= ShapeCapacity || slotB >= ShapeCapacity)
            {
                ValidMask[i] = 0;
                return;
            }

            var eA = ShapeEntities[slotA];
            var eB = ShapeEntities[slotB];

            var metaA = ShapeMetaLookup[eA];
            var metaB = ShapeMetaLookup[eB];
            if (metaA.IsActive == 0 || metaB.IsActive == 0)
            {
                ValidMask[i] = 0;
                return;
            }

            var filterA = FilterLookup[eA];
            var filterB = FilterLookup[eB];
            bool filterOk = (filterA.CategoryBits & filterB.MaskBits) != 0 &&
                            (filterB.CategoryBits & filterA.MaskBits) != 0;
            if (!filterOk)
            {
                ValidMask[i] = 0;
                return;
            }

            var propsA = PropsLookup[eA];
            var propsB = PropsLookup[eB];
            if (propsA.OwnerBodySlot == propsB.OwnerBodySlot)
            {
                ValidMask[i] = 0;
                return;
            }

            int bodySlotA = propsA.OwnerBodySlot;
            int bodySlotB = propsB.OwnerBodySlot;
            if (bodySlotA < 0 || bodySlotA >= BodyCapacity ||
                bodySlotB < 0 || bodySlotB >= BodyCapacity)
            {
                ValidMask[i] = 0;
                return;
            }

            var bodyMetaA = BodyMetaLookup[BodyEntities[bodySlotA]];
            var bodyMetaB = BodyMetaLookup[BodyEntities[bodySlotB]];
            if (bodyMetaA.BodyType == (byte)BodyType.StaticBody &&
                bodyMetaB.BodyType == (byte)BodyType.StaticBody)
            {
                ValidMask[i] = 0;
                return;
            }

            ValidMask[i] = 1;
        }
    }
}
