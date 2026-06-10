// ═══════════════════════════════════════════════════════════════════════════════
// BodyColdData.cs
// 计划归属: impl-infra — 基础设施 (Body 冷数据侧表)
// 计划文件: .cursor/plans/ecs_physics_full_v1_3c2cbe30.plan.md
// 对应文档: Docs/Modules/Infrastructure/BodyArchetype.md (Body 侧冷数据)
// 功能概述: Body 冷数据字段索引定义。全部 SoA 字段由 SideStoreBlock (IndexMapped 模式) 管理,
//          per-body 一条记录, 索引 = EntityIndex。
//          包含 island 链表指针、per-body 边链表头、休眠参数、连体碰撞抑制等 (M02/M03A/M05/M06/M07 贡献)。
//          ~88B/body, 10K bodies = 880KB。
// ═══════════════════════════════════════════════════════════════════════════════

namespace CustomECS.Physics
{
    /// <summary>
    /// Body 冷数据 SoA 字段索引常量。通过 SideStoreBlock.GetArray&lt;T&gt;(fieldIndex) 访问。
    /// <para>所有字段由 SideStoreBlock (IndexMapped 模式) 统一管理, 按 EntityIndex 直接索引。</para>
    /// <para>这些字段由 island 管理系统 (M06) 通过链表随机遍历访问,</para>
    /// <para>不适合放入 ECS Chunk (会降低 Chunk 容量且浪费 SIMD 带宽)。</para>
    /// <para>字段贡献: M02 (NoCollideBodyIds), M03A (Island 链表), M05 (LocalCenter), M06 (Sleep/Wake), M04 (MoveEvents)</para>
    /// </summary>
    public static class BodyColdFields
    {
        // ═════════════════ Island Body 双向链表 (M03A/M06) ═════════════════

        /// <summary>所属 island ID (NullIndex=-1 表示 static body 不参与 island)。
        /// <para>功能: M03A 岛屿拓扑 — island body 链表归属标识</para></summary>
        public const int IslandId = 0;

        /// <summary>island body 链表前驱 (-1 = 链表头)。
        /// <para>功能: M03A 岛屿拓扑 — DFS 遍历 / island 合并分裂</para></summary>
        public const int IslandPrev = 1;

        /// <summary>island body 链表后继 (-1 = 链表尾)。
        /// <para>功能: M03A 岛屿拓扑 — DFS 遍历 / island 合并分裂</para></summary>
        public const int IslandNext = 2;

        // ═════════════════ per-body 边链表头 (M06 DFS split) ═════════════════

        /// <summary>contact 边链表头 (contactId &lt;&lt; 1 | edgeIndex, -1 = 无)。
        /// <para>功能: M06 DFS 分裂 — 遍历 body 的所有 contact 边</para></summary>
        public const int HeadContactKey = 3;

        /// <summary>joint 边链表头 (PackedJointRef, -1 = 无)。
        /// <para>功能: M06 DFS 分裂 — 遍历 body 的所有 joint 边</para></summary>
        public const int HeadJointKey = 4;

        /// <summary>该 body 参与的 contact 数。
        /// <para>功能: 快速统计 — DestroyBody / island 管理</para></summary>
        public const int ContactCount = 5;

        /// <summary>该 body 参与的 joint 数。
        /// <para>功能: 快速统计 — DestroyBody / island 管理</para></summary>
        public const int JointCount = 6;

        // ═════════════════ 质心 (M05 Joint + M07 CCD) ═════════════════

        /// <summary>质心相对于 body 原点的本地偏移 X (Q31.32)。
        /// <para>单 Shape: LocalCenter = Shape Centroid; 多 Shape: 合并质心 (MassComputation 重算)。</para>
        /// <para>功能: M05 Joint Prepare — AnchorA = Rot(Q, LocalAnchorA - LocalCenter)</para></summary>
        public const int LocalCenterX = 7;

        /// <summary>质心相对于 body 原点的本地偏移 Y (Q31.32)。
        /// <para>功能: M05 Joint Prepare + M07 CCD Sweep 数据构建</para></summary>
        public const int LocalCenterY = 8;

