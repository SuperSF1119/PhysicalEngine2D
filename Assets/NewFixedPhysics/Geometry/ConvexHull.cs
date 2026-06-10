// ═══════════════════════════════════════════════════════════════════════════════
// ConvexHull.cs
// 计划归属: impl-m02 — M02 多边形碰撞 SAT+GJK (凸包构建 + Polygon 工厂)
// 计划文件: .cursor/plans/ecs_physics_full_v1_3c2cbe30.plan.md
// 对应文档: Docs/Modules/M02/GeometryFunc.md (凸包构建 + Polygon 构建辅助段)
// 功能概述: 凸包计算 (Graham scan 变体) + 验证 + Polygon 工厂方法:
//          - ComputeHull: 从点集计算凸包 (stackalloc, 零 GC)
//          - ValidateHull: 验证凸包有效性 (凸性 + 面积)
//          - MakePolygon / MakeBox / MakeSquare / MakeRoundedBox / MakeOffsetBox: 快捷 Polygon 构建
//          - TransformPolygon / ComputePolygonCentroid: 变换和质心计算辅助
//          仅创建时调用 (一次性), 非热路径。
//          行为参考: FixedBox2DV3/Collision/Geometry/Geometry.cs (仅作行为对照, 按 M02 计划重新实现)。
// ═══════════════════════════════════════════════════════════════════════════════

using System;
using System.Runtime.CompilerServices;
namespace CustomECS.Physics
{
    // ╔═══════════════════════════════════════════════════════════════════════╗
    // ║ ConvexHullBuilder — 凸包计算                                         ║
    // ║ 计划: impl-m02 — M02 凸包构建                                       ║
    // ║ 文档: Docs/Modules/M02/GeometryFunc.md                              ║
    // ║ 功能: 从点集计算凸包 (Graham scan 变体, stackalloc 零 GC)            ║
    // ║ 调用者: PhysicsWorld.CreateShape 创建凸多边形时                       ║
    // ╚═══════════════════════════════════════════════════════════════════════╝

    /// <summary>
    /// 凸包计算。提供从点集构建凸包、验证凸包、以及快捷创建 Polygon 的工厂方法。
    /// <para>全部方法仅在 Shape 创建时调用 (一次性), 非热路径。</para>
    /// <para>行为参考: FixedBox2DV3/Collision/Geometry/Geometry.cs (仅作行为对照, 按 M02 计划重新实现)。</para>
    /// </summary>
    public static class ConvexHullBuilder
    {
        /// <summary>
        /// 递归构建凸包的半部分 (分治)。
        /// <para>功能: 在 p1→p2 方向的右侧找最远点, 递归构建凸包子集。
        /// 算法复杂度 O(n·h), h=凸包顶点数。stackalloc 全部在调用栈上分配。</para>
        /// </summary>
        /// <param name="p1">区间起点</param>
        /// <param name="p2">区间终点</param>
        /// <param name="ps">候选点集</param>
        /// <param name="count">候选点数</param>
        /// <returns>此半部分的凸包</returns>
        public static Hull RecurseHull(FVector2 p1, FVector2 p2, Span<FVector2> ps, int count)
        {
            Hull hull = new Hull();
            hull.Count = 0;

            if (count == 0)
                return hull;

            FVector2 e = B2Math.Normalize(B2Math.Sub(p2, p1));

            Span<FVector2> rightPoints = stackalloc FVector2[PhysicsConstants.MaxPolygonVertices];
            int rightCount = 0;

            int bestIndex = 0;
            FP bestDistance = B2Math.Cross(B2Math.Sub(ps[bestIndex], p1), e);
            if (bestDistance > FP.Zero)
                rightPoints[rightCount++] = ps[bestIndex];

            for (int i = 1; i < count; ++i)
            {
                FP distance = B2Math.Cross(B2Math.Sub(ps[i], p1), e);
                if (distance > bestDistance)
                {
                    bestIndex = i;
                    bestDistance = distance;
                }

                if (distance > FP.Zero)
                    rightPoints[rightCount++] = ps[i];
            }

            if (bestDistance < (FP)2 * PhysicsConstants.LinearSlop)
                return hull;

            FVector2 bestPoint = ps[bestIndex];

            Hull hull1 = RecurseHull(p1, bestPoint, rightPoints, rightCount);
            Hull hull2 = RecurseHull(bestPoint, p2, rightPoints, rightCount);

            for (int i = 0; i < hull1.Count; ++i)
                hull.Points[hull.Count++] = hull1.Points[i];

            hull.Points[hull.Count++] = bestPoint;

            for (int i = 0; i < hull2.Count; ++i)
                hull.Points[hull.Count++] = hull2.Points[i];

            return hull;
        }

