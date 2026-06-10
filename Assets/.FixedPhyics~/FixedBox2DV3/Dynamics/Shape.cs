using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using Box2DSharp.Common;

namespace FixedBox2DV3
{
    public class Shape
    {
        public int Id;

        public int BodyId;

        public int PrevShapeId;

        public int NextShapeId;

        public ShapeType Type;

        public FP Density;

        public FP Friction;

        public FP Restitution;

        public AABB AABB;

        public AABB FatAABB;

        public FVector2 LocalCentroid;

        public int ProxyKey;

        public Filter Filter;

        public object? UserData;

        public uint CustomColor;

        public UnionShape Union;

        public ushort Revision;

        public bool IsSensor;

        public bool EnableSensorEvents;

        public bool EnableContactEvents;

        public bool EnableHitEvents;

        public bool EnablePreSolveEvents;

        public bool EnlargedAABB;

        public bool IsFast;

        public DistanceProxy MakeShapeDistanceProxy()
        {
            switch (Type)
            {
            case ShapeType.CapsuleShape:
            {
                Span<FVector2> pts = stackalloc FVector2[2];
                pts[0] = Union.Capsule.Center1;
                pts[1] = Union.Capsule.Center2;
                return DistanceFunc.MakeProxy(pts, 2, Union.Capsule.Radius);
            }
            case ShapeType.CircleShape:
                return DistanceFunc.MakeProxy(Union.Circle.Center, Union.Circle.Radius);
            case ShapeType.PolygonShape:
                return DistanceFunc.MakeProxy(Union.Polygon.Vertices, Union.Polygon.Count, Union.Polygon.Radius);
            case ShapeType.SegmentShape:
            {
                Span<FVector2> pts = stackalloc FVector2[2];
                pts[0] = Union.Segment.Point1;
                pts[1] = Union.Segment.Point2;
                return DistanceFunc.MakeProxy(pts, 2, FP.Zero);
            }
            case ShapeType.ChainSegmentShape:
            {
                Span<FVector2> pts = stackalloc FVector2[2];
                pts[0] = Union.ChainSegment.Segment.Point1;
                pts[1] = Union.ChainSegment.Segment.Point2;
                return DistanceFunc.MakeProxy(pts, 2, FP.Zero);
            }
            default:
            {
                Debug.Assert(false);
                DistanceProxy empty = new();
                return empty;
            }
            }
        }

        public void UpdateShapeAABBs(Transform transform, BodyType proxyType)
        {
            FP speculativeDistance = Core.SpeculativeDistance;
            FP aabbMargin = Core.AabbMargin;

            AABB aabb = ComputeShapeAABB(transform);
            aabb.LowerBound.X -= speculativeDistance;
            aabb.LowerBound.Y -= speculativeDistance;
            aabb.UpperBound.X += speculativeDistance;
            aabb.UpperBound.Y += speculativeDistance;
            AABB = aabb;

            FP margin = proxyType == BodyType.StaticBody ? speculativeDistance : aabbMargin;
            AABB fatAABB;
            fatAABB.LowerBound.X = aabb.LowerBound.X - margin;
            fatAABB.LowerBound.Y = aabb.LowerBound.Y - margin;
            fatAABB.UpperBound.X = aabb.UpperBound.X + margin;
            fatAABB.UpperBound.Y = aabb.UpperBound.Y + margin;
            FatAABB = fatAABB;
        }

        public AABB ComputeShapeAABB(Transform xf)
        {
            switch (Type)
            {
            case ShapeType.CapsuleShape:
                return Geometry.ComputeCapsuleAABB(Union.Capsule, xf);
            case ShapeType.CircleShape:
                return Geometry.ComputeCircleAABB(Union.Circle, xf);
            case ShapeType.PolygonShape:
                return Geometry.ComputePolygonAABB(Union.Polygon, xf);
            case ShapeType.SegmentShape:
                return Geometry.ComputeSegmentAABB(Union.Segment, xf);
            case ShapeType.ChainSegmentShape:
                return Geometry.ComputeSegmentAABB(Union.ChainSegment.Segment, xf);
            default:
            {
                Debug.Assert(false);
                AABB empty = new(xf.P, xf.P);
                return empty;
            }
            }
        }

