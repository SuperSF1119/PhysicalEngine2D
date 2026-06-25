# FVec2W4

## 开头综述

- 类型: `struct`
- 命名空间: `CustomECS.Physics`
- 说明: 四路二维向量 (SoA: X/Y 各为一条 )。 4-wide 2D vector: separate  for X and Y (SoA).
- 源码位置:
  - [FixedPointSimd.cs:290](../FixedPointSimd.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `X` | [FPW4](FPW4.md) | 数据成员，供类型方法读取或更新。 |
| `Y` | [FPW4](FPW4.md) | 数据成员，供类型方法读取或更新。 |
| `Zero` | FVec2W4 | 静态缓存或全局共享数据。 |

### 方法参数总览

| 方法 | 参数 | 类型 | 注解 |
|---|---|---|---|
| [FVec2W4](#fvec2w4) | `x` | [FPW4](FPW4.md) | 调用方传入的业务参数。 |
| [FVec2W4](#fvec2w4) | `y` | [FPW4](FPW4.md) | 调用方传入的业务参数。 |
| [Add](#add) | `a` | FVec2W4 | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [Add](#add) | `b` | FVec2W4 | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [Sub](#sub) | `a` | FVec2W4 | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [Sub](#sub) | `b` | FVec2W4 | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [MulSV](#mulsv) | `s` | [FPW4](FPW4.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [MulSV](#mulsv) | `a` | FVec2W4 | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [MulAdd](#muladd) | `a` | FVec2W4 | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [MulAdd](#muladd) | `s` | [FPW4](FPW4.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [MulAdd](#muladd) | `b` | FVec2W4 | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [MulSub](#mulsub) | `a` | FVec2W4 | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [MulSub](#mulsub) | `s` | [FPW4](FPW4.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [MulSub](#mulsub) | `b` | FVec2W4 | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [Dot](#dot) | `a` | FVec2W4 | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [Dot](#dot) | `b` | FVec2W4 | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [Cross](#cross) | `a` | FVec2W4 | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [Cross](#cross) | `b` | FVec2W4 | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [CrossSV](#crosssv) | `s` | [FPW4](FPW4.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [CrossSV](#crosssv) | `v` | FVec2W4 | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [CrossVS](#crossvs) | `v` | FVec2W4 | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [CrossVS](#crossvs) | `s` | [FPW4](FPW4.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [operator +](#operator) | `a` | FVec2W4 | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [operator +](#operator) | `b)` | FVec2W4 | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [operator -](#operator) | `a` | FVec2W4 | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [operator -](#operator) | `b)` | FVec2W4 | `in` 参数，以只读引用方式传入以减少拷贝。 |

### 内部引用

[FPW4](FPW4.md)

## FVec2W4

- 签名:

```csharp
public FVec2W4(FPW4 x, FPW4 y)
```

- 源码位置: [FixedPointSimd.cs:294](../FixedPointSimd.cs)
- 返回值: 构造函数，返回新建对象或完成实例初始化。

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `x` | [FPW4](FPW4.md) | 调用方传入的业务参数。 |
| `y` | [FPW4](FPW4.md) | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `X`.
2. 更新 `Y`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。

### 关联类型

[FPW4](FPW4.md)

## Add

全零向量 (X/Y 均为 `Zero`)。 Zero 4-wide vector.

- 签名:

```csharp
public static FVec2W4 Add(in FVec2W4 a, in FVec2W4 b)
```

- 源码位置: [FixedPointSimd.cs:311](../FixedPointSimd.cs)
- 返回值: `[FVec2W4](FVec2W4.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `a` | in FVec2W4 | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `b` | in FVec2W4 | `in` 参数，以只读引用方式传入以减少拷贝。 |

### 伪代码

1. 返回 `new FVec2W4(FPW4.Add(a.X, b.X), FPW4.Add(a.Y, b.Y))`.

### 代码注解

- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[FPW4](FPW4.md)

## Sub

- 签名:

```csharp
public static FVec2W4 Sub(in FVec2W4 a, in FVec2W4 b)
```

- 源码位置: [FixedPointSimd.cs:321](../FixedPointSimd.cs)
- 返回值: `[FVec2W4](FVec2W4.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `a` | in FVec2W4 | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `b` | in FVec2W4 | `in` 参数，以只读引用方式传入以减少拷贝。 |

### 伪代码

1. 返回 `new FVec2W4(FPW4.Sub(a.X, b.X), FPW4.Sub(a.Y, b.Y))`.

### 代码注解

- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[FPW4](FPW4.md)

## MulSV

- 签名:

```csharp
public static FVec2W4 MulSV(in FPW4 s, in FVec2W4 a)
```

- 源码位置: [FixedPointSimd.cs:331](../FixedPointSimd.cs)
- 返回值: `[FVec2W4](FVec2W4.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `s` | in [FPW4](FPW4.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `a` | in FVec2W4 | `in` 参数，以只读引用方式传入以减少拷贝。 |

### 伪代码

1. 返回 `new FVec2W4(FPW4.Mul(s, a.X), FPW4.Mul(s, a.Y))`.

### 代码注解

- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[FPW4](FPW4.md)

## MulAdd

- 签名:

```csharp
public static FVec2W4 MulAdd(in FVec2W4 a, in FPW4 s, in FVec2W4 b)
```

- 源码位置: [FixedPointSimd.cs:341](../FixedPointSimd.cs)
- 返回值: `[FVec2W4](FVec2W4.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `a` | in FVec2W4 | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `s` | in [FPW4](FPW4.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `b` | in FVec2W4 | `in` 参数，以只读引用方式传入以减少拷贝。 |

### 伪代码

1. 返回 `new FVec2W4(`.
2. 调用 `FPW4.Add(...)`.
3. 调用 `FPW4.Add(...)`.

### 代码注解

- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[FPW4](FPW4.md)

## MulSub

- 签名:

```csharp
public static FVec2W4 MulSub(in FVec2W4 a, in FPW4 s, in FVec2W4 b)
```

- 源码位置: [FixedPointSimd.cs:353](../FixedPointSimd.cs)
- 返回值: `[FVec2W4](FVec2W4.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `a` | in FVec2W4 | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `s` | in [FPW4](FPW4.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `b` | in FVec2W4 | `in` 参数，以只读引用方式传入以减少拷贝。 |

### 伪代码

1. 返回 `new FVec2W4(`.
2. 调用 `FPW4.Sub(...)`.
3. 调用 `FPW4.Sub(...)`.

### 代码注解

- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[FPW4](FPW4.md)

## Dot

- 签名:

```csharp
public static FPW4 Dot(in FVec2W4 a, in FVec2W4 b)
```

- 源码位置: [FixedPointSimd.cs:365](../FixedPointSimd.cs)
- 返回值: `[FPW4](FPW4.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `a` | in FVec2W4 | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `b` | in FVec2W4 | `in` 参数，以只读引用方式传入以减少拷贝。 |

### 伪代码

1. 返回 `FPW4.Add(FPW4.Mul(a.X, b.X), FPW4.Mul(a.Y, b.Y))`.

### 代码注解

- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[FPW4](FPW4.md)

## Cross

- 签名:

```csharp
public static FPW4 Cross(in FVec2W4 a, in FVec2W4 b)
```

- 源码位置: [FixedPointSimd.cs:375](../FixedPointSimd.cs)
- 返回值: `[FPW4](FPW4.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `a` | in FVec2W4 | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `b` | in FVec2W4 | `in` 参数，以只读引用方式传入以减少拷贝。 |

### 伪代码

1. 返回 `FPW4.Sub(FPW4.Mul(a.X, b.Y), FPW4.Mul(a.Y, b.X))`.

### 代码注解

- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[FPW4](FPW4.md)

## CrossSV

- 签名:

```csharp
public static FVec2W4 CrossSV(in FPW4 s, in FVec2W4 v)
```

- 源码位置: [FixedPointSimd.cs:385](../FixedPointSimd.cs)
- 返回值: `[FVec2W4](FVec2W4.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `s` | in [FPW4](FPW4.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `v` | in FVec2W4 | `in` 参数，以只读引用方式传入以减少拷贝。 |

### 伪代码

1. 返回 `new FVec2W4(FPW4.Neg(FPW4.Mul(s, v.Y)), FPW4.Mul(s, v.X))`.

### 代码注解

- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[FPW4](FPW4.md)

## CrossVS

- 签名:

```csharp
public static FVec2W4 CrossVS(in FVec2W4 v, in FPW4 s)
```

- 源码位置: [FixedPointSimd.cs:395](../FixedPointSimd.cs)
- 返回值: `[FVec2W4](FVec2W4.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `v` | in FVec2W4 | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `s` | in [FPW4](FPW4.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |

### 伪代码

1. 返回 `new FVec2W4(FPW4.Mul(s, v.Y), FPW4.Neg(FPW4.Mul(s, v.X)))`.

### 代码注解

- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[FPW4](FPW4.md)

## operator +

- 签名:

```csharp
public static FVec2W4 operator +(in FVec2W4 a, in FVec2W4 b) => Add(a, b);
```

- 源码位置: [FixedPointSimd.cs:405](../FixedPointSimd.cs)
- 返回值: `[FVec2W4](FVec2W4.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `a` | in FVec2W4 | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `b)` | in FVec2W4 | `in` 参数，以只读引用方式传入以减少拷贝。 |

### 伪代码

1. 声明式成员，具体实现由调用方、接口实现或外部系统提供。

### 代码注解

- 保持源码顺序执行，对上下文状态产生影响。

## operator -

运算符 +: 。 Operator + delegates to .

- 签名:

```csharp
public static FVec2W4 operator -(in FVec2W4 a, in FVec2W4 b) => Sub(a, b);
```

- 源码位置: [FixedPointSimd.cs:412](../FixedPointSimd.cs)
- 返回值: `[FVec2W4](FVec2W4.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `a` | in FVec2W4 | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `b)` | in FVec2W4 | `in` 参数，以只读引用方式传入以减少拷贝。 |

### 伪代码

1. 声明式成员，具体实现由调用方、接口实现或外部系统提供。

### 代码注解

- 保持源码顺序执行，对上下文状态产生影响。
