# TransientAABBBuffer (BroadPhase 瞬态 AABB 缓冲区)

> **⚠ 已废弃**: 本数据结构仅保留用于**调试可视化**和**初始全量建树 (首帧)**。pair-finding 核心路径已由 per-Cell BVH 替代 (Pre-A + Phase A + Post-A + Phase B)。以下全部内容作为**历史参考**保留, 不再作为实现指导。

> 所属: Infrastructure  
> 目标文件: `BroadPhase/TransientAABBBuffer.cs`  
> 管线算法详见: [M02/BroadPhaseJobs.md](../M02/BroadPhaseJobs.md)  
> **碰撞检测核心 (替代方案)**: [M02/PerCellBVH.md](../M02/PerCellBVH.md) (持久 per-Cell 双树 BVH)  
> ECS 侧原始设计: `custom-archetype-ecs-details/18-TransientAABBBuffer.md`  
> 字段贡献模块: M02 (AABB + ShapeIdx), M01 (Filter)

## 职责 (历史)

BroadPhase 帧瞬态缓冲区。每帧从 **Body+Shape Archetype Chunks** (PhysTransform 即时 Q16 量化 + ShapeBP_N, 同一 Chunk 直读) 计算世界空间 AABB, 按网格桶排序存储。帧结束时 Reset (不 Free), 下帧覆写复用。

本文档聚焦**数据结构设计动机、Filter 毒化策略、内存布局和性能分析**。管线各阶段的具体 Job 代码见 [BroadPhaseJobs.md](../M02/BroadPhaseJobs.md) 附录。

> **⚠ 废弃说明**:  
> TransientAABBBuffer 和旧 Phase 0-3 管线 (CountCompute → PrefixSum → Scatter → N² OverlapTest) **已完全由 Pre-A + Phase A + Post-A + Phase B 替代**。  
> - **Pre-A** 替代 Phase 0+1: 增量 FatAABB 计算 + Cell 请求分配 (仅处理 moved shapes, 非全量)  
> - **Phase A** 替代 Phase 2+3: per-Cell BVH 修改 (持久结构, 无需散射)  
> - **Phase B** 替代 Phase 4: per-Cell 双树 BVH Query (替代 N² SIMD)  
> Grid 的角色从"全量重建的帧瞬态空间索引"变为"**持久的空间分区**", Cell 边界固定, 仅 BVH 内容随 Shape 移动增量更新。  
> TransientAABBBuffer 仅在首帧全量建树时使用, 此后不再参与每帧 pair-finding。

---

## 第一章: 设计动机

### 1.1 世界 AABB 不存储在持久数据结构中的理由

世界空间 AABB 是从 LocalAABB + Body Transform 派生的中间产物, 仅在 BroadPhase 阶段使用。将其存储为持久数据 (无论作为 ECS 组件还是 SideStore 字段) 都会带来可量化的代价:

#### (1) Body Archetype Chunk 容量损失 (若存于 ECS 组件)

Body Archetype 当前 5 个 Body 组件 (各 32B) 共 160B/entity + Shape Slot 组件。以 CircleBody (324B/entity) 为例, Chunk Cap ≈ 50:

```
不含世界 AABB (当前设计):
  CircleBody 324B/entity → Cap ≈ 50
  Chunk 数 (6K circles) = 120

含世界 AABB (+32B = 356B/entity):
  Cap ≈ 45
  Chunk 数 (6K circles) = 134

容量损失: (50 - 45) / 50 = 10%
额外 Chunk 数: +14 (增加 11.7%)
```

每个 Chunk 少容纳 **20 个 Body**, 所有读写 Body 组件的系统 (Solver、积分、事件等) 均承受额外的 Chunk 边界跨越开销。

#### (2) Shape Archetype Chunk 容量损失 (若存于 Shape Chunk)

SI Chunk 当前 73B/instance, Cap ≈ 223:

```
不含世界 AABB (当前设计):
  73B/instance → Cap ≈ 223

含世界 AABB (+16B int32×4 = 89B/instance):
  Cap ≈ 183

容量损失: (223 - 183) / 223 = 17.9%
```

每个 SI Chunk 少容纳 **40 个 Shape**, 且世界 AABB 每帧必须重写 (Transform 变化时) — 引入额外的 BroadPhase 写回流量。

#### (3) 消除 AABBSync 写回流量

持久化世界 AABB 需要独立的 Sync 系统:

```
AABBSync (每步每 Shape):
  读: Body Transform (32B) + LocalAABB (16B) = 48B
  算: WorldAABB = LocalAABB × Transform       ~8 cycle
  写: WorldAABB (16B)
  ──────────────────
  带宽: 10K × 64B = 640 KB / step
```

将 AABB 计算内联到 BroadPhase Phase 0+1 中, 直接消除该系统及其写回流量。计算结果写入瞬态缓冲区 (28B/shape vs 16B 组件), 但仅一次写入、一次读取。

### 1.2 瞬态缓冲区的核心思想

```
               持久化 AABB                       瞬态缓冲区 (采用方案)
         ┌─────────────────────┐       ┌───────────────────────────┐
 Sync     │ Transform → AABB    │       │        (不存在)             │
          │ 写入 SI Chunk (16B) │       │                           │
          └─────────┬───────────┘       └───────────────────────────┘
                    │
 BroadPhase ┌──────▼────────────┐       ┌───────────────────────────┐
          │ 从 SI Chunk 读 AABB │       │ LocalAABB × Transform     │
          │ 散射到网格           │       │ → 内联计算 + 写 SoA Buffer │
          └─────────┬───────────┘       └──────────┬────────────────┘
                    │                              │
 OverlapTest ┌─────▼───────────┐       ┌──────────▼────────────────┐
          │ 从网格读 AABB       │       │ 从 SoA Buffer 读 (4-wide) │
          └─────────────────────┘       └───────────────────────────┘
```

- **生命周期**: 每帧 `Reset → Fill (Phase 0+1 → Phase 2+3) → Read (Phase 4) → 帧结束不释放`
- **布局优化**: SoA 紧凑存储 (MinX/MinY/MaxX/MaxY + ShapeIdx + CategoryBits/MaskBits), 每 shape **28 bytes**
- **写一次、读一次**: Phase 3 Scatter 写入, Phase 4 OverlapTest+Gather 读取, 帧结束 Reset

---

