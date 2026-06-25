# BVHRefitSystem

## 开头综述

- 类型: `class`
- 命名空间: `CustomECS.Physics`
- 说明: BVHRefit 调度器。Post-Solver BVH proxy 膨胀刷新 (Step #11)。 Phase R1 ([EnlargeCheckJob](EnlargeCheckJob.md)): per-Chunk SIMD FatAABB 包含检测 → [EnlargeRequestBuffer](EnlargeRequestBuffer.md)。 Phase R2 ([BVHEnlargeJob](BVHEnlargeJob.md)): 全 Cell 范围调度 + early-exit, DynamicTree.MoveProxy。 纯 JobHandle 链式: dependency → R1 (per-slot 链式) → R2 (cellCount 调度)。 内部 0 Complete(), 不截断 #10 CCD → #11 BVHRefit → #12 Sleep 的 JobHandle 链。 BuildEnlargeDirtyCellListJob [已消除]: R2 改用 cellCount 调度 + early-exit, 无需读 DirtyCellCount, 不需要中间 Complete()。 ChunkRefitDirtyFlags 由 Scatter (#09) / CCD (#10) 设置; 未实现时 flag=0, Phase R1 跳过所有 Chunk — 无 Solver 位移则无需膨胀, 正确行为。 entries 释放: R1 entries 使用 Allocator.TempJob, 缓存到 [PhysicsWorld](PhysicsWorld.md).RefitSlotEntries[4], Complete()② 后由 ReleaseRefitEntries 立即释放并清 null。
- 源码位置:
  - [Systems/BVHRefitSystem.cs:28](../Systems/BVHRefitSystem.cs)

### 字段与属性概览

未检测到显式字段或属性。

### 方法参数总览

| 方法 | 参数 | 类型 | 注解 |
|---|---|---|---|
| [Execute](#execute) | `world` | [PhysicsWorld](PhysicsWorld.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [Execute](#execute) | `dependency` | JobHandle | 调用方传入的业务参数。 |
| [ScheduleR1R2](#scheduler1r2) | `world` | [PhysicsWorld](PhysicsWorld.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [ScheduleR1R2](#scheduler1r2) | `dependency` | JobHandle | 调用方传入的业务参数。 |
| [ScheduleR1R2](#scheduler1r2) | `forceRefit` | bool | 调用方传入的业务参数。 |
| [SchedulePhaseR1](#schedulephaser1) | `world` | [PhysicsWorld](PhysicsWorld.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [SchedulePhaseR1](#schedulephaser1) | `dependency` | JobHandle | 调用方传入的业务参数。 |
| [SchedulePhaseR1](#schedulephaser1) | `forceRefit` | bool | 调用方传入的业务参数。 |

### 内部引用

[BVHEnlargeJob](BVHEnlargeJob.md), [EnlargeCheckJob](EnlargeCheckJob.md), [EnlargeRequestBuffer](EnlargeRequestBuffer.md), [PhysicsWorld](PhysicsWorld.md)

## Execute

- 签名:

```csharp
public static JobHandle Execute(ref PhysicsWorld world, JobHandle dependency)
```

- 源码位置: [Systems/BVHRefitSystem.cs:29](../Systems/BVHRefitSystem.cs)
- 返回值: `JobHandle`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `world` | ref [PhysicsWorld](PhysicsWorld.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| `dependency` | JobHandle | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `int cellCount`.
2. 如果满足 `cellCount == 0`，进入条件分支。
3. 调用 `world.EnlargeBuffer.ResetAll(...)`.
4. 返回 `ScheduleR1R2(ref world, dependency, forceRefit: false)`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[PhysicsWorld](PhysicsWorld.md)

## ScheduleR1R2

- 签名:

```csharp
internal static JobHandle ScheduleR1R2(ref PhysicsWorld world, JobHandle dependency, bool forceRefit)
```

- 源码位置: [Systems/BVHRefitSystem.cs:49](../Systems/BVHRefitSystem.cs)
- 返回值: `JobHandle`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `world` | ref [PhysicsWorld](PhysicsWorld.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| `dependency` | JobHandle | 调用方传入的业务参数。 |
| `forceRefit` | bool | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `int cellCount`.
2. 更新 `JobHandle r1Handle`.
3. 更新 `var enlargeJob`.
4. 更新 `DynamicTrees`.
5. 更新 `EnlargeBuffer`.
6. 返回 `enlargeJob.Schedule(cellCount, 1, r1Handle)`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[BVHEnlargeJob](BVHEnlargeJob.md), [EnlargeCheckJob](EnlargeCheckJob.md), [EnlargeRequestBuffer](EnlargeRequestBuffer.md), [PhysicsWorld](PhysicsWorld.md)

## SchedulePhaseR1

- 签名:

```csharp
static JobHandle SchedulePhaseR1(ref PhysicsWorld world, JobHandle dependency, bool forceRefit)
```

- 源码位置: [Systems/BVHRefitSystem.cs:75](../Systems/BVHRefitSystem.cs)
- 返回值: `JobHandle`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `world` | ref [PhysicsWorld](PhysicsWorld.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| `dependency` | JobHandle | 调用方传入的业务参数。 |
| `forceRefit` | bool | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `int archCount`.
2. 如果满足 `archCount == 0`，进入条件分支。
3. 更新 `int xfBitIndex`.
4. 更新 `ref var settings`.
5. 更新 `int fatMarginQ16`.
6. 更新 `int* archChunkBase`.
7. 更新 `int globalOffset`.
8. 循环处理 `for (int ai = 0; ai < archCount; ai++)`.
9. 更新 `Archetype* arch`.
10. 更新 `bool participates`.
11. 更新 `archChunkBase[ai]`.
12. 如果满足 `participates`，进入条件分支。
13. 更新 `globalOffset +`.
14. 循环处理 `for (int i = 0; i < 4; i++)`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[CellTrackerStore](CellTrackerStore.md), [EnlargeCheckJob](EnlargeCheckJob.md), [EnlargeRequestBuffer](EnlargeRequestBuffer.md), [GatherLookup](GatherLookup.md), [PhysicsWorld](PhysicsWorld.md), [RefitChunkEntry](RefitChunkEntry.md)
