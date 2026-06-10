// ═══════════════════════════════════════════════════════════════════════════════
// SleepWake.cs
// 计划归属: impl-m06 — M06 休眠/唤醒系统 (Flag-based Sleep/Wake)
// 计划文件: .cursor/plans/ecs_physics_full_v1_3c2cbe30.plan.md
// 对应文档: Docs/Modules/Module_06_SleepSystem.md
//           Docs/Modules/M06/SleepWakeLogic.md
//           Docs/Modules/M06/SolverSetMigration.md
// 功能概述: 基于 Flag 的整岛休眠/唤醒逻辑。
//          - ShouldIslandSleep: 遍历 island body 链表, 判定是否满足休眠条件
//          - PutIslandToSleep: 设置 per-Chunk SleepMask + 修改 Contact/Joint SetIndex
//          - WakeIsland: 清除 SleepMask + 恢复 SetIndex
//          - WakeBody: 唤醒单 body 所在整岛
//          - ResetIslandSleepTimers: 重置岛内所有 body 的 SleepTime
//          零 body 数据迁移, 不操作 ConstraintGraph (全量重建策略)。
// ═══════════════════════════════════════════════════════════════════════════════

using System.Runtime.CompilerServices;
using Unity.Burst;
using Unity.Collections.LowLevel.Unsafe;
using CustomECS;

namespace CustomECS.Physics
{
    // ╔═══════════════════════════════════════════════════════════════════════╗
    // ║ SleepWake — Flag-based 休眠/唤醒静态工具类                          ║
    // ║ 计划: impl-m06 — M06 休眠/唤醒系统                                 ║
    // ║ 文档: Docs/Modules/M06/SleepWakeLogic.md                           ║
    // ║      + Docs/Modules/M06/SolverSetMigration.md                      ║
    // ║ 功能: 提供整岛休眠判定、休眠执行、唤醒执行的 Burst 兼容静态方法   ║
    // ╚═══════════════════════════════════════════════════════════════════════╝

    /// <summary>
    /// Flag-based 休眠/唤醒静态工具类。所有方法均为 Burst 兼容静态函数。
    /// <para>核心设计: SleepMask (Payload 区, word 索引) 是休眠状态的唯一来源。</para>
    /// <para>不使用 Box2D v3 的 SolverSet 数据迁移; Body 始终在原 Chunk, 只翻 bit flag。</para>
    /// <para>Contact/Joint 通过 SetIndex 标记, 下帧 PrepareColoring 自动跳过 sleeping。</para>
    /// </summary>
    [BurstCompile]
    public static unsafe class SleepWake
    {
        // ════════════════════════════════════════════════════════════════════
        //  休眠判定
        // ════════════════════════════════════════════════════════════════════