## 第二章: 无效 Shape 处理 — Filter 毒化策略 (仅限死槽)

### 2.1 问题背景

Shape Archetype 使用**软删除 + AliveMask**: 销毁 Shape 仅清除 AliveMask bit, 不移动数据。BroadPhase Phase 0+1 需要处理 Chunk 中的无效 Shape:

- **死槽 (AliveMask=0)**: 已销毁但未回收的 Shape → **Filter 毒化排除**
- **Static Body**: alive, 保留真实 Filter, **正常参与碰撞检测** (Static-Dynamic 是物理核心行为)
- **Sleeping Body**: alive, 保留真实 Filter, **正常参与碰撞检测** (Sleeping-Awake 用于唤醒)

> **⚠ 关键纠正**: 早期设计曾考虑对 Static/Sleeping Body 也进行 Filter 毒化, 但这会导致:  
> - Dynamic-Static 碰撞丢失 → Body 穿透地面/墙壁  
> - Awake-Sleeping 碰撞丢失 → 无法唤醒休眠 Body  
> 因此 **仅死槽 (AliveMask=0) 进行 Filter 毒化**, Static/Sleeping 保留真实 Filter 值。  
> Static-Static、Sleeping-Sleeping、Static-Sleeping 等无效对由下游 **MergeContactsJob** 过滤。

### 2.2 设计选择: 线性 SIMD 扫描 + Filter 毒化 (仅死槽)

**不使用 tzcnt 跳过。** Phase 0+1 线性遍历 [0, HWM) 所有 slot, 死槽通过 **Filter 毒化** 排除 (注: DEAD_CELL 桶方案已在 per-Cell BVH 架构中废弃):

```csharp
// Phase 0+1 中, 对每个 slot:
bool alive = (chunk->AliveMask[wordIdx] & (1UL << bit)) != 0;

// Filter 毒化: 仅死槽 → CategoryBits=0, MaskBits=0
// Static/Sleeping Body 保留真实 Filter, 不得毒化!
uint filterCat  = math.select(0u, chunk->FilterCategory[slot], alive);
uint filterMask = math.select(0u, chunk->FilterMask[slot],     alive);
```

Phase 4 / per-Cell BVH pairCallback 中, 涉及 Filter=0 的任何配对**必定被排除**:

```csharp
// TryAddPair 中已有的 Filter 检查:
if ((catI & maskJ) == 0 && (catJ & maskI) == 0)
    return;  // 死槽的 Filter=0 → 永远触发
// Static/Sleeping 的真实 Filter 正常通过此检查 → 进入 NarrowPhase
// Static-Static 等无效对由 MergeContactsJob 过滤 (约 ~9% 假阳性, 开销可接受)
```

### 2.3 四方案对比

| 指标                           | A: tzcnt 跳过        | B: DEAD_CELL 桶      | C: 分支过滤           | **D: Filter 毒化 (采用)** |
| ------------------------------ | -------------------- | --------------------- | -------------------- | ------------------------ |
| Phase 0+1 遍历方式             | tzcnt + AliveMask    | 线性 + math.select    | 线性 + if/else        | **线性 + math.select**    |
| Phase 0+1 SIMD 向量化          | 非线性步进, 难向量化  | ~98%                  | ~60% (分支打断)       | **~70%+** (全 int32 SIMD, 多重发射标量) |
| 无效 slot 计算                 | 不计算 (跳过)         | 计算 (写入 DEAD_CELL) | 不计算 (跳过)         | **计算 (全统一路径)**      |
| Phase 3 写入方式               | 仅活跃 slot           | 全部 (含 DEAD_CELL)   | 仅活跃 slot           | **全部 (含无效)**          |
| Phase 4 无效 slot 影响          | 无                   | 零 (DEAD_CELL 排除)   | 无                   | **Filter=0 排除 (已有路径)** |
| Phase 4 额外分支               | 无                   | 无                    | 无                   | **无 (复用 Filter 检查)**  |
| Buffer 大小                    | = alive count         | = HWM + DEAD_CELL    | = alive count         | **= HWM (含无效)**        |
| 额外内存                       | 无                   | DEAD_CELL 桶          | 无                   | **无效 slot 占 Buffer**   |
| 实现复杂度                     | 中 (tzcnt + 位操作)   | 高 (DEAD_CELL 管理)   | 低                   | **低 (math.select)**      |
| Burst 自动向量化               | 困难                 | 高                    | 困难                 | **最高 (纯线性 SoA)**     |

### 2.4 Filter 毒化的额外开销分析

| 项目 | 值 |
|------|-----|
| 死槽比例 (典型) | ~5-10% HWM |
| Static Body | **不毒化**, 保留真实 Filter, 正常碰撞 |
| Sleeping Body | **不毒化**, 保留真实 Filter, 正常碰撞 |
| 死槽额外 AABB 计算 | ~8% × HWM × 20 cycle = 可忽略 (SIMD 均摊) |
| 死槽占 Buffer 空间 | ~8% × HWM × 32B (写后 Filter 排除) |
| 死槽 Filter 排除 | `(0 & maskJ) == 0` → **1 cycle, 无分支** |
| Static-Static 等无效对 | 由 MergeContactsJob 下游过滤, ~9% 假阳性 |
| 总额外开销 (8核, 10K shapes) | **~2 μs** (SIMD 均摊, 远小于 tzcnt 分支惩罚) |

**关键洞察**: Filter 毒化**仅用于死槽**, 零额外分支 — 完全复用现有 Filter 检查路径。Static/Sleeping 保留真实 Filter, 其产生的无效对 (Static-Static, Sleeping-Sleeping 等) 在 MergeContactsJob 中被过滤, 约增加 ~9% NarrowPhase 计算量, 但保证了碰撞正确性。

---

## 第 2.5 章: 跨 Cell 多重插入策略

### 2.5.1 问题: Shape AABB 跨越多个 Cell

均匀网格中, 当 Shape 的世界 AABB 大于 CellSize 时, 其 AABB 覆盖多个 Cell。若仅将 Shape 分配到单个 Cell (锚点法), 相邻 Cell 中的 Shape 可能与它重叠但无法在 Phase 4 中检测到 — 产生**假阴性**。

