# PerCellBVH (持久 per-Cell BVH 碰撞管线)

> 所属模块: [M02 PolygonCollision](../Module_02_PolygonCollision.md)  
> 目标文件: `BroadPhase/PerCellBVH.cs`, `BroadPhase/CellBVHTree.cs`  
> 关联: [BroadPhaseJobs.md](BroadPhaseJobs.md) (BroadPhase Jobs), [CellTrackerStore](../Infrastructure/CellTrackerStore.md) (per-Shape Cell 跟踪)  
> 替代方案: 旧 `NativeBroadPhase.cs` 中的 3 棵 Global DynamicTree + TemporalGrid + CellMicroBvh

---

## 1. 设计理念

### 1.1 核心架构: Grid 减负 + per-Cell 双树 BVH

本框架的 BroadPhase 采用 **Grid + per-Cell 双树 BVH 三层架构**:

```
全局空间
│
├── Grid (均匀网格, 持久)
│     职责: 空间预分割, 将全局 N 个 Shape 切分到多个 Cell
│     每 Cell 平均 D 个 Shape
│
└── per-Cell 双树 BVH (每 Cell 两棵 DynamicTree, 持久)
      ├── StaticTree:  仅含 Static Body 的 Shape, 极少 refit
      └── DynamicTree: 仅含 Dynamic/Kinematic Body 的 Shape, 每帧增量更新
      各树高 ≤ log₂(D/2) << log₂(N)
```

**设计动机**: 直接使用全局 BVH (Box2D v3 方案) 在 10K-100K 规模下面临两个问题:

| 问题 | 全局 BVH | Grid + per-Cell 双树 BVH |
|------|---------|--------------------------|
| 树高 | log₂(100K) ≈ 17 | log₂(D/2) ≈ 7 (D=100-200) |
| 每次查询 AABB 比较数 | ~34 | ~14 (**减半以上**) |
| pair-finding 并行性 | 低 (tree 结构修改需串行) | 高 (per-Cell 并行, IJobParallelFor) |
| SIMD 覆盖率 | 低 (树遍历是指针跳转) | Pre-A AABB 计算可 SIMD, BVH 部分标量 |

Grid 的作用不是替代 BVH, 而是**给 BVH 减负**: 将全局问题分解为多个局部问题, 每个局部的 BVH 更矮、查询更快、可并行处理。

### 1.1.1 为什么按 BodyType 分树

与 Box2D v3 类似, 每 Cell 内按 BodyType 分为 Static + Dynamic 两棵树。尽管分树增加了每 moved shape 的查询次数 (2 次 vs 1 次), 其在**后续阶段**的收益足以弥补:

| 收益 | 说明 |
|------|------|
| **Static 对零计算** | 查询时 Static-Static 对**结构性消除** — 只有 moved shapes 查询, static 不查 static 树, 因此不存在该组合。比 MergeContactsJob 过滤更彻底 |
| **StaticTree 零维护** | Static 不动 → StaticTree 的 proxy 永不 MoveProxy, 树结构完全稳定。DynamicTree 更小, MoveProxy 更快 |
| **NarrowPhase 优化** | Dynamic-Static 对的 static 几何不变, NarrowPhase 可缓存上一帧的 static 侧分离轴/支撑点 → 减少重计算 |
| **Solver 简化** | Static body 质量无穷大, 约束求解退化为单 body 约束 (inverseMass=0), 分开处理可减少分支 |
| **Island 构建** | Static body 不属于 Island。知道 pair 的 BodyType 组合有助于岛图构建逻辑优化 |
| **Contact 持久性** | Dynamic-Static contact 在 static 侧永不过期, contact warming 更有效 |

| 代价 | 说明 |
|------|------|
| 查询开销 | 每 moved shape 2 次树遍历 vs 1 次, 总比较数增加 ~50-70% |
| BodyType 变更 | Dynamic→Static 需 DestroyProxy(DynamicTree) + CreateProxy(StaticTree) |
| 代码复杂度 | 略增 (两组树, 两次查询) |

对于 10K-100K 规模场景, 后续管线 (NarrowPhase + Solver + ContactManagement) 的耗时远大于 BroadPhase。分树在 BroadPhase 增加的 ~30% 开销 (约 +0.7ms @100K) 可被后续管线的优化抵消。

### 1.2 为什么不用 Global BVH

传统 Box2D v3 使用 3 棵全局 DynamicTree (Static/Kinematic/Dynamic) 同时服务 pair-finding 和 WorldQuery。本框架不采用此方案, 原因:

| 方面 | Global BVH | per-Cell 双树 BVH |
|------|-----------|-------------------|
| pair-finding | O(M log N), M=moved, N=total | O(2M log(D/2)), D << N, 净更快 |
| WorldQuery | O(log N) | Grid DDA + O(2 log(D/2)) (**更快**, 因 D << N) |
| CCD | O(log N) | Grid walk + O(2 log(D/2)) |
| 并行性 | tree 修改串行 | per-Cell 并行 |
| BodyType 分离 | 3 棵全局树 | per-Cell 各 2 棵树 (Static + Dynamic) |
| 概念统一 | pair-finding 和 WorldQuery 用不同路径 | **单一结构服务所有用途** |

**per-Cell 双树 BVH 在所有用例中都不弱于 Global BVH, 且 Grid 减负 + BodyType 分离使查询更高效。**

### 1.3 为什么不用纯 N² SIMD

之前考虑过 Phase B 使用暴力 N² AABB 比较 (SIMD int4 4-wide)。分析如下:

```
N² 每 Cell 配对数 = C(D, 2) = D(D-1)/2

D=10:   C(10,2) = 45 对      ← N² 更快 (SIMD 均摊)
D=25:   C(25,2) = 300 对     ← 交叉点
D=50:   C(50,2) = 1225 对    ← BVH 快 ~54%
D=100:  C(100,2) = 4950 对   ← BVH 快 ~73%
D=200:  C(200,2) = 19900 对  ← N² 灾难, BVH 快 ~85%
```

本框架需支持 10K-100K entities, 在高密度场景中 D > 100 是常态。N² 的 O(D²) 增长在 D > 25 时变得不可接受。

---

## 2. 架构设计

### 2.1 数据结构全景

