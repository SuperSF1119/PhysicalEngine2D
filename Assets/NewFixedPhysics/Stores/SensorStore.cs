// ═══════════════════════════════════════════════════════════════════════════════
// SensorStore.cs
// 计划归属: impl-m04 — M04 事件系统 (Sensor 事件数据基础) + impl-m08 (完整 Sensor)
// 计划文件: .cursor/plans/ecs_physics_full_v1_3c2cbe30.plan.md
// 对应文档: Docs/Modules/Infrastructure/SensorStore.md
// 功能概述: 传感器存储容器。FreeList 模式 SideStoreBlock + 双缓冲 Overlap 数组。
//          每个 Sensor Shape 一个槽位, 排序 merge 检测 Begin/End 事件。
//          SoA 固定字段 (Identity + HasChanges) 由 SideStoreBlock 管理。
//          双缓冲 Overlaps1/Overlaps2 由 SensorOverlapList 数组独立管理。
// ═══════════════════════════════════════════════════════════════════════════════

using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using CustomECS;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;

namespace CustomECS.Physics
{
    // ╔═══════════════════════════════════════════════════════════════════════╗
    // ║ SensorVisitor — 重叠条目 (对标 Box2D v3 b2Visitor)                   ║
    // ║ 文档: Docs/Modules/Infrastructure/SensorStore.md §SensorVisitor     ║
    // ║ 功能: Sensor Overlap 列表中的单个条目, 标识一个重叠 Shape            ║
    // ╚═══════════════════════════════════════════════════════════════════════╝

    /// <summary>
    /// Sensor 重叠列表中的一个条目。标识一个与 Sensor 重叠的 Shape。
    /// <para>包含 Generation 用于检测 Shape 被销毁后重建的情况。</para>
    /// <para>大小: 8B (可 4-wide SIMD 比较)。排序键 = ShapeIndex。</para>
    /// <para>对标 Box2D v3 b2Visitor。</para>
    /// </summary>
    [StructLayout(LayoutKind.Sequential, Size = 8)]
    public struct SensorVisitor : IComparable<SensorVisitor>
    {
        /// <summary>重叠 Shape 的 PackedShapeId (EntityIndex(24)|SlotIndex(8))</summary>
        public int ShapeIndex;

        /// <summary>重叠 Shape 的代际版本号 (悬空引用检测: 销毁后重建同 slot → generation 递增)</summary>
        public ushort Generation;

        /// <summary>对齐填充 (凑满 8B)</summary>
        public ushort Pad;

        /// <summary>
        /// 按 ShapeIndex 排序 (merge 算法要求双方列表有序)。
        /// <para>功能: MergeSensorJob 对 Overlaps2 排序; EventCollectorJob merge 比较依赖有序性。</para>
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public int CompareTo(SensorVisitor other) => ShapeIndex.CompareTo(other.ShapeIndex);
    }

    // ╔═══════════════════════════════════════════════════════════════════════╗
    // ║ SensorOverlapList — 轻量级非托管变长列表                              ║
    // ║ 功能: 每个 Sensor 的 Overlap 列表头, 存储 Ptr+Length+Capacity        ║
    // ╚═══════════════════════════════════════════════════════════════════════╝

    /// <summary>
    /// 轻量级非托管变长列表 (不含 Allocator 字段, 由 SensorStore 统一管理内存)。
    /// <para>每个 Sensor 槽位持有两份: Overlaps1 (上帧) + Overlaps2 (本帧)。</para>
    /// <para>大小: 16B (指针 8B + Length 4B + Capacity 4B)。</para>
    /// </summary>
    public unsafe struct SensorOverlapList
    {
        /// <summary>数据指针 (UnsafeUtility.Malloc 分配, 由 SensorStore.Dispose 释放)</summary>
        public SensorVisitor* Ptr;

        /// <summary>当前元素数量</summary>
        public int Length;

        /// <summary>已分配容量 (元素数)</summary>
        public int Capacity;

        /// <summary>
        /// 追加一个 SensorVisitor。容量不足时自动扩容 (2x 策略, 最小 8)。
        /// <para>功能: MergeSensorJob 将 CellSensorOutput 中的 visitor 追加到 Overlaps2。</para>
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Add(SensorVisitor visitor)
        {
            if (Length >= Capacity)
                Grow();
            Ptr[Length++] = visitor;
        }

        /// <summary>
        /// 清空列表 (Length=0, 不释放内存)。
        /// <para>功能: MergeSensorJob 帧初清空 Overlaps2 准备接收本帧数据。</para>
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Clear() => Length = 0;

