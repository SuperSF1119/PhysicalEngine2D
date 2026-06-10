// ═══════════════════════════════════════════════════════════════════════════════
// NarrowPhaseTypes.cs
// 计划归属: impl-broadphase — M02 NarrowPhase 碰撞管线
// 计划文件: .cursor/plans/ecs_physics_full_v1_3c2cbe30.plan.md
// 对应文档: Docs/Modules/M02/NarrowPhaseJob.md §PairType / ContactCandidate / CellContactOutput
// 功能概述: NarrowPhase 输出数据类型。NarrowPhasePerCellJob 产出 ContactCandidate,
//          MergeContactsJob 消费合并到 ContactStore。
//          PairType 标识 DD/DS 以便 Solver 和 Island 特化处理。
// ═══════════════════════════════════════════════════════════════════════════════

using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Unity.Burst;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Mathematics;

namespace CustomECS.Physics
{
    /// <summary>
    /// 候选对类型标识。NarrowPhase 分段处理和 Contact 标记使用。
    /// <para>DD: Dynamic-Dynamic, 来自 DynamicTree 查询。</para>
    /// <para>DS: Dynamic-Static, 来自 StaticTree 查询。</para>
    /// <para>对应文档: Docs/Modules/M02/NarrowPhaseJob.md §PairType</para>
    /// </summary>
    public static class PairType
    {
        /// <summary>Dynamic-Dynamic 对</summary>
        public const byte DD = 0;
        /// <summary>Dynamic-Static 对</summary>
        public const byte DS = 1;
    }

    /// <summary>
    /// NarrowPhase 碰撞候选结果。由 NarrowPhasePerCellJob 产出, MergeContactsJob 消费合并到 ContactStore。
    /// <para>PackedShapeIdA/B 使用 OrigPackedShapeIds (EntityIndex(24)|SlotIndex(8)) 作为全局唯一 Key。</para>
    /// <para>对应文档: Docs/Modules/M02/NarrowPhaseJob.md §ContactCandidate</para>
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct ContactCandidate
    {
        /// <summary>Shape A 的 PackedShapeId (EntityIndex(24)|SlotIndex(8)), 来自 buf.OrigPackedShapeIds</summary>
        public int PackedShapeIdA;

        /// <summary>Shape B 的 PackedShapeId</summary>
        public int PackedShapeIdB;

        /// <summary>Body A Entity 索引 (来自 buf.BodyIndices)</summary>
        public int BodyIndexA;

        /// <summary>Body B Entity 索引</summary>
        public int BodyIndexB;

        /// <summary>碰撞流形 (PointCount, Normal, Point1/Point2)</summary>
        public Manifold Manifold;

        /// <summary>混合后的摩擦系数 (FP.RawValue, Q31.32)</summary>
        public long MixedFriction;

        /// <summary>混合后的恢复系数 (FP.RawValue, Q31.32)</summary>
        public long MixedRestitution;

        /// <summary>候选对类型: PairType.DD 或 PairType.DS</summary>
        public byte PairTypeTag;

        /// <summary>Shape A 标志位 (含 Sensor 等)</summary>
        public byte FlagsA;

        /// <summary>Shape B 标志位</summary>
        public byte FlagsB;

        /// <summary>GJK warm-start 缓存 (用于 ContactStore 的 DistanceCache 更新)</summary>
        public DistanceCache Cache;
    }

    /// <summary>
    /// 单个 Cell 的 NarrowPhase 碰撞输出缓冲。
    /// <para>per-Cell Job 独占写, 无线程同步。MergeContactsJob 遍历消费。</para>
    /// <para>容量必须覆盖 DD + DS 最大候选: 2 * MaxPairsPerCell (每对最多产出 1 个 ContactCandidate)。</para>
    /// <para>满时设置 OverflowFlag, NarrowPhaseSystem 检测后扩容重跑。不允许静默丢弃接触。</para>
    /// <para>对应文档: Docs/Modules/M02/NarrowPhaseJob.md §CellContactOutput</para>
    /// </summary>
    public unsafe struct CellContactOutput : IDisposable
    {
        /// <summary>候选碰撞结果数组 [Capacity]</summary>
        public ContactCandidate* Candidates;

        /// <summary>当前输出数量</summary>
        public int Count;

        /// <summary>预分配容量</summary>
        public int Capacity;