```
PhysicsWorld
    ├── Grid (持久均匀网格)
    │     ├── CellSize, GridW, GridH
    │     ├── per-Cell StaticTree[CellCount]   ← 持久 BVH (Static Body shapes)
    │     ├── per-Cell DynamicTree[CellCount]  ← 持久 BVH (Dynamic/Kinematic Body shapes)
    │     └── TransientAABBBuffer              ← 帧瞬态, 调试/辅助用途
    │
    ├── CellTrackerStore (SideStore)
    │     └── per-Shape: ProxyKeys[4] + CellCount + TreeType
    │
    ├── Body Chunks (ECS)
    │     └── PhysTransform + *Geo_N + Body5
    │
    └── Companion Chunks
          └── ShapeBP + ShapeMat + ShapeCold
              ShapeCold.CellTrackerId → CellTrackerStore 索引
```

### 2.2 per-Cell 双树 BVH

```csharp
/// <summary>
/// 持久 per-Cell 双树 BVH 数组。每个 Grid Cell 拥有 Static + Dynamic 两棵 DynamicTree。
/// StaticTree: 仅含 Static Body 的 Shape, 极少修改, 树结构高度稳定。
/// DynamicTree: 仅含 Dynamic/Kinematic Body 的 Shape, 每帧增量更新。
/// 每棵树的 proxy 存储 FatAABB + ProxyData (64-bit: PackedShapeId + AnchorCell)。
/// 双树统一服务 pair-finding、WorldQuery、CCD 三种用途。
/// </summary>
public unsafe struct PerCellBVHArray : IDisposable
{
    /// <summary>每 Cell 一棵 StaticTree [CellCount], 仅含 Static Body shapes</summary>
    public NativeDynamicTree* StaticTrees;
    
    /// <summary>每 Cell 一棵 DynamicTree [CellCount], 仅含 Dynamic/Kinematic Body shapes</summary>
    public NativeDynamicTree* DynamicTrees;
    
    /// <summary>Grid Cell 总数 = GridW × GridH</summary>
    public int CellCount;
    
    /// <summary>Grid 宽度 (列数)</summary>
    public int GridW;
    
    /// <summary>Grid 高度 (行数)</summary>
    public int GridH;
    
    /// <summary>Cell 尺寸 (Q16.16 int32)</summary>
    public int CellSize_Q16;
    
    /// <summary>
    /// 创建 per-Cell 双树 BVH 数组。每 Cell 的 Static/Dynamic 初始容量按场景密度估算。
    /// </summary>
    public static PerCellBVHArray Create(int gridW, int gridH, int cellSize_Q16,
                                         int estimatedStaticPerCell,
                                         int estimatedDynamicPerCell,
                                         Allocator allocator);
    
    /// <summary>释放所有 Cell 的 StaticTree 和 DynamicTree。</summary>
    public void Dispose();
    
    /// <summary>
    /// 根据世界坐标获取 Cell 索引。
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public int GetCellIndex(int worldX_Q16, int worldY_Q16);
    
    /// <summary>
    /// 获取 FatAABB 覆盖的 Cell 范围 [minCX, maxCX] × [minCY, maxCY]。
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void GetCellRange(int fatMinX, int fatMinY, int fatMaxX, int fatMaxY,
                             out int minCX, out int maxCX, out int minCY, out int maxCY);
    
    /// <summary>
    /// 根据 BodyType 选择目标树。Static→StaticTree, Dynamic/Kinematic→DynamicTree。
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public NativeDynamicTree* GetTreeForBodyType(int cellIndex, byte bodyType)
    {
        return (bodyType == BodyType.Static) 
            ? StaticTrees + cellIndex 
            : DynamicTrees + cellIndex;
    }
}
```

### 2.3 FatAABB 在 per-Cell BVH 中的作用

per-Cell BVH 的每个 proxy 使用 **FatAABB** (膨胀 AABB), 而非精确 AABB:

```
FatAABB = WorldAABB + velocity × dt + fixedMargin

作用:
  1. Temporal coherence: 大多数帧内 WorldAABB 仍在 FatAABB 内, 无需 MoveProxy
  2. 帧间查询正确性: WorldQuery 在 Step #09 后调用时, Body 已移动,
     但 FatAABB 膨胀量覆盖了 solver 位移 → 零漏报
  3. CCD 安全性: CCD swept AABB 与 FatAABB 组合, 覆盖全轨迹
```

FatAABB 的代价: pair-finding 时产生略多假阳性 (FatAABB 比真实 AABB 大 → 更多 overlap → NarrowPhase 排除)。假阳性率通常 < 10%, NarrowPhase 精确检测成本可忽略。

---

## 3. 管线集成

### 3.1 S01 BroadPhase: 每帧更新流程 (Pre-A → Phase A → Post-A → Phase B → Overflow Retry)

BroadPhase 管线分为四个正常阶段 + 一个罕见正确性兜底: Pre-A (FatAABB 计算 + Cell diff + ChangedShapes staging) → Phase A (per-Cell BVH 修改) → Post-A (CellTracker slot finalize) → Phase B (Pair-Finding) → Overflow Retry (仅溢出 Cell 同帧扩容重跑)。

