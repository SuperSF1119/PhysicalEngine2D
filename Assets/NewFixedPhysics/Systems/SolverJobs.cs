// ═══════════════════════════════════════════════════════════════════════════════
// SolverJobs.cs
// 计划归属: impl-m03b — M03B TGS 并行求解 Job 集
// 计划文件: .cursor/plans/tgs_parallel_solver_7f4f00fd.plan.md
// 功能概述: TGS 并行调度的 Job 定义:
//          IslandBatchSolverJob      — 全 island fused batch (IJobParallelFor)
//          WarmStartColorJob        — 大岛 per-color SIMD 暖启动 (IJobParallelFor)
//          SolveColorJob            — 大岛 per-color SIMD 约束求解 (IJobParallelFor)
//          RestitutionColorJob      — 大岛 per-color SIMD 弹性恢复 (IJobParallelFor)
//          StoreColorJob            — 大岛 per-color SIMD 冲量存储 (IJobParallelFor)
//          WarmStartOverflowJob     — 大岛 overflow 暖启动 (IJob)
//          SolveOverflowJob         — 大岛 overflow 约束求解 (IJob)
//          RestitutionOverflowJob   — 大岛 overflow 弹性恢复 (IJob)
//          StoreOverflowJob         — 大岛 overflow 冲量存储 (IJob)
//
// 并行安全性保证 (NativeDisableUnsafePtrRestriction 依据):
//   1. Island 间 BodyStateSoA/BodySimSoA 不重叠 — 每个 island 的 SimStartIndex 划分了
//      独立的 SoA 区间 [SimStart..SimStart+SimBodyCount), island 间零交集。
//   2. 同色 FPW4 blocks 不共享 body — 图着色算法保证, 同色内不同 block 写入的
//      BodyStateSoA 索引 (IndexA/IndexB) 互不重叠, 可安全并行。
//   3. ContactStore 写回 (StoreImpulses) — 每个 contact 属于唯一 island, 不同 island
//      的 StoreImpulses 写入 ContactStore 中互不重叠的 slot。
//   4. 颜色间依赖链 — 同一 island 的不同颜色通过 JobHandle chain 顺序执行,
//      保证 Gauss-Seidel 依赖正确性。
//   5. 全部 SoA 数据通过原始指针 (long*, int*, byte*) 访问, 标记
//      [NativeDisableUnsafePtrRestriction] 跳过 Unity 容器安全检查。
//      不使用 NativeArray/NativeList 作为 Job 直接字段 (避免误触发安全限制)。
// ═══════════════════════════════════════════════════════════════════════════════

using CustomECS;
using Unity.Burst;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Jobs;
using Unity.Mathematics;

namespace CustomECS.Physics
{
    // ╔═══════════════════════════════════════════════════════════════════════╗
    // ║ IslandBatchSolverJob — 全 island fused 批处理                        ║
    // ║ 计划: eliminate_preparehandle_complete_4ca675ee.plan.md §1           ║
    // ║ 功能: 每 worker 处理一个 island, 内联执行完整 TGS 循环              ║
    // ║       (IntVel → WarmStart → SolveBiased → IntPos → SolveUnbiased   ║
    // ║        → Restitution → Store) 无 Job 调度开销                       ║
    // ║ 调度: Schedule(awakeIslandCount, 1, prepareHandle) —               ║
    // ║       每个 island 独立 worker, 实现 #05→#06-#08 零 Complete 链式    ║
    // ╚═══════════════════════════════════════════════════════════════════════╝

    /// <summary>
    /// [BurstCompile] 统一 island fused solver。每个 Execute(index) 对一个 awake island
    /// 内联执行完整 TGS 子步循环, index 直接对应 SolveDataArray 中的 awake island 索引。
    /// <para>Inter-island 并行: 不同 island 无共享数据 (BodyStateSoA island-segmented)。</para>
    /// <para>batchSize = 1: 每个 island 独立分配 worker, 避免大岛阻塞 batch。</para>
    /// <para>链式依赖: prepareHandle → storeHandle, 消除 prepareHandle.Complete()。</para>
    /// <para>调用者: SolverPipeline.ScheduleAllIslandSolver。</para>
    /// </summary>
    [BurstCompile]
    public unsafe struct IslandBatchSolverJob : IJobParallelFor
    {
        /// <summary>Awake island 总数 (bounds guard)。</summary>
        public int AwakeIslandCount;

        // ═════════ Per-Island SolveData (RO) ═════════

        /// <summary>全量 island solve data 数组。</summary>
        [NativeDisableUnsafePtrRestriction] public IslandSolveData* SolveDataArray;

        // ═════════ SoA Body 数据 (R/W: BodyStateSoA; RO: BodySimSoA) ═════════

        /// <summary>全局 BodyStateSoA 视图 (各 island 分段写入非重叠区域)。</summary>
        [NativeDisableUnsafePtrRestriction] public BodyStateSoA BodyStates;

        /// <summary>全局 BodySimSoA 视图 (只读)。</summary>
        [NativeDisableUnsafePtrRestriction] public BodySimSoA BodySims;

        // ═════════ 映射与 Store ═════════

        /// <summary>EntityIndex → SimIndex 映射表 (RO)。</summary>
        [NativeDisableUnsafePtrRestriction] public int* EntityToSim;

        /// <summary>ContactStore 指针 (RO for Prepare/Solve, W for StoreImpulses)。</summary>
        [NativeDisableUnsafePtrRestriction] public ContactStore* Contacts;

        /// <summary>
        /// BodyCold 侧表指针 (IndexMapped)。供关节 Prepare/Solve 读取 LocalCenter。
        /// <para>功能: impl-m05 — <see cref="JointSolverFunc"/> 世界锚点与质心力矩臂。</para>
        /// </summary>
        [NativeDisableUnsafePtrRestriction] public SideStoreBlock* BodyCold;

