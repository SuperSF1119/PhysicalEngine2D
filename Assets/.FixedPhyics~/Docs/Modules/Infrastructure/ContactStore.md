# ContactStore (接触存储)

> 所属: Infrastructure  
> 目标文件: `Stores/ContactStore.cs`  
> 字段贡献模块: M02 (Manifold + DistanceCache + ContactMap), M03 (Solver 图着色), M04 (Event flags), M06 (Island linkage)  
> 状态: **已细化** — 全部模块贡献已确定, SoA 布局已冻结

## 职责

SoA 布局的接触数据容器。存储 NarrowPhase 产生的所有活跃 Contact, 供 Solver 求解、IslandSystem 连通分量管理、EventSystem 事件生成。

**核心设计决策**:
- **Manifold AoS 存储**: Manifold 作为单一 struct 存储 (非进一步 SoA 拆分)。MergeContacts 整体写入、Prepare 整体读取、StoreImpulses 仅部分写入但频率低 (1次/帧)。简化代码, 避免 16+ 数组的管理复杂度
- **不存储 Body InvMass/InvI**: 1:N 扇出浪费内存。Prepare 一次性从 BodySimSoA 缓存到 FPW4, Solve 热循环零访问 ContactStore
- **不存储 BodySimIndex**: 通过 EntityToSim[] 在 Prepare 时解析, 避免帧间同步
- **Free List 稳定索引**: ContactMap/Island/Graph/BodyEdge 均引用 ContactStore 索引, 要求索引稳定

---

## 分配策略

### SideStoreBlock (FreeList 模式)

> **架构变更**: 原 FreeStack + HighWaterMark + 手动 SoA 数组管理已替换为 ECS SideStore 扩展模块的 `SideStoreBlock` (FreeList 模式)。  
> ContactStore 的全部 SoA 字段统一存储在单一 SideStoreBlock 内, 分配/释放/扩容/Revision 悬空检测由 Block 自动管理。  
> 详见: [SideStoreSchema](../../../../.cursor/plans/custom-archetype-ecs-details/19-SideStoreSchema.md), [SideStoreBlock](../../../../.cursor/plans/custom-archetype-ecs-details/20-SideStoreBlock.md)

```csharp
/// <summary>SideStoreBlock 管理全部 SoA 字段 + FreeList + Revision</summary>
public SideStoreBlock Block;

/// <summary>Contact 查找表 (物理特有, 不在 Block 内)</summary>
public NativeHashMap<long, int> ContactMap;
```

**分配**: `int id = Block.AllocateOrGrow()` (FreeList 弹出, 需要时自动 2x 扩容)
**释放**: `Block.Free(idx)` (FreeList 归还, Revision++, 旧 Handle 自动失效)
**悬空检测**: `Block.IsValid(idx, revision)`
**字段访问**: `Block.GetArray<int>(ContactFields.BodyEntityIdxA)[idx]` (对标 `chunk.GetComponentArray<T>(offset)`)

**扩容**: Block.EnsureCapacity 自动处理 — 分配更大块 → 逐字段拷贝 → 初始化新 FreeList → 释放旧块。使用方无需手动管理 SoA 数组内存。

---

## 完整 SoA 字段布局

### 概览: 9 组 SoA 数组, 按访问模式分组

