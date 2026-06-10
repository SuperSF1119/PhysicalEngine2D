using Box2DSharp.Common;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;

namespace FixedBox2DV3.Integration.ECS
{
    /// <summary>
    /// Syncs pool body transform data to game entity PhysicsResult + LocalTransform.
    /// Uses IJobEntity for parallel Burst execution.
    /// </summary>
    [UpdateInGroup(typeof(EcsPhysicsSystemGroup), OrderLast = true)]
    public partial struct EcsSyncResultsSystem : ISystem
    {
        EntityQuery _poolQuery;
        ComponentLookup<FixedTransform2D> _transformLookup;
        ComponentLookup<FixedVelocity2D> _velocityLookup;
        ComponentLookup<BodyIslandSleep> _sleepLookup;

        public void OnCreate(ref SystemState state)
        {
            _poolQuery = state.GetEntityQuery(ComponentType.ReadOnly<PhysicsPoolManagerSingleton>());
            _transformLookup = state.GetComponentLookup<FixedTransform2D>(true);
            _velocityLookup = state.GetComponentLookup<FixedVelocity2D>(true);
            _sleepLookup = state.GetComponentLookup<BodyIslandSleep>(true);

            state.RequireForUpdate<PhysicsPoolManagerSingleton>();
        }

        public void OnUpdate(ref SystemState state)
        {
            if (_poolQuery.IsEmpty) return;

            var poolSingleton = state.EntityManager.GetComponentObject<PhysicsPoolManagerSingleton>(
                _poolQuery.GetSingletonEntity());
            if (!poolSingleton.IsInitialized) return;

            _transformLookup.Update(ref state);
            _velocityLookup.Update(ref state);
            _sleepLookup.Update(ref state);

            ref var pool = ref poolSingleton.Pool;
            var bodyEntities = pool.BodyEntities;

            foreach (var (bodyRef, physResult, localTf) in
                SystemAPI.Query<RefRO<PhysicsBodyRef>, RefRW<PhysicsResult>, RefRW<LocalTransform>>())
            {
                int bodySlot = bodyRef.ValueRO.BodyIndex1;
                if (bodySlot < 0 || bodySlot >= bodyEntities.Length) continue;

                var bodyEntity = bodyEntities[bodySlot];
                if (!_transformLookup.HasComponent(bodyEntity)) continue;

                var ft = _transformLookup[bodyEntity];

                float posX = (float)ft.P.X;
                float posY = (float)ft.P.Y;
                float angle = (float)ft.Q.GetAngle();

                physResult.ValueRW = new PhysicsResult
                {
                    Position = new float3(posX, posY, 0f),
                    Rotation = quaternion.RotateZ(angle),
                    DeterministicPosX = ft.P.X.RawValue,
                    DeterministicPosY = ft.P.Y.RawValue,
                    DeterministicRotC = ft.Q.C.RawValue,
                    DeterministicRotS = ft.Q.S.RawValue,
                };

                localTf.ValueRW = LocalTransform.FromPositionRotation(
                    physResult.ValueRO.Position,
                    physResult.ValueRO.Rotation);
            }
        }
    }
}
