// ═══════════════════════════════════════════════════════════════════════════════
// ShapeTypes.cs
// 计划归属: impl-m02 — M02 多边形碰撞 SAT+GJK (形状几何类型定义)
// 计划文件: .cursor/plans/ecs_physics_full_v1_3c2cbe30.plan.md
// 对应文档: Docs/Modules/M02/ShapeTypes.md
// 功能概述: 定义 5 种碰撞形状的几何数据结构 (Circle/Capsule/Segment/Polygon/ChainSegment)、
//          联合体 UnionShape (~296B)、辅助结构 (MassData/Sweep/Hull/ShapeCastInput/ShapeExtent)。
//          ECS 存储使用 per-type 独立 InChunk 组件 (ShapeGeoComponents.cs, 32B 倍数对齐)。
//          碰撞计算使用 UnionShape (数据来源为 CellNarrowBuffer, 非直接从 ECS)。
//          行为参考: FixedBox2DV3/Collision/Shapes/Shapes.cs (仅作行为对照, 按 M02 计划重新实现)。
// ═══════════════════════════════════════════════════════════════════════════════

using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
namespace CustomECS.Physics
{
    // ╔═══════════════════════════════════════════════════════════════════════╗
    // ║ Circle — 圆形碰撞基元 (24B)                                        ║
    // ║ 计划: impl-m02 — M02 五种形状类型之一                               ║
    // ║ 文档: Docs/Modules/M02/ShapeTypes.md                               ║
    // ║ 功能: 最简单的碰撞基元, 中心+半径定义                                ║
    // ║ 使用: ManifoldFunc 碰撞计算 (CC/CpC/PC/SC/ChC)                     ║
    // ║ ECS 对应: CircleGeo_N (32B, 含预计算 RadiusSq)                     ║
    // ╚═══════════════════════════════════════════════════════════════════════╝

    /// <summary>
    /// 圆形碰撞基元。24B = Center(16B) + Radius(8B)。
    /// <para>碰撞计算中最轻量的形状 (~50 cycles/pair)。</para>
    /// <para>ECS 存储: 对应 CircleGeo_N (32B, 额外含预计算 RadiusSq 加速距离判定)。</para>
    /// <para>功能: 圆-圆 (CC)、胶囊-圆 (CpC)、多边形-圆 (PC)、线段-圆 (SC)、链段-圆 (ChC) 碰撞对的参数。</para>
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct Circle
    {
        /// <summary>圆心位置 (本地空间, Q31.32)</summary>
        public FVector2 Center;

        /// <summary>半径 (Q31.32, > 0)</summary>
        public FP Radius;

        /// <summary>
        /// 构造圆形。
        /// <para>功能: 指定圆心和半径创建圆形碰撞基元。</para>
        /// </summary>
        /// <param name="center">圆心 (本地空间)</param>
        /// <param name="radius">半径 (> 0)</param>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public Circle(FVector2 center, FP radius)
        {
            Center = center;
            Radius = radius;
        }
    }

    // ╔═══════════════════════════════════════════════════════════════════════╗
    // ║ Capsule — 胶囊体碰撞基元 (40B)                                     ║
    // ║ 计划: impl-m02 — M02 五种形状类型之一                               ║
    // ║ 文档: Docs/Modules/M02/ShapeTypes.md                               ║
    // ║ 功能: 两端点+半径定义的扫掠圆 (Minkowski sum of segment + circle)    ║
    // ║ 使用: ManifoldFunc 碰撞计算 (CpC/CpCp/SCp/PCp/ChCp)               ║
    // ║ ECS 对应: CapsuleGeo_N (64B, 含预计算 Direction + HalfLength)      ║
    // ╚═══════════════════════════════════════════════════════════════════════╝