        /// <summary>
        /// 原地排序 (插入排序, 适合 Sensor 平均 overlap ~3-10 的小列表)。
        /// <para>功能: MergeSensorJob 写入完成后排序, 为 EventCollector merge 准备有序数据。</para>
        /// </summary>
        public void Sort()
        {
            for (int i = 1; i < Length; i++)
            {
                var key = Ptr[i];
                int j = i - 1;
                while (j >= 0 && Ptr[j].ShapeIndex > key.ShapeIndex)
                {
                    Ptr[j + 1] = Ptr[j];
                    j--;
                }
                Ptr[j + 1] = key;
            }
        }

        /// <summary>
        /// 原地去重 (已排序前提下移除相邻重复 ShapeIndex)。
        /// <para>功能: MergeSensorJob 去重后设置 HasChanges。
        /// 同一 ShapeIndex 保留 Generation 最大的条目 (最新版本)。</para>
        /// </summary>
        public void RemoveDuplicates()
        {
            if (Length <= 1) return;
            int write = 0;
            for (int read = 1; read < Length; read++)
            {
                if (Ptr[read].ShapeIndex != Ptr[write].ShapeIndex)
                    Ptr[++write] = Ptr[read];
                else if (Ptr[read].Generation > Ptr[write].Generation)
                    Ptr[write] = Ptr[read];
            }
            Length = write + 1;
        }

        /// <summary>
        /// 释放底层内存。SensorStore.Dispose 时调用。
        /// </summary>
        public void Dispose()
        {
            if (Ptr != null)
            {
                UnsafeUtility.Free(Ptr, Allocator.Persistent);
                Ptr = null;
            }
            Length = 0;
            Capacity = 0;
        }

        /// <summary>
        /// 扩容: 容量翻倍 (最小 8), 拷贝已有数据。
        /// </summary>
        void Grow()
        {
            int newCap = Capacity < 8 ? 8 : Capacity * 2;
            var newPtr = (SensorVisitor*)UnsafeUtility.Malloc(
                newCap * sizeof(SensorVisitor), UnsafeUtility.AlignOf<SensorVisitor>(),
                Allocator.Persistent);
            if (Ptr != null && Length > 0)
            {
                UnsafeUtility.MemCpy(newPtr, Ptr, Length * sizeof(SensorVisitor));
                UnsafeUtility.Free(Ptr, Allocator.Persistent);
            }
            Ptr = newPtr;
            Capacity = newCap;
        }
    }

    // ╔═══════════════════════════════════════════════════════════════════════╗
    // ║ SensorFields — SoA 字段索引 (SideStoreBlock)                        ║
    // ║ 文档: Docs/Modules/Infrastructure/SensorStore.md §SoA 布局          ║
    // ║ 功能: Identity + HasChanges 固定字段。Overlaps 由独立数组管理。       ║
    // ╚═══════════════════════════════════════════════════════════════════════╝

    /// <summary>
    /// Sensor SoA 字段索引常量。通过 SensorStore.Block.GetArrayRaw(fieldIndex) 访问。
    /// <para>Group A: 身份标识 (Flags, ShapeIndex, BodyEntityIndex, ShapeGeneration)。</para>
    /// <para>Group B: 帧级标记 (HasChanges)。</para>
    /// <para>双缓冲 Overlaps1/Overlaps2 由 SensorStore 独立管理 (变长列表, 不适合 SideStoreBlock)。</para>
    /// </summary>
    public static class SensorFields
    {
        /// <summary>Sensor 状态标志 (int, 4B)。位定义见下方常量。</summary>
        public const int Flags = 0;

        // ── Flags 位定义 ──

        /// <summary>槽位活跃标记 (bit 0)。非零表示已分配, 0 表示 FreeList 空槽。</summary>
        public const int FlagAlive = 1 << 0;

        /// <summary>启用 SensorBegin/End 事件 (bit 1)。
        /// <para>来源: ShapeBPFlags.EnableSensorEvents。仅 FlagAlive | FlagEnableEvents 同时置位时
        /// EventCollectionSystem 才会为该 sensor 产生 Begin/End 事件。
        /// 未启用事件的 sensor 仍被 SensorStore 跟踪 (MergeSensorsJob 正常 merge), 但不产生用户事件。</para></summary>
        public const int FlagEnableEvents = 1 << 1;

        /// <summary>该 Sensor 的 PackedShapeId (int, 4B): EntityIndex(24)|SlotIndex(8)。
        /// <para>写入: CreateSensor; 读取: EventCollectorJob 构造 ShapeHandle。</para></summary>
        public const int ShapeIndex = 1;

