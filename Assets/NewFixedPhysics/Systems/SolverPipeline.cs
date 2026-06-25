// Extracted from PhysicsSystemGroup.cs.

using System.Diagnostics;
using System.Threading;
using CustomECS;
using Unity.Burst;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;

namespace CustomECS.Physics
{
    // ╔═══════════════════════════════════════════════════════════════════════╗
    // ║ SolverPipeline — #04-#09 求解管线编排 (全链式 0 Complete)             ║
    // ║ 计划: eliminate_preparehandle_complete_4ca675ee.plan.md              ║
    // ║ 文档: Docs/Modules/Infrastructure/PhysicsSystemGroup.md §求解阶段   ║
    // ║ 功能: Gather → ConstraintPrepareJob(IJob) → IslandBatchSolverJob    ║
    // ║       → ScatterFinalizeJob                                          ║
    // ║ 同步: #04-#09 全链式 0 Complete。awakeIds/islandToSimStart 使用     ║
    // ║       Allocator.TempJob, 在 Complete② 后释放。                      ║
    // ╚═══════════════════════════════════════════════════════════════════════╝

    /// <summary>
    /// 求解管线 (#04-#09, 全链式 0 Complete)。
    /// <para>PhysicsSystemGroup.md §3 求解阶段。</para>
    /// <para>JobHandle 链: ClearJob → SortJob → GatherFromChainJob → ConstraintPrepareJob(IJob)
    /// → IslandBatchSolverJob(IJobParallelFor) → ScatterFinalizeJob(IJobParallelFor)。</para>
    /// <para>返回 scatterHandle (不在内部 Complete): Zone C 从此句柄链式延续。</para>
    /// <para>统一 fused 路径: 所有 awake island 走 IslandBatchSolverJob, batchSize = 1。
    /// 主线程无需读 GraphPtr/SolveData 做岛分类 — 调度参数全部在 Prepare 前已知。</para>
    /// <para>#09 ScatterFinalizeJob (IJobParallelFor): SoA→ECS + ChunkRefitDirtyFlags 标记。</para>
    /// </summary>
    public static unsafe class SolverPipeline
    {
        /// <summary>
        /// 执行 #04-#09 全求解管线 (0 Complete)。
        /// <para>#04 Gather: ClearEntityToSim → IslandSort → GatherFromChainJob (链式)</para>
        /// <para>#05 ConstraintPrepareJob (IJob): gatherHandle → prepareHandle (链式)</para>
        /// <para>#06-#08 IslandBatchSolverJob (IJobParallelFor): prepareHandle → storeHandle (链式)</para>
        /// <para>#09 ScatterFinalizeJob (IJobParallelFor): storeHandle → scatterHandle (链式)</para>
        /// </summary>
        /// <returns>Scatter 句柄 (Zone C 从此延续); default 表示无工作 (0 awake islands)</returns>
        public static JobHandle Execute(ref PhysicsWorld world)
        {
            ref IslandStore islandStore = ref world.IslandStore;
            int awakeIslandCount = islandStore.AwakeIslands.Length;
            if (awakeIslandCount == 0)
            {
                world.SolverBodyCount = 0;
                return default;
            }

            // ═══════════════════════════════════════════════════════════════
            //  #04 Gather: ClearEntityToSim → IslandSort → GatherFromChainJob
            //  三 Job 全链式: clearHandle → sortHandle → gatherHandle。
            //  totalBodyCount + EnsureCapacity 在 Sort 前完成 (不依赖 Sort 结果)。
            //  gatherHandle 直接传入 ConstraintPrepareJob (IJob 链式依赖, 0 Complete)。
            // ═══════════════════════════════════════════════════════════════
            var clearJob = new ClearEntityToSimJob
            {
                EntityToSim = world.EntityToSim,
                MaxEntityCount = world.MaxEntityCapacity,
            };
            JobHandle clearHandle = clearJob.Schedule();

            // Allocator.TempJob: awakeIds/islandToSimStart 被 Sort/Gather/Prepare/Solver
            // 多个 Job 读取, 必须跨 Execute 调用存活, 在 Complete②后释放。
            int* awakeIds = (int*)UnsafeUtility.Malloc(
                sizeof(int) * awakeIslandCount, 64, Allocator.TempJob);
            Island* islands = (Island*)islandStore.Block.GetArrayRaw(0);

            int totalBodyCount = 0;
            for (int i = 0; i < awakeIslandCount; i++)
            {
                int id = islandStore.AwakeIslands[i].IslandId;
                awakeIds[i] = id;
                totalBodyCount += islands[id].BodyCount;
            }

            world.SolverBodyCount = totalBodyCount;

            if (totalBodyCount == 0)
            {
                UnsafeUtility.Free(awakeIds, Allocator.TempJob);
                return clearHandle;
            }

            islandStore.EnsureSolveDataCapacity(awakeIslandCount);
            world.BodyStateBlock.EnsureCapacity(totalBodyCount + 1);
            world.BodySimBlock.EnsureCapacity(totalBodyCount + 1);

            BodyStateSoA bodyStates = BodyStateSoA.FromBlock(ref world.BodyStateBlock);
            bodyStates.Count = totalBodyCount;
            BodySimSoA bodySims = BodySimSoA.FromBlock(ref world.BodySimBlock);
            bodySims.Count = totalBodyCount;

            int maxIslandCap = islandStore.Block.Capacity;
            int* islandToSimStart = (int*)UnsafeUtility.Malloc(
                sizeof(int) * maxIslandCap, 64, Allocator.TempJob);
            UnsafeUtility.MemClear(islandToSimStart, sizeof(int) * maxIslandCap);

            var sortJob = new IslandSortJob
            {
                AwakeIslandIds = awakeIds,
                AwakeIslandCount = awakeIslandCount,
                Islands = islands,
                SolveData = islandStore.SolveDataArray,
                IslandToSimStart = islandToSimStart,
            };
            JobHandle sortHandle = sortJob.Schedule(clearHandle);

            // ═══════════════════════════════════════════════════════════════
            //  #04 Gather Phase 3: GatherFromChainJob (IJob, island 链表遍历)
            //  链式调度: sortHandle → gatherHandle, 0 Complete。
            // ═══════════════════════════════════════════════════════════════
            int* islandNexts = (int*)world.BodyCold.GetArrayRaw(BodyColdFields.IslandNext);
            var gatherJob = new GatherFromChainJob
            {
                AwakeIslandIds = awakeIds,
                AwakeIslandCount = awakeIslandCount,
                Islands = islands,
                IslandToSimStart = islandToSimStart,
                IslandNexts = islandNexts,
                EntityStore = world.EntityStorePtr,
                Archetypes = world.ArchetypesPtr,
                Lookup = (GatherLookup*)UnsafeUtility.AddressOf(ref world.GatherLookupCache),
                DstSim = bodySims,
                DstState = bodyStates,
                EntityToSim = world.EntityToSim,
            };
            JobHandle gatherHandle = gatherJob.Schedule(sortHandle);

            // ═══════════════════════════════════════════════════════════════
            //  #05 ConstraintPrepareJob (IJob, 链式: gatherHandle → prepareHandle)
            //  全量 Job 化: RebuildAwakeJointRefs + per-island 图着色 + PreSolve
            //  + Contact/Joint Prepare。gatherHandle → prepareHandle, 0 Complete。
            // ═══════════════════════════════════════════════════════════════
            ref PhysicsSettings settings = ref world.Settings;
            int subStepCount = settings.SubStepCount;
            FP dt = settings.Dt;
            FP h = dt / (FP)subStepCount;

            FP maxLinVel = settings.MaxLinearVelocity;
            FP invH = FP.One / h;
            FP maxAngVel = FMath.Min(
                settings.MaxAngularVelocity,
                FP.FromRaw(FP.One.RawValue / 4) * invH
            );
            long maxLinVelSq = (maxLinVel * maxLinVel).RawValue;
            long maxAngVelSq = (maxAngVel * maxAngVel).RawValue;
            long diagnosticMaxVelocityAbsRaw = maxLinVel.RawValue * 4;
            long diagnosticMaxAngularVelocityAbsRaw = maxAngVel.RawValue * 4;
            long diagnosticMaxDeltaPositionAbsRaw = (maxLinVel * dt * (FP)4).RawValue;
            BodyStateDiagnosticBuffer* bodyStateDiagnostics = BodyStateDiagnostics.Allocate();

            JobHandle afterGatherDiagnosticHandle = ScheduleBodyStateDiagnosticJob(
                bodyStates,
                bodySims,
                bodyStateDiagnostics,
                BodyStateDiagnosticRecorder.StageAfterGather,
                -1,
                totalBodyCount,
                diagnosticMaxVelocityAbsRaw,
                diagnosticMaxAngularVelocityAbsRaw,
                diagnosticMaxDeltaPositionAbsRaw,
                gatherHandle);

            Softness contactSoftness = Softness.MakeSoft(settings.ContactHertz, settings.ContactDampingRatio, h);
            Softness staticSoftness = Softness.MakeSoft(
                (FP)2 * settings.ContactHertz, settings.ContactDampingRatio, h);
            Softness jointSoftness = Softness.MakeSoft(settings.JointHertz, settings.JointDampingRatio, h);

            var prepareJob = new ConstraintPrepareJob
            {
                SolveDataArray = islandStore.SolveDataArray,
                AwakeIslandIds = awakeIds,
                AwakeIslandCount = awakeIslandCount,
                Islands = islands,
                TotalBodyCount = totalBodyCount,

                ContactIslandNexts = (int*)world.ContactStore.Block.GetArrayRaw(ContactFields.IslandNext),
                ContactEdgeBodies  = (int*)world.ContactStore.Block.GetArrayRaw(ContactFields.EdgeBodies),
                ContactFlags       = (int*)world.ContactStore.Block.GetArrayRaw(ContactFields.Flags),
                ContactSetIndices  = (byte*)world.ContactStore.Block.GetArrayRaw(ContactFields.SetIndex),
                ContactPackedShapeIds = (int*)world.ContactStore.Block.GetArrayRaw(ContactFields.PackedShapeIds),
                ContactManifolds   = (Manifold*)world.ContactStore.Block.GetArrayRaw(ContactFields.Manifolds),

                HasPreSolve = world.PreSolveCallback.IsCreated,
                PreSolveCallback = world.PreSolveCallback,
                WorldIndex = settings.WorldIndex,

                EntityToSim = world.EntityToSim,
                EntityStore = world.EntityStorePtr,
                Archetypes = world.ArchetypesPtr,
                TransformBitIndex = world.GatherLookupCache.TransformBitIndex,

                BodyStates = bodyStates,
                BodySims = bodySims,
                ContactStore = (ContactStore*)UnsafeUtility.AddressOf(ref world.ContactStore),
                BodyCold = (SideStoreBlock*)UnsafeUtility.AddressOf(ref world.BodyCold),
                JointStorePtr = (JointStore*)UnsafeUtility.AddressOf(ref world.JointStore),
                BodyMassRevisions = world.BodyMassRevisions,
                BodyMassRevisionCapacity = world.MaxEntityCapacity,

                InvH = invH,
                H = h,
                ContactSoftness = contactSoftness,
                StaticSoftness = staticSoftness,
                JointSoftness = jointSoftness,
                PushOutVelocity = settings.ContactPushOutVelocity,
                RestitutionThreshold = settings.RestitutionThreshold,
                EnableWarmStarting = settings.EnableWarmStarting,
            };
            JobHandle prepareHandle = prepareJob.Schedule(afterGatherDiagnosticHandle);
            JobHandle afterPrepareDiagnosticHandle = ScheduleBodyStateDiagnosticJob(
                bodyStates,
                bodySims,
                bodyStateDiagnostics,
                BodyStateDiagnosticRecorder.StageAfterPrepare,
                -1,
                totalBodyCount,
                diagnosticMaxVelocityAbsRaw,
                diagnosticMaxAngularVelocityAbsRaw,
                diagnosticMaxDeltaPositionAbsRaw,
                prepareHandle);

            // ═══════════════════════════════════════════════════════════════
            //  #06-#08 IslandBatchSolverJob (IJobParallelFor, 统一 fused 路径)
            //  prepareHandle → storeHandle, 0 Complete。
            //  主线程无需读 GraphPtr/SolveData — 调度参数全部在 Prepare 前已知
            //  (awakeIslandCount, SolveDataArray 指针, SoA 指针, settings)。
            //  IslandBatchSolverJob.Execute(index) 运行时读 SolveDataArray[index],
            //  自动跳过 SimBodyCount==0 / GraphPtr==0 的 island。
            // ═══════════════════════════════════════════════════════════════
            JobHandle storeHandle = ScheduleAllIslandSolver(
                ref world, bodyStates, bodySims,
                islandStore.SolveDataArray,
                awakeIslandCount, totalBodyCount,
                ref settings,
                h, invH,
                contactSoftness, staticSoftness, jointSoftness,
                maxLinVel.RawValue, maxLinVelSq,
                maxAngVel.RawValue, maxAngVelSq,
                diagnosticMaxVelocityAbsRaw,
                diagnosticMaxAngularVelocityAbsRaw,
                diagnosticMaxDeltaPositionAbsRaw,
                bodyStateDiagnostics,
                afterPrepareDiagnosticHandle);

            // ═══════════════════════════════════════════════════════════════
            //  #09 ScatterFinalizeJob: SoA → ECS Chunks (IJobParallelFor)
            //  链式调度: storeHandle → scatterHandle。
            // ═══════════════════════════════════════════════════════════════
            int* archChunkBase;
            ScatterRotationDiagnosticBuffer* scatterRotationDiagnostics = null;
            JobHandle beforeScatterDiagnosticHandle = ScheduleBodyStateDiagnosticJob(
                bodyStates,
                bodySims,
                bodyStateDiagnostics,
                BodyStateDiagnosticRecorder.StageBeforeScatter,
                -1,
                totalBodyCount,
                diagnosticMaxVelocityAbsRaw,
                diagnosticMaxAngularVelocityAbsRaw,
                diagnosticMaxDeltaPositionAbsRaw,
                storeHandle);
            JobHandle scatterHandle = ScheduleScatterFinalizeJob(
                ref world, ref bodyStates, ref bodySims, totalBodyCount, beforeScatterDiagnosticHandle,
                scatterRotationDiagnostics,
                out archChunkBase);

            // 暂存 TempJob 指针: 调用方在 Complete② 后通过 ReleaseSolverTempData 释放
            world.SolverTempAwakeIslandIds = (long)awakeIds;
            world.SolverTempIslandToSimStart = (long)islandToSimStart;
            world.SolverTempArchChunkBase = (long)archChunkBase;
            world.SolverTempScatterRotationDiagnostics = 0;
            world.SolverTempBodyStateDiagnostics = (long)bodyStateDiagnostics;

            return scatterHandle;
        }