```csharp
/// <summary>
/// 接触数据 SoA 容器。全部 SoA 字段由 SideStoreBlock (FreeList 模式) 统一管理。
/// 容量 = Block.Capacity, 已分配数 = Block.Count。
/// 字段通过 Block.GetArray&lt;T&gt;(fieldIndex) 访问, 对标 chunk.GetComponentArray&lt;T&gt;(offset)。
/// </summary>
public unsafe struct ContactStore : IDisposable
{
    // ════════════════════════════════════════════════════
    //  SideStoreBlock (ECS 扩展模块, 管理全部 SoA + FreeList + Revision)
    // ════════════════════════════════════════════════════
    public SideStoreBlock Block;

    // ════════════════════════════════════════════════════
    //  Group A: Contact 查找 (NarrowPhase 并发只读)
    // ════════════════════════════════════════════════════

    /// <summary>
    /// Contact 查找表。Key = PackedContactKey (long), Value = ContactStore 内索引。
    /// PackedContactKey = ((long)min(shapeA, shapeB) << 32) | (uint)max(shapeA, shapeB)。
    /// NarrowPhasePerCellJob 并发只读, MergeContactsJob 单线程读写。
    /// </summary>
    public NativeHashMap<long, int> ContactMap;

    // ════════════════════════════════════════════════════
    //  Group B: 身份标识 (Identity + Pair)
    //  写入: MergeContactsJob (创建时)
    //  读取: Prepare, IslandMerge, ConstraintPrepare, EventCollector
    // ════════════════════════════════════════════════════

    /// <summary>Body A 的 ECS EntityIndex (BodyHandle.Entity.Index)</summary>
    public int* BodyEntityIdxA;      // 4B/contact

    /// <summary>Body B 的 ECS EntityIndex</summary>
    public int* BodyEntityIdxB;      // 4B/contact

    /// <summary>
    /// Shape A 的 PackedShapeId。位布局: bits[0:23]=EntityIndex, bits[24:31]=SlotIndex。
    /// 编码: (entityIdx & 0x00FFFFFF) | (slotIdx << 24)。
    /// 解码: entityIdx = packed & 0x00FFFFFF, slotIdx = (packed >> 24) & 0xFF。
    /// 用于 ContactMap Key 生成 + EventCollector 构造 ShapeHandle。
    /// </summary>
    public int* PackedShapeIdA;      // 4B/contact

    /// <summary>Shape B 的 PackedShapeId (位布局同 PackedShapeIdA)</summary>
    public int* PackedShapeIdB;      // 4B/contact

    /// <summary>
    /// 碰撞对类型。MergeContactsJob 创建时写入, Prepare 读取选择 Softness。
    /// 0=Dynamic-Dynamic, 1=Dynamic-Static, 2=Dynamic-Kinematic。
    /// </summary>
    public byte* PairType;           // 1B/contact

    // ════════════════════════════════════════════════════
    //  Group C: 碰撞流形 (Manifold AoS)
    //  写入: MergeContactsJob (碰撞结果), StoreImpulses (冲量回写)
    //  读取: Prepare (构建 FPW4), EventCollector (Hit 冲量)
    // ════════════════════════════════════════════════════

    /// <summary>
    /// 碰撞流形 AoS。包含法线、接触点 (锚点/分离/冲量)、接触点数。
    /// ~216B/contact。Prepare 整体读取构建 ContactConstraintFPW4。
    /// StoreImpulses 子步后写回 NormalImpulse/TangentImpulse/MaxNormalImpulse。
    /// MergeContactsJob 写入碰撞检测结果 + 匹配旧接触点的 warm-start 冲量。
    /// ManifoldPoint.Id 用于跨帧接触点匹配 (warm-start 冲量传递)。
    /// </summary>
    public Manifold* Manifolds;      // ~216B/contact

    // ════════════════════════════════════════════════════
    //  Group D: 材质混合 (Material)
    //  写入: MergeContactsJob (NarrowPhase 混合结果)
    //  读取: Prepare (构建 FPW4.Friction/Restitution)
    // ════════════════════════════════════════════════════

    /// <summary>混合摩擦系数 = sqrt(frictionA * frictionB)</summary>
    public long* MixedFrictions;     // 8B/contact (FP.RawValue)

    /// <summary>混合弹性系数 = max(restitutionA, restitutionB)</summary>
    public long* MixedRestitutions;  // 8B/contact (FP.RawValue)

    /// <summary>切线速度 (传送带效果), 通常为 0</summary>
    public long* TangentSpeeds;      // 8B/contact (FP.RawValue)

    // ════════════════════════════════════════════════════
    //  Group E: GJK 缓存 (NarrowPhase 专用)
    //  写入: MergeContactsJob (GJK 结果回写)
    //  读取: NarrowPhasePerCellJob (TryGetCache, 并发只读)
    // ════════════════════════════════════════════════════

    /// <summary>
    /// GJK 单纯形缓存。ChainSegment-Capsule/Polygon 碰撞对依赖 warm-start。
    /// 12B/contact, 统一存储 (非 ChainSegment 对的 Count=0, 不影响)。
    /// </summary>
    public DistanceCache* Caches;    // 12B/contact

    // ════════════════════════════════════════════════════
    //  Group F: 生命周期 + 事件标志 (Lifecycle + Flags)
    //  写入: MergeContactsJob (FrameAlive, SimFlags 状态转换),
    //        EventCollectorJob (清除 StartedTouching/StoppedTouching)
    //  读取: MergeContactsJob (SweepStale), EventCollectorJob (事件判定)
    // ════════════════════════════════════════════════════

    /// <summary>
    /// 模拟标志 (per-frame 状态)。
    /// 位定义: TouchingFlag(0x01), Disjoint(0x02), StartedTouching(0x04),
    ///         StoppedTouching(0x08), EnableHitEvent(0x10), EnablePreSolveEvents(0x20)。
    /// MergeContactsJob 根据碰撞结果设置 Touching/Started/Stopped。
    /// EventCollectorJob 读取后清除 Started/Stopped。
    /// </summary>
    public byte* SimFlags;           // 1B/contact

    /// <summary>
    /// 持久标志 (创建时设置, 不随帧变化)。
    /// 位定义: SensorFlag(0x01), EnableSensorEvents(0x02), EnableContactEvents(0x04)。
    /// </summary>
    public byte* ContactFlags;       // 1B/contact

    /// <summary>
    /// 本帧活跃标记。MergeContactsJob Phase 1 MemSet 清零,
    /// Phase 2 更新/创建时设 true, Phase 3 SweepStale 检查。
    /// </summary>
    public byte* FrameAlive;         // 1B/contact

    // ════════════════════════════════════════════════════
    //  Group G: 岛屿链接 (M06 Island)
    //  写入: IslandSystem (Merge/Split), MergeContactsJob (新 Contact 分配岛屿)
    //  读取: IslandSystem (DFS traversal), SleepIslandSystem, ConstraintPrepare
    // ════════════════════════════════════════════════════

    /// <summary>所属岛屿的稳定 ID (IslandStore 索引)</summary>
    public int* IslandId;            // 4B/contact

    /// <summary>
    /// 逻辑集合标记: AwakeSet(2) 或 SleepingSet(3)。
    /// 不是物理数据迁移, 仅标记位。ConstraintPrepare 跳过 Sleeping contacts。
    /// </summary>
    public byte* SetIndex;           // 1B/contact

    /// <summary>岛屿内 Contact 双向链表 — 前驱 (ContactStore 索引, NullIndex=-1 表示链头)</summary>
    public int* IslandPrev;          // 4B/contact

    /// <summary>岛屿内 Contact 双向链表 — 后继 (ContactStore 索引, NullIndex=-1 表示链尾)</summary>
    public int* IslandNext;          // 4B/contact

    // ════════════════════════════════════════════════════
    //  Group H: Body-Contact 边链表 (per-body 遍历)
    //  写入: MergeContactsJob (创建/销毁时维护), DestroyBody
    //  读取: IslandSystem DFS Split (per-body contact 枚举)
    //  编码: ContactKey = contactIndex << 1 | edgeIndex (0=A, 1=B)
    // ════════════════════════════════════════════════════

    /// <summary>Body A 侧边链表 — 前驱 ContactKey (NullIndex=-1 表示链头)</summary>
    public int* EdgePrevKeyA;        // 4B/contact

    /// <summary>Body A 侧边链表 — 后继 ContactKey</summary>
    public int* EdgeNextKeyA;        // 4B/contact

    /// <summary>Body B 侧边链表 — 前驱 ContactKey</summary>
    public int* EdgePrevKeyB;        // 4B/contact

    /// <summary>Body B 侧边链表 — 后继 ContactKey</summary>
    public int* EdgeNextKeyB;        // 4B/contact

    // ════════════════════════════════════════════════════
    //  Group I: 图着色 (M03 ConstraintPrepare)
    //  写入: ConstraintPrepareSystem (per-island 着色)
    //  读取: 仅调试/统计 (实际 Prepare 通过 GraphColor.ContactIndices 访问)
    // ════════════════════════════════════════════════════

    /// <summary>
    /// 分配的颜色编号 (0-10 正式色, 11=overflow, 0xFF=未着色)。
    /// ConstraintPrepareSystem 为每个 awake contact 赋值。
    /// Sleeping contact 不参与着色 (SetIndex == SleepingSet 时跳过)。
    /// </summary>
    public byte* ColorIndex;         // 1B/contact

    /// <summary>
    /// 在该颜色 ContactIndices 列表中的索引。
    /// 调试用, 实际 Prepare 通过 GraphColor.ContactIndices 遍历。
    /// </summary>
    public int* LocalIndex;          // 4B/contact
}
```

