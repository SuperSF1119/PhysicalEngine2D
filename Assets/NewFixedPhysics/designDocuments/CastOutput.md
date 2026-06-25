# CastOutput

## 开头综述

- 类型: `struct`
- 命名空间: `CustomECS.Physics`
- 说明: 射线/形状投射输出。 功能: 返回命中点、法线、投射比例和命中标志。
- 源码位置:
  - [Collision/ManifoldTypes.cs:296](../Collision/ManifoldTypes.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `Normal` | [FVector2](FVector2.md) | 数据成员，供类型方法读取或更新。 |
| `Point` | [FVector2](FVector2.md) | 命中点法线 (世界空间, 从被投射物体表面指出) |
| `Fraction` | [FP](FP.md) | 命中点位置 (世界空间) |
| `Iterations` | int | 投射比例 [0, MaxFraction], 实际距离 = \|Translation\| * Fraction |
| `Hit` | bool | GJK 迭代次数 (ShapeCast 场景下有效) |

### 方法参数总览

未检测到显式方法。

### 内部引用

[FP](FP.md), [FVector2](FVector2.md)
