// ═══════════════════════════════════════════════════════════════════════════════
// IslandGraph.cs
// 计划归属: impl-m03a — M03A Island Core (岛屿拓扑图操作)
// 计划文件: .cursor/plans/ecs_physics_full_v1_3c2cbe30.plan.md
// 对应文档: Docs/Modules/Module_03A_IslandCore.md §4 管线集成点
// 功能概述: 岛屿拓扑图核心算法:
//          - MergeAwakeIslands: 两趟 Merge Phase B — Pass1 预压缩路径, Pass2 合并链表+销毁 child
//          - SplitDirtyIslands: 限量 DFS Split — 按 BodyCount 降序, 检查连通性, 创建新 island
//          - 辅助: MergeBodyList, MergeContactList, MergeJointList (链表拼接)
//          全方法在 IslandSystem #03 中调用 (主线程, 非 Job 并行)。
//          行为参考: Box2DSharp/src~/Solver/Island.cs union-find + split 逻辑 (仅作行为对照)。
// ═══════════════════════════════════════════════════════════════════════════════

using System;
using System.Runtime.CompilerServices;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;

namespace CustomECS.Physics
{
    // ╔═══════════════════════════════════════════════════════════════════════╗
    // ║ IslandGraph — 岛屿拓扑图操作                                         ║
    // ║ 计划: impl-m03a — M03A 岛屿合并/分裂                               ║
    // ║ 文档: Docs/Modules/Module_03A_IslandCore.md                        ║
    // ║ 功能: MergeAwakeIslands + SplitDirtyIslands + 链表合并辅助          ║
    // ║ 调用: IslandSystem #03 (主线程, Complete 后调用)                    ║
    // ╚═══════════════════════════════════════════════════════════════════════╝

    /// <summary>
    /// 岛屿拓扑图操作集。提供 MergeAwakeIslands 和 SplitDirtyIslands 两个核心算法。
    /// <para>全部操作在 IslandSystem #03 主线程执行 (不可并行, 因修改全局拓扑)。</para>
    /// <para>行为参考: Box2DSharp Island.cs union-find + split (仅行为对照, 不复用代码)。</para>
    /// </summary>
    public static unsafe class IslandGraph
    {
        // ════════════════════════════════════════════════════════════════════
        //  Phase B: MergeAwakeIslands
        //  功能: 遍历 awake islands, 路径压缩找根后合并 child 的 body/contact/joint 链表到 root
        // ════════════════════════════════════════════════════════════════════

        /// <summary>
        /// 两阶段 Merge Phase B: 合并所有标记了 ParentIsland 的 awake island 到其根 island。
        /// <para>功能: Contact/Joint 创建时仅做 union-find 标记 (Phase A), 此处实际执行链表合并。</para>
        /// <para>算法 (两趟安全策略):
        ///   Pass 1 — 预压缩: 对所有有 ParentIsland 的 awake island 调用 FindRoot,
        ///            将 ParentIsland 直接指向根 (此时无节点被销毁, 遍历安全)。
        ///   Pass 2 — 合并销毁: 逆序遍历, 对 ParentIsland != NullIndex 的 island 读取已压缩的根,
        ///            执行链表拼接 + DestroyIsland(child)。由于 Pass 1 已扁平化所有链,
        ///            FindRoot 不再遍历中间节点, 避免读到已释放 slot。</para>
        /// <para>链表拼接会: (1) 将 root tail 的 next 指向 child head, (2) 遍历 child 所有节点更新 IslandId → rootId。</para>
        /// <para>调用时机: IslandSystem #03 Phase 1, 每帧一次。</para>
        /// </summary>
        /// <param name="store">IslandStore 引用</param>
        /// <param name="bodyCold">BodyColdData SideStoreBlock 指针</param>
        /// <param name="contactIslandPrevs">ContactStore IslandPrev SoA 数组 (null = ContactStore 未就绪, 跳过 contact 合并)</param>
        /// <param name="contactIslandNexts">ContactStore IslandNext SoA 数组</param>
        /// <param name="contactIslandIds">ContactStore IslandId SoA 数组</param>
        /// <param name="jointIslandPrevs">JointStore IslandPrev SoA 数组 (null = JointStore 未就绪, 跳过 joint 合并)</param>
        /// <param name="jointIslandNexts">JointStore IslandNext SoA 数组</param>
        /// <param name="jointIslandIds">JointStore IslandId SoA 数组</param>
        public static void MergeAwakeIslands(ref IslandStore store, SideStoreBlock* bodyCold,
            int* contactIslandPrevs, int* contactIslandNexts, int* contactIslandIds,
            int* jointIslandPrevs, int* jointIslandNexts, int* jointIslandIds)
        {
            Island* islands = store.GetIslandArray();

            // ═══ Pass 1: 预压缩所有 union-find 路径 ═══
            // 在任何 DestroyIsland 之前执行, 保证链上中间节点仍存活。
            // 压缩后每个非根节点的 ParentIsland 直接指向根 (链深度 = 1)。
            for (int i = 0; i < store.AwakeIslands.Length; i++)
            {
                int islandId = store.AwakeIslands[i].IslandId;
                if (islands[islandId].ParentIsland == IslandConstants.NullIndex)
                    continue;

                int rootId = store.FindRoot(islandId);
                // FindRoot 内部做路径分裂, 但不保证本节点直接指向根 (仅保证 current 到达根)。
                // 显式覆写: 令 islandId.ParentIsland = rootId (完全压缩)。
                if (rootId != islandId)
                    islands[islandId].ParentIsland = rootId;
                else
                    islands[islandId].ParentIsland = IslandConstants.NullIndex;
            }

            // ═══ Pass 2: 合并链表 + 销毁 child island ═══
            // 逆序遍历: swap-remove 不影响未处理元素。
            // 此时所有非根的 ParentIsland 直接 == rootId, 无需再遍历链。
            for (int i = store.AwakeIslands.Length - 1; i >= 0; i--)
            {
                int islandId = store.AwakeIslands[i].IslandId;
                ref Island island = ref islands[islandId];

                if (island.ParentIsland == IslandConstants.NullIndex)
                    continue;

                // ParentIsland 已在 Pass 1 被压缩为直接根
                int rootId = island.ParentIsland;
                ref Island root = ref islands[rootId];

                MergeBodyList(ref root, ref island, bodyCold, rootId);
                MergeContactList(ref root, ref island, rootId,
                    contactIslandPrevs, contactIslandNexts, contactIslandIds);
                MergeJointList(ref root, ref island, rootId,
                    jointIslandPrevs, jointIslandNexts, jointIslandIds);

                island.ParentIsland = IslandConstants.NullIndex;
                island.BodyCount = 0;
                island.ContactCount = 0;
                island.JointCount = 0;
                island.HeadBody = IslandConstants.NullIndex;
                island.TailBody = IslandConstants.NullIndex;
                island.HeadContact = IslandConstants.NullIndex;
                island.TailContact = IslandConstants.NullIndex;
                island.HeadJoint = IslandConstants.NullIndex;
                island.TailJoint = IslandConstants.NullIndex;

                store.DestroyIsland(islandId);
            }
        }

