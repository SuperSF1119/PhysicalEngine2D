// ═══════════════════════════════════════════════════════════════════════════════
// CellBVHTree.cs
// 计划归属: impl-broadphase — M02 BroadPhase 碰撞管线
// 计划文件: .cursor/plans/ecs_physics_full_v1_3c2cbe30.plan.md
// 对应文档: Docs/Modules/M02/PerCellBVH.md §2.2 (per-Cell 双树 BVH)
// 功能概述: Burst-compatible 动态 AABB 树 (Q16.16 int32 AABB, 64-bit ProxyData)。
//          适配 per-Cell BVH 场景: 每 Cell 一棵树, StaticTree 或 DynamicTree。
//          SAH 启发式插入 + AVL 平衡旋转, 栈式查询 (零 managed 分配)。
//          Node 52B (< 64B cache line), 原始指针存储, 支持动态扩容。
// ═══════════════════════════════════════════════════════════════════════════════

using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Unity.Burst;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Mathematics;

namespace CustomECS.Physics
{
    /// <summary>
    /// BVH 树节点。Q16.16 AABB + 64-bit ProxyData + 树结构字段。
    /// <para>52B, 低于 64B cache line, 保证单次加载命中全部热数据。</para>
    /// <para>功能: 存储 per-proxy 的 FatAABB、碰撞过滤位和 ProxyData (PackedShapeId + AnchorCell)。</para>
    /// <para>对应文档: Docs/Modules/M02/PerCellBVH.md §2.2</para>
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct BVHNode
    {
        /// <summary>FatAABB 最小 X (Q16.16 int32)</summary>
        public int MinX;
        /// <summary>FatAABB 最小 Y (Q16.16 int32)</summary>
        public int MinY;
        /// <summary>FatAABB 最大 X (Q16.16 int32)</summary>
        public int MaxX;
        /// <summary>FatAABB 最大 Y (Q16.16 int32)</summary>
        public int MaxY;

        /// <summary>碰撞过滤 CategoryBits (与查询 maskBits 做 AND 过滤)</summary>
        public ulong CategoryBits;

        /// <summary>
        /// 64-bit proxy 数据: [0:31] PackedShapeId, [32:47] AnchorCell, [48:63] Reserved。
        /// <para>仅叶节点有效。Phase B pairCallback 从此字段直接解包 AnchorCell 去重。</para>
        /// </summary>
        public long ProxyData;

        /// <summary>左子节点索引 (NullNode = -1 表示叶节点)</summary>
        public int Child1;
        /// <summary>右子节点索引</summary>
        public int Child2;
        /// <summary>父节点索引 (NullNode = -1 表示根节点)</summary>
        public int Parent;
        /// <summary>子树高度 (叶 = 0, 内部 = max(child1.h, child2.h) + 1)</summary>
        public int Height;
        /// <summary>空闲链表下一节点 (仅释放后有效, 活跃节点此字段无意义)</summary>
        public int NextFree;

        /// <summary>判断是否为叶节点 (无左子节点即为叶)</summary>
        public bool IsLeaf
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => Child1 == CellBVHTree.NullNode;
        }
    }

    /// <summary>
    /// Burst-compatible 动态 AABB 树。per-Cell BVH 的核心数据结构。
    /// <para>Q16.16 int32 AABB 节点 (52B), SAH 启发式插入, AVL 平衡旋转。</para>
    /// <para>栈式查询返回 proxyId 列表, 零 managed 分配, 适合 Burst Job 调用。</para>
    /// <para>对应文档: Docs/Modules/M02/PerCellBVH.md §2.2 (NativeDynamicTree)</para>
    /// <para>功能: 支持 CreateProxy / DestroyProxy / MoveProxy / EnlargeAABB / Query。</para>
    /// </summary>
    [BurstCompile]
    public unsafe struct CellBVHTree : IDisposable
    {
        /// <summary>无效节点索引常量</summary>
        public const int NullNode = -1;

        /// <summary>查询遍历栈的固定容量 (支持 2^256 个叶节点的树高度)</summary>
        const int QueryStackCap = 256;

        /// <summary>节点数组原始指针</summary>
        public BVHNode* Nodes;
        /// <summary>节点数组已分配容量</summary>
        public int Capacity;
        /// <summary>下一个可用的新节点 ID (高水位)</summary>
        public int NextId;
        /// <summary>活跃节点计数 (含叶和内部节点, 不含已释放)</summary>
        public int NodeCount;
        /// <summary>树根节点索引</summary>
        public int Root;
        /// <summary>空闲链表头部索引</summary>
        public int FreeList;
        /// <summary>分配器类型 (用于 Grow/Dispose)</summary>
        public Allocator AllocatorLabel;

        // ─────────────────────────────────────────────────────────────
        //  构造 / 释放
        // ─────────────────────────────────────────────────────────────

        /// <summary>
        /// 创建 CellBVHTree, 预分配 initialCapacity 个节点空间。
        /// <para>功能: 初始化空树。64B 对齐分配, 符合 cache-collision-avoidance A2 规则。</para>
        /// </summary>
        /// <param name="initialCapacity">初始节点容量 (推荐质数, 如 31/61/127, 遵循 A1 规则)</param>
        /// <param name="allocator">Unity 分配器</param>
        /// <returns>初始化完成的空 CellBVHTree</returns>
        public static CellBVHTree Create(int initialCapacity, Allocator allocator)
        {
            if (initialCapacity < 16)
                initialCapacity = 16;

            var tree = new CellBVHTree
            {
                Capacity = initialCapacity,
                NextId = 0,
                NodeCount = 0,
                Root = NullNode,
                FreeList = NullNode,
                AllocatorLabel = allocator,
            };
            tree.Nodes = (BVHNode*)UnsafeUtility.Malloc(
                sizeof(BVHNode) * initialCapacity, 64, allocator);
            UnsafeUtility.MemClear(tree.Nodes, sizeof(BVHNode) * initialCapacity);
            return tree;
        }

        /// <summary>
        /// 释放全部节点内存。
        /// <para>功能: 销毁树, 归还原生内存。</para>
        /// </summary>
        public void Dispose()
        {
            if (Nodes != null)
            {
                UnsafeUtility.Free(Nodes, AllocatorLabel);
                Nodes = null;
            }
            Root = NullNode;
            FreeList = NullNode;
            NodeCount = 0;
            NextId = 0;
            Capacity = 0;
        }

        // ─────────────────────────────────────────────────────────────
        //  Proxy 操作 (CreateProxy / DestroyProxy / MoveProxy / EnlargeAABB)
        // ─────────────────────────────────────────────────────────────

        /// <summary>
        /// 创建 proxy 叶节点, 插入到树中。返回 proxyId。
        /// <para>功能: BroadPhase Phase A createList 调用。SAH 启发式选择最优插入位置。</para>
        /// <para>对应文档: Docs/Modules/M02/PerCellBVH.md §3.1 Phase A ③</para>
        /// </summary>
        /// <param name="minX">FatAABB minX (Q16.16)</param>
        /// <param name="minY">FatAABB minY (Q16.16)</param>
        /// <param name="maxX">FatAABB maxX (Q16.16)</param>
        /// <param name="maxY">FatAABB maxY (Q16.16)</param>
        /// <param name="categoryBits">碰撞过滤位</param>
        /// <param name="proxyData">64-bit proxy 数据 (PackedShapeId | AnchorCell)</param>
        /// <returns>新建的 proxyId (用于后续 MoveProxy/DestroyProxy)</returns>
        public int CreateProxy(int minX, int minY, int maxX, int maxY,
                               ulong categoryBits, long proxyData)
        {
            int proxyId = AllocNode();
            ref var node = ref Nodes[proxyId];
            node.MinX = minX;
            node.MinY = minY;
            node.MaxX = maxX;
            node.MaxY = maxY;
            node.CategoryBits = categoryBits;
            node.ProxyData = proxyData;
            node.Height = 0;
            node.Child1 = NullNode;
            node.Child2 = NullNode;

            InsertLeaf(proxyId);
            return proxyId;
        }

        /// <summary>
        /// 销毁 proxy 叶节点, 从树中移除并回收。
        /// <para>功能: BroadPhase Phase A destroyList 调用。将 proxy 从树中摘除, 回收节点到空闲链表。</para>
        /// <para>对应文档: Docs/Modules/M02/PerCellBVH.md §3.1 Phase A ①</para>
        /// </summary>
        /// <param name="proxyId">要销毁的 proxyId</param>
        public void DestroyProxy(int proxyId)
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (proxyId < 0 || proxyId >= Capacity)
            {
                LogProxyOutOfBounds(0, proxyId, Capacity);
                return;
            }
#endif
            RemoveLeaf(proxyId);
            FreeNode(proxyId);
        }

        /// <summary>
        /// 移动 proxy: 若新 AABB 超出旧 AABB, 移除后重新插入。返回 true 表示发生了树修改。
        /// <para>功能: BroadPhase Phase A moveList 调用。FatAABB temporal coherence 使多数帧无需真正移动。</para>
        /// <para>对应文档: Docs/Modules/M02/PerCellBVH.md §3.1 Phase A ②</para>
        /// </summary>
        /// <param name="proxyId">proxy 索引</param>
        /// <param name="newMinX">新 FatAABB minX (Q16.16)</param>
        /// <param name="newMinY">新 FatAABB minY (Q16.16)</param>
        /// <param name="newMaxX">新 FatAABB maxX (Q16.16)</param>
        /// <param name="newMaxY">新 FatAABB maxY (Q16.16)</param>
        /// <returns>true = 发生了树结构修改 (remove + re-insert); false = 新 AABB 仍在旧 AABB 内, 无修改</returns>
        public bool MoveProxy(int proxyId, int newMinX, int newMinY, int newMaxX, int newMaxY)
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (proxyId < 0 || proxyId >= Capacity)
            {
                LogProxyOutOfBounds(1, proxyId, Capacity);
                return false;
            }