        /// <summary>该 Sensor 所属 Body 的 ECS EntityIndex (int, 4B)。
        /// <para>写入: CreateSensor; 读取: EventCollectorJob 构造 ShapeHandle (WorldIndex 来源)。</para></summary>
        public const int BodyEntityIndex = 2;

        /// <summary>Shape 代际版本号 (int, 4B, 仅低 16 位有效)。
        /// <para>写入: CreateSensor; 读取: EventCollectorJob 悬空检测。
        /// 存为 int 以满足 SideStoreBlock 最小 4B 对齐。</para></summary>
        public const int ShapeGeneration = 3;

        /// <summary>当前帧是否有重叠变更 (int, 4B, 0 或 1)。
        /// <para>写入: MergeSensorJob (Overlaps1 != Overlaps2 时设 1);
        /// 读取: EventCollectorJob 仅处理 HasChanges==1 的 Sensor。
        /// 存为 int 以满足 SideStoreBlock 最小 4B 对齐。</para></summary>
        public const int HasChanges = 4;

        /// <summary>当前字段总数。</summary>
        public const int FieldCount = 5;

        /// <summary>
        /// 各字段元素大小数组 (字节)。传入 SideStoreSchema.Create。
        /// <para>布局: [Flags(4), ShapeIndex(4), BodyEntityIndex(4), ShapeGeneration(4), HasChanges(4)]。</para>
        /// </summary>
        public static readonly int[] ElemSizes = new int[FieldCount]
        {
            sizeof(int), // 0: Flags
            sizeof(int), // 1: ShapeIndex (PackedShapeId)
            sizeof(int), // 2: BodyEntityIndex
            sizeof(int), // 3: ShapeGeneration (低 16 位有效)
            sizeof(int), // 4: HasChanges (0 or 1)
        };
    }

    // ╔═══════════════════════════════════════════════════════════════════════╗
    // ║ SensorStore — 传感器存储容器                                          ║
    // ║ 计划: impl-m04 (事件检测基础) + impl-m08 (完整 Sensor 管线)          ║
    // ║ 文档: Docs/Modules/Infrastructure/SensorStore.md                    ║
    // ║ 功能: SideStoreBlock (固定 SoA) + 双缓冲 SensorOverlapList 数组     ║
    // ╚═══════════════════════════════════════════════════════════════════════╝

    /// <summary>
    /// 传感器存储容器 (对标 Box2D v3 SensorArray)。
    /// <para>FreeList 模式 SideStoreBlock 管理固定 SoA 字段 (Identity + HasChanges)。</para>
    /// <para>双缓冲 SensorOverlapList 数组独立管理 (变长 per-sensor overlap 列表)。</para>
    /// <para>事件检测: EventCollectorJob Phase 2 排序 merge Overlaps1 vs Overlaps2。</para>
    /// </summary>
    public unsafe struct SensorStore : IDisposable
    {
        /// <summary>Sensor SoA 数据块 (FreeList 模式), 管理 Identity + HasChanges 字段。</summary>
        public SideStoreBlock Block;

        /// <summary>上一帧的排序重叠列表数组 [OverlapArrayCapacity]。
        /// <para>MergeSensorJob 帧初与 Overlaps2 指针交换。
        /// EventCollectorJob 将其与 Overlaps2 merge 比较检测 Begin/End。</para></summary>
        public SensorOverlapList* Overlaps1;

        /// <summary>当前帧的重叠列表数组 [OverlapArrayCapacity]。
        /// <para>MergeSensorJob 清空后从 CellSensorOutput 合并写入, 写入完成后排序+去重。</para></summary>
        public SensorOverlapList* Overlaps2;

        /// <summary>Overlap 数组已分配容量 (与 Block.Capacity 同步扩容)。</summary>
        public int OverlapArrayCapacity;

        /// <summary>PackedShapeId → SensorStore 槽位索引 的快速查找表。
        /// <para>功能: MergeSensorsJob 用于 O(1) 判定 CellSensorOutput 中哪个 ShapeId 是 Sensor 方,
        /// 并定位其 Overlaps2 写入目标。AllocateSensor 注册, DestroySensor 注销。</para></summary>
        public NativeHashMap<int, int> SensorIndexMap;

