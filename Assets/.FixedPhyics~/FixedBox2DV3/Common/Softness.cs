using System.Runtime.InteropServices;
using Box2DSharp.Common;

namespace FixedBox2DV3
{
    /// <summary>
    /// v3-style soft constraint parameters (FP fixed-point).
    /// Used for contact and joint softness via spring-damper model.
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct Softness
    {
        public FP BiasRate;
        public FP MassScale;
        public FP ImpulseScale;

        public Softness(FP biasRate, FP massScale, FP impulseScale)
        {
            BiasRate = biasRate;
            MassScale = massScale;
            ImpulseScale = impulseScale;
        }

        public static Softness MakeSoft(FP hertz, FP zeta, FP h)
        {
            if (hertz == FP.Zero)
            {
                return new Softness(FP.Zero, FP.One, FP.Zero);
            }

            FP omega = (FP)2 * FP.Pi * hertz;
            FP a1 = (FP)2 * zeta + h * omega;
            FP a2 = h * omega * a1;
            FP a3 = FP.One / (FP.One + a2);
            return new Softness(omega / a1, a2 * a3, a3);
        }
    }
}
