# CCDJob

## 开头综述

- 类型: `struct`
- 命名空间: `CustomECS.Physics`
- 说明: 管线步骤 #10 CCD IJob。链式消费 scatterHandle, 避免额外 Complete 同步点。 收集 bullet/fast body → 逐 bullet 处理: [Sweep](Sweep.md) → BVH 查询 → TOI → 回退。 单线程 IJob: bullet 之间可能共享候选 body, 顺序处理保证确定性。 CCD 回退后对 ChunkRefitDirtyFlags 全量置脏 (低频事件, 代价可接受)。
- 源码位置:
  - [Systems/CCDSystem.cs:800](../Systems/CCDSystem.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `EntityStore` | EntityStore* | 非托管指针字段，需由创建和释放逻辑维护生命周期。 |
| `Archetypes` | Archetype* | [PhysicsWorld](PhysicsWorld.md) 指针 (访问 BroadPhase/EntityStore/BodyCold/RefitDirtyFlags 等) |
| `EntityToSim` | int* | [PhysicsWorld](PhysicsWorld.md) 指针 (访问 BroadPhase/EntityStore/BodyCold/RefitDirtyFlags 等) |
| `LocalCenterX` | long* | [PhysicsWorld](PhysicsWorld.md) 指针 (访问 BroadPhase/EntityStore/BodyCold/RefitDirtyFlags 等) |
| `LocalCenterY` | long* | [PhysicsWorld](PhysicsWorld.md) 指针 (访问 BroadPhase/EntityStore/BodyCold/RefitDirtyFlags 等) |
| `BroadPhase` | [PerCellBVHArray](PerCellBVHArray.md)* | [PhysicsWorld](PhysicsWorld.md) 指针 (访问 BroadPhase/EntityStore/BodyCold/RefitDirtyFlags 等) |
| `GatherLookup` | [GatherLookup](GatherLookup.md)* | [PhysicsWorld](PhysicsWorld.md) 指针 (访问 BroadPhase/EntityStore/BodyCold/RefitDirtyFlags 等) |
| `DirtyFlags` | int* | [PhysicsWorld](PhysicsWorld.md) 指针 (访问 BroadPhase/EntityStore/BodyCold/RefitDirtyFlags 等) |
| `DirtyFlagCount` | int | [PhysicsWorld](PhysicsWorld.md) 指针 (访问 BroadPhase/EntityStore/BodyCold/RefitDirtyFlags 等) |
| `FatAABBMargin` | [FP](FP.md) | [PhysicsWorld](PhysicsWorld.md) 指针 (访问 BroadPhase/EntityStore/BodyCold/RefitDirtyFlags 等) |
| `BodySimBlockPtr` | SideStoreBlock* | 非托管指针字段，需由创建和释放逻辑维护生命周期。 |
| `SimCount` | int | BodySimBlock SideStoreBlock 指针 (构建 [BodySimSoA](BodySimSoA.md) 视图, 读取帧起始变换) |

### 方法参数总览

| 方法 | 参数 | 类型 | 注解 |
|---|---|---|---|
| [Execute](#execute) | 无 | 无 | 无 |

### 内部引用

[BodySimSoA](BodySimSoA.md), [FP](FP.md), [GatherLookup](GatherLookup.md), [PerCellBVHArray](PerCellBVHArray.md), [PhysicsWorld](PhysicsWorld.md), [Sweep](Sweep.md)

## Execute

有效 body 数 (不含哨兵), 从 [PhysicsWorld](PhysicsWorld.md).SolverBodyCount 获取

- 签名:

```csharp
public void Execute()
```

- 源码位置: [Systems/CCDSystem.cs:819](../Systems/CCDSystem.cs)
- 返回值: 无返回值

### 入参

无

### 伪代码

1. 更新 `BodySimSoA bodySims`.
2. 更新 `bodySims.Count`.
3. 更新 `int bulletCount`.
4. 更新 `int* bulletSimIndices`.
5. 调用 `CCDSystem.CollectBulletBodies(...)`.
6. 如果满足 `bulletCount == 0`，进入条件分支。
7. 返回 `void`.
8. 更新 `bool anyRollback`.
9. 循环处理 `for (int i = 0; i < bulletCount; i++)`.
10. 更新 `int simIdx`.
11. 更新 `int entityIdx`.
12. 如果满足 `entityIdx <= 0`，进入条件分支。
13. 调用 `CCDSystem.ProcessSingleBullet(...)`.
14. 执行 `EntityStore, Archetypes, EntityToSim, BroadPhase, GatherLookup, FatAABBMargin,`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[BodySimSoA](BodySimSoA.md), [CCDSystem](CCDSystem.md), [GatherLookup](GatherLookup.md)
