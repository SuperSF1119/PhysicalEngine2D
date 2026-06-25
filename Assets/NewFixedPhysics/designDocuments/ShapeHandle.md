# ShapeHandle

## 开头综述

- 类型: `struct`
- 命名空间: `CustomECS.Physics`
- 说明: Shape 句柄。指向 Body Entity 上的指定 Shape Slot。 新架构: Shape 作为 Body Entity 上的组件, ShapeHandle 编码 EntityIndex + SlotIndex。 通过 EntityIndex 可直接定位 Body Entity, 通过 SlotIndex 确定读写哪个 Slot 的组件。 位布局: EntityIndex(24) | SlotIndex(3) | Reserved(5) | WorldIndex(16) | Revision(16)
- 源码位置:
  - [Core/HandleTypes.cs:118](../Core/HandleTypes.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `Value` | ulong | 数据成员，供类型方法读取或更新。 |
| `EntityIndex` | int | 完整 64 位打包值 |
| `SlotIndex` | int | 数据成员，供类型方法读取或更新。 |
| `WorldIndex` | ushort | 数据成员，供类型方法读取或更新。 |
| `Revision` | ushort | 数据成员，供类型方法读取或更新。 |
| `IsValid` | bool | 数据成员，供类型方法读取或更新。 |
| `Null` | ShapeHandle | 静态缓存或全局共享数据。 |
| `PackedShapeId` | int | 数据成员，供类型方法读取或更新。 |

### 方法参数总览

| 方法 | 参数 | 类型 | 注解 |
|---|---|---|---|
| [ShapeHandle](#shapehandle) | `entityIndex` | int | ECS 实体或实体索引，用于定位组件数据。 |
| [ShapeHandle](#shapehandle) | `slotIndex` | int | 句柄或标识，用于定位存储记录。 |
| [ShapeHandle](#shapehandle) | `worldIndex` | ushort | 句柄或标识，用于定位存储记录。 |
| [ShapeHandle](#shapehandle) | `revision` | ushort | 调用方传入的业务参数。 |
| [ShapeHandle](#shapehandle) | `packedShapeId` | int | 句柄或标识，用于定位存储记录。 |
| [ShapeHandle](#shapehandle) | `worldIndex` | ushort | 句柄或标识，用于定位存储记录。 |
| [ShapeHandle](#shapehandle) | `revision` | ushort | 调用方传入的业务参数。 |
| [Equals](#equals) | `other` | ShapeHandle | 调用方传入的业务参数。 |
| [Equals](#equals) | `obj)` | object | 调用方传入的业务参数。 |
| [GetHashCode](#gethashcode) | `)` | (unknown) | 调用方传入的业务参数。 |
| [ToString](#tostring) | `)` | (unknown) | 调用方传入的业务参数。 |
| [operator ==](#operator) | `a` | ShapeHandle | 调用方传入的业务参数。 |
| [operator ==](#operator) | `b` | ShapeHandle | 调用方传入的业务参数。 |
| [operator !=](#operator) | `a` | ShapeHandle | 调用方传入的业务参数。 |
| [operator !=](#operator) | `b` | ShapeHandle | 调用方传入的业务参数。 |

### 内部引用

未检测到与其他 NewFixedPhysics 类型的直接引用。

## ShapeHandle

无效句柄常量

- 签名:

```csharp
public ShapeHandle(int entityIndex, int slotIndex, ushort worldIndex, ushort revision)
```

- 源码位置: [Core/HandleTypes.cs:160](../Core/HandleTypes.cs)
- 返回值: 构造函数，返回新建对象或完成实例初始化。

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `entityIndex` | int | ECS 实体或实体索引，用于定位组件数据。 |
| `slotIndex` | int | 句柄或标识，用于定位存储记录。 |
| `worldIndex` | ushort | 句柄或标识，用于定位存储记录。 |
| `revision` | ushort | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `Value`.
2. 执行 `| (((ulong)slotIndex & 0x7) << 24)`.
3. 执行 `| ((ulong)worldIndex << 32)`.
4. 执行 `| ((ulong)revision << 48);`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。

## ShapeHandle

- 签名:

```csharp
public ShapeHandle(int packedShapeId, ushort worldIndex, ushort revision)
```

- 源码位置: [Core/HandleTypes.cs:177](../Core/HandleTypes.cs)
- 返回值: 构造函数，返回新建对象或完成实例初始化。

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `packedShapeId` | int | 句柄或标识，用于定位存储记录。 |
| `worldIndex` | ushort | 句柄或标识，用于定位存储记录。 |
| `revision` | ushort | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `int entityIdx`.
2. 更新 `int slotIdx`.
3. 更新 `Value`.
4. 执行 `| (((ulong)slotIdx & 0x7) << 24)`.
5. 执行 `| ((ulong)worldIndex << 32)`.
6. 执行 `| ((ulong)revision << 48);`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。

## Equals

- 签名:

```csharp
public bool Equals(ShapeHandle other) => Value == other.Value;
```

- 源码位置: [Core/HandleTypes.cs:205](../Core/HandleTypes.cs)
- 返回值: `bool`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `other` | ShapeHandle | 调用方传入的业务参数。 |

### 伪代码

1. 声明式成员，具体实现由调用方、接口实现或外部系统提供。

### 代码注解

- 保持源码顺序执行，对上下文状态产生影响。

## Equals

- 签名:

```csharp
public override bool Equals(object obj) => obj is ShapeHandle h && Equals(h);
```

- 源码位置: [Core/HandleTypes.cs:208](../Core/HandleTypes.cs)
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

- 源码位置: [Core/HandleTypes.cs:210](../Core/HandleTypes.cs)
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
public override string ToString() => $"Shape(E{EntityIndex}:S{SlotIndex}:R{Revision})";
```

- 源码位置: [Core/HandleTypes.cs:212](../Core/HandleTypes.cs)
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
public static bool operator ==(ShapeHandle a, ShapeHandle b) => a.Value == b.Value;
```

- 源码位置: [Core/HandleTypes.cs:214](../Core/HandleTypes.cs)
- 返回值: `bool`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `a` | ShapeHandle | 调用方传入的业务参数。 |
| `b` | ShapeHandle | 调用方传入的业务参数。 |

### 伪代码

1. 声明式成员，具体实现由调用方、接口实现或外部系统提供。

### 代码注解

- 保持源码顺序执行，对上下文状态产生影响。

## operator !=

- 签名:

```csharp
public static bool operator !=(ShapeHandle a, ShapeHandle b) => a.Value != b.Value;
```

- 源码位置: [Core/HandleTypes.cs:217](../Core/HandleTypes.cs)
- 返回值: `bool`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `a` | ShapeHandle | 调用方传入的业务参数。 |
| `b` | ShapeHandle | 调用方传入的业务参数。 |

### 伪代码

1. 声明式成员，具体实现由调用方、接口实现或外部系统提供。

### 代码注解

- 保持源码顺序执行，对上下文状态产生影响。
