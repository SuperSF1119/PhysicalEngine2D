# ShapeCastInput

## 开头综述

- 类型: `struct`
- 命名空间: `CustomECS.Physics`
- 说明: 通用形状投射输入。用于 ShapeCast 系列函数。 功能: 定义投射形状 (顶点集+半径) + 移动方向 + 最大投射分数。
- 源码位置:
  - [Collision/Shapes/ShapeTypes.cs:325](../Collision/Shapes/ShapeTypes.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `Points` | [FixedArray8](FixedArray8.md)<[FVector2](FVector2.md)> | 数据成员，供类型方法读取或更新。 |
| `Count` | int | 投射形状的顶点集 (最多 8 个) |
| `Radius` | [FP](FP.md) | 实际顶点数 |
| `Translation` | [FVector2](FVector2.md) | 投射形状的半径 |
| `MaxFraction` | [FP](FP.md) | 投射方向和距离 |

### 方法参数总览

未检测到显式方法。

### 内部引用

[FP](FP.md), [FVector2](FVector2.md), [FixedArray8](FixedArray8.md)
