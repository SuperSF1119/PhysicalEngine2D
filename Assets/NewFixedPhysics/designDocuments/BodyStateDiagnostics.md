# BodyStateDiagnostics

## 开头综述

- 类型: `class`
- 命名空间: `CustomECS.Physics`
- 说明: 承载业务逻辑或工具方法的类型。
- 源码位置:
  - [Systems/PhysicsSystemGroup.cs:511](../Systems/PhysicsSystemGroup.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `Capacity` | int | 数据成员，供类型方法读取或更新。 |
| `MaxLogRecords` | int | 常量配置或固定参数，在运行期不变。 |

### 方法参数总览

| 方法 | 参数 | 类型 | 注解 |
|---|---|---|---|
| [Allocate](#allocate) | 无 | 无 | 无 |
| [Dump](#dump) | `world` | [PhysicsWorld](PhysicsWorld.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [StageName](#stagename) | `stage` | int | 调用方传入的业务参数。 |
| [ReasonName](#reasonname) | `flags` | int | 调用方传入的业务参数。 |
| [AppendReason](#appendreason) | `result` | string | `ref` 参数，方法会直接读写调用方传入的值。 |
| [AppendReason](#appendreason) | `flags` | int | 调用方传入的业务参数。 |
| [AppendReason](#appendreason) | `bit` | int | 调用方传入的业务参数。 |
| [AppendReason](#appendreason) | `name` | string | 调用方传入的业务参数。 |
| [RawFPToDouble](#rawfptodouble) | `rawValue` | long | 调用方传入的业务参数。 |

### 内部引用

[BodyStateDiagnosticBuffer](BodyStateDiagnosticBuffer.md), [PhysicsWorld](PhysicsWorld.md)

## Allocate

- 签名:

```csharp
public static BodyStateDiagnosticBuffer* Allocate()
```

- 源码位置: [Systems/PhysicsSystemGroup.cs:514](../Systems/PhysicsSystemGroup.cs)
- 返回值: `[BodyStateDiagnosticBuffer](BodyStateDiagnosticBuffer.md)*`

### 入参

无

### 伪代码

1. 更新 `BodyStateDiagnosticBuffer* diagnostics`.
2. 调用 `UnsafeUtility.Malloc(...)`.
3. 调用 `sizeof(...)`.
4. 更新 `diagnostics->Count`.
5. 更新 `diagnostics->Dropped`.
6. 更新 `diagnostics->Capacity`.
7. 更新 `diagnostics->Records`.
8. 调用 `UnsafeUtility.Malloc(...)`.
9. 调用 `sizeof(...)`.
10. 执行 `64,`.
11. 执行 `Allocator.TempJob);`.
12. 调用 `UnsafeUtility.MemClear(...)`.
13. 执行 `diagnostics->Records,`.
14. 调用 `sizeof(...)`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[BodyStateDiagnosticBuffer](BodyStateDiagnosticBuffer.md), [BodyStateDiagnosticRecord](BodyStateDiagnosticRecord.md)

## Dump

- 签名:

```csharp
public static void Dump(ref PhysicsWorld world)
```

- 源码位置: [Systems/PhysicsSystemGroup.cs:535](../Systems/PhysicsSystemGroup.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `world` | ref [PhysicsWorld](PhysicsWorld.md) | `ref` 参数，方法会直接读写调用方传入的值。 |

### 伪代码

1. 如果满足 `world.SolverTempBodyStateDiagnostics == 0`，进入条件分支。
2. 返回 `void`.
3. 更新 `BodyStateDiagnosticBuffer* diagnostics`.
4. 执行 `(BodyStateDiagnosticBuffer*)world.SolverTempBodyStateDiagnostics;`.
5. 更新 `int total`.
6. 更新 `int dropped`.
7. 更新 `int count`.
8. 如果满足 `total == 0 && dropped == 0`，进入条件分支。
9. 返回 `void`.
10. 调用 `UnityEngine.Debug.LogWarning(...)`.
11. 更新 `$"[Solver][BodyStateDiag] records`.
12. 更新 `int logCount`.
13. 循环处理 `for (int i = 0; i < logCount; i++)`.
14. 更新 `BodyStateDiagnosticRecord r`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[BodyStateDiagnosticBuffer](BodyStateDiagnosticBuffer.md), [BodyStateDiagnosticRecord](BodyStateDiagnosticRecord.md), [PhysicsWorld](PhysicsWorld.md)

## StageName

- 签名:

```csharp
public static string StageName(int stage)
```

- 源码位置: [Systems/PhysicsSystemGroup.cs:572](../Systems/PhysicsSystemGroup.cs)
- 返回值: `string`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `stage` | int | 调用方传入的业务参数。 |

### 伪代码

1. 调用 `switch(...)`.
2. 执行 `case BodyStateDiagnosticRecorder.StageAfterGather: return "AfterGather";`.
3. 执行 `case BodyStateDiagnosticRecorder.StageAfterPrepare: return "AfterPrepare";`.
4. 执行 `case BodyStateDiagnosticRecorder.StageSolverStart: return "SolverStart";`.
5. 执行 `case BodyStateDiagnosticRecorder.StageAfterIntegrateVelocities: return "AfterIntegrateVelocities";`.
6. 执行 `case BodyStateDiagnosticRecorder.StageAfterWarmStart: return "AfterWarmStart";`.
7. 执行 `case BodyStateDiagnosticRecorder.StageAfterSolveBiased: return "AfterSolveBiased";`.
8. 执行 `case BodyStateDiagnosticRecorder.StageAfterIntegratePositions: return "AfterIntegratePositions";`.
9. 执行 `case BodyStateDiagnosticRecorder.StageAfterSolveUnbiased: return "AfterSolveUnbiased";`.
10. 执行 `case BodyStateDiagnosticRecorder.StageAfterRestitution: return "AfterRestitution";`.
11. 执行 `case BodyStateDiagnosticRecorder.StageBeforeScatter: return "BeforeScatter";`.
12. 调用 `Unknown(...)`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[BodyStateDiagnosticRecorder](BodyStateDiagnosticRecorder.md)

## ReasonName

- 签名:

```csharp
public static string ReasonName(int flags)
```

- 源码位置: [Systems/PhysicsSystemGroup.cs:590](../Systems/PhysicsSystemGroup.cs)
- 返回值: `string`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `flags` | int | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `string result`.
2. 调用 `AppendReason(...)`.
3. 调用 `AppendReason(...)`.
4. 调用 `AppendReason(...)`.
5. 调用 `AppendReason(...)`.
6. 调用 `AppendReason(...)`.
7. 返回 `result.Length == 0 ? "None" : result`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[BodyStateDiagnosticRecorder](BodyStateDiagnosticRecorder.md)

## AppendReason

- 签名:

```csharp
static void AppendReason(ref string result, int flags, int bit, string name)
```

- 源码位置: [Systems/PhysicsSystemGroup.cs:601](../Systems/PhysicsSystemGroup.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `result` | ref string | `ref` 参数，方法会直接读写调用方传入的值。 |
| `flags` | int | 调用方传入的业务参数。 |
| `bit` | int | 调用方传入的业务参数。 |
| `name` | string | 调用方传入的业务参数。 |

### 伪代码

1. 如果满足 `(flags & bit) == 0`，进入条件分支。
2. 返回 `void`.
3. 如果满足 `result.Length > 0`，进入条件分支。
4. 更新 `result +`.
5. 更新 `result +`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

## RawFPToDouble

- 签名:

```csharp
static double RawFPToDouble(long rawValue)
```

- 源码位置: [Systems/PhysicsSystemGroup.cs:611](../Systems/PhysicsSystemGroup.cs)
- 返回值: `double`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `rawValue` | long | 调用方传入的业务参数。 |

### 伪代码

1. 返回 `rawValue / 4294967296.0`.

### 代码注解

- 返回语句决定调用方能获取的结果或提前结束条件。
