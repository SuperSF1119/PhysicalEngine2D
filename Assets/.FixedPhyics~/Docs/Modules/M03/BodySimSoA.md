# BodySimSoA (求解器瞬态 Body 常量)

> 所属模块: [M03 TGS GraphColoring](../Module_03_TGS_GraphColoring.md)  
> 目标文件: `Solver/BodySimSoA.cs`  
> 复用参考: `FixedBox2DV3/Dynamics/BodySim.cs`  
> 关联: [BodyStateSoA](BodyStateSoA.md) (独立 struct, 不同读写模式)

## 职责

Body "常量" 数据的扁平 SoA 缓冲区。从 ECS Body Archetype Gather 到连续内存布局, 供 TGS 全程使用。TGS 子步循环内绝大部分字段为只读 (仅 `IsSpeedCapped` 可写)。

对应 Box2D v3 中 `BodySim` 的角色: 存储 body 的质量、阻尼、力、标志等在一帧内不变 (或仅由物理管线写入) 的属性。

## 所属关系

- **逻辑所属**: PhysicsWorld 的成员 (唯一实例, 与 BodyStateSoA 并列)
- **布局**: **Island-segmented** — 全局单一分配, 按 island 分段连续排列。每个 island 的 bodies 在 SoA 中紧邻, IslandSolveData.SimStartIndex 记录起始偏移
- **写入来源**: [GatherScatterJobs](GatherScatterJobs.md) GatherJob (每帧, 按 island 分组写入)
- **读取者**: Per-Island IntegrateVelocitiesJob (全部字段), Per-Island ConstraintPrepare (PosX/PosY/RotC/RotS + InvMass/InvInertia), CCD (Flags/IsSpeedCapped)
- **写回目标**: [GatherScatterJobs](GatherScatterJobs.md) ScatterJob (Force/Torque 清零写回 ECS PhysForceAccum)

---

## Island-Segmented 布局

全局 BodySimSoA 按 island 分段连续排列。同一 island 的 bodies 紧邻存储, 不同 island 的段依次排列:

```
BodySimSoA.InvMass 数组 (示例):
┌─────┬─────────────────────────┬───────────────────────────┬────────────────┬───┐
│ [0] │ [1] [2] [3] ... [50]   │ [51] [52] [53] ... [120]  │ [121] ... [135]│   │
│哨兵 │ ← Island A (50 bodies) │ ← Island B (70 bodies)    │ ← Island C    │...│
└─────┴─────────────────────────┴───────────────────────────┴────────────────┴───┘

IslandSolveData[0]: SimStartIndex=1,   SimBodyCount=50   → SoA[1..50]
IslandSolveData[1]: SimStartIndex=51,  SimBodyCount=70   → SoA[51..120]
IslandSolveData[2]: SimStartIndex=121, SimBodyCount=15   → SoA[121..135]
```

**收益**: Per-Island TGS 求解只触碰 island 自己的 SoA 段。中小 island (≤200 bodies) 的 body 数据工作集 ≤ 4.8KB (BodyStateSoA 速度子集) + 20.4KB (BodySimSoA 常量)。但 Solve 热循环的 per-color working set 还包括 ContactConstraintFPW4 (~27KB/color @200 bodies), 因此 ≤64 bodies 的 per-color 总工作集 (~12KB) 驻留 L1, 65-200 bodies (~38KB) 驻留 L2。

**正确性**: SimIndex 只是数组下标, 排列顺序不影响计算语义。EntityToSim/SimToEntity 映射保证约束索引和 Scatter 写回的正确性。

**Gather 机制**: [GatherScatterJobs](GatherScatterJobs.md) 的 `IslandSortJob` 计算每个 island 的 SoA 偏移, `CopyJob` 根据 body 的 IslandId 将数据写入对应 island 段。

---

## 与 BodyStateSoA 的关系

