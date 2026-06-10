# GatherScatterJobs (Gather/Scatter Job 集)

> 所属模块: [M03 TGS GraphColoring](../Module_03_TGS_GraphColoring.md)  
> 目标文件: `Systems/GatherScatterJobs.cs`  
> 复用参考: `FixedBox2DV3/Dynamics/Solver.cs` PrepareStepContext + FinalizeBodyJob  
> 数据依赖: [BodyStateSoA](BodyStateSoA.md), [BodySimSoA](BodySimSoA.md), [BodyArchetype](../Infrastructure/BodyArchetype.md)

## 职责

在 Per-Island TGS 循环前后执行 ECS Chunks ↔ **island-segmented SoA** 的数据搬运:
1. **Gather (TGS 前)**: 从 ECS Body Chunks 收集 awake body 数据到 BodySimSoA + BodyStateSoA, **按 island 分段连续排列**, 建立 EntityIndex ↔ SimIndex 双向映射, 填充 IslandSolveData.SimStartIndex/SimBodyCount
2. **Scatter (TGS 后)**: 将 BodyStateSoA 结果写回 ECS Chunks, 清零 Force/Torque

## 所属关系

- **调用者**: PhysicsSystemGroup, 在 #03 IslandSystem 之后、#05 ConstraintPrepare 之前调度 #04 Gather; 在 #08 StoreImpulses 之后调度 #09 FinalizePositionsSystem (Scatter)
- **写入目标 (Gather)**: BodySimSoA (全部字段, 含 PhysTransform, island-segmented), BodyStateSoA (速度+delta初始化, island-segmented), EntityToSim 映射表, **IslandSolveData.SimStartIndex/SimBodyCount**
- **读取来源 (Gather)**: ECS Body Chunks (PhysTransform, PhysMotion, PhysMassProps, PhysForceAccum, PhysBodyState), Payload 区 SleepMask (紧跟 AliveMask, word 索引), **BodyColdData.IslandId** (用于 island 分组)
- **写入目标 (Scatter)**: ECS Body Chunks (PhysTransform, PhysMotion, PhysForceAccum)
- **读取来源 (Scatter)**: BodyStateSoA, BodySimSoA.SimToEntity

---

## 数据流总览

```
                  Gather (1次/帧)                      Per-Island TGS Loop              Scatter (1次/帧)
                 ┌────────────────┐                   ┌──────────────────┐             ┌──────────────────┐
ECS Body      ──►│ CountJob       │                   │ Island A: TGS ──┐│             │ FinalizeJob      │──► ECS Body Chunks
  Chunks         │ IslandSortJob  │──► Island-Seg  ──►│ Island B: TGS  ─┤│──► Updated │                  │  PhysTransform (更新)
  +IslandId      │ CopyJob        │    BodySimSoA     │ Island C: TGS  ─┤│   SoA      │                  │  PhysMotion (回写)
                 │                │──► Island-Seg     │ ... (并行)     ─┘│             │                  │  PhysForceAccum (清零)
                 │                │    BodyStateSoA   └──────────────────┘             └──────────────────┘
                 │                │──► EntityToSim
                 │                │──► IslandSolveData
                 └────────────────┘    (SimStart+Count)
```

---

## Gather 流程 (四阶段, Island-Segmented)

### Phase 1: CountJob (per-Chunk 并行)

```csharp
/// <summary>
/// [BurstCompile] IEcsJobChunk — 统计每个 Chunk 中需要 Gather 的 body 数。
/// 
/// 筛选条件: AliveMask 中存活 && 非 SleepMask 休眠 && 非 Disabled && (BodyType == Dynamic || Kinematic)
/// Disabled 检测: PhysBodyState.Flags & PhysBodyFlags.IsDisabled (见 BodyShapeRuntimeAPI.md §6)
/// 输出: ChunkBodyCounts[chunkIndex] = 该 Chunk 中有效 body 数
/// 
/// Kinematic body 也需要 Gather:
///   - InvMass=0, 力/重力项自动归零, 不影响积分正确性
///   - 约束求解器需要读取 Kinematic 的速度 (用户设定)
///   - Kinematic 参与约束图着色 (作为"不动的约束端")
/// 
/// Static body 不 Gather:
///   - InvMass=0, GravityScale=0, 速度恒为 0
///   - 约束中引用 Static body 时使用 NullSimIndex = 0 (哨兵 body, 零速度/零质量)
/// </summary>
[BurstCompile]
public struct GatherCountJob : IEcsJobChunk
{
    /// <summary>ECS Query 匹配的 Chunk 信息</summary>
    [ReadOnly] public GatheredChunkInfo ChunkInfo;

    /// <summary>输出: 每个 Chunk 的有效 body 数 [ChunkCount]</summary>
    [NativeDisableUnsafePtrRestriction] public int* ChunkBodyCounts;

    /// <summary>
    /// 统计 Chunk 中 alive && awake && !static 的 body 数。
    /// 使用 AliveMask[w] & ~SleepMask[w] & ~DisabledMask & DynamicOrKinematicMask 位运算 (per-word)。
    /// DisabledMask: 从 PhysBodyState.Flags 提取 IsDisabled bit, 或直接 math.select 屏蔽。
    /// Disabled body 数量极少 (<1%), 使用 per-body 标志检查即可, 无需 ChunkHeader 级 mask。
    /// </summary>
    public void Execute(int chunkIndex);
}
```

