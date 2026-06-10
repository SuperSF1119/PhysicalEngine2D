// ═══════════════════════════════════════════════════════════════════════════════
// JointStore.cs
// 计划归属: impl-m05 — M05 关节约束 + impl-infra 物理侧表骨架
// 计划文件: c:\Users\Administrator\.cursor\plans\ecs_physics_full_v1_3c2cbe30.plan.md
//           (§三层数据架构 JointStore、§目录结构 Stores/JointStore.cs、§实现顺序 M05)
// 对应文档: Docs/Modules/Infrastructure/JointStore.md
//           Docs/Modules/M05/JointTypes.md
// 功能概述: 7 × Per-Type FreeList SideStoreBlock + 全局扁平 JointGlobalBlock
//          (Island/DFS 边链表与 M03A IslandGraph 约定的 jointId 下标一致) +
//          AwakeJointRefs 密集列表缓冲区。本阶段完成数据容器与 Island 指针接入;
//          Allocate/链式维护/求解器写入在后续子步骤实现。
// ═══════════════════════════════════════════════════════════════════════════════

using System;
using System.Runtime.CompilerServices;
using Unity.Burst;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using CustomECS;

namespace CustomECS.Physics
{
    // ╔═══════════════════════════════════════════════════════════════════════╗
    // ║ JointGlobalFields — 全局关节岛图 + 边链表 SoA (扁平 jointId)        ║
    // ║ 计划: impl-m05 — M05; 被 M03A IslandGraph / IslandSystem 消费       ║
    // ║ 文档: JointStore.md §JointStore 顶层结构 / Island 集成               ║
    // ║ 功能: 提供与 ContactStore 对称的 EdgeBodies/EdgeNextKeys/Island*   ║
    // ║      列, 下标即为 IslandStore.LinkJoint 的 jointId。                 ║
    // ╚═══════════════════════════════════════════════════════════════════════╝

    /// <summary>
    /// 全局关节行 SoA 字段索引。对应独立 <see cref="SideStoreBlock"/> (非各类型池内字段),
    /// 解决 7 池并行时 Island 需单一扁平 <c>jointId</c> 的问题。
    /// <para>功能: IslandSystem 将本块指针交给 <see cref="IslandGraph"/>,
    /// 与 <see cref="BodyColdData.HeadJointKey"/> 编码 <c>jointId&lt;&lt;1|edge</c> 一致。</para>
    /// </summary>
    public static class JointGlobalFields
    {
        /// <summary>
        /// 两端 Body 的 EntityIndex [jointId*2+0]=A, [jointId*2+1]=B (int×2, 8B)。
        /// <para>功能: DFS 连通分量遍历取对端 body。</para>
        /// </summary>
        public const int EdgeBodies = 0;

        /// <summary>
        /// per-body 关节边链表 next key [jointId*2+edge] (int×2, 8B)。
        /// <para>功能: 沿 BodyCold HeadJointKey 链表前进; 编码同 Contact 的 contactKey。</para>
        /// </summary>
        public const int EdgeNextKeys = 1;

        /// <summary>Island 关节链表前驱 (int, 4B)。<para>功能: Merge/Split 链表拼接。</para></summary>
        public const int IslandPrev = 2;

        /// <summary>Island 关节链表后继 (int, 4B)。<para>功能: Merge/Split 链表拼接。</para></summary>
        public const int IslandNext = 3;

        /// <summary>所属 IslandId (int, 4B)。<para>功能: 迁移时比对 src/dst island。</para></summary>
        public const int IslandId = 4;

        /// <summary>
        /// 图着色颜色下标 (int, 4B)。<para>功能: M03B ConstraintPrepare 写入; 求解批处理分组。</para>
        /// </summary>
        public const int ColorIndex = 5;

        /// <summary>
        /// 着色桶内局部下标 (int, 4B)。<para>功能: 约束图构建阶段辅助排序/去重。</para>
        /// </summary>
        public const int LocalGraphIndex = 6;

        /// <summary>
        /// 关节类型 (int 存 <see cref="JointType"/>, 4B)。<para>功能: 从全局行反查 Per-Type Pool。</para>
        /// </summary>
        public const int PoolJointType = 7;

        /// <summary>
        /// 对应类型池内 SoA 下标 (int, 4B)。<para>功能: 与 <see cref="PackedJointRef.PoolLocalIndex"/> 对齐。</para>
        /// </summary>
        public const int PoolLocalIndex = 8;

        /// <summary>
        /// Prepare 阶段记录的 Body A 质量版本快照 (int 承载 ushort 值; -1 = 尚未与本帧对齐)。
        /// <para>功能: 与 PhysicsWorld.BodyMassRevisions 比对, 触发关节冲量/有效质量缓存失效。</para>
        /// </summary>
        public const int MassRevisionSnapA = 9;

        /// <summary>
        /// Body B 侧质量版本快照, 语义同 <see cref="MassRevisionSnapA"/>。
        /// </summary>
        public const int MassRevisionSnapB = 10;

        /// <summary>SetIndex (byte, 1B per slot)。M06 贡献: Sleep/Wake 时标记 AwakeSet(2) / SleepingSet(3)。
        /// <para>PrepareColoring 仅对 SetIndex == AwakeSet(2) 的 joint 着色 (跳过 sleeping)。</para>
        /// <para>创建时初始化为 AwakeSetIndex(2)。休眠时设为 SleepingSetIndex(3)。唤醒时恢复 AwakeSetIndex(2)。</para>
        /// <para>功能: M06 休眠/唤醒 — joint 状态标记 (不迁移数据, 只翻标记)。</para></summary>
        public const int SetIndex = 11;

        /// <summary>本块用户字段个数 (不含 SideStore 系统列)。</summary>
        public const int FieldCount = 12;

        /// <summary>
        /// 各列元素字节跨度, 传入 <see cref="SideStoreSchema.Create"/>。
        /// <para>功能: 注册 JointGlobalBlock 的 Schema (FreeList + HasSystemFields)。</para>
        /// </summary>
        public static readonly int[] ElemSizes = new int[FieldCount]
        {
            sizeof(int) * 2,    // 0: EdgeBodies (int×2, 8B)
            sizeof(int) * 2,    // 1: EdgeNextKeys (int×2, 8B)
            sizeof(int),        // 2: IslandPrev
            sizeof(int),        // 3: IslandNext
            sizeof(int),        // 4: IslandId
            sizeof(int),        // 5: ColorIndex
            sizeof(int),        // 6: LocalGraphIndex
            sizeof(int),        // 7: PoolJointType
            sizeof(int),        // 8: PoolLocalIndex
            sizeof(int),        // 9: MassRevisionSnapA
            sizeof(int),        // 10: MassRevisionSnapB
            sizeof(byte),       // 11: SetIndex (M06: AwakeSet=2 / SleepingSet=3)
        };
    }

    // ╔═══════════════════════════════════════════════════════════════════════╗
    // ║ JointPoolCommonFields — 各类型池公共前缀列下标                      ║
    // ║ 计划: impl-m05 — M05 Per-Type Pool                                  ║
    // ║ 文档: JointStore.md §Per-Type SoA                                   ║
    // ║ 功能: 七种池在列 0..5 使用相同语义, 便于泛化辅助函数与未来 SIMD 打包 ║
    // ╚═══════════════════════════════════════════════════════════════════════╝

    /// <summary>
    /// 七种关节 SideStoreBlock 共享的公共 SoA 列下标 (列顺序与各 <c>*JointFields.ElemSizes</c> 前缀一致)。
    /// <para>功能: CreateJoint / Prepare 阶段统一读写元数据。</para>
    /// </summary>
    public static class JointPoolCommonFields
    {
        /// <summary>Body A 句柄原始位型 (long, 8B)。<para>功能: 公共 API 与缓存刷新。</para></summary>
        public const int BodyHandleA = 0;

        /// <summary>Body B 句柄原始位型 (long, 8B)。<para>功能: 公共 API 与缓存刷新。</para></summary>
        public const int BodyHandleB = 1;

        /// <summary>Body A EntityIndex (int, 4B)。<para>功能: 快速索引 EntityStore / MassRevision。</para></summary>
        public const int BodyEntityIdxA = 2;

        /// <summary>Body B EntityIndex (int, 4B)。<para>功能: 同上。</para></summary>
        public const int BodyEntityIdxB = 3;

