using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using Box2DSharp.Common;

namespace FixedBox2DV3
{
    /// <summary>
    /// Shape type
    /// </summary>
    public enum ShapeType
    {
        CircleShape,
        CapsuleShape,
        SegmentShape,
        PolygonShape,
        ChainSegmentShape,
        ShapeTypeCount
    }

    /// <summary>
    /// Filter for collision on shapes.
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct Filter
    {
        public ulong CategoryBits;
        public ulong MaskBits;
        public int GroupIndex;

        public Filter(ulong categoryBits, ulong maskBits, int groupIndex)
        {
            CategoryBits = categoryBits;
            MaskBits = maskBits;
            GroupIndex = groupIndex;
        }

        public static Filter DefaultFilter()
        {
            return new Filter(0x0001UL, ulong.MaxValue, 0);
        }
    }

    /// <summary>
    /// Low level ray-cast input data
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct RayCastInput
    {
        public FVector2 Origin;
        public FVector2 Translation;
        public FP MaxFraction;

        public RayCastInput(FVector2 origin, FVector2 translation, FP maxFraction)
        {
            Origin = origin;
            Translation = translation;
            MaxFraction = maxFraction;
        }

        public static implicit operator RayCastInput((FVector2 origin, FVector2 translation, FP maxFraction) tuple)
        {
            return new RayCastInput(tuple.origin, tuple.translation, tuple.maxFraction);
        }
    }

    /// <summary>
    /// Low level shape cast input in generic form.
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct ShapeCastInput
    {
        public FixedArray8<FVector2> Points;
        public int Count;
        public FP Radius;
        public FVector2 Translation;
        public FP MaxFraction;
    }

    /// <summary>
    /// A convex hull. Used to create convex polygons.
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct Hull
    {
        public FixedArray8<FVector2> Points;
        public int Count;
    }

    public static class HullFunc
    {
        public static Hull RecurseHull(FVector2 p1, FVector2 p2, Span<FVector2> ps, int count)
        {
            Hull hull = new();
            hull.Count = 0;

            if (count == 0)
            {
                return hull;
            }

            FVector2 e = B2Math.Normalize(B2Math.Sub(p2, p1));

            Span<FVector2> rightPoints = stackalloc FVector2[Core.MaxPolygonVertices];
            int rightCount = 0;

            int bestIndex = 0;
            FP bestDistance = B2Math.Cross(B2Math.Sub(ps[bestIndex], p1), e);
            if (bestDistance > FP.Zero)
            {
                rightPoints[rightCount++] = ps[bestIndex];
            }

            for (int i = 1; i < count; ++i)
            {
                FP distance = B2Math.Cross(B2Math.Sub(ps[i], p1), e);
                if (distance > bestDistance)
                {
                    bestIndex = i;
                    bestDistance = distance;
                }

                if (distance > FP.Zero)
                {
                    rightPoints[rightCount++] = ps[i];
                }
            }

            if (bestDistance < (FP)2 * Core.LinearSlop)
            {
                return hull;
            }

            FVector2 bestPoint = ps[bestIndex];

            Hull hull1 = RecurseHull(p1, bestPoint, rightPoints, rightCount);
            Hull hull2 = RecurseHull(bestPoint, p2, rightPoints, rightCount);

            for (int i = 0; i < hull1.Count; ++i)
            {
                hull.Points[hull.Count++] = hull1.Points[i];
            }

            hull.Points[hull.Count++] = bestPoint;

            for (int i = 0; i < hull2.Count; ++i)
            {
                hull.Points[hull.Count++] = hull2.Points[i];
            }

            Debug.Assert(hull.Count < Core.MaxPolygonVertices);

            return hull;
        }