        /// <summary>
        /// 溢出标志。Add 在 Count >= Capacity 时设为 true。
        /// <para>NarrowPhaseSystem 在 Job Complete 后检查此标志, 扩容重跑溢出 Cell。</para>
        /// </summary>
        public bool OverflowFlag;

        /// <summary>
        /// 创建 CellContactOutput, 预分配指定容量。
        /// <para>功能: per-Cell 输出缓冲初始化。</para>
        /// </summary>
        /// <param name="capacity">最大候选碰撞数 (应 >= 2 * MaxPairsPerCell)</param>
        /// <param name="allocator">Unity 分配器</param>
        /// <returns>初始化完成的 CellContactOutput</returns>
        public static CellContactOutput Create(int capacity, Allocator allocator)
        {
            return new CellContactOutput
            {
                Candidates = (ContactCandidate*)UnsafeUtility.Malloc(
                    sizeof(ContactCandidate) * capacity, 64, allocator),
                Count = 0,
                Capacity = capacity,
                OverflowFlag = false,
            };
        }

        /// <summary>
        /// 添加一个碰撞候选结果。容量不足时设 OverflowFlag 而非静默丢弃。
        /// <para>功能: NarrowPhasePerCellJob / ManifoldBatch 写入碰撞结果。</para>
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Add(in ContactCandidate candidate)
        {
            if (Count < Capacity)
            {
                Candidates[Count++] = candidate;
            }
            else
            {
                OverflowFlag = true;
            }
        }

        /// <summary>
        /// 重置计数和溢出标志为 0 (不释放内存, 帧间复用)。
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Reset()
        {
            Count = 0;
            OverflowFlag = false;
        }

        /// <summary>释放原生内存。</summary>
        public void Dispose()
        {
            // Allocator 信息不存储, 由上层容器统一管理
        }
    }

    /// <summary>
    /// 单个 Cell 的 Sensor 重叠输出缓冲 (M08 SensorStore 消费)。
    /// <para>per-Cell Job 独占写。Sensor 对产出 SensorCandidate, 不产出 Manifold。</para>
    /// <para>满时设置 OverflowFlag, NarrowPhaseSystem 检测后扩容重跑。不允许静默丢弃。</para>
    /// <para>对应文档: Docs/Modules/M02/NarrowPhaseJob.md §CellSensorOutput</para>
    /// </summary>
    public unsafe struct CellSensorOutput
    {
        /// <summary>Sensor 重叠结果: ShapeIdA 数组 [Capacity]</summary>
        public int* ShapeIdA;

        /// <summary>Sensor 重叠结果: ShapeIdB 数组 [Capacity]</summary>
        public int* ShapeIdB;

        /// <summary>当前输出数量</summary>
        public int Count;

        /// <summary>预分配容量</summary>
        public int Capacity;

        /// <summary>
        /// 溢出标志。Add 在 Count >= Capacity 时设为 true。
        /// <para>NarrowPhaseSystem 在 Job Complete 后检查此标志, 扩容重跑溢出 Cell。</para>
        /// </summary>
        public bool OverflowFlag;

        /// <summary>
        /// 添加一个 Sensor 重叠记录。容量不足时设 OverflowFlag 而非静默丢弃。
        /// <para>功能: NarrowPhasePerCellJob Sensor 分支写入。</para>
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Add(int shapeIdA, int shapeIdB)
        {
            if (Count < Capacity)
            {
                ShapeIdA[Count] = shapeIdA;
                ShapeIdB[Count] = shapeIdB;
                Count++;
            }
            else
            {
                OverflowFlag = true;
            }
        }

        /// <summary>
        /// 创建 CellSensorOutput, 预分配指定容量。
        /// <para>功能: per-Cell Sensor 输出缓冲初始化。</para>
        /// </summary>
        /// <param name="capacity">最大 Sensor 重叠数</param>
        /// <param name="allocator">Unity 分配器</param>
        /// <returns>初始化完成的 CellSensorOutput</returns>
        public static CellSensorOutput Create(int capacity, Allocator allocator)
        {
            return new CellSensorOutput
            {
                ShapeIdA = (int*)UnsafeUtility.Malloc(sizeof(int) * capacity, 64, allocator),
                ShapeIdB = (int*)UnsafeUtility.Malloc(sizeof(int) * capacity, 64, allocator),
                Count = 0,
                Capacity = capacity,
                OverflowFlag = false,
            };
        }

        /// <summary>重置计数和溢出标志为 0 (帧间复用)。</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Reset()
        {
            Count = 0;
            OverflowFlag = false;
        }
    }
}
