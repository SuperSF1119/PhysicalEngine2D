# BodyStateDiagnosticRecorder

## 开头综述

- 类型: `class`
- 命名空间: `CustomECS.Physics`
- 说明: 承载业务逻辑或工具方法的类型。
- 源码位置:
  - [Systems/PhysicsSystemGroup.cs:396](../Systems/PhysicsSystemGroup.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `StageAfterGather` | int | 数据成员，供类型方法读取或更新。 |
| `StageAfterPrepare` | int | 数据成员，供类型方法读取或更新。 |
| `StageSolverStart` | int | 数据成员，供类型方法读取或更新。 |
| `StageAfterIntegrateVelocities` | int | 数据成员，供类型方法读取或更新。 |
| `StageAfterWarmStart` | int | 数据成员，供类型方法读取或更新。 |
| `StageAfterSolveBiased` | int | 数据成员，供类型方法读取或更新。 |
| `StageAfterIntegratePositions` | int | 数据成员，供类型方法读取或更新。 |
| `StageAfterSolveUnbiased` | int | 数据成员，供类型方法读取或更新。 |
| `StageAfterRestitution` | int | 数据成员，供类型方法读取或更新。 |
| `StageBeforeScatter` | int | 数据成员，供类型方法读取或更新。 |
| `ReasonSimRotation` | int | 数据成员，供类型方法读取或更新。 |
| `ReasonDeltaRotation` | int | 数据成员，供类型方法读取或更新。 |
| `ReasonVelocity` | int | 数据成员，供类型方法读取或更新。 |
| `ReasonAngularVelocity` | int | 数据成员，供类型方法读取或更新。 |
| `ReasonDeltaPosition` | int | 数据成员，供类型方法读取或更新。 |

### 方法参数总览

| 方法 | 参数 | 类型 | 注解 |
|---|---|---|---|
| [RecordIfSuspicious](#recordifsuspicious) | `diagnostics` | [BodyStateDiagnosticBuffer](BodyStateDiagnosticBuffer.md)* | 调用方传入的业务参数。 |
| [RecordIfSuspicious](#recordifsuspicious) | `stage` | int | 调用方传入的业务参数。 |
| [RecordIfSuspicious](#recordifsuspicious) | `subStep` | int | 调用方传入的业务参数。 |
| [RecordIfSuspicious](#recordifsuspicious) | `islandIndex` | int | 句柄或标识，用于定位存储记录。 |
| [RecordIfSuspicious](#recordifsuspicious) | `localIndex` | int | 句柄或标识，用于定位存储记录。 |
| [RecordIfSuspicious](#recordifsuspicious) | `entityIndex` | int | ECS 实体或实体索引，用于定位组件数据。 |
| [RecordIfSuspicious](#recordifsuspicious) | `simIndex` | int | 句柄或标识，用于定位存储记录。 |
| [RecordIfSuspicious](#recordifsuspicious) | `states` | [BodyStateSoA](BodyStateSoA.md) | 调用方传入的业务参数。 |
| [RecordIfSuspicious](#recordifsuspicious) | `sims` | [BodySimSoA](BodySimSoA.md) | 调用方传入的业务参数。 |
| [RecordIfSuspicious](#recordifsuspicious) | `maxVelocityAbsRaw` | long | 数量、容量或边界参数。 |
| [RecordIfSuspicious](#recordifsuspicious) | `maxAngularVelocityAbsRaw` | long | 数量、容量或边界参数。 |
| [RecordIfSuspicious](#recordifsuspicious) | `maxDeltaPositionAbsRaw` | long | 数量、容量或边界参数。 |
| [IsRotationSuspicious](#isrotationsuspicious) | `cRaw` | long | 调用方传入的业务参数。 |
| [IsRotationSuspicious](#isrotationsuspicious) | `sRaw` | long | 调用方传入的业务参数。 |
| [IsRotationSuspicious](#isrotationsuspicious) | `lenSqRaw` | long | `out` 参数，方法会在返回前写入结果。 |
| [AbsRaw](#absraw) | `value` | long | 调用方传入的业务参数。 |

### 内部引用

[BodySimSoA](BodySimSoA.md), [BodyStateDiagnosticBuffer](BodyStateDiagnosticBuffer.md), [BodyStateSoA](BodyStateSoA.md)

## RecordIfSuspicious

- 签名:

```csharp
public static void RecordIfSuspicious( BodyStateDiagnosticBuffer* diagnostics, int stage, int subStep, int islandIndex, int localIndex, int entityIndex, int simIndex, BodyStateSoA states, BodySimSoA sims, long maxVelocityAbsRaw, long maxAngularVelocityAbsRaw, long maxDeltaPositionAbsRaw)
```

- 源码位置: [Systems/PhysicsSystemGroup.cs:413](../Systems/PhysicsSystemGroup.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `diagnostics` | [BodyStateDiagnosticBuffer](BodyStateDiagnosticBuffer.md)* | 调用方传入的业务参数。 |
| `stage` | int | 调用方传入的业务参数。 |
| `subStep` | int | 调用方传入的业务参数。 |
| `islandIndex` | int | 句柄或标识，用于定位存储记录。 |
| `localIndex` | int | 句柄或标识，用于定位存储记录。 |
| `entityIndex` | int | ECS 实体或实体索引，用于定位组件数据。 |
| `simIndex` | int | 句柄或标识，用于定位存储记录。 |
| `states` | [BodyStateSoA](BodyStateSoA.md) | 调用方传入的业务参数。 |
| `sims` | [BodySimSoA](BodySimSoA.md) | 调用方传入的业务参数。 |
| `maxVelocityAbsRaw` | long | 数量、容量或边界参数。 |
| `maxAngularVelocityAbsRaw` | long | 数量、容量或边界参数。 |
| `maxDeltaPositionAbsRaw` | long | 数量、容量或边界参数。 |

### 伪代码

1. 如果满足 `diagnostics == null`，进入条件分支。
2. 返回 `void`.
3. 更新 `long simRotC`.
4. 更新 `long simRotS`.
5. 更新 `long deltaRotC`.
6. 更新 `long deltaRotS`.
7. 执行 `long simRotLenSq;`.
8. 执行 `long deltaRotLenSq;`.
9. 更新 `int reasonFlags`.
10. 如果满足 `IsRotationSuspicious(simRotC, simRotS, out simRotLenSq)`，进入条件分支。
11. 更新 `reasonFlags |`.
12. 如果满足 `IsRotationSuspicious(deltaRotC, deltaRotS, out deltaRotLenSq)`，进入条件分支。
13. 更新 `reasonFlags |`.
14. 更新 `long vx`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[BodySimSoA](BodySimSoA.md), [BodyStateDiagnosticBuffer](BodyStateDiagnosticBuffer.md), [BodyStateDiagnosticRecord](BodyStateDiagnosticRecord.md), [BodyStateSoA](BodyStateSoA.md)

## IsRotationSuspicious

- 签名:

```csharp
static bool IsRotationSuspicious(long cRaw, long sRaw, out long lenSqRaw)
```

- 源码位置: [Systems/PhysicsSystemGroup.cs:491](../Systems/PhysicsSystemGroup.cs)
- 返回值: `bool`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `cRaw` | long | 调用方传入的业务参数。 |
| `sRaw` | long | 调用方传入的业务参数。 |
| `lenSqRaw` | out long | `out` 参数，方法会在返回前写入结果。 |

### 伪代码

1. 更新 `FP c`.
2. 更新 `FP s`.
3. 更新 `FP lenSq`.
4. 更新 `lenSqRaw`.
5. 更新 `FP diff`.
6. 返回 `diff > FP.EN2`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[FP](FP.md)

## AbsRaw

- 签名:

```csharp
static long AbsRaw(long value)
```

- 源码位置: [Systems/PhysicsSystemGroup.cs:501](../Systems/PhysicsSystemGroup.cs)
- 返回值: `long`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `value` | long | 调用方传入的业务参数。 |

### 伪代码

1. 如果满足 `value == long.MinValue`，进入条件分支。
2. 返回 `long.MaxValue`.
3. 返回 `value < 0 ? -value : value`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。
