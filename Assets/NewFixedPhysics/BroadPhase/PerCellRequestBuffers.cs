// ═══════════════════════════════════════════════════════════════════════════════
// PerCellRequestBuffers.cs
// 计划归属: impl-broadphase — M02 BroadPhase 碰撞管线
// 计划文件: .cursor/plans/ecs_physics_full_v1_3c2cbe30.plan.md
// 对应文档: Docs/Modules/M02/PerCellBVH.md §3.1.2 (PerCellRequestBuffers)
//          Docs/Modules/M02/BroadPhaseJobs.md §Pre-A → Phase A 数据流
// 功能概述: per-Cell BVH 更新请求缓冲区。Pre-A (FatAABBComputeJob) 写入, Phase A (CellBVHUpdateJob) 消费。
//          帧间复用 (Reset 不 Free), 支持 atomic append (Pre-A 多线程写入)。
//          每条请求: PackedShapeId(4B) + ProxyKey(4B) + FatAABB(16B) + AnchorCell(2B) + Pad(2B) = 28B
// ═══════════════════════════════════════════════════════════════════════════════

using System;
using System.Runtime.CompilerServices;
using System.Threading;
using Unity.Burst;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Mathematics;

namespace CustomECS.Physics
{
    /// <summary>
    /// 单个 Cell 的 BVH 更新请求列表 (append-only, atomic Count)。
    /// <para>SoA 布局: 每种字段独立数组, 连续存储以利 Phase A 线性消费。</para>
    /// <para>每条请求: PackedShapeId(4B) + ProxyKey(4B) + FatAABB(16B) + AnchorCell(2B) + Pad(2B) = 28B。</para>
    /// <para>溢出安全: TryAppend 溢出时设 OverflowFlag, 消费方使用 SafeCount 遍历避免越界。</para>
    /// <para>对应文档: Docs/Modules/M02/PerCellBVH.md §3.1.2 CellRequestList</para>
    /// </summary>
    public unsafe struct CellRequestList
    {
        /// <summary>PackedShapeId 数组 [Capacity]: EntityIndex(24) | SlotIndex(8)</summary>
        public int* PackedShapeIds;
        /// <summary>ProxyKey 数组 [Capacity]: 在 BVH 中的 proxy 索引 (Move/Destroy 时有效; Create 时 = -1)</summary>
        public int* ProxyKeys;
        /// <summary>FatAABB MinX 数组 [Capacity] (Q16.16)</summary>
        public int* FatMinX;
        /// <summary>FatAABB MinY 数组 [Capacity] (Q16.16)</summary>
        public int* FatMinY;
        /// <summary>FatAABB MaxX 数组 [Capacity] (Q16.16)</summary>
        public int* FatMaxX;
        /// <summary>FatAABB MaxY 数组 [Capacity] (Q16.16)</summary>
        public int* FatMaxY;
        /// <summary>AnchorCell 数组 [Capacity]: FatAABB min corner 所在 Cell 索引 (ushort)</summary>
        public ushort* AnchorCells;

        /// <summary>
        /// CellTrackerId 数组 [Capacity]: 仅 CreateList 使用。
        /// <para>Phase A CellBVHUpdateJob 创建 proxy 后需要写回 ProxyKey, 此字段定位目标存储位置。</para>
        /// <para>由 Pre-A EmitCellRequests 填入 (从 ShapeCold.CellTrackerId 读取)。</para>
        /// </summary>
        public int* CellTrackerIds;

        /// <summary>
        /// CellTracker ProxyKey slot 索引 [Capacity]: 仅 CreateList 使用, [0, MaxCellSpan)。
        /// <para>指示新建 proxy 的 ProxyKey 应写入 CellTrackerStore.ProxyKeys 的哪个 slot。</para>
        /// <para>由 Pre-A EmitCellRequests 按 Cell 遍历顺序 (row-major) 分配 slot。</para>
        /// </summary>
        public byte* CellTrackerSlots;

