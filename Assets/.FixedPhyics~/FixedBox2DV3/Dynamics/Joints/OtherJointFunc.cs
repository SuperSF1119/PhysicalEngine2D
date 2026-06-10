using System.Diagnostics;
using Box2DSharp.Common;

namespace FixedBox2DV3
{
    #region WheelJointFunc

    public static class WheelJointFunc
    {
        public static void PrepareWheelJoint(ref JointSim baseSim, JointStepContext context)
        {
            Debug.Assert(baseSim.Type == JointType.WheelJoint);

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

            ref WheelJoint joint = ref baseSim.Joint.WheelJoint;

            joint.IndexA = bodyA.SetIndex == SolverSetType.AwakeSet ? localIndexA : Core.NullIndex;
            joint.IndexB = bodyB.SetIndex == SolverSetType.AwakeSet ? localIndexB : Core.NullIndex;

            Rot qA = bodySimA.Transform.Q;
            Rot qB = bodySimB.Transform.Q;

            joint.AnchorA = B2Math.RotateVector(qA, B2Math.Sub(baseSim.LocalOriginAnchorA, bodySimA.LocalCenter));
            joint.AnchorB = B2Math.RotateVector(qB, B2Math.Sub(baseSim.LocalOriginAnchorB, bodySimB.LocalCenter));
            joint.AxisA = B2Math.RotateVector(qA, joint.LocalAxisA);
            joint.DeltaCenter = B2Math.Sub(bodySimB.Center, bodySimA.Center);

            FVector2 rA = joint.AnchorA;
            FVector2 rB = joint.AnchorB;

            FVector2 d = B2Math.Add(joint.DeltaCenter, B2Math.Sub(rB, rA));
            FVector2 axisA = joint.AxisA;
            FVector2 perpA = B2Math.LeftPerp(axisA);

            FP s1 = B2Math.Cross(B2Math.Add(d, rA), perpA);
            FP s2 = B2Math.Cross(rB, perpA);

            FP kp = mA + mB + iA * s1 * s1 + iB * s2 * s2;
            joint.PerpMass = kp > FP.Zero ? FP.One / kp : FP.Zero;

            FP a1 = B2Math.Cross(B2Math.Add(d, rA), axisA);
            FP a2 = B2Math.Cross(rB, axisA);

            FP ka = mA + mB + iA * a1 * a1 + iB * a2 * a2;
            joint.AxialMass = ka > FP.Zero ? FP.One / ka : FP.Zero;

            joint.SpringSoftness = Softness.MakeSoft(joint.Hertz, joint.DampingRatio, context.H);

            FP km = iA + iB;
            joint.MotorMass = km > FP.Zero ? FP.One / km : FP.Zero;

            if (context.EnableWarmStarting == false)
            {
                joint.PerpImpulse = FP.Zero;
                joint.SpringImpulse = FP.Zero;
                joint.MotorImpulse = FP.Zero;
                joint.LowerImpulse = FP.Zero;
                joint.UpperImpulse = FP.Zero;
            }
        }

