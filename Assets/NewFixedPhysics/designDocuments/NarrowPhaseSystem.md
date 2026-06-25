# NarrowPhaseSystem

## 开头综述

- 类型: `class`
- 命名空间: `CustomECS.Physics`
- 说明: NarrowPhase scheduler. Pre-sizes per-cell contact/sensor outputs from Phase B pair counts, then runs [NarrowPhasePerCellJob](NarrowPhasePerCellJob.md) → Fork(MergeContacts ‖ MergeSensors) → Complete()①.
- 源码位置:
  - [Systems/NarrowPhaseSystem.cs:20](../Systems/NarrowPhaseSystem.cs)

### 字段与属性概览

未检测到显式字段或属性。

### 方法参数总览

| 方法 | 参数 | 类型 | 注解 |
|---|---|---|---|
| [Execute](#execute) | `world` | [PhysicsWorld](PhysicsWorld.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [ScheduleNarrowPhaseJob](#schedulenarrowphasejob) | `world` | [PhysicsWorld](PhysicsWorld.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [ScheduleNarrowPhaseJob](#schedulenarrowphasejob) | `cellCount` | int | 数量、容量或边界参数。 |
| [ScheduleNarrowPhaseJob](#schedulenarrowphasejob) | `completionTrace` | [PhysicsJobCompletionTraceBuffer](PhysicsJobCompletionTraceBuffer.md)* | 调用方传入的业务参数。 |
| [EnsureCellContactOutputCapacity](#ensurecellcontactoutputcapacity) | `output` | [CellContactOutput](CellContactOutput.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [EnsureCellContactOutputCapacity](#ensurecellcontactoutputcapacity) | `required` | int | 调用方传入的业务参数。 |
| [EnsureCellSensorOutputCapacity](#ensurecellsensoroutputcapacity) | `output` | [CellSensorOutput](CellSensorOutput.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [EnsureCellSensorOutputCapacity](#ensurecellsensoroutputcapacity) | `required` | int | 调用方传入的业务参数。 |
| [GrowCapacity](#growcapacity) | `current` | int | 调用方传入的业务参数。 |
| [GrowCapacity](#growcapacity) | `required` | int | 调用方传入的业务参数。 |
| [GrowCapacity](#growcapacity) | `minCapacity` | int | 数量、容量或边界参数。 |

### 内部引用

[CellContactOutput](CellContactOutput.md), [CellSensorOutput](CellSensorOutput.md), [NarrowPhasePerCellJob](NarrowPhasePerCellJob.md), [PhysicsJobCompletionTraceBuffer](PhysicsJobCompletionTraceBuffer.md), [PhysicsWorld](PhysicsWorld.md)

## Execute

- 签名:

```csharp
public static void Execute(ref PhysicsWorld world)
```

- 源码位置: [Systems/NarrowPhaseSystem.cs:21](../Systems/NarrowPhaseSystem.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `world` | ref [PhysicsWorld](PhysicsWorld.md) | `ref` 参数，方法会直接读写调用方传入的值。 |

### 伪代码

1. 更新 `int cellCount`.
2. 如果满足 `cellCount == 0`，进入条件分支。
3. 循环处理 `for (int i = 0; i < cellCount; i++)`.
4. 更新 `int requiredOutputCount`.
5. 执行 `world.NarrowPhaseBuffers.CellBuffers[i].DDPairCount +`.
6. 执行 `world.NarrowPhaseBuffers.CellBuffers[i].DSPairCount;`.
7. 调用 `EnsureCellContactOutputCapacity(...)`.
8. 调用 `EnsureCellSensorOutputCapacity(...)`.
9. 调用 `Reset(...)`.
10. 调用 `Reset(...)`.
11. 更新 `PhysicsJobCompletionTraceBuffer* completionTrace`.
12. 调用 `PhysicsJobCompletionTrace.Allocate(...)`.
13. 执行 `: null;`.
14. 更新 `JobHandle narrowHandle`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[ContactStore](ContactStore.md), [IslandStore](IslandStore.md), [IslandSystem](IslandSystem.md), [MergeContactsJob](MergeContactsJob.md), [MergeSensorsJob](MergeSensorsJob.md), [NarrowPhasePerCellJob](NarrowPhasePerCellJob.md), [PhysicsJobCompletionTrace](PhysicsJobCompletionTrace.md), [PhysicsJobCompletionTraceBuffer](PhysicsJobCompletionTraceBuffer.md), [PhysicsWorld](PhysicsWorld.md), [SensorStore](SensorStore.md)

## ScheduleNarrowPhaseJob

- 签名:

```csharp
static JobHandle ScheduleNarrowPhaseJob( ref PhysicsWorld world, int cellCount, PhysicsJobCompletionTraceBuffer* completionTrace)
```

- 源码位置: [Systems/NarrowPhaseSystem.cs:91](../Systems/NarrowPhaseSystem.cs)
- 返回值: `JobHandle`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `world` | ref [PhysicsWorld](PhysicsWorld.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| `cellCount` | int | 数量、容量或边界参数。 |
| `completionTrace` | [PhysicsJobCompletionTraceBuffer](PhysicsJobCompletionTraceBuffer.md)* | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `var narrowJob`.
2. 更新 `CellBuffers`.
3. 更新 `MaxGeoSize`.
4. 更新 `DispatchTable`.
5. 更新 `CellContactOutputs`.
6. 更新 `CellSensorOutputs`.
7. 更新 `CustomFilterCallback`.
8. 更新 `EntityStore`.
9. 更新 `Archetypes`.
10. 更新 `WorldIndex`.
11. 更新 `CompletionTrace`.
12. 返回 `narrowJob.Schedule(cellCount, 1)`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[CollideDispatchTable](CollideDispatchTable.md), [NarrowPhaseConstants](NarrowPhaseConstants.md), [NarrowPhasePerCellJob](NarrowPhasePerCellJob.md), [PhysicsJobCompletionTraceBuffer](PhysicsJobCompletionTraceBuffer.md), [PhysicsWorld](PhysicsWorld.md)

## EnsureCellContactOutputCapacity

- 签名:

```csharp
static void EnsureCellContactOutputCapacity(ref CellContactOutput output, int required)
```

- 源码位置: [Systems/NarrowPhaseSystem.cs:117](../Systems/NarrowPhaseSystem.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `output` | ref [CellContactOutput](CellContactOutput.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| `required` | int | 调用方传入的业务参数。 |

### 伪代码

1. 如果满足 `required <= output.Capacity`，进入条件分支。
2. 更新 `int newCap`.
3. 如果满足 `output.Candidates != null`，进入条件分支。
4. 调用 `UnsafeUtility.Free(...)`.
5. 更新 `output.Candidates`.
6. 调用 `sizeof(...)`.
7. 更新 `output.Capacity`.
8. 更新 `output.Count`.
9. 更新 `output.OverflowFlag`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[CellContactOutput](CellContactOutput.md), [ContactCandidate](ContactCandidate.md)

## EnsureCellSensorOutputCapacity

- 签名:

```csharp
static void EnsureCellSensorOutputCapacity(ref CellSensorOutput output, int required)
```

- 源码位置: [Systems/NarrowPhaseSystem.cs:136](../Systems/NarrowPhaseSystem.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `output` | ref [CellSensorOutput](CellSensorOutput.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| `required` | int | 调用方传入的业务参数。 |

### 伪代码

1. 如果满足 `required <= output.Capacity`，进入条件分支。
2. 更新 `int newCap`.
3. 如果满足 `output.ShapeIdA != null`，进入条件分支。
4. 调用 `UnsafeUtility.Free(...)`.
5. 如果满足 `output.ShapeIdB != null`，进入条件分支。
6. 调用 `UnsafeUtility.Free(...)`.
7. 更新 `output.ShapeIdA`.
8. 更新 `output.ShapeIdB`.
9. 更新 `output.Capacity`.
10. 更新 `output.Count`.
11. 更新 `output.OverflowFlag`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[CellSensorOutput](CellSensorOutput.md)

## GrowCapacity

- 签名:

```csharp
static int GrowCapacity(int current, int required, int minCapacity)
```

- 源码位置: [Systems/NarrowPhaseSystem.cs:157](../Systems/NarrowPhaseSystem.cs)
- 返回值: `int`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `current` | int | 调用方传入的业务参数。 |
| `required` | int | 调用方传入的业务参数。 |
| `minCapacity` | int | 数量、容量或边界参数。 |

### 伪代码

1. 更新 `int newCap`.
2. 如果满足 `newCap < minCapacity`，进入条件分支。
3. 循环处理 `while (newCap < required)`.
4. 更新 `int doubled`.
5. 如果满足 `doubled <= newCap`，进入条件分支。
6. 返回 `required`.
7. 更新 `newCap`.
8. 返回 `newCap`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。
