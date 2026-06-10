using System.Runtime.CompilerServices;
using Box2DSharp.Common;
using Unity.Burst;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Jobs;
using Unity.Mathematics;
using FixedBox2DV3.Simd;

namespace FixedBox2DV3.Pipeline
{
    // ========================================================================
    // Narrowphase [已废弃]
    // 旧版 Pipeline 层窄相 Job。有 Burst + 并行，但从未接入 ECS System 调度链。
    // 缺少 Gather 阶段 (ECS 组件 → NativeArray)，且无 SIMD 批量碰撞。
    //
    // 新方案: NarrowPhasePerCellJob (per-Cell IJobParallelFor + CellNarrowBuffer L1 驻留
    // + DD/DS 分段 + SIMD 4-wide Filter/CC/Material)。
    // Gather 融合进 BroadPhase Phase B (EnsureGathered)，消除全局 Store 随机读。
    // 详见: Docs/Modules/M02/NarrowPhaseJob.md + TransientNarrowPhaseBuffer.md
    // ========================================================================

    [System.Obsolete("已废弃: 将被 CustomECS NarrowPhasePerCellJob (per-Cell + CellNarrowBuffer + SIMD) 替代")]
    [BurstCompile]
    public struct NarrowphaseEvalJob : IJobParallelFor
    {
        [ReadOnly] public NativeArray<byte> ContactActive;
        [ReadOnly] public NativeArray<int> ContactShapeSlotA;
        [ReadOnly] public NativeArray<int> ContactShapeSlotB;

        [ReadOnly] public NativeArray<byte> ShapeActive;
        [ReadOnly] public NativeArray<byte> ShapeTypes;
        [ReadOnly] public NativeArray<UnionShape> ShapeGeometries;
        [ReadOnly] public NativeArray<AABB> ShapeFatAABBs;
        [ReadOnly] public NativeArray<int> ShapeBodySlots;
        [ReadOnly] public NativeArray<byte> ShapeSensor;

        [ReadOnly] public NativeArray<FVector2> BodyPositions;
        [ReadOnly] public NativeArray<Rot> BodyRotations;

        public NativeArray<Manifold> ContactManifolds;
        public NativeArray<ContactSimFlags> ContactFlags;
        public NativeArray<DistanceCache> ContactCaches;

        public void Execute(int i)
        {
            if (ContactActive[i] == 0) return;

            int slotA = ContactShapeSlotA[i];
            int slotB = ContactShapeSlotB[i];
            if (slotA < 0 || slotB < 0 ||
                slotA >= ShapeActive.Length || slotB >= ShapeActive.Length)
                return;

            if (ShapeActive[slotA] == 0 || ShapeActive[slotB] == 0)
            {
                SetDisjoint(i);
                return;
            }

            AABB fatA = ShapeFatAABBs[slotA];
            AABB fatB = ShapeFatAABBs[slotB];
            if (!AABB.Overlaps(fatA, fatB))
            {
                SetDisjoint(i);
                return;
            }

            int bodySlotA = ShapeBodySlots[slotA];
            int bodySlotB = ShapeBodySlots[slotB];
            if (bodySlotA < 0 || bodySlotB < 0 ||
                bodySlotA >= BodyPositions.Length || bodySlotB >= BodyPositions.Length)
                return;

            var xfA = new Transform(BodyPositions[bodySlotA], BodyRotations[bodySlotA]);
            var xfB = new Transform(BodyPositions[bodySlotB], BodyRotations[bodySlotB]);

            bool isSensor = ShapeSensor[slotA] != 0 || ShapeSensor[slotB] != 0;
            var flags = ContactFlags[i];
            bool wasTouching = flags.IsSet(ContactSimFlags.TouchingFlag);

            Manifold manifold;
            bool touching;

            if (isSensor)
            {
                touching = false;
                manifold = default;
            }
            else
            {
                var cache = ContactCaches[i];
                manifold = NarrowphaseDispatch(
                    (ShapeType)ShapeTypes[slotA], ShapeGeometries[slotA], xfA,
                    (ShapeType)ShapeTypes[slotB], ShapeGeometries[slotB], xfB,
                    ref cache);
                ContactCaches[i] = cache;
                touching = manifold.PointCount > 0;
            }

            if (touching) flags |= ContactSimFlags.TouchingFlag;
            else flags &= ~ContactSimFlags.TouchingFlag;

            if (!wasTouching && touching) flags |= ContactSimFlags.StartedTouching;
            if (wasTouching && !touching) flags |= ContactSimFlags.StoppedTouching;

            ContactManifolds[i] = manifold;
            ContactFlags[i] = flags;
        }