BodySimSoA 和 BodyStateSoA 是两个 **完全独立** 的内存分配, 共享相同的 **island-segmented 布局** (每个 island 的 bodies 连续排列), 具有不同的读写模式:

| | BodyStateSoA | BodySimSoA |
|---|---|---|
| **内容** | 速度 + 增量位移/旋转 | 质量/阻尼/力/标志 |
| **TGS 内读写** | 每个阶段都 R/W | 仅 IntegrateVel 读, IsSpeedCapped 写 |
| **Solve 热循环** | R/W (速度) | **不接触** (InvMass/InvI 已缓存到 FPW4) |
| **每 Body 大小** | 56B (7 × 8B) | 102B (12×8B + 2×1B + 1×4B, SoA 无 padding) |
| **10K bodies** | 560 KB | 1020 KB |

分离理由:
1. Solve 热循环 (最耗时) 只触碰 BodyStateSoA, 不加载 BodySimSoA → 减少 cache 占用
2. BodyStateSoA 高频写 (每子步多次), BodySimSoA 几乎不写 → 避免 cache line 脏化传播
3. 独立分配 → 各自 64B 对齐, 无交叉 cache line 竞争

---

## SoA 字段

```csharp
/// <summary>
/// Body 常量数据的扁平 SoA 缓冲区。
/// 
/// 每帧由 GatherJob 从 ECS Chunks 收集, TGS 全程使用。
/// 绝大部分字段在 TGS 内只读, 仅 IsSpeedCapped 由 IntegrateVelocitiesJob 写入。
/// 帧间复用 (Reset 不 Free, 仅更新 Count)。
/// 
/// 对应 Box2D v3 BodySim 中的质量/阻尼/力/标志字段。
/// 
/// Index 0 = 哨兵 body (NullSimIndex):
///   InvMass=0, InvInertia=0, 所有力/阻尼/标志为零。
///   Static body 和 SIMD padding lane 引用此索引, ConstraintPrepare 缓存
///   InvMass[0]=0 到 FPW4, 冲量施加无效果。
///   Create 时一次性初始化, 帧间不变。真实 body 从 index 1 开始。
///   Capacity = MaxBody + 1 (含哨兵位)。
/// </summary>
public unsafe struct BodySimSoA : IDisposable
{
    // ═══════════════════════════════════════════════
    //  从 ECS Chunk Gather (TGS 全程只读)
    // ═══════════════════════════════════════════════

    // --- 帧起始变换 (来自 PhysTransform, ConstraintPrepare 只读) ---

    /// <summary>帧起始位置 X [Count] (Q31.32, Gather 时从 ECS PhysTransform 复制)</summary>
    public long* PosX;
    /// <summary>帧起始位置 Y [Count] (Q31.32)</summary>
    public long* PosY;
    /// <summary>帧起始旋转余弦 [Count] (Q31.32)</summary>
    public long* RotC;
    /// <summary>帧起始旋转正弦 [Count] (Q31.32)</summary>
    public long* RotS;

    // --- 质量属性 (来自 PhysMassProps) ---

    /// <summary>逆质量 [Count] (Q31.32, Static/Kinematic=0)</summary>
    public long* InvMass;
    /// <summary>逆惯性 [Count] (Q31.32, Static/Kinematic=0)</summary>
    public long* InvInertia;

    // --- 阻尼 (来自 PhysMassProps, per-body) ---

    /// <summary>线性阻尼系数 [Count] (Q31.32)</summary>
    public long* LinDamping;
    /// <summary>角阻尼系数 [Count] (Q31.32)</summary>
    public long* AngDamping;

    // --- 重力 (来自 PhysMotion) ---

    /// <summary>重力缩放因子 [Count] (Q31.32, Static=0)</summary>
    public long* GravityScale;

    // --- 累积力 (来自 PhysForceAccum, Scatter 时清零) ---

    /// <summary>累积外力 X [Count] (Q31.32)</summary>
    public long* ForceX;
    /// <summary>累积外力 Y [Count] (Q31.32)</summary>
    public long* ForceY;
    /// <summary>累积力矩 [Count] (Q31.32)</summary>
    public long* Torque;

    // --- 不变标志 (来自 PhysBodyState.Flags) ---

    /// <summary>
    /// Body 标志位 [Count]。
    /// bit 0: IsBullet (CCD 使用)
    /// bit 1: FixedRotation (角速度恒为 0)
    /// bit 2: AllowFastRotation (跳过角速度钳制, 用于车轮等圆形体)
    /// </summary>
    public byte* Flags;

    // ═══════════════════════════════════════════════
    //  每帧可变 (TGS 内写, CCD/BroadPhase 读)
    // ═══════════════════════════════════════════════

    /// <summary>
    /// 本帧速度是否被钳制 [Count]。
    /// IntegrateVelocitiesJob 写入 (线速度或角速度被钳制时置 1)。
    /// CCD 系统读取 (高速 body 需要连续碰撞检测)。
    /// #09 FinalizePositionsSystem 清零。
    /// </summary>
    public byte* IsSpeedCapped;

    // ═══════════════════════════════════════════════
    //  映射 (Gather 时建立)
    // ═══════════════════════════════════════════════

    /// <summary>
    /// simIndex → entityIndex 反向映射 [Count]。
    /// Scatter 阶段用于将 BodyStateSoA 结果写回 ECS Chunks。
    /// </summary>
    public int* SimToEntity;

    /// <summary>当前分配容量 (所有指针的数组长度)</summary>
    public int Capacity;
    /// <summary>当前有效 body 数 (Gather 后设置)</summary>
    public int Count;
}
```

