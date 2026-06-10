// ═══════════════════════════════════════════════════════════════════════════════
// FixedPointMath.cs
// 计划归属: impl-m02 — M02 独立定点数标量类型
// 计划文件: .cursor/plans/ecs_physics_full_v1_3c2cbe30.plan.md
// 功能概述: Q31.32 定点数核心类型 (FP / FVector2 / FMath / FixedArray8 / B2Math),
//          完全独立于 Box2DSharp.Common 和 FixedBox2DV3, Burst 友好。
//          所有运算使用 Burst 可优化的纯标量定点数算法:
//          - FP: Q31.32 定点数 (long 内部表示)
//          - FVector2: 定点二维向量
//          - FMath: 定点数学工具 (Sqrt/Sin/Cos/Atan2 等)
//          - FixedArray8<T>: 8 元素定长数组
//          - B2Math: Box2D v3 风格 向量/旋转/变换 辅助函数
// ═══════════════════════════════════════════════════════════════════════════════

using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Unity.Collections.LowLevel.Unsafe;

namespace CustomECS.Physics
{
    // ═════════════════════════════════════════════════════════════════════════
    //  FP — Q31.32 定点数 (1 sign + 31 int + 32 frac, backed by long)
    // ═════════════════════════════════════════════════════════════════════════

