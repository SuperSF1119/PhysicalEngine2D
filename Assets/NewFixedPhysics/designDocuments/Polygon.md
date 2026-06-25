# Polygon

## 开头综述

- 类型: `struct`
- 命名空间: `CustomECS.Physics`
- 说明: 凸多边形碰撞基元。最大的形状结构, 决定 [UnionShape](UnionShape.md) 的存储大小。 ~296B = Vertices(128B) + Normals(128B) + Centroid(16B) + Radius(8B) + Count(4B) + pad 最多 8 个顶点 (Box2D v3 限制)。顶点按逆时针排列, 法线外向。 Radius > 0 时为圆角多边形 (Minkowski sum: 多边形核心 + 圆)。 ECS 存储: 对应 PolygonGeo_N (288B, 含预计算法线, Phase B Gather 零计算)。 功能: 多边形碰撞对 (PC/PCp/PP/SP/ChP) 的参数。SAT 分离轴数 = Count。
- 源码位置:
  - [Collision/Shapes/ShapeTypes.cs:152](../Collision/Shapes/ShapeTypes.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `Vertices` | [FixedArray8](FixedArray8.md)<[FVector2](FVector2.md)> | 数据成员，供类型方法读取或更新。 |
| `Normals` | [FixedArray8](FixedArray8.md)<[FVector2](FVector2.md)> | 顶点数组 (逆时针序, 本地空间, 最多 8 个) |
| `Centroid` | [FVector2](FVector2.md) | 边法线数组 (外向, 与 Vertices 对应, 最多 8 个) |
| `Radius` | [FP](FP.md) | 几何质心 (本地空间) |
| `Count` | int | 圆角半径 (Q31.32, >= 0, > 0 为圆角多边形) |

### 方法参数总览

未检测到显式方法。

### 内部引用

[FP](FP.md), [FVector2](FVector2.md), [FixedArray8](FixedArray8.md), [UnionShape](UnionShape.md)
