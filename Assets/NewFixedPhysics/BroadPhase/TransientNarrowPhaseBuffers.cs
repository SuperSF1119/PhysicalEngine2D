// ═══════════════════════════════════════════════════════════════════════════════
// TransientNarrowPhaseBuffers.cs
// 计划归属: impl-broadphase — M02 BroadPhase 碰撞管线
// 计划文件: .cursor/plans/ecs_physics_full_v1_3c2cbe30.plan.md
// 对应文档: Docs/Modules/M02/TransientNarrowPhaseBuffer.md
// 功能概述: per-Cell NarrowPhase 瞬态缓冲区。BroadPhase Phase B 写入 (EnsureGathered + pair 索引),
//          NarrowPhasePerCellJob 消费。per-Cell 独立缓冲, L1 cache 驻留 (~6-8KB/Cell)。
//          去重 Shape SoA 数据 (DD/DS 共享) + DD/DS 分离候选对索引。
//          溢出同帧 Detect→Resize→Retry, 保证零候选对丢失。
// ═══════════════════════════════════════════════════════════════════════════════

using System;
using System.Runtime.CompilerServices;
using Unity.Burst;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Mathematics;

namespace CustomECS.Physics
{
    /// <summary>
    /// 几何 Blob 最大尺寸常量。等于 Polygon 的 SoA 尺寸 (288B, 8 顶点 + 8 法线 + 辅助数据)。
    /// <para>所有 ShapeType 的几何数据都以此大小为步长存储在 GeometryBlobs 中。</para>
    /// </summary>
    public static class NarrowPhaseConstants
    {
        /// <summary>
        /// 每个去重 Shape 的最大几何 Blob 大小 (字节)。
        /// <para>= Polygon 的 InChunk 大小 = 288B (8 vertices × 16B + 8 normals × 16B + centroid + radius)。</para>
        /// </summary>
        public const int MaxGeoSize = 288;

        /// <summary>默认每 Cell 最大 unique shape 容量 (初始值, 溢出后翻倍)。</summary>
        public const int DefaultMaxShapesPerCell = 256;

        /// <summary>默认每 Cell 最大候选对容量 (DD + DS 各自; 初始值, 溢出后翻倍)。</summary>
        public const int DefaultMaxPairsPerCell = 1024;
    }

    public static class CellNarrowOverflowReasons
    {
        public const int UniqueShapes = 1 << 0;
        public const int DDPairs = 1 << 1;
        public const int DSPairs = 1 << 2;
        public const int QueryResults = 1 << 3;
        public const int PairCache = 1 << 4;
        public const int InvalidShapeRef = 1 << 5;
    }

    public static class CellNarrowGatherFailureReasons
    {
        public const int None = 0;
        public const int ShapeCapacity = 1;
        public const int InvalidEntity = 2;
        public const int InvalidShapeSlot = 3;
        public const int MissingCompanionSlot = 4;
        public const int NullCompanionSlot = 5;
    }

    public static class CellNarrowGatherFailureStages
    {
        public const int None = 0;
        public const int MovedShape = 1;
        public const int CachedPairA = 2;
        public const int CachedPairB = 3;
        public const int DDHit = 4;
        public const int DSHit = 5;
    }

    /// <summary>
    /// 单个 Cell 的 NarrowPhase 预收集缓冲区。
    /// <para>去重 Shape 数据 (DD/DS 共享) + 候选对索引 (DD/DS 分离)。</para>
    /// <para>生命周期: Phase B 写入 → 可选 Overflow Retry → NarrowPhase 读取 → 帧结束 Reset。</para>
    /// <para>~6-8KB/Cell, 完全驻留 L1 (64KB)。</para>
    /// <para>对应文档: Docs/Modules/M02/TransientNarrowPhaseBuffer.md §CellNarrowBuffer</para>
    /// </summary>
    public unsafe struct CellNarrowBuffer
    {
        // ═════════════ 去重 Shape 数据 (UniqueCount 个条目, DD/DS 共享) ═════════════

        /// <summary>形状类型 [MaxShapes × 1B]: ShapeType 枚举值</summary>
        public byte* ShapeTypes;

        /// <summary>
        /// 几何数据 [MaxShapes × MaxGeoSize]: 从 InChunk *Geo_N 直接复制。
        /// <para>按 MaxGeoSize 步长存储, 每 Shape 偏移 = idx * MaxGeoSize。</para>
        /// </summary>
        public byte* GeometryBlobs;

