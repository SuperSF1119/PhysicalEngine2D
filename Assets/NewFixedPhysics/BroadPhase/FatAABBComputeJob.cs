// ═══════════════════════════════════════════════════════════════════════════════
// FatAABBComputeJob.cs
// 计划归属: impl-broadphase — M02 BroadPhase 碰撞管线
// 计划文件: .cursor/plans/ecs_physics_full_v1_3c2cbe30.plan.md
// 对应文档: Docs/Modules/M02/BroadPhaseJobs.md §Pre-A (FatAABBComputeJob)
// 功能概述: BroadPhase Pre-A — SIMD 两遍式 FatAABB 增量计算 + Cell diff 请求发射。
//          Pass 1: 4-wide 全槽 WorldAABB + Containment + FatAABB 写回 (Burst auto-vectorize)。
//          Pass 2: 标量遍历 needsUpdate 的 slot, Cell diff → atomic append 到 PerCellRequestBuffers。
//          以 Body Chunk 为主轴, CompanionSlots 读取 ShapeBP (LocalAABB) / ShapeCold (FatAABB)。
//          ForceUpdateAll: overflow retry 时跳过 Containment (上轮已写回 FatAABB → 恒 contained),
//          确保 retry 路径正确发射全部 BVH 请求。
// ═══════════════════════════════════════════════════════════════════════════════

using System.Runtime.CompilerServices;
using CustomECS;
using Unity.Burst;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;

namespace CustomECS.Physics
{
    public enum PreADiagnosticReason
    {
        InvalidCellTracker = 1,
        NewCellSpanExceeded = 2,
        OldCellSpanInvalid = 3,
        ChangedShapesOverflow = 4,
        MoveRequestOverflow = 5,
        CreateRequestOverflow = 6,
        DestroyRequestOverflow = 7,
        SuspiciousRotation = 8,
    }

    public unsafe struct PreADiagnosticRecord
    {
        public int Reason;
        public int PackedShapeId;
        public int EntityIndex;
        public int SlotIndex;
        public int CellTrackerId;
        public int TreeType;
        public int Row;
        public int ChunkIndex;
        public int NewCellCount;
        public int OldCellCount;
        public int NewMinCX;
        public int NewMaxCX;
        public int NewMinCY;
        public int NewMaxCY;
        public int FatMinX;
        public int FatMinY;
        public int FatMaxX;
        public int FatMaxY;
        public int WorldMinX;
        public int WorldMinY;
        public int WorldMaxX;
        public int WorldMaxY;
        public int LocalMinX;
        public int LocalMinY;
        public int LocalMaxX;
        public int LocalMaxY;
        public long PosXRaw;
        public long PosYRaw;
        public long RotCRaw;
        public long RotSRaw;
        public int PosXQ16;
        public int PosYQ16;
        public int RotCQ16;
        public int RotSQ16;
    }

    public unsafe struct PreADiagnosticBuffer
    {
        public PreADiagnosticRecord* Records;
        public int Count;
        public int Capacity;
        public int Dropped;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Add(in PreADiagnosticRecord record)
        {
            int idx = System.Threading.Interlocked.Increment(ref Count) - 1;
            if (idx >= Capacity)
            {
                System.Threading.Interlocked.Increment(ref Dropped);
                return;
            }

            Records[idx] = record;
        }
    }

    /// <summary>
    /// Pre-A 辅助数据: 主线程为每个 companion slot 收集匹配的 (ArchetypeChunk*, Archetype*) 对。
    /// <para>FatAABBComputeJob 以 ChunkEntry 为并行粒度, 一个 Entry = 一个 Chunk。</para>
    /// </summary>
    public unsafe struct PreAChunkEntry
    {
        /// <summary>Body Chunk 缓冲区基地址</summary>
        public byte* ChunkBuffer;

        /// <summary>所属 Archetype 指针 (访问 FieldOffsets, CompanionLayouts, Capacity 等)</summary>
        public Archetype* Arch;

        /// <summary>此 Chunk 的 HighWaterMark (SlotAllocator 记录的最大活跃槽位)</summary>
        public int HighWaterMark;

        /// <summary>此 Chunk 在 Archetype 中的索引 (用于 SlotAllocator.GetHighWaterMark)</summary>
        public int ChunkIndex;
    }

    /// <summary>
    /// Pre-A: SIMD 两遍式 FatAABB 增量计算。IJobParallelFor 范围 [0, ChunkCount)。
    /// <para>Pass 1 (SIMD 4-wide): 对 [0, HWM) 每 4 slot 无分支计算 WorldAABB + Containment,
    /// abs-rotation AABB 变换, 全部 int4 运算。写回 ShapeCold.FatAABB。</para>
    /// <para>Pass 2 (标量): 仅遍历 needsUpdate 的 slot (~20%),
    /// Cell diff + per-Cell 请求发射 (atomic append)。</para>
    /// <para>对应文档: Docs/Modules/M02/BroadPhaseJobs.md §Pre-A</para>
    /// </summary>
    [BurstCompile]
    public unsafe struct FatAABBComputeJob : IJobParallelFor
    {
        /// <summary>per-Chunk 输入数组 [ChunkCount]: 主线程预收集的 (ChunkBuffer, Arch, HWM)</summary>
        [ReadOnly] [NativeDisableUnsafePtrRestriction] public PreAChunkEntry* ChunkEntries;
        [ReadOnly] [NativeDisableUnsafePtrRestriction] public GatherLookup* Lookup;

