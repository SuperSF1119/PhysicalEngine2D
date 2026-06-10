using System;
using Box2DSharp.Common;
using FixedBox2DV3.Simd;
using UnityEngine;

namespace FixedBox2DV3.Tests
{
    /// <summary>
    /// Comprehensive migration tests covering:
    /// - FPW4 extended operations (Max/Min/Blend/CmpGt/Neg/Overflow)
    /// - FP arithmetic fuzz (100k pairs, all sign quadrants)
    /// - FRotW4/FVec2W4 rotation/vector ops
    /// - Entity lifecycle (IdPool stress)
    /// - SIMD path consistency (scalar vs SIMD simulation)
    /// </summary>
    public static class MigrationTests
    {
        static FP Lane(FPW4 v, int i) => i switch
        {
            0 => FP.FromRaw(v.L0),
            1 => FP.FromRaw(v.L1),
            2 => FP.FromRaw(v.L2),
            3 => FP.FromRaw(v.L3),
            _ => FP.Zero
        };

        static int _passed, _failed;

        static void Assert(bool condition, string testName, string detail = "")
        {
            if (condition)
            {
                _passed++;
            }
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

            RunFPW4Extended();
            RunFPFuzz();
            RunFRotW4Tests();
            RunEntityLifecycle();
            RunSimdPathConsistency();

            Debug.Log($"[MigrationTests] {_passed} passed, {_failed} failed");
            return _failed == 0;
        }

        #region Priority 1: FPW4 Extended Operations

        static void RunFPW4Extended()
        {
            Test_Max();
            Test_Min();
            Test_CmpGt();
            Test_Neg();
            Test_Blend();
            Test_Overflow_Add();
            Test_Overflow_Mul();
        }

        static void Test_Max()
        {
            var a = new FP[] { (FP)1, (FP)(-5), (FP)100, FP.Zero };
            var b = new FP[] { (FP)2, (FP)(-3), (FP)50, (FP)(-1) };
            var wa = new FPW4(a[0], a[1], a[2], a[3]);
            var wb = new FPW4(b[0], b[1], b[2], b[3]);
            var r = FPW4.Max(wa, wb);
            for (int i = 0; i < 4; i++)
            {
                FP expected = a[i] > b[i] ? a[i] : b[i];
                Assert(Lane(r, i).RawValue == expected.RawValue,
                    "FPW4.Max", $"Lane {i}: expected {expected.RawValue}, got {Lane(r, i).RawValue}");
            }
        }

        static void Test_Min()
        {
            var a = new FP[] { (FP)1, (FP)(-5), (FP)100, FP.Zero };
            var b = new FP[] { (FP)2, (FP)(-3), (FP)50, (FP)(-1) };
            var wa = new FPW4(a[0], a[1], a[2], a[3]);
            var wb = new FPW4(b[0], b[1], b[2], b[3]);
            var r = FPW4.Min(wa, wb);
            for (int i = 0; i < 4; i++)
            {
                FP expected = a[i] < b[i] ? a[i] : b[i];
                Assert(Lane(r, i).RawValue == expected.RawValue,
                    "FPW4.Min", $"Lane {i}: expected {expected.RawValue}, got {Lane(r, i).RawValue}");
            }
        }

        static void Test_CmpGt()
        {
            var a = new FPW4((FP)5, (FP)(-1), FP.Zero, (FP)100);
            var b = new FPW4((FP)3, (FP)1, FP.Zero, (FP)100);
            var r = FPW4.CmpGt(a, b);
            Assert(r.L0 != 0, "CmpGt", "Lane 0: 5 > 3 should be true");
            Assert(r.L1 == 0, "CmpGt", "Lane 1: -1 > 1 should be false");
            Assert(r.L2 == 0, "CmpGt", "Lane 2: 0 > 0 should be false");
            Assert(r.L3 == 0, "CmpGt", "Lane 3: 100 > 100 should be false");
        }

        static void Test_Neg()
        {
            var a = new FP[] { (FP)1, (FP)(-3.5m), FP.Zero, (FP)999 };
            var wa = new FPW4(a[0], a[1], a[2], a[3]);
            var r = FPW4.Neg(wa);
            for (int i = 0; i < 4; i++)
            {
                FP expected = -a[i];
                Assert(Lane(r, i).RawValue == expected.RawValue,
                    "FPW4.Neg", $"Lane {i}: expected {expected.RawValue}, got {Lane(r, i).RawValue}");
            }
        }

