using Box2DSharp.Common;
using Unity.Entities;

namespace FixedBox2DV3.Integration.ECS
{
    /// <summary>
    /// Manages body sleep state. Bodies go to sleep when velocity stays below
    /// threshold for sufficient time. Wake sleeping bodies involved in new contacts.
    /// </summary>
    [UpdateInGroup(typeof(EcsPhysicsSystemGroup))]
    [UpdateAfter(typeof(EcsEventSystem))]
    public partial struct EcsSleepSystem : ISystem
    {
        EntityQuery _poolQuery;

        public void OnCreate(ref SystemState state)
        {
            _poolQuery = state.GetEntityQuery(ComponentType.ReadOnly<PhysicsPoolManagerSingleton>());

            state.RequireForUpdate<PhysicsPoolManagerSingleton>();
            state.RequireForUpdate<WorldConfigSingleton>();
        }

        public void OnUpdate(ref SystemState state)
        {
            if (_poolQuery.IsEmpty) return;

            var config = SystemAPI.GetSingleton<WorldConfigSingleton>();
            if (config.EnableWarmStarting == 0) return;

            FP dt = (FP)SystemAPI.Time.DeltaTime;
            if (dt <= FP.Zero) return;

            FP sleepVelThreshold = (FP)0.05m;
            FP sleepTimeThreshold = (FP)0.5m;

            foreach (var (meta, vel, sleep) in
                SystemAPI.Query<RefRO<PhysicsSlotMeta>, RefRO<FixedVelocity2D>, RefRW<BodyIslandSleep>>())
            {
                if (meta.ValueRO.IsActive == 0) continue;
                if (meta.ValueRO.BodyType == (byte)BodyType.StaticBody) continue;

                var v = vel.ValueRO;
                var s = sleep.ValueRO;

                FP linSq = v.Linear.X * v.Linear.X + v.Linear.Y * v.Linear.Y;
                FP angSq = v.Angular * v.Angular;

                FP threshold = s.SleepThreshold > FP.Zero ? s.SleepThreshold : sleepVelThreshold;

                if (linSq > threshold * threshold || angSq > threshold * threshold)
                {
                    s.SleepTime = FP.Zero;
                    if (s.IsSleeping != 0) s.IsSleeping = 0;
                }
                else
                {
                    s.SleepTime += dt;
                    if (s.SleepTime > sleepTimeThreshold)
                    {
                        s.IsSleeping = 1;
                    }
                }

                sleep.ValueRW = s;
            }
        }
    }
}
