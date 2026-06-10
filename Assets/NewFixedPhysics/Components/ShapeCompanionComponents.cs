// ═══════════════════════════════════════════════════════════════════════════════
// ShapeCompanionComponents.cs
// 计划归属: impl-infra — 基础设施 (Shape Companion Chunk 非几何组件)
// 计划文件: .cursor/plans/ecs_physics_full_v1_3c2cbe30.plan.md
// 对应文档: Docs/Modules/Infrastructure/ShapeStore.md, BodyArchetype.md
// 功能概述: Companion Chunk 存储的 3 种 Shape 非几何组件 (ShapeBP / ShapeMat / ShapeCold),
//          与 Body Chunk 1:1 Row 映射, 通过 ChunkHeader.CompanionSlots[slotN] 指针访问。
//          ShapeBP + ShapeMat + ShapeCold = 128B/shape/slot。
//
//          架构说明:
//          - ShapeBP / ShapeMat / ShapeCold: 纯数据 struct (不实现 IEcsComponent),
//            用于运行时指针转换和文档化字段布局。
//          - ShapeBP_S0..S3 / ShapeMat_S0..S3 / ShapeCold_S0..S3: IEcsComponent +
//            [CompanionComponent(slot, componentIndex)], 用于 Archetype 注册。
//            每个 Slot 的 Companion Chunk 独立分配, Cap × 128B。
//          - 运行时通过原始指针访问:
//              byte* companion = bodyChunk->CompanionSlots[slotN];
//              ShapeBP*   bpArr   = (ShapeBP*)(companion);
//              ShapeMat*  matArr  = (ShapeMat*)(companion + Cap * 32);
//              ShapeCold* coldArr = (ShapeCold*)(companion + Cap * 64);
// ═══════════════════════════════════════════════════════════════════════════════

using System.Runtime.InteropServices;
using CustomECS;

namespace CustomECS.Physics
{
    // ╔═══════════════════════════════════════════════════════════════════════╗
    // ║ 纯数据布局 struct (非 ECS 组件, 用于运行时指针转换)                     ║
    // ╚═══════════════════════════════════════════════════════════════════════╝

    /// <summary>
    /// BroadPhase 热数据布局 (每 Shape Slot 一份)。每帧每 Shape 必读。
    /// <para>纯数据 struct, 不实现 IEcsComponent。仅用于运行时指针转换:</para>
    /// <para>  ShapeBP* arr = (ShapeBP*)(companionSlotPtr + 0)</para>
    /// <para>32B = ShapeType(1B) + Flags(1B) + GroupIndex(2B) + CategoryBits(4B) + MaskBits(4B)</para>
    /// <para>     + LocalMinX(4B) + LocalMinY(4B) + LocalMaxX(4B) + LocalMaxY(4B) + Pad(4B)</para>
    /// <para>功能: 碰撞过滤 (M01) + 本地 AABB — BroadPhase Pre-A / Phase B Gather / NarrowPhase 过滤</para>
    /// </summary>
    [StructLayout(LayoutKind.Sequential, Size = 32)]
    public struct ShapeBP
    {
        /// <summary>形状类型 (ShapeType 枚举值)</summary>
        public byte ShapeType;
        /// <summary>标志位 (ShapeBPFlags: Sensor / ContactEvents / SensorEvents / HitEvents / PreSolve)</summary>
        public byte Flags;
        /// <summary>碰撞组索引 (M01 FixedFilter.GroupIndex, 正值=同组必碰, 负值=同组互斥)</summary>
        public short GroupIndex;
        /// <summary>碰撞类别位 (M01 FixedFilter.CategoryBits, 32 层)</summary>
        public uint CategoryBits;
        /// <summary>碰撞掩码位 (M01 FixedFilter.MaskBits, 32 层)</summary>
        public uint MaskBits;
        /// <summary>本地空间 AABB 左边界 (int32 量化, 创建时一次性计算)</summary>
        public int LocalMinX;
        /// <summary>本地空间 AABB 下边界</summary>
        public int LocalMinY;
        /// <summary>本地空间 AABB 右边界</summary>
        public int LocalMaxX;
        /// <summary>本地空间 AABB 上边界</summary>
        public int LocalMaxY;
        /// <summary>对齐填充 (4B, 使组件 32B 整对齐)</summary>
        public int Pad;
    }

