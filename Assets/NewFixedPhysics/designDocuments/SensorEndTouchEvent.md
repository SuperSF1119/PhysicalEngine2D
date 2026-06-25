# SensorEndTouchEvent

## 开头综述

- 类型: `struct`
- 命名空间: `CustomECS.Physics`
- 说明: Sensor 形状与 Visitor 形状从重叠变为分离时产生。 也在 shape/body 销毁时为活跃重叠补发。 大小: 16B (2 × [ShapeHandle](ShapeHandle.md) 8B)
- 源码位置:
  - [Events/EventTypes.cs:163](../Events/EventTypes.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `SensorShapeId` | [ShapeHandle](ShapeHandle.md) | 数据成员，供类型方法读取或更新。 |
| `VisitorShapeId` | [ShapeHandle](ShapeHandle.md) | Sensor 方 Shape 句柄 |

### 方法参数总览

未检测到显式方法。

### 内部引用

[ShapeHandle](ShapeHandle.md)