        /// <summary>标志位 (int, 4B): CollideConnected / Enabled 等。<para>功能: 过滤与生命周期。</para></summary>
        public const int Flags = 4;

        /// <summary>
        /// 指向 <see cref="JointGlobalFields"/> 行的扁平 jointId (int, 4B)。
        /// <para>功能: 从类型池行定位全局岛图行; 与 IslandGraph 中 jointId 一致。</para>
        /// </summary>
        public const int IslandGraphSlot = 5;

        /// <summary>公共前缀列数。</summary>
        public const int FieldCount = 6;
    }

    /// <summary>
    /// 内部工具: 生成「公共 6 列 + N 列 long」的 ElemSizes 数组。
    /// <para>功能: 减少七种类型重复样板, 保证前缀字节布局一致。</para>
    /// </summary>
    internal static class JointElemSizesBuilder
    {
        /// <summary>
        /// 构造公共前缀 + 追加 <paramref name="extraLongColumns"/> 个 FP/Q31 列 (各 8B)。
        /// <para>功能: 初始化各关节 Schema 的列宽数组。</para>
        /// </summary>
        /// <param name="extraLongColumns">类型特有 long 列数量 (占位供后续 M05 求解列填充)</param>
        /// <returns>新分配的数组 (静态字段缓存引用)</returns>
        internal static int[] CommonPlusLongs(int extraLongColumns)
        {
            int n = JointPoolCommonFields.FieldCount + extraLongColumns;
            var sizes = new int[n];
            sizes[JointPoolCommonFields.BodyHandleA] = sizeof(long);
            sizes[JointPoolCommonFields.BodyHandleB] = sizeof(long);
            sizes[JointPoolCommonFields.BodyEntityIdxA] = sizeof(int);
            sizes[JointPoolCommonFields.BodyEntityIdxB] = sizeof(int);
            sizes[JointPoolCommonFields.Flags] = sizeof(int);
            sizes[JointPoolCommonFields.IslandGraphSlot] = sizeof(int);
            for (int i = JointPoolCommonFields.FieldCount; i < n; i++)
                sizes[i] = sizeof(long);
            return sizes;
        }
    }

    // ─── Per-Type 字段元数据 (列数 = 公共前缀 + 占位 long 列; 后续子步骤替换为精确定义列) ───

    /// <summary>
    /// Distance 关节池 SoA 元数据。
    /// <para>计划: impl-m05 — M05。</para>
    /// <para>文档: Docs/Modules/M05/JointTypes.md §DistanceJointSoA。</para>
    /// <para>功能: Schema 元素大小列表 — 约束准备/软弹簧/距离极限等列占位。</para>
    /// </summary>
    public static class DistanceJointFields
    {
        /// <summary>首个类型特有列下标 (=公共列数)。</summary>
        public const int FirstTypeSpecific = JointPoolCommonFields.FieldCount;

        /// <summary>总列数 (公共 6 + Distance 特有 24 列 long)。</summary>
        public const int FieldCount = JointPoolCommonFields.FieldCount + 24;

        /// <summary>各列元素字节大小 (传入 SideStoreSchema)。</summary>
        public static readonly int[] ElemSizes = JointElemSizesBuilder.CommonPlusLongs(24);
    }

    /// <summary>
    /// Revolute 关节池 SoA 元数据。
    /// <para>计划: impl-m05 — M05。</para>
    /// <para>文档: Docs/Modules/M05/JointTypes.md §RevoluteJointSoA。</para>
    /// <para>功能: 角弹簧/极限/马达 + 2D 线性锚点约束全列。</para>
    /// </summary>
    public static class RevoluteJointFields
    {
        /// <summary>首个类型特有列下标。</summary>
        public const int FirstTypeSpecific = JointPoolCommonFields.FieldCount;

        /// <summary>总列数 (公共 6 + Revolute 特有 32 列 long)。</summary>
        public const int FieldCount = JointPoolCommonFields.FieldCount + 32;

        /// <summary>各列元素字节大小。</summary>
        public static readonly int[] ElemSizes = JointElemSizesBuilder.CommonPlusLongs(32);
    }

    /// <summary>
    /// Prismatic 关节池 SoA 元数据。
    /// <para>计划: impl-m05 — M05。</para>
    /// <para>文档: Docs/Modules/M05/JointTypes.md §PrismaticJointSoA。</para>
    /// <para>功能: 轴向弹簧/极限/马达 + 垂直+角度 2x2 联合约束全列。</para>
    /// </summary>
    public static class PrismaticJointFields
    {
        /// <summary>首个类型特有列下标。</summary>
        public const int FirstTypeSpecific = JointPoolCommonFields.FieldCount;

        /// <summary>总列数 (公共 6 + Prismatic 特有 35 列 long)。</summary>
        public const int FieldCount = JointPoolCommonFields.FieldCount + 35;

        /// <summary>各列元素字节大小。</summary>
        public static readonly int[] ElemSizes = JointElemSizesBuilder.CommonPlusLongs(35);
    }

    /// <summary>
    /// Weld 关节池 SoA 元数据。
    /// <para>计划: impl-m05 — M05。</para>
    /// <para>文档: Docs/Modules/M05/JointTypes.md。</para>
    /// <para>功能: 线性/角度可配 Softness + 2x2 耦合约束全列。</para>
    /// </summary>
    public static class WeldJointFields
    {
        /// <summary>首个类型特有列下标。</summary>
        public const int FirstTypeSpecific = JointPoolCommonFields.FieldCount;

        /// <summary>总列数 (公共 6 + Weld 特有 26 列 long)。</summary>
        public const int FieldCount = JointPoolCommonFields.FieldCount + 26;

        /// <summary>各列元素字节大小。</summary>
        public static readonly int[] ElemSizes = JointElemSizesBuilder.CommonPlusLongs(26);
    }

    /// <summary>
    /// Wheel 关节池 SoA 元数据。
    /// <para>计划: impl-m05 — M05。</para>
    /// <para>文档: Docs/Modules/M05/JointTypes.md。</para>
    /// <para>功能: 悬架弹簧 + 旋转马达 + 轴向限制 + 垂直约束全列。</para>
    /// </summary>
    public static class WheelJointFields
    {
        /// <summary>首个类型特有列下标。</summary>
        public const int FirstTypeSpecific = JointPoolCommonFields.FieldCount;

        /// <summary>总列数 (公共 6 + Wheel 特有 34 列 long)。</summary>
        public const int FieldCount = JointPoolCommonFields.FieldCount + 34;

        /// <summary>各列元素字节大小。</summary>
        public static readonly int[] ElemSizes = JointElemSizesBuilder.CommonPlusLongs(34);
    }

    /// <summary>
    /// Motor 关节池 SoA 元数据。
    /// <para>计划: impl-m05 — M05。</para>
    /// <para>文档: Docs/Modules/M05/JointTypes.md。</para>
    /// <para>功能: 线性+角度偏移位置驱动 + 力/扭矩限制全列。</para>
    /// </summary>
    public static class MotorJointFields
    {
        /// <summary>首个类型特有列下标。</summary>
        public const int FirstTypeSpecific = JointPoolCommonFields.FieldCount;

        /// <summary>总列数 (公共 6 + Motor 特有 20 列 long, 列 6..25)。</summary>
        public const int FieldCount = JointPoolCommonFields.FieldCount + 20;

        /// <summary>各列元素字节大小。</summary>
        public static readonly int[] ElemSizes = JointElemSizesBuilder.CommonPlusLongs(20);
    }

    /// <summary>
    /// Mouse 关节池 SoA 元数据。
    /// <para>计划: impl-m05 — M05。</para>
    /// <para>文档: Docs/Modules/M05/JointTypes.md。</para>
    /// <para>功能: 单 body 弹簧拖拽 + 角阻尼 + 力限制全列。</para>
    /// </summary>
    public static class MouseJointFields
    {
        /// <summary>首个类型特有列下标。</summary>
        public const int FirstTypeSpecific = JointPoolCommonFields.FieldCount;

        /// <summary>总列数 (公共 6 + Mouse 特有 23 列 long, 列 6..28)。</summary>
        public const int FieldCount = JointPoolCommonFields.FieldCount + 23;

        /// <summary>各列元素字节大小。</summary>
        public static readonly int[] ElemSizes = JointElemSizesBuilder.CommonPlusLongs(23);
    }

