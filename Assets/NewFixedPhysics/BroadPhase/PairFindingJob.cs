// ═══════════════════════════════════════════════════════════════════════════════
// PairFindingJob.cs
// 计划归属: impl-broadphase — M02 BroadPhase 碰撞管线
// 计划文件: .cursor/plans/ecs_physics_full_v1_3c2cbe30.plan.md
// 对应文档: Docs/Modules/M02/BroadPhaseJobs.md §Phase B (PairFindingJob)
// 功能概述: Phase B per-Cell 双树查询 Pair-Finding。
//          对每个 Cell 的 MovedShapeList 中的 Shape, 查询 DynamicTree (DD 对) + StaticTree (DS 对)。
//          三重过滤: AnchorCell 去重 → 自碰撞排除 → Filter。
//          EnsureGathered: PackedShapeId 双源 Gather (Body Chunk + Companion Chunk)。
//          输出: CellNarrowBuffer (DD/DS 分离, L1 驻留)。
//          溢出: 不在 Job 内扩容, 只记录 OverflowCellIds, 交给 BroadPhaseSystem 同帧 Retry。
// ═══════════════════════════════════════════════════════════════════════════════

using System.Runtime.CompilerServices;
using CustomECS;
using Unity.Burst;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Jobs;
using Unity.Mathematics;

namespace CustomECS.Physics
{
    /// <summary>
    /// Phase B: per-Cell 双树查询 Pair-Finding。IJobParallelFor 范围 [0, CellCount)。
    /// <para>对每个 Cell 的 MovedShapeList 中的 Shape, 查询 DynamicTree (DD 对) + StaticTree (DS 对)。</para>
    /// <para>pairCallback 三重过滤: AnchorCell 去重 → 自碰撞排除 → Filter。</para>
    /// <para>EnsureGathered: PackedShapeId → EntityStore → Body Chunk + Companion, 双源 Gather。</para>
    /// <para>输出: CellNarrowBuffer (DD/DS 分离, L1 驻留)。</para>
    /// <para>溢出: 不在 Job 内扩容, 只记录 OverflowFlag, 交给 BroadPhaseSystem Complete 后同帧 Retry。</para>
    /// <para>全 Cell 调度 + early-exit: 调度范围为全部 Cell (不依赖 DirtyCellCount),
    /// MovedList.Count == 0 的 Cell 直接跳过 (~1ns), 消除 DirtyCellCollector 同步点,
    /// 实现 Phase A → Post-A → Phase B 纯 JobHandle 链式调度。</para>
    /// <para>对应文档: Docs/Modules/M02/BroadPhaseJobs.md §Phase B</para>
    /// </summary>
    [BurstCompile]
    public unsafe struct PairFindingJob : IJobParallelFor
    {
        // ─── per-Cell BVH (只读) ───

        /// <summary>per-Cell DynamicTree 数组 (DD 查询)</summary>
        [ReadOnly] [NativeDisableUnsafePtrRestriction] public CellBVHTree* DynamicTrees;

        /// <summary>per-Cell StaticTree 数组 (DS 查询)</summary>
        [ReadOnly] [NativeDisableUnsafePtrRestriction] public CellBVHTree* StaticTrees;

        // ─── Phase A 输出 ───

        /// <summary>per-Cell MovedShapeList (Phase A 输出)</summary>
        [ReadOnly] [NativeDisableUnsafePtrRestriction] public CellMovedList* MovedLists;

        // ─── 输出 ───

        /// <summary>per-Cell NarrowPhase Buffer (Phase B 写入)</summary>
        [NativeDisableUnsafePtrRestriction] public CellNarrowBuffer* CellBuffers;

        /// <summary>per-Cell persistent BroadPhase pair cache.</summary>
        [NativeDisableUnsafePtrRestriction] public BroadPhasePairCache* PairCache;

        // ─── ECS 数据源 (EnsureGathered 用) ───

        /// <summary>EntityStore 指针 (entityIndex → ArchetypeIndex/ChunkIndex/RowInChunk)</summary>
        [ReadOnly] [NativeDisableUnsafePtrRestriction] public EntityStore* EntityStore;

