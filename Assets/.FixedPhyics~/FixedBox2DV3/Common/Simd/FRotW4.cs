using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Box2DSharp.Common;

namespace FixedBox2DV3.Simd
{
    /// <summary>
    /// 4-wide Rot: SoA layout with separate C (cos) and S (sin) FPW4 lanes.
    /// Each instance represents 4 Rot values processed in parallel.
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct FRotW4
    {
        public FPW4 C;
        public FPW4 S;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public FRotW4(FPW4 c, FPW4 s)
        {
            C = c;
            S = s;
        }

        public static readonly FRotW4 Identity = new(FPW4.Broadcast(FP.One), FPW4.Zero);

        /// <summary>Rotate a vector: (q.C*v.X - q.S*v.Y, q.S*v.X + q.C*v.Y)</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FVec2W4 RotateVector(in FRotW4 q, in FVec2W4 v)
        {
            return new FVec2W4(
                FPW4.Sub(FPW4.Mul(q.C, v.X), FPW4.Mul(q.S, v.Y)),
                FPW4.Add(FPW4.Mul(q.S, v.X), FPW4.Mul(q.C, v.Y)));
        }

        /// <summary>Inverse rotate: (q.C*v.X + q.S*v.Y, -q.S*v.X + q.C*v.Y)</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FVec2W4 InvRotateVector(in FRotW4 q, in FVec2W4 v)
        {
            return new FVec2W4(
                FPW4.Add(FPW4.Mul(q.C, v.X), FPW4.Mul(q.S, v.Y)),
                FPW4.Sub(FPW4.Mul(q.C, v.Y), FPW4.Mul(q.S, v.X)));
        }

        /// <summary>
        /// Integrate rotation: dq += h * w, then normalize.
        /// dq_new.C = dq.C - h*w*dq.S
        /// dq_new.S = dq.S + h*w*dq.C
        /// Then normalize to unit rotation.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FRotW4 IntegrateRotation(in FRotW4 dq, in FPW4 hw)
        {
            var newC = FPW4.Sub(dq.C, FPW4.Mul(hw, dq.S));
            var newS = FPW4.Add(dq.S, FPW4.Mul(hw, dq.C));
            return Normalize(new FRotW4(newC, newS));
        }

        /// <summary>Normalize rotation to unit length (approximate for SIMD).</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FRotW4 Normalize(in FRotW4 q)
        {
            // mag2 = C*C + S*S
            var mag2 = FPW4.Add(FPW4.Mul(q.C, q.C), FPW4.Mul(q.S, q.S));
            // For unit rotations, mag2 is close to 1.
            // Use the approximation: 1/sqrt(x) ~ (3 - x) / 2 when x is near 1.
            // invMag ~ (3 - mag2) / 2
            var three = FPW4.Broadcast(FP.FromRaw(3L << 32));
            var half = FPW4.Broadcast(FP.FromRaw(1L << 31));
            var invMag = FPW4.Mul(FPW4.Sub(three, mag2), half);
            return new FRotW4(FPW4.Mul(q.C, invMag), FPW4.Mul(q.S, invMag));
        }

        /// <summary>Multiply two rotations: (a.C*b.C - a.S*b.S, a.S*b.C + a.C*b.S)</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FRotW4 MulRot(in FRotW4 a, in FRotW4 b)
        {
            return new FRotW4(
                FPW4.Sub(FPW4.Mul(a.C, b.C), FPW4.Mul(a.S, b.S)),
                FPW4.Add(FPW4.Mul(a.S, b.C), FPW4.Mul(a.C, b.S)));
        }
    }
}
