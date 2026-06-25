# PhysicsProfile

## 开头综述

- 类型: `struct`
- 命名空间: `CustomECS.Physics`
- 说明: 物理引擎单帧性能统计。对齐 Box2D v3 b2Profile。 每帧 Step 开始前 Reset, 各 System 累积计时, Step 完成后由用户读取。 功能: 性能统计容器 — [PhysicsSystemGroup](PhysicsSystemGroup.md) #01-#14 各阶段耗时和计数
- 源码位置:
  - [Core/PhysicsProfile.cs:19](../Core/PhysicsProfile.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `BroadPhaseTime` | float | 数据成员，供类型方法读取或更新。 |
| `NarrowPhaseTime` | float | #01 BroadPhase 总耗时 (μs), 含 Pre-A + Phase A + Post-A + Phase B + Overflow Retry |
| `IslandTime` | float | #02 NarrowPhase 总耗时 (μs), 含 per-Cell 碰撞检测 |
| `GatherTime` | float | #03 [IslandSystem](IslandSystem.md) 总耗时 (μs), 含 MergeAwakeIslands + SplitDirtyIslands |
| `ConstraintPrepareTime` | float | #04 GatherSystem 耗时 (μs) |
| `SolverTime` | float | #05 ConstraintPrepare 耗时 (μs), 含图着色 + 约束构建 |
| `RestitutionTime` | float | #06 TGS SolverSystem 总耗时 (μs), 含全部子步 |
| `StoreImpulsesTime` | float | #07 RestitutionSystem 耗时 (μs) |
| `FinalizePositionsTime` | float | #08 StoreImpulses 耗时 (μs) |
| `CCDTime` | float | #09 FinalizePositions 耗时 (μs) |
| `BVHRefitTime` | float | #10 [CCDSystem](CCDSystem.md) 耗时 (μs) |
| `SleepIslandTime` | float | #11 BVHRefit 耗时 (μs) |
| `EventCollectionTime` | float | #12 SleepIsland 耗时 (μs) |
| `BodyMoveCollectionTime` | float | #13 EventCollection 耗时 (μs) |
| `AwakeBodyCount` | int | #14 BodyMoveCollection 耗时 (μs) |
| `AwakeIslandCount` | int | 当前帧活跃 Body 总数 |
| `AwakeContactCount` | int | 当前帧活跃 [Island](Island.md) 总数 |
| `AwakeJointCount` | int | 当前帧活跃接触 (Contact) 总数 |
| `BroadPhasePairCount` | int | 当前帧活跃关节 (Joint) 总数 |
| `NarrowPhaseContactCount` | int | 当前帧 BroadPhase 候选碰撞对数 |
| `BroadPhaseOverflowRetryCount` | int | 当前帧 NarrowPhase 实际碰撞对数 |
| `CCDTOICount` | int | 当前帧 BroadPhase 溢出重试次数 (0 = 无溢出) |

### 方法参数总览

| 方法 | 参数 | 类型 | 注解 |
|---|---|---|---|
| [Reset](#reset) | 无 | 无 | 无 |

### 内部引用

[CCDSystem](CCDSystem.md), [Island](Island.md), [IslandSystem](IslandSystem.md), [PhysicsSystemGroup](PhysicsSystemGroup.md)

## Reset

当前帧 CCD TOI 计算次数

- 签名:

```csharp
public void Reset()
```

- 源码位置: [Core/PhysicsProfile.cs:70](../Core/PhysicsProfile.cs)
- 返回值: 无返回值

### 入参

无

### 伪代码

1. 更新 `this`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
