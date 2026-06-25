# ContactBeginTouchEvent

## 开头综述

- 类型: `struct`
- 命名空间: `CustomECS.Physics`
- 说明: 两个非 Sensor 形状从非接触变为接触时产生。 仅当至少一方 shape 设置了 EnableContactEvents 标志时产生。 大小: 16B (2 × [ShapeHandle](ShapeHandle.md) 8B)
- 源码位置:
  - [Events/EventTypes.cs:64](../Events/EventTypes.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `ShapeA` | [ShapeHandle](ShapeHandle.md) | 数据成员，供类型方法读取或更新。 |
| `ShapeB` | [ShapeHandle](ShapeHandle.md) | 碰撞对 Shape A 的句柄 |

### 方法参数总览

未检测到显式方法。

### 内部引用

[ShapeHandle](ShapeHandle.md)
