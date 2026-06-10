// ═══════════════════════════════════════════════════════════════════════════════
// ShapeGeoComponents.cs
// 计划归属: impl-infra — 基础设施 (Shape InChunk 几何组件)
// 计划文件: .cursor/plans/ecs_physics_full_v1_3c2cbe30.plan.md
// 对应文档: Docs/Modules/Infrastructure/ShapeStore.md, BodyArchetype.md
// 功能概述: 每种形状类型的 InChunk 几何组件 (*Geo_N), 存储在 Body Chunk SoA 列中。
//          每个 Slot (0-3) 是独立的 IEcsComponent 类型, 不同 Slot 组合形成不同 Archetype。
//          全部 32B 倍数对齐, 零 cache line split。
// ═══════════════════════════════════════════════════════════════════════════════

using System.Runtime.InteropServices;
using CustomECS;

namespace CustomECS.Physics
{
    // ╔═══════════════════════════════════════════════════════════════════════╗
    // ║ CircleGeo — 圆形几何 (32B)                                          ║
    // ║ 功能: 最紧凑的碰撞基元, Phase B Gather / CCD 读取                     ║
    // ║ 预计算 RadiusSq 加速 Circle-Circle 距离判定 (省去运行时乘法)            ║
    // ╚═══════════════════════════════════════════════════════════════════════╝

    /// <summary>
    /// 圆形几何 Slot 0。存储在 Body Chunk SoA 列中 (InChunk)。
    /// <para>32B = CenterX(8B) + CenterY(8B) + Radius(8B) + RadiusSq(8B)</para>
    /// </summary>
    [StructLayout(LayoutKind.Sequential, Size = 32)]
    public struct CircleGeo_0 : IEcsComponent
    {
        /// <summary>圆心 X (本地空间, Q31.32)</summary>
        public long CenterX;
        /// <summary>圆心 Y (本地空间, Q31.32)</summary>
        public long CenterY;
        /// <summary>半径 (Q31.32)</summary>
        public long Radius;
        /// <summary>半径平方 (Q31.32, 预计算: Radius * Radius)</summary>
        public long RadiusSq;
    }

    /// <summary>
    /// 圆形几何 Slot 1。多 Shape Body (如 Circle2Body) 的第二个圆形。
    /// <para>字段布局与 CircleGeo_0 完全相同, 独立类型用于 Archetype 区分。</para>
    /// </summary>
    [StructLayout(LayoutKind.Sequential, Size = 32)]
    public struct CircleGeo_1 : IEcsComponent
    {
        /// <summary>圆心 X (本地空间, Q31.32)</summary>
        public long CenterX;
        /// <summary>圆心 Y (本地空间, Q31.32)</summary>
        public long CenterY;
        /// <summary>半径 (Q31.32)</summary>
        public long Radius;
        /// <summary>半径平方 (Q31.32, 预计算)</summary>
        public long RadiusSq;
    }

    /// <summary>
    /// 圆形几何 Slot 2。三 Shape Body 的第三个圆形。
    /// </summary>
    [StructLayout(LayoutKind.Sequential, Size = 32)]
    public struct CircleGeo_2 : IEcsComponent
    {
        public long CenterX;
        public long CenterY;
        public long Radius;
        public long RadiusSq;
    }

    /// <summary>
    /// 圆形几何 Slot 3。四 Shape Body 的第四个圆形。
    /// </summary>
    [StructLayout(LayoutKind.Sequential, Size = 32)]
    public struct CircleGeo_3 : IEcsComponent
    {
        public long CenterX;
        public long CenterY;
        public long Radius;
        public long RadiusSq;
    }

    // ╔═══════════════════════════════════════════════════════════════════════╗
    // ║ CapsuleGeo — 胶囊体几何 (64B)                                       ║
    // ║ 功能: 两端点 + 半径 + 预计算方向和半长, Phase B Gather / CCD 读取      ║
    // ╚═══════════════════════════════════════════════════════════════════════╝