**每 Body**: 12 × 8B (long) + 2 × 1B (byte) + 1 × 4B (int) = **102B** (SoA 各数组独立分配, 无 struct padding)  
**10K bodies**: **1020 KB**  
**合计 (+ BodyStateSoA 56B)**: 158B/body, 10K = **1.58 MB** (L2 可驻留)

注: 新增 PosX/PosY/RotC/RotS (32B) 为 Gather 阶段批量复制的帧起始变换, 使 Joint/Contact Prepare 从 BodySimSoA 密集索引读取, 消除 ECS Chunk 随机访问。

---

## 各管线阶段使用矩阵

```
管线阶段                    BodySimSoA 字段访问
──────────────────────────────────────────────────────────
#04 GatherSystem           WRITE 全部字段 (从 ECS Chunks 拷贝, 含 PhysTransform)
                           布局: 按 island 分段写入, 每 island 连续

#05 Per-Island ConstraintPrepare READ  PosX/PosY/RotC/RotS (帧起始变换, 计算世界锚点)
  (Contact + Joint)                InvMass, InvInertia
                                   (Contact: 缓存到 FPW4; Joint: 从 Joint SoA 缓存读)
                           范围: 仅读 island.SimStartIndex ~ SimStartIndex+SimBodyCount

IntegrateVelocities        READ  InvMass, InvInertia,
                                 LinDamping, AngDamping,
                                 GravityScale,
                                 ForceX, ForceY, Torque,
                                 Flags
                           WRITE IsSpeedCapped

WarmStart                  不接触 (InvMass/InvI 已缓存在 FPW4)
SolveBiased                不接触
IntegratePositions         不接触
SolveUnbiased              不接触
#07 Restitution            不接触
#08 StoreImpulses          不接触

#09 FinalizePositions      READ  SimToEntity (映射回 ECS)
(Scatter)                  WRITE IsSpeedCapped = 0 (清零)
                           Note: Force/Torque 通过 Scatter 写回
                                 ECS PhysForceAccum 后清零

#10 CCD                    READ  Flags (IsBullet), IsSpeedCapped
```

---

## Gather 来源映射

