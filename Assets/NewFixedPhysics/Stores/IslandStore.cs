// ═══════════════════════════════════════════════════════════════════════════════
// IslandStore.cs
// 计划归属: impl-m03a — M03A Island Core (岛屿存储, 完整拓扑实现)
// 计划文件: .cursor/plans/ecs_physics_full_v1_3c2cbe30.plan.md
// 对应文档: Docs/Modules/Infrastructure/IslandStore.md + Docs/Modules/Module_03A_IslandCore.md
// 功能概述: 岛屿存储容器 (对标 Box2D v3 IslandArray)。
//          FreeList 模式 SideStoreBlock 管理 Island 64B 结构体。
//          维护 AwakeIslands 密集列表 + DirtyIslandIds 分裂队列。
//          提供 Island 分配/释放/查询, Body/Contact/Joint 链表链接与摘除,
//          AwakeIslands swap-remove 紧凑维护, Dirty 标记。
//          IslandSolveData 基础范围承载 (M03B Gather/Solver 使用)。
// ═══════════════════════════════════════════════════════════════════════════════

using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using CustomECS;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;

namespace CustomECS.Physics
{
    // ╔═══════════════════════════════════════════════════════════════════════╗
    // ║ IslandConstants — 岛屿系统常量                                       ║
    // ║ 计划: impl-m03a — M03A 岛屿系统                                    ║
    // ║ 文档: Docs/Modules/Module_03A_IslandCore.md                        ║
    // ║ 功能: 定义岛屿系统中通用的魔术数字与标志值                            ║
    // ╚═══════════════════════════════════════════════════════════════════════╝

    /// <summary>
    /// 岛屿系统常量。
    /// </summary>
    public static class IslandConstants
    {
        /// <summary>空索引 (表示链表终止或无归属)。</summary>
        public const int NullIndex = -1;

        /// <summary>Awake 集合索引 (逻辑标记, 非物理位移)。
        /// <para>功能: Island.SetIndex 标记 — 表示 island 处于清醒状态, 参与求解。</para></summary>
        public const int AwakeSetIndex = 2;

        /// <summary>Sleeping 集合索引 (逻辑标记)。
        /// <para>功能: Island.SetIndex 标记 — 表示 island 已休眠, 跳过求解。</para></summary>
        public const int SleepingSetIndex = 3;

        /// <summary>每帧最大 DFS 分裂数。防止极端场景帧时间抖动。
        /// <para>功能: SplitDirtyIslands 限流 — 按 BodyCount 降序处理, 优先拆大岛。</para></summary>
        public const int MaxSplitsPerStep = 4;
    }

    // ╔═══════════════════════════════════════════════════════════════════════╗
    // ║ Island — 岛屿数据结构 (64B, 1 cache line)                            ║
    // ║ 计划: impl-m03a — M03A 岛屿拓扑核心数据                             ║
    // ║ 文档: Docs/Modules/Infrastructure/IslandStore.md §核心字段           ║
    // ║ 功能: 存储单个物理岛屿的拓扑信息 (Body/Contact/Joint 链表 + 状态)    ║
    // ╚═══════════════════════════════════════════════════════════════════════╝