        /// <summary>
        /// Post-CCD 清零 IsSpeedCapped 标志。在 #10 CCD 完成后、#11 BVHRefit 前调用。
        /// <para>功能: 为下帧 IntegrateVelocities 重新判定做准备, 防止 stale 标志影响 CCD 决策。</para>
        /// <para>接收上游 dependency (ccdHandle), 返回清零 Job 句柄, 无内部 Complete。</para>
        /// </summary>
        /// <param name="world">物理世界引用</param>
        /// <param name="dependency">上游依赖句柄 (#10 CCD 完成)</param>
        /// <returns>ClearSpeedFlagsJob 完成句柄</returns>
        public static JobHandle ClearSpeedFlags(ref PhysicsWorld world, JobHandle dependency)
        {
            BodySimSoA bodySims = BodySimSoA.FromBlock(ref world.BodySimBlock);
            int totalBodyCount = world.SolverBodyCount;
            if (totalBodyCount <= 0) return dependency;

            var clearJob = new ClearSpeedFlagsJob
            {
                IsSpeedCapped = bodySims.IsSpeedCapped + 1,
            };
            return clearJob.Schedule(totalBodyCount, 128, dependency);
        }

        /// <summary>
        /// #04 Gather Phase 3 简化实现: 遍历 AwakeIslands body 链表, 将数据拷贝到 island-segmented SoA。
        /// <para>通过 BodyCold 的 island body 链表遍历每个 island 的 body,
        /// 使用 EntityStore 定位各 body 所在 Chunk, 读取 SoA 列数据写入密集 SoA。</para>
        /// <para>完整版将改为 ECS Chunk 并行遍历 + per-island atomic counter (GatherCopyJob)。</para>
        /// </summary>
        private static void GatherFromIslandBodyLists(
            ref PhysicsWorld world, ref IslandStore islandStore,
            Island* islands, int* awakeIds, int awakeIslandCount,
            int* islandToSimStart,
            ref BodyStateSoA bodyStates, ref BodySimSoA bodySims)
        {
            int* islandNexts = (int*)world.BodyCold.GetArrayRaw(BodyColdFields.IslandNext);
            EntityStore* entityStore = world.EntityStorePtr;
            Archetype* archetypes = world.ArchetypesPtr;

            for (int i = 0; i < awakeIslandCount; i++)
            {
                int islandId = awakeIds[i];
                int simStart = islandToSimStart[islandId];
                int localOffset = 0;

                int bodyEntityId = islands[islandId].HeadBody;
                while (bodyEntityId != -1)
                {
                    int simIndex = simStart + localOffset;

                    // EntityStore 定位: entityIndex → (Archetype, Chunk, Row)
                    EntityInfo* info = entityStore->GetInfoUnchecked(bodyEntityId);
                    Archetype* arch = &archetypes[info->ArchetypeIndex];
                    byte* chunkBuf = arch->GetChunk(info->ChunkIndex).Buffer;
                    int row = info->RowInChunk;

                    // 解析 SoA 列指针 (同 FatAABBComputeJob 模式)
                    int xfLocal = arch->GetComponentLocalIndex(world.GatherLookupCache.TransformBitIndex);
                    int xfField = arch->FieldStartIndices[xfLocal];
                    long* colPosX = (long*)(chunkBuf + arch->FieldOffsets[xfField + 0]);
                    long* colPosY = (long*)(chunkBuf + arch->FieldOffsets[xfField + 1]);
                    long* colRotC = (long*)(chunkBuf + arch->FieldOffsets[xfField + 2]);
                    long* colRotS = (long*)(chunkBuf + arch->FieldOffsets[xfField + 3]);

                    int motLocal = arch->GetComponentLocalIndex(world.GatherLookupCache.MotionBitIndex);
                    int motField = arch->FieldStartIndices[motLocal];
                    long* colLinVelX  = (long*)(chunkBuf + arch->FieldOffsets[motField + 0]);
                    long* colLinVelY  = (long*)(chunkBuf + arch->FieldOffsets[motField + 1]);
                    long* colAngVel   = (long*)(chunkBuf + arch->FieldOffsets[motField + 2]);
                    long* colGravity  = (long*)(chunkBuf + arch->FieldOffsets[motField + 3]);

                    int mpLocal = arch->GetComponentLocalIndex(world.GatherLookupCache.MassPropsBitIndex);
                    int mpField = arch->FieldStartIndices[mpLocal];
                    long* colInvMass  = (long*)(chunkBuf + arch->FieldOffsets[mpField + 0]);
                    long* colInvI     = (long*)(chunkBuf + arch->FieldOffsets[mpField + 1]);
                    long* colLinDamp  = (long*)(chunkBuf + arch->FieldOffsets[mpField + 2]);
                    long* colAngDamp  = (long*)(chunkBuf + arch->FieldOffsets[mpField + 3]);

                    int faLocal = arch->GetComponentLocalIndex(world.GatherLookupCache.ForceAccumBitIndex);
                    int faField = arch->FieldStartIndices[faLocal];
                    long* colForceX = (long*)(chunkBuf + arch->FieldOffsets[faField + 0]);
                    long* colForceY = (long*)(chunkBuf + arch->FieldOffsets[faField + 1]);
                    long* colTorque = (long*)(chunkBuf + arch->FieldOffsets[faField + 2]);

                    // PhysBodyState 是 AoS 32B 结构体, 使用 ComponentOffsets (非 FieldOffsets)
                    int bsLocal = arch->GetComponentLocalIndex(world.GatherLookupCache.BodyStateBitIndex);
                    PhysBodyState* bodyStateArr = (PhysBodyState*)(chunkBuf + arch->ComponentOffsets[bsLocal]);

                    // BodySimSoA 写入
                    bodySims.PosX[simIndex]         = colPosX[row];
                    bodySims.PosY[simIndex]         = colPosY[row];
                    bodySims.RotC[simIndex]         = colRotC[row];
                    bodySims.RotS[simIndex]         = colRotS[row];
                    bodySims.InvMass[simIndex]      = colInvMass[row];
                    bodySims.InvInertia[simIndex]   = colInvI[row];
                    bodySims.LinDamping[simIndex]   = colLinDamp[row];
                    bodySims.AngDamping[simIndex]   = colAngDamp[row];
                    bodySims.GravityScale[simIndex] = colGravity[row];
                    bodySims.ForceX[simIndex]       = colForceX[row];
                    bodySims.ForceY[simIndex]       = colForceY[row];
                    bodySims.Torque[simIndex]       = colTorque[row];
                    bodySims.Flags[simIndex]        = bodyStateArr[row].Flags;
                    bodySims.IsSpeedCapped[simIndex]= 0;
                    bodySims.SimToEntity[simIndex]  = bodyEntityId;

                    // BodyStateSoA 写入 (速度初始化 + delta 清零)
                    bodyStates.VelocityX[simIndex]       = colLinVelX[row];
                    bodyStates.VelocityY[simIndex]       = colLinVelY[row];
                    bodyStates.AngularVelocity[simIndex] = colAngVel[row];
                    bodyStates.DeltaPositionX[simIndex]  = 0;
                    bodyStates.DeltaPositionY[simIndex]  = 0;
                    bodyStates.DeltaRotationC[simIndex]  = FP.One.RawValue;
                    bodyStates.DeltaRotationS[simIndex]  = 0;

                    // EntityToSim 映射
                    world.EntityToSim[bodyEntityId] = simIndex;

                    localOffset++;
                    bodyEntityId = islandNexts[bodyEntityId];
                }
            }
        }

