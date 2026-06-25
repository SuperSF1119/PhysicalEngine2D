# ChainSegGeo_0

## 开头综述

- 类型: `struct`
- 命名空间: `CustomECS.Physics`
- 说明: 链段几何 Slot 0。存储在 Body Chunk SoA 列中 (InChunk)。 96B = Ghost1(16B) + Point1(16B) + Point2(16B) + Ghost2(16B) + ChainId(4B) + Pad(4B) + Direction(16B) + Length(8B)
- 源码位置:
  - [Components/ShapeGeoComponents.cs:277](../Components/ShapeGeoComponents.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `Ghost1X` | long | 数据成员，供类型方法读取或更新。 |
| `Ghost1Y` | long | Ghost 顶点 1 X (前一段端点, Q31.32) |
| `Point1X` | long | Ghost 顶点 1 Y |
| `Point1Y` | long | 线段端点 1 X (Q31.32) |
| `Point2X` | long | 线段端点 1 Y |
| `Point2Y` | long | 线段端点 2 X (Q31.32) |
| `Ghost2X` | long | 线段端点 2 Y |
| `Ghost2Y` | long | Ghost 顶点 2 X (后一段端点, Q31.32) |
| `ChainId` | int | Ghost 顶点 2 Y |
| `Pad` | int | 所属 Chain 的 ID |
| `DirectionX` | long | 32B 对齐填充 |
| `DirectionY` | long | 归一化方向 Point1→Point2 X (Q31.32, 预计算) |
| `Length` | long | 归一化方向 Point1→Point2 Y (Q31.32, 预计算) |

### 方法参数总览

未检测到显式方法。

### 内部引用

未检测到与其他 NewFixedPhysics 类型的直接引用。