        public static Hull ComputeHull(Span<FVector2> points, int count)
        {
            Hull hull = new();
            hull.Count = 0;

            if (count < 3 || count > Core.MaxPolygonVertices)
            {
                return hull;
            }

            count = Math.Min(count, Core.MaxPolygonVertices);

            AABB aabb = new(new FVector2(FP.MaxValue, FP.MaxValue), new FVector2(FP.MinValue, FP.MinValue));

            Span<FVector2> ps = stackalloc FVector2[Core.MaxPolygonVertices];
            int n = 0;
            FP linearSlop = Core.LinearSlop;
            FP tolSqr = (FP)16 * linearSlop * linearSlop;
            for (int i = 0; i < count; ++i)
            {
                aabb.LowerBound = B2Math.Min(aabb.LowerBound, points[i]);
                aabb.UpperBound = B2Math.Max(aabb.UpperBound, points[i]);

                FVector2 vi = points[i];

                bool unique = true;
                for (int j = 0; j < i; ++j)
                {
                    FVector2 vj = points[j];

                    FP distSqr = B2Math.DistanceSquared(vi, vj);
                    if (distSqr < tolSqr)
                    {
                        unique = false;
                        break;
                    }
                }

                if (unique)
                {
                    ps[n++] = vi;
                }
            }

            if (n < 3)
            {
                return hull;
            }

            FVector2 c = AABB.Center(in aabb);
            int f1 = 0;
            FP dsq1 = B2Math.DistanceSquared(c, ps[f1]);
            for (int i = 1; i < n; ++i)
            {
                FP dsq = B2Math.DistanceSquared(c, ps[i]);
                if (dsq > dsq1)
                {
                    f1 = i;
                    dsq1 = dsq;
                }
            }

            FVector2 p1 = ps[f1];
            ps[f1] = ps[n - 1];
            n = n - 1;

            int f2 = 0;
            FP dsq2 = B2Math.DistanceSquared(p1, ps[f2]);
            for (int i = 1; i < n; ++i)
            {
                FP dsq = B2Math.DistanceSquared(p1, ps[i]);
                if (dsq > dsq2)
                {
                    f2 = i;
                    dsq2 = dsq;
                }
            }

            FVector2 p2 = ps[f2];
            ps[f2] = ps[n - 1];
            n = n - 1;

            Span<FVector2> rightPoints = stackalloc FVector2[Core.MaxPolygonVertices - 2];
            int rightCount = 0;

            Span<FVector2> leftPoints = stackalloc FVector2[Core.MaxPolygonVertices - 2];
            int leftCount = 0;

            FVector2 e = B2Math.Normalize(B2Math.Sub(p2, p1));

            for (int i = 0; i < n; ++i)
            {
                FP d = B2Math.Cross(B2Math.Sub(ps[i], p1), e);

                if (d >= (FP)2 * linearSlop)
                {
                    rightPoints[rightCount++] = ps[i];
                }
                else if (d <= (FP)(-2) * linearSlop)
                {
                    leftPoints[leftCount++] = ps[i];
                }
            }

            Hull hull1 = RecurseHull(p1, p2, rightPoints, rightCount);
            Hull hull2 = RecurseHull(p2, p1, leftPoints, leftCount);

            if (hull1.Count == 0 && hull2.Count == 0)
            {
                return hull;
            }

            hull.Points[hull.Count++] = p1;

            for (int i = 0; i < hull1.Count; ++i)
            {
                hull.Points[hull.Count++] = hull1.Points[i];
            }

            hull.Points[hull.Count++] = p2;

            for (int i = 0; i < hull2.Count; ++i)
            {
                hull.Points[hull.Count++] = hull2.Points[i];
            }

            Debug.Assert(hull.Count <= Core.MaxPolygonVertices);

            bool searching = true;
            while (searching && hull.Count > 2)
            {
                searching = false;

                for (int i = 0; i < hull.Count; ++i)
                {
                    int i1 = i;
                    int i2 = (i + 1) % hull.Count;
                    int i3 = (i + 2) % hull.Count;

                    FVector2 s1 = hull.Points[i1];
                    FVector2 s2 = hull.Points[i2];
                    FVector2 s3 = hull.Points[i3];

                    FVector2 r = B2Math.Normalize(B2Math.Sub(s3, s1));

                    FP distance = B2Math.Cross(B2Math.Sub(s2, s1), r);
                    if (distance <= (FP)2 * linearSlop)
                    {
                        for (int j = i2; j < hull.Count - 1; ++j)
                        {
                            hull.Points[j] = hull.Points[j + 1];
                        }

                        hull.Count -= 1;

                        searching = true;

                        break;
                    }
                }
            }

            if (hull.Count < 3)
            {
                hull.Count = 0;
            }

            return hull;
        }

