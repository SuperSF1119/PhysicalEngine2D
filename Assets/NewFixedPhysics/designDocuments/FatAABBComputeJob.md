# FatAABBComputeJob

## 开头综述

- 类型: `struct`
- 命名空间: `CustomECS.Physics`
- 说明: Pre-A: SIMD 两遍式 FatAABB 增量计算。IJobParallelFor 范围 [0, ChunkCount)。 Pass 1 (SIMD 4-wide): 对 [0, HWM) 每 4 slot 无分支计算 WorldAABB + Containment, abs-rotation [AABB](AABB.md) 变换, 全部 int4 运算。写回 [ShapeCold](ShapeCold.md).FatAABB。 Pass 2 (标量): 仅遍历 needsUpdate 的 slot (~20%), Cell diff + per-Cell 请求发射 (atomic append)。 对应文档: Docs/Modules/M02/BroadPhaseJobs.md §Pre-A
- 源码位置:
  - [BroadPhase/FatAABBComputeJob.cs:123](../BroadPhase/FatAABBComputeJob.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `ChunkEntries` | [PreAChunkEntry](PreAChunkEntry.md)* | 非托管指针字段，需由创建和释放逻辑维护生命周期。 |
| `Lookup` | [GatherLookup](GatherLookup.md)* | per-Chunk 输入数组 [ChunkCount]: 主线程预收集的 (ChunkBuffer, Arch, HWM) |
| `SlotIndex` | int | per-Chunk 输入数组 [ChunkCount]: 主线程预收集的 (ChunkBuffer, Arch, HWM) |
| `CellTracker` | [CellTrackerStore](CellTrackerStore.md)* | 当前处理的 Companion Slot 索引 (0-3), 决定读哪个 [ShapeBP](ShapeBP.md)/[ShapeCold](ShapeCold.md) |
| `RequestBuffers` | [PerCellRequestBuffers](PerCellRequestBuffers.md)* | [CellTrackerStore](CellTrackerStore.md) 指针 (Pass 2 读旧 ProxyKeys + CellCount) |
| `ChangedShapes` | [ChangedShapeBuffer](ChangedShapeBuffer.md)* | per-Cell 请求缓冲 (Pass 2 atomic append) |
| `Diagnostics` | [PreADiagnosticBuffer](PreADiagnosticBuffer.md)* | Pre-A → Post-A staging: tracker 布局变化记录 (Pass 2 atomic append) |
| `ForceUpdateAll` | int | Pre-A → Post-A staging: tracker 布局变化记录 (Pass 2 atomic append) |
| `TransformPosXFieldIndex` | int | Pre-A overflow retry 强制全量更新标志: 1 = 跳过 Containment 检测, 所有 active slot 均视为 needsUpdate。 原因: 首次 Pre-A 已将新 FatAABB 写回 [ShapeCold](ShapeCold.md), retry 时 Containment 必然为 true (WorldAABB ⊂ newFatAABB), 导致不再发射 BVH 请求, BVH/CellTracker 状态残缺。ForceUpdateAll = 1 时 needsUpdate = active, 绕过此问题。 正常首次 Pre-A 设为 0; HandlePreAOverflow retry 路径设为 1。 |
| `GridWidth` | int | [PhysTransform](PhysTransform.md) 的 PosX SoA 列在 Chunk 内的字节偏移 (从 Archetype.FieldOffsets 获取) |
| `GridHeight` | int | Grid 宽度 (Cell 列数) |
| `CellSizeInv_Q16` | int | Grid 高度 (Cell 行数) |
| `FatMargin_Q16` | int | CellSize 的倒数: (1L &lt;&lt; 32) / GridCellSize_Q16。与 [PerCellBVHArray](PerCellBVHArray.md).CellSizeInv_Q16 同值。 |
| `MAX_CAP` | int | FatAABB 膨胀距离 (Q16.16): Settings.FatAABBMargin 量化后 |

### 方法参数总览

| 方法 | 参数 | 类型 | 注解 |
|---|---|---|---|
| [Execute](#execute) | `entryIndex` | int | 句柄或标识，用于定位存储记录。 |
| [EmitCellRequests](#emitcellrequests) | `packedShapeId` | int | 句柄或标识，用于定位存储记录。 |
| [EmitCellRequests](#emitcellrequests) | `cellTrackerId` | int | 句柄或标识，用于定位存储记录。 |
| [EmitCellRequests](#emitcellrequests) | `anchorCell` | ushort | 调用方传入的业务参数。 |
| [EmitCellRequests](#emitcellrequests) | `newTreeType` | byte | 调用方传入的业务参数。 |
| [EmitCellRequests](#emitcellrequests) | `fatMinX` | int | 调用方传入的业务参数。 |
| [EmitCellRequests](#emitcellrequests) | `fatMinY` | int | 调用方传入的业务参数。 |
| [EmitCellRequests](#emitcellrequests) | `fatMaxX` | int | 调用方传入的业务参数。 |
| [EmitCellRequests](#emitcellrequests) | `fatMaxY` | int | 调用方传入的业务参数。 |
| [EmitCellRequests](#emitcellrequests) | `newMinCX` | int | 调用方传入的业务参数。 |
| [EmitCellRequests](#emitcellrequests) | `newMaxCX` | int | 调用方传入的业务参数。 |
| [EmitCellRequests](#emitcellrequests) | `newMinCY` | int | 调用方传入的业务参数。 |
| [EmitCellRequests](#emitcellrequests) | `newMaxCY` | int | 调用方传入的业务参数。 |
| [EmitCellRequests](#emitcellrequests) | `entityIndex` | int | ECS 实体或实体索引，用于定位组件数据。 |
| [EmitCellRequests](#emitcellrequests) | `row` | int | 调用方传入的业务参数。 |
| [EmitCellRequests](#emitcellrequests) | `chunkIndex` | int | 句柄或标识，用于定位存储记录。 |
| [EmitCellRequests](#emitcellrequests) | `worldMinX` | int | 调用方传入的业务参数。 |
| [EmitCellRequests](#emitcellrequests) | `worldMinY` | int | 调用方传入的业务参数。 |
| [EmitCellRequests](#emitcellrequests) | `worldMaxX` | int | 调用方传入的业务参数。 |
| [EmitCellRequests](#emitcellrequests) | `worldMaxY` | int | 调用方传入的业务参数。 |
| [EmitCellRequests](#emitcellrequests) | `localMinX` | int | 调用方传入的业务参数。 |
| [EmitCellRequests](#emitcellrequests) | `localMinY` | int | 调用方传入的业务参数。 |
| [EmitCellRequests](#emitcellrequests) | `localMaxX` | int | 调用方传入的业务参数。 |
| [EmitCellRequests](#emitcellrequests) | `localMaxY` | int | 调用方传入的业务参数。 |
| [EmitCellRequests](#emitcellrequests) | `posXRaw` | long | 调用方传入的业务参数。 |
| [EmitCellRequests](#emitcellrequests) | `posYRaw` | long | 调用方传入的业务参数。 |
| [EmitCellRequests](#emitcellrequests) | `rotCRaw` | long | 调用方传入的业务参数。 |
| [EmitCellRequests](#emitcellrequests) | `rotSRaw` | long | 调用方传入的业务参数。 |
| [RecordPreADiagnostic](#recordpreadiagnostic) | `reason` | [PreADiagnosticReason](PreADiagnosticReason.md) | 调用方传入的业务参数。 |
| [RecordPreADiagnostic](#recordpreadiagnostic) | `packedShapeId` | int | 句柄或标识，用于定位存储记录。 |
| [RecordPreADiagnostic](#recordpreadiagnostic) | `entityIndex` | int | ECS 实体或实体索引，用于定位组件数据。 |
| [RecordPreADiagnostic](#recordpreadiagnostic) | `row` | int | 调用方传入的业务参数。 |
| [RecordPreADiagnostic](#recordpreadiagnostic) | `chunkIndex` | int | 句柄或标识，用于定位存储记录。 |
| [RecordPreADiagnostic](#recordpreadiagnostic) | `cellTrackerId` | int | 句柄或标识，用于定位存储记录。 |
| [RecordPreADiagnostic](#recordpreadiagnostic) | `treeType` | byte | 调用方传入的业务参数。 |
| [RecordPreADiagnostic](#recordpreadiagnostic) | `newCellCount` | int | 数量、容量或边界参数。 |
| [RecordPreADiagnostic](#recordpreadiagnostic) | `oldCellCount` | int | 数量、容量或边界参数。 |
| [RecordPreADiagnostic](#recordpreadiagnostic) | `fatMinX` | int | 调用方传入的业务参数。 |
| [RecordPreADiagnostic](#recordpreadiagnostic) | `fatMinY` | int | 调用方传入的业务参数。 |
| [RecordPreADiagnostic](#recordpreadiagnostic) | `fatMaxX` | int | 调用方传入的业务参数。 |
| [RecordPreADiagnostic](#recordpreadiagnostic) | `fatMaxY` | int | 调用方传入的业务参数。 |
| [RecordPreADiagnostic](#recordpreadiagnostic) | `newMinCX` | int | 调用方传入的业务参数。 |
| [RecordPreADiagnostic](#recordpreadiagnostic) | `newMaxCX` | int | 调用方传入的业务参数。 |
| [RecordPreADiagnostic](#recordpreadiagnostic) | `newMinCY` | int | 调用方传入的业务参数。 |
| [RecordPreADiagnostic](#recordpreadiagnostic) | `newMaxCY` | int | 调用方传入的业务参数。 |
| [RecordPreADiagnostic](#recordpreadiagnostic) | `worldMinX` | int | 调用方传入的业务参数。 |
| [RecordPreADiagnostic](#recordpreadiagnostic) | `worldMinY` | int | 调用方传入的业务参数。 |
| [RecordPreADiagnostic](#recordpreadiagnostic) | `worldMaxX` | int | 调用方传入的业务参数。 |
| [RecordPreADiagnostic](#recordpreadiagnostic) | `worldMaxY` | int | 调用方传入的业务参数。 |
| [RecordPreADiagnostic](#recordpreadiagnostic) | `localMinX` | int | 调用方传入的业务参数。 |
| [RecordPreADiagnostic](#recordpreadiagnostic) | `localMinY` | int | 调用方传入的业务参数。 |
| [RecordPreADiagnostic](#recordpreadiagnostic) | `localMaxX` | int | 调用方传入的业务参数。 |
| [RecordPreADiagnostic](#recordpreadiagnostic) | `localMaxY` | int | 调用方传入的业务参数。 |
| [RecordPreADiagnostic](#recordpreadiagnostic) | `posXRaw` | long | 调用方传入的业务参数。 |
| [RecordPreADiagnostic](#recordpreadiagnostic) | `posYRaw` | long | 调用方传入的业务参数。 |
| [RecordPreADiagnostic](#recordpreadiagnostic) | `rotCRaw` | long | 调用方传入的业务参数。 |
| [RecordPreADiagnostic](#recordpreadiagnostic) | `rotSRaw` | long | 调用方传入的业务参数。 |
| [RecordSuspiciousRotationDiagnostics](#recordsuspiciousrotationdiagnostics) | `rowBase` | int | 调用方传入的业务参数。 |
| [RecordSuspiciousRotationDiagnostics](#recordsuspiciousrotationdiagnostics) | `hwm` | int | 调用方传入的业务参数。 |
| [RecordSuspiciousRotationDiagnostics](#recordsuspiciousrotationdiagnostics) | `activeMask` | int | 调用方传入的业务参数。 |
| [RecordSuspiciousRotationDiagnostics](#recordsuspiciousrotationdiagnostics) | `entityIndices` | int* | ECS 实体或实体索引，用于定位组件数据。 |
| [RecordSuspiciousRotationDiagnostics](#recordsuspiciousrotationdiagnostics) | `bodyStateArr` | [PhysBodyState](PhysBodyState.md)* | 调用方传入的业务参数。 |
| [RecordSuspiciousRotationDiagnostics](#recordsuspiciousrotationdiagnostics) | `coldArr` | [ShapeCold](ShapeCold.md)* | 调用方传入的业务参数。 |
| [RecordSuspiciousRotationDiagnostics](#recordsuspiciousrotationdiagnostics) | `bpArr` | [ShapeBP](ShapeBP.md)* | 调用方传入的业务参数。 |
| [RecordSuspiciousRotationDiagnostics](#recordsuspiciousrotationdiagnostics) | `chunkIndex` | int | 句柄或标识，用于定位存储记录。 |
| [RecordSuspiciousRotationDiagnostics](#recordsuspiciousrotationdiagnostics) | `posX` | int4 | 调用方传入的业务参数。 |
| [RecordSuspiciousRotationDiagnostics](#recordsuspiciousrotationdiagnostics) | `posY` | int4 | 调用方传入的业务参数。 |
| [RecordSuspiciousRotationDiagnostics](#recordsuspiciousrotationdiagnostics) | `rotC` | int4 | 调用方传入的业务参数。 |
| [RecordSuspiciousRotationDiagnostics](#recordsuspiciousrotationdiagnostics) | `rotS` | int4 | 调用方传入的业务参数。 |
| [RecordSuspiciousRotationDiagnostics](#recordsuspiciousrotationdiagnostics) | `worldMinX` | int4 | 调用方传入的业务参数。 |
| [RecordSuspiciousRotationDiagnostics](#recordsuspiciousrotationdiagnostics) | `worldMinY` | int4 | 调用方传入的业务参数。 |
| [RecordSuspiciousRotationDiagnostics](#recordsuspiciousrotationdiagnostics) | `worldMaxX` | int4 | 调用方传入的业务参数。 |
| [RecordSuspiciousRotationDiagnostics](#recordsuspiciousrotationdiagnostics) | `worldMaxY` | int4 | 调用方传入的业务参数。 |
| [RecordSuspiciousRotationDiagnostics](#recordsuspiciousrotationdiagnostics) | `fatMinX` | int4 | 调用方传入的业务参数。 |
| [RecordSuspiciousRotationDiagnostics](#recordsuspiciousrotationdiagnostics) | `fatMinY` | int4 | 调用方传入的业务参数。 |
| [RecordSuspiciousRotationDiagnostics](#recordsuspiciousrotationdiagnostics) | `fatMaxX` | int4 | 调用方传入的业务参数。 |
| [RecordSuspiciousRotationDiagnostics](#recordsuspiciousrotationdiagnostics) | `fatMaxY` | int4 | 调用方传入的业务参数。 |
| [RecordSuspiciousRotationDiagnostics](#recordsuspiciousrotationdiagnostics) | `colPosX` | long* | 调用方传入的业务参数。 |
| [RecordSuspiciousRotationDiagnostics](#recordsuspiciousrotationdiagnostics) | `colPosY` | long* | 调用方传入的业务参数。 |
| [RecordSuspiciousRotationDiagnostics](#recordsuspiciousrotationdiagnostics) | `colRotC` | long* | 调用方传入的业务参数。 |
| [RecordSuspiciousRotationDiagnostics](#recordsuspiciousrotationdiagnostics) | `colRotS` | long* | 调用方传入的业务参数。 |
| [Lane](#lane) | `value` | int4 | 调用方传入的业务参数。 |
| [Lane](#lane) | `lane` | int | 调用方传入的业务参数。 |
| [CellRangeMatchesExisting](#cellrangematchesexisting) | `cellTrackerId` | int | 句柄或标识，用于定位存储记录。 |
| [CellRangeMatchesExisting](#cellrangematchesexisting) | `treeType` | byte | 调用方传入的业务参数。 |
| [CellRangeMatchesExisting](#cellrangematchesexisting) | `minCX` | int | 数量、容量或边界参数。 |
| [CellRangeMatchesExisting](#cellrangematchesexisting) | `maxCX` | int | 数量、容量或边界参数。 |
| [CellRangeMatchesExisting](#cellrangematchesexisting) | `minCY` | int | 数量、容量或边界参数。 |
| [CellRangeMatchesExisting](#cellrangematchesexisting) | `maxCY` | int | 数量、容量或边界参数。 |
| [FindOldSlot](#findoldslot) | `oldCellIndices` | int* | 调用方传入的业务参数。 |
| [FindOldSlot](#findoldslot) | `oldCellCount` | int | 数量、容量或边界参数。 |
| [FindOldSlot](#findoldslot) | `targetCellIdx` | int | 句柄或标识，用于定位存储记录。 |
| [FindNewSlot](#findnewslot) | `newCellIndices` | int* | 调用方传入的业务参数。 |
| [FindNewSlot](#findnewslot) | `newCellCount` | int | 数量、容量或边界参数。 |
| [FindNewSlot](#findnewslot) | `targetCellIdx` | int | 句柄或标识，用于定位存储记录。 |
| [GetCellRange](#getcellrange) | `fatMinX` | int | 调用方传入的业务参数。 |
| [GetCellRange](#getcellrange) | `fatMinY` | int | 调用方传入的业务参数。 |
| [GetCellRange](#getcellrange) | `fatMaxX` | int | 调用方传入的业务参数。 |
| [GetCellRange](#getcellrange) | `fatMaxY` | int | 调用方传入的业务参数。 |
| [GetCellRange](#getcellrange) | `minCX` | int | `out` 参数，方法会在返回前写入结果。 |
| [GetCellRange](#getcellrange) | `maxCX` | int | `out` 参数，方法会在返回前写入结果。 |
| [GetCellRange](#getcellrange) | `minCY` | int | `out` 参数，方法会在返回前写入结果。 |
| [GetCellRange](#getcellrange) | `maxCY` | int | `out` 参数，方法会在返回前写入结果。 |
| [MulQ16](#mulq16) | `a` | int4 | 调用方传入的业务参数。 |
| [MulQ16](#mulq16) | `b` | int4 | 调用方传入的业务参数。 |
| [LoadMask4](#loadmask4) | `mask` | ulong* | 调用方传入的业务参数。 |
| [LoadMask4](#loadmask4) | `row` | int | 调用方传入的业务参数。 |
| [LoadValidEntityMask4](#loadvalidentitymask4) | `entityIndices` | int* | ECS 实体或实体索引，用于定位组件数据。 |
| [LoadValidEntityMask4](#loadvalidentitymask4) | `row` | int | 调用方传入的业务参数。 |
| [LoadValidEntityMask4](#loadvalidentitymask4) | `hwm` | int | 调用方传入的业务参数。 |
| [QuantizeLoad4](#quantizeload4) | `col` | long* | 调用方传入的业务参数。 |
| [QuantizeLoad4](#quantizeload4) | `row` | int | 调用方传入的业务参数。 |
| [QuantizeLoad4](#quantizeload4) | `hwm` | int | 调用方传入的业务参数。 |
| [LoadLocalAABB4](#loadlocalaabb4) | `bpArr` | [ShapeBP](ShapeBP.md)* | 调用方传入的业务参数。 |
| [LoadLocalAABB4](#loadlocalaabb4) | `row` | int | 调用方传入的业务参数。 |
| [LoadLocalAABB4](#loadlocalaabb4) | `hwm` | int | 调用方传入的业务参数。 |
| [LoadLocalAABB4](#loadlocalaabb4) | `minX` | int4 | `out` 参数，方法会在返回前写入结果。 |
| [LoadLocalAABB4](#loadlocalaabb4) | `minY` | int4 | `out` 参数，方法会在返回前写入结果。 |
| [LoadLocalAABB4](#loadlocalaabb4) | `maxX` | int4 | `out` 参数，方法会在返回前写入结果。 |
| [LoadLocalAABB4](#loadlocalaabb4) | `maxY` | int4 | `out` 参数，方法会在返回前写入结果。 |
| [LoadOldFatAABB4](#loadoldfataabb4) | `coldArr` | [ShapeCold](ShapeCold.md)* | 调用方传入的业务参数。 |
| [LoadOldFatAABB4](#loadoldfataabb4) | `row` | int | 调用方传入的业务参数。 |
| [LoadOldFatAABB4](#loadoldfataabb4) | `hwm` | int | 调用方传入的业务参数。 |
| [LoadOldFatAABB4](#loadoldfataabb4) | `minX` | int4 | `out` 参数，方法会在返回前写入结果。 |
| [LoadOldFatAABB4](#loadoldfataabb4) | `minY` | int4 | `out` 参数，方法会在返回前写入结果。 |
| [LoadOldFatAABB4](#loadoldfataabb4) | `maxX` | int4 | `out` 参数，方法会在返回前写入结果。 |
| [LoadOldFatAABB4](#loadoldfataabb4) | `maxY` | int4 | `out` 参数，方法会在返回前写入结果。 |
| [WriteBackFatAABB4](#writebackfataabb4) | `coldArr` | [ShapeCold](ShapeCold.md)* | 调用方传入的业务参数。 |
| [WriteBackFatAABB4](#writebackfataabb4) | `row` | int | 调用方传入的业务参数。 |
| [WriteBackFatAABB4](#writebackfataabb4) | `hwm` | int | 调用方传入的业务参数。 |
| [WriteBackFatAABB4](#writebackfataabb4) | `minX` | int4 | 数量、容量或边界参数。 |
| [WriteBackFatAABB4](#writebackfataabb4) | `minY` | int4 | 数量、容量或边界参数。 |
| [WriteBackFatAABB4](#writebackfataabb4) | `maxX` | int4 | 数量、容量或边界参数。 |
| [WriteBackFatAABB4](#writebackfataabb4) | `maxY` | int4 | 数量、容量或边界参数。 |
| [StoreTempAABB4](#storetempaabb4) | `minX` | int* | 数量、容量或边界参数。 |
| [StoreTempAABB4](#storetempaabb4) | `minY` | int* | 数量、容量或边界参数。 |
| [StoreTempAABB4](#storetempaabb4) | `maxX` | int* | 数量、容量或边界参数。 |
| [StoreTempAABB4](#storetempaabb4) | `maxY` | int* | 数量、容量或边界参数。 |
| [StoreTempAABB4](#storetempaabb4) | `row` | int | 调用方传入的业务参数。 |
| [StoreTempAABB4](#storetempaabb4) | `wMinX` | int4 | 调用方传入的业务参数。 |
| [StoreTempAABB4](#storetempaabb4) | `wMinY` | int4 | 调用方传入的业务参数。 |
| [StoreTempAABB4](#storetempaabb4) | `wMaxX` | int4 | 调用方传入的业务参数。 |
| [StoreTempAABB4](#storetempaabb4) | `wMaxY` | int4 | 调用方传入的业务参数。 |

### 内部引用

[AABB](AABB.md), [CellTrackerStore](CellTrackerStore.md), [ChangedShapeBuffer](ChangedShapeBuffer.md), [GatherLookup](GatherLookup.md), [PerCellBVHArray](PerCellBVHArray.md), [PerCellRequestBuffers](PerCellRequestBuffers.md), [PhysBodyState](PhysBodyState.md), [PhysTransform](PhysTransform.md), [PreAChunkEntry](PreAChunkEntry.md), [PreADiagnosticBuffer](PreADiagnosticBuffer.md), [PreADiagnosticReason](PreADiagnosticReason.md), [ShapeBP](ShapeBP.md), [ShapeCold](ShapeCold.md)

## Execute

每 Chunk 最大容量 (stackalloc 上限)

- 签名:

```csharp
public void Execute(int entryIndex)
```

- 源码位置: [BroadPhase/FatAABBComputeJob.cs:165](../BroadPhase/FatAABBComputeJob.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `entryIndex` | int | 句柄或标识，用于定位存储记录。 |

### 伪代码

1. 更新 `ref var entry`.
2. 更新 `Archetype* arch`.
3. 更新 `byte* chunkBuf`.
4. 更新 `int hwm`.
5. 如果满足 `hwm <= 0`，进入条件分支。
6. 更新 `int hwm4`.
7. 更新 `int cap`.
8. 更新 `int aliveMaskBytes`.
9. 更新 `int xfLocalIdx`.
10. 更新 `int xfFieldStart`.
11. 更新 `long* colPosX`.
12. 更新 `long* colPosY`.
13. 更新 `long* colRotC`.
14. 更新 `long* colRotS`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[AABB](AABB.md), [BodyType](BodyType.md), [PhysBodyState](PhysBodyState.md), [PhysTransform](PhysTransform.md), [ShapeBP](ShapeBP.md), [ShapeCold](ShapeCold.md)

## EmitCellRequests

- 签名:

```csharp
void EmitCellRequests(int packedShapeId, int cellTrackerId, ushort anchorCell, byte newTreeType, int fatMinX, int fatMinY, int fatMaxX, int fatMaxY, int newMinCX, int newMaxCX, int newMinCY, int newMaxCY, int entityIndex, int row, int chunkIndex, int worldMinX, int worldMinY, int worldMaxX, int worldMaxY, int localMinX, int localMinY, int localMaxX, int localMaxY, long posXRaw, long posYRaw, long rotCRaw, long rotSRaw)
```

- 源码位置: [BroadPhase/FatAABBComputeJob.cs:357](../BroadPhase/FatAABBComputeJob.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `packedShapeId` | int | 句柄或标识，用于定位存储记录。 |
| `cellTrackerId` | int | 句柄或标识，用于定位存储记录。 |
| `anchorCell` | ushort | 调用方传入的业务参数。 |
| `newTreeType` | byte | 调用方传入的业务参数。 |
| `fatMinX` | int | 调用方传入的业务参数。 |
| `fatMinY` | int | 调用方传入的业务参数。 |
| `fatMaxX` | int | 调用方传入的业务参数。 |
| `fatMaxY` | int | 调用方传入的业务参数。 |
| `newMinCX` | int | 调用方传入的业务参数。 |
| `newMaxCX` | int | 调用方传入的业务参数。 |
| `newMinCY` | int | 调用方传入的业务参数。 |
| `newMaxCY` | int | 调用方传入的业务参数。 |
| `entityIndex` | int | ECS 实体或实体索引，用于定位组件数据。 |
| `row` | int | 调用方传入的业务参数。 |
| `chunkIndex` | int | 句柄或标识，用于定位存储记录。 |
| `worldMinX` | int | 调用方传入的业务参数。 |
| `worldMinY` | int | 调用方传入的业务参数。 |
| `worldMaxX` | int | 调用方传入的业务参数。 |
| `worldMaxY` | int | 调用方传入的业务参数。 |
| `localMinX` | int | 调用方传入的业务参数。 |
| `localMinY` | int | 调用方传入的业务参数。 |
| `localMaxX` | int | 调用方传入的业务参数。 |
| `localMaxY` | int | 调用方传入的业务参数。 |
| `posXRaw` | long | 调用方传入的业务参数。 |
| `posYRaw` | long | 调用方传入的业务参数。 |
| `rotCRaw` | long | 调用方传入的业务参数。 |
| `rotSRaw` | long | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `int newCellCount`.
2. 如果满足 `cellTrackerId < 0`，进入条件分支。
3. 调用 `RecordPreADiagnostic(...)`.
4. 执行 `packedShapeId, entityIndex, row, chunkIndex,`.
5. 执行 `cellTrackerId, newTreeType, newCellCount, -1,`.
6. 执行 `fatMinX, fatMinY, fatMaxX, fatMaxY,`.
7. 执行 `newMinCX, newMaxCX, newMinCY, newMaxCY,`.
8. 执行 `worldMinX, worldMinY, worldMaxX, worldMaxY,`.
9. 执行 `localMinX, localMinY, localMaxX, localMaxY,`.
10. 执行 `posXRaw, posYRaw, rotCRaw, rotSRaw);`.
11. 调用 `System.Threading.Interlocked.Exchange(...)`.
12. 返回 `void`.
13. 如果满足 `(uint)newCellCount > CellTrackerStore.MaxCellSpan`，进入条件分支。
14. 调用 `RecordPreADiagnostic(...)`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[CellTrackerStore](CellTrackerStore.md), [PreADiagnosticReason](PreADiagnosticReason.md)

## RecordPreADiagnostic

- 签名:

```csharp
void RecordPreADiagnostic(PreADiagnosticReason reason, int packedShapeId, int entityIndex, int row, int chunkIndex, int cellTrackerId, byte treeType, int newCellCount, int oldCellCount, int fatMinX, int fatMinY, int fatMaxX, int fatMaxY, int newMinCX, int newMaxCX, int newMinCY, int newMaxCY, int worldMinX, int worldMinY, int worldMaxX, int worldMaxY, int localMinX, int localMinY, int localMaxX, int localMaxY, long posXRaw, long posYRaw, long rotCRaw, long rotSRaw)
```

- 源码位置: [BroadPhase/FatAABBComputeJob.cs:542](../BroadPhase/FatAABBComputeJob.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `reason` | [PreADiagnosticReason](PreADiagnosticReason.md) | 调用方传入的业务参数。 |
| `packedShapeId` | int | 句柄或标识，用于定位存储记录。 |
| `entityIndex` | int | ECS 实体或实体索引，用于定位组件数据。 |
| `row` | int | 调用方传入的业务参数。 |
| `chunkIndex` | int | 句柄或标识，用于定位存储记录。 |
| `cellTrackerId` | int | 句柄或标识，用于定位存储记录。 |
| `treeType` | byte | 调用方传入的业务参数。 |
| `newCellCount` | int | 数量、容量或边界参数。 |
| `oldCellCount` | int | 数量、容量或边界参数。 |
| `fatMinX` | int | 调用方传入的业务参数。 |
| `fatMinY` | int | 调用方传入的业务参数。 |
| `fatMaxX` | int | 调用方传入的业务参数。 |
| `fatMaxY` | int | 调用方传入的业务参数。 |
| `newMinCX` | int | 调用方传入的业务参数。 |
| `newMaxCX` | int | 调用方传入的业务参数。 |
| `newMinCY` | int | 调用方传入的业务参数。 |
| `newMaxCY` | int | 调用方传入的业务参数。 |
| `worldMinX` | int | 调用方传入的业务参数。 |
| `worldMinY` | int | 调用方传入的业务参数。 |
| `worldMaxX` | int | 调用方传入的业务参数。 |
| `worldMaxY` | int | 调用方传入的业务参数。 |
| `localMinX` | int | 调用方传入的业务参数。 |
| `localMinY` | int | 调用方传入的业务参数。 |
| `localMaxX` | int | 调用方传入的业务参数。 |
| `localMaxY` | int | 调用方传入的业务参数。 |
| `posXRaw` | long | 调用方传入的业务参数。 |
| `posYRaw` | long | 调用方传入的业务参数。 |
| `rotCRaw` | long | 调用方传入的业务参数。 |
| `rotSRaw` | long | 调用方传入的业务参数。 |

### 伪代码

1. 如果满足 `Diagnostics == null || Diagnostics->Records == null`，进入条件分支。
2. 返回 `void`.
3. 调用 `Add(...)`.
4. 更新 `Reason`.
5. 更新 `PackedShapeId`.
6. 更新 `EntityIndex`.
7. 更新 `SlotIndex`.
8. 更新 `CellTrackerId`.
9. 更新 `TreeType`.
10. 更新 `Row`.
11. 更新 `ChunkIndex`.
12. 更新 `NewCellCount`.
13. 更新 `OldCellCount`.
14. 更新 `NewMinCX`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[PreADiagnosticReason](PreADiagnosticReason.md), [PreADiagnosticRecord](PreADiagnosticRecord.md)

## RecordSuspiciousRotationDiagnostics

- 签名:

```csharp
void RecordSuspiciousRotationDiagnostics(int rowBase, int hwm, int activeMask, int* entityIndices, PhysBodyState* bodyStateArr, ShapeCold* coldArr, ShapeBP* bpArr, int chunkIndex, int4 posX, int4 posY, int4 rotC, int4 rotS, int4 worldMinX, int4 worldMinY, int4 worldMaxX, int4 worldMaxY, int4 fatMinX, int4 fatMinY, int4 fatMaxX, int4 fatMaxY, long* colPosX, long* colPosY, long* colRotC, long* colRotS)
```

- 源码位置: [BroadPhase/FatAABBComputeJob.cs:594](../BroadPhase/FatAABBComputeJob.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `rowBase` | int | 调用方传入的业务参数。 |
| `hwm` | int | 调用方传入的业务参数。 |
| `activeMask` | int | 调用方传入的业务参数。 |
| `entityIndices` | int* | ECS 实体或实体索引，用于定位组件数据。 |
| `bodyStateArr` | [PhysBodyState](PhysBodyState.md)* | 调用方传入的业务参数。 |
| `coldArr` | [ShapeCold](ShapeCold.md)* | 调用方传入的业务参数。 |
| `bpArr` | [ShapeBP](ShapeBP.md)* | 调用方传入的业务参数。 |
| `chunkIndex` | int | 句柄或标识，用于定位存储记录。 |
| `posX` | int4 | 调用方传入的业务参数。 |
| `posY` | int4 | 调用方传入的业务参数。 |
| `rotC` | int4 | 调用方传入的业务参数。 |
| `rotS` | int4 | 调用方传入的业务参数。 |
| `worldMinX` | int4 | 调用方传入的业务参数。 |
| `worldMinY` | int4 | 调用方传入的业务参数。 |
| `worldMaxX` | int4 | 调用方传入的业务参数。 |
| `worldMaxY` | int4 | 调用方传入的业务参数。 |
| `fatMinX` | int4 | 调用方传入的业务参数。 |
| `fatMinY` | int4 | 调用方传入的业务参数。 |
| `fatMaxX` | int4 | 调用方传入的业务参数。 |
| `fatMaxY` | int4 | 调用方传入的业务参数。 |
| `colPosX` | long* | 调用方传入的业务参数。 |
| `colPosY` | long* | 调用方传入的业务参数。 |
| `colRotC` | long* | 调用方传入的业务参数。 |
| `colRotS` | long* | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `const long expectedLenSqQ16`.
2. 更新 `const long lenSqToleranceQ16`.
3. 循环处理 `for (int lane = 0; lane < 4; lane++)`.
4. 如果满足 `((activeMask >> lane) & 1) == 0`，进入条件分支。
5. 执行 `continue;`.
6. 更新 `int row`.
7. 如果满足 `row >= hwm`，进入条件分支。
8. 执行 `continue;`.
9. 更新 `int rotCQ16`.
10. 更新 `int rotSQ16`.
11. 更新 `long lenSqQ16`.
12. 更新 `long lenSqDeltaQ16`.
13. 执行 `? lenSqQ16 - expectedLenSqQ16`.
14. 执行 `: expectedLenSqQ16 - lenSqQ16;`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[BodyType](BodyType.md), [PhysBodyState](PhysBodyState.md), [PreADiagnosticReason](PreADiagnosticReason.md), [ShapeBP](ShapeBP.md), [ShapeCold](ShapeCold.md)

## Lane

- 签名:

```csharp
static int Lane(int4 value, int lane)
```

- 源码位置: [BroadPhase/FatAABBComputeJob.cs:657](../BroadPhase/FatAABBComputeJob.cs)
- 返回值: `int`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `value` | int4 | 调用方传入的业务参数。 |
| `lane` | int | 调用方传入的业务参数。 |

### 伪代码

1. 调用 `switch(...)`.
2. 执行 `case 0: return value.x;`.
3. 执行 `case 1: return value.y;`.
4. 执行 `case 2: return value.z;`.
5. 执行 `default: return value.w;`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

## CellRangeMatchesExisting

- 签名:

```csharp
bool CellRangeMatchesExisting(int cellTrackerId, byte treeType, int minCX, int maxCX, int minCY, int maxCY)
```

- 源码位置: [BroadPhase/FatAABBComputeJob.cs:669](../BroadPhase/FatAABBComputeJob.cs)
- 返回值: `bool`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `cellTrackerId` | int | 句柄或标识，用于定位存储记录。 |
| `treeType` | byte | 调用方传入的业务参数。 |
| `minCX` | int | 数量、容量或边界参数。 |
| `maxCX` | int | 数量、容量或边界参数。 |
| `minCY` | int | 数量、容量或边界参数。 |
| `maxCY` | int | 数量、容量或边界参数。 |

### 伪代码

1. 如果满足 `cellTrackerId < 0`，进入条件分支。
2. 如果满足 `CellTracker->GetTreeType(cellTrackerId) != treeType`，进入条件分支。
3. 更新 `int expectedCount`.
4. 更新 `int oldCellCount`.
5. 如果满足 `oldCellCount != expectedCount`，进入条件分支。
6. 更新 `int* oldCellIndices`.
7. 循环处理 `for (int cy = minCY; cy <= maxCY; cy++)`.
8. 循环处理 `for (int cx = minCX; cx <= maxCX; cx++)`.
9. 更新 `int cellIdx`.
10. 如果满足 `FindOldSlot(oldCellIndices, oldCellCount, cellIdx) < 0`，进入条件分支。
11. 返回 `false`.
12. 返回 `true`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

## FindOldSlot

- 签名:

```csharp
static int FindOldSlot(int* oldCellIndices, int oldCellCount, int targetCellIdx)
```

- 源码位置: [BroadPhase/FatAABBComputeJob.cs:702](../BroadPhase/FatAABBComputeJob.cs)
- 返回值: `int`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `oldCellIndices` | int* | 调用方传入的业务参数。 |
| `oldCellCount` | int | 数量、容量或边界参数。 |
| `targetCellIdx` | int | 句柄或标识，用于定位存储记录。 |

### 伪代码

1. 循环处理 `for (int i = 0; i < oldCellCount; i++)`.
2. 如果满足 `oldCellIndices[i] == targetCellIdx`，进入条件分支。
3. 返回 `i`.
4. 返回 `-1`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

## FindNewSlot

- 签名:

```csharp
static int FindNewSlot(int* newCellIndices, int newCellCount, int targetCellIdx)
```

- 源码位置: [BroadPhase/FatAABBComputeJob.cs:713](../BroadPhase/FatAABBComputeJob.cs)
- 返回值: `int`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `newCellIndices` | int* | 调用方传入的业务参数。 |
| `newCellCount` | int | 数量、容量或边界参数。 |
| `targetCellIdx` | int | 句柄或标识，用于定位存储记录。 |

### 伪代码

1. 循环处理 `for (int i = 0; i < newCellCount; i++)`.
2. 如果满足 `newCellIndices[i] == targetCellIdx`，进入条件分支。
3. 返回 `i`.
4. 返回 `-1`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

## GetCellRange

- 签名:

```csharp
void GetCellRange(int fatMinX, int fatMinY, int fatMaxX, int fatMaxY, out int minCX, out int maxCX, out int minCY, out int maxCY)
```

- 源码位置: [BroadPhase/FatAABBComputeJob.cs:732](../BroadPhase/FatAABBComputeJob.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `fatMinX` | int | 调用方传入的业务参数。 |
| `fatMinY` | int | 调用方传入的业务参数。 |
| `fatMaxX` | int | 调用方传入的业务参数。 |
| `fatMaxY` | int | 调用方传入的业务参数。 |
| `minCX` | out int | `out` 参数，方法会在返回前写入结果。 |
| `maxCX` | out int | `out` 参数，方法会在返回前写入结果。 |
| `minCY` | out int | `out` 参数，方法会在返回前写入结果。 |
| `maxCY` | out int | `out` 参数，方法会在返回前写入结果。 |

### 伪代码

1. 更新 `minCX`.
2. 更新 `maxCX`.
3. 更新 `minCY`.
4. 更新 `maxCY`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

## MulQ16

- 签名:

```csharp
static int4 MulQ16(int4 a, int4 b)
```

- 源码位置: [BroadPhase/FatAABBComputeJob.cs:751](../BroadPhase/FatAABBComputeJob.cs)
- 返回值: `int4`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `a` | int4 | 调用方传入的业务参数。 |
| `b` | int4 | 调用方传入的业务参数。 |

### 伪代码

1. 返回 `new int4(`.
2. 执行 `(int)(((long)a.x * b.x) >> 16),`.
3. 执行 `(int)(((long)a.y * b.y) >> 16),`.
4. 执行 `(int)(((long)a.z * b.z) >> 16),`.
5. 执行 `(int)(((long)a.w * b.w) >> 16));`.

### 代码注解

- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

## LoadMask4

- 签名:

```csharp
static bool4 LoadMask4(ulong* mask, int row)
```

- 源码位置: [BroadPhase/FatAABBComputeJob.cs:770](../BroadPhase/FatAABBComputeJob.cs)
- 返回值: `bool4`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `mask` | ulong* | 调用方传入的业务参数。 |
| `row` | int | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `int word`.
2. 更新 `int bit`.
3. 更新 `ulong w`.
4. 返回 `new bool4(`.
5. 更新 `((w >> bit) & 1) !`.
6. 更新 `((w >> (bit + 1)) & 1) !`.
7. 更新 `((w >> (bit + 2)) & 1) !`.
8. 更新 `((w >> (bit + 3)) & 1) !`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

## LoadValidEntityMask4

- 签名:

```csharp
static bool4 LoadValidEntityMask4(int* entityIndices, int row, int hwm)
```

- 源码位置: [BroadPhase/FatAABBComputeJob.cs:790](../BroadPhase/FatAABBComputeJob.cs)
- 返回值: `bool4`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `entityIndices` | int* | ECS 实体或实体索引，用于定位组件数据。 |
| `row` | int | 调用方传入的业务参数。 |
| `hwm` | int | 调用方传入的业务参数。 |

### 伪代码

1. 返回 `new bool4(`.
2. 更新 `entityIndices[row + 0]!`.
3. 更新 `entityIndices[row + 1]!`.
4. 更新 `entityIndices[row + 2] !`.
5. 更新 `entityIndices[row + 3] !`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

## QuantizeLoad4

- 签名:

```csharp
static int4 QuantizeLoad4(long* col, int row, int hwm)
```

- 源码位置: [BroadPhase/FatAABBComputeJob.cs:804](../BroadPhase/FatAABBComputeJob.cs)
- 返回值: `int4`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `col` | long* | 调用方传入的业务参数。 |
| `row` | int | 调用方传入的业务参数。 |
| `hwm` | int | 调用方传入的业务参数。 |

### 伪代码

1. 返回 `new int4(`.
2. 执行 `row + 0 < hwm ? (int)(col[row + 0] >> 16) : 0,`.
3. 执行 `row + 1 < hwm ? (int)(col[row + 1] >> 16) : 0,`.
4. 执行 `row + 2 < hwm ? (int)(col[row + 2] >> 16) : 0,`.
5. 执行 `row + 3 < hwm ? (int)(col[row + 3] >> 16) : 0);`.

### 代码注解

- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

## LoadLocalAABB4

- 签名:

```csharp
static void LoadLocalAABB4(ShapeBP* bpArr, int row, int hwm, out int4 minX, out int4 minY, out int4 maxX, out int4 maxY)
```

- 源码位置: [BroadPhase/FatAABBComputeJob.cs:814](../BroadPhase/FatAABBComputeJob.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `bpArr` | [ShapeBP](ShapeBP.md)* | 调用方传入的业务参数。 |
| `row` | int | 调用方传入的业务参数。 |
| `hwm` | int | 调用方传入的业务参数。 |
| `minX` | out int4 | `out` 参数，方法会在返回前写入结果。 |
| `minY` | out int4 | `out` 参数，方法会在返回前写入结果。 |
| `maxX` | out int4 | `out` 参数，方法会在返回前写入结果。 |
| `maxY` | out int4 | `out` 参数，方法会在返回前写入结果。 |

### 伪代码

1. 更新 `minX`.
2. 循环处理 `for (int i = 0; i < 4 && row + i < hwm; i++)`.
3. 更新 `ref var bp`.
4. 更新 `minX[i]`.
5. 更新 `minY[i]`.
6. 更新 `maxX[i]`.
7. 更新 `maxY[i]`.

### 代码注解

- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[ShapeBP](ShapeBP.md)

## LoadOldFatAABB4

- 签名:

```csharp
static void LoadOldFatAABB4(ShapeCold* coldArr, int row, int hwm, out int4 minX, out int4 minY, out int4 maxX, out int4 maxY)
```

- 源码位置: [BroadPhase/FatAABBComputeJob.cs:832](../BroadPhase/FatAABBComputeJob.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `coldArr` | [ShapeCold](ShapeCold.md)* | 调用方传入的业务参数。 |
| `row` | int | 调用方传入的业务参数。 |
| `hwm` | int | 调用方传入的业务参数。 |
| `minX` | out int4 | `out` 参数，方法会在返回前写入结果。 |
| `minY` | out int4 | `out` 参数，方法会在返回前写入结果。 |
| `maxX` | out int4 | `out` 参数，方法会在返回前写入结果。 |
| `maxY` | out int4 | `out` 参数，方法会在返回前写入结果。 |

### 伪代码

1. 更新 `minX`.
2. 循环处理 `for (int i = 0; i < 4 && row + i < hwm; i++)`.
3. 更新 `ref var cold`.
4. 更新 `minX[i]`.
5. 更新 `minY[i]`.
6. 更新 `maxX[i]`.
7. 更新 `maxY[i]`.

### 代码注解

- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[ShapeCold](ShapeCold.md)

## WriteBackFatAABB4

- 签名:

```csharp
static void WriteBackFatAABB4(ShapeCold* coldArr, int row, int hwm, int4 minX, int4 minY, int4 maxX, int4 maxY)
```

- 源码位置: [BroadPhase/FatAABBComputeJob.cs:850](../BroadPhase/FatAABBComputeJob.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `coldArr` | [ShapeCold](ShapeCold.md)* | 调用方传入的业务参数。 |
| `row` | int | 调用方传入的业务参数。 |
| `hwm` | int | 调用方传入的业务参数。 |
| `minX` | int4 | 数量、容量或边界参数。 |
| `minY` | int4 | 数量、容量或边界参数。 |
| `maxX` | int4 | 数量、容量或边界参数。 |
| `maxY` | int4 | 数量、容量或边界参数。 |

### 伪代码

1. 循环处理 `for (int i = 0; i < 4 && row + i < hwm; i++)`.
2. 更新 `coldArr[row + i].FatMinX`.
3. 更新 `coldArr[row + i].FatMinY`.
4. 更新 `coldArr[row + i].FatMaxX`.
5. 更新 `coldArr[row + i].FatMaxY`.

### 代码注解

- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[ShapeCold](ShapeCold.md)

## StoreTempAABB4

- 签名:

```csharp
static void StoreTempAABB4(int* minX, int* minY, int* maxX, int* maxY, int row, int4 wMinX, int4 wMinY, int4 wMaxX, int4 wMaxY)
```

- 源码位置: [BroadPhase/FatAABBComputeJob.cs:866](../BroadPhase/FatAABBComputeJob.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `minX` | int* | 数量、容量或边界参数。 |
| `minY` | int* | 数量、容量或边界参数。 |
| `maxX` | int* | 数量、容量或边界参数。 |
| `maxY` | int* | 数量、容量或边界参数。 |
| `row` | int | 调用方传入的业务参数。 |
| `wMinX` | int4 | 调用方传入的业务参数。 |
| `wMinY` | int4 | 调用方传入的业务参数。 |
| `wMaxX` | int4 | 调用方传入的业务参数。 |
| `wMaxY` | int4 | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `*(int4*)(minX + row)`.
2. 更新 `*(int4*)(minY + row)`.
3. 更新 `*(int4*)(maxX + row)`.
4. 更新 `*(int4*)(maxY + row)`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
