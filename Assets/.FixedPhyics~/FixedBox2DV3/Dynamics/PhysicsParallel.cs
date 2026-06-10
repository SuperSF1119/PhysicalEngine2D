using System;
using System.Threading;
using Box2DSharp.Common;

namespace FixedBox2DV3
{
    /// <summary>
    /// Zero-GC parallel dispatcher using dedicated worker threads.
    /// All objects are pre-allocated at static init; no per-dispatch heap allocation.
    /// </summary>
    static class PhysicsParallel
    {
        const int MinBatchSize = 32;

        static readonly int WorkerCount;
        static readonly Thread[] Workers;
        static readonly AutoResetEvent[] GoSignals;
        static readonly int[] RangeStarts;
        static readonly int[] RangeEnds;

        static int _remaining;
        static readonly ManualResetEventSlim AllDone = new ManualResetEventSlim(true);

        enum WorkType { Collide, SolveSimd, WarmStartSimd, ApplyRestitutionSimd, ScatterSoA, GatherSoA }
        static WorkType _workType;

        static World _world;
        static ContactSim[] _contactData;

        static BodyStateSoA _statesSoA;
        static ConstraintGraph _graph;
        static IContactSolverWorld _solverWorld;
        static FP _invH;
        static Softness _contactSoftness, _staticSoftness;
        static int _colorIndex;
        static bool _useBias;

        static BodyState[] _aosBuf;
        static int _aosBufCount;

        static PhysicsParallel()
        {
            WorkerCount = Math.Max(1, Math.Min(Environment.ProcessorCount - 1, 7));
            Workers = new Thread[WorkerCount];
            GoSignals = new AutoResetEvent[WorkerCount];
            RangeStarts = new int[WorkerCount];
            RangeEnds = new int[WorkerCount];

            for (int i = 0; i < WorkerCount; i++)
            {
                GoSignals[i] = new AutoResetEvent(false);
                int idx = i;
                Workers[i] = new Thread(() => WorkerLoop(idx))
                {
                    IsBackground = true,
                    Name = "PhysicsWorker" + i
                };
                Workers[i].Start();
            }
        }

        static void WorkerLoop(int id)
        {
            while (true)
            {
                GoSignals[id].WaitOne();
                int s = RangeStarts[id], e = RangeEnds[id];
                if (s < e) ExecuteRange(s, e);
                if (Interlocked.Decrement(ref _remaining) == 0)
                    AllDone.Set();
            }
        }

        static void ExecuteRange(int start, int end)
        {
            switch (_workType)
            {
                case WorkType.Collide:
                    for (int i = start; i < end; i++)
                    {
                        var cs = _contactData[i];
                        if (cs != null && cs.ContactId != Core.NullIndex)
                            World.CollideContactAt(_world, cs);
                    }
                    break;

                case WorkType.WarmStartSimd:
                {
                    var ctx = new ContactSolverContext
                    {
                        World = _solverWorld,
                        Graph = _graph,
                        StatesSoA = _statesSoA,
                        InvH = _invH,
                        ContactSoftness = _contactSoftness,
                        StaticSoftness = _staticSoftness,
                    };
                    ContactSolver.WarmStartContactsTask(start, end, ctx, _colorIndex);
                    break;
                }

                case WorkType.SolveSimd:
                {
                    var ctx = new ContactSolverContext
                    {
                        World = _solverWorld,
                        Graph = _graph,
                        StatesSoA = _statesSoA,
                        InvH = _invH,
                        ContactSoftness = _contactSoftness,
                        StaticSoftness = _staticSoftness,
                    };
                    ContactSolver.SolveContactsTask(start, end, ctx, _colorIndex, _useBias);
                    break;
                }

                case WorkType.ApplyRestitutionSimd:
                {
                    var ctx = new ContactSolverContext
                    {
                        World = _solverWorld,
                        Graph = _graph,
                        StatesSoA = _statesSoA,
                        InvH = _invH,
                        ContactSoftness = _contactSoftness,
                        StaticSoftness = _staticSoftness,
                    };
                    ContactSolver.ApplyRestitutionTask(start, end, ctx, _colorIndex);
                    break;
                }

                case WorkType.ScatterSoA:
                    for (int i = start; i < end; i++)
                    {
                        ref BodyState s = ref _aosBuf[i];
                        _statesSoA.VelocityX[i] = s.LinearVelocity.X.RawValue;
                        _statesSoA.VelocityY[i] = s.LinearVelocity.Y.RawValue;
                        _statesSoA.AngularVel[i] = s.AngularVelocity.RawValue;
                        _statesSoA.Flags[i] = s.Flags;
                        _statesSoA.DeltaPosX[i] = s.DeltaPosition.X.RawValue;
                        _statesSoA.DeltaPosY[i] = s.DeltaPosition.Y.RawValue;
                        _statesSoA.DeltaRotC[i] = s.DeltaRotation.C.RawValue;
                        _statesSoA.DeltaRotS[i] = s.DeltaRotation.S.RawValue;
                    }
                    break;

                case WorkType.GatherSoA:
                    for (int i = start; i < end; i++)
                    {
                        _aosBuf[i].LinearVelocity = new FVector2(
                            FP.FromRaw(_statesSoA.VelocityX[i]),
                            FP.FromRaw(_statesSoA.VelocityY[i]));
                        _aosBuf[i].AngularVelocity = FP.FromRaw(_statesSoA.AngularVel[i]);
                    }
                    break;
            }
        }

