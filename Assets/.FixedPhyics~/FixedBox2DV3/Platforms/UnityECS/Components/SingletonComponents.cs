using System.Runtime.InteropServices;
using Box2DSharp.Common;
using Unity.Entities;

namespace FixedBox2DV3.Integration.ECS
{
    [StructLayout(LayoutKind.Sequential)]
    public struct WorldConfigSingleton : IComponentData
    {
        public FVector2 Gravity;
        public FP HitEventThreshold;
        public FP RestitutionThreshold;
        public FP MaxLinearVelocity;
        public FP ContactPushOutVelocity;
        public FP ContactHertz;
        public FP ContactDampingRatio;
        public FP JointHertz;
        public FP JointDampingRatio;

        public ulong StepIndex;
        public int SubStepCount;
        public ushort Revision;
        public byte EnableWarmStarting;
        public byte Locked;

        // Broadphase feature toggle and tuning (Temporal Coherent Morton Grid + MicroBVH).
        public byte EnableTemporalGridBroadPhase;
        public FP BroadPhaseCellSize;
        public int BroadPhaseMaxCellsPerShape;
        public int BroadPhaseSparsePairwiseThreshold;
        public int BroadPhaseMicroLeafSize;
        public int BroadPhaseRebaseInterval;

        public static WorldConfigSingleton FromWorld(FixedBox2DV3.World world)
        {
            return new WorldConfigSingleton
            {
                Gravity = world.Gravity,
                HitEventThreshold = world.HitEventThreshold,
                RestitutionThreshold = world.RestitutionThreshold,
                MaxLinearVelocity = world.MaxLinearVelocity,
                ContactPushOutVelocity = world.ContactPushOutVelocity,
                ContactHertz = world.ContactHertz,
                ContactDampingRatio = world.ContactDampingRatio,
                JointHertz = world.JointHertz,
                JointDampingRatio = world.JointDampingRatio,
                StepIndex = world.StepIndex,
                SubStepCount = 4,
                Revision = world.Revision,
                EnableWarmStarting = world.EnableWarmStarting ? (byte)1 : (byte)0,
                Locked = 0,
                EnableTemporalGridBroadPhase = 1,
                BroadPhaseCellSize = FP.One,
                BroadPhaseMaxCellsPerShape = 64,
                BroadPhaseSparsePairwiseThreshold = 8,
                BroadPhaseMicroLeafSize = 4,
                BroadPhaseRebaseInterval = 128
            };
        }
    }

    public struct PhysicsWorldConfig : IComponentData
    {
        public FVector2 Gravity;
        public FP RestitutionThreshold;
        public FP ContactPushOutVelocity;
        public FP HitEventThreshold;
        public FP ContactHertz;
        public FP ContactDampingRatio;
        public FP JointHertz;
        public FP JointDampingRatio;
        public FP MaxLinearVelocity;
        public ulong StepIndex;
        public FP InvH;
        public int WorkerCount;
        public byte EnableSleep;
        public byte EnableWarmStarting;
        public byte EnableContinuous;
        public byte Locked;
    }

    public static class PhysicsConstants
    {
        public const int MIN_PHYSICS_JOB_BATCH = 8;
    }
}