        /// <summary>
        /// 判定指定 awake island 是否满足休眠条件。遍历 island body 链表检查速度。
        /// <para>功能: M06 休眠判定 — SleepIslandSystem #12 每帧对每个 awake island 调用。</para>
        /// <para>规则: island 内所有 body 的 speedSq &lt; thresholdSq 持续 TimeToSleep 才返回 true。</para>
        /// <para>Kinematic body: 速度 > 0 时整岛不休眠; 速度 == 0 时不阻止休眠。</para>
        /// <para>EnableSleep == false 的 body: 整岛不休眠 (直接返回 false)。</para>
        /// </summary>
        /// <param name="islandStore">岛屿存储 (读取 island body 链表)</param>
        /// <param name="islandId">待判定的 island ID</param>
        /// <param name="bodyCold">BodyColdData SideStoreBlock 指针 (读取 SleepTime/Threshold/Flags/BodyType/IslandNext)</param>
        /// <param name="entityStorePtr">EntityStore 指针 (解析 EntityIndex → Chunk+Row, 读取速度)</param>
        /// <param name="archetypesPtr">Archetype 数组指针 (获取 SoA 列偏移)</param>
        /// <param name="dt">帧时间步长 (累加到 SleepTime)</param>
        /// <param name="sleepTimeThreshold">休眠时间阈值 (SleepTime >= 此值才休眠)</param>
        /// <returns>true = island 应进入休眠</returns>
        [BurstCompile]
        public static bool ShouldIslandSleep(
            ref IslandStore islandStore,
            int islandId,
            SideStoreBlock* bodyCold,
            EntityStore* entityStorePtr,
            Archetype* archetypesPtr,
            int motionBitIndex,
            long dt,
            long sleepTimeThreshold)
        {
            ref Island island = ref islandStore.GetIslandRef(islandId);

            int* islandNexts = (int*)bodyCold->GetArrayRaw(BodyColdFields.IslandNext);
            long* sleepTimes = (long*)bodyCold->GetArrayRaw(BodyColdFields.SleepTime);
            long* sleepThresholds = (long*)bodyCold->GetArrayRaw(BodyColdFields.SleepThreshold);
            byte* coldFlags = (byte*)bodyCold->GetArrayRaw(BodyColdFields.Flags);
            byte* coldBodyTypes = (byte*)bodyCold->GetArrayRaw(BodyColdFields.ColdBodyType);

            bool allSlow = true;
            long minSleepTime = long.MaxValue;

            int bodyIdx = island.HeadBody;
            while (bodyIdx != IslandConstants.NullIndex)
            {
                byte bodyType = coldBodyTypes[bodyIdx];

                if (bodyType == (byte)BodyType.Kinematic)
                {
                    long kinSpeedSq = ComputeBodySpeedSq(bodyIdx, entityStorePtr, archetypesPtr, motionBitIndex);
                    if (kinSpeedSq > 0)
                    {
                        allSlow = false;
                        break;
                    }
                    bodyIdx = islandNexts[bodyIdx];
                    continue;
                }

                byte flags = coldFlags[bodyIdx];
                bool enableSleep = (flags & (byte)BodyColdFlags.EnableSleep) != 0;
                if (!enableSleep)
                {
                    allSlow = false;
                    break;
                }

                long speedSq = ComputeBodySpeedSq(bodyIdx, entityStorePtr, archetypesPtr, motionBitIndex);
                long threshold = sleepThresholds[bodyIdx];
                long thresholdSq = MulQ32(threshold, threshold);

                if (speedSq > thresholdSq)
                {
                    sleepTimes[bodyIdx] = 0;
                    allSlow = false;
                    break;
                }
                else
                {
                    sleepTimes[bodyIdx] += dt;
                    if (sleepTimes[bodyIdx] < minSleepTime)
                        minSleepTime = sleepTimes[bodyIdx];
                }

                bodyIdx = islandNexts[bodyIdx];
            }

            if (!allSlow)
            {
                ResetIslandSleepTimers(ref islandStore, islandId, bodyCold);
                return false;
            }

            return minSleepTime >= sleepTimeThreshold;
        }

        /// <summary>
        /// 计算 body 的综合速度平方 (linVelX² + linVelY² + angVel²)。
        /// <para>功能: M06 休眠判定辅助 — 从 ECS Chunk 中读取速度数据计算 speedSq。</para>
        /// <para>通过 EntityStore 解析 EntityIndex → ArchetypeChunk → SoA 列访问。</para>
        /// <para>使用 arch->FieldStartIndices + arch->FieldOffsets 定位 PhysMotion SoA 列。</para>
        /// </summary>
        /// <param name="entityIndex">Body 的 EntityIndex</param>
        /// <param name="entityStorePtr">EntityStore 指针</param>
        /// <param name="archetypesPtr">Archetype 数组指针</param>
        /// <returns>速度平方和 (Q31.32 raw value, 定点数乘法后的原始 long)</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static long ComputeBodySpeedSq(
            int entityIndex,
            EntityStore* entityStorePtr,
            Archetype* archetypesPtr,
            int motionBitIndex)
        {
            EntityInfo* info = entityStorePtr->GetInfoUnchecked(entityIndex);
            Archetype* arch = &archetypesPtr[info->ArchetypeIndex];
            byte* chunkBuf = arch->GetChunk(info->ChunkIndex).Buffer;
            int row = info->RowInChunk;

            int motionLocalIdx = arch->GetComponentLocalIndex(motionBitIndex);
            int motionFieldStart = arch->FieldStartIndices[motionLocalIdx];

            long* linVelXArr = (long*)(chunkBuf + arch->FieldOffsets[motionFieldStart + 0]);
            long* linVelYArr = (long*)(chunkBuf + arch->FieldOffsets[motionFieldStart + 1]);
            long* angVelArr = (long*)(chunkBuf + arch->FieldOffsets[motionFieldStart + 2]);

            long vx = linVelXArr[row];
            long vy = linVelYArr[row];
            long av = angVelArr[row];

            return MulQ32(vx, vx) + MulQ32(vy, vy) + MulQ32(av, av);
        }

