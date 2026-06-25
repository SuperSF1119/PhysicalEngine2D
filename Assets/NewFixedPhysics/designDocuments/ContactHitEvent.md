# ContactHitEvent

## 开头综述

- 类型: `struct`
- 命名空间: `CustomECS.Physics`
- 说明: 碰撞冲量超过 HitEventThreshold 时产生。 用于触发音效、粒子、伤害判定等。 ApproachSpeed: 所有接触点中最大法向冲量 (近似接近速度)。 大小: 56B
- 源码位置:
  - [Events/EventTypes.cs:109](../Events/EventTypes.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `ShapeA` | [ShapeHandle](ShapeHandle.md) | 数据成员，供类型方法读取或更新。 |
| `ShapeB` | [ShapeHandle](ShapeHandle.md) | 碰撞对 Shape A 的句柄 (8B) |
| `Point` | [FVector2](FVector2.md) | 碰撞对 Shape B 的句柄 (8B) |
| `Normal` | [FVector2](FVector2.md) | 碰撞点 (世界坐标, 使用第一个接触点) (16B) |
| `ApproachSpeed` | [FP](FP.md) | 碰撞法线 (从 A 指向 B, 世界空间) (16B) |

### 方法参数总览

未检测到显式方法。

### 内部引用

[FP](FP.md), [FVector2](FVector2.md), [ShapeHandle](ShapeHandle.md)
