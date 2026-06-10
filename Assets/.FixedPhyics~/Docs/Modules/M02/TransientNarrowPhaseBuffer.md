# TransientNarrowPhaseBuffer (窄相瞬态缓冲区)

> 所属模块: [M02 PolygonCollision](../Module_02_PolygonCollision.md)  
> 目标文件: `BroadPhase/TransientNarrowPhaseBuffer.cs`  
> 依赖: [PerCellBVH](PerCellBVH.md) (per-Cell 双树 BVH, Phase B pair-finding), Body+Shape Archetype Chunks (PhysTransform + ShapeBP_N + *Geo_N + ShapeMat_N)  
> NarrowPhase 消费: [NarrowPhaseJob.md](NarrowPhaseJob.md) (单 Job 分段处理 DD → DS, SIMD 4-wide 批处理)

## 职责

在 BroadPhase Phase B (per-Cell 双树 Pair-Finding) 中同步收集 NarrowPhase 所需的数据, 若 CellNarrowBuffer 溢出则由 BroadPhaseSystem 同帧 Detect→Resize→Retry 补齐, 最终按空间哈希 Cell 分区存储并实现 Shape 去重。使 NarrowPhase 完全基于 L1 缓存驻留的 per-Cell 缓冲区运行, 消除对全局 ECS Chunk 的随机访问。

**候选对按 BodyType 组合分为 DD (Dynamic-Dynamic) 和 DS (Dynamic-Static) 两段**, 去重 Shape 数据共享。

---

## 设计动机

### 传统 NarrowPhase 的缓存问题

传统方案中 BroadPhase 输出 `CandidatePairs (int shapeA, int shapeB)`, NarrowPhase 需要:

1. 从 Body+Shape Archetype Chunk 读 *Geo_N + ShapeMat_N + ShapeBP_N + PhysTransform (同一 Entity Chunk, 零跨 Entity 间接)

10K bodies 时 Body+Shape Archetype Chunks 总量远超 L1 (64KB)。但 Phase B Gather (PairFindingJob.EnsureGathered) 仅读每 Cell 的 unique shapes (~20-50个), 且数据在同一 Entity 的 Chunk 内 SoA 线性排列。新架构消除了旧方案的跨 Entity EntityStore 间接读。

### per-Cell 缓冲区方案

BroadPhase 已按空间哈希将 Shape 分入 Cell, 每个 Cell 的活跃 Shape 数量有限 (~30-50)。在 OverlapTest 检测到重叠的同时, 将该 Cell 涉及的 Shape 数据收集到一个紧凑的 SoA 缓冲区:

- 每 Cell 缓冲区 ~4KB → **完全驻留 L1**
- Shape 去重: 同一 Shape 出现在多对候选对中只收集一次
- NarrowPhase 按 Cell 并行, 每个 Job 只读自己的 Cell 缓冲区

---

## 核心数据结构

### CellNarrowBuffer

