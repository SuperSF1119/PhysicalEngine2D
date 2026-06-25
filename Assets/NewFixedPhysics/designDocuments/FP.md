# FP

## 开头综述

- 类型: `struct`
- 命名空间: `CustomECS.Physics`
- 说明: Q31.32 定点数。内部为 64-bit signed long, 低 32 位为小数部分。 Precision: ~2.33×10⁻¹⁰。Burst 友好: 所有运算使用纯 long 算术。 Q31.32 fixed-point number. Internal representation is a signed 64-bit long, with the lower 32 bits as the fractional part.
- 源码位置:
  - [FixedPointMath.cs:32](../FixedPointMath.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `RawValue` | long | 数据成员，供类型方法读取或更新。 |
| `FRACTIONAL_PLACES` | int | Q31.32 原始 long 值 (低 32 位小数)。Raw Q31.32 value. |
| `ONE` | long | 小数位数 = 32。Number of fractional bits. |
| `MAX_VALUE` | long | 整数 1 的 raw 表示 = 2³². Raw value of integer 1. |
| `MIN_VALUE` | long | raw 最大值。Maximum raw value. |
| `NUM_BITS` | int | raw 最小值。Minimum raw value. |
| `PI` | long | 总位数 = 64。Total bits. |
| `PI_OVER_2` | long | π raw 值。Raw value of π ≈ 3.14159265. |
| `PI_TIMES_2` | long | π/2 raw 值。Raw value of π/2. |
| `LN2` | long | 2π raw 值。Raw value of 2π. |
| `E` | long | ln(2) raw 值。Raw value of ln(2) ≈ 0.693147. |
| `Zero` | FP | e raw 值。Raw value of e ≈ 2.71828. |
| `One` | FP | 零。Zero value. |
| `Pi` | FP | 一。Value of 1. |
| `PiOver2` | FP | π。Pi constant. |
| `PiTimes2` | FP | π/2。Pi over 2. |
| `MaxValue` | FP | 2π。Two pi. |
| `MinValue` | FP | 最大正值。Maximum positive value. |
| `Epsilon` | FP | 最小负值。Minimum negative value. |
| `EN1` | FP | 精度阈值 ≈ 1×10⁻⁸。Small epsilon for comparisons. |
| `EN2` | FP | 0.1。One tenth. |
| `EN3` | FP | 0.01。One hundredth. |
| `EN4` | FP | 0.001。One thousandth. |
| `EN5` | FP | 0.0001。 |
| `EN6` | FP | 0.00001。 |
| `EN7` | FP | 0.000001。 |
| `EN8` | FP | 0.0000001。 |
| `Deg2Rad` | FP | 0.00000001。 |
| `Rad2Deg` | FP | 度→弧度转换因子 (π/180)。Degrees to radians. |
| `e` | FP | 弧度→度转换因子 (180/π)。Radians to degrees. |
| `Ln2` | FP | e 常量。Euler's number. |
| `Half` | FP | ln(2) 常量。Natural log of 2. |
| `Quarter` | FP | 0.5 = 1/2。Raw = 1L &lt;&lt; 31。Half. |
| `Sqrt2` | FP | 0.25 = 1/4。Raw = 1L &lt;&lt; 30。Quarter. |
| `Atan028` | FP | √2 ≈ 1.41421356237。Raw = 6074001000。Square root of 2. |
| `AsFloat` | float | 数据成员，供类型方法读取或更新。 |
| `AsInt` | int | 转为 float (有精度损失)。Convert to float (lossy). |
| `AsLong` | long | 截断为 int (丢弃小数)。Truncate to int. |
| `AsDouble` | double | 截断为 long。Truncate to long. |
| `AsDecimal` | decimal | 转为 double (有精度损失)。Convert to double (lossy). |

### 方法参数总览

| 方法 | 参数 | 类型 | 注解 |
|---|---|---|---|
| [FP](#fp) | `rawValue` | long | 调用方传入的业务参数。 |
| [FP](#fp) | `value` | int | 调用方传入的业务参数。 |
| [FromRaw](#fromraw) | `rawValue)` | long | 调用方传入的业务参数。 |
| [FromFloat](#fromfloat) | `value)` | float | 调用方传入的业务参数。 |
| [operator +](#operator) | `x` | FP | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [operator +](#operator) | `y)` | FP | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [operator -](#operator) | `x` | FP | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [operator -](#operator) | `y)` | FP | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [operator *](#operator) | `x` | FP | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [operator *](#operator) | `y` | FP | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [operator /](#operator) | `x` | FP | 调用方传入的业务参数。 |
| [operator /](#operator) | `y` | FP | 调用方传入的业务参数。 |
| [operator %](#operator) | `x` | FP | 调用方传入的业务参数。 |
| [operator %](#operator) | `y)` | FP | 调用方传入的业务参数。 |
| [operator -](#operator) | `x)` | FP | 调用方传入的业务参数。 |
| [operator ==](#operator) | `x` | FP | 调用方传入的业务参数。 |
| [operator ==](#operator) | `y` | FP | 调用方传入的业务参数。 |
| [operator !=](#operator) | `x` | FP | 调用方传入的业务参数。 |
| [operator !=](#operator) | `y` | FP | 调用方传入的业务参数。 |
| [operator >](#operator) | `x` | FP | 调用方传入的业务参数。 |
| [operator >](#operator) | `y` | FP | 调用方传入的业务参数。 |
| [operator <](#operator) | `x` | FP | 调用方传入的业务参数。 |
| [operator <](#operator) | `y` | FP | 调用方传入的业务参数。 |
| [operator >=](#operator) | `x` | FP | 调用方传入的业务参数。 |
| [operator >=](#operator) | `y` | FP | 调用方传入的业务参数。 |
| [operator <=](#operator) | `x` | FP | 调用方传入的业务参数。 |
| [operator <=](#operator) | `y` | FP | 调用方传入的业务参数。 |
| [operator FP](#operator-fp) | `value)` | int | 调用方传入的业务参数。 |
| [operator FP](#operator-fp) | `value)` | long | 调用方传入的业务参数。 |
| [operator FP](#operator-fp) | `value)` | decimal | 调用方传入的业务参数。 |
| [operator float](#operator-float) | `value)` | FP | 调用方传入的业务参数。 |
| [operator FP](#operator-fp) | `value)` | float | 调用方传入的业务参数。 |
| [operator double](#operator-double) | `value)` | FP | 调用方传入的业务参数。 |
| [operator FP](#operator-fp) | `value)` | double | 调用方传入的业务参数。 |
| [operator long](#operator-long) | `value` | FP | 调用方传入的业务参数。 |
| [Sign](#sign) | `value` | FP | 调用方传入的业务参数。 |
| [Max](#max) | `a` | FP | 调用方传入的业务参数。 |
| [Max](#max) | `b` | FP | 调用方传入的业务参数。 |
| [Min](#min) | `a` | FP | 调用方传入的业务参数。 |
| [Min](#min) | `b` | FP | 调用方传入的业务参数。 |
| [Abs](#abs) | `value` | FP | 调用方传入的业务参数。 |
| [FastAbs](#fastabs) | `value` | FP | 调用方传入的业务参数。 |
| [Floor](#floor) | `value)` | FP | 调用方传入的业务参数。 |
| [Ceiling](#ceiling) | `value` | FP | 调用方传入的业务参数。 |
| [Round](#round) | `value` | FP | 调用方传入的业务参数。 |
| [FastMul](#fastmul) | `x` | FP | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [FastMul](#fastmul) | `y` | FP | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [FastSub](#fastsub) | `x` | FP | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [FastSub](#fastsub) | `y` | FP | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [Sqrt](#sqrt) | `x` | FP | 调用方传入的业务参数。 |
| [Sin](#sin) | `x` | FP | 调用方传入的业务参数。 |
| [Cos](#cos) | `x)` | FP | 调用方传入的业务参数。 |
| [Atan](#atan) | `z` | FP | 调用方传入的业务参数。 |
| [Atan2](#atan2) | `y` | FP | 调用方传入的业务参数。 |
| [Atan2](#atan2) | `x` | FP | 调用方传入的业务参数。 |
| [SinPoly](#sinpoly) | `x` | FP | 调用方传入的业务参数。 |
| [CountLeadingZeroes](#countleadingzeroes) | `x` | ulong | 调用方传入的业务参数。 |
| [Equals](#equals) | `other` | FP | 调用方传入的业务参数。 |
| [CompareTo](#compareto) | `other)` | FP | 调用方传入的业务参数。 |
| [Equals](#equals) | `obj` | object | 调用方传入的业务参数。 |
| [GetHashCode](#gethashcode) | `)` | (unknown) | 调用方传入的业务参数。 |
| [ToString](#tostring) | `)` | (unknown) | 调用方传入的业务参数。 |

### 内部引用

未检测到与其他 NewFixedPhysics 类型的直接引用。

## FP

Atan 近似系数 0.28。Raw = floor(0.28 × 2³²) = 1202590843。

- 签名:

```csharp
internal FP(long rawValue)
```

- 源码位置: [FixedPointMath.cs:112](../FixedPointMath.cs)
- 返回值: 构造函数，返回新建对象或完成实例初始化。

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `rawValue` | long | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `RawValue`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。

## FP

从 raw long 值直接构造 (内部使用)。 Internal: construct from raw Q31.32 long.

- 签名:

```csharp
public FP(int value)
```

- 源码位置: [FixedPointMath.cs:120](../FixedPointMath.cs)
- 返回值: 构造函数，返回新建对象或完成实例初始化。

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `value` | int | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `RawValue`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。

## FromRaw

从整数构造 (左移 32 位)。 Construct from integer, shifted left by 32 bits.

- 签名:

```csharp
public static FP FromRaw(long rawValue) => new FP(rawValue);
```

- 源码位置: [FixedPointMath.cs:126](../FixedPointMath.cs)
- 返回值: `[FP](FP.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `rawValue)` | long | 调用方传入的业务参数。 |

### 伪代码

1. 声明式成员，具体实现由调用方、接口实现或外部系统提供。

### 代码注解

- 保持源码顺序执行，对上下文状态产生影响。

## FromFloat

从 raw long 值创建 FP 实例。 Create FP from raw Q31.32 long value.

- 签名:

```csharp
public static FP FromFloat(float value) => new FP((long)((double)value * ONE));
```

- 源码位置: [FixedPointMath.cs:133](../FixedPointMath.cs)
- 返回值: `[FP](FP.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `value)` | float | 调用方传入的业务参数。 |

### 伪代码

1. 声明式成员，具体实现由调用方、接口实现或外部系统提供。

### 代码注解

- 保持源码顺序执行，对上下文状态产生影响。

## operator +

转为 decimal。Convert to decimal.

- 签名:

```csharp
public static FP operator +(in FP x, in FP y) => new FP(x.RawValue + y.RawValue);
```

- 源码位置: [FixedPointMath.cs:149](../FixedPointMath.cs)
- 返回值: `[FP](FP.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `x` | in FP | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `y)` | in FP | `in` 参数，以只读引用方式传入以减少拷贝。 |

### 伪代码

1. 声明式成员，具体实现由调用方、接口实现或外部系统提供。

### 代码注解

- 保持源码顺序执行，对上下文状态产生影响。

## operator -

加法 (无溢出检查)。Addition without overflow check.

- 签名:

```csharp
public static FP operator -(in FP x, in FP y) => new FP(x.RawValue - y.RawValue);
```

- 源码位置: [FixedPointMath.cs:155](../FixedPointMath.cs)
- 返回值: `[FP](FP.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `x` | in FP | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `y)` | in FP | `in` 参数，以只读引用方式传入以减少拷贝。 |

### 伪代码

1. 声明式成员，具体实现由调用方、接口实现或外部系统提供。

### 代码注解

- 保持源码顺序执行，对上下文状态产生影响。

## operator *

减法 (无溢出检查)。Subtraction without overflow check.

- 签名:

```csharp
public static FP operator *(in FP x, in FP y)
```

- 源码位置: [FixedPointMath.cs:159](../FixedPointMath.cs)
- 返回值: `[FP](FP.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `x` | in FP | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `y` | in FP | `in` 参数，以只读引用方式传入以减少拷贝。 |

### 伪代码

1. 更新 `var xl`.
2. 更新 `var yl`.
3. 更新 `var xlo`.
4. 更新 `var xhi`.
5. 更新 `var ylo`.
6. 更新 `var yhi`.
7. 更新 `var lolo`.
8. 更新 `var lohi`.
9. 更新 `var hilo`.
10. 更新 `var hihi`.
11. 返回 `new FP((long)(lolo >> FRACTIONAL_PLACES) + lohi + hilo + (hihi << FRACTIONAL_PLACES))`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

## operator /

- 签名:

```csharp
public static FP operator /(FP x, FP y)
```

- 源码位置: [FixedPointMath.cs:182](../FixedPointMath.cs)
- 返回值: `[FP](FP.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `x` | FP | 调用方传入的业务参数。 |
| `y` | FP | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `var xl`.
2. 更新 `var yl`.
3. 如果满足 `yl == 0) return new FP(xl >= 0 ? MAX_VALUE : MIN_VALUE`，进入条件分支。
4. 更新 `var remainder`.
5. 更新 `var divider`.
6. 更新 `var quotient`.
7. 更新 `var bitPos`.
8. 循环处理 `while ((divider & 0xF) == 0 && bitPos >= 4)`.
9. 更新 `divider >>`.
10. 更新 `bitPos -`.
11. 循环处理 `while (remainder != 0 && bitPos >= 0)`.
12. 更新 `int shift`.
13. 如果满足 `shift > bitPos`，进入条件分支。
14. 更新 `remainder <<`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

## operator %

- 签名:

```csharp
public static FP operator %(FP x, FP y) => new FP(x.RawValue == MIN_VALUE & y.RawValue == -1 ? 0 : x.RawValue % y.RawValue);
```

- 源码位置: [FixedPointMath.cs:232](../FixedPointMath.cs)
- 返回值: `[FP](FP.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `x` | FP | 调用方传入的业务参数。 |
| `y)` | FP | 调用方传入的业务参数。 |

### 伪代码

1. 声明式成员，具体实现由调用方、接口实现或外部系统提供。

### 代码注解

- 保持源码顺序执行，对上下文状态产生影响。

## operator -

- 签名:

```csharp
public static FP operator -(FP x) => x.RawValue == MIN_VALUE ? MaxValue : new FP(-x.RawValue);
```

- 源码位置: [FixedPointMath.cs:237](../FixedPointMath.cs)
- 返回值: `[FP](FP.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `x)` | FP | 调用方传入的业务参数。 |

### 伪代码

1. 声明式成员，具体实现由调用方、接口实现或外部系统提供。

### 代码注解

- 保持源码顺序执行，对上下文状态产生影响。

## operator ==

- 签名:

```csharp
public static bool operator ==(FP x, FP y) => x.RawValue == y.RawValue;
```

- 源码位置: [FixedPointMath.cs:242](../FixedPointMath.cs)
- 返回值: `bool`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `x` | FP | 调用方传入的业务参数。 |
| `y` | FP | 调用方传入的业务参数。 |

### 伪代码

1. 声明式成员，具体实现由调用方、接口实现或外部系统提供。

### 代码注解

- 保持源码顺序执行，对上下文状态产生影响。

## operator !=

相等比较。Equality.

- 签名:

```csharp
public static bool operator !=(FP x, FP y) => x.RawValue != y.RawValue;
```

- 源码位置: [FixedPointMath.cs:248](../FixedPointMath.cs)
- 返回值: `bool`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `x` | FP | 调用方传入的业务参数。 |
| `y` | FP | 调用方传入的业务参数。 |

### 伪代码

1. 声明式成员，具体实现由调用方、接口实现或外部系统提供。

### 代码注解

- 保持源码顺序执行，对上下文状态产生影响。

## operator >

不等比较。Inequality.

- 签名:

```csharp
public static bool operator >(FP x, FP y) => x.RawValue > y.RawValue;
```

- 源码位置: [FixedPointMath.cs:251](../FixedPointMath.cs)
- 返回值: `bool`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `x` | FP | 调用方传入的业务参数。 |
| `y` | FP | 调用方传入的业务参数。 |

### 伪代码

1. 声明式成员，具体实现由调用方、接口实现或外部系统提供。

### 代码注解

- 保持源码顺序执行，对上下文状态产生影响。

## operator <

大于比较。Greater than.

- 签名:

```csharp
public static bool operator <(FP x, FP y) => x.RawValue < y.RawValue;
```

- 源码位置: [FixedPointMath.cs:254](../FixedPointMath.cs)
- 返回值: `bool`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `x` | FP | 调用方传入的业务参数。 |
| `y` | FP | 调用方传入的业务参数。 |

### 伪代码

1. 声明式成员，具体实现由调用方、接口实现或外部系统提供。

### 代码注解

- 保持源码顺序执行，对上下文状态产生影响。

## operator >=

小于比较。Less than.

- 签名:

```csharp
public static bool operator >=(FP x, FP y) => x.RawValue >= y.RawValue;
```

- 源码位置: [FixedPointMath.cs:257](../FixedPointMath.cs)
- 返回值: `bool`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `x` | FP | 调用方传入的业务参数。 |
| `y` | FP | 调用方传入的业务参数。 |

### 伪代码

1. 声明式成员，具体实现由调用方、接口实现或外部系统提供。

### 代码注解

- 保持源码顺序执行，对上下文状态产生影响。

## operator <=

大于等于。Greater or equal.

- 签名:

```csharp
public static bool operator <=(FP x, FP y) => x.RawValue <= y.RawValue;
```

- 源码位置: [FixedPointMath.cs:260](../FixedPointMath.cs)
- 返回值: `bool`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `x` | FP | 调用方传入的业务参数。 |
| `y` | FP | 调用方传入的业务参数。 |

### 伪代码

1. 声明式成员，具体实现由调用方、接口实现或外部系统提供。

### 代码注解

- 保持源码顺序执行，对上下文状态产生影响。

## operator FP

小于等于。Less or equal.

- 签名:

```csharp
public static implicit operator FP(int value) => new FP((long)value * ONE);
```

- 源码位置: [FixedPointMath.cs:263](../FixedPointMath.cs)
- 返回值: `implicit`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `value)` | int | 调用方传入的业务参数。 |

### 伪代码

1. 声明式成员，具体实现由调用方、接口实现或外部系统提供。

### 代码注解

- 保持源码顺序执行，对上下文状态产生影响。

## operator FP

int → FP 隐式转换。Implicit int to FP.

- 签名:

```csharp
public static implicit operator FP(long value) => new FP(value * ONE);
```

- 源码位置: [FixedPointMath.cs:269](../FixedPointMath.cs)
- 返回值: `implicit`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `value)` | long | 调用方传入的业务参数。 |

### 伪代码

1. 声明式成员，具体实现由调用方、接口实现或外部系统提供。

### 代码注解

- 保持源码顺序执行，对上下文状态产生影响。

## operator FP

long → FP 隐式转换。Implicit long to FP.

- 签名:

```csharp
public static implicit operator FP(decimal value) => new FP((long)((double)value * ONE));
```

- 源码位置: [FixedPointMath.cs:273](../FixedPointMath.cs)
- 返回值: `implicit`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `value)` | decimal | 调用方传入的业务参数。 |

### 伪代码

1. 声明式成员，具体实现由调用方、接口实现或外部系统提供。

### 代码注解

- 保持源码顺序执行，对上下文状态产生影响。

## operator float

decimal → FP 隐式转换。Implicit decimal to FP.

- 签名:

```csharp
public static explicit operator float(FP value) => (float)value.RawValue / ONE;
```

- 源码位置: [FixedPointMath.cs:277](../FixedPointMath.cs)
- 返回值: `explicit`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `value)` | FP | 调用方传入的业务参数。 |

### 伪代码

1. 声明式成员，具体实现由调用方、接口实现或外部系统提供。

### 代码注解

- 保持源码顺序执行，对上下文状态产生影响。

## operator FP

FP → float 显式转换 (有精度损失)。Explicit FP to float.

- 签名:

```csharp
public static explicit operator FP(float value) => new FP((long)(value * ONE));
```

- 源码位置: [FixedPointMath.cs:281](../FixedPointMath.cs)
- 返回值: `explicit`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `value)` | float | 调用方传入的业务参数。 |

### 伪代码

1. 声明式成员，具体实现由调用方、接口实现或外部系统提供。

### 代码注解

- 保持源码顺序执行，对上下文状态产生影响。

## operator double

float → FP 显式转换。Explicit float to FP.

- 签名:

```csharp
public static explicit operator double(FP value) => (double)value.RawValue / ONE;
```

- 源码位置: [FixedPointMath.cs:285](../FixedPointMath.cs)
- 返回值: `explicit`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `value)` | FP | 调用方传入的业务参数。 |

### 伪代码

1. 声明式成员，具体实现由调用方、接口实现或外部系统提供。

### 代码注解

- 保持源码顺序执行，对上下文状态产生影响。

## operator FP

FP → double 显式转换。Explicit FP to double.

- 签名:

```csharp
public static explicit operator FP(double value) => new FP((long)(value * ONE));
```

- 源码位置: [FixedPointMath.cs:289](../FixedPointMath.cs)
- 返回值: `explicit`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `value)` | double | 调用方传入的业务参数。 |

### 伪代码

1. 声明式成员，具体实现由调用方、接口实现或外部系统提供。

### 代码注解

- 保持源码顺序执行，对上下文状态产生影响。

## operator long

double → FP 显式转换。Explicit double to FP.

- 签名:

```csharp
public static explicit operator long(FP value) => value.RawValue >> FRACTIONAL_PLACES;
```

- 源码位置: [FixedPointMath.cs:293](../FixedPointMath.cs)
- 返回值: `explicit`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `value` | FP | 调用方传入的业务参数。 |

### 伪代码

1. 声明式成员，具体实现由调用方、接口实现或外部系统提供。

### 代码注解

- 保持源码顺序执行，对上下文状态产生影响。

## Sign

FP → long 显式截断。Explicit truncation to long.

- 签名:

```csharp
public static int Sign(FP value) => value.RawValue < 0 ? -1 : value.RawValue > 0 ? 1 : 0;
```

- 源码位置: [FixedPointMath.cs:297](../FixedPointMath.cs)
- 返回值: `int`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `value` | FP | 调用方传入的业务参数。 |

### 伪代码

1. 声明式成员，具体实现由调用方、接口实现或外部系统提供。

### 代码注解

- 保持源码顺序执行，对上下文状态产生影响。

## Max

- 签名:

```csharp
public static FP Max(FP a, FP b) => a.RawValue > b.RawValue ? a : b;
```

- 源码位置: [FixedPointMath.cs:307](../FixedPointMath.cs)
- 返回值: `[FP](FP.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `a` | FP | 调用方传入的业务参数。 |
| `b` | FP | 调用方传入的业务参数。 |

### 伪代码

1. 声明式成员，具体实现由调用方、接口实现或外部系统提供。

### 代码注解

- 保持源码顺序执行，对上下文状态产生影响。

## Min

取两者较大值。 Returns the larger of two values.

- 签名:

```csharp
public static FP Min(FP a, FP b) => a.RawValue < b.RawValue ? a : b;
```

- 源码位置: [FixedPointMath.cs:314](../FixedPointMath.cs)
- 返回值: `[FP](FP.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `a` | FP | 调用方传入的业务参数。 |
| `b` | FP | 调用方传入的业务参数。 |

### 伪代码

1. 声明式成员，具体实现由调用方、接口实现或外部系统提供。

### 代码注解

- 保持源码顺序执行，对上下文状态产生影响。

## Abs

取两者较小值。 Returns the smaller of two values.

- 签名:

```csharp
public static FP Abs(FP value)
```

- 源码位置: [FixedPointMath.cs:321](../FixedPointMath.cs)
- 返回值: `[FP](FP.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `value` | FP | 调用方传入的业务参数。 |

### 伪代码

1. 如果满足 `value.RawValue == MIN_VALUE`，进入条件分支。
2. 更新 `var mask`.
3. 返回 `new FP((value.RawValue + mask) ^ mask)`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

## FastAbs

- 签名:

```csharp
public static FP FastAbs(FP value)
```

- 源码位置: [FixedPointMath.cs:333](../FixedPointMath.cs)
- 返回值: `[FP](FP.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `value` | FP | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `var mask`.
2. 返回 `new FP((value.RawValue + mask) ^ mask)`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

## Floor

- 签名:

```csharp
public static FP Floor(FP value) => new FP((long)((ulong)value.RawValue & 0xFFFFFFFF00000000));
```

- 源码位置: [FixedPointMath.cs:344](../FixedPointMath.cs)
- 返回值: `[FP](FP.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `value)` | FP | 调用方传入的业务参数。 |

### 伪代码

1. 声明式成员，具体实现由调用方、接口实现或外部系统提供。

### 代码注解

- 保持源码顺序执行，对上下文状态产生影响。

## Ceiling

- 签名:

```csharp
public static FP Ceiling(FP value)
```

- 源码位置: [FixedPointMath.cs:352](../FixedPointMath.cs)
- 返回值: `[FP](FP.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `value` | FP | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `bool hasFrac`.
2. 返回 `hasFrac ? Floor(value) + One : value`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

## Round

- 签名:

```csharp
public static FP Round(FP value)
```

- 源码位置: [FixedPointMath.cs:363](../FixedPointMath.cs)
- 返回值: `[FP](FP.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `value` | FP | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `var frac`.
2. 更新 `var intPart`.
3. 如果满足 `frac < 0x80000000`，进入条件分支。
4. 如果满足 `frac > 0x80000000`，进入条件分支。
5. 返回 `(intPart.RawValue & ONE) == 0 ? intPart : intPart + One`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

## FastMul

- 签名:

```csharp
public static FP FastMul(in FP x, in FP y) => x * y;
```

- 源码位置: [FixedPointMath.cs:377](../FixedPointMath.cs)
- 返回值: `[FP](FP.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `x` | in FP | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `y` | in FP | `in` 参数，以只读引用方式传入以减少拷贝。 |

### 伪代码

1. 声明式成员，具体实现由调用方、接口实现或外部系统提供。

### 代码注解

- 保持源码顺序执行，对上下文状态产生影响。

## FastSub

快速乘法 (等同 operator*, 兼容老接口)。 Fast multiply (same as operator*, kept for API compatibility).

- 签名:

```csharp
public static FP FastSub(in FP x, in FP y) => x - y;
```

- 源码位置: [FixedPointMath.cs:384](../FixedPointMath.cs)
- 返回值: `[FP](FP.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `x` | in FP | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `y` | in FP | `in` 参数，以只读引用方式传入以减少拷贝。 |

### 伪代码

1. 声明式成员，具体实现由调用方、接口实现或外部系统提供。

### 代码注解

- 保持源码顺序执行，对上下文状态产生影响。

## Sqrt

快速减法 (等同 operator-, 兼容老接口)。 Fast subtract (same as operator-, kept for API compatibility).

- 签名:

```csharp
public static FP Sqrt(FP x)
```

- 源码位置: [FixedPointMath.cs:391](../FixedPointMath.cs)
- 返回值: `[FP](FP.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `x` | FP | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `var xl`.
2. 如果满足 `xl < 0`，进入条件分支。
3. 更新 `var num`.
4. 更新 `var result`.
5. 更新 `var bit`.
6. 循环处理 `while (bit > num) bit >>= 2;`.
7. 循环处理 `for (var i = 0; i < 2; ++i)`.
8. 循环处理 `while (bit != 0)`.
9. 如果满足 `num >= result + bit`，进入条件分支。
10. 更新 `num -`.
11. 更新 `result`.
12. 执行 `else`.
13. 更新 `result >>`.
14. 更新 `bit >>`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

## Sin

- 签名:

```csharp
public static FP Sin(FP x)
```

- 源码位置: [FixedPointMath.cs:445](../FixedPointMath.cs)
- 返回值: `[FP](FP.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `x` | FP | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `long raw`.
2. 如果满足 `raw < 0`，进入条件分支。
3. 更新 `bool negate`.
4. 如果满足 `negate`，进入条件分支。
5. 如果满足 `raw > PI_OVER_2`，进入条件分支。
6. 返回 `negate ? -SinPoly(new FP(raw)) : SinPoly(new FP(raw))`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

## Cos

- 签名:

```csharp
public static FP Cos(FP x) => Sin(new FP(x.RawValue + PI_OVER_2));
```

- 源码位置: [FixedPointMath.cs:462](../FixedPointMath.cs)
- 返回值: `[FP](FP.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `x)` | FP | 调用方传入的业务参数。 |

### 伪代码

1. 声明式成员，具体实现由调用方、接口实现或外部系统提供。

### 代码注解

- 保持源码顺序执行，对上下文状态产生影响。

## Atan

余弦函数: cos(x) = sin(x + π/2)。 Cosine via sin(x + π/2).

- 签名:

```csharp
public static FP Atan(FP z)
```

- 源码位置: [FixedPointMath.cs:469](../FixedPointMath.cs)
- 返回值: `[FP](FP.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `z` | FP | 调用方传入的业务参数。 |

### 伪代码

1. 如果满足 `z.RawValue == 0`，进入条件分支。
2. 更新 `bool neg`.
3. 如果满足 `neg`，进入条件分支。
4. 更新 `bool invert`.
5. 如果满足 `invert`，进入条件分支。
6. 更新 `FP result`.
7. 更新 `FP term`.
8. 更新 `FP zSq`.
9. 更新 `FP zSq2`.
10. 更新 `FP zSqPlusOne`.
11. 更新 `FP zSq12`.
12. 更新 `FP dividend`.
13. 更新 `FP divisor`.
14. 循环处理 `for (int i = 2; i < 30; ++i)`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

## Atan2

- 签名:

```csharp
public static FP Atan2(FP y, FP x)
```

- 源码位置: [FixedPointMath.cs:508](../FixedPointMath.cs)
- 返回值: `[FP](FP.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `y` | FP | 调用方传入的业务参数。 |
| `x` | FP | 调用方传入的业务参数。 |

### 伪代码

1. 如果满足 `x.RawValue == 0`，进入条件分支。
2. 如果满足 `y.RawValue > 0`，进入条件分支。
3. 如果满足 `y.RawValue == 0`，进入条件分支。
4. 返回 `-PiOver2`.
5. 执行 `FP atan;`.
6. 更新 `var z`.
7. 如果满足 `Abs(z) < One`，进入条件分支。
8. 更新 `atan`.
9. 如果满足 `x.RawValue < 0`，进入条件分支。
10. 返回 `y.RawValue < 0 ? atan - Pi : atan + Pi`.
11. 执行 `else`.
12. 更新 `atan`.
13. 如果满足 `y.RawValue < 0`，进入条件分支。
14. 返回 `atan`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

## SinPoly

- 签名:

```csharp
static FP SinPoly(FP x)
```

- 源码位置: [FixedPointMath.cs:538](../FixedPointMath.cs)
- 返回值: `[FP](FP.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `x` | FP | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `FP x2`.
2. 更新 `FP r`.
3. 更新 `r`.
4. 更新 `r`.
5. 更新 `r`.
6. 更新 `r`.
7. 更新 `r`.
8. 返回 `x * r`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

## CountLeadingZeroes

- 签名:

```csharp
static int CountLeadingZeroes(ulong x)
```

- 源码位置: [FixedPointMath.cs:558](../FixedPointMath.cs)
- 返回值: `int`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `x` | ulong | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `int result`.
2. 循环处理 `while ((x & 0xF000000000000000) == 0) { result += 4; x <<= 4; }`.
3. 循环处理 `while ((x & 0x8000000000000000) == 0) { result += 1; x <<= 1; }`.
4. 返回 `result`.

### 代码注解

- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

## Equals

- 签名:

```csharp
public bool Equals(FP other) => RawValue == other.RawValue;
```

- 源码位置: [FixedPointMath.cs:571](../FixedPointMath.cs)
- 返回值: `bool`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `other` | FP | 调用方传入的业务参数。 |

### 伪代码

1. 声明式成员，具体实现由调用方、接口实现或外部系统提供。

### 代码注解

- 保持源码顺序执行，对上下文状态产生影响。

## CompareTo

值相等判定。Check value equality.

- 签名:

```csharp
public int CompareTo(FP other) => RawValue.CompareTo(other.RawValue);
```

- 源码位置: [FixedPointMath.cs:577](../FixedPointMath.cs)
- 返回值: `int`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `other)` | FP | 调用方传入的业务参数。 |

### 伪代码

1. 声明式成员，具体实现由调用方、接口实现或外部系统提供。

### 代码注解

- 保持源码顺序执行，对上下文状态产生影响。

## Equals

比较排序。Compare for ordering.

- 签名:

```csharp
public override bool Equals(object obj) => obj is FP fp && fp.RawValue == RawValue;
```

- 源码位置: [FixedPointMath.cs:581](../FixedPointMath.cs)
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
public override int GetHashCode() => RawValue.GetHashCode();
```

- 源码位置: [FixedPointMath.cs:584](../FixedPointMath.cs)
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
public override string ToString() => ((decimal)RawValue / ONE).ToString("0.##########");
```

- 源码位置: [FixedPointMath.cs:587](../FixedPointMath.cs)
- 返回值: `string`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `)` | (unknown) | 调用方传入的业务参数。 |

### 伪代码

1. 声明式成员，具体实现由调用方、接口实现或外部系统提供。

### 代码注解

- 保持源码顺序执行，对上下文状态产生影响。