---

## 内存分析

### Per-Contact 字段大小

| Group | 字段 | 大小 |
|-------|------|------|
| B: Identity | BodyEntityIdxA/B, PackedShapeIdA/B, PairType | 17B |
| C: Manifold | Manifold (AoS) | ~216B |
| D: Material | MixedFriction/Restitution/TangentSpeed | 24B |
| E: GJK Cache | DistanceCache | 12B |
| F: Lifecycle | SimFlags + ContactFlags + FrameAlive | 3B |
| G: Island | IslandId + SetIndex + IslandPrev/Next | 13B |
| H: BodyEdge | EdgePrev/NextKeyA/B | 16B |
| I: Coloring | ColorIndex + LocalIndex | 5B |
| **Total** | | **306B/contact** |

### 内存占用估算

| 规模 | Contact 数 | SoA 数据 | ContactMap (HashMap) | 合计 |
|------|-----------|---------|---------------------|------|
| 小型 | 1K | ~306KB | ~32KB | ~338KB |
| 中型 | 5K | ~1.5MB | ~160KB | ~1.7MB |
| 大型 | 10K | ~3.1MB | ~320KB | ~3.4MB |

**对比旧 Box2D v3**: ContactSim (class, ~200B) + Contact (class, ~120B) = ~320B/contact + 对象头 40B = ~360B。新 SoA 306B/contact, **节省 15%**, 且零 GC。

### Cache 行为分析

| 管线阶段 | 访问的 SoA 数组 | Working Set (10K contacts) |
|---------|----------------|--------------------------|
| NarrowPhase TryGetCache | ContactMap + Caches | ~32KB + 120KB = ~152KB (L2) |
| MergeContacts | Manifolds + Caches + Material + Flags + FrameAlive | ~2.7MB (L3) |
| IslandMerge | BodyEntityIdxA/B + IslandId + SetIndex | ~90KB (L2) |
| ConstraintPrepare | BodyEntityIdxA/B + IslandId + ColorIndex + LocalIndex | ~100KB (L2) |
| Prepare (Solver) | BodyEntityIdxA/B + Manifolds + Material + PairType | ~2.6MB (L3, per-island 子集驻留 L2) |
| StoreImpulses | Manifolds (仅写 impulse 字段) | ~2.2MB (L3, 子集写) |
| EventCollector | SimFlags + PackedShapeIdA/B + Manifolds (impulse) | ~90KB + 条件读 |