### Phase 2: PrefixSumJob (单线程)

```csharp
/// <summary>
/// [BurstCompile] IJob — 对 ChunkBodyCounts 执行前缀和, 计算每个 Chunk 在 SoA 中的起始偏移。
/// 
/// 输入: ChunkBodyCounts[chunkCount] (Phase 1 输出)
/// 输出: ChunkOffsets[chunkCount] (每个 Chunk 在扁平 SoA 中的起始 simIndex, 从 1 开始, index 0 保留给哨兵)
///        TotalBodyCount (所有 Chunk 的有效 body 总数, 不含哨兵)
/// 
/// 复杂度: O(ChunkCount), 典型 ~172 chunks for 10K bodies, 极低开销。
/// </summary>
[BurstCompile]
public struct GatherPrefixSumJob : IJob
{
    /// <summary>输入: 每个 Chunk 的有效 body 数 [ChunkCount]</summary>
    [ReadOnly, NativeDisableUnsafePtrRestriction] public int* ChunkBodyCounts;
    /// <summary>输出: 每个 Chunk 的起始偏移 [ChunkCount]</summary>
    [NativeDisableUnsafePtrRestriction] public int* ChunkOffsets;
    /// <summary>输出: 有效 body 总数 (设置 BodySimSoA.Count 和 BodyStateSoA.Count)</summary>
    [NativeDisableUnsafePtrRestriction] public int* TotalBodyCount;
    /// <summary>Chunk 总数</summary>
    public int ChunkCount;

    public void Execute();
}
```

### Phase 2.5: IslandSortJob (单线程)

```csharp
/// <summary>
/// [BurstCompile] IJob — 按 island 分组计算 SoA 分段偏移。
/// 
/// 输入: AwakeIslands 列表 (IslandStore), 每个 island 的 BodyCount
/// 输出: IslandSolveData[i].SimStartIndex (每个 island 在 SoA 中的起始偏移)
///        IslandSolveData[i].SimBodyCount
///        IslandToSimStart 查表 (IslandId → SimStartIndex)
/// 
/// 算法: 按 AwakeIslands 顺序累积偏移 (prefix sum by island)
///   SimStartIndex[0] = 1 (跳过哨兵)
///   SimStartIndex[1] = 1 + island_0.BodyCount
///   SimStartIndex[2] = SimStartIndex[1] + island_1.BodyCount
///   ...
/// 
/// 注意: CopyJob 写入 SoA 时, 使用 body.IslandId → IslandToSimStart 查表
/// 确定目标 SoA 段, 加上 island-local 计数器确定具体位置。
/// </summary>
[BurstCompile]
public struct IslandSortJob : IJob
{
    /// <summary>Awake island 列表</summary>
    [ReadOnly] public NativeList<IslandSim> AwakeIslands;

    /// <summary>Island 数据 (读 BodyCount)</summary>
    [ReadOnly, NativeDisableUnsafePtrRestriction] public Island* Islands;

    /// <summary>输出: per-island 求解数据 (SimStartIndex, SimBodyCount)</summary>
    [NativeDisableUnsafePtrRestriction] public IslandSolveData* SolveData;

    /// <summary>输出: IslandId → SimStartIndex 映射 (CopyJob 使用)</summary>
    [NativeDisableUnsafePtrRestriction] public int* IslandToSimStart;

    /// <summary>输出: 总 body 数 (不含哨兵)</summary>
    [NativeDisableUnsafePtrRestriction] public int* TotalBodyCount;

    public void Execute();
}
```

