# Handle Types (标识句柄)

> 所属: Infrastructure  
> 目标文件: `Core/HandleTypes.cs`  
> 复用参考: `FixedBox2DV3/Common/BodyId.cs`, `ShapeId.cs`, `JointId.cs`

## 职责

提供类型安全的实体标识句柄。内部为紧凑的 packed integer, 支持 Generation 验证防止悬空引用。

**设计原则**: 句柄仅用于 **公共 API** 和 **跨帧持久引用**。物理管线内部热路径使用 **raw int index** 以避免解包开销。

---

## 两类 Handle 布局

物理引擎使用两种不同的 Handle 布局:

| 类型 | 布局策略 | 原因 |
|------|---------|------|
| **BodyHandle** | 嵌入 EcsEntity (4B) + WorldIndex (1B) + 保留 (3B) | Body 是 ECS Entity, 需直接映射 |
| **ShapeHandle** | 64 位编码: EntityIndex + SlotIndex + WorldIndex + Revision | Body Entity 上的 Shape Slot |
| **JointHandle** | 64 位编码: **JointType + PoolLocalIndex** + WorldIndex + Revision | Per-Type Pool 槽位 (含类型标签) |

---

## BodyHandle (嵌入 EcsEntity)

BodyHandle 的前 4 字节直接复用 `EcsEntity.Packed` (24-bit Index + 8-bit Version), 后 4 字节扩展 WorldIndex 和保留位。

### 位布局

```
Byte:    [0      1      2      3]  [4         ]  [5      6      7]
         ├── EcsEntity.Packed ──┤  ├WorldIndex─┤  ├── Reserved ──┤
         [Index:24 | Version:8 ]   [  8-bit    ]  [   24-bit     ]
```

### 结构体定义

```csharp
/// <summary>
/// Body 实体句柄。前 4 字节嵌入 EcsEntity (24-bit Index + 8-bit Version),
/// 后 4 字节包含 WorldIndex 和保留位。
/// 用于公共 API (CreateBody/DestroyBody 返回值)。
/// </summary>
[StructLayout(LayoutKind.Explicit, Size = 8)]
public readonly struct BodyHandle : IEquatable<BodyHandle>
{
    /// <summary>完整 64 位值, 用于高效比较和哈希</summary>
    [FieldOffset(0)] public readonly ulong Value;

    /// <summary>
    /// 嵌入的 ECS 实体句柄 (4B)。
    /// 直接复用 EcsEntity.Packed: [Index:24 | Version:8]。
    /// 管线内部可直接通过 Entity.Index 访问 EntityStore。
    /// </summary>
    [FieldOffset(0)] public readonly EcsEntity Entity;

    /// <summary>
    /// 世界索引 (1B)。支持 256 个并行世界实例, 通常为 0。
    /// 用于多世界场景 (如主世界 + 预测世界)。
    /// </summary>
    [FieldOffset(4)] public readonly byte WorldIndex;

    // [FieldOffset(5)] 3 bytes 保留 (24-bit), 未来可扩展

    /// <summary>
    /// 从 EcsEntity + WorldIndex 构造 BodyHandle。
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public BodyHandle(EcsEntity entity, byte worldIndex = 0);

    /// <summary>Body 在 EntityStore 中的索引 (来自 EcsEntity.Index)</summary>
    public int Index
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => Entity.Index;
    }

    /// <summary>代际版本号 (来自 EcsEntity.Version, 8-bit, 0=无效)</summary>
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

    // ---- IEquatable ----

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool Equals(BodyHandle other) => Value == other.Value;

    public override bool Equals(object obj) => obj is BodyHandle h && Equals(h);

    public override int GetHashCode() => Value.GetHashCode();

    public override string ToString() => $"Body({Entity.Index}:{Entity.Version} W{WorldIndex})";

    public static bool operator ==(BodyHandle a, BodyHandle b) => a.Value == b.Value;
    public static bool operator !=(BodyHandle a, BodyHandle b) => a.Value != b.Value;
}
```

### 设计说明

- **零转换开销**: `BodyHandle.Entity` 直接是 `EcsEntity`, 无需位移解包即可用于 EntityStore 查询
- **Version 复用**: 不再维护独立 Revision, 直接复用 EcsEntity.Version (8-bit, wrap around 0-255)
- **WorldIndex 8-bit**: 最多 256 个世界实例。相比旧方案的 16-bit WorldIndex, 实际场景中 256 已绰绰有余, 节省的 8-bit 并入保留位
- **保留位 24-bit**: 未来可用于 flags (如 IsStatic 快速判定)、扩展 WorldIndex、或其他元数据