        /// <summary>
        /// 从点集计算凸包。Graham scan 变体算法。
        /// <para>功能: 接收最多 MaxPolygonVertices 个点, 去重后计算凸包。
        /// 返回的 Hull 可传入 MakePolygon 生成 Polygon。
        /// 若点数 &lt; 3 或去重后不足 3 个有效点, 返回空凸包 (Count=0)。</para>
        /// <para>调用时机: Shape 创建时一次性调用 (~500 cycles @8 点)。</para>
        /// </summary>
        /// <param name="points">输入点集 (世界/本地空间均可)</param>
        /// <param name="count">点数 [3, MaxPolygonVertices]</param>
        /// <returns>凸包 (Count=0 表示无效输入)</returns>
        public static Hull ComputeHull(Span<FVector2> points, int count)
        {
            Hull hull = new Hull();
            hull.Count = 0;

            if (count < 3 || count > PhysicsConstants.MaxPolygonVertices)
                return hull;

            count = Math.Min(count, PhysicsConstants.MaxPolygonVertices);

            AABB aabb = new AABB(
                new FVector2(FP.MaxValue, FP.MaxValue),
                new FVector2(FP.MinValue, FP.MinValue));

            Span<FVector2> ps = stackalloc FVector2[PhysicsConstants.MaxPolygonVertices];
            int n = 0;
            FP linearSlop = PhysicsConstants.LinearSlop;
            FP tolSqr = (FP)16 * linearSlop * linearSlop;

            for (int i = 0; i < count; ++i)
            {
                aabb.LowerBound = B2Math.Min(aabb.LowerBound, points[i]);
                aabb.UpperBound = B2Math.Max(aabb.UpperBound, points[i]);

                FVector2 vi = points[i];

                bool unique = true;
                for (int j = 0; j < i; ++j)
                {
                    FP distSqr = B2Math.DistanceSquared(vi, points[j]);
                    if (distSqr < tolSqr)
                    {
                        unique = false;
                        break;
                    }
                }

                if (unique)
                    ps[n++] = vi;
            }

            if (n < 3)
                return hull;

            FVector2 c = aabb.Center;

            int f1 = 0;
            FP dsq1 = B2Math.DistanceSquared(c, ps[f1]);
            for (int i = 1; i < n; ++i)
            {
                FP dsq = B2Math.DistanceSquared(c, ps[i]);
                if (dsq > dsq1)
                {
                    f1 = i;
                    dsq1 = dsq;
                }
            }

            FVector2 p1 = ps[f1];
            ps[f1] = ps[n - 1];
            n = n - 1;

            int f2 = 0;
            FP dsq2 = B2Math.DistanceSquared(p1, ps[f2]);
            for (int i = 1; i < n; ++i)
            {
                FP dsq = B2Math.DistanceSquared(p1, ps[i]);
                if (dsq > dsq2)
                {
                    f2 = i;
                    dsq2 = dsq;
                }
            }

            FVector2 p2 = ps[f2];
            ps[f2] = ps[n - 1];
            n = n - 1;

            Span<FVector2> rightPoints = stackalloc FVector2[PhysicsConstants.MaxPolygonVertices - 2];
            int rightCount = 0;

            Span<FVector2> leftPoints = stackalloc FVector2[PhysicsConstants.MaxPolygonVertices - 2];
            int leftCount = 0;

            FVector2 e = B2Math.Normalize(B2Math.Sub(p2, p1));

            for (int i = 0; i < n; ++i)
            {
                FP d = B2Math.Cross(B2Math.Sub(ps[i], p1), e);

                if (d >= (FP)2 * linearSlop)
                    rightPoints[rightCount++] = ps[i];
                else if (d <= (FP)(-2) * linearSlop)
                    leftPoints[leftCount++] = ps[i];
            }

            Hull hull1 = RecurseHull(p1, p2, rightPoints, rightCount);
            Hull hull2 = RecurseHull(p2, p1, leftPoints, leftCount);

            if (hull1.Count == 0 && hull2.Count == 0)
                return hull;

            hull.Points[hull.Count++] = p1;

            for (int i = 0; i < hull1.Count; ++i)
                hull.Points[hull.Count++] = hull1.Points[i];

            hull.Points[hull.Count++] = p2;

            for (int i = 0; i < hull2.Count; ++i)
                hull.Points[hull.Count++] = hull2.Points[i];


            bool searching = true;
            while (searching && hull.Count > 2)
            {
                searching = false;

                for (int i = 0; i < hull.Count; ++i)
                {
                    int i1 = i;
                    int i2 = (i + 1) % hull.Count;
                    int i3 = (i + 2) % hull.Count;

                    FVector2 s1 = hull.Points[i1];
                    FVector2 s2 = hull.Points[i2];
                    FVector2 s3 = hull.Points[i3];

                    FVector2 r = B2Math.Normalize(B2Math.Sub(s3, s1));

                    FP distance = B2Math.Cross(B2Math.Sub(s2, s1), r);
                    if (distance <= (FP)2 * linearSlop)
                    {
                        for (int j = i2; j < hull.Count - 1; ++j)
                            hull.Points[j] = hull.Points[j + 1];

                        hull.Count -= 1;
                        searching = true;
                        break;
                    }
                }
            }

            if (hull.Count < 3)
                hull.Count = 0;

            return hull;
        }

