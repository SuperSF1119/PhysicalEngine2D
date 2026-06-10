# Box2D v3 Fixed-Point + Burst SIMD Migration Test Plan

## Overview

This document defines the test plan for verifying the Box2D v3 FP Burst migration.
The migration has four key objectives that each require dedicated testing:

1. **Multi-platform physics determinism** -- identical results on all CPU architectures
2. **Single-thread to multi-thread** -- Burst Job chain correctness and thread safety
3. **OOP to data-driven (ECS)** -- IdPool, SolverSet, SoA layout correctness
4. **SIMD optimization** -- FPW4 correctness and performance validation

## Existing Tests

| File | Coverage |
|------|----------|
| `FPW4DeterminismTest.cs` | FPW4 Add/Sub/Mul vs scalar, FVec2W4 Dot/Cross |
| `WorldIntegrationTest.cs` | World create/destroy, body lifecycle, step, events, deterministic multi-step |
| `SolverBenchmark.cs` | FPW4 vs scalar throughput, WorldStep 100-body benchmark |

## Test Area 1: Multi-Platform Physics Consistency

### 1.1 FPW4 SIMD Path Consistency

**Status**: Partially covered by `FPW4DeterminismTest`

**Additional tests needed:**

- Force each SIMD backend (AVX2, SSE4.2, NEON, scalar) via compile-time or runtime flag
- Run identical 1000-step simulation on each backend
- Compare all body positions/rotations -- must be bit-identical
- Key scenes: falling stack (10 boxes), chain pendulum, ragdoll, high-speed collision

**Implementation:**

```csharp
static bool Test_SimdPathConsistency()
{
    // Run simulation with forced scalar path
    long[] scalarResults = RunSimulationAndCapture(forceScalar: true);

    // Run simulation with default SIMD path
    long[] simdResults = RunSimulationAndCapture(forceScalar: false);

    // Bit-level comparison
    for (int i = 0; i < scalarResults.Length; i++)
    {
        if (scalarResults[i] != simdResults[i])
            return false;
    }
    return true;
}
```

### 1.2 FP Arithmetic Fuzz Test

**Status**: Basic cases covered. Need random fuzz.

**Additional tests needed:**

- 100,000+ random FP value pairs, compare `FPW4.Mul` vs `FP.operator*`
- Cover all 4 sign quadrants (+/+, +/-, -/+, -/-)
- Boundary: 0, 1, -1, MaxValue/2, MinValue/2, near-zero epsilon
- Separate fuzz per SIMD backend

### 1.3 Cross-Platform Determinism

**Status**: Single-machine determinism covered by `Test_Deterministic_MultiStep`

**Additional tests needed:**

- Build test scene on PC (x86-64) and mobile (ARM64)
- Record body state hash at frame 100, 500, 1000, 5000
- Compare hashes -- must match exactly
- Test scene: FallingHinges + custom complex scene with joints, contacts, CCD

**Implementation approach:**

```csharp
static ulong ComputeWorldHash(WorldId worldId)
{
    ulong hash = 0;
    // Hash all body positions, rotations, velocities
    // using FNV-1a or similar deterministic hash
    return hash;
}
```

### 1.4 Division/Sqrt Consistency

**Status**: Not tested

**Tests needed:**

- Verify FP.Div and FP.Sqrt produce identical results on x86 and ARM
- These use pure integer algorithms, but verify Burst compilation doesn't introduce platform-specific optimizations
- Test with values used in physics: inverse mass, normal mass, separation distance

---

## Test Area 2: Single-Thread to Multi-Thread

### 2.1 Job Chain Ordering

**Status**: Not tested

**Tests needed:**

- Single-step through one physics frame
- Insert validation markers between job stages
- Verify PrepareJoints -> PrepareContacts -> IntegrateVelocities -> WarmStart(color 0..N) -> Solve(color 0..N, iterated) -> IntegratePositions -> Relax(color 0..N) -> Restitution -> StoreImpulses -> FinalizeBodies -> CCD
- Verify each stage reads data written by the previous stage

**Implementation approach:**

```csharp
#if UNITY_EDITOR || DEVELOPMENT_BUILD
static int lastStageCompleted = -1;

static void AssertStageOrder(int expectedStage)
{
    Debug.Assert(lastStageCompleted == expectedStage - 1,
        $"Stage {expectedStage} ran before stage {expectedStage - 1}");
    lastStageCompleted = expectedStage;
}
#endif
```