        static JobHandle ScheduleBodyStateDiagnosticJob(
            BodyStateSoA bodyStates,
            BodySimSoA bodySims,
            BodyStateDiagnosticBuffer* diagnostics,
            int stage,
            int subStep,
            int totalBodyCount,
            long maxVelocityAbsRaw,
            long maxAngularVelocityAbsRaw,
            long maxDeltaPositionAbsRaw,
            JobHandle dependency)
        {
            if (diagnostics == null || totalBodyCount <= 0)
                return dependency;

            var job = new BodyStateDiagnosticJob
            {
                BodyStates = bodyStates,
                BodySims = bodySims,
                Diagnostics = diagnostics,
                Stage = stage,
                SubStep = subStep,
                MaxVelocityAbsRaw = maxVelocityAbsRaw,
                MaxAngularVelocityAbsRaw = maxAngularVelocityAbsRaw,
                MaxDeltaPositionAbsRaw = maxDeltaPositionAbsRaw,
            };
            return job.Schedule(totalBodyCount, 128, dependency);
        }

        /// <summary>
        /// #09 Scatter: 调度 ScatterFinalizeJob 将 TGS 结果写回 ECS Chunks。
        /// <para>delta → Transform (质心换算) + 速度回写 + Force/Torque 清零。</para>
        /// <para>同时嵌入 ChunkRefitDirtyFlags 标记: 若 |deltaPos|² &gt; HalfMarginSq
        /// 则 Interlocked.Or 标记所在 Chunk, 供 #11 BVHRefit Phase R1 跳过静默 Chunk。</para>
        /// <para>dirty flag 使用 per-Archetype chunk 偏移表 (ArchChunkBase) 将 archetype-local
        /// ChunkIndex 转换为全局索引, 与 BVHRefit SchedulePhaseR1 的 GlobalChunkIndex 一致。</para>
        /// <para>文档: PhysicsSystemGroup.md §3 #09 + BVHRefitSystem.md §3.1</para>
        /// </summary>
        /// <param name="world">物理世界引用</param>
        /// <param name="bodyStates">求解器状态 SoA (含 DeltaPos/Vel)</param>
        /// <param name="bodySims">求解器 Body 描述 SoA (含 SimToEntity)</param>
        /// <param name="totalBodyCount">有效 body 数量 (不含 index 0 哨兵)</param>
        /// <param name="dependency">输入依赖句柄</param>
        /// <returns>Scatter Job 完成句柄</returns>
        /// <summary>
        /// 调度 ScatterFinalizeJob 并返回 (JobHandle, archChunkBase 指针)。
        /// <para>archChunkBase 使用 Allocator.TempJob 分配, 调用方必须在 Complete 后释放。</para>
        /// <para>不能使用 stackalloc: Job 在 worker 线程延迟执行, 栈帧已失效。</para>
        /// </summary>
        private static JobHandle ScheduleScatterFinalizeJob(
            ref PhysicsWorld world,
            ref BodyStateSoA bodyStates, ref BodySimSoA bodySims,
            int totalBodyCount,
            JobHandle dependency,
            ScatterRotationDiagnosticBuffer* scatterRotationDiagnostics,
            out int* outArchChunkBase)
        {
            int archCount = world.ArchetypeCount;
            int xfBitIndex = world.GatherLookupCache.TransformBitIndex;
            int* archChunkBase = (int*)UnsafeUtility.Malloc(
                sizeof(int) * archCount, 64, Allocator.TempJob);
            int globalOffset = 0;
            for (int ai = 0; ai < archCount; ai++)
            {
                Archetype* arch = &world.ArchetypesPtr[ai];
                bool participates = arch->Signature.Has(xfBitIndex) && arch->CompanionSlotCount > 0;
                archChunkBase[ai] = participates ? globalOffset : -1;
                if (participates)
                    globalOffset += arch->ChunkCount;
            }
            outArchChunkBase = archChunkBase;

            var job = new ScatterFinalizeJob
            {
                EntityStore = world.EntityStorePtr,
                Archetypes = world.ArchetypesPtr,
                TransformBitIndex = world.GatherLookupCache.TransformBitIndex,
                MotionBitIndex = world.GatherLookupCache.MotionBitIndex,
                ForceAccumBitIndex = world.GatherLookupCache.ForceAccumBitIndex,
                LocalCenterX = (long*)world.BodyCold.GetArrayRaw(BodyColdFields.LocalCenterX),
                LocalCenterY = (long*)world.BodyCold.GetArrayRaw(BodyColdFields.LocalCenterY),
                BodyStates = bodyStates,
                BodySims = bodySims,
                DirtyFlags = world.RefitDirtyFlags.Flags,
                HalfMarginSq = world.RefitDirtyFlags.HalfMarginSq,
                ArchChunkBase = archChunkBase,
                RotationDiagnostics = scatterRotationDiagnostics,
            };
            return job.Schedule(totalBodyCount, 64, dependency);
        }

