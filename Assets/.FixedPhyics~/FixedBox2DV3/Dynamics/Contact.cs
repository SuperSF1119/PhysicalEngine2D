using System;
using System.Diagnostics;
using Box2DSharp.Common;

namespace FixedBox2DV3
{
    public class Contact
    {
        static readonly B2ObjectPool<Contact> Pool = new(512);

        public int SetIndex = Core.NullIndex;
        public int ColorIndex = Core.NullIndex;
        public int LocalIndex = Core.NullIndex;

        public ContactEdge Edge0;
        public ContactEdge Edge1;

        public int ShapeIdA;
        public int ShapeIdB;

        public int IslandPrev;
        public int IslandNext;
        public int IslandId;

        public int ContactId = Core.NullIndex;

        public ContactFlags Flags;

        public bool IsMarked;

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
        public static Contact Rent()
        {
            var c = Pool.Get();
            c.SetIndex = Core.NullIndex;
            c.ColorIndex = Core.NullIndex;
            c.LocalIndex = Core.NullIndex;
            c.ContactId = Core.NullIndex;
            c.ShapeIdA = 0;
            c.ShapeIdB = 0;
            c.IslandPrev = 0;
            c.IslandNext = 0;
            c.IslandId = 0;
            c.Flags = 0;
            c.IsMarked = false;
            c.Edge0 = default;
            c.Edge1 = default;
            return c;
        }

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
        public static void Return(Contact c)
        {
            if (c != null) Pool.Return(c);
        }

        public static FP MixFriction(FP friction1, FP friction2)
        {
            return FP.Sqrt(friction1 * friction2);
        }

        public static FP MixRestitution(FP restitution1, FP restitution2)
        {
            return restitution1 > restitution2 ? restitution1 : restitution2;
        }

        public static void InitializeContactRegisters()
        {
            // Collision dispatch is handled directly in UpdateContact via switch
        }

        public static bool TestShapeOverlap(
            Shape shapeA, Transform xfA,
            Shape shapeB, Transform xfB,
            ref DistanceCache cache)
        {
            var proxyA = Shape.MakeShapeDistanceProxy(shapeA);
            var proxyB = Shape.MakeShapeDistanceProxy(shapeB);
            var input = new DistanceInput
            {
                ProxyA = proxyA,
                ProxyB = proxyB,
                TransformA = xfA,
                TransformB = xfB,
                UseRadii = true
            };
            var output = DistanceFunc.ShapeDistance(ref cache, input, null, 0);
            return output.Distance < (FP)10 * FP.Epsilon;
        }

