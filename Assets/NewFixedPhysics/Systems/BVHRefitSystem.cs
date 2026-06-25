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
    /// BVHRefit 调度器。Post-Solver BVH proxy 膨胀刷新 (Step #11)。
    /// <para>Phase R1 (EnlargeCheckJob): per-Chunk SIMD FatAABB 包含检测 → EnlargeRequestBuffer。</para>
    /// <para>Phase R2 (BVHEnlargeJob): 全 Cell 范围调度 + early-exit, DynamicTree.MoveProxy。</para>
    /// <para>纯 JobHandle 链式: dependency → R1 (per-slot 链式) → R2 (cellCount 调度)。
    /// 内部 0 Complete(), 不截断 #10 CCD → #11 BVHRefit → #12 Sleep 的 JobHandle 链。</para>
    /// <para>BuildEnlargeDirtyCellListJob [已消除]: R2 改用 cellCount 调度 + early-exit,
    /// 无需读 DirtyCellCount, 不需要中间 Complete()。</para>
    /// <para>ChunkRefitDirtyFlags 由 Scatter (#09) / CCD (#10) 设置; 未实现时 flag=0,
    /// Phase R1 跳过所有 Chunk — 无 Solver 位移则无需膨胀, 正确行为。</para>
    /// <para>entries 释放: R1 entries 使用 Allocator.TempJob, 缓存到 PhysicsWorld.RefitSlotEntries[4],
    /// Complete()② 后由 ReleaseRefitEntries 立即释放并清 null。</para>
    /// </summary>
    public static unsafe class BVHRefitSystem
    {
        /// <summary>
        /// 调度 BVHRefit: 帧重置 → R1 (链式) → R2 (全 Cell) → 返回 R2 句柄。
        /// <para>纯 JobHandle 链式, 内部 0 Complete()。</para>
        /// <para>接收 dependency (来自 ClearSpeedFlags clearHandle), 返回 R2 句柄。</para>
        /// <para>cellCount == 0 时透传 dependency 而非 default, 保持链完整。</para>
        /// <para>Enlarge overflow retry 在 Complete()② 后由 HandleRefitEnlargeOverflow 处理,
        /// 使用 ScheduleR1R2(forceRefit: true) 同步重跑, 不在此方法内。</para>
        /// </summary>
        /// <param name="world">物理世界引用</param>
        /// <param name="dependency">输入依赖句柄 (ClearSpeedFlags 返回的 clearHandle)</param>
        /// <returns>R2 BVHEnlargeJob 句柄 (或 dependency 透传, 保持链完整)</returns>
        public static JobHandle Execute(ref PhysicsWorld world, JobHandle dependency)
        {
            int cellCount = world.BroadPhase.CellCount;
            if (cellCount == 0) return dependency;

            world.EnlargeBuffer.ResetAll();

            return ScheduleR1R2(ref world, dependency, forceRefit: false);
        }

        /// <summary>
        /// 调度 R1 → R2 链并返回 R2 句柄。forceRefit 模式下跳过 Containment。
        /// <para>正常帧: Execute 调用 (forceRefit = false)。</para>
        /// <para>overflow retry: HandleRefitEnlargeOverflow 调用 (forceRefit = true),
        /// 此时 Complete()② 已执行, 同步 Schedule + Complete 安全。</para>
        /// </summary>
        /// <param name="world">物理世界引用</param>
        /// <param name="dependency">上游依赖句柄</param>
        /// <param name="forceRefit">true 时跳过 Containment, 强制全量发射 enlarge 请求</param>
        /// <returns>R2 BVHEnlargeJob 句柄</returns>
        internal static JobHandle ScheduleR1R2(ref PhysicsWorld world, JobHandle dependency, bool forceRefit)
        {
            int cellCount = world.BroadPhase.CellCount;

            // ═══ Phase R1: per-slot 链式 EnlargeCheckJob ═══
            JobHandle r1Handle = SchedulePhaseR1(ref world, dependency, forceRefit);

            // ═══ Phase R2: 全 Cell 调度 + early-exit, 链式依赖 R1 ═══
            var enlargeJob = new BVHEnlargeJob
            {
                DynamicTrees = world.BroadPhase.DynamicTrees,
                EnlargeBuffer = (EnlargeRequestBuffer*)UnsafeUtility.AddressOf(ref world.EnlargeBuffer),
            };
            return enlargeJob.Schedule(cellCount, 1, r1Handle);
        }

        /// <summary>
        /// Phase R1 调度: per-slot 链式 EnlargeCheckJob, 返回 R1 链末句柄。
        /// <para>纯 JobHandle 链式: dependency → slot0 → slot1 → ... → r1Handle。</para>
        /// <para>entries 使用 Allocator.TempJob, 缓存到 world.RefitSlotEntries[slot],
        /// Complete()② 后由 ReleaseRefitEntries 立即释放并清 null。</para>
        /// <para>EnlargeCheckJob 内部检查 ChunkRefitDirtyFlags, flag==0 的 Chunk 跳过。</para>
        /// <para>GlobalChunkIndex 使用 per-Archetype 偏移: ArchChunkBase[ai] + ci,
        /// 与 ScatterFinalizeJob 的 dirty flag 写入索引一致。</para>
        /// <para>forceRefit = true 时传递 ForceRefit=1 给 EnlargeCheckJob, 跳过 Containment。</para>
        /// </summary>
        /// <param name="world">物理世界引用</param>
        /// <param name="dependency">上游依赖句柄</param>
        /// <param name="forceRefit">true 时跳过 Containment, 强制全量发射</param>
        /// <returns>R1 链末句柄 (或 dependency 透传)</returns>
        static JobHandle SchedulePhaseR1(ref PhysicsWorld world, JobHandle dependency, bool forceRefit)
        {
            int archCount = world.ArchetypeCount;
            if (archCount == 0) return dependency;

            int xfBitIndex = world.GatherLookupCache.TransformBitIndex;
            ref var settings = ref world.Settings;
            int fatMarginQ16 = (int)(settings.FatAABBMargin.RawValue >> 16);

            int* archChunkBase = stackalloc int[archCount];
            int globalOffset = 0;
            for (int ai = 0; ai < archCount; ai++)
            {
                Archetype* arch = &world.ArchetypesPtr[ai];
                bool participates = arch->Signature.Has(xfBitIndex) && arch->CompanionSlotCount > 0;
                archChunkBase[ai] = participates ? globalOffset : -1;
                if (participates)
                    globalOffset += arch->ChunkCount;
            }

            // 安全清理: 正常路径由 ReleaseRefitEntries (Complete()② 后) 释放,
            // 此处兜底释放以防异常路径下上帧残留 (如 Step 被中断)。
            for (int i = 0; i < 4; i++)
            {
                if (world.RefitSlotEntries[i] != null)
                {
                    UnsafeUtility.Free(world.RefitSlotEntries[i], Allocator.TempJob);
                    world.RefitSlotEntries[i] = null;
                }
            }

            JobHandle r1Handle = dependency;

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

                var entries = (RefitChunkEntry*)UnsafeUtility.Malloc(
                    sizeof(RefitChunkEntry) * entryCount, 64, Allocator.TempJob);
                world.RefitSlotEntries[slot] = (byte*)entries;

                int idx = 0;
                for (int ai = 0; ai < archCount; ai++)
                {
                    Archetype* arch = &world.ArchetypesPtr[ai];
                    if (!arch->Signature.Has(xfBitIndex)) continue;
                    if (arch->CompanionSlotCount <= slot) continue;
                    if (((arch->CompanionSlotMask >> slot) & 1u) == 0) continue;

                    int chunkCount = arch->ChunkCount;
                    int baseIdx = archChunkBase[ai];
                    for (int ci = 0; ci < chunkCount; ci++)
                    {
                        var chunk = arch->GetChunk(ci);
                        int hwm = arch->SlotAllocator.GetHighWaterMark(ci);
                        entries[idx++] = new RefitChunkEntry
                        {
                            ChunkBuffer = chunk.Buffer,
                            Arch = arch,
                            HighWaterMark = hwm,
                            GlobalChunkIndex = baseIdx + ci,
                        };
                    }
                }

                var job = new EnlargeCheckJob
                {
                    ChunkEntries = entries,
                    Lookup = (GatherLookup*)UnsafeUtility.AddressOf(ref world.GatherLookupCache),
                    SlotIndex = slot,
                    DirtyFlags = world.RefitDirtyFlags.Flags,
                    CellTracker = (CellTrackerStore*)UnsafeUtility.AddressOf(ref world.CellTracker),
                    EnlargeBuffer = (EnlargeRequestBuffer*)UnsafeUtility.AddressOf(ref world.EnlargeBuffer),
                    FatMargin_Q16 = fatMarginQ16,
                    ForceRefit = forceRefit ? 1 : 0,
                };
                r1Handle = job.Schedule(idx, 1, r1Handle);
            }

            return r1Handle;
        }
    }
}