    /// <summary>
    /// 物理岛屿数据结构。64B = 1 cache line, 存储在 IslandStore.Block 中。
    /// <para>维护 Body/Contact/Joint 三条双向链表 + union-find + 分裂跟踪 + 状态标记。</para>
    /// <para>M03A 管理拓扑, M03B 消费 AwakeIslands 做 Gather/Solve, M06 消费做 Sleep/Wake。</para>
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct Island
    {
        // ═════════ Body 双向链表 (BodyColdData.IslandPrev/Next) ═════════

        /// <summary>Body 链表头 EntityIndex (-1 = 空链表)。
        /// <para>功能: island body 遍历起点 — DFS Split / Gather / Sleep 判定入口</para></summary>
        public int HeadBody;

        /// <summary>Body 链表尾 EntityIndex (-1 = 空链表)。
        /// <para>功能: 链表尾插优化 — LinkBody O(1) 尾插</para></summary>
        public int TailBody;

        /// <summary>岛内 Body 数量。
        /// <para>功能: 快速统计 — DirtyIslandIds 排序优先级 / IslandSolveData.SimBodyCount 基础</para></summary>
        public int BodyCount;

        // ═════════ Contact 双向链表 (ContactStore IslandPrev/Next) ═════════

        /// <summary>Contact 链表头 ContactId (-1 = 空链表)。
        /// <para>功能: island contact 遍历 — ConstraintPrepare 构建约束 / DFS Split 边遍历</para></summary>
        public int HeadContact;

        /// <summary>Contact 链表尾 ContactId。
        /// <para>功能: 链表尾插优化 — LinkContact O(1) 尾插</para></summary>
        public int TailContact;

        /// <summary>岛内 Contact 数量。
        /// <para>功能: 快速统计 — IslandSolveData.ContactCount / 着色分配</para></summary>
        public int ContactCount;

        // ═════════ Joint 双向链表 (JointStore IslandPrev/Next) ═════════

        /// <summary>Joint 链表头 jointId (-1 = 空链表)。island 链表按 jointId 索引 (非 jointKey)。
        /// <para>功能: island joint 遍历 — ConstraintPrepare 构建约束</para></summary>
        public int HeadJoint;

        /// <summary>Joint 链表尾 jointId。
        /// <para>功能: 链表尾插优化 — LinkJoint O(1) 尾插</para></summary>
        public int TailJoint;

        /// <summary>岛内 Joint 数量 (所有类型合计)。
        /// <para>功能: 快速统计 — IslandSolveData.JointCount</para></summary>
        public int JointCount;

        // ═════════ Union-Find + Split ═════════

        /// <summary>Union-Find 父节点 IslandId (-1 = 自身为根)。
        /// <para>功能: 两阶段 Merge Phase A — Contact/Joint 创建时只做 union-find 标记</para></summary>
        public int ParentIsland;

        /// <summary>约束移除计数 (>0 表示该 island 可能需要分裂)。
        /// <para>功能: dirty 标记源 — MarkDirty 递增, Split 后清零</para></summary>
        public int ConstraintRemoveCount;

        // ═════════ 状态 ═════════

        /// <summary>集合索引: AwakeSetIndex(2) 或 SleepingSetIndex(3)。
        /// <para>功能: M06 Flag-based 休眠 — 逻辑标记, 非物理数据迁移</para></summary>
        public int SetIndex;

        /// <summary>在 AwakeIslands 列表中的下标 (仅 SetIndex==Awake 时有效, -1 = sleeping)。
        /// <para>功能: AwakeIslands swap-remove 维护 — 保持 O(1) 移除</para></summary>
        public int LocalIndex;

        // ═════════ Padding (凑满 64B) ═════════

        /// <summary>保留填充 (使 Island 总大小 = 64B = 1 cache line)。
        /// <para>当前布局: 13 × int (52B) + 3 × int padding (12B) = 64B。</para></summary>
        public int _pad0;
        public int _pad1;
        public int _pad2;

        /// <summary>
        /// 创建空的 island (全部链表为空, 状态为 Awake)。
        /// <para>功能: AllocateIsland 后初始化为空拓扑。</para>
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Island CreateEmpty()
        {
            return new Island
            {
                HeadBody = IslandConstants.NullIndex,
                TailBody = IslandConstants.NullIndex,
                BodyCount = 0,
                HeadContact = IslandConstants.NullIndex,
                TailContact = IslandConstants.NullIndex,
                ContactCount = 0,
                HeadJoint = IslandConstants.NullIndex,
                TailJoint = IslandConstants.NullIndex,
                JointCount = 0,
                ParentIsland = IslandConstants.NullIndex,
                ConstraintRemoveCount = 0,
                SetIndex = IslandConstants.AwakeSetIndex,
                LocalIndex = IslandConstants.NullIndex,
            };
        }
    }

    // ╔═══════════════════════════════════════════════════════════════════════╗
    // ║ IslandSim — Awake Island 引用                                       ║
    // ║ 计划: impl-m03a — M03A AwakeIslands 密集列表条目                    ║
    // ║ 文档: Docs/Modules/Infrastructure/IslandStore.md §AwakeIslands      ║
    // ║ 功能: AwakeIslands 列表中的条目, 存储 island 的稳定 ID              ║
    // ╚═══════════════════════════════════════════════════════════════════════╝

    /// <summary>
    /// Awake Island 引用条目。存储在 IslandStore.AwakeIslands 列表中。
    /// <para>M03B GatherSystem 遍历此列表确定 per-island SoA 分段;
    /// M06 SleepIslandSystem 遍历此列表判定休眠。</para>
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct IslandSim
    {
        /// <summary>Island 的全局唯一 ID (= SideStoreBlock 的 slot index)。
        /// <para>通过 IslandStore.GetIsland(IslandId) 访问 Island 结构体。</para></summary>
        public int IslandId;

        /// <summary>
        /// 构造 IslandSim 引用。
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IslandSim(int islandId) => IslandId = islandId;
    }

    // ╔═══════════════════════════════════════════════════════════════════════╗
    // ║ IslandSolveData — Per-Island 求解数据 (M03B 基础范围承载)            ║
    // ║ 计划: impl-m03a (基础范围) + impl-m03b (完整实现)                   ║
    // ║ 文档: Docs/Modules/Infrastructure/IslandStore.md §Per-Island Solve  ║
    // ║ 功能: 每帧 Gather 后填充 SoA 范围, TGS Solve 期间只读              ║
    // ╚═══════════════════════════════════════════════════════════════════════╝