```
S01 BroadPhase:

  ┌──────────────────────────────────────────────────────────────────────┐
  │  Pre-A: SIMD 两遍式 FatAABB 计算 + Cell 分配 (不修改 BVH)              │
  │                                                                      │
  │  Pass 1: SIMD 4-wide 全槽 (Burst auto-vectorize, 零分支)              │
  │    对 [0, HWM) 每 4 slot 无分支:                                       │
  │    ① 加载 active 掩码 (alive & !sleeping), 4-wide                     │
  │    ② 即时 Q16 量化 PhysTransform (int64→int32, 展开为标量 shift)       │
  │    ③ 加载 Companion ShapeBP.LocalAABB (SoA 连续, int4 load)           │
  │    ④ abs-rotation AABB 变换 (全 int4: MulQ16 + add/sub)               │
  │    ⑤ 加载旧 FatAABB + Containment 检测 (4-wide 比较)                   │
  │    ⑥ needsUpdate = active & !contained                                │
  │    ⑦ newFatAABB = math.select(old, new, needsUpdate) → 写回          │
  │    ⑧ 记录 updateMask bitmask + 临时 WorldAABB SoA                     │
  │                                                                      │
  │  Pass 2: 标量 Cell diff + 请求发射 (仅 ~20% needsUpdate)              │
  │    遍历 updateMask (tzcnt 快速跳过 contained 组):                      │
  │    ⑨ 读 CellTrackerStore.ProxyKeys/CellIndices → Cell diff            │
  │    ⑩ 分配到 per-Cell 请求 Buffer (atomic append):                      │
  │         Cell ∈ (newCells ∩ oldCells): → Cell.moveList                  │
  │         Cell ∈ (newCells − oldCells): → Cell.createList                │
  │         Cell ∈ (oldCells − newCells): → Cell.destroyList               │
  │    ⑪ 写 ChangedShapes staging: newCellIndices + SourceOldSlots         │
  │                                                                      │
  │  输出: PerCellRequestBuffers + ChangedShapes                           │
  │  临时: ~1.4KB/Chunk stackalloc (WorldAABB SoA + updateMask), L1 内    │
  │  性能: ~60μs @8核 100K shapes (vs 纯标量 ~172μs, -65%)                │
  └──────────────────────────────────────────────────────────────────────┘

  ┌──────────────────────────────────────────────────────────────────────┐
  │  Phase A: per-Cell BVH 修改 (per-Cell 并行, IJobParallelFor)          │
  │                                                                      │
  │  对每个有非空请求列表的 Cell:                                           │
  │    ① 处理 destroyList:                                                │
  │       SelectTree(TreeType).DestroyProxy(proxyKey) for each entry       │
  │    ② 处理 moveList:                                                   │
  │       SelectTree(TreeType).MoveProxy(proxyKey, newFatAABB)             │
  │       → 将 Shape 加入该 Cell 的 MovedShapeList                         │
  │    ③ 处理 createList:                                                 │
  │       proxyKey = SelectTree(TreeType).CreateProxy(newFatAABB, proxyData)│
  │       proxyData = PackedShapeId(32) | AnchorCell(16) | Pad(16)        │
  │       → 写回 CellTrackerStore.ProxyKeys[newSlot] = proxyKey            │
  │       → 将 Shape 加入该 Cell 的 MovedShapeList                         │
  │                                                                      │
  │  输出: 所有 per-Cell StaticTree/DynamicTree 已更新到当前帧 + MovedShapeLists│
  │  线程安全: per-Cell 并行, 每个 Cell 只修改自己的 BVH, 完全独立          │
  │  注: StaticTree 只在 static shape create/destroy 或 BodyType 切换时更新 │
  └──────────────────────────────────────────────────────────────────────┘

  ┌──────────────────────────────────────────────────────────────────────┐
  │  Post-A: CellTrackerStore 汇总 (per-shape, 轻量)                      │
  │                                                                      │
  │  对 ChangedShapes 中的 Shape:                                          │
  │    写 CellIndices[0..newCellCount)                                     │
  │    retained proxy oldSlot → newSlot remap                              │
  │    保留 Phase A create 写入的新 ProxyKey                               │
  │    清理无效 ProxyKey/CellIndex slot → -1                               │
  │    写 CellCount + TreeType                                             │
  │                                                                      │
  │  输出: CellTrackerStore 与 BVH 状态一致                                │
  └──────────────────────────────────────────────────────────────────────┘

  ┌──────────────────────────────────────────────────────────────────────┐
  │  Phase B: Pair-Finding (per-Cell 并行, 双树查询, IJobParallelFor)      │
  │                                                                      │
  │  对每个有 moved shapes 的 Cell:                                        │
  │    对每个 moved shape in Cell.MovedShapeList:                          │
  │                                                                      │
  │      ─── 查询 1: DynamicTree → DD 对 ───                              │
  │      cell.dynamicTree.Query(shape.fatAABB, pairCallback_DD)            │
  │        pairCallback_DD:                                                │
  │          AnchorCell 去重 (从 proxy.proxyData 读 anchorCell)             │
  │          同 Body 自碰撞排除                                            │
  │          Filter 检查 (ShouldCollideFast)                               │
  │          EnsureGathered → CellNarrowBuffer.UniqueShapes                │
  │          写入 buf.DDPairA[ddCount] = a, buf.DDPairB[ddCount] = b       │
  │          ddCount++                                                     │
  │                                                                      │
  │      ─── 查询 2: StaticTree → DS 对 ───                               │
  │      cell.staticTree.Query(shape.fatAABB, pairCallback_DS)             │
  │        pairCallback_DS:                                                │
  │          AnchorCell 去重 (从 proxy.proxyData 读 anchorCell)             │
  │          Filter 检查 (ShouldCollideFast, 无需自碰撞检查)                │
  │          EnsureGathered → CellNarrowBuffer.UniqueShapes                │
  │          写入 buf.DSPairA[dsCount] = a, buf.DSPairB[dsCount] = b       │
  │          dsCount++                                                     │
  │                                                                      │
  │  DD/DS 分离 Buffer 设计: 详见 TransientNarrowPhaseBuffer.md             │
  │  输出: CellNarrowBuffer[]                                             │
  │  若 CellNarrowBuffer 溢出: Complete Phase B → Resize → Retry 溢出 Cell │
  │  Retry 完成后 → NarrowPhasePerCellJob (单 Job 分段处理)                │
  │  注: Static-Static 对**结构性消除** (static 不在 moved 列表中)           │
  └──────────────────────────────────────────────────────────────────────┘
```

### 3.1.1 BVH proxy userData 扩展

BVH proxy 的 userData 从 32-bit 扩展为 64-bit, 在 CreateProxy 时写入:

```
proxyData (long, 64-bit):
  [0:31]  PackedShapeId  — EntityIndex(24) | SlotIndex(8)
  [32:47] AnchorCell     — FatAABB min corner 所在 Cell 的 index (ushort)
  [48:63] Reserved       — 保留 (ushort)
```

Phase B pairCallback 直接从 `proxy.proxyData` 解包 anchorCell, 零 EntityStore 查找。anchorCell 在 Pre-A 中从 `GetCellIndex(newFatAABB.minX, newFatAABB.minY)` 计算, 通过 createList 传递给 Phase A 的 CreateProxy。对于 moveList 中的 proxy, anchorCell 可通过 `UpdateProxyData` 原地更新。

### 3.1.2 PerCellRequestBuffers (帧瞬态)

Pre-A 输出、Phase A 消费的 per-Cell 请求缓冲区:

```csharp
/// <summary>
/// per-Cell BVH 更新请求缓冲区。Pre-A 写入, Phase A 消费。
/// 帧间复用 (Reset 不 Free)。
/// </summary>
public unsafe struct PerCellRequestBuffers : IDisposable
{
    /// <summary>per-Cell destroy 请求 [CellCount]: 需要 DestroyProxy 的 Shape</summary>
    public CellRequestList* DestroyLists;

    /// <summary>per-Cell move 请求 [CellCount]: 需要 MoveProxy 的 Shape</summary>
    public CellRequestList* MoveLists;

    /// <summary>per-Cell create 请求 [CellCount]: 需要 CreateProxy 的 Shape</summary>
    public CellRequestList* CreateLists;

    public int CellCount;
}

/// <summary>
/// 单个 Cell 的请求列表 (append-only, atomic Count)。
/// 每条请求: PackedShapeId(4B) + ProxyKey(4B) + FatAABB(16B) + AnchorCell(2B) + Pad(2B) = 28B
/// </summary>
public unsafe struct CellRequestList
{
    public int* PackedShapeIds;
    public int* ProxyKeys;
    public int* FatMinX, FatMinY, FatMaxX, FatMaxY;
    public ushort* AnchorCells;
    public int Count;
    public int Capacity;
}
```

**双树查询 + DD/DS 分离 Buffer 的后续管线收益** (详见 [TransientNarrowPhaseBuffer.md](TransientNarrowPhaseBuffer.md) 和 [NarrowPhaseJob.md](NarrowPhaseJob.md)):

| 管线阶段 | 混合树 + 混合 Buffer (旧) | 双树 + 分离 DD/DS Buffer (新) |
|---------|------------------------|----------------------------|
| **BroadPhase 写入** | 统一 PairA/PairB + PairType byte | DDPairA/B 和 DSPairA/B 分离写入, **零额外字段** |
| **NarrowPhase** | 单循环 + if(isStatic) 分支 | 单 Job 分段: DD 循环 → DS 循环, **零分支** |
| **DS 特化** | 需 if 分支选择路径 | 纯 DS 段循环, Static 侧几何缓存复用, 减少 GJK/SAT |
| **MergeContactsJob** | 需过滤 Static-Static (~9%) | **无 SS 对** (结构性消除) |
| **TGS Solver** | 统一约束处理 | DS constraint: inverseMass_B=0, 约束退化为单体, 可 SIMD 特化 |
| **Island 构建** | 需判断 body type 排除 static | DS pair 天然不加入 island graph |
| **Contact Warming** | 统一 warming | DS contact 的 static 侧 anchor 稳定, warming 质量更高 |

### 3.2 旧 4-Phase Pipeline 已废弃

旧方案的 Phase 0-3 (CountCompute → PrefixSum → Scatter → N² SIMD OverlapTest) 和 TransientAABBBuffer **已完全由 Pre-A + Phase A + Post-A + Phase B 替代**, 不再是管线核心路径。

| 旧 Phase | 新对应 | 状态 |
|----------|-------|------|
| Phase 0+1 (全量 AABB 计算 + Cell 分配) | **Pre-A** (增量 FatAABB 计算 + Cell 请求分配) | 替代 |
| Phase 2 (前缀和) | 不需要 | 废弃 |
| Phase 3 (散射到 TransientAABBBuffer) | 不需要 (BVH 持久) | 废弃 |
| Phase 4 (N² AABB SIMD → pairs) | **Phase B** (per-Cell BVH Query → pairs) | 替代 |

TransientAABBBuffer 仅保留用于**调试可视化**和**初始全量建树** (首帧), 不再用于每帧 pair-finding。Grid 的角色从"全量重建的帧瞬态空间索引"变为"持久的空间分区", Cell 边界固定, 仅 BVH 内容随 Shape 移动增量更新。

旧 Phase 0-3 的详细代码和分析保留在 [BroadPhaseJobs.md](BroadPhaseJobs.md) 附录中作为历史参考。

### 3.3 WorldQuery (帧间, 用户 API)

```csharp
/// <summary>
/// 射线查询。DDA 遍历 Grid Cell, per-Cell 双树 BVH 精筛。
/// 可在帧间任意时刻调用。FatAABB 保证零漏报。
/// 每 Cell 查询 StaticTree + DynamicTree, 合并结果取最近命中。
/// </summary>
public void RayCast(in FVector2 origin, in FVector2 direction, FP maxDistance,
                    in FixedQueryFilter filter, out RayCastHit hit)
{
    // ① DDA 初始化: 计算射线起点所在 Cell, 步进方向
    // ② 沿射线逐 Cell 遍历:
    //    cell.staticTree.RayCast(ray, maskBits, queryCallback)
    //    cell.dynamicTree.RayCast(ray, maskBits, queryCallback)
    //    queryCallback:
    //      ShouldQueryHit(filter, shapeCat/Mask)
    //      PackedShapeId → EntityStore → Body Chunk + Companion
    //      精确 RayCast vs Geometry (GeometryFunc)
    //      记录最近命中 (两棵树的结果合并取 min t)
    // ③ 当射线超出 Grid 或达到 maxDistance → 停止
    // ④ 返回最近命中
}

/// <summary>
/// AABB 区域查询。确定覆盖 Cell → per-Cell 双树 BVH 查询。
/// 每 Cell 查询 StaticTree + DynamicTree, 合并结果。
/// </summary>
public int OverlapAABB(in AABB queryAABB, in FixedQueryFilter filter,
                       ShapeHandle* results, int maxResults)
{
    // ① 计算 queryAABB 覆盖的 Cell 范围 [minCX..maxCX] × [minCY..maxCY]
    // ② 对每个 Cell:
    //    cell.staticTree.Query(queryAABB, overlapCallback)
    //    cell.dynamicTree.Query(queryAABB, overlapCallback)
    //    overlapCallback:
    //      ShouldQueryHit + 去重 (跨 Cell Shape 可能重复命中)
    // ③ 返回结果
}
```

**正确性保证**:
- per-Cell BVH 使用 FatAABB (膨胀 AABB)
- 即使 Body Transform 在 Step #09 后变化, FatAABB 仍然覆盖 Shape 的真实位置
- WorldQuery 查询 FatAABB → 可能多报 (false positive) → 精确几何测试排除
- 零漏报 (false negative) ✓
- StaticTree + DynamicTree 双树查询覆盖所有 BodyType 的 Shape

