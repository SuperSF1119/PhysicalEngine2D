using Box2DSharp.Common;
using FixedBox2DV3.Simd;
using UnityEngine;

namespace FixedBox2DV3.Tests
{
    /// <summary>
    /// Verifies that 4-wide FPW4 operations produce bit-identical results to scalar FP operations.
    /// Run via FixedPhysicsTestRunner MonoBehaviour or manually call RunAll().
    /// </summary>
    public static class FPW4DeterminismTest
    {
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
            bool pass = true;
            pass &= Test_Add();
            pass &= Test_Sub();
            pass &= Test_Mul_Basic();
            pass &= Test_Mul_Negative();
            pass &= Test_Mul_EdgeCases();
            pass &= Test_FVec2W4_Dot();
            pass &= Test_FVec2W4_CrossScalar();
            Debug.Log(pass ? "[FPW4 Determinism] ALL TESTS PASSED" : "[FPW4 Determinism] SOME TESTS FAILED");
            return pass;
        }

        static bool Test_Add()
        {
            var a = new FP[] { (FP)1.5m, (FP)(-3.25m), FP.MaxValue / 2, FP.Zero };
            var b = new FP[] { (FP)2.75m, (FP)7.125m, FP.MaxValue / 2, FP.Zero };

            var wa = new FPW4(a[0], a[1], a[2], a[3]);
            var wb = new FPW4(b[0], b[1], b[2], b[3]);
            var result = wa + wb;

            for (int i = 0; i < 4; i++)
            {
                FP expected = a[i] + b[i];
                FP actual = Lane(result, i);
                if (expected.RawValue != actual.RawValue)
                {
                    Debug.LogError($"[FPW4 Add] Lane {i}: expected {expected.RawValue}, got {actual.RawValue}");
                    return false;
                }
            }
            Debug.Log("[FPW4 Add] PASS");
            return true;
        }

        static bool Test_Sub()
        {
            var a = new FP[] { (FP)10, (FP)(-5), FP.Zero, (FP)0.001m };
            var b = new FP[] { (FP)3, (FP)(-8), FP.Zero, (FP)0.002m };

            var wa = new FPW4(a[0], a[1], a[2], a[3]);
            var wb = new FPW4(b[0], b[1], b[2], b[3]);
            var result = wa - wb;

            for (int i = 0; i < 4; i++)
            {
                FP expected = a[i] - b[i];
                FP actual = Lane(result, i);
                if (expected.RawValue != actual.RawValue)
                {
                    Debug.LogError($"[FPW4 Sub] Lane {i}: expected {expected.RawValue}, got {actual.RawValue}");
                    return false;
                }
            }
            Debug.Log("[FPW4 Sub] PASS");
            return true;
        }

        static bool Test_Mul_Basic()
        {
            var a = new FP[] { (FP)2, (FP)(-3), (FP)0.5m, (FP)100 };
            var b = new FP[] { (FP)5, (FP)4, (FP)0.25m, (FP)0.01m };

            var wa = new FPW4(a[0], a[1], a[2], a[3]);
            var wb = new FPW4(b[0], b[1], b[2], b[3]);
            var result = wa * wb;

            for (int i = 0; i < 4; i++)
            {
                FP expected = a[i] * b[i];
                FP actual = Lane(result, i);
                if (expected.RawValue != actual.RawValue)
                {
                    Debug.LogError($"[FPW4 Mul Basic] Lane {i}: expected {expected.RawValue}, got {actual.RawValue}");
                    return false;
                }
            }
            Debug.Log("[FPW4 Mul Basic] PASS");
            return true;
        }

