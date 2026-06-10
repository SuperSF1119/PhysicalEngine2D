# PhysicsSystemGroup (物理管线调度)

> 所属: Infrastructure  
> 目标文件: `Systems/PhysicsSystemGroup.cs`  
> 关联: [PhysicsWorld](PhysicsWorld.md) (Step 入口), 各 System 设计文档  
> 状态: **已确认** — 14 步管线 + IsLocked 守卫 + PreSolve 回调范围; 冲突分析/错误恢复/PhysicsProfile 已完成 (§7-§9)

## 职责

物理管线调度器。编排 14 步 System 的执行顺序、JobHandle 依赖链、同步点。由 `PhysicsWorld.Step()` 触发。

---

## 1. 14 步管线总览

```
PhysicsSystemGroup.Update(ref PhysicsWorld world):
  ★ 前置: world.IsLocked = true (禁止 Body/Shape 结构性变更, 详见 BodyShapeRuntimeAPI.md §1.1)

  ╔═══ 碰撞检测阶段 ═══╗
  │ #01 BroadPhaseSystem         — Pre-A + Phase A + Post-A + Phase B
  │ #02 NarrowPhaseSystem        — PerCellJob + MergeContacts + MergeSensor (含 Sensor overlap 分支)
  │ ━━ Complete()① ━━
  │ #03 IslandSystem             — 主线程 BurstCompile (Merge + Split)
  ╚═════════════════════╝

  ╔═══ 求解阶段 (全链式, 0 Complete) ═══╗
  │ #04 GatherSystem             — Count + PrefixSum + IslandSort + Copy
  │ #05 ConstraintPrepareSystem  — per-island 图着色 + Prepare
  │ #06 SolverSystem             — 子步循环 × N (IntegrateVel + WarmStart + SolveBiased + IntegratePos + SolveUnbiased)
  │ #07 RestitutionSystem        — 弹性恢复 (一次/帧)
  │ #08 StoreImpulsesSystem      — 暖启动缓存 (一次/帧)
  │ #09 FinalizePositionsSystem  — Scatter: SoA → ECS
  ╚══════════════════════════════════════╝

  ╔═══ 后处理阶段 (链式 + Fork-Join) ═══╗
  │ #10 CCDSystem                — Bullet TOI (IJob)
  │ #11 BVHRefitSystem           — Post-Solver BVH Proxy 膨胀 (EnlargeCheck + BVHEnlarge)
  │ #12 SleepIslandSystem        — 休眠判定 (IJob)
  │ ━━ Fork ━━
  │ #13 EventCollectionSystem    — Contact/Sensor/Hit 事件 (IJob)
  │ #14 BodyMoveCollectionSystem — Body 位移事件 (IJobParallelFor)
  │ ━━ Join ━━
  │ ━━ Complete()② ━━
  ╚══════════════════════════════════════╝
  ★ 后置: world.IsLocked = false (允许用户调用 Runtime API)
```

---

## 2. Complete() 同步点 (2 个固定 + 1 个 BroadPhase 正确性屏障)

### Complete()⓪ — BroadPhase Overflow Retry

```csharp
/// <summary>
/// BroadPhase Phase B 后的正确性屏障。
/// 读取 OverflowCellIds 前必须等待 PairFindingJob 完成;
/// 若存在溢出 Cell, 同帧 Resize 并仅重跑溢出 Cell, 确保 NarrowPhase 输入完整。
/// </summary>
phaseBHandle.Complete();  // ← Complete()⓪ (#01 内部)
if (TransientNarrowPhaseBuffers.HasOverflow)
{
    TransientNarrowPhaseBuffers.ResizeForOverflow();
    JobHandle retryHandle = PairFindingRetryJob.Schedule(overflowCellCount, 1);
    retryHandle.Complete();
}
```

**位置**: #01 Phase B 完成后, #02 NarrowPhase 调度前  
**等待**: `phaseBHandle` + 可选 `retryHandle`  
**原因**: V1 优先保证不丢碰撞候选对; 溢出不能以截断结果进入 NarrowPhase  
**性能影响**: 增加 BroadPhase→NarrowPhase 边界同步; 仅溢出帧额外执行 Resize + 局部 Retry

### Complete()① — 碰撞检测 → Island

```csharp
/// <summary>
/// 碰撞检测阶段结束同步点。
/// 等待 MergeContactsJob + MergeSensorJob 完成,
/// 因为 #03 IslandSystem 在主线程执行, 需要 ContactStore 数据就绪。
/// </summary>
JobHandle collisionHandle = JobHandle.CombineDependencies(mergeHandle, mergeSensorHandle);
collisionHandle.Complete();  // ← Complete()①
IslandSystem.Update(ref world);  // 主线程 BurstCompile
```