        void SetDisjoint(int i)
        {
            var flags = ContactFlags[i];
            flags |= ContactSimFlags.Disjoint;
            ContactFlags[i] = flags;
        }

        static Manifold FlipManifold(Manifold m)
        {
            m.Normal = B2Math.Neg(m.Normal);
            return m;
        }

        static Manifold NarrowphaseDispatch(
            ShapeType typeA, in UnionShape uA, in Transform xfA,
            ShapeType typeB, in UnionShape uB, in Transform xfB,
            ref DistanceCache cache)
        {
            if (typeA == ShapeType.CircleShape && typeB == ShapeType.CircleShape)
                return ManifoldFunc.CollideCircles(in uA.Circle, in xfA, in uB.Circle, in xfB);
            if (typeA == ShapeType.CapsuleShape && typeB == ShapeType.CircleShape)
                return ManifoldFunc.CollideCapsuleAndCircle(in uA.Capsule, in xfA, in uB.Circle, in xfB);
            if (typeA == ShapeType.CircleShape && typeB == ShapeType.CapsuleShape)
                return FlipManifold(ManifoldFunc.CollideCapsuleAndCircle(in uB.Capsule, in xfB, in uA.Circle, in xfA));
            if (typeA == ShapeType.CapsuleShape && typeB == ShapeType.CapsuleShape)
                return ManifoldFunc.CollideCapsules(in uA.Capsule, in xfA, in uB.Capsule, in xfB);
            if (typeA == ShapeType.PolygonShape && typeB == ShapeType.CircleShape)
                return ManifoldFunc.CollidePolygonAndCircle(in uA.Polygon, in xfA, in uB.Circle, in xfB);
            if (typeA == ShapeType.CircleShape && typeB == ShapeType.PolygonShape)
                return FlipManifold(ManifoldFunc.CollidePolygonAndCircle(in uB.Polygon, in xfB, in uA.Circle, in xfA));
            if (typeA == ShapeType.PolygonShape && typeB == ShapeType.CapsuleShape)
                return ManifoldFunc.CollidePolygonAndCapsule(in uA.Polygon, in xfA, in uB.Capsule, in xfB);
            if (typeA == ShapeType.CapsuleShape && typeB == ShapeType.PolygonShape)
                return FlipManifold(ManifoldFunc.CollidePolygonAndCapsule(in uB.Polygon, in xfB, in uA.Capsule, in xfA));
            if (typeA == ShapeType.PolygonShape && typeB == ShapeType.PolygonShape)
                return ManifoldFunc.CollidePolygons(in uA.Polygon, in xfA, in uB.Polygon, in xfB);
            if (typeA == ShapeType.SegmentShape && typeB == ShapeType.CircleShape)
                return ManifoldFunc.CollideSegmentAndCircle(in uA.Segment, in xfA, in uB.Circle, in xfB);
            if (typeA == ShapeType.SegmentShape && typeB == ShapeType.CapsuleShape)
                return ManifoldFunc.CollideSegmentAndCapsule(in uA.Segment, in xfA, in uB.Capsule, in xfB);
            if (typeA == ShapeType.SegmentShape && typeB == ShapeType.PolygonShape)
                return ManifoldFunc.CollideSegmentAndPolygon(in uA.Segment, in xfA, in uB.Polygon, in xfB);
            if (typeA == ShapeType.ChainSegmentShape && typeB == ShapeType.CircleShape)
                return ManifoldFunc.CollideChainSegmentAndCircle(in uA.ChainSegment, in xfA, in uB.Circle, in xfB);
            if (typeA == ShapeType.ChainSegmentShape && typeB == ShapeType.CapsuleShape)
                return ManifoldFunc.CollideChainSegmentAndCapsule(in uA.ChainSegment, in xfA, in uB.Capsule, in xfB, ref cache);
            if (typeA == ShapeType.ChainSegmentShape && typeB == ShapeType.PolygonShape)
                return ManifoldFunc.CollideChainSegmentAndPolygon(in uA.ChainSegment, in xfA, in uB.Polygon, in xfB, ref cache);
            return default;
        }
    }

    // ========================================================================
    // SoA Scatter / Gather Jobs
    // ========================================================================

    [BurstCompile]
    public struct ScatterSoAJob : IJobParallelFor
    {
        [ReadOnly] public NativeArray<BodyState> States;