        public static bool ValidateHull(Hull hull)
        {
            if (hull.Count < 3 || Core.MaxPolygonVertices < hull.Count)
            {
                return false;
            }

            for (int i = 0; i < hull.Count; ++i)
            {
                int i1 = i;
                int i2 = i < hull.Count - 1 ? i1 + 1 : 0;
                FVector2 p = hull.Points[i1];
                FVector2 e = B2Math.Normalize(B2Math.Sub(hull.Points[i2], p));

                for (int j = 0; j < hull.Count; ++j)
                {
                    if (j == i1 || j == i2)
                    {
                        continue;
                    }

                    FP distance = B2Math.Cross(B2Math.Sub(hull.Points[j], p), e);
                    if (distance >= FP.Zero)
                    {
                        return false;
                    }
                }
            }

            FP linearSlopVal = Core.LinearSlop;
            for (int i = 0; i < hull.Count; ++i)
            {
                int i1 = i;
                int i2 = (i + 1) % hull.Count;
                int i3 = (i + 2) % hull.Count;

                FVector2 p1 = hull.Points[i1];
                FVector2 p2 = hull.Points[i2];
                FVector2 p3 = hull.Points[i3];

                FVector2 e = B2Math.Normalize(B2Math.Sub(p3, p1));

                FP distance = B2Math.Cross(B2Math.Sub(p2, p1), e);
                if (distance <= linearSlopVal)
                {
                    return false;
                }
            }

            return true;
        }
    }

    public static class Geometry
    {
        public static bool IsValidRay(RayCastInput input)
        {
            var isValid = B2Math.Vec2_IsValid(input.Origin) && B2Math.Vec2_IsValid(input.Translation) && Core.IsValid(input.MaxFraction) && FP.Zero <= input.MaxFraction && input.MaxFraction < Core.Huge;
            return isValid;
        }

        public static FVector2 ComputePolygonCentroid(Span<FVector2> vertices, int count)
        {
            FVector2 center = new(FP.Zero, FP.Zero);
            FP area = FP.Zero;

            FVector2 origin = vertices[0];

            FP inv3 = FP.One / (FP)3;

            for (int i = 1; i < count - 1; ++i)
            {
                FVector2 e1 = B2Math.Sub(vertices[i], origin);
                FVector2 e2 = B2Math.Sub(vertices[i + 1], origin);
                FP a = (FP)0.5m * B2Math.Cross(e1, e2);

                center = B2Math.MulAdd(center, a * inv3, B2Math.Add(e1, e2));
                area += a;
            }

            Debug.Assert(area > FP.Epsilon);
            FP invArea = FP.One / area;
            center.X *= invArea;
            center.Y *= invArea;

            center = B2Math.Add(origin, center);

            return center;
        }

        public static Polygon MakePolygon(Hull hull, FP radius)
        {
            Debug.Assert(HullFunc.ValidateHull(hull));

            if (hull.Count < 3)
            {
                return MakeSquare((FP)0.5m);
            }

            Polygon shape = new();
            shape.Count = hull.Count;
            shape.Radius = radius;

            for (int i = 0; i < shape.Count; ++i)
            {
                shape.Vertices[i] = hull.Points[i];
            }

            for (int i = 0; i < shape.Count; ++i)
            {
                int i1 = i;
                int i2 = i + 1 < shape.Count ? i + 1 : 0;
                FVector2 edge = B2Math.Sub(shape.Vertices[i2], shape.Vertices[i1]);
                Debug.Assert(B2Math.Dot(edge, edge) > FP.Epsilon * FP.Epsilon);
                shape.Normals[i] = B2Math.Normalize(B2Math.CrossVS(edge, FP.One));
            }

            shape.Centroid = ComputePolygonCentroid(shape.Vertices.Span, shape.Count);

            return shape;
        }

        public static Polygon MakeOffsetPolygon(Hull hull, FP radius, Transform transform)
        {
            Debug.Assert(HullFunc.ValidateHull(hull));

            if (hull.Count < 3)
            {
                return MakeSquare((FP)0.5m);
            }

            Polygon shape = new();
            shape.Count = hull.Count;
            shape.Radius = radius;

            for (int i = 0; i < shape.Count; ++i)
            {
                shape.Vertices[i] = B2Math.TransformPoint(transform, hull.Points[i]);
            }

            for (int i = 0; i < shape.Count; ++i)
            {
                int i1 = i;
                int i2 = i + 1 < shape.Count ? i + 1 : 0;
                FVector2 edge = B2Math.Sub(shape.Vertices[i2], shape.Vertices[i1]);
                Debug.Assert(B2Math.Dot(edge, edge) > FP.Epsilon * FP.Epsilon);
                shape.Normals[i] = B2Math.Normalize(B2Math.CrossVS(edge, FP.One));
            }

            shape.Centroid = ComputePolygonCentroid(shape.Vertices.Span, shape.Count);

            return shape;
        }

