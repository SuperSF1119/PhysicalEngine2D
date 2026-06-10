// ═══════════════════════════════════════════════════════════════════════════════
// CellTrackerStore.cs
// 计划归属: impl-broadphase — M02 BroadPhase 碰撞管线
// 计划文件: .cursor/plans/ecs_physics_full_v1_3c2cbe30.plan.md
// 对应文档: Docs/Modules/Infrastructure/CellTrackerStore.md
// 功能概述: per-Shape Cell 跟踪存储。FreeList 模式 SideStoreBlock, 管理 BVH proxy 信息。
//          每个 Shape 最多跨 MaxCellSpan(4) 个 Cell (2D: 2×2),
//          每 Cell 一个 ProxyKey; CellCounts 跟踪活跃 Cell 数; TreeTypes 标记 Static/Dynamic。
//          Pre-A 只读旧 ProxyKeys 生成 diff; Phase A 写回新 ProxyKey; Post-A 更新 CellCount。
// ═══════════════════════════════════════════════════════════════════════════════

using System;
using System.Runtime.CompilerServices;
using CustomECS;

namespace CustomECS.Physics
{
    /// <summary>
    /// CellTracker SoA 字段索引常量。通过 CellTrackerStore.Block.GetArray / GetArrayRaw 访问。
    /// <para>每个 Shape 对应一个 CellTracker 记录, 最多跨 MaxCellSpan 个 Cell。</para>
    /// <para>对应文档: Docs/Modules/Infrastructure/CellTrackerStore.md §2</para>
    /// </summary>
    public static class CellTrackerFields
    {
        /// <summary>
        /// per-Shape ProxyKey 数组 (MaxCellSpan × int32 = 16B)。
        /// <para>ProxyKeys[id * MaxCellSpan + slot]: slot 位置的 BVH proxy key, -1 = 无效。</para>
        /// <para>Phase A CreateProxy 写回; destroyList 中携带旧 ProxyKey; Post-A remap。</para>
        /// </summary>
        public const int ProxyKeys = 0;

        /// <summary>
        /// per-Shape CellIndex 数组 (MaxCellSpan × int32 = 16B)。
        /// <para>CellIndices[id * MaxCellSpan + slot]: 该 slot 对应的全局 cellIdx, -1 = 无效。</para>
        /// <para>slot 是 Shape 覆盖 Cell 列表的紧凑下标, 不可从 slot/FatAABB 反推 cellIdx。</para>
        /// <para>Pre-A 只读; Post-A 写入 newCellIndices 并 remap。</para>
        /// </summary>
        public const int CellIndices = 1;

        /// <summary>
        /// per-Shape 活跃 Cell 数量 (byte, 1B)。
        /// <para>Post-A CellTrackerFinalizeJob 更新。Pre-A 读取用于遍历旧 ProxyKeys/CellIndices。</para>
        /// </summary>
        public const int CellCounts = 2;

        /// <summary>
        /// per-Shape 树类型标记 (byte, 1B)。0 = StaticTree, 1 = DynamicTree。
        /// <para>AddShape 时设置; Post-A 更新。</para>
        /// </summary>
        public const int TreeTypes = 3;

        /// <summary>字段总数。</summary>
        public const int FieldCount = 4;

        /// <summary>
        /// 各字段元素大小数组 (字节)。传入 SideStoreSchema.Create。
        /// <para>ProxyKeys(16B) + CellIndices(16B) + CellCounts(1B) + TreeTypes(1B) = 34B/Shape。</para>
        /// <para>100K shapes → 3.4 MB。</para>
        /// </summary>
        public static readonly int[] ElemSizes = new int[FieldCount]
        {
            CellTrackerStore.MaxCellSpan * sizeof(int), // 0: ProxyKeys (4 × int32 = 16B)
            CellTrackerStore.MaxCellSpan * sizeof(int), // 1: CellIndices (4 × int32 = 16B)
            sizeof(byte),                                // 2: CellCounts (1B)
            sizeof(byte),                                // 3: TreeTypes (1B)
        };
    }

