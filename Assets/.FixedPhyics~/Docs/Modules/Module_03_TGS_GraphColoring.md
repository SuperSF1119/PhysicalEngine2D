# Module 03B: TGS 子步求解 + 图着色并行 (TGS GraphColoring)

> 依赖模块: M02 (碰撞检测 → Manifold → ContactStore), M03A (Island Core)  
> 被依赖: M04 (Events), M05 (Joints), M06 (Sleep/Wake), M07 (CCD)  
> 复用源码: `ContactSolver.cs` (~1162行), `ConstraintGraph.cs` (~74行), `Solver.cs` (~351行)  
> 贡献 Infrastructure: [ContactStore](Infrastructure/ContactStore.md) 求解字段

---

## 1. 模块职责

核心物理约束求解器, **Per-Island 并行求解架构**。M03B 不再负责创建/维护 island 拓扑; 它只消费 M03A 产出的 `AwakeIslands` 与 `IslandSolveData`:

- **Per-Island 求解**: 每个 awake island 独立 Gather/着色/TGS Solve/Scatter, island 间完全并行
- TGS (Temporal Gauss-Seidel) 子步循环: 将一帧分为 N 个子步, 每子步求解约束
- Per-Island 图着色: 每个 island 独立着色 (2-5 色, 远少于全局 8+), 消除全局 barrier
- SIMD 4-lane 宽体求解: ContactConstraintFPW4, 每次处理 4 个约束
- 溢出约束标量求解: 超过 11 色的约束走标量路径
- Softness (弹簧-阻尼): 软约束参数控制约束刚度
- Warm starting: 使用上帧冲量加速收敛
- Restitution (弹性恢复): 子步循环后一次性施加

---

## 2. 性能设计原则

- **Per-Island 并行**: 每个 awake island 独立求解, island 间零同步。小 island (≤64 bodies) 的 per-color 热循环 working set (~12KB) 驻留 **L1**; 中 island (65-200 bodies) working set (~38KB) 驻留 **L2**; 大 island (>200) 自动退化为 per-color 并行
- **Per-Island 图着色**: 每个 island 独立着色 (典型 2-5 色), 无全局 barrier。消除全局 8 色串行瓶颈
- **Work-stealing 调度**: island 任务通过 IJobParallelForBatch 或自定义 task 系统分发, 小 island 填补大 island 等待间隙
- **SIMD 4-lane**: 每 4 个同色约束打包为 `ContactConstraintFPW4`, 向量化求解
- **Island-segmented SoA**: 全局 BodySimSoA + BodyStateSoA, 按 island 分段连续排列, 每个 island 的数据在 SoA 中紧邻
- **零分配 TGS 循环**: BodyStateSoA + BodySimSoA 帧间复用 (Reset 不 Free), 约束数组预分配
- **Warm start 仅首子步**: 后续子步使用上一子步结果, 不重复加载上帧缓存
- **位偏移分离**: biased solve (位置校正) + unbiased solve (速度求解) 分开, 提高稳定性
- **Softness 替代 Baumgarte**: 弹簧-阻尼模型替代传统位置校正, 更稳定的堆叠

---

## 3. 类设计文档

