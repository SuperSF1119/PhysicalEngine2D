// ═══════════════════════════════════════════════════════════════════════════════
// DistanceFunc.cs
// 计划归属: impl-m02 — M02 多边形碰撞 SAT+GJK (GJK 距离算法 + 形状投射 + TOI)
// 计划文件: .cursor/plans/ecs_physics_full_v1_3c2cbe30.plan.md
// 对应文档: Docs/Modules/M02/DistanceFunc.md
// 功能概述: GJK (Gilbert-Johnson-Keerthi) 距离算法核心实现:
//          - SegmentDistance: 两线段间最近点 (Ericson 5.1.9)
//          - ShapeDistance: GJK 通用形状距离查询 (NarrowPhase + WorldQuery)
//          - ShapeCast: GJK 形状扫掠投射 (CCD, WorldQuery)
//          - TimeOfImpact: TOI 连续碰撞检测 (M07 CCD 使用)
//          全方法 [BurstCompile] + [AggressiveInlining]。
//          行为参考: FixedBox2DV3/Collision/DistanceFunc.cs (仅作行为对照, 按 M02 计划重新实现)。
// ═══════════════════════════════════════════════════════════════════════════════

using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Unity.Burst;

namespace CustomECS.Physics
{
    /// <summary>
    /// GJK 单纯形顶点。存储支撑点对和重心坐标。
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct SimplexVertex
    {
        /// <summary>Shape A 上的支撑点 (世界空间)</summary>
        public FVector2 WA;

        /// <summary>Shape B 上的支撑点 (世界空间)</summary>
        public FVector2 WB;

        /// <summary>Minkowski 差 W = WB - WA</summary>
        public FVector2 W;

        /// <summary>重心坐标 (Barycentric coordinate)</summary>
        public FP A;

        /// <summary>Shape A 的支撑点索引</summary>
        public int IndexA;

        /// <summary>Shape B 的支撑点索引</summary>
        public int IndexB;
    }

    /// <summary>
    /// GJK 单纯形。最多 3 个顶点, 用于 GJK 距离算法迭代。
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct Simplex
    {
        /// <summary>单纯形顶点集 (最多 3 个)</summary>
        public FixedArray3<SimplexVertex> Vertices;

        /// <summary>当前顶点数 [0, 3]</summary>
        public int Count;

        /// <summary>快捷访问第 1 个顶点</summary>
        public ref SimplexVertex V1
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => ref Vertices[0];
        }

