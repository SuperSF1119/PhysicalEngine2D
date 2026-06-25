# BroadPhaseSystem

## 开头综述

- 类型: `class`
- 命名空间: `CustomECS.Physics`
- 说明: BroadPhase 调度器。负责 Pre-A → Phase A → Post-A → Phase B 全链路。 Pre-A ([FatAABBComputeJob](FatAABBComputeJob.md)) 依赖 ECS Chunk API, 当前占位。 Phase A/Post-A/Phase B 已完整实现, 由 [PerCellRequestBuffers](PerCellRequestBuffers.md) 驱动。 #01 BroadPhase 全链路调度器。 计划归属: impl-broadphase + impl-systems 计划文件: .cursor/plans/ecs_physics_full_v1_3c2cbe30.plan.md 对应文档: Docs/Modules/Infrastructure/[PhysicsSystemGroup](PhysicsSystemGroup.md).md §2-§3 (Complete()⓪) 调度链 (对齐计划文档 [PhysicsSystemGroup](PhysicsSystemGroup.md).md §3): Pre-A (per-slot [FatAABBComputeJob](FatAABBComputeJob.md) 链式) → Phase A ([CellBVHUpdateJob](CellBVHUpdateJob.md), 全 Cell 调度, 非 Dirty early-exit + Pre-A 溢出 skip) → Post-A ([CellTrackerFinalizeJob](CellTrackerFinalizeJob.md), Capacity 范围调度, SafeCount 外 early-exit) → Phase B ([PairFindingJob](PairFindingJob.md), 全 Cell 调度, MovedList 空 early-exit) → Complete()⓪ (全链路唯一同步点: 正确性屏障) → [Pre-A 溢出重试: GlobalOverflowFlag → Resize → 重跑全链 → Complete()⓪] → [Phase B 溢出重试: [CellNarrowBuffer](CellNarrowBuffer.md).OverflowFlag → Resize → 重跑 PairFinding → Complete] 同步点: 仅 Complete()⓪ (Phase B 末尾正确性屏障)。 Pre-A → Phase A → Post-A → Phase B 之间 0 Complete, 纯 JobHandle 链式。 Phase A/B 使用全 Cell 范围调度 + Job 内 early-exit, 消除 DirtyCellCollector 同步点。
- 源码位置:
  - [Systems/BroadPhaseSystem.cs:38](../Systems/BroadPhaseSystem.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `MaxPreARetries` | int | 常量配置或固定参数，在运行期不变。 |
| `EnablePreADiagnostics` | bool | Pre-A 请求缓冲溢出重试最大次数 (翻倍扩容, 8 次 = 256× 初始容量)。 |
| `PreADiagnosticCapacity` | int | 常量配置或固定参数，在运行期不变。 |
| `MaxPhaseBOverflowDiagnosticLogs` | int | 常量配置或固定参数，在运行期不变。 |

### 方法参数总览

| 方法 | 参数 | 类型 | 注解 |
|---|---|---|---|
| [Execute](#execute) | `world` | [PhysicsWorld](PhysicsWorld.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [ScheduleAndComplete](#scheduleandcomplete) | `world` | [PhysicsWorld](PhysicsWorld.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [ScheduleAndComplete](#scheduleandcomplete) | `cellCount` | int | 数量、容量或边界参数。 |
| [ScheduleAndComplete](#scheduleandcomplete) | `forceUpdateAll` | bool | 调用方传入的业务参数。 |
| [DumpPreADiagnostics](#dumppreadiagnostics) | `diagnostics` | [PreADiagnosticBuffer](PreADiagnosticBuffer.md)* | 调用方传入的业务参数。 |
| [DumpPreADiagnostics](#dumppreadiagnostics) | `forceUpdateAll` | bool | 调用方传入的业务参数。 |
| [PreADiagnosticReasonName](#preadiagnosticreasonname) | `reason` | int | 调用方传入的业务参数。 |
| [FormatQ16](#formatq16) | `value` | int | 调用方传入的业务参数。 |
| [Q16ToDouble](#q16todouble) | `value` | int | 调用方传入的业务参数。 |
| [FPToDouble](#fptodouble) | `rawValue` | long | 调用方传入的业务参数。 |
| [HandlePreAOverflow](#handlepreaoverflow) | `world` | [PhysicsWorld](PhysicsWorld.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [HandlePreAOverflow](#handlepreaoverflow) | `cellCount` | int | 数量、容量或边界参数。 |
| [SyncMovedListCapacity](#syncmovedlistcapacity) | `world` | [PhysicsWorld](PhysicsWorld.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [IsPhaseBRetryableNarrowOverflow](#isphasebretryablenarrowoverflow) | `reasons` | int | 调用方传入的业务参数。 |
| [GatherFailureReasonName](#gatherfailurereasonname) | `reason` | int | 调用方传入的业务参数。 |
| [GatherFailureStageName](#gatherfailurestagename) | `stage` | int | 调用方传入的业务参数。 |
| [LogPhaseBOverflowDetails](#logphaseboverflowdetails) | `world` | [PhysicsWorld](PhysicsWorld.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [LogPhaseBOverflowDetails](#logphaseboverflowdetails) | `cellIndex` | int | 句柄或标识，用于定位存储记录。 |
| [LogPhaseBOverflowDetails](#logphaseboverflowdetails) | `attempt` | int | 调用方传入的业务参数。 |
| [HandlePhaseBOverflowRetry](#handlephaseboverflowretry) | `world` | [PhysicsWorld](PhysicsWorld.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [HandlePhaseBOverflowRetry](#handlephaseboverflowretry) | `cellCount` | int | 数量、容量或边界参数。 |

### 内部引用

[CellBVHUpdateJob](CellBVHUpdateJob.md), [CellNarrowBuffer](CellNarrowBuffer.md), [CellTrackerFinalizeJob](CellTrackerFinalizeJob.md), [FatAABBComputeJob](FatAABBComputeJob.md), [PairFindingJob](PairFindingJob.md), [PerCellRequestBuffers](PerCellRequestBuffers.md), [PhysicsSystemGroup](PhysicsSystemGroup.md), [PhysicsWorld](PhysicsWorld.md), [PreADiagnosticBuffer](PreADiagnosticBuffer.md)

## Execute

- 签名:

```csharp
public static void Execute(ref PhysicsWorld world)
```

- 源码位置: [Systems/BroadPhaseSystem.cs:44](../Systems/BroadPhaseSystem.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `world` | ref [PhysicsWorld](PhysicsWorld.md) | `ref` 参数，方法会直接读写调用方传入的值。 |

### 伪代码

1. 更新 `int cellCount`.
2. 如果满足 `cellCount == 0`，进入条件分支。
3. 调用 `world.RequestBuffers.ResetAll(...)`.
4. 调用 `world.MovedLists.ResetAll(...)`.
5. 调用 `world.ChangedShapes.Reset(...)`.
6. 调用 `world.NarrowPhaseBuffers.ResetAll(...)`.
7. 调用 `world.BroadPhasePairs.ResetOverflowFlags(...)`.
8. 调用 `ScheduleAndComplete(...)`.
9. 调用 `HandlePreAOverflow(...)`.
10. 调用 `HandlePhaseBOverflowRetry(...)`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[CellNarrowBuffer](CellNarrowBuffer.md), [PhysicsWorld](PhysicsWorld.md)

## ScheduleAndComplete

- 签名:

```csharp
static void ScheduleAndComplete(ref PhysicsWorld world, int cellCount, bool forceUpdateAll)
```

- 源码位置: [Systems/BroadPhaseSystem.cs:82](../Systems/BroadPhaseSystem.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `world` | ref [PhysicsWorld](PhysicsWorld.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| `cellCount` | int | 数量、容量或边界参数。 |
| `forceUpdateAll` | bool | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `int archCount`.
2. 更新 `int xfBitIndex`.
3. 更新 `ref var settings`.
4. 更新 `int fatMarginQ16`.
5. 更新 `int cellSizeInvQ16`.
6. 更新 `PreAChunkEntry** slotEntries`.
7. 循环处理 `for (int i = 0; i < 4; i++) slotEntries[i] = null;`.
8. 更新 `PreADiagnosticBuffer* diagnostics`.
9. 如果满足 `EnablePreADiagnostics`，进入条件分支。
10. 更新 `diagnostics`.
11. 调用 `sizeof(...)`.
12. 更新 `diagnostics->Records`.
13. 调用 `sizeof(...)`.
14. 更新 `diagnostics->Count`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[BodyColdFields](BodyColdFields.md), [BroadPhasePairCache](BroadPhasePairCache.md), [CellBVHUpdateJob](CellBVHUpdateJob.md), [CellTrackerFinalizeJob](CellTrackerFinalizeJob.md), [CellTrackerStore](CellTrackerStore.md), [ChangedShapeBuffer](ChangedShapeBuffer.md), [FatAABBComputeJob](FatAABBComputeJob.md), [GatherLookup](GatherLookup.md), [PairFindingJob](PairFindingJob.md), [PerCellRequestBuffers](PerCellRequestBuffers.md), [PhysicsJobCompletionTrace](PhysicsJobCompletionTrace.md), [PhysicsJobCompletionTraceBuffer](PhysicsJobCompletionTraceBuffer.md), [PhysicsWorld](PhysicsWorld.md), [PreAChunkEntry](PreAChunkEntry.md), [PreADiagnosticBuffer](PreADiagnosticBuffer.md), [PreADiagnosticRecord](PreADiagnosticRecord.md)

## DumpPreADiagnostics

- 签名:

```csharp
static void DumpPreADiagnostics(PreADiagnosticBuffer* diagnostics, bool forceUpdateAll)
```

- 源码位置: [Systems/BroadPhaseSystem.cs:273](../Systems/BroadPhaseSystem.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `diagnostics` | [PreADiagnosticBuffer](PreADiagnosticBuffer.md)* | 调用方传入的业务参数。 |
| `forceUpdateAll` | bool | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `const int MaxLogRecords`.
2. 如果满足 `diagnostics == null`，进入条件分支。
3. 返回 `void`.
4. 更新 `int safeCount`.
5. 执行 `? diagnostics->Count`.
6. 执行 `: diagnostics->Capacity;`.
7. 调用 `UnityEngine.Debug.LogWarning(...)`.
8. 更新 `$"[BroadPhase][Pre-A Diagnostic] forceUpdateAll`.
9. 更新 `$"records`.
10. 更新 `$"dropped`.
11. 如果满足 `safeCount <= 0`，进入条件分支。
12. 返回 `void`.
13. 更新 `int logCount`.
14. 循环处理 `for (int i = 0; i < logCount; i++)`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[PreADiagnosticBuffer](PreADiagnosticBuffer.md), [PreADiagnosticRecord](PreADiagnosticRecord.md)

## PreADiagnosticReasonName

- 签名:

```csharp
static string PreADiagnosticReasonName(int reason)
```

- 源码位置: [Systems/BroadPhaseSystem.cs:316](../Systems/BroadPhaseSystem.cs)
- 返回值: `string`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `reason` | int | 调用方传入的业务参数。 |

### 伪代码

1. 调用 `switch(...)`.
2. 执行 `case PreADiagnosticReason.InvalidCellTracker:`.
3. 返回 `"InvalidCellTracker"`.
4. 执行 `case PreADiagnosticReason.NewCellSpanExceeded:`.
5. 返回 `"NewCellSpanExceeded"`.
6. 执行 `case PreADiagnosticReason.OldCellSpanInvalid:`.
7. 返回 `"OldCellSpanInvalid"`.
8. 执行 `case PreADiagnosticReason.ChangedShapesOverflow:`.
9. 返回 `"ChangedShapesOverflow"`.
10. 执行 `case PreADiagnosticReason.MoveRequestOverflow:`.
11. 返回 `"MoveRequestOverflow"`.
12. 执行 `case PreADiagnosticReason.CreateRequestOverflow:`.
13. 返回 `"CreateRequestOverflow"`.
14. 执行 `case PreADiagnosticReason.DestroyRequestOverflow:`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[PreADiagnosticReason](PreADiagnosticReason.md)

## FormatQ16

- 签名:

```csharp
static string FormatQ16(int value)
```

- 源码位置: [Systems/BroadPhaseSystem.cs:341](../Systems/BroadPhaseSystem.cs)
- 返回值: `string`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `value` | int | 调用方传入的业务参数。 |

### 伪代码

1. 返回 `$"{value} ({Q16ToDouble(value):F6})"`.

### 代码注解

- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

## Q16ToDouble

- 签名:

```csharp
static double Q16ToDouble(int value)
```

- 源码位置: [Systems/BroadPhaseSystem.cs:346](../Systems/BroadPhaseSystem.cs)
- 返回值: `double`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `value` | int | 调用方传入的业务参数。 |

### 伪代码

1. 返回 `value / 65536.0`.

### 代码注解

- 返回语句决定调用方能获取的结果或提前结束条件。

## FPToDouble

- 签名:

```csharp
static double FPToDouble(long rawValue)
```

- 源码位置: [Systems/BroadPhaseSystem.cs:351](../Systems/BroadPhaseSystem.cs)
- 返回值: `double`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `rawValue` | long | 调用方传入的业务参数。 |

### 伪代码

1. 返回 `rawValue / 4294967296.0`.

### 代码注解

- 返回语句决定调用方能获取的结果或提前结束条件。

## HandlePreAOverflow

- 签名:

```csharp
static void HandlePreAOverflow(ref PhysicsWorld world, int cellCount)
```

- 源码位置: [Systems/BroadPhaseSystem.cs:356](../Systems/BroadPhaseSystem.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `world` | ref [PhysicsWorld](PhysicsWorld.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| `cellCount` | int | 数量、容量或边界参数。 |

### 伪代码

1. 循环处理 `for (int attempt = 0; attempt < MaxPreARetries; attempt++)`.
2. 更新 `bool reqOverflow`.
3. 更新 `bool csOverflow`.
4. 如果满足 `!reqOverflow && !csOverflow`，进入条件分支。
5. 返回 `void`.
6. 如果满足 `reqOverflow`，进入条件分支。
7. 调用 `world.RequestBuffers.ResizeOverflowed(...)`.
8. 如果满足 `csOverflow`，进入条件分支。
9. 调用 `world.ChangedShapes.Grow(...)`.
10. 调用 `world.RequestBuffers.ResetAll(...)`.
11. 调用 `world.MovedLists.ResetAll(...)`.
12. 调用 `world.ChangedShapes.Reset(...)`.
13. 调用 `world.NarrowPhaseBuffers.ResetAll(...)`.
14. 调用 `world.BroadPhasePairs.ResetOverflowFlags(...)`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[ChangedShapeBuffer](ChangedShapeBuffer.md), [PhysicsWorld](PhysicsWorld.md), [ShapeCold](ShapeCold.md)

## SyncMovedListCapacity

- 签名:

```csharp
static void SyncMovedListCapacity(ref PhysicsWorld world)
```

- 源码位置: [Systems/BroadPhaseSystem.cs:416](../Systems/BroadPhaseSystem.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `world` | ref [PhysicsWorld](PhysicsWorld.md) | `ref` 参数，方法会直接读写调用方传入的值。 |

### 伪代码

1. 更新 `int cellCount`.
2. 循环处理 `for (int i = 0; i < cellCount; i++)`.
3. 更新 `int required`.
4. 执行 `+ world.RequestBuffers.CreateLists[i].Capacity;`.
5. 调用 `world.MovedLists.EnsureCapacity(...)`.

### 代码注解

- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[PhysicsWorld](PhysicsWorld.md)

## IsPhaseBRetryableNarrowOverflow

Phase B 溢出处理循环 (Complete()⓪ 后调用)。 功能: 扫描 [CellNarrowBuffer](CellNarrowBuffer.md).OverflowFlag → 翻倍扩容 → 重跑全 Cell PairFinding → 再次验证, 直到无溢出或达到 MaxRetries 保护性上限。 M02 文档要求: "Retry 后若仍溢出, 继续按观测需求扩容重试或触发保护性断言; 不允许以截断候选对进入 NarrowPhase"。 OverflowFlag 来源: Shape/Pair 容量不足 或 BVH Query 结果截断。 每轮 Resize 翻倍, MaxRetries=8 对应最大 256× 初始容量, 超限触发断言。 ★ Resize 内部 FreeBlocks+ReAlloc 会清空所有 Cell 数据, 因此必须重跑全部 Cell (MovedList 空的 Cell 由 Job 内 early-exit 跳过)。

- 签名:

```csharp
static bool IsPhaseBRetryableNarrowOverflow(int reasons)
```

- 源码位置: [Systems/BroadPhaseSystem.cs:445](../Systems/BroadPhaseSystem.cs)
- 返回值: `bool`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `reasons` | int | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `const int RetryableReasons`.
2. 执行 `CellNarrowOverflowReasons.UniqueShapes |`.
3. 执行 `CellNarrowOverflowReasons.DDPairs |`.
4. 执行 `CellNarrowOverflowReasons.DSPairs |`.
5. 执行 `CellNarrowOverflowReasons.QueryResults;`.
6. 返回 `(reasons & RetryableReasons) != 0`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[CellNarrowOverflowReasons](CellNarrowOverflowReasons.md)

## GatherFailureReasonName

- 签名:

```csharp
static string GatherFailureReasonName(int reason)
```

- 源码位置: [Systems/BroadPhaseSystem.cs:455](../Systems/BroadPhaseSystem.cs)
- 返回值: `string`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `reason` | int | 调用方传入的业务参数。 |

### 伪代码

1. 调用 `switch(...)`.
2. 执行 `case CellNarrowGatherFailureReasons.ShapeCapacity:`.
3. 返回 `"ShapeCapacity"`.
4. 执行 `case CellNarrowGatherFailureReasons.InvalidEntity:`.
5. 返回 `"InvalidEntity"`.
6. 执行 `case CellNarrowGatherFailureReasons.InvalidShapeSlot:`.
7. 返回 `"InvalidShapeSlot"`.
8. 执行 `case CellNarrowGatherFailureReasons.MissingCompanionSlot:`.
9. 返回 `"MissingCompanionSlot"`.
10. 执行 `case CellNarrowGatherFailureReasons.NullCompanionSlot:`.
11. 返回 `"NullCompanionSlot"`.
12. 执行 `default:`.
13. 返回 `$"Unknown({reason})"`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[CellNarrowGatherFailureReasons](CellNarrowGatherFailureReasons.md)

## GatherFailureStageName

- 签名:

```csharp
static string GatherFailureStageName(int stage)
```

- 源码位置: [Systems/BroadPhaseSystem.cs:474](../Systems/BroadPhaseSystem.cs)
- 返回值: `string`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `stage` | int | 调用方传入的业务参数。 |

### 伪代码

1. 调用 `switch(...)`.
2. 执行 `case CellNarrowGatherFailureStages.MovedShape:`.
3. 返回 `"MovedShape"`.
4. 执行 `case CellNarrowGatherFailureStages.CachedPairA:`.
5. 返回 `"CachedPairA"`.
6. 执行 `case CellNarrowGatherFailureStages.CachedPairB:`.
7. 返回 `"CachedPairB"`.
8. 执行 `case CellNarrowGatherFailureStages.DDHit:`.
9. 返回 `"DDHit"`.
10. 执行 `case CellNarrowGatherFailureStages.DSHit:`.
11. 返回 `"DSHit"`.
12. 执行 `default:`.
13. 返回 `$"Unknown({stage})"`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[CellNarrowGatherFailureStages](CellNarrowGatherFailureStages.md)

## LogPhaseBOverflowDetails

- 签名:

```csharp
static void LogPhaseBOverflowDetails(ref PhysicsWorld world, int cellIndex, int attempt)
```

- 源码位置: [Systems/BroadPhaseSystem.cs:493](../Systems/BroadPhaseSystem.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `world` | ref [PhysicsWorld](PhysicsWorld.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| `cellIndex` | int | 句柄或标识，用于定位存储记录。 |
| `attempt` | int | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `ref var npBuf`.
2. 更新 `ref var buf`.
3. 更新 `ref var pairCache`.
4. 更新 `int reasons`.
5. 如果满足 `(reasons & CellNarrowOverflowReasons.UniqueShapes) != 0`，进入条件分支。
6. 调用 `UnityEngine.Debug.LogWarning(...)`.
7. 更新 `$"[BroadPhase][PhaseB Overflow Detail] attempt`.
8. 更新 `$"UniqueShapes current`.
9. 如果满足 `(reasons & CellNarrowOverflowReasons.InvalidShapeRef) != 0`，进入条件分支。
10. 更新 `int movedCount`.
11. 调用 `UnityEngine.Debug.LogWarning(...)`.
12. 更新 `$"[BroadPhase][PhaseB Overflow Detail] attempt`.
13. 更新 `$"InvalidShapeRef reason`.
14. 更新 `$"stage`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[CellNarrowOverflowReasons](CellNarrowOverflowReasons.md), [PhysicsWorld](PhysicsWorld.md)

## HandlePhaseBOverflowRetry

- 签名:

```csharp
static void HandlePhaseBOverflowRetry(ref PhysicsWorld world, int cellCount)
```

- 源码位置: [Systems/BroadPhaseSystem.cs:549](../Systems/BroadPhaseSystem.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `world` | ref [PhysicsWorld](PhysicsWorld.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| `cellCount` | int | 数量、容量或边界参数。 |

### 伪代码

1. 更新 `const int MaxRetries`.
2. 更新 `ref var npBuf`.
3. 循环处理 `for (int attempt = 0; attempt < MaxRetries; attempt++)`.
4. 更新 `bool hasNarrowOverflow`.
5. 更新 `bool hasNonRetryableNarrowOverflow`.
6. 更新 `int narrowOverflowCells`.
7. 更新 `int narrowOverflowLogs`.
8. 循环处理 `for (int i = 0; i < cellCount; i++)`.
9. 如果满足 `npBuf.CellBuffers[i].OverflowFlag`，进入条件分支。
10. 更新 `int reasons`.
11. 调用 `IsPhaseBRetryableNarrowOverflow(...)`.
12. 更新 `hasNarrowOverflow |`.
13. 更新 `hasNonRetryableNarrowOverflow |`.
14. 执行 `narrowOverflowCells++;`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[BodyColdFields](BodyColdFields.md), [BroadPhasePairCache](BroadPhasePairCache.md), [GatherLookup](GatherLookup.md), [PairFindingJob](PairFindingJob.md), [PhysicsJobCompletionTrace](PhysicsJobCompletionTrace.md), [PhysicsJobCompletionTraceBuffer](PhysicsJobCompletionTraceBuffer.md), [PhysicsWorld](PhysicsWorld.md)