```csharp
/// <summary>
/// 单个 Cell 的 NarrowPhase 预收集缓冲区。
/// 去重 Shape 数据 (模板思维: 同一 Shape 只收集一次) + 候选对索引对。
/// 生命周期: BroadPhase Phase B (PairFindingJob) 写入 → 可选 Overflow Retry 完成 → NarrowPhase 读取 → 帧结束 Reset。
/// </summary>
public unsafe struct CellNarrowBuffer
{
    // ===== 去重 Shape 数据 (UniqueCount 个条目) =====

    /// <summary>形状类型 [UniqueCount × 1B]: 从 Shape Archetype ShapeGeometry 直接复制</summary>
    public byte* ShapeTypes;

    /// <summary>几何数据 [UniqueCount × MaxGeoSize]: 从 Shape Archetype ShapeGeometry 直接复制</summary>
    public byte* GeometryBlobs;

    /// <summary>世界变换 Position.X [UniqueCount × 8B]: 从 ECS BodyTransforms 复制</summary>
    public long* TransformPosX;

    /// <summary>世界变换 Position.Y [UniqueCount × 8B]</summary>
    public long* TransformPosY;

    /// <summary>世界变换 Rotation.Cos [UniqueCount × 8B]</summary>
    public long* TransformRotC;

    /// <summary>世界变换 Rotation.Sin [UniqueCount × 8B]</summary>
    public long* TransformRotS;

    /// <summary>碰撞过滤 Category [UniqueCount × 4B]: 从 Shape Archetype ShapeFilter 直接复制</summary>
    public uint* FilterCategory;

    /// <summary>碰撞过滤 Mask [UniqueCount × 4B]</summary>
    public uint* FilterMask;

    /// <summary>碰撞过滤 GroupIndex [UniqueCount × 2B]</summary>
    public short* FilterGroup;

    /// <summary>材质摩擦系数 [UniqueCount × 8B]: 从 Shape Archetype ShapeSurface 直接复制</summary>
    public long* MaterialFriction;

    /// <summary>材质恢复系数 [UniqueCount × 8B]</summary>
    public long* MaterialRestitution;

    /// <summary>Shape 标志位 [UniqueCount × 1B]: 从 Shape Archetype ShapeFilter.Flags 直接复制</summary>
    public byte* ShapeFlags;

    /// <summary>Body Entity 索引 [UniqueCount × 4B]: 从 PackedShapeId 解包的 EntityIndex</summary>
    public int* BodyIndices;

    /// <summary>原始 PackedShapeId [UniqueCount × 4B]: EntityIndex(24)|SlotIndex(8), 用于回溯</summary>
    public int* OrigPackedShapeIds;

    // ===== 关节连接 NoCollide 数据 (ShouldCollideConnected SIMD 查询) =====

    /// <summary>
    /// 每 Body 的 "禁止碰撞" Body 列表 [UniqueCount × 16B]: int4 (4 个 Body 索引)。
    /// 来源: BodyColdData.NoCollideBodyIds (由 JointStore 维护)。
    /// 未使用的 slot 填充 -1 (0xFFFFFFFF, 永不匹配任何有效 BodyIndex)。
    /// 用于 ShouldCollideFullFromBuffer 的 SIMD 4-wide 比较, 零分支。
    /// 多 Shape 同 Body: 共享相同 NoCollideBodyIds (EnsureGathered 按 body 去重写入)。
    /// </summary>
    public int4* NoCollideBodyIds;

    // ===== DD 候选对 (Dynamic-Dynamic, 来自 DynamicTree 查询) =====

    /// <summary>DD 候选对 Shape A 的 Buffer 内索引 [DDPairCount]: ushort</summary>
    public ushort* DDPairA;

    /// <summary>DD 候选对 Shape B 的 Buffer 内索引 [DDPairCount]</summary>
    public ushort* DDPairB;

    /// <summary>DD 候选对数量 (Dynamic-Dynamic)</summary>
    public int DDPairCount;

    // ===== DS 候选对 (Dynamic-Static, 来自 StaticTree 查询) =====

    /// <summary>DS 候选对 Shape A 的 Buffer 内索引 [DSPairCount]: ushort (Dynamic 侧)</summary>
    public ushort* DSPairA;

    /// <summary>DS 候选对 Shape B 的 Buffer 内索引 [DSPairCount]: ushort (Static 侧)</summary>
    public ushort* DSPairB;

    /// <summary>DS 候选对数量 (Dynamic-Static)</summary>
    public int DSPairCount;

    // ===== 元数据 =====

    /// <summary>当前去重 Shape 数量 (DD + DS 共享同一 unique shape 池)</summary>
    public int UniqueCount;

    /// <summary>候选对总数 = DDPairCount + DSPairCount (便捷属性)</summary>
    public int TotalPairCount => DDPairCount + DSPairCount;

    /// <summary>
    /// 溢出标记。Phase B 中 UniqueCount >= MaxShapesPerCell 或 TotalPairCount >= MaxPairsPerCell 时置 true。
    /// 溢出 Cell 的已有数据仅用于检测, 不作为最终 NarrowPhase 输入。
    /// Phase B 完成后由 BroadPhaseSystem 同帧检测、扩容并重跑溢出 Cell, 保证不丢候选对。
    /// </summary>
    public bool OverflowFlag;
}
```

### 每条目内存

| 数据类别 | 每 unique shape 大小 |
|---------|-------------------|
| ShapeTypes | 1B |
| GeometryBlobs | ~128B (MaxGeoSize) |
| Transform (×4) | 32B |
| Filter (cat+mask+group) | 10B |
| Material (friction+restitution) | 16B |
| ShapeFlags | 1B |
| BodyIndices | 4B |
| OrigPackedShapeIds | 4B |
| NoCollideBodyIds (int4) | 16B |
| **总计** | **~212B/unique shape** |

