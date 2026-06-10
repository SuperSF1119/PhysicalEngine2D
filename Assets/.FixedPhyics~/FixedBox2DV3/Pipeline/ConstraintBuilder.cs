using Box2DSharp.Common;
using Unity.Burst;
using Unity.Collections;
using Unity.Mathematics;
using FixedBox2DV3.Integration.ECS;
using FixedBox2DV3.Simd;

namespace FixedBox2DV3.Pipeline
{
    /// <summary>
    /// Builds ContactConstraintFPW4 (and overflow scalar constraints) from native contact
    /// arrays. Replaces the managed Solver.PrepareContacts() + ContactSolver.PrepareContactsTask().
    /// Graph coloring is deterministic and sequential (NativeConstraintGraph).
    /// </summary>
    [BurstCompile]
    public static class ConstraintBuilder
    {
        /// <summary>
        /// Assign active touching contacts to graph colors and build SIMD constraints.
        /// Must run on main thread (sequential for determinism).
        /// </summary>
        public static void PrepareConstraints(ref PipelineContext ctx, ref NativeConstraintGraph graph)
        {
            int contactCount = ctx.ActiveContactCount;
            int bodyCapacity = ctx.AwakeBodyCount + 1;
            graph.Clear();

            var touchingIndices = new NativeList<int>(contactCount, Allocator.Temp);

            for (int i = 0; i < contactCount; i++)
            {
                var flags = ctx.ContactFlags[i];
                if (!flags.IsSet(ContactSimFlags.TouchingFlag)) continue;

                var manifold = ctx.ContactManifolds[i];
                if (manifold.PointCount == 0) continue;

                touchingIndices.Add(i);
            }

            int touchingCount = touchingIndices.Length;
            if (touchingCount == 0)
            {
                ctx.ActiveColorCount = 0;
                ctx.OverflowCount = 0;
                touchingIndices.Dispose();
                return;
            }

            var contactColorAssignment = new NativeArray<int>(touchingCount, Allocator.Temp);
            var colorContactLists = new NativeList<int>(touchingCount, Allocator.Temp);
            var colorStarts = new NativeList<int>(Core.GraphColorCount, Allocator.Temp);
            var colorCounts_temp = new NativeArray<int>(Core.GraphColorCount, Allocator.Temp);

            for (int t = 0; t < touchingCount; t++)
            {
                int ci = touchingIndices[t];
                int simA = ctx.ContactBodySimA[ci];
                int simB = ctx.ContactBodySimB[ci];
                int colorIdx = graph.AssignContact(ci, simA, simB);
                contactColorAssignment[t] = colorIdx;
                colorCounts_temp[colorIdx] = colorCounts_temp[colorIdx] + 1;
            }

            int totalSimdConstraints = 0;
            int overflowCount = colorCounts_temp[Core.OverflowIndex];
            int activeColorCount = 0;

            for (int c = 0; c < Core.OverflowIndex; c++)
            {
                int count = colorCounts_temp[c];
                if (count > 0) activeColorCount = c + 1;
                int simdCount = (count + Core.SimdWidth - 1) / Core.SimdWidth;
                colorStarts.Add(totalSimdConstraints);
                totalSimdConstraints += simdCount;
            }
            colorStarts.Add(totalSimdConstraints);

            if (ctx.SimdConstraints.IsCreated && ctx.SimdConstraints.Length < totalSimdConstraints)
            {
                ctx.SimdConstraints.Dispose();
                ctx.SimdConstraints = default;
            }
            if (!ctx.SimdConstraints.IsCreated && totalSimdConstraints > 0)
                ctx.SimdConstraints = new NativeArray<ContactConstraintFPW4>(totalSimdConstraints, Allocator.TempJob);

            if (ctx.OverflowConstraints.IsCreated && ctx.OverflowConstraints.Length < overflowCount)
            {
                ctx.OverflowConstraints.Dispose();
                ctx.OverflowConstraints = default;
            }
            if (!ctx.OverflowConstraints.IsCreated && overflowCount > 0)
                ctx.OverflowConstraints = new NativeArray<ContactConstraintScalar>(overflowCount, Allocator.TempJob);

            if (!ctx.ColorOffsets.IsCreated)
                ctx.ColorOffsets = new NativeArray<int>(Core.GraphColorCount, Allocator.TempJob);
            if (!ctx.ColorSimdCounts.IsCreated)
                ctx.ColorSimdCounts = new NativeArray<int>(Core.GraphColorCount, Allocator.TempJob);
            if (!ctx.ColorContactCounts.IsCreated)
                ctx.ColorContactCounts = new NativeArray<int>(Core.GraphColorCount, Allocator.TempJob);

            for (int c = 0; c < Core.OverflowIndex; c++)
            {
                ctx.ColorOffsets[c] = colorStarts[c];
                int count = colorCounts_temp[c];
                ctx.ColorContactCounts[c] = count;
                ctx.ColorSimdCounts[c] = (count + Core.SimdWidth - 1) / Core.SimdWidth;
            }
            ctx.ActiveColorCount = activeColorCount;
            ctx.OverflowCount = overflowCount;

            var colorSlotCounters = new NativeArray<int>(Core.GraphColorCount, Allocator.Temp);
            var colorContactIndices = new NativeArray<int>(touchingCount, Allocator.Temp);
            var colorContactBaseOffset = new NativeArray<int>(Core.GraphColorCount, Allocator.Temp);
            {
                int offset = 0;
                for (int c = 0; c < Core.GraphColorCount; c++)
                {
                    colorContactBaseOffset[c] = offset;
                    offset += colorCounts_temp[c];
                }
            }

            for (int t = 0; t < touchingCount; t++)
            {
                int colorIdx = contactColorAssignment[t];
                int slotInColor = colorSlotCounters[colorIdx];
                colorSlotCounters[colorIdx] = slotInColor + 1;
                colorContactIndices[colorContactBaseOffset[colorIdx] + slotInColor] = touchingIndices[t];
            }

            FP warmStartScale = ctx.EnableWarmStarting != 0 ? FP.One : FP.Zero;

            for (int c = 0; c < Core.OverflowIndex; c++)
            {
                int count = colorCounts_temp[c];
                if (count == 0) continue;
                int simdCount = ctx.ColorSimdCounts[c];
                int baseOff = colorContactBaseOffset[c];
                int constraintOff = ctx.ColorOffsets[c];

                BuildSimdConstraintsForColor(
                    ref ctx, colorContactIndices, baseOff, count,
                    constraintOff, simdCount, warmStartScale);
            }

            if (overflowCount > 0)
            {
                int baseOff = colorContactBaseOffset[Core.OverflowIndex];
                BuildOverflowConstraints(
                    ref ctx, colorContactIndices, baseOff, overflowCount, warmStartScale);
            }

            contactColorAssignment.Dispose();
            colorContactLists.Dispose();
            colorStarts.Dispose();
            colorCounts_temp.Dispose();
            colorSlotCounters.Dispose();
            colorContactIndices.Dispose();
            colorContactBaseOffset.Dispose();
            touchingIndices.Dispose();
        }

