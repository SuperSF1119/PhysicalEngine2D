# WheelJointCreateDesc

## 开头综述

- 类型: `struct`
- 命名空间: `CustomECS.Physics`
- 说明: 车轮关节: 悬架轴 (BodyA 局部) + 锚点; 横向线约束 + 可选弹簧/马达/限制。 功能: `CreateWheelJoint`。
- 源码位置:
  - [Joints/JointLifecycle.cs:157](../Joints/JointLifecycle.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `BodyA` | [BodyHandle](BodyHandle.md) | 数据成员，供类型方法读取或更新。 |
| `BodyB` | [BodyHandle](BodyHandle.md) | 数据成员，供类型方法读取或更新。 |
| `LocalSuspensionAxisX` | [FP](FP.md) | 数据成员，供类型方法读取或更新。 |
| `LocalSuspensionAxisY` | [FP](FP.md) | BodyA 局部悬架轴方向 (创建时归一化)。 |
| `LocalAnchorAx` | [FP](FP.md) | BodyA 局部悬架轴方向 Y。 |
| `LocalAnchorAy` | [FP](FP.md) | 数据成员，供类型方法读取或更新。 |
| `LocalAnchorBx` | [FP](FP.md) | 数据成员，供类型方法读取或更新。 |
| `LocalAnchorBy` | [FP](FP.md) | 数据成员，供类型方法读取或更新。 |
| `EnableSpring` | bool | 数据成员，供类型方法读取或更新。 |
| `Hertz` | [FP](FP.md) | 启用悬架弹簧。 |
| `DampingRatio` | [FP](FP.md) | 悬架弹簧频率 (Hz)。 |
| `EnableLimit` | bool | 悬架弹簧阻尼比。 |
| `LowerTranslation` | [FP](FP.md) | 启用轴向平移限制。 |
| `UpperTranslation` | [FP](FP.md) | 沿轴平移下限。 |
| `EnableMotor` | bool | 沿轴平移上限。 |
| `MotorSpeed` | [FP](FP.md) | 启用旋转马达。 |
| `MaxMotorTorque` | [FP](FP.md) | 马达目标角速度 (rad/s)。 |
| `CollideConnected` | bool | 马达最大扭矩 (N·m)。 |

### 方法参数总览

未检测到显式方法。

### 内部引用

[BodyHandle](BodyHandle.md), [FP](FP.md)