### 典型 Cell 内存量

```
典型 Cell: 40 shapes (含重叠), 去重后 ~30 unique shapes
  DD 候选对: 50 对, DS 候选对: 30 对, 总计 80 对

Unique Shape 数据: 30 × 212B = 6,360B ≈ 6.2KB (DD + DS 共享, 含 NoCollideBodyIds)
DD 候选对索引: 50 × 4B (2 × ushort) = 200B
DS 候选对索引: 30 × 4B (2 × ushort) = 120B

总计: ~6.7KB → 完全在 L1 (64KB) 中
```

### DD/DS 分离设计说明

#### 设计思路

BroadPhase 使用 per-Cell 双树 (StaticTree + DynamicTree) 进行 pair-finding。每个 moved shape 分别查询 DynamicTree (产生 DD 对) 和 StaticTree (产生 DS 对)。CellNarrowBuffer 在写入时就按来源分段存储, 而非混合后标记类型。

```
Phase B pair-finding 写入流程:

  moved shape D1 查询:
    cell.dynamicTree.Query(D1.fatAABB) → 找到 D2, D3 重叠
      → 写入 DDPairA/DDPairB: (D1,D2), (D1,D3)

    cell.staticTree.Query(D1.fatAABB) → 找到 S1 重叠
      → 写入 DSPairA/DSPairB: (D1,S1)

  结果:
    DDPairA: [D1, D1]     DDPairB: [D2, D3]      ← 纯 DD
    DSPairA: [D1]         DSPairB: [S1]           ← 纯 DS
    UniqueShapes: [D1, D2, D3, S1] (共享去重池)
```

#### 设计优势

| 优势 | 说明 |
|------|------|
| **NarrowPhase 零分支** | DD 段和 DS 段分别用 for 循环遍历, 不需要每 pair 的 `if (isStatic)` 判断。分支预测命中率 100% |
| **DS 段 Static 几何缓存** | Static Body 的几何和 Transform 帧间不变。DS 段的 NarrowPhase 可缓存上帧 static 侧的分离轴方向、支撑点等中间结果, 加速 GJK/SAT 初始猜测 |
| **Solver DS 约束简化** | DS contact 中 Static 侧 inverseMass=0, 约束退化为单体约束 (仅 Dynamic 侧速度/位置被修改), 计算量减少 ~30%。知道 pair type 后 Solver 无需运行时查 BodyType |
| **Island 构建优化** | Static Body 不属于任何 Island。DS pair 天然不在 Island Graph 中连接两个动态节点, 简化岛图构建 |
| **Contact Warming 稳定** | DS contact 的 Static 侧 anchor 帧间不移动, normal/tangent 方向稳定, Contact Warming 质量更高 |
| **Static-Static 结构性消除** | DD 段: 仅含 Dynamic shapes (来自 DynamicTree 查询)。DS 段: 查询者是 moved shape (Dynamic), 被查者是 Static。SS 对从架构层面不可能产生 — 不是通过过滤丢弃, 而是根本不存在 |
| **SIMD 批处理友好** | 同类 pair 连续排列, 有利于 SIMD 4-wide 批量处理 (未来优化空间) |
| **零额外内存** | 不需要 PairType 标记字段。DD/DS 各自独立计数, 总空间等于原混合方案 |

#### 与混合方案的对比

| 方面 | 混合存储 (PairA/PairB + PairType byte) | 分离 DD/DS Buffer (采用方案) |
|------|--------------------------------------|----------------------------|
| NarrowPhase 分支 | 每 pair 1 次 if | **零** |
| 额外内存 | +1B/pair (PairType) | **0** |
| Phase B 写入 | 统一写入 + 标记 | 分别写入 DDPairA/B 和 DSPairA/B |
| DS 特化 | 需要 if 分支选择路径 | **纯段循环, 批量特化** |
| 后续管线信息传递 | 需解析 PairType | **结构即信息** (DD 段 / DS 段) |

#### 三方案淘汰理由

| 方案 | 淘汰原因 |
|------|---------|
| **A (PairType byte)** | 每 pair +1B 内存, NarrowPhase 内 if 分支破坏 SIMD 批处理 |
| **C (BodyType 推断)** | 每 pair 需 2 次 EntityStore lookup → 2 次 cache miss, 丢失双树分离信息 |

