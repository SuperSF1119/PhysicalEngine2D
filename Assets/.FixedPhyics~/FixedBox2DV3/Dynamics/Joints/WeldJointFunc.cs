using System.Diagnostics;
using Box2DSharp.Common;

namespace FixedBox2DV3
{
    public static class WeldJointFunc
    {
        public static void PrepareWeldJoint(ref JointSim baseSim, JointStepContext context)
        {
            Debug.Assert(baseSim.Type == JointType.WeldJoint);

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

            ref WeldJoint joint = ref baseSim.Joint.WeldJoint;
            joint.IndexA = bodyA.SetIndex == SolverSetType.AwakeSet ? localIndexA : Core.NullIndex;
            joint.IndexB = bodyB.SetIndex == SolverSetType.AwakeSet ? localIndexB : Core.NullIndex;

            Rot qA = bodySimA.Transform.Q;
            Rot qB = bodySimB.Transform.Q;

            joint.AnchorA = B2Math.RotateVector(qA, B2Math.Sub(baseSim.LocalOriginAnchorA, bodySimA.LocalCenter));
            joint.AnchorB = B2Math.RotateVector(qB, B2Math.Sub(baseSim.LocalOriginAnchorB, bodySimB.LocalCenter));
            joint.DeltaCenter = B2Math.Sub(bodySimB.Center, bodySimA.Center);
            joint.DeltaAngle = B2Math.RelativeAngle(qB, qA) - joint.ReferenceAngle;

            FP ka = iA + iB;
            joint.AxialMass = ka > FP.Zero ? FP.One / ka : FP.Zero;

            if (joint.LinearHertz == FP.Zero)
            {
                joint.LinearSoftness = context.JointSoftness;
            }
            else
            {
                joint.LinearSoftness = Softness.MakeSoft(joint.LinearHertz, joint.LinearDampingRatio, context.H);
            }

            if (joint.AngularHertz == FP.Zero)
            {
                joint.AngularSoftness = context.JointSoftness;
            }
            else
            {
                joint.AngularSoftness = Softness.MakeSoft(joint.AngularHertz, joint.AngularDampingRatio, context.H);
            }

            if (context.EnableWarmStarting == false)
            {
                joint.LinearImpulse = FVector2.Zero;
                joint.AngularImpulse = FP.Zero;
            }
        }

        public static void WarmStartWeldJoint(ref JointSim baseSim, JointStepContext context)
        {
            FP mA = baseSim.InvMassA;
            FP mB = baseSim.InvMassB;
            FP iA = baseSim.InvIA;
            FP iB = baseSim.InvIB;

            BodyState dummyState = BodyState.Identity;

            ref WeldJoint joint = ref baseSim.Joint.WeldJoint;

            ref BodyState stateA = ref joint.IndexA == Core.NullIndex ? ref dummyState : ref context.States[joint.IndexA];
            ref BodyState stateB = ref joint.IndexB == Core.NullIndex ? ref dummyState : ref context.States[joint.IndexB];

            FVector2 rA = B2Math.RotateVector(stateA.DeltaRotation, joint.AnchorA);
            FVector2 rB = B2Math.RotateVector(stateB.DeltaRotation, joint.AnchorB);

            stateA.LinearVelocity = B2Math.MulSub(stateA.LinearVelocity, mA, joint.LinearImpulse);
            stateA.AngularVelocity -= iA * (B2Math.Cross(rA, joint.LinearImpulse) + joint.AngularImpulse);

            stateB.LinearVelocity = B2Math.MulAdd(stateB.LinearVelocity, mB, joint.LinearImpulse);
            stateB.AngularVelocity += iB * (B2Math.Cross(rB, joint.LinearImpulse) + joint.AngularImpulse);
        }

        public static void SolveWeldJoint(ref JointSim baseSim, JointStepContext context, bool useBias)
        {
            Debug.Assert(baseSim.Type == JointType.WeldJoint);

            FP mA = baseSim.InvMassA;
            FP mB = baseSim.InvMassB;
            FP iA = baseSim.InvIA;
            FP iB = baseSim.InvIB;

            BodyState dummyState = BodyState.Identity;

            ref WeldJoint joint = ref baseSim.Joint.WeldJoint;

            ref BodyState stateA = ref joint.IndexA == Core.NullIndex ? ref dummyState : ref context.States[joint.IndexA];
            ref BodyState stateB = ref joint.IndexB == Core.NullIndex ? ref dummyState : ref context.States[joint.IndexB];

            FVector2 vA = stateA.LinearVelocity;
            FP wA = stateA.AngularVelocity;
            FVector2 vB = stateB.LinearVelocity;
            FP wB = stateB.AngularVelocity;

            {
                FP bias = FP.Zero;
                FP massScale = FP.One;
                FP impulseScale = FP.Zero;
                if (useBias || joint.AngularHertz > FP.Zero)
                {
                    FP C = B2Math.RelativeAngle(stateB.DeltaRotation, stateA.DeltaRotation) + joint.DeltaAngle;
                    bias = joint.AngularSoftness.BiasRate * C;
                    massScale = joint.AngularSoftness.MassScale;
                    impulseScale = joint.AngularSoftness.ImpulseScale;
                }

                FP Cdot = wB - wA;
                FP impulse = -massScale * joint.AxialMass * (Cdot + bias) - impulseScale * joint.AngularImpulse;
                joint.AngularImpulse += impulse;

                wA -= iA * impulse;
                wB += iB * impulse;
            }

            {
                FVector2 rA = B2Math.RotateVector(stateA.DeltaRotation, joint.AnchorA);
                FVector2 rB = B2Math.RotateVector(stateB.DeltaRotation, joint.AnchorB);

                FVector2 bias = FVector2.Zero;
                FP massScale = FP.One;
                FP impulseScale = FP.Zero;
                if (useBias || joint.LinearHertz > FP.Zero)
                {
                    FVector2 dcA = stateA.DeltaPosition;
                    FVector2 dcB = stateB.DeltaPosition;
                    FVector2 C = B2Math.Add(B2Math.Add(B2Math.Sub(dcB, dcA), B2Math.Sub(rB, rA)), joint.DeltaCenter);

                    bias = B2Math.MulSV(joint.LinearSoftness.BiasRate, C);
                    massScale = joint.LinearSoftness.MassScale;
                    impulseScale = joint.LinearSoftness.ImpulseScale;
                }

                FVector2 Cdot = B2Math.Sub(B2Math.Add(vB, B2Math.CrossSV(wB, rB)), B2Math.Add(vA, B2Math.CrossSV(wA, rA)));

                B2Math.Mat22 K = default;
                K.Cx.X = mA + mB + rA.Y * rA.Y * iA + rB.Y * rB.Y * iB;
                K.Cy.X = -rA.Y * rA.X * iA - rB.Y * rB.X * iB;
                K.Cx.Y = K.Cy.X;
                K.Cy.Y = mA + mB + rA.X * rA.X * iA + rB.X * rB.X * iB;
                FVector2 b = B2Math.Solve22(K, B2Math.Add(Cdot, bias));

                FVector2 impulse = new FVector2(
                    -massScale * b.X - impulseScale * joint.LinearImpulse.X,
                    -massScale * b.Y - impulseScale * joint.LinearImpulse.Y);

                joint.LinearImpulse = B2Math.Add(joint.LinearImpulse, impulse);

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
