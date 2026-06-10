using System.Diagnostics;
using Box2DSharp.Common;
using FixedBox2DV3.Simd;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace FixedBox2DV3.Tests
{
    /// <summary>
    /// Performance benchmarks for FPW4 SIMD vs scalar solver throughput.
    /// Call RunAll() to execute benchmarks and log results.
    /// </summary>
    public static class SolverBenchmark
    {
        const int ITERATIONS = 10000;

        public static void RunAll()
        {
            Bench_FPW4_Add();
            Bench_FPW4_Mul();
            Bench_FPW4_Dot();
            Bench_ScalarFP_Add();
            Bench_ScalarFP_Mul();
            Bench_ScalarFP_Dot();
            Bench_WorldStep();
        }

        static void Bench_FPW4_Add()
        {
            var a = new FPW4((FP)1.5m, (FP)2.5m, (FP)3.5m, (FP)4.5m);
            var b = new FPW4((FP)0.1m, (FP)0.2m, (FP)0.3m, (FP)0.4m);
            var sw = Stopwatch.StartNew();
            FPW4 r = a;
            for (int i = 0; i < ITERATIONS; i++)
                r = r + b;
            sw.Stop();
            Debug.Log($"[Bench FPW4 Add] {ITERATIONS} iters: {sw.Elapsed.TotalMilliseconds:F3}ms (lane0={FP.FromRaw(r.L0)})");
        }

        static void Bench_FPW4_Mul()
        {
            var a = new FPW4((FP)1.001m, (FP)1.002m, (FP)1.003m, (FP)1.004m);
            var b = new FPW4((FP)0.999m, (FP)0.998m, (FP)0.997m, (FP)0.996m);
            var sw = Stopwatch.StartNew();
            FPW4 r = a;
            for (int i = 0; i < ITERATIONS; i++)
                r = r * b;
            sw.Stop();
            Debug.Log($"[Bench FPW4 Mul] {ITERATIONS} iters: {sw.Elapsed.TotalMilliseconds:F3}ms (lane0={FP.FromRaw(r.L0)})");
        }

        static void Bench_FPW4_Dot()
        {
            var ax = new FPW4((FP)1, (FP)2, (FP)3, (FP)4);
            var ay = new FPW4((FP)5, (FP)6, (FP)7, (FP)8);
            var a = new FVec2W4(ax, ay);
            var b = new FVec2W4(ay, ax);
            var sw = Stopwatch.StartNew();
            FPW4 r = FPW4.Zero;
            for (int i = 0; i < ITERATIONS; i++)
                r = FVec2W4.Dot(a, b);
            sw.Stop();
            Debug.Log($"[Bench FVec2W4 Dot] {ITERATIONS} iters: {sw.Elapsed.TotalMilliseconds:F3}ms (lane0={FP.FromRaw(r.L0)})");
        }

        static void Bench_ScalarFP_Add()
        {
            FP a0 = (FP)1.5m, a1 = (FP)2.5m, a2 = (FP)3.5m, a3 = (FP)4.5m;
            FP b0 = (FP)0.1m, b1 = (FP)0.2m, b2 = (FP)0.3m, b3 = (FP)0.4m;
            var sw = Stopwatch.StartNew();
            for (int i = 0; i < ITERATIONS; i++)
            {
                a0 = a0 + b0; a1 = a1 + b1; a2 = a2 + b2; a3 = a3 + b3;
            }
            sw.Stop();
            Debug.Log($"[Bench Scalar Add x4] {ITERATIONS} iters: {sw.Elapsed.TotalMilliseconds:F3}ms (sum0={a0})");
        }

        static void Bench_ScalarFP_Mul()
        {
            FP a0 = (FP)1.001m, a1 = (FP)1.002m, a2 = (FP)1.003m, a3 = (FP)1.004m;
            FP b0 = (FP)0.999m, b1 = (FP)0.998m, b2 = (FP)0.997m, b3 = (FP)0.996m;
            var sw = Stopwatch.StartNew();
            for (int i = 0; i < ITERATIONS; i++)
            {
                a0 = a0 * b0; a1 = a1 * b1; a2 = a2 * b2; a3 = a3 * b3;
            }
            sw.Stop();
            Debug.Log($"[Bench Scalar Mul x4] {ITERATIONS} iters: {sw.Elapsed.TotalMilliseconds:F3}ms (prod0={a0})");
        }

        static void Bench_ScalarFP_Dot()
        {
            FP ax0 = (FP)1, ax1 = (FP)2, ax2 = (FP)3, ax3 = (FP)4;
            FP ay0 = (FP)5, ay1 = (FP)6, ay2 = (FP)7, ay3 = (FP)8;
            FP bx0 = (FP)5, bx1 = (FP)6, bx2 = (FP)7, bx3 = (FP)8;
            FP by0 = (FP)1, by1 = (FP)2, by2 = (FP)3, by3 = (FP)4;
            FP r0 = FP.Zero;
            var sw = Stopwatch.StartNew();
            for (int i = 0; i < ITERATIONS; i++)
            {
                r0 = ax0 * bx0 + ay0 * by0;
                FP r1 = ax1 * bx1 + ay1 * by1;
                FP r2 = ax2 * bx2 + ay2 * by2;
                FP r3 = ax3 * bx3 + ay3 * by3;
            }
            sw.Stop();
            Debug.Log($"[Bench Scalar Dot x4] {ITERATIONS} iters: {sw.Elapsed.TotalMilliseconds:F3}ms (dot0={r0})");
        }

        static void Bench_WorldStep()
        {
            var worldDef = WorldDef.DefaultWorldDef();
            var worldId = World.CreateWorld(worldDef);

            for (int b = 0; b < 100; b++)
            {
                var bodyDef = BodyDef.DefaultBodyDef();
                bodyDef.Type = BodyType.DynamicBody;
                bodyDef.Position = new FVector2((FP)(b % 10) * 2, (FP)(b / 10) * 2 + 10);
                World.CreateBody(worldId, bodyDef);
            }

            var sw = Stopwatch.StartNew();
            for (int i = 0; i < 1000; i++)
            {
                World.Step(worldId, (FP)0.016m, 4);
            }
            sw.Stop();

            Debug.Log($"[Bench WorldStep] 100 bodies x 1000 steps: {sw.Elapsed.TotalMilliseconds:F1}ms ({sw.Elapsed.TotalMilliseconds / 1000:F3}ms/step)");

            World.DestroyWorld(worldId);
        }
    }
}
