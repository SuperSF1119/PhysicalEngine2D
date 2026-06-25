# PhysicsPipeline14StepTests

## 开头综述

- 类型: `class`
- 命名空间: `CustomECS.Physics.Tests`
- 说明: 承载业务逻辑或工具方法的类型。
- 源码位置:
  - [Tests/PhysicsPipeline14StepTests.cs:9](../Tests/PhysicsPipeline14StepTests.cs)

### 字段与属性概览

未检测到显式字段或属性。

### 方法参数总览

| 方法 | 参数 | 类型 | 注解 |
|---|---|---|---|
| [Step01_BroadPhase_EmptyWorldCompletesAndKeepsTransientBuffersClean](#step01-broadphase-emptyworldcompletesandkeepstransientbuffersclean) | 无 | 无 | 无 |
| [Step02_NarrowPhase_EmptyWorldProducesNoContactsOrSensorPairs](#step02-narrowphase-emptyworldproducesnocontactsorsensorpairs) | 无 | 无 | 无 |
| [Step03_IslandSystem_EmptyWorldLeavesAwakeAndDirtyListsEmpty](#step03-islandsystem-emptyworldleavesawakeanddirtylistsempty) | 无 | 无 | 无 |
| [Step04_GatherSystem_EmptySolverPipelineClearsSolverBodyCount](#step04-gathersystem-emptysolverpipelineclearssolverbodycount) | 无 | 无 | 无 |
| [Step05_ConstraintPrepare_IsAChainedJobAfterGather](#step05-constraintprepare-isachainedjobaftergather) | 无 | 无 | 无 |
| [Step06_TgsSubStep_IntegratesVelocityAndPositionDeterministically](#step06-tgssubstep-integratesvelocityandpositiondeterministically) | 无 | 无 | 无 |
| [Step07_RestitutionSystem_IsPresentAfterSubStepsAndBeforeStore](#step07-restitutionsystem-ispresentaftersubstepsandbeforestore) | 无 | 无 | 无 |
| [Step08_StoreImpulsesSystem_IsPresentAfterRestitution](#step08-storeimpulsessystem-ispresentafterrestitution) | 无 | 无 | 无 |
| [Step09_FinalizePositions_IsScatterJobAtSolverPipelineTail](#step09-finalizepositions-isscatterjobatsolverpipelinetail) | 无 | 无 | 无 |
| [Step10_CcdSystem_EmptyWorldCompletesAndPreservesSolverBodyCount](#step10-ccdsystem-emptyworldcompletesandpreservessolverbodycount) | 无 | 无 | 无 |
| [Step11_BvhRefitSystem_EmptyWorldCompletesWithoutEnlargeOverflow](#step11-bvhrefitsystem-emptyworldcompleteswithoutenlargeoverflow) | 无 | 无 | 无 |
| [Step12_SleepIslandSystem_EmptyWorldCompletesWithNoAwakeIslands](#step12-sleepislandsystem-emptyworldcompleteswithnoawakeislands) | 无 | 无 | 无 |
| [Step13_EventCollectionSystem_EmptyWorldClearsAndProducesNoEvents](#step13-eventcollectionsystem-emptyworldclearsandproducesnoevents) | 无 | 无 | 无 |
| [Step14_BodyMoveCollectionSystem_EmptyWorldProducesNoMoveEvents](#step14-bodymovecollectionsystem-emptyworldproducesnomoveevents) | 无 | 无 | 无 |
| [FullPipelineSchedule_ContainsFourteenStepsInOrder](#fullpipelineschedule-containsfourteenstepsinorder) | 无 | 无 | 无 |
| [RigidBody_BroadPhase_SingleCircleRegistersInGrid](#rigidbody-broadphase-singlecircleregistersingrid) | 无 | 无 | 无 |
| [RigidBody_BroadPhase_FatAabbPairAcrossAnchorCellsIsEmitted](#rigidbody-broadphase-fataabbpairacrossanchorcellsisemitted) | 无 | 无 | 无 |
| [RigidBody_BroadPhase_FatAabbOnlyOverlapAcrossTrueCellsIsNotEmitted](#rigidbody-broadphase-fataabbonlyoverlapacrosstruecellsisnotemitted) | 无 | 无 | 无 |
| [RigidBody_IslandSystem_SingleBodyCreatesOneAwakeIsland](#rigidbody-islandsystem-singlebodycreatesoneawakeisland) | 无 | 无 | 无 |
| [RigidBody_SolverPipeline_SingleBodyHasPositiveSolverBodyCount](#rigidbody-solverpipeline-singlebodyhaspositivesolverbodycount) | 无 | 无 | 无 |
| [RigidBody_GravityFall_SingleCircleMovesDownAfterOneStep](#rigidbody-gravityfall-singlecirclemovesdownafteronestep) | 无 | 无 | 无 |
| [RigidBody_TwoCircles_EventCollectionProducesNoEventsWhenApart](#rigidbody-twocircles-eventcollectionproducesnoeventswhenapart) | 无 | 无 | 无 |
| [AllocLong](#alloclong) | 无 | 无 | 无 |
| [Free](#free) | `ptr` | void* | 调用方传入的业务参数。 |
| [ReadShapeCold](#readshapecold) | `world` | [PhysicsWorld](PhysicsWorld.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [ReadShapeCold](#readshapecold) | `entity` | EcsEntity | ECS 实体或实体索引，用于定位组件数据。 |
| [ReadShapeCold](#readshapecold) | `slotIndex` | int | 句柄或标识，用于定位存储记录。 |

### 内部引用

[PhysicsWorld](PhysicsWorld.md), [ShapeCold](ShapeCold.md)

## Step01_BroadPhase_EmptyWorldCompletesAndKeepsTransientBuffersClean

- 签名:

```csharp
public void Step01_BroadPhase_EmptyWorldCompletesAndKeepsTransientBuffersClean()
```

- 源码位置: [Tests/PhysicsPipeline14StepTests.cs:11](../Tests/PhysicsPipeline14StepTests.cs)
- 返回值: 无返回值

### 入参

无

### 伪代码

1. 更新 `PhysicsWorld world`.
2. 调用 `PhysicsPipelineTestWorld.CreateEmptyWorld(...)`.
3. 执行 `try`.
4. 调用 `PhysicsPipelineTestWorld.BeginFrame(...)`.
5. 调用 `BroadPhaseSystem.Execute(...)`.
6. 调用 `Assert.That(...)`.
7. 调用 `Assert.That(...)`.
8. 调用 `Assert.That(...)`.
9. 调用 `Assert.That(...)`.
10. 执行 `finally`.
11. 调用 `PhysicsPipelineTestWorld.Dispose(...)`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[BroadPhaseSystem](BroadPhaseSystem.md), [PhysicsPipelineTestWorld](PhysicsPipelineTestWorld.md), [PhysicsWorld](PhysicsWorld.md)

## Step02_NarrowPhase_EmptyWorldProducesNoContactsOrSensorPairs

- 签名:

```csharp
public void Step02_NarrowPhase_EmptyWorldProducesNoContactsOrSensorPairs()
```

- 源码位置: [Tests/PhysicsPipeline14StepTests.cs:33](../Tests/PhysicsPipeline14StepTests.cs)
- 返回值: 无返回值

### 入参

无

### 伪代码

1. 更新 `PhysicsWorld world`.
2. 调用 `PhysicsPipelineTestWorld.CreateEmptyWorld(...)`.
3. 执行 `try`.
4. 调用 `PhysicsPipelineTestWorld.BeginFrame(...)`.
5. 调用 `NarrowPhaseSystem.Execute(...)`.
6. 调用 `Assert.That(...)`.
7. 调用 `Assert.That(...)`.
8. 执行 `finally`.
9. 调用 `PhysicsPipelineTestWorld.Dispose(...)`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[ContactStore](ContactStore.md), [NarrowPhaseSystem](NarrowPhaseSystem.md), [PhysicsPipelineTestWorld](PhysicsPipelineTestWorld.md), [PhysicsWorld](PhysicsWorld.md), [SensorStore](SensorStore.md)

## Step03_IslandSystem_EmptyWorldLeavesAwakeAndDirtyListsEmpty

- 签名:

```csharp
public void Step03_IslandSystem_EmptyWorldLeavesAwakeAndDirtyListsEmpty()
```

- 源码位置: [Tests/PhysicsPipeline14StepTests.cs:53](../Tests/PhysicsPipeline14StepTests.cs)
- 返回值: 无返回值

### 入参

无

### 伪代码

1. 更新 `PhysicsWorld world`.
2. 调用 `PhysicsPipelineTestWorld.CreateEmptyWorld(...)`.
3. 执行 `try`.
4. 调用 `PhysicsPipelineTestWorld.BeginFrame(...)`.
5. 调用 `IslandSystem.Execute(...)`.
6. 调用 `Assert.That(...)`.
7. 调用 `Assert.That(...)`.
8. 执行 `finally`.
9. 调用 `PhysicsPipelineTestWorld.Dispose(...)`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[IslandStore](IslandStore.md), [IslandSystem](IslandSystem.md), [PhysicsPipelineTestWorld](PhysicsPipelineTestWorld.md), [PhysicsWorld](PhysicsWorld.md)

## Step04_GatherSystem_EmptySolverPipelineClearsSolverBodyCount

- 签名:

```csharp
public void Step04_GatherSystem_EmptySolverPipelineClearsSolverBodyCount()
```

- 源码位置: [Tests/PhysicsPipeline14StepTests.cs:73](../Tests/PhysicsPipeline14StepTests.cs)
- 返回值: 无返回值

### 入参

无

### 伪代码

1. 更新 `PhysicsWorld world`.
2. 调用 `PhysicsPipelineTestWorld.CreateEmptyWorld(...)`.
3. 执行 `try`.
4. 调用 `PhysicsPipelineTestWorld.BeginFrame(...)`.
5. 更新 `JobHandle handle`.
6. 调用 `handle.Complete(...)`.
7. 调用 `Assert.That(...)`.
8. 调用 `Assert.That(...)`.
9. 调用 `Assert.That(...)`.
10. 执行 `finally`.
11. 调用 `PhysicsPipelineTestWorld.Dispose(...)`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[PhysicsPipelineTestWorld](PhysicsPipelineTestWorld.md), [PhysicsWorld](PhysicsWorld.md), [SolverPipeline](SolverPipeline.md)

## Step05_ConstraintPrepare_IsAChainedJobAfterGather

- 签名:

```csharp
public void Step05_ConstraintPrepare_IsAChainedJobAfterGather()
```

- 源码位置: [Tests/PhysicsPipeline14StepTests.cs:95](../Tests/PhysicsPipeline14StepTests.cs)
- 返回值: 无返回值

### 入参

无

### 伪代码

1. 调用 `Assert.That(...)`.
2. 更新 `string source`.
3. 执行 `"NewFixedPhysics/Systems/PhysicsSystemGroup.cs");`.
4. 调用 `PhysicsPipelineTestWorld.AssertContainsInOrder(...)`.
5. 执行 `source,`.
6. 执行 `"GatherFromChainJob",`.
7. 执行 `"ConstraintPrepareJob",`.
8. 调用 `prepareJob.Schedule(...)`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[ConstraintPrepareJob](ConstraintPrepareJob.md), [GatherFromChainJob](GatherFromChainJob.md), [PhysicsPipelineTestWorld](PhysicsPipelineTestWorld.md), [PhysicsSystemGroup](PhysicsSystemGroup.md)

## Step06_TgsSubStep_IntegratesVelocityAndPositionDeterministically

- 签名:

```csharp
public void Step06_TgsSubStep_IntegratesVelocityAndPositionDeterministically()
```

- 源码位置: [Tests/PhysicsPipeline14StepTests.cs:109](../Tests/PhysicsPipeline14StepTests.cs)
- 返回值: 无返回值

### 入参

无

### 伪代码

1. 更新 `long* velocityX`.
2. 更新 `long* velocityY`.
3. 更新 `long* angularVelocity`.
4. 更新 `long* scalar`.
5. 更新 `byte* flags`.
6. 更新 `byte* speedCapped`.
7. 更新 `long* deltaX`.
8. 更新 `long* deltaY`.
9. 更新 `long* deltaRotC`.
10. 更新 `long* deltaRotS`.
11. 执行 `try`.
12. 更新 `velocityX`.
13. 更新 `velocityY`.
14. 更新 `angularVelocity`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[FP](FP.md), [IntegratePositionsJob](IntegratePositionsJob.md), [IntegrateVelocitiesJob](IntegrateVelocitiesJob.md)

## Step07_RestitutionSystem_IsPresentAfterSubStepsAndBeforeStore

- 签名:

```csharp
public void Step07_RestitutionSystem_IsPresentAfterSubStepsAndBeforeStore()
```

- 源码位置: [Tests/PhysicsPipeline14StepTests.cs:214](../Tests/PhysicsPipeline14StepTests.cs)
- 返回值: 无返回值

### 入参

无

### 伪代码

1. 调用 `Assert.That(...)`.
2. 调用 `Assert.That(...)`.
3. 更新 `string source`.
4. 执行 `"NewFixedPhysics/Systems/SolverJobs.cs");`.
5. 调用 `PhysicsPipelineTestWorld.AssertContainsInOrder(...)`.
6. 执行 `source,`.
7. 调用 `Restitution(...)`.
8. 执行 `"ContactSolverFunc.ApplyRestitutionFPW4",`.
9. 调用 `StoreImpulses(...)`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[ContactSolverFunc](ContactSolverFunc.md), [PhysicsPipelineTestWorld](PhysicsPipelineTestWorld.md), [RestitutionColorJob](RestitutionColorJob.md), [RestitutionOverflowJob](RestitutionOverflowJob.md)

## Step08_StoreImpulsesSystem_IsPresentAfterRestitution

- 签名:

```csharp
public void Step08_StoreImpulsesSystem_IsPresentAfterRestitution()
```

- 源码位置: [Tests/PhysicsPipeline14StepTests.cs:229](../Tests/PhysicsPipeline14StepTests.cs)
- 返回值: 无返回值

### 入参

无

### 伪代码

1. 调用 `Assert.That(...)`.
2. 调用 `Assert.That(...)`.
3. 更新 `string source`.
4. 执行 `"NewFixedPhysics/Systems/SolverJobs.cs");`.
5. 调用 `PhysicsPipelineTestWorld.AssertContainsInOrder(...)`.
6. 执行 `source,`.
7. 执行 `"ContactSolverFunc.ApplyRestitutionScalar",`.
8. 调用 `StoreImpulses(...)`.
9. 执行 `"ContactSolverFunc.StoreImpulsesFPW4");`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[ContactSolverFunc](ContactSolverFunc.md), [PhysicsPipelineTestWorld](PhysicsPipelineTestWorld.md), [StoreColorJob](StoreColorJob.md), [StoreOverflowJob](StoreOverflowJob.md)

## Step09_FinalizePositions_IsScatterJobAtSolverPipelineTail

- 签名:

```csharp
public void Step09_FinalizePositions_IsScatterJobAtSolverPipelineTail()
```

- 源码位置: [Tests/PhysicsPipeline14StepTests.cs:244](../Tests/PhysicsPipeline14StepTests.cs)
- 返回值: 无返回值

### 入参

无

### 伪代码

1. 调用 `Assert.That(...)`.
2. 更新 `string source`.
3. 执行 `"NewFixedPhysics/Systems/PhysicsSystemGroup.cs");`.
4. 调用 `PhysicsPipelineTestWorld.AssertContainsInOrder(...)`.
5. 执行 `source,`.
6. 执行 `"ScheduleAllIslandSolver",`.
7. 执行 `"ScheduleScatterFinalizeJob",`.
8. 执行 `"return scatterHandle");`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[PhysicsPipelineTestWorld](PhysicsPipelineTestWorld.md), [PhysicsSystemGroup](PhysicsSystemGroup.md), [ScatterFinalizeJob](ScatterFinalizeJob.md)

## Step10_CcdSystem_EmptyWorldCompletesAndPreservesSolverBodyCount

- 签名:

```csharp
public void Step10_CcdSystem_EmptyWorldCompletesAndPreservesSolverBodyCount()
```

- 源码位置: [Tests/PhysicsPipeline14StepTests.cs:258](../Tests/PhysicsPipeline14StepTests.cs)
- 返回值: 无返回值

### 入参

无

### 伪代码

1. 更新 `PhysicsWorld world`.
2. 调用 `PhysicsPipelineTestWorld.CreateEmptyWorld(...)`.
3. 执行 `try`.
4. 调用 `PhysicsPipelineTestWorld.BeginFrame(...)`.
5. 更新 `world.SolverBodyCount`.
6. 更新 `JobHandle handle`.
7. 调用 `handle.Complete(...)`.
8. 调用 `Assert.That(...)`.
9. 执行 `finally`.
10. 调用 `PhysicsPipelineTestWorld.Dispose(...)`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[CCDSystem](CCDSystem.md), [PhysicsPipelineTestWorld](PhysicsPipelineTestWorld.md), [PhysicsWorld](PhysicsWorld.md)

## Step11_BvhRefitSystem_EmptyWorldCompletesWithoutEnlargeOverflow

- 签名:

```csharp
public void Step11_BvhRefitSystem_EmptyWorldCompletesWithoutEnlargeOverflow()
```

- 源码位置: [Tests/PhysicsPipeline14StepTests.cs:279](../Tests/PhysicsPipeline14StepTests.cs)
- 返回值: 无返回值

### 入参

无

### 伪代码

1. 更新 `PhysicsWorld world`.
2. 调用 `PhysicsPipelineTestWorld.CreateEmptyWorld(...)`.
3. 执行 `try`.
4. 调用 `PhysicsPipelineTestWorld.BeginFrame(...)`.
5. 更新 `JobHandle handle`.
6. 调用 `handle.Complete(...)`.
7. 调用 `Assert.That(...)`.
8. 执行 `finally`.
9. 调用 `PhysicsPipelineTestWorld.Dispose(...)`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[BVHRefitSystem](BVHRefitSystem.md), [PhysicsPipelineTestWorld](PhysicsPipelineTestWorld.md), [PhysicsWorld](PhysicsWorld.md)

## Step12_SleepIslandSystem_EmptyWorldCompletesWithNoAwakeIslands

- 签名:

```csharp
public void Step12_SleepIslandSystem_EmptyWorldCompletesWithNoAwakeIslands()
```

- 源码位置: [Tests/PhysicsPipeline14StepTests.cs:299](../Tests/PhysicsPipeline14StepTests.cs)
- 返回值: 无返回值

### 入参

无

### 伪代码

1. 更新 `PhysicsWorld world`.
2. 调用 `PhysicsPipelineTestWorld.CreateEmptyWorld(...)`.
3. 执行 `try`.
4. 调用 `PhysicsPipelineTestWorld.BeginFrame(...)`.
5. 更新 `JobHandle handle`.
6. 调用 `handle.Complete(...)`.
7. 调用 `Assert.That(...)`.
8. 执行 `finally`.
9. 调用 `PhysicsPipelineTestWorld.Dispose(...)`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[IslandStore](IslandStore.md), [PhysicsPipelineTestWorld](PhysicsPipelineTestWorld.md), [PhysicsWorld](PhysicsWorld.md), [SleepIslandSystem](SleepIslandSystem.md)

## Step13_EventCollectionSystem_EmptyWorldClearsAndProducesNoEvents

- 签名:

```csharp
public void Step13_EventCollectionSystem_EmptyWorldClearsAndProducesNoEvents()
```

- 源码位置: [Tests/PhysicsPipeline14StepTests.cs:319](../Tests/PhysicsPipeline14StepTests.cs)
- 返回值: 无返回值

### 入参

无

### 伪代码

1. 更新 `PhysicsWorld world`.
2. 调用 `PhysicsPipelineTestWorld.CreateEmptyWorld(...)`.
3. 执行 `try`.
4. 调用 `PhysicsPipelineTestWorld.BeginFrame(...)`.
5. 更新 `JobHandle handle`.
6. 调用 `handle.Complete(...)`.
7. 更新 `ContactEvents contactEvents`.
8. 更新 `SensorEvents sensorEvents`.
9. 调用 `Assert.That(...)`.
10. 调用 `Assert.That(...)`.
11. 调用 `Assert.That(...)`.
12. 调用 `Assert.That(...)`.
13. 调用 `Assert.That(...)`.
14. 执行 `finally`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[ContactEvents](ContactEvents.md), [EventCollectionSystem](EventCollectionSystem.md), [PhysicsPipelineTestWorld](PhysicsPipelineTestWorld.md), [PhysicsWorld](PhysicsWorld.md), [SensorEvents](SensorEvents.md)

## Step14_BodyMoveCollectionSystem_EmptyWorldProducesNoMoveEvents

- 签名:

```csharp
public void Step14_BodyMoveCollectionSystem_EmptyWorldProducesNoMoveEvents()
```

- 源码位置: [Tests/PhysicsPipeline14StepTests.cs:345](../Tests/PhysicsPipeline14StepTests.cs)
- 返回值: 无返回值

### 入参

无

### 伪代码

1. 更新 `PhysicsWorld world`.
2. 调用 `PhysicsPipelineTestWorld.CreateEmptyWorld(...)`.
3. 执行 `try`.
4. 调用 `PhysicsPipelineTestWorld.BeginFrame(...)`.
5. 更新 `world.SolverBodyCount`.
6. 更新 `JobHandle handle`.
7. 调用 `handle.Complete(...)`.
8. 更新 `BodyEvents bodyEvents`.
9. 调用 `Assert.That(...)`.
10. 执行 `finally`.
11. 调用 `PhysicsPipelineTestWorld.Dispose(...)`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[BodyEvents](BodyEvents.md), [BodyMoveCollectionSystem](BodyMoveCollectionSystem.md), [PhysicsPipelineTestWorld](PhysicsPipelineTestWorld.md), [PhysicsWorld](PhysicsWorld.md)

## FullPipelineSchedule_ContainsFourteenStepsInOrder

- 签名:

```csharp
public void FullPipelineSchedule_ContainsFourteenStepsInOrder()
```

- 源码位置: [Tests/PhysicsPipeline14StepTests.cs:367](../Tests/PhysicsPipeline14StepTests.cs)
- 返回值: 无返回值

### 入参

无

### 伪代码

1. 更新 `string source`.
2. 执行 `"NewFixedPhysics/Systems/PhysicsSystemGroup.cs");`.
3. 调用 `PhysicsPipelineTestWorld.AssertContainsInOrder(...)`.
4. 执行 `source,`.
5. 执行 `"BroadPhaseSystem.Execute",`.
6. 执行 `"NarrowPhaseSystem.Execute",`.
7. 执行 `"IslandSystem.Execute",`.
8. 执行 `"SolverPipeline.Execute",`.
9. 执行 `"CCDSystem.Schedule",`.
10. 执行 `"SolverPipeline.ClearSpeedFlags",`.
11. 执行 `"BVHRefitSystem.Execute",`.
12. 执行 `"SleepIslandSystem.Schedule",`.
13. 执行 `"EventCollectionSystem.Schedule",`.
14. 执行 `"BodyMoveCollectionSystem.Schedule");`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[BVHRefitSystem](BVHRefitSystem.md), [BodyMoveCollectionSystem](BodyMoveCollectionSystem.md), [BroadPhaseSystem](BroadPhaseSystem.md), [CCDSystem](CCDSystem.md), [ConstraintPrepareJob](ConstraintPrepareJob.md), [EventCollectionSystem](EventCollectionSystem.md), [GatherFromChainJob](GatherFromChainJob.md), [IslandBatchSolverJob](IslandBatchSolverJob.md), [IslandSystem](IslandSystem.md), [NarrowPhaseSystem](NarrowPhaseSystem.md), [PhysicsPipelineTestWorld](PhysicsPipelineTestWorld.md), [PhysicsSystemGroup](PhysicsSystemGroup.md), [SleepIslandSystem](SleepIslandSystem.md), [SolverPipeline](SolverPipeline.md)

## RigidBody_BroadPhase_SingleCircleRegistersInGrid

- 签名:

```csharp
public void RigidBody_BroadPhase_SingleCircleRegistersInGrid()
```

- 源码位置: [Tests/PhysicsPipeline14StepTests.cs:396](../Tests/PhysicsPipeline14StepTests.cs)
- 返回值: 无返回值

### 入参

无

### 伪代码

1. 更新 `PhysicsWorld world`.
2. 执行 `EcsEntity entity;`.
3. 调用 `PhysicsPipelineTestWorld.CreateWorldWithOneCircle(...)`.
4. 执行 `ref world, FP.Zero, FP.Zero, FP.One, out entity);`.
5. 执行 `try`.
6. 调用 `PhysicsPipelineTestWorld.BeginFrame(...)`.
7. 调用 `BroadPhaseSystem.Execute(...)`.
8. 更新 `ShapeCold cold`.
9. 调用 `Assert.That(...)`.
10. 执行 `"CreateShape should allocate a valid CellTrackerId for BroadPhase jobs");`.
11. 调用 `Assert.That(...)`.
12. 执行 `"The first BroadPhase pass should insert the new shape into at least one cell");`.
13. 调用 `Assert.That(...)`.
14. 执行 `"BroadPhase 不应有缓冲区溢出");`.

### 代码注解

- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[BroadPhaseSystem](BroadPhaseSystem.md), [FP](FP.md), [PhysicsPipelineTestWorld](PhysicsPipelineTestWorld.md), [PhysicsWorld](PhysicsWorld.md), [ShapeCold](ShapeCold.md)

## RigidBody_BroadPhase_FatAabbPairAcrossAnchorCellsIsEmitted

- 签名:

```csharp
public void RigidBody_BroadPhase_FatAabbPairAcrossAnchorCellsIsEmitted()
```

- 源码位置: [Tests/PhysicsPipeline14StepTests.cs:431](../Tests/PhysicsPipeline14StepTests.cs)
- 返回值: 无返回值

### 入参

无

### 伪代码

1. 更新 `PhysicsWorld world`.
2. 调用 `PhysicsPipelineTestWorld.CreateEmptyWorld(...)`.
3. 执行 `ref world, enableContinuous: false, enableSleep: false);`.
4. 执行 `try`.
5. 调用 `PhysicsPipelineTestWorld.AddDynamicCircle(...)`.
6. 执行 `ref world, (FP)3, (FP)2, FP.One, FP.One,`.
7. 执行 `FVector2.Zero, FP.Zero, FP.One);`.
8. 调用 `PhysicsPipelineTestWorld.AddDynamicCircle(...)`.
9. 执行 `ref world, (FP)5.5m, (FP)2, FP.One, FP.One,`.
10. 执行 `FVector2.Zero, FP.Zero, FP.One);`.
11. 调用 `PhysicsPipelineTestWorld.BeginFrame(...)`.
12. 调用 `BroadPhaseSystem.Execute(...)`.
13. 更新 `int ddPairs`.
14. 更新 `int cellCount`.

### 代码注解

- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[BroadPhaseSystem](BroadPhaseSystem.md), [FP](FP.md), [FVector2](FVector2.md), [PhysicsPipelineTestWorld](PhysicsPipelineTestWorld.md), [PhysicsWorld](PhysicsWorld.md)

## RigidBody_BroadPhase_FatAabbOnlyOverlapAcrossTrueCellsIsNotEmitted

- 签名:

```csharp
public void RigidBody_BroadPhase_FatAabbOnlyOverlapAcrossTrueCellsIsNotEmitted()
```

- 源码位置: [Tests/PhysicsPipeline14StepTests.cs:464](../Tests/PhysicsPipeline14StepTests.cs)
- 返回值: 无返回值

### 入参

无

### 伪代码

1. 更新 `PhysicsWorld world`.
2. 调用 `PhysicsPipelineTestWorld.CreateEmptyWorld(...)`.
3. 执行 `ref world, enableContinuous: false, enableSleep: false);`.
4. 执行 `try`.
5. 调用 `PhysicsPipelineTestWorld.AddDynamicCircle(...)`.
6. 执行 `ref world, (FP)3.3m, (FP)2, (FP)0.4m, FP.One,`.
7. 执行 `FVector2.Zero, FP.Zero, FP.One);`.
8. 调用 `PhysicsPipelineTestWorld.AddDynamicCircle(...)`.
9. 执行 `ref world, (FP)4.7m, (FP)2, (FP)0.4m, FP.One,`.
10. 执行 `FVector2.Zero, FP.Zero, FP.One);`.
11. 调用 `PhysicsPipelineTestWorld.BeginFrame(...)`.
12. 调用 `BroadPhaseSystem.Execute(...)`.
13. 更新 `int ddPairs`.
14. 更新 `int cellCount`.

### 代码注解

- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[AABB](AABB.md), [BroadPhaseSystem](BroadPhaseSystem.md), [FP](FP.md), [FVector2](FVector2.md), [PhysicsPipelineTestWorld](PhysicsPipelineTestWorld.md), [PhysicsWorld](PhysicsWorld.md)

## RigidBody_IslandSystem_SingleBodyCreatesOneAwakeIsland

- 签名:

```csharp
public void RigidBody_IslandSystem_SingleBodyCreatesOneAwakeIsland()
```

- 源码位置: [Tests/PhysicsPipeline14StepTests.cs:497](../Tests/PhysicsPipeline14StepTests.cs)
- 返回值: 无返回值

### 入参

无

### 伪代码

1. 更新 `PhysicsWorld world`.
2. 调用 `PhysicsPipelineTestWorld.CreateWorldWithOneCircle(...)`.
3. 执行 `ref world, FP.Zero, (FP)5, FP.One);`.
4. 执行 `try`.
5. 调用 `PhysicsPipelineTestWorld.BeginFrame(...)`.
6. 调用 `IslandSystem.Execute(...)`.
7. 调用 `Assert.That(...)`.
8. 执行 `"含一个动态 body 的世界应至少有 1 个 awake island");`.
9. 执行 `finally`.
10. 调用 `PhysicsPipelineTestWorld.Dispose(...)`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[FP](FP.md), [IslandStore](IslandStore.md), [IslandSystem](IslandSystem.md), [PhysicsPipelineTestWorld](PhysicsPipelineTestWorld.md), [PhysicsWorld](PhysicsWorld.md)

## RigidBody_SolverPipeline_SingleBodyHasPositiveSolverBodyCount

- 签名:

```csharp
public void RigidBody_SolverPipeline_SingleBodyHasPositiveSolverBodyCount()
```

- 源码位置: [Tests/PhysicsPipeline14StepTests.cs:522](../Tests/PhysicsPipeline14StepTests.cs)
- 返回值: 无返回值

### 入参

无

### 伪代码

1. 更新 `PhysicsWorld world`.
2. 调用 `PhysicsPipelineTestWorld.CreateWorldWithOneCircle(...)`.
3. 执行 `ref world, FP.Zero, FP.Zero, FP.One);`.
4. 执行 `try`.
5. 调用 `PhysicsPipelineTestWorld.BeginFrame(...)`.
6. 调用 `BroadPhaseSystem.Execute(...)`.
7. 调用 `NarrowPhaseSystem.Execute(...)`.
8. 调用 `IslandSystem.Execute(...)`.
9. 更新 `JobHandle handle`.
10. 调用 `handle.Complete(...)`.
11. 调用 `Assert.That(...)`.
12. 执行 `"含一个动态 body 的世界 SolverBodyCount 应 > 0");`.
13. 执行 `finally`.
14. 调用 `PhysicsPipelineTestWorld.Dispose(...)`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[BroadPhaseSystem](BroadPhaseSystem.md), [FP](FP.md), [IslandSystem](IslandSystem.md), [NarrowPhaseSystem](NarrowPhaseSystem.md), [PhysicsPipelineTestWorld](PhysicsPipelineTestWorld.md), [PhysicsWorld](PhysicsWorld.md), [SolverPipeline](SolverPipeline.md)

## RigidBody_GravityFall_SingleCircleMovesDownAfterOneStep

- 签名:

```csharp
public void RigidBody_GravityFall_SingleCircleMovesDownAfterOneStep()
```

- 源码位置: [Tests/PhysicsPipeline14StepTests.cs:552](../Tests/PhysicsPipeline14StepTests.cs)
- 返回值: 无返回值

### 入参

无

### 伪代码

1. 更新 `FP startY`.
2. 执行 `EcsEntity entity;`.
3. 更新 `PhysicsWorld world`.
4. 调用 `PhysicsPipelineTestWorld.CreateWorldWithOneCircle(...)`.
5. 执行 `ref world, FP.Zero, startY, FP.One, out entity);`.
6. 执行 `try`.
7. 调用 `PhysicsPipelineTestWorld.BeginFrame(...)`.
8. 调用 `BroadPhaseSystem.Execute(...)`.
9. 调用 `NarrowPhaseSystem.Execute(...)`.
10. 调用 `IslandSystem.Execute(...)`.
11. 更新 `JobHandle solverHandle`.
12. 调用 `solverHandle.Complete(...)`.
13. 更新 `PhysTransform xf`.
14. 更新 `FP endY`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[BroadPhaseSystem](BroadPhaseSystem.md), [FP](FP.md), [IslandSystem](IslandSystem.md), [NarrowPhaseSystem](NarrowPhaseSystem.md), [PhysTransform](PhysTransform.md), [PhysicsPipelineTestWorld](PhysicsPipelineTestWorld.md), [PhysicsWorld](PhysicsWorld.md), [SolverPipeline](SolverPipeline.md)

## RigidBody_TwoCircles_EventCollectionProducesNoEventsWhenApart

- 签名:

```csharp
public void RigidBody_TwoCircles_EventCollectionProducesNoEventsWhenApart()
```

- 源码位置: [Tests/PhysicsPipeline14StepTests.cs:587](../Tests/PhysicsPipeline14StepTests.cs)
- 返回值: 无返回值

### 入参

无

### 伪代码

1. 更新 `FP radius`.
2. 更新 `FVector2 posA`.
3. 更新 `FVector2 posB`.
4. 更新 `PhysicsWorld world`.
5. 调用 `PhysicsPipelineTestWorld.CreateWorldWithTwoCircles(...)`.
6. 执行 `ref world, posA, posB, radius);`.
7. 执行 `try`.
8. 调用 `PhysicsPipelineTestWorld.BeginFrame(...)`.
9. 调用 `BroadPhaseSystem.Execute(...)`.
10. 调用 `NarrowPhaseSystem.Execute(...)`.
11. 调用 `IslandSystem.Execute(...)`.
12. 更新 `JobHandle solverHandle`.
13. 调用 `solverHandle.Complete(...)`.
14. 更新 `JobHandle eventHandle`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[BroadPhaseSystem](BroadPhaseSystem.md), [ContactEvents](ContactEvents.md), [EventCollectionSystem](EventCollectionSystem.md), [FP](FP.md), [FVector2](FVector2.md), [IslandSystem](IslandSystem.md), [NarrowPhaseSystem](NarrowPhaseSystem.md), [PhysicsPipelineTestWorld](PhysicsPipelineTestWorld.md), [PhysicsWorld](PhysicsWorld.md), [SolverPipeline](SolverPipeline.md)

## AllocLong

- 签名:

```csharp
static long* AllocLong()
```

- 源码位置: [Tests/PhysicsPipeline14StepTests.cs:627](../Tests/PhysicsPipeline14StepTests.cs)
- 返回值: `long*`

### 入参

无

### 伪代码

1. 返回 `(long*)UnsafeUtility.Malloc(sizeof(long), 8, Allocator.Temp)`.

### 代码注解

- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

## Free

- 签名:

```csharp
static void Free(void* ptr)
```

- 源码位置: [Tests/PhysicsPipeline14StepTests.cs:632](../Tests/PhysicsPipeline14StepTests.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `ptr` | void* | 调用方传入的业务参数。 |

### 伪代码

1. 如果满足 `ptr != null`，进入条件分支。
2. 调用 `UnsafeUtility.Free(...)`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

## ReadShapeCold

- 签名:

```csharp
static ShapeCold ReadShapeCold(ref PhysicsWorld world, EcsEntity entity, int slotIndex)
```

- 源码位置: [Tests/PhysicsPipeline14StepTests.cs:638](../Tests/PhysicsPipeline14StepTests.cs)
- 返回值: `[ShapeCold](ShapeCold.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `world` | ref [PhysicsWorld](PhysicsWorld.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| `entity` | EcsEntity | ECS 实体或实体索引，用于定位组件数据。 |
| `slotIndex` | int | 句柄或标识，用于定位存储记录。 |

### 伪代码

1. 更新 `EntityInfo* info`.
2. 更新 `Archetype* arch`.
3. 更新 `ArchetypeChunk chunk`.
4. 更新 `byte* companion`.
5. 更新 `ShapeCold* coldArr`.
6. 返回 `coldArr[info->RowInChunk]`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[PhysicsWorld](PhysicsWorld.md), [ShapeCold](ShapeCold.md)
