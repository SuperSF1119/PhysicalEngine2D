using Box2DSharp.Common;
using System.Runtime.InteropServices;

namespace FixedBox2DV3
{
    /// <summary>
    /// Joint union - overlapping storage for all joint data types.
    /// </summary>
    [StructLayout(LayoutKind.Explicit)]
    public struct JointUnion
    {
        [FieldOffset(0)]
        public DistanceJoint DistanceJoint;

        [FieldOffset(0)]
        public MotorJoint MotorJoint;

        [FieldOffset(0)]
        public MouseJoint MouseJoint;

        [FieldOffset(0)]
        public RevoluteJoint RevoluteJoint;

        [FieldOffset(0)]
        public PrismaticJoint PrismaticJoint;

        [FieldOffset(0)]
        public WeldJoint WeldJoint;

        [FieldOffset(0)]
        public WheelJoint WheelJoint;
    }

    /// <summary>
    /// The base joint simulation struct. Joints are used to constraint two bodies together in
    /// various fashions. Some joints also feature limits and motors.
    /// Struct for NativeArray compatibility.
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct JointSim
    {
        public int JointId;
        public int BodyIdA;
        public int BodyIdB;
        public JointType Type;

        /// <summary>Anchors relative to body origin</summary>
        public FVector2 LocalOriginAnchorA;
        public FVector2 LocalOriginAnchorB;

        public FP InvMassA;
        public FP InvMassB;
        public FP InvIA;
        public FP InvIB;

        public JointUnion Joint;

        public void CopyTo(ref JointSim jointDst)
        {
            jointDst.JointId = JointId;
            jointDst.BodyIdA = BodyIdA;
            jointDst.BodyIdB = BodyIdB;
            jointDst.Type = Type;
            jointDst.LocalOriginAnchorA = LocalOriginAnchorA;
            jointDst.LocalOriginAnchorB = LocalOriginAnchorB;
            jointDst.InvMassA = InvMassA;
            jointDst.InvMassB = InvMassB;
            jointDst.InvIA = InvIA;
            jointDst.InvIB = InvIB;
            jointDst.Joint = Joint;
        }

        public void Reset()
        {
            JointId = 0;
            BodyIdA = 0;
            BodyIdB = 0;
            Type = default;
            LocalOriginAnchorA = default;
            LocalOriginAnchorB = default;
            InvMassA = default;
            InvMassB = default;
            InvIA = default;
            InvIB = default;
            Joint = default;
        }
    }
}
