# BroadPhaseJobs (宽相碰撞 Jobs)

> 所属模块: [M02 PolygonCollision](../Module_02_PolygonCollision.md)  
> 目标文件: `Systems/BroadPhaseSystem.cs`, `BroadPhase/PerCellBVH.cs`, `BroadPhase/CellBVHTree.cs`  
> 碰撞架构: [PerCellBVH.md](PerCellBVH.md) (持久 per-Cell 双树 BVH 设计)  
> Cell 跟踪: [CellTrackerStore.md](../Infrastructure/CellTrackerStore.md) (per-Shape BVH proxy 管理)  
> NarrowPhase Buffer: [TransientNarrowPhaseBuffer.md](TransientNarrowPhaseBuffer.md)  
> Shape 组件定义: [Infrastructure/ShapeStore.md](../Infrastructure/ShapeStore.md)  
> 架构: Body Chunk (InChunk: Body+Geo) + Companion Chunk (ShapeBP+ShapeMat+ShapeCold), 即时 Q16 量化

## 职责

per-Cell BVH 增量更新 + 双树 Pair-Finding + NarrowPhase Gather + Overflow Retry。

每帧从 **Body Chunk** (PhysTransform) + **Companion Chunk** (ShapeBP, ShapeCold) 增量更新 per-Cell 双树 BVH, 执行 per-Cell 双树查询找到 DD/DS 碰撞候选对, 同步收集 NarrowPhase 数据到 TransientNarrowPhaseBuffers。若 CellNarrowBuffer 容量不足, Phase B 只标记溢出 Cell, BroadPhaseSystem 同帧 Detect → Resize → Retry 溢出 Cell, 确保 NarrowPhase 读取的是完整候选对数据并完全基于 L1 缓存运行。

**关键设计**: PhysTransform (Q31.32) 在 Pre-A 中 **即时量化** 为 Q16.16 int32。Companion Chunk 组件使用 ECS 式 SoA 访问 (`chunk.GetShapeBP(slotIdx).Field(row)`)。BVH proxy userData 扩展为 64-bit (`PackedShapeId(32) | AnchorCell(16) | Pad(16)`)。

## 所属关系

- **输入**: Body Chunks (各含 PhysTransform + *Geo_N InChunk) + Companion Chunks (ShapeBP + ShapeMat + ShapeCold), PhysicsSettings (grid cell size), CellTrackerStore
- **输出**: PerCellRequestBuffers + ChangedShapes staging + TransientNarrowPhaseBuffers (per-Cell 去重 Shape 数据 + DD/DS 候选对索引; 溢出同帧扩容重试后才进入 NarrowPhase) → NarrowPhasePerCellJob
- **集成**: M01 Filter 数据存储在 Companion Chunk ShapeBP 中; M02 Geometry 存储在 Body Chunk *Geo_N 组件中; Body Transform 在 Body Chunk 中直读; 材质在 Companion Chunk ShapeMat 中

---

## BroadPhase 管线: Pre-A → Phase A → Post-A → Phase B → Overflow Retry

```
S01 BroadPhase 每帧管线:

  Pre-A: FatAABBComputeJob (per-shape 并行, 纯计算, 不修改 BVH)
    → PerCellRequestBuffers (per-Cell moveList / createList / destroyList)
    → ChangedShapes staging (per-shape tracker finalize 输入)
    → ShapeCold.FatAABB 更新

  Phase A: CellBVHUpdateJob (per-Cell 并行, IJobParallelFor)
    → per-Cell DynamicTree 修改 (DestroyProxy / MoveProxy / CreateProxy)
    → per-Cell MovedShapeList 生成
    → createList 的新 ProxyKey 写回 CellTrackerStore.ProxyKeys[newSlot]

  Post-A: CellTrackerFinalizeJob (per-shape, 轻量)
    → 按 ChangedShapes 重建 CellTrackerStore.CellIndices/CellCount/TreeType
    → retained proxy oldSlot → newSlot remap
    → 清理无效 ProxyKey/CellIndex slot

  Phase B: PairFindingJob (per-Cell 并行, IJobParallelFor, 只读 BVH)
    → 双树查询: DynamicTree → DD 对, StaticTree → DS 对
    → EnsureGathered: 双源 Gather (Body + Companion)
    → TransientNarrowPhaseBuffers (per-Cell CellNarrowBuffer)

  Overflow Retry (rare path, BroadPhaseSystem 内部正确性屏障)
    → 若 OverflowCellIds 非空: Complete Phase B → Resize CellNarrowBuffer → 仅重跑溢出 Cell
    → 确保 TransientNarrowPhaseBuffers 完整后再进入 NarrowPhase
```

---

## CellTracker slot 与 ChangedShapes 正确性约束

M02 broadphase 不允许从 slot 反推出 cell。`CellTrackerStore` 必须显式保存:

```csharp
ProxyKeys[MaxCellSpan]   // slot -> BVH proxyKey
CellIndices[MaxCellSpan] // slot -> 全局 cellIdx
CellCount
TreeType
```

slot 是 Shape 当前覆盖 cell 列表中的紧凑下标, 不是全局 `cellIdx`。所有 `FindOldSlot` 都必须按 `oldCellIndices[i] == cellIdx` 搜索。`DeriveCellIndexFromSlot` 不属于本方案。

Pre-A 在发射 per-cell 请求的同时, 必须输出 `ChangedShapes` staging, 供 Post-A 精确更新 tracker:

```csharp
public unsafe struct ChangedShapeBuffer
{
    public int Count;
    public int Capacity;
    public int* CellTrackerIds;        // [Capacity]
    public int* PackedShapeIds;        // [Capacity]
    public byte* NewCellCounts;        // [Capacity]
    public byte* NewTreeTypes;         // [Capacity]
    public int* NewCellIndices;        // [Capacity * MaxCellSpan]
    public sbyte* SourceOldSlots;      // [Capacity * MaxCellSpan], >=0 retained oldSlot, -1 create slot, -2 empty
}
```

`SourceOldSlots[newSlot]` 的语义:

- `>= 0`: 该 new cell 已存在于 old cells, Post-A 将 `ProxyKeys[oldSlot]` remap 到 `newSlot`。
- `-1`: 该 new cell 是 create, Phase A 会把新 proxyKey 写入 `ProxyKeys[newSlot]`, Post-A 不覆盖该 slot 的 ProxyKey。
- `-2`: 无效 slot, Post-A 清空为 `ProxyKey = -1, CellIndex = -1`。

若 `TreeType` 改变, 不允许把旧 proxy 当作 move/retained 处理。Pre-A 必须对 old cells 全部发射 destroy, 对 new cells 全部发射 create, 并在 ChangedShapes 中记录新的 `TreeType`。

---

## Pre-A: FatAABBComputeJob (per-shape 并行, SIMD 两遍式)

### 职责

对每个 awake 的 Dynamic/Kinematic Shape, 计算 newFatAABB, 确定 Cell 集合变化, 生成 per-Cell 请求列表。此阶段不修改 BVH 树, 只写 PerCellRequestBuffers 和 ShapeCold.FatAABB。

**执行模式**: SIMD 两遍式 — Pass 1 (SIMD 4-wide 全槽 WorldAABB + Containment + FatAABB 写回) + Pass 2 (标量 Cell diff + 请求发射, 仅 ~20% needsUpdate)。

### 多 Archetype 迭代策略

以 Body Chunk 为主轴, 通过 CompanionSlots 读取 ShapeBP/ShapeCold:

```
Query Slot 0: 匹配所有 CompanionSlotCount >= 1 的 Archetype (CircleBody, PolygonBody, ...)
  → 覆盖 100% 的 Body (每个 Body 至少有 1 个 Companion Slot)

Query Slot 1: 匹配所有 CompanionSlotCount >= 2 的 Archetype (Circle2Body, CirclePolyBody, ...)
  → 覆盖 ~20% 的 Body (多 Shape)

Query Slot 2/3: 类似递减
```

每个 Query 独立调度 FatAABBComputeJob, 共享同一 PerCellRequestBuffers。

### 即时 Q16.16 量化 (消除 ShapeTransformSyncSystem)

```csharp
/// <summary>
/// Body PhysTransform (Q31.32 int64) 即时右移 16 位量化为 Q16.16 int32。
/// 消除旧方案的 ShapeTransformSyncSystem (~2μs/帧) 和 ShapeTransformQ16 组件 (16B/entity)。
/// 在 Pass 1 SIMD 路径中, int64→int32 量化在 ARM NEON 上展开为 4 次标量 shift + pack,
/// 但后续全部 int32 运算可 4-wide SIMD 向量化。
/// </summary>
int posX_q16 = (int)(chunk->PhysTransform_PosX[slot] >> 16);
int posY_q16 = (int)(chunk->PhysTransform_PosY[slot] >> 16);
int rotC_q16 = (int)(chunk->PhysTransform_RotC[slot] >> 16);
int rotS_q16 = (int)(chunk->PhysTransform_RotS[slot] >> 16);
```

### Q16.16 安全乘法