- [BodyStateSoA](M03/BodyStateSoA.md) — 求解器瞬态 body 状态 (速度+delta, SoA 布局, 56B/body)
- [BodySimSoA](M03/BodySimSoA.md) — 求解器瞬态 body 常量 (质量/阻尼/力/标志, SoA 布局, 102B/body, 与 BodyStateSoA 独立)
- [ContactConstraintFPW4](M03/ContactConstraintFPW4.md) — SIMD 4-lane 接触约束
- [ContactConstraint](M03/ContactConstraint.md) — 标量溢出接触约束 (248B)
- [ContactSolverFunc](M03/ContactSolverFunc.md) — 约束求解函数集 (Prepare/WarmStart/Solve/Restitution/Store)
- [ContactSolverContext](M03/ContactSolverContext.md) — 求解器上下文打包 (144B, 栈变量)
- [ConstraintGraph](M03/ConstraintGraph.md) — 图着色 (11色 + 溢出)
- [TGSStepLoop](M03/TGSStepLoop.md) — TGS 子步循环编排
- [Softness](M03/Softness.md) — 软约束参数 (24B, 替代 Baumgarte)
- [IntegrateJobs](M03/IntegrateJobs.md) — 速度积分 (Force+Gravity+Damping) + 位置积分 Job
- [GatherScatterJobs](M03/GatherScatterJobs.md) — ECS Chunks ↔ 扁平 SoA 数据搬运 (prefix-sum Gather + Scatter)
- [Module 03A Island Core](Module_03A_IslandCore.md) — Island 拓扑、AwakeIslands、DirtyIslandIds、Merge/Split

---

## 4. 类之间的关系

### 4.1 所属关系

```
PhysicsWorld
    ├── has-a BodyStateSoA           — 全局 SoA (按 island 分段), 速度+delta (56B/body, 帧间复用)
    ├── has-a BodySimSoA             — 全局 SoA (按 island 分段), 常量 (102B/body, 帧间复用)
    ├── has-a EntityToSim            — EntityIndex → SimIndex 映射表 (Gather 时建立)
    ├── has-a IslandStore            — Island 存储 (含 IslandSolveData: SoA 范围 + 颜色数据)
    └── has-a ContactStore           — ContactSim 数据 (NarrowPhase 写入, Solver 读写)

IslandSolveData (per-island, IslandStore 管理)
    ├── has-val SimStartIndex        — 该 island 在全局 SoA 中的起始偏移
    ├── has-val SimBodyCount         — 该 island 的 body 数
    ├── has-a IslandConstraintGraph  — 该 island 的 per-island 图着色
    └── has-a IslandSolveContext     — 该 island 的求解上下文

IslandConstraintGraph (per-island, 取代全局 ConstraintGraph)
    ├── has-many GraphColor[MaxColors] — 每色: ContactArray + ContactConstraintFPW4
    │     正式颜色: 有 BitSet (island-local body 占用标记)
    │     溢出桶: 无 BitSet
    └── 方法: PrepareColoring / AssignContactColor / AssignJointColor
    ※ 颜色数 = island 内 max degree + 1 (典型 2-5, 远少于全局 8+)

IslandSolveContext (per-island 瞬态)
    ├── has-ptr BodyStateSoA         — 指向全局 SoA 的 island 分段 (startIdx 偏移)
    ├── has-ptr BodySimSoA           — 同上
    ├── has-ref IslandConstraintGraph — 该 island 的颜色数据
    ├── has-val Softness             — 软约束参数
    └── has-val InvH, Dt             — 时间步参数

ContactConstraintFPW4 (SIMD, per-color 数组元素)
    └── 逻辑成员 of IslandConstraintGraph.GraphColor.ContactConstraints
```

### 4.2 TGS 子步循环流程 (Per-Island)