        /// <summary>
        /// 重置 island 内所有 body 的 SleepTime 为 0。
        /// <para>功能: M06 休眠判定失败时调用 — 岛内有任何 body 超速则整岛 timer 清零。</para>
        /// </summary>
        /// <param name="islandStore">岛屿存储</param>
        /// <param name="islandId">island ID</param>
        /// <param name="bodyCold">BodyColdData SideStoreBlock 指针</param>
        [BurstCompile]
        public static void ResetIslandSleepTimers(
            ref IslandStore islandStore,
            int islandId,
            SideStoreBlock* bodyCold)
        {
            ref Island island = ref islandStore.GetIslandRef(islandId);
            int* islandNexts = (int*)bodyCold->GetArrayRaw(BodyColdFields.IslandNext);
            long* sleepTimes = (long*)bodyCold->GetArrayRaw(BodyColdFields.SleepTime);

            int bodyIdx = island.HeadBody;
            while (bodyIdx != IslandConstants.NullIndex)
            {
                sleepTimes[bodyIdx] = 0;
                bodyIdx = islandNexts[bodyIdx];
            }
        }

        // ════════════════════════════════════════════════════════════════════
        //  休眠执行
        // ════════════════════════════════════════════════════════════════════

        /// <summary>
        /// 执行整岛休眠。设置 per-Chunk SleepMask, 清零速度, 修改 Contact/Joint SetIndex。
        /// <para>功能: M06 SleepIslandSystem #12 — 当 ShouldIslandSleep 返回 true 时调用。</para>
        /// <para>零 body 数据迁移: Body 始终在原 Chunk 原 Slot, 只翻 SleepMask bit。</para>
        /// <para>不操作 ConstraintGraph: 全量重建策略, 下帧 PrepareColoring 自动跳过 sleeping。</para>
        /// <para>设置 Contact.SetIndex = SleepingSet(3), Joint.SetIndex = SleepingSet(3)。</para>
        /// <para>从 AwakeIslands 列表中移除该 island (swap-remove)。</para>
        /// </summary>
        /// <param name="islandStore">岛屿存储 (修改 SetIndex + RemoveFromAwakeList)</param>
        /// <param name="islandId">要休眠的 island ID</param>
        /// <param name="bodyCold">BodyColdData SideStoreBlock 指针</param>
        /// <param name="contactStore">ContactStore (修改 contact SetIndex)</param>
        /// <param name="jointGlobalBlock">JointStore 全局块指针 (修改 joint SetIndex)</param>
        /// <param name="entityStorePtr">EntityStore 指针 (解析 body → Chunk+Row)</param>
        /// <param name="archetypesPtr">Archetype 数组指针</param>
        [BurstCompile]
        public static void PutIslandToSleep(
            ref IslandStore islandStore,
            int islandId,
            SideStoreBlock* bodyCold,
            ref ContactStore contactStore,
            SideStoreBlock* jointGlobalBlock,
            EntityStore* entityStorePtr,
            Archetype* archetypesPtr,
            int motionBitIndex)
        {
            ref Island island = ref islandStore.GetIslandRef(islandId);

            // === 1. Body: 设置 SleepMask + 清零速度 ===
            int* islandNexts = (int*)bodyCold->GetArrayRaw(BodyColdFields.IslandNext);
            int bodyIdx = island.HeadBody;
            while (bodyIdx != IslandConstants.NullIndex)
            {
                SetBodySleepMask(bodyIdx, entityStorePtr, archetypesPtr, true);
                ClearBodyVelocity(bodyIdx, entityStorePtr, archetypesPtr, motionBitIndex);
                bodyIdx = islandNexts[bodyIdx];
            }

            // === 2. Contact: SetIndex = SleepingSet(3) ===
            int* contactIslandNexts = (int*)contactStore.Block.GetArrayRaw(ContactFields.IslandNext);
            byte* contactSetIndices = (byte*)contactStore.Block.GetArrayRaw(ContactFields.SetIndex);
            int contactIdx = island.HeadContact;
            while (contactIdx != IslandConstants.NullIndex)
            {
                contactSetIndices[contactIdx] = (byte)IslandConstants.SleepingSetIndex;
                contactIdx = contactIslandNexts[contactIdx];
            }

            // === 3. Joint: SetIndex = SleepingSet(3) ===
            if (jointGlobalBlock != null)
            {
                int* jointIslandNexts = (int*)jointGlobalBlock->GetArrayRaw(JointGlobalFields.IslandNext);
                byte* jointSetIndices = (byte*)jointGlobalBlock->GetArrayRaw(JointGlobalFields.SetIndex);
                int jointIdx = island.HeadJoint;
                while (jointIdx != IslandConstants.NullIndex)
                {
                    jointSetIndices[jointIdx] = (byte)IslandConstants.SleepingSetIndex;
                    jointIdx = jointIslandNexts[jointIdx];
                }
            }

            // === 4. 更新 island 状态 + 从 AwakeIslands 移除 ===
            island.SetIndex = IslandConstants.SleepingSetIndex;
            islandStore.RemoveFromAwakeList(islandId);
        }

