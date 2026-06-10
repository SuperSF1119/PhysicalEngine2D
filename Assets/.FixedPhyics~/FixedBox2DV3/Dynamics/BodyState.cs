using Box2DSharp.Common;
using System.Runtime.InteropServices;

namespace FixedBox2DV3
{
    /// <summary>
    /// Body state for fast conversion to/from SIMD via scatter-gather.
    /// Only awake dynamic and kinematic bodies have a body state.
    /// Used in the performance critical constraint solver.
    /// Layout: LinearVelocity (FVector2=16B), AngularVelocity (FP=8B), Flags (int=4B),
    /// DeltaPosition (FVector2=16B), DeltaRotation (Rot=16B) = 60 bytes total
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct BodyState
    {
        public FVector2 LinearVelocity;

        public FP AngularVelocity;

        public int Flags;

        // Using delta position reduces round-off error far from the origin
        public FVector2 DeltaPosition;

        // Using delta rotation because full rotation not available on static bodies in solver
        // Static bodies use zero delta rotation (c,s) = (1,0)
        public Rot DeltaRotation;

        public BodyState(FVector2 linearVelocity, FP angularVelocity, int flags, FVector2 deltaPosition, Rot deltaRotation)
        {
            LinearVelocity = linearVelocity;
            AngularVelocity = angularVelocity;
            Flags = flags;
            DeltaPosition = deltaPosition;
            DeltaRotation = deltaRotation;
        }

        public static readonly BodyState Null = default;

        public static readonly BodyState Identity = new(FVector2.Zero, FP.Zero, 0, FVector2.Zero, Rot.Identity);

        public void Reset()
        {
            LinearVelocity = default;
            AngularVelocity = default;
            Flags = default;
            DeltaPosition = default;
            DeltaRotation = default;
        }
    }
}