```
Shape X 的 AABB 跨越 4 个 Cell:
┌──────┬──────┐
│Cell 2│Cell 3│
│   ┌──┼──┐   │   Shape Y 在 Cell 3, Shape X 锚在 Cell 7
├───┤ X├──┤───┤   → Phase 4 处理 Cell 3 时看不到 X
│   └──┼──┘   │   → (X, Y) 配对丢失!
│Cell 7│Cell 8│
│      │      │
└──────┴──────┘
```

### 2.5.2 三方案对比

| 指标 (100 shapes/cell) | A: 多重插入 (采用) | B: 锚点+邻域搜索 | C: 宽松网格 |
|------------------------|-------------------|-----------------|------------|
| Buffer 膨胀 | +16% | 0% | 0% |
| 每 Cell Phase 4 配对数 | ~6,670 (1.0×) | 44,950 (6.7×) | 25,200 (3.8×) |
| SIMD 有效率 | ~98% | ~50% (跨 Cell 读) | ~98% |
| 去重开销 | O(1)/pair (anchorCell) | 无 | 无 |
| 大 Shape 鲁棒性 | 高 (插入多 Cell) | 中 | 差 (expand 退化) |
| Phase 4 缓存行为 | L1 连续 (每 Cell 自包含) | L1 压力大 (5 段读) | L1 连续 |
| 实现复杂度 | 中 | 低 | 低 |

### 2.5.3 采用方案: 多重插入 + AnchorCell 所有权去重

**原理**: 当 Shape 的世界 AABB 覆盖 K 个 Cell 时, 在 Phase 0+1 中向每个覆盖的 Cell 各发射一条记录。Phase 4 中每 Cell 仍做自包含 N² 配对, 通过 **anchorCell 所有权规则** 去重。

**多重插入流程 (Phase 0+1)**:

```
对每个活跃 Shape:
  worldAABB = LocalAABB × BodyTransform
  
  // 计算 AABB 覆盖的 cell 范围
  cellMinX = clamp(floor(worldMinX / CellSize), 0, GridW-1)
  cellMaxX = clamp(floor(worldMaxX / CellSize), 0, GridW-1)
  cellMinY = clamp(floor(worldMinY / CellSize), 0, GridH-1)
  cellMaxY = clamp(floor(worldMaxY / CellSize), 0, GridH-1)
  
  anchorCell = cellMinX + cellMinY * GridW  // 最小 cellIndex 作为锚
  
  // 向每个覆盖的 Cell 发射一条记录
  for cy in [cellMinY, cellMaxY]:
    for cx in [cellMinX, cellMaxX]:
      cellIdx = cx + cy * GridW
      Emit(worldAABB, filter, shapeIdx, cellIdx, anchorCell)
      Interlocked.Increment(ref CellCounts[cellIdx])
```

**AnchorCell 所有权去重规则 (Phase 4)**:

```csharp
// 对 (A, B) 仅在 "owner cell" 中报告, 避免重复
// Owner = min(A.anchorCell, B.anchorCell)
// 仅当 owner == currentCellIndex 时报告
void TryAddPair(int i, int j, int currentCellIndex)
{
    int ownerCell = math.min(AnchorCells[i], AnchorCells[j]);
    if (ownerCell != currentCellIndex)
        return;  // 不是 owner, 跳过 (零重复保证)
    
    // Filter 检查 + Gather ...
}
```

**去重正确性证明**: Shape A (anchor=a) 和 Shape B (anchor=b), 若 AABB 重叠则它们至少在一个 Cell 中共存 (多重插入保证)。假设 owner = min(a,b) = a, 则:
- 若 Cell a 中同时有 A 和 B → 在 Cell a 报告 (A 必在 a 中, B 也在 a 中因为 B 的 AABB 覆盖 A 的 anchor cell 所在区域, 但这不一定成立...)
- **修正**: 若 (A,B) 在 Cell c 共存, 且 min(a,b) = a ≠ c, 则跳过。(A,B) 一定在 Cell min(a,b) 中共存, 因为两者的 AABB 都覆盖了 min(a,b) 所在区域 (AABB 连续 + anchor 是最小 cell) → 保证在 owner cell 检测到。

**Buffer 膨胀估算**:

```
典型场景 (CellSize = 4m):
  小 Shape (AABB < 4m, 88%): 跨 1 cell → 发射 1 条
  中 Shape (AABB 4-8m, 10%): 跨 2-4 cells → 平均发射 2.5 条
  大 Shape (AABB > 8m, 2%):  跨 4-9 cells → 平均发射 6 条

  膨胀率 = 0.88×1 + 0.10×2.5 + 0.02×6 = 1.25 → +25% (最坏情况)
  典型场景: +10-16%
```

---

## 第三章: 核心数据结构

### 3.1 TransientAABBBuffer 结构体