        [NativeDisableParallelForRestriction] public NativeArray<long> VelocityX;
        [NativeDisableParallelForRestriction] public NativeArray<long> VelocityY;
        [NativeDisableParallelForRestriction] public NativeArray<long> AngularVel;
        [NativeDisableParallelForRestriction] public NativeArray<int> Flags;
        [NativeDisableParallelForRestriction] public NativeArray<long> DeltaPosX;
        [NativeDisableParallelForRestriction] public NativeArray<long> DeltaPosY;
        [NativeDisableParallelForRestriction] public NativeArray<long> DeltaRotC;
        [NativeDisableParallelForRestriction] public NativeArray<long> DeltaRotS;

        public void Execute(int i)
        {
            var s = States[i];
            VelocityX[i] = s.LinearVelocity.X.RawValue;
            VelocityY[i] = s.LinearVelocity.Y.RawValue;
            AngularVel[i] = s.AngularVelocity.RawValue;
            Flags[i] = s.Flags;
            DeltaPosX[i] = s.DeltaPosition.X.RawValue;
            DeltaPosY[i] = s.DeltaPosition.Y.RawValue;
            DeltaRotC[i] = s.DeltaRotation.C.RawValue;
            DeltaRotS[i] = s.DeltaRotation.S.RawValue;
        }
    }

    [BurstCompile]
    public struct GatherSoAVelocityJob : IJobParallelFor
    {
        [ReadOnly] public NativeArray<long> VelocityX;
        [ReadOnly] public NativeArray<long> VelocityY;
        [ReadOnly] public NativeArray<long> AngularVel;

        public NativeArray<BodyState> States;

        public void Execute(int i)
        {
            var s = States[i];
            s.LinearVelocity = new FVector2(FP.FromRaw(VelocityX[i]), FP.FromRaw(VelocityY[i]));
            s.AngularVelocity = FP.FromRaw(AngularVel[i]);
            States[i] = s;
        }
    }

    // ========================================================================
    // Overflow (Scalar) Solver Jobs
    // ========================================================================

    [BurstCompile]
    public struct WarmStartOverflowJob : IJob
    {
        public NativeArray<ContactConstraintScalar> Constraints;
        public NativeArray<BodyState> States;
        public int Count;

        public void Execute()
        {
            var dummyState = BodyState.Identity;

            for (int i = 0; i < Count; i++)
            {
                var c = Constraints[i];
                int indexA = c.IndexA;
                int indexB = c.IndexB;

                FVector2 vA = indexA != Core.NullIndex ? States[indexA].LinearVelocity : FVector2.Zero;
                FP wA = indexA != Core.NullIndex ? States[indexA].AngularVelocity : FP.Zero;
                FVector2 vB = indexB != Core.NullIndex ? States[indexB].LinearVelocity : FVector2.Zero;
                FP wB = indexB != Core.NullIndex ? States[indexB].AngularVelocity : FP.Zero;

                FP mA = c.InvMassA, iA = c.InvIA;
                FP mB = c.InvMassB, iB = c.InvIB;
                FVector2 normal = c.Normal;
                FVector2 tangent = B2Math.RightPerp(normal);

                for (int j = 0; j < c.PointCount; j++)
                {
                    ref ContactConstraintPoint cp = ref (j == 0 ? ref c.Point1 : ref c.Point2);
                    FVector2 P = B2Math.Add(
                        B2Math.MulSV(cp.NormalImpulse, normal),
                        B2Math.MulSV(cp.TangentImpulse, tangent));
                    wA -= iA * B2Math.Cross(cp.AnchorA, P);
                    vA = B2Math.MulSub(vA, mA, P);
                    wB += iB * B2Math.Cross(cp.AnchorB, P);
                    vB = B2Math.MulAdd(vB, mB, P);
                }

                if (indexA != Core.NullIndex)
                {
                    var sa = States[indexA];
                    sa.LinearVelocity = vA;
                    sa.AngularVelocity = wA;
                    States[indexA] = sa;
                }
                if (indexB != Core.NullIndex)
                {
                    var sb = States[indexB];
                    sb.LinearVelocity = vB;
                    sb.AngularVelocity = wB;
                    States[indexB] = sb;
                }
            }
        }
    }

    [BurstCompile]
    public struct SolveOverflowJob : IJob
    {
        public NativeArray<ContactConstraintScalar> Constraints;
        public NativeArray<BodyState> States;
        public int Count;
        public FP InvH;
        public FP Pushout;
        public byte UseBias;

