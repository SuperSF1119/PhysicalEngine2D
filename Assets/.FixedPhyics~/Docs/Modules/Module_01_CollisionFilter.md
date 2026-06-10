# Module 01: 碰撞层过滤 (CollisionFilter)

> 依赖模块: 无 (基础设施)  
> 被依赖: M02 (PolygonCollision), M08 (Sensor), WorldQuery  
> 复用源码: `FixedBox2DV3/Collision/Geometry/Geometry.cs` — `Filter` struct  
> 贡献 Infrastructure: [ShapeStore](Infrastructure/ShapeStore.md) ShapeBP_N 组件 (Filter 字段: CategoryBits/MaskBits/GroupIndex/Flags) + ShapeMat_N 组件 (Material SoA), [PhysicsWorld](Infrastructure/PhysicsWorld.md) 回调注册

---

## 1. 模块职责

提供碰撞过滤基础设施：决定哪些 Shape 对可以碰撞/查询。覆盖 Box2D v3 的全部过滤能力：

- 32-bit Category/Mask 位掩码过滤 (支持 32 碰撞层, 较 Box2D 原版 64-bit 缩减, 节省 10B/shape)
- GroupIndex 三级优先级 (正组=强制碰撞, 负组=强制不碰撞, 0=回退到 category/mask)
- 自定义过滤回调 (Burst 兼容函数指针)
- 表面材质混合 (摩擦/恢复系数/滚动阻力/传送带速度)
- 世界查询过滤 (RayCast/Overlap 的简化 QueryFilter)

---

## 2. 性能设计原则

- **BroadPhase 热路径零分支**: 仅用 category/mask (2 AND + 2 CMP), 内联到 PairFindingJob SIMD 循环
- **GroupIndex 延迟到冷路径**: NarrowPhase 入口检查, 仅候选对数量级 (远小于 slot 总数)
- **自定义回调零开销 (未注册时)**: 函数指针判空跳过, 不影响默认路径
- **Per-Cell BVH + 即时 Gather**: FatAABBComputeJob (Body+Shape Archetype Chunk SoA 线性遍历) 从 PhysTransform + Companion ShapeBP/ShapeCold 计算 FatAABB → PerCellRequestBuffers; PairFindingJob.EnsureGathered 时从 Companion ShapeBP 读取 category/mask 到 CellNarrowBuffer (L1 驻留)
- **SoA 布局**: Filter 和 Material 数据分字段存储, 各 Job 只访问所需数组

---

## 3. 类设计文档

- [FixedFilter](M01/FixedFilter.md) — 碰撞过滤器值类型 (逻辑10B/物理12B)
- [FixedQueryFilter](M01/FixedQueryFilter.md) — 世界查询精简过滤器 (16B)
- [SurfaceMaterial](M01/SurfaceMaterial.md) — 表面材质 (40B)
- [CollisionFilterFunc](M01/CollisionFilterFunc.md) — 4个过滤判定静态函数
- [FrictionRestitutionMix](M01/FrictionRestitutionMix.md) — 4个材质混合静态函数

---

## 4. 类之间的关系

### 4.1 所属关系 (逻辑成员 vs 物理存储)

