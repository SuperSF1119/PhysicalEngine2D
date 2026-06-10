using System;
using System.Runtime.InteropServices;
using Box2DSharp.Common;
using Unity.Collections;

namespace FixedBox2DV3.Pipeline
{
    /// <summary>
    /// Blittable step context carrying all NativeArrays needed by pipeline jobs.
    /// Allocated once per frame by the platform adapter, consumed by PipelineScheduler,
    /// then disposed. Contains no managed references -- fully Burst-safe.
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct PipelineContext : IDisposable
    {
        // ── Body arrays (indexed by awake sim-index) ──
        public NativeArray<BodySim> BodySims;
        public NativeArray<BodyState> BodyStates;
        public NativeArray<byte> Sleeping;
        public int AwakeBodyCount;

        /// <summary>Maps awake sim-index back to the pool slot for scatter.</summary>
        public NativeArray<int> SimToSlot;

        // ── Contact arrays (indexed by active contact index) ──
        public NativeArray<int> ContactBodySimA;
        public NativeArray<int> ContactBodySimB;
        public NativeArray<int> ContactShapeSlotA;
        public NativeArray<int> ContactShapeSlotB;
        public NativeArray<Manifold> ContactManifolds;
        public NativeArray<ContactSimFlags> ContactFlags;
        public NativeArray<FP> ContactFriction;
        public NativeArray<FP> ContactRestitution;
        public NativeArray<FP> ContactInvMassA;
        public NativeArray<FP> ContactInvIA;
        public NativeArray<FP> ContactInvMassB;
        public NativeArray<FP> ContactInvIB;
        public int ActiveContactCount;

        // ── Constraint data (built by ConstraintBuilder) ──
        public NativeArray<ContactConstraintFPW4> SimdConstraints;
        public NativeArray<int> ColorOffsets;
        public NativeArray<int> ColorSimdCounts;
        public NativeArray<int> ColorContactCounts;
        public int ActiveColorCount;

        /// <summary>
        /// Blittable overflow constraint for contacts that exceed graph color limit.
        /// Replaces the managed ContactConstraint class.
        /// </summary>
        public NativeArray<ContactConstraintScalar> OverflowConstraints;
        public int OverflowCount;

        // ── SoA body state for SIMD contact solve ──
        public BodyStateSoA SoA;

        // ── Step parameters ──
        public FVector2 Gravity;
        public FP Dt;
        public FP InvDt;
        public FP H;
        public FP InvH;
        public int SubStepCount;
        public Softness ContactSoftness;
        public Softness StaticSoftness;
        public FP MaxLinearVelocity;
        public FP RestitutionThreshold;
        public byte EnableWarmStarting;

        public void Dispose()
        {
            SafeDispose(ref BodySims);
            SafeDispose(ref BodyStates);
            SafeDispose(ref Sleeping);
            SafeDispose(ref SimToSlot);
            SafeDispose(ref ContactBodySimA);
            SafeDispose(ref ContactBodySimB);
            SafeDispose(ref ContactShapeSlotA);
            SafeDispose(ref ContactShapeSlotB);
            SafeDispose(ref ContactManifolds);
            SafeDispose(ref ContactFlags);
            SafeDispose(ref ContactFriction);
            SafeDispose(ref ContactRestitution);
            SafeDispose(ref ContactInvMassA);
            SafeDispose(ref ContactInvIA);
            SafeDispose(ref ContactInvMassB);
            SafeDispose(ref ContactInvIB);
            SafeDispose(ref SimdConstraints);
            SafeDispose(ref ColorOffsets);
            SafeDispose(ref ColorSimdCounts);
            SafeDispose(ref ColorContactCounts);
            SafeDispose(ref OverflowConstraints);
            SoA.Dispose();
        }

        static void SafeDispose<T>(ref NativeArray<T> arr) where T : struct
        {
            if (arr.IsCreated) arr.Dispose();
            arr = default;
        }
    }

    /// <summary>
    /// Blittable scalar contact constraint replacing the managed ContactConstraint class.
    /// Used for overflow contacts that cannot fit into graph colors.
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct ContactConstraintScalar
    {
        public int IndexA, IndexB;
        public ContactConstraintPoint Point1, Point2;
        public FVector2 Normal;
        public FP InvMassA, InvMassB, InvIA, InvIB;
        public FP Friction, Restitution;
        public Softness Softness;
        public int PointCount;
    }
}