        /// <summary>Archetype 数组指针 (Archetypes[archIndex] → Chunk/Companion 访问)</summary>
        [ReadOnly] [NativeDisableUnsafePtrRestriction] public Archetype* Archetypes;

        /// <summary>BitIndex / GeoSize 查找表 (主线程 Build, Job 只读)</summary>
        [ReadOnly] [NativeDisableUnsafePtrRestriction] public GatherLookup* Lookup;

        // ─── BodyCold 连体碰撞抑制 ───

        /// <summary>
        /// BodyCold.NoCollideBodyIds SoA 列指针 (IndexMapped, 按 EntityIndex 索引)。
        /// <para>int4 per body: 最多 4 个禁止碰撞的 Body 索引, 未使用 slot = -1。</para>
        /// <para>由 JointStore 维护, EnsureGathered 复制到 CellNarrowBuffer.NoCollideBodyIds。</para>
        /// </summary>
        [ReadOnly] [NativeDisableUnsafePtrRestriction] public int4* BodyColdNoCollideIds;

        // ─── 容量限制 ───

        /// <summary>每 Cell 最大 unique shape 容量 (来自 TransientNarrowPhaseBuffers.MaxShapesPerCell)</summary>
        public int MaxShapesPerCell;

        /// <summary>每 Cell 最大候选对容量 (DD 和 DS 各自; 来自 TransientNarrowPhaseBuffers.MaxPairsPerCell)</summary>
        public int MaxPairsPerCell;

        public int GridWidth;
        public int GridHeight;
        public int CellSizeInv_Q16;

        [NativeDisableUnsafePtrRestriction]
        public PhysicsJobCompletionTraceBuffer* CompletionTrace;

#pragma warning disable 0649
        [NativeSetThreadIndex] int _threadIndex;
#pragma warning restore 0649

        struct ShapeCellBounds
        {
            public ShapeCold Cold;
            public int WorldMinX;
            public int WorldMinY;
            public int WorldMaxX;
            public int WorldMaxY;
        }