    /// <summary>
    /// 胶囊体碰撞基元。40B = Center1(16B) + Center2(16B) + Radius(8B)。
    /// <para>可视为线段被半径为 Radius 的圆扫掠形成的区域。</para>
    /// <para>ECS 存储: 对应 CapsuleGeo_N (64B, 额外含预计算 Direction/HalfLength)。</para>
    /// <para>功能: 胶囊碰撞对 (CpC/CpCp/SCp/PCp/ChCp) 的参数。CollideCapsules 内部将其转为 Polygon。</para>
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct Capsule
    {
        /// <summary>端点 1 (本地空间, Q31.32)</summary>
        public FVector2 Center1;

        /// <summary>端点 2 (本地空间, Q31.32)</summary>
        public FVector2 Center2;

        /// <summary>半径 (Q31.32, > 0)</summary>
        public FP Radius;

        /// <summary>
        /// 构造胶囊体。
        /// <para>功能: 指定两端点和半径创建胶囊体碰撞基元。</para>
        /// </summary>
        /// <param name="center1">端点 1 (本地空间)</param>
        /// <param name="center2">端点 2 (本地空间)</param>
        /// <param name="radius">半径 (> 0)</param>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public Capsule(FVector2 center1, FVector2 center2, FP radius)
        {
            Center1 = center1;
            Center2 = center2;
            Radius = radius;
        }
    }

    // ╔═══════════════════════════════════════════════════════════════════════╗
    // ║ Segment — 线段碰撞基元 (32B)                                        ║
    // ║ 计划: impl-m02 — M02 五种形状类型之一                               ║
    // ║ 文档: Docs/Modules/M02/ShapeTypes.md                               ║
    // ║ 功能: 两端点定义, 零厚度碰撞基元                                     ║
    // ║ 使用: ManifoldFunc 碰撞计算 (SC/SCp/SP) + ChainSegment 的核心段     ║
    // ║ ECS 对应: SegmentGeo_N (32B)                                        ║
    // ╚═══════════════════════════════════════════════════════════════════════╝

    /// <summary>
    /// 线段碰撞基元。32B = Point1(16B) + Point2(16B)。
    /// <para>零厚度: 只用于单面碰撞检测 (如地形边缘)。</para>
    /// <para>ECS 存储: 对应 SegmentGeo_N (32B, 已天然对齐)。</para>
    /// <para>功能: 线段碰撞对 (SC/SCp/SP) 的参数。也是 ChainSegment 的核心组成部分。</para>
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct Segment
    {
        /// <summary>端点 1 (本地空间, Q31.32)</summary>
        public FVector2 Point1;

        /// <summary>端点 2 (本地空间, Q31.32)</summary>
        public FVector2 Point2;

        /// <summary>
        /// 构造线段。
        /// <para>功能: 指定两端点创建线段碰撞基元。</para>
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public Segment(FVector2 point1, FVector2 point2)
        {
            Point1 = point1;
            Point2 = point2;
        }
    }

    // ╔═══════════════════════════════════════════════════════════════════════╗
    // ║ Polygon — 凸多边形碰撞基元 (~296B)                                  ║
    // ║ 计划: impl-m02 — M02 五种形状类型之一                               ║
    // ║ 文档: Docs/Modules/M02/ShapeTypes.md                               ║
    // ║ 功能: 最多 8 顶点的凸多边形, 决定 UnionShape 大小                    ║
    // ║ 使用: ManifoldFunc 碰撞计算 (PC/PCp/PP/SP/ChP) + SAT 分离轴        ║
    // ║ ECS 对应: PolygonGeo_N (288B, 含预计算法线, 零 Phase B 计算)         ║
    // ╚═══════════════════════════════════════════════════════════════════════╝

    /// <summary>
    /// 凸多边形碰撞基元。最大的形状结构, 决定 UnionShape 的存储大小。
    /// <para>~296B = Vertices(128B) + Normals(128B) + Centroid(16B) + Radius(8B) + Count(4B) + pad</para>
    /// <para>最多 8 个顶点 (Box2D v3 限制)。顶点按逆时针排列, 法线外向。</para>
    /// <para>Radius > 0 时为圆角多边形 (Minkowski sum: 多边形核心 + 圆)。</para>
    /// <para>ECS 存储: 对应 PolygonGeo_N (288B, 含预计算法线, Phase B Gather 零计算)。</para>
    /// <para>功能: 多边形碰撞对 (PC/PCp/PP/SP/ChP) 的参数。SAT 分离轴数 = Count。</para>
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct Polygon
    {
        /// <summary>顶点数组 (逆时针序, 本地空间, 最多 8 个)</summary>
        public FixedArray8<FVector2> Vertices;

        /// <summary>边法线数组 (外向, 与 Vertices 对应, 最多 8 个)</summary>
        public FixedArray8<FVector2> Normals;

        /// <summary>几何质心 (本地空间)</summary>
        public FVector2 Centroid;

        /// <summary>圆角半径 (Q31.32, >= 0, > 0 为圆角多边形)</summary>
        public FP Radius;

        /// <summary>实际顶点数 [3, 8]</summary>
        public int Count;
    }

