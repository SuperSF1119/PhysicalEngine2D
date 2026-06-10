using Unity.Entities;

namespace FixedBox2DV3.Integration.ECS
{
    /// <summary>
    /// Cleans up disjoint contacts and keeps ExistingPairSet synchronized.
    /// Runs after event emission so touch-stop events can still be consumed first.
    /// </summary>
    [UpdateInGroup(typeof(EcsPhysicsSystemGroup))]
    [UpdateAfter(typeof(EcsEventSystem))]
    [UpdateBefore(typeof(EcsSleepSystem))]
    public partial struct EcsContactCleanupSystem : ISystem
    {
        EntityQuery _poolQuery;
        EntityQuery _nativePhysicsQuery;

        public void OnCreate(ref SystemState state)
        {
            _poolQuery = state.GetEntityQuery(ComponentType.ReadOnly<PhysicsPoolManagerSingleton>());
            _nativePhysicsQuery = state.GetEntityQuery(ComponentType.ReadWrite<NativePhysicsState>());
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

            ref var pool = ref poolSingleton.Pool;
            ref var bp = ref nativePhysics.BroadPhase;
            var em = state.EntityManager;

            for (int i = 0; i < pool.ContactCapacity; i++)
            {
                var contactEntity = pool.ContactEntities[i];
                var meta = em.GetComponentData<ContactSlotMeta>(contactEntity);
                if (meta.IsActive == 0)
                    continue;

                var solver = em.GetComponentData<ContactSolverData>(contactEntity);
                if (!solver.SimFlags.IsSet(ContactSimFlags.Disjoint))
                    continue;

                var pair = em.GetComponentData<ContactPairData>(contactEntity);
                bp.RemoveExistingPair(pair.ShapeSlotA, pair.ShapeSlotB);

                int slot = meta.SlotIndex >= 0 ? meta.SlotIndex : i;
                pool.ContactIdPool.FreeId(slot);

                solver.SimFlags = 0;
                em.SetComponentData(contactEntity, solver);

                em.SetComponentData(contactEntity, new ContactSlotMeta
                {
                    SlotIndex = slot,
                    IsActive = 0,
                    IsMarked = 0,
                    SetIndex = Core.NullIndex,
                    ColorIndex = Core.NullIndex
                });

                em.SetComponentData(contactEntity, new ContactPairData
                {
                    BodySlotA = Core.NullIndex,
                    BodySlotB = Core.NullIndex,
                    ShapeSlotA = Core.NullIndex,
                    ShapeSlotB = Core.NullIndex,
                    BodySimIndexA = Core.NullIndex,
                    BodySimIndexB = Core.NullIndex
                });
                em.SetComponentData(contactEntity, new ContactManifoldData { Manifold = default });
                em.SetComponentData(contactEntity, new ContactCacheData { Cache = default });
            }
        }
    }
}
