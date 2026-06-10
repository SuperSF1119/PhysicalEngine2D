using System.Diagnostics;
using Box2DSharp.Common;

namespace FixedBox2DV3
{
    public static class PrismaticJointFunc
    {
        public static void PreparePrismaticJoint(ref JointSim simBase, JointStepContext context)
        {
            Debug.Assert(simBase.Type == JointType.PrismaticJoint);

            int idA = simBase.BodyIdA;
            int idB = simBase.BodyIdB;

            var world = context.World;
            var bodies = world.BodyArray;

            JointStepContext.CheckIndex(bodies, idA);
            JointStepContext.CheckIndex(bodies, idB);

            Body bodyA = bodies[idA];
            Body bodyB = bodies[idB];

            Debug.Assert(bodyA.SetIndex == SolverSetType.AwakeSet || bodyB.SetIndex == SolverSetType.AwakeSet);
            JointStepContext.CheckIndex(world.SolverSetArray, bodyA.SetIndex);
            JointStepContext.CheckIndex(world.SolverSetArray, bodyB.SetIndex);

            SolverSet setA = world.SolverSetArray[bodyA.SetIndex];
            SolverSet setB = world.SolverSetArray[bodyB.SetIndex];

            int localIndexA = bodyA.LocalIndex;
            int localIndexB = bodyB.LocalIndex;

            Debug.Assert(0 <= localIndexA && localIndexA <= setA.Sims.Count);
            Debug.Assert(0 <= localIndexB && localIndexB <= setB.Sims.Count);

            BodySim bodySimA = setA.Sims.Data[bodyA.LocalIndex];
            BodySim bodySimB = setB.Sims.Data[bodyB.LocalIndex];

            FP mA = bodySimA.InvMass;
            FP iA = bodySimA.InvInertia;
            FP mB = bodySimB.InvMass;
            FP iB = bodySimB.InvInertia;

            simBase.InvMassA = mA;
            simBase.InvMassB = mB;
            simBase.InvIA = iA;
            simBase.InvIB = iB;

            ref PrismaticJoint joint = ref simBase.Joint.PrismaticJoint;
            joint.IndexA = bodyA.SetIndex == SolverSetType.AwakeSet ? localIndexA : Core.NullIndex;
            joint.IndexB = bodyB.SetIndex == SolverSetType.AwakeSet ? localIndexB : Core.NullIndex;

            Rot qA = bodySimA.Transform.Q;
            Rot qB = bodySimB.Transform.Q;

            joint.AnchorA = B2Math.RotateVector(qA, B2Math.Sub(simBase.LocalOriginAnchorA, bodySimA.LocalCenter));
            joint.AnchorB = B2Math.RotateVector(qB, B2Math.Sub(simBase.LocalOriginAnchorB, bodySimB.LocalCenter));
            joint.AxisA = B2Math.RotateVector(qA, joint.LocalAxisA);
            joint.DeltaCenter = B2Math.Sub(bodySimB.Center, bodySimA.Center);
            joint.DeltaAngle = B2Math.RelativeAngle(qB, qA) - joint.ReferenceAngle;

            FVector2 rA = joint.AnchorA;
            FVector2 rB = joint.AnchorB;

            FVector2 d = B2Math.Add(joint.DeltaCenter, B2Math.Sub(rB, rA));
            FP a1 = B2Math.Cross(B2Math.Add(d, rA), joint.AxisA);
            FP a2 = B2Math.Cross(rB, joint.AxisA);

            FP k = mA + mB + iA * a1 * a1 + iB * a2 * a2;
            joint.AxialMass = k > FP.Zero ? FP.One / k : FP.Zero;

            joint.SpringSoftness = Softness.MakeSoft(joint.Hertz, joint.DampingRatio, context.H);

            if (context.EnableWarmStarting == false)
            {
                joint.Impulse = FVector2.Zero;
                joint.SpringImpulse = FP.Zero;
                joint.MotorImpulse = FP.Zero;
                joint.LowerImpulse = FP.Zero;
                joint.UpperImpulse = FP.Zero;
            }
        }

