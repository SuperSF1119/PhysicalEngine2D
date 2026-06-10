using Box2DSharp.Common;
using Unity.Entities;

namespace FixedBox2DV3.Integration.ECS
{
    /// <summary>
    /// Processes contact state changes and populates NativeEventBuffers.
    /// Main-thread sequential (event emission is order-sensitive).
    /// </summary>
    [UpdateInGroup(typeof(EcsPhysicsSystemGroup))]
    [UpdateAfter(typeof(EcsSolverSystem))]
    public partial struct EcsEventSystem : ISystem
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

            ref var events = ref nativePhysics.EventBuffers;
            events.ClearAll();

            foreach (var (meta, pair, solver, manifold) in
                SystemAPI.Query<RefRO<ContactSlotMeta>, RefRO<ContactPairData>, RefRW<ContactSolverData>, RefRO<ContactManifoldData>>())
            {
                if (meta.ValueRO.IsActive == 0) continue;

                var sd = solver.ValueRO;
                var p = pair.ValueRO;

                if (sd.SimFlags.IsSet(ContactSimFlags.StartedTouching))
                {
                    events.ContactBeginEvents.Add(new ContactEventNative { ShapeSlotA = p.ShapeSlotA, ShapeSlotB = p.ShapeSlotB });
                    sd.SimFlags &= ~ContactSimFlags.StartedTouching;
                }

                if (sd.SimFlags.IsSet(ContactSimFlags.StoppedTouching))
                {
                    events.ContactEndEvents.Add(new ContactEventNative { ShapeSlotA = p.ShapeSlotA, ShapeSlotB = p.ShapeSlotB });
                    sd.SimFlags &= ~ContactSimFlags.StoppedTouching;
                }

                if (sd.SimFlags.IsSet(ContactSimFlags.EnableHitEvent) &&
                    sd.SimFlags.IsSet(ContactSimFlags.TouchingFlag))
                {
                    var m = manifold.ValueRO.Manifold;
                    if (m.PointCount > 0)
                    {
                        FP maxImpulse = m.Points[0].MaxNormalImpulse;
                        if (m.PointCount > 1 && m.Points[1].MaxNormalImpulse > maxImpulse)
                            maxImpulse = m.Points[1].MaxNormalImpulse;

                        var config = SystemAPI.GetSingleton<WorldConfigSingleton>();
                        if (maxImpulse > config.HitEventThreshold)
                        {
                            events.ContactHitEvents.Add(new ContactHitEventNative { ShapeSlotA = p.ShapeSlotA, ShapeSlotB = p.ShapeSlotB, Point = FVector2.Zero, Normal = m.Normal, ApproachSpeed = maxImpulse });
                        }
                    }
                }

                solver.ValueRW = sd;
            }
        }
    }
}
