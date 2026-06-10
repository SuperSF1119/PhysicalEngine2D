using Unity.Entities;

namespace FixedBox2DV3.Integration.ECS
{
    [UpdateInGroup(typeof(FixedStepSimulationSystemGroup))]
    public partial class EcsPhysicsSystemGroup : ComponentSystemGroup
    {
    }
}