- **去重 Shape 池共享**: UniqueCount 个 unique shapes 由 DD 和 DS 共享, EnsureGathered 不重复收集
- **DD/DS 段独立**: DDPairA/B 和 DSPairA/B 分别计数, NarrowPhase 按段处理无分支
- **NarrowPhase 单 Job 分段**: 同一 NarrowPhasePerCellJob 内先处理 DD 段, 再处理 DS 段 (详见 [NarrowPhaseJob.md](NarrowPhaseJob.md))
- **Static-Static 对**: 结构性消除, 永不出现在 DD 或 DS 段中

---

## TransientNarrowPhaseBuffers (全局容器)

```csharp
/// <summary>
/// 所有 Cell 的 NarrowPhaseBuffer 集合。
/// 由 PhysicsWorld 持有, 帧间复用 (Reset 不 Free)。
/// </summary>
public unsafe struct TransientNarrowPhaseBuffers : IDisposable
{
    /// <summary>Per-Cell 缓冲区数组 [CellCount]</summary>
    public CellNarrowBuffer* CellBuffers;

    /// <summary>Cell 总数 (= GridW × GridH, 与 TransientAABBBuffer 一致)</summary>
    public int CellCount;

    /// <summary>每 Cell 预分配的最大 unique shape 容量 (初始 256, 溢出后翻倍)</summary>
    public int MaxShapesPerCell;

    /// <summary>每 Cell 预分配的最大候选对容量 (初始 1024, 溢出后翻倍)</summary>
    public int MaxPairsPerCell;

    /// <summary>
    /// 创建缓冲区集合。
    /// 按 CellCount × MaxShapesPerCell × per-shape-size 一次性分配所有内存。
    /// </summary>
    public static TransientNarrowPhaseBuffers Create(
        int cellCount, int maxShapesPerCell, int maxPairsPerCell,
        Allocator allocator);

    /// <summary>
    /// 帧开始时重置所有 Cell 的计数器 (UniqueCount=0, PairCount=0)。
    /// 不释放底层内存。
    /// </summary>
    public void Reset();

    /// <summary>释放所有原生内存</summary>
    public void Dispose();
}
```

### 内存分配策略

```
所有 CellNarrowBuffer 的 SoA 数组在 Create 时一次性连续分配:

TotalShapeSlots = CellCount × MaxShapesPerCell
TotalPairSlots  = CellCount × MaxPairsPerCell

ShapeTypes:    TotalShapeSlots × 1B   → 连续块
GeometryBlobs: TotalShapeSlots × 128B → 连续块
TransformPosX: TotalShapeSlots × 8B   → 连续块
... (其余字段类似)

每个 CellBuffer 的指针 = 基地址 + cellIndex × MaxShapesPerCell × elementSize

优势:
  1. 单次 Malloc, 减少分配碎片
  2. 同一字段的所有 Cell 数据连续 → 预取友好
  3. Reset 仅置零 CellCount 个 int, 不 Free
```

### SIMD 对齐要求

```
NarrowPhasePerCellJob 使用 SIMD 4-wide 批处理 (详见 NarrowPhaseJob.md),
对 SoA 数组有以下对齐需求:

1. 数组起始地址对齐:
   - 所有 SoA 数组起始地址 ≥ 16B 对齐 (ARM NEON v128 最低要求)
   - 推荐 32B 对齐 (AVX2 v256, FPW4 使用)
   - 当前 UnsafeUtility.Malloc(Allocator.Persistent) 默认 16B 对齐
   - Create 时使用 UnsafeUtility.Malloc + alignment=32 保证 AVX2 友好

2. PairCount 无需 4 对齐:
   - DDPairCount / DSPairCount 不要求是 4 的倍数
   - NarrowPhasePerCellJob.ProcessSegmentBatch4 通过 alive mask 处理尾部:
       int batchSize = math.min(4, pairCount - p);
       bool4 alive = new bool4(batchSize >= 1, batchSize >= 2, ...);
   - 无效 lane 在 gather 时读取 index 0 (不越界), 后续被 alive mask 屏蔽

3. NoCollideBodyIds (int4*) 天然 16B 对齐:
   - int4 = 16B, 数组元素本身是 16B 结构, 无 alignment 问题

4. GeometryBlobs (byte*) 按 MaxGeoSize 步进:
   - SIMD gather 时按 idx * MaxGeoSize 偏移, 非连续 SIMD load
   - 无特殊对齐需求 (逐 lane 标量 gather)
```

