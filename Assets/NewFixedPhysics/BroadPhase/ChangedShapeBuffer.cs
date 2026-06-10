// ═══════════════════════════════════════════════════════════════════════════════
// ChangedShapeBuffer.cs
// 计划归属: impl-broadphase — M02 BroadPhase 碰撞管线
// 计划文件: .cursor/plans/ecs_physics_full_v1_3c2cbe30.plan.md
// 对应文档: Docs/Modules/M02/BroadPhaseJobs.md §Pre-A / Post-A 数据流
// 功能概述: Pre-A FatAABBComputeJob 输出的 "tracker 布局变化" staging buffer。
//          Post-A CellTrackerFinalizeJob 消费此 buffer 重建 CellTrackerStore slot 布局。
//          SoA 布局, atomic append (Pre-A 多线程写入), 帧间复用。
// ═══════════════════════════════════════════════════════════════════════════════

using System;
using System.Runtime.CompilerServices;
using System.Threading;
using Unity.Burst;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;

namespace CustomECS.Physics
{
    /// <summary>
    /// Pre-A → Post-A 数据流 staging buffer: 记录 tracker 布局可能变化的 Shape 信息。
    /// <para>SoA 布局: CellTrackerIds, PackedShapeIds, NewCellCounts, NewTreeTypes, NewCellIndices, SourceOldSlots。</para>
    /// <para>Pre-A 通过 Append 写入; Post-A (CellTrackerFinalizeJob) 通过 Get 读取。</para>
    /// <para>SourceOldSlots[entry * MaxCellSpan + newSlot] 语义:
    ///   >= 0: retained (old→new remap), -1: create slot (Phase A 已写入 ProxyKey), -2: empty slot。</para>
    /// <para>溢出安全: Append 溢出时设 OverflowFlag, 消费方使用 SafeCount 遍历。</para>
    /// <para>对应文档: Docs/Modules/M02/BroadPhaseJobs.md §Pre-A ChangedShapeBuffer</para>
    /// </summary>
    public unsafe struct ChangedShapeBuffer : IDisposable
    {
        /// <summary>当前已追加的 ChangedShape 数量 (支持 atomic increment; 溢出时可能 > Capacity)</summary>
        public int Count;
        /// <summary>当前分配容量</summary>
        public int Capacity;

        /// <summary>
        /// 溢出标记 (int 用于 Interlocked 原子操作): 0 = 无溢出, 1 = 至少一条 Append 被丢弃。
        /// <para>BroadPhaseSystem HandlePreAOverflow 检测此标志, 决定是否扩容重跑。</para>
        /// </summary>
        public int OverflowFlag;

        /// <summary>
        /// 安全计数: min(Count, Capacity)。Post-A 调度 CellTrackerFinalizeJob 必须用此值,
        /// 防止 Count 被原子递增超过 Capacity 后越界访问。
        /// </summary>
        public int SafeCount
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => Count < Capacity ? Count : Capacity;
        }

        /// <summary>CellTrackerId 数组 [Capacity]: 变化 Shape 的 CellTrackerId</summary>
        public int* CellTrackerIds;
        /// <summary>PackedShapeId 数组 [Capacity]: EntityIndex(24) | SlotIndex(8)</summary>
        public int* PackedShapeIds;
        /// <summary>NewCellCount 数组 [Capacity]: 该 Shape 新的覆盖 Cell 数量</summary>
        public byte* NewCellCounts;
        /// <summary>NewTreeType 数组 [Capacity]: 该 Shape 新的树类型 (0=Static, 1=Dynamic)</summary>
        public byte* NewTreeTypes;
        /// <summary>
        /// NewCellIndices 数组 [Capacity * MaxCellSpan]: 新的 slot → cellIdx 映射。
        /// <para>entry i 的 slot j 位于 NewCellIndices[i * MaxCellSpan + j]。</para>
        /// <para>无效 slot = -1。</para>
        /// </summary>
        public int* NewCellIndices;
        /// <summary>
        /// SourceOldSlots 数组 [Capacity * MaxCellSpan]: newSlot 对应的 old slot 来源。
        /// <para>entry i 的 slot j 位于 SourceOldSlots[i * MaxCellSpan + j]。</para>
        /// <para>>= 0: retained (该 newSlot 的 ProxyKey 来自 old ProxyKeys[sourceOldSlot])。</para>
        /// <para>-1: create (Phase A 会把新 proxyKey 写入 ProxyKeys[newSlot])。</para>
        /// <para>-2: empty (Post-A 清为 ProxyKey=-1, CellIndex=-1)。</para>
        /// </summary>
        public sbyte* SourceOldSlots;
        /// <summary>
        /// OldProxyKeys 快照 [Capacity * MaxCellSpan]: Pre-A 在 Phase A 修改前保存的旧 ProxyKeys。
        /// <para>entry i 的 slot j 位于 OldProxyKeys[i * MaxCellSpan + j]。</para>
        /// <para>Post-A 的 retained remap 必须从此快照读取, 不可从 CellTracker 读取
        /// (Phase A create 可能已覆盖同一 Shape 的其他 slot)。</para>
        /// </summary>
        public int* OldProxyKeys;