        // ════════════════════════════════════════════════════════════════════
        //  唤醒执行
        // ════════════════════════════════════════════════════════════════════

        /// <summary>
        /// 唤醒整个 island。清除 SleepMask, 重置 SleepTime, 恢复 Contact/Joint SetIndex。
        /// <para>功能: M06 唤醒触发点 — BroadPhase/NarrowPhase 碰撞唤醒, API 调用唤醒。</para>
        /// <para>若 island 已 awake (SetIndex == AwakeSetIndex), 不执行任何操作。</para>
        /// <para>不调用 ConstraintGraph.Add: 全量重建策略, 下帧 PrepareColoring 自动包含 awake contact。</para>
        /// </summary>
        /// <param name="islandStore">岛屿存储 (修改 SetIndex + AddToAwakeList)</param>
        /// <param name="islandId">要唤醒的 island ID</param>
        /// <param name="bodyCold">BodyColdData SideStoreBlock 指针</param>
        /// <param name="contactStore">ContactStore (恢复 contact SetIndex)</param>
        /// <param name="jointGlobalBlock">JointStore 全局块指针 (恢复 joint SetIndex)</param>
        /// <param name="entityStorePtr">EntityStore 指针</param>
        /// <param name="archetypesPtr">Archetype 数组指针</param>
        [BurstCompile]
        public static void WakeIsland(
            ref IslandStore islandStore,
            int islandId,
            SideStoreBlock* bodyCold,
            ref ContactStore contactStore,
            SideStoreBlock* jointGlobalBlock,
            EntityStore* entityStorePtr,
            Archetype* archetypesPtr)
        {
            ref Island island = ref islandStore.GetIslandRef(islandId);
            if (island.SetIndex == IslandConstants.AwakeSetIndex) return;

            // === 1. Body: 清 SleepMask + 重置 SleepTime ===
            int* islandNexts = (int*)bodyCold->GetArrayRaw(BodyColdFields.IslandNext);
            long* sleepTimes = (long*)bodyCold->GetArrayRaw(BodyColdFields.SleepTime);
            int bodyIdx = island.HeadBody;
            while (bodyIdx != IslandConstants.NullIndex)
            {
                SetBodySleepMask(bodyIdx, entityStorePtr, archetypesPtr, false);
                sleepTimes[bodyIdx] = 0;
                bodyIdx = islandNexts[bodyIdx];
            }

            // === 2. Contact: SetIndex = AwakeSet(2) ===
            int* contactIslandNexts = (int*)contactStore.Block.GetArrayRaw(ContactFields.IslandNext);
            byte* contactSetIndices = (byte*)contactStore.Block.GetArrayRaw(ContactFields.SetIndex);
            int contactIdx = island.HeadContact;
            while (contactIdx != IslandConstants.NullIndex)
            {
                contactSetIndices[contactIdx] = (byte)IslandConstants.AwakeSetIndex;
                contactIdx = contactIslandNexts[contactIdx];
            }

            // === 3. Joint: SetIndex = AwakeSet(2) ===
            if (jointGlobalBlock != null)
            {
                int* jointIslandNexts = (int*)jointGlobalBlock->GetArrayRaw(JointGlobalFields.IslandNext);
                byte* jointSetIndices = (byte*)jointGlobalBlock->GetArrayRaw(JointGlobalFields.SetIndex);
                int jointIdx = island.HeadJoint;
                while (jointIdx != IslandConstants.NullIndex)
                {
                    jointSetIndices[jointIdx] = (byte)IslandConstants.AwakeSetIndex;
                    jointIdx = jointIslandNexts[jointIdx];
                }
            }

            // === 4. 更新 island 状态 + 加入 AwakeIslands ===
            islandStore.AddToAwakeList(islandId);
        }

