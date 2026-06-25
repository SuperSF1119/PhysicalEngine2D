# JointHandle

## 开头综述

- 类型: `struct`
- 命名空间: `CustomECS.Physics`
- 说明: Joint 句柄。Per-Type Pool 架构: 编码 [JointType](JointType.md) + PoolLocalIndex。 Resolve 时: 从 Type 定位对应类型池 → PoolLocalIndex 定位槽位 → Revision 验证。 位布局: PoolLocalIndex(21) | [JointType](JointType.md)(3) | Reserved(8) | WorldIndex(16) | Revision(16)
- 源码位置:
  - [Core/HandleTypes.cs:235](../Core/HandleTypes.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `Value` | ulong | 数据成员，供类型方法读取或更新。 |
| `PoolLocalIndex` | int | 完整 64 位打包值 |
| `Type` | [JointType](JointType.md) | 数据成员，供类型方法读取或更新。 |
| `WorldIndex` | ushort | 数据成员，供类型方法读取或更新。 |
| `Revision` | ushort | 数据成员，供类型方法读取或更新。 |
| `IsValid` | bool | 数据成员，供类型方法读取或更新。 |
| `Null` | JointHandle | 静态缓存或全局共享数据。 |

### 方法参数总览

| 方法 | 参数 | 类型 | 注解 |
|---|---|---|---|
| [JointHandle](#jointhandle) | `poolLocalIndex` | int | 句柄或标识，用于定位存储记录。 |
| [JointHandle](#jointhandle) | `type` | [JointType](JointType.md) | 调用方传入的业务参数。 |
| [JointHandle](#jointhandle) | `worldIndex` | ushort | 句柄或标识，用于定位存储记录。 |
| [JointHandle](#jointhandle) | `revision` | ushort | 调用方传入的业务参数。 |
| [Equals](#equals) | `other` | JointHandle | 调用方传入的业务参数。 |
| [Equals](#equals) | `obj)` | object | 调用方传入的业务参数。 |
| [GetHashCode](#gethashcode) | `)` | (unknown) | 调用方传入的业务参数。 |
| [ToString](#tostring) | `)` | (unknown) | 调用方传入的业务参数。 |
| [operator ==](#operator) | `a` | JointHandle | 调用方传入的业务参数。 |
| [operator ==](#operator) | `b` | JointHandle | 调用方传入的业务参数。 |
| [operator !=](#operator) | `a` | JointHandle | 调用方传入的业务参数。 |
| [operator !=](#operator) | `b` | JointHandle | 调用方传入的业务参数。 |

### 内部引用

[JointType](JointType.md)

## JointHandle

无效句柄常量

- 签名:

```csharp
public JointHandle(int poolLocalIndex, JointType type, ushort worldIndex, ushort revision)
```

- 源码位置: [Core/HandleTypes.cs:277](../Core/HandleTypes.cs)
- 返回值: 构造函数，返回新建对象或完成实例初始化。

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `poolLocalIndex` | int | 句柄或标识，用于定位存储记录。 |
| `type` | [JointType](JointType.md) | 调用方传入的业务参数。 |
| `worldIndex` | ushort | 句柄或标识，用于定位存储记录。 |
| `revision` | ushort | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `Value`.
2. 执行 `| (((ulong)type & 0x7) << 21)`.
3. 执行 `| ((ulong)worldIndex << 32)`.
4. 执行 `| ((ulong)revision << 48);`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。

### 关联类型

[JointType](JointType.md)

## Equals

- 签名:

```csharp
public bool Equals(JointHandle other) => Value == other.Value;
```

- 源码位置: [Core/HandleTypes.cs:294](../Core/HandleTypes.cs)
- 返回值: `bool`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `other` | JointHandle | 调用方传入的业务参数。 |

### 伪代码

1. 声明式成员，具体实现由调用方、接口实现或外部系统提供。

### 代码注解

- 保持源码顺序执行，对上下文状态产生影响。

## Equals

- 签名:

```csharp
public override bool Equals(object obj) => obj is JointHandle h && Equals(h);
```

- 源码位置: [Core/HandleTypes.cs:297](../Core/HandleTypes.cs)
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

- 源码位置: [Core/HandleTypes.cs:299](../Core/HandleTypes.cs)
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
public override string ToString() => $"Joint({Type}[{PoolLocalIndex}]:R{Revision})";
```

- 源码位置: [Core/HandleTypes.cs:301](../Core/HandleTypes.cs)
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
public static bool operator ==(JointHandle a, JointHandle b) => a.Value == b.Value;
```

- 源码位置: [Core/HandleTypes.cs:303](../Core/HandleTypes.cs)
- 返回值: `bool`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `a` | JointHandle | 调用方传入的业务参数。 |
| `b` | JointHandle | 调用方传入的业务参数。 |

### 伪代码

1. 声明式成员，具体实现由调用方、接口实现或外部系统提供。

### 代码注解

- 保持源码顺序执行，对上下文状态产生影响。

## operator !=

- 签名:

```csharp
public static bool operator !=(JointHandle a, JointHandle b) => a.Value != b.Value;
```

- 源码位置: [Core/HandleTypes.cs:306](../Core/HandleTypes.cs)
- 返回值: `bool`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `a` | JointHandle | 调用方传入的业务参数。 |
| `b` | JointHandle | 调用方传入的业务参数。 |

### 伪代码

1. 声明式成员，具体实现由调用方、接口实现或外部系统提供。

### 代码注解

- 保持源码顺序执行，对上下文状态产生影响。