    /// <summary>
    /// per-Shape Cell 跟踪存储容器。
    /// <para>FreeList 模式 SideStoreBlock 管理全部 CellTracker 记录。</para>
    /// <para>每个 Shape 通过 ShapeCold.CellTrackerId 引用此存储。</para>
    /// <para>FatAABB 跨 Cell 时, 一个 Shape 最多在 MaxCellSpan(4) 个 Cell 中各持有独立 BVH proxy。</para>
    /// <para>Pre-A 读 ProxyKeys 生成 move/create/destroy 请求; Phase A 写回新 ProxyKey;
    /// Post-A 更新 CellCount 并清理已 destroy 的 slot。</para>
    /// <para>对应文档: Docs/Modules/Infrastructure/CellTrackerStore.md</para>
    /// </summary>
    public unsafe struct CellTrackerStore : IDisposable
    {
        /// <summary>
        /// 最大 Cell 跨度 (2D: FatAABB 最多覆盖 2×2 = 4 个 Cell)。
        /// <para>ProxyKeys 字段元素大小 = MaxCellSpan × sizeof(int) = 16B。</para>
        /// </summary>
        public const int MaxCellSpan = 4;

        /// <summary>
        /// 无效 ProxyKey 哨兵值。表示该 slot 无 BVH proxy。
        /// </summary>
        public const int InvalidProxyKey = -1;

        /// <summary>
        /// CellTracker SoA 数据块 (FreeList 模式)。
        /// <para>功能: 管理全部 Shape 的 BVH proxy 跟踪记录。</para>
        /// </summary>
        public SideStoreBlock Block;

        // ═══════════════════════════════════════════════════════════════════
        //  生命周期 API
        // ═══════════════════════════════════════════════════════════════════

        /// <summary>
        /// 创建 CellTrackerStore。初始化 FreeList 模式 SideStoreBlock。
        /// <para>功能: PhysicsWorld.Create 调用。分配 CellTracker SoA 存储。</para>
        /// </summary>
        /// <param name="allocator">ChunkAllocator 指针</param>
        /// <param name="schema">CellTrackerSchema 指针, Flags 必须包含 FreeList | HasSystemFields</param>
        /// <param name="initialCapacity">初始容量 (推荐 1024, 与预估 Shape 数对齐)</param>
        /// <returns>初始化完成的 CellTrackerStore 实例</returns>
        public static CellTrackerStore Create(ChunkAllocator* allocator, SideStoreSchema* schema, int initialCapacity)
        {
            var store = new CellTrackerStore
            {
                Block = SideStoreBlock.Create(allocator, schema, initialCapacity),
            };

            // ProxyKeys + CellIndices 全部初始化为 -1
            int* proxyKeys = (int*)store.Block.GetArrayRaw(CellTrackerFields.ProxyKeys);
            int* cellIndices = (int*)store.Block.GetArrayRaw(CellTrackerFields.CellIndices);
            for (int i = 0; i < initialCapacity * MaxCellSpan; i++)
            {
                proxyKeys[i] = InvalidProxyKey;
                cellIndices[i] = -1;
            }

            return store;
        }

        /// <summary>
        /// 释放 CellTrackerStore 所有原生内存。
        /// <para>功能: PhysicsWorld.Dispose 调用。</para>
        /// </summary>
        public void Dispose()
        {
            Block.Dispose();
        }

        // ═══════════════════════════════════════════════════════════════════
        //  槽位分配 / 释放 (FreeList 模式, 仅主线程)
        // ═══════════════════════════════════════════════════════════════════

        /// <summary>
        /// 分配一个 CellTrackerId。返回值存入 ShapeCold.CellTrackerId。
        /// <para>初始 CellCount = 0, ProxyKeys 全 -1 (InvalidProxyKey)。</para>
        /// <para>功能: AddShape 时调用。Block.AllocateOrGrow 自动扩容。</para>
        /// </summary>
        /// <returns>新分配的 CellTrackerId (Block 内的 FreeList slot index)</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public int Allocate()
        {
            int id = Block.AllocateOrGrow();

            // 初始化: CellCount = 0, TreeType = 0, ProxyKeys + CellIndices 全 -1
            Block.GetArray<byte>(CellTrackerFields.CellCounts)[id] = 0;
            Block.GetArray<byte>(CellTrackerFields.TreeTypes)[id] = 0;
            int* keys = (int*)Block.GetArrayRaw(CellTrackerFields.ProxyKeys) + id * MaxCellSpan;
            int* cells = (int*)Block.GetArrayRaw(CellTrackerFields.CellIndices) + id * MaxCellSpan;
            keys[0] = InvalidProxyKey; keys[1] = InvalidProxyKey;
            keys[2] = InvalidProxyKey; keys[3] = InvalidProxyKey;
            cells[0] = -1; cells[1] = -1; cells[2] = -1; cells[3] = -1;

            return id;
        }