        /// <summary>
        /// 唤醒单个 body 所在的整个 island。
        /// <para>功能: M06 API 入口 — SetVelocity/ApplyForce/SetTransform 等 API 调用时唤醒 body。</para>
        /// <para>若 body 为 static (无 island) / disabled / 已 awake, 不执行任何操作。</para>
        /// <para>实际唤醒通过 WakeIsland 执行整岛唤醒。</para>
        /// </summary>
        /// <param name="islandStore">岛屿存储</param>
        /// <param name="bodyCold">BodyColdData SideStoreBlock 指针</param>
        /// <param name="contactStore">ContactStore</param>
        /// <param name="jointGlobalBlock">JointStore 全局块指针</param>
        /// <param name="entityStorePtr">EntityStore 指针</param>
        /// <param name="archetypesPtr">Archetype 数组指针</param>
        /// <param name="bodyEntityIndex">要唤醒的 body EntityIndex</param>
        [BurstCompile]
        public static void WakeBody(
            ref IslandStore islandStore,
            SideStoreBlock* bodyCold,
            ref ContactStore contactStore,
            SideStoreBlock* jointGlobalBlock,
            EntityStore* entityStorePtr,
            Archetype* archetypesPtr,
            int bodyEntityIndex)
        {
            byte* coldFlags = (byte*)bodyCold->GetArrayRaw(BodyColdFields.Flags);
            if ((coldFlags[bodyEntityIndex] & (byte)BodyColdFlags.IsDisabled) != 0) return;

            int* islandIds = (int*)bodyCold->GetArrayRaw(BodyColdFields.IslandId);
            int islandId = islandIds[bodyEntityIndex];
            if (islandId == IslandConstants.NullIndex) return;

            ref Island island = ref islandStore.GetIslandRef(islandId);
            if (island.SetIndex == IslandConstants.AwakeSetIndex) return;

            WakeIsland(ref islandStore, islandId, bodyCold, ref contactStore,
                jointGlobalBlock, entityStorePtr, archetypesPtr);
        }

        // ════════════════════════════════════════════════════════════════════
        //  SleepMask 操作 (单一来源)
        // ════════════════════════════════════════════════════════════════════

