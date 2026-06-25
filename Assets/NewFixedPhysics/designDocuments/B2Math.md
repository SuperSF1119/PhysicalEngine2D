# B2Math

## 开头综述

- 类型: `class`
- 命名空间: `CustomECS.Physics`
- 说明: Box2D v3 风格静态数学辅助函数。操作 [FP](FP.md) / [FVector2](FVector2.md) / [Rot](Rot.md) / [Transform](Transform.md)。 Box2D v3 style static math helpers operating on [FP](FP.md)/[FVector2](FVector2.md)/[Rot](Rot.md)/[Transform](Transform.md).
- 源码位置:
  - [FixedPointMath.cs:1212](../FixedPointMath.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `Pi` | [FP](FP.md) | 静态缓存或全局共享数据。 |
| `FPEpsilon` | [FP](FP.md) | π 常量。Pi constant. |
| `Mat22` | struct | 数据成员，供类型方法读取或更新。 |

### 方法参数总览

| 方法 | 参数 | 类型 | 注解 |
|---|---|---|---|
| [Dot](#dot) | `a` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |
| [Dot](#dot) | `b` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |
| [Cross](#cross) | `a` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |
| [Cross](#cross) | `b` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |
| [CrossVS](#crossvs) | `v` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |
| [CrossVS](#crossvs) | `s)` | [FP](FP.md) | 调用方传入的业务参数。 |
| [CrossSV](#crosssv) | `s` | [FP](FP.md) | 调用方传入的业务参数。 |
| [CrossSV](#crosssv) | `v)` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |
| [LeftPerp](#leftperp) | `v)` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |
| [RightPerp](#rightperp) | `v)` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |
| [Add](#add) | `a` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |
| [Add](#add) | `b)` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |
| [Sub](#sub) | `a` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |
| [Sub](#sub) | `b)` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |
| [Neg](#neg) | `a)` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |
| [Lerp](#lerp) | `a` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |
| [Lerp](#lerp) | `b` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |
| [Lerp](#lerp) | `t` | [FP](FP.md) | 调用方传入的业务参数。 |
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
| [Distance](#distance) | `b` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |
| [LengthSquared](#lengthsquared) | `v` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |
| [DistanceSquared](#distancesquared) | `a` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |
| [DistanceSquared](#distancesquared) | `b` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |
| [static](#static) | `Normal` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |
| [static](#static) | `v` | [FP](FP.md) Length) GetLengthAndNormalize([FVector2](FVector2.md) | 调用方传入的业务参数。 |
| [Normalize](#normalize) | `v` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |
| [MakeRot](#makerot) | `angle)` | [FP](FP.md) | 调用方传入的业务参数。 |
| [NormalizeRot](#normalizerot) | `q` | [Rot](Rot.md) | 调用方传入的业务参数。 |
| [IntegrateRotation](#integraterotation) | `q1` | [Rot](Rot.md) | 调用方传入的业务参数。 |
| [IntegrateRotation](#integraterotation) | `deltaAngle` | [FP](FP.md) | 调用方传入的业务参数。 |
| [NLerp](#nlerp) | `q1` | [Rot](Rot.md) | 调用方传入的业务参数。 |
| [NLerp](#nlerp) | `q2` | [Rot](Rot.md) | 调用方传入的业务参数。 |
| [NLerp](#nlerp) | `t` | [FP](FP.md) | 调用方传入的业务参数。 |
| [ComputeAngularVelocity](#computeangularvelocity) | `q1` | [Rot](Rot.md) | 调用方传入的业务参数。 |
| [ComputeAngularVelocity](#computeangularvelocity) | `q2` | [Rot](Rot.md) | 调用方传入的业务参数。 |
| [ComputeAngularVelocity](#computeangularvelocity) | `inv_h)` | [FP](FP.md) | 调用方传入的业务参数。 |
| [MulRot](#mulrot) | `q` | [Rot](Rot.md) | 调用方传入的业务参数。 |
| [MulRot](#mulrot) | `r)` | [Rot](Rot.md) | 调用方传入的业务参数。 |
| [InvMulRot](#invmulrot) | `q` | [Rot](Rot.md) | 调用方传入的业务参数。 |
| [InvMulRot](#invmulrot) | `r)` | [Rot](Rot.md) | 调用方传入的业务参数。 |
| [RelativeAngle](#relativeangle) | `b` | [Rot](Rot.md) | 调用方传入的业务参数。 |
| [RelativeAngle](#relativeangle) | `a)` | [Rot](Rot.md) | 调用方传入的业务参数。 |
| [UnwindAngle](#unwindangle) | `angle` | [FP](FP.md) | 调用方传入的业务参数。 |
| [RotateVector](#rotatevector) | `q` | [Rot](Rot.md) | 调用方传入的业务参数。 |
| [RotateVector](#rotatevector) | `v)` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |
| [InvRotateVector](#invrotatevector) | `q` | [Rot](Rot.md) | 调用方传入的业务参数。 |
| [InvRotateVector](#invrotatevector) | `v)` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |
| [TransformPoint](#transformpoint) | `xf` | [Transform](Transform.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [TransformPoint](#transformpoint) | `p)` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |
| [InvTransformPoint](#invtransformpoint) | `xf` | [Transform](Transform.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [InvTransformPoint](#invtransformpoint) | `p` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |
| [MulTransforms](#multransforms) | `A` | [Transform](Transform.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [MulTransforms](#multransforms) | `B` | [Transform](Transform.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [InvMulTransforms](#invmultransforms) | `A` | [Transform](Transform.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [InvMulTransforms](#invmultransforms) | `B` | [Transform](Transform.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [Atan2](#atan2) | `y` | [FP](FP.md) | 调用方传入的业务参数。 |
| [Atan2](#atan2) | `x)` | [FP](FP.md) | 调用方传入的业务参数。 |
| [Vec2_IsValid](#vec2-isvalid) | `v` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |
| [IsValid](#isvalid) | `value` | [FP](FP.md) | 调用方传入的业务参数。 |
| [MulMV](#mulmv) | `A` | [Mat22](Mat22.md) | 调用方传入的业务参数。 |
| [MulMV](#mulmv) | `v)` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |
| [GetInverse22](#getinverse22) | `A` | [Mat22](Mat22.md) | 调用方传入的业务参数。 |
| [Solve22](#solve22) | `A` | [Mat22](Mat22.md) | 调用方传入的业务参数。 |
| [Solve22](#solve22) | `b` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |

### 内部引用

[FP](FP.md), [FVector2](FVector2.md), [Mat22](Mat22.md), [Rot](Rot.md), [Transform](Transform.md)

## Dot

精度阈值。Fixed-point epsilon.

- 签名:

```csharp
public static FP Dot(FVector2 a, FVector2 b) => a.X * b.X + a.Y * b.Y;
```

- 源码位置: [FixedPointMath.cs:1217](../FixedPointMath.cs)
- 返回值: `[FP](FP.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `a` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |
| `b` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |

### 伪代码

1. 声明式成员，具体实现由调用方、接口实现或外部系统提供。

### 代码注解

- 保持源码顺序执行，对上下文状态产生影响。

### 关联类型

[FP](FP.md), [FVector2](FVector2.md)

## Cross

二维点积。2D dot product.

- 签名:

```csharp
public static FP Cross(FVector2 a, FVector2 b) => a.X * b.Y - a.Y * b.X;
```

- 源码位置: [FixedPointMath.cs:1225](../FixedPointMath.cs)
- 返回值: `[FP](FP.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `a` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |
| `b` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |

### 伪代码

1. 声明式成员，具体实现由调用方、接口实现或外部系统提供。

### 代码注解

- 保持源码顺序执行，对上下文状态产生影响。

### 关联类型

[FP](FP.md), [FVector2](FVector2.md)

## CrossVS

二维叉积 (标量, 返回 z 分量)。2D cross product (returns scalar z-component).

- 签名:

```csharp
public static FVector2 CrossVS(FVector2 v, FP s) => new FVector2(s * v.Y, -s * v.X);
```

- 源码位置: [FixedPointMath.cs:1231](../FixedPointMath.cs)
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

[FP](FP.md), [FVector2](FVector2.md)

## CrossSV

向量叉标量: (s·v.Y, -s·v.X)。Cross(vector, scalar).

- 签名:

```csharp
public static FVector2 CrossSV(FP s, FVector2 v) => new FVector2(-s * v.Y, s * v.X);
```

- 源码位置: [FixedPointMath.cs:1237](../FixedPointMath.cs)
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

[FP](FP.md), [FVector2](FVector2.md)

## LeftPerp

标量叉向量: (-s·v.Y, s·v.X)。Cross(scalar, vector).

- 签名:

```csharp
public static FVector2 LeftPerp(FVector2 v) => new FVector2(-v.Y, v.X);
```

- 源码位置: [FixedPointMath.cs:1243](../FixedPointMath.cs)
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

[FVector2](FVector2.md)

## RightPerp

左垂直向量: (-v.Y, v.X)。Left perpendicular.

- 签名:

```csharp
public static FVector2 RightPerp(FVector2 v) => new FVector2(v.Y, -v.X);
```

- 源码位置: [FixedPointMath.cs:1249](../FixedPointMath.cs)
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

[FVector2](FVector2.md)

## Add

右垂直向量: (v.Y, -v.X)。Right perpendicular.

- 签名:

```csharp
public static FVector2 Add(FVector2 a, FVector2 b) => new FVector2(a.X + b.X, a.Y + b.Y);
```

- 源码位置: [FixedPointMath.cs:1255](../FixedPointMath.cs)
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

[FVector2](FVector2.md)

## Sub

向量加法。Vector addition.

- 签名:

```csharp
public static FVector2 Sub(FVector2 a, FVector2 b) => new FVector2(a.X - b.X, a.Y - b.Y);
```

- 源码位置: [FixedPointMath.cs:1261](../FixedPointMath.cs)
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

[FVector2](FVector2.md)

## Neg

向量减法。Vector subtraction.

- 签名:

```csharp
public static FVector2 Neg(FVector2 a) => new FVector2(-a.X, -a.Y);
```

- 源码位置: [FixedPointMath.cs:1267](../FixedPointMath.cs)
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

[FVector2](FVector2.md)

## Lerp

向量取负。Vector negation.

- 签名:

```csharp
public static FVector2 Lerp(FVector2 a, FVector2 b, FP t)
```

- 源码位置: [FixedPointMath.cs:1273](../FixedPointMath.cs)
- 返回值: `[FVector2](FVector2.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `a` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |
| `b` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |
| `t` | [FP](FP.md) | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `var omt`.
2. 返回 `new FVector2(omt * a.X + t * b.X, omt * a.Y + t * b.Y)`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[FP](FP.md), [FVector2](FVector2.md)

## Mul

- 签名:

```csharp
public static FVector2 Mul(FVector2 a, FVector2 b) => new FVector2(a.X * b.X, a.Y * b.Y);
```

- 源码位置: [FixedPointMath.cs:1283](../FixedPointMath.cs)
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

[FVector2](FVector2.md)

## MulSV

分量乘法。Component-wise multiply.

- 签名:

```csharp
public static FVector2 MulSV(FP s, FVector2 v) => new FVector2(s * v.X, s * v.Y);
```

- 源码位置: [FixedPointMath.cs:1289](../FixedPointMath.cs)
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

[FP](FP.md), [FVector2](FVector2.md)

## MulAdd

标量乘向量: (s·v.X, s·v.Y)。Scalar × vector.

- 签名:

```csharp
public static FVector2 MulAdd(FVector2 a, FP s, FVector2 b) => new FVector2(a.X + s * b.X, a.Y + s * b.Y);
```

- 源码位置: [FixedPointMath.cs:1295](../FixedPointMath.cs)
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

[FP](FP.md), [FVector2](FVector2.md)

## MulSub

乘加: a + s·b。Multiply-add.

- 签名:

```csharp
public static FVector2 MulSub(FVector2 a, FP s, FVector2 b) => new FVector2(a.X - s * b.X, a.Y - s * b.Y);
```

- 源码位置: [FixedPointMath.cs:1301](../FixedPointMath.cs)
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

[FP](FP.md), [FVector2](FVector2.md)

## Abs

乘减: a - s·b。Multiply-subtract.

- 签名:

```csharp
public static FVector2 Abs(FVector2 a) => new FVector2(FP.Abs(a.X), FP.Abs(a.Y));
```

- 源码位置: [FixedPointMath.cs:1307](../FixedPointMath.cs)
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

[FP](FP.md), [FVector2](FVector2.md)

## Min

分量绝对值。Component-wise absolute value.

- 签名:

```csharp
public static FVector2 Min(FVector2 a, FVector2 b) => new FVector2(FP.Min(a.X, b.X), FP.Min(a.Y, b.Y));
```

- 源码位置: [FixedPointMath.cs:1313](../FixedPointMath.cs)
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

[FP](FP.md), [FVector2](FVector2.md)

## Max

分量最小值。Component-wise minimum.

- 签名:

```csharp
public static FVector2 Max(FVector2 a, FVector2 b) => new FVector2(FP.Max(a.X, b.X), FP.Max(a.Y, b.Y));
```

- 源码位置: [FixedPointMath.cs:1319](../FixedPointMath.cs)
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

[FP](FP.md), [FVector2](FVector2.md)

## Clamp

分量最大值。Component-wise maximum.

- 签名:

```csharp
public static FVector2 Clamp(FVector2 v, FVector2 a, FVector2 b) => new FVector2( FP.Min(FP.Max(v.X, a.X), b.X), FP.Min(FP.Max(v.Y, a.Y), b.Y));
```

- 源码位置: [FixedPointMath.cs:1325](../FixedPointMath.cs)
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

[FP](FP.md), [FVector2](FVector2.md)

## Distance

- 签名:

```csharp
public static FP Distance(FVector2 a, FVector2 b)
```

- 源码位置: [FixedPointMath.cs:1333](../FixedPointMath.cs)
- 返回值: `[FP](FP.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `a` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |
| `b` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `FP dx`.
2. 更新 `FP dy`.
3. 返回 `FP.Sqrt(dx * dx + dy * dy)`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[FP](FP.md), [FVector2](FVector2.md)

## LengthSquared

- 签名:

```csharp
public static FP LengthSquared(FVector2 v) => v.X * v.X + v.Y * v.Y;
```

- 源码位置: [FixedPointMath.cs:1346](../FixedPointMath.cs)
- 返回值: `[FP](FP.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `v` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |

### 伪代码

1. 声明式成员，具体实现由调用方、接口实现或外部系统提供。

### 代码注解

- 保持源码顺序执行，对上下文状态产生影响。

### 关联类型

[FP](FP.md), [FVector2](FVector2.md)

## DistanceSquared

向量长度平方。Squared length of vector.

- 签名:

```csharp
public static FP DistanceSquared(FVector2 a, FVector2 b)
```

- 源码位置: [FixedPointMath.cs:1352](../FixedPointMath.cs)
- 返回值: `[FP](FP.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `a` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |
| `b` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `FP dx`.
2. 更新 `FP dy`.
3. 返回 `dx * dx + dy * dy`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[FP](FP.md), [FVector2](FVector2.md)

## static

- 签名:

```csharp
public static (FVector2 Normal, FP Length) GetLengthAndNormalize(FVector2 v)
```

- 源码位置: [FixedPointMath.cs:1363](../FixedPointMath.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `Normal` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |
| `v` | [FP](FP.md) Length) GetLengthAndNormalize([FVector2](FVector2.md) | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `FP length`.
2. 如果满足 `length < FP.Epsilon) return (FVector2.Zero, length`，进入条件分支。
3. 更新 `FP invLen`.
4. 返回 `(new FVector2(v.X * invLen, v.Y * invLen), length)`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[FP](FP.md), [FVector2](FVector2.md)

## Normalize

- 签名:

```csharp
public static FVector2 Normalize(FVector2 v)
```

- 源码位置: [FixedPointMath.cs:1378](../FixedPointMath.cs)
- 返回值: `[FVector2](FVector2.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `v` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `FP length`.
2. 如果满足 `length < FP.Epsilon`，进入条件分支。
3. 更新 `FP invLen`.
4. 返回 `new FVector2(v.X * invLen, v.Y * invLen)`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[FP](FP.md), [FVector2](FVector2.md)

## MakeRot

- 签名:

```csharp
public static Rot MakeRot(FP angle) => new Rot(FP.Cos(angle), FP.Sin(angle));
```

- 源码位置: [FixedPointMath.cs:1390](../FixedPointMath.cs)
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

[FP](FP.md), [Rot](Rot.md)

## NormalizeRot

从角度创建旋转。Create rotation from angle.

- 签名:

```csharp
public static Rot NormalizeRot(Rot q)
```

- 源码位置: [FixedPointMath.cs:1398](../FixedPointMath.cs)
- 返回值: `[Rot](Rot.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `q` | [Rot](Rot.md) | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `FP mag`.
2. 更新 `FP invMag`.
3. 返回 `new Rot(q.C * invMag, q.S * invMag)`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[FP](FP.md), [Rot](Rot.md)

## IntegrateRotation

- 签名:

```csharp
public static Rot IntegrateRotation(Rot q1, FP deltaAngle)
```

- 源码位置: [FixedPointMath.cs:1409](../FixedPointMath.cs)
- 返回值: `[Rot](Rot.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `q1` | [Rot](Rot.md) | 调用方传入的业务参数。 |
| `deltaAngle` | [FP](FP.md) | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `Rot q2`.
2. 更新 `FP mag`.
3. 更新 `FP invMag`.
4. 返回 `new Rot(q2.C * invMag, q2.S * invMag)`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[FP](FP.md), [Rot](Rot.md)

## NLerp

- 签名:

```csharp
public static Rot NLerp(Rot q1, Rot q2, FP t)
```

- 源码位置: [FixedPointMath.cs:1422](../FixedPointMath.cs)
- 返回值: `[Rot](Rot.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `q1` | [Rot](Rot.md) | 调用方传入的业务参数。 |
| `q2` | [Rot](Rot.md) | 调用方传入的业务参数。 |
| `t` | [FP](FP.md) | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `FP omt`.
2. 返回 `NormalizeRot(new Rot(omt * q1.C + t * q2.C, omt * q1.S + t * q2.S))`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[FP](FP.md), [Rot](Rot.md)

## ComputeAngularVelocity

- 签名:

```csharp
public static FP ComputeAngularVelocity(Rot q1, Rot q2, FP inv_h) => inv_h * (q2.S * q1.C - q2.C * q1.S);
```

- 源码位置: [FixedPointMath.cs:1432](../FixedPointMath.cs)
- 返回值: `[FP](FP.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `q1` | [Rot](Rot.md) | 调用方传入的业务参数。 |
| `q2` | [Rot](Rot.md) | 调用方传入的业务参数。 |
| `inv_h)` | [FP](FP.md) | 调用方传入的业务参数。 |

### 伪代码

1. 声明式成员，具体实现由调用方、接口实现或外部系统提供。

### 代码注解

- 保持源码顺序执行，对上下文状态产生影响。

### 关联类型

[FP](FP.md), [Rot](Rot.md)

## MulRot

- 签名:

```csharp
public static Rot MulRot(Rot q, Rot r) => new Rot(q.C * r.C - q.S * r.S, q.S * r.C + q.C * r.S);
```

- 源码位置: [FixedPointMath.cs:1439](../FixedPointMath.cs)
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

[Rot](Rot.md)

## InvMulRot

- 签名:

```csharp
public static Rot InvMulRot(Rot q, Rot r) => new Rot(q.C * r.C + q.S * r.S, q.C * r.S - q.S * r.C);
```

- 源码位置: [FixedPointMath.cs:1446](../FixedPointMath.cs)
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

[Rot](Rot.md)

## RelativeAngle

- 签名:

```csharp
public static FP RelativeAngle(Rot b, Rot a) => FP.Atan2(b.S * a.C - b.C * a.S, b.C * a.C + b.S * a.S);
```

- 源码位置: [FixedPointMath.cs:1453](../FixedPointMath.cs)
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

[FP](FP.md), [Rot](Rot.md)

## UnwindAngle

- 签名:

```csharp
public static FP UnwindAngle(FP angle)
```

- 源码位置: [FixedPointMath.cs:1460](../FixedPointMath.cs)
- 返回值: `[FP](FP.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `angle` | [FP](FP.md) | 调用方传入的业务参数。 |

### 伪代码

1. 如果满足 `angle < -Pi`，进入条件分支。
2. 如果满足 `angle > Pi`，进入条件分支。
3. 返回 `angle`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[FP](FP.md)

## RotateVector

- 签名:

```csharp
public static FVector2 RotateVector(Rot q, FVector2 v) => new FVector2(q.C * v.X - q.S * v.Y, q.S * v.X + q.C * v.Y);
```

- 源码位置: [FixedPointMath.cs:1471](../FixedPointMath.cs)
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

[FVector2](FVector2.md), [Rot](Rot.md)

## InvRotateVector

- 签名:

```csharp
public static FVector2 InvRotateVector(Rot q, FVector2 v) => new FVector2(q.C * v.X + q.S * v.Y, -q.S * v.X + q.C * v.Y);
```

- 源码位置: [FixedPointMath.cs:1478](../FixedPointMath.cs)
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

[FVector2](FVector2.md), [Rot](Rot.md)

## TransformPoint

- 签名:

```csharp
public static FVector2 TransformPoint(in Transform xf, FVector2 p) => new FVector2( (xf.Q.C * p.X - xf.Q.S * p.Y) + xf.P.X, (xf.Q.S * p.X + xf.Q.C * p.Y) + xf.P.Y);
```

- 源码位置: [FixedPointMath.cs:1485](../FixedPointMath.cs)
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

[FVector2](FVector2.md), [Transform](Transform.md)

## InvTransformPoint

- 签名:

```csharp
public static FVector2 InvTransformPoint(in Transform xf, FVector2 p)
```

- 源码位置: [FixedPointMath.cs:1496](../FixedPointMath.cs)
- 返回值: `[FVector2](FVector2.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `xf` | in [Transform](Transform.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `p` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `FP vx`.
2. 更新 `FP vy`.
3. 返回 `new FVector2(xf.Q.C * vx + xf.Q.S * vy, -xf.Q.S * vx + xf.Q.C * vy)`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[FP](FP.md), [FVector2](FVector2.md), [Transform](Transform.md)

## MulTransforms

- 签名:

```csharp
public static Transform MulTransforms(in Transform A, in Transform B)
```

- 源码位置: [FixedPointMath.cs:1507](../FixedPointMath.cs)
- 返回值: `[Transform](Transform.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `A` | in [Transform](Transform.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `B` | in [Transform](Transform.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |

### 伪代码

1. 执行 `Transform C;`.
2. 更新 `C.Q`.
3. 更新 `C.P`.
4. 返回 `C`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[Transform](Transform.md)

## InvMulTransforms

- 签名:

```csharp
public static Transform InvMulTransforms(in Transform A, in Transform B)
```

- 源码位置: [FixedPointMath.cs:1519](../FixedPointMath.cs)
- 返回值: `[Transform](Transform.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `A` | in [Transform](Transform.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `B` | in [Transform](Transform.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |

### 伪代码

1. 执行 `Transform C;`.
2. 更新 `C.Q`.
3. 更新 `C.P`.
4. 返回 `C`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[Transform](Transform.md)

## Atan2

- 签名:

```csharp
public static FP Atan2(FP y, FP x) => FP.Atan2(y, x);
```

- 源码位置: [FixedPointMath.cs:1531](../FixedPointMath.cs)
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

## Vec2_IsValid

Atan2 便捷封装。Convenience Atan2 wrapper.

- 签名:

```csharp
public static bool Vec2_IsValid(FVector2 v) => v.X != FP.MaxValue && v.X != FP.MinValue && v.Y != FP.MaxValue && v.Y != FP.MinValue;
```

- 源码位置: [FixedPointMath.cs:1537](../FixedPointMath.cs)
- 返回值: `bool`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `v` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |

### 伪代码

1. 声明式成员，具体实现由调用方、接口实现或外部系统提供。

### 代码注解

- 保持源码顺序执行，对上下文状态产生影响。

### 关联类型

[FP](FP.md), [FVector2](FVector2.md)

## IsValid

- 签名:

```csharp
public static bool IsValid(FP value) => value != FP.MaxValue && value != FP.MinValue;
```

- 源码位置: [FixedPointMath.cs:1544](../FixedPointMath.cs)
- 返回值: `bool`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `value` | [FP](FP.md) | 调用方传入的业务参数。 |

### 伪代码

1. 声明式成员，具体实现由调用方、接口实现或外部系统提供。

### 代码注解

- 保持源码顺序执行，对上下文状态产生影响。

### 关联类型

[FP](FP.md)

## MulMV

- 签名:

```csharp
public static FVector2 MulMV(Mat22 A, FVector2 v) => new FVector2(A.Cx.X * v.X + A.Cy.X * v.Y, A.Cx.Y * v.X + A.Cy.Y * v.Y);
```

- 源码位置: [FixedPointMath.cs:1570](../FixedPointMath.cs)
- 返回值: `[FVector2](FVector2.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `A` | [Mat22](Mat22.md) | 调用方传入的业务参数。 |
| `v)` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |

### 伪代码

1. 声明式成员，具体实现由调用方、接口实现或外部系统提供。

### 代码注解

- 保持源码顺序执行，对上下文状态产生影响。

### 关联类型

[FVector2](FVector2.md), [Mat22](Mat22.md)

## GetInverse22

- 签名:

```csharp
public static Mat22 GetInverse22(Mat22 A)
```

- 源码位置: [FixedPointMath.cs:1577](../FixedPointMath.cs)
- 返回值: `[Mat22](Mat22.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `A` | [Mat22](Mat22.md) | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `FP a`.
2. 更新 `FP det`.
3. 如果满足 `det != FP.Zero`，进入条件分支。
4. 返回 `new Mat22(new FVector2(det * d, -det * c), new FVector2(-det * b, det * a))`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[FP](FP.md), [FVector2](FVector2.md), [Mat22](Mat22.md)

## Solve22

- 签名:

```csharp
public static FVector2 Solve22(Mat22 A, FVector2 b)
```

- 源码位置: [FixedPointMath.cs:1589](../FixedPointMath.cs)
- 返回值: `[FVector2](FVector2.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `A` | [Mat22](Mat22.md) | 调用方传入的业务参数。 |
| `b` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `FP a11`.
2. 更新 `FP det`.
3. 如果满足 `det != FP.Zero`，进入条件分支。
4. 返回 `new FVector2(det * (a22 * b.X - a12 * b.Y), det * (a11 * b.Y - a21 * b.X))`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[FP](FP.md), [FVector2](FVector2.md), [Mat22](Mat22.md)
