using System.Runtime.InteropServices;
using Box2DSharp.Common;

namespace FixedBox2DV3
{
    /// <summary>
    /// v3-style Transform: position + rotation (FP fixed-point)
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct Transform
    {
        public FVector2 P;
        public Rot Q;

        public Transform(FVector2 p, Rot q)
        {
            P = p;
            Q = q;
        }

        public static readonly Transform Identity = new(FVector2.Zero, Rot.Identity);

        public override string ToString()
        {
            return $"({P}, {Q})";
        }
    }
}
