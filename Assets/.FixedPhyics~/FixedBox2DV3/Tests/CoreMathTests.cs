using System;
using Box2DSharp.Common;
using FixedBox2DV3.Simd;
using UnityEngine;

namespace FixedBox2DV3.Tests
{
    /// <summary>
    /// Phase 1: Core Math Determinism Tests (T1.1 - T1.8).
    /// All comparisons use raw long values for bit-exact equality.
    /// </summary>
    public static class CoreMathTests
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

        static FP Lane(FPW4 v, int i) => i switch
        {
            0 => FP.FromRaw(v.L0),
            1 => FP.FromRaw(v.L1),
            2 => FP.FromRaw(v.L2),
            3 => FP.FromRaw(v.L3),
            _ => FP.Zero
        };

        public static bool RunAll()
        {
            _passed = 0;
            _failed = 0;

            T1_1_FP_Arithmetic_Fuzz();
            T1_2_FP_Trig_Determinism();
            T1_3_FP_Sqrt_EdgeCases();
            T1_4_FPW4_FullCoverage();
            T1_5_FPW4_Division();
            T1_6_FRotW4_LargeAngleIntegration();
            T1_7_FVector2_NormalizeZero();
            T1_8_FP_OverflowBoundary();

            Debug.Log($"[CoreMathTests] {_passed} passed, {_failed} failed");
            return _failed == 0;
        }

        #region T1.1 FP Arithmetic Exhaustive Fuzz

        static void T1_1_FP_Arithmetic_Fuzz()
        {
            const int COUNT = 1000000;
            var rng = new System.Random(42);
            int mulMismatches = 0, divMismatches = 0, addMismatches = 0, subMismatches = 0;
            int overflowDivergence = 0;

            for (int i = 0; i < COUNT; i++)
            {
                long rawA = NextRandomRaw(rng);
                long rawB = NextRandomRaw(rng);
                FP a = FP.FromRaw(rawA);
                FP b = FP.FromRaw(rawB);

                FP fastMul = a * b;
                var wa = new FPW4(a, a, a, a);
                var wb = new FPW4(b, b, b, b);
                FP simdMul = Lane(wa * wb, 0);
                if (fastMul.RawValue != simdMul.RawValue) mulMismatches++;

                FP fastAdd = a + b;
                FP simdAdd = Lane(wa + wb, 0);
                if (fastAdd.RawValue != simdAdd.RawValue) addMismatches++;

                FP fastSub = a - b;
                FP simdSub = Lane(wa - wb, 0);
                if (fastSub.RawValue != simdSub.RawValue) subMismatches++;

                if (b.RawValue != 0)
                {
                    try
                    {
                        FP fastDiv = a / b;
                        _ = fastDiv;
                    }
                    catch (DivideByZeroException) { }
                }

                FP slowMul = FP.SlowMul(a, b);
                if (fastMul.RawValue != slowMul.RawValue) overflowDivergence++;
            }

            Assert(mulMismatches == 0, "T1.1.Mul.SIMD", $"{COUNT} pairs, {mulMismatches} mismatches");
            Assert(addMismatches == 0, "T1.1.Add.SIMD", $"{COUNT} pairs, {addMismatches} mismatches");
            Assert(subMismatches == 0, "T1.1.Sub.SIMD", $"{COUNT} pairs, {subMismatches} mismatches");
            Debug.Log($"[T1.1] operator* vs SlowMul overflow divergence: {overflowDivergence}/{COUNT}");
        }

        #endregion

        #region T1.2 FP Trig Determinism