```csharp
/// <summary>
/// Q16.16 定点数安全乘法。int32 × int32 直接乘积可能溢出 int32
/// (如 200m 半宽 × cos(1.0) = 13,107,200 × 65,536 = 858G → 溢出),
/// 因此使用 int64 中间结果确保正确性。
/// ARM NEON: Burst 展开为 4 × (smull + shift)。
/// x86 AVX2: 可使用 _mm256_mul_epi32 (32→64 乘法)。
/// </summary>
[MethodImpl(MethodImplOptions.AggressiveInlining)]
static int4 MulQ16(int4 a, int4 b)
{
    return new int4(
        (int)(((long)a.x * b.x) >> 16),
        (int)(((long)a.y * b.y) >> 16),
        (int)(((long)a.z * b.z) >> 16),
        (int)(((long)a.w * b.w) >> 16));
}
```

### Job 结构 — SIMD 两遍式

```csharp
/// <summary>
/// Pre-A: SIMD 两遍式 FatAABB 计算。
///   Pass 1 (SIMD): 对 [0, HWM) 每 4 slot 无分支计算 WorldAABB + Containment,
///     使用 math.select 屏蔽死槽/sleeping, abs-rotation AABB 变换, 全部 int4 运算。
///     写回 ShapeCold.FatAABB (select 保证不变 slot 写回旧值, 无害)。
///     输出 per-4-slot needsUpdate bitmask + 临时 WorldAABB SoA。
///   Pass 2 (标量): 仅遍历 needsUpdate 的 slot (~20%),
///     Cell diff + per-Cell 请求发射 (atomic append)。
///
/// 性能: Pass 1 利用 Burst auto-vectorize (AVX2/NEON 4-wide),
///   相比纯标量 Pre-A 总耗时减少 ~65% (172μs → 60μs @8核 100K shapes)。
/// 临时内存: ~1.4KB/Chunk (stackalloc, L1 内), 包含 WorldAABB SoA + updateMask。
/// </summary>
[BurstCompile]
public struct FatAABBComputeJob : IJobParallelFor
{
    // ---- 输入: 匹配的 Body Chunks ----
    [ReadOnly] [NativeDisableUnsafePtrRestriction] public ArchetypeChunk** Chunks;
    public int SlotIndex;

    // ---- CellTrackerStore (Pass 2 读旧 ProxyKeys + CellCount) ----
    [ReadOnly] [NativeDisableUnsafePtrRestriction] public CellTrackerStore* CellTracker;

    // ---- 输出: per-Cell 请求 buffer (Pass 2 atomic append) ----
    [NativeDisableUnsafePtrRestriction] public PerCellRequestBuffers* RequestBuffers;

    // ---- 输出: per-shape tracker finalize staging (Pass 2 atomic append) ----
    [NativeDisableUnsafePtrRestriction] public ChangedShapeBuffer* ChangedShapes;

    // ---- Grid 参数 ----
    public int GridWidth;
    public int GridHeight;
    public int CellSizeInv_Q16;
    public int FatMargin_Q16;

    const int MAX_CAP = 128;

    public void Execute(int chunkIndex)
    {
        var chunk = Chunks[chunkIndex];
        int hwm = chunk->HighWaterMark;
        int hwm4 = (hwm + 3) & ~3;

        // ---- 临时 SoA (stackalloc, ~1.4KB, L1 内) ----
        int* tempWorldMinX = stackalloc int[MAX_CAP];
        int* tempWorldMinY = stackalloc int[MAX_CAP];
        int* tempWorldMaxX = stackalloc int[MAX_CAP];
        int* tempWorldMaxY = stackalloc int[MAX_CAP];
        byte* updateMask = stackalloc byte[(MAX_CAP + 3) >> 2];

        // ---- Companion SoA 基地址 (per-Chunk 解析一次) ----
        int* bpLocalMinX = chunk->GetShapeBP(SlotIndex).LocalMinXPtr;
        int* bpLocalMinY = chunk->GetShapeBP(SlotIndex).LocalMinYPtr;
        int* bpLocalMaxX = chunk->GetShapeBP(SlotIndex).LocalMaxXPtr;
        int* bpLocalMaxY = chunk->GetShapeBP(SlotIndex).LocalMaxYPtr;
        int* coldFatMinX = chunk->GetShapeCold(SlotIndex).FatMinXPtr;
        int* coldFatMinY = chunk->GetShapeCold(SlotIndex).FatMinYPtr;
        int* coldFatMaxX = chunk->GetShapeCold(SlotIndex).FatMaxXPtr;
        int* coldFatMaxY = chunk->GetShapeCold(SlotIndex).FatMaxYPtr;

        // ===================================================================
        //  Pass 1: SIMD 4-wide 全槽 WorldAABB + Containment + FatAABB 写回
        //  对 [0, HWM) 每 4 slot 无分支, Burst auto-vectorize
        // ===================================================================
        for (int row = 0; row < hwm4; row += 4)
        {
            // ── 1. 加载 active 掩码 (alive & !sleeping), 4-wide ──
            bool4 alive = LoadAliveMask4(chunk->AliveMask, row);
            bool4 sleeping = LoadSleepingFlags4(chunk->Body5_Flags, row, hwm);
            bool4 active = alive & !sleeping;

            // ── 2. 即时 Q16 量化 (int64→int32, 展开为标量 shift + pack) ──
            int4 posX = LoadAndQuantize4(chunk->PhysTransform_PosX, row, hwm);
            int4 posY = LoadAndQuantize4(chunk->PhysTransform_PosY, row, hwm);
            int4 rotC = LoadAndQuantize4(chunk->PhysTransform_RotC, row, hwm);
            int4 rotS = LoadAndQuantize4(chunk->PhysTransform_RotS, row, hwm);

            // ── 3. 加载 Companion ShapeBP.LocalAABB (SoA 连续, 4-wide) ──
            int4 localMinX = *(int4*)(bpLocalMinX + row);
            int4 localMinY = *(int4*)(bpLocalMinY + row);
            int4 localMaxX = *(int4*)(bpLocalMaxX + row);
            int4 localMaxY = *(int4*)(bpLocalMaxY + row);

            // ── 4. abs-rotation AABB 变换 (全 int4 运算) ──
            //  halfExt = (max - min) >> 1
            //  center  = (max + min) >> 1
            //  worldHalf = |rotC|*halfExt_x + |rotS|*halfExt_y  (对 W 和 H 分别)
            //  worldCenter = pos + rot * center
            //  worldAABB = worldCenter ± worldHalf
            int4 halfExtX = (localMaxX - localMinX) >> 1;
            int4 halfExtY = (localMaxY - localMinY) >> 1;
            int4 centerX  = (localMaxX + localMinX) >> 1;
            int4 centerY  = (localMaxY + localMinY) >> 1;

            int4 absRotC = math.abs(rotC);
            int4 absRotS = math.abs(rotS);

            int4 worldHalfW = MulQ16(absRotC, halfExtX) + MulQ16(absRotS, halfExtY);
            int4 worldHalfH = MulQ16(absRotS, halfExtX) + MulQ16(absRotC, halfExtY);

            int4 worldCenterX = posX + MulQ16(rotC, centerX) - MulQ16(rotS, centerY);
            int4 worldCenterY = posY + MulQ16(rotS, centerX) + MulQ16(rotC, centerY);

            int4 wMinX = worldCenterX - worldHalfW;
            int4 wMinY = worldCenterY - worldHalfH;
            int4 wMaxX = worldCenterX + worldHalfW;
            int4 wMaxY = worldCenterY + worldHalfH;

            // ── 5. 加载旧 FatAABB + Containment 检测 (4-wide) ──
            int4 oldFMinX = *(int4*)(coldFatMinX + row);
            int4 oldFMinY = *(int4*)(coldFatMinY + row);
            int4 oldFMaxX = *(int4*)(coldFatMaxX + row);
            int4 oldFMaxY = *(int4*)(coldFatMaxY + row);

            bool4 contained = (wMinX >= oldFMinX) & (wMinY >= oldFMinY)
                            & (wMaxX <= oldFMaxX) & (wMaxY <= oldFMaxY);

            // ── 6. needsUpdate = active & !contained ──
            bool4 needsUpdate = active & !contained;

            // ── 7. 计算 newFatAABB (select: 不更新 slot 保留旧值) ──
            int4 newFMinX = math.select(oldFMinX, wMinX - new int4(FatMargin_Q16), needsUpdate);
            int4 newFMinY = math.select(oldFMinY, wMinY - new int4(FatMargin_Q16), needsUpdate);
            int4 newFMaxX = math.select(oldFMaxX, wMaxX + new int4(FatMargin_Q16), needsUpdate);
            int4 newFMaxY = math.select(oldFMaxY, wMaxY + new int4(FatMargin_Q16), needsUpdate);

            // ── 8. 写回 ShapeCold.FatAABB (全部写, select 无害) ──
            *(int4*)(coldFatMinX + row) = newFMinX;
            *(int4*)(coldFatMinY + row) = newFMinY;
            *(int4*)(coldFatMaxX + row) = newFMaxX;
            *(int4*)(coldFatMaxY + row) = newFMaxY;

            // ── 9. 记录 needsUpdate bitmask + 临时 WorldAABB ──
            updateMask[row >> 2] = (byte)math.bitmask(needsUpdate);
            *(int4*)(tempWorldMinX + row) = wMinX;
            *(int4*)(tempWorldMinY + row) = wMinY;
            *(int4*)(tempWorldMaxX + row) = wMaxX;
            *(int4*)(tempWorldMaxY + row) = wMaxY;
        }

        // ===================================================================
        //  Pass 2: 标量 Cell diff + 请求发射 (仅 needsUpdate, ~20% of slots)
        //  tzcnt 快速跳过全部 contained 的 4-slot 组
        // ===================================================================
        for (int row4 = 0; row4 < hwm4; row4 += 4)
        {
            byte mask = updateMask[row4 >> 2];
            if (mask == 0) continue;

            while (mask != 0)
            {
                int lane = math.tzcnt((uint)mask);
                mask &= (byte)(mask - 1);
                int row = row4 + lane;

                int entityIdx = chunk->EntityIndices[row];
                int packedShapeId = (entityIdx & 0x00FFFFFF) | (SlotIndex << 24);
                int cellTrackerId = chunk->GetShapeCold(SlotIndex).CellTrackerId(row);

                int newFMinX = *(coldFatMinX + row);
                int newFMinY = *(coldFatMinY + row);
                int newFMaxX = *(coldFatMaxX + row);
                int newFMaxY = *(coldFatMaxY + row);

                // 旧 Cell 集合必须从 CellTrackerStore.CellIndices 读取。
                // 不允许从 slot、ShapeCold.FatAABB 或 grid range 反推出旧 cell。
                // Pass 1 可覆盖 ShapeCold.FatAABB, 但不会影响 tracker 中保存的旧 cell → proxy 映射。

                GetCellRange(newFMinX, newFMinY, newFMaxX, newFMaxY,
                             out int newMinCX, out int newMaxCX,
                             out int newMinCY, out int newMaxCY);

                ushort anchorCell = (ushort)(newMinCX + newMinCY * GridWidth);
                byte newTreeType = ResolveTreeType(chunk, row);

                EmitCellRequests(packedShapeId, cellTrackerId, anchorCell,
                                 newFMinX, newFMinY, newFMaxX, newFMaxY,
                                 newMinCX, newMaxCX, newMinCY, newMaxCY,
                                 newTreeType);
            }
        }
    }

    /// <summary>
    /// 对比 oldCells 和 newCells, 生成 per-Cell 请求和 ChangedShapes:
    ///   Cell ∈ (newCells ∩ oldCells) → moveList
    ///   Cell ∈ (newCells − oldCells) → createList
    ///   Cell ∈ (oldCells − newCells) → destroyList
    /// 使用 atomic append 写入 PerCellRequestBuffers, 并追加 ChangedShapeBuffer。
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    void EmitCellRequests(int packedShapeId, int cellTrackerId, ushort anchorCell,
                          int fatMinX, int fatMinY, int fatMaxX, int fatMaxY,
                          int newMinCX, int newMaxCX, int newMinCY, int newMaxCY,
                          byte newTreeType)
    {
        // 读 CellTrackerStore 获取旧 Cell 集合
        int oldCellCount = CellTracker->GetCellCount(cellTrackerId);
        int* oldProxyKeys = CellTracker->GetProxyKeys(cellTrackerId);
        int* oldCellIndices = CellTracker->GetCellIndices(cellTrackerId);
        byte oldTreeType = CellTracker->GetTreeType(cellTrackerId);

        int changedIndex = ChangedShapes->Append(packedShapeId, cellTrackerId, newTreeType);
        ref var changed = ref ChangedShapes->Get(changedIndex);

        // 遍历 new Cell 范围
        int newSlot = 0;
        for (int cy = newMinCY; cy <= newMaxCY; cy++)
        {
            for (int cx = newMinCX; cx <= newMaxCX; cx++)
            {
                int cellIdx = cx + cy * GridWidth;
                int oldSlot = oldTreeType == newTreeType
                    ? FindOldSlot(oldCellIndices, oldCellCount, cellIdx)
                    : -1;

                changed.NewCellIndices[newSlot] = cellIdx;
                changed.SourceOldSlots[newSlot] = (sbyte)oldSlot;

                if (oldSlot >= 0)
                {
                    // Cell 在 old ∩ new → moveList
                    RequestBuffers->AppendMove(cellIdx, packedShapeId, oldProxyKeys[oldSlot],
                                               fatMinX, fatMinY, fatMaxX, fatMaxY,
                                               anchorCell, newTreeType);
                }
                else
                {
                    // Cell 在 new − old → createList
                    RequestBuffers->AppendCreate(cellIdx, packedShapeId,
                                                 fatMinX, fatMinY, fatMaxX, fatMaxY,
                                                 anchorCell, newTreeType, newSlot);
                }
                newSlot++;
            }
        }
        changed.NewCellCount = (byte)newSlot;

        // 遍历 old Cell 中不在 new 范围内的 → destroyList
        for (int i = 0; i < oldCellCount; i++)
        {
            if (oldProxyKeys[i] < 0) continue;
            int oldCellIdx = oldCellIndices[i];
            bool retained = oldTreeType == newTreeType
                && FindNewSlot(changed.NewCellIndices, changed.NewCellCount, oldCellIdx) >= 0;

            if (!retained)
            {
                RequestBuffers->AppendDestroy(oldCellIdx, packedShapeId,
                                              oldProxyKeys[i], oldTreeType);
            }
        }

        for (int slot = changed.NewCellCount; slot < CellTrackerStore.MaxCellSpan; slot++)
        {
            changed.NewCellIndices[slot] = -1;
            changed.SourceOldSlots[slot] = -2;
        }
    }
}
```