    // ═══════════════════════════════════════════════════════════════════════════════
    //  JointUserFlags — 关节公共 Flags 列 (JointPoolCommonFields.Flags, int)
    //  计划: impl-m05 — M05
    //  计划文件: c:\Users\Administrator\.cursor\plans\ecs_physics_full_v1_3c2cbe30.plan.md
    //  功能: CreateJoint 写入, NarrowPhase/CollisionFilter 读取 CollideConnected 等。
    // ═══════════════════════════════════════════════════════════════════════════════

    /// <summary>
    /// 关节用户标志位, 存储在 <see cref="JointPoolCommonFields.Flags"/> (int 列)。
    /// <para>功能: 启用/禁用关节与连体碰撞策略。</para>
    /// </summary>
    [Flags]
    public enum JointUserFlags : int
    {
        /// <summary>无标志。</summary>
        None = 0,
        /// <summary>关节参与求解 (清除则跳过 Prepare/Solve)。</summary>
        Enabled = 1 << 0,
        /// <summary>为 false 时写入 BodyCold NoCollideBodyIds 抑制与另一体的碰撞。</summary>
        CollideConnected = 1 << 1,
    }

    /// <summary>
    /// Distance 关节配置位 (写入 <see cref="DistanceJointColumns.ConfigFlags"/> 列, long 承载 int 位型)。
    /// <para>功能: Prepare/Solve 区分弹簧/极限与纯刚性等式。</para>
    /// </summary>
    [Flags]
    public enum DistanceJointConfig : int
    {
        /// <summary>无扩展。</summary>
        None = 0,
        /// <summary>沿轴软弹簧 (Hertz/DampingRatio → Prepare 写 Softness 三列)。</summary>
        EnableSpring = 1 << 0,
        /// <summary>启用 MinLength/MaxLength 不等式极限。</summary>
        EnableLimit = 1 << 1,
    }

    /// <summary>
    /// Distance 关节 Per-Type SoA 中类型特有列下标 (列元素均为 long, Q31.32 或原始位型)。
    /// <para>计划: impl-m05 — M05。</para>
    /// <para>文档: Docs/Modules/M05/JointTypes.md §DistanceJointSoA。</para>
    /// <para>功能: Prepare/Solve 通过列下标读写, 避免魔法数。</para>
    /// </summary>
    public static class DistanceJointColumns
    {
        /// <summary>局部锚点 A.X (相对 body 原点, Q31.32)。</summary>
        public const int LocalAnchorAX = 6;
        /// <summary>局部锚点 A.Y。</summary>
        public const int LocalAnchorAY = 7;
        /// <summary>局部锚点 B.X。</summary>
        public const int LocalAnchorBX = 8;
        /// <summary>局部锚点 B.Y。</summary>
        public const int LocalAnchorBY = 9;
        /// <summary>目标长度 (Q31.32)。</summary>
        public const int Length = 10;
        /// <summary>累积标量冲量 (暖启动 / 写回)。</summary>
        public const int Impulse = 11;
        /// <summary>世界锚点 A.X (Prepare 写)。</summary>
        public const int WorldAnchorAX = 12;
        /// <summary>世界锚点 A.Y。</summary>
        public const int WorldAnchorAY = 13;
        /// <summary>世界锚点 B.X。</summary>
        public const int WorldAnchorBX = 14;
        /// <summary>世界锚点 B.Y。</summary>
        public const int WorldAnchorBY = 15;
        /// <summary>单位方向 U.X (B→A 分离方向归一化)。</summary>
        public const int Ux = 16;
        /// <summary>单位方向 U.Y。</summary>
        public const int Uy = 17;
        /// <summary>有效质量逆 1/K (Q31.32)。</summary>
        public const int EffectiveMassInv = 18;
        /// <summary>Baumgarte 偏置缓存 (可选; 主路径在 Solve 按当前弧长重算)。</summary>
        public const int Bias = 19;
        /// <summary>距离下限 (Q31.32), <see cref="DistanceJointConfig.EnableLimit"/> 时有效。</summary>
        public const int MinLength = 20;
        /// <summary>距离上限 (Q31.32)。</summary>
        public const int MaxLength = 21;
        /// <summary>弹簧频率 Hz (0 则退化为刚性等式)。</summary>
        public const int Hertz = 22;
        /// <summary>弹簧阻尼比 (通常 0.5~1)。</summary>
        public const int DampingRatio = 23;
        /// <summary>弹簧 Softness.BiasRate (Prepare 由 Hertz/Damping 与子步 h 写入)。</summary>
        public const int SoftBiasRate = 24;
        /// <summary>弹簧 Softness.MassScale。</summary>
        public const int SoftMassScale = 25;
        /// <summary>弹簧 Softness.ImpulseScale。</summary>
        public const int SoftImpulseScale = 26;
        /// <summary><see cref="DistanceJointConfig"/> 位型 (long 存 int)。</summary>
        public const int ConfigFlags = 27;
        /// <summary>下限不等式累积冲量 (≥0)。</summary>
        public const int ImpulseLower = 28;
        /// <summary>上限不等式累积冲量 (≥0)。</summary>
        public const int ImpulseUpper = 29;
    }

    /// <summary>
    /// Revolute 关节类型特有列: 2D 线性锚点约束 + 角弹簧/马达/极限。
    /// <para>功能: Prepare/WarmStart/Solve — 完整铰链约束 (4 块顺序叠加)。</para>
    /// </summary>
    public static class RevoluteJointColumns
    {
        // ═══ 配置 ═══
        public const int LocalAnchorAX = 6;
        public const int LocalAnchorAY = 7;
        public const int LocalAnchorBX = 8;
        public const int LocalAnchorBY = 9;
        public const int RefAngle = 10;
        public const int LowerAngle = 11;
        public const int UpperAngle = 12;
        public const int MotorSpeed = 13;
        public const int MaxMotorTorque = 14;
        public const int Hertz = 15;
        public const int DampingRatio = 16;
        public const int EnableSpring = 17;
        public const int EnableLimit = 18;
        public const int EnableMotor = 19;
        // ═══ Prepare 缓存 ═══
        public const int AnchorAX = 20;
        public const int AnchorAY = 21;
        public const int AnchorBX = 22;
        public const int AnchorBY = 23;
        public const int DeltaCenterX = 24;
        public const int DeltaCenterY = 25;
        public const int DeltaAngle = 26;
        public const int AxialMass = 27;
        public const int SpringSoftBias = 28;
        public const int SpringSoftMassScale = 29;
        public const int SpringSoftImpulseScale = 30;
        // ═══ 冲量 ═══
        public const int ImpulseX = 31;
        public const int ImpulseY = 32;
        public const int SpringImpulse = 33;
        public const int MotorImpulse = 34;
        public const int LowerImpulse = 35;
        public const int UpperImpulse = 36;
        // 注: FieldCount = 6 + 32 = 38 → 使用索引 6~37
    }

    /// <summary>
    /// Prismatic 关节类型特有列: 轴向弹簧/马达/极限 + 垂直+角度 2x2 联合约束。
    /// <para>功能: Prepare/WarmStart/Solve — 完整棱柱约束 (4 块顺序叠加)。</para>
    /// </summary>
    public static class PrismaticJointColumns
    {
        // ═══ 配置 ═══
        public const int LocalAxisX = 6;
        public const int LocalAxisY = 7;
        public const int LocalAnchorAX = 8;
        public const int LocalAnchorAY = 9;
        public const int LocalAnchorBX = 10;
        public const int LocalAnchorBY = 11;
        public const int ReferenceAngle = 12;
        public const int LowerTranslation = 13;
        public const int UpperTranslation = 14;
        public const int MotorSpeed = 15;
        public const int MaxMotorForce = 16;
        public const int Hertz = 17;
        public const int DampingRatio = 18;
        public const int EnableSpring = 19;
        public const int EnableLimit = 20;
        public const int EnableMotor = 21;
        // ═══ Prepare 缓存 ═══
        public const int AnchorAX = 22;
        public const int AnchorAY = 23;
        public const int AnchorBX = 24;
        public const int AnchorBY = 25;
        public const int AxisAX = 26;
        public const int AxisAY = 27;
        public const int DeltaCenterX = 28;
        public const int DeltaCenterY = 29;
        public const int DeltaAngle = 30;
        public const int AxialMass = 31;
        public const int SpringSoftBias = 32;
        public const int SpringSoftMassScale = 33;
        public const int SpringSoftImpulseScale = 34;
        public const int Ux = AxisAX;
        public const int Uy = AxisAY;
        public const int InvK = AxialMass;
        public const int Bias = SpringSoftBias;
        // ═══ 冲量 ═══
        public const int ImpulseX = 35;
        public const int ImpulseY = 36;
        public const int SpringImpulse = 37;
        public const int MotorImpulse = 38;
        public const int LowerImpulse = 39;
        public const int UpperImpulse = 40;
        // 注: FieldCount = 6 + 35 = 41 → 使用索引 6~40
    }