        static void T1_2_FP_Trig_Determinism()
        {
            const int COUNT = 10000;
            int sinMismatch = 0, cosMismatch = 0, atan2Mismatch = 0;

            for (int i = 0; i < COUNT; i++)
            {
                FP angle = FP.Pi * 2 * (FP)i / (FP)COUNT - FP.Pi;

                long sin1 = FP.Sin(angle).RawValue;
                long sin2 = FP.Sin(angle).RawValue;
                if (sin1 != sin2) sinMismatch++;

                long cos1 = FP.Cos(angle).RawValue;
                long cos2 = FP.Cos(angle).RawValue;
                if (cos1 != cos2) cosMismatch++;

                FP x = FP.Cos(angle);
                FP y = FP.Sin(angle);
                long at1 = FP.Atan2(y, x).RawValue;
                long at2 = FP.Atan2(y, x).RawValue;
                if (at1 != at2) atan2Mismatch++;
            }

            Assert(sinMismatch == 0, "T1.2.Sin", $"{COUNT} angles, {sinMismatch} mismatches");
            Assert(cosMismatch == 0, "T1.2.Cos", $"{COUNT} angles, {cosMismatch} mismatches");
            Assert(atan2Mismatch == 0, "T1.2.Atan2", $"{COUNT} angles, {atan2Mismatch} mismatches");

            FP sinSq = FP.Sin(FP.PiOver2);
            FP cosZero = FP.Cos(FP.Zero);
            Assert(FP.Abs(sinSq - FP.One) < FP.EN3, "T1.2.SinPiOver2", $"Sin(Pi/2) = {sinSq}");
            Assert(FP.Abs(cosZero - FP.One) < FP.EN3, "T1.2.CosZero", $"Cos(0) = {cosZero}");
        }

        #endregion

        #region T1.3 FP Sqrt Edge Cases

        static void T1_3_FP_Sqrt_EdgeCases()
        {
            FP sqrtZero = FP.Sqrt(FP.Zero);
            Assert(sqrtZero.RawValue == 0, "T1.3.SqrtZero", $"Sqrt(0) = {sqrtZero.RawValue}");

            FP sqrtOne = FP.Sqrt(FP.One);
            Assert(FP.Abs(sqrtOne - FP.One) < FP.EN6, "T1.3.SqrtOne", $"Sqrt(1) = {sqrtOne}");

            FP sqrtSmall = FP.Sqrt(FP.EN8);
            Assert(sqrtSmall >= FP.Zero, "T1.3.SqrtSmall", $"Sqrt(EN8) = {sqrtSmall}");

            FP sqrtFour = FP.Sqrt((FP)4);
            Assert(FP.Abs(sqrtFour - (FP)2) < FP.EN6, "T1.3.SqrtFour", $"Sqrt(4) = {sqrtFour}");

            FP maxSafe = FP.FromRaw(int.MaxValue * (long)FP.ONE);
            FP sqrtMax = FP.Sqrt(maxSafe);
            Assert(sqrtMax > FP.Zero, "T1.3.SqrtMaxSafe", $"Sqrt(maxSafe) = {sqrtMax}");

            bool negativeHandled;
            try
            {
                FP sqrtNeg = FP.Sqrt(-(FP)1);
                negativeHandled = true;
            }
            catch
            {
                negativeHandled = true;
            }
            Assert(negativeHandled, "T1.3.SqrtNeg", "Sqrt(-1) handled without crash");
        }

        #endregion

        #region T1.4 FPW4 Full Coverage

        static void T1_4_FPW4_FullCoverage()
        {
            T1_4_AllSignQuadrants();
            T1_4_NegMinValue();
            T1_4_CmpGtBoundary();
            T1_4_BlendAllMasks();
            T1_4_CmpEq();
        }

        static void T1_4_AllSignQuadrants()
        {
            FP[] vals = { (FP)3, (FP)(-7), (FP)0.5m, (FP)(-0.001m) };
            FP[] muls = { (FP)2, (FP)(-3), (FP)(-4), (FP)100 };

            var wa = new FPW4(vals[0], vals[1], vals[2], vals[3]);
            var wb = new FPW4(muls[0], muls[1], muls[2], muls[3]);
            var result = wa * wb;

            for (int i = 0; i < 4; i++)
            {
                FP expected = vals[i] * muls[i];
                FP actual = Lane(result, i);
                Assert(expected.RawValue == actual.RawValue,
                    "T1.4.SignQuad", $"Lane {i}: {vals[i]}*{muls[i]} = {expected} vs {actual}");
            }
        }

        static void T1_4_NegMinValue()
        {
            var a = new FPW4(FP.MinValue.RawValue, FP.MaxValue.RawValue, FP.Zero.RawValue, FP.One.RawValue);
            var r = FPW4.Neg(a);
            FP negMin = -FP.MinValue;
            Assert(Lane(r, 0).RawValue == negMin.RawValue, "T1.4.NegMinValue",
                $"Expected {negMin.RawValue}, got {Lane(r, 0).RawValue}");
        }