        /// <summary>
        /// 调度统一 island fused solver (IslandBatchSolverJob)。返回 JobHandle, 不 Complete。
        /// <para>所有 awake island 统一走 fused path, batchSize = 1 (每 island 独立 worker)。</para>
        /// <para>链式依赖: prepareHandle → storeHandle, 消除 prepareHandle.Complete()。</para>
        /// </summary>
        /// <param name="world">物理世界</param>
        /// <param name="bodyStates">BodyStateSoA 视图</param>
        /// <param name="bodySims">BodySimSoA 视图</param>
        /// <param name="solveDataArray">solve data 数组</param>
        /// <param name="awakeIslandCount">awake island 数量</param>
        /// <param name="totalBodyCount">全局 body 总数</param>
        /// <param name="settings">物理设置</param>
        /// <param name="h">子步时间</param>
        /// <param name="invH">子步逆时间</param>
        /// <param name="contactSoftness">dynamic-dynamic softness</param>
        /// <param name="staticSoftness">dynamic-static softness</param>
        /// <param name="jointSoftness">joint softness</param>
        /// <param name="maxLinVel">最大线速度</param>
        /// <param name="maxLinVelSq">最大线速度平方</param>
        /// <param name="maxAngVel">最大角速度</param>
        /// <param name="maxAngVelSq">最大角速度平方</param>
        /// <param name="dependency">输入依赖 (prepareHandle)</param>
        /// <returns>Job 完成句柄 (不含 Complete)</returns>
        private static unsafe JobHandle ScheduleAllIslandSolver(
            ref PhysicsWorld world,
            BodyStateSoA bodyStates,
            BodySimSoA bodySims,
            IslandSolveData* solveDataArray,
            int awakeIslandCount,
            int totalBodyCount,
            ref PhysicsSettings settings,
            FP h, FP invH,
            Softness contactSoftness, Softness staticSoftness, Softness jointSoftness,
            long maxLinVel, long maxLinVelSq,
            long maxAngVel, long maxAngVelSq,
            long diagnosticMaxVelocityAbsRaw,
            long diagnosticMaxAngularVelocityAbsRaw,
            long diagnosticMaxDeltaPositionAbsRaw,
            BodyStateDiagnosticBuffer* bodyStateDiagnostics,
            JobHandle dependency)
        {
            if (awakeIslandCount == 0) return dependency;

            var job = new IslandBatchSolverJob
            {
                AwakeIslandCount = awakeIslandCount,
                SolveDataArray = solveDataArray,
                BodyStates = bodyStates,
                BodySims = bodySims,
                EntityToSim = world.EntityToSim,
                Contacts = (ContactStore*)UnsafeUtility.AddressOf(ref world.ContactStore),
                BodyCold = (SideStoreBlock*)UnsafeUtility.AddressOf(ref world.BodyCold),
                EntityStore = world.EntityStorePtr,
                Archetypes = world.ArchetypesPtr,
                TransformBitIndex = world.GatherLookupCache.TransformBitIndex,
                EnableStageBSimd = JointSolveSIMD.EnableStageBSimd,
                JointStore = (JointStore*)UnsafeUtility.AddressOf(ref world.JointStore),
                BodyMassRevisions = world.BodyMassRevisions,
                BodyMassRevisionCapacity = world.MaxEntityCapacity,
                SubStepCount = settings.SubStepCount,
                EnableWarmStarting = settings.EnableWarmStarting,
                HRaw = h.RawValue,
                InvHRaw = invH.RawValue,
                GravityRawX = settings.Gravity.X.RawValue,
                GravityRawY = settings.Gravity.Y.RawValue,
                MaxLinVelRaw = maxLinVel,
                MaxLinVelSqRaw = maxLinVelSq,
                MaxAngVelRaw = maxAngVel,
                MaxAngVelSqRaw = maxAngVelSq,
                DiagnosticMaxVelocityAbsRaw = diagnosticMaxVelocityAbsRaw,
                DiagnosticMaxAngularVelocityAbsRaw = diagnosticMaxAngularVelocityAbsRaw,
                DiagnosticMaxDeltaPositionAbsRaw = diagnosticMaxDeltaPositionAbsRaw,
                StateDiagnostics = bodyStateDiagnostics,
                ContactSoftness = contactSoftness,
                StaticSoftness = staticSoftness,
                JointSoftness = jointSoftness,
                PushOutVelocityRaw = settings.ContactPushOutVelocity.RawValue,
                RestitutionThresholdRaw = settings.RestitutionThreshold.RawValue,
                TotalBodyCount = totalBodyCount,
            };

            return job.Schedule(awakeIslandCount, 1, dependency);
        }
    }