        /// <summary>
        /// 合并 child island 的 body 链表到 root island 尾部。更新每个 body 的 IslandId 指向 root。
        /// <para>功能: MergeAwakeIslands 内部 — 链表拼接 O(1) + body IslandId 更新 O(n)。</para>
        /// </summary>
        private static void MergeBodyList(ref Island root, ref Island child,
            SideStoreBlock* bodyCold, int rootId)
        {
            if (child.HeadBody == IslandConstants.NullIndex) return;

            int* islandIds = (int*)bodyCold->GetArrayRaw(BodyColdFields.IslandId);
            int* prevs = (int*)bodyCold->GetArrayRaw(BodyColdFields.IslandPrev);
            int* nexts = (int*)bodyCold->GetArrayRaw(BodyColdFields.IslandNext);

            int current = child.HeadBody;
            while (current != IslandConstants.NullIndex)
            {
                islandIds[current] = rootId;
                current = nexts[current];
            }

            if (root.TailBody != IslandConstants.NullIndex)
            {
                nexts[root.TailBody] = child.HeadBody;
                prevs[child.HeadBody] = root.TailBody;
            }
            else
            {
                root.HeadBody = child.HeadBody;
            }
            root.TailBody = child.TailBody;
            root.BodyCount += child.BodyCount;
        }

        /// <summary>
        /// 合并 child island 的 contact 链表到 root island 尾部。
        /// <para>功能: MergeAwakeIslands 内部 — 完整链表拼接:
        /// (1) 遍历 child 的所有 contact 节点, 将 IslandId 更新为 rootId;
        /// (2) 将 root.TailContact.next 指向 child.HeadContact;
        /// (3) 将 child.HeadContact.prev 指向 root.TailContact;
        /// (4) 更新 root.TailContact = child.TailContact。</para>
        /// <para>若 contactIslandPrevs == null (ContactStore 未就绪), 跳过整个合并。</para>
        /// </summary>
        private static void MergeContactList(ref Island root, ref Island child, int rootId,
            int* islandPrevs, int* islandNexts, int* islandIds)
        {
            if (child.HeadContact == IslandConstants.NullIndex) return;
            if (islandIds == null) return;

            int current = child.HeadContact;
            while (current != IslandConstants.NullIndex)
            {
                islandIds[current] = rootId;
                current = islandNexts[current];
            }

            if (root.TailContact != IslandConstants.NullIndex)
            {
                islandNexts[root.TailContact] = child.HeadContact;
                islandPrevs[child.HeadContact] = root.TailContact;
            }
            else
            {
                root.HeadContact = child.HeadContact;
            }
            root.TailContact = child.TailContact;
            root.ContactCount += child.ContactCount;
        }