    /// <summary>
    /// Per-Island 求解数据。每帧 Gather 后填充, TGS Solve 期间只读。
    /// <para>存储在 IslandStore.SolveDataArray 中, 与 AwakeIslands 索引对齐。</para>
    /// <para>M03A 提供基础范围承载 (SimStartIndex/SimBodyCount), M03B 扩展 Graph/约束数据。</para>
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    public unsafe struct IslandSolveData
    {
        /// <summary>该 island 在全局 BodySimSoA/BodyStateSoA 中的起始 SimIndex。
        /// <para>功能: M03B Gather — 连续排列各 island 的 body 数据, 零碎散读转线性。</para></summary>
        public int SimStartIndex;

        /// <summary>该 island 中参与求解的 body 数 (awake dynamic + kinematic)。
        /// <para>功能: M03B Solver — 确定每个 island 的 body range。</para></summary>
        public int SimBodyCount;

        /// <summary>该 island 的 contact 数。
        /// <para>功能: M03B ConstraintPrepare — 分配约束内存。</para></summary>
        public int ContactCount;

        /// <summary>该 island 的 joint 数 (所有类型合计)。
        /// <para>功能: M03B ConstraintPrepare — 分配约束内存。</para></summary>
        public int JointCount;

        /// <summary>保留: per-island 图着色数据指针 (M03B ConstraintPrepare 填充)。</summary>
        public long GraphPtr;
    }

    // ╔═══════════════════════════════════════════════════════════════════════╗
    // ║ IslandFields — Island SoA 字段索引                                   ║
    // ║ 计划: impl-m03a — M03A IslandStore 字段布局                         ║
    // ║ 文档: Docs/Modules/Infrastructure/IslandStore.md                    ║
    // ║ 功能: SideStoreBlock 字段索引常量, 定义 Island 结构体的 SoA 存储    ║
    // ╚═══════════════════════════════════════════════════════════════════════╝

    /// <summary>
    /// Island SoA 字段索引常量。通过 IslandStore.Block.GetArray&lt;T&gt;(fieldIndex) 访问。
    /// <para>单字段: Island 结构体 (64B, 整块存储, 内部字段通过 struct 偏移访问)。</para>
    /// </summary>
    public static class IslandFields
    {
        /// <summary>Island 数据 (64B 结构体, 包含 head body/contact/joint + 计数 + flags)。
        /// <para>功能: SideStoreBlock 的唯一用户字段, 整个 Island struct 作为一个 SoA 元素。</para></summary>
        public const int IslandData = 0;

        /// <summary>字段数。</summary>
        public const int FieldCount = 1;

        /// <summary>
        /// 各字段元素大小数组 (字节)。传入 SideStoreSchema.Create。
        /// <para>单字段 64B: Island 结构体 (head indices + counts + union-find + state)。</para>
        /// </summary>
        public static readonly int[] ElemSizes = new int[FieldCount]
        {
            64, // 0: IslandData (64B Island 结构体)
        };
    }

    // ╔═══════════════════════════════════════════════════════════════════════╗
    // ║ IslandStore — 岛屿存储容器                                           ║
    // ║ 计划: impl-m03a — M03A Island Core 完整拓扑实现                     ║
    // ║ 文档: Docs/Modules/Infrastructure/IslandStore.md                    ║
    // ║      + Docs/Modules/Module_03A_IslandCore.md                        ║
    // ║ 功能: Island 分配/释放 + Body/Contact/Joint 链表维护 +              ║
    // ║       AwakeIslands 密集列表 + DirtyIslandIds + SolveData 基础范围   ║
    // ╚═══════════════════════════════════════════════════════════════════════╝

    /// <summary>
    /// 岛屿存储容器 (对标 Box2D v3 IslandArray)。
    /// <para>FreeList 模式 SideStoreBlock 管理 Island 64B 结构体。</para>
    /// <para>维护 AwakeIslands 密集列表 (swap-remove 紧凑), DirtyIslandIds 分裂队列。</para>
    /// <para>提供 Island 分配/释放/查询, Body/Contact/Joint 链表操作, Union-Find 标记。</para>
    /// <para>M03A 负责拓扑维护; M03B 消费 AwakeIslands + SolveData 做 Gather/Solve; M06 做 Sleep/Wake。</para>
    /// </summary>
    public unsafe struct IslandStore : IDisposable
    {
        // ════════════════════════════════════════════════════════════════════
        //  Primary Storage
        // ════════════════════════════════════════════════════════════════════

