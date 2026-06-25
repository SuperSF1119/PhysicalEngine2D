# ContactEndTouchEvent

## 开头综述

- 类型: `struct`
- 命名空间: `CustomECS.Physics`
- 说明: 两个非 Sensor 形状从接触变为非接触时产生。 也在 shape/body 销毁时为活跃接触补发。 大小: 16B (2 × [ShapeHandle](ShapeHandle.md) 8B)
- 源码位置:
  - [Events/EventTypes.cs:86](../Events/EventTypes.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `ShapeA` | [ShapeHandle](ShapeHandle.md) | 数据成员，供类型方法读取或更新。 |
| `ShapeB` | [ShapeHandle](ShapeHandle.md) | 碰撞对 Shape A 的句柄 |

### 方法参数总览

未检测到显式方法。

### 内部引用

[ShapeHandle](ShapeHandle.md)