        /// <summary>
        /// 合并 child island 的 joint 链表到 root island 尾部。
        /// <para>功能: MergeAwakeIslands 内部 — 完整链表拼接:
        /// (1) 遍历 child 的所有 joint 节点, 将 IslandId 更新为 rootId;
        /// (2) 将 root.TailJoint.next 指向 child.HeadJoint;
        /// (3) 将 child.HeadJoint.prev 指向 root.TailJoint;
        /// (4) 更新 root.TailJoint = child.TailJoint。</para>
        /// <para>若 jointIslandPrevs == null (JointStore 未就绪), 跳过整个合并。</para>
        /// </summary>
        private static void MergeJointList(ref Island root, ref Island child, int rootId,
            int* islandPrevs, int* islandNexts, int* islandIds)
        {
            if (child.HeadJoint == IslandConstants.NullIndex) return;
            if (islandIds == null) return;

            int current = child.HeadJoint;
            while (current != IslandConstants.NullIndex)
            {
                islandIds[current] = rootId;
                current = islandNexts[current];
            }

            if (root.TailJoint != IslandConstants.NullIndex)
            {
                islandNexts[root.TailJoint] = child.HeadJoint;
                islandPrevs[child.HeadJoint] = root.TailJoint;
            }
            else
            {
                root.HeadJoint = child.HeadJoint;
            }
            root.TailJoint = child.TailJoint;
            root.JointCount += child.JointCount;
        }

        // ════════════════════════════════════════════════════════════════════
        //  Phase 2: SplitDirtyIslands
        //  功能: DFS 检查 dirty island 连通性, 分裂为多个新 island
        // ════════════════════════════════════════════════════════════════════

        /// <summary>
        /// 处理 DirtyIslandIds: 过滤无效条目, 按 BodyCount 降序, 限量 DFS 分裂。
        /// <para>功能: Contact/Joint 销毁后 island 可能不再连通, 此处检测并分裂。</para>
        /// <para>算法: 对每个 dirty island 执行 DFS 标记连通分量, 非首分量创建新 island 并重新链接。</para>
        /// <para>限流: 每帧最多处理 MaxSplitsPerStep (4) 个 dirty island, 按 BodyCount 降序优先拆大岛。</para>
        /// <para>安全保证: 若 edgeCtx 没有任何有效边指针, DFS 无法判断连通性,
        /// 整个 Split 阶段跳过 (dirty ids 保留到下帧), 绝不产生错误分裂。</para>
        /// <para>瞬态缓冲: dfsStack 由 IslandStore 持久持有 (帧间复用, Clear 不 Free),
        /// 每次 SplitSingleIsland 内部 Clear 后复用。</para>
        /// <para>调用时机: IslandSystem #03 Phase 2, MergeAwakeIslands 之后。</para>
        /// </summary>
        /// <param name="store">IslandStore 引用</param>
        /// <param name="bodyCold">BodyColdData SideStoreBlock 指针</param>
        /// <param name="edgeCtx">约束边上下文 (Contact/Joint 的 edge SoA 指针集合)</param>
        /// <param name="dfsStack">DFS 显式栈 (IslandStore.DfsStack, 持久化帧间复用)</param>
        public static void SplitDirtyIslands(ref IslandStore store, SideStoreBlock* bodyCold,
            in IslandEdgeContext edgeCtx, NativeList<int> dfsStack)
        {
            if (store.DirtyIslandIds.Length == 0) return;

            if (!edgeCtx.HasAnyEdges)
                return;

            // ⚠️ 不持有 Island* 跨越 SplitSingleIsland 调用。
            // SplitSingleIsland 内部调用 AllocateIsland 可能触发扩容, 使旧指针失效。
            // Filter/Sort 在 split 前完成 (无扩容), 可安全使用临时指针。
            {
                Island* islands = store.GetIslandArray();
                FilterInvalidDirtyIds(ref store, islands);
                if (store.DirtyIslandIds.Length == 0) return;
                SortDirtyByBodyCountDesc(ref store, islands);
            }

            int processCount = Math.Min(store.DirtyIslandIds.Length, IslandConstants.MaxSplitsPerStep);

            for (int i = 0; i < processCount; i++)
            {
                int dirtyIslandId = store.DirtyIslandIds[i];

                // 每次循环重新获取 ref (上一次 SplitSingleIsland 可能触发扩容)
                ref Island dirtyIsland = ref store.GetIslandRef(dirtyIslandId);

                if (dirtyIsland.ConstraintRemoveCount <= 0) continue;
                if (dirtyIsland.BodyCount <= 1)
                {
                    dirtyIsland.ConstraintRemoveCount = 0;
                    continue;
                }

                SplitSingleIsland(ref store, dirtyIslandId, bodyCold, in edgeCtx, dfsStack);

                // SplitSingleIsland 可能触发扩容, 重新获取 ref 再清除计数
                store.GetIslandRef(dirtyIslandId).ConstraintRemoveCount = 0;
            }

            if (processCount >= store.DirtyIslandIds.Length)
            {
                store.DirtyIslandIds.Clear();
            }
            else
            {
                store.DirtyIslandIds.RemoveRange(0, processCount);
            }
        }