        /// <summary>
        /// 处理一个 Cell 的 pair-finding。
        /// <para>对每个 moved shape: 用其 FatAABB 查询 DynamicTree (DD) + StaticTree (DS),</para>
        /// <para>三重过滤后写入 CellNarrowBuffer。</para>
        /// <para>BVH Query 使用 per-Cell 预分配的 QueryResultsBuf, 截断时置 OverflowFlag 触发 Resize+Retry。</para>
        /// <para>全 Cell 调度: cellIndex 即为 Cell 全局索引, MovedList 为空的 Cell 直接 early-exit。</para>
        /// </summary>
        /// <param name="cellIndex">Cell 全局索引 [0, CellCount)</param>
        public void Execute(int cellIndex)
        {
            int cellIdx = cellIndex;
            ref var buf = ref CellBuffers[cellIdx];
            buf.Reset();

            ref var pairList = ref PairCache->CellPairs[cellIdx];
            EmitCachedPairs(cellIdx, ref buf, ref pairList);
            int movedCount = 0;

            ref var movedList = ref MovedLists[cellIdx];
            if (!buf.OverflowFlag)
                movedCount = movedList.Count;
            if (buf.OverflowFlag || movedCount == 0)
            {
                RecordCompletionTrace(cellIdx, movedCount, ref buf);
                return;
            }

            ref var dynTree = ref DynamicTrees[cellIdx];
            ref var statTree = ref StaticTrees[cellIdx];

            int* queryResults = buf.QueryResultsBuf;
            int  queryCap     = buf.QueryResultsCap;

            for (int i = 0; i < movedCount; i++)
            {
                if (buf.OverflowFlag) break;

                int movedPackedId = movedList.PackedShapeIds[i];
                int movedProxyKey = movedList.ProxyKeys[i];
                ushort movedAnchorCell = movedList.AnchorCells[i];
                int movedFatMinX = movedList.FatMinX[i];
                int movedFatMinY = movedList.FatMinY[i];
                int movedFatMaxX = movedList.FatMaxX[i];
                int movedFatMaxY = movedList.FatMaxY[i];

                int movedLocalIdx = EnsureGathered(ref buf, movedPackedId, movedAnchorCell,
                                                   CellNarrowGatherFailureStages.MovedShape);
                if (movedLocalIdx < 0) break;

                // ─── 查询 1: DynamicTree → DD 对 ───
                int ddHitCount = 0;
                bool ddTruncated = dynTree.Query(movedFatMinX, movedFatMinY, movedFatMaxX, movedFatMaxY,
                                                 ulong.MaxValue, queryResults, ref ddHitCount, queryCap);
                if (ddTruncated) { buf.MarkQueryOverflow(ddHitCount); break; }

                for (int j = 0; j < ddHitCount; j++)
                {
                    if (buf.OverflowFlag) break;
                    int hitProxyKey = queryResults[j];

                    if (hitProxyKey == movedProxyKey) continue;

                    long hitProxyData = dynTree.GetProxyData(hitProxyKey);
                    int hitPackedId = (int)(hitProxyData & 0xFFFFFFFF);
                    ushort hitAnchorCell = (ushort)((hitProxyData >> 32) & 0xFFFF);

                    TryAddPair_DD(ref buf, ref pairList, movedPackedId, hitPackedId,
                                  movedLocalIdx, movedAnchorCell, hitAnchorCell, cellIdx);
                }

                // ─── 查询 2: StaticTree → DS 对 ───
                int dsHitCount = 0;
                bool dsTruncated = statTree.Query(movedFatMinX, movedFatMinY, movedFatMaxX, movedFatMaxY,
                                                  ulong.MaxValue, queryResults, ref dsHitCount, queryCap);
                if (dsTruncated) { buf.MarkQueryOverflow(dsHitCount); break; }

                for (int j = 0; j < dsHitCount; j++)
                {
                    if (buf.OverflowFlag) break;
                    int hitProxyKey = queryResults[j];

                    long hitProxyData = statTree.GetProxyData(hitProxyKey);
                    int hitPackedId = (int)(hitProxyData & 0xFFFFFFFF);
                    ushort hitAnchorCell = (ushort)((hitProxyData >> 32) & 0xFFFF);

                    TryAddPair_DS(ref buf, ref pairList, movedPackedId, hitPackedId,
                                  movedLocalIdx, movedAnchorCell, hitAnchorCell, cellIdx);
                }
            }

            RecordCompletionTrace(cellIdx, movedCount, ref buf);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        void RecordCompletionTrace(int cellIdx, int movedCount, ref CellNarrowBuffer buf)
        {
            PhysicsJobCompletionTrace.Record(
                CompletionTrace,
                PhysicsJobCompletionTracePhase.BroadPhasePairFinding,
                _threadIndex,
                cellIdx,
                movedCount,
                buf.UniqueCount,
                buf.DDPairCount,
                buf.DSPairCount,
                buf.OverflowFlag ? 1 : 0,
                buf.OverflowReasonFlags);
        }

        // ═══════════════════════════════════════════════════════════════════════
        //  TryAddPair_DD — Dynamic-Dynamic 候选对过滤 + 记录
        // ═══════════════════════════════════════════════════════════════════════

        /// <summary>
        /// DD pair 过滤: 自身排除 → AnchorCell 去重 → 同 Body 自碰撞排除 → Filter → Gather → 记录。
        /// <para>AnchorCell 来自 BVH proxyData, 零 EntityStore 查找。</para>
        /// <para>ownerCell = min(movedAnchor, hitAnchor): 仅 anchor 最小的 Cell 负责生成此对, 避免跨 Cell 重复。</para>
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        void EmitCachedPairs(int cellIdx, ref CellNarrowBuffer buf, ref CellBroadPhasePairList pairList)
        {
            int i = 0;
            while (i < pairList.Count)
            {
                int packedA = pairList.PackedShapeIdA[i];
                int packedB = pairList.PackedShapeIdB[i];
                byte pairType = pairList.PairTypes[i];

                if (!TryReadShapeCellBounds(packedA, out ShapeCellBounds boundsA) ||
                    !TryReadShapeCellBounds(packedB, out ShapeCellBounds boundsB) ||
                    !FatAabbOverlaps(in boundsA.Cold, in boundsB.Cold))
                {
                    pairList.RemoveAtSwapBack(i);
                    continue;
                }

                ushort anchorA = ComputeAnchorCell(in boundsA);
                ushort anchorB = ComputeAnchorCell(in boundsB);
                int ownerCell = ComputePairOwnerCell(in boundsA, in boundsB);
                if (ownerCell != cellIdx)
                {
                    pairList.RemoveAtSwapBack(i);
                    continue;
                }

                pairList.AnchorCellA[i] = anchorA;
                pairList.AnchorCellB[i] = anchorB;

                bool filterPass;
                bool emitted = EmitCachedPairToBuffer(ref buf, packedA, packedB, anchorA, anchorB, pairType, out filterPass);
                if (!emitted) return;

                if (!filterPass)
                {
                    pairList.RemoveAtSwapBack(i);
                    continue;
                }

                i++;
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        bool EmitCachedPairToBuffer(ref CellNarrowBuffer buf,
                                    int packedA, int packedB,
                                    ushort anchorA, ushort anchorB,
                                    byte pairType, out bool filterPass)
        {
            filterPass = false;

            int localA = EnsureGathered(ref buf, packedA, anchorA,
                                        CellNarrowGatherFailureStages.CachedPairA);
            if (localA < 0) return false;

            int localB = EnsureGathered(ref buf, packedB, anchorB,
                                        CellNarrowGatherFailureStages.CachedPairB);
            if (localB < 0) return false;

            if (!PassesFilter(ref buf, localA, localB))
                return true;

            filterPass = true;
            return AppendPairToBuffer(ref buf, localA, localB, pairType);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        bool AppendPairToBuffer(ref CellNarrowBuffer buf, int localA, int localB, byte pairType)
        {
            if (pairType == PairType.DD)
            {
                if (buf.DDPairCount >= MaxPairsPerCell)
                { buf.MarkOverflow(CellNarrowOverflowReasons.DDPairs); return false; }

                buf.DDPairA[buf.DDPairCount] = (ushort)localA;
                buf.DDPairB[buf.DDPairCount] = (ushort)localB;
                buf.DDPairCount++;
                return true;
            }

            if (buf.DSPairCount >= MaxPairsPerCell)
            { buf.MarkOverflow(CellNarrowOverflowReasons.DSPairs); return false; }

            buf.DSPairA[buf.DSPairCount] = (ushort)localA;
            buf.DSPairB[buf.DSPairCount] = (ushort)localB;
            buf.DSPairCount++;
            return true;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        bool PassesFilter(ref CellNarrowBuffer buf, int localA, int localB)
        {
            uint catA = buf.FilterCategory[localA], maskA = buf.FilterMask[localA];
            uint catB = buf.FilterCategory[localB], maskB = buf.FilterMask[localB];
            return (catA & maskB) != 0 & (catB & maskA) != 0;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        static void NormalizeDDPair(int packedA, int packedB, ushort anchorA, ushort anchorB,
                                    int localA, int localB,
                                    out int outPackedA, out int outPackedB,
                                    out ushort outAnchorA, out ushort outAnchorB,
                                    out int outLocalA, out int outLocalB)
        {
            if ((uint)packedA <= (uint)packedB)
            {
                outPackedA = packedA;
                outPackedB = packedB;
                outAnchorA = anchorA;
                outAnchorB = anchorB;
                outLocalA = localA;
                outLocalB = localB;
                return;
            }

            outPackedA = packedB;
            outPackedB = packedA;
            outAnchorA = anchorB;
            outAnchorB = anchorA;
            outLocalA = localB;
            outLocalB = localA;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        bool TryReadShapeCellBounds(int packedShapeId, out ShapeCellBounds bounds)
        {
            bounds = default;

            int entityIndex = packedShapeId & 0x00FFFFFF;
            int shapeSlot = (packedShapeId >> 24) & 0xFF;

            EntityInfo* info = EntityStore->GetInfoUnchecked(entityIndex);
            if (info->ArchetypeIndex < 0) return false;

            Archetype* arch = &Archetypes[info->ArchetypeIndex];
            if (shapeSlot >= arch->CompanionSlotCount) return false;
            if (((arch->CompanionSlotMask >> shapeSlot) & 1u) == 0) return false;

            ArchetypeChunk chunk = arch->GetChunk(info->ChunkIndex);
            byte* companion = chunk.GetCompanionSlot(shapeSlot);
            if (companion == null) return false;

            int row = info->RowInChunk;
            int bpOffset = arch->CompanionLayouts[0].Offset;
            int coldOffset = arch->CompanionLayouts[2].Offset;
            ShapeBP* bpArr = (ShapeBP*)(companion + bpOffset);
            ShapeCold* coldArr = (ShapeCold*)(companion + coldOffset);
            bounds.Cold = coldArr[row];

            int xfLocalIdx = arch->GetComponentLocalIndex(Lookup->TransformBitIndex);
            if (xfLocalIdx < 0) return false;

            int xfStart = arch->FieldStartIndices[xfLocalIdx];
            long* colPosX = (long*)(chunk.Buffer + arch->FieldOffsets[xfStart + 0]);
            long* colPosY = (long*)(chunk.Buffer + arch->FieldOffsets[xfStart + 1]);
            long* colRotC = (long*)(chunk.Buffer + arch->FieldOffsets[xfStart + 2]);
            long* colRotS = (long*)(chunk.Buffer + arch->FieldOffsets[xfStart + 3]);

            ComputeWorldAabb(in bpArr[row],
                             (int)(colPosX[row] >> 16),
                             (int)(colPosY[row] >> 16),
                             (int)(colRotC[row] >> 16),
                             (int)(colRotS[row] >> 16),
                             out bounds.WorldMinX,
                             out bounds.WorldMinY,
                             out bounds.WorldMaxX,
                             out bounds.WorldMaxY);
            return true;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        static void ComputeWorldAabb(in ShapeBP bp, int posX, int posY, int rotC, int rotS,
                                     out int minX, out int minY, out int maxX, out int maxY)
        {
            int halfExtX = (bp.LocalMaxX - bp.LocalMinX) >> 1;
            int halfExtY = (bp.LocalMaxY - bp.LocalMinY) >> 1;
            int centerX = (bp.LocalMaxX + bp.LocalMinX) >> 1;
            int centerY = (bp.LocalMaxY + bp.LocalMinY) >> 1;

            int absRotC = math.abs(rotC);
            int absRotS = math.abs(rotS);
            int worldHalfW = MulQ16(absRotC, halfExtX) + MulQ16(absRotS, halfExtY);
            int worldHalfH = MulQ16(absRotS, halfExtX) + MulQ16(absRotC, halfExtY);
            int worldCenterX = posX + MulQ16(rotC, centerX) - MulQ16(rotS, centerY);
            int worldCenterY = posY + MulQ16(rotS, centerX) + MulQ16(rotC, centerY);

            minX = worldCenterX - worldHalfW;
            minY = worldCenterY - worldHalfH;
            maxX = worldCenterX + worldHalfW;
            maxY = worldCenterY + worldHalfH;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        static int MulQ16(int a, int b)
        {
            return (int)(((long)a * b) >> 16);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        ushort ComputeAnchorCell(in ShapeCellBounds bounds)
        {
            int cx = math.clamp((int)(((long)bounds.WorldMinX * CellSizeInv_Q16) >> 32), 0, GridWidth - 1);
            int cy = math.clamp((int)(((long)bounds.WorldMinY * CellSizeInv_Q16) >> 32), 0, GridHeight - 1);
            return (ushort)(cx + cy * GridWidth);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        int ComputePairOwnerCell(in ShapeCellBounds a, in ShapeCellBounds b)
        {
            if (!FatAabbOverlaps(in a.Cold, in b.Cold)) return -1;

            GetCellRange(in a, out int aMinX, out int aMaxX, out int aMinY, out int aMaxY);
            GetCellRange(in b, out int bMinX, out int bMaxX, out int bMinY, out int bMaxY);

            // The owner must be a cell where both proxies are present.
            int overlapMinX = math.max(aMinX, bMinX);
            int overlapMinY = math.max(aMinY, bMinY);
            int overlapMaxX = math.min(aMaxX, bMaxX);
            int overlapMaxY = math.min(aMaxY, bMaxY);

            if (overlapMinX > overlapMaxX || overlapMinY > overlapMaxY)
                return -1;

            return overlapMinX + overlapMinY * GridWidth;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        void GetCellRange(in ShapeCellBounds bounds, out int minX, out int maxX, out int minY, out int maxY)
        {
            minX = math.clamp((int)(((long)bounds.WorldMinX * CellSizeInv_Q16) >> 32), 0, GridWidth - 1);
            maxX = math.clamp((int)(((long)bounds.WorldMaxX * CellSizeInv_Q16) >> 32), 0, GridWidth - 1);
            minY = math.clamp((int)(((long)bounds.WorldMinY * CellSizeInv_Q16) >> 32), 0, GridHeight - 1);
            maxY = math.clamp((int)(((long)bounds.WorldMaxY * CellSizeInv_Q16) >> 32), 0, GridHeight - 1);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        static bool FatAabbOverlaps(in ShapeCold a, in ShapeCold b)
        {
            return a.FatMinX <= b.FatMaxX & a.FatMaxX >= b.FatMinX
                & a.FatMinY <= b.FatMaxY & a.FatMaxY >= b.FatMinY;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        void TryAddPair_DD(ref CellNarrowBuffer buf, ref CellBroadPhasePairList pairList,
                           int movedPackedId, int hitPackedId,
                           int movedLocalIdx, ushort movedAnchor, ushort hitAnchor, int currentCell)
        {
            // 1. 自身排除 (同一 Shape 不碰自己)
            if (movedPackedId == hitPackedId) return;

            // 2. AnchorCell 所有权去重: min(movedAnchor, hitAnchor) 必须等于 currentCell
            //    否则此对由另一个 Cell 负责生成
            if (!TryReadShapeCellBounds(movedPackedId, out ShapeCellBounds movedBounds) ||
                !TryReadShapeCellBounds(hitPackedId, out ShapeCellBounds hitBounds))
                return;

            int ownerCell = ComputePairOwnerCell(in movedBounds, in hitBounds);
            if (ownerCell != currentCell) return;

            // 3. 同 Body 自碰撞排除: 同一 Entity 的不同 Shape 不碰撞
            //    EntityIndex = PackedShapeId & 0x00FFFFFF
            int entityA = movedPackedId & 0x00FFFFFF;
            int entityB = hitPackedId & 0x00FFFFFF;
            if (entityA == entityB) return;

            // 4. EnsureGathered: hit shape 可能未 gather, 按需 gather
            int hitLocalIdx = EnsureGathered(ref buf, hitPackedId, hitAnchor,
                                             CellNarrowGatherFailureStages.DDHit);
            if (hitLocalIdx < 0) return;

            // 5. Filter 检查: 双向 AND — (catA & maskB) != 0 且 (catB & maskA) != 0 才通过
            //    与 CollisionFilterFunc.ShouldCollideFast 语义一致 (branchless bitwise OR 拒绝)
            if (!PassesFilter(ref buf, movedLocalIdx, hitLocalIdx)) return;

            NormalizeDDPair(movedPackedId, hitPackedId, movedAnchor, hitAnchor,
                            movedLocalIdx, hitLocalIdx,
                            out int packedA, out int packedB,
                            out ushort anchorA, out ushort anchorB,
                            out int localA, out int localB);

            bool added = pairList.TryAppendOrKeep(packedA, packedB, anchorA, anchorB, PairType.DD);
            if (pairList.OverflowFlag != 0) { buf.MarkOverflow(CellNarrowOverflowReasons.PairCache); return; }
            if (!added) return;

            AppendPairToBuffer(ref buf, localA, localB, PairType.DD);
        }

        // ═══════════════════════════════════════════════════════════════════════
        //  TryAddPair_DS — Dynamic-Static 候选对过滤 + 记录
        // ═══════════════════════════════════════════════════════════════════════

        /// <summary>
        /// DS pair 过滤: AnchorCell 去重 → Filter → Gather → 记录。
        /// <para>无同 Body 自碰撞排除 (Dynamic 和 Static 不属于同一 Body)。</para>
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        void TryAddPair_DS(ref CellNarrowBuffer buf, ref CellBroadPhasePairList pairList,
                           int movedPackedId, int hitPackedId,
                           int movedLocalIdx, ushort movedAnchor, ushort hitAnchor, int currentCell)
        {
            // 1. AnchorCell 所有权去重
            if (!TryReadShapeCellBounds(movedPackedId, out ShapeCellBounds movedBounds) ||
                !TryReadShapeCellBounds(hitPackedId, out ShapeCellBounds hitBounds))
                return;

            int ownerCell = ComputePairOwnerCell(in movedBounds, in hitBounds);
            if (ownerCell != currentCell) return;

            // 2. EnsureGathered: Static hit shape 按需 gather
            int hitLocalIdx = EnsureGathered(ref buf, hitPackedId, hitAnchor,
                                             CellNarrowGatherFailureStages.DSHit);
            if (hitLocalIdx < 0) return;

            // 3. Filter 检查: 双向 AND — 与 ShouldCollideFast 语义一致
            if (!PassesFilter(ref buf, movedLocalIdx, hitLocalIdx)) return;

            bool added = pairList.TryAppendOrKeep(
                movedPackedId, hitPackedId, movedAnchor, hitAnchor, PairType.DS);
            if (pairList.OverflowFlag != 0) { buf.MarkOverflow(CellNarrowOverflowReasons.PairCache); return; }
            if (!added) return;

            AppendPairToBuffer(ref buf, movedLocalIdx, hitLocalIdx, PairType.DS);
        }

        // ═══════════════════════════════════════════════════════════════════════
        //  EnsureGathered — 去重 Gather: PackedShapeId → CellNarrowBuffer
        // ═══════════════════════════════════════════════════════════════════════

        /// <summary>
        /// 双源 Gather: 若 PackedShapeId 已在 Buffer 中则直接返回索引, 否则从 ECS Chunk 读取并写入。
        /// <para>去重: 线性扫描 OrigPackedShapeIds[0..UniqueCount-1], 典型 UniqueCount &lt; 64 时命中 L1。</para>
        /// <para>Gather 路径: PackedShapeId → EntityStore lookup → (ArchetypeIndex, ChunkIndex, Row) →</para>
        /// <para>  Companion Chunk (ShapeBP: Filter/ShapeType/Flags, ShapeMat: Friction/Restitution) +</para>
        /// <para>  Body Chunk SoA (PhysTransform: PosX/PosY/RotC/RotS) +</para>
        /// <para>  Body Chunk AoS (Geometry blob: *Geo_N memcpy)。</para>
        /// </summary>
        /// <param name="buf">CellNarrowBuffer 引用</param>
        /// <param name="packedShapeId">PackedShapeId (SlotIndex(8 high) | EntityIndex(24 low))</param>
        /// <param name="anchorCell">该 Shape 的 AnchorCell (从 BVH proxyData 或 CellMovedList 获取)</param>
        /// <returns>Buffer 内索引 [0, UniqueCount); 容量不足返回 -1, 其他异常返回对应原因的负值。</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        int EnsureGathered(ref CellNarrowBuffer buf, int packedShapeId, ushort anchorCell, int stage)
        {
            for (int k = 0; k < buf.UniqueCount; k++)
            {
                if (buf.OrigPackedShapeIds[k] == packedShapeId)
                    return k;
            }

            if (buf.UniqueCount >= MaxShapesPerCell)
            {
                buf.MarkGatherFailure(CellNarrowGatherFailureReasons.ShapeCapacity, stage,
                                      packedShapeId, MaxShapesPerCell);
                return -1;
            }

            int entityIndex = packedShapeId & 0x00FFFFFF;
            int shapeSlot   = (packedShapeId >> 24) & 0xFF;

            EntityInfo* info = EntityStore->GetInfoUnchecked(entityIndex);
            if (info->ArchetypeIndex < 0)
            {
                buf.MarkGatherFailure(CellNarrowGatherFailureReasons.InvalidEntity, stage,
                                      packedShapeId, MaxShapesPerCell);
                return -CellNarrowGatherFailureReasons.InvalidEntity;
            }

            Archetype* arch = &Archetypes[info->ArchetypeIndex];
            if (shapeSlot >= arch->CompanionSlotCount)
            {
                buf.MarkGatherFailure(CellNarrowGatherFailureReasons.InvalidShapeSlot, stage,
                                      packedShapeId, MaxShapesPerCell);
                return -CellNarrowGatherFailureReasons.InvalidShapeSlot;
            }

            if (((arch->CompanionSlotMask >> shapeSlot) & 1u) == 0)
            {
                buf.MarkGatherFailure(CellNarrowGatherFailureReasons.MissingCompanionSlot, stage,
                                      packedShapeId, MaxShapesPerCell);
                return -CellNarrowGatherFailureReasons.MissingCompanionSlot;
            }

            ArchetypeChunk chunk = arch->GetChunk(info->ChunkIndex);
            byte* companion = chunk.GetCompanionSlot(shapeSlot);
            if (companion == null)
            {
                buf.MarkGatherFailure(CellNarrowGatherFailureReasons.NullCompanionSlot, stage,
                                      packedShapeId, MaxShapesPerCell);
                return -CellNarrowGatherFailureReasons.NullCompanionSlot;
            }

            int row = info->RowInChunk;

            int bufIdx = buf.UniqueCount++;
            buf.OrigPackedShapeIds[bufIdx] = packedShapeId;
            buf.AnchorCells[bufIdx] = anchorCell;
            buf.BodyIndices[bufIdx] = entityIndex;

            // ─── Companion: ShapeBP (Filter / ShapeType / Flags) ───
            int bpOffset  = arch->CompanionLayouts[0].Offset;
            int matOffset = arch->CompanionLayouts[1].Offset;
            ShapeBP*  bp  = (ShapeBP*)(companion + bpOffset) + row;
            ShapeMat* mat = (ShapeMat*)(companion + matOffset) + row;

            buf.FilterCategory[bufIdx]      = bp->CategoryBits;
            buf.FilterMask[bufIdx]          = bp->MaskBits;
            buf.FilterGroup[bufIdx]         = bp->GroupIndex;
            buf.ShapeFlags[bufIdx]          = bp->Flags;
            buf.ShapeTypes[bufIdx]          = bp->ShapeType;
            buf.MaterialFriction[bufIdx]    = mat->Friction;
            buf.MaterialRestitution[bufIdx] = mat->Restitution;

            // ─── PhysTransform SoA: PosX / PosY / RotC / RotS ───
            int xfLocalIdx = arch->GetComponentLocalIndex(Lookup->TransformBitIndex);
            int xfStart    = arch->FieldStartIndices[xfLocalIdx];
            long* colPosX = (long*)(chunk.Buffer + arch->FieldOffsets[xfStart + 0]);
            long* colPosY = (long*)(chunk.Buffer + arch->FieldOffsets[xfStart + 1]);
            long* colRotC = (long*)(chunk.Buffer + arch->FieldOffsets[xfStart + 2]);
            long* colRotS = (long*)(chunk.Buffer + arch->FieldOffsets[xfStart + 3]);

            buf.TransformPosX[bufIdx] = colPosX[row];
            buf.TransformPosY[bufIdx] = colPosY[row];
            buf.TransformRotC[bufIdx] = colRotC[row];
            buf.TransformRotS[bufIdx] = colRotS[row];

            // ─── Geometry blob: InChunk AoS memcpy ───
            int shapeType = bp->ShapeType;
            if (shapeType < 5)
            {
                int geoBi   = Lookup->GeoBitIndices[shapeType * 4 + shapeSlot];
                int geoSize = Lookup->GeoSizes[shapeType];
                if (geoBi >= 0)
                {
                    int geoOff = arch->GetComponentOffset(geoBi);
                    if (geoOff >= 0)
                    {
                        byte* src = chunk.Buffer + geoOff + row * geoSize;
                        byte* dst = buf.GeometryBlobs + bufIdx * NarrowPhaseConstants.MaxGeoSize;
                        UnsafeUtility.MemCpy(dst, src, geoSize);
                    }
                }
            }

            // ─── NoCollideBodyIds: 从 BodyCold SoA 读取 (JointStore 维护, -1 = 无抑制) ───
            buf.NoCollideBodyIds[bufIdx] = BodyColdNoCollideIds[entityIndex];

            return bufIdx;
        }
    }
}
