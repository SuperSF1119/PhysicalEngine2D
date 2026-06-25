# WeldJointColumns

## 开头综述

- 类型: `class`
- 命名空间: `CustomECS.Physics`
- 说明: Weld 关节类型特有列: 线性/角度可配 [Softness](Softness.md) + 2x2 耦合线性约束 + 角约束。 功能: Prepare/WarmStart/Solve — 刚性或柔性焊接约束。
- 源码位置:
  - [Stores/JointStore.cs:508](../Stores/JointStore.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `LocalAnchorAX` | int | 数据成员，供类型方法读取或更新。 |
| `LocalAnchorAY` | int | 数据成员，供类型方法读取或更新。 |
| `LocalAnchorBX` | int | 数据成员，供类型方法读取或更新。 |
| `LocalAnchorBY` | int | 数据成员，供类型方法读取或更新。 |
| `RefAngle` | int | 数据成员，供类型方法读取或更新。 |
| `LinearHertz` | int | 数据成员，供类型方法读取或更新。 |
| `LinearDampingRatio` | int | 数据成员，供类型方法读取或更新。 |
| `AngularHertz` | int | 数据成员，供类型方法读取或更新。 |
| `AngularDampingRatio` | int | 数据成员，供类型方法读取或更新。 |
| `AnchorAX` | int | 数据成员，供类型方法读取或更新。 |
| `AnchorAY` | int | 数据成员，供类型方法读取或更新。 |
| `AnchorBX` | int | 数据成员，供类型方法读取或更新。 |
| `AnchorBY` | int | 数据成员，供类型方法读取或更新。 |
| `DeltaCenterX` | int | 数据成员，供类型方法读取或更新。 |
| `DeltaCenterY` | int | 数据成员，供类型方法读取或更新。 |
| `DeltaAngle` | int | 数据成员，供类型方法读取或更新。 |
| `AxialMass` | int | 数据成员，供类型方法读取或更新。 |
| `LinSoftBias` | int | 数据成员，供类型方法读取或更新。 |
| `LinSoftMassScale` | int | 数据成员，供类型方法读取或更新。 |
| `LinSoftImpulseScale` | int | 数据成员，供类型方法读取或更新。 |
| `AngSoftBias` | int | 数据成员，供类型方法读取或更新。 |
| `AngSoftMassScale` | int | 数据成员，供类型方法读取或更新。 |
| `AngSoftImpulseScale` | int | 数据成员，供类型方法读取或更新。 |
| `ImpulseX` | int | 数据成员，供类型方法读取或更新。 |
| `ImpulseY` | int | 数据成员，供类型方法读取或更新。 |
| `ImpulseA` | int | 数据成员，供类型方法读取或更新。 |

### 方法参数总览

未检测到显式方法。

### 内部引用

[Softness](Softness.md)
