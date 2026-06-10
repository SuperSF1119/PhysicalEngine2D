// ═══════════════════════════════════════════════════════════════════════════════
// MassComputation.cs
// 计划归属: impl-m02 — M02 多边形碰撞 SAT+GJK (形状质量/惯性计算)
// 计划文件: .cursor/plans/ecs_physics_full_v1_3c2cbe30.plan.md
// 对应文档: Docs/Modules/M02/GeometryFunc.md (质量数据计算段)
// 功能概述: 3 种碰撞形状 (Circle/Capsule/Polygon) 的质量、质心和转动惯量计算。
//          仅在 Shape 创建时 / Shape 增删时调用 (一次性), 非热路径。
//          Polygon 使用 Green's theorem 面积积分精确计算。
//          行为参考: FixedBox2DV3/Collision/Geometry/Geometry.cs (仅作行为对照, 按 M02 计划重新实现)。
// ═══════════════════════════════════════════════════════════════════════════════

using System;
using System.Runtime.CompilerServices;
namespace CustomECS.Physics
{
    // ╔═══════════════════════════════════════════════════════════════════════╗
    // ║ MassComputation — 形状质量数据计算                                   ║
    // ║ 计划: impl-m02 — M02 几何计算 (质量/惯性)                            ║
    // ║ 文档: Docs/Modules/M02/GeometryFunc.md                              ║
    // ║ 功能: 为 3 种碰撞形状计算 MassData (mass/center/inertia)             ║
    // ║ 调用者: PhysicsWorld.CreateShape → 设置 Body PhysMassProps           ║
    // ║ 性能: ~100-300 cycles/shape (创建时一次性, 非热路径)                  ║
    // ╚═══════════════════════════════════════════════════════════════════════╝

    /// <summary>
    /// 形状质量数据计算。为 Circle、Capsule、Polygon 计算质量、质心和转动惯量。
    /// <para>仅在 Shape 创建时调用 (一次性), 结果写入 Body 的 PhysMassProps。</para>
    /// <para>行为参考: FixedBox2DV3/Collision/Geometry/Geometry.cs (仅作行为对照, 按 M02 计划重新实现)。</para>
    /// </summary>
    public static class MassComputation
    {
        /// <summary>
        /// 计算圆形质量数据。
        /// <para>功能: 质量 = density * π * r², 惯量 = mass * (0.5 * r² + |center|²)。
        /// 惯量含平行轴定理项 (center 非原点时)。~100 cycles。</para>
        /// <para>调用时机: CreateCircleShape 时一次性调用。</para>
        /// </summary>
        /// <param name="shape">圆形几何</param>
        /// <param name="density">密度 (kg/m², > 0)</param>
        /// <returns>质量数据 (mass, center, rotational inertia)</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static MassData ComputeCircleMass(in Circle shape, FP density)
        {
            FP rr = shape.Radius * shape.Radius;

            MassData massData;
            massData.Mass = density * B2Math.Pi * rr;
            massData.Center = shape.Center;

            // I = m * (r²/2 + d²), d = |center| (平行轴定理)
            massData.RotationalInertia = massData.Mass *
                (FP.Half * rr + B2Math.Dot(shape.Center, shape.Center));

            return massData;
        }

        /// <summary>
        /// 计算胶囊体质量数据。
        /// <para>功能: 胶囊体 = 圆 (两半圆) + 矩形。分别计算质量和惯量后叠加。
        /// lc = 4r/(3π) 为半圆质心偏移, 用于精确惯量计算。~200 cycles。</para>
        /// <para>调用时机: CreateCapsuleShape 时一次性调用。</para>
        /// </summary>
        /// <param name="shape">胶囊体几何</param>
        /// <param name="density">密度 (kg/m², > 0)</param>
        /// <returns>质量数据</returns>
        public static MassData ComputeCapsuleMass(in Capsule shape, FP density)
        {
            FP radius = shape.Radius;
            FP rr = radius * radius;
            FVector2 p1 = shape.Center1;
            FVector2 p2 = shape.Center2;
            var (_, length) = B2Math.GetLengthAndNormalize(B2Math.Sub(p2, p1));
            FP ll = length * length;

            FP circleMass = density * (B2Math.Pi * radius * radius);
            FP boxMass = density * ((FP)2 * radius * length);

            MassData massData;
            massData.Mass = circleMass + boxMass;
            massData.Center.X = FP.Half * (p1.X + p2.X);
            massData.Center.Y = FP.Half * (p1.Y + p2.Y);

            // 半圆质心偏移: lc = 4r / (3π)
            FP lc = (FP)4 * radius / ((FP)3 * B2Math.Pi);
            FP h = FP.Half * length;

            // 半圆惯量 (含偏移): I_circle = m_circle * (r²/2 + h² + 2*h*lc)
            FP circleInertia = circleMass * (FP.Half * rr + h * h + (FP)2 * h * lc);
            // 矩形惯量: I_box = m_box * (4r² + l²) / 12
            FP boxInertia = boxMass * ((FP)4 * rr + ll) / (FP)12;
            massData.RotationalInertia = circleInertia + boxInertia;

            // 平行轴定理
            massData.RotationalInertia += massData.Mass *
                B2Math.Dot(massData.Center, massData.Center);

            return massData;
        }