    // ╔═══════════════════════════════════════════════════════════════════════╗
    // ║ ChainSegment — 链段碰撞基元 (~52B)                                  ║
    // ║ 计划: impl-m02 — M02 五种形状类型之一                               ║
    // ║ 文档: Docs/Modules/M02/ShapeTypes.md                               ║
    // ║ 功能: 一个 Segment + 两个 Ghost 顶点, 用于链条连续碰撞              ║
    // ║ 使用: ManifoldFunc 碰撞计算 (ChC/ChCp/ChP) + GJK warm-start       ║
    // ║ ECS 对应: ChainSegGeo_N (96B, 含预计算 Direction + Length)          ║
    // ╚═══════════════════════════════════════════════════════════════════════╝

    /// <summary>
    /// 链段碰撞基元。一个 Segment + 两个 Ghost 顶点 (来自链中相邻段)。
    /// <para>~52B = Ghost1(16B) + Segment(32B) + Ghost2(16B) + ChainId(4B)</para>
    /// <para>Ghost 顶点用于消除链条内部碰撞 (法线平滑 + Gauss-map 分类)。</para>
    /// <para>ECS 存储: 对应 ChainSegGeo_N (96B, 含预计算 Direction/Length)。</para>
    /// <para>功能: 链段碰撞对 (ChC/ChCp/ChP) 的参数。ChCp/ChP 使用 GJK warm-start (需 ref DistanceCache)。</para>
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct ChainSegment
    {
        /// <summary>前一段的远端点 (Ghost, 用于法线平滑)</summary>
        public FVector2 Ghost1;

        /// <summary>核心线段</summary>
        public Segment Segment;

        /// <summary>后一段的远端点 (Ghost, 用于法线平滑)</summary>
        public FVector2 Ghost2;

        /// <summary>所属 Chain 的 ID</summary>
        public int ChainId;
    }

    // ╔═══════════════════════════════════════════════════════════════════════╗
    // ║ UnionShape — 形状几何联合体 (~296B)                                  ║
    // ║ 计划: impl-m02 — M02 碰撞计算统一数据容器                           ║
    // ║ 文档: Docs/Modules/M02/ShapeTypes.md                               ║
    // ║ 功能: 所有形状类型共享同一内存区域, 碰撞函数通过类型标签选择解读方式   ║
    // ║ 数据来源: CellNarrowBuffer (Phase B Gather 收集) / CCD / WorldQuery ║
    // ╚═══════════════════════════════════════════════════════════════════════╝

    /// <summary>
    /// 形状几何数据联合体。所有形状类型共享同一内存区域。
    /// <para>大小由最大成员 Polygon (~296B) 决定。实际类型由 ShapeBP.ShapeType 确定。</para>
    /// <para>碰撞计算使用此联合体 (数据来源: CellNarrowBuffer / CCD 直接构建 / WorldQuery)。</para>
    /// <para>ECS 层使用 per-type 独立组件 (CircleGeo_N 等), 不直接使用 UnionShape。</para>
    /// <para>功能: ManifoldFunc 碰撞函数的统一输入类型。CollideDispatch.Table 使用此类型。</para>
    /// </summary>
    [StructLayout(LayoutKind.Explicit)]
    public struct UnionShape
    {
        /// <summary>作为 Circle 解读</summary>
        [FieldOffset(0)] public Circle Circle;

        /// <summary>作为 Capsule 解读</summary>
        [FieldOffset(0)] public Capsule Capsule;

