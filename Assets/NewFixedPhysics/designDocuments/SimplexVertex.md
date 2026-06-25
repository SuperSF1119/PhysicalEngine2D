# SimplexVertex

## 开头综述

- 类型: `struct`
- 命名空间: `CustomECS.Physics`
- 说明: GJK 单纯形顶点。存储支撑点对和重心坐标。
- 源码位置:
  - [Collision/DistanceFunc.cs:25](../Collision/DistanceFunc.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `WA` | [FVector2](FVector2.md) | 数据成员，供类型方法读取或更新。 |
| `WB` | [FVector2](FVector2.md) | Shape A 上的支撑点 (世界空间) |
| `W` | [FVector2](FVector2.md) | Shape B 上的支撑点 (世界空间) |
| `A` | [FP](FP.md) | Minkowski 差 W = WB - WA |
| `IndexA` | int | 重心坐标 (Barycentric coordinate) |
| `IndexB` | int | Shape A 的支撑点索引 |

### 方法参数总览

未检测到显式方法。

### 内部引用

[FP](FP.md), [FVector2](FVector2.md)
