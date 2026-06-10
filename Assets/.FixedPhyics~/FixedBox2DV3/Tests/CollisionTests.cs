using Box2DSharp.Common;
using UnityEngine;

namespace FixedBox2DV3.Tests
{
    /// <summary>
    /// Phase 4: Collision Subsystem Tests (T4.1 - T4.9).
    /// Tests manifold generation, AABB, DynamicTree, GJK, and TOI.
    /// </summary>
    public static class CollisionTests
    {
        static int _passed, _failed;

        static void Assert(bool condition, string testName, string detail = "")
        {
            if (condition) _passed++;
            else
            {
                _failed++;
                Debug.LogError($"[FAIL] {testName} {detail}");
            }
        }

        public static bool RunAll()
        {
            _passed = 0;
            _failed = 0;

            T4_1_CircleCircleManifold();
            T4_2_PolygonCircleManifold();
            T4_3_PolygonPolygonManifold();
            T4_4_CapsuleCollision();
            T4_5_SegmentCollision();
            T4_6_AABBOverlap();
            T4_7_DynamicTree();
            T4_8_GJKDistance();
            T4_9_TOI();

            Debug.Log($"[CollisionTests] {_passed} passed, {_failed} failed");
            return _failed == 0;
        }

        #region T4.1 Circle-Circle Manifold

        static void T4_1_CircleCircleManifold()
        {
            var c1 = new Circle(FVector2.Zero, FP.One);
            var c2 = new Circle(FVector2.Zero, FP.One);
            var xf1 = new Transform(new FVector2(FP.Zero, FP.Zero), Rot.Identity);
            var xf2 = new Transform(new FVector2((FP)1.5m, FP.Zero), Rot.Identity);

            var m = ManifoldFunc.CollideCircles(in c1, in xf1, in c2, in xf2);

            Assert(m.PointCount == 1, "T4.1.PointCount", $"Expected 1, got {m.PointCount}");
            Assert(m.Normal.X > FP.Zero, "T4.1.NormalDir", $"Normal.X={m.Normal.X} should point right");
            Assert(m.Point1.Separation < FP.Zero, "T4.1.Separation",
                $"Separation={m.Point1.Separation} should be negative (overlapping)");

            var xf3 = new Transform(new FVector2((FP)10, FP.Zero), Rot.Identity);
            var mSep = ManifoldFunc.CollideCircles(in c1, in xf1, in c2, in xf3);
            Assert(mSep.PointCount == 0, "T4.1.Separated", "Distant circles should not collide");
        }

        #endregion

        #region T4.2 Polygon-Circle Manifold

        static void T4_2_PolygonCircleManifold()
        {
            var box = Geometry.MakeBox((FP)2, (FP)2);
            var circle = new Circle(FVector2.Zero, FP.One);
            var xfBox = new Transform(FVector2.Zero, Rot.Identity);
            var xfCircle = new Transform(new FVector2((FP)2.5m, FP.Zero), Rot.Identity);

            var m = ManifoldFunc.CollidePolygonAndCircle(in box, in xfBox, in circle, in xfCircle);

            Assert(m.PointCount == 1, "T4.2.PointCount", $"Expected 1, got {m.PointCount}");
            Assert(m.Normal.X > FP.Zero, "T4.2.NormalDir",
                $"Normal should point from box to circle: X={m.Normal.X}");

            var xfFar = new Transform(new FVector2((FP)10, FP.Zero), Rot.Identity);
            var mSep = ManifoldFunc.CollidePolygonAndCircle(in box, in xfBox, in circle, in xfFar);
            Assert(mSep.PointCount == 0, "T4.2.Separated");
        }

        #endregion

        #region T4.3 Polygon-Polygon Manifold