        /// <summary>
        /// 释放一个 CellTrackerId (Shape 销毁时调用)。
        /// <para>调用前必须已 DestroyProxy 该 Shape 在所有 Cell 中的 proxy。</para>
        /// <para>Block.Free 自动归还 FreeList + Revision++。</para>
        /// </summary>
        /// <param name="cellTrackerId">要释放的 CellTrackerId</param>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Free(int cellTrackerId)
        {
            Block.Free(cellTrackerId);
        }

        // ═══════════════════════════════════════════════════════════════════
        //  ProxyKeys 读写 (多 Cell proxy 管理核心)
        // ═══════════════════════════════════════════════════════════════════

        /// <summary>
        /// 读取指定 Shape 的 ProxyKey 数组指针 (MaxCellSpan 个 int slot)。
        /// <para>Pre-A 读取旧 ProxyKeys 生成 destroy/move 请求。</para>
        /// <para>无效 slot 值为 -1 (InvalidProxyKey)。</para>
        /// </summary>
        /// <param name="cellTrackerId">CellTrackerId (从 ShapeCold.CellTrackerId 获取)</param>
        /// <returns>指向 ProxyKeys[id * MaxCellSpan] 的 int* (4 个 slot)</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public int* GetProxyKeys(int cellTrackerId)
        {
            return (int*)Block.GetArrayRaw(CellTrackerFields.ProxyKeys) + cellTrackerId * MaxCellSpan;
        }

        /// <summary>
        /// 设置指定 Shape 在指定 slot 的 ProxyKey。
        /// <para>Phase A CellBVHUpdateJob.CreateProxy 后写回。</para>
        /// <para>线程安全: 同一 Shape 的不同 slot 由不同 Cell job 写入, 无竞争。</para>
        /// </summary>
        /// <param name="cellTrackerId">CellTrackerId</param>
        /// <param name="slot">Cell slot 索引 [0, MaxCellSpan)</param>
        /// <param name="proxyKey">BVH 中的 proxy key, 或 InvalidProxyKey</param>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void SetProxyKey(int cellTrackerId, int slot, int proxyKey)
        {
            ((int*)Block.GetArrayRaw(CellTrackerFields.ProxyKeys))
                [cellTrackerId * MaxCellSpan + slot] = proxyKey;
        }

        /// <summary>
        /// 清除指定 slot 的 ProxyKey (设为 InvalidProxyKey)。
        /// <para>Post-A CellTrackerFinalizeJob 清理已 destroy 的 proxy slot。</para>
        /// </summary>
        /// <param name="cellTrackerId">CellTrackerId</param>
        /// <param name="slot">Cell slot 索引 [0, MaxCellSpan)</param>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void ClearProxyKey(int cellTrackerId, int slot)
        {
            SetProxyKey(cellTrackerId, slot, InvalidProxyKey);
        }

        // ═══════════════════════════════════════════════════════════════════
        //  CellIndices 读写 (slot → 全局 cellIdx 显式映射)
        // ═══════════════════════════════════════════════════════════════════

        /// <summary>
        /// 读取指定 Shape 的 CellIndex 数组指针 (MaxCellSpan 个 int slot)。
        /// <para>slot 是 Shape 覆盖 Cell 列表的紧凑下标, CellIndices[slot] 是全局 cellIdx。</para>
        /// <para>Pre-A 读取旧 CellIndices 用于 FindOldSlot (按 oldCellIndices[i]==cellIdx 搜索)。</para>
        /// </summary>
        /// <param name="cellTrackerId">CellTrackerId (从 ShapeCold.CellTrackerId 获取)</param>
        /// <returns>指向 CellIndices[id * MaxCellSpan] 的 int* (4 个 slot)</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public int* GetCellIndices(int cellTrackerId)
        {
            return (int*)Block.GetArrayRaw(CellTrackerFields.CellIndices) + cellTrackerId * MaxCellSpan;
        }

