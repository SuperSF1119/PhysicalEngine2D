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
    /// <summary>
    /// BroadPhase 调度器。负责 Pre-A → Phase A → Post-A → Phase B 全链路。
    /// <para>Pre-A (FatAABBComputeJob) 依赖 ECS Chunk API, 当前占位。</para>
    /// <para>Phase A/Post-A/Phase B 已完整实现, 由 PerCellRequestBuffers 驱动。</para>
    /// </summary>
    /// <summary>
    /// #01 BroadPhase 全链路调度器。
    /// <para>计划归属: impl-broadphase + impl-systems</para>
    /// <para>计划文件: .cursor/plans/ecs_physics_full_v1_3c2cbe30.plan.md</para>
    /// <para>对应文档: Docs/Modules/Infrastructure/PhysicsSystemGroup.md §2-§3 (Complete()⓪)</para>
    /// <para>调度链 (对齐计划文档 PhysicsSystemGroup.md §3):
    ///   Pre-A (per-slot FatAABBComputeJob 链式)
    ///   → Phase A (CellBVHUpdateJob, 全 Cell 调度, 非 Dirty early-exit + Pre-A 溢出 skip)
    ///   → Post-A (CellTrackerFinalizeJob, Capacity 范围调度, SafeCount 外 early-exit)
    ///   → Phase B (PairFindingJob, 全 Cell 调度, MovedList 空 early-exit)
    ///   → Complete()⓪ (全链路唯一同步点: 正确性屏障)
    ///   → [Pre-A 溢出重试: GlobalOverflowFlag → Resize → 重跑全链 → Complete()⓪]
    ///   → [Phase B 溢出重试: CellNarrowBuffer.OverflowFlag → Resize → 重跑 PairFinding → Complete]
    /// </para>
    /// <para>同步点: 仅 Complete()⓪ (Phase B 末尾正确性屏障)。
    /// Pre-A → Phase A → Post-A → Phase B 之间 0 Complete, 纯 JobHandle 链式。
    /// Phase A/B 使用全 Cell 范围调度 + Job 内 early-exit, 消除 DirtyCellCollector 同步点。</para>
    /// </summary>
    public static unsafe class BroadPhaseSystem
    {
        /// <summary>Pre-A 请求缓冲溢出重试最大次数 (翻倍扩容, 8 次 = 256× 初始容量)。</summary>
        const int MaxPreARetries = 8;

        static readonly bool EnablePreADiagnostics = false;
        const int PreADiagnosticCapacity = 8192;

        /// <summary>
        /// 执行 BroadPhase 全链路 (对齐 PhysicsSystemGroup.md §3 单链式调度)。
        /// <para>功能: 帧重置 → Pre-A → Phase A → Post-A → Phase B → Complete()⓪ → 溢出处理。</para>
        /// <para>调度链: 完整的 Pre-A → Phase A → Post-A → Phase B 通过 JobHandle 纯链式连接,
        /// 全链路只有末尾 Complete()⓪ 一个同步点。Phase A/B 使用全 Cell 范围调度 + Job 内 early-exit,
        /// 消除了 DirtyCellCollector 及其 Complete() 同步点。</para>
        /// <para>Pre-A 溢出处理: GlobalOverflowFlag 由 Pre-A atomic 设置, Phase A 检测到后 skip-all,
        /// Complete()⓪ 后主线程检查并 Resize+Retry 全链。</para>
        /// <para>Phase B 溢出处理: CellNarrowBuffer.OverflowFlag → Resize → 仅重跑 PairFindingJob。</para>
        /// </summary>
        public static void Execute(ref PhysicsWorld world)
        {
            int cellCount = world.BroadPhase.CellCount;
            if (cellCount == 0) return;

            // ─── 帧重置: 清空上帧瞬态数据 ───
            world.RequestBuffers.ResetAll();
            world.MovedLists.ResetAll();
            world.ChangedShapes.Reset();
            world.NarrowPhaseBuffers.ResetAll();
            world.BroadPhasePairs.ResetOverflowFlags();

            // ═══════════════════════════════════════════════════════════════
            //  单链式调度: Pre-A → Phase A → Post-A → Phase B → Complete()⓪
            //  全链路只有末尾 Complete()⓪ 一个同步点。
            //  Phase A/B 使用 cellCount 范围调度 + Job 内 early-exit (非 Dirty Cell 跳过)。
            //  Pre-A 溢出: GlobalOverflowFlag 由 atomic 设置, Phase A 检测后 skip,
            //  Complete()⓪ 后检查 → Resize + 重跑全链。
            // ═══════════════════════════════════════════════════════════════
            ScheduleAndComplete(ref world, cellCount, forceUpdateAll: false);

            // ─── Pre-A 溢出重试: 检查 GlobalOverflowFlag → Resize → 重跑全链 ───
            HandlePreAOverflow(ref world, cellCount);

            // ─── Phase B 溢出重试: 检查 CellNarrowBuffer.OverflowFlag → Resize → 重跑 Phase B ───
            HandlePhaseBOverflowRetry(ref world, cellCount);
        }

        /// <summary>
        /// BroadPhase 单链式调度 + Complete: Pre-A → Phase A → Post-A → Phase B → Complete()⓪。
        /// <para>功能: 调度完整的 BroadPhase Job 链, 末尾 Complete 后所有 Job 结果可读。</para>
        /// <para>Pre-A: per-CompanionSlot FatAABBComputeJob 链式 (slot0 → slot1 → ...)。
        /// entries 数组 per-slot 分配 Allocator.TempJob, Complete 后统一释放。</para>
        /// <para>Phase A: CellBVHUpdateJob(cellCount, 1, preAHandle) — 全 Cell, 非 Dirty 跳过。
        /// Pre-A 溢出时 Phase A 检测 GlobalOverflowFlag → skip all。</para>
        /// <para>Post-A: CellTrackerFinalizeJob — 按 ChangedShapes.Count 调度 (计划文档允许
        /// Post-A 在 Phase A 链式后以 Count=0 时 NOP, 但 Count 在 Pre-A 原子写入,
        /// Phase A 依赖 Pre-A 完成, 此处使用上限 Capacity 代替精确 Count 以避免同步,
        /// Job 内 changedCount 为 0 的 entry 跳过)。</para>
        /// <para>Phase B: PairFindingJob(cellCount, 1, postAHandle) — 全 Cell, MovedList 空跳过。</para>
        /// <para>entries 释放: Complete 后统一释放 Allocator.TempJob 分配的 PreAChunkEntry 数组。</para>
        /// </summary>
        /// <param name="world">PhysicsWorld 引用</param>
        /// <param name="cellCount">Grid Cell 总数</param>
        /// <param name="forceUpdateAll">true = overflow retry: FatAABBComputeJob 跳过 Containment,
        /// 所有 active shape 强制 needsUpdate, 避免因上轮已写回 FatAABB 导致 retry 时 Containment
        /// 恒为 true 而跳过 BVH 请求发射</param>
        static void ScheduleAndComplete(ref PhysicsWorld world, int cellCount, bool forceUpdateAll)
        {
            int archCount = world.ArchetypeCount;

            int xfBitIndex = world.GatherLookupCache.TransformBitIndex;

            ref var settings = ref world.Settings;
            int fatMarginQ16 = (int)(settings.FatAABBMargin.RawValue >> 16);
            int cellSizeInvQ16 = world.BroadPhase.CellSizeInv_Q16;

            // 记录各 slot 的 entries 指针用于 Complete 后释放
            PreAChunkEntry** slotEntries = stackalloc PreAChunkEntry*[4];
            for (int i = 0; i < 4; i++) slotEntries[i] = null;

            PreADiagnosticBuffer* diagnostics = null;
            if (EnablePreADiagnostics)
            {
                diagnostics = (PreADiagnosticBuffer*)UnsafeUtility.Malloc(
                    sizeof(PreADiagnosticBuffer), 64, Allocator.TempJob);
                diagnostics->Records = (PreADiagnosticRecord*)UnsafeUtility.Malloc(
                    sizeof(PreADiagnosticRecord) * PreADiagnosticCapacity, 64, Allocator.TempJob);
                diagnostics->Count = 0;
                diagnostics->Capacity = PreADiagnosticCapacity;
                diagnostics->Dropped = 0;
            }

            PhysicsJobCompletionTraceBuffer* completionTrace = settings.EnableJobCompletionLogging
                ? PhysicsJobCompletionTrace.Allocate(cellCount, world.StepFrameIndex)
                : null;

            // ═══ Pre-A: per-slot FatAABBComputeJob 链式 ═══
            JobHandle preAHandle = default;

            if (archCount > 0)
            {
                for (int slot = 0; slot < 4; slot++)
                {
                    int entryCount = 0;
                    for (int ai = 0; ai < archCount; ai++)
                    {
                        Archetype* arch = &world.ArchetypesPtr[ai];
                        if (!arch->Signature.Has(xfBitIndex)) continue;
                        if (arch->CompanionSlotCount <= slot) continue;
                        if (((arch->CompanionSlotMask >> slot) & 1u) == 0) continue;
                        entryCount += arch->ChunkCount;
                    }

                    if (entryCount == 0) continue;

                    var entries = (PreAChunkEntry*)UnsafeUtility.Malloc(
                        sizeof(PreAChunkEntry) * entryCount, 64, Allocator.TempJob);
                    slotEntries[slot] = entries;

                    int idx = 0;
                    for (int ai = 0; ai < archCount; ai++)
                    {
                        Archetype* arch = &world.ArchetypesPtr[ai];
                        if (!arch->Signature.Has(xfBitIndex)) continue;
                        if (arch->CompanionSlotCount <= slot) continue;
                        if (((arch->CompanionSlotMask >> slot) & 1u) == 0) continue;

                        int chunkCount = arch->ChunkCount;
                        for (int ci = 0; ci < chunkCount; ci++)
                        {
                            var chunk = arch->GetChunk(ci);
                            int hwm = arch->SlotAllocator.GetHighWaterMark(ci);
                            entries[idx++] = new PreAChunkEntry
                            {
                                ChunkBuffer = chunk.Buffer,
                                Arch = arch,
                                HighWaterMark = hwm,
                                ChunkIndex = ci,
                            };
                        }
                    }

                    var job = new FatAABBComputeJob
                    {
                        ChunkEntries = entries,
                        Lookup = (GatherLookup*)UnsafeUtility.AddressOf(ref world.GatherLookupCache),
                        SlotIndex = slot,
                        CellTracker = (CellTrackerStore*)UnsafeUtility.AddressOf(ref world.CellTracker),
                        RequestBuffers = (PerCellRequestBuffers*)UnsafeUtility.AddressOf(ref world.RequestBuffers),
                        ChangedShapes = (ChangedShapeBuffer*)UnsafeUtility.AddressOf(ref world.ChangedShapes),
                        Diagnostics = diagnostics,
                        GridWidth = settings.GridW,
                        GridHeight = settings.GridH,
                        CellSizeInv_Q16 = cellSizeInvQ16,
                        FatMargin_Q16 = fatMarginQ16,
                        ForceUpdateAll = forceUpdateAll ? 1 : 0,
                    };
                    preAHandle = job.Schedule(idx, 1, preAHandle);
                }
            }

            // ═══ Phase A: CellBVHUpdateJob (全 Cell 调度, 非 Dirty 跳过 + Pre-A 溢出 skip) ═══
            var phaseAJob = new CellBVHUpdateJob
            {
                DynamicTrees = world.BroadPhase.DynamicTrees,
                StaticTrees = world.BroadPhase.StaticTrees,
                RequestBuffers = (PerCellRequestBuffers*)UnsafeUtility.AddressOf(ref world.RequestBuffers),
                CellTracker = (CellTrackerStore*)UnsafeUtility.AddressOf(ref world.CellTracker),
                MovedLists = world.MovedLists.Lists,
            };
            JobHandle phaseAHandle = phaseAJob.Schedule(cellCount, 1, preAHandle);

            // ═══ Post-A: CellTrackerFinalizeJob ═══
            // ChangedShapes.Capacity 用作调度范围上限 (精确 Count 只有 Pre-A Complete 后才可读,
            // 但链式调度中 Pre-A 尚未 Complete; Capacity 是安全上限, Job 内按 SafeCount 遍历)
            JobHandle postAHandle = phaseAHandle;
            int changedCapacity = world.ChangedShapes.Capacity;
            if (changedCapacity > 0)
            {
                var postAJob = new CellTrackerFinalizeJob
                {
                    ChangedShapes = (ChangedShapeBuffer*)UnsafeUtility.AddressOf(ref world.ChangedShapes),
                    CellTracker = (CellTrackerStore*)UnsafeUtility.AddressOf(ref world.CellTracker),
                    RequestBuffers = (PerCellRequestBuffers*)UnsafeUtility.AddressOf(ref world.RequestBuffers),
                };
                postAHandle = postAJob.Schedule(changedCapacity, 1, phaseAHandle);
            }

            world.BroadPhasePairs.ResetOverflowFlags();

            // ═══ Phase B: PairFindingJob (全 Cell 调度, MovedList 空跳过) ═══
            var phaseBJob = new PairFindingJob
            {
                DynamicTrees = world.BroadPhase.DynamicTrees,
                StaticTrees = world.BroadPhase.StaticTrees,
                MovedLists = world.MovedLists.Lists,
                CellBuffers = world.NarrowPhaseBuffers.CellBuffers,
                PairCache = (BroadPhasePairCache*)UnsafeUtility.AddressOf(ref world.BroadPhasePairs),
                EntityStore = world.EntityStorePtr,
                Archetypes = world.ArchetypesPtr,
                Lookup = (GatherLookup*)UnsafeUtility.AddressOf(ref world.GatherLookupCache),
                BodyColdNoCollideIds = (int4*)world.BodyCold.GetArrayRaw(BodyColdFields.NoCollideBodyIds),
                MaxShapesPerCell = world.NarrowPhaseBuffers.MaxShapesPerCell,
                MaxPairsPerCell = world.NarrowPhaseBuffers.MaxPairsPerCell,
                GridWidth = world.BroadPhase.GridW,
                GridHeight = world.BroadPhase.GridH,
                CellSizeInv_Q16 = world.BroadPhase.CellSizeInv_Q16,
                CompletionTrace = completionTrace,
            };
            JobHandle phaseBHandle = phaseBJob.Schedule(cellCount, 1, postAHandle);

            // ── BroadPhase 正确性屏障 Complete()⓪ ──
            // 全链路唯一同步点: Pre-A + Phase A + Post-A + Phase B 全部完成
            phaseBHandle.Complete();

            if (completionTrace != null)
            {
                PhysicsJobCompletionTrace.Dump(completionTrace, "BroadPhase.PairFinding");
                PhysicsJobCompletionTrace.Free(completionTrace);
            }

            if (EnablePreADiagnostics)
                DumpPreADiagnostics(diagnostics, forceUpdateAll);

            // 释放所有 slot 的 entries (TempJob Complete 后可安全释放)
            for (int i = 0; i < 4; i++)
            {
                if (slotEntries[i] != null)
                    UnsafeUtility.Free(slotEntries[i], Allocator.TempJob);
            }

            if (diagnostics != null)
            {
                UnsafeUtility.Free(diagnostics->Records, Allocator.TempJob);
                UnsafeUtility.Free(diagnostics, Allocator.TempJob);
            }
        }

        static void DumpPreADiagnostics(PreADiagnosticBuffer* diagnostics, bool forceUpdateAll)
        {
            const int MaxLogRecords = 8;

            if (diagnostics == null)
                return;

            int safeCount = diagnostics->Count < diagnostics->Capacity
                ? diagnostics->Count
                : diagnostics->Capacity;

            UnityEngine.Debug.LogWarning(
                $"[BroadPhase][Pre-A Diagnostic] forceUpdateAll={forceUpdateAll}, " +
                $"records={safeCount}, total={diagnostics->Count}, " +
                $"dropped={diagnostics->Dropped}, capacity={diagnostics->Capacity}");

            if (safeCount <= 0)
                return;

            int logCount = safeCount < MaxLogRecords ? safeCount : MaxLogRecords;
            for (int i = 0; i < logCount; i++)
            {
                PreADiagnosticRecord r = diagnostics->Records[i];
                UnityEngine.Debug.LogWarning(
                    $"[BroadPhase][Pre-A Diagnostic #{i}] reason={PreADiagnosticReasonName(r.Reason)}, " +
                    $"packedShapeId={r.PackedShapeId}, entity={r.EntityIndex}, slot={r.SlotIndex}, " +
                    $"row={r.Row}, chunk={r.ChunkIndex}, cellTrackerId={r.CellTrackerId}, treeType={r.TreeType}, " +
                    $"newCellCount={r.NewCellCount}, oldCellCount={r.OldCellCount}, " +
                    $"cellRange=({r.NewMinCX}..{r.NewMaxCX}, {r.NewMinCY}..{r.NewMaxCY}), " +
                    $"posRaw=({r.PosXRaw}, {r.PosYRaw}), pos=({FPToDouble(r.PosXRaw):F6}, {FPToDouble(r.PosYRaw):F6}), " +
                    $"posQ16=({FormatQ16(r.PosXQ16)}, {FormatQ16(r.PosYQ16)}), " +
                    $"rotRaw=(c:{r.RotCRaw}, s:{r.RotSRaw}), rot=(c:{FPToDouble(r.RotCRaw):F6}, s:{FPToDouble(r.RotSRaw):F6}), " +
                    $"rotQ16=(c:{FormatQ16(r.RotCQ16)}, s:{FormatQ16(r.RotSQ16)}), " +
                    $"localAABB=[{FormatQ16(r.LocalMinX)}, {FormatQ16(r.LocalMinY)} -> {FormatQ16(r.LocalMaxX)}, {FormatQ16(r.LocalMaxY)}], " +
                    $"worldAABB=[{FormatQ16(r.WorldMinX)}, {FormatQ16(r.WorldMinY)} -> {FormatQ16(r.WorldMaxX)}, {FormatQ16(r.WorldMaxY)}], " +
                    $"fatAABB=[{FormatQ16(r.FatMinX)}, {FormatQ16(r.FatMinY)} -> {FormatQ16(r.FatMaxX)}, {FormatQ16(r.FatMaxY)}]");
            }

            if (safeCount > logCount)
                UnityEngine.Debug.LogWarning(
                    $"[BroadPhase][Pre-A Diagnostic] omitted={safeCount - logCount} records in this dump to avoid log flooding.");
        }

        static string PreADiagnosticReasonName(int reason)
        {
            switch ((PreADiagnosticReason)reason)
            {
                case PreADiagnosticReason.InvalidCellTracker:
                    return "InvalidCellTracker";
                case PreADiagnosticReason.NewCellSpanExceeded:
                    return "NewCellSpanExceeded";
                case PreADiagnosticReason.OldCellSpanInvalid:
                    return "OldCellSpanInvalid";
                case PreADiagnosticReason.ChangedShapesOverflow:
                    return "ChangedShapesOverflow";
                case PreADiagnosticReason.MoveRequestOverflow:
                    return "MoveRequestOverflow";
                case PreADiagnosticReason.CreateRequestOverflow:
                    return "CreateRequestOverflow";
                case PreADiagnosticReason.DestroyRequestOverflow:
                    return "DestroyRequestOverflow";
                case PreADiagnosticReason.SuspiciousRotation:
                    return "SuspiciousRotation";
                default:
                    return $"Unknown({reason})";
            }
        }

        static string FormatQ16(int value)
        {
            return $"{value} ({Q16ToDouble(value):F6})";
        }

        static double Q16ToDouble(int value)
        {
            return value / 65536.0;
        }

        static double FPToDouble(long rawValue)
        {
            return rawValue / 4294967296.0;
        }

        /// <summary>
        /// Pre-A 溢出检测/重试循环。Complete()⓪ 后调用。
        /// <para>功能: 检查 GlobalOverflowFlag + ChangedShapeBuffer.OverflowFlag;
        /// 若溢出: 扩容 → 重置 → 同步 MovedList → 重跑全链 (ScheduleAndComplete);
        /// 循环直到无溢出或 MaxPreARetries 耗尽。</para>
        /// <para>GlobalOverflowFlag 是统一的 Pre-A 溢出屏障: PerCellRequestBuffers.AppendX 溢出
        /// 和 ChangedShapes.Append 溢出 均设置此标志。Phase A 和 Post-A 均检查此标志并 skip,
        /// 确保 overflow 时 BVH 和 CellTracker 都保持旧状态 (不出现部分更新)。
        /// Phase B 因 MovedList 为空自然 NOP。</para>
        /// <para>FatAABB 幂等性保证: 首次 Pre-A 已将新 FatAABB 写回 ShapeCold, retry 时
        /// Containment 检测会恒为 true (WorldAABB ⊂ newFatAABB), 导致不再发射 BVH 请求。
        /// 因此 retry 路径使用 forceUpdateAll = true 跳过 Containment, 强制全部 active shape
        /// needsUpdate, 确保 BVH 请求完整性。FatAABB 写回是幂等的 (同一 WorldAABB + Margin
        /// 产生相同 FatAABB), 不影响正确性。</para>
        /// </summary>
        static void HandlePreAOverflow(ref PhysicsWorld world, int cellCount)
        {
            for (int attempt = 0; attempt < MaxPreARetries; attempt++)
            {
                bool reqOverflow = world.RequestBuffers.HasAnyOverflow();
                bool csOverflow  = world.ChangedShapes.OverflowFlag != 0;

                if (!reqOverflow && !csOverflow)
                    return;

                // ─── 扩容溢出的请求列表 (翻倍) ───
                if (reqOverflow)
                    world.RequestBuffers.ResizeOverflowed();

                // ─── ChangedShapeBuffer 溢出时翻倍扩容 ───
                if (csOverflow)
                    world.ChangedShapes.Grow();

                // ─── 重置全部 (扩容后 SoA 数组已重分配, Count/Overflow 已 reset) ───
                world.RequestBuffers.ResetAll();
                world.MovedLists.ResetAll();
                world.ChangedShapes.Reset();
                world.NarrowPhaseBuffers.ResetAll();
                world.BroadPhasePairs.ResetOverflowFlags();

                // ─── 同步 MovedList 容量: 必须 >= move.Cap + create.Cap ───
                SyncMovedListCapacity(ref world);

                // ─── 全量重跑完整链: Pre-A → Phase A → Post-A → Phase B → Complete()⓪ ───
                // forceUpdateAll = true: 上轮 Pre-A 已将新 FatAABB 写回 ShapeCold,
                // retry 时 Containment 恒为 true (WorldAABB ⊂ newFatAABB), 必须跳过
                // Containment 检测才能正确发射全部 BVH 请求。
                ScheduleAndComplete(ref world, cellCount, forceUpdateAll: true);
            }

            if (world.RequestBuffers.HasAnyOverflow() || world.ChangedShapes.OverflowFlag != 0)
            {
                UnityEngine.Debug.LogError(
                    $"[BroadPhase] Pre-A overflow retry exhausted after {MaxPreARetries} attempts. " +
                    $"RequestBuffers overflow={world.RequestBuffers.HasAnyOverflow()}, " +
                    $"ChangedShapes overflow={world.ChangedShapes.OverflowFlag != 0}. " +
                    $"Requests will be truncated — physics correctness compromised.");
            }
        }

        /// <summary>
        /// 按 PerCellRequestBuffers 中 move+create 列表的容量, 同步扩容 CellMovedLists。
        /// <para>功能: Pre-A overflow retry 后 RequestBuffers 容量可能翻倍, MovedLists 需同步。</para>
        /// <para>CellMovedList.Add 无容量检查, 必须保证 Capacity >= moveList.Cap + createList.Cap。</para>
        /// </summary>
        static void SyncMovedListCapacity(ref PhysicsWorld world)
        {
            int cellCount = world.RequestBuffers.CellCount;
            for (int i = 0; i < cellCount; i++)
            {
                int required = world.RequestBuffers.MoveLists[i].Capacity
                             + world.RequestBuffers.CreateLists[i].Capacity;
                world.MovedLists.EnsureCapacity(i, required);
            }
        }

        /// <summary>
        /// Phase B 溢出处理循环 (Complete()⓪ 后调用)。
        /// <para>功能: 扫描 CellNarrowBuffer.OverflowFlag → 翻倍扩容 → 重跑全 Cell PairFinding
        /// → 再次验证, 直到无溢出或达到 MaxRetries 保护性上限。</para>
        /// <para>M02 文档要求: "Retry 后若仍溢出, 继续按观测需求扩容重试或触发保护性断言;
        /// 不允许以截断候选对进入 NarrowPhase"。</para>
        /// <para>OverflowFlag 来源: Shape/Pair 容量不足 或 BVH Query 结果截断。</para>
        /// <para>每轮 Resize 翻倍, MaxRetries=8 对应最大 256× 初始容量, 超限触发断言。</para>
        /// <para>★ Resize 内部 FreeBlocks+ReAlloc 会清空所有 Cell 数据, 因此必须重跑全部 Cell
        /// (MovedList 空的 Cell 由 Job 内 early-exit 跳过)。</para>
        /// </summary>
        const int MaxPhaseBOverflowDiagnosticLogs = 8;

        static bool IsPhaseBRetryableNarrowOverflow(int reasons)
        {
            const int RetryableReasons =
                CellNarrowOverflowReasons.UniqueShapes |
                CellNarrowOverflowReasons.DDPairs |
                CellNarrowOverflowReasons.DSPairs |
                CellNarrowOverflowReasons.QueryResults;
            return (reasons & RetryableReasons) != 0;
        }

        static string GatherFailureReasonName(int reason)
        {
            switch (reason)
            {
                case CellNarrowGatherFailureReasons.ShapeCapacity:
                    return "ShapeCapacity";
                case CellNarrowGatherFailureReasons.InvalidEntity:
                    return "InvalidEntity";
                case CellNarrowGatherFailureReasons.InvalidShapeSlot:
                    return "InvalidShapeSlot";
                case CellNarrowGatherFailureReasons.MissingCompanionSlot:
                    return "MissingCompanionSlot";
                case CellNarrowGatherFailureReasons.NullCompanionSlot:
                    return "NullCompanionSlot";
                default:
                    return $"Unknown({reason})";
            }
        }

        static string GatherFailureStageName(int stage)
        {
            switch (stage)
            {
                case CellNarrowGatherFailureStages.MovedShape:
                    return "MovedShape";
                case CellNarrowGatherFailureStages.CachedPairA:
                    return "CachedPairA";
                case CellNarrowGatherFailureStages.CachedPairB:
                    return "CachedPairB";
                case CellNarrowGatherFailureStages.DDHit:
                    return "DDHit";
                case CellNarrowGatherFailureStages.DSHit:
                    return "DSHit";
                default:
                    return $"Unknown({stage})";
            }
        }

        static void LogPhaseBOverflowDetails(ref PhysicsWorld world, int cellIndex, int attempt)
        {
            ref var npBuf = ref world.NarrowPhaseBuffers;
            ref var buf = ref npBuf.CellBuffers[cellIndex];
            ref var pairCache = ref world.BroadPhasePairs.CellPairs[cellIndex];
            int reasons = buf.OverflowReasonFlags;

            if ((reasons & CellNarrowOverflowReasons.UniqueShapes) != 0)
            {
                UnityEngine.Debug.LogWarning(
                    $"[BroadPhase][PhaseB Overflow Detail] attempt={attempt + 1}, cell={cellIndex}, " +
                    $"UniqueShapes current={buf.UniqueCount}, maxShapes={npBuf.MaxShapesPerCell}.");
            }

            if ((reasons & CellNarrowOverflowReasons.InvalidShapeRef) != 0)
            {
                int movedCount = world.MovedLists.Lists != null ? world.MovedLists.Lists[cellIndex].Count : -1;
                UnityEngine.Debug.LogWarning(
                    $"[BroadPhase][PhaseB Overflow Detail] attempt={attempt + 1}, cell={cellIndex}, " +
                    $"InvalidShapeRef reason={GatherFailureReasonName(buf.LastGatherFailureReason)}, " +
                    $"stage={GatherFailureStageName(buf.LastGatherFailureStage)}, " +
                    $"packedShapeId={buf.LastGatherFailurePackedShapeId}, " +
                    $"entity={buf.LastGatherFailureEntityIndex}, slot={buf.LastGatherFailureShapeSlot}, " +
                    $"uniqueCurrent={buf.LastGatherFailureUniqueCount}, maxShapes={buf.LastGatherFailureMaxShapes}, " +
                    $"movedListCount={movedCount}, pairCacheCount={pairCache.Count}.");
            }

            if ((reasons & CellNarrowOverflowReasons.DDPairs) != 0)
            {
                UnityEngine.Debug.LogWarning(
                    $"[BroadPhase][PhaseB Overflow Detail] attempt={attempt + 1}, cell={cellIndex}, " +
                    $"DDPairs current={buf.DDPairCount}, maxPairs={npBuf.MaxPairsPerCell}.");
            }

            if ((reasons & CellNarrowOverflowReasons.DSPairs) != 0)
            {
                UnityEngine.Debug.LogWarning(
                    $"[BroadPhase][PhaseB Overflow Detail] attempt={attempt + 1}, cell={cellIndex}, " +
                    $"DSPairs current={buf.DSPairCount}, maxPairs={npBuf.MaxPairsPerCell}.");
            }

            if ((reasons & CellNarrowOverflowReasons.QueryResults) != 0)
            {
                UnityEngine.Debug.LogWarning(
                    $"[BroadPhase][PhaseB Overflow Detail] attempt={attempt + 1}, cell={cellIndex}, " +
                    $"QueryResults current={buf.LastQueryResultCount}, maxQuery={buf.QueryResultsCap}.");
            }

            if ((reasons & CellNarrowOverflowReasons.PairCache) != 0 || pairCache.OverflowFlag != 0)
            {
                UnityEngine.Debug.LogWarning(
                    $"[BroadPhase][PhaseB Overflow Detail] attempt={attempt + 1}, cell={cellIndex}, " +
                    $"BroadPhasePairs current={pairCache.Count}, maxBroadPhasePairs={pairCache.Capacity}.");
            }
        }

        static void HandlePhaseBOverflowRetry(ref PhysicsWorld world, int cellCount)
        {
            const int MaxRetries = 8;
            ref var npBuf = ref world.NarrowPhaseBuffers;

            for (int attempt = 0; attempt < MaxRetries; attempt++)
            {
                // ─── 检查是否有任何 Cell 溢出 ───
                bool hasNarrowOverflow = false;
                bool hasNonRetryableNarrowOverflow = false;
                int narrowOverflowCells = 0;
                int narrowOverflowLogs = 0;
                for (int i = 0; i < cellCount; i++)
                {
                    if (npBuf.CellBuffers[i].OverflowFlag)
                    {
                        int reasons = npBuf.CellBuffers[i].OverflowReasonFlags;
                        bool retryable = reasons == 0 || IsPhaseBRetryableNarrowOverflow(reasons);
                        hasNarrowOverflow |= retryable;
                        hasNonRetryableNarrowOverflow |= !retryable;
                        narrowOverflowCells++;
                        if (narrowOverflowLogs < MaxPhaseBOverflowDiagnosticLogs)
                        {
                            LogPhaseBOverflowDetails(ref world, i, attempt);
                            narrowOverflowLogs++;
                        }
                    }
                }
                bool hasPairCacheOverflow = world.BroadPhasePairs.HasAnyOverflow();

                if (narrowOverflowCells > MaxPhaseBOverflowDiagnosticLogs)
                {
                    UnityEngine.Debug.LogWarning(
                        $"[BroadPhase][PhaseB Overflow Detail] attempt={attempt + 1}, " +
                        $"omittedOverflowCells={narrowOverflowCells - MaxPhaseBOverflowDiagnosticLogs}, " +
                        $"logged={MaxPhaseBOverflowDiagnosticLogs}.");
                }

                if (!hasNarrowOverflow && hasPairCacheOverflow)
                {
                    int pairCacheOverflowCells = 0;
                    int pairCacheOverflowLogs = 0;
                    for (int i = 0; i < cellCount; i++)
                    {
                        if (world.BroadPhasePairs.CellPairs[i].OverflowFlag == 0)
                            continue;

                        pairCacheOverflowCells++;
                        if (pairCacheOverflowLogs < MaxPhaseBOverflowDiagnosticLogs)
                        {
                            LogPhaseBOverflowDetails(ref world, i, attempt);
                            pairCacheOverflowLogs++;
                        }
                    }

                    if (pairCacheOverflowCells > MaxPhaseBOverflowDiagnosticLogs)
                    {
                        UnityEngine.Debug.LogWarning(
                            $"[BroadPhase][PhaseB Overflow Detail] attempt={attempt + 1}, " +
                            $"omittedPairCacheOverflowCells={pairCacheOverflowCells - MaxPhaseBOverflowDiagnosticLogs}, " +
                            $"logged={MaxPhaseBOverflowDiagnosticLogs}.");
                    }
                }

                if (!hasNarrowOverflow && !hasPairCacheOverflow)
                {
                    if (hasNonRetryableNarrowOverflow)
                    {
                        UnityEngine.Debug.LogError(
                            $"[BroadPhase] Phase B retry stopped: detected {narrowOverflowCells} " +
                            $"non-resizeable narrow overflow cells. These are invalid shape references, " +
                            $"so growing NarrowPhase buffers cannot fix them.");
                    }
                    return;
                }

                if (hasPairCacheOverflow)
                    world.BroadPhasePairs.ResizeOverflowed();

                // ─── 翻倍扩容 (Resize 会 FreeBlocks + ReAlloc + Reset 所有 Cell) ───
                if (hasNarrowOverflow)
                {
                    int newMaxShapes       = npBuf.MaxShapesPerCell * 2;
                    int newMaxPairs        = npBuf.MaxPairsPerCell * 2;
                    int newMaxQueryResults = npBuf.MaxQueryResultsPerCell * 2;
                    if (!npBuf.Resize(newMaxShapes, newMaxPairs, newMaxQueryResults))
                    {
                        UnityEngine.Debug.LogError(
                            $"[BroadPhase] Phase B overflow retry stopped before allocator overflow. " +
                            $"attempt={attempt + 1}, cellCount={cellCount}, narrowOverflow={hasNarrowOverflow}, " +
                            $"pairCacheOverflow={hasPairCacheOverflow}. " +
                            $"Existing truncated candidates will continue into NarrowPhase so Solver BodyState diagnostics can still run.");
                        return;
                    }
                }
                else
                {
                    npBuf.ResetAll();
                }

                world.BroadPhasePairs.ResetOverflowFlags();

                // ─── 重跑全 Cell PairFinding (全 Cell 调度, MovedList 空的 Cell early-exit) ───
                PhysicsJobCompletionTraceBuffer* retryCompletionTrace = world.Settings.EnableJobCompletionLogging
                    ? PhysicsJobCompletionTrace.Allocate(cellCount, world.StepFrameIndex)
                    : null;

                var retryJob = new PairFindingJob
                {
                    DynamicTrees = world.BroadPhase.DynamicTrees,
                    StaticTrees = world.BroadPhase.StaticTrees,
                    MovedLists = world.MovedLists.Lists,
                    CellBuffers = npBuf.CellBuffers,
                    PairCache = (BroadPhasePairCache*)UnsafeUtility.AddressOf(ref world.BroadPhasePairs),
                    EntityStore = world.EntityStorePtr,
                    Archetypes = world.ArchetypesPtr,
                    Lookup = (GatherLookup*)UnsafeUtility.AddressOf(ref world.GatherLookupCache),
                    BodyColdNoCollideIds = (int4*)world.BodyCold.GetArrayRaw(BodyColdFields.NoCollideBodyIds),
                    MaxShapesPerCell = npBuf.MaxShapesPerCell,
                    MaxPairsPerCell = npBuf.MaxPairsPerCell,
                    GridWidth = world.BroadPhase.GridW,
                    GridHeight = world.BroadPhase.GridH,
                    CellSizeInv_Q16 = world.BroadPhase.CellSizeInv_Q16,
                    CompletionTrace = retryCompletionTrace,
                };
                retryJob.Schedule(cellCount, 1).Complete();

                if (retryCompletionTrace != null)
                {
                    PhysicsJobCompletionTrace.Dump(
                        retryCompletionTrace,
                        $"BroadPhase.PairFindingRetry#{attempt + 1}");
                    PhysicsJobCompletionTrace.Free(retryCompletionTrace);
                }
            }

            // MaxRetries 耗尽仍溢出: 保护性断言, 不允许截断候选进入 NarrowPhase
            int overflowRemaining = 0;
            for (int i = 0; i < cellCount; i++)
            {
                if (npBuf.CellBuffers[i].OverflowFlag)
                    overflowRemaining++;
            }
            bool pairCacheOverflowRemaining = world.BroadPhasePairs.HasAnyOverflow();
            if (overflowRemaining > 0 || pairCacheOverflowRemaining)
            {
                UnityEngine.Debug.LogError(
                    $"[BroadPhase] Phase B overflow retry exhausted after {MaxRetries} attempts. " +
                    $"{overflowRemaining} cells still overflow (MaxShapes={npBuf.MaxShapesPerCell}, " +
                    $"MaxPairs={npBuf.MaxPairsPerCell}, MaxQuery={npBuf.MaxQueryResultsPerCell}). " +
                    $"PairCacheOverflow={pairCacheOverflowRemaining}. " +
                    $"Truncated candidates will enter NarrowPhase — physics correctness compromised.");
            }
        }
    }
}
