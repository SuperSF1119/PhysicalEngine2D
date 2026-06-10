using System.Diagnostics;
using Box2DSharp.Common;

namespace FixedBox2DV3
{
    /// <summary>
    /// World interface for joint solver. Provides body and solver set access.
    /// </summary>
    public interface IJointSolverWorld
    {
        B2Array<Body> BodyArray { get; }
        B2Array<SolverSet> SolverSetArray { get; }
    }

    /// <summary>
    /// Context for joint solver step. Matches Box2DSharp StepContext for joints.
    /// </summary>
    public class JointStepContext
    {
        public FP H;
        public FP InvH;
        public Softness JointSoftness;
        public bool EnableWarmStarting;
        public IJointSolverWorld World = null!;
        public B2Array<BodyState> States = null!;

        public static void CheckIndex<T>(B2Array<T> a, int index)
        {
            Debug.Assert(0 <= index && index < a.Count);
        }
    }
}