        /// <summary>
        /// 计算凸多边形质量数据。Green's theorem 面积积分。
        /// <para>功能: 将多边形分解为三角形扇形, 精确积分质量、质心和转动惯量。
        /// 若 Radius > 0, 顶点先按 sqrt(2)*r 向外膨胀 (近似圆角)。
        /// 退化处理: Count=1 → Circle, Count=2 → Capsule。~300 cycles @8 顶点。</para>
        /// <para>调用时机: CreatePolygonShape 时一次性调用。</para>
        /// </summary>
        /// <param name="shape">多边形几何 (含顶点、法线和半径)</param>
        /// <param name="density">密度 (kg/m², > 0)</param>
        /// <returns>质量数据</returns>
        public static MassData ComputePolygonMass(in Polygon shape, FP density)
        {

            // 退化: 1 顶点 → 圆
            if (shape.Count == 1)
            {
                Circle circle;
                circle.Center = shape.Vertices[0];
                circle.Radius = shape.Radius;
                return ComputeCircleMass(circle, density);
            }

            // 退化: 2 顶点 → 胶囊
            if (shape.Count == 2)
            {
                Capsule capsule = new Capsule
                {
                    Center1 = shape.Vertices[0],
                    Center2 = shape.Vertices[1],
                    Radius = shape.Radius
                };
                return ComputeCapsuleMass(capsule, density);
            }

            Span<FVector2> vertices = stackalloc FVector2[PhysicsConstants.MaxPolygonVertices];
            int count = shape.Count;
            FP radius = shape.Radius;

            // 圆角多边形: 顶点向外膨胀 sqrt(2)*radius
            if (radius > FP.Zero)
            {
                FP sqrt2 = FP.Sqrt2;
                for (int i = 0; i < count; ++i)
                {
                    int j = i == 0 ? count - 1 : i - 1;
                    FVector2 n1 = shape.Normals[j];
                    FVector2 n2 = shape.Normals[i];

                    FVector2 mid = B2Math.Normalize(B2Math.Add(n1, n2));
                    vertices[i] = B2Math.MulAdd(shape.Vertices[i], sqrt2 * radius, mid);
                }
            }
            else
            {
                for (int i = 0; i < count; ++i)
                    vertices[i] = shape.Vertices[i];
            }

            FVector2 center = new FVector2(FP.Zero, FP.Zero);
            FP area = FP.Zero;
            FP rotationalInertia = FP.Zero;

            // 三角形扇形分解, 第一个顶点作为原点
            FVector2 r = vertices[0];
            FP inv3 = FP.One / (FP)3;

            for (int i = 1; i < count - 1; ++i)
            {
                FVector2 e1 = B2Math.Sub(vertices[i], r);
                FVector2 e2 = B2Math.Sub(vertices[i + 1], r);

                FP D = B2Math.Cross(e1, e2);
                FP triangleArea = FP.Half * D;
                area += triangleArea;

                // 质心 = 三角形质心的面积加权平均
                center = B2Math.MulAdd(center, triangleArea * inv3, B2Math.Add(e1, e2));

                // 惯量: 积分 x² + y² 在三角形上
                FP ex1 = e1.X, ey1 = e1.Y;
                FP ex2 = e2.X, ey2 = e2.Y;

                FP intx2 = ex1 * ex1 + ex2 * ex1 + ex2 * ex2;
                FP inty2 = ey1 * ey1 + ey2 * ey1 + ey2 * ey2;

                rotationalInertia += (FP.Quarter * inv3 * D) * (intx2 + inty2);
            }

            MassData massData;
            massData.Mass = density * area;

            FP invArea = FP.One / area;
            center.X *= invArea;
            center.Y *= invArea;
            massData.Center = B2Math.Add(r, center);

            massData.RotationalInertia = density * rotationalInertia;

            // 平行轴定理修正: 从三角形扇形原点到真实质心
            massData.RotationalInertia += massData.Mass *
                (B2Math.Dot(massData.Center, massData.Center) - B2Math.Dot(center, center));

            return massData;
        }

        /// <summary>
        /// 根据 ShapeType 分发计算质量数据。
        /// <para>功能: 从 UnionShape 中按类型选择对应的质量计算函数。
        /// Segment/ChainSegment 无质量 (返回零 MassData)。</para>
        /// <para>调用时机: CreateShape 内部, Shape 增删时更新 Body 质量。</para>
        /// </summary>
        /// <param name="shapeType">形状类型</param>
        /// <param name="shape">形状联合体</param>
        /// <param name="density">密度 (kg/m²)</param>
        /// <returns>质量数据 (Segment/ChainSegment 返回零质量)</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static MassData ComputeMass(ShapeType shapeType, in UnionShape shape, FP density)
        {
            switch (shapeType)
            {
                case ShapeType.Circle:
                    return ComputeCircleMass(shape.Circle, density);
                case ShapeType.Capsule:
                    return ComputeCapsuleMass(shape.Capsule, density);
                case ShapeType.Polygon:
                    return ComputePolygonMass(shape.Polygon, density);
                default:
                    return default;
            }
        }
    }
}