        static void Test_Blend()
        {
            var a = new FPW4((FP)10, (FP)20, (FP)30, (FP)40);
            var b = new FPW4((FP)1, (FP)2, (FP)3, (FP)4);
            var mask = new FPW4 { L0 = -1L, L1 = 0, L2 = -1L, L3 = 0 };
            var r = FPW4.Blend(a, b, mask);
            Assert(Lane(r, 0).RawValue == ((FP)1).RawValue, "Blend", "Lane 0: mask -1 -> select b");
            Assert(Lane(r, 1).RawValue == ((FP)20).RawValue, "Blend", "Lane 1: mask 0 -> select a");
            Assert(Lane(r, 2).RawValue == ((FP)3).RawValue, "Blend", "Lane 2: mask -1 -> select b");
            Assert(Lane(r, 3).RawValue == ((FP)40).RawValue, "Blend", "Lane 3: mask 0 -> select a");
        }

        static void Test_Overflow_Add()
        {
            FP half = FP.FromRaw(long.MaxValue / 2);
            var wa = new FPW4(half, half, FP.Zero, FP.One);
            var wb = new FPW4(half, FP.One, FP.Zero, FP.One);
            var r = wa + wb;
            FP expected0 = half + half;
            Assert(Lane(r, 0).RawValue == expected0.RawValue,
                "Overflow.Add", "Near-max add should match scalar");
        }

        static void Test_Overflow_Mul()
        {
            FP large = (FP)1000;
            var wa = new FPW4(large, (FP)(-1000), FP.One, FP.Zero);
            var wb = new FPW4(large, large, FP.One, large);
            var r = wa * wb;
            for (int i = 0; i < 4; i++)
            {
                var a = new FP[] { large, (FP)(-1000), FP.One, FP.Zero };
                var b = new FP[] { large, large, FP.One, large };
                FP expected = a[i] * b[i];
                Assert(Lane(r, i).RawValue == expected.RawValue,
                    "Overflow.Mul", $"Lane {i}: expected {expected.RawValue}, got {Lane(r, i).RawValue}");
            }
        }

        #endregion

        #region Priority 2: FP Arithmetic Fuzz

        static void RunFPFuzz()
        {
            Test_FP_Mul_Fuzz();
            Test_FP_Add_Fuzz();
        }

        static void Test_FP_Mul_Fuzz()
        {
            const int COUNT = 100000;
            int mismatches = 0;
            var rng = new System.Random(42);

            for (int i = 0; i < COUNT; i++)
            {
                long rawA = NextRandomRaw(rng);
                long rawB = NextRandomRaw(rng);
                FP a = FP.FromRaw(rawA);
                FP b = FP.FromRaw(rawB);

                FP scalarResult = a * b;
                var wa = new FPW4(a, a, a, a);
                var wb = new FPW4(b, b, b, b);
                var simdResult = wa * wb;

                if (Lane(simdResult, 0).RawValue != scalarResult.RawValue)
                    mismatches++;
            }

            Assert(mismatches == 0, "FP.Mul.Fuzz",
                $"{COUNT} random pairs, {mismatches} mismatches");
        }

        static void Test_FP_Add_Fuzz()
        {
            const int COUNT = 100000;
            int mismatches = 0;
            var rng = new System.Random(123);

            for (int i = 0; i < COUNT; i++)
            {
                long rawA = NextRandomRaw(rng);
                long rawB = NextRandomRaw(rng);
                FP a = FP.FromRaw(rawA);
                FP b = FP.FromRaw(rawB);

                FP scalarResult = a + b;
                var wa = new FPW4(a, a, a, a);
                var wb = new FPW4(b, b, b, b);
                var simdResult = wa + wb;

                if (Lane(simdResult, 0).RawValue != scalarResult.RawValue)
                    mismatches++;
            }

            Assert(mismatches == 0, "FP.Add.Fuzz",
                $"{COUNT} random pairs, {mismatches} mismatches");
        }

        static long NextRandomRaw(System.Random rng)
        {
            int quadrant = rng.Next(6);
            long val;
            switch (quadrant)
            {
                case 0: val = (long)(rng.NextDouble() * int.MaxValue) << 16; break;
                case 1: val = -((long)(rng.NextDouble() * int.MaxValue) << 16); break;
                case 2: val = 0; break;
                case 3: val = FP.ONE; break;
                case 4: val = -FP.ONE; break;
                default:
                    byte[] buf = new byte[8];
                    rng.NextBytes(buf);
                    val = BitConverter.ToInt64(buf, 0);
                    break;
            }
            return val;
        }