```csharp
/// <summary>
/// BroadPhase 帧瞬态 AABB 缓冲区 (SoA 布局)。
/// 每帧 Reset → Fill (Phase 0+1, 2, 3) → Read (Phase 4) → 帧结束不释放。
/// 内存仅在 Reset 时标记为可复用, 不 Free; 下帧直接写覆盖。
/// </summary>
[BurstCompile]
public unsafe struct TransientAABBBuffer : IDisposable
{
    // ---- SoA AABB 数据 (按 cell 连续排列, M02 贡献) ----
    /// <summary>量化世界 AABB 左边界 [TotalSlots]</summary>
    [NativeDisableUnsafePtrRestriction] public int* MinX;
    /// <summary>量化世界 AABB 下边界 [TotalSlots]</summary>
    [NativeDisableUnsafePtrRestriction] public int* MinY;
    /// <summary>量化世界 AABB 右边界 [TotalSlots]</summary>
    [NativeDisableUnsafePtrRestriction] public int* MaxX;
    /// <summary>量化世界 AABB 上边界 [TotalSlots]</summary>
    [NativeDisableUnsafePtrRestriction] public int* MaxY;
    /// <summary>
    /// 打包的 Shape 标识 [TotalSlots]: EntityIndex(24bit) | SlotIndex(8bit)。
    /// Phase 4 通过此字段定位到 Body Entity + Shape Slot。
    /// </summary>
    [NativeDisableUnsafePtrRestriction] public int* PackedShapeIds;

    // ---- Filter 数据 (M01 贡献, Phase 4 快速过滤) ----
    /// <summary>碰撞类别位 [TotalSlots]: uint (32 个碰撞层)</summary>
    [NativeDisableUnsafePtrRestriction] public uint* CategoryBits;
    /// <summary>碰撞掩码位 [TotalSlots]: uint (32 个碰撞层)</summary>
    [NativeDisableUnsafePtrRestriction] public uint* MaskBits;

    // ---- 多重插入去重 (Phase 4 anchorCell 所有权) ----
    /// <summary>每条记录的锚 Cell 索引 [TotalSlots]: 该 Shape 覆盖的最小 CellIndex</summary>
    [NativeDisableUnsafePtrRestriction] public int* AnchorCells;

    // ---- Cell 偏移表 (前缀和) ----
    /// <summary>
    /// CellOffsets[i]           = cell i 在 SoA 数组中的起始索引
    /// CellOffsets[CellCount]   = TotalSlots (= 所有 shape 总数)
    /// [历史注: 旧方案含 DEAD_CELL 桶, per-Cell BVH 方案不再需要]
    /// </summary>
    [NativeDisableUnsafePtrRestriction] public int* CellOffsets;  // [CellCount + 1]

    /// <summary>每桶 Shape 计数 (Phase 0+1 写入, Phase 2 前缀和消费) [CellCount + 1]</summary>
    [NativeDisableUnsafePtrRestriction] public int* CellCounts;

    /// <summary>缓冲区总容量 (含 DEAD_CELL 桶)</summary>
    public int TotalSlots;
    /// <summary>实际网格 cell 数 = GridW × GridH</summary>
    public int CellCount;
    /// <summary>网格宽度 (cell 列数)</summary>
    public int GridW;
    /// <summary>网格高度 (cell 行数)</summary>
    public int GridH;

    Allocator _allocator;

    /// <summary>
    /// 创建瞬态缓冲区。maxShapes 应 >= Shape Archetype 所有 Chunk 的 HWM 总和。
    /// </summary>
    public static TransientAABBBuffer Create(
        int gridW, int gridH, int maxShapes, Allocator allocator);

    /// <summary>释放所有原生内存。</summary>
    public void Dispose();

    /// <summary>帧开始时调用, 仅重置 CellCounts 和 TotalSlots, 不释放内存。</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Reset();

    /// <summary>若 shape 数超过当前容量, Dispose + 重新 Create。</summary>
    public void EnsureCapacity(int requiredSlots, int requiredCells);
}
```

### 3.2 存储精度说明

`MinX/MinY/MaxX/MaxY` 使用 `int` (32-bit) 存储量化后的 FP 坐标。对 2D BroadPhase 重叠检测, Q16.16 精度已绰绰有余。量化规则:
- `MinX = (int)(fp.RawValue >> QUANTIZE_SHIFT) - 1` (向下取整 - 1, 保守扩展)
- `MaxX = (int)(fp.RawValue >> QUANTIZE_SHIFT) + 1` (向上取整 + 1, 保守扩展)

量化将 64-bit FP 压缩为 32-bit int, 使 Phase 4 的 SIMD `int4` 比较成为可能 (128-bit NEON 一次比较 4 对)。

### 3.3 辅助数据结构

```csharp
/// <summary>
/// 每个 ShapeInstance Chunk 的 Phase 0+1 输出, 供 Phase 3 Scatter 消费。
/// 按 Chunk 索引分配, 帧间复用。
/// 多重插入: 一个 Shape 跨 K 个 Cell 时产生 K 条记录, Count 统计总记录数。
/// 容量 = MaxRecordsPerChunk (>= HWM × MaxCellSpan, 通常 HWM × 2 足够)。
/// </summary>
public unsafe struct ChunkTempBuffer
{
    /// <summary>量化世界 AABB [MaxRecords]</summary>
    public int* MinX, MinY, MaxX, MaxY;
    /// <summary>网格 cell index 或 DEAD_CELL [MaxRecords]</summary>
    public int* CellIndices;
    /// <summary>打包 Shape 标识 [MaxRecords]: EntityIndex(24bit) | SlotIndex(8bit)</summary>
    public int* PackedShapeIds;
    /// <summary>碰撞类别位 [MaxRecords]</summary>
    public uint* FilterCat;
    /// <summary>碰撞掩码位 [MaxRecords]</summary>
    public uint* FilterMask;
    /// <summary>锚 Cell 索引 [MaxRecords]: 该 Shape 覆盖的最小 CellIndex</summary>
    public int* AnchorCells;
    /// <summary>当前已写入的记录数 (含多重插入的重复记录)</summary>
    public int Count;
}

/// <summary>
/// 每个 Chunk 的 cell 计数 (稀疏表示)。
/// 同一 ShapeInstance Chunk 的 shape 空间局部性强, 通常仅覆盖 3–5 个 cell。
/// </summary>
public struct ChunkCellEntry
{
    /// <summary>网格 cell 索引 (或 DEAD_CELL = CellCount)</summary>
    public int CellIndex;
    /// <summary>本 Chunk 中落入该 cell 的 shape 数</summary>
    public int Count;
    /// <summary>主线程同步后填入: 该 Chunk 在该 cell 中的写入起始偏移</summary>
    public int WriteBase;
}
```

#### 辅助数组汇总

| 数组 | 维度 | 生命周期 | 用途 |
|------|------|---------|------|
| `chunkTemps[]` | ChunkCount × MaxRecords × 40B | 帧间复用 | Phase 0+1 → Phase 3 传递 (含 AnchorCell) |
| `chunkCellEntries[]` | ChunkCount × ~8 | 帧间复用 | 稀疏 cell 计数 + writeBase |
| `globalCellCounts[]` | CellCount + 1 | 每帧重置 | 合并后的全局 cell 计数 |
| `CellOffsets[]` | CellCount + 2 | 在 Buffer 中 | 前缀和 (Phase 4 索引) |

### 3.4 每条记录存储量

| 字段 | 大小 | 贡献模块 | 用途 |
|------|------|---------|------|
| MinX | 4B | M02 | 量化 AABB |
| MinY | 4B | M02 | 量化 AABB |
| MaxX | 4B | M02 | 量化 AABB |
| MaxY | 4B | M02 | 量化 AABB |
| PackedShapeIds | 4B | M02 | EntityIndex(24bit)+SlotIndex(8bit), 回溯 Body Entity + Shape Slot |
| CategoryBits | 4B | M01 | Phase 4 快速 Filter |
| MaskBits | 4B | M01 | Phase 4 快速 Filter |
| AnchorCells | 4B | M02 | 多重插入去重 |
| **合计** | **32B/record** | | |

