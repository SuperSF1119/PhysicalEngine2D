# CircleGeo_1

## 开头综述

- 类型: `struct`
- 命名空间: `CustomECS.Physics`
- 说明: 圆形几何 Slot 1。多 Shape Body (如 Circle2Body) 的第二个圆形。 字段布局与 [CircleGeo_0](CircleGeo_0.md) 完全相同, 独立类型用于 Archetype 区分。
- 源码位置:
  - [Components/ShapeGeoComponents.cs:43](../Components/ShapeGeoComponents.cs)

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

[CircleGeo_0](CircleGeo_0.md)