### abs-rotation AABB 变换技术说明

```
传统 4-角点旋转:
  corner[0] = rot × (minX, minY)
  corner[1] = rot × (minX, maxY)
  corner[2] = rot × (maxX, minY)
  corner[3] = rot × (maxX, maxY)
  worldMin = min(corner[0..3])
  worldMax = max(corner[0..3])
  → 8 次 Q16 乘法 + 4 次 min + 4 次 max = 16 ops/slot

abs-rotation 技巧 (采用方案):
  halfExt = (max - min) >> 1          // 2 sub + 2 shift
  center  = (max + min) >> 1          // 2 add + 2 shift
  worldHalf.x = |rotC|*halfExt.x + |rotS|*halfExt.y   // 2 MulQ16 + 1 add
  worldHalf.y = |rotS|*halfExt.x + |rotC|*halfExt.y   // 2 MulQ16 + 1 add
  worldCenter = pos + rot * center    // 4 MulQ16 + 2 add + 2 sub
  worldMin = worldCenter - worldHalf  // 2 sub
  worldMax = worldCenter + worldHalf  // 2 add
  → 8 次 MulQ16 + 15 次 add/sub/shift = 23 ops/slot
  但 MulQ16 使用 int64 中间结果, 可能被 Burst 优化为 NEON vqdmulh 或类似指令

数学原理:
  对任意 2D 旋转矩阵 R = [[c, -s], [s, c]], 旋转后 AABB 的半宽高为:
    rotatedHalf.x = |c| * halfExt.x + |s| * halfExt.y
    rotatedHalf.y = |s| * halfExt.x + |c| * halfExt.y
  这是因为 AABB 需要覆盖所有旋转后的角点, 等价于对每个轴取绝对值旋转。
  结果是一个轴对齐的包围盒, 可能比真实旋转 OBB 更大 (保守估计, 无漏报)。
```

### 缓存工作集 (单 Chunk, CircleBody 示例, SIMD 两遍式)

```
Pass 1 访问量 (Cap=82, 全槽):
  Body Chunk: PhysTransform PosX/PosY/RotC/RotS (各 8B × 82): 82 × 32B = 2,624B (读)
  Companion: ShapeBP.LocalAABB (4 × 4B × 82): 1,312B (读)
  Companion: ShapeCold.FatAABB (4 × 4B × 82): 1,312B (读 + 写)
  临时 SoA: WorldAABB (4 × 4B × 82): 1,312B (写)
  临时 SoA: updateMask (21B): 21B (写)

  Pass 1 总工作集: ~6.6 KB → L1D 64KB 内, ~9 个 Chunk 可同时驻留

Pass 2 访问量 (仅 ~16 slots needsUpdate, 20% of 82):
  Companion: ShapeCold.CellTrackerId (4B × 17): 68B (读)
  Companion: ShapeCold.FatAABB (已在 L1 from Pass 1)
  CellTrackerStore: ProxyKeys + CellIndices + CellCount + TreeType (~34B × 17): ~578B (随机读, 可能 L2)
  ChangedShapes: newCellIndices + sourceOldSlots + metadata (~24B × ~17): ~408B (写)
  PerCellRequestBuffers: atomic append (含 treeType/newSlot, ~32B × ~25 请求): ~800B (写)

  Pass 2 总工作集: ~1.3 KB (不含 CellTrackerStore 随机访问)
```