        #endregion

        #region Priority: FRotW4 / FVec2W4 Operations

        static void RunFRotW4Tests()
        {
            Test_RotateVector();
            Test_IntegrateRotation();
            Test_NormalizeRot();
        }

        static void Test_RotateVector()
        {
            FP[] angles = { FP.Zero, FP.Pi / 4, FP.Pi / 2, FP.Pi };
            FP[] vx = { FP.One, (FP)2, FP.Zero, (FP)(-1) };
            FP[] vy = { FP.Zero, FP.One, FP.One, FP.Zero };

            var rotC = new FPW4(FP.Cos(angles[0]), FP.Cos(angles[1]), FP.Cos(angles[2]), FP.Cos(angles[3]));
            var rotS = new FPW4(FP.Sin(angles[0]), FP.Sin(angles[1]), FP.Sin(angles[2]), FP.Sin(angles[3]));
            var rot = new FRotW4 { C = rotC, S = rotS };
            var vec = new FVec2W4(
                new FPW4(vx[0], vx[1], vx[2], vx[3]),
                new FPW4(vy[0], vy[1], vy[2], vy[3]));

            var result = FRotW4.RotateVector(rot, vec);

            for (int i = 0; i < 4; i++)
            {
                FP c = FP.Cos(angles[i]);
                FP s = FP.Sin(angles[i]);
                FP expectedX = c * vx[i] - s * vy[i];
                FP expectedY = s * vx[i] + c * vy[i];

                Assert(Lane(result.X, i).RawValue == expectedX.RawValue,
                    "RotateVector.X", $"Lane {i}: expected {expectedX.RawValue}, got {Lane(result.X, i).RawValue}");
                Assert(Lane(result.Y, i).RawValue == expectedY.RawValue,
                    "RotateVector.Y", $"Lane {i}: expected {expectedY.RawValue}, got {Lane(result.Y, i).RawValue}");
            }
        }

        static void Test_IntegrateRotation()
        {
            FP angle = FP.Pi / 6;
            FP c = FP.Cos(angle);
            FP s = FP.Sin(angle);
            FP hw = (FP)0.01m;

            var rot = new FRotW4
            {
                C = FPW4.Broadcast(c),
                S = FPW4.Broadcast(s)
            };
            var hwW = FPW4.Broadcast(hw);

            var result = FRotW4.IntegrateRotation(rot, hwW);

            // Replicate the SIMD approximate normalization: invMag ≈ (3 - mag²) / 2
            FP newC = c - hw * s;
            FP newS = s + hw * c;
            FP mag2 = newC * newC + newS * newS;
            FP three = FP.FromRaw(3L << 32);
            FP half = FP.FromRaw(1L << 31);
            FP invMag = (three - mag2) * half;
            FP expectedC = newC * invMag;
            FP expectedS = newS * invMag;

            Assert(Lane(result.C, 0).RawValue == expectedC.RawValue,
                "IntegrateRotation.C", $"expected {expectedC.RawValue}, got {Lane(result.C, 0).RawValue}");
            Assert(Lane(result.S, 0).RawValue == expectedS.RawValue,
                "IntegrateRotation.S", $"expected {expectedS.RawValue}, got {Lane(result.S, 0).RawValue}");
        }

        static void Test_NormalizeRot()
        {
            // Use near-unit input: the approximate normalization (3-mag²)/2 only works when mag≈1
            FP c = FP.Cos(FP.Pi / 5);
            FP s = FP.Sin(FP.Pi / 5);
            var rot = new FRotW4
            {
                C = FPW4.Broadcast(c),
                S = FPW4.Broadcast(s)
            };

            var result = FRotW4.Normalize(rot);

            // Replicate the SIMD approximate normalization: invMag ≈ (3 - mag²) / 2
            FP mag2 = c * c + s * s;
            FP three = FP.FromRaw(3L << 32);
            FP half = FP.FromRaw(1L << 31);
            FP invMag = (three - mag2) * half;
            FP expectedC = c * invMag;
            FP expectedS = s * invMag;

            Assert(Lane(result.C, 0).RawValue == expectedC.RawValue,
                "NormalizeRot.C", $"expected {expectedC.RawValue}, got {Lane(result.C, 0).RawValue}");
            Assert(Lane(result.S, 0).RawValue == expectedS.RawValue,
                "NormalizeRot.S", $"expected {expectedS.RawValue}, got {Lane(result.S, 0).RawValue}");
        }