**注**: 多重插入下, 一个 Shape 可能产生多条记录 (每覆盖一个 Cell 一条)。Buffer 总大小 = 记录总数 × 32B, 而非 Shape 数 × 32B。典型膨胀率 ~16%, 即 10K shapes → ~11,600 records → ~362 KB。

对比 ECS 侧文档的 20B/entity (无 Filter, 无 AnchorCell) — 物理侧多出 12B 用于快速 Filter 预检和多重插入去重。

### 3.5 内存布局可视化

```
TransientAABBBuffer (SoA, 按 cell 分段, 含多重插入记录):
[历史参考, 仅用于调试可视化和首帧全量建树]

偏移 0                                                      TotalSlots-1
│                                                                     │
▼  Cell 0         Cell 1         Cell 2   ...  Cell N-1               ▼
├───────────────┬───────────────┬────────┬────┬──────────────────────┤
│  14 records   │  20 records   │  9 rec │....│  17 rec              │
│  (含 2 个跨   │  (含 3 个跨    │        │    │                      │
│   Cell 重复)  │   Cell 重复)   │        │    │                      │
├───────────────┴───────────────┴────────┴────┴──────────────────────┤

MinX:           [int][int]...[int]   ← 11.6K × 4B = 46.4 KB
MinY:           [int][int]...[int]   ← 46.4 KB
MaxX:           [int][int]...[int]   ← 46.4 KB
MaxY:           [int][int]...[int]   ← 46.4 KB
PackedShapeIds: [int][int]...[int]   ← 46.4 KB  (EntityIdx:24|SlotIdx:8)
CategoryBits:   [uint]...[uint]      ← 46.4 KB
MaskBits:       [uint]...[uint]      ← 46.4 KB
AnchorCells:    [int][int]...[int]   ← 46.4 KB  (多重插入去重)
                                      ──────────
                                      合计: ~371 KB (10K shapes, ~16% 膨胀)

CellOffsets: [0 | 14 | 34 | 43 | ... | 11600]
              ↑                              ↑
             cell 0                     TotalSlots

[历史注: 旧方案含 DEAD_CELL 桶用于存放 Static/Sleeping Shape,
 per-Cell BVH 方案不再需要 DEAD_CELL 桶]
```

---

## 第四章: 四阶段管线概览

详细 Job 代码见 [BroadPhaseJobs.md](../M02/BroadPhaseJobs.md)。本章仅概述数据流和融合优化论证。

### 4.1 管线概览

```
  Phase 0+1              主线程同步           Phase 3                Phase 4
 (并行/SI Chunk)          (串行)           (并行/SI Chunk)        (并行/Cell)
┌──────────────┐    ┌──────────────┐    ┌───────────────┐    ┌─────────────────┐
│ CountCompute │    │ 合并 counts  │    │ Scatter:      │    │ OverlapTest +   │
│ (SI Chunk    │───▶│ 前缀和       │───▶│ Temp → Buffer │───▶│ Gather (融合)    │
│  主轴 + Body │    │ 分配 writeBase│    │ (无原子)       │    │ (SIMD 4-wide)   │
│  Transform   │    └──────────────┘    └───────────────┘    │ → CellNarrowBuf │
│  直接读)     │                                             └─────────────────┘
└──────────────┘
```

### 4.2 Phase 0+1 融合优化论证

Phase 0 (CountCells) 和 Phase 1 (ComputeWorldAABB) **融合为单次遍历**:

```
融合版伪代码 (Shape Archetype 直接读 + 全 int32 SIMD + Filter 毒化):
for slot in [0, HWM):                                       // 全 slot, 不跳过
    alive     = AliveMask.test(slot)                         // 位检测
    posX_q16  = chunk->TransformQ16_PosX[slot]               // SoA 线性读, int32, 同 Chunk
    posY_q16  = chunk->TransformQ16_PosY[slot]               // 无 EntityStore 间接读!
    rotC_q16  = chunk->TransformQ16_RotC[slot]
    rotS_q16  = chunk->TransformQ16_RotS[slot]
    localAABB = chunk->LocalAABB_*[slot]                     // SoA 线性读, int32
    filterCat = math.select(0u, chunk->FilterCat[slot], alive)  // 毒化: 死槽→0
    filterMask= math.select(0u, chunk->FilterMask[slot], alive) // 毒化: 死槽→0

    worldAABB = ComputeWorldAABB_Q16(localAABB, transform)   // int32×int32, NEON 4-wide
    cells     = ComputeCellRange(worldAABB)                  // int32 量化
    anchor    = min(cells)

    for each cell in cells:                                  // 多重发射 (标量, 变长循环)
        temp.write(count++, worldAABB, filter, shapeIdx, cell, anchor)
        AtomicIncrement(CellCounts[cell])
```

融合优势:
- **单次数据遍历**: Shape Archetype Chunk 中所有字段只读一次 (TransformQ16 + LocalAABB + Filter)
- **零间接读**: 不访问 Body ECS Chunk, 不调用 EntityStore.GetInfo
- **全 int32 SIMD**: SoA 读 + AABB 计算均为 int32, NEON int32x4 4-wide
- **减少调度开销**: 2 个 Job 合为 1 个

**生产实现始终使用融合版本。** 分离描述仅为文档清晰性。

### 4.3 与 ECS 侧文档的架构差异

| 方面 | 旧物理方案 (独立 Shape Entity + TransformQ16) | **新方案 (Body+Shape 合并 Entity, 即时 Q16)** |
|------|-----------------------------------------------|----------------------------------------------|
| Phase 0+1 主轴 | Shape Archetype Chunk | **Body+Shape Archetype Chunk (多 Archetype Query)** |
| Transform 来源 | Shape Chunk TransformQ16 直接读 | **Body Chunk PhysTransform 即时量化 Q16** |
| Transform 精度 | Q16.16 int32 (预量化) | **Q31.32 int64 → 即时量化 Q16.16 int32** |
| SIMD 覆盖率 | ~70%+ (全 int32, 4-wide) | **~65%+ (量化 int64→int32 + AABB int32)** |
| 无效 slot 处理 | Filter 毒化 | **Filter 毒化 (不变)** |
| Buffer 字段 | 8×4B = 32B (ShapeIndices) | **8×4B = 32B (PackedShapeIds)** |
| Phase 4 Gather | Shape Chunk 读 + EntityStore 间接读 Body Transform | **同 Entity Chunk 直读, 零跨 Entity 间接** |
| 额外系统 | ShapeTransformSyncSystem (~2μs @8核) | **无 (消除)** |
| Shape 标识 | ShapeIndex (int32, Shape Entity 全局索引) | **PackedShapeId (EntityIndex:24 + SlotIndex:8)** |