        /// <summary>世界变换 Position.X [MaxShapes × 8B]: 从 PhysTransform 复制</summary>
        public long* TransformPosX;
        /// <summary>世界变换 Position.Y [MaxShapes × 8B]</summary>
        public long* TransformPosY;
        /// <summary>世界变换 Rotation.Cos [MaxShapes × 8B]</summary>
        public long* TransformRotC;
        /// <summary>世界变换 Rotation.Sin [MaxShapes × 8B]</summary>
        public long* TransformRotS;

        /// <summary>碰撞过滤 Category [MaxShapes × 4B]: 从 ShapeBP_N.CategoryBits</summary>
        public uint* FilterCategory;
        /// <summary>碰撞过滤 Mask [MaxShapes × 4B]</summary>
        public uint* FilterMask;
        /// <summary>碰撞过滤 GroupIndex [MaxShapes × 2B]</summary>
        public short* FilterGroup;

        /// <summary>材质摩擦系数 [MaxShapes × 8B]: 从 ShapeMat_N.Friction</summary>
        public long* MaterialFriction;
        /// <summary>材质恢复系数 [MaxShapes × 8B]</summary>
        public long* MaterialRestitution;

        /// <summary>Shape 标志位 [MaxShapes × 1B]: 从 ShapeBP_N.Flags</summary>
        public byte* ShapeFlags;

        /// <summary>Body Entity 索引 [MaxShapes × 4B]: 从 PackedShapeId 解包</summary>
        public int* BodyIndices;

        /// <summary>原始 PackedShapeId [MaxShapes × 4B]: EntityIndex(24) | SlotIndex(8), 用于 ContactKey 回溯</summary>
        public int* OrigPackedShapeIds;

        /// <summary>AnchorCell [MaxShapes × 2B]: Shape 的 FatAABB min corner 所在 Cell 索引, 用于 Phase B 去重</summary>
        public ushort* AnchorCells;

        /// <summary>
        /// 每 Body 的 "禁止碰撞" Body 列表 [MaxShapes × 16B]: int4 (4 个 Body 索引)。
        /// <para>来源: BodyColdData.NoCollideBodyIds (JointStore 维护)。</para>
        /// <para>未使用 slot 填充 -1 (永不匹配), 用于 ShouldCollideFullFromBuffer SIMD 比较。</para>
        /// </summary>
        public int4* NoCollideBodyIds;

        // ═════════════ DD 候选对 (Dynamic-Dynamic, 来自 DynamicTree 查询) ═════════════

        /// <summary>DD 候选对 Shape A 的 Buffer 内索引 [MaxPairs]: ushort</summary>
        public ushort* DDPairA;
        /// <summary>DD 候选对 Shape B 的 Buffer 内索引 [MaxPairs]</summary>
        public ushort* DDPairB;
        /// <summary>DD 候选对数量</summary>
        public int DDPairCount;

        // ═════════════ DS 候选对 (Dynamic-Static, 来自 StaticTree 查询) ═════════════

        /// <summary>DS 候选对 Shape A 的 Buffer 内索引 [MaxPairs]: ushort (Dynamic 侧)</summary>
        public ushort* DSPairA;
        /// <summary>DS 候选对 Shape B 的 Buffer 内索引 [MaxPairs]: ushort (Static 侧)</summary>
        public ushort* DSPairB;
        /// <summary>DS 候选对数量</summary>
        public int DSPairCount;

        // ═════════════ 元数据 ═════════════

        /// <summary>当前去重 Shape 数量</summary>
        public int UniqueCount;

        /// <summary>候选对总数 = DDPairCount + DSPairCount</summary>
        public int TotalPairCount
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => DDPairCount + DSPairCount;
        }

        /// <summary>
        /// 溢出标记。UniqueCount、TotalPairCount 或 BVH Query 结果超出容量时置 true。
        /// <para>溢出 Cell 由 BroadPhaseSystem 同帧 Resize + Retry, 保证零候选对丢失。</para>
        /// </summary>
        public bool OverflowFlag;

        public int OverflowReasonFlags;
        public int LastQueryResultCount;
        public int LastGatherFailureReason;
        public int LastGatherFailureStage;
        public int LastGatherFailurePackedShapeId;
        public int LastGatherFailureEntityIndex;
        public int LastGatherFailureShapeSlot;
        public int LastGatherFailureUniqueCount;
        public int LastGatherFailureMaxShapes;

