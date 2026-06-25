# FixedQueryFilter

## 开头综述

- 类型: `struct`
- 命名空间: `CustomECS.Physics`
- 说明: 世界查询专用精简过滤器 (8 bytes)。 仅含 CategoryBits + MaskBits, 不含 GroupIndex (查询不涉及形状成组逻辑)。 用于 WorldQuery API: RayCast / OverlapAABB / ShapeCast / OverlapPoint。 是 [FixedFilter](FixedFilter.md) 的子集, 可通过 FromFilter() 从完整过滤器构造。
- 源码位置:
  - [Collision/CollisionFilter.cs:130](../Collision/CollisionFilter.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `CategoryBits` | uint | 数据成员，供类型方法读取或更新。 |
| `MaskBits` | uint | 查询者自身的碰撞类别位 (32 层)。 功能: WorldQuery 过滤 — 与目标 Shape 的 MaskBits 进行 AND 测试 |
| `Default` | FixedQueryFilter | 查询可以命中哪些类别的掩码位 (32 层)。 功能: WorldQuery 过滤 — 与目标 Shape 的 CategoryBits 进行 AND 测试 |

### 方法参数总览

| 方法 | 参数 | 类型 | 注解 |
|---|---|---|---|
| [Create](#create) | `category` | uint | 调用方传入的业务参数。 |
| [Create](#create) | `mask` | uint | 调用方传入的业务参数。 |
| [FromFilter](#fromfilter) | `filter` | [FixedFilter](FixedFilter.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |

### 内部引用

[FixedFilter](FixedFilter.md)

## Create

- 签名:

```csharp
public static FixedQueryFilter Create(uint category, uint mask)
```

- 源码位置: [Collision/CollisionFilter.cs:153](../Collision/CollisionFilter.cs)
- 返回值: `[FixedQueryFilter](FixedQueryFilter.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `category` | uint | 调用方传入的业务参数。 |
| `mask` | uint | 调用方传入的业务参数。 |

### 伪代码

1. 返回 `new FixedQueryFilter`.
2. 更新 `CategoryBits`.
3. 更新 `MaskBits`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 返回语句决定调用方能获取的结果或提前结束条件。

## FromFilter

- 签名:

```csharp
public static FixedQueryFilter FromFilter(in FixedFilter filter)
```

- 源码位置: [Collision/CollisionFilter.cs:170](../Collision/CollisionFilter.cs)
- 返回值: `[FixedQueryFilter](FixedQueryFilter.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `filter` | in [FixedFilter](FixedFilter.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |

### 伪代码

1. 返回 `new FixedQueryFilter`.
2. 更新 `CategoryBits`.
3. 更新 `MaskBits`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[FixedFilter](FixedFilter.md)