#endif
            ref var node = ref Nodes[proxyId];
            if (newMinX >= node.MinX && newMinY >= node.MinY &&
                newMaxX <= node.MaxX && newMaxY <= node.MaxY)
                return false;

            RemoveLeaf(proxyId);
            node.MinX = newMinX;
            node.MinY = newMinY;
            node.MaxX = newMaxX;
            node.MaxY = newMaxY;
            InsertLeaf(proxyId);
            return true;
        }

        /// <summary>
        /// 原地膨胀 proxy AABB 并向上传播。用于 BVHRefitSystem (#11)。
        /// <para>功能: post-solver 后 FatAABB 扩大 (不 remove/re-insert), 仅向上合并父节点 AABB。</para>
        /// <para>对应文档: Docs/Modules/M02/BVHRefitSystem.md §EnlargeAABB</para>
        /// </summary>
        /// <param name="proxyId">proxy 索引</param>
        /// <param name="newMinX">新 AABB minX (Q16.16)</param>
        /// <param name="newMinY">新 AABB minY (Q16.16)</param>
        /// <param name="newMaxX">新 AABB maxX (Q16.16)</param>
        /// <param name="newMaxY">新 AABB maxY (Q16.16)</param>
        public void EnlargeAABB(int proxyId, int newMinX, int newMinY, int newMaxX, int newMaxY)
        {
            ref var node = ref Nodes[proxyId];
            node.MinX = math.min(node.MinX, newMinX);
            node.MinY = math.min(node.MinY, newMinY);
            node.MaxX = math.max(node.MaxX, newMaxX);
            node.MaxY = math.max(node.MaxY, newMaxY);

            int parent = node.Parent;
            while (parent != NullNode)
            {
                ref var p = ref Nodes[parent];
                int c1 = p.Child1;
                int c2 = p.Child2;
                p.MinX = math.min(Nodes[c1].MinX, Nodes[c2].MinX);
                p.MinY = math.min(Nodes[c1].MinY, Nodes[c2].MinY);
                p.MaxX = math.max(Nodes[c1].MaxX, Nodes[c2].MaxX);
                p.MaxY = math.max(Nodes[c1].MaxY, Nodes[c2].MaxY);
                parent = p.Parent;
            }
        }

        /// <summary>
        /// 更新 proxy 的 64-bit ProxyData (原地, 不修改树结构)。
        /// <para>功能: Phase A moveList 中更新 AnchorCell 等打包数据。</para>
        /// </summary>
        /// <param name="proxyId">proxy 索引</param>
        /// <param name="newProxyData">新的 ProxyData</param>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void SetProxyData(int proxyId, long newProxyData)
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (proxyId < 0 || proxyId >= Capacity)
            {
                LogProxyOutOfBounds(2, proxyId, Capacity);
                return;
            }
