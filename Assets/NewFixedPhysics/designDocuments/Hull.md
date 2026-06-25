# Hull

## 开头综述

- 类型: `struct`
- 命名空间: `CustomECS.Physics`
- 说明: 凸包。ComputeHull 的输出, MakePolygon 的输入。 功能: 从点集计算凸包后, 传入 MakePolygon 生成 [Polygon](Polygon.md) (计算法线和质心)。
- 源码位置:
  - [Collision/Shapes/ShapeTypes.cs:304](../Collision/Shapes/ShapeTypes.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `Points` | [FixedArray8](FixedArray8.md)<[FVector2](FVector2.md)> | 数据成员，供类型方法读取或更新。 |
| `Count` | int | 凸包顶点 (逆时针序, 最多 8 个) |

### 方法参数总览

未检测到显式方法。

### 内部引用

[FVector2](FVector2.md), [FixedArray8](FixedArray8.md), [Polygon](Polygon.md)