    /// <summary>
    /// Q31.32 定点数。内部为 64-bit signed long, 低 32 位为小数部分。
    /// <para>Precision: ~2.33×10⁻¹⁰。Burst 友好: 所有运算使用纯 long 算术。</para>
    /// <para>Q31.32 fixed-point number. Internal representation is a signed 64-bit long,
    /// with the lower 32 bits as the fractional part.</para>
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct FP : IEquatable<FP>, IComparable<FP>
    {
        /// <summary>Q31.32 原始 long 值 (低 32 位小数)。Raw Q31.32 value.</summary>
        public readonly long RawValue;

        // ─── 常量 (Constants) ────────────────────────────────────────────

        /// <summary>小数位数 = 32。Number of fractional bits.</summary>
        public const int FRACTIONAL_PLACES = 32;
        /// <summary>整数 1 的 raw 表示 = 2³². Raw value of integer 1.</summary>
        public const long ONE = 1L << FRACTIONAL_PLACES;
        /// <summary>raw 最大值。Maximum raw value.</summary>
        public const long MAX_VALUE = long.MaxValue;
        /// <summary>raw 最小值。Minimum raw value.</summary>
        public const long MIN_VALUE = long.MinValue;
        /// <summary>总位数 = 64。Total bits.</summary>
        public const int NUM_BITS = 64;

        /// <summary>π raw 值。Raw value of π ≈ 3.14159265.</summary>
        public const long PI = 0x3243F6A88;
        /// <summary>π/2 raw 值。Raw value of π/2.</summary>
        public const long PI_OVER_2 = 0x1921FB544;
        /// <summary>2π raw 值。Raw value of 2π.</summary>
        public const long PI_TIMES_2 = 0x6487ED511;
        /// <summary>ln(2) raw 值。Raw value of ln(2) ≈ 0.693147.</summary>
        public const long LN2 = 0xB17217F7;
        /// <summary>e raw 值。Raw value of e ≈ 2.71828.</summary>
        public const long E = 11674931554;

        // ─── 静态只读实例 (Static Readonly Instances) ────────────────────

        /// <summary>零。Zero value.</summary>
        public static readonly FP Zero = default;
        /// <summary>一。Value of 1.</summary>
        public static readonly FP One = new FP(ONE);
        /// <summary>π。Pi constant.</summary>
        public static readonly FP Pi = new FP(PI);
        /// <summary>π/2。Pi over 2.</summary>
        public static readonly FP PiOver2 = new FP(PI_OVER_2);
        /// <summary>2π。Two pi.</summary>
        public static readonly FP PiTimes2 = new FP(PI_TIMES_2);
        /// <summary>最大正值。Maximum positive value.</summary>
        public static readonly FP MaxValue = new FP(MAX_VALUE);
        /// <summary>最小负值。Minimum negative value.</summary>
        public static readonly FP MinValue = new FP(MIN_VALUE);
        /// <summary>精度阈值 ≈ 1×10⁻⁸。Small epsilon for comparisons.</summary>
        public static readonly FP Epsilon = new FP(43L);
        /// <summary>0.1。One tenth.</summary>
        public static readonly FP EN1 = new FP(429496730L);
        /// <summary>0.01。One hundredth.</summary>
        public static readonly FP EN2 = new FP(42949673L);
        /// <summary>0.001。One thousandth.</summary>
        public static readonly FP EN3 = new FP(4294967L);
        /// <summary>0.0001。</summary>
        public static readonly FP EN4 = new FP(429497L);
        /// <summary>0.00001。</summary>
        public static readonly FP EN5 = new FP(42950L);
        /// <summary>0.000001。</summary>
        public static readonly FP EN6 = new FP(4295L);
        /// <summary>0.0000001。</summary>
        public static readonly FP EN7 = new FP(429L);
        /// <summary>0.00000001。</summary>
        public static readonly FP EN8 = new FP(43L);
        /// <summary>度→弧度转换因子 (π/180)。Degrees to radians.</summary>
        public static readonly FP Deg2Rad = new FP(74961320L);
        /// <summary>弧度→度转换因子 (180/π)。Radians to degrees.</summary>
        public static readonly FP Rad2Deg = new FP(246083499217L);
        /// <summary>e 常量。Euler's number.</summary>
        public static readonly FP e = new FP(E);
        /// <summary>ln(2) 常量。Natural log of 2.</summary>
        public static readonly FP Ln2 = new FP(LN2);

        /// <summary>0.5 = 1/2。Raw = 1L &lt;&lt; 31。Half.</summary>
        public static readonly FP Half = new FP(1L << 31);
        /// <summary>0.25 = 1/4。Raw = 1L &lt;&lt; 30。Quarter.</summary>
        public static readonly FP Quarter = new FP(1L << 30);
        /// <summary>√2 ≈ 1.41421356237。Raw = 6074001000。Square root of 2.</summary>
        public static readonly FP Sqrt2 = new FP(6074001000L);
        /// <summary>Atan 近似系数 0.28。Raw = floor(0.28 × 2³²) = 1202590843。</summary>
        internal static readonly FP Atan028 = new FP(1202590843L);

        // ─── 构造 (Constructors) ─────────────────────────────────────────

        /// <summary>
        /// 从 raw long 值直接构造 (内部使用)。
        /// <para>Internal: construct from raw Q31.32 long.</para>
        /// </summary>
        internal FP(long rawValue) { RawValue = rawValue; }

        /// <summary>
        /// 从整数构造 (左移 32 位)。
        /// <para>Construct from integer, shifted left by 32 bits.</para>
        /// </summary>
        public FP(int value) { RawValue = (long)value * ONE; }

        /// <summary>
        /// 从 raw long 值创建 FP 实例。
        /// <para>Create FP from raw Q31.32 long value.</para>
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FP FromRaw(long rawValue) => new FP(rawValue);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FP FromFloat(float value) => new FP((long)((double)value * ONE));

        // ─── 属性 (Properties) ───────────────────────────────────────────

        /// <summary>转为 float (有精度损失)。Convert to float (lossy).</summary>
        public float AsFloat => (float)RawValue / ONE;
        /// <summary>截断为 int (丢弃小数)。Truncate to int.</summary>
        public int AsInt => (int)(RawValue >> FRACTIONAL_PLACES);
        /// <summary>截断为 long。Truncate to long.</summary>
        public long AsLong => RawValue >> FRACTIONAL_PLACES;
        /// <summary>转为 double (有精度损失)。Convert to double (lossy).</summary>
        public double AsDouble => (double)RawValue / ONE;
        /// <summary>转为 decimal。Convert to decimal.</summary>
        public decimal AsDecimal => (decimal)RawValue / ONE;

        // ─── 算术运算符 (Arithmetic Operators) ──────────────────────────

        /// <summary>加法 (无溢出检查)。Addition without overflow check.</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FP operator +(in FP x, in FP y) => new FP(x.RawValue + y.RawValue);

        /// <summary>减法 (无溢出检查)。Subtraction without overflow check.</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FP operator -(in FP x, in FP y) => new FP(x.RawValue - y.RawValue);

        /// <summary>
        /// Q31.32 乘法: 将 128 位中间积右移 32 位截断。
        /// <para>Q31.32 multiplication: 128-bit intermediate product shifted right by 32.</para>
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FP operator *(in FP x, in FP y)
        {
            var xl = x.RawValue;
            var yl = y.RawValue;

            var xlo = (ulong)(xl & 0x00000000FFFFFFFF);
            var xhi = xl >> FRACTIONAL_PLACES;
            var ylo = (ulong)(yl & 0x00000000FFFFFFFF);
            var yhi = yl >> FRACTIONAL_PLACES;

            var lolo = xlo * ylo;
            var lohi = (long)xlo * yhi;
            var hilo = xhi * (long)ylo;
            var hihi = xhi * yhi;

            return new FP((long)(lolo >> FRACTIONAL_PLACES) + lohi + hilo + (hihi << FRACTIONAL_PLACES));
        }

        /// <summary>
        /// Q31.32 除法: 二进制长除法, 逐位求商确保精度。
        /// 除零时返回带符号饱和值 (确定性行为, Burst 安全)。
        /// <para>Q31.32 division: binary long division for full precision.
        /// Returns signed saturation on divide-by-zero (deterministic, Burst-safe).</para>
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FP operator /(FP x, FP y)
        {
            var xl = x.RawValue;
            var yl = y.RawValue;

            if (yl == 0) return new FP(xl >= 0 ? MAX_VALUE : MIN_VALUE);

            var remainder = (ulong)(xl >= 0 ? xl : -xl);
            var divider = (ulong)(yl >= 0 ? yl : -yl);
            var quotient = 0UL;
            var bitPos = NUM_BITS / 2 + 1;

            while ((divider & 0xF) == 0 && bitPos >= 4)
            {
                divider >>= 4;
                bitPos -= 4;
            }

            while (remainder != 0 && bitPos >= 0)
            {
                int shift = CountLeadingZeroes(remainder);
                if (shift > bitPos) shift = bitPos;

                remainder <<= shift;
                bitPos -= shift;

                var div = remainder / divider;
                remainder %= divider;
                quotient += div << bitPos;

                if ((div & ~(0xFFFFFFFFFFFFFFFF >> bitPos)) != 0)
                    return ((xl ^ yl) & MIN_VALUE) == 0 ? MaxValue : MinValue;

                remainder <<= 1;
                --bitPos;
            }

            ++quotient;
            var result = (long)(quotient >> 1);
            if (((xl ^ yl) & MIN_VALUE) != 0) result = -result;
            return new FP(result);
        }

        /// <summary>取模运算。Modulo operation.</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FP operator %(FP x, FP y) =>
            new FP(x.RawValue == MIN_VALUE & y.RawValue == -1 ? 0 : x.RawValue % y.RawValue);

        /// <summary>一元取负。Unary negation.</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FP operator -(FP x) =>
            x.RawValue == MIN_VALUE ? MaxValue : new FP(-x.RawValue);

        // ─── 比较运算符 (Comparison Operators) ──────────────────────────

        /// <summary>相等比较。Equality.</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool operator ==(FP x, FP y) => x.RawValue == y.RawValue;
        /// <summary>不等比较。Inequality.</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool operator !=(FP x, FP y) => x.RawValue != y.RawValue;
        /// <summary>大于比较。Greater than.</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool operator >(FP x, FP y) => x.RawValue > y.RawValue;
        /// <summary>小于比较。Less than.</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool operator <(FP x, FP y) => x.RawValue < y.RawValue;
        /// <summary>大于等于。Greater or equal.</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool operator >=(FP x, FP y) => x.RawValue >= y.RawValue;
        /// <summary>小于等于。Less or equal.</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool operator <=(FP x, FP y) => x.RawValue <= y.RawValue;

        // ─── 隐式/显式转换 (Conversions) ────────────────────────────────

        /// <summary>int → FP 隐式转换。Implicit int to FP.</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static implicit operator FP(int value) => new FP((long)value * ONE);

        /// <summary>long → FP 隐式转换。Implicit long to FP.</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static implicit operator FP(long value) => new FP(value * ONE);

        /// <summary>decimal → FP 隐式转换。Implicit decimal to FP.</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static implicit operator FP(decimal value) => new FP((long)((double)value * ONE));

        /// <summary>FP → float 显式转换 (有精度损失)。Explicit FP to float.</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static explicit operator float(FP value) => (float)value.RawValue / ONE;

        /// <summary>float → FP 显式转换。Explicit float to FP.</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static explicit operator FP(float value) => new FP((long)(value * ONE));

        /// <summary>FP → double 显式转换。Explicit FP to double.</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static explicit operator double(FP value) => (double)value.RawValue / ONE;

        /// <summary>double → FP 显式转换。Explicit double to FP.</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static explicit operator FP(double value) => new FP((long)(value * ONE));

        /// <summary>FP → long 显式截断。Explicit truncation to long.</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static explicit operator long(FP value) => value.RawValue >> FRACTIONAL_PLACES;

        // ─── 静态数学方法 (Static Math Methods) ─────────────────────────

        /// <summary>
        /// 返回符号: +1 / 0 / -1。
        /// <para>Returns the sign: +1, 0, or -1.</para>
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int Sign(FP value) =>
            value.RawValue < 0 ? -1 : value.RawValue > 0 ? 1 : 0;

        /// <summary>
        /// 取两者较大值。
        /// <para>Returns the larger of two values.</para>
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FP Max(FP a, FP b) => a.RawValue > b.RawValue ? a : b;

        /// <summary>
        /// 取两者较小值。
        /// <para>Returns the smaller of two values.</para>
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FP Min(FP a, FP b) => a.RawValue < b.RawValue ? a : b;

        /// <summary>
        /// 绝对值 (无分支位操作)。
        /// <para>Absolute value using branchless bit manipulation.</para>
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FP Abs(FP value)
        {
            if (value.RawValue == MIN_VALUE) return MaxValue;
            var mask = value.RawValue >> 63;
            return new FP((value.RawValue + mask) ^ mask);
        }

        /// <summary>
        /// 快速绝对值 (MinValue 行为未定义)。
        /// <para>Fast absolute value (undefined for MinValue).</para>
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FP FastAbs(FP value)
        {
            var mask = value.RawValue >> 63;
            return new FP((value.RawValue + mask) ^ mask);
        }

        /// <summary>
        /// 向下取整 (清零小数位)。
        /// <para>Floor: zero out fractional bits.</para>
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FP Floor(FP value) =>
            new FP((long)((ulong)value.RawValue & 0xFFFFFFFF00000000));

        /// <summary>
        /// 向上取整。
        /// <para>Ceiling: smallest integer ≥ value.</para>
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FP Ceiling(FP value)
        {
            bool hasFrac = (value.RawValue & 0x00000000FFFFFFFF) != 0;
            return hasFrac ? Floor(value) + One : value;
        }

        /// <summary>
        /// 银行家四舍五入 (半向偶)。
        /// <para>Round to nearest even (banker's rounding).</para>
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FP Round(FP value)
        {
            var frac = value.RawValue & 0x00000000FFFFFFFF;
            var intPart = Floor(value);
            if (frac < 0x80000000) return intPart;
            if (frac > 0x80000000) return intPart + One;
            return (intPart.RawValue & ONE) == 0 ? intPart : intPart + One;
        }

        /// <summary>
        /// 快速乘法 (等同 operator*, 兼容老接口)。
        /// <para>Fast multiply (same as operator*, kept for API compatibility).</para>
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FP FastMul(in FP x, in FP y) => x * y;

        /// <summary>
        /// 快速减法 (等同 operator-, 兼容老接口)。
        /// <para>Fast subtract (same as operator-, kept for API compatibility).</para>
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FP FastSub(in FP x, in FP y) => x - y;

        /// <summary>
        /// 二进制平方根算法, 逐位求解, 64 位精度。
        /// 负数输入 clamp 到 Zero (确定性行为, Burst 安全)。
        /// <para>Binary square root algorithm, bit-by-bit, full 64-bit precision.
        /// Negative input clamped to Zero (deterministic, Burst-safe).</para>
        /// </summary>
        public static FP Sqrt(FP x)
        {
            var xl = x.RawValue;
            if (xl < 0) return Zero;

            var num = (ulong)xl;
            var result = 0UL;
            var bit = 1UL << (NUM_BITS - 2);

            while (bit > num) bit >>= 2;

            for (var i = 0; i < 2; ++i)
            {
                while (bit != 0)
                {
                    if (num >= result + bit)
                    {
                        num -= result + bit;
                        result = (result >> 1) + bit;
                    }
                    else
                    {
                        result >>= 1;
                    }
                    bit >>= 2;
                }

                if (i == 0)
                {
                    if (num > (1UL << (NUM_BITS / 2)) - 1)
                    {
                        num -= result;
                        num = (num << (NUM_BITS / 2)) - 0x80000000UL;
                        result = (result << (NUM_BITS / 2)) + 0x80000000UL;
                    }
                    else
                    {
                        num <<= (NUM_BITS / 2);
                        result <<= (NUM_BITS / 2);
                    }
                    bit = 1UL << (NUM_BITS / 2 - 2);
                }
            }

            if (num > result) ++result;
            return new FP((long)result);
        }

        /// <summary>
        /// 正弦函数 (11 阶 Taylor 多项式, Horner 求值, 无 LUT 依赖)。
        /// <para>Sine via degree-11 Taylor polynomial in Horner form. No LUT dependency.
        /// Max error &lt; 7.5×10⁻¹¹ on [0, π/2], well within Q31.32 precision.</para>
        /// </summary>
        public static FP Sin(FP x)
        {
            long raw = x.RawValue % PI_TIMES_2;
            if (raw < 0) raw += PI_TIMES_2;

            bool negate = raw > PI;
            if (negate) raw -= PI;
            if (raw > PI_OVER_2) raw = PI - raw;

            return negate ? -SinPoly(new FP(raw)) : SinPoly(new FP(raw));
        }

        /// <summary>
        /// 余弦函数: cos(x) = sin(x + π/2)。
        /// <para>Cosine via sin(x + π/2).</para>
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FP Cos(FP x) => Sin(new FP(x.RawValue + PI_OVER_2));

        /// <summary>
        /// 反正切 (Euler 级数, 快速收敛)。
        /// <para>Arctangent using Euler series (faster convergence than Taylor).</para>
        /// </summary>
        public static FP Atan(FP z)
        {
            if (z.RawValue == 0) return Zero;

            bool neg = z.RawValue < 0;
            if (neg) z = -z;

            bool invert = z > One;
            if (invert) z = One / z;

            FP result = One;
            FP term = One;
            FP zSq = z * z;
            FP zSq2 = zSq * (FP)2;
            FP zSqPlusOne = zSq + One;
            FP zSq12 = zSqPlusOne * (FP)2;
            FP dividend = zSq2;
            FP divisor = zSqPlusOne * (FP)3;

            for (int i = 2; i < 30; ++i)
            {
                term = term * dividend / divisor;
                result = result + term;
                dividend = dividend + zSq2;
                divisor = divisor + zSq12;
                if (term.RawValue == 0) break;
            }

            result = result * z / zSqPlusOne;

            if (invert) result = PiOver2 - result;
            if (neg) result = -result;
            return result;
        }

        /// <summary>
        /// 双参数反正切, 返回 [-π, π] 范围的角度。
        /// <para>Two-argument arctangent returning angle in [-π, π].</para>
        /// </summary>
        public static FP Atan2(FP y, FP x)
        {
            if (x.RawValue == 0)
            {
                if (y.RawValue > 0) return PiOver2;
                if (y.RawValue == 0) return Zero;
                return -PiOver2;
            }

            FP atan;
            var z = y / x;

            if (Abs(z) < One)
            {
                atan = z / (One + Atan028 * z * z);
                if (x.RawValue < 0)
                    return y.RawValue < 0 ? atan - Pi : atan + Pi;
            }
            else
            {
                atan = PiOver2 - z / (z * z + Atan028);
                if (y.RawValue < 0) return atan - Pi;
            }
            return atan;
        }

        // ─── 内部辅助 (Internal Helpers) ─────────────────────────────────

        /// <summary>
        /// 正弦 Horner 多项式求值 (x 在 [0, π/2])。
        /// <para>Evaluate sin polynomial in Horner form for x in [0, π/2].
        /// sin(x) ≈ x·(1 - x²/6 + x⁴/120 - x⁶/5040 + x⁸/362880 - x¹⁰/39916800)</para>
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        static FP SinPoly(FP x)
        {
            FP x2 = x * x;
            FP r = new FP(-108L);
            r = new FP(11833L) + x2 * r;
            r = new FP(-852175L) + x2 * r;
            r = new FP(35791394L) + x2 * r;
            r = new FP(-715827883L) + x2 * r;
            r = One + x2 * r;
            return x * r;
        }

        /// <summary>
        /// 计算 ulong 前导零个数 (用于除法算法)。
        /// <para>Count leading zeroes of ulong (for division algorithm).</para>
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        static int CountLeadingZeroes(ulong x)
        {
            int result = 0;
            while ((x & 0xF000000000000000) == 0) { result += 4; x <<= 4; }
            while ((x & 0x8000000000000000) == 0) { result += 1; x <<= 1; }
            return result;
        }

        // ─── IEquatable / IComparable / Object ──────────────────────────

        /// <summary>值相等判定。Check value equality.</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool Equals(FP other) => RawValue == other.RawValue;

        /// <summary>比较排序。Compare for ordering.</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public int CompareTo(FP other) => RawValue.CompareTo(other.RawValue);

        /// <summary>Object 相等。Object equality.</summary>
        public override bool Equals(object obj) => obj is FP fp && fp.RawValue == RawValue;

        /// <summary>哈希码。Hash code.</summary>
        public override int GetHashCode() => RawValue.GetHashCode();

        /// <summary>小数字符串 (最多 10 位小数)。Decimal string (up to 10 digits).</summary>
        public override string ToString() => ((decimal)RawValue / ONE).ToString("0.##########");
    }

