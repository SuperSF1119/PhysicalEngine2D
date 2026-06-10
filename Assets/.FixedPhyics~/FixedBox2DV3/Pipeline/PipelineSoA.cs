using Box2DSharp.Common;
using Unity.Burst;
using Unity.Collections;

namespace FixedBox2DV3.Pipeline
{
    /// <summary>
    /// Burst-compatible AoS &lt;-&gt; SoA scatter/gather for body state.
    /// Replaces PhysicsParallel.ScatterAoSToSoA / GatherSoAVelToAoS.
    /// </summary>
    [BurstCompile]
    public static class PipelineSoA
    {
        /// <summary>
        /// Scatter AoS BodyState array into SoA layout for SIMD contact solver.
        /// </summary>
        [BurstCompile]
        public static void ScatterAoSToSoA(
            ref NativeArray<BodyState> states, int count, ref BodyStateSoA soa)
        {
            for (int i = 0; i < count; i++)
            {
                var s = states[i];
                soa.VelocityX[i] = s.LinearVelocity.X.RawValue;
                soa.VelocityY[i] = s.LinearVelocity.Y.RawValue;
                soa.AngularVel[i] = s.AngularVelocity.RawValue;
                soa.Flags[i] = s.Flags;
                soa.DeltaPosX[i] = s.DeltaPosition.X.RawValue;
                soa.DeltaPosY[i] = s.DeltaPosition.Y.RawValue;
                soa.DeltaRotC[i] = s.DeltaRotation.C.RawValue;
                soa.DeltaRotS[i] = s.DeltaRotation.S.RawValue;
            }
        }

        /// <summary>
        /// Gather velocity data from SoA back into AoS BodyState.
        /// Only writes LinearVelocity + AngularVelocity (not delta position/rotation).
        /// </summary>
        [BurstCompile]
        public static void GatherSoAVelToAoS(
            ref BodyStateSoA soa, ref NativeArray<BodyState> states, int count)
        {
            for (int i = 0; i < count; i++)
            {
                var s = states[i];
                s.LinearVelocity = new FVector2(
                    FP.FromRaw(soa.VelocityX[i]),
                    FP.FromRaw(soa.VelocityY[i]));
                s.AngularVelocity = FP.FromRaw(soa.AngularVel[i]);
                states[i] = s;
            }
        }

        /// <summary>
        /// Full gather: SoA back into AoS including delta position/rotation.
        /// </summary>
        [BurstCompile]
        public static void GatherSoAFullToAoS(
            ref BodyStateSoA soa, ref NativeArray<BodyState> states, int count)
        {
            for (int i = 0; i < count; i++)
            {
                states[i] = new BodyState(
                    new FVector2(FP.FromRaw(soa.VelocityX[i]), FP.FromRaw(soa.VelocityY[i])),
                    FP.FromRaw(soa.AngularVel[i]),
                    soa.Flags[i],
                    new FVector2(FP.FromRaw(soa.DeltaPosX[i]), FP.FromRaw(soa.DeltaPosY[i])),
                    new Rot(FP.FromRaw(soa.DeltaRotC[i]), FP.FromRaw(soa.DeltaRotS[i])));
            }
        }
    }
}