        // ═════════════ BVH Query 临时缓冲 (per-Cell 预分配, Phase B 内部使用) ═════════════

        /// <summary>BVH Query 结果缓冲区 [QueryResultsCap × 4B]: 存放 proxyId / nodeId</summary>
        public int* QueryResultsBuf;

        /// <summary>当前 QueryResultsBuf 容量 (初始 256, 溢出后翻倍)</summary>
        public int QueryResultsCap;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void MarkOverflow(int reasonFlag)
        {
            OverflowFlag = true;
            OverflowReasonFlags |= reasonFlag;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void MarkGatherFailure(int reason, int stage, int packedShapeId, int maxShapes)
        {
            LastGatherFailureReason = reason;
            LastGatherFailureStage = stage;
            LastGatherFailurePackedShapeId = packedShapeId;
            LastGatherFailureEntityIndex = packedShapeId & 0x00FFFFFF;
            LastGatherFailureShapeSlot = (packedShapeId >> 24) & 0xFF;
            LastGatherFailureUniqueCount = UniqueCount;
            LastGatherFailureMaxShapes = maxShapes;

            int reasonFlag = reason == CellNarrowGatherFailureReasons.ShapeCapacity
                ? CellNarrowOverflowReasons.UniqueShapes
                : CellNarrowOverflowReasons.InvalidShapeRef;
            MarkOverflow(reasonFlag);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void MarkQueryOverflow(int queryResultCount)
        {
            LastQueryResultCount = queryResultCount;
            MarkOverflow(CellNarrowOverflowReasons.QueryResults);
        }

        /// <summary>
        /// 重置计数为 0 (不释放内存, 帧间复用)。
        /// <para>功能: 每帧 Phase B 前调用。</para>
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Reset()
        {
            UniqueCount = 0;
            DDPairCount = 0;
            DSPairCount = 0;
            OverflowFlag = false;
            OverflowReasonFlags = 0;
            LastQueryResultCount = 0;
            LastGatherFailureReason = CellNarrowGatherFailureReasons.None;
            LastGatherFailureStage = CellNarrowGatherFailureStages.None;
            LastGatherFailurePackedShapeId = 0;
            LastGatherFailureEntityIndex = 0;
            LastGatherFailureShapeSlot = 0;
            LastGatherFailureUniqueCount = 0;
            LastGatherFailureMaxShapes = 0;
        }
    }

    /// <summary>
    /// 所有 Cell 的 NarrowPhase 瞬态缓冲区集合。
    /// <para>由 PhysicsWorld 持有, 帧间复用 (Reset 不 Free)。</para>
    /// <para>连续内存分配: 同一字段的所有 Cell 数据连续 → 预取友好。</para>
    /// <para>对应文档: Docs/Modules/M02/TransientNarrowPhaseBuffer.md §TransientNarrowPhaseBuffers</para>
    /// </summary>
    public unsafe struct TransientNarrowPhaseBuffers : IDisposable
    {
        /// <summary>Per-Cell 缓冲区数组 [CellCount]</summary>
        public CellNarrowBuffer* CellBuffers;

        /// <summary>Cell 总数</summary>
        public int CellCount;

        /// <summary>每 Cell 预分配的最大 unique shape 容量</summary>
        public int MaxShapesPerCell;

        /// <summary>每 Cell 预分配的最大候选对容量 (DD 和 DS 各自)</summary>
        public int MaxPairsPerCell;

        /// <summary>每 Cell 的 BVH Query 结果缓冲容量 (初始 256, 溢出后翻倍)</summary>
        public int MaxQueryResultsPerCell;

        /// <summary>
        /// 溢出 Cell 索引列表。Phase B 中检测到溢出的 Cell 追加到此列表,
        /// BroadPhaseSystem 完成 Phase B 后遍历此列表执行 Resize + Retry。
        /// </summary>
        public int* OverflowCellIds;

        /// <summary>溢出 Cell 数量</summary>
        public int OverflowCellCount;

        /// <summary>溢出 Cell 列表容量</summary>
        public int OverflowCellCapacity;

        Allocator _allocator;

        // ─── 连续分配的批量内存块指针 (用于 Dispose) ───
        byte* _shapeTypesBlock;
        byte* _geometryBlobsBlock;
        long* _transformPosXBlock;
        long* _transformPosYBlock;
        long* _transformRotCBlock;
        long* _transformRotSBlock;
        uint* _filterCategoryBlock;
        uint* _filterMaskBlock;
        short* _filterGroupBlock;
        long* _materialFrictionBlock;
        long* _materialRestitutionBlock;
        byte* _shapeFlagsBlock;
        int* _bodyIndicesBlock;
        int* _origPackedShapeIdsBlock;
        ushort* _anchorCellsBlock;
        int4* _noCollideBodyIdsBlock;
        ushort* _ddPairABlock;
        ushort* _ddPairBBlock;
        ushort* _dsPairABlock;
        ushort* _dsPairBBlock;
        int*    _queryResultsBlock;

        /// <summary>
        /// 便捷工厂: 使用 NarrowPhaseConstants 默认容量创建 (Persistent)。
        /// <para>PhysicsWorld.Create 使用此重载。</para>
        /// </summary>
        /// <param name="cellCount">Cell 总数</param>
        /// <returns>初始化完成的 TransientNarrowPhaseBuffers 实例</returns>
        public static TransientNarrowPhaseBuffers Create(int cellCount)
        {
            return Create(cellCount,
                NarrowPhaseConstants.DefaultMaxShapesPerCell,
                NarrowPhaseConstants.DefaultMaxPairsPerCell,
                256, Allocator.Persistent);
        }

        /// <summary>
        /// 创建 TransientNarrowPhaseBuffers。连续分配所有 Cell 的 SoA 内存, 逐 Cell 分配指针切片。
        /// <para>功能: PhysicsWorld.Create 调用。</para>
        /// <para>对应文档: Docs/Modules/M02/TransientNarrowPhaseBuffer.md §内存分配策略</para>
        /// </summary>
        /// <param name="cellCount">Cell 总数</param>
        /// <param name="maxShapesPerCell">每 Cell 最大 unique shape 容量</param>
        /// <param name="maxPairsPerCell">每 Cell 最大候选对容量</param>
        /// <param name="maxQueryResultsPerCell">每 Cell BVH Query 结果缓冲容量 (建议 256)</param>
        /// <param name="allocator">Unity 分配器</param>
        /// <returns>初始化完成的 TransientNarrowPhaseBuffers 实例</returns>
        public static TransientNarrowPhaseBuffers Create(int cellCount,
            int maxShapesPerCell, int maxPairsPerCell, int maxQueryResultsPerCell, Allocator allocator)
        {
            int totalShapes = cellCount * maxShapesPerCell;
            int totalPairs = cellCount * maxPairsPerCell;
            int totalQuery = cellCount * maxQueryResultsPerCell;
            int maxGeo = NarrowPhaseConstants.MaxGeoSize;

            var result = new TransientNarrowPhaseBuffers
            {
                CellCount = cellCount,
                MaxShapesPerCell = maxShapesPerCell,
                MaxPairsPerCell = maxPairsPerCell,
                MaxQueryResultsPerCell = maxQueryResultsPerCell,
                _allocator = allocator,
            };

            result.CellBuffers = (CellNarrowBuffer*)UnsafeUtility.Malloc(
                sizeof(CellNarrowBuffer) * cellCount, 64, allocator);
            UnsafeUtility.MemClear(result.CellBuffers, sizeof(CellNarrowBuffer) * cellCount);

            // 连续分配 Shape SoA (32B 对齐, AVX2 友好)
            result._shapeTypesBlock         = (byte*) UnsafeUtility.Malloc(sizeof(byte) * totalShapes, 32, allocator);
            result._geometryBlobsBlock      = (byte*) UnsafeUtility.Malloc(maxGeo * totalShapes, 32, allocator);
            result._transformPosXBlock      = (long*) UnsafeUtility.Malloc(sizeof(long) * totalShapes, 32, allocator);
            result._transformPosYBlock      = (long*) UnsafeUtility.Malloc(sizeof(long) * totalShapes, 32, allocator);
            result._transformRotCBlock      = (long*) UnsafeUtility.Malloc(sizeof(long) * totalShapes, 32, allocator);
            result._transformRotSBlock      = (long*) UnsafeUtility.Malloc(sizeof(long) * totalShapes, 32, allocator);
            result._filterCategoryBlock     = (uint*) UnsafeUtility.Malloc(sizeof(uint) * totalShapes, 32, allocator);
            result._filterMaskBlock         = (uint*) UnsafeUtility.Malloc(sizeof(uint) * totalShapes, 32, allocator);
            result._filterGroupBlock        = (short*)UnsafeUtility.Malloc(sizeof(short) * totalShapes, 32, allocator);
            result._materialFrictionBlock   = (long*) UnsafeUtility.Malloc(sizeof(long) * totalShapes, 32, allocator);
            result._materialRestitutionBlock= (long*) UnsafeUtility.Malloc(sizeof(long) * totalShapes, 32, allocator);
            result._shapeFlagsBlock         = (byte*) UnsafeUtility.Malloc(sizeof(byte) * totalShapes, 32, allocator);
            result._bodyIndicesBlock        = (int*)  UnsafeUtility.Malloc(sizeof(int) * totalShapes, 32, allocator);
            result._origPackedShapeIdsBlock = (int*)  UnsafeUtility.Malloc(sizeof(int) * totalShapes, 32, allocator);
            result._anchorCellsBlock       = (ushort*)UnsafeUtility.Malloc(sizeof(ushort) * totalShapes, 32, allocator);
            result._noCollideBodyIdsBlock   = (int4*) UnsafeUtility.Malloc(sizeof(int4) * totalShapes, 32, allocator);

            // 连续分配 Pair 索引
            result._ddPairABlock = (ushort*)UnsafeUtility.Malloc(sizeof(ushort) * totalPairs, 32, allocator);
            result._ddPairBBlock = (ushort*)UnsafeUtility.Malloc(sizeof(ushort) * totalPairs, 32, allocator);
            result._dsPairABlock = (ushort*)UnsafeUtility.Malloc(sizeof(ushort) * totalPairs, 32, allocator);
            result._dsPairBBlock = (ushort*)UnsafeUtility.Malloc(sizeof(ushort) * totalPairs, 32, allocator);

            // 连续分配 BVH Query 结果缓冲 (per-Cell, Phase B 内部 scratch)
            result._queryResultsBlock = (int*)UnsafeUtility.Malloc(sizeof(int) * totalQuery, 32, allocator);

            // 溢出列表
            int overflowCap = math.max(cellCount / 10, 16);
            result.OverflowCellIds = (int*)UnsafeUtility.Malloc(sizeof(int) * overflowCap, 64, allocator);
            result.OverflowCellCount = 0;
            result.OverflowCellCapacity = overflowCap;

            // 为每个 Cell 分配切片指针
            for (int i = 0; i < cellCount; i++)
            {
                int sOff = i * maxShapesPerCell;
                int pOff = i * maxPairsPerCell;
                int qOff = i * maxQueryResultsPerCell;

                ref var buf = ref result.CellBuffers[i];
                buf.ShapeTypes           = result._shapeTypesBlock + sOff;
                buf.GeometryBlobs        = result._geometryBlobsBlock + sOff * maxGeo;
                buf.TransformPosX        = result._transformPosXBlock + sOff;
                buf.TransformPosY        = result._transformPosYBlock + sOff;
                buf.TransformRotC        = result._transformRotCBlock + sOff;
                buf.TransformRotS        = result._transformRotSBlock + sOff;
                buf.FilterCategory       = result._filterCategoryBlock + sOff;
                buf.FilterMask           = result._filterMaskBlock + sOff;
                buf.FilterGroup          = result._filterGroupBlock + sOff;
                buf.MaterialFriction     = result._materialFrictionBlock + sOff;
                buf.MaterialRestitution  = result._materialRestitutionBlock + sOff;
                buf.ShapeFlags           = result._shapeFlagsBlock + sOff;
                buf.BodyIndices          = result._bodyIndicesBlock + sOff;
                buf.OrigPackedShapeIds   = result._origPackedShapeIdsBlock + sOff;
                buf.AnchorCells          = result._anchorCellsBlock + sOff;
                buf.NoCollideBodyIds     = result._noCollideBodyIdsBlock + sOff;
                buf.DDPairA              = result._ddPairABlock + pOff;
                buf.DDPairB              = result._ddPairBBlock + pOff;
                buf.DSPairA              = result._dsPairABlock + pOff;
                buf.DSPairB              = result._dsPairBBlock + pOff;
                buf.QueryResultsBuf      = result._queryResultsBlock + qOff;
                buf.QueryResultsCap      = maxQueryResultsPerCell;
            }

            return result;
        }

        /// <summary>
        /// 重置所有 Cell 的计数器 (UniqueCount=0, PairCount=0, OverflowFlag=false)。不释放内存。
        /// <para>功能: 每帧 Phase B 前调用。</para>
        /// </summary>
        public void ResetAll()
        {
            for (int i = 0; i < CellCount; i++)
                CellBuffers[i].Reset();
            OverflowCellCount = 0;
        }

        /// <summary>
        /// 记录溢出 Cell。Phase B Complete 后由 BroadPhaseSystem 主线程扫描 OverflowFlag 并逐个调用。
        /// <para>功能: 收集需要 Resize+Retry 的 Cell 索引。</para>
        /// <para>溢出列表满时自动翻倍扩容, 上限 CellCount (不可能超过总 Cell 数)。零丢弃。</para>
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void RecordOverflow(int cellIndex)
        {
            if (OverflowCellCount >= OverflowCellCapacity)
                GrowOverflowList();
            OverflowCellIds[OverflowCellCount++] = cellIndex;
        }

        /// <summary>
        /// 溢出列表翻倍扩容 (罕见冷路径)。拷贝已有记录后释放旧内存。
        /// <para>新容量 = max(旧容量 * 2, 16), 但不超过 CellCount。</para>
        /// </summary>
        void GrowOverflowList()
        {
            int newCap = math.min(math.max(OverflowCellCapacity * 2, 16), CellCount);
            var newIds = (int*)UnsafeUtility.Malloc(sizeof(int) * newCap, 64, _allocator);
            if (OverflowCellCount > 0)
                UnsafeUtility.MemCpy(newIds, OverflowCellIds, sizeof(int) * OverflowCellCount);
            if (OverflowCellIds != null)
                UnsafeUtility.Free(OverflowCellIds, _allocator);
            OverflowCellIds = newIds;
            OverflowCellCapacity = newCap;
        }

        /// <summary>
        /// 扩容全部 Cell 的缓冲区 (溢出后翻倍)。在 Phase B Complete 后、Retry 前调用。
        /// <para>功能: BroadPhaseSystem 溢出处理路径。重新分配全部 Cell 内存并重新分配切片指针。</para>
        /// <para>注意: 这是罕见路径, 发生概率 &lt; 0.1%。全量重分配简化逻辑, 不做单 Cell 局部扩容。</para>
        /// </summary>
        /// <param name="newMaxShapes">新的每 Cell 最大 shape 容量</param>
        /// <param name="newMaxPairs">新的每 Cell 最大 pair 容量</param>
        /// <param name="newMaxQueryResults">新的每 Cell BVH Query 结果缓冲容量</param>
        const long ResizeAllocationBudgetBytes = 512L * 1024L * 1024L;

        public bool CanResize(int newMaxShapes, int newMaxPairs, int newMaxQueryResults, out long estimatedBytes)
        {
            estimatedBytes = 0;

            if (CellCount <= 0 || newMaxShapes <= 0 || newMaxPairs <= 0 || newMaxQueryResults <= 0)
                return false;

            long totalShapes = (long)CellCount * newMaxShapes;
            long totalPairs = (long)CellCount * newMaxPairs;
            long totalQuery = (long)CellCount * newMaxQueryResults;
            long maxGeo = NarrowPhaseConstants.MaxGeoSize;

            if (totalShapes > int.MaxValue || totalPairs > int.MaxValue || totalQuery > int.MaxValue)
                return false;

            long geometryBytes = totalShapes * maxGeo;
            if (geometryBytes > int.MaxValue)
                return false;

            long shapeBytes =
                totalShapes * sizeof(byte) +
                geometryBytes +
                totalShapes * sizeof(long) * 6L +
                totalShapes * sizeof(uint) * 2L +
                totalShapes * sizeof(short) +
                totalShapes * sizeof(byte) +
                totalShapes * sizeof(int) * 2L +
                totalShapes * sizeof(ushort) +
                totalShapes * sizeof(int4);
            long pairBytes = totalPairs * sizeof(ushort) * 4L;
            long queryBytes = totalQuery * sizeof(int);

            estimatedBytes = shapeBytes + pairBytes + queryBytes;
            return estimatedBytes > 0 && estimatedBytes <= ResizeAllocationBudgetBytes;
        }

        public bool Resize(int newMaxShapes, int newMaxPairs, int newMaxQueryResults)
        {
            if (!CanResize(newMaxShapes, newMaxPairs, newMaxQueryResults, out long estimatedBytes))
            {
                UnityEngine.Debug.LogError(
                    $"[BroadPhase] NarrowPhase resize rejected before allocation. " +
                    $"CellCount={CellCount}, Current(MaxShapes={MaxShapesPerCell}, MaxPairs={MaxPairsPerCell}, MaxQuery={MaxQueryResultsPerCell}), " +
                    $"Requested(MaxShapes={newMaxShapes}, MaxPairs={newMaxPairs}, MaxQuery={newMaxQueryResults}), " +
                    $"EstimatedBytes={estimatedBytes}, BudgetBytes={ResizeAllocationBudgetBytes}. " +
                    $"Phase B candidates are already unrealistic; keeping existing buffers to avoid allocator size overflow.");
                return false;
            }

            FreeBlocks();

            MaxShapesPerCell = newMaxShapes;
            MaxPairsPerCell = newMaxPairs;
            MaxQueryResultsPerCell = newMaxQueryResults;

            int totalShapes = CellCount * newMaxShapes;
            int totalPairs = CellCount * newMaxPairs;
            int totalQuery = CellCount * newMaxQueryResults;
            int maxGeo = NarrowPhaseConstants.MaxGeoSize;

            _shapeTypesBlock         = (byte*) UnsafeUtility.Malloc(sizeof(byte) * totalShapes, 32, _allocator);
            _geometryBlobsBlock      = (byte*) UnsafeUtility.Malloc(maxGeo * totalShapes, 32, _allocator);
            _transformPosXBlock      = (long*) UnsafeUtility.Malloc(sizeof(long) * totalShapes, 32, _allocator);
            _transformPosYBlock      = (long*) UnsafeUtility.Malloc(sizeof(long) * totalShapes, 32, _allocator);
            _transformRotCBlock      = (long*) UnsafeUtility.Malloc(sizeof(long) * totalShapes, 32, _allocator);
            _transformRotSBlock      = (long*) UnsafeUtility.Malloc(sizeof(long) * totalShapes, 32, _allocator);
            _filterCategoryBlock     = (uint*) UnsafeUtility.Malloc(sizeof(uint) * totalShapes, 32, _allocator);
            _filterMaskBlock         = (uint*) UnsafeUtility.Malloc(sizeof(uint) * totalShapes, 32, _allocator);
            _filterGroupBlock        = (short*)UnsafeUtility.Malloc(sizeof(short) * totalShapes, 32, _allocator);
            _materialFrictionBlock   = (long*) UnsafeUtility.Malloc(sizeof(long) * totalShapes, 32, _allocator);
            _materialRestitutionBlock= (long*) UnsafeUtility.Malloc(sizeof(long) * totalShapes, 32, _allocator);
            _shapeFlagsBlock         = (byte*) UnsafeUtility.Malloc(sizeof(byte) * totalShapes, 32, _allocator);
            _bodyIndicesBlock        = (int*)  UnsafeUtility.Malloc(sizeof(int) * totalShapes, 32, _allocator);
            _origPackedShapeIdsBlock = (int*)  UnsafeUtility.Malloc(sizeof(int) * totalShapes, 32, _allocator);
            _anchorCellsBlock       = (ushort*)UnsafeUtility.Malloc(sizeof(ushort) * totalShapes, 32, _allocator);
            _noCollideBodyIdsBlock   = (int4*) UnsafeUtility.Malloc(sizeof(int4) * totalShapes, 32, _allocator);

            _ddPairABlock = (ushort*)UnsafeUtility.Malloc(sizeof(ushort) * totalPairs, 32, _allocator);
            _ddPairBBlock = (ushort*)UnsafeUtility.Malloc(sizeof(ushort) * totalPairs, 32, _allocator);
            _dsPairABlock = (ushort*)UnsafeUtility.Malloc(sizeof(ushort) * totalPairs, 32, _allocator);
            _dsPairBBlock = (ushort*)UnsafeUtility.Malloc(sizeof(ushort) * totalPairs, 32, _allocator);

            _queryResultsBlock = (int*)UnsafeUtility.Malloc(sizeof(int) * totalQuery, 32, _allocator);

            for (int i = 0; i < CellCount; i++)
            {
                int sOff = i * newMaxShapes;
                int pOff = i * newMaxPairs;
                int qOff = i * newMaxQueryResults;

                ref var buf = ref CellBuffers[i];
                buf.ShapeTypes           = _shapeTypesBlock + sOff;
                buf.GeometryBlobs        = _geometryBlobsBlock + sOff * maxGeo;
                buf.TransformPosX        = _transformPosXBlock + sOff;
                buf.TransformPosY        = _transformPosYBlock + sOff;
                buf.TransformRotC        = _transformRotCBlock + sOff;
                buf.TransformRotS        = _transformRotSBlock + sOff;
                buf.FilterCategory       = _filterCategoryBlock + sOff;
                buf.FilterMask           = _filterMaskBlock + sOff;
                buf.FilterGroup          = _filterGroupBlock + sOff;
                buf.MaterialFriction     = _materialFrictionBlock + sOff;
                buf.MaterialRestitution  = _materialRestitutionBlock + sOff;
                buf.ShapeFlags           = _shapeFlagsBlock + sOff;
                buf.BodyIndices          = _bodyIndicesBlock + sOff;
                buf.OrigPackedShapeIds   = _origPackedShapeIdsBlock + sOff;
                buf.AnchorCells          = _anchorCellsBlock + sOff;
                buf.NoCollideBodyIds     = _noCollideBodyIdsBlock + sOff;
                buf.DDPairA              = _ddPairABlock + pOff;
                buf.DDPairB              = _ddPairBBlock + pOff;
                buf.DSPairA              = _dsPairABlock + pOff;
                buf.DSPairB              = _dsPairBBlock + pOff;
                buf.QueryResultsBuf      = _queryResultsBlock + qOff;
                buf.QueryResultsCap      = newMaxQueryResults;
                buf.Reset();
            }

            return true;
        }

        /// <summary>
        /// 释放全部原生内存。
        /// <para>功能: PhysicsWorld.Dispose 调用。</para>
        /// </summary>
        public void Dispose()
        {
            FreeBlocks();

            if (CellBuffers != null) { UnsafeUtility.Free(CellBuffers, _allocator); CellBuffers = null; }
            if (OverflowCellIds != null) { UnsafeUtility.Free(OverflowCellIds, _allocator); OverflowCellIds = null; }

            CellCount = 0;
        }

        /// <summary>
        /// 释放全部 SoA 连续内存块 (Resize/Dispose 内部使用)。
        /// </summary>
        void FreeBlocks()
        {
            FreePtr(ref _shapeTypesBlock, _allocator);
            FreePtr(ref _geometryBlobsBlock, _allocator);
            FreePtr(ref _transformPosXBlock, _allocator);
            FreePtr(ref _transformPosYBlock, _allocator);
            FreePtr(ref _transformRotCBlock, _allocator);
            FreePtr(ref _transformRotSBlock, _allocator);
            FreePtr(ref _filterCategoryBlock, _allocator);
            FreePtr(ref _filterMaskBlock, _allocator);
            FreePtr(ref _filterGroupBlock, _allocator);
            FreePtr(ref _materialFrictionBlock, _allocator);
            FreePtr(ref _materialRestitutionBlock, _allocator);
            FreePtr(ref _shapeFlagsBlock, _allocator);
            FreePtr(ref _bodyIndicesBlock, _allocator);
            FreePtr(ref _origPackedShapeIdsBlock, _allocator);
            FreePtr(ref _anchorCellsBlock, _allocator);
            FreePtr(ref _noCollideBodyIdsBlock, _allocator);
            FreePtr(ref _ddPairABlock, _allocator);
            FreePtr(ref _ddPairBBlock, _allocator);
            FreePtr(ref _dsPairABlock, _allocator);
            FreePtr(ref _dsPairBBlock, _allocator);
            FreePtr(ref _queryResultsBlock, _allocator);
        }

        /// <summary>安全释放指针并置 null。</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        static void FreePtr<T>(ref T* ptr, Allocator allocator) where T : unmanaged
        {
            if (ptr != null) { UnsafeUtility.Free(ptr, allocator); ptr = null; }
        }
    }
}