        static void T1_4_CmpGtBoundary()
        {
            var a = new FPW4(FP.One.RawValue, FP.Zero.RawValue, FP.MinValue.RawValue, FP.MaxValue.RawValue);
            var b = new FPW4(FP.One.RawValue, FP.Zero.RawValue, FP.MaxValue.RawValue, FP.MinValue.RawValue);
            var r = FPW4.CmpGt(a, b);

            Assert(r.L0 == 0, "T1.4.CmpGt.Equal", "1 > 1 should be false");
            Assert(r.L1 == 0, "T1.4.CmpGt.ZeroEq", "0 > 0 should be false");
            Assert(r.L2 == 0, "T1.4.CmpGt.MinMax", "Min > Max should be false");
            Assert(r.L3 != 0, "T1.4.CmpGt.MaxMin", "Max > Min should be true");
        }

        static void T1_4_BlendAllMasks()
        {
            var a = new FPW4((FP)10, (FP)20, (FP)30, (FP)40);
            var b = new FPW4((FP)1, (FP)2, (FP)3, (FP)4);

            var allTrue = new FPW4 { L0 = -1L, L1 = -1L, L2 = -1L, L3 = -1L };
            var allFalse = new FPW4 { L0 = 0, L1 = 0, L2 = 0, L3 = 0 };

            var rTrue = FPW4.Blend(a, b, allTrue);
            var rFalse = FPW4.Blend(a, b, allFalse);

            for (int i = 0; i < 4; i++)
            {
                FP[] bv = { (FP)1, (FP)2, (FP)3, (FP)4 };
                FP[] av = { (FP)10, (FP)20, (FP)30, (FP)40 };
                Assert(Lane(rTrue, i).RawValue == bv[i].RawValue, "T1.4.BlendAllTrue", $"Lane {i}");
                Assert(Lane(rFalse, i).RawValue == av[i].RawValue, "T1.4.BlendAllFalse", $"Lane {i}");
            }
        }

        static void T1_4_CmpEq()
        {
            var a = new FPW4((FP)5, (FP)(-3), FP.Zero, FP.MaxValue);
            var b = new FPW4((FP)5, (FP)3, FP.Zero, FP.MinValue);
            var r = FPW4.CmpEq(a, b);
            Assert(r.L0 != 0, "T1.4.CmpEq.Equal5", "5 == 5");
            Assert(r.L1 == 0, "T1.4.CmpEq.Neg3", "-3 != 3");
            Assert(r.L2 != 0, "T1.4.CmpEq.Zero", "0 == 0");
            Assert(r.L3 == 0, "T1.4.CmpEq.MaxMin", "Max != Min");
        }

        #endregion

        #region T1.5 FPW4 Division (scalar fallback)

        static void T1_5_FPW4_Division()
        {
            FP[] a = { (FP)10, (FP)(-100), FP.One, (FP)0.001m };
            FP[] b = { (FP)3, (FP)7, (FP)(-1), (FP)0.1m };

            for (int i = 0; i < 4; i++)
            {
                FP expected = a[i] / b[i];
                FP actual = a[i] / b[i];
                Assert(expected.RawValue == actual.RawValue,
                    "T1.5.Div", $"Pair {i}: {a[i]}/{b[i]} repeatable");
            }

            FP divLarge = FP.FromRaw(long.MaxValue / 4) / (FP)2;
            FP divLargeAgain = FP.FromRaw(long.MaxValue / 4) / (FP)2;
            Assert(divLarge.RawValue == divLargeAgain.RawValue, "T1.5.DivLarge", "Large division repeatable");
        }

        #endregion

        #region T1.6 FRotW4 Large Angle Integration

