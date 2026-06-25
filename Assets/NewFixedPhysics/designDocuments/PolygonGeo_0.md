# PolygonGeo_0

## 开头综述

- 类型: `struct`
- 命名空间: `CustomECS.Physics`
- 说明: 凸多边形几何 Slot 0。存储在 Body Chunk SoA 列中 (InChunk)。 288B = Vertices(128B) + Normals(128B) + Centroid(16B) + Radius(8B) + Count(4B) + Pad(4B) 字段顺序与 [Polygon](Polygon.md) 结构体 bit-exact 一致, 以便 NarrowPhase buffer 路径零拷贝 cast。 Vertices/Normals 为 fixed byte 数组, 按 [FVector2](FVector2.md) (16B each) 解读, 最多 8 个。
- 源码位置:
  - [Components/ShapeGeoComponents.cs:209](../Components/ShapeGeoComponents.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `Vertices` | byte | 数据成员，供类型方法读取或更新。 |
| `Normals` | byte | 顶点数组 (逆时针序, 本地空间, 8 × [FVector2](FVector2.md) = 8 × 16B = 128B) |
| `CentroidX` | long | 边法线数组 (外向, 与 Vertices 对应, 8 × [FVector2](FVector2.md) = 128B) |
| `CentroidY` | long | 几何质心 X (Q31.32) |
| `Radius` | long | 几何质心 Y (Q31.32) |
| `Count` | int | 圆角半径 (Q31.32, > 0 为圆角多边形) |
| `Pad` | int | 实际顶点数 [3, 8] |

### 方法参数总览

未检测到显式方法。

### 内部引用

[FVector2](FVector2.md), [Polygon](Polygon.md)