        /// <summary>当前处理的 Companion Slot 索引 (0-3), 决定读哪个 ShapeBP/ShapeCold</summary>
        public int SlotIndex;

        /// <summary>CellTrackerStore 指针 (Pass 2 读旧 ProxyKeys + CellCount)</summary>
        [ReadOnly] [NativeDisableUnsafePtrRestriction] public CellTrackerStore* CellTracker;

        /// <summary>per-Cell 请求缓冲 (Pass 2 atomic append)</summary>
        [NativeDisableUnsafePtrRestriction] public PerCellRequestBuffers* RequestBuffers;

        /// <summary>Pre-A → Post-A staging: tracker 布局变化记录 (Pass 2 atomic append)</summary>
        [NativeDisableUnsafePtrRestriction] public ChangedShapeBuffer* ChangedShapes;

        [NativeDisableUnsafePtrRestriction] public PreADiagnosticBuffer* Diagnostics;

        /// <summary>
        /// Pre-A overflow retry 强制全量更新标志: 1 = 跳过 Containment 检测, 所有 active slot 均视为 needsUpdate。
        /// <para>原因: 首次 Pre-A 已将新 FatAABB 写回 ShapeCold, retry 时 Containment 必然为 true (WorldAABB ⊂ newFatAABB),
        /// 导致不再发射 BVH 请求, BVH/CellTracker 状态残缺。ForceUpdateAll = 1 时 needsUpdate = active, 绕过此问题。</para>
        /// <para>正常首次 Pre-A 设为 0; HandlePreAOverflow retry 路径设为 1。</para>
        /// </summary>
        public int ForceUpdateAll;

        /// <summary>PhysTransform 的 PosX SoA 列在 Chunk 内的字节偏移 (从 Archetype.FieldOffsets 获取)</summary>
        public int TransformPosXFieldIndex;

        /// <summary>Grid 宽度 (Cell 列数)</summary>
        public int GridWidth;
        /// <summary>Grid 高度 (Cell 行数)</summary>
        public int GridHeight;
        /// <summary>CellSize 的倒数: (1L &lt;&lt; 32) / GridCellSize_Q16。与 PerCellBVHArray.CellSizeInv_Q16 同值。</summary>
        public int CellSizeInv_Q16;
        /// <summary>FatAABB 膨胀距离 (Q16.16): Settings.FatAABBMargin 量化后</summary>
        public int FatMargin_Q16;

        /// <summary>每 Chunk 最大容量 (stackalloc 上限)</summary>
        const int MAX_CAP = 128;

