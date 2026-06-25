# CellBVHUpdateJob

## 开头综述

- 类型: `struct`
- 命名空间: `CustomECS.Physics`
- 说明: Phase A: per-Cell BVH 修改。IJobParallelFor 范围 [0, CellCount)。 每个 Cell 独立处理自己的 destroyList → moveList → createList。 不同 Cell 的 BVH 完全独立, 无数据竞争。 destroy 先执行释放节点空间; move 更新 FatAABB + ProxyData; create 新建 proxy + 写回 [CellTrackerStore](CellTrackerStore.md)。 move 和 create 中的 Shape 加入 MovedShapeList 供 Phase B 使用。 全 Cell 调度 + early-exit: 调度范围为全部 Cell (不依赖 DirtyCellCount), 无请求的 Cell 直接跳过 (3 个 SafeCount 检查 ~1ns), 消除 DirtyCellCollector 同步点, 实现 Pre-A → Phase A 纯 JobHandle 链式调度。 Pre-A 溢出保护: 检查 GlobalOverflowFlag, 溢出时跳过全部操作 (数据不可信)。 对应文档: Docs/Modules/M02/BroadPhaseJobs.md §Phase A
- 源码位置:
  - [BroadPhase/BroadPhaseJobs.cs:249](../BroadPhase/BroadPhaseJobs.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `DynamicTrees` | [CellBVHTree](CellBVHTree.md)* | 非托管指针字段，需由创建和释放逻辑维护生命周期。 |
| `StaticTrees` | [CellBVHTree](CellBVHTree.md)* | per-Cell DynamicTree 数组 (读写: Dynamic Body 的 Destroy/Move/Create) |
| `RequestBuffers` | [PerCellRequestBuffers](PerCellRequestBuffers.md)* | per-Cell StaticTree 数组 (读写: Static Body 的 Destroy/Move/Create) |
| `CellTracker` | [CellTrackerStore](CellTrackerStore.md)* | per-Cell 请求缓冲 (Pre-A 输出, 只读消费) |
| `MovedLists` | [CellMovedList](CellMovedList.md)* | [CellTrackerStore](CellTrackerStore.md) 指针 (Create 时写回 ProxyKey)。 线程安全: 各 Cell job 写同一 Shape 的不同 slot, 无竞争。 |

### 方法参数总览

| 方法 | 参数 | 类型 | 注解 |
|---|---|---|---|
| [SelectTree](#selecttree) | `cellIdx` | int | 句柄或标识，用于定位存储记录。 |
| [SelectTree](#selecttree) | `treeType` | byte | 调用方传入的业务参数。 |
| [Execute](#execute) | `cellIndex` | int | 句柄或标识，用于定位存储记录。 |
| [PackProxyData](#packproxydata) | `packedShapeId` | int | 句柄或标识，用于定位存储记录。 |
| [PackProxyData](#packproxydata) | `anchorCell` | ushort | 调用方传入的业务参数。 |

### 内部引用

[CellBVHTree](CellBVHTree.md), [CellMovedList](CellMovedList.md), [CellTrackerStore](CellTrackerStore.md), [PerCellRequestBuffers](PerCellRequestBuffers.md)

## SelectTree

per-Cell MovedShapeList (Phase A 输出 → Phase B 输入, 仅 Dynamic 写入)

- 签名:

```csharp
ref CellBVHTree SelectTree(int cellIdx, byte treeType)
```

- 源码位置: [BroadPhase/BroadPhaseJobs.cs:268](../BroadPhase/BroadPhaseJobs.cs)
- 返回值: `[CellBVHTree](CellBVHTree.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `cellIdx` | int | 句柄或标识，用于定位存储记录。 |
| `treeType` | byte | 调用方传入的业务参数。 |

### 伪代码

1. 返回 `ref (treeType == 0 ? ref StaticTrees[cellIdx] : ref DynamicTrees[cellIdx])`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[CellBVHTree](CellBVHTree.md)

## Execute

- 签名:

```csharp
public void Execute(int cellIndex)
```

- 源码位置: [BroadPhase/BroadPhaseJobs.cs:277](../BroadPhase/BroadPhaseJobs.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `cellIndex` | int | 句柄或标识，用于定位存储记录。 |

### 伪代码

1. 如果满足 `RequestBuffers->GlobalOverflowFlag != 0`，进入条件分支。
2. 更新 `int cellIdx`.
3. 更新 `ref var destroyList`.
4. 更新 `ref var moveList`.
5. 更新 `ref var createList`.
6. 更新 `int destroySafe`.
7. 更新 `int moveSafe`.
8. 更新 `int createSafe`.
9. 如果满足 `destroySafe == 0 && moveSafe == 0 && createSafe == 0`，进入条件分支。
10. 更新 `ref var moved`.
11. 更新 `moved.Count`.
12. 循环处理 `for (int i = 0; i < destroySafe; i++)`.
13. 更新 `ref var tree`.
14. 调用 `tree.DestroyProxy(...)`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

## PackProxyData

- 签名:

```csharp
static long PackProxyData(int packedShapeId, ushort anchorCell)
```

- 源码位置: [BroadPhase/BroadPhaseJobs.cs:359](../BroadPhase/BroadPhaseJobs.cs)
- 返回值: `long`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `packedShapeId` | int | 句柄或标识，用于定位存储记录。 |
| `anchorCell` | ushort | 调用方传入的业务参数。 |

### 伪代码

1. 返回 `(long)(uint)packedShapeId | ((long)anchorCell << 32)`.

### 代码注解

- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。
