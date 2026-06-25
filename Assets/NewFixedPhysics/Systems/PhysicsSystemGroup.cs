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
        public long CompletionTick;
    }

    public unsafe struct PhysicsJobCompletionTraceBuffer
    {
        public int Count;
        public int Dropped;
        public int Capacity;
        public int FrameIndex;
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
                CompletionTick = order + 1L,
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

        static string FormatTiming(PhysicsJobCompletionTraceRecord record)
        {
            return
                $"thread={record.ThreadIndex}, threadOrder={record.ThreadOrder}, " +
                $"completionTick={record.CompletionTick}";
        }

        static string FormatRecord(string label, PhysicsJobCompletionTraceBuffer* buffer, PhysicsJobCompletionTraceRecord record)
        {
            string timing = FormatTiming(record);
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

}
