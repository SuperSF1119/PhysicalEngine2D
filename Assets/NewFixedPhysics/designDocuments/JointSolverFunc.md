# JointSolverFunc

## 开头综述

- 类型: `class`
- 命名空间: `CustomECS.Physics`
- 说明: 关节约束求解静态函数集 (Burst)。 功能: #05 Prepare 填充 [JointWorkItem](JointWorkItem.md) + 各类型 SoA 求解列; TGS 子步 WarmStart/Solve。
- 源码位置:
  - [Solver/JointSolverFunc.cs:21](../Solver/JointSolverFunc.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `Beta` | [FP](FP.md) | 静态缓存或全局共享数据。 |

### 方法参数总览

| 方法 | 参数 | 类型 | 注解 |
|---|---|---|---|
| [InvalidateJointWarmStartIfMassRevisionDirty](#invalidatejointwarmstartifmassrevisiondirty) | `ctx` | [ContactSolverContext](ContactSolverContext.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [InvalidateJointWarmStartIfMassRevisionDirty](#invalidatejointwarmstartifmassrevisiondirty) | `jt` | [JointType](JointType.md) | 调用方传入的业务参数。 |
| [InvalidateJointWarmStartIfMassRevisionDirty](#invalidatejointwarmstartifmassrevisiondirty) | `pool` | SideStoreBlock* | 调用方传入的业务参数。 |
| [InvalidateJointWarmStartIfMassRevisionDirty](#invalidatejointwarmstartifmassrevisiondirty) | `poolLocal` | int | 调用方传入的业务参数。 |
| [InvalidateJointWarmStartIfMassRevisionDirty](#invalidatejointwarmstartifmassrevisiondirty) | `globalJointId` | int | 句柄或标识，用于定位存储记录。 |
| [InvalidateJointWarmStartIfMassRevisionDirty](#invalidatejointwarmstartifmassrevisiondirty) | `entityA` | int | ECS 实体或实体索引，用于定位组件数据。 |
| [InvalidateJointWarmStartIfMassRevisionDirty](#invalidatejointwarmstartifmassrevisiondirty) | `entityB` | int | ECS 实体或实体索引，用于定位组件数据。 |
| [ZeroAllJointImpulseColumns](#zeroalljointimpulsecolumns) | `jt` | [JointType](JointType.md) | 调用方传入的业务参数。 |
| [ZeroAllJointImpulseColumns](#zeroalljointimpulsecolumns) | `pool` | SideStoreBlock* | 调用方传入的业务参数。 |
| [ZeroAllJointImpulseColumns](#zeroalljointimpulsecolumns) | `poolLocal` | int | 调用方传入的业务参数。 |
| [PrepareJointsForIsland](#preparejointsforisland) | `ctx` | [ContactSolverContext](ContactSolverContext.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [PrepareJointsForIsland](#preparejointsforisland) | `graph` | [IslandConstraintGraph](IslandConstraintGraph.md)* | 调用方传入的业务参数。 |
| [PrepareJointsForIsland](#preparejointsforisland) | `simStartIndex` | int | 句柄或标识，用于定位存储记录。 |
| [PrepareJointsForIsland](#preparejointsforisland) | `invH` | [FP](FP.md) | 调用方传入的业务参数。 |
| [UnwindAngle](#unwindangle) | `a` | [FP](FP.md) | 调用方传入的业务参数。 |
| [PrepareDistance](#preparedistance) | `ctx` | [ContactSolverContext](ContactSolverContext.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [PrepareDistance](#preparedistance) | `pool` | SideStoreBlock* | 调用方传入的业务参数。 |
| [PrepareDistance](#preparedistance) | `pl` | int | 调用方传入的业务参数。 |
| [PrepareDistance](#preparedistance) | `simA` | int | 调用方传入的业务参数。 |
| [PrepareDistance](#preparedistance) | `simB` | int | 调用方传入的业务参数。 |
| [PrepareDistance](#preparedistance) | `entityA` | int | ECS 实体或实体索引，用于定位组件数据。 |
| [PrepareDistance](#preparedistance) | `entityB` | int | ECS 实体或实体索引，用于定位组件数据。 |
| [PrepareDistance](#preparedistance) | `invH` | [FP](FP.md) | 调用方传入的业务参数。 |
| [PrepareRevolute](#preparerevolute) | `ctx` | [ContactSolverContext](ContactSolverContext.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [PrepareRevolute](#preparerevolute) | `pool` | SideStoreBlock* | 调用方传入的业务参数。 |
| [PrepareRevolute](#preparerevolute) | `pl` | int | 调用方传入的业务参数。 |
| [PrepareRevolute](#preparerevolute) | `simA` | int | 调用方传入的业务参数。 |
| [PrepareRevolute](#preparerevolute) | `simB` | int | 调用方传入的业务参数。 |
| [PrepareRevolute](#preparerevolute) | `entityA` | int | ECS 实体或实体索引，用于定位组件数据。 |
| [PrepareRevolute](#preparerevolute) | `entityB` | int | ECS 实体或实体索引，用于定位组件数据。 |
| [PrepareRevolute](#preparerevolute) | `invH` | [FP](FP.md) | 调用方传入的业务参数。 |
| [PreparePrismatic](#prepareprismatic) | `ctx` | [ContactSolverContext](ContactSolverContext.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [PreparePrismatic](#prepareprismatic) | `pool` | SideStoreBlock* | 调用方传入的业务参数。 |
| [PreparePrismatic](#prepareprismatic) | `pl` | int | 调用方传入的业务参数。 |
| [PreparePrismatic](#prepareprismatic) | `simA` | int | 调用方传入的业务参数。 |
| [PreparePrismatic](#prepareprismatic) | `simB` | int | 调用方传入的业务参数。 |
| [PreparePrismatic](#prepareprismatic) | `entityA` | int | ECS 实体或实体索引，用于定位组件数据。 |
| [PreparePrismatic](#prepareprismatic) | `entityB` | int | ECS 实体或实体索引，用于定位组件数据。 |
| [PreparePrismatic](#prepareprismatic) | `invH` | [FP](FP.md) | 调用方传入的业务参数。 |
| [PrepareWeld](#prepareweld) | `ctx` | [ContactSolverContext](ContactSolverContext.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [PrepareWeld](#prepareweld) | `pool` | SideStoreBlock* | 调用方传入的业务参数。 |
| [PrepareWeld](#prepareweld) | `pl` | int | 调用方传入的业务参数。 |
| [PrepareWeld](#prepareweld) | `simA` | int | 调用方传入的业务参数。 |
| [PrepareWeld](#prepareweld) | `simB` | int | 调用方传入的业务参数。 |
| [PrepareWeld](#prepareweld) | `entityA` | int | ECS 实体或实体索引，用于定位组件数据。 |
| [PrepareWeld](#prepareweld) | `entityB` | int | ECS 实体或实体索引，用于定位组件数据。 |
| [PrepareWeld](#prepareweld) | `invH` | [FP](FP.md) | 调用方传入的业务参数。 |
| [PrepareWheel](#preparewheel) | `ctx` | [ContactSolverContext](ContactSolverContext.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [PrepareWheel](#preparewheel) | `pool` | SideStoreBlock* | 调用方传入的业务参数。 |
| [PrepareWheel](#preparewheel) | `pl` | int | 调用方传入的业务参数。 |
| [PrepareWheel](#preparewheel) | `simA` | int | 调用方传入的业务参数。 |
| [PrepareWheel](#preparewheel) | `simB` | int | 调用方传入的业务参数。 |
| [PrepareWheel](#preparewheel) | `entityA` | int | ECS 实体或实体索引，用于定位组件数据。 |
| [PrepareWheel](#preparewheel) | `entityB` | int | ECS 实体或实体索引，用于定位组件数据。 |
| [PrepareWheel](#preparewheel) | `invH` | [FP](FP.md) | 调用方传入的业务参数。 |
| [PrepareMotor](#preparemotor) | `ctx` | [ContactSolverContext](ContactSolverContext.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [PrepareMotor](#preparemotor) | `pool` | SideStoreBlock* | 调用方传入的业务参数。 |
| [PrepareMotor](#preparemotor) | `pl` | int | 调用方传入的业务参数。 |
| [PrepareMotor](#preparemotor) | `simA` | int | 调用方传入的业务参数。 |
| [PrepareMotor](#preparemotor) | `simB` | int | 调用方传入的业务参数。 |
| [PrepareMotor](#preparemotor) | `entityA` | int | ECS 实体或实体索引，用于定位组件数据。 |
| [PrepareMotor](#preparemotor) | `entityB` | int | ECS 实体或实体索引，用于定位组件数据。 |
| [PrepareMotor](#preparemotor) | `invH` | [FP](FP.md) | 调用方传入的业务参数。 |
| [PrepareMouse](#preparemouse) | `ctx` | [ContactSolverContext](ContactSolverContext.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [PrepareMouse](#preparemouse) | `pool` | SideStoreBlock* | 调用方传入的业务参数。 |
| [PrepareMouse](#preparemouse) | `pl` | int | 调用方传入的业务参数。 |
| [PrepareMouse](#preparemouse) | `simA` | int | 调用方传入的业务参数。 |
| [PrepareMouse](#preparemouse) | `simB` | int | 调用方传入的业务参数。 |
| [PrepareMouse](#preparemouse) | `entityA` | int | ECS 实体或实体索引，用于定位组件数据。 |
| [PrepareMouse](#preparemouse) | `entityB` | int | ECS 实体或实体索引，用于定位组件数据。 |
| [PrepareMouse](#preparemouse) | `invH` | [FP](FP.md) | 调用方传入的业务参数。 |
| [Solve22](#solve22) | `k11` | [FP](FP.md) | 调用方传入的业务参数。 |
| [Solve22](#solve22) | `k12` | [FP](FP.md) | 调用方传入的业务参数。 |
| [Solve22](#solve22) | `k22` | [FP](FP.md) | 调用方传入的业务参数。 |
| [Solve22](#solve22) | `b` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |
| [TryReadPhysTransformFromEcs](#tryreadphystransformfromecs) | `entityStore` | EntityStore* | ECS 实体或实体索引，用于定位组件数据。 |
| [TryReadPhysTransformFromEcs](#tryreadphystransformfromecs) | `archetypes` | Archetype* | 调用方传入的业务参数。 |
| [TryReadPhysTransformFromEcs](#tryreadphystransformfromecs) | `transformBitIndex` | int | 句柄或标识，用于定位存储记录。 |
| [TryReadPhysTransformFromEcs](#tryreadphystransformfromecs) | `entityIndex` | int | ECS 实体或实体索引，用于定位组件数据。 |
| [TryReadPhysTransformFromEcs](#tryreadphystransformfromecs) | `pos` | [FVector2](FVector2.md) | `out` 参数，方法会在返回前写入结果。 |
| [TryReadPhysTransformFromEcs](#tryreadphystransformfromecs) | `rot` | [Rot](Rot.md) | `out` 参数，方法会在返回前写入结果。 |
| [GetBodyWorldPose](#getbodyworldpose) | `ctx` | [ContactSolverContext](ContactSolverContext.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [GetBodyWorldPose](#getbodyworldpose) | `simIdx` | int | 句柄或标识，用于定位存储记录。 |
| [GetBodyWorldPose](#getbodyworldpose) | `entityIdx` | int | ECS 实体或实体索引，用于定位组件数据。 |
| [GetBodyWorldPose](#getbodyworldpose) | `pos` | [FVector2](FVector2.md) | `out` 参数，方法会在返回前写入结果。 |
| [GetBodyWorldPose](#getbodyworldpose) | `rot` | [Rot](Rot.md) | `out` 参数，方法会在返回前写入结果。 |
| [RotateLocalToWorld](#rotatelocaltoworld) | `ctx` | [ContactSolverContext](ContactSolverContext.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [RotateLocalToWorld](#rotatelocaltoworld) | `simIdx` | int | 句柄或标识，用于定位存储记录。 |
| [RotateLocalToWorld](#rotatelocaltoworld) | `entityIdx` | int | ECS 实体或实体索引，用于定位组件数据。 |
| [RotateLocalToWorld](#rotatelocaltoworld) | `lx` | [FP](FP.md) | 调用方传入的业务参数。 |
| [RotateLocalToWorld](#rotatelocaltoworld) | `ly` | [FP](FP.md) | 调用方传入的业务参数。 |
| [TransformWorldAnchor](#transformworldanchor) | `ctx` | [ContactSolverContext](ContactSolverContext.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [TransformWorldAnchor](#transformworldanchor) | `simIdx` | int | 句柄或标识，用于定位存储记录。 |
| [TransformWorldAnchor](#transformworldanchor) | `entityIdx` | int | ECS 实体或实体索引，用于定位组件数据。 |
| [TransformWorldAnchor](#transformworldanchor) | `localAx` | [FP](FP.md) | 调用方传入的业务参数。 |
| [TransformWorldAnchor](#transformworldanchor) | `localAy` | [FP](FP.md) | 调用方传入的业务参数。 |
| [CenterOfMass](#centerofmass) | `ctx` | [ContactSolverContext](ContactSolverContext.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [CenterOfMass](#centerofmass) | `simIdx` | int | 句柄或标识，用于定位存储记录。 |
| [CenterOfMass](#centerofmass) | `entityIdx` | int | ECS 实体或实体索引，用于定位组件数据。 |
| [ApplyImpulsePair](#applyimpulsepair) | `ctx` | [ContactSolverContext](ContactSolverContext.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [ApplyImpulsePair](#applyimpulsepair) | `simA` | int | 调用方传入的业务参数。 |
| [ApplyImpulsePair](#applyimpulsepair) | `simB` | int | 调用方传入的业务参数。 |
| [ApplyImpulsePair](#applyimpulsepair) | `entityA` | int | ECS 实体或实体索引，用于定位组件数据。 |
| [ApplyImpulsePair](#applyimpulsepair) | `entityB` | int | ECS 实体或实体索引，用于定位组件数据。 |
| [ApplyImpulsePair](#applyimpulsepair) | `worldAnchorA` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |
| [ApplyImpulsePair](#applyimpulsepair) | `worldAnchorB` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |
| [ApplyImpulsePair](#applyimpulsepair) | `pWorld` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |
| [ApplyAngularImpulsePair](#applyangularimpulsepair) | `st` | [BodyStateSoA](BodyStateSoA.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [ApplyAngularImpulsePair](#applyangularimpulsepair) | `sim` | [BodySimSoA](BodySimSoA.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [ApplyAngularImpulsePair](#applyangularimpulsepair) | `simA` | int | 调用方传入的业务参数。 |
| [ApplyAngularImpulsePair](#applyangularimpulsepair) | `simB` | int | 调用方传入的业务参数。 |
| [ApplyAngularImpulsePair](#applyangularimpulsepair) | `lambda` | [FP](FP.md) | 调用方传入的业务参数。 |
| [ScalarLinearJv](#scalarlinearjv) | `st` | [BodyStateSoA](BodyStateSoA.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [ScalarLinearJv](#scalarlinearjv) | `simA` | int | 调用方传入的业务参数。 |
| [ScalarLinearJv](#scalarlinearjv) | `simB` | int | 调用方传入的业务参数。 |
| [ScalarLinearJv](#scalarlinearjv) | `ra` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |
| [ScalarLinearJv](#scalarlinearjv) | `rb` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |
| [ScalarLinearJv](#scalarlinearjv) | `u` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |
| [WarmStartJointItem](#warmstartjointitem) | `ctx` | [ContactSolverContext](ContactSolverContext.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [WarmStartJointItem](#warmstartjointitem) | `item` | [JointWorkItem](JointWorkItem.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [WarmStartJointItem](#warmstartjointitem) | `warmScale` | [FP](FP.md) | 调用方传入的业务参数。 |
| [WarmStartWeld](#warmstartweld) | `ctx` | [ContactSolverContext](ContactSolverContext.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [WarmStartWeld](#warmstartweld) | `pool` | SideStoreBlock* | 调用方传入的业务参数。 |
| [WarmStartWeld](#warmstartweld) | `pl` | int | 调用方传入的业务参数。 |
| [WarmStartWeld](#warmstartweld) | `item` | [JointWorkItem](JointWorkItem.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [WarmStartWeld](#warmstartweld) | `ea` | int | 调用方传入的业务参数。 |
| [WarmStartWeld](#warmstartweld) | `eb` | int | 调用方传入的业务参数。 |
| [WarmStartWeld](#warmstartweld) | `warmScale` | [FP](FP.md) | 调用方传入的业务参数。 |
| [WarmStartWheel](#warmstartwheel) | `ctx` | [ContactSolverContext](ContactSolverContext.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [WarmStartWheel](#warmstartwheel) | `pool` | SideStoreBlock* | 调用方传入的业务参数。 |
| [WarmStartWheel](#warmstartwheel) | `pl` | int | 调用方传入的业务参数。 |
| [WarmStartWheel](#warmstartwheel) | `item` | [JointWorkItem](JointWorkItem.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [WarmStartWheel](#warmstartwheel) | `ea` | int | 调用方传入的业务参数。 |
| [WarmStartWheel](#warmstartwheel) | `eb` | int | 调用方传入的业务参数。 |
| [WarmStartWheel](#warmstartwheel) | `warmScale` | [FP](FP.md) | 调用方传入的业务参数。 |
| [WarmStartMouse](#warmstartmouse) | `ctx` | [ContactSolverContext](ContactSolverContext.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [WarmStartMouse](#warmstartmouse) | `pool` | SideStoreBlock* | 调用方传入的业务参数。 |
| [WarmStartMouse](#warmstartmouse) | `pl` | int | 调用方传入的业务参数。 |
| [WarmStartMouse](#warmstartmouse) | `item` | [JointWorkItem](JointWorkItem.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [WarmStartMouse](#warmstartmouse) | `ea` | int | 调用方传入的业务参数。 |
| [WarmStartMouse](#warmstartmouse) | `eb` | int | 调用方传入的业务参数。 |
| [WarmStartMouse](#warmstartmouse) | `warmScale` | [FP](FP.md) | 调用方传入的业务参数。 |
| [SolveJointItem](#solvejointitem) | `ctx` | [ContactSolverContext](ContactSolverContext.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [SolveJointItem](#solvejointitem) | `item` | [JointWorkItem](JointWorkItem.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [SolveJointItem](#solvejointitem) | `useBias` | bool | 调用方传入的业务参数。 |
| [SolveDistance](#solvedistance) | `ctx` | [ContactSolverContext](ContactSolverContext.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [SolveDistance](#solvedistance) | `pool` | SideStoreBlock* | 调用方传入的业务参数。 |
| [SolveDistance](#solvedistance) | `pl` | int | 调用方传入的业务参数。 |
| [SolveDistance](#solvedistance) | `item` | [JointWorkItem](JointWorkItem.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [SolveDistance](#solvedistance) | `ea` | int | 调用方传入的业务参数。 |
| [SolveDistance](#solvedistance) | `eb` | int | 调用方传入的业务参数。 |
| [SolveDistance](#solvedistance) | `useBias` | bool | 调用方传入的业务参数。 |
| [SolveRevolute](#solverevolute) | `ctx` | [ContactSolverContext](ContactSolverContext.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [SolveRevolute](#solverevolute) | `pool` | SideStoreBlock* | 调用方传入的业务参数。 |
| [SolveRevolute](#solverevolute) | `pl` | int | 调用方传入的业务参数。 |
| [SolveRevolute](#solverevolute) | `item` | [JointWorkItem](JointWorkItem.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [SolveRevolute](#solverevolute) | `ea` | int | 调用方传入的业务参数。 |
| [SolveRevolute](#solverevolute) | `eb` | int | 调用方传入的业务参数。 |
| [SolveRevolute](#solverevolute) | `useBias` | bool | 调用方传入的业务参数。 |
| [SolvePrismatic](#solveprismatic) | `ctx` | [ContactSolverContext](ContactSolverContext.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [SolvePrismatic](#solveprismatic) | `pool` | SideStoreBlock* | 调用方传入的业务参数。 |
| [SolvePrismatic](#solveprismatic) | `pl` | int | 调用方传入的业务参数。 |
| [SolvePrismatic](#solveprismatic) | `item` | [JointWorkItem](JointWorkItem.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [SolvePrismatic](#solveprismatic) | `ea` | int | 调用方传入的业务参数。 |
| [SolvePrismatic](#solveprismatic) | `eb` | int | 调用方传入的业务参数。 |
| [SolvePrismatic](#solveprismatic) | `useBias` | bool | 调用方传入的业务参数。 |
| [SolveWeld](#solveweld) | `ctx` | [ContactSolverContext](ContactSolverContext.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [SolveWeld](#solveweld) | `pool` | SideStoreBlock* | 调用方传入的业务参数。 |
| [SolveWeld](#solveweld) | `pl` | int | 调用方传入的业务参数。 |
| [SolveWeld](#solveweld) | `item` | [JointWorkItem](JointWorkItem.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [SolveWeld](#solveweld) | `ea` | int | 调用方传入的业务参数。 |
| [SolveWeld](#solveweld) | `eb` | int | 调用方传入的业务参数。 |
| [SolveWeld](#solveweld) | `useBias` | bool | 调用方传入的业务参数。 |
| [SolveWheel](#solvewheel) | `ctx` | [ContactSolverContext](ContactSolverContext.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [SolveWheel](#solvewheel) | `pool` | SideStoreBlock* | 调用方传入的业务参数。 |
| [SolveWheel](#solvewheel) | `pl` | int | 调用方传入的业务参数。 |
| [SolveWheel](#solvewheel) | `item` | [JointWorkItem](JointWorkItem.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [SolveWheel](#solvewheel) | `ea` | int | 调用方传入的业务参数。 |
| [SolveWheel](#solvewheel) | `eb` | int | 调用方传入的业务参数。 |
| [SolveWheel](#solvewheel) | `useBias` | bool | 调用方传入的业务参数。 |
| [SolveMotor](#solvemotor) | `ctx` | [ContactSolverContext](ContactSolverContext.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [SolveMotor](#solvemotor) | `pool` | SideStoreBlock* | 调用方传入的业务参数。 |
| [SolveMotor](#solvemotor) | `pl` | int | 调用方传入的业务参数。 |
| [SolveMotor](#solvemotor) | `item` | [JointWorkItem](JointWorkItem.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [SolveMotor](#solvemotor) | `useBias` | bool | 调用方传入的业务参数。 |
| [SolveMouse](#solvemouse) | `ctx` | [ContactSolverContext](ContactSolverContext.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [SolveMouse](#solvemouse) | `pool` | SideStoreBlock* | 调用方传入的业务参数。 |
| [SolveMouse](#solvemouse) | `pl` | int | 调用方传入的业务参数。 |
| [SolveMouse](#solvemouse) | `item` | [JointWorkItem](JointWorkItem.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [SolveMouse](#solvemouse) | `eb` | int | 调用方传入的业务参数。 |

### 内部引用

[BodySimSoA](BodySimSoA.md), [BodyStateSoA](BodyStateSoA.md), [ContactSolverContext](ContactSolverContext.md), [FP](FP.md), [FVector2](FVector2.md), [IslandConstraintGraph](IslandConstraintGraph.md), [JointType](JointType.md), [JointWorkItem](JointWorkItem.md), [Rot](Rot.md)

## InvalidateJointWarmStartIfMassRevisionDirty

- 签名:

```csharp
static void InvalidateJointWarmStartIfMassRevisionDirty( ref ContactSolverContext ctx, JointType jt, SideStoreBlock* pool, int poolLocal, int globalJointId, int entityA, int entityB)
```

- 源码位置: [Solver/JointSolverFunc.cs:24](../Solver/JointSolverFunc.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `ctx` | ref [ContactSolverContext](ContactSolverContext.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| `jt` | [JointType](JointType.md) | 调用方传入的业务参数。 |
| `pool` | SideStoreBlock* | 调用方传入的业务参数。 |
| `poolLocal` | int | 调用方传入的业务参数。 |
| `globalJointId` | int | 句柄或标识，用于定位存储记录。 |
| `entityA` | int | ECS 实体或实体索引，用于定位组件数据。 |
| `entityB` | int | ECS 实体或实体索引，用于定位组件数据。 |

### 伪代码

1. 如果满足 `ctx.BodyMassRevisions == null || ctx.JointStore == null || globalJointId < 0`，进入条件分支。
2. 返回 `void`.
3. 更新 `int gCap`.
4. 如果满足 `(uint)globalJointId >= (uint)gCap`，进入条件分支。
5. 返回 `void`.
6. 更新 `int* sa`.
7. 更新 `int* sb`.
8. 更新 `int revCap`.
9. 更新 `ushort curA`.
10. 更新 `ushort curB`.
11. 更新 `int snapA`.
12. 更新 `int snapB`.
13. 更新 `bool dirty`.
14. 如果满足 `!dirty`，进入条件分支。

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[ContactSolverContext](ContactSolverContext.md), [JointGlobalFields](JointGlobalFields.md), [JointStore](JointStore.md), [JointType](JointType.md)

## ZeroAllJointImpulseColumns

- 签名:

```csharp
static void ZeroAllJointImpulseColumns(JointType jt, SideStoreBlock* pool, int poolLocal)
```

- 源码位置: [Solver/JointSolverFunc.cs:68](../Solver/JointSolverFunc.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `jt` | [JointType](JointType.md) | 调用方传入的业务参数。 |
| `pool` | SideStoreBlock* | 调用方传入的业务参数。 |
| `poolLocal` | int | 调用方传入的业务参数。 |

### 伪代码

1. 调用 `switch(...)`.
2. 执行 `case JointType.Distance:`.
3. 更新 `((long*)pool->GetArrayRaw(DistanceJointColumns.Impulse))[poolLocal]`.
4. 更新 `((long*)pool->GetArrayRaw(DistanceJointColumns.ImpulseLower))[poolLocal]`.
5. 更新 `((long*)pool->GetArrayRaw(DistanceJointColumns.ImpulseUpper))[poolLocal]`.
6. 执行 `break;`.
7. 执行 `case JointType.Revolute:`.
8. 更新 `((long*)pool->GetArrayRaw(RevoluteJointColumns.ImpulseX))[poolLocal]`.
9. 更新 `((long*)pool->GetArrayRaw(RevoluteJointColumns.ImpulseY))[poolLocal]`.
10. 更新 `((long*)pool->GetArrayRaw(RevoluteJointColumns.SpringImpulse))[poolLocal]`.
11. 更新 `((long*)pool->GetArrayRaw(RevoluteJointColumns.MotorImpulse))[poolLocal]`.
12. 更新 `((long*)pool->GetArrayRaw(RevoluteJointColumns.LowerImpulse))[poolLocal]`.
13. 更新 `((long*)pool->GetArrayRaw(RevoluteJointColumns.UpperImpulse))[poolLocal]`.
14. 执行 `break;`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[DistanceJointColumns](DistanceJointColumns.md), [JointType](JointType.md), [MotorJointColumns](MotorJointColumns.md), [MouseJointColumns](MouseJointColumns.md), [PrismaticJointColumns](PrismaticJointColumns.md), [RevoluteJointColumns](RevoluteJointColumns.md), [WeldJointColumns](WeldJointColumns.md), [WheelJointColumns](WheelJointColumns.md)

## PrepareJointsForIsland

- 签名:

```csharp
public static void PrepareJointsForIsland( ref ContactSolverContext ctx, IslandConstraintGraph* graph, int simStartIndex, FP invH)
```

- 源码位置: [Solver/JointSolverFunc.cs:126](../Solver/JointSolverFunc.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `ctx` | ref [ContactSolverContext](ContactSolverContext.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| `graph` | [IslandConstraintGraph](IslandConstraintGraph.md)* | 调用方传入的业务参数。 |
| `simStartIndex` | int | 句柄或标识，用于定位存储记录。 |
| `invH` | [FP](FP.md) | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `_`.
2. 如果满足 `ctx.JointStore == null || ctx.BodyCold == null || ctx.EntityToSim == null`，进入条件分支。
3. 返回 `void`.
4. 更新 `bool warmStartEnabled`.
5. 更新 `JointWarmStartCache* cacheBuf`.
6. 循环处理 `for (int ci = 0; ci < IslandConstraintGraph.MaxColorCount; ci++)`.
7. 更新 `ref GraphColor col`.
8. 如果满足 `!col.JointWorkItems.IsCreated`，进入条件分支。
9. 调用 `col.JointWorkItems.Clear(...)`.
10. 执行 `bool isOverflow = (ci == IslandConstraintGraph.OverflowIndex);`.
11. 如果满足 `!isOverflow && col.JointConstraints.IsCreated`，进入条件分支。
12. 调用 `col.JointConstraints.Clear(...)`.
13. 更新 `ref GraphColorJoints jc`.
14. 如果满足 `jc.Count == 0`，进入条件分支。

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[BodyStateSoA](BodyStateSoA.md), [ContactSolverContext](ContactSolverContext.md), [FP](FP.md), [GraphColor](GraphColor.md), [GraphColorJoints](GraphColorJoints.md), [IslandConstraintGraph](IslandConstraintGraph.md), [JointConstraintFPW4](JointConstraintFPW4.md), [JointPoolCommonFields](JointPoolCommonFields.md), [JointStore](JointStore.md), [JointType](JointType.md), [JointUserFlags](JointUserFlags.md), [JointWarmStartCache](JointWarmStartCache.md), [JointWarmStartCacheBuilder](JointWarmStartCacheBuilder.md), [JointWorkItem](JointWorkItem.md)

## UnwindAngle

- 签名:

```csharp
static FP UnwindAngle(FP a)
```

- 源码位置: [Solver/JointSolverFunc.cs:277](../Solver/JointSolverFunc.cs)
- 返回值: `[FP](FP.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `a` | [FP](FP.md) | 调用方传入的业务参数。 |

### 伪代码

1. 循环处理 `while (a > FP.Pi) a -= FP.PiTimes2;`.
2. 循环处理 `while (a < -FP.Pi) a += FP.PiTimes2;`.
3. 返回 `a`.

### 代码注解

- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[FP](FP.md)

## PrepareDistance

- 签名:

```csharp
static void PrepareDistance( ref ContactSolverContext ctx, SideStoreBlock* pool, int pl, int simA, int simB, int entityA, int entityB, FP invH)
```

- 源码位置: [Solver/JointSolverFunc.cs:288](../Solver/JointSolverFunc.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `ctx` | ref [ContactSolverContext](ContactSolverContext.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| `pool` | SideStoreBlock* | 调用方传入的业务参数。 |
| `pl` | int | 调用方传入的业务参数。 |
| `simA` | int | 调用方传入的业务参数。 |
| `simB` | int | 调用方传入的业务参数。 |
| `entityA` | int | ECS 实体或实体索引，用于定位组件数据。 |
| `entityB` | int | ECS 实体或实体索引，用于定位组件数据。 |
| `invH` | [FP](FP.md) | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `FVector2 wa`.
2. 调用 `FP.FromRaw(...)`.
3. 调用 `FP.FromRaw(...)`.
4. 更新 `FVector2 wb`.
5. 调用 `FP.FromRaw(...)`.
6. 调用 `FP.FromRaw(...)`.
7. 更新 `FVector2 d`.
8. 更新 `FVector2 u`.
9. 如果满足 `u.LengthSquared() < FP.FromFloat(1e-12f)`，进入条件分支。
10. 更新 `u`.
11. 更新 `((long*)pool->GetArrayRaw(DistanceJointColumns.WorldAnchorAX))[pl]`.
12. 更新 `((long*)pool->GetArrayRaw(DistanceJointColumns.WorldAnchorAY))[pl]`.
13. 更新 `((long*)pool->GetArrayRaw(DistanceJointColumns.WorldAnchorBX))[pl]`.
14. 更新 `((long*)pool->GetArrayRaw(DistanceJointColumns.WorldAnchorBY))[pl]`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[BodyStateSoA](BodyStateSoA.md), [ContactSolverContext](ContactSolverContext.md), [DistanceJointColumns](DistanceJointColumns.md), [DistanceJointConfig](DistanceJointConfig.md), [FMath](FMath.md), [FP](FP.md), [FVector2](FVector2.md), [Softness](Softness.md)

## PrepareRevolute

- 签名:

```csharp
static void PrepareRevolute( ref ContactSolverContext ctx, SideStoreBlock* pool, int pl, int simA, int simB, int entityA, int entityB, FP invH)
```

- 源码位置: [Solver/JointSolverFunc.cs:352](../Solver/JointSolverFunc.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `ctx` | ref [ContactSolverContext](ContactSolverContext.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| `pool` | SideStoreBlock* | 调用方传入的业务参数。 |
| `pl` | int | 调用方传入的业务参数。 |
| `simA` | int | 调用方传入的业务参数。 |
| `simB` | int | 调用方传入的业务参数。 |
| `entityA` | int | ECS 实体或实体索引，用于定位组件数据。 |
| `entityB` | int | ECS 实体或实体索引，用于定位组件数据。 |
| `invH` | [FP](FP.md) | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `_`.
2. 更新 `FVector2 wa`.
3. 调用 `FP.FromRaw(...)`.
4. 调用 `FP.FromRaw(...)`.
5. 更新 `FVector2 wb`.
6. 调用 `FP.FromRaw(...)`.
7. 调用 `FP.FromRaw(...)`.
8. 更新 `FVector2 comA`.
9. 更新 `FVector2 comB`.
10. 更新 `FVector2 anchorA`.
11. 更新 `FVector2 anchorB`.
12. 更新 `FVector2 deltaCenter`.
13. 调用 `GetBodyWorldPose(...)`.
14. 调用 `GetBodyWorldPose(...)`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[BodyStateSoA](BodyStateSoA.md), [ContactSolverContext](ContactSolverContext.md), [FMath](FMath.md), [FP](FP.md), [FVector2](FVector2.md), [RevoluteJointColumns](RevoluteJointColumns.md), [Rot](Rot.md), [Softness](Softness.md)

## PreparePrismatic

- 签名:

```csharp
static void PreparePrismatic( ref ContactSolverContext ctx, SideStoreBlock* pool, int pl, int simA, int simB, int entityA, int entityB, FP invH)
```

- 源码位置: [Solver/JointSolverFunc.cs:430](../Solver/JointSolverFunc.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `ctx` | ref [ContactSolverContext](ContactSolverContext.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| `pool` | SideStoreBlock* | 调用方传入的业务参数。 |
| `pl` | int | 调用方传入的业务参数。 |
| `simA` | int | 调用方传入的业务参数。 |
| `simB` | int | 调用方传入的业务参数。 |
| `entityA` | int | ECS 实体或实体索引，用于定位组件数据。 |
| `entityB` | int | ECS 实体或实体索引，用于定位组件数据。 |
| `invH` | [FP](FP.md) | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `FP lax`.
2. 更新 `FP lay`.
3. 更新 `FVector2 wAxis`.
4. 更新 `wAxis`.
5. 如果满足 `wAxis.LengthSquared() < FP.FromFloat(1e-16f)`，进入条件分支。
6. 更新 `wAxis`.
7. 更新 `FVector2 u`.
8. 更新 `FVector2 wa`.
9. 调用 `FP.FromRaw(...)`.
10. 调用 `FP.FromRaw(...)`.
11. 更新 `FVector2 wb`.
12. 调用 `FP.FromRaw(...)`.
13. 调用 `FP.FromRaw(...)`.
14. 更新 `FVector2 d`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[BodyStateSoA](BodyStateSoA.md), [ContactSolverContext](ContactSolverContext.md), [FMath](FMath.md), [FP](FP.md), [FVector2](FVector2.md), [PrismaticJointColumns](PrismaticJointColumns.md)

## PrepareWeld

- 签名:

```csharp
static void PrepareWeld( ref ContactSolverContext ctx, SideStoreBlock* pool, int pl, int simA, int simB, int entityA, int entityB, FP invH)
```

- 源码位置: [Solver/JointSolverFunc.cs:479](../Solver/JointSolverFunc.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `ctx` | ref [ContactSolverContext](ContactSolverContext.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| `pool` | SideStoreBlock* | 调用方传入的业务参数。 |
| `pl` | int | 调用方传入的业务参数。 |
| `simA` | int | 调用方传入的业务参数。 |
| `simB` | int | 调用方传入的业务参数。 |
| `entityA` | int | ECS 实体或实体索引，用于定位组件数据。 |
| `entityB` | int | ECS 实体或实体索引，用于定位组件数据。 |
| `invH` | [FP](FP.md) | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `_`.
2. 更新 `FVector2 wa`.
3. 调用 `FP.FromRaw(...)`.
4. 调用 `FP.FromRaw(...)`.
5. 更新 `FVector2 wb`.
6. 调用 `FP.FromRaw(...)`.
7. 调用 `FP.FromRaw(...)`.
8. 更新 `FVector2 comA`.
9. 更新 `FVector2 comB`.
10. 更新 `FVector2 anchorA`.
11. 更新 `FVector2 anchorB`.
12. 更新 `FVector2 deltaCenter`.
13. 调用 `GetBodyWorldPose(...)`.
14. 调用 `GetBodyWorldPose(...)`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[BodyStateSoA](BodyStateSoA.md), [ContactSolverContext](ContactSolverContext.md), [FMath](FMath.md), [FP](FP.md), [FVector2](FVector2.md), [Rot](Rot.md), [Softness](Softness.md), [WeldJointColumns](WeldJointColumns.md)

## PrepareWheel

- 签名:

```csharp
static void PrepareWheel( ref ContactSolverContext ctx, SideStoreBlock* pool, int pl, int simA, int simB, int entityA, int entityB, FP invH)
```

- 源码位置: [Solver/JointSolverFunc.cs:547](../Solver/JointSolverFunc.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `ctx` | ref [ContactSolverContext](ContactSolverContext.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| `pool` | SideStoreBlock* | 调用方传入的业务参数。 |
| `pl` | int | 调用方传入的业务参数。 |
| `simA` | int | 调用方传入的业务参数。 |
| `simB` | int | 调用方传入的业务参数。 |
| `entityA` | int | ECS 实体或实体索引，用于定位组件数据。 |
| `entityB` | int | ECS 实体或实体索引，用于定位组件数据。 |
| `invH` | [FP](FP.md) | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `_`.
2. 更新 `FVector2 wa`.
3. 调用 `FP.FromRaw(...)`.
4. 调用 `FP.FromRaw(...)`.
5. 更新 `FVector2 wb`.
6. 调用 `FP.FromRaw(...)`.
7. 调用 `FP.FromRaw(...)`.
8. 更新 `FVector2 comA`.
9. 更新 `FVector2 comB`.
10. 更新 `FVector2 anchorA`.
11. 更新 `FVector2 anchorB`.
12. 更新 `FVector2 deltaCenter`.
13. 调用 `GetBodyWorldPose(...)`.
14. 更新 `FP localAxisX`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[BodyStateSoA](BodyStateSoA.md), [ContactSolverContext](ContactSolverContext.md), [FMath](FMath.md), [FP](FP.md), [FVector2](FVector2.md), [Rot](Rot.md), [Softness](Softness.md), [WheelJointColumns](WheelJointColumns.md)

## PrepareMotor

- 签名:

```csharp
static void PrepareMotor( ref ContactSolverContext ctx, SideStoreBlock* pool, int pl, int simA, int simB, int entityA, int entityB, FP invH)
```

- 源码位置: [Solver/JointSolverFunc.cs:654](../Solver/JointSolverFunc.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `ctx` | ref [ContactSolverContext](ContactSolverContext.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| `pool` | SideStoreBlock* | 调用方传入的业务参数。 |
| `pl` | int | 调用方传入的业务参数。 |
| `simA` | int | 调用方传入的业务参数。 |
| `simB` | int | 调用方传入的业务参数。 |
| `entityA` | int | ECS 实体或实体索引，用于定位组件数据。 |
| `entityB` | int | ECS 实体或实体索引，用于定位组件数据。 |
| `invH` | [FP](FP.md) | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `_`.
2. 调用 `GetBodyWorldPose(...)`.
3. 调用 `GetBodyWorldPose(...)`.
4. 更新 `FVector2 comA`.
5. 更新 `FVector2 comB`.
6. 更新 `FP linOx`.
7. 更新 `FP linOy`.
8. 更新 `FP angularOff`.
9. 更新 `FVector2 worldOff`.
10. 更新 `FVector2 deltaCenter`.
11. 更新 `FP deltaAngle`.
12. 调用 `FP.FromRaw(...)`.
13. 调用 `FP.FromRaw(...)`.
14. 调用 `FP.FromRaw(...)`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[BodyStateSoA](BodyStateSoA.md), [ContactSolverContext](ContactSolverContext.md), [FMath](FMath.md), [FP](FP.md), [FVector2](FVector2.md), [MotorJointColumns](MotorJointColumns.md), [Rot](Rot.md)

## PrepareMouse

- 签名:

```csharp
static void PrepareMouse( ref ContactSolverContext ctx, SideStoreBlock* pool, int pl, int simA, int simB, int entityA, int entityB, FP invH)
```

- 源码位置: [Solver/JointSolverFunc.cs:735](../Solver/JointSolverFunc.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `ctx` | ref [ContactSolverContext](ContactSolverContext.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| `pool` | SideStoreBlock* | 调用方传入的业务参数。 |
| `pl` | int | 调用方传入的业务参数。 |
| `simA` | int | 调用方传入的业务参数。 |
| `simB` | int | 调用方传入的业务参数。 |
| `entityA` | int | ECS 实体或实体索引，用于定位组件数据。 |
| `entityB` | int | ECS 实体或实体索引，用于定位组件数据。 |
| `invH` | [FP](FP.md) | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `_`.
2. 更新 `_`.
3. 更新 `_`.
4. 更新 `FP lax`.
5. 更新 `FP lay`.
6. 更新 `FVector2 wb`.
7. 更新 `FVector2 comB`.
8. 更新 `FVector2 anchorB`.
9. 更新 `FP tx`.
10. 更新 `FP ty`.
11. 更新 `FVector2 deltaCenter`.
12. 调用 `FP.FromRaw(...)`.
13. 调用 `FP.FromRaw(...)`.
14. 更新 `FP rBx`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[BodyStateSoA](BodyStateSoA.md), [ContactSolverContext](ContactSolverContext.md), [FP](FP.md), [FVector2](FVector2.md), [MouseJointColumns](MouseJointColumns.md), [Softness](Softness.md)

## Solve22

- 签名:

```csharp
static FVector2 Solve22(FP k11, FP k12, FP k22, FVector2 b)
```

- 源码位置: [Solver/JointSolverFunc.cs:821](../Solver/JointSolverFunc.cs)
- 返回值: `[FVector2](FVector2.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `k11` | [FP](FP.md) | 调用方传入的业务参数。 |
| `k12` | [FP](FP.md) | 调用方传入的业务参数。 |
| `k22` | [FP](FP.md) | 调用方传入的业务参数。 |
| `b` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `FP det`.
2. 如果满足 `FP.Abs(det) < FP.FromRaw(4L)`，进入条件分支。
3. 返回 `FVector2.Zero`.
4. 更新 `FP invDet`.
5. 返回 `new FVector2(`.
6. 执行 `invDet * (k22 * b.X - k12 * b.Y),`.
7. 执行 `invDet * (k11 * b.Y - k12 * b.X));`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[FP](FP.md), [FVector2](FVector2.md)

## TryReadPhysTransformFromEcs

- 签名:

```csharp
static bool TryReadPhysTransformFromEcs( EntityStore* entityStore, Archetype* archetypes, int transformBitIndex, int entityIndex, out FVector2 pos, out Rot rot)
```

- 源码位置: [Solver/JointSolverFunc.cs:843](../Solver/JointSolverFunc.cs)
- 返回值: `bool`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `entityStore` | EntityStore* | ECS 实体或实体索引，用于定位组件数据。 |
| `archetypes` | Archetype* | 调用方传入的业务参数。 |
| `transformBitIndex` | int | 句柄或标识，用于定位存储记录。 |
| `entityIndex` | int | ECS 实体或实体索引，用于定位组件数据。 |
| `pos` | out [FVector2](FVector2.md) | `out` 参数，方法会在返回前写入结果。 |
| `rot` | out [Rot](Rot.md) | `out` 参数，方法会在返回前写入结果。 |

### 伪代码

1. 更新 `pos`.
2. 更新 `rot`.
3. 如果满足 `entityStore == null || archetypes == null || entityIndex <= 0`，进入条件分支。
4. 返回 `false`.
5. 更新 `EntityInfo* info`.
6. 如果满足 `info->ArchetypeIndex < 0`，进入条件分支。
7. 返回 `false`.
8. 更新 `Archetype* arch`.
9. 如果满足 `!arch->Signature.Has(transformBitIndex)`，进入条件分支。
10. 返回 `false`.
11. 更新 `byte* chunkBuf`.
12. 更新 `int row`.
13. 更新 `int xfLocal`.
14. 更新 `int xfField`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[FP](FP.md), [FVector2](FVector2.md), [Rot](Rot.md)

## GetBodyWorldPose

- 签名:

```csharp
static void GetBodyWorldPose(ref ContactSolverContext ctx, int simIdx, int entityIdx, out FVector2 pos, out Rot rot)
```

- 源码位置: [Solver/JointSolverFunc.cs:885](../Solver/JointSolverFunc.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `ctx` | ref [ContactSolverContext](ContactSolverContext.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| `simIdx` | int | 句柄或标识，用于定位存储记录。 |
| `entityIdx` | int | ECS 实体或实体索引，用于定位组件数据。 |
| `pos` | out [FVector2](FVector2.md) | `out` 参数，方法会在返回前写入结果。 |
| `rot` | out [Rot](Rot.md) | `out` 参数，方法会在返回前写入结果。 |

### 伪代码

1. 如果满足 `simIdx != BodyStateSoA.NullSimIndex`，进入条件分支。
2. 更新 `ref readonly BodySimSoA sim`.
3. 更新 `pos`.
4. 更新 `rot`.
5. 返回 `void`.
6. 如果满足 `TryReadPhysTransformFromEcs(ctx.EntityStore, ctx.Archetypes, ctx.TransformBitIndex, entityIdx, out pos, out rot)`，进入条件分支。
7. 返回 `void`.
8. 更新 `pos`.
9. 更新 `rot`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[BodySimSoA](BodySimSoA.md), [BodyStateSoA](BodyStateSoA.md), [ContactSolverContext](ContactSolverContext.md), [FP](FP.md), [FVector2](FVector2.md), [Rot](Rot.md)

## RotateLocalToWorld

- 签名:

```csharp
static FVector2 RotateLocalToWorld(ref ContactSolverContext ctx, int simIdx, int entityIdx, FP lx, FP ly)
```

- 源码位置: [Solver/JointSolverFunc.cs:908](../Solver/JointSolverFunc.cs)
- 返回值: `[FVector2](FVector2.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `ctx` | ref [ContactSolverContext](ContactSolverContext.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| `simIdx` | int | 句柄或标识，用于定位存储记录。 |
| `entityIdx` | int | ECS 实体或实体索引，用于定位组件数据。 |
| `lx` | [FP](FP.md) | 调用方传入的业务参数。 |
| `ly` | [FP](FP.md) | 调用方传入的业务参数。 |

### 伪代码

1. 调用 `GetBodyWorldPose(...)`.
2. 返回 `FMath.RotateVector(rot, new FVector2(lx, ly))`.

### 代码注解

- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[ContactSolverContext](ContactSolverContext.md), [FMath](FMath.md), [FP](FP.md), [FVector2](FVector2.md), [Rot](Rot.md)

## TransformWorldAnchor

- 签名:

```csharp
static FVector2 TransformWorldAnchor( ref ContactSolverContext ctx, int simIdx, int entityIdx, FP localAx, FP localAy)
```

- 源码位置: [Solver/JointSolverFunc.cs:923](../Solver/JointSolverFunc.cs)
- 返回值: `[FVector2](FVector2.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `ctx` | ref [ContactSolverContext](ContactSolverContext.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| `simIdx` | int | 句柄或标识，用于定位存储记录。 |
| `entityIdx` | int | ECS 实体或实体索引，用于定位组件数据。 |
| `localAx` | [FP](FP.md) | 调用方传入的业务参数。 |
| `localAy` | [FP](FP.md) | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `SideStoreBlock* bodyCold`.
2. 更新 `FP lcX`.
3. 更新 `FP lcY`.
4. 更新 `FVector2 local`.
5. 调用 `GetBodyWorldPose(...)`.
6. 返回 `pos + FMath.RotateVector(rot, local)`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[BodyColdFields](BodyColdFields.md), [ContactSolverContext](ContactSolverContext.md), [FMath](FMath.md), [FP](FP.md), [FVector2](FVector2.md), [Rot](Rot.md)

## CenterOfMass

- 签名:

```csharp
static FVector2 CenterOfMass(ref ContactSolverContext ctx, int simIdx, int entityIdx)
```

- 源码位置: [Solver/JointSolverFunc.cs:947](../Solver/JointSolverFunc.cs)
- 返回值: `[FVector2](FVector2.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `ctx` | ref [ContactSolverContext](ContactSolverContext.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| `simIdx` | int | 句柄或标识，用于定位存储记录。 |
| `entityIdx` | int | ECS 实体或实体索引，用于定位组件数据。 |

### 伪代码

1. 更新 `SideStoreBlock* bodyCold`.
2. 更新 `FP lcX`.
3. 更新 `FP lcY`.
4. 调用 `GetBodyWorldPose(...)`.
5. 返回 `pos + FMath.RotateVector(rot, new FVector2(lcX, lcY))`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[BodyColdFields](BodyColdFields.md), [ContactSolverContext](ContactSolverContext.md), [FMath](FMath.md), [FP](FP.md), [FVector2](FVector2.md), [Rot](Rot.md)

## ApplyImpulsePair

- 签名:

```csharp
static void ApplyImpulsePair( ref ContactSolverContext ctx, int simA, int simB, int entityA, int entityB, FVector2 worldAnchorA, FVector2 worldAnchorB, FVector2 pWorld)
```

- 源码位置: [Solver/JointSolverFunc.cs:963](../Solver/JointSolverFunc.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `ctx` | ref [ContactSolverContext](ContactSolverContext.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| `simA` | int | 调用方传入的业务参数。 |
| `simB` | int | 调用方传入的业务参数。 |
| `entityA` | int | ECS 实体或实体索引，用于定位组件数据。 |
| `entityB` | int | ECS 实体或实体索引，用于定位组件数据。 |
| `worldAnchorA` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |
| `worldAnchorB` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |
| `pWorld` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `ref BodyStateSoA st`.
2. 更新 `ref readonly BodySimSoA sim`.
3. 如果满足 `simA != BodyStateSoA.NullSimIndex`，进入条件分支。
4. 更新 `FP im`.
5. 更新 `FP ii`.
6. 更新 `FVector2 comA`.
7. 更新 `FVector2 ra`.
8. 更新 `st.VelocityX[simA] -`.
9. 更新 `st.VelocityY[simA] -`.
10. 更新 `st.AngularVelocity[simA] -`.
11. 如果满足 `simB != BodyStateSoA.NullSimIndex`，进入条件分支。
12. 更新 `FP im`.
13. 更新 `FP ii`.
14. 更新 `FVector2 comB`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[BodySimSoA](BodySimSoA.md), [BodyStateSoA](BodyStateSoA.md), [ContactSolverContext](ContactSolverContext.md), [FMath](FMath.md), [FP](FP.md), [FVector2](FVector2.md)

## ApplyAngularImpulsePair

- 签名:

```csharp
static void ApplyAngularImpulsePair( ref BodyStateSoA st, in BodySimSoA sim, int simA, int simB, FP lambda)
```

- 源码位置: [Solver/JointSolverFunc.cs:1001](../Solver/JointSolverFunc.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `st` | ref [BodyStateSoA](BodyStateSoA.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| `sim` | in [BodySimSoA](BodySimSoA.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `simA` | int | 调用方传入的业务参数。 |
| `simB` | int | 调用方传入的业务参数。 |
| `lambda` | [FP](FP.md) | 调用方传入的业务参数。 |

### 伪代码

1. 如果满足 `simA != BodyStateSoA.NullSimIndex`，进入条件分支。
2. 更新 `st.AngularVelocity[simA] -`.
3. 如果满足 `simB != BodyStateSoA.NullSimIndex`，进入条件分支。
4. 更新 `st.AngularVelocity[simB] +`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[BodySimSoA](BodySimSoA.md), [BodyStateSoA](BodyStateSoA.md), [FP](FP.md)

## ScalarLinearJv

- 签名:

```csharp
static FP ScalarLinearJv( ref BodyStateSoA st, int simA, int simB, FVector2 ra, FVector2 rb, FVector2 u)
```

- 源码位置: [Solver/JointSolverFunc.cs:1017](../Solver/JointSolverFunc.cs)
- 返回值: `[FP](FP.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `st` | ref [BodyStateSoA](BodyStateSoA.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| `simA` | int | 调用方传入的业务参数。 |
| `simB` | int | 调用方传入的业务参数。 |
| `ra` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |
| `rb` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |
| `u` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `FP vAx`.
2. 更新 `FP vAy`.
3. 更新 `FP wA`.
4. 更新 `FP vBx`.
5. 更新 `FP vBy`.
6. 更新 `FP wB`.
7. 更新 `FP jvA`.
8. 更新 `FP jvB`.
9. 返回 `jvB - jvA`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[BodyStateSoA](BodyStateSoA.md), [FMath](FMath.md), [FP](FP.md), [FVector2](FVector2.md)

## WarmStartJointItem

- 签名:

```csharp
public static void WarmStartJointItem( ref ContactSolverContext ctx, in JointWorkItem item, FP warmScale)
```

- 源码位置: [Solver/JointSolverFunc.cs:1040](../Solver/JointSolverFunc.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `ctx` | ref [ContactSolverContext](ContactSolverContext.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| `item` | in [JointWorkItem](JointWorkItem.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `warmScale` | [FP](FP.md) | 调用方传入的业务参数。 |

### 伪代码

1. 如果满足 `ctx.JointStore == null`，进入条件分支。
2. 更新 `SideStoreBlock* pool`.
3. 更新 `int pl`.
4. 更新 `int ea`.
5. 更新 `int eb`.
6. 调用 `switch(...)`.
7. 执行 `case JointType.Distance:`.
8. 更新 `FVector2 wa`.
9. 调用 `FP.FromRaw(...)`.
10. 调用 `FP.FromRaw(...)`.
11. 更新 `FVector2 wb`.
12. 调用 `FP.FromRaw(...)`.
13. 调用 `FP.FromRaw(...)`.
14. 更新 `FVector2 d`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[BodySimSoA](BodySimSoA.md), [BodyStateSoA](BodyStateSoA.md), [ContactSolverContext](ContactSolverContext.md), [DistanceJointColumns](DistanceJointColumns.md), [FMath](FMath.md), [FP](FP.md), [FVector2](FVector2.md), [JointPoolCommonFields](JointPoolCommonFields.md), [JointStore](JointStore.md), [JointType](JointType.md), [JointWorkItem](JointWorkItem.md), [MotorJointColumns](MotorJointColumns.md), [PrismaticJointColumns](PrismaticJointColumns.md), [RevoluteJointColumns](RevoluteJointColumns.md), [Rot](Rot.md)

## WarmStartWeld

- 签名:

```csharp
static void WarmStartWeld( ref ContactSolverContext ctx, SideStoreBlock* pool, int pl, in JointWorkItem item, int ea, int eb, FP warmScale)
```

- 源码位置: [Solver/JointSolverFunc.cs:1207](../Solver/JointSolverFunc.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `ctx` | ref [ContactSolverContext](ContactSolverContext.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| `pool` | SideStoreBlock* | 调用方传入的业务参数。 |
| `pl` | int | 调用方传入的业务参数。 |
| `item` | in [JointWorkItem](JointWorkItem.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `ea` | int | 调用方传入的业务参数。 |
| `eb` | int | 调用方传入的业务参数。 |
| `warmScale` | [FP](FP.md) | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `FVector2 wa`.
2. 调用 `FP.FromRaw(...)`.
3. 调用 `FP.FromRaw(...)`.
4. 更新 `FVector2 wb`.
5. 调用 `FP.FromRaw(...)`.
6. 调用 `FP.FromRaw(...)`.
7. 更新 `FP ix`.
8. 更新 `FP iy`.
9. 更新 `FP ia`.
10. 调用 `ApplyImpulsePair(...)`.
11. 调用 `ApplyAngularImpulsePair(...)`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[ContactSolverContext](ContactSolverContext.md), [FP](FP.md), [FVector2](FVector2.md), [JointWorkItem](JointWorkItem.md), [WeldJointColumns](WeldJointColumns.md)

## WarmStartWheel

- 签名:

```csharp
static void WarmStartWheel( ref ContactSolverContext ctx, SideStoreBlock* pool, int pl, in JointWorkItem item, int ea, int eb, FP warmScale)
```

- 源码位置: [Solver/JointSolverFunc.cs:1234](../Solver/JointSolverFunc.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `ctx` | ref [ContactSolverContext](ContactSolverContext.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| `pool` | SideStoreBlock* | 调用方传入的业务参数。 |
| `pl` | int | 调用方传入的业务参数。 |
| `item` | in [JointWorkItem](JointWorkItem.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `ea` | int | 调用方传入的业务参数。 |
| `eb` | int | 调用方传入的业务参数。 |
| `warmScale` | [FP](FP.md) | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `_`.
2. 更新 `_`.
3. 更新 `ref BodyStateSoA st`.
4. 更新 `ref readonly BodySimSoA bsim`.
5. 更新 `int simA`.
6. 更新 `int simB`.
7. 更新 `FP springI`.
8. 更新 `FP lowerI`.
9. 更新 `FP upperI`.
10. 更新 `FP axialImpulse`.
11. 更新 `FP motorImpulseScaled`.
12. 更新 `FP perpImpulseScaled`.
13. 更新 `FVector2 anchorA`.
14. 调用 `FP.FromRaw(...)`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[BodySimSoA](BodySimSoA.md), [BodyStateSoA](BodyStateSoA.md), [ContactSolverContext](ContactSolverContext.md), [FMath](FMath.md), [FP](FP.md), [FVector2](FVector2.md), [JointWorkItem](JointWorkItem.md), [Rot](Rot.md), [WheelJointColumns](WheelJointColumns.md)

## WarmStartMouse

- 签名:

```csharp
static void WarmStartMouse( ref ContactSolverContext ctx, SideStoreBlock* pool, int pl, in JointWorkItem item, int ea, int eb, FP warmScale)
```

- 源码位置: [Solver/JointSolverFunc.cs:1338](../Solver/JointSolverFunc.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `ctx` | ref [ContactSolverContext](ContactSolverContext.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| `pool` | SideStoreBlock* | 调用方传入的业务参数。 |
| `pl` | int | 调用方传入的业务参数。 |
| `item` | in [JointWorkItem](JointWorkItem.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `ea` | int | 调用方传入的业务参数。 |
| `eb` | int | 调用方传入的业务参数。 |
| `warmScale` | [FP](FP.md) | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `_`.
2. 更新 `_`.
3. 更新 `ref BodyStateSoA st`.
4. 更新 `ref readonly BodySimSoA bsim`.
5. 更新 `int simB`.
6. 如果满足 `simB == BodyStateSoA.NullSimIndex`，进入条件分支。
7. 返回 `void`.
8. 更新 `FP abx`.
9. 更新 `FP aby`.
10. 更新 `FP dcB`.
11. 更新 `FP dsB`.
12. 更新 `FP rBx`.
13. 更新 `FP rBy`.
14. 更新 `FP linImpX`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[BodySimSoA](BodySimSoA.md), [BodyStateSoA](BodyStateSoA.md), [ContactSolverContext](ContactSolverContext.md), [FP](FP.md), [JointWorkItem](JointWorkItem.md), [MouseJointColumns](MouseJointColumns.md)

## SolveJointItem

- 签名:

```csharp
public static void SolveJointItem(ref ContactSolverContext ctx, in JointWorkItem item, bool useBias)
```

- 源码位置: [Solver/JointSolverFunc.cs:1382](../Solver/JointSolverFunc.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `ctx` | ref [ContactSolverContext](ContactSolverContext.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| `item` | in [JointWorkItem](JointWorkItem.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `useBias` | bool | 调用方传入的业务参数。 |

### 伪代码

1. 如果满足 `ctx.JointStore == null`，进入条件分支。
2. 更新 `SideStoreBlock* pool`.
3. 更新 `int pl`.
4. 更新 `int ea`.
5. 更新 `int eb`.
6. 调用 `switch(...)`.
7. 执行 `case JointType.Distance:`.
8. 调用 `SolveDistance(...)`.
9. 执行 `break;`.
10. 执行 `case JointType.Revolute:`.
11. 调用 `SolveRevolute(...)`.
12. 执行 `break;`.
13. 执行 `case JointType.Prismatic:`.
14. 调用 `SolvePrismatic(...)`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[ContactSolverContext](ContactSolverContext.md), [JointPoolCommonFields](JointPoolCommonFields.md), [JointStore](JointStore.md), [JointType](JointType.md), [JointWorkItem](JointWorkItem.md)

## SolveDistance

- 签名:

```csharp
static void SolveDistance(ref ContactSolverContext ctx, SideStoreBlock* pool, int pl, in JointWorkItem item, int ea, int eb, bool useBias)
```

- 源码位置: [Solver/JointSolverFunc.cs:1419](../Solver/JointSolverFunc.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `ctx` | ref [ContactSolverContext](ContactSolverContext.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| `pool` | SideStoreBlock* | 调用方传入的业务参数。 |
| `pl` | int | 调用方传入的业务参数。 |
| `item` | in [JointWorkItem](JointWorkItem.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `ea` | int | 调用方传入的业务参数。 |
| `eb` | int | 调用方传入的业务参数。 |
| `useBias` | bool | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `ref BodyStateSoA st`.
2. 更新 `int simA`.
3. 更新 `int simB`.
4. 更新 `FVector2 wa`.
5. 调用 `FP.FromRaw(...)`.
6. 调用 `FP.FromRaw(...)`.
7. 更新 `FVector2 wb`.
8. 调用 `FP.FromRaw(...)`.
9. 调用 `FP.FromRaw(...)`.
10. 更新 `FVector2 comA`.
11. 更新 `FVector2 comB`.
12. 更新 `FVector2 ra`.
13. 更新 `FVector2 rb`.
14. 更新 `FVector2 d`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[BodyStateSoA](BodyStateSoA.md), [ContactSolverContext](ContactSolverContext.md), [DistanceJointColumns](DistanceJointColumns.md), [DistanceJointConfig](DistanceJointConfig.md), [FMath](FMath.md), [FP](FP.md), [FVector2](FVector2.md), [JointWorkItem](JointWorkItem.md)

## SolveRevolute

- 签名:

```csharp
static void SolveRevolute( ref ContactSolverContext ctx, SideStoreBlock* pool, int pl, in JointWorkItem item, int ea, int eb, bool useBias)
```

- 源码位置: [Solver/JointSolverFunc.cs:1588](../Solver/JointSolverFunc.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `ctx` | ref [ContactSolverContext](ContactSolverContext.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| `pool` | SideStoreBlock* | 调用方传入的业务参数。 |
| `pl` | int | 调用方传入的业务参数。 |
| `item` | in [JointWorkItem](JointWorkItem.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `ea` | int | 调用方传入的业务参数。 |
| `eb` | int | 调用方传入的业务参数。 |
| `useBias` | bool | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `ref BodyStateSoA st`.
2. 更新 `int simA`.
3. 更新 `int simB`.
4. 更新 `FVector2 anchorA`.
5. 调用 `FP.FromRaw(...)`.
6. 调用 `FP.FromRaw(...)`.
7. 更新 `FVector2 anchorB`.
8. 调用 `FP.FromRaw(...)`.
9. 调用 `FP.FromRaw(...)`.
10. 更新 `FP deltaAngle`.
11. 更新 `FP axialMass`.
12. 更新 `bool enableSpring`.
13. 更新 `bool enableLimit`.
14. 更新 `bool enableMotor`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[BodyStateSoA](BodyStateSoA.md), [ContactSolverContext](ContactSolverContext.md), [FMath](FMath.md), [FP](FP.md), [FVector2](FVector2.md), [JointWorkItem](JointWorkItem.md), [RevoluteJointColumns](RevoluteJointColumns.md), [Rot](Rot.md)

## SolvePrismatic

- 签名:

```csharp
static void SolvePrismatic(ref ContactSolverContext ctx, SideStoreBlock* pool, int pl, in JointWorkItem item, int ea, int eb, bool useBias)
```

- 源码位置: [Solver/JointSolverFunc.cs:1787](../Solver/JointSolverFunc.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `ctx` | ref [ContactSolverContext](ContactSolverContext.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| `pool` | SideStoreBlock* | 调用方传入的业务参数。 |
| `pl` | int | 调用方传入的业务参数。 |
| `item` | in [JointWorkItem](JointWorkItem.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `ea` | int | 调用方传入的业务参数。 |
| `eb` | int | 调用方传入的业务参数。 |
| `useBias` | bool | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `_`.
2. 更新 `_`.
3. 更新 `ref BodyStateSoA st`.
4. 更新 `int simA`.
5. 更新 `int simB`.
6. 更新 `FVector2 anchorA`.
7. 调用 `FP.FromRaw(...)`.
8. 调用 `FP.FromRaw(...)`.
9. 更新 `FVector2 anchorB`.
10. 调用 `FP.FromRaw(...)`.
11. 调用 `FP.FromRaw(...)`.
12. 更新 `FVector2 deltaCenter`.
13. 调用 `FP.FromRaw(...)`.
14. 调用 `FP.FromRaw(...)`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[BodyStateSoA](BodyStateSoA.md), [ContactSolverContext](ContactSolverContext.md), [FMath](FMath.md), [FP](FP.md), [FVector2](FVector2.md), [JointWorkItem](JointWorkItem.md), [PrismaticJointColumns](PrismaticJointColumns.md), [Rot](Rot.md)

## SolveWeld

- 签名:

```csharp
static void SolveWeld(ref ContactSolverContext ctx, SideStoreBlock* pool, int pl, in JointWorkItem item, int ea, int eb, bool useBias)
```

- 源码位置: [Solver/JointSolverFunc.cs:2061](../Solver/JointSolverFunc.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `ctx` | ref [ContactSolverContext](ContactSolverContext.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| `pool` | SideStoreBlock* | 调用方传入的业务参数。 |
| `pl` | int | 调用方传入的业务参数。 |
| `item` | in [JointWorkItem](JointWorkItem.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `ea` | int | 调用方传入的业务参数。 |
| `eb` | int | 调用方传入的业务参数。 |
| `useBias` | bool | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `ref BodyStateSoA st`.
2. 更新 `FVector2 anchorA`.
3. 调用 `FP.FromRaw(...)`.
4. 调用 `FP.FromRaw(...)`.
5. 更新 `FVector2 anchorB`.
6. 调用 `FP.FromRaw(...)`.
7. 调用 `FP.FromRaw(...)`.
8. 更新 `FVector2 deltaCenter`.
9. 调用 `FP.FromRaw(...)`.
10. 调用 `FP.FromRaw(...)`.
11. 更新 `FP deltaAngle`.
12. 更新 `FP axialMass`.
13. 更新 `FP linearHz`.
14. 更新 `FP angularHz`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[BodyStateSoA](BodyStateSoA.md), [ContactSolverContext](ContactSolverContext.md), [FMath](FMath.md), [FP](FP.md), [FVector2](FVector2.md), [JointWorkItem](JointWorkItem.md), [Rot](Rot.md), [WeldJointColumns](WeldJointColumns.md)

## SolveWheel

- 签名:

```csharp
static void SolveWheel(ref ContactSolverContext ctx, SideStoreBlock* pool, int pl, in JointWorkItem item, int ea, int eb, bool useBias)
```

- 源码位置: [Solver/JointSolverFunc.cs:2164](../Solver/JointSolverFunc.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `ctx` | ref [ContactSolverContext](ContactSolverContext.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| `pool` | SideStoreBlock* | 调用方传入的业务参数。 |
| `pl` | int | 调用方传入的业务参数。 |
| `item` | in [JointWorkItem](JointWorkItem.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `ea` | int | 调用方传入的业务参数。 |
| `eb` | int | 调用方传入的业务参数。 |
| `useBias` | bool | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `_`.
2. 更新 `_`.
3. 更新 `ref BodyStateSoA st`.
4. 更新 `int simA`.
5. 更新 `int simB`.
6. 更新 `FVector2 anchorA`.
7. 调用 `FP.FromRaw(...)`.
8. 调用 `FP.FromRaw(...)`.
9. 更新 `FVector2 anchorB`.
10. 调用 `FP.FromRaw(...)`.
11. 调用 `FP.FromRaw(...)`.
12. 更新 `FVector2 deltaCenter`.
13. 调用 `FP.FromRaw(...)`.
14. 调用 `FP.FromRaw(...)`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[BodyStateSoA](BodyStateSoA.md), [ContactSolverContext](ContactSolverContext.md), [FMath](FMath.md), [FP](FP.md), [FVector2](FVector2.md), [JointWorkItem](JointWorkItem.md), [Rot](Rot.md), [WheelJointColumns](WheelJointColumns.md)

## SolveMotor

- 签名:

```csharp
static void SolveMotor(ref ContactSolverContext ctx, SideStoreBlock* pool, int pl, in JointWorkItem item, bool useBias)
```

- 源码位置: [Solver/JointSolverFunc.cs:2413](../Solver/JointSolverFunc.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `ctx` | ref [ContactSolverContext](ContactSolverContext.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| `pool` | SideStoreBlock* | 调用方传入的业务参数。 |
| `pl` | int | 调用方传入的业务参数。 |
| `item` | in [JointWorkItem](JointWorkItem.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `useBias` | bool | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `ref BodyStateSoA st`.
2. 更新 `ref readonly BodySimSoA bsim`.
3. 更新 `int simA`.
4. 更新 `int simB`.
5. 更新 `FP correction`.
6. 更新 `FP maxForce`.
7. 更新 `FP maxTorque`.
8. 更新 `FP deltaAngle`.
9. 更新 `FVector2 deltaCenter`.
10. 调用 `FP.FromRaw(...)`.
11. 调用 `FP.FromRaw(...)`.
12. 更新 `FP angularMass`.
13. 更新 `FP lXX`.
14. 更新 `FP lXY`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[BodySimSoA](BodySimSoA.md), [BodyStateSoA](BodyStateSoA.md), [ContactSolverContext](ContactSolverContext.md), [FMath](FMath.md), [FP](FP.md), [FVector2](FVector2.md), [JointWorkItem](JointWorkItem.md), [MotorJointColumns](MotorJointColumns.md)

## SolveMouse

- 签名:

```csharp
static void SolveMouse(ref ContactSolverContext ctx, SideStoreBlock* pool, int pl, in JointWorkItem item, int eb)
```

- 源码位置: [Solver/JointSolverFunc.cs:2514](../Solver/JointSolverFunc.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `ctx` | ref [ContactSolverContext](ContactSolverContext.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| `pool` | SideStoreBlock* | 调用方传入的业务参数。 |
| `pl` | int | 调用方传入的业务参数。 |
| `item` | in [JointWorkItem](JointWorkItem.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `eb` | int | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `_`.
2. 更新 `ref BodyStateSoA st`.
3. 更新 `ref readonly BodySimSoA bsim`.
4. 更新 `int simB`.
5. 如果满足 `simB == BodyStateSoA.NullSimIndex`，进入条件分支。
6. 返回 `void`.
7. 更新 `FP invMassB`.
8. 更新 `FP invIB`.
9. 更新 `FVector2 anchorBPrep`.
10. 调用 `FP.FromRaw(...)`.
11. 调用 `FP.FromRaw(...)`.
12. 更新 `FVector2 deltaCenter`.
13. 调用 `FP.FromRaw(...)`.
14. 调用 `FP.FromRaw(...)`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[BodySimSoA](BodySimSoA.md), [BodyStateSoA](BodyStateSoA.md), [ContactSolverContext](ContactSolverContext.md), [FP](FP.md), [FVector2](FVector2.md), [JointWorkItem](JointWorkItem.md), [MouseJointColumns](MouseJointColumns.md)