        /// <summary>
        /// 过滤已失效的 dirty island ID (被 Merge 销毁或 ConstraintRemoveCount 已清零)。
        /// <para>功能: SplitDirtyIslands 预处理 — 去除无效条目避免空转。</para>
        /// </summary>
        private static void FilterInvalidDirtyIds(ref IslandStore store, Island* islands)
        {
            for (int i = store.DirtyIslandIds.Length - 1; i >= 0; i--)
            {
                int id = store.DirtyIslandIds[i];
                if ((uint)id >= (uint)store.Block.Capacity || islands[id].ConstraintRemoveCount <= 0)
                {
                    store.DirtyIslandIds.RemoveAtSwapBack(i);
                }
            }
        }

        /// <summary>
        /// 按 BodyCount 降序排序 DirtyIslandIds (优先拆大岛, 收益最大化)。
        /// <para>功能: 限流策略 — MaxSplitsPerStep 有限名额下优先处理包含最多 body 的 island。</para>
        /// </summary>
        private static void SortDirtyByBodyCountDesc(ref IslandStore store, Island* islands)
        {
            var list = store.DirtyIslandIds;
            int count = list.Length;
            for (int i = 0; i < count - 1; i++)
            {
                for (int j = i + 1; j < count; j++)
                {
                    if (islands[list[i]].BodyCount < islands[list[j]].BodyCount)
                    {
                        int tmp = list[i];
                        list[i] = list[j];
                        list[j] = tmp;
                    }
                }
            }
        }