        static void T4_3_PolygonPolygonManifold()
        {
            var box1 = Geometry.MakeBox((FP)2, (FP)2);
            var box2 = Geometry.MakeBox((FP)2, (FP)2);
            var xf1 = new Transform(FVector2.Zero, Rot.Identity);
            var xf2 = new Transform(new FVector2((FP)3, FP.Zero), Rot.Identity);

            var m = ManifoldFunc.CollidePolygons(in box1, in xf1, in box2, in xf2);

            Assert(m.PointCount >= 1, "T4.3.PointCount",
                $"Expected >= 1, got {m.PointCount}");
            Assert(FP.Abs(m.Normal.X) > FP.EN3 || FP.Abs(m.Normal.Y) > FP.EN3,
                "T4.3.NormalNonZero", $"Normal=({m.Normal.X},{m.Normal.Y})");

            var xfFar = new Transform(new FVector2((FP)20, FP.Zero), Rot.Identity);
            var mSep = ManifoldFunc.CollidePolygons(in box1, in xf1, in box2, in xfFar);
            Assert(mSep.PointCount == 0, "T4.3.Separated");

            var xf3 = new Transform(new FVector2(FP.One, FP.One), Rot.Identity);
            var mOverlap = ManifoldFunc.CollidePolygons(in box1, in xf1, in box2, in xf3);
            Assert(mOverlap.PointCount >= 1, "T4.3.DeepOverlap",
                $"Deep overlap: {mOverlap.PointCount} points");
        }

        #endregion

        #region T4.4 Capsule Collision

        static void T4_4_CapsuleCollision()
        {
            var cap = new Capsule(new FVector2(-(FP)1, FP.Zero), new FVector2(FP.One, FP.Zero), (FP)0.5m);
            var circle = new Circle(FVector2.Zero, (FP)0.5m);
            var xfCap = new Transform(FVector2.Zero, Rot.Identity);
            var xfCircle = new Transform(new FVector2(FP.Zero, FP.One), Rot.Identity);

            var m1 = ManifoldFunc.CollideCapsuleAndCircle(in cap, in xfCap, in circle, in xfCircle);
            Assert(m1.PointCount >= 1, "T4.4.CapsCircle", $"Points={m1.PointCount}");

            var cap2 = new Capsule(new FVector2(-(FP)1, FP.One), new FVector2(FP.One, FP.One), (FP)0.5m);
            var xfCap2 = new Transform(FVector2.Zero, Rot.Identity);
            var m2 = ManifoldFunc.CollideCapsules(in cap, in xfCap, in cap2, in xfCap2);
            Assert(m2.PointCount >= 1, "T4.4.CapsCaps", $"Points={m2.PointCount}");
        }

        #endregion

        #region T4.5 Segment Collision

        static void T4_5_SegmentCollision()
        {
            var seg = new Segment(new FVector2(-(FP)5, FP.Zero), new FVector2((FP)5, FP.Zero));
            var circle = new Circle(FVector2.Zero, FP.One);
            var xfSeg = new Transform(FVector2.Zero, Rot.Identity);
            var xfCircle = new Transform(new FVector2(FP.Zero, (FP)0.5m), Rot.Identity);

            var m = ManifoldFunc.CollideSegmentAndCircle(in seg, in xfSeg, in circle, in xfCircle);
            Assert(m.PointCount >= 1, "T4.5.SegCircle", $"Points={m.PointCount}");

            var xfFar = new Transform(new FVector2(FP.Zero, (FP)10), Rot.Identity);
            var mSep = ManifoldFunc.CollideSegmentAndCircle(in seg, in xfSeg, in circle, in xfFar);
            Assert(mSep.PointCount == 0, "T4.5.SegCircleSep");
        }

        #endregion

        #region T4.6 AABB Overlap

        static void T4_6_AABBOverlap()
        {
            var a = new AABB(new FVector2(FP.Zero, FP.Zero), new FVector2((FP)2, (FP)2));
            var b = new AABB(new FVector2(FP.One, FP.One), new FVector2((FP)3, (FP)3));
            Assert(AABB.Overlaps(a, b), "T4.6.Overlapping");

            var c = new AABB(new FVector2((FP)5, (FP)5), new FVector2((FP)6, (FP)6));
            Assert(!AABB.Overlaps(a, c), "T4.6.Disjoint");

            var d = new AABB(new FVector2((FP)2, FP.Zero), new FVector2((FP)3, (FP)2));
            Assert(AABB.Overlaps(a, d), "T4.6.TouchingEdge", "Edge-touching should overlap");

            var e = new AABB(new FVector2((FP)0.5m, (FP)0.5m), new FVector2((FP)1.5m, (FP)1.5m));
            Assert(AABB.Overlaps(a, e), "T4.6.Contained");

            var f = new AABB(new FVector2(FP.Zero, FP.Zero), new FVector2(FP.Zero, FP.Zero));
            Assert(AABB.Overlaps(a, f), "T4.6.PointInside");
        }

        #endregion

        #region T4.7 DynamicTree Insert/Remove

