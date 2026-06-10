// ═══════════════════════════════════════════════════════════════════════════════
// IslandSystem.cs
// 计划归属: impl-m03a — M03A Island Core (管线 #03 岛屿拓扑维护系统)
// 计划文件: .cursor/plans/ecs_physics_full_v1_3c2cbe30.plan.md
// 对应文档: Docs/Modules/Module_03A_IslandCore.md §4 管线集成点
// 功能概述: 物理管线第 3 步 — 岛屿拓扑维护。
//          Phase 1: MergeAwakeIslands — 合并 union-find 标记的 island
//          Phase 2: SplitDirtyIslands — 限量 DFS 分裂不再连通的 island
//          在 NarrowPhase (#02) 之后、GatherSystem (#04) 之前执行。
//          确保 GatherSystem 看到的 AwakeIslands 是稳定的连通分量。
//          Joint 边/岛数据来自 JointStore.GlobalJointBlock (M05 扁平 jointId)。
//          主线程执行 (拓扑修改不可并行), 但每帧操作量有限 (Merge O(合并数) + Split 限量 4)。
// ═══════════════════════════════════════════════════════════════════════════════

using Unity.Collections;

namespace CustomECS.Physics
{
    // ╔═══════════════════════════════════════════════════════════════════════╗
    // ║ IslandSystem — #03 岛屿拓扑维护系统                                  ║
    // ║ 计划: impl-m03a — M03A 管线第 3 步                                  ║
    // ║ 文档: Docs/Modules/Module_03A_IslandCore.md §4                     ║
    // ║ 功能: MergeAwakeIslands (Phase 1) + SplitDirtyIslands (Phase 2)    ║
    // ║ 位置: 14 步管线 #03 (NarrowPhase 后, Gather 前)                    ║
    // ╚═══════════════════════════════════════════════════════════════════════╝

    /// <summary>
    /// 物理管线第 3 步: 岛屿拓扑维护。
    /// <para>Phase 1: MergeAwakeIslands — 实际合并 union-find 标记的 island 链表。</para>
    /// <para>Phase 2: SplitDirtyIslands — DFS 检查 dirty island 连通性, 限量分裂。</para>
    /// <para>执行后 AwakeIslands 列表是稳定的, GatherSystem (#04) 可安全遍历。</para>
    /// <para>Contact 与 Joint 岛图 SoA 分别来自 ContactStore 与 JointStore.GlobalJointBlock (M05)。</para>
    /// <para>主线程执行 (全局拓扑修改不可并行); 性能开销:
    /// Merge 正比于合并次数 (通常 &lt;10/帧), Split 每帧最多 4 个 DFS。</para>
    /// </summary>
    public static unsafe class IslandSystem
    {
        /// <summary>
        /// 执行 #03 岛屿拓扑维护: Merge + Split。
        /// <para>功能: 确保 AwakeIslands 在 Gather 前是稳定的连通分量集合。</para>
        /// <para>管线位置: PhysicsSystemGroup.StepPipeline 中 #02 NarrowPhase 之后调用。</para>
        /// </summary>
        /// <param name="world">PhysicsWorld 引用 (访问 IslandStore + BodyCold + ContactStore + JointStore)</param>
        public static void Execute(ref PhysicsWorld world)
        {
            ref IslandStore islandStore = ref world.IslandStore;
            SideStoreBlock* bodyCold = GetBodyColdPtr(ref world);

            // 提取 ContactStore / JointStore 的 island 链表 SoA 指针。
            // Contact: ContactFields 列 (M03A)。
            // Joint: JointGlobalFields 列 — 扁平 jointId, 与 IslandGraph / BodyCold HeadJointKey 约定一致。
            ExtractContactIslandPointers(ref world,
                out int* contactPrevs, out int* contactNexts, out int* contactIds);
            ExtractJointIslandPointers(ref world,
                out int* jointPrevs, out int* jointNexts, out int* jointIds);

            // Phase 1: 合并 union-find 标记的 awake islands
            IslandGraph.MergeAwakeIslands(ref islandStore, bodyCold,
                contactPrevs, contactNexts, contactIds,
                jointPrevs, jointNexts, jointIds);

            // Phase 2: 分裂 dirty islands (限量 DFS)
            // 构建 edge context: Contact 指针来自 ContactStore SoA (已完整接入, HasAnyEdges=true)。
            // 运行时行为:
            // - DirtyIslandIds 为空 → SplitDirtyIslands 第一行 return (正常: 无约束移除 = 无需分裂)
            // - DirtyIslandIds 非空 → DFS 通过 HeadContactKey+EdgeBodies 遍历 contact 边确定连通性
            // - BodyCold.HeadContactKey 对无 contact 的 body 为 NullIndex → DFS 跳过 contact 遍历
            ExtractEdgeContext(ref world, out IslandEdgeContext edgeCtx);

            // 使用 IslandStore 持久化的 DfsStack (帧间复用, Reset 不 Free)
            IslandGraph.SplitDirtyIslands(ref islandStore, bodyCold, in edgeCtx, islandStore.DfsStack);
        }

