# CellTrackerFinalizeJob

## 开头综述

- 类型: `struct`
- 命名空间: `CustomECS.Physics`
- 说明: Post-A: 按 [ChangedShapeBuffer](ChangedShapeBuffer.md) 重建 [CellTrackerStore](CellTrackerStore.md) 的 per-shape slot 布局。 IJobParallelFor 范围 [0, ChangedShapes.Capacity)。 使用 Capacity 而非 Count 调度, 避免 Pre-A → Post-A 间的同步点 (Count 只有 Pre-A Complete 后才可读)。 index >= SafeCount 的 entry 通过 early-exit 跳过 (ChangedShapes.Count/Capacity 均可在 Job 内通过指针读取)。 处理对象: Pre-A [FatAABBComputeJob](FatAABBComputeJob.md) 中记录的 "tracker 布局可能变化的 Shape" 列表。 per-shape 独占: 每 Shape 仅更新自己的 [CellTrackerStore](CellTrackerStore.md) entry, 无数据竞争。 Pre-A 溢出保护: 检查 GlobalOverflowFlag, 溢出时跳过全部 CellTracker 写入。 必须与 [CellBVHUpdateJob](CellBVHUpdateJob.md) 保持一致: 若 Phase A 因 overflow 跳过了 BVH 修改, Post-A 也必须跳过 CellTracker 修改, 否则 BVH 旧状态 + CellTracker 新布局 会导致 retry 时 ProxyKey 不匹配。 更新内容 (非溢出路径): - CellIndices[newSlot] 写入 new cellIdx - retained: ProxyKeys[newSlot] = old ProxyKeys[sourceOldSlot] - create: 保留 Phase A 已写入 ProxyKeys[newSlot] 的新 proxy (不覆盖) - empty: ProxyKeys/CellIndices 清为 -1 - CellCount/TreeType 写入新值 对应文档: Docs/Modules/M02/BroadPhaseJobs.md §Post-A CellTrackerFinalizeJob
- 源码位置:
  - [BroadPhase/BroadPhaseJobs.cs:395](../BroadPhase/BroadPhaseJobs.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `ChangedShapes` | [ChangedShapeBuffer](ChangedShapeBuffer.md)* | 非托管指针字段，需由创建和释放逻辑维护生命周期。 |
| `CellTracker` | [CellTrackerStore](CellTrackerStore.md)* | [ChangedShapeBuffer](ChangedShapeBuffer.md) 指针 (Pre-A 输出, 只读) |
| `RequestBuffers` | [PerCellRequestBuffers](PerCellRequestBuffers.md)* | [CellTrackerStore](CellTrackerStore.md) 指针 (写 ProxyKeys/CellIndices/CellCount/TreeType) |

### 方法参数总览

| 方法 | 参数 | 类型 | 注解 |
|---|---|---|---|
| [Execute](#execute) | `index` | int | 句柄或标识，用于定位存储记录。 |

### 内部引用

[CellBVHUpdateJob](CellBVHUpdateJob.md), [CellTrackerStore](CellTrackerStore.md), [ChangedShapeBuffer](ChangedShapeBuffer.md), [FatAABBComputeJob](FatAABBComputeJob.md), [PerCellRequestBuffers](PerCellRequestBuffers.md)

## Execute

[PerCellRequestBuffers](PerCellRequestBuffers.md) 指针 (只读 GlobalOverflowFlag): Pre-A 溢出时跳过全部 CellTracker 写入, 与 [CellBVHUpdateJob](CellBVHUpdateJob.md) 保持一致, 确保 BVH 和 CellTracker 在 overflow 时都不落地。

- 签名:

```csharp
public void Execute(int index)
```

- 源码位置: [BroadPhase/BroadPhaseJobs.cs:408](../BroadPhase/BroadPhaseJobs.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `index` | int | 句柄或标识，用于定位存储记录。 |

### 伪代码

1. 如果满足 `RequestBuffers->GlobalOverflowFlag != 0`，进入条件分支。
2. 更新 `int safeCount`.
3. 如果满足 `index >= safeCount`，进入条件分支。
4. 更新 `int cellTrackerId`.
5. 更新 `byte newCellCount`.
6. 更新 `byte newTreeType`.
7. 更新 `int* newCellIndices`.
8. 更新 `sbyte* sourceOldSlots`.
9. 更新 `int* oldProxyKeysSnap`.
10. 循环处理 `for (int newSlot = 0; newSlot < CellTrackerStore.MaxCellSpan; newSlot++)`.
11. 更新 `sbyte sourceOldSlot`.
12. 如果满足 `newSlot < newCellCount`，进入条件分支。
13. 调用 `SetCellIndex(...)`.
14. 如果满足 `sourceOldSlot >= 0`，进入条件分支。

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[CellTrackerStore](CellTrackerStore.md), [ChangedShapeBuffer](ChangedShapeBuffer.md)