    /// <summary>
    /// Weld 关节类型特有列: 线性/角度可配 Softness + 2x2 耦合线性约束 + 角约束。
    /// <para>功能: Prepare/WarmStart/Solve — 刚性或柔性焊接约束。</para>
    /// </summary>
    public static class WeldJointColumns
    {
        // ═══ 配置 ═══
        public const int LocalAnchorAX = 6;
        public const int LocalAnchorAY = 7;
        public const int LocalAnchorBX = 8;
        public const int LocalAnchorBY = 9;
        public const int RefAngle = 10;
        public const int LinearHertz = 11;
        public const int LinearDampingRatio = 12;
        public const int AngularHertz = 13;
        public const int AngularDampingRatio = 14;
        // ═══ Prepare 缓存 ═══
        public const int AnchorAX = 15;
        public const int AnchorAY = 16;
        public const int AnchorBX = 17;
        public const int AnchorBY = 18;
        public const int DeltaCenterX = 19;
        public const int DeltaCenterY = 20;
        public const int DeltaAngle = 21;
        public const int AxialMass = 22;
        public const int LinSoftBias = 23;
        public const int LinSoftMassScale = 24;
        public const int LinSoftImpulseScale = 25;
        public const int AngSoftBias = 26;
        public const int AngSoftMassScale = 27;
        public const int AngSoftImpulseScale = 28;
        // ═══ 冲量 ═══
        public const int ImpulseX = 29;
        public const int ImpulseY = 30;
        public const int ImpulseA = 31;
        // 注: FieldCount = 6 + 26 = 32 → 使用索引 6~31
    }

    /// <summary>
    /// Wheel 关节类型特有列: 悬架弹簧 + 旋转马达 + 轴向限制 + 垂直约束 (无角度锁)。
    /// <para>功能: Prepare/WarmStart/Solve — 4 块: motor, spring, limit, perp。</para>
    /// </summary>
    public static class WheelJointColumns
    {
        // ═══ 配置 ═══
        public const int LocalSuspensionAxisX = 6;
        public const int LocalSuspensionAxisY = 7;
        public const int LocalAnchorAX = 8;
        public const int LocalAnchorAY = 9;
        public const int LocalAnchorBX = 10;
        public const int LocalAnchorBY = 11;
        public const int Hertz = 12;
        public const int DampingRatio = 13;
        public const int MotorSpeed = 14;
        public const int MaxMotorTorque = 15;
        public const int LowerTranslation = 16;
        public const int UpperTranslation = 17;
        public const int EnableSpring = 18;
        public const int EnableLimit = 19;
        public const int EnableMotor = 20;
        // ═══ Prepare 缓存 ═══
        public const int AnchorAX = 21;
        public const int AnchorAY = 22;
        public const int AnchorBX = 23;
        public const int AnchorBY = 24;
        public const int AxisAX = 25;
        public const int AxisAY = 26;
        public const int DeltaCenterX = 27;
        public const int DeltaCenterY = 28;
        public const int AxialMass = 29;
        public const int MotorMass = 30;
        public const int SpringSoftBias = 31;
        public const int SpringSoftMassScale = 32;
        public const int SpringSoftImpulseScale = 33;
        // ═══ 冲量 ═══
        public const int PerpImpulse = 34;
        public const int SpringImpulse = 35;
        public const int MotorImpulse = 36;
        public const int LowerImpulse = 37;
        public const int UpperImpulse = 38;
        // 注: FieldCount = 6 + 34 = 40 → 使用索引 6~39, 最高使用 38
    }

    /// <summary>
    /// Motor 关节类型特有列: 线性+角度位置偏移驱动 + 力/扭矩限制。
    /// <para>功能: Prepare/WarmStart/Solve — 位置级别 2D 线性+角度驱动。</para>
    /// </summary>
    public static class MotorJointColumns
    {
        // ═══ 配置 ═══
        public const int LinearOffsetX = 6;
        public const int LinearOffsetY = 7;
        public const int AngularOffset = 8;
        public const int MaxForce = 9;
        public const int MaxTorque = 10;
        public const int CorrectionFactor = 11;
        // ═══ Prepare 缓存 ═══
        public const int AnchorAX = 12;
        public const int AnchorAY = 13;
        public const int AnchorBX = 14;
        public const int AnchorBY = 15;
        public const int DeltaCenterX = 16;
        public const int DeltaCenterY = 17;
        public const int DeltaAngle = 18;
        public const int AngularMass = 19;
        public const int LinearMassXX = 20;
        public const int LinearMassXY = 21;
        public const int LinearMassYY = 22;
        // ═══ 冲量 ═══
        public const int LinearImpulseX = 23;
        public const int LinearImpulseY = 24;
        public const int AngularImpulse = 25;
        // 注: FieldCount = 6 + 20 = 26 → 使用索引 6~25
    }

    /// <summary>
    /// Mouse 关节类型特有列: 单 body (BodyB) 弹簧拖拽 + 角阻尼 + 力限制。
    /// <para>功能: Prepare/WarmStart/Solve — bodyB-only 2D 弹簧约束。</para>
    /// </summary>
    public static class MouseJointColumns
    {
        // ═══ 配置 ═══
        public const int TargetWorldX = 6;
        public const int TargetWorldY = 7;
        public const int LocalAnchorBX = 8;
        public const int LocalAnchorBY = 9;
        public const int Hertz = 10;
        public const int DampingRatio = 11;
        public const int MaxForce = 12;
        // ═══ Prepare 缓存 ═══
        public const int AnchorBX = 13;
        public const int AnchorBY = 14;
        public const int DeltaCenterX = 15;
        public const int DeltaCenterY = 16;
        public const int LinearMassXX = 17;
        public const int LinearMassXY = 18;
        public const int LinearMassYY = 19;
        public const int LinSoftBias = 20;
        public const int LinSoftMassScale = 21;
        public const int LinSoftImpulseScale = 22;
        public const int AngSoftBias = 23;
        public const int AngSoftMassScale = 24;
        public const int AngSoftImpulseScale = 25;
        // ═══ 冲量 ═══
        public const int ImpulseX = 26;
        public const int ImpulseY = 27;
        public const int AngularImpulse = 28;
        // 注: FieldCount = 6 + 23 = 29 → 使用索引 6~28
    }

    // ╔═══════════════════════════════════════════════════════════════════════╗
    // ║ JointStore — 顶层关节容器                                          ║
    // ║ 计划: impl-m05 — M05                                                ║
    // ║ 文档: JointStore.md                                                 ║
    // ║ 功能: 持有 GlobalJointBlock + 7 Pool + Awake 列表; Create/Dispose   ║
    // ╚═══════════════════════════════════════════════════════════════════════╝

    /// <summary>
    /// 关节存储容器 (对标 Box2D v3 JointArray + 全局岛图扁平化)。
    /// <para>功能: 为 M03A IslandGraph 提供与 Contact 对称的 joint 边/岛 SoA;
    /// 为 M03B/M05 求解准备 Per-Type 连续列; AwakeJointRefs 供 ConstraintPrepare 枚举。</para>
    /// </summary>
    public unsafe struct JointStore : IDisposable
    {
        /// <summary>
        /// 类型池个数 (= <see cref="JointType"/> 可枚举成员数)。
        /// <para>功能: 与 PhysicsWorld 中 7 份 Schema 一一对应。</para>
        /// </summary>
        public const int PoolCount = 7;

        /// <summary>
        /// 全局关节岛图 + 边链表 (扁平 jointId)。
        /// <para>功能: IslandSystem / IslandGraph 读写 IslandPrev/Next/Id 与 EdgeBodies。</para>
        /// </summary>
        public SideStoreBlock GlobalJointBlock;

        /// <summary>Distance 类型池。</summary>
        public SideStoreBlock DistancePool;

        /// <summary>Revolute 类型池。</summary>
        public SideStoreBlock RevolutePool;