        /// <summary>
        /// Island SoA 数据块 (FreeList 模式)。管理 Island 记录的分配/释放/SoA 访问。
        /// <para>功能: Island 生命周期管理 — Allocate/Free/GetArray&lt;Island&gt;(0)</para>
        /// </summary>
        public SideStoreBlock Block;

        // ════════════════════════════════════════════════════════════════════
        //  AwakeIslands 密集列表 (swap-remove 紧凑)
        // ════════════════════════════════════════════════════════════════════

        /// <summary>
        /// 清醒 island 引用列表。GatherSystem/SleepIslandSystem 遍历入口。
        /// <para>使用 swap-remove 保持紧凑, 无空洞。</para>
        /// <para>不变量: island.LocalIndex 始终等于该 island 在此列表中的实际下标。</para>
        /// <para>功能: M03B Gather/Solve + M06 Sleep 判定遍历入口。</para>
        /// </summary>
        public NativeList<IslandSim> AwakeIslands;

        /// <summary>
        /// 待分裂 dirty island 列表。Contact/Joint 销毁或 body disable 后追加。
        /// <para>每帧 IslandSystem #03 Phase 2 按 BodyCount 降序处理, 最多 MaxSplitsPerStep 个。</para>
        /// <para>未处理的保留到下帧。处理前过滤已失效条目。</para>
        /// <para>功能: M03A SplitDirtyIslands — 维护岛屿连通性。</para>
        /// </summary>
        public NativeList<int> DirtyIslandIds;

        // ════════════════════════════════════════════════════════════════════
        //  Transient Buffers (帧间复用, Reset 不 Free)
        // ════════════════════════════════════════════════════════════════════

        /// <summary>
        /// DFS 显式栈 (Split Phase C 使用)。持久分配, 每次使用前 Clear, 帧间复用避免反复 alloc/free。
        /// <para>功能: M03A SplitSingleIsland DFS 遍历连通分量时的工作栈。</para>
        /// <para>设计依据: 全局计划 "瞬态缓冲区帧间复用, Reset 不 Free" 原则。</para>
        /// </summary>
        public NativeList<int> DfsStack;

        /// <summary>
        /// Split body 快照缓冲 (Split Phase A 使用)。持久分配, 每次 SplitSingleIsland 前 Clear 复用。
        /// <para>功能: 在 body 链表被 Unlink/Link 修改前快照所有 body ID, 保证迭代安全。</para>
        /// <para>设计依据: 全局计划 "瞬态缓冲区帧间复用, Reset 不 Free" 原则。</para>
        /// </summary>
        public NativeList<int> SplitBodyBuffer;

        // ════════════════════════════════════════════════════════════════════
        //  Per-Island Solve Data (M03B 基础范围承载)
        // ════════════════════════════════════════════════════════════════════

        /// <summary>
        /// Per-island 求解数据, 与 AwakeIslands 索引对齐。
        /// <para>Gather 后填充 SimStartIndex/SimBodyCount, ConstraintPrepare 后填充 Graph。</para>
        /// <para>TGS Solve 期间只读。容量 = SolveDataCapacity, 按需扩容。</para>
        /// <para>功能: M03B TGS Solver — 每个 island 的 SoA 范围和图着色入口。</para>
        /// </summary>
        [NativeDisableUnsafePtrRestriction]
        public IslandSolveData* SolveDataArray;

        /// <summary>SolveDataArray 当前容量。</summary>
        public int SolveDataCapacity;

        // ════════════════════════════════════════════════════════════════════
        //  Create / Dispose
        // ════════════════════════════════════════════════════════════════════

        /// <summary>
        /// 创建 IslandStore。初始化 FreeList 模式 SideStoreBlock + AwakeIslands + DirtyIslandIds。
        /// <para>功能: 物理世界初始化 — PhysicsWorld.Create §2 步骤中调用。</para>
        /// </summary>
        /// <param name="allocator">ChunkAllocator 指针 (EcsWorld 持有, 生命周期 >= IslandStore)</param>
        /// <param name="schema">IslandSchema 指针 (FreeList | HasSystemFields)</param>
        /// <param name="initialCapacity">初始 Island 容量 (推荐 512)</param>
        /// <returns>初始化完成的 IslandStore 实例</returns>
        public static IslandStore Create(ChunkAllocator* allocator, SideStoreSchema* schema, int initialCapacity)
        {
            var store = new IslandStore
            {
                Block = SideStoreBlock.Create(allocator, schema, initialCapacity),
                AwakeIslands = new NativeList<IslandSim>(initialCapacity, Allocator.Persistent),
                DirtyIslandIds = new NativeList<int>(64, Allocator.Persistent),
                DfsStack = new NativeList<int>(256, Allocator.Persistent),
                SplitBodyBuffer = new NativeList<int>(128, Allocator.Persistent),
                SolveDataArray = null,
                SolveDataCapacity = 0,
            };
            store.EnsureSolveDataCapacity(initialCapacity);
            return store;
        }

