# MergeSensorsJob

## 开头综述

- 类型: `struct`
- 命名空间: `CustomECS.Physics`
- 说明: 合并所有 Cell 的 Sensor 输出到 [SensorStore](SensorStore.md)。单线程 IJob。 Phase 0: SwapAndClearOverlaps (交换双缓冲, 清空 Overlaps2)。 Phase 1: 遍历所有 Cell 的 SensorCandidate, 通过 SensorIndexMap 定位 sensor 槽位, 将 visitor 写入 Overlaps2。 Phase 2: 对每个活跃 sensor 的 Overlaps2 排序+去重, 比较 Overlaps1 设置 HasChanges。 对应文档: Docs/Modules/Infrastructure/[SensorStore](SensorStore.md).md §数据流
- 源码位置:
  - [NarrowPhase/MergeContactsJob.cs:346](../NarrowPhase/MergeContactsJob.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `CellOutputs` | [CellSensorOutput](CellSensorOutput.md)* | 非托管指针字段，需由创建和释放逻辑维护生命周期。 |
| `CellCount` | int | 所有 Cell 的 Sensor 输出 [CellCount] |
| `Store` | [SensorStore](SensorStore.md)* | Cell 总数 |
| `EntityStore` | EntityStore* | [SensorStore](SensorStore.md) (读写: SwapAndClear + Overlaps2 写入 + HasChanges 设置) |
| `Archetypes` | Archetype* | EntityStore (读取: [ShapeCold](ShapeCold.md).Revision → [SensorVisitor](SensorVisitor.md).Generation) |

### 方法参数总览

| 方法 | 参数 | 类型 | 注解 |
|---|---|---|---|
| [Execute](#execute) | 无 | 无 | 无 |
| [ListsChanged](#listschanged) | `a` | [SensorOverlapList](SensorOverlapList.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [ListsChanged](#listschanged) | `b` | [SensorOverlapList](SensorOverlapList.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [ReadShapeRevision](#readshaperevision) | `packedShapeId` | int | 句柄或标识，用于定位存储记录。 |

### 内部引用

[CellSensorOutput](CellSensorOutput.md), [SensorOverlapList](SensorOverlapList.md), [SensorStore](SensorStore.md), [SensorVisitor](SensorVisitor.md), [ShapeCold](ShapeCold.md)

## Execute

Archetype 数组 (读取: companion chunk → [ShapeCold](ShapeCold.md))

- 签名:

```csharp
public void Execute()
```

- 源码位置: [NarrowPhase/MergeContactsJob.cs:366](../NarrowPhase/MergeContactsJob.cs)
- 返回值: 无返回值

### 入参

无

### 伪代码

1. 调用 `SwapAndClearOverlaps(...)`.
2. 循环处理 `for (int c = 0; c < CellCount; c++)`.
3. 更新 `ref var output`.
4. 循环处理 `for (int i = 0; i < output.Count; i++)`.
5. 更新 `int shapeIdA`.
6. 更新 `int shapeIdB`.
7. 执行 `int sensorSlot;`.
8. 执行 `int visitorPackedId;`.
9. 如果满足 `Store->SensorIndexMap.TryGetValue(shapeIdA, out sensorSlot)`，进入条件分支。
10. 更新 `visitorPackedId`.
11. 调用 `if(...)`.
12. 更新 `visitorPackedId`.
13. 执行 `else`.
14. 执行 `continue;`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[SensorFields](SensorFields.md), [SensorVisitor](SensorVisitor.md), [ShapeCold](ShapeCold.md)

## ListsChanged

- 签名:

```csharp
static bool ListsChanged(ref SensorOverlapList a, ref SensorOverlapList b)
```

- 源码位置: [NarrowPhase/MergeContactsJob.cs:433](../NarrowPhase/MergeContactsJob.cs)
- 返回值: `bool`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `a` | ref [SensorOverlapList](SensorOverlapList.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| `b` | ref [SensorOverlapList](SensorOverlapList.md) | `ref` 参数，方法会直接读写调用方传入的值。 |

### 伪代码

1. 如果满足 `a.Length != b.Length`，进入条件分支。
2. 循环处理 `for (int i = 0; i < a.Length; i++)`.
3. 如果满足 `if (a.Ptr[i].ShapeIndex != b.Ptr[i].ShapeIndex ||`，进入条件分支。
4. 更新 `a.Ptr[i].Generation !`.
5. 返回 `true`.
6. 返回 `false`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[SensorOverlapList](SensorOverlapList.md)

## ReadShapeRevision

- 签名:

```csharp
ushort ReadShapeRevision(int packedShapeId)
```

- 源码位置: [NarrowPhase/MergeContactsJob.cs:450](../NarrowPhase/MergeContactsJob.cs)
- 返回值: `ushort`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `packedShapeId` | int | 句柄或标识，用于定位存储记录。 |

### 伪代码

1. 更新 `int entityIndex`.
2. 更新 `int slotIndex`.
3. 更新 `EntityInfo* info`.
4. 如果满足 `info->ArchetypeIndex < 0`，进入条件分支。
5. 更新 `Archetype* arch`.
6. 更新 `ArchetypeChunk chunk`.
7. 更新 `byte* companion`.
8. 如果满足 `companion == null`，进入条件分支。
9. 更新 `int coldOffset`.
10. 更新 `ShapeCold* coldArr`.
11. 返回 `coldArr[info->RowInChunk].Revision`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[ShapeCold](ShapeCold.md)
