using System;
using Unity.Collections;
using Unity.Jobs;
using Box2DSharp.Common;

namespace FixedBox2DV3
{
    public static class Solver
    {
        const int JobBatchSize = 64;
        static readonly B2ObjectPool<ContactConstraint> ConstraintPool = new(256);

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
        public static ContactConstraint RentConstraint() => ConstraintPool.Get();

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
        public static void ReturnConstraint(ContactConstraint c) { if (c != null) ConstraintPool.Return(c); }

        public static void Solve(StepContext stepContext, Allocator allocator)
        {
            var sims = stepContext.Sims;
            var states = stepContext.States;
            int bodyCount = sims.Count;
            if (bodyCount == 0)
                return;

            var world = stepContext.World;
            var graph = stepContext.Graph;

            int touchingCount = PrepareContacts(world, sims, graph, stepContext);
            bool hasContacts = touchingCount > 0;

            var simData = sims.Data;
            var stateData = states.Data;

            bool hasOverflow = hasContacts && graph.Colors[Core.OverflowIndex].Contacts.Count > 0;

            if (hasContacts && hasOverflow)
            {
                var ctx = MakeOverflowContext(world, graph, stateData, bodyCount, stepContext);
                ContactSolver.PrepareOverflowContacts(ctx);
            }

            FVector2 gravity = stepContext.Gravity;
            int subStepCount = stepContext.SubStepCount;
            FP h = stepContext.H;
            FP invDt = stepContext.InvDt;
            FP maxLinVel = stepContext.MaxLinearVelocity;
            FP maxAngVel = Core.MaxRotation * invDt;
            FP maxLinVelSq = maxLinVel * maxLinVel;
            FP maxAngVelSq = maxAngVel * maxAngVel;

            var bodyArray = world.BodyArray;

            if (world.CachedNativeCapacity < bodyCount)
            {
                if (world.CachedNativeSims.IsCreated) world.CachedNativeSims.Dispose();
                if (world.CachedNativeStates.IsCreated) world.CachedNativeStates.Dispose();
                if (world.CachedSleeping.IsCreated) world.CachedSleeping.Dispose();

                int cap = bodyCount + (bodyCount >> 2);
                world.CachedNativeSims = new NativeArray<BodySim>(cap, Allocator.Persistent, NativeArrayOptions.UninitializedMemory);
                world.CachedNativeStates = new NativeArray<BodyState>(cap, Allocator.Persistent, NativeArrayOptions.UninitializedMemory);
                world.CachedSleeping = new NativeArray<byte>(cap, Allocator.Persistent, NativeArrayOptions.UninitializedMemory);
                world.CachedNativeCapacity = cap;
            }

            if (hasContacts && world.CachedSoACapacity < bodyCount)
            {
                world.CachedSoA.Dispose();
                int cap = bodyCount + (bodyCount >> 2);
                world.CachedSoA = BodyStateSoA.Create(cap, Allocator.Persistent);
                world.CachedSoACapacity = cap;
            }

            var nativeSims = world.CachedNativeSims;
            var nativeStates = world.CachedNativeStates;
            var sleeping = world.CachedSleeping;

            NativeArray<BodySim>.Copy(simData, 0, nativeSims, 0, bodyCount);
            NativeArray<BodyState>.Copy(stateData, 0, nativeStates, 0, bodyCount);

            for (int i = 0; i < bodyCount; i++)
            {
                int bodyId = simData[i].BodyId;
                sleeping[i] = (byte)((bodyId != Core.NullIndex && bodyArray[bodyId].IsSleeping) ? 1 : 0);
            }

            if (hasContacts)
            {
                PhysicsParallel.SetSimdContext(world, graph, world.CachedSoA,
                    stepContext.InvH, stepContext.ContactSoftness, stepContext.StaticSoftness);
            }

            for (int sub = 0; sub < subStepCount; sub++)
            {
                var velJob = new IntegrateVelocitiesJob
                {
                    Sims = nativeSims, States = nativeStates, Sleeping = sleeping,
                    H = h, Gravity = gravity,
                    MaxLinVelSq = maxLinVelSq, MaxAngVelSq = maxAngVelSq,
                    MaxLinVel = maxLinVel, MaxAngVel = maxAngVel,
                };
                velJob.Schedule(bodyCount, JobBatchSize).Complete();

                NativeArray<BodyState>.Copy(nativeStates, 0, stateData, 0, bodyCount);

                if (hasContacts)
                {
                    PhysicsParallel.ScatterAoSToSoA(stateData, bodyCount, world.CachedSoA);

                    if (sub == 0)
                    {
                        for (int c = 0; c < Core.OverflowIndex; c++)
                        {
                            var color = graph.Colors[c];
                            if (color.Contacts.Count == 0) continue;
                            PhysicsParallel.WarmStartSimd(c, color.ContactConstraints.Count);
                        }

                        if (hasOverflow)
                        {
                            PhysicsParallel.GatherSoAVelToAoS(world.CachedSoA, stateData, bodyCount);
                            var ctx = MakeOverflowContext(world, graph, stateData, bodyCount, stepContext);
                            ContactSolver.WarmStartOverflowContacts(ctx);
                            PhysicsParallel.ScatterAoSToSoA(stateData, bodyCount, world.CachedSoA);
                        }
                    }

                    for (int c = 0; c < Core.OverflowIndex; c++)
                    {
                        var color = graph.Colors[c];
                        if (color.Contacts.Count == 0) continue;
                        PhysicsParallel.SolveSimd(c, color.ContactConstraints.Count, useBias: true);
                    }

                    if (hasOverflow)
                    {
                        PhysicsParallel.GatherSoAVelToAoS(world.CachedSoA, stateData, bodyCount);
                        var ctx = MakeOverflowContext(world, graph, stateData, bodyCount, stepContext);
                        ContactSolver.SolveOverflowContacts(ctx, useBias: true);
                        PhysicsParallel.ScatterAoSToSoA(stateData, bodyCount, world.CachedSoA);
                    }

                    PhysicsParallel.GatherSoAVelToAoS(world.CachedSoA, stateData, bodyCount);
                }

                NativeArray<BodyState>.Copy(stateData, 0, nativeStates, 0, bodyCount);

                var posJob = new IntegratePositionsJob
                {
                    States = nativeStates, Sleeping = sleeping, H = h,
                };
                posJob.Schedule(bodyCount, JobBatchSize).Complete();

                NativeArray<BodyState>.Copy(nativeStates, 0, stateData, 0, bodyCount);

                if (hasContacts)
                {
                    PhysicsParallel.ScatterAoSToSoA(stateData, bodyCount, world.CachedSoA);

                    for (int c = 0; c < Core.OverflowIndex; c++)
                    {
                        var color = graph.Colors[c];
                        if (color.Contacts.Count == 0) continue;
                        PhysicsParallel.SolveSimd(c, color.ContactConstraints.Count, useBias: false);
                    }

                    if (hasOverflow)
                    {
                        PhysicsParallel.GatherSoAVelToAoS(world.CachedSoA, stateData, bodyCount);
                        var ctx = MakeOverflowContext(world, graph, stateData, bodyCount, stepContext);
                        ContactSolver.SolveOverflowContacts(ctx, useBias: false);
                        PhysicsParallel.ScatterAoSToSoA(stateData, bodyCount, world.CachedSoA);
                    }

                    PhysicsParallel.GatherSoAVelToAoS(world.CachedSoA, stateData, bodyCount);
                }

                NativeArray<BodyState>.Copy(stateData, 0, nativeStates, 0, bodyCount);
            }

            if (hasContacts)
            {
                PhysicsParallel.ScatterAoSToSoA(stateData, bodyCount, world.CachedSoA);

                for (int c = 0; c < Core.OverflowIndex; c++)
                {
                    var color = graph.Colors[c];
                    if (color.Contacts.Count == 0) continue;
                    PhysicsParallel.ApplyRestitutionSimd(c, color.ContactConstraints.Count);
                    StoreImpulsesColorSimd(color);
                }

                PhysicsParallel.GatherSoAVelToAoS(world.CachedSoA, stateData, bodyCount);

                if (hasOverflow)
                {
                    var ctx = MakeOverflowContext(world, graph, stateData, bodyCount, stepContext);
                    ContactSolver.ApplyOverflowRestitution(ctx);
                    ContactSolver.StoreOverflowImpulses(ctx);
                }
            }

            NativeArray<BodySim>.Copy(simData, 0, nativeSims, 0, bodyCount);
            NativeArray<BodyState>.Copy(stateData, 0, nativeStates, 0, bodyCount);

            var finalizeJob = new FinalizeBodyJob
            {
                Sims = nativeSims, States = nativeStates, Sleeping = sleeping,
            };
            finalizeJob.Schedule(bodyCount, JobBatchSize).Complete();

            NativeArray<BodySim>.Copy(nativeSims, 0, simData, 0, bodyCount);
            NativeArray<BodyState>.Copy(nativeStates, 0, stateData, 0, bodyCount);
        }

