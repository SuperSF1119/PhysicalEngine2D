// ═══════════════════════════════════════════════════════════════════════════════
// GeometryFunc.cs
// 计划归属: impl-m02 — M02 多边形碰撞 SAT+GJK (WorldQuery 几何查询辅助)
// 计划文件: .cursor/plans/ecs_physics_full_v1_3c2cbe30.plan.md
// 对应文档: Docs/Modules/M02/GeometryFunc.md (点包含 / 射线投射 / 形状投射段)
// 功能概述: WorldQuery 几何查询辅助函数:
//          - PointInXxx: 点包含测试 (Circle/Capsule/Polygon)
//          - RayCastXxx: 射线投射 (Circle/Capsule/Segment/Polygon)
//          - ShapeCastXxx: 形状投射 (Circle/Capsule/Segment/Polygon, 封装 DistanceFunc.ShapeCast)
//          WorldQuery 调用路径 (非逐帧热路径, 但仍需 Burst 兼容)。
//          行为参考: FixedBox2DV3/Collision/Geometry/Geometry.cs (仅作行为对照, 按 M02 计划重新实现)。
// ═══════════════════════════════════════════════════════════════════════════════

using System.Runtime.CompilerServices;
using Unity.Burst;

namespace CustomECS.Physics
{
    /// <summary>
    /// WorldQuery 几何查询辅助函数集: 点包含测试、射线投射、形状投射。
    /// <para>供 BroadPhase 叶节点回调和 WorldQuery API 使用, Burst 兼容。</para>
    /// </summary>
    [BurstCompile]
    public static class GeometryFunc
    {
        // ──────────────────────────────────────────────────────────────────
        //  验证辅助
        // ──────────────────────────────────────────────────────────────────

        /// <summary>
        /// 验证射线输入是否合法 (起点/方向有效、MaxFraction 在合理范围内)。
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool IsValidRay(in RayCastInput input)
        {
            return B2Math.Vec2_IsValid(input.Origin)
                && B2Math.Vec2_IsValid(input.Translation)
                && PhysicsConstants.IsValid(input.MaxFraction)
                && FP.Zero <= input.MaxFraction
                && input.MaxFraction < PhysicsConstants.Huge;
        }

        // ──────────────────────────────────────────────────────────────────
        //  点包含测试 (PointInXxx)
        // ──────────────────────────────────────────────────────────────────

        /// <summary>
        /// 判断点是否在圆形内 (含边界)。
        /// <para>功能: 本地空间距离平方 ≤ r², 零分支热路径。</para>
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool PointInCircle(FVector2 point, in Circle shape)
        {
            return B2Math.DistanceSquared(point, shape.Center) <= shape.Radius * shape.Radius;
        }

        /// <summary>
        /// 判断点是否在胶囊体内 (含边界)。
        /// <para>功能: 投影到轴线段, 夹紧后距离平方 ≤ r²。</para>
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool PointInCapsule(FVector2 point, in Capsule shape)
        {
            FP rr = shape.Radius * shape.Radius;
            FVector2 p1 = shape.Center1;
            FVector2 p2 = shape.Center2;

            FVector2 d = B2Math.Sub(p2, p1);
            FP dd = B2Math.Dot(d, d);
            if (dd == FP.Zero)
            {
                return B2Math.DistanceSquared(point, p1) <= rr;
            }

            FP t = B2Math.Dot(B2Math.Sub(point, p1), d) / dd;
            t = FP.Max(FP.Zero, FP.Min(FP.One, t));
            FVector2 c = B2Math.MulAdd(p1, t, d);

            return B2Math.DistanceSquared(point, c) <= rr;
        }

        /// <summary>
        /// 判断点是否在凸多边形内 (含圆角边界)。
        /// <para>功能: 通过 GJK 计算点到多边形核心的距离, 与 Radius 比较。</para>
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool PointInPolygon(FVector2 point, in Polygon shape)
        {
            DistanceInput input = new();
            input.ProxyA = DistanceFunc.MakeProxy(shape.Vertices, shape.Count, FP.Zero);
            input.ProxyB = DistanceFunc.MakeProxy(point, FP.Zero);
            input.TransformA = Transform.Identity;
            input.TransformB = Transform.Identity;
            input.UseRadii = false;

            DistanceCache cache = new();
            DistanceOutput output = DistanceFunc.ShapeDistance(ref cache, input);

            return output.Distance <= shape.Radius;
        }