```
// ═══ Per-Island 并行求解 (island 间零同步) ═══
// 每个 awake island 独立执行完整 TGS 循环

For each awake island (并行 dispatch, work-stealing):
  
  for sub = 0 to SubStepCount-1:
      ┌─ Step 1: IntegrateVelocities (island bodies only)
      │
      ├─ Step 2: [sub==0 only] WarmStart per-color (SIMD) + overflow (scalar)
      │
      ├─ Step 3: Solve with bias (position correction)
      │    for color = 0 to island.ActiveColorCount-1:
      │        SolveContactsTask (SIMD, useBias=true)
      │        SolveJointsTask (per-type, useBias=true, M05)
      │    SolveOverflowContacts (scalar, useBias=true)
      │    SolveOverflowJoints (scalar, useBias=true, M05)
      │
      ├─ Step 4: IntegratePositions (island bodies only)
      │
      └─ Step 5: Solve without bias (pure velocity)
           for color = 0 to island.ActiveColorCount-1:
               SolveContactsTask (SIMD, useBias=false)
               SolveJointsTask (per-type, useBias=false, M05)
           SolveOverflowContacts (scalar, useBias=false)
           SolveOverflowJoints (scalar, useBias=false, M05)
  
  After all sub-steps (per island):
      Step 6: ApplyRestitution per-color + overflow
      Step 7: StoreImpulses per-color + overflow

// ═══ Island dispatch 策略 ═══
// 小 island (≤64 bodies):  内联求解 (单线程, 零 Job 调度开销, per-color working set ~12KB 驻留 L1)
// 中 island (65-512 bodies): 单 Job, 内部按 island 颜色串行 (≤200: working set ~38KB 驻留 L2)
// 大 island (>512 bodies):  多 Job, 颜色内 IJobParallelFor 并行
```

---

## 5. 使用说明

### 5.1 调整求解器参数

```csharp
var settings = PhysicsSettings.Default();
settings.SubStepCount = 4;        // TGS 子步数 (默认 4, 增大提高稳定性)
settings.ContactHertz = 30;       // 约束频率 Hz (越高越刚)
settings.RestitutionThreshold = FP.One; // 低于此速度不触发弹性
```

### 5.2 图着色的 body 约束

当一个 body 参与过多约束时 (超过 11 色), 多余的约束进入 overflow 桶。Overflow 约束串行标量求解, 不影响正式颜色的并行性。健康的物理场景中 overflow 应 <5%。

---

## 6. 注意事项

### 6.1 子步数 vs 性能

SubStepCount 直接乘以求解器开销。4 子步 = 4x integrate + 4x solve(biased) + 4x solve(unbiased) + 1x restitution + 1x store。增加子步提高稳定性 (堆叠、链式约束) 但线性增加 CPU 成本。

### 6.2 图着色的首适应 (first-fit) 偏向

首适应算法倾向于低编号颜色聚集更多约束, 高编号颜色可能很空。这导致并行负载不均。可选优化: 颜色内再分 batch, 每 batch 64-128 个约束, 细粒度并行。

### 6.3 SIMD 填充 (padding to SimdWidth)

每色约束数需要填充到 4 的倍数 (SimdWidth=4)。填充约束的 body index 设为 `NullSimIndex = 0` (哨兵 body: 零速度, InvMass=0), 冲量施加无效果。填充浪费 <25% (最坏每色 3 个 padding)。

### 6.4 Softness vs Baumgarte

传统 PGS 使用 Baumgarte 位置校正 (直接按穿透深度修正速度), 容易不稳定。TGS 使用 Softness (弹簧-阻尼模型): `BiasRate * separation`, `MassScale * effectiveMass`, `ImpulseScale * totalImpulse`。Softness 在高速碰撞和堆叠场景下更稳定。

### 6.5 Restitution 在子步外施加

Restitution (弹性恢复) 不在子步内施加, 避免多次弹跳放大。仅在全部子步完成后, 对满足速度阈值的接触点施加一次 restitution 冲量。

---

## 7. 管线集成点

