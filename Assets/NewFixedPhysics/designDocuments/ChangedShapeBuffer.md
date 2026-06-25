# ChangedShapeBuffer

## 开头综述

- 类型: `struct`
- 命名空间: `CustomECS.Physics`
- 说明: Pre-A → Post-A 数据流 staging buffer: 记录 tracker 布局可能变化的 Shape 信息。 SoA 布局: CellTrackerIds, PackedShapeIds, NewCellCounts, NewTreeTypes, NewCellIndices, SourceOldSlots。 Pre-A 通过 Append 写入; Post-A ([CellTrackerFinalizeJob](CellTrackerFinalizeJob.md)) 通过 Get 读取。 SourceOldSlots[entry * MaxCellSpan + newSlot] 语义: >= 0: retained (old→new remap), -1: create slot (Phase A 已写入 ProxyKey), -2: empty slot。 溢出安全: Append 溢出时设 OverflowFlag, 消费方使用 SafeCount 遍历。 对应文档: Docs/Modules/M02/BroadPhaseJobs.md §Pre-A ChangedShapeBuffer
- 源码位置:
  - [BroadPhase/ChangedShapeBuffer.cs:29](../BroadPhase/ChangedShapeBuffer.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `Count` | int | 数据成员，供类型方法读取或更新。 |
| `Capacity` | int | 当前已追加的 ChangedShape 数量 (支持 atomic increment; 溢出时可能 > Capacity) |
| `OverflowFlag` | int | 当前分配容量 |
| `SafeCount` | int | 溢出标记 (int 用于 Interlocked 原子操作): 0 = 无溢出, 1 = 至少一条 Append 被丢弃。 [BroadPhaseSystem](BroadPhaseSystem.md) HandlePreAOverflow 检测此标志, 决定是否扩容重跑。 |
| `CellTrackerIds` | int* | 非托管指针字段，需由创建和释放逻辑维护生命周期。 |
| `PackedShapeIds` | int* | CellTrackerId 数组 [Capacity]: 变化 Shape 的 CellTrackerId |
| `NewCellCounts` | byte* | PackedShapeId 数组 [Capacity]: EntityIndex(24) \| SlotIndex(8) |
| `NewTreeTypes` | byte* | NewCellCount 数组 [Capacity]: 该 Shape 新的覆盖 Cell 数量 |
| `NewCellIndices` | int* | NewTreeType 数组 [Capacity]: 该 Shape 新的树类型 (0=Static, 1=Dynamic) |
| `SourceOldSlots` | sbyte* | NewCellIndices 数组 [Capacity * MaxCellSpan]: 新的 slot → cellIdx 映射。 entry i 的 slot j 位于 NewCellIndices[i * MaxCellSpan + j]。 无效 slot = -1。 |
| `OldProxyKeys` | int* | SourceOldSlots 数组 [Capacity * MaxCellSpan]: newSlot 对应的 old slot 来源。 entry i 的 slot j 位于 SourceOldSlots[i * MaxCellSpan + j]。 >= 0: retained (该 newSlot 的 ProxyKey 来自 old ProxyKeys[sourceOldSlot])。 -1: create (Phase A 会把新 proxyKey 写入 ProxyKeys[newSlot])。 -2: empty (Post-A 清为 ProxyKey=-1, CellIndex=-1)。 |
| `_allocator` | Allocator | OldProxyKeys 快照 [Capacity * MaxCellSpan]: Pre-A 在 Phase A 修改前保存的旧 ProxyKeys。 entry i 的 slot j 位于 OldProxyKeys[i * MaxCellSpan + j]。 Post-A 的 retained remap 必须从此快照读取, 不可从 CellTracker 读取 (Phase A create 可能已覆盖同一 Shape 的其他 slot)。 |

### 方法参数总览

| 方法 | 参数 | 类型 | 注解 |
|---|---|---|---|
| [Create](#create) | `initialCapacity` | int | 数量、容量或边界参数。 |
| [Create](#create) | `allocator` | Allocator | 调用方传入的业务参数。 |
| [Append](#append) | `packedShapeId` | int | 句柄或标识，用于定位存储记录。 |
| [Append](#append) | `cellTrackerId` | int | 句柄或标识，用于定位存储记录。 |
| [Append](#append) | `newTreeType` | byte | 调用方传入的业务参数。 |
| [GetNewCellIndicesPtr](#getnewcellindicesptr) | `entryIndex` | int | 句柄或标识，用于定位存储记录。 |
| [GetSourceOldSlotsPtr](#getsourceoldslotsptr) | `entryIndex` | int | 句柄或标识，用于定位存储记录。 |
| [GetOldProxyKeysPtr](#getoldproxykeysptr) | `entryIndex` | int | 句柄或标识，用于定位存储记录。 |
| [SetNewCellCount](#setnewcellcount) | `entryIndex` | int | 句柄或标识，用于定位存储记录。 |
| [SetNewCellCount](#setnewcellcount) | `newCellCount` | byte | 数量、容量或边界参数。 |
| [Reset](#reset) | 无 | 无 | 无 |
| [Grow](#grow) | 无 | 无 | 无 |
| [Dispose](#dispose) | 无 | 无 | 无 |

### 内部引用

[BroadPhaseSystem](BroadPhaseSystem.md), [CellTrackerFinalizeJob](CellTrackerFinalizeJob.md)

## Create

- 签名:

```csharp
public static ChangedShapeBuffer Create(int initialCapacity, Allocator allocator)
```

- 源码位置: [BroadPhase/ChangedShapeBuffer.cs:82](../BroadPhase/ChangedShapeBuffer.cs)
- 返回值: `[ChangedShapeBuffer](ChangedShapeBuffer.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `initialCapacity` | int | 数量、容量或边界参数。 |
| `allocator` | Allocator | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `var buf`.
2. 更新 `Count`.
3. 更新 `Capacity`.
4. 更新 `_allocator`.
5. 更新 `buf.CellTrackerIds`.
6. 更新 `buf.PackedShapeIds`.
7. 更新 `buf.NewCellCounts`.
8. 更新 `buf.NewTreeTypes`.
9. 更新 `buf.NewCellIndices`.
10. 调用 `sizeof(...)`.
11. 更新 `buf.SourceOldSlots`.
12. 调用 `sizeof(...)`.
13. 更新 `buf.OldProxyKeys`.
14. 调用 `sizeof(...)`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[CellTrackerStore](CellTrackerStore.md)

## Append

- 签名:

```csharp
public int Append(int packedShapeId, int cellTrackerId, byte newTreeType)
```

- 源码位置: [BroadPhase/ChangedShapeBuffer.cs:112](../BroadPhase/ChangedShapeBuffer.cs)
- 返回值: `int`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `packedShapeId` | int | 句柄或标识，用于定位存储记录。 |
| `cellTrackerId` | int | 句柄或标识，用于定位存储记录。 |
| `newTreeType` | byte | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `int idx`.
2. 如果满足 `idx >= Capacity`，进入条件分支。
3. 调用 `Interlocked.Exchange(...)`.
4. 返回 `-1`.
5. 更新 `PackedShapeIds[idx]`.
6. 更新 `CellTrackerIds[idx]`.
7. 更新 `NewTreeTypes[idx]`.
8. 更新 `NewCellCounts[idx]`.
9. 返回 `idx`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

## GetNewCellIndicesPtr

- 签名:

```csharp
public int* GetNewCellIndicesPtr(int entryIndex)
```

- 源码位置: [BroadPhase/ChangedShapeBuffer.cs:139](../BroadPhase/ChangedShapeBuffer.cs)
- 返回值: `int*`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `entryIndex` | int | 句柄或标识，用于定位存储记录。 |

### 伪代码

1. 返回 `NewCellIndices + entryIndex * CellTrackerStore.MaxCellSpan`.

### 代码注解

- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[CellTrackerStore](CellTrackerStore.md)

## GetSourceOldSlotsPtr

- 签名:

```csharp
public sbyte* GetSourceOldSlotsPtr(int entryIndex)
```

- 源码位置: [BroadPhase/ChangedShapeBuffer.cs:151](../BroadPhase/ChangedShapeBuffer.cs)
- 返回值: `sbyte*`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `entryIndex` | int | 句柄或标识，用于定位存储记录。 |

### 伪代码

1. 返回 `SourceOldSlots + entryIndex * CellTrackerStore.MaxCellSpan`.

### 代码注解

- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[CellTrackerStore](CellTrackerStore.md)

## GetOldProxyKeysPtr

- 签名:

```csharp
public int* GetOldProxyKeysPtr(int entryIndex)
```

- 源码位置: [BroadPhase/ChangedShapeBuffer.cs:163](../BroadPhase/ChangedShapeBuffer.cs)
- 返回值: `int*`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `entryIndex` | int | 句柄或标识，用于定位存储记录。 |

### 伪代码

1. 返回 `OldProxyKeys + entryIndex * CellTrackerStore.MaxCellSpan`.

### 代码注解

- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[CellTrackerStore](CellTrackerStore.md)

## SetNewCellCount

- 签名:

```csharp
public void SetNewCellCount(int entryIndex, byte newCellCount)
```

- 源码位置: [BroadPhase/ChangedShapeBuffer.cs:176](../BroadPhase/ChangedShapeBuffer.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `entryIndex` | int | 句柄或标识，用于定位存储记录。 |
| `newCellCount` | byte | 数量、容量或边界参数。 |

### 伪代码

1. 更新 `NewCellCounts[entryIndex]`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。

## Reset

- 签名:

```csharp
public void Reset()
```

- 源码位置: [BroadPhase/ChangedShapeBuffer.cs:187](../BroadPhase/ChangedShapeBuffer.cs)
- 返回值: 无返回值

### 入参

无

### 伪代码

1. 更新 `Count`.
2. 更新 `OverflowFlag`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。

## Grow

- 签名:

```csharp
public void Grow()
```

- 源码位置: [BroadPhase/ChangedShapeBuffer.cs:197](../BroadPhase/ChangedShapeBuffer.cs)
- 返回值: 无返回值

### 入参

无

### 伪代码

1. 更新 `int newCap`.
2. 如果满足 `newCap < 256`，进入条件分支。
3. 调用 `Dispose(...)`.
4. 更新 `Capacity`.
5. 更新 `Count`.
6. 更新 `OverflowFlag`.
7. 更新 `CellTrackerIds`.
8. 更新 `PackedShapeIds`.
9. 更新 `NewCellCounts`.
10. 更新 `NewTreeTypes`.
11. 更新 `NewCellIndices`.
12. 调用 `sizeof(...)`.
13. 更新 `SourceOldSlots`.
14. 调用 `sizeof(...)`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[CellTrackerStore](CellTrackerStore.md)

## Dispose

- 签名:

```csharp
public void Dispose()
```

- 源码位置: [BroadPhase/ChangedShapeBuffer.cs:224](../BroadPhase/ChangedShapeBuffer.cs)
- 返回值: 无返回值

### 入参

无

### 伪代码

1. 如果满足 `CellTrackerIds != null) { UnsafeUtility.Free(CellTrackerIds, _allocator`，进入条件分支。
2. 如果满足 `PackedShapeIds != null) { UnsafeUtility.Free(PackedShapeIds, _allocator`，进入条件分支。
3. 如果满足 `NewCellCounts != null) { UnsafeUtility.Free(NewCellCounts, _allocator`，进入条件分支。
4. 如果满足 `NewTreeTypes != null) { UnsafeUtility.Free(NewTreeTypes, _allocator`，进入条件分支。
5. 如果满足 `NewCellIndices != null) { UnsafeUtility.Free(NewCellIndices, _allocator`，进入条件分支。
6. 如果满足 `SourceOldSlots != null) { UnsafeUtility.Free(SourceOldSlots, _allocator`，进入条件分支。
7. 如果满足 `OldProxyKeys != null) { UnsafeUtility.Free(OldProxyKeys, _allocator`，进入条件分支。
8. 更新 `Capacity`.
9. 更新 `Count`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
