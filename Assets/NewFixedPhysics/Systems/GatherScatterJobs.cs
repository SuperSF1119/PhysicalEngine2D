// ═══════════════════════════════════════════════════════════════════════════════
// GatherScatterJobs.cs
// 计划归属: impl-m03b — M03B TGS 子步求解 + 图着色
// 计划文件: .cursor/plans/ecs_physics_full_v1_3c2cbe30.plan.md
// 对应文档: Docs/Modules/M03/GatherScatterJobs.md
// 功能概述: ECS Chunks ↔ Island-Segmented SoA 数据搬运 + 约束准备 Job 集:
//          Gather (TGS 前): ClearEntityToSim + IslandSort + GatherFromChainJob
//          ConstraintPrepare (IJob): per-island 图着色 + PreSolve + Prepare (gatherHandle→)
//          Scatter (TGS 后): FinalizeJob — delta→Transform + 速度回写 + Force 清零
//          所有 Job [BurstCompile], 零 GC。
//          调度链: Clear→Sort→GatherFromChain → ConstraintPrepareJob → IslandBatchSolverJob → Scatter
// ═══════════════════════════════════════════════════════════════════════════════

using System.Runtime.CompilerServices;
using CustomECS;
using Unity.Burst;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Jobs;

namespace CustomECS.Physics
{
    // ╔═══════════════════════════════════════════════════════════════════════╗
    // ║ ClearEntityToSimJob — Phase 0: 清零 EntityToSim 映射表 (并行)       ║
    // ║ 计划: impl-m03b — M03B Gather Phase 0                              ║
    // ║ 文档: Docs/Modules/M03/GatherScatterJobs.md §EntityToSim           ║
    // ║ 功能: Gather 前 memset EntityToSim[0..MaxEntityCount-1] = 0        ║
    // ║       (NullSimIndex), 防止已休眠/禁用/销毁/切换类型的 body 残留     ║
    // ║       过期 SimIndex, 导致 ConstraintPrepare 解析到错误 BodyState 槽 ║
    // ╚═══════════════════════════════════════════════════════════════════════╝

    /// <summary>
    /// [BurstCompile] IJob — 在 Gather Copy 之前将 EntityToSim 映射表全部清零为 NullSimIndex (0)。
    /// <para>文档要求: "初始化: Gather 前 memset 整表为 0 (NullSimIndex), Gather 时仅写有效 body 的映射。"</para>
    /// <para>必要性: 上帧被 gather 的 body 本帧可能休眠、禁用、销毁或从 Dynamic 切换为 Static,
    /// 若不清零, 其旧 SimIndex 残留在 EntityToSim 中, ConstraintPrepare 会把涉及这些 body 的
    /// contact 解析到过期 BodyState 槽 (可能已被其他 body 覆写), 而不是安全的哨兵 (NullSimIndex=0)。</para>
    /// <para>成本: memset 4B × MaxEntityCount, 典型 10K entities = 40KB, ~0.2μs (L1 热)。</para>
    /// <para>调度位置: Gather 调度链最前端, 在 CountJob 之前或与 CountJob 并行均可
    /// (两者无数据依赖), 但必须在 CopyJob 之前完成。</para>
    /// </summary>
    [BurstCompile]
    public unsafe struct ClearEntityToSimJob : IJob
    {
        /// <summary>EntityIndex → SimIndex 映射表 [MaxEntityCount]。
        /// <para>功能: 全部清零为 NullSimIndex (0), 确保未被本帧 Gather 的 entity 解析到哨兵。</para></summary>
        [NativeDisableUnsafePtrRestriction] public int* EntityToSim;

        /// <summary>映射表容量 (= EntityStore.MaxEntityCount)。</summary>
        public int MaxEntityCount;

        /// <summary>
        /// 将 EntityToSim 全表清零为 NullSimIndex (0)。
        /// <para>功能: Gather Phase 0 — 消除 stale SimIndex, 保证未 gather 的 entity 映射到哨兵 body。</para>
        /// </summary>
        public void Execute()
        {
            UnsafeUtility.MemClear(EntityToSim, (long)MaxEntityCount * sizeof(int));
        }
    }

    // ╔═══════════════════════════════════════════════════════════════════════╗
    // ║ GatherPrefixSumJob — Phase 2: Chunk 偏移前缀和 (单线程)             ║
    // ║ 计划: impl-m03b — M03B Gather Phase 2                              ║
    // ║ 文档: Docs/Modules/M03/GatherScatterJobs.md §Phase 2               ║
    // ║ 功能: ChunkBodyCounts[] → ChunkOffsets[] + TotalBodyCount           ║
    // ╚═══════════════════════════════════════════════════════════════════════╝

    /// <summary>
    /// [BurstCompile] IJob — 对 ChunkBodyCounts 执行前缀和, 计算每个 Chunk 在 SoA 中的起始偏移。
    /// <para>输入: ChunkBodyCounts[chunkCount] (Phase 1 输出)。</para>
    /// <para>输出: ChunkOffsets[chunkCount] (从 1 开始, index 0 保留给哨兵);
    /// TotalBodyCount (有效 body 总数, 不含哨兵)。</para>
    /// <para>复杂度: O(ChunkCount), 典型 ~172 chunks for 10K bodies, 极低开销。</para>
    /// </summary>
    [BurstCompile]
    public unsafe struct GatherPrefixSumJob : IJob
    {
        /// <summary>输入: 每个 Chunk 的有效 body 数 [ChunkCount]。
        /// <para>功能: Phase 1 (CountJob) 统计的 per-Chunk body 计数。</para></summary>
        [NativeDisableUnsafePtrRestriction] public int* ChunkBodyCounts;

        /// <summary>输出: 每个 Chunk 在 SoA 中的起始偏移 [ChunkCount]。
        /// <para>功能: CopyJob 使用此偏移确定每个 Chunk 的 body 写入起始 simIndex。</para></summary>
        [NativeDisableUnsafePtrRestriction] public int* ChunkOffsets;

        /// <summary>输出: 有效 body 总数 (设置 BodySimSoA.Count 和 BodyStateSoA.Count)。
        /// <para>功能: 供 SolverSystem 确定循环范围; 检查是否需要 SideStoreBlock 扩容。</para></summary>
        [NativeDisableUnsafePtrRestriction] public int* TotalBodyCount;

        /// <summary>Chunk 总数。</summary>
        public int ChunkCount;

        /// <summary>
        /// 执行前缀和: ChunkOffsets[0] = 1 (跳过哨兵), ChunkOffsets[i] = ChunkOffsets[i-1] + ChunkBodyCounts[i-1]。
        /// <para>功能: Gather Phase 2 — 计算每 Chunk 在扁平 SoA 中的起始位置。</para>
        /// </summary>
        public void Execute()
        {
            // SimIndex 0 = 哨兵 (NullSimIndex), 真实 body 从 1 开始
            int offset = 1;
            for (int c = 0; c < ChunkCount; c++)
            {
                ChunkOffsets[c] = offset;
                offset += ChunkBodyCounts[c];
            }
            // TotalBodyCount = 真实 body 总数 (不含哨兵)
            *TotalBodyCount = offset - 1;
        }
    }

