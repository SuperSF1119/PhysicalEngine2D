using Box2DSharp.Common;
using Unity.Entities;

namespace FixedBox2DV3.Integration.ECS
{
    /// <summary>
    /// Reads PhysicsForceInput from game entities and writes force/impulse/torque
    /// to pool body entity FixedBodyDynamics. Replaces ApplyPhysicsInputSystem.
    /// </summary>
    [UpdateInGroup(typeof(EcsPhysicsSystemGroup))]
    [UpdateAfter(typeof(PhysicsInitSystem))]
    public partial struct EcsInputSystem : ISystem
    {
        EntityQuery _poolQuery;
        ComponentLookup<FixedBodyDynamics> _dynamicsLookup;
        ComponentLookup<FixedMassData> _massLookup;

        public void OnCreate(ref SystemState state)
        {
            _poolQuery = state.GetEntityQuery(ComponentType.ReadOnly<PhysicsPoolManagerSingleton>());
            _dynamicsLookup = state.GetComponentLookup<FixedBodyDynamics>(false);
            _massLookup = state.GetComponentLookup<FixedMassData>(true);

            state.RequireForUpdate<PhysicsPoolManagerSingleton>();
        }

        public void OnUpdate(ref SystemState state)
        {
            if (_poolQuery.IsEmpty) return;

            var poolSingleton = state.EntityManager.GetComponentObject<PhysicsPoolManagerSingleton>(
                _poolQuery.GetSingletonEntity());
            if (!poolSingleton.IsInitialized) return;

            _dynamicsLookup.Update(ref state);
            _massLookup.Update(ref state);

            ref var pool = ref poolSingleton.Pool;
            var bodyEntities = pool.BodyEntities;

            foreach (var (bodyRef, forceInput) in
                SystemAPI.Query<RefRO<PhysicsBodyRef>, RefRW<PhysicsForceInput>>())
            {
                var fi = forceInput.ValueRO;
                if (fi.Flags == 0) continue;

                int bodySlot = bodyRef.ValueRO.BodyIndex1;
                if (bodySlot < 0 || bodySlot >= bodyEntities.Length) continue;

                var bodyEntity = bodyEntities[bodySlot];
                if (!_dynamicsLookup.HasComponent(bodyEntity)) continue;

                var dyn = _dynamicsLookup[bodyEntity];

                if (fi.HasForce)
                {
                    dyn.Force = new FVector2(
                        dyn.Force.X + FP.FromRaw(fi.ForceX),
                        dyn.Force.Y + FP.FromRaw(fi.ForceY));
                }

                if (fi.HasImpulse)
                {
                    if (_massLookup.HasComponent(bodyEntity))
                    {
                        var mass = _massLookup[bodyEntity];
                        var impulse = new FVector2(FP.FromRaw(fi.ImpulseX), FP.FromRaw(fi.ImpulseY));
                        dyn.Force = new FVector2(
                            dyn.Force.X + impulse.X * mass.InvMass,
                            dyn.Force.Y + impulse.Y * mass.InvMass);
                    }
                }

                if (fi.HasTorque)
                {
                    dyn.Torque = dyn.Torque + FP.FromRaw(fi.Torque);
                }

                _dynamicsLookup[bodyEntity] = dyn;
                forceInput.ValueRW.Clear();
            }
        }
    }
}