        /// <summary>
        /// 释放 IslandStore 所有原生内存。
        /// <para>释放顺序: GraphPtr 挂载的图资源 → SolveDataArray → Lists → Block。</para>
        /// <para>功能: PhysicsWorld.Dispose 逆序释放。</para>
        /// </summary>
        public void Dispose()
        {
            if (SolveDataArray != null)
            {
                // 释放所有 GraphPtr 挂载的 IslandConstraintGraph 实例
                for (int i = 0; i < SolveDataCapacity; i++)
                {
                    long gp = SolveDataArray[i].GraphPtr;
                    if (gp != 0)
                    {
                        var graph = (IslandConstraintGraph*)gp;
                        graph->Dispose();
                        UnsafeUtility.Free(graph, Allocator.Persistent);
                    }
                }

                UnsafeUtility.Free(SolveDataArray, Allocator.Persistent);
                SolveDataArray = null;
            }
            SolveDataCapacity = 0;

            if (SplitBodyBuffer.IsCreated) SplitBodyBuffer.Dispose();
            if (DfsStack.IsCreated) DfsStack.Dispose();
            if (DirtyIslandIds.IsCreated) DirtyIslandIds.Dispose();
            if (AwakeIslands.IsCreated) AwakeIslands.Dispose();
            Block.Dispose();
        }

        // ════════════════════════════════════════════════════════════════════
        //  Island 分配 / 释放 / 访问
        // ════════════════════════════════════════════════════════════════════

        /// <summary>
        /// 分配一个新的空 island 并加入 AwakeIslands。FreeList 耗尽时自动扩容 (2x)。
        /// <para>功能: CreateBody(dynamic) / EnableBody / SplitIsland 时创建新 island。</para>
        /// <para>⚠️ 扩容警告: 若触发 EnsureCapacity, 调用前获取的所有 Island*/ref Island 指针失效,
        /// 调用方必须在此之后重新通过 GetIslandRef/GetIslandArray 获取指针。</para>
        /// </summary>
        /// <returns>新分配的 island ID (始终 >= 0)</returns>
        public int AllocateIsland()
        {
            int id = Block.AllocateOrGrow();
            ref Island island = ref GetIslandRef(id);
            island = Island.CreateEmpty();
            island.LocalIndex = AwakeIslands.Length;
            AwakeIslands.Add(new IslandSim(id));
            return id;
        }

        /// <summary>
        /// 释放 island 槽位并从 AwakeIslands 移除。
        /// <para>功能: MergeAwakeIslands 合并 child / DestroyBody 时销毁空 island。</para>
        /// </summary>
        /// <param name="islandId">要释放的 island ID</param>
        public void DestroyIsland(int islandId)
        {
            ref Island island = ref GetIslandRef(islandId);

            if (island.SetIndex == IslandConstants.AwakeSetIndex && island.LocalIndex >= 0)
            {
                RemoveFromAwakeList(islandId);
            }

            island = default;
            Block.Free(islandId);
        }

        /// <summary>
        /// 获取 island 数据的只读引用。
        /// <para>功能: 读取 island 链表/计数/状态信息。</para>
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public ref Island GetIslandRef(int islandId)
        {
            Island* arr = (Island*)Block.GetArrayRaw(IslandFields.IslandData);
            return ref arr[islandId];
        }

        /// <summary>
        /// 获取 Island 数组原始指针 (Burst Job 内部使用)。
        /// <para>功能: Job 内批量访问 island 数据。</para>
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public Island* GetIslandArray()
        {
            return (Island*)Block.GetArrayRaw(IslandFields.IslandData);
        }

        // ════════════════════════════════════════════════════════════════════
        //  AwakeIslands 维护 (swap-remove 紧凑)
        // ════════════════════════════════════════════════════════════════════

        /// <summary>
        /// 将 island 加入 AwakeIslands 列表并设置 LocalIndex。
        /// <para>功能: WakeIsland (M06) / CreateIsland / EnableBody 恢复时调用。</para>
        /// </summary>
        /// <param name="islandId">island ID</param>
        public void AddToAwakeList(int islandId)
        {
            ref Island island = ref GetIslandRef(islandId);
            island.LocalIndex = AwakeIslands.Length;
            island.SetIndex = IslandConstants.AwakeSetIndex;
            AwakeIslands.Add(new IslandSim(islandId));
        }