**关键性能特征**:
- **Solve 热循环 (16次/帧) 完全不访问 ContactStore** — 仅操作 ContactConstraintFPW4 + BodyStateSoA
- **Prepare 按 island 子集访问** — 50-body island ~100 contacts ≈ 30KB Manifold, 可驻留 L2
- **MergeContacts 是唯一 L3 级别操作** — 单线程顺序写, prefetch 友好

---

## M02 贡献: NarrowPhase 接口

### ContactMap (Contact 快速查找)

```csharp
/// <summary>
/// Contact 查找表。Key = PackedContactKey (long), Value = ContactStore 内索引。
/// PackedContactKey 编码: ((long)min(shapeA, shapeB) << 32) | (uint)max(shapeA, shapeB)。
/// 其中 shapeA/shapeB 是 OrigPackedShapeIds (位布局见 HandleTypes.md §PackedShapeId: bits[0:23]=EntityIndex, bits[24:31]=SlotIndex)。
///
/// 线程安全:
///   - NarrowPhasePerCellJob: 只读 (TryGetCache), 多线程并发安全
///   - MergeContactsJob: 读写 (单线程), 负责 Add/Remove
/// </summary>
public NativeHashMap<long, int> ContactMap;
```

### TryGetCache (NarrowPhasePerCellJob 只读接口)

```csharp
/// <summary>
/// 查找已有 Contact 的 DistanceCache (GJK warm-start)。
/// Key = (min(shapeA, shapeB), max(shapeA, shapeB)) 的 PackedContactKey。
/// 若无已有 Contact, 返回 default DistanceCache (Count=0, GJK 从零开始)。
///
/// 线程安全: 只读访问 ContactMap + Caches, 多个 NarrowPhasePerCellJob 并发安全。
/// 性能: HashMap TryGetValue ~15 cycles (L1/L2 命中), default 返回 ~1 cycle。
/// </summary>
[MethodImpl(MethodImplOptions.AggressiveInlining)]
public readonly DistanceCache TryGetCache(int packedShapeIdA, int packedShapeIdB)
{
    int keyA = math.min(packedShapeIdA, packedShapeIdB);
    int keyB = math.max(packedShapeIdA, packedShapeIdB);
    long key = ((long)keyA << 32) | (uint)keyB;

    if (ContactMap.TryGetValue(key, out int contactIdx))
        return Caches[contactIdx];

    return default;
}
```

### MergeContactsJob 写回路径

```
MergeContactsJob (单线程, 每帧一次):

  Phase 1: ClearFrameAliveFlags
    UnsafeUtility.MemSet(FrameAlive, 0, Block.Capacity)

  Phase 2: 遍历所有 CellContactOutput 中的 ContactCandidate
    key = MakePackedContactKey(candidate.PackedShapeIdA, candidate.PackedShapeIdB)

    if ContactMap.TryGetValue(key) → existingIdx:
      // 更新已有 Contact
      Manifolds[existingIdx]         = candidate.Manifold
      Caches[existingIdx]            = candidate.Cache
      MixedFrictions[existingIdx]    = candidate.MixedFriction.RawValue
      MixedRestitutions[existingIdx] = candidate.MixedRestitution.RawValue
      FrameAlive[existingIdx]        = 1

      // Warm-start 冲量匹配: 按 ManifoldPoint.Id 比较 (O(N), N≤2)
      // 新帧 Manifold 中匹配到旧 Id 的点继承 NormalImpulse/TangentImpulse
      // 未匹配的新点冲量为 0 (无 warm start)

      // SimFlags 状态转换
      bool wasTouching = (SimFlags[existingIdx] & TouchingFlag) != 0;
      bool nowTouching = candidate.Manifold.PointCount > 0;
      if (nowTouching) SimFlags[existingIdx] |= TouchingFlag;
      else             SimFlags[existingIdx] &= ~TouchingFlag;
      if (!wasTouching && nowTouching) SimFlags[existingIdx] |= StartedTouching;
      if (wasTouching && !nowTouching) SimFlags[existingIdx] |= StoppedTouching;

    else:
      // 创建新 Contact
      newIdx = AllocContact()
      写入 Group B (Identity), Group C (Manifold), Group D (Material),
           Group E (Cache), Group F (Flags), Group G (Island: 初始未分配),
           Group H (BodyEdge: 插入 body A/B 的链表头)
      ContactMap.Add(key, newIdx)

  Phase 3: SweepStaleContacts (SIMD 4-wide)
    FrameAlive==false 且上帧 Touching → 标记 StoppedTouching (首次)
    FrameAlive==false 且上帧已 NotTouching → FreeContact (延迟 1 帧, 允许 M04 事件)
```

