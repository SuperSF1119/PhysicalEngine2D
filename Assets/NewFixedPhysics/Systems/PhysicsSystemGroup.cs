// ═══════════════════════════════════════════════════════════════════════════════
// PhysicsSystemGroup.cs
// 计划归属: impl-systems — 14 步物理管线调度入口
// 计划文件: .cursor/plans/ecs_physics_full_v1_3c2cbe30.plan.md
// 对应文档: Docs/Modules/Infrastructure/PhysicsSystemGroup.md
// 功能概述: 物理步进管线调度器。PhysicsWorld.Step() 委托此处执行 14 步管线。
//          碰撞检测: #01 BroadPhase + #02 NarrowPhase → Complete()①
//          求解阶段: #03 IslandSystem (主线程)
//                     + #04 Gather (ClearJob→SortJob→GatherFromChainJob)
//                     + #05 ConstraintPrepareJob (IJob, gatherHandle→prepareHandle)
//                     + #06-#08 IslandBatchSolverJob (IJobParallelFor, prepareHandle→storeHandle)
//                     + #09 ScatterFinalizeJob (SoA→ECS + dirty flag 标记)
//                     #04-#09 全链式 0 Complete
//          后处理:   #10 CCDJob(IJob) → ClearSpeedFlags → #11 BVHRefit (R1→R2, 0 Complete)
//                     → #12 SleepIslandJob(IJob)
//                     → Fork(#13 Events ‖ #14 BodyMove) → Join → Complete()②
//                     → ReleaseSolverTempData
//          同步点: Complete()① (碰撞后) + Complete()② (管线末)
//                  + BroadPhase 内部 Complete()⓪ (Phase B 正确性屏障, 全链路唯一同步点)
//          BVHRefit: R1 → R2 纯 JobHandle 链式 (BuildEnlargeDirtyCellListJob 已消除,
//                  R2 使用 cellCount 调度 + early-exit, 与 BroadPhase 同策略)
//          BroadPhase 内部 Pre-A → Phase A → Post-A → Phase B: 全链式 0 中间 Complete
//          后处理阶段 CCD/Sleep 为 IJob 链式调度, 禁用时透传上游 handle (不截断链)
// ═══════════════════════════════════════════════════════════════════════════════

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
    public static class PhysicsJobCompletionTracePhase
    {
        public const int BroadPhasePairFinding = 1;
        public const int NarrowPhasePerCell = 2;
    }

    public unsafe struct PhysicsJobCompletionTraceRecord
    {
        public int Order;
        public int ThreadIndex;
        public int ThreadOrder;
        public int Phase;
        public int CellIndex;
        public int LocalEvent0;
        public int LocalEvent1;
        public int LocalEvent2;
        public int LocalEvent3;
        public int OverflowFlag;
        public int OverflowReasonFlags;
        public long CompletedTicks;
    }

    public unsafe struct PhysicsJobCompletionTraceBuffer
    {
        public int Count;
        public int Dropped;
        public int Capacity;
        public int FrameIndex;
        public long StartTicks;
        public long Frequency;
        public PhysicsJobCompletionTraceRecord* Records;
        public int* ThreadCounts;
    }

    public static unsafe class PhysicsJobCompletionTrace
    {
        const int MaxDumpRecords = 256;
        const int MaxThreadTraceSlots = 128;

        public static PhysicsJobCompletionTraceBuffer* Allocate(int capacity, int frameIndex)
        {
            if (capacity <= 0)
                return null;

            PhysicsJobCompletionTraceBuffer* buffer =
                (PhysicsJobCompletionTraceBuffer*)UnsafeUtility.Malloc(
                    sizeof(PhysicsJobCompletionTraceBuffer), 64, Allocator.TempJob);

            buffer->Count = 0;
            buffer->Dropped = 0;
            buffer->Capacity = capacity;
            buffer->FrameIndex = frameIndex;
            buffer->StartTicks = Stopwatch.GetTimestamp();
            buffer->Frequency = Stopwatch.Frequency;
            buffer->Records =
                (PhysicsJobCompletionTraceRecord*)UnsafeUtility.Malloc(
                    sizeof(PhysicsJobCompletionTraceRecord) * capacity, 64, Allocator.TempJob);
            UnsafeUtility.MemClear(
                buffer->Records,
                sizeof(PhysicsJobCompletionTraceRecord) * capacity);
            buffer->ThreadCounts =
                (int*)UnsafeUtility.Malloc(sizeof(int) * MaxThreadTraceSlots, 64, Allocator.TempJob);
            UnsafeUtility.MemClear(buffer->ThreadCounts, sizeof(int) * MaxThreadTraceSlots);

            return buffer;
        }

        public static void Free(PhysicsJobCompletionTraceBuffer* buffer)
        {
            if (buffer == null)
                return;

            if (buffer->Records != null)
                UnsafeUtility.Free(buffer->Records, Allocator.TempJob);
            if (buffer->ThreadCounts != null)
                UnsafeUtility.Free(buffer->ThreadCounts, Allocator.TempJob);

            UnsafeUtility.Free(buffer, Allocator.TempJob);
        }

        public static void Record(
            PhysicsJobCompletionTraceBuffer* buffer,
            int phase,
            int threadIndex,
            int cellIndex,
            int localEvent0,
            int localEvent1,
            int localEvent2,
            int localEvent3,
            int overflowFlag,
            int overflowReasonFlags)
        {
            if (buffer == null || buffer->Records == null)
                return;

            int order = Interlocked.Increment(ref buffer->Count) - 1;
            int recordIndex = order;
            if (recordIndex < 0 || recordIndex >= buffer->Capacity)
            {
                Interlocked.Increment(ref buffer->Dropped);
                return;
            }

            int threadOrder = -1;
            if (threadIndex >= 0 && threadIndex < MaxThreadTraceSlots && buffer->ThreadCounts != null)
                threadOrder = Interlocked.Increment(ref buffer->ThreadCounts[threadIndex]) - 1;

            buffer->Records[recordIndex] = new PhysicsJobCompletionTraceRecord
            {
                Order = order,
                ThreadIndex = threadIndex,
                ThreadOrder = threadOrder,
                Phase = phase,
                CellIndex = cellIndex,
                LocalEvent0 = localEvent0,
                LocalEvent1 = localEvent1,
                LocalEvent2 = localEvent2,
                LocalEvent3 = localEvent3,
                OverflowFlag = overflowFlag,
                OverflowReasonFlags = overflowReasonFlags,
                CompletedTicks = Stopwatch.GetTimestamp(),
            };
        }

        public static void Dump(PhysicsJobCompletionTraceBuffer* buffer, string label)
        {
            if (buffer == null)
                return;

            int written = buffer->Count < buffer->Capacity ? buffer->Count : buffer->Capacity;
            int logCount = written < MaxDumpRecords ? written : MaxDumpRecords;
            UnityEngine.Debug.Log(
                $"[JobCompletionTrace][{label}] frame={buffer->FrameIndex}, completed={buffer->Count}, " +
                $"written={written}, dropped={buffer->Dropped}, capacity={buffer->Capacity}");

            for (int i = 0; i < logCount; i++)
            {
                PhysicsJobCompletionTraceRecord record = buffer->Records[i];
                UnityEngine.Debug.Log(FormatRecord(label, buffer, record));
            }

            if (written > logCount)
            {
                UnityEngine.Debug.Log(
                    $"[JobCompletionTrace][{label}] frame={buffer->FrameIndex}, omitted={written - logCount} records " +
                    $"after first {MaxDumpRecords} to avoid log flooding.");
            }
        }

        static string FormatTiming(PhysicsJobCompletionTraceBuffer* buffer, PhysicsJobCompletionTraceRecord record)
        {
            long elapsedTicks = record.CompletedTicks - buffer->StartTicks;
            double elapsedMs = buffer->Frequency > 0
                ? elapsedTicks * 1000.0 / buffer->Frequency
                : 0.0;

            return
                $"thread={record.ThreadIndex}, threadOrder={record.ThreadOrder}, " +
                $"completedTicks={record.CompletedTicks}, elapsedTicks={elapsedTicks}, " +
                $"t+{elapsedMs:F3}ms";
        }

        static string FormatRecord(string label, PhysicsJobCompletionTraceBuffer* buffer, PhysicsJobCompletionTraceRecord record)
        {
            string timing = FormatTiming(buffer, record);
            switch (record.Phase)
            {
                case PhysicsJobCompletionTracePhase.BroadPhasePairFinding:
                    return
                        $"[JobCompletionTrace][{label}] order={record.Order}, " +
                        $"frame={buffer->FrameIndex}, " +
                        $"{timing}, localEvent=BroadPhase.PairFinding, cell={record.CellIndex}, " +
                        $"moved={record.LocalEvent0}, uniqueShapes={record.LocalEvent1}, " +
                        $"ddPairs={record.LocalEvent2}, dsPairs={record.LocalEvent3}, " +
                        $"overflow={record.OverflowFlag}, reasons={record.OverflowReasonFlags}";

                case PhysicsJobCompletionTracePhase.NarrowPhasePerCell:
                    return
                        $"[JobCompletionTrace][{label}] order={record.Order}, " +
                        $"frame={buffer->FrameIndex}, " +
                        $"{timing}, localEvent=NarrowPhase.PerCell, cell={record.CellIndex}, " +
                        $"pairs={record.LocalEvent0}, contacts={record.LocalEvent1}, " +
                        $"sensors={record.LocalEvent2}, overflow={record.OverflowFlag}, " +
                        $"reasons={record.OverflowReasonFlags}";

                default:
                    return
                        $"[JobCompletionTrace][{label}] order={record.Order}, " +
                        $"frame={buffer->FrameIndex}, " +
                        $"{timing}, localEvent=Unknown({record.Phase}), cell={record.CellIndex}, " +
                        $"e0={record.LocalEvent0}, e1={record.LocalEvent1}, " +
                        $"e2={record.LocalEvent2}, e3={record.LocalEvent3}, " +
                        $"overflow={record.OverflowFlag}, reasons={record.OverflowReasonFlags}";
            }
        }
    }

    public struct ScatterRotationDiagnosticRecord
    {
        public int ReasonFlags;
        public int EntityIndex;
        public int SimIndex;
        public int ArchetypeIndex;
        public int ChunkIndex;
        public int Row;
        public long OldRotC;
        public long OldRotS;
        public long OldLenSq;
        public long DeltaRotC;
        public long DeltaRotS;
        public long DeltaLenSq;
        public long ComposedRotC;
        public long ComposedRotS;
        public long ComposedLenSq;
        public long FinalRotC;
        public long FinalRotS;
        public long FinalLenSq;
        public long PosX;
        public long PosY;
        public long DeltaPosX;
        public long DeltaPosY;
        public long AngularVelocity;
    }

    public unsafe struct ScatterRotationDiagnosticBuffer
    {
        public int Count;
        public int Dropped;
        public int Capacity;
        public ScatterRotationDiagnosticRecord* Records;
    }

    public static unsafe class ScatterRotationDiagnostics
    {
        public const int Capacity = 64;
        const int MaxLogRecords = 16;
        public const int ReasonOld = 1;
        public const int ReasonDelta = 2;
        public const int ReasonComposed = 4;
        public const int ReasonFinal = 8;

        public static ScatterRotationDiagnosticBuffer* Allocate()
        {
            ScatterRotationDiagnosticBuffer* diagnostics =
                (ScatterRotationDiagnosticBuffer*)UnsafeUtility.Malloc(
                    sizeof(ScatterRotationDiagnosticBuffer), 64, Allocator.TempJob);

            diagnostics->Count = 0;
            diagnostics->Dropped = 0;
            diagnostics->Capacity = Capacity;
            diagnostics->Records =
                (ScatterRotationDiagnosticRecord*)UnsafeUtility.Malloc(
                    sizeof(ScatterRotationDiagnosticRecord) * Capacity,
                    64,
                    Allocator.TempJob);
            UnsafeUtility.MemClear(
                diagnostics->Records,
                sizeof(ScatterRotationDiagnosticRecord) * Capacity);

            return diagnostics;
        }

        public static void Dump(ref PhysicsWorld world)
        {
            if (world.SolverTempScatterRotationDiagnostics == 0)
                return;

            ScatterRotationDiagnosticBuffer* diagnostics =
                (ScatterRotationDiagnosticBuffer*)world.SolverTempScatterRotationDiagnostics;
            int total = diagnostics->Count;
            int dropped = diagnostics->Dropped;
            int count = total < diagnostics->Capacity ? total : diagnostics->Capacity;

            if (total == 0 && dropped == 0)
                return;

            UnityEngine.Debug.LogWarning(
                $"[Solver][Scatter RotDiag] records={count}, total={total}, dropped={dropped}, capacity={diagnostics->Capacity}");

            int logCount = count < MaxLogRecords ? count : MaxLogRecords;
            for (int i = 0; i < logCount; i++)
            {
                ScatterRotationDiagnosticRecord r = diagnostics->Records[i];
                UnityEngine.Debug.LogWarning(
                    $"[Solver][Scatter RotDiag #{i}] reasons={ReasonName(r.ReasonFlags)}, " +
                    $"entity={r.EntityIndex}, sim={r.SimIndex}, archetype={r.ArchetypeIndex}, chunk={r.ChunkIndex}, row={r.Row}, " +
                    $"oldRotRaw=(c:{r.OldRotC}, s:{r.OldRotS}), oldRot=(c:{RawFPToDouble(r.OldRotC):F6}, s:{RawFPToDouble(r.OldRotS):F6}), oldLenSq={RawFPToDouble(r.OldLenSq):F6}, " +
                    $"deltaRotRaw=(c:{r.DeltaRotC}, s:{r.DeltaRotS}), deltaRot=(c:{RawFPToDouble(r.DeltaRotC):F6}, s:{RawFPToDouble(r.DeltaRotS):F6}), deltaLenSq={RawFPToDouble(r.DeltaLenSq):F6}, " +
                    $"composedRotRaw=(c:{r.ComposedRotC}, s:{r.ComposedRotS}), composedRot=(c:{RawFPToDouble(r.ComposedRotC):F6}, s:{RawFPToDouble(r.ComposedRotS):F6}), composedLenSq={RawFPToDouble(r.ComposedLenSq):F6}, " +
                    $"finalRotRaw=(c:{r.FinalRotC}, s:{r.FinalRotS}), finalRot=(c:{RawFPToDouble(r.FinalRotC):F6}, s:{RawFPToDouble(r.FinalRotS):F6}), finalLenSq={RawFPToDouble(r.FinalLenSq):F6}, " +
                    $"posRaw=({r.PosX}, {r.PosY}), pos=({RawFPToDouble(r.PosX):F6}, {RawFPToDouble(r.PosY):F6}), " +
                    $"deltaPosRaw=({r.DeltaPosX}, {r.DeltaPosY}), deltaPos=({RawFPToDouble(r.DeltaPosX):F6}, {RawFPToDouble(r.DeltaPosY):F6}), " +
                    $"angVelRaw={r.AngularVelocity}, angVel={RawFPToDouble(r.AngularVelocity):F6}");
            }

            if (count > logCount)
                UnityEngine.Debug.LogWarning(
                    $"[Solver][Scatter RotDiag] omitted={count - logCount} records in this dump to avoid log flooding.");
        }

        public static string ReasonName(int flags)
        {
            string result = string.Empty;
            AppendReason(ref result, flags, ReasonOld, "Old");
            AppendReason(ref result, flags, ReasonDelta, "Delta");
            AppendReason(ref result, flags, ReasonComposed, "Composed");
            AppendReason(ref result, flags, ReasonFinal, "Final");
            return result.Length == 0 ? "None" : result;
        }

        static void AppendReason(ref string result, int flags, int bit, string name)
        {
            if ((flags & bit) == 0)
                return;

            if (result.Length > 0)
                result += "|";
            result += name;
        }

        static double RawFPToDouble(long rawValue)
        {
            return rawValue / 4294967296.0;
        }
    }

    public struct BodyStateDiagnosticRecord
    {
        public int Stage;
        public int SubStep;
        public int ReasonFlags;
        public int EntityIndex;
        public int SimIndex;
        public int IslandIndex;
        public int LocalIndex;
        public long SimPosX;
        public long SimPosY;
        public long SimRotC;
        public long SimRotS;
        public long SimRotLenSq;
        public long DeltaPosX;
        public long DeltaPosY;
        public long DeltaRotC;
        public long DeltaRotS;
        public long DeltaRotLenSq;
        public long VelocityX;
        public long VelocityY;
        public long AngularVelocity;
    }

    public unsafe struct BodyStateDiagnosticBuffer
    {
        public int Count;
        public int Dropped;
        public int Capacity;
        public BodyStateDiagnosticRecord* Records;
    }

    public static unsafe class BodyStateDiagnosticRecorder
    {
        public const int StageAfterGather = 1;
        public const int StageAfterPrepare = 2;
        public const int StageSolverStart = 3;
        public const int StageAfterIntegrateVelocities = 4;
        public const int StageAfterWarmStart = 5;
        public const int StageAfterSolveBiased = 6;
        public const int StageAfterIntegratePositions = 7;
        public const int StageAfterSolveUnbiased = 8;
        public const int StageAfterRestitution = 9;
        public const int StageBeforeScatter = 10;

        public const int ReasonSimRotation = 1;
        public const int ReasonDeltaRotation = 2;
        public const int ReasonVelocity = 4;
        public const int ReasonAngularVelocity = 8;
        public const int ReasonDeltaPosition = 16;

        public static void RecordIfSuspicious(
            BodyStateDiagnosticBuffer* diagnostics,
            int stage,
            int subStep,
            int islandIndex,
            int localIndex,
            int entityIndex,
            int simIndex,
            BodyStateSoA states,
            BodySimSoA sims,
            long maxVelocityAbsRaw,
            long maxAngularVelocityAbsRaw,
            long maxDeltaPositionAbsRaw)
        {
            if (diagnostics == null)
                return;

            long simRotC = sims.RotC[simIndex];
            long simRotS = sims.RotS[simIndex];
            long deltaRotC = states.DeltaRotationC[simIndex];
            long deltaRotS = states.DeltaRotationS[simIndex];
            long simRotLenSq;
            long deltaRotLenSq;

            int reasonFlags = 0;
            if (IsRotationSuspicious(simRotC, simRotS, out simRotLenSq))
                reasonFlags |= ReasonSimRotation;
            if (IsRotationSuspicious(deltaRotC, deltaRotS, out deltaRotLenSq))
                reasonFlags |= ReasonDeltaRotation;

            long vx = states.VelocityX[simIndex];
            long vy = states.VelocityY[simIndex];
            long w = states.AngularVelocity[simIndex];
            long dpX = states.DeltaPositionX[simIndex];
            long dpY = states.DeltaPositionY[simIndex];

            if (AbsRaw(vx) > maxVelocityAbsRaw || AbsRaw(vy) > maxVelocityAbsRaw)
                reasonFlags |= ReasonVelocity;
            if (AbsRaw(w) > maxAngularVelocityAbsRaw)
                reasonFlags |= ReasonAngularVelocity;
            if (AbsRaw(dpX) > maxDeltaPositionAbsRaw || AbsRaw(dpY) > maxDeltaPositionAbsRaw)
                reasonFlags |= ReasonDeltaPosition;

            if (reasonFlags == 0)
                return;

            int index = Interlocked.Increment(ref diagnostics->Count) - 1;
            if (index >= diagnostics->Capacity)
            {
                Interlocked.Increment(ref diagnostics->Dropped);
                return;
            }

            diagnostics->Records[index] = new BodyStateDiagnosticRecord
            {
                Stage = stage,
                SubStep = subStep,
                ReasonFlags = reasonFlags,
                EntityIndex = entityIndex,
                SimIndex = simIndex,
                IslandIndex = islandIndex,
                LocalIndex = localIndex,
                SimPosX = sims.PosX[simIndex],
                SimPosY = sims.PosY[simIndex],
                SimRotC = simRotC,
                SimRotS = simRotS,
                SimRotLenSq = simRotLenSq,
                DeltaPosX = dpX,
                DeltaPosY = dpY,
                DeltaRotC = deltaRotC,
                DeltaRotS = deltaRotS,
                DeltaRotLenSq = deltaRotLenSq,
                VelocityX = vx,
                VelocityY = vy,
                AngularVelocity = w
            };
        }

        static bool IsRotationSuspicious(long cRaw, long sRaw, out long lenSqRaw)
        {
            FP c = FP.FromRaw(cRaw);
            FP s = FP.FromRaw(sRaw);
            FP lenSq = c * c + s * s;
            lenSqRaw = lenSq.RawValue;
            FP diff = lenSq > FP.One ? lenSq - FP.One : FP.One - lenSq;
            return diff > FP.EN2;
        }

        static long AbsRaw(long value)
        {
            if (value == long.MinValue)
                return long.MaxValue;
            return value < 0 ? -value : value;
        }
    }

    public static unsafe class BodyStateDiagnostics
    {
        public const int Capacity = 512;
        const int MaxLogRecords = 24;

        public static BodyStateDiagnosticBuffer* Allocate()
        {
            BodyStateDiagnosticBuffer* diagnostics =
                (BodyStateDiagnosticBuffer*)UnsafeUtility.Malloc(
                    sizeof(BodyStateDiagnosticBuffer), 64, Allocator.TempJob);

            diagnostics->Count = 0;
            diagnostics->Dropped = 0;
            diagnostics->Capacity = Capacity;
            diagnostics->Records =
                (BodyStateDiagnosticRecord*)UnsafeUtility.Malloc(
                    sizeof(BodyStateDiagnosticRecord) * Capacity,
                    64,
                    Allocator.TempJob);
            UnsafeUtility.MemClear(
                diagnostics->Records,
                sizeof(BodyStateDiagnosticRecord) * Capacity);

            return diagnostics;
        }

        public static void Dump(ref PhysicsWorld world)
        {
            if (world.SolverTempBodyStateDiagnostics == 0)
                return;

            BodyStateDiagnosticBuffer* diagnostics =
                (BodyStateDiagnosticBuffer*)world.SolverTempBodyStateDiagnostics;
            int total = diagnostics->Count;
            int dropped = diagnostics->Dropped;
            int count = total < diagnostics->Capacity ? total : diagnostics->Capacity;

            if (total == 0 && dropped == 0)
                return;

            UnityEngine.Debug.LogWarning(
                $"[Solver][BodyStateDiag] records={count}, total={total}, dropped={dropped}, capacity={diagnostics->Capacity}");

            int logCount = count < MaxLogRecords ? count : MaxLogRecords;
            for (int i = 0; i < logCount; i++)
            {
                BodyStateDiagnosticRecord r = diagnostics->Records[i];
                UnityEngine.Debug.LogWarning(
                    $"[Solver][BodyStateDiag #{i}] stage={StageName(r.Stage)}, sub={r.SubStep}, reasons={ReasonName(r.ReasonFlags)}, " +
                    $"entity={r.EntityIndex}, sim={r.SimIndex}, island={r.IslandIndex}, local={r.LocalIndex}, " +
                    $"simPosRaw=({r.SimPosX}, {r.SimPosY}), simPos=({RawFPToDouble(r.SimPosX):F6}, {RawFPToDouble(r.SimPosY):F6}), " +
                    $"simRotRaw=(c:{r.SimRotC}, s:{r.SimRotS}), simRot=(c:{RawFPToDouble(r.SimRotC):F6}, s:{RawFPToDouble(r.SimRotS):F6}), simRotLenSq={RawFPToDouble(r.SimRotLenSq):F6}, " +
                    $"deltaPosRaw=({r.DeltaPosX}, {r.DeltaPosY}), deltaPos=({RawFPToDouble(r.DeltaPosX):F6}, {RawFPToDouble(r.DeltaPosY):F6}), " +
                    $"deltaRotRaw=(c:{r.DeltaRotC}, s:{r.DeltaRotS}), deltaRot=(c:{RawFPToDouble(r.DeltaRotC):F6}, s:{RawFPToDouble(r.DeltaRotS):F6}), deltaRotLenSq={RawFPToDouble(r.DeltaRotLenSq):F6}, " +
                    $"velRaw=({r.VelocityX}, {r.VelocityY}), vel=({RawFPToDouble(r.VelocityX):F6}, {RawFPToDouble(r.VelocityY):F6}), " +
                    $"angVelRaw={r.AngularVelocity}, angVel={RawFPToDouble(r.AngularVelocity):F6}");
            }

            if (count > logCount)
                UnityEngine.Debug.LogWarning(
                    $"[Solver][BodyStateDiag] omitted={count - logCount} records in this dump to avoid log flooding.");
        }

        public static string StageName(int stage)
        {
            switch (stage)
            {
                case BodyStateDiagnosticRecorder.StageAfterGather: return "AfterGather";
                case BodyStateDiagnosticRecorder.StageAfterPrepare: return "AfterPrepare";
                case BodyStateDiagnosticRecorder.StageSolverStart: return "SolverStart";
                case BodyStateDiagnosticRecorder.StageAfterIntegrateVelocities: return "AfterIntegrateVelocities";
                case BodyStateDiagnosticRecorder.StageAfterWarmStart: return "AfterWarmStart";
                case BodyStateDiagnosticRecorder.StageAfterSolveBiased: return "AfterSolveBiased";
                case BodyStateDiagnosticRecorder.StageAfterIntegratePositions: return "AfterIntegratePositions";
                case BodyStateDiagnosticRecorder.StageAfterSolveUnbiased: return "AfterSolveUnbiased";
                case BodyStateDiagnosticRecorder.StageAfterRestitution: return "AfterRestitution";
                case BodyStateDiagnosticRecorder.StageBeforeScatter: return "BeforeScatter";
                default: return $"Unknown({stage})";
            }
        }

        public static string ReasonName(int flags)
        {
            string result = string.Empty;
            AppendReason(ref result, flags, BodyStateDiagnosticRecorder.ReasonSimRotation, "SimRotation");
            AppendReason(ref result, flags, BodyStateDiagnosticRecorder.ReasonDeltaRotation, "DeltaRotation");
            AppendReason(ref result, flags, BodyStateDiagnosticRecorder.ReasonVelocity, "Velocity");
            AppendReason(ref result, flags, BodyStateDiagnosticRecorder.ReasonAngularVelocity, "AngularVelocity");
            AppendReason(ref result, flags, BodyStateDiagnosticRecorder.ReasonDeltaPosition, "DeltaPosition");
            return result.Length == 0 ? "None" : result;
        }

        static void AppendReason(ref string result, int flags, int bit, string name)
        {
            if ((flags & bit) == 0)
                return;

            if (result.Length > 0)
                result += "|";
            result += name;
        }

        static double RawFPToDouble(long rawValue)
        {
            return rawValue / 4294967296.0;
        }
    }

    [BurstCompile]
    public unsafe struct BodyStateDiagnosticJob : IJobParallelFor
    {
        [ReadOnly] public BodyStateSoA BodyStates;
        [ReadOnly] public BodySimSoA BodySims;
        [NativeDisableUnsafePtrRestriction] public BodyStateDiagnosticBuffer* Diagnostics;
        public int Stage;
        public int SubStep;
        public long MaxVelocityAbsRaw;
        public long MaxAngularVelocityAbsRaw;
        public long MaxDeltaPositionAbsRaw;

        public void Execute(int index)
        {
            int simIndex = index + 1;
            BodyStateDiagnosticRecorder.RecordIfSuspicious(
                Diagnostics,
                Stage,
                SubStep,
                -1,
                index,
                BodySims.SimToEntity[simIndex],
                simIndex,
                BodyStates,
                BodySims,
                MaxVelocityAbsRaw,
                MaxAngularVelocityAbsRaw,
                MaxDeltaPositionAbsRaw);
        }
    }

    /// <summary>
    /// 物理步进管线顶层调度器。PhysicsWorld.Step() 委托此处执行完整管线。
    /// <para>14 步管线 (文档: PhysicsSystemGroup.md §1):</para>
    /// <para>╔═碰撞检测═╗ #01 BroadPhase → #02 NarrowPhase → Complete()①</para>
    /// <para>╔═求解阶段═╗ #03 Island(主线程) → #04 Gather → #05 ConstraintPrepareJob(IJob)
    /// → #06-#08 IslandBatchSolverJob → #09 Scatter (全链式 0 Complete)</para>
    /// <para>╔═后处理═══╗ #10 CCD → #11 BVHRefit → #12 Sleep</para>
    /// <para>           → Fork(#13 Events ‖ #14 BodyMove) → Join → Complete()②</para>
    /// </summary>
    public static unsafe class PhysicsSystemGroup
    {
        /// <summary>
        /// 执行完整物理步进管线。由 PhysicsWorld.Step() 在 IsLocked=true 期间调用。
        /// <para>同步点策略 (PhysicsSystemGroup.md §2):</para>
        /// <para>  Complete()⓪ — BroadPhase 内部 overflow retry 屏障 (Pre-A + Phase A→Post-A→Phase B 链式)</para>
        /// <para>  Complete()① — #02 NarrowPhase Merge+Sensor Fork-Join 后, #03 IslandSystem 主线程前</para>
        /// <para>  BVHRefit 内部 — 0 Complete, R1 → R2 纯 JobHandle 链式 (BuildJob 已消除)</para>
        /// <para>  Complete()② — #13/#14 Fork-Join 后, Step() 返回前 + Solver 临时数据释放</para>
        /// <para>求解阶段 (#04-#09): Clear→Sort→GatherFromChain→ConstraintPrepareJob→IslandBatchSolverJob
        /// →ScatterFinalizeJob 全链式 0 Complete, Scatter 返回不 Complete。</para>
        /// <para>后处理阶段 (#10-#14) 全链式 JobHandle 传递: solverHandle
        /// → CCDJob.Schedule(IJob) → ClearSpeedFlags → BVHRefit (R1→R2, 0 Complete)
        /// → SleepIslandJob.Schedule(IJob) → Fork(#13 ‖ #14) → Complete()②。
        /// CCD/Sleep 禁用时透传上游 handle (不截断链, 不引入额外 Complete)。</para>
        /// </summary>
        /// <param name="world">物理世界引用 (全部 Store/Buffer/BVH 均通过此访问)</param>
        public static void Update(ref PhysicsWorld world)
        {
            // ── 帧初: 确保 DirtyFlags 容量足够 + 清零 (BVHRefitSystem.md §4.1 / §9.1) ──
            int totalGlobalChunks = CountGlobalChunks(ref world);
            world.RefitDirtyFlags.ResizeIfNeeded(totalGlobalChunks);
            world.RefitDirtyFlags.ClearAll();

            // ═══════════════════════════════════════════════════════════════
            //  Zone A: 碰撞检测阶段 (#01-#03)
            //  PhysicsSystemGroup.md §2 / §8.1
            // ═══════════════════════════════════════════════════════════════

            // #01 BroadPhase: Pre-A → Phase A → Post-A → Phase B (含 Complete()⓪ overflow retry)
            BroadPhaseSystem.Execute(ref world);

    
            // #02 NarrowPhase: NarrowPhasePerCellJob → MergeContactsJob + MergeSensorsJob
            NarrowPhaseSystem.Execute(ref world);


            return;
            // ── Complete()① ── 碰撞检测阶段结束同步点。
            // BroadPhase/NarrowPhase 内部已 Complete, ContactStore 数据就绪。
            // IslandSystem 在主线程执行, 需要 ContactStore 完全可访问。

            // #03 IslandSystem: Merge + Split (主线程 BurstCompile, 非 Job)
            IslandSystem.Execute(ref world);

            // ═══════════════════════════════════════════════════════════════
            //  Zone B: 求解阶段 (#04-#09)
            //  返回 scatterHandle — Zone C 从此延续, 不在 Solver 内 Complete
            //  PhysicsSystemGroup.md §2 / §3
            // ═══════════════════════════════════════════════════════════════
            JobHandle solverHandle = SolverPipeline.Execute(ref world);

            // ═══════════════════════════════════════════════════════════════
            //  Zone C: 后处理阶段 (#10-#14, 链式 + Fork-Join)
            //  全链式 JobHandle 传递, BVHRefit 内部 0 Complete (R1→R2 纯 JobHandle 链式)。
            //  依赖链: solverHandle → ccdHandle → clearHandle → refitHandle → sleepHandle
            //        → Fork(#13 Events ‖ #14 BodyMove) → Complete()②
            //  PhysicsSystemGroup.md §2 / §3
            // ═══════════════════════════════════════════════════════════════

            // #10 CCD: Bullet TOI (IJob, 链式调度, PhysicsSystemGroup.md §4 / CCDPipeline.md §2)
            //   EnableContinuous==false 时透传 solverHandle; 否则 CCDJob.Schedule(solverHandle)
            JobHandle ccdHandle = CCDSystem.Schedule(ref world, solverHandle);

            // Post-CCD: 清零 IsSpeedCapped (IJobParallelFor, 链式调度, 无内部 Complete)
            JobHandle clearHandle = SolverPipeline.ClearSpeedFlags(ref world, ccdHandle);

            // #11 BVHRefit: Phase R1 → R2 纯 JobHandle 链式, 内部 0 Complete
            //   clearHandle → R1 (per-slot 链式) → R2 (全 Cell + early-exit) → refitHandle
            //   BuildEnlargeDirtyCellListJob 已消除: R2 使用 cellCount 调度 + early-exit
            JobHandle refitHandle = BVHRefitSystem.Execute(ref world, clearHandle);

            // #12 SleepIslandSystem: 休眠判定 (IJob, 链式调度, PhysicsSystemGroup.md §5 方案 B)
            //   EnableSleep==false 时透传 refitHandle; 否则 SleepIslandJob.Schedule(refitHandle)
            JobHandle sleepHandle = SleepIslandSystem.Schedule(ref world, refitHandle);

            // ── Fork: #13 + #14 并行 (PhysicsSystemGroup.md §7.5) ──
            JobHandle eventHandle = EventCollectionSystem.Schedule(ref world, sleepHandle);
            JobHandle bodyMoveHandle = BodyMoveCollectionSystem.Schedule(ref world, sleepHandle);

            // ── Complete()② ── 管线结束同步点。
            // Step() 返回后用户可能立即调用 world.GetContactEvents() / GetBodyEvents()。
            JobHandle.CombineDependencies(eventHandle, bodyMoveHandle).Complete();

            BodyStateDiagnostics.Dump(ref world);

            // Solver 临时数据释放: 移至 Complete()② 之后。
            // CCD 不再内部 Complete solverHandle, 但 Complete()② 保证全部 Job 已完成,
            // 此处安全释放 TempJob 分配的 SolverTemp 资源。
            ReleaseSolverTempData(ref world);

            // BVHRefit R1 entries 释放: R1 使用 Allocator.TempJob, R2 结束后可安全释放。
            ReleaseRefitEntries(ref world);

            // BVHRefit Enlarge overflow retry: R1 已写回新 FatAABB 但 MoveProxy 被丢弃,
            // 下帧 containment 恒为 true → 永久漏掉。同帧扩容 + 强制全量重跑修复。
            HandleRefitEnlargeOverflow(ref world);
        }

        static unsafe void DumpSolverStateDiagnostics(ref PhysicsWorld world, string stage)
        {
            const int MaxLogs = 16;
            const double MinRotLenSq = 0.99;
            const double MaxRotLenSq = 1.01;
            const double MaxReasonableAbsPosition = 1024.0;
            const double MaxReasonableDelta = 1024.0;

            int totalBodyCount = world.SolverBodyCount;
            if (totalBodyCount <= 0)
                return;

            BodySimSoA bodySims = BodySimSoA.FromBlock(ref world.BodySimBlock);
            BodyStateSoA bodyStates = BodyStateSoA.FromBlock(ref world.BodyStateBlock);

            double maxSpeed = RawFPToDoubleLocal(world.Settings.MaxLinearVelocity.RawValue);
            if (maxSpeed <= 0.0)
                maxSpeed = 80.0;
            double speedThreshold = maxSpeed * 4.0;
            double speedThresholdSq = speedThreshold * speedThreshold;

            int logs = 0;
            int dropped = 0;
            for (int simIndex = 1; simIndex <= totalBodyCount; simIndex++)
            {
                int entityIndex = bodySims.SimToEntity[simIndex];
                if (entityIndex <= 0)
                    continue;

                EntityInfo* info = world.EntityStorePtr->GetInfoUnchecked(entityIndex);
                Archetype* arch = &world.ArchetypesPtr[info->ArchetypeIndex];
                byte* chunkBuf = arch->GetChunk(info->ChunkIndex).Buffer;
                int row = info->RowInChunk;

                int xfLocal = arch->GetComponentLocalIndex(world.GatherLookupCache.TransformBitIndex);
                int xfField = arch->FieldStartIndices[xfLocal];
                long* xfPosX = (long*)(chunkBuf + arch->FieldOffsets[xfField + 0]);
                long* xfPosY = (long*)(chunkBuf + arch->FieldOffsets[xfField + 1]);
                long* xfRotC = (long*)(chunkBuf + arch->FieldOffsets[xfField + 2]);
                long* xfRotS = (long*)(chunkBuf + arch->FieldOffsets[xfField + 3]);

                int motLocal = arch->GetComponentLocalIndex(world.GatherLookupCache.MotionBitIndex);
                int motField = arch->FieldStartIndices[motLocal];
                long* motVelX = (long*)(chunkBuf + arch->FieldOffsets[motField + 0]);
                long* motVelY = (long*)(chunkBuf + arch->FieldOffsets[motField + 1]);
                long* motAngVel = (long*)(chunkBuf + arch->FieldOffsets[motField + 2]);

                double simRotLenSq = RotLenSq(bodySims.RotC[simIndex], bodySims.RotS[simIndex]);
                double deltaRotLenSq = RotLenSq(bodyStates.DeltaRotationC[simIndex], bodyStates.DeltaRotationS[simIndex]);
                double ecsRotLenSq = RotLenSq(xfRotC[row], xfRotS[row]);
                double stateSpeedSq = VecLenSq(bodyStates.VelocityX[simIndex], bodyStates.VelocityY[simIndex]);
                double ecsSpeedSq = VecLenSq(motVelX[row], motVelY[row]);
                double deltaLen = System.Math.Sqrt(VecLenSq(bodyStates.DeltaPositionX[simIndex], bodyStates.DeltaPositionY[simIndex]));
                double ecsPosX = RawFPToDoubleLocal(xfPosX[row]);
                double ecsPosY = RawFPToDoubleLocal(xfPosY[row]);

                string reasons = string.Empty;
                if (simRotLenSq < MinRotLenSq || simRotLenSq > MaxRotLenSq)
                    AppendSolverStateReason(ref reasons, "SimRot");
                if (deltaRotLenSq < MinRotLenSq || deltaRotLenSq > MaxRotLenSq)
                    AppendSolverStateReason(ref reasons, "DeltaRot");
                if (ecsRotLenSq < MinRotLenSq || ecsRotLenSq > MaxRotLenSq)
                    AppendSolverStateReason(ref reasons, "EcsRot");
                if (stateSpeedSq > speedThresholdSq)
                    AppendSolverStateReason(ref reasons, "StateVelocity");
                if (ecsSpeedSq > speedThresholdSq)
                    AppendSolverStateReason(ref reasons, "EcsVelocity");
                if (deltaLen > MaxReasonableDelta)
                    AppendSolverStateReason(ref reasons, "DeltaPosition");
                if (System.Math.Abs(ecsPosX) > MaxReasonableAbsPosition || System.Math.Abs(ecsPosY) > MaxReasonableAbsPosition)
                    AppendSolverStateReason(ref reasons, "EcsPosition");

                if (reasons.Length == 0)
                    continue;

                if (logs >= MaxLogs)
                {
                    dropped++;
                    continue;
                }

                UnityEngine.Debug.LogWarning(
                    $"[Solver][StateDiag][{stage} #{logs}] reasons={reasons}, " +
                    $"sim={simIndex}, entity={entityIndex}, archetype={info->ArchetypeIndex}, chunk={info->ChunkIndex}, row={row}, " +
                    $"simStartPosRaw=({bodySims.PosX[simIndex]}, {bodySims.PosY[simIndex]}), simStartPos=({RawFPToDoubleLocal(bodySims.PosX[simIndex]):F6}, {RawFPToDoubleLocal(bodySims.PosY[simIndex]):F6}), " +
                    $"simStartRotRaw=(c:{bodySims.RotC[simIndex]}, s:{bodySims.RotS[simIndex]}), simStartRot=(c:{RawFPToDoubleLocal(bodySims.RotC[simIndex]):F6}, s:{RawFPToDoubleLocal(bodySims.RotS[simIndex]):F6}), simRotLenSq={simRotLenSq:F6}, " +
                    $"deltaPosRaw=({bodyStates.DeltaPositionX[simIndex]}, {bodyStates.DeltaPositionY[simIndex]}), deltaPos=({RawFPToDoubleLocal(bodyStates.DeltaPositionX[simIndex]):F6}, {RawFPToDoubleLocal(bodyStates.DeltaPositionY[simIndex]):F6}), " +
                    $"deltaRotRaw=(c:{bodyStates.DeltaRotationC[simIndex]}, s:{bodyStates.DeltaRotationS[simIndex]}), deltaRot=(c:{RawFPToDoubleLocal(bodyStates.DeltaRotationC[simIndex]):F6}, s:{RawFPToDoubleLocal(bodyStates.DeltaRotationS[simIndex]):F6}), deltaRotLenSq={deltaRotLenSq:F6}, " +
                    $"stateVelRaw=({bodyStates.VelocityX[simIndex]}, {bodyStates.VelocityY[simIndex]}), stateVel=({RawFPToDoubleLocal(bodyStates.VelocityX[simIndex]):F6}, {RawFPToDoubleLocal(bodyStates.VelocityY[simIndex]):F6}), " +
                    $"stateAngVelRaw={bodyStates.AngularVelocity[simIndex]}, stateAngVel={RawFPToDoubleLocal(bodyStates.AngularVelocity[simIndex]):F6}, " +
                    $"ecsPosRaw=({xfPosX[row]}, {xfPosY[row]}), ecsPos=({ecsPosX:F6}, {ecsPosY:F6}), " +
                    $"ecsRotRaw=(c:{xfRotC[row]}, s:{xfRotS[row]}), ecsRot=(c:{RawFPToDoubleLocal(xfRotC[row]):F6}, s:{RawFPToDoubleLocal(xfRotS[row]):F6}), ecsRotLenSq={ecsRotLenSq:F6}, " +
                    $"ecsVelRaw=({motVelX[row]}, {motVelY[row]}), ecsVel=({RawFPToDoubleLocal(motVelX[row]):F6}, {RawFPToDoubleLocal(motVelY[row]):F6}), " +
                    $"ecsAngVelRaw={motAngVel[row]}, ecsAngVel={RawFPToDoubleLocal(motAngVel[row]):F6}");
                logs++;
            }

            if (dropped > 0)
            {
                UnityEngine.Debug.LogWarning(
                    $"[Solver][StateDiag][{stage}] dropped={dropped}, logged={logs}, totalBodies={totalBodyCount}");
            }
        }

        static void AppendSolverStateReason(ref string reasons, string reason)
        {
            if (reasons.Length > 0)
                reasons += "|";
            reasons += reason;
        }

        static double RotLenSq(long cRaw, long sRaw)
        {
            double c = RawFPToDoubleLocal(cRaw);
            double s = RawFPToDoubleLocal(sRaw);
            return c * c + s * s;
        }

        static double VecLenSq(long xRaw, long yRaw)
        {
            double x = RawFPToDoubleLocal(xRaw);
            double y = RawFPToDoubleLocal(yRaw);
            return x * x + y * y;
        }

        static double RawFPToDoubleLocal(long rawValue)
        {
            return rawValue / 4294967296.0;
        }

        /// <summary>
        /// 计算全局 chunk 总数: 所有含 PhysTransform 且有 CompanionSlot 的 Archetype 的
        /// ChunkCount 之和。用于确定 RefitDirtyFlags 数组所需容量。
        /// <para>枚举逻辑与 ScheduleScatterFinalizeJob / SchedulePhaseR1 的
        /// ArchChunkBase 构建保持一致。</para>
        /// </summary>
        /// <returns>全局唯一 chunk 总数 (不重复计 slot)</returns>
        /// <summary>
        /// 释放 SolverPipeline 暂存在 PhysicsWorld 上的 TempJob 指针。
        /// <para>在 Complete()② 之后调用, 确保 #04-#14 全部 Job 已完成, 安全释放 TempJob 内存。</para>
        /// <para>释放: AwakeIslandIds, IslandToSimStart, ArchChunkBase。</para>
        /// </summary>
        static unsafe void ReleaseSolverTempData(ref PhysicsWorld world)
        {
            if (world.SolverTempAwakeIslandIds != 0)
            {
                UnsafeUtility.Free((void*)world.SolverTempAwakeIslandIds, Allocator.TempJob);
                world.SolverTempAwakeIslandIds = 0;
            }
            if (world.SolverTempIslandToSimStart != 0)
            {
                UnsafeUtility.Free((void*)world.SolverTempIslandToSimStart, Allocator.TempJob);
                world.SolverTempIslandToSimStart = 0;
            }
            if (world.SolverTempArchChunkBase != 0)
            {
                UnsafeUtility.Free((void*)world.SolverTempArchChunkBase, Allocator.TempJob);
                world.SolverTempArchChunkBase = 0;
            }
            if (world.SolverTempScatterRotationDiagnostics != 0)
            {
                ScatterRotationDiagnosticBuffer* diagnostics =
                    (ScatterRotationDiagnosticBuffer*)world.SolverTempScatterRotationDiagnostics;
                if (diagnostics->Records != null)
                    UnsafeUtility.Free(diagnostics->Records, Allocator.TempJob);
                UnsafeUtility.Free(diagnostics, Allocator.TempJob);
                world.SolverTempScatterRotationDiagnostics = 0;
            }
            if (world.SolverTempBodyStateDiagnostics != 0)
            {
                BodyStateDiagnosticBuffer* diagnostics =
                    (BodyStateDiagnosticBuffer*)world.SolverTempBodyStateDiagnostics;
                if (diagnostics->Records != null)
                    UnsafeUtility.Free(diagnostics->Records, Allocator.TempJob);
                UnsafeUtility.Free(diagnostics, Allocator.TempJob);
                world.SolverTempBodyStateDiagnostics = 0;
            }
        }

        /// <summary>
        /// 释放 BVHRefit Phase R1 per-slot RefitChunkEntry 数组。
        /// <para>在 Complete()② 之后调用, R1/R2 全部 Job 已完成, 安全释放 Allocator.TempJob 分配。</para>
        /// </summary>
        static unsafe void ReleaseRefitEntries(ref PhysicsWorld world)
        {
            if (world.RefitSlotEntries == null) return;
            for (int i = 0; i < 4; i++)
            {
                if (world.RefitSlotEntries[i] != null)
                {
                    UnsafeUtility.Free(world.RefitSlotEntries[i], Allocator.TempJob);
                    world.RefitSlotEntries[i] = null;
                }
            }
        }

        /// <summary>
        /// BVHRefit Enlarge overflow 同帧重试。Complete()② 后调用。
        /// <para>问题: R1 已将新 FatAABB 写回 ShapeCold, 但 CellEnlargeList 溢出导致
        /// MoveProxy 请求丢弃。下帧 R1 的 Containment 恒为 true (WorldAABB ⊆ newFatAABB),
        /// 永远不会重新发射被丢弃的请求 → BVH proxy AABB 永久陈旧。</para>
        /// <para>修复: 与 BroadPhase Pre-A overflow retry 相同模式 — 同帧扩容 + ForceRefit
        /// 全量重跑 R1→R2。Complete()② 后所有 Job 已完成, 同步 Schedule + Complete 安全。</para>
        /// <para>最大重试 MaxRefitRetries = 4, 每轮翻倍, 上限 16× 初始容量。</para>
        /// </summary>
        static unsafe void HandleRefitEnlargeOverflow(ref PhysicsWorld world)
        {
            const int MaxRefitRetries = 4;
            int cellCount = world.BroadPhase.CellCount;
            if (cellCount == 0) return;

            for (int attempt = 0; attempt < MaxRefitRetries; attempt++)
            {
                if (world.EnlargeBuffer.OverflowFlag == 0) return;

                // ─── 扩容溢出的 CellEnlargeList (翻倍) ───
                world.EnlargeBuffer.GrowOverflowed();
                world.EnlargeBuffer.ResetAll();

                // ─── 释放上轮 R1 entries (已 Complete, 安全释放) ───
                ReleaseRefitEntries(ref world);

                // ─── 同步重跑 R1→R2: ForceRefit = true 跳过 Containment ───
                // dependency = default: Complete()② 已执行, 无前置 Job 依赖。
                JobHandle retryHandle = BVHRefitSystem.ScheduleR1R2(
                    ref world, default, forceRefit: true);
                retryHandle.Complete();

                // ─── 释放 retry 的 R1 entries ───
                ReleaseRefitEntries(ref world);
            }

            if (world.EnlargeBuffer.OverflowFlag != 0)
            {
                UnityEngine.Debug.LogError(
                    $"[BVHRefit] Enlarge overflow retry exhausted after {MaxRefitRetries} attempts. " +
                    $"Some MoveProxy requests may be permanently lost — BVH proxy AABB stale.");
            }
        }

        static unsafe int CountGlobalChunks(ref PhysicsWorld world)
        {
            int archCount = world.ArchetypeCount;
            int xfBitIndex = world.GatherLookupCache.TransformBitIndex;
            int total = 0;
            for (int ai = 0; ai < archCount; ai++)
            {
                Archetype* arch = &world.ArchetypesPtr[ai];
                if (arch->Signature.Has(xfBitIndex) && arch->CompanionSlotCount > 0)
                    total += arch->ChunkCount;
            }
            return total;
        }
    }

    // ╔═══════════════════════════════════════════════════════════════════════╗
    // ║ SolverPipeline — #04-#09 求解管线编排 (全链式 0 Complete)             ║
    // ║ 计划: eliminate_preparehandle_complete_4ca675ee.plan.md              ║
    // ║ 文档: Docs/Modules/Infrastructure/PhysicsSystemGroup.md §求解阶段   ║
    // ║ 功能: Gather → ConstraintPrepareJob(IJob) → IslandBatchSolverJob    ║
    // ║       → ScatterFinalizeJob                                          ║
    // ║ 同步: #04-#09 全链式 0 Complete。awakeIds/islandToSimStart 使用     ║
    // ║       Allocator.TempJob, 在 Complete② 后释放。                      ║
    // ╚═══════════════════════════════════════════════════════════════════════╝

    /// <summary>
    /// 求解管线 (#04-#09, 全链式 0 Complete)。
    /// <para>PhysicsSystemGroup.md §3 求解阶段。</para>
    /// <para>JobHandle 链: ClearJob → SortJob → GatherFromChainJob → ConstraintPrepareJob(IJob)
    /// → IslandBatchSolverJob(IJobParallelFor) → ScatterFinalizeJob(IJobParallelFor)。</para>
    /// <para>返回 scatterHandle (不在内部 Complete): Zone C 从此句柄链式延续。</para>
    /// <para>统一 fused 路径: 所有 awake island 走 IslandBatchSolverJob, batchSize = 1。
    /// 主线程无需读 GraphPtr/SolveData 做岛分类 — 调度参数全部在 Prepare 前已知。</para>
    /// <para>#09 ScatterFinalizeJob (IJobParallelFor): SoA→ECS + ChunkRefitDirtyFlags 标记。</para>
    /// </summary>
    public static unsafe class SolverPipeline
    {
        /// <summary>
        /// 执行 #04-#09 全求解管线 (0 Complete)。
        /// <para>#04 Gather: ClearEntityToSim → IslandSort → GatherFromChainJob (链式)</para>
        /// <para>#05 ConstraintPrepareJob (IJob): gatherHandle → prepareHandle (链式)</para>
        /// <para>#06-#08 IslandBatchSolverJob (IJobParallelFor): prepareHandle → storeHandle (链式)</para>
        /// <para>#09 ScatterFinalizeJob (IJobParallelFor): storeHandle → scatterHandle (链式)</para>
        /// </summary>
        /// <returns>Scatter 句柄 (Zone C 从此延续); default 表示无工作 (0 awake islands)</returns>
        public static JobHandle Execute(ref PhysicsWorld world)
        {
            ref IslandStore islandStore = ref world.IslandStore;
            int awakeIslandCount = islandStore.AwakeIslands.Length;
            if (awakeIslandCount == 0)
            {
                world.SolverBodyCount = 0;
                return default;
            }

            // ═══════════════════════════════════════════════════════════════
            //  #04 Gather: ClearEntityToSim → IslandSort → GatherFromChainJob
            //  三 Job 全链式: clearHandle → sortHandle → gatherHandle。
            //  totalBodyCount + EnsureCapacity 在 Sort 前完成 (不依赖 Sort 结果)。
            //  gatherHandle 直接传入 ConstraintPrepareJob (IJob 链式依赖, 0 Complete)。
            // ═══════════════════════════════════════════════════════════════
            var clearJob = new ClearEntityToSimJob
            {
                EntityToSim = world.EntityToSim,
                MaxEntityCount = world.MaxEntityCapacity,
            };
            JobHandle clearHandle = clearJob.Schedule();

            // Allocator.TempJob: awakeIds/islandToSimStart 被 Sort/Gather/Prepare/Solver
            // 多个 Job 读取, 必须跨 Execute 调用存活, 在 Complete②后释放。
            int* awakeIds = (int*)UnsafeUtility.Malloc(
                sizeof(int) * awakeIslandCount, 64, Allocator.TempJob);
            Island* islands = (Island*)islandStore.Block.GetArrayRaw(0);

            int totalBodyCount = 0;
            for (int i = 0; i < awakeIslandCount; i++)
            {
                int id = islandStore.AwakeIslands[i].IslandId;
                awakeIds[i] = id;
                totalBodyCount += islands[id].BodyCount;
            }

            world.SolverBodyCount = totalBodyCount;

            if (totalBodyCount == 0)
            {
                UnsafeUtility.Free(awakeIds, Allocator.TempJob);
                return clearHandle;
            }

            islandStore.EnsureSolveDataCapacity(awakeIslandCount);
            world.BodyStateBlock.EnsureCapacity(totalBodyCount + 1);
            world.BodySimBlock.EnsureCapacity(totalBodyCount + 1);

            BodyStateSoA bodyStates = BodyStateSoA.FromBlock(ref world.BodyStateBlock);
            bodyStates.Count = totalBodyCount;
            BodySimSoA bodySims = BodySimSoA.FromBlock(ref world.BodySimBlock);
            bodySims.Count = totalBodyCount;

            int maxIslandCap = islandStore.Block.Capacity;
            int* islandToSimStart = (int*)UnsafeUtility.Malloc(
                sizeof(int) * maxIslandCap, 64, Allocator.TempJob);
            UnsafeUtility.MemClear(islandToSimStart, sizeof(int) * maxIslandCap);

            var sortJob = new IslandSortJob
            {
                AwakeIslandIds = awakeIds,
                AwakeIslandCount = awakeIslandCount,
                Islands = islands,
                SolveData = islandStore.SolveDataArray,
                IslandToSimStart = islandToSimStart,
            };
            JobHandle sortHandle = sortJob.Schedule(clearHandle);

            // ═══════════════════════════════════════════════════════════════
            //  #04 Gather Phase 3: GatherFromChainJob (IJob, island 链表遍历)
            //  链式调度: sortHandle → gatherHandle, 0 Complete。
            // ═══════════════════════════════════════════════════════════════
            int* islandNexts = (int*)world.BodyCold.GetArrayRaw(BodyColdFields.IslandNext);
            var gatherJob = new GatherFromChainJob
            {
                AwakeIslandIds = awakeIds,
                AwakeIslandCount = awakeIslandCount,
                Islands = islands,
                IslandToSimStart = islandToSimStart,
                IslandNexts = islandNexts,
                EntityStore = world.EntityStorePtr,
                Archetypes = world.ArchetypesPtr,
                Lookup = (GatherLookup*)UnsafeUtility.AddressOf(ref world.GatherLookupCache),
                DstSim = bodySims,
                DstState = bodyStates,
                EntityToSim = world.EntityToSim,
            };
            JobHandle gatherHandle = gatherJob.Schedule(sortHandle);

            // ═══════════════════════════════════════════════════════════════
            //  #05 ConstraintPrepareJob (IJob, 链式: gatherHandle → prepareHandle)
            //  全量 Job 化: RebuildAwakeJointRefs + per-island 图着色 + PreSolve
            //  + Contact/Joint Prepare。gatherHandle → prepareHandle, 0 Complete。
            // ═══════════════════════════════════════════════════════════════
            ref PhysicsSettings settings = ref world.Settings;
            int subStepCount = settings.SubStepCount;
            FP dt = settings.Dt;
            FP h = dt / (FP)subStepCount;

            FP maxLinVel = settings.MaxLinearVelocity;
            FP invH = FP.One / h;
            FP maxAngVel = FMath.Min(
                settings.MaxAngularVelocity,
                FP.FromRaw(FP.One.RawValue / 4) * invH
            );
            long maxLinVelSq = (maxLinVel * maxLinVel).RawValue;
            long maxAngVelSq = (maxAngVel * maxAngVel).RawValue;
            long diagnosticMaxVelocityAbsRaw = maxLinVel.RawValue * 4;
            long diagnosticMaxAngularVelocityAbsRaw = maxAngVel.RawValue * 4;
            long diagnosticMaxDeltaPositionAbsRaw = (maxLinVel * dt * (FP)4).RawValue;
            BodyStateDiagnosticBuffer* bodyStateDiagnostics = BodyStateDiagnostics.Allocate();

            JobHandle afterGatherDiagnosticHandle = ScheduleBodyStateDiagnosticJob(
                bodyStates,
                bodySims,
                bodyStateDiagnostics,
                BodyStateDiagnosticRecorder.StageAfterGather,
                -1,
                totalBodyCount,
                diagnosticMaxVelocityAbsRaw,
                diagnosticMaxAngularVelocityAbsRaw,
                diagnosticMaxDeltaPositionAbsRaw,
                gatherHandle);

            Softness contactSoftness = Softness.MakeSoft(settings.ContactHertz, settings.ContactDampingRatio, h);
            Softness staticSoftness = Softness.MakeSoft(
                (FP)2 * settings.ContactHertz, settings.ContactDampingRatio, h);
            Softness jointSoftness = Softness.MakeSoft(settings.JointHertz, settings.JointDampingRatio, h);

            var prepareJob = new ConstraintPrepareJob
            {
                SolveDataArray = islandStore.SolveDataArray,
                AwakeIslandIds = awakeIds,
                AwakeIslandCount = awakeIslandCount,
                Islands = islands,
                TotalBodyCount = totalBodyCount,

                ContactIslandNexts = (int*)world.ContactStore.Block.GetArrayRaw(ContactFields.IslandNext),
                ContactEdgeBodies  = (int*)world.ContactStore.Block.GetArrayRaw(ContactFields.EdgeBodies),
                ContactFlags       = (int*)world.ContactStore.Block.GetArrayRaw(ContactFields.Flags),
                ContactSetIndices  = (byte*)world.ContactStore.Block.GetArrayRaw(ContactFields.SetIndex),
                ContactPackedShapeIds = (int*)world.ContactStore.Block.GetArrayRaw(ContactFields.PackedShapeIds),
                ContactManifolds   = (Manifold*)world.ContactStore.Block.GetArrayRaw(ContactFields.Manifolds),

                HasPreSolve = world.PreSolveCallback.IsCreated,
                PreSolveCallback = world.PreSolveCallback,
                WorldIndex = settings.WorldIndex,

                EntityToSim = world.EntityToSim,
                EntityStore = world.EntityStorePtr,
                Archetypes = world.ArchetypesPtr,
                TransformBitIndex = world.GatherLookupCache.TransformBitIndex,

                BodyStates = bodyStates,
                BodySims = bodySims,
                ContactStore = (ContactStore*)UnsafeUtility.AddressOf(ref world.ContactStore),
                BodyCold = (SideStoreBlock*)UnsafeUtility.AddressOf(ref world.BodyCold),
                JointStorePtr = (JointStore*)UnsafeUtility.AddressOf(ref world.JointStore),
                BodyMassRevisions = world.BodyMassRevisions,
                BodyMassRevisionCapacity = world.MaxEntityCapacity,

                InvH = invH,
                H = h,
                ContactSoftness = contactSoftness,
                StaticSoftness = staticSoftness,
                JointSoftness = jointSoftness,
                PushOutVelocity = settings.ContactPushOutVelocity,
                RestitutionThreshold = settings.RestitutionThreshold,
                EnableWarmStarting = settings.EnableWarmStarting,
            };
            JobHandle prepareHandle = prepareJob.Schedule(afterGatherDiagnosticHandle);
            JobHandle afterPrepareDiagnosticHandle = ScheduleBodyStateDiagnosticJob(
                bodyStates,
                bodySims,
                bodyStateDiagnostics,
                BodyStateDiagnosticRecorder.StageAfterPrepare,
                -1,
                totalBodyCount,
                diagnosticMaxVelocityAbsRaw,
                diagnosticMaxAngularVelocityAbsRaw,
                diagnosticMaxDeltaPositionAbsRaw,
                prepareHandle);

            // ═══════════════════════════════════════════════════════════════
            //  #06-#08 IslandBatchSolverJob (IJobParallelFor, 统一 fused 路径)
            //  prepareHandle → storeHandle, 0 Complete。
            //  主线程无需读 GraphPtr/SolveData — 调度参数全部在 Prepare 前已知
            //  (awakeIslandCount, SolveDataArray 指针, SoA 指针, settings)。
            //  IslandBatchSolverJob.Execute(index) 运行时读 SolveDataArray[index],
            //  自动跳过 SimBodyCount==0 / GraphPtr==0 的 island。
            // ═══════════════════════════════════════════════════════════════
            JobHandle storeHandle = ScheduleAllIslandSolver(
                ref world, bodyStates, bodySims,
                islandStore.SolveDataArray,
                awakeIslandCount, totalBodyCount,
                ref settings,
                h, invH,
                contactSoftness, staticSoftness, jointSoftness,
                maxLinVel.RawValue, maxLinVelSq,
                maxAngVel.RawValue, maxAngVelSq,
                diagnosticMaxVelocityAbsRaw,
                diagnosticMaxAngularVelocityAbsRaw,
                diagnosticMaxDeltaPositionAbsRaw,
                bodyStateDiagnostics,
                afterPrepareDiagnosticHandle);

            // ═══════════════════════════════════════════════════════════════
            //  #09 ScatterFinalizeJob: SoA → ECS Chunks (IJobParallelFor)
            //  链式调度: storeHandle → scatterHandle。
            // ═══════════════════════════════════════════════════════════════
            int* archChunkBase;
            ScatterRotationDiagnosticBuffer* scatterRotationDiagnostics = null;
            JobHandle beforeScatterDiagnosticHandle = ScheduleBodyStateDiagnosticJob(
                bodyStates,
                bodySims,
                bodyStateDiagnostics,
                BodyStateDiagnosticRecorder.StageBeforeScatter,
                -1,
                totalBodyCount,
                diagnosticMaxVelocityAbsRaw,
                diagnosticMaxAngularVelocityAbsRaw,
                diagnosticMaxDeltaPositionAbsRaw,
                storeHandle);
            JobHandle scatterHandle = ScheduleScatterFinalizeJob(
                ref world, ref bodyStates, ref bodySims, totalBodyCount, beforeScatterDiagnosticHandle,
                scatterRotationDiagnostics,
                out archChunkBase);

            // 暂存 TempJob 指针: 调用方在 Complete② 后通过 ReleaseSolverTempData 释放
            world.SolverTempAwakeIslandIds = (long)awakeIds;
            world.SolverTempIslandToSimStart = (long)islandToSimStart;
            world.SolverTempArchChunkBase = (long)archChunkBase;
            world.SolverTempScatterRotationDiagnostics = 0;
            world.SolverTempBodyStateDiagnostics = (long)bodyStateDiagnostics;

            return scatterHandle;
        }

        /// <summary>
        /// Post-CCD 清零 IsSpeedCapped 标志。在 #10 CCD 完成后、#11 BVHRefit 前调用。
        /// <para>功能: 为下帧 IntegrateVelocities 重新判定做准备, 防止 stale 标志影响 CCD 决策。</para>
        /// <para>接收上游 dependency (ccdHandle), 返回清零 Job 句柄, 无内部 Complete。</para>
        /// </summary>
        /// <param name="world">物理世界引用</param>
        /// <param name="dependency">上游依赖句柄 (#10 CCD 完成)</param>
        /// <returns>ClearSpeedFlagsJob 完成句柄</returns>
        public static JobHandle ClearSpeedFlags(ref PhysicsWorld world, JobHandle dependency)
        {
            BodySimSoA bodySims = BodySimSoA.FromBlock(ref world.BodySimBlock);
            int totalBodyCount = world.SolverBodyCount;
            if (totalBodyCount <= 0) return dependency;

            var clearJob = new ClearSpeedFlagsJob
            {
                IsSpeedCapped = bodySims.IsSpeedCapped + 1,
            };
            return clearJob.Schedule(totalBodyCount, 128, dependency);
        }

        /// <summary>
        /// #04 Gather Phase 3 简化实现: 遍历 AwakeIslands body 链表, 将数据拷贝到 island-segmented SoA。
        /// <para>通过 BodyCold 的 island body 链表遍历每个 island 的 body,
        /// 使用 EntityStore 定位各 body 所在 Chunk, 读取 SoA 列数据写入密集 SoA。</para>
        /// <para>完整版将改为 ECS Chunk 并行遍历 + per-island atomic counter (GatherCopyJob)。</para>
        /// </summary>
        private static void GatherFromIslandBodyLists(
            ref PhysicsWorld world, ref IslandStore islandStore,
            Island* islands, int* awakeIds, int awakeIslandCount,
            int* islandToSimStart,
            ref BodyStateSoA bodyStates, ref BodySimSoA bodySims)
        {
            int* islandNexts = (int*)world.BodyCold.GetArrayRaw(BodyColdFields.IslandNext);
            EntityStore* entityStore = world.EntityStorePtr;
            Archetype* archetypes = world.ArchetypesPtr;

            for (int i = 0; i < awakeIslandCount; i++)
            {
                int islandId = awakeIds[i];
                int simStart = islandToSimStart[islandId];
                int localOffset = 0;

                int bodyEntityId = islands[islandId].HeadBody;
                while (bodyEntityId != -1)
                {
                    int simIndex = simStart + localOffset;

                    // EntityStore 定位: entityIndex → (Archetype, Chunk, Row)
                    EntityInfo* info = entityStore->GetInfoUnchecked(bodyEntityId);
                    Archetype* arch = &archetypes[info->ArchetypeIndex];
                    byte* chunkBuf = arch->GetChunk(info->ChunkIndex).Buffer;
                    int row = info->RowInChunk;

                    // 解析 SoA 列指针 (同 FatAABBComputeJob 模式)
                    int xfLocal = arch->GetComponentLocalIndex(world.GatherLookupCache.TransformBitIndex);
                    int xfField = arch->FieldStartIndices[xfLocal];
                    long* colPosX = (long*)(chunkBuf + arch->FieldOffsets[xfField + 0]);
                    long* colPosY = (long*)(chunkBuf + arch->FieldOffsets[xfField + 1]);
                    long* colRotC = (long*)(chunkBuf + arch->FieldOffsets[xfField + 2]);
                    long* colRotS = (long*)(chunkBuf + arch->FieldOffsets[xfField + 3]);

                    int motLocal = arch->GetComponentLocalIndex(world.GatherLookupCache.MotionBitIndex);
                    int motField = arch->FieldStartIndices[motLocal];
                    long* colLinVelX  = (long*)(chunkBuf + arch->FieldOffsets[motField + 0]);
                    long* colLinVelY  = (long*)(chunkBuf + arch->FieldOffsets[motField + 1]);
                    long* colAngVel   = (long*)(chunkBuf + arch->FieldOffsets[motField + 2]);
                    long* colGravity  = (long*)(chunkBuf + arch->FieldOffsets[motField + 3]);

                    int mpLocal = arch->GetComponentLocalIndex(world.GatherLookupCache.MassPropsBitIndex);
                    int mpField = arch->FieldStartIndices[mpLocal];
                    long* colInvMass  = (long*)(chunkBuf + arch->FieldOffsets[mpField + 0]);
                    long* colInvI     = (long*)(chunkBuf + arch->FieldOffsets[mpField + 1]);
                    long* colLinDamp  = (long*)(chunkBuf + arch->FieldOffsets[mpField + 2]);
                    long* colAngDamp  = (long*)(chunkBuf + arch->FieldOffsets[mpField + 3]);

                    int faLocal = arch->GetComponentLocalIndex(world.GatherLookupCache.ForceAccumBitIndex);
                    int faField = arch->FieldStartIndices[faLocal];
                    long* colForceX = (long*)(chunkBuf + arch->FieldOffsets[faField + 0]);
                    long* colForceY = (long*)(chunkBuf + arch->FieldOffsets[faField + 1]);
                    long* colTorque = (long*)(chunkBuf + arch->FieldOffsets[faField + 2]);

                    // PhysBodyState 是 AoS 32B 结构体, 使用 ComponentOffsets (非 FieldOffsets)
                    int bsLocal = arch->GetComponentLocalIndex(world.GatherLookupCache.BodyStateBitIndex);
                    PhysBodyState* bodyStateArr = (PhysBodyState*)(chunkBuf + arch->ComponentOffsets[bsLocal]);

                    // BodySimSoA 写入
                    bodySims.PosX[simIndex]         = colPosX[row];
                    bodySims.PosY[simIndex]         = colPosY[row];
                    bodySims.RotC[simIndex]         = colRotC[row];
                    bodySims.RotS[simIndex]         = colRotS[row];
                    bodySims.InvMass[simIndex]      = colInvMass[row];
                    bodySims.InvInertia[simIndex]   = colInvI[row];
                    bodySims.LinDamping[simIndex]   = colLinDamp[row];
                    bodySims.AngDamping[simIndex]   = colAngDamp[row];
                    bodySims.GravityScale[simIndex] = colGravity[row];
                    bodySims.ForceX[simIndex]       = colForceX[row];
                    bodySims.ForceY[simIndex]       = colForceY[row];
                    bodySims.Torque[simIndex]       = colTorque[row];
                    bodySims.Flags[simIndex]        = bodyStateArr[row].Flags;
                    bodySims.IsSpeedCapped[simIndex]= 0;
                    bodySims.SimToEntity[simIndex]  = bodyEntityId;

                    // BodyStateSoA 写入 (速度初始化 + delta 清零)
                    bodyStates.VelocityX[simIndex]       = colLinVelX[row];
                    bodyStates.VelocityY[simIndex]       = colLinVelY[row];
                    bodyStates.AngularVelocity[simIndex] = colAngVel[row];
                    bodyStates.DeltaPositionX[simIndex]  = 0;
                    bodyStates.DeltaPositionY[simIndex]  = 0;
                    bodyStates.DeltaRotationC[simIndex]  = FP.One.RawValue;
                    bodyStates.DeltaRotationS[simIndex]  = 0;

                    // EntityToSim 映射
                    world.EntityToSim[bodyEntityId] = simIndex;

                    localOffset++;
                    bodyEntityId = islandNexts[bodyEntityId];
                }
            }
        }

        static JobHandle ScheduleBodyStateDiagnosticJob(
            BodyStateSoA bodyStates,
            BodySimSoA bodySims,
            BodyStateDiagnosticBuffer* diagnostics,
            int stage,
            int subStep,
            int totalBodyCount,
            long maxVelocityAbsRaw,
            long maxAngularVelocityAbsRaw,
            long maxDeltaPositionAbsRaw,
            JobHandle dependency)
        {
            if (diagnostics == null || totalBodyCount <= 0)
                return dependency;

            var job = new BodyStateDiagnosticJob
            {
                BodyStates = bodyStates,
                BodySims = bodySims,
                Diagnostics = diagnostics,
                Stage = stage,
                SubStep = subStep,
                MaxVelocityAbsRaw = maxVelocityAbsRaw,
                MaxAngularVelocityAbsRaw = maxAngularVelocityAbsRaw,
                MaxDeltaPositionAbsRaw = maxDeltaPositionAbsRaw,
            };
            return job.Schedule(totalBodyCount, 128, dependency);
        }

        /// <summary>
        /// #09 Scatter: 调度 ScatterFinalizeJob 将 TGS 结果写回 ECS Chunks。
        /// <para>delta → Transform (质心换算) + 速度回写 + Force/Torque 清零。</para>
        /// <para>同时嵌入 ChunkRefitDirtyFlags 标记: 若 |deltaPos|² &gt; HalfMarginSq
        /// 则 Interlocked.Or 标记所在 Chunk, 供 #11 BVHRefit Phase R1 跳过静默 Chunk。</para>
        /// <para>dirty flag 使用 per-Archetype chunk 偏移表 (ArchChunkBase) 将 archetype-local
        /// ChunkIndex 转换为全局索引, 与 BVHRefit SchedulePhaseR1 的 GlobalChunkIndex 一致。</para>
        /// <para>文档: PhysicsSystemGroup.md §3 #09 + BVHRefitSystem.md §3.1</para>
        /// </summary>
        /// <param name="world">物理世界引用</param>
        /// <param name="bodyStates">求解器状态 SoA (含 DeltaPos/Vel)</param>
        /// <param name="bodySims">求解器 Body 描述 SoA (含 SimToEntity)</param>
        /// <param name="totalBodyCount">有效 body 数量 (不含 index 0 哨兵)</param>
        /// <param name="dependency">输入依赖句柄</param>
        /// <returns>Scatter Job 完成句柄</returns>
        /// <summary>
        /// 调度 ScatterFinalizeJob 并返回 (JobHandle, archChunkBase 指针)。
        /// <para>archChunkBase 使用 Allocator.TempJob 分配, 调用方必须在 Complete 后释放。</para>
        /// <para>不能使用 stackalloc: Job 在 worker 线程延迟执行, 栈帧已失效。</para>
        /// </summary>
        private static JobHandle ScheduleScatterFinalizeJob(
            ref PhysicsWorld world,
            ref BodyStateSoA bodyStates, ref BodySimSoA bodySims,
            int totalBodyCount,
            JobHandle dependency,
            ScatterRotationDiagnosticBuffer* scatterRotationDiagnostics,
            out int* outArchChunkBase)
        {
            int archCount = world.ArchetypeCount;
            int xfBitIndex = world.GatherLookupCache.TransformBitIndex;
            int* archChunkBase = (int*)UnsafeUtility.Malloc(
                sizeof(int) * archCount, 64, Allocator.TempJob);
            int globalOffset = 0;
            for (int ai = 0; ai < archCount; ai++)
            {
                Archetype* arch = &world.ArchetypesPtr[ai];
                bool participates = arch->Signature.Has(xfBitIndex) && arch->CompanionSlotCount > 0;
                archChunkBase[ai] = participates ? globalOffset : -1;
                if (participates)
                    globalOffset += arch->ChunkCount;
            }
            outArchChunkBase = archChunkBase;

            var job = new ScatterFinalizeJob
            {
                EntityStore = world.EntityStorePtr,
                Archetypes = world.ArchetypesPtr,
                TransformBitIndex = world.GatherLookupCache.TransformBitIndex,
                MotionBitIndex = world.GatherLookupCache.MotionBitIndex,
                ForceAccumBitIndex = world.GatherLookupCache.ForceAccumBitIndex,
                LocalCenterX = (long*)world.BodyCold.GetArrayRaw(BodyColdFields.LocalCenterX),
                LocalCenterY = (long*)world.BodyCold.GetArrayRaw(BodyColdFields.LocalCenterY),
                BodyStates = bodyStates,
                BodySims = bodySims,
                DirtyFlags = world.RefitDirtyFlags.Flags,
                HalfMarginSq = world.RefitDirtyFlags.HalfMarginSq,
                ArchChunkBase = archChunkBase,
                RotationDiagnostics = scatterRotationDiagnostics,
            };
            return job.Schedule(totalBodyCount, 64, dependency);
        }

        /// <summary>
        /// 调度统一 island fused solver (IslandBatchSolverJob)。返回 JobHandle, 不 Complete。
        /// <para>所有 awake island 统一走 fused path, batchSize = 1 (每 island 独立 worker)。</para>
        /// <para>链式依赖: prepareHandle → storeHandle, 消除 prepareHandle.Complete()。</para>
        /// </summary>
        /// <param name="world">物理世界</param>
        /// <param name="bodyStates">BodyStateSoA 视图</param>
        /// <param name="bodySims">BodySimSoA 视图</param>
        /// <param name="solveDataArray">solve data 数组</param>
        /// <param name="awakeIslandCount">awake island 数量</param>
        /// <param name="totalBodyCount">全局 body 总数</param>
        /// <param name="settings">物理设置</param>
        /// <param name="h">子步时间</param>
        /// <param name="invH">子步逆时间</param>
        /// <param name="contactSoftness">dynamic-dynamic softness</param>
        /// <param name="staticSoftness">dynamic-static softness</param>
        /// <param name="jointSoftness">joint softness</param>
        /// <param name="maxLinVel">最大线速度</param>
        /// <param name="maxLinVelSq">最大线速度平方</param>
        /// <param name="maxAngVel">最大角速度</param>
        /// <param name="maxAngVelSq">最大角速度平方</param>
        /// <param name="dependency">输入依赖 (prepareHandle)</param>
        /// <returns>Job 完成句柄 (不含 Complete)</returns>
        private static unsafe JobHandle ScheduleAllIslandSolver(
            ref PhysicsWorld world,
            BodyStateSoA bodyStates,
            BodySimSoA bodySims,
            IslandSolveData* solveDataArray,
            int awakeIslandCount,
            int totalBodyCount,
            ref PhysicsSettings settings,
            FP h, FP invH,
            Softness contactSoftness, Softness staticSoftness, Softness jointSoftness,
            long maxLinVel, long maxLinVelSq,
            long maxAngVel, long maxAngVelSq,
            long diagnosticMaxVelocityAbsRaw,
            long diagnosticMaxAngularVelocityAbsRaw,
            long diagnosticMaxDeltaPositionAbsRaw,
            BodyStateDiagnosticBuffer* bodyStateDiagnostics,
            JobHandle dependency)
        {
            if (awakeIslandCount == 0) return dependency;

            var job = new IslandBatchSolverJob
            {
                AwakeIslandCount = awakeIslandCount,
                SolveDataArray = solveDataArray,
                BodyStates = bodyStates,
                BodySims = bodySims,
                EntityToSim = world.EntityToSim,
                Contacts = (ContactStore*)UnsafeUtility.AddressOf(ref world.ContactStore),
                BodyCold = (SideStoreBlock*)UnsafeUtility.AddressOf(ref world.BodyCold),
                EntityStore = world.EntityStorePtr,
                Archetypes = world.ArchetypesPtr,
                TransformBitIndex = world.GatherLookupCache.TransformBitIndex,
                EnableStageBSimd = JointSolveSIMD.EnableStageBSimd,
                JointStore = (JointStore*)UnsafeUtility.AddressOf(ref world.JointStore),
                BodyMassRevisions = world.BodyMassRevisions,
                BodyMassRevisionCapacity = world.MaxEntityCapacity,
                SubStepCount = settings.SubStepCount,
                EnableWarmStarting = settings.EnableWarmStarting,
                HRaw = h.RawValue,
                InvHRaw = invH.RawValue,
                GravityRawX = settings.Gravity.X.RawValue,
                GravityRawY = settings.Gravity.Y.RawValue,
                MaxLinVelRaw = maxLinVel,
                MaxLinVelSqRaw = maxLinVelSq,
                MaxAngVelRaw = maxAngVel,
                MaxAngVelSqRaw = maxAngVelSq,
                DiagnosticMaxVelocityAbsRaw = diagnosticMaxVelocityAbsRaw,
                DiagnosticMaxAngularVelocityAbsRaw = diagnosticMaxAngularVelocityAbsRaw,
                DiagnosticMaxDeltaPositionAbsRaw = diagnosticMaxDeltaPositionAbsRaw,
                StateDiagnostics = bodyStateDiagnostics,
                ContactSoftness = contactSoftness,
                StaticSoftness = staticSoftness,
                JointSoftness = jointSoftness,
                PushOutVelocityRaw = settings.ContactPushOutVelocity.RawValue,
                RestitutionThresholdRaw = settings.RestitutionThreshold.RawValue,
                TotalBodyCount = totalBodyCount,
            };

            return job.Schedule(awakeIslandCount, 1, dependency);
        }
    }

    // ═══════════════════════════════════════════════════════════════════════════
    //  ScatterFinalizeJob — #09 FinalizePositions (IJobParallelFor)
    //  计划: impl-systems — PhysicsSystemGroup.md §3 #09
    //  文档: Docs/Modules/Infrastructure/PhysicsSystemGroup.md §4 调度模式汇总表
    //  功能: SoA (BodyStateSoA/BodySimSoA) → ECS Chunks
    //        delta→Transform (质心换算) + 速度回写 + Force 清零
    //        + ChunkRefitDirtyFlags 标记 (BVHRefitSystem.md §3.1)
    // ═══════════════════════════════════════════════════════════════════════════

    /// <summary>
    /// #09 FinalizePositions Scatter Job。将 TGS 求解结果从 SoA 写回 ECS Chunks。
    /// <para>IJobParallelFor 范围 [0, totalBodyCount), 映射到 simIndex [1, totalBodyCount]。</para>
    /// <para>每个 body:</para>
    /// <para>  ① delta → 新质心 → 质心→原点换算 → PhysTransform 写回</para>
    /// <para>  ② 速度写回 PhysMotion (GravityScale 不变)</para>
    /// <para>  ③ PhysForceAccum 清零</para>
    /// <para>  ④ ChunkRefitDirtyFlags: 若 |deltaPos|² &gt; HalfMarginSq,
    ///         Interlocked.Or 标记 Chunk dirty (BVHRefitSystem.md §3.1, ~5 cycle/body ALU 填充)</para>
    /// <para>线程安全: 不同 simIndex 写不同 entity 的 Chunk Row (不重叠);
    ///   DirtyFlags 用 Interlocked.Or (同 Chunk 多 body 可并发标记)。</para>
    /// </summary>
    [BurstCompile]
    public unsafe struct ScatterFinalizeJob : IJobParallelFor
    {
        /// <summary>EntityStore 指针 (定位 entity → Archetype/Chunk/Row)</summary>
        [NativeDisableUnsafePtrRestriction] public EntityStore* EntityStore;

        /// <summary>Archetype 数组指针</summary>
        [NativeDisableUnsafePtrRestriction] public Archetype* Archetypes;

        public int TransformBitIndex;
        public int MotionBitIndex;
        public int ForceAccumBitIndex;

        /// <summary>BodyCold LocalCenterX SoA (per-entity, Q31.32)</summary>
        [ReadOnly] [NativeDisableUnsafePtrRestriction] public long* LocalCenterX;

        /// <summary>BodyCold LocalCenterY SoA (per-entity, Q31.32)</summary>
        [ReadOnly] [NativeDisableUnsafePtrRestriction] public long* LocalCenterY;

        /// <summary>求解器状态 SoA (DeltaPos, Velocity 等)</summary>
        [ReadOnly] public BodyStateSoA BodyStates;

        /// <summary>求解器 Body 描述 SoA (PosX/Y, RotC/S, SimToEntity 等)</summary>
        public BodySimSoA BodySims;

        /// <summary>per-Chunk dirty 标记数组 (Interlocked.Or 写入, 全局索引)</summary>
        [NativeDisableUnsafePtrRestriction] public int* DirtyFlags;

        /// <summary>阈值: (FatMargin/2)² (Q31.32 RawValue), 超过则标记 Chunk dirty</summary>
        public long HalfMarginSq;

        /// <summary>
        /// per-Archetype chunk 偏移表 [ArchetypeCount]。
        /// <para>ArchChunkBase[ai] = archetype ai 的首个 chunk 在 DirtyFlags 中的全局起始偏移;
        /// -1 表示该 archetype 无 CompanionSlot (无 shape), 不参与 dirty flag 方案。</para>
        /// <para>全局索引 = ArchChunkBase[archetypeIndex] + chunkIndex (仅 baseOff &gt;= 0 时有效)。</para>
        /// <para>与 BVHRefitSystem.SchedulePhaseR1 的 GlobalChunkIndex 枚举一致。</para>
        /// </summary>
        [ReadOnly] [NativeDisableUnsafePtrRestriction] public int* ArchChunkBase;

        [NativeDisableUnsafePtrRestriction] public ScatterRotationDiagnosticBuffer* RotationDiagnostics;

        /// <summary>
        /// 处理单个 body 的 Scatter: SoA delta → ECS Transform/Velocity + Force 清零 + dirty 标记。
        /// <para>index 范围 [0, totalBodyCount), 映射到 simIndex = index + 1 (跳过 index 0 哨兵)。</para>
        /// </summary>
        public void Execute(int index)
        {
            int simIndex = index + 1;
            int entityIndex = BodySims.SimToEntity[simIndex];
            if (entityIndex < 0) return;

            EntityInfo* info = EntityStore->GetInfoUnchecked(entityIndex);
            Archetype* arch = &Archetypes[info->ArchetypeIndex];
            byte* chunkBuf = arch->GetChunk(info->ChunkIndex).Buffer;
            int row = info->RowInChunk;

            long dx = BodyStates.DeltaPositionX[simIndex];
            long dy = BodyStates.DeltaPositionY[simIndex];

            FP cx = FP.FromRaw(BodySims.PosX[simIndex]) + FP.FromRaw(dx);
            FP cy = FP.FromRaw(BodySims.PosY[simIndex]) + FP.FromRaw(dy);

            FP oldC = FP.FromRaw(BodySims.RotC[simIndex]);
            FP oldS = FP.FromRaw(BodySims.RotS[simIndex]);
            FP dC = FP.FromRaw(BodyStates.DeltaRotationC[simIndex]);
            FP dS = FP.FromRaw(BodyStates.DeltaRotationS[simIndex]);

            FP newC = dC * oldC - dS * oldS;
            FP newS = dS * oldC + dC * oldS;
            FP composedC = newC;
            FP composedS = newS;
            Rot newRot = FMath.NormalizeRot(new Rot(newC, newS));
            newC = newRot.C;
            newS = newRot.S;

            if (RotationDiagnostics != null)
            {
                int rotationReasonFlags = 0;
                FP oldLenSq;
                FP deltaLenSq;
                FP composedLenSq;
                FP finalLenSq;
                if (IsScatterRotationSuspicious(oldC, oldS, out oldLenSq))
                    rotationReasonFlags |= ScatterRotationDiagnostics.ReasonOld;
                if (IsScatterRotationSuspicious(dC, dS, out deltaLenSq))
                    rotationReasonFlags |= ScatterRotationDiagnostics.ReasonDelta;
                if (IsScatterRotationSuspicious(composedC, composedS, out composedLenSq))
                    rotationReasonFlags |= ScatterRotationDiagnostics.ReasonComposed;
                if (IsScatterRotationSuspicious(newC, newS, out finalLenSq))
                    rotationReasonFlags |= ScatterRotationDiagnostics.ReasonFinal;

                if (rotationReasonFlags != 0)
                {
                    RecordScatterRotationDiagnostic(
                        rotationReasonFlags,
                        entityIndex,
                        simIndex,
                        info->ArchetypeIndex,
                        info->ChunkIndex,
                        row,
                        oldC.RawValue,
                        oldS.RawValue,
                        oldLenSq.RawValue,
                        dC.RawValue,
                        dS.RawValue,
                        deltaLenSq.RawValue,
                        composedC.RawValue,
                        composedS.RawValue,
                        composedLenSq.RawValue,
                        newC.RawValue,
                        newS.RawValue,
                        finalLenSq.RawValue,
                        cx.RawValue,
                        cy.RawValue,
                        dx,
                        dy,
                        BodyStates.AngularVelocity[simIndex]);
                }
            }

            FP lcx = FP.FromRaw(LocalCenterX[entityIndex]);
            FP lcy = FP.FromRaw(LocalCenterY[entityIndex]);
            FP rotLcX = newC * lcx - newS * lcy;
            FP rotLcY = newS * lcx + newC * lcy;
            FP posX = cx - rotLcX;
            FP posY = cy - rotLcY;

            // PhysTransform SoA 写回
            int xfLocal = arch->GetComponentLocalIndex(TransformBitIndex);
            int xfField = arch->FieldStartIndices[xfLocal];
            long* dstPosX = (long*)(chunkBuf + arch->FieldOffsets[xfField + 0]);
            long* dstPosY = (long*)(chunkBuf + arch->FieldOffsets[xfField + 1]);
            long* dstRotC = (long*)(chunkBuf + arch->FieldOffsets[xfField + 2]);
            long* dstRotS = (long*)(chunkBuf + arch->FieldOffsets[xfField + 3]);
            dstPosX[row] = posX.RawValue;
            dstPosY[row] = posY.RawValue;
            dstRotC[row] = newC.RawValue;
            dstRotS[row] = newS.RawValue;

            // PhysMotion SoA 写回 (速度; GravityScale 不变)
            int motLocal = arch->GetComponentLocalIndex(MotionBitIndex);
            int motField = arch->FieldStartIndices[motLocal];
            long* dstLinVelX = (long*)(chunkBuf + arch->FieldOffsets[motField + 0]);
            long* dstLinVelY = (long*)(chunkBuf + arch->FieldOffsets[motField + 1]);
            long* dstAngVel  = (long*)(chunkBuf + arch->FieldOffsets[motField + 2]);
            dstLinVelX[row] = BodyStates.VelocityX[simIndex];
            dstLinVelY[row] = BodyStates.VelocityY[simIndex];
            dstAngVel[row]  = BodyStates.AngularVelocity[simIndex];

            // PhysForceAccum SoA 清零
            int faLocal = arch->GetComponentLocalIndex(ForceAccumBitIndex);
            int faField = arch->FieldStartIndices[faLocal];
            long* dstForceX = (long*)(chunkBuf + arch->FieldOffsets[faField + 0]);
            long* dstForceY = (long*)(chunkBuf + arch->FieldOffsets[faField + 1]);
            long* dstTorque = (long*)(chunkBuf + arch->FieldOffsets[faField + 2]);
            dstForceX[row] = 0;
            dstForceY[row] = 0;
            dstTorque[row] = 0;

            // ── ChunkRefitDirtyFlags 标记 (BVHRefitSystem.md §3.1) ──
            // DeltaPos 已在寄存器中, displacementSq 计算 ~5 cycle ALU 填充。
            // Q31.32 × Q31.32 → Q31.32 (Burst 生成 smull+shift, 无溢出)。
            // 超过 halfMarginSq → 该 Chunk 需要 #11 BVHRefit Phase R1 扫描。
            FP fpDx = FP.FromRaw(dx);
            FP fpDy = FP.FromRaw(dy);
            long displacementSq = (fpDx * fpDx + fpDy * fpDy).RawValue;

            if (displacementSq > HalfMarginSq)
            {
                int baseOff = ArchChunkBase[info->ArchetypeIndex];
                // baseOff == -1 表示该 archetype 无 CompanionSlot (无 shape),
                // 不参与 BVH dirty flag 方案, 跳过标记
                if (baseOff >= 0)
                {
                    int globalChunkIdx = baseOff + info->ChunkIndex;
                    int oldValue;
                    int newValue;
                    do
                    {
                        oldValue = DirtyFlags[globalChunkIdx];
                        newValue = oldValue | 1;
                    }
                    while (Interlocked.CompareExchange(ref DirtyFlags[globalChunkIdx], newValue, oldValue) != oldValue);
                }
            }
        }

        static bool IsScatterRotationSuspicious(FP c, FP s, out FP lenSq)
        {
            lenSq = c * c + s * s;
            FP diff = lenSq > FP.One ? lenSq - FP.One : FP.One - lenSq;
            return diff > FP.EN2;
        }

        void RecordScatterRotationDiagnostic(
            int reasonFlags,
            int entityIndex,
            int simIndex,
            int archetypeIndex,
            int chunkIndex,
            int row,
            long oldRotC,
            long oldRotS,
            long oldLenSq,
            long deltaRotC,
            long deltaRotS,
            long deltaLenSq,
            long composedRotC,
            long composedRotS,
            long composedLenSq,
            long finalRotC,
            long finalRotS,
            long finalLenSq,
            long posX,
            long posY,
            long deltaPosX,
            long deltaPosY,
            long angularVelocity)
        {
            if (RotationDiagnostics == null)
                return;

            int index = Interlocked.Increment(ref RotationDiagnostics->Count) - 1;
            if (index >= RotationDiagnostics->Capacity)
            {
                Interlocked.Increment(ref RotationDiagnostics->Dropped);
                return;
            }

            RotationDiagnostics->Records[index] = new ScatterRotationDiagnosticRecord
            {
                ReasonFlags = reasonFlags,
                EntityIndex = entityIndex,
                SimIndex = simIndex,
                ArchetypeIndex = archetypeIndex,
                ChunkIndex = chunkIndex,
                Row = row,
                OldRotC = oldRotC,
                OldRotS = oldRotS,
                OldLenSq = oldLenSq,
                DeltaRotC = deltaRotC,
                DeltaRotS = deltaRotS,
                DeltaLenSq = deltaLenSq,
                ComposedRotC = composedRotC,
                ComposedRotS = composedRotS,
                ComposedLenSq = composedLenSq,
                FinalRotC = finalRotC,
                FinalRotS = finalRotS,
                FinalLenSq = finalLenSq,
                PosX = posX,
                PosY = posY,
                DeltaPosX = deltaPosX,
                DeltaPosY = deltaPosY,
                AngularVelocity = angularVelocity
            };
        }
    }

    /// <summary>
    /// BroadPhase 调度器。负责 Pre-A → Phase A → Post-A → Phase B 全链路。
    /// <para>Pre-A (FatAABBComputeJob) 依赖 ECS Chunk API, 当前占位。</para>
    /// <para>Phase A/Post-A/Phase B 已完整实现, 由 PerCellRequestBuffers 驱动。</para>
    /// </summary>
    /// <summary>
    /// #01 BroadPhase 全链路调度器。
    /// <para>计划归属: impl-broadphase + impl-systems</para>
    /// <para>计划文件: .cursor/plans/ecs_physics_full_v1_3c2cbe30.plan.md</para>
    /// <para>对应文档: Docs/Modules/Infrastructure/PhysicsSystemGroup.md §2-§3 (Complete()⓪)</para>
    /// <para>调度链 (对齐计划文档 PhysicsSystemGroup.md §3):
    ///   Pre-A (per-slot FatAABBComputeJob 链式)
    ///   → Phase A (CellBVHUpdateJob, 全 Cell 调度, 非 Dirty early-exit + Pre-A 溢出 skip)
    ///   → Post-A (CellTrackerFinalizeJob, Capacity 范围调度, SafeCount 外 early-exit)
    ///   → Phase B (PairFindingJob, 全 Cell 调度, MovedList 空 early-exit)
    ///   → Complete()⓪ (全链路唯一同步点: 正确性屏障)
    ///   → [Pre-A 溢出重试: GlobalOverflowFlag → Resize → 重跑全链 → Complete()⓪]
    ///   → [Phase B 溢出重试: CellNarrowBuffer.OverflowFlag → Resize → 重跑 PairFinding → Complete]
    /// </para>
    /// <para>同步点: 仅 Complete()⓪ (Phase B 末尾正确性屏障)。
    /// Pre-A → Phase A → Post-A → Phase B 之间 0 Complete, 纯 JobHandle 链式。
    /// Phase A/B 使用全 Cell 范围调度 + Job 内 early-exit, 消除 DirtyCellCollector 同步点。</para>
    /// </summary>
    public static unsafe class BroadPhaseSystem
    {
        /// <summary>Pre-A 请求缓冲溢出重试最大次数 (翻倍扩容, 8 次 = 256× 初始容量)。</summary>
        const int MaxPreARetries = 8;

        static readonly bool EnablePreADiagnostics = false;
        const int PreADiagnosticCapacity = 8192;

        /// <summary>
        /// 执行 BroadPhase 全链路 (对齐 PhysicsSystemGroup.md §3 单链式调度)。
        /// <para>功能: 帧重置 → Pre-A → Phase A → Post-A → Phase B → Complete()⓪ → 溢出处理。</para>
        /// <para>调度链: 完整的 Pre-A → Phase A → Post-A → Phase B 通过 JobHandle 纯链式连接,
        /// 全链路只有末尾 Complete()⓪ 一个同步点。Phase A/B 使用全 Cell 范围调度 + Job 内 early-exit,
        /// 消除了 DirtyCellCollector 及其 Complete() 同步点。</para>
        /// <para>Pre-A 溢出处理: GlobalOverflowFlag 由 Pre-A atomic 设置, Phase A 检测到后 skip-all,
        /// Complete()⓪ 后主线程检查并 Resize+Retry 全链。</para>
        /// <para>Phase B 溢出处理: CellNarrowBuffer.OverflowFlag → Resize → 仅重跑 PairFindingJob。</para>
        /// </summary>
        public static void Execute(ref PhysicsWorld world)
        {
            int cellCount = world.BroadPhase.CellCount;
            if (cellCount == 0) return;

            // ─── 帧重置: 清空上帧瞬态数据 ───
            world.RequestBuffers.ResetAll();
            world.MovedLists.ResetAll();
            world.ChangedShapes.Reset();
            world.NarrowPhaseBuffers.ResetAll();
            world.BroadPhasePairs.ResetOverflowFlags();

            // ═══════════════════════════════════════════════════════════════
            //  单链式调度: Pre-A → Phase A → Post-A → Phase B → Complete()⓪
            //  全链路只有末尾 Complete()⓪ 一个同步点。
            //  Phase A/B 使用 cellCount 范围调度 + Job 内 early-exit (非 Dirty Cell 跳过)。
            //  Pre-A 溢出: GlobalOverflowFlag 由 atomic 设置, Phase A 检测后 skip,
            //  Complete()⓪ 后检查 → Resize + 重跑全链。
            // ═══════════════════════════════════════════════════════════════
            ScheduleAndComplete(ref world, cellCount, forceUpdateAll: false);

            // ─── Pre-A 溢出重试: 检查 GlobalOverflowFlag → Resize → 重跑全链 ───
            HandlePreAOverflow(ref world, cellCount);

            // ─── Phase B 溢出重试: 检查 CellNarrowBuffer.OverflowFlag → Resize → 重跑 Phase B ───
            HandlePhaseBOverflowRetry(ref world, cellCount);
        }

        /// <summary>
        /// BroadPhase 单链式调度 + Complete: Pre-A → Phase A → Post-A → Phase B → Complete()⓪。
        /// <para>功能: 调度完整的 BroadPhase Job 链, 末尾 Complete 后所有 Job 结果可读。</para>
        /// <para>Pre-A: per-CompanionSlot FatAABBComputeJob 链式 (slot0 → slot1 → ...)。
        /// entries 数组 per-slot 分配 Allocator.TempJob, Complete 后统一释放。</para>
        /// <para>Phase A: CellBVHUpdateJob(cellCount, 1, preAHandle) — 全 Cell, 非 Dirty 跳过。
        /// Pre-A 溢出时 Phase A 检测 GlobalOverflowFlag → skip all。</para>
        /// <para>Post-A: CellTrackerFinalizeJob — 按 ChangedShapes.Count 调度 (计划文档允许
        /// Post-A 在 Phase A 链式后以 Count=0 时 NOP, 但 Count 在 Pre-A 原子写入,
        /// Phase A 依赖 Pre-A 完成, 此处使用上限 Capacity 代替精确 Count 以避免同步,
        /// Job 内 changedCount 为 0 的 entry 跳过)。</para>
        /// <para>Phase B: PairFindingJob(cellCount, 1, postAHandle) — 全 Cell, MovedList 空跳过。</para>
        /// <para>entries 释放: Complete 后统一释放 Allocator.TempJob 分配的 PreAChunkEntry 数组。</para>
        /// </summary>
        /// <param name="world">PhysicsWorld 引用</param>
        /// <param name="cellCount">Grid Cell 总数</param>
        /// <param name="forceUpdateAll">true = overflow retry: FatAABBComputeJob 跳过 Containment,
        /// 所有 active shape 强制 needsUpdate, 避免因上轮已写回 FatAABB 导致 retry 时 Containment
        /// 恒为 true 而跳过 BVH 请求发射</param>
        static void ScheduleAndComplete(ref PhysicsWorld world, int cellCount, bool forceUpdateAll)
        {
            int archCount = world.ArchetypeCount;

            int xfBitIndex = world.GatherLookupCache.TransformBitIndex;

            ref var settings = ref world.Settings;
            int fatMarginQ16 = (int)(settings.FatAABBMargin.RawValue >> 16);
            int cellSizeInvQ16 = world.BroadPhase.CellSizeInv_Q16;

            // 记录各 slot 的 entries 指针用于 Complete 后释放
            PreAChunkEntry** slotEntries = stackalloc PreAChunkEntry*[4];
            for (int i = 0; i < 4; i++) slotEntries[i] = null;

            PreADiagnosticBuffer* diagnostics = null;
            if (EnablePreADiagnostics)
            {
                diagnostics = (PreADiagnosticBuffer*)UnsafeUtility.Malloc(
                    sizeof(PreADiagnosticBuffer), 64, Allocator.TempJob);
                diagnostics->Records = (PreADiagnosticRecord*)UnsafeUtility.Malloc(
                    sizeof(PreADiagnosticRecord) * PreADiagnosticCapacity, 64, Allocator.TempJob);
                diagnostics->Count = 0;
                diagnostics->Capacity = PreADiagnosticCapacity;
                diagnostics->Dropped = 0;
            }

            PhysicsJobCompletionTraceBuffer* completionTrace = settings.EnableJobCompletionLogging
                ? PhysicsJobCompletionTrace.Allocate(cellCount, world.StepFrameIndex)
                : null;

            // ═══ Pre-A: per-slot FatAABBComputeJob 链式 ═══
            JobHandle preAHandle = default;

            if (archCount > 0)
            {
                for (int slot = 0; slot < 4; slot++)
                {
                    int entryCount = 0;
                    for (int ai = 0; ai < archCount; ai++)
                    {
                        Archetype* arch = &world.ArchetypesPtr[ai];
                        if (!arch->Signature.Has(xfBitIndex)) continue;
                        if (arch->CompanionSlotCount <= slot) continue;
                        if (((arch->CompanionSlotMask >> slot) & 1u) == 0) continue;
                        entryCount += arch->ChunkCount;
                    }

                    if (entryCount == 0) continue;

                    var entries = (PreAChunkEntry*)UnsafeUtility.Malloc(
                        sizeof(PreAChunkEntry) * entryCount, 64, Allocator.TempJob);
                    slotEntries[slot] = entries;

                    int idx = 0;
                    for (int ai = 0; ai < archCount; ai++)
                    {
                        Archetype* arch = &world.ArchetypesPtr[ai];
                        if (!arch->Signature.Has(xfBitIndex)) continue;
                        if (arch->CompanionSlotCount <= slot) continue;
                        if (((arch->CompanionSlotMask >> slot) & 1u) == 0) continue;

                        int chunkCount = arch->ChunkCount;
                        for (int ci = 0; ci < chunkCount; ci++)
                        {
                            var chunk = arch->GetChunk(ci);
                            int hwm = arch->SlotAllocator.GetHighWaterMark(ci);
                            entries[idx++] = new PreAChunkEntry
                            {
                                ChunkBuffer = chunk.Buffer,
                                Arch = arch,
                                HighWaterMark = hwm,
                                ChunkIndex = ci,
                            };
                        }
                    }

                    var job = new FatAABBComputeJob
                    {
                        ChunkEntries = entries,
                        Lookup = (GatherLookup*)UnsafeUtility.AddressOf(ref world.GatherLookupCache),
                        SlotIndex = slot,
                        CellTracker = (CellTrackerStore*)UnsafeUtility.AddressOf(ref world.CellTracker),
                        RequestBuffers = (PerCellRequestBuffers*)UnsafeUtility.AddressOf(ref world.RequestBuffers),
                        ChangedShapes = (ChangedShapeBuffer*)UnsafeUtility.AddressOf(ref world.ChangedShapes),
                        Diagnostics = diagnostics,
                        GridWidth = settings.GridW,
                        GridHeight = settings.GridH,
                        CellSizeInv_Q16 = cellSizeInvQ16,
                        FatMargin_Q16 = fatMarginQ16,
                        ForceUpdateAll = forceUpdateAll ? 1 : 0,
                    };
                    preAHandle = job.Schedule(idx, 1, preAHandle);
                }
            }

            // ═══ Phase A: CellBVHUpdateJob (全 Cell 调度, 非 Dirty 跳过 + Pre-A 溢出 skip) ═══
            var phaseAJob = new CellBVHUpdateJob
            {
                DynamicTrees = world.BroadPhase.DynamicTrees,
                StaticTrees = world.BroadPhase.StaticTrees,
                RequestBuffers = (PerCellRequestBuffers*)UnsafeUtility.AddressOf(ref world.RequestBuffers),
                CellTracker = (CellTrackerStore*)UnsafeUtility.AddressOf(ref world.CellTracker),
                MovedLists = world.MovedLists.Lists,
            };
            JobHandle phaseAHandle = phaseAJob.Schedule(cellCount, 1, preAHandle);

            // ═══ Post-A: CellTrackerFinalizeJob ═══
            // ChangedShapes.Capacity 用作调度范围上限 (精确 Count 只有 Pre-A Complete 后才可读,
            // 但链式调度中 Pre-A 尚未 Complete; Capacity 是安全上限, Job 内按 SafeCount 遍历)
            JobHandle postAHandle = phaseAHandle;
            int changedCapacity = world.ChangedShapes.Capacity;
            if (changedCapacity > 0)
            {
                var postAJob = new CellTrackerFinalizeJob
                {
                    ChangedShapes = (ChangedShapeBuffer*)UnsafeUtility.AddressOf(ref world.ChangedShapes),
                    CellTracker = (CellTrackerStore*)UnsafeUtility.AddressOf(ref world.CellTracker),
                    RequestBuffers = (PerCellRequestBuffers*)UnsafeUtility.AddressOf(ref world.RequestBuffers),
                };
                postAHandle = postAJob.Schedule(changedCapacity, 1, phaseAHandle);
            }

            world.BroadPhasePairs.ResetOverflowFlags();

            // ═══ Phase B: PairFindingJob (全 Cell 调度, MovedList 空跳过) ═══
            var phaseBJob = new PairFindingJob
            {
                DynamicTrees = world.BroadPhase.DynamicTrees,
                StaticTrees = world.BroadPhase.StaticTrees,
                MovedLists = world.MovedLists.Lists,
                CellBuffers = world.NarrowPhaseBuffers.CellBuffers,
                PairCache = (BroadPhasePairCache*)UnsafeUtility.AddressOf(ref world.BroadPhasePairs),
                EntityStore = world.EntityStorePtr,
                Archetypes = world.ArchetypesPtr,
                Lookup = (GatherLookup*)UnsafeUtility.AddressOf(ref world.GatherLookupCache),
                BodyColdNoCollideIds = (int4*)world.BodyCold.GetArrayRaw(BodyColdFields.NoCollideBodyIds),
                MaxShapesPerCell = world.NarrowPhaseBuffers.MaxShapesPerCell,
                MaxPairsPerCell = world.NarrowPhaseBuffers.MaxPairsPerCell,
                GridWidth = world.BroadPhase.GridW,
                GridHeight = world.BroadPhase.GridH,
                CellSizeInv_Q16 = world.BroadPhase.CellSizeInv_Q16,
                CompletionTrace = completionTrace,
            };
            JobHandle phaseBHandle = phaseBJob.Schedule(cellCount, 1, postAHandle);

            // ── BroadPhase 正确性屏障 Complete()⓪ ──
            // 全链路唯一同步点: Pre-A + Phase A + Post-A + Phase B 全部完成
            phaseBHandle.Complete();

            if (completionTrace != null)
            {
                PhysicsJobCompletionTrace.Dump(completionTrace, "BroadPhase.PairFinding");
                PhysicsJobCompletionTrace.Free(completionTrace);
            }

            if (EnablePreADiagnostics)
                DumpPreADiagnostics(diagnostics, forceUpdateAll);

            // 释放所有 slot 的 entries (TempJob Complete 后可安全释放)
            for (int i = 0; i < 4; i++)
            {
                if (slotEntries[i] != null)
                    UnsafeUtility.Free(slotEntries[i], Allocator.TempJob);
            }

            if (diagnostics != null)
            {
                UnsafeUtility.Free(diagnostics->Records, Allocator.TempJob);
                UnsafeUtility.Free(diagnostics, Allocator.TempJob);
            }
        }

        static void DumpPreADiagnostics(PreADiagnosticBuffer* diagnostics, bool forceUpdateAll)
        {
            const int MaxLogRecords = 8;

            if (diagnostics == null)
                return;

            int safeCount = diagnostics->Count < diagnostics->Capacity
                ? diagnostics->Count
                : diagnostics->Capacity;

            UnityEngine.Debug.LogWarning(
                $"[BroadPhase][Pre-A Diagnostic] forceUpdateAll={forceUpdateAll}, " +
                $"records={safeCount}, total={diagnostics->Count}, " +
                $"dropped={diagnostics->Dropped}, capacity={diagnostics->Capacity}");

            if (safeCount <= 0)
                return;

            int logCount = safeCount < MaxLogRecords ? safeCount : MaxLogRecords;
            for (int i = 0; i < logCount; i++)
            {
                PreADiagnosticRecord r = diagnostics->Records[i];
                UnityEngine.Debug.LogWarning(
                    $"[BroadPhase][Pre-A Diagnostic #{i}] reason={PreADiagnosticReasonName(r.Reason)}, " +
                    $"packedShapeId={r.PackedShapeId}, entity={r.EntityIndex}, slot={r.SlotIndex}, " +
                    $"row={r.Row}, chunk={r.ChunkIndex}, cellTrackerId={r.CellTrackerId}, treeType={r.TreeType}, " +
                    $"newCellCount={r.NewCellCount}, oldCellCount={r.OldCellCount}, " +
                    $"cellRange=({r.NewMinCX}..{r.NewMaxCX}, {r.NewMinCY}..{r.NewMaxCY}), " +
                    $"posRaw=({r.PosXRaw}, {r.PosYRaw}), pos=({FPToDouble(r.PosXRaw):F6}, {FPToDouble(r.PosYRaw):F6}), " +
                    $"posQ16=({FormatQ16(r.PosXQ16)}, {FormatQ16(r.PosYQ16)}), " +
                    $"rotRaw=(c:{r.RotCRaw}, s:{r.RotSRaw}), rot=(c:{FPToDouble(r.RotCRaw):F6}, s:{FPToDouble(r.RotSRaw):F6}), " +
                    $"rotQ16=(c:{FormatQ16(r.RotCQ16)}, s:{FormatQ16(r.RotSQ16)}), " +
                    $"localAABB=[{FormatQ16(r.LocalMinX)}, {FormatQ16(r.LocalMinY)} -> {FormatQ16(r.LocalMaxX)}, {FormatQ16(r.LocalMaxY)}], " +
                    $"worldAABB=[{FormatQ16(r.WorldMinX)}, {FormatQ16(r.WorldMinY)} -> {FormatQ16(r.WorldMaxX)}, {FormatQ16(r.WorldMaxY)}], " +
                    $"fatAABB=[{FormatQ16(r.FatMinX)}, {FormatQ16(r.FatMinY)} -> {FormatQ16(r.FatMaxX)}, {FormatQ16(r.FatMaxY)}]");
            }

            if (safeCount > logCount)
                UnityEngine.Debug.LogWarning(
                    $"[BroadPhase][Pre-A Diagnostic] omitted={safeCount - logCount} records in this dump to avoid log flooding.");
        }

        static string PreADiagnosticReasonName(int reason)
        {
            switch ((PreADiagnosticReason)reason)
            {
                case PreADiagnosticReason.InvalidCellTracker:
                    return "InvalidCellTracker";
                case PreADiagnosticReason.NewCellSpanExceeded:
                    return "NewCellSpanExceeded";
                case PreADiagnosticReason.OldCellSpanInvalid:
                    return "OldCellSpanInvalid";
                case PreADiagnosticReason.ChangedShapesOverflow:
                    return "ChangedShapesOverflow";
                case PreADiagnosticReason.MoveRequestOverflow:
                    return "MoveRequestOverflow";
                case PreADiagnosticReason.CreateRequestOverflow:
                    return "CreateRequestOverflow";
                case PreADiagnosticReason.DestroyRequestOverflow:
                    return "DestroyRequestOverflow";
                case PreADiagnosticReason.SuspiciousRotation:
                    return "SuspiciousRotation";
                default:
                    return $"Unknown({reason})";
            }
        }

        static string FormatQ16(int value)
        {
            return $"{value} ({Q16ToDouble(value):F6})";
        }

        static double Q16ToDouble(int value)
        {
            return value / 65536.0;
        }

        static double FPToDouble(long rawValue)
        {
            return rawValue / 4294967296.0;
        }

        /// <summary>
        /// Pre-A 溢出检测/重试循环。Complete()⓪ 后调用。
        /// <para>功能: 检查 GlobalOverflowFlag + ChangedShapeBuffer.OverflowFlag;
        /// 若溢出: 扩容 → 重置 → 同步 MovedList → 重跑全链 (ScheduleAndComplete);
        /// 循环直到无溢出或 MaxPreARetries 耗尽。</para>
        /// <para>GlobalOverflowFlag 是统一的 Pre-A 溢出屏障: PerCellRequestBuffers.AppendX 溢出
        /// 和 ChangedShapes.Append 溢出 均设置此标志。Phase A 和 Post-A 均检查此标志并 skip,
        /// 确保 overflow 时 BVH 和 CellTracker 都保持旧状态 (不出现部分更新)。
        /// Phase B 因 MovedList 为空自然 NOP。</para>
        /// <para>FatAABB 幂等性保证: 首次 Pre-A 已将新 FatAABB 写回 ShapeCold, retry 时
        /// Containment 检测会恒为 true (WorldAABB ⊂ newFatAABB), 导致不再发射 BVH 请求。
        /// 因此 retry 路径使用 forceUpdateAll = true 跳过 Containment, 强制全部 active shape
        /// needsUpdate, 确保 BVH 请求完整性。FatAABB 写回是幂等的 (同一 WorldAABB + Margin
        /// 产生相同 FatAABB), 不影响正确性。</para>
        /// </summary>
        static void HandlePreAOverflow(ref PhysicsWorld world, int cellCount)
        {
            for (int attempt = 0; attempt < MaxPreARetries; attempt++)
            {
                bool reqOverflow = world.RequestBuffers.HasAnyOverflow();
                bool csOverflow  = world.ChangedShapes.OverflowFlag != 0;

                if (!reqOverflow && !csOverflow)
                    return;

                // ─── 扩容溢出的请求列表 (翻倍) ───
                if (reqOverflow)
                    world.RequestBuffers.ResizeOverflowed();

                // ─── ChangedShapeBuffer 溢出时翻倍扩容 ───
                if (csOverflow)
                    world.ChangedShapes.Grow();

                // ─── 重置全部 (扩容后 SoA 数组已重分配, Count/Overflow 已 reset) ───
                world.RequestBuffers.ResetAll();
                world.MovedLists.ResetAll();
                world.ChangedShapes.Reset();
                world.NarrowPhaseBuffers.ResetAll();
                world.BroadPhasePairs.ResetOverflowFlags();

                // ─── 同步 MovedList 容量: 必须 >= move.Cap + create.Cap ───
                SyncMovedListCapacity(ref world);

                // ─── 全量重跑完整链: Pre-A → Phase A → Post-A → Phase B → Complete()⓪ ───
                // forceUpdateAll = true: 上轮 Pre-A 已将新 FatAABB 写回 ShapeCold,
                // retry 时 Containment 恒为 true (WorldAABB ⊂ newFatAABB), 必须跳过
                // Containment 检测才能正确发射全部 BVH 请求。
                ScheduleAndComplete(ref world, cellCount, forceUpdateAll: true);
            }

            if (world.RequestBuffers.HasAnyOverflow() || world.ChangedShapes.OverflowFlag != 0)
            {
                UnityEngine.Debug.LogError(
                    $"[BroadPhase] Pre-A overflow retry exhausted after {MaxPreARetries} attempts. " +
                    $"RequestBuffers overflow={world.RequestBuffers.HasAnyOverflow()}, " +
                    $"ChangedShapes overflow={world.ChangedShapes.OverflowFlag != 0}. " +
                    $"Requests will be truncated — physics correctness compromised.");
            }
        }

        /// <summary>
        /// 按 PerCellRequestBuffers 中 move+create 列表的容量, 同步扩容 CellMovedLists。
        /// <para>功能: Pre-A overflow retry 后 RequestBuffers 容量可能翻倍, MovedLists 需同步。</para>
        /// <para>CellMovedList.Add 无容量检查, 必须保证 Capacity >= moveList.Cap + createList.Cap。</para>
        /// </summary>
        static void SyncMovedListCapacity(ref PhysicsWorld world)
        {
            int cellCount = world.RequestBuffers.CellCount;
            for (int i = 0; i < cellCount; i++)
            {
                int required = world.RequestBuffers.MoveLists[i].Capacity
                             + world.RequestBuffers.CreateLists[i].Capacity;
                world.MovedLists.EnsureCapacity(i, required);
            }
        }

        /// <summary>
        /// Phase B 溢出处理循环 (Complete()⓪ 后调用)。
        /// <para>功能: 扫描 CellNarrowBuffer.OverflowFlag → 翻倍扩容 → 重跑全 Cell PairFinding
        /// → 再次验证, 直到无溢出或达到 MaxRetries 保护性上限。</para>
        /// <para>M02 文档要求: "Retry 后若仍溢出, 继续按观测需求扩容重试或触发保护性断言;
        /// 不允许以截断候选对进入 NarrowPhase"。</para>
        /// <para>OverflowFlag 来源: Shape/Pair 容量不足 或 BVH Query 结果截断。</para>
        /// <para>每轮 Resize 翻倍, MaxRetries=8 对应最大 256× 初始容量, 超限触发断言。</para>
        /// <para>★ Resize 内部 FreeBlocks+ReAlloc 会清空所有 Cell 数据, 因此必须重跑全部 Cell
        /// (MovedList 空的 Cell 由 Job 内 early-exit 跳过)。</para>
        /// </summary>
        const int MaxPhaseBOverflowDiagnosticLogs = 8;

        static bool IsPhaseBRetryableNarrowOverflow(int reasons)
        {
            const int RetryableReasons =
                CellNarrowOverflowReasons.UniqueShapes |
                CellNarrowOverflowReasons.DDPairs |
                CellNarrowOverflowReasons.DSPairs |
                CellNarrowOverflowReasons.QueryResults;
            return (reasons & RetryableReasons) != 0;
        }

        static string GatherFailureReasonName(int reason)
        {
            switch (reason)
            {
                case CellNarrowGatherFailureReasons.ShapeCapacity:
                    return "ShapeCapacity";
                case CellNarrowGatherFailureReasons.InvalidEntity:
                    return "InvalidEntity";
                case CellNarrowGatherFailureReasons.InvalidShapeSlot:
                    return "InvalidShapeSlot";
                case CellNarrowGatherFailureReasons.MissingCompanionSlot:
                    return "MissingCompanionSlot";
                case CellNarrowGatherFailureReasons.NullCompanionSlot:
                    return "NullCompanionSlot";
                default:
                    return $"Unknown({reason})";
            }
        }

        static string GatherFailureStageName(int stage)
        {
            switch (stage)
            {
                case CellNarrowGatherFailureStages.MovedShape:
                    return "MovedShape";
                case CellNarrowGatherFailureStages.CachedPairA:
                    return "CachedPairA";
                case CellNarrowGatherFailureStages.CachedPairB:
                    return "CachedPairB";
                case CellNarrowGatherFailureStages.DDHit:
                    return "DDHit";
                case CellNarrowGatherFailureStages.DSHit:
                    return "DSHit";
                default:
                    return $"Unknown({stage})";
            }
        }

        static void LogPhaseBOverflowDetails(ref PhysicsWorld world, int cellIndex, int attempt)
        {
            ref var npBuf = ref world.NarrowPhaseBuffers;
            ref var buf = ref npBuf.CellBuffers[cellIndex];
            ref var pairCache = ref world.BroadPhasePairs.CellPairs[cellIndex];
            int reasons = buf.OverflowReasonFlags;

            if ((reasons & CellNarrowOverflowReasons.UniqueShapes) != 0)
            {
                UnityEngine.Debug.LogWarning(
                    $"[BroadPhase][PhaseB Overflow Detail] attempt={attempt + 1}, cell={cellIndex}, " +
                    $"UniqueShapes current={buf.UniqueCount}, maxShapes={npBuf.MaxShapesPerCell}.");
            }

            if ((reasons & CellNarrowOverflowReasons.InvalidShapeRef) != 0)
            {
                int movedCount = world.MovedLists.Lists != null ? world.MovedLists.Lists[cellIndex].Count : -1;
                UnityEngine.Debug.LogWarning(
                    $"[BroadPhase][PhaseB Overflow Detail] attempt={attempt + 1}, cell={cellIndex}, " +
                    $"InvalidShapeRef reason={GatherFailureReasonName(buf.LastGatherFailureReason)}, " +
                    $"stage={GatherFailureStageName(buf.LastGatherFailureStage)}, " +
                    $"packedShapeId={buf.LastGatherFailurePackedShapeId}, " +
                    $"entity={buf.LastGatherFailureEntityIndex}, slot={buf.LastGatherFailureShapeSlot}, " +
                    $"uniqueCurrent={buf.LastGatherFailureUniqueCount}, maxShapes={buf.LastGatherFailureMaxShapes}, " +
                    $"movedListCount={movedCount}, pairCacheCount={pairCache.Count}.");
            }

            if ((reasons & CellNarrowOverflowReasons.DDPairs) != 0)
            {
                UnityEngine.Debug.LogWarning(
                    $"[BroadPhase][PhaseB Overflow Detail] attempt={attempt + 1}, cell={cellIndex}, " +
                    $"DDPairs current={buf.DDPairCount}, maxPairs={npBuf.MaxPairsPerCell}.");
            }

            if ((reasons & CellNarrowOverflowReasons.DSPairs) != 0)
            {
                UnityEngine.Debug.LogWarning(
                    $"[BroadPhase][PhaseB Overflow Detail] attempt={attempt + 1}, cell={cellIndex}, " +
                    $"DSPairs current={buf.DSPairCount}, maxPairs={npBuf.MaxPairsPerCell}.");
            }

            if ((reasons & CellNarrowOverflowReasons.QueryResults) != 0)
            {
                UnityEngine.Debug.LogWarning(
                    $"[BroadPhase][PhaseB Overflow Detail] attempt={attempt + 1}, cell={cellIndex}, " +
                    $"QueryResults current={buf.LastQueryResultCount}, maxQuery={buf.QueryResultsCap}.");
            }

            if ((reasons & CellNarrowOverflowReasons.PairCache) != 0 || pairCache.OverflowFlag != 0)
            {
                UnityEngine.Debug.LogWarning(
                    $"[BroadPhase][PhaseB Overflow Detail] attempt={attempt + 1}, cell={cellIndex}, " +
                    $"BroadPhasePairs current={pairCache.Count}, maxBroadPhasePairs={pairCache.Capacity}.");
            }
        }

        static void HandlePhaseBOverflowRetry(ref PhysicsWorld world, int cellCount)
        {
            const int MaxRetries = 8;
            ref var npBuf = ref world.NarrowPhaseBuffers;

            for (int attempt = 0; attempt < MaxRetries; attempt++)
            {
                // ─── 检查是否有任何 Cell 溢出 ───
                bool hasNarrowOverflow = false;
                bool hasNonRetryableNarrowOverflow = false;
                int narrowOverflowCells = 0;
                int narrowOverflowLogs = 0;
                for (int i = 0; i < cellCount; i++)
                {
                    if (npBuf.CellBuffers[i].OverflowFlag)
                    {
                        int reasons = npBuf.CellBuffers[i].OverflowReasonFlags;
                        bool retryable = reasons == 0 || IsPhaseBRetryableNarrowOverflow(reasons);
                        hasNarrowOverflow |= retryable;
                        hasNonRetryableNarrowOverflow |= !retryable;
                        narrowOverflowCells++;
                        if (narrowOverflowLogs < MaxPhaseBOverflowDiagnosticLogs)
                        {
                            LogPhaseBOverflowDetails(ref world, i, attempt);
                            narrowOverflowLogs++;
                        }
                    }
                }
                bool hasPairCacheOverflow = world.BroadPhasePairs.HasAnyOverflow();

                if (narrowOverflowCells > MaxPhaseBOverflowDiagnosticLogs)
                {
                    UnityEngine.Debug.LogWarning(
                        $"[BroadPhase][PhaseB Overflow Detail] attempt={attempt + 1}, " +
                        $"omittedOverflowCells={narrowOverflowCells - MaxPhaseBOverflowDiagnosticLogs}, " +
                        $"logged={MaxPhaseBOverflowDiagnosticLogs}.");
                }

                if (!hasNarrowOverflow && hasPairCacheOverflow)
                {
                    int pairCacheOverflowCells = 0;
                    int pairCacheOverflowLogs = 0;
                    for (int i = 0; i < cellCount; i++)
                    {
                        if (world.BroadPhasePairs.CellPairs[i].OverflowFlag == 0)
                            continue;

                        pairCacheOverflowCells++;
                        if (pairCacheOverflowLogs < MaxPhaseBOverflowDiagnosticLogs)
                        {
                            LogPhaseBOverflowDetails(ref world, i, attempt);
                            pairCacheOverflowLogs++;
                        }
                    }

                    if (pairCacheOverflowCells > MaxPhaseBOverflowDiagnosticLogs)
                    {
                        UnityEngine.Debug.LogWarning(
                            $"[BroadPhase][PhaseB Overflow Detail] attempt={attempt + 1}, " +
                            $"omittedPairCacheOverflowCells={pairCacheOverflowCells - MaxPhaseBOverflowDiagnosticLogs}, " +
                            $"logged={MaxPhaseBOverflowDiagnosticLogs}.");
                    }
                }

                if (!hasNarrowOverflow && !hasPairCacheOverflow)
                {
                    if (hasNonRetryableNarrowOverflow)
                    {
                        UnityEngine.Debug.LogError(
                            $"[BroadPhase] Phase B retry stopped: detected {narrowOverflowCells} " +
                            $"non-resizeable narrow overflow cells. These are invalid shape references, " +
                            $"so growing NarrowPhase buffers cannot fix them.");
                    }
                    return;
                }

                if (hasPairCacheOverflow)
                    world.BroadPhasePairs.ResizeOverflowed();

                // ─── 翻倍扩容 (Resize 会 FreeBlocks + ReAlloc + Reset 所有 Cell) ───
                if (hasNarrowOverflow)
                {
                    int newMaxShapes       = npBuf.MaxShapesPerCell * 2;
                    int newMaxPairs        = npBuf.MaxPairsPerCell * 2;
                    int newMaxQueryResults = npBuf.MaxQueryResultsPerCell * 2;
                    if (!npBuf.Resize(newMaxShapes, newMaxPairs, newMaxQueryResults))
                    {
                        UnityEngine.Debug.LogError(
                            $"[BroadPhase] Phase B overflow retry stopped before allocator overflow. " +
                            $"attempt={attempt + 1}, cellCount={cellCount}, narrowOverflow={hasNarrowOverflow}, " +
                            $"pairCacheOverflow={hasPairCacheOverflow}. " +
                            $"Existing truncated candidates will continue into NarrowPhase so Solver BodyState diagnostics can still run.");
                        return;
                    }
                }
                else
                {
                    npBuf.ResetAll();
                }

                world.BroadPhasePairs.ResetOverflowFlags();

                // ─── 重跑全 Cell PairFinding (全 Cell 调度, MovedList 空的 Cell early-exit) ───
                PhysicsJobCompletionTraceBuffer* retryCompletionTrace = world.Settings.EnableJobCompletionLogging
                    ? PhysicsJobCompletionTrace.Allocate(cellCount, world.StepFrameIndex)
                    : null;

                var retryJob = new PairFindingJob
                {
                    DynamicTrees = world.BroadPhase.DynamicTrees,
                    StaticTrees = world.BroadPhase.StaticTrees,
                    MovedLists = world.MovedLists.Lists,
                    CellBuffers = npBuf.CellBuffers,
                    PairCache = (BroadPhasePairCache*)UnsafeUtility.AddressOf(ref world.BroadPhasePairs),
                    EntityStore = world.EntityStorePtr,
                    Archetypes = world.ArchetypesPtr,
                    Lookup = (GatherLookup*)UnsafeUtility.AddressOf(ref world.GatherLookupCache),
                    BodyColdNoCollideIds = (int4*)world.BodyCold.GetArrayRaw(BodyColdFields.NoCollideBodyIds),
                    MaxShapesPerCell = npBuf.MaxShapesPerCell,
                    MaxPairsPerCell = npBuf.MaxPairsPerCell,
                    GridWidth = world.BroadPhase.GridW,
                    GridHeight = world.BroadPhase.GridH,
                    CellSizeInv_Q16 = world.BroadPhase.CellSizeInv_Q16,
                    CompletionTrace = retryCompletionTrace,
                };
                retryJob.Schedule(cellCount, 1).Complete();

                if (retryCompletionTrace != null)
                {
                    PhysicsJobCompletionTrace.Dump(
                        retryCompletionTrace,
                        $"BroadPhase.PairFindingRetry#{attempt + 1}");
                    PhysicsJobCompletionTrace.Free(retryCompletionTrace);
                }
            }

            // MaxRetries 耗尽仍溢出: 保护性断言, 不允许截断候选进入 NarrowPhase
            int overflowRemaining = 0;
            for (int i = 0; i < cellCount; i++)
            {
                if (npBuf.CellBuffers[i].OverflowFlag)
                    overflowRemaining++;
            }
            bool pairCacheOverflowRemaining = world.BroadPhasePairs.HasAnyOverflow();
            if (overflowRemaining > 0 || pairCacheOverflowRemaining)
            {
                UnityEngine.Debug.LogError(
                    $"[BroadPhase] Phase B overflow retry exhausted after {MaxRetries} attempts. " +
                    $"{overflowRemaining} cells still overflow (MaxShapes={npBuf.MaxShapesPerCell}, " +
                    $"MaxPairs={npBuf.MaxPairsPerCell}, MaxQuery={npBuf.MaxQueryResultsPerCell}). " +
                    $"PairCacheOverflow={pairCacheOverflowRemaining}. " +
                    $"Truncated candidates will enter NarrowPhase — physics correctness compromised.");
            }
        }
    }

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

    /// <summary>
    /// BVHRefit 调度器。Post-Solver BVH proxy 膨胀刷新 (Step #11)。
    /// <para>Phase R1 (EnlargeCheckJob): per-Chunk SIMD FatAABB 包含检测 → EnlargeRequestBuffer。</para>
    /// <para>Phase R2 (BVHEnlargeJob): 全 Cell 范围调度 + early-exit, DynamicTree.MoveProxy。</para>
    /// <para>纯 JobHandle 链式: dependency → R1 (per-slot 链式) → R2 (cellCount 调度)。
    /// 内部 0 Complete(), 不截断 #10 CCD → #11 BVHRefit → #12 Sleep 的 JobHandle 链。</para>
    /// <para>BuildEnlargeDirtyCellListJob [已消除]: R2 改用 cellCount 调度 + early-exit,
    /// 无需读 DirtyCellCount, 不需要中间 Complete()。</para>
    /// <para>ChunkRefitDirtyFlags 由 Scatter (#09) / CCD (#10) 设置; 未实现时 flag=0,
    /// Phase R1 跳过所有 Chunk — 无 Solver 位移则无需膨胀, 正确行为。</para>
    /// <para>entries 释放: R1 entries 使用 Allocator.TempJob, 缓存到 PhysicsWorld.RefitSlotEntries[4],
    /// Complete()② 后由 ReleaseRefitEntries 立即释放并清 null。</para>
    /// </summary>
    public static unsafe class BVHRefitSystem
    {
        /// <summary>
        /// 调度 BVHRefit: 帧重置 → R1 (链式) → R2 (全 Cell) → 返回 R2 句柄。
        /// <para>纯 JobHandle 链式, 内部 0 Complete()。</para>
        /// <para>接收 dependency (来自 ClearSpeedFlags clearHandle), 返回 R2 句柄。</para>
        /// <para>cellCount == 0 时透传 dependency 而非 default, 保持链完整。</para>
        /// <para>Enlarge overflow retry 在 Complete()② 后由 HandleRefitEnlargeOverflow 处理,
        /// 使用 ScheduleR1R2(forceRefit: true) 同步重跑, 不在此方法内。</para>
        /// </summary>
        /// <param name="world">物理世界引用</param>
        /// <param name="dependency">输入依赖句柄 (ClearSpeedFlags 返回的 clearHandle)</param>
        /// <returns>R2 BVHEnlargeJob 句柄 (或 dependency 透传, 保持链完整)</returns>
        public static JobHandle Execute(ref PhysicsWorld world, JobHandle dependency)
        {
            int cellCount = world.BroadPhase.CellCount;
            if (cellCount == 0) return dependency;

            world.EnlargeBuffer.ResetAll();

            return ScheduleR1R2(ref world, dependency, forceRefit: false);
        }

        /// <summary>
        /// 调度 R1 → R2 链并返回 R2 句柄。forceRefit 模式下跳过 Containment。
        /// <para>正常帧: Execute 调用 (forceRefit = false)。</para>
        /// <para>overflow retry: HandleRefitEnlargeOverflow 调用 (forceRefit = true),
        /// 此时 Complete()② 已执行, 同步 Schedule + Complete 安全。</para>
        /// </summary>
        /// <param name="world">物理世界引用</param>
        /// <param name="dependency">上游依赖句柄</param>
        /// <param name="forceRefit">true 时跳过 Containment, 强制全量发射 enlarge 请求</param>
        /// <returns>R2 BVHEnlargeJob 句柄</returns>
        internal static JobHandle ScheduleR1R2(ref PhysicsWorld world, JobHandle dependency, bool forceRefit)
        {
            int cellCount = world.BroadPhase.CellCount;

            // ═══ Phase R1: per-slot 链式 EnlargeCheckJob ═══
            JobHandle r1Handle = SchedulePhaseR1(ref world, dependency, forceRefit);

            // ═══ Phase R2: 全 Cell 调度 + early-exit, 链式依赖 R1 ═══
            var enlargeJob = new BVHEnlargeJob
            {
                DynamicTrees = world.BroadPhase.DynamicTrees,
                EnlargeBuffer = (EnlargeRequestBuffer*)UnsafeUtility.AddressOf(ref world.EnlargeBuffer),
            };
            return enlargeJob.Schedule(cellCount, 1, r1Handle);
        }

        /// <summary>
        /// Phase R1 调度: per-slot 链式 EnlargeCheckJob, 返回 R1 链末句柄。
        /// <para>纯 JobHandle 链式: dependency → slot0 → slot1 → ... → r1Handle。</para>
        /// <para>entries 使用 Allocator.TempJob, 缓存到 world.RefitSlotEntries[slot],
        /// Complete()② 后由 ReleaseRefitEntries 立即释放并清 null。</para>
        /// <para>EnlargeCheckJob 内部检查 ChunkRefitDirtyFlags, flag==0 的 Chunk 跳过。</para>
        /// <para>GlobalChunkIndex 使用 per-Archetype 偏移: ArchChunkBase[ai] + ci,
        /// 与 ScatterFinalizeJob 的 dirty flag 写入索引一致。</para>
        /// <para>forceRefit = true 时传递 ForceRefit=1 给 EnlargeCheckJob, 跳过 Containment。</para>
        /// </summary>
        /// <param name="world">物理世界引用</param>
        /// <param name="dependency">上游依赖句柄</param>
        /// <param name="forceRefit">true 时跳过 Containment, 强制全量发射</param>
        /// <returns>R1 链末句柄 (或 dependency 透传)</returns>
        static JobHandle SchedulePhaseR1(ref PhysicsWorld world, JobHandle dependency, bool forceRefit)
        {
            int archCount = world.ArchetypeCount;
            if (archCount == 0) return dependency;

            int xfBitIndex = world.GatherLookupCache.TransformBitIndex;
            ref var settings = ref world.Settings;
            int fatMarginQ16 = (int)(settings.FatAABBMargin.RawValue >> 16);

            int* archChunkBase = stackalloc int[archCount];
            int globalOffset = 0;
            for (int ai = 0; ai < archCount; ai++)
            {
                Archetype* arch = &world.ArchetypesPtr[ai];
                bool participates = arch->Signature.Has(xfBitIndex) && arch->CompanionSlotCount > 0;
                archChunkBase[ai] = participates ? globalOffset : -1;
                if (participates)
                    globalOffset += arch->ChunkCount;
            }

            // 安全清理: 正常路径由 ReleaseRefitEntries (Complete()② 后) 释放,
            // 此处兜底释放以防异常路径下上帧残留 (如 Step 被中断)。
            for (int i = 0; i < 4; i++)
            {
                if (world.RefitSlotEntries[i] != null)
                {
                    UnsafeUtility.Free(world.RefitSlotEntries[i], Allocator.TempJob);
                    world.RefitSlotEntries[i] = null;
                }
            }

            JobHandle r1Handle = dependency;

            for (int slot = 0; slot < 4; slot++)
            {
                int entryCount = 0;
                for (int ai = 0; ai < archCount; ai++)
                {
                    Archetype* arch = &world.ArchetypesPtr[ai];
                    if (!arch->Signature.Has(xfBitIndex)) continue;
                    if (arch->CompanionSlotCount <= slot) continue;
                    if (((arch->CompanionSlotMask >> slot) & 1u) == 0) continue;
                    entryCount += arch->ChunkCount;
                }

                if (entryCount == 0) continue;

                var entries = (RefitChunkEntry*)UnsafeUtility.Malloc(
                    sizeof(RefitChunkEntry) * entryCount, 64, Allocator.TempJob);
                world.RefitSlotEntries[slot] = (byte*)entries;

                int idx = 0;
                for (int ai = 0; ai < archCount; ai++)
                {
                    Archetype* arch = &world.ArchetypesPtr[ai];
                    if (!arch->Signature.Has(xfBitIndex)) continue;
                    if (arch->CompanionSlotCount <= slot) continue;
                    if (((arch->CompanionSlotMask >> slot) & 1u) == 0) continue;

                    int chunkCount = arch->ChunkCount;
                    int baseIdx = archChunkBase[ai];
                    for (int ci = 0; ci < chunkCount; ci++)
                    {
                        var chunk = arch->GetChunk(ci);
                        int hwm = arch->SlotAllocator.GetHighWaterMark(ci);
                        entries[idx++] = new RefitChunkEntry
                        {
                            ChunkBuffer = chunk.Buffer,
                            Arch = arch,
                            HighWaterMark = hwm,
                            GlobalChunkIndex = baseIdx + ci,
                        };
                    }
                }

                var job = new EnlargeCheckJob
                {
                    ChunkEntries = entries,
                    Lookup = (GatherLookup*)UnsafeUtility.AddressOf(ref world.GatherLookupCache),
                    SlotIndex = slot,
                    DirtyFlags = world.RefitDirtyFlags.Flags,
                    CellTracker = (CellTrackerStore*)UnsafeUtility.AddressOf(ref world.CellTracker),
                    EnlargeBuffer = (EnlargeRequestBuffer*)UnsafeUtility.AddressOf(ref world.EnlargeBuffer),
                    FatMargin_Q16 = fatMarginQ16,
                    ForceRefit = forceRefit ? 1 : 0,
                };
                r1Handle = job.Schedule(idx, 1, r1Handle);
            }

            return r1Handle;
        }
    }
}