---

## Phase A: CellBVHUpdateJob (per-Cell 并行)

### 职责

消费 Pre-A 生成的 PerCellRequestBuffers, 按请求中的 TreeType 选择 StaticTree 或 DynamicTree, 修改每个 Cell 的 BVH, 生成 per-Cell MovedShapeList, 并仅对 createList 写回 CellTrackerStore.ProxyKeys[newSlot]。

### Job 结构

```csharp
/// <summary>
/// Phase A: per-Cell BVH 修改。IJobParallelFor 范围 [0, DirtyCellCount)。
/// 每个 Cell 独立处理自己的 destroyList / moveList / createList。
/// 不同 Cell 的 BVH 完全独立, 无数据竞争。
/// </summary>
[BurstCompile]
public struct CellBVHUpdateJob : IJobParallelFor
{
    // ---- per-Cell BVH 数组 ----
    [NativeDisableUnsafePtrRestriction] public NativeDynamicTree* StaticTrees;
    [NativeDisableUnsafePtrRestriction] public NativeDynamicTree* DynamicTrees;

    // ---- per-Cell 请求 buffer (Pre-A 输出) ----
    [ReadOnly] [NativeDisableUnsafePtrRestriction] public PerCellRequestBuffers* RequestBuffers;

    // ---- Dirty Cell 索引紧凑数组 ----
    [ReadOnly] [NativeDisableUnsafePtrRestriction] public int* DirtyCellIndices;

    // ---- CellTrackerStore (写回 ProxyKey) ----
    [NativeDisableUnsafePtrRestriction] public CellTrackerStore* CellTracker;

    // ---- 输出: per-Cell MovedShapeList ----
    [NativeDisableUnsafePtrRestriction] public CellMovedList* MovedLists;

    /// <summary>
    /// 处理一个 Cell 的全部 BVH 修改请求。
    /// 顺序: destroyList → moveList → createList (destroy 先执行释放空间)。
    /// moveList 和 createList 中的 Shape 加入 MovedShapeList 供 Phase B 使用。
    /// </summary>
    public void Execute(int dirtyIndex)
    {
        int cellIdx = DirtyCellIndices[dirtyIndex];
        ref var moved = ref MovedLists[cellIdx];
        moved.Count = 0;

        // ---- 1. destroyList: 从 BVH 移除离开此 Cell 的 Shape ----
        ref var destroyList = ref RequestBuffers->DestroyLists[cellIdx];
        for (int i = 0; i < destroyList.Count; i++)
        {
            ref var tree = ref SelectTree(cellIdx, destroyList.TreeTypes[i]);
            tree.DestroyProxy(destroyList.ProxyKeys[i]);
        }

        // ---- 2. moveList: 更新 BVH proxy 的 FatAABB ----
        ref var moveList = ref RequestBuffers->MoveLists[cellIdx];
        for (int i = 0; i < moveList.Count; i++)
        {
            ref var tree = ref SelectTree(cellIdx, moveList.TreeTypes[i]);
            tree.MoveProxy(moveList.ProxyKeys[i],
                           moveList.FatMinX[i], moveList.FatMinY[i],
                           moveList.FatMaxX[i], moveList.FatMaxY[i]);

            // 更新 proxy userData 中的 anchorCell
            long proxyData = (long)(uint)moveList.PackedShapeIds[i]
                           | ((long)moveList.AnchorCells[i] << 32);
            tree.SetProxyData(moveList.ProxyKeys[i], proxyData);

            // 加入 MovedShapeList
            moved.Add(moveList.PackedShapeIds[i]);
        }

        // ---- 3. createList: 在 BVH 中创建新 proxy ----
        ref var createList = ref RequestBuffers->CreateLists[cellIdx];
        for (int i = 0; i < createList.Count; i++)
        {
            ref var tree = ref SelectTree(cellIdx, createList.TreeTypes[i]);
            long proxyData = (long)(uint)createList.PackedShapeIds[i]
                           | ((long)createList.AnchorCells[i] << 32);

            int proxyKey = tree.CreateProxy(
                createList.FatMinX[i], createList.FatMinY[i],
                createList.FatMaxX[i], createList.FatMaxY[i],
                proxyData);

            // 写回 CellTrackerStore (newSlot, 无竞争)
            int cellTrackerId = GetCellTrackerIdFromPackedShapeId(createList.PackedShapeIds[i]);
            int newSlot = createList.CellTrackerSlots[i];
            CellTracker->SetProxyKey(cellTrackerId, newSlot, proxyKey);

            // 加入 MovedShapeList
            moved.Add(createList.PackedShapeIds[i]);
        }
    }

    ref NativeDynamicTree SelectTree(int cellIdx, byte treeType)
    {
        if (treeType == TreeType.Static)
            return ref StaticTrees[cellIdx];

        return ref DynamicTrees[cellIdx];
    }
}
```

### 线程安全

- 每个 Cell 仅修改自己的 `StaticTrees[cellIdx]` 或 `DynamicTrees[cellIdx]`, 不同 Cell 完全独立
- CellTrackerStore.ProxyKey 写入: 仅 createList 写 `ProxyKeys[newSlot]`。Pre-A 保证同一 Shape 的每个 new cell 使用唯一 newSlot, 不同 Cell job 不会写同一 slot
- MovedShapeList: per-Cell 独占, 无竞争

---

## Post-A: CellTrackerFinalizeJob (per-shape)

### 职责

对 Pre-A 记录到 ChangedShapes 的 Shape, 在 Phase A 完成后重建 CellTrackerStore 的 slot 布局: 写入新的 CellIndices/CellCount/TreeType, 将 retained proxy 从 oldSlot remap 到 newSlot, 保留 createList 已写入的新 ProxyKey, 并清理无效 slot。

### Job 结构

```csharp
/// <summary>
/// Post-A: 按 ChangedShapes 重建 CellTrackerStore 的 per-shape slot 布局。
/// 处理对象: Pre-A 中记录的 "tracker 布局可能变化的 Shape" 列表。
/// per-shape 独占: 每 Shape 仅更新自己的 CellTrackerStore entry。
/// </summary>
[BurstCompile]
public struct CellTrackerFinalizeJob : IJobParallelFor
{
    // ---- ChangedShapes (Pre-A 输出) ----
    [ReadOnly] [NativeDisableUnsafePtrRestriction] public ChangedShapeBuffer* ChangedShapes;

    // ---- CellTrackerStore ----
    [NativeDisableUnsafePtrRestriction] public CellTrackerStore* CellTracker;

    /// <summary>
    /// 更新一个 Shape 的 CellTrackerStore entry:
    ///   - CellIndices[newSlot] 写入 new cell
    ///   - retained: ProxyKeys[newSlot] = old ProxyKeys[oldSlot]
    ///   - create: 保留 Phase A 已写入 ProxyKeys[newSlot] 的新 proxy
    ///   - empty: ProxyKeys/CellIndices 清为 -1
    ///   - CellCount/TreeType 写入新值
    /// </summary>
    public void Execute(int index)
    {
        ref readonly var changed = ref ChangedShapes->Get(index);
        int cellTrackerId = changed.CellTrackerId;

        int* proxyKeys = CellTracker->GetProxyKeys(cellTrackerId);
        int oldProxyKeys0 = proxyKeys[0];
        int oldProxyKeys1 = proxyKeys[1];
        int oldProxyKeys2 = proxyKeys[2];
        int oldProxyKeys3 = proxyKeys[3];

        int* oldProxyKeys = stackalloc int[CellTrackerStore.MaxCellSpan]
        {
            oldProxyKeys0, oldProxyKeys1, oldProxyKeys2, oldProxyKeys3
        };

        for (int newSlot = 0; newSlot < CellTrackerStore.MaxCellSpan; newSlot++)
        {
            sbyte sourceOldSlot = changed.SourceOldSlots[newSlot];

            if (newSlot < changed.NewCellCount)
            {
                CellTracker->SetCellIndex(cellTrackerId, newSlot,
                                          changed.NewCellIndices[newSlot]);

                if (sourceOldSlot >= 0)
                {
                    CellTracker->SetProxyKey(cellTrackerId, newSlot,
                                             oldProxyKeys[sourceOldSlot]);
                }
                // sourceOldSlot == -1 表示 create slot:
                // Phase A 已写入 ProxyKeys[newSlot], Post-A 不覆盖。
            }
            else
            {
                CellTracker->ClearSlot(cellTrackerId, newSlot);
            }
        }

        CellTracker->SetCellCount(cellTrackerId, changed.NewCellCount);
        CellTracker->SetTreeType(cellTrackerId, changed.NewTreeType);
    }
}
```

---

## Phase B: PairFindingJob (per-Cell 并行, 双树查询)

### 职责