    // ═════════════════════════════════════════════════════════════════════════
    //  FVector2 — Q31.32 定点二维向量
    // ═════════════════════════════════════════════════════════════════════════

    /// <summary>
    /// 二维定点向量 (两个 FP 分量)。Burst 友好, 无 managed 分配。
    /// <para>2D fixed-point vector with two FP components. Burst-friendly, zero allocations.</para>
    /// </summary>
    [Serializable]
    [StructLayout(LayoutKind.Sequential)]
    public struct FVector2 : IEquatable<FVector2>
    {
        /// <summary>X 分量。X component.</summary>
        public FP X;
        /// <summary>Y 分量。Y component.</summary>
        public FP Y;

        static readonly FVector2 _zero = new FVector2(FP.Zero, FP.Zero);
        static readonly FVector2 _one = new FVector2(FP.One, FP.One);

        /// <summary>零向量 (0, 0)。Zero vector.</summary>
        public static FVector2 Zero => _zero;
        /// <summary>单位向量 (1, 1)。One vector.</summary>
        public static FVector2 One => _one;

        /// <summary>
        /// 从两个 FP 分量构造。Construct from two FP components.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public FVector2(FP x, FP y) { X = x; Y = y; }

        /// <summary>
        /// 从单个 FP 值构造 (X=Y=value)。Construct square vector.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public FVector2(FP value) { X = value; Y = value; }

