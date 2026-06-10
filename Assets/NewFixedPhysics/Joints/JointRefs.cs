// ═══════════════════════════════════════════════════════════════════════════════
// JointRefs.cs
// 计划归属: impl-m05 — M05 关节约束 (跨类型引用与公共编码类型)
// 计划文件: c:\Users\Administrator\.cursor\plans\ecs_physics_full_v1_3c2cbe30.plan.md
//           §三层数据架构 / §目录结构 Joints/ / 实现顺序 M05
// 对应文档: Docs/Modules/M05/JointTypes.md §PackedJointRef
//           Docs/Modules/Infrastructure/JointStore.md §PackedJointRef
// 功能概述: 定义跨类型关节紧凑引用 PackedJointRef, 供 body→joint 边链表、
//          AwakeJointRefs 密集枚举、Island 辅助逻辑使用 (与 JointHandle 分工:
//          JointHandle 面向用户 API + Revision; PackedJointRef 面向内部 4B 编码)。
// ═══════════════════════════════════════════════════════════════════════════════

using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace CustomECS.Physics
{
    // ╔═══════════════════════════════════════════════════════════════════════╗
    // ║ PackedJointRef — 4B 跨类型关节引用                                  ║
    // ║ 计划: impl-m05 — M05                                                  ║
    // ║ 文档: JointStore.md / JointTypes.md                                 ║
    // ║ 功能: body 边链表 / Awake 列表中的紧凑关节键 (类型 + 池内下标 + 边侧) ║
    // ╚═══════════════════════════════════════════════════════════════════════╝

    /// <summary>
    /// 跨类型关节引用。4 字节紧凑编码, 用于 body→joint 链表、Awake 列表、Island 辅助结构。
    /// <para>编码布局 (与主计划 M05 / JointStore 设计文档一致):
    /// bits 24-26: <see cref="JointType"/> (3 bit);
    /// bits 1-23: PoolLocalIndex (最多约 8M / 类型);
    /// bit 0: EdgeSide (0=A 端, 1=B 端), 仅 body→joint 双向边链表使用。</para>
    /// <para>注意: 管线中 Island 链表与 DFS 边遍历使用的 <c>jointId</c> 为
    /// <see cref="JointGlobalFields"/> 槽位 (全局扁平下标), 与 PoolLocalIndex 不同;
    /// 创建关节时由 <see cref="JointStore"/> 同时分配全局槽与各类型池槽并建立映射。</para>
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    public readonly struct PackedJointRef : IEquatable<PackedJointRef>
    {
        /// <summary>完整 32 位打包值。-1 表示空引用。</summary>
        public readonly int Packed;

        /// <summary>
        /// 从类型、池内下标、边侧构造引用。
        /// <para>功能: JointStore / BodyCold 边链表写入时生成 PackedJointRef。</para>
        /// </summary>
        /// <param name="type">关节类型 (必须与目标池一致)</param>
        /// <param name="poolLocalIndex">该类型 Pool 内 SoA 下标</param>
        /// <param name="edgeSide">0=A 端, 1=B 端</param>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public PackedJointRef(JointType type, int poolLocalIndex, int edgeSide)
        {
            Packed = ((int)type << 24)
                   | ((poolLocalIndex & 0x1FFFFF) << 1)
                   | (edgeSide & 1);
        }

        /// <summary>
        /// 从原始打包值构造 (反序列化 / 表查找)。
        /// <para>功能: 从数组读出 int 后零拷贝转为 PackedJointRef。</para>
        /// </summary>
        /// <param name="packed">打包 int, -1 表示空</param>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public PackedJointRef(int packed)
        {
            Packed = packed;
        }

        /// <summary>
        /// 关节类型 (3 bit)。
        /// <para>功能: Awake 枚举与边遍历时分发到具体 Per-Type Pool。</para>
        /// </summary>
        public JointType Type
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => (JointType)((Packed >> 24) & 0x7);
        }

        /// <summary>
        /// 类型池内本地下标 (21 bit)。
        /// <para>功能: 定位 SideStoreBlock 中该类型的 SoA 行。</para>
        /// </summary>
        public int PoolLocalIndex
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => (Packed >> 1) & 0x1FFFFF;
        }

        /// <summary>
        /// 链表边侧 (1 bit): 0 表示 body A 侧边, 1 表示 body B 侧边。
        /// <para>功能: 与 BodyCold HeadJointKey 编码配合, 解码下一条边 key。</para>
        /// </summary>
        public int EdgeSide
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => Packed & 1;
        }

        /// <summary>空引用常量 (Packed = -1)。</summary>
        public static readonly PackedJointRef Null = new PackedJointRef(-1);

        /// <summary>
        /// 是否为空引用。
        /// <para>功能: 边链表终止判断。</para>
        /// </summary>
        public bool IsNull
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => Packed == -1;
        }

        /// <summary>
        /// 值相等比较。
        /// <para>功能: 单元测试与调试比较。</para>
        /// </summary>
        /// <param name="other">另一引用</param>
        /// <returns>打包值是否相同</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool Equals(PackedJointRef other) => Packed == other.Packed;

        /// <summary>
        /// 与任意对象相等比较。
        /// <para>功能: 实现 IEquatable 约定。</para>
        /// </summary>
        /// <param name="obj">比较对象</param>
        /// <returns>类型为 PackedJointRef 且打包值相同则为 true</returns>
        public override bool Equals(object obj) => obj is PackedJointRef o && Equals(o);

        /// <summary>
        /// 哈希码 (直接返回打包值)。
        /// <para>功能: 哈希容器键 (若将来需要)。</para>
        /// </summary>
        /// <returns>打包 int</returns>
        public override int GetHashCode() => Packed;

        /// <summary>
        /// 调试字符串。
        /// <para>功能: 日志输出。</para>
        /// </summary>
        public override string ToString() =>
            IsNull ? "PackedJointRef(Null)" : $"PackedJointRef({Type},{PoolLocalIndex},side={EdgeSide})";

        /// <summary>
        /// 相等运算符。
        /// <para>功能: 语法糖比较。</para>
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool operator ==(PackedJointRef a, PackedJointRef b) => a.Packed == b.Packed;

        /// <summary>
        /// 不等运算符。
        /// <para>功能: 语法糖比较。</para>
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool operator !=(PackedJointRef a, PackedJointRef b) => a.Packed != b.Packed;
    }
}