    // ═══════════════════════════════════════════════════════════════════════════
    //  ScatterFinalizeJob — #09 FinalizePositions (IJobParallelFor)
    //  计划: impl-systems — PhysicsSystemGroup.md §3 #09
    //  文档: Docs/Modules/Infrastructure/PhysicsSystemGroup.md §4 调度模式汇总表
    //  功能: SoA (BodyStateSoA/BodySimSoA) → ECS Chunks
    //        delta→Transform (质心换算) + 速度回写 + Force 清零
    //        + ChunkRefitDirtyFlags 标记 (BVHRefitSystem.md §3.1)
    // ═══════════════════════════════════════════════════════════════════════════

    /// <summary>
    /// #09 FinalizePositions Scatter Job。将 TGS 求解结果从 SoA 写回 ECS Chunks。
    /// <para>IJobParallelFor 范围 [0, totalBodyCount), 映射到 simIndex [1, totalBodyCount]。</para>
    /// <para>每个 body:</para>
    /// <para>  ① delta → 新质心 → 质心→原点换算 → PhysTransform 写回</para>
    /// <para>  ② 速度写回 PhysMotion (GravityScale 不变)</para>
    /// <para>  ③ PhysForceAccum 清零</para>
    /// <para>  ④ ChunkRefitDirtyFlags: 若 |deltaPos|² &gt; HalfMarginSq,
    ///         Interlocked.Or 标记 Chunk dirty (BVHRefitSystem.md §3.1, ~5 cycle/body ALU 填充)</para>
    /// <para>线程安全: 不同 simIndex 写不同 entity 的 Chunk Row (不重叠);
    ///   DirtyFlags 用 Interlocked.Or (同 Chunk 多 body 可并发标记)。</para>
    /// </summary>
    [BurstCompile]
    public unsafe struct ScatterFinalizeJob : IJobParallelFor
    {
        /// <summary>EntityStore 指针 (定位 entity → Archetype/Chunk/Row)</summary>
        [NativeDisableUnsafePtrRestriction] public EntityStore* EntityStore;