    // ╔═══════════════════════════════════════════════════════════════════════╗
    // ║ IslandSortJob — Phase 2.5: Island SoA 分段偏移 (单线程)             ║
    // ║ 计划: impl-m03b — M03B Gather Phase 2.5                            ║
    // ║ 文档: Docs/Modules/M03/GatherScatterJobs.md §Phase 2.5             ║
    // ║ 功能: 按 island 分组计算 SoA 分段偏移 → IslandSolveData            ║
    // ╚═══════════════════════════════════════════════════════════════════════╝

    /// <summary>
    /// [BurstCompile] IJob — 按 island 分组计算 SoA 分段偏移。
    /// <para>按 AwakeIslands 顺序累积偏移 (prefix sum by island):
    /// SimStartIndex[0] = 1 (跳过哨兵); SimStartIndex[i] = SimStartIndex[i-1] + island_{i-1}.BodyCount。</para>
    /// <para>输出: IslandSolveData[i].SimStartIndex / SimBodyCount; IslandToSimStart 查表。</para>
    /// </summary>
    [BurstCompile]
    public unsafe struct IslandSortJob : IJob
    {
        /// <summary>Awake island ID 列表 [AwakeIslandCount]。
        /// <para>功能: 确定 island 在 SoA 中的排列顺序。</para></summary>
        [NativeDisableUnsafePtrRestriction] public int* AwakeIslandIds;

        /// <summary>Awake island 数量。</summary>
        public int AwakeIslandCount;

        /// <summary>Island 元数据 (读 BodyCount) [MaxIslandCapacity]。
        /// <para>功能: 从 IslandStore 获取每个 island 的 body 数。</para></summary>
        [NativeDisableUnsafePtrRestriction] public Island* Islands;

        /// <summary>输出: per-island 求解数据 [AwakeIslandCount]。
        /// <para>功能: SimStartIndex + SimBodyCount, 传递给 TGS 循环。</para></summary>
        [NativeDisableUnsafePtrRestriction] public IslandSolveData* SolveData;

        /// <summary>输出: IslandId → SimStartIndex 映射 [MaxIslandCapacity]。
        /// <para>功能: CopyJob 使用 — body.IslandId → SoA 段起始。</para></summary>
        [NativeDisableUnsafePtrRestriction] public int* IslandToSimStart;

        /// <summary>
        /// 执行 island prefix sum: 为每个 awake island 分配 SoA 段。
        /// <para>功能: Gather Phase 2.5 — island-segmented 布局规划。</para>
        /// </summary>
        public void Execute()
        {
            int offset = 1; // 跳过哨兵 (NullSimIndex = 0)
            for (int i = 0; i < AwakeIslandCount; i++)
            {
                int islandId = AwakeIslandIds[i];
                int bodyCount = Islands[islandId].BodyCount;

                SolveData[i].SimStartIndex = offset;
                SolveData[i].SimBodyCount = bodyCount;

                IslandToSimStart[islandId] = offset;
                offset += bodyCount;
            }
        }
    }

    // ╔═══════════════════════════════════════════════════════════════════════╗
    // ║ GatherCopyJob — Phase 3: ECS → SoA 数据拷贝 (per-body 并行)        ║
    // ║ 计划: impl-m03b — M03B Gather Phase 3                              ║
    // ║ 文档: Docs/Modules/M03/GatherScatterJobs.md §Phase 3               ║
    // ║ 功能: 将 ECS Body 数据拷贝到 island-segmented BodySimSoA + StateSoA ║
    // ╚═══════════════════════════════════════════════════════════════════════╝

    /// <summary>
    /// [BurstCompile] IJobParallelFor — 将 body 数据从 ECS 结构拷贝到 SoA。
    /// <para>每个并行索引对应一个 awake body。通过 IslandToSimStart + per-island atomic counter
    /// 确定目标 simIndex (island-segmented)。</para>
    /// <para>写入 BodySimSoA (质量/阻尼/力/Transform/标志 + SimToEntity) +
    /// BodyStateSoA (速度初始化 + delta 清零) + EntityToSim 映射。</para>
    /// <para>注: 实际集成时需与 CustomECS Chunk 遍历接口对接。
    /// 此处定义 per-body 逻辑和字段布局, 具体 Chunk 访问模式由 ECS 框架适配。</para>
    /// </summary>
    [BurstCompile]
    public unsafe struct GatherCopyJob : IJobParallelFor
    {
        // ═════════ 输入: Body 属性 (从 ECS Chunks 提取, 按 GatherList 索引) ═════════

        /// <summary>Body entity index 列表 [TotalBodyCount]。
        /// <para>功能: 建立 EntityToSim 映射; SimToEntity 反向映射。</para></summary>
        [NativeDisableUnsafePtrRestriction] public int* GatherEntityIndices;

        /// <summary>Body 所属 island ID 列表 [TotalBodyCount]。
        /// <para>功能: 查 IslandToSimStart 确定 SoA 段。</para></summary>
        [NativeDisableUnsafePtrRestriction] public int* GatherIslandIds;

        /// <summary>Per-island atomic counter (写入位置递增) [MaxIslandCapacity]。
        /// <para>功能: Interlocked.Add 确保同 island 内无竞争。</para></summary>
        [NativeDisableUnsafePtrRestriction] public int* IslandLocalCounters;

        /// <summary>IslandId → SimStartIndex 映射 (Phase 2.5 输出)。</summary>
        [NativeDisableUnsafePtrRestriction] public int* IslandToSimStart;

        // ═════════ 输入: Body 源数据指针 (线性 GatherList 排列) ═════════

