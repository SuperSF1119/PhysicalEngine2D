# FixedArray8

## 开头综述

- 类型: `struct`
- 命名空间: `CustomECS.Physics`
- 说明: 8 元素定长值类型数组。Burst 友好, 无 managed 分配。 索引器通过 switch/ref 直接返回字段引用, 零开销且 Burst 安全。 Fixed-size 8-element value-type array. Burst-friendly, zero allocations. Indexer uses switch/ref to return direct field references — zero overhead, Burst-safe.
- 源码位置:
  - [FixedPointMath.cs:1143](../FixedPointMath.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `V0` | T | 数据成员，供类型方法读取或更新。 |
| `V1` | T | 元素 0。Element 0. |
| `V2` | T | 元素 1。Element 1. |
| `V3` | T | 元素 2。Element 2. |
| `V4` | T | 元素 3。Element 3. |
| `V5` | T | 元素 4。Element 4. |
| `V6` | T | 元素 5。Element 5. |
| `V7` | T | 元素 6。Element 6. |
| `Length` | int | 元素 7。Element 7. |
| `Span` | Span<T> | 数据成员，供类型方法读取或更新。 |
| `index]` | T this[int | 数据成员，供类型方法读取或更新。 |

### 方法参数总览

| 方法 | 参数 | 类型 | 注解 |
|---|---|---|---|
| [FixedArray8](#fixedarray8) | `v0` | T | 调用方传入的业务参数。 |
| [FixedArray8](#fixedarray8) | `v1` | T | 调用方传入的业务参数。 |
| [FixedArray8](#fixedarray8) | `v2` | T | 调用方传入的业务参数。 |
| [FixedArray8](#fixedarray8) | `v3` | T | 调用方传入的业务参数。 |
| [FixedArray8](#fixedarray8) | `v4` | T | 调用方传入的业务参数。 |
| [FixedArray8](#fixedarray8) | `v5` | T | 调用方传入的业务参数。 |
| [FixedArray8](#fixedarray8) | `v6` | T | 调用方传入的业务参数。 |
| [FixedArray8](#fixedarray8) | `v7` | T | 调用方传入的业务参数。 |
| [ToString](#tostring) | `)` | (unknown) | 调用方传入的业务参数。 |

### 内部引用

未检测到与其他 NewFixedPhysics 类型的直接引用。

## FixedArray8

固定长度 = 8。Fixed length = 8.

- 签名:

```csharp
public FixedArray8(T v0, T v1, T v2, T v3, T v4, T v5, T v6, T v7)
```

- 源码位置: [FixedPointMath.cs:1164](../FixedPointMath.cs)
- 返回值: 构造函数，返回新建对象或完成实例初始化。

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `v0` | T | 调用方传入的业务参数。 |
| `v1` | T | 调用方传入的业务参数。 |
| `v2` | T | 调用方传入的业务参数。 |
| `v3` | T | 调用方传入的业务参数。 |
| `v4` | T | 调用方传入的业务参数。 |
| `v5` | T | 调用方传入的业务参数。 |
| `v6` | T | 调用方传入的业务参数。 |
| `v7` | T | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `V0`.
2. 更新 `V4`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。

## ToString

- 签名:

```csharp
public override string ToString() => $"({V0},{V1},{V2},{V3},{V4},{V5},{V6},{V7})";
```

- 源码位置: [FixedPointMath.cs:1198](../FixedPointMath.cs)
- 返回值: `string`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `)` | (unknown) | 调用方传入的业务参数。 |

### 伪代码

1. 声明式成员，具体实现由调用方、接口实现或外部系统提供。

### 代码注解

- 保持源码顺序执行，对上下文状态产生影响。