        /// <summary>
        /// 处理一个 Chunk 的全部 slot: Pass 1 SIMD 计算 + Pass 2 Cell diff 请求发射。
        /// </summary>
        /// <param name="entryIndex">ChunkEntries 中的索引</param>
        public void Execute(int entryIndex)
        {
            ref var entry = ref ChunkEntries[entryIndex];
            Archetype* arch = entry.Arch;
            byte* chunkBuf = entry.ChunkBuffer;
            int hwm = entry.HighWaterMark;
            if (hwm <= 0) return;

            int hwm4 = (hwm + 3) & ~3;
            int cap = arch->EntityCapacityPerChunk;
            int aliveMaskBytes = arch->AliveMaskBytesPerChunk;

            // ─── 解析 SoA 列指针: PhysTransform (PosX/PosY/RotC/RotS) ───
            int xfLocalIdx = arch->GetComponentLocalIndex(Lookup->TransformBitIndex);
            int xfFieldStart = arch->FieldStartIndices[xfLocalIdx];
            long* colPosX = (long*)(chunkBuf + arch->FieldOffsets[xfFieldStart + 0]);
            long* colPosY = (long*)(chunkBuf + arch->FieldOffsets[xfFieldStart + 1]);
            long* colRotC = (long*)(chunkBuf + arch->FieldOffsets[xfFieldStart + 2]);
            long* colRotS = (long*)(chunkBuf + arch->FieldOffsets[xfFieldStart + 3]);

            // ─── 解析 Companion 指针: ShapeBP (LocalAABB) + ShapeCold (FatAABB, CellTrackerId) ───
            var chunk = new ArchetypeChunk { Buffer = chunkBuf };
            byte* companion = chunk.GetCompanionSlot(SlotIndex);
            if (companion == null) return;

            int bpOffset   = arch->CompanionLayouts[0].Offset;
            int coldOffset = arch->CompanionLayouts[2].Offset;
            ShapeBP*   bpArr   = (ShapeBP*)(companion + bpOffset);
            ShapeCold* coldArr = (ShapeCold*)(companion + coldOffset);

            // ─── AliveMask + SleepMask ───
            ulong* aliveMask = (ulong*)(chunkBuf + ArchetypeChunk.AliveMaskOffset);
            ulong* sleepMask = (ulong*)(chunkBuf + ArchetypeChunk.AliveMaskOffset + aliveMaskBytes);

            // ─── EntityIndices (Pass 2 用) ───
            int* entityIndices = (int*)(chunkBuf + ArchetypeChunk.AliveMaskOffset + aliveMaskBytes * 2);

            // ─── 解析 PhysBodyState 列 (BodyType 在 AoS 中) ───
            int bsLocalIdx = arch->GetComponentLocalIndex(Lookup->BodyStateBitIndex);
            PhysBodyState* bodyStateArr = null;
            if (bsLocalIdx >= 0)
            {
                int bsOffset = arch->ComponentOffsets[bsLocalIdx];
                bodyStateArr = (PhysBodyState*)(chunkBuf + bsOffset);
            }

            // ─── 临时 SoA (stackalloc, L1 内) ───
            int* tempWorldMinX = stackalloc int[MAX_CAP];
            int* tempWorldMinY = stackalloc int[MAX_CAP];
            int* tempWorldMaxX = stackalloc int[MAX_CAP];
            int* tempWorldMaxY = stackalloc int[MAX_CAP];
            byte* fatUpdateMask = stackalloc byte[(MAX_CAP + 3) >> 2];
            byte* activeMask4 = stackalloc byte[(MAX_CAP + 3) >> 2];

            // ═══════════════════════════════════════════════════════════════
            //  Pass 1: SIMD 4-wide 全槽 WorldAABB + Containment + FatAABB 写回
            // ═══════════════════════════════════════════════════════════════
            for (int row = 0; row < hwm4; row += 4)
            {
                // ── 1. 加载 active 掩码 (alive & !sleeping), 4-wide ──
                bool4 alive = LoadMask4(aliveMask, row);
                bool4 sleeping = LoadMask4(sleepMask, row);
                bool4 validEntity = LoadValidEntityMask4(entityIndices, row, hwm);
                bool4 active = alive & !sleeping & validEntity;

                // ── 2. 即时 Q16 量化 (int64 >> 16 → int32) ──
                int4 posX = QuantizeLoad4(colPosX, row, hwm);
                int4 posY = QuantizeLoad4(colPosY, row, hwm);
                int4 rotC = QuantizeLoad4(colRotC, row, hwm);
                int4 rotS = QuantizeLoad4(colRotS, row, hwm);

                // ── 3. 加载 ShapeBP.LocalAABB (AoS → 标量展开) ──
                int4 localMinX, localMinY, localMaxX, localMaxY;
                LoadLocalAABB4(bpArr, row, hwm, out localMinX, out localMinY, out localMaxX, out localMaxY);

                // ── 4. abs-rotation AABB 变换 (全 int4 运算) ──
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

                // ── 5. 加载旧 FatAABB + Containment 检测 ──
                int4 oldFMinX, oldFMinY, oldFMaxX, oldFMaxY;
                LoadOldFatAABB4(coldArr, row, hwm, out oldFMinX, out oldFMinY, out oldFMaxX, out oldFMaxY);

                // ForceUpdateAll == 1 时跳过 Containment: overflow retry 后 FatAABB 已是新值,
                // Containment 必然为 true, 必须强制全量 needsUpdate 才能正确发射 BVH 请求。
                bool4 contained = (ForceUpdateAll != 0)
                    ? new bool4(false)
                    : (wMinX >= oldFMinX) & (wMinY >= oldFMinY)
                    & (wMaxX <= oldFMaxX) & (wMaxY <= oldFMaxY);

                // ── 6. needsUpdate = active & !contained ──
                bool4 needsUpdate = active & !contained;

                // ── 7. 计算 newFatAABB (select: 不更新 slot 保留旧值) ──
                int4 fm = new int4(FatMargin_Q16);
                int4 newFMinX = math.select(oldFMinX, wMinX - fm, needsUpdate);
                int4 newFMinY = math.select(oldFMinY, wMinY - fm, needsUpdate);
                int4 newFMaxX = math.select(oldFMaxX, wMaxX + fm, needsUpdate);
                int4 newFMaxY = math.select(oldFMaxY, wMaxY + fm, needsUpdate);

                RecordSuspiciousRotationDiagnostics(row, hwm, math.bitmask(active), entityIndices, bodyStateArr,
                                                     coldArr, bpArr, entry.ChunkIndex,
                                                     posX, posY, rotC, rotS,
                                                     wMinX, wMinY, wMaxX, wMaxY,
                                                     newFMinX, newFMinY, newFMaxX, newFMaxY,
                                                     colPosX, colPosY, colRotC, colRotS);

                // ── 8. 写回 ShapeCold.FatAABB ──
                WriteBackFatAABB4(coldArr, row, hwm, newFMinX, newFMinY, newFMaxX, newFMaxY);

                // ── 9. 记录 needsUpdate bitmask + 临时 WorldAABB ──
                fatUpdateMask[row >> 2] = (byte)math.bitmask(needsUpdate);
                activeMask4[row >> 2] = (byte)math.bitmask(active);
                StoreTempAABB4(tempWorldMinX, tempWorldMinY, tempWorldMaxX, tempWorldMaxY,
                               row, wMinX, wMinY, wMaxX, wMaxY);
            }

            // ═══════════════════════════════════════════════════════════════
            //  Pass 2: 标量 Cell diff + 请求发射 (仅 needsUpdate)
            // ═══════════════════════════════════════════════════════════════
            for (int row4 = 0; row4 < hwm4; row4 += 4)
            {
                byte mask = activeMask4[row4 >> 2];
                if (mask == 0) continue;

                while (mask != 0)
                {
                    int lane = math.tzcnt((uint)mask);
                    mask &= (byte)(mask - 1);
                    int row = row4 + lane;
                    bool fatNeedsUpdate = (fatUpdateMask[row4 >> 2] & (1 << lane)) != 0;

                    int entityIdx = entityIndices[row];
                    int packedShapeId = (entityIdx & 0x00FFFFFF) | (SlotIndex << 24);
                    int cellTrackerId = coldArr[row].CellTrackerId;

                    byte treeType = 1; // Dynamic (default)
                    if (bodyStateArr != null && bodyStateArr[row].BodyType == (byte)BodyType.Static)
                        treeType = 0;

                    int newFMinX = coldArr[row].FatMinX;
                    int newFMinY = coldArr[row].FatMinY;
                    int newFMaxX = coldArr[row].FatMaxX;
                    int newFMaxY = coldArr[row].FatMaxY;

                    int worldMinX = tempWorldMinX[row];
                    int worldMinY = tempWorldMinY[row];
                    int worldMaxX = tempWorldMaxX[row];
                    int worldMaxY = tempWorldMaxY[row];

                    GetCellRange(worldMinX, worldMinY, worldMaxX, worldMaxY,
                                 out int newMinCX, out int newMaxCX,
                                 out int newMinCY, out int newMaxCY);

                    ushort anchorCell = (ushort)(newMinCX + newMinCY * GridWidth);

                    if (!fatNeedsUpdate &&
                        CellRangeMatchesExisting(cellTrackerId, treeType, newMinCX, newMaxCX, newMinCY, newMaxCY))
                        continue;

                    EmitCellRequests(packedShapeId, cellTrackerId, anchorCell, treeType,
                                     newFMinX, newFMinY, newFMaxX, newFMaxY,
                                     newMinCX, newMaxCX, newMinCY, newMaxCY,
                                     entityIdx, row, entry.ChunkIndex,
                                     worldMinX, worldMinY, worldMaxX, worldMaxY,
                                     bpArr[row].LocalMinX, bpArr[row].LocalMinY,
                                     bpArr[row].LocalMaxX, bpArr[row].LocalMaxY,
                                     colPosX[row], colPosY[row], colRotC[row], colRotS[row]);
                }
            }
        }

