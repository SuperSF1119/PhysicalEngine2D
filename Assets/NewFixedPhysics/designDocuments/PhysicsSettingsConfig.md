# PhysicsSettingsConfig

## 开头综述

- 类型: `class`
- 命名空间: `CustomECS.Physics`
- 说明: 承载业务逻辑或工具方法的类型。
- 源码位置:
  - [Core/PhysicsSettingsConfig.cs:6](../Core/PhysicsSettingsConfig.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `DefaultResourcesPath` | string | 数据成员，供类型方法读取或更新。 |
| `dt` | float | 数据成员，供类型方法读取或更新。 |
| `subStepCount` | int | 数据成员，供类型方法读取或更新。 |
| `maxLinearVelocity` | float | 数据成员，供类型方法读取或更新。 |
| `maxAngularVelocity` | float | 数据成员，供类型方法读取或更新。 |
| `contactHertz` | float | 数据成员，供类型方法读取或更新。 |
| `contactDampingRatio` | float | 数据成员，供类型方法读取或更新。 |
| `jointHertz` | float | 数据成员，供类型方法读取或更新。 |
| `jointDampingRatio` | float | 数据成员，供类型方法读取或更新。 |
| `contactPushOutVelocity` | float | 数据成员，供类型方法读取或更新。 |
| `restitutionThreshold` | float | 数据成员，供类型方法读取或更新。 |
| `sleepLinearThreshold` | float | 数据成员，供类型方法读取或更新。 |
| `sleepAngularThreshold` | float | 数据成员，供类型方法读取或更新。 |
| `sleepTimeThreshold` | float | 数据成员，供类型方法读取或更新。 |
| `hitEventThreshold` | float | 数据成员，供类型方法读取或更新。 |
| `enableContinuous` | bool | 数据成员，供类型方法读取或更新。 |
| `enableSleep` | bool | 数据成员，供类型方法读取或更新。 |
| `enableWarmStarting` | bool | 数据成员，供类型方法读取或更新。 |
| `enableJobCompletionLogging` | bool | 数据成员，供类型方法读取或更新。 |
| `worldIndex` | int | 数据成员，供类型方法读取或更新。 |
| `useEstimatedGridFromRadius` | bool | 数据成员，供类型方法读取或更新。 |
| `gridCellSize` | float | 数据成员，供类型方法读取或更新。 |
| `gridW` | int | 数据成员，供类型方法读取或更新。 |
| `gridH` | int | 数据成员，供类型方法读取或更新。 |
| `estimatedWorldWidth` | float | 数据成员，供类型方法读取或更新。 |
| `estimatedWorldHeight` | float | 数据成员，供类型方法读取或更新。 |
| `estimatedMaxObjectRadius` | float | 数据成员，供类型方法读取或更新。 |
| `estimatedMinObjectRadius` | float | 数据成员，供类型方法读取或更新。 |
| `fatAABBMargin` | float | 数据成员，供类型方法读取或更新。 |
| `maxSplitsPerStep` | int | 数据成员，供类型方法读取或更新。 |
| `largeIslandBodyThreshold` | int | 数据成员，供类型方法读取或更新。 |
| `largeIslandBlockThreshold` | int | 数据成员，供类型方法读取或更新。 |
| `smallIslandBatchSize` | int | 数据成员，供类型方法读取或更新。 |
| `maxCCDSubSteps` | int | 数据成员，供类型方法读取或更新。 |

### 方法参数总览

| 方法 | 参数 | 类型 | 注解 |
|---|---|---|---|
| [Vector2](#vector2) | `0f` | (unknown) | 调用方传入的业务参数。 |
| [Vector2](#vector2) | `-10f` | (unknown) | 调用方传入的业务参数。 |
| [ToPhysicsSettings](#tophysicssettings) | 无 | 无 | 无 |
| [OnValidate](#onvalidate) | 无 | 无 | 无 |
| [ClampNonNegative](#clampnonnegative) | `value` | float | 调用方传入的业务参数。 |
| [ToQ16](#toq16) | `value` | float | 调用方传入的业务参数。 |

### 内部引用

[PhysicsSettings](PhysicsSettings.md)

## Vector2

- 签名:

```csharp
Vector2 gravity = new Vector2(0f, -10f);
```

- 源码位置: [Core/PhysicsSettingsConfig.cs:15](../Core/PhysicsSettingsConfig.cs)
- 返回值: `Vector2 gravity =`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `0f` | (unknown) | 调用方传入的业务参数。 |
| `-10f` | (unknown) | 调用方传入的业务参数。 |

### 伪代码

1. 声明式成员，具体实现由调用方、接口实现或外部系统提供。

### 代码注解

- 保持源码顺序执行，对上下文状态产生影响。

## ToPhysicsSettings

- 签名:

```csharp
public PhysicsSettings ToPhysicsSettings()
```

- 源码位置: [Core/PhysicsSettingsConfig.cs:90](../Core/PhysicsSettingsConfig.cs)
- 返回值: `[PhysicsSettings](PhysicsSettings.md)`

### 入参

无

### 伪代码

1. 更新 `PhysicsSettings settings`.
2. 更新 `settings.SubStepCount`.
3. 更新 `settings.Gravity`.
4. 更新 `settings.MaxLinearVelocity`.
5. 更新 `settings.MaxAngularVelocity`.
6. 更新 `settings.ContactHertz`.
7. 更新 `settings.ContactDampingRatio`.
8. 更新 `settings.JointHertz`.
9. 更新 `settings.JointDampingRatio`.
10. 更新 `settings.ContactPushOutVelocity`.
11. 更新 `settings.RestitutionThreshold`.
12. 更新 `settings.SleepLinearThreshold`.
13. 更新 `settings.SleepAngularThreshold`.
14. 更新 `settings.SleepTimeThreshold`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[FP](FP.md), [FVector2](FVector2.md), [PhysicsSettings](PhysicsSettings.md)

## OnValidate

- 签名:

```csharp
void OnValidate()
```

- 源码位置: [Core/PhysicsSettingsConfig.cs:140](../Core/PhysicsSettingsConfig.cs)
- 返回值: 无返回值

### 入参

无

### 伪代码

1. 更新 `dt`.
2. 更新 `subStepCount`.
3. 更新 `maxLinearVelocity`.
4. 更新 `maxAngularVelocity`.
5. 更新 `contactHertz`.
6. 更新 `contactDampingRatio`.
7. 更新 `jointHertz`.
8. 更新 `jointDampingRatio`.
9. 更新 `contactPushOutVelocity`.
10. 更新 `restitutionThreshold`.
11. 更新 `sleepLinearThreshold`.
12. 更新 `sleepAngularThreshold`.
13. 更新 `sleepTimeThreshold`.
14. 更新 `hitEventThreshold`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

## ClampNonNegative

- 签名:

```csharp
static float ClampNonNegative(float value)
```

- 源码位置: [Core/PhysicsSettingsConfig.cs:172](../Core/PhysicsSettingsConfig.cs)
- 返回值: `float`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `value` | float | 调用方传入的业务参数。 |

### 伪代码

1. 返回 `float.IsNaN(value) || value < 0f ? 0f : value`.

### 代码注解

- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

## ToQ16

- 签名:

```csharp
static int ToQ16(float value)
```

- 源码位置: [Core/PhysicsSettingsConfig.cs:177](../Core/PhysicsSettingsConfig.cs)
- 返回值: `int`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `value` | float | 调用方传入的业务参数。 |

### 伪代码

1. 如果满足 `value <= 0f`，进入条件分支。
2. 返回 `0`.
3. 更新 `double q16`.
4. 如果满足 `q16 >= int.MaxValue`，进入条件分支。
5. 返回 `int.MaxValue`.
6. 返回 `Mathf.RoundToInt((float)q16)`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。
