using Box2DSharp.Common;
using System.Runtime.InteropServices;

namespace FixedBox2DV3
{
    /// <summary>
    /// A body definition holds all the data needed to construct a rigid body.
    /// You can safely re-use body definitions. Shapes are added to a body after construction.
    /// Body definitions are temporary objects used to bundle creation parameters.
    /// Must be initialized using DefaultBodyDef().
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct BodyDef
    {
        /// The body type: static, kinematic, or dynamic.
        public BodyType Type;

        /// The initial world position of the body.
        public FVector2 Position;

        /// The initial world rotation of the body.
        public Rot Rotation;

        /// The initial linear velocity of the body's origin.
        public FVector2 LinearVelocity;

        /// The initial angular velocity. Radians per second.
        public FP AngularVelocity;

        /// Linear damping to reduce linear velocity.
        public FP LinearDamping;

        /// Angular damping to reduce angular velocity.
        public FP AngularDamping;

        /// Scale the gravity applied to this body.
        public FP GravityScale;

        /// Sleep velocity threshold.
        public FP SleepThreshold;

        /// Use this to store application specific body data.
        public object UserData;

        /// Set to false if this body should never fall asleep.
        public bool EnableSleep;

        /// Is this body initially awake or sleeping?
        public bool IsAwake;

        /// Should this body be prevented from rotating?
        public bool FixedRotation;

        /// Treat as high speed object for CCD against dynamic/kinematic bodies.
        public bool IsBullet;

        /// Used to disable a body. A disabled body does not move or collide.
        public bool IsEnabled;

        /// Automatically compute mass from shapes. Default is true.
        public bool AutomaticMass;

        /// Allow this body to bypass rotational speed limits (e.g. wheels).
        public bool AllowFastRotation;

        /// Used internally to detect a valid definition. DO NOT SET.
        public int InternalValue;

        /// Use this to initialize your body definition
        public static BodyDef DefaultBodyDef()
        {
            return new BodyDef
            {
                Type = BodyType.StaticBody,
                Rotation = Rot.Identity,
                SleepThreshold = (FP)0.05m * Core.LengthUnitsPerMeter,
                GravityScale = FP.One,
                EnableSleep = true,
                IsAwake = true,
                IsEnabled = true,
                AutomaticMass = true,
                InternalValue = Core.SecretCookie
            };
        }
    }
}
