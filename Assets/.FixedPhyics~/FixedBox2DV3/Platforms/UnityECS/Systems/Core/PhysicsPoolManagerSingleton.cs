using Unity.Entities;

namespace FixedBox2DV3.Integration.ECS
{
    public class PhysicsPoolManagerSingleton : IComponentData
    {
        public PhysicsPoolManager Pool;
        public bool IsInitialized;
    }
}