        /// <summary>Prismatic 类型池。</summary>
        public SideStoreBlock PrismaticPool;

        /// <summary>Weld 类型池。</summary>
        public SideStoreBlock WeldPool;

        /// <summary>Wheel 类型池。</summary>
        public SideStoreBlock WheelPool;

        /// <summary>Motor 类型池。</summary>
        public SideStoreBlock MotorPool;

        /// <summary>Mouse 类型池。</summary>
        public SideStoreBlock MousePool;

        /// <summary>
        /// Awake 关节密集列表 (PackedJointRef)。
        /// <para>功能: #05 ConstraintPrepare 线性枚举 (后续子步骤写入/维护)。</para>
        /// </summary>
        [NativeDisableUnsafePtrRestriction]
        public PackedJointRef* AwakeJointRefs;

        /// <summary>
        /// 与 <see cref="AwakeJointRefs"/> 同长度的并行表: 第 i 项的全局扁平 jointId (gid)。
        /// <para>功能: Awake 列表 swap-remove 时写回被移动 joint 的 <see cref="JointToAwakePos"/>。</para>
        /// </summary>
        [NativeDisableUnsafePtrRestriction]
        public int* AwakeJointGlobalIds;

        /// <summary>
        /// 全局 jointId(gid) → 当前在 <see cref="AwakeJointRefs"/> 中的下标; 不在本帧 Awake 枚举内则为 -1。
        /// <para>功能: DestroyJoint 稠密删 O(1); 与每帧 <see cref="RebuildAwakeJointRefsFromAwakeIslands"/> 全量重建二选一可并存。</para>
        /// </summary>
        [NativeDisableUnsafePtrRestriction]
        public int* JointToAwakePos;

        /// <summary>当前 Awake 关节数量。</summary>
        public int AwakeCount;

        /// <summary><see cref="AwakeJointRefs"/> 分配容量。</summary>
        public int AwakeCapacity;

        /// <summary>
        /// 无向体对 (EntityIndex min,max) 的连体碰撞抑制引用计数表 (与 CollideConnected=false 关节一一对应)。
        /// <para>功能: 多关节同对 / 多对并存时维护 BodyCold.NoCollideBodyIds 与 refcount 一致。</para>
        /// </summary>
        [NativeDisableUnsafePtrRestriction]
        public ulong* NoCollidePairKeys;

        /// <summary>与 <see cref="NoCollidePairKeys"/> 同行的引用计数 (≥1 表示仍有至少一条关节要求抑制该对)。</summary>
        [NativeDisableUnsafePtrRestriction]
        public int* NoCollidePairRefCounts;

        /// <summary>已占用行数 (稠密数组前缀)。</summary>
        public int NoCollidePairEntryCount;

        /// <summary><see cref="NoCollidePairKeys"/> 分配容量。</summary>
        public int NoCollidePairEntryCapacity;

        /// <summary>
        /// 创建 JointStore: GlobalJointBlock + 7 × Pool + Awake 缓冲。
        /// <para>功能: PhysicsWorld.Create 第 6 步 — 初始化全部关节侧表与岛图 SoA。</para>
        /// </summary>
        /// <param name="allocator">EcsWorld 统一 ChunkAllocator 指针</param>
        /// <param name="jointGlobalSchema">全局关节块 Schema 指针</param>
        /// <param name="distanceSchema">Distance 池 Schema</param>
        /// <param name="revoluteSchema">Revolute 池 Schema</param>
        /// <param name="prismaticSchema">Prismatic 池 Schema</param>
        /// <param name="weldSchema">Weld 池 Schema</param>
        /// <param name="wheelSchema">Wheel 池 Schema</param>
        /// <param name="motorSchema">Motor 池 Schema</param>
        /// <param name="mouseSchema">Mouse 池 Schema</param>
        /// <param name="initialCapacityPerType">单类型池初始容量 (全局块容量 = max(256, 7×该值))</param>
        /// <returns>初始化后的存储</returns>
        public static JointStore Create(
            ChunkAllocator* allocator,
            SideStoreSchema* jointGlobalSchema,
            SideStoreSchema* distanceSchema,
            SideStoreSchema* revoluteSchema,
            SideStoreSchema* prismaticSchema,
            SideStoreSchema* weldSchema,
            SideStoreSchema* wheelSchema,
            SideStoreSchema* motorSchema,
            SideStoreSchema* mouseSchema,
            int initialCapacityPerType)
        {
            int globalCap = initialCapacityPerType * PoolCount;
            if (globalCap < 256)
                globalCap = 256;

            var store = new JointStore
            {
                GlobalJointBlock = SideStoreBlock.Create(allocator, jointGlobalSchema, globalCap),
                DistancePool  = SideStoreBlock.Create(allocator, distanceSchema,  initialCapacityPerType),
                RevolutePool  = SideStoreBlock.Create(allocator, revoluteSchema,  initialCapacityPerType),
                PrismaticPool = SideStoreBlock.Create(allocator, prismaticSchema, initialCapacityPerType),
                WeldPool      = SideStoreBlock.Create(allocator, weldSchema,      initialCapacityPerType),
                WheelPool     = SideStoreBlock.Create(allocator, wheelSchema,     initialCapacityPerType),
                MotorPool     = SideStoreBlock.Create(allocator, motorSchema,     initialCapacityPerType),
                MousePool     = SideStoreBlock.Create(allocator, mouseSchema,     initialCapacityPerType),
                AwakeCount    = 0,
                AwakeCapacity = globalCap,
            };

            // 岛链表与边初始化为 NullIndex (-1), 与 ContactStore 行为一致。
            UnsafeUtility.MemSet(store.GlobalJointBlock.GetArrayRaw(JointGlobalFields.EdgeBodies),
                0xFF, sizeof(int) * 2 * globalCap);
            UnsafeUtility.MemSet(store.GlobalJointBlock.GetArrayRaw(JointGlobalFields.EdgeNextKeys),
                0xFF, sizeof(int) * 2 * globalCap);
            UnsafeUtility.MemSet(store.GlobalJointBlock.GetArrayRaw(JointGlobalFields.IslandPrev),
                0xFF, sizeof(int) * globalCap);
            UnsafeUtility.MemSet(store.GlobalJointBlock.GetArrayRaw(JointGlobalFields.IslandNext),
                0xFF, sizeof(int) * globalCap);
            UnsafeUtility.MemSet(store.GlobalJointBlock.GetArrayRaw(JointGlobalFields.IslandId),
                0xFF, sizeof(int) * globalCap);
            UnsafeUtility.MemClear(store.GlobalJointBlock.GetArrayRaw(JointGlobalFields.ColorIndex),
                sizeof(int) * globalCap);
            UnsafeUtility.MemClear(store.GlobalJointBlock.GetArrayRaw(JointGlobalFields.LocalGraphIndex),
                sizeof(int) * globalCap);
            UnsafeUtility.MemClear(store.GlobalJointBlock.GetArrayRaw(JointGlobalFields.PoolJointType),
                sizeof(int) * globalCap);
            UnsafeUtility.MemClear(store.GlobalJointBlock.GetArrayRaw(JointGlobalFields.PoolLocalIndex),
                sizeof(int) * globalCap);
            UnsafeUtility.MemSet(store.GlobalJointBlock.GetArrayRaw(JointGlobalFields.MassRevisionSnapA),
                0xFF, sizeof(int) * globalCap);
            UnsafeUtility.MemSet(store.GlobalJointBlock.GetArrayRaw(JointGlobalFields.MassRevisionSnapB),
                0xFF, sizeof(int) * globalCap);
            // M06: SetIndex 初始化为 AwakeSet(2) (byte 值 2, 非 MemClear 的 0)
            UnsafeUtility.MemSet(store.GlobalJointBlock.GetArrayRaw(JointGlobalFields.SetIndex),
                (byte)IslandConstants.AwakeSetIndex, sizeof(byte) * globalCap);

            store.AwakeJointRefs = (PackedJointRef*)UnsafeUtility.Malloc(
                sizeof(PackedJointRef) * globalCap, 64, Allocator.Persistent);
            UnsafeUtility.MemClear(store.AwakeJointRefs, sizeof(PackedJointRef) * globalCap);
            store.AwakeJointGlobalIds = (int*)UnsafeUtility.Malloc(sizeof(int) * globalCap, 64, Allocator.Persistent);
            store.JointToAwakePos = (int*)UnsafeUtility.Malloc(sizeof(int) * globalCap, 64, Allocator.Persistent);
            UnsafeUtility.MemClear(store.AwakeJointGlobalIds, sizeof(int) * globalCap);
            UnsafeUtility.MemSet(store.JointToAwakePos, 0xFF, sizeof(int) * globalCap);

            int noCollideCap = globalCap >= 256 ? globalCap : 256;
            store.NoCollidePairEntryCapacity = noCollideCap;
            store.NoCollidePairEntryCount = 0;
            store.NoCollidePairKeys = (ulong*)UnsafeUtility.Malloc(sizeof(ulong) * noCollideCap, 64, Allocator.Persistent);
            store.NoCollidePairRefCounts = (int*)UnsafeUtility.Malloc(sizeof(int) * noCollideCap, 64, Allocator.Persistent);
            UnsafeUtility.MemClear(store.NoCollidePairKeys, sizeof(ulong) * noCollideCap);
            UnsafeUtility.MemClear(store.NoCollidePairRefCounts, sizeof(int) * noCollideCap);

            return store;
        }