### 容量与溢出处理

```
初始容量 (加倍安全余量):
  MaxShapesPerCell = 256 (10K shapes / 2500 cells 平均 4, 峰值 ~50-80, ×3 安全余量)
  MaxPairsPerCell  = 1024 (256 shapes 典型 ~300-500 对, ×2 安全余量)

溢出处理策略: 标记 + 同帧 Detect→Resize→Retry (无候选对丢失)

Phase B (PairFindingJob):
  if buf.UniqueCount >= MaxShapesPerCell:
      buf.OverflowFlag = true   ← 标记溢出
      OverflowCellIds.Append(cellId)
      // 停止写入该 cell 的新 shape/pair, 当前 cell 输出标记为不完整
  if buf.TotalPairCount >= MaxPairsPerCell:
      buf.OverflowFlag = true
      OverflowCellIds.Append(cellId)
      // 停止写入该 cell 的新 pair

Phase B 完成后 (BroadPhaseSystem 同帧同步点, 罕见路径):
  overflowCount = 统计 OverflowCellIds 去重后的 Cell 数
  if overflowCount > 0:
      PhaseBHandle.Complete()
      PhysicsProfile.OverflowCellCount += overflowCount
      MaxShapesPerCell = NextCapacity(MaxShapesPerCell, observedRequiredShapes)
      MaxPairsPerCell  = NextCapacity(MaxPairsPerCell, observedRequiredPairs)
      TransientNarrowPhaseBuffers.Resize(MaxShapesPerCell, MaxPairsPerCell)
      ClearOverflowCells(OverflowCellIds)
      Schedule PairFindingRetryJob(OverflowCellIds)
      RetryHandle.Complete()

NarrowPhasePerCellJob:
  // 仅在所有溢出 Cell 同帧重试完成后调度
  // 输入必须是完整候选对; OverflowFlag 若仍为 true 则视为容量策略错误并触发保护性断言

溢出影响:
  - 不丢碰撞候选对, 不允许以截断结果进入 NarrowPhase
  - 溢出帧增加一次罕见同步点 + 溢出 Cell 局部重跑
  - Job 内不做动态分配; 扩容只发生在 Phase B 完成后的主线程/调度器路径
  - 10K shapes 场景中溢出概率 < 0.1% (256 shapes/cell 足够覆盖极端聚集), 因此重试路径主要用于正确性兜底
```

---

## 数据收集流程 (Gather)

### 与 BroadPhase Phase B 融合

Gather 不作为独立步骤, 而是 **融合进 BroadPhase Phase B (PairFindingJob)**:

```
Phase B: PairFindingJob (IJobParallelFor, per-Cell, 双树查询)
  对每个 Cell 的 MovedShapeList 中的 Shape:
    1. DynamicTree.Query → DD pair callback → EnsureGathered + 记录 DD 对
    2. StaticTree.Query → DS pair callback → EnsureGathered + 记录 DS 对
  EnsureGathered 共享 unique shape 池, 同一 Shape 仅收集一次。
```

### 去重机制