```
#03 IslandSystem — M03A Island Core: MergeAwakeIslands + SplitDirtyIslands

#04 GatherSystem — Per-Island Gather (ECS → island-segmented SoA)
    Phase 1: CountJob (per-Chunk, 统计有效 body)
    Phase 2: IslandSortJob (按 island 分组, 计算 island SoA 范围)
    Phase 3: CopyJob (per-Chunk, 写入 island-segmented SoA)

#05 ConstraintPrepareSystem (per-island 图着色 + 约束 Prepare)
    For each awake island:
      PrepareColoring → AssignContactColor → AssignJointColor
      PrepareContacts (SIMD FPW4) → PrepareJoints (Per-Type SoA)

#06 SolverSystem — Per-Island 并行 TGS Solve (子步循环):
    对所有 awake island 并行 dispatch:
      island task 内部:
        TGS Sub-step Loop × SubStepCount:
          IntegrateVelocities (island bodies)
          [sub==0] WarmStart (island 颜色)
          SolveBiased (island 颜色, Contact SIMD + Joint Per-Type)
          IntegratePositions (island bodies)
          SolveUnbiased (island 颜色)

#07 Restitution — island task 内 ApplyRestitution (island 颜色)

#08 StoreImpulses — island task 内 StoreImpulses (island 颜色)

    allIslandHandles.Complete() ← 所有 island 完成后唯一的同步点

#09 FinalizePositionsSystem (Scatter) — Per-Island Scatter (SoA → ECS)
```

---

## 8. 性能分析

| 指标 | 值 |
|------|-----|
| Per-Island 图着色 | O(C_island * K_island), K_island 典型 2-5 (vs 全局 8+) |
| PrepareContactsTask | ~200 cycles/约束 (构建 FPW4 + gather body mass) |
| WarmStart (SIMD) | ~50 cycles/4约束 (4-lane apply cached impulse) |
| Solve (SIMD, per sub-step) | ~150 cycles/4约束 (4-lane normal+tangent impulse) |
| Solve (overflow scalar) | ~300 cycles/约束 |
| IntegrateVelocities | ~30 cycles/body (Force + Gravity + per-body Damping + Clamp, ~20 FP ops) |
| IntegratePositions | ~20 cycles/body (v*h → delta) |
| ApplyRestitution | ~80 cycles/4约束 (仅超阈值) |
| Island dispatch 开销 | Per-island Job 调度, 小 island 内联无 Job 开销 |
| **并行度** | island 间完全并行, 无全局 barrier; 大 island 内颜色间串行 |
| 总计 (1K contacts, 100 islands, 4 sub-steps) | ~1-1.5ms @3GHz (估算, island 间并行分摊) |

---

## 9. WarmStart 审阅结果摘要 (2026-04-13)

### 9.1 已确认的设计决策

| 决策 | 结论 |
|------|------|
| Contact WarmStart Gather 优化 | 使用 `GatherBodiesVelocityOnly_FP` (仅速度 3 字段, -57% 带宽) |
| Joint WarmStart | 统一 SIMD: Prepare per-type 预计算 → WarmStart 统一 FPW4 内核 |
| 颜色间依赖 | WarmStart 与 Solve 相同: 必须按颜色顺序执行 |
| EnableWarmStarting 粒度 | 保持全局开关, 不增加 per-body 粒度 |
| Teleport 处理 | API 层清除相关 contact 冲量, 不需框架级 per-body 标志 |
| managed 类型消除 | 全部使用 unsafe 指针 / NativeArray, 零 Span/Memory |

### 9.2 严重发现: ManifoldPoint 帧间匹配

FixedBox2DV3 原始移植**缺失** Box2D v3 的 ManifoldPoint 帧间匹配逻辑, 导致 WarmStart 冲量在 NarrowPhase 覆盖新 Manifold 时丢失 (每帧冲量被重置为 0)。

新 ECS 框架中已在 [NarrowPhaseJob](M02/NarrowPhaseJob.md) 的 `MergeContactsJob.WarmStartMatchPoints` 中设计修复: 通过 `ManifoldPoint.Id` (ushort) 匹配新旧帧的接触点, 将 NormalImpulse/TangentImpulse 正确传递。

### 9.3 详细文档链接

- Contact WarmStart 优化 → [ContactSolverFunc.md](M03/ContactSolverFunc.md) Phase 2
- Joint SIMD 统一方案 → [JointSolverIntegration.md](../M05/JointSolverIntegration.md) §7b
- TGS 循环集成 → [TGSStepLoop.md](M03/TGSStepLoop.md) Step 2 + 审阅细化节
- ManifoldPoint 匹配 → [NarrowPhaseJob.md](M02/NarrowPhaseJob.md) MergeContactsJob

