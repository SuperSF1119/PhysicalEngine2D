# FMath

## 开头综述

- 类型: `class`
- 命名空间: `CustomECS.Physics`
- 说明: 承载业务逻辑或工具方法的类型。
- 源码位置:
  - [FixedPointMath.cs:889](../FixedPointMath.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `Pi` | [FP](FP.md) | 静态缓存或全局共享数据。 |
| `PiOver2` | [FP](FP.md) | π 常量。Pi constant. |
| `Epsilon` | [FP](FP.md) | π/2 常量。Pi over 2. |
| `Deg2Rad` | [FP](FP.md) | 精度阈值。Epsilon for comparisons. |
| `Rad2Deg` | [FP](FP.md) | 度→弧度转换因子。Degrees to radians factor. |
| `Infinity` | [FP](FP.md) | 弧度→度转换因子。Radians to degrees factor. |

### 方法参数总览

| 方法 | 参数 | 类型 | 注解 |
|---|---|---|---|
| [Sqrt](#sqrt) | `n)` | [FP](FP.md) | 调用方传入的业务参数。 |
| [Max](#max) | `a` | [FP](FP.md) | 调用方传入的业务参数。 |
| [Max](#max) | `b)` | [FP](FP.md) | 调用方传入的业务参数。 |
| [Min](#min) | `a` | [FP](FP.md) | 调用方传入的业务参数。 |
| [Min](#min) | `b)` | [FP](FP.md) | 调用方传入的业务参数。 |
| [Abs](#abs) | `v)` | [FP](FP.md) | 调用方传入的业务参数。 |
| [Clamp](#clamp) | `value` | [FP](FP.md) | 调用方传入的业务参数。 |
| [Clamp](#clamp) | `min` | [FP](FP.md) | 数量、容量或边界参数。 |
| [Clamp](#clamp) | `max` | [FP](FP.md) | 数量、容量或边界参数。 |
| [Clamp01](#clamp01) | `value` | [FP](FP.md) | 调用方传入的业务参数。 |
| [Sin](#sin) | `v)` | [FP](FP.md) | 调用方传入的业务参数。 |
| [Cos](#cos) | `v)` | [FP](FP.md) | 调用方传入的业务参数。 |
| [Tan](#tan) | `v)` | [FP](FP.md) | 调用方传入的业务参数。 |
| [Atan2](#atan2) | `y` | [FP](FP.md) | 调用方传入的业务参数。 |
| [Atan2](#atan2) | `x)` | [FP](FP.md) | 调用方传入的业务参数。 |
| [Sign](#sign) | `v)` | [FP](FP.md) | 调用方传入的业务参数。 |
| [Floor](#floor) | `v)` | [FP](FP.md) | 调用方传入的业务参数。 |
| [Round](#round) | `v)` | [FP](FP.md) | 调用方传入的业务参数。 |
| [Lerp](#lerp) | `a` | [FP](FP.md) | 调用方传入的业务参数。 |
| [Lerp](#lerp) | `b` | [FP](FP.md) | 调用方传入的业务参数。 |
| [Lerp](#lerp) | `t)` | [FP](FP.md) | 调用方传入的业务参数。 |
| [Max](#max) | `a` | [FP](FP.md) | 调用方传入的业务参数。 |
| [Max](#max) | `b` | [FP](FP.md) | 调用方传入的业务参数。 |
| [Max](#max) | `c` | [FP](FP.md) | 调用方传入的业务参数。 |
| [Dot](#dot) | `a` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |
| [Dot](#dot) | `b)` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |
| [Cross](#cross) | `a` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |
| [Cross](#cross) | `b)` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |
| [Cross](#cross) | `v` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |
| [Cross](#cross) | `s)` | [FP](FP.md) | 调用方传入的业务参数。 |
| [Cross](#cross) | `s` | [FP](FP.md) | 调用方传入的业务参数。 |
| [Cross](#cross) | `v)` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |
| [Add](#add) | `a` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |
| [Add](#add) | `b)` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |
| [Sub](#sub) | `a` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |
| [Sub](#sub) | `b)` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |
| [Neg](#neg) | `a)` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |
| [Lerp](#lerp) | `a` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |
| [Lerp](#lerp) | `b` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |
| [Lerp](#lerp) | `t)` | [FP](FP.md) | 调用方传入的业务参数。 |
| [Mul](#mul) | `a` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |
| [Mul](#mul) | `b)` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |
| [MulSV](#mulsv) | `s` | [FP](FP.md) | 调用方传入的业务参数。 |
| [MulSV](#mulsv) | `v)` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |
| [MulAdd](#muladd) | `a` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |
| [MulAdd](#muladd) | `s` | [FP](FP.md) | 调用方传入的业务参数。 |
| [MulAdd](#muladd) | `b)` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |
| [MulSub](#mulsub) | `a` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |
| [MulSub](#mulsub) | `s` | [FP](FP.md) | 调用方传入的业务参数。 |
| [MulSub](#mulsub) | `b)` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |
| [Abs](#abs) | `a)` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |
| [Min](#min) | `a` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |
| [Min](#min) | `b)` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |
| [Max](#max) | `a` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |
| [Max](#max) | `b)` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |
| [Clamp](#clamp) | `v` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |
| [Clamp](#clamp) | `a` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |
| [Clamp](#clamp) | `b)` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |
| [Distance](#distance) | `a` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |
| [Distance](#distance) | `b)` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |
| [LengthSquared](#lengthsquared) | `v)` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |
| [DistanceSquared](#distancesquared) | `a` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |
| [DistanceSquared](#distancesquared) | `b)` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |
| [static](#static) | `Normal` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |
| [static](#static) | `v)` | [FP](FP.md) Length) GetLengthAndNormalize([FVector2](FVector2.md) | 调用方传入的业务参数。 |
| [Normalize](#normalize) | `v)` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |
| [MakeRot](#makerot) | `angle)` | [FP](FP.md) | 调用方传入的业务参数。 |
| [NormalizeRot](#normalizerot) | `q)` | [Rot](Rot.md) | 调用方传入的业务参数。 |
| [IntegrateRotation](#integraterotation) | `q1` | [Rot](Rot.md) | 调用方传入的业务参数。 |
| [IntegrateRotation](#integraterotation) | `deltaAngle)` | [FP](FP.md) | 调用方传入的业务参数。 |
| [NLerp](#nlerp) | `q1` | [Rot](Rot.md) | 调用方传入的业务参数。 |
| [NLerp](#nlerp) | `q2` | [Rot](Rot.md) | 调用方传入的业务参数。 |
| [NLerp](#nlerp) | `t)` | [FP](FP.md) | 调用方传入的业务参数。 |
| [ComputeAngularVelocity](#computeangularvelocity) | `q1` | [Rot](Rot.md) | 调用方传入的业务参数。 |
| [ComputeAngularVelocity](#computeangularvelocity) | `q2` | [Rot](Rot.md) | 调用方传入的业务参数。 |
| [ComputeAngularVelocity](#computeangularvelocity) | `invH)` | [FP](FP.md) | 调用方传入的业务参数。 |
| [MulRot](#mulrot) | `q` | [Rot](Rot.md) | 调用方传入的业务参数。 |
| [MulRot](#mulrot) | `r)` | [Rot](Rot.md) | 调用方传入的业务参数。 |
| [InvMulRot](#invmulrot) | `q` | [Rot](Rot.md) | 调用方传入的业务参数。 |
| [InvMulRot](#invmulrot) | `r)` | [Rot](Rot.md) | 调用方传入的业务参数。 |
| [RelativeAngle](#relativeangle) | `b` | [Rot](Rot.md) | 调用方传入的业务参数。 |
| [RelativeAngle](#relativeangle) | `a)` | [Rot](Rot.md) | 调用方传入的业务参数。 |
| [UnwindAngle](#unwindangle) | `angle)` | [FP](FP.md) | 调用方传入的业务参数。 |
| [RotateVector](#rotatevector) | `q` | [Rot](Rot.md) | 调用方传入的业务参数。 |
| [RotateVector](#rotatevector) | `v)` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |
| [InvRotateVector](#invrotatevector) | `q` | [Rot](Rot.md) | 调用方传入的业务参数。 |
| [InvRotateVector](#invrotatevector) | `v)` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |
| [TransformPoint](#transformpoint) | `xf` | [Transform](Transform.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [TransformPoint](#transformpoint) | `p)` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |
| [InvTransformPoint](#invtransformpoint) | `xf` | [Transform](Transform.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [InvTransformPoint](#invtransformpoint) | `p)` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |
| [MulTransforms](#multransforms) | `a` | [Transform](Transform.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [MulTransforms](#multransforms) | `b)` | [Transform](Transform.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [InvMulTransforms](#invmultransforms) | `a` | [Transform](Transform.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [InvMulTransforms](#invmultransforms) | `b)` | [Transform](Transform.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |

### 内部引用

[B2Math](B2Math.md), [FP](FP.md), [FVector2](FVector2.md), [Rot](Rot.md), [Transform](Transform.md)

## Sqrt

正无穷 (以 MaxValue 表示)。Infinity (represented by MaxValue).

- 签名:

```csharp
public static FP Sqrt(FP n) => FP.Sqrt(n);
```

- 源码位置: [FixedPointMath.cs:902](../FixedPointMath.cs)
- 返回值: `[FP](FP.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `n)` | [FP](FP.md) | 调用方传入的业务参数。 |

### 伪代码

1. 声明式成员，具体实现由调用方、接口实现或外部系统提供。

### 代码注解

- 保持源码顺序执行，对上下文状态产生影响。

### 关联类型

[FP](FP.md)

## Max

平方根。Square root.

- 签名:

```csharp
public static FP Max(FP a, FP b) => FP.Max(a, b);
```

- 源码位置: [FixedPointMath.cs:906](../FixedPointMath.cs)
- 返回值: `[FP](FP.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `a` | [FP](FP.md) | 调用方传入的业务参数。 |
| `b)` | [FP](FP.md) | 调用方传入的业务参数。 |

### 伪代码

1. 声明式成员，具体实现由调用方、接口实现或外部系统提供。

### 代码注解

- 保持源码顺序执行，对上下文状态产生影响。

### 关联类型

[FP](FP.md)

## Min

取较大值。Maximum of two values.

- 签名:

```csharp
public static FP Min(FP a, FP b) => FP.Min(a, b);
```

- 源码位置: [FixedPointMath.cs:910](../FixedPointMath.cs)
- 返回值: `[FP](FP.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `a` | [FP](FP.md) | 调用方传入的业务参数。 |
| `b)` | [FP](FP.md) | 调用方传入的业务参数。 |

### 伪代码

1. 声明式成员，具体实现由调用方、接口实现或外部系统提供。

### 代码注解

- 保持源码顺序执行，对上下文状态产生影响。

### 关联类型

[FP](FP.md)

## Abs

取较小值。Minimum of two values.

- 签名:

```csharp
public static FP Abs(FP v) => FP.Abs(v);
```

- 源码位置: [FixedPointMath.cs:914](../FixedPointMath.cs)
- 返回值: `[FP](FP.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `v)` | [FP](FP.md) | 调用方传入的业务参数。 |

### 伪代码

1. 声明式成员，具体实现由调用方、接口实现或外部系统提供。

### 代码注解

- 保持源码顺序执行，对上下文状态产生影响。

### 关联类型

[FP](FP.md)

## Clamp

绝对值。Absolute value.

- 签名:

```csharp
public static FP Clamp(FP value, FP min, FP max) => value < min ? min : value > max ? max : value;
```

- 源码位置: [FixedPointMath.cs:918](../FixedPointMath.cs)
- 返回值: `[FP](FP.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `value` | [FP](FP.md) | 调用方传入的业务参数。 |
| `min` | [FP](FP.md) | 数量、容量或边界参数。 |
| `max` | [FP](FP.md) | 数量、容量或边界参数。 |

### 伪代码

1. 声明式成员，具体实现由调用方、接口实现或外部系统提供。

### 代码注解

- 保持源码顺序执行，对上下文状态产生影响。

### 关联类型

[FP](FP.md)

## Clamp01

- 签名:

```csharp
public static FP Clamp01(FP value)
```

- 源码位置: [FixedPointMath.cs:925](../FixedPointMath.cs)
- 返回值: `[FP](FP.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `value` | [FP](FP.md) | 调用方传入的业务参数。 |

### 伪代码

1. 如果满足 `value < FP.Zero`，进入条件分支。
2. 如果满足 `value > FP.One`，进入条件分支。
3. 返回 `value`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[FP](FP.md)

## Sin

- 签名:

```csharp
public static FP Sin(FP v) => FP.Sin(v);
```

- 源码位置: [FixedPointMath.cs:936](../FixedPointMath.cs)
- 返回值: `[FP](FP.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `v)` | [FP](FP.md) | 调用方传入的业务参数。 |

### 伪代码

1. 声明式成员，具体实现由调用方、接口实现或外部系统提供。

### 代码注解

- 保持源码顺序执行，对上下文状态产生影响。

### 关联类型

[FP](FP.md)

## Cos

正弦。Sine.

- 签名:

```csharp
public static FP Cos(FP v) => FP.Cos(v);
```

- 源码位置: [FixedPointMath.cs:940](../FixedPointMath.cs)
- 返回值: `[FP](FP.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `v)` | [FP](FP.md) | 调用方传入的业务参数。 |

### 伪代码

1. 声明式成员，具体实现由调用方、接口实现或外部系统提供。

### 代码注解

- 保持源码顺序执行，对上下文状态产生影响。

### 关联类型

[FP](FP.md)

## Tan

余弦。Cosine.

- 签名:

```csharp
public static FP Tan(FP v) => FP.Sin(v) / FP.Cos(v);
```

- 源码位置: [FixedPointMath.cs:944](../FixedPointMath.cs)
- 返回值: `[FP](FP.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `v)` | [FP](FP.md) | 调用方传入的业务参数。 |

### 伪代码

1. 声明式成员，具体实现由调用方、接口实现或外部系统提供。

### 代码注解

- 保持源码顺序执行，对上下文状态产生影响。

### 关联类型

[FP](FP.md)

## Atan2

正切。Tangent.

- 签名:

```csharp
public static FP Atan2(FP y, FP x) => FP.Atan2(y, x);
```

- 源码位置: [FixedPointMath.cs:948](../FixedPointMath.cs)
- 返回值: `[FP](FP.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `y` | [FP](FP.md) | 调用方传入的业务参数。 |
| `x)` | [FP](FP.md) | 调用方传入的业务参数。 |

### 伪代码

1. 声明式成员，具体实现由调用方、接口实现或外部系统提供。

### 代码注解

- 保持源码顺序执行，对上下文状态产生影响。

### 关联类型

[FP](FP.md)

## Sign

双参数反正切。Two-argument arctangent.

- 签名:

```csharp
public static int Sign(FP v) => FP.Sign(v);
```

- 源码位置: [FixedPointMath.cs:952](../FixedPointMath.cs)
- 返回值: `int`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `v)` | [FP](FP.md) | 调用方传入的业务参数。 |

### 伪代码

1. 声明式成员，具体实现由调用方、接口实现或外部系统提供。

### 代码注解

- 保持源码顺序执行，对上下文状态产生影响。

### 关联类型

[FP](FP.md)

## Floor

符号。Sign (+1/0/-1).

- 签名:

```csharp
public static FP Floor(FP v) => FP.Floor(v);
```

- 源码位置: [FixedPointMath.cs:956](../FixedPointMath.cs)
- 返回值: `[FP](FP.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `v)` | [FP](FP.md) | 调用方传入的业务参数。 |

### 伪代码

1. 声明式成员，具体实现由调用方、接口实现或外部系统提供。

### 代码注解

- 保持源码顺序执行，对上下文状态产生影响。

### 关联类型

[FP](FP.md)

## Round

向下取整。Floor.

- 签名:

```csharp
public static FP Round(FP v) => FP.Round(v);
```

- 源码位置: [FixedPointMath.cs:960](../FixedPointMath.cs)
- 返回值: `[FP](FP.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `v)` | [FP](FP.md) | 调用方传入的业务参数。 |

### 伪代码

1. 声明式成员，具体实现由调用方、接口实现或外部系统提供。

### 代码注解

- 保持源码顺序执行，对上下文状态产生影响。

### 关联类型

[FP](FP.md)

## Lerp

四舍五入。Round.

- 签名:

```csharp
public static FP Lerp(FP a, FP b, FP t) => a + (b - a) * Clamp01(t);
```

- 源码位置: [FixedPointMath.cs:964](../FixedPointMath.cs)
- 返回值: `[FP](FP.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `a` | [FP](FP.md) | 调用方传入的业务参数。 |
| `b` | [FP](FP.md) | 调用方传入的业务参数。 |
| `t)` | [FP](FP.md) | 调用方传入的业务参数。 |

### 伪代码

1. 声明式成员，具体实现由调用方、接口实现或外部系统提供。

### 代码注解

- 保持源码顺序执行，对上下文状态产生影响。

### 关联类型

[FP](FP.md)

## Max

线性插值。Linear interpolation, amount clamped to [0, 1].

- 签名:

```csharp
public static FP Max(FP a, FP b, FP c)
```

- 源码位置: [FixedPointMath.cs:970](../FixedPointMath.cs)
- 返回值: `[FP](FP.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `a` | [FP](FP.md) | 调用方传入的业务参数。 |
| `b` | [FP](FP.md) | 调用方传入的业务参数。 |
| `c` | [FP](FP.md) | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `var m`.
2. 返回 `m > c ? m : c`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[FP](FP.md)

## Dot

- 签名:

```csharp
public static FP Dot(FVector2 a, FVector2 b) => B2Math.Dot(a, b);
```

- 源码位置: [FixedPointMath.cs:978](../FixedPointMath.cs)
- 返回值: `[FP](FP.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `a` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |
| `b)` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |

### 伪代码

1. 声明式成员，具体实现由调用方、接口实现或外部系统提供。

### 代码注解

- 保持源码顺序执行，对上下文状态产生影响。

### 关联类型

[B2Math](B2Math.md), [FP](FP.md), [FVector2](FVector2.md)

## Cross

- 签名:

```csharp
public static FP Cross(FVector2 a, FVector2 b) => B2Math.Cross(a, b);
```

- 源码位置: [FixedPointMath.cs:981](../FixedPointMath.cs)
- 返回值: `[FP](FP.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `a` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |
| `b)` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |

### 伪代码

1. 声明式成员，具体实现由调用方、接口实现或外部系统提供。

### 代码注解

- 保持源码顺序执行，对上下文状态产生影响。

### 关联类型

[B2Math](B2Math.md), [FP](FP.md), [FVector2](FVector2.md)

## Cross

- 签名:

```csharp
public static FVector2 Cross(FVector2 v, FP s) => B2Math.CrossVS(v, s);
```

- 源码位置: [FixedPointMath.cs:984](../FixedPointMath.cs)
- 返回值: `[FVector2](FVector2.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `v` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |
| `s)` | [FP](FP.md) | 调用方传入的业务参数。 |

### 伪代码

1. 声明式成员，具体实现由调用方、接口实现或外部系统提供。

### 代码注解

- 保持源码顺序执行，对上下文状态产生影响。

### 关联类型

[B2Math](B2Math.md), [FP](FP.md), [FVector2](FVector2.md)

## Cross

- 签名:

```csharp
public static FVector2 Cross(FP s, FVector2 v) => B2Math.CrossSV(s, v);
```

- 源码位置: [FixedPointMath.cs:987](../FixedPointMath.cs)
- 返回值: `[FVector2](FVector2.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `s` | [FP](FP.md) | 调用方传入的业务参数。 |
| `v)` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |

### 伪代码

1. 声明式成员，具体实现由调用方、接口实现或外部系统提供。

### 代码注解

- 保持源码顺序执行，对上下文状态产生影响。

### 关联类型

[B2Math](B2Math.md), [FP](FP.md), [FVector2](FVector2.md)

## Add

- 签名:

```csharp
public static FVector2 Add(FVector2 a, FVector2 b) => B2Math.Add(a, b);
```

- 源码位置: [FixedPointMath.cs:990](../FixedPointMath.cs)
- 返回值: `[FVector2](FVector2.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `a` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |
| `b)` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |

### 伪代码

1. 声明式成员，具体实现由调用方、接口实现或外部系统提供。

### 代码注解

- 保持源码顺序执行，对上下文状态产生影响。

### 关联类型

[B2Math](B2Math.md), [FVector2](FVector2.md)

## Sub

- 签名:

```csharp
public static FVector2 Sub(FVector2 a, FVector2 b) => B2Math.Sub(a, b);
```

- 源码位置: [FixedPointMath.cs:993](../FixedPointMath.cs)
- 返回值: `[FVector2](FVector2.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `a` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |
| `b)` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |

### 伪代码

1. 声明式成员，具体实现由调用方、接口实现或外部系统提供。

### 代码注解

- 保持源码顺序执行，对上下文状态产生影响。

### 关联类型

[B2Math](B2Math.md), [FVector2](FVector2.md)

## Neg

- 签名:

```csharp
public static FVector2 Neg(FVector2 a) => B2Math.Neg(a);
```

- 源码位置: [FixedPointMath.cs:996](../FixedPointMath.cs)
- 返回值: `[FVector2](FVector2.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `a)` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |

### 伪代码

1. 声明式成员，具体实现由调用方、接口实现或外部系统提供。

### 代码注解

- 保持源码顺序执行，对上下文状态产生影响。

### 关联类型

[B2Math](B2Math.md), [FVector2](FVector2.md)

## Lerp

- 签名:

```csharp
public static FVector2 Lerp(FVector2 a, FVector2 b, FP t) => B2Math.Lerp(a, b, t);
```

- 源码位置: [FixedPointMath.cs:999](../FixedPointMath.cs)
- 返回值: `[FVector2](FVector2.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `a` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |
| `b` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |
| `t)` | [FP](FP.md) | 调用方传入的业务参数。 |

### 伪代码

1. 声明式成员，具体实现由调用方、接口实现或外部系统提供。

### 代码注解

- 保持源码顺序执行，对上下文状态产生影响。

### 关联类型

[B2Math](B2Math.md), [FP](FP.md), [FVector2](FVector2.md)

## Mul

- 签名:

```csharp
public static FVector2 Mul(FVector2 a, FVector2 b) => B2Math.Mul(a, b);
```

- 源码位置: [FixedPointMath.cs:1002](../FixedPointMath.cs)
- 返回值: `[FVector2](FVector2.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `a` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |
| `b)` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |

### 伪代码

1. 声明式成员，具体实现由调用方、接口实现或外部系统提供。

### 代码注解

- 保持源码顺序执行，对上下文状态产生影响。

### 关联类型

[B2Math](B2Math.md), [FVector2](FVector2.md)

## MulSV

- 签名:

```csharp
public static FVector2 MulSV(FP s, FVector2 v) => B2Math.MulSV(s, v);
```

- 源码位置: [FixedPointMath.cs:1005](../FixedPointMath.cs)
- 返回值: `[FVector2](FVector2.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `s` | [FP](FP.md) | 调用方传入的业务参数。 |
| `v)` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |

### 伪代码

1. 声明式成员，具体实现由调用方、接口实现或外部系统提供。

### 代码注解

- 保持源码顺序执行，对上下文状态产生影响。

### 关联类型

[B2Math](B2Math.md), [FP](FP.md), [FVector2](FVector2.md)

## MulAdd

- 签名:

```csharp
public static FVector2 MulAdd(FVector2 a, FP s, FVector2 b) => B2Math.MulAdd(a, s, b);
```

- 源码位置: [FixedPointMath.cs:1008](../FixedPointMath.cs)
- 返回值: `[FVector2](FVector2.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `a` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |
| `s` | [FP](FP.md) | 调用方传入的业务参数。 |
| `b)` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |

### 伪代码

1. 声明式成员，具体实现由调用方、接口实现或外部系统提供。

### 代码注解

- 保持源码顺序执行，对上下文状态产生影响。

### 关联类型

[B2Math](B2Math.md), [FP](FP.md), [FVector2](FVector2.md)

## MulSub

- 签名:

```csharp
public static FVector2 MulSub(FVector2 a, FP s, FVector2 b) => B2Math.MulSub(a, s, b);
```

- 源码位置: [FixedPointMath.cs:1011](../FixedPointMath.cs)
- 返回值: `[FVector2](FVector2.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `a` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |
| `s` | [FP](FP.md) | 调用方传入的业务参数。 |
| `b)` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |

### 伪代码

1. 声明式成员，具体实现由调用方、接口实现或外部系统提供。

### 代码注解

- 保持源码顺序执行，对上下文状态产生影响。

### 关联类型

[B2Math](B2Math.md), [FP](FP.md), [FVector2](FVector2.md)

## Abs

- 签名:

```csharp
public static FVector2 Abs(FVector2 a) => B2Math.Abs(a);
```

- 源码位置: [FixedPointMath.cs:1014](../FixedPointMath.cs)
- 返回值: `[FVector2](FVector2.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `a)` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |

### 伪代码

1. 声明式成员，具体实现由调用方、接口实现或外部系统提供。

### 代码注解

- 保持源码顺序执行，对上下文状态产生影响。

### 关联类型

[B2Math](B2Math.md), [FVector2](FVector2.md)

## Min

- 签名:

```csharp
public static FVector2 Min(FVector2 a, FVector2 b) => B2Math.Min(a, b);
```

- 源码位置: [FixedPointMath.cs:1017](../FixedPointMath.cs)
- 返回值: `[FVector2](FVector2.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `a` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |
| `b)` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |

### 伪代码

1. 声明式成员，具体实现由调用方、接口实现或外部系统提供。

### 代码注解

- 保持源码顺序执行，对上下文状态产生影响。

### 关联类型

[B2Math](B2Math.md), [FVector2](FVector2.md)

## Max

- 签名:

```csharp
public static FVector2 Max(FVector2 a, FVector2 b) => B2Math.Max(a, b);
```

- 源码位置: [FixedPointMath.cs:1020](../FixedPointMath.cs)
- 返回值: `[FVector2](FVector2.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `a` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |
| `b)` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |

### 伪代码

1. 声明式成员，具体实现由调用方、接口实现或外部系统提供。

### 代码注解

- 保持源码顺序执行，对上下文状态产生影响。

### 关联类型

[B2Math](B2Math.md), [FVector2](FVector2.md)

## Clamp

- 签名:

```csharp
public static FVector2 Clamp(FVector2 v, FVector2 a, FVector2 b) => B2Math.Clamp(v, a, b);
```

- 源码位置: [FixedPointMath.cs:1023](../FixedPointMath.cs)
- 返回值: `[FVector2](FVector2.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `v` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |
| `a` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |
| `b)` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |

### 伪代码

1. 声明式成员，具体实现由调用方、接口实现或外部系统提供。

### 代码注解

- 保持源码顺序执行，对上下文状态产生影响。

### 关联类型

[B2Math](B2Math.md), [FVector2](FVector2.md)

## Distance

- 签名:

```csharp
public static FP Distance(FVector2 a, FVector2 b) => B2Math.Distance(a, b);
```

- 源码位置: [FixedPointMath.cs:1026](../FixedPointMath.cs)
- 返回值: `[FP](FP.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `a` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |
| `b)` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |

### 伪代码

1. 声明式成员，具体实现由调用方、接口实现或外部系统提供。

### 代码注解

- 保持源码顺序执行，对上下文状态产生影响。

### 关联类型

[B2Math](B2Math.md), [FP](FP.md), [FVector2](FVector2.md)

## LengthSquared

- 签名:

```csharp
public static FP LengthSquared(FVector2 v) => B2Math.LengthSquared(v);
```

- 源码位置: [FixedPointMath.cs:1029](../FixedPointMath.cs)
- 返回值: `[FP](FP.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `v)` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |

### 伪代码

1. 声明式成员，具体实现由调用方、接口实现或外部系统提供。

### 代码注解

- 保持源码顺序执行，对上下文状态产生影响。

### 关联类型

[B2Math](B2Math.md), [FP](FP.md), [FVector2](FVector2.md)

## DistanceSquared

- 签名:

```csharp
public static FP DistanceSquared(FVector2 a, FVector2 b) => B2Math.DistanceSquared(a, b);
```

- 源码位置: [FixedPointMath.cs:1032](../FixedPointMath.cs)
- 返回值: `[FP](FP.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `a` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |
| `b)` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |

### 伪代码

1. 声明式成员，具体实现由调用方、接口实现或外部系统提供。

### 代码注解

- 保持源码顺序执行，对上下文状态产生影响。

### 关联类型

[B2Math](B2Math.md), [FP](FP.md), [FVector2](FVector2.md)

## static

- 签名:

```csharp
public static (FVector2 Normal, FP Length) GetLengthAndNormalize(FVector2 v) => B2Math.GetLengthAndNormalize(v);
```

- 源码位置: [FixedPointMath.cs:1035](../FixedPointMath.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `Normal` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |
| `v)` | [FP](FP.md) Length) GetLengthAndNormalize([FVector2](FVector2.md) | 调用方传入的业务参数。 |

### 伪代码

1. 声明式成员，具体实现由调用方、接口实现或外部系统提供。

### 代码注解

- 保持源码顺序执行，对上下文状态产生影响。

### 关联类型

[B2Math](B2Math.md), [FP](FP.md), [FVector2](FVector2.md)

## Normalize

- 签名:

```csharp
public static FVector2 Normalize(FVector2 v) => B2Math.Normalize(v);
```

- 源码位置: [FixedPointMath.cs:1038](../FixedPointMath.cs)
- 返回值: `[FVector2](FVector2.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `v)` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |

### 伪代码

1. 声明式成员，具体实现由调用方、接口实现或外部系统提供。

### 代码注解

- 保持源码顺序执行，对上下文状态产生影响。

### 关联类型

[B2Math](B2Math.md), [FVector2](FVector2.md)

## MakeRot

- 签名:

```csharp
public static Rot MakeRot(FP angle) => B2Math.MakeRot(angle);
```

- 源码位置: [FixedPointMath.cs:1041](../FixedPointMath.cs)
- 返回值: `[Rot](Rot.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `angle)` | [FP](FP.md) | 调用方传入的业务参数。 |

### 伪代码

1. 声明式成员，具体实现由调用方、接口实现或外部系统提供。

### 代码注解

- 保持源码顺序执行，对上下文状态产生影响。

### 关联类型

[B2Math](B2Math.md), [FP](FP.md), [Rot](Rot.md)

## NormalizeRot

- 签名:

```csharp
public static Rot NormalizeRot(Rot q) => B2Math.NormalizeRot(q);
```

- 源码位置: [FixedPointMath.cs:1044](../FixedPointMath.cs)
- 返回值: `[Rot](Rot.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `q)` | [Rot](Rot.md) | 调用方传入的业务参数。 |

### 伪代码

1. 声明式成员，具体实现由调用方、接口实现或外部系统提供。

### 代码注解

- 保持源码顺序执行，对上下文状态产生影响。

### 关联类型

[B2Math](B2Math.md), [Rot](Rot.md)

## IntegrateRotation

- 签名:

```csharp
public static Rot IntegrateRotation(Rot q1, FP deltaAngle) => B2Math.IntegrateRotation(q1, deltaAngle);
```

- 源码位置: [FixedPointMath.cs:1047](../FixedPointMath.cs)
- 返回值: `[Rot](Rot.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `q1` | [Rot](Rot.md) | 调用方传入的业务参数。 |
| `deltaAngle)` | [FP](FP.md) | 调用方传入的业务参数。 |

### 伪代码

1. 声明式成员，具体实现由调用方、接口实现或外部系统提供。

### 代码注解

- 保持源码顺序执行，对上下文状态产生影响。

### 关联类型

[B2Math](B2Math.md), [FP](FP.md), [Rot](Rot.md)

## NLerp

- 签名:

```csharp
public static Rot NLerp(Rot q1, Rot q2, FP t) => B2Math.NLerp(q1, q2, t);
```

- 源码位置: [FixedPointMath.cs:1050](../FixedPointMath.cs)
- 返回值: `[Rot](Rot.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `q1` | [Rot](Rot.md) | 调用方传入的业务参数。 |
| `q2` | [Rot](Rot.md) | 调用方传入的业务参数。 |
| `t)` | [FP](FP.md) | 调用方传入的业务参数。 |

### 伪代码

1. 声明式成员，具体实现由调用方、接口实现或外部系统提供。

### 代码注解

- 保持源码顺序执行，对上下文状态产生影响。

### 关联类型

[B2Math](B2Math.md), [FP](FP.md), [Rot](Rot.md)

## ComputeAngularVelocity

- 签名:

```csharp
public static FP ComputeAngularVelocity(Rot q1, Rot q2, FP invH) => B2Math.ComputeAngularVelocity(q1, q2, invH);
```

- 源码位置: [FixedPointMath.cs:1053](../FixedPointMath.cs)
- 返回值: `[FP](FP.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `q1` | [Rot](Rot.md) | 调用方传入的业务参数。 |
| `q2` | [Rot](Rot.md) | 调用方传入的业务参数。 |
| `invH)` | [FP](FP.md) | 调用方传入的业务参数。 |

### 伪代码

1. 声明式成员，具体实现由调用方、接口实现或外部系统提供。

### 代码注解

- 保持源码顺序执行，对上下文状态产生影响。

### 关联类型

[B2Math](B2Math.md), [FP](FP.md), [Rot](Rot.md)

## MulRot

- 签名:

```csharp
public static Rot MulRot(Rot q, Rot r) => B2Math.MulRot(q, r);
```

- 源码位置: [FixedPointMath.cs:1056](../FixedPointMath.cs)
- 返回值: `[Rot](Rot.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `q` | [Rot](Rot.md) | 调用方传入的业务参数。 |
| `r)` | [Rot](Rot.md) | 调用方传入的业务参数。 |

### 伪代码

1. 声明式成员，具体实现由调用方、接口实现或外部系统提供。

### 代码注解

- 保持源码顺序执行，对上下文状态产生影响。

### 关联类型

[B2Math](B2Math.md), [Rot](Rot.md)

## InvMulRot

- 签名:

```csharp
public static Rot InvMulRot(Rot q, Rot r) => B2Math.InvMulRot(q, r);
```

- 源码位置: [FixedPointMath.cs:1059](../FixedPointMath.cs)
- 返回值: `[Rot](Rot.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `q` | [Rot](Rot.md) | 调用方传入的业务参数。 |
| `r)` | [Rot](Rot.md) | 调用方传入的业务参数。 |

### 伪代码

1. 声明式成员，具体实现由调用方、接口实现或外部系统提供。

### 代码注解

- 保持源码顺序执行，对上下文状态产生影响。

### 关联类型

[B2Math](B2Math.md), [Rot](Rot.md)

## RelativeAngle

- 签名:

```csharp
public static FP RelativeAngle(Rot b, Rot a) => B2Math.RelativeAngle(b, a);
```

- 源码位置: [FixedPointMath.cs:1062](../FixedPointMath.cs)
- 返回值: `[FP](FP.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `b` | [Rot](Rot.md) | 调用方传入的业务参数。 |
| `a)` | [Rot](Rot.md) | 调用方传入的业务参数。 |

### 伪代码

1. 声明式成员，具体实现由调用方、接口实现或外部系统提供。

### 代码注解

- 保持源码顺序执行，对上下文状态产生影响。

### 关联类型

[B2Math](B2Math.md), [FP](FP.md), [Rot](Rot.md)

## UnwindAngle

- 签名:

```csharp
public static FP UnwindAngle(FP angle) => B2Math.UnwindAngle(angle);
```

- 源码位置: [FixedPointMath.cs:1065](../FixedPointMath.cs)
- 返回值: `[FP](FP.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `angle)` | [FP](FP.md) | 调用方传入的业务参数。 |

### 伪代码

1. 声明式成员，具体实现由调用方、接口实现或外部系统提供。

### 代码注解

- 保持源码顺序执行，对上下文状态产生影响。

### 关联类型

[B2Math](B2Math.md), [FP](FP.md)

## RotateVector

- 签名:

```csharp
public static FVector2 RotateVector(Rot q, FVector2 v) => B2Math.RotateVector(q, v);
```

- 源码位置: [FixedPointMath.cs:1068](../FixedPointMath.cs)
- 返回值: `[FVector2](FVector2.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `q` | [Rot](Rot.md) | 调用方传入的业务参数。 |
| `v)` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |

### 伪代码

1. 声明式成员，具体实现由调用方、接口实现或外部系统提供。

### 代码注解

- 保持源码顺序执行，对上下文状态产生影响。

### 关联类型

[B2Math](B2Math.md), [FVector2](FVector2.md), [Rot](Rot.md)

## InvRotateVector

- 签名:

```csharp
public static FVector2 InvRotateVector(Rot q, FVector2 v) => B2Math.InvRotateVector(q, v);
```

- 源码位置: [FixedPointMath.cs:1071](../FixedPointMath.cs)
- 返回值: `[FVector2](FVector2.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `q` | [Rot](Rot.md) | 调用方传入的业务参数。 |
| `v)` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |

### 伪代码

1. 声明式成员，具体实现由调用方、接口实现或外部系统提供。

### 代码注解

- 保持源码顺序执行，对上下文状态产生影响。

### 关联类型

[B2Math](B2Math.md), [FVector2](FVector2.md), [Rot](Rot.md)

## TransformPoint

- 签名:

```csharp
public static FVector2 TransformPoint(in Transform xf, FVector2 p) => B2Math.TransformPoint(xf, p);
```

- 源码位置: [FixedPointMath.cs:1074](../FixedPointMath.cs)
- 返回值: `[FVector2](FVector2.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `xf` | in [Transform](Transform.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `p)` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |

### 伪代码

1. 声明式成员，具体实现由调用方、接口实现或外部系统提供。

### 代码注解

- 保持源码顺序执行，对上下文状态产生影响。

### 关联类型

[B2Math](B2Math.md), [FVector2](FVector2.md), [Transform](Transform.md)

## InvTransformPoint

- 签名:

```csharp
public static FVector2 InvTransformPoint(in Transform xf, FVector2 p) => B2Math.InvTransformPoint(xf, p);
```

- 源码位置: [FixedPointMath.cs:1077](../FixedPointMath.cs)
- 返回值: `[FVector2](FVector2.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `xf` | in [Transform](Transform.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `p)` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |

### 伪代码

1. 声明式成员，具体实现由调用方、接口实现或外部系统提供。

### 代码注解

- 保持源码顺序执行，对上下文状态产生影响。

### 关联类型

[B2Math](B2Math.md), [FVector2](FVector2.md), [Transform](Transform.md)

## MulTransforms

- 签名:

```csharp
public static Transform MulTransforms(in Transform a, in Transform b) => B2Math.MulTransforms(a, b);
```

- 源码位置: [FixedPointMath.cs:1080](../FixedPointMath.cs)
- 返回值: `[Transform](Transform.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `a` | in [Transform](Transform.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `b)` | in [Transform](Transform.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |

### 伪代码

1. 声明式成员，具体实现由调用方、接口实现或外部系统提供。

### 代码注解

- 保持源码顺序执行，对上下文状态产生影响。

### 关联类型

[B2Math](B2Math.md), [Transform](Transform.md)

## InvMulTransforms

- 签名:

```csharp
public static Transform InvMulTransforms(in Transform a, in Transform b) => B2Math.InvMulTransforms(a, b);
```

- 源码位置: [FixedPointMath.cs:1083](../FixedPointMath.cs)
- 返回值: `[Transform](Transform.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `a` | in [Transform](Transform.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `b)` | in [Transform](Transform.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |

### 伪代码

1. 声明式成员，具体实现由调用方、接口实现或外部系统提供。

### 代码注解

- 保持源码顺序执行，对上下文状态产生影响。

### 关联类型

[B2Math](B2Math.md), [Transform](Transform.md)