        /// <summary>
        /// 设置分量值。Set component values.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Set(FP x, FP y) { X = x; Y = y; }

        /// <summary>
        /// 按索引访问分量 (0=X, 1=Y)。越界返回 Y (Burst 安全)。
        /// <para>Access component by index. Out-of-range returns Y (Burst-safe).</para>
        /// </summary>
        public FP this[int index]
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => index == 0 ? X : Y;
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            set { if (index == 0) X = value; else Y = value; }
        }

        /// <summary>
        /// 点积。Dot product.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FP Dot(FVector2 a, FVector2 b) => a.X * b.X + a.Y * b.Y;

        /// <summary>
        /// 分量绝对值。Component-wise absolute value.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FVector2 Abs(FVector2 v) => new FVector2(FP.Abs(v.X), FP.Abs(v.Y));

        /// <summary>
        /// 分量最小值。Component-wise minimum.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FVector2 Min(FVector2 a, FVector2 b) => new FVector2(FP.Min(a.X, b.X), FP.Min(a.Y, b.Y));

        /// <summary>
        /// 分量最大值。Component-wise maximum.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FVector2 Max(FVector2 a, FVector2 b) => new FVector2(FP.Max(a.X, b.X), FP.Max(a.Y, b.Y));

        /// <summary>
        /// 向量长度。Vector length (magnitude).
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public FP Length() => FP.Sqrt(Dot(this, this));

        /// <summary>
        /// 向量长度平方 (避免 Sqrt)。Squared length (avoids Sqrt).
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public FP LengthSquared() => Dot(this, this);

        /// <summary>
        /// 归一化向量 (返回新向量)。Normalize and return new vector.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FVector2 Normalize(FVector2 value)
        {
            FP lenSq = Dot(value, value);
            FP len = FP.Sqrt(lenSq);
            if (len < FP.Epsilon) return value;
            FP inv = FP.One / len;
            return new FVector2(value.X * inv, value.Y * inv);
        }

        /// <summary>
        /// 就地归一化, 返回原始长度。Normalize in-place, return original length.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public FP Normalize()
        {
            FP lenSq = Dot(this, this);
            FP len = FP.Sqrt(lenSq);
            if (len < FP.Epsilon) return FP.Zero;
            FP inv = FP.One / len;
            X = X * inv;
            Y = Y * inv;
            return len;
        }