        public static Polygon MakeSquare(FP h)
        {
            return MakeBox(h, h);
        }

        public static Polygon MakeBox(FP hx, FP hy)
        {
            Debug.Assert(Core.IsValid(hx) && hx > FP.Zero);
            Debug.Assert(Core.IsValid(hy) && hy > FP.Zero);

            Polygon shape = new();
            shape.Count = 4;
            shape.Vertices[0] = new FVector2(-hx, -hy);
            shape.Vertices[1] = new FVector2(hx, -hy);
            shape.Vertices[2] = new FVector2(hx, hy);
            shape.Vertices[3] = new FVector2(-hx, hy);
            shape.Normals[0] = new FVector2(FP.Zero, -FP.One);
            shape.Normals[1] = new FVector2(FP.One, FP.Zero);
            shape.Normals[2] = new FVector2(FP.Zero, FP.One);
            shape.Normals[3] = new FVector2(-FP.One, FP.Zero);
            shape.Radius = FP.Zero;
            shape.Centroid = FVector2.Zero;
            return shape;
        }

        public static Polygon MakeRoundedBox(FP hx, FP hy, FP radius)
        {
            Polygon shape = MakeBox(hx, hy);
            shape.Radius = radius;
            return shape;
        }

        public static Polygon MakeOffsetBox(FP hx, FP hy, FVector2 center, Rot rotation)
        {
            Transform xf;
            xf.P = center;
            xf.Q = rotation;

            Polygon shape = new();
            shape.Count = 4;
            shape.Vertices[0] = B2Math.TransformPoint(xf, new FVector2(-hx, -hy));
            shape.Vertices[1] = B2Math.TransformPoint(xf, new FVector2(hx, -hy));
            shape.Vertices[2] = B2Math.TransformPoint(xf, new FVector2(hx, hy));
            shape.Vertices[3] = B2Math.TransformPoint(xf, new FVector2(-hx, hy));
            shape.Normals[0] = B2Math.RotateVector(xf.Q, new FVector2(FP.Zero, -FP.One));
            shape.Normals[1] = B2Math.RotateVector(xf.Q, new FVector2(FP.One, FP.Zero));
            shape.Normals[2] = B2Math.RotateVector(xf.Q, new FVector2(FP.Zero, FP.One));
            shape.Normals[3] = B2Math.RotateVector(xf.Q, new FVector2(-FP.One, FP.Zero));
            shape.Radius = FP.Zero;
            shape.Centroid = center;
            return shape;
        }

        public static Polygon TransformPolygon(Transform transform, Polygon polygon)
        {
            Polygon p = polygon;

            for (int i = 0; i < p.Count; ++i)
            {
                p.Vertices[i] = B2Math.TransformPoint(transform, p.Vertices[i]);
                p.Normals[i] = B2Math.RotateVector(transform.Q, p.Normals[i]);
            }

            p.Centroid = B2Math.TransformPoint(transform, p.Centroid);

            return p;
        }

        public static MassData ComputeCircleMass(Circle shape, FP density)
        {
            FP rr = shape.Radius * shape.Radius;

            MassData massData;
            massData.Mass = density * B2Math.Pi * rr;
            massData.Center = shape.Center;

            massData.RotationalInertia = massData.Mass * ((FP)0.5m * rr + B2Math.Dot(shape.Center, shape.Center));

            return massData;
        }

        public static MassData ComputeCapsuleMass(Capsule shape, FP density)
        {
            FP radius = shape.Radius;
            FP rr = radius * radius;
            FVector2 p1 = shape.Center1;
            FVector2 p2 = shape.Center2;
            var (_, length) = B2Math.GetLengthAndNormalize(B2Math.Sub(p2, p1));
            FP ll = length * length;

            FP circleMass = density * (B2Math.Pi * radius * radius);
            FP boxMass = density * ((FP)2 * radius * length);

            MassData massData;
            massData.Mass = circleMass + boxMass;
            massData.Center.X = (FP)0.5m * (p1.X + p2.X);
            massData.Center.Y = (FP)0.5m * (p1.Y + p2.Y);

            FP lc = (FP)4 * radius / ((FP)3 * B2Math.Pi);

            FP h = (FP)0.5m * length;

            FP circleInertia = circleMass * ((FP)0.5m * rr + h * h + (FP)2 * h * lc);
            FP boxInertia = boxMass * ((FP)4 * rr + ll) / (FP)12;
            massData.RotationalInertia = circleInertia + boxInertia;

            massData.RotationalInertia += massData.Mass * B2Math.Dot(massData.Center, massData.Center);

            return massData;
        }