#endif
            Nodes[proxyId].ProxyData = newProxyData;
        }

        [BurstDiscard]
        static void LogProxyOutOfBounds(int operation, int proxyId, int capacity)
        {
            string operationName = operation == 0
                ? "DestroyProxy"
                : operation == 1
                    ? "MoveProxy"
                    : "SetProxyData";
            UnityEngine.Debug.LogError(
                $"[CellBVHTree.{operationName}] proxyId={proxyId} OUT OF BOUNDS! Capacity={capacity}");
        }

        /// <summary>
        /// 读取 proxy 的 64-bit ProxyData。
        /// <para>功能: Phase B pairCallback 解包 PackedShapeId + AnchorCell。</para>
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public long GetProxyData(int proxyId)
        {
            return Nodes[proxyId].ProxyData;
        }

        /// <summary>
        /// 读取 proxy 的 CategoryBits。
        /// <para>功能: Phase B pairCallback 碰撞过滤。</para>
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public ulong GetCategoryBits(int proxyId)
        {
            return Nodes[proxyId].CategoryBits;
        }

        /// <summary>
        /// 读取 proxy 的 FatAABB (Q16.16)。
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void GetAABB(int proxyId, out int minX, out int minY, out int maxX, out int maxY)
        {
            ref var n = ref Nodes[proxyId];
            minX = n.MinX;
            minY = n.MinY;
            maxX = n.MaxX;
            maxY = n.MaxY;
        }

        // ─────────────────────────────────────────────────────────────
        //  查询
        // ─────────────────────────────────────────────────────────────

        /// <summary>
        /// AABB 重叠查询。返回所有与 queryAABB 重叠的叶节点 proxyId, 经 maskBits 过滤。
        /// <para>功能: Phase B PairFinding 双树查询核心。栈式遍历, 零 managed 分配, Burst 安全。</para>
        /// <para>对应文档: Docs/Modules/M02/PerCellBVH.md §3.1 Phase B</para>
        /// </summary>
        /// <param name="qMinX">查询 AABB minX (Q16.16)</param>
        /// <param name="qMinY">查询 AABB minY (Q16.16)</param>
        /// <param name="qMaxX">查询 AABB maxX (Q16.16)</param>
        /// <param name="qMaxY">查询 AABB maxY (Q16.16)</param>
        /// <param name="maskBits">碰撞过滤掩码 (node.CategoryBits &amp; maskBits != 0 才通过)</param>
        /// <param name="results">结果 proxyId 缓冲区 (调用方分配)</param>
        /// <param name="count">输入: 已写入数量; 输出: 更新后的数量</param>
        /// <param name="maxCount">results 缓冲区最大容量</param>
        /// <returns>true = 结果被截断 (存在通过过滤的叶节点但 count 已达 maxCount), 调用方应扩容重试</returns>
        public bool Query(int qMinX, int qMinY, int qMaxX, int qMaxY,
                          ulong maskBits, int* results, ref int count, int maxCount)
        {
            if (Root == NullNode)
                return false;

            bool truncated = false;
            int* stack = stackalloc int[QueryStackCap];
            int stackTop = 0;
            stack[stackTop++] = Root;

            while (stackTop > 0)
            {
                int nodeId = stack[--stackTop];
                if (nodeId == NullNode)
                    continue;

                ref var node = ref Nodes[nodeId];
                if (node.MaxX < qMinX || node.MaxY < qMinY ||
                    qMaxX < node.MinX || qMaxY < node.MinY)
                    continue;

                if (node.IsLeaf)
                {
                    if ((node.CategoryBits & maskBits) != 0)
                    {
                        if (count < maxCount)
                            results[count++] = nodeId;
                        else
                            truncated = true;
                    }
                }
                else
                {
                    if (stackTop + 2 <= QueryStackCap)
                    {
                        stack[stackTop++] = node.Child1;
                        stack[stackTop++] = node.Child2;
                    }
                }
            }

            return truncated;
        }

        /// <summary>
        /// AABB 重叠查询 (不过滤 CategoryBits, 返回全部重叠叶节点)。
        /// <para>功能: WorldQuery / CCD 等不需要碰撞过滤的场景。</para>
        /// </summary>
        /// <returns>true = 结果被截断 (存在重叠叶节点但 count 已达 maxCount), 调用方应扩容重试</returns>
        public bool QueryAll(int qMinX, int qMinY, int qMaxX, int qMaxY,
                             int* results, ref int count, int maxCount)
        {
            if (Root == NullNode)
                return false;

            bool truncated = false;
            int* stack = stackalloc int[QueryStackCap];
            int stackTop = 0;
            stack[stackTop++] = Root;

            while (stackTop > 0)
            {
                int nodeId = stack[--stackTop];
                if (nodeId == NullNode)
                    continue;

                ref var node = ref Nodes[nodeId];
                if (node.MaxX < qMinX || node.MaxY < qMinY ||
                    qMaxX < node.MinX || qMaxY < node.MinY)
                    continue;

                if (node.IsLeaf)
                {
                    if (count < maxCount)
                        results[count++] = nodeId;
                    else
                        truncated = true;
                }
                else
                {
                    if (stackTop + 2 <= QueryStackCap)
                    {
                        stack[stackTop++] = node.Child1;
                        stack[stackTop++] = node.Child2;
                    }
                }
            }

            return truncated;
        }

        /// <summary>
        /// 获取树中叶节点数量 (= 活跃 proxy 数)。
        /// </summary>
        public int LeafCount
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get
            {
                // 每个叶需要 1 个叶节点 + (leafCount - 1) 个内部节点
                // 即 NodeCount = 2 * LeafCount - 1 (当 LeafCount >= 1)
                return NodeCount > 0 ? (NodeCount + 1) / 2 : 0;
            }
        }

        // ─────────────────────────────────────────────────────────────
        //  内部: 节点分配 / 释放
        // ─────────────────────────────────────────────────────────────

        /// <summary>
        /// 分配一个新节点。优先从空闲链表复用, 否则从高水位区域分配, 容量不足时自动扩容。
        /// <para>功能: CreateProxy / InsertLeaf 内部使用。</para>
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        int AllocNode()
        {
            int id;
            if (FreeList != NullNode)
            {
                id = FreeList;
                FreeList = Nodes[id].NextFree;
            }
            else
            {
                if (NextId >= Capacity)
                    Grow();
                id = NextId++;
            }

            Nodes[id] = default;
            Nodes[id].Parent = NullNode;
            Nodes[id].Child1 = NullNode;
            Nodes[id].Child2 = NullNode;
            Nodes[id].NextFree = NullNode;
            Nodes[id].Height = 0;
            NodeCount++;
            return id;
        }

        /// <summary>
        /// 释放节点, 加入空闲链表。
        /// <para>功能: DestroyProxy / RemoveLeaf 内部使用。</para>
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        void FreeNode(int id)
        {
            Nodes[id] = default;
            Nodes[id].Parent = NullNode;
            Nodes[id].Child1 = NullNode;
            Nodes[id].Child2 = NullNode;
            Nodes[id].Height = -1;
            Nodes[id].NextFree = FreeList;
            FreeList = id;
            NodeCount--;
        }

        /// <summary>
        /// 容量翻倍扩容。新节点区域清零。
        /// <para>功能: AllocNode 容量不足时自动调用。</para>
        /// </summary>
        void Grow()
        {
            int newCapacity = Capacity * 2;
            var newNodes = (BVHNode*)UnsafeUtility.Malloc(
                sizeof(BVHNode) * newCapacity, 64, AllocatorLabel);
            UnsafeUtility.MemCpy(newNodes, Nodes, sizeof(BVHNode) * Capacity);
            UnsafeUtility.MemClear(newNodes + Capacity, sizeof(BVHNode) * (newCapacity - Capacity));
            UnsafeUtility.Free(Nodes, AllocatorLabel);
            Nodes = newNodes;
            Capacity = newCapacity;
        }

        // ─────────────────────────────────────────────────────────────
        //  内部: 叶节点插入 / 移除 (SAH + AVL 平衡)
        // ─────────────────────────────────────────────────────────────

        /// <summary>
        /// 将叶节点插入树中。使用 SAH (Surface Area Heuristic) 选择最优位置,
        /// 插入后沿路径向上修复高度和 AABB, 并执行 AVL 旋转保持平衡。
        /// <para>功能: CreateProxy / MoveProxy 重插入使用。</para>
        /// </summary>
        void InsertLeaf(int leaf)
        {
            if (Root == NullNode)
            {
                Root = leaf;
                Nodes[leaf].Parent = NullNode;
                return;
            }

            int leafMinX = Nodes[leaf].MinX, leafMinY = Nodes[leaf].MinY;
            int leafMaxX = Nodes[leaf].MaxX, leafMaxY = Nodes[leaf].MaxY;

            int index = Root;
            while (!Nodes[index].IsLeaf)
            {
                int child1 = Nodes[index].Child1;
                int child2 = Nodes[index].Child2;

                int area = Perimeter(Nodes[index].MinX, Nodes[index].MinY,
                                     Nodes[index].MaxX, Nodes[index].MaxY);

                MergeAABB(out int cmMinX, out int cmMinY, out int cmMaxX, out int cmMaxY,
                          Nodes[index].MinX, Nodes[index].MinY, Nodes[index].MaxX, Nodes[index].MaxY,
                          leafMinX, leafMinY, leafMaxX, leafMaxY);
                int combinedArea = Perimeter(cmMinX, cmMinY, cmMaxX, cmMaxY);

                int cost = 2 * combinedArea;
                int inheritanceCost = 2 * (combinedArea - area);

                int cost1 = ComputeChildCost(child1, leafMinX, leafMinY, leafMaxX, leafMaxY, inheritanceCost);
                int cost2 = ComputeChildCost(child2, leafMinX, leafMinY, leafMaxX, leafMaxY, inheritanceCost);

                if (cost < cost1 && cost < cost2)
                    break;

                index = cost1 < cost2 ? child1 : child2;
            }

            int sibling = index;
            int oldParent = Nodes[sibling].Parent;
            int newParent = AllocNode();

            ref var np = ref Nodes[newParent];
            np.Parent = oldParent;
            np.ProxyData = -1;
            MergeAABB(out np.MinX, out np.MinY, out np.MaxX, out np.MaxY,
                      Nodes[leaf].MinX, Nodes[leaf].MinY, Nodes[leaf].MaxX, Nodes[leaf].MaxY,
                      Nodes[sibling].MinX, Nodes[sibling].MinY, Nodes[sibling].MaxX, Nodes[sibling].MaxY);
            np.Height = Nodes[sibling].Height + 1;
            np.Child1 = sibling;
            np.Child2 = leaf;

            Nodes[sibling].Parent = newParent;
            Nodes[leaf].Parent = newParent;

            if (oldParent != NullNode)
            {
                ref var op = ref Nodes[oldParent];
                if (op.Child1 == sibling)
                    op.Child1 = newParent;
                else
                    op.Child2 = newParent;
            }
            else
            {
                Root = newParent;
            }

            FixHeightsAndAABBs(newParent);
        }

        /// <summary>
        /// 从树中移除叶节点, 维护树结构。
        /// <para>功能: DestroyProxy / MoveProxy 移除使用。</para>
        /// </summary>
        void RemoveLeaf(int leaf)
        {
            if (leaf == Root)
            {
                Root = NullNode;
                return;
            }

            int parent = Nodes[leaf].Parent;
            int grandParent = Nodes[parent].Parent;
            int sibling = Nodes[parent].Child1 == leaf
                ? Nodes[parent].Child2
                : Nodes[parent].Child1;

            if (grandParent != NullNode)
            {
                ref var gp = ref Nodes[grandParent];
                if (gp.Child1 == parent)
                    gp.Child1 = sibling;
                else
                    gp.Child2 = sibling;
                Nodes[sibling].Parent = grandParent;
                FreeNode(parent);
                FixHeightsAndAABBs(grandParent);
            }
            else
            {
                Root = sibling;
                Nodes[sibling].Parent = NullNode;
                FreeNode(parent);
            }
        }

        /// <summary>
        /// 沿路径向上修复高度和 AABB, 并执行 AVL 旋转保持平衡 (平衡因子 ≤ 1)。
        /// <para>功能: InsertLeaf / RemoveLeaf 后的树结构修复。</para>
        /// </summary>
        void FixHeightsAndAABBs(int index)
        {
            while (index != NullNode)
            {
                index = Balance(index);
                int c1 = Nodes[index].Child1;
                int c2 = Nodes[index].Child2;
                if (c1 == NullNode || c2 == NullNode)
                    break;

                ref var node = ref Nodes[index];
                node.Height = 1 + math.max(Nodes[c1].Height, Nodes[c2].Height);
                MergeAABB(out node.MinX, out node.MinY, out node.MaxX, out node.MaxY,
                          Nodes[c1].MinX, Nodes[c1].MinY, Nodes[c1].MaxX, Nodes[c1].MaxY,
                          Nodes[c2].MinX, Nodes[c2].MinY, Nodes[c2].MaxX, Nodes[c2].MaxY);
                index = node.Parent;
            }
        }

        /// <summary>
        /// AVL 平衡检测 + 旋转。若 |balance| > 1 则执行单旋转, 返回新的子树根。
        /// <para>功能: FixHeightsAndAABBs 中逐层调用, 保证树高 O(log N)。</para>
        /// </summary>
        int Balance(int iA)
        {
            if (Nodes[iA].IsLeaf || Nodes[iA].Height < 2)
                return iA;

            int iB = Nodes[iA].Child1;
            int iC = Nodes[iA].Child2;
            int balance = Nodes[iC].Height - Nodes[iB].Height;

            if (balance > 1)
                return RotateRight(iA, iB, iC);
            if (balance < -1)
                return RotateLeft(iA, iB, iC);
            return iA;
        }

        /// <summary>
        /// 右旋转: C 比 B 高。将 C 提升为子树根, A 下沉为 C 的子节点。
        /// <para>功能: AVL 平衡旋转 (balance > 1 时调用)。</para>
        /// </summary>
        int RotateRight(int iA, int iB, int iC)
        {
            int iF = Nodes[iC].Child1;
            int iG = Nodes[iC].Child2;

            Nodes[iC].Child1 = iA;
            Nodes[iC].Parent = Nodes[iA].Parent;
            Nodes[iA].Parent = iC;

            if (Nodes[iC].Parent != NullNode)
            {
                ref var p = ref Nodes[Nodes[iC].Parent];
                if (p.Child1 == iA) p.Child1 = iC;
                else p.Child2 = iC;
            }
            else
            {
                Root = iC;
            }

            if (Nodes[iF].Height > Nodes[iG].Height)
            {
                Nodes[iC].Child2 = iF;
                Nodes[iA].Child2 = iG;
                Nodes[iG].Parent = iA;
                MergeAABB(out Nodes[iA].MinX, out Nodes[iA].MinY, out Nodes[iA].MaxX, out Nodes[iA].MaxY,
                          Nodes[iB].MinX, Nodes[iB].MinY, Nodes[iB].MaxX, Nodes[iB].MaxY,
                          Nodes[iG].MinX, Nodes[iG].MinY, Nodes[iG].MaxX, Nodes[iG].MaxY);
                MergeAABB(out Nodes[iC].MinX, out Nodes[iC].MinY, out Nodes[iC].MaxX, out Nodes[iC].MaxY,
                          Nodes[iA].MinX, Nodes[iA].MinY, Nodes[iA].MaxX, Nodes[iA].MaxY,
                          Nodes[iF].MinX, Nodes[iF].MinY, Nodes[iF].MaxX, Nodes[iF].MaxY);
                Nodes[iA].Height = 1 + math.max(Nodes[iB].Height, Nodes[iG].Height);
                Nodes[iC].Height = 1 + math.max(Nodes[iA].Height, Nodes[iF].Height);
            }
            else
            {
                Nodes[iC].Child2 = iG;
                Nodes[iA].Child2 = iF;
                Nodes[iF].Parent = iA;
                MergeAABB(out Nodes[iA].MinX, out Nodes[iA].MinY, out Nodes[iA].MaxX, out Nodes[iA].MaxY,
                          Nodes[iB].MinX, Nodes[iB].MinY, Nodes[iB].MaxX, Nodes[iB].MaxY,
                          Nodes[iF].MinX, Nodes[iF].MinY, Nodes[iF].MaxX, Nodes[iF].MaxY);
                MergeAABB(out Nodes[iC].MinX, out Nodes[iC].MinY, out Nodes[iC].MaxX, out Nodes[iC].MaxY,
                          Nodes[iA].MinX, Nodes[iA].MinY, Nodes[iA].MaxX, Nodes[iA].MaxY,
                          Nodes[iG].MinX, Nodes[iG].MinY, Nodes[iG].MaxX, Nodes[iG].MaxY);
                Nodes[iA].Height = 1 + math.max(Nodes[iB].Height, Nodes[iF].Height);
                Nodes[iC].Height = 1 + math.max(Nodes[iA].Height, Nodes[iG].Height);
            }
            return iC;
        }

        /// <summary>
        /// 左旋转: B 比 C 高。将 B 提升为子树根, A 下沉为 B 的子节点。
        /// <para>功能: AVL 平衡旋转 (balance &lt; -1 时调用)。</para>
        /// </summary>
        int RotateLeft(int iA, int iB, int iC)
        {
            int iD = Nodes[iB].Child1;
            int iE = Nodes[iB].Child2;

            Nodes[iB].Child1 = iA;
            Nodes[iB].Parent = Nodes[iA].Parent;
            Nodes[iA].Parent = iB;

            if (Nodes[iB].Parent != NullNode)
            {
                ref var p = ref Nodes[Nodes[iB].Parent];
                if (p.Child1 == iA) p.Child1 = iB;
                else p.Child2 = iB;
            }
            else
            {
                Root = iB;
            }

            if (Nodes[iD].Height > Nodes[iE].Height)
            {
                Nodes[iB].Child2 = iD;
                Nodes[iA].Child1 = iE;
                Nodes[iE].Parent = iA;
                MergeAABB(out Nodes[iA].MinX, out Nodes[iA].MinY, out Nodes[iA].MaxX, out Nodes[iA].MaxY,
                          Nodes[iC].MinX, Nodes[iC].MinY, Nodes[iC].MaxX, Nodes[iC].MaxY,
                          Nodes[iE].MinX, Nodes[iE].MinY, Nodes[iE].MaxX, Nodes[iE].MaxY);
                MergeAABB(out Nodes[iB].MinX, out Nodes[iB].MinY, out Nodes[iB].MaxX, out Nodes[iB].MaxY,
                          Nodes[iA].MinX, Nodes[iA].MinY, Nodes[iA].MaxX, Nodes[iA].MaxY,
                          Nodes[iD].MinX, Nodes[iD].MinY, Nodes[iD].MaxX, Nodes[iD].MaxY);
                Nodes[iA].Height = 1 + math.max(Nodes[iC].Height, Nodes[iE].Height);
                Nodes[iB].Height = 1 + math.max(Nodes[iA].Height, Nodes[iD].Height);
            }
            else
            {
                Nodes[iB].Child2 = iE;
                Nodes[iA].Child1 = iD;
                Nodes[iD].Parent = iA;
                MergeAABB(out Nodes[iA].MinX, out Nodes[iA].MinY, out Nodes[iA].MaxX, out Nodes[iA].MaxY,
                          Nodes[iC].MinX, Nodes[iC].MinY, Nodes[iC].MaxX, Nodes[iC].MaxY,
                          Nodes[iD].MinX, Nodes[iD].MinY, Nodes[iD].MaxX, Nodes[iD].MaxY);
                MergeAABB(out Nodes[iB].MinX, out Nodes[iB].MinY, out Nodes[iB].MaxX, out Nodes[iB].MaxY,
                          Nodes[iA].MinX, Nodes[iA].MinY, Nodes[iA].MaxX, Nodes[iA].MaxY,
                          Nodes[iE].MinX, Nodes[iE].MinY, Nodes[iE].MaxX, Nodes[iE].MaxY);
                Nodes[iA].Height = 1 + math.max(Nodes[iC].Height, Nodes[iD].Height);
                Nodes[iB].Height = 1 + math.max(Nodes[iA].Height, Nodes[iE].Height);
            }
            return iB;
        }

        // ─────────────────────────────────────────────────────────────
        //  内部: AABB 辅助 (Q16.16 int32)
        // ─────────────────────────────────────────────────────────────

        /// <summary>
        /// 合并两个 Q16.16 AABB, 计算包围盒。
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        static void MergeAABB(out int minX, out int minY, out int maxX, out int maxY,
                              int aMinX, int aMinY, int aMaxX, int aMaxY,
                              int bMinX, int bMinY, int bMaxX, int bMaxY)
        {
            minX = math.min(aMinX, bMinX);
            minY = math.min(aMinY, bMinY);
            maxX = math.max(aMaxX, bMaxX);
            maxY = math.max(aMaxY, bMaxY);
        }

        /// <summary>
        /// 计算 Q16.16 AABB 周长 (SAH 代理)。2D 中 perimeter = 2*(w+h)。
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        static int Perimeter(int minX, int minY, int maxX, int maxY)
        {
            return 2 * ((maxX - minX) + (maxY - minY));
        }

        /// <summary>
        /// 计算将叶节点插入某子节点的 SAH 代价。
        /// <para>功能: InsertLeaf 中比较 child1 vs child2 代价, 选择最优路径。</para>
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        int ComputeChildCost(int child, int leafMinX, int leafMinY, int leafMaxX, int leafMaxY, int inheritanceCost)
        {
            MergeAABB(out int mMinX, out int mMinY, out int mMaxX, out int mMaxY,
                      leafMinX, leafMinY, leafMaxX, leafMaxY,
                      Nodes[child].MinX, Nodes[child].MinY, Nodes[child].MaxX, Nodes[child].MaxY);

            if (Nodes[child].IsLeaf)
            {
                return Perimeter(mMinX, mMinY, mMaxX, mMaxY) + inheritanceCost;
            }
            else
            {
                int oldArea = Perimeter(Nodes[child].MinX, Nodes[child].MinY,
                                        Nodes[child].MaxX, Nodes[child].MaxY);
                int newArea = Perimeter(mMinX, mMinY, mMaxX, mMaxY);
                return (newArea - oldArea) + inheritanceCost;
            }
        }
    }
}