        /// <summary>
        /// 从 AwakeIslands swap-remove 并修复被移动元素的 LocalIndex。
        /// <para>功能: MergeAwakeIslands 销毁 child / PutIslandToSleep (M06) / DestroyIsland。</para>
        /// </summary>
        /// <param name="islandId">要移除的 island ID</param>
        public void RemoveFromAwakeList(int islandId)
        {
            ref Island island = ref GetIslandRef(islandId);
            int localIdx = island.LocalIndex;

            int lastIdx = AwakeIslands.Length - 1;
            if (localIdx < lastIdx)
            {
                IslandSim movedSim = AwakeIslands[lastIdx];
                AwakeIslands[localIdx] = movedSim;
                ref Island movedIsland = ref GetIslandRef(movedSim.IslandId);
                movedIsland.LocalIndex = localIdx;
            }
            AwakeIslands.RemoveAtSwapBack(lastIdx);
            island.LocalIndex = IslandConstants.NullIndex;
        }

        // ════════════════════════════════════════════════════════════════════
        //  Body 链表操作
        // ════════════════════════════════════════════════════════════════════

        /// <summary>
        /// 将 body 链入 island 的 body 链表尾部。
        /// <para>功能: CreateBody(dynamic/kinematic) / MergeAwakeIslands 合并 body 链表 / EnableBody 恢复。</para>
        /// </summary>
        /// <param name="islandId">目标 island ID</param>
        /// <param name="entityIndex">body 的 EntityIndex</param>
        /// <param name="bodyCold">BodyColdData SoA 数组基地址 (用于写入 IslandId/Prev/Next)</param>
        public void LinkBody(int islandId, int entityIndex, SideStoreBlock* bodyCold)
        {
            ref Island island = ref GetIslandRef(islandId);

            int* islandIds = (int*)bodyCold->GetArrayRaw(BodyColdFields.IslandId);
            int* prevs = (int*)bodyCold->GetArrayRaw(BodyColdFields.IslandPrev);
            int* nexts = (int*)bodyCold->GetArrayRaw(BodyColdFields.IslandNext);

            islandIds[entityIndex] = islandId;
            prevs[entityIndex] = island.TailBody;
            nexts[entityIndex] = IslandConstants.NullIndex;

            if (island.TailBody != IslandConstants.NullIndex)
            {
                nexts[island.TailBody] = entityIndex;
            }
            else
            {
                island.HeadBody = entityIndex;
            }
            island.TailBody = entityIndex;
            island.BodyCount++;
        }

        /// <summary>
        /// 从 island 的 body 链表中摘除 body。
        /// <para>功能: DisableBody / SetBodyType→Static / DestroyBody / SplitIsland 重新链接。</para>
        /// </summary>
        /// <param name="islandId">所属 island ID</param>
        /// <param name="entityIndex">要摘除的 body EntityIndex</param>
        /// <param name="bodyCold">BodyColdData SoA 数组基地址</param>
        public void UnlinkBody(int islandId, int entityIndex, SideStoreBlock* bodyCold)
        {
            ref Island island = ref GetIslandRef(islandId);

            int* prevs = (int*)bodyCold->GetArrayRaw(BodyColdFields.IslandPrev);
            int* nexts = (int*)bodyCold->GetArrayRaw(BodyColdFields.IslandNext);

            int prev = prevs[entityIndex];
            int next = nexts[entityIndex];

            if (prev != IslandConstants.NullIndex)
                nexts[prev] = next;
            else
                island.HeadBody = next;

            if (next != IslandConstants.NullIndex)
                prevs[next] = prev;
            else
                island.TailBody = prev;

            prevs[entityIndex] = IslandConstants.NullIndex;
            nexts[entityIndex] = IslandConstants.NullIndex;

            int* islandIds = (int*)bodyCold->GetArrayRaw(BodyColdFields.IslandId);
            islandIds[entityIndex] = IslandConstants.NullIndex;

            island.BodyCount--;
        }

        // ════════════════════════════════════════════════════════════════════
        //  Contact 链表操作 (ContactStore 维护 IslandPrev/Next)
        // ════════════════════════════════════════════════════════════════════

        /// <summary>
        /// 将 contact 链入 island 的 contact 链表尾部。
        /// <para>功能: MergeContactsJob 创建新 contact → IslandGraph.LinkContact 链入。</para>
        /// </summary>
        /// <param name="islandId">目标 island ID</param>
        /// <param name="contactId">contact 的 slot ID</param>
        /// <param name="islandPrevs">ContactStore 中 IslandPrev SoA 数组</param>
        /// <param name="islandNexts">ContactStore 中 IslandNext SoA 数组</param>
        /// <param name="islandIdArr">ContactStore 中 IslandId SoA 数组</param>
        public void LinkContact(int islandId, int contactId,
            int* islandPrevs, int* islandNexts, int* islandIdArr)
        {
            ref Island island = ref GetIslandRef(islandId);

            islandIdArr[contactId] = islandId;
            islandPrevs[contactId] = island.TailContact;
            islandNexts[contactId] = IslandConstants.NullIndex;

            if (island.TailContact != IslandConstants.NullIndex)
                islandNexts[island.TailContact] = contactId;
            else
                island.HeadContact = contactId;

            island.TailContact = contactId;
            island.ContactCount++;
        }

