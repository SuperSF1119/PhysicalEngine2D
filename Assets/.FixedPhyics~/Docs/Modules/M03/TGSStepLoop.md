# TGSStepLoop (TGS 子步循环编排)

> 所属模块: [M03 TGS GraphColoring](../Module_03_TGS_GraphColoring.md)  
> 目标文件: `Systems/SolverSystem.cs`  
> 复用参考: `FixedBox2DV3/Dynamics/Solver.cs` 95-202行  
> 数据依赖: [BodyStateSoA](BodyStateSoA.md), [BodySimSoA](BodySimSoA.md), [GatherScatterJobs](GatherScatterJobs.md)

## 职责

编排 #06 TGS 子步循环。将一帧分为 SubStepCount 个子步, 每子步按顺序执行: 速度积分 → (warm start) → 偏置求解 → 位置积分 → 无偏置求解。

**注**: #05 ConstraintPrepare、#07 Restitution、#08 StoreImpulses 是独立 System, 不在本函数内。详见 [PhysicsSystemGroup.md](../Infrastructure/PhysicsSystemGroup.md)。

## 所属关系

- **调用者**: PhysicsSystemGroup 中 SolverSystem (#06) 的 Update
- **调度**: [IntegrateVelocitiesJob](IntegrateJobs.md), ContactSolverFunc.Solve/WarmStart (per-color), JointSolverFunc (per-color), [IntegratePositionsJob](IntegrateJobs.md)
- **读写**: [BodyStateSoA](BodyStateSoA.md) (速度+delta, island 分段 R/W), [BodySimSoA](BodySimSoA.md) (仅IntegrateVel读+IsSpeedCapped写), [IslandConstraintGraph](ConstraintGraph.md) (per-island, 见 [IslandStore](../Infrastructure/IslandStore.md))
- **前置**: #05 ConstraintPrepareSystem (per-island 图着色 + Prepare 已完成)
- **后续**: #07 RestitutionSystem → #08 StoreImpulsesSystem → #09 FinalizePositionsSystem (Scatter), 均在 island task 内

---

## 子步循环伪代码

```csharp
/// <summary>
/// #06 TGS 子步循环 — Per-Island 内部循环。
/// 由 SolverSystem 对每个 awake island 独立调度 (dispatch 策略见 Module_03 §4.2/§7)。
/// 全部操作在 island-segmented SoA (BodyStateSoA + BodySimSoA) 上, 不碰 ECS Chunks。
/// 所有 Job 通过 JobHandle 依赖链串联。
/// 
/// 不包含: #05 Prepare (由 ConstraintPrepareSystem 独立调度)
///         #07 Restitution (同在 island task 内, 由 RestitutionSystem 调度)
///         #08 StoreImpulses (同在 island task 内, 由 StoreImpulsesSystem 调度)
/// 
/// Island dispatch 策略 (SolverSystem 负责):
///   小 island (≤64 bodies):  内联求解 (单线程, 零 Job 开销, L1 热)
///   中 island (65-512 bodies): 单 Job (L2 热)
///   大 island (>512 bodies):  多 Job (颜色内 IJobParallelFor)
/// </summary>
public JobHandle ScheduleIslandSolverChain(
    ref PhysicsWorld world,
    ref IslandSolveData islandData,  // per-island: SimStartIndex, SimBodyCount, IslandConstraintGraph
    PhysicsSettings settings,
    JobHandle inputDep)
{
    var handle = inputDep;
    int subStepCount = settings.SubStepCount;
    FP h = settings.Dt / subStepCount;
    FP invH = FP.One / h;
    ref IslandConstraintGraph islandGraph = ref islandData.Graph;
    int simStart = islandData.SimStartIndex;
    int simCount = islandData.SimBodyCount;

    // 预计算速度上限 (用于 IntegrateVelocities 钳制)
    FP maxLinVel = settings.MaxLinearVelocity;
    FP maxAngVel = FMath.Min(
        settings.MaxAngularVelocity,
        (FP)0.25m * invH  // Box2D v3: MaxRotation * InvH
    );
    FP maxLinVelSq = maxLinVel * maxLinVel;
    FP maxAngVelSq = maxAngVel * maxAngVel;

    var context = new ContactSolverContext {
        BodyStates = world.BodyStateSoA,
        BodySims = world.BodySimSoA,
        Graph = &islandGraph,                 // per-island IslandConstraintGraph
        SimStartIndex = simStart,             // island 在全局 SoA 中的起始偏移
        SimBodyCount = simCount,              // island body 数
        InvH = invH,
        H = h,
        ContactSoftness = Softness.MakeSoft(settings.ContactHertz, settings.ContactDampingRatio, h),
        StaticSoftness = Softness.MakeSoft(2 * settings.ContactHertz, settings.ContactDampingRatio, h),
        PushOutVelocity = settings.ContactPushOutVelocity,
        RestitutionThreshold = settings.RestitutionThreshold,
    };

    // inputDep 来自 #05 ConstraintPrepareSystem (Prepare + 图着色已完成)

    // --- #06 TGS 子步循环 ---
    for (int sub = 0; sub < subStepCount; sub++)
    {
        // Step 1: 速度积分 (Force + Gravity + Damping + Clamp)
        // 仅处理当前 island 的 body 范围 [simStart, simStart+simCount)
        // 读 BodySimSoA 全部字段, 写 IsSpeedCapped
        // 读写 BodyStateSoA.VelocityX/Y/AngularVelocity
        // (链式调度: 通过 handle 依赖, 不调用 Complete)
        handle = new IntegrateVelocitiesJob {
            VelocityX = world.BodyStateSoA.VelocityX + simStart,   // island 分段偏移
            VelocityY = world.BodyStateSoA.VelocityY + simStart,
            AngularVelocity = world.BodyStateSoA.AngularVelocity + simStart,
            InvMass = world.BodySimSoA.InvMass + simStart,
            InvInertia = world.BodySimSoA.InvInertia + simStart,
            LinDamping = world.BodySimSoA.LinDamping + simStart,
            AngDamping = world.BodySimSoA.AngDamping + simStart,
            GravityScale = world.BodySimSoA.GravityScale + simStart,
            ForceX = world.BodySimSoA.ForceX + simStart,
            ForceY = world.BodySimSoA.ForceY + simStart,
            Torque = world.BodySimSoA.Torque + simStart,
            Flags = world.BodySimSoA.Flags + simStart,
            IsSpeedCapped = world.BodySimSoA.IsSpeedCapped + simStart,
            GravityX = settings.Gravity.X.RawValue,
            GravityY = settings.Gravity.Y.RawValue,
            H = h.RawValue,
            MaxLinVelSq = maxLinVelSq.RawValue,
            MaxAngVelSq = maxAngVelSq.RawValue,
            MaxLinVel = maxLinVel.RawValue,
            MaxAngVel = maxAngVel.RawValue,
        }.ScheduleParallel(simCount, 64, handle);  // island body 数, 非全局

        // Step 2: Warm start (仅首子步, 链式调度)
        // 颜色间依赖: WarmStart 修改 body 速度, 不同颜色可能共享 body,
        // 必须按颜色顺序执行 (依赖链保证: color 0 handle → color 1 dep)。
        // 同色内 Contact SIMD 并行 + Joint SIMD 并行, 互不共享 body。
        if (sub == 0 && settings.EnableWarmStarting)
        {
            for (int color = 0; color < islandGraph.ActiveColorCount; color++)
            {
                handle = ContactSolverFunc.ScheduleWarmStartContactsTask(..., context, color, handle);
                handle = JointSolverFunc.ScheduleWarmStartJointsFPW4(..., jointContext, color, handle);
            }
            handle = ContactSolverFunc.ScheduleWarmStartOverflowContacts(context, handle);
            handle = JointSolverFunc.ScheduleWarmStartOverflowJoints(jointContext, handle);
        }

        // Step 3: Biased solve (位置校正, 链式调度)
        // 每色: 先 Contact SIMD → 后 Joint (Per-Type SIMD, M05)
        // 读 BodyStateSoA.DeltaPos/DeltaRot (计算分离 s)
        // 读写 BodyStateSoA.Velocity/AngularVelocity (施加冲量)
        // 不读 BodySimSoA (InvMass/InvI 已缓存在 FPW4/JointConstraint 中)
        // 颜色来自 per-island IslandConstraintGraph (典型 2-5 色, 远少于全局 8+)
        for (int color = 0; color < islandGraph.ActiveColorCount; color++)
        {
            handle = ContactSolverFunc.ScheduleSolveContactsTask(..., context, color, useBias: true, handle);
            handle = JointSolverFunc.ScheduleSolveJointsTask(..., jointContext, color, useBias: true, handle);
        }
        handle = ContactSolverFunc.ScheduleSolveOverflowContacts(context, useBias: true, handle);
        handle = JointSolverFunc.ScheduleSolveOverflowJoints(jointContext, useBias: true, handle);

        // Step 4: 位置积分 (velocity → delta position/rotation)
        // 仅处理当前 island body 范围
        // 仅读 BodyStateSoA.Velocity, 写 BodyStateSoA.DeltaPosition/Rotation
        // 不读 BodySimSoA
        // (链式调度: 通过 handle 依赖, 不调用 Complete)
        handle = new IntegratePositionsJob {
            DeltaPositionX = world.BodyStateSoA.DeltaPositionX + simStart,
            DeltaPositionY = world.BodyStateSoA.DeltaPositionY + simStart,
            DeltaRotationCos = world.BodyStateSoA.DeltaRotationC + simStart,
            DeltaRotationSin = world.BodyStateSoA.DeltaRotationS + simStart,
            VelocityX = world.BodyStateSoA.VelocityX + simStart,
            VelocityY = world.BodyStateSoA.VelocityY + simStart,
            AngularVelocity = world.BodyStateSoA.AngularVelocity + simStart,
            H = h.RawValue,
        }.ScheduleParallel(simCount, 64, handle);  // island body 数

        // Step 5: Unbiased solve (纯速度, 链式调度)
        // 每色: 先 Contact → 后 Joint, 与 Step 3 相同顺序
        for (int color = 0; color < islandGraph.ActiveColorCount; color++)
        {
            handle = ContactSolverFunc.ScheduleSolveContactsTask(..., context, color, useBias: false, handle);
            handle = JointSolverFunc.ScheduleSolveJointsTask(..., jointContext, color, useBias: false, handle);
        }
        handle = ContactSolverFunc.ScheduleSolveOverflowContacts(context, useBias: false, handle);
        handle = JointSolverFunc.ScheduleSolveOverflowJoints(jointContext, useBias: false, handle);
    }

    // 子步循环结束, 返回 handle 供 #07 RestitutionSystem 衔接
    return handle;
}
```

---

## ContactSolverContext 扩展

VelocityIntegration 审阅后, ContactSolverContext 新增 BodySimSoA 引用:

```csharp
/// <summary>
/// 约束求解器上下文 (per-island 构建, 栈变量)。
/// 每个 island task 开始时构建, 指向 island-segmented SoA 和 per-island IslandConstraintGraph。
/// </summary>
public struct ContactSolverContext
{
    /// <summary>Body 可变状态 (速度+delta, TGS 全程 R/W)</summary>
    public BodyStateSoA BodyStates;
    /// <summary>Body 常量数据 (质量/阻尼/力/标志, Prepare 时读取)</summary>
    public BodySimSoA BodySims;
    /// <summary>Per-Island 约束图着色 (取代全局 ConstraintGraph)</summary>
    public IslandConstraintGraph* Graph;
    // ... (InvH, Softness, SimStartIndex, SimBodyCount, etc.)
}
```

---

## Job 调度策略

### Job 类型与并行度

| 阶段 | Job 类型 | 并行度 | 读 BodySimSoA? |
|------|---------|--------|----------------|
| IntegrateVelocities | IJobFor.ScheduleParallel (per body) | bodyCount / 64 | **是** (全部字段) |
| WarmStart per-color | IJobFor.ScheduleParallel (per FPW4 block) | constraintCount/4 per color | 否 (已缓存) |
| Solve per-color | IJobFor.ScheduleParallel (per FPW4 block) | 同上 | 否 (已缓存) |
| IntegratePositions | IJobFor.ScheduleParallel (per body) | bodyCount / 64 | 否 |
| Overflow solve | IJobFor.Schedule (单线程) | 1 | 否 |

注: Restitution (#07) 和 StoreImpulses (#08) 由独立 System 调度, 不在 ScheduleSolverChain 内。

**关键性能特征**: 在整个 TGS 子步循环中, 仅 IntegrateVelocities 读取 BodySimSoA。其他所有阶段 (Solve, WarmStart) 完全不接触 BodySimSoA, 保持 Solve 热循环的 cache footprint 最小化。

### 链式调度 (JobHandle Chain) — 求解区间零内部 Complete

**颜色间依赖**: 不同颜色可能共享 body, 必须顺序执行。但不需要逐色 `Complete()`, 改用 **JobHandle 依赖链**: 每个 Job 的 `Schedule` 传入前一个 Job 的 handle 作为 dependency, Job System 自动保证执行顺序。求解区间 (#04 Gather → #05 Prepare → #06 TGS × N → #07 Restitution → #08 Store → #09 Scatter) 全链式, **零内部 Complete()**, 最终由 `Complete()②` (管线末尾) 统一等待。

**注**: 全管线共 2 个 Complete(): ①碰撞后 (供 #03 主线程 Island) ②管线末 (供用户读 Events)。详见 [PhysicsSystemGroup.md](../Infrastructure/PhysicsSystemGroup.md) §2。

**性能收益**: Per-Island 架构下, 小 island 内联零 Job 开销; 中/大 island 求解区间链式 Job 零内部 Complete。island 间完全并行, 无全局 barrier。

调度伪代码:

```csharp
/// <summary>
/// #06 TGS 子步循环链式调度 (简化版, Per-Island)。
/// 由 SolverSystem 对每个 awake island 独立调度。
/// 颜色间顺序由依赖链保证, 同色内由 ScheduleParallel 并行。
/// 
/// inputDep 来自 #05 ConstraintPrepareSystem (per-island)。
/// 返回 handle, 在 island task 内供 #07/#08 衔接。
/// </summary>
public JobHandle ScheduleIslandSolverChain(
    ref PhysicsWorld world,
    ref IslandSolveData islandData,
    PhysicsSettings settings,
    JobHandle inputDep)
{
    var handle = inputDep;
    ref IslandConstraintGraph islandGraph = ref islandData.Graph;
    int colorCount = islandGraph.ActiveColorCount;  // per-island, 典型 2-5 色
    int simStart = islandData.SimStartIndex;
    int simCount = islandData.SimBodyCount;

    // --- #06 TGS 子步循环 (per-island) ---
    for (int sub = 0; sub < settings.SubStepCount; sub++)
    {
        // Step 1: 速度积分 (island bodies only)
        handle = new IntegrateVelocitiesJob { ... }.ScheduleParallel(simCount, 64, handle);

        // Step 2: WarmStart (仅首子步, island 颜色)
        if (sub == 0 && settings.EnableWarmStarting)
        {
            for (int c = 0; c < colorCount; c++)
                handle = new WarmStartContactsJob { ... }.ScheduleParallel(colorCounts[c]/4, 4, handle);
            handle = new WarmStartOverflowJob { ... }.Schedule(overflowCount, handle);
        }

        // Step 3: SolveBiased (island 颜色间链式依赖)
        for (int c = 0; c < colorCount; c++)
            handle = new SolveContactsJob { UseBias = true, ... }.ScheduleParallel(colorCounts[c]/4, 4, handle);
        handle = new SolveOverflowJob { UseBias = true, ... }.Schedule(overflowCount, handle);

        // Step 4: 位置积分 (island bodies only)
        handle = new IntegratePositionsJob { ... }.ScheduleParallel(simCount, 64, handle);

        // Step 5: SolveUnbiased (island 颜色间链式依赖)
        for (int c = 0; c < colorCount; c++)
            handle = new SolveContactsJob { UseBias = false, ... }.ScheduleParallel(colorCounts[c]/4, 4, handle);
        handle = new SolveOverflowJob { UseBias = false, ... }.Schedule(overflowCount, handle);
    }

    return handle;  // island task 内 → #07 Restitution → #08 StoreImpulses
}
```

**注意事项**:
- 每个 Job struct 必须是独立实例 (不能在循环中复用同一 struct, 因为 Schedule 后 struct 被 Job System 持有)
- 子步间的 Job struct 字段不变 (相同 SoA 指针, 相同参数), 可通过模板化减少构造开销
- 返回的 handle 传递给 #07 RestitutionSystem → #08 StoreImpulsesSystem → #09 Scatter → ..., 求解区间零内部 Complete (由 Complete()② 管线末统一等待)

---

## WarmStart 审阅细化 (2026-04-13)

### Contact WarmStart 优化: Velocity-Only Gather

WarmStart 仅修改速度 (VelocityX/Y, AngularVelocity), 不修改 DeltaPosition/DeltaRotation。提供精简版 Gather 函数:

```csharp
/// <summary>
/// [WarmStart 专用] 仅 gather 3 个速度字段, 减少 57% 内存带宽。
/// 对比 GatherBodies_FP (7 字段 × 4 lane = 224B/batch),
/// 本函数仅 3 字段 × 4 lane = 96B/batch。
/// </summary>
public static BodyVelocityFPW4 GatherBodiesVelocityOnly_FP(in BodyStateSoA states, int4 indices);

public struct BodyVelocityFPW4
{
    public FVec2W4 V;  // 4 线速度
    public FPW4 W;     // 4 角速度
}
```

ScatterBodies_FP 已天然只写速度 (VelocityX/Y, AngularVelocity), WarmStart 和 Solve 共用同一 Scatter 函数。

### Joint WarmStart SIMD 统一方案

所有 7 种关节的 WarmStart 使用统一 SIMD 内核 (详见 [JointSolverIntegration](../M05/JointSolverIntegration.md)):

1. Prepare 阶段: per-type switch 预计算 JointWarmStartCache (P, AxialA, AxialB, Anchor)
2. WarmStart 阶段: 统一 FPW4 内核, 不同类型关节可混合打包到同一 FPW4 块
3. Solve 阶段: 保持 per-type 标量 (各关节 Solve 逻辑差异大, 无法统一)

### ManifoldPoint 帧间匹配 (NarrowPhase 职责)

WarmStart 的有效性依赖于 NarrowPhase 中的 ManifoldPoint 帧间匹配:

1. NarrowPhase 计算新 Manifold 后, 在 MergeContactsJob 中通过 `ManifoldPoint.Id` (ushort) 匹配新旧接触点
2. 匹配成功的点继承上帧的 NormalImpulse/TangentImpulse
3. 未匹配的新点冲量为 0 (新接触, 无 warm start)
4. Prepare 阶段读取这些冲量并乘以 `warmStartScale` 打包到 FPW4

详见 [NarrowPhaseJob](../M02/NarrowPhaseJob.md) MergeContactsJob.WarmStartMatchPoints。