**位置**: #02 NarrowPhase 全部 Job 完成后, #03 IslandSystem 主线程执行前  
**等待**: `mergeHandle` (MergeContactsJob) + `mergeSensorHandle` (MergeSensorJob)  
**原因**: IslandSystem 是主线程代码 (方案 A), 不能通过 JobHandle 链式调度

### Complete()② — 管线结束

```csharp
/// <summary>
/// 管线结束同步点。
/// 等待 EventCollectionSystem + BodyMoveCollectionSystem 全部完成,
/// 因为 Step() 返回后用户帧可能立即读取 EventBuffers。
/// </summary>
JobHandle finalHandle = JobHandle.CombineDependencies(eventHandle, bodyMoveHandle);
finalHandle.Complete();  // ← Complete()②
```

**位置**: #13 EventCollection + #14 BodyMoveCollection Fork-Join 后  
**等待**: `eventHandle` + `bodyMoveHandle`  
**原因**: Step() 返回后用户可能立即调用 `world.GetContactEvents()` 等

---

## 3. 全局 JobHandle 依赖链

### 碰撞检测阶段 (#01-#03)

```csharp
// ── #01 BroadPhase ──
JobHandle preAHandle = FatAABBComputeJob.ScheduleParallel(chunkCount, batchSize, default);
JobHandle phaseAHandle = CellBVHUpdateJob.ScheduleParallel(dirtyCellCount, 1, preAHandle);
JobHandle postAHandle = CellTrackerFinalizeJob.ScheduleParallel(changedCount, 64, phaseAHandle);
JobHandle phaseBHandle = PairFindingJob.ScheduleParallel(cellCount, 1, postAHandle);

// ── Complete()⓪: BroadPhase overflow retry guard ──
phaseBHandle.Complete();
JobHandle broadPhaseReadyHandle = default;
if (TransientNarrowPhaseBuffers.HasOverflow)
{
    TransientNarrowPhaseBuffers.ResizeForOverflow();
    broadPhaseReadyHandle = PairFindingRetryJob.ScheduleParallel(overflowCellCount, 1, default);
    broadPhaseReadyHandle.Complete();
}

// ── #02 NarrowPhase ──
JobHandle narrowHandle = NarrowPhasePerCellJob.ScheduleParallel(cellCount, 1, broadPhaseReadyHandle);
JobHandle mergeHandle = MergeContactsJob.Schedule(narrowHandle);
JobHandle mergeSensorHandle = MergeSensorJob.Schedule(narrowHandle);  // 与 MergeContacts 并行

// ── Complete()① ──
JobHandle.CombineDependencies(mergeHandle, mergeSensorHandle).Complete();

// ── #03 Island (主线程) ──
IslandSystem.Update(ref world);
```

### 求解阶段 (#04-#09, 全链式)

```csharp
// ── #04 Gather (4 Job 链式) ──
JobHandle countHandle = GatherCountJob.ScheduleChunk(bodyQuery, default);
JobHandle prefixHandle = GatherPrefixSumJob.Schedule(countHandle);
JobHandle sortHandle = IslandSortJob.Schedule(prefixHandle);
JobHandle gatherHandle = GatherCopyJob.ScheduleChunk(bodyQuery, sortHandle);

// ── #05 ConstraintPrepare ──
JobHandle prepHandle = ConstraintPrepareSystem.Schedule(ref world, gatherHandle);

// ── #06 Solver (子步循环 ~153 Job, 全链式) ──
JobHandle solverHandle = SolverSystem.ScheduleSolverChain(ref world, prepHandle);
// 内部: for subStep in 0..N:
//   IntegrateVelocities → WarmStart(首步) → SolveBiased(per-color) → IntegratePositions → SolveUnbiased(per-color)

// ── #07 Restitution ──
JobHandle restHandle = RestitutionSystem.Schedule(ref world, solverHandle);

// ── #08 StoreImpulses ──
JobHandle storeHandle = StoreImpulsesSystem.Schedule(ref world, restHandle);

// ── #09 FinalizePositions (Scatter) ──
JobHandle scatterHandle = ScatterFinalizeJob.ScheduleParallel(simCount, 64, storeHandle);
```

### 后处理阶段 (#10-#14, 链式 + Fork-Join)

```csharp
// ── #10 CCD ──
JobHandle ccdHandle = CCDJob.Schedule(scatterHandle);

// ── #11 BVHRefit (Phase R1 → BuildDirtyList → Phase R2) ──
// Phase R1: per-Chunk SIMD EnlargeCheck → EnlargeRequestBuffer
JobHandle r1Handle = EnlargeCheckJob.ScheduleParallel(chunkCount, 1, ccdHandle);
// BuildDirtyCellList: 扫描 EnlargeBuffer, 收集 dirty cell 索引
JobHandle buildHandle = BuildDirtyCellListJob.Schedule(r1Handle);
// Phase R2: per-Cell BVH MoveProxy
JobHandle refitHandle = BVHEnlargeJob.ScheduleParallel(dirtyCellCount, 1, buildHandle);

// ── #12 SleepIsland (IJob) ──
JobHandle sleepHandle = SleepIslandJob.Schedule(refitHandle);

// ── Fork: #13 + #14 并行 ──
JobHandle eventHandle = EventCollectorJob.Schedule(sleepHandle);
JobHandle bodyMoveHandle = BodyMoveCollectorJob.ScheduleParallel(awakeCount, 64, sleepHandle);

// ── Join + Complete()② ──
JobHandle.CombineDependencies(eventHandle, bodyMoveHandle).Complete();
```

