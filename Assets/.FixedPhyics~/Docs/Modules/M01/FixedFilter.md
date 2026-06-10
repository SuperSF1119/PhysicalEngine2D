# FixedFilter

> 所属模块: [M01 CollisionFilter](../Module_01_CollisionFilter.md)  
> 目标文件: `Collision/CollisionFilter.cs`  
> 对齐: Box2D `b2Filter` (位宽缩减优化版)

## 职责

碰撞过滤器值类型。决定两个 Shape 是否可以碰撞。

## 所属关系

- **逻辑所属**: Shape 的成员 — 每个 Shape 拥有一个 FixedFilter
- **物理存储**: Shape Archetype `ShapeFilter` 组件, SoA 拆分为 CategoryBits + MaskBits + GroupIndex + Flags 字段
- **派生类型**: `FixedQueryFilter` 是 FixedFilter 的子集 (丢弃 GroupIndex)
- **使用者**: `CollisionFilterFunc.ShouldCollideFast/Full` 读取字段进行过滤判定

## 结构体定义

```csharp
/// <summary>
/// 碰撞过滤器。32 个碰撞层 (uint) + 16-bit 碰撞组索引。
/// 逻辑 10 bytes (4+4+2), 物理 12 bytes (CLR 对齐到 4B 边界)。
/// 相比 Box2D 原版 (ulong category/mask + int group = 20B),
/// 节省 10B/shape, 且 32 个碰撞层对 2D 游戏完全足够。
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public struct FixedFilter
```

## 字段

| 字段 | 类型 | 大小 | 默认值 | 说明 |
|------|------|------|--------|------|
| `CategoryBits` | `uint` | 4B | `0x0001u` | 该形状所属的碰撞类别位。支持 32 个碰撞层 |
| `MaskBits` | `uint` | 4B | `uint.MaxValue` | 该形状可以与哪些类别碰撞的掩码位 |
| `GroupIndex` | `short` | 2B | `0` | 碰撞组索引。优先级高于 category/mask |

### 位宽选择理由

| 字段 | 旧类型 | 新类型 | 节省 | 理由 |
|------|--------|--------|------|------|
| `CategoryBits` | `ulong` (8B) | `uint` (4B) | 4B | Box2D 原版用 16-bit, 32 层对 2D 游戏绑绑有余 |
| `MaskBits` | `ulong` (8B) | `uint` (4B) | 4B | 与 CategoryBits 对齐 |
| `GroupIndex` | `int` (4B) | `short` (2B) | 2B | [-32768, 32767] 远超实际组号需求 |
| **总计** | **20B** | **10B** | **10B/shape** | 10K shapes 节省 100 KB |

### GroupIndex 规则

- `0`: 使用 category/mask 规则
- `> 0`: 相同正组号的形状 **始终碰撞** (忽略 category/mask)
- `< 0`: 相同负组号的形状 **永不碰撞** (忽略 category/mask)
- 不同组号: 回退到 category/mask 规则

## 静态方法

### `Default()`

```csharp
/// <summary>
/// 创建默认过滤器。
/// category=0x0001 (第 0 层), mask=all (与所有层碰撞), group=0 (无组)。
/// </summary>
public static FixedFilter Default()
```

### `Create(uint category, uint mask)`

```csharp
/// <summary>
/// 创建指定 category 和 mask 的过滤器 (group=0)。
/// 常用场景: 分配碰撞层但不使用 GroupIndex。
/// </summary>
/// <param name="category">该形状的碰撞类别位 (32-bit)</param>
/// <param name="mask">该形状允许碰撞的类别掩码位 (32-bit)</param>
public static FixedFilter Create(uint category, uint mask)
```

### `Create(uint category, uint mask, short groupIndex)`

```csharp
/// <summary>
/// 创建完整过滤器。
/// </summary>
/// <param name="category">碰撞类别位 (32-bit)</param>
/// <param name="mask">碰撞掩码位 (32-bit)</param>
/// <param name="groupIndex">碰撞组索引 (0=无组, 正=强制碰撞, 负=强制不碰撞)</param>
public static FixedFilter Create(uint category, uint mask, short groupIndex)
```

## 在 Shape Archetype (ShapeFilter 组件) 中的 SoA 存储

FixedFilter 不以 AoS 形式存储, 而是拆分为 3 个独立 SoA 数组, 各 Job 仅访问所需字段:

```csharp
// Shape Archetype Chunk 内部 (ShapeFilter 组件 SoA)
public uint*  FilterCategory;   // [Capacity] BroadPhase 热路径需要
public uint*  FilterMask;       // [Capacity] BroadPhase 热路径需要
public short* FilterGroup;      // [Capacity] NarrowPhase 冷路径需要
```

**性能理由**: BroadPhase OverlapTestJob 仅需 CategoryBits 和 MaskBits (连续读取 8B/shape, 相比旧版 16B 减半), 不读取 GroupIndex。SoA 拆分避免加载不需要的字段, 并保持 SIMD 对齐。

### TransientAABBBuffer 中的 Filter 字段

BroadPhase gather 阶段将 Filter 数据复制到 TransientAABBBuffer:

```csharp
// TransientAABBBuffer 内部
public uint* CategoryBits;   // [TotalSlots] 从 Shape Archetype ShapeFilter gather
public uint* MaskBits;       // [TotalSlots] 从 Shape Archetype ShapeFilter gather
```

每 Shape Filter 带宽: 8B (相比旧版 16B, BroadPhase 带宽减少 50%)。

## 使用场景

| 场景 | category | mask | group |
|------|----------|------|-------|
| 玩家 vs 敌人 | Player: 0x01, Enemy: 0x02 | Player: 0x02, Enemy: 0x01 | 0 |
| 子弹穿透友方 | Bullet: 0x04 | ~0x01u (不碰撞第 0 层) | 0 |
| 强制碰撞对 | 任意 | 任意 | group=1 (正) |
| 永不碰撞对 | 任意 | 任意 | group=-1 (负) |