        /// <summary>快捷访问第 2 个顶点</summary>
        public ref SimplexVertex V2
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => ref Vertices[1];
        }

        /// <summary>快捷访问第 3 个顶点</summary>
        public ref SimplexVertex V3
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => ref Vertices[2];
        }
    }

    /// <summary>TOI 分离函数类型</summary>
    public enum SeparationType
    {
        /// <summary>两点分离度量</summary>
        PointsType,

        /// <summary>以 Shape A 的面为参考</summary>
        FaceAType,

        /// <summary>以 Shape B 的面为参考</summary>
        FaceBType
    }

    /// <summary>
    /// TOI 分离函数。用于 TimeOfImpact 的二分法求根。
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct SeparationFunction
    {
        public DistanceProxy ProxyA;
        public DistanceProxy ProxyB;
        public Sweep SweepA;
        public Sweep SweepB;
        public FVector2 LocalPoint;
        public FVector2 Axis;
        public SeparationType Type;
    }

    /// <summary>
    /// GJK 距离、线段最近点、形状投射与 TOI 的静态算法集合。
    /// <para>功能: 提供与 Box2D v3 对标的窄相距离与连续碰撞检测核心数学, Burst 可编译。</para>
    /// </summary>
    [BurstCompile]
    public static class DistanceFunc
    {
        /// <summary>
        /// 根据扫掠轨迹 <paramref name="sweep"/> 在归一化时刻 <paramref name="time"/> 插值位姿, 返回世界空间变换。
        /// </summary>
        /// <param name="sweep">含局部质心与起止位姿的扫掠数据</param>
        /// <param name="time">插值参数 [0, 1]</param>
        /// <returns>插值后的世界变换 (已减去 local center 项)</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Transform GetSweepTransform(in Sweep sweep, FP time)
        {
            Transform xf;
            xf.P = B2Math.Add(B2Math.MulSV(FP.One - time, sweep.C1), B2Math.MulSV(time, sweep.C2));

            Rot q = new(
                (FP.One - time) * sweep.Q1.C + time * sweep.Q2.C,
                (FP.One - time) * sweep.Q1.S + time * sweep.Q2.S);

            xf.Q = B2Math.NormalizeRot(q);

            xf.P = B2Math.Sub(xf.P, B2Math.RotateVector(xf.Q, sweep.LocalCenter));
            return xf;
        }

        /// <summary>
        /// 计算两条线段之间的最近点 (Christer Ericson 5.1.9)。
        /// </summary>
        /// <param name="p1">线段 1 起点</param>
        /// <param name="q1">线段 1 终点</param>
        /// <param name="p2">线段 2 起点</param>
        /// <param name="q2">线段 2 终点</param>
        /// <returns>最近点、参数与距离平方</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static SegmentDistanceResult SegmentDistance(FVector2 p1, FVector2 q1, FVector2 p2, FVector2 q2)
        {
            SegmentDistanceResult result = new();

            FVector2 d1 = B2Math.Sub(q1, p1);
            FVector2 d2 = B2Math.Sub(q2, p2);
            FVector2 r = B2Math.Sub(p1, p2);
            FP dd1 = B2Math.Dot(d1, d1);
            FP dd2 = B2Math.Dot(d2, d2);
            FP rd2 = B2Math.Dot(r, d2);
            FP rd1 = B2Math.Dot(r, d1);

            FP epsSqr = FP.Epsilon * FP.Epsilon;

            if (dd1 < epsSqr || dd2 < epsSqr)
            {
                if (dd1 >= epsSqr)
                {
                    result.Fraction1 = FP.Max(FP.Zero, FP.Min(FP.One, -rd1 / dd1));
                    result.Fraction2 = FP.Zero;
                }
                else if (dd2 >= epsSqr)
                {
                    result.Fraction1 = FP.Zero;
                    result.Fraction2 = FP.Max(FP.Zero, FP.Min(FP.One, rd2 / dd2));
                }
                else
                {
                    result.Fraction1 = FP.Zero;
                    result.Fraction2 = FP.Zero;
                }
            }
            else
            {
                FP d12 = B2Math.Dot(d1, d2);
                FP denom = dd1 * dd2 - d12 * d12;

                FP f1 = FP.Zero;
                if (denom != FP.Zero)
                {
                    f1 = FP.Max(FP.Zero, FP.Min(FP.One, (d12 * rd2 - rd1 * dd2) / denom));
                }

                FP f2 = (d12 * f1 + rd2) / dd2;

                if (f2 < FP.Zero)
                {
                    f2 = FP.Zero;
                    f1 = FP.Max(FP.Zero, FP.Min(FP.One, -rd1 / dd1));
                }
                else if (f2 > FP.One)
                {
                    f2 = FP.One;
                    f1 = FP.Max(FP.Zero, FP.Min(FP.One, (d12 - rd1) / dd1));
                }

                result.Fraction1 = f1;
                result.Fraction2 = f2;
            }

            result.Closest1 = B2Math.MulAdd(p1, result.Fraction1, d1);
            result.Closest2 = B2Math.MulAdd(p2, result.Fraction2, d2);
            result.DistanceSquared = B2Math.DistanceSquared(result.Closest1, result.Closest2);
            return result;
        }

        /// <summary>
        /// 由单点与半径构造 GJK DistanceProxy (退化多边形)。
        /// </summary>
        /// <param name="vec">局部空间顶点</param>
        /// <param name="radius">形状半径</param>
        /// <returns>仅含 1 个顶点的 proxy</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static DistanceProxy MakeProxy(FVector2 vec, FP radius)
        {
            DistanceProxy proxy = new();
            proxy.Points[0] = vec;
            proxy.Count = 1;
            proxy.Radius = radius;
            return proxy;
        }

        /// <summary>
        /// 由最多 8 个顶点 (Burst 友好固定缓冲) 与半径构造 DistanceProxy。
        /// </summary>
        /// <param name="vertices">顶点缓冲</param>
        /// <param name="count">有效顶点数</param>
        /// <param name="radius">形状半径</param>
        /// <returns>多顶点 proxy</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static DistanceProxy MakeProxy(in FixedArray8<FVector2> vertices, int count, FP radius)
        {
            count = Math.Min(count, PhysicsConstants.MaxPolygonVertices);
            DistanceProxy proxy = new();
            for (int i = 0; i < count; ++i)
            {
                proxy.Points[i] = vertices[i];
            }

            proxy.Count = count;
            proxy.Radius = radius;
            return proxy;
        }

        /// <summary>
        /// 两点加权组合 (用于单纯形上最近点插值)。
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FVector2 Weight2(FP a1, FVector2 w1, FP a2, FVector2 w2)
        {
            return new FVector2(a1 * w1.X + a2 * w2.X, a1 * w1.Y + a2 * w2.Y);
        }

        /// <summary>
        /// 三点加权组合 (用于三角形单纯形上的 witness 点)。
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FVector2 Weight3(FP a1, FVector2 w1, FP a2, FVector2 w2, FP a3, FVector2 w3)
        {
            return new FVector2(a1 * w1.X + a2 * w2.X + a3 * w3.X, a1 * w1.Y + a2 * w2.Y + a3 * w3.Y);
        }

        /// <summary>
        /// 在凸包 proxy 上沿给定方向取支撑点 (最大投影顶点索引)。
        /// </summary>
        /// <param name="proxy">顶点集 + 半径</param>
        /// <param name="direction">搜索方向 (局部空间)</param>
        /// <returns>支撑顶点索引</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int FindSupport(in DistanceProxy proxy, in FVector2 direction)
        {
            int bestIndex = 0;
            FP bestValue = B2Math.Dot(proxy.Points[0], direction);
            for (int i = 1; i < proxy.Count; ++i)
            {
                FP value = B2Math.Dot(proxy.Points[i], direction);
                if (value > bestValue)
                {
                    bestIndex = i;
                    bestValue = value;
                }
            }

            return bestIndex;
        }

        /// <summary>
        /// 从距离缓存恢复 GJK 单纯形在世界空间的顶点 (warm start)。
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static Simplex MakeSimplexFromCache(
            in DistanceCache cache,
            in DistanceProxy proxyA,
            in Transform transformA,
            in DistanceProxy proxyB,
            in Transform transformB)
        {
            Simplex s = new();

            s.Count = cache.Count;

            ref var vertices = ref s.Vertices;
            for (int i = 0; i < s.Count; ++i)
            {
                ref SimplexVertex v = ref vertices[i];
                v.IndexA = cache.IndexA[i];
                v.IndexB = cache.IndexB[i];
                FVector2 wALocal = proxyA.Points[v.IndexA];
                FVector2 wBLocal = proxyB.Points[v.IndexB];
                v.WA = B2Math.TransformPoint(transformA, wALocal);
                v.WB = B2Math.TransformPoint(transformB, wBLocal);
                v.W = B2Math.Sub(v.WB, v.WA);
                v.A = -FP.One;
            }

            if (s.Count == 0)
            {
                ref SimplexVertex v = ref vertices[0];
                v.IndexA = 0;
                v.IndexB = 0;
                FVector2 wALocal = proxyA.Points[0];
                FVector2 wBLocal = proxyB.Points[0];
                v.WA = B2Math.TransformPoint(transformA, wALocal);
                v.WB = B2Math.TransformPoint(transformB, wBLocal);
                v.W = B2Math.Sub(v.WB, v.WA);
                v.A = FP.One;
                s.Count = 1;
            }

            return s;
        }

        /// <summary>
        /// 将当前单纯形的支撑索引写回 <paramref name="cache"/> 供下一帧 warm start。
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void MakeSimplexCache(ref DistanceCache cache, ref Simplex simplex)
        {
            cache.Count = (ushort)simplex.Count;
            ref var vertices = ref simplex.Vertices;
            for (int i = 0; i < simplex.Count; ++i)
            {
                cache.IndexA[i] = (byte)vertices[i].IndexA;
                cache.IndexB[i] = (byte)vertices[i].IndexB;
            }
        }

        /// <summary>
        /// 计算 GJK 下一步搜索方向 (指向原点相对于当前单纯形的位置)。
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FVector2 ComputeSimplexSearchDirection(ref Simplex simplex)
        {
            switch (simplex.Count)
            {
            case 1:
                return B2Math.Neg(simplex.V1.W);

            case 2:
            {
                FVector2 e12 = B2Math.Sub(simplex.V2.W, simplex.V1.W);
                FP sgn = B2Math.Cross(e12, B2Math.Neg(simplex.V1.W));
                if (sgn > FP.Zero)
                {
                    return B2Math.LeftPerp(e12);
                }
                else
                {
                    return B2Math.RightPerp(e12);
                }
            }

            default:
                return FVector2.Zero;
            }
        }

        /// <summary>
        /// 计算当前单纯形 (Minkowski 差上的子集) 上离原点最近点的位置向量。
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FVector2 ComputeSimplexClosestPoint(ref Simplex s)
        {
            switch (s.Count)
            {
            case 0:
                return FVector2.Zero;

            case 1:
                return s.V1.W;

            case 2:
                return Weight2(s.V1.A, s.V1.W, s.V2.A, s.V2.W);

            case 3:
                return FVector2.Zero;

            default:
                return FVector2.Zero;
            }
        }

        /// <summary>
        /// 由单纯形重心坐标恢复两侧形状上的 witness 点 (世界空间)。
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void ComputeSimplexWitnessPoints(out FVector2 a, out FVector2 b, ref Simplex s)
        {
            switch (s.Count)
            {
            case 0:
                a = default;
                b = default;
                break;

            case 1:
                a = s.V1.WA;
                b = s.V1.WB;
                break;

            case 2:
                a = Weight2(s.V1.A, s.V1.WA, s.V2.A, s.V2.WA);
                b = Weight2(s.V1.A, s.V1.WB, s.V2.A, s.V2.WB);
                break;

            case 3:
                a = Weight3(s.V1.A, s.V1.WA, s.V2.A, s.V2.WA, s.V3.A, s.V3.WA);
                b = a;
                break;

            default:
                a = default;
                b = default;
                break;
            }
        }

        /// <summary>
        /// 将 2-单纯形投影到原点邻域, 仅保留最接近原点的边或顶点。
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void SolveSimplex2(ref Simplex s)
        {
            FVector2 w1 = s.V1.W;
            FVector2 w2 = s.V2.W;
            FVector2 e12 = B2Math.Sub(w2, w1);

            FP d12_2 = -B2Math.Dot(w1, e12);
            if (d12_2 <= FP.Zero)
            {
                s.V1.A = FP.One;
                s.Count = 1;
                return;
            }

            FP d12_1 = B2Math.Dot(w2, e12);
            if (d12_1 <= FP.Zero)
            {
                s.V2.A = FP.One;
                s.Count = 1;
                s.V1 = s.V2;
                return;
            }

            FP inv_d12 = FP.One / (d12_1 + d12_2);
            s.V1.A = d12_1 * inv_d12;
            s.V2.A = d12_2 * inv_d12;
            s.Count = 2;
        }

        /// <summary>
        /// 将 3-单纯形 (三角形) 规约为原点上最小维数子集并更新重心坐标。
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void SolveSimplex3(ref Simplex s)
        {
            FVector2 w1 = s.V1.W;
            FVector2 w2 = s.V2.W;
            FVector2 w3 = s.V3.W;

            FVector2 e12 = B2Math.Sub(w2, w1);
            FP w1e12 = B2Math.Dot(w1, e12);
            FP w2e12 = B2Math.Dot(w2, e12);
            FP d12_1 = w2e12;
            FP d12_2 = -w1e12;

            FVector2 e13 = B2Math.Sub(w3, w1);
            FP w1e13 = B2Math.Dot(w1, e13);
            FP w3e13 = B2Math.Dot(w3, e13);
            FP d13_1 = w3e13;
            FP d13_2 = -w1e13;

            FVector2 e23 = B2Math.Sub(w3, w2);
            FP w2e23 = B2Math.Dot(w2, e23);
            FP w3e23 = B2Math.Dot(w3, e23);
            FP d23_1 = w3e23;
            FP d23_2 = -w2e23;

            FP n123 = B2Math.Cross(e12, e13);

            FP d123_1 = n123 * B2Math.Cross(w2, w3);
            FP d123_2 = n123 * B2Math.Cross(w3, w1);
            FP d123_3 = n123 * B2Math.Cross(w1, w2);

            if (d12_2 <= FP.Zero && d13_2 <= FP.Zero)
            {
                s.V1.A = FP.One;
                s.Count = 1;
                return;
            }

            if (d12_1 > FP.Zero && d12_2 > FP.Zero && d123_3 <= FP.Zero)
            {
                FP inv_d12 = FP.One / (d12_1 + d12_2);
                s.V1.A = d12_1 * inv_d12;
                s.V2.A = d12_2 * inv_d12;
                s.Count = 2;
                return;
            }

            if (d13_1 > FP.Zero && d13_2 > FP.Zero && d123_2 <= FP.Zero)
            {
                FP inv_d13 = FP.One / (d13_1 + d13_2);
                s.V1.A = d13_1 * inv_d13;
                s.V3.A = d13_2 * inv_d13;
                s.Count = 2;
                s.V2 = s.V3;
                return;
            }

            if (d12_1 <= FP.Zero && d23_2 <= FP.Zero)
            {
                s.V2.A = FP.One;
                s.Count = 1;
                s.V1 = s.V2;
                return;
            }

            if (d13_1 <= FP.Zero && d23_1 <= FP.Zero)
            {
                s.V3.A = FP.One;
                s.Count = 1;
                s.V1 = s.V3;
                return;
            }

            if (d23_1 > FP.Zero && d23_2 > FP.Zero && d123_1 <= FP.Zero)
            {
                FP inv_d23 = FP.One / (d23_1 + d23_2);
                s.V2.A = d23_1 * inv_d23;
                s.V3.A = d23_2 * inv_d23;
                s.Count = 2;
                s.V1 = s.V3;
                return;
            }

            FP inv_d123 = FP.One / (d123_1 + d123_2 + d123_3);
            s.V1.A = d123_1 * inv_d123;
            s.V2.A = d123_2 * inv_d123;
            s.V3.A = d123_3 * inv_d123;
            s.Count = 3;
        }

        /// <summary>
        /// GJK 求两凸 proxy 在指定世界变换下的最近距离与 witness 点, 并刷新 <paramref name="cache"/>。
        /// </summary>
        /// <param name="cache">跨帧单纯形缓存 (读写)</param>
        /// <param name="input">双方 proxy、变换与是否计入半径</param>
        /// <returns>最近点对、距离、迭代次数及单纯形顶点数</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static DistanceOutput ShapeDistance(ref DistanceCache cache, in DistanceInput input)
        {
            DistanceOutput output = new();

            ref readonly DistanceProxy proxyA = ref input.ProxyA;
            ref readonly DistanceProxy proxyB = ref input.ProxyB;

            Transform transformA = input.TransformA;
            Transform transformB = input.TransformB;

            Simplex simplex = MakeSimplexFromCache(cache, proxyA, transformA, proxyB, transformB);

            ref var vertices = ref simplex.Vertices;
            const int k_maxIters = 20;

            FixedArray3<int> saveA = new();
            FixedArray3<int> saveB = new();

            int iter = 0;
            while (iter < k_maxIters)
            {
                int saveCount = simplex.Count;
                for (int i = 0; i < saveCount; ++i)
                {
                    saveA[i] = vertices[i].IndexA;
                    saveB[i] = vertices[i].IndexB;
                }

                switch (simplex.Count)
                {
                case 1:
                    break;

                case 2:
                    SolveSimplex2(ref simplex);
                    break;

                case 3:
                    SolveSimplex3(ref simplex);
                    break;

                default:
                    break;
                }

                if (simplex.Count == 3)
                {
                    break;
                }

                FVector2 d = ComputeSimplexSearchDirection(ref simplex);

                if (B2Math.Dot(d, d) < FP.Epsilon * FP.Epsilon)
                {
                    break;
                }

                ref SimplexVertex vertex = ref simplex.Vertices[simplex.Count];
                vertex.IndexA = FindSupport(proxyA, B2Math.InvRotateVector(transformA.Q, B2Math.Neg(d)));
                vertex.WA = B2Math.TransformPoint(transformA, proxyA.Points[vertex.IndexA]);
                vertex.IndexB = FindSupport(proxyB, B2Math.InvRotateVector(transformB.Q, d));
                vertex.WB = B2Math.TransformPoint(transformB, proxyB.Points[vertex.IndexB]);
                vertex.W = B2Math.Sub(vertex.WB, vertex.WA);

                ++iter;

                bool duplicate = false;
                for (int i = 0; i < saveCount; ++i)
                {
                    if (vertex.IndexA == saveA[i] && vertex.IndexB == saveB[i])
                    {
                        duplicate = true;
                        break;
                    }
                }

                if (duplicate)
                {
                    break;
                }

                ++simplex.Count;
            }

            ComputeSimplexWitnessPoints(out output.PointA, out output.PointB, ref simplex);
            output.Distance = B2Math.Distance(output.PointA, output.PointB);
            output.Iterations = iter;
            output.SimplexCount = simplex.Count;

            MakeSimplexCache(ref cache, ref simplex);

            if (input.UseRadii)
            {
                if (output.Distance < FP.Epsilon)
                {
                    FVector2 p = new FVector2(FP.Half * (output.PointA.X + output.PointB.X), FP.Half * (output.PointA.Y + output.PointB.Y));
                    output.PointA = p;
                    output.PointB = p;
                    output.Distance = FP.Zero;
                }
                else
                {
                    FP rA = proxyA.Radius;
                    FP rB = proxyB.Radius;
                    output.Distance = FP.Max(FP.Zero, output.Distance - rA - rB);
                    FVector2 normal = B2Math.Normalize(B2Math.Sub(output.PointB, output.PointA));
                    FVector2 offsetA = new FVector2(rA * normal.X, rA * normal.Y);
                    FVector2 offsetB = new FVector2(rB * normal.X, rB * normal.Y);
                    output.PointA = B2Math.Add(output.PointA, offsetA);
                    output.PointB = B2Math.Sub(output.PointB, offsetB);
                }
            }

            return output;
        }

        /// <summary>
        /// GJK 形状扫掠投射: 固定 A, 沿 <see cref="ShapeCastPairInput.TranslationB"/> 移动 B, 求首次接触比例与法线。
        /// </summary>
        /// <param name="input">双方 proxy、世界变换、B 的平移与最大比例</param>
        /// <returns>投射命中结果 (<see cref="CastOutput.Hit"/>, 比例, 法线, 点)</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static CastOutput ShapeCast(in ShapeCastPairInput input)
        {
            CastOutput output = new();
            output.Fraction = input.MaxFraction;

            ref readonly DistanceProxy proxyA = ref input.ProxyA;

            Transform xfA = input.TransformA;
            Transform xfB = input.TransformB;
            Transform xf = B2Math.InvMulTransforms(xfA, xfB);

            DistanceProxy proxyB = new DistanceProxy();
            proxyB.Count = input.ProxyB.Count;
            proxyB.Radius = input.ProxyB.Radius;
            for (int i = 0; i < proxyB.Count; ++i)
            {
                proxyB.Points[i] = B2Math.TransformPoint(xf, input.ProxyB.Points[i]);
            }

            FP radius = proxyA.Radius + proxyB.Radius;

            FVector2 r = B2Math.RotateVector(xf.Q, input.TranslationB);
            FP lambda = FP.Zero;
            FP maxFraction = input.MaxFraction;

            Simplex simplex = new();
            simplex.Count = 0;

            ref var vertices = ref simplex.Vertices;

            int indexA = FindSupport(proxyA, B2Math.Neg(r));
            FVector2 wA = proxyA.Points[indexA];
            int indexB = FindSupport(proxyB, r);
            FVector2 wB = proxyB.Points[indexB];
            FVector2 v = B2Math.Sub(wA, wB);

            FP linearSlop = PhysicsConstants.LinearSlop;
            FP sigma = FP.Max(linearSlop, radius - linearSlop);

            const int MaxIters = 20;
            int iter = 0;
            while (iter < MaxIters && v.Length() > sigma + FP.Half * linearSlop)
            {
                output.Iterations += 1;

                indexA = FindSupport(proxyA, B2Math.Neg(v));
                wA = proxyA.Points[indexA];
                indexB = FindSupport(proxyB, v);
                wB = proxyB.Points[indexB];
                FVector2 p = B2Math.Sub(wA, wB);

                v = B2Math.Normalize(v);

                FP vp = B2Math.Dot(v, p);
                FP vr = B2Math.Dot(v, r);
                if (vp - sigma > lambda * vr)
                {
                    if (vr <= FP.Zero)
                    {
                        return output;
                    }

                    lambda = (vp - sigma) / vr;
                    if (lambda > maxFraction)
                    {
                        return output;
                    }

                    simplex.Count = 0;
                }

                ref SimplexVertex vertex = ref vertices[simplex.Count];
                vertex.IndexA = indexB;
                vertex.WA = new FVector2(wB.X + lambda * r.X, wB.Y + lambda * r.Y);
                vertex.IndexB = indexA;
                vertex.WB = wA;
                vertex.W = B2Math.Sub(vertex.WB, vertex.WA);
                vertex.A = FP.One;
                simplex.Count += 1;

                switch (simplex.Count)
                {
                case 1:
                    break;

                case 2:
                    SolveSimplex2(ref simplex);
                    break;

                case 3:
                    SolveSimplex3(ref simplex);
                    break;

                default:
                    break;
                }

                if (simplex.Count == 3)
                {
                    return output;
                }

                v = ComputeSimplexClosestPoint(ref simplex);

                ++iter;
            }

            if (iter == 0 || lambda == FP.Zero)
            {
                return output;
            }

            FVector2 pointA, pointB;
            ComputeSimplexWitnessPoints(out pointB, out pointA, ref simplex);

            FVector2 n = B2Math.Normalize(B2Math.Neg(v));
            FVector2 point = new FVector2(pointA.X + proxyA.Radius * n.X, pointA.Y + proxyA.Radius * n.Y);

            output.Point = B2Math.TransformPoint(xfA, point);
            output.Normal = B2Math.RotateVector(xfA.Q, n);
            output.Fraction = lambda;
            output.Iterations = iter;
            output.Hit = true;
            return output;
        }

        /// <summary>
        /// 由上一次 GJK 单纯形缓存构造 TOI 二分法使用的分离函数 (点/面类型)。
        /// </summary>
        /// <param name="cache">ShapeDistance 写回的缓存 (1 或 2 个顶点有效)</param>
        /// <param name="proxyA">形状 A proxy</param>
        /// <param name="sweepA">A 的扫掠</param>
        /// <param name="proxyB">形状 B proxy</param>
        /// <param name="sweepB">B 的扫掠</param>
        /// <param name="t1">当前时间参数 (构造局部分离轴所用位姿)</param>
        /// <returns>分离函数状态</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static SeparationFunction MakeSeparationFunction(
            in DistanceCache cache,
            in DistanceProxy proxyA,
            in Sweep sweepA,
            in DistanceProxy proxyB,
            in Sweep sweepB,
            FP t1)
        {
            SeparationFunction f = new();

            f.ProxyA = proxyA;
            f.ProxyB = proxyB;
            int count = cache.Count;
            f.SweepA = sweepA;
            f.SweepB = sweepB;

            Transform xfA = GetSweepTransform(sweepA, t1);
            Transform xfB = GetSweepTransform(sweepB, t1);

            if (count == 1)
            {
                f.Type = SeparationType.PointsType;
                FVector2 localPointA = proxyA.Points[cache.IndexA[0]];
                FVector2 localPointB = proxyB.Points[cache.IndexB[0]];
                FVector2 pointA = B2Math.TransformPoint(xfA, localPointA);
                FVector2 pointB = B2Math.TransformPoint(xfB, localPointB);
                f.Axis = B2Math.Normalize(B2Math.Sub(pointB, pointA));
                f.LocalPoint = FVector2.Zero;
                return f;
            }

            if (cache.IndexA[0] == cache.IndexA[1])
            {
                f.Type = SeparationType.FaceBType;
                FVector2 localPointB1 = proxyB.Points[cache.IndexB[0]];
                FVector2 localPointB2 = proxyB.Points[cache.IndexB[1]];

                f.Axis = B2Math.CrossVS(B2Math.Sub(localPointB2, localPointB1), FP.One);
                f.Axis = B2Math.Normalize(f.Axis);
                FVector2 normal = B2Math.RotateVector(xfB.Q, f.Axis);

                f.LocalPoint = new FVector2(FP.Half * (localPointB1.X + localPointB2.X), FP.Half * (localPointB1.Y + localPointB2.Y));
                FVector2 pointB = B2Math.TransformPoint(xfB, f.LocalPoint);

                FVector2 localPointA = proxyA.Points[cache.IndexA[0]];
                FVector2 pointA = B2Math.TransformPoint(xfA, localPointA);

                FP s = B2Math.Dot(B2Math.Sub(pointA, pointB), normal);
                if (s < FP.Zero)
                {
                    f.Axis = B2Math.Neg(f.Axis);
                }

                return f;
            }

            {
                f.Type = SeparationType.FaceAType;
                FVector2 localPointA1 = proxyA.Points[cache.IndexA[0]];
                FVector2 localPointA2 = proxyA.Points[cache.IndexA[1]];

                f.Axis = B2Math.CrossVS(B2Math.Sub(localPointA2, localPointA1), FP.One);
                f.Axis = B2Math.Normalize(f.Axis);
                FVector2 normal = B2Math.RotateVector(xfA.Q, f.Axis);

                f.LocalPoint = new FVector2(FP.Half * (localPointA1.X + localPointA2.X), FP.Half * (localPointA1.Y + localPointA2.Y));
                FVector2 pointA = B2Math.TransformPoint(xfA, f.LocalPoint);

                FVector2 localPointB = proxyB.Points[cache.IndexB[0]];
                FVector2 pointB = B2Math.TransformPoint(xfB, localPointB);

                FP s = B2Math.Dot(B2Math.Sub(pointB, pointA), normal);
                if (s < FP.Zero)
                {
                    f.Axis = B2Math.Neg(f.Axis);
                }

                return f;
            }
        }

        /// <summary>
        /// 在给定时刻沿分离轴求最小分离距离及对应支撑索引 (TOI 内层循环)。
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static FP FindMinSeparation(in SeparationFunction f, out int indexA, out int indexB, FP t)
        {
            Transform xfA = GetSweepTransform(f.SweepA, t);
            Transform xfB = GetSweepTransform(f.SweepB, t);

            switch (f.Type)
            {
            case SeparationType.PointsType:
            {
                FVector2 axisA = B2Math.InvRotateVector(xfA.Q, f.Axis);
                FVector2 axisB = B2Math.InvRotateVector(xfB.Q, B2Math.Neg(f.Axis));

                indexA = FindSupport(f.ProxyA, axisA);
                indexB = FindSupport(f.ProxyB, axisB);

                FVector2 localPointA = f.ProxyA.Points[indexA];
                FVector2 localPointB = f.ProxyB.Points[indexB];

                FVector2 pointA = B2Math.TransformPoint(xfA, localPointA);
                FVector2 pointB = B2Math.TransformPoint(xfB, localPointB);

                FP separation = B2Math.Dot(B2Math.Sub(pointB, pointA), f.Axis);
                return separation;
            }

            case SeparationType.FaceAType:
            {
                FVector2 normal = B2Math.RotateVector(xfA.Q, f.Axis);
                FVector2 pointA = B2Math.TransformPoint(xfA, f.LocalPoint);

                FVector2 axisB = B2Math.InvRotateVector(xfB.Q, B2Math.Neg(normal));

                indexA = -1;
                indexB = FindSupport(f.ProxyB, axisB);

                FVector2 localPointB = f.ProxyB.Points[indexB];
                FVector2 pointB = B2Math.TransformPoint(xfB, localPointB);

                FP separation = B2Math.Dot(B2Math.Sub(pointB, pointA), normal);
                return separation;
            }

            case SeparationType.FaceBType:
            {
                FVector2 normal = B2Math.RotateVector(xfB.Q, f.Axis);
                FVector2 pointB = B2Math.TransformPoint(xfB, f.LocalPoint);

                FVector2 axisA = B2Math.InvRotateVector(xfA.Q, B2Math.Neg(normal));

                indexB = -1;
                indexA = FindSupport(f.ProxyA, axisA);

                FVector2 localPointA = f.ProxyA.Points[indexA];
                FVector2 pointA = B2Math.TransformPoint(xfA, localPointA);

                FP separation = B2Math.Dot(B2Math.Sub(pointA, pointB), normal);
                return separation;
            }

            default:
                indexA = -1;
                indexB = -1;
                return FP.Zero;
            }
        }

        /// <summary>
        /// 使用固定支撑索引在时间 <paramref name="t"/> 上求分离函数值 (不重新求支撑)。
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FP EvaluateSeparation(in SeparationFunction f, int indexA, int indexB, FP t)
        {
            Transform xfA = GetSweepTransform(f.SweepA, t);
            Transform xfB = GetSweepTransform(f.SweepB, t);

            switch (f.Type)
            {
            case SeparationType.PointsType:
            {
                FVector2 localPointA = f.ProxyA.Points[indexA];
                FVector2 localPointB = f.ProxyB.Points[indexB];

                FVector2 pointA = B2Math.TransformPoint(xfA, localPointA);
                FVector2 pointB = B2Math.TransformPoint(xfB, localPointB);

                FP separation = B2Math.Dot(B2Math.Sub(pointB, pointA), f.Axis);
                return separation;
            }

            case SeparationType.FaceAType:
            {
                FVector2 normal = B2Math.RotateVector(xfA.Q, f.Axis);
                FVector2 pointA = B2Math.TransformPoint(xfA, f.LocalPoint);

                FVector2 localPointB = f.ProxyB.Points[indexB];
                FVector2 pointB = B2Math.TransformPoint(xfB, localPointB);

                FP separation = B2Math.Dot(B2Math.Sub(pointB, pointA), normal);
                return separation;
            }

            case SeparationType.FaceBType:
            {
                FVector2 normal = B2Math.RotateVector(xfB.Q, f.Axis);
                FVector2 pointB = B2Math.TransformPoint(xfB, f.LocalPoint);

                FVector2 localPointA = f.ProxyA.Points[indexA];
                FVector2 pointA = B2Math.TransformPoint(xfA, localPointA);

                FP separation = B2Math.Dot(B2Math.Sub(pointA, pointB), normal);
                return separation;
            }

            default:
                return FP.Zero;
            }
        }

        /// <summary>
        /// 连续碰撞 TOI: 在 [0, <see cref="TOIInput.TMax"/>] 上求两扫掠凸体首次达到接触带的时间。
        /// </summary>
        /// <param name="input">双方 proxy、扫掠与最大时间</param>
        /// <returns>TOI 状态与时刻</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static TOIOutput TimeOfImpact(in TOIInput input)
        {
            TOIOutput output;
            output.State = TOIState.Unknown;
            output.T = input.TMax;

            ref readonly DistanceProxy proxyA = ref input.ProxyA;
            ref readonly DistanceProxy proxyB = ref input.ProxyB;

            ref readonly Sweep sweepA = ref input.SweepA;
            ref readonly Sweep sweepB = ref input.SweepB;
            FP tMax = input.TMax;

            FP totalRadius = proxyA.Radius + proxyB.Radius;
            FP target = FP.Max(PhysicsConstants.LinearSlop, totalRadius - PhysicsConstants.LinearSlop);
            FP tolerance = FP.Quarter * PhysicsConstants.LinearSlop;

            FP t1 = FP.Zero;
            const int k_maxIterations = 20;
            int iter = 0;

            DistanceCache cache = new();
            DistanceInput distanceInput;
            distanceInput.ProxyA = input.ProxyA;
            distanceInput.ProxyB = input.ProxyB;
            distanceInput.UseRadii = false;

            for (;;)
            {
                Transform xfA = GetSweepTransform(sweepA, t1);
                Transform xfB = GetSweepTransform(sweepB, t1);

                distanceInput.TransformA = xfA;
                distanceInput.TransformB = xfB;
                DistanceOutput distanceOutput = ShapeDistance(ref cache, in distanceInput);

                if (distanceOutput.Distance <= FP.Zero)
                {
                    output.State = TOIState.Overlapped;
                    output.T = FP.Zero;
                    break;
                }

                if (distanceOutput.Distance < target + tolerance)
                {
                    output.State = TOIState.Hit;
                    output.T = t1;
                    break;
                }

                SeparationFunction fcn = MakeSeparationFunction(cache, proxyA, sweepA, proxyB, sweepB, t1);

                bool done = false;
                FP t2 = tMax;
                int pushBackIter = 0;
                for (;;)
                {
                    int indexA, indexB;
                    FP s2 = FindMinSeparation(in fcn, out indexA, out indexB, t2);

                    if (s2 > target + tolerance)
                    {
                        output.State = TOIState.Separated;
                        output.T = tMax;
                        done = true;
                        break;
                    }

                    if (s2 > target - tolerance)
                    {
                        t1 = t2;
                        break;
                    }

                    FP s1 = EvaluateSeparation(fcn, indexA, indexB, t1);

                    if (s1 < target - tolerance)
                    {
                        output.State = TOIState.Failed;
                        output.T = t1;
                        done = true;
                        break;
                    }

                    if (s1 <= target + tolerance)
                    {
                        output.State = TOIState.Hit;
                        output.T = t1;
                        done = true;
                        break;
                    }

                    int rootIterCount = 0;
                    FP a1 = t1, a2 = t2;
                    for (;;)
                    {
                        FP t;
                        if ((rootIterCount & 1) == 1)
                        {
                            t = a1 + (target - s1) * (a2 - a1) / (s2 - s1);
                        }
                        else
                        {
                            t = FP.Half * (a1 + a2);
                        }

                        ++rootIterCount;

                        FP s = EvaluateSeparation(fcn, indexA, indexB, t);

                        if (FP.Abs(s - target) < tolerance)
                        {
                            t2 = t;
                            break;
                        }

                        if (s > target)
                        {
                            a1 = t;
                            s1 = s;
                        }
                        else
                        {
                            a2 = t;
                            s2 = s;
                        }

                        if (rootIterCount == 50)
                        {
                            break;
                        }
                    }

                    ++pushBackIter;

                    if (pushBackIter == PhysicsConstants.MaxPolygonVertices)
                    {
                        break;
                    }
                }

                ++iter;

                if (done)
                {
                    break;
                }

                if (iter == k_maxIterations)
                {
                    output.State = TOIState.Failed;
                    output.T = t1;
                    break;
                }
            }

            return output;
        }
    }
}