        /// <summary>Archetype 数组指针</summary>
        [NativeDisableUnsafePtrRestriction] public Archetype* Archetypes;

        public int TransformBitIndex;
        public int MotionBitIndex;
        public int ForceAccumBitIndex;

        /// <summary>BodyCold LocalCenterX SoA (per-entity, Q31.32)</summary>
        [ReadOnly] [NativeDisableUnsafePtrRestriction] public long* LocalCenterX;

        /// <summary>BodyCold LocalCenterY SoA (per-entity, Q31.32)</summary>
        [ReadOnly] [NativeDisableUnsafePtrRestriction] public long* LocalCenterY;

        /// <summary>求解器状态 SoA (DeltaPos, Velocity 等)</summary>
        [ReadOnly] public BodyStateSoA BodyStates;

        /// <summary>求解器 Body 描述 SoA (PosX/Y, RotC/S, SimToEntity 等)</summary>
        public BodySimSoA BodySims;

        /// <summary>per-Chunk dirty 标记数组 (Interlocked.Or 写入, 全局索引)</summary>
        [NativeDisableUnsafePtrRestriction] public int* DirtyFlags;

        /// <summary>阈值: (FatMargin/2)² (Q31.32 RawValue), 超过则标记 Chunk dirty</summary>
        public long HalfMarginSq;