        /// <summary>
        /// 对单个 dirty island 执行完整 DFS 连通分量分裂 (支持多分量 + contact/joint 迁移)。
        /// <para>算法:
        /// Phase A: 快照 — 收集 island 内所有 body ID 到临时列表 (后续链表修改不影响迭代);
        /// Phase B: 首分量 DFS — 从 HeadBody 出发, 经 contact/joint 边 DFS 标记可达 body (IsMarked=1, 留在 src);
        /// Phase C: 多分量发现+迁移 — 遍历快照, 对每个未标记 body:
        ///          allocate new island → DFS 标记+立即 UnlinkBody/LinkBody 迁移到新 island;
        ///          每个不连通分量各得独立 island;
        /// Phase D: Contact 迁移 — 遍历 src island 的 contact 链表, 按 bodyA 归属 Unlink→Link 到正确 island;
        /// Phase E: Joint 迁移 — 同理;
        /// Phase F: 清除 IsMarked。</para>
        /// <para>DFS 使用显式栈 (NativeList), 避免递归栈溢出。
        /// DFS 边遍历不受 UnlinkBody/LinkBody 影响 (它们只改 IslandPrev/Next/Id, 不改 HeadContactKey/EdgeBody 等)。</para>
        /// <para>DFS 边遍历 (contact 与 joint 采用完全对称的双边编码):
        /// - contact 边: BodyColdData.HeadContactKey → contactKey (contactId&lt;&lt;1|edgeIndex) →
        ///   edgeCtx.ContactEdgeBodyIds[contactId*2 + (1-edgeIndex)] 得到对端 body,
        ///   edgeCtx.ContactEdgeNextKeys[contactId*2 + edgeIndex] 得到同 body 的下一条 contact 边。
        /// - joint 边: BodyColdData.HeadJointKey → jointKey (jointId&lt;&lt;1|edgeIndex) →
        ///   edgeCtx.JointEdgeBodyIds[jointId*2 + (1-edgeIndex)] 得到对端 body,
        ///   edgeCtx.JointEdgeNextKeys[jointId*2 + edgeIndex] 得到同 body 的下一条 joint 边。</para>
        /// </summary>
        /// <param name="store">IslandStore 引用</param>
        /// <param name="islandId">要分裂的 island ID</param>
        /// <param name="bodyCold">BodyColdData SideStoreBlock 指针</param>
        /// <param name="edgeCtx">约束边上下文 (已验证 HasAnyEdges==true)</param>
        /// <param name="dfsStack">DFS 显式栈 (由调用者管理, 此处 Clear+复用)</param>
        private static void SplitSingleIsland(ref IslandStore store, int islandId,
            SideStoreBlock* bodyCold, in IslandEdgeContext edgeCtx, NativeList<int> dfsStack)
        {
            // ⚠️ 不持有 Island* / ref Island 跨越 AllocateIsland 调用。
            // AllocateIsland 可能触发 Block.EnsureCapacity (2x 扩容), 使所有旧指针失效。
            // 每次需要访问 island 数据时通过 store.GetIslandRef(id) 重新获取。

            int* bodyIslandIds = (int*)bodyCold->GetArrayRaw(BodyColdFields.IslandId);
            int* bodyNexts = (int*)bodyCold->GetArrayRaw(BodyColdFields.IslandNext);
            byte* bodyFlags = (byte*)bodyCold->GetArrayRaw(BodyColdFields.Flags);
            int* headContactKeys = (int*)bodyCold->GetArrayRaw(BodyColdFields.HeadContactKey);
            int* headJointKeys = (int*)bodyCold->GetArrayRaw(BodyColdFields.HeadJointKey);

            // ═══ Phase A: 快照所有 body ID (后续 Unlink/Link 修改链表不影响迭代) ═══
            // 使用 IslandStore.SplitBodyBuffer (持久化帧间复用, Clear 不 Free)
            var bodySnapshot = store.SplitBodyBuffer;
            bodySnapshot.Clear();
            int body = store.GetIslandRef(islandId).HeadBody;
            while (body != IslandConstants.NullIndex)
            {
                bodySnapshot.Add(body);
                body = bodyNexts[body];
            }

            for (int i = 0; i < bodySnapshot.Length; i++)
                bodyFlags[bodySnapshot[i]] &= unchecked((byte)~(byte)BodyColdFlags.IsMarked);

            // ═══ Phase B: 首分量 DFS (从 HeadBody, 仅标记 IsMarked, 留在 src island) ═══
            int headBody = store.GetIslandRef(islandId).HeadBody;
            DfsMarkOnly(headBody, bodyFlags, headContactKeys, headJointKeys,
                bodyIslandIds, islandId, in edgeCtx, dfsStack);

            // ═══ Phase C: 多分量发现 + body 迁移 ═══
            // 对每个未标记 body: 它不在首分量 → 新建 island, DFS 发现整个分量并逐 body 迁移。
            // DFS 内同时标记 IsMarked 并 Unlink/Link, 保证外层循环不会重复处理。
            bool anySplit = false;
            for (int i = 0; i < bodySnapshot.Length; i++)
            {
                int b = bodySnapshot[i];
                if ((bodyFlags[b] & (byte)BodyColdFlags.IsMarked) != 0)
                    continue;

                anySplit = true;
                int newIslandId = store.AllocateIsland();

                // DFS: 标记 + 迁移 body 到 newIslandId
                dfsStack.Clear();
                dfsStack.Add(b);
                bodyFlags[b] |= (byte)BodyColdFlags.IsMarked;

                while (dfsStack.Length > 0)
                {
                    int current = dfsStack[dfsStack.Length - 1];
                    dfsStack.RemoveAtSwapBack(dfsStack.Length - 1);

                    store.UnlinkBody(islandId, current, bodyCold);
                    store.LinkBody(newIslandId, current, bodyCold);

                    if (edgeCtx.ContactEdgeBodyIds != null)
                    {
                        int contactKey = headContactKeys[current];
                        while (contactKey != IslandConstants.NullIndex)
                        {
                            int contactId = contactKey >> 1;
                            int edgeIndex = contactKey & 1;
                            int otherBody = edgeCtx.ContactEdgeBodyIds[contactId * 2 + (1 - edgeIndex)];

                            if (otherBody != IslandConstants.NullIndex &&
                                bodyIslandIds[otherBody] == islandId &&
                                (bodyFlags[otherBody] & (byte)BodyColdFlags.IsMarked) == 0)
                            {
                                bodyFlags[otherBody] |= (byte)BodyColdFlags.IsMarked;
                                dfsStack.Add(otherBody);
                            }

                            contactKey = edgeCtx.ContactEdgeNextKeys[contactId * 2 + edgeIndex];
                        }
                    }

                    if (edgeCtx.JointEdgeBodyIds != null)
                    {
                        int jointKey = headJointKeys[current];
                        while (jointKey != IslandConstants.NullIndex)
                        {
                            int jointId = jointKey >> 1;
                            int edgeIndex = jointKey & 1;
                            int otherBody = edgeCtx.JointEdgeBodyIds[jointId * 2 + (1 - edgeIndex)];

                            if (otherBody != IslandConstants.NullIndex &&
                                bodyIslandIds[otherBody] == islandId &&
                                (bodyFlags[otherBody] & (byte)BodyColdFlags.IsMarked) == 0)
                            {
                                bodyFlags[otherBody] |= (byte)BodyColdFlags.IsMarked;
                                dfsStack.Add(otherBody);
                            }

                            jointKey = edgeCtx.JointEdgeNextKeys[jointId * 2 + edgeIndex];
                        }
                    }
                }
            }

            if (!anySplit)
            {
                ClearIsMarkedSnapshot(bodySnapshot, bodyFlags);
                return;
            }

            // ═══ Phase D: Contact 迁移 ═══
            // 重新获取 srcIsland (Phase C 的 AllocateIsland 可能触发扩容, 旧指针已失效)
            // 遍历 src island 的 contact 链表, 检查 bodyA 的 IslandId:
            // - 若仍等于 srcIslandId → 留在 src;
            // - 若已变更 (body 被迁移) → Unlink 从 src, Link 到 body 所在 island。
            if (edgeCtx.HasContactIslandList &&
                store.GetIslandRef(islandId).HeadContact != IslandConstants.NullIndex)
            {
                ReassignContacts(ref store, islandId, bodyIslandIds, in edgeCtx);
            }

            // ═══ Phase E: Joint 迁移 ═══
            if (edgeCtx.HasJointIslandList &&
                store.GetIslandRef(islandId).HeadJoint != IslandConstants.NullIndex)
            {
                ReassignJoints(ref store, islandId, bodyIslandIds, in edgeCtx);
            }

            // ═══ Phase F: 清除 IsMarked ═══
            ClearIsMarkedSnapshot(bodySnapshot, bodyFlags);
        }

