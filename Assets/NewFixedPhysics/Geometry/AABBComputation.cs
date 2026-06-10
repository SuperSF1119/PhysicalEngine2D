// ═══════════════════════════════════════════════════════════════════════════════
// AABBComputation.cs
// 计划归属: impl-m02 — M02 多边形碰撞 SAT+GJK (AABB 计算, BroadPhase 热路径)
// 计划文件: .cursor/plans/ecs_physics_full_v1_3c2cbe30.plan.md
// 对应文档: Docs/Modules/M02/GeometryFunc.md (AABB 计算段)
// 功能概述: 4 种碰撞形状 (Circle/Capsule/Polygon/Segment) 的世界空间 AABB 计算。
//          BroadPhase Pre-A 核心热路径 (每帧每 Shape 调用一次, ~20-50 cycles)。
//          独立文件以便 Burst 编译单元优化。全函数 [BurstCompile] + [AggressiveInlining]。
//          行为参考: FixedBox2DV3/Collision/Geometry/Geometry.cs (仅作行为对照, 按 M02 计划重新实现)。
// ═══════════════════════════════════════════════════════════════════════════════

using System.Runtime.CompilerServices;
namespace CustomECS.Physics
{
    // ╔═══════════════════════════════════════════════════════════════════════╗
    // ║ AABBComputation — 形状 AABB 计算 (BroadPhase 热路径)                 ║
    // ║ 计划: impl-m02 — M02 几何计算 (AABB)                                ║
    // ║ 文档: Docs/Modules/M02/GeometryFunc.md                              ║
    // ║ 功能: 为 4 种碰撞形状计算世界空间 AABB                               ║
    // ║ 调用者: BroadPhase Pre-A (FatAABBComputeJob), WorldQuery             ║
    // ║ 性能: ~20-50 cycles/shape (取决于形状类型)                           ║
    // ╚═══════════════════════════════════════════════════════════════════════╝

    /// <summary>
    /// 碰撞形状的 AABB (轴对齐包围盒) 计算。
    /// <para>BroadPhase Pre-A 核心热路径函数集。每帧每 Shape 调用一次。</para>
    /// <para>全部函数 [AggressiveInlining], 在 Burst Job 中内联零调用开销。</para>
    /// </summary>
    public static class AABBComputation
    {
        /// <summary>
        /// 计算圆形的世界空间 AABB。
        /// <para>功能: 将圆心变换到世界空间后, 按半径扩展为 AABB。最快的 AABB 计算 (~20 cycles)。</para>
        /// <para>管线阶段: BroadPhase Pre-A (FatAABBComputeJob), WorldQuery (OverlapAABB)。</para>
        /// </summary>
        /// <param name="shape">圆形几何 (本地空间)</param>
        /// <param name="xf">Body 世界变换 (PhysTransform)</param>
        /// <returns>世界空间 AABB</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static AABB ComputeCircleAABB(in Circle shape, in Transform xf)
        {
            FVector2 p = B2Math.TransformPoint(xf, shape.Center);
            FP r = shape.Radius;
            return new AABB(
                new FVector2(p.X - r, p.Y - r),
                new FVector2(p.X + r, p.Y + r));
        }

        /// <summary>
        /// 计算胶囊体的世界空间 AABB。
        /// <para>功能: 将两端点变换到世界空间后, 取 min/max 并按半径扩展。~30 cycles。</para>
        /// <para>管线阶段: BroadPhase Pre-A, WorldQuery。</para>
        /// </summary>
        /// <param name="shape">胶囊体几何 (本地空间)</param>
        /// <param name="xf">Body 世界变换</param>
        /// <returns>世界空间 AABB</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static AABB ComputeCapsuleAABB(in Capsule shape, in Transform xf)
        {
            FVector2 v1 = B2Math.TransformPoint(xf, shape.Center1);
            FVector2 v2 = B2Math.TransformPoint(xf, shape.Center2);

            FVector2 r = new FVector2(shape.Radius, shape.Radius);
            FVector2 lower = B2Math.Sub(B2Math.Min(v1, v2), r);
            FVector2 upper = B2Math.Add(B2Math.Max(v1, v2), r);

            return new AABB(lower, upper);
        }

