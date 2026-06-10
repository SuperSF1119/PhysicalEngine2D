using Box2DSharp.Common;
using System.Runtime.InteropServices;

namespace FixedBox2DV3
{
    /// <summary>
    /// Joint type enumeration.
    /// Useful because all joint types use JointId and sometimes you want to get the type of a joint.
    /// </summary>
    public enum JointType
    {
        DistanceJoint,
        MotorJoint,
        MouseJoint,
        PrismaticJoint,
        RevoluteJoint,
        WeldJoint,
        WheelJoint,
        JointTypeCount
    }

    /// <summary>
    /// A joint edge is used to connect bodies and joints together
    /// in a joint graph where each body is a node and each joint
    /// is an edge. A joint edge belongs to a doubly linked list
    /// maintained in each attached body. Each joint has two joint
    /// nodes, one for each attached body.
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct JointEdge
    {
        public int BodyId;
        public int PrevKey;
        public int NextKey;
    }

    /// <summary>
    /// Map from JointId to Joint in the solver sets.
    /// Data fields only (no World-dependent static methods).
    /// </summary>
    public class Joint
    {
        public object? UserData;

        /// <summary>Index of simulation set stored in World. B2_NULL_INDEX when slot is free.</summary>
        public int SetIndex;

        /// <summary>Index into the constraint graph color array, may be B2_NULL_INDEX for sleeping/disabled joints. B2_NULL_INDEX when slot is free.</summary>
        public int ColorIndex;

        /// <summary>Joint index within set or graph color. B2_NULL_INDEX when slot is free.</summary>
        public int LocalIndex;

        public JointEdge[] Edges = new JointEdge[2];

        public int JointId;
        public int IslandId;
        public int IslandPrev;
        public int IslandNext;

        /// <summary>Monotonically advanced when a joint is allocated in this slot. Used to check for invalid JointId.</summary>
        public ushort Revision;

        public FP DrawSize;
        public JointType Type;
        public bool IsMarked;
        public bool CollideConnected;

        public static void CreateJoint(World world, ref Joint joint, int jointId, in JointDef def)
        {
            // TODO: Full implementation - set type, edges, add to solver set based on def type
            joint.JointId = jointId;
            joint.Revision = (ushort)(joint.Revision + 1);
            joint.SetIndex = Core.NullIndex;
            joint.Type = def.Type;
        }

        public static void DestroyJoint(World world, ref Joint joint)
        {
            // TODO: Full implementation - unlink from bodies, remove from solver set
            joint.JointId = Core.NullIndex;
            joint.SetIndex = Core.NullIndex;
        }
    }
}
