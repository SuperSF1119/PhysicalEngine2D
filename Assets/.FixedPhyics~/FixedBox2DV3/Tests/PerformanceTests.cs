using System.Diagnostics;
using Box2DSharp.Common;
using FixedBox2DV3.Simd;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace FixedBox2DV3.Tests
{
    /// <summary>
    /// Phase 5: Performance and Stress Tests (T5.1 - T5.6).
    /// These tests measure timing and stability; they log results rather than assert hard thresholds.
    /// </summary>
    public static class PerformanceTests
    {
        public static void RunAll()
        {
            T5_1_Stress1000();
            T5_2_Stress5000();
            T5_3_SolverBenchmark();
            T5_4_SIMDvScalar();
            T5_5_MemoryStability();
            T5_6_LongRunning();
        }

        #region T5.1 1000-Body Stress

        static void T5_1_Stress1000()
        {
            RunStressTest(1000, 300, "T5.1");
        }

        #endregion

        #region T5.2 5000-Body Benchmark

        static void T5_2_Stress5000()
        {
            RunStressTest(5000, 100, "T5.2");
        }

        #endregion

        static void RunStressTest(int bodyCount, int stepCount, string prefix)
        {
            var worldDef = WorldDef.DefaultWorldDef();
            var worldId = World.CreateWorld(worldDef);
            if (worldId.IsNull)
            {
                Debug.LogError($"[{prefix}] Failed to create world");
                return;
            }

            var floorDef = BodyDef.DefaultBodyDef();
            floorDef.Type = BodyType.StaticBody;
            floorDef.Position = new FVector2(FP.Zero, -(FP)10);
            var floorId = World.CreateBody(worldId, floorDef);
            var floorShape = ShapeDef.DefaultShapeDef();
            floorShape.Friction = (FP)0.3m;
            var floorBox = Geometry.MakeBox((FP)200, (FP)2);
            World.CreatePolygonShape(worldId, floorId, floorShape, floorBox);

            CreateStaticBox(worldId, new FVector2(-(FP)100, (FP)50), (FP)2, (FP)60);
            CreateStaticBox(worldId, new FVector2((FP)100, (FP)50), (FP)2, (FP)60);

            for (int i = 0; i < bodyCount; i++)
            {
                var bodyDef = BodyDef.DefaultBodyDef();
                bodyDef.Type = BodyType.DynamicBody;
                int col = i % 50;
                int row = i / 50;
                FP x = (FP)(col - 25) * 2;
                FP y = (FP)(row * 3 + 10);
                bodyDef.Position = new FVector2(x, y);

                var bodyId = World.CreateBody(worldId, bodyDef);
                var shapeDef = ShapeDef.DefaultShapeDef();
                shapeDef.Density = FP.One;
                shapeDef.Friction = (FP)0.3m;
                shapeDef.Restitution = (FP)0.2m;
                var circle = new Circle(FVector2.Zero, (FP)0.5m);
                World.CreateCircleShape(worldId, bodyId, shapeDef, circle);
            }

            var sw = Stopwatch.StartNew();
            double maxStepMs = 0;
            double totalMs = 0;

            for (int s = 0; s < stepCount; s++)
            {
                var stepSw = Stopwatch.StartNew();
                World.Step(worldId, (FP)0.016m, 4);
                stepSw.Stop();
                double stepMs = stepSw.Elapsed.TotalMilliseconds;
                totalMs += stepMs;
                if (stepMs > maxStepMs) maxStepMs = stepMs;
            }
            sw.Stop();

            double avgMs = totalMs / stepCount;
            Debug.Log($"[{prefix}] {bodyCount} bodies x {stepCount} steps: total={sw.Elapsed.TotalMilliseconds:F1}ms, avg={avgMs:F3}ms/step, peak={maxStepMs:F3}ms/step");

            if (avgMs > 16.0)
                Debug.LogWarning($"[{prefix}] Average step time {avgMs:F3}ms exceeds 16ms target");

            World.DestroyWorld(worldId);
        }

        static void CreateStaticBox(WorldId worldId, FVector2 pos, FP hw, FP hh)
        {
            var bodyDef = BodyDef.DefaultBodyDef();
            bodyDef.Type = BodyType.StaticBody;
            bodyDef.Position = pos;
            var bodyId = World.CreateBody(worldId, bodyDef);
            var shapeDef = ShapeDef.DefaultShapeDef();
            var box = Geometry.MakeBox(hw, hh);
            World.CreatePolygonShape(worldId, bodyId, shapeDef, box);
        }

        #region T5.3 Solver Benchmark

        static void T5_3_SolverBenchmark()
        {
            const int ITERS = 100000;

            var a = new FPW4((FP)1.001m, (FP)1.002m, (FP)1.003m, (FP)1.004m);
            var b = new FPW4((FP)0.999m, (FP)0.998m, (FP)0.997m, (FP)0.996m);

            var sw = Stopwatch.StartNew();
            FPW4 r = a;
            for (int i = 0; i < ITERS; i++)
                r = r * b;
            sw.Stop();
            Debug.Log($"[T5.3] FPW4 Mul {ITERS}: {sw.Elapsed.TotalMilliseconds:F3}ms (lane0={FP.FromRaw(r.L0)})");

            var ax = new FPW4((FP)1, (FP)2, (FP)3, (FP)4);
            var ay = new FPW4((FP)5, (FP)6, (FP)7, (FP)8);
            var va = new FVec2W4(ax, ay);
            var vb = new FVec2W4(ay, ax);

            sw.Restart();
            FPW4 dot = FPW4.Zero;
            for (int i = 0; i < ITERS; i++)
                dot = FVec2W4.Dot(va, vb);
            sw.Stop();
            Debug.Log($"[T5.3] FVec2W4 Dot {ITERS}: {sw.Elapsed.TotalMilliseconds:F3}ms");
        }

        #endregion

        #region T5.4 SIMD vs Scalar Benchmark

        static void T5_4_SIMDvScalar()
        {
            const int ITERS = 100000;

            var wa = new FPW4((FP)1.5m, (FP)2.5m, (FP)3.5m, (FP)4.5m);
            var wb = new FPW4((FP)0.1m, (FP)0.2m, (FP)0.3m, (FP)0.4m);

            var swSimd = Stopwatch.StartNew();
            FPW4 wr = wa;
            for (int i = 0; i < ITERS; i++)
                wr = wr + wb;
            swSimd.Stop();

            FP a0 = (FP)1.5m, a1 = (FP)2.5m, a2 = (FP)3.5m, a3 = (FP)4.5m;
            FP b0 = (FP)0.1m, b1 = (FP)0.2m, b2 = (FP)0.3m, b3 = (FP)0.4m;

            var swScalar = Stopwatch.StartNew();
            for (int i = 0; i < ITERS; i++)
            {
                a0 = a0 + b0; a1 = a1 + b1; a2 = a2 + b2; a3 = a3 + b3;
            }
            swScalar.Stop();

            double simdMs = swSimd.Elapsed.TotalMilliseconds;
            double scalarMs = swScalar.Elapsed.TotalMilliseconds;
            double speedup = scalarMs > 0 ? scalarMs / simdMs : 0;

            Debug.Log($"[T5.4] Add {ITERS}: SIMD={simdMs:F3}ms, Scalar={scalarMs:F3}ms, Speedup={speedup:F2}x");

            var waM = new FPW4((FP)1.001m, (FP)1.002m, (FP)1.003m, (FP)1.004m);
            var wbM = new FPW4((FP)0.999m, (FP)0.998m, (FP)0.997m, (FP)0.996m);

            var swSimdMul = Stopwatch.StartNew();
            FPW4 wrM = waM;
            for (int i = 0; i < ITERS; i++)
                wrM = wrM * wbM;
            swSimdMul.Stop();

            FP ma0 = (FP)1.001m, ma1 = (FP)1.002m, ma2 = (FP)1.003m, ma3 = (FP)1.004m;
            FP mb0 = (FP)0.999m, mb1 = (FP)0.998m, mb2 = (FP)0.997m, mb3 = (FP)0.996m;

            var swScalarMul = Stopwatch.StartNew();
            for (int i = 0; i < ITERS; i++)
            {
                ma0 = ma0 * mb0; ma1 = ma1 * mb1; ma2 = ma2 * mb2; ma3 = ma3 * mb3;
            }
            swScalarMul.Stop();

            double simdMulMs = swSimdMul.Elapsed.TotalMilliseconds;
            double scalarMulMs = swScalarMul.Elapsed.TotalMilliseconds;
            double mulSpeedup = scalarMulMs > 0 ? scalarMulMs / simdMulMs : 0;

            Debug.Log($"[T5.4] Mul {ITERS}: SIMD={simdMulMs:F3}ms, Scalar={scalarMulMs:F3}ms, Speedup={mulSpeedup:F2}x");
        }

        #endregion

        #region T5.5 Memory Stability

        static void T5_5_MemoryStability()
        {
            var worldDef = WorldDef.DefaultWorldDef();
            var worldId = World.CreateWorld(worldDef);

            for (int i = 0; i < 100; i++)
            {
                var bodyDef = BodyDef.DefaultBodyDef();
                bodyDef.Type = BodyType.DynamicBody;
                bodyDef.Position = new FVector2((FP)(i % 10) * 2, (FP)(i / 10) * 2 + 10);
                var bodyId = World.CreateBody(worldId, bodyDef);
                var shapeDef = ShapeDef.DefaultShapeDef();
                shapeDef.Density = FP.One;
                var circle = new Circle(FVector2.Zero, (FP)0.5m);
                World.CreateCircleShape(worldId, bodyId, shapeDef, circle);
            }

            long memBefore = System.GC.GetTotalMemory(true);

            for (int i = 0; i < 10000; i++)
                World.Step(worldId, (FP)0.016m, 4);

            long memAfter = System.GC.GetTotalMemory(false);
            long memDelta = memAfter - memBefore;

            Debug.Log($"[T5.5] 100 bodies x 10000 steps: mem before={memBefore / 1024}KB, after={memAfter / 1024}KB, delta={memDelta / 1024}KB");

            if (memDelta > 50 * 1024 * 1024)
                Debug.LogWarning($"[T5.5] Memory growth {memDelta / 1024 / 1024}MB may indicate leak");

            World.DestroyWorld(worldId);
        }

        #endregion

        #region T5.6 Long-Running Stability

        static void T5_6_LongRunning()
        {
            const int STEPS = 100000;
            const int BODIES = 100;

            var worldDef = WorldDef.DefaultWorldDef();
            var worldId = World.CreateWorld(worldDef);

            var floorDef = BodyDef.DefaultBodyDef();
            floorDef.Type = BodyType.StaticBody;
            floorDef.Position = new FVector2(FP.Zero, -(FP)10);
            var floorId = World.CreateBody(worldId, floorDef);
            var floorShape = ShapeDef.DefaultShapeDef();
            var floorBox = Geometry.MakeBox((FP)100, (FP)2);
            World.CreatePolygonShape(worldId, floorId, floorShape, floorBox);

            CreateStaticBox(worldId, new FVector2(-(FP)50, (FP)30), (FP)2, (FP)40);
            CreateStaticBox(worldId, new FVector2((FP)50, (FP)30), (FP)2, (FP)40);

            for (int i = 0; i < BODIES; i++)
            {
                var bodyDef = BodyDef.DefaultBodyDef();
                bodyDef.Type = BodyType.DynamicBody;
                bodyDef.Position = new FVector2((FP)(i % 10 - 5) * 3, (FP)(i / 10) * 3 + 10);
                var bodyId = World.CreateBody(worldId, bodyDef);
                var shapeDef = ShapeDef.DefaultShapeDef();
                shapeDef.Density = FP.One;
                shapeDef.Friction = (FP)0.3m;
                shapeDef.Restitution = (FP)0.4m;
                var circle = new Circle(FVector2.Zero, (FP)0.5m);
                World.CreateCircleShape(worldId, bodyId, shapeDef, circle);
            }

            var sw = Stopwatch.StartNew();
            bool crashed = false;
            bool overflow = false;

            for (int s = 0; s < STEPS; s++)
            {
                try
                {
                    World.Step(worldId, (FP)0.016m, 4);
                }
                catch (System.Exception e)
                {
                    crashed = true;
                    Debug.LogError($"[T5.6] Crash at step {s}: {e.Message}");
                    break;
                }

                if (s % 25000 == 0 && s > 0)
                {
                    var world = World.GetWorldFromId(worldId);
                    var awake = world.SolverSetArray[SolverSetType.AwakeSet];
                    int count = awake.Sims.Count;
                    bool anyOverflow = false;
                    for (int i = 0; i < count && i < 10; i++)
                    {
                        FP posY = awake.Sims.Data[i].Center.Y;
                        if (FP.Abs(posY) > (FP)1000000)
                        {
                            anyOverflow = true;
                            break;
                        }
                    }
                    if (anyOverflow)
                    {
                        overflow = true;
                        Debug.LogWarning($"[T5.6] Position overflow detected at step {s}");
                    }
                }
            }
            sw.Stop();

            Debug.Log($"[T5.6] {BODIES} bodies x {STEPS} steps: {sw.Elapsed.TotalSeconds:F1}s, " +
                      $"crashed={crashed}, overflow={overflow}");

            World.DestroyWorld(worldId);
        }

        #endregion
    }
}