        /// <summary>
        /// 创建 SensorStore。初始化 SideStoreBlock + 双缓冲 Overlap 数组。
        /// <para>功能: 分配 Sensor SoA 存储 + 双缓冲数组, 初始容量由 PhysicsWorld.Create 传入。</para>
        /// </summary>
        /// <param name="allocator">ChunkAllocator 指针</param>
        /// <param name="schema">SensorSchema 指针, Flags 必须包含 FreeList | HasSystemFields</param>
        /// <param name="initialCapacity">初始 Sensor 容量 (推荐 256)</param>
        /// <returns>初始化完成的 SensorStore 实例</returns>
        public static SensorStore Create(ChunkAllocator* allocator, SideStoreSchema* schema, int initialCapacity)
        {
            var store = new SensorStore
            {
                Block = SideStoreBlock.Create(allocator, schema, initialCapacity),
            };

            store.OverlapArrayCapacity = initialCapacity;
            int bytes = initialCapacity * sizeof(SensorOverlapList);
            store.Overlaps1 = (SensorOverlapList*)UnsafeUtility.Malloc(
                bytes, UnsafeUtility.AlignOf<SensorOverlapList>(), Allocator.Persistent);
            store.Overlaps2 = (SensorOverlapList*)UnsafeUtility.Malloc(
                bytes, UnsafeUtility.AlignOf<SensorOverlapList>(), Allocator.Persistent);
            UnsafeUtility.MemClear(store.Overlaps1, bytes);
            UnsafeUtility.MemClear(store.Overlaps2, bytes);

            store.SensorIndexMap = new NativeHashMap<int, int>(initialCapacity, Allocator.Persistent);

            return store;
        }

        /// <summary>
        /// 分配一个 Sensor 槽位并初始化身份字段。
        /// <para>功能: AddSensorShape 时调用。写入 ShapeIndex, BodyEntityIndex, ShapeGeneration, Flags。
        /// 初始化双缓冲 Overlap 列表为空。若 Block 扩容则同步扩容 Overlap 数组。</para>
        /// <para>Flags 位: FlagAlive (始终置位) | FlagEnableEvents (由 shapeBPFlags 传入控制)。
        /// 即使 EnableSensorEvents 未开启, sensor 仍被 MergeSensorsJob 跟踪 (overlap 数据保留),
        /// 但 EventCollectionSystem 不会为其产生 Begin/End 事件。</para>
        /// </summary>
        /// <param name="packedShapeId">Sensor Shape 的 PackedShapeId</param>
        /// <param name="bodyEntityIndex">所属 Body 的 EntityIndex</param>
        /// <param name="shapeGeneration">Shape 代际版本号</param>
        /// <param name="shapeBPFlags">来自 ShapeBP.Flags 的原始标志字节 (ShapeBPFlags 枚举)</param>
        /// <returns>分配的 Sensor 索引</returns>
        public int AllocateSensor(int packedShapeId, int bodyEntityIndex, ushort shapeGeneration,
            byte shapeBPFlags)
        {
            int oldCap = Block.Capacity;
            int idx = Block.AllocateOrGrow();

            if (Block.Capacity > oldCap)
            {
                GrowOverlapArrays(Block.Capacity);
                SensorIndexMap.Capacity = Block.Capacity;
            }

            int slotFlags = SensorFields.FlagAlive;
            if ((shapeBPFlags & (byte)ShapeBPFlags.EnableSensorEvents) != 0)
                slotFlags |= SensorFields.FlagEnableEvents;

            ((int*)Block.GetArrayRaw(SensorFields.Flags))[idx] = slotFlags;
            ((int*)Block.GetArrayRaw(SensorFields.ShapeIndex))[idx] = packedShapeId;
            ((int*)Block.GetArrayRaw(SensorFields.BodyEntityIndex))[idx] = bodyEntityIndex;
            ((int*)Block.GetArrayRaw(SensorFields.ShapeGeneration))[idx] = shapeGeneration;
            ((int*)Block.GetArrayRaw(SensorFields.HasChanges))[idx] = 0;

            Overlaps1[idx] = default;
            Overlaps2[idx] = default;

            SensorIndexMap[packedShapeId] = idx;

            return idx;
        }