        /// <summary>
        /// 关节存储指针 (七池 + GlobalJointBlock)。
        /// <para>功能: impl-m05 — 关节 WarmStart/Solve 访问 per-type SoA。</para>
        /// </summary>
        [NativeDisableUnsafePtrRestriction] public JointStore* JointStore;

        /// <summary>
        /// per-body 质量版本计数 (与 PhysicsWorld.BodyMassRevisions 同源)。
        /// <para>功能: impl-m05 — 关节 Prepare 脏检查与冲量缓存失效。</para>
        /// </summary>
        [NativeDisableUnsafePtrRestriction] public ushort* BodyMassRevisions;

        /// <summary>
        /// <see cref="BodyMassRevisions"/> 可安全索引的实体上界。
        /// </summary>
        public int BodyMassRevisionCapacity;

        /// <summary>
        /// ECS EntityStore 指针 (与 PhysicsWorld 同源)。
        /// <para>功能: 关节求解在 EntityToSim 为哨兵时从 Chunk 读取 PhysTransform, 修正 static/未 Gather 端几何。</para>
        /// </summary>
        [NativeDisableUnsafePtrRestriction] public EntityStore* EntityStore;

        /// <summary>
        /// ECS Archetype 表基址 (与 PhysicsWorld.ArchetypesPtr 同源)。
        /// <para>功能: 与 <see cref="EntityStore"/> 配合解析 PhysTransform 列在 Chunk 内的偏移。</para>
        /// </summary>
        [NativeDisableUnsafePtrRestriction] public Archetype* Archetypes;

        public int TransformBitIndex;
        public bool EnableStageBSimd;

        // ═════════ 物理参数 ═════════

        /// <summary>子步数。</summary>
        public int SubStepCount;

        /// <summary>是否启用暖启动。</summary>
        public bool EnableWarmStarting;

        /// <summary>子步时间 h (Q31.32)。</summary>
        public long HRaw;

        /// <summary>子步逆时间 1/h (Q31.32)。</summary>
        public long InvHRaw;

        /// <summary>世界重力 X (Q31.32)。</summary>
        public long GravityRawX;

        /// <summary>世界重力 Y (Q31.32)。</summary>
        public long GravityRawY;

        /// <summary>最大线速度 (Q31.32)。</summary>
        public long MaxLinVelRaw;

        /// <summary>最大线速度平方 (Q31.32)。</summary>
        public long MaxLinVelSqRaw;

        /// <summary>最大角速度 (Q31.32)。</summary>
        public long MaxAngVelRaw;

        /// <summary>最大角速度平方 (Q31.32)。</summary>
        public long MaxAngVelSqRaw;

        public long DiagnosticMaxVelocityAbsRaw;
        public long DiagnosticMaxAngularVelocityAbsRaw;
        public long DiagnosticMaxDeltaPositionAbsRaw;

        [NativeDisableUnsafePtrRestriction] public BodyStateDiagnosticBuffer* StateDiagnostics;

        /// <summary>Contact softness (dynamic-dynamic)。</summary>
        public Softness ContactSoftness;

        /// <summary>Contact softness (dynamic-static, 更高频率)。</summary>
        public Softness StaticSoftness;

        /// <summary>关节约束软约束参数 (由 PhysicsSettings.JointHertz / JointDampingRatio 计算)。
        /// <para>功能: M05 JointSolve — 关节限制、刚性线性/角度约束的 Baumgarte 稳定化参数。</para></summary>
        public Softness JointSoftness;

        /// <summary>接触推出速度上限 (Q31.32)。</summary>
        public long PushOutVelocityRaw;

        /// <summary>弹性恢复速度阈值 (Q31.32)。</summary>
        public long RestitutionThresholdRaw;

        /// <summary>全局 body 总数 (bounds check)。</summary>
        public int TotalBodyCount;

        /// <summary>
        /// 对单个 island 执行完整内联 TGS 循环。
        /// <para>index 直接对应 SolveDataArray 中的 awake island 索引 (无间接映射)。</para>
        /// <para>SimBodyCount == 0 或 GraphPtr == 0 的 island 自然跳过。</para>
        /// </summary>
        public void Execute(int index)
        {
            if (index >= AwakeIslandCount) return;

            FP h = FP.FromRaw(HRaw);
            FP invH = FP.FromRaw(InvHRaw);
            FP pushOutVel = FP.FromRaw(PushOutVelocityRaw);
            FP restitutionThreshold = FP.FromRaw(RestitutionThresholdRaw);

            int islandIdx = index;
            ref IslandSolveData solveData = ref SolveDataArray[islandIdx];

            int simStart = solveData.SimStartIndex;
            int simCount = solveData.SimBodyCount;
            if (simCount == 0) return;
            if (solveData.GraphPtr == 0) return;

            IslandConstraintGraph* graph = (IslandConstraintGraph*)solveData.GraphPtr;

            var ctx = new ContactSolverContext
            {
                BodyStates = BodyStates,
                BodySims = BodySims,
                EntityToSim = EntityToSim,
                Graph = graph,
                Contacts = Contacts,
                InvH = invH,
                H = h,
                ContactSoftness = ContactSoftness,
                StaticSoftness = StaticSoftness,
                JointSoftness = JointSoftness,
                PushOutVelocity = pushOutVel,
                RestitutionThreshold = restitutionThreshold,
                SimStartIndex = simStart,
                SimBodyCount = simCount,
                BodyCount = TotalBodyCount,
                ActiveColorCount = graph->ActiveColorCount,
                EnableWarmStarting = EnableWarmStarting,
                BodyCold = BodyCold,
                JointStore = JointStore,
                BodyMassRevisions = BodyMassRevisions,
                BodyMassRevisionCapacity = BodyMassRevisionCapacity,
                EntityStore = EntityStore,
                Archetypes = Archetypes,
                TransformBitIndex = TransformBitIndex,
            };

            RecordIslandStateDiagnostics(BodyStateDiagnosticRecorder.StageSolverStart, -1, simStart, simCount, islandIdx);
            SolveIslandInline(ref ctx, simStart, simCount, graph, islandIdx);
        }

