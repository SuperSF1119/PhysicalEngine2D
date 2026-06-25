# Sweep

## 开头综述

- 类型: `struct`
- 命名空间: `CustomECS.Physics`
- 说明: CCD 扫掠数据。记录 Body 在一个时间步内从 (C1, Q1) 到 (C2, Q2) 的位姿变化。 80B = LocalCenter(16B) + C1(16B) + C2(16B) + Q1(16B) + Q2(16B) 功能: TimeOfImpact (M07) 使用此数据在 [0, TMax] 区间插值 Body 位姿。
- 源码位置:
  - [Collision/Shapes/ShapeTypes.cs:274](../Collision/Shapes/ShapeTypes.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `LocalCenter` | [FVector2](FVector2.md) | 数据成员，供类型方法读取或更新。 |
| `C1` | [FVector2](FVector2.md) | Body 本地质心 (用于 Sweep 插值中心计算) |
| `C2` | [FVector2](FVector2.md) | 时间步开始时的世界质心 |
| `Q1` | [Rot](Rot.md) | 时间步结束时的世界质心 |
| `Q2` | [Rot](Rot.md) | 时间步开始时的旋转 |

### 方法参数总览

未检测到显式方法。

### 内部引用

[FVector2](FVector2.md), [Rot](Rot.md)