        /// <summary>
        /// per-Archetype chunk 偏移表 [ArchetypeCount]。
        /// <para>ArchChunkBase[ai] = archetype ai 的首个 chunk 在 DirtyFlags 中的全局起始偏移;
        /// -1 表示该 archetype 无 CompanionSlot (无 shape), 不参与 dirty flag 方案。</para>
        /// <para>全局索引 = ArchChunkBase[archetypeIndex] + chunkIndex (仅 baseOff &gt;= 0 时有效)。</para>
        /// <para>与 BVHRefitSystem.SchedulePhaseR1 的 GlobalChunkIndex 枚举一致。</para>
        /// </summary>
        [ReadOnly] [NativeDisableUnsafePtrRestriction] public int* ArchChunkBase;

        [NativeDisableUnsafePtrRestriction] public ScatterRotationDiagnosticBuffer* RotationDiagnostics;

        /// <summary>
        /// 处理单个 body 的 Scatter: SoA delta → ECS Transform/Velocity + Force 清零 + dirty 标记。
        /// <para>index 范围 [0, totalBodyCount), 映射到 simIndex = index + 1 (跳过 index 0 哨兵)。</para>
        /// </summary>
        public void Execute(int index)
        {
            int simIndex = index + 1;
            int entityIndex = BodySims.SimToEntity[simIndex];
            if (entityIndex < 0) return;

            EntityInfo* info = EntityStore->GetInfoUnchecked(entityIndex);
            Archetype* arch = &Archetypes[info->ArchetypeIndex];
            byte* chunkBuf = arch->GetChunk(info->ChunkIndex).Buffer;
            int row = info->RowInChunk;

            long dx = BodyStates.DeltaPositionX[simIndex];
            long dy = BodyStates.DeltaPositionY[simIndex];

            FP cx = FP.FromRaw(BodySims.PosX[simIndex]) + FP.FromRaw(dx);
            FP cy = FP.FromRaw(BodySims.PosY[simIndex]) + FP.FromRaw(dy);

            FP oldC = FP.FromRaw(BodySims.RotC[simIndex]);
            FP oldS = FP.FromRaw(BodySims.RotS[simIndex]);
            FP dC = FP.FromRaw(BodyStates.DeltaRotationC[simIndex]);
            FP dS = FP.FromRaw(BodyStates.DeltaRotationS[simIndex]);

            FP newC = dC * oldC - dS * oldS;
            FP newS = dS * oldC + dC * oldS;
            FP composedC = newC;
            FP composedS = newS;
            Rot newRot = FMath.NormalizeRot(new Rot(newC, newS));
            newC = newRot.C;
            newS = newRot.S;

            if (RotationDiagnostics != null)
            {
                int rotationReasonFlags = 0;
                FP oldLenSq;
                FP deltaLenSq;
                FP composedLenSq;
                FP finalLenSq;
                if (IsScatterRotationSuspicious(oldC, oldS, out oldLenSq))
                    rotationReasonFlags |= ScatterRotationDiagnostics.ReasonOld;
                if (IsScatterRotationSuspicious(dC, dS, out deltaLenSq))
                    rotationReasonFlags |= ScatterRotationDiagnostics.ReasonDelta;
                if (IsScatterRotationSuspicious(composedC, composedS, out composedLenSq))
                    rotationReasonFlags |= ScatterRotationDiagnostics.ReasonComposed;
                if (IsScatterRotationSuspicious(newC, newS, out finalLenSq))
                    rotationReasonFlags |= ScatterRotationDiagnostics.ReasonFinal;

                if (rotationReasonFlags != 0)
                {
                    RecordScatterRotationDiagnostic(
                        rotationReasonFlags,
                        entityIndex,
                        simIndex,
                        info->ArchetypeIndex,
                        info->ChunkIndex,
                        row,
                        oldC.RawValue,
                        oldS.RawValue,
                        oldLenSq.RawValue,
                        dC.RawValue,
                        dS.RawValue,
                        deltaLenSq.RawValue,
                        composedC.RawValue,
                        composedS.RawValue,
                        composedLenSq.RawValue,
                        newC.RawValue,
                        newS.RawValue,
                        finalLenSq.RawValue,
                        cx.RawValue,
                        cy.RawValue,
                        dx,
                        dy,
                        BodyStates.AngularVelocity[simIndex]);
                }
            }

            FP lcx = FP.FromRaw(LocalCenterX[entityIndex]);
            FP lcy = FP.FromRaw(LocalCenterY[entityIndex]);
            FP rotLcX = newC * lcx - newS * lcy;
            FP rotLcY = newS * lcx + newC * lcy;
            FP posX = cx - rotLcX;
            FP posY = cy - rotLcY;

            // PhysTransform SoA 写回
            int xfLocal = arch->GetComponentLocalIndex(TransformBitIndex);
            int xfField = arch->FieldStartIndices[xfLocal];
            long* dstPosX = (long*)(chunkBuf + arch->FieldOffsets[xfField + 0]);
            long* dstPosY = (long*)(chunkBuf + arch->FieldOffsets[xfField + 1]);
            long* dstRotC = (long*)(chunkBuf + arch->FieldOffsets[xfField + 2]);
            long* dstRotS = (long*)(chunkBuf + arch->FieldOffsets[xfField + 3]);
            dstPosX[row] = posX.RawValue;
            dstPosY[row] = posY.RawValue;
            dstRotC[row] = newC.RawValue;
            dstRotS[row] = newS.RawValue;

            // PhysMotion SoA 写回 (速度; GravityScale 不变)
            int motLocal = arch->GetComponentLocalIndex(MotionBitIndex);
            int motField = arch->FieldStartIndices[motLocal];
            long* dstLinVelX = (long*)(chunkBuf + arch->FieldOffsets[motField + 0]);
            long* dstLinVelY = (long*)(chunkBuf + arch->FieldOffsets[motField + 1]);
            long* dstAngVel  = (long*)(chunkBuf + arch->FieldOffsets[motField + 2]);
            dstLinVelX[row] = BodyStates.VelocityX[simIndex];
            dstLinVelY[row] = BodyStates.VelocityY[simIndex];
            dstAngVel[row]  = BodyStates.AngularVelocity[simIndex];

            // PhysForceAccum SoA 清零
            int faLocal = arch->GetComponentLocalIndex(ForceAccumBitIndex);
            int faField = arch->FieldStartIndices[faLocal];
            long* dstForceX = (long*)(chunkBuf + arch->FieldOffsets[faField + 0]);
            long* dstForceY = (long*)(chunkBuf + arch->FieldOffsets[faField + 1]);
            long* dstTorque = (long*)(chunkBuf + arch->FieldOffsets[faField + 2]);
            dstForceX[row] = 0;
            dstForceY[row] = 0;
            dstTorque[row] = 0;

            // ── ChunkRefitDirtyFlags 标记 (BVHRefitSystem.md §3.1) ──
            // DeltaPos 已在寄存器中, displacementSq 计算 ~5 cycle ALU 填充。
            // Q31.32 × Q31.32 → Q31.32 (Burst 生成 smull+shift, 无溢出)。
            // 超过 halfMarginSq → 该 Chunk 需要 #11 BVHRefit Phase R1 扫描。
            FP fpDx = FP.FromRaw(dx);
            FP fpDy = FP.FromRaw(dy);
            long displacementSq = (fpDx * fpDx + fpDy * fpDy).RawValue;

            if (displacementSq > HalfMarginSq)
            {
                int baseOff = ArchChunkBase[info->ArchetypeIndex];
                // baseOff == -1 表示该 archetype 无 CompanionSlot (无 shape),
                // 不参与 BVH dirty flag 方案, 跳过标记
                if (baseOff >= 0)
                {
                    int globalChunkIdx = baseOff + info->ChunkIndex;
                    int oldValue;
                    int newValue;
                    do
                    {
                        oldValue = DirtyFlags[globalChunkIdx];
                        newValue = oldValue | 1;
                    }
                    while (Interlocked.CompareExchange(ref DirtyFlags[globalChunkIdx], newValue, oldValue) != oldValue);
                }
            }
        }