        // ──────────────────────────────────────────────────────────────────
        //  射线投射 (RayCastXxx)
        // ──────────────────────────────────────────────────────────────────

        /// <summary>
        /// 射线投射到圆形。解析解: 联立射线参数方程与圆方程求最近交点。
        /// <para>功能: 返回 CastOutput (命中点/法线/分数), Hit=false 表示未命中。</para>
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static CastOutput RayCastCircle(in RayCastInput input, in Circle shape)
        {

            FVector2 p = shape.Center;
            CastOutput output = new();

            FVector2 s = B2Math.Sub(input.Origin, p);
            var (d, length) = B2Math.GetLengthAndNormalize(input.Translation);
            if (length == FP.Zero)
            {
                return output;
            }

            FP t = -B2Math.Dot(s, d);
            FVector2 c = B2Math.MulAdd(s, t, d);
            FP cc = B2Math.Dot(c, c);
            FP r = shape.Radius;
            FP rr = r * r;

            if (cc > rr)
            {
                return output;
            }

            FP h = FP.Sqrt(rr - cc);
            FP fraction = t - h;

            if (fraction < FP.Zero || input.MaxFraction * length < fraction)
            {
                return output;
            }

            FVector2 hitPoint = B2Math.MulAdd(s, fraction, d);
            output.Fraction = fraction / length;
            output.Normal = B2Math.Normalize(hitPoint);
            output.Point = B2Math.MulAdd(p, shape.Radius, output.Normal);
            output.Hit = true;

            return output;
        }

        /// <summary>
        /// 射线投射到胶囊体。轴向射线-胶囊侧面交叉, 端点退化为圆投射。
        /// <para>功能: 处理退化(零长度→圆)、内部起点(端点分支)、侧面相交三种情况。</para>
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static CastOutput RayCastCapsule(in RayCastInput input, in Capsule shape)
        {

            CastOutput output = new();

            FVector2 v1 = shape.Center1;
            FVector2 v2 = shape.Center2;
            FVector2 e = B2Math.Sub(v2, v1);

            var (a, capsuleLength) = B2Math.GetLengthAndNormalize(e);
            if (capsuleLength < FP.Epsilon)
            {
                Circle circle = new(v1, shape.Radius);
                return RayCastCircle(input, circle);
            }

            FVector2 p1 = input.Origin;
            FVector2 d = input.Translation;

            FVector2 q = B2Math.Sub(p1, v1);
            FP qa = B2Math.Dot(q, a);
            FVector2 qp = B2Math.MulAdd(q, -qa, a);

            FP radius = shape.Radius;

            if (B2Math.Dot(qp, qp) < radius * radius)
            {
                if (qa < FP.Zero)
                {
                    Circle circle = new(v1, shape.Radius);
                    return RayCastCircle(input, circle);
                }

                if (qa > capsuleLength)
                {
                    Circle circle = new(v2, shape.Radius);
                    return RayCastCircle(input, circle);
                }

                return output;
            }

            FVector2 n = new(a.Y, -a.X);
            var (u, rayLength) = B2Math.GetLengthAndNormalize(d);

            FP den = -a.X * u.Y + u.X * a.Y;
            if (-FP.Epsilon < den && den < FP.Epsilon)
            {
                return output;
            }

            FVector2 b1 = B2Math.MulSub(q, radius, n);
            FVector2 b2 = B2Math.MulAdd(q, radius, n);
            FP invDen = FP.One / den;

            FP s21 = (a.X * b1.Y - b1.X * a.Y) * invDen;
            FP s22 = (a.X * b2.Y - b2.X * a.Y) * invDen;

            FP s2;
            FVector2 b;
            if (s21 < s22)
            {
                s2 = s21;
                b = b1;
            }
            else
            {
                s2 = s22;
                b = b2;
                n = B2Math.Neg(n);
            }

            if (s2 < FP.Zero || input.MaxFraction * rayLength < s2)
            {
                return output;
            }

            FP s1 = (-b.X * u.Y + u.X * b.Y) * invDen;

            if (s1 < FP.Zero)
            {
                Circle circle = new(v1, shape.Radius);
                return RayCastCircle(input, circle);
            }
            else if (capsuleLength < s1)
            {
                Circle circle = new(v2, shape.Radius);
                return RayCastCircle(input, circle);
            }
            else
            {
                output.Fraction = s2 / rayLength;
                output.Point = B2Math.Add(B2Math.Lerp(v1, v2, s1 / capsuleLength), B2Math.MulSV(shape.Radius, n));
                output.Normal = n;
                output.Hit = true;
                return output;
            }
        }

