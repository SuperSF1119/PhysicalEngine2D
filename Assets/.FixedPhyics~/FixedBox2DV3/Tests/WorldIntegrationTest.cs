using Box2DSharp.Common;
using UnityEngine;

namespace FixedBox2DV3.Tests
{
    /// <summary>
    /// Integration test for World lifecycle: create, add bodies, step, verify events.
    /// Run via FixedPhysicsTestRunner MonoBehaviour or manually call RunAll().
    /// </summary>
    public static class WorldIntegrationTest
    {
        public static bool RunAll()
        {
            bool pass = true;
            pass &= Test_CreateDestroyWorld();
            pass &= Test_CreateDestroyBody();
            pass &= Test_StepEmpty();
            pass &= Test_StepWithBodies();
            pass &= Test_BodyMoveEvents();
            pass &= Test_Deterministic_MultiStep();
            Debug.Log(pass ? "[World Integration] ALL TESTS PASSED" : "[World Integration] SOME TESTS FAILED");
            return pass;
        }

        static bool Test_CreateDestroyWorld()
        {
            var def = WorldDef.DefaultWorldDef();
            var id = World.CreateWorld(def);
            if (id.IsNull)
            {
                Debug.LogError("[CreateDestroyWorld] CreateWorld returned null");
                return false;
            }
            if (!World.World_IsValid(id))
            {
                Debug.LogError("[CreateDestroyWorld] World not valid after creation");
                return false;
            }
            World.DestroyWorld(id);
            Debug.Log("[CreateDestroyWorld] PASS");
            return true;
        }

        static bool Test_CreateDestroyBody()
        {
            var worldDef = WorldDef.DefaultWorldDef();
            var worldId = World.CreateWorld(worldDef);

            var bodyDef = BodyDef.DefaultBodyDef();
            bodyDef.Type = BodyType.DynamicBody;
            bodyDef.Position = new FVector2(FP.Zero, (FP)10);

            var bodyId = World.CreateBody(worldId, bodyDef);
            if (bodyId.IsNull)
            {
                Debug.LogError("[CreateDestroyBody] CreateBody returned null");
                World.DestroyWorld(worldId);
                return false;
            }

            World.DestroyBody(worldId, bodyId);
            World.DestroyWorld(worldId);
            Debug.Log("[CreateDestroyBody] PASS");
            return true;
        }

        static bool Test_StepEmpty()
        {
            var def = WorldDef.DefaultWorldDef();
            var id = World.CreateWorld(def);

            World.Step(id, (FP)0.016m, 4);

            World.DestroyWorld(id);
            Debug.Log("[StepEmpty] PASS");
            return true;
        }

        static bool Test_StepWithBodies()
        {
            var worldDef = WorldDef.DefaultWorldDef();
            var worldId = World.CreateWorld(worldDef);

            var bodyDef = BodyDef.DefaultBodyDef();
            bodyDef.Type = BodyType.DynamicBody;
            bodyDef.Position = new FVector2(FP.Zero, (FP)10);
            var bodyId = World.CreateBody(worldId, bodyDef);

            for (int i = 0; i < 60; i++)
            {
                World.Step(worldId, (FP)0.016m, 4);
            }

            var events = World.GetBodyEvents(worldId);
            if (events.MoveCount <= 0)
            {
                Debug.LogError("[StepWithBodies] No body move events after 60 steps");
                World.DestroyWorld(worldId);
                return false;
            }

            World.DestroyWorld(worldId);
            Debug.Log("[StepWithBodies] PASS");
            return true;
        }

        static bool Test_BodyMoveEvents()
        {
            var worldDef = WorldDef.DefaultWorldDef();
            var worldId = World.CreateWorld(worldDef);

            var bodyDef = BodyDef.DefaultBodyDef();
            bodyDef.Type = BodyType.DynamicBody;
            bodyDef.Position = new FVector2(FP.Zero, (FP)10);
            World.CreateBody(worldId, bodyDef);

            World.Step(worldId, (FP)0.016m, 4);

            var events = World.GetBodyEvents(worldId);
            bool hasMove = false;
            for (int i = 0; i < events.MoveCount; i++)
            {
                var e = events.MoveEvents.Span[i];
                if (e.BodyId.IsNotNull)
                {
                    hasMove = true;
                    break;
                }
            }

            if (!hasMove)
            {
                Debug.LogError("[BodyMoveEvents] Expected at least one body move event");
                World.DestroyWorld(worldId);
                return false;
            }

            World.DestroyWorld(worldId);
            Debug.Log("[BodyMoveEvents] PASS");
            return true;
        }

        static bool Test_Deterministic_MultiStep()
        {
            FP finalY1, finalY2;

            {
                var worldDef = WorldDef.DefaultWorldDef();
                var worldId = World.CreateWorld(worldDef);
                var bodyDef = BodyDef.DefaultBodyDef();
                bodyDef.Type = BodyType.DynamicBody;
                bodyDef.Position = new FVector2(FP.Zero, (FP)100);
                World.CreateBody(worldId, bodyDef);

                for (int i = 0; i < 120; i++)
                    World.Step(worldId, (FP)0.016m, 4);

                var world = World.GetWorldFromId(worldId);
                var awake = world.SolverSetArray[SolverSetType.AwakeSet];
                finalY1 = awake.Sims.Count > 0 ? awake.Sims.Data[0].Center.Y : FP.Zero;
                World.DestroyWorld(worldId);
            }

            {
                var worldDef = WorldDef.DefaultWorldDef();
                var worldId = World.CreateWorld(worldDef);
                var bodyDef = BodyDef.DefaultBodyDef();
                bodyDef.Type = BodyType.DynamicBody;
                bodyDef.Position = new FVector2(FP.Zero, (FP)100);
                World.CreateBody(worldId, bodyDef);

                for (int i = 0; i < 120; i++)
                    World.Step(worldId, (FP)0.016m, 4);

                var world = World.GetWorldFromId(worldId);
                var awake = world.SolverSetArray[SolverSetType.AwakeSet];
                finalY2 = awake.Sims.Count > 0 ? awake.Sims.Data[0].Center.Y : FP.Zero;
                World.DestroyWorld(worldId);
            }

            if (finalY1.RawValue != finalY2.RawValue)
            {
                Debug.LogError($"[Deterministic MultiStep] Results differ: {finalY1.RawValue} vs {finalY2.RawValue}");
                return false;
            }

            Debug.Log($"[Deterministic MultiStep] PASS (Y={finalY1})");
            return true;
        }
    }
}