        public static Manifold ComputeManifold(
            Shape shapeA, Transform xfA,
            Shape shapeB, Transform xfB,
            ref DistanceCache cache)
        {
            ShapeType typeA = shapeA.Type;
            ShapeType typeB = shapeB.Type;

            if (typeA == ShapeType.CircleShape && typeB == ShapeType.CircleShape)
                return ManifoldFunc.CollideCircles(shapeA.Union.Circle, xfA, shapeB.Union.Circle, xfB);
            if (typeA == ShapeType.CapsuleShape && typeB == ShapeType.CircleShape)
                return ManifoldFunc.CollideCapsuleAndCircle(shapeA.Union.Capsule, xfA, shapeB.Union.Circle, xfB);
            if (typeA == ShapeType.CircleShape && typeB == ShapeType.CapsuleShape)
            {
                var m = ManifoldFunc.CollideCapsuleAndCircle(shapeB.Union.Capsule, xfB, shapeA.Union.Circle, xfA);
                return FlipManifold(m);
            }
            if (typeA == ShapeType.CapsuleShape && typeB == ShapeType.CapsuleShape)
                return ManifoldFunc.CollideCapsules(shapeA.Union.Capsule, xfA, shapeB.Union.Capsule, xfB);
            if (typeA == ShapeType.PolygonShape && typeB == ShapeType.CircleShape)
                return ManifoldFunc.CollidePolygonAndCircle(shapeA.Union.Polygon, xfA, shapeB.Union.Circle, xfB);
            if (typeA == ShapeType.CircleShape && typeB == ShapeType.PolygonShape)
            {
                var m = ManifoldFunc.CollidePolygonAndCircle(shapeB.Union.Polygon, xfB, shapeA.Union.Circle, xfA);
                return FlipManifold(m);
            }
            if (typeA == ShapeType.PolygonShape && typeB == ShapeType.CapsuleShape)
                return ManifoldFunc.CollidePolygonAndCapsule(shapeA.Union.Polygon, xfA, shapeB.Union.Capsule, xfB);
            if (typeA == ShapeType.CapsuleShape && typeB == ShapeType.PolygonShape)
            {
                var m = ManifoldFunc.CollidePolygonAndCapsule(shapeB.Union.Polygon, xfB, shapeA.Union.Capsule, xfA);
                return FlipManifold(m);
            }
            if (typeA == ShapeType.PolygonShape && typeB == ShapeType.PolygonShape)
                return ManifoldFunc.CollidePolygons(shapeA.Union.Polygon, xfA, shapeB.Union.Polygon, xfB);
            if (typeA == ShapeType.SegmentShape && typeB == ShapeType.CircleShape)
                return ManifoldFunc.CollideSegmentAndCircle(shapeA.Union.Segment, xfA, shapeB.Union.Circle, xfB);
            if (typeA == ShapeType.SegmentShape && typeB == ShapeType.CapsuleShape)
                return ManifoldFunc.CollideSegmentAndCapsule(shapeA.Union.Segment, xfA, shapeB.Union.Capsule, xfB);
            if (typeA == ShapeType.SegmentShape && typeB == ShapeType.PolygonShape)
                return ManifoldFunc.CollideSegmentAndPolygon(shapeA.Union.Segment, xfA, shapeB.Union.Polygon, xfB);
            if (typeA == ShapeType.ChainSegmentShape && typeB == ShapeType.CircleShape)
                return ManifoldFunc.CollideChainSegmentAndCircle(shapeA.Union.ChainSegment, xfA, shapeB.Union.Circle, xfB);
            if (typeA == ShapeType.ChainSegmentShape && typeB == ShapeType.CapsuleShape)
                return ManifoldFunc.CollideChainSegmentAndCapsule(shapeA.Union.ChainSegment, xfA, shapeB.Union.Capsule, xfB, ref cache);
            if (typeA == ShapeType.ChainSegmentShape && typeB == ShapeType.PolygonShape)
                return ManifoldFunc.CollideChainSegmentAndPolygon(shapeA.Union.ChainSegment, xfA, shapeB.Union.Polygon, xfB, ref cache);

            return default;
        }

        private static Manifold FlipManifold(Manifold m)
        {
            m.Normal = B2Math.Neg(m.Normal);
            return m;
        }

        public static void UpdateContact(
            World world, ContactSim contactSim, Shape shapeA, Transform transformA,
            FVector2 centerOffsetA, Shape shapeB, Transform transformB, FVector2 centerOffsetB)
        {
            bool wasTouching = contactSim.SimFlags.IsSet(ContactSimFlags.TouchingFlag);

            Debug.Assert(contactSim.ContactId != Core.NullIndex);
            var contact = world.ContactArray[contactSim.ContactId];

            bool isSensor = shapeA.IsSensor || shapeB.IsSensor;
            bool touching;

            if (isSensor)
            {
                touching = TestShapeOverlap(shapeA, transformA, shapeB, transformB, ref contactSim.Cache);
                contactSim.Manifold = default;
            }
            else
            {
                contactSim.Manifold = ComputeManifold(shapeA, transformA, shapeB, transformB, ref contactSim.Cache);
                touching = contactSim.Manifold.PointCount > 0;
            }

            if (touching)
            {
                contactSim.SimFlags |= ContactSimFlags.TouchingFlag;
            }
            else
            {
                contactSim.SimFlags &= ~ContactSimFlags.TouchingFlag;
            }

            if (!wasTouching && touching)
            {
                contactSim.SimFlags |= ContactSimFlags.StartedTouching;
            }

            if (wasTouching && !touching)
            {
                contactSim.SimFlags |= ContactSimFlags.StoppedTouching;
            }
        }

