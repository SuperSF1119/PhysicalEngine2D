# PackedJointRef

## 开头综述

- 类型: `struct`
- 命名空间: `CustomECS.Physics`
- 说明: 跨类型关节引用。4 字节紧凑编码, 用于 body→joint 链表、Awake 列表、[Island](Island.md) 辅助结构。 编码布局 (与主计划 M05 / [JointStore](JointStore.md) 设计文档一致): bits 24-26:  (3 bit); bits 1-23: PoolLocalIndex (最多约 8M / 类型); bit 0: EdgeSide (0=A 端, 1=B 端), 仅 body→joint 双向边链表使用。 注意: 管线中 [Island](Island.md) 链表与 DFS 边遍历使用的 jointId 为 槽位 (全局扁平下标), 与 PoolLocalIndex 不同; 创建关节时由  同时分配全局槽与各类型池槽并建立映射。
- 源码位置:
  - [Joints/JointRefs.cs:36](../Joints/JointRefs.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `Packed` | int | 数据成员，供类型方法读取或更新。 |
| `Type` | [JointType](JointType.md) | 数据成员，供类型方法读取或更新。 |
| `PoolLocalIndex` | int | 数据成员，供类型方法读取或更新。 |
| `EdgeSide` | int | 数据成员，供类型方法读取或更新。 |
| `Null` | PackedJointRef | 静态缓存或全局共享数据。 |
| `IsNull` | bool | 空引用常量 (Packed = -1)。 |

### 方法参数总览

| 方法 | 参数 | 类型 | 注解 |
|---|---|---|---|
| [PackedJointRef](#packedjointref) | `type` | [JointType](JointType.md) | 调用方传入的业务参数。 |
| [PackedJointRef](#packedjointref) | `poolLocalIndex` | int | 句柄或标识，用于定位存储记录。 |
| [PackedJointRef](#packedjointref) | `edgeSide` | int | 调用方传入的业务参数。 |
| [PackedJointRef](#packedjointref) | `packed` | int | 调用方传入的业务参数。 |
| [Equals](#equals) | `other` | PackedJointRef | 调用方传入的业务参数。 |
| [Equals](#equals) | `obj)` | object | 调用方传入的业务参数。 |
| [GetHashCode](#gethashcode) | 无 | 无 | 无 |
| [ToString](#tostring) | `)` | (unknown) | 调用方传入的业务参数。 |
| [operator ==](#operator) | `a` | PackedJointRef | 调用方传入的业务参数。 |
| [operator ==](#operator) | `b` | PackedJointRef | 调用方传入的业务参数。 |
| [operator !=](#operator) | `a` | PackedJointRef | 调用方传入的业务参数。 |
| [operator !=](#operator) | `b` | PackedJointRef | 调用方传入的业务参数。 |

### 内部引用

[Island](Island.md), [JointStore](JointStore.md), [JointType](JointType.md)

## PackedJointRef

完整 32 位打包值。-1 表示空引用。

- 签名:

```csharp
public PackedJointRef(JointType type, int poolLocalIndex, int edgeSide)
```

- 源码位置: [Joints/JointRefs.cs:40](../Joints/JointRefs.cs)
- 返回值: 构造函数，返回新建对象或完成实例初始化。

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `type` | [JointType](JointType.md) | 调用方传入的业务参数。 |
| `poolLocalIndex` | int | 句柄或标识，用于定位存储记录。 |
| `edgeSide` | int | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `Packed`.
2. 执行 `| ((poolLocalIndex & 0x1FFFFF) << 1)`.
3. 执行 `| (edgeSide & 1);`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。

### 关联类型

[JointType](JointType.md)

## PackedJointRef

- 签名:

```csharp
public PackedJointRef(int packed)
```

- 源码位置: [Joints/JointRefs.cs:55](../Joints/JointRefs.cs)
- 返回值: 构造函数，返回新建对象或完成实例初始化。

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `packed` | int | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `Packed`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。

## Equals

- 签名:

```csharp
public bool Equals(PackedJointRef other) => Packed == other.Packed;
```

- 源码位置: [Joints/JointRefs.cs:109](../Joints/JointRefs.cs)
- 返回值: `bool`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `other` | PackedJointRef | 调用方传入的业务参数。 |

### 伪代码

1. 声明式成员，具体实现由调用方、接口实现或外部系统提供。

### 代码注解

- 保持源码顺序执行，对上下文状态产生影响。

## Equals

值相等比较。 功能: 单元测试与调试比较。

- 签名:

```csharp
public override bool Equals(object obj) => obj is PackedJointRef o && Equals(o);
```

- 源码位置: [Joints/JointRefs.cs:118](../Joints/JointRefs.cs)
- 返回值: 打包值是否相同 (`bool`)

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `obj)` | object | 调用方传入的业务参数。 |

### 伪代码

1. 声明式成员，具体实现由调用方、接口实现或外部系统提供。

### 代码注解

- 保持源码顺序执行，对上下文状态产生影响。

## GetHashCode

与任意对象相等比较。 功能: 实现 IEquatable 约定。

- 签名:

```csharp
public override int GetHashCode() => Packed;
```

- 源码位置: [Joints/JointRefs.cs:126](../Joints/JointRefs.cs)
- 返回值: 类型为 PackedJointRef 且打包值相同则为 true (`int`)

### 入参

无

### 伪代码

1. 声明式成员，具体实现由调用方、接口实现或外部系统提供。

### 代码注解

- 保持源码顺序执行，对上下文状态产生影响。

## ToString

哈希码 (直接返回打包值)。 功能: 哈希容器键 (若将来需要)。

- 签名:

```csharp
public override string ToString() => IsNull ? "PackedJointRef(Null)" : $"PackedJointRef({Type},{PoolLocalIndex},side={EdgeSide})";
```

- 源码位置: [Joints/JointRefs.cs:133](../Joints/JointRefs.cs)
- 返回值: 打包 int (`string`)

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
public static bool operator ==(PackedJointRef a, PackedJointRef b) => a.Packed == b.Packed;
```

- 源码位置: [Joints/JointRefs.cs:140](../Joints/JointRefs.cs)
- 返回值: `bool`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `a` | PackedJointRef | 调用方传入的业务参数。 |
| `b` | PackedJointRef | 调用方传入的业务参数。 |

### 伪代码

1. 声明式成员，具体实现由调用方、接口实现或外部系统提供。

### 代码注解

- 保持源码顺序执行，对上下文状态产生影响。

## operator !=

相等运算符。 功能: 语法糖比较。

- 签名:

```csharp
public static bool operator !=(PackedJointRef a, PackedJointRef b) => a.Packed != b.Packed;
```

- 源码位置: [Joints/JointRefs.cs:147](../Joints/JointRefs.cs)
- 返回值: `bool`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `a` | PackedJointRef | 调用方传入的业务参数。 |
| `b` | PackedJointRef | 调用方传入的业务参数。 |

### 伪代码

1. 声明式成员，具体实现由调用方、接口实现或外部系统提供。

### 代码注解

- 保持源码顺序执行，对上下文状态产生影响。