        static ContactSolverContext MakeOverflowContext(World world, ConstraintGraph graph,
            BodyState[] stateData, int bodyCount, StepContext stepContext)
        {
            return new ContactSolverContext
            {
                World = world, Graph = graph,
                States = new Span<BodyState>(stateData, 0, bodyCount),
                InvH = stepContext.InvH,
                ContactSoftness = stepContext.ContactSoftness,
                StaticSoftness = stepContext.StaticSoftness,
            };
        }

        static void StoreImpulsesColorSimd(GraphColor color)
        {
            var constraints = color.ContactConstraints.Data;
            var contactData = color.Contacts.Data;
            int contactCount = color.Contacts.Count;
            int simdCount = color.ContactConstraints.Count;

            for (int i = 0; i < simdCount; ++i)
            {
                var c = constraints[i];
                for (int lane = 0; lane < Core.SimdWidth; ++lane)
                {
                    int idx = Core.SimdWidth * i + lane;
                    if (idx >= contactCount) break;
                    var cs = contactData[idx];
                    if (cs == null!) continue;
                    ref Manifold m = ref cs.Manifold;
                    m.Points[0].NormalImpulse = c.NormalImpulse1[lane];
                    m.Points[0].TangentImpulse = c.TangentImpulse1[lane];
                    m.Points[0].MaxNormalImpulse = c.MaxNormalImpulse1[lane];
                    m.Points[0].NormalVelocity = c.RelativeVelocity1[lane];
                    if (m.PointCount > 1)
                    {
                        m.Points[1].NormalImpulse = c.NormalImpulse2[lane];
                        m.Points[1].TangentImpulse = c.TangentImpulse2[lane];
                        m.Points[1].MaxNormalImpulse = c.MaxNormalImpulse2[lane];
                        m.Points[1].NormalVelocity = c.RelativeVelocity2[lane];
                    }
                }
            }
        }

