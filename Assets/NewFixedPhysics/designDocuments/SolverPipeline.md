# SolverPipeline

## 开头综述

- 类型: `class`
- 命名空间: `CustomECS.Physics`
- 说明: 求解管线 (#04-#09, 全链式 0 Complete)。 [PhysicsSystemGroup](PhysicsSystemGroup.md).md §3 求解阶段。 JobHandle 链: ClearJob → SortJob → [GatherFromChainJob](GatherFromChainJob.md) → [ConstraintPrepareJob](ConstraintPrepareJob.md)(IJob) → [IslandBatchSolverJob](IslandBatchSolverJob.md)(IJobParallelFor) → [ScatterFinalizeJob](ScatterFinalizeJob.md)(IJobParallelFor)。 返回 scatterHandle (不在内部 Complete): Zone C 从此句柄链式延续。 统一 fused 路径: 所有 awake island 走 [IslandBatchSolverJob](IslandBatchSolverJob.md), batchSize = 1。 主线程无需读 GraphPtr/SolveData 做岛分类 — 调度参数全部在 Prepare 前已知。 #09 [ScatterFinalizeJob](ScatterFinalizeJob.md) (IJobParallelFor): SoA→ECS + ChunkRefitDirtyFlags 标记。
- 源码位置:
  - [Systems/SolverPipeline.cs:35](../Systems/SolverPipeline.cs)

### 字段与属性概览

未检测到显式字段或属性。

### 方法参数总览

| 方法 | 参数 | 类型 | 注解 |
|---|---|---|---|
| [Execute](#execute) | `world` | [PhysicsWorld](PhysicsWorld.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [ClearSpeedFlags](#clearspeedflags) | `world` | [PhysicsWorld](PhysicsWorld.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [ClearSpeedFlags](#clearspeedflags) | `dependency` | JobHandle | 调用方传入的业务参数。 |
| [GatherFromIslandBodyLists](#gatherfromislandbodylists) | `world` | [PhysicsWorld](PhysicsWorld.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [GatherFromIslandBodyLists](#gatherfromislandbodylists) | `islandStore` | [IslandStore](IslandStore.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [GatherFromIslandBodyLists](#gatherfromislandbodylists) | `islands` | [Island](Island.md)* | 调用方传入的业务参数。 |
| [GatherFromIslandBodyLists](#gatherfromislandbodylists) | `awakeIds` | int* | 调用方传入的业务参数。 |
| [GatherFromIslandBodyLists](#gatherfromislandbodylists) | `awakeIslandCount` | int | 数量、容量或边界参数。 |
| [GatherFromIslandBodyLists](#gatherfromislandbodylists) | `islandToSimStart` | int* | 调用方传入的业务参数。 |
| [GatherFromIslandBodyLists](#gatherfromislandbodylists) | `bodyStates` | [BodyStateSoA](BodyStateSoA.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [GatherFromIslandBodyLists](#gatherfromislandbodylists) | `bodySims` | [BodySimSoA](BodySimSoA.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [ScheduleBodyStateDiagnosticJob](#schedulebodystatediagnosticjob) | `bodyStates` | [BodyStateSoA](BodyStateSoA.md) | 调用方传入的业务参数。 |
| [ScheduleBodyStateDiagnosticJob](#schedulebodystatediagnosticjob) | `bodySims` | [BodySimSoA](BodySimSoA.md) | 调用方传入的业务参数。 |
| [ScheduleBodyStateDiagnosticJob](#schedulebodystatediagnosticjob) | `diagnostics` | [BodyStateDiagnosticBuffer](BodyStateDiagnosticBuffer.md)* | 调用方传入的业务参数。 |
| [ScheduleBodyStateDiagnosticJob](#schedulebodystatediagnosticjob) | `stage` | int | 调用方传入的业务参数。 |
| [ScheduleBodyStateDiagnosticJob](#schedulebodystatediagnosticjob) | `subStep` | int | 调用方传入的业务参数。 |
| [ScheduleBodyStateDiagnosticJob](#schedulebodystatediagnosticjob) | `totalBodyCount` | int | 数量、容量或边界参数。 |
| [ScheduleBodyStateDiagnosticJob](#schedulebodystatediagnosticjob) | `maxVelocityAbsRaw` | long | 数量、容量或边界参数。 |
| [ScheduleBodyStateDiagnosticJob](#schedulebodystatediagnosticjob) | `maxAngularVelocityAbsRaw` | long | 数量、容量或边界参数。 |
| [ScheduleBodyStateDiagnosticJob](#schedulebodystatediagnosticjob) | `maxDeltaPositionAbsRaw` | long | 数量、容量或边界参数。 |
| [ScheduleBodyStateDiagnosticJob](#schedulebodystatediagnosticjob) | `dependency` | JobHandle | 调用方传入的业务参数。 |
| [ScheduleScatterFinalizeJob](#schedulescatterfinalizejob) | `world` | [PhysicsWorld](PhysicsWorld.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [ScheduleScatterFinalizeJob](#schedulescatterfinalizejob) | `bodyStates` | [BodyStateSoA](BodyStateSoA.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [ScheduleScatterFinalizeJob](#schedulescatterfinalizejob) | `bodySims` | [BodySimSoA](BodySimSoA.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [ScheduleScatterFinalizeJob](#schedulescatterfinalizejob) | `totalBodyCount` | int | 数量、容量或边界参数。 |
| [ScheduleScatterFinalizeJob](#schedulescatterfinalizejob) | `dependency` | JobHandle | 调用方传入的业务参数。 |
| [ScheduleScatterFinalizeJob](#schedulescatterfinalizejob) | `scatterRotationDiagnostics` | [ScatterRotationDiagnosticBuffer](ScatterRotationDiagnosticBuffer.md)* | 调用方传入的业务参数。 |
| [ScheduleScatterFinalizeJob](#schedulescatterfinalizejob) | `outArchChunkBase` | int* | `out` 参数，方法会在返回前写入结果。 |
| [ScheduleAllIslandSolver](#scheduleallislandsolver) | `world` | [PhysicsWorld](PhysicsWorld.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [ScheduleAllIslandSolver](#scheduleallislandsolver) | `bodyStates` | [BodyStateSoA](BodyStateSoA.md) | 调用方传入的业务参数。 |
| [ScheduleAllIslandSolver](#scheduleallislandsolver) | `bodySims` | [BodySimSoA](BodySimSoA.md) | 调用方传入的业务参数。 |
| [ScheduleAllIslandSolver](#scheduleallislandsolver) | `solveDataArray` | [IslandSolveData](IslandSolveData.md)* | 调用方传入的业务参数。 |
| [ScheduleAllIslandSolver](#scheduleallislandsolver) | `awakeIslandCount` | int | 数量、容量或边界参数。 |
| [ScheduleAllIslandSolver](#scheduleallislandsolver) | `totalBodyCount` | int | 数量、容量或边界参数。 |
| [ScheduleAllIslandSolver](#scheduleallislandsolver) | `settings` | [PhysicsSettings](PhysicsSettings.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [ScheduleAllIslandSolver](#scheduleallislandsolver) | `h` | [FP](FP.md) | 调用方传入的业务参数。 |
| [ScheduleAllIslandSolver](#scheduleallislandsolver) | `invH` | [FP](FP.md) | 调用方传入的业务参数。 |
| [ScheduleAllIslandSolver](#scheduleallislandsolver) | `contactSoftness` | [Softness](Softness.md) | 调用方传入的业务参数。 |
| [ScheduleAllIslandSolver](#scheduleallislandsolver) | `staticSoftness` | [Softness](Softness.md) | 调用方传入的业务参数。 |
| [ScheduleAllIslandSolver](#scheduleallislandsolver) | `jointSoftness` | [Softness](Softness.md) | 调用方传入的业务参数。 |
| [ScheduleAllIslandSolver](#scheduleallislandsolver) | `maxLinVel` | long | 数量、容量或边界参数。 |
| [ScheduleAllIslandSolver](#scheduleallislandsolver) | `maxLinVelSq` | long | 数量、容量或边界参数。 |
| [ScheduleAllIslandSolver](#scheduleallislandsolver) | `maxAngVel` | long | 数量、容量或边界参数。 |
| [ScheduleAllIslandSolver](#scheduleallislandsolver) | `maxAngVelSq` | long | 数量、容量或边界参数。 |
| [ScheduleAllIslandSolver](#scheduleallislandsolver) | `diagnosticMaxVelocityAbsRaw` | long | 调用方传入的业务参数。 |
| [ScheduleAllIslandSolver](#scheduleallislandsolver) | `diagnosticMaxAngularVelocityAbsRaw` | long | 调用方传入的业务参数。 |
| [ScheduleAllIslandSolver](#scheduleallislandsolver) | `diagnosticMaxDeltaPositionAbsRaw` | long | 调用方传入的业务参数。 |
| [ScheduleAllIslandSolver](#scheduleallislandsolver) | `bodyStateDiagnostics` | [BodyStateDiagnosticBuffer](BodyStateDiagnosticBuffer.md)* | 调用方传入的业务参数。 |
| [ScheduleAllIslandSolver](#scheduleallislandsolver) | `dependency` | JobHandle | 调用方传入的业务参数。 |

### 内部引用

[BodySimSoA](BodySimSoA.md), [BodyStateDiagnosticBuffer](BodyStateDiagnosticBuffer.md), [BodyStateSoA](BodyStateSoA.md), [ConstraintPrepareJob](ConstraintPrepareJob.md), [FP](FP.md), [GatherFromChainJob](GatherFromChainJob.md), [Island](Island.md), [IslandBatchSolverJob](IslandBatchSolverJob.md), [IslandSolveData](IslandSolveData.md), [IslandStore](IslandStore.md), [PhysicsSettings](PhysicsSettings.md), [PhysicsSystemGroup](PhysicsSystemGroup.md), [PhysicsWorld](PhysicsWorld.md), [ScatterFinalizeJob](ScatterFinalizeJob.md), [ScatterRotationDiagnosticBuffer](ScatterRotationDiagnosticBuffer.md), [Softness](Softness.md)

## Execute

- 签名:

```csharp
public static JobHandle Execute(ref PhysicsWorld world)
```

- 源码位置: [Systems/SolverPipeline.cs:36](../Systems/SolverPipeline.cs)
- 返回值: `JobHandle`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `world` | ref [PhysicsWorld](PhysicsWorld.md) | `ref` 参数，方法会直接读写调用方传入的值。 |

### 伪代码

1. 更新 `ref IslandStore islandStore`.
2. 更新 `int awakeIslandCount`.
3. 如果满足 `awakeIslandCount == 0`，进入条件分支。
4. 更新 `world.SolverBodyCount`.
5. 返回 `default`.
6. 更新 `var clearJob`.
7. 更新 `EntityToSim`.
8. 更新 `MaxEntityCount`.
9. 更新 `JobHandle clearHandle`.
10. 更新 `int* awakeIds`.
11. 调用 `sizeof(...)`.
12. 更新 `Island* islands`.
13. 更新 `int totalBodyCount`.
14. 循环处理 `for (int i = 0; i < awakeIslandCount; i++)`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[BodyColdFields](BodyColdFields.md), [BodySimSoA](BodySimSoA.md), [BodyStateDiagnosticBuffer](BodyStateDiagnosticBuffer.md), [BodyStateDiagnosticRecorder](BodyStateDiagnosticRecorder.md), [BodyStateDiagnostics](BodyStateDiagnostics.md), [BodyStateSoA](BodyStateSoA.md), [ClearEntityToSimJob](ClearEntityToSimJob.md), [ConstraintPrepareJob](ConstraintPrepareJob.md), [ContactFields](ContactFields.md), [ContactStore](ContactStore.md), [FMath](FMath.md), [FP](FP.md), [GatherFromChainJob](GatherFromChainJob.md), [GatherLookup](GatherLookup.md), [Island](Island.md), [IslandBatchSolverJob](IslandBatchSolverJob.md), [IslandSortJob](IslandSortJob.md), [IslandStore](IslandStore.md), [JointStore](JointStore.md), [Manifold](Manifold.md), [PhysicsSettings](PhysicsSettings.md), [PhysicsWorld](PhysicsWorld.md), [ScatterFinalizeJob](ScatterFinalizeJob.md), [ScatterRotationDiagnosticBuffer](ScatterRotationDiagnosticBuffer.md), [Softness](Softness.md)

## ClearSpeedFlags

- 签名:

```csharp
public static JobHandle ClearSpeedFlags(ref PhysicsWorld world, JobHandle dependency)
```

- 源码位置: [Systems/SolverPipeline.cs:282](../Systems/SolverPipeline.cs)
- 返回值: `JobHandle`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `world` | ref [PhysicsWorld](PhysicsWorld.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| `dependency` | JobHandle | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `BodySimSoA bodySims`.
2. 更新 `int totalBodyCount`.
3. 如果满足 `totalBodyCount <= 0`，进入条件分支。
4. 更新 `var clearJob`.
5. 更新 `IsSpeedCapped`.
6. 返回 `clearJob.Schedule(totalBodyCount, 128, dependency)`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[BodySimSoA](BodySimSoA.md), [ClearSpeedFlagsJob](ClearSpeedFlagsJob.md), [PhysicsWorld](PhysicsWorld.md)

## GatherFromIslandBodyLists

- 签名:

```csharp
private static void GatherFromIslandBodyLists( ref PhysicsWorld world, ref IslandStore islandStore, Island* islands, int* awakeIds, int awakeIslandCount, int* islandToSimStart, ref BodyStateSoA bodyStates, ref BodySimSoA bodySims)
```

- 源码位置: [Systems/SolverPipeline.cs:303](../Systems/SolverPipeline.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `world` | ref [PhysicsWorld](PhysicsWorld.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| `islandStore` | ref [IslandStore](IslandStore.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| `islands` | [Island](Island.md)* | 调用方传入的业务参数。 |
| `awakeIds` | int* | 调用方传入的业务参数。 |
| `awakeIslandCount` | int | 数量、容量或边界参数。 |
| `islandToSimStart` | int* | 调用方传入的业务参数。 |
| `bodyStates` | ref [BodyStateSoA](BodyStateSoA.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| `bodySims` | ref [BodySimSoA](BodySimSoA.md) | `ref` 参数，方法会直接读写调用方传入的值。 |

### 伪代码

1. 更新 `int* islandNexts`.
2. 更新 `EntityStore* entityStore`.
3. 更新 `Archetype* archetypes`.
4. 循环处理 `for (int i = 0; i < awakeIslandCount; i++)`.
5. 更新 `int islandId`.
6. 更新 `int simStart`.
7. 更新 `int localOffset`.
8. 更新 `int bodyEntityId`.
9. 循环处理 `while (bodyEntityId != -1)`.
10. 更新 `int simIndex`.
11. 更新 `EntityInfo* info`.
12. 更新 `Archetype* arch`.
13. 更新 `byte* chunkBuf`.
14. 更新 `int row`.

### 代码注解

- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[BodyColdFields](BodyColdFields.md), [BodySimSoA](BodySimSoA.md), [BodyStateSoA](BodyStateSoA.md), [FP](FP.md), [FatAABBComputeJob](FatAABBComputeJob.md), [Island](Island.md), [IslandStore](IslandStore.md), [PhysBodyState](PhysBodyState.md), [PhysicsWorld](PhysicsWorld.md)

## ScheduleBodyStateDiagnosticJob

- 签名:

```csharp
static JobHandle ScheduleBodyStateDiagnosticJob( BodyStateSoA bodyStates, BodySimSoA bodySims, BodyStateDiagnosticBuffer* diagnostics, int stage, int subStep, int totalBodyCount, long maxVelocityAbsRaw, long maxAngularVelocityAbsRaw, long maxDeltaPositionAbsRaw, JobHandle dependency)
```

- 源码位置: [Systems/SolverPipeline.cs:403](../Systems/SolverPipeline.cs)
- 返回值: `JobHandle`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `bodyStates` | [BodyStateSoA](BodyStateSoA.md) | 调用方传入的业务参数。 |
| `bodySims` | [BodySimSoA](BodySimSoA.md) | 调用方传入的业务参数。 |
| `diagnostics` | [BodyStateDiagnosticBuffer](BodyStateDiagnosticBuffer.md)* | 调用方传入的业务参数。 |
| `stage` | int | 调用方传入的业务参数。 |
| `subStep` | int | 调用方传入的业务参数。 |
| `totalBodyCount` | int | 数量、容量或边界参数。 |
| `maxVelocityAbsRaw` | long | 数量、容量或边界参数。 |
| `maxAngularVelocityAbsRaw` | long | 数量、容量或边界参数。 |
| `maxDeltaPositionAbsRaw` | long | 数量、容量或边界参数。 |
| `dependency` | JobHandle | 调用方传入的业务参数。 |

### 伪代码

1. 如果满足 `diagnostics == null || totalBodyCount <= 0`，进入条件分支。
2. 返回 `dependency`.
3. 更新 `var job`.
4. 更新 `BodyStates`.
5. 更新 `BodySims`.
6. 更新 `Diagnostics`.
7. 更新 `Stage`.
8. 更新 `SubStep`.
9. 更新 `MaxVelocityAbsRaw`.
10. 更新 `MaxAngularVelocityAbsRaw`.
11. 更新 `MaxDeltaPositionAbsRaw`.
12. 返回 `job.Schedule(totalBodyCount, 128, dependency)`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[BodySimSoA](BodySimSoA.md), [BodyStateDiagnosticBuffer](BodyStateDiagnosticBuffer.md), [BodyStateDiagnosticJob](BodyStateDiagnosticJob.md), [BodyStateSoA](BodyStateSoA.md)

## ScheduleScatterFinalizeJob

- 签名:

```csharp
private static JobHandle ScheduleScatterFinalizeJob( ref PhysicsWorld world, ref BodyStateSoA bodyStates, ref BodySimSoA bodySims, int totalBodyCount, JobHandle dependency, ScatterRotationDiagnosticBuffer* scatterRotationDiagnostics, out int* outArchChunkBase)
```

- 源码位置: [Systems/SolverPipeline.cs:432](../Systems/SolverPipeline.cs)
- 返回值: `JobHandle`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `world` | ref [PhysicsWorld](PhysicsWorld.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| `bodyStates` | ref [BodyStateSoA](BodyStateSoA.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| `bodySims` | ref [BodySimSoA](BodySimSoA.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| `totalBodyCount` | int | 数量、容量或边界参数。 |
| `dependency` | JobHandle | 调用方传入的业务参数。 |
| `scatterRotationDiagnostics` | [ScatterRotationDiagnosticBuffer](ScatterRotationDiagnosticBuffer.md)* | 调用方传入的业务参数。 |
| `outArchChunkBase` | out int* | `out` 参数，方法会在返回前写入结果。 |

### 伪代码

1. 更新 `int archCount`.
2. 更新 `int xfBitIndex`.
3. 更新 `int* archChunkBase`.
4. 调用 `sizeof(...)`.
5. 更新 `int globalOffset`.
6. 循环处理 `for (int ai = 0; ai < archCount; ai++)`.
7. 更新 `Archetype* arch`.
8. 更新 `bool participates`.
9. 更新 `archChunkBase[ai]`.
10. 如果满足 `participates`，进入条件分支。
11. 更新 `globalOffset +`.
12. 更新 `outArchChunkBase`.
13. 更新 `var job`.
14. 更新 `EntityStore`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[BodyColdFields](BodyColdFields.md), [BodySimSoA](BodySimSoA.md), [BodyStateSoA](BodyStateSoA.md), [PhysicsWorld](PhysicsWorld.md), [ScatterFinalizeJob](ScatterFinalizeJob.md), [ScatterRotationDiagnosticBuffer](ScatterRotationDiagnosticBuffer.md)

## ScheduleAllIslandSolver

- 签名:

```csharp
private static unsafe JobHandle ScheduleAllIslandSolver( ref PhysicsWorld world, BodyStateSoA bodyStates, BodySimSoA bodySims, IslandSolveData* solveDataArray, int awakeIslandCount, int totalBodyCount, ref PhysicsSettings settings, FP h, FP invH, Softness contactSoftness, Softness staticSoftness, Softness jointSoftness, long maxLinVel, long maxLinVelSq, long maxAngVel, long maxAngVelSq, long diagnosticMaxVelocityAbsRaw, long diagnosticMaxAngularVelocityAbsRaw, long diagnosticMaxDeltaPositionAbsRaw, BodyStateDiagnosticBuffer* bodyStateDiagnostics, JobHandle dependency)
```

- 源码位置: [Systems/SolverPipeline.cs:494](../Systems/SolverPipeline.cs)
- 返回值: `JobHandle`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `world` | ref [PhysicsWorld](PhysicsWorld.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| `bodyStates` | [BodyStateSoA](BodyStateSoA.md) | 调用方传入的业务参数。 |
| `bodySims` | [BodySimSoA](BodySimSoA.md) | 调用方传入的业务参数。 |
| `solveDataArray` | [IslandSolveData](IslandSolveData.md)* | 调用方传入的业务参数。 |
| `awakeIslandCount` | int | 数量、容量或边界参数。 |
| `totalBodyCount` | int | 数量、容量或边界参数。 |
| `settings` | ref [PhysicsSettings](PhysicsSettings.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| `h` | [FP](FP.md) | 调用方传入的业务参数。 |
| `invH` | [FP](FP.md) | 调用方传入的业务参数。 |
| `contactSoftness` | [Softness](Softness.md) | 调用方传入的业务参数。 |
| `staticSoftness` | [Softness](Softness.md) | 调用方传入的业务参数。 |
| `jointSoftness` | [Softness](Softness.md) | 调用方传入的业务参数。 |
| `maxLinVel` | long | 数量、容量或边界参数。 |
| `maxLinVelSq` | long | 数量、容量或边界参数。 |
| `maxAngVel` | long | 数量、容量或边界参数。 |
| `maxAngVelSq` | long | 数量、容量或边界参数。 |
| `diagnosticMaxVelocityAbsRaw` | long | 调用方传入的业务参数。 |
| `diagnosticMaxAngularVelocityAbsRaw` | long | 调用方传入的业务参数。 |
| `diagnosticMaxDeltaPositionAbsRaw` | long | 调用方传入的业务参数。 |
| `bodyStateDiagnostics` | [BodyStateDiagnosticBuffer](BodyStateDiagnosticBuffer.md)* | 调用方传入的业务参数。 |
| `dependency` | JobHandle | 调用方传入的业务参数。 |

### 伪代码

1. 如果满足 `awakeIslandCount == 0`，进入条件分支。
2. 更新 `var job`.
3. 更新 `AwakeIslandCount`.
4. 更新 `SolveDataArray`.
5. 更新 `BodyStates`.
6. 更新 `BodySims`.
7. 更新 `EntityToSim`.
8. 更新 `Contacts`.
9. 更新 `BodyCold`.
10. 更新 `EntityStore`.
11. 更新 `Archetypes`.
12. 更新 `TransformBitIndex`.
13. 更新 `EnableStageBSimd`.
14. 更新 `JointStore`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[BodySimSoA](BodySimSoA.md), [BodyStateDiagnosticBuffer](BodyStateDiagnosticBuffer.md), [BodyStateSoA](BodyStateSoA.md), [ContactStore](ContactStore.md), [FP](FP.md), [IslandBatchSolverJob](IslandBatchSolverJob.md), [IslandSolveData](IslandSolveData.md), [JointSolveSIMD](JointSolveSIMD.md), [JointStore](JointStore.md), [PhysicsSettings](PhysicsSettings.md), [PhysicsWorld](PhysicsWorld.md), [Softness](Softness.md)