    /// <summary>
    /// 表面材质数据布局 (每 Shape Slot 一份)。仅在 Phase B Gather 候选碰撞对时读取。
    /// <para>纯数据 struct, 不实现 IEcsComponent。运行时指针转换:</para>
    /// <para>  ShapeMat* arr = (ShapeMat*)(companionSlotPtr + Cap * 32)</para>
    /// <para>32B = Friction(8B) + Restitution(8B) + RollingResistance(8B) + TangentSpeed(8B)</para>
    /// <para>功能: 碰撞表面材质参数 — Phase B Gather → ContactStore / MergeContacts 材质混合</para>
    /// </summary>
    [StructLayout(LayoutKind.Sequential, Size = 32)]
    public struct ShapeMat
    {
        /// <summary>摩擦系数 (Q31.32, 默认 0.6)</summary>
        public long Friction;
        /// <summary>弹性恢复系数 (Q31.32, 0=不弹, 1=完美弹性)</summary>
        public long Restitution;
        /// <summary>滚动阻力 (Q31.32)</summary>
        public long RollingResistance;
        /// <summary>传送带切向速度 (Q31.32, 用于传送带效果)</summary>
        public long TangentSpeed;
    }

    /// <summary>
    /// Shape 低频冷数据布局 (每 Shape Slot 一份)。Create/Destroy/BVH/Query 时访问。
    /// <para>纯数据 struct, 不实现 IEcsComponent。运行时指针转换:</para>
    /// <para>  ShapeCold* arr = (ShapeCold*)(companionSlotPtr + Cap * 64)</para>
    /// <para>64B = Density(8B) + CentroidX(8B) + CentroidY(8B) + FatAABB(16B)</para>
    /// <para>     + CellTrackerId(4B) + Revision(2B) + Pad(2B) + UserData(8B) + UserId(8B)</para>
    /// <para>功能: 密度/质心/FatAABB/BVH跟踪/版本号 — Pre-A (FatAABB) / MassComputation / WorldQuery</para>
    /// </summary>
    [StructLayout(LayoutKind.Sequential, Size = 64)]
    public struct ShapeCold
    {
        /// <summary>密度 (Q31.32, Mass = Density × Area)</summary>
        public long Density;
        /// <summary>本地质心 X (Q31.32, MassComputation 计算)</summary>
        public long CentroidX;
        /// <summary>本地质心 Y (Q31.32)</summary>
        public long CentroidY;
        /// <summary>胖 AABB 左边界 (int32, 含 FatAABBMargin 膨胀, BVH proxy 用)</summary>
        public int FatMinX;
        /// <summary>胖 AABB 下边界</summary>
        public int FatMinY;
        /// <summary>胖 AABB 右边界</summary>
        public int FatMaxX;
        /// <summary>胖 AABB 上边界</summary>
        public int FatMaxY;
        /// <summary>CellTrackerStore 索引 (-1 = 未注册), per-Cell BVH proxy 追踪</summary>
        public int CellTrackerId;
        /// <summary>代际版本号, 回收时递增, 防止悬空 ShapeHandle 访问已释放槽位</summary>
        public ushort Revision;
        /// <summary>对齐填充 (2B)</summary>
        public ushort Pad;
        /// <summary>用户自定义数据</summary>
        public ulong UserData;
        /// <summary>用户材质 ID (低频访问)</summary>
        public ulong UserId;
    }

    // ╔═══════════════════════════════════════════════════════════════════════╗
    // ║ Companion Chunk 注册类型 — Slot 0                                    ║
    // ║ Archetype 示例: CircleBody = Body5 + CircleGeo_0 + (S0 Companion)   ║
    // ║ Companion Slot 0 SoA 布局: [ShapeBP_S0 × Cap | ShapeMat_S0 × Cap   ║
    // ║                              | ShapeCold_S0 × Cap] = Cap × 128B     ║
    // ╚═══════════════════════════════════════════════════════════════════════╝

    /// <summary>
    /// Companion Slot 0 — BroadPhase 热数据 (componentIndex=0, 偏移 0)。
    /// <para>IEcsComponent 注册类型, 用于 Archetype 签名。运行时通过 ShapeBP* 指针访问。</para>
    /// <para>功能: 标记 Archetype 包含 Slot 0 的 ShapeBP companion 数据</para>
    /// </summary>
    [CompanionComponent(0, 0)]
    [StructLayout(LayoutKind.Sequential, Size = 32)]
    public struct ShapeBP_S0 : IEcsComponent { public ShapeBP Data; }

    /// <summary>
    /// Companion Slot 0 — 表面材质 (componentIndex=1, 偏移 Cap × 32B)。
    /// <para>功能: 标记 Archetype 包含 Slot 0 的 ShapeMat companion 数据</para>
    /// </summary>
    [CompanionComponent(0, 1)]
    [StructLayout(LayoutKind.Sequential, Size = 32)]
    public struct ShapeMat_S0 : IEcsComponent { public ShapeMat Data; }

