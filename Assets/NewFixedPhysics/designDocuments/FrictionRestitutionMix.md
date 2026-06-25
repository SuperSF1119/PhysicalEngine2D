# FrictionRestitutionMix

## 开头综述

- 类型: `class`
- 命名空间: `CustomECS.Physics`
- 说明: 碰撞材质混合函数集合。当 NarrowPhase 创建或更新 Contact 时, 将两个碰撞 Shape 的表面材质混合为 ContactSim 的实际碰撞参数。 默认混合函数为纯数学运算, Burst 内联。 可通过 [PhysicsWorld](PhysicsWorld.md) 上注册的 FunctionPointer 回调替代默认混合逻辑。 方法概览: - MixFriction: sqrt(a*b) 几何平均 (对标 Box2D v3) - MixRestitution: max(a,b) 取较大值 (对标 Box2D v3) - MixRollingResistance: sqrt(a*b) 几何平均 - MixTangentSpeed: a+b 传送带速度叠加
- 源码位置:
  - [Collision/CollisionFilter.cs:342](../Collision/CollisionFilter.cs)

### 字段与属性概览

未检测到显式字段或属性。

### 方法参数总览

| 方法 | 参数 | 类型 | 注解 |
|---|---|---|---|
| [MixFriction](#mixfriction) | `frictionA` | [FP](FP.md) | 调用方传入的业务参数。 |
| [MixFriction](#mixfriction) | `frictionB` | [FP](FP.md) | 调用方传入的业务参数。 |
| [MixRestitution](#mixrestitution) | `restitutionA` | [FP](FP.md) | 调用方传入的业务参数。 |
| [MixRestitution](#mixrestitution) | `restitutionB` | [FP](FP.md) | 调用方传入的业务参数。 |
| [MixRollingResistance](#mixrollingresistance) | `rollingA` | [FP](FP.md) | 调用方传入的业务参数。 |
| [MixRollingResistance](#mixrollingresistance) | `rollingB` | [FP](FP.md) | 调用方传入的业务参数。 |
| [MixTangentSpeed](#mixtangentspeed) | `speedA` | [FP](FP.md) | 调用方传入的业务参数。 |
| [MixTangentSpeed](#mixtangentspeed) | `speedB` | [FP](FP.md) | 调用方传入的业务参数。 |

### 内部引用

[FP](FP.md), [PhysicsWorld](PhysicsWorld.md)

## MixFriction

- 签名:

```csharp
public static FP MixFriction(FP frictionA, FP frictionB)
```

- 源码位置: [Collision/CollisionFilter.cs:344](../Collision/CollisionFilter.cs)
- 返回值: `[FP](FP.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `frictionA` | [FP](FP.md) | 调用方传入的业务参数。 |
| `frictionB` | [FP](FP.md) | 调用方传入的业务参数。 |

### 伪代码

1. 返回 `FMath.Sqrt(frictionA * frictionB)`.

### 代码注解

- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[FMath](FMath.md), [FP](FP.md)

## MixRestitution

- 签名:

```csharp
public static FP MixRestitution(FP restitutionA, FP restitutionB)
```

- 源码位置: [Collision/CollisionFilter.cs:359](../Collision/CollisionFilter.cs)
- 返回值: `[FP](FP.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `restitutionA` | [FP](FP.md) | 调用方传入的业务参数。 |
| `restitutionB` | [FP](FP.md) | 调用方传入的业务参数。 |

### 伪代码

1. 返回 `FMath.Max(restitutionA, restitutionB)`.

### 代码注解

- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[FMath](FMath.md), [FP](FP.md)

## MixRollingResistance

- 签名:

```csharp
public static FP MixRollingResistance(FP rollingA, FP rollingB)
```

- 源码位置: [Collision/CollisionFilter.cs:375](../Collision/CollisionFilter.cs)
- 返回值: `[FP](FP.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `rollingA` | [FP](FP.md) | 调用方传入的业务参数。 |
| `rollingB` | [FP](FP.md) | 调用方传入的业务参数。 |

### 伪代码

1. 返回 `FMath.Sqrt(rollingA * rollingB)`.

### 代码注解

- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[FMath](FMath.md), [FP](FP.md)

## MixTangentSpeed

- 签名:

```csharp
public static FP MixTangentSpeed(FP speedA, FP speedB)
```

- 源码位置: [Collision/CollisionFilter.cs:389](../Collision/CollisionFilter.cs)
- 返回值: `[FP](FP.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `speedA` | [FP](FP.md) | 调用方传入的业务参数。 |
| `speedB` | [FP](FP.md) | 调用方传入的业务参数。 |

### 伪代码

1. 返回 `speedA + speedB`.

### 代码注解

- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[FP](FP.md)
