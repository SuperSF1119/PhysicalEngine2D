# SensorFields

## 开头综述

- 类型: `class`
- 命名空间: `CustomECS.Physics`
- 说明: Sensor SoA 字段索引常量。通过 [SensorStore](SensorStore.md).Block.GetArrayRaw(fieldIndex) 访问。 Group A: 身份标识 (Flags, ShapeIndex, BodyEntityIndex, ShapeGeneration)。 Group B: 帧级标记 (HasChanges)。 双缓冲 Overlaps1/Overlaps2 由 [SensorStore](SensorStore.md) 独立管理 (变长列表, 不适合 SideStoreBlock)。
- 源码位置:
  - [Stores/SensorStore.cs:176](../Stores/SensorStore.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `Flags` | int | 数据成员，供类型方法读取或更新。 |
| `FlagAlive` | int | Sensor 状态标志 (int, 4B)。位定义见下方常量。 |
| `FlagEnableEvents` | int | 槽位活跃标记 (bit 0)。非零表示已分配, 0 表示 FreeList 空槽。 |
| `ShapeIndex` | int | 启用 SensorBegin/End 事件 (bit 1)。 来源: [ShapeBPFlags](ShapeBPFlags.md).EnableSensorEvents。仅 FlagAlive \| FlagEnableEvents 同时置位时 [EventCollectionSystem](EventCollectionSystem.md) 才会为该 sensor 产生 Begin/End 事件。 未启用事件的 sensor 仍被 [SensorStore](SensorStore.md) 跟踪 ([MergeSensorsJob](MergeSensorsJob.md) 正常 merge), 但不产生用户事件。 |
| `BodyEntityIndex` | int | 该 Sensor 的 PackedShapeId (int, 4B): EntityIndex(24)\|SlotIndex(8)。 写入: CreateSensor; 读取: [EventCollectorJob](EventCollectorJob.md) 构造 [ShapeHandle](ShapeHandle.md)。 |
| `ShapeGeneration` | int | 该 Sensor 所属 Body 的 ECS EntityIndex (int, 4B)。 写入: CreateSensor; 读取: [EventCollectorJob](EventCollectorJob.md) 构造 [ShapeHandle](ShapeHandle.md) (WorldIndex 来源)。 |
| `HasChanges` | int | Shape 代际版本号 (int, 4B, 仅低 16 位有效)。 写入: CreateSensor; 读取: [EventCollectorJob](EventCollectorJob.md) 悬空检测。 存为 int 以满足 SideStoreBlock 最小 4B 对齐。 |
| `FieldCount` | int | 当前帧是否有重叠变更 (int, 4B, 0 或 1)。 写入: MergeSensorJob (Overlaps1 != Overlaps2 时设 1); 读取: [EventCollectorJob](EventCollectorJob.md) 仅处理 HasChanges==1 的 Sensor。 存为 int 以满足 SideStoreBlock 最小 4B 对齐。 |
| `ElemSizes` | int[] | 当前字段总数。 |

### 方法参数总览

未检测到显式方法。

### 内部引用

[EventCollectionSystem](EventCollectionSystem.md), [EventCollectorJob](EventCollectorJob.md), [MergeSensorsJob](MergeSensorsJob.md), [SensorStore](SensorStore.md), [ShapeBPFlags](ShapeBPFlags.md), [ShapeHandle](ShapeHandle.md)
