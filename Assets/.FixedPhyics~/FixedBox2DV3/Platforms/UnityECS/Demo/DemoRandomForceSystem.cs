using Box2DSharp.Common;
using FixedBox2DV3.Integration.ECS;
using Unity.Entities;
using Unity.Mathematics;

namespace FixedBox2DV3.Demo
{
    /// <summary>
    /// Applies random forces to all dynamic bodies each frame,
    /// creating chaotic motion patterns inside the arena.
    /// Also nudges bodies back toward center if they get too close to walls.
    /// </summary>
    [UpdateInGroup(typeof(FixedStepSimulationSystemGroup))]
    [UpdateBefore(typeof(EcsPhysicsSystemGroup))]
    public partial struct DemoRandomForceSystem : ISystem
    {
        EntityQuery _poolQuery;
        uint _seed;

        public void OnCreate(ref SystemState state)
        {
            _poolQuery = state.GetEntityQuery(ComponentType.ReadOnly<PhysicsPoolManagerSingleton>());

            state.RequireForUpdate<PhysicsPoolManagerSingleton>();
            _seed = 12345;
        }

        public void OnUpdate(ref SystemState state)
        {
            if (_poolQuery.IsEmpty) return;

            var poolSingleton = state.EntityManager.GetComponentObject<PhysicsPoolManagerSingleton>(
                _poolQuery.GetSingletonEntity());
            if (!poolSingleton.IsInitialized) return;

            _seed = _seed * 1103515245 + 12345;
            var rng = new Random(_seed);

            FP randomForceScale = (FP)15;
            FP wallPushForce = (FP)50;
            FP wallThreshold = (FP)45;

            foreach (var (meta, tf, dyn) in
                SystemAPI.Query<RefRO<PhysicsSlotMeta>, RefRO<FixedTransform2D>, RefRW<FixedBodyDynamics>>())
            {
                if (meta.ValueRO.IsActive == 0) continue;
                if (meta.ValueRO.BodyType == (byte)BodyType.StaticBody) continue;

                var d = dyn.ValueRO;
                var pos = tf.ValueRO.P;

                float fx = rng.NextFloat(-1f, 1f);
                float fy = rng.NextFloat(-1f, 1f);
                d.Force = new FVector2(
                    d.Force.X + (FP)fx * randomForceScale,
                    d.Force.Y + (FP)fy * randomForceScale);

                if (pos.X > wallThreshold) d.Force = new FVector2(d.Force.X - wallPushForce, d.Force.Y);
                if (pos.X < -wallThreshold) d.Force = new FVector2(d.Force.X + wallPushForce, d.Force.Y);
                if (pos.Y > wallThreshold) d.Force = new FVector2(d.Force.X, d.Force.Y - wallPushForce);
                if (pos.Y < -wallThreshold) d.Force = new FVector2(d.Force.X, d.Force.Y + wallPushForce);

                dyn.ValueRW = d;
            }
        }
    }
}
