using Box2DSharp.Common;
using System.Diagnostics;

namespace FixedBox2DV3
{
    /// <summary>
    /// Holds solver set data. The following sets are used:
    /// - static set for all static bodies (no contacts or joints)
    /// - active set for all active bodies with body states (no contacts or joints)
    /// - disabled set for disabled bodies and their joints
    /// - all further sets are sleeping island sets along with their contacts and joints
    /// Purpose: achieve high memory locality.
    /// </summary>
    public class SolverSet
    {
        /// <summary>Body sim array. Empty for unused set.</summary>
        public B2Array<BodySim> Sims = new();

        /// <summary>Body state only exists for active set.</summary>
        public B2Array<BodyState> States = new();

        /// <summary>Holds sleeping/disabled joints. Empty for static/active set.</summary>
        public B2Array<JointSim> Joints = new();

        /// <summary>
        /// Holds all contacts for sleeping sets.
        /// Holds non-touching contacts for the awake set.
        /// </summary>
        public ContactArray Contacts = new(256);

        /// <summary>
        /// The awake set has an array of islands. Sleeping sets normally have a single island.
        /// Joints created between sleeping sets causes merge, leaving multiple islands.
        /// Static and disabled sets have no islands.
        /// </summary>
        public B2Array<IslandSim> Islands = new();

        /// <summary>Aligns with solver set id pool. Used for stable id for body/contact/joint/islands.</summary>
        public int SetIndex;

        /// <summary>
        /// Add a body sim to the set. For struct BodySim, ensures capacity and pushes.
        /// </summary>
        public int AddBodySim()
        {
            Sims.EnsureCapacity();
            Sims.Push(default);
            return Sims.Count - 1;
        }

        /// <summary>Remove body sim at index. Returns index of element moved into slot or NullIndex.</summary>
        public int RemoveBodySim(int index)
        {
            Debug.Assert(0 <= index && index < Sims.Count);
            if (index < Sims.Count - 1)
            {
                var removed = Sims.Count - 1;
                (Sims.Data[index], Sims.Data[removed]) = (Sims.Data[removed], Sims.Data[index]);
                Sims.Count -= 1;
                return removed;
            }
            Sims.Count -= 1;
            return Core.NullIndex;
        }

        /// <summary>Add body state. Only for awake set.</summary>
        public ref BodyState AddBodyState()
        {
            States.EnsureCapacity();
            ref var element = ref States.Data[States.Count];
            element = BodyState.Identity;
            States.Count += 1;
            return ref element;
        }

        /// <summary>Remove body state at index.</summary>
        public int RemoveBodyState(int index)
        {
            Debug.Assert(0 <= index && index < States.Count);
            if (index < States.Count - 1)
            {
                var removed = States.Count - 1;
                (States.Data[index], States.Data[removed]) = (States.Data[removed], States.Data[index]);
                States.Data[removed].Reset();
                States.Count -= 1;
                return removed;
            }
            States.Count -= 1;
            return Core.NullIndex;
        }

        /// <summary>Add joint to set.</summary>
        public int AddJoint()
        {
            Joints.EnsureCapacity();
            Joints.Push(default);
            return Joints.Count - 1;
        }

        /// <summary>Remove joint at index.</summary>
        public int RemoveJoint(int index)
        {
            Debug.Assert(0 <= index && index < Joints.Count);
            if (index < Joints.Count - 1)
            {
                var removed = Joints.Count - 1;
                (Joints.Data[index], Joints.Data[removed]) = (Joints.Data[removed], Joints.Data[index]);
                Joints.Count -= 1;
                return removed;
            }
            Joints.Count -= 1;
            return Core.NullIndex;
        }

        /// <summary>Add island to set.</summary>
        public int AddIsland()
        {
            Islands.EnsureCapacity();
            Islands.Push(default);
            return Islands.Count - 1;
        }

        /// <summary>Remove island at index.</summary>
        public int RemoveIsland(int index)
        {
            Debug.Assert(0 <= index && index < Islands.Count);
            if (index < Islands.Count - 1)
            {
                var removed = Islands.Count - 1;
                (Islands.Data[index], Islands.Data[removed]) = (Islands.Data[removed], Islands.Data[index]);
                Islands.Count -= 1;
                return removed;
            }
            Islands.Count -= 1;
            return Core.NullIndex;
        }

