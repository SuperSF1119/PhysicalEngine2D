# PrismaticJointCreateDesc

## 开头综述

- 类型: `struct`
- 命名空间: `CustomECS.Physics`
- 说明: 棱柱关节: 滑动轴在 BodyA 局部空间单位向量 (不必预先归一化, 创建时归一化)。 功能: `CreatePrismaticJoint`。
- 源码位置:
  - [Joints/JointLifecycle.cs:93](../Joints/JointLifecycle.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `BodyA` | [BodyHandle](BodyHandle.md) | 数据成员，供类型方法读取或更新。 |
| `BodyB` | [BodyHandle](BodyHandle.md) | 数据成员，供类型方法读取或更新。 |
| `LocalAxisX` | [FP](FP.md) | 数据成员，供类型方法读取或更新。 |
| `LocalAxisY` | [FP](FP.md) | BodyA 局部空间的滑动轴方向 (创建时归一化)。 |
| `LocalAnchorAx` | [FP](FP.md) | BodyA 局部空间的滑动轴方向 Y。 |
| `LocalAnchorAy` | [FP](FP.md) | 数据成员，供类型方法读取或更新。 |
| `LocalAnchorBx` | [FP](FP.md) | 数据成员，供类型方法读取或更新。 |
| `LocalAnchorBy` | [FP](FP.md) | 数据成员，供类型方法读取或更新。 |
| `ReferenceAngle` | [FP](FP.md) | 数据成员，供类型方法读取或更新。 |
| `LockCurrentAngle` | bool | 手动指定参考角 (弧度); 若 LockCurrentAngle 为 true 则忽略。 |
| `EnableLimit` | bool | true 时从当前姿态计算参考角。 |
| `LowerTranslation` | [FP](FP.md) | 启用轴向平移限制。 |
| `UpperTranslation` | [FP](FP.md) | 平移下限 (沿轴正方向的负偏移)。 |
| `EnableMotor` | bool | 平移上限。 |
| `MotorSpeed` | [FP](FP.md) | 启用轴向马达。 |
| `MaxMotorForce` | [FP](FP.md) | 马达目标速度 (m/s, 沿轴)。 |
| `EnableSpring` | bool | 马达最大力 (N)。 |
| `Hertz` | [FP](FP.md) | 启用轴向弹簧。 |
| `DampingRatio` | [FP](FP.md) | 轴向弹簧频率 (Hz, 0 表示刚性)。 |
| `CollideConnected` | bool | 轴向弹簧阻尼比。 |

### 方法参数总览

未检测到显式方法。

### 内部引用

[BodyHandle](BodyHandle.md), [FP](FP.md)