        /// <summary>
        /// 对单个颜色桶内全部 <see cref="GraphColor.JointWorkItems"/> 执行关节暖启动。
        /// <para>功能: impl-m05 — 将上帧累积冲量回放为线/角速度修正 (Distance 有效)。</para>
        /// </summary>
        /// <param name="colorIndex">颜色下标 [0..ActiveColorCount) 或 <see cref="IslandConstraintGraph.OverflowIndex"/></param>
        /// <param name="graph">本岛约束图指针</param>
        /// <param name="ctx">求解上下文 (需 <see cref="ContactSolverContext.JointStore"/>)</param>
        /// <param name="warmScale">热身乘子 (关闭暖启动时为 0)</param>
        /// <summary>
        /// 单色标量关节暖启动 (仅用于 Overflow 色, 正式颜色走 FPW4 路径)。
        /// <para>功能: impl-m05 — Overflow 色无 body 互斥保证, 必须串行逐条执行。</para>
        /// </summary>
        /// <param name="colorIndex">颜色下标</param>
        /// <param name="graph">本岛约束图指针</param>
        /// <param name="ctx">求解上下文 (需 <see cref="ContactSolverContext.JointStore"/>)</param>
        /// <param name="warmScale">热身乘子 (关闭暖启动时为 0)</param>
        private void JointWarmStartOneColorScalar(int colorIndex, IslandConstraintGraph* graph,
            ref ContactSolverContext ctx, FP warmScale)
        {
            if (ctx.JointStore == null) return;
            NativeList<JointWorkItem> list = graph->Colors[colorIndex].JointWorkItems;
            if (!list.IsCreated || list.Length == 0) return;
            JointWorkItem* p = (JointWorkItem*)list.GetUnsafePtr();
            for (int i = 0; i < list.Length; i++)
                JointSolverFunc.WarmStartJointItem(ref ctx, p[i], warmScale);
        }

        /// <summary>
        /// 遍历正式颜色 (FPW4 SIMD) 与溢出桶 (scalar), 完成全颜色关节暖启动。
        /// <para>功能: impl-m05 Stage A — 小岛 TGS 首子步在接触 WarmStart 之后调用。</para>
        /// <para>正式颜色使用 <see cref="JointConstraintFPW4"/> 打包路径 (<see cref="JointWarmStartSIMD.WarmStartJointFPW4"/>)。</para>
        /// <para>Overflow 色使用标量 <see cref="JointSolverFunc.WarmStartJointItem"/> 串行路径。</para>
        /// </summary>
        /// <param name="graph">本岛约束图指针</param>
        /// <param name="ctx">求解上下文</param>
        private void JointWarmStartAllColors(IslandConstraintGraph* graph, ref ContactSolverContext ctx)
        {
            if (ctx.JointStore == null) return;

            for (int c = 0; c < graph->ActiveColorCount; c++)
            {
                ref GraphColor col = ref graph->Colors[c];
                if (!col.JointConstraints.IsCreated) continue;
                int blockCount = col.JointConstraints.Length;
                if (blockCount == 0) continue;
                var blocks = (JointConstraintFPW4*)col.JointConstraints.GetUnsafePtr();
                for (int b = 0; b < blockCount; b++)
                    JointWarmStartSIMD.WarmStartJointFPW4(ref ctx.BodyStates, ref blocks[b]);
            }

            JointWarmStartOneColorScalar(IslandConstraintGraph.OverflowIndex, graph, ref ctx, FP.One);
        }

        /// <summary>
        /// 对单个颜色桶内全部关节执行一次有偏或无偏求解迭代。
        /// <para>功能: impl-m05 — Gauss-Seidel 与同色接触交错, 保证着色无写冲突。</para>
        /// <para>Stage B: 当 <see cref="JointSolveSIMD.EnableStageBSimd"/> 为 true 时,
        /// 使用 per-type 分段 FPW4 路径; 否则退回 Stage A 标量逐条遍历。</para>
        /// </summary>
        /// <param name="colorIndex">颜色下标</param>
        /// <param name="graph">本岛约束图指针</param>
        /// <param name="ctx">求解上下文</param>
        /// <param name="useBias">true = 位置校正 (SolveBiased), false = 纯速度 (SolveUnbiased)</param>
        private void JointSolveOneColor(int colorIndex, IslandConstraintGraph* graph,
            ref ContactSolverContext ctx, bool useBias)
        {
            if (ctx.JointStore == null) return;

            if (EnableStageBSimd)
            {
                if (colorIndex == IslandConstraintGraph.OverflowIndex)
                    JointSolveSIMD.SolveOverflowPerType(graph, ref ctx, useBias);
                else
                    JointSolveSIMD.SolveOneColorPerType(colorIndex, graph, ref ctx, useBias);
                return;
            }

            NativeList<JointWorkItem> list = graph->Colors[colorIndex].JointWorkItems;
            if (!list.IsCreated || list.Length == 0) return;
            JointWorkItem* p = (JointWorkItem*)list.GetUnsafePtr();
            for (int i = 0; i < list.Length; i++)
                JointSolverFunc.SolveJointItem(ref ctx, p[i], useBias);
        }

