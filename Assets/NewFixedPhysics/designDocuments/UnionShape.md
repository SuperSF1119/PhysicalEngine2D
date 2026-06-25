# UnionShape

## 开头综述

- 类型: `struct`
- 命名空间: `CustomECS.Physics`
- 说明: 形状几何数据联合体。所有形状类型共享同一内存区域。 大小由最大成员 [Polygon](Polygon.md) (~296B) 决定。实际类型由 [ShapeBP](ShapeBP.md).[ShapeType](ShapeType.md) 确定。 碰撞计算使用此联合体 (数据来源: [CellNarrowBuffer](CellNarrowBuffer.md) / CCD 直接构建 / WorldQuery)。 ECS 层使用 per-type 独立组件 (CircleGeo_N 等), 不直接使用 UnionShape。 功能: [ManifoldFunc](ManifoldFunc.md) 碰撞函数的统一输入类型。[CollideDispatch](CollideDispatch.md).Table 使用此类型。
- 源码位置:
  - [Collision/Shapes/ShapeTypes.cs:218](../Collision/Shapes/ShapeTypes.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `Circle` | [Circle](Circle.md) | 数据成员，供类型方法读取或更新。 |
| `Capsule` | [Capsule](Capsule.md) | 作为 [Circle](Circle.md) 解读 |
| `Segment` | [Segment](Segment.md) | 作为 [Capsule](Capsule.md) 解读 |
| `Polygon` | [Polygon](Polygon.md) | 作为 [Segment](Segment.md) 解读 |
| `ChainSegment` | [ChainSegment](ChainSegment.md) | 作为 [Polygon](Polygon.md) 解读 |

### 方法参数总览

未检测到显式方法。

### 内部引用

[Capsule](Capsule.md), [CellNarrowBuffer](CellNarrowBuffer.md), [ChainSegment](ChainSegment.md), [Circle](Circle.md), [CollideDispatch](CollideDispatch.md), [ManifoldFunc](ManifoldFunc.md), [Polygon](Polygon.md), [Segment](Segment.md), [ShapeBP](ShapeBP.md), [ShapeType](ShapeType.md)
