# TOIInput

## 开头综述

- 类型: `struct`
- 命名空间: `CustomECS.Physics`
- 说明: TOI (Time of Impact) 输入。 功能: 定义双方的 [DistanceProxy](DistanceProxy.md) + [Sweep](Sweep.md) 轨迹 + 最大时间 TMax, 供 [DistanceFunc](DistanceFunc.md).TimeOfImpact (M07) 计算首次碰撞时刻。
- 源码位置:
  - [Collision/ManifoldTypes.cs:379](../Collision/ManifoldTypes.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `ProxyA` | [DistanceProxy](DistanceProxy.md) | 数据成员，供类型方法读取或更新。 |
| `ProxyB` | [DistanceProxy](DistanceProxy.md) | Shape A 的 GJK Proxy |
| `SweepA` | [Sweep](Sweep.md) | Shape B 的 GJK Proxy |
| `SweepB` | [Sweep](Sweep.md) | Body A 的扫掠轨迹 |
| `TMax` | [FP](FP.md) | Body B 的扫掠轨迹 |

### 方法参数总览

未检测到显式方法。

### 内部引用

[DistanceFunc](DistanceFunc.md), [DistanceProxy](DistanceProxy.md), [FP](FP.md), [Sweep](Sweep.md)