```csharp
/// <summary>
/// 确保指定 Shape 已被收集到 Cell Buffer 中。
/// 若已收集则返回 buffer-local 索引; 否则执行收集并返回新索引。
/// 新架构: 从同一 Entity Chunk 直读全部数据 (零跨 Entity 间接读)。
/// </summary>
[MethodImpl(MethodImplOptions.AggressiveInlining)]
static int EnsureGathered(
    ref CellNarrowBuffer buf,
    int localSlot,           // Cell 内的 slot 索引 (0-based)
    int* localMap,           // [cellShapeCount] packedShapeId → bufferIdx 映射
    int packedShapeId,       // EntityIndex(24bit) | SlotIndex(8bit)
    EntityStore* entityStore,
    int maxGeoSize)
{
    if (localMap[localSlot] >= 0)
        return localMap[localSlot];

    int bufIdx = buf.UniqueCount++;
    localMap[localSlot] = bufIdx;

    int entityIdx = packedShapeId & 0x00FFFFFF;
    int slotIdx = (packedShapeId >> 24) & 0xFF;

    // 通过 EntityStore 定位 Entity 所在 Chunk + Row (单次定位)
    var info = entityStore->GetInfo(entityIdx);
    var chunk = entityStore->Chunks[info.chunkIndex];
    int row = info.row;

    // --- 从 ShapeBP_N 读 Filter + ShapeType (同 Entity Chunk) ---
    buf.FilterCategory[bufIdx]     = chunk.GetShapeBP(slotIdx).CategoryBits(row);
    buf.FilterMask[bufIdx]         = chunk.GetShapeBP(slotIdx).MaskBits(row);
    buf.FilterGroup[bufIdx]        = chunk.GetShapeBP(slotIdx).GroupIndex(row);
    buf.ShapeFlags[bufIdx]         = chunk.GetShapeBP(slotIdx).Flags(row);
    buf.ShapeTypes[bufIdx]         = chunk.GetShapeBP(slotIdx).ShapeType(row);
    buf.BodyIndices[bufIdx]        = entityIdx;
    buf.OrigPackedShapeIds[bufIdx] = packedShapeId;

    // --- 从 *Geo_N 读几何 (同 Chunk, 按 ShapeType 分发) ---
    byte shapeType = buf.ShapeTypes[bufIdx];
    chunk.CopyGeometryToBuffer(slotIdx, shapeType, row,
                               buf.GeometryBlobs + bufIdx * maxGeoSize, maxGeoSize);

    // --- 从 ShapeMat_N 读材质 (同 Chunk) ---
    buf.MaterialFriction[bufIdx]    = chunk.GetShapeMat(slotIdx).Friction(row);
    buf.MaterialRestitution[bufIdx] = chunk.GetShapeMat(slotIdx).Restitution(row);

    // --- 从 PhysTransform 读 Body Transform (同 Chunk, 零间接!) ---
    buf.TransformPosX[bufIdx] = chunk.PhysTransform_PosX(row);
    buf.TransformPosY[bufIdx] = chunk.PhysTransform_PosY(row);
    buf.TransformRotC[bufIdx] = chunk.PhysTransform_RotC(row);
    buf.TransformRotS[bufIdx] = chunk.PhysTransform_RotS(row);

    // --- 从 BodyColdData 读 NoCollideBodyIds (JointStore 维护) ---
    // 未使用 slot 填充 -1 (int4 比较时永不匹配有效 BodyIndex)
    // 多 Shape 同 Body: 共享同一 NoCollideBodyIds (按 entityIdx 去重)
    buf.NoCollideBodyIds[bufIdx] = bodyColdData->GetNoCollideBodyIds(entityIdx);

    return bufIdx;
}
```

### localMap 实现

```
localMap 使用栈上小数组 (stackalloc int[cellShapeCount]):
  - cellShapeCount = CellOffsets[cellIdx+1] - CellOffsets[cellIdx]
  - 典型值: ~40 (每 Cell 的 Shape 数)
  - 初始化为 -1 (未收集)
  - 索引: Cell 内 0-based slot → buffer-local index

为什么不用 HashMap:
  - Cell 内 Shape 数量小 (< 128), 直接数组查找更快
  - stackalloc 零 GC, 无 NativeHashMap 的初始化开销
  - 一次 Cell 执行结束后 stackalloc 自动释放
```

---

## NarrowPhase 消费路径

```
NarrowPhasePerCellJob (IJobParallelFor, per-Cell):
  ref buf = CellBuffers[cellIndex]

  // ─── DD 段: Dynamic-Dynamic 对 (零分支循环) ───
  for p in [0, buf.DDPairCount):
    int a = buf.DDPairA[p]       // ushort → int (buffer-local index)
    int b = buf.DDPairB[p]       // ushort → int

    if (!ShouldCollideFullFromBuffer(ref buf, a, b))
        continue;

    byte typeA = buf.ShapeTypes[a]    // L1 命中
    byte typeB = buf.ShapeTypes[b]    // L1 命中

    // DistanceCache warm-start: 从 ContactStore 查找已有 cache
    int origA = buf.OrigPackedShapeIds[a]
    int origB = buf.OrigPackedShapeIds[b]
    DistanceCache cache = ContactStore->TryGetCache(origA, origB);

    // CollideFromBuffer: buffer-native 碰撞分发 (零拷贝 byte* → 类型 cast)
    var manifold = CollideDispatch.CollideFromBuffer(
        typeA, typeB,
        buf.GeometryBlobs + a * MaxGeoSize,
        buf.TransformPosX[a], buf.TransformPosY[a], buf.TransformRotC[a], buf.TransformRotS[a],
        buf.GeometryBlobs + b * MaxGeoSize,
        buf.TransformPosX[b], buf.TransformPosY[b], buf.TransformRotC[b], buf.TransformRotS[b],
        ref cache);

    if (manifold.PointCount > 0)
    {
        // 输出 ContactCandidate (含 Manifold + Cache + PairType.DD)
        // Contact Key: buf.OrigPackedShapeIds[a], buf.OrigPackedShapeIds[b]
    }

  // ─── DS 段: Dynamic-Static 对 (零分支循环, 可缓存 Static 侧几何) ───
  for p in [0, buf.DSPairCount):
    int a = buf.DSPairA[p]       // Dynamic 侧
    int b = buf.DSPairB[p]       // Static 侧

    // 同 DD 段逻辑, 使用相同的 CollideDispatch.CollideFromBuffer
    // Static 侧几何帧间不变, 可复用分离轴/支撑点缓存 (DS 特化优化)
    // DS constraint: PairType.DS, Static 侧 inverseMass=0, Solver 可特化

  // 注: TotalPairCount = DDPairCount + DSPairCount
```

