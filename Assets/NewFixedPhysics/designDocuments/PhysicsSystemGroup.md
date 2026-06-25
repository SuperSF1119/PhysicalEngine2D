# PhysicsSystemGroup

## 开头综述

- 类型: `class`
- 命名空间: `CustomECS.Physics`
- 说明: 物理步进管线顶层调度器。[PhysicsWorld](PhysicsWorld.md).Step() 委托此处执行完整管线。 14 步管线 (文档: PhysicsSystemGroup.md §1): ╔═碰撞检测═╗ #01 BroadPhase → #02 NarrowPhase → Complete()① ╔═求解阶段═╗ #03 [Island](Island.md)(主线程) → #04 Gather → #05 [ConstraintPrepareJob](ConstraintPrepareJob.md)(IJob) → #06-#08 [IslandBatchSolverJob](IslandBatchSolverJob.md) → #09 Scatter (全链式 0 Complete) ╔═后处理═══╗ #10 CCD → #11 BVHRefit → #12 Sleep → Fork(#13 Events ‖ #14 BodyMove) → Join → Complete()②
- 源码位置:
  - [Systems/PhysicsSystemGroup.cs:659](../Systems/PhysicsSystemGroup.cs)

### 字段与属性概览

未检测到显式字段或属性。

### 方法参数总览