        /// <summary>
        /// 对单个小岛执行完整 TGS 内联求解 (IntVel → WarmStart → SolveBiased → IntPos → SolveUnbiased → Restitution → Store)。
        /// <para>功能: fused path 核心逻辑, 所有阶段串行执行, 零 Job 调度。</para>
        /// </summary>
        private void SolveIslandInline(ref ContactSolverContext ctx, int simStart, int simCount,
            IslandConstraintGraph* graph, int islandIndex)
        {
            for (int sub = 0; sub < SubStepCount; sub++)
            {
                // Step 1: IntegrateVelocities (inline loop)
                IntegrateVelocitiesInline(simStart, simCount);
                RecordIslandStateDiagnostics(
                    BodyStateDiagnosticRecorder.StageAfterIntegrateVelocities,
                    sub,
                    simStart,
                    simCount,
                    islandIndex);

                // Step 2: WarmStart (仅首子步)
                if (sub == 0 && EnableWarmStarting)
                {
                    for (int c = 0; c < graph->ActiveColorCount; c++)
                    {
                        ref GraphColor color = ref graph->Colors[c];
                        int fpw4Count = color.ContactConstraints.Length;
                        var constraints = (ContactConstraintFPW4*)color.ContactConstraints.GetUnsafePtr();
                        for (int block = 0; block < fpw4Count; block++)
                            ContactSolverFunc.WarmStartContactFPW4(in ctx, ref constraints[block]);
                    }
                    // Overflow WarmStart
                    ref GraphColor ovf = ref graph->Colors[IslandConstraintGraph.OverflowIndex];
                    int ovfCount = ovf.OverflowConstraints.Length;
                    var ovfArr = (ContactConstraint*)ovf.OverflowConstraints.GetUnsafePtr();
                    for (int oi = 0; oi < ovfCount; oi++)
                        ContactSolverFunc.WarmStartContactScalar(in ctx, ref ovfArr[oi]);

                    JointWarmStartAllColors(graph, ref ctx);
                }
                RecordIslandStateDiagnostics(
                    BodyStateDiagnosticRecorder.StageAfterWarmStart,
                    sub,
                    simStart,
                    simCount,
                    islandIndex);

                // Step 3: SolveBiased (per-color)
                for (int c = 0; c < graph->ActiveColorCount; c++)
                {
                    ref GraphColor color = ref graph->Colors[c];
                    int fpw4Count = color.ContactConstraints.Length;
                    var constraints = (ContactConstraintFPW4*)color.ContactConstraints.GetUnsafePtr();
                    for (int block = 0; block < fpw4Count; block++)
                        ContactSolverFunc.SolveContactFPW4(in ctx, ref constraints[block], true);
                    JointSolveOneColor(c, graph, ref ctx, true);
                }
                {
                    ref GraphColor ovf = ref graph->Colors[IslandConstraintGraph.OverflowIndex];
                    int ovfCount = ovf.OverflowConstraints.Length;
                    var ovfArr = (ContactConstraint*)ovf.OverflowConstraints.GetUnsafePtr();
                    for (int oi = 0; oi < ovfCount; oi++)
                        ContactSolverFunc.SolveContactScalar(in ctx, ref ovfArr[oi], true);
                    JointSolveOneColor(IslandConstraintGraph.OverflowIndex, graph, ref ctx, true);
                }
                RecordIslandStateDiagnostics(
                    BodyStateDiagnosticRecorder.StageAfterSolveBiased,
                    sub,
                    simStart,
                    simCount,
                    islandIndex);

                // Step 4: IntegratePositions (inline loop)
                IntegratePositionsInline(simStart, simCount);
                RecordIslandStateDiagnostics(
                    BodyStateDiagnosticRecorder.StageAfterIntegratePositions,
                    sub,
                    simStart,
                    simCount,
                    islandIndex);

                // Step 5: SolveUnbiased (per-color)
                for (int c = 0; c < graph->ActiveColorCount; c++)
                {
                    ref GraphColor color = ref graph->Colors[c];
                    int fpw4Count = color.ContactConstraints.Length;
                    var constraints = (ContactConstraintFPW4*)color.ContactConstraints.GetUnsafePtr();
                    for (int block = 0; block < fpw4Count; block++)
                        ContactSolverFunc.SolveContactFPW4(in ctx, ref constraints[block], false);
                    JointSolveOneColor(c, graph, ref ctx, false);
                }
                {
                    ref GraphColor ovf = ref graph->Colors[IslandConstraintGraph.OverflowIndex];
                    int ovfCount = ovf.OverflowConstraints.Length;
                    var ovfArr = (ContactConstraint*)ovf.OverflowConstraints.GetUnsafePtr();
                    for (int oi = 0; oi < ovfCount; oi++)
                        ContactSolverFunc.SolveContactScalar(in ctx, ref ovfArr[oi], false);
                    JointSolveOneColor(IslandConstraintGraph.OverflowIndex, graph, ref ctx, false);
                }
                RecordIslandStateDiagnostics(
                    BodyStateDiagnosticRecorder.StageAfterSolveUnbiased,
                    sub,
                    simStart,
                    simCount,
                    islandIndex);
            }

            // Restitution (per-color, 子步后一次)
            for (int c = 0; c < graph->ActiveColorCount; c++)
            {
                ref GraphColor color = ref graph->Colors[c];
                int fpw4Count = color.ContactConstraints.Length;
                var constraints = (ContactConstraintFPW4*)color.ContactConstraints.GetUnsafePtr();
                for (int block = 0; block < fpw4Count; block++)
                    ContactSolverFunc.ApplyRestitutionFPW4(in ctx, ref constraints[block]);
            }
            {
                ref GraphColor ovf = ref graph->Colors[IslandConstraintGraph.OverflowIndex];
                int ovfCount = ovf.OverflowConstraints.Length;
                var ovfArr = (ContactConstraint*)ovf.OverflowConstraints.GetUnsafePtr();
                for (int oi = 0; oi < ovfCount; oi++)
                    ContactSolverFunc.ApplyRestitutionScalar(in ctx, ref ovfArr[oi]);
            }
            RecordIslandStateDiagnostics(
                BodyStateDiagnosticRecorder.StageAfterRestitution,
                SubStepCount,
                simStart,
                simCount,
                islandIndex);

            // StoreImpulses (per-color)
            for (int c = 0; c < graph->ActiveColorCount; c++)
            {
                ref GraphColor color = ref graph->Colors[c];
                int fpw4Count = color.ContactConstraints.Length;
                int colorContactCount = color.ContactIndices.Length;
                var constraints = (ContactConstraintFPW4*)color.ContactConstraints.GetUnsafePtr();
                var contactIds = (int*)color.ContactIndices.GetUnsafeReadOnlyPtr();
                for (int block = 0; block < fpw4Count; block++)
                {
                    int baseIdx = block * 4;
                    int* laneIds = stackalloc int[4];
                    laneIds[0] = contactIds[baseIdx];
                    laneIds[1] = baseIdx + 1 < colorContactCount ? contactIds[baseIdx + 1] : -1;
                    laneIds[2] = baseIdx + 2 < colorContactCount ? contactIds[baseIdx + 2] : -1;
                    laneIds[3] = baseIdx + 3 < colorContactCount ? contactIds[baseIdx + 3] : -1;
                    ContactSolverFunc.StoreImpulsesFPW4(in ctx, in constraints[block], laneIds);
                }
            }
            {
                ref GraphColor ovf = ref graph->Colors[IslandConstraintGraph.OverflowIndex];
                int ovfCount = ovf.OverflowConstraints.Length;
                var ovfArr = (ContactConstraint*)ovf.OverflowConstraints.GetUnsafePtr();
                var ovfIds = (int*)ovf.ContactIndices.GetUnsafeReadOnlyPtr();
                for (int oi = 0; oi < ovfCount; oi++)
                    ContactSolverFunc.StoreImpulsesScalar(in ctx, in ovfArr[oi], ovfIds[oi]);
            }
        }

