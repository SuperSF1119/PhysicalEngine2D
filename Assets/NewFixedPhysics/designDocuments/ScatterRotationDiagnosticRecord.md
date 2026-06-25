# ScatterRotationDiagnosticRecord

## 开头综述

- 类型: `struct`
- 命名空间: `CustomECS.Physics`
- 说明: 值类型数据结构，通常用于 Burst/Job/ECS 热路径数据传递。
- 源码位置:
  - [Systems/PhysicsSystemGroup.cs:235](../Systems/PhysicsSystemGroup.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `ReasonFlags` | int | 数据成员，供类型方法读取或更新。 |
| `EntityIndex` | int | 数据成员，供类型方法读取或更新。 |
| `SimIndex` | int | 数据成员，供类型方法读取或更新。 |
| `ArchetypeIndex` | int | 数据成员，供类型方法读取或更新。 |
| `ChunkIndex` | int | 数据成员，供类型方法读取或更新。 |
| `Row` | int | 数据成员，供类型方法读取或更新。 |
| `OldRotC` | long | 数据成员，供类型方法读取或更新。 |
| `OldRotS` | long | 数据成员，供类型方法读取或更新。 |
| `OldLenSq` | long | 数据成员，供类型方法读取或更新。 |
| `DeltaRotC` | long | 数据成员，供类型方法读取或更新。 |
| `DeltaRotS` | long | 数据成员，供类型方法读取或更新。 |
| `DeltaLenSq` | long | 数据成员，供类型方法读取或更新。 |
| `ComposedRotC` | long | 数据成员，供类型方法读取或更新。 |
| `ComposedRotS` | long | 数据成员，供类型方法读取或更新。 |
| `ComposedLenSq` | long | 数据成员，供类型方法读取或更新。 |
| `FinalRotC` | long | 数据成员，供类型方法读取或更新。 |
| `FinalRotS` | long | 数据成员，供类型方法读取或更新。 |
| `FinalLenSq` | long | 数据成员，供类型方法读取或更新。 |
| `PosX` | long | 数据成员，供类型方法读取或更新。 |
| `PosY` | long | 数据成员，供类型方法读取或更新。 |
| `DeltaPosX` | long | 数据成员，供类型方法读取或更新。 |
| `DeltaPosY` | long | 数据成员，供类型方法读取或更新。 |
| `AngularVelocity` | long | 数据成员，供类型方法读取或更新。 |

### 方法参数总览

未检测到显式方法。

### 内部引用

未检测到与其他 NewFixedPhysics 类型的直接引用。
