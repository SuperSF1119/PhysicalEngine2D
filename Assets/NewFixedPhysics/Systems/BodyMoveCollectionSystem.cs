// ═══════════════════════════════════════════════════════════════════════════════
// BodyMoveCollectionSystem.cs
// 计划归属: impl-m04 — M04 事件系统 (Body 移动事件收集管线步骤 #14)
// 计划文件: .cursor/plans/ecs_physics_full_v1_3c2cbe30.plan.md
// 对应文档: Docs/Modules/M04/BodyMoveCollectorJob.md
// 功能概述: 管线步骤 #14 BodyMoveCollectionSystem。
//          遍历所有 awake body (SimToEntity 映射), 从 ECS PhysTransform 读取最终位置,
//          产出 BodyMoveEvent 供渲染侧同步 transform (视觉 interpolation 源数据)。
//          使用 IJobParallelFor + NativeList.ParallelWriter 并行写入。
//          FellAsleep 标志: 检查 SleepMask (M06 SleepIslandSystem #12 设置) — 本帧刚入睡则 =1。
//          Fork-Join: 与 #13 EventCollectorJob 并行, 写 EventBuffers.BodyMoveEvents (独占 NativeList)。
// ═══════════════════════════════════════════════════════════════════════════════

using System.Runtime.CompilerServices;
using Unity.Burst;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Jobs;
using CustomECS;

namespace CustomECS.Physics
{
    // ╔═══════════════════════════════════════════════════════════════════════╗
    // ║ BodyMoveCollectionSystem — 管线步骤 #14 入口                         ║
    // ║ 计划: impl-m04 — M04 Body 移动事件收集                               ║
    // ║ 文档: Docs/Modules/M04/BodyMoveCollectorJob.md                      ║
    // ║ 功能: 遍历 awake body → BodyMoveEvent, 供渲染侧 transform 同步      ║
    // ║ 线程模型: IJobParallelFor + NativeList.ParallelWriter               ║
    // ║ Fork-Join: 与 #13 EventCollectorJob 并行, 无数据冲突               ║
    // ╚═══════════════════════════════════════════════════════════════════════╝

    /// <summary>
    /// 管线步骤 #14: Body 移动事件收集。调度 BodyMoveCollectorJob (IJobParallelFor)。
    /// <para>与 EventCollectionSystem (#13) 从同一依赖 Fork 并行, 最后 Join + Complete②。</para>
    /// <para>使用 ParallelWriter + AddNoResize 并行写入 (需预分配容量 = awakeBodyCount)。</para>
    /// <para>用户通过 PhysicsWorld.GetBodyEvents() 获取只读视图消费。</para>
    /// </summary>
    public static unsafe class BodyMoveCollectionSystem
    {
        /// <summary>
        /// 调度 BodyMoveCollectorJob, 返回 JobHandle 用于 Fork-Join。
        /// <para>功能: M04 管线步骤 #14 — 为每个 awake body 产出 BodyMoveEvent (含最终 transform)。</para>
        /// <para>调用时机: PhysicsSystemGroup.Update 中, SleepSystem (#12) 之后, Fork 分支之一。</para>
        /// <para>主线程准备: EnsureBodyMoveCapacity (预分配, 避免 ParallelWriter 扩容)。</para>
        /// </summary>
        /// <param name="world">物理世界引用 (需存活至 Complete)</param>
        /// <param name="dependency">输入依赖 (来自 #12 SleepIslandSystem)</param>
        /// <returns>Body 移动事件收集 Job 完成句柄</returns>
        public static JobHandle Schedule(ref PhysicsWorld world, JobHandle dependency)
        {
            var bodySimSoA = BodySimSoA.FromBlock(ref world.BodySimBlock);
            int awakeBodyCount = world.SolverBodyCount;

            if (awakeBodyCount <= 0)
                return dependency;

            // 主线程预分配 (ParallelWriter.AddNoResize 要求足够容量)
            world.Events.EnsureBodyMoveCapacity(awakeBodyCount);

            var job = new BodyMoveCollectorJob
            {
                SimToEntity = bodySimSoA.SimToEntity,
                EntityStore = world.EntityStorePtr,
                Archetypes = world.ArchetypesPtr,
                TransformBitIndex = world.GatherLookupCache.TransformBitIndex,
                WorldIndex = world.Settings.WorldIndex,
                Writer = world.Events.BodyMoveEvents.AsParallelWriter(),
            };

            return job.Schedule(awakeBodyCount, 64, dependency);
        }
    }