        public static MassData ComputePolygonMass(Polygon shape, FP density)
        {
            Debug.Assert(shape.Count > 0);

            if (shape.Count == 1)
            {
                Circle circle;
                circle.Center = shape.Vertices[0];
                circle.Radius = shape.Radius;
                return ComputeCircleMass(circle, density);
            }

            if (shape.Count == 2)
            {
                Capsule capsule = new()
                {
                    Center1 = shape.Vertices[0],
                    Center2 = shape.Vertices[1],
                    Radius = shape.Radius
                };
                return ComputeCapsuleMass(capsule, density);
            }

            Span<FVector2> vertices = stackalloc FVector2[Core.MaxPolygonVertices];
            int count = shape.Count;
            FP radius = shape.Radius;

            if (radius > FP.Zero)
            {
                FP sqrt2 = (FP)1.412m;
                for (int i = 0; i < count; ++i)
                {
                    int j = i == 0 ? count - 1 : i - 1;
                    FVector2 n1 = shape.Normals[j];
                    FVector2 n2 = shape.Normals[i];

                    FVector2 mid = B2Math.Normalize(B2Math.Add(n1, n2));
                    vertices[i] = B2Math.MulAdd(shape.Vertices[i], sqrt2 * radius, mid);
                }
            }
            else
            {
                for (int i = 0; i < count; ++i)
                {
                    vertices[i] = shape.Vertices[i];
                }
            }

            FVector2 center = new(FP.Zero, FP.Zero);
            FP area = FP.Zero;
            FP rotationalInertia = FP.Zero;

            FVector2 r = vertices[0];

            FP inv3 = FP.One / (FP)3;

            for (int i = 1; i < count - 1; ++i)
            {
                FVector2 e1 = B2Math.Sub(vertices[i], r);
                FVector2 e2 = B2Math.Sub(vertices[i + 1], r);

                FP D = B2Math.Cross(e1, e2);

                FP triangleArea = (FP)0.5m * D;
                area += triangleArea;

                center = B2Math.MulAdd(center, triangleArea * inv3, B2Math.Add(e1, e2));

                FP ex1 = e1.X, ey1 = e1.Y;
                FP ex2 = e2.X, ey2 = e2.Y;

                FP intx2 = ex1 * ex1 + ex2 * ex1 + ex2 * ex2;
                FP inty2 = ey1 * ey1 + ey2 * ey1 + ey2 * ey2;

                rotationalInertia += ((FP)0.25m * inv3 * D) * (intx2 + inty2);
            }

            MassData massData;

            massData.Mass = density * area;

            Debug.Assert(area > FP.Epsilon);
            FP invArea = FP.One / area;
            center.X *= invArea;
            center.Y *= invArea;
            massData.Center = B2Math.Add(r, center);

            massData.RotationalInertia = density * rotationalInertia;

            massData.RotationalInertia += massData.Mass * (B2Math.Dot(massData.Center, massData.Center) - B2Math.Dot(center, center));

            return massData;
        }

        public static AABB ComputeCircleAABB(Circle shape, Transform xf)
        {
            FVector2 p = B2Math.TransformPoint(xf, shape.Center);
            FP r = shape.Radius;

            AABB aabb = new(new FVector2(p.X - r, p.Y - r), new FVector2(p.X + r, p.Y + r));
            return aabb;
        }

        public static AABB ComputeCapsuleAABB(Capsule shape, Transform xf)
        {
            FVector2 v1 = B2Math.TransformPoint(xf, shape.Center1);
            FVector2 v2 = B2Math.TransformPoint(xf, shape.Center2);

            FVector2 r = new(shape.Radius, shape.Radius);
            FVector2 lower = B2Math.Sub(B2Math.Min(v1, v2), r);
            FVector2 upper = B2Math.Add(B2Math.Max(v1, v2), r);

            AABB aabb = new(lower, upper);
            return aabb;
        }