        /// <summary>
        /// 目标树类型 [Capacity]: 0 = StaticTree, 1 = DynamicTree。
        /// <para>Phase A 按此字段选择 StaticTrees/DynamicTrees 执行 Destroy/Move/Create。</para>
        /// <para>由 Pre-A 从 CellTrackerStore.GetTreeType 或 BodyType 判断后写入。</para>
        /// </summary>
        public byte* TreeTypes;

        /// <summary>当前请求数量 (支持 atomic increment, 多线程安全; 溢出时可能 > Capacity)</summary>
        public int Count;
        /// <summary>当前分配容量</summary>
        public int Capacity;

        /// <summary>
        /// 溢出标记 (int 用于 Interlocked 原子操作): 0 = 无溢出, 1 = 至少一条请求被丢弃。
        /// <para>Pre-A 多线程并行写入时, TryAppend 容量不足时原子设为 1。</para>
        /// <para>BroadPhaseSystem 在 Pre-A Complete 后扫描此标志, 决定是否 Resize+Retry。</para>
        /// </summary>
        public int OverflowFlag;

        /// <summary>
        /// 安全计数: min(Count, Capacity)。消费方 (Phase A, DirtyCellCollector) 必须用此遍历,
        /// 防止 Count 被原子递增超过 Capacity 后越界访问。
        /// </summary>
        public int SafeCount
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => Count < Capacity ? Count : Capacity;
        }