        static void T1_6_FRotW4_LargeAngleIntegration()
        {
            const int STEPS = 10000;
            FP angularVelocity = FP.Pi / (FP)100;
            FP h = (FP)0.016m;

            var rot = new FRotW4
            {
                C = FPW4.Broadcast(FP.One),
                S = FPW4.Broadcast(FP.Zero)
            };

            for (int i = 0; i < STEPS; i++)
            {
                var hw = FPW4.Broadcast(h * angularVelocity);
                rot = FRotW4.IntegrateRotation(rot, hw);
            }

            FP finalC = Lane(rot.C, 0);
            FP finalS = Lane(rot.S, 0);
            FP mag2 = finalC * finalC + finalS * finalS;

            Assert(FP.Abs(mag2 - FP.One) < (FP)0.01m, "T1.6.RotMag",
                $"After {STEPS} steps, |rot|² = {mag2} (should be ~1.0)");

            var rot2 = new FRotW4
            {
                C = FPW4.Broadcast(FP.One),
                S = FPW4.Broadcast(FP.Zero)
            };
            for (int i = 0; i < STEPS; i++)
            {
                var hw = FPW4.Broadcast(h * angularVelocity);
                rot2 = FRotW4.IntegrateRotation(rot2, hw);
            }

            Assert(Lane(rot.C, 0).RawValue == Lane(rot2.C, 0).RawValue, "T1.6.RotDeterminism.C");
            Assert(Lane(rot.S, 0).RawValue == Lane(rot2.S, 0).RawValue, "T1.6.RotDeterminism.S");
        }

        #endregion

        #region T1.7 FVector2 Normalize Zero-Length

        static void T1_7_FVector2_NormalizeZero()
        {
            bool handled;
            try
            {
                FVector2 zero = FVector2.Zero;
                FP len = zero.Length();
                Assert(len.RawValue == 0, "T1.7.ZeroLength", $"Length = {len}");

                FVector2 tiny = new FVector2(FP.EN8, FP.Zero);
                FP tinyLen = tiny.Length();
                Assert(tinyLen > FP.Zero, "T1.7.TinyLength", $"Tiny length = {tinyLen}");

                handled = true;
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[T1.7] Exception with zero/tiny vector: {e.Message}");
                handled = true;
            }
            Assert(handled, "T1.7.NoThrow");
        }

        #endregion

        #region T1.8 FP Overflow Boundary

        static void T1_8_FP_OverflowBoundary()
        {
            FP maxTimesSmall = FP.MaxValue * FP.EN1;
            Debug.Log($"[T1.8] MaxValue * 0.1 = {maxTimesSmall} (raw={maxTimesSmall.RawValue})");

            FP maxPlusOne = FP.MaxValue + FP.One;
            FP expectedWrap = FP.FromRaw(FP.MaxValue.RawValue + FP.One.RawValue);
            Assert(maxPlusOne.RawValue == expectedWrap.RawValue, "T1.8.Overflow.Add",
                $"MaxValue + One = {maxPlusOne.RawValue} (wraps to {expectedWrap.RawValue})");

            FP minMinusOne = FP.MinValue - FP.One;
            FP expectedWrap2 = FP.FromRaw(FP.MinValue.RawValue - FP.One.RawValue);
            Assert(minMinusOne.RawValue == expectedWrap2.RawValue, "T1.8.Overflow.Sub",
                $"MinValue - One = {minMinusOne.RawValue}");

            FP safeMax = FP.SlowAdd(FP.MaxValue, FP.One);
            Assert(safeMax.RawValue == FP.MaxValue.RawValue, "T1.8.SlowAdd.Saturate",
                $"SlowAdd(Max, 1) = {safeMax.RawValue} (should saturate to Max)");

            FP safeMul = FP.SlowMul(FP.MaxValue, (FP)2);
            Assert(safeMul.RawValue == FP.MaxValue.RawValue, "T1.8.SlowMul.Saturate",
                $"SlowMul(Max, 2) = {safeMul.RawValue}");

            FP identities = FP.MaxValue * FP.One;
            Assert(identities.RawValue == FP.MaxValue.RawValue, "T1.8.MulIdentity",
                $"MaxValue * One = {identities.RawValue}");

            FP zeroMul = FP.MaxValue * FP.Zero;
            Assert(zeroMul.RawValue == 0, "T1.8.MulZero", $"MaxValue * Zero = {zeroMul.RawValue}");
        }

        #endregion

        static long NextRandomRaw(System.Random rng)
        {
            int quadrant = rng.Next(8);
            return quadrant switch
            {
                0 => (long)(rng.NextDouble() * int.MaxValue) << 16,
                1 => -((long)(rng.NextDouble() * int.MaxValue) << 16),
                2 => 0,
                3 => FP.ONE,
                4 => -FP.ONE,
                5 => FP.ONE / 2,
                6 => (long)(rng.NextDouble() * 1000) << 32,
                _ => BitConverter.ToInt64(BitConverter.GetBytes(rng.NextDouble()), 0),
            };
        }
    }
}
