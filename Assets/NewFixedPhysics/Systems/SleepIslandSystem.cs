// ═══════════════════════════════════════════════════════════════════════════════
// SleepIslandSystem.cs
// 计划归属: impl-m06 — M06 休眠/唤醒系统 (管线步骤 #12)
// 计划文件: .cursor/plans/ecs_physics_full_v1_3c2cbe30.plan.md
// 对应文档: Docs/Modules/Module_06_SleepSystem.md
//           Docs/Modules/M06/SleepWakeLogic.md §2 (Flag-based 休眠执行)
//           Docs/Modules/Infrastructure/PhysicsSystemGroup.md §3 / §5
// 功能概述: 管线步骤 #12 SleepIslandSystem。
//          在 BVHRefit (#11) 之后、EventCollection (#13) 之前执行。
//          遍历所有 awake island, 逐岛判定是否满足休眠条件:
//            - 岛内所有 body speedSq < thresholdSq 持续 TimeToSleep → 执行整岛休眠
//            - 任一 body 超速 → 重置整岛 SleepTime
//          休眠执行: SleepMask bit 翻转 + 清零速度 + Contact/Joint SetIndex = SleepingSet
//          IJob 链式调度 (PhysicsSystemGroup.md §5 决策 B):
//            refitHandle → SleepIslandJob.Schedule(refitHandle) → sleepHandle
//            → Fork(#13 ‖ #14) → Complete()②
//          EnableSleep == false 时返回上游 dependency (透传句柄, 不截断依赖链)。
// ═══════════════════════════════════════════════════════════════════════════════

using System.Runtime.CompilerServices;
using CustomECS;
using Unity.Burst;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Jobs;

namespace CustomECS.Physics
{
    // ╔═══════════════════════════════════════════════════════════════════════╗
    // ║ SleepIslandSystem — 管线步骤 #12 入口                               ║
    // ║ 计划: impl-m06 — M06 休眠/唤醒系统                                 ║
    // ║ 文档: Docs/Modules/Module_06_SleepSystem.md §8 管线集成点           ║
    // ║       PhysicsSystemGroup.md §5 决策: IJob (方案 B) 可链式避免额外   ║
    // ║       Complete; 写 SleepMask/SetIndex                               ║
    // ║ 功能: SleepIslandJob (IJob) 遍历 awake island → 判定休眠 →         ║
    // ║       翻转 SleepMask/SetIndex + AwakeIslands swap-remove           ║
    // ╚═══════════════════════════════════════════════════════════════════════╝

    /// <summary>
    /// 管线步骤 #12: 休眠判定系统调度器。调度 SleepIslandJob (IJob) 链式消费 refitHandle。
    /// <para>在 BVHRefit (#11) 后执行 (body 位置已确定);</para>
    /// <para>在 EventCollection (#13) 前执行 (FellAsleep 事件在 #14 BodyMove 中产生)。</para>
    /// <para>IJob 单线程: AwakeIslands swap-remove 要求确定性顺序迭代, 但可链式调度避免额外 Complete。</para>
    /// <para>O(awake bodies) 总计, 典型场景 &lt; 0.1ms。</para>
    /// </summary>
    public static unsafe class SleepIslandSystem
    {
        /// <summary>
        /// 调度 SleepIslandJob, 返回链式 JobHandle 供下游 #13/#14 消费。
        /// <para>功能: M06 管线步骤 #12 — 调度 IJob 遍历 AwakeIslands, 判定并执行整岛休眠。</para>
        /// <para>调用时机: PhysicsSystemGroup.Update 中, BVHRefit (#11) 之后。</para>
        /// <para>EnableSleep == false: 返回上游 dependency 透传 (不截断 JobHandle 链,
        /// 保证 BVHRefit 的 BVHEnlargeJob 在 #13/#14 启动前已完成)。</para>
        /// <para>EnableSleep == true: 调度 SleepIslandJob, 返回其 JobHandle。</para>
        /// <para>关键安全不变量: 无论 EnableSleep 状态, 返回的 JobHandle 必须隐式或显式包含
        /// 上游 dependency, 保证 BVHRefit 完成后才启动下游 Job。</para>
        /// </summary>
        /// <param name="world">物理世界引用 (需存活至 Complete②)</param>
        /// <param name="dependency">上游依赖句柄 (#11 BVHRefit 的 R2 BVHEnlargeJob)</param>
        /// <returns>SleepIslandJob 完成句柄 (或 dependency 透传)</returns>
        public static JobHandle Schedule(ref PhysicsWorld world, JobHandle dependency)
        {
            if (!world.Settings.EnableSleep) return dependency;

            var job = new SleepIslandJob
            {
                IslandStorePtr = (IslandStore*)UnsafeUtility.AddressOf(ref world.IslandStore),
                BodyCold = (SideStoreBlock*)UnsafeUtility.AddressOf(ref world.BodyCold),
                ContactStorePtr = (ContactStore*)UnsafeUtility.AddressOf(ref world.ContactStore),
                JointGlobalBlock = (SideStoreBlock*)UnsafeUtility.AddressOf(ref world.JointStore.GlobalJointBlock),
                EntityStorePtr = world.EntityStorePtr,
                ArchetypesPtr = world.ArchetypesPtr,
                MotionBitIndex = world.GatherLookupCache.MotionBitIndex,
                Dt = world.Settings.Dt.RawValue,
                SleepTimeThreshold = world.Settings.SleepTimeThreshold.RawValue,
            };

            return job.Schedule(dependency);
        }
    }