        /// <summary>帧起始位置 X [TotalBodyCount]。</summary>
        [NativeDisableUnsafePtrRestriction] public long* SrcPosX;
        /// <summary>帧起始位置 Y [TotalBodyCount]。</summary>
        [NativeDisableUnsafePtrRestriction] public long* SrcPosY;
        /// <summary>帧起始旋转 cos [TotalBodyCount]。</summary>
        [NativeDisableUnsafePtrRestriction] public long* SrcRotC;
        /// <summary>帧起始旋转 sin [TotalBodyCount]。</summary>
        [NativeDisableUnsafePtrRestriction] public long* SrcRotS;
        /// <summary>逆质量 [TotalBodyCount]。</summary>
        [NativeDisableUnsafePtrRestriction] public long* SrcInvMass;
        /// <summary>逆惯性 [TotalBodyCount]。</summary>
        [NativeDisableUnsafePtrRestriction] public long* SrcInvInertia;
        /// <summary>线性阻尼 [TotalBodyCount]。</summary>
        [NativeDisableUnsafePtrRestriction] public long* SrcLinDamping;
        /// <summary>角阻尼 [TotalBodyCount]。</summary>
        [NativeDisableUnsafePtrRestriction] public long* SrcAngDamping;
        /// <summary>重力缩放 [TotalBodyCount]。</summary>
        [NativeDisableUnsafePtrRestriction] public long* SrcGravityScale;
        /// <summary>累积外力 X [TotalBodyCount]。</summary>
        [NativeDisableUnsafePtrRestriction] public long* SrcForceX;
        /// <summary>累积外力 Y [TotalBodyCount]。</summary>
        [NativeDisableUnsafePtrRestriction] public long* SrcForceY;
        /// <summary>累积力矩 [TotalBodyCount]。</summary>
        [NativeDisableUnsafePtrRestriction] public long* SrcTorque;
        /// <summary>Body 标志位 [TotalBodyCount]。</summary>
        [NativeDisableUnsafePtrRestriction] public byte* SrcFlags;
        /// <summary>线速度 X [TotalBodyCount]。</summary>
        [NativeDisableUnsafePtrRestriction] public long* SrcLinVelX;
        /// <summary>线速度 Y [TotalBodyCount]。</summary>
        [NativeDisableUnsafePtrRestriction] public long* SrcLinVelY;
        /// <summary>角速度 [TotalBodyCount]。</summary>
        [NativeDisableUnsafePtrRestriction] public long* SrcAngVel;

        // ═════════ 输出: BodySimSoA ═════════

        /// <summary>BodySimSoA 视图 (目标 SoA 写入)。</summary>
        public BodySimSoA DstSim;

        // ═════════ 输出: BodyStateSoA ═════════

        /// <summary>BodyStateSoA 视图 (目标 SoA 写入)。</summary>
        public BodyStateSoA DstState;

        // ═════════ 输出: EntityToSim 映射 ═════════

        /// <summary>EntityIndex → SimIndex 全局映射表 [MaxEntityCount]。
        /// <para>功能: ConstraintPrepare 时 FPW4.IndexA = EntityToSim[contact.BodyEntityIdxA]。</para></summary>
        [NativeDisableUnsafePtrRestriction] public int* EntityToSim;

        /// <summary>
        /// 对单个 body 执行 Gather 拷贝 (ECS → island-segmented SoA)。
        /// <para>功能: Gather Phase 3 — 确定 island-local simIndex, 拷贝全部字段。</para>
        /// </summary>
        public void Execute(int bodyIdx)
        {
            int islandId = GatherIslandIds[bodyIdx];
            int islandStart = IslandToSimStart[islandId];

            // Atomic increment 确保 island-segmented 布局内无竞争
            int localOffset = System.Threading.Interlocked.Increment(ref IslandLocalCounters[islandId]) - 1;
            int simIndex = islandStart + localOffset;

            int entityIndex = GatherEntityIndices[bodyIdx];

            // BodySimSoA 写入
            DstSim.PosX[simIndex]         = SrcPosX[bodyIdx];
            DstSim.PosY[simIndex]         = SrcPosY[bodyIdx];
            DstSim.RotC[simIndex]         = SrcRotC[bodyIdx];
            DstSim.RotS[simIndex]         = SrcRotS[bodyIdx];
            DstSim.InvMass[simIndex]      = SrcInvMass[bodyIdx];
            DstSim.InvInertia[simIndex]   = SrcInvInertia[bodyIdx];
            DstSim.LinDamping[simIndex]   = SrcLinDamping[bodyIdx];
            DstSim.AngDamping[simIndex]   = SrcAngDamping[bodyIdx];
            DstSim.GravityScale[simIndex] = SrcGravityScale[bodyIdx];
            DstSim.ForceX[simIndex]       = SrcForceX[bodyIdx];
            DstSim.ForceY[simIndex]       = SrcForceY[bodyIdx];
            DstSim.Torque[simIndex]       = SrcTorque[bodyIdx];
            DstSim.Flags[simIndex]        = SrcFlags[bodyIdx];
            DstSim.IsSpeedCapped[simIndex]= 0;
            DstSim.SimToEntity[simIndex]  = entityIndex;

            // BodyStateSoA 写入 (速度初始化 + delta 清零)
            DstState.VelocityX[simIndex]       = SrcLinVelX[bodyIdx];
            DstState.VelocityY[simIndex]       = SrcLinVelY[bodyIdx];
            DstState.AngularVelocity[simIndex] = SrcAngVel[bodyIdx];
            DstState.DeltaPositionX[simIndex]  = 0;
            DstState.DeltaPositionY[simIndex]  = 0;
            DstState.DeltaRotationC[simIndex]  = FP.One.RawValue;
            DstState.DeltaRotationS[simIndex]  = 0;

            // EntityToSim 映射
            EntityToSim[entityIndex] = simIndex;
        }
    }

    // ╔═══════════════════════════════════════════════════════════════════════╗
    // ║ GatherFromChainJob — Phase 3: ECS → SoA 数据拷贝 (island 链表遍历) ║
    // ║ 计划: impl-m03b — 替代主线程 GatherFromIslandBodyLists            ║
    // ║ 功能: 遍历 awake islands body 链表, 将 ECS 数据拷贝到 SoA          ║
    // ║ 单线程 IJob: 链表遍历天然顺序, 在 worker 执行释放主线程            ║
    // ╚═══════════════════════════════════════════════════════════════════════╝

    /// <summary>
    /// [BurstCompile] IJob — 遍历 awake island body 链表, 将 ECS 数据拷贝到 island-segmented SoA。
    /// <para>替代主线程 GatherFromIslandBodyLists, 链式调度于 IslandSortJob 之后:
    /// sortHandle → gatherHandle, 无需中间 Complete。</para>
    /// <para>链表遍历天然单线程, 但在 worker 线程执行, 释放主线程。</para>
    /// </summary>
    [BurstCompile]
    public unsafe struct GatherFromChainJob : IJob
    {
        /// <summary>Awake island ID 列表 [AwakeIslandCount]。</summary>
        [NativeDisableUnsafePtrRestriction] public int* AwakeIslandIds;

        /// <summary>Awake island 数量。</summary>
        public int AwakeIslandCount;

        /// <summary>Island 元数据 (读 HeadBody) [MaxIslandCapacity]。</summary>
        [NativeDisableUnsafePtrRestriction] public Island* Islands;

        /// <summary>IslandId → SimStartIndex 映射 (IslandSortJob 输出)。</summary>
        [NativeDisableUnsafePtrRestriction] public int* IslandToSimStart;

        /// <summary>BodyCold 中的 IslandNext 链表 [MaxEntityCount]。</summary>
        [NativeDisableUnsafePtrRestriction] public int* IslandNexts;

        /// <summary>EntityStore 指针 (定位 ECS 数据)。</summary>
        [NativeDisableUnsafePtrRestriction] public EntityStore* EntityStore;

