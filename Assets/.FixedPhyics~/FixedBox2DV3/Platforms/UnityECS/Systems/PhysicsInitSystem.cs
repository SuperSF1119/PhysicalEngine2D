using Box2DSharp.Common;
using Unity.Collections;
using Unity.Entities;

namespace FixedBox2DV3.Integration.ECS
{
    /// <summary>
    /// Initializes pool singleton, NativePhysicsState, and WorldConfigSingleton.
    /// Runs first in the physics group.
    /// </summary>
    [UpdateInGroup(typeof(EcsPhysicsSystemGroup), OrderFirst = true)]
    public partial struct PhysicsInitSystem : ISystem
    {
        bool _initialized;
        EntityQuery _poolQuery;

        public void OnCreate(ref SystemState state)
        {
            _poolQuery = state.GetEntityQuery(ComponentType.ReadOnly<PhysicsPoolManagerSingleton>());
            state.RequireForUpdate<PhysicsWorldSingleton>();
            state.RequireForUpdate<WorldConfigSingleton>();
        }

        public void OnUpdate(ref SystemState state)
        {
            if (_initialized) return;
            _initialized = true;
        }

        public void OnDestroy(ref SystemState state)
        {
        }
    }
}