        public void Dispose()
        {
            Sims.Dispose();
            States.Dispose();
            Joints.Dispose();
            Contacts.Dispose();
            Islands.Dispose();
        }

        /// <summary>Add body to the appropriate solver set based on BodyDef.</summary>
        public static void AddBodyToSet(World world, int bodyId, in BodyDef def)
        {
            ref var body = ref world.BodyArray[bodyId];
            bool isStatic = def.Type == BodyType.StaticBody;
            int setIndex = isStatic ? SolverSetType.StaticSet : SolverSetType.AwakeSet;
            var set = world.SolverSetArray[setIndex];
            body.SetIndex = setIndex;
            body.LocalIndex = set.AddBodySim();

            FP mass = isStatic ? FP.Zero : FP.One;
            FP invMass = isStatic ? FP.Zero : FP.One;

            ref var sim = ref set.Sims.Data[body.LocalIndex];
            sim.BodyId = bodyId;
            sim.Transform = new Transform { P = def.Position, Q = def.Rotation };
            sim.Center = def.Position;
            sim.Center0 = def.Position;
            sim.Rotation0 = def.Rotation;
            sim.LocalCenter = FVector2.Zero;
            sim.Force = FVector2.Zero;
            sim.Torque = FP.Zero;
            sim.Mass = mass;
            sim.InvMass = invMass;
            sim.Inertia = mass;
            sim.InvInertia = invMass;
            sim.MinExtent = (FP)0.01m;
            sim.MaxExtent = (FP)4;
            sim.LinearDamping = def.LinearDamping;
            sim.AngularDamping = def.AngularDamping;
            sim.GravityScale = def.GravityScale;
            sim.IsBullet = def.IsBullet;
            sim.AllowFastRotation = def.AllowFastRotation;
            sim.IsSpeedCapped = false;
            sim.IsFast = false;
            sim.EnlargeAABB = false;

            if (!isStatic)
            {
                ref var state = ref set.AddBodyState();
                state.LinearVelocity = def.LinearVelocity;
                state.AngularVelocity = def.AngularVelocity;
                state.DeltaPosition = FVector2.Zero;
                state.DeltaRotation = Rot.Identity;
                state.Flags = 0;
            }
        }

        /// <summary>Remove body from its solver set.</summary>
        public static void RemoveBodyFromSet(World world, int bodyId)
        {
            ref var body = ref world.BodyArray[bodyId];
            if (body.SetIndex == Core.NullIndex)
                return;

            // --- Destroy all shapes on this body ---
            int shapeId = body.HeadShapeId;
            while (shapeId != Core.NullIndex)
            {
                ref var shape = ref world.ShapeArray[shapeId];
                int nextId = shape.NextShapeId;

                if (shape.ProxyKey != Core.NullIndex)
                {
                    world.BroadPhase.DestroyProxy(shape.ProxyKey);
                    shape.ProxyKey = Core.NullIndex;
                }

                shape.Id = Core.NullIndex;
                shape.BodyId = Core.NullIndex;
                shape.NextShapeId = Core.NullIndex;
                shape.PrevShapeId = Core.NullIndex;
                world.ShapeIdPool.FreeId(shapeId);

                shapeId = nextId;
            }
            body.HeadShapeId = Core.NullIndex;
            body.ShapeCount = 0;

            // --- Remove body sim from solver set ---
            int localIdx = body.LocalIndex;
            int setIdx = body.SetIndex;
            var set = world.SolverSetArray[setIdx];

            int movedSimFrom = set.RemoveBodySim(localIdx);
            if (movedSimFrom != Core.NullIndex)
            {
                int movedBodyId = set.Sims.Data[localIdx].BodyId;
                world.BodyArray[movedBodyId].LocalIndex = localIdx;
            }

            if (setIdx == SolverSetType.AwakeSet)
                set.RemoveBodyState(localIdx);

            body.SetIndex = Core.NullIndex;
            body.LocalIndex = Core.NullIndex;
        }

        /// <summary>Destroy a solver set and free its id.</summary>
        public static void DestroySolverSet(World world, int setIndex)
        {
            // TODO: Full implementation - move bodies to other sets, free set id
            var set = world.SolverSetArray[setIndex];
            set.Dispose();
            world.SolverSetIdPool.FreeId(set.SetIndex);
            set.SetIndex = Core.NullIndex;
        }
    }
}
