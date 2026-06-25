# PhysicsJobCompletionTrace

## 开头综述

- 类型: `class`
- 命名空间: `CustomECS.Physics`
- 说明: 承载业务逻辑或工具方法的类型。
- 源码位置:
  - [Systems/PhysicsSystemGroup.cs:72](../Systems/PhysicsSystemGroup.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `MaxDumpRecords` | int | 常量配置或固定参数，在运行期不变。 |
| `MaxThreadTraceSlots` | int | 常量配置或固定参数，在运行期不变。 |

### 方法参数总览

| 方法 | 参数 | 类型 | 注解 |
|---|---|---|---|
| [Allocate](#allocate) | `capacity` | int | 数量、容量或边界参数。 |
| [Allocate](#allocate) | `frameIndex` | int | 句柄或标识，用于定位存储记录。 |
| [Free](#free) | `buffer` | [PhysicsJobCompletionTraceBuffer](PhysicsJobCompletionTraceBuffer.md)* | 调用方传入的业务参数。 |
| [Record](#record) | `buffer` | [PhysicsJobCompletionTraceBuffer](PhysicsJobCompletionTraceBuffer.md)* | 调用方传入的业务参数。 |
| [Record](#record) | `phase` | int | 调用方传入的业务参数。 |
| [Record](#record) | `threadIndex` | int | 句柄或标识，用于定位存储记录。 |
| [Record](#record) | `cellIndex` | int | 句柄或标识，用于定位存储记录。 |
| [Record](#record) | `localEvent0` | int | 调用方传入的业务参数。 |
| [Record](#record) | `localEvent1` | int | 调用方传入的业务参数。 |
| [Record](#record) | `localEvent2` | int | 调用方传入的业务参数。 |
| [Record](#record) | `localEvent3` | int | 调用方传入的业务参数。 |
| [Record](#record) | `overflowFlag` | int | 调用方传入的业务参数。 |
| [Record](#record) | `overflowReasonFlags` | int | 调用方传入的业务参数。 |
| [Dump](#dump) | `buffer` | [PhysicsJobCompletionTraceBuffer](PhysicsJobCompletionTraceBuffer.md)* | 调用方传入的业务参数。 |
| [Dump](#dump) | `label` | string | 调用方传入的业务参数。 |
| [FormatTiming](#formattiming) | `buffer` | [PhysicsJobCompletionTraceBuffer](PhysicsJobCompletionTraceBuffer.md)* | 调用方传入的业务参数。 |
| [FormatTiming](#formattiming) | `record` | [PhysicsJobCompletionTraceRecord](PhysicsJobCompletionTraceRecord.md) | 调用方传入的业务参数。 |
| [FormatRecord](#formatrecord) | `label` | string | 调用方传入的业务参数。 |
| [FormatRecord](#formatrecord) | `buffer` | [PhysicsJobCompletionTraceBuffer](PhysicsJobCompletionTraceBuffer.md)* | 调用方传入的业务参数。 |
| [FormatRecord](#formatrecord) | `record` | [PhysicsJobCompletionTraceRecord](PhysicsJobCompletionTraceRecord.md) | 调用方传入的业务参数。 |

### 内部引用

[PhysicsJobCompletionTraceBuffer](PhysicsJobCompletionTraceBuffer.md), [PhysicsJobCompletionTraceRecord](PhysicsJobCompletionTraceRecord.md)

## Allocate

- 签名:

```csharp
public static PhysicsJobCompletionTraceBuffer* Allocate(int capacity, int frameIndex)
```

- 源码位置: [Systems/PhysicsSystemGroup.cs:75](../Systems/PhysicsSystemGroup.cs)
- 返回值: `[PhysicsJobCompletionTraceBuffer](PhysicsJobCompletionTraceBuffer.md)*`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `capacity` | int | 数量、容量或边界参数。 |
| `frameIndex` | int | 句柄或标识，用于定位存储记录。 |

### 伪代码

1. 如果满足 `capacity <= 0`，进入条件分支。
2. 返回 `null`.
3. 更新 `PhysicsJobCompletionTraceBuffer* buffer`.
4. 调用 `UnsafeUtility.Malloc(...)`.
5. 调用 `sizeof(...)`.
6. 更新 `buffer->Count`.
7. 更新 `buffer->Dropped`.
8. 更新 `buffer->Capacity`.
9. 更新 `buffer->FrameIndex`.
10. 更新 `buffer->StartTicks`.
11. 更新 `buffer->Frequency`.
12. 更新 `buffer->Records`.
13. 调用 `UnsafeUtility.Malloc(...)`.
14. 调用 `sizeof(...)`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[PhysicsJobCompletionTraceBuffer](PhysicsJobCompletionTraceBuffer.md), [PhysicsJobCompletionTraceRecord](PhysicsJobCompletionTraceRecord.md)

## Free

- 签名:

```csharp
public static void Free(PhysicsJobCompletionTraceBuffer* buffer)
```

- 源码位置: [Systems/PhysicsSystemGroup.cs:103](../Systems/PhysicsSystemGroup.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `buffer` | [PhysicsJobCompletionTraceBuffer](PhysicsJobCompletionTraceBuffer.md)* | 调用方传入的业务参数。 |

### 伪代码

1. 如果满足 `buffer == null`，进入条件分支。
2. 返回 `void`.
3. 如果满足 `buffer->Records != null`，进入条件分支。
4. 调用 `UnsafeUtility.Free(...)`.
5. 如果满足 `buffer->ThreadCounts != null`，进入条件分支。
6. 调用 `UnsafeUtility.Free(...)`.
7. 调用 `UnsafeUtility.Free(...)`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[PhysicsJobCompletionTraceBuffer](PhysicsJobCompletionTraceBuffer.md)

## Record

- 签名:

```csharp
public static void Record( PhysicsJobCompletionTraceBuffer* buffer, int phase, int threadIndex, int cellIndex, int localEvent0, int localEvent1, int localEvent2, int localEvent3, int overflowFlag, int overflowReasonFlags)
```

- 源码位置: [Systems/PhysicsSystemGroup.cs:116](../Systems/PhysicsSystemGroup.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `buffer` | [PhysicsJobCompletionTraceBuffer](PhysicsJobCompletionTraceBuffer.md)* | 调用方传入的业务参数。 |
| `phase` | int | 调用方传入的业务参数。 |
| `threadIndex` | int | 句柄或标识，用于定位存储记录。 |
| `cellIndex` | int | 句柄或标识，用于定位存储记录。 |
| `localEvent0` | int | 调用方传入的业务参数。 |
| `localEvent1` | int | 调用方传入的业务参数。 |
| `localEvent2` | int | 调用方传入的业务参数。 |
| `localEvent3` | int | 调用方传入的业务参数。 |
| `overflowFlag` | int | 调用方传入的业务参数。 |
| `overflowReasonFlags` | int | 调用方传入的业务参数。 |

### 伪代码

1. 如果满足 `buffer == null || buffer->Records == null`，进入条件分支。
2. 返回 `void`.
3. 更新 `int order`.
4. 更新 `int recordIndex`.
5. 如果满足 `recordIndex < 0 || recordIndex >= buffer->Capacity`，进入条件分支。
6. 调用 `Interlocked.Increment(...)`.
7. 返回 `void`.
8. 更新 `int threadOrder`.
9. 如果满足 `threadIndex >= 0 && threadIndex < MaxThreadTraceSlots && buffer->ThreadCounts != null`，进入条件分支。
10. 更新 `threadOrder`.
11. 更新 `buffer->Records[recordIndex]`.
12. 更新 `Order`.
13. 更新 `ThreadIndex`.
14. 更新 `ThreadOrder`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[PhysicsJobCompletionTraceBuffer](PhysicsJobCompletionTraceBuffer.md), [PhysicsJobCompletionTraceRecord](PhysicsJobCompletionTraceRecord.md)

## Dump

- 签名:

```csharp
public static void Dump(PhysicsJobCompletionTraceBuffer* buffer, string label)
```

- 源码位置: [Systems/PhysicsSystemGroup.cs:160](../Systems/PhysicsSystemGroup.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `buffer` | [PhysicsJobCompletionTraceBuffer](PhysicsJobCompletionTraceBuffer.md)* | 调用方传入的业务参数。 |
| `label` | string | 调用方传入的业务参数。 |

### 伪代码

1. 如果满足 `buffer == null`，进入条件分支。
2. 返回 `void`.
3. 更新 `int written`.
4. 更新 `int logCount`.
5. 调用 `UnityEngine.Debug.Log(...)`.
6. 更新 `$"[JobCompletionTrace][{label}] frame`.
7. 更新 `$"written`.
8. 循环处理 `for (int i = 0; i < logCount; i++)`.
9. 更新 `PhysicsJobCompletionTraceRecord record`.
10. 调用 `UnityEngine.Debug.Log(...)`.
11. 如果满足 `written > logCount`，进入条件分支。
12. 调用 `UnityEngine.Debug.Log(...)`.
13. 更新 `$"[JobCompletionTrace][{label}] frame`.
14. 执行 `$"after first {MaxDumpRecords} to avoid log flooding.");`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[PhysicsJobCompletionTraceBuffer](PhysicsJobCompletionTraceBuffer.md), [PhysicsJobCompletionTraceRecord](PhysicsJobCompletionTraceRecord.md)

## FormatTiming

- 签名:

```csharp
static string FormatTiming(PhysicsJobCompletionTraceBuffer* buffer, PhysicsJobCompletionTraceRecord record)
```

- 源码位置: [Systems/PhysicsSystemGroup.cs:185](../Systems/PhysicsSystemGroup.cs)
- 返回值: `string`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `buffer` | [PhysicsJobCompletionTraceBuffer](PhysicsJobCompletionTraceBuffer.md)* | 调用方传入的业务参数。 |
| `record` | [PhysicsJobCompletionTraceRecord](PhysicsJobCompletionTraceRecord.md) | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `long elapsedTicks`.
2. 更新 `double elapsedMs`.
3. 执行 `? elapsedTicks * 1000.0 / buffer->Frequency`.
4. 执行 `: 0.0;`.
5. 返回 `void`.
6. 更新 `$"thread`.
7. 更新 `$"completedTicks`.
8. 执行 `$"t+{elapsedMs:F3}ms";`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[PhysicsJobCompletionTraceBuffer](PhysicsJobCompletionTraceBuffer.md), [PhysicsJobCompletionTraceRecord](PhysicsJobCompletionTraceRecord.md)

## FormatRecord

- 签名:

```csharp
static string FormatRecord(string label, PhysicsJobCompletionTraceBuffer* buffer, PhysicsJobCompletionTraceRecord record)
```

- 源码位置: [Systems/PhysicsSystemGroup.cs:198](../Systems/PhysicsSystemGroup.cs)
- 返回值: `string`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `label` | string | 调用方传入的业务参数。 |
| `buffer` | [PhysicsJobCompletionTraceBuffer](PhysicsJobCompletionTraceBuffer.md)* | 调用方传入的业务参数。 |
| `record` | [PhysicsJobCompletionTraceRecord](PhysicsJobCompletionTraceRecord.md) | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `string timing`.
2. 调用 `switch(...)`.
3. 执行 `case PhysicsJobCompletionTracePhase.BroadPhasePairFinding:`.
4. 返回 `void`.
5. 更新 `$"[JobCompletionTrace][{label}] order`.
6. 更新 `$"frame`.
7. 更新 `$"{timing}, localEvent`.
8. 更新 `$"moved`.
9. 更新 `$"ddPairs`.
10. 更新 `$"overflow`.
11. 执行 `case PhysicsJobCompletionTracePhase.NarrowPhasePerCell:`.
12. 返回 `void`.
13. 更新 `$"[JobCompletionTrace][{label}] order`.
14. 更新 `$"frame`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[PhysicsJobCompletionTraceBuffer](PhysicsJobCompletionTraceBuffer.md), [PhysicsJobCompletionTracePhase](PhysicsJobCompletionTracePhase.md), [PhysicsJobCompletionTraceRecord](PhysicsJobCompletionTraceRecord.md)