    /// <summary>
    /// Companion Slot 0 — 冷数据 (componentIndex=2, 偏移 Cap × 64B)。
    /// <para>功能: 标记 Archetype 包含 Slot 0 的 ShapeCold companion 数据</para>
    /// </summary>
    [CompanionComponent(0, 2)]
    [StructLayout(LayoutKind.Sequential, Size = 64)]
    public struct ShapeCold_S0 : IEcsComponent { public ShapeCold Data; }

    // ╔═══════════════════════════════════════════════════════════════════════╗
    // ║ Companion Chunk 注册类型 — Slot 1                                    ║
    // ║ Archetype 示例: Circle2Body = Body5 + CircleGeo_0 + CircleGeo_1     ║
    // ║                              + (S0 Companion) + (S1 Companion)      ║
    // ╚═══════════════════════════════════════════════════════════════════════╝

    /// <summary>
    /// Companion Slot 1 — BroadPhase 热数据。多 Shape Body 第二个 Shape 的 BroadPhase 数据。
    /// <para>功能: 标记 Archetype 包含 Slot 1 的 ShapeBP companion 数据</para>
    /// </summary>
    [CompanionComponent(1, 0)]
    [StructLayout(LayoutKind.Sequential, Size = 32)]
    public struct ShapeBP_S1 : IEcsComponent { public ShapeBP Data; }

    /// <summary>
    /// Companion Slot 1 — 表面材质。
    /// <para>功能: 标记 Archetype 包含 Slot 1 的 ShapeMat companion 数据</para>
    /// </summary>
    [CompanionComponent(1, 1)]
    [StructLayout(LayoutKind.Sequential, Size = 32)]
    public struct ShapeMat_S1 : IEcsComponent { public ShapeMat Data; }

    /// <summary>
    /// Companion Slot 1 — 冷数据。
    /// <para>功能: 标记 Archetype 包含 Slot 1 的 ShapeCold companion 数据</para>
    /// </summary>
    [CompanionComponent(1, 2)]
    [StructLayout(LayoutKind.Sequential, Size = 64)]
    public struct ShapeCold_S1 : IEcsComponent { public ShapeCold Data; }

    // ╔═══════════════════════════════════════════════════════════════════════╗
    // ║ Companion Chunk 注册类型 — Slot 2                                    ║
    // ╚═══════════════════════════════════════════════════════════════════════╝

    /// <summary>Companion Slot 2 — BroadPhase 热数据。三 Shape Body 第三个 Shape。
    /// <para>功能: 标记 Archetype 包含 Slot 2 的 ShapeBP companion 数据</para></summary>
    [CompanionComponent(2, 0)]
    [StructLayout(LayoutKind.Sequential, Size = 32)]
    public struct ShapeBP_S2 : IEcsComponent { public ShapeBP Data; }

    /// <summary>Companion Slot 2 — 表面材质。
    /// <para>功能: 标记 Archetype 包含 Slot 2 的 ShapeMat companion 数据</para></summary>
    [CompanionComponent(2, 1)]
    [StructLayout(LayoutKind.Sequential, Size = 32)]
    public struct ShapeMat_S2 : IEcsComponent { public ShapeMat Data; }

    /// <summary>Companion Slot 2 — 冷数据。
    /// <para>功能: 标记 Archetype 包含 Slot 2 的 ShapeCold companion 数据</para></summary>
    [CompanionComponent(2, 2)]
    [StructLayout(LayoutKind.Sequential, Size = 64)]
    public struct ShapeCold_S2 : IEcsComponent { public ShapeCold Data; }

    // ╔═══════════════════════════════════════════════════════════════════════╗
    // ║ Companion Chunk 注册类型 — Slot 3                                    ║
    // ╚═══════════════════════════════════════════════════════════════════════╝

    /// <summary>Companion Slot 3 — BroadPhase 热数据。四 Shape Body 第四个 Shape。
    /// <para>功能: 标记 Archetype 包含 Slot 3 的 ShapeBP companion 数据</para></summary>
    [CompanionComponent(3, 0)]
    [StructLayout(LayoutKind.Sequential, Size = 32)]
    public struct ShapeBP_S3 : IEcsComponent { public ShapeBP Data; }

    /// <summary>Companion Slot 3 — 表面材质。
    /// <para>功能: 标记 Archetype 包含 Slot 3 的 ShapeMat companion 数据</para></summary>
    [CompanionComponent(3, 1)]
    [StructLayout(LayoutKind.Sequential, Size = 32)]
    public struct ShapeMat_S3 : IEcsComponent { public ShapeMat Data; }

    /// <summary>Companion Slot 3 — 冷数据。
    /// <para>功能: 标记 Archetype 包含 Slot 3 的 ShapeCold companion 数据</para></summary>
    [CompanionComponent(3, 2)]
    [StructLayout(LayoutKind.Sequential, Size = 64)]
    public struct ShapeCold_S3 : IEcsComponent { public ShapeCold Data; }
}
