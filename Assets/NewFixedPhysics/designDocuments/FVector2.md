# FVector2

## 开头综述

- 类型: `struct`
- 命名空间: `CustomECS.Physics`
- 说明: 二维定点向量 (两个 [FP](FP.md) 分量)。Burst 友好, 无 managed 分配。 2D fixed-point vector with two [FP](FP.md) components. Burst-friendly, zero allocations.
- 源码位置:
  - [FixedPointMath.cs:601](../FixedPointMath.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `X` | [FP](FP.md) | 数据成员，供类型方法读取或更新。 |
| `Y` | [FP](FP.md) | X 分量。X component. |
| `_zero` | FVector2 | Y 分量。Y component. |
| `_one` | FVector2 | 静态缓存或全局共享数据。 |
| `Zero` | FVector2 | 静态缓存或全局共享数据。 |
| `One` | FVector2 | 零向量 (0, 0)。Zero vector. |
| `index]` | [FP](FP.md) this[int | 设置分量值。Set component values. |
| `normalized` | FVector2 | 数据成员，供类型方法读取或更新。 |
| `magnitude` | [FP](FP.md) | 数据成员，供类型方法读取或更新。 |

### 方法参数总览

| 方法 | 参数 | 类型 | 注解 |
|---|---|---|---|
| [FVector2](#fvector2) | `x` | [FP](FP.md) | 调用方传入的业务参数。 |
| [FVector2](#fvector2) | `y` | [FP](FP.md) | 调用方传入的业务参数。 |
| [FVector2](#fvector2) | `value` | [FP](FP.md) | 调用方传入的业务参数。 |
| [Set](#set) | `x` | [FP](FP.md) | 调用方传入的业务参数。 |
| [Set](#set) | `y` | [FP](FP.md) | 调用方传入的业务参数。 |
| [Dot](#dot) | `a` | FVector2 | 调用方传入的业务参数。 |
| [Dot](#dot) | `b` | FVector2 | 调用方传入的业务参数。 |
| [Abs](#abs) | `v)` | FVector2 | 调用方传入的业务参数。 |
| [Min](#min) | `a` | FVector2 | 调用方传入的业务参数。 |
| [Min](#min) | `b)` | FVector2 | 调用方传入的业务参数。 |
| [Max](#max) | `a` | FVector2 | 调用方传入的业务参数。 |
| [Max](#max) | `b)` | FVector2 | 调用方传入的业务参数。 |
| [Length](#length) | `)` | (unknown) | 调用方传入的业务参数。 |
| [LengthSquared](#lengthsquared) | `)` | (unknown) | 调用方传入的业务参数。 |
| [Normalize](#normalize) | `value` | FVector2 | 调用方传入的业务参数。 |
| [Normalize](#normalize) | 无 | 无 | 无 |
| [operator -](#operator) | `v)` | FVector2 | 调用方传入的业务参数。 |
| [operator +](#operator) | `a` | FVector2 | 调用方传入的业务参数。 |
| [operator +](#operator) | `b)` | FVector2 | 调用方传入的业务参数。 |
| [operator -](#operator) | `a` | FVector2 | 调用方传入的业务参数。 |
| [operator -](#operator) | `b)` | FVector2 | 调用方传入的业务参数。 |
| [operator *](#operator) | `a` | FVector2 | 调用方传入的业务参数。 |
| [operator *](#operator) | `b)` | FVector2 | 调用方传入的业务参数。 |
| [operator *](#operator) | `v` | FVector2 | 调用方传入的业务参数。 |
| [operator *](#operator) | `s)` | [FP](FP.md) | 调用方传入的业务参数。 |
| [operator *](#operator) | `s` | [FP](FP.md) | 调用方传入的业务参数。 |
| [operator *](#operator) | `v)` | FVector2 | 调用方传入的业务参数。 |
| [operator /](#operator) | `v` | FVector2 | 调用方传入的业务参数。 |
| [operator /](#operator) | `s` | [FP](FP.md) | 调用方传入的业务参数。 |
| [operator ==](#operator) | `a` | FVector2 | 调用方传入的业务参数。 |
| [operator ==](#operator) | `b` | FVector2 | 调用方传入的业务参数。 |
| [operator !=](#operator) | `a` | FVector2 | 调用方传入的业务参数。 |
| [operator !=](#operator) | `b` | FVector2 | 调用方传入的业务参数。 |
| [Equals](#equals) | `other` | FVector2 | 调用方传入的业务参数。 |
| [Equals](#equals) | `obj` | object | 调用方传入的业务参数。 |
| [GetHashCode](#gethashcode) | `)` | (unknown) | 调用方传入的业务参数。 |
| [ToString](#tostring) | `)` | (unknown) | 调用方传入的业务参数。 |

### 内部引用

[FP](FP.md)

## FVector2

单位向量 (1, 1)。One vector.

- 签名:

```csharp
public FVector2(FP x, FP y)
```

- 源码位置: [FixedPointMath.cs:616](../FixedPointMath.cs)
- 返回值: 构造函数，返回新建对象或完成实例初始化。

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `x` | [FP](FP.md) | 调用方传入的业务参数。 |
| `y` | [FP](FP.md) | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `X`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。

### 关联类型

[FP](FP.md)

## FVector2

从两个 [FP](FP.md) 分量构造。Construct from two [FP](FP.md) components.

- 签名:

```csharp
public FVector2(FP value)
```

- 源码位置: [FixedPointMath.cs:622](../FixedPointMath.cs)
- 返回值: 构造函数，返回新建对象或完成实例初始化。

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `value` | [FP](FP.md) | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `X`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。

### 关联类型

[FP](FP.md)

## Set

从单个 [FP](FP.md) 值构造 (X=Y=value)。Construct square vector.

- 签名:

```csharp
public void Set(FP x, FP y)
```

- 源码位置: [FixedPointMath.cs:628](../FixedPointMath.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `x` | [FP](FP.md) | 调用方传入的业务参数。 |
| `y` | [FP](FP.md) | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `X`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。

### 关联类型

[FP](FP.md)

## Dot

- 签名:

```csharp
public static FP Dot(FVector2 a, FVector2 b) => a.X * b.X + a.Y * b.Y;
```

- 源码位置: [FixedPointMath.cs:646](../FixedPointMath.cs)
- 返回值: `[FP](FP.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `a` | FVector2 | 调用方传入的业务参数。 |
| `b` | FVector2 | 调用方传入的业务参数。 |

### 伪代码

1. 声明式成员，具体实现由调用方、接口实现或外部系统提供。

### 代码注解

- 保持源码顺序执行，对上下文状态产生影响。

### 关联类型

[FP](FP.md)

## Abs

点积。Dot product.

- 签名:

```csharp
public static FVector2 Abs(FVector2 v) => new FVector2(FP.Abs(v.X), FP.Abs(v.Y));
```

- 源码位置: [FixedPointMath.cs:652](../FixedPointMath.cs)
- 返回值: `[FVector2](FVector2.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `v)` | FVector2 | 调用方传入的业务参数。 |

### 伪代码

1. 声明式成员，具体实现由调用方、接口实现或外部系统提供。

### 代码注解

- 保持源码顺序执行，对上下文状态产生影响。

### 关联类型

[FP](FP.md)

## Min

分量绝对值。Component-wise absolute value.

- 签名:

```csharp
public static FVector2 Min(FVector2 a, FVector2 b) => new FVector2(FP.Min(a.X, b.X), FP.Min(a.Y, b.Y));
```

- 源码位置: [FixedPointMath.cs:658](../FixedPointMath.cs)
- 返回值: `[FVector2](FVector2.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `a` | FVector2 | 调用方传入的业务参数。 |
| `b)` | FVector2 | 调用方传入的业务参数。 |

### 伪代码

1. 声明式成员，具体实现由调用方、接口实现或外部系统提供。

### 代码注解

- 保持源码顺序执行，对上下文状态产生影响。

### 关联类型

[FP](FP.md)

## Max

分量最小值。Component-wise minimum.

- 签名:

```csharp
public static FVector2 Max(FVector2 a, FVector2 b) => new FVector2(FP.Max(a.X, b.X), FP.Max(a.Y, b.Y));
```

- 源码位置: [FixedPointMath.cs:664](../FixedPointMath.cs)
- 返回值: `[FVector2](FVector2.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `a` | FVector2 | 调用方传入的业务参数。 |
| `b)` | FVector2 | 调用方传入的业务参数。 |

### 伪代码

1. 声明式成员，具体实现由调用方、接口实现或外部系统提供。

### 代码注解

- 保持源码顺序执行，对上下文状态产生影响。

### 关联类型

[FP](FP.md)

## Length

分量最大值。Component-wise maximum.

- 签名:

```csharp
public FP Length() => FP.Sqrt(Dot(this, this));
```

- 源码位置: [FixedPointMath.cs:670](../FixedPointMath.cs)
- 返回值: `[FP](FP.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `)` | (unknown) | 调用方传入的业务参数。 |

### 伪代码

1. 声明式成员，具体实现由调用方、接口实现或外部系统提供。

### 代码注解

- 保持源码顺序执行，对上下文状态产生影响。

### 关联类型

[FP](FP.md)

## LengthSquared

向量长度。Vector length (magnitude).

- 签名:

```csharp
public FP LengthSquared() => Dot(this, this);
```

- 源码位置: [FixedPointMath.cs:676](../FixedPointMath.cs)
- 返回值: `[FP](FP.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `)` | (unknown) | 调用方传入的业务参数。 |

### 伪代码

1. 声明式成员，具体实现由调用方、接口实现或外部系统提供。

### 代码注解

- 保持源码顺序执行，对上下文状态产生影响。

### 关联类型

[FP](FP.md)

## Normalize

向量长度平方 (避免 Sqrt)。Squared length (avoids Sqrt).

- 签名:

```csharp
public static FVector2 Normalize(FVector2 value)
```

- 源码位置: [FixedPointMath.cs:682](../FixedPointMath.cs)
- 返回值: `[FVector2](FVector2.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `value` | FVector2 | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `FP lenSq`.
2. 更新 `FP len`.
3. 如果满足 `len < FP.Epsilon`，进入条件分支。
4. 更新 `FP inv`.
5. 返回 `new FVector2(value.X * inv, value.Y * inv)`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[FP](FP.md)

## Normalize

- 签名:

```csharp
public FP Normalize()
```

- 源码位置: [FixedPointMath.cs:695](../FixedPointMath.cs)
- 返回值: `[FP](FP.md)`

### 入参

无

### 伪代码

1. 更新 `FP lenSq`.
2. 更新 `FP len`.
3. 如果满足 `len < FP.Epsilon`，进入条件分支。
4. 更新 `FP inv`.
5. 更新 `X`.
6. 更新 `Y`.
7. 返回 `len`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[FP](FP.md)

## operator -

- 签名:

```csharp
public static FVector2 operator -(FVector2 v) => new FVector2(-v.X, -v.Y);
```

- 源码位置: [FixedPointMath.cs:728](../FixedPointMath.cs)
- 返回值: `[FVector2](FVector2.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `v)` | FVector2 | 调用方传入的业务参数。 |

### 伪代码

1. 声明式成员，具体实现由调用方、接口实现或外部系统提供。

### 代码注解

- 保持源码顺序执行，对上下文状态产生影响。

## operator +

取负。Negate.

- 签名:

```csharp
public static FVector2 operator +(FVector2 a, FVector2 b) => new FVector2(a.X + b.X, a.Y + b.Y);
```

- 源码位置: [FixedPointMath.cs:734](../FixedPointMath.cs)
- 返回值: `[FVector2](FVector2.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `a` | FVector2 | 调用方传入的业务参数。 |
| `b)` | FVector2 | 调用方传入的业务参数。 |

### 伪代码

1. 声明式成员，具体实现由调用方、接口实现或外部系统提供。

### 代码注解

- 保持源码顺序执行，对上下文状态产生影响。

## operator -

加法。Addition.

- 签名:

```csharp
public static FVector2 operator -(FVector2 a, FVector2 b) => new FVector2(a.X - b.X, a.Y - b.Y);
```

- 源码位置: [FixedPointMath.cs:738](../FixedPointMath.cs)
- 返回值: `[FVector2](FVector2.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `a` | FVector2 | 调用方传入的业务参数。 |
| `b)` | FVector2 | 调用方传入的业务参数。 |

### 伪代码

1. 声明式成员，具体实现由调用方、接口实现或外部系统提供。

### 代码注解

- 保持源码顺序执行，对上下文状态产生影响。

## operator *

减法。Subtraction.

- 签名:

```csharp
public static FP operator *(FVector2 a, FVector2 b) => Dot(a, b);
```

- 源码位置: [FixedPointMath.cs:742](../FixedPointMath.cs)
- 返回值: `[FP](FP.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `a` | FVector2 | 调用方传入的业务参数。 |
| `b)` | FVector2 | 调用方传入的业务参数。 |

### 伪代码

1. 声明式成员，具体实现由调用方、接口实现或外部系统提供。

### 代码注解

- 保持源码顺序执行，对上下文状态产生影响。

### 关联类型

[FP](FP.md)

## operator *

向量点积 (operator*)。Dot product via operator*.

- 签名:

```csharp
public static FVector2 operator *(FVector2 v, FP s) => new FVector2(v.X * s, v.Y * s);
```

- 源码位置: [FixedPointMath.cs:746](../FixedPointMath.cs)
- 返回值: `[FVector2](FVector2.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `v` | FVector2 | 调用方传入的业务参数。 |
| `s)` | [FP](FP.md) | 调用方传入的业务参数。 |

### 伪代码

1. 声明式成员，具体实现由调用方、接口实现或外部系统提供。

### 代码注解

- 保持源码顺序执行，对上下文状态产生影响。

### 关联类型

[FP](FP.md)

## operator *

标量乘法 (右乘)。Scalar multiply (right).

- 签名:

```csharp
public static FVector2 operator *(FP s, FVector2 v) => new FVector2(s * v.X, s * v.Y);
```

- 源码位置: [FixedPointMath.cs:750](../FixedPointMath.cs)
- 返回值: `[FVector2](FVector2.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `s` | [FP](FP.md) | 调用方传入的业务参数。 |
| `v)` | FVector2 | 调用方传入的业务参数。 |

### 伪代码

1. 声明式成员，具体实现由调用方、接口实现或外部系统提供。

### 代码注解

- 保持源码顺序执行，对上下文状态产生影响。

### 关联类型

[FP](FP.md)

## operator /

标量乘法 (左乘)。Scalar multiply (left).

- 签名:

```csharp
public static FVector2 operator /(FVector2 v, FP s)
```

- 源码位置: [FixedPointMath.cs:754](../FixedPointMath.cs)
- 返回值: `[FVector2](FVector2.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `v` | FVector2 | 调用方传入的业务参数。 |
| `s` | [FP](FP.md) | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `FP inv`.
2. 返回 `new FVector2(v.X * inv, v.Y * inv)`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[FP](FP.md)

## operator ==

- 签名:

```csharp
public static bool operator ==(FVector2 a, FVector2 b) => a.X == b.X && a.Y == b.Y;
```

- 源码位置: [FixedPointMath.cs:762](../FixedPointMath.cs)
- 返回值: `bool`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `a` | FVector2 | 调用方传入的业务参数。 |
| `b` | FVector2 | 调用方传入的业务参数。 |

### 伪代码

1. 声明式成员，具体实现由调用方、接口实现或外部系统提供。

### 代码注解

- 保持源码顺序执行，对上下文状态产生影响。

## operator !=

相等比较。Equality.

- 签名:

```csharp
public static bool operator !=(FVector2 a, FVector2 b) => a.X != b.X || a.Y != b.Y;
```

- 源码位置: [FixedPointMath.cs:766](../FixedPointMath.cs)
- 返回值: `bool`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `a` | FVector2 | 调用方传入的业务参数。 |
| `b` | FVector2 | 调用方传入的业务参数。 |

### 伪代码

1. 声明式成员，具体实现由调用方、接口实现或外部系统提供。

### 代码注解

- 保持源码顺序执行，对上下文状态产生影响。

## Equals

不等比较。Inequality.

- 签名:

```csharp
public bool Equals(FVector2 other) => this == other;
```

- 源码位置: [FixedPointMath.cs:769](../FixedPointMath.cs)
- 返回值: `bool`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `other` | FVector2 | 调用方传入的业务参数。 |

### 伪代码

1. 声明式成员，具体实现由调用方、接口实现或外部系统提供。

### 代码注解

- 保持源码顺序执行，对上下文状态产生影响。

## Equals

值相等判定。Value equality.

- 签名:

```csharp
public override bool Equals(object obj) => obj is FVector2 v && this == v;
```

- 源码位置: [FixedPointMath.cs:773](../FixedPointMath.cs)
- 返回值: `bool`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `obj` | object | 调用方传入的业务参数。 |

### 伪代码

1. 声明式成员，具体实现由调用方、接口实现或外部系统提供。

### 代码注解

- 保持源码顺序执行，对上下文状态产生影响。

## GetHashCode

Object 相等。Object equality.

- 签名:

```csharp
public override int GetHashCode() => (int)(X.RawValue + Y.RawValue);
```

- 源码位置: [FixedPointMath.cs:776](../FixedPointMath.cs)
- 返回值: `int`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `)` | (unknown) | 调用方传入的业务参数。 |

### 伪代码

1. 声明式成员，具体实现由调用方、接口实现或外部系统提供。

### 代码注解

- 保持源码顺序执行，对上下文状态产生影响。

## ToString

哈希码。Hash code.

- 签名:

```csharp
public override string ToString() => $"({X.AsFloat}, {Y.AsFloat})";
```

- 源码位置: [FixedPointMath.cs:779](../FixedPointMath.cs)
- 返回值: `string`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `)` | (unknown) | 调用方传入的业务参数。 |

### 伪代码

1. 声明式成员，具体实现由调用方、接口实现或外部系统提供。

### 代码注解

- 保持源码顺序执行，对上下文状态产生影响。