对每个有 moved shapes 的 Cell, 双树查询 (DynamicTree → DD 对, StaticTree → DS 对), 三重过滤 (AnchorCell 去重 + 自碰撞排除 + Filter), EnsureGathered 双源 Gather, 写入 CellNarrowBuffer。写入过程中若 UniqueCount/DDPairCount/DSPairCount 达到容量上限, 仅标记该 Cell 溢出并加入 OverflowCellIds; 该 Cell 的输出不进入最终 NarrowPhase, 由 BroadPhaseSystem 同帧扩容并只重跑溢出 Cell。

### Job 结构

```csharp
/// <summary>
/// Phase B: per-Cell 双树查询 Pair-Finding。IJobParallelFor 范围 [0, DirtyCellCount)。
/// 对每个 Cell 的 MovedShapeList 中的 Shape, 查询 DynamicTree (DD 对) + StaticTree (DS 对)。
/// pairCallback 三重过滤: AnchorCell 去重 → 自碰撞排除 → Filter。
/// EnsureGathered: PackedShapeId → EntityStore → Body Chunk + Companion, 双源 Gather。
/// 输出: CellNarrowBuffer (DD/DS 分离, L1 驻留)。
/// 溢出: 不在 Job 内扩容, 只记录 OverflowCellIds, 交给 BroadPhaseSystem 同帧 Retry。
/// </summary>
[BurstCompile]
public struct PairFindingJob : IJobParallelFor
{
    // ---- per-Cell BVH (只读) ----
    [ReadOnly] [NativeDisableUnsafePtrRestriction] public NativeDynamicTree* DynamicTrees;
    [ReadOnly] [NativeDisableUnsafePtrRestriction] public NativeDynamicTree* StaticTrees;

    // ---- per-Cell MovedShapeList (Phase A 输出) ----
    [ReadOnly] [NativeDisableUnsafePtrRestriction] public CellMovedList* MovedLists;

    // ---- Dirty Cell 索引 ----
    [ReadOnly] [NativeDisableUnsafePtrRestriction] public int* DirtyCellIndices;

    // ---- EntityStore (EnsureGathered 用) ----
    [ReadOnly] [NativeDisableUnsafePtrRestriction] public EntityStore* EntityStore;
    public int MaxGeoSize;

    // ---- 输出: per-Cell NarrowPhase Buffer ----
    [NativeDisableUnsafePtrRestriction] public CellNarrowBuffer* CellBuffers;

    // ---- 溢出检测输出: BroadPhaseSystem Complete Phase B 后同帧 Resize + Retry ----
    public NativeList<int>.ParallelWriter OverflowCellIds;

    /// <summary>
    /// 处理一个 Cell 的 pair-finding。
    /// 对每个 moved shape: 查询 DynamicTree (DD) + StaticTree (DS)。
    /// </summary>
    public void Execute(int dirtyIndex)
    {
        int cellIdx = DirtyCellIndices[dirtyIndex];
        ref var movedList = ref MovedLists[cellIdx];
        if (movedList.Count == 0) return;

        ref var buf = ref CellBuffers[cellIdx];
        buf.UniqueCount = 0;
        buf.DDPairCount = 0;
        buf.DSPairCount = 0;
        buf.OverflowFlag = false;

        ref var dynTree = ref DynamicTrees[cellIdx];
        ref var statTree = ref StaticTrees[cellIdx];

        for (int i = 0; i < movedList.Count; i++)
        {
            int movedPackedId = movedList.PackedShapeIds[i];
            int movedLocalIdx = EnsureGathered(ref buf, movedPackedId);

            // fatAABB 从 BVH proxy 读取, 或从 buf 中已 gather 的数据获取

            // ─── 查询 1: DynamicTree → DD 对 ───
            dynTree.Query(buf.FatAABB(movedLocalIdx), (int hitProxyKey) =>
            {
                long proxyData = dynTree.GetProxyData(hitProxyKey);
                int hitPackedId = (int)(proxyData & 0xFFFFFFFF);
                ushort hitAnchorCell = (ushort)((proxyData >> 32) & 0xFFFF);

                TryAddPair_DD(ref buf, movedPackedId, hitPackedId,
                              movedLocalIdx, hitAnchorCell, cellIdx);
            });

            // ─── 查询 2: StaticTree → DS 对 ───
            statTree.Query(buf.FatAABB(movedLocalIdx), (int hitProxyKey) =>
            {
                long proxyData = statTree.GetProxyData(hitProxyKey);
                int hitPackedId = (int)(proxyData & 0xFFFFFFFF);
                ushort hitAnchorCell = (ushort)((proxyData >> 32) & 0xFFFF);

                TryAddPair_DS(ref buf, movedPackedId, hitPackedId,
                              movedLocalIdx, hitAnchorCell, cellIdx);
            });
        }

        if (buf.OverflowFlag)
        {
            OverflowCellIds.AddNoResize(cellIdx);
        }
    }

    /// <summary>
    /// DD pair 过滤: AnchorCell 去重 → 同 Body 自碰撞排除 → Filter → Gather → 记录。
    /// AnchorCell 从 BVH proxy proxyData 中读取, 零 EntityStore 查找。
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    void TryAddPair_DD(ref CellNarrowBuffer buf,
                       int movedPackedId, int hitPackedId,
                       int movedLocalIdx, ushort hitAnchorCell, int currentCell)
    {
        // 1. 自身排除
        if (movedPackedId == hitPackedId) return;

        // 2. AnchorCell 所有权去重 (~2 cycle)
        int movedAnchor = buf.AnchorCells[movedLocalIdx];
        int ownerCell = math.min(movedAnchor, hitAnchorCell);
        if (ownerCell != currentCell) return;

        // 3. 同 Body 自碰撞排除 (~2 cycle)
        int entityA = movedPackedId & 0x00FFFFFF;
        int entityB = hitPackedId & 0x00FFFFFF;
        if (entityA == entityB) return;

        // 4. Filter 检查 (~5 cycle)
        int hitLocalIdx = EnsureGathered(ref buf, hitPackedId);
        uint catA = buf.FilterCategory[movedLocalIdx], maskA = buf.FilterMask[movedLocalIdx];
        uint catB = buf.FilterCategory[hitLocalIdx],   maskB = buf.FilterMask[hitLocalIdx];
        if ((catA & maskB) == 0 && (catB & maskA) == 0) return;

        // 5. 记录 DD 对
        buf.DDPairA[buf.DDPairCount] = (ushort)movedLocalIdx;
        buf.DDPairB[buf.DDPairCount] = (ushort)hitLocalIdx;
        buf.DDPairCount++;
    }

    /// <summary>
    /// DS pair 过滤: AnchorCell 去重 → Filter → Gather → 记录。
    /// 无需自碰撞排除 (Dynamic 和 Static 不属于同一 Body)。
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    void TryAddPair_DS(ref CellNarrowBuffer buf,
                       int movedPackedId, int hitPackedId,
                       int movedLocalIdx, ushort hitAnchorCell, int currentCell)
    {
        // 1. AnchorCell 所有权去重
        int movedAnchor = buf.AnchorCells[movedLocalIdx];
        int ownerCell = math.min(movedAnchor, hitAnchorCell);
        if (ownerCell != currentCell) return;

        // 2. Filter 检查
        int hitLocalIdx = EnsureGathered(ref buf, hitPackedId);
        uint catA = buf.FilterCategory[movedLocalIdx], maskA = buf.FilterMask[movedLocalIdx];
        uint catB = buf.FilterCategory[hitLocalIdx],   maskB = buf.FilterMask[hitLocalIdx];
        if ((catA & maskB) == 0 && (catB & maskA) == 0) return;

        // 3. 记录 DS 对
        buf.DSPairA[buf.DSPairCount] = (ushort)movedLocalIdx;
        buf.DSPairB[buf.DSPairCount] = (ushort)hitLocalIdx;
        buf.DSPairCount++;
    }

    /// <summary>
    /// 双源 Gather: PackedShapeId → EntityStore → Body Chunk + Companion Chunk。
    /// Body Chunk 读 *Geo_N (InChunk) + PhysTransform (InChunk)。
    /// Companion Chunk 使用 ECS 式 SoA 访问:
    ///   chunk.GetShapeBP(slotIdx).CategoryBits(row)
    ///   chunk.GetShapeBP(slotIdx).MaskBits(row)
    ///   chunk.GetShapeMat(slotIdx).Friction(row)
    /// 单次 EntityStore lookup, Companion 零额外 EntityStore 查询。
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    int EnsureGathered(ref CellNarrowBuffer buf, int packedShapeId)
    {
        // 去重: 已 gather 过则直接返回
        int existing = buf.FindByPackedId(packedShapeId);
        if (existing >= 0) return existing;

        int bufIdx = buf.UniqueCount++;
        buf.OrigPackedShapeIds[bufIdx] = packedShapeId;

        int entityIdx = packedShapeId & 0x00FFFFFF;
        int slotIdx = (packedShapeId >> 24) & 0xFF;

        // --- 一次 EntityStore lookup 定位 Body Chunk + Row ---
        var info = EntityStore->GetInfo(entityIdx);
        var chunk = EntityStore->Chunks[info.chunkIndex];
        int row = info.row;

        // --- Companion Chunk: ECS 式 SoA 访问 ShapeBP ---
        buf.FilterCategory[bufIdx] = chunk.GetShapeBP(slotIdx).CategoryBits(row);
        buf.FilterMask[bufIdx]     = chunk.GetShapeBP(slotIdx).MaskBits(row);
        buf.FilterGroup[bufIdx]    = chunk.GetShapeBP(slotIdx).GroupIndex(row);
        buf.ShapeFlags[bufIdx]     = chunk.GetShapeBP(slotIdx).Flags(row);
        buf.ShapeTypes[bufIdx]     = chunk.GetShapeBP(slotIdx).ShapeType(row);
        buf.BodyIndices[bufIdx]    = entityIdx;

        // --- Body Chunk: 读 *Geo_N 几何 (InChunk, 按 ShapeType 分发) ---
        byte shapeType = buf.ShapeTypes[bufIdx];
        chunk.CopyGeometryToBuffer(slotIdx, shapeType, row,
                                   buf.GeometryBlobs + bufIdx * MaxGeoSize, MaxGeoSize);

        // --- Companion Chunk: ECS 式 SoA 访问 ShapeMat ---
        buf.MaterialFriction[bufIdx]    = chunk.GetShapeMat(slotIdx).Friction(row);
        buf.MaterialRestitution[bufIdx] = chunk.GetShapeMat(slotIdx).Restitution(row);

        // --- Body Chunk: 读 PhysTransform (InChunk) ---
        buf.TransformPosX[bufIdx] = chunk.PhysTransform_PosX(row);
        buf.TransformPosY[bufIdx] = chunk.PhysTransform_PosY(row);
        buf.TransformRotC[bufIdx] = chunk.PhysTransform_RotC(row);
        buf.TransformRotS[bufIdx] = chunk.PhysTransform_RotS(row);

        // --- AnchorCell (从 ShapeCold 或 BVH proxy 可获取) ---
        buf.AnchorCells[bufIdx] = chunk.GetShapeCold(slotIdx).AnchorCell(row);

        return bufIdx;
    }
}
```

