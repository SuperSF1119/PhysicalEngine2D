# AABB

## 开头综述

- 类型: `struct`
- 命名空间: `CustomECS.Physics`
- 说明: Axis-aligned bounding box in fixed-point world coordinates.
- 源码位置:
  - [FixedPointMath.cs:860](../FixedPointMath.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `LowerBound` | [FVector2](FVector2.md) | 数据成员，供类型方法读取或更新。 |
| `UpperBound` | [FVector2](FVector2.md) | 数据成员，供类型方法读取或更新。 |
| `Center` | [FVector2](FVector2.md) | 数据成员，供类型方法读取或更新。 |

### 方法参数总览

| 方法 | 参数 | 类型 | 注解 |
|---|---|---|---|
| [AABB](#aabb) | `lowerBound` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |
| [AABB](#aabb) | `upperBound` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |
| [Equals](#equals) | `other` | AABB | 调用方传入的业务参数。 |
| [Equals](#equals) | `obj)` | object | 调用方传入的业务参数。 |
| [GetHashCode](#gethashcode) | `)` | (unknown) | 调用方传入的业务参数。 |

### 内部引用

[FVector2](FVector2.md)

## AABB

- 签名:

```csharp
public AABB(FVector2 lowerBound, FVector2 upperBound)
```

- 源码位置: [FixedPointMath.cs:865](../FixedPointMath.cs)
- 返回值: 构造函数，返回新建对象或完成实例初始化。

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `lowerBound` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |
| `upperBound` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `LowerBound`.
2. 更新 `UpperBound`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。

### 关联类型

[FVector2](FVector2.md)

## Equals

- 签名:

```csharp
public bool Equals(AABB other) => LowerBound == other.LowerBound && UpperBound == other.UpperBound;
```

- 源码位置: [FixedPointMath.cs:872](../FixedPointMath.cs)
- 返回值: `bool`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `other` | AABB | 调用方传入的业务参数。 |

### 伪代码

1. 声明式成员，具体实现由调用方、接口实现或外部系统提供。

### 代码注解

- 保持源码顺序执行，对上下文状态产生影响。

## Equals

- 签名:

```csharp
public override bool Equals(object obj) => obj is AABB aabb && Equals(aabb);
```

- 源码位置: [FixedPointMath.cs:882](../FixedPointMath.cs)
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
public override int GetHashCode() => (LowerBound, UpperBound).GetHashCode();
```

- 源码位置: [FixedPointMath.cs:884](../FixedPointMath.cs)
- 返回值: `int`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `)` | (unknown) | 调用方传入的业务参数。 |

### 伪代码

1. 声明式成员，具体实现由调用方、接口实现或外部系统提供。

### 代码注解

- 保持源码顺序执行，对上下文状态产生影响。