        /// <summary>
        /// 原子追加一条请求。Pre-A 多线程并行写入时使用。
        /// <para>功能: FatAABBComputeJob Pass 2 中 EmitCellRequests 调用。</para>
        /// <para>线程安全: 使用 Interlocked.Increment 确保多线程无竞争。</para>
        /// <para>溢出处理: 容量不足时设 OverflowFlag = 1, 返回 false, 不写入数据。</para>
        /// </summary>
        /// <param name="packedShapeId">PackedShapeId (EntityIndex | SlotIndex)</param>
        /// <param name="proxyKey">BVH proxy 索引 (Create 时传 -1)</param>
        /// <param name="fatMinX">FatAABB minX (Q16.16)</param>
        /// <param name="fatMinY">FatAABB minY (Q16.16)</param>
        /// <param name="fatMaxX">FatAABB maxX (Q16.16)</param>
        /// <param name="fatMaxY">FatAABB maxY (Q16.16)</param>
        /// <param name="anchorCell">AnchorCell 索引</param>
        /// <param name="treeType">目标树类型: 0 = StaticTree, 1 = DynamicTree</param>
        /// <returns>true = 成功追加; false = 容量已满 (OverflowFlag 已设置)</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool TryAppend(int packedShapeId, int proxyKey,
                              int fatMinX, int fatMinY, int fatMaxX, int fatMaxY,
                              ushort anchorCell, byte treeType)
        {
            int idx = Interlocked.Increment(ref Count) - 1;
            if (idx >= Capacity)
            {
                Interlocked.Exchange(ref OverflowFlag, 1);
                return false;
            }

            PackedShapeIds[idx] = packedShapeId;
            ProxyKeys[idx] = proxyKey;
            FatMinX[idx] = fatMinX;
            FatMinY[idx] = fatMinY;
            FatMaxX[idx] = fatMaxX;
            FatMaxY[idx] = fatMaxY;
            AnchorCells[idx] = anchorCell;
            TreeTypes[idx] = treeType;
            return true;
        }

        /// <summary>
        /// 原子追加一条 Create 请求 (含 CellTrackerId + CellTrackerSlot)。
        /// <para>功能: FatAABBComputeJob Pass 2 中 EmitCellRequests 的 "newCells − oldCells" 路径调用。</para>
        /// <para>与 TryAppend 相同的原子 Count + OverflowFlag 逻辑, 额外写入 CellTrackerId 和 slot。</para>
        /// </summary>
        /// <param name="packedShapeId">PackedShapeId (EntityIndex | SlotIndex)</param>
        /// <param name="fatMinX">FatAABB minX (Q16.16)</param>
        /// <param name="fatMinY">FatAABB minY (Q16.16)</param>
        /// <param name="fatMaxX">FatAABB maxX (Q16.16)</param>
        /// <param name="fatMaxY">FatAABB maxY (Q16.16)</param>
        /// <param name="anchorCell">AnchorCell 索引</param>
        /// <param name="cellTrackerId">CellTrackerId (从 ShapeCold.CellTrackerId 读取)</param>
        /// <param name="cellTrackerSlot">ProxyKeys slot 索引 [0, MaxCellSpan), Pre-A 按 Cell 遍历顺序分配</param>
        /// <param name="treeType">目标树类型: 0 = StaticTree, 1 = DynamicTree</param>
        /// <returns>true = 成功追加; false = 容量已满 (OverflowFlag 已设置)</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool TryAppendCreate(int packedShapeId,
                                    int fatMinX, int fatMinY, int fatMaxX, int fatMaxY,
                                    ushort anchorCell, int cellTrackerId, byte cellTrackerSlot,
                                    byte treeType)
        {
            int idx = Interlocked.Increment(ref Count) - 1;
            if (idx >= Capacity)
            {
                Interlocked.Exchange(ref OverflowFlag, 1);
                return false;
            }

            PackedShapeIds[idx] = packedShapeId;
            ProxyKeys[idx] = -1;
            FatMinX[idx] = fatMinX;
            FatMinY[idx] = fatMinY;
            FatMaxX[idx] = fatMaxX;
            FatMaxY[idx] = fatMaxY;
            AnchorCells[idx] = anchorCell;
            CellTrackerIds[idx] = cellTrackerId;
            CellTrackerSlots[idx] = cellTrackerSlot;
            TreeTypes[idx] = treeType;
            return true;
        }

        /// <summary>
        /// 重置计数和溢出标志为 0 (不释放内存, 帧间复用)。
        /// <para>功能: 每帧 Pre-A 前调用, 清空上帧请求。</para>
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Reset()
        {
            Count = 0;
            OverflowFlag = 0;
        }
    }

    /// <summary>
    /// per-Cell BVH 更新请求缓冲区容器。持有三组 per-Cell 请求列表: Destroy / Move / Create。
    /// <para>Pre-A (FatAABBComputeJob) 写入, Phase A (CellBVHUpdateJob) 消费。帧间复用。</para>
    /// <para>Cell diff 逻辑: oldCells ∩ newCells → Move, newCells − oldCells → Create, oldCells − newCells → Destroy。</para>
    /// <para>对应文档: Docs/Modules/M02/PerCellBVH.md §3.1.2 PerCellRequestBuffers</para>
    /// </summary>
    public unsafe struct PerCellRequestBuffers : IDisposable
    {
        /// <summary>per-Cell destroy 请求列表 [CellCount]: 需要 DestroyProxy 的 Shape</summary>
        public CellRequestList* DestroyLists;
        /// <summary>per-Cell move 请求列表 [CellCount]: 需要 MoveProxy 的 Shape</summary>
        public CellRequestList* MoveLists;
        /// <summary>per-Cell create 请求列表 [CellCount]: 需要 CreateProxy 的 Shape</summary>
        public CellRequestList* CreateLists;

        /// <summary>
        /// 全局溢出标记 (int 用于 Interlocked 原子操作): 0 = 无溢出, 非 0 = 至少一条请求被丢弃。
        /// <para>Pre-A 多线程并行写入时, 任何 CellRequestList.TryAppend/TryAppendCreate 溢出时原子设为 1。</para>
        /// <para>替代 per-Cell 扫描: 单次原子读即可判断是否需要 Resize+Retry, 消除 O(CellCount) 扫描开销。</para>
        /// <para>由 PreACollectJob 在链式调度中读取, 避免额外 Complete()。</para>
        /// </summary>
        public int GlobalOverflowFlag;

        /// <summary>Cell 总数</summary>
        public int CellCount;

        /// <summary>分配器类型</summary>
        Allocator _allocator;

        /// <summary>
        /// 创建 PerCellRequestBuffers。为每个 Cell 分配三组请求列表 (Destroy/Move/Create)。
        /// <para>功能: PhysicsWorld.Create 或 BroadPhaseSystem 初始化时调用。</para>
        /// <para>对应文档: Docs/Modules/M02/PerCellBVH.md §3.1.2</para>
        /// </summary>
        /// <param name="cellCount">Cell 总数</param>
        /// <param name="initialCapacityPerList">每个请求列表的初始容量</param>
        /// <param name="allocator">Unity 分配器</param>
        /// <returns>初始化完成的 PerCellRequestBuffers 实例</returns>
        public static PerCellRequestBuffers Create(int cellCount, int initialCapacityPerList, Allocator allocator)
        {
            var result = new PerCellRequestBuffers
            {
                CellCount = cellCount,
                _allocator = allocator,
            };

            result.DestroyLists = (CellRequestList*)UnsafeUtility.Malloc(
                sizeof(CellRequestList) * cellCount, 64, allocator);
            result.MoveLists = (CellRequestList*)UnsafeUtility.Malloc(
                sizeof(CellRequestList) * cellCount, 64, allocator);
            result.CreateLists = (CellRequestList*)UnsafeUtility.Malloc(
                sizeof(CellRequestList) * cellCount, 64, allocator);

            for (int i = 0; i < cellCount; i++)
            {
                result.DestroyLists[i] = AllocRequestList(initialCapacityPerList, allocator);
                result.MoveLists[i] = AllocRequestList(initialCapacityPerList, allocator);
                result.CreateLists[i] = AllocRequestList(initialCapacityPerList, allocator);
            }

            return result;
        }

        /// <summary>
        /// 向指定 Cell 的 MoveList 追加一条 move 请求 (oldCells ∩ newCells 路径)。
        /// <para>功能: FatAABBComputeJob EmitCellRequests 中调用。delegate 到 CellRequestList.TryAppend。</para>
        /// <para>溢出时同步设置 GlobalOverflowFlag, 供 PreACollectJob 单次原子读判断。</para>
        /// </summary>
        /// <param name="cellIdx">目标 Cell 全局索引</param>
        /// <param name="packedShapeId">PackedShapeId (EntityIndex | SlotIndex)</param>
        /// <param name="proxyKey">旧 BVH proxy key (从 CellTrackerStore.ProxyKeys 读取)</param>
        /// <param name="fatMinX">新 FatAABB minX (Q16.16)</param>
        /// <param name="fatMinY">新 FatAABB minY (Q16.16)</param>
        /// <param name="fatMaxX">新 FatAABB maxX (Q16.16)</param>
        /// <param name="fatMaxY">新 FatAABB maxY (Q16.16)</param>
        /// <param name="anchorCell">AnchorCell (FatAABB min corner cell)</param>
        /// <param name="treeType">目标树类型: 0 = StaticTree, 1 = DynamicTree</param>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool AppendMove(int cellIdx, int packedShapeId, int proxyKey,
                               int fatMinX, int fatMinY, int fatMaxX, int fatMaxY,
                               ushort anchorCell, byte treeType)
        {
            bool appended = MoveLists[cellIdx].TryAppend(packedShapeId, proxyKey,
                                                         fatMinX, fatMinY, fatMaxX, fatMaxY,
                                                         anchorCell, treeType);
            if (!appended)
                Interlocked.Exchange(ref GlobalOverflowFlag, 1);
            return appended;
        }

        /// <summary>
        /// 向指定 Cell 的 CreateList 追加一条 create 请求 (newCells − oldCells 路径)。
        /// <para>功能: FatAABBComputeJob EmitCellRequests 中调用。含 CellTrackerId + slot 信息。</para>
        /// <para>溢出时同步设置 GlobalOverflowFlag, 供 PreACollectJob 单次原子读判断。</para>
        /// </summary>
        /// <param name="cellIdx">目标 Cell 全局索引</param>
        /// <param name="packedShapeId">PackedShapeId</param>
        /// <param name="fatMinX">新 FatAABB minX (Q16.16)</param>
        /// <param name="fatMinY">新 FatAABB minY (Q16.16)</param>
        /// <param name="fatMaxX">新 FatAABB maxX (Q16.16)</param>
        /// <param name="fatMaxY">新 FatAABB maxY (Q16.16)</param>
        /// <param name="anchorCell">AnchorCell</param>
        /// <param name="treeType">目标树类型</param>
        /// <param name="newSlot">CellTrackerStore ProxyKeys 目标 slot [0, MaxCellSpan)</param>
        /// <param name="cellTrackerId">CellTrackerId (从 ShapeCold.CellTrackerId 读取)</param>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool AppendCreate(int cellIdx, int packedShapeId,
                                 int fatMinX, int fatMinY, int fatMaxX, int fatMaxY,
                                 ushort anchorCell, byte treeType, int newSlot,
                                 int cellTrackerId)
        {
            bool appended = CreateLists[cellIdx].TryAppendCreate(packedShapeId,
                                                                 fatMinX, fatMinY, fatMaxX, fatMaxY,
                                                                 anchorCell, cellTrackerId, (byte)newSlot, treeType);
            if (!appended)
                Interlocked.Exchange(ref GlobalOverflowFlag, 1);
            return appended;
        }

        /// <summary>
        /// 向指定 Cell 的 DestroyList 追加一条 destroy 请求 (oldCells − newCells 路径)。
        /// <para>功能: FatAABBComputeJob EmitCellRequests 中调用。携带旧 proxyKey。</para>
        /// <para>溢出时同步设置 GlobalOverflowFlag, 供 PreACollectJob 单次原子读判断。</para>
        /// </summary>
        /// <param name="cellIdx">目标 Cell 全局索引</param>
        /// <param name="packedShapeId">PackedShapeId</param>
        /// <param name="proxyKey">旧 BVH proxy key</param>
        /// <param name="treeType">旧树类型</param>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool AppendDestroy(int cellIdx, int packedShapeId, int proxyKey, byte treeType)
        {
            bool appended = DestroyLists[cellIdx].TryAppend(packedShapeId, proxyKey,
                                                            0, 0, 0, 0, 0, treeType);
            if (!appended)
                Interlocked.Exchange(ref GlobalOverflowFlag, 1);
            return appended;
        }

        /// <summary>
        /// 重置所有 Cell 的全部请求列表计数和溢出标志为 0 (不释放内存, 帧间复用)。
        /// <para>同时重置 GlobalOverflowFlag。</para>
        /// <para>功能: 每帧 Pre-A 前调用。</para>
        /// </summary>
        public void ResetAll()
        {
            GlobalOverflowFlag = 0;
            for (int i = 0; i < CellCount; i++)
            {
                DestroyLists[i].Reset();
                MoveLists[i].Reset();
                CreateLists[i].Reset();
            }
        }

        /// <summary>
        /// 检查是否有任何请求列表溢出。优先读取 GlobalOverflowFlag (O(1)),
        /// 仅在需要详细诊断时 fallback 到 per-Cell 扫描。
        /// <para>BroadPhaseSystem 在 Pre-A + Collect Complete 后调用, 决定是否 Resize+Retry。</para>
        /// </summary>
        /// <returns>true = 至少一个列表 OverflowFlag == 1</returns>
        public bool HasAnyOverflow()
        {
            return GlobalOverflowFlag != 0;
        }

        /// <summary>
        /// 对溢出的请求列表翻倍扩容。释放旧 SoA 数组, 分配 2× 容量新数组。
        /// <para>仅对 OverflowFlag != 0 的列表扩容, 其余不变。扩容后 Reset。</para>
        /// <para>BroadPhaseSystem Pre-A overflow retry 循环中调用。</para>
        /// </summary>
        public void ResizeOverflowed()
        {
            for (int i = 0; i < CellCount; i++)
            {
                if (DestroyLists[i].OverflowFlag != 0)
                    ResizeList(ref DestroyLists[i]);
                if (MoveLists[i].OverflowFlag != 0)
                    ResizeList(ref MoveLists[i]);
                if (CreateLists[i].OverflowFlag != 0)
                    ResizeList(ref CreateLists[i]);
            }
        }

        /// <summary>
        /// 翻倍扩容单个 CellRequestList: 释放旧 SoA 数组, 分配 2× 容量, 重置 Count/OverflowFlag。
        /// </summary>
        void ResizeList(ref CellRequestList list)
        {
            int newCap = list.Capacity * 2;
            if (newCap < 64) newCap = 64;

            FreeRequestList(ref list, _allocator);
            list = AllocRequestList(newCap, _allocator);
        }

        /// <summary>
        /// 释放全部原生内存。
        /// <para>功能: PhysicsWorld.Dispose 调用。</para>
        /// </summary>
        public void Dispose()
        {
            for (int i = 0; i < CellCount; i++)
            {
                FreeRequestList(ref DestroyLists[i], _allocator);
                FreeRequestList(ref MoveLists[i], _allocator);
                FreeRequestList(ref CreateLists[i], _allocator);
            }

            if (DestroyLists != null) { UnsafeUtility.Free(DestroyLists, _allocator); DestroyLists = null; }
            if (MoveLists != null) { UnsafeUtility.Free(MoveLists, _allocator); MoveLists = null; }
            if (CreateLists != null) { UnsafeUtility.Free(CreateLists, _allocator); CreateLists = null; }

            CellCount = 0;
        }

        // ─────────────────────────────────────────────────────────────
        //  内部: 请求列表分配 / 释放
        // ─────────────────────────────────────────────────────────────

        /// <summary>
        /// 分配一个 CellRequestList 的全部 SoA 数组。
        /// <para>功能: Create 内部使用。64B 对齐, 符合 cache-collision-avoidance A2 规则。</para>
        /// </summary>
        static CellRequestList AllocRequestList(int capacity, Allocator allocator)
        {
            return new CellRequestList
            {
                PackedShapeIds = (int*)UnsafeUtility.Malloc(sizeof(int) * capacity, 64, allocator),
                ProxyKeys = (int*)UnsafeUtility.Malloc(sizeof(int) * capacity, 64, allocator),
                FatMinX = (int*)UnsafeUtility.Malloc(sizeof(int) * capacity, 64, allocator),
                FatMinY = (int*)UnsafeUtility.Malloc(sizeof(int) * capacity, 64, allocator),
                FatMaxX = (int*)UnsafeUtility.Malloc(sizeof(int) * capacity, 64, allocator),
                FatMaxY = (int*)UnsafeUtility.Malloc(sizeof(int) * capacity, 64, allocator),
                AnchorCells = (ushort*)UnsafeUtility.Malloc(sizeof(ushort) * capacity, 64, allocator),
                CellTrackerIds = (int*)UnsafeUtility.Malloc(sizeof(int) * capacity, 64, allocator),
                CellTrackerSlots = (byte*)UnsafeUtility.Malloc(sizeof(byte) * capacity, 64, allocator),
                TreeTypes = (byte*)UnsafeUtility.Malloc(sizeof(byte) * capacity, 64, allocator),
                Count = 0,
                Capacity = capacity,
                OverflowFlag = 0,
            };
        }

        /// <summary>
        /// 释放一个 CellRequestList 的全部 SoA 数组。
        /// </summary>
        static void FreeRequestList(ref CellRequestList list, Allocator allocator)
        {
            if (list.PackedShapeIds != null) UnsafeUtility.Free(list.PackedShapeIds, allocator);
            if (list.ProxyKeys != null) UnsafeUtility.Free(list.ProxyKeys, allocator);
            if (list.FatMinX != null) UnsafeUtility.Free(list.FatMinX, allocator);
            if (list.FatMinY != null) UnsafeUtility.Free(list.FatMinY, allocator);
            if (list.FatMaxX != null) UnsafeUtility.Free(list.FatMaxX, allocator);
            if (list.FatMaxY != null) UnsafeUtility.Free(list.FatMaxY, allocator);
            if (list.AnchorCells != null) UnsafeUtility.Free(list.AnchorCells, allocator);
            if (list.CellTrackerIds != null) UnsafeUtility.Free(list.CellTrackerIds, allocator);
            if (list.CellTrackerSlots != null) UnsafeUtility.Free(list.CellTrackerSlots, allocator);
            if (list.TreeTypes != null) UnsafeUtility.Free(list.TreeTypes, allocator);
            list = default;
        }
    }
}