        static int PrepareContacts(World world, B2Array<BodySim> sims, ConstraintGraph graph, StepContext stepContext)
        {
            var awakeSet = world.SolverSetArray[SolverSetType.AwakeSet];
            int bodyCapacity = sims.Count + 1;
            graph.PrepareColoring(bodyCapacity);

            int contactCount = awakeSet.Contacts.Count;
            int touchingCount = 0;

            for (int i = 0; i < contactCount; i++)
            {
                var cs = awakeSet.Contacts.Data[i];
                if (cs == null || cs.ContactId == Core.NullIndex)
                    continue;
                if (!cs.SimFlags.IsSet(ContactSimFlags.TouchingFlag))
                    continue;
                if (cs.Manifold.PointCount == 0)
                    continue;

                PopulateBodyData(world, sims, cs);

                int colorIdx = graph.AssignContactColor(cs.BodySimIndexA, cs.BodySimIndexB);
                var color = graph.Colors[colorIdx];

                color.Contacts.EnsureCapacity();
                color.Contacts.Data[color.Contacts.Count] = cs;
                color.Contacts.Count++;
                touchingCount++;
            }

            int bodyCount = sims.Count;
            var stateData = stepContext.States.Data;

            for (int c = 0; c < Core.OverflowIndex; c++)
            {
                var color = graph.Colors[c];
                int count = color.Contacts.Count;
                if (count == 0) continue;

                int simdCount = (count + Core.SimdWidth - 1) / Core.SimdWidth;
                int paddedCount = simdCount * Core.SimdWidth;

                var cc = color.ContactConstraints;
                if (cc.Capacity < simdCount)
                    cc.Resize(simdCount);
                cc.Count = simdCount;

                if (color.Contacts.Data.Length < paddedCount)
                {
                    int savedCount = color.Contacts.Count;
                    color.Contacts.Resize(paddedCount);
                    color.Contacts.Count = savedCount;
                }

                var prepCtx = new ContactSolverContext
                {
                    World = world, Graph = graph,
                    States = new Span<BodyState>(stateData, 0, bodyCount),
                    Contacts = new Memory<ContactSim>(color.Contacts.Data, 0, paddedCount),
                    SimdContactConstraints = cc.Data,
                    InvH = stepContext.InvH,
                    ContactSoftness = stepContext.ContactSoftness,
                    StaticSoftness = stepContext.StaticSoftness,
                };
                ContactSolver.PrepareContactsTask(0, simdCount, prepCtx);
            }

            {
                var overflowColor = graph.Colors[Core.OverflowIndex];
                int count = overflowColor.Contacts.Count;
                if (count > 0)
                {
                    var oc = overflowColor.OverflowConstraints;
                    int prevCount = oc.Count;
                    if (oc.Capacity < count)
                        oc.Resize(count);
                    else if (oc.Count < count)
                        oc.Count = count;

                    for (int i = prevCount; i < count; i++)
                    {
                        if (oc.Data[i] == null)
                            oc.Data[i] = ConstraintPool.Get();
                    }
                }
            }

            return touchingCount;
        }

