// ═══════════════════════════════════════════════════════════════════════════════
// BroadPhaseJobs.cs
// 计划归属: impl-broadphase — M02 BroadPhase 碰撞管线
// 计划文件: .cursor/plans/ecs_physics_full_v1_3c2cbe30.plan.md
// 对应文档: Docs/Modules/M02/BroadPhaseJobs.md §Phase A, §Post-A
//          Docs/Modules/Infrastructure/PhysicsSystemGroup.md §2 (Complete()⓪)
// 功能概述: BroadPhase Phase A / Post-A 的 Burst Job 实现。
//          CellBVHUpdateJob: per-Cell 并行消费 PerCellRequestBuffers, 修改 DynamicTree,
//            生成 MovedShapeList, 写回 CellTrackerStore.ProxyKey。
//            Pre-A 溢出时 (GlobalOverflowFlag) 跳过全部操作, 保持 BVH 旧状态。
//          CellTrackerFinalizeJob: per-shape 并行更新 CellTrackerStore.CellCount,
//            清理已 destroy 的 ProxyKey slot。
//            Pre-A 溢出时跳过全部 CellTracker 写入, 与 Phase A 保持一致,
//            避免 BVH 旧状态 + CellTracker 新布局的不一致。
//          GlobalOverflowFlag 是统一的 Pre-A 溢出屏障:
//            PerCellRequestBuffers.AppendX 溢出 + ChangedShapes.Append 溢出
//            均设置此标志, Phase A 和 Post-A 同时检测并 skip。
//          CellMovedList: per-Cell moved shape 列表, Phase A 输出 → Phase B 输入。
// ═══════════════════════════════════════════════════════════════════════════════

using System;
using System.Runtime.CompilerServices;
using Unity.Burst;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Jobs;
using Unity.Mathematics;

namespace CustomECS.Physics
{
    // ═══════════════════════════════════════════════════════════════════════════
    //  CellMovedList — per-Cell moved shape 紧凑列表
    // ═══════════════════════════════════════════════════════════════════════════

    /// <summary>
    /// per-Cell 的 moved shape 列表。Phase A 写入, Phase B 消费。
    /// <para>存储 PackedShapeId + FatAABB + AnchorCell + ProxyKey, Phase B 直接使用无需回查 BVH/EntityStore。</para>
    /// <para>容量 = moveList.Cap + createList.Cap (取 request 最大值), 不会溢出。</para>
    /// <para>对应文档: Docs/Modules/M02/BroadPhaseJobs.md §Phase A (MovedShapeList)</para>
    /// </summary>
    public unsafe struct CellMovedList
    {
        /// <summary>PackedShapeId 数组 [Capacity]</summary>
        public int* PackedShapeIds;

        /// <summary>BVH ProxyKey 数组 [Capacity]: Phase B 用于排除自查询命中</summary>
        public int* ProxyKeys;

        /// <summary>FatAABB MinX 数组 [Capacity] (Q16.16): Phase B 用作查询 AABB</summary>
        public int* FatMinX;
        /// <summary>FatAABB MinY 数组 [Capacity] (Q16.16)</summary>
        public int* FatMinY;
        /// <summary>FatAABB MaxX 数组 [Capacity] (Q16.16)</summary>
        public int* FatMaxX;
        /// <summary>FatAABB MaxY 数组 [Capacity] (Q16.16)</summary>
        public int* FatMaxY;

        /// <summary>AnchorCell 数组 [Capacity]: Phase B AnchorCell 去重</summary>
        public ushort* AnchorCells;

        /// <summary>当前 moved shape 数量</summary>
        public int Count;

        /// <summary>容量</summary>
        public int Capacity;

