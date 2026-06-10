// ═══════════════════════════════════════════════════════════════════════════════
// HandleTypes.cs
// 计划归属: impl-infra — 基础设施 (公共 API 类型安全句柄)
// 计划文件: .cursor/plans/ecs_physics_full_v1_3c2cbe30.plan.md
// 对应文档: Docs/Modules/Infrastructure/HandleTypes.md
// 功能概述: 提供类型安全的实体标识句柄 (BodyHandle / ShapeHandle / JointHandle)。
//          内部为紧凑的 packed integer, 支持 Generation/Revision 验证防止悬空引用。
//          句柄仅用于公共 API 和跨帧持久引用;
//          物理管线内部热路径使用 raw int index 以避免解包开销。
// ═══════════════════════════════════════════════════════════════════════════════

using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using CustomECS;

namespace CustomECS.Physics
{
    // ╔═══════════════════════════════════════════════════════════════════════╗
    // ║ BodyHandle — Body 实体句柄 (嵌入 EcsEntity)                         ║
    // ║ 计划: impl-infra — 基础设施公共 API                                 ║
    // ║ 文档: Docs/Modules/Infrastructure/HandleTypes.md §BodyHandle        ║
    // ║ 功能: CreateBody/DestroyBody 返回值, 事件输出, 用户跨帧持久引用     ║
    // ╚═══════════════════════════════════════════════════════════════════════╝

    /// <summary>
    /// Body 实体句柄。前 4 字节嵌入 EcsEntity (24-bit Index + 8-bit Version),
    /// 后 4 字节包含 WorldIndex 和保留位。
    /// <para>用于公共 API (CreateBody/DestroyBody 返回值, 事件 BodyMoveEvent)。</para>
    /// <para>管线内部直接使用 Entity.Index 访问 EntityStore, 零解包开销。</para>
    /// </summary>
    [StructLayout(LayoutKind.Explicit, Size = 8)]
    public readonly struct BodyHandle : IEquatable<BodyHandle>
    {
        /// <summary>完整 64 位值, 用于高效比较和哈希</summary>
        [FieldOffset(0)] public readonly ulong Value;

        /// <summary>
        /// 嵌入的 ECS 实体句柄 (4B)。
        /// <para>直接复用 EcsEntity.Packed: [Version:8 | Index:24]。</para>
        /// <para>管线内部可直接通过 Entity.Index 访问 EntityStore。</para>
        /// </summary>
        [FieldOffset(0)] public readonly EcsEntity Entity;

        /// <summary>
        /// 世界索引 (1B)。支持 256 个并行世界实例, 通常为 0。
        /// <para>用于多世界场景 (如主世界 + 预测世界)。</para>
        /// </summary>
        [FieldOffset(4)] public readonly byte WorldIndex;

        /// <summary>
        /// 从 EcsEntity + WorldIndex 构造 BodyHandle。
        /// <para>功能: 公共 API 创建 Body 后返回给用户的句柄构造。</para>
        /// </summary>
        /// <param name="entity">ECS 实体 (包含 Index + Version)</param>
        /// <param name="worldIndex">世界实例索引 (默认 0)</param>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public BodyHandle(EcsEntity entity, byte worldIndex = 0)
        {
            Value = 0;
            Entity = entity;
            WorldIndex = worldIndex;
        }

        /// <summary>Body 在 EntityStore 中的索引 (来自 EcsEntity.Index, 24-bit)</summary>
        public int Index
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => Entity.Index;
        }

