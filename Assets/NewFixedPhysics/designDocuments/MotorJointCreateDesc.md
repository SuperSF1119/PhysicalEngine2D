# MotorJointCreateDesc

## 开头综述

- 类型: `struct`
- 命名空间: `CustomECS.Physics`
- 说明: 马达关节: 驱动 BodyB 相对于 BodyA 到达指定线性/角度偏移, 带力/扭矩限制。 功能: `CreateMotorJoint`。
- 源码位置:
  - [Joints/JointLifecycle.cs:194](../Joints/JointLifecycle.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `BodyA` | [BodyHandle](BodyHandle.md) | 数据成员，供类型方法读取或更新。 |
| `BodyB` | [BodyHandle](BodyHandle.md) | 数据成员，供类型方法读取或更新。 |
| `LinearOffsetX` | [FP](FP.md) | 数据成员，供类型方法读取或更新。 |
| `LinearOffsetY` | [FP](FP.md) | 目标线性偏移 X (BodyA 局部空间)。 |
| `AngularOffset` | [FP](FP.md) | 目标线性偏移 Y (BodyA 局部空间)。 |
| `MaxForce` | [FP](FP.md) | 目标角度偏移 (弧度, B 相对 A)。 |
| `MaxTorque` | [FP](FP.md) | 最大线性力 (N)。 |
| `CorrectionFactor` | [FP](FP.md) | 最大扭矩 (N·m)。 |
| `CollideConnected` | bool | 位置校正系数 (0~1, 推荐 0.3~0.8)。 |

### 方法参数总览

未检测到显式方法。

### 内部引用

[BodyHandle](BodyHandle.md), [FP](FP.md)
