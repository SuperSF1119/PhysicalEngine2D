# CircleGeo_0

## 开头综述

- 类型: `struct`
- 命名空间: `CustomECS.Physics`
- 说明: 圆形几何 Slot 0。存储在 Body Chunk SoA 列中 (InChunk)。 32B = CenterX(8B) + CenterY(8B) + Radius(8B) + RadiusSq(8B)
- 源码位置:
  - [Components/ShapeGeoComponents.cs:26](../Components/ShapeGeoComponents.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `CenterX` | long | 数据成员，供类型方法读取或更新。 |
| `CenterY` | long | 圆心 X (本地空间, Q31.32) |
| `Radius` | long | 圆心 Y (本地空间, Q31.32) |
| `RadiusSq` | long | 半径 (Q31.32) |

### 方法参数总览

未检测到显式方法。

### 内部引用

未检测到与其他 NewFixedPhysics 类型的直接引用。