---

## Phase B Overflow Retry (同帧扩容重试)

PairFindingJob 不在 Burst Job 内分配或扩容。上方 `TryAddPair_*` / `EnsureGathered` 代码片段省略了容量检查细节; 实现时所有 `UniqueShapes`、`DDPair`、`DSPair` 写入前都必须先 `TryReserve*`。容量不足时只做三件事: 设置 `buf.OverflowFlag`, 记录该 Cell 的观测需求, 将 `cellIdx` 追加到 `OverflowCellIds`; 当前 Cell 的候选对视为未完成输出。

BroadPhaseSystem 在 Phase B 后执行正确性屏障:

```csharp
phaseBHandle.Complete();

if (OverflowCellIds.Length > 0)
{
    DeduplicateOverflowCells();
    TransientNarrowPhaseBuffers.ResizeForOverflow(observedMaxShapes, observedMaxPairs);
    TransientNarrowPhaseBuffers.ClearOverflowCells(OverflowCellIds);

    JobHandle retryHandle = new PairFindingRetryJob
    {
        OverflowCellIds = OverflowCellIds.AsDeferredJobArray(),
        // 与 PairFindingJob 共享同一 BVH 查询、Filter、EnsureGathered 逻辑
    }.Schedule(OverflowCellIds.Length, batchSize: 1);

    retryHandle.Complete();
}
```

`PairFindingRetryJob` 只遍历溢出 Cell。Retry 后若仍然溢出, 继续按观测需求扩容重试或触发保护性断言; 不允许以截断候选对进入 NarrowPhase。

---

## 无效 Shape 处理策略 (Filter 毒化 — 仅限死槽)

**仅死槽 (AliveMask=0)** 通过 Filter 毒化排除。**Static/Sleeping Body 不得毒化**:

- **死槽 (AliveMask=0)**: Pre-A 中跳过 (alive 检查)。即使残留 BVH proxy, 其 CategoryBits/MaskBits 已被 Filter 毒化为 0, Phase B pairCallback 自然排除
- **Disabled Body**: **BVH proxy 已在 DisableBody 时销毁** (见 BodyShapeRuntimeAPI.md §6.1), Pre-A 中无需特殊处理。Disabled body 在 Chunk 中仍存活 (AliveMask=1), Pre-A SIMD Pass 1 通过 PhysBodyFlags.IsDisabled 检查在 active 掩码中排除: `active = alive & !sleeping & !disabled`。由于 disabled body 数量极少 (<1%), 额外的掩码检查对性能无感知影响
- **Static Body**: **保留真实 Filter**, 正常参与碰撞检测。Static-Dynamic 碰撞是物理核心行为, 毒化 Static 会导致 Dynamic 穿透地面
- **Sleeping Body**: **保留真实 Filter**, 正常参与碰撞检测。Sleeping-Awake 碰撞用于唤醒休眠 Body。Sleeping Shape 保留在 per-Cell BVH 中 (不移除 proxy), 仅不更新 FatAABB
- **Static-Static / Sleeping-Sleeping / Static-Sleeping 对**: 在 **MergeContactsJob** (Contact 管理层) 中过滤, 而非 BroadPhase。此方案虽带来 ~9% 假阳性, 但保证了正确性

> **警告**: 若对 Static/Sleeping Body 进行 Filter 毒化 (CategoryBits=0, MaskBits=0), 将导致:  
> - Dynamic-Static 碰撞丢失 → Body 穿透地面/墙壁  
> - Awake-Sleeping 碰撞丢失 → 无法唤醒休眠 Body

---

## 管线数据流总图

```
Body Chunks (CircleBody, PolygonBody, CapsuleBody, ...)
│  InChunk: PhysTransform + *Geo_N + Body5
│  CompanionSlots[N] → Companion Chunk (ShapeBP + ShapeMat + ShapeCold)
│
│ ═══════════════════════════════════════════════════════════════════
│  Pre-A: FatAABBComputeJob (per-shape 并行, 不修改 BVH)
│ ═══════════════════════════════════════════════════════════════════
│  Body Chunk: 读 PhysTransform → 即时量化 → ComputeWorldAABB_Q16
│  Companion: chunk.GetShapeBP(slot).LocalAABB(row)
│             chunk.GetShapeCold(slot).FatAABB(row)
│  Sleep 筛选 → FatAABB containment → diff oldCellIndices vs newCells
│  → PerCellRequestBuffers (per-Cell moveList/createList/destroyList)
│  → ChangedShapes staging (newCellIndices + SourceOldSlots)
│  → ShapeCold.FatAABB 更新 (per-shape 独占)
│
│ ═══════════════════════════════════════════════════════════════════
│  Phase A: CellBVHUpdateJob (per-Cell 并行)
│ ═══════════════════════════════════════════════════════════════════
│  消费 PerCellRequestBuffers:
│    destroyList → DynamicTree.DestroyProxy
│    moveList    → DynamicTree.MoveProxy + MovedShapeList
│    createList  → DynamicTree.CreateProxy + CellTrackerStore.ProxyKeys[newSlot] + MovedShapeList
│
├→ per-Cell StaticTree[] / DynamicTree[] 按 TreeType 更新完毕 (持久, 跨帧复用)
│  StaticTree 只在静态 shape create/destroy 或 BodyType 切换时变化
│  per-Cell MovedShapeList[] 就绪
│
│ ═══════════════════════════════════════════════════════════════════
│  Post-A: CellTrackerFinalizeJob (per-shape, 轻量)
│ ═══════════════════════════════════════════════════════════════════
│  按 ChangedShapes 写 CellIndices/CellCount/TreeType
│  retained proxy oldSlot → newSlot remap, create proxy 保留, invalid slot 清理
│
│ ═══════════════════════════════════════════════════════════════════
│  Phase B: PairFindingJob (per-Cell 并行, 双树查询, DD/DS 分离写入)
│ ═══════════════════════════════════════════════════════════════════
│  对每个有 moved shapes 的 Cell:
│    对每个 moved shape:
│      ─── DynamicTree.Query → TryAddPair_DD ───
│        AnchorCell 去重 (从 proxy.proxyData) + 自碰撞排除 + Filter + EnsureGathered
│        → buf.DDPairA/DDPairB
│      ─── StaticTree.Query → TryAddPair_DS ───
│        AnchorCell 去重 (从 proxy.proxyData) + Filter + EnsureGathered
│        → buf.DSPairA/DSPairB
│
└→ TransientNarrowPhaseBuffers (per-Cell CellNarrowBuffer, DD/DS 分离, L1 驻留)
   ↓ [Overflow Detect→Resize→Retry] 若 OverflowCellIds 非空: 同帧扩容并仅重跑溢出 Cell
   ↓ [NarrowPhasePerCellJob] 单 Job 分段: DD 循环 → DS 循环 → CellContactOutput
   ↓ [MergeContactsJob] 合并去重 → ContactStore
   注: Static-Static 对 结构性消除 (static 不在 moved 列表中, 双树不产生 SS)
```

