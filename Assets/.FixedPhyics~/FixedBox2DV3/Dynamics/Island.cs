using Box2DSharp.Common;

namespace FixedBox2DV3
{
    /// <summary>
    /// Persistent island for awake bodies, joints, and contacts.
    /// Data fields only - OMIT World-dependent methods.
    /// </summary>
    public class Island
    {
        /// <summary>Index of solver set stored in world. May be Core.NullIndex.</summary>
        public int SetIndex;

        /// <summary>Island index within set. May be Core.NullIndex.</summary>
        public int LocalIndex;

        public int IslandId;

        public int HeadBody;
        public int TailBody;
        public int BodyCount;

        public int HeadContact;
        public int TailContact;
        public int ContactCount;

        public int HeadJoint;
        public int TailJoint;
        public int JointCount;

        /// <summary>Union find parent.</summary>
        public int ParentIsland;

        /// <summary>Tracks how many contacts have been removed from this island.</summary>
        public int ConstraintRemoveCount;

        /// <summary>Reset island to default/empty state.</summary>
        public void Reset()
        {
            SetIndex = Core.NullIndex;
            LocalIndex = Core.NullIndex;
            IslandId = Core.NullIndex;
            HeadBody = Core.NullIndex;
            TailBody = Core.NullIndex;
            BodyCount = 0;
            HeadContact = Core.NullIndex;
            TailContact = Core.NullIndex;
            ContactCount = 0;
            HeadJoint = Core.NullIndex;
            TailJoint = Core.NullIndex;
            JointCount = 0;
            ParentIsland = Core.NullIndex;
            ConstraintRemoveCount = 0;
        }
    }

    /// <summary>
    /// Island simulation data - minimal struct for solver set storage.
    /// </summary>
    public struct IslandSim
    {
        public int IslandId;

        public void CopyTo(ref IslandSim dst)
        {
            dst.IslandId = IslandId;
        }

        public void Reset()
        {
            IslandId = 0;
        }
    }
}
