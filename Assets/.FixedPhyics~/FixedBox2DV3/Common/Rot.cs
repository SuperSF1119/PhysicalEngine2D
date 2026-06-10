using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Box2DSharp.Common;

namespace FixedBox2DV3
{
    /// <summary>
    /// 2D rotation using fixed-point math (cos, sin pair)
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct Rot
    {
        public FP C;
        public FP S;

        public Rot(FP c, FP s)
        {
            C = c;
            S = s;
        }

        public static readonly Rot Identity = new(FP.One, FP.Zero);

        public readonly FP GetAngle()
        {
            return FP.Atan2(S, C);
        }

        public readonly FVector2 GetXAxis()
        {
            return new FVector2(C, S);
        }

        public readonly FVector2 GetYAxis()
        {
            return new FVector2(-S, C);
        }

        public readonly bool IsNormalized()
        {
            var qq = S * S + C * C;
            return qq > FP.One - FP.EN3 && qq < FP.One + FP.EN3;
        }

        public override string ToString()
        {
            return $"{C},{S}";
        }
    }
}
