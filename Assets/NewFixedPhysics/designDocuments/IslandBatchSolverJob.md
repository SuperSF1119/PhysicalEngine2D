# IslandBatchSolverJob

## 开头综述

- 类型: `struct`
- 命名空间: `CustomECS.Physics`
- 说明: [BurstCompile] 统一 island fused solver。每个 Execute(index) 对一个 awake island 内联执行完整 TGS 子步循环, index 直接对应 SolveDataArray 中的 awake island 索引。 Inter-island 并行: 不同 island 无共享数据 ([BodyStateSoA](BodyStateSoA.md) island-segmented)。 batchSize = 1: 每个 island 独立分配 worker, 避免大岛阻塞 batch。 链式依赖: prepareHandle → storeHandle, 消除 prepareHandle.Complete()。 调用者: [SolverPipeline](SolverPipeline.md).ScheduleAllIslandSolver。
- 源码位置:
  - [Systems/SolverJobs.cs:57](../Systems/SolverJobs.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `AwakeIslandCount` | int | 数据成员，供类型方法读取或更新。 |
| `SolveDataArray` | [IslandSolveData](IslandSolveData.md)* | Awake island 总数 (bounds guard)。 |
| `BodyStates` | [BodyStateSoA](BodyStateSoA.md) | 全量 island solve data 数组。 |
| `BodySims` | [BodySimSoA](BodySimSoA.md) | 全局 [BodyStateSoA](BodyStateSoA.md) 视图 (各 island 分段写入非重叠区域)。 |
| `EntityToSim` | int* | 全局 [BodySimSoA](BodySimSoA.md) 视图 (只读)。 |
| `Contacts` | [ContactStore](ContactStore.md)* | EntityIndex → SimIndex 映射表 (RO)。 |
| `BodyCold` | SideStoreBlock* | [ContactStore](ContactStore.md) 指针 (RO for Prepare/Solve, W for StoreImpulses)。 |
| `JointStore` | [JointStore](JointStore.md)* | BodyCold 侧表指针 (IndexMapped)。供关节 Prepare/Solve 读取 LocalCenter。 功能: impl-m05 —  世界锚点与质心力矩臂。 |
| `BodyMassRevisions` | ushort* | 关节存储指针 (七池 + GlobalJointBlock)。 功能: impl-m05 — 关节 WarmStart/Solve 访问 per-type SoA。 |
| `BodyMassRevisionCapacity` | int | per-body 质量版本计数 (与 [PhysicsWorld](PhysicsWorld.md).BodyMassRevisions 同源)。 功能: impl-m05 — 关节 Prepare 脏检查与冲量缓存失效。 |
| `EntityStore` | EntityStore* | 可安全索引的实体上界。 |
| `Archetypes` | Archetype* | ECS EntityStore 指针 (与 [PhysicsWorld](PhysicsWorld.md) 同源)。 功能: 关节求解在 EntityToSim 为哨兵时从 Chunk 读取 [PhysTransform](PhysTransform.md), 修正 static/未 Gather 端几何。 |
| `TransformBitIndex` | int | ECS Archetype 表基址 (与 [PhysicsWorld](PhysicsWorld.md).ArchetypesPtr 同源)。 功能: 与  配合解析 [PhysTransform](PhysTransform.md) 列在 Chunk 内的偏移。 |
| `EnableStageBSimd` | bool | ECS Archetype 表基址 (与 [PhysicsWorld](PhysicsWorld.md).ArchetypesPtr 同源)。 功能: 与  配合解析 [PhysTransform](PhysTransform.md) 列在 Chunk 内的偏移。 |
| `SubStepCount` | int | 数据成员，供类型方法读取或更新。 |
| `EnableWarmStarting` | bool | 子步数。 |
| `HRaw` | long | 是否启用暖启动。 |
| `InvHRaw` | long | 子步时间 h (Q31.32)。 |
| `GravityRawX` | long | 子步逆时间 1/h (Q31.32)。 |
| `GravityRawY` | long | 世界重力 X (Q31.32)。 |
| `MaxLinVelRaw` | long | 世界重力 Y (Q31.32)。 |
| `MaxLinVelSqRaw` | long | 最大线速度 (Q31.32)。 |
| `MaxAngVelRaw` | long | 最大线速度平方 (Q31.32)。 |
| `MaxAngVelSqRaw` | long | 最大角速度 (Q31.32)。 |
| `DiagnosticMaxVelocityAbsRaw` | long | 最大角速度平方 (Q31.32)。 |
| `DiagnosticMaxAngularVelocityAbsRaw` | long | 数据成员，供类型方法读取或更新。 |
| `DiagnosticMaxDeltaPositionAbsRaw` | long | 数据成员，供类型方法读取或更新。 |
| `StateDiagnostics` | [BodyStateDiagnosticBuffer](BodyStateDiagnosticBuffer.md)* | 非托管指针字段，需由创建和释放逻辑维护生命周期。 |
| `ContactSoftness` | [Softness](Softness.md) | 数据成员，供类型方法读取或更新。 |
| `StaticSoftness` | [Softness](Softness.md) | Contact softness (dynamic-dynamic)。 |
| `JointSoftness` | [Softness](Softness.md) | Contact softness (dynamic-static, 更高频率)。 |
| `PushOutVelocityRaw` | long | 关节约束软约束参数 (由 [PhysicsSettings](PhysicsSettings.md).JointHertz / JointDampingRatio 计算)。 功能: M05 JointSolve — 关节限制、刚性线性/角度约束的 Baumgarte 稳定化参数。 |
| `RestitutionThresholdRaw` | long | 接触推出速度上限 (Q31.32)。 |
| `TotalBodyCount` | int | 弹性恢复速度阈值 (Q31.32)。 |

### 方法参数总览

| 方法 | 参数 | 类型 | 注解 |
|---|---|---|---|
| [Execute](#execute) | `index` | int | 句柄或标识，用于定位存储记录。 |
| [JointWarmStartOneColorScalar](#jointwarmstartonecolorscalar) | `colorIndex` | int | 句柄或标识，用于定位存储记录。 |
| [JointWarmStartOneColorScalar](#jointwarmstartonecolorscalar) | `graph` | [IslandConstraintGraph](IslandConstraintGraph.md)* | 调用方传入的业务参数。 |
| [JointWarmStartOneColorScalar](#jointwarmstartonecolorscalar) | `ctx` | [ContactSolverContext](ContactSolverContext.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [JointWarmStartOneColorScalar](#jointwarmstartonecolorscalar) | `warmScale` | [FP](FP.md) | 调用方传入的业务参数。 |
| [JointWarmStartAllColors](#jointwarmstartallcolors) | `graph` | [IslandConstraintGraph](IslandConstraintGraph.md)* | 调用方传入的业务参数。 |
| [JointWarmStartAllColors](#jointwarmstartallcolors) | `ctx` | [ContactSolverContext](ContactSolverContext.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [JointSolveOneColor](#jointsolveonecolor) | `colorIndex` | int | 句柄或标识，用于定位存储记录。 |
| [JointSolveOneColor](#jointsolveonecolor) | `graph` | [IslandConstraintGraph](IslandConstraintGraph.md)* | 调用方传入的业务参数。 |
| [JointSolveOneColor](#jointsolveonecolor) | `ctx` | [ContactSolverContext](ContactSolverContext.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [JointSolveOneColor](#jointsolveonecolor) | `useBias` | bool | 调用方传入的业务参数。 |
| [SolveIslandInline](#solveislandinline) | `ctx` | [ContactSolverContext](ContactSolverContext.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [SolveIslandInline](#solveislandinline) | `simStart` | int | 调用方传入的业务参数。 |
| [SolveIslandInline](#solveislandinline) | `simCount` | int | 数量、容量或边界参数。 |
| [SolveIslandInline](#solveislandinline) | `graph` | [IslandConstraintGraph](IslandConstraintGraph.md)* | 调用方传入的业务参数。 |
| [SolveIslandInline](#solveislandinline) | `islandIndex` | int | 句柄或标识，用于定位存储记录。 |
| [RecordIslandStateDiagnostics](#recordislandstatediagnostics) | `stage` | int | 调用方传入的业务参数。 |
| [RecordIslandStateDiagnostics](#recordislandstatediagnostics) | `subStep` | int | 调用方传入的业务参数。 |
| [RecordIslandStateDiagnostics](#recordislandstatediagnostics) | `simStart` | int | 调用方传入的业务参数。 |
| [RecordIslandStateDiagnostics](#recordislandstatediagnostics) | `simCount` | int | 数量、容量或边界参数。 |
| [RecordIslandStateDiagnostics](#recordislandstatediagnostics) | `islandIndex` | int | 句柄或标识，用于定位存储记录。 |
| [IntegrateVelocitiesInline](#integratevelocitiesinline) | `simStart` | int | 调用方传入的业务参数。 |
| [IntegrateVelocitiesInline](#integratevelocitiesinline) | `simCount` | int | 数量、容量或边界参数。 |
| [IntegratePositionsInline](#integratepositionsinline) | `simStart` | int | 调用方传入的业务参数。 |
| [IntegratePositionsInline](#integratepositionsinline) | `simCount` | int | 数量、容量或边界参数。 |

### 内部引用

[BodySimSoA](BodySimSoA.md), [BodyStateDiagnosticBuffer](BodyStateDiagnosticBuffer.md), [BodyStateSoA](BodyStateSoA.md), [ContactSolverContext](ContactSolverContext.md), [ContactStore](ContactStore.md), [FP](FP.md), [IslandConstraintGraph](IslandConstraintGraph.md), [IslandSolveData](IslandSolveData.md), [JointStore](JointStore.md), [PhysTransform](PhysTransform.md), [PhysicsSettings](PhysicsSettings.md), [PhysicsWorld](PhysicsWorld.md), [Softness](Softness.md), [SolverPipeline](SolverPipeline.md)

## Execute

全局 body 总数 (bounds check)。

- 签名:

```csharp
public void Execute(int index)
```

- 源码位置: [Systems/SolverJobs.cs:177](../Systems/SolverJobs.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `index` | int | 句柄或标识，用于定位存储记录。 |

### 伪代码

1. 如果满足 `index >= AwakeIslandCount`，进入条件分支。
2. 更新 `FP h`.
3. 更新 `FP invH`.
4. 更新 `FP pushOutVel`.
5. 更新 `FP restitutionThreshold`.
6. 更新 `int islandIdx`.
7. 更新 `ref IslandSolveData solveData`.
8. 更新 `int simStart`.
9. 更新 `int simCount`.
10. 如果满足 `simCount == 0`，进入条件分支。
11. 如果满足 `solveData.GraphPtr == 0`，进入条件分支。
12. 更新 `IslandConstraintGraph* graph`.
13. 更新 `var ctx`.
14. 更新 `BodyStates`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[BodyStateDiagnosticRecorder](BodyStateDiagnosticRecorder.md), [ContactSolverContext](ContactSolverContext.md), [FP](FP.md), [IslandConstraintGraph](IslandConstraintGraph.md), [IslandSolveData](IslandSolveData.md), [JointStore](JointStore.md)

## JointWarmStartOneColorScalar

- 签名:

```csharp
private void JointWarmStartOneColorScalar(int colorIndex, IslandConstraintGraph* graph, ref ContactSolverContext ctx, FP warmScale)
```

- 源码位置: [Systems/SolverJobs.cs:233](../Systems/SolverJobs.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `colorIndex` | int | 句柄或标识，用于定位存储记录。 |
| `graph` | [IslandConstraintGraph](IslandConstraintGraph.md)* | 调用方传入的业务参数。 |
| `ctx` | ref [ContactSolverContext](ContactSolverContext.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| `warmScale` | [FP](FP.md) | 调用方传入的业务参数。 |

### 伪代码

1. 如果满足 `ctx.JointStore == null`，进入条件分支。
2. 更新 `NativeList<JointWorkItem> list`.
3. 如果满足 `!list.IsCreated || list.Length == 0`，进入条件分支。
4. 更新 `JointWorkItem* p`.
5. 循环处理 `for (int i = 0; i < list.Length; i++)`.
6. 调用 `JointSolverFunc.WarmStartJointItem(...)`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[ContactSolverContext](ContactSolverContext.md), [FP](FP.md), [IslandConstraintGraph](IslandConstraintGraph.md), [JointSolverFunc](JointSolverFunc.md), [JointStore](JointStore.md), [JointWorkItem](JointWorkItem.md)

## JointWarmStartAllColors

- 签名:

```csharp
private void JointWarmStartAllColors(IslandConstraintGraph* graph, ref ContactSolverContext ctx)
```

- 源码位置: [Systems/SolverJobs.cs:260](../Systems/SolverJobs.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `graph` | [IslandConstraintGraph](IslandConstraintGraph.md)* | 调用方传入的业务参数。 |
| `ctx` | ref [ContactSolverContext](ContactSolverContext.md) | `ref` 参数，方法会直接读写调用方传入的值。 |

### 伪代码

1. 如果满足 `ctx.JointStore == null`，进入条件分支。
2. 循环处理 `for (int c = 0; c < graph->ActiveColorCount; c++)`.
3. 更新 `ref GraphColor col`.
4. 如果满足 `!col.JointConstraints.IsCreated`，进入条件分支。
5. 更新 `int blockCount`.
6. 如果满足 `blockCount == 0`，进入条件分支。
7. 更新 `var blocks`.
8. 循环处理 `for (int b = 0; b < blockCount; b++)`.
9. 调用 `JointWarmStartSIMD.WarmStartJointFPW4(...)`.
10. 调用 `JointWarmStartOneColorScalar(...)`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[ContactSolverContext](ContactSolverContext.md), [FP](FP.md), [GraphColor](GraphColor.md), [IslandConstraintGraph](IslandConstraintGraph.md), [JointConstraintFPW4](JointConstraintFPW4.md), [JointStore](JointStore.md), [JointWarmStartSIMD](JointWarmStartSIMD.md)

## JointSolveOneColor

- 签名:

```csharp
private void JointSolveOneColor(int colorIndex, IslandConstraintGraph* graph, ref ContactSolverContext ctx, bool useBias)
```

- 源码位置: [Systems/SolverJobs.cs:286](../Systems/SolverJobs.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `colorIndex` | int | 句柄或标识，用于定位存储记录。 |
| `graph` | [IslandConstraintGraph](IslandConstraintGraph.md)* | 调用方传入的业务参数。 |
| `ctx` | ref [ContactSolverContext](ContactSolverContext.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| `useBias` | bool | 调用方传入的业务参数。 |

### 伪代码

1. 如果满足 `ctx.JointStore == null`，进入条件分支。
2. 如果满足 `EnableStageBSimd`，进入条件分支。
3. 如果满足 `colorIndex == IslandConstraintGraph.OverflowIndex`，进入条件分支。
4. 调用 `JointSolveSIMD.SolveOverflowPerType(...)`.
5. 执行 `else`.
6. 调用 `JointSolveSIMD.SolveOneColorPerType(...)`.
7. 返回 `void`.
8. 更新 `NativeList<JointWorkItem> list`.
9. 如果满足 `!list.IsCreated || list.Length == 0`，进入条件分支。
10. 更新 `JointWorkItem* p`.
11. 循环处理 `for (int i = 0; i < list.Length; i++)`.
12. 调用 `JointSolverFunc.SolveJointItem(...)`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[ContactSolverContext](ContactSolverContext.md), [IslandConstraintGraph](IslandConstraintGraph.md), [JointSolveSIMD](JointSolveSIMD.md), [JointSolverFunc](JointSolverFunc.md), [JointStore](JointStore.md), [JointWorkItem](JointWorkItem.md)

## SolveIslandInline

- 签名:

```csharp
private void SolveIslandInline(ref ContactSolverContext ctx, int simStart, int simCount, IslandConstraintGraph* graph, int islandIndex)
```

- 源码位置: [Systems/SolverJobs.cs:317](../Systems/SolverJobs.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `ctx` | ref [ContactSolverContext](ContactSolverContext.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| `simStart` | int | 调用方传入的业务参数。 |
| `simCount` | int | 数量、容量或边界参数。 |
| `graph` | [IslandConstraintGraph](IslandConstraintGraph.md)* | 调用方传入的业务参数。 |
| `islandIndex` | int | 句柄或标识，用于定位存储记录。 |

### 伪代码

1. 循环处理 `for (int sub = 0; sub < SubStepCount; sub++)`.
2. 调用 `IntegrateVelocitiesInline(...)`.
3. 调用 `RecordIslandStateDiagnostics(...)`.
4. 执行 `BodyStateDiagnosticRecorder.StageAfterIntegrateVelocities,`.
5. 执行 `sub,`.
6. 执行 `simStart,`.
7. 执行 `simCount,`.
8. 执行 `islandIndex);`.
9. 如果满足 `sub == 0 && EnableWarmStarting`，进入条件分支。
10. 循环处理 `for (int c = 0; c < graph->ActiveColorCount; c++)`.
11. 更新 `ref GraphColor color`.
12. 更新 `int fpw4Count`.
13. 更新 `var constraints`.
14. 循环处理 `for (int block = 0; block < fpw4Count; block++)`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[BodyStateDiagnosticRecorder](BodyStateDiagnosticRecorder.md), [ContactConstraint](ContactConstraint.md), [ContactConstraintFPW4](ContactConstraintFPW4.md), [ContactSolverContext](ContactSolverContext.md), [ContactSolverFunc](ContactSolverFunc.md), [GraphColor](GraphColor.md), [IslandConstraintGraph](IslandConstraintGraph.md)

## RecordIslandStateDiagnostics

- 签名:

```csharp
private void RecordIslandStateDiagnostics( int stage, int subStep, int simStart, int simCount, int islandIndex)
```

- 源码位置: [Systems/SolverJobs.cs:474](../Systems/SolverJobs.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `stage` | int | 调用方传入的业务参数。 |
| `subStep` | int | 调用方传入的业务参数。 |
| `simStart` | int | 调用方传入的业务参数。 |
| `simCount` | int | 数量、容量或边界参数。 |
| `islandIndex` | int | 句柄或标识，用于定位存储记录。 |

### 伪代码

1. 如果满足 `StateDiagnostics == null`，进入条件分支。
2. 返回 `void`.
3. 循环处理 `for (int i = 0; i < simCount; i++)`.
4. 更新 `int simIndex`.
5. 调用 `BodyStateDiagnosticRecorder.RecordIfSuspicious(...)`.
6. 执行 `StateDiagnostics,`.
7. 执行 `stage,`.
8. 执行 `subStep,`.
9. 执行 `islandIndex,`.
10. 执行 `i,`.
11. 执行 `BodySims.SimToEntity[simIndex],`.
12. 执行 `simIndex,`.
13. 执行 `BodyStates,`.
14. 执行 `BodySims,`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[BodyStateDiagnosticRecorder](BodyStateDiagnosticRecorder.md)

## IntegrateVelocitiesInline

- 签名:

```csharp
private void IntegrateVelocitiesInline(int simStart, int simCount)
```

- 源码位置: [Systems/SolverJobs.cs:503](../Systems/SolverJobs.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `simStart` | int | 调用方传入的业务参数。 |
| `simCount` | int | 数量、容量或边界参数。 |

### 伪代码

1. 更新 `FP h`.
2. 更新 `FP one`.
3. 更新 `FP maxLinVelSq`.
4. 更新 `FP maxAngVelSq`.
5. 更新 `FP maxLinVel`.
6. 更新 `FP maxAngVel`.
7. 更新 `FP gravX`.
8. 更新 `FP gravY`.
9. 更新 `long* velX`.
10. 更新 `long* velY`.
11. 更新 `long* angVel`.
12. 更新 `long* invMass`.
13. 更新 `long* invInertia`.
14. 更新 `long* linDamp`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[FP](FP.md), [PhysBodyFlags](PhysBodyFlags.md)

## IntegratePositionsInline

- 签名:

```csharp
private void IntegratePositionsInline(int simStart, int simCount)
```

- 源码位置: [Systems/SolverJobs.cs:575](../Systems/SolverJobs.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `simStart` | int | 调用方传入的业务参数。 |
| `simCount` | int | 数量、容量或边界参数。 |

### 伪代码

1. 更新 `FP h`.
2. 更新 `long* dpX`.
3. 更新 `long* dpY`.
4. 更新 `long* drC`.
5. 更新 `long* drS`.
6. 更新 `long* velX`.
7. 更新 `long* velY`.
8. 更新 `long* angVel`.
9. 循环处理 `for (int i = 0; i < simCount; i++)`.
10. 更新 `FP vx`.
11. 更新 `FP vy`.
12. 更新 `FP w`.
13. 更新 `dpX[i] +`.
14. 更新 `dpY[i] +`.

### 代码注解

- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[FMath](FMath.md), [FP](FP.md), [Rot](Rot.md)
