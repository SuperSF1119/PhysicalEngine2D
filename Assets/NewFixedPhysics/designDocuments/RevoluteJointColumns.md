# RevoluteJointColumns

## 开头综述

- 类型: `class`
- 命名空间: `CustomECS.Physics`
- 说明: Revolute 关节类型特有列: 2D 线性锚点约束 + 角弹簧/马达/极限。 功能: Prepare/WarmStart/Solve — 完整铰链约束 (4 块顺序叠加)。
- 源码位置:
  - [Stores/JointStore.cs:414](../Stores/JointStore.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `LocalAnchorAX` | int | 数据成员，供类型方法读取或更新。 |
| `LocalAnchorAY` | int | 数据成员，供类型方法读取或更新。 |
| `LocalAnchorBX` | int | 数据成员，供类型方法读取或更新。 |
| `LocalAnchorBY` | int | 数据成员，供类型方法读取或更新。 |
| `RefAngle` | int | 数据成员，供类型方法读取或更新。 |
| `LowerAngle` | int | 数据成员，供类型方法读取或更新。 |
| `UpperAngle` | int | 数据成员，供类型方法读取或更新。 |
| `MotorSpeed` | int | 数据成员，供类型方法读取或更新。 |
| `MaxMotorTorque` | int | 数据成员，供类型方法读取或更新。 |
| `Hertz` | int | 数据成员，供类型方法读取或更新。 |
| `DampingRatio` | int | 数据成员，供类型方法读取或更新。 |
| `EnableSpring` | int | 数据成员，供类型方法读取或更新。 |
| `EnableLimit` | int | 数据成员，供类型方法读取或更新。 |
| `EnableMotor` | int | 数据成员，供类型方法读取或更新。 |
| `AnchorAX` | int | 数据成员，供类型方法读取或更新。 |
| `AnchorAY` | int | 数据成员，供类型方法读取或更新。 |
| `AnchorBX` | int | 数据成员，供类型方法读取或更新。 |
| `AnchorBY` | int | 数据成员，供类型方法读取或更新。 |
| `DeltaCenterX` | int | 数据成员，供类型方法读取或更新。 |
| `DeltaCenterY` | int | 数据成员，供类型方法读取或更新。 |
| `DeltaAngle` | int | 数据成员，供类型方法读取或更新。 |
| `AxialMass` | int | 数据成员，供类型方法读取或更新。 |
| `SpringSoftBias` | int | 数据成员，供类型方法读取或更新。 |
| `SpringSoftMassScale` | int | 数据成员，供类型方法读取或更新。 |
| `SpringSoftImpulseScale` | int | 数据成员，供类型方法读取或更新。 |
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