### 3.4 CCD (Step #10)

```csharp
/// <summary>
/// CCD 查找候选 Shape。使用 Grid Cell 遍历 + per-Cell 双树 BVH 查询。
/// 与 Box2D v3 的 CCD 逻辑完全一致, 仅查询路径变为 Grid→per-Cell 双树 BVH。
/// Bullet body 需同时查询 StaticTree (可能撞墙) 和 DynamicTree (可能撞其他 dynamic)。
/// </summary>
void FindCCDCandidates(in AABB sweptAABB, int bulletBodyIndex,
                       ref NativeList<int> candidates)
{
    // ① 计算 sweptAABB 覆盖的 Cell 范围
    // ② 对每个 Cell:
    //    cell.staticTree.Query(sweptAABB, ccdCallback)
    //    cell.dynamicTree.Query(sweptAABB, ccdCallback)
    //    ccdCallback:
    //      排除 bullet 自身 Body 的 Shape
    //      排除 Sensor
    //      收集候选 PackedShapeId
    // ③ 去重 (跨 Cell Shape 可能重复命中)
}
```

CCD 在 Step #10 运行, 此时 per-Cell DynamicTree 已在 Step #01 Phase A 更新完毕, StaticTree 保持不变。BVH 反映的是当前帧 pre-solver 位置 + FatAABB margin。与 Box2D v3 的 CCD 查询时序完全一致 (都在 broadphase 更新之后、下帧之前)。

### 3.5 BodyType 变更处理

```csharp
/// <summary>
/// 当 Body 的 BodyType 发生变更 (如 Dynamic → Static) 时,
/// 所有 Shape 需从旧树迁移到新树。
/// 在 Phase A 之前处理 (pre-Phase A, 单帧完成)。
/// </summary>
void HandleBodyTypeChange(int entityIndex, byte oldType, byte newType)
{
    // 对该 Body 的每个 Shape:
    //   ① 读 CellTrackerStore → 获取所有 Cell 的 ProxyKeys
    //   ② 对每个 Cell:
    //        oldTree = GetTreeForBodyType(cellIdx, oldType)
    //        oldTree.DestroyProxy(proxyKey)
    //        newTree = GetTreeForBodyType(cellIdx, newType)
    //        newProxyKey = newTree.CreateProxy(fatAABB, packedShapeId)
    //   ③ 更新 CellTrackerStore.ProxyKeys + CellIndices + CellCount + TreeType
}
```

该操作每次 BodyType 变更执行一次, 频率极低 (通常每帧 0-5 次)。

---

## 4. 跨 Cell 迁移详解

### 4.1 迁移触发条件

```
Shape 的 FatAABB 覆盖的 Cell 集合发生变化时触发迁移。

判断方式:
  oldCells = GetCellRange(oldFatAABB)  // 从 ShapeCold 读旧 FatAABB
  newCells = GetCellRange(newFatAABB)  // 从新 WorldAABB + margin 计算
  
  if oldCells == newCells:
    → 无迁移, 仅 MoveProxy 更新 AABB (或跳过, 如果 oldFatAABB 包含 newWorldAABB)
  else:
    → 部分 Cell 需要 DestroyProxy + CreateProxy
```

### 4.2 迁移操作 (标准 BVH 增删, 仅 DynamicTree)

```
Dynamic Shape X 的 FatAABB 从覆盖 [A, B, C] 变为覆盖 [B, C, D]:

操作 (均在 DynamicTree 上, Static Shape 不移动故不迁移):
  Cell A: DynamicTree[A].DestroyProxy(proxyKey_A)           // O(log D_dyn)
  Cell B: DynamicTree[B].MoveProxy(proxyKey_B, newFatAABB)  // O(log D_dyn)
  Cell C: DynamicTree[C].MoveProxy(proxyKey_C, newFatAABB)  // O(log D_dyn)
  Cell D: proxyKey_D = DynamicTree[D].CreateProxy(...)      // O(log D_dyn)

更新 CellTrackerStore:
  ProxyKeys = [-1, proxyKey_B, proxyKey_C, proxyKey_D]
  CellCount = 3

这是标准 BVH 操作, 与 Shape 增删行为相同。
注: D_dyn < D_total, 因为 StaticTree 独立, DynamicTree 更矮, 迁移更快。
```

### 4.3 迁移频率估算

```
典型场景 (100K shapes, CellSize=4m):
  FatAABB margin ≈ 0.5m (velocity * dt + fixed margin)
  FatAABB 比 WorldAABB 大 ~1m (每边 0.5m)
  
  Shape 每帧移动量: ~0.05-0.5m (60fps 下)
  FatAABB 覆盖范围: ~1m margin
  Shape 需要跨 Cell 的条件: 移动量 > FatAABB margin 在 Cell 边界处的余量
  
  典型跨 Cell 频率: ~5-10% of moved shapes per frame
  100K × 70% moved × 8% 跨 Cell = ~5,600 次迁移/帧
  每次迁移: ~2 × O(log D) ≈ ~2 × 8 × 5 cycle = 80 cycle
  总: 5,600 × 80 = 448K cycle ≈ 158μs 单线程
  
  注: 迁移是 per-shape 操作, 可按 Cell 并行化
```

---

## 5. 可行性分析

### 5.1 pair-finding (帧内碰撞检测)

| 指标 | 值 | 备注 |
|------|-----|------|
| 方式 | per-Cell DynamicTree 增量 + moved shape 双树查询 | |
| 复杂度 | O(M × 2 × log(D/2)) per-frame | M=moved shapes, D/2=per-tree density |
| 100K 估算 | ~70K moved × 2 × log₂(50) × 10 cycle ≈ 8.4M cycle ≈ 3.0ms | 单线程, D_s=D_d=50 |
| 8核并行 | ~460μs | per-Cell 并行 |
| FatAABB 假阳性 | <10% | NarrowPhase 精确测试排除, 开销可忽略 |
| Static-Static 对 | **0** (结构性消除) | 比混合树减少 ~9% 无效对 |
| 与 Box2D v3 差异 | 树高更低 (log(D/2) vs log N), 同样按 BodyType 分树 | 架构一致 |
| **可行性** | **✓ 满足** | |

### 5.2 WorldQuery (帧间 RayCast/OverlapAABB/ShapeCast)

