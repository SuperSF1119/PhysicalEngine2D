# FPW4

## 开头综述

- 类型: `struct`
- 命名空间: `CustomECS.Physics`
- 说明: 四路并行的 Q31.32 定点容器。 4-wide Q31.32 fixed-point container using explicit scalar lanes.
- 源码位置:
  - [FixedPointSimd.cs:21](../FixedPointSimd.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `L0` | long | 数据成员，供类型方法读取或更新。 |
| `L1` | long | 数据成员，供类型方法读取或更新。 |
| `L2` | long | 数据成员，供类型方法读取或更新。 |
| `L3` | long | 数据成员，供类型方法读取或更新。 |
| `Zero` | FPW4 | 静态缓存或全局共享数据。 |
| `index]` | [FP](FP.md) this[int | 数据成员，供类型方法读取或更新。 |

### 方法参数总览

| 方法 | 参数 | 类型 | 注解 |
|---|---|---|---|
| [FPW4](#fpw4) | `v0` | long | 调用方传入的业务参数。 |
| [FPW4](#fpw4) | `v1` | long | 调用方传入的业务参数。 |
| [FPW4](#fpw4) | `v2` | long | 调用方传入的业务参数。 |
| [FPW4](#fpw4) | `v3` | long | 调用方传入的业务参数。 |
| [FPW4](#fpw4) | `v0` | [FP](FP.md) | 调用方传入的业务参数。 |
| [FPW4](#fpw4) | `v1` | [FP](FP.md) | 调用方传入的业务参数。 |
| [FPW4](#fpw4) | `v2` | [FP](FP.md) | 调用方传入的业务参数。 |
| [FPW4](#fpw4) | `v3` | [FP](FP.md) | 调用方传入的业务参数。 |
| [Broadcast](#broadcast) | `val` | long | 调用方传入的业务参数。 |
| [Broadcast](#broadcast) | `val` | [FP](FP.md) | 调用方传入的业务参数。 |
| [Add](#add) | `a` | FPW4 | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [Add](#add) | `b` | FPW4 | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [Sub](#sub) | `a` | FPW4 | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [Sub](#sub) | `b` | FPW4 | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [Mul](#mul) | `a` | FPW4 | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [Mul](#mul) | `b` | FPW4 | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [Mul_Scalar](#mul-scalar) | `a` | FPW4 | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [Mul_Scalar](#mul-scalar) | `b` | FPW4 | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [MulSingle](#mulsingle) | `xl` | long | 调用方传入的业务参数。 |
| [MulSingle](#mulsingle) | `yl` | long | 调用方传入的业务参数。 |
| [Neg](#neg) | `a` | FPW4 | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [CmpGt](#cmpgt) | `a` | FPW4 | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [CmpGt](#cmpgt) | `b` | FPW4 | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [CmpEq](#cmpeq) | `a` | FPW4 | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [CmpEq](#cmpeq) | `b` | FPW4 | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [Blend](#blend) | `a` | FPW4 | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [Blend](#blend) | `b` | FPW4 | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [Blend](#blend) | `mask` | FPW4 | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [Max](#max) | `a` | FPW4 | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [Max](#max) | `b` | FPW4 | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [Min](#min) | `a` | FPW4 | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [Min](#min) | `b` | FPW4 | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [And](#and) | `a` | FPW4 | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [And](#and) | `b` | FPW4 | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [Or](#or) | `a` | FPW4 | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [Or](#or) | `b` | FPW4 | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [operator +](#operator) | `a` | FPW4 | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [operator +](#operator) | `b)` | FPW4 | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [operator -](#operator) | `a` | FPW4 | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [operator -](#operator) | `b)` | FPW4 | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [operator *](#operator) | `a` | FPW4 | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [operator *](#operator) | `b)` | FPW4 | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [operator -](#operator) | `a)` | FPW4 | `in` 参数，以只读引用方式传入以减少拷贝。 |

### 内部引用

[FP](FP.md)

## FPW4

- 签名:

```csharp
public FPW4(long v0, long v1, long v2, long v3)
```

- 源码位置: [FixedPointSimd.cs:27](../FixedPointSimd.cs)
- 返回值: 构造函数，返回新建对象或完成实例初始化。

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `v0` | long | 调用方传入的业务参数。 |
| `v1` | long | 调用方传入的业务参数。 |
| `v2` | long | 调用方传入的业务参数。 |
| `v3` | long | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `L0`.
2. 更新 `L1`.
3. 更新 `L2`.
4. 更新 `L3`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。

## FPW4

- 签名:

```csharp
public FPW4(FP v0, FP v1, FP v2, FP v3)
```

- 源码位置: [FixedPointSimd.cs:40](../FixedPointSimd.cs)
- 返回值: 构造函数，返回新建对象或完成实例初始化。

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `v0` | [FP](FP.md) | 调用方传入的业务参数。 |
| `v1` | [FP](FP.md) | 调用方传入的业务参数。 |
| `v2` | [FP](FP.md) | 调用方传入的业务参数。 |
| `v3` | [FP](FP.md) | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `L0`.
2. 更新 `L1`.
3. 更新 `L2`.
4. 更新 `L3`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。

### 关联类型

[FP](FP.md)

## Broadcast

全零四路向量 (所有通道为 0)。 All-zero 4-wide vector.

- 签名:

```csharp
public static FPW4 Broadcast(long val)
```

- 源码位置: [FixedPointSimd.cs:59](../FixedPointSimd.cs)
- 返回值: `[FPW4](FPW4.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `val` | long | 调用方传入的业务参数。 |

### 伪代码

1. 返回 `new FPW4(val, val, val, val)`.

### 代码注解

- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

## Broadcast

- 签名:

```csharp
public static FPW4 Broadcast(FP val)
```

- 源码位置: [FixedPointSimd.cs:69](../FixedPointSimd.cs)
- 返回值: `[FPW4](FPW4.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `val` | [FP](FP.md) | 调用方传入的业务参数。 |

### 伪代码

1. 返回 `Broadcast(val.RawValue)`.

### 代码注解

- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[FP](FP.md)

## Add

- 签名:

```csharp
public static FPW4 Add(in FPW4 a, in FPW4 b)
```

- 源码位置: [FixedPointSimd.cs:79](../FixedPointSimd.cs)
- 返回值: `[FPW4](FPW4.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `a` | in FPW4 | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `b` | in FPW4 | `in` 参数，以只读引用方式传入以减少拷贝。 |

### 伪代码

1. 返回 `new FPW4(a.L0 + b.L0, a.L1 + b.L1, a.L2 + b.L2, a.L3 + b.L3)`.

### 代码注解

- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

## Sub

- 签名:

```csharp
public static FPW4 Sub(in FPW4 a, in FPW4 b)
```

- 源码位置: [FixedPointSimd.cs:89](../FixedPointSimd.cs)
- 返回值: `[FPW4](FPW4.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `a` | in FPW4 | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `b` | in FPW4 | `in` 参数，以只读引用方式传入以减少拷贝。 |

### 伪代码

1. 返回 `new FPW4(a.L0 - b.L0, a.L1 - b.L1, a.L2 - b.L2, a.L3 - b.L3)`.

### 代码注解

- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

## Mul

- 签名:

```csharp
public static FPW4 Mul(in FPW4 a, in FPW4 b)
```

- 源码位置: [FixedPointSimd.cs:99](../FixedPointSimd.cs)
- 返回值: `[FPW4](FPW4.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `a` | in FPW4 | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `b` | in FPW4 | `in` 参数，以只读引用方式传入以减少拷贝。 |

### 伪代码

1. 返回 `Mul_Scalar(a, b)`.

### 代码注解

- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

## Mul_Scalar

- 签名:

```csharp
static FPW4 Mul_Scalar(in FPW4 a, in FPW4 b)
```

- 源码位置: [FixedPointSimd.cs:109](../FixedPointSimd.cs)
- 返回值: `[FPW4](FPW4.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `a` | in FPW4 | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `b` | in FPW4 | `in` 参数，以只读引用方式传入以减少拷贝。 |

### 伪代码

1. 返回 `new FPW4(`.
2. 调用 `MulSingle(...)`.
3. 调用 `MulSingle(...)`.
4. 调用 `MulSingle(...)`.
5. 调用 `MulSingle(...)`.

### 代码注解

- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

## MulSingle

- 签名:

```csharp
static long MulSingle(long xl, long yl)
```

- 源码位置: [FixedPointSimd.cs:123](../FixedPointSimd.cs)
- 返回值: `long`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `xl` | long | 调用方传入的业务参数。 |
| `yl` | long | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `var xlo`.
2. 更新 `var xhi`.
3. 更新 `var ylo`.
4. 更新 `var yhi`.
5. 更新 `var lolo`.
6. 更新 `var lohi`.
7. 更新 `var hilo`.
8. 更新 `var hihi`.
9. 返回 `(long)(lolo >> 32) + lohi + hilo + (hihi << 32)`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

## Neg

- 签名:

```csharp
public static FPW4 Neg(in FPW4 a)
```

- 源码位置: [FixedPointSimd.cs:141](../FixedPointSimd.cs)
- 返回值: `[FPW4](FPW4.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `a` | in FPW4 | `in` 参数，以只读引用方式传入以减少拷贝。 |

### 伪代码

1. 返回 `new FPW4(-a.L0, -a.L1, -a.L2, -a.L3)`.

### 代码注解

- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

## CmpGt

- 签名:

```csharp
public static FPW4 CmpGt(in FPW4 a, in FPW4 b)
```

- 源码位置: [FixedPointSimd.cs:151](../FixedPointSimd.cs)
- 返回值: `[FPW4](FPW4.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `a` | in FPW4 | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `b` | in FPW4 | `in` 参数，以只读引用方式传入以减少拷贝。 |

### 伪代码

1. 返回 `new FPW4(`.
2. 执行 `a.L0 > b.L0 ? -1L : 0L,`.
3. 执行 `a.L1 > b.L1 ? -1L : 0L,`.
4. 执行 `a.L2 > b.L2 ? -1L : 0L,`.
5. 执行 `a.L3 > b.L3 ? -1L : 0L);`.

### 代码注解

- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

## CmpEq

- 签名:

```csharp
public static FPW4 CmpEq(in FPW4 a, in FPW4 b)
```

- 源码位置: [FixedPointSimd.cs:165](../FixedPointSimd.cs)
- 返回值: `[FPW4](FPW4.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `a` | in FPW4 | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `b` | in FPW4 | `in` 参数，以只读引用方式传入以减少拷贝。 |

### 伪代码

1. 返回 `new FPW4(`.
2. 执行 `a.L0 == b.L0 ? -1L : 0L,`.
3. 执行 `a.L1 == b.L1 ? -1L : 0L,`.
4. 执行 `a.L2 == b.L2 ? -1L : 0L,`.
5. 执行 `a.L3 == b.L3 ? -1L : 0L);`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

## Blend

- 签名:

```csharp
public static FPW4 Blend(in FPW4 a, in FPW4 b, in FPW4 mask)
```

- 源码位置: [FixedPointSimd.cs:179](../FixedPointSimd.cs)
- 返回值: `[FPW4](FPW4.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `a` | in FPW4 | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `b` | in FPW4 | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `mask` | in FPW4 | `in` 参数，以只读引用方式传入以减少拷贝。 |

### 伪代码

1. 返回 `new FPW4(`.
2. 更新 `mask.L0 !`.
3. 更新 `mask.L1 !`.
4. 更新 `mask.L2 !`.
5. 更新 `mask.L3 !`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

## Max

- 签名:

```csharp
public static FPW4 Max(in FPW4 a, in FPW4 b)
```

- 源码位置: [FixedPointSimd.cs:193](../FixedPointSimd.cs)
- 返回值: `[FPW4](FPW4.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `a` | in FPW4 | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `b` | in FPW4 | `in` 参数，以只读引用方式传入以减少拷贝。 |

### 伪代码

1. 更新 `var gt`.
2. 返回 `Blend(b, a, gt)`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

## Min

- 签名:

```csharp
public static FPW4 Min(in FPW4 a, in FPW4 b)
```

- 源码位置: [FixedPointSimd.cs:204](../FixedPointSimd.cs)
- 返回值: `[FPW4](FPW4.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `a` | in FPW4 | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `b` | in FPW4 | `in` 参数，以只读引用方式传入以减少拷贝。 |

### 伪代码

1. 更新 `var gt`.
2. 返回 `Blend(a, b, gt)`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

## And

- 签名:

```csharp
public static FPW4 And(in FPW4 a, in FPW4 b)
```

- 源码位置: [FixedPointSimd.cs:215](../FixedPointSimd.cs)
- 返回值: `[FPW4](FPW4.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `a` | in FPW4 | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `b` | in FPW4 | `in` 参数，以只读引用方式传入以减少拷贝。 |

### 伪代码

1. 返回 `new FPW4(a.L0 & b.L0, a.L1 & b.L1, a.L2 & b.L2, a.L3 & b.L3)`.

### 代码注解

- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

## Or

- 签名:

```csharp
public static FPW4 Or(in FPW4 a, in FPW4 b)
```

- 源码位置: [FixedPointSimd.cs:225](../FixedPointSimd.cs)
- 返回值: `[FPW4](FPW4.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `a` | in FPW4 | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `b` | in FPW4 | `in` 参数，以只读引用方式传入以减少拷贝。 |

### 伪代码

1. 返回 `new FPW4(a.L0 | b.L0, a.L1 | b.L1, a.L2 | b.L2, a.L3 | b.L3)`.

### 代码注解

- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

## operator +

- 签名:

```csharp
public static FPW4 operator +(in FPW4 a, in FPW4 b) => Add(a, b);
```

- 源码位置: [FixedPointSimd.cs:255](../FixedPointSimd.cs)
- 返回值: `[FPW4](FPW4.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `a` | in FPW4 | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `b)` | in FPW4 | `in` 参数，以只读引用方式传入以减少拷贝。 |

### 伪代码

1. 声明式成员，具体实现由调用方、接口实现或外部系统提供。

### 代码注解

- 保持源码顺序执行，对上下文状态产生影响。

## operator -

运算符 +: 调用 。 Operator + delegates to .

- 签名:

```csharp
public static FPW4 operator -(in FPW4 a, in FPW4 b) => Sub(a, b);
```

- 源码位置: [FixedPointSimd.cs:262](../FixedPointSimd.cs)
- 返回值: `[FPW4](FPW4.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `a` | in FPW4 | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `b)` | in FPW4 | `in` 参数，以只读引用方式传入以减少拷贝。 |

### 伪代码

1. 声明式成员，具体实现由调用方、接口实现或外部系统提供。

### 代码注解

- 保持源码顺序执行，对上下文状态产生影响。

## operator *

运算符 -: 调用 。 Operator - delegates to .

- 签名:

```csharp
public static FPW4 operator *(in FPW4 a, in FPW4 b) => Mul(a, b);
```

- 源码位置: [FixedPointSimd.cs:269](../FixedPointSimd.cs)
- 返回值: `[FPW4](FPW4.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `a` | in FPW4 | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `b)` | in FPW4 | `in` 参数，以只读引用方式传入以减少拷贝。 |

### 伪代码

1. 声明式成员，具体实现由调用方、接口实现或外部系统提供。

### 代码注解

- 保持源码顺序执行，对上下文状态产生影响。

## operator -

运算符 *: 调用 。 Operator * delegates to .

- 签名:

```csharp
public static FPW4 operator -(in FPW4 a) => Neg(a);
```

- 源码位置: [FixedPointSimd.cs:276](../FixedPointSimd.cs)
- 返回值: `[FPW4](FPW4.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `a)` | in FPW4 | `in` 参数，以只读引用方式传入以减少拷贝。 |

### 伪代码

1. 声明式成员，具体实现由调用方、接口实现或外部系统提供。

### 代码注解

- 保持源码顺序执行，对上下文状态产生影响。