        /// <summary>
        /// 销毁 Sensor 槽位, 补发 SensorEndTouchEvent 给仍在重叠的 visitor。
        /// <para>功能: DestroySensorShape 时调用。遍历 Overlaps2 补发 End 事件, 释放列表内存, 回收槽位。
        /// 对标 Box2D v3 b2DestroySensor (sensor.c L383-420)。</para>
        /// </summary>
        /// <param name="idx">Sensor 索引</param>
        /// <param name="sensorShapeHandle">Sensor 方的 ShapeHandle (事件构造用)</param>
        /// <param name="endEvents">SensorEnd 事件缓冲引用 (追加补发事件)</param>
        public void DestroySensor(int idx, ShapeHandle sensorShapeHandle,
            ref NativeList<SensorEndTouchEvent> endEvents)
        {
            int slotFlags = ((int*)Block.GetArrayRaw(SensorFields.Flags))[idx];
            bool emitEvents = (slotFlags & SensorFields.FlagEnableEvents) != 0;

            ref var overlaps2 = ref Overlaps2[idx];
            if (emitEvents)
            {
                for (int i = 0; i < overlaps2.Length; i++)
                {
                    endEvents.Add(new SensorEndTouchEvent
                    {
                        SensorShapeId = sensorShapeHandle,
                        VisitorShapeId = new ShapeHandle(overlaps2.Ptr[i].ShapeIndex,
                            sensorShapeHandle.WorldIndex, overlaps2.Ptr[i].Generation),
                    });
                }
            }

            Overlaps1[idx].Dispose();
            Overlaps2[idx].Dispose();

            int packedId = ((int*)Block.GetArrayRaw(SensorFields.ShapeIndex))[idx];
            SensorIndexMap.Remove(packedId);

            int* flags = (int*)Block.GetArrayRaw(SensorFields.Flags);
            flags[idx] = 0;
            Block.Free(idx);
        }

        /// <summary>
        /// 帧初交换双缓冲指针 (MergeSensorJob Phase 0)。
        /// <para>功能: swap(Overlaps1, Overlaps2), 然后 Overlaps2 全部 Clear 准备接收本帧数据。
        /// HasChanges 全部重置为 0。</para>
        /// </summary>
        public void SwapAndClearOverlaps()
        {
            var tmp = Overlaps1;
            Overlaps1 = Overlaps2;
            Overlaps2 = tmp;

            int count = Block.Capacity;
            for (int i = 0; i < count; i++)
                Overlaps2[i].Clear();

            int* hasChanges = (int*)Block.GetArrayRaw(SensorFields.HasChanges);
            UnsafeUtility.MemClear(hasChanges, count * sizeof(int));
        }

        /// <summary>
        /// 释放 SensorStore 所有原生内存。
        /// <para>功能: 释放 SideStoreBlock + 双缓冲所有 Overlap 列表的底层内存 + 数组自身。</para>
        /// </summary>
        public void Dispose()
        {
            for (int i = 0; i < OverlapArrayCapacity; i++)
            {
                Overlaps1[i].Dispose();
                Overlaps2[i].Dispose();
            }
            if (Overlaps1 != null)
            {
                UnsafeUtility.Free(Overlaps1, Allocator.Persistent);
                Overlaps1 = null;
            }
            if (Overlaps2 != null)
            {
                UnsafeUtility.Free(Overlaps2, Allocator.Persistent);
                Overlaps2 = null;
            }
            OverlapArrayCapacity = 0;
            if (SensorIndexMap.IsCreated)
                SensorIndexMap.Dispose();
            Block.Dispose();
        }

        /// <summary>
        /// 同步扩容 Overlap 数组到新容量 (Block.AllocateOrGrow 触发扩容后调用)。
        /// </summary>
        void GrowOverlapArrays(int newCapacity)
        {
            int oldCap = OverlapArrayCapacity;
            if (newCapacity <= oldCap) return;

            int newBytes = newCapacity * sizeof(SensorOverlapList);
            var new1 = (SensorOverlapList*)UnsafeUtility.Malloc(
                newBytes, UnsafeUtility.AlignOf<SensorOverlapList>(), Allocator.Persistent);
            var new2 = (SensorOverlapList*)UnsafeUtility.Malloc(
                newBytes, UnsafeUtility.AlignOf<SensorOverlapList>(), Allocator.Persistent);
            UnsafeUtility.MemClear(new1, newBytes);
            UnsafeUtility.MemClear(new2, newBytes);

            if (oldCap > 0)
            {
                int oldBytes = oldCap * sizeof(SensorOverlapList);
                UnsafeUtility.MemCpy(new1, Overlaps1, oldBytes);
                UnsafeUtility.MemCpy(new2, Overlaps2, oldBytes);
                UnsafeUtility.Free(Overlaps1, Allocator.Persistent);
                UnsafeUtility.Free(Overlaps2, Allocator.Persistent);
            }

            Overlaps1 = new1;
            Overlaps2 = new2;
            OverlapArrayCapacity = newCapacity;
        }
    }
}