        /// <summary>
        /// 释放全部池、全局块与 Awake 缓冲。
        /// <para>功能: PhysicsWorld.Dispose 在 EcsWorld 之前调用。</para>
        /// </summary>
        public void Dispose()
        {
            if (AwakeJointRefs != null)
            {
                UnsafeUtility.Free(AwakeJointRefs, Allocator.Persistent);
                AwakeJointRefs = null;
            }
            if (AwakeJointGlobalIds != null)
            {
                UnsafeUtility.Free(AwakeJointGlobalIds, Allocator.Persistent);
                AwakeJointGlobalIds = null;
            }
            if (JointToAwakePos != null)
            {
                UnsafeUtility.Free(JointToAwakePos, Allocator.Persistent);
                JointToAwakePos = null;
            }

            if (NoCollidePairKeys != null)
            {
                UnsafeUtility.Free(NoCollidePairKeys, Allocator.Persistent);
                NoCollidePairKeys = null;
            }
            if (NoCollidePairRefCounts != null)
            {
                UnsafeUtility.Free(NoCollidePairRefCounts, Allocator.Persistent);
                NoCollidePairRefCounts = null;
            }
            NoCollidePairEntryCount = 0;
            NoCollidePairEntryCapacity = 0;

            MousePool.Dispose();
            MotorPool.Dispose();
            WheelPool.Dispose();
            WeldPool.Dispose();
            PrismaticPool.Dispose();
            RevolutePool.Dispose();
            DistancePool.Dispose();
            GlobalJointBlock.Dispose();
        }

        /// <summary>
        /// 将两实体索引规范为无向对并打包为 64 位键 (min&lt;&lt;32 | max)。
        /// <para>功能: NoCollide 引用计数表查找主键; 与边向 A/B 无关。</para>
        /// </summary>
        /// <param name="entityA">Body A 的 EntityIndex</param>
        /// <param name="entityB">Body B 的 EntityIndex</param>
        /// <returns>对键</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static ulong PackNoCollidePairKey(int entityA, int entityB)
        {
            uint ua = (uint)entityA;
            uint ub = (uint)entityB;
            if (ua > ub)
            {
                uint t = ua;
                ua = ub;
                ub = t;
            }
            return ((ulong)ua << 32) | ub;
        }

        /// <summary>
        /// 将 NoCollide 对表扩容至至少 <paramref name="minCapacity"/> (倍增长)。
        /// <para>功能: Register 在表满时重分配 Persistent 缓冲并复制旧行。</para>
        /// </summary>
        /// <param name="store">关节存储</param>
        /// <param name="minCapacity">新容量下限</param>
        static void EnsureNoCollidePairCapacity(ref JointStore store, int minCapacity)
        {
            if (store.NoCollidePairKeys != null && store.NoCollidePairEntryCapacity >= minCapacity)
                return;
            int oldCap = store.NoCollidePairEntryCapacity;
            int newCap = oldCap <= 0 ? Math.Max(256, minCapacity) : oldCap;
            while (newCap < minCapacity)
                newCap *= 2;

            ulong* newKeys = (ulong*)UnsafeUtility.Malloc(sizeof(ulong) * newCap, 64, Allocator.Persistent);
            int* newRefs = (int*)UnsafeUtility.Malloc(sizeof(int) * newCap, 64, Allocator.Persistent);
            UnsafeUtility.MemClear(newKeys, sizeof(ulong) * newCap);
            UnsafeUtility.MemClear(newRefs, sizeof(int) * newCap);
            if (store.NoCollidePairKeys != null && store.NoCollidePairEntryCount > 0)
            {
                UnsafeUtility.MemCpy(newKeys, store.NoCollidePairKeys, (long)(sizeof(ulong) * store.NoCollidePairEntryCount));
                UnsafeUtility.MemCpy(newRefs, store.NoCollidePairRefCounts, (long)(sizeof(int) * store.NoCollidePairEntryCount));
                UnsafeUtility.Free(store.NoCollidePairKeys, Allocator.Persistent);
                UnsafeUtility.Free(store.NoCollidePairRefCounts, Allocator.Persistent);
            }
            else if (store.NoCollidePairKeys != null)
            {
                UnsafeUtility.Free(store.NoCollidePairKeys, Allocator.Persistent);
                UnsafeUtility.Free(store.NoCollidePairRefCounts, Allocator.Persistent);
            }
            store.NoCollidePairKeys = newKeys;
            store.NoCollidePairRefCounts = newRefs;
            store.NoCollidePairEntryCapacity = newCap;
        }

        /// <summary>
        /// 登记一条 CollideConnected=false 关节对两体的碰撞抑制, 自增引用计数。
        /// <para>功能: 同对多关节 refcount&gt;1; 仅当 0→1 时由 <see cref="JointTopology.ApplyNoCollidePair"/> 写入 BodyCold int4。</para>
        /// </summary>
        /// <param name="store">关节存储</param>
        /// <param name="entityA">体 A EntityIndex</param>
        /// <param name="entityB">体 B EntityIndex</param>
        /// <returns>若 refcount 从 0 变为 1 则为 true</returns>
        public static bool RegisterNoCollideSuppressPair(ref JointStore store, int entityA, int entityB)
        {
            ulong k = PackNoCollidePairKey(entityA, entityB);
            for (int i = 0; i < store.NoCollidePairEntryCount; i++)
            {
                if (store.NoCollidePairKeys[i] != k)
                    continue;
                store.NoCollidePairRefCounts[i]++;
                return false;
            }
            EnsureNoCollidePairCapacity(ref store, store.NoCollidePairEntryCount + 1);
            int w = store.NoCollidePairEntryCount;
            store.NoCollidePairKeys[w] = k;
            store.NoCollidePairRefCounts[w] = 1;
            store.NoCollidePairEntryCount = w + 1;
            return true;
        }

        /// <summary>
        /// 注销一条 CollideConnected=false 关节对应的抑制引用, 自减引用计数。
        /// <para>功能: Destroy 对称 Create; 仅当 1→0 时由 <see cref="JointTopology.ClearNoCollidePair"/> 从 int4 移除。</para>
        /// </summary>
        /// <param name="store">关节存储</param>
        /// <param name="entityA">体 A EntityIndex</param>
        /// <param name="entityB">体 B EntityIndex</param>
        /// <returns>若 refcount 归零并删除表项则为 true</returns>
        public static bool UnregisterNoCollideSuppressPair(ref JointStore store, int entityA, int entityB)
        {
            ulong k = PackNoCollidePairKey(entityA, entityB);
            for (int i = 0; i < store.NoCollidePairEntryCount; i++)
            {
                if (store.NoCollidePairKeys[i] != k)
                    continue;
                int r = --store.NoCollidePairRefCounts[i];
                if (r > 0)
                    return false;
                int last = store.NoCollidePairEntryCount - 1;
                if (i != last)
                {
                    store.NoCollidePairKeys[i] = store.NoCollidePairKeys[last];
                    store.NoCollidePairRefCounts[i] = store.NoCollidePairRefCounts[last];
                }
                store.NoCollidePairKeys[last] = 0;
                store.NoCollidePairRefCounts[last] = 0;
                store.NoCollidePairEntryCount = last;
                return true;
            }
            return false;
        }