        public static int CreateContact(World world, Shape shapeA, int bodyIdA, Shape shapeB, int bodyIdB)
        {
            int contactId = world.ContactIdPool.AllocId();
            if (contactId >= world.ContactArray.Count)
            {
                while (world.ContactArray.Count <= contactId)
                {
                    if (world.ContactArray.Count == world.ContactArray.Capacity)
                        world.ContactArray.Grow();
                    if (world.ContactArray.Data[world.ContactArray.Count] == null)
                        world.ContactArray.Data[world.ContactArray.Count] = Rent();
                    world.ContactArray.Count++;
                }
            }

            ref var contact = ref world.ContactArray[contactId];
            contact.ContactId = contactId;
            contact.ShapeIdA = shapeA.Id;
            contact.ShapeIdB = shapeB.Id;
            contact.Flags = 0;
            contact.IslandId = Core.NullIndex;
            contact.IslandPrev = Core.NullIndex;
            contact.IslandNext = Core.NullIndex;
            contact.IsMarked = false;

            if (shapeA.IsSensor || shapeB.IsSensor)
                contact.Flags |= ContactFlags.ContactSensorFlag;
            if (shapeA.EnableSensorEvents || shapeB.EnableSensorEvents)
                contact.Flags |= ContactFlags.ContactEnableSensorEvents;
            if (shapeA.EnableContactEvents || shapeB.EnableContactEvents)
                contact.Flags |= ContactFlags.ContactEnableContactEvents;

            contact.Edge0.BodyId = bodyIdA;
            contact.Edge0.PrevKey = Core.NullIndex;
            contact.Edge0.NextKey = world.BodyArray[bodyIdA].HeadContactKey;

            contact.Edge1.BodyId = bodyIdB;
            contact.Edge1.PrevKey = Core.NullIndex;
            contact.Edge1.NextKey = world.BodyArray[bodyIdB].HeadContactKey;

            world.BodyArray[bodyIdA].HeadContactKey = contactId << 1 | 0;
            world.BodyArray[bodyIdA].ContactCount += 1;
            world.BodyArray[bodyIdB].HeadContactKey = contactId << 1 | 1;
            world.BodyArray[bodyIdB].ContactCount += 1;

            var awakeSet = world.SolverSetArray[SolverSetType.AwakeSet];
            var contactSim = awakeSet.Contacts.AddContact();
            contactSim.ContactId = contactId;
            contactSim.BodyIdA = bodyIdA;
            contactSim.BodyIdB = bodyIdB;
            contactSim.ShapeIdA = shapeA.Id;
            contactSim.ShapeIdB = shapeB.Id;
            contactSim.Friction = MixFriction(shapeA.Friction, shapeB.Friction);
            contactSim.Restitution = MixRestitution(shapeA.Restitution, shapeB.Restitution);
            contactSim.SimFlags = 0;

            if (shapeA.EnableHitEvents || shapeB.EnableHitEvents)
                contactSim.SimFlags |= ContactSimFlags.EnableHitEvent;
            if (shapeA.EnablePreSolveEvents || shapeB.EnablePreSolveEvents)
                contactSim.SimFlags |= ContactSimFlags.EnablePreSolveEvents;

            contact.SetIndex = SolverSetType.AwakeSet;
            contact.LocalIndex = awakeSet.Contacts.Count - 1;
            contact.ColorIndex = Core.NullIndex;

            return contactId;
        }

        public static void DestroyContact(World world, int contactId, bool wakeBodies)
        {
            if (contactId < 0 || contactId >= world.ContactArray.Count)
                return;

            var contact = world.ContactArray[contactId];
            if (contact.ContactId == Core.NullIndex)
                return;

            // TODO: Remove from body contact lists, remove from solver set/graph color, unlink island
            contact.ContactId = Core.NullIndex;
            contact.SetIndex = Core.NullIndex;
            contact.LocalIndex = Core.NullIndex;
            contact.ColorIndex = Core.NullIndex;

            world.ContactIdPool.FreeId(contactId);
        }
    }
}
