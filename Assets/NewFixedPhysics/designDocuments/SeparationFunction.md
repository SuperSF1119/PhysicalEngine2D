# SeparationFunction

## 开头综述

- 类型: `struct`
- 命名空间: `CustomECS.Physics`
- 说明: TOI 分离函数。用于 TimeOfImpact 的二分法求根。
- 源码位置:
  - [Collision/DistanceFunc.cs:97](../Collision/DistanceFunc.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `ProxyA` | [DistanceProxy](DistanceProxy.md) | 数据成员，供类型方法读取或更新。 |
| `ProxyB` | [DistanceProxy](DistanceProxy.md) | 数据成员，供类型方法读取或更新。 |
| `SweepA` | [Sweep](Sweep.md) | 数据成员，供类型方法读取或更新。 |
| `SweepB` | [Sweep](Sweep.md) | 数据成员，供类型方法读取或更新。 |
| `LocalPoint` | [FVector2](FVector2.md) | 数据成员，供类型方法读取或更新。 |
| `Axis` | [FVector2](FVector2.md) | 数据成员，供类型方法读取或更新。 |
| `Type` | [SeparationType](SeparationType.md) | 数据成员，供类型方法读取或更新。 |

### 方法参数总览

未检测到显式方法。

### 内部引用

[DistanceProxy](DistanceProxy.md), [FVector2](FVector2.md), [SeparationType](SeparationType.md), [Sweep](Sweep.md)