        /// <summary>
        /// 设置指定 Shape 在指定 slot 的 CellIndex (全局 cellIdx)。
        /// <para>Post-A CellTrackerFinalizeJob 写入 newCellIndices。</para>
        /// </summary>
        /// <param name="cellTrackerId">CellTrackerId</param>
        /// <param name="slot">Cell slot 索引 [0, MaxCellSpan)</param>
        /// <param name="cellIndex">全局 cellIdx, 或 -1 表示无效</param>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void SetCellIndex(int cellTrackerId, int slot, int cellIndex)
        {
            ((int*)Block.GetArrayRaw(CellTrackerFields.CellIndices))
                [cellTrackerId * MaxCellSpan + slot] = cellIndex;
        }

        /// <summary>
        /// 清空指定 slot 的 ProxyKey 和 CellIndex (均设为 -1)。
        /// <para>Post-A 清理 newCellCount..MaxCellSpan 范围内的无效 slot。</para>
        /// </summary>
        /// <param name="cellTrackerId">CellTrackerId</param>
        /// <param name="slot">Cell slot 索引 [0, MaxCellSpan)</param>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void ClearSlot(int cellTrackerId, int slot)
        {
            SetProxyKey(cellTrackerId, slot, InvalidProxyKey);
            SetCellIndex(cellTrackerId, slot, -1);
        }

        // ═══════════════════════════════════════════════════════════════════
        //  CellCount 读写
        // ═══════════════════════════════════════════════════════════════════

        /// <summary>
        /// 读取指定 Shape 当前覆盖的 Cell 数量。
        /// <para>Pre-A 用于遍历旧 ProxyKeys (只读前 CellCount 个 slot)。</para>
        /// </summary>
        /// <param name="cellTrackerId">CellTrackerId</param>
        /// <returns>活跃 Cell 数量 [0, MaxCellSpan]</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public int GetCellCount(int cellTrackerId)
        {
            return Block.GetArray<byte>(CellTrackerFields.CellCounts)[cellTrackerId];
        }

        /// <summary>
        /// 设置指定 Shape 的 CellCount。
        /// <para>Post-A CellTrackerFinalizeJob 更新。</para>
        /// </summary>
        /// <param name="cellTrackerId">CellTrackerId</param>
        /// <param name="count">新的活跃 Cell 数量 [0, MaxCellSpan]</param>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void SetCellCount(int cellTrackerId, byte count)
        {
            Block.GetArray<byte>(CellTrackerFields.CellCounts)[cellTrackerId] = count;
        }

        // ═══════════════════════════════════════════════════════════════════
        //  TreeType 读写
        // ═══════════════════════════════════════════════════════════════════

        /// <summary>
        /// 读取指定 Shape 的树类型。0 = StaticTree, 1 = DynamicTree。
        /// </summary>
        /// <param name="cellTrackerId">CellTrackerId</param>
        /// <returns>0 (Static) 或 1 (Dynamic)</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public byte GetTreeType(int cellTrackerId)
        {
            return Block.GetArray<byte>(CellTrackerFields.TreeTypes)[cellTrackerId];
        }

        /// <summary>
        /// 设置指定 Shape 的树类型。AddShape 时调用。
        /// </summary>
        /// <param name="cellTrackerId">CellTrackerId</param>
        /// <param name="treeType">0 = StaticTree, 1 = DynamicTree</param>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void SetTreeType(int cellTrackerId, byte treeType)
        {
            Block.GetArray<byte>(CellTrackerFields.TreeTypes)[cellTrackerId] = treeType;
        }

        // ═══════════════════════════════════════════════════════════════════
        //  容量管理
        // ═══════════════════════════════════════════════════════════════════

        /// <summary>
        /// 确保容量至少为 requiredCapacity。Block.EnsureCapacity 自动管理扩容。
        /// <para>扩容后所有 GetArray/GetProxyKeys 返回的指针失效, 需重新获取。</para>
        /// </summary>
        /// <param name="requiredCapacity">目标最小容量</param>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void EnsureCapacity(int requiredCapacity)
        {
            Block.EnsureCapacity(requiredCapacity);
        }
    }
}
