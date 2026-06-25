# PairFindingJob

## 开头综述

- 类型: `struct`
- 命名空间: `CustomECS.Physics`
- 说明: Phase B: per-Cell 双树查询 Pair-Finding。IJobParallelFor 范围 [0, CellCount)。 对每个 Cell 的 MovedShapeList 中的 Shape, 查询 DynamicTree (DD 对) + StaticTree (DS 对)。 pairCallback 三重过滤: AnchorCell 去重 → 自碰撞排除 → Filter。 EnsureGathered: PackedShapeId → EntityStore → Body Chunk + Companion, 双源 Gather。 输出: [CellNarrowBuffer](CellNarrowBuffer.md) (DD/DS 分离, L1 驻留)。 溢出: 不在 Job 内扩容, 只记录 OverflowFlag, 交给 [BroadPhaseSystem](BroadPhaseSystem.md) Complete 后同帧 Retry。 全 Cell 调度 + early-exit: 调度范围为全部 Cell (不依赖 DirtyCellCount), MovedList.Count == 0 的 Cell 直接跳过 (~1ns), 消除 DirtyCellCollector 同步点, 实现 Phase A → Post-A → Phase B 纯 JobHandle 链式调度。 对应文档: Docs/Modules/M02/BroadPhaseJobs.md §Phase B
- 源码位置:
  - [BroadPhase/PairFindingJob.cs:36](../BroadPhase/PairFindingJob.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `DynamicTrees` | [CellBVHTree](CellBVHTree.md)* | 非托管指针字段，需由创建和释放逻辑维护生命周期。 |
| `StaticTrees` | [CellBVHTree](CellBVHTree.md)* | per-Cell DynamicTree 数组 (DD 查询) |
| `MovedLists` | [CellMovedList](CellMovedList.md)* | per-Cell StaticTree 数组 (DS 查询) |
| `CellBuffers` | [CellNarrowBuffer](CellNarrowBuffer.md)* | per-Cell MovedShapeList (Phase A 输出) |
| `PairCache` | [BroadPhasePairCache](BroadPhasePairCache.md)* | per-Cell NarrowPhase Buffer (Phase B 写入) |
| `EntityStore` | EntityStore* | per-Cell persistent BroadPhase pair cache. |
| `Archetypes` | Archetype* | EntityStore 指针 (entityIndex → ArchetypeIndex/ChunkIndex/RowInChunk) |
| `Lookup` | [GatherLookup](GatherLookup.md)* | Archetype 数组指针 (Archetypes[archIndex] → Chunk/Companion 访问) |
| `BodyColdNoCollideIds` | int4* | BitIndex / GeoSize 查找表 (主线程 Build, Job 只读) |
| `MaxShapesPerCell` | int | BodyCold.NoCollideBodyIds SoA 列指针 (IndexMapped, 按 EntityIndex 索引)。 int4 per body: 最多 4 个禁止碰撞的 Body 索引, 未使用 slot = -1。 由 [JointStore](JointStore.md) 维护, EnsureGathered 复制到 [CellNarrowBuffer](CellNarrowBuffer.md).NoCollideBodyIds。 |
| `MaxPairsPerCell` | int | 每 Cell 最大 unique shape 容量 (来自 [TransientNarrowPhaseBuffers](TransientNarrowPhaseBuffers.md).MaxShapesPerCell) |
| `GridWidth` | int | 每 Cell 最大候选对容量 (DD 和 DS 各自; 来自 [TransientNarrowPhaseBuffers](TransientNarrowPhaseBuffers.md).MaxPairsPerCell) |
| `GridHeight` | int | 数据成员，供类型方法读取或更新。 |
| `CellSizeInv_Q16` | int | 数据成员，供类型方法读取或更新。 |
| `CompletionTrace` | [PhysicsJobCompletionTraceBuffer](PhysicsJobCompletionTraceBuffer.md)* | 非托管指针字段，需由创建和释放逻辑维护生命周期。 |
| `_threadIndex` | #pragma warning disable 0649 [NativeSetThreadIndex] int | 实例状态字段，由类内部方法读写。 |
| `ShapeCellBounds` | #pragma warning restore 0649 struct | 数据成员，供类型方法读取或更新。 |

### 方法参数总览

| 方法 | 参数 | 类型 | 注解 |
|---|---|---|---|
| [Execute](#execute) | `cellIndex` | int | 句柄或标识，用于定位存储记录。 |
| [RecordCompletionTrace](#recordcompletiontrace) | `cellIdx` | int | 句柄或标识，用于定位存储记录。 |
| [RecordCompletionTrace](#recordcompletiontrace) | `movedCount` | int | 数量、容量或边界参数。 |
| [RecordCompletionTrace](#recordcompletiontrace) | `buf` | [CellNarrowBuffer](CellNarrowBuffer.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [EmitCachedPairs](#emitcachedpairs) | `cellIdx` | int | 句柄或标识，用于定位存储记录。 |
| [EmitCachedPairs](#emitcachedpairs) | `buf` | [CellNarrowBuffer](CellNarrowBuffer.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [EmitCachedPairs](#emitcachedpairs) | `pairList` | [CellBroadPhasePairList](CellBroadPhasePairList.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [EmitCachedPairToBuffer](#emitcachedpairtobuffer) | `buf` | [CellNarrowBuffer](CellNarrowBuffer.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [EmitCachedPairToBuffer](#emitcachedpairtobuffer) | `packedA` | int | 调用方传入的业务参数。 |
| [EmitCachedPairToBuffer](#emitcachedpairtobuffer) | `packedB` | int | 调用方传入的业务参数。 |
| [EmitCachedPairToBuffer](#emitcachedpairtobuffer) | `anchorA` | ushort | 调用方传入的业务参数。 |
| [EmitCachedPairToBuffer](#emitcachedpairtobuffer) | `anchorB` | ushort | 调用方传入的业务参数。 |
| [EmitCachedPairToBuffer](#emitcachedpairtobuffer) | `pairType` | byte | 调用方传入的业务参数。 |
| [EmitCachedPairToBuffer](#emitcachedpairtobuffer) | `filterPass` | bool | `out` 参数，方法会在返回前写入结果。 |
| [AppendPairToBuffer](#appendpairtobuffer) | `buf` | [CellNarrowBuffer](CellNarrowBuffer.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [AppendPairToBuffer](#appendpairtobuffer) | `localA` | int | 调用方传入的业务参数。 |
| [AppendPairToBuffer](#appendpairtobuffer) | `localB` | int | 调用方传入的业务参数。 |
| [AppendPairToBuffer](#appendpairtobuffer) | `pairType` | byte | 调用方传入的业务参数。 |
| [PassesFilter](#passesfilter) | `buf` | [CellNarrowBuffer](CellNarrowBuffer.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [PassesFilter](#passesfilter) | `localA` | int | 调用方传入的业务参数。 |
| [PassesFilter](#passesfilter) | `localB` | int | 调用方传入的业务参数。 |
| [NormalizeDDPair](#normalizeddpair) | `packedA` | int | 调用方传入的业务参数。 |
| [NormalizeDDPair](#normalizeddpair) | `packedB` | int | 调用方传入的业务参数。 |
| [NormalizeDDPair](#normalizeddpair) | `anchorA` | ushort | 调用方传入的业务参数。 |
| [NormalizeDDPair](#normalizeddpair) | `anchorB` | ushort | 调用方传入的业务参数。 |
| [NormalizeDDPair](#normalizeddpair) | `localA` | int | 调用方传入的业务参数。 |
| [NormalizeDDPair](#normalizeddpair) | `localB` | int | 调用方传入的业务参数。 |
| [NormalizeDDPair](#normalizeddpair) | `outPackedA` | int | `out` 参数，方法会在返回前写入结果。 |
| [NormalizeDDPair](#normalizeddpair) | `outPackedB` | int | `out` 参数，方法会在返回前写入结果。 |
| [NormalizeDDPair](#normalizeddpair) | `outAnchorA` | ushort | `out` 参数，方法会在返回前写入结果。 |
| [NormalizeDDPair](#normalizeddpair) | `outAnchorB` | ushort | `out` 参数，方法会在返回前写入结果。 |
| [NormalizeDDPair](#normalizeddpair) | `outLocalA` | int | `out` 参数，方法会在返回前写入结果。 |
| [NormalizeDDPair](#normalizeddpair) | `outLocalB` | int | `out` 参数，方法会在返回前写入结果。 |
| [TryReadShapeCellBounds](#tryreadshapecellbounds) | `packedShapeId` | int | 句柄或标识，用于定位存储记录。 |
| [TryReadShapeCellBounds](#tryreadshapecellbounds) | `bounds` | [ShapeCellBounds](ShapeCellBounds.md) | `out` 参数，方法会在返回前写入结果。 |
| [ComputeWorldAabb](#computeworldaabb) | `bp` | [ShapeBP](ShapeBP.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [ComputeWorldAabb](#computeworldaabb) | `posX` | int | 调用方传入的业务参数。 |
| [ComputeWorldAabb](#computeworldaabb) | `posY` | int | 调用方传入的业务参数。 |
| [ComputeWorldAabb](#computeworldaabb) | `rotC` | int | 调用方传入的业务参数。 |
| [ComputeWorldAabb](#computeworldaabb) | `rotS` | int | 调用方传入的业务参数。 |
| [ComputeWorldAabb](#computeworldaabb) | `minX` | int | `out` 参数，方法会在返回前写入结果。 |
| [ComputeWorldAabb](#computeworldaabb) | `minY` | int | `out` 参数，方法会在返回前写入结果。 |
| [ComputeWorldAabb](#computeworldaabb) | `maxX` | int | `out` 参数，方法会在返回前写入结果。 |
| [ComputeWorldAabb](#computeworldaabb) | `maxY` | int | `out` 参数，方法会在返回前写入结果。 |
| [MulQ16](#mulq16) | `a` | int | 调用方传入的业务参数。 |
| [MulQ16](#mulq16) | `b` | int | 调用方传入的业务参数。 |
| [ComputeAnchorCell](#computeanchorcell) | `bounds` | [ShapeCellBounds](ShapeCellBounds.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [ComputePairOwnerCell](#computepairownercell) | `a` | [ShapeCellBounds](ShapeCellBounds.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [ComputePairOwnerCell](#computepairownercell) | `b` | [ShapeCellBounds](ShapeCellBounds.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [GetCellRange](#getcellrange) | `bounds` | [ShapeCellBounds](ShapeCellBounds.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [GetCellRange](#getcellrange) | `minX` | int | `out` 参数，方法会在返回前写入结果。 |
| [GetCellRange](#getcellrange) | `maxX` | int | `out` 参数，方法会在返回前写入结果。 |
| [GetCellRange](#getcellrange) | `minY` | int | `out` 参数，方法会在返回前写入结果。 |
| [GetCellRange](#getcellrange) | `maxY` | int | `out` 参数，方法会在返回前写入结果。 |
| [FatAabbOverlaps](#fataabboverlaps) | `a` | [ShapeCold](ShapeCold.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [FatAabbOverlaps](#fataabboverlaps) | `b` | [ShapeCold](ShapeCold.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [TryAddPair_DD](#tryaddpair-dd) | `buf` | [CellNarrowBuffer](CellNarrowBuffer.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [TryAddPair_DD](#tryaddpair-dd) | `pairList` | [CellBroadPhasePairList](CellBroadPhasePairList.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [TryAddPair_DD](#tryaddpair-dd) | `movedPackedId` | int | 句柄或标识，用于定位存储记录。 |
| [TryAddPair_DD](#tryaddpair-dd) | `hitPackedId` | int | 句柄或标识，用于定位存储记录。 |
| [TryAddPair_DD](#tryaddpair-dd) | `movedLocalIdx` | int | 句柄或标识，用于定位存储记录。 |
| [TryAddPair_DD](#tryaddpair-dd) | `movedAnchor` | ushort | 调用方传入的业务参数。 |
| [TryAddPair_DD](#tryaddpair-dd) | `hitAnchor` | ushort | 调用方传入的业务参数。 |
| [TryAddPair_DD](#tryaddpair-dd) | `currentCell` | int | 调用方传入的业务参数。 |
| [TryAddPair_DS](#tryaddpair-ds) | `buf` | [CellNarrowBuffer](CellNarrowBuffer.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [TryAddPair_DS](#tryaddpair-ds) | `pairList` | [CellBroadPhasePairList](CellBroadPhasePairList.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [TryAddPair_DS](#tryaddpair-ds) | `movedPackedId` | int | 句柄或标识，用于定位存储记录。 |
| [TryAddPair_DS](#tryaddpair-ds) | `hitPackedId` | int | 句柄或标识，用于定位存储记录。 |
| [TryAddPair_DS](#tryaddpair-ds) | `movedLocalIdx` | int | 句柄或标识，用于定位存储记录。 |
| [TryAddPair_DS](#tryaddpair-ds) | `movedAnchor` | ushort | 调用方传入的业务参数。 |
| [TryAddPair_DS](#tryaddpair-ds) | `hitAnchor` | ushort | 调用方传入的业务参数。 |
| [TryAddPair_DS](#tryaddpair-ds) | `currentCell` | int | 调用方传入的业务参数。 |
| [EnsureGathered](#ensuregathered) | `buf` | [CellNarrowBuffer](CellNarrowBuffer.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [EnsureGathered](#ensuregathered) | `packedShapeId` | int | 句柄或标识，用于定位存储记录。 |
| [EnsureGathered](#ensuregathered) | `anchorCell` | ushort | 调用方传入的业务参数。 |
| [EnsureGathered](#ensuregathered) | `stage` | int | 调用方传入的业务参数。 |

### 内部引用

[BroadPhasePairCache](BroadPhasePairCache.md), [BroadPhaseSystem](BroadPhaseSystem.md), [CellBVHTree](CellBVHTree.md), [CellBroadPhasePairList](CellBroadPhasePairList.md), [CellMovedList](CellMovedList.md), [CellNarrowBuffer](CellNarrowBuffer.md), [GatherLookup](GatherLookup.md), [JointStore](JointStore.md), [PhysicsJobCompletionTraceBuffer](PhysicsJobCompletionTraceBuffer.md), [ShapeBP](ShapeBP.md), [ShapeCellBounds](ShapeCellBounds.md), [ShapeCold](ShapeCold.md), [TransientNarrowPhaseBuffers](TransientNarrowPhaseBuffers.md)

## Execute

- 签名:

```csharp
public void Execute(int cellIndex)
```

- 源码位置: [BroadPhase/PairFindingJob.cs:106](../BroadPhase/PairFindingJob.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `cellIndex` | int | 句柄或标识，用于定位存储记录。 |

### 伪代码

1. 更新 `int cellIdx`.
2. 更新 `ref var buf`.
3. 调用 `buf.Reset(...)`.
4. 更新 `ref var pairList`.
5. 调用 `EmitCachedPairs(...)`.
6. 更新 `int movedCount`.
7. 更新 `ref var movedList`.
8. 如果满足 `!buf.OverflowFlag`，进入条件分支。
9. 更新 `movedCount`.
10. 如果满足 `buf.OverflowFlag || movedCount == 0`，进入条件分支。
11. 调用 `RecordCompletionTrace(...)`.
12. 返回 `void`.
13. 更新 `ref var dynTree`.
14. 更新 `ref var statTree`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[CellNarrowGatherFailureStages](CellNarrowGatherFailureStages.md)

## RecordCompletionTrace

- 签名:

```csharp
void RecordCompletionTrace(int cellIdx, int movedCount, ref CellNarrowBuffer buf)
```

- 源码位置: [BroadPhase/PairFindingJob.cs:199](../BroadPhase/PairFindingJob.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `cellIdx` | int | 句柄或标识，用于定位存储记录。 |
| `movedCount` | int | 数量、容量或边界参数。 |
| `buf` | ref [CellNarrowBuffer](CellNarrowBuffer.md) | `ref` 参数，方法会直接读写调用方传入的值。 |

### 伪代码

1. 调用 `PhysicsJobCompletionTrace.Record(...)`.
2. 执行 `CompletionTrace,`.
3. 执行 `PhysicsJobCompletionTracePhase.BroadPhasePairFinding,`.
4. 执行 `_threadIndex,`.
5. 执行 `cellIdx,`.
6. 执行 `movedCount,`.
7. 执行 `buf.UniqueCount,`.
8. 执行 `buf.DDPairCount,`.
9. 执行 `buf.DSPairCount,`.
10. 执行 `buf.OverflowFlag ? 1 : 0,`.
11. 执行 `buf.OverflowReasonFlags);`.

### 代码注解

- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[CellNarrowBuffer](CellNarrowBuffer.md), [PhysicsJobCompletionTrace](PhysicsJobCompletionTrace.md), [PhysicsJobCompletionTracePhase](PhysicsJobCompletionTracePhase.md)

## EmitCachedPairs

- 签名:

```csharp
void EmitCachedPairs(int cellIdx, ref CellNarrowBuffer buf, ref CellBroadPhasePairList pairList)
```

- 源码位置: [BroadPhase/PairFindingJob.cs:215](../BroadPhase/PairFindingJob.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `cellIdx` | int | 句柄或标识，用于定位存储记录。 |
| `buf` | ref [CellNarrowBuffer](CellNarrowBuffer.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| `pairList` | ref [CellBroadPhasePairList](CellBroadPhasePairList.md) | `ref` 参数，方法会直接读写调用方传入的值。 |

### 伪代码

1. 更新 `int i`.
2. 循环处理 `while (i < pairList.Count)`.
3. 更新 `int packedA`.
4. 更新 `int packedB`.
5. 更新 `byte pairType`.
6. 如果满足 `!TryReadShapeCellBounds(packedA, out ShapeCellBounds boundsA`，进入条件分支。
7. 调用 `TryReadShapeCellBounds(...)`.
8. 调用 `FatAabbOverlaps(...)`.
9. 调用 `pairList.RemoveAtSwapBack(...)`.
10. 执行 `continue;`.
11. 更新 `ushort anchorA`.
12. 更新 `ushort anchorB`.
13. 更新 `int ownerCell`.
14. 如果满足 `ownerCell != cellIdx`，进入条件分支。

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[CellBroadPhasePairList](CellBroadPhasePairList.md), [CellNarrowBuffer](CellNarrowBuffer.md), [ShapeCellBounds](ShapeCellBounds.md)

## EmitCachedPairToBuffer

- 签名:

```csharp
bool EmitCachedPairToBuffer(ref CellNarrowBuffer buf, int packedA, int packedB, ushort anchorA, ushort anchorB, byte pairType, out bool filterPass)
```

- 源码位置: [BroadPhase/PairFindingJob.cs:268](../BroadPhase/PairFindingJob.cs)
- 返回值: `bool`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `buf` | ref [CellNarrowBuffer](CellNarrowBuffer.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| `packedA` | int | 调用方传入的业务参数。 |
| `packedB` | int | 调用方传入的业务参数。 |
| `anchorA` | ushort | 调用方传入的业务参数。 |
| `anchorB` | ushort | 调用方传入的业务参数。 |
| `pairType` | byte | 调用方传入的业务参数。 |
| `filterPass` | out bool | `out` 参数，方法会在返回前写入结果。 |

### 伪代码

1. 更新 `filterPass`.
2. 更新 `int localA`.
3. 执行 `CellNarrowGatherFailureStages.CachedPairA);`.
4. 如果满足 `localA < 0`，进入条件分支。
5. 更新 `int localB`.
6. 执行 `CellNarrowGatherFailureStages.CachedPairB);`.
7. 如果满足 `localB < 0`，进入条件分支。
8. 如果满足 `!PassesFilter(ref buf, localA, localB)`，进入条件分支。
9. 返回 `true`.
10. 更新 `filterPass`.
11. 返回 `AppendPairToBuffer(ref buf, localA, localB, pairType)`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[CellNarrowBuffer](CellNarrowBuffer.md), [CellNarrowGatherFailureStages](CellNarrowGatherFailureStages.md)

## AppendPairToBuffer

- 签名:

```csharp
bool AppendPairToBuffer(ref CellNarrowBuffer buf, int localA, int localB, byte pairType)
```

- 源码位置: [BroadPhase/PairFindingJob.cs:291](../BroadPhase/PairFindingJob.cs)
- 返回值: `bool`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `buf` | ref [CellNarrowBuffer](CellNarrowBuffer.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| `localA` | int | 调用方传入的业务参数。 |
| `localB` | int | 调用方传入的业务参数。 |
| `pairType` | byte | 调用方传入的业务参数。 |

### 伪代码

1. 如果满足 `pairType == PairType.DD`，进入条件分支。
2. 如果满足 `buf.DDPairCount >= MaxPairsPerCell`，进入条件分支。
3. 调用 `buf.MarkOverflow(...)`.
4. 更新 `buf.DDPairA[buf.DDPairCount]`.
5. 更新 `buf.DDPairB[buf.DDPairCount]`.
6. 执行 `buf.DDPairCount++;`.
7. 返回 `true`.
8. 如果满足 `buf.DSPairCount >= MaxPairsPerCell`，进入条件分支。
9. 调用 `buf.MarkOverflow(...)`.
10. 更新 `buf.DSPairA[buf.DSPairCount]`.
11. 更新 `buf.DSPairB[buf.DSPairCount]`.
12. 执行 `buf.DSPairCount++;`.
13. 返回 `true`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[CellNarrowBuffer](CellNarrowBuffer.md), [CellNarrowOverflowReasons](CellNarrowOverflowReasons.md), [PairType](PairType.md)

## PassesFilter

- 签名:

```csharp
bool PassesFilter(ref CellNarrowBuffer buf, int localA, int localB)
```

- 源码位置: [BroadPhase/PairFindingJob.cs:314](../BroadPhase/PairFindingJob.cs)
- 返回值: `bool`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `buf` | ref [CellNarrowBuffer](CellNarrowBuffer.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| `localA` | int | 调用方传入的业务参数。 |
| `localB` | int | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `uint catA`.
2. 更新 `uint catB`.
3. 返回 `(catA & maskB) != 0 & (catB & maskA) != 0`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[CellNarrowBuffer](CellNarrowBuffer.md)

## NormalizeDDPair

- 签名:

```csharp
static void NormalizeDDPair(int packedA, int packedB, ushort anchorA, ushort anchorB, int localA, int localB, out int outPackedA, out int outPackedB, out ushort outAnchorA, out ushort outAnchorB, out int outLocalA, out int outLocalB)
```

- 源码位置: [BroadPhase/PairFindingJob.cs:322](../BroadPhase/PairFindingJob.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `packedA` | int | 调用方传入的业务参数。 |
| `packedB` | int | 调用方传入的业务参数。 |
| `anchorA` | ushort | 调用方传入的业务参数。 |
| `anchorB` | ushort | 调用方传入的业务参数。 |
| `localA` | int | 调用方传入的业务参数。 |
| `localB` | int | 调用方传入的业务参数。 |
| `outPackedA` | out int | `out` 参数，方法会在返回前写入结果。 |
| `outPackedB` | out int | `out` 参数，方法会在返回前写入结果。 |
| `outAnchorA` | out ushort | `out` 参数，方法会在返回前写入结果。 |
| `outAnchorB` | out ushort | `out` 参数，方法会在返回前写入结果。 |
| `outLocalA` | out int | `out` 参数，方法会在返回前写入结果。 |
| `outLocalB` | out int | `out` 参数，方法会在返回前写入结果。 |

### 伪代码

1. 如果满足 `(uint)packedA <= (uint)packedB`，进入条件分支。
2. 更新 `outPackedA`.
3. 更新 `outPackedB`.
4. 更新 `outAnchorA`.
5. 更新 `outAnchorB`.
6. 更新 `outLocalA`.
7. 更新 `outLocalB`.
8. 返回 `void`.
9. 更新 `outPackedA`.
10. 更新 `outPackedB`.
11. 更新 `outAnchorA`.
12. 更新 `outAnchorB`.
13. 更新 `outLocalA`.
14. 更新 `outLocalB`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

## TryReadShapeCellBounds

- 签名:

```csharp
bool TryReadShapeCellBounds(int packedShapeId, out ShapeCellBounds bounds)
```

- 源码位置: [BroadPhase/PairFindingJob.cs:348](../BroadPhase/PairFindingJob.cs)
- 返回值: `bool`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `packedShapeId` | int | 句柄或标识，用于定位存储记录。 |
| `bounds` | out [ShapeCellBounds](ShapeCellBounds.md) | `out` 参数，方法会在返回前写入结果。 |

### 伪代码

1. 更新 `bounds`.
2. 更新 `int entityIndex`.
3. 更新 `int shapeSlot`.
4. 更新 `EntityInfo* info`.
5. 如果满足 `info->ArchetypeIndex < 0`，进入条件分支。
6. 更新 `Archetype* arch`.
7. 如果满足 `shapeSlot >= arch->CompanionSlotCount`，进入条件分支。
8. 如果满足 `((arch->CompanionSlotMask >> shapeSlot) & 1u) == 0`，进入条件分支。
9. 更新 `ArchetypeChunk chunk`.
10. 更新 `byte* companion`.
11. 如果满足 `companion == null`，进入条件分支。
12. 更新 `int row`.
13. 更新 `int bpOffset`.
14. 更新 `int coldOffset`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[ShapeBP](ShapeBP.md), [ShapeCellBounds](ShapeCellBounds.md), [ShapeCold](ShapeCold.md)

## ComputeWorldAabb

- 签名:

```csharp
static void ComputeWorldAabb(in ShapeBP bp, int posX, int posY, int rotC, int rotS, out int minX, out int minY, out int maxX, out int maxY)
```

- 源码位置: [BroadPhase/PairFindingJob.cs:395](../BroadPhase/PairFindingJob.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `bp` | in [ShapeBP](ShapeBP.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `posX` | int | 调用方传入的业务参数。 |
| `posY` | int | 调用方传入的业务参数。 |
| `rotC` | int | 调用方传入的业务参数。 |
| `rotS` | int | 调用方传入的业务参数。 |
| `minX` | out int | `out` 参数，方法会在返回前写入结果。 |
| `minY` | out int | `out` 参数，方法会在返回前写入结果。 |
| `maxX` | out int | `out` 参数，方法会在返回前写入结果。 |
| `maxY` | out int | `out` 参数，方法会在返回前写入结果。 |

### 伪代码

1. 更新 `int halfExtX`.
2. 更新 `int halfExtY`.
3. 更新 `int centerX`.
4. 更新 `int centerY`.
5. 更新 `int absRotC`.
6. 更新 `int absRotS`.
7. 更新 `int worldHalfW`.
8. 更新 `int worldHalfH`.
9. 更新 `int worldCenterX`.
10. 更新 `int worldCenterY`.
11. 更新 `minX`.
12. 更新 `minY`.
13. 更新 `maxX`.
14. 更新 `maxY`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[ShapeBP](ShapeBP.md)

## MulQ16

- 签名:

```csharp
static int MulQ16(int a, int b)
```

- 源码位置: [BroadPhase/PairFindingJob.cs:417](../BroadPhase/PairFindingJob.cs)
- 返回值: `int`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `a` | int | 调用方传入的业务参数。 |
| `b` | int | 调用方传入的业务参数。 |

### 伪代码

1. 返回 `(int)(((long)a * b) >> 16)`.

### 代码注解

- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

## ComputeAnchorCell

- 签名:

```csharp
ushort ComputeAnchorCell(in ShapeCellBounds bounds)
```

- 源码位置: [BroadPhase/PairFindingJob.cs:423](../BroadPhase/PairFindingJob.cs)
- 返回值: `ushort`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `bounds` | in [ShapeCellBounds](ShapeCellBounds.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |

### 伪代码

1. 更新 `int cx`.
2. 更新 `int cy`.
3. 返回 `(ushort)(cx + cy * GridWidth)`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[ShapeCellBounds](ShapeCellBounds.md)

## ComputePairOwnerCell

- 签名:

```csharp
int ComputePairOwnerCell(in ShapeCellBounds a, in ShapeCellBounds b)
```

- 源码位置: [BroadPhase/PairFindingJob.cs:431](../BroadPhase/PairFindingJob.cs)
- 返回值: `int`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `a` | in [ShapeCellBounds](ShapeCellBounds.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `b` | in [ShapeCellBounds](ShapeCellBounds.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |

### 伪代码

1. 如果满足 `!FatAabbOverlaps(in a.Cold, in b.Cold)`，进入条件分支。
2. 调用 `GetCellRange(...)`.
3. 调用 `GetCellRange(...)`.
4. 更新 `int overlapMinX`.
5. 更新 `int overlapMinY`.
6. 更新 `int overlapMaxX`.
7. 更新 `int overlapMaxY`.
8. 如果满足 `overlapMinX > overlapMaxX || overlapMinY > overlapMaxY`，进入条件分支。
9. 返回 `-1`.
10. 返回 `overlapMinX + overlapMinY * GridWidth`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[ShapeCellBounds](ShapeCellBounds.md)

## GetCellRange

- 签名:

```csharp
void GetCellRange(in ShapeCellBounds bounds, out int minX, out int maxX, out int minY, out int maxY)
```

- 源码位置: [BroadPhase/PairFindingJob.cs:451](../BroadPhase/PairFindingJob.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `bounds` | in [ShapeCellBounds](ShapeCellBounds.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `minX` | out int | `out` 参数，方法会在返回前写入结果。 |
| `maxX` | out int | `out` 参数，方法会在返回前写入结果。 |
| `minY` | out int | `out` 参数，方法会在返回前写入结果。 |
| `maxY` | out int | `out` 参数，方法会在返回前写入结果。 |

### 伪代码

1. 更新 `minX`.
2. 更新 `maxX`.
3. 更新 `minY`.
4. 更新 `maxY`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[ShapeCellBounds](ShapeCellBounds.md)

## FatAabbOverlaps

- 签名:

```csharp
static bool FatAabbOverlaps(in ShapeCold a, in ShapeCold b)
```

- 源码位置: [BroadPhase/PairFindingJob.cs:460](../BroadPhase/PairFindingJob.cs)
- 返回值: `bool`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `a` | in [ShapeCold](ShapeCold.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `b` | in [ShapeCold](ShapeCold.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |

### 伪代码

1. 返回 `a.FatMinX <= b.FatMaxX & a.FatMaxX >= b.FatMinX`.
2. 更新 `& a.FatMinY <`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[ShapeCold](ShapeCold.md)

## TryAddPair_DD

- 签名:

```csharp
void TryAddPair_DD(ref CellNarrowBuffer buf, ref CellBroadPhasePairList pairList, int movedPackedId, int hitPackedId, int movedLocalIdx, ushort movedAnchor, ushort hitAnchor, int currentCell)
```

- 源码位置: [BroadPhase/PairFindingJob.cs:467](../BroadPhase/PairFindingJob.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `buf` | ref [CellNarrowBuffer](CellNarrowBuffer.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| `pairList` | ref [CellBroadPhasePairList](CellBroadPhasePairList.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| `movedPackedId` | int | 句柄或标识，用于定位存储记录。 |
| `hitPackedId` | int | 句柄或标识，用于定位存储记录。 |
| `movedLocalIdx` | int | 句柄或标识，用于定位存储记录。 |
| `movedAnchor` | ushort | 调用方传入的业务参数。 |
| `hitAnchor` | ushort | 调用方传入的业务参数。 |
| `currentCell` | int | 调用方传入的业务参数。 |

### 伪代码

1. 如果满足 `movedPackedId == hitPackedId`，进入条件分支。
2. 如果满足 `!TryReadShapeCellBounds(movedPackedId, out ShapeCellBounds movedBounds`，进入条件分支。
3. 调用 `TryReadShapeCellBounds(...)`.
4. 返回 `void`.
5. 更新 `int ownerCell`.
6. 如果满足 `ownerCell != currentCell`，进入条件分支。
7. 更新 `int entityA`.
8. 更新 `int entityB`.
9. 如果满足 `entityA == entityB`，进入条件分支。
10. 更新 `int hitLocalIdx`.
11. 执行 `CellNarrowGatherFailureStages.DDHit);`.
12. 如果满足 `hitLocalIdx < 0`，进入条件分支。
13. 如果满足 `!PassesFilter(ref buf, movedLocalIdx, hitLocalIdx)`，进入条件分支。
14. 调用 `NormalizeDDPair(...)`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[CellBroadPhasePairList](CellBroadPhasePairList.md), [CellNarrowBuffer](CellNarrowBuffer.md), [CellNarrowGatherFailureStages](CellNarrowGatherFailureStages.md), [CellNarrowOverflowReasons](CellNarrowOverflowReasons.md), [CollisionFilterFunc](CollisionFilterFunc.md), [PairType](PairType.md), [ShapeCellBounds](ShapeCellBounds.md)

## TryAddPair_DS

- 签名:

```csharp
void TryAddPair_DS(ref CellNarrowBuffer buf, ref CellBroadPhasePairList pairList, int movedPackedId, int hitPackedId, int movedLocalIdx, ushort movedAnchor, ushort hitAnchor, int currentCell)
```

- 源码位置: [BroadPhase/PairFindingJob.cs:512](../BroadPhase/PairFindingJob.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `buf` | ref [CellNarrowBuffer](CellNarrowBuffer.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| `pairList` | ref [CellBroadPhasePairList](CellBroadPhasePairList.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| `movedPackedId` | int | 句柄或标识，用于定位存储记录。 |
| `hitPackedId` | int | 句柄或标识，用于定位存储记录。 |
| `movedLocalIdx` | int | 句柄或标识，用于定位存储记录。 |
| `movedAnchor` | ushort | 调用方传入的业务参数。 |
| `hitAnchor` | ushort | 调用方传入的业务参数。 |
| `currentCell` | int | 调用方传入的业务参数。 |

### 伪代码

1. 如果满足 `!TryReadShapeCellBounds(movedPackedId, out ShapeCellBounds movedBounds`，进入条件分支。
2. 调用 `TryReadShapeCellBounds(...)`.
3. 返回 `void`.
4. 更新 `int ownerCell`.
5. 如果满足 `ownerCell != currentCell`，进入条件分支。
6. 更新 `int hitLocalIdx`.
7. 执行 `CellNarrowGatherFailureStages.DSHit);`.
8. 如果满足 `hitLocalIdx < 0`，进入条件分支。
9. 如果满足 `!PassesFilter(ref buf, movedLocalIdx, hitLocalIdx)`，进入条件分支。
10. 更新 `bool added`.
11. 执行 `movedPackedId, hitPackedId, movedAnchor, hitAnchor, PairType.DS);`.
12. 如果满足 `pairList.OverflowFlag != 0) { buf.MarkOverflow(CellNarrowOverflowReasons.PairCache`，进入条件分支。
13. 如果满足 `!added`，进入条件分支。
14. 调用 `AppendPairToBuffer(...)`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[CellBroadPhasePairList](CellBroadPhasePairList.md), [CellNarrowBuffer](CellNarrowBuffer.md), [CellNarrowGatherFailureStages](CellNarrowGatherFailureStages.md), [CellNarrowOverflowReasons](CellNarrowOverflowReasons.md), [PairType](PairType.md), [ShapeCellBounds](ShapeCellBounds.md)

## EnsureGathered

- 签名:

```csharp
int EnsureGathered(ref CellNarrowBuffer buf, int packedShapeId, ushort anchorCell, int stage)
```

- 源码位置: [BroadPhase/PairFindingJob.cs:549](../BroadPhase/PairFindingJob.cs)
- 返回值: `int`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `buf` | ref [CellNarrowBuffer](CellNarrowBuffer.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| `packedShapeId` | int | 句柄或标识，用于定位存储记录。 |
| `anchorCell` | ushort | 调用方传入的业务参数。 |
| `stage` | int | 调用方传入的业务参数。 |

### 伪代码

1. 循环处理 `for (int k = 0; k < buf.UniqueCount; k++)`.
2. 如果满足 `buf.OrigPackedShapeIds[k] == packedShapeId`，进入条件分支。
3. 返回 `k`.
4. 如果满足 `buf.UniqueCount >= MaxShapesPerCell`，进入条件分支。
5. 调用 `buf.MarkGatherFailure(...)`.
6. 执行 `packedShapeId, MaxShapesPerCell);`.
7. 返回 `-1`.
8. 更新 `int entityIndex`.
9. 更新 `int shapeSlot`.
10. 更新 `EntityInfo* info`.
11. 如果满足 `info->ArchetypeIndex < 0`，进入条件分支。
12. 调用 `buf.MarkGatherFailure(...)`.
13. 执行 `packedShapeId, MaxShapesPerCell);`.
14. 返回 `-CellNarrowGatherFailureReasons.InvalidEntity`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[CellNarrowBuffer](CellNarrowBuffer.md), [CellNarrowGatherFailureReasons](CellNarrowGatherFailureReasons.md), [JointStore](JointStore.md), [NarrowPhaseConstants](NarrowPhaseConstants.md), [PhysTransform](PhysTransform.md), [ShapeBP](ShapeBP.md), [ShapeMat](ShapeMat.md), [ShapeType](ShapeType.md)