### DistanceCache 生命周期

```
帧 N:
  ContactStore: ContactMap + Caches[N_contacts]
      ↓ (并发只读)
  NarrowPhasePerCellJob.ProcessPair:
      cache = ContactStore->TryGetCache(origA, origB)    ← 读取上帧 cache
      manifold = CollideFromBuffer(..., ref cache)        ← GJK 使用 + 更新
      output.Add(ContactCandidate { Cache = cache, ... }) ← 携带到输出
      ↓
  MergeContactsJob:
      ContactStore.Caches[idx] = candidate.Cache          ← 写回
帧 N+1:
  NarrowPhasePerCellJob 再次读取 ...
```

---

## M03 贡献: Solver 数据流

### Prepare 阶段读取 (ContactSolverFunc.PrepareContactsTask)

Prepare 从 ContactStore 读取以下字段, 构建 `ContactConstraintFPW4`:

```
per awake contact (通过 GraphColor.ContactIndices[i] 索引):
  idx = contactIndices[i]

  // Body 引用解析: EntityIndex → SimIndex
  simA = EntityToSim[BodyEntityIdxA[idx]]
  simB = EntityToSim[BodyEntityIdxB[idx]]

  // Manifold 整体读取
  manifold = Manifolds[idx]
    → Normal, Point1/2.AnchorA/B, Point1/2.Separation, PointCount

  // Material
  friction    = FP.FromRaw(MixedFrictions[idx])
  restitution = FP.FromRaw(MixedRestitutions[idx])

  // 软约束参数选择
  softness = (PairType[idx] == DS) ? StaticSoftness : ContactSoftness

  // Body 常量缓存 (从 BodySimSoA, 非 ContactStore)
  invMassA = BodySimSoA.InvMass[simA]   ← 缓存到 FPW4.InvMassA
  invIA    = BodySimSoA.InvInertia[simA] ← 缓存到 FPW4.InvIA
```

**关键**: Prepare 完成后, Solve 热循环 **不再访问 ContactStore**。所有数据已缓存到 ContactConstraintFPW4 + BodyStateSoA。

### StoreImpulses 阶段回写 (ContactSolverFunc.StoreImpulsesTask)

子步循环完成后, 将求解结果写回 Manifold (warm-start 缓存, 供下帧使用):

```csharp
/// <summary>
/// 将求解后的冲量从 FPW4 写回 ContactStore.Manifolds。
/// per ContactConstraintFPW4, 解包 4 lane 到各自的 Manifold:
///   manifold.Point1.NormalImpulse  = fpw4.NormalImpulse1[lane]
///   manifold.Point1.TangentImpulse = fpw4.TangentImpulse1[lane]
///   manifold.Point1.MaxNormalImpulse = fpw4.MaxNormalImpulse1[lane]  (Restitution 用)
///   manifold.Point2.* (同理)
///
/// 写入模式: 随机写 (per-color 的 Contact 在 ContactStore 中非连续)。
/// 性能: 每 FPW4 写 4 个 Manifold 的 impulse 字段 (offset 固定, ~12 store/FPW4)。
/// 频率: 1次/帧 (非子步内), 不在热路径。
/// </summary>
```

### 图着色元数据

ConstraintPrepareSystem 为每个 awake contact 分配颜色:

```
per awake island:
  graph = island.SolveData.Graph
  graph.PrepareColoring(island.SimBodyCount)

  遍历 island 内 contact 链表 (HeadContact → IslandNext):
    localA = EntityToSim[BodyEntityIdxA[idx]] - island.SimStartIndex
    localB = EntityToSim[BodyEntityIdxB[idx]] - island.SimStartIndex
    color = graph.AssignContactColor(localA, localB)

    ColorIndex[idx] = (byte)color
    LocalIndex[idx] = graph.Colors[color].ContactIndices.Length - 1
    graph.Colors[color].ContactIndices.Add(idx)
```

---

## M04 贡献: 事件标志

### SimFlags 位定义

```csharp
/// <summary>
/// Contact 模拟标志 (byte, 节省内存, 对齐旧 ContactSimFlags)。
/// per-frame 状态, MergeContactsJob 写入, EventCollectorJob 读取后清除。
/// </summary>
[Flags]
public enum ContactSimFlag : byte
{
    /// <summary>形状正在接触 (仅 Contact 对; Sensor 对不进入 ContactStore, 见 M08)</summary>
    TouchingFlag        = 0x01,
    /// <summary>AABB 不再重叠 (BroadPhase disjoint)</summary>
    Disjoint            = 0x02,
    /// <summary>本帧开始接触 (NotTouching → Touching)</summary>
    StartedTouching     = 0x04,
    /// <summary>本帧停止接触 (Touching → NotTouching)</summary>
    StoppedTouching     = 0x08,
    /// <summary>启用 Hit 事件 (碰撞冲量超阈值)</summary>
    EnableHitEvent      = 0x10,
    /// <summary>启用 PreSolve 回调</summary>
    EnablePreSolveEvent = 0x20,
}
```