        /// <summary>Archetype 数组指针。</summary>
        [NativeDisableUnsafePtrRestriction] public Archetype* Archetypes;

        [NativeDisableUnsafePtrRestriction] public GatherLookup* Lookup;

        /// <summary>目标 BodySimSoA (island-segmented 写入)。</summary>
        public BodySimSoA DstSim;

        /// <summary>目标 BodyStateSoA (速度初始化 + delta 清零)。</summary>
        public BodyStateSoA DstState;

        /// <summary>EntityIndex → SimIndex 映射表 [MaxEntityCount]。</summary>
        [NativeDisableUnsafePtrRestriction] public int* EntityToSim;

        /// <summary>
        /// 遍历全部 awake island body 链表, 将 ECS 数据写入 island-segmented SoA。
        /// <para>外层按 island 遍历, 内层按 body 链表遍历。SimIndex 由 IslandToSimStart + localOffset 确定。</para>
        /// </summary>
        public void Execute()
        {
            int xfBit = Lookup->TransformBitIndex;
            int motBit = Lookup->MotionBitIndex;
            int mpBit = Lookup->MassPropsBitIndex;
            int faBit = Lookup->ForceAccumBitIndex;
            int bsBit = Lookup->BodyStateBitIndex;

            for (int i = 0; i < AwakeIslandCount; i++)
            {
                int islandId = AwakeIslandIds[i];
                int simStart = IslandToSimStart[islandId];
                int localOffset = 0;

                int bodyEntityId = Islands[islandId].HeadBody;
                while (bodyEntityId != -1)
                {
                    int simIndex = simStart + localOffset;

                    EntityInfo* info = EntityStore->GetInfoUnchecked(bodyEntityId);
                    Archetype* arch = &Archetypes[info->ArchetypeIndex];
                    byte* chunkBuf = arch->GetChunk(info->ChunkIndex).Buffer;
                    int row = info->RowInChunk;

                    int xfLocal = arch->GetComponentLocalIndex(xfBit);
                    int xfField = arch->FieldStartIndices[xfLocal];
                    long* colPosX = (long*)(chunkBuf + arch->FieldOffsets[xfField + 0]);
                    long* colPosY = (long*)(chunkBuf + arch->FieldOffsets[xfField + 1]);
                    long* colRotC = (long*)(chunkBuf + arch->FieldOffsets[xfField + 2]);
                    long* colRotS = (long*)(chunkBuf + arch->FieldOffsets[xfField + 3]);

                    int motLocal = arch->GetComponentLocalIndex(motBit);
                    int motField = arch->FieldStartIndices[motLocal];
                    long* colLinVelX = (long*)(chunkBuf + arch->FieldOffsets[motField + 0]);
                    long* colLinVelY = (long*)(chunkBuf + arch->FieldOffsets[motField + 1]);
                    long* colAngVel  = (long*)(chunkBuf + arch->FieldOffsets[motField + 2]);
                    long* colGravity = (long*)(chunkBuf + arch->FieldOffsets[motField + 3]);

                    int mpLocal = arch->GetComponentLocalIndex(mpBit);
                    int mpField = arch->FieldStartIndices[mpLocal];
                    long* colInvMass = (long*)(chunkBuf + arch->FieldOffsets[mpField + 0]);
                    long* colInvI    = (long*)(chunkBuf + arch->FieldOffsets[mpField + 1]);
                    long* colLinDamp = (long*)(chunkBuf + arch->FieldOffsets[mpField + 2]);
                    long* colAngDamp = (long*)(chunkBuf + arch->FieldOffsets[mpField + 3]);

                    int faLocal = arch->GetComponentLocalIndex(faBit);
                    int faField = arch->FieldStartIndices[faLocal];
                    long* colForceX = (long*)(chunkBuf + arch->FieldOffsets[faField + 0]);
                    long* colForceY = (long*)(chunkBuf + arch->FieldOffsets[faField + 1]);
                    long* colTorque = (long*)(chunkBuf + arch->FieldOffsets[faField + 2]);

                    int bsLocal = arch->GetComponentLocalIndex(bsBit);
                    PhysBodyState* bodyStateArr = (PhysBodyState*)(chunkBuf + arch->ComponentOffsets[bsLocal]);

                    DstSim.PosX[simIndex]         = colPosX[row];
                    DstSim.PosY[simIndex]         = colPosY[row];
                    DstSim.RotC[simIndex]         = colRotC[row];
                    DstSim.RotS[simIndex]         = colRotS[row];
                    DstSim.InvMass[simIndex]      = colInvMass[row];
                    DstSim.InvInertia[simIndex]   = colInvI[row];
                    DstSim.LinDamping[simIndex]   = colLinDamp[row];
                    DstSim.AngDamping[simIndex]   = colAngDamp[row];
                    DstSim.GravityScale[simIndex] = colGravity[row];
                    DstSim.ForceX[simIndex]       = colForceX[row];
                    DstSim.ForceY[simIndex]       = colForceY[row];
                    DstSim.Torque[simIndex]       = colTorque[row];
                    DstSim.Flags[simIndex]        = bodyStateArr[row].Flags;
                    DstSim.IsSpeedCapped[simIndex]= 0;
                    DstSim.SimToEntity[simIndex]  = bodyEntityId;

                    DstState.VelocityX[simIndex]       = colLinVelX[row];
                    DstState.VelocityY[simIndex]       = colLinVelY[row];
                    DstState.AngularVelocity[simIndex]  = colAngVel[row];
                    DstState.DeltaPositionX[simIndex]  = 0;
                    DstState.DeltaPositionY[simIndex]  = 0;
                    DstState.DeltaRotationC[simIndex]  = FP.One.RawValue;
                    DstState.DeltaRotationS[simIndex]  = 0;

                    EntityToSim[bodyEntityId] = simIndex;

                    localOffset++;
                    bodyEntityId = IslandNexts[bodyEntityId];
                }
            }
        }
    }

    // ╔═══════════════════════════════════════════════════════════════════════╗
    // ║ ScatterFinalizeJob — Scatter: SoA → ECS 回写 (per-simIndex 并行)    ║
    // ║ 计划: impl-m03b — M03B Scatter                                     ║
    // ║ 文档: Docs/Modules/M03/GatherScatterJobs.md §Scatter               ║
    // ║ 功能: delta→Transform + 速度回写 + Force 清零                       ║
    // ║ 注: IsSpeedCapped 不在此处清零 — #10 CCD 需要读取该标志收集高速 body ║
    // ╚═══════════════════════════════════════════════════════════════════════╝