        /// <summary>
        /// 计算凸多边形的世界空间 AABB。
        /// <para>功能: 遍历全部顶点, 变换到世界空间后取 min/max, 再按 Radius 扩展。
        /// 顶点数越多越慢 (3→~30 cycles, 8→~50 cycles)。</para>
        /// <para>管线阶段: BroadPhase Pre-A, WorldQuery。</para>
        /// </summary>
        /// <param name="shape">多边形几何 (本地空间, 含法线)</param>
        /// <param name="xf">Body 世界变换</param>
        /// <returns>世界空间 AABB</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static AABB ComputePolygonAABB(in Polygon shape, in Transform xf)
        {

            FVector2 lower = B2Math.TransformPoint(xf, shape.Vertices[0]);
            FVector2 upper = lower;

            for (int i = 1; i < shape.Count; ++i)
            {
                FVector2 v = B2Math.TransformPoint(xf, shape.Vertices[i]);
                lower = B2Math.Min(lower, v);
                upper = B2Math.Max(upper, v);
            }

            FVector2 r = new FVector2(shape.Radius, shape.Radius);
            lower = B2Math.Sub(lower, r);
            upper = B2Math.Add(upper, r);

            return new AABB(lower, upper);
        }

        /// <summary>
        /// 计算线段的世界空间 AABB。
        /// <para>功能: 将两端点变换到世界空间后取 min/max (无半径, 零厚度)。~25 cycles。</para>
        /// <para>管线阶段: BroadPhase Pre-A, WorldQuery。</para>
        /// </summary>
        /// <param name="shape">线段几何 (本地空间)</param>
        /// <param name="xf">Body 世界变换</param>
        /// <returns>世界空间 AABB</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static AABB ComputeSegmentAABB(in Segment shape, in Transform xf)
        {
            FVector2 v1 = B2Math.TransformPoint(xf, shape.Point1);
            FVector2 v2 = B2Math.TransformPoint(xf, shape.Point2);

            FVector2 lower = B2Math.Min(v1, v2);
            FVector2 upper = B2Math.Max(v1, v2);

            return new AABB(lower, upper);
        }

        /// <summary>
        /// 根据 ShapeType 分发计算世界空间 AABB。
        /// <para>功能: 从 UnionShape 中按类型选择对应的 AABB 计算函数。
        /// BroadPhase Pre-A FatAABBComputeJob 中按 ShapeType switch 分发。</para>
        /// <para>管线阶段: BroadPhase Pre-A (switch 分发, 每帧每 Shape 一次)。</para>
        /// </summary>
        /// <param name="shapeType">形状类型 (从 ShapeBP.ShapeType 读取)</param>
        /// <param name="shape">形状联合体</param>
        /// <param name="xf">Body 世界变换</param>
        /// <returns>世界空间 AABB</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static AABB ComputeAABB(ShapeType shapeType, in UnionShape shape, in Transform xf)
        {
            switch (shapeType)
            {
                case ShapeType.Circle:
                    return ComputeCircleAABB(shape.Circle, xf);
                case ShapeType.Capsule:
                    return ComputeCapsuleAABB(shape.Capsule, xf);
                case ShapeType.Polygon:
                    return ComputePolygonAABB(shape.Polygon, xf);
                case ShapeType.Segment:
                    return ComputeSegmentAABB(shape.Segment, xf);
                case ShapeType.ChainSegment:
                    // ChainSegment.Segment 位于 offset 16 (Ghost1 之后),
                    // 直接读 shape.Segment 会把 Ghost1 误当 Point1。
                    return ComputeSegmentAABB(shape.ChainSegment.Segment, xf);
                default:
                    return default;
            }
        }
    }
}