| 指标 | 值 | 备注 |
|------|-----|------|
| 方式 | Grid DDA + per-Cell 双树查询 | |
| RayCast 复杂度 | O(L/CellSize × 2 × log(D/2)) | L=射线长度, 每 Cell 查两棵树 |
| 短射线 (1m) | ~1 Cell × 2 × 6 AABB test ≈ ~0.04μs | |
| 长射线 (100m) | ~25 Cell × 2 × 6 AABB test ≈ ~1.0μs | |
| OverlapAABB | O(K × 2 × log(D/2)) | K=覆盖 Cell 数 |
| 帧间正确性 | FatAABB 保证零漏报 | 膨胀量覆盖 solver 位移 |
| 跨 Cell Shape 去重 | 需要 (同一 Shape 在多个 Cell 有 proxy) | bloom filter 或 seen-set |
| **可行性** | **✓ 满足** | FatAABB 保证正确性 |

### 5.3 CCD (Step #10 连续碰撞检测)

| 指标 | 值 | 备注 |
|------|-----|------|
| 方式 | swept AABB → Grid Cell → per-Cell 双树查询 | |
| 时序 | Step #01 DynamicTree 更新后, Step #10 查询 | 与 Box2D v3 一致 |
| 数据新鲜度 | pre-solver 位置 + FatAABB margin | 安全 (同 Box2D v3) |
| 典型开销 | 5 bullet × 5 Cell × 2 × 6 test = 300 ops ≈ ~1.1μs | |
| 去重 | 需要 (跨 Cell 候选) | |
| **可行性** | **✓ 满足** | 与 Box2D v3 CCD 逻辑一致 |

### 5.4 Shape 增删

| 操作 | 流程 | 复杂度 |
|------|------|--------|
| AddShape (Dynamic) | 计算 FatAABB → 确定 Cells → per-Cell DynamicTree.CreateProxy × K → 分配 CellTrackerStore | O(K × log D_dyn) |
| AddShape (Static) | 同上, 目标为 StaticTree | O(K × log D_stat) |
| RemoveShape | 读 CellTrackerStore → per-Cell TargetTree.DestroyProxy × K → 释放 CellTrackerStore | O(K × log D_tree) |
| **可行性** | **✓ 满足** | 标准 BVH 操作, 与 Box2D v3 CreateProxy/DestroyProxy 相同 |

### 5.5 Sleep/Wake

| 场景 | 处理 |
|------|------|
| Body 进入 Sleep | Shape 保留在 per-Cell DynamicTree 中 (不移除), FatAABB 不再更新 |
| Body 被唤醒 | 下帧 Step #01 Phase A 检测到 moved → 更新 FatAABB + MoveProxy |
| Sleeping Body 的 WorldQuery | 可查询 (proxy 仍在 DynamicTree 中, FatAABB 覆盖真实位置) |
| **可行性** | **✓ 满足** | 与 Box2D v3 相同: sleeping body 保留 BVH proxy |

### 5.6 Body 类型变更 (Dynamic → Static 等)

| 场景 | 处理 |
|------|------|
| Dynamic → Static | per-Cell: DynamicTree.DestroyProxy → StaticTree.CreateProxy。详见 §3.5 |
| Static → Dynamic | per-Cell: StaticTree.DestroyProxy → DynamicTree.CreateProxy |
| **可行性** | **✓ 满足** | 频率极低 (每帧 0-5 次), O(K × log D) per Shape |

注: 与 Box2D v3 类似, 本框架按 BodyType 分离 per-Cell 树。BodyType 变更需迁移 proxy, 但频率极低, 开销可忽略。

---

## 6. 性能估算 (100K shapes, 8核 Snapdragon 865, 双树)

假设: D_total=100/cell, D_static=50, D_dynamic=50。70K dynamic shapes 每帧移动。

### 6.1 Pre-A + Phase A + Post-A: DynamicTree 增量更新

性能基准: SD865 Cortex-A77 @ 2.84 GHz, IPC ≈ 1.0 (保守), 8 大核。

| 操作 | 数量 | 每次耗时 | 总计 (单线程) | 8核 (÷8÷2.84G) |
|------|------|---------|-------------|-----|
| **Pre-A: SIMD 两遍式 FatAABB 计算 + Cell 分配** | | | | |
| Pass 1: SIMD 4-wide WorldAABB + Containment (全槽) | 100K / 4-wide | ~12 cycle/4-slot | 300K cycle | ~13μs |
| Pass 2: 标量 Cell diff + 请求发射 (仅 needsUpdate ~20%) | ~21K | ~30 cycle | 630K cycle | ~28μs |
| **Pre-A 小计 (SIMD)** | | | **930K cycle** | **~41μs** |
| **Phase A: per-Cell BVH 修改** | | | | |
| MoveProxy (无跨 Cell) | ~15,400 | ~35 cycle (log₂(50) × 5) | 539K cycle | ~24μs |
| 跨 Cell DestroyProxy + CreateProxy | ~5,600 | ~70 cycle | 392K cycle | ~17μs |
| **Phase A 小计** | | | **931K cycle** | **~41μs** |
| **Post-A: CellTracker 汇总** | ~5,600 | ~5 cycle | 28K cycle | ~1.2μs |
| **Pre-A + Phase A + Post-A 总计** | | | **1.89M cycle** | **~83μs** |

注: Pre-A 采用 SIMD 两遍式, Pass 1 使用 Burst auto-vectorize (int4 4-wide), math.select 无分支, abs-rotation AABB 变换。Pass 2 仅处理 ~20% needsUpdate 的 slot, tzcnt 快速跳过 contained 组。DynamicTree 更矮 (log₂(50) vs log₂(100)), Phase A 比混合树快 ~12%。StaticTree 零维护。

### 6.2 pair-finding (Phase B, 双树查询)

| 操作 | 数量 | 每次耗时 | 总计 (单线程) | 8核 (÷8÷2.84G) |
|------|------|---------|-------------|-----|
| DynamicTree 查询 (DD 对) | ~70K | ~60 cycle (log₂(50) × 10) | 4.2M cycle | ~185μs |
| StaticTree 查询 (DS 对) | ~70K | ~60 cycle (log₂(50) × 10) | 4.2M cycle | ~185μs |
| TryAddPair (DD + DS) | ~200K 候选对 | ~20 cycle | 4M cycle | ~176μs |
| EnsureGathered | ~50K unique shapes | ~100 cycle | 5M cycle | ~220μs |
| **Phase B 总计** | | | **17.4M cycle** | **~766μs** |