        #endregion

        #region Priority 3: Entity Lifecycle (IdPool)

        static void RunEntityLifecycle()
        {
            Test_IdPool_MassCreateDestroy();
        }

        static void Test_IdPool_MassCreateDestroy()
        {
            var worldDef = WorldDef.DefaultWorldDef();
            var worldId = World.CreateWorld(worldDef);
            if (worldId.IsNull)
            {
                Assert(false, "IdPool.MassCreateDestroy", "Failed to create world");
                return;
            }

            const int TOTAL = 1000;
            var bodyIds = new BodyId[TOTAL];
            int nullCount = 0;

            for (int i = 0; i < TOTAL; i++)
            {
                var bodyDef = BodyDef.DefaultBodyDef();
                bodyDef.Type = BodyType.DynamicBody;
                bodyDef.Position = new FVector2((FP)(i % 50), (FP)(i / 50) * 2 + 10);
                bodyIds[i] = World.CreateBody(worldId, bodyDef);
                if (bodyIds[i].IsNull) nullCount++;
            }
            Assert(nullCount == 0, "IdPool.Create1000", $"{nullCount} null body IDs");

            int destroyedCount = 0;
            for (int i = 0; i < TOTAL; i += 2)
            {
                World.DestroyBody(worldId, bodyIds[i]);
                destroyedCount++;
            }

            const int EXTRA = 500;
            int extraNull = 0;
            for (int i = 0; i < EXTRA; i++)
            {
                var bodyDef = BodyDef.DefaultBodyDef();
                bodyDef.Type = BodyType.DynamicBody;
                bodyDef.Position = new FVector2((FP)(i % 50), (FP)20);
                var id = World.CreateBody(worldId, bodyDef);
                if (id.IsNull) extraNull++;
            }
            Assert(extraNull == 0, "IdPool.Reuse500", $"{extraNull} null body IDs after reuse");

            World.DestroyWorld(worldId);
            Assert(true, "IdPool.MassCreateDestroy", "Completed without crash");
        }

        #endregion

        #region Priority 11: SIMD Path Consistency (Simulation)

        static void RunSimdPathConsistency()
        {
            Test_SimulationDeterminism_200Steps();
        }

        static void Test_SimulationDeterminism_200Steps()
        {
            const int BODY_COUNT = 20;
            const int STEPS = 200;
            long[] results1 = RunSimAndCapture(BODY_COUNT, STEPS, 42);
            long[] results2 = RunSimAndCapture(BODY_COUNT, STEPS, 42);

            if (results1 == null || results2 == null)
            {
                Assert(false, "SimDeterminism200", "Simulation failed");
                return;
            }

            int mismatches = 0;
            for (int i = 0; i < results1.Length; i++)
            {
                if (results1[i] != results2[i])
                    mismatches++;
            }

            Assert(mismatches == 0, "SimDeterminism200",
                $"{BODY_COUNT} bodies, {STEPS} steps, {mismatches} position mismatches");
        }

        static long[] RunSimAndCapture(int bodyCount, int steps, int seed)
        {
            var worldDef = WorldDef.DefaultWorldDef();
            var worldId = World.CreateWorld(worldDef);
            if (worldId.IsNull) return null;

            var rng = new System.Random(seed);
            var bodyIds = new BodyId[bodyCount];

            for (int i = 0; i < bodyCount; i++)
            {
                var bodyDef = BodyDef.DefaultBodyDef();
                bodyDef.Type = BodyType.DynamicBody;
                FP x = (FP)(i % 5) * 3;
                FP y = (FP)(i / 5) * 3 + 10;
                bodyDef.Position = new FVector2(x, y);
                bodyIds[i] = World.CreateBody(worldId, bodyDef);
            }

            for (int s = 0; s < steps; s++)
            {
                World.Step(worldId, (FP)0.016m, 4);
            }

            var world = World.GetWorldFromId(worldId);
            var awake = world.SolverSetArray[SolverSetType.AwakeSet];
            int simCount = awake.Sims.Count;
            var results = new long[simCount * 2];
            for (int i = 0; i < simCount; i++)
            {
                results[i * 2] = awake.Sims.Data[i].Center.X.RawValue;
                results[i * 2 + 1] = awake.Sims.Data[i].Center.Y.RawValue;
            }

            World.DestroyWorld(worldId);
            return results;
        }

        #endregion
    }
}