```
Shape (Body Entity 上的 Slot N 组件, 详见 ShapeStore.md)
    ├── has-a FixedFilter       ← 逻辑成员: 每个 Shape Slot 有一个 Filter
    │     物理存储: Body Entity 的 ShapeBP_N 组件, SoA 字段:
    │       ShapeBP_N.CategoryBits[row]  (uint, 32 层)
    │       ShapeBP_N.MaskBits[row]      (uint, 32 层)
    │       ShapeBP_N.GroupIndex[row]    (short)
    │       ShapeBP_N.Flags[row]         (byte, 含 IsSensor/EnableContacts 等)
    │
    └── has-a SurfaceMaterial   ← 逻辑成员: 每个 Shape Slot 有一个 Material
          物理存储: Body Entity 的 ShapeMat_N 组件, SoA 拆分为 5 个独立数组:
            ShapeMat_N.Friction[row]         (long/FP)
            ShapeMat_N.Restitution[row]      (long/FP)
            ShapeMat_N.RollingResistance[row] (long/FP)
            ShapeMat_N.TangentSpeed[row]     (long/FP)
            ShapeMat_N.UserId[row]           (ulong)

ContactSim (M03 定义, 约束求解用)
    ├── 包含混合后的 Friction       (FP) ← 由 FrictionRestitutionMix.MixFriction 写入
    ├── 包含混合后的 Restitution    (FP) ← 由 FrictionRestitutionMix.MixRestitution 写入
    ├── 包含混合后的 RollingRes     (FP) ← 由 FrictionRestitutionMix.MixRollingResistance 写入
    └── 包含混合后的 TangentSpeed   (FP) ← 由 FrictionRestitutionMix.MixTangentSpeed 写入

CellNarrowBuffer (per-Cell L1 驻留缓冲, PairFindingJob.EnsureGathered 时填充)
    ├── has-copy CategoryBits[slot]  ← 从 Companion ShapeBP.CategoryBits gather (uint)
    └── has-copy MaskBits[slot]      ← 从 Companion ShapeBP.MaskBits gather (uint)

PhysicsWorld (全局单例)
    ├── has-a CustomFilterCallback       (FunctionPointer) ← 用户可选注册
    ├── has-a FrictionCallback           (FunctionPointer) ← 用户可选注册
    └── has-a RestitutionCallback        (FunctionPointer) ← 用户可选注册
```

### 4.2 派生关系

```
FixedQueryFilter 是 FixedFilter 的子集:
    FixedFilter (CategoryBits + MaskBits + GroupIndex) → 丢弃 GroupIndex → FixedQueryFilter (CategoryBits + MaskBits)
    构造方式: FixedQueryFilter.FromFilter(in FixedFilter)
```

### 4.3 数据流与调用关系

```
FixedFilter (数据)
    └─ BroadPhase Phase B 时 category/mask 被 gather 到 CellNarrowBuffer (per-Cell L1 缓存)
    └─ 被 CollisionFilterFunc.ShouldCollideFast/Full 读取和判定

FixedQueryFilter (数据)
    └─ 被 CollisionFilterFunc.ShouldQueryHit 读取和判定
    └─ 用于 WorldQuery API (RayCast/OverlapAABB/ShapeCast)

SurfaceMaterial (数据)
    └─ 被 FrictionRestitutionMix.MixXxx 读取和混合
    └─ 混合结果写入 ContactSim 的对应字段

CollisionFilterFunc (无状态逻辑)
    ├─ ShouldCollideFast: 读 CellNarrowBuffer.CategoryBits/MaskBits (BroadPhase Phase B PairFinding 热路径)
    ├─ ShouldCollideFull: 读 CellNarrowBuffer.Filter 全部 3 字段 (NarrowPhase, L1 缓存)
    ├─ ShouldQueryHit: 读 FixedQueryFilter + Companion ShapeBP Filter (WorldQuery)
    └─ ShouldCollideConnected: 读 BodyCold.NoCollideBodyIds int4 (M05 维护, NarrowPhase)

FrictionRestitutionMix (无状态逻辑)
    └─ MixFriction/Restitution/RollingRes/TangentSpeed: 读两个 SurfaceMaterial → 写 ContactSim
    └─ 可被 PhysicsWorld 上注册的 FunctionPointer 回调替代
```

---

## 5. 使用说明

### 5.1 创建带碰撞层的 Shape

```csharp
// 创建 Shape 时指定 Filter 和 Material
var filter = FixedFilter.Create(
    category: 0x0002,         // 敌人层
    mask: 0x0001 | 0x0004     // 可与玩家层和子弹层碰撞
);
var material = SurfaceMaterial.Default();
material.Friction = FP.FromFloat(0.3f);
material.Restitution = FP.FromFloat(0.5f);

// 通过 PhysicsWorld.SetFilter/SetMaterial 写入 (Filter → ShapeBP_N, Material → ShapeMat_N 直接写入, 无 Archetype 迁移)
world.SetFilter(shapeHandle, in filter);
world.SetMaterial(shapeHandle, in material);
```