---

## 10. SolveBiased 审阅结果摘要 (2026-04-14)

### 10.1 已确认的设计修正

| 修正 | 描述 |
|------|------|
| 投机接触三分支 | ContactSolverFunc 补全 s>0 投机分离 / s≤0 biased / s≤0 unbiased 三种状态 |
| ContactPushOutVelocity | PhysicsSettings + ContactSolverContext 新增推出速度钳制参数 (默认 3.0) |
| Joint 求解集成 | TGSStepLoop Step 3/5 每色先 Contact 后 Joint, overflow 同理 |
| MaxNormalImpulse 统一 | 修复旧 SIMD 路径用 total 而非 delta 的移植 bug, 新框架统一 delta |
| BodyStateSoA 访问模式 | Solve 对 DeltaPos/DeltaRot 只读 (非 R/W), 仅 IntegratePositions 写 |
| 无分支 Gather/Scatter | 哨兵 Index=0 消除 NullIndex 分支 (28次→0次), Scatter 同样无分支安全 |
| Softness 公式补全 | 完整三分支偏置逻辑 + PushOutVelocity 钳制 |

### 10.2 详细文档链接

- 投机接触 + MaxNormalImpulse delta → [ContactSolverFunc.md](M03/ContactSolverFunc.md) 求解核心逻辑
- PushOutVelocity → [PhysicsSettings.md](Infrastructure/PhysicsSettings.md) + [ContactSolverContext.md](M03/ContactSolverContext.md)
- Joint 求解集成 → [TGSStepLoop.md](M03/TGSStepLoop.md) Step 3/5
- 无分支 Gather/Scatter → [ContactSolverFunc.md](M03/ContactSolverFunc.md) SIMD 辅助函数
- Softness 完整公式 → [Softness.md](M03/Softness.md)

---

## 11. 目标文件清单

### M03B 自有文件

| 文件 | 内容 |
|------|------|
| `Solver/ContactSolverFunc.cs` | 约束求解函数 (Prepare/WarmStart/Solve/Restitution/Store, SIMD+scalar) |
| `Solver/ConstraintGraph.cs` | 图着色 (GraphColor + BitSet + AssignColor) |
| `Solver/ContactConstraintTypes.cs` | ContactConstraintFPW4 + ContactConstraint + ContactSolverContext |
| `Solver/BodyStateSoA.cs` | 瞬态 body 状态 SoA (速度+delta, 56B/body) |
| `Solver/BodySimSoA.cs` | 瞬态 body 常量 SoA (质量/阻尼/力/标志, 102B/body, 与 BodyStateSoA 独立) |
| `Solver/Softness.cs` | Softness struct + MakeSoft |
| `Systems/SolverSystem.cs` | TGS 子步循环编排 |
| `Systems/IntegrateJobs.cs` | 速度积分 Job (Force+Gravity+Damping) + 位置积分 Job |
| `Systems/GatherScatterJobs.cs` | ECS Chunks ↔ 扁平 SoA 数据搬运 (prefix-sum Gather + Scatter + EntityToSim 映射) |

### M03B 向 Infrastructure 贡献的字段

| Infrastructure 文件 | M03B 贡献 |
|---------------------|---------|
| `Stores/ContactStore.cs` | ContactSim 求解数据 (BodyEntityIdxA/B, Manifold, Friction, Restitution, Cache, SimFlags) |
| `Core/PhysicsWorld.cs` | BodyStateSoA 引用, BodySimSoA 引用, EntityToSim 映射表 |
| `Stores/IslandStore.cs` | IslandSolveData 的求解扩展 (per-island SoA 范围 + IslandConstraintGraph; 基础拓扑由 M03A 贡献) |