        static bool IsScatterRotationSuspicious(FP c, FP s, out FP lenSq)
        {
            lenSq = c * c + s * s;
            FP diff = lenSq > FP.One ? lenSq - FP.One : FP.One - lenSq;
            return diff > FP.EN2;
        }

        void RecordScatterRotationDiagnostic(
            int reasonFlags,
            int entityIndex,
            int simIndex,
            int archetypeIndex,
            int chunkIndex,
            int row,
            long oldRotC,
            long oldRotS,
            long oldLenSq,
            long deltaRotC,
            long deltaRotS,
            long deltaLenSq,
            long composedRotC,
            long composedRotS,
            long composedLenSq,
            long finalRotC,
            long finalRotS,
            long finalLenSq,
            long posX,
            long posY,
            long deltaPosX,
            long deltaPosY,
            long angularVelocity)
        {
            if (RotationDiagnostics == null)
                return;

            int index = Interlocked.Increment(ref RotationDiagnostics->Count) - 1;
            if (index >= RotationDiagnostics->Capacity)
            {
                Interlocked.Increment(ref RotationDiagnostics->Dropped);
                return;
            }

            RotationDiagnostics->Records[index] = new ScatterRotationDiagnosticRecord
            {
                ReasonFlags = reasonFlags,
                EntityIndex = entityIndex,
                SimIndex = simIndex,
                ArchetypeIndex = archetypeIndex,
                ChunkIndex = chunkIndex,
                Row = row,
                OldRotC = oldRotC,
                OldRotS = oldRotS,
                OldLenSq = oldLenSq,
                DeltaRotC = deltaRotC,
                DeltaRotS = deltaRotS,
                DeltaLenSq = deltaLenSq,
                ComposedRotC = composedRotC,
                ComposedRotS = composedRotS,
                ComposedLenSq = composedLenSq,
                FinalRotC = finalRotC,
                FinalRotS = finalRotS,
                FinalLenSq = finalLenSq,
                PosX = posX,
                PosY = posY,
                DeltaPosX = deltaPosX,
                DeltaPosY = deltaPosY,
                AngularVelocity = angularVelocity
            };
        }
    }
}