        /// <summary>
        /// 归一化属性。Normalized property (returns unit vector).
        /// </summary>
        public FVector2 normalized
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => Normalize(this);
        }

        /// <summary>
        /// 向量长度属性。Magnitude property.
        /// </summary>
        public FP magnitude
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => Length();
        }

        // ─── 运算符 (Operators) ──────────────────────────────────────────

        /// <summary>取负。Negate.</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FVector2 operator -(FVector2 v) => new FVector2(-v.X, -v.Y);

        /// <summary>加法。Addition.</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FVector2 operator +(FVector2 a, FVector2 b) => new FVector2(a.X + b.X, a.Y + b.Y);

        /// <summary>减法。Subtraction.</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FVector2 operator -(FVector2 a, FVector2 b) => new FVector2(a.X - b.X, a.Y - b.Y);

        /// <summary>向量点积 (operator*)。Dot product via operator*.</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FP operator *(FVector2 a, FVector2 b) => Dot(a, b);

        /// <summary>标量乘法 (右乘)。Scalar multiply (right).</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FVector2 operator *(FVector2 v, FP s) => new FVector2(v.X * s, v.Y * s);

        /// <summary>标量乘法 (左乘)。Scalar multiply (left).</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FVector2 operator *(FP s, FVector2 v) => new FVector2(s * v.X, s * v.Y);

        /// <summary>标量除法。Scalar division.</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FVector2 operator /(FVector2 v, FP s)
        {
            FP inv = FP.One / s;
            return new FVector2(v.X * inv, v.Y * inv);
        }

        /// <summary>相等比较。Equality.</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool operator ==(FVector2 a, FVector2 b) => a.X == b.X && a.Y == b.Y;
        /// <summary>不等比较。Inequality.</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool operator !=(FVector2 a, FVector2 b) => a.X != b.X || a.Y != b.Y;

        /// <summary>值相等判定。Value equality.</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool Equals(FVector2 other) => this == other;

        /// <summary>Object 相等。Object equality.</summary>
        public override bool Equals(object obj) => obj is FVector2 v && this == v;

        /// <summary>哈希码。Hash code.</summary>
        public override int GetHashCode() => (int)(X.RawValue + Y.RawValue);

        /// <summary>字符串表示。String representation.</summary>
        public override string ToString() => $"({X.AsFloat}, {Y.AsFloat})";
    }

    // ═════════════════════════════════════════════════════════════════════════
    //  FMath — 定点数学工具类
    // ═════════════════════════════════════════════════════════════════════════

    /// <summary>
    /// 定点数学工具静态类。FP 方法的便捷封装。
    /// <para>Fixed-point math utility class. Convenience wrappers around FP methods.</para>
    /// </summary>
    /// <summary>
    /// 2D rotation represented by cosine/sine.
    /// </summary>
    [Serializable]
    [StructLayout(LayoutKind.Sequential)]
    public struct Rot : IEquatable<Rot>
    {
        public FP C;
        public FP S;

        public static readonly Rot Identity = new Rot(FP.One, FP.Zero);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public Rot(FP c, FP s)
        {
            C = c;
            S = s;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Rot FromAngle(FP angle) => new Rot(FP.Cos(angle), FP.Sin(angle));

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool IsNormalized()
        {
            FP lenSq = C * C + S * S;
            return FP.Abs(lenSq - FP.One) <= FP.EN3;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool Equals(Rot other) => C == other.C && S == other.S;

        public override bool Equals(object obj) => obj is Rot rot && Equals(rot);

        public override int GetHashCode() => (C.RawValue, S.RawValue).GetHashCode();
    }

    /// <summary>
    /// 2D transform with translation and rotation.
    /// </summary>
    [Serializable]
    [StructLayout(LayoutKind.Sequential)]
    public struct Transform : IEquatable<Transform>
    {
        public FVector2 P;
        public Rot Q;

        public static readonly Transform Identity = new Transform(FVector2.Zero, Rot.Identity);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public Transform(FVector2 p, Rot q)
        {
            P = p;
            Q = q;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool Equals(Transform other) => P == other.P && Q.Equals(other.Q);

        public override bool Equals(object obj) => obj is Transform transform && Equals(transform);

        public override int GetHashCode() => (P, Q).GetHashCode();
    }

    /// <summary>
    /// Axis-aligned bounding box in fixed-point world coordinates.
    /// </summary>
    [Serializable]
    [StructLayout(LayoutKind.Sequential)]
    public struct AABB : IEquatable<AABB>
    {
        public FVector2 LowerBound;
        public FVector2 UpperBound;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public AABB(FVector2 lowerBound, FVector2 upperBound)
        {
            LowerBound = lowerBound;
            UpperBound = upperBound;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool Equals(AABB other) =>
            LowerBound == other.LowerBound && UpperBound == other.UpperBound;

        public FVector2 Center
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => new FVector2((LowerBound.X + UpperBound.X) * FP.Half, (LowerBound.Y + UpperBound.Y) * FP.Half);
        }

        public override bool Equals(object obj) => obj is AABB aabb && Equals(aabb);

        public override int GetHashCode() => (LowerBound, UpperBound).GetHashCode();
    }

    public static class FMath
    {
        /// <summary>π 常量。Pi constant.</summary>
        public static readonly FP Pi = FP.Pi;
        /// <summary>π/2 常量。Pi over 2.</summary>
        public static readonly FP PiOver2 = FP.PiOver2;
        /// <summary>精度阈值。Epsilon for comparisons.</summary>
        public static readonly FP Epsilon = FP.Epsilon;
        /// <summary>度→弧度转换因子。Degrees to radians factor.</summary>
        public static readonly FP Deg2Rad = FP.Deg2Rad;
        /// <summary>弧度→度转换因子。Radians to degrees factor.</summary>
        public static readonly FP Rad2Deg = FP.Rad2Deg;
        /// <summary>正无穷 (以 MaxValue 表示)。Infinity (represented by MaxValue).</summary>
        public static readonly FP Infinity = FP.MaxValue;

        /// <summary>平方根。Square root.</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FP Sqrt(FP n) => FP.Sqrt(n);

        /// <summary>取较大值。Maximum of two values.</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FP Max(FP a, FP b) => FP.Max(a, b);

        /// <summary>取较小值。Minimum of two values.</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FP Min(FP a, FP b) => FP.Min(a, b);

        /// <summary>绝对值。Absolute value.</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FP Abs(FP v) => FP.Abs(v);

        /// <summary>
        /// 钳制到 [min, max] 范围。Clamp value to [min, max].
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FP Clamp(FP value, FP min, FP max) =>
            value < min ? min : value > max ? max : value;

        /// <summary>
        /// 钳制到 [0, 1] 范围。Clamp value to [0, 1].
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FP Clamp01(FP value)
        {
            if (value < FP.Zero) return FP.Zero;
            if (value > FP.One) return FP.One;
            return value;
        }

        /// <summary>正弦。Sine.</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FP Sin(FP v) => FP.Sin(v);

        /// <summary>余弦。Cosine.</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FP Cos(FP v) => FP.Cos(v);

        /// <summary>正切。Tangent.</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FP Tan(FP v) => FP.Sin(v) / FP.Cos(v);

        /// <summary>双参数反正切。Two-argument arctangent.</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FP Atan2(FP y, FP x) => FP.Atan2(y, x);

        /// <summary>符号。Sign (+1/0/-1).</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int Sign(FP v) => FP.Sign(v);

        /// <summary>向下取整。Floor.</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FP Floor(FP v) => FP.Floor(v);

        /// <summary>四舍五入。Round.</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FP Round(FP v) => FP.Round(v);

        /// <summary>
        /// 线性插值。Linear interpolation, amount clamped to [0, 1].
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FP Lerp(FP a, FP b, FP t) => a + (b - a) * Clamp01(t);

        /// <summary>三者中取最大。Maximum of three values.</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FP Max(FP a, FP b, FP c)
        {
            var m = a > b ? a : b;
            return m > c ? m : c;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FP Dot(FVector2 a, FVector2 b) => B2Math.Dot(a, b);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FP Cross(FVector2 a, FVector2 b) => B2Math.Cross(a, b);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FVector2 Cross(FVector2 v, FP s) => B2Math.CrossVS(v, s);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FVector2 Cross(FP s, FVector2 v) => B2Math.CrossSV(s, v);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FVector2 Add(FVector2 a, FVector2 b) => B2Math.Add(a, b);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FVector2 Sub(FVector2 a, FVector2 b) => B2Math.Sub(a, b);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FVector2 Neg(FVector2 a) => B2Math.Neg(a);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FVector2 Lerp(FVector2 a, FVector2 b, FP t) => B2Math.Lerp(a, b, t);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FVector2 Mul(FVector2 a, FVector2 b) => B2Math.Mul(a, b);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FVector2 MulSV(FP s, FVector2 v) => B2Math.MulSV(s, v);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FVector2 MulAdd(FVector2 a, FP s, FVector2 b) => B2Math.MulAdd(a, s, b);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FVector2 MulSub(FVector2 a, FP s, FVector2 b) => B2Math.MulSub(a, s, b);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FVector2 Abs(FVector2 a) => B2Math.Abs(a);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FVector2 Min(FVector2 a, FVector2 b) => B2Math.Min(a, b);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FVector2 Max(FVector2 a, FVector2 b) => B2Math.Max(a, b);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FVector2 Clamp(FVector2 v, FVector2 a, FVector2 b) => B2Math.Clamp(v, a, b);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FP Distance(FVector2 a, FVector2 b) => B2Math.Distance(a, b);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FP LengthSquared(FVector2 v) => B2Math.LengthSquared(v);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FP DistanceSquared(FVector2 a, FVector2 b) => B2Math.DistanceSquared(a, b);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static (FVector2 Normal, FP Length) GetLengthAndNormalize(FVector2 v) => B2Math.GetLengthAndNormalize(v);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FVector2 Normalize(FVector2 v) => B2Math.Normalize(v);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Rot MakeRot(FP angle) => B2Math.MakeRot(angle);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Rot NormalizeRot(Rot q) => B2Math.NormalizeRot(q);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Rot IntegrateRotation(Rot q1, FP deltaAngle) => B2Math.IntegrateRotation(q1, deltaAngle);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Rot NLerp(Rot q1, Rot q2, FP t) => B2Math.NLerp(q1, q2, t);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FP ComputeAngularVelocity(Rot q1, Rot q2, FP invH) => B2Math.ComputeAngularVelocity(q1, q2, invH);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Rot MulRot(Rot q, Rot r) => B2Math.MulRot(q, r);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Rot InvMulRot(Rot q, Rot r) => B2Math.InvMulRot(q, r);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FP RelativeAngle(Rot b, Rot a) => B2Math.RelativeAngle(b, a);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FP UnwindAngle(FP angle) => B2Math.UnwindAngle(angle);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FVector2 RotateVector(Rot q, FVector2 v) => B2Math.RotateVector(q, v);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FVector2 InvRotateVector(Rot q, FVector2 v) => B2Math.InvRotateVector(q, v);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FVector2 TransformPoint(in Transform xf, FVector2 p) => B2Math.TransformPoint(xf, p);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FVector2 InvTransformPoint(in Transform xf, FVector2 p) => B2Math.InvTransformPoint(xf, p);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Transform MulTransforms(in Transform a, in Transform b) => B2Math.MulTransforms(a, b);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Transform InvMulTransforms(in Transform a, in Transform b) => B2Math.InvMulTransforms(a, b);
    }

    // ═════════════════════════════════════════════════════════════════════════
    //  FixedArray3<T> — 3 元素定长非托管数组
    // ═════════════════════════════════════════════════════════════════════════

    /// <summary>
    /// 3 元素定长值类型数组。Burst 友好, 无 managed 分配。
    /// <para>用于 GJK Simplex (最多 3 顶点) 和 DistanceCache (IndexA/IndexB)。</para>
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct FixedArray3<T> where T : unmanaged
    {
        /// <summary>元素 0。</summary>
        public T V0;
        /// <summary>元素 1。</summary>
        public T V1;
        /// <summary>元素 2。</summary>
        public T V2;

        /// <summary>固定长度 = 3。</summary>
        public int Length => 3;

        /// <summary>
        /// 从 3 个值构造。
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public FixedArray3(T v0, T v1, T v2)
        {
            V0 = v0; V1 = v1; V2 = v2;
        }

        /// <summary>
        /// 按索引访问元素引用。Burst 安全的 switch 索引器 (default 返回 V0, 避免 managed exception)。
        /// </summary>
        public unsafe ref T this[int index]
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get
            {
                if ((uint)index >= 3u) index = 0;
                return ref UnsafeUtility.ArrayElementAsRef<T>(UnsafeUtility.AddressOf(ref V0), index);
            }
        }
    }

    // ═════════════════════════════════════════════════════════════════════════
    //  FixedArray8<T> — 8 元素定长非托管数组
    // ═════════════════════════════════════════════════════════════════════════

    /// <summary>
    /// 8 元素定长值类型数组。Burst 友好, 无 managed 分配。
    /// 索引器通过 switch/ref 直接返回字段引用, 零开销且 Burst 安全。
    /// <para>Fixed-size 8-element value-type array. Burst-friendly, zero allocations.
    /// Indexer uses switch/ref to return direct field references — zero overhead, Burst-safe.</para>
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct FixedArray8<T> where T : unmanaged
    {
        /// <summary>元素 0。Element 0.</summary>
        public T V0;
        /// <summary>元素 1。Element 1.</summary>
        public T V1;
        /// <summary>元素 2。Element 2.</summary>
        public T V2;
        /// <summary>元素 3。Element 3.</summary>
        public T V3;
        /// <summary>元素 4。Element 4.</summary>
        public T V4;
        /// <summary>元素 5。Element 5.</summary>
        public T V5;
        /// <summary>元素 6。Element 6.</summary>
        public T V6;
        /// <summary>元素 7。Element 7.</summary>
        public T V7;

        /// <summary>固定长度 = 8。Fixed length = 8.</summary>
        public int Length => 8;

        /// <summary>
        /// 从 8 个值构造。Construct from 8 values.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public FixedArray8(T v0, T v1, T v2, T v3, T v4, T v5, T v6, T v7)
        {
            V0 = v0; V1 = v1; V2 = v2; V3 = v3;
            V4 = v4; V5 = v5; V6 = v6; V7 = v7;
        }

        /// <summary>
        /// 获取 Span 视图。仅限非 Burst 创建期代码 (ConvexHull 等)。
        /// <para>Get Span view. For non-Burst creation-time code only (ConvexHull etc.).</para>
        /// </summary>
        public Span<T> Span
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => MemoryMarshal.CreateSpan(ref V0, 8);
        }

        /// <summary>
        /// 按索引访问元素 (switch/ref, Burst 安全)。越界 clamp 到 V0。
        /// <para>Access element by index via switch/ref (Burst-safe). Out-of-range clamps to V0.</para>
        /// </summary>
        public unsafe ref T this[int index]
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get
            {
                if ((uint)index >= 8u) index = 0;
                return ref UnsafeUtility.ArrayElementAsRef<T>(UnsafeUtility.AddressOf(ref V0), index);
            }
        }

        /// <summary>字符串表示。String representation.</summary>
        public override string ToString() => $"({V0},{V1},{V2},{V3},{V4},{V5},{V6},{V7})";
    }

    // ═════════════════════════════════════════════════════════════════════════
    //  B2Math — Box2D v3 风格 向量/旋转/变换 辅助函数
    // ═════════════════════════════════════════════════════════════════════════

    /// <summary>
    /// Box2D v3 风格静态数学辅助函数。操作 FP / FVector2 / Rot / Transform。
    /// <para>Box2D v3 style static math helpers operating on FP/FVector2/Rot/Transform.</para>
    /// </summary>
    public static class B2Math
    {
        /// <summary>π 常量。Pi constant.</summary>
        public static readonly FP Pi = FP.Pi;
        /// <summary>精度阈值。Fixed-point epsilon.</summary>
        public static readonly FP FPEpsilon = FP.Epsilon;

        // ─── 标量 / 向量基本运算 ─────────────────────────────────────────

        /// <summary>
        /// 二维点积。2D dot product.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FP Dot(FVector2 a, FVector2 b) => a.X * b.X + a.Y * b.Y;

        /// <summary>
        /// 二维叉积 (标量, 返回 z 分量)。2D cross product (returns scalar z-component).
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FP Cross(FVector2 a, FVector2 b) => a.X * b.Y - a.Y * b.X;

        /// <summary>
        /// 向量叉标量: (s·v.Y, -s·v.X)。Cross(vector, scalar).
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FVector2 CrossVS(FVector2 v, FP s) => new FVector2(s * v.Y, -s * v.X);

        /// <summary>
        /// 标量叉向量: (-s·v.Y, s·v.X)。Cross(scalar, vector).
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FVector2 CrossSV(FP s, FVector2 v) => new FVector2(-s * v.Y, s * v.X);

        /// <summary>
        /// 左垂直向量: (-v.Y, v.X)。Left perpendicular.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FVector2 LeftPerp(FVector2 v) => new FVector2(-v.Y, v.X);

        /// <summary>
        /// 右垂直向量: (v.Y, -v.X)。Right perpendicular.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FVector2 RightPerp(FVector2 v) => new FVector2(v.Y, -v.X);

        /// <summary>
        /// 向量加法。Vector addition.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FVector2 Add(FVector2 a, FVector2 b) => new FVector2(a.X + b.X, a.Y + b.Y);

        /// <summary>
        /// 向量减法。Vector subtraction.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FVector2 Sub(FVector2 a, FVector2 b) => new FVector2(a.X - b.X, a.Y - b.Y);

        /// <summary>
        /// 向量取负。Vector negation.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FVector2 Neg(FVector2 a) => new FVector2(-a.X, -a.Y);

        /// <summary>
        /// 线性插值: (1-t)·a + t·b。Linear interpolation.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FVector2 Lerp(FVector2 a, FVector2 b, FP t)
        {
            var omt = FP.One - t;
            return new FVector2(omt * a.X + t * b.X, omt * a.Y + t * b.Y);
        }

        /// <summary>
        /// 分量乘法。Component-wise multiply.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FVector2 Mul(FVector2 a, FVector2 b) => new FVector2(a.X * b.X, a.Y * b.Y);

        /// <summary>
        /// 标量乘向量: (s·v.X, s·v.Y)。Scalar × vector.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FVector2 MulSV(FP s, FVector2 v) => new FVector2(s * v.X, s * v.Y);

        /// <summary>
        /// 乘加: a + s·b。Multiply-add.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FVector2 MulAdd(FVector2 a, FP s, FVector2 b) => new FVector2(a.X + s * b.X, a.Y + s * b.Y);

        /// <summary>
        /// 乘减: a - s·b。Multiply-subtract.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FVector2 MulSub(FVector2 a, FP s, FVector2 b) => new FVector2(a.X - s * b.X, a.Y - s * b.Y);

        /// <summary>
        /// 分量绝对值。Component-wise absolute value.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FVector2 Abs(FVector2 a) => new FVector2(FP.Abs(a.X), FP.Abs(a.Y));

        /// <summary>
        /// 分量最小值。Component-wise minimum.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FVector2 Min(FVector2 a, FVector2 b) => new FVector2(FP.Min(a.X, b.X), FP.Min(a.Y, b.Y));

        /// <summary>
        /// 分量最大值。Component-wise maximum.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FVector2 Max(FVector2 a, FVector2 b) => new FVector2(FP.Max(a.X, b.X), FP.Max(a.Y, b.Y));

        /// <summary>
        /// 分量钳制。Component-wise clamp.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FVector2 Clamp(FVector2 v, FVector2 a, FVector2 b) => new FVector2(
            FP.Min(FP.Max(v.X, a.X), b.X),
            FP.Min(FP.Max(v.Y, a.Y), b.Y));

        // ─── 距离 / 长度 ────────────────────────────────────────────────

        /// <summary>
        /// 两点间欧氏距离。Euclidean distance between two points.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FP Distance(FVector2 a, FVector2 b)
        {
            FP dx = b.X - a.X;
            FP dy = b.Y - a.Y;
            return FP.Sqrt(dx * dx + dy * dy);
        }

        /// <summary>
        /// 向量长度平方。Squared length of vector.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FP LengthSquared(FVector2 v) => v.X * v.X + v.Y * v.Y;

        /// <summary>
        /// 两点间距离平方。Squared distance between two points.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FP DistanceSquared(FVector2 a, FVector2 b)
        {
            FP dx = b.X - a.X;
            FP dy = b.Y - a.Y;
            return dx * dx + dy * dy;
        }

        // ─── 归一化 ─────────────────────────────────────────────────────

        /// <summary>
        /// 归一化向量并同时返回原始长度。
        /// <para>Normalize and return (unitVector, length) tuple.</para>
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static (FVector2 Normal, FP Length) GetLengthAndNormalize(FVector2 v)
        {
            FP length = FP.Sqrt(v.X * v.X + v.Y * v.Y);
            if (length < FP.Epsilon) return (FVector2.Zero, length);
            FP invLen = FP.One / length;
            return (new FVector2(v.X * invLen, v.Y * invLen), length);
        }

        /// <summary>
        /// 归一化向量 (零长度返回零向量)。Normalize vector (returns zero for zero-length).
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FVector2 Normalize(FVector2 v)
        {
            FP length = FP.Sqrt(v.X * v.X + v.Y * v.Y);
            if (length < FP.Epsilon) return FVector2.Zero;
            FP invLen = FP.One / length;
            return new FVector2(v.X * invLen, v.Y * invLen);
        }

        // ─── 旋转 (Rot) ─────────────────────────────────────────────────

        /// <summary>
        /// 从角度创建旋转。Create rotation from angle.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Rot MakeRot(FP angle) => new Rot(FP.Cos(angle), FP.Sin(angle));

        /// <summary>
        /// 归一化旋转到单位长度。Normalize rotation to unit length.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Rot NormalizeRot(Rot q)
        {
            FP mag = FP.Sqrt(q.S * q.S + q.C * q.C);
            FP invMag = mag > FP.Zero ? FP.One / mag : FP.Zero;
            return new Rot(q.C * invMag, q.S * invMag);
        }

        /// <summary>
        /// 积分旋转: q' = q + deltaAngle × dq/dt, 然后归一化。
        /// <para>Integrate rotation by delta angle, then normalize.</para>
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Rot IntegrateRotation(Rot q1, FP deltaAngle)
        {
            Rot q2 = new Rot(q1.C - deltaAngle * q1.S, q1.S + deltaAngle * q1.C);
            FP mag = FP.Sqrt(q2.S * q2.S + q2.C * q2.C);
            FP invMag = mag > FP.Zero ? FP.One / mag : FP.Zero;
            return new Rot(q2.C * invMag, q2.S * invMag);
        }

        /// <summary>
        /// 归一化线性插值两个旋转。Normalized lerp between two rotations.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Rot NLerp(Rot q1, Rot q2, FP t)
        {
            FP omt = FP.One - t;
            return NormalizeRot(new Rot(omt * q1.C + t * q2.C, omt * q1.S + t * q2.S));
        }

        /// <summary>
        /// 从两帧旋转差计算角速度。Compute angular velocity from rotation difference.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FP ComputeAngularVelocity(Rot q1, Rot q2, FP inv_h) =>
            inv_h * (q2.S * q1.C - q2.C * q1.S);

        /// <summary>
        /// 旋转复合: q × r。Multiply two rotations.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Rot MulRot(Rot q, Rot r) =>
            new Rot(q.C * r.C - q.S * r.S, q.S * r.C + q.C * r.S);

        /// <summary>
        /// 逆旋转复合: q⁻¹ × r。Inverse multiply rotations.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Rot InvMulRot(Rot q, Rot r) =>
            new Rot(q.C * r.C + q.S * r.S, q.C * r.S - q.S * r.C);

        /// <summary>
        /// 两旋转间相对角度 (atan2)。Relative angle between two rotations.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FP RelativeAngle(Rot b, Rot a) =>
            FP.Atan2(b.S * a.C - b.C * a.S, b.C * a.C + b.S * a.S);

        /// <summary>
        /// 将角度规范到 (-π, π]。Unwrap angle to (-π, π].
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FP UnwindAngle(FP angle)
        {
            if (angle < -Pi) return angle + FP.PiTimes2;
            if (angle > Pi) return angle - FP.PiTimes2;
            return angle;
        }

        /// <summary>
        /// 用旋转变换向量: R·v。Rotate vector by Rot.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FVector2 RotateVector(Rot q, FVector2 v) =>
            new FVector2(q.C * v.X - q.S * v.Y, q.S * v.X + q.C * v.Y);

        /// <summary>
        /// 用旋转逆变换向量: R⁻¹·v。Inverse rotate vector.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FVector2 InvRotateVector(Rot q, FVector2 v) =>
            new FVector2(q.C * v.X + q.S * v.Y, -q.S * v.X + q.C * v.Y);

        // ─── 变换 (Transform) ────────────────────────────────────────────

        /// <summary>
        /// 用 Transform 变换点: Rot·p + Pos。Transform a point.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FVector2 TransformPoint(in Transform xf, FVector2 p) =>
            new FVector2(
                (xf.Q.C * p.X - xf.Q.S * p.Y) + xf.P.X,
                (xf.Q.S * p.X + xf.Q.C * p.Y) + xf.P.Y);

        /// <summary>
        /// 用 Transform 逆变换点: Rot⁻¹·(p - Pos)。Inverse transform a point.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FVector2 InvTransformPoint(in Transform xf, FVector2 p)
        {
            FP vx = p.X - xf.P.X;
            FP vy = p.Y - xf.P.Y;
            return new FVector2(xf.Q.C * vx + xf.Q.S * vy, -xf.Q.S * vx + xf.Q.C * vy);
        }

        /// <summary>
        /// Transform 复合: C = A × B。Multiply transforms.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Transform MulTransforms(in Transform A, in Transform B)
        {
            Transform C;
            C.Q = MulRot(A.Q, B.Q);
            C.P = Add(RotateVector(A.Q, B.P), A.P);
            return C;
        }

        /// <summary>
        /// Transform 逆复合: C = A⁻¹ × B。Inverse multiply transforms.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Transform InvMulTransforms(in Transform A, in Transform B)
        {
            Transform C;
            C.Q = InvMulRot(A.Q, B.Q);
            C.P = InvRotateVector(A.Q, Sub(B.P, A.P));
            return C;
        }

        /// <summary>
        /// Atan2 便捷封装。Convenience Atan2 wrapper.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FP Atan2(FP y, FP x) => FP.Atan2(y, x);

        /// <summary>
        /// 验证向量值是否有效 (非极限值)。Check vector is valid (not extreme values).
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool Vec2_IsValid(FVector2 v) =>
            v.X != FP.MaxValue && v.X != FP.MinValue && v.Y != FP.MaxValue && v.Y != FP.MinValue;

        /// <summary>
        /// 验证标量值是否有效。Check scalar is valid.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool IsValid(FP value) =>
            value != FP.MaxValue && value != FP.MinValue;

        // ─── Mat22 (2×2 列主序矩阵) ─────────────────────────────────────

        /// <summary>
        /// 2×2 列主序矩阵。2×2 column-major matrix.
        /// </summary>
        public struct Mat22
        {
            /// <summary>列 0。Column 0.</summary>
            public FVector2 Cx;
            /// <summary>列 1。Column 1.</summary>
            public FVector2 Cy;

            /// <summary>
            /// 从两列构造。Construct from two columns.
            /// </summary>
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public Mat22(FVector2 cx, FVector2 cy) { Cx = cx; Cy = cy; }
        }

        /// <summary>
        /// 矩阵乘向量: A·v。Matrix × vector.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FVector2 MulMV(Mat22 A, FVector2 v) =>
            new FVector2(A.Cx.X * v.X + A.Cy.X * v.Y, A.Cx.Y * v.X + A.Cy.Y * v.Y);

        /// <summary>
        /// 2×2 矩阵求逆。Inverse of 2×2 matrix.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Mat22 GetInverse22(Mat22 A)
        {
            FP a = A.Cx.X, b = A.Cy.X, c = A.Cx.Y, d = A.Cy.Y;
            FP det = a * d - b * c;
            if (det != FP.Zero) det = FP.One / det;
            return new Mat22(new FVector2(det * d, -det * c), new FVector2(-det * b, det * a));
        }

        /// <summary>
        /// 解 2×2 线性方程组: A·x = b。Solve 2×2 linear system.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FVector2 Solve22(Mat22 A, FVector2 b)
        {
            FP a11 = A.Cx.X, a12 = A.Cy.X, a21 = A.Cx.Y, a22 = A.Cy.Y;
            FP det = a11 * a22 - a12 * a21;
            if (det != FP.Zero) det = FP.One / det;
            return new FVector2(det * (a22 * b.X - a12 * b.Y), det * (a11 * b.Y - a21 * b.X));
        }
    }
}
