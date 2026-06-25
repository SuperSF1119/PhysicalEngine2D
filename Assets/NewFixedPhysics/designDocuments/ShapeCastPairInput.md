# ShapeCastPairInput

## 开头综述

- 类型: `struct`
- 命名空间: `CustomECS.Physics`
- 说明: GJK 形状投射配对输入。 功能: 定义 A/B 双方的 [DistanceProxy](DistanceProxy.md) + 世界变换 + B 的平移方向, 供 [DistanceFunc](DistanceFunc.md).ShapeCast 计算扫掠碰撞。
- 源码位置:
  - [Collision/ManifoldTypes.cs:327](../Collision/ManifoldTypes.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `ProxyA` | [DistanceProxy](DistanceProxy.md) | 数据成员，供类型方法读取或更新。 |
| `ProxyB` | [DistanceProxy](DistanceProxy.md) | Shape A 的 GJK Proxy |
| `TransformA` | [Transform](Transform.md) | Shape B 的 GJK Proxy |
| `TransformB` | [Transform](Transform.md) | Shape A 的世界变换 |
| `TranslationB` | [FVector2](FVector2.md) | Shape B 的世界变换 |
| `MaxFraction` | [FP](FP.md) | Shape B 的平移方向和距离 |

### 方法参数总览

未检测到显式方法。

### 内部引用

[DistanceFunc](DistanceFunc.md), [DistanceProxy](DistanceProxy.md), [FP](FP.md), [FVector2](FVector2.md), [Transform](Transform.md)
