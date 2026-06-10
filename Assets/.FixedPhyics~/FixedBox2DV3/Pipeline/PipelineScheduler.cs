using Box2DSharp.Common;
using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using FixedBox2DV3.Integration.ECS;
using FixedBox2DV3.Simd;

namespace FixedBox2DV3.Pipeline
{
    /// <summary>
    /// Orchestrates the full solver step as chained JobHandles.
    /// Platform adapters call ScheduleFullStep() and Complete() the returned handle.
    /// All jobs are Burst-compiled and use NativeArrays from PipelineContext.
    /// </summary>
    public static class PipelineScheduler
    {
        const int BatchSize = 64;

        /// <summary>
        /// Schedule the complete solver pipeline: velocity integration, constraint solve (substeps),
        /// restitution, impulse store, finalize. Returns the final JobHandle.
        /// PrepareConstraints must be called before this.
        /// </summary>
        public static JobHandle ScheduleFullStep(ref PipelineContext ctx, JobHandle dependency)
        {
            int bodyCount = ctx.AwakeBodyCount;
            if (bodyCount == 0) return dependency;

            int subStepCount = ctx.SubStepCount;
            FP h = ctx.H;
            FP invDt = ctx.InvDt;
            FP maxLinVel = ctx.MaxLinearVelocity;
            FP maxAngVel = Core.MaxRotation * invDt;

            bool hasContacts = ctx.ActiveColorCount > 0 || ctx.OverflowCount > 0;
            bool hasOverflow = ctx.OverflowCount > 0;

            var handle = dependency;

            for (int sub = 0; sub < subStepCount; sub++)
            {
                handle = ScheduleIntegrateVelocities(ref ctx, bodyCount, h, maxLinVel, maxAngVel, handle);

                if (hasContacts)
                {
                    handle = ScheduleScatterSoA(ref ctx, bodyCount, handle);

                    if (sub == 0)
                    {
                        handle = ScheduleWarmStart(ref ctx, hasOverflow, handle);
                    }

                    handle = ScheduleSolveContacts(ref ctx, hasOverflow, true, handle);
                    handle = ScheduleGatherSoAVelocity(ref ctx, bodyCount, handle);
                }

                handle = ScheduleIntegratePositions(ref ctx, bodyCount, h, handle);

                if (hasContacts)
                {
                    handle = ScheduleScatterSoA(ref ctx, bodyCount, handle);
                    handle = ScheduleSolveContacts(ref ctx, hasOverflow, false, handle);
                    handle = ScheduleGatherSoAVelocity(ref ctx, bodyCount, handle);
                }
            }

            if (hasContacts)
            {
                handle = ScheduleScatterSoA(ref ctx, bodyCount, handle);
                handle = ScheduleRestitution(ref ctx, hasOverflow, handle);
                handle = ScheduleGatherSoAVelocity(ref ctx, bodyCount, handle);
            }

            handle = ScheduleFinalize(ref ctx, bodyCount, handle);

            return handle;
        }

        static JobHandle ScheduleIntegrateVelocities(
            ref PipelineContext ctx, int bodyCount, FP h, FP maxLinVel, FP maxAngVel, JobHandle dep)
        {
            var job = new IntegrateVelocitiesJob
            {
                Sims = ctx.BodySims,
                States = ctx.BodyStates,
                Sleeping = ctx.Sleeping,
                H = h,
                Gravity = ctx.Gravity,
                MaxLinVelSq = maxLinVel * maxLinVel,
                MaxAngVelSq = maxAngVel * maxAngVel,
                MaxLinVel = maxLinVel,
                MaxAngVel = maxAngVel,
            };
            return job.Schedule(bodyCount, BatchSize, dep);
        }

        static JobHandle ScheduleIntegratePositions(
            ref PipelineContext ctx, int bodyCount, FP h, JobHandle dep)
        {
            var job = new IntegratePositionsJob
            {
                States = ctx.BodyStates,
                Sleeping = ctx.Sleeping,
                H = h,
            };
            return job.Schedule(bodyCount, BatchSize, dep);
        }

        static JobHandle ScheduleFinalize(ref PipelineContext ctx, int bodyCount, JobHandle dep)
        {
            var job = new FinalizeBodyJob
            {
                Sims = ctx.BodySims,
                States = ctx.BodyStates,
                Sleeping = ctx.Sleeping,
            };
            return job.Schedule(bodyCount, BatchSize, dep);
        }

        static JobHandle ScheduleScatterSoA(ref PipelineContext ctx, int bodyCount, JobHandle dep)
        {
            var job = new ScatterSoAJob
            {
                States = ctx.BodyStates,
                VelocityX = ctx.SoA.VelocityX,
                VelocityY = ctx.SoA.VelocityY,
                AngularVel = ctx.SoA.AngularVel,
                Flags = ctx.SoA.Flags,
                DeltaPosX = ctx.SoA.DeltaPosX,
                DeltaPosY = ctx.SoA.DeltaPosY,
                DeltaRotC = ctx.SoA.DeltaRotC,
                DeltaRotS = ctx.SoA.DeltaRotS,
            };
            return job.Schedule(bodyCount, BatchSize, dep);
        }