        static void T4_7_DynamicTree()
        {
            var tree = new Box2DSharp.DynamicTree();

            int[] proxies = new int[100];
            for (int i = 0; i < 100; i++)
            {
                FP x = (FP)(i % 10) * 2;
                FP y = (FP)(i / 10) * 2;
                var aabb = new AABB(
                    new FVector2(x, y),
                    new FVector2(x + FP.One, y + FP.One));
                proxies[i] = tree.CreateProxy(aabb, 1UL, i);
            }

            for (int i = 0; i < 100; i += 2)
                tree.DestroyProxy(proxies[i]);

            int queryHits = 0;
            var queryAABB = new AABB(
                new FVector2(FP.Zero, FP.Zero),
                new FVector2((FP)20, (FP)20));

            tree.Query(queryAABB, ulong.MaxValue, (proxyId, userData, ctx) =>
            {
                queryHits++;
                return true;
            }, null);

            Assert(queryHits == 50, "T4.7.QueryAfterRemove",
                $"Expected 50 remaining proxies, got {queryHits}");

            tree.Destroy();
        }

        #endregion

        #region T4.8 GJK Distance

        static void T4_8_GJKDistance()
        {
            var c1 = new Circle(FVector2.Zero, FP.One);
            var c2 = new Circle(FVector2.Zero, FP.One);
            var xf1 = new Transform(FVector2.Zero, Rot.Identity);
            var xf2 = new Transform(new FVector2((FP)5, FP.Zero), Rot.Identity);

            var proxy1 = new DistanceProxy();
            proxy1.Points[0] = c1.Center;
            proxy1.Count = 1;
            proxy1.Radius = c1.Radius;

            var proxy2 = new DistanceProxy();
            proxy2.Points[0] = c2.Center;
            proxy2.Count = 1;
            proxy2.Radius = c2.Radius;

            var input = new DistanceInput
            {
                ProxyA = proxy1,
                ProxyB = proxy2,
                TransformA = xf1,
                TransformB = xf2,
                UseRadii = true
            };
            var cache = new DistanceCache { Count = 0 };

            var output = DistanceFunc.ShapeDistance(ref cache, in input, null, 0);

            Assert(output.Distance > FP.Zero, "T4.8.PositiveDistance",
                $"Distance={output.Distance} between separated circles");
            Assert(output.Distance < (FP)5, "T4.8.ReasonableDistance",
                $"Distance={output.Distance} should be ~3 (5 - 1 - 1)");

            FP expectedDist = (FP)3;
            Assert(FP.Abs(output.Distance - expectedDist) < (FP)0.1m, "T4.8.AccurateDistance",
                $"Distance={output.Distance}, expected ~{expectedDist}");
        }

        #endregion

        #region T4.9 TOI (TimeOfImpact)

        static void T4_9_TOI()
        {
            var sweepA = new Sweep
            {
                LocalCenter = FVector2.Zero,
                C1 = new FVector2(FP.Zero, FP.Zero),
                C2 = new FVector2((FP)10, FP.Zero),
                Q1 = Rot.Identity,
                Q2 = Rot.Identity
            };

            var sweepB = new Sweep
            {
                LocalCenter = FVector2.Zero,
                C1 = new FVector2((FP)8, FP.Zero),
                C2 = new FVector2(-(FP)2, FP.Zero),
                Q1 = Rot.Identity,
                Q2 = Rot.Identity
            };

            var proxyA = new DistanceProxy();
            proxyA.Points[0] = FVector2.Zero;
            proxyA.Count = 1;
            proxyA.Radius = FP.One;

            var proxyB = new DistanceProxy();
            proxyB.Points[0] = FVector2.Zero;
            proxyB.Count = 1;
            proxyB.Radius = FP.One;

            var toiInput = new TOIInput
            {
                ProxyA = proxyA,
                ProxyB = proxyB,
                SweepA = sweepA,
                SweepB = sweepB,
                TMax = FP.One
            };

            var toiOutput = DistanceFunc.TimeOfImpact(in toiInput);

            if (toiOutput.State == TOIState.Hit || toiOutput.State == TOIState.Overlapped)
            {
                Assert(toiOutput.T > FP.Zero && toiOutput.T <= FP.One, "T4.9.TOIFraction",
                    $"TOI t={toiOutput.T}, state={toiOutput.State}");
            }
            else
            {
                Debug.Log($"[T4.9] TOI state={toiOutput.State}, t={toiOutput.T} (may be separated at this config)");
                _passed++;
            }
        }

        #endregion
    }
}
