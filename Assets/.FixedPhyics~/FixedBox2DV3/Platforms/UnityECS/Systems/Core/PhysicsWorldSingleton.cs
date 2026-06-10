using Unity.Entities;

namespace FixedBox2DV3.Integration.ECS
{
    public struct PhysicsWorldSingleton : IComponentData
    {
        public ushort WorldIndex1;
        public ushort WorldRevision;
        public int SubSteps;
        public int TargetPhysicsHz;

        public WorldId ToWorldId() => new WorldId(WorldIndex1, WorldRevision);
    }
}
