# PreADiagnosticRecord

## 开头综述

- 类型: `struct`
- 命名空间: `CustomECS.Physics`
- 说明: 值类型数据结构，通常用于 Burst/Job/ECS 热路径数据传递。
- 源码位置:
  - [BroadPhase/FatAABBComputeJob.cs:37](../BroadPhase/FatAABBComputeJob.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `Reason` | int | 数据成员，供类型方法读取或更新。 |
| `PackedShapeId` | int | 数据成员，供类型方法读取或更新。 |
| `EntityIndex` | int | 数据成员，供类型方法读取或更新。 |
| `SlotIndex` | int | 数据成员，供类型方法读取或更新。 |
| `CellTrackerId` | int | 数据成员，供类型方法读取或更新。 |
| `TreeType` | int | 数据成员，供类型方法读取或更新。 |
| `Row` | int | 数据成员，供类型方法读取或更新。 |
| `ChunkIndex` | int | 数据成员，供类型方法读取或更新。 |
| `NewCellCount` | int | 数据成员，供类型方法读取或更新。 |
| `OldCellCount` | int | 数据成员，供类型方法读取或更新。 |
| `NewMinCX` | int | 数据成员，供类型方法读取或更新。 |
| `NewMaxCX` | int | 数据成员，供类型方法读取或更新。 |
| `NewMinCY` | int | 数据成员，供类型方法读取或更新。 |
| `NewMaxCY` | int | 数据成员，供类型方法读取或更新。 |
| `FatMinX` | int | 数据成员，供类型方法读取或更新。 |
| `FatMinY` | int | 数据成员，供类型方法读取或更新。 |
| `FatMaxX` | int | 数据成员，供类型方法读取或更新。 |
| `FatMaxY` | int | 数据成员，供类型方法读取或更新。 |
| `WorldMinX` | int | 数据成员，供类型方法读取或更新。 |
| `WorldMinY` | int | 数据成员，供类型方法读取或更新。 |
| `WorldMaxX` | int | 数据成员，供类型方法读取或更新。 |
| `WorldMaxY` | int | 数据成员，供类型方法读取或更新。 |
| `LocalMinX` | int | 数据成员，供类型方法读取或更新。 |
| `LocalMinY` | int | 数据成员，供类型方法读取或更新。 |
| `LocalMaxX` | int | 数据成员，供类型方法读取或更新。 |
| `LocalMaxY` | int | 数据成员，供类型方法读取或更新。 |
| `PosXRaw` | long | 数据成员，供类型方法读取或更新。 |
| `PosYRaw` | long | 数据成员，供类型方法读取或更新。 |
| `RotCRaw` | long | 数据成员，供类型方法读取或更新。 |
| `RotSRaw` | long | 数据成员，供类型方法读取或更新。 |
| `PosXQ16` | int | 数据成员，供类型方法读取或更新。 |
| `PosYQ16` | int | 数据成员，供类型方法读取或更新。 |
| `RotCQ16` | int | 数据成员，供类型方法读取或更新。 |
| `RotSQ16` | int | 数据成员，供类型方法读取或更新。 |

### 方法参数总览

未检测到显式方法。

### 内部引用

未检测到与其他 NewFixedPhysics 类型的直接引用。
