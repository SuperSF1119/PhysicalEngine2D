# Manifold

## 开头综述

- 类型: `struct`
- 命名空间: `CustomECS.Physics`
- 说明: 碰撞流形。NarrowPhase 碰撞检测的核心输出。 包含碰撞法线 (从 A 指向 B, 世界空间) 和 1-2 个接触点。 pointCount=0 表示无碰撞。 功能: [ManifoldFunc](ManifoldFunc.md) 12 种碰撞对函数的统一输出类型。 数据流: [ManifoldFunc](ManifoldFunc.md) → [CellContactOutput](CellContactOutput.md) → [MergeContactsJob](MergeContactsJob.md) → [ContactStore](ContactStore.md) → TGS Solver。
- 源码位置:
  - [Collision/ManifoldTypes.cs:88](../Collision/ManifoldTypes.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `Point1` | [ManifoldPoint](ManifoldPoint.md) | 数据成员，供类型方法读取或更新。 |
| `Point2` | [ManifoldPoint](ManifoldPoint.md) | 接触点 1 |
| `Normal` | [FVector2](FVector2.md) | 接触点 2 |
| `PointCount` | int | 碰撞法线 (从 Shape A 指向 Shape B, 世界空间, 单位向量) |
| `Points` | Span<[ManifoldPoint](ManifoldPoint.md)> | 实际接触点数量 [0, 2] |

### 方法参数总览

| 方法 | 参数 | 类型 | 注解 |
|---|---|---|---|
| [GetPoint](#getpoint) | `index` | int | 句柄或标识，用于定位存储记录。 |

### 内部引用

[CellContactOutput](CellContactOutput.md), [ContactStore](ContactStore.md), [FVector2](FVector2.md), [ManifoldFunc](ManifoldFunc.md), [ManifoldPoint](ManifoldPoint.md), [MergeContactsJob](MergeContactsJob.md)

## GetPoint

- 签名:

```csharp
public readonly ManifoldPoint GetPoint(int index) => index == 0 ? Point1 : Point2;
```

- 源码位置: [Collision/ManifoldTypes.cs:111](../Collision/ManifoldTypes.cs)
- 返回值: `[ManifoldPoint](ManifoldPoint.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `index` | int | 句柄或标识，用于定位存储记录。 |

### 伪代码

1. 声明式成员，具体实现由调用方、接口实现或外部系统提供。

### 代码注解

- 保持源码顺序执行，对上下文状态产生影响。

### 关联类型

[ManifoldPoint](ManifoldPoint.md)