        public static void Collide(World world, ContactSim[] contactData, int totalCount)
        {
            _world = world;
            _contactData = contactData;
            _workType = WorkType.Collide;
            Dispatch(totalCount);
        }

        public static void SetSimdContext(IContactSolverWorld world, ConstraintGraph graph,
            BodyStateSoA statesSoA, FP invH, Softness contactSoftness, Softness staticSoftness)
        {
            _solverWorld = world;
            _graph = graph;
            _statesSoA = statesSoA;
            _invH = invH;
            _contactSoftness = contactSoftness;
            _staticSoftness = staticSoftness;
        }

        public static void WarmStartSimd(int colorIndex, int simdCount)
        {
            _colorIndex = colorIndex;
            _workType = WorkType.WarmStartSimd;
            Dispatch(simdCount);
        }

        public static void SolveSimd(int colorIndex, int simdCount, bool useBias)
        {
            _colorIndex = colorIndex;
            _useBias = useBias;
            _workType = WorkType.SolveSimd;
            Dispatch(simdCount);
        }

        public static void ApplyRestitutionSimd(int colorIndex, int simdCount)
        {
            _colorIndex = colorIndex;
            _workType = WorkType.ApplyRestitutionSimd;
            Dispatch(simdCount);
        }

        public static void ScatterAoSToSoA(BodyState[] aos, int count, BodyStateSoA soa)
        {
            _aosBuf = aos;
            _aosBufCount = count;
            _statesSoA = soa;
            _workType = WorkType.ScatterSoA;
            Dispatch(count);
        }

        public static void GatherSoAVelToAoS(BodyStateSoA soa, BodyState[] aos, int count)
        {
            _statesSoA = soa;
            _aosBuf = aos;
            _aosBufCount = count;
            _workType = WorkType.GatherSoA;
            Dispatch(count);
        }

        static void Dispatch(int totalCount)
        {
            if (totalCount < MinBatchSize || WorkerCount == 0)
            {
                ExecuteRange(0, totalCount);
                return;
            }

            int totalThreads = WorkerCount + 1;
            int chunk = (totalCount + totalThreads - 1) / totalThreads;

            _remaining = WorkerCount;
            AllDone.Reset();

            for (int i = 0; i < WorkerCount; i++)
            {
                int s = (i + 1) * chunk;
                int e = Math.Min(s + chunk, totalCount);
                RangeStarts[i] = s;
                RangeEnds[i] = e;

                if (s >= totalCount)
                {
                    if (Interlocked.Decrement(ref _remaining) == 0)
                        AllDone.Set();
                    continue;
                }
                GoSignals[i].Set();
            }

            ExecuteRange(0, Math.Min(chunk, totalCount));

            AllDone.Wait();
        }
    }
}