### ContactFlags 位定义

```csharp
/// <summary>
/// Contact 持久标志 (byte, 创建时设置)。
/// 来自参与碰撞的两个 Shape 的配置 (OR 合并)。
/// 注意: Sensor 对不进入 ContactStore (NarrowPhase 路径分离, 见 M08/SensorFlags.md §3-4),
/// 因此此枚举不含 Sensor 相关位。
/// </summary>
[Flags]
public enum ContactFlag : byte
{
    /// <summary>启用 Contact Begin/End 事件</summary>
    EnableContactEvents  = 0x01,
}
```

### EventCollectorJob 访问模式

```
EventCollectorJob (单线程 IJob, 管线 Step #13):

  // ── Loop 1: Contact 事件 (遍历 ContactStore awake contacts) ──
  遍历 awake contact 索引:
    flags = SimFlags[idx]

    if (flags & StartedTouching):
      if (ContactFlags[idx] & EnableContactEvents):
        构造 ContactBeginTouchEvent (从 PackedShapeIdA/B 推导 ShapeHandle)

    if (flags & StoppedTouching):
      if (ContactFlags[idx] & EnableContactEvents):
        构造 ContactEndTouchEvent

    if (flags & TouchingFlag) && (flags & EnableHitEvent):
      maxImpulse = max(Manifolds[idx].Point1.NormalImpulse, Point2.NormalImpulse)
      if maxImpulse > HitEventThreshold:
        构造 ContactHitEvent (Point, Normal, ApproachSpeed)

    // 清除已处理的瞬态标志
    SimFlags[idx] &= ~(StartedTouching | StoppedTouching)

  // ── Loop 2: Sensor 事件 (遍历 SensorStore, 见 M08/SensorContactLifecycle.md) ──
  // Sensor 对不在 ContactStore 中, 由 SensorStore 双缓冲 merge 产生:
  for each sensor where HasChanges == true:
    DetectSensorEvents(Overlaps1, Overlaps2):
      → SensorBeginTouchEvent / SensorEndTouchEvent
```

---

## M06 贡献: 岛屿链接

### Island 内 Contact 双向链表

每个 Island 维护一个 Contact 链表 (Island.HeadContact → ContactStore.IslandNext → ... → Island.TailContact):

```
Island {
  HeadContact: int  → ContactStore 中第一个 Contact 的索引
  TailContact: int  → ContactStore 中最后一个 Contact 的索引
  ContactCount: int
}

ContactStore per contact:
  IslandId:   该 contact 所属 island
  IslandPrev: island 链中前一个 contact (-1 = 链头)
  IslandNext: island 链中后一个 contact (-1 = 链尾)
  SetIndex:   AwakeSet(2) 或 SleepingSet(3)
```

**插入** (O(1), 尾部追加):
```csharp
IslandPrev[newIdx] = island.TailContact;
IslandNext[newIdx] = NullIndex;
if (island.TailContact != NullIndex)
    IslandNext[island.TailContact] = newIdx;
else
    island.HeadContact = newIdx;
island.TailContact = newIdx;
island.ContactCount++;
```

**删除** (O(1)):
```csharp
int prev = IslandPrev[idx], next = IslandNext[idx];
if (prev != NullIndex) IslandNext[prev] = next;
else island.HeadContact = next;
if (next != NullIndex) IslandPrev[next] = prev;
else island.TailContact = prev;
island.ContactCount--;
```

### Body-Contact 边链表

per-Body 维护一个 Contact 链表, 用于 Island DFS Split 时枚举 body 的所有 contact:

```
BodyColdData {
  HeadContactKey: int   → 第一个 ContactKey
  ContactCount:   int
}

ContactKey 编码: contactIndex << 1 | edgeIndex (0=A侧, 1=B侧)

遍历 body 的所有 contacts:
  key = body.HeadContactKey
  while (key != NullIndex):
    contactIdx = key >> 1
    edgeIndex  = key & 1
    // 此 contact 中, body 是 A 侧还是 B 侧
    otherBody = (edgeIndex == 0) ? BodyEntityIdxB[contactIdx] : BodyEntityIdxA[contactIdx]
    // 下一个 contact key
    key = (edgeIndex == 0) ? EdgeNextKeyA[contactIdx] : EdgeNextKeyB[contactIdx]
```

### SetIndex (Flag-based Sleep)

```
Contact 不在 SolverSet 间物理迁移。SetIndex 仅为逻辑标记:
  AwakeSet(2): 正常参与碰撞检测和求解
  SleepingSet(3): 跳过 NarrowPhase + Solver + 图着色

Sleep/Wake 转换:
  Sleep: SetIndex = SleepingSet (不移动数据)
  Wake:  SetIndex = AwakeSet
```

---

## SIMD 优化: ClearFrameAliveFlags + SweepStaleContacts

### ClearFrameAliveFlags (SIMD MemSet)