        /// <summary>
        /// DFS 仅标记从 startBody 可达的、属于同一 island 的 body (设置 IsMarked), 不执行迁移。
        /// <para>功能: SplitSingleIsland Phase B — 标记首分量 (留在 src island)。</para>
        /// <para>过滤规则: 仅跟随 bodyIslandIds[otherBody] == islandId 的邻居。
        /// static body (IslandId == NullIndex) 和其他 island 的 body 不参与连通性。</para>
        /// </summary>
        private static void DfsMarkOnly(int startBody, byte* bodyFlags,
            int* headContactKeys, int* headJointKeys, int* bodyIslandIds, int islandId,
            in IslandEdgeContext edgeCtx, NativeList<int> dfsStack)
        {
            dfsStack.Clear();
            dfsStack.Add(startBody);
            bodyFlags[startBody] |= (byte)BodyColdFlags.IsMarked;

            while (dfsStack.Length > 0)
            {
                int current = dfsStack[dfsStack.Length - 1];
                dfsStack.RemoveAtSwapBack(dfsStack.Length - 1);

                if (edgeCtx.ContactEdgeBodyIds != null)
                {
                    int contactKey = headContactKeys[current];
                    while (contactKey != IslandConstants.NullIndex)
                    {
                        int contactId = contactKey >> 1;
                        int edgeIndex = contactKey & 1;
                        int otherBody = edgeCtx.ContactEdgeBodyIds[contactId * 2 + (1 - edgeIndex)];

                        if (otherBody != IslandConstants.NullIndex &&
                            bodyIslandIds[otherBody] == islandId &&
                            (bodyFlags[otherBody] & (byte)BodyColdFlags.IsMarked) == 0)
                        {
                            bodyFlags[otherBody] |= (byte)BodyColdFlags.IsMarked;
                            dfsStack.Add(otherBody);
                        }

                        contactKey = edgeCtx.ContactEdgeNextKeys[contactId * 2 + edgeIndex];
                    }
                }

                if (edgeCtx.JointEdgeBodyIds != null)
                {
                    int jointKey = headJointKeys[current];
                    while (jointKey != IslandConstants.NullIndex)
                    {
                        int jointId = jointKey >> 1;
                        int edgeIndex = jointKey & 1;
                        int otherBody = edgeCtx.JointEdgeBodyIds[jointId * 2 + (1 - edgeIndex)];

                        if (otherBody != IslandConstants.NullIndex &&
                            bodyIslandIds[otherBody] == islandId &&
                            (bodyFlags[otherBody] & (byte)BodyColdFlags.IsMarked) == 0)
                        {
                            bodyFlags[otherBody] |= (byte)BodyColdFlags.IsMarked;
                            dfsStack.Add(otherBody);
                        }

                        jointKey = edgeCtx.JointEdgeNextKeys[jointId * 2 + edgeIndex];
                    }
                }
            }
        }

        /// <summary>
        /// 迁移 contact: 遍历 srcIsland 的 contact 链表, 按动态端 body 归属决定目标 island。
        /// <para>功能: SplitSingleIsland Phase D — 保证 contact 与 body 归属一致。</para>
        /// <para>逻辑: 对每个 contact, 读两端 body (EdgeBodies[contact*2+0/1]),
        /// 选择动态端 (IslandId != NullIndex) 且已被迁移 (IslandId != srcIslandId) 的端作为目标。
        /// 若 bodyA 是 static (IslandId == NullIndex) 则回退检查 bodyB, 避免 static contact 留在错误 island。</para>
        /// </summary>
        private static void ReassignContacts(ref IslandStore store, int srcIslandId,
            int* bodyIslandIds, in IslandEdgeContext edgeCtx)
        {
            Island* islands = store.GetIslandArray();
            int contact = islands[srcIslandId].HeadContact;

            while (contact != IslandConstants.NullIndex)
            {
                int nextContact = edgeCtx.ContactIslandNexts[contact];

                int bodyA = edgeCtx.ContactEdgeBodyIds[contact * 2 + 0];
                int bodyB = edgeCtx.ContactEdgeBodyIds[contact * 2 + 1];

                // 确定目标 island: 优先选择已迁移到新 island 的动态端
                int islandA = (bodyA != IslandConstants.NullIndex) ? bodyIslandIds[bodyA] : IslandConstants.NullIndex;
                int islandB = (bodyB != IslandConstants.NullIndex) ? bodyIslandIds[bodyB] : IslandConstants.NullIndex;

                int targetIsland;
                if (islandA != IslandConstants.NullIndex && islandA != srcIslandId)
                    targetIsland = islandA;
                else if (islandB != IslandConstants.NullIndex && islandB != srcIslandId)
                    targetIsland = islandB;
                else
                    targetIsland = srcIslandId;

                if (targetIsland != srcIslandId)
                {
                    store.UnlinkContact(srcIslandId, contact,
                        edgeCtx.ContactIslandPrevs, edgeCtx.ContactIslandNexts, edgeCtx.ContactIslandIds);
                    store.LinkContact(targetIsland, contact,
                        edgeCtx.ContactIslandPrevs, edgeCtx.ContactIslandNexts, edgeCtx.ContactIslandIds);
                }

                contact = nextContact;
            }
        }

