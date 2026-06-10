using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Box2DSharp.Common;
using Unity.Burst.Intrinsics;
using static Unity.Burst.Intrinsics.X86;
using static Unity.Burst.Intrinsics.X86.Avx;
using static Unity.Burst.Intrinsics.X86.Avx2;
using static Unity.Burst.Intrinsics.X86.Sse2;
using static Unity.Burst.Intrinsics.X86.Sse4_1;
using static Unity.Burst.Intrinsics.X86.Sse4_2;
using static Unity.Burst.Intrinsics.Arm.Neon;

namespace FixedBox2DV3.Simd
{
    /// <summary>
    /// 4-wide FP (Q31.32 fixed-point) for SIMD processing.
    /// Backed by v256 (AVX2) or 2xv128 (SSE4.2/NEON) or scalar fallback.
    /// </summary>
    [StructLayout(LayoutKind.Explicit, Size = 32)]
    public struct FPW4
    {
        [FieldOffset(0)] public v256 V256;
        [FieldOffset(0)] public v128 Lo;
        [FieldOffset(16)] public v128 Hi;
        [FieldOffset(0)] public long L0;
        [FieldOffset(8)] public long L1;
        [FieldOffset(16)] public long L2;
        [FieldOffset(24)] public long L3;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public FPW4(long v0, long v1, long v2, long v3)
        {
            V256 = default;
            Lo = default;
            Hi = default;
            L0 = v0;
            L1 = v1;
            L2 = v2;
            L3 = v3;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public FPW4(FP v0, FP v1, FP v2, FP v3)
        {
            V256 = default;
            Lo = default;
            Hi = default;
            L0 = v0.RawValue;
            L1 = v1.RawValue;
            L2 = v2.RawValue;
            L3 = v3.RawValue;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public FPW4(v256 raw)
        {
            Lo = default;
            Hi = default;
            L0 = default;
            L1 = default;
            L2 = default;
            L3 = default;
            V256 = raw;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public FPW4(v128 lo, v128 hi)
        {
            V256 = default;
            L0 = default;
            L1 = default;
            L2 = default;
            L3 = default;
            Lo = lo;
            Hi = hi;
        }

        public static readonly FPW4 Zero = default;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FPW4 Broadcast(long val)
        {
            return new FPW4(val, val, val, val);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FPW4 Broadcast(FP val)
        {
            return Broadcast(val.RawValue);
        }

        // --- Arithmetic ---

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FPW4 Add(in FPW4 a, in FPW4 b)
        {
            if (IsAvx2Supported)
                return new FPW4(mm256_add_epi64(a.V256, b.V256));
            if (IsSse2Supported)
                return new FPW4(add_epi64(a.Lo, b.Lo), add_epi64(a.Hi, b.Hi));
            if (IsNeonSupported)
                return new FPW4(vaddq_s64(a.Lo, b.Lo), vaddq_s64(a.Hi, b.Hi));
            return new FPW4(a.L0 + b.L0, a.L1 + b.L1, a.L2 + b.L2, a.L3 + b.L3);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FPW4 Sub(in FPW4 a, in FPW4 b)
        {
            if (IsAvx2Supported)
                return new FPW4(mm256_sub_epi64(a.V256, b.V256));
            if (IsSse2Supported)
                return new FPW4(sub_epi64(a.Lo, b.Lo), sub_epi64(a.Hi, b.Hi));
            if (IsNeonSupported)
                return new FPW4(vsubq_s64(a.Lo, b.Lo), vsubq_s64(a.Hi, b.Hi));
            return new FPW4(a.L0 - b.L0, a.L1 - b.L1, a.L2 - b.L2, a.L3 - b.L3);
        }

        /// <summary>
        /// 4-wide FP multiplication using unsigned multiply + sign correction.
        /// Matches scalar FP operator* bit-for-bit.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FPW4 Mul(in FPW4 a, in FPW4 b)
        {
            if (IsAvx2Supported)
                return Mul_Avx2(a, b);
            return Mul_Scalar(a, b);
        }

        static FPW4 Mul_Avx2(in FPW4 a, in FPW4 b)
        {
            var maskLo32 = mm256_set1_epi64x(0xFFFFFFFFL);
            var zero = mm256_setzero_si256();

            var x = a.V256;
            var y = b.V256;

            // Split into lo32 (unsigned) and hi32 (logical shift, bits in low position)
            var xlo = mm256_and_si256(x, maskLo32);
            var xhi = mm256_srli_epi64(x, 32);
            var ylo = mm256_and_si256(y, maskLo32);
            var yhi = mm256_srli_epi64(y, 32);

            // Four unsigned partial products
            var lolo = mm256_mul_epu32(xlo, ylo);
            var lohi = mm256_mul_epu32(xlo, yhi);
            var hilo = mm256_mul_epu32(xhi, ylo);
            var hihi = mm256_mul_epu32(xhi, yhi);

            // Sign corrections for mixed signed/unsigned products
            // When x < 0, xhi_true = xhi_bits - 2^32, so hilo needs: -= ylo << 32
            // When y < 0, yhi_true = yhi_bits - 2^32, so lohi needs: -= xlo << 32
            var xNeg = mm256_cmpgt_epi64(zero, x);
            var yNeg = mm256_cmpgt_epi64(zero, y);

            // Correction for lohi: if y < 0, subtract xlo << 32
            var corrLohi = mm256_and_si256(mm256_slli_epi64(xlo, 32), yNeg);
            lohi = mm256_sub_epi64(lohi, corrLohi);

            // Correction for hilo: if x < 0, subtract ylo << 32
            var corrHilo = mm256_and_si256(mm256_slli_epi64(ylo, 32), xNeg);
            hilo = mm256_sub_epi64(hilo, corrHilo);

            // Correction for hihi: if x < 0, subtract yhi << 32; if y < 0, subtract xhi << 32
            var corrHihiX = mm256_and_si256(mm256_slli_epi64(yhi, 32), xNeg);
            var corrHihiY = mm256_and_si256(mm256_slli_epi64(xhi, 32), yNeg);
            hihi = mm256_sub_epi64(mm256_sub_epi64(hihi, corrHihiX), corrHihiY);

            // Combine: (lolo >> 32) + lohi + hilo + (hihi << 32)
            var loResult = mm256_srli_epi64(lolo, 32);
            var hiResult = mm256_slli_epi64(hihi, 32);
            var sum = mm256_add_epi64(loResult, lohi);
            sum = mm256_add_epi64(sum, hilo);
            sum = mm256_add_epi64(sum, hiResult);

            return new FPW4(sum);
        }

        static FPW4 Mul_Scalar(in FPW4 a, in FPW4 b)
        {
            return new FPW4(
                MulSingle(a.L0, b.L0),
                MulSingle(a.L1, b.L1),
                MulSingle(a.L2, b.L2),
                MulSingle(a.L3, b.L3));
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        static long MulSingle(long xl, long yl)
        {
            var xlo = (ulong)(xl & 0x00000000FFFFFFFF);
            var xhi = xl >> 32;
            var ylo = (ulong)(yl & 0x00000000FFFFFFFF);
            var yhi = yl >> 32;

            var lolo = xlo * ylo;
            var lohi = (long)xlo * yhi;
            var hilo = xhi * (long)ylo;
            var hihi = xhi * yhi;

            return (long)(lolo >> 32) + lohi + hilo + (hihi << 32);
        }

        // --- Negation ---

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FPW4 Neg(in FPW4 a)
        {
            return Sub(Zero, a);
        }

        // --- Comparison ---

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FPW4 CmpGt(in FPW4 a, in FPW4 b)
        {
            if (IsAvx2Supported)
                return new FPW4(mm256_cmpgt_epi64(a.V256, b.V256));
            if (IsSse42Supported)
                return new FPW4(cmpgt_epi64(a.Lo, b.Lo), cmpgt_epi64(a.Hi, b.Hi));
            return new FPW4(
                a.L0 > b.L0 ? -1L : 0L,
                a.L1 > b.L1 ? -1L : 0L,
                a.L2 > b.L2 ? -1L : 0L,
                a.L3 > b.L3 ? -1L : 0L);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FPW4 CmpEq(in FPW4 a, in FPW4 b)
        {
            if (IsAvx2Supported)
                return new FPW4(mm256_cmpeq_epi64(a.V256, b.V256));
            if (IsSse41Supported)
                return new FPW4(cmpeq_epi64(a.Lo, b.Lo), cmpeq_epi64(a.Hi, b.Hi));
            return new FPW4(
                a.L0 == b.L0 ? -1L : 0L,
                a.L1 == b.L1 ? -1L : 0L,
                a.L2 == b.L2 ? -1L : 0L,
                a.L3 == b.L3 ? -1L : 0L);
        }

        // --- Blend / Select ---

        /// <summary>Selects b where mask is all-1s, a where mask is all-0s.</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FPW4 Blend(in FPW4 a, in FPW4 b, in FPW4 mask)
        {
            if (IsAvx2Supported)
                return new FPW4(mm256_blendv_epi8(a.V256, b.V256, mask.V256));
            if (IsSse41Supported)
                return new FPW4(
                    blendv_epi8(a.Lo, b.Lo, mask.Lo),
                    blendv_epi8(a.Hi, b.Hi, mask.Hi));
            return new FPW4(
                mask.L0 != 0 ? b.L0 : a.L0,
                mask.L1 != 0 ? b.L1 : a.L1,
                mask.L2 != 0 ? b.L2 : a.L2,
                mask.L3 != 0 ? b.L3 : a.L3);
        }

        // --- Min / Max ---

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FPW4 Max(in FPW4 a, in FPW4 b)
        {
            var gt = CmpGt(a, b);
            return Blend(b, a, gt);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FPW4 Min(in FPW4 a, in FPW4 b)
        {
            var gt = CmpGt(a, b);
            return Blend(a, b, gt);
        }

        // --- Bitwise ---

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FPW4 And(in FPW4 a, in FPW4 b)
        {
            if (IsAvx2Supported)
                return new FPW4(mm256_and_si256(a.V256, b.V256));
            if (IsSse2Supported)
                return new FPW4(and_si128(a.Lo, b.Lo), and_si128(a.Hi, b.Hi));
            return new FPW4(a.L0 & b.L0, a.L1 & b.L1, a.L2 & b.L2, a.L3 & b.L3);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FPW4 Or(in FPW4 a, in FPW4 b)
        {
            if (IsAvx2Supported)
                return new FPW4(mm256_or_si256(a.V256, b.V256));
            if (IsSse2Supported)
                return new FPW4(or_si128(a.Lo, b.Lo), or_si128(a.Hi, b.Hi));
            return new FPW4(a.L0 | b.L0, a.L1 | b.L1, a.L2 | b.L2, a.L3 | b.L3);
        }

        // --- Element access ---

        public FP this[int index]
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get
            {
                switch (index)
                {
                    case 0: return FP.FromRaw(L0);
                    case 1: return FP.FromRaw(L1);
                    case 2: return FP.FromRaw(L2);
                    case 3: return FP.FromRaw(L3);
                    default: throw new System.IndexOutOfRangeException();
                }
            }
        }

        // --- Operators ---

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FPW4 operator +(in FPW4 a, in FPW4 b) => Add(a, b);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FPW4 operator -(in FPW4 a, in FPW4 b) => Sub(a, b);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FPW4 operator *(in FPW4 a, in FPW4 b) => Mul(a, b);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FPW4 operator -(in FPW4 a) => Neg(a);
    }
}