    /// <summary>
    /// 胶囊体几何 Slot 0。存储在 Body Chunk SoA 列中 (InChunk)。
    /// <para>64B = Center1(16B) + Center2(16B) + Radius(8B) + Direction(16B) + HalfLength(8B)</para>
    /// </summary>
    [StructLayout(LayoutKind.Sequential, Size = 64)]
    public struct CapsuleGeo_0 : IEcsComponent
    {
        /// <summary>端点 1 X (本地空间, Q31.32)</summary>
        public long Center1X;
        /// <summary>端点 1 Y (本地空间, Q31.32)</summary>
        public long Center1Y;
        /// <summary>端点 2 X (本地空间, Q31.32)</summary>
        public long Center2X;
        /// <summary>端点 2 Y (本地空间, Q31.32)</summary>
        public long Center2Y;
        /// <summary>半径 (Q31.32)</summary>
        public long Radius;
        /// <summary>归一化方向 Center1→Center2 X (Q31.32, 预计算)</summary>
        public long DirectionX;
        /// <summary>归一化方向 Center1→Center2 Y (Q31.32, 预计算)</summary>
        public long DirectionY;
        /// <summary>半长 (Q31.32, 预计算: |Center2 - Center1| / 2)</summary>
        public long HalfLength;
    }

    /// <summary>
    /// 胶囊体几何 Slot 1。字段布局与 CapsuleGeo_0 完全相同。
    /// </summary>
    [StructLayout(LayoutKind.Sequential, Size = 64)]
    public struct CapsuleGeo_1 : IEcsComponent
    {
        public long Center1X, Center1Y;
        public long Center2X, Center2Y;
        public long Radius;
        public long DirectionX, DirectionY;
        public long HalfLength;
    }

    /// <summary>
    /// 胶囊体几何 Slot 2。
    /// </summary>
    [StructLayout(LayoutKind.Sequential, Size = 64)]
    public struct CapsuleGeo_2 : IEcsComponent
    {
        public long Center1X, Center1Y;
        public long Center2X, Center2Y;
        public long Radius;
        public long DirectionX, DirectionY;
        public long HalfLength;
    }

    /// <summary>
    /// 胶囊体几何 Slot 3。
    /// </summary>
    [StructLayout(LayoutKind.Sequential, Size = 64)]
    public struct CapsuleGeo_3 : IEcsComponent
    {
        public long Center1X, Center1Y;
        public long Center2X, Center2Y;
        public long Radius;
        public long DirectionX, DirectionY;
        public long HalfLength;
    }

    // ╔═══════════════════════════════════════════════════════════════════════╗
    // ║ SegmentGeo — 线段几何 (32B)                                          ║
    // ║ 功能: 两端点定义, 零厚度碰撞基元, Phase B Gather 读取                  ║
    // ╚═══════════════════════════════════════════════════════════════════════╝

    /// <summary>
    /// 线段几何 Slot 0。存储在 Body Chunk SoA 列中 (InChunk)。
    /// <para>32B = Point1(16B) + Point2(16B)</para>
    /// </summary>
    [StructLayout(LayoutKind.Sequential, Size = 32)]
    public struct SegmentGeo_0 : IEcsComponent
    {
        /// <summary>端点 1 X (本地空间, Q31.32)</summary>
        public long Point1X;
        /// <summary>端点 1 Y (本地空间, Q31.32)</summary>
        public long Point1Y;
        /// <summary>端点 2 X (本地空间, Q31.32)</summary>
        public long Point2X;
        /// <summary>端点 2 Y (本地空间, Q31.32)</summary>
        public long Point2Y;
    }

    /// <summary>线段几何 Slot 1。</summary>
    [StructLayout(LayoutKind.Sequential, Size = 32)]
    public struct SegmentGeo_1 : IEcsComponent
    {
        public long Point1X, Point1Y;
        public long Point2X, Point2Y;
    }