        Allocator _allocator;

        /// <summary>
        /// 创建 ChangedShapeBuffer。初始化全部 SoA 数组, Count = 0。
        /// <para>功能: PhysicsWorld.Create 或 BroadPhaseSystem 每帧 Pre-A 前调用。</para>
        /// </summary>
        /// <param name="initialCapacity">初始容量 (推荐 1024, 与预估每帧 needsUpdate Shape 数对齐)</param>
        /// <param name="allocator">Unity 分配器</param>
        /// <returns>初始化完成的 ChangedShapeBuffer</returns>
        public static ChangedShapeBuffer Create(int initialCapacity, Allocator allocator)
        {
            var buf = new ChangedShapeBuffer
            {
                Count = 0,
                Capacity = initialCapacity,
                _allocator = allocator,
            };

            buf.CellTrackerIds = (int*)UnsafeUtility.Malloc(sizeof(int) * initialCapacity, 64, allocator);
            buf.PackedShapeIds = (int*)UnsafeUtility.Malloc(sizeof(int) * initialCapacity, 64, allocator);
            buf.NewCellCounts = (byte*)UnsafeUtility.Malloc(sizeof(byte) * initialCapacity, 64, allocator);
            buf.NewTreeTypes = (byte*)UnsafeUtility.Malloc(sizeof(byte) * initialCapacity, 64, allocator);
            buf.NewCellIndices = (int*)UnsafeUtility.Malloc(
                sizeof(int) * initialCapacity * CellTrackerStore.MaxCellSpan, 64, allocator);
            buf.SourceOldSlots = (sbyte*)UnsafeUtility.Malloc(
                sizeof(sbyte) * initialCapacity * CellTrackerStore.MaxCellSpan, 64, allocator);
            buf.OldProxyKeys = (int*)UnsafeUtility.Malloc(
                sizeof(int) * initialCapacity * CellTrackerStore.MaxCellSpan, 64, allocator);

            return buf;
        }

        /// <summary>
        /// 原子追加一条 ChangedShape 记录。返回 entry 索引, 供调用方通过 GetNewCellIndicesPtr / GetSourceOldSlotsPtr 写入 slot 详情。
        /// <para>功能: FatAABBComputeJob Pass 2 中 EmitCellRequests 调用。</para>
        /// <para>线程安全: Count 使用 Interlocked.Increment。若超出 Capacity, 设 OverflowFlag 并返回 -1。</para>
        /// <para>溢出处理: HandlePreAOverflow 检测 OverflowFlag → Grow → ResetAll → Retry。</para>
        /// </summary>
        /// <param name="packedShapeId">PackedShapeId (EntityIndex | SlotIndex)</param>
        /// <param name="cellTrackerId">CellTrackerId (从 ShapeCold.CellTrackerId 获取)</param>
        /// <param name="newTreeType">新的树类型 (0=Static, 1=Dynamic)</param>
        /// <returns>entry 索引 (>= 0 成功; -1 容量已满, OverflowFlag 已设置)</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public int Append(int packedShapeId, int cellTrackerId, byte newTreeType)
        {
            int idx = Interlocked.Increment(ref Count) - 1;
            if (idx >= Capacity)
            {
                Interlocked.Exchange(ref OverflowFlag, 1);
                return -1;
            }

            PackedShapeIds[idx] = packedShapeId;
            CellTrackerIds[idx] = cellTrackerId;
            NewTreeTypes[idx] = newTreeType;
            NewCellCounts[idx] = 0;
            return idx;
        }

        /// <summary>
        /// 获取指定 entry 的 NewCellIndices slot 数组指针 (MaxCellSpan 个 int)。
        /// <para>调用方在 Append 后立即使用此指针写入 [0..newCellCount) 的 cellIdx, 其余填 -1。</para>
        /// </summary>
        /// <param name="entryIndex">Append 返回的 entry 索引</param>
        /// <returns>指向 NewCellIndices[entryIndex * MaxCellSpan] 的 int*</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public int* GetNewCellIndicesPtr(int entryIndex)
        {
            return NewCellIndices + entryIndex * CellTrackerStore.MaxCellSpan;
        }