        static void PopulateBodyData(World world, B2Array<BodySim> awakeSims, ContactSim cs)
        {
            int bodyIdA = cs.BodyIdA;
            if (bodyIdA >= 0 && bodyIdA < world.BodyArray.Count)
            {
                var bodyA = world.BodyArray[bodyIdA];
                if (bodyA.SetIndex == SolverSetType.AwakeSet &&
                    bodyA.LocalIndex >= 0 && bodyA.LocalIndex < awakeSims.Count)
                {
                    cs.BodySimIndexA = bodyA.LocalIndex;
                    cs.InvMassA = awakeSims.Data[bodyA.LocalIndex].InvMass;
                    cs.InvIA = awakeSims.Data[bodyA.LocalIndex].InvInertia;
                }
                else
                {
                    cs.BodySimIndexA = Core.NullIndex;
                    cs.InvMassA = FP.Zero;
                    cs.InvIA = FP.Zero;
                }
            }

            int bodyIdB = cs.BodyIdB;
            if (bodyIdB >= 0 && bodyIdB < world.BodyArray.Count)
            {
                var bodyB = world.BodyArray[bodyIdB];
                if (bodyB.SetIndex == SolverSetType.AwakeSet &&
                    bodyB.LocalIndex >= 0 && bodyB.LocalIndex < awakeSims.Count)
                {
                    cs.BodySimIndexB = bodyB.LocalIndex;
                    cs.InvMassB = awakeSims.Data[bodyB.LocalIndex].InvMass;
                    cs.InvIB = awakeSims.Data[bodyB.LocalIndex].InvInertia;
                }
                else
                {
                    cs.BodySimIndexB = Core.NullIndex;
                    cs.InvMassB = FP.Zero;
                    cs.InvIB = FP.Zero;
                }
            }
        }
    }
}
