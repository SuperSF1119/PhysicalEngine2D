using Unity.Burst;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Jobs;
using Box2DSharp.Common;

namespace FixedBox2DV3
{
    [BurstCompile]
    public struct IntegrateVelocitiesJob : IJobParallelFor
    {
        [ReadOnly] public NativeArray<BodySim> Sims;
        public NativeArray<BodyState> States;
        [ReadOnly] public NativeArray<byte> Sleeping;
        public FP H;
        public FVector2 Gravity;
        public FP MaxLinVelSq;
        public FP MaxAngVelSq;
        public FP MaxLinVel;
        public FP MaxAngVel;

        public void Execute(int i)
        {
            if (Sleeping[i] != 0) return;

            BodySim sim = Sims[i];
            BodyState st = States[i];

            FP linDamp = FP.One / (FP.One + H * sim.LinearDamping);
            FP angDamp = FP.One / (FP.One + H * sim.AngularDamping);

            FVector2 dv = B2Math.MulSV(H * sim.InvMass,
                B2Math.MulAdd(sim.Force, sim.Mass * sim.GravityScale, Gravity));
            FP dw = H * sim.InvInertia * sim.Torque;

            FVector2 v = B2Math.MulAdd(dv, linDamp, st.LinearVelocity);
            FP w = dw + angDamp * st.AngularVelocity;

            if (B2Math.Dot(v, v) > MaxLinVelSq)
            {
                FP len = v.Length();
                if (len > FP.Zero)
                    v = B2Math.MulSV(MaxLinVel / len, v);
            }

            if (w * w > MaxAngVelSq && !sim.AllowFastRotation)
            {
                FP absW = FP.Abs(w);
                if (absW > FP.Zero)
                    w *= MaxAngVel / absW;
            }

            st.LinearVelocity = v;
            st.AngularVelocity = w;
            States[i] = st;
        }
    }

    [BurstCompile]
    public struct IntegratePositionsJob : IJobParallelFor
    {
        public NativeArray<BodyState> States;
        [ReadOnly] public NativeArray<byte> Sleeping;
        public FP H;

        public void Execute(int i)
        {
            if (Sleeping[i] != 0) return;

            BodyState st = States[i];
            st.DeltaRotation = B2Math.IntegrateRotation(st.DeltaRotation, H * st.AngularVelocity);
            st.DeltaPosition = B2Math.MulAdd(st.DeltaPosition, H, st.LinearVelocity);
            States[i] = st;
        }
    }

    [BurstCompile]
    public struct FinalizeBodyJob : IJobParallelFor
    {
        public NativeArray<BodySim> Sims;
        public NativeArray<BodyState> States;
        [ReadOnly] public NativeArray<byte> Sleeping;

        public void Execute(int i)
        {
            BodySim sim = Sims[i];
            if (Sleeping[i] != 0)
            {
                sim.Force = FVector2.Zero;
                sim.Torque = FP.Zero;
                Sims[i] = sim;
                return;
            }

            BodyState st = States[i];

            sim.Center = B2Math.Add(sim.Center, st.DeltaPosition);
            sim.Transform.Q = B2Math.NormalizeRot(B2Math.MulRot(st.DeltaRotation, sim.Transform.Q));

            st.DeltaPosition = FVector2.Zero;
            st.DeltaRotation = Rot.Identity;

            sim.Transform.P = B2Math.Sub(sim.Center, B2Math.RotateVector(sim.Transform.Q, sim.LocalCenter));

            sim.Force = FVector2.Zero;
            sim.Torque = FP.Zero;
            sim.IsSpeedCapped = false;
            sim.IsFast = false;

            Sims[i] = sim;
            States[i] = st;
        }
    }
}
