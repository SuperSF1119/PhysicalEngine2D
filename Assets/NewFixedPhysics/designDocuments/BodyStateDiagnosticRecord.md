# BodyStateDiagnosticRecord

## 开头综述

- 类型: `struct`
- 命名空间: `CustomECS.Physics`
- 说明: 值类型数据结构，通常用于 Burst/Job/ECS 热路径数据传递。
- 源码位置:
  - [Systems/PhysicsSystemGroup.cs:364](../Systems/PhysicsSystemGroup.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `Stage` | int | 数据成员，供类型方法读取或更新。 |
| `SubStep` | int | 数据成员，供类型方法读取或更新。 |
| `ReasonFlags` | int | 数据成员，供类型方法读取或更新。 |
| `EntityIndex` | int | 数据成员，供类型方法读取或更新。 |
| `SimIndex` | int | 数据成员，供类型方法读取或更新。 |
| `IslandIndex` | int | 数据成员，供类型方法读取或更新。 |
| `LocalIndex` | int | 数据成员，供类型方法读取或更新。 |
| `SimPosX` | long | 数据成员，供类型方法读取或更新。 |
| `SimPosY` | long | 数据成员，供类型方法读取或更新。 |
| `SimRotC` | long | 数据成员，供类型方法读取或更新。 |
| `SimRotS` | long | 数据成员，供类型方法读取或更新。 |
| `SimRotLenSq` | long | 数据成员，供类型方法读取或更新。 |
| `DeltaPosX` | long | 数据成员，供类型方法读取或更新。 |
| `DeltaPosY` | long | 数据成员，供类型方法读取或更新。 |
| `DeltaRotC` | long | 数据成员，供类型方法读取或更新。 |
| `DeltaRotS` | long | 数据成员，供类型方法读取或更新。 |
| `DeltaRotLenSq` | long | 数据成员，供类型方法读取或更新。 |
| `VelocityX` | long | 数据成员，供类型方法读取或更新。 |
| `VelocityY` | long | 数据成员，供类型方法读取或更新。 |
| `AngularVelocity` | long | 数据成员，供类型方法读取或更新。 |

### 方法参数总览

未检测到显式方法。

### 内部引用

未检测到与其他 NewFixedPhysics 类型的直接引用。