| BodySimSoA 字段 | ECS 来源组件 | 字段 |
|---|---|---|
| PosX | PhysTransform | PosX |
| PosY | PhysTransform | PosY |
| RotC | PhysTransform | RotC |
| RotS | PhysTransform | RotS |
| InvMass | PhysMassProps | InvMass |
| InvInertia | PhysMassProps | InvInertia |
| LinDamping | PhysMassProps | LinDamping |
| AngDamping | PhysMassProps | AngDamping |
| GravityScale | PhysMotion | GravityScale |
| ForceX | PhysForceAccum | ForceX |
| ForceY | PhysForceAccum | ForceY |
| Torque | PhysForceAccum | Torque |
| Flags | PhysBodyState | Flags |
| IsSpeedCapped | (初始化为 0) | — |
| SimToEntity | (Gather 时计算) | EntityIndex |

---

## 每帧可变标志归属总览

Box2D v3 的 `BodySim.flags` (uint32) 中混合了不变标志和每帧可变标志。在我们的 ECS 架构中按生命周期分离存储:

| 标志 | Box2D v3 来源 | 写入时机 | 读取时机 | 归属 |
|------|-------------|---------|---------|------|
| IsBullet | BodyDef (创建时) | 极少变 | CCD | PhysBodyState.Flags (InChunk) → Gather 到 BodySimSoA.Flags |
| FixedRotation | BodyDef / API | 极少变 | IntegrateVel | PhysBodyState.Flags (InChunk) → Gather 到 BodySimSoA.Flags |
| AllowFastRotation | BodyDef / API | 极少变 | IntegrateVel (角速度钳制) | PhysBodyState.Flags (InChunk) → Gather 到 BodySimSoA.Flags |
| IsSpeedCapped | 每子步写 | IntegrateVel | #10 CCD, #09 Finalize 清零 | BodySimSoA.IsSpeedCapped (瞬态) |
| IsFast | 每帧写 | #09 FinalizePositions 检测 | #10 CCD (bullet 收集) | BodySimSoA.IsSpeedCapped (复用, `displacement² > maxExtent² × 4` 时置 1, CCD 读取 IsBullet ∥ IsSpeedCapped 作为收集条件) |

不变标志存储在 InChunk 组件中 (SIMD Chunk 迭代友好), Gather 时拷贝到 BodySimSoA 供积分 Job 顺序读取。每帧可变标志直接存储在 BodySimSoA (瞬态扁平 SoA), 避免 TGS 子步内写回 Chunk 造成的 cache line 脏化和 false sharing。

**已废弃**: `EnlargeAABB` per-body 标志 — 已被 #11 BVHRefitSystem 的 per-Chunk ChunkDirtyFlags 方案 (方案 D) 替代, 详见 [BVHRefitSystem.md](../M02/BVHRefitSystem.md)。

**IsFast 细化 (冲突分析审阅)**: `IsFast` 不再作为独立字段。FinalizePositions (#09) 检测 `displacement² > maxExtent² × 4` 时将 `IsSpeedCapped` 置为 1 (复用同一 byte), CCD (#10) 收集条件为 `(Flags & IsBullet) != 0 || IsSpeedCapped != 0`, 清零在 CCD 后执行。

---

## 内存管理

- **分配**: PhysicsWorld.Create 时分配初始容量 (建议 4095+1, +1 为哨兵, 总 4096 = 2^12), 同时初始化 index 0 (哨兵: InvMass=0, InvInertia=0, 全部字段为零)
- **扩容**: 当 Gather 检测到 awake body 数 + 1 (哨兵) 超过 Capacity 时, 以 2 倍扩容 (UnsafeUtility.Malloc + 旧数据不拷贝, 因为 Gather 会重新填充; 哨兵位在 Gather 前由 PrefixSumJob 保证不被覆盖)
- **释放**: PhysicsWorld.Dispose 时释放
- **帧间复用**: Reset 仅将 Count 设为 0, 不释放内存, 不重置哨兵 (零 GC)
