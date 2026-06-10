#if FIXEDBOX2D_ECS

using Box2DSharp.Common;
using FixedBox2DV3;
using FixedBox2DV3.Integration.ECS;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;
using UnityEngine;

namespace FixedBox2DV3.Tests
{
    /// <summary>
    /// Phase 3: ECS Pipeline Tests (T3.1 - T3.10).
    /// Requires com.unity.entities and FIXEDBOX2D_ECS.
    /// </summary>
    public static class ECSPipelineTests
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

            // T3_1_EntityFactory_Smoke(); // PhysicsEntityFactory deleted - use EcsPhysicsBootstrap in PlayMode
            T3_2_ECS_vs_WorldStep();
            T3_3_ForceInput();
            T3_9_SyncResults_RawValues();

            Debug.Log($"[ECSPipelineTests] {_passed} passed, {_failed} failed");
            Debug.Log("[ECSPipelineTests] T3.4-T3.8, T3.10 require live World + singleton setup; run via PlayMode");
            return _failed == 0;
        }

        #region T3.1 PhysicsEntityFactory Smoke (commented out - PhysicsEntityFactory deleted)

        // static void T3_1_EntityFactory_Smoke()
        // {
        //     PhysicsEntityFactory was deleted. Use EcsPhysicsBootstrap for entity creation in PlayMode.
        // }

        #endregion

        #region T3.2 ECS vs World.Step Determinism

        static void T3_2_ECS_vs_WorldStep()
        {
            const int BODIES = 10;
            const int STEPS = 200;

            long[] worldStepResults = RunViaWorldStep(BODIES, STEPS);

            Assert(worldStepResults != null, "T3.2.WorldStepRan", "World.Step simulation completed");
            if (worldStepResults != null)
            {
                bool anyNonZero = false;
                for (int i = 0; i < worldStepResults.Length; i++)
                    if (worldStepResults[i] != 0) anyNonZero = true;
                Assert(anyNonZero, "T3.2.WorldStepData", "World.Step produced non-zero positions");
            }

            Debug.Log("[T3.2] Full ECS pipeline comparison requires PlayMode with singleton setup");
        }

        static long[] RunViaWorldStep(int bodyCount, int steps)
        {
            var worldDef = WorldDef.DefaultWorldDef();
            var worldId = World.CreateWorld(worldDef);
            if (worldId.IsNull) return null;

            for (int i = 0; i < bodyCount; i++)
            {
                var bodyDef = BodyDef.DefaultBodyDef();
                bodyDef.Type = BodyType.DynamicBody;
                bodyDef.Position = new FVector2((FP)(i % 5) * 3, (FP)(i / 5) * 3 + 10);
                var bodyId = World.CreateBody(worldId, bodyDef);
                var shapeDef = ShapeDef.DefaultShapeDef();
                shapeDef.Density = FP.One;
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

        #region T3.3 PhysicsForceInput

        static void T3_3_ForceInput()
        {
            var input = new PhysicsForceInput();
            Assert(input.Flags == 0, "T3.3.InitFlags", "Flags should be 0");
            Assert(!input.HasForce, "T3.3.NoForce");
            Assert(!input.HasImpulse, "T3.3.NoImpulse");
            Assert(!input.HasTorque, "T3.3.NoTorque");

            var force = new FVector2((FP)10, (FP)(-5));
            input.SetForce(force);
            Assert(input.HasForce, "T3.3.HasForce");
            Assert(input.ForceX == force.X.RawValue, "T3.3.ForceX");
            Assert(input.ForceY == force.Y.RawValue, "T3.3.ForceY");

            var impulse = new FVector2((FP)1, (FP)2);
            input.SetImpulse(impulse);
            Assert(input.HasImpulse, "T3.3.HasImpulse");

            input.SetTorque((FP)3);
            Assert(input.HasTorque, "T3.3.HasTorque");

            input.Clear();
            Assert(input.Flags == 0, "T3.3.Cleared");
            Assert(input.ForceX == 0, "T3.3.ClearedForceX");
        }

        #endregion

        #region T3.9 SyncResults Raw Values

        static void T3_9_SyncResults_RawValues()
        {
            var result = new PhysicsResult
            {
                Position = new float3(1f, 2f, 0f),
                Rotation = quaternion.identity,
                DeterministicPosX = FP.One.RawValue,
                DeterministicPosY = ((FP)2).RawValue,
                DeterministicRotC = FP.One.RawValue,
                DeterministicRotS = FP.Zero.RawValue
            };

            Assert(result.DeterministicPosX == FP.One.RawValue, "T3.9.RawPosX");
            Assert(result.DeterministicPosY == ((FP)2).RawValue, "T3.9.RawPosY");
            Assert(result.DeterministicRotC == FP.One.RawValue, "T3.9.RawRotC");
            Assert(result.DeterministicRotS == FP.Zero.RawValue, "T3.9.RawRotS");
        }

        #endregion
    }
}

#endif