---

## 第五章: SIMD 分析

### 5.1 Phase 0+1: ~70%+ SIMD (Shape Archetype 直接读 + 全 int32)

| SIMD 要素 | 满足情况 | 说明 |
|-----------|---------|------|
| Shape Chunk SoA 连续读 | **完全** | TransformQ16 + LocalAABB + Filter 同一 Chunk, 全 int32, NEON int32x4 |
| Filter 毒化 | **完全** | `math.select(0u, val, alive)` → NEON `bsl` |
| Body Transform 读 | **消除** | TransformQ16 直接在 Shape Chunk 中, 不访问 Body Chunk |
| 世界 AABB 计算 | **完全 SIMD** | int32 × int32 → NEON `VMUL.S32` 4-wide (旧方案 int64 仅 2-wide) |
| Cell index 计算 | **可 SIMD** | int32 量化 + clamp 均可 4-wide |
| 多重发射循环 | 不可 SIMD | 变长内循环 (1-9 cells), 原子递增, 标量 |

Shape Archetype 将 TransformQ16 (Q16.16 int32) 存储在与 LocalAABB、Filter 相同的 Chunk 中, 消除了旧方案的两个 SIMD 阻断点: (1) EntityStore 间接读 (data-dependent gather); (2) int64 Q31.32 乘法限制 NEON 为 2-wide。全 int32 使 SoA 读取和 AABB 旋转变换均可 NEON int32x4 4-wide 向量化。

**唯一剩余的非 SIMD 部分**: 多重发射变长循环 (每 Shape 覆盖 1-9 个 Cell, 迭代次数不一致) + 原子 CellCounts 递增。这部分占每 slot 耗时的 ~30%。

**TransformSync 开销**: ShapeTransformSyncSystem (步骤 13) 将 Body Q31.32 Transform 量化为 Q16.16 写入 Shape Chunk, 包含 EntityStore 间接读。~2μs @8核, 远小于 BroadPhase SIMD 收益 (~5μs)。

### 5.2 Phase 3: Scatter 的 SIMD 限制

散射操作有 4 个 SIMD 杀手, DEAD_CELL + 预分配区间方案消除了 3 个:

| SIMD 杀手 | 描述 | 无 DEAD_CELL | 有 DEAD_CELL + 预分配 |
|-----------|------|------------|----------------------|
| 条件分支 | `if (needsBroadPhase)` 跳过写入 | **有** | **无** — 全部写入 |
| 散射写 | 目标地址由 cellIndex 决定 | 有 | **有** (不可消除) |
| 原子操作 | 多 Chunk 写同一 cell | **有** (Interlocked.Add) | **无** — 预分配区间 |
| 流压缩 | 压缩有效 shape 序列 | **有** | **无** — 不压实 |

**消除了 3/4 SIMD 杀手, 仅剩散射写不可 SIMD。** 但 Body 亲和性保证同 SI Chunk 的 shape 空间局部性强, 散射写退化为**短段连续写** — 部分恢复写合并效率。

### 5.3 Phase 4: ~100% SIMD (AABB 比较部分)

| SIMD 要素 | 满足情况 | 说明 |
|-----------|---------|------|
| SoA 连续读 | 完全 | MinX/MinY/MaxX/MaxY 各为独立连续数组 |
| 4-wide 比较 | 完全 | NEON `int4` 比较 4 对 AABB → 1 条向量指令 |
| 无分支内层 | 完全 | 比较结果为 `bool4`, 直接掩码判断 |
| 广播模式 | 完全 | shape i 的 AABB 广播到 4 条 lane |

Phase 4 的 AABB 配对检测部分是 **SoA 布局的最大受益者**: 每次内存访问恰好是 4 个连续 `int`, 完美匹配 128-bit NEON 寄存器。

Filter 预检和 Gather 部分 (TryAddPair / EnsureGathered) 为标量路径, 但仅对 AABB 重叠的候选对执行 — 通常仅占总对数的 1–5%。

### 5.4 为什么散射写不能 SIMD

```
slot 0 → cell 3  → dest addr A
slot 1 → cell 3  → dest addr A+28    ← 连续 (同 cell)
slot 2 → cell 7  → dest addr B       ← 跳变 (不同 cell)
slot 3 → cell 3  → dest addr A+56    ← 回到 cell 3
```

目标地址序列是**数据依赖的随机模式**, 无法在编译时确定连续性。ARM NEON 没有 scatter store 指令 (x86 AVX-512 的 `vpscatterdd` 可部分缓解, 但移动端不可用)。Phase 3 始终以标量逐元素写入为主。

---

## 第六章: 性能估算

### 6.1 基准环境

| 参数 | 值 |
|------|-----|
| SoC | Snapdragon 865 |
| 大核 | 4 × Cortex-A77 @ 2.84 GHz |
| 小核 | 4 × Cortex-A55 @ 1.8 GHz |
| L1d / L2 / L3 | 64KB / 256KB / 4MB |
| NEON | 128-bit, 2 ALU pipes |
| 内存带宽 | ~17 GB/s (LPDDR5) |
| Shape 数 | 10,000 |
| 多重插入膨胀率 | ~16% (跨 Cell Shapes) |
| 记录总数 | ~11,600 (含多重插入) |
| Static/Sleeping 比例 | 30% (3K static/sleeping, 7K awake) |
| 网格 | 50 × 50 = 2,500 cells |
| SI Chunk 容量 | 223 shapes/chunk |
| SI Chunk 数 | ~45 |
| Body 数 | ~8,000 (部分 Body 多 Shape) |

### 6.2 各 Phase 耗时