```csharp
/// <summary>
/// 批量清零所有 Contact 的 FrameAlive 标志。
/// 使用 UnsafeUtility.MemSet 替代逐元素标量清零。
/// 范围 = Block.Capacity (SideStoreBlock FreeList 模式下任意槽位可能被占用)。
/// 性能: 10K contacts × 1B → ~500 cycles (memset, 含 cache line 预取)
///        vs 标量逐元素 ~20K cycles。
/// MergeContactsJob.Execute Phase 1 调用。
/// </summary>
[MethodImpl(MethodImplOptions.AggressiveInlining)]
public void ClearFrameAliveFlags()
{
    UnsafeUtility.MemSet(FrameAlive, 0, Block.Capacity * sizeof(byte));
}
```

### SweepStaleContacts (int4 批量扫描)

```csharp
/// <summary>
/// 批量扫描 stale contacts。4-wide 检查 FrameAlive, 收集需处理的索引。
/// 两状态转换:
///   FrameAlive==false 且上帧 Touching → 设 StoppedTouching (首次, 保留 1 帧供 M04)
///   FrameAlive==false 且上帧已 StoppedTouching → FreeContact (延迟删除)
///
/// 性能: 10K contacts, 4-wide → 2500 次 int4 加载。
///        ~15K cycles vs 标量 ~40K cycles (−62%)。
/// MergeContactsJob.Execute Phase 3 调用。
/// </summary>
public void SweepStaleContacts()
{
    int cap = Block.Capacity;
    for (int i = 0; i < cap; i += 4)
    {
        int batch = math.min(4, cap - i);
        bool4 validLane = new bool4(batch >= 1, batch >= 2, batch >= 3, batch >= 4);

        int4 alive = new int4(
            batch >= 1 ? FrameAlive[i]     : 1,
            batch >= 2 ? FrameAlive[i + 1] : 1,
            batch >= 3 ? FrameAlive[i + 2] : 1,
            batch >= 4 ? FrameAlive[i + 3] : 1);

        bool4 stale = (alive == 0) & validLane;
        if (!math.any(stale)) continue;

        for (int j = 0; j < batch; j++)
        {
            if (!stale[j]) continue;
            int idx = i + j;
            if ((SimFlags[idx] & (byte)ContactSimFlag.StoppedTouching) != 0)
                FreeContact(idx);
            else if ((SimFlags[idx] & (byte)ContactSimFlag.TouchingFlag) != 0)
            {
                SimFlags[idx] &= unchecked((byte)~(byte)ContactSimFlag.TouchingFlag);
                SimFlags[idx] |= (byte)ContactSimFlag.StoppedTouching;
            }
        }
    }
}
```

### SIMD 优化收益

| 操作 | 标量 (10K) | SIMD | 节省 |
|------|-----------|------|------|
| ClearFrameAliveFlags | ~20K cycles (~7 μs) | ~500 cycles (~0.2 μs) | **−97%** |
| SweepStaleContacts | ~40K cycles (~14 μs) | ~15K cycles (~5 μs) | **−62%** |
| **MergeJob 总计** | ~25 μs | ~10 μs | **−60%** |

---

## 公共 API

### AllocContact / FreeContact

```csharp
/// <summary>
/// 分配一个 Contact 槽位。委托 SideStoreBlock.AllocateOrGrow():
/// FreeList 弹出, FreeList 耗尽时自动 2x 扩容 (Realloc + 逐字段拷贝 + 新 FreeList)。
/// Block.Count++ 自动维护。返回稳定索引。
/// 扩容后需刷新缓存指针 (RefreshCachedPointers)。
/// </summary>
[MethodImpl(MethodImplOptions.AggressiveInlining)]
public int AllocContact()
{
    bool grew;
    int idx = Block.AllocateOrGrow(out grew);
    if (grew) RefreshCachedPointers();
    return idx;
}

/// <summary>
/// 释放一个 Contact 槽位。从 ContactMap 移除, 从 Island 链和 BodyEdge 链摘除,
/// 归还 SideStoreBlock FreeList (Block.Free → Revision++, Block.Count--)。
/// 不清零数据 (下次 Alloc 时覆盖写入)。
/// </summary>
public void FreeContact(int idx)
{
    // 1. 从 ContactMap 移除
    long key = MakePackedContactKey(PackedShapeIdA[idx], PackedShapeIdB[idx]);
    ContactMap.Remove(key);

    // 2. 从 Island 链表摘除 (O(1))
    UnlinkFromIsland(idx);

    // 3. 从 Body A/B 边链表摘除 (O(1))
    UnlinkFromBodyEdge(idx);

    // 4. 归还 SideStoreBlock FreeList (Revision++, Count--)
    Block.Free(idx);
}
```

### ShapeHandle 构造 (EventCollectorJob 用)