        static void BuildSimdConstraintsForColor(
            ref PipelineContext ctx,
            NativeArray<int> colorContactIndices, int baseOffset, int contactCount,
            int constraintOffset, int simdCount,
            FP warmStartScale)
        {
            for (int si = 0; si < simdCount; si++)
            {
                var c = new ContactConstraintFPW4();
                var idxA = new int4(Core.NullIndex);
                var idxB = new int4(Core.NullIndex);

                var invMassA = new FixedArray4<FP>(); var invMassB = new FixedArray4<FP>();
                var invIA = new FixedArray4<FP>(); var invIB = new FixedArray4<FP>();
                var normalX = new FixedArray4<FP>(); var normalY = new FixedArray4<FP>();
                var friction = new FixedArray4<FP>(); var restitution = new FixedArray4<FP>();
                var biasRate = new FixedArray4<FP>(); var massScale = new FixedArray4<FP>(); var impulseScale = new FixedArray4<FP>();
                var a1x = new FixedArray4<FP>(); var a1y = new FixedArray4<FP>(); var b1x = new FixedArray4<FP>(); var b1y = new FixedArray4<FP>();
                var sep1 = new FixedArray4<FP>(); var ni1 = new FixedArray4<FP>(); var ti1 = new FixedArray4<FP>(); var mni1 = new FixedArray4<FP>();
                var nm1 = new FixedArray4<FP>(); var tm1 = new FixedArray4<FP>(); var rv1 = new FixedArray4<FP>();
                var a2x = new FixedArray4<FP>(); var a2y = new FixedArray4<FP>(); var b2x = new FixedArray4<FP>(); var b2y = new FixedArray4<FP>();
                var sep2 = new FixedArray4<FP>(); var ni2 = new FixedArray4<FP>(); var ti2 = new FixedArray4<FP>(); var mni2 = new FixedArray4<FP>();
                var nm2 = new FixedArray4<FP>(); var tm2 = new FixedArray4<FP>(); var rv2 = new FixedArray4<FP>();

                for (int lane = 0; lane < Core.SimdWidth; lane++)
                {
                    int ci_index = Core.SimdWidth * si + lane;
                    if (ci_index >= contactCount)
                    {
                        idxA[lane] = Core.NullIndex;
                        idxB[lane] = Core.NullIndex;
                        continue;
                    }

                    int ci = colorContactIndices[baseOffset + ci_index];
                    int simA = ctx.ContactBodySimA[ci];
                    int simB = ctx.ContactBodySimB[ci];
                    idxA[lane] = simA;
                    idxB[lane] = simB;

                    FP mA = ctx.ContactInvMassA[ci];
                    FP iA = ctx.ContactInvIA[ci];
                    FP mB = ctx.ContactInvMassB[ci];
                    FP iB = ctx.ContactInvIB[ci];
                    invMassA[lane] = mA; invMassB[lane] = mB;
                    invIA[lane] = iA; invIB[lane] = iB;

                    Softness soft = (simA == Core.NullIndex || simB == Core.NullIndex)
                        ? ctx.StaticSoftness : ctx.ContactSoftness;
                    biasRate[lane] = soft.BiasRate;
                    massScale[lane] = soft.MassScale;
                    impulseScale[lane] = soft.ImpulseScale;

                    var manifold = ctx.ContactManifolds[ci];
                    FVector2 normal = manifold.Normal;
                    normalX[lane] = normal.X;
                    normalY[lane] = normal.Y;
                    friction[lane] = ctx.ContactFriction[ci];
                    restitution[lane] = ctx.ContactRestitution[ci];

                    FVector2 tangent = B2Math.RightPerp(normal);

                    FVector2 vA = FVector2.Zero, vB = FVector2.Zero;
                    FP wA = FP.Zero, wB = FP.Zero;
                    if (simA != Core.NullIndex)
                    {
                        var stA = ctx.BodyStates[simA];
                        vA = stA.LinearVelocity; wA = stA.AngularVelocity;
                    }
                    if (simB != Core.NullIndex)
                    {
                        var stB = ctx.BodyStates[simB];
                        vB = stB.LinearVelocity; wB = stB.AngularVelocity;
                    }

                    BuildPointData(manifold, 0, normal, tangent, mA, mB, iA, iB, vA, wA, vB, wB, warmStartScale,
                        out a1x[lane], out a1y[lane], out b1x[lane], out b1y[lane],
                        out sep1[lane], out ni1[lane], out ti1[lane], out mni1[lane],
                        out nm1[lane], out tm1[lane], out rv1[lane]);

                    if (manifold.PointCount == 2)
                    {
                        BuildPointData(manifold, 1, normal, tangent, mA, mB, iA, iB, vA, wA, vB, wB, warmStartScale,
                            out a2x[lane], out a2y[lane], out b2x[lane], out b2y[lane],
                            out sep2[lane], out ni2[lane], out ti2[lane], out mni2[lane],
                            out nm2[lane], out tm2[lane], out rv2[lane]);
                    }
                }

                c.IndexA = idxA;
                c.IndexB = idxB;
                c.InvMassA = new FPW4(invMassA[0], invMassA[1], invMassA[2], invMassA[3]);
                c.InvMassB = new FPW4(invMassB[0], invMassB[1], invMassB[2], invMassB[3]);
                c.InvIA = new FPW4(invIA[0], invIA[1], invIA[2], invIA[3]);
                c.InvIB = new FPW4(invIB[0], invIB[1], invIB[2], invIB[3]);
                c.Normal = new FVec2W4(
                    new FPW4(normalX[0], normalX[1], normalX[2], normalX[3]),
                    new FPW4(normalY[0], normalY[1], normalY[2], normalY[3]));
                c.Friction = new FPW4(friction[0], friction[1], friction[2], friction[3]);
                c.Restitution = new FPW4(restitution[0], restitution[1], restitution[2], restitution[3]);
                c.BiasRate = new FPW4(biasRate[0], biasRate[1], biasRate[2], biasRate[3]);
                c.MassScale = new FPW4(massScale[0], massScale[1], massScale[2], massScale[3]);
                c.ImpulseScale = new FPW4(impulseScale[0], impulseScale[1], impulseScale[2], impulseScale[3]);

                c.AnchorA1 = new FVec2W4(new FPW4(a1x[0], a1x[1], a1x[2], a1x[3]), new FPW4(a1y[0], a1y[1], a1y[2], a1y[3]));
                c.AnchorB1 = new FVec2W4(new FPW4(b1x[0], b1x[1], b1x[2], b1x[3]), new FPW4(b1y[0], b1y[1], b1y[2], b1y[3]));
                c.BaseSeparation1 = new FPW4(sep1[0], sep1[1], sep1[2], sep1[3]);
                c.NormalImpulse1 = new FPW4(ni1[0], ni1[1], ni1[2], ni1[3]);
                c.TangentImpulse1 = new FPW4(ti1[0], ti1[1], ti1[2], ti1[3]);
                c.MaxNormalImpulse1 = new FPW4(mni1[0], mni1[1], mni1[2], mni1[3]);
                c.NormalMass1 = new FPW4(nm1[0], nm1[1], nm1[2], nm1[3]);
                c.TangentMass1 = new FPW4(tm1[0], tm1[1], tm1[2], tm1[3]);
                c.RelativeVelocity1 = new FPW4(rv1[0], rv1[1], rv1[2], rv1[3]);

                c.AnchorA2 = new FVec2W4(new FPW4(a2x[0], a2x[1], a2x[2], a2x[3]), new FPW4(a2y[0], a2y[1], a2y[2], a2y[3]));
                c.AnchorB2 = new FVec2W4(new FPW4(b2x[0], b2x[1], b2x[2], b2x[3]), new FPW4(b2y[0], b2y[1], b2y[2], b2y[3]));
                c.BaseSeparation2 = new FPW4(sep2[0], sep2[1], sep2[2], sep2[3]);
                c.NormalImpulse2 = new FPW4(ni2[0], ni2[1], ni2[2], ni2[3]);
                c.TangentImpulse2 = new FPW4(ti2[0], ti2[1], ti2[2], ti2[3]);
                c.MaxNormalImpulse2 = new FPW4(mni2[0], mni2[1], mni2[2], mni2[3]);
                c.NormalMass2 = new FPW4(nm2[0], nm2[1], nm2[2], nm2[3]);
                c.TangentMass2 = new FPW4(tm2[0], tm2[1], tm2[2], tm2[3]);
                c.RelativeVelocity2 = new FPW4(rv2[0], rv2[1], rv2[2], rv2[3]);

                ctx.SimdConstraints[constraintOffset + si] = c;
            }
        }