        private void RecordIslandStateDiagnostics(
            int stage,
            int subStep,
            int simStart,
            int simCount,
            int islandIndex)
        {
            if (StateDiagnostics == null)
                return;

            for (int i = 0; i < simCount; i++)
            {
                int simIndex = simStart + i;
                BodyStateDiagnosticRecorder.RecordIfSuspicious(
                    StateDiagnostics,
                    stage,
                    subStep,
                    islandIndex,
                    i,
                    BodySims.SimToEntity[simIndex],
                    simIndex,
                    BodyStates,
                    BodySims,
                    DiagnosticMaxVelocityAbsRaw,
                    DiagnosticMaxAngularVelocityAbsRaw,
                    DiagnosticMaxDeltaPositionAbsRaw);
            }
        }

        /// <summary>
        /// 内联速度积分 (复制 IntegrateVelocitiesJob.Execute 逻辑, 避免 Job 调度)。
        /// <para>功能: fused path Step 1 — Force/Gravity → Padé 阻尼 → 速度钳制。</para>
        /// </summary>
        private void IntegrateVelocitiesInline(int simStart, int simCount)
        {
            FP h = FP.FromRaw(HRaw);
            FP one = FP.One;
            FP maxLinVelSq = FP.FromRaw(MaxLinVelSqRaw);
            FP maxAngVelSq = FP.FromRaw(MaxAngVelSqRaw);
            FP maxLinVel = FP.FromRaw(MaxLinVelRaw);
            FP maxAngVel = FP.FromRaw(MaxAngVelRaw);
            FP gravX = FP.FromRaw(GravityRawX);
            FP gravY = FP.FromRaw(GravityRawY);

            long* velX   = BodyStates.VelocityX + simStart;
            long* velY   = BodyStates.VelocityY + simStart;
            long* angVel = BodyStates.AngularVelocity + simStart;
            long* invMass    = BodySims.InvMass + simStart;
            long* invInertia = BodySims.InvInertia + simStart;
            long* linDamp    = BodySims.LinDamping + simStart;
            long* angDamp    = BodySims.AngDamping + simStart;
            long* gScale     = BodySims.GravityScale + simStart;
            long* forceX     = BodySims.ForceX + simStart;
            long* forceY     = BodySims.ForceY + simStart;
            long* torque     = BodySims.Torque + simStart;
            byte* flags      = BodySims.Flags + simStart;
            byte* capped     = BodySims.IsSpeedCapped + simStart;

            for (int i = 0; i < simCount; i++)
            {
                FP linDampCoeff = one / (one + h * FP.FromRaw(linDamp[i]));
                FP angDampCoeff = one / (one + h * FP.FromRaw(angDamp[i]));

                FP im = FP.FromRaw(invMass[i]);
                FP gs = FP.FromRaw(gScale[i]);
                FP dvx = h * (im * FP.FromRaw(forceX[i]) + gs * gravX);
                FP dvy = h * (im * FP.FromRaw(forceY[i]) + gs * gravY);

                FP ii = FP.FromRaw(invInertia[i]);
                FP dw = h * ii * FP.FromRaw(torque[i]);

                FP vx = dvx + linDampCoeff * FP.FromRaw(velX[i]);
                FP vy = dvy + linDampCoeff * FP.FromRaw(velY[i]);
                FP w  = dw  + angDampCoeff * FP.FromRaw(angVel[i]);

                byte cap = 0;

                FP speedSq = vx * vx + vy * vy;
                if (speedSq > maxLinVelSq)
                {
                    FP ratio = maxLinVel / FP.Sqrt(speedSq);
                    vx *= ratio;
                    vy *= ratio;
                    cap = 1;
                }

                FP wSq = w * w;
                bool allowFastRot = (flags[i] & (byte)PhysBodyFlags.AllowFastRotation) != 0;
                if (wSq > maxAngVelSq && !allowFastRot)
                {
                    w *= maxAngVel / FP.Abs(w);
                    cap = 1;
                }

                velX[i]   = vx.RawValue;
                velY[i]   = vy.RawValue;
                angVel[i] = w.RawValue;
                capped[i] |= cap;
            }
        }