### 2.2 Graph Coloring Thread Safety

**Status**: Not tested

**Tests needed:**

- For each color in the constraint graph, enumerate all constraints
- Assert no body index appears in more than one constraint within the same color
- Run with Unity Job Debugger enabled (detects race conditions automatically)

```csharp
static bool Test_ColoringNoSharedBodies()
{
    // For each color:
    //   Collect all bodyA and bodyB indices
    //   Assert no duplicates within same color
}
```

### 2.3 Single vs Multi-Thread Comparison

**Status**: Not tested

**Tests needed:**

- Run identical simulation with `JobWorkerCount = 0` (single-threaded) and default worker count
- Results must be bit-identical after N steps
- Test with 10, 100, 1000, 5000 bodies
- Captures positions/rotations at frame 60, 120, 300

### 2.4 NativeArray Lifecycle

**Status**: Not tested

**Tests needed:**

- Run 1000-frame simulation with Unity safety checks enabled
- Verify no `ObjectDisposedException` or `InvalidOperationException`
- Verify `Allocator.TempJob` arrays don't leak (Unity leak detection enabled)
- Verify `Allocator.Persistent` arrays survive across frames
- Destroy world -- verify all persistent arrays freed

### 2.5 Stress Tests

**Status**: Partially covered by `SolverBenchmark.Bench_WorldStep` (100 bodies)

**Additional tests needed:**

- 10,000 bodies, 100 sub-steps -- verify no crash, deadlock, or NaN
- Rapid create/destroy: each frame create 10 and destroy 10 random bodies, run 500 frames
- Verify `World.Step()` is not called concurrently (should assert/prevent)

---

## Test Area 3: OOP to Data-Driven (ECS)

### 3.1 Entity Lifecycle (IdPool)

**Status**: Basic create/destroy covered by `WorldIntegrationTest`

**Additional tests needed:**

- Create 10,000 bodies, destroy odd-indexed ones, create 5,000 more
- Verify all IDs valid, no generation collision
- Access destroyed BodyId -- verify assertion/error
- Same for ShapeId and JointId

### 3.2 SolverSet / Island Correctness

**Status**: Not tested

**Tests needed:**

- Verify awake bodies in awake set, sleeping bodies in sleep set
- Drop body from height, let it settle -- verify transitions awake -> sleep
- Apply force to sleeping body -- verify transitions sleep -> awake
- Remove joint connecting two islands -- verify island splits
- Add joint between two islands -- verify island merges

### 3.3 AoS / SoA Conversion Round-Trip

**Status**: Not tested

**Tests needed:**

```csharp
static bool Test_AosSoaRoundTrip()
{
    // Create BodyState array with known values
    // PackFromAoS -> BodyStateSoA
    // UnpackToAoS -> BodyState array
    // Compare bit-identical to original
    // Edge cases: empty, single body, N bodies
}
```

### 3.4 B2Array / B2HashSet / BitSet

**Status**: Not tested

**Tests needed:**

- B2Array: add, remove, grow, shrink, random access
- B2HashSet: insert, remove, contains, capacity growth
- BitSet: set/clear/test at indices 0, 31, 32, 63, 64, max-1, max

### 3.5 Contact/Joint Data Integrity

**Status**: Not tested

**Tests needed:**

- Create two overlapping bodies -- verify contact generated
- Destroy one body -- verify contact cleaned up
- Create joint -- verify joint data matches definition
- Destroy joint -- verify cleanup

---

## Test Area 4: SIMD Optimization Validation

### 4.1 FPW4 Core Operations

**Status**: Covered by `FPW4DeterminismTest` (Add, Sub, Mul basic/negative/edge)

**Additional tests needed:**

- `FPW4.Max/Min`: lane-wise correctness
- `FPW4.Blend`: mask-based lane selection
- `FPW4.CmpGt`: comparison mask generation
- `FPW4.Negate`: all lanes negated correctly
- Overflow: Add near MaxValue, Mul large * large

### 4.2 FVec2W4 / FRotW4 Operations

**Status**: Dot and Cross covered by `FPW4DeterminismTest`

**Additional tests needed:**

- `RotateVectorW4(rot, vec)`: compare with 4 scalar rotations
- `IntegrateRotationW4`: rotation integration matches scalar
- `FRotW4.Normalize`: normalized rotation maintains unit circle

### 4.3 ContactConstraintFPW4 Packing/Unpacking

**Status**: Not tested

**Tests needed:**