        static bool Test_Mul_Negative()
        {
            var a = new FP[] { (FP)(-1), (FP)(-100), (FP)(-0.5m), (FP)1 };
            var b = new FP[] { (FP)(-1), (FP)100, (FP)(-0.5m), (FP)(-1) };

            var wa = new FPW4(a[0], a[1], a[2], a[3]);
            var wb = new FPW4(b[0], b[1], b[2], b[3]);
            var result = wa * wb;

            for (int i = 0; i < 4; i++)
            {
                FP expected = a[i] * b[i];
                FP actual = Lane(result, i);
                if (expected.RawValue != actual.RawValue)
                {
                    Debug.LogError($"[FPW4 Mul Neg] Lane {i}: expected {expected.RawValue}, got {actual.RawValue}");
                    return false;
                }
            }
            Debug.Log("[FPW4 Mul Negative] PASS");
            return true;
        }

        static bool Test_Mul_EdgeCases()
        {
            FP large = FP.FromRaw(int.MaxValue * (long)FP.ONE);
            var a = new FP[] { FP.Zero, FP.One, large, (FP)(-1) };
            var b = new FP[] { large, FP.Zero, FP.One, (FP)(-1) };

            var wa = new FPW4(a[0], a[1], a[2], a[3]);
            var wb = new FPW4(b[0], b[1], b[2], b[3]);
            var result = wa * wb;

            for (int i = 0; i < 4; i++)
            {
                FP expected = a[i] * b[i];
                FP actual = Lane(result, i);
                if (expected.RawValue != actual.RawValue)
                {
                    Debug.LogError($"[FPW4 Mul Edge] Lane {i}: expected {expected.RawValue}, got {actual.RawValue}");
                    return false;
                }
            }
            Debug.Log("[FPW4 Mul Edge Cases] PASS");
            return true;
        }

        static bool Test_FVec2W4_Dot()
        {
            var ax = new FP[] { (FP)1, (FP)2, (FP)(-1), FP.Zero };
            var ay = new FP[] { (FP)0, (FP)3, (FP)2, FP.Zero };
            var bx = new FP[] { (FP)1, (FP)(-1), (FP)3, FP.One };
            var by = new FP[] { (FP)1, (FP)2, (FP)4, FP.One };

            var a = new FVec2W4(
                new FPW4(ax[0], ax[1], ax[2], ax[3]),
                new FPW4(ay[0], ay[1], ay[2], ay[3]));
            var b = new FVec2W4(
                new FPW4(bx[0], bx[1], bx[2], bx[3]),
                new FPW4(by[0], by[1], by[2], by[3]));

            var dot = FVec2W4.Dot(a, b);

            for (int i = 0; i < 4; i++)
            {
                FP expected = ax[i] * bx[i] + ay[i] * by[i];
                FP actual = Lane(dot, i);
                if (expected.RawValue != actual.RawValue)
                {
                    Debug.LogError($"[FVec2W4 Dot] Lane {i}: expected {expected.RawValue}, got {actual.RawValue}");
                    return false;
                }
            }
            Debug.Log("[FVec2W4 Dot] PASS");
            return true;
        }

        static bool Test_FVec2W4_CrossScalar()
        {
            var ax = new FP[] { (FP)1, (FP)0, (FP)3, (FP)(-1) };
            var ay = new FP[] { (FP)0, (FP)1, (FP)(-2), (FP)4 };
            var bx = new FP[] { (FP)0, (FP)(-1), (FP)1, (FP)2 };
            var by = new FP[] { (FP)1, (FP)0, (FP)5, (FP)3 };

            var a = new FVec2W4(
                new FPW4(ax[0], ax[1], ax[2], ax[3]),
                new FPW4(ay[0], ay[1], ay[2], ay[3]));
            var b = new FVec2W4(
                new FPW4(bx[0], bx[1], bx[2], bx[3]),
                new FPW4(by[0], by[1], by[2], by[3]));

            var cross = FVec2W4.Cross(a, b);

            for (int i = 0; i < 4; i++)
            {
                FP expected = ax[i] * by[i] - ay[i] * bx[i];
                FP actual = Lane(cross, i);
                if (expected.RawValue != actual.RawValue)
                {
                    Debug.LogError($"[FVec2W4 Cross] Lane {i}: expected {expected.RawValue}, got {actual.RawValue}");
                    return false;
                }
            }
            Debug.Log("[FVec2W4 Cross] PASS");
            return true;
        }
    }
}