### Phase 3: CopyJob (per-Chunk 并行, island-aware)

```csharp
/// <summary>
/// [BurstCompile] IEcsJobChunk — 将 ECS Chunk 数据拷贝到扁平 SoA。
/// 
/// 对每个 Chunk 中的有效 body (alive && awake && !static):
///   islandId = BodyColdData[row].IslandId
///   simIndex = IslandToSimStart[islandId] + islandLocalCounter[islandId]++
///   (island-segmented: 同一 island 的 body 连续排列)
///   
///   Island-aware 写入机制:
///     CopyJob 为每个涉及的 island 维护 atomic counter (Interlocked.Add)
///     不同 island 的 SoA 段不重叠 → 不同 island 的写入无冲突
///     同一 island 的 atomic counter 保证 island-local 索引递增无竞争
///     另一种实现: 两阶段 — Phase 3a 统计每 Chunk 每 island 的 body 数,
///     Phase 3b 计算每 Chunk 每 island 的起始偏移后顺序写入 (避免 atomic)
///   
///   BodySimSoA 拷贝 (TGS 只读常量):
///     PosX[simIndex]        = PhysTransform[row].PosX          // 帧起始变换
///     PosY[simIndex]        = PhysTransform[row].PosY
///     RotC[simIndex]        = PhysTransform[row].RotC
///     RotS[simIndex]        = PhysTransform[row].RotS
///     InvMass[simIndex]     = PhysMassProps[row].InvMass
///     InvInertia[simIndex]  = PhysMassProps[row].InvInertia
///     LinDamping[simIndex]  = PhysMassProps[row].LinDamping
///     AngDamping[simIndex]  = PhysMassProps[row].AngDamping
///     GravityScale[simIndex]= PhysMotion[row].GravityScale
///     ForceX[simIndex]      = PhysForceAccum[row].ForceX
///     ForceY[simIndex]      = PhysForceAccum[row].ForceY
///     Torque[simIndex]      = PhysForceAccum[row].Torque
///     Flags[simIndex]       = PhysBodyState[row].Flags
///     IsSpeedCapped[simIndex] = 0
///     SimToEntity[simIndex] = EntityIndex[row]
///   
///   BodyStateSoA 拷贝 (TGS 可变状态):
///     VelocityX[simIndex]     = PhysMotion[row].LinVelX
///     VelocityY[simIndex]     = PhysMotion[row].LinVelY
///     AngularVelocity[simIndex] = PhysMotion[row].AngVel
///     DeltaPositionX[simIndex]  = 0
///     DeltaPositionY[simIndex]  = 0
///     DeltaRotationC[simIndex]  = FP.One  (cos(0) = 1, 单位旋转)
///     DeltaRotationS[simIndex]  = 0       (sin(0) = 0)
///   
///   EntityToSim 映射:
///     EntityToSim[EntityIndex[row]] = simIndex
/// 
/// 每个 Chunk 内的写入是连续的 (offset + localCounter++), 跨 Chunk 无竞争。
/// </summary>
[BurstCompile]
public struct GatherCopyJob : IEcsJobChunk
{
    /// <summary>ECS Query 匹配的 Chunk 信息</summary>
    [ReadOnly] public GatheredChunkInfo ChunkInfo;
    /// <summary>每个 Chunk 的起始偏移 (Phase 2 输出) [ChunkCount]</summary>
    [ReadOnly, NativeDisableUnsafePtrRestriction] public int* ChunkOffsets;

    // --- BodySimSoA 写入目标 ---
    [NativeDisableUnsafePtrRestriction] public long* SimPosX;
    [NativeDisableUnsafePtrRestriction] public long* SimPosY;
    [NativeDisableUnsafePtrRestriction] public long* SimRotC;
    [NativeDisableUnsafePtrRestriction] public long* SimRotS;
    [NativeDisableUnsafePtrRestriction] public long* SimInvMass;
    [NativeDisableUnsafePtrRestriction] public long* SimInvInertia;
    [NativeDisableUnsafePtrRestriction] public long* SimLinDamping;
    [NativeDisableUnsafePtrRestriction] public long* SimAngDamping;
    [NativeDisableUnsafePtrRestriction] public long* SimGravityScale;
    [NativeDisableUnsafePtrRestriction] public long* SimForceX;
    [NativeDisableUnsafePtrRestriction] public long* SimForceY;
    [NativeDisableUnsafePtrRestriction] public long* SimTorque;
    [NativeDisableUnsafePtrRestriction] public byte* SimFlags;
    [NativeDisableUnsafePtrRestriction] public byte* SimIsSpeedCapped;
    [NativeDisableUnsafePtrRestriction] public int*  SimToEntity;

    // --- BodyStateSoA 写入目标 ---
    [NativeDisableUnsafePtrRestriction] public long* StateVelocityX;
    [NativeDisableUnsafePtrRestriction] public long* StateVelocityY;
    [NativeDisableUnsafePtrRestriction] public long* StateAngularVelocity;
    [NativeDisableUnsafePtrRestriction] public long* StateDeltaPositionX;
    [NativeDisableUnsafePtrRestriction] public long* StateDeltaPositionY;
    [NativeDisableUnsafePtrRestriction] public long* StateDeltaRotationC;
    [NativeDisableUnsafePtrRestriction] public long* StateDeltaRotationS;

    // --- EntityToSim 全局映射表 ---
    [NativeDisableUnsafePtrRestriction] public int* EntityToSim;

    public void Execute(int chunkIndex);
}
```