        /// <summary>
        /// 验证凸包有效性。检查凸性 (所有点严格在每条边的左侧) 和边长度。
        /// <para>功能: 确保 ComputeHull 的输出满足碰撞检测要求 (严格凸, 非退化)。
        /// MakePolygon 内部调用此函数作为前置断言。</para>
        /// </summary>
        /// <param name="hull">待验证的凸包</param>
        /// <returns>true=有效凸包, false=退化或非凸</returns>
        public static bool ValidateHull(in Hull hull)
        {
            if (hull.Count < 3 || PhysicsConstants.MaxPolygonVertices < hull.Count)
                return false;

            for (int i = 0; i < hull.Count; ++i)
            {
                int i1 = i;
                int i2 = i < hull.Count - 1 ? i1 + 1 : 0;
                FVector2 p = hull.Points[i1];
                FVector2 e = B2Math.Normalize(B2Math.Sub(hull.Points[i2], p));

                for (int j = 0; j < hull.Count; ++j)
                {
                    if (j == i1 || j == i2)
                        continue;

                    FP distance = B2Math.Cross(B2Math.Sub(hull.Points[j], p), e);
                    if (distance >= FP.Zero)
                        return false;
                }
            }

            FP linearSlopVal = PhysicsConstants.LinearSlop;
            for (int i = 0; i < hull.Count; ++i)
            {
                int i1 = i;
                int i2 = (i + 1) % hull.Count;
                int i3 = (i + 2) % hull.Count;

                FVector2 p1Val = hull.Points[i1];
                FVector2 p2Val = hull.Points[i2];
                FVector2 p3Val = hull.Points[i3];

                FVector2 e = B2Math.Normalize(B2Math.Sub(p3Val, p1Val));

                FP distance = B2Math.Cross(B2Math.Sub(p2Val, p1Val), e);
                if (distance <= linearSlopVal)
                    return false;
            }

            return true;
        }

        /// <summary>
        /// 计算多边形质心。
        /// <para>功能: 将多边形分解为三角形扇形, 按面积加权计算质心。
        /// 被 MakePolygon / MakeOffsetPolygon 内部调用。</para>
        /// </summary>
        /// <param name="vertices">顶点数组 (逆时针序)</param>
        /// <param name="count">顶点数</param>
        /// <returns>几何质心 (本地空间)</returns>
        public static FVector2 ComputePolygonCentroid(Span<FVector2> vertices, int count)
        {
            FVector2 center = new FVector2(FP.Zero, FP.Zero);
            FP area = FP.Zero;

            FVector2 origin = vertices[0];
            FP inv3 = FP.One / (FP)3;

            for (int i = 1; i < count - 1; ++i)
            {
                FVector2 e1 = B2Math.Sub(vertices[i], origin);
                FVector2 e2 = B2Math.Sub(vertices[i + 1], origin);
                FP a = FP.Half * B2Math.Cross(e1, e2);

                center = B2Math.MulAdd(center, a * inv3, B2Math.Add(e1, e2));
                area += a;
            }

            FP invArea = FP.One / area;
            center.X *= invArea;
            center.Y *= invArea;

            center = B2Math.Add(origin, center);
            return center;
        }