```csharp
/// <summary>
/// 从 PackedShapeId 构造 ShapeHandle (事件输出用)。
/// PackedShapeId 位布局: bits[0:23]=EntityIndex, bits[24:31]=SlotIndex。
/// 编码: packed = (entityIdx & 0x00FFFFFF) | (slotIdx << 24)
/// 与 ShapeHandle 低 32 位布局一致 (见 HandleTypes.md)。
/// Revision 从 ShapeStore 的 Companion Chunk ShapeCold.Revision 读取。
/// </summary>
[MethodImpl(MethodImplOptions.AggressiveInlining)]
public static ShapeHandle MakeShapeHandle(int packedShapeId, ushort worldIndex, ShapeStore* shapes)
{
    int entityIndex = packedShapeId & 0x00FFFFFF;
    int slotIndex = (packedShapeId >> 24) & 0xFF;
    ushort revision = shapes->GetRevision(entityIndex, slotIndex);
    return new ShapeHandle(entityIndex, slotIndex, worldIndex, revision);
}
```

---

## 接口契约汇总

| 消费方 | 读取字段 | 写入字段 |
|-------|---------|---------|
| NarrowPhasePerCellJob (并发) | ContactMap, Caches | (无) |
| MergeContactsJob (单线程) | 全部 Group | Manifolds, Caches, Material, Flags, FrameAlive, ContactMap, BodyEdge |
| IslandMerge (M06) | BodyEntityIdxA/B, IslandId | IslandId, IslandPrev/Next |
| IslandSplit DFS (M06) | EdgeNext/PrevKeyA/B, BodyEntityIdxA/B | IslandId, IslandPrev/Next |
| ConstraintPrepare (M03) | BodyEntityIdxA/B, IslandId, SetIndex | ColorIndex, LocalIndex |
| Prepare (M03 Solver) | BodyEntityIdxA/B, Manifolds, Material, PairType | (无) |
| StoreImpulses (M03) | (无) | Manifolds (impulse 子字段) |
| EventCollector (M04) | SimFlags, ContactFlags, PackedShapeIdA/B, Manifolds (impulse) | SimFlags (清除 Started/Stopped) |
| SleepIslandSystem (M06) | IslandId | SetIndex |

---

## DestroyContact 完整副作用链

Runtime API (SetBodyType / DisableBody / SetShapeFilter / DestroyBody) 需要销毁 Contact。
完整链路 (对标 Box2D v3 `b2DestroyContact`, 参见 [BodyShapeRuntimeAPI.md](../Infrastructure/BodyShapeRuntimeAPI.md)):

```csharp
/// <summary>
/// 销毁单个 Contact。从 ContactStore 释放槽位并清理所有关联数据结构。
/// 
/// 副作用链:
///   1. ContactMap 移除: HashMap.Remove(pairKey)
///   2. Body-Contact 边链表解链: bodyA/B 的 ContactEdge 链表中摘除本 Contact
///      (更新 HeadContactKey, PrevKey/NextKey, ContactCount)
///   3. Island-Contact 链表解链: 如果 Contact 在某 island 中, 从 island 的 Contact 链表移除
///   4. ConstraintGraph 移除: 如果 Contact 已着色, 从 graph 的颜色列表中移除
///   5. Island 标记 dirty: 标记相关 island 为 dirty (下帧 DFS Split 检查连通性)
///   6. FreeList 归还: contactSlot 归还 FreeList
///
/// wakeTouchingBodies: 由调用者决定是否唤醒另一端 body (通常 = true)。
/// 调用约束: 必须在 Step 外调用 (IsLocked = false) 或在 MergeContactsJob 单线程上下文中。
/// </summary>
public void DestroyContact(int contactId, ref PhysicsWorld world)
{
    // 1. ContactMap.Remove
    // 2. 解链 body A 边链表 (BodyCold.HeadContactKey, EdgeNextKeyA/PrevKeyA)
    // 3. 解链 body B 边链表
    // 4. 解链 island Contact 链表 (IslandPrev/Next)
    // 5. 如果 ColorIndex != -1: ConstraintGraph.RemoveFromColor
    // 6. 标记 IslandStore.MarkDirty(islandId)
    // 7. FreeList.Free(contactId)
}
```

---

## 与旧 Box2D v3 的设计差异

| 方面 | 旧 FixedBox2DV3 | 新 ContactStore |
|------|-----------------|----------------|
| 存储 | ContactSim (class, AoS) + Contact (class, AoS) | 统一 SoA, unsafe struct |
| 内存 | managed heap, GC 压力 | Allocator.Persistent, 零 GC |
| InvMass/InvI | 存储在 ContactSim | **不存储** — Prepare 从 BodySimSoA 缓存到 FPW4 |
| BodySimIndex | 存储在 ContactSim | **不存储** — Prepare 通过 EntityToSim 解析 |
| ContactId | 显式字段 | **不存储** — 数组索引即 ContactId |
| SolverSet 迁移 | Contact 在 SolverSet 间物理迁移 | **仅 Flag** — SetIndex 标记, 数据不移动 |
| 碰撞分发 | 虚调用 / switch | 静态函数表 (数据驱动) |
| 图着色 | 全局 ConstraintGraph | **Per-Island** IslandConstraintGraph |
| Manifold impulse | 存储在 ManifoldPoint 中 | 相同 (AoS Manifold, StoreImpulses 写回) |
