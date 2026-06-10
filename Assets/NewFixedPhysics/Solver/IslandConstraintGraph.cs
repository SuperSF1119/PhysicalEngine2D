// ═══════════════════════════════════════════════════════════════════════════════
// IslandConstraintGraph.cs
// 计划归属: impl-m03b — M03B TGS 子步求解 + 图着色
// 计划文件: .cursor/plans/ecs_physics_full_v1_3c2cbe30.plan.md
// 对应文档: Docs/Modules/M03/ConstraintGraph.md
// 功能概述: Per-Island 约束图着色 (取代全局 ConstraintGraph)。
//          每个 awake island 持有一个实例, island 间着色完全独立可并行。
//          11 个正式颜色 + 1 个溢出桶 (overflow, 标量求解)。
//          BitSet 使用 **1-based** island-local body 索引:
//            realBody → localIndex = SimIndex - SimStartIndex + 1  (范围 [1..SimBodyCount])
//            static   → localIndex = 0 (StaticSentinel, 不标记占用)
//          BitSet 容量 = SimBodyCount + 1 以容纳 1-based 范围。
//          GraphColor 持有 ContactIndices / ContactConstraints / OverflowConstraints。
//          GraphColorJoints 按 JointType 分段存储 (M05 贡献, 此处预留骨架)。
// ═══════════════════════════════════════════════════════════════════════════════

using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;

namespace CustomECS.Physics
{
    // ╔═══════════════════════════════════════════════════════════════════════╗
    // ║ BitSet — body 占用位集 (per-color, island-local 索引)                ║
    // ║ 计划: impl-m03b — M03B 图着色辅助                                  ║
    // ║ 文档: Docs/Modules/M03/ConstraintGraph.md §BitSet                  ║
    // ║ 功能: O(1) 检查 body 是否已被当前颜色占用                           ║
    // ╚═══════════════════════════════════════════════════════════════════════╝

    /// <summary>
    /// 位图集合。每个 bit 对应一个 **1-based** island-local body index。
    /// <para>索引约定: localIndex = SimIndex - SimStartIndex + 1 (real body);
    /// localIndex = 0 → Static/Sentinel, 不参与占用检查。</para>
    /// <para>BitSet 容量 = SimBodyCount + 1 以容纳 [1..SimBodyCount] 范围。</para>
    /// <para>用于图着色 first-fit 算法中 O(1) 检查 body 是否已被当前颜色占用。</para>
    /// <para>Per-Island BitSet 极小: island 50 bodies → ~8B/色 × 11 色 = ~88B (远小于全局 ~14KB)。</para>
    /// </summary>
    public unsafe struct BitSet : IDisposable
    {
        /// <summary>位数组指针 [WordCount]。每个 ulong 承载 64 个 bit。</summary>
        [NativeDisableUnsafePtrRestriction] public ulong* Bits;

        /// <summary>ulong 数组长度 = ceil(bodyCapacity / 64)。</summary>
        public int WordCount;

        /// <summary>
        /// 创建指定容量的 BitSet 并清零。
        /// <para>功能: PrepareColoring 时为每个正式颜色创建 island-local 容量的 BitSet。</para>
        /// </summary>
        /// <param name="bitCapacity">需要的 bit 数 (= island body 数)</param>
        /// <returns>初始化后的 BitSet (全零)</returns>
        public static BitSet Create(int bitCapacity)
        {
            int wordCount = (bitCapacity + 63) >> 6;
            int bytes = wordCount * sizeof(ulong);
            var bits = (ulong*)UnsafeUtility.Malloc(bytes, 64, Allocator.Persistent);
            UnsafeUtility.MemClear(bits, bytes);
            return new BitSet { Bits = bits, WordCount = wordCount };
        }

        /// <summary>
        /// 检查 bit 是否已设置。
        /// <para>功能: AssignColor — 检查 body 是否已被当前颜色占用。</para>
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool IsSet(int index)
        {
            int word = index >> 6;
            int bit = index & 63;
            return (Bits[word] & (1UL << bit)) != 0;
        }