---

## 性能分析

### 缓存行为对比

| 指标 | 旧方案 (直接访问 ShapeStore) | 新方案 (per-Cell Buffer) |
|------|---------------------------|------------------------|
| NarrowPhase 数据源 | 全局 ShapeStore ~730KB | per-Cell Buffer ~6KB |
| 缓存层级 | L2/L3 为主 | **L1 完全命中** |
| 每对候选读延迟 | ~12-30 cycle/load | **~4 cycle/load** |
| Shape 重复读取 | 热门 Shape 多次 L2 读 | **去重后一次收集, 多次 L1 读** |

### 全流程耗时估算

基准: 10K shapes, 50×50 grid, 8 核 (SD865)

| 阶段 | 旧耗时 (8核) | 新耗时 (8核) | 变化 |
|------|-------------|-------------|------|
| BroadPhase Pre-A + Phase A + Post-A | — | ~319 μs | 新增 (替代旧 Phase 0-3) |
| BroadPhase Phase B (PairFinding + Gather) | ~50 μs | ~52 μs | +2 μs (Gather 融合) |
| NarrowPhase (per-Cell Buffer) | ~200 μs | ~130 μs | **−35%** |
| NarrowPhase (per-Cell + SIMD 4-wide) | ~200 μs | ~108 μs | **−46%** |
| **合计 (含 SIMD)** | ~370 μs | ~280 μs | **−24%** |

### 去重收益

```
典型 Cell: 40 shapes, 80 候选对
无去重: 80 × 2 = 160 次 Shape 数据读取
有去重: 30 次 Gather (unique) + 160 次 L1 index 读

假设每次 Shape 数据读取 ~50 cycle (L2):
  无去重: 160 × 50 = 8,000 cycle
  有去重: 30 × 50 (Gather) + 160 × 4 (L1 index) = 2,140 cycle
  节省: 73%
```

### Gather 融合开销分析

```
Gather 每 unique shape (新架构, 同 Entity Chunk 直读):
  EntityStore.GetInfo: 1 × indirect ≈ 12 cycle
  ShapeBP_N 读: 5 × load (Filter×3 + Flags + Type) ≈ 15 cycle
  *Geo_N 读: CopyGeometry ≈ 30 cycle (Circle 32B) ~ 80 cycle (Polygon 288B)
  ShapeMat_N 读: 2 × load (Friction + Restitution) ≈ 8 cycle
  PhysTransform 读: 4 × load ≈ 8 cycle (同 Chunk, L1 命中)
  Buffer 写: ~15 × store ≈ 30 cycle
  合计: ~80 cycle/shape (Circle) ~ ~130 cycle/shape (Polygon)
  vs 旧方案: ~116 cycle/shape (跨 Entity 2 次 Chunk 定位)

典型 Cell ~30 unique shapes: 30 × 116 = 3,480 cycle ≈ 1.2 μs
50 active Cells / 8 cores: ~7.5 μs 总 Gather 时间

vs NarrowPhase 节省: ~92 μs (含 SIMD 4-wide 批处理)
净收益: ~84.5 μs (NarrowPhase 改善 ~46%, 含 per-Cell Buffer + SIMD)
```

---

## 生命周期

