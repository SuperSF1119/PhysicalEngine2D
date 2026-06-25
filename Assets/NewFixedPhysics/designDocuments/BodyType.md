# BodyType

## 开头综述

- 类型: `enum`
- 命名空间: `CustomECS.Physics`
- 说明: 刚体类型。决定了 Body 在物理模拟中的行为。 Dynamic: 完全受力/碰撞/约束驱动 (质量 > 0) Kinematic: 用户直接设定速度驱动, 不受力和碰撞影响, 但会推动 Dynamic body Static: 不移动, 不参与速度积分, 不参与 [Island](Island.md) 构建, 零逆质量 对标 Box2D v3 b2BodyType。
- 源码位置:
  - [Components/PhysicsEnums.cs:20](../Components/PhysicsEnums.cs)

### 字段与属性概览

未检测到显式字段或属性。

### 方法参数总览

未检测到显式方法。

### 内部引用

[Island](Island.md)
