// ═══════════════════════════════════════════════════════════════════════════════
// EventCollectionSystem.cs
// 计划归属: impl-m04 — M04 事件系统 (事件收集管线步骤 #13)
// 计划文件: .cursor/plans/ecs_physics_full_v1_3c2cbe30.plan.md
// 对应文档: Docs/Modules/M04/EventCollectorJob.md
// 功能概述: 管线步骤 #13 EventCollectionSystem。
//          两阶段事件收集:
//            Phase 1: 遍历 ContactStore 中所有活跃 contact, 检查 SimFlags 产生 Contact begin/end/hit 事件;
//            Phase 2: 遍历 SensorStore 中 HasChanges 的 Sensor, merge-sort 产生 Sensor begin/end 事件。
//          单线程 IJob (确定性事件顺序, NativeList.Add 非线程安全)。
//          在 SleepSystem (#12) 后执行, 用户帧消费前完成。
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
    // ║ EventCollectionSystem — 管线步骤 #13 入口                            ║
    // ║ 计划: impl-m04 — M04 事件收集                                        ║
    // ║ 文档: Docs/Modules/M04/EventCollectorJob.md                         ║
    // ║ 功能: ClearAll → EventCollectorJob (Contact Phase1 + Sensor Phase2) ║
    // ╚═══════════════════════════════════════════════════════════════════════╝

    /// <summary>
    /// 管线步骤 #13: 事件收集。ClearAll → EventCollectorJob。
    /// <para>在 SleepSystem (#12) 后执行, 确保 ContactStore 的 Touching/Hit 状态已最终确定。</para>
    /// <para>执行后 EventBuffers 中包含当前帧所有 Contact/Sensor 事件, 用户可消费。</para>
    /// </summary>
    public static unsafe class EventCollectionSystem
    {
        /// <summary>
        /// 调度事件收集 Job。ClearAll (主线程) → EventCollectorJob (IJob, 单线程确定性)。
        /// <para>功能: M04 管线步骤 #13 — 产生 ContactBegin/End/Hit + SensorBegin/End 事件。</para>
        /// <para>调用时机: PhysicsSystemGroup.Update 中, SleepSystem (#12) 之后, Fork 分支之一。</para>
        /// <para>返回 JobHandle 用于 Fork-Join (与 #14 BodyMoveCollection 并行)。</para>
        /// <para>ClearAll 在主线程完成 (调度前), 保证与 #14 EnsureBodyMoveCapacity 无竞争。</para>
        /// </summary>
        /// <param name="world">物理世界引用 (需存活至 Complete)</param>
        /// <param name="dependency">输入依赖 (来自 #12 SleepIslandSystem)</param>
        /// <returns>事件收集 Job 完成句柄</returns>
        public static JobHandle Schedule(ref PhysicsWorld world, JobHandle dependency)
        {
            // ClearAll 必须在调度前 (主线程), 不可放入 Job 内 — #14 的 EnsureBodyMoveCapacity 也在主线程
            world.Events.ClearAll();

            int contactCount = world.ContactStore.Block.Count;
            bool hasContacts = contactCount > 0;

            var job = new EventCollectorJob
            {
                ContactFlags = hasContacts
                    ? (int*)world.ContactStore.Block.GetArrayRaw(ContactFields.Flags) : null,
                ContactPackedShapeIds = hasContacts
                    ? (int*)world.ContactStore.Block.GetArrayRaw(ContactFields.PackedShapeIds) : null,
                ContactManifolds = hasContacts
                    ? (byte*)world.ContactStore.Block.GetArrayRaw(ContactFields.Manifolds) : null,
                ContactCapacity = hasContacts ? world.ContactStore.Block.Capacity : 0,
                HitThresholdRaw = world.Settings.HitEventThreshold.RawValue,
                WorldIndex = world.Settings.WorldIndex,
                EntityStore = world.EntityStorePtr,
                Archetypes = world.ArchetypesPtr,
                EventsPtr = (EventBuffers*)UnsafeUtility.AddressOf(ref world.Events),
                SensorStorePtr = (SensorStore*)UnsafeUtility.AddressOf(ref world.SensorStore),
                SensorCapacity = world.SensorStore.Block.Capacity,
            };

            return job.Schedule(dependency);
        }

        /// <summary>
        /// Phase 1: 遍历 ContactStore 所有活跃 contact, 收集 Contact begin/end/hit 事件。
        /// <para>功能: 检查 ContactFlag.StartedTouching / StoppedTouching → ContactBegin/End;
        /// 检查 EnableHitEvent + MaxNormalImpulse > threshold → ContactHit。
        /// ShapeHandle 从 PackedShapeIds 构造, Revision 从 ShapeCold companion 查询。
        /// 处理后清除 StartedTouching / StoppedTouching 瞬态标志。</para>
        /// </summary>
        /// <param name="flags">ContactStore.Flags SoA (int per slot)</param>
        /// <param name="packedShapeIds">ContactStore.PackedShapeIds SoA (int×2 per slot: PackedShapeIdA, PackedShapeIdB)</param>
        /// <param name="manifolds">ContactStore.Manifolds SoA (Manifold AoS, ManifoldSize per slot)</param>
        /// <param name="contactCapacity">ContactStore.Block.Capacity — FreeList 模式需扫描全容量范围</param>
        /// <param name="hitThreshold">Hit 事件冲量阈值 (来自 PhysicsSettings.HitEventThreshold)</param>
        /// <param name="worldIndex">世界索引 (用于构造 ShapeHandle)</param>
        /// <param name="entityStore">EntityStore 指针 (用于查询 ShapeCold.Revision)</param>
        /// <param name="archetypes">Archetype 数组指针 (用于定位 companion chunk)</param>
        /// <param name="events">事件缓冲区引用 (追加事件)</param>
        internal static void CollectContactEventsInternal(
            int* flags, int* packedShapeIds, byte* manifolds,
            int contactCapacity,
            long hitThresholdRaw, byte worldIndex,
            EntityStore* entityStore, Archetype* archetypes,
            ref EventBuffers events)
        {
            const int startedTouching = (int)ContactFlag.StartedTouching;
            const int stoppedTouching = (int)ContactFlag.StoppedTouching;
            const int enableHitEvent = (int)ContactFlag.EnableHitEvent;
            const int enableContactEvent = (int)ContactFlag.EnableContactEvent;
            const int touching = (int)ContactFlag.Touching;
            const int frameAlive = (int)ContactFlag.FrameAlive;
            const int clearMask = ~(startedTouching | stoppedTouching);

            for (int i = 0; i < contactCapacity; i++)
            {
                int f = flags[i];

                // 跳过真正空闲的槽位, 但必须处理两类 contact:
                //   1. FrameAlive: 本帧活跃 (可产生 Begin / Hit 事件)
                //   2. StoppedTouching: 本帧从 NarrowPhase 消失的 stale contact
                //      (MergeContacts.Sweep 已设置 StoppedTouching, 需要在此帧发出 ContactEnd)
                if ((f & (frameAlive | stoppedTouching)) == 0)
                    continue;

                bool hasContactEvent = (f & enableContactEvent) != 0;

                // ── ContactBeginTouchEvent ──
                if ((f & startedTouching) != 0 && hasContactEvent)
                {
                    events.ContactBeginEvents.Add(MakeContactBeginEvent(
                        packedShapeIds, i, worldIndex, entityStore, archetypes));
                }

                // ── ContactEndTouchEvent ──
                if ((f & stoppedTouching) != 0 && hasContactEvent)
                {
                    events.ContactEndEvents.Add(MakeContactEndEvent(
                        packedShapeIds, i, worldIndex, entityStore, archetypes));
                }

                // ── ContactHitEvent ──
                if ((f & touching) != 0 && (f & enableHitEvent) != 0)
                {
                    CollectHitEvent(packedShapeIds, manifolds, i,
                        hitThresholdRaw, worldIndex, entityStore, archetypes, ref events);
                }

                // 清除瞬态标志 (StartedTouching / StoppedTouching, 仅本帧有效)
                flags[i] = f & clearMask;
            }
        }

        /// <summary>
        /// 从 PackedShapeId 解析出完整的 ShapeHandle, 包含正确的 EntityIndex, SlotIndex 和 Revision。
        /// <para>功能: PackedShapeId 编码为 EntityIndex(24)|SlotIndex(8)。
        /// Revision 从 entity 所在 Archetype Chunk 的 Companion Slot 中读取 ShapeCold.Revision。
        /// CompanionLayouts[2] = ShapeCold 层 (布局: [0]=ShapeBP, [1]=ShapeMat, [2]=ShapeCold)。</para>
        /// </summary>
        /// <param name="packedShapeId">管线内部 PackedShapeId: EntityIndex(24)|SlotIndex(8)</param>
        /// <param name="worldIndex">世界实例索引</param>
        /// <param name="entityStore">EntityStore 指针</param>
        /// <param name="archetypes">Archetype 数组指针</param>
        /// <returns>包含正确 EntityIndex, SlotIndex, WorldIndex, Revision 的 ShapeHandle</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal static ShapeHandle ResolveShapeHandle(
            int packedShapeId, byte worldIndex,
            EntityStore* entityStore, Archetype* archetypes)
        {
            int entityIndex = packedShapeId & 0x00FFFFFF;
            int slotIndex = (packedShapeId >> 24) & 0xFF;

            EntityInfo* info = entityStore->GetInfoUnchecked(entityIndex);
            if (info->ArchetypeIndex < 0)
                return new ShapeHandle(packedShapeId, worldIndex, 0);

            Archetype* arch = &archetypes[info->ArchetypeIndex];
            ArchetypeChunk chunk = arch->GetChunk(info->ChunkIndex);
            byte* companion = chunk.GetCompanionSlot(slotIndex);
            if (companion == null)
                return new ShapeHandle(packedShapeId, worldIndex, 0);

            int coldOffset = arch->CompanionLayouts[2].Offset;
            ShapeCold* coldArr = (ShapeCold*)(companion + coldOffset);
            ushort revision = coldArr[info->RowInChunk].Revision;

            return new ShapeHandle(packedShapeId, worldIndex, revision);
        }

        /// <summary>
        /// 检查 Manifold 中最大法向冲量是否超过阈值, 超过则产生 ContactHitEvent。
        /// <para>功能: MaxNormalImpulse 来自 StoreImpulses (#08) 写回后的值。
        /// ShapeHandle 从 PackedShapeIds 构造, Revision 从 ShapeCold companion 查询。</para>
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static void CollectHitEvent(
            int* packedShapeIds, byte* manifolds, int contactIdx,
            long hitThresholdRaw, byte worldIndex,
            EntityStore* entityStore, Archetype* archetypes,
            ref EventBuffers events)
        {
            ref Manifold m = ref *(Manifold*)(manifolds + contactIdx * ContactFields.ManifoldSize);

            if (m.PointCount <= 0)
                return;

            long maxImpulse = m.Point1.MaxNormalImpulse.RawValue;
            if (m.PointCount > 1 && m.Point2.MaxNormalImpulse.RawValue > maxImpulse)
                maxImpulse = m.Point2.MaxNormalImpulse.RawValue;

            if (maxImpulse > hitThresholdRaw)
            {
                int packedA = packedShapeIds[contactIdx * 2];
                int packedB = packedShapeIds[contactIdx * 2 + 1];

                events.ContactHitEvents.Add(new ContactHitEvent
                {
                    ShapeA = ResolveShapeHandle(packedA, worldIndex, entityStore, archetypes),
                    ShapeB = ResolveShapeHandle(packedB, worldIndex, entityStore, archetypes),
                    Point = m.Point1.Point,
                    Normal = m.Normal,
                    ApproachSpeed = FP.FromRaw(maxImpulse),
                });
            }
        }

        /// <summary>
        /// 从 PackedShapeIds 构造 ContactBeginTouchEvent, ShapeHandle 含正确的 SlotIndex + Revision。
        /// <para>功能: 从 ContactStore.PackedShapeIds 读取双方 PackedShapeId, 通过 companion 查询 Revision。</para>
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static ContactBeginTouchEvent MakeContactBeginEvent(
            int* packedShapeIds, int contactIdx, byte worldIndex,
            EntityStore* entityStore, Archetype* archetypes)
        {
            int packedA = packedShapeIds[contactIdx * 2];
            int packedB = packedShapeIds[contactIdx * 2 + 1];
            return new ContactBeginTouchEvent
            {
                ShapeA = ResolveShapeHandle(packedA, worldIndex, entityStore, archetypes),
                ShapeB = ResolveShapeHandle(packedB, worldIndex, entityStore, archetypes),
            };
        }

        /// <summary>
        /// 从 PackedShapeIds 构造 ContactEndTouchEvent, ShapeHandle 含正确的 SlotIndex + Revision。
        /// <para>功能: 从 ContactStore.PackedShapeIds 读取双方 PackedShapeId, 通过 companion 查询 Revision。</para>
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static ContactEndTouchEvent MakeContactEndEvent(
            int* packedShapeIds, int contactIdx, byte worldIndex,
            EntityStore* entityStore, Archetype* archetypes)
        {
            int packedA = packedShapeIds[contactIdx * 2];
            int packedB = packedShapeIds[contactIdx * 2 + 1];
            return new ContactEndTouchEvent
            {
                ShapeA = ResolveShapeHandle(packedA, worldIndex, entityStore, archetypes),
                ShapeB = ResolveShapeHandle(packedB, worldIndex, entityStore, archetypes),
            };
        }

        // ════════════════════════════════════════════════════════════════════
        //  Phase 2: Sensor 事件收集 (merge-sort 双缓冲 Overlaps)
        // ════════════════════════════════════════════════════════════════════

        /// <summary>
        /// Phase 2: 遍历 SensorStore, 对 HasChanges==1 的 Sensor 执行 merge-sort 事件检测。
        /// <para>功能: Overlaps1 (上帧) vs Overlaps2 (本帧) 双指针 merge 比较:
        /// 上帧有 + 本帧无 → SensorEndTouchEvent;
        /// 本帧有 + 上帧无 → SensorBeginTouchEvent;
        /// 同 ShapeIndex 但 Generation 变化 → End 旧 + Begin 新;
        /// 两者相同 → persisted, 无事件。</para>
        /// <para>复杂度: O(S × K), S = 有变更的 Sensor 数, K = 平均 overlap 数。</para>
        /// <para>对标 Box2D v3 sensor.c 行 296-372。</para>
        /// </summary>
        /// <param name="sensorStore">SensorStore 引用 (读取 Overlaps + Identity 字段)</param>
        /// <param name="worldIndex">世界索引 (构造 ShapeHandle 用)</param>
        /// <param name="entityStore">EntityStore 指针 (Revision 查询用)</param>
        /// <param name="archetypes">Archetype 数组指针 (companion chunk 访问用)</param>
        /// <param name="events">事件缓冲区引用 (追加 Sensor 事件)</param>
        internal static void CollectSensorEventsInternal(
            SensorStore* sensorStore,
            byte worldIndex,
            EntityStore* entityStore, Archetype* archetypes,
            ref EventBuffers events)
        {
            int capacity = sensorStore->Block.Capacity;
            int* hasChanges = (int*)sensorStore->Block.GetArrayRaw(SensorFields.HasChanges);
            int* shapeIndices = (int*)sensorStore->Block.GetArrayRaw(SensorFields.ShapeIndex);
            int* shapeGens = (int*)sensorStore->Block.GetArrayRaw(SensorFields.ShapeGeneration);
            int* sensorFlags = (int*)sensorStore->Block.GetArrayRaw(SensorFields.Flags);

            for (int i = 0; i < capacity; i++)
            {
                int f = sensorFlags[i];
                if ((f & SensorFields.FlagAlive) == 0) continue;
                if ((f & SensorFields.FlagEnableEvents) == 0) continue;
                if (hasChanges[i] == 0) continue;

                int sensorPackedId = shapeIndices[i];
                ShapeHandle sensorHandle = ResolveShapeHandle(
                    sensorPackedId, worldIndex, entityStore, archetypes);

                DetectSensorEvents(
                    ref sensorStore->Overlaps1[i],
                    ref sensorStore->Overlaps2[i],
                    sensorHandle, worldIndex,
                    entityStore, archetypes,
                    ref events);
            }
        }

        /// <summary>
        /// 双指针 merge 比较两个已排序 Overlap 列表, 产生 SensorBegin/End 事件。
        /// <para>功能: O(n+m) 确定性事件顺序。
        /// 对标 Box2D v3 sensor.c L296-372 DetectSensorEvents。</para>
        /// </summary>
        /// <param name="prev">上一帧排序重叠列表 (Overlaps1)</param>
        /// <param name="curr">当前帧排序重叠列表 (Overlaps2)</param>
        /// <param name="sensorHandle">Sensor 方 ShapeHandle</param>
        /// <param name="worldIndex">世界索引</param>
        /// <param name="entityStore">EntityStore (Revision 查询)</param>
        /// <param name="archetypes">Archetype 数组 (companion 访问)</param>
        /// <param name="events">事件缓冲区引用</param>
        private static void DetectSensorEvents(
            ref SensorOverlapList prev,
            ref SensorOverlapList curr,
            ShapeHandle sensorHandle, byte worldIndex,
            EntityStore* entityStore, Archetype* archetypes,
            ref EventBuffers events)
        {
            int i1 = 0, i2 = 0;
            int count1 = prev.Length, count2 = curr.Length;

            while (i1 < count1 && i2 < count2)
            {
                var r1 = prev.Ptr[i1];
                var r2 = curr.Ptr[i2];

                if (r1.ShapeIndex == r2.ShapeIndex)
                {
                    if (r1.Generation < r2.Generation)
                    {
                        // Shape 被销毁后重建 (generation 递增) → End 旧的
                        events.SensorEndEvents.Add(new SensorEndTouchEvent
                        {
                            SensorShapeId = sensorHandle,
                            VisitorShapeId = new ShapeHandle(r1.ShapeIndex, worldIndex, r1.Generation),
                        });
                        i1++;
                    }
                    else if (r1.Generation > r2.Generation)
                    {
                        // 新 generation (理论上不应发生, 防御性处理) → Begin 新的
                        events.SensorBeginEvents.Add(new SensorBeginTouchEvent
                        {
                            SensorShapeId = sensorHandle,
                            VisitorShapeId = ResolveShapeHandle(
                                r2.ShapeIndex, worldIndex, entityStore, archetypes),
                        });
                        i2++;
                    }
                    else
                    {
                        // persisted — 同 ShapeIndex + 同 Generation → 无事件
                        i1++;
                        i2++;
                    }
                }
                else if (r1.ShapeIndex < r2.ShapeIndex)
                {
                    // 上帧有, 本帧无 → SensorEnd
                    events.SensorEndEvents.Add(new SensorEndTouchEvent
                    {
                        SensorShapeId = sensorHandle,
                        VisitorShapeId = new ShapeHandle(r1.ShapeIndex, worldIndex, r1.Generation),
                    });
                    i1++;
                }
                else
                {
                    // 本帧有, 上帧无 → SensorBegin
                    events.SensorBeginEvents.Add(new SensorBeginTouchEvent
                    {
                        SensorShapeId = sensorHandle,
                        VisitorShapeId = ResolveShapeHandle(
                            r2.ShapeIndex, worldIndex, entityStore, archetypes),
                    });
                    i2++;
                }
            }

            // 剩余上帧 → 全部 End
            while (i1 < count1)
            {
                var r1 = prev.Ptr[i1];
                events.SensorEndEvents.Add(new SensorEndTouchEvent
                {
                    SensorShapeId = sensorHandle,
                    VisitorShapeId = new ShapeHandle(r1.ShapeIndex, worldIndex, r1.Generation),
                });
                i1++;
            }

            // 剩余本帧 → 全部 Begin
            while (i2 < count2)
            {
                var r2 = curr.Ptr[i2];
                events.SensorBeginEvents.Add(new SensorBeginTouchEvent
                {
                    SensorShapeId = sensorHandle,
                    VisitorShapeId = ResolveShapeHandle(
                        r2.ShapeIndex, worldIndex, entityStore, archetypes),
                });
                i2++;
            }
        }
    }

    // ╔═══════════════════════════════════════════════════════════════════════╗
    // ║ EventCollectorJob — #13 事件收集 IJob                               ║
    // ║ 计划: impl-m04 — M04 事件系统                                       ║
    // ║ 文档: Docs/Modules/M04/EventCollectorJob.md                        ║
    // ║ 功能: Contact Phase1 (begin/end/hit) + Sensor Phase2 (merge-sort)  ║
    // ║ 线程模型: IJob 单线程 — 保证确定性事件顺序, NativeList.Add 非线程安全 ║
    // ╚═══════════════════════════════════════════════════════════════════════╝

    /// <summary>
    /// 管线步骤 #13 事件收集 Job (单线程, 确定性事件顺序)。
    /// <para>Phase 1: 遍历 ContactStore 产生 Contact begin/end/hit 事件。</para>
    /// <para>Phase 2: 遍历 SensorStore 有变更的 Sensor, merge-sort 产生 Sensor begin/end 事件。</para>
    /// <para>Fork-Join: 与 #14 BodyMoveCollectorJob 并行, 写不同 NativeList 无冲突。</para>
    /// </summary>
    [BurstCompile]
    public unsafe struct EventCollectorJob : IJob
    {
        /// <summary>ContactStore.Flags SoA (Phase 1 读+写瞬态标志清除)</summary>
        [NativeDisableUnsafePtrRestriction] public int* ContactFlags;

        /// <summary>ContactStore.PackedShapeIds SoA</summary>
        [NativeDisableUnsafePtrRestriction] public int* ContactPackedShapeIds;

        /// <summary>ContactStore.Manifolds SoA (AoS, ManifoldSize per slot)</summary>
        [NativeDisableUnsafePtrRestriction] public byte* ContactManifolds;

        /// <summary>ContactStore.Block.Capacity (FreeList 模式需全扫描)</summary>
        public int ContactCapacity;

        /// <summary>Hit 事件冲量阈值 (Q31.32 RawValue)</summary>
        public long HitThresholdRaw;

        /// <summary>世界索引 (ShapeHandle 构造用)</summary>
        public byte WorldIndex;

        /// <summary>EntityStore 指针 (Revision 查询用)</summary>
        [NativeDisableUnsafePtrRestriction] public EntityStore* EntityStore;

        /// <summary>Archetype 数组指针 (companion chunk 访问用)</summary>
        [NativeDisableUnsafePtrRestriction] public Archetype* Archetypes;

        /// <summary>EventBuffers 指针 (Contact/Sensor/Hit 事件写入)</summary>
        [NativeDisableUnsafePtrRestriction] public EventBuffers* EventsPtr;

        /// <summary>SensorStore 指针 (Phase 2 Sensor 事件源)</summary>
        [NativeDisableUnsafePtrRestriction] public SensorStore* SensorStorePtr;

        /// <summary>SensorStore.Block.Capacity</summary>
        public int SensorCapacity;

        /// <summary>
        /// 执行事件收集: Phase 1 (Contact) → Phase 2 (Sensor)。
        /// <para>功能: 遍历 ContactStore/SensorStore, 收集本帧所有物理事件。</para>
        /// <para>写入目标: EventsPtr 指向的 EventBuffers 内各 NativeList。</para>
        /// </summary>
        public void Execute()
        {
            ref EventBuffers events = ref *EventsPtr;

            // ──── Phase 1: Contact 事件 ────
            if (ContactCapacity > 0 && ContactFlags != null)
            {
                EventCollectionSystem.CollectContactEventsInternal(
                    ContactFlags, ContactPackedShapeIds, ContactManifolds,
                    ContactCapacity, HitThresholdRaw, WorldIndex,
                    EntityStore, Archetypes, ref events);
            }

            // ──── Phase 2: Sensor 事件 ────
            if (SensorCapacity > 0)
            {
                EventCollectionSystem.CollectSensorEventsInternal(
                    SensorStorePtr, WorldIndex, EntityStore, Archetypes, ref events);
            }
        }
    }
}