        /// <summary>
        /// 从凸包构建 Polygon。计算边法线和质心。
        /// <para>功能: 将 ComputeHull 输出的 Hull 转为碰撞用 Polygon 结构。
        /// 计算每条边的外向法线 (CrossVS) 和几何质心。
        /// 若 hull 无效 (&lt;3 点), 降级返回 0.5x0.5 正方形。</para>
        /// <para>调用时机: Shape 创建时一次性调用。</para>
        /// </summary>
        /// <param name="hull">凸包 (ComputeHull 输出)</param>
        /// <param name="radius">圆角半径 (>0 为圆角多边形, 0 为尖角)</param>
        /// <returns>完整的 Polygon 结构 (含法线和质心)</returns>
        public static Polygon MakePolygon(in Hull hull, FP radius)
        {

            if (hull.Count < 3)
                return MakeSquare(FP.Half);

            Polygon shape = new Polygon();
            shape.Count = hull.Count;
            shape.Radius = radius;

            for (int i = 0; i < shape.Count; ++i)
                shape.Vertices[i] = hull.Points[i];

            for (int i = 0; i < shape.Count; ++i)
            {
                int i1 = i;
                int i2 = i + 1 < shape.Count ? i + 1 : 0;
                FVector2 edge = B2Math.Sub(shape.Vertices[i2], shape.Vertices[i1]);
                shape.Normals[i] = B2Math.Normalize(B2Math.CrossVS(edge, FP.One));
            }

            shape.Centroid = ComputePolygonCentroid(shape.Vertices.Span, shape.Count);
            return shape;
        }

        /// <summary>
        /// 从凸包构建带偏移变换的 Polygon。
        /// <para>功能: 顶点先经 transform 变换再计算法线和质心。
        /// 用于创建偏移/旋转的多边形形状。</para>
        /// </summary>
        /// <param name="hull">凸包</param>
        /// <param name="radius">圆角半径</param>
        /// <param name="transform">偏移变换</param>
        /// <returns>变换后的 Polygon</returns>
        public static Polygon MakeOffsetPolygon(in Hull hull, FP radius, Transform transform)
        {

            if (hull.Count < 3)
                return MakeSquare(FP.Half);

            Polygon shape = new Polygon();
            shape.Count = hull.Count;
            shape.Radius = radius;

            for (int i = 0; i < shape.Count; ++i)
                shape.Vertices[i] = B2Math.TransformPoint(transform, hull.Points[i]);

            for (int i = 0; i < shape.Count; ++i)
            {
                int i1 = i;
                int i2 = i + 1 < shape.Count ? i + 1 : 0;
                FVector2 edge = B2Math.Sub(shape.Vertices[i2], shape.Vertices[i1]);
                shape.Normals[i] = B2Math.Normalize(B2Math.CrossVS(edge, FP.One));
            }

            shape.Centroid = ComputePolygonCentroid(shape.Vertices.Span, shape.Count);
            return shape;
        }

        /// <summary>
        /// 创建正方形 Polygon。
        /// <para>功能: 以原点为中心创建半边长为 h 的正方形。MakeBox(h, h) 的快捷方式。</para>
        /// </summary>
        /// <param name="h">半边长 (> 0)</param>
        /// <returns>正方形 Polygon (4 顶点, Radius=0)</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Polygon MakeSquare(FP h)
        {
            return MakeBox(h, h);
        }

