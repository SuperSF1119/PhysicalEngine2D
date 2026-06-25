# CellRequestList

## 开头综述

- 类型: `struct`
- 命名空间: `CustomECS.Physics`
- 说明: 单个 Cell 的 BVH 更新请求列表 (append-only, atomic Count)。 SoA 布局: 每种字段独立数组, 连续存储以利 Phase A 线性消费。 每条请求: PackedShapeId(4B) + ProxyKey(4B) + FatAABB(16B) + AnchorCell(2B) + Pad(2B) = 28B。 溢出安全: TryAppend 溢出时设 OverflowFlag, 消费方使用 SafeCount 遍历避免越界。 对应文档: Docs/Modules/M02/PerCellBVH.md §3.1.2 CellRequestList
- 源码位置:
  - [BroadPhase/PerCellRequestBuffers.cs:29](../BroadPhase/PerCellRequestBuffers.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `PackedShapeIds` | int* | 非托管指针字段，需由创建和释放逻辑维护生命周期。 |
| `ProxyKeys` | int* | PackedShapeId 数组 [Capacity]: EntityIndex(24) \| SlotIndex(8) |
| `FatMinX` | int* | ProxyKey 数组 [Capacity]: 在 BVH 中的 proxy 索引 (Move/Destroy 时有效; Create 时 = -1) |
| `FatMinY` | int* | FatAABB MinX 数组 [Capacity] (Q16.16) |
| `FatMaxX` | int* | FatAABB MinY 数组 [Capacity] (Q16.16) |
| `FatMaxY` | int* | FatAABB MaxX 数组 [Capacity] (Q16.16) |
| `AnchorCells` | ushort* | FatAABB MaxY 数组 [Capacity] (Q16.16) |
| `CellTrackerIds` | int* | AnchorCell 数组 [Capacity]: FatAABB min corner 所在 Cell 索引 (ushort) |
| `CellTrackerSlots` | byte* | CellTrackerId 数组 [Capacity]: 仅 CreateList 使用。 Phase A [CellBVHUpdateJob](CellBVHUpdateJob.md) 创建 proxy 后需要写回 ProxyKey, 此字段定位目标存储位置。 由 Pre-A EmitCellRequests 填入 (从 [ShapeCold](ShapeCold.md).CellTrackerId 读取)。 |
| `TreeTypes` | byte* | CellTracker ProxyKey slot 索引 [Capacity]: 仅 CreateList 使用, [0, MaxCellSpan)。 指示新建 proxy 的 ProxyKey 应写入 [CellTrackerStore](CellTrackerStore.md).ProxyKeys 的哪个 slot。 由 Pre-A EmitCellRequests 按 Cell 遍历顺序 (row-major) 分配 slot。 |
| `Count` | int | 目标树类型 [Capacity]: 0 = StaticTree, 1 = DynamicTree。 Phase A 按此字段选择 StaticTrees/DynamicTrees 执行 Destroy/Move/Create。 由 Pre-A 从 [CellTrackerStore](CellTrackerStore.md).GetTreeType 或 [BodyType](BodyType.md) 判断后写入。 |
| `Capacity` | int | 当前请求数量 (支持 atomic increment, 多线程安全; 溢出时可能 > Capacity) |
| `OverflowFlag` | int | 当前分配容量 |
| `SafeCount` | int | 溢出标记 (int 用于 Interlocked 原子操作): 0 = 无溢出, 1 = 至少一条请求被丢弃。 Pre-A 多线程并行写入时, TryAppend 容量不足时原子设为 1。 [BroadPhaseSystem](BroadPhaseSystem.md) 在 Pre-A Complete 后扫描此标志, 决定是否 Resize+Retry。 |

### 方法参数总览

| 方法 | 参数 | 类型 | 注解 |
|---|---|---|---|
| [TryAppend](#tryappend) | `packedShapeId` | int | 句柄或标识，用于定位存储记录。 |
| [TryAppend](#tryappend) | `proxyKey` | int | 调用方传入的业务参数。 |
| [TryAppend](#tryappend) | `fatMinX` | int | 调用方传入的业务参数。 |
| [TryAppend](#tryappend) | `fatMinY` | int | 调用方传入的业务参数。 |
| [TryAppend](#tryappend) | `fatMaxX` | int | 调用方传入的业务参数。 |
| [TryAppend](#tryappend) | `fatMaxY` | int | 调用方传入的业务参数。 |
| [TryAppend](#tryappend) | `anchorCell` | ushort | 调用方传入的业务参数。 |
| [TryAppend](#tryappend) | `treeType` | byte | 调用方传入的业务参数。 |
| [TryAppendCreate](#tryappendcreate) | `packedShapeId` | int | 句柄或标识，用于定位存储记录。 |
| [TryAppendCreate](#tryappendcreate) | `fatMinX` | int | 调用方传入的业务参数。 |
| [TryAppendCreate](#tryappendcreate) | `fatMinY` | int | 调用方传入的业务参数。 |
| [TryAppendCreate](#tryappendcreate) | `fatMaxX` | int | 调用方传入的业务参数。 |
| [TryAppendCreate](#tryappendcreate) | `fatMaxY` | int | 调用方传入的业务参数。 |
| [TryAppendCreate](#tryappendcreate) | `anchorCell` | ushort | 调用方传入的业务参数。 |
| [TryAppendCreate](#tryappendcreate) | `cellTrackerId` | int | 句柄或标识，用于定位存储记录。 |
| [TryAppendCreate](#tryappendcreate) | `cellTrackerSlot` | byte | 调用方传入的业务参数。 |
| [TryAppendCreate](#tryappendcreate) | `treeType` | byte | 调用方传入的业务参数。 |
| [Reset](#reset) | 无 | 无 | 无 |

### 内部引用

[BodyType](BodyType.md), [BroadPhaseSystem](BroadPhaseSystem.md), [CellBVHUpdateJob](CellBVHUpdateJob.md), [CellTrackerStore](CellTrackerStore.md), [ShapeCold](ShapeCold.md)

## TryAppend

- 签名:

```csharp
public bool TryAppend(int packedShapeId, int proxyKey, int fatMinX, int fatMinY, int fatMaxX, int fatMaxY, ushort anchorCell, byte treeType)
```

- 源码位置: [BroadPhase/PerCellRequestBuffers.cs:87](../BroadPhase/PerCellRequestBuffers.cs)
- 返回值: `bool`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `packedShapeId` | int | 句柄或标识，用于定位存储记录。 |
| `proxyKey` | int | 调用方传入的业务参数。 |
| `fatMinX` | int | 调用方传入的业务参数。 |
| `fatMinY` | int | 调用方传入的业务参数。 |
| `fatMaxX` | int | 调用方传入的业务参数。 |
| `fatMaxY` | int | 调用方传入的业务参数。 |
| `anchorCell` | ushort | 调用方传入的业务参数。 |
| `treeType` | byte | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `int idx`.
2. 如果满足 `idx >= Capacity`，进入条件分支。
3. 调用 `Interlocked.Exchange(...)`.
4. 返回 `false`.
5. 更新 `PackedShapeIds[idx]`.
6. 更新 `ProxyKeys[idx]`.
7. 更新 `FatMinX[idx]`.
8. 更新 `FatMinY[idx]`.
9. 更新 `FatMaxX[idx]`.
10. 更新 `FatMaxY[idx]`.
11. 更新 `AnchorCells[idx]`.
12. 更新 `TreeTypes[idx]`.
13. 返回 `true`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

## TryAppendCreate

- 签名:

```csharp
public bool TryAppendCreate(int packedShapeId, int fatMinX, int fatMinY, int fatMaxX, int fatMaxY, ushort anchorCell, int cellTrackerId, byte cellTrackerSlot, byte treeType)
```

- 源码位置: [BroadPhase/PerCellRequestBuffers.cs:125](../BroadPhase/PerCellRequestBuffers.cs)
- 返回值: `bool`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `packedShapeId` | int | 句柄或标识，用于定位存储记录。 |
| `fatMinX` | int | 调用方传入的业务参数。 |
| `fatMinY` | int | 调用方传入的业务参数。 |
| `fatMaxX` | int | 调用方传入的业务参数。 |
| `fatMaxY` | int | 调用方传入的业务参数。 |
| `anchorCell` | ushort | 调用方传入的业务参数。 |
| `cellTrackerId` | int | 句柄或标识，用于定位存储记录。 |
| `cellTrackerSlot` | byte | 调用方传入的业务参数。 |
| `treeType` | byte | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `int idx`.
2. 如果满足 `idx >= Capacity`，进入条件分支。
3. 调用 `Interlocked.Exchange(...)`.
4. 返回 `false`.
5. 更新 `PackedShapeIds[idx]`.
6. 更新 `ProxyKeys[idx]`.
7. 更新 `FatMinX[idx]`.
8. 更新 `FatMinY[idx]`.
9. 更新 `FatMaxX[idx]`.
10. 更新 `FatMaxY[idx]`.
11. 更新 `AnchorCells[idx]`.
12. 更新 `CellTrackerIds[idx]`.
13. 更新 `CellTrackerSlots[idx]`.
14. 更新 `TreeTypes[idx]`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

## Reset

- 签名:

```csharp
public void Reset()
```

- 源码位置: [BroadPhase/PerCellRequestBuffers.cs:166](../BroadPhase/PerCellRequestBuffers.cs)
- 返回值: 无返回值

### 入参

无

### 伪代码

1. 更新 `Count`.
2. 更新 `OverflowFlag`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