        public void Execute()
        {
            bool useBias = UseBias != 0;

            for (int i = 0; i < Count; i++)
            {
                var c = Constraints[i];
                FP mA = c.InvMassA, iA = c.InvIA;
                FP mB = c.InvMassB, iB = c.InvIB;

                FVector2 vA = c.IndexA != Core.NullIndex ? States[c.IndexA].LinearVelocity : FVector2.Zero;
                FP wA = c.IndexA != Core.NullIndex ? States[c.IndexA].AngularVelocity : FP.Zero;
                Rot dqA = c.IndexA != Core.NullIndex ? States[c.IndexA].DeltaRotation : Rot.Identity;

                FVector2 vB = c.IndexB != Core.NullIndex ? States[c.IndexB].LinearVelocity : FVector2.Zero;
                FP wB = c.IndexB != Core.NullIndex ? States[c.IndexB].AngularVelocity : FP.Zero;
                Rot dqB = c.IndexB != Core.NullIndex ? States[c.IndexB].DeltaRotation : Rot.Identity;

                FVector2 dpA = c.IndexA != Core.NullIndex ? States[c.IndexA].DeltaPosition : FVector2.Zero;
                FVector2 dpB = c.IndexB != Core.NullIndex ? States[c.IndexB].DeltaPosition : FVector2.Zero;
                FVector2 dp = B2Math.Sub(dpB, dpA);

                FVector2 normal = c.Normal;
                FVector2 tangent = B2Math.RightPerp(normal);
                FP friction = c.Friction;
                Softness softness = c.Softness;

                for (int j = 0; j < c.PointCount; j++)
                {
                    ref ContactConstraintPoint cp = ref (j == 0 ? ref c.Point1 : ref c.Point2);
                    FVector2 ds = B2Math.Add(dp,
                        B2Math.Sub(B2Math.RotateVector(dqB, cp.AnchorB), B2Math.RotateVector(dqA, cp.AnchorA)));
                    FP s = B2Math.Dot(ds, normal) + cp.BaseSeparation;

                    FP velocityBias = FP.Zero;
                    FP massScale = FP.One;
                    FP impulseScale = FP.Zero;
                    if (s > FP.Zero)
                    {
                        velocityBias = s * InvH;
                    }
                    else if (useBias)
                    {
                        velocityBias = FP.Max(softness.BiasRate * s, -Pushout);
                        massScale = softness.MassScale;
                        impulseScale = softness.ImpulseScale;
                    }

                    FVector2 vrA = B2Math.Add(vA, B2Math.CrossSV(wA, cp.AnchorA));
                    FVector2 vrB = B2Math.Add(vB, B2Math.CrossSV(wB, cp.AnchorB));
                    FP vn = B2Math.Dot(B2Math.Sub(vrB, vrA), normal);

                    FP impulse = -cp.NormalMass * massScale * (vn + velocityBias) - impulseScale * cp.NormalImpulse;
                    FP newImpulse = FP.Max(cp.NormalImpulse + impulse, FP.Zero);
                    impulse = newImpulse - cp.NormalImpulse;
                    cp.NormalImpulse = newImpulse;
                    cp.MaxNormalImpulse = FP.Max(cp.MaxNormalImpulse, impulse);

                    FVector2 P = B2Math.MulSV(impulse, normal);
                    vA = B2Math.MulSub(vA, mA, P);
                    wA -= iA * B2Math.Cross(cp.AnchorA, P);
                    vB = B2Math.MulAdd(vB, mB, P);
                    wB += iB * B2Math.Cross(cp.AnchorB, P);
                }

                for (int j = 0; j < c.PointCount; j++)
                {
                    ref ContactConstraintPoint cp = ref (j == 0 ? ref c.Point1 : ref c.Point2);
                    FVector2 vrB = B2Math.Add(vB, B2Math.CrossSV(wB, cp.AnchorB));
                    FVector2 vrA = B2Math.Add(vA, B2Math.CrossSV(wA, cp.AnchorA));
                    FP vt = B2Math.Dot(B2Math.Sub(vrB, vrA), tangent);

                    FP impulse = cp.TangentMass * (-vt);
                    FP maxFriction = friction * cp.NormalImpulse;
                    FP newImpulse = FMath.Clamp(cp.TangentImpulse + impulse, -maxFriction, maxFriction);
                    impulse = newImpulse - cp.TangentImpulse;
                    cp.TangentImpulse = newImpulse;

                    FVector2 P = B2Math.MulSV(impulse, tangent);
                    vA = B2Math.MulSub(vA, mA, P);
                    wA -= iA * B2Math.Cross(cp.AnchorA, P);
                    vB = B2Math.MulAdd(vB, mB, P);
                    wB += iB * B2Math.Cross(cp.AnchorB, P);
                }

                Constraints[i] = c;

                if (c.IndexA != Core.NullIndex)
                {
                    var sa = States[c.IndexA]; sa.LinearVelocity = vA; sa.AngularVelocity = wA; States[c.IndexA] = sa;
                }
                if (c.IndexB != Core.NullIndex)
                {
                    var sb = States[c.IndexB]; sb.LinearVelocity = vB; sb.AngularVelocity = wB; States[c.IndexB] = sb;
                }
            }
        }
    }