---

## 4. 调度模式汇总表

| Step | System | 内部 Job | 调度类型 | 并行粒度 | batch | 设计文档 |
|------|--------|---------|---------|---------|-------|---------|
| #01 | BroadPhase | FatAABBComputeJob | IJobParallelFor | per-Chunk × Slot | TBD | BroadPhaseJobs.md |
| #01 | | CellBVHUpdateJob | IJobParallelFor | per-dirty-Cell | 1 | BroadPhaseJobs.md |
| #01 | | CellTrackerFinalizeJob | IJobParallelFor | per-changed-Shape | 64 | BroadPhaseJobs.md |
| #01 | | PairFindingJob | IJobParallelFor | per-Cell | 1 | BroadPhaseJobs.md |
| #01 | | PairFindingRetryJob | IJobParallelFor | per-overflow-Cell | 1 | TransientNarrowPhaseBuffer.md |
| #02 | NarrowPhase | NarrowPhasePerCellJob | IJobParallelFor | per-Cell | 1 | NarrowPhaseJob.md |
| #02 | | MergeContactsJob | IJob | 单线程 | — | NarrowPhaseJob.md |
| #02 | | MergeSensorJob | IJob | 单线程 | — | NarrowPhaseJob.md |
| #03 | Island | (主线程 BurstCompile) | 非 Job | 主线程 | — | IslandGraph.md |
| #04 | Gather | GatherCountJob | IEcsJobChunk | per-Chunk | — | GatherScatterJobs.md |
| #04 | | GatherPrefixSumJob | IJob | 单线程 | — | GatherScatterJobs.md |
| #04 | | IslandSortJob | IJob | 单线程 | — | GatherScatterJobs.md |
| #04 | | GatherCopyJob | IEcsJobChunk | per-Chunk | — | GatherScatterJobs.md |
| #05 | ConstraintPrepare | PrepareContactsSimdJob | IJobFor | per-Color | count/4 | ContactSolverFunc.md |
| #05 | | PrepareOverflowJob | IJob | 单线程 | — | ContactSolverFunc.md |
| #06 | Solver | IntegrateVelocitiesJob | IJobFor | per-SimIndex | 64 | IntegrateJobs.md |
| #06 | | WarmStartJob (per-color) | IJobFor | per-Color | count/4 | TGSStepLoop.md |
| #06 | | SolveBiasedJob (per-color) | IJobFor | per-Color | count/4 | TGSStepLoop.md |
| #06 | | IntegratePositionsJob | IJobFor | per-SimIndex | 64 | IntegrateJobs.md |
| #06 | | SolveUnbiasedJob (per-color) | IJobFor | per-Color | count/4 | TGSStepLoop.md |
| #07 | Restitution | ApplyRestitutionJob | IJobFor | per-Color | count/4 | ContactSolverFunc.md |
| #08 | StoreImpulses | StoreImpulsesJob | IJobFor | per-Color | count/4 | ContactSolverFunc.md |
| #09 | FinalizePositions | ScatterFinalizeJob | IJobParallelFor | per-SimIndex | 64 | GatherScatterJobs.md |
| #10 | CCD | CCDJob | IJob | 单线程 | — | CCDPipeline.md |
| #11 | BVHRefit | EnlargeCheckJob + BuildDirtyCellListJob + BVHEnlargeJob | IJobParallelFor + IJob + IJobParallelFor | per-Chunk + 单线程 + per-Cell | 1/—/1 | BVHRefitSystem.md |
| #12 | SleepIsland | SleepIslandJob | IJob | 单线程 | — | SleepWakeLogic.md |
| #13 | EventCollection | EventCollectorJob | IJob | 单线程 | — | EventCollectorJob.md |
| #14 | BodyMoveCollection | BodyMoveCollectorJob | IJobParallelFor | per-awake-body | 64 | BodyMoveCollectorJob.md |

---

## 5. 设计决策记录

