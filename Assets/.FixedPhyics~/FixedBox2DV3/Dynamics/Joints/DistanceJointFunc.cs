using System.Diagnostics;
using Box2DSharp.Common;

namespace FixedBox2DV3
{
    public static class DistanceJointFunc
    {
        public static void PrepareDistanceJoint(ref JointSim baseSim, JointStepContext context)
        {
            Debug.Assert(baseSim.Type == JointType.DistanceJoint);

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

            Debug.Assert(0 <= bodyA.LocalIndex && bodyA.LocalIndex <= setA.Sims.Count);
            Debug.Assert(0 <= bodyB.LocalIndex && bodyB.LocalIndex <= setB.Sims.Count);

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

            ref DistanceJoint joint = ref baseSim.Joint.DistanceJoint;

            joint.IndexA = bodyA.SetIndex == SolverSetType.AwakeSet ? bodyA.LocalIndex : Core.NullIndex;
            joint.IndexB = bodyB.SetIndex == SolverSetType.AwakeSet ? bodyB.LocalIndex : Core.NullIndex;

            joint.AnchorA = B2Math.RotateVector(bodySimA.Transform.Q, B2Math.Sub(baseSim.LocalOriginAnchorA, bodySimA.LocalCenter));
            joint.AnchorB = B2Math.RotateVector(bodySimB.Transform.Q, B2Math.Sub(baseSim.LocalOriginAnchorB, bodySimB.LocalCenter));
            joint.DeltaCenter = B2Math.Sub(bodySimB.Center, bodySimA.Center);

            FVector2 rA = joint.AnchorA;
            FVector2 rB = joint.AnchorB;
            FVector2 separation = B2Math.Add(B2Math.Sub(rB, rA), joint.DeltaCenter);
            FVector2 axis = B2Math.Normalize(separation);

            FP crA = B2Math.Cross(rA, axis);
            FP crB = B2Math.Cross(rB, axis);
            FP k = mA + mB + iA * crA * crA + iB * crB * crB;
            joint.AxialMass = k > FP.Zero ? FP.One / k : FP.Zero;

            joint.DistanceSoftness = Softness.MakeSoft(joint.Hertz, joint.DampingRatio, context.H);

            if (context.EnableWarmStarting == false)
            {
                joint.Impulse = FP.Zero;
                joint.LowerImpulse = FP.Zero;
                joint.UpperImpulse = FP.Zero;
                joint.MotorImpulse = FP.Zero;
            }
        }

        public static void WarmStartDistanceJoint(ref JointSim baseSim, JointStepContext context)
        {
            Debug.Assert(baseSim.Type == JointType.DistanceJoint);

            FP mA = baseSim.InvMassA;
            FP mB = baseSim.InvMassB;
            FP iA = baseSim.InvIA;
            FP iB = baseSim.InvIB;

            BodyState dummyState = BodyState.Identity;

            ref DistanceJoint joint = ref baseSim.Joint.DistanceJoint;
            ref BodyState stateA = ref joint.IndexA == Core.NullIndex ? ref dummyState : ref context.States[joint.IndexA];
            ref BodyState stateB = ref joint.IndexB == Core.NullIndex ? ref dummyState : ref context.States[joint.IndexB];

            FVector2 rA = B2Math.RotateVector(stateA.DeltaRotation, joint.AnchorA);
            FVector2 rB = B2Math.RotateVector(stateB.DeltaRotation, joint.AnchorB);

            FVector2 ds = B2Math.Add(B2Math.Sub(stateB.DeltaPosition, stateA.DeltaPosition), B2Math.Sub(rB, rA));
            FVector2 separation = B2Math.Add(joint.DeltaCenter, ds);
            FVector2 axis = B2Math.Normalize(separation);

            FP axialImpulse = joint.Impulse + joint.LowerImpulse - joint.UpperImpulse + joint.MotorImpulse;
            FVector2 P = B2Math.MulSV(axialImpulse, axis);

            stateA.LinearVelocity = B2Math.MulSub(stateA.LinearVelocity, mA, P);
            stateA.AngularVelocity -= iA * B2Math.Cross(rA, P);
            stateB.LinearVelocity = B2Math.MulAdd(stateB.LinearVelocity, mB, P);
            stateB.AngularVelocity += iB * B2Math.Cross(rB, P);
        }