---

## EntityToSim 映射表

```csharp
/// <summary>
/// EntityIndex → SimIndex 映射表。
/// 
/// PhysicsWorld 的成员, 大小 = EntityStore.MaxEntityCount。
/// Gather 时填充, #05 ConstraintPrepare 时读取:
///   FPW4.IndexA = EntityToSim[contact.BodyEntityIdxA]
///   FPW4.IndexB = EntityToSim[contact.BodyEntityIdxB]
/// 
/// Static body 的映射值 = NullSimIndex = 0 (哨兵 body: 零速度, InvMass=0)。
/// 未激活或已销毁 entity 的映射值 = NullSimIndex。
/// 初始化: Gather 前 memset 整表为 0 (NullSimIndex), Gather 时仅写有效 body 的映射。
/// </summary>
public int* EntityToSim;  // [MaxEntityCount]
public const int NullSimIndex = 0;  // index 0 = 哨兵 body (ConstraintGraph.md 约定)
```

**哨兵 body (Index 0)**: BodyStateSoA[0] 和 BodySimSoA[0] 为哨兵 body, 所有速度和增量为零, InvMass/InvInertia 为零, DeltaRotationC = FP.One (单位旋转)。真实 body 从 index 1 开始。约束引用 Static body 或 SIMD padding lane 时使用 index 0, 冲量施加无效果。BodyStateSoA/BodySimSoA 分配时 Capacity = MaxBody + 1, index 0 在 Create 时一次性初始化。

---

## Scatter 流程 (TGS 后)

```csharp
/// <summary>
/// [BurstCompile] IJobParallelFor — 将 TGS 结果写回 ECS Chunks。
/// 
/// 对每个 simIndex:
///   entityIndex = SimToEntity[simIndex]
///   (chunkIndex, row) = EntityStore.GetLocation(entityIndex)
///   
///   PhysTransform 更新:
///     position += DeltaPosition
///     rotation = Normalize(Mul(DeltaRotation, rotation))
///     position = center - Rotate(rotation, localCenter)  // 质心→原点换算
///   
///   PhysMotion 速度回写:
///     LinVelX = VelocityX[simIndex]
///     LinVelY = VelocityY[simIndex]
///     AngVel  = AngularVelocity[simIndex]
///   
///   PhysForceAccum 清零:
///     ForceX = 0, ForceY = 0, Torque = 0
///   
///   IsSpeedCapped[simIndex] = 0 (清零)
/// 
/// 注: Scatter 是 per-simIndex 的 IJobParallelFor, 不是 IEcsJobChunk。
/// 因为不同 simIndex 可能映射到同一 Chunk 的不同 row, 但由于每个 entity 在
/// SoA 中唯一, 不会有两个 simIndex 写同一 row, 因此无竞争。
/// </summary>
[BurstCompile]
public struct ScatterFinalizeJob : IJobParallelFor
{
    // --- BodyStateSoA (RO) ---
    [ReadOnly, NativeDisableUnsafePtrRestriction] public long* VelocityX;
    [ReadOnly, NativeDisableUnsafePtrRestriction] public long* VelocityY;
    [ReadOnly, NativeDisableUnsafePtrRestriction] public long* AngularVelocity;
    [ReadOnly, NativeDisableUnsafePtrRestriction] public long* DeltaPositionX;
    [ReadOnly, NativeDisableUnsafePtrRestriction] public long* DeltaPositionY;
    [ReadOnly, NativeDisableUnsafePtrRestriction] public long* DeltaRotationC;
    [ReadOnly, NativeDisableUnsafePtrRestriction] public long* DeltaRotationS;

    // --- BodySimSoA (RO: 映射) ---
    [ReadOnly, NativeDisableUnsafePtrRestriction] public int* SimToEntity;

    // --- BodySimSoA (W: 清零) ---
    [NativeDisableUnsafePtrRestriction] public byte* IsSpeedCapped;

    // --- EntityStore (RO: entity → chunk location) ---
    [ReadOnly, NativeDisableUnsafePtrRestriction] public EntityLocationInfo* EntityLocations;

    // --- BodyColdData (RO: 质心) ---
    [ReadOnly, NativeDisableUnsafePtrRestriction] public long* LocalCenterX;
    [ReadOnly, NativeDisableUnsafePtrRestriction] public long* LocalCenterY;

    /// <summary>
    /// 对单个 simIndex 执行 Scatter:
    /// 读 BodyStateSoA delta/velocity → 写回 ECS PhysTransform/PhysMotion/PhysForceAccum。
    /// </summary>
    public void Execute(int simIndex);
}
```