    // ╔═══════════════════════════════════════════════════════════════════════╗
    // ║ SleepIslandJob — #12 IJob (链式调度, 单线程确定性)                  ║
    // ║ 计划: impl-m06 — M06 休眠/唤醒系统                                 ║
    // ║ 文档: Docs/Modules/M06/SleepWakeLogic.md §2                       ║
    // ║       PhysicsSystemGroup.md §5: IJob (方案 B) 可链式避免额外 Complete║
    // ║ 功能: 遍历 AwakeIslands → ShouldIslandSleep → PutIslandToSleep    ║
    // ║ 依赖: refitHandle (#11) → Schedule(refitHandle) → sleepHandle     ║
    // ║       → Fork(#13 ‖ #14) → Complete()②                            ║
    // ╚═══════════════════════════════════════════════════════════════════════╝

    /// <summary>
    /// 管线步骤 #12 休眠判定 IJob。链式消费 refitHandle, 避免额外 Complete 同步点。
    /// <para>逆序遍历 AwakeIslands (swap-remove 安全), 对每个 island 判定并执行休眠。</para>
    /// <para>单线程 IJob: AwakeIslands swap-remove + SleepMask/SetIndex 修改需要确定性顺序。</para>
    /// </summary>
    [BurstCompile]
    public unsafe struct SleepIslandJob : IJob
    {
        /// <summary>IslandStore 指针 (遍历 AwakeIslands + GetIslandRef + RemoveFromAwakeList)</summary>
        [NativeDisableUnsafePtrRestriction] public IslandStore* IslandStorePtr;

        /// <summary>BodyColdData SideStoreBlock 指针 (读取 SleepTime/Threshold/Flags/BodyType/IslandNext)</summary>
        [NativeDisableUnsafePtrRestriction] public SideStoreBlock* BodyCold;

        /// <summary>ContactStore 指针 (修改 contact SetIndex)</summary>
        [NativeDisableUnsafePtrRestriction] public ContactStore* ContactStorePtr;

        /// <summary>JointStore 全局块指针 (修改 joint SetIndex)</summary>
        [NativeDisableUnsafePtrRestriction] public SideStoreBlock* JointGlobalBlock;

        /// <summary>EntityStore 指针 (解析 EntityIndex → Chunk+Row, 读取速度)</summary>
        [NativeDisableUnsafePtrRestriction] public EntityStore* EntityStorePtr;

        /// <summary>Archetype 数组指针 (获取 SoA 列偏移)</summary>
        [NativeDisableUnsafePtrRestriction] public Archetype* ArchetypesPtr;

        public int MotionBitIndex;

        /// <summary>帧时间步长 (累加到 SleepTime), Q31.32 raw</summary>
        public long Dt;

        /// <summary>休眠时间阈值 (SleepTime >= 此值才休眠), Q31.32 raw</summary>
        public long SleepTimeThreshold;

        /// <summary>
        /// 执行休眠判定与执行。逆序遍历 AwakeIslands, 对满足条件的 island 执行整岛休眠。
        /// <para>功能: M06 管线步骤 #12 核心逻辑。</para>
        /// <para>逆序遍历: swap-remove 被移动元素的原始 index > 当前 i, 不影响后续遍历。</para>
        /// <para>ShouldIslandSleep: 岛内所有 body speedSq &lt; thresholdSq 持续 TimeToSleep。</para>
        /// <para>PutIslandToSleep: SleepMask bit + 清零速度 + Contact/Joint SetIndex + AwakeIslands 移除。</para>
        /// </summary>
        public void Execute()
        {
            ref IslandStore islandStore = ref *IslandStorePtr;

            for (int i = islandStore.AwakeIslands.Length - 1; i >= 0; i--)
            {
                int islandId = islandStore.AwakeIslands[i].IslandId;
                ref Island island = ref islandStore.GetIslandRef(islandId);

                if (island.BodyCount == 0) continue;

                bool shouldSleep = SleepWake.ShouldIslandSleep(
                    ref islandStore,
                    islandId,
                    BodyCold,
                    EntityStorePtr,
                    ArchetypesPtr,
                    MotionBitIndex,
                    Dt,
                    SleepTimeThreshold);

                if (shouldSleep)
                {
                    SleepWake.PutIslandToSleep(
                        ref islandStore,
                        islandId,
                        BodyCold,
                        ref *ContactStorePtr,
                        JointGlobalBlock,
                        EntityStorePtr,
                        ArchetypesPtr,
                        MotionBitIndex);
                }
            }
        }
    }
}
