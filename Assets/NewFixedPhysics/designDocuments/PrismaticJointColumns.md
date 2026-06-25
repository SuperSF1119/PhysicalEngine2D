# PrismaticJointColumns

## 开头综述

- 类型: `class`
- 命名空间: `CustomECS.Physics`
- 说明: Prismatic 关节类型特有列: 轴向弹簧/马达/极限 + 垂直+角度 2x2 联合约束。 功能: Prepare/WarmStart/Solve — 完整棱柱约束 (4 块顺序叠加)。
- 源码位置:
  - [Stores/JointStore.cs:457](../Stores/JointStore.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `LocalAxisX` | int | 数据成员，供类型方法读取或更新。 |
| `LocalAxisY` | int | 数据成员，供类型方法读取或更新。 |
| `LocalAnchorAX` | int | 数据成员，供类型方法读取或更新。 |
| `LocalAnchorAY` | int | 数据成员，供类型方法读取或更新。 |
| `LocalAnchorBX` | int | 数据成员，供类型方法读取或更新。 |
| `LocalAnchorBY` | int | 数据成员，供类型方法读取或更新。 |
| `ReferenceAngle` | int | 数据成员，供类型方法读取或更新。 |
| `LowerTranslation` | int | 数据成员，供类型方法读取或更新。 |
| `UpperTranslation` | int | 数据成员，供类型方法读取或更新。 |
| `MotorSpeed` | int | 数据成员，供类型方法读取或更新。 |
| `MaxMotorForce` | int | 数据成员，供类型方法读取或更新。 |
| `Hertz` | int | 数据成员，供类型方法读取或更新。 |
| `DampingRatio` | int | 数据成员，供类型方法读取或更新。 |
| `EnableSpring` | int | 数据成员，供类型方法读取或更新。 |
| `EnableLimit` | int | 数据成员，供类型方法读取或更新。 |
| `EnableMotor` | int | 数据成员，供类型方法读取或更新。 |
| `AnchorAX` | int | 数据成员，供类型方法读取或更新。 |
| `AnchorAY` | int | 数据成员，供类型方法读取或更新。 |
| `AnchorBX` | int | 数据成员，供类型方法读取或更新。 |
| `AnchorBY` | int | 数据成员，供类型方法读取或更新。 |
| `AxisAX` | int | 数据成员，供类型方法读取或更新。 |
| `AxisAY` | int | 数据成员，供类型方法读取或更新。 |
| `DeltaCenterX` | int | 数据成员，供类型方法读取或更新。 |
| `DeltaCenterY` | int | 数据成员，供类型方法读取或更新。 |
| `DeltaAngle` | int | 数据成员，供类型方法读取或更新。 |
| `AxialMass` | int | 数据成员，供类型方法读取或更新。 |
| `SpringSoftBias` | int | 数据成员，供类型方法读取或更新。 |
| `SpringSoftMassScale` | int | 数据成员，供类型方法读取或更新。 |
| `SpringSoftImpulseScale` | int | 数据成员，供类型方法读取或更新。 |
| `Ux` | int | 数据成员，供类型方法读取或更新。 |
| `Uy` | int | 数据成员，供类型方法读取或更新。 |
| `InvK` | int | 数据成员，供类型方法读取或更新。 |
| `Bias` | int | 数据成员，供类型方法读取或更新。 |
| `ImpulseX` | int | 数据成员，供类型方法读取或更新。 |
| `ImpulseY` | int | 数据成员，供类型方法读取或更新。 |
| `SpringImpulse` | int | 数据成员，供类型方法读取或更新。 |
| `MotorImpulse` | int | 数据成员，供类型方法读取或更新。 |
| `LowerImpulse` | int | 数据成员，供类型方法读取或更新。 |
| `UpperImpulse` | int | 数据成员，供类型方法读取或更新。 |

### 方法参数总览

未检测到显式方法。

### 内部引用

未检测到与其他 NewFixedPhysics 类型的直接引用。