        // ═══════════════════════════════════════════════════════════════════
        //  Cell diff + 请求发射 + ChangedShapes staging
        // ═══════════════════════════════════════════════════════════════════

        /// <summary>
        /// 对比 CellTrackerStore 旧 CellIndices/ProxyKeys 和 newCells, 生成 per-Cell 请求,
        /// 并向 ChangedShapeBuffer 写入 staging 记录供 Post-A slot remap 使用:
        /// <para>Cell ∈ (old ∩ new) 且 TreeType 不变 → moveList (SourceOldSlot >= 0)</para>
        /// <para>Cell ∈ (new − old) 或 TreeType 变化 → createList (SourceOldSlot = -1)</para>
        /// <para>Cell ∈ (old − new) 或 TreeType 变化 → destroyList</para>
        /// <para>使用 atomic append 写入 PerCellRequestBuffers + ChangedShapeBuffer (多 Chunk 并行安全)。</para>
        /// <para>对应文档: Docs/Modules/M02/BroadPhaseJobs.md §Pre-A EmitCellRequests</para>
        /// </summary>
        void EmitCellRequests(int packedShapeId, int cellTrackerId, ushort anchorCell, byte newTreeType,
                              int fatMinX, int fatMinY, int fatMaxX, int fatMaxY,
                              int newMinCX, int newMaxCX, int newMinCY, int newMaxCY,
                              int entityIndex, int row, int chunkIndex,
                              int worldMinX, int worldMinY, int worldMaxX, int worldMaxY,
                              int localMinX, int localMinY, int localMaxX, int localMaxY,
                              long posXRaw, long posYRaw, long rotCRaw, long rotSRaw)
        {
            int newCellCount = (newMaxCX - newMinCX + 1) * (newMaxCY - newMinCY + 1);
            if (cellTrackerId < 0)
            {
                RecordPreADiagnostic(PreADiagnosticReason.InvalidCellTracker,
                                     packedShapeId, entityIndex, row, chunkIndex,
                                     cellTrackerId, newTreeType, newCellCount, -1,
                                     fatMinX, fatMinY, fatMaxX, fatMaxY,
                                     newMinCX, newMaxCX, newMinCY, newMaxCY,
                                     worldMinX, worldMinY, worldMaxX, worldMaxY,
                                     localMinX, localMinY, localMaxX, localMaxY,
                                     posXRaw, posYRaw, rotCRaw, rotSRaw);
                System.Threading.Interlocked.Exchange(ref RequestBuffers->GlobalOverflowFlag, 1);
                return;
            }

            if ((uint)newCellCount > CellTrackerStore.MaxCellSpan)
            {
                RecordPreADiagnostic(PreADiagnosticReason.NewCellSpanExceeded,
                                     packedShapeId, entityIndex, row, chunkIndex,
                                     cellTrackerId, newTreeType, newCellCount, -1,
                                     fatMinX, fatMinY, fatMaxX, fatMaxY,
                                     newMinCX, newMaxCX, newMinCY, newMaxCY,
                                     worldMinX, worldMinY, worldMaxX, worldMaxY,
                                     localMinX, localMinY, localMaxX, localMaxY,
                                     posXRaw, posYRaw, rotCRaw, rotSRaw);
                System.Threading.Interlocked.Exchange(ref RequestBuffers->GlobalOverflowFlag, 1);
                return;
            }

            int oldCellCount = CellTracker->GetCellCount(cellTrackerId);
            if ((uint)oldCellCount > CellTrackerStore.MaxCellSpan)
            {
                RecordPreADiagnostic(PreADiagnosticReason.OldCellSpanInvalid,
                                     packedShapeId, entityIndex, row, chunkIndex,
                                     cellTrackerId, newTreeType, newCellCount, oldCellCount,
                                     fatMinX, fatMinY, fatMaxX, fatMaxY,
                                     newMinCX, newMaxCX, newMinCY, newMaxCY,
                                     worldMinX, worldMinY, worldMaxX, worldMaxY,
                                     localMinX, localMinY, localMaxX, localMaxY,
                                     posXRaw, posYRaw, rotCRaw, rotSRaw);
                System.Threading.Interlocked.Exchange(ref RequestBuffers->GlobalOverflowFlag, 1);
                return;
            }

            int* oldProxyKeys = CellTracker->GetProxyKeys(cellTrackerId);
            int* oldCellIndices = CellTracker->GetCellIndices(cellTrackerId);
            byte oldTreeType = CellTracker->GetTreeType(cellTrackerId);

            int changedIndex = ChangedShapes->Append(packedShapeId, cellTrackerId, newTreeType);
            if (changedIndex < 0)
            {
                RecordPreADiagnostic(PreADiagnosticReason.ChangedShapesOverflow,
                                     packedShapeId, entityIndex, row, chunkIndex,
                                     cellTrackerId, newTreeType, newCellCount, oldCellCount,
                                     fatMinX, fatMinY, fatMaxX, fatMaxY,
                                     newMinCX, newMaxCX, newMinCY, newMaxCY,
                                     worldMinX, worldMinY, worldMaxX, worldMaxY,
                                     localMinX, localMinY, localMaxX, localMaxY,
                                     posXRaw, posYRaw, rotCRaw, rotSRaw);
                // ChangedShapes 溢出: 同步设置 GlobalOverflowFlag, 使 Phase A/Post-A 整体 skip,
                // 避免 BVH/CellTracker 出现不一致的部分更新状态。
                System.Threading.Interlocked.Exchange(ref RequestBuffers->GlobalOverflowFlag, 1);
                return;
            }

            // 保存旧 ProxyKeys 快照: Phase A create 可能覆盖同一 Shape 的 slot,
            // Post-A 必须从此快照读取 retained remap 的 ProxyKey, 不可从 CellTracker 读取。
            int* oldPKSnap = ChangedShapes->GetOldProxyKeysPtr(changedIndex);
            for (int s = 0; s < CellTrackerStore.MaxCellSpan; s++)
                oldPKSnap[s] = oldProxyKeys[s];

            int* newCellIndicesPtr = ChangedShapes->GetNewCellIndicesPtr(changedIndex);
            sbyte* sourceOldSlotsPtr = ChangedShapes->GetSourceOldSlotsPtr(changedIndex);

            // ─── 遍历 new Cell 范围: 确定 move vs create ───
            int newSlot = 0;
            for (int cy = newMinCY; cy <= newMaxCY; cy++)
            {
                for (int cx = newMinCX; cx <= newMaxCX; cx++)
                {
                    int cellIdx = cx + cy * GridWidth;

                    int oldSlot = (oldTreeType == newTreeType)
                        ? FindOldSlot(oldCellIndices, oldCellCount, cellIdx)
                        : -1;

                    newCellIndicesPtr[newSlot] = cellIdx;
                    sourceOldSlotsPtr[newSlot] = (sbyte)oldSlot;

                    if (oldSlot >= 0)
                    {
                        bool appended = RequestBuffers->AppendMove(cellIdx, packedShapeId, oldProxyKeys[oldSlot],
                                                                    fatMinX, fatMinY, fatMaxX, fatMaxY,
                                                                    anchorCell, newTreeType);
                        if (!appended)
                        {
                            RecordPreADiagnostic(PreADiagnosticReason.MoveRequestOverflow,
                                                 packedShapeId, entityIndex, row, chunkIndex,
                                                 cellTrackerId, newTreeType, newCellCount, oldCellCount,
                                                 fatMinX, fatMinY, fatMaxX, fatMaxY,
                                                 newMinCX, newMaxCX, newMinCY, newMaxCY,
                                                 worldMinX, worldMinY, worldMaxX, worldMaxY,
                                                 localMinX, localMinY, localMaxX, localMaxY,
                                                 posXRaw, posYRaw, rotCRaw, rotSRaw);
                        }
                    }
                    else
                    {
                        bool appended = RequestBuffers->AppendCreate(cellIdx, packedShapeId,
                                                                      fatMinX, fatMinY, fatMaxX, fatMaxY,
                                                                      anchorCell, newTreeType, newSlot,
                                                                      cellTrackerId);
                        if (!appended)
                        {
                            RecordPreADiagnostic(PreADiagnosticReason.CreateRequestOverflow,
                                                 packedShapeId, entityIndex, row, chunkIndex,
                                                 cellTrackerId, newTreeType, newCellCount, oldCellCount,
                                                 fatMinX, fatMinY, fatMaxX, fatMaxY,
                                                 newMinCX, newMaxCX, newMinCY, newMaxCY,
                                                 worldMinX, worldMinY, worldMaxX, worldMaxY,
                                                 localMinX, localMinY, localMaxX, localMaxY,
                                                 posXRaw, posYRaw, rotCRaw, rotSRaw);
                        }
                    }
                    newSlot++;
                }
            }
            ChangedShapes->SetNewCellCount(changedIndex, (byte)newSlot);

            // ─── 清理 [newCellCount, MaxCellSpan) 范围 → -1 / -2 ───
            for (int slot = newSlot; slot < CellTrackerStore.MaxCellSpan; slot++)
            {
                newCellIndicesPtr[slot] = -1;
                sourceOldSlotsPtr[slot] = -2;
            }

            // ─── 遍历 old Cell 中不在 new 范围内的 → destroyList ───
            for (int i = 0; i < oldCellCount; i++)
            {
                if (oldProxyKeys[i] < 0) continue;
                int oldCellIdx = oldCellIndices[i];

                bool retained = (oldTreeType == newTreeType)
                    && FindNewSlot(newCellIndicesPtr, newSlot, oldCellIdx) >= 0;

                if (!retained)
                {
                    bool appended = RequestBuffers->AppendDestroy(oldCellIdx, packedShapeId,
                                                                  oldProxyKeys[i], oldTreeType);
                    if (!appended)
                    {
                        RecordPreADiagnostic(PreADiagnosticReason.DestroyRequestOverflow,
                                             packedShapeId, entityIndex, row, chunkIndex,
                                             cellTrackerId, oldTreeType, newCellCount, oldCellCount,
                                             fatMinX, fatMinY, fatMaxX, fatMaxY,
                                             newMinCX, newMaxCX, newMinCY, newMaxCY,
                                             worldMinX, worldMinY, worldMaxX, worldMaxY,
                                             localMinX, localMinY, localMaxX, localMaxY,
                                             posXRaw, posYRaw, rotCRaw, rotSRaw);
                    }
                }
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        void RecordPreADiagnostic(PreADiagnosticReason reason,
                                  int packedShapeId, int entityIndex, int row, int chunkIndex,
                                  int cellTrackerId, byte treeType, int newCellCount, int oldCellCount,
                                  int fatMinX, int fatMinY, int fatMaxX, int fatMaxY,
                                  int newMinCX, int newMaxCX, int newMinCY, int newMaxCY,
                                  int worldMinX, int worldMinY, int worldMaxX, int worldMaxY,
                                  int localMinX, int localMinY, int localMaxX, int localMaxY,
                                  long posXRaw, long posYRaw, long rotCRaw, long rotSRaw)
        {
            if (Diagnostics == null || Diagnostics->Records == null)
                return;

            Diagnostics->Add(new PreADiagnosticRecord
            {
                Reason = (int)reason,
                PackedShapeId = packedShapeId,
                EntityIndex = entityIndex,
                SlotIndex = SlotIndex,
                CellTrackerId = cellTrackerId,
                TreeType = treeType,
                Row = row,
                ChunkIndex = chunkIndex,
                NewCellCount = newCellCount,
                OldCellCount = oldCellCount,
                NewMinCX = newMinCX,
                NewMaxCX = newMaxCX,
                NewMinCY = newMinCY,
                NewMaxCY = newMaxCY,
                FatMinX = fatMinX,
                FatMinY = fatMinY,
                FatMaxX = fatMaxX,
                FatMaxY = fatMaxY,
                WorldMinX = worldMinX,
                WorldMinY = worldMinY,
                WorldMaxX = worldMaxX,
                WorldMaxY = worldMaxY,
                LocalMinX = localMinX,
                LocalMinY = localMinY,
                LocalMaxX = localMaxX,
                LocalMaxY = localMaxY,
                PosXRaw = posXRaw,
                PosYRaw = posYRaw,
                RotCRaw = rotCRaw,
                RotSRaw = rotSRaw,
                PosXQ16 = (int)(posXRaw >> 16),
                PosYQ16 = (int)(posYRaw >> 16),
                RotCQ16 = (int)(rotCRaw >> 16),
                RotSQ16 = (int)(rotSRaw >> 16),
            });
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        void RecordSuspiciousRotationDiagnostics(int rowBase, int hwm, int activeMask,
                                                  int* entityIndices, PhysBodyState* bodyStateArr,
                                                  ShapeCold* coldArr, ShapeBP* bpArr, int chunkIndex,
                                                  int4 posX, int4 posY, int4 rotC, int4 rotS,
                                                  int4 worldMinX, int4 worldMinY, int4 worldMaxX, int4 worldMaxY,
                                                  int4 fatMinX, int4 fatMinY, int4 fatMaxX, int4 fatMaxY,
                                                  long* colPosX, long* colPosY, long* colRotC, long* colRotS)
        {
            const long expectedLenSqQ16 = 1L << 16;
            const long lenSqToleranceQ16 = 1L << 10;

            for (int lane = 0; lane < 4; lane++)
            {
                if (((activeMask >> lane) & 1) == 0)
                    continue;

                int row = rowBase + lane;
                if (row >= hwm)
                    continue;

                int rotCQ16 = Lane(rotC, lane);
                int rotSQ16 = Lane(rotS, lane);
                long lenSqQ16 = ((long)rotCQ16 * rotCQ16 + (long)rotSQ16 * rotSQ16) >> 16;
                long lenSqDeltaQ16 = lenSqQ16 >= expectedLenSqQ16
                    ? lenSqQ16 - expectedLenSqQ16
                    : expectedLenSqQ16 - lenSqQ16;
                if (lenSqDeltaQ16 <= lenSqToleranceQ16)
                    continue;

                int fMinX = Lane(fatMinX, lane);
                int fMinY = Lane(fatMinY, lane);
                int fMaxX = Lane(fatMaxX, lane);
                int fMaxY = Lane(fatMaxY, lane);
                int wMinX = Lane(worldMinX, lane);
                int wMinY = Lane(worldMinY, lane);
                int wMaxX = Lane(worldMaxX, lane);
                int wMaxY = Lane(worldMaxY, lane);
                GetCellRange(wMinX, wMinY, wMaxX, wMaxY,
                             out int minCX, out int maxCX,
                             out int minCY, out int maxCY);

                int entityIdx = entityIndices[row];
                int packedShapeId = (entityIdx & 0x00FFFFFF) | (SlotIndex << 24);
                int cellTrackerId = coldArr[row].CellTrackerId;
                byte treeType = 1;
                if (bodyStateArr != null && bodyStateArr[row].BodyType == (byte)BodyType.Static)
                    treeType = 0;

                int newCellCount = (maxCX - minCX + 1) * (maxCY - minCY + 1);
                int oldCellCount = cellTrackerId >= 0 ? CellTracker->GetCellCount(cellTrackerId) : -1;
                RecordPreADiagnostic(PreADiagnosticReason.SuspiciousRotation,
                                     packedShapeId, entityIdx, row, chunkIndex,
                                     cellTrackerId, treeType, newCellCount, oldCellCount,
                                     fMinX, fMinY, fMaxX, fMaxY,
                                     minCX, maxCX, minCY, maxCY,
                                     wMinX, wMinY, wMaxX, wMaxY,
                                     bpArr[row].LocalMinX, bpArr[row].LocalMinY,
                                     bpArr[row].LocalMaxX, bpArr[row].LocalMaxY,
                                     colPosX[row], colPosY[row], colRotC[row], colRotS[row]);
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        static int Lane(int4 value, int lane)
        {
            switch (lane)
            {
                case 0: return value.x;
                case 1: return value.y;
                case 2: return value.z;
                default: return value.w;
            }
        }

        /// <summary>
        /// 在旧 CellIndices 数组中查找 cellIdx 匹配的 slot (线性扫描, MaxCellSpan ≤ 4)。
        /// <para>M02 要求: 必须按 oldCellIndices[i] == cellIdx 搜索, 不可从 slot/FatAABB 反推。</para>
        /// </summary>
        /// <param name="oldCellIndices">CellTrackerStore.GetCellIndices 返回的旧 Cell 索引数组</param>
        /// <param name="oldCellCount">CellTrackerStore.GetCellCount 返回的旧 Cell 数量</param>
        /// <param name="targetCellIdx">要查找的目标 Cell 全局索引</param>
        /// <returns>slot 索引 [0, MaxCellSpan), 或 -1 = 未找到</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        bool CellRangeMatchesExisting(int cellTrackerId, byte treeType,
                                      int minCX, int maxCX, int minCY, int maxCY)
        {
            if (cellTrackerId < 0) return false;
            if (CellTracker->GetTreeType(cellTrackerId) != treeType) return false;

            int expectedCount = (maxCX - minCX + 1) * (maxCY - minCY + 1);
            int oldCellCount = CellTracker->GetCellCount(cellTrackerId);
            if (oldCellCount != expectedCount) return false;

            int* oldCellIndices = CellTracker->GetCellIndices(cellTrackerId);
            for (int cy = minCY; cy <= maxCY; cy++)
            {
                for (int cx = minCX; cx <= maxCX; cx++)
                {
                    int cellIdx = cx + cy * GridWidth;
                    if (FindOldSlot(oldCellIndices, oldCellCount, cellIdx) < 0)
                        return false;
                }
            }

            return true;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        static int FindOldSlot(int* oldCellIndices, int oldCellCount, int targetCellIdx)
        {
            for (int i = 0; i < oldCellCount; i++)
            {
                if (oldCellIndices[i] == targetCellIdx)
                    return i;
            }
            return -1;
        }

        /// <summary>
        /// 在新 CellIndices 数组中查找 cellIdx 匹配的 slot (线性扫描)。
        /// <para>用于 destroy 路径: 判断旧 Cell 是否被新范围保留。</para>
        /// </summary>
        /// <param name="newCellIndices">ChangedShapeBuffer 中当前 entry 的 NewCellIndices 指针</param>
        /// <param name="newCellCount">新的 Cell 覆盖数量</param>
        /// <param name="targetCellIdx">要查找的目标 Cell 全局索引</param>
        /// <returns>newSlot 索引 [0, newCellCount), 或 -1 = 未找到</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        static int FindNewSlot(int* newCellIndices, int newCellCount, int targetCellIdx)
        {
            for (int i = 0; i < newCellCount; i++)
            {
                if (newCellIndices[i] == targetCellIdx)
                    return i;
            }
            return -1;
        }

        // ═══════════════════════════════════════════════════════════════════
        //  Grid 工具函数
        // ═══════════════════════════════════════════════════════════════════

        /// <summary>
        /// 从 FatAABB (Q16.16) 计算覆盖的 Cell 范围 [minCX, maxCX] × [minCY, maxCY]。
        /// <para>CellSizeInv = (1L &lt;&lt; 32) / CellSize_Q16, 因此 fatQ16 * CellSizeInv >> 32 = fatQ16 / CellSize_Q16。</para>
        /// <para>与 PerCellBVHArray.GetCellRange 使用完全相同的公式, 确保 Cell 索引一致。</para>
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        void GetCellRange(int fatMinX, int fatMinY, int fatMaxX, int fatMaxY,
                          out int minCX, out int maxCX, out int minCY, out int maxCY)
        {
            minCX = math.clamp((int)(((long)fatMinX * CellSizeInv_Q16) >> 32), 0, GridWidth - 1);
            maxCX = math.clamp((int)(((long)fatMaxX * CellSizeInv_Q16) >> 32), 0, GridWidth - 1);
            minCY = math.clamp((int)(((long)fatMinY * CellSizeInv_Q16) >> 32), 0, GridHeight - 1);
            maxCY = math.clamp((int)(((long)fatMaxY * CellSizeInv_Q16) >> 32), 0, GridHeight - 1);
        }

        // ═══════════════════════════════════════════════════════════════════
        //  SIMD 辅助: Q16 安全乘法
        // ═══════════════════════════════════════════════════════════════════

        /// <summary>
        /// Q16.16 定点数安全乘法。使用 int64 中间结果避免 int32 溢出。
        /// <para>ARM NEON: Burst 展开为 4 × (smull + shift)。</para>
        /// <para>x86 AVX2: _mm256_mul_epi32 (32→64 乘法)。</para>
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        static int4 MulQ16(int4 a, int4 b)
        {
            return new int4(
                (int)(((long)a.x * b.x) >> 16),
                (int)(((long)a.y * b.y) >> 16),
                (int)(((long)a.z * b.z) >> 16),
                (int)(((long)a.w * b.w) >> 16));
        }

        // ═══════════════════════════════════════════════════════════════════
        //  Chunk 数据加载辅助 (AoS companion → 标量展开)
        // ═══════════════════════════════════════════════════════════════════

        /// <summary>
        /// 从 AliveMask/SleepMask 的 ulong 位图中加载 4 个连续 bit。
        /// </summary>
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

        /// <summary>
        /// 从 int64 SoA 列加载 4 个值并量化为 Q16.16 int32 (>> 16)。
        /// <para>超过 HWM 的 lane 填 0。</para>
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        static bool4 LoadValidEntityMask4(int* entityIndices, int row, int hwm)
        {
            return new bool4(
                entityIndices[row + 0]!=0,
                entityIndices[row + 1]!=0,
                 entityIndices[row + 2] !=0,
                 entityIndices[row + 3] !=0);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        static int4 QuantizeLoad4(long* col, int row, int hwm)
        {
            return new int4(
                row + 0 < hwm ? (int)(col[row + 0] >> 16) : 0,
                row + 1 < hwm ? (int)(col[row + 1] >> 16) : 0,
                row + 2 < hwm ? (int)(col[row + 2] >> 16) : 0,
                row + 3 < hwm ? (int)(col[row + 3] >> 16) : 0);
        }

        /// <summary>
        /// 从 ShapeBP AoS 数组加载 4 个 LocalAABB (标量展开, Companion AoS 布局)。
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        static void LoadLocalAABB4(ShapeBP* bpArr, int row, int hwm,
                                    out int4 minX, out int4 minY, out int4 maxX, out int4 maxY)
        {
            minX = int4.zero; minY = int4.zero; maxX = int4.zero; maxY = int4.zero;
            for (int i = 0; i < 4 && row + i < hwm; i++)
            {
                ref var bp = ref bpArr[row + i];
                minX[i] = bp.LocalMinX;
                minY[i] = bp.LocalMinY;
                maxX[i] = bp.LocalMaxX;
                maxY[i] = bp.LocalMaxY;
            }
        }

        /// <summary>
        /// 从 ShapeCold AoS 数组加载 4 个旧 FatAABB (标量展开)。
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        static void LoadOldFatAABB4(ShapeCold* coldArr, int row, int hwm,
                                     out int4 minX, out int4 minY, out int4 maxX, out int4 maxY)
        {
            minX = int4.zero; minY = int4.zero; maxX = int4.zero; maxY = int4.zero;
            for (int i = 0; i < 4 && row + i < hwm; i++)
            {
                ref var cold = ref coldArr[row + i];
                minX[i] = cold.FatMinX;
                minY[i] = cold.FatMinY;
                maxX[i] = cold.FatMaxX;
                maxY[i] = cold.FatMaxY;
            }
        }

        /// <summary>
        /// 将新 FatAABB 写回 ShapeCold AoS 数组 (标量展开, select 结果安全写回)。
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        static void WriteBackFatAABB4(ShapeCold* coldArr, int row, int hwm,
                                       int4 minX, int4 minY, int4 maxX, int4 maxY)
        {
            for (int i = 0; i < 4 && row + i < hwm; i++)
            {
                coldArr[row + i].FatMinX = minX[i];
                coldArr[row + i].FatMinY = minY[i];
                coldArr[row + i].FatMaxX = maxX[i];
                coldArr[row + i].FatMaxY = maxY[i];
            }
        }

        /// <summary>
        /// 将 WorldAABB 写入临时 SoA 数组 (int4 批量存储)。
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        static void StoreTempAABB4(int* minX, int* minY, int* maxX, int* maxY,
                                    int row, int4 wMinX, int4 wMinY, int4 wMaxX, int4 wMaxY)
        {
            *(int4*)(minX + row) = wMinX;
            *(int4*)(minY + row) = wMinY;
            *(int4*)(maxX + row) = wMaxX;
            *(int4*)(maxY + row) = wMaxY;
        }
    }
}