        /// <summary>
        /// 射线投射到线段 (可选单侧)。射线-线段平面交叉。
        /// <para>功能: oneSided=true 时只检测法线正面碰撞 (链段场景)。</para>
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static CastOutput RayCastSegment(in RayCastInput input, in Segment shape, bool oneSided)
        {
            if (oneSided)
            {
                FP offset = B2Math.Cross(B2Math.Sub(input.Origin, shape.Point1), B2Math.Sub(shape.Point2, shape.Point1));
                if (offset < FP.Zero)
                {
                    return new CastOutput();
                }
            }

            FVector2 p1 = input.Origin;
            FVector2 d = input.Translation;
            FVector2 v1 = shape.Point1;
            FVector2 v2 = shape.Point2;
            FVector2 e = B2Math.Sub(v2, v1);

            CastOutput output = new();

            var (eUnit, length) = B2Math.GetLengthAndNormalize(e);
            if (length == FP.Zero)
            {
                return output;
            }

            FVector2 normal = B2Math.RightPerp(eUnit);
            FP numerator = B2Math.Dot(normal, B2Math.Sub(v1, p1));
            FP denominator = B2Math.Dot(normal, d);

            if (denominator == FP.Zero)
            {
                return output;
            }

            FP t = numerator / denominator;
            if (t < FP.Zero || input.MaxFraction < t)
            {
                return output;
            }

            FVector2 p = B2Math.MulAdd(p1, t, d);
            FP s = B2Math.Dot(B2Math.Sub(p, v1), eUnit);
            if (s < FP.Zero || length < s)
            {
                return output;
            }

            if (numerator > FP.Zero)
            {
                normal = B2Math.Neg(normal);
            }

            output.Fraction = t;
            output.Point = B2Math.MulAdd(p1, t, d);
            output.Normal = normal;
            output.Hit = true;

            return output;
        }

        /// <summary>
        /// 射线投射到凸多边形。零半径走 SAT 半平面裁剪, 有半径走 ShapeCast。
        /// <para>功能: radius==0 时使用 Slab 法高效求解; radius>0 时退化为 GJK ShapeCast。</para>
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static CastOutput RayCastPolygon(in RayCastInput input, in Polygon shape)
        {

            if (shape.Radius == FP.Zero)
            {
                FVector2 p1 = input.Origin;
                FVector2 d = input.Translation;
                FP lower = FP.Zero, upper = input.MaxFraction;
                int index = -1;

                CastOutput output = new();

                for (int i = 0; i < shape.Count; ++i)
                {
                    FP numerator = B2Math.Dot(shape.Normals[i], B2Math.Sub(shape.Vertices[i], p1));
                    FP denominator = B2Math.Dot(shape.Normals[i], d);

                    if (denominator == FP.Zero)
                    {
                        if (numerator < FP.Zero)
                        {
                            return output;
                        }
                    }
                    else
                    {
                        if (denominator < FP.Zero && numerator < lower * denominator)
                        {
                            lower = numerator / denominator;
                            index = i;
                        }
                        else if (denominator > FP.Zero && numerator < upper * denominator)
                        {
                            upper = numerator / denominator;
                        }
                    }

                    if (upper < lower)
                    {
                        return output;
                    }
                }


                if (index >= 0)
                {
                    output.Fraction = lower;
                    output.Normal = shape.Normals[index];
                    output.Point = B2Math.MulAdd(p1, lower, d);
                    output.Hit = true;
                }

                return output;
            }

            ShapeCastPairInput castInput;
            castInput.ProxyA = DistanceFunc.MakeProxy(shape.Vertices, shape.Count, shape.Radius);
            castInput.ProxyB = DistanceFunc.MakeProxy(input.Origin, FP.Zero);
            castInput.TransformA = Transform.Identity;
            castInput.TransformB = Transform.Identity;
            castInput.TranslationB = input.Translation;
            castInput.MaxFraction = input.MaxFraction;
            return DistanceFunc.ShapeCast(castInput);
        }