    // ╔═══════════════════════════════════════════════════════════════════════╗
    // ║ BodyMoveCollectorJob — #14 IJobParallelFor                         ║
    // ║ 计划: impl-m04 — M04 Body 移动事件收集                              ║
    // ║ 文档: Docs/Modules/M04/BodyMoveCollectorJob.md                     ║
    // ║ 功能: per-body 并行: SimToEntity → ECS PhysTransform → BodyMoveEvent║
    // ║ Fork-Join: 写 EventBuffers.BodyMoveEvents (ParallelWriter, 独占)   ║
    // ║ 与 #13 EventCollectorJob 无数据冲突 (PhysicsSystemGroup.md §7.5)   ║
    // ╚═══════════════════════════════════════════════════════════════════════╝

    /// <summary>
    /// 管线步骤 #14 Body 移动事件并行收集 Job。
    /// <para>遍历 awake body [1..N] → EntityStore 定位 Chunk → PhysTransform SoA → BodyMoveEvent。</para>
    /// <para>FellAsleep: 检查 SleepMask (M06 SleepIslandSystem #12 设置) — 本帧刚入睡则 =1。</para>
    /// <para>Execute(int index): index ∈ [0, awakeBodyCount), simIndex = index + 1 (跳过哨兵)。</para>
    /// </summary>
    [BurstCompile]
    public unsafe struct BodyMoveCollectorJob : IJobParallelFor
    {
        /// <summary>SimIndex → EntityIndex 反向映射 (BodySimSoA.SimToEntity)</summary>
        [ReadOnly] [NativeDisableUnsafePtrRestriction] public int* SimToEntity;

        /// <summary>EntityStore 指针 (定位 Archetype/Chunk/Row)</summary>
        [ReadOnly] [NativeDisableUnsafePtrRestriction] public EntityStore* EntityStore;

        /// <summary>Archetype 数组指针 (PhysTransform SoA 列访问)</summary>
        [ReadOnly] [NativeDisableUnsafePtrRestriction] public Archetype* Archetypes;

        public int TransformBitIndex;

        /// <summary>世界索引 (构造 BodyHandle 用)</summary>
        public byte WorldIndex;

        /// <summary>BodyMoveEvents 并行写入器 (AddNoResize, 要求预分配容量)</summary>
        public NativeList<BodyMoveEvent>.ParallelWriter Writer;

        /// <summary>
        /// 处理单个 awake body: 读取最终 PhysTransform, 产出 BodyMoveEvent。
        /// <para>功能: SimToEntity[simIndex] → EntityStore 定位 → PhysTransform 读取 → Writer.AddNoResize。</para>
        /// <para>FellAsleep: SleepMask bit 检测 — body 在 Gather(#04) 时 awake, SleepIslandSystem(#12) 后
        /// 可能已入睡, 最后一帧事件带 FellAsleep=1 通知渲染侧停止插值。</para>
        /// </summary>
        /// <param name="index">线程索引 [0, awakeBodyCount), simIndex = index + 1</param>
        public void Execute(int index)
        {
            int simIdx = index + 1; // simIndex 0 = 哨兵, 有效 body 从 1 开始
            int entityIndex = SimToEntity[simIdx];
            if (entityIndex <= 0) return;

            EntityInfo* info = EntityStore->GetInfoUnchecked(entityIndex);
            if (info->ArchetypeIndex < 0) return;

            Archetype* arch = &Archetypes[info->ArchetypeIndex];
            byte* chunkBuf = arch->GetChunk(info->ChunkIndex).Buffer;
            int row = info->RowInChunk;

            int xfLocal = arch->GetComponentLocalIndex(TransformBitIndex);
            int xfField = arch->FieldStartIndices[xfLocal];
            long* srcPosX = (long*)(chunkBuf + arch->FieldOffsets[xfField + 0]);
            long* srcPosY = (long*)(chunkBuf + arch->FieldOffsets[xfField + 1]);
            long* srcRotC = (long*)(chunkBuf + arch->FieldOffsets[xfField + 2]);
            long* srcRotS = (long*)(chunkBuf + arch->FieldOffsets[xfField + 3]);

            FP posX = FP.FromRaw(srcPosX[row]);
            FP posY = FP.FromRaw(srcPosY[row]);
            FP rotC = FP.FromRaw(srcRotC[row]);
            FP rotS = FP.FromRaw(srcRotS[row]);

            int aliveMaskBytes = arch->AliveMaskBytesPerChunk;
            ulong* sleepMask = (ulong*)(chunkBuf + ArchetypeChunk.AliveMaskOffset + aliveMaskBytes);
            int word = row >> 6;
            ulong bit = 1UL << (row & 63);
            byte fellAsleep = (byte)((sleepMask[word] & bit) != 0 ? 1 : 0);

            var entity = new EcsEntity(entityIndex, info->Version);
            var bodyHandle = new BodyHandle(entity, WorldIndex);

            Writer.AddNoResize(new BodyMoveEvent
            {
                Position = new FVector2(posX, posY),
                Rotation = new FRot(rotC, rotS),
                BodyId = bodyHandle,
                FellAsleep = fellAsleep,
            });
        }
    }
}