        public static AABB ComputePolygonAABB(Polygon shape, Transform xf)
        {
            Debug.Assert(shape.Count > 0);
            FVector2 lower = B2Math.TransformPoint(xf, shape.Vertices[0]);
            FVector2 upper = lower;

            for (int i = 1; i < shape.Count; ++i)
            {
                FVector2 v = B2Math.TransformPoint(xf, shape.Vertices[i]);
                lower = B2Math.Min(lower, v);
                upper = B2Math.Max(upper, v);
            }

            FVector2 r = new(shape.Radius, shape.Radius);
            lower = B2Math.Sub(lower, r);
            upper = B2Math.Add(upper, r);

            AABB aabb = new(lower, upper);
            return aabb;
        }

        public static AABB ComputeSegmentAABB(Segment shape, Transform xf)
        {
            FVector2 v1 = B2Math.TransformPoint(xf, shape.Point1);
            FVector2 v2 = B2Math.TransformPoint(xf, shape.Point2);

            FVector2 lower = B2Math.Min(v1, v2);
            FVector2 upper = B2Math.Max(v1, v2);

            AABB aabb = new(lower, upper);
            return aabb;
        }

        public static bool PointInCircle(FVector2 point, Circle shape)
        {
            FVector2 center = shape.Center;
            return B2Math.DistanceSquared(point, center) <= shape.Radius * shape.Radius;
        }

        public static bool PointInCapsule(FVector2 point, Capsule shape)
        {
            FP rr = shape.Radius * shape.Radius;
            FVector2 p1 = shape.Center1;
            FVector2 p2 = shape.Center2;

            FVector2 d = B2Math.Sub(p2, p1);
            FP dd = B2Math.Dot(d, d);
            if (dd == FP.Zero)
            {
                return B2Math.DistanceSquared(point, p1) <= rr;
            }

            FP t = B2Math.Dot(B2Math.Sub(point, p1), d) / dd;
            t = FP.Max(FP.Zero, FP.Min(FP.One, t));
            FVector2 c = B2Math.MulAdd(p1, t, d);

            return B2Math.DistanceSquared(point, c) <= rr;
        }

        public static bool PointInPolygon(FVector2 point, Polygon shape)
        {
            DistanceInput input = new();
            input.ProxyA = DistanceFunc.MakeProxy(shape.Vertices.Span, shape.Count, FP.Zero);
            input.ProxyB = DistanceFunc.MakeProxy(point, FP.Zero);
            input.TransformA = Transform.Identity;
            input.TransformB = Transform.Identity;
            input.UseRadii = false;

            DistanceCache cache = new();
            DistanceOutput output = DistanceFunc.ShapeDistance(ref cache, input, null, 0);

            return output.Distance <= shape.Radius;
        }

        public static CastOutput RayCastCircle(RayCastInput input, Circle shape)
        {
            Debug.Assert(IsValidRay(input));

            FVector2 p = shape.Center;

            CastOutput output = new();

            FVector2 s = B2Math.Sub(input.Origin, p);

            var (d, length) = B2Math.GetLengthAndNormalize(input.Translation);
            if (length == FP.Zero)
            {
                return output;
            }

            FP t = -B2Math.Dot(s, d);

            FVector2 c = B2Math.MulAdd(s, t, d);

            FP cc = B2Math.Dot(c, c);
            FP r = shape.Radius;
            FP rr = r * r;

            if (cc > rr)
            {
                return output;
            }

            FP h = FP.Sqrt(rr - cc);

            FP fraction = t - h;

            if (fraction < FP.Zero || input.MaxFraction * length < fraction)
            {
                return output;
            }

            FVector2 hitPoint = B2Math.MulAdd(s, fraction, d);

            output.Fraction = fraction / length;
            output.Normal = B2Math.Normalize(hitPoint);
            output.Point = B2Math.MulAdd(p, shape.Radius, output.Normal);
            output.Hit = true;

            return output;
        }