| 决策 | 方案 | 理由 |
|------|------|------|
| IslandSystem (#03) | 主线程 BurstCompile (方案 A) | Union-Find + 链表操作不可并行; <50μs |
| SleepIslandSystem (#12) | IJob (方案 B) | 可链式避免额外 Complete; 写 SleepMask/SetIndex |
| #13 + #14 | 并行 Fork-Join | 写不同 NativeList, 无数据冲突 |
| Gather 内部 | 全链式 (无内部 Complete) | IJob→IEcsJobChunk 可链式 |
| 求解阶段 #04-#09 | 全链式 (~160 Job) | TGSStepLoop 已验证 |
| 全管线 Complete() | 2 个固定 (①碰撞后 ②管线末) + #01 BroadPhase 正确性屏障 | V1 保证 BroadPhase 溢出不丢候选对; 后续可用 SpillBuffer 优化掉 #01 屏障 |
| SensorSystem (原 #12) | **消除** — 融入 #02 NarrowPhase + #13 EventCollector | Box2D v3 原版无独立 Sensor 步骤; Sensor overlap 在 NarrowPhase (Collide) 中作为分支处理, 事件在 EventCollector 中收集; post-solver re-check 仅引入 1 帧延迟 (~16ms) 对 Sensor 典型场景不可感知, 性能代价不对等 |

---

## 6. 完成记录

- [x] BVHRefitSystem (#11) 完整设计 → [BVHRefitSystem.md](../M02/BVHRefitSystem.md)
- [x] SensorSystem (原 #12) → **已消除**: Sensor overlap 融入 #02 NarrowPhase, 事件收集融入 #13 EventCollector。详见决策记录 §5
- [x] 全局数据访问冲突分析 → §7
- [x] PhysicsProfile 计时点 → §9
- [x] 管线分区与错误恢复策略 → §8
- [x] IsLocked 守卫 + PreSolve 回调范围 → §6.1
- [x] Disabled body 管线影响 → §6.2

### 6.1 IsLocked 守卫与 PreSolve 回调范围

```
IsLocked 时序:
  PhysicsWorld.Step(dt) 入口: IsLocked = true
  PhysicsSystemGroup.Update() 执行 14 步管线
  PhysicsWorld.Step(dt) 出口: IsLocked = false

IsLocked = true 期间:
  ★ 禁止: 所有 Body/Shape 结构性 Setter (SetBodyType, SetTransform, Enable/Disable,
          SetShapeFilter, SetShapeDensity+recompute, ApplyForce, SetVelocity 等)
  ★ 禁止: CreateBody, DestroyBody, AddShape, RemoveShape, CreateJoint, DestroyJoint
  ★ 允许: 只读 Getter (GetPosition, GetVelocity, GetMass, IsAwake, IsEnabled 等)
  ★ 允许: PreSolve 回调中直写 ContactSim 材质 (见下方)

PreSolve 回调 (M04, #05 ConstraintPrepare 中触发):
  时机: 每个 Contact 在 Prepare 阶段如果 shape.EnablePreSolveEvents = true
  允许操作:
    - 读取 ContactSim 当前 manifold (法线/点/深度)
    - 直接修改 ContactSim.Friction / ContactSim.Restitution (当帧生效)
    - 设置 ContactSim.Enabled = false (禁用当帧该 Contact 的求解)
  禁止操作:
    - 任何 Body/Shape Setter (会触发 assert(!IsLocked))
    - CreateBody/DestroyBody/AddShape/RemoveShape (结构变更)
    - SetShapeFilter (会触发 Contact 销毁, 管线中不安全)
```

### 6.2 Disabled Body 的管线影响

Enable/Disable API 引入后, 管线中以下步骤受影响 (详见 [BodyShapeRuntimeAPI.md](BodyShapeRuntimeAPI.md) §6):

```
Disabled body 在管线中的不可见性保证:
  #01 BroadPhase:  BVH proxy 已在 DisableBody 时销毁 → 不会被 Pre-A 扫描到
  #02 NarrowPhase: 无 BVH proxy → 无碰撞对 → 不产生 Contact
  #03 IslandSystem: 不在任何 island → 不参与 Merge/Split
  #04 Gather:      PhysBodyFlags.IsDisabled → GatherCountJob 跳过 → 不进入 BodyStateSoA
  #05-#09 Solve:   不在 SoA → 不参与求解 / 积分 / Scatter
  #10 CCD:         不在 SoA → 不参与 TOI
  #11 BVHRefit:    无 proxy → 不参与 Refit
  #12 SleepIsland: 不在 island → 不参与休眠判定
  #13 Event:       无 Contact → 无事件
  #14 BodyMove:    不在 awake set → 无事件

关键: Disabled body 的数据保留在 ECS Chunk 中 (占用 Slot), 但 AliveMask 仍为 1
(body 未被 ECS 层销毁)。Per-Chunk SIMD 扫描 (#01 Pre-A) 需要检查
PhysBodyFlags.IsDisabled 或使用 DisabledMask (从 ChunkHeader 扩展):
  方案 A: PhysBodyFlags.IsDisabled 在 SIMD 中 math.select 屏蔽 (与 AliveMask 一致)
  方案 B: Payload 区扩展 DisabledMask (与 SleepMask 并列, O(1) 全 chunk 跳过)
  推荐: 方案 A (Disabled body 数量极少 <1%, 不值得额外 mask; SleepMask 覆盖大规模场景)
```

---

## 7. 全局数据访问冲突分析 (跨步骤 RAW 依赖)

### 7.1 每步读写矩阵

| Step | 读 (R) | 写 (W) |
|------|--------|--------|
| **#01 Pre-A** | Body Chunks (PhysTransform), Companion (ShapeBP, ShapeCold), CellTrackerStore.ProxyKeys/CellIndices | PerCellRequestBuffers, ChangedShapes, ShapeCold.FatAABB |
| **#01 Phase A** | PerCellRequestBuffers, CellTrackerStore | per-Cell BVH, CellTrackerStore.ProxyKeys[newSlot] for create |
| **#01 Post-A** | ChangedShapes, CellTrackerStore | CellTrackerStore.CellIndices/CellCount/TreeType + retained ProxyKey remap |
| **#01 Phase B** | per-Cell BVH, Body Chunks (*Geo_N + Transform), Companion (ShapeBP, ShapeMat) | TransientNarrowPhaseBuffers |
| **#02 Narrow** | TransientNarrowPhaseBuffers, ContactStore.ContactMap | per-Cell CellNarrowOutput |
| **#02 Merge** | CellNarrowOutput, ContactStore | ContactStore (create/update/destroy) |
| **#02 MergeSensor** | CellSensorOutput | SensorStore (current-frame overlap) |
| **#03 Island** | ContactStore (new/removed), JointStore, BodyColdData | IslandStore, BodyColdData.IslandId |
| **#04 Gather** | Body Chunks (5 comp), BodyColdData.IslandId, SleepMask | BodyStateSoA, BodySimSoA, EntityToSim, IslandSolveData |
| **#05 Prepare** | ContactStore, JointStore, IslandSolveData, EntityToSim, BodySimSoA | ConstraintGraph, ContactConstraintFPW4 |
| **#06 Solver** | BodyStateSoA, BodySimSoA (IntegrateVel), ConstraintGraph, ContactConstraintFPW4 | BodyStateSoA, BodySimSoA.IsSpeedCapped, ContactConstraintFPW4 |
| **#07 Restitution** | ContactConstraintFPW4, BodyStateSoA | BodyStateSoA |
| **#08 StoreImpulses** | ContactConstraintFPW4 | ContactStore.Manifold (impulses) |
| **#09 Scatter** | BodyStateSoA, BodySimSoA.SimToEntity | Body Chunks (Transform, Motion, ForceAccum) |
| **#10 CCD** | Body Chunks (Transform), BodyStateSoA, BodySimSoA, BodyColdData, per-Cell BVH, Companion | Body Chunks (Transform), BodyStateSoA |
| **#11 BVHRefit** | Body Chunks (Transform), Companion (ShapeBP, ShapeCold), per-Cell BVH, BodyStateSoA.DeltaPos | per-Cell BVH, ShapeCold.FatAABB |
| **#12 Sleep** | IslandStore, BodyColdData, Body Chunks (Motion, BodyState) | IslandStore.SleepTimer, PhysBodyState, SleepMask |
| **#13 Events** | ContactStore, SensorStore, ShapeStore | EventBuffers, ContactStore.SimFlags (clear) |
| **#14 BodyMove** | Body Chunks (Transform, BodyState), BodyColdData | EventBuffers.BodyMoveEvents |

### 7.2 帧内 RAW 依赖链

```
Body Chunks ──R──► #01 Pre-A ──W──► PerCellRequestBuffers
                         │          └──W──► ChangedShapes
                         │ RAW (JobHandle)       │ RAW (JobHandle)
                   #01 Phase A ◄────────R─┘──W──► per-Cell BVH
                         │ W(create ProxyKeys)   │ RAW (JobHandle)
                   #01 Post-A ◄────────R─────────┘──W──► CellTrackerStore slot layout
                                                      │ RAW (JobHandle)
                   #01 Phase B ◄─────────────────R────┘──W──► TransientNarrowPhaseBuffers
                                                                   │ RAW (JobHandle)
                   #02 Narrow  ◄──────────────────────────────R────┘──W──► CellNarrowOutput
                                                                              │ RAW (JobHandle)
                   #02 Merge   ◄─────────────────────────────────────────R────┘──W──► ContactStore
                                                                                          │ RAW
                   ══ Complete()① ══                                                       │
                   #03 Island  ◄──────────────────────────────────────────────────────R────┘
                               ──W──► IslandStore + BodyColdData.IslandId
                                            │ RAW (主线程 → Job)
                   #04 Gather  ◄───────R────┘──W──► BodyStateSoA + BodySimSoA
                                                         │ RAW (JobHandle chain)
                   #05~#08 全链式 (~160 Jobs) ◄─────R────┘
                               ──W──► Body Chunks (#09 Scatter)
                                            │ RAW (JobHandle)
                   #10 CCD     ◄───────R────┘──W──► Body Chunks (调整)
                                                        │ RAW (JobHandle)
                   #11 BVHRefit ◄──────────────────R────┘──W──► per-Cell BVH
                                                                    │ RAW (JobHandle)
                   #12 Sleep    ◄──────────────────────────────R────┘
                               ──W──► SleepMask + PhysBodyState
                                            │ RAW (Fork)
                   #13 Events  ◄───────R────┤  (ContactStore + SensorStore)
                   #14 BodyMove ◄──────R────┘  (Body Chunks + BodyColdData)
                   ══ Complete()② ══
```

**结论**: 全部帧内 RAW 依赖通过 JobHandle 链 + 2 个固定 Complete() + #01 BroadPhase 正确性屏障保证, **无未保护冲突**。

### 7.3 特殊场景分析

#### 场景 A: CCD (#10) 使用过时 BVH

- **现象**: #10 CCD 查询 per-Cell BVH 时, BVH 仍反映 #01 Phase A 的 FatAABB (基于帧起始位置 P₀), 但 Body 已被 #09 Scatter 更新到新位置 P₁
- **安全保障**: FatAABB 膨胀余量 (velocityExpansion + specMargin) 覆盖正常单帧位移; MaxLinearVelocity 钳位限制; 漏检下帧 BroadPhase 自动修复
- **风险评级**: 低 — 仅在 Solver 施加极大冲量 (爆炸) 致 Body 超出 FatAABB 时可能发生 1 帧漏检
- **V1 策略**: 不加固, 与 Box2D v3 一致。若爆炸场景穿透明显, 可选方案 X (CCD 前 QuickEnlarge, ~2-5μs) 或方案 Y (CCD 双 Pass brute-force on small set)

#### 场景 B: ShapeCold.FatAABB 双写者

- **#01 Pre-A** 写 ShapeCold.FatAABB (所有 awake shape)
- **#11 BVHRefit** 写 ShapeCold.FatAABB (仅超出边界的 shape)
- **安全**: 两者在不同步骤, 严格串行, #11 写的值下帧被 #01 再次覆盖
- **风险评级**: 无 (sequential)

#### 场景 C: ContactStore 多阶段读写

- **#02 MergeContacts** 写 (create/update/destroy)
- **#05 ConstraintPrepare** 读 (gather 约束)
- **#08 StoreImpulses** 写 (warm start impulses)
- **#13 EventCollector** 读 + 写 SimFlags (读 flags → 事件 → 清 flags)
- **安全**: 全部串行, JobHandle 链 + Complete()① 隔离
- **风险评级**: 无 (sequential)

### 7.4 跨帧依赖 (Frame N → Frame N+1)

| Frame N Writer | Frame N+1 Reader | 数据 | 安全性 |
|----------------|------------------|------|--------|
| #08 StoreImpulses | #05 Prepare (warm start) | ContactStore.Manifold impulses | Complete()② 帧边界 |
| #11 BVHRefit | #01 Pre-A/Phase A | per-Cell BVH + ShapeCold.FatAABB | Complete()② 帧边界 |
| #12 SleepIsland | #01 Pre-A + #04 Gather | SleepMask + PhysBodyState | Complete()② 帧边界 |
| #09 Scatter | #01 Pre-A | Body Chunks (PhysTransform) | Complete()② 帧边界 |

**结论**: 帧间 RAW 通过 Complete()② 天然隔离, 无泄漏风险。

### 7.5 并发访问验证 (#13 + #14 Fork-Join)

| | #13 EventCollection | #14 BodyMoveCollection |
|---|---|---|
| **R** | ContactStore, SensorStore, ShapeStore | Body Chunks (Transform, BodyState), BodyColdData |
| **W** | EventBuffers (Contact/Sensor/Hit) + ContactStore.SimFlags | EventBuffers.BodyMoveEvents |

- 读集合无交集
- 写集合: EventBuffers 的不同 NativeList, 无 alias
- ContactStore.SimFlags 仅 #13 写, #14 不碰
- **结论**: Fork-Join 安全, 零冲突

---

## 8. 管线分区与错误恢复策略

### 8.1 三个容错域

```
╔══ Zone A: 碰撞检测 (可重试) ═══════════════════════════╗
║ #01 BroadPhase → #02 NarrowPhase → Complete()①       ║
║ #03 IslandSystem                                       ║
║ 数据: Transient buffers (帧间重建) + ContactStore       ║
║ 特性: 全部输出可从 ECS Chunks 重新计算                    ║
╚════════════════════════════════════════════════════════╝

╔══ Zone B: 求解 (不可部分重试, 可跳过) ═════════════════╗
║ #04 Gather → #05 Prepare → #06 Solver →              ║
║ #07 Restitution → #08 StoreImpulses → #09 Scatter    ║
║ 数据: BodyStateSoA + BodySimSoA + ConstraintGraph      ║
║ 特性: 全链式 ~160 Jobs, 内部 RAW 环环相扣               ║
╚════════════════════════════════════════════════════════╝

╔══ Zone C: 后处理 (可降级) ═══════════════════════════╗
║ #10 CCD → #11 BVHRefit → #12 Sleep →                ║
║ Fork(#13 Events, #14 BodyMove) → Complete()②          ║
║ 数据: Body Chunks + BVH + IslandStore + EventBuffers   ║
║ 特性: 各步独立性高, 可按条件跳过                         ║
╚════════════════════════════════════════════════════════╝
```

### 8.2 故障类型与恢复策略

#### F1: 容量溢出

| 故障点 | 检测时机 | 恢复策略 |
|--------|---------|---------|
| ContactStore 满 | #02 Merge | 丢弃溢出 contact + overflow 计数器, 下帧 SideStoreBlock 自动 2x 扩容 |
| JointStore 满 | SyncPoint Playback | 延迟到下帧 CommandBuffer retry |
| IslandStore 满 | #03 | 预分配 2x headroom (初始容量 = 2 × 预估最大 body 数) |
| BodyStateSoA 满 | #04 GatherCount | GatherCountJob 输出 total, PrefixSum 前检查并扩容 |

#### F2: 定点数溢出/退化

| 故障点 | 检测 | 恢复 |
|--------|------|------|
| Position 溢出 | IntegratePos 后检查 | 钳位到 WorldBounds, 清零速度, 触发 BodyEvent |
| Velocity 溢出 | IntegrateVel 已钳位 | 已处理 (MaxLinVel/MaxAngVel) |
| GJK 不收敛 | 循环计数 | 返回最后最优解 (Box2D 同策略) |
| TOI 不收敛 | 循环计数 | 返回 TOIState.Failed + t=1, 视为未碰撞 |
| Degenerate Manifold | Prepare 检查 normalSq | 设 SimFlags.Invalid, Solve 忽略 |

#### F3: BVH 结构损坏

| 故障点 | 检测 | 恢复 |
|--------|------|------|
| 叶节点 AABB 无效 | Phase A/BVHRefit | 跳过该 proxy + 标记 dirty, 下帧 Pre-A 重算 |
| 树退化 (不平衡) | Profile 检测 Phase B 耗时 | 渐进重平衡 (每帧 refit N 个节点) |
| proxy 泄漏 | 调试模式断言 (Shape 数 vs proxy 数) | 全量重建该 Cell BVH (~10μs/cell) |

#### F4: Island 图不一致

| 故障点 | 检测 | 恢复 |
|--------|------|------|
| 悬空 island 引用 | #03 FindRoot | 给该 body 创建新单 body island |
| Union-Find 环路 | 迭代次数超 islandCount | 强制 parent=self + DFS 重建子树 |
| 多余链节点 | DFS 后断言 | 下帧 MergeAwakeIslands 自动重连 |

### 8.3 分级恢复策略

```
Level 0 — 无感恢复 (热路径内联):
  ├── 速度/位置钳位 (IntegrateVel/IntegratePos 内)
  ├── GJK/TOI 迭代上限 fallback
  ├── Degenerate manifold 跳过 (SimFlags.Invalid)
  └── SideStoreBlock 自动 2x 扩容

Level 0b — 同帧修复 (BroadPhase 正确性兜底):
  ├── TransientNarrowPhaseBuffers 溢出 → Complete()⓪ → Resize → Retry overflow cells
  └── 禁止以截断候选对进入 NarrowPhase

Level 1 — 延迟修复 (下帧自修复):
  ├── BVH proxy 标记 dirty → 下帧 Pre-A 重算
  ├── Island 悬空引用 → 下帧 MergeAwakeIslands 重连
  ├── Joint 创建失败 → 下帧 CommandBuffer retry
  └── 非关键统计/Profiling 缓冲溢出 → 下帧扩容

Level 2 — 主动重建 (性能代价可控):
  ├── 单 Cell BVH 全量重建 (~10μs / cell)
  ├── Island 子树 DFS 重建 (FindRoot 超限时)
  └── Body 传送回 WorldBounds (position 溢出)

Level 3 — 降级运行 (跳过非必要步骤):
  ├── 跳过 CCD (#10) — EnableContinuous = false
  ├── 跳过 BVHRefit (#11) — 性能降级但不崩溃 (下帧 Pre-A 补偿)
  ├── 跳过 Sleep (#12) — 所有 island 保持 awake
  └── 跳过 Events (#13/#14) — 用户回调丢失但物理正确
```

---

## 9. PhysicsProfile 计时点

```csharp
/// <summary>
/// 物理管线性能剖析数据。对齐 Box2D v3 b2Profile。
/// 每帧由 PhysicsSystemGroup 在各步骤前后采集。
/// 全部时间单位: long (Stopwatch.GetTimestamp delta, 高精度)。
/// </summary>
public struct PhysicsProfile
{
    // ════════════════════════════════════════════
    //  Zone A: 碰撞检测阶段
    // ════════════════════════════════════════════

    /// <summary>#01 Pre-A: FatAABB 计算 + Cell diff + 请求发射 (per-Chunk SIMD)</summary>
    public long BroadPhasePreA;
    /// <summary>#01 Phase A: per-Cell BVH Update (per-dirty-Cell 并行)</summary>
    public long BroadPhaseA;
    /// <summary>#01 Post-A: CellTracker Finalize (per-changed-Shape)</summary>
    public long BroadPhasePostA;
    /// <summary>#01 Phase B: 双树 Pair-Finding + NarrowPhase Gather (per-Cell)</summary>
    public long BroadPhaseB;
    /// <summary>#02: per-Cell 碰撞检测 (12 种碰撞对 + Sensor)</summary>
    public long NarrowPhase;
    /// <summary>#02: MergeContactsJob (单线程, ContactStore 增删改)</summary>
    public long MergeContacts;
    /// <summary>#02: MergeSensorJob (单线程, SensorStore 当前帧写入)</summary>
    public long MergeSensor;
    /// <summary>#03: IslandSystem Phase B MergeAwakeIslands (主线程)</summary>
    public long IslandMerge;
    /// <summary>#03: IslandSystem Phase C SplitDirtyIslands (主线程 DFS)</summary>
    public long IslandSplit;

    // ════════════════════════════════════════════
    //  Zone B: 求解阶段
    // ════════════════════════════════════════════

    /// <summary>#04: Gather 全部 (Count + PrefixSum + IslandSort + Copy)</summary>
    public long Gather;
    /// <summary>#05: per-island 图着色 + 约束构建</summary>
    public long ConstraintPrepare;
    /// <summary>#06: TGS 子步循环 (全部子步累计)</summary>
    public long SolverTotal;
    /// <summary>#07: 弹性恢复</summary>
    public long Restitution;
    /// <summary>#08: 暖启动缓存</summary>
    public long StoreImpulses;
    /// <summary>#09: Scatter (SoA → ECS)</summary>
    public long Scatter;

    // ════════════════════════════════════════════
    //  Zone C: 后处理阶段
    // ════════════════════════════════════════════

    /// <summary>#10: CCD/TOI (bullet body 连续碰撞)</summary>
    public long CCD;
    /// <summary>#11: BVH Refit (EnlargeCheck + BuildDirtyList + BVHEnlarge)</summary>
    public long BVHRefit;
    /// <summary>#12: 休眠判定</summary>
    public long SleepIsland;
    /// <summary>#13: Contact/Sensor/Hit 事件收集</summary>
    public long EventCollection;
    /// <summary>#14: Body 位移事件收集</summary>
    public long BodyMoveCollection;

    // ════════════════════════════════════════════
    //  汇总
    // ════════════════════════════════════════════

    /// <summary>全帧 Step() 总耗时 (含两个 Complete 等待)</summary>
    public long StepTotal;

    /// <summary>活跃 contact 数 (进入 #05 Prepare 的)</summary>
    public int ContactCount;
    /// <summary>awake island 数</summary>
    public int IslandCount;
    /// <summary>solver-active body 数 (进入 Gather 的)</summary>
    public int BodyCount;
    /// <summary>BroadPhase Phase B 产出的候选对数</summary>
    public int PairCount;
    /// <summary>CCD 处理的 bullet body 数</summary>
    public int BulletCount;
    /// <summary>ConstraintGraph 颜色数</summary>
    public int ColorCount;
}
```

### 9.1 采集方式

```csharp
/// <summary>
/// PhysicsSystemGroup 中的采集伪代码。
/// 使用 Stopwatch.GetTimestamp() 在 Job 调度前后采集。
/// 注意: 调度时间 ≠ 执行时间, 需在 Complete 点后补正。
/// </summary>
long t0 = Stopwatch.GetTimestamp();
// ... 调度 BroadPhase Jobs ...
long t1 = Stopwatch.GetTimestamp();
profile.BroadPhasePreA = t1 - t0;
// ... (直到 Complete()① 后, Zone A 的调度时间转为实际执行时间)

// Complete()① 后, 用实际墙钟补正 Zone A
long wallZoneA = Stopwatch.GetTimestamp() - zoneAStart;
// 各 Job 内部可选使用 Burst Timer 精确计时

// Zone B 全链式, 在 Complete()② 后一次性补正
```
