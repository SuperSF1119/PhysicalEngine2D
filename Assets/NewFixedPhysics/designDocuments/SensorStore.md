# SensorStore

## 开头综述

- 类型: `struct`
- 命名空间: `CustomECS.Physics`
- 说明: 传感器存储容器 (对标 Box2D v3 SensorArray)。 FreeList 模式 SideStoreBlock 管理固定 SoA 字段 (Identity + HasChanges)。 双缓冲 [SensorOverlapList](SensorOverlapList.md) 数组独立管理 (变长 per-sensor overlap 列表)。 事件检测: [EventCollectorJob](EventCollectorJob.md) Phase 2 排序 merge Overlaps1 vs Overlaps2。
- 源码位置:
  - [Stores/SensorStore.cs:241](../Stores/SensorStore.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `Block` | SideStoreBlock | 集合或缓冲容器，用于保存运行期数据。 |
| `Overlaps1` | [SensorOverlapList](SensorOverlapList.md)* | Sensor SoA 数据块 (FreeList 模式), 管理 Identity + HasChanges 字段。 |
| `Overlaps2` | [SensorOverlapList](SensorOverlapList.md)* | 上一帧的排序重叠列表数组 [OverlapArrayCapacity]。 MergeSensorJob 帧初与 Overlaps2 指针交换。 [EventCollectorJob](EventCollectorJob.md) 将其与 Overlaps2 merge 比较检测 Begin/End。 |
| `OverlapArrayCapacity` | int | 当前帧的重叠列表数组 [OverlapArrayCapacity]。 MergeSensorJob 清空后从 [CellSensorOutput](CellSensorOutput.md) 合并写入, 写入完成后排序+去重。 |
| `SensorIndexMap` | NativeHashMap<int, int> | Overlap 数组已分配容量 (与 Block.Capacity 同步扩容)。 |

### 方法参数总览

| 方法 | 参数 | 类型 | 注解 |
|---|---|---|---|
| [Create](#create) | `allocator` | ChunkAllocator* | 调用方传入的业务参数。 |
| [Create](#create) | `schema` | SideStoreSchema* | 调用方传入的业务参数。 |
| [Create](#create) | `initialCapacity` | int | 数量、容量或边界参数。 |
| [AllocateSensor](#allocatesensor) | `packedShapeId` | int | 句柄或标识，用于定位存储记录。 |
| [AllocateSensor](#allocatesensor) | `bodyEntityIndex` | int | ECS 实体或实体索引，用于定位组件数据。 |
| [AllocateSensor](#allocatesensor) | `shapeGeneration` | ushort | 调用方传入的业务参数。 |
| [AllocateSensor](#allocatesensor) | `shapeBPFlags` | byte | 调用方传入的业务参数。 |
| [DestroySensor](#destroysensor) | `idx` | int | 句柄或标识，用于定位存储记录。 |
| [DestroySensor](#destroysensor) | `sensorShapeHandle` | [ShapeHandle](ShapeHandle.md) | 句柄或标识，用于定位存储记录。 |
| [DestroySensor](#destroysensor) | `endEvents` | NativeList<[SensorEndTouchEvent](SensorEndTouchEvent.md)> | `ref` 参数，方法会直接读写调用方传入的值。 |
| [SwapAndClearOverlaps](#swapandclearoverlaps) | 无 | 无 | 无 |
| [Dispose](#dispose) | 无 | 无 | 无 |
| [GrowOverlapArrays](#growoverlaparrays) | `newCapacity` | int | 数量、容量或边界参数。 |

### 内部引用

[CellSensorOutput](CellSensorOutput.md), [EventCollectorJob](EventCollectorJob.md), [MergeSensorsJob](MergeSensorsJob.md), [SensorEndTouchEvent](SensorEndTouchEvent.md), [SensorOverlapList](SensorOverlapList.md), [ShapeHandle](ShapeHandle.md)

## Create

PackedShapeId → SensorStore 槽位索引 的快速查找表。 功能: [MergeSensorsJob](MergeSensorsJob.md) 用于 O(1) 判定 [CellSensorOutput](CellSensorOutput.md) 中哪个 ShapeId 是 Sensor 方, 并定位其 Overlaps2 写入目标。AllocateSensor 注册, DestroySensor 注销。

- 签名:

```csharp
public static SensorStore Create(ChunkAllocator* allocator, SideStoreSchema* schema, int initialCapacity)
```

- 源码位置: [Stores/SensorStore.cs:261](../Stores/SensorStore.cs)
- 返回值: `[SensorStore](SensorStore.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `allocator` | ChunkAllocator* | 调用方传入的业务参数。 |
| `schema` | SideStoreSchema* | 调用方传入的业务参数。 |
| `initialCapacity` | int | 数量、容量或边界参数。 |

### 伪代码

1. 更新 `var store`.
2. 更新 `Block`.
3. 更新 `store.OverlapArrayCapacity`.
4. 更新 `int bytes`.
5. 更新 `store.Overlaps1`.
6. 调用 `UnsafeUtility.AlignOf<SensorOverlapList>(...)`.
7. 更新 `store.Overlaps2`.
8. 调用 `UnsafeUtility.AlignOf<SensorOverlapList>(...)`.
9. 调用 `UnsafeUtility.MemClear(...)`.
10. 调用 `UnsafeUtility.MemClear(...)`.
11. 更新 `store.SensorIndexMap`.
12. 返回 `store`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[SensorOverlapList](SensorOverlapList.md)

## AllocateSensor

- 签名:

```csharp
public int AllocateSensor(int packedShapeId, int bodyEntityIndex, ushort shapeGeneration, byte shapeBPFlags)
```

- 源码位置: [Stores/SensorStore.cs:290](../Stores/SensorStore.cs)
- 返回值: `int`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `packedShapeId` | int | 句柄或标识，用于定位存储记录。 |
| `bodyEntityIndex` | int | ECS 实体或实体索引，用于定位组件数据。 |
| `shapeGeneration` | ushort | 调用方传入的业务参数。 |
| `shapeBPFlags` | byte | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `int oldCap`.
2. 更新 `int idx`.
3. 如果满足 `Block.Capacity > oldCap`，进入条件分支。
4. 调用 `GrowOverlapArrays(...)`.
5. 更新 `SensorIndexMap.Capacity`.
6. 更新 `int slotFlags`.
7. 如果满足 `(shapeBPFlags & (byte)ShapeBPFlags.EnableSensorEvents) != 0`，进入条件分支。
8. 更新 `slotFlags |`.
9. 更新 `((int*)Block.GetArrayRaw(SensorFields.Flags))[idx]`.
10. 更新 `((int*)Block.GetArrayRaw(SensorFields.ShapeIndex))[idx]`.
11. 更新 `((int*)Block.GetArrayRaw(SensorFields.BodyEntityIndex))[idx]`.
12. 更新 `((int*)Block.GetArrayRaw(SensorFields.ShapeGeneration))[idx]`.
13. 更新 `((int*)Block.GetArrayRaw(SensorFields.HasChanges))[idx]`.
14. 更新 `Overlaps1[idx]`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[SensorFields](SensorFields.md), [ShapeBPFlags](ShapeBPFlags.md)

## DestroySensor

- 签名:

```csharp
public void DestroySensor(int idx, ShapeHandle sensorShapeHandle, ref NativeList<SensorEndTouchEvent> endEvents)
```

- 源码位置: [Stores/SensorStore.cs:333](../Stores/SensorStore.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `idx` | int | 句柄或标识，用于定位存储记录。 |
| `sensorShapeHandle` | [ShapeHandle](ShapeHandle.md) | 句柄或标识，用于定位存储记录。 |
| `endEvents` | ref NativeList<[SensorEndTouchEvent](SensorEndTouchEvent.md)> | `ref` 参数，方法会直接读写调用方传入的值。 |

### 伪代码

1. 更新 `int slotFlags`.
2. 更新 `bool emitEvents`.
3. 更新 `ref var overlaps2`.
4. 如果满足 `emitEvents`，进入条件分支。
5. 循环处理 `for (int i = 0; i < overlaps2.Length; i++)`.
6. 调用 `endEvents.Add(...)`.
7. 更新 `SensorShapeId`.
8. 更新 `VisitorShapeId`.
9. 执行 `sensorShapeHandle.WorldIndex, overlaps2.Ptr[i].Generation),`.
10. 执行 `});`.
11. 调用 `Dispose(...)`.
12. 调用 `Dispose(...)`.
13. 更新 `int packedId`.
14. 调用 `SensorIndexMap.Remove(...)`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[SensorEndTouchEvent](SensorEndTouchEvent.md), [SensorFields](SensorFields.md), [ShapeHandle](ShapeHandle.md)

## SwapAndClearOverlaps

- 签名:

```csharp
public void SwapAndClearOverlaps()
```

- 源码位置: [Stores/SensorStore.cs:372](../Stores/SensorStore.cs)
- 返回值: 无返回值

### 入参

无

### 伪代码

1. 更新 `var tmp`.
2. 更新 `Overlaps1`.
3. 更新 `Overlaps2`.
4. 更新 `int count`.
5. 循环处理 `for (int i = 0; i < count; i++)`.
6. 调用 `Clear(...)`.
7. 更新 `int* hasChanges`.
8. 调用 `UnsafeUtility.MemClear(...)`.

### 代码注解

- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[SensorFields](SensorFields.md)

## Dispose

- 签名:

```csharp
public void Dispose()
```

- 源码位置: [Stores/SensorStore.cs:391](../Stores/SensorStore.cs)
- 返回值: 无返回值

### 入参

无

### 伪代码

1. 循环处理 `for (int i = 0; i < OverlapArrayCapacity; i++)`.
2. 调用 `Dispose(...)`.
3. 调用 `Dispose(...)`.
4. 如果满足 `Overlaps1 != null`，进入条件分支。
5. 调用 `UnsafeUtility.Free(...)`.
6. 更新 `Overlaps1`.
7. 如果满足 `Overlaps2 != null`，进入条件分支。
8. 调用 `UnsafeUtility.Free(...)`.
9. 更新 `Overlaps2`.
10. 更新 `OverlapArrayCapacity`.
11. 如果满足 `SensorIndexMap.IsCreated`，进入条件分支。
12. 调用 `SensorIndexMap.Dispose(...)`.
13. 调用 `Block.Dispose(...)`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

## GrowOverlapArrays

- 签名:

```csharp
void GrowOverlapArrays(int newCapacity)
```

- 源码位置: [Stores/SensorStore.cs:418](../Stores/SensorStore.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `newCapacity` | int | 数量、容量或边界参数。 |

### 伪代码

1. 更新 `int oldCap`.
2. 如果满足 `newCapacity <= oldCap`，进入条件分支。
3. 更新 `int newBytes`.
4. 更新 `var new1`.
5. 调用 `UnsafeUtility.AlignOf<SensorOverlapList>(...)`.
6. 更新 `var new2`.
7. 调用 `UnsafeUtility.AlignOf<SensorOverlapList>(...)`.
8. 调用 `UnsafeUtility.MemClear(...)`.
9. 调用 `UnsafeUtility.MemClear(...)`.
10. 如果满足 `oldCap > 0`，进入条件分支。
11. 更新 `int oldBytes`.
12. 调用 `UnsafeUtility.MemCpy(...)`.
13. 调用 `UnsafeUtility.MemCpy(...)`.
14. 调用 `UnsafeUtility.Free(...)`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[SensorOverlapList](SensorOverlapList.md)
