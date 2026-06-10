using System.Diagnostics;
using Box2DSharp.Common;

namespace FixedBox2DV3
{
    public static class RevoluteJointFunc
    {
        public static void PrepareRevoluteJoint(ref JointSim baseSim, JointStepContext context)
        {
            Debug.Assert(baseSim.Type == JointType.RevoluteJoint);

            int idA = baseSim.BodyIdA;
            int idB = baseSim.BodyIdB;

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

            baseSim.InvMassA = mA;
            baseSim.InvMassB = mB;
            baseSim.InvIA = iA;
            baseSim.InvIB = iB;

            ref RevoluteJoint joint = ref baseSim.Joint.RevoluteJoint;

            joint.IndexA = bodyA.SetIndex == SolverSetType.AwakeSet ? localIndexA : Core.NullIndex;
            joint.IndexB = bodyB.SetIndex == SolverSetType.AwakeSet ? localIndexB : Core.NullIndex;

            joint.AnchorA = B2Math.RotateVector(bodySimA.Transform.Q, B2Math.Sub(baseSim.LocalOriginAnchorA, bodySimA.LocalCenter));
            joint.AnchorB = B2Math.RotateVector(bodySimB.Transform.Q, B2Math.Sub(baseSim.LocalOriginAnchorB, bodySimB.LocalCenter));
            joint.DeltaCenter = B2Math.Sub(bodySimB.Center, bodySimA.Center);
            joint.DeltaAngle = B2Math.RelativeAngle(bodySimB.Transform.Q, bodySimA.Transform.Q) - joint.ReferenceAngle;
            joint.DeltaAngle = B2Math.UnwindAngle(joint.DeltaAngle);

            FP k = iA + iB;
            joint.AxialMass = k > FP.Zero ? FP.One / k : FP.Zero;

            joint.SpringSoftness = Softness.MakeSoft(joint.Hertz, joint.DampingRatio, context.H);

            if (context.EnableWarmStarting == false)
            {
                joint.LinearImpulse = FVector2.Zero;
                joint.SpringImpulse = FP.Zero;
                joint.MotorImpulse = FP.Zero;
                joint.LowerImpulse = FP.Zero;
                joint.UpperImpulse = FP.Zero;
            }
        }

        public static void WarmStartRevoluteJoint(ref JointSim baseSim, JointStepContext context)
        {
            Debug.Assert(baseSim.Type == JointType.RevoluteJoint);

            FP mA = baseSim.InvMassA;
            FP mB = baseSim.InvMassB;
            FP iA = baseSim.InvIA;
            FP iB = baseSim.InvIB;

            BodyState dummyState = BodyState.Identity;

            ref RevoluteJoint joint = ref baseSim.Joint.RevoluteJoint;
            ref BodyState stateA = ref joint.IndexA == Core.NullIndex ? ref dummyState : ref context.States[joint.IndexA];
            ref BodyState stateB = ref joint.IndexB == Core.NullIndex ? ref dummyState : ref context.States[joint.IndexB];

            FVector2 rA = B2Math.RotateVector(stateA.DeltaRotation, joint.AnchorA);
            FVector2 rB = B2Math.RotateVector(stateB.DeltaRotation, joint.AnchorB);

            FP axialImpulse = joint.SpringImpulse + joint.MotorImpulse + joint.LowerImpulse - joint.UpperImpulse;

            stateA.LinearVelocity = B2Math.MulSub(stateA.LinearVelocity, mA, joint.LinearImpulse);
            stateA.AngularVelocity -= iA * (B2Math.Cross(rA, joint.LinearImpulse) + axialImpulse);

            stateB.LinearVelocity = B2Math.MulAdd(stateB.LinearVelocity, mB, joint.LinearImpulse);
            stateB.AngularVelocity += iB * (B2Math.Cross(rB, joint.LinearImpulse) + axialImpulse);
        }

