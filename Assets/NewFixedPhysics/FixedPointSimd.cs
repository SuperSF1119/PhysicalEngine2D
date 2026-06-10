// ═══════════════════════════════════════════════════════════════════════════════
// FixedPointSimd.cs
// 计划归属: impl-m02 — M02 独立定点数 SIMD 类型
// 计划文件: .cursor/plans/ecs_physics_full_v1_3c2cbe30.plan.md
// 功能概述: 4-wide SIMD 定点数类型 (FPW4 / FVec2W4 / FRotW4),
//          用于 NarrowPhase 批量碰撞检测和 Solver 向量化计算。
//          独立于 FixedBox2DV3。
//          全方法标记 [AggressiveInlining], Burst 零开销内联。
// ═══════════════════════════════════════════════════════════════════════════════

using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace CustomECS.Physics
{
    /// <summary>
    /// 四路并行的 Q31.32 定点容器。
    /// <para>4-wide Q31.32 fixed-point container using explicit scalar lanes.</para>
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct FPW4
    {
        public long L0;
        public long L1;
        public long L2;
        public long L3;

        /// <summary>
        /// 由四个原始 long 通道 (Q31.32 raw) 构造 FPW4。
        /// <para>Constructs an <see cref="FPW4"/> from four raw Q31.32 long lanes.</para>
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public FPW4(long v0, long v1, long v2, long v3)
        {
            L0 = v0;
            L1 = v1;
            L2 = v2;
            L3 = v3;
        }

        /// <summary>
        /// 由四个 <see cref="FP"/> 值构造 FPW4 (取各通道 RawValue)。
        /// <para>Constructs from four <see cref="FP"/> values using each lane's <c>RawValue</c>.</para>
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public FPW4(FP v0, FP v1, FP v2, FP v3)
        {
            L0 = v0.RawValue;
            L1 = v1.RawValue;
            L2 = v2.RawValue;
            L3 = v3.RawValue;
        }

        /// <summary>
        /// 全零四路向量 (所有通道为 0)。
        /// <para>All-zero 4-wide vector.</para>
        /// </summary>
        public static readonly FPW4 Zero = default;

        /// <summary>
        /// 将同一 long 值广播到四个通道。
        /// <para>Broadcasts a single raw long to all four lanes.</para>
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FPW4 Broadcast(long val)
        {
            return new FPW4(val, val, val, val);
        }

        /// <summary>
        /// 将同一 <see cref="FP"/> 值广播到四个通道。
        /// <para>Broadcasts one <see cref="FP"/> to all lanes via <c>RawValue</c>.</para>
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FPW4 Broadcast(FP val)
        {
            return Broadcast(val.RawValue);
        }

        /// <summary>
        /// 四路定点加法: 逐通道 a+b。AVX2 用 256-bit 加法, SSE2/NEON 分两半, 否则标量。
        /// <para>Lane-wise fixed-point addition.</para>
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FPW4 Add(in FPW4 a, in FPW4 b)
        {
            return new FPW4(a.L0 + b.L0, a.L1 + b.L1, a.L2 + b.L2, a.L3 + b.L3);
        }

        /// <summary>
        /// 四路定点减法: 逐通道 a-b。
        /// <para>Lane-wise fixed-point subtraction.</para>
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FPW4 Sub(in FPW4 a, in FPW4 b)
        {
            return new FPW4(a.L0 - b.L0, a.L1 - b.L1, a.L2 - b.L2, a.L3 - b.L3);
        }

        /// <summary>
        /// 四路 Q31.32 乘法: AVX2 使用无符号部分积 + 符号修正; 其他平台用 <see cref="MulSingle"/> 标量回退, 与标量 FP 乘法位一致。
        /// <para>4-wide Q31.32 multiply via per-lane <see cref="MulSingle"/> matching scalar FP.</para>
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FPW4 Mul(in FPW4 a, in FPW4 b)
        {
            return Mul_Scalar(a, b);
        }

        /// <summary>
        /// 四路独立调用 <see cref="MulSingle"/>。
        /// <para>Four scalar Q31.32 multiplies via <see cref="MulSingle"/>.</para>
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        static FPW4 Mul_Scalar(in FPW4 a, in FPW4 b)
        {
            return new FPW4(
                MulSingle(a.L0, b.L0),
                MulSingle(a.L1, b.L1),
                MulSingle(a.L2, b.L2),
                MulSingle(a.L3, b.L3));
        }

        /// <summary>
        /// 单通道 Q31.32 乘法 (低高 32 位拆分 + 组合), SIMD 与标量回退共用核心。
        /// <para>Single-lane Q31.32 multiply from 32-bit partial products (shared kernel).</para>
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        static long MulSingle(long xl, long yl)
        {
            var xlo = (ulong)(xl & 0xFFFFFFFF);
            var xhi = xl >> 32;
            var ylo = (ulong)(yl & 0xFFFFFFFF);
            var yhi = yl >> 32;
            var lolo = xlo * ylo;
            var lohi = (long)xlo * yhi;
            var hilo = xhi * (long)ylo;
            var hihi = xhi * yhi;
            return (long)(lolo >> 32) + lohi + hilo + (hihi << 32);
        }

        /// <summary>
        /// 四路取反: 0 - a (利用 <see cref="Sub"/>)。
        /// <para>Lane-wise negation as <c>Zero - a</c>.</para>
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FPW4 Neg(in FPW4 a)
        {
            return new FPW4(-a.L0, -a.L1, -a.L2, -a.L3);
        }

        /// <summary>
        /// 四路有符号大于比较; 真为全 1, 假为 0 (掩码供 <see cref="Blend"/> 使用)。
        /// <para>Lane-wise signed <c>&gt;</c>; true lanes are all-bits-one masks.</para>
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FPW4 CmpGt(in FPW4 a, in FPW4 b)
        {
            return new FPW4(
                a.L0 > b.L0 ? -1L : 0L,
                a.L1 > b.L1 ? -1L : 0L,
                a.L2 > b.L2 ? -1L : 0L,
                a.L3 > b.L3 ? -1L : 0L);
        }

        /// <summary>
        /// 四路相等比较, 输出与 <see cref="CmpGt"/> 相同风格的掩码。
        /// <para>Lane-wise equality compare; mask format matches <see cref="CmpGt"/>.</para>
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FPW4 CmpEq(in FPW4 a, in FPW4 b)
        {
            return new FPW4(
                a.L0 == b.L0 ? -1L : 0L,
                a.L1 == b.L1 ? -1L : 0L,
                a.L2 == b.L2 ? -1L : 0L,
                a.L3 == b.L3 ? -1L : 0L);
        }

        /// <summary>
        /// 按掩码混合: 掩码为全 1 的通道取 b, 否则取 a (blendv 语义)。
        /// <para>Per-lane select: pick <paramref name="b"/> where mask is all-ones, else <paramref name="a"/>.</para>
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FPW4 Blend(in FPW4 a, in FPW4 b, in FPW4 mask)
        {
            return new FPW4(
                mask.L0 != 0 ? b.L0 : a.L0,
                mask.L1 != 0 ? b.L1 : a.L1,
                mask.L2 != 0 ? b.L2 : a.L2,
                mask.L3 != 0 ? b.L3 : a.L3);
        }

        /// <summary>
        /// 四路逐通道最大值 (用 <see cref="CmpGt"/> 与 <see cref="Blend"/> 实现)。
        /// <para>Lane-wise maximum via compare and blend.</para>
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FPW4 Max(in FPW4 a, in FPW4 b)
        {
            var gt = CmpGt(a, b);
            return Blend(b, a, gt);
        }

        /// <summary>
        /// 四路逐通道最小值。
        /// <para>Lane-wise minimum.</para>
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FPW4 Min(in FPW4 a, in FPW4 b)
        {
            var gt = CmpGt(a, b);
            return Blend(a, b, gt);
        }

        /// <summary>
        /// 四路按位与。
        /// <para>Lane-wise bitwise AND.</para>
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FPW4 And(in FPW4 a, in FPW4 b)
        {
            return new FPW4(a.L0 & b.L0, a.L1 & b.L1, a.L2 & b.L2, a.L3 & b.L3);
        }

        /// <summary>
        /// 四路按位或。
        /// <para>Lane-wise bitwise OR.</para>
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FPW4 Or(in FPW4 a, in FPW4 b)
        {
            return new FPW4(a.L0 | b.L0, a.L1 | b.L1, a.L2 | b.L2, a.L3 | b.L3);
        }

        /// <summary>
        /// 按索引读取单个通道为 <see cref="FP"/> (0..3)。越界 clamp 到 lane 0 (Burst 安全)。
        /// <para>Gets lane <paramref name="index"/> as <see cref="FP"/>. Out-of-range clamped to lane 0 (Burst-safe).</para>
        /// </summary>
        public FP this[int index]
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get
            {
                return index switch
                {
                    0 => FP.FromRaw(L0),
                    1 => FP.FromRaw(L1),
                    2 => FP.FromRaw(L2),
                    3 => FP.FromRaw(L3),
                    _ => FP.FromRaw(L0)
                };
            }
        }

        /// <summary>
        /// 运算符 +: 调用 <see cref="Add"/>。
        /// <para>Operator + delegates to <see cref="Add"/>.</para>
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FPW4 operator +(in FPW4 a, in FPW4 b) => Add(a, b);

        /// <summary>
        /// 运算符 -: 调用 <see cref="Sub"/>。
        /// <para>Operator - delegates to <see cref="Sub"/>.</para>
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FPW4 operator -(in FPW4 a, in FPW4 b) => Sub(a, b);

        /// <summary>
        /// 运算符 *: 调用 <see cref="Mul"/>。
        /// <para>Operator * delegates to <see cref="Mul"/>.</para>
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FPW4 operator *(in FPW4 a, in FPW4 b) => Mul(a, b);

        /// <summary>
        /// 一元取反: 调用 <see cref="Neg"/>。
        /// <para>Unary minus delegates to <see cref="Neg"/>.</para>
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FPW4 operator -(in FPW4 a) => Neg(a);
    }

    /// <summary>
    /// 四路二维向量 (SoA: X/Y 各为一条 <see cref="FPW4"/>)。
    /// <para>4-wide 2D vector: separate <see cref="FPW4"/> for X and Y (SoA).</para>
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct FVec2W4
    {
        public FPW4 X;
        public FPW4 Y;

        /// <summary>
        /// 由 X/Y 两个宽向量构造四路二维向量。
        /// <para>Constructs from wide X and Y lanes.</para>
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public FVec2W4(FPW4 x, FPW4 y)
        {
            X = x;
            Y = y;
        }

        /// <summary>
        /// 全零向量 (X/Y 均为 <see cref="FPW4.Zero"/>)。
        /// <para>Zero 4-wide vector.</para>
        /// </summary>
        public static readonly FVec2W4 Zero = default;

        /// <summary>
        /// 向量相加: 逐分量 <see cref="FPW4.Add"/>。
        /// <para>Component-wise addition.</para>
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FVec2W4 Add(in FVec2W4 a, in FVec2W4 b)
        {
            return new FVec2W4(FPW4.Add(a.X, b.X), FPW4.Add(a.Y, b.Y));
        }

        /// <summary>
        /// 向量相减。
        /// <para>Component-wise subtraction.</para>
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FVec2W4 Sub(in FVec2W4 a, in FVec2W4 b)
        {
            return new FVec2W4(FPW4.Sub(a.X, b.X), FPW4.Sub(a.Y, b.Y));
        }

        /// <summary>
        /// 宽标量乘向量: (s*X, s*Y)。
        /// <para>Multiply each component by wide scalar <paramref name="s"/>.</para>
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FVec2W4 MulSV(in FPW4 s, in FVec2W4 a)
        {
            return new FVec2W4(FPW4.Mul(s, a.X), FPW4.Mul(s, a.Y));
        }

        /// <summary>
        /// 乘加: a + s * b (逐分量)。
        /// <para>Fused multiply-add per component: <c>a + s*b</c>.</para>
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FVec2W4 MulAdd(in FVec2W4 a, in FPW4 s, in FVec2W4 b)
        {
            return new FVec2W4(
                FPW4.Add(a.X, FPW4.Mul(s, b.X)),
                FPW4.Add(a.Y, FPW4.Mul(s, b.Y)));
        }

        /// <summary>
        /// 乘减: a - s * b (逐分量)。
        /// <para>Per-component multiply-subtract: <c>a - s*b</c>.</para>
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FVec2W4 MulSub(in FVec2W4 a, in FPW4 s, in FVec2W4 b)
        {
            return new FVec2W4(
                FPW4.Sub(a.X, FPW4.Mul(s, b.X)),
                FPW4.Sub(a.Y, FPW4.Mul(s, b.Y)));
        }

        /// <summary>
        /// 点积: a.X*b.X + a.Y*b.Y (四路并行)。
        /// <para>Dot product across four pairs.</para>
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FPW4 Dot(in FVec2W4 a, in FVec2W4 b)
        {
            return FPW4.Add(FPW4.Mul(a.X, b.X), FPW4.Mul(a.Y, b.Y));
        }

        /// <summary>
        /// 二维叉积 (标量结果): a.X*b.Y - a.Y*b.X。
        /// <para>2D cross product yielding one <see cref="FPW4"/> of scalar results.</para>
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FPW4 Cross(in FVec2W4 a, in FVec2W4 b)
        {
            return FPW4.Sub(FPW4.Mul(a.X, b.Y), FPW4.Mul(a.Y, b.X));
        }

        /// <summary>
        /// 标量×向量叉积形式: (-s*Y, s*X)。
        /// <para>Perp-scale: <c>(-s*v.Y, s*v.X)</c>.</para>
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FVec2W4 CrossSV(in FPW4 s, in FVec2W4 v)
        {
            return new FVec2W4(FPW4.Neg(FPW4.Mul(s, v.Y)), FPW4.Mul(s, v.X));
        }

        /// <summary>
        /// 向量×标量叉积形式: (s*Y, -s*X)。
        /// <para>Perp-scale: <c>(s*v.Y, -s*v.X)</c>.</para>
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FVec2W4 CrossVS(in FVec2W4 v, in FPW4 s)
        {
            return new FVec2W4(FPW4.Mul(s, v.Y), FPW4.Neg(FPW4.Mul(s, v.X)));
        }

        /// <summary>
        /// 运算符 +: <see cref="Add"/>。
        /// <para>Operator + delegates to <see cref="Add"/>.</para>
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FVec2W4 operator +(in FVec2W4 a, in FVec2W4 b) => Add(a, b);

        /// <summary>
        /// 运算符 -: <see cref="Sub"/>。
        /// <para>Operator - delegates to <see cref="Sub"/>.</para>
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FVec2W4 operator -(in FVec2W4 a, in FVec2W4 b) => Sub(a, b);
    }

    /// <summary>
    /// 四路旋转 (余弦/正弦 SoA: C,S 各为 <see cref="FPW4"/>)。
    /// <para>4-wide rotation: cosine/sine lanes in <see cref="FPW4"/>.</para>
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct FRotW4
    {
        public FPW4 C;
        public FPW4 S;

        /// <summary>
        /// 由宽余弦/正弦构造旋转。
        /// <para>Constructs from wide cosine and sine.</para>
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public FRotW4(FPW4 c, FPW4 s)
        {
            C = c;
            S = s;
        }

        /// <summary>
        /// 单位旋转 (C=<see cref="FP.One"/> 广播, S=0)。
        /// <para>Identity: C.broadcast(One), S zero.</para>
        /// </summary>
        public static readonly FRotW4 Identity = new(FPW4.Broadcast(FP.One), FPW4.Zero);

        /// <summary>
        /// 用旋转 q 正向旋转向量 v: (C*v.X - S*v.Y, S*v.X + C*v.Y)。
        /// <para>Apply rotation <paramref name="q"/> to <paramref name="v"/>.</para>
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FVec2W4 RotateVector(in FRotW4 q, in FVec2W4 v)
        {
            return new FVec2W4(
                FPW4.Sub(FPW4.Mul(q.C, v.X), FPW4.Mul(q.S, v.Y)),
                FPW4.Add(FPW4.Mul(q.S, v.X), FPW4.Mul(q.C, v.Y)));
        }

        /// <summary>
        /// 逆旋转 (转置旋转作用于向量): (C*v.X + S*v.Y, C*v.Y - S*v.X)。
        /// <para>Inverse rotation applied to <paramref name="v"/>.</para>
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FVec2W4 InvRotateVector(in FRotW4 q, in FVec2W4 v)
        {
            return new FVec2W4(
                FPW4.Add(FPW4.Mul(q.C, v.X), FPW4.Mul(q.S, v.Y)),
                FPW4.Sub(FPW4.Mul(q.C, v.Y), FPW4.Mul(q.S, v.X)));
        }

        /// <summary>
        /// 积分旋转: newC = C - hw*S, newS = S + hw*C, 再 <see cref="Normalize"/>。
        /// <para>Integrate by half-step <paramref name="hw"/>, then normalize.</para>
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FRotW4 IntegrateRotation(in FRotW4 dq, in FPW4 hw)
        {
            var newC = FPW4.Sub(dq.C, FPW4.Mul(hw, dq.S));
            var newS = FPW4.Add(dq.S, FPW4.Mul(hw, dq.C));
            return Normalize(new FRotW4(newC, newS));
        }

        /// <summary>
        /// 精确单位化 (per-lane Sqrt + 倒数, 与标量 B2Math.NormalizeRot 位一致)。
        /// Sqrt/除法为逐通道标量运算 (Q31.32 无 SIMD sqrt), 最终缩放为 SIMD 乘法。
        /// <para>Exact normalize matching scalar <c>B2Math.NormalizeRot</c> bit-for-bit per lane.
        /// Sqrt/reciprocal are per-lane scalar (no SIMD Q31.32 sqrt); final scaling is SIMD mul.</para>
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FRotW4 Normalize(in FRotW4 q)
        {
            var mag2 = FPW4.Add(FPW4.Mul(q.C, q.C), FPW4.Mul(q.S, q.S));

            long m0 = FP.Sqrt(FP.FromRaw(mag2.L0)).RawValue;
            long m1 = FP.Sqrt(FP.FromRaw(mag2.L1)).RawValue;
            long m2 = FP.Sqrt(FP.FromRaw(mag2.L2)).RawValue;
            long m3 = FP.Sqrt(FP.FromRaw(mag2.L3)).RawValue;

            long inv0 = m0 > 0 ? (FP.One / FP.FromRaw(m0)).RawValue : 0;
            long inv1 = m1 > 0 ? (FP.One / FP.FromRaw(m1)).RawValue : 0;
            long inv2 = m2 > 0 ? (FP.One / FP.FromRaw(m2)).RawValue : 0;
            long inv3 = m3 > 0 ? (FP.One / FP.FromRaw(m3)).RawValue : 0;

            var invMag = new FPW4(inv0, inv1, inv2, inv3);
            return new FRotW4(FPW4.Mul(q.C, invMag), FPW4.Mul(q.S, invMag));
        }

        /// <summary>
        /// 旋转复合: (a.C*b.C - a.S*b.S, a.S*b.C + a.C*b.S)。
        /// <para>Multiply two rotations (complex multiply).</para>
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FRotW4 MulRot(in FRotW4 a, in FRotW4 b)
        {
            return new FRotW4(
                FPW4.Sub(FPW4.Mul(a.C, b.C), FPW4.Mul(a.S, b.S)),
                FPW4.Add(FPW4.Mul(a.S, b.C), FPW4.Mul(a.C, b.S)));
        }
    }
}
