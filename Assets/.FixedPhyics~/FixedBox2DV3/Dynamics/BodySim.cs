using Box2DSharp.Common;
using System.Runtime.InteropServices;

namespace FixedBox2DV3
{
    /// <summary>
    /// Body simulation data used for integration of position and velocity.
    /// Transform data used for collision and solver preparation.
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct BodySim
    {
        /// <summary>
        /// transform for body origin
        /// </summary>
        public Transform Transform;

        /// <summary>
        /// center of mass position in world space
        /// </summary>
        public FVector2 Center;

        /// <summary>
        /// previous rotation, used for TOI check
        /// </summary>
        public Rot Rotation0;

        /// <summary>
        /// previous center of mass (world space), used for TOI check
        /// </summary>
        public FVector2 Center0;

        /// <summary>
        /// location of center of mass relative to the body origin
        /// </summary>
        public FVector2 LocalCenter;

        /// <summary>
        /// force
        /// </summary>
        public FVector2 Force;

        /// <summary>
        /// torque
        /// </summary>
        public FP Torque;

        /// <summary>
        /// mass
        /// </summary>
        public FP Mass;

        /// <summary>
        /// inverse mass
        /// </summary>
        public FP InvMass;

        /// <summary>
        /// rotational inertia about center of mass
        /// </summary>
        public FP Inertia;

        /// <summary>
        /// inverse rotational inertia
        /// </summary>
        public FP InvInertia;

        public FP MinExtent;

        public FP MaxExtent;

        /// <summary>
        /// linear damping
        /// </summary>
        public FP LinearDamping;

        /// <summary>
        /// angular damping
        /// </summary>
        public FP AngularDamping;

        /// <summary>
        /// gravity scale
        /// </summary>
        public FP GravityScale;

        /// <summary>
        /// body id - stable reference (used in BodyId)
        /// </summary>
        public int BodyId;

        /// <summary>
        /// high-speed body flag
        /// </summary>
        public bool IsFast;

        /// <summary>
        /// bullet flag (CCD)
        /// </summary>
        public bool IsBullet;

        /// <summary>
        /// linear or angular velocity exceeded limit
        /// </summary>
        public bool IsSpeedCapped;

        /// <summary>
        /// allow fast rotation
        /// </summary>
        public bool AllowFastRotation;

        /// <summary>
        /// AABB enlargement
        /// </summary>
        public bool EnlargeAABB;

        public static Sweep MakeSweep(in BodySim bodySim)
        {
            return new Sweep
            {
                C1 = bodySim.Center0,
                C2 = bodySim.Center,
                Q1 = bodySim.Rotation0,
                Q2 = bodySim.Transform.Q,
                LocalCenter = bodySim.LocalCenter
            };
        }

        public void CopyTo(ref BodySim simDst)
        {
            simDst.Transform = Transform;
            simDst.Center = Center;
            simDst.Rotation0 = Rotation0;
            simDst.Center0 = Center0;
            simDst.LocalCenter = LocalCenter;
            simDst.Force = Force;
            simDst.Torque = Torque;
            simDst.Mass = Mass;
            simDst.InvMass = InvMass;
            simDst.Inertia = Inertia;
            simDst.InvInertia = InvInertia;
            simDst.MinExtent = MinExtent;
            simDst.MaxExtent = MaxExtent;
            simDst.LinearDamping = LinearDamping;
            simDst.AngularDamping = AngularDamping;
            simDst.GravityScale = GravityScale;
            simDst.BodyId = BodyId;
            simDst.IsFast = IsFast;
            simDst.IsBullet = IsBullet;
            simDst.IsSpeedCapped = IsSpeedCapped;
            simDst.AllowFastRotation = AllowFastRotation;
            simDst.EnlargeAABB = EnlargeAABB;
        }

        public void Reset()
        {
            Transform = default;
            Center = default;
            Rotation0 = default;
            Center0 = default;
            LocalCenter = default;
            Force = default;
            Torque = default;
            Mass = default;
            InvMass = default;
            Inertia = default;
            InvInertia = default;
            MinExtent = default;
            MaxExtent = default;
            LinearDamping = default;
            AngularDamping = default;
            GravityScale = default;
            BodyId = default;
            IsFast = default;
            IsBullet = default;
            IsSpeedCapped = default;
            AllowFastRotation = default;
            EnlargeAABB = default;
        }
    }
}