        public static CastOutput RayCastCapsule(RayCastInput input, Capsule shape)
        {
            Debug.Assert(IsValidRay(input));

            CastOutput output = new();

            FVector2 v1 = shape.Center1;
            FVector2 v2 = shape.Center2;

            FVector2 e = B2Math.Sub(v2, v1);

            var (a, capsuleLength) = B2Math.GetLengthAndNormalize(e);

            if (capsuleLength < FP.Epsilon)
            {
                Circle circle = new(v1, shape.Radius);
                return RayCastCircle(input, circle);
            }

            FVector2 p1 = input.Origin;
            FVector2 d = input.Translation;

            FVector2 q = B2Math.Sub(p1, v1);
            FP qa = B2Math.Dot(q, a);

            FVector2 qp = B2Math.MulAdd(q, -qa, a);

            FP radius = shape.Radius;

            if (B2Math.Dot(qp, qp) < radius * radius)
            {
                if (qa < FP.Zero)
                {
                    Circle circle = new(v1, shape.Radius);
                    return RayCastCircle(input, circle);
                }

                if (qa > FP.One)
                {
                    Circle circle = new(v2, shape.Radius);
                    return RayCastCircle(input, circle);
                }

                return output;
            }

            FVector2 n = new(a.Y, -a.X);

            var (u, rayLength) = B2Math.GetLengthAndNormalize(d);

            FP den = -a.X * u.Y + u.X * a.Y;
            if (-FP.Epsilon < den && den < FP.Epsilon)
            {
                return output;
            }

            FVector2 b1 = B2Math.MulSub(q, radius, n);
            FVector2 b2 = B2Math.MulAdd(q, radius, n);

            FP invDen = FP.One / den;

            FP s21 = (a.X * b1.Y - b1.X * a.Y) * invDen;

            FP s22 = (a.X * b2.Y - b2.X * a.Y) * invDen;

            FP s2;
            FVector2 b;
            if (s21 < s22)
            {
                s2 = s21;
                b = b1;
            }
            else
            {
                s2 = s22;
                b = b2;
                n = B2Math.Neg(n);
            }

            if (s2 < FP.Zero || input.MaxFraction * rayLength < s2)
            {
                return output;
            }

            FP s1 = (-b.X * u.Y + u.X * b.Y) * invDen;

            if (s1 < FP.Zero)
            {
                Circle circle = new(v1, shape.Radius);
                return RayCastCircle(input, circle);
            }
            else if (capsuleLength < s1)
            {
                Circle circle = new(v2, shape.Radius);
                return RayCastCircle(input, circle);
            }
            else
            {
                output.Fraction = s2 / rayLength;
                output.Point = B2Math.Add(B2Math.Lerp(v1, v2, s1 / capsuleLength), B2Math.MulSV(shape.Radius, n));
                output.Normal = n;
                output.Hit = true;
                return output;
            }
        }

        public static CastOutput RayCastSegment(RayCastInput input, Segment shape, bool oneSided)
        {
            if (oneSided)
            {
                FP offset = B2Math.Cross(B2Math.Sub(input.Origin, shape.Point1), B2Math.Sub(shape.Point2, shape.Point1));
                if (offset < FP.Zero)
                {
                    return new();
                }
            }

            FVector2 p1 = input.Origin;
            FVector2 d = input.Translation;

            FVector2 v1 = shape.Point1;
            FVector2 v2 = shape.Point2;
            FVector2 e = B2Math.Sub(v2, v1);

            CastOutput output = new();

            var (eUnit, length) = B2Math.GetLengthAndNormalize(e);
            if (length == FP.Zero)
            {
                return output;
            }

            FVector2 normal = B2Math.RightPerp(eUnit);

            FP numerator = B2Math.Dot(normal, B2Math.Sub(v1, p1));
            FP denominator = B2Math.Dot(normal, d);

            if (denominator == FP.Zero)
            {
                return output;
            }

            FP t = numerator / denominator;
            if (t < FP.Zero || input.MaxFraction < t)
            {
                return output;
            }

            FVector2 p = B2Math.MulAdd(p1, t, d);

            FP s = B2Math.Dot(B2Math.Sub(p, v1), eUnit);
            if (s < FP.Zero || length < s)
            {
                return output;
            }

            if (numerator > FP.Zero)
            {
                normal = B2Math.Neg(normal);
            }

            output.Fraction = t;
            output.Point = B2Math.MulAdd(p1, t, d);
            output.Normal = normal;
            output.Hit = true;

            return output;
        }