        public static void SolveDistanceJoint(ref JointSim baseSim, JointStepContext context, bool useBias)
        {
            Debug.Assert(baseSim.Type == JointType.DistanceJoint);

            FP mA = baseSim.InvMassA;
            FP mB = baseSim.InvMassB;
            FP iA = baseSim.InvIA;
            FP iB = baseSim.InvIB;

            BodyState dummyState = BodyState.Identity;

            ref DistanceJoint joint = ref baseSim.Joint.DistanceJoint;
            ref BodyState stateA = ref joint.IndexA == Core.NullIndex ? ref dummyState : ref context.States[joint.IndexA];
            ref BodyState stateB = ref joint.IndexB == Core.NullIndex ? ref dummyState : ref context.States[joint.IndexB];

            FVector2 vA = stateA.LinearVelocity;
            FP wA = stateA.AngularVelocity;
            FVector2 vB = stateB.LinearVelocity;
            FP wB = stateB.AngularVelocity;

            FVector2 rA = B2Math.RotateVector(stateA.DeltaRotation, joint.AnchorA);
            FVector2 rB = B2Math.RotateVector(stateB.DeltaRotation, joint.AnchorB);

            FVector2 ds = B2Math.Add(B2Math.Sub(stateB.DeltaPosition, stateA.DeltaPosition), B2Math.Sub(rB, rA));
            FVector2 separation = B2Math.Add(joint.DeltaCenter, ds);

            (FVector2 axis, FP length) = B2Math.GetLengthAndNormalize(separation);

            if (joint.EnableSpring && (joint.MinLength < joint.MaxLength || joint.EnableLimit == false))
            {
                if (joint.Hertz > FP.Zero)
                {
                    FVector2 vr = B2Math.Add(B2Math.Sub(vB, vA), B2Math.Sub(B2Math.CrossSV(wB, rB), B2Math.CrossSV(wA, rA)));
                    FP Cdot = B2Math.Dot(axis, vr);
                    FP C = length - joint.Length;
                    FP bias = joint.DistanceSoftness.BiasRate * C;

                    FP m = joint.DistanceSoftness.MassScale * joint.AxialMass;
                    FP impulse = -m * (Cdot + bias) - joint.DistanceSoftness.ImpulseScale * joint.Impulse;
                    joint.Impulse += impulse;

                    FVector2 P = B2Math.MulSV(impulse, axis);
                    vA = B2Math.MulSub(vA, mA, P);
                    wA -= iA * B2Math.Cross(rA, P);
                    vB = B2Math.MulAdd(vB, mB, P);
                    wB += iB * B2Math.Cross(rB, P);
                }

                if (joint.EnableLimit)
                {
                    {
                        FVector2 vr = B2Math.Add(B2Math.Sub(vB, vA), B2Math.Sub(B2Math.CrossSV(wB, rB), B2Math.CrossSV(wA, rA)));
                        FP Cdot = B2Math.Dot(axis, vr);
                        FP C = length - joint.MinLength;

                        FP bias = FP.Zero;
                        FP massCoeff = FP.One;
                        FP impulseCoeff = FP.Zero;
                        if (C > FP.Zero)
                        {
                            bias = C * context.InvH;
                        }
                        else if (useBias)
                        {
                            bias = context.JointSoftness.BiasRate * C;
                            massCoeff = context.JointSoftness.MassScale;
                            impulseCoeff = context.JointSoftness.ImpulseScale;
                        }

                        FP impulse = -massCoeff * joint.AxialMass * (Cdot + bias) - impulseCoeff * joint.LowerImpulse;
                        FP newImpulse = FP.Max(FP.Zero, joint.LowerImpulse + impulse);
                        impulse = newImpulse - joint.LowerImpulse;
                        joint.LowerImpulse = newImpulse;

                        FVector2 P = B2Math.MulSV(impulse, axis);
                        vA = B2Math.MulSub(vA, mA, P);
                        wA -= iA * B2Math.Cross(rA, P);
                        vB = B2Math.MulAdd(vB, mB, P);
                        wB += iB * B2Math.Cross(rB, P);
                    }

                    {
                        FVector2 vr = B2Math.Add(B2Math.Sub(vA, vB), B2Math.Sub(B2Math.CrossSV(wA, rA), B2Math.CrossSV(wB, rB)));
                        FP Cdot = B2Math.Dot(axis, vr);
                        FP C = joint.MaxLength - length;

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

                        FP impulse = -massScale * joint.AxialMass * (Cdot + bias) - impulseScale * joint.UpperImpulse;
                        FP newImpulse = FP.Max(FP.Zero, joint.UpperImpulse + impulse);
                        impulse = newImpulse - joint.UpperImpulse;
                        joint.UpperImpulse = newImpulse;

                        FVector2 P = B2Math.MulSV(-impulse, axis);
                        vA = B2Math.MulSub(vA, mA, P);
                        wA -= iA * B2Math.Cross(rA, P);
                        vB = B2Math.MulAdd(vB, mB, P);
                        wB += iB * B2Math.Cross(rB, P);
                    }
                }

                if (joint.EnableMotor)
                {
                    FVector2 vr = B2Math.Add(B2Math.Sub(vB, vA), B2Math.Sub(B2Math.CrossSV(wB, rB), B2Math.CrossSV(wA, rA)));
                    FP Cdot = B2Math.Dot(axis, vr);
                    FP impulse = joint.AxialMass * (joint.MotorSpeed - Cdot);
                    FP oldImpulse = joint.MotorImpulse;
                    FP maxImpulse = context.H * joint.MaxMotorForce;
                    joint.MotorImpulse = FP.Max(-maxImpulse, FP.Min(maxImpulse, joint.MotorImpulse + impulse));
                    impulse = joint.MotorImpulse - oldImpulse;

                    FVector2 P = B2Math.MulSV(impulse, axis);
                    vA = B2Math.MulSub(vA, mA, P);
                    wA -= iA * B2Math.Cross(rA, P);
                    vB = B2Math.MulAdd(vB, mB, P);
                    wB += iB * B2Math.Cross(rB, P);
                }
            }
            else
            {
                FVector2 vr = B2Math.Add(B2Math.Sub(vB, vA), B2Math.Sub(B2Math.CrossSV(wB, rB), B2Math.CrossSV(wA, rA)));
                FP Cdot = B2Math.Dot(axis, vr);
                FP C = length - joint.Length;

                FP bias = FP.Zero;
                FP massScale = FP.One;
                FP impulseScale = FP.Zero;
                if (useBias)
                {
                    bias = context.JointSoftness.BiasRate * C;
                    massScale = context.JointSoftness.MassScale;
                    impulseScale = context.JointSoftness.ImpulseScale;
                }

                FP impulse = -massScale * joint.AxialMass * (Cdot + bias) - impulseScale * joint.Impulse;
                joint.Impulse += impulse;

                FVector2 P = B2Math.MulSV(impulse, axis);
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
}