---

## 性能分析

| 指标 | 值 |
|------|-----|
| Pre-A 执行模式 | **SIMD 两遍式**: Pass 1 (4-wide 全槽 WorldAABB+Containment) + Pass 2 (标量 Cell diff+请求发射) |
| Pre-A 主轴 | **Body Chunk** 多 Archetype Query, CompanionSlots per-Chunk 解析 |
| Pre-A 数据源 | Body Chunk PhysTransform (即时 Q16) + Companion ShapeBP/ShapeCold, ECS 式 SoA 访问 |
| Pre-A 容量提升 | CircleBody Cap 50→82 (+64%), 每 Chunk 多处理 64% entity |
| Pre-A 消除项 | ShapeTransformSyncSystem (~2μs/帧), ShapeTransformQ16 组件 (16B/entity) |
| Pre-A 临时内存 | ~1.4 KB/Chunk (stackalloc): WorldAABB SoA + updateMask, 完全 L1 |
| Phase A 并行 | per-Cell IJobParallelFor, 不同 Cell 完全独立 |
| Phase B Gather 方式 | ECS 式 SoA: `chunk.GetShapeBP(slotIdx).Field(row)`, EntityStore lookup 一次 |
| Phase B Gather 延迟 | ~82 cycle/shape (EntityStore lookup + Body/Companion 双源读取) |
| Phase B Overflow Retry | 仅溢出 Cell 执行; 正常帧无重跑; 溢出帧增加 #01 内部正确性屏障 + 局部 PairFindingRetryJob |
| 总内存 (10K shapes) | NP Buffers: ~300 KB; PerCellRequestBuffers: ~200 KB |
| NarrowPhase 改善 | **~35%** (L1 vs L2 + 去重) |

### Pre-A SIMD 两遍式 vs 纯标量对比

| 指标 | 纯标量 (旧方案) | SIMD 两遍式 (采用方案) |
|------|---------------|---------------------|
| Pass 1 (WorldAABB+Containment) | 100K × ~20 cycle (含分支) = 2M cycle | 100K / 4-wide × ~12 cycle = 300K cycle |
| Pass 2 (Cell diff+请求发射) | 21K × ~30 cycle = 630K cycle | 21K × ~30 cycle = 630K cycle (不变) |
| 总 cycle | 2.63M | **930K** |
| 8 核理论 (÷8÷2.84GHz) | ~116 μs | **~41 μs (-65%)** |
| 8 核实际 (含不均) | ~170 μs | **~60 μs** |
| 分支 (Pass 1) | 3 级 if-continue (破坏 Burst 向量化) | **零分支** (math.select 全槽无分支) |
| SIMD 利用率 (Pass 1) | 标量, 0% | **100%** (int4 4-wide, Burst auto-vectorize) |
| 临时内存 | 0 | ~1.4 KB/Chunk (stackalloc, L1) |

### 即时量化 vs 预量化对比

| 指标 | 即时量化 (采用) | 预量化 (ShapeTransformQ16) |
|------|---------------|--------------------------|
| 额外组件 | 无 | +16B/entity |
| 额外系统 | 无 | ShapeTransformSyncSystem (~2μs) |
| Pre-A 读 Transform | int64 → int32 (Pass 1 展开为标量 shift) | int32 直读 (可 4-wide load) |
| Pre-A 读带宽 | 32B/entity (int64 Transform) | 16B/entity (int32 TransformQ16) |
| SIMD 路径 | 量化后 int32, 后续全 4-wide | int32, 全程可 4-wide |
| 净收益 | **省 16B/entity + 2μs/帧** | 省 ~16B 读带宽 + 消除量化 shift |

建议实现时先用即时量化 + SIMD 两遍式; 若 profiling 显示量化 shift 成为瓶颈再切换到预量化。

---

## 附录: 历史参考 — 旧 Phase 0-3 Pipeline

> **以下内容已废弃, 仅作为历史参考保留。** 旧 4-Phase Pipeline (CountCompute → PrefixSum → Scatter → N² SIMD OverlapTest) 已完全由 Pre-A + Phase A + Post-A + Phase B 替代。TransientAABBBuffer 仅保留用于调试可视化和初始全量建树。

### 旧 4-Phase Pipeline 概览

```
Phase 0+1: CountComputeJob (IJobParallelFor, 并行遍历 Archetype Chunks)
    Per-Slot Query: 对每个 Slot N, 匹配所有有 Companion Slot N 的 Archetype
    以 Body Chunk 为主轴:
        per-Chunk: 从 ChunkHeader.CompanionSlots[slotN] 获取 Companion 指针 (一次)
        线性遍历 [0, HWM) 所有 slot (含死槽, Filter 毒化, 无分支):
            Body Chunk: 读 PhysTransform (Q31.32 int64) → 即时量化 (int)(val >> 16)
            Companion: 读 ShapeBP → Filter + LocalAABB (同 Row 线性)
            计算世界空间 AABB (int32 LocalAABB × int32 量化 Transform, NEON int32x4)
            多重插入: 计算 AABB 覆盖的 Cell 范围, 向每个 Cell 发射一条记录
            记录 EntityIndex + SlotIndex (打包为 int32)

Phase 2: PrefixSumJob (IJob, 单线程)
    对桶计数数组做前缀和

Phase 3: ScatterJob (IJobParallelFor, 并行)
    按桶号重新散射 AABB 数据到排序后位置

Phase 4: OverlapTestWithGatherJob (IJobParallelFor, 并行按桶) — 已被 per-Cell BVH 替代
    对每个桶内的 AABB 对做重叠测试
    AnchorCell 所有权去重
    双源 Gather: Body Chunk (*Geo_N + PhysTransform) + Companion (ShapeBP + ShapeMat)
    EntityStore lookup 定位 Body Chunk+Row, CompanionSlots[slotN] 获取 Companion
    输出: 每 Cell 的 CellNarrowBuffer 填充完毕
```

### 旧 CountComputeJob 代码

```csharp
/// <summary>
/// [已废弃] Phase 0+1: 以 Body Chunk 为主轴, 从 Companion Chunk 读 ShapeBP, 处理指定 Slot N。
/// 即时量化 PhysTransform (Q31.32) → Q16.16 int32, 消除 ShapeTransformSyncSystem。
/// </summary>
[BurstCompile]
public struct CountComputeJob : IJobParallelFor
{
    [ReadOnly] [NativeDisableUnsafePtrRestriction] public ArchetypeChunk** Chunks;
    public int ChunkCapacity;
    public int SlotIndex;

    [ReadOnly] [NativeDisableUnsafePtrRestriction] public ComponentOffset* TransformOffsets;
    [NativeDisableUnsafePtrRestriction] public int* CellCounts;
    [NativeDisableUnsafePtrRestriction] public ChunkTempBuffer* ChunkTemps;

    public int GridWidth;
    public int GridHeight;
    public int CellSizeInv_Q16;

    public void Execute(int chunkIndex)
    {
        var chunk = Chunks[chunkIndex];
        int hwm = chunk->HighWaterMark;
        var tOff = TransformOffsets[chunkIndex];

        byte* companion = (byte*)chunk->Header.CompanionSlots[SlotIndex];
        int cap = chunk->Header.Capacity;

        ShapeBP* bpArr = (ShapeBP*)companion;

        ref var temp = ref ChunkTemps[chunkIndex];
        temp.Count = 0;

        for (int slot = 0; slot < hwm; slot++)
        {
            bool alive = (chunk->AliveMask[slot >> 6] & (1UL << (slot & 63))) != 0;

            int entityIdx = chunk->EntityIndices[slot];
            int packedShapeId = (entityIdx & 0x00FFFFFF) | (SlotIndex << 24);

            long* posXPtr = (long*)((byte*)chunk + tOff.PosXOffset);
            long* posYPtr = (long*)((byte*)chunk + tOff.PosYOffset);
            long* rotCPtr = (long*)((byte*)chunk + tOff.RotCOffset);
            long* rotSPtr = (long*)((byte*)chunk + tOff.RotSOffset);

            int posX_q16 = (int)(posXPtr[slot] >> 16);
            int posY_q16 = (int)(posYPtr[slot] >> 16);
            int rotC_q16 = (int)(rotCPtr[slot] >> 16);
            int rotS_q16 = (int)(rotSPtr[slot] >> 16);

            uint filterCat  = bpArr[slot].CategoryBits;
            uint filterMask = bpArr[slot].MaskBits;
            int localMinX   = bpArr[slot].LocalMinX;
            int localMinY   = bpArr[slot].LocalMinY;
            int localMaxX   = bpArr[slot].LocalMaxX;
            int localMaxY   = bpArr[slot].LocalMaxY;

            filterCat  = math.select(0u, filterCat, alive);
            filterMask = math.select(0u, filterMask, alive);

            int worldMinX, worldMinY, worldMaxX, worldMaxY;
            ComputeWorldAABB_Q16(
                localMinX, localMinY, localMaxX, localMaxY,
                posX_q16, posY_q16, rotC_q16, rotS_q16,
                out worldMinX, out worldMinY, out worldMaxX, out worldMaxY);

            int cellMinX = math.clamp((worldMinX * CellSizeInv_Q16) >> 16, 0, GridWidth - 1);
            int cellMaxX = math.clamp((worldMaxX * CellSizeInv_Q16) >> 16, 0, GridWidth - 1);
            int cellMinY = math.clamp((worldMinY * CellSizeInv_Q16) >> 16, 0, GridHeight - 1);
            int cellMaxY = math.clamp((worldMaxY * CellSizeInv_Q16) >> 16, 0, GridHeight - 1);

            int anchorCell = cellMinX + cellMinY * GridWidth;

            for (int cy = cellMinY; cy <= cellMaxY; cy++)
            {
                for (int cx = cellMinX; cx <= cellMaxX; cx++)
                {
                    int cellIdx = cx + cy * GridWidth;
                    Interlocked.Increment(ref CellCounts[cellIdx]);
                    temp.WriteSlot(temp.Count++, worldMinX, worldMinY, worldMaxX, worldMaxY,
                                   filterCat, filterMask, packedShapeId, cellIdx, anchorCell);
                }
            }
        }
    }
}
```