### 5.2 运行时动态修改碰撞层

```csharp
// 例: 角色变为无敌状态, 不与敌人碰撞
var filter = shapeStore.GetFilter(playerShapeIndex);
filter.MaskBits &= ~ENEMY_CATEGORY;  // 清除敌人层
shapeStore.SetFilter(playerShapeIndex, in filter);
// 下一帧 BroadPhase Phase B PairFindingJob.EnsureGathered 自动读取新的 filter 数据
```

### 5.3 发起带过滤的世界查询

```csharp
// 射线检测只命中敌人
var queryFilter = FixedQueryFilter.Create(
    category: 0x0001,   // 查询者类别
    mask: ENEMY_CATEGORY // 只命中敌人
);
world.RayCast(origin, direction, maxDistance, queryFilter, out hitResult);
```

### 5.4 注册自定义混合回调

```csharp
// 注册自定义摩擦混合 (需要 Burst 兼容的静态方法)
world.SetFrictionCallback(
    BurstCompiler.CompileFunctionPointer<FrictionMixDelegate>(MyFrictionMix));

[BurstCompile, AOT.MonoPInvokeCallback(typeof(FrictionMixDelegate))]
static long MyFrictionMix(long frictionRawA, ulong matIdA, long frictionRawB, ulong matIdB)
{
    // 冰面 (matId=1) 与任何材质 → 极低摩擦
    if (matIdA == 1 || matIdB == 1)
        return FP.FromFloat(0.02f).RawValue;
    // 默认: 几何平均
    return FMath.Sqrt(FP.FromRaw(frictionRawA) * FP.FromRaw(frictionRawB)).RawValue;
}
```

---

## 6. 注意事项

### 6.1 BroadPhase 与 NarrowPhase 的两级过滤

过滤被拆分为两级以平衡性能和功能：

- **BroadPhase Phase B (ShouldCollideFast)**: 仅 category/mask, 无分支, SIMD 友好。在 PairFindingJob 的 per-Cell 双树遍历中执行。GroupIndex 不在此处检查 — 代价是少量本应被 GroupIndex 过滤的候选对会泄漏到 NarrowPhase。
- **NarrowPhase (ShouldCollideFull)**: 完整检查 (category/mask + GroupIndex)。仅在候选对上执行, 数量远小于 slot 总数。

这意味着: 如果两个形状有相同的负 GroupIndex (永不碰撞), 它们的 category/mask 仍可能通过 BroadPhase, 但会在 NarrowPhase 入口被拦截。这是一个有意的性能权衡 — GroupIndex 使用频率远低于 category/mask, 不值得为此在热路径增加分支。

### 6.2 Filter 数据一致性

当运行时修改 Shape 的 Filter 时 (`PhysicsWorld.SetFilter` → Companion Chunk ShapeBP 直接写入, 无 Archetype 迁移), 变更在 **下一帧** 的 BroadPhase Phase B EnsureGathered 阶段生效。当前帧的 CellNarrowBuffer 仍持有旧数据。这是 "一帧延迟" 设计, 避免了 gather 后修改数据导致的竞态。

### 6.3 自定义回调的性能影响

自定义过滤回调 (`CustomFilterCallback`) 仅对设置了 `EnableCustomFiltering` 标志的 Shape 调用。如果没有任何 Shape 启用此标志, 回调永远不会被执行。如果大量 Shape 启用自定义过滤, 注意回调是逐对串行调用的, 可能成为瓶颈。

### 6.4 SurfaceMaterial 与 ContactSim 的关系

材质混合在 NarrowPhase 创建/更新 Contact 时执行, 结果缓存在 ContactSim 中。如果运行时修改了 Shape 的 Material, 已存在的 Contact 不会自动更新 — 需要在下一次 NarrowPhase 更新该 Contact 时才会重新混合。

---