    /// <summary>
    /// [BurstCompile] IJobParallelFor — 将 TGS 结果写回 ECS。
    /// <para>对每个 simIndex:
    /// 1. 位置更新: position += DeltaPosition;
    /// 2. 旋转更新: rotation = Normalize(Mul(DeltaRotation, rotation));
    /// 3. 质心换算: position = center - Rotate(rotation, localCenter);
    /// 4. 速度回写: LinVel/AngVel = BodyStateSoA 最终速度;
    /// 5. Force 清零。</para>
    /// <para>IsSpeedCapped 保留不清零: #10 CCD 系统需读取此标志判定高速 body 是否需要 TOI 扫描。
    /// 清零由 CCD 完成后的 ClearSpeedFlagsJob (#10.5) 负责。</para>
    /// <para>无竞争: 每个 entity 在 SoA 中唯一, 不会有两个 simIndex 写同一 entity。</para>
    /// </summary>
    [BurstCompile]
    public unsafe struct ScatterFinalizeArraysJob : IJobParallelFor
    {
        // ═════════ BodyStateSoA (RO: TGS 结果) ═════════

        /// <summary>最终线速度 X [bodyCount] (RO)。</summary>
        [NativeDisableUnsafePtrRestriction] public long* VelocityX;
        /// <summary>最终线速度 Y [bodyCount] (RO)。</summary>
        [NativeDisableUnsafePtrRestriction] public long* VelocityY;
        /// <summary>最终角速度 [bodyCount] (RO)。</summary>
        [NativeDisableUnsafePtrRestriction] public long* AngularVelocity;
        /// <summary>增量位移 X [bodyCount] (RO)。</summary>
        [NativeDisableUnsafePtrRestriction] public long* DeltaPositionX;
        /// <summary>增量位移 Y [bodyCount] (RO)。</summary>
        [NativeDisableUnsafePtrRestriction] public long* DeltaPositionY;
        /// <summary>增量旋转 cos [bodyCount] (RO)。</summary>
        [NativeDisableUnsafePtrRestriction] public long* DeltaRotationC;
        /// <summary>增量旋转 sin [bodyCount] (RO)。</summary>
        [NativeDisableUnsafePtrRestriction] public long* DeltaRotationS;

        // ═════════ BodySimSoA (RO: 映射 + 帧起始) ═════════

        /// <summary>simIndex → entityIndex 反向映射 [bodyCount]。</summary>
        [NativeDisableUnsafePtrRestriction] public int* SimToEntity;
        /// <summary>帧起始位置 X (计算质心用) [bodyCount]。</summary>
        [NativeDisableUnsafePtrRestriction] public long* SimPosX;
        /// <summary>帧起始位置 Y [bodyCount]。</summary>
        [NativeDisableUnsafePtrRestriction] public long* SimPosY;
        /// <summary>帧起始旋转 cos [bodyCount]。</summary>
        [NativeDisableUnsafePtrRestriction] public long* SimRotC;
        /// <summary>帧起始旋转 sin [bodyCount]。</summary>
        [NativeDisableUnsafePtrRestriction] public long* SimRotS;

        // ═════════ ECS 写回目标 (按 entityIndex 索引) ═════════

        /// <summary>ECS 位置 X 目标 [MaxEntityCount]。</summary>
        [NativeDisableUnsafePtrRestriction] public long* DstPosX;
        /// <summary>ECS 位置 Y 目标 [MaxEntityCount]。</summary>
        [NativeDisableUnsafePtrRestriction] public long* DstPosY;
        /// <summary>ECS 旋转 cos 目标 [MaxEntityCount]。</summary>
        [NativeDisableUnsafePtrRestriction] public long* DstRotC;
        /// <summary>ECS 旋转 sin 目标 [MaxEntityCount]。</summary>
        [NativeDisableUnsafePtrRestriction] public long* DstRotS;
        /// <summary>ECS 线速度 X 目标 [MaxEntityCount]。</summary>
        [NativeDisableUnsafePtrRestriction] public long* DstLinVelX;
        /// <summary>ECS 线速度 Y 目标 [MaxEntityCount]。</summary>
        [NativeDisableUnsafePtrRestriction] public long* DstLinVelY;
        /// <summary>ECS 角速度目标 [MaxEntityCount]。</summary>
        [NativeDisableUnsafePtrRestriction] public long* DstAngVel;
        /// <summary>ECS 累积力 X 目标 (清零) [MaxEntityCount]。</summary>
        [NativeDisableUnsafePtrRestriction] public long* DstForceX;
        /// <summary>ECS 累积力 Y 目标 (清零) [MaxEntityCount]。</summary>
        [NativeDisableUnsafePtrRestriction] public long* DstForceY;
        /// <summary>ECS 力矩目标 (清零) [MaxEntityCount]。</summary>
        [NativeDisableUnsafePtrRestriction] public long* DstTorque;

        // ═════════ 质心 (BodyCold, 按 entityIndex 索引) ═════════

        /// <summary>Local center X [MaxEntityCount] (RO)。</summary>
        [NativeDisableUnsafePtrRestriction] public long* LocalCenterX;
        /// <summary>Local center Y [MaxEntityCount] (RO)。</summary>
        [NativeDisableUnsafePtrRestriction] public long* LocalCenterY;

        /// <summary>
        /// 对单个 simIndex 执行 Scatter。
        /// <para>功能: #09 FinalizePositionsSystem — TGS 结果 → ECS Transform/Motion/Force。</para>
        /// <para>Transform 更新: center = oldPos + deltaPos; newRot = Normalize(deltaRot * oldRot);
        /// position = center - Rotate(newRot, localCenter)。</para>
        /// </summary>
        public void Execute(int simIndex)
        {
            // simIndex 从 1 开始 (0 = 哨兵), 但调度时 offset 已设为 simStart
            int entityIndex = SimToEntity[simIndex];

            // 1. 计算新质心: center = oldPos + deltaPos
            FP cx = FP.FromRaw(SimPosX[simIndex]) + FP.FromRaw(DeltaPositionX[simIndex]);
            FP cy = FP.FromRaw(SimPosY[simIndex]) + FP.FromRaw(DeltaPositionY[simIndex]);

            // 2. 计算新旋转: newRot = Normalize(deltaRot * oldRot)
            FP oldC = FP.FromRaw(SimRotC[simIndex]);
            FP oldS = FP.FromRaw(SimRotS[simIndex]);
            FP dC = FP.FromRaw(DeltaRotationC[simIndex]);
            FP dS = FP.FromRaw(DeltaRotationS[simIndex]);

            // 旋转合成: (dC + dS*i) * (oldC + oldS*i) = (dC*oldC - dS*oldS) + (dS*oldC + dC*oldS)*i
            FP newC = dC * oldC - dS * oldS;
            FP newS = dS * oldC + dC * oldS;

            // 归一化 (定点数防漂移)
            Rot newRot = FMath.NormalizeRot(new Rot(newC, newS));
            newC = newRot.C;
            newS = newRot.S;

            // 3. 质心→原点换算: position = center - Rotate(newRot, localCenter)
            FP lcx = FP.FromRaw(LocalCenterX[entityIndex]);
            FP lcy = FP.FromRaw(LocalCenterY[entityIndex]);
            // Rotate(rot, v) = (rot.C * v.X - rot.S * v.Y, rot.S * v.X + rot.C * v.Y)
            FP rotLcX = newC * lcx - newS * lcy;
            FP rotLcY = newS * lcx + newC * lcy;
            FP posX = cx - rotLcX;
            FP posY = cy - rotLcY;

            // 4. 写回 ECS Transform
            DstPosX[entityIndex] = posX.RawValue;
            DstPosY[entityIndex] = posY.RawValue;
            DstRotC[entityIndex] = newC.RawValue;
            DstRotS[entityIndex] = newS.RawValue;

            // 5. 速度回写
            DstLinVelX[entityIndex] = VelocityX[simIndex];
            DstLinVelY[entityIndex] = VelocityY[simIndex];
            DstAngVel[entityIndex]  = AngularVelocity[simIndex];

            // 6. Force/Torque 清零 (下帧从零开始累积)
            DstForceX[entityIndex] = 0;
            DstForceY[entityIndex] = 0;
            DstTorque[entityIndex] = 0;

            // IsSpeedCapped 不在此处清零 — #10 CCD 系统需读取该标志
            // 清零由 PostCCD ClearSpeedFlagsJob 负责
        }
    }

