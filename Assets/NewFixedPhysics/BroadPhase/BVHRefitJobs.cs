// ═══════════════════════════════════════════════════════════════════════════════
// BVHRefitJobs.cs
// 计划归属: impl-broadphase — M02 BroadPhase 碰撞管线
// 计划文件: .cursor/plans/ecs_physics_full_v1_3c2cbe30.plan.md
// 对应文档: Docs/Modules/M02/BVHRefitSystem.md
// 功能概述: Post-Solver BVH Proxy 膨胀刷新 (Step #11)。
//          Phase R1: EnlargeCheckJob — per-Chunk SIMD 4-wide FatAABB 包含检测,
//            产出 per-Cell EnlargeRequestBuffer。ForceRefit 模式下跳过 Containment。
//          Phase R2: BVHEnlargeJob — 全 Cell 范围调度 + early-exit, DynamicTree.MoveProxy。
//          BuildEnlargeDirtyCellListJob — [已消除] R2 改用全 Cell 调度 + early-exit,
//            消除 R1 → Build → R2 间的两个 Complete(), 实现纯 JobHandle 链式。
//          EnlargeRequestBuffer / CellEnlargeList — Phase R1 → R2 数据传递。
//            OverflowFlag + GrowOverflowed: 溢出 → Complete()② 后扩容 + ForceRefit 重跑。
//          与 Pre-A 差异: 无 Cell diff, 无 MovedShapeList, 仅 FatAABB 膨胀 + MoveProxy。
// ═══════════════════════════════════════════════════════════════════════════════

using System;
using System.Runtime.CompilerServices;
using System.Threading;
using Unity.Burst;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Jobs;
using Unity.Mathematics;

namespace CustomECS.Physics
{
    // ═══════════════════════════════════════════════════════════════════════════
    //  CellEnlargeList — 单个 Cell 的膨胀请求列表
    // ═══════════════════════════════════════════════════════════════════════════

    /// <summary>
    /// 单个 Cell 的 BVH 膨胀请求列表 (append-only, atomic Count)。
    /// <para>Phase R1 EnlargeCheckJob 写入, Phase R2 BVHEnlargeJob 消费。</para>
    /// <para>SoA 布局: PackedShapeId + ProxyKey + FatAABB 四边界。</para>
    /// <para>每条请求 = 4B(id) + 4B(proxyKey) + 16B(AABB) = 24B。</para>
    /// <para>对应文档: Docs/Modules/M02/BVHRefitSystem.md §4.2 CellEnlargeList</para>
    /// </summary>
    public unsafe struct CellEnlargeList
    {
        /// <summary>需要 MoveProxy 的 Shape 标识 [Capacity]</summary>
        public int* PackedShapeIds;

        /// <summary>
        /// BVH ProxyKey [Capacity]: 该 Shape 在此 Cell 的 BVH proxy 索引。
        /// <para>由 Phase R1 从 CellTrackerStore 读取, Phase R2 直接使用, 无需回查。</para>
        /// </summary>
        public int* ProxyKeys;

        /// <summary>新 FatAABB MinX [Capacity] (Q16.16 int32)</summary>
        public int* FatMinX;
        /// <summary>新 FatAABB MinY [Capacity] (Q16.16)</summary>
        public int* FatMinY;
        /// <summary>新 FatAABB MaxX [Capacity] (Q16.16)</summary>
        public int* FatMaxX;
        /// <summary>新 FatAABB MaxY [Capacity] (Q16.16)</summary>
        public int* FatMaxY;

        /// <summary>当前请求数 (Phase R1 atomic 写; 溢出时可能 > Capacity)</summary>
        public int Count;

        /// <summary>预分配容量</summary>
        public int Capacity;

        /// <summary>
        /// 安全计数: min(Count, Capacity)。Phase R2 必须使用此值遍历,
        /// 防止 Count 被原子递增超过 Capacity 后越界访问 SoA 数组。
        /// </summary>
        public int SafeCount
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => Count < Capacity ? Count : Capacity;
        }

