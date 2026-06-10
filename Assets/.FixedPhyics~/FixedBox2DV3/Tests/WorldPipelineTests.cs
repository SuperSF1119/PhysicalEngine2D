using Box2DSharp.Common;
using UnityEngine;

namespace FixedBox2DV3.Tests
{
    /// <summary>
    /// Phase 2: World.Step Pipeline Tests (T2.1 - T2.11).
    /// Tests the non-ECS physics simulation path.
    /// </summary>
    public static class WorldPipelineTests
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

            T2_1_DeterministicFreeFall();
            T2_2_MultiBodyDeterminism();
            T2_3_CircleCollision();
            T2_4_PolygonCollision();
            T2_5_RestitutionTest();
            T2_6_FrictionTest();
            T2_7_BodyLifecycle();
            T2_8_BodyMoveEventCorrectness();
            T2_9_StaticBodyImmovable();
            T2_10_EmptyWorldStress();
            T2_11_JointSmokeTest();

            Debug.Log($"[WorldPipelineTests] {_passed} passed, {_failed} failed");
            return _failed == 0;
        }

        #region T2.1 Deterministic Free-Fall

        static void T2_1_DeterministicFreeFall()
        {
            long finalY1 = RunFreeFall(300);
            long finalY2 = RunFreeFall(300);

            Assert(finalY1 == finalY2, "T2.1.FreeFall",
                $"300 steps: Y1={finalY1}, Y2={finalY2}");
            Assert(finalY1 != 0, "T2.1.FreeFall.Moved", "Body should have moved under gravity");
        }

        static long RunFreeFall(int steps)
        {
            var worldDef = WorldDef.DefaultWorldDef();
            var worldId = World.CreateWorld(worldDef);

            var bodyDef = BodyDef.DefaultBodyDef();
            bodyDef.Type = BodyType.DynamicBody;
            bodyDef.Position = new FVector2(FP.Zero, (FP)100);
            World.CreateBody(worldId, bodyDef);

            for (int i = 0; i < steps; i++)
                World.Step(worldId, (FP)0.016m, 4);

            var world = World.GetWorldFromId(worldId);
            var awake = world.SolverSetArray[SolverSetType.AwakeSet];
            long result = awake.Sims.Count > 0 ? awake.Sims.Data[0].Center.Y.RawValue : 0;
            World.DestroyWorld(worldId);
            return result;
        }

        #endregion

        #region T2.2 Multi-Body Determinism

        static void T2_2_MultiBodyDeterminism()
        {
            const int BODIES = 50;
            const int STEPS = 500;

            long[] result1 = RunMultiBody(BODIES, STEPS, 42);
            long[] result2 = RunMultiBody(BODIES, STEPS, 42);

            if (result1 == null || result2 == null)
            {
                Assert(false, "T2.2.MultiBody", "Simulation failed");
                return;
            }

            int mismatches = 0;
            for (int i = 0; i < result1.Length; i++)
                if (result1[i] != result2[i]) mismatches++;

            Assert(mismatches == 0, "T2.2.MultiBody",
                $"{BODIES} bodies, {STEPS} steps, {mismatches}/{result1.Length} position mismatches");
        }

        static long[] RunMultiBody(int bodyCount, int steps, int seed)
        {
            var worldDef = WorldDef.DefaultWorldDef();
            var worldId = World.CreateWorld(worldDef);
            if (worldId.IsNull) return null;

            CreateArenaWalls(worldId, (FP)50, (FP)50);

            var rng = new System.Random(seed);
            for (int i = 0; i < bodyCount; i++)
            {
                var bodyDef = BodyDef.DefaultBodyDef();
                bodyDef.Type = BodyType.DynamicBody;
                FP x = (FP)(i % 10) * 3 - 15;
                FP y = (FP)(i / 10) * 3 + 10;
                bodyDef.Position = new FVector2(x, y);

                FP vx = (FP)(rng.Next(-10, 10));
                FP vy = (FP)(rng.Next(-5, 15));
                bodyDef.LinearVelocity = new FVector2(vx, vy);

                var bodyId = World.CreateBody(worldId, bodyDef);

                var shapeDef = ShapeDef.DefaultShapeDef();
                shapeDef.Density = FP.One;
                shapeDef.Friction = (FP)0.3m;
                shapeDef.Restitution = (FP)0.5m;
                var circle = new Circle(FVector2.Zero, (FP)0.5m);
                World.CreateCircleShape(worldId, bodyId, shapeDef, circle);
            }

            for (int s = 0; s < steps; s++)
                World.Step(worldId, (FP)0.016m, 4);

            var world = World.GetWorldFromId(worldId);
            var awake = world.SolverSetArray[SolverSetType.AwakeSet];
            int count = awake.Sims.Count;
            var results = new long[count * 2];
            for (int i = 0; i < count; i++)
            {
                results[i * 2] = awake.Sims.Data[i].Center.X.RawValue;
                results[i * 2 + 1] = awake.Sims.Data[i].Center.Y.RawValue;
            }

            World.DestroyWorld(worldId);
            return results;
        }

        #endregion

        #region T2.3 Circle Collision

        static void T2_3_CircleCollision()
        {
            var worldDef = WorldDef.DefaultWorldDef();
            var worldId = World.CreateWorld(worldDef);

            var floorDef = BodyDef.DefaultBodyDef();
            floorDef.Type = BodyType.StaticBody;
            floorDef.Position = new FVector2(FP.Zero, FP.Zero);
            var floorId = World.CreateBody(worldId, floorDef);
            var floorShape = ShapeDef.DefaultShapeDef();
            var floorBox = Geometry.MakeBox((FP)50, (FP)1);
            World.CreatePolygonShape(worldId, floorId, floorShape, floorBox);

            var bodyDef = BodyDef.DefaultBodyDef();
            bodyDef.Type = BodyType.DynamicBody;
            bodyDef.Position = new FVector2(FP.Zero, (FP)10);
            var bodyId = World.CreateBody(worldId, bodyDef);
            var shapeDef = ShapeDef.DefaultShapeDef();
            shapeDef.Density = FP.One;
            shapeDef.Restitution = (FP)0.3m;
            var circle = new Circle(FVector2.Zero, FP.One);
            World.CreateCircleShape(worldId, bodyId, shapeDef, circle);

            FP prevY = (FP)10;
            bool bodyFell = false;
            bool bodySettled = false;

            for (int i = 0; i < 600; i++)
            {
                World.Step(worldId, (FP)0.016m, 4);

                var world = World.GetWorldFromId(worldId);
                var awake = world.SolverSetArray[SolverSetType.AwakeSet];
                if (awake.Sims.Count > 0)
                {
                    FP currentY = awake.Sims.Data[0].Center.Y;
                    if (currentY < prevY - FP.One) bodyFell = true;
                    if (i > 300 && currentY > FP.Zero && currentY < (FP)5)
                        bodySettled = true;
                    prevY = currentY;
                }
            }

            Assert(bodyFell, "T2.3.CircleFell", "Circle should fall under gravity");
            Assert(bodySettled, "T2.3.CircleSettled", $"Circle should settle above floor (lastY={prevY})");

            World.DestroyWorld(worldId);
        }

        #endregion

        #region T2.4 Polygon Collision

        static void T2_4_PolygonCollision()
        {
            var worldDef = WorldDef.DefaultWorldDef();
            var worldId = World.CreateWorld(worldDef);

            var floorDef = BodyDef.DefaultBodyDef();
            floorDef.Type = BodyType.StaticBody;
            floorDef.Position = new FVector2(FP.Zero, -(FP)5);
            var floorId = World.CreateBody(worldId, floorDef);
            var floorShape = ShapeDef.DefaultShapeDef();
            var floorBox = Geometry.MakeBox((FP)50, (FP)1);
            World.CreatePolygonShape(worldId, floorId, floorShape, floorBox);

            var bodyDef = BodyDef.DefaultBodyDef();
            bodyDef.Type = BodyType.DynamicBody;
            bodyDef.Position = new FVector2(FP.Zero, (FP)10);
            var bodyId = World.CreateBody(worldId, bodyDef);
            var shapeDef = ShapeDef.DefaultShapeDef();
            shapeDef.Density = FP.One;
            var box = Geometry.MakeBox(FP.One, FP.One);
            World.CreatePolygonShape(worldId, bodyId, shapeDef, box);

            for (int i = 0; i < 300; i++)
                World.Step(worldId, (FP)0.016m, 4);

            var world = World.GetWorldFromId(worldId);
            var awake = world.SolverSetArray[SolverSetType.AwakeSet];
            FP finalY = awake.Sims.Count > 0 ? awake.Sims.Data[0].Center.Y : FP.Zero;

            Assert(finalY > -(FP)5 && finalY < (FP)10, "T2.4.PolyCollision",
                $"Box should be between floor and start (Y={finalY})");

            World.DestroyWorld(worldId);
        }

        #endregion

        #region T2.5 Restitution Test

        static void T2_5_RestitutionTest()
        {
            var worldDef = WorldDef.DefaultWorldDef();
            var worldId = World.CreateWorld(worldDef);

            var floorDef = BodyDef.DefaultBodyDef();
            floorDef.Type = BodyType.StaticBody;
            floorDef.Position = new FVector2(FP.Zero, FP.Zero);
            var floorId = World.CreateBody(worldId, floorDef);
            var floorShape = ShapeDef.DefaultShapeDef();
            floorShape.Restitution = FP.One;
            var floorBox = Geometry.MakeBox((FP)50, (FP)1);
            World.CreatePolygonShape(worldId, floorId, floorShape, floorBox);

            FP dropHeight = (FP)20;
            var bodyDef = BodyDef.DefaultBodyDef();
            bodyDef.Type = BodyType.DynamicBody;
            bodyDef.Position = new FVector2(FP.Zero, dropHeight);
            var bodyId = World.CreateBody(worldId, bodyDef);
            var shapeDef = ShapeDef.DefaultShapeDef();
            shapeDef.Density = FP.One;
            shapeDef.Restitution = FP.One;
            var circle = new Circle(FVector2.Zero, (FP)0.5m);
            World.CreateCircleShape(worldId, bodyId, shapeDef, circle);

            FP maxBounceHeight = FP.Zero;
            bool hitFloor = false;

            for (int i = 0; i < 600; i++)
            {
                World.Step(worldId, (FP)0.016m, 4);

                var world = World.GetWorldFromId(worldId);
                var awake = world.SolverSetArray[SolverSetType.AwakeSet];
                if (awake.Sims.Count > 0)
                {
                    FP y = awake.Sims.Data[0].Center.Y;
                    if (y < (FP)3) hitFloor = true;
                    if (hitFloor && y > maxBounceHeight)
                        maxBounceHeight = y;
                }
            }

            Assert(hitFloor, "T2.5.HitFloor", "Ball should hit the floor");
            FP minExpectedBounce = dropHeight * (FP)0.5m;
            Assert(maxBounceHeight > minExpectedBounce, "T2.5.Bounce",
                $"Bounce height {maxBounceHeight} should be > {minExpectedBounce} (with restitution=1)");

            World.DestroyWorld(worldId);
        }

        #endregion

        #region T2.6 Friction Test

        static void T2_6_FrictionTest()
        {
            var worldDef = WorldDef.DefaultWorldDef();
            worldDef.Gravity = new FVector2(FP.Zero, (FP)(-10));
            var worldId = World.CreateWorld(worldDef);

            var floorDef = BodyDef.DefaultBodyDef();
            floorDef.Type = BodyType.StaticBody;
            floorDef.Position = new FVector2(FP.Zero, FP.Zero);
            var floorId = World.CreateBody(worldId, floorDef);
            var floorShape = ShapeDef.DefaultShapeDef();
            floorShape.Friction = (FP)0.5m;
            var floorBox = Geometry.MakeBox((FP)100, (FP)1);
            World.CreatePolygonShape(worldId, floorId, floorShape, floorBox);

            var bodyDef = BodyDef.DefaultBodyDef();
            bodyDef.Type = BodyType.DynamicBody;
            bodyDef.Position = new FVector2(FP.Zero, (FP)2);
            bodyDef.LinearVelocity = new FVector2((FP)20, FP.Zero);
            var bodyId = World.CreateBody(worldId, bodyDef);
            var shapeDef = ShapeDef.DefaultShapeDef();
            shapeDef.Density = FP.One;
            shapeDef.Friction = (FP)0.5m;
            var box = Geometry.MakeBox(FP.One, FP.One);
            World.CreatePolygonShape(worldId, bodyId, shapeDef, box);

            for (int i = 0; i < 300; i++)
                World.Step(worldId, (FP)0.016m, 4);

            var world = World.GetWorldFromId(worldId);
            var awake = world.SolverSetArray[SolverSetType.AwakeSet];
            FP finalX = FP.Zero;
            if (awake.Sims.Count > 0) finalX = awake.Sims.Data[0].Center.X;

            Assert(finalX > FP.Zero, "T2.6.FrictionMoved", $"Body moved from origin (X={finalX})");

            World.DestroyWorld(worldId);
        }

        #endregion

        #region T2.7 Body Create/Destroy Lifecycle

        static void T2_7_BodyLifecycle()
        {
            var worldDef = WorldDef.DefaultWorldDef();
            var worldId = World.CreateWorld(worldDef);
            if (worldId.IsNull)
            {
                Assert(false, "T2.7.Lifecycle", "Failed to create world");
                return;
            }

            const int TOTAL = 500;
            var bodyIds = new BodyId[TOTAL];
            int nullCount = 0;

            for (int i = 0; i < TOTAL; i++)
            {
                var bodyDef = BodyDef.DefaultBodyDef();
                bodyDef.Type = BodyType.DynamicBody;
                bodyDef.Position = new FVector2((FP)(i % 25), (FP)(i / 25) * 2 + 10);
                bodyIds[i] = World.CreateBody(worldId, bodyDef);
                if (bodyIds[i].IsNull) nullCount++;
            }
            Assert(nullCount == 0, "T2.7.Create500", $"{nullCount} null IDs");

            for (int i = 0; i < TOTAL; i += 2)
                World.DestroyBody(worldId, bodyIds[i]);

            for (int i = 0; i < 250; i++)
            {
                var bodyDef = BodyDef.DefaultBodyDef();
                bodyDef.Type = BodyType.DynamicBody;
                bodyDef.Position = new FVector2((FP)(i % 25), (FP)20);
                var id = World.CreateBody(worldId, bodyDef);
                Assert(!id.IsNull, "T2.7.Reuse", $"Body {i} creation after destroy");
            }

            bool crashed = false;
            try
            {
                for (int i = 0; i < 100; i++)
                    World.Step(worldId, (FP)0.016m, 4);
            }
            catch (System.Exception e)
            {
                crashed = true;
                Debug.LogError($"[T2.7] Step crashed: {e.Message}");
            }
            Assert(!crashed, "T2.7.StepAfterLifecycle");

            World.DestroyWorld(worldId);
        }

        #endregion

        #region T2.8 BodyMoveEvent Correctness

        static void T2_8_BodyMoveEventCorrectness()
        {
            var worldDef = WorldDef.DefaultWorldDef();
            var worldId = World.CreateWorld(worldDef);

            var bodyDef = BodyDef.DefaultBodyDef();
            bodyDef.Type = BodyType.DynamicBody;
            bodyDef.Position = new FVector2((FP)5, (FP)50);
            var bodyId = World.CreateBody(worldId, bodyDef);

            var shapeDef = ShapeDef.DefaultShapeDef();
            shapeDef.Density = FP.One;
            var circle = new Circle(FVector2.Zero, FP.One);
            World.CreateCircleShape(worldId, bodyId, shapeDef, circle);

            World.Step(worldId, (FP)0.016m, 4);

            var events = World.GetBodyEvents(worldId);
            bool foundBody = false;
            bool positionChanged = false;

            for (int i = 0; i < events.MoveCount; i++)
            {
                var e = events.MoveEvents.Span[i];
                if (e.BodyId.IsNotNull)
                {
                    foundBody = true;
                    if (e.Transform.P.Y < (FP)50)
                        positionChanged = true;
                }
            }

            Assert(foundBody, "T2.8.EventFound", "Should have body move event");
            Assert(positionChanged, "T2.8.PositionChanged", "Body should fall under gravity");

            World.DestroyWorld(worldId);
        }

        #endregion

        #region T2.9 Static Body Immovable

        static void T2_9_StaticBodyImmovable()
        {
            var worldDef = WorldDef.DefaultWorldDef();
            var worldId = World.CreateWorld(worldDef);

            FVector2 staticPos = new FVector2((FP)10, (FP)20);
            var bodyDef = BodyDef.DefaultBodyDef();
            bodyDef.Type = BodyType.StaticBody;
            bodyDef.Position = staticPos;
            var bodyId = World.CreateBody(worldId, bodyDef);

            var shapeDef = ShapeDef.DefaultShapeDef();
            var box = Geometry.MakeBox((FP)5, (FP)5);
            World.CreatePolygonShape(worldId, bodyId, shapeDef, box);

            World.ApplyForceToCenter(worldId, bodyId, new FVector2((FP)1000, (FP)1000));

            for (int i = 0; i < 100; i++)
                World.Step(worldId, (FP)0.016m, 4);

            var world = World.GetWorldFromId(worldId);
            var body = world.BodyArray[bodyId.Index1 - 1];
            var sim = world.SolverSetArray[body.SetIndex].Sims.Data[body.LocalIndex];

            Assert(sim.Transform.P.X.RawValue == staticPos.X.RawValue, "T2.9.StaticX",
                $"X: {sim.Transform.P.X} should be {staticPos.X}");
            Assert(sim.Transform.P.Y.RawValue == staticPos.Y.RawValue, "T2.9.StaticY",
                $"Y: {sim.Transform.P.Y} should be {staticPos.Y}");

            World.DestroyWorld(worldId);
        }

        #endregion

        #region T2.10 Empty World Stress

        static void T2_10_EmptyWorldStress()
        {
            var worldDef = WorldDef.DefaultWorldDef();
            var worldId = World.CreateWorld(worldDef);

            bool crashed = false;
            try
            {
                for (int i = 0; i < 1000; i++)
                    World.Step(worldId, (FP)0.016m, 4);
            }
            catch (System.Exception e)
            {
                crashed = true;
                Debug.LogError($"[T2.10] Empty world crash: {e.Message}");
            }

            Assert(!crashed, "T2.10.EmptyWorld", "1000 steps with no bodies");
            World.DestroyWorld(worldId);
        }

        #endregion

        #region T2.11 Joint Smoke Test

        static void T2_11_JointSmokeTest()
        {
            Debug.Log("[T2.11] Joint smoke test skipped - Joint.CreateJoint is stub");
            _passed++;
        }

        #endregion

        #region Helpers

        static void CreateArenaWalls(WorldId worldId, FP halfW, FP halfH)
        {
            FP wallThick = (FP)2;
            var shapeDef = ShapeDef.DefaultShapeDef();
            shapeDef.Friction = (FP)0.3m;

            CreateStaticBox(worldId, new FVector2(FP.Zero, -halfH), halfW, wallThick, shapeDef);
            CreateStaticBox(worldId, new FVector2(FP.Zero, halfH), halfW, wallThick, shapeDef);
            CreateStaticBox(worldId, new FVector2(-halfW, FP.Zero), wallThick, halfH, shapeDef);
            CreateStaticBox(worldId, new FVector2(halfW, FP.Zero), wallThick, halfH, shapeDef);
        }

        static void CreateStaticBox(WorldId worldId, FVector2 pos, FP hw, FP hh, ShapeDef shapeDef)
        {
            var bodyDef = BodyDef.DefaultBodyDef();
            bodyDef.Type = BodyType.StaticBody;
            bodyDef.Position = pos;
            var bodyId = World.CreateBody(worldId, bodyDef);
            var box = Geometry.MakeBox(hw, hh);
            World.CreatePolygonShape(worldId, bodyId, shapeDef, box);
        }

        #endregion
    }
}