        public static void WarmStartPrismaticJoint(ref JointSim simBase, JointStepContext context)
        {
            Debug.Assert(simBase.Type == JointType.PrismaticJoint);

            FP mA = simBase.InvMassA;
            FP mB = simBase.InvMassB;
            FP iA = simBase.InvIA;
            FP iB = simBase.InvIB;

            BodyState dummyState = BodyState.Identity;

            ref PrismaticJoint joint = ref simBase.Joint.PrismaticJoint;

            ref BodyState stateA = ref joint.IndexA == Core.NullIndex ? ref dummyState : ref context.States[joint.IndexA];
            ref BodyState stateB = ref joint.IndexB == Core.NullIndex ? ref dummyState : ref context.States[joint.IndexB];

            FVector2 rA = B2Math.RotateVector(stateA.DeltaRotation, joint.AnchorA);
            FVector2 rB = B2Math.RotateVector(stateB.DeltaRotation, joint.AnchorB);

            FVector2 d = B2Math.Add(B2Math.Add(B2Math.Sub(stateB.DeltaPosition, stateA.DeltaPosition), joint.DeltaCenter), B2Math.Sub(rB, rA));
            FVector2 axisA = B2Math.RotateVector(stateA.DeltaRotation, joint.AxisA);

            FP a1 = B2Math.Cross(B2Math.Add(d, rA), axisA);
            FP a2 = B2Math.Cross(rB, axisA);
            FP axialImpulse = joint.SpringImpulse + joint.MotorImpulse + joint.LowerImpulse - joint.UpperImpulse;

            FVector2 perpA = B2Math.LeftPerp(axisA);
            FP s1 = B2Math.Cross(B2Math.Add(d, rA), perpA);
            FP s2 = B2Math.Cross(rB, perpA);
            FP perpImpulse = joint.Impulse.X;
            FP angleImpulse = joint.Impulse.Y;

            FVector2 P = B2Math.Add(B2Math.MulSV(axialImpulse, axisA), B2Math.MulSV(perpImpulse, perpA));
            FP LA = axialImpulse * a1 + perpImpulse * s1 + angleImpulse;
            FP LB = axialImpulse * a2 + perpImpulse * s2 + angleImpulse;

            stateA.LinearVelocity = B2Math.MulSub(stateA.LinearVelocity, mA, P);
            stateA.AngularVelocity -= iA * LA;
            stateB.LinearVelocity = B2Math.MulAdd(stateB.LinearVelocity, mB, P);
            stateB.AngularVelocity += iB * LB;
        }