        /// <summary>
        /// 迁移 joint: 遍历 srcIsland 的 joint 链表, 按动态端 body 归属决定目标 island。
        /// <para>功能: SplitSingleIsland Phase E — 保证 joint 与 body 归属一致。</para>
        /// <para>逻辑: 对每个 joint, 读两端 body (JointEdgeBodyIds[joint*2+0/1]),
        /// 选择动态端 (IslandId != NullIndex) 且已被迁移 (IslandId != srcIslandId) 的端作为目标。
        /// 若某端为 static/kinematic (IslandId == NullIndex) 则回退检查另一端。</para>
        /// <para>JointStore 双边布局约定 (与 Contact 完全对称):
        /// JointEdgeBodyIds[jointId*2+0]=bodyA, [jointId*2+1]=bodyB;
        /// island 链表按 jointId 索引 (HeadJoint/TailJoint/IslandPrevs/IslandNexts/IslandIds)。
        /// impl-m05 JointStore 实现必须遵守此编码。</para>
        /// </summary>
        private static void ReassignJoints(ref IslandStore store, int srcIslandId,
            int* bodyIslandIds, in IslandEdgeContext edgeCtx)
        {
            Island* islands = store.GetIslandArray();
            int joint = islands[srcIslandId].HeadJoint;

            while (joint != IslandConstants.NullIndex)
            {
                int nextJoint = edgeCtx.JointIslandNexts[joint];

                // 读取两端 body (布局: [jointId*2+0]=bodyA, [jointId*2+1]=bodyB)
                int bodyA = edgeCtx.JointEdgeBodyIds[joint * 2 + 0];
                int bodyB = edgeCtx.JointEdgeBodyIds[joint * 2 + 1];

                int islandA = (bodyA != IslandConstants.NullIndex) ? bodyIslandIds[bodyA] : IslandConstants.NullIndex;
                int islandB = (bodyB != IslandConstants.NullIndex) ? bodyIslandIds[bodyB] : IslandConstants.NullIndex;

                int targetIsland;
                if (islandA != IslandConstants.NullIndex && islandA != srcIslandId)
                    targetIsland = islandA;
                else if (islandB != IslandConstants.NullIndex && islandB != srcIslandId)
                    targetIsland = islandB;
                else
                    targetIsland = srcIslandId;

                if (targetIsland != srcIslandId)
                {
                    store.UnlinkJoint(srcIslandId, joint,
                        edgeCtx.JointIslandPrevs, edgeCtx.JointIslandNexts, edgeCtx.JointIslandIds);
                    store.LinkJoint(targetIsland, joint,
                        edgeCtx.JointIslandPrevs, edgeCtx.JointIslandNexts, edgeCtx.JointIslandIds);
                }

                joint = nextJoint;
            }
        }

        /// <summary>
        /// 清除快照中所有 body 的 IsMarked 标记。
        /// <para>功能: SplitSingleIsland 收尾 — DFS 使用 IsMarked 作临时标记, 完成后必须清除。</para>
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static void ClearIsMarkedSnapshot(NativeList<int> bodySnapshot, byte* bodyFlags)
        {
            for (int i = 0; i < bodySnapshot.Length; i++)
                bodyFlags[bodySnapshot[i]] &= unchecked((byte)~(byte)BodyColdFlags.IsMarked);
        }
    }

    // ╔═══════════════════════════════════════════════════════════════════════╗
    // ║ IslandEdgeContext — DFS Split 完整上下文                              ║
    // ║ 计划: impl-m03a — M03A DFS Split 所需的全部 SoA 指针                ║
    // ║ 文档: Docs/Modules/Module_03A_IslandCore.md §DFS connected components║
    // ║ 功能: 封装 DFS 边遍历 + contact/joint island 链表迁移所需的全部指针  ║
    // ╚═══════════════════════════════════════════════════════════════════════╝