        public static FVector2 GetShapeCentroid(Shape shape)
        {
            switch (shape.Type)
            {
            case ShapeType.CapsuleShape:
                return B2Math.Lerp(shape.Union.Capsule.Center1, shape.Union.Capsule.Center2, (FP)0.5m);
            case ShapeType.CircleShape:
                return shape.Union.Circle.Center;
            case ShapeType.PolygonShape:
                return shape.Union.Polygon.Centroid;
            case ShapeType.SegmentShape:
                return B2Math.Lerp(shape.Union.Segment.Point1, shape.Union.Segment.Point2, (FP)0.5m);
            case ShapeType.ChainSegmentShape:
                return B2Math.Lerp(shape.Union.ChainSegment.Segment.Point1, shape.Union.ChainSegment.Segment.Point2, (FP)0.5m);
            default:
                return FVector2.Zero;
            }
        }

        public FP GetShapePerimeter()
        {
            switch (Type)
            {
            case ShapeType.CapsuleShape:
                return (FP)2 * B2Math.Sub(Union.Capsule.Center1, Union.Capsule.Center2).Length() + (FP)2 * B2Math.Pi * Union.Capsule.Radius;
            case ShapeType.CircleShape:
                return (FP)2 * B2Math.Pi * Union.Circle.Radius;
            case ShapeType.PolygonShape:
            {
                var points = Union.Polygon.Vertices;
                int count = Union.Polygon.Count;
                FP perimeter = (FP)2 * B2Math.Pi * Union.Polygon.Radius;
                Debug.Assert(count > 0);
                FVector2 prev = points[count - 1];
                for (int i = 0; i < count; ++i)
                {
                    FVector2 next = points[i];
                    perimeter += B2Math.Sub(next, prev).Length();
                    prev = next;
                }

                return perimeter;
            }
            case ShapeType.SegmentShape:
                return (FP)2 * B2Math.Sub(Union.Segment.Point1, Union.Segment.Point2).Length();
            case ShapeType.ChainSegmentShape:
                return (FP)2 * B2Math.Sub(Union.ChainSegment.Segment.Point1, Union.ChainSegment.Segment.Point2).Length();
            default:
                return FP.Zero;
            }
        }

        public MassData ComputeShapeMass()
        {
            switch (Type)
            {
            case ShapeType.CapsuleShape:
                return Geometry.ComputeCapsuleMass(Union.Capsule, Density);
            case ShapeType.CircleShape:
                return Geometry.ComputeCircleMass(Union.Circle, Density);
            case ShapeType.PolygonShape:
                return Geometry.ComputePolygonMass(Union.Polygon, Density);
            default:
            {
                return new MassData();
            }
            }
        }

        public ShapeExtent ComputeShapeExtent(FVector2 localCenter)
        {
            ShapeExtent extent = new();

            switch (Type)
            {
            case ShapeType.CapsuleShape:
            {
                FP radius = Union.Capsule.Radius;
                extent.MinExtent = radius;
                FVector2 c1 = B2Math.Sub(Union.Capsule.Center1, localCenter);
                FVector2 c2 = B2Math.Sub(Union.Capsule.Center2, localCenter);
                extent.MaxExtent = FP.Sqrt(FP.Max(B2Math.LengthSquared(c1), B2Math.LengthSquared(c2))) + radius;
            }
                break;

            case ShapeType.CircleShape:
            {
                FP radius = Union.Circle.Radius;
                extent.MinExtent = radius;
                extent.MaxExtent = B2Math.Sub(Union.Circle.Center, localCenter).Length() + radius;
            }
                break;

            case ShapeType.PolygonShape:
            {
                var poly = Union.Polygon;
                FP minExtent = Core.Huge;
                FP maxExtentSqr = FP.Zero;
                int count = poly.Count;
                for (int i = 0; i < count; ++i)
                {
                    FVector2 v = poly.Vertices[i];
                    FP planeOffset = B2Math.Dot(poly.Normals[i], B2Math.Sub(v, poly.Centroid));
                    minExtent = FP.Min(minExtent, planeOffset);

                    FP distanceSqr = B2Math.LengthSquared(B2Math.Sub(v, localCenter));
                    maxExtentSqr = FP.Max(maxExtentSqr, distanceSqr);
                }

                extent.MinExtent = minExtent + poly.Radius;
                extent.MaxExtent = FP.Sqrt(maxExtentSqr) + poly.Radius;
            }
                break;

            case ShapeType.SegmentShape:
            {
                extent.MinExtent = FP.Zero;
                FVector2 c1 = B2Math.Sub(Union.Segment.Point1, localCenter);
                FVector2 c2 = B2Math.Sub(Union.Segment.Point2, localCenter);
                extent.MaxExtent = FP.Sqrt(FP.Max(B2Math.LengthSquared(c1), B2Math.LengthSquared(c2)));
            }
                break;

            case ShapeType.ChainSegmentShape:
            {
                extent.MinExtent = FP.Zero;
                FVector2 c1 = B2Math.Sub(Union.ChainSegment.Segment.Point1, localCenter);
                FVector2 c2 = B2Math.Sub(Union.ChainSegment.Segment.Point2, localCenter);
                extent.MaxExtent = FP.Sqrt(FP.Max(B2Math.LengthSquared(c1), B2Math.LengthSquared(c2)));
            }
                break;
            default:
                throw new InvalidEnumArgumentException($"Shape type {Type} is invalid");
            }

            return extent;
        }

