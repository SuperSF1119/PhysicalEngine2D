// ═══════════════════════════════════════════════════════════════════════════════
// PhysicsProfile.cs
// 计划归属: impl-infra — 基础设施 (性能剖析)
// 计划文件: .cursor/plans/ecs_physics_full_v1_3c2cbe30.plan.md
// 对应文档: Docs/Modules/Infrastructure/PhysicsSystemGroup.md §9
// 功能概述: 物理引擎性能统计 struct。对齐 Box2D v3 b2Profile。
//          每帧 Step 完成后由 PhysicsSystemGroup 更新, 供外部性能监控使用。
// ═══════════════════════════════════════════════════════════════════════════════

using System.Runtime.InteropServices;

namespace CustomECS.Physics
{
    /// <summary>
    /// 物理引擎单帧性能统计。对齐 Box2D v3 b2Profile。
    /// <para>每帧 Step 开始前 Reset, 各 System 累积计时, Step 完成后由用户读取。</para>
    /// <para>功能: 性能统计容器 — PhysicsSystemGroup #01-#14 各阶段耗时和计数</para>
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct PhysicsProfile
    {
        // ═════════════════ 时间统计 (微秒) ═════════════════

        /// <summary>#01 BroadPhase 总耗时 (μs), 含 Pre-A + Phase A + Post-A + Phase B + Overflow Retry</summary>
        public float BroadPhaseTime;
        /// <summary>#02 NarrowPhase 总耗时 (μs), 含 per-Cell 碰撞检测</summary>
        public float NarrowPhaseTime;
        /// <summary>#03 IslandSystem 总耗时 (μs), 含 MergeAwakeIslands + SplitDirtyIslands</summary>
        public float IslandTime;
        /// <summary>#04 GatherSystem 耗时 (μs)</summary>
        public float GatherTime;
        /// <summary>#05 ConstraintPrepare 耗时 (μs), 含图着色 + 约束构建</summary>
        public float ConstraintPrepareTime;
        /// <summary>#06 TGS SolverSystem 总耗时 (μs), 含全部子步</summary>
        public float SolverTime;
        /// <summary>#07 RestitutionSystem 耗时 (μs)</summary>
        public float RestitutionTime;
        /// <summary>#08 StoreImpulses 耗时 (μs)</summary>
        public float StoreImpulsesTime;
        /// <summary>#09 FinalizePositions 耗时 (μs)</summary>
        public float FinalizePositionsTime;
        /// <summary>#10 CCDSystem 耗时 (μs)</summary>
        public float CCDTime;
        /// <summary>#11 BVHRefit 耗时 (μs)</summary>
        public float BVHRefitTime;
        /// <summary>#12 SleepIsland 耗时 (μs)</summary>
        public float SleepIslandTime;
        /// <summary>#13 EventCollection 耗时 (μs)</summary>
        public float EventCollectionTime;
        /// <summary>#14 BodyMoveCollection 耗时 (μs)</summary>
        public float BodyMoveCollectionTime;

        // ═════════════════ 计数统计 ═════════════════

        /// <summary>当前帧活跃 Body 总数</summary>
        public int AwakeBodyCount;
        /// <summary>当前帧活跃 Island 总数</summary>
        public int AwakeIslandCount;
        /// <summary>当前帧活跃接触 (Contact) 总数</summary>
        public int AwakeContactCount;
        /// <summary>当前帧活跃关节 (Joint) 总数</summary>
        public int AwakeJointCount;
        /// <summary>当前帧 BroadPhase 候选碰撞对数</summary>
        public int BroadPhasePairCount;
        /// <summary>当前帧 NarrowPhase 实际碰撞对数</summary>
        public int NarrowPhaseContactCount;
        /// <summary>当前帧 BroadPhase 溢出重试次数 (0 = 无溢出)</summary>
        public int BroadPhaseOverflowRetryCount;
        /// <summary>当前帧 CCD TOI 计算次数</summary>
        public int CCDTOICount;

        /// <summary>
        /// 重置所有统计字段为零。每帧 Step 入口调用。
        /// <para>功能: 清零全部统计计数器和计时器, 准备新一帧的统计收集。</para>
        /// </summary>
        public void Reset()
        {
            this = default;
        }
    }
}