        /// <summary>
        /// 从 ContactStore 提取 island 链表 SoA 指针。
        /// <para>功能: MergeAwakeIslands 需要这些指针来拼接/更新 contact 的 island 归属链表。</para>
        /// </summary>
        private static void ExtractContactIslandPointers(ref PhysicsWorld world,
            out int* prevs, out int* nexts, out int* ids)
        {
            prevs = (int*)world.ContactStore.Block.GetArrayRaw(ContactFields.IslandPrev);
            nexts = (int*)world.ContactStore.Block.GetArrayRaw(ContactFields.IslandNext);
            ids   = (int*)world.ContactStore.Block.GetArrayRaw(ContactFields.IslandId);
        }

        /// <summary>
        /// 从 JointStore 提取 island 链表 SoA 指针。
        /// <para>功能: 读取 <see cref="JointStore.GlobalJointBlock"/> 中 IslandPrev/Next/Id 列,
        /// 下标为扁平 jointId (与 BodyCold HeadJointKey 解码一致)。无关节时链表为空但指针非 null。</para>
        /// </summary>
        private static void ExtractJointIslandPointers(ref PhysicsWorld world,
            out int* prevs, out int* nexts, out int* ids)
        {
            JointStore.GetGlobalJointIslandSoA(ref world.JointStore, out prevs, out nexts, out ids);
        }

        /// <summary>
        /// 构建 DFS Split 完整上下文 (边遍历 + contact/joint island 链表迁移)。
        /// <para>功能: Contact 与 Joint 均提供 EdgeBodies/EdgeNextKeys 与 IslandPrev/Next/Id 列指针,
        /// 结构对称; 无实例时各列为已初始化的空链表哨兵 (-1)。</para>
        /// </summary>
        private static void ExtractEdgeContext(ref PhysicsWorld world, out IslandEdgeContext ctx)
        {
            ctx = default;

            // ── Contact: 完整接入 ──
            ctx.ContactEdgeBodyIds  = (int*)world.ContactStore.Block.GetArrayRaw(ContactFields.EdgeBodies);
            ctx.ContactEdgeNextKeys = (int*)world.ContactStore.Block.GetArrayRaw(ContactFields.EdgeNextKeys);
            ctx.ContactIslandPrevs  = (int*)world.ContactStore.Block.GetArrayRaw(ContactFields.IslandPrev);
            ctx.ContactIslandNexts  = (int*)world.ContactStore.Block.GetArrayRaw(ContactFields.IslandNext);
            ctx.ContactIslandIds    = (int*)world.ContactStore.Block.GetArrayRaw(ContactFields.IslandId);

            // ── Joint: GlobalJointBlock (扁平 jointId) ──
            JointStore.GetGlobalJointEdgeSoA(ref world.JointStore,
                out ctx.JointEdgeBodyIds, out ctx.JointEdgeNextKeys);
            JointStore.GetGlobalJointIslandSoA(ref world.JointStore,
                out ctx.JointIslandPrevs, out ctx.JointIslandNexts, out ctx.JointIslandIds);
        }

        /// <summary>
        /// 获取 BodyCold SideStoreBlock 的原始指针 (unsafe 桥接)。
        /// <para>功能: IslandGraph 操作需要 SideStoreBlock* 来访问 body island 链表字段。</para>
        /// </summary>
        [System.Runtime.CompilerServices.MethodImpl(
            System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
        private static SideStoreBlock* GetBodyColdPtr(ref PhysicsWorld world)
        {
            fixed (SideStoreBlock* ptr = &world.BodyCold)
            {
                return ptr;
            }
        }
    }
}