    /// <summary>
    /// DFS Split 完整上下文。封装边遍历 + contact/joint island 链表迁移所需的全部 SoA 指针。
    /// <para>分为两组:
    /// (A) 边遍历指针 — DFS 确定连通分量时使用;
    /// (B) Island 链表指针 — 迁移 contact/joint 到新 island 时使用 (与 IslandStore.Link/UnlinkContact/Joint 配合)。</para>
    /// <para>═══ 统一双边模型 (Contact 与 Joint 完全对称) ═══</para>
    /// <para>per-contact 和 per-joint 均采用相同的双边 (dual-edge) 编码:
    ///   constraintKey = constraintId * 2 + edgeIndex (edgeIndex: 0=bodyA side, 1=bodyB side)。
    ///   EdgeBodyIds[constraintId*2+0] = bodyA, EdgeBodyIds[constraintId*2+1] = bodyB。
    ///   DFS 从 body 的 per-body 链表获得 constraintKey, 解码:
    ///     constraintId = key >> 1; edgeIndex = key &amp; 1;
    ///     otherBody = EdgeBodyIds[constraintId * 2 + (1 - edgeIndex)];
    ///     nextKey = EdgeNextKeys[constraintId * 2 + edgeIndex];
    ///   迁移时按 constraintId 索引 island 链表:
    ///     bodyA = EdgeBodyIds[id*2+0]; bodyB = EdgeBodyIds[id*2+1]。</para>
    /// <para>指针为 null 时表示对应 Store 未就绪:
    /// - 边指针全 null (HasAnyEdges==false) → SplitDirtyIslands 整体跳过;
    /// - island 链表指针 null → 跳过该类型约束的迁移 (此时 island 的 HeadContact/HeadJoint 应为 NullIndex)。</para>
    /// </summary>
    public unsafe struct IslandEdgeContext
    {
        // ── (A) 边遍历指针 (DFS 确定连通分量) ──
        // Contact 和 Joint 采用完全对称的双边编码:
        //   key = id * 2 + edgeIndex
        //   EdgeBodyIds[id*2+0] = bodyA, EdgeBodyIds[id*2+1] = bodyB
        //   DFS: otherBody = EdgeBodyIds[id*2 + (1-edgeIndex)]
        //   NextKeys[id*2+edgeIndex] = 同 body 的下一条边 key

        /// <summary>Contact 两端 body EntityIndex [contactId*2+edgeIndex]。
        /// <para>[contactId*2+0]=bodyA, [contactId*2+1]=bodyB。
        /// DFS otherBody: ContactEdgeBodyIds[contactId*2 + (1-edgeIndex)]</para></summary>
        public int* ContactEdgeBodyIds;

        /// <summary>Contact per-body 链表下一条边 key [contactId*2+edgeIndex]。
        /// <para>DFS 前进: nextKey = ContactEdgeNextKeys[contactId*2 + edgeIndex]</para></summary>
        public int* ContactEdgeNextKeys;

        /// <summary>Joint 两端 body EntityIndex [jointId*2+edgeIndex]。
        /// <para>[jointId*2+0]=bodyA, [jointId*2+1]=bodyB。
        /// DFS otherBody: JointEdgeBodyIds[jointId*2 + (1-edgeIndex)]。
        /// 迁移时: bodyA = [jointId*2+0], bodyB = [jointId*2+1]。</para></summary>
        public int* JointEdgeBodyIds;

        /// <summary>Joint per-body 链表下一条边 key [jointId*2+edgeIndex]。
        /// <para>DFS 前进: nextKey = JointEdgeNextKeys[jointId*2 + edgeIndex]</para></summary>
        public int* JointEdgeNextKeys;

        // ── (B) Island 链表指针 (迁移 contact/joint 到新 island) ──
        // Island 链表按 constraintId (非 key) 索引:
        //   IslandPrevs[constraintId], IslandNexts[constraintId], IslandIds[constraintId]

        /// <summary>ContactStore 的 IslandPrev SoA [contactId]。
        /// <para>与 IslandStore.UnlinkContact/LinkContact 配合使用。</para></summary>
        public int* ContactIslandPrevs;

        /// <summary>ContactStore 的 IslandNext SoA [contactId]。</summary>
        public int* ContactIslandNexts;

        /// <summary>ContactStore 的 IslandId SoA [contactId]。</summary>
        public int* ContactIslandIds;

        /// <summary>JointStore 的 IslandPrev SoA [jointId]。
        /// <para>与 IslandStore.UnlinkJoint/LinkJoint 配合使用。</para></summary>
        public int* JointIslandPrevs;

        /// <summary>JointStore 的 IslandNext SoA [jointId]。</summary>
        public int* JointIslandNexts;

        /// <summary>JointStore 的 IslandId SoA [jointId]。</summary>
        public int* JointIslandIds;

        /// <summary>
        /// 是否有任何有效的边遍历指针。为 false 时 DFS 无法确定连通性, Split 必须跳过。
        /// </summary>
        public bool HasAnyEdges
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => ContactEdgeBodyIds != null || JointEdgeBodyIds != null;
        }

        /// <summary>ContactStore island 链表指针是否可用 (用于迁移判断)。</summary>
        public bool HasContactIslandList
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => ContactIslandIds != null;
        }

        /// <summary>JointStore island 链表指针是否可用 (用于迁移判断)。</summary>
        public bool HasJointIslandList
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => JointIslandIds != null;
        }

        /// <summary>创建全 null 的空上下文 (Store 未就绪时使用)。</summary>
        public static IslandEdgeContext Null => default;
    }
}