        // ═════════════════ 休眠参数 (M06) ═════════════════

        /// <summary>累积低速时间 (Q31.32, 秒)。低于阈值时累加, 超速时清零。
        /// <para>功能: M06 休眠判定 — SleepIslandSystem #12 计时器</para></summary>
        public const int SleepTime = 9;

        /// <summary>per-body 休眠速度阈值 (Q31.32)。可覆盖全局 PhysicsSettings.SleepLinearThreshold。
        /// <para>功能: M06 per-body 休眠阈值 — 允许不同 body 有不同的休眠灵敏度</para></summary>
        public const int SleepThreshold = 10;

        // ═════════════════ 标志 + 类型 ═════════════════

        /// <summary>Body 冷数据标志位 (BodyColdFlags)。
        /// <para>功能: M06 标记/休眠开关 / M04 事件开关 / Disable 权威来源</para></summary>
        public const int Flags = 11;

        /// <summary>Body 类型 (BodyType 枚举值, byte)。冗余存储, 消除 island 遍历中的 ECS Chunk 随机访问。
        /// <para>功能: island 链表遍历时避免 EntityStore→Chunk→SoA 2-3 次指针跳转</para></summary>
        public const int ColdBodyType = 12;

        // ═════════════════ 用户数据 ═════════════════

        /// <summary>用户自定义数据 (ulong)。
        /// <para>功能: 用户数据透传 — 游戏逻辑关联数据</para></summary>
        public const int UserData = 13;

        // ═════════════════ 连体碰撞抑制 (M02/M05) ═════════════════

        /// <summary>禁止碰撞的 Body 索引列表 (int4 = 16B, 最多 4 个)。
        /// <para>未使用 slot 填充 -1 (永不匹配)。由 JointStore 维护 (CollideConnected=false 时写入)。</para>
        /// <para>PairFindingJob.EnsureGathered 复制到 CellNarrowBuffer.NoCollideBodyIds,</para>
        /// <para>NarrowPhasePerCellJob.ShouldCollideFullBatch4 执行 SIMD 比较过滤。</para>
        /// <para>功能: M02 NarrowPhase 连体过滤 — 抑制关节连接体间的碰撞</para></summary>
        public const int NoCollideBodyIds = 14;

        // ═════════════════ 字段元数据 ═════════════════

        /// <summary>总字段数 (用于 SideStoreSchema 创建)。</summary>
        public const int FieldCount = 15;

        /// <summary>
        /// 各字段元素大小数组 (字节)。传入 SideStoreSchema.Create 以定义 SoA 布局。
        /// <para>功能: 定义 BodyColdData SoA 字段的内存布局元数据。</para>
        /// <para>字段顺序: IslandId(4) + IslandPrev(4) + IslandNext(4) + HeadContactKey(4) +</para>
        /// <para>HeadJointKey(4) + ContactCount(4) + JointCount(4) + LocalCenterX(8) +</para>
        /// <para>LocalCenterY(8) + SleepTime(8) + SleepThreshold(8) + Flags(1) +</para>
        /// <para>ColdBodyType(1) + UserData(8) + NoCollideBodyIds(16)</para>
        /// <para>总计 ~88B/body (含对齐填充由 SideStoreBlock 处理)</para>
        /// </summary>
        public static readonly int[] ElemSizes = new int[FieldCount]
        {
            sizeof(int),   // 0: IslandId
            sizeof(int),   // 1: IslandPrev
            sizeof(int),   // 2: IslandNext
            sizeof(int),   // 3: HeadContactKey
            sizeof(int),   // 4: HeadJointKey
            sizeof(int),   // 5: ContactCount
            sizeof(int),   // 6: JointCount
            sizeof(long),  // 7: LocalCenterX
            sizeof(long),  // 8: LocalCenterY
            sizeof(long),  // 9: SleepTime
            sizeof(long),  // 10: SleepThreshold
            sizeof(byte),  // 11: Flags
            sizeof(byte),  // 12: ColdBodyType
            sizeof(ulong), // 13: UserData
            16,            // 14: NoCollideBodyIds (int4 = 4 × sizeof(int))
        };
    }
}