        /// <summary>
        /// 设置或清除 body 的 SleepMask bit。SleepMask 是休眠状态的唯一来源。
        /// <para>功能: M06 休眠/唤醒执行 — 定位 ECS Chunk Payload 区 SleepMask, 操作对应 bit。</para>
        /// <para>SleepMask 在 Payload 区 (紧跟 AliveMask), 格式: ulong[ceil(Cap/64)]。</para>
        /// </summary>
        /// <param name="entityIndex">Body 的 EntityIndex</param>
        /// <param name="entityStorePtr">EntityStore 指针</param>
        /// <param name="archetypesPtr">Archetype 数组指针</param>
        /// <param name="sleep">true = 设置 sleeping bit; false = 清除 sleeping bit</param>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static void SetBodySleepMask(
            int entityIndex,
            EntityStore* entityStorePtr,
            Archetype* archetypesPtr,
            bool sleep)
        {
            EntityInfo* info = entityStorePtr->GetInfoUnchecked(entityIndex);
            Archetype* arch = &archetypesPtr[info->ArchetypeIndex];
            byte* chunkBuf = arch->GetChunk(info->ChunkIndex).Buffer;
            int row = info->RowInChunk;
            int aliveMaskBytes = arch->AliveMaskBytesPerChunk;

            ulong* sleepMask = (ulong*)(chunkBuf + ArchetypeChunk.AliveMaskOffset + aliveMaskBytes);
            int word = row >> 6;
            ulong bit = 1UL << (row & 63);

            if (sleep)
                sleepMask[word] |= bit;
            else
                sleepMask[word] &= ~bit;
        }

        /// <summary>
        /// 清零 body 的线速度和角速度 (防止唤醒后残留旧速度)。
        /// <para>功能: M06 休眠执行 — PutIslandToSleep 中对每个 body 清零速度。</para>
        /// <para>使用 arch->FieldStartIndices + arch->FieldOffsets 定位 PhysMotion SoA 列。</para>
        /// </summary>
        /// <param name="entityIndex">Body 的 EntityIndex</param>
        /// <param name="entityStorePtr">EntityStore 指针</param>
        /// <param name="archetypesPtr">Archetype 数组指针</param>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static void ClearBodyVelocity(
            int entityIndex,
            EntityStore* entityStorePtr,
            Archetype* archetypesPtr,
            int motionBitIndex)
        {
            EntityInfo* info = entityStorePtr->GetInfoUnchecked(entityIndex);
            Archetype* arch = &archetypesPtr[info->ArchetypeIndex];
            byte* chunkBuf = arch->GetChunk(info->ChunkIndex).Buffer;
            int row = info->RowInChunk;

            int motionLocalIdx = arch->GetComponentLocalIndex(motionBitIndex);
            int motionFieldStart = arch->FieldStartIndices[motionLocalIdx];

            long* linVelXArr = (long*)(chunkBuf + arch->FieldOffsets[motionFieldStart + 0]);
            long* linVelYArr = (long*)(chunkBuf + arch->FieldOffsets[motionFieldStart + 1]);
            long* angVelArr = (long*)(chunkBuf + arch->FieldOffsets[motionFieldStart + 2]);

            linVelXArr[row] = 0;
            linVelYArr[row] = 0;
            angVelArr[row] = 0;
        }

        // ════════════════════════════════════════════════════════════════════
        //  Contact/Joint SetIndex 操作 (独立 SoA 字段)
        // ════════════════════════════════════════════════════════════════════

        /// <summary>
        /// 设置 Contact 的 SetIndex (独立 byte SoA 列: ContactFields.SetIndex)。
        /// <para>功能: M06 休眠/唤醒 — 修改 contact 的 SetIndex 标记 (AwakeSet=2 / SleepingSet=3)。</para>
        /// <para>PrepareColoring 通过此标记决定是否对 contact 着色 (只着色 AwakeSet)。</para>
        /// <para>设计: 独立 byte 字段, 避免与 Flags / ColorIndex 位操作冲突。
        /// 新创建 contact 必须初始化为 AwakeSetIndex(2)。</para>
        /// </summary>
        /// <param name="contactStore">ContactStore (访问 SetIndex SoA 列)</param>
        /// <param name="contactIdx">contact slot ID</param>
        /// <param name="setIndex">SetIndex 值 (AwakeSetIndex=2 / SleepingSetIndex=3)</param>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void SetContactSetIndex(ref ContactStore contactStore, int contactIdx, int setIndex)
        {
            byte* setIndices = (byte*)contactStore.Block.GetArrayRaw(ContactFields.SetIndex);
            setIndices[contactIdx] = (byte)setIndex;
        }

        /// <summary>
        /// 读取 Contact 的 SetIndex (独立 byte SoA 列: ContactFields.SetIndex)。
        /// <para>功能: M06/M03B 读取 contact 的 SetIndex 判断是否 awake。</para>
        /// </summary>
        /// <param name="contactStore">ContactStore</param>
        /// <param name="contactIdx">contact slot ID</param>
        /// <returns>SetIndex 值 (AwakeSetIndex=2 / SleepingSetIndex=3)</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int GetContactSetIndex(ref ContactStore contactStore, int contactIdx)
        {
            byte* setIndices = (byte*)contactStore.Block.GetArrayRaw(ContactFields.SetIndex);
            return setIndices[contactIdx];
        }

        /// <summary>
        /// 设置 Joint 的 SetIndex (独立 byte SoA 列: JointGlobalFields.SetIndex)。
        /// <para>功能: M06 休眠/唤醒 — 修改 joint 的 SetIndex 标记 (AwakeSet=2 / SleepingSet=3)。</para>
        /// <para>PrepareColoring 通过此标记决定是否对 joint 着色 (只着色 AwakeSet)。</para>
        /// <para>设计: 独立 byte 字段, 与 ColorIndex 完全分离, 无位操作冲突风险。
        /// 新创建 joint 必须初始化为 AwakeSetIndex(2)。</para>
        /// </summary>
        /// <param name="jointGlobalBlock">JointStore 全局块指针</param>
        /// <param name="jointIdx">joint ID</param>
        /// <param name="setIndex">SetIndex 值 (AwakeSetIndex=2 / SleepingSetIndex=3)</param>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void SetJointSetIndex(SideStoreBlock* jointGlobalBlock, int jointIdx, int setIndex)
        {
            byte* setIndices = (byte*)jointGlobalBlock->GetArrayRaw(JointGlobalFields.SetIndex);
            setIndices[jointIdx] = (byte)setIndex;
        }

        /// <summary>
        /// 读取 Joint 的 SetIndex (独立 byte SoA 列: JointGlobalFields.SetIndex)。
        /// <para>功能: M06/M03B 读取 joint 的 SetIndex 判断是否 awake。</para>
        /// </summary>
        /// <param name="jointGlobalBlock">JointStore 全局块指针</param>
        /// <param name="jointIdx">joint ID</param>
        /// <returns>SetIndex 值 (AwakeSetIndex=2 / SleepingSetIndex=3)</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int GetJointSetIndex(SideStoreBlock* jointGlobalBlock, int jointIdx)
        {
            byte* setIndices = (byte*)jointGlobalBlock->GetArrayRaw(JointGlobalFields.SetIndex);
            return setIndices[jointIdx];
        }

        // ════════════════════════════════════════════════════════════════════
        //  Q31.32 定点数辅助
        // ════════════════════════════════════════════════════════════════════

        /// <summary>
        /// Q31.32 定点数乘法 (raw long × raw long → raw long)。
        /// <para>功能: M06 休眠判定 — 计算 speedSq 和 thresholdSq 时使用。</para>
        /// <para>算法: 将 64-bit 拆分为高低 32-bit 四部分乘积后组合, 确保跨平台 bit-exact。</para>
        /// </summary>
        /// <param name="xl">Q31.32 raw value A</param>
        /// <param name="yl">Q31.32 raw value B</param>
        /// <returns>A × B 的 Q31.32 raw value</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static long MulQ32(long xl, long yl)
        {
            var xlo = (ulong)(xl & 0xFFFFFFFF);
            var xhi = xl >> 32;
            var ylo = (ulong)(yl & 0xFFFFFFFF);
            var yhi = yl >> 32;
            var lolo = xlo * ylo;
            var lohi = (long)xlo * yhi;
            var hilo = xhi * (long)ylo;
            var hihi = xhi * yhi;
            return (long)(lolo >> 32) + lohi + hilo + (hihi << 32);
        }

        // ════════════════════════════════════════════════════════════════════
        //  查询辅助
        // ════════════════════════════════════════════════════════════════════

        /// <summary>
        /// 查询 body 是否处于休眠状态 (读取 SleepMask bit)。
        /// <para>功能: M06 查询接口 — BroadPhase/NarrowPhase 碰撞时判断是否需要唤醒。</para>
        /// </summary>
        /// <param name="entityIndex">Body 的 EntityIndex</param>
        /// <param name="entityStorePtr">EntityStore 指针</param>
        /// <param name="archetypesPtr">Archetype 数组指针</param>
        /// <returns>true = body 处于休眠状态</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool IsBodySleeping(
            int entityIndex,
            EntityStore* entityStorePtr,
            Archetype* archetypesPtr)
        {
            EntityInfo* info = entityStorePtr->GetInfoUnchecked(entityIndex);
            Archetype* arch = &archetypesPtr[info->ArchetypeIndex];
            byte* chunkBuf = arch->GetChunk(info->ChunkIndex).Buffer;
            int row = info->RowInChunk;
            int aliveMaskBytes = arch->AliveMaskBytesPerChunk;

            ulong* sleepMask = (ulong*)(chunkBuf + ArchetypeChunk.AliveMaskOffset + aliveMaskBytes);
            int word = row >> 6;
            ulong bit = 1UL << (row & 63);

            return (sleepMask[word] & bit) != 0;
        }
    }
}