---

## Job 调度链 (全链式, 无内部 Complete)

Gather 4 个 Job 通过 JobHandle 依赖链串联, 无内部 Complete() 调用。
属于求解阶段 (#04-#09) 全链式 ~160 Jobs 的一部分, 详见 [PhysicsSystemGroup.md](../Infrastructure/PhysicsSystemGroup.md)。

```
GatherCountJob.ScheduleChunk(bodyQuery)    // IEcsJobChunk, per-Chunk 并行
    │ handle (RAW 依赖)
    ▼
GatherPrefixSumJob.Schedule(countHandle)   // IJob, 单线程, 计算总数 + 偏移
    │ handle (RAW 依赖)
    ▼
IslandSortJob.Schedule(prefixHandle)       // IJob, 单线程, 按 island 计算 SoA 偏移
    │  内部: 检查 TotalBodyCount + 1 > Capacity → 扩容 BodySimSoA + BodyStateSoA (含哨兵位)
    │ handle (RAW 依赖)
    ▼
GatherCopyJob.ScheduleChunk(bodyQuery, sortHandle) // IEcsJobChunk, island-aware: body 写入 island 段
    │ handle → #05 ConstraintPrepareSystem
    ▼
[#05 Prepare → #06 Solver → #07 Restitution → #08 StoreImpulses]  // 全链式
    │ handle → #09 FinalizePositionsSystem
    ▼
ScatterFinalizeJob.ScheduleParallel(bodyCount, 64, storeHandle)
    │ handle → #10 CCD → #11 BVHRefit → #12 Sleep → Fork(#13 Events, #14 BodyMove)
    ▼
Complete()②  // 全管线仅 2 个 Complete: ①碰撞后 ②管线末
```

---

## 性能分析

| 指标 | 值 |
|------|-----|
| Gather 总成本 (10K bodies) | ~3μs (Count ~0.5μs + PrefixSum ~0.1μs + Copy ~2.4μs) |
| Scatter 总成本 (10K bodies) | ~5μs (随机写 ECS Chunks, 含 Transform 更新) |
| EntityToSim 映射表大小 | 4B × MaxEntities (~40KB for 10K, L1 驻留) |
| Gather 内存写入量 | (102B + 56B) × 10K = 1.58MB (一次性, 含 PhysTransform 32B) |
| Scatter 内存读取量 | 56B × 10K = 560KB (BodyStateSoA) |
| 并行度 (Count/Copy) | IEcsJobChunk, ~172 chunks |
| 并行度 (Scatter) | IJobParallelFor, 10K / 64 batch |

### 成本摊销

Gather + Scatter 合计 ~8μs, 每帧执行一次。TGS 子步循环 (4 子步 × 5 阶段 × ~200μs = ~4ms) 完全在扁平 SoA 上运行, 不碰 ECS Chunks。Gather/Scatter 的成本占总求解时间的 ~0.2%, 完全可忽略。