        /// <summary>
        /// 从 island 的 contact 链表中摘除 contact。
        /// <para>功能: DestroyContact / SplitIsland 重新链接。摘除后递增 ConstraintRemoveCount。</para>
        /// </summary>
        /// <param name="islandId">所属 island ID</param>
        /// <param name="contactId">要摘除的 contact slot ID</param>
        /// <param name="islandPrevs">ContactStore 中 IslandPrev SoA 数组</param>
        /// <param name="islandNexts">ContactStore 中 IslandNext SoA 数组</param>
        /// <param name="islandIdArr">ContactStore 中 IslandId SoA 数组</param>
        public void UnlinkContact(int islandId, int contactId,
            int* islandPrevs, int* islandNexts, int* islandIdArr)
        {
            ref Island island = ref GetIslandRef(islandId);

            int prev = islandPrevs[contactId];
            int next = islandNexts[contactId];

            if (prev != IslandConstants.NullIndex)
                islandNexts[prev] = next;
            else
                island.HeadContact = next;

            if (next != IslandConstants.NullIndex)
                islandPrevs[next] = prev;
            else
                island.TailContact = prev;

            islandPrevs[contactId] = IslandConstants.NullIndex;
            islandNexts[contactId] = IslandConstants.NullIndex;
            islandIdArr[contactId] = IslandConstants.NullIndex;

            island.ContactCount--;
        }

        // ════════════════════════════════════════════════════════════════════
        //  Joint 链表操作 (JointStore 维护 IslandPrev/Next)
        // ════════════════════════════════════════════════════════════════════

        /// <summary>
        /// 将 joint 链入 island 的 joint 链表尾部。island 链表按 jointId 索引 (非 jointKey)。
        /// <para>功能: CreateJoint → IslandGraph.LinkJoint 链入。</para>
        /// <para>双边布局约定: 边数组按 [jointId*2+edgeIndex] 索引, island 链表按 jointId 索引。</para>
        /// </summary>
        /// <param name="islandId">目标 island ID</param>
        /// <param name="jointId">joint 的唯一标识 (island 链表索引, 非 per-body edgeKey)</param>
        /// <param name="islandPrevs">JointStore 中 IslandPrev SoA 数组 [jointId]</param>
        /// <param name="islandNexts">JointStore 中 IslandNext SoA 数组 [jointId]</param>
        /// <param name="islandIdArr">JointStore 中 IslandId SoA 数组 [jointId]</param>
        public void LinkJoint(int islandId, int jointId,
            int* islandPrevs, int* islandNexts, int* islandIdArr)
        {
            ref Island island = ref GetIslandRef(islandId);

            islandIdArr[jointId] = islandId;
            islandPrevs[jointId] = island.TailJoint;
            islandNexts[jointId] = IslandConstants.NullIndex;

            if (island.TailJoint != IslandConstants.NullIndex)
                islandNexts[island.TailJoint] = jointId;
            else
                island.HeadJoint = jointId;

            island.TailJoint = jointId;
            island.JointCount++;
        }

        /// <summary>
        /// 从 island 的 joint 链表中摘除 joint。island 链表按 jointId 索引 (非 jointKey)。
        /// <para>功能: DestroyJoint / SplitIsland 重新链接。摘除后递增 ConstraintRemoveCount。</para>
        /// </summary>
        /// <param name="islandId">所属 island ID</param>
        /// <param name="jointId">要摘除的 joint 唯一标识 (island 链表索引, 非 per-body edgeKey)</param>
        /// <param name="islandPrevs">JointStore 中 IslandPrev SoA 数组 [jointId]</param>
        /// <param name="islandNexts">JointStore 中 IslandNext SoA 数组 [jointId]</param>
        /// <param name="islandIdArr">JointStore 中 IslandId SoA 数组 [jointId]</param>
        public void UnlinkJoint(int islandId, int jointId,
            int* islandPrevs, int* islandNexts, int* islandIdArr)
        {
            ref Island island = ref GetIslandRef(islandId);

            int prev = islandPrevs[jointId];
            int next = islandNexts[jointId];

            if (prev != IslandConstants.NullIndex)
                islandNexts[prev] = next;
            else
                island.HeadJoint = next;

            if (next != IslandConstants.NullIndex)
                islandPrevs[next] = prev;
            else
                island.TailJoint = prev;

            islandPrevs[jointId] = IslandConstants.NullIndex;
            islandNexts[jointId] = IslandConstants.NullIndex;
            islandIdArr[jointId] = IslandConstants.NullIndex;

            island.JointCount--;
        }