        public static void WarmStartWheelJoint(ref JointSim baseSim, JointStepContext context)
        {
            Debug.Assert(baseSim.Type == JointType.WheelJoint);

            FP mA = baseSim.InvMassA;
            FP mB = baseSim.InvMassB;
            FP iA = baseSim.InvIA;
            FP iB = baseSim.InvIB;

            BodyState dummyState = BodyState.Identity;

            ref WheelJoint joint = ref baseSim.Joint.WheelJoint;

            ref BodyState stateA = ref joint.IndexA == Core.NullIndex ? ref dummyState : ref context.States[joint.IndexA];
            ref BodyState stateB = ref joint.IndexB == Core.NullIndex ? ref dummyState : ref context.States[joint.IndexB];

            FVector2 rA = B2Math.RotateVector(stateA.DeltaRotation, joint.AnchorA);
            FVector2 rB = B2Math.RotateVector(stateB.DeltaRotation, joint.AnchorB);

            FVector2 d = B2Math.Add(B2Math.Add(B2Math.Sub(stateB.DeltaPosition, stateA.DeltaPosition), joint.DeltaCenter), B2Math.Sub(rB, rA));
            FVector2 axisA = B2Math.RotateVector(stateA.DeltaRotation, joint.AxisA);
            FVector2 perpA = B2Math.LeftPerp(axisA);

            FP a1 = B2Math.Cross(B2Math.Add(d, rA), axisA);
            FP a2 = B2Math.Cross(rB, axisA);
            FP s1 = B2Math.Cross(B2Math.Add(d, rA), perpA);
            FP s2 = B2Math.Cross(rB, perpA);

            FP axialImpulse = joint.SpringImpulse + joint.LowerImpulse - joint.UpperImpulse;

            FVector2 P = B2Math.Add(B2Math.MulSV(axialImpulse, axisA), B2Math.MulSV(joint.PerpImpulse, perpA));
            FP LA = axialImpulse * a1 + joint.PerpImpulse * s1 + joint.MotorImpulse;
            FP LB = axialImpulse * a2 + joint.PerpImpulse * s2 + joint.MotorImpulse;

            stateA.LinearVelocity = B2Math.MulSub(stateA.LinearVelocity, mA, P);
            stateA.AngularVelocity -= iA * LA;
            stateB.LinearVelocity = B2Math.MulAdd(stateB.LinearVelocity, mB, P);
            stateB.AngularVelocity += iB * LB;
        }