        /// <summary>
        /// 设置 bit。
        /// <para>功能: AssignColor — 将 body 标记为当前颜色已占用。</para>
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Set(int index)
        {
            int word = index >> 6;
            int bit = index & 63;
            Bits[word] |= (1UL << bit);
        }

        /// <summary>
        /// 清除所有 bit (memset 0)。
        /// <para>功能: PrepareColoring — 每帧重置颜色占用位集。</para>
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Clear()
        {
            if (Bits != null && WordCount > 0)
                UnsafeUtility.MemClear(Bits, WordCount * sizeof(ulong));
        }

        /// <summary>
        /// 释放 BitSet 内存。
        /// <para>功能: IslandConstraintGraph.Dispose 释放所有颜色的 BitSet。</para>
        /// </summary>
        public void Dispose()
        {
            if (Bits != null)
            {
                UnsafeUtility.Free(Bits, Allocator.Persistent);
                Bits = null;
            }
            WordCount = 0;
        }

        /// <summary>
        /// 重新分配 BitSet 以匹配新容量。旧内存释放后重新分配。
        /// <para>功能: PrepareColoring 时 island body 数变化后更新 BitSet 容量。</para>
        /// </summary>
        /// <param name="bitCapacity">新的 bit 容量</param>
        public void Resize(int bitCapacity)
        {
            int newWordCount = (bitCapacity + 63) >> 6;
            if (newWordCount > WordCount)
            {
                Dispose();
                var created = Create(bitCapacity);
                Bits = created.Bits;
                WordCount = created.WordCount;
            }
            else
            {
                WordCount = newWordCount;
                Clear();
            }
        }
    }

    // ╔═══════════════════════════════════════════════════════════════════════╗
    // ║ GraphColorJoints — 单颜色关节 Per-Type 分组 (M05 预留骨架)          ║
    // ║ 计划: impl-m03b (骨架) + impl-m05 (完整实现)                       ║
    // ║ 文档: Docs/Modules/M03/ConstraintGraph.md §GraphColorJoints        ║
    // ║ 功能: 按类型分段存储池内索引, Solve 时按类型依次处理, 无 type switch ║
    // ╚═══════════════════════════════════════════════════════════════════════╝

    /// <summary>
    /// 单个颜色中的关节 Per-Type 分组。
    /// <para><b>着色阶段</b>: <see cref="AddJointUnsorted"/> 将 (type, poolLocalIndex) 打包为 int
    /// 追加到 <see cref="PoolIndices"/> (无序)。</para>
    /// <para><b>Compact 阶段</b> (M05): <see cref="CompactByType"/> 按类型排序并重建
    /// <see cref="TypeStartOffsets"/>, 使 <see cref="GetTypeRange"/> 可用。</para>
    /// <para>打包格式: high 8 bits = JointType, low 24 bits = poolLocalIndex (支持 16M joints/type)。</para>
    /// <para>★ 骨架: impl-m05 提供 CompactByType 完整实现。当前提供插入 + 查询接口。</para>
    /// </summary>
    public unsafe struct GraphColorJoints : IDisposable
    {
        /// <summary>JointType 枚举值数量 (含 Count 哨兵)。</summary>
        private const int JointTypeSlots = 8;

        /// <summary>poolLocalIndex 掩码 (低 24 bits)。</summary>
        private const int IndexMask = 0x00FFFFFF;

        /// <summary>JointType 左移位数 (高 8 bits)。</summary>
        private const int TypeShift = 24;

        /// <summary>每种类型在 PoolIndices 中的起始偏移 [JointType.Count + 1]。
        /// <para>TypeStartOffsets[type] .. TypeStartOffsets[type+1] = 该类型索引范围。</para>
        /// <para>仅在 <see cref="CompactByType"/> 后有效。着色阶段全部为 0。</para></summary>
        public fixed int TypeStartOffsets[JointTypeSlots];

        /// <summary>关节索引数组。
        /// <para>着色阶段: 无序打包 entry (high 8b = type, low 24b = poolLocalIndex)。</para>
        /// <para>Compact 后: 按类型分段排列的 poolLocalIndex (高位清零)。</para>
        /// <para>功能: Solve per-type 遍历 — PoolIndices[start..start+count] 为同类型关节。</para></summary>
        public NativeList<int> PoolIndices;

