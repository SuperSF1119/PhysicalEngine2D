# CapsuleGeo_0

## 开头综述

- 类型: `struct`
- 命名空间: `CustomECS.Physics`
- 说明: 胶囊体几何 Slot 0。存储在 Body Chunk SoA 列中 (InChunk)。 64B = Center1(16B) + Center2(16B) + Radius(8B) + Direction(16B) + HalfLength(8B)
- 源码位置:
  - [Components/ShapeGeoComponents.cs:89](../Components/ShapeGeoComponents.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `Center1X` | long | 数据成员，供类型方法读取或更新。 |
| `Center1Y` | long | 端点 1 X (本地空间, Q31.32) |
| `Center2X` | long | 端点 1 Y (本地空间, Q31.32) |
| `Center2Y` | long | 端点 2 X (本地空间, Q31.32) |
| `Radius` | long | 端点 2 Y (本地空间, Q31.32) |
| `DirectionX` | long | 半径 (Q31.32) |
| `DirectionY` | long | 归一化方向 Center1→Center2 X (Q31.32, 预计算) |
| `HalfLength` | long | 归一化方向 Center1→Center2 Y (Q31.32, 预计算) |

### 方法参数总览

未检测到显式方法。

### 内部引用

未检测到与其他 NewFixedPhysics 类型的直接引用。
