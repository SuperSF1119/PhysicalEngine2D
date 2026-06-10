using UnityEngine;

namespace FixedBox2DV3.Tests
{
    /// <summary>
    /// MonoBehaviour test runner for the FixedBox2DV3 migration tests.
    /// Attach to any GameObject, then use the context menu or set RunOnStart.
    /// </summary>
    public class FixedPhysicsTestRunner : MonoBehaviour
    {
        [Header("Auto-run on Start")]
        public bool RunOnStart = false;

        [Header("Test Selection")]
        public bool RunCoreMath = true;
        public bool RunFPW4Determinism = true;
        public bool RunWorldIntegration = true;
        public bool RunWorldPipeline = true;
        public bool RunCollisionTests = true;
        public bool RunSolverBenchmark = true;
        public bool RunMigrationTests = true;
        public bool RunBroadPhaseGridTests = true;
        public bool RunPerformanceTests = false;
        public bool RunCustomEcsStress = true;

        void Start()
        {
            if (RunOnStart)
                RunAllTests();
        }

        [ContextMenu("Run All Tests")]
        public void RunAllTests()
        {
            Debug.Log("====== FixedBox2DV3 Test Suite START ======");

            bool allPassed = true;

            if (RunCoreMath)
            {
                Debug.Log("--- Phase 1: Core Math Tests ---");
                allPassed &= CoreMathTests.RunAll();
            }

            if (RunFPW4Determinism)
            {
                Debug.Log("--- FPW4 Determinism Tests ---");
                allPassed &= FPW4DeterminismTest.RunAll();
            }

            if (RunWorldIntegration)
            {
                Debug.Log("--- World Integration Tests ---");
                allPassed &= WorldIntegrationTest.RunAll();
            }

            if (RunWorldPipeline)
            {
                Debug.Log("--- Phase 2: World Pipeline Tests ---");
                allPassed &= WorldPipelineTests.RunAll();
            }

            if (RunCollisionTests)
            {
                Debug.Log("--- Phase 4: Collision Tests ---");
                allPassed &= CollisionTests.RunAll();
            }

            if (RunSolverBenchmark)
            {
                Debug.Log("--- Solver Benchmarks ---");
                SolverBenchmark.RunAll();
            }

            if (RunMigrationTests)
            {
                Debug.Log("--- Migration Tests ---");
                allPassed &= MigrationTests.RunAll();
            }

            if (RunBroadPhaseGridTests)
            {
                Debug.Log("--- BroadPhase Grid Tests ---");
                allPassed &= BroadPhaseGridTests.RunAll();
            }

            if (RunPerformanceTests)
            {
                Debug.Log("--- Phase 5: Performance Tests ---");
                PerformanceTests.RunAll();
            }

            if (RunCustomEcsStress)
            {
                Debug.Log("--- CustomECS Phase2/3 Stress Tests ---");
                allPassed &= CustomEcsStressTest.RunAll();
            }

            Debug.Log(allPassed
                ? "====== ALL TEST SUITES PASSED ======"
                : "====== SOME TESTS FAILED ======");
        }

        [ContextMenu("Run Core Math Only")]
        public void RunCoreMathOnly() => CoreMathTests.RunAll();

        [ContextMenu("Run FPW4 Determinism Only")]
        public void RunFPW4Only() => FPW4DeterminismTest.RunAll();

        [ContextMenu("Run World Integration Only")]
        public void RunWorldOnly() => WorldIntegrationTest.RunAll();

        [ContextMenu("Run World Pipeline Only")]
        public void RunWorldPipelineOnly() => WorldPipelineTests.RunAll();

        [ContextMenu("Run Collision Only")]
        public void RunCollisionOnly() => CollisionTests.RunAll();

        [ContextMenu("Run Benchmarks Only")]
        public void RunBenchmarksOnly() => SolverBenchmark.RunAll();

        [ContextMenu("Run Migration Tests Only")]
        public void RunMigrationOnly() => MigrationTests.RunAll();

        [ContextMenu("Run BroadPhase Grid Tests Only")]
        public void RunBroadPhaseGridOnly() => BroadPhaseGridTests.RunAll();

        [ContextMenu("Run Performance Tests Only")]
        public void RunPerformanceOnly() => PerformanceTests.RunAll();

        [ContextMenu("Run CustomECS Stress Only")]
        public void RunCustomEcsStressOnly() => CustomEcsStressTest.RunAll();
    }
}