        /// <summary>
        /// 追加一个 moved shape (含全部 Phase B 所需数据)。Phase A moveList/createList 处理后调用。
        /// <para>无容量检查 (调用方保证不溢出: Capacity >= moveList.Count + createList.Count)。</para>
        /// </summary>
        /// <param name="packedShapeId">PackedShapeId (EntityIndex | SlotIndex)</param>
        /// <param name="proxyKey">该 Shape 在当前 Cell BVH 中的 ProxyKey</param>
        /// <param name="fatMinX">FatAABB minX (Q16.16)</param>
        /// <param name="fatMinY">FatAABB minY (Q16.16)</param>
        /// <param name="fatMaxX">FatAABB maxX (Q16.16)</param>
        /// <param name="fatMaxY">FatAABB maxY (Q16.16)</param>
        /// <param name="anchorCell">AnchorCell 索引</param>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Add(int packedShapeId, int proxyKey,
                        int fatMinX, int fatMinY, int fatMaxX, int fatMaxY,
                        ushort anchorCell)
        {
            int idx = Count++;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (idx >= Capacity)
            {
                LogOverflow(idx + 1, Capacity, packedShapeId);
                Count--;
                return;
            }
#endif
            PackedShapeIds[idx] = packedShapeId;
            ProxyKeys[idx] = proxyKey;
            FatMinX[idx] = fatMinX;
            FatMinY[idx] = fatMinY;
            FatMaxX[idx] = fatMaxX;
            FatMaxY[idx] = fatMaxY;
            AnchorCells[idx] = anchorCell;
        }

        [BurstDiscard]
        static void LogOverflow(int count, int capacity, int packedShapeId)
        {
            UnityEngine.Debug.LogError(
                $"[CellMovedList] OVERFLOW: Count={count} > Capacity={capacity}! " +
                $"packedShapeId=0x{packedShapeId:X8}. This causes heap corruption!");
        }

