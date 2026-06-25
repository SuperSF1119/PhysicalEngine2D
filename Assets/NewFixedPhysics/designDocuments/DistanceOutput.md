# DistanceOutput

## 开头综述

- 类型: `struct`
- 命名空间: `CustomECS.Physics`
- 说明: GJK 距离查询输出。 功能: 返回两形状间最近点对、距离值和迭代统计。
- 源码位置:
  - [Collision/ManifoldTypes.cs:207](../Collision/ManifoldTypes.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `PointA` | [FVector2](FVector2.md) | 数据成员，供类型方法读取或更新。 |
| `PointB` | [FVector2](FVector2.md) | Shape A 上最近点 (世界空间) |
| `Distance` | [FP](FP.md) | Shape B 上最近点 (世界空间) |
| `Iterations` | int | 两形状间距离 (Q31.32, >= 0) |
| `SimplexCount` | int | GJK 迭代次数 (性能监控) |

### 方法参数总览

未检测到显式方法。

### 内部引用

[FP](FP.md), [FVector2](FVector2.md)
