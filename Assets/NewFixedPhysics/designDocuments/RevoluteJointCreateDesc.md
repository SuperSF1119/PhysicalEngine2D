# RevoluteJointCreateDesc

## 开头综述

- 类型: `struct`
- 命名空间: `CustomECS.Physics`
- 说明: 铰链关节创建参数: 锁定相对转角为创建时的 `RelativeAngle` (若  为 true 则忽略 )。 功能: `CreateRevoluteJoint`。
- 源码位置:
  - [Joints/JointLifecycle.cs:56](../Joints/JointLifecycle.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `BodyA` | [BodyHandle](BodyHandle.md) | 数据成员，供类型方法读取或更新。 |
| `BodyB` | [BodyHandle](BodyHandle.md) | 数据成员，供类型方法读取或更新。 |
| `LocalAnchorAx` | [FP](FP.md) | 数据成员，供类型方法读取或更新。 |
| `LocalAnchorAy` | [FP](FP.md) | 数据成员，供类型方法读取或更新。 |
| `LocalAnchorBx` | [FP](FP.md) | 数据成员，供类型方法读取或更新。 |
| `LocalAnchorBy` | [FP](FP.md) | 数据成员，供类型方法读取或更新。 |
| `ReferenceAngle` | [FP](FP.md) | 数据成员，供类型方法读取或更新。 |
| `LockCurrentAngle` | bool | 手动指定参考相对角 (弧度)。 |
| `EnableLimit` | bool | true 时从当前姿态读取参考角, 忽略 ReferenceAngle。 |
| `LowerAngle` | [FP](FP.md) | 启用角度限制。 |
| `UpperAngle` | [FP](FP.md) | 角度下限 (弧度, 需 ≤ UpperAngle)。 |
| `EnableMotor` | bool | 角度上限 (弧度)。 |
| `MotorSpeed` | [FP](FP.md) | 启用角速度马达。 |
| `MaxMotorTorque` | [FP](FP.md) | 马达目标角速度 (rad/s)。 |
| `EnableSpring` | bool | 马达最大扭矩 (N·m)。 |
| `Hertz` | [FP](FP.md) | 启用角弹簧 (Hertz/DampingRatio 柔性角约束)。 |
| `DampingRatio` | [FP](FP.md) | 角弹簧频率 (Hz, 0 表示刚性)。 |
| `CollideConnected` | bool | 角弹簧阻尼比 (通常 0.5~1)。 |

### 方法参数总览

未检测到显式方法。

### 内部引用

[BodyHandle](BodyHandle.md), [FP](FP.md)