    // ╔═══════════════════════════════════════════════════════════════════════╗
    // ║ ClearSpeedFlagsJob — Post-CCD: 清零 IsSpeedCapped (per-body 并行)   ║
    // ║ 计划: impl-m03b — 配合 #10 CCD 的生命周期管理                       ║
    // ║ 文档: Docs/Modules/M03/GatherScatterJobs.md §IsSpeedCapped         ║
    // ║ 功能: CCD (#10) 读取 IsSpeedCapped 判定高速 body → TOI 扫描;       ║
    // ║       CCD 完成后由本 Job 清零, 为下帧 IntegrateVelocities 复用      ║
    // ╚═══════════════════════════════════════════════════════════════════════╝

    /// <summary>
    /// [BurstCompile] IJobParallelFor — CCD 完成后清零 IsSpeedCapped 标志。
    /// <para>调度位置: #10 CCD 系统完成后 (PostCCD barrier), 在 Scatter 写回 ECS 之后。</para>
    /// <para>为什么不在 ScatterFinalizeJob 中清零: ScatterFinalizeJob 属于 #09, 但 #10 CCD
    /// 需要读取 IsSpeedCapped 来收集 speed-capped / IsFast body 进行 TOI 扫描。
    /// 若在 Scatter 中提前清零, 非 bullet 的高速 body 会漏过 CCD。</para>
    /// <para>IsSpeedCapped 标志生命周期:
    /// IntegrateVelocities (#06) 设置 → TGS 子步 (#07-#08) 保持 →
    /// ScatterFinalize (#09) 保留 → CCD (#10) 读取 → 本 Job 清零。</para>
    /// </summary>
    [BurstCompile]
    public unsafe struct ClearSpeedFlagsJob : IJobParallelFor
    {
        /// <summary>IsSpeedCapped 标志数组 [bodyCount] (从 BodySimSoA)。
        /// <para>功能: 清零 — 为下帧 IntegrateVelocities 重新判定做准备。</para></summary>
        [NativeDisableUnsafePtrRestriction] public byte* IsSpeedCapped;

        /// <summary>
        /// 清零单个 body 的 IsSpeedCapped 标志。
        /// <para>功能: Post-CCD 标志回收 — 防止下帧误判。</para>
        /// </summary>
        public void Execute(int index)
        {
            IsSpeedCapped[index] = 0;
        }
    }

    // ╔═══════════════════════════════════════════════════════════════════════╗
    // ║ ConstraintPrepareJob — #05 约束准备 (IJob, 链式: gatherHandle→)    ║
    // ║ 计划: impl-m03b — M03B ConstraintPrepare 全量 Job 化              ║
    // ║ 计划文件: .cursor/plans/ecs_physics_full_v1_3c2cbe30.plan.md       ║
    // ║ 对应文档: Docs/Modules/Infrastructure/PhysicsSystemGroup.md §3 #05║
    // ║ 功能: RebuildAwakeJointRefs + per-island 图着色 (Contact+Joint)    ║
    // ║       + PreSolve 回调 (FunctionPointer, Burst-safe)                ║
    // ║       + ContactConstraintFPW4/Scalar Prepare + JointPrepare        ║
    // ║ 消除 gatherHandle.Complete(): Gather 输出 (EntityToSim, SolveData)║
    // ║       通过 JobHandle 依赖自动同步, #04→#05 零显式 Complete。        ║
    // ║ NativeList 操作 (Clear/Resize/Add) 在单线程 IJob 中安全。          ║
    // ╚═══════════════════════════════════════════════════════════════════════╝

    /// <summary>
    /// [BurstCompile] IJob — #05 ConstraintPrepare 全量 Job 化。
    /// <para>链式调度: gatherHandle → prepareHandle。在 worker 线程执行全部 ConstraintPrepare 逻辑,
    /// 释放主线程, 消除 gatherHandle.Complete() 同步点。</para>
    /// <para>包含:
    /// 1. RebuildAwakeJointRefsFromAwakeIslands — 重建 Awake 关节密集表;
    /// 2. Per-island 图着色 — Contact 链表遍历 + AssignContactColor + Joint 着色 + Compact;
    /// 3. PreSolve 回调 — FunctionPointer (Burst-safe), 返回 false 跳过该 contact;
    /// 4. Per-color ContactConstraintFPW4 打包 + Overflow 标量 Prepare;
    /// 5. JointSolverFunc.PrepareJointsForIsland。</para>
    /// <para>所有 NativeList 操作 (Clear/ResizeUninitialized/Add) 在单线程 IJob 中安全,
    /// 无需 pre-allocate 或 worst-case 容量。</para>
    /// </summary>
    [BurstCompile]
    public unsafe struct ConstraintPrepareJob : IJob
    {
        // ═════════ Island 拓扑 ═════════

        /// <summary>Per-island SolveData 数组 (IslandSortJob 输出)。
        /// <para>功能: 读取 SimStartIndex/SimBodyCount/GraphPtr, 写入 GraphPtr (首帧创建)。</para></summary>
        [NativeDisableUnsafePtrRestriction] public IslandSolveData* SolveDataArray;

        /// <summary>Awake island ID 列表 [AwakeIslandCount]。</summary>
        [NativeDisableUnsafePtrRestriction] public int* AwakeIslandIds;

        /// <summary>Awake island 数量。</summary>
        public int AwakeIslandCount;

        /// <summary>Island 元数据 (读 HeadContact/ContactCount/HeadJoint/BodyCount)。</summary>
        [NativeDisableUnsafePtrRestriction] public Island* Islands;

        /// <summary>全局 solver body 总数 (含哨兵偏移, ConstraintPrepare 上下文用)。</summary>
        public int TotalBodyCount;

        // ═════════ ContactStore SoA 指针 ═════════