        static JobHandle ScheduleGatherSoAVelocity(ref PipelineContext ctx, int bodyCount, JobHandle dep)
        {
            var job = new GatherSoAVelocityJob
            {
                VelocityX = ctx.SoA.VelocityX,
                VelocityY = ctx.SoA.VelocityY,
                AngularVel = ctx.SoA.AngularVel,
                States = ctx.BodyStates,
            };
            return job.Schedule(bodyCount, BatchSize, dep);
        }

        static JobHandle ScheduleWarmStart(ref PipelineContext ctx, bool hasOverflow, JobHandle dep)
        {
            var handle = dep;

            for (int c = 0; c < ctx.ActiveColorCount; c++)
            {
                int simdCount = ctx.ColorSimdCounts[c];
                if (simdCount == 0) continue;

                var job = new WarmStartSimdJob
                {
                    SoA = ctx.SoA,
                    Constraints = ctx.SimdConstraints.GetSubArray(ctx.ColorOffsets[c], simdCount),
                    ContactCount = ctx.ColorContactCounts[c],
                };
                handle = job.Schedule(simdCount, BatchSize, handle);
            }

            if (hasOverflow)
            {
                handle = ScheduleGatherSoAVelocity(ref ctx, ctx.AwakeBodyCount, handle);

                var overflowJob = new WarmStartOverflowJob
                {
                    Constraints = ctx.OverflowConstraints,
                    States = ctx.BodyStates,
                    Count = ctx.OverflowCount,
                };
                handle = overflowJob.Schedule(handle);

                handle = ScheduleScatterSoA(ref ctx, ctx.AwakeBodyCount, handle);
            }

            return handle;
        }

        static JobHandle ScheduleSolveContacts(ref PipelineContext ctx, bool hasOverflow, bool useBias, JobHandle dep)
        {
            var handle = dep;
            FPW4 invH = FPW4.Broadcast(ctx.InvH);
            FPW4 pushout = FPW4.Broadcast(ctx.RestitutionThreshold > FP.Zero
                ? ctx.RestitutionThreshold : (FP)3);

            for (int c = 0; c < ctx.ActiveColorCount; c++)
            {
                int simdCount = ctx.ColorSimdCounts[c];
                if (simdCount == 0) continue;

                var job = new SolveContactsSimdJob
                {
                    SoA = ctx.SoA,
                    Constraints = ctx.SimdConstraints.GetSubArray(ctx.ColorOffsets[c], simdCount),
                    ContactCount = ctx.ColorContactCounts[c],
                    InvH = invH,
                    Pushout = pushout,
                    UseBias = useBias ? (byte)1 : (byte)0,
                };
                handle = job.Schedule(simdCount, BatchSize, handle);
            }

            if (hasOverflow)
            {
                handle = ScheduleGatherSoAVelocity(ref ctx, ctx.AwakeBodyCount, handle);

                var overflowJob = new SolveOverflowJob
                {
                    Constraints = ctx.OverflowConstraints,
                    States = ctx.BodyStates,
                    Count = ctx.OverflowCount,
                    InvH = ctx.InvH,
                    Pushout = (FP)3,
                    UseBias = useBias ? (byte)1 : (byte)0,
                };
                handle = overflowJob.Schedule(handle);

                handle = ScheduleScatterSoA(ref ctx, ctx.AwakeBodyCount, handle);
            }

            return handle;
        }

        static JobHandle ScheduleRestitution(ref PipelineContext ctx, bool hasOverflow, JobHandle dep)
        {
            var handle = dep;
            FPW4 threshold = FPW4.Broadcast(ctx.RestitutionThreshold);

            for (int c = 0; c < ctx.ActiveColorCount; c++)
            {
                int simdCount = ctx.ColorSimdCounts[c];
                if (simdCount == 0) continue;

                var job = new ApplyRestitutionSimdJob
                {
                    SoA = ctx.SoA,
                    Constraints = ctx.SimdConstraints.GetSubArray(ctx.ColorOffsets[c], simdCount),
                    Threshold = threshold,
                };
                handle = job.Schedule(simdCount, BatchSize, handle);
            }

            if (hasOverflow)
            {
                handle = ScheduleGatherSoAVelocity(ref ctx, ctx.AwakeBodyCount, handle);

                var overflowJob = new ApplyOverflowRestitutionJob
                {
                    Constraints = ctx.OverflowConstraints,
                    States = ctx.BodyStates,
                    Count = ctx.OverflowCount,
                    Threshold = ctx.RestitutionThreshold,
                };
                handle = overflowJob.Schedule(handle);
            }

            return handle;
        }
    }
}
