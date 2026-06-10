using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace FixedBox2DV3.Simd
{
    /// <summary>
    /// 4-wide FVector2: SoA layout with separate X and Y FPW4 lanes.
    /// Each instance represents 4 FVector2 values processed in parallel.
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct FVec2W4
    {
        public FPW4 X;
        public FPW4 Y;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public FVec2W4(FPW4 x, FPW4 y)
        {
            X = x;
            Y = y;
        }

        public static readonly FVec2W4 Zero = default;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FVec2W4 Add(in FVec2W4 a, in FVec2W4 b)
        {
            return new FVec2W4(FPW4.Add(a.X, b.X), FPW4.Add(a.Y, b.Y));
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FVec2W4 Sub(in FVec2W4 a, in FVec2W4 b)
        {
            return new FVec2W4(FPW4.Sub(a.X, b.X), FPW4.Sub(a.Y, b.Y));
        }

        /// <summary>Scale vector by wide scalar: (s*a.X, s*a.Y)</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FVec2W4 MulSV(in FPW4 s, in FVec2W4 a)
        {
            return new FVec2W4(FPW4.Mul(s, a.X), FPW4.Mul(s, a.Y));
        }

        /// <summary>a + s * b (multiply-add)</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FVec2W4 MulAdd(in FVec2W4 a, in FPW4 s, in FVec2W4 b)
        {
            return new FVec2W4(
                FPW4.Add(a.X, FPW4.Mul(s, b.X)),
                FPW4.Add(a.Y, FPW4.Mul(s, b.Y)));
        }

        /// <summary>a - s * b (multiply-sub)</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FVec2W4 MulSub(in FVec2W4 a, in FPW4 s, in FVec2W4 b)
        {
            return new FVec2W4(
                FPW4.Sub(a.X, FPW4.Mul(s, b.X)),
                FPW4.Sub(a.Y, FPW4.Mul(s, b.Y)));
        }

        /// <summary>4-wide dot product: a.X*b.X + a.Y*b.Y</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FPW4 Dot(in FVec2W4 a, in FVec2W4 b)
        {
            return FPW4.Add(FPW4.Mul(a.X, b.X), FPW4.Mul(a.Y, b.Y));
        }

        /// <summary>4-wide 2D cross product: a.X*b.Y - a.Y*b.X</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FPW4 Cross(in FVec2W4 a, in FVec2W4 b)
        {
            return FPW4.Sub(FPW4.Mul(a.X, b.Y), FPW4.Mul(a.Y, b.X));
        }

        /// <summary>Cross product of scalar and vector: (-s*v.Y, s*v.X)</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FVec2W4 CrossSV(in FPW4 s, in FVec2W4 v)
        {
            return new FVec2W4(FPW4.Neg(FPW4.Mul(s, v.Y)), FPW4.Mul(s, v.X));
        }

        /// <summary>Cross product of vector and scalar: (s*v.Y, -s*v.X)</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FVec2W4 CrossVS(in FVec2W4 v, in FPW4 s)
        {
            return new FVec2W4(FPW4.Mul(s, v.Y), FPW4.Neg(FPW4.Mul(s, v.X)));
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FVec2W4 operator +(in FVec2W4 a, in FVec2W4 b) => Add(a, b);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FVec2W4 operator -(in FVec2W4 a, in FVec2W4 b) => Sub(a, b);
    }
}
