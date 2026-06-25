# PerCellRequestBuffers

## 开头综述

- 类型: `struct`
- 命名空间: `CustomECS.Physics`
- 说明: per-Cell BVH 更新请求缓冲区容器。持有三组 per-Cell 请求列表: Destroy / Move / Create。 Pre-A ([FatAABBComputeJob](FatAABBComputeJob.md)) 写入, Phase A ([CellBVHUpdateJob](CellBVHUpdateJob.md)) 消费。帧间复用。 Cell diff 逻辑: oldCells ∩ newCells → Move, newCells − oldCells → Create, oldCells − newCells → Destroy。 对应文档: Docs/Modules/M02/PerCellBVH.md §3.1.2 PerCellRequestBuffers
- 源码位置:
  - [BroadPhase/PerCellRequestBuffers.cs:186](../BroadPhase/PerCellRequestBuffers.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `DestroyLists` | [CellRequestList](CellRequestList.md)* | 非托管指针字段，需由创建和释放逻辑维护生命周期。 |
| `MoveLists` | [CellRequestList](CellRequestList.md)* | per-Cell destroy 请求列表 [CellCount]: 需要 DestroyProxy 的 Shape |
| `CreateLists` | [CellRequestList](CellRequestList.md)* | per-Cell move 请求列表 [CellCount]: 需要 MoveProxy 的 Shape |
| `GlobalOverflowFlag` | int | per-Cell create 请求列表 [CellCount]: 需要 CreateProxy 的 Shape |
| `CellCount` | int | 全局溢出标记 (int 用于 Interlocked 原子操作): 0 = 无溢出, 非 0 = 至少一条请求被丢弃。 Pre-A 多线程并行写入时, 任何 [CellRequestList](CellRequestList.md).TryAppend/TryAppendCreate 溢出时原子设为 1。 替代 per-Cell 扫描: 单次原子读即可判断是否需要 Resize+Retry, 消除 O(CellCount) 扫描开销。 由 PreACollectJob 在链式调度中读取, 避免额外 Complete()。 |
| `_allocator` | Allocator | Cell 总数 |

### 方法参数总览

| 方法 | 参数 | 类型 | 注解 |
|---|---|---|---|
| [Create](#create) | `cellCount` | int | 数量、容量或边界参数。 |
| [Create](#create) | `initialCapacityPerList` | int | 数量、容量或边界参数。 |
| [Create](#create) | `allocator` | Allocator | 调用方传入的业务参数。 |
| [AppendMove](#appendmove) | `cellIdx` | int | 句柄或标识，用于定位存储记录。 |
| [AppendMove](#appendmove) | `packedShapeId` | int | 句柄或标识，用于定位存储记录。 |
| [AppendMove](#appendmove) | `proxyKey` | int | 调用方传入的业务参数。 |
| [AppendMove](#appendmove) | `fatMinX` | int | 调用方传入的业务参数。 |
| [AppendMove](#appendmove) | `fatMinY` | int | 调用方传入的业务参数。 |
| [AppendMove](#appendmove) | `fatMaxX` | int | 调用方传入的业务参数。 |
| [AppendMove](#appendmove) | `fatMaxY` | int | 调用方传入的业务参数。 |
| [AppendMove](#appendmove) | `anchorCell` | ushort | 调用方传入的业务参数。 |
| [AppendMove](#appendmove) | `treeType` | byte | 调用方传入的业务参数。 |
| [AppendCreate](#appendcreate) | `cellIdx` | int | 句柄或标识，用于定位存储记录。 |
| [AppendCreate](#appendcreate) | `packedShapeId` | int | 句柄或标识，用于定位存储记录。 |
| [AppendCreate](#appendcreate) | `fatMinX` | int | 调用方传入的业务参数。 |
| [AppendCreate](#appendcreate) | `fatMinY` | int | 调用方传入的业务参数。 |
| [AppendCreate](#appendcreate) | `fatMaxX` | int | 调用方传入的业务参数。 |
| [AppendCreate](#appendcreate) | `fatMaxY` | int | 调用方传入的业务参数。 |
| [AppendCreate](#appendcreate) | `anchorCell` | ushort | 调用方传入的业务参数。 |
| [AppendCreate](#appendcreate) | `treeType` | byte | 调用方传入的业务参数。 |
| [AppendCreate](#appendcreate) | `newSlot` | int | 调用方传入的业务参数。 |
| [AppendCreate](#appendcreate) | `cellTrackerId` | int | 句柄或标识，用于定位存储记录。 |
| [AppendDestroy](#appenddestroy) | `cellIdx` | int | 句柄或标识，用于定位存储记录。 |
| [AppendDestroy](#appenddestroy) | `packedShapeId` | int | 句柄或标识，用于定位存储记录。 |
| [AppendDestroy](#appenddestroy) | `proxyKey` | int | 调用方传入的业务参数。 |
| [AppendDestroy](#appenddestroy) | `treeType` | byte | 调用方传入的业务参数。 |
| [ResetAll](#resetall) | 无 | 无 | 无 |
| [HasAnyOverflow](#hasanyoverflow) | 无 | 无 | 无 |
| [ResizeOverflowed](#resizeoverflowed) | 无 | 无 | 无 |
| [ResizeList](#resizelist) | `list` | [CellRequestList](CellRequestList.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [Dispose](#dispose) | 无 | 无 | 无 |
| [AllocRequestList](#allocrequestlist) | `capacity` | int | 数量、容量或边界参数。 |
| [AllocRequestList](#allocrequestlist) | `allocator` | Allocator | 调用方传入的业务参数。 |
| [FreeRequestList](#freerequestlist) | `list` | [CellRequestList](CellRequestList.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [FreeRequestList](#freerequestlist) | `allocator` | Allocator | 调用方传入的业务参数。 |

### 内部引用

[CellBVHUpdateJob](CellBVHUpdateJob.md), [CellRequestList](CellRequestList.md), [FatAABBComputeJob](FatAABBComputeJob.md)

## Create

分配器类型

- 签名:

```csharp
public static PerCellRequestBuffers Create(int cellCount, int initialCapacityPerList, Allocator allocator)
```

- 源码位置: [BroadPhase/PerCellRequestBuffers.cs:207](../BroadPhase/PerCellRequestBuffers.cs)
- 返回值: `[PerCellRequestBuffers](PerCellRequestBuffers.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `cellCount` | int | 数量、容量或边界参数。 |
| `initialCapacityPerList` | int | 数量、容量或边界参数。 |
| `allocator` | Allocator | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `var result`.
2. 更新 `CellCount`.
3. 更新 `_allocator`.
4. 更新 `result.DestroyLists`.
5. 调用 `sizeof(...)`.
6. 更新 `result.MoveLists`.
7. 调用 `sizeof(...)`.
8. 更新 `result.CreateLists`.
9. 调用 `sizeof(...)`.
10. 循环处理 `for (int i = 0; i < cellCount; i++)`.
11. 更新 `result.DestroyLists[i]`.
12. 更新 `result.MoveLists[i]`.
13. 更新 `result.CreateLists[i]`.
14. 返回 `result`.

### 代码注解

- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[CellRequestList](CellRequestList.md)

## AppendMove

- 签名:

```csharp
public bool AppendMove(int cellIdx, int packedShapeId, int proxyKey, int fatMinX, int fatMinY, int fatMaxX, int fatMaxY, ushort anchorCell, byte treeType)
```

- 源码位置: [BroadPhase/PerCellRequestBuffers.cs:241](../BroadPhase/PerCellRequestBuffers.cs)
- 返回值: `bool`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `cellIdx` | int | 句柄或标识，用于定位存储记录。 |
| `packedShapeId` | int | 句柄或标识，用于定位存储记录。 |
| `proxyKey` | int | 调用方传入的业务参数。 |
| `fatMinX` | int | 调用方传入的业务参数。 |
| `fatMinY` | int | 调用方传入的业务参数。 |
| `fatMaxX` | int | 调用方传入的业务参数。 |
| `fatMaxY` | int | 调用方传入的业务参数。 |
| `anchorCell` | ushort | 调用方传入的业务参数。 |
| `treeType` | byte | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `bool appended`.
2. 执行 `fatMinX, fatMinY, fatMaxX, fatMaxY,`.
3. 执行 `anchorCell, treeType);`.
4. 如果满足 `!appended`，进入条件分支。
5. 调用 `Interlocked.Exchange(...)`.
6. 返回 `appended`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

## AppendCreate

- 签名:

```csharp
public bool AppendCreate(int cellIdx, int packedShapeId, int fatMinX, int fatMinY, int fatMaxX, int fatMaxY, ushort anchorCell, byte treeType, int newSlot, int cellTrackerId)
```

- 源码位置: [BroadPhase/PerCellRequestBuffers.cs:268](../BroadPhase/PerCellRequestBuffers.cs)
- 返回值: `bool`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `cellIdx` | int | 句柄或标识，用于定位存储记录。 |
| `packedShapeId` | int | 句柄或标识，用于定位存储记录。 |
| `fatMinX` | int | 调用方传入的业务参数。 |
| `fatMinY` | int | 调用方传入的业务参数。 |
| `fatMaxX` | int | 调用方传入的业务参数。 |
| `fatMaxY` | int | 调用方传入的业务参数。 |
| `anchorCell` | ushort | 调用方传入的业务参数。 |
| `treeType` | byte | 调用方传入的业务参数。 |
| `newSlot` | int | 调用方传入的业务参数。 |
| `cellTrackerId` | int | 句柄或标识，用于定位存储记录。 |

### 伪代码

1. 更新 `bool appended`.
2. 执行 `fatMinX, fatMinY, fatMaxX, fatMaxY,`.
3. 执行 `anchorCell, cellTrackerId, (byte)newSlot, treeType);`.
4. 如果满足 `!appended`，进入条件分支。
5. 调用 `Interlocked.Exchange(...)`.
6. 返回 `appended`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

## AppendDestroy

- 签名:

```csharp
public bool AppendDestroy(int cellIdx, int packedShapeId, int proxyKey, byte treeType)
```

- 源码位置: [BroadPhase/PerCellRequestBuffers.cs:297](../BroadPhase/PerCellRequestBuffers.cs)
- 返回值: `bool`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `cellIdx` | int | 句柄或标识，用于定位存储记录。 |
| `packedShapeId` | int | 句柄或标识，用于定位存储记录。 |
| `proxyKey` | int | 调用方传入的业务参数。 |
| `treeType` | byte | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `bool appended`.
2. 执行 `0, 0, 0, 0, 0, treeType);`.
3. 如果满足 `!appended`，进入条件分支。
4. 调用 `Interlocked.Exchange(...)`.
5. 返回 `appended`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

## ResetAll

- 签名:

```csharp
public void ResetAll()
```

- 源码位置: [BroadPhase/PerCellRequestBuffers.cs:316](../BroadPhase/PerCellRequestBuffers.cs)
- 返回值: 无返回值

### 入参

无

### 伪代码

1. 更新 `GlobalOverflowFlag`.
2. 循环处理 `for (int i = 0; i < CellCount; i++)`.
3. 调用 `Reset(...)`.
4. 调用 `Reset(...)`.
5. 调用 `Reset(...)`.

### 代码注解

- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

## HasAnyOverflow

- 签名:

```csharp
public bool HasAnyOverflow()
```

- 源码位置: [BroadPhase/PerCellRequestBuffers.cs:332](../BroadPhase/PerCellRequestBuffers.cs)
- 返回值: `bool`

### 入参

无

### 伪代码

1. 返回 `GlobalOverflowFlag != 0`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 返回语句决定调用方能获取的结果或提前结束条件。

## ResizeOverflowed

- 签名:

```csharp
public void ResizeOverflowed()
```

- 源码位置: [BroadPhase/PerCellRequestBuffers.cs:343](../BroadPhase/PerCellRequestBuffers.cs)
- 返回值: 无返回值

### 入参

无

### 伪代码

1. 循环处理 `for (int i = 0; i < CellCount; i++)`.
2. 如果满足 `DestroyLists[i].OverflowFlag != 0`，进入条件分支。
3. 调用 `ResizeList(...)`.
4. 如果满足 `MoveLists[i].OverflowFlag != 0`，进入条件分支。
5. 调用 `ResizeList(...)`.
6. 如果满足 `CreateLists[i].OverflowFlag != 0`，进入条件分支。
7. 调用 `ResizeList(...)`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

## ResizeList

- 签名:

```csharp
void ResizeList(ref CellRequestList list)
```

- 源码位置: [BroadPhase/PerCellRequestBuffers.cs:361](../BroadPhase/PerCellRequestBuffers.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `list` | ref [CellRequestList](CellRequestList.md) | `ref` 参数，方法会直接读写调用方传入的值。 |

### 伪代码

1. 更新 `int newCap`.
2. 如果满足 `newCap < 64`，进入条件分支。
3. 调用 `FreeRequestList(...)`.
4. 更新 `list`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[CellRequestList](CellRequestList.md)

## Dispose

- 签名:

```csharp
public void Dispose()
```

- 源码位置: [BroadPhase/PerCellRequestBuffers.cs:373](../BroadPhase/PerCellRequestBuffers.cs)
- 返回值: 无返回值

### 入参

无

### 伪代码

1. 循环处理 `for (int i = 0; i < CellCount; i++)`.
2. 调用 `FreeRequestList(...)`.
3. 调用 `FreeRequestList(...)`.
4. 调用 `FreeRequestList(...)`.
5. 如果满足 `DestroyLists != null) { UnsafeUtility.Free(DestroyLists, _allocator`，进入条件分支。
6. 如果满足 `MoveLists != null) { UnsafeUtility.Free(MoveLists, _allocator`，进入条件分支。
7. 如果满足 `CreateLists != null) { UnsafeUtility.Free(CreateLists, _allocator`，进入条件分支。
8. 更新 `CellCount`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

## AllocRequestList

- 签名:

```csharp
static CellRequestList AllocRequestList(int capacity, Allocator allocator)
```

- 源码位置: [BroadPhase/PerCellRequestBuffers.cs:393](../BroadPhase/PerCellRequestBuffers.cs)
- 返回值: `[CellRequestList](CellRequestList.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `capacity` | int | 数量、容量或边界参数。 |
| `allocator` | Allocator | 调用方传入的业务参数。 |

### 伪代码

1. 返回 `new CellRequestList`.
2. 更新 `PackedShapeIds`.
3. 更新 `ProxyKeys`.
4. 更新 `FatMinX`.
5. 更新 `FatMinY`.
6. 更新 `FatMaxX`.
7. 更新 `FatMaxY`.
8. 更新 `AnchorCells`.
9. 更新 `CellTrackerIds`.
10. 更新 `CellTrackerSlots`.
11. 更新 `TreeTypes`.
12. 更新 `Count`.
13. 更新 `Capacity`.
14. 更新 `OverflowFlag`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[CellRequestList](CellRequestList.md)

## FreeRequestList

- 签名:

```csharp
static void FreeRequestList(ref CellRequestList list, Allocator allocator)
```

- 源码位置: [BroadPhase/PerCellRequestBuffers.cs:421](../BroadPhase/PerCellRequestBuffers.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `list` | ref [CellRequestList](CellRequestList.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| `allocator` | Allocator | 调用方传入的业务参数。 |

### 伪代码

1. 如果满足 `list.PackedShapeIds != null) UnsafeUtility.Free(list.PackedShapeIds, allocator`，进入条件分支。
2. 如果满足 `list.ProxyKeys != null) UnsafeUtility.Free(list.ProxyKeys, allocator`，进入条件分支。
3. 如果满足 `list.FatMinX != null) UnsafeUtility.Free(list.FatMinX, allocator`，进入条件分支。
4. 如果满足 `list.FatMinY != null) UnsafeUtility.Free(list.FatMinY, allocator`，进入条件分支。
5. 如果满足 `list.FatMaxX != null) UnsafeUtility.Free(list.FatMaxX, allocator`，进入条件分支。
6. 如果满足 `list.FatMaxY != null) UnsafeUtility.Free(list.FatMaxY, allocator`，进入条件分支。
7. 如果满足 `list.AnchorCells != null) UnsafeUtility.Free(list.AnchorCells, allocator`，进入条件分支。
8. 如果满足 `list.CellTrackerIds != null) UnsafeUtility.Free(list.CellTrackerIds, allocator`，进入条件分支。
9. 如果满足 `list.CellTrackerSlots != null) UnsafeUtility.Free(list.CellTrackerSlots, allocator`，进入条件分支。
10. 如果满足 `list.TreeTypes != null) UnsafeUtility.Free(list.TreeTypes, allocator`，进入条件分支。
11. 更新 `list`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[CellRequestList](CellRequestList.md)