        public static void SolvePrismaticJoint(ref JointSim simBase, JointStepContext context, bool useBias)
        {
            Debug.Assert(simBase.Type == JointType.PrismaticJoint);

            FP mA = simBase.InvMassA;
            FP mB = simBase.InvMassB;
            FP iA = simBase.InvIA;
            FP iB = simBase.InvIB;

            BodyState dummyState = BodyState.Identity;

            ref PrismaticJoint joint = ref simBase.Joint.PrismaticJoint;

            ref BodyState stateA = ref joint.IndexA == Core.NullIndex ? ref dummyState : ref context.States[joint.IndexA];
            ref BodyState stateB = ref joint.IndexB == Core.NullIndex ? ref dummyState : ref context.States[joint.IndexB];

            FVector2 vA = stateA.LinearVelocity;
            FP wA = stateA.AngularVelocity;
            FVector2 vB = stateB.LinearVelocity;
            FP wB = stateB.AngularVelocity;

            FVector2 rA = B2Math.RotateVector(stateA.DeltaRotation, joint.AnchorA);
            FVector2 rB = B2Math.RotateVector(stateB.DeltaRotation, joint.AnchorB);

            FVector2 d = B2Math.Add(B2Math.Add(B2Math.Sub(stateB.DeltaPosition, stateA.DeltaPosition), joint.DeltaCenter), B2Math.Sub(rB, rA));
            FVector2 axisA = B2Math.RotateVector(stateA.DeltaRotation, joint.AxisA);
            FP translation = B2Math.Dot(axisA, d);

            FP a1 = B2Math.Cross(B2Math.Add(d, rA), axisA);
            FP a2 = B2Math.Cross(rB, axisA);

            if (joint.EnableSpring)
            {
                FP C = translation;
                FP bias = joint.SpringSoftness.BiasRate * C;
                FP massScale = joint.SpringSoftness.MassScale;
                FP impulseScale = joint.SpringSoftness.ImpulseScale;

                FP Cdot = B2Math.Dot(axisA, B2Math.Sub(vB, vA)) + a2 * wB - a1 * wA;
                FP impulse = -massScale * joint.AxialMass * (Cdot + bias) - impulseScale * joint.SpringImpulse;
                joint.SpringImpulse += impulse;

                FVector2 P = B2Math.MulSV(impulse, axisA);
                FP LA = impulse * a1;
                FP LB = impulse * a2;

                vA = B2Math.MulSub(vA, mA, P);
                wA -= iA * LA;
                vB = B2Math.MulAdd(vB, mB, P);
                wB += iB * LB;
            }

            if (joint.EnableMotor)
            {
                FP Cdot = B2Math.Dot(axisA, B2Math.Sub(vB, vA)) + a2 * wB - a1 * wA;
                FP impulse = joint.AxialMass * (joint.MotorSpeed - Cdot);
                FP oldImpulse = joint.MotorImpulse;
                FP maxImpulse = context.H * joint.MaxMotorForce;
                joint.MotorImpulse = FP.Max(-maxImpulse, FP.Min(maxImpulse, joint.MotorImpulse + impulse));
                impulse = joint.MotorImpulse - oldImpulse;

                FVector2 P = B2Math.MulSV(impulse, axisA);
                FP LA = impulse * a1;
                FP LB = impulse * a2;

                vA = B2Math.MulSub(vA, mA, P);
                wA -= iA * LA;
                vB = B2Math.MulAdd(vB, mB, P);
                wB += iB * LB;
            }

            if (joint.EnableLimit)
            {
                {
                    FP C = translation - joint.LowerTranslation;
                    FP bias = FP.Zero;
                    FP massScale = FP.One;
                    FP impulseScale = FP.Zero;

                    if (C > FP.Zero)
                    {
                        bias = C * context.InvH;
                    }
                    else if (useBias)
                    {
                        bias = context.JointSoftness.BiasRate * C;
                        massScale = context.JointSoftness.MassScale;
                        impulseScale = context.JointSoftness.ImpulseScale;
                    }

                    FP oldImpulse = joint.LowerImpulse;
                    FP Cdot = B2Math.Dot(axisA, B2Math.Sub(vB, vA)) + a2 * wB - a1 * wA;
                    FP impulse = -joint.AxialMass * massScale * (Cdot + bias) - impulseScale * oldImpulse;
                    joint.LowerImpulse = FP.Max(oldImpulse + impulse, FP.Zero);
                    impulse = joint.LowerImpulse - oldImpulse;

                    FVector2 P = B2Math.MulSV(impulse, axisA);
                    FP LA = impulse * a1;
                    FP LB = impulse * a2;

                    vA = B2Math.MulSub(vA, mA, P);
                    wA -= iA * LA;
                    vB = B2Math.MulAdd(vB, mB, P);
                    wB += iB * LB;
                }

                {
                    FP C = joint.UpperTranslation - translation;
                    FP bias = FP.Zero;
                    FP massScale = FP.One;
                    FP impulseScale = FP.Zero;

                    if (C > FP.Zero)
                    {
                        bias = C * context.InvH;
                    }
                    else if (useBias)
                    {
                        bias = context.JointSoftness.BiasRate * C;
                        massScale = context.JointSoftness.MassScale;
                        impulseScale = context.JointSoftness.ImpulseScale;
                    }

                    FP oldImpulse = joint.UpperImpulse;

                    FP Cdot = B2Math.Dot(axisA, B2Math.Sub(vA, vB)) + a1 * wA - a2 * wB;
                    FP impulse = -joint.AxialMass * massScale * (Cdot + bias) - impulseScale * oldImpulse;
                    joint.UpperImpulse = FP.Max(oldImpulse + impulse, FP.Zero);
                    impulse = joint.UpperImpulse - oldImpulse;

                    FVector2 P = B2Math.MulSV(impulse, axisA);
                    FP LA = impulse * a1;
                    FP LB = impulse * a2;

                    vA = B2Math.MulAdd(vA, mA, P);
                    wA += iA * LA;
                    vB = B2Math.MulSub(vB, mB, P);
                    wB -= iB * LB;
                }
            }

            {
                FVector2 perpA = B2Math.LeftPerp(axisA);

                FP s1 = B2Math.Cross(B2Math.Add(d, rA), perpA);
                FP s2 = B2Math.Cross(rB, perpA);

                FVector2 Cdot;
                Cdot.X = B2Math.Dot(perpA, B2Math.Sub(vB, vA)) + s2 * wB - s1 * wA;
                Cdot.Y = wB - wA;

                FVector2 bias = FVector2.Zero;
                FP massScale = FP.One;
                FP impulseScale = FP.Zero;
                if (useBias)
                {
                    FVector2 C;
                    C.X = B2Math.Dot(perpA, d);
                    C.Y = B2Math.RelativeAngle(stateB.DeltaRotation, stateA.DeltaRotation) + joint.DeltaAngle;

                    bias = B2Math.MulSV(context.JointSoftness.BiasRate, C);
                    massScale = context.JointSoftness.MassScale;
                    impulseScale = context.JointSoftness.ImpulseScale;
                }

                FP k11 = mA + mB + iA * s1 * s1 + iB * s2 * s2;
                FP k12 = iA * s1 + iB * s2;
                FP k22 = iA + iB;
                if (k22 == FP.Zero)
                {
                    k22 = FP.One;
                }

                B2Math.Mat22 K = new B2Math.Mat22(new FVector2(k11, k12), new FVector2(k12, k22));

                FVector2 b = B2Math.Solve22(K, B2Math.Add(Cdot, bias));
                FVector2 impulse;
                impulse.X = -massScale * b.X - impulseScale * joint.Impulse.X;
                impulse.Y = -massScale * b.Y - impulseScale * joint.Impulse.Y;

                joint.Impulse.X += impulse.X;
                joint.Impulse.Y += impulse.Y;

                FVector2 P = B2Math.MulSV(impulse.X, perpA);
                FP LA = impulse.X * s1 + impulse.Y;
                FP LB = impulse.X * s2 + impulse.Y;

                vA = B2Math.MulSub(vA, mA, P);
                wA -= iA * LA;
                vB = B2Math.MulAdd(vB, mB, P);
                wB += iB * LB;
            }

            stateA.LinearVelocity = vA;
            stateA.AngularVelocity = wA;
            stateB.LinearVelocity = vB;
            stateB.AngularVelocity = wB;
        }
    }
}