        // ════════════════════════════════════════════════════════════════════
        //  Union-Find (两阶段 Merge Phase A 使用)
        // ════════════════════════════════════════════════════════════════════

        /// <summary>
        /// Union-Find: 查找 island 的根节点 (带路径压缩)。
        /// <para>功能: 两阶段 Merge Phase A — Contact/Joint 创建时查找两个 body 所属 island 的根。</para>
        /// </summary>
        /// <param name="islandId">起始 island ID</param>
        /// <returns>根 island ID (ParentIsland == NullIndex 的节点)</returns>
        public int FindRoot(int islandId)
        {
            Island* islands = GetIslandArray();

            int current = islandId;
            while (islands[current].ParentIsland != IslandConstants.NullIndex)
            {
                int parent = islands[current].ParentIsland;
                int grandparent = islands[parent].ParentIsland;
                if (grandparent != IslandConstants.NullIndex)
                    islands[current].ParentIsland = grandparent;
                current = parent;
            }
            return current;
        }

        /// <summary>
        /// Union-Find: 将 childIsland 指向 rootIsland (Phase A 只标记, 不合并链表)。
        /// <para>功能: 两阶段 Merge Phase A — Contact/Joint 建立连接时标记 union。</para>
        /// <para>Phase B (MergeAwakeIslands) 实际执行链表合并和 child island 销毁。</para>
        /// </summary>
        /// <param name="rootIslandId">根 island ID (将成为合并后的存活 island)</param>
        /// <param name="childIslandId">子 island ID (将在 Phase B 被合并销毁)</param>
        public void UnionIslands(int rootIslandId, int childIslandId)
        {
            if (rootIslandId == childIslandId) return;
            ref Island child = ref GetIslandRef(childIslandId);
            child.ParentIsland = rootIslandId;
        }

        // ════════════════════════════════════════════════════════════════════
        //  Dirty 标记
        // ════════════════════════════════════════════════════════════════════

        /// <summary>
        /// 标记 island 为 dirty (可能需要分裂)。递增 ConstraintRemoveCount 并加入 DirtyIslandIds。
        /// <para>功能: Contact/Joint 销毁 / DisableBody 后调用。下帧 IslandSystem 执行 DFS Split。</para>
        /// </summary>
        /// <param name="islandId">island ID</param>
        public void MarkDirty(int islandId)
        {
            ref Island island = ref GetIslandRef(islandId);
            island.ConstraintRemoveCount++;

            if (island.ConstraintRemoveCount == 1)
            {
                DirtyIslandIds.Add(islandId);
            }
        }

        // ════════════════════════════════════════════════════════════════════
        //  SolveData 容量管理
        // ════════════════════════════════════════════════════════════════════

        /// <summary>
        /// 确保 SolveDataArray 容量 >= requiredCapacity。按需扩容 (2x 策略)。
        /// <para>扩容时对新增范围 MemClear, 确保 GraphPtr 初始为 0 (防止垃圾指针被误判为有效图)。</para>
        /// <para>功能: GatherSystem 每帧 Gather 前按 AwakeIslands.Length 确保容量。</para>
        /// </summary>
        /// <param name="requiredCapacity">需要的最小容量</param>
        public void EnsureSolveDataCapacity(int requiredCapacity)
        {
            if (requiredCapacity <= SolveDataCapacity) return;

            int newCap = Math.Max(requiredCapacity, SolveDataCapacity * 2);
            newCap = Math.Max(newCap, 64);

            int oldCap = SolveDataCapacity;

            var newPtr = (IslandSolveData*)UnsafeUtility.Malloc(
                newCap * sizeof(IslandSolveData),
                UnsafeUtility.AlignOf<IslandSolveData>(),
                Allocator.Persistent);

            if (SolveDataArray != null && oldCap > 0)
            {
                UnsafeUtility.MemCpy(newPtr, SolveDataArray,
                    oldCap * sizeof(IslandSolveData));
                UnsafeUtility.Free(SolveDataArray, Allocator.Persistent);
            }

            // 清零新增范围, 确保 GraphPtr == 0 (未初始化状态)
            int newBytes = (newCap - oldCap) * sizeof(IslandSolveData);
            UnsafeUtility.MemClear(newPtr + oldCap, newBytes);

            SolveDataArray = newPtr;
            SolveDataCapacity = newCap;
        }
    }
}