        /// <summary>
        /// 将 JointType + poolLocalIndex 打包为单个 int (着色阶段使用)。
        /// <para>功能: AssignJointColor 着色时调用, 将 joint 记录到当前颜色。</para>
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int PackEntry(JointType type, int poolLocalIndex)
        {
            return ((int)type << TypeShift) | (poolLocalIndex & IndexMask);
        }

        /// <summary>
        /// 从打包 entry 中解出 JointType。
        /// <para>功能: CompactByType 排序时使用。</para>
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static JointType UnpackType(int packed)
        {
            return (JointType)(packed >> TypeShift);
        }

        /// <summary>
        /// 从打包 entry 中解出 poolLocalIndex。
        /// <para>功能: CompactByType 排序后取出索引; Solve 时取出索引定位 JointStore。</para>
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int UnpackIndex(int packed)
        {
            return packed & IndexMask;
        }

        /// <summary>
        /// 着色阶段: 将 joint 追加到当前颜色 (无序)。
        /// <para>功能: AssignJointColor 成功/溢出时调用, 确保 joint 不被丢弃。</para>
        /// <para>TypeStartOffsets 在此阶段不更新, 需后续 CompactByType 重建。</para>
        /// </summary>
        /// <param name="type">关节类型</param>
        /// <param name="poolLocalIndex">关节在对应 per-type pool 中的索引</param>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void AddJointUnsorted(JointType type, int poolLocalIndex)
        {
            PoolIndices.Add(PackEntry(type, poolLocalIndex));
        }

        /// <summary>
        /// Compact 阶段: 按 JointType 排序 PoolIndices 并重建 TypeStartOffsets。
        /// <para>Compact 后 PoolIndices[i] 存放纯 poolLocalIndex (高位清零),
        /// GetTypeRange 可正常使用。</para>
        /// <para>功能: ConstraintPrepare Phase 5 (M05) — 着色完成后调用一次。</para>
        /// <para>★ 使用调用者提供的 reusable temp buffer, 不使用 stackalloc,
        /// 避免 joint-heavy island 溢出 Burst/Job 栈。</para>
        /// </summary>
        /// <param name="tempBuffer">调用者拥有的 reusable 临时缓冲 (graph 级共享, 跨颜色复用)。
        /// 方法内会 ResizeUninitialized(len), 不释放。</param>
        public void CompactByType(NativeList<int> tempBuffer)
        {
            var raw = PoolIndices;
            int len = raw.Length;
            if (len == 0)
            {
                for (int i = 0; i < JointTypeSlots; i++)
                    TypeStartOffsets[i] = 0;
                return;
            }

            // counts/writePos: JointTypeSlots=8 → 32B+32B=64B, 栈安全
            int* counts = stackalloc int[JointTypeSlots];
            for (int i = 0; i < JointTypeSlots; i++) counts[i] = 0;

            for (int i = 0; i < len; i++)
                counts[(int)UnpackType(raw[i])]++;

            TypeStartOffsets[0] = 0;
            for (int t = 1; t < JointTypeSlots; t++)
                TypeStartOffsets[t] = TypeStartOffsets[t - 1] + counts[t - 1];

            // 使用调用者提供的 heap temp buffer (非 stackalloc)
            tempBuffer.ResizeUninitialized(len);
            int* temp = (int*)tempBuffer.GetUnsafePtr();

            int* writePos = stackalloc int[JointTypeSlots];
            for (int t = 0; t < JointTypeSlots; t++) writePos[t] = TypeStartOffsets[t];

            for (int i = 0; i < len; i++)
            {
                int packed = raw[i];
                int t = (int)UnpackType(packed);
                temp[writePos[t]++] = UnpackIndex(packed);
            }

            // 写回 PoolIndices (Compact 后存纯 poolLocalIndex)
            UnsafeUtility.MemCpy(raw.GetUnsafePtr(), temp, len * sizeof(int));
        }

