// ═══════════════════════════════════════════════════════════════════════════════
// EventBuffers.cs
// 计划归属: impl-m04 — M04 事件系统 (事件缓冲区容器)
// 计划文件: .cursor/plans/ecs_physics_full_v1_3c2cbe30.plan.md
// 对应文档: Docs/Modules/M04/EventBuffers.md
// 功能概述: 物理事件缓冲区容器。统一管理 6 种事件类型的 NativeList 缓冲区。
//          每步开始时 ClearAll (Count=0, 不释放内存),
//          EventCollectorJob (#13) / BodyMoveCollectorJob (#14) append 事件,
//          用户帧通过 PhysicsWorld.Get*Events() 获取 ReadOnly 视图消费。
//          线性追加 (非 ring buffer) + 按需 2x 增长 + 不回缩。
// ═══════════════════════════════════════════════════════════════════════════════

using System;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;

namespace CustomECS.Physics
{
    /// <summary>
    /// 物理事件缓冲区容器。每帧 ClearAll → 收集 → 用户消费。
    /// <para>内部使用 NativeList (Allocator.Persistent), 按需 2x 增长, 不回缩。</para>
    /// <para>Contact/Sensor: 单线程 IJob 写入 (EventCollectorJob)。</para>
    /// <para>BodyMove: ParallelWriter 写入 (BodyMoveCollectorJob, IJobParallelFor)。</para>
    /// </summary>
    public struct EventBuffers : IDisposable
    {
        // ════════════════════════════════════════════════════════════════════
        //  Contact 事件缓冲 (单线程写入)
        // ════════════════════════════════════════════════════════════════════

        /// <summary>本帧新开始的接触事件 (非 Sensor)</summary>
        public NativeList<ContactBeginTouchEvent> ContactBeginEvents;

        /// <summary>本帧结束的接触事件 (非 Sensor)</summary>
        public NativeList<ContactEndTouchEvent> ContactEndEvents;

        /// <summary>本帧碰撞冲击事件 (冲量 > HitEventThreshold)</summary>
        public NativeList<ContactHitEvent> ContactHitEvents;

        // ════════════════════════════════════════════════════════════════════
        //  Sensor 事件缓冲 (单线程写入)
        // ════════════════════════════════════════════════════════════════════

        /// <summary>Sensor 与 Visitor 开始重叠事件</summary>
        public NativeList<SensorBeginTouchEvent> SensorBeginEvents;

        /// <summary>Sensor 与 Visitor 结束重叠事件</summary>
        public NativeList<SensorEndTouchEvent> SensorEndEvents;

        // ════════════════════════════════════════════════════════════════════
        //  Body 移动事件缓冲 (ParallelWriter 并行写入)
        // ════════════════════════════════════════════════════════════════════

        /// <summary>所有 awake body 的 transform 更新事件</summary>
        public NativeList<BodyMoveEvent> BodyMoveEvents;

        /// <summary>
        /// 创建事件缓冲区。预分配初始容量避免前几帧频繁扩容。
        /// <para>功能: 分配 6 个 NativeList, 初始容量差异化 (Contact 较大, Sensor 较小, Body=awake 预估)。</para>
        /// </summary>
        /// <param name="contactCapacity">Contact begin/end/hit 事件初始容量 (推荐 256)</param>
        /// <param name="sensorCapacity">Sensor begin/end 事件初始容量 (推荐 64)</param>
        /// <param name="bodyCapacity">BodyMove 事件初始容量 (推荐 = 预估 awake body 数)</param>
        /// <returns>初始化完成的 EventBuffers 实例</returns>
        public static EventBuffers Create(int contactCapacity, int sensorCapacity, int bodyCapacity)
        {
            return new EventBuffers
            {
                ContactBeginEvents = new NativeList<ContactBeginTouchEvent>(contactCapacity, Allocator.Persistent),
                ContactEndEvents   = new NativeList<ContactEndTouchEvent>(contactCapacity, Allocator.Persistent),
                ContactHitEvents   = new NativeList<ContactHitEvent>(contactCapacity, Allocator.Persistent),
                SensorBeginEvents  = new NativeList<SensorBeginTouchEvent>(sensorCapacity, Allocator.Persistent),
                SensorEndEvents    = new NativeList<SensorEndTouchEvent>(sensorCapacity, Allocator.Persistent),
                BodyMoveEvents     = new NativeList<BodyMoveEvent>(bodyCapacity, Allocator.Persistent),
            };
        }

        /// <summary>
        /// 创建事件缓冲区 (统一容量, 向后兼容)。
        /// <para>功能: 使用统一初始容量创建全部 6 个缓冲区。</para>
        /// </summary>
        /// <param name="initialCapacityPerType">每种事件类型的统一初始容量 (推荐 256)</param>
        /// <returns>初始化完成的 EventBuffers 实例</returns>
        public static EventBuffers Create(int initialCapacityPerType)
        {
            return Create(initialCapacityPerType, initialCapacityPerType / 4, initialCapacityPerType * 2);
        }

        /// <summary>
        /// 清零所有缓冲区 (Count=0, 不释放底层内存)。O(1) 操作。
        /// <para>功能: 每帧 Step 开始时调用, 清除上一帧事件。NativeList.Clear 仅重置 Length=0。</para>
        /// </summary>
        public void ClearAll()
        {
            ContactBeginEvents.Clear();
            ContactEndEvents.Clear();
            ContactHitEvents.Clear();
            SensorBeginEvents.Clear();
            SensorEndEvents.Clear();
            BodyMoveEvents.Clear();
        }

        /// <summary>
        /// 确保 BodyMoveEvents 容量足够 awake body 并行写入 (避免 ParallelWriter 扩容)。
        /// <para>功能: BodyMoveCollectorJob 调度前调用, 使用 AddNoResize 要求预分配足够容量。</para>
        /// </summary>
        /// <param name="awakeBodyCount">本帧 awake body 数量</param>
        public void EnsureBodyMoveCapacity(int awakeBodyCount)
        {
            if (BodyMoveEvents.Capacity < awakeBodyCount)
                BodyMoveEvents.SetCapacity(awakeBodyCount);
        }

        /// <summary>
        /// 释放所有 NativeList 内存。PhysicsWorld.Dispose 时调用。
        /// <para>功能: 归还 Allocator.Persistent 分配的全部缓冲区内存。</para>
        /// </summary>
        public void Dispose()
        {
            if (ContactBeginEvents.IsCreated) ContactBeginEvents.Dispose();
            if (ContactEndEvents.IsCreated) ContactEndEvents.Dispose();
            if (ContactHitEvents.IsCreated) ContactHitEvents.Dispose();
            if (SensorBeginEvents.IsCreated) SensorBeginEvents.Dispose();
            if (SensorEndEvents.IsCreated) SensorEndEvents.Dispose();
            if (BodyMoveEvents.IsCreated) BodyMoveEvents.Dispose();
        }
    }
}