    [BurstCompile]
    public struct ApplyOverflowRestitutionJob : IJob
    {
        public NativeArray<ContactConstraintScalar> Constraints;
        public NativeArray<BodyState> States;
        public int Count;
        public FP Threshold;

        public void Execute()
        {
            for (int i = 0; i < Count; i++)
            {
                var c = Constraints[i];
                if (c.Restitution == FP.Zero) continue;

                FP mA = c.InvMassA, iA = c.InvIA;
                FP mB = c.InvMassB, iB = c.InvIB;

                FVector2 vA = c.IndexA != Core.NullIndex ? States[c.IndexA].LinearVelocity : FVector2.Zero;
                FP wA = c.IndexA != Core.NullIndex ? States[c.IndexA].AngularVelocity : FP.Zero;
                FVector2 vB = c.IndexB != Core.NullIndex ? States[c.IndexB].LinearVelocity : FVector2.Zero;
                FP wB = c.IndexB != Core.NullIndex ? States[c.IndexB].AngularVelocity : FP.Zero;

                FVector2 normal = c.Normal;

                for (int j = 0; j < c.PointCount; j++)
                {
                    ref ContactConstraintPoint cp = ref (j == 0 ? ref c.Point1 : ref c.Point2);
                    if (cp.RelativeVelocity > -Threshold || cp.MaxNormalImpulse == FP.Zero) continue;

                    FVector2 vrB = B2Math.Add(vB, B2Math.CrossSV(wB, cp.AnchorB));
                    FVector2 vrA = B2Math.Add(vA, B2Math.CrossSV(wA, cp.AnchorA));
                    FP vn = B2Math.Dot(B2Math.Sub(vrB, vrA), normal);

                    FP impulse = -cp.NormalMass * (vn + c.Restitution * cp.RelativeVelocity);
                    FP newImpulse = FP.Max(cp.NormalImpulse + impulse, FP.Zero);
                    impulse = newImpulse - cp.NormalImpulse;
                    cp.NormalImpulse = newImpulse;

                    FVector2 P = B2Math.MulSV(impulse, normal);
                    vA = B2Math.MulSub(vA, mA, P);
                    wA -= iA * B2Math.Cross(cp.AnchorA, P);
                    vB = B2Math.MulAdd(vB, mB, P);
                    wB += iB * B2Math.Cross(cp.AnchorB, P);
                }

                Constraints[i] = c;

                if (c.IndexA != Core.NullIndex)
                {
                    var sa = States[c.IndexA]; sa.LinearVelocity = vA; sa.AngularVelocity = wA; States[c.IndexA] = sa;
                }
                if (c.IndexB != Core.NullIndex)
                {
                    var sb = States[c.IndexB]; sb.LinearVelocity = vB; sb.AngularVelocity = wB; States[c.IndexB] = sb;
                }
            }
        }
    }

    // ========================================================================
    // SIMD (FPW4) Contact Solve Jobs — per-color parallel
    // ========================================================================

    [BurstCompile]
    public struct WarmStartSimdJob : IJobParallelFor
    {
        [NativeDisableContainerSafetyRestriction] public BodyStateSoA SoA;
        public NativeArray<ContactConstraintFPW4> Constraints;
        public int ContactCount;

