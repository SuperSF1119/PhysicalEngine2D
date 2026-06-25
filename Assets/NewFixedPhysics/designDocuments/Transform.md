# Transform

## 开头综述

- 类型: `struct`
- 命名空间: `CustomECS.Physics`
- 说明: 2D transform with translation and rotation.
- 源码位置:
  - [FixedPointMath.cs:833](../FixedPointMath.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `P` | [FVector2](FVector2.md) | 数据成员，供类型方法读取或更新。 |
| `Q` | [Rot](Rot.md) | 数据成员，供类型方法读取或更新。 |
| `Identity` | Transform | 静态缓存或全局共享数据。 |

### 方法参数总览

| 方法 | 参数 | 类型 | 注解 |
|---|---|---|---|
| [Transform](#transform) | `p` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |
| [Transform](#transform) | `q` | [Rot](Rot.md) | 调用方传入的业务参数。 |
| [Equals](#equals) | `other)` | Transform | 调用方传入的业务参数。 |
| [Equals](#equals) | `obj)` | object | 调用方传入的业务参数。 |
| [GetHashCode](#gethashcode) | `)` | (unknown) | 调用方传入的业务参数。 |

### 内部引用

[FVector2](FVector2.md), [Rot](Rot.md)

## Transform

- 签名:

```csharp
public Transform(FVector2 p, Rot q)
```

- 源码位置: [FixedPointMath.cs:840](../FixedPointMath.cs)
- 返回值: 构造函数，返回新建对象或完成实例初始化。

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `p` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |
| `q` | [Rot](Rot.md) | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `P`.
2. 更新 `Q`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。

### 关联类型

[FVector2](FVector2.md), [Rot](Rot.md)

## Equals

- 签名:

```csharp
public bool Equals(Transform other) => P == other.P && Q.Equals(other.Q);
```

- 源码位置: [FixedPointMath.cs:847](../FixedPointMath.cs)
- 返回值: `bool`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `other)` | Transform | 调用方传入的业务参数。 |

### 伪代码

1. 声明式成员，具体实现由调用方、接口实现或外部系统提供。

### 代码注解

- 保持源码顺序执行，对上下文状态产生影响。

## Equals

- 签名:

```csharp
public override bool Equals(object obj) => obj is Transform transform && Equals(transform);
```

- 源码位置: [FixedPointMath.cs:850](../FixedPointMath.cs)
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
public override int GetHashCode() => (P, Q).GetHashCode();
```

- 源码位置: [FixedPointMath.cs:852](../FixedPointMath.cs)
- 返回值: `int`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `)` | (unknown) | 调用方传入的业务参数。 |

### 伪代码

1. 声明式成员，具体实现由调用方、接口实现或外部系统提供。

### 代码注解

- 保持源码顺序执行，对上下文状态产生影响。