        /// <summary>Contact island 链表 IslandNext [ContactCapacity]。</summary>
        [NativeDisableUnsafePtrRestriction] public int* ContactIslandNexts;

        /// <summary>Contact EdgeBodies [ContactCapacity * 2] (交替 bodyA, bodyB)。</summary>
        [NativeDisableUnsafePtrRestriction] public int* ContactEdgeBodies;

        /// <summary>Contact Flags [ContactCapacity] (SimFlags+ContactFlags+FrameAlive)。</summary>
        [NativeDisableUnsafePtrRestriction] public int* ContactFlags;

        /// <summary>Contact SetIndex [ContactCapacity] (byte)。</summary>
        [NativeDisableUnsafePtrRestriction] public byte* ContactSetIndices;

        /// <summary>Contact PackedShapeIds [ContactCapacity * 2] (PreSolve 回调用)。</summary>
        [NativeDisableUnsafePtrRestriction] public int* ContactPackedShapeIds;

        /// <summary>Contact Manifolds [ContactCapacity] (PreSolve 回调用, 可修改)。</summary>
        [NativeDisableUnsafePtrRestriction] public Manifold* ContactManifolds;

        // ═════════ PreSolve 回调 ═════════

        /// <summary>是否已注册 PreSolve 回调 (PreSolveCallback.IsCreated)。</summary>
        public bool HasPreSolve;

        /// <summary>PreSolve 回调函数指针 (Burst-safe FunctionPointer)。</summary>
        public FunctionPointer<PreSolveDelegate> PreSolveCallback;

        /// <summary>世界实例索引 (ResolveShapeHandle 用)。</summary>
        public byte WorldIndex;

        // ═════════ 全局映射/引用 ═════════

        /// <summary>EntityIndex → SimIndex 映射表 (Gather 输出, Prepare 读)。</summary>
        [NativeDisableUnsafePtrRestriction] public int* EntityToSim;

        /// <summary>EntityStore 指针 (ResolveShapeHandle 用)。</summary>
        [NativeDisableUnsafePtrRestriction] public EntityStore* EntityStore;

        /// <summary>Archetype 数组指针 (ResolveShapeHandle 用)。</summary>
        [NativeDisableUnsafePtrRestriction] public Archetype* Archetypes;

        // ═════════ SoA 视图 + Store 引用 ═════════

        /// <summary>Body 可变状态 SoA (TGS R/W, Prepare 构建 ContactConstraintFPW4 读)。</summary>
        public int TransformBitIndex;

        public BodyStateSoA BodyStates;

        /// <summary>Body 常量 SoA (质量/阻尼, Prepare 构建 FPW4 读)。</summary>
        public BodySimSoA BodySims;

        /// <summary>ContactStore 指针 (PrepareContactFPW4/Scalar 读)。</summary>
        [NativeDisableUnsafePtrRestriction] public ContactStore* ContactStore;

        /// <summary>BodyCold SideStoreBlock 指针 (IndexMapped)。</summary>
        [NativeDisableUnsafePtrRestriction] public SideStoreBlock* BodyCold;

        /// <summary>JointStore 指针 (RebuildAwakeJointRefs + Joint 着色/Prepare)。</summary>
        [NativeDisableUnsafePtrRestriction] public JointStore* JointStorePtr;

        /// <summary>BodyMassRevisions 表 (Joint Prepare 动态质量覆盖)。</summary>
        [NativeDisableUnsafePtrRestriction] public ushort* BodyMassRevisions;

        /// <summary>BodyMassRevisions 容量。</summary>
        public int BodyMassRevisionCapacity;

        // ═════════ 求解参数 ═════════

        /// <summary>1/子步时长。</summary>
        public FP InvH;

        /// <summary>子步时长。</summary>
        public FP H;

        /// <summary>Dynamic-Dynamic contact softness。</summary>
        public Softness ContactSoftness;

        /// <summary>Dynamic-Static contact softness (2× hertz)。</summary>
        public Softness StaticSoftness;

        /// <summary>Joint softness。</summary>
        public Softness JointSoftness;

        /// <summary>Contact push-out 速度限制。</summary>
        public FP PushOutVelocity;

        /// <summary>Restitution 阈值。</summary>
        public FP RestitutionThreshold;

        /// <summary>是否启用暖启动。</summary>
        public bool EnableWarmStarting;