        static void BuildPointData(
            in Manifold manifold, int pointIdx,
            FVector2 normal, FVector2 tangent,
            FP mA, FP mB, FP iA, FP iB,
            FVector2 vA, FP wA, FVector2 vB, FP wB,
            FP warmStartScale,
            out FP ax, out FP ay, out FP bx, out FP by,
            out FP baseSep, out FP ni, out FP ti, out FP mni,
            out FP normalMass, out FP tangentMass, out FP relVel)
        {
            ref readonly ManifoldPoint mp = ref manifold.Points[pointIdx];
            FVector2 rA = mp.AnchorA;
            FVector2 rB = mp.AnchorB;
            ax = rA.X; ay = rA.Y;
            bx = rB.X; by = rB.Y;
            baseSep = mp.Separation - B2Math.Dot(B2Math.Sub(rB, rA), normal);
            ni = warmStartScale * mp.NormalImpulse;
            ti = warmStartScale * mp.TangentImpulse;
            mni = FP.Zero;

            FP rnA = B2Math.Cross(rA, normal);
            FP rnB = B2Math.Cross(rB, normal);
            FP kNormal = mA + mB + iA * rnA * rnA + iB * rnB * rnB;
            normalMass = kNormal > FP.Zero ? FP.One / kNormal : FP.Zero;

            FP rtA = B2Math.Cross(rA, tangent);
            FP rtB = B2Math.Cross(rB, tangent);
            FP kTangent = mA + mB + iA * rtA * rtA + iB * rtB * rtB;
            tangentMass = kTangent > FP.Zero ? FP.One / kTangent : FP.Zero;

            FVector2 vrA = B2Math.Add(vA, B2Math.CrossSV(wA, rA));
            FVector2 vrB = B2Math.Add(vB, B2Math.CrossSV(wB, rB));
            relVel = B2Math.Dot(normal, B2Math.Sub(vrB, vrA));
        }