        /// <summary>
        /// 获取指定 entry 的 SourceOldSlots slot 数组指针 (MaxCellSpan 个 sbyte)。
        /// <para>调用方在 Append 后立即使用此指针写入 [0..newCellCount) 的 source 标记, 其余填 -2。</para>
        /// </summary>
        /// <param name="entryIndex">Append 返回的 entry 索引</param>
        /// <returns>指向 SourceOldSlots[entryIndex * MaxCellSpan] 的 sbyte*</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public sbyte* GetSourceOldSlotsPtr(int entryIndex)
        {
            return SourceOldSlots + entryIndex * CellTrackerStore.MaxCellSpan;
        }

        /// <summary>
        /// 获取指定 entry 的 OldProxyKeys 快照数组指针 (MaxCellSpan 个 int)。
        /// <para>Pre-A 在 Append 后立即将 CellTracker 的旧 ProxyKeys 复制到此处。</para>
        /// <para>Post-A 的 retained remap 必须从此快照读取。</para>
        /// </summary>
        /// <param name="entryIndex">Append 返回的 entry 索引</param>
        /// <returns>指向 OldProxyKeys[entryIndex * MaxCellSpan] 的 int*</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public int* GetOldProxyKeysPtr(int entryIndex)
        {
            return OldProxyKeys + entryIndex * CellTrackerStore.MaxCellSpan;
        }

        /// <summary>
        /// 设置指定 entry 的 NewCellCount。在全部 slot 写入完成后调用。
        /// </summary>
        /// <param name="entryIndex">Append 返回的 entry 索引</param>
        /// <param name="newCellCount">新的覆盖 Cell 数量</param>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void SetNewCellCount(int entryIndex, byte newCellCount)
        {
            NewCellCounts[entryIndex] = newCellCount;
        }

        /// <summary>
        /// 重置计数和溢出标志为 0 (不释放内存, 帧间复用)。每帧 Pre-A 前调用。
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Reset()
        {
            Count = 0;
            OverflowFlag = 0;
        }

        /// <summary>
        /// 翻倍扩容: 释放旧 SoA 数组, 分配 2× 容量, 重置 Count/OverflowFlag。
        /// <para>HandlePreAOverflow 在检测到 OverflowFlag 后调用。</para>
        /// </summary>
        public void Grow()
        {
            int newCap = Capacity * 2;
            if (newCap < 256) newCap = 256;

            Dispose();

            Capacity = newCap;
            Count = 0;
            OverflowFlag = 0;

            CellTrackerIds = (int*)UnsafeUtility.Malloc(sizeof(int) * newCap, 64, _allocator);
            PackedShapeIds = (int*)UnsafeUtility.Malloc(sizeof(int) * newCap, 64, _allocator);
            NewCellCounts = (byte*)UnsafeUtility.Malloc(sizeof(byte) * newCap, 64, _allocator);
            NewTreeTypes = (byte*)UnsafeUtility.Malloc(sizeof(byte) * newCap, 64, _allocator);
            NewCellIndices = (int*)UnsafeUtility.Malloc(
                sizeof(int) * newCap * CellTrackerStore.MaxCellSpan, 64, _allocator);
            SourceOldSlots = (sbyte*)UnsafeUtility.Malloc(
                sizeof(sbyte) * newCap * CellTrackerStore.MaxCellSpan, 64, _allocator);
            OldProxyKeys = (int*)UnsafeUtility.Malloc(
                sizeof(int) * newCap * CellTrackerStore.MaxCellSpan, 64, _allocator);
        }

        /// <summary>
        /// 释放全部原生内存。
        /// </summary>
        public void Dispose()
        {
            if (CellTrackerIds != null) { UnsafeUtility.Free(CellTrackerIds, _allocator); CellTrackerIds = null; }
            if (PackedShapeIds != null) { UnsafeUtility.Free(PackedShapeIds, _allocator); PackedShapeIds = null; }
            if (NewCellCounts != null) { UnsafeUtility.Free(NewCellCounts, _allocator); NewCellCounts = null; }
            if (NewTreeTypes != null) { UnsafeUtility.Free(NewTreeTypes, _allocator); NewTreeTypes = null; }
            if (NewCellIndices != null) { UnsafeUtility.Free(NewCellIndices, _allocator); NewCellIndices = null; }
            if (SourceOldSlots != null) { UnsafeUtility.Free(SourceOldSlots, _allocator); SourceOldSlots = null; }
            if (OldProxyKeys != null) { UnsafeUtility.Free(OldProxyKeys, _allocator); OldProxyKeys = null; }
            Capacity = 0;
            Count = 0;
        }
    }
}