        /// <summary>
        /// 内联位置积分 (复制 IntegratePositionsJob.Execute 逻辑, 避免 Job 调度)。
        /// <para>功能: fused path Step 4 — velocity × h → delta position/rotation。</para>
        /// </summary>
        /// <summary>
        /// 内联位置积分 (与 IntegratePositionsJob.Execute 完全一致的语义)。
        /// <para>功能: fused path Step 4 — velocity × h → delta position; FMath.IntegrateRotation (含归一化)。</para>
        /// </summary>
        private void IntegratePositionsInline(int simStart, int simCount)
        {
            FP h = FP.FromRaw(HRaw);

            long* dpX = BodyStates.DeltaPositionX + simStart;
            long* dpY = BodyStates.DeltaPositionY + simStart;
            long* drC = BodyStates.DeltaRotationC + simStart;
            long* drS = BodyStates.DeltaRotationS + simStart;
            long* velX = BodyStates.VelocityX + simStart;
            long* velY = BodyStates.VelocityY + simStart;
            long* angVel = BodyStates.AngularVelocity + simStart;

            for (int i = 0; i < simCount; i++)
            {
                FP vx = FP.FromRaw(velX[i]);
                FP vy = FP.FromRaw(velY[i]);
                FP w  = FP.FromRaw(angVel[i]);

                dpX[i] += (vx * h).RawValue;
                dpY[i] += (vy * h).RawValue;

                FP dAngle = w * h;
                Rot currentDeltaRot = new Rot(FP.FromRaw(drC[i]), FP.FromRaw(drS[i]));
                Rot newDeltaRot = FMath.IntegrateRotation(currentDeltaRot, dAngle);
                drC[i] = newDeltaRot.C.RawValue;
                drS[i] = newDeltaRot.S.RawValue;
            }
        }
    }

    // ╔═══════════════════════════════════════════════════════════════════════╗
    // ║ JointWarmStartParallelJob — 单色关节并行暖启动 (impl-m05)          ║
    // ║ 功能: IJobParallelFor 遍历该色 JointWorkItems; 着色保证无 body 冲突 ║
    // ╚═══════════════════════════════════════════════════════════════════════╝

    /// <summary>
    /// [BurstCompile] 对单个颜色桶内关节工作项并行执行暖启动。
    /// <para>功能: 大岛 TGS 链 — 紧随同色接触 WarmStart 之后调度。</para>
    /// </summary>
    [BurstCompile]
    public unsafe struct JointWarmStartParallelJob : IJobParallelFor
    {
        /// <summary>求解上下文副本 (含 JointStore/BodyCold 指针)。</summary>
        [NativeDisableUnsafePtrRestriction] public ContactSolverContext Ctx;

        /// <summary>关节工作项数组指针 (来自 NativeList&lt;JointWorkItem&gt;)。</summary>
        [NativeDisableUnsafePtrRestriction] public JointWorkItem* Items;

        /// <summary>工作项数量。</summary>
        public int Count;

        /// <summary>暖启动乘子原始 Q31.32 (0 或 1)。</summary>
        public long WarmStartScaleRaw;

        /// <summary>
        /// 对第 <paramref name="index"/> 个关节施加缓存冲量。
        /// <para>功能: 并行路径入口 — 委托 <see cref="JointSolverFunc.WarmStartJointItem"/>。</para>
        /// </summary>
        /// <param name="index">工作项下标 [0, Count)</param>
        public void Execute(int index)
        {
            if ((uint)index >= (uint)Count) return;
            JointSolverFunc.WarmStartJointItem(ref Ctx, Items[index], FP.FromRaw(WarmStartScaleRaw));
        }
    }

    // ╔═══════════════════════════════════════════════════════════════════════╗
    // ║ JointWarmStartFPW4Job — 单色关节 SIMD 暖启动 (impl-m05 Stage A)     ║
    // ║ 计划: joint_warmstart_fpw4_simd_03303839.plan.md                    ║
    // ║ 功能: IJobParallelFor over JointConstraintFPW4 blocks; 图着色保证    ║
    // ║       同色 body 不冲突; Overflow 色不使用本 Job                      ║
    // ╚═══════════════════════════════════════════════════════════════════════╝

    /// <summary>
    /// [BurstCompile] 大岛 per-color 关节 SIMD WarmStart。IJobParallelFor over <see cref="JointConstraintFPW4"/> blocks。
    /// <para>图着色保证同色 blocks 不共享 body, 并行安全。</para>
    /// <para>仅用于正式颜色 (0-10); Overflow 色保持 scalar <see cref="JointWarmStartParallelJob"/>。</para>
    /// </summary>
    [BurstCompile]
    public unsafe struct JointWarmStartFPW4Job : IJobParallelFor
    {
        /// <summary>Body 状态 SoA (速度读写目标)。</summary>
        public BodyStateSoA BodyStates;

        /// <summary>当前颜色的 JointConstraintFPW4 数组指针。</summary>
        [NativeDisableUnsafePtrRestriction] public JointConstraintFPW4* Constraints;

        /// <summary>
        /// 对单个 FPW4 block 执行统一关节 WarmStart。
        /// <para>功能: 施加预计算冲量到 4 对 body 速度 (Gather → Apply → Scatter)。</para>
        /// </summary>
        /// <param name="blockIndex">block 下标 [0, Length)</param>
        public void Execute(int blockIndex)
        {
            JointWarmStartSIMD.WarmStartJointFPW4(ref BodyStates, ref Constraints[blockIndex]);
        }
    }

    /// <summary>
    /// [BurstCompile] 对单个颜色桶内关节工作项并行执行一次求解迭代。
    /// <para>功能: 大岛 TGS — SolveBiased / SolveUnbiased 阶段与接触交错。</para>
    /// </summary>
    [BurstCompile]
    public unsafe struct JointSolveParallelJob : IJobParallelFor
    {
        /// <summary>求解上下文副本。</summary>
        [NativeDisableUnsafePtrRestriction] public ContactSolverContext Ctx;

        /// <summary>关节工作项数组指针。</summary>
        [NativeDisableUnsafePtrRestriction] public JointWorkItem* Items;

        /// <summary>工作项数量。</summary>
        public int Count;

        /// <summary>true = 有偏 (位置校正), false = 无偏。</summary>
        public bool UseBias;