### 旧 OverlapTestWithGatherJob 代码 (Phase 4 N² SIMD)

```csharp
/// <summary>
/// [已废弃] Phase 4: N² AABB 重叠检测 + NarrowPhase 数据去重收集。
/// 已被 PerCellBVH Phase B (PairFindingJob) 替代。
/// TryAddPair 中的过滤逻辑 (AnchorCell/自碰撞/Filter) 沿用到新 pairCallback。
/// </summary>
[BurstCompile]
public struct OverlapTestWithGatherJob : IJobParallelFor
{
    [ReadOnly] [NativeDisableUnsafePtrRestriction] public int* MinX, MinY, MaxX, MaxY;
    [ReadOnly] [NativeDisableUnsafePtrRestriction] public int* PackedShapeIds;
    [ReadOnly] [NativeDisableUnsafePtrRestriction] public uint* CategoryBits, MaskBits;
    [ReadOnly] [NativeDisableUnsafePtrRestriction] public int* AnchorCells, CellOffsets;

    [ReadOnly] [NativeDisableUnsafePtrRestriction] public EntityStore* EntityStore;
    public int MaxGeoSize;

    [NativeDisableUnsafePtrRestriction] public CellNarrowBuffer* CellBuffers;

    public void Execute(int cellIndex)
    {
        int start = CellOffsets[cellIndex];
        int end = CellOffsets[cellIndex + 1];
        int count = end - start;
        if (count < 2) return;

        ref var buf = ref CellBuffers[cellIndex];
        buf.UniqueCount = 0;
        buf.PairCount = 0;

        int* localMap = stackalloc int[count];
        for (int k = 0; k < count; k++) localMap[k] = -1;

        for (int i = start; i < end - 1; i++)
        {
            int4 iMinX = new int4(MinX[i]);
            int4 iMinY = new int4(MinY[i]);
            int4 iMaxX = new int4(MaxX[i]);
            int4 iMaxY = new int4(MaxY[i]);

            int j = i + 1;
            int jEnd4 = start + ((end - j) & ~3) + j;

            for (; j < jEnd4; j += 4)
            {
                int4 jMinX = *(int4*)(MinX + j);
                int4 jMinY = *(int4*)(MinY + j);
                int4 jMaxX = *(int4*)(MaxX + j);
                int4 jMaxY = *(int4*)(MaxY + j);

                bool4 overlap = !((iMinX > jMaxX) | (jMinX > iMaxX) |
                                  (iMinY > jMaxY) | (jMinY > iMaxY));

                if (overlap.x) TryAddPair(ref buf, localMap, start, i, j, cellIndex);
                if (overlap.y) TryAddPair(ref buf, localMap, start, i, j + 1, cellIndex);
                if (overlap.z) TryAddPair(ref buf, localMap, start, i, j + 2, cellIndex);
                if (overlap.w) TryAddPair(ref buf, localMap, start, i, j + 3, cellIndex);
            }

            for (; j < end; j++)
            {
                bool noOvlp = MinX[i] > MaxX[j] || MinX[j] > MaxX[i]
                            || MinY[i] > MaxY[j] || MinY[j] > MaxY[i];
                if (!noOvlp)
                    TryAddPair(ref buf, localMap, start, i, j, cellIndex);
            }
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    void TryAddPair(ref CellNarrowBuffer buf, int* localMap, int cellStart,
                    int i, int j, int currentCellIndex)
    {
        int ownerCell = math.min(AnchorCells[i], AnchorCells[j]);
        if (ownerCell != currentCellIndex) return;

        int entityI = PackedShapeIds[i] & 0x00FFFFFF;
        int entityJ = PackedShapeIds[j] & 0x00FFFFFF;
        if (entityI == entityJ) return;

        uint catI = CategoryBits[i], maskI = MaskBits[i];
        uint catJ = CategoryBits[j], maskJ = MaskBits[j];
        if ((catI & maskJ) == 0 && (catJ & maskI) == 0) return;

        int localI = EnsureGathered_Legacy(ref buf, i - cellStart, localMap, PackedShapeIds[i]);
        int localJ = EnsureGathered_Legacy(ref buf, j - cellStart, localMap, PackedShapeIds[j]);

        buf.PairA[buf.PairCount] = (ushort)localI;
        buf.PairB[buf.PairCount] = (ushort)localJ;
        buf.PairCount++;
    }

    /// <summary>
    /// [已废弃] 旧 EnsureGathered: 使用原始指针 + 偏移量访问 Companion Chunk。
    /// 新方案 (PairFindingJob.EnsureGathered) 使用 ECS 式 SoA 访问:
    ///   chunk.GetShapeBP(slotIdx).CategoryBits(row)
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    int EnsureGathered_Legacy(ref CellNarrowBuffer buf, int localSlot, int* localMap,
                       int packedShapeId)
    {
        if (localMap[localSlot] >= 0) return localMap[localSlot];

        int bufIdx = buf.UniqueCount++;
        localMap[localSlot] = bufIdx;

        int entityIdx = packedShapeId & 0x00FFFFFF;
        int slotIdx = (packedShapeId >> 24) & 0xFF;

        var info = EntityStore->GetInfo(entityIdx);
        var chunk = EntityStore->Chunks[info.chunkIndex];
        int row = info.row;

        // 旧方案: 原始指针 + 偏移量访问 Companion
        byte* companion = chunk.GetCompanionSlot(slotIdx);
        int cap = chunk.Capacity;
        ShapeBP* bpArr = (ShapeBP*)companion;
        buf.FilterCategory[bufIdx] = bpArr[row].CategoryBits;
        buf.FilterMask[bufIdx]     = bpArr[row].MaskBits;
        buf.FilterGroup[bufIdx]    = bpArr[row].GroupIndex;
        buf.ShapeFlags[bufIdx]     = bpArr[row].Flags;
        buf.ShapeTypes[bufIdx]     = bpArr[row].ShapeType;
        buf.BodyIndices[bufIdx]    = entityIdx;
        buf.OrigPackedShapeIds[bufIdx] = packedShapeId;

        byte shapeType = buf.ShapeTypes[bufIdx];
        chunk.CopyGeometryToBuffer(slotIdx, shapeType, row,
                                   buf.GeometryBlobs + bufIdx * MaxGeoSize, MaxGeoSize);

        ShapeMat* matArr = (ShapeMat*)(companion + cap * 32);
        buf.MaterialFriction[bufIdx]    = matArr[row].Friction;
        buf.MaterialRestitution[bufIdx] = matArr[row].Restitution;

        buf.TransformPosX[bufIdx] = chunk.PhysTransform_PosX(row);
        buf.TransformPosY[bufIdx] = chunk.PhysTransform_PosY(row);
        buf.TransformRotC[bufIdx] = chunk.PhysTransform_RotC(row);
        buf.TransformRotS[bufIdx] = chunk.PhysTransform_RotS(row);

        return bufIdx;
    }
}
```

### 旧 TransientAABBBuffer 结构

> 仅保留用于调试可视化和初始全量建树。详见 [TransientAABBBuffer.md](../Infrastructure/TransientAABBBuffer.md)。

```csharp
/// <summary>
/// [调试/辅助用途] 帧瞬态 AABB 缓冲区。SoA 布局。
/// 不再用于核心 pair-finding 路径。
/// </summary>
public unsafe struct TransientAABBBuffer : IDisposable
{
    public int* MinX;
    public int* MinY;
    public int* MaxX;
    public int* MaxY;
    public int* PackedShapeIds;
    public uint* CategoryBits;
    public uint* MaskBits;
    public int* AnchorCells;
    public int* CellCounts;
    public int* CellOffsets;
    public int TotalSlots;
    public int CellCount;
}
```