注: 8核 = total_cycles / 8 / 2.84GHz。双树查询总比较数高于混合树 (~+50%), 但 per-Cell 并行性优异 (IJobParallelFor), 实际耗时远低于全局 BVH。Static-Static 对结构性消除, NarrowPhase/Solver 总开销更低。考虑 Cell 间负载不均衡 (热点 Cell 密度 3-5× 平均), 实际 Phase B ~1.0-1.2ms。

### 6.3 总 BroadPhase

| Phase | 100K @8核 (理论) | 100K @8核 (含负载不均) | 说明 |
|-------|---------|---------|------|
| Pre-A: FatAABB + Cell 分配 (SIMD 两遍) | ~41μs | ~60μs | Pass 1 int4 4-wide + Pass 2 标量 (~20%) |
| Phase A: per-Cell BVH Update | ~41μs | ~60μs | per-Cell 并行 |
| Post-A: CellTracker 汇总 | ~1.2μs | ~2μs | 轻量 |
| Phase B: Pair-Finding (双树) | ~766μs | ~1.0-1.2ms | per-Cell 并行, 热点 Cell 决定上界 |
| Overflow Retry | 0μs | 仅溢出帧执行 | #01 内部正确性屏障, Resize 后只重跑溢出 Cell |
| **BroadPhase 总计** | **~849μs** | **~1.1-1.3ms** | |

双树方案总计算量比混合树高 ~46%, 但 per-Cell 并行性使实际耗时远低于全局 BVH:

| 方案 | pair-finding 总 cycle | 并行性 | @8核 |
|------|---------------------|--------|------|
| Box2D v3 全局 BVH (3 树) | 70K × log₂(100K) × 10 ≈ 11.9M | 低 (树修改串行) | ~4.2ms (难并行) |
| per-Cell 双树 BVH | 17.4M (总量 +46%) | **高** (per-Cell 并行) | **~1.0ms** (8核) |

后续管线收益:

| 后续管线 | 混合树额外开销 | 双树节省 |
|---------|-------------|---------|
| NarrowPhase Static-Static 无效对 | ~9% × NP time | **0** (结构性消除) |
| MergeContacts 过滤 | 过滤逻辑 + 分支 | **简化** (无 SS 对) |
| Solver DS constraint | 通用路径 | **特化** (inverseMass=0, 单体) |
| Contact Warming | 通用 | **更稳定** (static anchor 不变) |

100K 场景下 NarrowPhase + Solver 典型耗时 ~8-12ms, 消除 ~9% 无效对 + Solver 特化可节省 ~0.8-1.2ms。

帧预算 16.6ms (60fps), BroadPhase 占 ~6-8% (含负载不均)。相比全局 BVH (~25%) 显著降低。Overflow Retry 属于罕见路径, 正常帧无额外 PairFinding 重跑; 溢出帧以一次 #01 内部 Complete + 局部 Retry 换取候选对不丢失。

### 6.4 WorldQuery (帧间, 按需, 双树)

| 查询类型 | 典型耗时 | 备注 |
|---------|---------|------|
| 短射线 RayCast (1m) | ~0.04μs | 1 Cell × 2 trees |
| 中射线 RayCast (10m) | ~0.3μs | ~3 Cell × 2 trees |
| 长射线 RayCast (100m) | ~1.0μs | ~25 Cell × 2 trees |
| 小区域 OverlapAABB (1 Cell) | ~0.07μs | 1 Cell × 2 trees |
| 大区域 OverlapAABB (25 Cells) | ~1.4μs | 25 Cell × 2 trees |

---

## 7. 与旧方案 (NativeBroadPhase) 的对比

| 方面 | 旧 NativeBroadPhase | 新 Grid + per-Cell 双树 BVH |
|------|---------------------|----------------------------|
| 结构 | 3 Global Trees + MortonGrid + CellMicroBvh | Grid + per-Cell (Static + Dynamic) 双树 |
| 代码行 | ~664 行 (混合耦合) | ~500 行 (职责清晰, 双树逻辑) |
| pair-finding | Tree query + Grid + MicroBvh (3 路径) | per-Cell 双树 Query (DD + DS, 单一路径) |
| WorldQuery | 3 棵 Global Tree | Grid DDA + per-Cell 双树 |
| CCD | Global Tree query | Grid walk + per-Cell 双树 |
| BodyType 分离 | 3 棵全局树, ProxyKey 编码 BodyType | per-Cell 各 2 棵树 (Static + Dynamic), 与 Box2D v3 一致 |
| Large Proxy 回退 | 需要 (大 Shape 走 Global Tree) | **不需要** (FatAABB 多重 Cell 插入) |
| Static Tree 优化 | Static 全局树独立, 零 refit | per-Cell StaticTree 独立, 零 refit, **树更矮** |
| Static-Static 对 | 查询路径避免 | **结构性消除** (moved-only query + 分树) |
| 增量更新复杂度 | MoveArray + MoveSet + SpanCache | CellTrackerStore (SideStore) |
| 后续管线优化 | 无 BodyType 信息传递 | DD/DS pair 类型明确, Solver/Contact 可特化 |
| 概念统一性 | 低 (5 个结构混合) | **高** (1 Grid + N × 2 BVH) |

---

## 8. Grid 配置与世界边界

### 8.1 CellSize 确定策略

```
CellSize = 开发者填入的最大物体预估尺寸 × 2

示例:
  最大物体预估尺寸 = 4m (大型 Boss / 建筑物)
  CellSize = 4m × 2 = 8m

设计原因:
  - CellSize = 2× 最大物体尺寸保证绝大多数 Shape 的 FatAABB 仅跨 1-2 个 Cell
  - 减少多重插入膨胀率 (典型 < 10%)
  - CellSize 过小 → Cell 数量暴增, per-Cell BVH 太多导致管理开销增大
  - CellSize 过大 → 每 Cell 内 Shape 数 D 过高, BVH 树高增加
  - 2× 是经验平衡点, 参考 Box2D v3 的 grid cell sizing 策略
```

**CellSize 在 PhysicsSettings 中由开发者配置, 运行时不变。**

### 8.2 世界边界处理