| Phase | 操作 | 带宽 (KB) | 计算量 | 单线程 (μs) | 8 核 (μs)¹ |
|-------|------|----------|--------|-------------|-----------|
| 0+1 (融合) | Count + ComputeWorldAABB + 多重发射 | R:730 W:464⁴ | 10K × ~25 cycle² | 88 | 14 |
| Sync | 合并 + 前缀和 + writeBase | < 5 | ~360 加法 | 1 | 1 |
| 3 | Scatter (random write) | R:464 W:371 | 11.6K × ~10 cycle | 41 | 7 |
| 4 | OverlapTest+AnchorDedup (N²/cell) | R:258 | ~77K pairs × 5 cmp³ | 54 | 9 |
| 4 (Gather) | 去重收集 Shape 数据 | R:~50 W:~50 | ~2K unique × ~100 cycle | 70 | 11 |
| **合计** | | | | **254** | **42** |

¹ 8 核 = 4 大核 + 4 小核, 等效并行因子 ~6.5×
² Phase 0+1: EntityStore 间接读 (~12 cycle) + 世界 AABB 旋转 (~8 cycle) + 多重发射 (~5 cycle/跨 Cell shape)
³ 含多重插入膨胀 (~16%) 的记录数; Phase 4 每对增加 1 次 anchorCell min+compare
⁴ 多重插入使 ChunkTemp 写量增加 ~16%

### 6.3 无效 slot (Filter 毒化, 仅死槽) 额外开销

> **注**: Filter 毒化仅应用于死槽 (AliveMask=0)。Static/Sleeping Body 保留真实 Filter, 正常碰撞。

| 项目 | 数值 |
|------|------|
| 死槽数 (Filter 毒化) | ~800 (8% × HWM) |
| Static/Sleeping Shape | **不毒化**, 正常参与碰撞, 无效对由 MergeContactsJob 过滤 |
| 死槽占 Buffer 空间 | ~800 × 32B = 25 KB |
| Phase 0+1 死槽计算 | 包含在线性 SIMD 中, **不产生额外分支开销** |
| Phase 3 死槽散射写 | 正常散射, 包含在总量中 |
| 死槽 Filter 排除 | `(0 & maskJ) == 0` → 1 cycle, **零额外分支** |
| 总额外开销 (8核) | **~1 μs** (SIMD 均摊, 远小于 tzcnt/DEAD_CELL 方案的分支成本) |

死槽的 25 KB Buffer 空间在写入后被 Filter 检查排除, 不产生任何候选对输出。

### 6.4 无效比例 vs Phase 4 配对膨胀

Filter 毒化下, 死槽分布在正常 Cell 中。AABB 比较包含死槽, 但 Filter 检查排除它们。AABB 比较的膨胀:

```
无效比例 d (仅死槽, ~5-10%):
  每 cell 记录数 n = HWM_total / CellCount (含死槽)
  有效配对数 = alive 对中的重叠对
  死槽 AABB 比较 = 涉及 Filter=0 的对 (被 Filter 排除, 不进入 Gather)

每 cell 有效 shapes = (1-d) × n
AABB 比较总数 = n(n-1)/2 (全部比较, 含死槽)
有效配对占比 ≈ (1-d)²
注: Static/Sleeping 不在此分析中, 它们使用真实 Filter, 其无效对由 MergeContactsJob 处理
```

| 无效比例 d | AABB 比较/cell | 有效配对/cell | 无效比较浪费 |
|-----------|---------------|-------------|------------|
| 0% | 6.0 | 6.0 | 0% |
| 10% | 6.0 | 4.9 | 19% |
| 20% | 6.0 | 3.8 | 36% |
| **30%** | **6.0** | **2.5** | **58%** |
| 50% | 6.0 | 1.5 | 75% |

**关键**: 无效 AABB 比较是 SIMD 4-wide 均摊的, 每 4 对仅需 1 条向量指令。30% 无效时, Phase 4 的 AABB 比较增加 ~58% 计算量, 但 SIMD 将其压缩为 ~15% 实际耗时增加。与 tzcnt 分支惩罚 (每次 miss ~15 cycle pipeline flush) 或 DEAD_CELL 桶管理开销相比, 总体仍更优。

### 6.5 多重插入额外开销

| 项目 | 无多重插入 (单 Cell) | 有多重插入 (+16%) |
|------|---------------------|-------------------|
| 记录总数 | 10,000 | 11,600 (+16%) |
| Buffer 内存 | 320 KB | 371 KB (+16%) |
| Phase 0+1 写量 | 400 KB | 464 KB (+16%) |
| Phase 3 散射量 | 640 KB | 742 KB (+16%) |
| Phase 4 配对数 | ~6.3K | ~7.7K (+22%)¹ |
| Phase 4 去重开销 | 无 | +1 cmp/pair (~0.5 μs @8核) |
| **端到端 (8核)** | **~38 μs** | **~42 μs (+10.5%)** |

¹ 多重插入使部分 Cell 内记录数增加, N² 配对数非线性增长

**结论**: 多重插入的额外开销约 4μs (10.5%), 远小于锚点+邻域方案的 6.7× 配对数膨胀或宽松网格的 3.8× 膨胀。

### 6.6 与持久化 AABB 方案的性能对比

| 指标 | 持久化 AABB (SI Chunk 字段) | TransientAABBBuffer (含多重插入) |
|------|---------------------------|--------------------------------|
| SI Chunk 容量 | 183 / chunk (89B/shape) | 223 / chunk (73B/shape) (**+21.9%**) |
| SI Chunk 数 (10K shapes) | 55 | 45 (**-18.2%**) |
| AABBSync 系统 | 需要 (~10 μs @8核) | 不需要 (**消除**) |
| BroadPhase 读 AABB | 从 SI Chunk 读 (16B/shape) | 从 SoA Buffer 读 (16B/shape, SIMD 友好) |
| Phase 4 缓存行为 | 列存混合 | **纯 SoA**, 完美匹配 NEON 128-bit |
| 跨 Cell Shape 处理 | 需额外方案 | **多重插入, 自包含** |
| BroadPhase 端到端 (8核) | ~48 μs (估) | ~42 μs (**-12.5%**) |

---

## 第七章: 生命周期与集成

### 7.1 BroadPhaseSystem 持有 TransientAABBBuffer