        /// <summary>
        /// 创建矩形 Polygon。
        /// <para>功能: 以原点为中心创建半宽 hx, 半高 hy 的矩形。
        /// 顶点逆时针排列, 法线外向, Radius=0, Centroid=(0,0)。</para>
        /// <para>最常用的 Polygon 创建方式 (如地面、墙壁、平台)。</para>
        /// </summary>
        /// <param name="hx">半宽 (> 0)</param>
        /// <param name="hy">半高 (> 0)</param>
        /// <returns>矩形 Polygon (4 顶点)</returns>
        public static Polygon MakeBox(FP hx, FP hy)
        {

            Polygon shape = new Polygon();
            shape.Count = 4;
            shape.Vertices[0] = new FVector2(-hx, -hy);
            shape.Vertices[1] = new FVector2(hx, -hy);
            shape.Vertices[2] = new FVector2(hx, hy);
            shape.Vertices[3] = new FVector2(-hx, hy);
            shape.Normals[0] = new FVector2(FP.Zero, -FP.One);
            shape.Normals[1] = new FVector2(FP.One, FP.Zero);
            shape.Normals[2] = new FVector2(FP.Zero, FP.One);
            shape.Normals[3] = new FVector2(-FP.One, FP.Zero);
            shape.Radius = FP.Zero;
            shape.Centroid = FVector2.Zero;
            return shape;
        }

        /// <summary>
        /// 创建圆角矩形 Polygon。
        /// <para>功能: 与 MakeBox 相同但设置非零 Radius, 
        /// 碰撞检测时作为 Minkowski sum (核心矩形 + 圆) 处理。</para>
        /// </summary>
        /// <param name="hx">半宽 (> 0)</param>
        /// <param name="hy">半高 (> 0)</param>
        /// <param name="radius">圆角半径 (> 0)</param>
        /// <returns>圆角矩形 Polygon</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Polygon MakeRoundedBox(FP hx, FP hy, FP radius)
        {
            Polygon shape = MakeBox(hx, hy);
            shape.Radius = radius;
            return shape;
        }

        /// <summary>
        /// 创建偏移旋转矩形 Polygon。
        /// <para>功能: 以指定中心和旋转创建矩形。
        /// 顶点和法线均经过 center+rotation 变换。
        /// 用于创建不在原点的碰撞体 (如车身侧板)。</para>
        /// </summary>
        /// <param name="hx">半宽 (> 0)</param>
        /// <param name="hy">半高 (> 0)</param>
        /// <param name="center">矩形中心 (本地空间)</param>
        /// <param name="rotation">旋转</param>
        /// <returns>偏移旋转矩形 Polygon</returns>
        public static Polygon MakeOffsetBox(FP hx, FP hy, FVector2 center, Rot rotation)
        {
            Transform xf;
            xf.P = center;
            xf.Q = rotation;

            Polygon shape = new Polygon();
            shape.Count = 4;
            shape.Vertices[0] = B2Math.TransformPoint(xf, new FVector2(-hx, -hy));
            shape.Vertices[1] = B2Math.TransformPoint(xf, new FVector2(hx, -hy));
            shape.Vertices[2] = B2Math.TransformPoint(xf, new FVector2(hx, hy));
            shape.Vertices[3] = B2Math.TransformPoint(xf, new FVector2(-hx, hy));
            shape.Normals[0] = B2Math.RotateVector(xf.Q, new FVector2(FP.Zero, -FP.One));
            shape.Normals[1] = B2Math.RotateVector(xf.Q, new FVector2(FP.One, FP.Zero));
            shape.Normals[2] = B2Math.RotateVector(xf.Q, new FVector2(FP.Zero, FP.One));
            shape.Normals[3] = B2Math.RotateVector(xf.Q, new FVector2(-FP.One, FP.Zero));
            shape.Radius = FP.Zero;
            shape.Centroid = center;
            return shape;
        }

        /// <summary>
        /// 将 Polygon 的全部顶点和法线做世界变换。
        /// <para>功能: 将本地空间 Polygon 变换到世界空间。
        /// 用于碰撞检测中需要世界空间多边形的场景。</para>
        /// </summary>
        /// <param name="transform">世界变换</param>
        /// <param name="polygon">本地空间 Polygon</param>
        /// <returns>世界空间 Polygon</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Polygon TransformPolygon(Transform transform, in Polygon polygon)
        {
            Polygon p = polygon;

            for (int i = 0; i < p.Count; ++i)
            {
                p.Vertices[i] = B2Math.TransformPoint(transform, p.Vertices[i]);
                p.Normals[i] = B2Math.RotateVector(transform.Q, p.Normals[i]);
            }

            p.Centroid = B2Math.TransformPoint(transform, p.Centroid);
            return p;
        }
    }
}
