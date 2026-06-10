using System.Runtime.InteropServices;
using Box2DSharp.Common;

namespace FixedBox2DV3
{
    /// <summary>Base joint definition - use specific def types (DistanceJointDef, etc.) with CreateJoint overloads.</summary>
    public struct JointDef
    {
        public JointType Type;
        public BodyId BodyIdA;
        public BodyId BodyIdB;
        public object? UserData;
        public bool CollideConnected;
    }

    #region DistanceJoint

    [StructLayout(LayoutKind.Sequential)]
    public struct DistanceJoint
    {
        public FP Length;
        public FP Hertz;
        public FP DampingRatio;
        public FP MinLength;
        public FP MaxLength;
        public FP MaxMotorForce;
        public FP MotorSpeed;
        public FP Impulse;
        public FP LowerImpulse;
        public FP UpperImpulse;
        public FP MotorImpulse;
        public int IndexA;
        public int IndexB;
        public FVector2 AnchorA;
        public FVector2 AnchorB;
        public FVector2 DeltaCenter;
        public Softness DistanceSoftness;
        public FP AxialMass;
        public bool EnableSpring;
        public bool EnableLimit;
        public bool EnableMotor;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct DistanceJointDef
    {
        public BodyId BodyIdA;
        public BodyId BodyIdB;
        public FVector2 LocalAnchorA;
        public FVector2 LocalAnchorB;
        public FP Length;
        public bool EnableSpring;
        public FP Hertz;
        public FP DampingRatio;
        public bool EnableLimit;
        public FP MinLength;
        public FP MaxLength;
        public bool EnableMotor;
        public FP MaxMotorForce;
        public FP MotorSpeed;
        public bool CollideConnected;
        public object? UserData;
        public int InternalValue;

        public static DistanceJointDef DefaultDistanceJointDef()
        {
            return new DistanceJointDef
            {
                Length = FP.One,
                MaxLength = Core.Huge,
                InternalValue = Core.SecretCookie
            };
        }
    }

    #endregion

    #region RevoluteJoint

    [StructLayout(LayoutKind.Sequential)]
    public struct RevoluteJoint
    {
        public FVector2 LinearImpulse;
        public FP SpringImpulse;
        public FP MotorImpulse;
        public FP LowerImpulse;
        public FP UpperImpulse;
        public FP Hertz;
        public FP DampingRatio;
        public FP MaxMotorTorque;
        public FP MotorSpeed;
        public FP ReferenceAngle;
        public FP LowerAngle;
        public FP UpperAngle;
        public int IndexA;
        public int IndexB;
        public FVector2 AnchorA;
        public FVector2 AnchorB;
        public FVector2 DeltaCenter;
        public FP DeltaAngle;
        public FP AxialMass;
        public Softness SpringSoftness;
        public bool EnableSpring;
        public bool EnableMotor;
        public bool EnableLimit;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct RevoluteJointDef
    {
        public BodyId BodyIdA;
        public BodyId BodyIdB;
        public FVector2 LocalAnchorA;
        public FVector2 LocalAnchorB;
        public FP ReferenceAngle;
        public bool EnableSpring;
        public FP Hertz;
        public FP DampingRatio;
        public bool EnableLimit;
        public FP LowerAngle;
        public FP UpperAngle;
        public bool EnableMotor;
        public FP MaxMotorTorque;
        public FP MotorSpeed;
        public FP DrawSize;
        public bool CollideConnected;
        public object? UserData;
        public int InternalValue;

        public static RevoluteJointDef DefaultRevoluteJointDef()
        {
            return new RevoluteJointDef
            {
                DrawSize = (FP)0.25m,
                InternalValue = Core.SecretCookie
            };
        }
    }

    #endregion

    #region PrismaticJoint

    [StructLayout(LayoutKind.Sequential)]
    public struct PrismaticJoint
    {
        public FVector2 LocalAxisA;
        public FVector2 Impulse;
        public FP SpringImpulse;
        public FP MotorImpulse;
        public FP LowerImpulse;
        public FP UpperImpulse;
        public FP Hertz;
        public FP DampingRatio;
        public FP MaxMotorForce;
        public FP MotorSpeed;
        public FP ReferenceAngle;
        public FP LowerTranslation;
        public FP UpperTranslation;
        public int IndexA;
        public int IndexB;
        public FVector2 AnchorA;
        public FVector2 AnchorB;
        public FVector2 AxisA;
        public FVector2 DeltaCenter;
        public FP DeltaAngle;
        public FP AxialMass;
        public Softness SpringSoftness;
        public bool EnableSpring;
        public bool EnableLimit;
        public bool EnableMotor;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct PrismaticJointDef
    {
        public BodyId BodyIdA;
        public BodyId BodyIdB;
        public FVector2 LocalAnchorA;
        public FVector2 LocalAnchorB;
        public FVector2 LocalAxisA;
        public FP ReferenceAngle;
        public bool EnableSpring;
        public FP Hertz;
        public FP DampingRatio;
        public bool EnableLimit;
        public FP LowerTranslation;
        public FP UpperTranslation;
        public bool EnableMotor;
        public FP MaxMotorForce;
        public FP MotorSpeed;
        public bool CollideConnected;
        public object? UserData;
        public int InternalValue;

        public static PrismaticJointDef DefaultPrismaticJointDef()
        {
            return new PrismaticJointDef
            {
                LocalAxisA = FVector2.Right,
                InternalValue = Core.SecretCookie
            };
        }
    }

