# PolygonGeo_2

## 开头综述

- 类型: `struct`
- 命名空间: `CustomECS.Physics`
- 说明: 凸多边形几何 Slot 2。字段布局与 [PolygonGeo_0](PolygonGeo_0.md) 完全相同 (bit-exact 匹配 [Polygon](Polygon.md))。
- 源码位置:
  - [Components/ShapeGeoComponents.cs:243](../Components/ShapeGeoComponents.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `Vertices` | byte | 数据成员，供类型方法读取或更新。 |
| `Normals` | byte | 数据成员，供类型方法读取或更新。 |
| `CentroidY` | long CentroidX, | 数据成员，供类型方法读取或更新。 |
| `Radius` | long | 数据成员，供类型方法读取或更新。 |
| `Count` | int | 数据成员，供类型方法读取或更新。 |
| `Pad` | int | 数据成员，供类型方法读取或更新。 |

### 方法参数总览

未检测到显式方法。

### 内部引用

[Polygon](Polygon.md), [PolygonGeo_0](PolygonGeo_0.md)