        public static CastOutput RayCastPolygon(RayCastInput input, Polygon shape)
        {
            Debug.Assert(IsValidRay(input));

            if (shape.Radius == FP.Zero)
            {
                FVector2 p1 = input.Origin;
                FVector2 d = input.Translation;

                FP lower = FP.Zero, upper = input.MaxFraction;

                int index = -1;

                CastOutput output = new();

                for (int i = 0; i < shape.Count; ++i)
                {
                    FP numerator = B2Math.Dot(shape.Normals[i], B2Math.Sub(shape.Vertices[i], p1));
                    FP denominator = B2Math.Dot(shape.Normals[i], d);

                    if (denominator == FP.Zero)
                    {
                        if (numerator < FP.Zero)
                        {
                            return output;
                        }
                    }
                    else
                    {
                        if (denominator < FP.Zero && numerator < lower * denominator)
                        {
                            lower = numerator / denominator;
                            index = i;
                        }
                        else if (denominator > FP.Zero && numerator < upper * denominator)
                        {
                            upper = numerator / denominator;
                        }
                    }

                    if (upper < lower)
                    {
                        return output;
                    }
                }

                Debug.Assert(FP.Zero <= lower && lower <= input.MaxFraction);

                if (index >= 0)
                {
                    output.Fraction = lower;
                    output.Normal = shape.Normals[index];
                    output.Point = B2Math.MulAdd(p1, lower, d);
                    output.Hit = true;
                }

                return output;
            }

            ShapeCastPairInput castInput;
            castInput.ProxyA = DistanceFunc.MakeProxy(shape.Vertices.Span, shape.Count, shape.Radius);
            castInput.ProxyB = DistanceFunc.MakeProxy(input.Origin, FP.Zero);
            castInput.TransformA = Transform.Identity;
            castInput.TransformB = Transform.Identity;
            castInput.TranslationB = input.Translation;
            castInput.MaxFraction = input.MaxFraction;
            return DistanceFunc.ShapeCast(castInput);
        }

        public static CastOutput ShapeCastCircle(ShapeCastInput input, Circle shape)
        {
            ShapeCastPairInput pairInput;
            pairInput.ProxyA = DistanceFunc.MakeProxy(shape.Center, shape.Radius);
            pairInput.ProxyB = DistanceFunc.MakeProxy(input.Points.Span, input.Count, input.Radius);
            pairInput.TransformA = Transform.Identity;
            pairInput.TransformB = Transform.Identity;
            pairInput.TranslationB = input.Translation;
            pairInput.MaxFraction = input.MaxFraction;

            CastOutput output = DistanceFunc.ShapeCast(pairInput);
            return output;
        }

        public static CastOutput ShapeCastCapsule(ShapeCastInput input, Capsule shape)
        {
            Span<FVector2> capPoints = stackalloc FVector2[2];
            capPoints[0] = shape.Center1;
            capPoints[1] = shape.Center2;

            ShapeCastPairInput pairInput;
            pairInput.ProxyA = DistanceFunc.MakeProxy(capPoints, 2, shape.Radius);
            pairInput.ProxyB = DistanceFunc.MakeProxy(input.Points.Span, input.Count, input.Radius);
            pairInput.TransformA = Transform.Identity;
            pairInput.TransformB = Transform.Identity;
            pairInput.TranslationB = input.Translation;
            pairInput.MaxFraction = input.MaxFraction;

            CastOutput output = DistanceFunc.ShapeCast(pairInput);
            return output;
        }

        public static CastOutput ShapeCastSegment(ShapeCastInput input, Segment shape)
        {
            Span<FVector2> segPoints = stackalloc FVector2[2];
            segPoints[0] = shape.Point1;
            segPoints[1] = shape.Point2;

            ShapeCastPairInput pairInput;
            pairInput.ProxyA = DistanceFunc.MakeProxy(segPoints, 2, FP.Zero);
            pairInput.ProxyB = DistanceFunc.MakeProxy(input.Points.Span, input.Count, input.Radius);
            pairInput.TransformA = Transform.Identity;
            pairInput.TransformB = Transform.Identity;
            pairInput.TranslationB = input.Translation;
            pairInput.MaxFraction = input.MaxFraction;

            CastOutput output = DistanceFunc.ShapeCast(pairInput);
            return output;
        }

        public static CastOutput ShapeCastPolygon(ShapeCastInput input, Polygon shape)
        {
            ShapeCastPairInput pairInput;
            pairInput.ProxyA = DistanceFunc.MakeProxy(shape.Vertices.Span, shape.Count, shape.Radius);
            pairInput.ProxyB = DistanceFunc.MakeProxy(input.Points.Span, input.Count, input.Radius);
            pairInput.TransformA = Transform.Identity;
            pairInput.TransformB = Transform.Identity;
            pairInput.TranslationB = input.Translation;
            pairInput.MaxFraction = input.MaxFraction;

            CastOutput output = DistanceFunc.ShapeCast(pairInput);
            return output;
        }
    }
}