        // ──────────────────────────────────────────────────────────────────
        //  形状投射 (ShapeCastXxx) — 封装 DistanceFunc.ShapeCast
        // ──────────────────────────────────────────────────────────────────

        /// <summary>
        /// 形状投射到圆形。将圆转为单点 Proxy, 调用 GJK ShapeCast。
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static CastOutput ShapeCastCircle(in ShapeCastInput input, in Circle shape)
        {
            ShapeCastPairInput pairInput;
            pairInput.ProxyA = DistanceFunc.MakeProxy(shape.Center, shape.Radius);
            pairInput.ProxyB = DistanceFunc.MakeProxy(input.Points, input.Count, input.Radius);
            pairInput.TransformA = Transform.Identity;
            pairInput.TransformB = Transform.Identity;
            pairInput.TranslationB = input.Translation;
            pairInput.MaxFraction = input.MaxFraction;

            return DistanceFunc.ShapeCast(pairInput);
        }

        /// <summary>
        /// 形状投射到胶囊体。将胶囊转为 2 点 Proxy, 调用 GJK ShapeCast。
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static CastOutput ShapeCastCapsule(in ShapeCastInput input, in Capsule shape)
        {
            FixedArray8<FVector2> capPoints = new();
            capPoints[0] = shape.Center1;
            capPoints[1] = shape.Center2;

            ShapeCastPairInput pairInput;
            pairInput.ProxyA = DistanceFunc.MakeProxy(capPoints, 2, shape.Radius);
            pairInput.ProxyB = DistanceFunc.MakeProxy(input.Points, input.Count, input.Radius);
            pairInput.TransformA = Transform.Identity;
            pairInput.TransformB = Transform.Identity;
            pairInput.TranslationB = input.Translation;
            pairInput.MaxFraction = input.MaxFraction;

            return DistanceFunc.ShapeCast(pairInput);
        }

        /// <summary>
        /// 形状投射到线段。将线段转为 2 点零半径 Proxy, 调用 GJK ShapeCast。
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static CastOutput ShapeCastSegment(in ShapeCastInput input, in Segment shape)
        {
            FixedArray8<FVector2> segPoints = new();
            segPoints[0] = shape.Point1;
            segPoints[1] = shape.Point2;

            ShapeCastPairInput pairInput;
            pairInput.ProxyA = DistanceFunc.MakeProxy(segPoints, 2, FP.Zero);
            pairInput.ProxyB = DistanceFunc.MakeProxy(input.Points, input.Count, input.Radius);
            pairInput.TransformA = Transform.Identity;
            pairInput.TransformB = Transform.Identity;
            pairInput.TranslationB = input.Translation;
            pairInput.MaxFraction = input.MaxFraction;

            return DistanceFunc.ShapeCast(pairInput);
        }

        /// <summary>
        /// 形状投射到凸多边形。将多边形顶点 + 半径作为 ProxyA, 调用 GJK ShapeCast。
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static CastOutput ShapeCastPolygon(in ShapeCastInput input, in Polygon shape)
        {
            ShapeCastPairInput pairInput;
            pairInput.ProxyA = DistanceFunc.MakeProxy(shape.Vertices, shape.Count, shape.Radius);
            pairInput.ProxyB = DistanceFunc.MakeProxy(input.Points, input.Count, input.Radius);
            pairInput.TransformA = Transform.Identity;
            pairInput.TransformB = Transform.Identity;
            pairInput.TranslationB = input.Translation;
            pairInput.MaxFraction = input.MaxFraction;

            return DistanceFunc.ShapeCast(pairInput);
        }
    }
}
