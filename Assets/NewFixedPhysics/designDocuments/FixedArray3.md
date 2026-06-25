# FixedArray3

## 开头综述

- 类型: `struct`
- 命名空间: `CustomECS.Physics`
- 说明: 3 元素定长值类型数组。Burst 友好, 无 managed 分配。 用于 GJK [Simplex](Simplex.md) (最多 3 顶点) 和 [DistanceCache](DistanceCache.md) (IndexA/IndexB)。
- 源码位置:
  - [FixedPointMath.cs:1097](../FixedPointMath.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `V0` | T | 数据成员，供类型方法读取或更新。 |
| `V1` | T | 元素 0。 |
| `V2` | T | 元素 1。 |
| `Length` | int | 元素 2。 |
| `index]` | T this[int | 数据成员，供类型方法读取或更新。 |

### 方法参数总览

| 方法 | 参数 | 类型 | 注解 |
|---|---|---|---|
| [FixedArray3](#fixedarray3) | `v0` | T | 调用方传入的业务参数。 |
| [FixedArray3](#fixedarray3) | `v1` | T | 调用方传入的业务参数。 |
| [FixedArray3](#fixedarray3) | `v2` | T | 调用方传入的业务参数。 |

### 内部引用

[DistanceCache](DistanceCache.md), [Simplex](Simplex.md)

## FixedArray3

固定长度 = 3。

- 签名:

```csharp
public FixedArray3(T v0, T v1, T v2)
```

- 源码位置: [FixedPointMath.cs:1108](../FixedPointMath.cs)
- 返回值: 构造函数，返回新建对象或完成实例初始化。

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `v0` | T | 调用方传入的业务参数。 |
| `v1` | T | 调用方传入的业务参数。 |
| `v2` | T | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `V0`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
