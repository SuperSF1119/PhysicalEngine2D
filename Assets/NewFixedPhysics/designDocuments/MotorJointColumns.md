# MotorJointColumns

## 开头综述

- 类型: `class`
- 命名空间: `CustomECS.Physics`
- 说明: Motor 关节类型特有列: 线性+角度位置偏移驱动 + 力/扭矩限制。 功能: Prepare/WarmStart/Solve — 位置级别 2D 线性+角度驱动。
- 源码位置:
  - [Stores/JointStore.cs:591](../Stores/JointStore.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `LinearOffsetX` | int | 数据成员，供类型方法读取或更新。 |
| `LinearOffsetY` | int | 数据成员，供类型方法读取或更新。 |
| `AngularOffset` | int | 数据成员，供类型方法读取或更新。 |
| `MaxForce` | int | 数据成员，供类型方法读取或更新。 |
| `MaxTorque` | int | 数据成员，供类型方法读取或更新。 |
| `CorrectionFactor` | int | 数据成员，供类型方法读取或更新。 |
| `AnchorAX` | int | 数据成员，供类型方法读取或更新。 |
| `AnchorAY` | int | 数据成员，供类型方法读取或更新。 |
| `AnchorBX` | int | 数据成员，供类型方法读取或更新。 |
| `AnchorBY` | int | 数据成员，供类型方法读取或更新。 |
| `DeltaCenterX` | int | 数据成员，供类型方法读取或更新。 |
| `DeltaCenterY` | int | 数据成员，供类型方法读取或更新。 |
| `DeltaAngle` | int | 数据成员，供类型方法读取或更新。 |
| `AngularMass` | int | 数据成员，供类型方法读取或更新。 |
| `LinearMassXX` | int | 数据成员，供类型方法读取或更新。 |
| `LinearMassXY` | int | 数据成员，供类型方法读取或更新。 |
| `LinearMassYY` | int | 数据成员，供类型方法读取或更新。 |
| `LinearImpulseX` | int | 数据成员，供类型方法读取或更新。 |
| `LinearImpulseY` | int | 数据成员，供类型方法读取或更新。 |
| `AngularImpulse` | int | 数据成员，供类型方法读取或更新。 |

### 方法参数总览

未检测到显式方法。

### 内部引用

未检测到与其他 NewFixedPhysics 类型的直接引用。