        /// <summary>
        /// 获取某类型在此颜色中的索引范围。
        /// <para>前提: 必须在 <see cref="CompactByType"/> 之后调用。</para>
        /// <para>功能: Solve — 按类型取出关节池内索引, 依次 FPW4 批处理。</para>
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void GetTypeRange(JointType type, out int start, out int count)
        {
            start = TypeStartOffsets[(int)type];
            count = TypeStartOffsets[(int)type + 1] - start;
        }

        /// <summary>当前颜色中的 joint 总数 (含所有类型)。
        /// <para>功能: 快速判断此颜色是否有 joint 需要处理。</para></summary>
        public int Count
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => PoolIndices.IsCreated ? PoolIndices.Length : 0;
        }

        /// <summary>
        /// 清空所有类型段 (PrepareColoring 调用)。
        /// <para>功能: 每帧着色前重置, 准备重新分配关节到颜色。</para>
        /// </summary>
        public void Clear()
        {
            if (PoolIndices.IsCreated) PoolIndices.Clear();
            for (int i = 0; i < JointTypeSlots; i++)
                TypeStartOffsets[i] = 0;
        }

        /// <summary>
        /// 创建 GraphColorJoints 实例。
        /// <para>功能: IslandConstraintGraph.Create 初始化每个颜色的关节分组。</para>
        /// </summary>
        public static GraphColorJoints Create(int initialCapacity)
        {
            var j = new GraphColorJoints();
            j.PoolIndices = new NativeList<int>(initialCapacity, Allocator.Persistent);
            for (int i = 0; i < JointTypeSlots; i++)
                j.TypeStartOffsets[i] = 0;
            return j;
        }