        /// <summary>
        /// 重置计数为 0 (不释放内存)。Phase A Execute 开头调用。
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Reset()
        {
            Count = 0;
        }
    }

    /// <summary>
    /// CellMovedList 数组的全局容器。管理所有 Cell 的 MovedList 分配/释放。
    /// <para>对应文档: Docs/Modules/M02/BroadPhaseJobs.md §Phase A</para>
    /// </summary>
    public unsafe struct CellMovedLists : IDisposable
    {
        /// <summary>per-Cell MovedList 数组 [CellCount]</summary>
        public CellMovedList* Lists;

        /// <summary>Cell 总数</summary>
        public int CellCount;

        Allocator _allocator;

        /// <summary>
        /// 创建 CellMovedLists。为每个 Cell 分配一个 MovedList。
        /// <para>功能: BroadPhaseSystem 初始化时调用。</para>
        /// </summary>
        /// <param name="cellCount">Cell 总数</param>
        /// <param name="capacityPerCell">每 Cell MovedList 容量</param>
        /// <param name="allocator">Unity 分配器</param>
        /// <returns>初始化完成的 CellMovedLists 实例</returns>
        public static CellMovedLists Create(int cellCount, int capacityPerCell, Allocator allocator)
        {
            var result = new CellMovedLists
            {
                CellCount = cellCount,
                _allocator = allocator,
            };

            result.Lists = (CellMovedList*)UnsafeUtility.Malloc(
                sizeof(CellMovedList) * cellCount, 64, allocator);

            for (int i = 0; i < cellCount; i++)
            {
                result.Lists[i] = new CellMovedList
                {
                    PackedShapeIds = (int*)UnsafeUtility.Malloc(sizeof(int) * capacityPerCell, 64, allocator),
                    ProxyKeys      = (int*)UnsafeUtility.Malloc(sizeof(int) * capacityPerCell, 64, allocator),
                    FatMinX        = (int*)UnsafeUtility.Malloc(sizeof(int) * capacityPerCell, 64, allocator),
                    FatMinY        = (int*)UnsafeUtility.Malloc(sizeof(int) * capacityPerCell, 64, allocator),
                    FatMaxX        = (int*)UnsafeUtility.Malloc(sizeof(int) * capacityPerCell, 64, allocator),
                    FatMaxY        = (int*)UnsafeUtility.Malloc(sizeof(int) * capacityPerCell, 64, allocator),
                    AnchorCells    = (ushort*)UnsafeUtility.Malloc(sizeof(ushort) * capacityPerCell, 64, allocator),
                    Count = 0,
                    Capacity = capacityPerCell,
                };
            }

            return result;
        }

        /// <summary>
        /// 重置全部 Cell 的 MovedList 计数为 0。每帧 Phase A 前调用。
        /// </summary>
        public void ResetAll()
        {
            for (int i = 0; i < CellCount; i++)
                Lists[i].Reset();
        }

        /// <summary>
        /// 确保指定 Cell 的 MovedList 容量 >= requiredCapacity。不足时扩容 (释放旧内存, 分配新内存)。
        /// <para>Pre-A overflow retry 后 RequestBuffers 容量可能翻倍, MovedList 需同步扩容。</para>
        /// <para>requiredCapacity 应为 moveList.Capacity + createList.Capacity。</para>
        /// </summary>
        /// <param name="cellIdx">Cell 索引</param>
        /// <param name="requiredCapacity">所需最小容量</param>
        public void EnsureCapacity(int cellIdx, int requiredCapacity)
        {
            ref var list = ref Lists[cellIdx];
            if (list.Capacity >= requiredCapacity) return;

            if (list.PackedShapeIds != null) UnsafeUtility.Free(list.PackedShapeIds, _allocator);
            if (list.ProxyKeys != null)      UnsafeUtility.Free(list.ProxyKeys, _allocator);
            if (list.FatMinX != null)        UnsafeUtility.Free(list.FatMinX, _allocator);
            if (list.FatMinY != null)        UnsafeUtility.Free(list.FatMinY, _allocator);
            if (list.FatMaxX != null)        UnsafeUtility.Free(list.FatMaxX, _allocator);
            if (list.FatMaxY != null)        UnsafeUtility.Free(list.FatMaxY, _allocator);
            if (list.AnchorCells != null)     UnsafeUtility.Free(list.AnchorCells, _allocator);

            int cap = requiredCapacity;
            list.PackedShapeIds = (int*)UnsafeUtility.Malloc(sizeof(int) * cap, 64, _allocator);
            list.ProxyKeys      = (int*)UnsafeUtility.Malloc(sizeof(int) * cap, 64, _allocator);
            list.FatMinX        = (int*)UnsafeUtility.Malloc(sizeof(int) * cap, 64, _allocator);
            list.FatMinY        = (int*)UnsafeUtility.Malloc(sizeof(int) * cap, 64, _allocator);
            list.FatMaxX        = (int*)UnsafeUtility.Malloc(sizeof(int) * cap, 64, _allocator);
            list.FatMaxY        = (int*)UnsafeUtility.Malloc(sizeof(int) * cap, 64, _allocator);
            list.AnchorCells    = (ushort*)UnsafeUtility.Malloc(sizeof(ushort) * cap, 64, _allocator);
            list.Capacity = cap;
            list.Count = 0;
        }

        /// <summary>
        /// 释放全部原生内存。
        /// </summary>
        public void Dispose()
        {
            for (int i = 0; i < CellCount; i++)
            {
                ref var list = ref Lists[i];
                if (list.PackedShapeIds != null) UnsafeUtility.Free(list.PackedShapeIds, _allocator);
                if (list.ProxyKeys != null)      UnsafeUtility.Free(list.ProxyKeys, _allocator);
                if (list.FatMinX != null)        UnsafeUtility.Free(list.FatMinX, _allocator);
                if (list.FatMinY != null)        UnsafeUtility.Free(list.FatMinY, _allocator);
                if (list.FatMaxX != null)        UnsafeUtility.Free(list.FatMaxX, _allocator);
                if (list.FatMaxY != null)        UnsafeUtility.Free(list.FatMaxY, _allocator);
                if (list.AnchorCells != null)     UnsafeUtility.Free(list.AnchorCells, _allocator);
            }
            if (Lists != null) { UnsafeUtility.Free(Lists, _allocator); Lists = null; }
            CellCount = 0;
        }
    }

    // ═══════════════════════════════════════════════════════════════════════════
    //  CellBVHUpdateJob — Phase A: per-Cell BVH 修改
    // ═══════════════════════════════════════════════════════════════════════════

    /// <summary>
    /// Phase A: per-Cell BVH 修改。IJobParallelFor 范围 [0, CellCount)。
    /// <para>每个 Cell 独立处理自己的 destroyList → moveList → createList。</para>
    /// <para>不同 Cell 的 BVH 完全独立, 无数据竞争。</para>
    /// <para>destroy 先执行释放节点空间; move 更新 FatAABB + ProxyData; create 新建 proxy + 写回 CellTrackerStore。</para>
    /// <para>move 和 create 中的 Shape 加入 MovedShapeList 供 Phase B 使用。</para>
    /// <para>全 Cell 调度 + early-exit: 调度范围为全部 Cell (不依赖 DirtyCellCount),
    /// 无请求的 Cell 直接跳过 (3 个 SafeCount 检查 ~1ns), 消除 DirtyCellCollector 同步点,
    /// 实现 Pre-A → Phase A 纯 JobHandle 链式调度。</para>
    /// <para>Pre-A 溢出保护: 检查 GlobalOverflowFlag, 溢出时跳过全部操作 (数据不可信)。</para>
    /// <para>对应文档: Docs/Modules/M02/BroadPhaseJobs.md §Phase A</para>
    /// </summary>
    [BurstCompile]
    public unsafe struct CellBVHUpdateJob : IJobParallelFor
    {
        /// <summary>per-Cell DynamicTree 数组 (读写: Dynamic Body 的 Destroy/Move/Create)</summary>
        [NativeDisableUnsafePtrRestriction] public CellBVHTree* DynamicTrees;

        /// <summary>per-Cell StaticTree 数组 (读写: Static Body 的 Destroy/Move/Create)</summary>
        [NativeDisableUnsafePtrRestriction] public CellBVHTree* StaticTrees;

        /// <summary>per-Cell 请求缓冲 (Pre-A 输出, 只读消费)</summary>
        [ReadOnly] [NativeDisableUnsafePtrRestriction] public PerCellRequestBuffers* RequestBuffers;

        /// <summary>
        /// CellTrackerStore 指针 (Create 时写回 ProxyKey)。
        /// <para>线程安全: 各 Cell job 写同一 Shape 的不同 slot, 无竞争。</para>
        /// </summary>
        [NativeDisableUnsafePtrRestriction] public CellTrackerStore* CellTracker;

        /// <summary>per-Cell MovedShapeList (Phase A 输出 → Phase B 输入, 仅 Dynamic 写入)</summary>
        [NativeDisableUnsafePtrRestriction] public CellMovedList* MovedLists;

        /// <summary>
        /// 按 TreeType 选择目标 BVH 树。0 = StaticTree, 1 = DynamicTree。
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        ref CellBVHTree SelectTree(int cellIdx, byte treeType)
        {
            return ref (treeType == 0 ? ref StaticTrees[cellIdx] : ref DynamicTrees[cellIdx]);
        }

        /// <summary>
        /// 处理一个 Cell 的全部 BVH 修改请求, 按 TreeType 分流到 Static/Dynamic 双树。
        /// <para>顺序: destroyList → moveList → createList (destroy 先执行释放空间)。</para>
        /// <para>仅 DynamicTree 的 move/create 写入 MovedShapeList (Static 不参与 DD pair-finding)。</para>
        /// <para>全 Cell 调度: cellIndex 即为 Cell 全局索引, 无请求的 Cell 直接 early-exit (零副作用)。</para>
        /// <para>Pre-A 溢出保护: GlobalOverflowFlag != 0 时跳过 (BroadPhaseSystem 会 Resize+Retry)。</para>
        /// </summary>
        /// <param name="cellIndex">Cell 全局索引 [0, CellCount)</param>
        public void Execute(int cellIndex)
        {
            // Pre-A 溢出时跳过全部操作: 请求数据可能截断, 后续会 Resize+Retry
            if (RequestBuffers->GlobalOverflowFlag != 0) return;

            int cellIdx = cellIndex;

            // 非 Dirty Cell early-exit: 三组请求列表均为空时跳过 (全 Cell 调度的代价: ~1ns/cell)
            ref var destroyList = ref RequestBuffers->DestroyLists[cellIdx];
            ref var moveList = ref RequestBuffers->MoveLists[cellIdx];
            ref var createList = ref RequestBuffers->CreateLists[cellIdx];
            int destroySafe = destroyList.SafeCount;
            int moveSafe = moveList.SafeCount;
            int createSafe = createList.SafeCount;
            if (destroySafe == 0 && moveSafe == 0 && createSafe == 0) return;

            ref var moved = ref MovedLists[cellIdx];
            moved.Count = 0;

            // ─── 1. destroyList: 按 TreeType 从正确的树中移除 proxy ───
            for (int i = 0; i < destroySafe; i++)
            {
                ref var tree = ref SelectTree(cellIdx, destroyList.TreeTypes[i]);
                tree.DestroyProxy(destroyList.ProxyKeys[i]);
            }

            // ─── 2. moveList: 按 TreeType 更新正确树中 proxy 的 FatAABB ───
            for (int i = 0; i < moveSafe; i++)
            {
                byte tt = moveList.TreeTypes[i];
                ref var tree = ref SelectTree(cellIdx, tt);
                int pk = moveList.ProxyKeys[i];
                tree.MoveProxy(pk,
                               moveList.FatMinX[i], moveList.FatMinY[i],
                               moveList.FatMaxX[i], moveList.FatMaxY[i]);

                long proxyData = PackProxyData(moveList.PackedShapeIds[i], moveList.AnchorCells[i]);
                tree.SetProxyData(pk, proxyData);

                if (tt != 0)
                {
                    moved.Add(moveList.PackedShapeIds[i], pk,
                              moveList.FatMinX[i], moveList.FatMinY[i],
                              moveList.FatMaxX[i], moveList.FatMaxY[i],
                              moveList.AnchorCells[i]);
                }
            }

            // ─── 3. createList: 按 TreeType 在正确的树中创建 proxy ───
            for (int i = 0; i < createSafe; i++)
            {
                byte tt = createList.TreeTypes[i];
                ref var tree = ref SelectTree(cellIdx, tt);
                long proxyData = PackProxyData(createList.PackedShapeIds[i], createList.AnchorCells[i]);

                int proxyKey = tree.CreateProxy(
                    createList.FatMinX[i], createList.FatMinY[i],
                    createList.FatMaxX[i], createList.FatMaxY[i],
                    ulong.MaxValue, proxyData);

                int cellTrackerId = createList.CellTrackerIds[i];
                int slot = createList.CellTrackerSlots[i];
                CellTracker->SetProxyKey(cellTrackerId, slot, proxyKey);

                if (tt != 0)
                {
                    moved.Add(createList.PackedShapeIds[i], proxyKey,
                              createList.FatMinX[i], createList.FatMinY[i],
                              createList.FatMaxX[i], createList.FatMaxY[i],
                              createList.AnchorCells[i]);
                }
            }
        }

        /// <summary>
        /// 将 PackedShapeId (32b) + AnchorCell (16b) 打包为 64-bit ProxyData。
        /// <para>布局: [0:31] PackedShapeId, [32:47] AnchorCell, [48:63] Reserved。</para>
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        static long PackProxyData(int packedShapeId, ushort anchorCell)
        {
            return (long)(uint)packedShapeId | ((long)anchorCell << 32);
        }
    }

    // ═══════════════════════════════════════════════════════════════════════════
    //  CellTrackerFinalizeJob — Post-A: per-shape CellTracker slot 重建
    // ═══════════════════════════════════════════════════════════════════════════

    /// <summary>
    /// Post-A: 按 ChangedShapeBuffer 重建 CellTrackerStore 的 per-shape slot 布局。
    /// <para>IJobParallelFor 范围 [0, ChangedShapes.Capacity)。</para>
    /// <para>使用 Capacity 而非 Count 调度, 避免 Pre-A → Post-A 间的同步点 (Count 只有 Pre-A Complete 后才可读)。
    /// index >= SafeCount 的 entry 通过 early-exit 跳过 (ChangedShapes.Count/Capacity 均可在 Job 内通过指针读取)。</para>
    /// <para>处理对象: Pre-A FatAABBComputeJob 中记录的 "tracker 布局可能变化的 Shape" 列表。</para>
    /// <para>per-shape 独占: 每 Shape 仅更新自己的 CellTrackerStore entry, 无数据竞争。</para>
    /// <para>Pre-A 溢出保护: 检查 GlobalOverflowFlag, 溢出时跳过全部 CellTracker 写入。
    /// 必须与 CellBVHUpdateJob 保持一致: 若 Phase A 因 overflow 跳过了 BVH 修改, Post-A 也必须跳过
    /// CellTracker 修改, 否则 BVH 旧状态 + CellTracker 新布局 会导致 retry 时 ProxyKey 不匹配。</para>
    /// <para>更新内容 (非溢出路径):
    ///   - CellIndices[newSlot] 写入 new cellIdx
    ///   - retained: ProxyKeys[newSlot] = old ProxyKeys[sourceOldSlot]
    ///   - create: 保留 Phase A 已写入 ProxyKeys[newSlot] 的新 proxy (不覆盖)
    ///   - empty: ProxyKeys/CellIndices 清为 -1
    ///   - CellCount/TreeType 写入新值
    /// </para>
    /// <para>对应文档: Docs/Modules/M02/BroadPhaseJobs.md §Post-A CellTrackerFinalizeJob</para>
    /// </summary>
    [BurstCompile]
    public unsafe struct CellTrackerFinalizeJob : IJobParallelFor
    {
        /// <summary>ChangedShapeBuffer 指针 (Pre-A 输出, 只读)</summary>
        [ReadOnly] [NativeDisableUnsafePtrRestriction] public ChangedShapeBuffer* ChangedShapes;

        /// <summary>CellTrackerStore 指针 (写 ProxyKeys/CellIndices/CellCount/TreeType)</summary>
        [NativeDisableUnsafePtrRestriction] public CellTrackerStore* CellTracker;

        /// <summary>
        /// PerCellRequestBuffers 指针 (只读 GlobalOverflowFlag): Pre-A 溢出时跳过全部 CellTracker 写入,
        /// 与 CellBVHUpdateJob 保持一致, 确保 BVH 和 CellTracker 在 overflow 时都不落地。
        /// </summary>
        [ReadOnly] [NativeDisableUnsafePtrRestriction] public PerCellRequestBuffers* RequestBuffers;

        /// <summary>
        /// 更新一个 Shape 的 CellTrackerStore entry: slot remap + 清理。
        /// <para>旧 ProxyKeys 从 ChangedShapeBuffer.OldProxyKeys 快照读取 (Pre-A 保存),
        /// 而非从 CellTracker 读取 — Phase A create 可能已覆盖同一 Shape 的 slot。</para>
        /// <para>1. 对 [0, newCellCount) 的 newSlot: 写 CellIndex; retained → 从 OldProxyKeys 快照 remap, create → 保留 Phase A 写入。</para>
        /// <para>2. 对 [newCellCount, MaxCellSpan) 的 slot: ClearSlot (ProxyKey + CellIndex 都设 -1)。</para>
        /// <para>3. 写入 CellCount + TreeType。</para>
        /// <para>全 Capacity 调度: index >= SafeCount 的 entry 直接 early-exit (链式调度避免同步)。</para>
        /// </summary>
        /// <param name="index">ChangedShapes 中的 entry 索引 [0, Capacity)</param>
        public void Execute(int index)
        {
            // Pre-A 溢出时跳过全部 CellTracker 写入: 与 Phase A skip 保持一致,
            // 避免 BVH 旧状态 + CellTracker 新布局的不一致
            if (RequestBuffers->GlobalOverflowFlag != 0) return;

            // early-exit: 调度范围为 Capacity, 但实际数据只有 SafeCount 条
            int safeCount = ChangedShapes->SafeCount;
            if (index >= safeCount) return;

            int cellTrackerId = ChangedShapes->CellTrackerIds[index];
            byte newCellCount = ChangedShapes->NewCellCounts[index];
            byte newTreeType = ChangedShapes->NewTreeTypes[index];

            int* newCellIndices = ChangedShapes->GetNewCellIndicesPtr(index);
            sbyte* sourceOldSlots = ChangedShapes->GetSourceOldSlotsPtr(index);

            // 旧 ProxyKeys 从 ChangedShapeBuffer 的 Pre-A 快照读取,
            // 避免读到 Phase A create 已覆盖的 slot 值。
            int* oldProxyKeysSnap = ChangedShapes->GetOldProxyKeysPtr(index);

            for (int newSlot = 0; newSlot < CellTrackerStore.MaxCellSpan; newSlot++)
            {
                sbyte sourceOldSlot = sourceOldSlots[newSlot];

                if (newSlot < newCellCount)
                {
                    CellTracker->SetCellIndex(cellTrackerId, newSlot, newCellIndices[newSlot]);

                    if (sourceOldSlot >= 0)
                    {
                        // retained: 从 Pre-A 快照读取旧 ProxyKey, remap 到 newSlot
                        CellTracker->SetProxyKey(cellTrackerId, newSlot, oldProxyKeysSnap[sourceOldSlot]);
                    }
                    // sourceOldSlot == -1: create slot, Phase A 已写入 ProxyKeys[newSlot], 不覆盖
                }
                else
                {
                    CellTracker->ClearSlot(cellTrackerId, newSlot);
                }
            }

            CellTracker->SetCellCount(cellTrackerId, newCellCount);
            CellTracker->SetTreeType(cellTrackerId, newTreeType);
        }
    }

    // ═══════════════════════════════════════════════════════════════════════════
    //  [已消除] DirtyCellCollector / PreACollectJob
    //  Phase A/B 改为全 Cell 范围调度 + Job 内 early-exit, 无需预收集 Dirty Cell 索引。
    //  Pre-A 溢出检测延迟到 Complete()⓪ 后通过 GlobalOverflowFlag 读取。
    //  对应设计变更: PhysicsSystemGroup.md §3 单链式调度。
    // ═══════════════════════════════════════════════════════════════════════════
}