        public void Execute(int i)
        {
            ref var c = ref UnsafeRef(ref Constraints, i);

            var bodyA = ContactSolver.GatherBodies_FP(in SoA, c.IndexA);
            var bodyB = ContactSolver.GatherBodies_FP(in SoA, c.IndexB);

            FVec2W4 normal = c.Normal;
            FVec2W4 tangent = new FVec2W4(normal.Y, FPW4.Neg(normal.X));

            {
                FVec2W4 P = FVec2W4.Add(
                    FVec2W4.MulSV(c.NormalImpulse1, normal),
                    FVec2W4.MulSV(c.TangentImpulse1, tangent));
                bodyA.W = FPW4.Sub(bodyA.W, FPW4.Mul(c.InvIA, FVec2W4.Cross(c.AnchorA1, P)));
                bodyA.V = FVec2W4.MulSub(bodyA.V, c.InvMassA, P);
                bodyB.W = FPW4.Add(bodyB.W, FPW4.Mul(c.InvIB, FVec2W4.Cross(c.AnchorB1, P)));
                bodyB.V = FVec2W4.MulAdd(bodyB.V, c.InvMassB, P);
            }

            int idx2 = Core.SimdWidth * i + Core.SimdWidth;
            if (idx2 <= ContactCount || true)
            {
                FVec2W4 P = FVec2W4.Add(
                    FVec2W4.MulSV(c.NormalImpulse2, normal),
                    FVec2W4.MulSV(c.TangentImpulse2, tangent));
                bodyA.W = FPW4.Sub(bodyA.W, FPW4.Mul(c.InvIA, FVec2W4.Cross(c.AnchorA2, P)));
                bodyA.V = FVec2W4.MulSub(bodyA.V, c.InvMassA, P);
                bodyB.W = FPW4.Add(bodyB.W, FPW4.Mul(c.InvIB, FVec2W4.Cross(c.AnchorB2, P)));
                bodyB.V = FVec2W4.MulAdd(bodyB.V, c.InvMassB, P);
            }

            ContactSolver.ScatterBodies_FP(ref SoA, c.IndexA, in bodyA);
            ContactSolver.ScatterBodies_FP(ref SoA, c.IndexB, in bodyB);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        static unsafe ref T UnsafeRef<T>(ref NativeArray<T> arr, int index) where T : struct
        {
            return ref Unity.Collections.LowLevel.Unsafe.UnsafeUtility.ArrayElementAsRef<T>(
                arr.GetUnsafePtr(), index);
        }
    }

    [BurstCompile]
    public struct SolveContactsSimdJob : IJobParallelFor
    {
        [NativeDisableContainerSafetyRestriction] public BodyStateSoA SoA;
        public NativeArray<ContactConstraintFPW4> Constraints;
        public int ContactCount;
        public FPW4 InvH;
        public FPW4 Pushout;
        public byte UseBias;