        static void BuildOverflowConstraints(
            ref PipelineContext ctx,
            NativeArray<int> colorContactIndices, int baseOffset, int count,
            FP warmStartScale)
        {
            for (int i = 0; i < count; i++)
            {
                int ci = colorContactIndices[baseOffset + i];
                int simA = ctx.ContactBodySimA[ci];
                int simB = ctx.ContactBodySimB[ci];

                var manifold = ctx.ContactManifolds[ci];
                FVector2 normal = manifold.Normal;
                FVector2 tangent = B2Math.RightPerp(normal);

                FP mA = ctx.ContactInvMassA[ci], iA = ctx.ContactInvIA[ci];
                FP mB = ctx.ContactInvMassB[ci], iB = ctx.ContactInvIB[ci];

                FVector2 vA = FVector2.Zero, vB = FVector2.Zero;
                FP wA = FP.Zero, wB = FP.Zero;
                if (simA != Core.NullIndex) { var s = ctx.BodyStates[simA]; vA = s.LinearVelocity; wA = s.AngularVelocity; }
                if (simB != Core.NullIndex) { var s = ctx.BodyStates[simB]; vB = s.LinearVelocity; wB = s.AngularVelocity; }

                Softness soft = (simA == Core.NullIndex || simB == Core.NullIndex)
                    ? ctx.StaticSoftness : ctx.ContactSoftness;

                var oc = new ContactConstraintScalar
                {
                    IndexA = simA,
                    IndexB = simB,
                    Normal = normal,
                    Friction = ctx.ContactFriction[ci],
                    Restitution = ctx.ContactRestitution[ci],
                    InvMassA = mA, InvIA = iA,
                    InvMassB = mB, InvIB = iB,
                    Softness = soft,
                    PointCount = manifold.PointCount
                };

                BuildOverflowPoint(ref oc.Point1, manifold, 0, normal, tangent, mA, mB, iA, iB, vA, wA, vB, wB, warmStartScale);
                if (manifold.PointCount == 2)
                    BuildOverflowPoint(ref oc.Point2, manifold, 1, normal, tangent, mA, mB, iA, iB, vA, wA, vB, wB, warmStartScale);

                ctx.OverflowConstraints[i] = oc;
            }
        }