        /// <summary>
        /// 判断无序体对是否已在 NoCollide refcount 表中 (含 refcount≥1)。
        /// <para>功能: ApplyNoCollidePair 在追加 int4 前区分首条与后续关节。</para>
        /// </summary>
        /// <param name="store">关节存储</param>
        /// <param name="entityA">体 A EntityIndex</param>
        /// <param name="entityB">体 B EntityIndex</param>
        /// <returns>若表中含该对键则为 true</returns>
        public static bool NoCollidePairExists(ref JointStore store, int entityA, int entityB)
        {
            ulong k = PackNoCollidePairKey(entityA, entityB);
            for (int i = 0; i < store.NoCollidePairEntryCount; i++)
            {
                if (store.NoCollidePairKeys[i] == k)
                    return true;
            }
            return false;
        }

        /// <summary>
        /// 按类型返回可写 Per-Type Pool 指针 (Burst/unsafe 热路径)。
        /// <para>功能: CreateJoint / JointSolverFunc 按 JointType 分发到正确 SideStoreBlock。</para>
        /// </summary>
        /// <param name="store">关节存储</param>
        /// <param name="type">关节类型</param>
        /// <returns>对应 Pool 指针</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static SideStoreBlock* GetPoolPointer(ref JointStore store, JointType type)
        {
            switch (type)
            {
                case JointType.Distance:
                    return (SideStoreBlock*)UnsafeUtility.AddressOf(ref store.DistancePool);
                case JointType.Revolute:
                    return (SideStoreBlock*)UnsafeUtility.AddressOf(ref store.RevolutePool);
                case JointType.Prismatic:
                    return (SideStoreBlock*)UnsafeUtility.AddressOf(ref store.PrismaticPool);
                case JointType.Weld:
                    return (SideStoreBlock*)UnsafeUtility.AddressOf(ref store.WeldPool);
                case JointType.Wheel:
                    return (SideStoreBlock*)UnsafeUtility.AddressOf(ref store.WheelPool);
                case JointType.Motor:
                    return (SideStoreBlock*)UnsafeUtility.AddressOf(ref store.MotorPool);
                case JointType.Mouse:
                    return (SideStoreBlock*)UnsafeUtility.AddressOf(ref store.MousePool);
                default:
                    return (SideStoreBlock*)UnsafeUtility.AddressOf(ref store.DistancePool);
            }
        }

        /// <summary>
        /// 从全局池分配一行并初始化岛/边列为哨兵 (调用方随后写入 EdgeBodies 等)。
        /// <para>功能: CreateJoint 核心 — 获取扁平 jointId。</para>
        /// </summary>
        /// <param name="store">关节存储</param>
        /// <returns>全局 jointId; 失败返回 -1</returns>
        public static int AllocateGlobalJointId(ref JointStore store)
        {
            int gid = store.GlobalJointBlock.AllocateOrGrow();
            if (gid < 0) return -1;
            int* eb = (int*)store.GlobalJointBlock.GetArrayRaw(JointGlobalFields.EdgeBodies);
            int* en = (int*)store.GlobalJointBlock.GetArrayRaw(JointGlobalFields.EdgeNextKeys);
            int* ip = (int*)store.GlobalJointBlock.GetArrayRaw(JointGlobalFields.IslandPrev);
            int* inx = (int*)store.GlobalJointBlock.GetArrayRaw(JointGlobalFields.IslandNext);
            int* ii = (int*)store.GlobalJointBlock.GetArrayRaw(JointGlobalFields.IslandId);
            eb[gid * 2] = eb[gid * 2 + 1] = -1;
            en[gid * 2] = en[gid * 2 + 1] = -1;
            ip[gid] = inx[gid] = ii[gid] = -1;
            EnsureAwakeDenseBuffersForGlobalCapacity(ref store, store.GlobalJointBlock.Capacity);
            int* sna = (int*)store.GlobalJointBlock.GetArrayRaw(JointGlobalFields.MassRevisionSnapA);
            int* snb = (int*)store.GlobalJointBlock.GetArrayRaw(JointGlobalFields.MassRevisionSnapB);
            sna[gid] = -1;
            snb[gid] = -1;
            // M06: SetIndex 初始化为 AwakeSet(2) — 新创建的 joint 默认 awake
            ((byte*)store.GlobalJointBlock.GetArrayRaw(JointGlobalFields.SetIndex))[gid] =
                (byte)IslandConstants.AwakeSetIndex;
            return gid;
        }

        /// <summary>
        /// 当 <see cref="GlobalJointBlock"/> 容量超过 Awake 侧缓冲上界时, 同步扩容
        /// <see cref="AwakeJointRefs"/> / <see cref="AwakeJointGlobalIds"/> / <see cref="JointToAwakePos"/>。
        /// <para>功能: 保证任意 gid ∈ [0, globalBlockCapacity) 可安全索引 JointToAwakePos; Awake 列表容量不低于全局关节槽上限。</para>
        /// </summary>
        /// <param name="store">关节存储</param>
        /// <param name="globalBlockCapacity">GlobalJointBlock.Capacity 目标下界</param>
        static void EnsureAwakeDenseBuffersForGlobalCapacity(ref JointStore store, int globalBlockCapacity)
        {
            if (store.AwakeJointRefs == null || store.AwakeJointGlobalIds == null || store.JointToAwakePos == null)
                return;
            if (globalBlockCapacity <= store.AwakeCapacity)
                return;

            int newCap = store.AwakeCapacity <= 0 ? 256 : store.AwakeCapacity;
            while (newCap < globalBlockCapacity)
                newCap *= 2;

            int oldCap = store.AwakeCapacity;
            int awakeN = store.AwakeCount;

            var newRefs = (PackedJointRef*)UnsafeUtility.Malloc(sizeof(PackedJointRef) * newCap, 64, Allocator.Persistent);
            var newGids = (int*)UnsafeUtility.Malloc(sizeof(int) * newCap, 64, Allocator.Persistent);
            var newPos = (int*)UnsafeUtility.Malloc(sizeof(int) * newCap, 64, Allocator.Persistent);
            UnsafeUtility.MemClear(newRefs, sizeof(PackedJointRef) * newCap);
            UnsafeUtility.MemClear(newGids, sizeof(int) * newCap);
            UnsafeUtility.MemSet(newPos, 0xFF, sizeof(int) * newCap);
            if (oldCap > 0)
            {
                UnsafeUtility.MemCpy(newRefs, store.AwakeJointRefs, sizeof(PackedJointRef) * awakeN);
                UnsafeUtility.MemCpy(newGids, store.AwakeJointGlobalIds, sizeof(int) * awakeN);
                UnsafeUtility.MemCpy(newPos, store.JointToAwakePos, sizeof(int) * oldCap);
            }

            UnsafeUtility.Free(store.AwakeJointRefs, Allocator.Persistent);
            UnsafeUtility.Free(store.AwakeJointGlobalIds, Allocator.Persistent);
            UnsafeUtility.Free(store.JointToAwakePos, Allocator.Persistent);

            store.AwakeJointRefs = newRefs;
            store.AwakeJointGlobalIds = newGids;
            store.JointToAwakePos = newPos;
            store.AwakeCapacity = newCap;
        }

        /// <summary>
        /// 从 Awake 稠密列表中移除指定全局 jointId (swap-back), 并修正 <see cref="JointToAwakePos"/>。
        /// <para>功能: DestroyJoint 与 M05 文档一致 — 不依赖整表重建即可保持 AwakeJointRefs 与映射一致。</para>
        /// </summary>
        /// <param name="store">关节存储</param>
        /// <param name="globalJointId">扁平 jointId (gid)</param>
        public static void RemoveJointFromAwakeDenseList(ref JointStore store, int globalJointId)
        {
            if (store.JointToAwakePos == null || store.AwakeJointRefs == null || store.AwakeJointGlobalIds == null)
                return;
            int cap = store.GlobalJointBlock.Capacity;
            if ((uint)globalJointId >= (uint)cap)
                return;
            int pos = store.JointToAwakePos[globalJointId];
            if (pos < 0 || pos >= store.AwakeCount)
                return;

            int last = store.AwakeCount - 1;
            if (pos != last)
            {
                store.AwakeJointRefs[pos] = store.AwakeJointRefs[last];
                store.AwakeJointGlobalIds[pos] = store.AwakeJointGlobalIds[last];
                int movedGid = store.AwakeJointGlobalIds[pos];
                store.JointToAwakePos[movedGid] = pos;
            }

            store.AwakeCount = last;
            store.JointToAwakePos[globalJointId] = -1;
        }

