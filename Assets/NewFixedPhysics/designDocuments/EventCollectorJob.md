# EventCollectorJob

## 开头综述

- 类型: `struct`
- 命名空间: `CustomECS.Physics`
- 说明: 管线步骤 #13 事件收集 Job (单线程, 确定性事件顺序)。 Phase 1: 遍历 [ContactStore](ContactStore.md) 产生 Contact begin/end/hit 事件。 Phase 2: 遍历 [SensorStore](SensorStore.md) 有变更的 Sensor, merge-sort 产生 Sensor begin/end 事件。 Fork-Join: 与 #14 [BodyMoveCollectorJob](BodyMoveCollectorJob.md) 并行, 写不同 NativeList 无冲突。
- 源码位置:
  - [Systems/EventCollectionSystem.cs:427](../Systems/EventCollectionSystem.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `ContactFlags` | int* | 非托管指针字段，需由创建和释放逻辑维护生命周期。 |
| `ContactPackedShapeIds` | int* | [ContactStore](ContactStore.md).Flags SoA (Phase 1 读+写瞬态标志清除) |
| `ContactManifolds` | byte* | [ContactStore](ContactStore.md).PackedShapeIds SoA |
| `ContactCapacity` | int | [ContactStore](ContactStore.md).Manifolds SoA (AoS, ManifoldSize per slot) |
| `HitThresholdRaw` | long | [ContactStore](ContactStore.md).Block.Capacity (FreeList 模式需全扫描) |
| `WorldIndex` | byte | Hit 事件冲量阈值 (Q31.32 RawValue) |
| `EntityStore` | EntityStore* | 世界索引 ([ShapeHandle](ShapeHandle.md) 构造用) |
| `Archetypes` | Archetype* | EntityStore 指针 (Revision 查询用) |
| `EventsPtr` | [EventBuffers](EventBuffers.md)* | Archetype 数组指针 (companion chunk 访问用) |
| `SensorStorePtr` | [SensorStore](SensorStore.md)* | [EventBuffers](EventBuffers.md) 指针 (Contact/Sensor/Hit 事件写入) |
| `SensorCapacity` | int | [SensorStore](SensorStore.md) 指针 (Phase 2 Sensor 事件源) |

### 方法参数总览

| 方法 | 参数 | 类型 | 注解 |
|---|---|---|---|
| [Execute](#execute) | 无 | 无 | 无 |

### 内部引用

[BodyMoveCollectorJob](BodyMoveCollectorJob.md), [ContactStore](ContactStore.md), [EventBuffers](EventBuffers.md), [SensorStore](SensorStore.md), [ShapeHandle](ShapeHandle.md)

## Execute

[SensorStore](SensorStore.md).Block.Capacity

- 签名:

```csharp
public void Execute()
```

- 源码位置: [Systems/EventCollectionSystem.cs:461](../Systems/EventCollectionSystem.cs)
- 返回值: 无返回值

### 入参

无

### 伪代码

1. 更新 `ref EventBuffers events`.
2. 如果满足 `ContactCapacity > 0 && ContactFlags != null`，进入条件分支。
3. 调用 `EventCollectionSystem.CollectContactEventsInternal(...)`.
4. 执行 `ContactFlags, ContactPackedShapeIds, ContactManifolds,`.
5. 执行 `ContactCapacity, HitThresholdRaw, WorldIndex,`.
6. 执行 `EntityStore, Archetypes, ref events);`.
7. 如果满足 `SensorCapacity > 0`，进入条件分支。
8. 调用 `EventCollectionSystem.CollectSensorEventsInternal(...)`.
9. 执行 `SensorStorePtr, WorldIndex, EntityStore, Archetypes, ref events);`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[EventBuffers](EventBuffers.md), [EventCollectionSystem](EventCollectionSystem.md)