        /// <summary>作为 Segment 解读</summary>
        [FieldOffset(0)] public Segment Segment;

        /// <summary>作为 Polygon 解读</summary>
        [FieldOffset(0)] public Polygon Polygon;

        /// <summary>作为 ChainSegment 解读</summary>
        [FieldOffset(0)] public ChainSegment ChainSegment;
    }

    // ╔═══════════════════════════════════════════════════════════════════════╗
    // ║ MassData — 质量数据 (32B)                                           ║
    // ║ 计划: impl-m02 — M02 形状质量计算输出                               ║
    // ║ 文档: Docs/Modules/M02/GeometryFunc.md                             ║
    // ║ 功能: 形状的质量、质心和转动惯量, CreateShape 时由 MassComputation 计算 ║
    // ╚═══════════════════════════════════════════════════════════════════════╝

    /// <summary>
    /// 形状质量数据。MassComputation.ComputeXxxMass 的输出。
    /// <para>32B = Mass(8B) + Center(16B) + RotationalInertia(8B)</para>
    /// <para>功能: 创建 Shape 时计算, 用于设置 Body 的 PhysMassProps (InvMass/InvInertia)。</para>
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct MassData
    {
        /// <summary>质量 (kg, Q31.32)</summary>
        public FP Mass;

        /// <summary>质心位置 (本地空间)</summary>
        public FVector2 Center;

        /// <summary>绕质心的转动惯量 (kg·m², Q31.32)</summary>
        public FP RotationalInertia;
    }

    // ╔═══════════════════════════════════════════════════════════════════════╗
    // ║ Sweep — CCD 扫掠数据 (80B)                                          ║
    // ║ 计划: impl-m02 — M02 基础类型, M07 CCD/TOI 使用                     ║
    // ║ 文档: Docs/Modules/M07/TOIAlgorithm.md                             ║
    // ║ 功能: 记录 Body 在一个时间步内的位姿变化, TOI 插值使用               ║
    // ╚═══════════════════════════════════════════════════════════════════════╝

    /// <summary>
    /// CCD 扫掠数据。记录 Body 在一个时间步内从 (C1, Q1) 到 (C2, Q2) 的位姿变化。
    /// <para>80B = LocalCenter(16B) + C1(16B) + C2(16B) + Q1(16B) + Q2(16B)</para>
    /// <para>功能: TimeOfImpact (M07) 使用此数据在 [0, TMax] 区间插值 Body 位姿。</para>
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct Sweep
    {
        /// <summary>Body 本地质心 (用于 Sweep 插值中心计算)</summary>
        public FVector2 LocalCenter;

        /// <summary>时间步开始时的世界质心</summary>
        public FVector2 C1;

        /// <summary>时间步结束时的世界质心</summary>
        public FVector2 C2;

        /// <summary>时间步开始时的旋转</summary>
        public Rot Q1;

        /// <summary>时间步结束时的旋转</summary>
        public Rot Q2;
    }

    // ╔═══════════════════════════════════════════════════════════════════════╗
    // ║ Hull — 凸包中间结构                                                  ║
    // ║ 计划: impl-m02 — M02 凸包计算中间产物                               ║
    // ║ 文档: Docs/Modules/M02/GeometryFunc.md                             ║
    // ║ 功能: ComputeHull 输出, MakePolygon 输入。仅用于创建时一次性计算。    ║
    // ╚═══════════════════════════════════════════════════════════════════════╝

    /// <summary>
    /// 凸包。ComputeHull 的输出, MakePolygon 的输入。
    /// <para>功能: 从点集计算凸包后, 传入 MakePolygon 生成 Polygon (计算法线和质心)。</para>
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct Hull
    {
        /// <summary>凸包顶点 (逆时针序, 最多 8 个)</summary>
        public FixedArray8<FVector2> Points;

        /// <summary>实际顶点数</summary>
        public int Count;
    }