        /// <summary>
        /// 对第 <paramref name="index"/> 个关节执行一次迭代。
        /// <para>功能: 并行路径入口 — 委托 <see cref="JointSolverFunc.SolveJointItem"/>。</para>
        /// </summary>
        /// <param name="index">工作项下标</param>
        public void Execute(int index)
        {
            if ((uint)index >= (uint)Count) return;
            JointSolverFunc.SolveJointItem(ref Ctx, Items[index], UseBias);
        }
    }

    // ╔═══════════════════════════════════════════════════════════════════════╗
    // ║ WarmStartColorJob — 大岛 per-color SIMD 暖启动                      ║
    // ║ 计划: tgs_parallel_solver_7f4f00fd.plan.md §3                       ║
    // ║ 功能: 对单个颜色中的 FPW4 blocks 并行执行 WarmStart                  ║
    // ╚═══════════════════════════════════════════════════════════════════════╝

    /// <summary>
    /// [BurstCompile] 大岛 per-color WarmStart。IJobParallelFor over FPW4 blocks。
    /// <para>图着色保证同色 blocks 不共享 body, 并行安全。</para>
    /// <para>调用者: SolverPipeline.ScheduleLargeIslandSolver (per-color chain)。</para>
    /// </summary>
    [BurstCompile]
    public unsafe struct WarmStartColorJob : IJobParallelFor
    {
        /// <summary>约束求解器上下文 (per-island, by-value copy)。</summary>
        [NativeDisableUnsafePtrRestriction] public ContactSolverContext Ctx;

        /// <summary>当前颜色的 FPW4 约束数组。</summary>
        [NativeDisableUnsafePtrRestriction] public ContactConstraintFPW4* Constraints;

        /// <summary>
        /// 对单个 FPW4 block 执行 WarmStart。
        /// <para>功能: 施加上帧缓存冲量到 4 个 contact 涉及的 body 速度。</para>
        /// </summary>
        public void Execute(int blockIndex)
        {
            ContactSolverFunc.WarmStartContactFPW4(in Ctx, ref Constraints[blockIndex]);
        }
    }

    // ╔═══════════════════════════════════════════════════════════════════════╗
    // ║ SolveColorJob — 大岛 per-color SIMD 约束求解                        ║
    // ║ 计划: tgs_parallel_solver_7f4f00fd.plan.md §3                       ║
    // ║ 功能: 对单个颜色中的 FPW4 blocks 并行执行 SolveBiased/Unbiased      ║
    // ╚═══════════════════════════════════════════════════════════════════════╝

    /// <summary>
    /// [BurstCompile] 大岛 per-color constraint solve。IJobParallelFor over FPW4 blocks。
    /// <para>图着色保证同色 blocks 不共享 body, 并行安全。</para>
    /// <para>UseBias=true → SolveBiased (位置校正); UseBias=false → SolveUnbiased (纯速度)。</para>
    /// </summary>
    [BurstCompile]
    public unsafe struct SolveColorJob : IJobParallelFor
    {
        /// <summary>约束求解器上下文 (per-island, by-value copy)。</summary>
        [NativeDisableUnsafePtrRestriction] public ContactSolverContext Ctx;

        /// <summary>当前颜色的 FPW4 约束数组。</summary>
        [NativeDisableUnsafePtrRestriction] public ContactConstraintFPW4* Constraints;

        /// <summary>是否使用偏置 (true = SolveBiased, false = SolveUnbiased)。</summary>
        public bool UseBias;

        /// <summary>
        /// 对单个 FPW4 block 执行约束求解。
        /// <para>功能: TGS 核心 — 法向/切向冲量投影, Gauss-Seidel 迭代。</para>
        /// </summary>
        public void Execute(int blockIndex)
        {
            ContactSolverFunc.SolveContactFPW4(in Ctx, ref Constraints[blockIndex], UseBias);
        }
    }

    // ╔═══════════════════════════════════════════════════════════════════════╗
    // ║ RestitutionColorJob — 大岛 per-color SIMD 弹性恢复                  ║
    // ║ 计划: tgs_parallel_solver_7f4f00fd.plan.md §3                       ║
    // ║ 功能: 对单个颜色中的 FPW4 blocks 并行执行 Restitution               ║
    // ╚═══════════════════════════════════════════════════════════════════════╝

    /// <summary>
    /// [BurstCompile] 大岛 per-color restitution。IJobParallelFor over FPW4 blocks。
    /// <para>图着色保证同色 blocks 不共享 body, 并行安全。</para>
    /// </summary>
    [BurstCompile]
    public unsafe struct RestitutionColorJob : IJobParallelFor
    {
        /// <summary>约束求解器上下文 (per-island, by-value copy)。</summary>
        [NativeDisableUnsafePtrRestriction] public ContactSolverContext Ctx;

        /// <summary>当前颜色的 FPW4 约束数组。</summary>
        [NativeDisableUnsafePtrRestriction] public ContactConstraintFPW4* Constraints;

        /// <summary>
        /// 对单个 FPW4 block 执行弹性恢复。
        /// <para>功能: 子步完成后, 对 |relVel| > threshold 的 contact 施加恢复冲量。</para>
        /// </summary>
        public void Execute(int blockIndex)
        {
            ContactSolverFunc.ApplyRestitutionFPW4(in Ctx, ref Constraints[blockIndex]);
        }
    }

    // ╔═══════════════════════════════════════════════════════════════════════╗
    // ║ StoreColorJob — 大岛 per-color SIMD 冲量存储                        ║
    // ║ 计划: tgs_parallel_solver_7f4f00fd.plan.md §3                       ║
    // ║ 功能: 对单个颜色中的 FPW4 blocks 并行执行 StoreImpulses             ║
    // ╚═══════════════════════════════════════════════════════════════════════╝

    /// <summary>
    /// [BurstCompile] 大岛 per-color store impulses。IJobParallelFor over FPW4 blocks。
    /// <para>每个 contact 属于唯一 island, island-level 写回无冲突。</para>
    /// </summary>
    [BurstCompile]
    public unsafe struct StoreColorJob : IJobParallelFor
    {
        /// <summary>约束求解器上下文 (per-island, by-value copy)。</summary>
        [NativeDisableUnsafePtrRestriction] public ContactSolverContext Ctx;