        /// <summary>代际版本号 (来自 EcsEntity.Version, 8-bit, 0=Null)</summary>
        public int Version
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => Entity.Version;
        }

        /// <summary>是否为有效句柄 (Entity 非 Null)</summary>
        public bool IsValid
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => !Entity.IsNull;
        }

        /// <summary>无效句柄常量 (Entity=Null, WorldIndex=0)</summary>
        public static readonly BodyHandle Null = default;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool Equals(BodyHandle other) => Value == other.Value;

        public override bool Equals(object obj) => obj is BodyHandle h && Equals(h);

        public override int GetHashCode() => Value.GetHashCode();

        public override string ToString() => $"Body({Entity.Index}:{Entity.Version} W{WorldIndex})";

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool operator ==(BodyHandle a, BodyHandle b) => a.Value == b.Value;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool operator !=(BodyHandle a, BodyHandle b) => a.Value != b.Value;
    }

    // ╔═══════════════════════════════════════════════════════════════════════╗
    // ║ ShapeHandle — Shape Slot 句柄 (Body Entity 上的 Shape Slot)          ║
    // ║ 计划: impl-infra — 基础设施公共 API                                 ║
    // ║ 文档: Docs/Modules/Infrastructure/HandleTypes.md §ShapeHandle        ║
    // ║ 功能: AddShape 返回值, 事件输出 (ContactBegin/End/Hit, Sensor), 用户查询 ║
    // ╚═══════════════════════════════════════════════════════════════════════╝

    /// <summary>
    /// Shape 句柄。指向 Body Entity 上的指定 Shape Slot。
    /// <para>新架构: Shape 作为 Body Entity 上的组件, ShapeHandle 编码 EntityIndex + SlotIndex。</para>
    /// <para>通过 EntityIndex 可直接定位 Body Entity, 通过 SlotIndex 确定读写哪个 Slot 的组件。</para>
    /// <para>位布局: EntityIndex(24) | SlotIndex(3) | Reserved(5) | WorldIndex(16) | Revision(16)</para>
    /// </summary>
    [StructLayout(LayoutKind.Explicit, Size = 8)]
    public readonly struct ShapeHandle : IEquatable<ShapeHandle>
    {
        /// <summary>完整 64 位打包值</summary>
        [FieldOffset(0)] public readonly ulong Value;

        /// <summary>Body Entity 索引 (24-bit, 与 BodyHandle.Entity.Index 相同)</summary>
        public int EntityIndex
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => (int)(Value & 0x00FF_FFFF);
        }

        /// <summary>Shape Slot 编号 (3-bit, 0-7, 实际限制 4)</summary>
        public int SlotIndex
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => (int)((Value >> 24) & 0x7);
        }

        /// <summary>世界索引 (16-bit)</summary>
        public ushort WorldIndex
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => (ushort)((Value >> 32) & 0xFFFF);
        }

        /// <summary>代际版本号 (16-bit, 0=无效, 回收时递增防悬空引用)</summary>
        public ushort Revision
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => (ushort)((Value >> 48) & 0xFFFF);
        }

        /// <summary>是否为有效句柄 (Revision != 0)</summary>
        public bool IsValid
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => Revision != 0;
        }

        /// <summary>无效句柄常量</summary>
        public static readonly ShapeHandle Null = default;

        /// <summary>
        /// 构造 ShapeHandle。
        /// <para>功能: 公共 API 添加 Shape 后返回给用户的句柄构造。</para>
        /// </summary>
        /// <param name="entityIndex">Body Entity 在 EntityStore 中的索引</param>
        /// <param name="slotIndex">Shape 在 Body 上的 Slot 编号 (0-7)</param>
        /// <param name="worldIndex">世界实例索引</param>
        /// <param name="revision">代际版本号 (>0 为有效)</param>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public ShapeHandle(int entityIndex, int slotIndex, ushort worldIndex, ushort revision)
        {
            Value = ((ulong)entityIndex & 0x00FF_FFFF)
                  | (((ulong)slotIndex & 0x7) << 24)
                  | ((ulong)worldIndex << 32)
                  | ((ulong)revision << 48);
        }

        /// <summary>
        /// 从 PackedShapeId (int32, 管线内部格式) + 元数据构造完整 ShapeHandle。
        /// <para>功能: EventCollectorJob 将管线内部 PackedShapeId 转换为公共 API ShapeHandle。</para>
        /// </summary>
        /// <param name="packedShapeId">管线内部 PackedShapeId: EntityIndex(24) | SlotIndex(8)</param>
        /// <param name="worldIndex">世界实例索引</param>
        /// <param name="revision">代际版本号</param>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public ShapeHandle(int packedShapeId, ushort worldIndex, ushort revision)
        {
            int entityIdx = packedShapeId & 0x00FFFFFF;
            int slotIdx = (packedShapeId >> 24) & 0xFF;
            Value = ((ulong)entityIdx & 0x00FF_FFFF)
                  | (((ulong)slotIdx & 0x7) << 24)
                  | ((ulong)worldIndex << 32)
                  | ((ulong)revision << 48);
        }

        /// <summary>
        /// 生成管线内部 PackedShapeId (int32)。
        /// <para>功能: 将 ShapeHandle 转换为管线内部的 32-bit 紧凑 ID。</para>
        /// </summary>
        public int PackedShapeId
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => (int)(Value & 0xFFFFFFFF);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool Equals(ShapeHandle other) => Value == other.Value;

        public override bool Equals(object obj) => obj is ShapeHandle h && Equals(h);

        public override int GetHashCode() => Value.GetHashCode();

        public override string ToString() => $"Shape(E{EntityIndex}:S{SlotIndex}:R{Revision})";

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool operator ==(ShapeHandle a, ShapeHandle b) => a.Value == b.Value;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool operator !=(ShapeHandle a, ShapeHandle b) => a.Value != b.Value;
    }

    // ╔═══════════════════════════════════════════════════════════════════════╗
    // ║ JointHandle — 关节句柄 (Per-Type Pool 架构)                          ║
    // ║ 计划: impl-infra — 基础设施公共 API                                 ║
    // ║ 文档: Docs/Modules/Infrastructure/HandleTypes.md §JointHandle        ║
    // ║ 功能: CreateJoint 返回值, 用户跨帧持久引用, 含 JointType 标签        ║
    // ╚═══════════════════════════════════════════════════════════════════════╝

    /// <summary>
    /// Joint 句柄。Per-Type Pool 架构: 编码 JointType + PoolLocalIndex。
    /// <para>Resolve 时: 从 Type 定位对应类型池 → PoolLocalIndex 定位槽位 → Revision 验证。</para>
    /// <para>位布局: PoolLocalIndex(21) | JointType(3) | Reserved(8) | WorldIndex(16) | Revision(16)</para>
    /// </summary>
    [StructLayout(LayoutKind.Explicit, Size = 8)]
    public readonly struct JointHandle : IEquatable<JointHandle>
    {
        /// <summary>完整 64 位打包值</summary>
        [FieldOffset(0)] public readonly ulong Value;

        /// <summary>Per-Type Pool 内槽位索引 (21-bit, ~2M per type)</summary>
        public int PoolLocalIndex
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => (int)(Value & 0x1F_FFFF);
        }

        /// <summary>关节类型 (3-bit, JointType 枚举)</summary>
        public JointType Type
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => (JointType)((Value >> 21) & 0x7);
        }

        /// <summary>世界索引 (16-bit)</summary>
        public ushort WorldIndex
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => (ushort)((Value >> 32) & 0xFFFF);
        }

        /// <summary>代际版本号 (16-bit, 0=无效)</summary>
        public ushort Revision
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => (ushort)((Value >> 48) & 0xFFFF);
        }

        /// <summary>是否为有效句柄 (Revision != 0)</summary>
        public bool IsValid
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => Revision != 0;
        }

        /// <summary>无效句柄常量</summary>
        public static readonly JointHandle Null = default;

        /// <summary>
        /// 构造 JointHandle。
        /// <para>功能: 公共 API 创建关节后返回给用户的句柄构造。</para>
        /// </summary>
        /// <param name="poolLocalIndex">Per-Type Pool 内的槽位索引</param>
        /// <param name="type">关节类型</param>
        /// <param name="worldIndex">世界实例索引</param>
        /// <param name="revision">代际版本号 (>0 为有效)</param>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public JointHandle(int poolLocalIndex, JointType type, ushort worldIndex, ushort revision)
        {
            Value = ((ulong)poolLocalIndex & 0x1F_FFFF)
                  | (((ulong)type & 0x7) << 21)
                  | ((ulong)worldIndex << 32)
                  | ((ulong)revision << 48);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool Equals(JointHandle other) => Value == other.Value;

        public override bool Equals(object obj) => obj is JointHandle h && Equals(h);

        public override int GetHashCode() => Value.GetHashCode();

        public override string ToString() => $"Joint({Type}[{PoolLocalIndex}]:R{Revision})";

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool operator ==(JointHandle a, JointHandle b) => a.Value == b.Value;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool operator !=(JointHandle a, JointHandle b) => a.Value != b.Value;
    }
}
