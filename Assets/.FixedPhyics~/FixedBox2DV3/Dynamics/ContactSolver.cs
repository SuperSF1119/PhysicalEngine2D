using System;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Unity.Collections;
using Unity.Mathematics;
using Box2DSharp.Common;
using FixedBox2DV3.Simd;

namespace FixedBox2DV3
{
    [StructLayout(LayoutKind.Sequential)]
    public struct ContactConstraintPoint
    {
        public FVector2 AnchorA, AnchorB;
        public FP BaseSeparation, RelativeVelocity;
        public FP NormalImpulse, TangentImpulse, MaxNormalImpulse;
        public FP NormalMass, TangentMass;
    }

    public class ContactConstraint
    {
        public int IndexA, IndexB;
        public ContactConstraintPoint Point1, Point2;
        public FVector2 Normal;
        public FP InvMassA, InvMassB, InvIA, InvIB;
        public FP Friction, Restitution;
        public Softness Softness;
        public int PointCount;

        public Span<ContactConstraintPoint> Points
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => MemoryMarshal.CreateSpan(ref Point1, 2);
        }
    }

    /// <summary>
    /// 4-wide FP constraint (replaces 8-wide float ContactConstraintSIMD).
    /// Soft contact constraints with sub-stepping support.
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct ContactConstraintFPW4
    {
        public int4 IndexA, IndexB;
        public FPW4 InvMassA, InvMassB, InvIA, InvIB;
        public FVec2W4 Normal;
        public FPW4 Friction;
        public FPW4 BiasRate, MassScale, ImpulseScale;
        // Point 1
        public FVec2W4 AnchorA1, AnchorB1;
        public FPW4 NormalMass1, TangentMass1, BaseSeparation1;
        public FPW4 NormalImpulse1, TangentImpulse1, MaxNormalImpulse1;
        // Point 2
        public FVec2W4 AnchorA2, AnchorB2;
        public FPW4 NormalMass2, TangentMass2, BaseSeparation2;
        public FPW4 NormalImpulse2, TangentImpulse2, MaxNormalImpulse2;
        public FPW4 Restitution;
        public FPW4 RelativeVelocity1, RelativeVelocity2;
    }

    /// <summary>
    /// 4-wide body state for gather/scatter.
    /// </summary>
    public struct BodyStateFPW4
    {
        public FVec2W4 V;  // Linear velocity
        public FPW4 W;     // Angular velocity
        public FVec2W4 Dp;  // Delta position
        public FRotW4 Dq;  // Delta rotation
    }

    /// <summary>
    /// Minimal world interface for contact solver.
    /// </summary>
    public interface IContactSolverWorld
    {
        FP ContactPushOutVelocity { get; }
        FP RestitutionThreshold { get; }
        bool EnableWarmStarting { get; }
    }

    /// <summary>
    /// Context for contact solver. Must provide States (AoS) for overflow and StatesSoA for SIMD.
    /// </summary>
    public ref struct ContactSolverContext
    {
        public IContactSolverWorld World;
        public ConstraintGraph Graph;
        public Span<BodyState> States;
        public BodyStateSoA StatesSoA;
        public Memory<ContactSim> Contacts;
        public ContactConstraintFPW4[] SimdContactConstraints;
        public FP InvH;
        public Softness ContactSoftness, StaticSoftness;
    }

    /// <summary>
    /// FPW4 contact solver for Box2D v3 fixed-point port.
    /// 4-wide SIMD (replaces 8-wide float).
    /// </summary>
    public static class ContactSolver
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        static FPW4 ZeroW() => FPW4.Zero;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        static FPW4 SplatW(FP scalar) => FPW4.Broadcast(scalar);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        static FPW4 MulAddW(FPW4 a, FPW4 b, FPW4 c) => FPW4.Add(a, FPW4.Mul(b, c));

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        static FPW4 MulSubW(FPW4 a, FPW4 b, FPW4 c) => FPW4.Sub(a, FPW4.Mul(b, c));

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        static FPW4 OrW(FPW4 a, FPW4 b) => FPW4.Or(a, b);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        static FPW4 GreaterThanW(FPW4 a, FPW4 b) => FPW4.CmpGt(a, b);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        static FPW4 EqualsW(FPW4 a, FPW4 b) => FPW4.CmpEq(a, b);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        static FPW4 BlendW(FPW4 a, FPW4 b, FPW4 mask) => FPW4.Blend(a, b, mask);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        static FPW4 DotW(FVec2W4 a, FVec2W4 b) => FVec2W4.Dot(a, b);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        static FPW4 CrossW(FVec2W4 a, FVec2W4 b) => FVec2W4.Cross(a, b);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        static FVec2W4 RotateVectorW(FRotW4 q, FVec2W4 v) => FRotW4.RotateVector(q, v);

        /// <summary>
        /// Gather 4 body states from SoA arrays by indices.
        /// NullIndex lanes get identity (zero velocity, unit rotation).
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static BodyStateFPW4 GatherBodies_FP(in BodyStateSoA states, int4 indices)
        {
            long Zero = 0;
            long OneRaw = FP.One.RawValue;

            var body = new BodyStateFPW4();
            body.V.X = new FPW4(
                FP.FromRaw(indices.x == Core.NullIndex ? Zero : states.VelocityX[indices.x]),
                FP.FromRaw(indices.y == Core.NullIndex ? Zero : states.VelocityX[indices.y]),
                FP.FromRaw(indices.z == Core.NullIndex ? Zero : states.VelocityX[indices.z]),
                FP.FromRaw(indices.w == Core.NullIndex ? Zero : states.VelocityX[indices.w]));
            body.V.Y = new FPW4(
                FP.FromRaw(indices.x == Core.NullIndex ? Zero : states.VelocityY[indices.x]),
                FP.FromRaw(indices.y == Core.NullIndex ? Zero : states.VelocityY[indices.y]),
                FP.FromRaw(indices.z == Core.NullIndex ? Zero : states.VelocityY[indices.z]),
                FP.FromRaw(indices.w == Core.NullIndex ? Zero : states.VelocityY[indices.w]));
            body.W = new FPW4(
                FP.FromRaw(indices.x == Core.NullIndex ? Zero : states.AngularVel[indices.x]),
                FP.FromRaw(indices.y == Core.NullIndex ? Zero : states.AngularVel[indices.y]),
                FP.FromRaw(indices.z == Core.NullIndex ? Zero : states.AngularVel[indices.z]),
                FP.FromRaw(indices.w == Core.NullIndex ? Zero : states.AngularVel[indices.w]));
            body.Dp.X = new FPW4(
                FP.FromRaw(indices.x == Core.NullIndex ? Zero : states.DeltaPosX[indices.x]),
                FP.FromRaw(indices.y == Core.NullIndex ? Zero : states.DeltaPosX[indices.y]),
                FP.FromRaw(indices.z == Core.NullIndex ? Zero : states.DeltaPosX[indices.z]),
                FP.FromRaw(indices.w == Core.NullIndex ? Zero : states.DeltaPosX[indices.w]));
            body.Dp.Y = new FPW4(
                FP.FromRaw(indices.x == Core.NullIndex ? Zero : states.DeltaPosY[indices.x]),
                FP.FromRaw(indices.y == Core.NullIndex ? Zero : states.DeltaPosY[indices.y]),
                FP.FromRaw(indices.z == Core.NullIndex ? Zero : states.DeltaPosY[indices.z]),
                FP.FromRaw(indices.w == Core.NullIndex ? Zero : states.DeltaPosY[indices.w]));
            body.Dq.C = new FPW4(
                FP.FromRaw(indices.x == Core.NullIndex ? OneRaw : states.DeltaRotC[indices.x]),
                FP.FromRaw(indices.y == Core.NullIndex ? OneRaw : states.DeltaRotC[indices.y]),
                FP.FromRaw(indices.z == Core.NullIndex ? OneRaw : states.DeltaRotC[indices.z]),
                FP.FromRaw(indices.w == Core.NullIndex ? OneRaw : states.DeltaRotC[indices.w]));
            body.Dq.S = new FPW4(
                FP.FromRaw(indices.x == Core.NullIndex ? Zero : states.DeltaRotS[indices.x]),
                FP.FromRaw(indices.y == Core.NullIndex ? Zero : states.DeltaRotS[indices.y]),
                FP.FromRaw(indices.z == Core.NullIndex ? Zero : states.DeltaRotS[indices.z]),
                FP.FromRaw(indices.w == Core.NullIndex ? Zero : states.DeltaRotS[indices.w]));

            return body;
        }

        /// <summary>
        /// Scatter 4 body states back to SoA arrays.
        /// Skips NullIndex lanes.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void ScatterBodies_FP(ref BodyStateSoA states, int4 indices, in BodyStateFPW4 body)
        {
            if (indices.x != Core.NullIndex)
            {
                states.VelocityX[indices.x] = body.V.X[0].RawValue;
                states.VelocityY[indices.x] = body.V.Y[0].RawValue;
                states.AngularVel[indices.x] = body.W[0].RawValue;
            }
            if (indices.y != Core.NullIndex)
            {
                states.VelocityX[indices.y] = body.V.X[1].RawValue;
                states.VelocityY[indices.y] = body.V.Y[1].RawValue;
                states.AngularVel[indices.y] = body.W[1].RawValue;
            }
            if (indices.z != Core.NullIndex)
            {
                states.VelocityX[indices.z] = body.V.X[2].RawValue;
                states.VelocityY[indices.z] = body.V.Y[2].RawValue;
                states.AngularVel[indices.z] = body.W[2].RawValue;
            }
            if (indices.w != Core.NullIndex)
            {
                states.VelocityX[indices.w] = body.V.X[3].RawValue;
                states.VelocityY[indices.w] = body.V.Y[3].RawValue;
                states.AngularVel[indices.w] = body.W[3].RawValue;
            }
        }

        public static void PrepareOverflowContacts(in ContactSolverContext context)
        {
            var graph = context.Graph;
            ref GraphColor color = ref graph.Colors[Core.OverflowIndex];
            Span<ContactConstraint> constraints = color.OverflowConstraints.Span;
            int contactCount = color.Contacts.Count;
            Span<ContactSim> contacts = color.Contacts;
            var awakeStates = context.States;
            var world = context.World;

            Softness contactSoftness = context.ContactSoftness;
            Softness staticSoftness = context.StaticSoftness;
            FP warmStartScale = world.EnableWarmStarting ? FP.One : FP.Zero;

            for (int i = 0; i < contactCount; ++i)
            {
                ContactSim contactSim = contacts[i];
                ref Manifold manifold = ref contactSim.Manifold;
                int pointCount = manifold.PointCount;

                Debug.Assert(0 < pointCount && pointCount <= 2);

                int indexA = contactSim.BodySimIndexA;
                int indexB = contactSim.BodySimIndexB;

                ref ContactConstraint constraint = ref constraints[i];
                constraint.IndexA = indexA;
                constraint.IndexB = indexB;
                constraint.Normal = manifold.Normal;
                constraint.Friction = contactSim.Friction;
                constraint.Restitution = contactSim.Restitution;
                constraint.PointCount = pointCount;

                FVector2 vA = FVector2.Zero;
                FP wA = FP.Zero;
                FP mA = contactSim.InvMassA;
                FP iA = contactSim.InvIA;
                if (indexA != Core.NullIndex)
                {
                    ref BodyState stateA = ref awakeStates[indexA];
                    vA = stateA.LinearVelocity;
                    wA = stateA.AngularVelocity;
                }

                FVector2 vB = FVector2.Zero;
                FP wB = FP.Zero;
                FP mB = contactSim.InvMassB;
                FP iB = contactSim.InvIB;
                if (indexB != Core.NullIndex)
                {
                    ref BodyState stateB = ref awakeStates[indexB];
                    vB = stateB.LinearVelocity;
                    wB = stateB.AngularVelocity;
                }

                constraint.Softness = (indexA == Core.NullIndex || indexB == Core.NullIndex) ? staticSoftness : contactSoftness;
                constraint.InvMassA = mA;
                constraint.InvIA = iA;
                constraint.InvMassB = mB;
                constraint.InvIB = iB;

                FVector2 normal = constraint.Normal;
                FVector2 tangent = B2Math.RightPerp(constraint.Normal);

                for (int j = 0; j < pointCount; ++j)
                {
                    ref ManifoldPoint mp = ref manifold.Points[j];
                    ref ContactConstraintPoint cp = ref constraint.Points[j];

                    cp.NormalImpulse = warmStartScale * mp.NormalImpulse;
                    cp.TangentImpulse = warmStartScale * mp.TangentImpulse;
                    cp.MaxNormalImpulse = FP.Zero;

                    FVector2 rA = mp.AnchorA;
                    FVector2 rB = mp.AnchorB;
                    cp.AnchorA = rA;
                    cp.AnchorB = rB;
                    cp.BaseSeparation = mp.Separation - B2Math.Dot(B2Math.Sub(rB, rA), normal);

                    FP rnA = B2Math.Cross(rA, normal);
                    FP rnB = B2Math.Cross(rB, normal);
                    FP kNormal = mA + mB + iA * rnA * rnA + iB * rnB * rnB;
                    cp.NormalMass = kNormal > FP.Zero ? FP.One / kNormal : FP.Zero;

                    FP rtA = B2Math.Cross(rA, tangent);
                    FP rtB = B2Math.Cross(rB, tangent);
                    FP kTangent = mA + mB + iA * rtA * rtA + iB * rtB * rtB;
                    cp.TangentMass = kTangent > FP.Zero ? FP.One / kTangent : FP.Zero;

                    FVector2 vrA = B2Math.Add(vA, B2Math.CrossSV(wA, rA));
                    FVector2 vrB = B2Math.Add(vB, B2Math.CrossSV(wB, rB));
                    cp.RelativeVelocity = B2Math.Dot(normal, B2Math.Sub(vrB, vrA));
                }
            }
        }

        public static void WarmStartOverflowContacts(in ContactSolverContext context)
        {
            var graph = context.Graph;
            GraphColor color = graph.Colors[Core.OverflowIndex];
            Span<ContactConstraint> constraints = color.OverflowConstraints.Span;
            int contactCount = color.Contacts.Count;
            Span<BodyState> states = context.States;

            BodyState dummyState = BodyState.Identity;

            for (int i = 0; i < contactCount; ++i)
            {
                ref ContactConstraint constraint = ref constraints[i];
                int indexA = constraint.IndexA;
                int indexB = constraint.IndexB;

                ref BodyState stateA = ref indexA == Core.NullIndex ? ref dummyState : ref states[indexA];
                ref BodyState stateB = ref indexB == Core.NullIndex ? ref dummyState : ref states[indexB];

                FVector2 vA = stateA.LinearVelocity;
                FP wA = stateA.AngularVelocity;
                FVector2 vB = stateB.LinearVelocity;
                FP wB = stateB.AngularVelocity;

                FP mA = constraint.InvMassA;
                FP iA = constraint.InvIA;
                FP mB = constraint.InvMassB;
                FP iB = constraint.InvIB;

                FVector2 normal = constraint.Normal;
                FVector2 tangent = B2Math.RightPerp(constraint.Normal);
                int pointCount = constraint.PointCount;

                for (int j = 0; j < pointCount; ++j)
                {
                    ref ContactConstraintPoint cp = ref constraint.Points[j];
                    FVector2 rA = cp.AnchorA;
                    FVector2 rB = cp.AnchorB;

                    FVector2 P = B2Math.Add(B2Math.MulSV(cp.NormalImpulse, normal), B2Math.MulSV(cp.TangentImpulse, tangent));
                    wA -= iA * B2Math.Cross(rA, P);
                    vA = B2Math.MulSub(vA, mA, P);
                    wB += iB * B2Math.Cross(rB, P);
                    vB = B2Math.MulAdd(vB, mB, P);
                }

                stateA.LinearVelocity = vA;
                stateA.AngularVelocity = wA;
                stateB.LinearVelocity = vB;
                stateB.AngularVelocity = wB;
            }
        }

        public static void SolveOverflowContacts(in ContactSolverContext context, bool useBias)
        {
            var graph = context.Graph;
            ref GraphColor color = ref graph.Colors[Core.OverflowIndex];
            Span<ContactConstraint> constraints = color.OverflowConstraints.Span;
            int contactCount = color.Contacts.Count;
            Span<BodyState> states = context.States;

            FP inv_h = context.InvH;
            FP pushout = context.World.ContactPushOutVelocity;

            BodyState dummyState = BodyState.Identity;

            for (int i = 0; i < contactCount; ++i)
            {
                ref ContactConstraint constraint = ref constraints[i];
                FP mA = constraint.InvMassA;
                FP iA = constraint.InvIA;
                FP mB = constraint.InvMassB;
                FP iB = constraint.InvIB;

                ref BodyState stateA = ref constraint.IndexA == Core.NullIndex ? ref dummyState : ref states[constraint.IndexA];
                FVector2 vA = stateA.LinearVelocity;
                FP wA = stateA.AngularVelocity;
                Rot dqA = stateA.DeltaRotation;

                ref BodyState stateB = ref constraint.IndexB == Core.NullIndex ? ref dummyState : ref states[constraint.IndexB];
                FVector2 vB = stateB.LinearVelocity;
                FP wB = stateB.AngularVelocity;
                Rot dqB = stateB.DeltaRotation;

                FVector2 dp = B2Math.Sub(stateB.DeltaPosition, stateA.DeltaPosition);

                FVector2 normal = constraint.Normal;
                FVector2 tangent = B2Math.RightPerp(normal);
                FP friction = constraint.Friction;
                Softness softness = constraint.Softness;
                int pointCount = constraint.PointCount;

                for (int j = 0; j < pointCount; ++j)
                {
                    ref ContactConstraintPoint cp = ref constraint.Points[j];
                    FVector2 ds = B2Math.Add(dp, B2Math.Sub(B2Math.RotateVector(dqB, cp.AnchorB), B2Math.RotateVector(dqA, cp.AnchorA)));
                    FP s = B2Math.Dot(ds, normal) + cp.BaseSeparation;

                    FP velocityBias = FP.Zero;
                    FP massScale = FP.One;
                    FP impulseScale = FP.Zero;
                    if (s > FP.Zero)
                    {
                        velocityBias = s * inv_h;
                    }
                    else if (useBias)
                    {
                        velocityBias = FP.Max(softness.BiasRate * s, -pushout);
                        massScale = softness.MassScale;
                        impulseScale = softness.ImpulseScale;
                    }

                    FVector2 rA = cp.AnchorA;
                    FVector2 rB = cp.AnchorB;

                    FVector2 vrA = B2Math.Add(vA, B2Math.CrossSV(wA, rA));
                    FVector2 vrB = B2Math.Add(vB, B2Math.CrossSV(wB, rB));
                    FP vn = B2Math.Dot(B2Math.Sub(vrB, vrA), normal);

                    FP impulse = -cp.NormalMass * massScale * (vn + velocityBias) - impulseScale * cp.NormalImpulse;
                    FP newImpulse = FP.Max(cp.NormalImpulse + impulse, FP.Zero);
                    impulse = newImpulse - cp.NormalImpulse;
                    cp.NormalImpulse = newImpulse;
                    cp.MaxNormalImpulse = FP.Max(cp.MaxNormalImpulse, impulse);

                    FVector2 P = B2Math.MulSV(impulse, normal);
                    vA = B2Math.MulSub(vA, mA, P);
                    wA -= iA * B2Math.Cross(rA, P);
                    vB = B2Math.MulAdd(vB, mB, P);
                    wB += iB * B2Math.Cross(rB, P);
                }

                for (int j = 0; j < pointCount; ++j)
                {
                    ref ContactConstraintPoint cp = ref constraint.Points[j];
                    FVector2 rA = cp.AnchorA;
                    FVector2 rB = cp.AnchorB;

                    FVector2 vrB = B2Math.Add(vB, B2Math.CrossSV(wB, rB));
                    FVector2 vrA = B2Math.Add(vA, B2Math.CrossSV(wA, rA));
                    FP vt = B2Math.Dot(B2Math.Sub(vrB, vrA), tangent);

                    FP impulse = cp.TangentMass * (-vt);
                    FP maxFriction = friction * cp.NormalImpulse;
                    FP newImpulse = FMath.Clamp(cp.TangentImpulse + impulse, -maxFriction, maxFriction);
                    impulse = newImpulse - cp.TangentImpulse;
                    cp.TangentImpulse = newImpulse;

                    FVector2 P = B2Math.MulSV(impulse, tangent);
                    vA = B2Math.MulSub(vA, mA, P);
                    wA -= iA * B2Math.Cross(rA, P);
                    vB = B2Math.MulAdd(vB, mB, P);
                    wB += iB * B2Math.Cross(rB, P);
                }

                stateA.LinearVelocity = vA;
                stateA.AngularVelocity = wA;
                stateB.LinearVelocity = vB;
                stateB.AngularVelocity = wB;
            }
        }

        public static void ApplyOverflowRestitution(in ContactSolverContext context)
        {
            var graph = context.Graph;
            ref GraphColor color = ref graph.Colors[Core.OverflowIndex];
            Span<ContactConstraint> constraints = color.OverflowConstraints.Span;
            int contactCount = color.Contacts.Count;
            Span<BodyState> states = context.States;

            FP threshold = context.World.RestitutionThreshold;
            BodyState dummyState = BodyState.Identity;

            for (int i = 0; i < contactCount; ++i)
            {
                ref ContactConstraint constraint = ref constraints[i];
                FP restitution = constraint.Restitution;
                if (restitution == FP.Zero) continue;

                FP mA = constraint.InvMassA;
                FP iA = constraint.InvIA;
                FP mB = constraint.InvMassB;
                FP iB = constraint.InvIB;

                ref BodyState stateA = ref constraint.IndexA == Core.NullIndex ? ref dummyState : ref states[constraint.IndexA];
                FVector2 vA = stateA.LinearVelocity;
                FP wA = stateA.AngularVelocity;

                ref BodyState stateB = ref constraint.IndexB == Core.NullIndex ? ref dummyState : ref states[constraint.IndexB];
                FVector2 vB = stateB.LinearVelocity;
                FP wB = stateB.AngularVelocity;

                FVector2 normal = constraint.Normal;
                int pointCount = constraint.PointCount;

                for (int j = 0; j < pointCount; ++j)
                {
                    ref ContactConstraintPoint cp = ref constraint.Points[j];
                    if (cp.RelativeVelocity > -threshold || cp.MaxNormalImpulse == FP.Zero) continue;

                    FVector2 rA = cp.AnchorA;
                    FVector2 rB = cp.AnchorB;

                    FVector2 vrB = B2Math.Add(vB, B2Math.CrossSV(wB, rB));
                    FVector2 vrA = B2Math.Add(vA, B2Math.CrossSV(wA, rA));
                    FP vn = B2Math.Dot(B2Math.Sub(vrB, vrA), normal);

                    FP impulse = -cp.NormalMass * (vn + restitution * cp.RelativeVelocity);
                    FP newImpulse = FP.Max(cp.NormalImpulse + impulse, FP.Zero);
                    impulse = newImpulse - cp.NormalImpulse;
                    cp.NormalImpulse = newImpulse;
                    cp.MaxNormalImpulse = FP.Max(cp.MaxNormalImpulse, impulse);

                    FVector2 P = B2Math.MulSV(impulse, normal);
                    vA = B2Math.MulSub(vA, mA, P);
                    wA -= iA * B2Math.Cross(rA, P);
                    vB = B2Math.MulAdd(vB, mB, P);
                    wB += iB * B2Math.Cross(rB, P);
                }

                stateA.LinearVelocity = vA;
                stateA.AngularVelocity = wA;
                stateB.LinearVelocity = vB;
                stateB.AngularVelocity = wB;
            }
        }

        public static void StoreOverflowImpulses(in ContactSolverContext context)
        {
            var graph = context.Graph;
            ref GraphColor color = ref graph.Colors[Core.OverflowIndex];
            Span<ContactConstraint> constraints = color.OverflowConstraints.Span;
            Span<ContactSim> contacts = color.Contacts.Data;
            int contactCount = color.Contacts.Count;

            for (int i = 0; i < contactCount; ++i)
            {
                ref ContactConstraint constraint = ref constraints[i];
                ref ContactSim contact = ref contacts[i];
                ref Manifold manifold = ref contact.Manifold;
                int pointCount = manifold.PointCount;

                for (int j = 0; j < pointCount; ++j)
                {
                    manifold.Points[j].NormalImpulse = constraint.Points[j].NormalImpulse;
                    manifold.Points[j].TangentImpulse = constraint.Points[j].TangentImpulse;
                    manifold.Points[j].MaxNormalImpulse = constraint.Points[j].MaxNormalImpulse;
                    manifold.Points[j].NormalVelocity = constraint.Points[j].RelativeVelocity;
                }
            }
        }

        public static void PrepareContactsTask(int startIndex, int endIndex, ContactSolverContext context)
        {
            var contacts = context.Contacts;
            var constraints = context.SimdContactConstraints;
            var awakeStates = context.States;
            var world = context.World;

            Softness contactSoftness = context.ContactSoftness;
            Softness staticSoftness = context.StaticSoftness;
            FP warmStartScale = world.EnableWarmStarting ? FP.One : FP.Zero;

            Span<FP> InvMassA = stackalloc FP[Core.SimdWidth];
            Span<FP> InvMassB = stackalloc FP[Core.SimdWidth];
            Span<FP> InvIA = stackalloc FP[Core.SimdWidth];
            Span<FP> InvIB = stackalloc FP[Core.SimdWidth];
            Span<FP> NormalX = stackalloc FP[Core.SimdWidth];
            Span<FP> NormalY = stackalloc FP[Core.SimdWidth];
            Span<FP> Friction = stackalloc FP[Core.SimdWidth];
            Span<FP> BiasRate = stackalloc FP[Core.SimdWidth];
            Span<FP> MassScale = stackalloc FP[Core.SimdWidth];
            Span<FP> ImpulseScale = stackalloc FP[Core.SimdWidth];
            Span<FP> AnchorA1X = stackalloc FP[Core.SimdWidth];
            Span<FP> AnchorA1Y = stackalloc FP[Core.SimdWidth];
            Span<FP> AnchorB1X = stackalloc FP[Core.SimdWidth];
            Span<FP> AnchorB1Y = stackalloc FP[Core.SimdWidth];
            Span<FP> BaseSeparation1 = stackalloc FP[Core.SimdWidth];
            Span<FP> NormalImpulse1 = stackalloc FP[Core.SimdWidth];
            Span<FP> TangentImpulse1 = stackalloc FP[Core.SimdWidth];
            Span<FP> MaxNormalImpulse1 = stackalloc FP[Core.SimdWidth];
            Span<FP> NormalMass1 = stackalloc FP[Core.SimdWidth];
            Span<FP> TangentMass1 = stackalloc FP[Core.SimdWidth];
            Span<FP> AnchorA2X = stackalloc FP[Core.SimdWidth];
            Span<FP> AnchorA2Y = stackalloc FP[Core.SimdWidth];
            Span<FP> AnchorB2X = stackalloc FP[Core.SimdWidth];
            Span<FP> AnchorB2Y = stackalloc FP[Core.SimdWidth];
            Span<FP> BaseSeparation2 = stackalloc FP[Core.SimdWidth];
            Span<FP> NormalImpulse2 = stackalloc FP[Core.SimdWidth];
            Span<FP> TangentImpulse2 = stackalloc FP[Core.SimdWidth];
            Span<FP> MaxNormalImpulse2 = stackalloc FP[Core.SimdWidth];
            Span<FP> NormalMass2 = stackalloc FP[Core.SimdWidth];
            Span<FP> TangentMass2 = stackalloc FP[Core.SimdWidth];
            Span<FP> Restitution = stackalloc FP[Core.SimdWidth];
            Span<FP> RelativeVelocity1 = stackalloc FP[Core.SimdWidth];
            Span<FP> RelativeVelocity2 = stackalloc FP[Core.SimdWidth];
            Span<int> IndexA = stackalloc int[Core.SimdWidth];
            Span<int> IndexB = stackalloc int[Core.SimdWidth];

            for (int i = startIndex; i < endIndex; ++i)
            {
                ref ContactConstraintFPW4 constraint = ref constraints[i];
                for (int j = 0; j < Core.SimdWidth; ++j)
                {
                    ContactSim contactSim = contacts.Span[Core.SimdWidth * i + j];

                    if (contactSim != null!)
                    {
                        ref Manifold manifold = ref contactSim.Manifold;
                        int indexA = contactSim.BodySimIndexA;
                        int indexB = contactSim.BodySimIndexB;

                        IndexA[j] = indexA;
                        IndexB[j] = indexB;

                        FVector2 vA = FVector2.Zero;
                        FP wA = FP.Zero;
                        FP mA = contactSim.InvMassA;
                        FP iA = contactSim.InvIA;
                        if (indexA != Core.NullIndex)
                        {
                            ref BodyState stateA = ref awakeStates[indexA];
                            vA = stateA.LinearVelocity;
                            wA = stateA.AngularVelocity;
                        }

                        FVector2 vB = FVector2.Zero;
                        FP wB = FP.Zero;
                        FP mB = contactSim.InvMassB;
                        FP iB = contactSim.InvIB;
                        if (indexB != Core.NullIndex)
                        {
                            ref BodyState stateB = ref awakeStates[indexB];
                            vB = stateB.LinearVelocity;
                            wB = stateB.AngularVelocity;
                        }

                        InvMassA[j] = mA;
                        InvMassB[j] = mB;
                        InvIA[j] = iA;
                        InvIB[j] = iB;

                        Softness soft = (indexA == Core.NullIndex || indexB == Core.NullIndex) ? staticSoftness : contactSoftness;
                        FVector2 normal = manifold.Normal;
                        NormalX[j] = normal.X;
                        NormalY[j] = normal.Y;
                        Friction[j] = contactSim.Friction;
                        Restitution[j] = contactSim.Restitution;
                        BiasRate[j] = soft.BiasRate;
                        MassScale[j] = soft.MassScale;
                        ImpulseScale[j] = soft.ImpulseScale;

                        FVector2 tangent = B2Math.RightPerp(normal);

                        ref ManifoldPoint mp = ref manifold.Points[0];
                        FVector2 rA = mp.AnchorA;
                        FVector2 rB = mp.AnchorB;
                        AnchorA1X[j] = rA.X;
                        AnchorA1Y[j] = rA.Y;
                        AnchorB1X[j] = rB.X;
                        AnchorB1Y[j] = rB.Y;
                        BaseSeparation1[j] = mp.Separation - B2Math.Dot(B2Math.Sub(rB, rA), normal);
                        NormalImpulse1[j] = warmStartScale * mp.NormalImpulse;
                        TangentImpulse1[j] = warmStartScale * mp.TangentImpulse;
                        MaxNormalImpulse1[j] = FP.Zero;

                        FP rnA = B2Math.Cross(rA, normal);
                        FP rnB = B2Math.Cross(rB, normal);
                        FP kNormal = mA + mB + iA * rnA * rnA + iB * rnB * rnB;
                        NormalMass1[j] = kNormal > FP.Zero ? FP.One / kNormal : FP.Zero;

                        FP rtA = B2Math.Cross(rA, tangent);
                        FP rtB = B2Math.Cross(rB, tangent);
                        FP kTangent = mA + mB + iA * rtA * rtA + iB * rtB * rtB;
                        TangentMass1[j] = kTangent > FP.Zero ? FP.One / kTangent : FP.Zero;

                        FVector2 vrA = B2Math.Add(vA, B2Math.CrossSV(wA, rA));
                        FVector2 vrB = B2Math.Add(vB, B2Math.CrossSV(wB, rB));
                        RelativeVelocity1[j] = B2Math.Dot(normal, B2Math.Sub(vrB, vrA));

                        int pointCount = manifold.PointCount;
                        Debug.Assert(0 < pointCount && pointCount <= 2);

                        if (pointCount == 2)
                        {
                            mp = ref manifold.Points[1];
                            rA = mp.AnchorA;
                            rB = mp.AnchorB;
                            AnchorA2X[j] = rA.X;
                            AnchorA2Y[j] = rA.Y;
                            AnchorB2X[j] = rB.X;
                            AnchorB2Y[j] = rB.Y;
                            BaseSeparation2[j] = mp.Separation - B2Math.Dot(B2Math.Sub(rB, rA), normal);
                            NormalImpulse2[j] = warmStartScale * mp.NormalImpulse;
                            TangentImpulse2[j] = warmStartScale * mp.TangentImpulse;
                            MaxNormalImpulse2[j] = FP.Zero;

                            rnA = B2Math.Cross(rA, normal);
                            rnB = B2Math.Cross(rB, normal);
                            kNormal = mA + mB + iA * rnA * rnA + iB * rnB * rnB;
                            NormalMass2[j] = kNormal > FP.Zero ? FP.One / kNormal : FP.Zero;

                            rtA = B2Math.Cross(rA, tangent);
                            rtB = B2Math.Cross(rB, tangent);
                            kTangent = mA + mB + iA * rtA * rtA + iB * rtB * rtB;
                            TangentMass2[j] = kTangent > FP.Zero ? FP.One / kTangent : FP.Zero;

                            vrA = B2Math.Add(vA, B2Math.CrossSV(wA, rA));
                            vrB = B2Math.Add(vB, B2Math.CrossSV(wB, rB));
                            RelativeVelocity2[j] = B2Math.Dot(normal, B2Math.Sub(vrB, vrA));
                        }
                        else
                        {
                            AnchorA2X[j] = FP.Zero;
                            AnchorA2Y[j] = FP.Zero;
                            AnchorB2X[j] = FP.Zero;
                            AnchorB2Y[j] = FP.Zero;
                            BaseSeparation2[j] = FP.Zero;
                            NormalImpulse2[j] = FP.Zero;
                            TangentImpulse2[j] = FP.Zero;
                            MaxNormalImpulse2[j] = FP.Zero;
                            NormalMass2[j] = FP.Zero;
                            TangentMass2[j] = FP.Zero;
                            RelativeVelocity2[j] = FP.Zero;
                        }
                    }
                    else
                    {
                        IndexA[j] = Core.NullIndex;
                        IndexB[j] = Core.NullIndex;
                    }
                }

                constraint.IndexA = new int4(IndexA[0], IndexA[1], IndexA[2], IndexA[3]);
                constraint.IndexB = new int4(IndexB[0], IndexB[1], IndexB[2], IndexB[3]);
                constraint.InvMassA = new FPW4(InvMassA[0], InvMassA[1], InvMassA[2], InvMassA[3]);
                constraint.InvMassB = new FPW4(InvMassB[0], InvMassB[1], InvMassB[2], InvMassB[3]);
                constraint.InvIA = new FPW4(InvIA[0], InvIA[1], InvIA[2], InvIA[3]);
                constraint.InvIB = new FPW4(InvIB[0], InvIB[1], InvIB[2], InvIB[3]);
                constraint.Normal = new FVec2W4(
                    new FPW4(NormalX[0], NormalX[1], NormalX[2], NormalX[3]),
                    new FPW4(NormalY[0], NormalY[1], NormalY[2], NormalY[3]));
                constraint.Friction = new FPW4(Friction[0], Friction[1], Friction[2], Friction[3]);
                constraint.BiasRate = new FPW4(BiasRate[0], BiasRate[1], BiasRate[2], BiasRate[3]);
                constraint.MassScale = new FPW4(MassScale[0], MassScale[1], MassScale[2], MassScale[3]);
                constraint.ImpulseScale = new FPW4(ImpulseScale[0], ImpulseScale[1], ImpulseScale[2], ImpulseScale[3]);
                constraint.AnchorA1 = new FVec2W4(
                    new FPW4(AnchorA1X[0], AnchorA1X[1], AnchorA1X[2], AnchorA1X[3]),
                    new FPW4(AnchorA1Y[0], AnchorA1Y[1], AnchorA1Y[2], AnchorA1Y[3]));
                constraint.AnchorB1 = new FVec2W4(
                    new FPW4(AnchorB1X[0], AnchorB1X[1], AnchorB1X[2], AnchorB1X[3]),
                    new FPW4(AnchorB1Y[0], AnchorB1Y[1], AnchorB1Y[2], AnchorB1Y[3]));
                constraint.BaseSeparation1 = new FPW4(BaseSeparation1[0], BaseSeparation1[1], BaseSeparation1[2], BaseSeparation1[3]);
                constraint.NormalImpulse1 = new FPW4(NormalImpulse1[0], NormalImpulse1[1], NormalImpulse1[2], NormalImpulse1[3]);
                constraint.TangentImpulse1 = new FPW4(TangentImpulse1[0], TangentImpulse1[1], TangentImpulse1[2], TangentImpulse1[3]);
                constraint.MaxNormalImpulse1 = new FPW4(MaxNormalImpulse1[0], MaxNormalImpulse1[1], MaxNormalImpulse1[2], MaxNormalImpulse1[3]);
                constraint.NormalMass1 = new FPW4(NormalMass1[0], NormalMass1[1], NormalMass1[2], NormalMass1[3]);
                constraint.TangentMass1 = new FPW4(TangentMass1[0], TangentMass1[1], TangentMass1[2], TangentMass1[3]);
                constraint.AnchorA2 = new FVec2W4(
                    new FPW4(AnchorA2X[0], AnchorA2X[1], AnchorA2X[2], AnchorA2X[3]),
                    new FPW4(AnchorA2Y[0], AnchorA2Y[1], AnchorA2Y[2], AnchorA2Y[3]));
                constraint.AnchorB2 = new FVec2W4(
                    new FPW4(AnchorB2X[0], AnchorB2X[1], AnchorB2X[2], AnchorB2X[3]),
                    new FPW4(AnchorB2Y[0], AnchorB2Y[1], AnchorB2Y[2], AnchorB2Y[3]));
                constraint.BaseSeparation2 = new FPW4(BaseSeparation2[0], BaseSeparation2[1], BaseSeparation2[2], BaseSeparation2[3]);
                constraint.NormalImpulse2 = new FPW4(NormalImpulse2[0], NormalImpulse2[1], NormalImpulse2[2], NormalImpulse2[3]);
                constraint.TangentImpulse2 = new FPW4(TangentImpulse2[0], TangentImpulse2[1], TangentImpulse2[2], TangentImpulse2[3]);
                constraint.MaxNormalImpulse2 = new FPW4(MaxNormalImpulse2[0], MaxNormalImpulse2[1], MaxNormalImpulse2[2], MaxNormalImpulse2[3]);
                constraint.NormalMass2 = new FPW4(NormalMass2[0], NormalMass2[1], NormalMass2[2], NormalMass2[3]);
                constraint.TangentMass2 = new FPW4(TangentMass2[0], TangentMass2[1], TangentMass2[2], TangentMass2[3]);
                constraint.Restitution = new FPW4(Restitution[0], Restitution[1], Restitution[2], Restitution[3]);
                constraint.RelativeVelocity1 = new FPW4(RelativeVelocity1[0], RelativeVelocity1[1], RelativeVelocity1[2], RelativeVelocity1[3]);
                constraint.RelativeVelocity2 = new FPW4(RelativeVelocity2[0], RelativeVelocity2[1], RelativeVelocity2[2], RelativeVelocity2[3]);
            }
        }

        public static void WarmStartContactsTask(int startIndex, int endIndex, ContactSolverContext context, int colorIndex)
        {
            ref BodyStateSoA states = ref context.StatesSoA;
            Span<ContactConstraintFPW4> constraints = context.Graph.Colors[colorIndex].ContactConstraints.Span;

            for (int i = startIndex; i < endIndex; ++i)
            {
                ContactConstraintFPW4 c = constraints[i];
                BodyStateFPW4 bA = GatherBodies_FP(states, c.IndexA);
                BodyStateFPW4 bB = GatherBodies_FP(states, c.IndexB);

                FPW4 tangentX = c.Normal.Y;
                FPW4 tangentY = FPW4.Neg(c.Normal.X);

                {
                    FVec2W4 rA = c.AnchorA1;
                    FVec2W4 rB = c.AnchorB1;
                    FVec2W4 P = new FVec2W4(
                        FPW4.Add(FPW4.Mul(c.NormalImpulse1, c.Normal.X), FPW4.Mul(c.TangentImpulse1, tangentX)),
                        FPW4.Add(FPW4.Mul(c.NormalImpulse1, c.Normal.Y), FPW4.Mul(c.TangentImpulse1, tangentY)));
                    bA.W = MulSubW(bA.W, c.InvIA, CrossW(rA, P));
                    bA.V = FVec2W4.MulSub(bA.V, c.InvMassA, P);
                    bB.W = MulAddW(bB.W, c.InvIB, CrossW(rB, P));
                    bB.V = FVec2W4.MulAdd(bB.V, c.InvMassB, P);
                }

                {
                    FVec2W4 rA = c.AnchorA2;
                    FVec2W4 rB = c.AnchorB2;
                    FVec2W4 P = new FVec2W4(
                        FPW4.Add(FPW4.Mul(c.NormalImpulse2, c.Normal.X), FPW4.Mul(c.TangentImpulse2, tangentX)),
                        FPW4.Add(FPW4.Mul(c.NormalImpulse2, c.Normal.Y), FPW4.Mul(c.TangentImpulse2, tangentY)));
                    bA.W = MulSubW(bA.W, c.InvIA, CrossW(rA, P));
                    bA.V = FVec2W4.MulSub(bA.V, c.InvMassA, P);
                    bB.W = MulAddW(bB.W, c.InvIB, CrossW(rB, P));
                    bB.V = FVec2W4.MulAdd(bB.V, c.InvMassB, P);
                }

                ScatterBodies_FP(ref states, c.IndexA, bA);
                ScatterBodies_FP(ref states, c.IndexB, bB);
            }
        }

        public static void SolveContactsTask(int startIndex, int endIndex, in ContactSolverContext context, int colorIndex, bool useBias)
        {
            BodyStateSoA states = context.StatesSoA;
            Span<ContactConstraintFPW4> constraints = context.Graph.Colors[colorIndex].ContactConstraints.Span;
            FPW4 inv_h = SplatW(context.InvH);
            FPW4 minBiasVel = FPW4.Neg(SplatW(context.World.ContactPushOutVelocity));

            for (int i = startIndex; i < endIndex; ++i)
            {
                ref ContactConstraintFPW4 c = ref constraints[i];

                BodyStateFPW4 bA = GatherBodies_FP(states, c.IndexA);
                BodyStateFPW4 bB = GatherBodies_FP(states, c.IndexB);

                FPW4 biasRate, massScale, impulseScale;
                if (useBias)
                {
                    biasRate = c.BiasRate;
                    massScale = c.MassScale;
                    impulseScale = c.ImpulseScale;
                }
                else
                {
                    biasRate = ZeroW();
                    massScale = SplatW(FP.One);
                    impulseScale = ZeroW();
                }

                FVec2W4 dp = FVec2W4.Sub(bB.Dp, bA.Dp);

                // Point 1 non-penetration
                {
                    FVec2W4 rsA = RotateVectorW(bA.Dq, c.AnchorA1);
                    FVec2W4 rsB = RotateVectorW(bB.Dq, c.AnchorB1);
                    FVec2W4 ds = new FVec2W4(
                        FPW4.Add(dp.X, FPW4.Sub(rsB.X, rsA.X)),
                        FPW4.Add(dp.Y, FPW4.Sub(rsB.Y, rsA.Y)));
                    FPW4 s = FPW4.Add(DotW(c.Normal, ds), c.BaseSeparation1);

                    FPW4 mask = GreaterThanW(s, ZeroW());
                    FPW4 specBias = FPW4.Mul(s, inv_h);
                    FPW4 softBias = FPW4.Max(FPW4.Mul(biasRate, s), minBiasVel);
                    FPW4 bias = BlendW(softBias, specBias, mask);

                    FVec2W4 rA = c.AnchorA1;
                    FVec2W4 rB = c.AnchorB1;

                    FPW4 dvx = FPW4.Sub(FPW4.Sub(bB.V.X, FPW4.Mul(bB.W, rB.Y)), FPW4.Sub(bA.V.X, FPW4.Mul(bA.W, rA.Y)));
                    FPW4 dvy = FPW4.Sub(FPW4.Add(bB.V.Y, FPW4.Mul(bB.W, rB.X)), FPW4.Add(bA.V.Y, FPW4.Mul(bA.W, rA.X)));
                    FPW4 vn = FPW4.Add(FPW4.Mul(dvx, c.Normal.X), FPW4.Mul(dvy, c.Normal.Y));

                    FPW4 negImpulse = FPW4.Add(
                        FPW4.Mul(c.NormalMass1, FPW4.Mul(massScale, FPW4.Add(vn, bias))),
                        FPW4.Mul(impulseScale, c.NormalImpulse1));

                    FPW4 newImpulse = FPW4.Max(FPW4.Sub(c.NormalImpulse1, negImpulse), ZeroW());
                    FPW4 impulse = FPW4.Sub(newImpulse, c.NormalImpulse1);
                    c.NormalImpulse1 = newImpulse;
                    c.MaxNormalImpulse1 = FPW4.Max(c.MaxNormalImpulse1, newImpulse);

                    FPW4 Px = FPW4.Mul(impulse, c.Normal.X);
                    FPW4 Py = FPW4.Mul(impulse, c.Normal.Y);

                    bA.V.X = MulSubW(bA.V.X, c.InvMassA, Px);
                    bA.V.Y = MulSubW(bA.V.Y, c.InvMassA, Py);
                    bA.W = MulSubW(bA.W, c.InvIA, FPW4.Sub(FPW4.Mul(rA.X, Py), FPW4.Mul(rA.Y, Px)));

                    bB.V.X = MulAddW(bB.V.X, c.InvMassB, Px);
                    bB.V.Y = MulAddW(bB.V.Y, c.InvMassB, Py);
                    bB.W = MulAddW(bB.W, c.InvIB, FPW4.Sub(FPW4.Mul(rB.X, Py), FPW4.Mul(rB.Y, Px)));
                }

                // Point 2 non-penetration
                {
                    FVec2W4 rsA = RotateVectorW(bA.Dq, c.AnchorA2);
                    FVec2W4 rsB = RotateVectorW(bB.Dq, c.AnchorB2);
                    FVec2W4 ds = new FVec2W4(
                        FPW4.Add(dp.X, FPW4.Sub(rsB.X, rsA.X)),
                        FPW4.Add(dp.Y, FPW4.Sub(rsB.Y, rsA.Y)));
                    FPW4 s = FPW4.Add(DotW(c.Normal, ds), c.BaseSeparation2);

                    FPW4 mask = GreaterThanW(s, ZeroW());
                    FPW4 specBias = FPW4.Mul(s, inv_h);
                    FPW4 softBias = FPW4.Max(FPW4.Mul(biasRate, s), minBiasVel);
                    FPW4 bias = BlendW(softBias, specBias, mask);

                    FVec2W4 rA = c.AnchorA2;
                    FVec2W4 rB = c.AnchorB2;

                    FPW4 dvx = FPW4.Sub(FPW4.Sub(bB.V.X, FPW4.Mul(bB.W, rB.Y)), FPW4.Sub(bA.V.X, FPW4.Mul(bA.W, rA.Y)));
                    FPW4 dvy = FPW4.Sub(FPW4.Add(bB.V.Y, FPW4.Mul(bB.W, rB.X)), FPW4.Add(bA.V.Y, FPW4.Mul(bA.W, rA.X)));
                    FPW4 vn = FPW4.Add(FPW4.Mul(dvx, c.Normal.X), FPW4.Mul(dvy, c.Normal.Y));

                    FPW4 negImpulse = FPW4.Add(
                        FPW4.Mul(c.NormalMass2, FPW4.Mul(massScale, FPW4.Add(vn, bias))),
                        FPW4.Mul(impulseScale, c.NormalImpulse2));

                    FPW4 newImpulse = FPW4.Max(FPW4.Sub(c.NormalImpulse2, negImpulse), ZeroW());
                    FPW4 impulse = FPW4.Sub(newImpulse, c.NormalImpulse2);
                    c.NormalImpulse2 = newImpulse;
                    c.MaxNormalImpulse2 = FPW4.Max(c.MaxNormalImpulse2, newImpulse);

                    FPW4 Px = FPW4.Mul(impulse, c.Normal.X);
                    FPW4 Py = FPW4.Mul(impulse, c.Normal.Y);

                    bA.V.X = MulSubW(bA.V.X, c.InvMassA, Px);
                    bA.V.Y = MulSubW(bA.V.Y, c.InvMassA, Py);
                    bA.W = MulSubW(bA.W, c.InvIA, FPW4.Sub(FPW4.Mul(rA.X, Py), FPW4.Mul(rA.Y, Px)));

                    bB.V.X = MulAddW(bB.V.X, c.InvMassB, Px);
                    bB.V.Y = MulAddW(bB.V.Y, c.InvMassB, Py);
                    bB.W = MulAddW(bB.W, c.InvIB, FPW4.Sub(FPW4.Mul(rB.X, Py), FPW4.Mul(rB.Y, Px)));
                }

                FPW4 tangentX = c.Normal.Y;
                FPW4 tangentY = FPW4.Neg(c.Normal.X);

                // Point 1 friction
                {
                    FVec2W4 rA = c.AnchorA1;
                    FVec2W4 rB = c.AnchorB1;

                    FPW4 dvx = FPW4.Sub(FPW4.Sub(bB.V.X, FPW4.Mul(bB.W, rB.Y)), FPW4.Sub(bA.V.X, FPW4.Mul(bA.W, rA.Y)));
                    FPW4 dvy = FPW4.Sub(FPW4.Add(bB.V.Y, FPW4.Mul(bB.W, rB.X)), FPW4.Add(bA.V.Y, FPW4.Mul(bA.W, rA.X)));
                    FPW4 vt = FPW4.Add(FPW4.Mul(dvx, tangentX), FPW4.Mul(dvy, tangentY));

                    FPW4 negImpulse = FPW4.Mul(c.TangentMass1, vt);
                    FPW4 maxFriction = FPW4.Mul(c.Friction, c.NormalImpulse1);
                    FPW4 newImpulse = FPW4.Sub(c.TangentImpulse1, negImpulse);
                    newImpulse = FPW4.Max(FPW4.Neg(maxFriction), FPW4.Min(newImpulse, maxFriction));
                    FPW4 impulse = FPW4.Sub(newImpulse, c.TangentImpulse1);
                    c.TangentImpulse1 = newImpulse;

                    FPW4 Px = FPW4.Mul(impulse, tangentX);
                    FPW4 Py = FPW4.Mul(impulse, tangentY);

                    bA.V.X = MulSubW(bA.V.X, c.InvMassA, Px);
                    bA.V.Y = MulSubW(bA.V.Y, c.InvMassA, Py);
                    bA.W = MulSubW(bA.W, c.InvIA, FPW4.Sub(FPW4.Mul(rA.X, Py), FPW4.Mul(rA.Y, Px)));

                    bB.V.X = MulAddW(bB.V.X, c.InvMassB, Px);
                    bB.V.Y = MulAddW(bB.V.Y, c.InvMassB, Py);
                    bB.W = MulAddW(bB.W, c.InvIB, FPW4.Sub(FPW4.Mul(rB.X, Py), FPW4.Mul(rB.Y, Px)));
                }

                // Point 2 friction
                {
                    FVec2W4 rA = c.AnchorA2;
                    FVec2W4 rB = c.AnchorB2;

                    FPW4 dvx = FPW4.Sub(FPW4.Sub(bB.V.X, FPW4.Mul(bB.W, rB.Y)), FPW4.Sub(bA.V.X, FPW4.Mul(bA.W, rA.Y)));
                    FPW4 dvy = FPW4.Sub(FPW4.Add(bB.V.Y, FPW4.Mul(bB.W, rB.X)), FPW4.Add(bA.V.Y, FPW4.Mul(bA.W, rA.X)));
                    FPW4 vt = FPW4.Add(FPW4.Mul(dvx, tangentX), FPW4.Mul(dvy, tangentY));

                    FPW4 negImpulse = FPW4.Mul(c.TangentMass2, vt);
                    FPW4 maxFriction = FPW4.Mul(c.Friction, c.NormalImpulse2);
                    FPW4 newImpulse = FPW4.Sub(c.TangentImpulse2, negImpulse);
                    newImpulse = FPW4.Max(FPW4.Neg(maxFriction), FPW4.Min(newImpulse, maxFriction));
                    FPW4 impulse = FPW4.Sub(newImpulse, c.TangentImpulse2);
                    c.TangentImpulse2 = newImpulse;

                    FPW4 Px = FPW4.Mul(impulse, tangentX);
                    FPW4 Py = FPW4.Mul(impulse, tangentY);

                    bA.V.X = MulSubW(bA.V.X, c.InvMassA, Px);
                    bA.V.Y = MulSubW(bA.V.Y, c.InvMassA, Py);
                    bA.W = MulSubW(bA.W, c.InvIA, FPW4.Sub(FPW4.Mul(rA.X, Py), FPW4.Mul(rA.Y, Px)));

                    bB.V.X = MulAddW(bB.V.X, c.InvMassB, Px);
                    bB.V.Y = MulAddW(bB.V.Y, c.InvMassB, Py);
                    bB.W = MulAddW(bB.W, c.InvIB, FPW4.Sub(FPW4.Mul(rB.X, Py), FPW4.Mul(rB.Y, Px)));
                }

                ScatterBodies_FP(ref states, c.IndexA, bA);
                ScatterBodies_FP(ref states, c.IndexB, bB);
            }
        }

        public static void ApplyRestitutionTask(int startIndex, int endIndex, ContactSolverContext context, int colorIndex)
        {
            ref BodyStateSoA states = ref context.StatesSoA;
            Span<ContactConstraintFPW4> constraints = context.Graph.Colors[colorIndex].ContactConstraints.Span;
            FPW4 threshold = SplatW(context.World.RestitutionThreshold);
            FPW4 zero = ZeroW();

            for (int i = startIndex; i < endIndex; ++i)
            {
                ref ContactConstraintFPW4 c = ref constraints[i];

                BodyStateFPW4 bA = GatherBodies_FP(states, c.IndexA);
                BodyStateFPW4 bB = GatherBodies_FP(states, c.IndexB);

                {
                    FPW4 mask1 = GreaterThanW(FPW4.Add(c.RelativeVelocity1, threshold), zero);
                    FPW4 mask2 = EqualsW(c.MaxNormalImpulse1, zero);
                    FPW4 mask = OrW(mask1, mask2);
                    FPW4 mass = BlendW(c.NormalMass1, zero, mask);

                    FVec2W4 rA = c.AnchorA1;
                    FVec2W4 rB = c.AnchorB1;

                    FPW4 dvx = FPW4.Sub(FPW4.Sub(bB.V.X, FPW4.Mul(bB.W, rB.Y)), FPW4.Sub(bA.V.X, FPW4.Mul(bA.W, rA.Y)));
                    FPW4 dvy = FPW4.Sub(FPW4.Add(bB.V.Y, FPW4.Mul(bB.W, rB.X)), FPW4.Add(bA.V.Y, FPW4.Mul(bA.W, rA.X)));
                    FPW4 vn = FPW4.Add(FPW4.Mul(dvx, c.Normal.X), FPW4.Mul(dvy, c.Normal.Y));

                    FPW4 negImpulse = FPW4.Mul(mass, FPW4.Add(vn, FPW4.Mul(c.Restitution, c.RelativeVelocity1)));

                    FPW4 newImpulse = FPW4.Max(FPW4.Sub(c.NormalImpulse1, negImpulse), ZeroW());
                    FPW4 impulse = FPW4.Sub(newImpulse, c.NormalImpulse1);
                    c.NormalImpulse1 = newImpulse;

                    FPW4 Px = FPW4.Mul(impulse, c.Normal.X);
                    FPW4 Py = FPW4.Mul(impulse, c.Normal.Y);

                    bA.V.X = MulSubW(bA.V.X, c.InvMassA, Px);
                    bA.V.Y = MulSubW(bA.V.Y, c.InvMassA, Py);
                    bA.W = MulSubW(bA.W, c.InvIA, FPW4.Sub(FPW4.Mul(rA.X, Py), FPW4.Mul(rA.Y, Px)));

                    bB.V.X = MulAddW(bB.V.X, c.InvMassB, Px);
                    bB.V.Y = MulAddW(bB.V.Y, c.InvMassB, Py);
                    bB.W = MulAddW(bB.W, c.InvIB, FPW4.Sub(FPW4.Mul(rB.X, Py), FPW4.Mul(rB.Y, Px)));
                }

                {
                    FPW4 mask1 = GreaterThanW(FPW4.Add(c.RelativeVelocity2, threshold), zero);
                    FPW4 mask2 = EqualsW(c.MaxNormalImpulse2, zero);
                    FPW4 mask = OrW(mask1, mask2);
                    FPW4 mass = BlendW(c.NormalMass2, zero, mask);

                    FVec2W4 rA = c.AnchorA2;
                    FVec2W4 rB = c.AnchorB2;

                    FPW4 dvx = FPW4.Sub(FPW4.Sub(bB.V.X, FPW4.Mul(bB.W, rB.Y)), FPW4.Sub(bA.V.X, FPW4.Mul(bA.W, rA.Y)));
                    FPW4 dvy = FPW4.Sub(FPW4.Add(bB.V.Y, FPW4.Mul(bB.W, rB.X)), FPW4.Add(bA.V.Y, FPW4.Mul(bA.W, rA.X)));
                    FPW4 vn = FPW4.Add(FPW4.Mul(dvx, c.Normal.X), FPW4.Mul(dvy, c.Normal.Y));

                    FPW4 negImpulse = FPW4.Mul(mass, FPW4.Add(vn, FPW4.Mul(c.Restitution, c.RelativeVelocity2)));

                    FPW4 newImpulse = FPW4.Max(FPW4.Sub(c.NormalImpulse2, negImpulse), ZeroW());
                    FPW4 impulse = FPW4.Sub(newImpulse, c.NormalImpulse2);
                    c.NormalImpulse2 = newImpulse;

                    FPW4 Px = FPW4.Mul(impulse, c.Normal.X);
                    FPW4 Py = FPW4.Mul(impulse, c.Normal.Y);

                    bA.V.X = MulSubW(bA.V.X, c.InvMassA, Px);
                    bA.V.Y = MulSubW(bA.V.Y, c.InvMassA, Py);
                    bA.W = MulSubW(bA.W, c.InvIA, FPW4.Sub(FPW4.Mul(rA.X, Py), FPW4.Mul(rA.Y, Px)));

                    bB.V.X = MulAddW(bB.V.X, c.InvMassB, Px);
                    bB.V.Y = MulAddW(bB.V.Y, c.InvMassB, Py);
                    bB.W = MulAddW(bB.W, c.InvIB, FPW4.Sub(FPW4.Mul(rB.X, Py), FPW4.Mul(rB.Y, Px)));
                }

                ScatterBodies_FP(ref states, c.IndexA, bA);
                ScatterBodies_FP(ref states, c.IndexB, bB);
            }
        }

        public static void StoreImpulsesTask(int startIndex, int endIndex, ContactSolverContext context)
        {
            Span<ContactSim> contacts = context.Contacts.Span;
            Span<ContactConstraintFPW4> constraints = context.SimdContactConstraints;

            Manifold dummy = default;

            for (int i = startIndex; i < endIndex; ++i)
            {
                ContactConstraintFPW4 c = constraints[i];
                var normalImpulse1 = c.NormalImpulse1;
                var normalImpulse2 = c.NormalImpulse2;
                var tangentImpulse1 = c.TangentImpulse1;
                var tangentImpulse2 = c.TangentImpulse2;
                var maxNormalImpulse1 = c.MaxNormalImpulse1;
                var maxNormalImpulse2 = c.MaxNormalImpulse2;
                var normalVelocity1 = c.RelativeVelocity1;
                var normalVelocity2 = c.RelativeVelocity2;

                int @base = Core.SimdWidth * i;
                ref Manifold m0 = ref contacts[@base + 0] == null! ? ref dummy : ref contacts[@base + 0].Manifold;
                ref Manifold m1 = ref contacts[@base + 1] == null! ? ref dummy : ref contacts[@base + 1].Manifold;
                ref Manifold m2 = ref contacts[@base + 2] == null! ? ref dummy : ref contacts[@base + 2].Manifold;
                ref Manifold m3 = ref contacts[@base + 3] == null! ? ref dummy : ref contacts[@base + 3].Manifold;

                m0.Points[0].NormalImpulse = normalImpulse1[0];
                m0.Points[0].TangentImpulse = tangentImpulse1[0];
                m0.Points[0].MaxNormalImpulse = maxNormalImpulse1[0];
                m0.Points[0].NormalVelocity = normalVelocity1[0];

                m0.Points[1].NormalImpulse = normalImpulse2[0];
                m0.Points[1].TangentImpulse = tangentImpulse2[0];
                m0.Points[1].MaxNormalImpulse = maxNormalImpulse2[0];
                m0.Points[1].NormalVelocity = normalVelocity2[0];

                m1.Points[0].NormalImpulse = normalImpulse1[1];
                m1.Points[0].TangentImpulse = tangentImpulse1[1];
                m1.Points[0].MaxNormalImpulse = maxNormalImpulse1[1];
                m1.Points[0].NormalVelocity = normalVelocity1[1];

                m1.Points[1].NormalImpulse = normalImpulse2[1];
                m1.Points[1].TangentImpulse = tangentImpulse2[1];
                m1.Points[1].MaxNormalImpulse = maxNormalImpulse2[1];
                m1.Points[1].NormalVelocity = normalVelocity2[1];

                m2.Points[0].NormalImpulse = normalImpulse1[2];
                m2.Points[0].TangentImpulse = tangentImpulse1[2];
                m2.Points[0].MaxNormalImpulse = maxNormalImpulse1[2];
                m2.Points[0].NormalVelocity = normalVelocity1[2];

                m2.Points[1].NormalImpulse = normalImpulse2[2];
                m2.Points[1].TangentImpulse = tangentImpulse2[2];
                m2.Points[1].MaxNormalImpulse = maxNormalImpulse2[2];
                m2.Points[1].NormalVelocity = normalVelocity2[2];

                m3.Points[0].NormalImpulse = normalImpulse1[3];
                m3.Points[0].TangentImpulse = tangentImpulse1[3];
                m3.Points[0].MaxNormalImpulse = maxNormalImpulse1[3];
                m3.Points[0].NormalVelocity = normalVelocity1[3];

                m3.Points[1].NormalImpulse = normalImpulse2[3];
                m3.Points[1].TangentImpulse = tangentImpulse2[3];
                m3.Points[1].MaxNormalImpulse = maxNormalImpulse2[3];
                m3.Points[1].NormalVelocity = normalVelocity2[3];
            }
        }
    }
}