        static void BuildOverflowPoint(
            ref ContactConstraintPoint cp,
            in Manifold manifold, int pointIdx,
            FVector2 normal, FVector2 tangent,
            FP mA, FP mB, FP iA, FP iB,
            FVector2 vA, FP wA, FVector2 vB, FP wB,
            FP warmStartScale)
        {
            ref readonly ManifoldPoint mp = ref manifold.Points[pointIdx];
            cp.AnchorA = mp.AnchorA;
            cp.AnchorB = mp.AnchorB;
            cp.BaseSeparation = mp.Separation - B2Math.Dot(B2Math.Sub(mp.AnchorB, mp.AnchorA), normal);
            cp.NormalImpulse = warmStartScale * mp.NormalImpulse;
            cp.TangentImpulse = warmStartScale * mp.TangentImpulse;
            cp.MaxNormalImpulse = FP.Zero;

            FP rnA = B2Math.Cross(mp.AnchorA, normal);
            FP rnB = B2Math.Cross(mp.AnchorB, normal);
            FP kN = mA + mB + iA * rnA * rnA + iB * rnB * rnB;
            cp.NormalMass = kN > FP.Zero ? FP.One / kN : FP.Zero;

            FP rtA = B2Math.Cross(mp.AnchorA, tangent);
            FP rtB = B2Math.Cross(mp.AnchorB, tangent);
            FP kT = mA + mB + iA * rtA * rtA + iB * rtB * rtB;
            cp.TangentMass = kT > FP.Zero ? FP.One / kT : FP.Zero;

            FVector2 vrA = B2Math.Add(vA, B2Math.CrossSV(wA, mp.AnchorA));
            FVector2 vrB = B2Math.Add(vB, B2Math.CrossSV(wB, mp.AnchorB));
            cp.RelativeVelocity = B2Math.Dot(normal, B2Math.Sub(vrB, vrA));
        }
    }
}
