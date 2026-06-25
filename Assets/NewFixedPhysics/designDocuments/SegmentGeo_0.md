# SegmentGeo_0

## 开头综述

- 类型: `struct`
- 命名空间: `CustomECS.Physics`
- 说明: 线段几何 Slot 0。存储在 Body Chunk SoA 列中 (InChunk)。 32B = Point1(16B) + Point2(16B)
- 源码位置:
  - [Components/ShapeGeoComponents.cs:158](../Components/ShapeGeoComponents.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `Point1X` | long | 数据成员，供类型方法读取或更新。 |
| `Point1Y` | long | 端点 1 X (本地空间, Q31.32) |
| `Point2X` | long | 端点 1 Y (本地空间, Q31.32) |
| `Point2Y` | long | 端点 2 X (本地空间, Q31.32) |

### 方法参数总览

未检测到显式方法。

### 内部引用

未检测到与其他 NewFixedPhysics 类型的直接引用。