    /// <summary>线段几何 Slot 2。</summary>
    [StructLayout(LayoutKind.Sequential, Size = 32)]
    public struct SegmentGeo_2 : IEcsComponent
    {
        public long Point1X, Point1Y;
        public long Point2X, Point2Y;
    }

    /// <summary>线段几何 Slot 3。</summary>
    [StructLayout(LayoutKind.Sequential, Size = 32)]
    public struct SegmentGeo_3 : IEcsComponent
    {
        public long Point1X, Point1Y;
        public long Point2X, Point2Y;
    }

    // ╔═══════════════════════════════════════════════════════════════════════╗
    // ║ PolygonGeo — 凸多边形几何 (288B)                                     ║
    // ║ 功能: 最多 8 顶点, 含预计算法线, Phase B Gather 读取                   ║
    // ║ 预计算法线 (128B) 使 Phase B Gather 零计算                            ║
    // ║ 字段顺序: Vertices → Normals → Centroid → Radius → Count → Pad       ║
    // ║ 与 Polygon 结构体 bit-exact, buffer dispatch 可直接 cast 为 Polygon* ║
    // ╚═══════════════════════════════════════════════════════════════════════╝

    /// <summary>
    /// 凸多边形几何 Slot 0。存储在 Body Chunk SoA 列中 (InChunk)。
    /// <para>288B = Vertices(128B) + Normals(128B) + Centroid(16B) + Radius(8B) + Count(4B) + Pad(4B)</para>
    /// <para>字段顺序与 Polygon 结构体 bit-exact 一致, 以便 NarrowPhase buffer 路径零拷贝 cast。</para>
    /// <para>Vertices/Normals 为 fixed byte 数组, 按 FVector2 (16B each) 解读, 最多 8 个。</para>
    /// </summary>
    [StructLayout(LayoutKind.Sequential, Size = 288)]
    public unsafe struct PolygonGeo_0 : IEcsComponent
    {
        /// <summary>顶点数组 (逆时针序, 本地空间, 8 × FVector2 = 8 × 16B = 128B)</summary>
        public fixed byte Vertices[128];
        /// <summary>边法线数组 (外向, 与 Vertices 对应, 8 × FVector2 = 128B)</summary>
        public fixed byte Normals[128];
        /// <summary>几何质心 X (Q31.32)</summary>
        public long CentroidX;
        /// <summary>几何质心 Y (Q31.32)</summary>
        public long CentroidY;
        /// <summary>圆角半径 (Q31.32, > 0 为圆角多边形)</summary>
        public long Radius;
        /// <summary>实际顶点数 [3, 8]</summary>
        public int Count;
        /// <summary>尾部对齐填充 (保持 288B = 32B 倍数)</summary>
        public int Pad;
    }

    /// <summary>
    /// 凸多边形几何 Slot 1。字段布局与 PolygonGeo_0 完全相同 (bit-exact 匹配 Polygon)。
    /// </summary>
    [StructLayout(LayoutKind.Sequential, Size = 288)]
    public unsafe struct PolygonGeo_1 : IEcsComponent
    {
        public fixed byte Vertices[128];
        public fixed byte Normals[128];
        public long CentroidX, CentroidY;
        public long Radius;
        public int Count;
        public int Pad;
    }

    /// <summary>凸多边形几何 Slot 2。字段布局与 PolygonGeo_0 完全相同 (bit-exact 匹配 Polygon)。</summary>
    [StructLayout(LayoutKind.Sequential, Size = 288)]
    public unsafe struct PolygonGeo_2 : IEcsComponent
    {
        public fixed byte Vertices[128];
        public fixed byte Normals[128];
        public long CentroidX, CentroidY;
        public long Radius;
        public int Count;
        public int Pad;
    }

