# SegmentDistanceResult

## 开头综述

- 类型: `struct`
- 命名空间: `CustomECS.Physics`
- 说明: 两条线段之间的最近点对和距离平方。 功能: 线段间距离查询的结果, 用于 [Capsule](Capsule.md)/[Segment](Segment.md) 碰撞预判。
- 源码位置:
  - [Collision/ManifoldTypes.cs:237](../Collision/ManifoldTypes.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `Closest1` | [FVector2](FVector2.md) | 数据成员，供类型方法读取或更新。 |
| `Closest2` | [FVector2](FVector2.md) | 线段 1 上的最近点 |
| `Fraction1` | [FP](FP.md) | 线段 2 上的最近点 |
| `Fraction2` | [FP](FP.md) | 线段 1 上最近点的参数 [0, 1] |
| `DistanceSquared` | [FP](FP.md) | 线段 2 上最近点的参数 [0, 1] |

### 方法参数总览

未检测到显式方法。

### 内部引用

[Capsule](Capsule.md), [FP](FP.md), [FVector2](FVector2.md), [Segment](Segment.md)
