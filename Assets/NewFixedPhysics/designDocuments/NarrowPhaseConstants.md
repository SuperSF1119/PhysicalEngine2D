# NarrowPhaseConstants

## 开头综述

- 类型: `class`
- 命名空间: `CustomECS.Physics`
- 说明: 几何 Blob 最大尺寸常量。等于 [Polygon](Polygon.md) 的 SoA 尺寸 (288B, 8 顶点 + 8 法线 + 辅助数据)。 所有 [ShapeType](ShapeType.md) 的几何数据都以此大小为步长存储在 GeometryBlobs 中。
- 源码位置:
  - [BroadPhase/TransientNarrowPhaseBuffers.cs:25](../BroadPhase/TransientNarrowPhaseBuffers.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `MaxGeoSize` | int | 数据成员，供类型方法读取或更新。 |
| `DefaultMaxShapesPerCell` | int | 每个去重 Shape 的最大几何 Blob 大小 (字节)。 = [Polygon](Polygon.md) 的 InChunk 大小 = 288B (8 vertices × 16B + 8 normals × 16B + centroid + radius)。 |
| `DefaultMaxPairsPerCell` | int | 默认每 Cell 最大 unique shape 容量 (初始值, 溢出后翻倍)。 |

### 方法参数总览

未检测到显式方法。

### 内部引用

[Polygon](Polygon.md), [ShapeType](ShapeType.md)