    #endregion

    #region WeldJoint

    [StructLayout(LayoutKind.Sequential)]
    public struct WeldJoint
    {
        public FP ReferenceAngle;
        public FP LinearHertz;
        public FP LinearDampingRatio;
        public FP AngularHertz;
        public FP AngularDampingRatio;
        public Softness LinearSoftness;
        public Softness AngularSoftness;
        public FVector2 LinearImpulse;
        public FP AngularImpulse;
        public int IndexA;
        public int IndexB;
        public FVector2 AnchorA;
        public FVector2 AnchorB;
        public FVector2 DeltaCenter;
        public FP DeltaAngle;
        public FP AxialMass;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct WeldJointDef
    {
        public BodyId BodyIdA;
        public BodyId BodyIdB;
        public FVector2 LocalAnchorA;
        public FVector2 LocalAnchorB;
        public FP ReferenceAngle;
        public FP LinearHertz;
        public FP AngularHertz;
        public FP LinearDampingRatio;
        public FP AngularDampingRatio;
        public bool CollideConnected;
        public object? UserData;
        public int InternalValue;

        public static WeldJointDef DefaultWeldJointDef()
        {
            return new WeldJointDef
            {
                InternalValue = Core.SecretCookie
            };
        }
    }

    #endregion

    #region WheelJoint

    [StructLayout(LayoutKind.Sequential)]
    public struct WheelJoint
    {
        public FVector2 LocalAxisA;
        public FP PerpImpulse;
        public FP MotorImpulse;
        public FP SpringImpulse;
        public FP LowerImpulse;
        public FP UpperImpulse;
        public FP MaxMotorTorque;
        public FP MotorSpeed;
        public FP LowerTranslation;
        public FP UpperTranslation;
        public FP Hertz;
        public FP DampingRatio;
        public int IndexA;
        public int IndexB;
        public FVector2 AnchorA;
        public FVector2 AnchorB;
        public FVector2 AxisA;
        public FVector2 DeltaCenter;
        public FP PerpMass;
        public FP MotorMass;
        public FP AxialMass;
        public Softness SpringSoftness;
        public bool EnableSpring;
        public bool EnableMotor;
        public bool EnableLimit;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct WheelJointDef
    {
        public BodyId BodyIdA;
        public BodyId BodyIdB;
        public FVector2 LocalAnchorA;
        public FVector2 LocalAnchorB;
        public FVector2 LocalAxisA;
        public bool EnableSpring;
        public FP Hertz;
        public FP DampingRatio;
        public bool EnableLimit;
        public FP LowerTranslation;
        public FP UpperTranslation;
        public bool EnableMotor;
        public FP MaxMotorTorque;
        public FP MotorSpeed;
        public bool CollideConnected;
        public object? UserData;
        public int InternalValue;

        public static WheelJointDef DefaultWheelJointDef()
        {
            return new WheelJointDef
            {
                LocalAxisA = FVector2.Up,
                EnableSpring = true,
                Hertz = FP.One,
                DampingRatio = (FP)0.7m,
                InternalValue = Core.SecretCookie
            };
        }
    }

    #endregion

    #region MotorJoint

    [StructLayout(LayoutKind.Sequential)]
    public struct MotorJoint
    {
        public FVector2 LinearOffset;
        public FP AngularOffset;
        public FVector2 LinearImpulse;
        public FP AngularImpulse;
        public FP MaxForce;
        public FP MaxTorque;
        public FP CorrectionFactor;
        public int IndexA;
        public int IndexB;
        public FVector2 AnchorA;
        public FVector2 AnchorB;
        public FVector2 DeltaCenter;
        public FP DeltaAngle;
        public Matrix2x2 LinearMass;
        public FP AngularMass;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct MotorJointDef
    {
        public BodyId BodyIdA;
        public BodyId BodyIdB;
        public FVector2 LinearOffset;
        public FP AngularOffset;
        public FP MaxForce;
        public FP MaxTorque;
        public FP CorrectionFactor;
        public bool CollideConnected;
        public object? UserData;
        public int InternalValue;

        public static MotorJointDef DefaultMotorJointDef()
        {
            return new MotorJointDef
            {
                MaxForce = FP.One,
                MaxTorque = FP.One,
                CorrectionFactor = (FP)0.3m,
                InternalValue = Core.SecretCookie
            };
        }
    }

    #endregion

    #region MouseJoint

    [StructLayout(LayoutKind.Sequential)]
    public struct MouseJoint
    {
        public FVector2 TargetA;
        public FP Hertz;
        public FP DampingRatio;
        public FP MaxForce;
        public FVector2 LinearImpulse;
        public FP AngularImpulse;
        public Softness LinearSoftness;
        public Softness AngularSoftness;
        public int IndexB;
        public FVector2 AnchorB;
        public FVector2 DeltaCenter;
        public Matrix2x2 LinearMass;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct MouseJointDef
    {
        public BodyId BodyIdA;
        public BodyId BodyIdB;
        public FVector2 Target;
        public FP Hertz;
        public FP DampingRatio;
        public FP MaxForce;
        public bool CollideConnected;
        public object? UserData;
        public int InternalValue;

        public static MouseJointDef DefaultMouseJointDef()
        {
            return new MouseJointDef
            {
                Hertz = (FP)4,
                DampingRatio = FP.One,
                MaxForce = FP.One,
                InternalValue = Core.SecretCookie
            };
        }
    }

    #endregion
}
