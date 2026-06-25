// Extracted from PhysicsSystemGroup.cs.

using System.Diagnostics;
using System.Threading;
using CustomECS;
using Unity.Burst;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;

namespace CustomECS.Physics
{
    /// <summary>
    /// NarrowPhase scheduler. Pre-sizes per-cell contact/sensor outputs from Phase B
    /// pair counts, then runs NarrowPhasePerCellJob → Fork(MergeContacts ‖ MergeSensors)
    /// → Complete()①.
    /// </summary>
    public static unsafe class NarrowPhaseSystem
    {

        /// <summary>
        /// 执行 NarrowPhase: per-Cell 碰撞检测 → Fork(MergeContacts ‖ MergeSensors) → Complete①。
        /// <para>NarrowPhasePerCellJob → narrowHandle → Fork(Merge ‖ Sensor) → Join → Complete()①。</para>
        /// <para>narrowHandle 和 mergeHandle/sensorHandle 之间 0 Complete (全链式)。</para>
        /// <para>Output capacity policy: Phase B has already produced stable per-cell
        /// DD/DS pair counts, so contact/sensor outputs are ensured before scheduling
        /// NarrowPhasePerCellJob. OverflowFlag remains as a defensive signal only.</para>
        /// </summary>
        public static void Execute(ref PhysicsWorld world)
        {
            int cellCount = world.BroadPhase.CellCount;
            if (cellCount == 0) return;

            // Pre-size per-cell outputs from the already finalized Phase B pair counts.
            // Each candidate pair emits at most one contact or one sensor output.
            for (int i = 0; i < cellCount; i++)
            {
                int requiredOutputCount =
                    world.NarrowPhaseBuffers.CellBuffers[i].DDPairCount +
                    world.NarrowPhaseBuffers.CellBuffers[i].DSPairCount;

                EnsureCellContactOutputCapacity(ref world.CellContactOutputs[i], requiredOutputCount);
                EnsureCellSensorOutputCapacity(ref world.CellSensorOutputs[i], requiredOutputCount);

                world.CellContactOutputs[i].Reset();
                world.CellSensorOutputs[i].Reset();
            }

            // ═══════════════════════════════════════════════════════════════
            //  NarrowPhasePerCellJob → narrowHandle
            //  → Fork: MergeContactsJob ‖ MergeSensorsJob
            //  → CombineDependencies → Complete()①
            //  narrowHandle 和 merge 之间 0 Complete (计划 §3)
            // ═══════════════════════════════════════════════════════════════
            PhysicsJobCompletionTraceBuffer* completionTrace = world.Settings.EnableJobCompletionLogging
                ? PhysicsJobCompletionTrace.Allocate(cellCount, world.StepFrameIndex)
                : null;

            JobHandle narrowHandle = ScheduleNarrowPhaseJob(ref world, cellCount, completionTrace);

            var mergeJob = new MergeContactsJob
            {
                CellOutputs = world.CellContactOutputs,
                CellCount = cellCount,
                Store = (ContactStore*)UnsafeUtility.AddressOf(ref world.ContactStore),
                Islands = (IslandStore*)UnsafeUtility.AddressOf(ref world.IslandStore),
                BodyCold = (SideStoreBlock*)UnsafeUtility.AddressOf(ref world.BodyCold),
            };
            JobHandle mergeHandle = mergeJob.Schedule(narrowHandle);

            var sensorJob = new MergeSensorsJob
            {
                CellOutputs  = world.CellSensorOutputs,
                CellCount    = cellCount,
                Store        = (SensorStore*)UnsafeUtility.AddressOf(ref world.SensorStore),
                EntityStore  = world.EntityStorePtr,
                Archetypes   = world.ArchetypesPtr,
            };
            JobHandle sensorHandle = sensorJob.Schedule(narrowHandle);

            // Join + Complete()①: IslandSystem (#03) 主线程需 ContactStore/SensorStore 就绪
            JobHandle.CombineDependencies(mergeHandle, sensorHandle).Complete();

            if (completionTrace != null)
            {
                PhysicsJobCompletionTrace.Dump(completionTrace, "NarrowPhase.PerCell");
                PhysicsJobCompletionTrace.Free(completionTrace);
            }
        }

        /// <summary>
        /// 调度 NarrowPhasePerCellJob, 返回 JobHandle (调用方负责 Complete)。
        /// <para>per-Cell 碰撞检测: DD/DS 分段 × 4-wide → CellContactOutput + CellSensorOutput。</para>
        /// </summary>
        /// <returns>NarrowPhase Job 句柄</returns>
        static JobHandle ScheduleNarrowPhaseJob(
            ref PhysicsWorld world,
            int cellCount,
            PhysicsJobCompletionTraceBuffer* completionTrace)
        {
            var narrowJob = new NarrowPhasePerCellJob
            {
                CellBuffers = world.NarrowPhaseBuffers.CellBuffers,
                MaxGeoSize = NarrowPhaseConstants.MaxGeoSize,
                DispatchTable = (CollideDispatchTable*)UnsafeUtility.AddressOf(ref world.DispatchTable),
                CellContactOutputs = world.CellContactOutputs,
                CellSensorOutputs = world.CellSensorOutputs,
                CustomFilterCallback = world.CustomFilterCallback,
                EntityStore = world.EntityStorePtr,
                Archetypes = world.ArchetypesPtr,
                WorldIndex = world.Settings.WorldIndex,
                CompletionTrace = completionTrace,
            };
            return narrowJob.Schedule(cellCount, 1);
        }

        /// <summary>
        /// Ensure the contact output can hold the current frame's per-cell pair upper bound.
        /// </summary>
        static void EnsureCellContactOutputCapacity(ref CellContactOutput output, int required)
        {
            if (required <= output.Capacity) return;

            int newCap = GrowCapacity(output.Capacity, required, 64);

            if (output.Candidates != null)
                UnsafeUtility.Free(output.Candidates, Allocator.Persistent);

            output.Candidates = (ContactCandidate*)UnsafeUtility.Malloc(
                sizeof(ContactCandidate) * newCap, 64, Allocator.Persistent);
            output.Capacity = newCap;
            output.Count = 0;
            output.OverflowFlag = false;
        }

        /// <summary>
        /// Ensure the sensor output can hold the current frame's per-cell pair upper bound.
        /// </summary>
        static void EnsureCellSensorOutputCapacity(ref CellSensorOutput output, int required)
        {
            if (required <= output.Capacity) return;

            int newCap = GrowCapacity(output.Capacity, required, 64);

            if (output.ShapeIdA != null)
                UnsafeUtility.Free(output.ShapeIdA, Allocator.Persistent);
            if (output.ShapeIdB != null)
                UnsafeUtility.Free(output.ShapeIdB, Allocator.Persistent);

            output.ShapeIdA = (int*)UnsafeUtility.Malloc(sizeof(int) * newCap, 64, Allocator.Persistent);
            output.ShapeIdB = (int*)UnsafeUtility.Malloc(sizeof(int) * newCap, 64, Allocator.Persistent);
            output.Capacity = newCap;
            output.Count = 0;
            output.OverflowFlag = false;
        }

        static int GrowCapacity(int current, int required, int minCapacity)
        {
            int newCap = current > 0 ? current : minCapacity;
            if (newCap < minCapacity) newCap = minCapacity;
            while (newCap < required)
            {
                int doubled = newCap << 1;
                if (doubled <= newCap)
                    return required;
                newCap = doubled;
            }
            return newCap;
        }
    }
}