## 7. 管线集成点

```
#01 BroadPhaseSystem (per-Cell BVH 方案, 详见 M02/BroadPhaseJobs.md)
    Pre-A: FatAABBComputeJob (per-Archetype-Chunk, SoA 线性, 多 Archetype Query):
        从 Companion ShapeBP 读 Filter (CategoryBits/MaskBits) + LocalAABB,
        从 ShapeCold 读 FatAABB, 从 PhysTransform 即时 Q16 量化
        → PerCellRequestBuffers (per-Cell 请求)
    Phase A: CellBVHUpdateJob (per-Cell 并行): BVH insert/move/remove
    Phase B: PairFindingJob (per-Cell 并行):
        DD/DS 双树遍历, EnsureGathered 时从 Companion ShapeBP gather category/mask → CellNarrowBuffer
        内联 CollisionFilterFunc.ShouldCollideFast() → 过滤后写 TransientNarrowPhaseBuffers

#02 NarrowPhaseSystem (入口, 碰撞计算之前)
    步骤 1: CollisionFilterFunc.ShouldCollideFull()     → GroupIndex 三级检查 (从 CellNarrowBuffer 读)
    步骤 2: CollisionFilterFunc.ShouldCollideConnected() → Joint 连接体检查 (M05)
    步骤 3: PhysicsWorld.CustomFilterCallback            → 用户自定义 (仅标记的 shape)
    步骤 4: FrictionRestitutionMix.MixFriction/etc.      → 材质混合写入 ContactSim

#11 BVHRefitSystem
    更新 per-Cell DynamicTree FatAABB (供 WorldQuery DDA + per-Cell BVH 遍历过滤)

WorldQuery (帧间查询, DDA + per-Cell BVH)
    遍历回调中: CollisionFilterFunc.ShouldQueryHit()
```

---

## 8. 性能分析

| 指标 | 值 |
|------|-----|
| BroadPhase 每对过滤成本 | ~5 cycles (2 AND + 2 CMP + 1 AND, 内联无分支, 在 PairFindingJob 中) |
| CellNarrowBuffer 内存增量 | +8B/unique shape per cell (uint cat + uint mask, L1 驻留) |
| NarrowPhase GroupIndex 检查 | 1 branch/候选对 (候选数 << slot 总数) |
| 自定义回调开销 | FunctionPointer 调用, 仅 EnableCustomFiltering 的 shape 触发 |
| Shape Archetype ShapeFilter SoA (10K shapes) | 10K x 12B = 120 KB |
| Shape Archetype ShapeSurface SoA (10K shapes) | 10K x 40B = 400 KB |
| 总增量 vs 无过滤 | <1% 帧时间 (过滤避免的无效碰撞计算远超其自身成本) |

---

## 9. 目标文件清单

### M01 自有文件

| 文件 | 内容 |
|------|------|
| `Collision/CollisionFilter.cs` | `FixedFilter` + `FixedQueryFilter` + `CollisionFilterFunc` + `FrictionRestitutionMix` + 委托类型 |
| `Geometry/ShapeGeometry.cs` (partial) | `SurfaceMaterial` struct |

### M01 向 Infrastructure 贡献的字段

| Infrastructure 文件 | M01 贡献 | 详细设计 |
|---------------------|---------|---------|
| `Components/ShapeComponents.cs` | ShapeBP_N 组件中的 Filter 字段 (CategoryBits/MaskBits/GroupIndex/Flags) + ShapeMat_N 组件 (5字段 直接写入) | [ShapeStore.md](Infrastructure/ShapeStore.md) |
| `BroadPhase/TransientNarrowPhaseBuffer.cs` | CellNarrowBuffer 中 CategoryBits + MaskBits (per-Cell L1 gather 缓存) | (M02 BroadPhase/NarrowPhase 设计中定义) |
| `Core/PhysicsWorld.cs` | CustomFilterCallback + FrictionCallback + RestitutionCallback + Set 方法 | [PhysicsWorld.md](Infrastructure/PhysicsWorld.md) |