        /// <summary>当前颜色的 FPW4 约束数组。</summary>
        [NativeDisableUnsafePtrRestriction] public ContactConstraintFPW4* Constraints;

        /// <summary>当前颜色的 contact index 数组 (对应 ContactStore slot ID)。</summary>
        [NativeDisableUnsafePtrRestriction] public int* ContactIds;

        /// <summary>当前颜色中 contact 总数 (用于尾块 lane 填充判断)。</summary>
        public int ColorContactCount;

        /// <summary>
        /// 对单个 FPW4 block 执行冲量存储。
        /// <para>功能: 将求解后的法向/切向冲量写回 ContactStore (下帧 WarmStart 用)。</para>
        /// </summary>
        public void Execute(int blockIndex)
        {
            int baseIdx = blockIndex * 4;
            int* laneIds = stackalloc int[4];
            laneIds[0] = ContactIds[baseIdx];
            laneIds[1] = baseIdx + 1 < ColorContactCount ? ContactIds[baseIdx + 1] : -1;
            laneIds[2] = baseIdx + 2 < ColorContactCount ? ContactIds[baseIdx + 2] : -1;
            laneIds[3] = baseIdx + 3 < ColorContactCount ? ContactIds[baseIdx + 3] : -1;
            ContactSolverFunc.StoreImpulsesFPW4(in Ctx, in Constraints[blockIndex], laneIds);
        }
    }

    // ╔═══════════════════════════════════════════════════════════════════════╗
    // ║ Overflow Jobs — 大岛 overflow 标量串行 Job (IJob)                    ║
    // ║ 计划: tgs_parallel_solver_7f4f00fd.plan.md §6                       ║
    // ║ 功能: Overflow contacts 始终串行求解, 作为颜色链末端的 chained IJob  ║
    // ╚═══════════════════════════════════════════════════════════════════════╝

    /// <summary>
    /// [BurstCompile] Overflow WarmStart (标量, IJob)。
    /// <para>功能: 对溢出桶中的 ContactConstraint 逐个执行 WarmStart。</para>
    /// </summary>
    [BurstCompile]
    public unsafe struct WarmStartOverflowJob : IJob
    {
        /// <summary>约束求解器上下文。</summary>
        [NativeDisableUnsafePtrRestriction] public ContactSolverContext Ctx;

        /// <summary>溢出约束数组。</summary>
        [NativeDisableUnsafePtrRestriction] public ContactConstraint* Constraints;

        /// <summary>溢出约束数量。</summary>
        public int Count;

        /// <summary>
        /// 执行所有 overflow contacts 的 WarmStart。
        /// </summary>
        public void Execute()
        {
            for (int i = 0; i < Count; i++)
                ContactSolverFunc.WarmStartContactScalar(in Ctx, ref Constraints[i]);
        }
    }

    /// <summary>
    /// [BurstCompile] Overflow Solve (标量, IJob)。
    /// <para>功能: 对溢出桶中的 ContactConstraint 逐个执行 Solve。</para>
    /// </summary>
    [BurstCompile]
    public unsafe struct SolveOverflowJob : IJob
    {
        /// <summary>约束求解器上下文。</summary>
        [NativeDisableUnsafePtrRestriction] public ContactSolverContext Ctx;

        /// <summary>溢出约束数组。</summary>
        [NativeDisableUnsafePtrRestriction] public ContactConstraint* Constraints;

        /// <summary>溢出约束数量。</summary>
        public int Count;

        /// <summary>是否使用偏置。</summary>
        public bool UseBias;

        /// <summary>
        /// 执行所有 overflow contacts 的 Solve。
        /// </summary>
        public void Execute()
        {
            for (int i = 0; i < Count; i++)
                ContactSolverFunc.SolveContactScalar(in Ctx, ref Constraints[i], UseBias);
        }
    }

    /// <summary>
    /// [BurstCompile] Overflow Restitution (标量, IJob)。
    /// <para>功能: 对溢出桶中的 ContactConstraint 逐个执行 Restitution。</para>
    /// </summary>
    [BurstCompile]
    public unsafe struct RestitutionOverflowJob : IJob
    {
        /// <summary>约束求解器上下文。</summary>
        [NativeDisableUnsafePtrRestriction] public ContactSolverContext Ctx;

        /// <summary>溢出约束数组。</summary>
        [NativeDisableUnsafePtrRestriction] public ContactConstraint* Constraints;

        /// <summary>溢出约束数量。</summary>
        public int Count;

        /// <summary>
        /// 执行所有 overflow contacts 的 Restitution。
        /// </summary>
        public void Execute()
        {
            for (int i = 0; i < Count; i++)
                ContactSolverFunc.ApplyRestitutionScalar(in Ctx, ref Constraints[i]);
        }
    }

    /// <summary>
    /// [BurstCompile] Overflow StoreImpulses (标量, IJob)。
    /// <para>功能: 对溢出桶中的 ContactConstraint 逐个执行 StoreImpulses。</para>
    /// </summary>
    [BurstCompile]
    public unsafe struct StoreOverflowJob : IJob
    {
        /// <summary>约束求解器上下文。</summary>
        [NativeDisableUnsafePtrRestriction] public ContactSolverContext Ctx;

        /// <summary>溢出约束数组。</summary>
        [NativeDisableUnsafePtrRestriction] public ContactConstraint* Constraints;

        /// <summary>溢出约束 contact ID 数组。</summary>
        [NativeDisableUnsafePtrRestriction] public int* ContactIds;

        /// <summary>溢出约束数量。</summary>
        public int Count;

        /// <summary>
        /// 执行所有 overflow contacts 的 StoreImpulses。
        /// </summary>
        public void Execute()
        {
            for (int i = 0; i < Count; i++)
                ContactSolverFunc.StoreImpulsesScalar(in Ctx, in Constraints[i], ContactIds[i]);
        }
    }
}