- Pack 4 scalar ContactSim into ContactConstraintFPW4
- Solve one iteration using FPW4 path
- Unpack impulses back to scalar
- Compare with solving 4 contacts individually via scalar path
- Must be bit-identical

### 4.4 Gather/Scatter Correctness

**Status**: Not tested

**Tests needed:**

- `GatherBodies_FP` with indices [0, 1, 2, 3]: contiguous load
- `GatherBodies_FP` with indices [0, 5, 100, 999]: non-contiguous
- `ScatterBodies_FP`: write values, verify SoA arrays updated at correct indices
- Round-trip: Gather -> modify -> Scatter -> Gather again

### 4.5 Performance Benchmarks

**Status**: Basic micro-benchmarks in `SolverBenchmark`. WorldStep with 100 bodies.

**Additional benchmarks needed:**

| Scene | Bodies | Steps | Purpose |
|-------|--------|-------|---------|
| Tumbler | 1,000 | 500 | Dense contact solver stress |
| Pyramid Stack | 500 | 500 | Stacking stability + sleep |
| Ragdoll Army | 200 | 500 | Joint-heavy scene |
| FallingHinges | 100 | 1000 | Determinism reference |
| Large World | 5,000 | 100 | Scalability |

**Measure per-tier:**

- Tier 1: Burst compilation only (scalar FP)
- Tier 2: Burst + SoA + Jobs
- Tier 3: Burst + SoA + Jobs + FPW4

**Use Unity Profiler markers for per-stage timing:**

```csharp
using (new ProfilerMarker("SolveContacts.Color0").Auto())
{
    // solve color 0 contacts
}
```

### 4.6 Burst Inspector Verification

**Status**: Not tested (manual check)

**Checklist:**

- [ ] Open Burst Inspector for `SolveContactsJob`
- [ ] Verify AVX2 instructions (`vpaddd`, `vpmuludq`, `vpcmpgtq`) present on x86
- [ ] Verify no unexpected scalar fallbacks in hot loops
- [ ] Check `IntegrateVelocitiesJob` auto-vectorization
- [ ] Check `IntegratePositionsJob` auto-vectorization

### 4.7 Edge Cases and Robustness

**Status**: Not tested

**Tests needed:**

- Color with fewer than 4 contacts: verify FPW4 batch padding (unused lanes zeroed, don't affect result)
- Color with 0 contacts: verify no crash
- Static body (`InvMass = 0`) in FPW4 constraint: verify no division by zero
- CCD with high-velocity body: verify scalar FP path works correctly
- Contact count changing between frames: dynamic constraint array resizing
- Destroy body mid-frame: deferred cleanup correctness

---

## Test Execution Order

| Priority | Test | Validates |
|----------|------|-----------|
| 1 | 4.1 FPW4 core ops | Foundation correctness |
| 2 | 1.2 FP arithmetic fuzz | SIMD matches scalar (bit-identical) |
| 3 | 3.1 Entity lifecycle | Data structure correctness |
| 4 | 3.4 B2Array/HashSet/BitSet | Container correctness |
| 5 | 3.3 AoS/SoA round-trip | Memory layout correctness |
| 6 | 4.3 Contact FPW4 packing | Solver core correctness |
| 7 | 4.4 Gather/Scatter | Data transfer correctness |
| 8 | 2.1 Job chain ordering | Multi-thread correctness |
| 9 | 2.2 Graph coloring safety | Thread safety |
| 10 | 2.3 Single vs multi-thread | Parallel determinism |
| 11 | 1.1 SIMD path consistency | Cross-backend determinism |
| 12 | 1.3 Cross-platform determinism | Cross-platform determinism |
| 13 | 4.5 Performance benchmarks | Optimization payoff |
| 14 | 4.6 Burst Inspector | Code generation quality |
| 15 | 2.5 Stress tests | Robustness under load |
| 16 | 4.7 Edge cases | Robustness corner cases |

## Pass/Fail Criteria

- **Determinism tests**: Results must be **bit-identical** (raw `long` comparison). No epsilon tolerance.
- **Thread safety tests**: Zero race condition reports from Unity Job Debugger.
- **Memory tests**: Zero leak reports from Unity NativeArray leak detection.
- **Performance tests**: Each tier must show measurable speedup over the previous tier. Tier 3 (FPW4) should achieve at least 4x speedup over unoptimized scalar FP baseline.
- **Integration tests**: All body positions after N steps must match expected values within the same build.