        /// <summary>
        /// 释放原生内存。
        /// </summary>
        public void Dispose()
        {
            if (PoolIndices.IsCreated) PoolIndices.Dispose();
        }
    }

    // ╔═══════════════════════════════════════════════════════════════════════╗
    // ║ GraphColor — 每色数据 (约束列表 + body 占用位集)                     ║
    // ║ 计划: impl-m03b — M03B 图着色核心数据                               ║
    // ║ 文档: Docs/Modules/M03/ConstraintGraph.md §GraphColor               ║
    // ║ 功能: 每个颜色持有: BitSet (body 占用) + ContactIndices + SIMD 约束  ║
    // ╚═══════════════════════════════════════════════════════════════════════╝

    /// <summary>
    /// 图着色中单个颜色的数据。
    /// <para>正式颜色 [0..10]: 有 BodySet 位集, ContactIndices, ContactConstraints (SIMD)。</para>
    /// <para>溢出桶 [11]: 无 BodySet, 使用 OverflowConstraints (标量)。</para>
    /// </summary>
    public struct GraphColor : IDisposable
    {
        /// <summary>该色中已占用 body 的位集 (仅 non-overflow 颜色有效)。
        /// <para>功能: AssignColor — O(1) 检查 bodyA/B 是否已被此颜色占用。</para></summary>
        public BitSet BodySet;

        /// <summary>该色的 Contact 索引列表 (指向 ContactStore 中的 slot ID)。
        /// <para>功能: PrepareContactsTask — 遍历此列表从 ContactStore gather 数据。</para></summary>
        public NativeList<int> ContactIndices;

        /// <summary>该色的 Joint Per-Type 分组数据 (M05 贡献)。
        /// <para>功能: Solve — 按类型分段处理关节约束。</para></summary>
        public GraphColorJoints Joints;

        /// <summary>
        /// 本颜色内待求解关节工作项 (Prepare 填充, TGS 并行消费)。
        /// <para>计划: impl-m05 — M05。</para>
        /// <para>文档: Docs/Modules/Infrastructure/JointStore.md。</para>
        /// <para>功能: 图着色保证同色 joint 不共享 body, 可 IJobParallelFor 并行执行。</para>
        /// </summary>
        public NativeList<JointWorkItem> JointWorkItems;

        /// <summary>SIMD 4-lane 打包后的接触约束数组。
        /// <para>功能: WarmStart/Solve/Restitution/StoreImpulses — per-color SIMD 遍历。</para></summary>
        public NativeList<ContactConstraintFPW4> ContactConstraints;

        /// <summary>标量溢出约束 (仅 OverflowIndex=11 使用)。
        /// <para>功能: *Overflow* 系列方法 — 标量串行求解。</para></summary>
        public NativeList<ContactConstraint> OverflowConstraints;

        /// <summary>
        /// SIMD 4-lane 打包后的关节 WarmStart 约束数组 (仅正式颜色 0-10 使用, Overflow=default)。
        /// <para>计划: impl-m05 — M05 Stage A 统一 SIMD WarmStart。</para>
        /// <para>文档: Docs/Modules/M05/JointSolverIntegration.md §7b。</para>
        /// <para>功能: PrepareJointsForIsland 填充; WarmStart 子步 0 per-color SIMD 遍历。</para>
        /// </summary>
        public NativeList<JointConstraintFPW4> JointConstraints;

        /// <summary>
        /// 创建正式颜色 (含 BitSet)。
        /// <para>功能: IslandConstraintGraph.Create 初始化 [0..10] 颜色。</para>
        /// </summary>
        public static GraphColor CreateNormal(int bodyCapacity, int constraintCapacity)
        {
            return new GraphColor
            {
                BodySet = BitSet.Create(bodyCapacity),
                ContactIndices = new NativeList<int>(constraintCapacity, Allocator.Persistent),
                Joints = GraphColorJoints.Create(16),
                JointWorkItems = new NativeList<JointWorkItem>(32, Allocator.Persistent),
                ContactConstraints = new NativeList<ContactConstraintFPW4>(
                    (constraintCapacity + 3) / 4, Allocator.Persistent),
                OverflowConstraints = default,
                JointConstraints = new NativeList<JointConstraintFPW4>(8, Allocator.Persistent),
            };
        }

        /// <summary>
        /// 创建溢出颜色 (无 BitSet, 使用 OverflowConstraints)。
        /// <para>功能: IslandConstraintGraph.Create 初始化 [11] 溢出桶。</para>
        /// </summary>
        public static GraphColor CreateOverflow(int overflowCapacity)
        {
            return new GraphColor
            {
                BodySet = default,
                ContactIndices = new NativeList<int>(overflowCapacity, Allocator.Persistent),
                Joints = GraphColorJoints.Create(8),
                JointWorkItems = new NativeList<JointWorkItem>(16, Allocator.Persistent),
                ContactConstraints = default,
                OverflowConstraints = new NativeList<ContactConstraint>(
                    overflowCapacity, Allocator.Persistent),
                JointConstraints = default,
            };
        }

        /// <summary>
        /// 释放原生内存。
        /// </summary>
        public void Dispose()
        {
            BodySet.Dispose();
            if (ContactIndices.IsCreated) ContactIndices.Dispose();
            Joints.Dispose();
            if (JointWorkItems.IsCreated) JointWorkItems.Dispose();
            if (ContactConstraints.IsCreated) ContactConstraints.Dispose();
            if (OverflowConstraints.IsCreated) OverflowConstraints.Dispose();
            if (JointConstraints.IsCreated) JointConstraints.Dispose();
        }
    }

    // ╔═══════════════════════════════════════════════════════════════════════╗
    // ║ IslandConstraintGraph — Per-Island 约束图着色 (11色 + 溢出)          ║
    // ║ 计划: impl-m03b — M03B 核心着色引擎                                ║
    // ║ 文档: Docs/Modules/M03/ConstraintGraph.md                          ║
    // ║ 功能: 为单个 island 内的 Contact/Joint 约束着色,                    ║
    // ║       使同色约束互不共享 body, 可安全并行求解                        ║
    // ╚═══════════════════════════════════════════════════════════════════════╝

    /// <summary>
    /// Per-Island 约束图着色。每个 awake island 持有一个实例。
    /// <para>11 个正式颜色 + 1 个溢出桶 (MaxColorCount=12, OverflowIndex=11)。</para>
    /// <para><b>1-based 索引约定</b>: BitSet 使用 1-based island-local body 索引。
    /// 调用者必须传入: <c>localIndex = SimIndex - SimStartIndex + 1</c> (real body),
    /// <c>localIndex = 0</c> (static body / NullSimIndex)。
    /// BitSet 容量 = SimBodyCount + 1, 确保 island 第一个真实 body (localIndex=1) 被正确追踪。</para>
    /// <para>颜色数由 island 内最大 body 度数决定, 典型 2-5 (vs 全局 8+)。</para>
    /// <para>Island 间无共享 body, 着色完全独立, 可并行构建。</para>
    /// </summary>
    public unsafe struct IslandConstraintGraph : IDisposable
    {
        /// <summary>最大颜色数 (含溢出桶)。</summary>
        public const int MaxColorCount = 12;

        /// <summary>溢出桶索引 (超过 11 色的约束进入此桶, 标量串行求解)。</summary>
        public const int OverflowIndex = 11;

        /// <summary>Static body 在图着色中的 local index (不参与占用标记)。
        /// <para>调用者: 若 SimIndex == NullSimIndex (0), 传入此值。</para></summary>
        public const int StaticSentinel = 0;

        /// <summary>
        /// 将全局 SimIndex 转换为 1-based island-local 着色索引。
        /// <para>static body (SimIndex=0) → StaticSentinel (0); real body → SimIndex - simStartIndex + 1。</para>
        /// <para>功能: ConstraintPrepare 着色前为每个约束的 bodyA/B 计算 local index。</para>
        /// </summary>
        /// <param name="simIndex">body 的全局 SimIndex (0 = NullSimIndex/static)</param>
        /// <param name="simStartIndex">当前 island 在全局 SoA 中的起始 SimIndex</param>
        /// <returns>1-based local index (0 = static sentinel)</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int ToLocalColorIndex(int simIndex, int simStartIndex)
        {
            // NullSimIndex (0) → 0 (StaticSentinel, 跳过占用标记)
            // Real body → 1-based offset, 确保 island 首 body 为 index 1 (非 0)
            return simIndex == BodyStateSoA.NullSimIndex
                ? StaticSentinel
                : simIndex - simStartIndex + 1;
        }

        /// <summary>每色的数据 (约束列表 + body 占用位集) [MaxColorCount]。
        /// <para>功能: 正式颜色 [0..10] 有 BodySet + SIMD 约束; 溢出 [11] 无 BodySet + 标量约束。</para></summary>
        [NativeDisableUnsafePtrRestriction] public GraphColor* Colors;

        /// <summary>该 island 实际使用的颜色数 (≤11, 由着色过程确定, 不含溢出桶)。
        /// <para>TGS 循环按 [0..ActiveColorCount) 遍历, 然后处理 overflow。</para></summary>
        public int ActiveColorCount;

        /// <summary>Joint CompactByType 共享 temp buffer (graph 级复用, 跨颜色共享)。
        /// <para>避免 CompactByType 使用 stackalloc int[len] 导致 joint-heavy island 栈溢出。</para>
        /// <para>功能: CompactAllJoints 内部传递给每个颜色的 CompactByType, 容量自动增长。</para></summary>
        public NativeList<int> JointCompactTemp;

        /// <summary>
        /// 创建 IslandConstraintGraph 实例。分配 12 个 GraphColor (11 正式 + 1 溢出)。
        /// <para>功能: PhysicsWorld.Create 或 ConstraintPrepare 时为每个 island 创建。</para>
        /// </summary>
        /// <param name="islandBodyCount">island body 数 (BitSet 容量自动 +1 适配 1-based 索引)</param>
        /// <param name="constraintEstimate">预估约束数 (初始分配)</param>
        /// <returns>初始化后的 IslandConstraintGraph</returns>
        public static IslandConstraintGraph Create(int islandBodyCount, int constraintEstimate)
        {
            var graph = new IslandConstraintGraph();
            int bytes = MaxColorCount * UnsafeUtility.SizeOf<GraphColor>();
            graph.Colors = (GraphColor*)UnsafeUtility.Malloc(bytes, 64, Allocator.Persistent);
            UnsafeUtility.MemClear(graph.Colors, bytes);

            // +1: 1-based 索引, bit 0 不使用 (StaticSentinel), 实际 body 占 [1..islandBodyCount]
            int bitCapacity = islandBodyCount + 1;
            int perColorEstimate = Math.Max(constraintEstimate / 4, 16);
            for (int i = 0; i < OverflowIndex; i++)
                graph.Colors[i] = GraphColor.CreateNormal(bitCapacity, perColorEstimate);

            graph.Colors[OverflowIndex] = GraphColor.CreateOverflow(Math.Max(constraintEstimate / 10, 8));
            graph.ActiveColorCount = 0;

            // 共享 temp buffer (初始容量 64, 按需增长, 跨颜色复用)
            graph.JointCompactTemp = new NativeList<int>(64, Allocator.Persistent);

            return graph;
        }

        /// <summary>
        /// 重置所有颜色的 body 占用位集和约束计数。每帧着色前调用。
        /// <para>功能: ConstraintPrepareSystem — 每帧 per-island 着色前清空旧着色结果。</para>
        /// </summary>
        /// <param name="islandBodyCount">island body 数 (BitSet 容量自动 +1 适配 1-based 索引)</param>
        public void PrepareColoring(int islandBodyCount)
        {
            // +1: 1-based 索引, bit 0 = StaticSentinel (不使用), 实际 body 占 [1..islandBodyCount]
            int bitCapacity = islandBodyCount + 1;

            for (int i = 0; i < OverflowIndex; i++)
            {
                Colors[i].BodySet.Resize(bitCapacity);
                Colors[i].ContactIndices.Clear();
                Colors[i].Joints.Clear();
                if (Colors[i].JointWorkItems.IsCreated)
                    Colors[i].JointWorkItems.Clear();
                if (Colors[i].ContactConstraints.IsCreated)
                    Colors[i].ContactConstraints.Clear();
                if (Colors[i].JointConstraints.IsCreated)
                    Colors[i].JointConstraints.Clear();
            }

            Colors[OverflowIndex].ContactIndices.Clear();
            Colors[OverflowIndex].Joints.Clear();
            if (Colors[OverflowIndex].JointWorkItems.IsCreated)
                Colors[OverflowIndex].JointWorkItems.Clear();
            if (Colors[OverflowIndex].OverflowConstraints.IsCreated)
                Colors[OverflowIndex].OverflowConstraints.Clear();

            ActiveColorCount = 0;
        }

        /// <summary>
        /// 为一个 Contact 约束分配颜色 (First-Fit 算法)。
        /// <para><b>1-based 约定</b>: 调用者必须传入:
        /// <c>localIndex = (simIndex == NullSimIndex) ? StaticSentinel : simIndex - SimStartIndex + 1</c>。
        /// 真实 body 索引范围 [1..SimBodyCount], 0 = StaticSentinel (不标记占用)。</para>
        /// <para>返回分配的颜色索引。若所有 11 色均冲突, 返回 OverflowIndex。</para>
        /// <para>功能: ConstraintPrepare Phase 2 — 遍历 island 内 awake contacts 逐个着色。</para>
        /// </summary>
        /// <param name="localBodyIndexA">1-based island-local body A 索引 (0 = StaticSentinel, 不参与占用)</param>
        /// <param name="localBodyIndexB">1-based island-local body B 索引</param>
        /// <param name="contactId">contact 在 ContactStore 中的 slot ID</param>
        /// <returns>分配的颜色索引 [0..11]</returns>
        public int AssignContactColor(int localBodyIndexA, int localBodyIndexB, int contactId)
        {
            for (int c = 0; c < OverflowIndex; c++)
            {
                ref GraphColor color = ref Colors[c];

                // localIndex == 0 → StaticSentinel: 不检查/不标记 (static body 无写冲突)
                bool conflictA = localBodyIndexA > 0 && color.BodySet.IsSet(localBodyIndexA);
                bool conflictB = localBodyIndexB > 0 && color.BodySet.IsSet(localBodyIndexB);

                if (!conflictA && !conflictB)
                {
                    if (localBodyIndexA > 0) color.BodySet.Set(localBodyIndexA);
                    if (localBodyIndexB > 0) color.BodySet.Set(localBodyIndexB);
                    color.ContactIndices.Add(contactId);

                    if (c >= ActiveColorCount)
                        ActiveColorCount = c + 1;

                    return c;
                }
            }

            Colors[OverflowIndex].ContactIndices.Add(contactId);
            return OverflowIndex;
        }

        /// <summary>
        /// 为一个 Joint 约束分配颜色 (First-Fit, M05 调用)。
        /// <para>逻辑与 AssignContactColor 相同: 标记 body 占用 + 将 joint 插入该颜色的
        /// <see cref="GraphColorJoints"/> (通过 <see cref="GraphColorJoints.AddJointUnsorted"/>)。</para>
        /// <para><b>1-based 约定</b>: 同 <see cref="AssignContactColor"/>。
        /// 调用者传入 1-based local index, 0 = StaticSentinel。</para>
        /// <para>功能: ConstraintPrepare Phase 4 — 遍历 island 内 awake joints 逐个着色。</para>
        /// </summary>
        /// <param name="localBodyIndexA">1-based island-local body A 索引 (0 = StaticSentinel)</param>
        /// <param name="localBodyIndexB">1-based island-local body B 索引</param>
        /// <param name="jointType">关节类型</param>
        /// <param name="poolLocalIndex">关节在对应 per-type pool 中的索引</param>
        /// <returns>分配的颜色索引 [0..11]</returns>
        public int AssignJointColor(int localBodyIndexA, int localBodyIndexB,
                                     JointType jointType, int poolLocalIndex)
        {
            for (int c = 0; c < OverflowIndex; c++)
            {
                ref GraphColor color = ref Colors[c];

                // localIndex == 0 → StaticSentinel: 不检查/不标记
                bool conflictA = localBodyIndexA > 0 && color.BodySet.IsSet(localBodyIndexA);
                bool conflictB = localBodyIndexB > 0 && color.BodySet.IsSet(localBodyIndexB);

                if (!conflictA && !conflictB)
                {
                    if (localBodyIndexA > 0) color.BodySet.Set(localBodyIndexA);
                    if (localBodyIndexB > 0) color.BodySet.Set(localBodyIndexB);
                    color.Joints.AddJointUnsorted(jointType, poolLocalIndex);

                    if (c >= ActiveColorCount)
                        ActiveColorCount = c + 1;

                    return c;
                }
            }

            // Overflow: 超过 11 色, joint 进入溢出桶 (串行求解)
            Colors[OverflowIndex].Joints.AddJointUnsorted(jointType, poolLocalIndex);
            return OverflowIndex;
        }

        /// <summary>
        /// 着色完成后, 对所有颜色的 Joints 执行 CompactByType。
        /// <para>使用 graph 级共享 temp buffer, 避免 stackalloc 栈溢出。</para>
        /// <para>功能: ConstraintPrepare Phase 5 (M05) — 着色完成后调用一次,
        /// 使 GetTypeRange 可正常使用。</para>
        /// </summary>
        public void CompactAllJoints()
        {
            for (int i = 0; i < MaxColorCount; i++)
            {
                if (Colors[i].Joints.Count > 0)
                    Colors[i].Joints.CompactByType(JointCompactTemp);
            }
        }

        /// <summary>
        /// 释放 IslandConstraintGraph 所有原生内存。
        /// <para>功能: PhysicsWorld.Dispose 或 island 销毁时调用。</para>
        /// </summary>
        public void Dispose()
        {
            if (Colors != null)
            {
                for (int i = 0; i < MaxColorCount; i++)
                    Colors[i].Dispose();

                UnsafeUtility.Free(Colors, Allocator.Persistent);
                Colors = null;
            }

            if (JointCompactTemp.IsCreated)
                JointCompactTemp.Dispose();

            ActiveColorCount = 0;
        }
    }
}