    // ╔═══════════════════════════════════════════════════════════════════════╗
    // ║ ShapeCastInput — 形状投射输入                                        ║
    // ║ 计划: impl-m02 — M02 WorldQuery 形状投射                            ║
    // ║ 文档: Docs/Modules/M02/GeometryFunc.md                             ║
    // ║ 功能: 形状投射 (sweep test) 的输入参数                               ║
    // ╚═══════════════════════════════════════════════════════════════════════╝

    /// <summary>
    /// 通用形状投射输入。用于 ShapeCast 系列函数。
    /// <para>功能: 定义投射形状 (顶点集+半径) + 移动方向 + 最大投射分数。</para>
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct ShapeCastInput
    {
        /// <summary>投射形状的顶点集 (最多 8 个)</summary>
        public FixedArray8<FVector2> Points;

        /// <summary>实际顶点数</summary>
        public int Count;

        /// <summary>投射形状的半径</summary>
        public FP Radius;

        /// <summary>投射方向和距离</summary>
        public FVector2 Translation;

        /// <summary>最大投射分数 [0, huge)</summary>
        public FP MaxFraction;
    }

    // ╔═══════════════════════════════════════════════════════════════════════╗
    // ║ ShapeExtent — 形状范围 (CCD 用)                                     ║
    // ║ 计划: impl-m02 — M02 基础类型, M07 CCD 使用                         ║
    // ║ 文档: Docs/Modules/M07/TOIAlgorithm.md                             ║
    // ║ 功能: 记录形状的最小/最大包围范围, CCD 步长计算使用                    ║
    // ╚═══════════════════════════════════════════════════════════════════════╝

    /// <summary>
    /// 形状范围。记录形状的最小/最大包围距离。
    /// <para>功能: CCD (#10) 使用 MinExtent 和 MaxExtent 计算安全步长。</para>
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct ShapeExtent
    {
        /// <summary>最小包围距离 (质心到最近表面)</summary>
        public FP MinExtent;

        /// <summary>最大包围距离 (质心到最远表面)</summary>
        public FP MaxExtent;
    }

    // ╔═══════════════════════════════════════════════════════════════════════╗
    // ║ PhysicsConstants — 物理常量                                          ║
    // ║ 计划: impl-m02 — M02 碰撞/几何计算常量                              ║
    // ║ 文档: Docs/Modules/M02/ShapeTypes.md                               ║
    // ║ 功能: 集中管理碰撞检测和几何计算中使用的全局常量                       ║
    // ╚═══════════════════════════════════════════════════════════════════════╝

    /// <summary>
    /// 物理引擎常量。集中管理碰撞检测和几何计算使用的常量。
    /// <para>对标 Box2D v3 Core 常量。</para>
    /// </summary>
    public static class PhysicsConstants
    {
        /// <summary>凸多边形最大顶点数 (Box2D v3 限制, SAT 性能保证)</summary>
        public const int MaxPolygonVertices = 8;

        /// <summary>线性容差 (用于凸包去重、几何近似判定, ~0.005)</summary>
        public static readonly FP LinearSlop = FP.EN3 * 5;

        /// <summary>角度容差 (弧度, ~2°)</summary>
        public static readonly FP AngularSlop = FP.EN2 * 3 + FP.EN3 * 5;

        /// <summary>极大值 (用于 MaxFraction 上限等)</summary>
        public static readonly FP Huge = FP.FromRaw(429496729600L); // 100000

        /// <summary>推测距离 (speculative contacts 窗口, = 4 * LinearSlop, ~0.02)</summary>
        public static readonly FP SpeculativeDistance = LinearSlop * 4;

        /// <summary>最大单步旋转角度 (弧度, = π/4, ~45°, CCD 步长上限)</summary>
        public static readonly FP MaxRotation = FP.Pi / (FP)4;

        /// <summary>AABB 边距 (BroadPhase 膨胀, = 0.1)</summary>
        public static readonly FP AabbMargin = FP.EN1;

        /// <summary>
        /// 验证定点数值是否有效 (非 NaN/Inf 等效, 在定点数中检查溢出)。
        /// <para>功能: 断言辅助, 检查 FP 值是否在合理范围内。</para>
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool IsValid(FP value)
        {
            return value.RawValue != long.MaxValue && value.RawValue != long.MinValue;
        }
    }
}
