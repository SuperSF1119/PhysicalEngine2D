# BVHRefitSystem (管线 Step #11: Post-Solver BVH 刷新)

> 所属模块: [M02 PolygonCollision](../Module_02_PolygonCollision.md)  
> 目标文件: `Systems/BVHRefitSystem.cs`  
> 关联: [PerCellBVH](PerCellBVH.md) (per-Cell 双树 BVH), [BroadPhaseJobs](BroadPhaseJobs.md) (Pre-A FatAABB 计算), [CellTrackerStore](../Infrastructure/CellTrackerStore.md) (proxy 跟踪), [GatherScatterJobs](../M03/GatherScatterJobs.md) (Scatter 输出), [CCDPipeline](../M07/CCDPipeline.md) (CCD 调整)  
> 特性: `[BurstCompile]`, SIMD 4-wide 全槽扫描, per-Cell 并行 MoveProxy

---

## 1. 职责

**Post-Solver BVH Proxy 膨胀刷新 (Enlarge)**。

在 Solver 完成位置积分 (#09 FinalizePositions) 和 CCD 回退 (#10 CCDSystem) 之后, Body 的 PhysTransform 已更新到新位置, 但 per-Cell BVH 中的 proxy FatAABB 仍反映 #01 Pre-A 时的值。若 Body 的新 WorldAABB 超出旧 FatAABB 边界, 需要:

1. **膨胀 FatAABB** — 使 proxy 重新覆盖新 WorldAABB
2. **MoveProxy** — 更新 per-Cell BVH 中的叶节点 AABB
3. **写回 ShapeCold.FatAABB** — 保持 Companion 数据一致性

**不做**:
- Cell 迁移 (solver 位移通常远小于 CellSize, 极罕见跨 Cell; 若发生则推迟到下帧 #01 Pre-A 处理)
- 完整 Cell diff (Pre-A 的 Pass 2 逻辑)
- StaticTree 更新 (Static Body 不参与 Solver)

---

## 2. 设计动机

### 2.1 为什么需要 BVHRefit

| 场景 | 无 BVHRefit 的后果 |
|------|-------------------|
| **~~SensorSystem (原#12, 已消除)~~** | ~~使用过时 BVH 做 overlap 查询, 可能漏检新位置处的 sensor 重叠~~ — Sensor overlap 已融入 #02 NarrowPhase, 无独立步骤 |
| **WorldQuery (帧间用户 API)** | Step() 返回后用户调用 RayCast/OverlapAABB, FatAABB 未覆盖新位置 → 漏报 |
| **下帧 Pre-A (#01)** | 更多 Shape 超出 FatAABB → Pre-A 的 needsUpdate 比例从 ~20% 上升到 ~60-80%, 影响 Pre-A 性能 |

### 2.2 为什么不复用 Pre-A

| 对比项 | Pre-A (Step #01) | BVHRefit (Step #11) |
|--------|-----------------|---------------------|
| 触发条件 | 所有 awake + moved shapes | 仅 solver-active 中超出 FatAABB 的 shapes (~5-15%) |
| Cell diff + 请求发射 | 完整 Cell diff (create/move/destroy) + ChangedShapes staging | **仅 MoveProxy** (无 Cell 迁移) |
| MovedShapeList 生成 | 是 (供 Phase B) | 否 (无 pair-finding) |
| CellTrackerStore 写入 | Phase A: create ProxyKey; Post-A: CellIndices/CellCount/TreeType + retained remap | 不写 (仅 MoveProxy 无 ProxyKey/CellIndex 变化) |
| 复杂度 | ~60μs @8核 100K | **~8-15μs @8核 100K** (轻量 ~5× faster) |

BVHRefit 是 Pre-A 的 **极度精简子集**: 只做 FatAABB 包含检测 + 条件膨胀 + BVH MoveProxy, 不触碰 Cell 管理层。

### 2.3 CellTrackerStore 读取约束

BVHRefit 不执行 Cell diff, 因此它只能读取当前 tracker 中已经由 BroadPhase Post-A 确认过的 slot 布局:

```csharp
byte cellCount = CellTracker->GetCellCount(cellTrackerId);
int* proxyKeys = CellTracker->GetProxyKeys(cellTrackerId);
int* cellIndices = CellTracker->GetCellIndices(cellTrackerId);

for (int slot = 0; slot < cellCount; slot++)
{
    int cellIdx = cellIndices[slot];
    int proxyKey = proxyKeys[slot];
    // append enlarge request to cellIdx, later MoveProxy(proxyKey)
}
```

`FindProxyKeyForCell(cellTrackerId, cellIdx)` 若保留为 helper, 其内部也必须线性扫描 `CellIndices[slot] == cellIdx`。不得从 slot、FatAABB 或 grid range 反推出 cell。

---

## 3. 算法设计: Scatter 驱动 + 三阶段管线

### 3.1 核心优化: 利用 Scatter/CCD 的中间输出

FinalizePositionsSystem (#09) 和 CCDSystem (#10) 已持有可复用的紧凑中间结构:

| 中间结构 | 来源 | 数据 | 数量 |
|---------|------|------|------|
| `BodyStateSoA.DeltaPositionX/Y` | #09 Scatter (读后不清除) | solver 位移 | ~70K |
| `BodySimSoA.SimToEntity` | #04 Gather 生成 | solver-active body entity 紧凑数组 | ~70K |
| `BulletBodyIndices` | #10 CCDJob | CCD 调整过的 body | ~5-20 |

**关键洞察**: Scatter 已将 DeltaPosition 加载到寄存器中, 额外计算 `displacementSq` 并设置 per-Chunk dirty 标记 **几乎零开销** (~5 cycle/body, ALU 空闲填充)。BVHRefit 利用此标记跳过 60-80% 的静默 Chunk, 同时保持 SIMD 线性扫描的 L1 优势。

### 3.2 方案对比与选择

| 方案 | 总 cycle (100K) | 访问模式 | 推荐 |
|------|----------------|---------|------|
| A: 独立 SIMD 全扫描 | ~756K | 线性 L1 | V1 基准 |
| B: per-entity 标记 + 随机访问 | ~910K | 随机 L2 | 不推荐 (更慢) |
| C: 嵌入 Scatter | ~600K | 混合 | 增加 Scatter 复杂度 |
| **D: Scatter per-Chunk 标记 + 过滤 SIMD (采用)** | **~550K** | **线性 L1 (跳过静默)** | **采用** |

方案 B 的随机 Companion 访问 (~40 cycle/body) 比 SIMD 线性 (~3 cycle/slot) 慢 13×, 即使过滤 90% 的 body 也无收益。方案 D 保持线性扫描的 L1 优势, 仅跳过整个 Chunk 粒度。

### 3.3 三阶段管线

```
#09 FinalizePositionsSystem (已有, 新增 per-Chunk dirty 标记):

  ┌──────────────────────────────────────────────────────────────────────┐
  │  ScatterFinalizeJob 中新增 (几乎零额外开销):                          │
  │                                                                      │
  │  对每个 simIndex:                                                    │
  │    ① 标准 Scatter 逻辑 (delta → Transform 写回)                      │
  │    ② DeltaPositionX/Y 已在寄存器中 → 计算:                           │
  │       displacementSq = deltaX * deltaX + deltaY * deltaY            │
  │    ③ 若 displacementSq > halfMarginSq:                              │
  │       chunkIndex = EntityLocations[entityIndex].chunkIndex           │
  │       Interlocked.Or(ref ChunkRefitDirtyFlags[chunkIndex], 1)       │
  │                                                                      │
  │  开销: ~5 cycle/body (DeltaPos 已在寄存器, ALU 空闲填充)              │
  │  输出: ChunkRefitDirtyFlags[ChunkCount] (per-Chunk 位标记)           │
  └──────────────────────────────────────────────────────────────────────┘

#10 CCDSystem (已有, 新增 per-Chunk dirty 标记):

  ┌──────────────────────────────────────────────────────────────────────┐
  │  CCDJob 中新增:                                                      │
  │                                                                      │
  │  对每个 CCD-adjusted body:                                           │
  │    chunkIndex = EntityLocations[entityIndex].chunkIndex               │
  │    Interlocked.Or(ref ChunkRefitDirtyFlags[chunkIndex], 1)           │
  │                                                                      │
  │  开销: negligible (5-20 bodies)                                      │
  └──────────────────────────────────────────────────────────────────────┘

#11 BVHRefitSystem:

  ┌──────────────────────────────────────────────────────────────────────┐
  │  Phase R1: EnlargeCheckJob (SIMD 4-wide, 仅扫描 dirty Chunks)        │
  │                                                                      │
  │  以 dirty Body Chunk 为主轴, per-Chunk IJobParallelFor:               │
  │  首先检查 ChunkRefitDirtyFlags[chunkIndex]:                          │
  │    若 == 0 → 跳过整个 Chunk (预期跳过 60-80%)                        │
  │  对 dirty Chunk 的 [0, HWM) 每 4 slot 无分支:                        │
  │    ① 加载 active 掩码 (alive & !sleeping)                            │
  │    ② 读 Body Chunk PhysTransform → 即时 Q16 量化                     │
  │    ③ 读 Companion ShapeBP.LocalAABB → abs-rotation AABB 变换         │
  │    ④ 读 Companion ShapeCold.FatAABB → Containment 检测               │
  │    ⑤ needsEnlarge = active & !contained                             │
  │    ⑥ 对 needsEnlarge slot: 计算 newFatAABB, 写回 ShapeCold.FatAABB   │
  │    ⑦ 记录 (packedShapeId, newFatAABB) → EnlargeRequestBuffer        │
  │                                                                      │
  │  输出: EnlargeRequestBuffer (compacted list of shapes needing MoveProxy) │
  │  预期: 仅扫描 20-40% 的 Chunk, 其中 ~25% slot 需要膨胀              │
  └──────────────────────────────────────────────────────────────────────┘

  ┌──────────────────────────────────────────────────────────────────────┐
  │  Phase R2: BVHEnlargeJob (per-Cell 并行, IJobParallelFor)            │
  │                                                                      │
  │  对每个有 enlarge 请求的 Cell:                                        │
  │    对每个 enlarge 请求:                                               │
  │      CellTrackerStore.ProxyKeys/CellIndices → (cellIdx, proxyKey)    │
  │      DynamicTree.MoveProxy(proxyKey, newFatAABB)                     │
  │      (不修改 CellTrackerStore: ProxyKey/CellIndex/CellCount 不变)     │
  │                                                                      │
  │  输出: per-Cell DynamicTree 叶节点 AABB 已膨胀, 内部节点自动 refit    │
  │  线程安全: per-Cell 并行, 每 Cell 只修改自己的 BVH, 完全独立          │
  └──────────────────────────────────────────────────────────────────────┘
```

---

## 4. 数据结构

### 4.1 ChunkRefitDirtyFlags (Scatter/CCD 输出, 帧瞬态)

```csharp
/// <summary>
/// per-Chunk 位移标记数组。Scatter (#09) 和 CCDJob (#10) 写入, BVHRefit (#11) 读取。
/// 帧开始时 memset 0。Scatter 中若 |deltaPos|² > halfMarginSq 则 atomic OR 置 1。
/// CCDJob 对 CCD-adjusted body 的 Chunk 置 1。
/// BVHRefit Phase R1 中 flag==0 的 Chunk 整体跳过, 不执行 SIMD 扫描。
/// </summary>
public int* ChunkRefitDirtyFlags;  // [MaxChunkCount], 帧间复用

/// <summary>
/// 阈值: (FatMargin / 2)² (Q31.32 FP 平方)。
/// 若 Solver 位移 > FatMargin/2, body 有较大概率超出 FatAABB。
/// 保守阈值确保零漏报: 即使 body 位于 FatAABB 边缘,
/// halfMargin 仍提供足够安全裕量触发检查。
/// </summary>
public long HalfMarginSq;  // PhysicsSettings 初始化时计算
```

**Scatter 集成代码** (嵌入 ScatterFinalizeJob.Execute):

```csharp
// 在标准 Scatter 逻辑之后, DeltaPositionX/Y 已在寄存器中:
long dx = DeltaPositionX[simIndex];
long dy = DeltaPositionY[simIndex];

// Q31.32 平方用 128-bit 中间值避免溢出 (Burst 生成 smull+shift)
long dxSq = FP.MulRaw(dx, dx);  // (dx * dx) >> 32
long dySq = FP.MulRaw(dy, dy);
long displacementSq = dxSq + dySq;

if (displacementSq > HalfMarginSq)
{
    int chunkIdx = EntityLocations[entityIndex].ChunkIndex;
    Interlocked.Or(ref ChunkRefitDirtyFlags[chunkIdx], 1);
}
```

**开销**: ~5 cycle/body (2 次 MulRaw + 1 次 add + 1 次 compare + 条件 atomic OR)。DeltaPosition 已在 L0 寄存器中, 纯 ALU 计算, 不增加任何内存访问。70K solver-active bodies × 5 cycle = 350K cycle ≈ **15μs**, 但由于 Scatter 本身的 memory-bound 特征, ALU 指令填充流水线空泡, 实际增量 < 5μs。

### 4.2 EnlargeRequestBuffer (帧瞬态)

```csharp
/// <summary>
/// BVHRefit 阶段的膨胀请求缓冲区。Phase R1 写入, Phase R2 消费。
/// 帧间复用 (Reset 不 Free), 与 PhysicsWorld 其他 TransientBuffer 生命周期一致。
/// 设计为 per-Cell 分桶, Phase R2 可 per-Cell 并行消费。
/// </summary>
public unsafe struct EnlargeRequestBuffer : IDisposable
{
    /// <summary>
    /// per-Cell 请求列表 [CellCount]。每条请求: PackedShapeId(4B) + FatAABB(16B) = 20B。
    /// Phase R1 通过 atomic append 写入, Phase R2 线性消费。
    /// </summary>
    public CellEnlargeList* CellLists;

    /// <summary>Grid Cell 总数</summary>
    public int CellCount;

    /// <summary>
    /// 帧开始时 Reset 所有 CellList.Count = 0, 不释放内存。
    /// </summary>
    public void Reset();

    /// <summary>释放所有内存。</summary>
    public void Dispose();
}

/// <summary>
/// 单个 Cell 的膨胀请求列表 (append-only, atomic Count)。
/// SoA 布局: 4 个 int 数组 (FatAABB) + 1 个 int 数组 (PackedShapeId)。
/// </summary>
public unsafe struct CellEnlargeList
{
    /// <summary>需要 MoveProxy 的 Shape 标识</summary>
    public int* PackedShapeIds;

    /// <summary>新 FatAABB 四边界 (Q16.16 int32)</summary>
    public int* FatMinX;
    public int* FatMinY;
    public int* FatMaxX;
    public int* FatMaxY;

    /// <summary>当前请求数 (Phase R1 atomic 写, Phase R2 读)</summary>
    public int Count;

    /// <summary>预分配容量</summary>
    public int Capacity;
}
```

### 4.2 容量估算

```
100K shapes, ~70K solver-active, ~10% enlarge rate:
  EnlargeRequestBuffer: ~7,000 请求 × 20B = 140 KB
  分布到 ~2,500 active cells: 平均 ~2.8 请求/cell

per-Cell CellEnlargeList 初始容量:
  initialCap = max(8, totalShapes / CellCount / 2)
  100K / 2500 / 2 = 20 per-cell
  总预分配: 2,500 × 20 × 20B = 1.0 MB (帧间复用, 一次性分配)
```

---

## 5. Job 设计

### 5.1 Phase R1: EnlargeCheckJob (SIMD 4-wide 全槽扫描)

```csharp
/// <summary>
/// Phase R1: Post-Solver FatAABB 包含检测。
/// 以 Body Chunk 为主轴, IJobParallelFor (per-Chunk × per-Slot)。
/// SIMD 4-wide 全槽扫描: 对 [0, HWM) 每 4 slot 无分支计算 WorldAABB,
/// 检测 FatAABB 是否仍包含 WorldAABB。超出的 slot 计算 newFatAABB,
/// 写回 ShapeCold.FatAABB 并追加到 per-Cell EnlargeRequestBuffer。
///
/// 复用 Pre-A 的 abs-rotation AABB 变换和即时 Q16 量化逻辑。
/// 相比 Pre-A 差异: 无 Cell diff, 无 moveLists/createLists/destroyLists,
///   仅产出 (PackedShapeId, newFatAABB) → EnlargeRequestBuffer。
///
/// 性能:
///   Pass 1 (SIMD): 与 Pre-A 相同 ~300K cycle (100K shapes / 4-wide × 12 cycle)
///   Pass 2 (标量): 仅 ~5-15% needsEnlarge (vs Pre-A ~20% needsUpdate)
///   无 Cell diff 逻辑, Pass 2 每 slot ~12 cycle (vs Pre-A ~30 cycle)
///   总: ~400K cycle, @8核 ~18μs (vs Pre-A ~930K → ~41μs)
/// </summary>
[BurstCompile]
public struct EnlargeCheckJob : IJobParallelFor
{
    // ---- 输入: 匹配的 Body Chunks ----
    [ReadOnly] [NativeDisableUnsafePtrRestriction] public ArchetypeChunk** Chunks;
    public int SlotIndex;

    // ---- ChunkRefitDirtyFlags (Scatter/CCD 输出) ----
    [ReadOnly] [NativeDisableUnsafePtrRestriction] public int* ChunkRefitDirtyFlags;

    // ---- CellTrackerStore (Pass 2 读当前 CellCount + ProxyKeys + CellIndices) ----
    [ReadOnly] [NativeDisableUnsafePtrRestriction] public CellTrackerStore* CellTracker;

    // ---- 输出: per-Cell enlarge buffer (atomic append) ----
    [NativeDisableUnsafePtrRestriction] public EnlargeRequestBuffer* EnlargeBuffer;

    // ---- Grid 参数 ----
    public int GridWidth;
    public int CellSizeInv_Q16;
    public int FatMargin_Q16;

    const int MAX_CAP = 128;

    /// <summary>
    /// 对单个 Chunk 执行 SIMD 两遍式 FatAABB 包含检测。
    /// 首先检查 ChunkRefitDirtyFlags: 若为 0 则整个 Chunk 跳过 (预期跳过 60-80%)。
    /// 通过的 dirty Chunk 执行:
    ///   Pass 1 — SIMD 4-wide 全槽 WorldAABB + Containment + 条件 FatAABB 写回
    ///   Pass 2 — 标量, 仅 needsEnlarge slot → per-Cell 请求发射
    /// </summary>
    public void Execute(int chunkIndex)
    {
        // ---- Chunk 级跳过: Scatter/CCD 未标记的 Chunk 直接返回 ----
        if (ChunkRefitDirtyFlags[chunkIndex] == 0) return;

        var chunk = Chunks[chunkIndex];
        int hwm = chunk->HighWaterMark;
        int hwm4 = (hwm + 3) & ~3;

        // ---- Companion SoA 基地址 (per-Chunk 解析一次) ----
        int* bpLocalMinX = chunk->GetShapeBP(SlotIndex).LocalMinXPtr;
        int* bpLocalMinY = chunk->GetShapeBP(SlotIndex).LocalMinYPtr;
        int* bpLocalMaxX = chunk->GetShapeBP(SlotIndex).LocalMaxXPtr;
        int* bpLocalMaxY = chunk->GetShapeBP(SlotIndex).LocalMaxYPtr;
        int* coldFatMinX = chunk->GetShapeCold(SlotIndex).FatMinXPtr;
        int* coldFatMinY = chunk->GetShapeCold(SlotIndex).FatMinYPtr;
        int* coldFatMaxX = chunk->GetShapeCold(SlotIndex).FatMaxXPtr;
        int* coldFatMaxY = chunk->GetShapeCold(SlotIndex).FatMaxYPtr;

        // ---- 临时 SoA (stackalloc, ~0.6 KB/Chunk, L1 内) ----
        byte* enlargeMask = stackalloc byte[(MAX_CAP + 3) >> 2];
        int* tempNewFatMinX = stackalloc int[MAX_CAP];
        int* tempNewFatMinY = stackalloc int[MAX_CAP];
        int* tempNewFatMaxX = stackalloc int[MAX_CAP];
        int* tempNewFatMaxY = stackalloc int[MAX_CAP];

        // ===================================================================
        //  Pass 1: SIMD 4-wide 全槽 WorldAABB + Containment + 条件 FatAABB 写回
        //  逻辑与 Pre-A Pass 1 完全相同, 复用同一组 SIMD 辅助函数
        // ===================================================================
        for (int row = 0; row < hwm4; row += 4)
        {
            bool4 alive = LoadAliveMask4(chunk->AliveMask, row);
            bool4 sleeping = LoadSleepingFlags4(chunk->Body5_Flags, row, hwm);
            bool4 active = alive & !sleeping;

            int4 posX = LoadAndQuantize4(chunk->PhysTransform_PosX, row, hwm);
            int4 posY = LoadAndQuantize4(chunk->PhysTransform_PosY, row, hwm);
            int4 rotC = LoadAndQuantize4(chunk->PhysTransform_RotC, row, hwm);
            int4 rotS = LoadAndQuantize4(chunk->PhysTransform_RotS, row, hwm);

            int4 localMinX = *(int4*)(bpLocalMinX + row);
            int4 localMinY = *(int4*)(bpLocalMinY + row);
            int4 localMaxX = *(int4*)(bpLocalMaxX + row);
            int4 localMaxY = *(int4*)(bpLocalMaxY + row);

            // abs-rotation AABB 变换 (与 Pre-A 相同)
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

            // FatAABB 包含检测
            int4 oldFMinX = *(int4*)(coldFatMinX + row);
            int4 oldFMinY = *(int4*)(coldFatMinY + row);
            int4 oldFMaxX = *(int4*)(coldFatMaxX + row);
            int4 oldFMaxY = *(int4*)(coldFatMaxY + row);

            bool4 contained = (wMinX >= oldFMinX) & (wMinY >= oldFMinY)
                            & (wMaxX <= oldFMaxX) & (wMaxY <= oldFMaxY);

            bool4 needsEnlarge = active & !contained;

            // 计算 newFatAABB (select: 未超出 slot 保留旧值)
            int4 margin = new int4(FatMargin_Q16);
            int4 newFMinX = math.select(oldFMinX, wMinX - margin, needsEnlarge);
            int4 newFMinY = math.select(oldFMinY, wMinY - margin, needsEnlarge);
            int4 newFMaxX = math.select(oldFMaxX, wMaxX + margin, needsEnlarge);
            int4 newFMaxY = math.select(oldFMaxY, wMaxY + margin, needsEnlarge);

            // 写回 ShapeCold.FatAABB (select 无害)
            *(int4*)(coldFatMinX + row) = newFMinX;
            *(int4*)(coldFatMinY + row) = newFMinY;
            *(int4*)(coldFatMaxX + row) = newFMaxX;
            *(int4*)(coldFatMaxY + row) = newFMaxY;

            enlargeMask[row >> 2] = (byte)math.bitmask(needsEnlarge);

            // 缓存 newFatAABB 供 Pass 2 使用
            *(int4*)(tempNewFatMinX + row) = newFMinX;
            *(int4*)(tempNewFatMinY + row) = newFMinY;
            *(int4*)(tempNewFatMaxX + row) = newFMaxX;
            *(int4*)(tempNewFatMaxY + row) = newFMaxY;
        }

        // ===================================================================
        //  Pass 2: 标量, 仅 needsEnlarge slot → per-Cell 请求发射
        //  无 Cell diff (与 Pre-A 差异), 直接按现有 Cell 分桶 MoveProxy
        // ===================================================================
        for (int row4 = 0; row4 < hwm4; row4 += 4)
        {
            byte mask = enlargeMask[row4 >> 2];
            if (mask == 0) continue;

            while (mask != 0)
            {
                int lane = math.tzcnt((uint)mask);
                mask &= (byte)(mask - 1);
                int row = row4 + lane;

                int entityIdx = chunk->EntityIndices[row];
                int packedShapeId = (entityIdx & 0x00FFFFFF) | (SlotIndex << 24);
                int cellTrackerId = chunk->GetShapeCold(SlotIndex).CellTrackerId(row);

                int nfMinX = tempNewFatMinX[row];
                int nfMinY = tempNewFatMinY[row];
                int nfMaxX = tempNewFatMaxX[row];
                int nfMaxY = tempNewFatMaxY[row];

                // 向该 Shape 所在的每个 Cell 发射 enlarge 请求
                byte cellCount = CellTracker->GetCellCount(cellTrackerId);
                int* proxyKeys = CellTracker->GetProxyKeys(cellTrackerId);
                int* cellIndices = CellTracker->GetCellIndices(cellTrackerId);

                for (int c = 0; c < cellCount; c++)
                {
                    if (proxyKeys[c] < 0) continue;
                    int cellIdx = cellIndices[c];

                    EnlargeBuffer->AppendEnlarge(cellIdx, packedShapeId,
                                                 nfMinX, nfMinY, nfMaxX, nfMaxY);
                }
            }
        }
    }
}
```

### 5.2 缓存工作集分析 (Phase R1)

```
Pass 1 访问量 (Cap=82, CircleBody):
  Body Chunk: PhysTransform PosX/PosY/RotC/RotS (各 8B × 82): 2,624B (读)
  Companion: ShapeBP.LocalAABB (4 × 4B × 82): 1,312B (读)
  Companion: ShapeCold.FatAABB (4 × 4B × 82): 1,312B (读 + 写)
  临时 SoA: newFatAABB + enlargeMask: ~1,360B (写)

  Pass 1 总工作集: ~6.7 KB → L1D 64KB 内

Pass 2 访问量 (仅 ~8 slots needsEnlarge, 10% of 82):
  Companion: ShapeCold.CellTrackerId (4B × 8): 32B (读)
  CellTrackerStore: ProxyKeys + CellIndices (32B × 8): 256B (随机读)
  EnlargeRequestBuffer: atomic append (20B × ~12 请求): 240B (写)

  Pass 2 总工作集: ~0.4 KB (不含 CellTrackerStore 随机访问)

同时活跃独立数组 (Pass 1):
  Body Chunk: PhysTransform (4 SoA 指针) → 合并为 2 趟读取 ≤ 3 同时活跃
  Companion: ShapeBP.LocalAABB (4 int ptr) → 可 2 趟
  Companion: ShapeCold.FatAABB (4 int ptr) → 可 2 趟
  临时: enlargeMask + newFatAABB → stackalloc
  → 遵守 L2 原则: 同时活跃 ≤ 3 个独立数组
```

### 5.3 Phase R2: BVHEnlargeJob (per-Cell 并行 MoveProxy)

```csharp
/// <summary>
/// Phase R2: per-Cell BVH proxy 膨胀。IJobParallelFor 范围 [0, DirtyCellCount)。
/// 对每个有 enlarge 请求的 Cell, 线性消费 CellEnlargeList,
/// 调用 DynamicTree.MoveProxy 更新叶节点 FatAABB。
/// DynamicTree.MoveProxy 内部自动执行 bottom-up refit (祖先 AABB 扩展)。
///
/// 不同 Cell 的 BVH 完全独立, 无数据竞争。
/// CellTrackerStore: 不写 (ProxyKey/CellIndex 不变, MoveProxy 不改变 tracker slot)。
///
/// 性能: ~7K shapes × avg 1.5 cells × ~35 cycle/MoveProxy = 367K cycle
///   @8核 ~16μs
/// </summary>
[BurstCompile]
public struct BVHEnlargeJob : IJobParallelFor
{
    // ---- per-Cell BVH 数组 (仅 DynamicTree, StaticTree 不受 Solver 影响) ----
    [NativeDisableUnsafePtrRestriction] public NativeDynamicTree* DynamicTrees;

    // ---- per-Cell enlarge 请求 (Phase R1 输出) ----
    [ReadOnly] [NativeDisableUnsafePtrRestriction] public EnlargeRequestBuffer* EnlargeBuffer;

    // ---- CellTrackerStore (读 ProxyKey + CellIndex; 不写) ----
    [ReadOnly] [NativeDisableUnsafePtrRestriction] public CellTrackerStore* CellTracker;

    // ---- Dirty Cell 索引紧凑数组 ----
    [ReadOnly] [NativeDisableUnsafePtrRestriction] public int* DirtyCellIndices;

    /// <summary>
    /// 处理一个 Cell 的全部 BVH proxy 膨胀请求。
    /// 线性消费 CellEnlargeList, 对每个请求执行 DynamicTree.MoveProxy。
    /// MoveProxy 内部: 若新 AABB 超出旧 proxy FatAABB → 删除+重插入叶节点,
    ///   自动更新祖先链 AABB (bottom-up refit)。
    /// 若新 AABB 仍在 proxy FatAABB 内 (DynamicTree 自身的膨胀) → 仅更新叶 AABB。
    /// </summary>
    public void Execute(int dirtyIndex)
    {
        int cellIdx = DirtyCellIndices[dirtyIndex];
        ref var list = ref EnlargeBuffer->CellLists[cellIdx];
        if (list.Count == 0) return;

        ref var tree = ref DynamicTrees[cellIdx];

        int* ids    = list.PackedShapeIds;
        int* fMinX  = list.FatMinX;
        int* fMinY  = list.FatMinY;
        int* fMaxX  = list.FatMaxX;
        int* fMaxY  = list.FatMaxY;
        int count   = list.Count;

        for (int i = 0; i < count; i++)
        {
            int packedShapeId = ids[i];
            int entityIdx = packedShapeId & 0x00FFFFFF;
            int slotIdx = (packedShapeId >> 24) & 0xFF;

            // 从 CellTrackerStore 获取该 Shape 在此 Cell 的 ProxyKey。
            // Helper 必须扫描 CellIndices[slot] == cellIdx, 不得从 slot 反推。
            int cellTrackerId = GetCellTrackerIdFromEntity(entityIdx, slotIdx);
            int proxyKey = CellTracker->FindProxyKeyForCell(cellTrackerId, cellIdx);
            if (proxyKey < 0) continue;

            tree.MoveProxy(proxyKey, fMinX[i], fMinY[i], fMaxX[i], fMaxY[i]);
        }
    }
}
```

### 5.4 DirtyCellIndices 构建

```csharp
/// <summary>
/// 在 Phase R1 完成后, 构建 dirty Cell 索引紧凑数组。
/// 扫描 EnlargeRequestBuffer.CellLists[0..CellCount), 收集 Count > 0 的 Cell。
/// IJob 单线程 (Cell 数 ~2500, ~2μs)。或合并到 Phase R1 最后由 atomic flag 标记。
/// </summary>
[BurstCompile]
public struct BuildDirtyCellListJob : IJob
{
    [ReadOnly] [NativeDisableUnsafePtrRestriction] public EnlargeRequestBuffer* EnlargeBuffer;

    [NativeDisableUnsafePtrRestriction] public int* DirtyCellIndices;
    [NativeDisableUnsafePtrRestriction] public int* DirtyCellCount;

    /// <summary>
    /// 线性扫描 CellLists, 收集非空 Cell 索引。
    /// </summary>
    public void Execute()
    {
        int count = 0;
        for (int c = 0; c < EnlargeBuffer->CellCount; c++)
        {
            if (EnlargeBuffer->CellLists[c].Count > 0)
                DirtyCellIndices[count++] = c;
        }
        *DirtyCellCount = count;
    }
}
```

---

## 6. 管线集成

### 6.1 JobHandle 依赖链

```csharp
// ── #09 FinalizePositions (Scatter + per-Chunk dirty 标记) ──
// ScatterFinalizeJob 内部已嵌入 displacementSq 计算和 ChunkRefitDirtyFlags 标记
JobHandle scatterHandle = ScatterFinalizeJob.ScheduleParallel(simCount, 64, storeHandle);

// ── #10 CCD (+ per-Chunk dirty 标记) ──
// CCDJob 内部已嵌入 ChunkRefitDirtyFlags 标记
JobHandle ccdHandle = CCDJob.Schedule(scatterHandle);

// ── #11 BVHRefit ──
// Phase R1: per-Chunk EnlargeCheck (多 Archetype × 多 Slot, 跳过未标记 Chunk)
JobHandle r1Handle = default;
for (int slot = 0; slot < maxSlotCount; slot++)
{
    var chunks = GetChunksForSlot(slot);
    var r1Job = new EnlargeCheckJob
    {
        Chunks = chunks.Ptr,
        SlotIndex = slot,
        ChunkRefitDirtyFlags = world.ChunkRefitDirtyFlags,
        CellTracker = &world.CellTrackerStore,
        EnlargeBuffer = &world.EnlargeRequestBuffer,
        GridWidth = world.BVH.GridW,
        CellSizeInv_Q16 = world.Settings.CellSizeInv_Q16,
        FatMargin_Q16 = world.Settings.FatMargin_Q16,
    };
    r1Handle = r1Job.Schedule(chunks.Count, 1,
        JobHandle.CombineDependencies(r1Handle, ccdHandle));
}

// BuildDirtyCellList (IJob, ~2μs)
JobHandle buildHandle = new BuildDirtyCellListJob
{
    EnlargeBuffer = &world.EnlargeRequestBuffer,
    DirtyCellIndices = world.RefitDirtyCellIndices,
    DirtyCellCount = &world.RefitDirtyCellCount,
}.Schedule(r1Handle);

// Phase R2: per-Cell BVH MoveProxy
JobHandle r2Handle = new BVHEnlargeJob
{
    DynamicTrees = world.BVH.DynamicTrees,
    EnlargeBuffer = &world.EnlargeRequestBuffer,
    CellTracker = &world.CellTrackerStore,
    DirtyCellIndices = world.RefitDirtyCellIndices,
}.Schedule(*world.RefitDirtyCellCount, 1, buildHandle);

// ── #12 SleepIsland ── (依赖 r2Handle, 原 #12 SensorSystem 已消除)
JobHandle sleepHandle = SleepIslandJob.Schedule(r2Handle);
```

### 6.2 在 14 步管线中的位置

```
#09 FinalizePositionsSystem ─→ #10 CCDSystem ─→ #11 BVHRefitSystem ─→ #12 SleepIslandSystem
                                                      │
                                                      ├── Phase R1: EnlargeCheckJob (per-Chunk)
                                                      ├── BuildDirtyCellListJob (IJob)
                                                      └── Phase R2: BVHEnlargeJob (per-Cell)
```

### 6.3 数据访问冲突分析

| 数据 | Scatter 标记 | CCD 标记 | Phase R1 读/写 | Phase R2 读/写 | 冲突风险 |
|------|-------------|---------|---------------|---------------|---------|
| BodyStateSoA.DeltaPos | 读 (已有) | — | — | — | 无 (Scatter 自身数据) |
| ChunkRefitDirtyFlags | **写** (atomic OR) | **写** (atomic OR) | **读** | — | 无 (#09→#10→#11 序列化) |
| Body Chunk PhysTransform | **写** (Scatter) | 可能**写** (CCD) | **读** | — | 无 (JobHandle 序列化) |
| Companion ShapeBP.LocalAABB | — | — | 读 | — | 无 (只读, 不变) |
| Companion ShapeCold.FatAABB | — | — | **读+写** | — | 无 (per-slot 独占) |
| CellTrackerStore.ProxyKeys/CellIndices | — | — | 读 | **读** | 无 (只读, 不写) |
| EnlargeRequestBuffer | — | — | **写** (atomic) | **读** | 无 (#R1→#R2 序列化) |
| per-Cell DynamicTree | — | — | — | **写** (MoveProxy) | 无 (per-Cell 独占) |

**跨步骤 RAW 依赖链**:
- #09 Scatter → ChunkRefitDirtyFlags → #11 R1 读: 通过 `ccdHandle` 依赖 `scatterHandle` 保证
- #10 CCD → ChunkRefitDirtyFlags → #11 R1 读: 通过 `r1Handle` 依赖 `ccdHandle` 保证
- #09 Scatter → PhysTransform → #11 R1 读: 同上
- #10 CCD → PhysTransform → #11 R1 读: 同上

---

## 7. Cell 迁移处理策略

### 7.1 为什么 BVHRefit 不处理 Cell 迁移

| 原因 | 说明 |
|------|------|
| **频率极低** | Solver 位移通常 < 0.5m/帧, CellSize 通常 = 8m, FatAABB margin ~1m; Cell 边界余量远超 solver 位移 |
| **CCD 回退方向** | CCD 将 body 回退到更早时刻, 位移方向是"缩回", 不会跨 Cell |
| **延迟到下帧 Pre-A** | 即使极端情况 body 跨 Cell, 下帧 #01 Pre-A 的 Cell diff 会正确处理 create/destroy |
| **正确性保证** | BVH proxy 的 FatAABB 已膨胀覆盖新位置, 即使 proxy 在"错误" Cell, 该 Cell 的查询仍能命中 (FatAABB overlap) |
| **简化实现** | 不处理 Cell 迁移, R1 的 Pass 2 逻辑极简 (无 oldCells vs newCells diff), 每 slot ~12 cycle vs Pre-A ~30 cycle |

### 7.2 极端情况分析

| 场景 | 结果 | 影响 |
|------|------|------|
| Body 跨 Cell 边界但不跨 Grid Cell 范围 | proxy FatAABB 在旧 Cell 中被膨胀, 下帧 Pre-A 迁移 | 本帧 overlap query 可能多 1 次 false positive (~0.001% 概率) |
| Body 被 CCD 回退到远处 | CCD 后 WorldAABB 在旧 FatAABB 内 (回退方向), 不触发 enlarge | 无影响 |
| 爆炸/teleport (代码层直接修改 Transform) | BVHRefit 检测到 needsEnlarge, 膨胀 proxy | 本帧可能有短暂不一致, 下帧 Pre-A 完整修正 |

---

## 8. 性能分析

### 8.1 典型场景: 100K shapes, 8核 SD865

| 操作 | 数量 | 每次耗时 | 总 cycle | @8核 |
|------|------|---------|---------|------|
| **Scatter 标记 (嵌入 #09)** | 70K solver-active | ~5 cycle (ALU 填充) | 350K | **< 5μs** (流水线隐藏) |
| **CCD 标记 (嵌入 #10)** | ~10 | ~10 cycle | 100 | 可忽略 |
| **Phase R1: Chunk dirty 检查** | ~1,200 Chunks | ~1 cycle (branch) | 1.2K | 可忽略 |
| **Phase R1: SIMD Pass 1 (仅 dirty Chunks)** | ~30K slots (30% of 100K) / 4-wide | ~12 cycle | 90K | ~4μs |
| **Phase R1: 标量 Pass 2** | ~7K (25% of dirty slots) | ~12 cycle | 84K | ~3.7μs |
| **BuildDirtyCellList** | 2,500 cells 扫描 | ~2 cycle/cell | 5K | ~0.2μs |
| **Phase R2: MoveProxy** | ~7K × avg 1.5 cells = 10.5K | ~35 cycle (log₂(50) × 5) | 367K | ~16μs |
| **BVHRefit 总计 (#11)** | | | **~547K cycle** | **~24μs** |
| **含 Scatter/CCD 标记开销** | | | **~897K cycle** | **< 29μs** |

**Scatter 标记的实际开销**: Scatter 是 memory-bound 任务 (写 ECS Chunk PhysTransform), ALU 利用率仅 ~30%。新增的 `displacementSq` 计算填充流水线空泡, 对 Scatter 总耗时影响 < 1μs。因此 BVHRefit 实际新增帧开销为 **~24μs**, 比无标记方案 (~33μs) 节省 **~27%**。

### 8.2 Chunk 跳过率分析

```
100K shapes, ~1,200 Body Chunks (avg ~83 slots/chunk):
  70K solver-active, 其中:
    ~14K 位移 > halfMargin (20% of solver-active)
    ~14K body 分布在 ~360 Chunks 中 (avg ~40 body/dirty-chunk)
  
  dirty Chunks: ~360 / 1,200 = 30%
  跳过 Chunks: 70% → Phase R1 SIMD 工作量减少 70%

高密度场景 (紧凑堆叠):
  大多数 body 位移极小 (被堆叠压住) → 更多 Chunk 跳过
  dirty Chunks: ~15-20% → Phase R1 工作量减少 80-85%

爆炸场景 (大量高速 body):
  大多数 body 位移大 → 更少 Chunk 跳过
  dirty Chunks: ~60-80% → 趋近于无标记方案
  但此场景总 body 数通常较少 (<10K), 绝对耗时极低
```

### 8.3 与 Pre-A 对比

| 指标 | Pre-A (#01) | BVHRefit (#11, 含 Scatter 标记) | 差异 |
|------|-------------|-------------------------------|------|
| Chunk 扫描范围 | 100% awake Chunks | **~30% dirty Chunks** | −70% |
| Pass 1 (SIMD) | 300K cycle | **90K cycle** | −70% |
| Pass 2 比例 | ~20% (~21K) | ~25% of dirty (~7K) | −67% |
| Pass 2 逻辑 | Cell diff + 3 种请求 (~30 cycle/slot) | 直接分桶 (~12 cycle/slot) | −60% |
| Phase A/R2 | MoveProxy + Create + Destroy + MovedList | **仅 MoveProxy** | −65% |
| 总计 | ~930K cycle → ~41μs | **~547K cycle → ~24μs** | **−42%** |

### 8.4 帧预算占比

```
60fps = 16.6ms
BVHRefit ~24μs = 16.6ms 的 0.14%
全管线 (#01-#14) ~12ms
BVHRefit / 全管线 = 0.2%
Scatter 标记额外开销 < 1μs → 可忽略
```

---

## 9. EnlargeRequestBuffer 与 PhysicsWorld 集成

### 9.1 生命周期

```
PhysicsWorld.Create():
  ChunkRefitDirtyFlags = Malloc<int>(MaxChunkCount);  // per-Chunk dirty 标记
  HalfMarginSq = FP.Mul(halfMargin, halfMargin);      // 阈值平方
  EnlargeRequestBuffer = EnlargeRequestBuffer.Create(CellCount, initialCapPerCell);
  RefitDirtyCellIndices = Malloc<int>(CellCount);

PhysicsWorld.Step():
  memset(ChunkRefitDirtyFlags, 0, MaxChunkCount * 4);  // 帧开始清零
  EnlargeRequestBuffer.Reset();                         // 帧开始清零 Count
  ... (#01-#08) ...
  #09 ScatterFinalizeJob (内嵌 displacementSq → ChunkRefitDirtyFlags)
  #10 CCDJob (内嵌 ChunkRefitDirtyFlags 标记)
  #11 BVHRefitSystem (读 ChunkRefitDirtyFlags, 写 EnlargeRequestBuffer, MoveProxy BVH)
  ... (#12-#14) ...

PhysicsWorld.Dispose():
  Free(ChunkRefitDirtyFlags);
  EnlargeRequestBuffer.Dispose();
  Free(RefitDirtyCellIndices);
```

### 9.2 PhysicsWorld 新增字段

```csharp
// 在 PhysicsWorld 中新增:
public int* ChunkRefitDirtyFlags;       // [MaxChunkCount] Scatter/CCD 写, BVHRefit 读
public long HalfMarginSq;              // (FatMargin / 2)² 阈值 (Q31.32)
public EnlargeRequestBuffer EnlargeRequestBuffer;
public int* RefitDirtyCellIndices;      // [CellCount]
public int  RefitDirtyCellCount;        // Phase R1 → BuildDirtyList 输出
```

---

## 10. 设计决策记录

| 决策 | 方案 | 理由 |
|------|------|------|
| **Scatter 驱动 per-Chunk dirty 标记** | Scatter 内嵌 displacementSq + CCD 补充标记 | DeltaPos 已在寄存器中, ~5 cycle/body ALU 空闲填充; Phase R1 跳过 60-80% Chunk, 净省 ~27% |
| **per-Chunk 粒度标记 (非 per-entity)** | ChunkRefitDirtyFlags[chunkIndex] | SIMD 线性扫描 L1 友好, per-entity 随机访问 13× 慢; Chunk 粒度保持线性扫描优势同时跳过大块 |
| **阈值选择 halfMarginSq** | (FatMargin / 2)² | 保守: 低于半 margin 的位移几乎不可能超出 FatAABB; 零漏报代价: ~20% false positive dirty Chunks |
| 不处理 Cell 迁移 | 延迟到下帧 Pre-A | Solver 位移 << CellSize, 极罕见跨 Cell; FatAABB 膨胀保证查询正确性 |
| SIMD 扫描 dirty Chunks | 4-wide 无分支, active 掩码排除死槽/sleeping | Pass 1 与 Pre-A 共享辅助函数, 零额外代码复杂度 |
| per-Cell 分桶请求 | Phase R1 atomic append 到 per-Cell | Phase R2 per-Cell 并行消费, 零锁 |
| 不更新 CellTrackerStore | MoveProxy 不改变 ProxyKey/CellIndex | ProxyKey/CellIndex 仅在 BroadPhase Create/Destroy/Post-A remap 时变化, MoveProxy 是 in-place 更新叶 AABB |
| EnlargeRequestBuffer 帧间复用 | Reset 不 Free | 与 PerCellRequestBuffers 一致, 消除帧间分配 |
| Phase R2 仅操作 DynamicTree | StaticTree 不受 Solver 影响 | Static Body 不参与 Solver, Transform 不变 |
| FatMargin 复用 Pre-A 参数 | 同一 PhysicsSettings.FatMargin_Q16 | 保持一致性, 避免 margin 不匹配导致下帧 Pre-A 重复膨胀 |

### 10.1 备选方案分析记录

| 方案 | 总 cycle | 访问模式 | 采纳 | 原因 |
|------|---------|---------|------|------|
| A: 独立 SIMD 全扫描 | ~756K | 线性 L1 | 否 | 扫描 100% Chunks, 70% 无用 |
| B: per-entity SimToEntity 随机访问 | ~910K | 随机 L2 | 否 | 随机 Companion 访问 ~40 cycle/body > SIMD ~3 cycle/slot |
| C: 完全嵌入 Scatter | ~600K | 混合 | 否 | Scatter 缓存工作集膨胀 + 多 Shape 复杂度 + 违反单职责 |
| **D: Scatter per-Chunk 标记 + 过滤 SIMD** | **~547K** | **线性 L1** | **是** | 最佳平衡: 零 Scatter 性能影响 + 70% Chunk 跳过 + 保持线性扫描 |
