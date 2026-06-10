using Box2DSharp.Common;
using System.Runtime.InteropServices;

namespace FixedBox2DV3
{
    /// <summary>
    /// Solver set type constants.
    /// </summary>
    public static class SolverSetType
    {
        public const int StaticSet = 0;
        public const int DisabledSet = 1;
        public const int AwakeSet = 2;
        public const int FirstSleepingSet = 3;
    }

    /// <summary>
    /// Solver stage type.
    /// </summary>
    public enum SolverStageType
    {
        PrepareJoints,
        PrepareContacts,
        IntegrateVelocities,
        WarmStart,
        Solve,
        IntegratePositions,
        Relax,
        Restitution,
        StoreImpulses
    }

    /// <summary>
    /// Solver block type.
    /// </summary>
    public enum SolverBlockType
    {
        BodyBlock,
        JointBlock,
        ContactBlock,
        GraphJointBlock,
        GraphContactBlock
    }

    /// <summary>
    /// Each block of work for the solver. Used for work distribution.
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct SolverBlock
    {
        public int StartIndex;
        public short Count;
        public short BlockType;
        public int SyncIndex;
    }

    /// <summary>
    /// Context for a time step. Recreated each time step.
    /// </summary>
    public class StepContext
    {
        /// <summary>World reference.</summary>
        public World World = null!;

        /// <summary>Time step.</summary>
        public FP Dt;

        /// <summary>Inverse time step (0 if dt == 0).</summary>
        public FP InvDt;

        /// <summary>Sub-step: Dt / SubStepCount.</summary>
        public FP H;

        /// <summary>Inverse sub-step.</summary>
        public FP InvH;

        /// <summary>Sub-step count.</summary>
        public int SubStepCount;

        public Softness JointSoftness;
        public Softness ContactSoftness;
        public Softness StaticSoftness;

        /// <summary>Restitution threshold.</summary>
        public FP RestitutionThreshold;

        /// <summary>Max linear velocity.</summary>
        public FP MaxLinearVelocity;

        /// <summary>Gravity vector (X, Y).</summary>
        public FVector2 Gravity;

        /// <summary>Shortcut to body states from awake set.</summary>
        public B2Array<BodyState> States = null!;

        /// <summary>Shortcut to body sims from awake set.</summary>
        public B2Array<BodySim> Sims = null!;

        /// <summary>Array of fast body indices for continuous collision.</summary>
        public int[] FastBodies = null!;

        public int FastBodyCount;

        /// <summary>Array of bullet body indices for continuous collision.</summary>
        public int[] BulletBodies = null!;

        public int BulletBodyCount;

        /// <summary>Joint pointers for parallel-for access.</summary>
        public JointSim[] Joints = null!;

        /// <summary>Contact pointers for parallel-for access.</summary>
        public System.Memory<ContactSim> Contacts;

        /// <summary>SIMD contact constraints.</summary>
        public ContactConstraintFPW4[] SimdContactConstraints = null!;

        /// <summary>Active color count.</summary>
        public int ActiveColorCount;

        /// <summary>Enable warm starting.</summary>
        public bool EnableWarmStarting;

        /// <summary>Constraint graph reference.</summary>
        public ConstraintGraph Graph = null!;
    }
}