        public void Execute(int i)
        {
            bool useBias = UseBias != 0;
            ref var c = ref UnsafeRef(ref Constraints, i);

            var bodyA = ContactSolver.GatherBodies_FP(in SoA, c.IndexA);
            var bodyB = ContactSolver.GatherBodies_FP(in SoA, c.IndexB);

            FVec2W4 normal = c.Normal;
            FVec2W4 tangent = new FVec2W4(normal.Y, FPW4.Neg(normal.X));

            FVec2W4 dpA = bodyA.Dp;
            FVec2W4 dpB = bodyB.Dp;
            FVec2W4 dp = FVec2W4.Sub(dpB, dpA);

            SolvePoint(ref c.AnchorA1, ref c.AnchorB1, ref c.NormalMass1,
                ref c.NormalImpulse1, ref c.TangentImpulse1, ref c.MaxNormalImpulse1,
                ref c.BaseSeparation1, ref c.TangentMass1,
                ref bodyA, ref bodyB, c.InvMassA, c.InvMassB, c.InvIA, c.InvIB,
                normal, tangent, c.Friction, c.BiasRate, c.MassScale, c.ImpulseScale,
                dp, InvH, Pushout, useBias);

            SolvePoint(ref c.AnchorA2, ref c.AnchorB2, ref c.NormalMass2,
                ref c.NormalImpulse2, ref c.TangentImpulse2, ref c.MaxNormalImpulse2,
                ref c.BaseSeparation2, ref c.TangentMass2,
                ref bodyA, ref bodyB, c.InvMassA, c.InvMassB, c.InvIA, c.InvIB,
                normal, tangent, c.Friction, c.BiasRate, c.MassScale, c.ImpulseScale,
                dp, InvH, Pushout, useBias);

            ContactSolver.ScatterBodies_FP(ref SoA, c.IndexA, in bodyA);
            ContactSolver.ScatterBodies_FP(ref SoA, c.IndexB, in bodyB);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        static void SolvePoint(
            ref FVec2W4 anchorA, ref FVec2W4 anchorB, ref FPW4 normalMass,
            ref FPW4 normalImpulse, ref FPW4 tangentImpulse, ref FPW4 maxNormalImpulse,
            ref FPW4 baseSeparation, ref FPW4 tangentMass,
            ref BodyStateFPW4 bodyA, ref BodyStateFPW4 bodyB,
            FPW4 invMassA, FPW4 invMassB, FPW4 invIA, FPW4 invIB,
            FVec2W4 normal, FVec2W4 tangent, FPW4 friction,
            FPW4 biasRate, FPW4 massScale, FPW4 impulseScale,
            FVec2W4 dp, FPW4 invH, FPW4 pushout, bool useBias)
        {
            FVec2W4 rA = FRotW4.RotateVector(bodyA.Dq, anchorA);
            FVec2W4 rB = FRotW4.RotateVector(bodyB.Dq, anchorB);
            FVec2W4 ds = FVec2W4.Add(dp, FVec2W4.Sub(rB, rA));
            FPW4 s = FPW4.Add(FVec2W4.Dot(ds, normal), baseSeparation);

            FPW4 velocityBias;
            FPW4 ms;
            FPW4 isc;
            FPW4 positiveMask = FPW4.CmpGt(s, FPW4.Zero);

            if (useBias)
            {
                FPW4 softBias = FPW4.Max(FPW4.Mul(biasRate, s), FPW4.Neg(pushout));
                velocityBias = FPW4.Blend(softBias, FPW4.Mul(s, invH), positiveMask);
                ms = FPW4.Blend(massScale, FPW4.Broadcast(FP.One), positiveMask);
                isc = FPW4.Blend(impulseScale, FPW4.Zero, positiveMask);
            }
            else
            {
                velocityBias = FPW4.Blend(FPW4.Zero, FPW4.Mul(s, invH), positiveMask);
                ms = FPW4.Broadcast(FP.One);
                isc = FPW4.Zero;
            }

            FVec2W4 vrA = FVec2W4.Add(bodyA.V, FVec2W4.CrossSV(bodyA.W, rA));
            FVec2W4 vrB = FVec2W4.Add(bodyB.V, FVec2W4.CrossSV(bodyB.W, rB));
            FPW4 vn = FVec2W4.Dot(FVec2W4.Sub(vrB, vrA), normal);

            FPW4 impulse = FPW4.Neg(FPW4.Add(
                FPW4.Mul(FPW4.Mul(normalMass, ms), FPW4.Add(vn, velocityBias)),
                FPW4.Mul(isc, normalImpulse)));
            FPW4 newImp = FPW4.Max(FPW4.Add(normalImpulse, impulse), FPW4.Zero);
            impulse = FPW4.Sub(newImp, normalImpulse);
            normalImpulse = newImp;
            maxNormalImpulse = FPW4.Max(maxNormalImpulse, impulse);

            FVec2W4 P = FVec2W4.MulSV(impulse, normal);
            bodyA.W = FPW4.Sub(bodyA.W, FPW4.Mul(invIA, FVec2W4.Cross(rA, P)));
            bodyA.V = FVec2W4.MulSub(bodyA.V, invMassA, P);
            bodyB.W = FPW4.Add(bodyB.W, FPW4.Mul(invIB, FVec2W4.Cross(rB, P)));
            bodyB.V = FVec2W4.MulAdd(bodyB.V, invMassB, P);

            // Tangent (friction)
            FVec2W4 vrA2 = FVec2W4.Add(bodyA.V, FVec2W4.CrossSV(bodyA.W, rA));
            FVec2W4 vrB2 = FVec2W4.Add(bodyB.V, FVec2W4.CrossSV(bodyB.W, rB));
            FPW4 vt = FVec2W4.Dot(FVec2W4.Sub(vrB2, vrA2), tangent);

            FPW4 tImpulse = FPW4.Mul(tangentMass, FPW4.Neg(vt));
            FPW4 maxFric = FPW4.Mul(friction, normalImpulse);
            FPW4 newTImp = FPW4.Min(FPW4.Max(FPW4.Add(tangentImpulse, tImpulse), FPW4.Neg(maxFric)), maxFric);
            tImpulse = FPW4.Sub(newTImp, tangentImpulse);
            tangentImpulse = newTImp;

            FVec2W4 Pt = FVec2W4.MulSV(tImpulse, tangent);
            bodyA.W = FPW4.Sub(bodyA.W, FPW4.Mul(invIA, FVec2W4.Cross(rA, Pt)));
            bodyA.V = FVec2W4.MulSub(bodyA.V, invMassA, Pt);
            bodyB.W = FPW4.Add(bodyB.W, FPW4.Mul(invIB, FVec2W4.Cross(rB, Pt)));
            bodyB.V = FVec2W4.MulAdd(bodyB.V, invMassB, Pt);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        static unsafe ref T UnsafeRef<T>(ref NativeArray<T> arr, int index) where T : struct
        {
            return ref UnsafeUtility.ArrayElementAsRef<T>(arr.GetUnsafePtr(), index);
        }
    }

    [BurstCompile]
    public struct ApplyRestitutionSimdJob : IJobParallelFor
    {
        [NativeDisableContainerSafetyRestriction] public BodyStateSoA SoA;
        public NativeArray<ContactConstraintFPW4> Constraints;
        public FPW4 Threshold;

        public void Execute(int i)
        {
            ref var c = ref UnsafeRef(ref Constraints, i);
            FPW4 restitution = c.Restitution;
            FPW4 hasRestitution = FPW4.CmpGt(FPW4.Max(restitution, FPW4.Neg(restitution)), FPW4.Zero);

            var bodyA = ContactSolver.GatherBodies_FP(in SoA, c.IndexA);
            var bodyB = ContactSolver.GatherBodies_FP(in SoA, c.IndexB);
            FVec2W4 normal = c.Normal;

            ApplyRestitutionPoint(ref c.AnchorA1, ref c.AnchorB1, ref c.NormalMass1,
                ref c.NormalImpulse1, ref c.MaxNormalImpulse1, ref c.RelativeVelocity1,
                ref bodyA, ref bodyB, c.InvMassA, c.InvMassB, c.InvIA, c.InvIB,
                normal, restitution, Threshold);

            ApplyRestitutionPoint(ref c.AnchorA2, ref c.AnchorB2, ref c.NormalMass2,
                ref c.NormalImpulse2, ref c.MaxNormalImpulse2, ref c.RelativeVelocity2,
                ref bodyA, ref bodyB, c.InvMassA, c.InvMassB, c.InvIA, c.InvIB,
                normal, restitution, Threshold);

            ContactSolver.ScatterBodies_FP(ref SoA, c.IndexA, in bodyA);
            ContactSolver.ScatterBodies_FP(ref SoA, c.IndexB, in bodyB);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        static void ApplyRestitutionPoint(
            ref FVec2W4 anchorA, ref FVec2W4 anchorB, ref FPW4 normalMass,
            ref FPW4 normalImpulse, ref FPW4 maxNormalImpulse, ref FPW4 relVelocity,
            ref BodyStateFPW4 bodyA, ref BodyStateFPW4 bodyB,
            FPW4 invMassA, FPW4 invMassB, FPW4 invIA, FPW4 invIB,
            FVec2W4 normal, FPW4 restitution, FPW4 threshold)
        {
            FPW4 skip = FPW4.Or(
                FPW4.CmpGt(relVelocity, FPW4.Neg(threshold)),
                FPW4.CmpEq(maxNormalImpulse, FPW4.Zero));

            FVec2W4 vrA = FVec2W4.Add(bodyA.V, FVec2W4.CrossSV(bodyA.W, anchorA));
            FVec2W4 vrB = FVec2W4.Add(bodyB.V, FVec2W4.CrossSV(bodyB.W, anchorB));
            FPW4 vn = FVec2W4.Dot(FVec2W4.Sub(vrB, vrA), normal);

            FPW4 impulse = FPW4.Neg(FPW4.Mul(normalMass,
                FPW4.Add(vn, FPW4.Mul(restitution, relVelocity))));
            FPW4 newImp = FPW4.Max(FPW4.Add(normalImpulse, impulse), FPW4.Zero);
            impulse = FPW4.Blend(FPW4.Zero, FPW4.Sub(newImp, normalImpulse), skip);
            normalImpulse = FPW4.Blend(newImp, normalImpulse, skip);

            FVec2W4 P = FVec2W4.MulSV(impulse, normal);
            bodyA.W = FPW4.Sub(bodyA.W, FPW4.Mul(invIA, FVec2W4.Cross(anchorA, P)));
            bodyA.V = FVec2W4.MulSub(bodyA.V, invMassA, P);
            bodyB.W = FPW4.Add(bodyB.W, FPW4.Mul(invIB, FVec2W4.Cross(anchorB, P)));
            bodyB.V = FVec2W4.MulAdd(bodyB.V, invMassB, P);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        static unsafe ref T UnsafeRef<T>(ref NativeArray<T> arr, int index) where T : struct
        {
            return ref UnsafeUtility.ArrayElementAsRef<T>(arr.GetUnsafePtr(), index);
        }
    }

    [BurstCompile]
    public struct StoreImpulsesSimdJob : IJobParallelFor
    {
        [ReadOnly] public NativeArray<ContactConstraintFPW4> Constraints;
        public NativeArray<Manifold> ContactManifolds;
        public NativeArray<int> ContactIndicesForColor;
        public int ContactCount;

        public void Execute(int i)
        {
            var c = Constraints[i];
            for (int lane = 0; lane < Core.SimdWidth; lane++)
            {
                int idx = Core.SimdWidth * i + lane;
                if (idx >= ContactCount) break;

                int contactIdx = ContactIndicesForColor[idx];
                if (contactIdx < 0) continue;

                var m = ContactManifolds[contactIdx];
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
                ContactManifolds[contactIdx] = m;
            }
        }
    }
}