        public static CastOutput RayCastShape(in RayCastInput input, Shape shape, Transform transform)
        {
            var localInput = input;
            localInput.Origin = B2Math.InvTransformPoint(transform, input.Origin);
            localInput.Translation = B2Math.InvRotateVector(transform.Q, input.Translation);

            CastOutput output = default;
            switch (shape.Type)
            {
            case ShapeType.CapsuleShape:
                output = Geometry.RayCastCapsule(localInput, shape.Union.Capsule);
                break;
            case ShapeType.CircleShape:
                output = Geometry.RayCastCircle(localInput, shape.Union.Circle);
                break;
            case ShapeType.PolygonShape:
                output = Geometry.RayCastPolygon(localInput, shape.Union.Polygon);
                break;
            case ShapeType.SegmentShape:
                output = Geometry.RayCastSegment(localInput, shape.Union.Segment, false);
                break;
            case ShapeType.ChainSegmentShape:
                output = Geometry.RayCastSegment(localInput, shape.Union.ChainSegment.Segment, true);
                break;
            default:
                return output;
            }

            output.Point = B2Math.TransformPoint(transform, output.Point);
            output.Normal = B2Math.RotateVector(transform.Q, output.Normal);
            return output;
        }

        public static void CreateShape(World world, ref Shape shape, int shapeId, int bodyId, in ShapeDef def)
        {
            shape.Id = shapeId;
            shape.BodyId = bodyId;
            shape.Revision = 0;
            shape.Density = def.Density;
            shape.Friction = def.Friction;
            shape.Restitution = def.Restitution;
            shape.Filter = def.Filter;
            shape.IsSensor = def.IsSensor;
            shape.EnableSensorEvents = def.EnableSensorEvents;
            shape.EnableContactEvents = def.EnableContactEvents;
            shape.EnableHitEvents = def.EnableHitEvents;
            shape.EnablePreSolveEvents = def.EnablePreSolveEvents;
            shape.CustomColor = def.CustomColor;

            ref var body = ref world.BodyArray[bodyId];
            shape.NextShapeId = body.HeadShapeId;
            body.HeadShapeId = shapeId;
            body.ShapeCount++;
        }

        public static void CreatePolygonShape(World world, ref Shape shape, int shapeId, int bodyId,
            in ShapeDef def, in Polygon polygon)
        {
            CreateShape(world, ref shape, shapeId, bodyId, def);
            shape.Type = ShapeType.PolygonShape;
            shape.Union.Polygon = polygon;

            FinalizeShapeCreation(world, ref shape, shapeId, bodyId);
        }

        public static void CreateCircleShape(World world, ref Shape shape, int shapeId, int bodyId,
            in ShapeDef def, in Circle circle)
        {
            CreateShape(world, ref shape, shapeId, bodyId, def);
            shape.Type = ShapeType.CircleShape;
            shape.Union.Circle = circle;

            FinalizeShapeCreation(world, ref shape, shapeId, bodyId);
        }

        static void FinalizeShapeCreation(World world, ref Shape shape, int shapeId, int bodyId)
        {
            ref var body = ref world.BodyArray[bodyId];
            var set = world.SolverSetArray[body.SetIndex];
            ref var sim = ref set.Sims.Data[body.LocalIndex];

            AABB aabb = shape.ComputeShapeAABB(sim.Transform);
            FP aabbMargin = Core.AabbMargin;
            shape.AABB = aabb;
            shape.FatAABB = new AABB(
                new FVector2(aabb.LowerBound.X - aabbMargin, aabb.LowerBound.Y - aabbMargin),
                new FVector2(aabb.UpperBound.X + aabbMargin, aabb.UpperBound.Y + aabbMargin));

            bool forcePair = false;
            int proxyKey = world.BroadPhase.CreateProxy(body.Type, shape.FatAABB, shape.Filter.CategoryBits, shapeId, forcePair);
            shape.ProxyKey = proxyKey;

            UpdateBodyMassFromShapes(world, bodyId);
        }