        /// <summary>
        /// 在关节 Prepare 成功后, 将两端 Body 当前质量版本写入全局行快照列。
        /// <para>功能: 下一帧/下一子步 Prepare 与 BodyMassRevisions 比较以检测脏缓存。</para>
        /// </summary>
        /// <param name="store">关节存储</param>
        /// <param name="globalJointId">扁平 jointId</param>
        /// <param name="entityA">体 A EntityIndex</param>
        /// <param name="entityB">体 B EntityIndex</param>
        /// <param name="bodyMassRevisions">PhysicsWorld.BodyMassRevisions 指针 (可为 null)</param>
        /// <param name="revisionCapacity"><paramref name="bodyMassRevisions"/> 可索引的实体上界</param>
        public static void RecordJointMassRevisionSnapshot(ref JointStore store, int globalJointId,
            int entityA, int entityB, ushort* bodyMassRevisions, int revisionCapacity)
        {
            if (bodyMassRevisions == null || globalJointId < 0)
                return;
            int cap = store.GlobalJointBlock.Capacity;
            if ((uint)globalJointId >= (uint)cap)
                return;
            int* sa = (int*)store.GlobalJointBlock.GetArrayRaw(JointGlobalFields.MassRevisionSnapA);
            int* sb = (int*)store.GlobalJointBlock.GetArrayRaw(JointGlobalFields.MassRevisionSnapB);
            ushort ra = (entityA > 0 && entityA < revisionCapacity) ? bodyMassRevisions[entityA] : (ushort)0;
            ushort rb = (entityB > 0 && entityB < revisionCapacity) ? bodyMassRevisions[entityB] : (ushort)0;
            sa[globalJointId] = ra;
            sb[globalJointId] = rb;
        }

        /// <summary>
        /// 释放全局 joint 行 (Revision++ 并入 FreeList)。
        /// <para>功能: DestroyJoint — 与类型池 Free 配对调用。</para>
        /// </summary>
        /// <param name="store">关节存储</param>
        /// <param name="globalJointId">扁平 jointId</param>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void FreeGlobalJointId(ref JointStore store, int globalJointId)
        {
            store.GlobalJointBlock.Free(globalJointId);
        }

        /// <summary>
        /// 取得全局行 Pool 路由列指针 (类型 + 池内下标)。
        /// <para>功能: IslandGraph / Debug 读取 joint 元数据。</para>
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void GetGlobalRoutingArrays(ref JointStore store, out int* poolTypes, out int* poolLocals)
        {
            poolTypes = (int*)store.GlobalJointBlock.GetArrayRaw(JointGlobalFields.PoolJointType);
            poolLocals = (int*)store.GlobalJointBlock.GetArrayRaw(JointGlobalFields.PoolLocalIndex);
        }

        /// <summary>
        /// 验证 JointHandle 与 SideStore Revision 是否一致。
        /// <para>功能: 公共 API TryGetJoint / Destroy 前置检查。</para>
        /// </summary>
        /// <param name="store">关节存储</param>
        /// <param name="handle">用户句柄</param>
        /// <param name="type">输出类型</param>
        /// <param name="poolLocal">输出池内下标</param>
        /// <returns>句柄是否仍有效</returns>
        public static bool TryResolveJoint(ref JointStore store, JointHandle handle,
            out JointType type, out int poolLocal)
        {
            type = handle.Type;
            poolLocal = handle.PoolLocalIndex;
            SideStoreBlock* pool = GetPoolPointer(ref store, type);
            return pool->IsValid(poolLocal, handle.Revision);
        }

        /// <summary>
        /// 取得全局 jointId 对应的类型池 Revision (用于构造 JointHandle)。
        /// <para>功能: CreateJoint 返回句柄时读取当前代际。</para>
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static ushort GetPoolRevision(ref JointStore store, JointType type, int poolLocal)
        {
            SideStoreBlock* pool = GetPoolPointer(ref store, type);
            return pool->GetRevisions()[poolLocal];
        }

        /// <summary>
        /// 取得全局关节岛链表 SoA 指针 (供 IslandSystem 注入 IslandGraph)。
        /// <para>功能: 将 M03A 所需 joint 岛图列暴露为原始 int* 与 Contact 对称。</para>
        /// </summary>
        /// <param name="store">关节存储引用</param>
        /// <param name="islandPrevs">IslandPrev 列指针</param>
        /// <param name="islandNexts">IslandNext 列指针</param>
        /// <param name="islandIds">IslandId 列指针</param>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void GetGlobalJointIslandSoA(
            ref JointStore store,
            out int* islandPrevs,
            out int* islandNexts,
            out int* islandIds)
        {
            islandPrevs = (int*)store.GlobalJointBlock.GetArrayRaw(JointGlobalFields.IslandPrev);
            islandNexts = (int*)store.GlobalJointBlock.GetArrayRaw(JointGlobalFields.IslandNext);
            islandIds   = (int*)store.GlobalJointBlock.GetArrayRaw(JointGlobalFields.IslandId);
        }

        /// <summary>
        /// 取得全局关节边链表 SoA 指针 (供 IslandSystem 构建 IslandEdgeContext)。
        /// <para>功能: DFS Split 遍历 joint 边时读取 EdgeBodies / EdgeNextKeys。</para>
        /// </summary>
        /// <param name="store">关节存储引用</param>
        /// <param name="edgeBodies">两端 EntityIndex 对列</param>
        /// <param name="edgeNextKeys">每端 next key 列</param>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void GetGlobalJointEdgeSoA(
            ref JointStore store,
            out int* edgeBodies,
            out int* edgeNextKeys)
        {
            edgeBodies  = (int*)store.GlobalJointBlock.GetArrayRaw(JointGlobalFields.EdgeBodies);
            edgeNextKeys = (int*)store.GlobalJointBlock.GetArrayRaw(JointGlobalFields.EdgeNextKeys);
        }

        /// <summary>
        /// 从当前所有 Awake Island 的 HeadJoint 链表重建 <see cref="AwakeJointRefs"/> 密集列表。
        /// <para>功能: #05 ConstraintPrepare 入口 — 设计要求在 Contact 之后按 AwakeJointRefs
        /// 线性枚举关节; 本方法在每帧 Prepare 前调用一次。</para>
        /// </summary>
        /// <param name="store">关节存储</param>
        /// <param name="islands">IslandStore.Block 中的 Island 数组基址</param>
        /// <param name="awakeIslandIds">本帧 Awake island 的 IslandId 列表 (与 SolverPipeline 一致)</param>
        /// <param name="awakeIslandCount">Awake island 数量</param>
        public static void RebuildAwakeJointRefsFromAwakeIslands(
            ref JointStore store,
            Island* islands,
            int* awakeIslandIds,
            int awakeIslandCount)
        {
            if (store.AwakeJointRefs == null || store.AwakeJointGlobalIds == null || store.JointToAwakePos == null)
                return;

            EnsureAwakeDenseBuffersForGlobalCapacity(ref store, store.GlobalJointBlock.Capacity);
            int gCap = store.GlobalJointBlock.Capacity;
            UnsafeUtility.MemSet(store.JointToAwakePos, 0xFF, sizeof(int) * gCap);

            int* jIslandNext = (int*)store.GlobalJointBlock.GetArrayRaw(JointGlobalFields.IslandNext);
            int* jPoolType = (int*)store.GlobalJointBlock.GetArrayRaw(JointGlobalFields.PoolJointType);
            int* jPoolLocal = (int*)store.GlobalJointBlock.GetArrayRaw(JointGlobalFields.PoolLocalIndex);

            store.AwakeCount = 0;
            for (int ii = 0; ii < awakeIslandCount; ii++)
            {
                int islandId = awakeIslandIds[ii];
                for (int jid = islands[islandId].HeadJoint;
                     jid != IslandConstants.NullIndex;
                     jid = jIslandNext[jid])
                {
                    if (store.AwakeCount >= store.AwakeCapacity)
                        return;
                    int pt = jPoolType[jid];
                    int pl = jPoolLocal[jid];
                    int w = store.AwakeCount;
                    store.JointToAwakePos[jid] = w;
                    store.AwakeJointGlobalIds[w] = jid;
                    store.AwakeJointRefs[w] = new PackedJointRef((JointType)pt, pl, 0);
                    store.AwakeCount = w + 1;
                }
            }
        }
    }
}