**Size**: 8 bytes

---

## ShapeHandle (Body Entity 上的 Shape Slot 句柄)

ShapeHandle 指向 **Body Entity 上的某个 Shape Slot**。新架构中 Shape 不再是独立 Entity, 而是 Body Entity 上的组件, 因此 ShapeHandle 需要同时编码 EntityIndex 和 SlotIndex。

### 位布局

```
Bit:  [0              23] [24  26] [27  31] [32          47] [48          63]
      ├─ EntityIndex ──┤  ├Slot─┤  ├保留──┤ ├─ WorldIndex ─┤ ├── Revision ─┤
          24-bit (~16M)   3-bit    5-bit      16-bit           16-bit
```

- **EntityIndex (24-bit)**: Body Entity 在 ECS EntityStore 中的索引 (与 BodyHandle.Entity.Index 相同)
- **SlotIndex (3-bit)**: 该 Shape 在 Body 上的 Slot 编号 (0-7, 实际限制 4)
- **Reserved (5-bit)**: 保留, 未来可扩展
- **WorldIndex (16-bit)**: 多世界支持
- **Revision (16-bit)**: 代际版本号, 防止悬空引用 (0=无效)

### ShapeHandle

```csharp
/// <summary>
/// Shape 句柄。指向 Body Entity 上的指定 Shape Slot。
/// 新架构: Shape 作为 Body Entity 上的组件, ShapeHandle 编码 EntityIndex + SlotIndex。
/// 通过 EntityIndex 可直接定位 Body Entity, 通过 SlotIndex 确定读写哪个 Slot 的组件。
/// </summary>
[StructLayout(LayoutKind.Explicit, Size = 8)]
public readonly struct ShapeHandle : IEquatable<ShapeHandle>
{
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
    public static readonly ShapeHandle Null = default;

    /// <summary>
    /// 构造 ShapeHandle。
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public ShapeHandle(int entityIndex, int slotIndex, ushort worldIndex, ushort revision)
    {
        Value = ((ulong)entityIndex & 0x00FF_FFFF)
              | (((ulong)slotIndex & 0x7) << 24)
              | ((ulong)worldIndex << 32)
              | ((ulong)revision << 48);
    }

    // ---- IEquatable ----

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool Equals(ShapeHandle other) => Value == other.Value;
    public override bool Equals(object obj) => obj is ShapeHandle h && Equals(h);
    public override int GetHashCode() => Value.GetHashCode();
    public override string ToString() => $"Shape(E{EntityIndex}:S{SlotIndex}:R{Revision})";
    public static bool operator ==(ShapeHandle a, ShapeHandle b) => a.Value == b.Value;
    public static bool operator !=(ShapeHandle a, ShapeHandle b) => a.Value != b.Value;
}
```

### JointHandle (Per-Type Pool 架构, 含 TypeTag)

```
Bit:  [0              20] [21 23] [24  31] [32          47] [48          63]
      ├ PoolLocalIndex ─┤  ├Type┤  ├─保留─┤ ├─ WorldIndex ─┤ ├── Revision ─┤
          21-bit (~2M)    3-bit   8-bit      16-bit           16-bit
```

- **PoolLocalIndex (21-bit)**: 该关节在 Per-Type Pool 中的槽位索引 (每类型最多 ~2M)
- **JointType (3-bit)**: 关节类型 (0-6, 对应 JointType 枚举)
- **Reserved (8-bit)**: 保留, 未来可扩展
- **WorldIndex (16-bit)**: 多世界支持
- **Revision (16-bit)**: 代际版本号, 防止悬空引用 (0=无效)

```csharp
/// <summary>
/// Joint 句柄。Per-Type Pool 架构: 编码 JointType + PoolLocalIndex。
/// Resolve 时: 从 Type 定位对应类型池 → PoolLocalIndex 定位槽位 → Revision 验证。
/// </summary>
[StructLayout(LayoutKind.Explicit, Size = 8)]
public readonly struct JointHandle : IEquatable<JointHandle>
{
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
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public JointHandle(int poolLocalIndex, JointType type, ushort worldIndex, ushort revision)
    {
        Value = ((ulong)poolLocalIndex & 0x1F_FFFF)
              | (((ulong)type & 0x7) << 21)
              | ((ulong)worldIndex << 32)
              | ((ulong)revision << 48);
    }

    // ---- IEquatable ----

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool Equals(JointHandle other) => Value == other.Value;
    public override bool Equals(object obj) => obj is JointHandle h && Equals(h);
    public override int GetHashCode() => Value.GetHashCode();
    public override string ToString() => $"Joint({Type}[{PoolLocalIndex}]:R{Revision})";
    public static bool operator ==(JointHandle a, JointHandle b) => a.Value == b.Value;
    public static bool operator !=(JointHandle a, JointHandle b) => a.Value != b.Value;
}
```