        /// <summary>
        /// 原子追加一条膨胀请求。Phase R1 多线程并行写入。
        /// <para>线程安全: 使用 Interlocked.Increment 确保多线程无竞争。</para>
        /// </summary>
        /// <returns>true = 成功追加; false = 容量已满</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool TryAppend(int packedShapeId, int proxyKey,
                              int fatMinX, int fatMinY, int fatMaxX, int fatMaxY)
        {
            int idx = Interlocked.Increment(ref Count) - 1;
            if (idx >= Capacity)
                return false;

            PackedShapeIds[idx] = packedShapeId;
            ProxyKeys[idx] = proxyKey;
            FatMinX[idx] = fatMinX;
            FatMinY[idx] = fatMinY;
            FatMaxX[idx] = fatMaxX;
            FatMaxY[idx] = fatMaxY;
            return true;
        }

        /// <summary>重置计数为 0 (帧间复用, 不释放内存)。</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Reset()
        {
            Count = 0;
        }
    }

    // ═══════════════════════════════════════════════════════════════════════════
    //  EnlargeRequestBuffer — per-Cell 膨胀请求容器
    // ═══════════════════════════════════════════════════════════════════════════

    /// <summary>
    /// BVHRefit 阶段的膨胀请求缓冲区。Phase R1 写入, Phase R2 消费。
    /// <para>帧间复用 (Reset 不 Free), 与 PhysicsWorld 其他 TransientBuffer 生命周期一致。</para>
    /// <para>设计为 per-Cell 分桶, Phase R2 可 per-Cell 并行消费。</para>
    /// <para>对应文档: Docs/Modules/M02/BVHRefitSystem.md §4.2 EnlargeRequestBuffer</para>
    /// </summary>
    public unsafe struct EnlargeRequestBuffer : IDisposable
    {
        /// <summary>per-Cell 请求列表 [CellCount]</summary>
        public CellEnlargeList* CellLists;

        /// <summary>Grid Cell 总数</summary>
        public int CellCount;

        /// <summary>
        /// 全局溢出标志: 0 = 无溢出, 1 = 至少一个 Cell 的 EnlargeList 写满。
        /// <para>Phase R1 中 TryAppend 失败时原子设置; Complete()② 后主线程检查,
        /// 触发同帧扩容 + ForceRefit 全量重跑 R1→R2, 修复丢失的 MoveProxy。</para>
        /// </summary>
        public int OverflowFlag;

        Allocator _allocator;

        /// <summary>
        /// 创建 EnlargeRequestBuffer。为每个 Cell 分配一个 CellEnlargeList。
        /// <para>功能: BroadPhaseSystem / PhysicsWorld 初始化时调用。</para>
        /// </summary>
        /// <param name="cellCount">Cell 总数</param>
        /// <param name="capacityPerCell">每 Cell 初始容量 (推荐 max(8, totalShapes / cellCount / 2))</param>
        /// <param name="allocator">Unity 分配器</param>
        /// <returns>初始化完成的 EnlargeRequestBuffer</returns>
        public static EnlargeRequestBuffer Create(int cellCount, int capacityPerCell, Allocator allocator)
        {
            var result = new EnlargeRequestBuffer
            {
                CellCount = cellCount,
                _allocator = allocator,
            };

            result.CellLists = (CellEnlargeList*)UnsafeUtility.Malloc(
                sizeof(CellEnlargeList) * cellCount, 64, allocator);

            for (int i = 0; i < cellCount; i++)
            {
                int cap = capacityPerCell;
                result.CellLists[i] = new CellEnlargeList
                {
                    PackedShapeIds = (int*)UnsafeUtility.Malloc(sizeof(int) * cap, 64, allocator),
                    ProxyKeys      = (int*)UnsafeUtility.Malloc(sizeof(int) * cap, 64, allocator),
                    FatMinX        = (int*)UnsafeUtility.Malloc(sizeof(int) * cap, 64, allocator),
                    FatMinY        = (int*)UnsafeUtility.Malloc(sizeof(int) * cap, 64, allocator),
                    FatMaxX        = (int*)UnsafeUtility.Malloc(sizeof(int) * cap, 64, allocator),
                    FatMaxY        = (int*)UnsafeUtility.Malloc(sizeof(int) * cap, 64, allocator),
                    Count = 0,
                    Capacity = cap,
                };
            }

            return result;
        }

        /// <summary>
        /// 向指定 Cell 的 CellEnlargeList 追加一条膨胀请求 (atomic append)。
        /// <para>Phase R1 EnlargeCheckJob Pass 2 中调用。</para>
        /// <para>溢出时设置 OverflowFlag, 请求被丢弃; Complete()② 后
        /// HandleRefitEnlargeOverflow 检测 OverflowFlag → 扩容 → ForceRefit 全量重跑。</para>
        /// </summary>
        /// <param name="cellIdx">目标 Cell 全局索引</param>
        /// <param name="packedShapeId">PackedShapeId (EntityIndex | SlotIndex)</param>
        /// <param name="proxyKey">该 Shape 在此 Cell BVH 中的 ProxyKey</param>
        /// <param name="fatMinX">新 FatAABB minX (Q16.16)</param>
        /// <param name="fatMinY">新 FatAABB minY (Q16.16)</param>
        /// <param name="fatMaxX">新 FatAABB maxX (Q16.16)</param>
        /// <param name="fatMaxY">新 FatAABB maxY (Q16.16)</param>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void AppendEnlarge(int cellIdx, int packedShapeId, int proxyKey,
                                  int fatMinX, int fatMinY, int fatMaxX, int fatMaxY)
        {
            if (!CellLists[cellIdx].TryAppend(packedShapeId, proxyKey, fatMinX, fatMinY, fatMaxX, fatMaxY))
                Interlocked.Exchange(ref OverflowFlag, 1);
        }

        /// <summary>
        /// 重置所有 Cell 的计数为 0 并清除溢出标志。每帧 Phase R1 前调用。
        /// </summary>
        public void ResetAll()
        {
            OverflowFlag = 0;
            for (int i = 0; i < CellCount; i++)
                CellLists[i].Reset();
        }

        /// <summary>
        /// 将所有溢出 Cell 的 CellEnlargeList 容量翻倍。
        /// <para>溢出判定: Count > Capacity (Interlocked.Increment 会使 Count 超过 Capacity)。</para>
        /// <para>翻倍后释放旧 SoA 数组, 分配新 SoA, Capacity 更新。</para>
        /// <para>Complete()② 后主线程调用, 无并发安全问题。</para>
        /// <para>调用后应紧跟 ResetAll() 清零 Count 和 OverflowFlag。</para>
        /// </summary>
        public void GrowOverflowed()
        {
            for (int i = 0; i < CellCount; i++)
            {
                ref var list = ref CellLists[i];
                if (list.Count <= list.Capacity) continue;

                int newCap = list.Capacity * 2;
                if (newCap < 16) newCap = 16;

                UnsafeUtility.Free(list.PackedShapeIds, _allocator);
                UnsafeUtility.Free(list.ProxyKeys, _allocator);
                UnsafeUtility.Free(list.FatMinX, _allocator);
                UnsafeUtility.Free(list.FatMinY, _allocator);
                UnsafeUtility.Free(list.FatMaxX, _allocator);
                UnsafeUtility.Free(list.FatMaxY, _allocator);

                list.PackedShapeIds = (int*)UnsafeUtility.Malloc(sizeof(int) * newCap, 64, _allocator);
                list.ProxyKeys      = (int*)UnsafeUtility.Malloc(sizeof(int) * newCap, 64, _allocator);
                list.FatMinX        = (int*)UnsafeUtility.Malloc(sizeof(int) * newCap, 64, _allocator);
                list.FatMinY        = (int*)UnsafeUtility.Malloc(sizeof(int) * newCap, 64, _allocator);
                list.FatMaxX        = (int*)UnsafeUtility.Malloc(sizeof(int) * newCap, 64, _allocator);
                list.FatMaxY        = (int*)UnsafeUtility.Malloc(sizeof(int) * newCap, 64, _allocator);
                list.Capacity = newCap;
            }
        }

        /// <summary>
        /// 释放全部原生内存。
        /// </summary>
        public void Dispose()
        {
            for (int i = 0; i < CellCount; i++)
            {
                ref var list = ref CellLists[i];
                if (list.PackedShapeIds != null) UnsafeUtility.Free(list.PackedShapeIds, _allocator);
                if (list.ProxyKeys != null)      UnsafeUtility.Free(list.ProxyKeys, _allocator);
                if (list.FatMinX != null)        UnsafeUtility.Free(list.FatMinX, _allocator);
                if (list.FatMinY != null)        UnsafeUtility.Free(list.FatMinY, _allocator);
                if (list.FatMaxX != null)        UnsafeUtility.Free(list.FatMaxX, _allocator);
                if (list.FatMaxY != null)        UnsafeUtility.Free(list.FatMaxY, _allocator);
            }
            if (CellLists != null) { UnsafeUtility.Free(CellLists, _allocator); CellLists = null; }
            CellCount = 0;
        }
    }

    // ═══════════════════════════════════════════════════════════════════════════
    //  EnlargeCheckJob — Phase R1: SIMD 4-wide FatAABB 包含检测 + enlarge 请求发射
    // ═══════════════════════════════════════════════════════════════════════════

    /// <summary>
    /// Phase R1: Post-Solver FatAABB 包含检测。IJobParallelFor 范围 [0, ChunkEntryCount)。
    /// <para>以 Body Chunk 为主轴, per-Chunk SIMD 4-wide 全槽扫描:</para>
    /// <para>  Pass 1 — SIMD: WorldAABB + Containment + 条件 FatAABB 写回</para>
    /// <para>  Pass 2 — 标量: needsEnlarge slot → CellTrackerStore 读 cell/proxyKey → per-Cell 请求发射</para>
    /// <para>与 Pre-A FatAABBComputeJob 的差异: 无 Cell diff, 无 ChangedShapes, 仅膨胀 + MoveProxy。</para>
    /// <para>ChunkRefitDirtyFlags 过滤: flag==0 的 Chunk 整体跳过 (预期 60-80% 跳过)。</para>
    /// <para>★ ChunkRefitDirtyFlags 由 Scatter (#09) / CCD (#10) 设置; 这两步未实现时所有 flag=0,
    /// Phase R1 不会产出请求 — 这是正确行为: 无 Solver 位移则无需膨胀。</para>
    /// <para>★ ForceRefit: overflow retry 时强制跳过 Containment, 与 FatAABBComputeJob.ForceUpdateAll
    /// 相同模式 — 上轮 R1 已写回新 FatAABB, retry 时 WorldAABB ⊆ newFatAABB 恒 true,
    /// 必须强制所有 active shape 重新发射 enlarge 请求以修复丢失的 MoveProxy。</para>
    /// <para>对应文档: Docs/Modules/M02/BVHRefitSystem.md §5.1 EnlargeCheckJob</para>
    /// </summary>
    [BurstCompile]
    public unsafe struct EnlargeCheckJob : IJobParallelFor
    {
        /// <summary>per-Chunk 输入数组 [ChunkEntryCount]: 主线程预收集的 (ChunkBuffer, Arch, HWM, GlobalChunkIdx)</summary>
        [ReadOnly] [NativeDisableUnsafePtrRestriction] public RefitChunkEntry* ChunkEntries;

        /// <summary>当前处理的 Companion Slot 索引 (0-3)</summary>
        public int SlotIndex;

        /// <summary>ChunkRefitDirtyFlags 指针 (Scatter/CCD 输出, flag==0 跳过)</summary>
        [ReadOnly] [NativeDisableUnsafePtrRestriction] public GatherLookup* Lookup;

        [ReadOnly] [NativeDisableUnsafePtrRestriction] public int* DirtyFlags;

        /// <summary>CellTrackerStore 指针 (Pass 2 读 CellCount + ProxyKeys + CellIndices)</summary>
        [ReadOnly] [NativeDisableUnsafePtrRestriction] public CellTrackerStore* CellTracker;

        /// <summary>per-Cell enlarge 请求缓冲 (Pass 2 atomic append)</summary>
        [NativeDisableUnsafePtrRestriction] public EnlargeRequestBuffer* EnlargeBuffer;

        /// <summary>FatAABB 膨胀距离 (Q16.16)</summary>
        public int FatMargin_Q16;

        /// <summary>
        /// 强制全量重新检测标志 (0 = 正常, 1 = 强制)。
        /// <para>overflow retry 时设置为 1: 上轮 R1 已将新 FatAABB 写回 ShapeCold,
        /// 重试时 Containment 恒 true (WorldAABB ⊆ newFatAABB), 必须跳过
        /// Containment 使所有 active shape 重新发射 enlarge 请求。</para>
        /// <para>与 FatAABBComputeJob.ForceUpdateAll 相同模式。</para>
        /// </summary>
        public int ForceRefit;

        /// <summary>Chunk 最大容量 (stackalloc 上限)</summary>
        const int MAX_CAP = 128;

        /// <summary>
        /// 处理一个 Chunk: 检查 dirty flag → Pass 1 SIMD Containment → Pass 2 enlarge 发射。
        /// </summary>
        /// <param name="entryIndex">ChunkEntries 中的索引</param>
        public void Execute(int entryIndex)
        {
            ref var entry = ref ChunkEntries[entryIndex];

            if (DirtyFlags[entry.GlobalChunkIndex] == 0) return;

            Archetype* arch = entry.Arch;
            byte* chunkBuf = entry.ChunkBuffer;
            int hwm = entry.HighWaterMark;
            if (hwm <= 0) return;

            int hwm4 = (hwm + 3) & ~3;
            int aliveMaskBytes = arch->AliveMaskBytesPerChunk;

            // ─── 解析 SoA 列指针: PhysTransform ───
            int xfLocalIdx = arch->GetComponentLocalIndex(Lookup->TransformBitIndex);
            int xfFieldStart = arch->FieldStartIndices[xfLocalIdx];
            long* colPosX = (long*)(chunkBuf + arch->FieldOffsets[xfFieldStart + 0]);
            long* colPosY = (long*)(chunkBuf + arch->FieldOffsets[xfFieldStart + 1]);
            long* colRotC = (long*)(chunkBuf + arch->FieldOffsets[xfFieldStart + 2]);
            long* colRotS = (long*)(chunkBuf + arch->FieldOffsets[xfFieldStart + 3]);

            // ─── Companion: ShapeBP (LocalAABB) + ShapeCold (FatAABB, CellTrackerId) ───
            var chunk = new ArchetypeChunk { Buffer = chunkBuf };
            byte* companion = chunk.GetCompanionSlot(SlotIndex);
            if (companion == null) return;

            int bpOffset   = arch->CompanionLayouts[0].Offset;
            int coldOffset = arch->CompanionLayouts[2].Offset;
            ShapeBP*   bpArr   = (ShapeBP*)(companion + bpOffset);
            ShapeCold* coldArr = (ShapeCold*)(companion + coldOffset);

            // ─── AliveMask + SleepMask + EntityIndices ───
            ulong* aliveMask = (ulong*)(chunkBuf + ArchetypeChunk.AliveMaskOffset);
            ulong* sleepMask = (ulong*)(chunkBuf + ArchetypeChunk.AliveMaskOffset + aliveMaskBytes);
            int* entityIndices = (int*)(chunkBuf + ArchetypeChunk.AliveMaskOffset + aliveMaskBytes * 2);

            // ─── 临时 SoA (stackalloc, L1 内) ───
            byte* enlargeMask = stackalloc byte[(MAX_CAP + 3) >> 2];
            int* tempNewFatMinX = stackalloc int[MAX_CAP];
            int* tempNewFatMinY = stackalloc int[MAX_CAP];
            int* tempNewFatMaxX = stackalloc int[MAX_CAP];
            int* tempNewFatMaxY = stackalloc int[MAX_CAP];

            // ═══════════════════════════════════════════════════════════════
            //  Pass 1: SIMD 4-wide WorldAABB + Containment + FatAABB 写回
            // ═══════════════════════════════════════════════════════════════
            for (int row = 0; row < hwm4; row += 4)
            {
                bool4 alive = LoadMask4(aliveMask, row);
                bool4 sleeping = LoadMask4(sleepMask, row);
                bool4 active = alive & !sleeping;

                int4 posX = QuantizeLoad4(colPosX, row, hwm);
                int4 posY = QuantizeLoad4(colPosY, row, hwm);
                int4 rotC = QuantizeLoad4(colRotC, row, hwm);
                int4 rotS = QuantizeLoad4(colRotS, row, hwm);

                int4 localMinX, localMinY, localMaxX, localMaxY;
                LoadLocalAABB4(bpArr, row, hwm, out localMinX, out localMinY, out localMaxX, out localMaxY);

                int4 halfExtX = (localMaxX - localMinX) >> 1;
                int4 halfExtY = (localMaxY - localMinY) >> 1;
                int4 centerX  = (localMaxX + localMinX) >> 1;
                int4 centerY  = (localMaxY + localMinY) >> 1;

                int4 absRotC = math.abs(rotC);
                int4 absRotS = math.abs(rotS);

                int4 worldHalfW = MulQ16(absRotC, halfExtX) + MulQ16(absRotS, halfExtY);
                int4 worldHalfH = MulQ16(absRotS, halfExtX) + MulQ16(absRotC, halfExtY);

                int4 worldCenterX = posX + MulQ16(rotC, centerX) - MulQ16(rotS, centerY);
                int4 worldCenterY = posY + MulQ16(rotS, centerX) + MulQ16(rotC, centerY);

                int4 wMinX = worldCenterX - worldHalfW;
                int4 wMinY = worldCenterY - worldHalfH;
                int4 wMaxX = worldCenterX + worldHalfW;
                int4 wMaxY = worldCenterY + worldHalfH;

                int4 oldFMinX, oldFMinY, oldFMaxX, oldFMaxY;
                LoadOldFatAABB4(coldArr, row, hwm, out oldFMinX, out oldFMinY, out oldFMaxX, out oldFMaxY);

                bool4 contained = (ForceRefit != 0)
                    ? new bool4(false)
                    : (wMinX >= oldFMinX) & (wMinY >= oldFMinY)
                    & (wMaxX <= oldFMaxX) & (wMaxY <= oldFMaxY);
                bool4 needsEnlarge = active & !contained;

                int4 fm = new int4(FatMargin_Q16);
                int4 newFMinX = math.select(oldFMinX, wMinX - fm, needsEnlarge);
                int4 newFMinY = math.select(oldFMinY, wMinY - fm, needsEnlarge);
                int4 newFMaxX = math.select(oldFMaxX, wMaxX + fm, needsEnlarge);
                int4 newFMaxY = math.select(oldFMaxY, wMaxY + fm, needsEnlarge);

                enlargeMask[row >> 2] = (byte)math.bitmask(needsEnlarge);
                *(int4*)(tempNewFatMinX + row) = newFMinX;
                *(int4*)(tempNewFatMinY + row) = newFMinY;
                *(int4*)(tempNewFatMaxX + row) = newFMaxX;
                *(int4*)(tempNewFatMaxY + row) = newFMaxY;
            }

            // ═══════════════════════════════════════════════════════════════
            //  Pass 2: 标量, needsEnlarge slot → CellTrackerStore → per-Cell 请求
            // ═══════════════════════════════════════════════════════════════
            for (int row4 = 0; row4 < hwm4; row4 += 4)
            {
                byte mask = enlargeMask[row4 >> 2];
                if (mask == 0) continue;

                while (mask != 0)
                {
                    int lane = math.tzcnt((uint)mask);
                    mask &= (byte)(mask - 1);
                    int row = row4 + lane;

                    int entityIdx = entityIndices[row];
                    int packedShapeId = (entityIdx & 0x00FFFFFF) | (SlotIndex << 24);
                    int cellTrackerId = coldArr[row].CellTrackerId;

                    int nfMinX = tempNewFatMinX[row];
                    int nfMinY = tempNewFatMinY[row];
                    int nfMaxX = tempNewFatMaxX[row];
                    int nfMaxY = tempNewFatMaxY[row];

                    int cellCount = CellTracker->GetCellCount(cellTrackerId);
                    int* proxyKeys = CellTracker->GetProxyKeys(cellTrackerId);
                    int* cellIndices = CellTracker->GetCellIndices(cellTrackerId);

                    for (int c = 0; c < cellCount; c++)
                    {
                        if (proxyKeys[c] < 0) continue;
                        EnlargeBuffer->AppendEnlarge(cellIndices[c], packedShapeId, proxyKeys[c],
                                                     nfMinX, nfMinY, nfMaxX, nfMaxY);
                    }
                }
            }
        }

        // ═════════════════════════════════════════════════════════════════
        //  SIMD 辅助 (与 FatAABBComputeJob 相同逻辑, 避免跨 Job 引用)
        // ═════════════════════════════════════════════════════════════════

        /// <summary>Q16.16 定点数安全乘法 (int64 中间值)。</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        static int4 MulQ16(int4 a, int4 b)
        {
            return new int4(
                (int)(((long)a.x * b.x) >> 16),
                (int)(((long)a.y * b.y) >> 16),
                (int)(((long)a.z * b.z) >> 16),
                (int)(((long)a.w * b.w) >> 16));
        }

        /// <summary>从 AliveMask/SleepMask 位图加载 4 个连续 bit。</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        static bool4 LoadMask4(ulong* mask, int row)
        {
            int word = row >> 6;
            int bit  = row & 63;
            ulong w = mask[word];
            return new bool4(
                ((w >> bit) & 1) != 0,
                ((w >> (bit + 1)) & 1) != 0,
                ((w >> (bit + 2)) & 1) != 0,
                ((w >> (bit + 3)) & 1) != 0);
        }

        /// <summary>从 int64 SoA 列加载 4 值并量化为 Q16.16 int32。</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        static int4 QuantizeLoad4(long* col, int row, int hwm)
        {
            return new int4(
                row + 0 < hwm ? (int)(col[row + 0] >> 16) : 0,
                row + 1 < hwm ? (int)(col[row + 1] >> 16) : 0,
                row + 2 < hwm ? (int)(col[row + 2] >> 16) : 0,
                row + 3 < hwm ? (int)(col[row + 3] >> 16) : 0);
        }

        /// <summary>从 ShapeBP AoS 数组加载 4 个 LocalAABB。</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        static void LoadLocalAABB4(ShapeBP* bpArr, int row, int hwm,
                                    out int4 minX, out int4 minY, out int4 maxX, out int4 maxY)
        {
            minX = int4.zero; minY = int4.zero; maxX = int4.zero; maxY = int4.zero;
            for (int i = 0; i < 4 && row + i < hwm; i++)
            {
                ref var bp = ref bpArr[row + i];
                minX[i] = bp.LocalMinX; minY[i] = bp.LocalMinY;
                maxX[i] = bp.LocalMaxX; maxY[i] = bp.LocalMaxY;
            }
        }

        /// <summary>从 ShapeCold AoS 数组加载 4 个旧 FatAABB。</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        static void LoadOldFatAABB4(ShapeCold* coldArr, int row, int hwm,
                                     out int4 minX, out int4 minY, out int4 maxX, out int4 maxY)
        {
            minX = int4.zero; minY = int4.zero; maxX = int4.zero; maxY = int4.zero;
            for (int i = 0; i < 4 && row + i < hwm; i++)
            {
                ref var cold = ref coldArr[row + i];
                minX[i] = cold.FatMinX; minY[i] = cold.FatMinY;
                maxX[i] = cold.FatMaxX; maxY[i] = cold.FatMaxY;
            }
        }

        /// <summary>将新 FatAABB 写回 ShapeCold AoS 数组。</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        static void WriteBackFatAABB4(ShapeCold* coldArr, int row, int hwm,
                                       int4 minX, int4 minY, int4 maxX, int4 maxY)
        {
            for (int i = 0; i < 4 && row + i < hwm; i++)
            {
                coldArr[row + i].FatMinX = minX[i]; coldArr[row + i].FatMinY = minY[i];
                coldArr[row + i].FatMaxX = maxX[i]; coldArr[row + i].FatMaxY = maxY[i];
            }
        }
    }

    /// <summary>
    /// Phase R1 辅助: 主线程为每个 Companion Slot 收集匹配的 Chunk 信息。
    /// <para>包含 GlobalChunkIndex 用于 ChunkRefitDirtyFlags 查找。</para>
    /// </summary>
    public unsafe struct RefitChunkEntry
    {
        /// <summary>Body Chunk 缓冲区基地址</summary>
        public byte* ChunkBuffer;
        /// <summary>所属 Archetype 指针</summary>
        public Archetype* Arch;
        /// <summary>此 Chunk 的 HighWaterMark</summary>
        public int HighWaterMark;
        /// <summary>全局 Chunk 索引 (用于 ChunkRefitDirtyFlags 查找)</summary>
        public int GlobalChunkIndex;
    }

    // ═══════════════════════════════════════════════════════════════════════════
    //  BVHEnlargeJob — Phase R2: per-Cell BVH proxy 膨胀
    // ═══════════════════════════════════════════════════════════════════════════

    /// <summary>
    /// Phase R2: per-Cell BVH proxy 膨胀。IJobParallelFor 范围 [0, CellCount)。
    /// <para>全 Cell 调度 + early-exit: 使用 cellCount 范围调度 (帧开始已知), 无请求的
    /// Cell 通过 list.Count == 0 跳过 (~1ns/cell), 消除 BuildEnlargeDirtyCellListJob
    /// 及其关联的 Complete() 同步点, 实现 R1 → R2 纯 JobHandle 链式。</para>
    /// <para>对每个有 enlarge 请求的 Cell, 线性消费 CellEnlargeList,</para>
    /// <para>调用 DynamicTree.MoveProxy 更新叶节点 FatAABB。</para>
    /// <para>MoveProxy 内部自动执行 bottom-up refit (祖先 AABB 扩展)。</para>
    /// <para>不同 Cell 的 BVH 完全独立, 无数据竞争。</para>
    /// <para>CellTrackerStore: 不写 (ProxyKey 不变, MoveProxy 不改变 ProxyKey)。</para>
    /// <para>对应文档: Docs/Modules/M02/BVHRefitSystem.md §5.3 BVHEnlargeJob</para>
    /// </summary>
    [BurstCompile]
    public unsafe struct BVHEnlargeJob : IJobParallelFor
    {
        /// <summary>per-Cell DynamicTree 数组 (StaticTree 不受 Solver 影响, 不更新)</summary>
        [NativeDisableUnsafePtrRestriction] public CellBVHTree* DynamicTrees;

        /// <summary>per-Cell enlarge 请求 (Phase R1 输出)</summary>
        [ReadOnly] [NativeDisableUnsafePtrRestriction] public EnlargeRequestBuffer* EnlargeBuffer;

        /// <summary>
        /// 处理一个 Cell 的全部 BVH proxy 膨胀请求。
        /// <para>全 Cell 调度: cellIndex 即为 Cell 全局索引, 无请求的 Cell 直接 early-exit。</para>
        /// <para>线性消费 CellEnlargeList, 对每个请求执行 DynamicTree.MoveProxy。</para>
        /// <para>ProxyKey 由 Phase R1 预填充 (无需回查 CellTrackerStore)。</para>
        /// </summary>
        /// <param name="cellIndex">Cell 全局索引 [0, CellCount)</param>
        public void Execute(int cellIndex)
        {
            ref var list = ref EnlargeBuffer->CellLists[cellIndex];
            int safeCount = list.SafeCount;
            if (safeCount == 0) return;

            ref var tree = ref DynamicTrees[cellIndex];

            int* pkeys  = list.ProxyKeys;
            int* fMinX  = list.FatMinX;
            int* fMinY  = list.FatMinY;
            int* fMaxX  = list.FatMaxX;
            int* fMaxY  = list.FatMaxY;
            int count   = safeCount;

            for (int i = 0; i < count; i++)
            {
                int proxyKey = pkeys[i];
                if (proxyKey < 0) continue;
                tree.MoveProxy(proxyKey, fMinX[i], fMinY[i], fMaxX[i], fMaxY[i]);
            }
        }
    }

    // ═══════════════════════════════════════════════════════════════════════════
    //  [已消除] BuildEnlargeDirtyCellListJob
    //  Phase R2 改为全 Cell 范围调度 + Job 内 early-exit (list.Count == 0 跳过),
    //  无需预收集 Dirty Cell 索引, 消除 R1 → Build → R2 间的两个 Complete()。
    //  对应设计变更: BVHRefitSystem R1 → R2 纯 JobHandle 链式调度。
    // ═══════════════════════════════════════════════════════════════════════════

    // ═══════════════════════════════════════════════════════════════════════════
    //  ChunkRefitDirtyFlags — Scatter/CCD 输出的 per-Chunk 位移标记
    // ═══════════════════════════════════════════════════════════════════════════

    /// <summary>
    /// per-Chunk 位移标记容器。Scatter (#09) 和 CCDJob (#10) 写入, BVHRefit (#11) 读取。
    /// <para>帧开始时 memset 0。Scatter 中若 |deltaPos|² &gt; halfMarginSq 则 atomic OR 置 1。</para>
    /// <para>BVHRefit Phase R1 中 flag==0 的 Chunk 整体跳过 (预期跳过 60-80%)。</para>
    /// <para>对应文档: Docs/Modules/M02/BVHRefitSystem.md §4.1 ChunkRefitDirtyFlags</para>
    /// </summary>
    public unsafe struct ChunkRefitDirtyFlagsBuffer : IDisposable
    {
        /// <summary>per-Chunk dirty 标记数组 [MaxChunkCount]</summary>
        public int* Flags;

        /// <summary>最大 Chunk 数量</summary>
        public int MaxChunkCount;

        /// <summary>
        /// 阈值: (FatMargin / 2)² (Q31.32 FP RawValue)。
        /// <para>若 Solver 位移 &gt; FatMargin/2, body 有较大概率超出 FatAABB。</para>
        /// </summary>
        public long HalfMarginSq;

        Allocator _allocator;

        /// <summary>
        /// 创建 ChunkRefitDirtyFlagsBuffer。
        /// </summary>
        /// <param name="maxChunkCount">最大 Chunk 数量</param>
        /// <param name="halfMarginSq">阈值 (FatMargin / 2)² (Q31.32 FP RawValue)</param>
        /// <param name="allocator">Unity 分配器</param>
        /// <returns>初始化完成的 ChunkRefitDirtyFlagsBuffer</returns>
        public static ChunkRefitDirtyFlagsBuffer Create(int maxChunkCount, long halfMarginSq, Allocator allocator)
        {
            var result = new ChunkRefitDirtyFlagsBuffer
            {
                MaxChunkCount = maxChunkCount,
                HalfMarginSq = halfMarginSq,
                _allocator = allocator,
            };
            result.Flags = (int*)UnsafeUtility.Malloc(sizeof(int) * maxChunkCount, 64, allocator);
            UnsafeUtility.MemClear(result.Flags, sizeof(int) * maxChunkCount);
            return result;
        }

        /// <summary>
        /// 若实际全局 chunk 数超过当前容量, 重新分配并扩容。
        /// <para>扩容后旧内存释放, 新内存自动清零。</para>
        /// <para>应在 ClearAll 之前调用, 确保容量足够。</para>
        /// </summary>
        /// <param name="requiredCount">当前帧实际全局 chunk 总数</param>
        public void ResizeIfNeeded(int requiredCount)
        {
            if (requiredCount <= MaxChunkCount) return;
            int newCapacity = Math.Max(requiredCount, MaxChunkCount * 2);
            int* newFlags = (int*)UnsafeUtility.Malloc(
                sizeof(int) * newCapacity, 64, _allocator);
            UnsafeUtility.MemClear(newFlags, sizeof(int) * newCapacity);
            if (Flags != null)
                UnsafeUtility.Free(Flags, _allocator);
            Flags = newFlags;
            MaxChunkCount = newCapacity;
        }

        /// <summary>
        /// 每帧开始时清零全部标记。
        /// </summary>
        public void ClearAll()
        {
            UnsafeUtility.MemClear(Flags, sizeof(int) * MaxChunkCount);
        }

        /// <summary>
        /// 标记指定 Chunk 为 dirty (Scatter/CCD 调用, atomic)。
        /// <para>线程安全: 使用 Interlocked.Or, 多 Body 可并发标记同一 Chunk。</para>
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void MarkDirty(int chunkIndex)
        {
            int oldValue;
            int newValue;
            do
            {
                oldValue = Flags[chunkIndex];
                newValue = oldValue | 1;
            }
            while (Interlocked.CompareExchange(ref Flags[chunkIndex], newValue, oldValue) != oldValue);
        }

        /// <summary>释放原生内存。</summary>
        public void Dispose()
        {
            if (Flags != null) { UnsafeUtility.Free(Flags, _allocator); Flags = null; }
        }
    }
}
