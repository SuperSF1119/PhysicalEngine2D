# MouseJointColumns

## 开头综述

- 类型: `class`
- 命名空间: `CustomECS.Physics`
- 说明: Mouse 关节类型特有列: 单 body (BodyB) 弹簧拖拽 + 角阻尼 + 力限制。 功能: Prepare/WarmStart/Solve — bodyB-only 2D 弹簧约束。
- 源码位置:
  - [Stores/JointStore.cs:623](../Stores/JointStore.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `TargetWorldX` | int | 数据成员，供类型方法读取或更新。 |
| `TargetWorldY` | int | 数据成员，供类型方法读取或更新。 |
| `LocalAnchorBX` | int | 数据成员，供类型方法读取或更新。 |
| `LocalAnchorBY` | int | 数据成员，供类型方法读取或更新。 |
| `Hertz` | int | 数据成员，供类型方法读取或更新。 |
| `DampingRatio` | int | 数据成员，供类型方法读取或更新。 |
| `MaxForce` | int | 数据成员，供类型方法读取或更新。 |
| `AnchorBX` | int | 数据成员，供类型方法读取或更新。 |
| `AnchorBY` | int | 数据成员，供类型方法读取或更新。 |
| `DeltaCenterX` | int | 数据成员，供类型方法读取或更新。 |
| `DeltaCenterY` | int | 数据成员，供类型方法读取或更新。 |
| `LinearMassXX` | int | 数据成员，供类型方法读取或更新。 |
| `LinearMassXY` | int | 数据成员，供类型方法读取或更新。 |
| `LinearMassYY` | int | 数据成员，供类型方法读取或更新。 |
| `LinSoftBias` | int | 数据成员，供类型方法读取或更新。 |
| `LinSoftMassScale` | int | 数据成员，供类型方法读取或更新。 |
| `LinSoftImpulseScale` | int | 数据成员，供类型方法读取或更新。 |
| `AngSoftBias` | int | 数据成员，供类型方法读取或更新。 |
| `AngSoftMassScale` | int | 数据成员，供类型方法读取或更新。 |
| `AngSoftImpulseScale` | int | 数据成员，供类型方法读取或更新。 |
| `ImpulseX` | int | 数据成员，供类型方法读取或更新。 |
| `ImpulseY` | int | 数据成员，供类型方法读取或更新。 |
| `AngularImpulse` | int | 数据成员，供类型方法读取或更新。 |

### 方法参数总览

未检测到显式方法。

### 内部引用

未检测到与其他 NewFixedPhysics 类型的直接引用。