        static void UpdateBodyMassFromShapes(World world, int bodyId)
        {
            ref var body = ref world.BodyArray[bodyId];
            if (body.Type == BodyType.StaticBody || !body.AutomaticMass)
                return;

            var set = world.SolverSetArray[body.SetIndex];
            ref var sim = ref set.Sims.Data[body.LocalIndex];

            FP mass = FP.Zero;
            FP inertia = FP.Zero;
            FVector2 localCenter = FVector2.Zero;

            int shapeId = body.HeadShapeId;
            while (shapeId != Core.NullIndex)
            {
                ref var s = ref world.ShapeArray[shapeId];
                if (s.Density > FP.Zero)
                {
                    var md = s.ComputeShapeMass();
                    mass += md.Mass;
                    localCenter = B2Math.MulAdd(localCenter, md.Mass, md.Center);
                    inertia += md.RotationalInertia;
                }
                shapeId = s.NextShapeId;
            }

            if (mass > FP.Zero)
            {
                sim.Mass = mass;
                sim.InvMass = FP.One / mass;
                localCenter = B2Math.MulSV(sim.InvMass, localCenter);
                inertia -= mass * B2Math.Dot(localCenter, localCenter);
                sim.Inertia = inertia > FP.Zero ? inertia : FP.Zero;
                sim.InvInertia = sim.Inertia > FP.Zero ? FP.One / sim.Inertia : FP.Zero;
                sim.LocalCenter = localCenter;
            }
        }

        public static void DestroyShape(World world, ref Shape shape)
        {
            if (shape.Id == Core.NullIndex)
                return;

            int shapeId = shape.Id;
            int bodyId = shape.BodyId;

            if (bodyId != Core.NullIndex && bodyId < world.BodyArray.Count)
            {
                ref var body = ref world.BodyArray[bodyId];

                if (body.HeadShapeId == shapeId)
                {
                    body.HeadShapeId = shape.NextShapeId;
                }

                if (shape.PrevShapeId != Core.NullIndex)
                    world.ShapeArray[shape.PrevShapeId].NextShapeId = shape.NextShapeId;
                if (shape.NextShapeId != Core.NullIndex)
                    world.ShapeArray[shape.NextShapeId].PrevShapeId = shape.PrevShapeId;

                body.ShapeCount = System.Math.Max(0, body.ShapeCount - 1);
            }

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
        }

        public static DistanceProxy MakeShapeDistanceProxy(Shape shape)
        {
            switch (shape.Type)
            {
            case ShapeType.CapsuleShape:
            {
                Span<FVector2> pts = stackalloc FVector2[2];
                pts[0] = shape.Union.Capsule.Center1;
                pts[1] = shape.Union.Capsule.Center2;
                return DistanceFunc.MakeProxy(pts, 2, shape.Union.Capsule.Radius);
            }
            case ShapeType.CircleShape:
                return DistanceFunc.MakeProxy(shape.Union.Circle.Center, shape.Union.Circle.Radius);
            case ShapeType.PolygonShape:
                return DistanceFunc.MakeProxy(shape.Union.Polygon.Vertices, shape.Union.Polygon.Count, shape.Union.Polygon.Radius);
            case ShapeType.SegmentShape:
            {
                Span<FVector2> pts = stackalloc FVector2[2];
                pts[0] = shape.Union.Segment.Point1;
                pts[1] = shape.Union.Segment.Point2;
                return DistanceFunc.MakeProxy(pts, 2, FP.Zero);
            }
            case ShapeType.ChainSegmentShape:
            {
                Span<FVector2> pts = stackalloc FVector2[2];
                pts[0] = shape.Union.ChainSegment.Segment.Point1;
                pts[1] = shape.Union.ChainSegment.Segment.Point2;
                return DistanceFunc.MakeProxy(pts, 2, FP.Zero);
            }
            default:
            {
                Debug.Assert(false);
                DistanceProxy empty = new();
                return empty;
            }
            }
        }
    }
}
