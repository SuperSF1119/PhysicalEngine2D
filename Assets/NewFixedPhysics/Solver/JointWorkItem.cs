// ═══════════════════════════════════════════════════════════════════════════════
// JointWorkItem.cs
// 计划归属: impl-m05 — M05 关节约束 (求解调度单元)
// 计划文件: c:\Users\Administrator\.cursor\plans\ecs_physics_full_v1_3c2cbe30.plan.md
// 对应文档: Docs/Modules/Infrastructure/JointStore.md §SIMD / GraphColor
// 功能概述: 描述单个颜色桶内的一条关节求解工作项 (类型 + Per-Type 池下标 + Sim 索引)。
//          由 ConstraintPrepare 写入 GraphColor.JointWorkItems; TGS 阶段并行消费。
// ═══════════════════════════════════════════════════════════════════════════════

namespace CustomECS.Physics
{
    /// <summary>
    /// 单条关节求解工作项。与 <see cref="GraphColorJoints"/> 中 Compact 后的
    /// (JointType, PoolLocalIndex) 一一对应, 并缓存本帧 Gather 后的 SimIndex。
    /// <para>功能: 并行求解器按索引分发到 <see cref="JointSolverFunc"/> 具体类型分支。</para>
    /// </summary>
    public struct JointWorkItem
    {
        /// <summary>关节类型 (决定访问哪个 Per-Type Pool)。</summary>
        public JointType Type;

        /// <summary>Per-Type Pool 内 SoA 行下标。</summary>
        public int PoolLocalIndex;

        /// <summary>Body A 的全局 SimIndex (0 = 哨兵/静态)。</summary>
        public int SimA;

        /// <summary>Body B 的全局 SimIndex。</summary>
        public int SimB;
    }
}