```
帧 N:
┌─────────────────────────────┐
│ Reset()                      │  所有 Cell: UniqueCount=0, DDPairCount=0, DSPairCount=0
├─────────────────────────────┤
│ BroadPhase Pre-A             │  FatAABBComputeJob: per-shape 并行, 生成 per-Cell 请求
├─────────────────────────────┤
│ BroadPhase Phase A           │  CellBVHUpdateJob: per-Cell BVH 修改 + MovedShapeList
├─────────────────────────────┤
│ BroadPhase Post-A            │  CellTrackerFinalizeJob: CellCount 汇总
├─────────────────────────────┤
│ BroadPhase Phase B           │  PairFindingJob (per-Cell 双树查询):
│ (PairFinding + Gather 融合)  │    DynamicTree → DD pair + EnsureGathered
│                              │    StaticTree  → DS pair + EnsureGathered
│                              │    输出: 每个 Cell 的 CellNarrowBuffer 已填充
├─────────────────────────────┤
│ Overflow Retry (rare path)   │  若 OverflowFlag 触发: Complete → Resize → Retry 溢出 Cell
│                              │  重试完成后保证 CellNarrowBuffer 完整
├─────────────────────────────┤
│ NarrowPhasePerCellJob        │  per-Cell 并行读取 CellNarrowBuffer
│                              │  DD 段 → DS 段 分段处理, 全 L1 访问
│                              │  输出 ContactStore
├─────────────────────────────┤
│ 帧结束: 不释放内存           │  下帧 Reset 覆写
└─────────────────────────────┘
```

- **Create**: 在 `BroadPhaseSystem.OnCreate` 中一次性分配
- **Reset**: 每帧开头, 仅置零 CellCount 个 `UniqueCount` 和 `PairCount`
- **扩容**: 若 OverflowFlag 触发, BroadPhaseSystem 在 Phase B 后同帧 Detect→Resize→Retry, 重跑溢出 Cell 后再进入 NarrowPhase
- **Dispose**: 在 `BroadPhaseSystem.OnDestroy` 中释放

---

## 数据流总图

```mermaid
flowchart TD
    subgraph BP["BroadPhase"]
        direction TB
        PreA["Pre-A: FatAABBComputeJob<br/>(per-shape, 纯计算)"]
        PhA["Phase A: CellBVHUpdateJob<br/>(per-Cell BVH 修改)"]
        PostA["Post-A: CellTrackerFinalizeJob<br/>(per-shape, 轻量)"]
        PhB["Phase B: PairFindingJob<br/>(per-Cell, 双树查询 + Gather)"]
        PreA --> PhA --> PostA --> PhB
    end

    subgraph STORES["Data Source"]
        SA["Body + Companion Chunks<br/>(Geometry + Filter + Material + Transform)"]
    end

    ES["EntityStore<br/>(EnsureGathered lookup)"]

    subgraph TNPB["TransientNarrowPhaseBuffers"]
        C0["Cell 0 Buffer<br/>unique: 30, DD:50 DS:30<br/>~6KB (L1)"]
        C1["Cell 1 Buffer<br/>unique: 25, DD:35 DS:20<br/>~5KB (L1)"]
        CN["Cell N Buffer<br/>..."]
    end

    subgraph NP["NarrowPhase (per-Cell, IJobParallelFor, SIMD 4-wide)"]
        NP0["Cell 0: DD段→DS段<br/>4-wide Filter→Classify→CC SIMD / Scalar"]
        NP1["Cell 1: DD段→DS段<br/>4-wide Filter→Classify→CC SIMD / Scalar"]
        NPN["Cell N: ..."]
    end

    CS["ContactStore<br/>(ContactMap + Manifolds + Caches)"]
    MJ["MergeContactsJob<br/>(单线程: 去重+合并+Cache写回)"]

    PhB -->|"EnsureGathered"| TNPB
    SA -->|"Geometry + Material + Filter"| PhB
    ES -->|"Chunk + Row lookup"| PhB
    C0 --> NP0
    C1 --> NP1
    CN --> NPN
    CS -->|"TryGetCache (只读)"| NP0
    CS -->|"TryGetCache (只读)"| NP1
    CS -->|"TryGetCache (只读)"| NPN
    NP0 -->|"CellContactOutput"| MJ
    NP1 -->|"CellContactOutput"| MJ
    NPN -->|"CellContactOutput"| MJ
    MJ -->|"Manifold+Cache 写回"| CS
```
