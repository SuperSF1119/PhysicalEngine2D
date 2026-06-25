# BodyHandle

## 开头综述

- 类型: `struct`
- 命名空间: `CustomECS.Physics`
- 说明: Body 实体句柄。前 4 字节嵌入 EcsEntity (24-bit Index + 8-bit Version), 后 4 字节包含 WorldIndex 和保留位。 用于公共 API (CreateBody/DestroyBody 返回值, 事件 [BodyMoveEvent](BodyMoveEvent.md))。 管线内部直接使用 Entity.Index 访问 EntityStore, 零解包开销。
- 源码位置:
  - [Core/HandleTypes.cs:32](../Core/HandleTypes.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `Value` | ulong | 数据成员，供类型方法读取或更新。 |
| `Entity` | EcsEntity | 完整 64 位值, 用于高效比较和哈希 |
| `WorldIndex` | byte | 嵌入的 ECS 实体句柄 (4B)。 直接复用 EcsEntity.Packed: [Version:8 \| Index:24]。 管线内部可直接通过 Entity.Index 访问 EntityStore。 |
| `worldIndex` | BodyHandle(EcsEntity entity, byte | 世界索引 (1B)。支持 256 个并行世界实例, 通常为 0。 用于多世界场景 (如主世界 + 预测世界)。 |
| `Index` | int | 数据成员，供类型方法读取或更新。 |
| `Version` | int | 数据成员，供类型方法读取或更新。 |
| `IsValid` | bool | 数据成员，供类型方法读取或更新。 |
| `Null` | BodyHandle | 静态缓存或全局共享数据。 |

### 方法参数总览

| 方法 | 参数 | 类型 | 注解 |
|---|---|---|---|
| [Equals](#equals) | `other` | BodyHandle | 调用方传入的业务参数。 |
| [Equals](#equals) | `obj)` | object | 调用方传入的业务参数。 |
| [GetHashCode](#gethashcode) | `)` | (unknown) | 调用方传入的业务参数。 |
| [ToString](#tostring) | `)` | (unknown) | 调用方传入的业务参数。 |
| [operator ==](#operator) | `a` | BodyHandle | 调用方传入的业务参数。 |
| [operator ==](#operator) | `b` | BodyHandle | 调用方传入的业务参数。 |
| [operator !=](#operator) | `a` | BodyHandle | 调用方传入的业务参数。 |
| [operator !=](#operator) | `b` | BodyHandle | 调用方传入的业务参数。 |

### 内部引用

[BodyMoveEvent](BodyMoveEvent.md)

## Equals

无效句柄常量 (Entity=Null, WorldIndex=0)

- 签名:

```csharp
public bool Equals(BodyHandle other) => Value == other.Value;
```

- 源码位置: [Core/HandleTypes.cs:87](../Core/HandleTypes.cs)
- 返回值: `bool`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `other` | BodyHandle | 调用方传入的业务参数。 |

### 伪代码

1. 声明式成员，具体实现由调用方、接口实现或外部系统提供。

### 代码注解

- 保持源码顺序执行，对上下文状态产生影响。

## Equals

- 签名:

```csharp
public override bool Equals(object obj) => obj is BodyHandle h && Equals(h);
```

- 源码位置: [Core/HandleTypes.cs:90](../Core/HandleTypes.cs)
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
public override int GetHashCode() => Value.GetHashCode();
```

- 源码位置: [Core/HandleTypes.cs:92](../Core/HandleTypes.cs)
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

- 签名:

```csharp
public override string ToString() => $"Body({Entity.Index}:{Entity.Version} W{WorldIndex})";
```

- 源码位置: [Core/HandleTypes.cs:94](../Core/HandleTypes.cs)
- 返回值: `string`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `)` | (unknown) | 调用方传入的业务参数。 |

### 伪代码

1. 声明式成员，具体实现由调用方、接口实现或外部系统提供。

### 代码注解

- 保持源码顺序执行，对上下文状态产生影响。

## operator ==

- 签名:

```csharp
public static bool operator ==(BodyHandle a, BodyHandle b) => a.Value == b.Value;
```

- 源码位置: [Core/HandleTypes.cs:96](../Core/HandleTypes.cs)
- 返回值: `bool`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `a` | BodyHandle | 调用方传入的业务参数。 |
| `b` | BodyHandle | 调用方传入的业务参数。 |

### 伪代码

1. 声明式成员，具体实现由调用方、接口实现或外部系统提供。

### 代码注解

- 保持源码顺序执行，对上下文状态产生影响。

## operator !=

- 签名:

```csharp
public static bool operator !=(BodyHandle a, BodyHandle b) => a.Value != b.Value;
```

- 源码位置: [Core/HandleTypes.cs:99](../Core/HandleTypes.cs)
- 返回值: `bool`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `a` | BodyHandle | 调用方传入的业务参数。 |
| `b` | BodyHandle | 调用方传入的业务参数。 |

### 伪代码

1. 声明式成员，具体实现由调用方、接口实现或外部系统提供。

### 代码注解

- 保持源码顺序执行，对上下文状态产生影响。
