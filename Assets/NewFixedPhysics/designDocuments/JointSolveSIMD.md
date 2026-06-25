# JointSolveSIMD

## 开头综述

- 类型: `class`
- 命名空间: `CustomECS.Physics`
- 说明: Stage B: Per-type [FPW4](FPW4.md) 4-wide 关节 Solve 内核集。 每个颜色内按  的 TypeStartOffsets 分段, 同类型 [0, count-count%4) 使用 SIMD 路径, 余尾调用 Stage A 标量路径。 与 Stage A 行为 bit-exact: 同一输入下输出 impulse 和 body velocity 完全一致。
- 源码位置:
  - [Solver/JointSolveSIMD.cs:25](../Solver/JointSolveSIMD.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `EnableStageBSimd` | bool | 静态缓存或全局共享数据。 |

### 方法参数总览

| 方法 | 参数 | 类型 | 注解 |
|---|---|---|---|
| [SolveOneColorPerType](#solveonecolorpertype) | `colorIndex` | int | 句柄或标识，用于定位存储记录。 |
| [SolveOneColorPerType](#solveonecolorpertype) | `graph` | [IslandConstraintGraph](IslandConstraintGraph.md)* | 调用方传入的业务参数。 |
| [SolveOneColorPerType](#solveonecolorpertype) | `ctx` | [ContactSolverContext](ContactSolverContext.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [SolveOneColorPerType](#solveonecolorpertype) | `useBias` | bool | 调用方传入的业务参数。 |
| [SolveDistanceJoints4Wide](#solvedistancejoints4wide) | `ctx` | [ContactSolverContext](ContactSolverContext.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [SolveDistanceJoints4Wide](#solvedistancejoints4wide) | `joints` | [GraphColorJoints](GraphColorJoints.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [SolveDistanceJoints4Wide](#solvedistancejoints4wide) | `useBias` | bool | 调用方传入的业务参数。 |
| [SolveDistance4](#solvedistance4) | `ctx` | [ContactSolverContext](ContactSolverContext.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [SolveDistance4](#solvedistance4) | `pool` | SideStoreBlock* | 调用方传入的业务参数。 |
| [SolveDistance4](#solvedistance4) | `indices` | int* | 调用方传入的业务参数。 |
| [SolveDistance4](#solvedistance4) | `useBias` | bool | 调用方传入的业务参数。 |
| [SolveDistanceScalarTail](#solvedistancescalartail) | `ctx` | [ContactSolverContext](ContactSolverContext.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [SolveDistanceScalarTail](#solvedistancescalartail) | `pool` | SideStoreBlock* | 调用方传入的业务参数。 |
| [SolveDistanceScalarTail](#solvedistancescalartail) | `pl` | int | 调用方传入的业务参数。 |
| [SolveDistanceScalarTail](#solvedistancescalartail) | `useBias` | bool | 调用方传入的业务参数。 |
| [SolveRevoluteJoints4Wide](#solverevolutejoints4wide) | `ctx` | [ContactSolverContext](ContactSolverContext.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [SolveRevoluteJoints4Wide](#solverevolutejoints4wide) | `joints` | [GraphColorJoints](GraphColorJoints.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [SolveRevoluteJoints4Wide](#solverevolutejoints4wide) | `useBias` | bool | 调用方传入的业务参数。 |
| [SolveRevolute4](#solverevolute4) | `ctx` | [ContactSolverContext](ContactSolverContext.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [SolveRevolute4](#solverevolute4) | `pool` | SideStoreBlock* | 调用方传入的业务参数。 |
| [SolveRevolute4](#solverevolute4) | `indices` | int* | 调用方传入的业务参数。 |
| [SolveRevolute4](#solverevolute4) | `useBias` | bool | 调用方传入的业务参数。 |
| [SolvePrismaticJoints4Wide](#solveprismaticjoints4wide) | `ctx` | [ContactSolverContext](ContactSolverContext.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [SolvePrismaticJoints4Wide](#solveprismaticjoints4wide) | `joints` | [GraphColorJoints](GraphColorJoints.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [SolvePrismaticJoints4Wide](#solveprismaticjoints4wide) | `useBias` | bool | 调用方传入的业务参数。 |
| [SolvePrismatic4](#solveprismatic4) | `ctx` | [ContactSolverContext](ContactSolverContext.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [SolvePrismatic4](#solveprismatic4) | `pool` | SideStoreBlock* | 调用方传入的业务参数。 |
| [SolvePrismatic4](#solveprismatic4) | `indices` | int* | 调用方传入的业务参数。 |
| [SolvePrismatic4](#solveprismatic4) | `useBias` | bool | 调用方传入的业务参数。 |
| [SolveWeldJoints4Wide](#solveweldjoints4wide) | `ctx` | [ContactSolverContext](ContactSolverContext.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [SolveWeldJoints4Wide](#solveweldjoints4wide) | `joints` | [GraphColorJoints](GraphColorJoints.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [SolveWeldJoints4Wide](#solveweldjoints4wide) | `useBias` | bool | 调用方传入的业务参数。 |
| [SolveWeld4](#solveweld4) | `ctx` | [ContactSolverContext](ContactSolverContext.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [SolveWeld4](#solveweld4) | `pool` | SideStoreBlock* | 调用方传入的业务参数。 |
| [SolveWeld4](#solveweld4) | `indices` | int* | 调用方传入的业务参数。 |
| [SolveWeld4](#solveweld4) | `useBias` | bool | 调用方传入的业务参数。 |
| [Solve22_4](#solve22-4) | `k11` | [FPW4](FPW4.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [Solve22_4](#solve22-4) | `k12` | [FPW4](FPW4.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [Solve22_4](#solve22-4) | `k22` | [FPW4](FPW4.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [Solve22_4](#solve22-4) | `rhsX` | [FPW4](FPW4.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [Solve22_4](#solve22-4) | `rhsY` | [FPW4](FPW4.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [Solve22_4](#solve22-4) | `solX` | [FPW4](FPW4.md) | `out` 参数，方法会在返回前写入结果。 |
| [Solve22_4](#solve22-4) | `solY` | [FPW4](FPW4.md) | `out` 参数，方法会在返回前写入结果。 |
| [SolveWheelJoints4Wide](#solvewheeljoints4wide) | `ctx` | [ContactSolverContext](ContactSolverContext.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [SolveWheelJoints4Wide](#solvewheeljoints4wide) | `joints` | [GraphColorJoints](GraphColorJoints.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [SolveWheelJoints4Wide](#solvewheeljoints4wide) | `useBias` | bool | 调用方传入的业务参数。 |
| [SolveWheel4](#solvewheel4) | `ctx` | [ContactSolverContext](ContactSolverContext.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [SolveWheel4](#solvewheel4) | `pool` | SideStoreBlock* | 调用方传入的业务参数。 |
| [SolveWheel4](#solvewheel4) | `indices` | int* | 调用方传入的业务参数。 |
| [SolveWheel4](#solvewheel4) | `useBias` | bool | 调用方传入的业务参数。 |
| [SolveMotorJoints4Wide](#solvemotorjoints4wide) | `ctx` | [ContactSolverContext](ContactSolverContext.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [SolveMotorJoints4Wide](#solvemotorjoints4wide) | `joints` | [GraphColorJoints](GraphColorJoints.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [SolveMotorJoints4Wide](#solvemotorjoints4wide) | `useBias` | bool | 调用方传入的业务参数。 |
| [SolveMotor4](#solvemotor4) | `ctx` | [ContactSolverContext](ContactSolverContext.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [SolveMotor4](#solvemotor4) | `pool` | SideStoreBlock* | 调用方传入的业务参数。 |
| [SolveMotor4](#solvemotor4) | `indices` | int* | 调用方传入的业务参数。 |
| [SolveMotor4](#solvemotor4) | `useBias` | bool | 调用方传入的业务参数。 |
| [ClampCircular4](#clampcircular4) | `x` | [FPW4](FPW4.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [ClampCircular4](#clampcircular4) | `y` | [FPW4](FPW4.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [ClampCircular4](#clampcircular4) | `lenSq` | [FPW4](FPW4.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [ClampCircular4](#clampcircular4) | `maxR` | [FPW4](FPW4.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [ClampCircular4](#clampcircular4) | `maxSq` | [FPW4](FPW4.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [ClampCircularLane](#clampcircularlane) | `x` | long | `ref` 参数，方法会直接读写调用方传入的值。 |
| [ClampCircularLane](#clampcircularlane) | `y` | long | `ref` 参数，方法会直接读写调用方传入的值。 |
| [ClampCircularLane](#clampcircularlane) | `lenSq` | long | 调用方传入的业务参数。 |
| [ClampCircularLane](#clampcircularlane) | `maxR` | long | 数量、容量或边界参数。 |
| [ClampCircularLane](#clampcircularlane) | `maxSq` | long | 数量、容量或边界参数。 |
| [SolveMouseJoints4Wide](#solvemousejoints4wide) | `ctx` | [ContactSolverContext](ContactSolverContext.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [SolveMouseJoints4Wide](#solvemousejoints4wide) | `joints` | [GraphColorJoints](GraphColorJoints.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [SolveMouse4](#solvemouse4) | `ctx` | [ContactSolverContext](ContactSolverContext.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [SolveMouse4](#solvemouse4) | `pool` | SideStoreBlock* | 调用方传入的业务参数。 |
| [SolveMouse4](#solvemouse4) | `indices` | int* | 调用方传入的业务参数。 |
| [SolveMouseScalarTail](#solvemousescalartail) | `ctx` | [ContactSolverContext](ContactSolverContext.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [SolveMouseScalarTail](#solvemousescalartail) | `pool` | SideStoreBlock* | 调用方传入的业务参数。 |
| [SolveMouseScalarTail](#solvemousescalartail) | `pl` | int | 调用方传入的业务参数。 |
| [SolveScalarTailGeneric](#solvescalartailgeneric) | `ctx` | [ContactSolverContext](ContactSolverContext.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [SolveScalarTailGeneric](#solvescalartailgeneric) | `type` | [JointType](JointType.md) | 调用方传入的业务参数。 |
| [SolveScalarTailGeneric](#solvescalartailgeneric) | `pl` | int | 调用方传入的业务参数。 |
| [SolveScalarTailGeneric](#solvescalartailgeneric) | `useBias` | bool | 调用方传入的业务参数。 |
| [SolveOverflowPerType](#solveoverflowpertype) | `graph` | [IslandConstraintGraph](IslandConstraintGraph.md)* | 调用方传入的业务参数。 |
| [SolveOverflowPerType](#solveoverflowpertype) | `ctx` | [ContactSolverContext](ContactSolverContext.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [SolveOverflowPerType](#solveoverflowpertype) | `useBias` | bool | 调用方传入的业务参数。 |

### 内部引用

[ContactSolverContext](ContactSolverContext.md), [FPW4](FPW4.md), [GraphColorJoints](GraphColorJoints.md), [IslandConstraintGraph](IslandConstraintGraph.md), [JointType](JointType.md)

## SolveOneColorPerType

是否启用 Stage B SIMD Solve 路径。false 时退回 Stage A 标量路径。 功能: feature flag, 用于对照测试与性能回退。

- 签名:

```csharp
public static void SolveOneColorPerType( int colorIndex, IslandConstraintGraph* graph, ref ContactSolverContext ctx, bool useBias)
```

- 源码位置: [Solver/JointSolveSIMD.cs:32](../Solver/JointSolveSIMD.cs)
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
2. 更新 `ref GraphColorJoints joints`.
3. 如果满足 `joints.Count == 0`，进入条件分支。
4. 调用 `SolveDistanceJoints4Wide(...)`.
5. 调用 `SolveRevoluteJoints4Wide(...)`.
6. 调用 `SolvePrismaticJoints4Wide(...)`.
7. 调用 `SolveWeldJoints4Wide(...)`.
8. 调用 `SolveWheelJoints4Wide(...)`.
9. 调用 `SolveMotorJoints4Wide(...)`.
10. 调用 `SolveMouseJoints4Wide(...)`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[ContactSolverContext](ContactSolverContext.md), [GraphColorJoints](GraphColorJoints.md), [IslandConstraintGraph](IslandConstraintGraph.md), [JointStore](JointStore.md)

## SolveDistanceJoints4Wide

- 签名:

```csharp
static void SolveDistanceJoints4Wide( ref ContactSolverContext ctx, ref GraphColorJoints joints, bool useBias)
```

- 源码位置: [Solver/JointSolveSIMD.cs:66](../Solver/JointSolveSIMD.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `ctx` | ref [ContactSolverContext](ContactSolverContext.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| `joints` | ref [GraphColorJoints](GraphColorJoints.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| `useBias` | bool | 调用方传入的业务参数。 |

### 伪代码

1. 调用 `joints.GetTypeRange(...)`.
2. 如果满足 `count == 0`，进入条件分支。
3. 更新 `int* poolIdx`.
4. 更新 `SideStoreBlock* pool`.
5. 更新 `int fullBatches`.
6. 循环处理 `for (int i = 0; i < fullBatches; i += 4)`.
7. 调用 `SolveDistance4(...)`.
8. 循环处理 `for (int i = fullBatches; i < count; i++)`.
9. 调用 `SolveDistanceScalarTail(...)`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[ContactSolverContext](ContactSolverContext.md), [GraphColorJoints](GraphColorJoints.md), [JointStore](JointStore.md), [JointType](JointType.md)

## SolveDistance4

- 签名:

```csharp
static void SolveDistance4(ref ContactSolverContext ctx, SideStoreBlock* pool, int* indices, bool useBias)
```

- 源码位置: [Solver/JointSolveSIMD.cs:97](../Solver/JointSolveSIMD.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `ctx` | ref [ContactSolverContext](ContactSolverContext.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| `pool` | SideStoreBlock* | 调用方传入的业务参数。 |
| `indices` | int* | 调用方传入的业务参数。 |
| `useBias` | bool | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `int* eaArr`.
2. 更新 `int* ebArr`.
3. 循环处理 `for (int lane = 0; lane < 4; lane++)`.
4. 更新 `int pl`.
5. 更新 `int simA`.
6. 更新 `int simB`.
7. 更新 `var item`.
8. 调用 `JointSolverFunc.SolveJointItem(...)`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[ContactSolverContext](ContactSolverContext.md), [FPW4](FPW4.md), [JointPoolCommonFields](JointPoolCommonFields.md), [JointSolverFunc](JointSolverFunc.md), [JointType](JointType.md), [JointWorkItem](JointWorkItem.md)

## SolveDistanceScalarTail

- 签名:

```csharp
static void SolveDistanceScalarTail(ref ContactSolverContext ctx, SideStoreBlock* pool, int pl, bool useBias)
```

- 源码位置: [Solver/JointSolveSIMD.cs:122](../Solver/JointSolveSIMD.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `ctx` | ref [ContactSolverContext](ContactSolverContext.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| `pool` | SideStoreBlock* | 调用方传入的业务参数。 |
| `pl` | int | 调用方传入的业务参数。 |
| `useBias` | bool | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `int ea`.
2. 更新 `int eb`.
3. 更新 `int simA`.
4. 更新 `int simB`.
5. 更新 `var item`.
6. 调用 `JointSolverFunc.SolveJointItem(...)`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[ContactSolverContext](ContactSolverContext.md), [JointPoolCommonFields](JointPoolCommonFields.md), [JointSolverFunc](JointSolverFunc.md), [JointType](JointType.md), [JointWorkItem](JointWorkItem.md)

## SolveRevoluteJoints4Wide

- 签名:

```csharp
static void SolveRevoluteJoints4Wide( ref ContactSolverContext ctx, ref GraphColorJoints joints, bool useBias)
```

- 源码位置: [Solver/JointSolveSIMD.cs:136](../Solver/JointSolveSIMD.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `ctx` | ref [ContactSolverContext](ContactSolverContext.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| `joints` | ref [GraphColorJoints](GraphColorJoints.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| `useBias` | bool | 调用方传入的业务参数。 |

### 伪代码

1. 调用 `joints.GetTypeRange(...)`.
2. 如果满足 `count == 0`，进入条件分支。
3. 更新 `int* poolIdx`.
4. 更新 `SideStoreBlock* pool`.
5. 更新 `int fullBatches`.
6. 循环处理 `for (int i = 0; i < fullBatches; i += 4)`.
7. 调用 `SolveRevolute4(...)`.
8. 循环处理 `for (int i = fullBatches; i < count; i++)`.
9. 调用 `SolveScalarTailGeneric(...)`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[ContactSolverContext](ContactSolverContext.md), [GraphColorJoints](GraphColorJoints.md), [JointStore](JointStore.md), [JointType](JointType.md)

## SolveRevolute4

- 签名:

```csharp
static void SolveRevolute4(ref ContactSolverContext ctx, SideStoreBlock* pool, int* indices, bool useBias)
```

- 源码位置: [Solver/JointSolveSIMD.cs:167](../Solver/JointSolveSIMD.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `ctx` | ref [ContactSolverContext](ContactSolverContext.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| `pool` | SideStoreBlock* | 调用方传入的业务参数。 |
| `indices` | int* | 调用方传入的业务参数。 |
| `useBias` | bool | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `int* eaArr`.
2. 更新 `int* ebArr`.
3. 循环处理 `for (int lane = 0; lane < 4; lane++)`.
4. 更新 `int pl`.
5. 更新 `int simA`.
6. 更新 `int simB`.
7. 更新 `var item`.
8. 调用 `JointSolverFunc.SolveJointItem(...)`.

### 代码注解

- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[ContactSolverContext](ContactSolverContext.md), [JointPoolCommonFields](JointPoolCommonFields.md), [JointSolverFunc](JointSolverFunc.md), [JointType](JointType.md), [JointWorkItem](JointWorkItem.md)

## SolvePrismaticJoints4Wide

- 签名:

```csharp
static void SolvePrismaticJoints4Wide( ref ContactSolverContext ctx, ref GraphColorJoints joints, bool useBias)
```

- 源码位置: [Solver/JointSolveSIMD.cs:186](../Solver/JointSolveSIMD.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `ctx` | ref [ContactSolverContext](ContactSolverContext.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| `joints` | ref [GraphColorJoints](GraphColorJoints.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| `useBias` | bool | 调用方传入的业务参数。 |

### 伪代码

1. 调用 `joints.GetTypeRange(...)`.
2. 如果满足 `count == 0`，进入条件分支。
3. 更新 `int* poolIdx`.
4. 更新 `SideStoreBlock* pool`.
5. 更新 `int fullBatches`.
6. 循环处理 `for (int i = 0; i < fullBatches; i += 4)`.
7. 调用 `SolvePrismatic4(...)`.
8. 循环处理 `for (int i = fullBatches; i < count; i++)`.
9. 调用 `SolveScalarTailGeneric(...)`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[ContactSolverContext](ContactSolverContext.md), [GraphColorJoints](GraphColorJoints.md), [JointStore](JointStore.md), [JointType](JointType.md)

## SolvePrismatic4

- 签名:

```csharp
static void SolvePrismatic4(ref ContactSolverContext ctx, SideStoreBlock* pool, int* indices, bool useBias)
```

- 源码位置: [Solver/JointSolveSIMD.cs:216](../Solver/JointSolveSIMD.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `ctx` | ref [ContactSolverContext](ContactSolverContext.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| `pool` | SideStoreBlock* | 调用方传入的业务参数。 |
| `indices` | int* | 调用方传入的业务参数。 |
| `useBias` | bool | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `int* eaArr`.
2. 更新 `int* ebArr`.
3. 循环处理 `for (int lane = 0; lane < 4; lane++)`.
4. 更新 `int pl`.
5. 更新 `int simA`.
6. 更新 `int simB`.
7. 更新 `var item`.
8. 调用 `JointSolverFunc.SolveJointItem(...)`.

### 代码注解

- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[ContactSolverContext](ContactSolverContext.md), [JointPoolCommonFields](JointPoolCommonFields.md), [JointSolverFunc](JointSolverFunc.md), [JointType](JointType.md), [JointWorkItem](JointWorkItem.md)

## SolveWeldJoints4Wide

- 签名:

```csharp
static void SolveWeldJoints4Wide( ref ContactSolverContext ctx, ref GraphColorJoints joints, bool useBias)
```

- 源码位置: [Solver/JointSolveSIMD.cs:234](../Solver/JointSolveSIMD.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `ctx` | ref [ContactSolverContext](ContactSolverContext.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| `joints` | ref [GraphColorJoints](GraphColorJoints.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| `useBias` | bool | 调用方传入的业务参数。 |

### 伪代码

1. 调用 `joints.GetTypeRange(...)`.
2. 如果满足 `count == 0`，进入条件分支。
3. 更新 `int* poolIdx`.
4. 更新 `SideStoreBlock* pool`.
5. 更新 `int fullBatches`.
6. 循环处理 `for (int i = 0; i < fullBatches; i += 4)`.
7. 调用 `SolveWeld4(...)`.
8. 循环处理 `for (int i = fullBatches; i < count; i++)`.
9. 调用 `SolveScalarTailGeneric(...)`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[ContactSolverContext](ContactSolverContext.md), [GraphColorJoints](GraphColorJoints.md), [JointStore](JointStore.md), [JointType](JointType.md)

## SolveWeld4

- 签名:

```csharp
static void SolveWeld4(ref ContactSolverContext ctx, SideStoreBlock* pool, int* indices, bool useBias)
```

- 源码位置: [Solver/JointSolveSIMD.cs:264](../Solver/JointSolveSIMD.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `ctx` | ref [ContactSolverContext](ContactSolverContext.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| `pool` | SideStoreBlock* | 调用方传入的业务参数。 |
| `indices` | int* | 调用方传入的业务参数。 |
| `useBias` | bool | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `ref BodyStateSoA st`.
2. 更新 `ref readonly BodySimSoA bsim`.
3. 更新 `int* entityToSim`.
4. 更新 `int pl0`.
5. 更新 `int* eaArr`.
6. 更新 `int* ebArr`.
7. 更新 `int sA0`.
8. 更新 `int sA2`.
9. 更新 `int sB0`.
10. 更新 `int sB2`.
11. 更新 `int4 idxA`.
12. 更新 `int4 idxB`.
13. 更新 `long* ancAxArr`.
14. 更新 `long* ancAyArr`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[BodySimSoA](BodySimSoA.md), [BodyStateSoA](BodyStateSoA.md), [BodyVelocityFPW4](BodyVelocityFPW4.md), [ContactSolverContext](ContactSolverContext.md), [ContactSolverFunc](ContactSolverFunc.md), [FP](FP.md), [FPW4](FPW4.md), [JointPoolCommonFields](JointPoolCommonFields.md), [Softness](Softness.md), [WeldJointColumns](WeldJointColumns.md)

## Solve22_4

- 签名:

```csharp
static void Solve22_4(in FPW4 k11, in FPW4 k12, in FPW4 k22, in FPW4 rhsX, in FPW4 rhsY, out FPW4 solX, out FPW4 solY)
```

- 源码位置: [Solver/JointSolveSIMD.cs:427](../Solver/JointSolveSIMD.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `k11` | in [FPW4](FPW4.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `k12` | in [FPW4](FPW4.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `k22` | in [FPW4](FPW4.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `rhsX` | in [FPW4](FPW4.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `rhsY` | in [FPW4](FPW4.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `solX` | out [FPW4](FPW4.md) | `out` 参数，方法会在返回前写入结果。 |
| `solY` | out [FPW4](FPW4.md) | `out` 参数，方法会在返回前写入结果。 |

### 伪代码

1. 更新 `FPW4 det`.
2. 更新 `long id0`.
3. 更新 `long id1`.
4. 更新 `long id2`.
5. 更新 `long id3`.
6. 更新 `FPW4 invDet`.
7. 更新 `solX`.
8. 更新 `solY`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[FP](FP.md), [FPW4](FPW4.md)

## SolveWheelJoints4Wide

- 签名:

```csharp
static void SolveWheelJoints4Wide( ref ContactSolverContext ctx, ref GraphColorJoints joints, bool useBias)
```

- 源码位置: [Solver/JointSolveSIMD.cs:449](../Solver/JointSolveSIMD.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `ctx` | ref [ContactSolverContext](ContactSolverContext.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| `joints` | ref [GraphColorJoints](GraphColorJoints.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| `useBias` | bool | 调用方传入的业务参数。 |

### 伪代码

1. 调用 `joints.GetTypeRange(...)`.
2. 如果满足 `count == 0`，进入条件分支。
3. 更新 `int* poolIdx`.
4. 更新 `SideStoreBlock* pool`.
5. 更新 `int fullBatches`.
6. 循环处理 `for (int i = 0; i < fullBatches; i += 4)`.
7. 调用 `SolveWheel4(...)`.
8. 循环处理 `for (int i = fullBatches; i < count; i++)`.
9. 调用 `SolveScalarTailGeneric(...)`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[ContactSolverContext](ContactSolverContext.md), [GraphColorJoints](GraphColorJoints.md), [JointStore](JointStore.md), [JointType](JointType.md)

## SolveWheel4

- 签名:

```csharp
static void SolveWheel4(ref ContactSolverContext ctx, SideStoreBlock* pool, int* indices, bool useBias)
```

- 源码位置: [Solver/JointSolveSIMD.cs:479](../Solver/JointSolveSIMD.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `ctx` | ref [ContactSolverContext](ContactSolverContext.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| `pool` | SideStoreBlock* | 调用方传入的业务参数。 |
| `indices` | int* | 调用方传入的业务参数。 |
| `useBias` | bool | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `int* eaArr`.
2. 更新 `int* ebArr`.
3. 循环处理 `for (int lane = 0; lane < 4; lane++)`.
4. 更新 `int pl`.
5. 更新 `int simA`.
6. 更新 `int simB`.
7. 更新 `var item`.
8. 调用 `JointSolverFunc.SolveJointItem(...)`.

### 代码注解

- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[ContactSolverContext](ContactSolverContext.md), [JointPoolCommonFields](JointPoolCommonFields.md), [JointSolverFunc](JointSolverFunc.md), [JointType](JointType.md), [JointWorkItem](JointWorkItem.md)

## SolveMotorJoints4Wide

- 签名:

```csharp
static void SolveMotorJoints4Wide( ref ContactSolverContext ctx, ref GraphColorJoints joints, bool useBias)
```

- 源码位置: [Solver/JointSolveSIMD.cs:497](../Solver/JointSolveSIMD.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `ctx` | ref [ContactSolverContext](ContactSolverContext.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| `joints` | ref [GraphColorJoints](GraphColorJoints.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| `useBias` | bool | 调用方传入的业务参数。 |

### 伪代码

1. 调用 `joints.GetTypeRange(...)`.
2. 如果满足 `count == 0`，进入条件分支。
3. 更新 `int* poolIdx`.
4. 更新 `SideStoreBlock* pool`.
5. 更新 `int fullBatches`.
6. 循环处理 `for (int i = 0; i < fullBatches; i += 4)`.
7. 调用 `SolveMotor4(...)`.
8. 循环处理 `for (int i = fullBatches; i < count; i++)`.
9. 调用 `SolveScalarTailGeneric(...)`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[ContactSolverContext](ContactSolverContext.md), [GraphColorJoints](GraphColorJoints.md), [JointStore](JointStore.md), [JointType](JointType.md)

## SolveMotor4

- 签名:

```csharp
static void SolveMotor4(ref ContactSolverContext ctx, SideStoreBlock* pool, int* indices, bool useBias)
```

- 源码位置: [Solver/JointSolveSIMD.cs:527](../Solver/JointSolveSIMD.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `ctx` | ref [ContactSolverContext](ContactSolverContext.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| `pool` | SideStoreBlock* | 调用方传入的业务参数。 |
| `indices` | int* | 调用方传入的业务参数。 |
| `useBias` | bool | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `ref BodyStateSoA st`.
2. 更新 `ref readonly BodySimSoA bsim`.
3. 更新 `int* entityToSim`.
4. 更新 `int pl0`.
5. 更新 `int* eaArr`.
6. 更新 `int* ebArr`.
7. 更新 `int ea0`.
8. 更新 `int eb0`.
9. 更新 `int sA0`.
10. 更新 `int sB0`.
11. 更新 `int4 idxA`.
12. 更新 `int4 idxB`.
13. 更新 `long* corrArr`.
14. 更新 `long* maxFArr`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[BodySimSoA](BodySimSoA.md), [BodyStateSoA](BodyStateSoA.md), [BodyVelocityFPW4](BodyVelocityFPW4.md), [ContactSolverContext](ContactSolverContext.md), [ContactSolverFunc](ContactSolverFunc.md), [FPW4](FPW4.md), [JointPoolCommonFields](JointPoolCommonFields.md), [MotorJointColumns](MotorJointColumns.md)

## ClampCircular4

- 签名:

```csharp
static void ClampCircular4(ref FPW4 x, ref FPW4 y, in FPW4 lenSq, in FPW4 maxR, in FPW4 maxSq)
```

- 源码位置: [Solver/JointSolveSIMD.cs:659](../Solver/JointSolveSIMD.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `x` | ref [FPW4](FPW4.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| `y` | ref [FPW4](FPW4.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| `lenSq` | in [FPW4](FPW4.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `maxR` | in [FPW4](FPW4.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `maxSq` | in [FPW4](FPW4.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |

### 伪代码

1. 调用 `ClampCircularLane(...)`.
2. 调用 `ClampCircularLane(...)`.
3. 调用 `ClampCircularLane(...)`.
4. 调用 `ClampCircularLane(...)`.

### 代码注解

- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[FPW4](FPW4.md)

## ClampCircularLane

- 签名:

```csharp
static void ClampCircularLane(ref long x, ref long y, long lenSq, long maxR, long maxSq)
```

- 源码位置: [Solver/JointSolveSIMD.cs:672](../Solver/JointSolveSIMD.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `x` | ref long | `ref` 参数，方法会直接读写调用方传入的值。 |
| `y` | ref long | `ref` 参数，方法会直接读写调用方传入的值。 |
| `lenSq` | long | 调用方传入的业务参数。 |
| `maxR` | long | 数量、容量或边界参数。 |
| `maxSq` | long | 数量、容量或边界参数。 |

### 伪代码

1. 如果满足 `lenSq <= maxSq || lenSq <= 0`，进入条件分支。
2. 返回 `void`.
3. 更新 `FP scale`.
4. 更新 `x`.
5. 更新 `y`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[FP](FP.md)

## SolveMouseJoints4Wide

- 签名:

```csharp
static void SolveMouseJoints4Wide( ref ContactSolverContext ctx, ref GraphColorJoints joints)
```

- 源码位置: [Solver/JointSolveSIMD.cs:683](../Solver/JointSolveSIMD.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `ctx` | ref [ContactSolverContext](ContactSolverContext.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| `joints` | ref [GraphColorJoints](GraphColorJoints.md) | `ref` 参数，方法会直接读写调用方传入的值。 |

### 伪代码

1. 调用 `joints.GetTypeRange(...)`.
2. 如果满足 `count == 0`，进入条件分支。
3. 更新 `int* poolIdx`.
4. 更新 `SideStoreBlock* pool`.
5. 更新 `int fullBatches`.
6. 循环处理 `for (int i = 0; i < fullBatches; i += 4)`.
7. 调用 `SolveMouse4(...)`.
8. 循环处理 `for (int i = fullBatches; i < count; i++)`.
9. 调用 `SolveMouseScalarTail(...)`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[ContactSolverContext](ContactSolverContext.md), [GraphColorJoints](GraphColorJoints.md), [JointStore](JointStore.md), [JointType](JointType.md)

## SolveMouse4

- 签名:

```csharp
static void SolveMouse4(ref ContactSolverContext ctx, SideStoreBlock* pool, int* indices)
```

- 源码位置: [Solver/JointSolveSIMD.cs:714](../Solver/JointSolveSIMD.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `ctx` | ref [ContactSolverContext](ContactSolverContext.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| `pool` | SideStoreBlock* | 调用方传入的业务参数。 |
| `indices` | int* | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `ref BodyStateSoA st`.
2. 更新 `ref readonly BodySimSoA bsim`.
3. 更新 `int* entityToSim`.
4. 更新 `int pl0`.
5. 更新 `int* ebArr`.
6. 更新 `int eb0`.
7. 更新 `int sB0`.
8. 更新 `int4 idxB`.
9. 更新 `FPW4 invMassB`.
10. 更新 `FPW4 invIB`.
11. 更新 `long* ancBxArr`.
12. 更新 `long* ancByArr`.
13. 更新 `long* dcxArr`.
14. 更新 `long* dcyArr`.

### 代码注解

- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[BodySimSoA](BodySimSoA.md), [BodyStateSoA](BodyStateSoA.md), [BodyVelocityFPW4](BodyVelocityFPW4.md), [ContactSolverContext](ContactSolverContext.md), [ContactSolverFunc](ContactSolverFunc.md), [FP](FP.md), [FPW4](FPW4.md), [JointPoolCommonFields](JointPoolCommonFields.md), [MouseJointColumns](MouseJointColumns.md)

## SolveMouseScalarTail

- 签名:

```csharp
static void SolveMouseScalarTail(ref ContactSolverContext ctx, SideStoreBlock* pool, int pl)
```

- 源码位置: [Solver/JointSolveSIMD.cs:842](../Solver/JointSolveSIMD.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `ctx` | ref [ContactSolverContext](ContactSolverContext.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| `pool` | SideStoreBlock* | 调用方传入的业务参数。 |
| `pl` | int | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `int eb`.
2. 更新 `int simB`.
3. 更新 `var item`.
4. 更新 `Type`.
5. 更新 `PoolLocalIndex`.
6. 更新 `SimA`.
7. 更新 `SimB`.
8. 调用 `JointSolverFunc.SolveJointItem(...)`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[BodyStateSoA](BodyStateSoA.md), [ContactSolverContext](ContactSolverContext.md), [JointPoolCommonFields](JointPoolCommonFields.md), [JointSolverFunc](JointSolverFunc.md), [JointType](JointType.md), [JointWorkItem](JointWorkItem.md)

## SolveScalarTailGeneric

- 签名:

```csharp
static void SolveScalarTailGeneric(ref ContactSolverContext ctx, JointType type, int pl, bool useBias)
```

- 源码位置: [Solver/JointSolveSIMD.cs:860](../Solver/JointSolveSIMD.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `ctx` | ref [ContactSolverContext](ContactSolverContext.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| `type` | [JointType](JointType.md) | 调用方传入的业务参数。 |
| `pl` | int | 调用方传入的业务参数。 |
| `useBias` | bool | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `SideStoreBlock* pool`.
2. 更新 `int ea`.
3. 更新 `int eb`.
4. 更新 `int simA`.
5. 更新 `int simB`.
6. 如果满足 `type == JointType.Mouse`，进入条件分支。
7. 更新 `simA`.
8. 更新 `var item`.
9. 调用 `JointSolverFunc.SolveJointItem(...)`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[BodyStateSoA](BodyStateSoA.md), [ContactSolverContext](ContactSolverContext.md), [JointPoolCommonFields](JointPoolCommonFields.md), [JointSolverFunc](JointSolverFunc.md), [JointStore](JointStore.md), [JointType](JointType.md), [JointWorkItem](JointWorkItem.md)

## SolveOverflowPerType

- 签名:

```csharp
public static void SolveOverflowPerType( IslandConstraintGraph* graph, ref ContactSolverContext ctx, bool useBias)
```

- 源码位置: [Solver/JointSolveSIMD.cs:884](../Solver/JointSolveSIMD.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `graph` | [IslandConstraintGraph](IslandConstraintGraph.md)* | 调用方传入的业务参数。 |
| `ctx` | ref [ContactSolverContext](ContactSolverContext.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| `useBias` | bool | 调用方传入的业务参数。 |

### 伪代码

1. 如果满足 `ctx.JointStore == null`，进入条件分支。
2. 更新 `ref GraphColorJoints joints`.
3. 如果满足 `joints.Count == 0`，进入条件分支。
4. 循环处理 `for (int ti = 0; ti < (int)JointType.Count; ti++)`.
5. 更新 `JointType jt`.
6. 调用 `joints.GetTypeRange(...)`.
7. 如果满足 `count == 0`，进入条件分支。
8. 更新 `int* poolIdx`.
9. 循环处理 `for (int i = 0; i < count; i++)`.
10. 调用 `SolveScalarTailGeneric(...)`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[ContactSolverContext](ContactSolverContext.md), [GraphColorJoints](GraphColorJoints.md), [IslandConstraintGraph](IslandConstraintGraph.md), [JointStore](JointStore.md), [JointType](JointType.md)