    /// <summary>凸多边形几何 Slot 3。字段布局与 PolygonGeo_0 完全相同 (bit-exact 匹配 Polygon)。</summary>
    [StructLayout(LayoutKind.Sequential, Size = 288)]
    public unsafe struct PolygonGeo_3 : IEcsComponent
    {
        public fixed byte Vertices[128];
        public fixed byte Normals[128];
        public long CentroidX, CentroidY;
        public long Radius;
        public int Count;
        public int Pad;
    }

    // ╔═══════════════════════════════════════════════════════════════════════╗
    // ║ ChainSegGeo — 链段几何 (96B)                                         ║
    // ║ 功能: 一个 Segment + 两个 Ghost 顶点 + 预计算方向和长度               ║
    // ║ Ghost 顶点用于平滑碰撞法线 (链条连续碰撞)                             ║
    // ╚═══════════════════════════════════════════════════════════════════════╝

    /// <summary>
    /// 链段几何 Slot 0。存储在 Body Chunk SoA 列中 (InChunk)。
    /// <para>96B = Ghost1(16B) + Point1(16B) + Point2(16B) + Ghost2(16B) +
    ///       ChainId(4B) + Pad(4B) + Direction(16B) + Length(8B)</para>
    /// </summary>
    [StructLayout(LayoutKind.Sequential, Size = 96)]
    public struct ChainSegGeo_0 : IEcsComponent
    {
        /// <summary>Ghost 顶点 1 X (前一段端点, Q31.32)</summary>
        public long Ghost1X;
        /// <summary>Ghost 顶点 1 Y</summary>
        public long Ghost1Y;
        /// <summary>线段端点 1 X (Q31.32)</summary>
        public long Point1X;
        /// <summary>线段端点 1 Y</summary>
        public long Point1Y;
        /// <summary>线段端点 2 X (Q31.32)</summary>
        public long Point2X;
        /// <summary>线段端点 2 Y</summary>
        public long Point2Y;
        /// <summary>Ghost 顶点 2 X (后一段端点, Q31.32)</summary>
        public long Ghost2X;
        /// <summary>Ghost 顶点 2 Y</summary>
        public long Ghost2Y;
        /// <summary>所属 Chain 的 ID</summary>
        public int ChainId;
        /// <summary>32B 对齐填充</summary>
        public int Pad;
        /// <summary>归一化方向 Point1→Point2 X (Q31.32, 预计算)</summary>
        public long DirectionX;
        /// <summary>归一化方向 Point1→Point2 Y (Q31.32, 预计算)</summary>
        public long DirectionY;
        /// <summary>线段长度 (Q31.32, 预计算: |Point2 - Point1|)</summary>
        public long Length;
    }

    /// <summary>链段几何 Slot 1。</summary>
    [StructLayout(LayoutKind.Sequential, Size = 96)]
    public struct ChainSegGeo_1 : IEcsComponent
    {
        public long Ghost1X, Ghost1Y;
        public long Point1X, Point1Y;
        public long Point2X, Point2Y;
        public long Ghost2X, Ghost2Y;
        public int ChainId;
        public int Pad;
        public long DirectionX, DirectionY;
        public long Length;
    }

    /// <summary>链段几何 Slot 2。</summary>
    [StructLayout(LayoutKind.Sequential, Size = 96)]
    public struct ChainSegGeo_2 : IEcsComponent
    {
        public long Ghost1X, Ghost1Y;
        public long Point1X, Point1Y;
        public long Point2X, Point2Y;
        public long Ghost2X, Ghost2Y;
        public int ChainId;
        public int Pad;
        public long DirectionX, DirectionY;
        public long Length;
    }

    /// <summary>链段几何 Slot 3。</summary>
    [StructLayout(LayoutKind.Sequential, Size = 96)]
    public struct ChainSegGeo_3 : IEcsComponent
    {
        public long Ghost1X, Ghost1Y;
        public long Point1X, Point1Y;
        public long Point2X, Point2Y;
        public long Ghost2X, Ghost2Y;
        public int ChainId;
        public int Pad;
        public long DirectionX, DirectionY;
        public long Length;
    }
}
