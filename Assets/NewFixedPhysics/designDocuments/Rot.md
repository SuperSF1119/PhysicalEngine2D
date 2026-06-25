# Rot

## 开头综述

- 类型: `struct`
- 命名空间: `CustomECS.Physics`
- 说明: 定点数学工具静态类。[FP](FP.md) 方法的便捷封装。 Fixed-point math utility class. Convenience wrappers around [FP](FP.md) methods. 2D rotation represented by cosine/sine.
- 源码位置:
  - [FixedPointMath.cs:796](../FixedPointMath.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `C` | [FP](FP.md) | 数据成员，供类型方法读取或更新。 |
| `S` | [FP](FP.md) | 数据成员，供类型方法读取或更新。 |
| `Identity` | Rot | 静态缓存或全局共享数据。 |

### 方法参数总览

| 方法 | 参数 | 类型 | 注解 |
|---|---|---|---|
| [Rot](#rot) | `c` | [FP](FP.md) | 调用方传入的业务参数。 |
| [Rot](#rot) | `s` | [FP](FP.md) | 调用方传入的业务参数。 |
| [FromAngle](#fromangle) | `angle)` | [FP](FP.md) | 调用方传入的业务参数。 |
| [IsNormalized](#isnormalized) | 无 | 无 | 无 |
| [Equals](#equals) | `other` | Rot | 调用方传入的业务参数。 |
| [Equals](#equals) | `obj)` | object | 调用方传入的业务参数。 |
| [GetHashCode](#gethashcode) | `)` | (unknown) | 调用方传入的业务参数。 |

### 内部引用

[FP](FP.md)

## Rot

- 签名:

```csharp
public Rot(FP c, FP s)
```

- 源码位置: [FixedPointMath.cs:803](../FixedPointMath.cs)
- 返回值: 构造函数，返回新建对象或完成实例初始化。

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `c` | [FP](FP.md) | 调用方传入的业务参数。 |
| `s` | [FP](FP.md) | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `C`.
2. 更新 `S`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。

### 关联类型

[FP](FP.md)

## FromAngle

- 签名:

```csharp
public static Rot FromAngle(FP angle) => new Rot(FP.Cos(angle), FP.Sin(angle));
```

- 源码位置: [FixedPointMath.cs:810](../FixedPointMath.cs)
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

[FP](FP.md)

## IsNormalized

- 签名:

```csharp
public bool IsNormalized()
```

- 源码位置: [FixedPointMath.cs:813](../FixedPointMath.cs)
- 返回值: `bool`

### 入参

无

### 伪代码

1. 更新 `FP lenSq`.
2. 返回 `FP.Abs(lenSq - FP.One) <= FP.EN3`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[FP](FP.md)

## Equals

- 签名:

```csharp
public bool Equals(Rot other) => C == other.C && S == other.S;
```

- 源码位置: [FixedPointMath.cs:820](../FixedPointMath.cs)
- 返回值: `bool`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `other` | Rot | 调用方传入的业务参数。 |

### 伪代码

1. 声明式成员，具体实现由调用方、接口实现或外部系统提供。

### 代码注解

- 保持源码顺序执行，对上下文状态产生影响。

## Equals

- 签名:

```csharp
public override bool Equals(object obj) => obj is Rot rot && Equals(rot);
```

- 源码位置: [FixedPointMath.cs:823](../FixedPointMath.cs)
- 返回值: `bool`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `obj)` | object | 调用方传入的业务参数。 |

### 伪代码

1. 声明式成员，具体实现由调用方、接口实现或外部系统提供。

### 代码注解

- 保持源码顺序执行，对上下文状态产生影响。

## GetHashCode

- 签名:

```csharp
public override int GetHashCode() => (C.RawValue, S.RawValue).GetHashCode();
```

- 源码位置: [FixedPointMath.cs:825](../FixedPointMath.cs)
- 返回值: `int`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `)` | (unknown) | 调用方传入的业务参数。 |

### 伪代码

1. 声明式成员，具体实现由调用方、接口实现或外部系统提供。

### 代码注解

- 保持源码顺序执行，对上下文状态产生影响。