        public static void SolveRevoluteJoint(ref JointSim baseSim, JointStepContext context, bool useBias)
        {
            Debug.Assert(baseSim.Type == JointType.RevoluteJoint);

            FP mA = baseSim.InvMassA;
            FP mB = baseSim.InvMassB;
            FP iA = baseSim.InvIA;
            FP iB = baseSim.InvIB;

            BodyState dummyState = BodyState.Identity;

            ref RevoluteJoint joint = ref baseSim.Joint.RevoluteJoint;

            ref BodyState stateA = ref joint.IndexA == Core.NullIndex ? ref dummyState : ref context.States[joint.IndexA];
            ref BodyState stateB = ref joint.IndexB == Core.NullIndex ? ref dummyState : ref context.States[joint.IndexB];

            FVector2 vA = stateA.LinearVelocity;
            FP wA = stateA.AngularVelocity;
            FVector2 vB = stateB.LinearVelocity;
            FP wB = stateB.AngularVelocity;

            bool fixedRotation = (iA + iB == FP.Zero);

            if (joint.EnableSpring && fixedRotation == false)
            {
                FP C = B2Math.RelativeAngle(stateB.DeltaRotation, stateA.DeltaRotation) + joint.DeltaAngle;
                FP bias = joint.SpringSoftness.BiasRate * C;
                FP massScale = joint.SpringSoftness.MassScale;
                FP impulseScale = joint.SpringSoftness.ImpulseScale;

                FP Cdot = wB - wA;
                FP impulse = -massScale * joint.AxialMass * (Cdot + bias) - impulseScale * joint.SpringImpulse;
                joint.SpringImpulse += impulse;

                wA -= iA * impulse;
                wB += iB * impulse;
            }

            if (joint.EnableMotor && fixedRotation == false)
            {
                FP Cdot = wB - wA - joint.MotorSpeed;
                FP impulse = -joint.AxialMass * Cdot;
                FP oldImpulse = joint.MotorImpulse;
                FP maxImpulse = context.H * joint.MaxMotorTorque;
                joint.MotorImpulse = FP.Max(-maxImpulse, FP.Min(maxImpulse, joint.MotorImpulse + impulse));
                impulse = joint.MotorImpulse - oldImpulse;

                wA -= iA * impulse;
                wB += iB * impulse;
            }

            if (joint.EnableLimit && fixedRotation == false)
            {
                FP jointAngle = B2Math.RelativeAngle(stateB.DeltaRotation, stateA.DeltaRotation) + joint.DeltaAngle;
                jointAngle = B2Math.UnwindAngle(jointAngle);

                {
                    FP C = jointAngle - joint.LowerAngle;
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

                    FP Cdot = wB - wA;
                    FP impulse = -massScale * joint.AxialMass * (Cdot + bias) - impulseScale * joint.LowerImpulse;
                    FP oldImpulse = joint.LowerImpulse;
                    joint.LowerImpulse = FP.Max(joint.LowerImpulse + impulse, FP.Zero);
                    impulse = joint.LowerImpulse - oldImpulse;

                    wA -= iA * impulse;
                    wB += iB * impulse;
                }

                {
                    FP C = joint.UpperAngle - jointAngle;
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

                    FP Cdot = wA - wB;
                    FP impulse = -massScale * joint.AxialMass * (Cdot + bias) - impulseScale * joint.UpperImpulse;
                    FP oldImpulse = joint.UpperImpulse;
                    joint.UpperImpulse = FP.Max(joint.UpperImpulse + impulse, FP.Zero);
                    impulse = joint.UpperImpulse - oldImpulse;

                    wA += iA * impulse;
                    wB -= iB * impulse;
                }
            }

            {
                FVector2 rA = B2Math.RotateVector(stateA.DeltaRotation, joint.AnchorA);
                FVector2 rB = B2Math.RotateVector(stateB.DeltaRotation, joint.AnchorB);

                FVector2 Cdot = B2Math.Sub(B2Math.Add(vB, B2Math.CrossSV(wB, rB)), B2Math.Add(vA, B2Math.CrossSV(wA, rA)));

                FVector2 bias = FVector2.Zero;
                FP massScale = FP.One;
                FP impulseScale = FP.Zero;
                if (useBias)
                {
                    FVector2 dcA = stateA.DeltaPosition;
                    FVector2 dcB = stateB.DeltaPosition;

                    FVector2 separation = B2Math.Add(B2Math.Add(B2Math.Sub(dcB, dcA), B2Math.Sub(rB, rA)), joint.DeltaCenter);
                    bias = B2Math.MulSV(context.JointSoftness.BiasRate, separation);
                    massScale = context.JointSoftness.MassScale;
                    impulseScale = context.JointSoftness.ImpulseScale;
                }

                B2Math.Mat22 K = default;
                K.Cx.X = mA + mB + rA.Y * rA.Y * iA + rB.Y * rB.Y * iB;
                K.Cy.X = -rA.Y * rA.X * iA - rB.Y * rB.X * iB;
                K.Cx.Y = K.Cy.X;
                K.Cy.Y = mA + mB + rA.X * rA.X * iA + rB.X * rB.X * iB;
                FVector2 b = B2Math.Solve22(K, B2Math.Add(Cdot, bias));

                FVector2 impulse;
                impulse.X = -massScale * b.X - impulseScale * joint.LinearImpulse.X;
                impulse.Y = -massScale * b.Y - impulseScale * joint.LinearImpulse.Y;
                joint.LinearImpulse.X += impulse.X;
                joint.LinearImpulse.Y += impulse.Y;

                vA = B2Math.MulSub(vA, mA, impulse);
                wA -= iA * B2Math.Cross(rA, impulse);
                vB = B2Math.MulAdd(vB, mB, impulse);
                wB += iB * B2Math.Cross(rB, impulse);
            }

            stateA.LinearVelocity = vA;
            stateA.AngularVelocity = wA;
            stateB.LinearVelocity = vB;
            stateB.AngularVelocity = wB;
        }
    }
}
