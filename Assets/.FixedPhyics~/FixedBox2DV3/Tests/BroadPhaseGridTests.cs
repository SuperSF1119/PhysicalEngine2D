using System;
using Box2DSharp.Common;
using FixedBox2DV3.Integration.ECS;
using Unity.Collections;
using UnityEngine;

namespace FixedBox2DV3.Tests
{
    /// <summary>
    /// Broadphase regression tests for Temporal Morton Grid + MicroBVH path.
    /// </summary>
    public static class BroadPhaseGridTests
    {
        static int _passed;
        static int _failed;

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

            T6_1_GridDeterministicPairOutput();
            T6_2_GridLegacyPairParity();
            T6_3_ConfigDefaults();

            Debug.Log($"[BroadPhaseGridTests] {_passed} passed, {_failed} failed");
            return _failed == 0;
        }

        static void T6_1_GridDeterministicPairOutput()
        {
            var a = RunScenario(useLegacy: false);
            var b = RunScenario(useLegacy: false);
            Assert(KeysEqual(a, b), "T6.1.DeterministicPairOutput", $"A={a.Length}, B={b.Length}");
        }

        static void T6_2_GridLegacyPairParity()
        {
            var grid = RunScenario(useLegacy: false);
            var legacy = RunScenario(useLegacy: true);
            Assert(KeysEqual(grid, legacy), "T6.2.GridLegacyParity", $"Grid={grid.Length}, Legacy={legacy.Length}");
        }

        static void T6_3_ConfigDefaults()
        {
            var cfg = WorldConfigSingleton.FromWorld(new World());
            Assert(cfg.EnableTemporalGridBroadPhase != 0, "T6.3.ToggleDefaultOn");
            Assert(cfg.BroadPhaseCellSize > FP.Zero, "T6.3.CellSizePositive");
            Assert(cfg.BroadPhaseMaxCellsPerShape > 0, "T6.3.MaxCellsPositive");
            Assert(cfg.BroadPhaseSparsePairwiseThreshold > 1, "T6.3.SparseThreshold");
            Assert(cfg.BroadPhaseMicroLeafSize >= 2 && cfg.BroadPhaseMicroLeafSize <= 8, "T6.3.LeafSizeRange");
        }

        static long[] RunScenario(bool useLegacy)
        {
            var bp = new NativeBroadPhase(64, Allocator.Temp);
            var pairs = new NativeList<ShapePair>(32, Allocator.Temp);

            try
            {
                int p0 = bp.CreateProxy(BodyType.DynamicBody, MakeAabb(0, 0, 1, 1), ulong.MaxValue, 0);
                int p1 = bp.CreateProxy(BodyType.DynamicBody, MakeAabb(0.5m, 0.5m, 1.5m, 1.5m), ulong.MaxValue, 1);
                int p2 = bp.CreateProxy(BodyType.DynamicBody, MakeAabb(4, 4, 5, 5), ulong.MaxValue, 2);
                int p3 = bp.CreateProxy(BodyType.KinematicBody, MakeAabb(0.8m, 0.8m, 1.8m, 1.8m), ulong.MaxValue, 3);
                int p4 = bp.CreateProxy(BodyType.StaticBody, MakeAabb(-0.2m, -0.2m, 0.2m, 0.2m), ulong.MaxValue, 4);

                // Force temporal updates and static-vs-dynamic checks.
                bp.MoveProxy(p0, MakeAabb(0.1m, 0.1m, 1.1m, 1.1m));
                bp.MoveProxy(p1, MakeAabb(0.45m, 0.45m, 1.45m, 1.45m));
                bp.MoveProxy(p2, MakeAabb(1.2m, 1.2m, 2.2m, 2.2m));
                bp.MoveProxy(p3, MakeAabb(0.7m, 0.7m, 1.7m, 1.7m));
                bp.MoveProxy(p4, MakeAabb(-0.1m, -0.1m, 0.3m, 0.3m)); // static moved (rare path)

                if (useLegacy) bp.FindNewPairsLegacy(ref pairs);
                else bp.FindNewPairs(ref pairs);

                return ExtractSortedKeys(in pairs);
            }
            finally
            {
                if (pairs.IsCreated) pairs.Dispose();
                bp.Dispose();
            }
        }

        static AABB MakeAabb(decimal lx, decimal ly, decimal ux, decimal uy)
        {
            return new AABB(new FVector2((FP)lx, (FP)ly), new FVector2((FP)ux, (FP)uy));
        }

        static long[] ExtractSortedKeys(in NativeList<ShapePair> pairs)
        {
            var keys = new long[pairs.Length];
            for (int i = 0; i < pairs.Length; i++)
                keys[i] = pairs[i].Key;
            Array.Sort(keys);
            return keys;
        }

        static bool KeysEqual(long[] a, long[] b)
        {
            if (a.Length != b.Length)
                return false;
            for (int i = 0; i < a.Length; i++)
            {
                if (a[i] != b[i])
                    return false;
            }
            return true;
        }
    }
}