**Size**: 每种均 8 bytes

---

## 内部索引 vs 公共句柄

| 上下文 | 使用 | 说明 |
|--------|------|------|
| 公共 API (`PhysicsWorld.CreateBody`) | `BodyHandle` | 类型安全, 嵌入 EcsEntity + WorldIndex |
| 公共 API (`PhysicsWorld.AddShape`) | `ShapeHandle` | 类型安全, EntityIndex + SlotIndex + Revision |
| 管线内部 Job (`OverlapTestJob`) | `int bodyIndex` | raw 索引, 零解包开销 |
| ContactStore SoA 内部 | `int bodyIdA, bodyIdB` | raw 索引 |
| Per-Type Joint Pool 内部 | `int bodyIdA, bodyIdB`（或 BodyEntityIdxA/B） | raw 索引 |
| 事件输出 (`ContactBeginEvent`) | `ShapeHandle` | 用户可持久保存 |

### BodyHandle → int 转换

```csharp
// API 入口一次性提取, 管线内不再涉及 Handle
int bodyIndex = bodyHandle.Entity.Index;
int version = bodyHandle.Entity.Version;
// 验证: entityStore.GetVersion(bodyIndex) == version
```

### ShapeHandle → EntityIndex + SlotIndex 转换

```csharp
// API 入口解包 + Revision 验证
int entityIndex = shapeHandle.EntityIndex;
int slotIndex = shapeHandle.SlotIndex;
ushort revision = shapeHandle.Revision;
// 验证: Body Entity 的 ShapeCold_N.Revision == revision (N = slotIndex)
```

### PackedShapeId (管线内部 32-bit 紧凑标识)

管线内部 Job 之间传递 Shape 身份使用 `PackedShapeId` (int32)，而非完整的 `ShapeHandle` (64-bit)。
PackedShapeId 不含 WorldIndex 和 Revision，仅用于单帧内管线传递（BroadPhase → NarrowPhase → ContactStore → EventCollector）。

```
PackedShapeId 位布局 (int32):
  bits [0:23]   EntityIndex  — 与 ShapeHandle.EntityIndex 相同 (24-bit)
  bits [24:26]  SlotIndex    — 与 ShapeHandle.SlotIndex 相同 (3-bit 有效值 0-7)
  bits [27:31]  Reserved     — 恒为 0 (与 ShapeHandle 的 Reserved 5-bit 对应)
```

```csharp
// 编码 (BroadPhaseJobs / BVHRefitSystem 等):
int packedShapeId = (entityIdx & 0x00FFFFFF) | (slotIdx << 24);

// 解码 (EnsureGathered / BVHEnlargeJob / EventCollector 等):
int entityIdx = packedShapeId & 0x00FFFFFF;
int slotIdx   = (packedShapeId >> 24) & 0xFF;

// PackedShapeId 等价于 ShapeHandle 低 32 位截断:
int packedShapeId = (int)(shapeHandle.Value & 0xFFFFFFFF);
```

> **文档约定**: 文档中 "PackedShapeId = EntityIndex(24) | SlotIndex(8)" 的写法
> 表示 EntityIndex 占 24 bit、SlotIndex 占 8 bit (含 5 bit 恒零保留位)。
> EntityIndex 在**低位** (bits 0:23)，SlotIndex 在**高位** (bits 24:31)。

**使用场景**: ContactStore, TransientAABBBuffer, TransientNarrowPhaseBuffer, PerCellBVH proxy, NarrowPhaseJob, BVHRefitSystem, WorldQuery。

---

## Handle 对比

| 属性 | BodyHandle | ShapeHandle | JointHandle |
|------|-----------|-------------|-------------|
| 大小 | 8B | 8B | 8B |
| Index 位宽 | 24-bit (来自 EcsEntity) | 24-bit EntityIndex + 3-bit SlotIndex | 31-bit |
| Version/Revision | 8-bit (来自 EcsEntity) | 16-bit | 16-bit |
| WorldIndex | 8-bit | 16-bit | 16-bit |
| 存储指向 | ECS EntityStore | Body Entity 上的 Shape Slot | JointStore (SideStore) |
| 与 EcsEntity 关系 | 直接嵌入 | EntityIndex = BodyHandle.Entity.Index | 无关 |
| 最大实体数 | ~16M (24-bit) | ~16M Bodies × 8 Slots | ~2B (31-bit) |