```
世界大小: 固定, 由 PhysicsSettings.WorldMin / WorldMax 定义
Grid 范围: [WorldMin, WorldMax], GridW × GridH 个 Cell

超出世界范围的 Shape 处理:
  ① Shape 的 WorldAABB 完全或部分超出 [WorldMin, WorldMax]
  ② 该 Shape 标记为死槽 (AliveMask 清零)
  ③ 不再参与物理运算 (BroadPhase Filter 毒化排除)
  ④ 从 per-Cell BVH 中移除 proxy (DestroyProxy)
  ⑤ 触发 OnShapeDestroyed 事件通知游戏逻辑

不考虑运行时世界范围动态变化:
  - Grid 在 PhysicsWorld.Create 时一次性分配
  - GridW, GridH, CellSize 运行时不变
  - 如需更大世界, 在初始化时设置足够大的范围
```

---

## 9. Moved Shape 列表生成

### 9.1 生成流程 (集成于 Pre-A + Phase A)

Moved Shape 列表不再在独立的 Step #02 中预计算, 而是在 BroadPhase 管线内部自然产生:

```
Pre-A (per-shape 并行):
  ① Sleep 筛选: if Body.isSleeping → 跳过 (Sleeping Body 不产生 moved shapes)
  ② FatAABB 包含检测:
       读 ShapeCold.FatAABB (Companion)
       读 PhysTransform (Body Chunk) → 即时量化 + 计算 WorldAABB
       if oldFatAABB 包含 WorldAABB → 跳过 (Shape 未超出 FatAABB 边界)
       else → 计算 newFatAABB, 生成 per-Cell 请求 (moveList/createList/destroyList)
  
Phase A (per-Cell 并行):
  ③ 处理 moveList + createList 时, 将对应 Shape 加入该 Cell 的 MovedShapeList
  
输出: per-Cell MovedShapeList (在 Phase A 中附带生成)
```

**双阶段过滤** (在 Pre-A 中完成):
1. **Sleep 筛选**: 睡眠 Body 的所有 Shape 直接跳过, 无需逐 Shape 检查 FatAABB
2. **FatAABB 包含检测**: 只有超出 FatAABB 的 Shape 才需要更新 BVH proxy

典型 skip rate:
- Sleep 筛选跳过 ~30% shapes (sleeping bodies)
- FatAABB 包含跳过 ~70% of awake shapes (temporal coherence)
- 最终 moved shapes ≈ 70% × 30% = ~21% of dynamic shapes

### 9.2 per-Cell Moved Shape 列表

```
Phase A 中每个 Cell 维护独立的 moved shape 列表:

结构:
  per-Cell MovedList[CellCount]
  每个 MovedList: PackedShapeId 数组 (帧瞬态, Reset 复用)

生成方式:
  Phase A 中处理 moveList 和 createList 时:
    将该 Shape 的 PackedShapeId 加入对应 Cell 的 MovedList
  (destroyList 中的 Shape 不加入 — 它们已离开此 Cell)

Phase B 中使用:
  对每个 Cell:
    if MovedList[cellIdx].Count == 0 → 跳过此 Cell (无 moved shapes, 零开销)
    else → 对 MovedList 中的每个 Shape 发起双树查询
```

### 9.3 Dirty Cell 判定

```
Cell 是否需要 Phase B pair-finding 处理:

判定条件: Cell 的 MovedList 非空 (Count > 0)
  → 非空: 此 Cell 有 moved shapes, 需要 pair-finding
  → 空:   此 Cell 无 moved shapes, 完全跳过

不使用额外的 dirty flag — MovedList.Count 本身即是 dirty 状态。
IJobParallelFor 的 range 可通过紧凑数组 (仅含 dirty cell indices) 优化, 
避免调度到空 Cell。
```

---

## 10. BVH 多线程安全

BVH 的多线程安全方案参考 Box2D v3 的实现。具体实现细节将在编码阶段结合 Box2D v3 源码详细讨论。

### 10.1 三步管线的线程模型

| 阶段 | 并行粒度 | 写目标 | 线程安全保证 |
|------|---------|-------|-------------|
| Pre-A | per-shape | PerCellRequestBuffers (atomic append), ChangedShapes (atomic append), ShapeCold.FatAABB (per-shape 独占) | 每 Shape 写自己的 FatAABB; per-Cell buffer 和 ChangedShapes 使用 atomic Count++ 实现无锁 append |
| Phase A | per-Cell | Cell.BVH tree, Cell.MovedList, CellTrackerStore.ProxyKeys[newSlot] (create only) | 不同 Cell 的 BVH 完全独立; Pre-A 为同一 Shape 的每个 new cell 分配唯一 newSlot, create 写入不重叠 |
| Post-A | per-shape | CellTrackerStore.ProxyKeys/CellIndices/CellCount/TreeType (per-shape 独占) | 每 Shape 仅更新自己的 tracker entry; retained proxy oldSlot → newSlot remap, create proxy 保留 |
| Phase B | per-Cell | CellNarrowBuffer (per-Cell 独占) | 只读 BVH 树, 无修改; 每 Cell 的 CellNarrowBuffer 独立 |
| Overflow Retry | per-overflow-Cell | CellNarrowBuffer (溢出 Cell 独占) | Phase B Complete 后执行; Resize 后只清理并重跑溢出 Cell, NarrowPhase 依赖 Retry 完成句柄 |

### 10.2 关键点: 跨 Cell 迁移的安全性

同一 Shape 可能在 Pre-A 中生成跨多个 Cell 的请求 (destroyList in Cell A, createList in Cell D)。Phase A 中:
- Cell A 的 job 处理 destroyList → 仅修改 Cell A 的对应 TreeType BVH
- Cell D 的 job 处理 createList → 仅修改 Cell D 的对应 TreeType BVH + 写 CellTrackerStore.ProxyKeys[newSlot_D]
- 两个 job 写的数据完全不重叠, 安全并行

CellTrackerStore.ProxyKeys 的写入在 Phase A 中是安全的: 只有 createList 会写 `ProxyKeys[newSlot]`, 且 `newSlot` 由 Pre-A 在 ChangedShapes 中为每个 new cell 唯一分配。CellIndices、retained proxy remap、CellCount、TreeType 的最终更新推迟到 Post-A (per-shape 独占更新)。旧 Cell 只能通过 `CellTrackerStore.CellIndices[oldSlot]` 精确查找, 不允许从 slot 反推。