        /// <summary>
        /// 执行 #05 ConstraintPrepare 全部逻辑:
        /// RebuildAwakeJointRefs → per-island (图着色 + PreSolve + Prepare)。
        /// <para>功能: 替代原 SolverPipeline.Execute 中 gatherHandle.Complete() 后的主线程内联代码。</para>
        /// </summary>
        public void Execute()
        {
            // ── Step 0: 重建 Awake 关节密集表 ──
            JointStore.RebuildAwakeJointRefsFromAwakeIslands(
                ref *JointStorePtr, Islands, AwakeIslandIds, AwakeIslandCount);

            // Joint 着色所需的全局 SoA 指针 (仅获取一次, 所有 island 共用)
            int* jEdgeBodies = (int*)JointStorePtr->GlobalJointBlock.GetArrayRaw(JointGlobalFields.EdgeBodies);
            int* jIslandIdGlobal = (int*)JointStorePtr->GlobalJointBlock.GetArrayRaw(JointGlobalFields.IslandId);
            byte* jointSetIndices = (byte*)JointStorePtr->GlobalJointBlock.GetArrayRaw(JointGlobalFields.SetIndex);

            for (int islandIdx = 0; islandIdx < AwakeIslandCount; islandIdx++)
            {
                int simStart = SolveDataArray[islandIdx].SimStartIndex;
                int simCount = SolveDataArray[islandIdx].SimBodyCount;
                if (simCount == 0) continue;

                int islandId = AwakeIslandIds[islandIdx];
                int contactCount = Islands[islandId].ContactCount;

                // ── Phase 1: 创建/重置 per-island IslandConstraintGraph ──
                ref IslandSolveData solveData = ref SolveDataArray[islandIdx];
                IslandConstraintGraph graph;
                if (solveData.GraphPtr != 0)
                {
                    graph = *(IslandConstraintGraph*)solveData.GraphPtr;
                    graph.PrepareColoring(simCount);
                }
                else
                {
                    graph = IslandConstraintGraph.Create(simCount, contactCount);
                    IslandConstraintGraph* graphHeap = (IslandConstraintGraph*)UnsafeUtility.Malloc(
                        sizeof(IslandConstraintGraph), 8, Allocator.Persistent);
                    *graphHeap = graph;
                    solveData.GraphPtr = (long)graphHeap;
                    graph = *graphHeap;
                }

                // ── Phase 2: 遍历 island contact 链表 → PreSolve 回调 → 着色 ──
                int contactId = Islands[islandId].HeadContact;
                while (contactId != -1)
                {
                    int nextId = ContactIslandNexts[contactId];

                    if (ContactSetIndices[contactId] != (byte)IslandConstants.AwakeSetIndex)
                    {
                        contactId = nextId;
                        continue;
                    }

                    int cf = ContactFlags[contactId];
                    if ((cf & (int)ContactFlag.Touching) == 0)
                    {
                        contactId = nextId;
                        continue;
                    }

                    if (HasPreSolve && (cf & (int)ContactFlag.EnablePreSolve) != 0)
                    {
                        int packedA = ContactPackedShapeIds[contactId * 2];
                        int packedB = ContactPackedShapeIds[contactId * 2 + 1];
                        var shapeA = EventCollectionSystem.ResolveShapeHandle(
                            packedA, WorldIndex, EntityStore, Archetypes);
                        var shapeB = EventCollectionSystem.ResolveShapeHandle(
                            packedB, WorldIndex, EntityStore, Archetypes);

                        bool allow = PreSolveCallback.Invoke(
                            &shapeA, &shapeB, &ContactManifolds[contactId]);
                        if (!allow)
                        {
                            contactId = nextId;
                            continue;
                        }
                    }

                    int bodyEntityA = ContactEdgeBodies[contactId * 2 + 0];
                    int bodyEntityB = ContactEdgeBodies[contactId * 2 + 1];
                    int simA = EntityToSim[bodyEntityA];
                    int simB = EntityToSim[bodyEntityB];
                    int localA = IslandConstraintGraph.ToLocalColorIndex(simA, simStart);
                    int localB = IslandConstraintGraph.ToLocalColorIndex(simB, simStart);

                    graph.AssignContactColor(localA, localB, contactId);

                    contactId = nextId;
                }

                // ── Phase 2b: Joint 着色 + Compact ──
                PackedJointRef* awakeJoints = JointStorePtr->AwakeJointRefs;
                int awakeJointN = JointStorePtr->AwakeCount;
                for (int rj = 0; rj < awakeJointN; rj++)
                {
                    PackedJointRef pr = awakeJoints[rj];
                    JointType jt = pr.Type;
                    int pl = pr.PoolLocalIndex;
                    SideStoreBlock* jPool = JointStore.GetPoolPointer(ref *JointStorePtr, jt);
                    int gid = ((int*)jPool->GetArrayRaw(JointPoolCommonFields.IslandGraphSlot))[pl];
                    if (jIslandIdGlobal[gid] != islandId)
                        continue;
                    if (jointSetIndices[gid] != (byte)IslandConstants.AwakeSetIndex)
                        continue;

                    int ea = jEdgeBodies[gid * 2 + 0];
                    int eb = jEdgeBodies[gid * 2 + 1];
                    int simJa = EntityToSim[ea];
                    int simJb = EntityToSim[eb];
                    int localJa = IslandConstraintGraph.ToLocalColorIndex(simJa, simStart);
                    int localJb = IslandConstraintGraph.ToLocalColorIndex(simJb, simStart);
                    if (jt == JointType.Mouse)
                        localJa = 0;
                    graph.AssignJointColor(localJa, localJb, jt, pl);
                }

                graph.CompactAllJoints();

                if (solveData.GraphPtr != 0)
                    *(IslandConstraintGraph*)solveData.GraphPtr = graph;

                // ── Phase 3: Prepare — 为每个颜色打包 ContactConstraintFPW4 ──
                var ctx = new ContactSolverContext
                {
                    BodyStates = BodyStates,
                    BodySims = BodySims,
                    EntityToSim = EntityToSim,
                    Graph = (IslandConstraintGraph*)solveData.GraphPtr,
                    Contacts = ContactStore,
                    InvH = InvH,
                    H = H,
                    ContactSoftness = ContactSoftness,
                    StaticSoftness = StaticSoftness,
                    JointSoftness = JointSoftness,
                    PushOutVelocity = PushOutVelocity,
                    RestitutionThreshold = RestitutionThreshold,
                    SimStartIndex = simStart,
                    SimBodyCount = simCount,
                    BodyCount = TotalBodyCount,
                    ActiveColorCount = graph.ActiveColorCount,
                    EnableWarmStarting = EnableWarmStarting,
                    BodyCold = BodyCold,
                    EntityStore = EntityStore,
                    Archetypes = Archetypes,
                    TransformBitIndex = TransformBitIndex,
                    JointStore = JointStorePtr,
                    BodyMassRevisions = BodyMassRevisions,
                    BodyMassRevisionCapacity = BodyMassRevisionCapacity,
                };

                for (int c = 0; c < graph.ActiveColorCount; c++)
                {
                    ref GraphColor color = ref graph.Colors[c];
                    int colorContactCount = color.ContactIndices.Length;
                    if (colorContactCount == 0) continue;

                    color.ContactConstraints.Clear();
                    int fpw4Count = (colorContactCount + 3) / 4;
                    color.ContactConstraints.ResizeUninitialized(fpw4Count);

                    var contactIds = (int*)color.ContactIndices.GetUnsafeReadOnlyPtr();
                    var constraints = (ContactConstraintFPW4*)color.ContactConstraints.GetUnsafePtr();

                    for (int block = 0; block < fpw4Count; block++)
                    {
                        int baseIdx = block * 4;
                        int id0 = contactIds[baseIdx];
                        int id1 = baseIdx + 1 < colorContactCount ? contactIds[baseIdx + 1] : -1;
                        int id2 = baseIdx + 2 < colorContactCount ? contactIds[baseIdx + 2] : -1;
                        int id3 = baseIdx + 3 < colorContactCount ? contactIds[baseIdx + 3] : -1;
                        int* laneIds = stackalloc int[4];
                        laneIds[0] = id0;
                        laneIds[1] = id1;
                        laneIds[2] = id2;
                        laneIds[3] = id3;
                        ContactSolverFunc.PrepareContactFPW4(in ctx, ref constraints[block],
                            laneIds, ctx.Contacts);
                    }
                }

                // Overflow 颜色: 标量 Prepare
                {
                    ref GraphColor overflow = ref graph.Colors[IslandConstraintGraph.OverflowIndex];
                    int ovfCount = overflow.ContactIndices.Length;
                    if (ovfCount > 0)
                    {
                        overflow.OverflowConstraints.Clear();
                        overflow.OverflowConstraints.ResizeUninitialized(ovfCount);
                        var ovfIds = (int*)overflow.ContactIndices.GetUnsafeReadOnlyPtr();
                        var ovfConstraints = (ContactConstraint*)overflow.OverflowConstraints.GetUnsafePtr();

                        for (int oi = 0; oi < ovfCount; oi++)
                            ContactSolverFunc.PrepareContactScalar(in ctx, ref ovfConstraints[oi],
                                ovfIds[oi], ctx.Contacts);
                    }
                }

                JointSolverFunc.PrepareJointsForIsland(ref ctx, (IslandConstraintGraph*)solveData.GraphPtr,
                    simStart, InvH);
            }
        }
    }
}