        public static void SolveWheelJoint(ref JointSim baseSim, JointStepContext context, bool useBias)
        {
            Debug.Assert(baseSim.Type == JointType.WheelJoint);

            FP mA = baseSim.InvMassA;
            FP mB = baseSim.InvMassB;
            FP iA = baseSim.InvIA;
            FP iB = baseSim.InvIB;

            BodyState dummyState = BodyState.Identity;

            ref WheelJoint joint = ref baseSim.Joint.WheelJoint;

            ref BodyState stateA = ref joint.IndexA == Core.NullIndex ? ref dummyState : ref context.States[joint.IndexA];
            ref BodyState stateB = ref joint.IndexB == Core.NullIndex ? ref dummyState : ref context.States[joint.IndexB];

            FVector2 vA = stateA.LinearVelocity;
            FP wA = stateA.AngularVelocity;
            FVector2 vB = stateB.LinearVelocity;
            FP wB = stateB.AngularVelocity;

            bool fixedRotation = (iA + iB == FP.Zero);

            FVector2 rA = B2Math.RotateVector(stateA.DeltaRotation, joint.AnchorA);
            FVector2 rB = B2Math.RotateVector(stateB.DeltaRotation, joint.AnchorB);

            FVector2 d = B2Math.Add(B2Math.Add(B2Math.Sub(stateB.DeltaPosition, stateA.DeltaPosition), joint.DeltaCenter), B2Math.Sub(rB, rA));
            FVector2 axisA = B2Math.RotateVector(stateA.DeltaRotation, joint.AxisA);
            FP translation = B2Math.Dot(axisA, d);

            FP a1 = B2Math.Cross(B2Math.Add(d, rA), axisA);
            FP a2 = B2Math.Cross(rB, axisA);

            if (joint.EnableMotor && fixedRotation == false)
            {
                FP Cdot = wB - wA - joint.MotorSpeed;
                FP impulse = -joint.MotorMass * Cdot;
                FP oldImpulse = joint.MotorImpulse;
                FP maxImpulse = context.H * joint.MaxMotorTorque;
                joint.MotorImpulse = FP.Max(-maxImpulse, FP.Min(maxImpulse, joint.MotorImpulse + impulse));
                impulse = joint.MotorImpulse - oldImpulse;

                wA -= iA * impulse;
                wB += iB * impulse;
            }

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

            if (joint.EnableLimit)
            {
                translation = B2Math.Dot(axisA, d);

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

                    FP Cdot = B2Math.Dot(axisA, B2Math.Sub(vB, vA)) + a2 * wB - a1 * wA;
                    FP impulse = -massScale * joint.AxialMass * (Cdot + bias) - impulseScale * joint.LowerImpulse;
                    FP oldImpulse = joint.LowerImpulse;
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

                    FP Cdot = B2Math.Dot(axisA, B2Math.Sub(vA, vB)) + a1 * wA - a2 * wB;
                    FP impulse = -massScale * joint.AxialMass * (Cdot + bias) - impulseScale * joint.UpperImpulse;
                    FP oldImpulse = joint.UpperImpulse;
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

                FP bias = FP.Zero;
                FP massScale = FP.One;
                FP impulseScale = FP.Zero;
                if (useBias)
                {
                    FP C = B2Math.Dot(perpA, d);
                    bias = context.JointSoftness.BiasRate * C;
                    massScale = context.JointSoftness.MassScale;
                    impulseScale = context.JointSoftness.ImpulseScale;
                }

                FP s1 = B2Math.Cross(B2Math.Add(d, rA), perpA);
                FP s2 = B2Math.Cross(rB, perpA);
                FP Cdot = B2Math.Dot(perpA, B2Math.Sub(vB, vA)) + s2 * wB - s1 * wA;

                FP impulse = -massScale * joint.PerpMass * (Cdot + bias) - impulseScale * joint.PerpImpulse;
                joint.PerpImpulse += impulse;

                FVector2 P = B2Math.MulSV(impulse, perpA);
                FP LA = impulse * s1;
                FP LB = impulse * s2;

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

    #endregion

    #region MotorJointFunc

    public static class MotorJointFunc
    {
        public static void PrepareMotorJoint(ref JointSim baseSim, JointStepContext context)
        {
            Debug.Assert(baseSim.Type == JointType.MotorJoint);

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

            ref MotorJoint joint = ref baseSim.Joint.MotorJoint;
            joint.IndexA = bodyA.SetIndex == SolverSetType.AwakeSet ? localIndexA : Core.NullIndex;
            joint.IndexB = bodyB.SetIndex == SolverSetType.AwakeSet ? localIndexB : Core.NullIndex;

            joint.AnchorA = B2Math.RotateVector(bodySimA.Transform.Q, B2Math.Sub(baseSim.LocalOriginAnchorA, bodySimA.LocalCenter));
            joint.AnchorB = B2Math.RotateVector(bodySimB.Transform.Q, B2Math.Sub(baseSim.LocalOriginAnchorB, bodySimB.LocalCenter));
            joint.DeltaCenter = B2Math.Sub(B2Math.Sub(bodySimB.Center, bodySimA.Center), joint.LinearOffset);
            joint.DeltaAngle = B2Math.RelativeAngle(bodySimB.Transform.Q, bodySimA.Transform.Q) - joint.AngularOffset;
            joint.DeltaAngle = B2Math.UnwindAngle(joint.DeltaAngle);

            FVector2 rA = joint.AnchorA;
            FVector2 rB = joint.AnchorB;

            B2Math.Mat22 K = default;
            K.Cx.X = mA + mB + rA.Y * rA.Y * iA + rB.Y * rB.Y * iB;
            K.Cx.Y = -rA.Y * rA.X * iA - rB.Y * rB.X * iB;
            K.Cy.X = K.Cx.Y;
            K.Cy.Y = mA + mB + rA.X * rA.X * iA + rB.X * rB.X * iB;
            B2Math.Mat22 invK = B2Math.GetInverse22(K);
            joint.LinearMass = new Matrix2x2(invK.Cx, invK.Cy);

            FP ka = iA + iB;
            joint.AngularMass = ka > FP.Zero ? FP.One / ka : FP.Zero;

            if (context.EnableWarmStarting == false)
            {
                joint.LinearImpulse = FVector2.Zero;
                joint.AngularImpulse = FP.Zero;
            }
        }

        public static void WarmStartMotorJoint(ref JointSim baseSim, JointStepContext context)
        {
            FP mA = baseSim.InvMassA;
            FP mB = baseSim.InvMassB;
            FP iA = baseSim.InvIA;
            FP iB = baseSim.InvIB;

            ref MotorJoint joint = ref baseSim.Joint.MotorJoint;

            BodyState dummyState = BodyState.Identity;

            ref BodyState bodyA = ref joint.IndexA == Core.NullIndex ? ref dummyState : ref context.States[joint.IndexA];
            ref BodyState bodyB = ref joint.IndexB == Core.NullIndex ? ref dummyState : ref context.States[joint.IndexB];

            FVector2 rA = B2Math.RotateVector(bodyA.DeltaRotation, joint.AnchorA);
            FVector2 rB = B2Math.RotateVector(bodyB.DeltaRotation, joint.AnchorB);

            bodyA.LinearVelocity = B2Math.MulSub(bodyA.LinearVelocity, mA, joint.LinearImpulse);
            bodyA.AngularVelocity -= iA * (B2Math.Cross(rA, joint.LinearImpulse) + joint.AngularImpulse);
            bodyB.LinearVelocity = B2Math.MulAdd(bodyB.LinearVelocity, mB, joint.LinearImpulse);
            bodyB.AngularVelocity += iB * (B2Math.Cross(rB, joint.LinearImpulse) + joint.AngularImpulse);
        }

        public static void SolveMotorJoint(ref JointSim baseSim, JointStepContext context, bool useBias)
        {
            Debug.Assert(baseSim.Type == JointType.MotorJoint);

            FP mA = baseSim.InvMassA;
            FP mB = baseSim.InvMassB;
            FP iA = baseSim.InvIA;
            FP iB = baseSim.InvIB;

            BodyState dummyState = BodyState.Identity;

            ref MotorJoint joint = ref baseSim.Joint.MotorJoint;
            ref BodyState bodyA = ref joint.IndexA == Core.NullIndex ? ref dummyState : ref context.States[joint.IndexA];
            ref BodyState bodyB = ref joint.IndexB == Core.NullIndex ? ref dummyState : ref context.States[joint.IndexB];

            FVector2 vA = bodyA.LinearVelocity;
            FP wA = bodyA.AngularVelocity;
            FVector2 vB = bodyB.LinearVelocity;
            FP wB = bodyB.AngularVelocity;

            {
                FP angularSeperation = B2Math.RelativeAngle(bodyB.DeltaRotation, bodyA.DeltaRotation) + joint.DeltaAngle;
                angularSeperation = B2Math.UnwindAngle(angularSeperation);

                FP angularBias = context.InvH * joint.CorrectionFactor * angularSeperation;

                FP Cdot = wB - wA;
                FP impulse = -joint.AngularMass * (Cdot + angularBias);

                FP oldImpulse = joint.AngularImpulse;
                FP maxImpulse = context.H * joint.MaxTorque;
                joint.AngularImpulse = FP.Max(-maxImpulse, FP.Min(maxImpulse, joint.AngularImpulse + impulse));
                impulse = joint.AngularImpulse - oldImpulse;

                wA -= iA * impulse;
                wB += iB * impulse;
            }

            {
                FVector2 rA = B2Math.RotateVector(bodyA.DeltaRotation, joint.AnchorA);
                FVector2 rB = B2Math.RotateVector(bodyB.DeltaRotation, joint.AnchorB);

                FVector2 ds = B2Math.Add(B2Math.Sub(bodyB.DeltaPosition, bodyA.DeltaPosition), B2Math.Sub(rB, rA));
                FVector2 linearSeparation = B2Math.Add(joint.DeltaCenter, ds);
                FVector2 linearBias = B2Math.MulSV(context.InvH * joint.CorrectionFactor, linearSeparation);

                FVector2 Cdot = B2Math.Sub(B2Math.Add(vB, B2Math.CrossSV(wB, rB)), B2Math.Add(vA, B2Math.CrossSV(wA, rA)));
                FVector2 b = B2Math.MulMV(joint.LinearMass, B2Math.Add(Cdot, linearBias));
                FVector2 impulse = new FVector2(-b.X, -b.Y);

                FVector2 oldImpulse = joint.LinearImpulse;
                FP maxImpulse = context.H * joint.MaxForce;
                joint.LinearImpulse = B2Math.Add(joint.LinearImpulse, impulse);

                if (B2Math.LengthSquared(joint.LinearImpulse) > maxImpulse * maxImpulse)
                {
                    joint.LinearImpulse = B2Math.MulSV(maxImpulse, B2Math.Normalize(joint.LinearImpulse));
                }

                impulse = B2Math.Sub(joint.LinearImpulse, oldImpulse);

                vA = B2Math.MulSub(vA, mA, impulse);
                wA -= iA * B2Math.Cross(rA, impulse);
                vB = B2Math.MulAdd(vB, mB, impulse);
                wB += iB * B2Math.Cross(rB, impulse);
            }

            bodyA.LinearVelocity = vA;
            bodyA.AngularVelocity = wA;
            bodyB.LinearVelocity = vB;
            bodyB.AngularVelocity = wB;
        }
    }

    #endregion

    #region MouseJointFunc

    public static class MouseJointFunc
    {
        public static void PrepareMouseJoint(ref JointSim baseSim, JointStepContext context)
        {
            Debug.Assert(baseSim.Type == JointType.MouseJoint);

            int idB = baseSim.BodyIdB;

            var world = context.World;
            var bodies = world.BodyArray;

            JointStepContext.CheckIndex(bodies, idB);

            Body bodyB = bodies[idB];

            Debug.Assert(bodyB.SetIndex == SolverSetType.AwakeSet);
            JointStepContext.CheckIndex(world.SolverSetArray, bodyB.SetIndex);

            SolverSet setB = world.SolverSetArray[bodyB.SetIndex];

            int localIndexB = bodyB.LocalIndex;
            Debug.Assert(0 <= localIndexB && localIndexB <= setB.Sims.Count);

            BodySim bodySimB = setB.Sims.Data[localIndexB];

            baseSim.InvMassB = bodySimB.InvMass;
            baseSim.InvIB = bodySimB.InvInertia;

            ref MouseJoint joint = ref baseSim.Joint.MouseJoint;
            joint.IndexB = bodyB.SetIndex == SolverSetType.AwakeSet ? localIndexB : Core.NullIndex;
            joint.AnchorB = B2Math.RotateVector(bodySimB.Transform.Q, B2Math.Sub(baseSim.LocalOriginAnchorB, bodySimB.LocalCenter));

            joint.LinearSoftness = Softness.MakeSoft(joint.Hertz, joint.DampingRatio, context.H);

            FP angularHertz = (FP)0.5m;
            FP angularDampingRatio = (FP)0.1m;
            joint.AngularSoftness = Softness.MakeSoft(angularHertz, angularDampingRatio, context.H);

            FVector2 rB = joint.AnchorB;
            FP mB = bodySimB.InvMass;
            FP iB = bodySimB.InvInertia;

            B2Math.Mat22 K = default;
            K.Cx.X = mB + iB * rB.Y * rB.Y;
            K.Cx.Y = -iB * rB.X * rB.Y;
            K.Cy.X = K.Cx.Y;
            K.Cy.Y = mB + iB * rB.X * rB.X;

            B2Math.Mat22 invK = B2Math.GetInverse22(K);
            joint.LinearMass = new Matrix2x2(invK.Cx, invK.Cy);
            joint.DeltaCenter = B2Math.Sub(bodySimB.Center, joint.TargetA);

            if (context.EnableWarmStarting == false)
            {
                joint.LinearImpulse = FVector2.Zero;
                joint.AngularImpulse = FP.Zero;
            }
        }

        public static void WarmStartMouseJoint(ref JointSim baseSim, JointStepContext context)
        {
            Debug.Assert(baseSim.Type == JointType.MouseJoint);

            FP mB = baseSim.InvMassB;
            FP iB = baseSim.InvIB;

            ref MouseJoint joint = ref baseSim.Joint.MouseJoint;

            ref BodyState stateB = ref context.States[joint.IndexB];
            FVector2 vB = stateB.LinearVelocity;
            FP wB = stateB.AngularVelocity;

            Rot dqB = stateB.DeltaRotation;
            FVector2 rB = B2Math.RotateVector(dqB, joint.AnchorB);

            vB = B2Math.MulAdd(vB, mB, joint.LinearImpulse);
            wB += iB * (B2Math.Cross(rB, joint.LinearImpulse) + joint.AngularImpulse);

            stateB.LinearVelocity = vB;
            stateB.AngularVelocity = wB;
        }

        public static void SolveMouseJoint(ref JointSim baseSim, JointStepContext context)
        {
            FP mB = baseSim.InvMassB;
            FP iB = baseSim.InvIB;

            ref MouseJoint joint = ref baseSim.Joint.MouseJoint;
            ref BodyState stateB = ref context.States[joint.IndexB];

            FVector2 vB = stateB.LinearVelocity;
            FP wB = stateB.AngularVelocity;

            {
                FP massScale = joint.AngularSoftness.MassScale;
                FP impulseScale = joint.AngularSoftness.ImpulseScale;

                FP impulse = iB > FP.Zero ? -wB / iB : FP.Zero;
                impulse = massScale * impulse - impulseScale * joint.AngularImpulse;
                joint.AngularImpulse += impulse;

                wB += iB * impulse;
            }

            FP maxImpulse = joint.MaxForce * context.H;

            {
                Rot dqB = stateB.DeltaRotation;
                FVector2 rB = B2Math.RotateVector(dqB, joint.AnchorB);
                FVector2 Cdot = B2Math.Add(vB, B2Math.CrossSV(wB, rB));

                FVector2 separation = B2Math.Add(B2Math.Add(stateB.DeltaPosition, rB), joint.DeltaCenter);
                FVector2 bias = B2Math.MulSV(joint.LinearSoftness.BiasRate, separation);

                FP massScale = joint.LinearSoftness.MassScale;
                FP impulseScale = joint.LinearSoftness.ImpulseScale;

                FVector2 b = B2Math.MulMV(joint.LinearMass, B2Math.Add(Cdot, bias));

                FVector2 impulse;
                impulse.X = -massScale * b.X - impulseScale * joint.LinearImpulse.X;
                impulse.Y = -massScale * b.Y - impulseScale * joint.LinearImpulse.Y;

                FVector2 oldImpulse = joint.LinearImpulse;
                joint.LinearImpulse.X += impulse.X;
                joint.LinearImpulse.Y += impulse.Y;

                FP mag = joint.LinearImpulse.Length();
                if (mag > maxImpulse)
                {
                    joint.LinearImpulse = B2Math.MulSV(maxImpulse, B2Math.Normalize(joint.LinearImpulse));
                }

                impulse.X = joint.LinearImpulse.X - oldImpulse.X;
                impulse.Y = joint.LinearImpulse.Y - oldImpulse.Y;

                vB = B2Math.MulAdd(vB, mB, impulse);
                wB += iB * B2Math.Cross(rB, impulse);
            }

            stateB.LinearVelocity = vB;
            stateB.AngularVelocity = wB;
        }
    }

    #endregion
}