| 方法 | 参数 | 类型 | 注解 |
|---|---|---|---|
| [Update](#update) | `world` | [PhysicsWorld](PhysicsWorld.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [DumpSolverStateDiagnostics](#dumpsolverstatediagnostics) | `world` | [PhysicsWorld](PhysicsWorld.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [DumpSolverStateDiagnostics](#dumpsolverstatediagnostics) | `stage` | string | 调用方传入的业务参数。 |
| [AppendSolverStateReason](#appendsolverstatereason) | `reasons` | string | `ref` 参数，方法会直接读写调用方传入的值。 |
| [AppendSolverStateReason](#appendsolverstatereason) | `reason` | string | 调用方传入的业务参数。 |
| [RotLenSq](#rotlensq) | `cRaw` | long | 调用方传入的业务参数。 |
| [RotLenSq](#rotlensq) | `sRaw` | long | 调用方传入的业务参数。 |
| [VecLenSq](#veclensq) | `xRaw` | long | 调用方传入的业务参数。 |
| [VecLenSq](#veclensq) | `yRaw` | long | 调用方传入的业务参数。 |
| [RawFPToDoubleLocal](#rawfptodoublelocal) | `rawValue` | long | 调用方传入的业务参数。 |
| [ReleaseSolverTempData](#releasesolvertempdata) | `world` | [PhysicsWorld](PhysicsWorld.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [ReleaseRefitEntries](#releaserefitentries) | `world` | [PhysicsWorld](PhysicsWorld.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [HandleRefitEnlargeOverflow](#handlerefitenlargeoverflow) | `world` | [PhysicsWorld](PhysicsWorld.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [CountGlobalChunks](#countglobalchunks) | `world` | [PhysicsWorld](PhysicsWorld.md) | `ref` 参数，方法会直接读写调用方传入的值。 |

### 内部引用

[ConstraintPrepareJob](ConstraintPrepareJob.md), [Island](Island.md), [IslandBatchSolverJob](IslandBatchSolverJob.md), [PhysicsWorld](PhysicsWorld.md)

## Update

- 签名:

```csharp
public static void Update(ref PhysicsWorld world)
```

- 源码位置: [Systems/PhysicsSystemGroup.cs:660](../Systems/PhysicsSystemGroup.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `world` | ref [PhysicsWorld](PhysicsWorld.md) | `ref` 参数，方法会直接读写调用方传入的值。 |

### 伪代码

1. 更新 `int totalGlobalChunks`.
2. 调用 `world.RefitDirtyFlags.ResizeIfNeeded(...)`.
3. 调用 `world.RefitDirtyFlags.ClearAll(...)`.
4. 调用 `BroadPhaseSystem.Execute(...)`.
5. 调用 `NarrowPhaseSystem.Execute(...)`.
6. 返回 `void`.
7. 调用 `IslandSystem.Execute(...)`.
8. 更新 `JobHandle solverHandle`.
9. 更新 `JobHandle ccdHandle`.
10. 更新 `JobHandle clearHandle`.
11. 更新 `JobHandle refitHandle`.
12. 更新 `JobHandle sleepHandle`.
13. 更新 `JobHandle eventHandle`.
14. 更新 `JobHandle bodyMoveHandle`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[BVHRefitSystem](BVHRefitSystem.md), [BodyMoveCollectionSystem](BodyMoveCollectionSystem.md), [BodyStateDiagnostics](BodyStateDiagnostics.md), [BroadPhaseSystem](BroadPhaseSystem.md), [CCDJob](CCDJob.md), [CCDSystem](CCDSystem.md), [ContactStore](ContactStore.md), [EventCollectionSystem](EventCollectionSystem.md), [IslandSystem](IslandSystem.md), [MergeContactsJob](MergeContactsJob.md), [MergeSensorsJob](MergeSensorsJob.md), [NarrowPhasePerCellJob](NarrowPhasePerCellJob.md), [NarrowPhaseSystem](NarrowPhaseSystem.md), [PhysicsWorld](PhysicsWorld.md), [SleepIslandJob](SleepIslandJob.md), [SleepIslandSystem](SleepIslandSystem.md), [SolverPipeline](SolverPipeline.md)

## DumpSolverStateDiagnostics

- 签名:

```csharp
static unsafe void DumpSolverStateDiagnostics(ref PhysicsWorld world, string stage)
```

- 源码位置: [Systems/PhysicsSystemGroup.cs:756](../Systems/PhysicsSystemGroup.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `world` | ref [PhysicsWorld](PhysicsWorld.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| `stage` | string | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `const int MaxLogs`.
2. 更新 `const double MinRotLenSq`.
3. 更新 `const double MaxRotLenSq`.
4. 更新 `const double MaxReasonableAbsPosition`.
5. 更新 `const double MaxReasonableDelta`.
6. 更新 `int totalBodyCount`.
7. 如果满足 `totalBodyCount <= 0`，进入条件分支。
8. 返回 `void`.
9. 更新 `BodySimSoA bodySims`.
10. 更新 `BodyStateSoA bodyStates`.
11. 更新 `double maxSpeed`.
12. 如果满足 `maxSpeed <= 0.0`，进入条件分支。
13. 更新 `maxSpeed`.
14. 更新 `double speedThreshold`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[BodySimSoA](BodySimSoA.md), [BodyStateSoA](BodyStateSoA.md), [PhysicsWorld](PhysicsWorld.md)

## AppendSolverStateReason

- 签名:

```csharp
static void AppendSolverStateReason(ref string reasons, string reason)
```

- 源码位置: [Systems/PhysicsSystemGroup.cs:860](../Systems/PhysicsSystemGroup.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `reasons` | ref string | `ref` 参数，方法会直接读写调用方传入的值。 |
| `reason` | string | 调用方传入的业务参数。 |

### 伪代码

1. 如果满足 `reasons.Length > 0`，进入条件分支。
2. 更新 `reasons +`.
3. 更新 `reasons +`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

## RotLenSq

- 签名:

```csharp
static double RotLenSq(long cRaw, long sRaw)
```

- 源码位置: [Systems/PhysicsSystemGroup.cs:867](../Systems/PhysicsSystemGroup.cs)
- 返回值: `double`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `cRaw` | long | 调用方传入的业务参数。 |
| `sRaw` | long | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `double c`.
2. 更新 `double s`.
3. 返回 `c * c + s * s`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

## VecLenSq

- 签名:

```csharp
static double VecLenSq(long xRaw, long yRaw)
```

- 源码位置: [Systems/PhysicsSystemGroup.cs:874](../Systems/PhysicsSystemGroup.cs)
- 返回值: `double`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `xRaw` | long | 调用方传入的业务参数。 |
| `yRaw` | long | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `double x`.
2. 更新 `double y`.
3. 返回 `x * x + y * y`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

## RawFPToDoubleLocal

- 签名:

```csharp
static double RawFPToDoubleLocal(long rawValue)
```

- 源码位置: [Systems/PhysicsSystemGroup.cs:881](../Systems/PhysicsSystemGroup.cs)
- 返回值: `double`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `rawValue` | long | 调用方传入的业务参数。 |

### 伪代码

1. 返回 `rawValue / 4294967296.0`.

### 代码注解

- 返回语句决定调用方能获取的结果或提前结束条件。

## ReleaseSolverTempData

- 签名:

```csharp
static unsafe void ReleaseSolverTempData(ref PhysicsWorld world)
```

- 源码位置: [Systems/PhysicsSystemGroup.cs:886](../Systems/PhysicsSystemGroup.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `world` | ref [PhysicsWorld](PhysicsWorld.md) | `ref` 参数，方法会直接读写调用方传入的值。 |

### 伪代码

1. 如果满足 `world.SolverTempAwakeIslandIds != 0`，进入条件分支。
2. 调用 `UnsafeUtility.Free(...)`.
3. 更新 `world.SolverTempAwakeIslandIds`.
4. 如果满足 `world.SolverTempIslandToSimStart != 0`，进入条件分支。
5. 调用 `UnsafeUtility.Free(...)`.
6. 更新 `world.SolverTempIslandToSimStart`.
7. 如果满足 `world.SolverTempArchChunkBase != 0`，进入条件分支。
8. 调用 `UnsafeUtility.Free(...)`.
9. 更新 `world.SolverTempArchChunkBase`.
10. 如果满足 `world.SolverTempScatterRotationDiagnostics != 0`，进入条件分支。
11. 更新 `ScatterRotationDiagnosticBuffer* diagnostics`.
12. 执行 `(ScatterRotationDiagnosticBuffer*)world.SolverTempScatterRotationDiagnostics;`.
13. 如果满足 `diagnostics->Records != null`，进入条件分支。
14. 调用 `UnsafeUtility.Free(...)`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[BodyStateDiagnosticBuffer](BodyStateDiagnosticBuffer.md), [PhysicsWorld](PhysicsWorld.md), [ScatterRotationDiagnosticBuffer](ScatterRotationDiagnosticBuffer.md)

## ReleaseRefitEntries

- 签名:

```csharp
static unsafe void ReleaseRefitEntries(ref PhysicsWorld world)
```

- 源码位置: [Systems/PhysicsSystemGroup.cs:935](../Systems/PhysicsSystemGroup.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `world` | ref [PhysicsWorld](PhysicsWorld.md) | `ref` 参数，方法会直接读写调用方传入的值。 |

### 伪代码

1. 如果满足 `world.RefitSlotEntries == null`，进入条件分支。
2. 循环处理 `for (int i = 0; i < 4; i++)`.
3. 如果满足 `world.RefitSlotEntries[i] != null`，进入条件分支。
4. 调用 `UnsafeUtility.Free(...)`.
5. 更新 `world.RefitSlotEntries[i]`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[PhysicsWorld](PhysicsWorld.md)

## HandleRefitEnlargeOverflow

- 签名:

```csharp
static unsafe void HandleRefitEnlargeOverflow(ref PhysicsWorld world)
```

- 源码位置: [Systems/PhysicsSystemGroup.cs:952](../Systems/PhysicsSystemGroup.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `world` | ref [PhysicsWorld](PhysicsWorld.md) | `ref` 参数，方法会直接读写调用方传入的值。 |

### 伪代码

1. 更新 `const int MaxRefitRetries`.
2. 更新 `int cellCount`.
3. 如果满足 `cellCount == 0`，进入条件分支。
4. 循环处理 `for (int attempt = 0; attempt < MaxRefitRetries; attempt++)`.
5. 如果满足 `world.EnlargeBuffer.OverflowFlag == 0`，进入条件分支。
6. 调用 `world.EnlargeBuffer.GrowOverflowed(...)`.
7. 调用 `world.EnlargeBuffer.ResetAll(...)`.
8. 调用 `ReleaseRefitEntries(...)`.
9. 更新 `JobHandle retryHandle`.
10. 执行 `ref world, default, forceRefit: true);`.
11. 调用 `retryHandle.Complete(...)`.
12. 调用 `ReleaseRefitEntries(...)`.
13. 如果满足 `world.EnlargeBuffer.OverflowFlag != 0`，进入条件分支。
14. 调用 `UnityEngine.Debug.LogError(...)`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[AABB](AABB.md), [BVHRefitSystem](BVHRefitSystem.md), [CellEnlargeList](CellEnlargeList.md), [PhysicsWorld](PhysicsWorld.md)

## CountGlobalChunks

- 签名:

```csharp
static unsafe int CountGlobalChunks(ref PhysicsWorld world)
```

- 源码位置: [Systems/PhysicsSystemGroup.cs:996](../Systems/PhysicsSystemGroup.cs)
- 返回值: `int`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `world` | ref [PhysicsWorld](PhysicsWorld.md) | `ref` 参数，方法会直接读写调用方传入的值。 |

### 伪代码

1. 更新 `int archCount`.
2. 更新 `int xfBitIndex`.
3. 更新 `int total`.
4. 循环处理 `for (int ai = 0; ai < archCount; ai++)`.
5. 更新 `Archetype* arch`.
6. 如果满足 `arch->Signature.Has(xfBitIndex) && arch->CompanionSlotCount > 0`，进入条件分支。
7. 更新 `total +`.
8. 返回 `total`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[PhysicsWorld](PhysicsWorld.md)