```csharp
/// <summary>
/// BroadPhase 系统: 持有 TransientAABBBuffer 和辅助数组, 每步执行四阶段管线。
/// 实现 IEcsSystem 接口, 由 PhysicsSystemGroup 调度。
/// </summary>
public unsafe struct BroadPhaseSystem : IEcsSystem
{
    TransientAABBBuffer _buffer;

    // 辅助数组 (帧间复用)
    ChunkTempBuffer* _chunkTemps;
    ChunkCellEntry* _chunkCellEntries;
    int* _chunkCellEntryCounts;
    int* _globalCellCounts;

    /// <summary>
    /// OnCreate: 分配 TransientAABBBuffer (按峰值 shape 数) 和辅助数组。
    /// </summary>
    public void OnCreate(EcsWorld world);

    /// <summary>
    /// OnUpdate: Reset → Phase 0+1 → Sync → Phase 3 → Phase 4 → 输出 CellNarrowBuffers。
    /// </summary>
    public void OnUpdate(EcsWorld world, ref JobHandle dependency);

    /// <summary>OnDestroy: Dispose 所有原生内存。</summary>
    public void OnDestroy(EcsWorld world);
}
```

### 7.2 帧间复用策略

```
帧 N:                        帧 N+1:
┌───────────────────┐        ┌───────────────────┐
│ Reset()            │        │ Reset()            │
│ (CellCounts清零)   │        │ (CellCounts清零)   │
├───────────────────┤        ├───────────────────┤
│ Phase 0+1: Fill    │        │ Phase 0+1: Fill    │  ← 覆写上帧数据
│ Phase 2: PrefixSum │        │ Phase 2: PrefixSum │
│ Phase 3: Scatter   │        │ Phase 3: Scatter   │
├───────────────────┤        ├───────────────────┤
│ Phase 4: Read      │        │ Phase 4: Read      │
│ (OverlapTest+Gather)│       │ (OverlapTest+Gather)│
├───────────────────┤        ├───────────────────┤
│ NarrowPhase: Read  │        │ NarrowPhase: Read  │
│ (CellNarrowBuffer) │        │ (CellNarrowBuffer) │
├───────────────────┤        ├───────────────────┤
│ 帧结束: 不释放     │        │ 帧结束: 不释放     │
│ 内存保持分配       │        │ 内存保持分配       │
└───────────────────┘        └───────────────────┘
```

- **Create**: 在 `BroadPhaseSystem.OnCreate` 中一次性分配, 容量按峰值记录数 (shape × 1.25 膨胀系数) 设定
- **Reset**: 每帧开头重置 CellCounts 和 TotalSlots, 不释放底层内存
- **扩容**: 若记录数超过 `TotalSlots`, 在 `OnUpdate` 开头 EnsureCapacity (Dispose + 重新 Create)
- **Dispose**: 在 `BroadPhaseSystem.OnDestroy` 中释放

### 7.3 辅助数组帧间复用

ChunkTempBuffer 和 ChunkCellEntry 数组同样帧间复用:

```
SI Chunk 数变化 (新 Chunk 创建/释放) 时:
  1. 检测 SI ChunkCount > 已分配 ChunkTempBuffer 数量
  2. 释放旧辅助数组
  3. 重新分配 (按 SI ChunkCount × 1.5 倍预留)
  4. 通常整个运行期间只扩容 1–2 次
```

### 7.4 数据流总图

```
Body+Shape Archetype Chunks (CircleBody, PolygonBody, CapsuleBody, ...)
│  PhysTransform (即时 Q16 量化) + ShapeBP_N 在同一 Chunk (零间接读)
│  ↓ [CountComputeJob] Phase 0+1 (per-Chunk 并行, 多 Archetype Query, Per-Slot)
│     多重插入: 跨 Cell Shape 向每个覆盖 Cell 发射记录
│     记录 PackedShapeId = EntityIndex(24) | SlotIndex(8)
│
├→ CellCounts[CellCount+1] (原子递增, 含多重插入膨胀)
├→ ChunkTemps[chunkIdx] (worldAABB + Filter + ShapeIdx + cellIndex + anchorCell)
│
│  ↓ [PrepareScatterOffsets] Phase 2 (主线程, <1μs)
│  CellOffsets[] = prefix_sum(CellCounts)
│  Per-chunk writeBase 分配
│
│  ↓ [ScatterJob] Phase 3 (per-Chunk 并行, 预分配区间, 无原子)
│  TransientAABBBuffer (SoA: MinX/Y, MaxX/Y, PackedShapeIds, CategoryBits, MaskBits, AnchorCells)
│
│  ↓ [OverlapTestWithGatherJob] Phase 4 (per-Cell 并行, SIMD 4-wide)
│  + TransientAABBBuffer (AABB + Filter + AnchorCell: 快速配对 + 去重)
│  + PackedShapeId → EntityIndex + SlotIndex → 同一 Entity Chunk 直读
│    (*Geo_N + ShapeMat_N + ShapeBP_N + PhysTransform, 零跨 Entity 间接读)
│  AnchorCell 所有权: 仅当 min(anchor_i, anchor_j) == currentCell 时报告
│
└→ TransientNarrowPhaseBuffers (per-Cell CellNarrowBuffer, L1 驻留)
   ↓ [NarrowPhasePerCellJob] per-Cell 并行 → ContactStore
```

### 7.5 数据流量汇总 (10K shapes, ~16% 多重插入膨胀, 30% static/sleeping)

| 阶段 | 读取 | 写入 | 带宽 |
|------|------|------|------|
| Phase 0+1 | Shape Chunk: TransformQ16+AABB+Filter ≈ 400 KB (同 Chunk, 零间接读) | ChunkTemp ≈ 464 KB¹ | ~864 KB |
| Phase 2 (Sync) | ChunkCellEntries ≈ 4 KB | CellOffsets + WriteBase ≈ 14 KB | ~18 KB |
| Phase 3 | ChunkTemp ≈ 464 KB | Buffer SoA ≈ 371 KB | ~835 KB |
| Phase 4 (AABB) | Buffer SoA ≈ 258 KB² | — | ~258 KB |
| Phase 4 (Gather) | Shape Archetype (Geometry+Surface+Filter) + EntityStore ≈ 50 KB | CellNarrowBuffer ≈ 50 KB | ~100 KB |
| **合计** | | | **~2.3 MB** |

¹ 多重插入使 ChunkTemp 写量膨胀 ~16% (跨 Cell Shape 多次写入)
² Phase 4 读取含 AnchorCells 数组 (11.6K × 4B = 46 KB)
