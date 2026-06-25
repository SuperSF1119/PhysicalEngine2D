# TransientNarrowPhaseBuffers

## 开头综述

- 类型: `struct`
- 命名空间: `CustomECS.Physics`
- 说明: 所有 Cell 的 NarrowPhase 瞬态缓冲区集合。 由 [PhysicsWorld](PhysicsWorld.md) 持有, 帧间复用 (Reset 不 Free)。 连续内存分配: 同一字段的所有 Cell 数据连续 → 预取友好。 对应文档: Docs/Modules/M02/TransientNarrowPhaseBuffer.md §TransientNarrowPhaseBuffers
- 源码位置:
  - [BroadPhase/TransientNarrowPhaseBuffers.cs:244](../BroadPhase/TransientNarrowPhaseBuffers.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `CellBuffers` | [CellNarrowBuffer](CellNarrowBuffer.md)* | 非托管指针字段，需由创建和释放逻辑维护生命周期。 |
| `CellCount` | int | Per-Cell 缓冲区数组 [CellCount] |
| `MaxShapesPerCell` | int | Cell 总数 |
| `MaxPairsPerCell` | int | 每 Cell 预分配的最大 unique shape 容量 |
| `MaxQueryResultsPerCell` | int | 每 Cell 预分配的最大候选对容量 (DD 和 DS 各自) |
| `OverflowCellIds` | int* | 每 Cell 的 BVH Query 结果缓冲容量 (初始 256, 溢出后翻倍) |
| `OverflowCellCount` | int | 溢出 Cell 索引列表。Phase B 中检测到溢出的 Cell 追加到此列表, [BroadPhaseSystem](BroadPhaseSystem.md) 完成 Phase B 后遍历此列表执行 Resize + Retry。 |
| `OverflowCellCapacity` | int | 溢出 Cell 数量 |
| `_allocator` | Allocator | 溢出 Cell 列表容量 |
| `_shapeTypesBlock` | byte* | 非托管指针字段，需由创建和释放逻辑维护生命周期。 |
| `_geometryBlobsBlock` | byte* | 非托管指针字段，需由创建和释放逻辑维护生命周期。 |
| `_transformPosXBlock` | long* | 非托管指针字段，需由创建和释放逻辑维护生命周期。 |
| `_transformPosYBlock` | long* | 非托管指针字段，需由创建和释放逻辑维护生命周期。 |
| `_transformRotCBlock` | long* | 非托管指针字段，需由创建和释放逻辑维护生命周期。 |
| `_transformRotSBlock` | long* | 非托管指针字段，需由创建和释放逻辑维护生命周期。 |
| `_filterCategoryBlock` | uint* | 非托管指针字段，需由创建和释放逻辑维护生命周期。 |
| `_filterMaskBlock` | uint* | 非托管指针字段，需由创建和释放逻辑维护生命周期。 |
| `_filterGroupBlock` | short* | 非托管指针字段，需由创建和释放逻辑维护生命周期。 |
| `_materialFrictionBlock` | long* | 非托管指针字段，需由创建和释放逻辑维护生命周期。 |
| `_materialRestitutionBlock` | long* | 非托管指针字段，需由创建和释放逻辑维护生命周期。 |
| `_shapeFlagsBlock` | byte* | 非托管指针字段，需由创建和释放逻辑维护生命周期。 |
| `_bodyIndicesBlock` | int* | 非托管指针字段，需由创建和释放逻辑维护生命周期。 |
| `_origPackedShapeIdsBlock` | int* | 非托管指针字段，需由创建和释放逻辑维护生命周期。 |
| `_anchorCellsBlock` | ushort* | 非托管指针字段，需由创建和释放逻辑维护生命周期。 |
| `_noCollideBodyIdsBlock` | int4* | 非托管指针字段，需由创建和释放逻辑维护生命周期。 |
| `_ddPairABlock` | ushort* | 非托管指针字段，需由创建和释放逻辑维护生命周期。 |
| `_ddPairBBlock` | ushort* | 非托管指针字段，需由创建和释放逻辑维护生命周期。 |
| `_dsPairABlock` | ushort* | 非托管指针字段，需由创建和释放逻辑维护生命周期。 |
| `_dsPairBBlock` | ushort* | 非托管指针字段，需由创建和释放逻辑维护生命周期。 |
| `_queryResultsBlock` | int* | 非托管指针字段，需由创建和释放逻辑维护生命周期。 |
| `ResizeAllocationBudgetBytes` | long | 常量配置或固定参数，在运行期不变。 |

### 方法参数总览

| 方法 | 参数 | 类型 | 注解 |
|---|---|---|---|
| [Create](#create) | `cellCount` | int | 数量、容量或边界参数。 |
| [Create](#create) | `cellCount` | int | 数量、容量或边界参数。 |
| [Create](#create) | `maxShapesPerCell` | int | 数量、容量或边界参数。 |
| [Create](#create) | `maxPairsPerCell` | int | 数量、容量或边界参数。 |
| [Create](#create) | `maxQueryResultsPerCell` | int | 数量、容量或边界参数。 |
| [Create](#create) | `allocator` | Allocator | 调用方传入的业务参数。 |
| [ResetAll](#resetall) | 无 | 无 | 无 |
| [RecordOverflow](#recordoverflow) | `cellIndex` | int | 句柄或标识，用于定位存储记录。 |
| [GrowOverflowList](#growoverflowlist) | 无 | 无 | 无 |
| [CanResize](#canresize) | `newMaxShapes` | int | 新的每 Cell 最大 shape 容量 |
| [CanResize](#canresize) | `newMaxPairs` | int | 新的每 Cell 最大 pair 容量 |
| [CanResize](#canresize) | `newMaxQueryResults` | int | 新的每 Cell BVH Query 结果缓冲容量 |
| [CanResize](#canresize) | `estimatedBytes` | long | `out` 参数，方法会在返回前写入结果。 |
| [Resize](#resize) | `newMaxShapes` | int | 调用方传入的业务参数。 |
| [Resize](#resize) | `newMaxPairs` | int | 调用方传入的业务参数。 |
| [Resize](#resize) | `newMaxQueryResults` | int | 调用方传入的业务参数。 |
| [Dispose](#dispose) | 无 | 无 | 无 |
| [FreeBlocks](#freeblocks) | 无 | 无 | 无 |
| [FreePtr<T>](#freeptr-t) | `ptr` | T* | `ref` 参数，方法会直接读写调用方传入的值。 |
| [FreePtr<T>](#freeptr-t) | `allocator` | Allocator | 调用方传入的业务参数。 |

### 内部引用

[BroadPhaseSystem](BroadPhaseSystem.md), [CellNarrowBuffer](CellNarrowBuffer.md), [PhysicsWorld](PhysicsWorld.md)

## Create

- 签名:

```csharp
public static TransientNarrowPhaseBuffers Create(int cellCount)
```

- 源码位置: [BroadPhase/TransientNarrowPhaseBuffers.cs:296](../BroadPhase/TransientNarrowPhaseBuffers.cs)
- 返回值: `[TransientNarrowPhaseBuffers](TransientNarrowPhaseBuffers.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `cellCount` | int | 数量、容量或边界参数。 |

### 伪代码

1. 返回 `Create(cellCount,`.
2. 执行 `NarrowPhaseConstants.DefaultMaxShapesPerCell,`.
3. 执行 `NarrowPhaseConstants.DefaultMaxPairsPerCell,`.
4. 执行 `256, Allocator.Persistent);`.

### 代码注解

- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[NarrowPhaseConstants](NarrowPhaseConstants.md)

## Create

- 签名:

```csharp
public static TransientNarrowPhaseBuffers Create(int cellCount, int maxShapesPerCell, int maxPairsPerCell, int maxQueryResultsPerCell, Allocator allocator)
```

- 源码位置: [BroadPhase/TransientNarrowPhaseBuffers.cs:310](../BroadPhase/TransientNarrowPhaseBuffers.cs)
- 返回值: `[TransientNarrowPhaseBuffers](TransientNarrowPhaseBuffers.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `cellCount` | int | 数量、容量或边界参数。 |
| `maxShapesPerCell` | int | 数量、容量或边界参数。 |
| `maxPairsPerCell` | int | 数量、容量或边界参数。 |
| `maxQueryResultsPerCell` | int | 数量、容量或边界参数。 |
| `allocator` | Allocator | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `int totalShapes`.
2. 更新 `int totalPairs`.
3. 更新 `int totalQuery`.
4. 更新 `int maxGeo`.
5. 更新 `var result`.
6. 更新 `CellCount`.
7. 更新 `MaxShapesPerCell`.
8. 更新 `MaxPairsPerCell`.
9. 更新 `MaxQueryResultsPerCell`.
10. 更新 `_allocator`.
11. 更新 `result.CellBuffers`.
12. 调用 `sizeof(...)`.
13. 调用 `UnsafeUtility.MemClear(...)`.
14. 更新 `result._shapeTypesBlock`.

### 代码注解

- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[CellNarrowBuffer](CellNarrowBuffer.md), [NarrowPhaseConstants](NarrowPhaseConstants.md)

## ResetAll

- 签名:

```csharp
public void ResetAll()
```

- 源码位置: [BroadPhase/TransientNarrowPhaseBuffers.cs:410](../BroadPhase/TransientNarrowPhaseBuffers.cs)
- 返回值: 无返回值

### 入参

无

### 伪代码

1. 循环处理 `for (int i = 0; i < CellCount; i++)`.
2. 调用 `Reset(...)`.
3. 更新 `OverflowCellCount`.

### 代码注解

- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

## RecordOverflow

- 签名:

```csharp
public void RecordOverflow(int cellIndex)
```

- 源码位置: [BroadPhase/TransientNarrowPhaseBuffers.cs:421](../BroadPhase/TransientNarrowPhaseBuffers.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `cellIndex` | int | 句柄或标识，用于定位存储记录。 |

### 伪代码

1. 如果满足 `OverflowCellCount >= OverflowCellCapacity`，进入条件分支。
2. 调用 `GrowOverflowList(...)`.
3. 更新 `OverflowCellIds[OverflowCellCount++]`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

## GrowOverflowList

- 签名:

```csharp
void GrowOverflowList()
```

- 源码位置: [BroadPhase/TransientNarrowPhaseBuffers.cs:434](../BroadPhase/TransientNarrowPhaseBuffers.cs)
- 返回值: 无返回值

### 入参

无

### 伪代码

1. 更新 `int newCap`.
2. 更新 `var newIds`.
3. 如果满足 `OverflowCellCount > 0`，进入条件分支。
4. 调用 `UnsafeUtility.MemCpy(...)`.
5. 如果满足 `OverflowCellIds != null`，进入条件分支。
6. 调用 `UnsafeUtility.Free(...)`.
7. 更新 `OverflowCellIds`.
8. 更新 `OverflowCellCapacity`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

## CanResize

扩容全部 Cell 的缓冲区 (溢出后翻倍)。在 Phase B Complete 后、Retry 前调用。 功能: [BroadPhaseSystem](BroadPhaseSystem.md) 溢出处理路径。重新分配全部 Cell 内存并重新分配切片指针。 注意: 这是罕见路径, 发生概率 &lt; 0.1%。全量重分配简化逻辑, 不做单 Cell 局部扩容。

- 签名:

```csharp
public bool CanResize(int newMaxShapes, int newMaxPairs, int newMaxQueryResults, out long estimatedBytes)
```

- 源码位置: [BroadPhase/TransientNarrowPhaseBuffers.cs:460](../BroadPhase/TransientNarrowPhaseBuffers.cs)
- 返回值: `bool`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `newMaxShapes` | int | 新的每 Cell 最大 shape 容量 |
| `newMaxPairs` | int | 新的每 Cell 最大 pair 容量 |
| `newMaxQueryResults` | int | 新的每 Cell BVH Query 结果缓冲容量 |
| `estimatedBytes` | out long | `out` 参数，方法会在返回前写入结果。 |

### 伪代码

1. 更新 `estimatedBytes`.
2. 如果满足 `CellCount <= 0 || newMaxShapes <= 0 || newMaxPairs <= 0 || newMaxQueryResults <= 0`，进入条件分支。
3. 返回 `false`.
4. 更新 `long totalShapes`.
5. 更新 `long totalPairs`.
6. 更新 `long totalQuery`.
7. 更新 `long maxGeo`.
8. 如果满足 `totalShapes > int.MaxValue || totalPairs > int.MaxValue || totalQuery > int.MaxValue`，进入条件分支。
9. 返回 `false`.
10. 更新 `long geometryBytes`.
11. 如果满足 `geometryBytes > int.MaxValue`，进入条件分支。
12. 返回 `false`.
13. 更新 `long shapeBytes`.
14. 调用 `sizeof(...)`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[NarrowPhaseConstants](NarrowPhaseConstants.md)

## Resize

- 签名:

```csharp
public bool Resize(int newMaxShapes, int newMaxPairs, int newMaxQueryResults)
```

- 源码位置: [BroadPhase/TransientNarrowPhaseBuffers.cs:496](../BroadPhase/TransientNarrowPhaseBuffers.cs)
- 返回值: `bool`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `newMaxShapes` | int | 调用方传入的业务参数。 |
| `newMaxPairs` | int | 调用方传入的业务参数。 |
| `newMaxQueryResults` | int | 调用方传入的业务参数。 |

### 伪代码

1. 如果满足 `!CanResize(newMaxShapes, newMaxPairs, newMaxQueryResults, out long estimatedBytes)`，进入条件分支。
2. 调用 `UnityEngine.Debug.LogError(...)`.
3. 执行 `$"[BroadPhase] NarrowPhase resize rejected before allocation. " +`.
4. 更新 `$"CellCount`.
5. 更新 `$"Requested(MaxShapes`.
6. 更新 `$"EstimatedBytes`.
7. 执行 `$"Phase B candidates are already unrealistic; keeping existing buffers to avoid allocator size overflow.");`.
8. 返回 `false`.
9. 调用 `FreeBlocks(...)`.
10. 更新 `MaxShapesPerCell`.
11. 更新 `MaxPairsPerCell`.
12. 更新 `MaxQueryResultsPerCell`.
13. 更新 `int totalShapes`.
14. 更新 `int totalPairs`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[NarrowPhaseConstants](NarrowPhaseConstants.md)

## Dispose

- 签名:

```csharp
public void Dispose()
```

- 源码位置: [BroadPhase/TransientNarrowPhaseBuffers.cs:579](../BroadPhase/TransientNarrowPhaseBuffers.cs)
- 返回值: 无返回值

### 入参

无

### 伪代码

1. 调用 `FreeBlocks(...)`.
2. 如果满足 `CellBuffers != null) { UnsafeUtility.Free(CellBuffers, _allocator`，进入条件分支。
3. 如果满足 `OverflowCellIds != null) { UnsafeUtility.Free(OverflowCellIds, _allocator`，进入条件分支。
4. 更新 `CellCount`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

## FreeBlocks

- 签名:

```csharp
void FreeBlocks()
```

- 源码位置: [BroadPhase/TransientNarrowPhaseBuffers.cs:593](../BroadPhase/TransientNarrowPhaseBuffers.cs)
- 返回值: 无返回值

### 入参

无

### 伪代码

1. 调用 `FreePtr(...)`.
2. 调用 `FreePtr(...)`.
3. 调用 `FreePtr(...)`.
4. 调用 `FreePtr(...)`.
5. 调用 `FreePtr(...)`.
6. 调用 `FreePtr(...)`.
7. 调用 `FreePtr(...)`.
8. 调用 `FreePtr(...)`.
9. 调用 `FreePtr(...)`.
10. 调用 `FreePtr(...)`.
11. 调用 `FreePtr(...)`.
12. 调用 `FreePtr(...)`.
13. 调用 `FreePtr(...)`.
14. 调用 `FreePtr(...)`.

### 代码注解

- 该语句依赖其他方法或子系统完成实际工作。

## FreePtr<T>

- 签名:

```csharp
static void FreePtr<T>(ref T* ptr, Allocator allocator)
```

- 源码位置: [BroadPhase/TransientNarrowPhaseBuffers.cs:621](../BroadPhase/TransientNarrowPhaseBuffers.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `ptr` | ref T* | `ref` 参数，方法会直接读写调用方传入的值。 |
| `allocator` | Allocator | 调用方传入的业务参数。 |

### 伪代码

1. 如果满足 `ptr != null) { UnsafeUtility.Free(ptr, allocator`，进入条件分支。

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
