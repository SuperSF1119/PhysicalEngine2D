using Box2DSharp.Common;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace FixedBox2DV3
{
    /// <summary>
    /// Body organizational details that are not used in the solver.
    /// </summary>
    public class Body
    {
        public static Body GetBody(World world, int bodyId)
        {
            world.BodyArray.CheckIndex(bodyId);
            return world.BodyArray[bodyId];
        }

        public static Transform GetBodyTransformQuick(World world, Body body)
        {
            world.SolverSetArray.CheckIndex(body.SetIndex);
            ref readonly var set = ref world.SolverSetArray[body.SetIndex];
            Debug.Assert(0 <= body.LocalIndex && body.LocalIndex < set.Sims.Count);
            return set.Sims.Data[body.LocalIndex].Transform;
        }

        public object? UserData;

        // index of solver set stored in b2World
        // may be B2_NULL_INDEX
        public int SetIndex;

        /// <summary>
        /// body sim and state index within set, may be Core.NullIndex
        /// </summary>
        public int LocalIndex;

        // [31 : contactId | 1 : edgeIndex]
        public int HeadContactKey;

        public int ContactCount;

        public int HeadShapeId;

        public int ShapeCount;

        public int HeadChainId;

        // [31 : jointId | 1 : edgeIndex]
        public int HeadJointKey;

        public int JointCount;

        // All enabled dynamic and kinematic bodies are in an island.
        public int IslandId;

        // doubly-linked island list
        public int IslandPrev;

        public int IslandNext;

        public FP SleepThreshold;

        public FP SleepTime;

        // this is used to adjust the fellAsleep flag in the body move array
        public int BodyMoveIndex;

        public int Id;

        public BodyType Type;

        // This is monotonically advanced when a body is allocated in this slot
        // Used to check for invalid b2BodyId
        public ushort Revision;

        public bool EnableSleep;

        public bool FixedRotation;

        public bool IsSpeedCapped;

        public bool IsMarked;

        public bool AutomaticMass;

        public bool IsSleeping;

        public static void WakeBody(World world, Body body)
        {
            if (!body.IsSleeping) return;
            body.IsSleeping = false;
            body.SleepTime = FP.Zero;

            if (body.SetIndex != SolverSetType.AwakeSet) return;
            var awakeSet = world.SolverSetArray[SolverSetType.AwakeSet];
            if (body.LocalIndex < 0 || body.LocalIndex >= awakeSet.States.Count) return;
            ref var state = ref awakeSet.States.Data[body.LocalIndex];
            state.DeltaPosition = FVector2.Zero;
            state.DeltaRotation = Rot.Identity;
        }

        public static void WakeBodyById(World world, int bodyId)
        {
            if (bodyId < 0 || bodyId >= world.BodyArray.Count) return;
            ref var body = ref world.BodyArray[bodyId];
            WakeBody(world, body);
        }
    }
}
