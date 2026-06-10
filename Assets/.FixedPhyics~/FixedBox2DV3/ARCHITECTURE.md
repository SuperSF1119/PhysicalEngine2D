# FixedBox2DV3 ECS Pipeline Architecture

## Overview

The FixedBox2DV3 ECS pipeline is a fully native, Burst-compiled physics integration for Unity ECS (DOTS). It replaces the old `World.Step()` pipeline with a direct ECS-native approach where the ECS pool entities are the sole data authority.

### Key Design Principles

- **No managed types in hot path**: All solver data uses blittable structs in NativeArrays
- **Burst compilation**: All compute-heavy jobs are `[BurstCompile]`
- **Platform adapter pattern**: Unity ECS-specific code is isolated under `Platforms/UnityECS/`
- **Determinism**: Fixed-point arithmetic (FP/FPW4) throughout, sequential graph coloring

## Directory Structure

```
FixedBox2DV3/
  Pipeline/                          # Platform-agnostic, 100% Burst-safe
    PipelineContext.cs              # Blittable step context struct
    PipelineJobs.cs                # All [BurstCompile] IJob/IJobParallelFor structs (NarrowphaseEvalJob 已废弃)
    PipelineScheduler.cs           # Static job scheduling with dependency chains
    ConstraintBuilder.cs           # Builds ContactConstraintFPW4 from NativeArrays
    PipelineSoA.cs                 # SoA gather/scatter for SIMD contact solve

  Platforms/UnityECS/               # Unity ECS adapter (isolated platform)
    Components/
      GameComponents.cs            # PhysicsBodyRef, PhysicsResult, PhysicsForceInput
      BodyPoolComponents.cs        # 11 body pool components
      ShapePoolComponents.cs       # 7 shape pool components
      ContactPoolComponents.cs     # 8 contact pool components
      SingletonComponents.cs       # WorldConfigSingleton, PhysicsWorldConfig
    Systems/
      Core/
        EcsPhysicsSystemGroup.cs
        PhysicsWorldSingleton.cs
        PhysicsPoolManagerSingleton.cs
      PhysicsInitSystem.cs         # Pool initialization
      InputSystem.cs               # Force/impulse application
      AABBSyncSystem.cs            # Parallel AABB computation
      BroadPhaseSystem.cs          # Broadphase pair finding
      NarrowphaseSystem.cs         # [已废弃] Manifold evaluation (主线程串行, 无Burst/SIMD)
      SolverSystem.cs              # Full constraint solver
      EventSystem.cs               # Contact/sensor events
      SleepSystem.cs               # Body sleep management
      SyncResultsSystem.cs         # Pool -> game entity sync
    EcsPoolManager.cs              # Entity pool management
    EcsPoolValidation.cs           # Debug validation
    EcsPhysicsBootstrap.cs         # Entity factory helpers

  Integration/                      # Native containers (platform-agnostic)
    NativeBroadPhase.cs
    NativeDynamicTree.cs
    NativeConstraintGraph.cs
    NativeEventBuffers.cs
    NativeIdPool.cs
    NativePhysicsState.cs
    UserDataRegistry.cs
```

## System Execution Order

All systems run inside `EcsPhysicsSystemGroup` which is in `FixedStepSimulationSystemGroup`:

```
PhysicsInitSystem (OrderFirst)
  → EcsInputSystem
    → EcsAABBSyncSystem
      → EcsBroadPhaseSystem
        → EcsNarrowphaseSystem
          → EcsSolverSystem
            → EcsEventSystem
              → EcsSleepSystem
                → EcsSyncResultsSystem (OrderLast)
```

## Data Flow

### Per-Frame Pipeline

```
1. InputSystem: game entity PhysicsForceInput → pool body FixedBodyDynamics
2. AABBSyncSystem: pool shape geometry + body transform → ShapeAABBData (parallel Burst job)
3. BroadPhaseSystem: moved AABBs → NativeBroadPhase tree queries → new contact entities
4. NarrowphaseSystem: [已废弃, 将被 NarrowPhasePerCellJob 替代] contact pairs → ManifoldFunc dispatch → ContactManifoldData
   新方案: per-Cell IJobParallelFor + CellNarrowBuffer (L1 驻留 ~6KB) + DD/DS 分段 + SIMD 4-wide
   Gather 融合进 BroadPhase Phase B, 消除全局 Store 随机读
   详见: Docs/Modules/M02/NarrowPhaseJob.md + TransientNarrowPhaseBuffer.md
5. SolverSystem:
   a. Gather: pool body entities → PipelineContext.BodySims/BodyStates
   b. Gather: pool contact entities → PipelineContext.Contact* arrays
   c. ConstraintBuilder: graph coloring + build ContactConstraintFPW4
   d. PipelineScheduler: schedule full solver step as chained JobHandles
   e. Scatter: PipelineContext → pool body entities
   f. Scatter: manifold impulses → pool contact entities
6. EventSystem: contact state changes → NativeEventBuffers
7. SleepSystem: velocity threshold check → BodyIslandSleep
8. SyncResultsSystem: pool body FixedTransform2D → game entity PhysicsResult + LocalTransform
```

### Solver Sub-Step Pipeline (PipelineScheduler)

For each sub-step:
```
IntegrateVelocitiesJob (parallel) → gravity, damping, force integration
  → ScatterSoAJob (parallel) → AoS body states to SoA layout
    → WarmStartSimdJob per color (parallel, first sub-step only)
    → SolveContactsSimdJob per color (parallel, useBias=true)
      → GatherSoAVelocityJob (parallel) → SoA velocities back to AoS
        → IntegratePositionsJob (parallel) → delta position/rotation
          → ScatterSoAJob (parallel)
            → SolveContactsSimdJob per color (parallel, useBias=false)
              → GatherSoAVelocityJob (parallel)

After all sub-steps:
  → ApplyRestitutionSimdJob per color (parallel)
  → FinalizeBodyJob (parallel) → apply deltas to body transform
```

### Job Dependency Graph

```
                    IntegrateVelocities
                           |
                       ScatterSoA
                           |
          ┌───── WarmStart(color 0) ────┐
          │      WarmStart(color 1)     │
          │           ...               │
          └─────────────────────────────┘
                           |
          ┌───── SolveSimd(color 0) ────┐  (bias=true)
          │      SolveSimd(color 1)     │
          │           ...               │
          └─────────────────────────────┘
                           |
                    GatherSoAVelocity
                           |
                   IntegratePositions
                           |
                       ScatterSoA
                           |
          ┌───── SolveSimd(color 0) ────┐  (bias=false)
          │      SolveSimd(color 1)     │
          └─────────────────────────────┘
                           |
                    GatherSoAVelocity
                       (repeat)
                           |
          ┌── Restitution(color 0) ─────┐
          │   Restitution(color 1)      │
          └─────────────────────────────┘
                           |
                    GatherSoAVelocity
                           |
                      FinalizeBody
```

Colors are solved **sequentially** (each color depends on the previous), but constraints **within** a color are solved in parallel. This is safe because graph coloring guarantees no two constraints in the same color share a body.

## Component Reference

### Game Entity Components

| Component | Purpose |
|-----------|---------|
| `PhysicsBodyRef` | Links game entity to pool body slot |
| `PhysicsResult` | Physics transform output (float for rendering + raw FP for determinism) |
| `PhysicsForceInput` | Force/impulse/torque input buffer |
| `PhysicsVelocity` | Float velocity for game logic queries |
| `PhysicsBodyType` | Shared component for body type grouping |
| `PhysicsSleeping` | Enableable sleep tag |

### Pool Body Components (11)

| Component | Bytes | Source |
|-----------|-------|--------|
| `PhysicsSlotMeta` | 16 | Body ID, type, active flag |
| `FixedTransform2D` | 32 | World position + rotation |
| `FixedCenterOfMass` | 16 | World center of mass |
| `FixedVelocity2D` | 32 | Linear/angular velocity |
| `FixedMassData` | 64 | Mass/inertia/extents |
| `FixedBodyDynamics` | 64 | Forces/damping/flags |
| `FixedPrevState` | 32 | Previous rotation/center for CCD |
| `FixedDeltaState` | 32 | Solver integration deltas |
| `BodyLinkData` | 32 | Shape/joint/contact linked lists |
| `BodyIslandSleep` | 32 | Island + sleep state |

### Pool Shape Components (7)

| Component | Bytes | Source |
|-----------|-------|--------|
| `ShapeSlotMeta` | 16 | Shape ID, type, proxy key |
| `ShapeGeometry` | 288 | Union of all shape types |
| `ShapeProperties` | 64 | Material, ownership, linked list |
| `ShapeAABBData` | 64 | AABB + FatAABB |
| `ShapeFilterData` | 24 | Category/mask bits |
| `ShapeEventFlags` | 8 | Sensor/event flags |

### Pool Contact Components (8)

| Component | Bytes | Source |
|-----------|-------|--------|
| `ContactSlotMeta` | 16 | Contact ID, active flag |
| `ContactPairData` | 32 | Body/shape pair references |
| `ContactEdgesData` | 32 | Graph edge traversal |
| `ContactManifoldData` | ~208 | 2-point manifold |
| `ContactSolverData` | 64 | Inverse masses, material, flags |
| `ContactIslandData` | 16 | Island membership |
| `ContactCacheData` | 8 | GJK warm-start cache |

## Adding a New Platform Adapter

1. Create `Platforms/YourPlatform/` directory
2. Implement equivalent component definitions matching the data layout
3. Implement systems that:
   - Gather body/contact data into `PipelineContext`
   - Call `ConstraintBuilder.PrepareConstraints()`
   - Call `PipelineScheduler.ScheduleFullStep()`
   - Scatter results back
4. The `Pipeline/` layer is platform-agnostic and reusable

## Migration Guide from Old Pipeline

### Before (Old Pipeline)
- `EcsPhysicsPipelineEnabled` tag toggled between World.Step() and ECS pipelines
- `PhysicsPoolSyncSystem` / `PhysicsPoolPreSyncSystem` synced World ↔ ECS
- ECS solver only had velocity/position integration (no constraint solving)
- All systems were main-thread, no Burst

### After (New Pipeline)
- Single ECS pipeline, no fallback
- ECS pool entities are the sole data authority
- Full constraint solver with SIMD (FPW4) contact solve
- Parallel Burst jobs for AABB sync, velocity/position integration, solver
- `EcsPhysicsPipelineEnabled` removed

### What to Update
1. Remove any `EcsPhysicsPipelineEnabled` entity creation
2. Remove `PhysicsPoolPreSyncSystem` / `PhysicsPoolSyncSystem` references
3. Use `EcsPhysicsBootstrap` for creating physics entities
4. Body creation now goes through pool allocation, not `World.CreateBody()`

## Performance Tuning

### Job Batch Sizes
- Default: 64 (in `PipelineScheduler.BatchSize`)
- Pool validation: `PhysicsConstants.MIN_PHYSICS_JOB_BATCH = 8`
- Increase batch size for simple scenes, decrease for complex constraint graphs

### Pool Capacities
- Bodies: aligned to chunks of 45
- Shapes: aligned to chunks of 35
- Contacts: aligned to chunks of 42
- Pool expansion is automatic but causes structural changes; pre-allocate generously

### SIMD Width
- `Core.SimdWidth = 4` (FPW4: 4-wide fixed-point SIMD)
- Constraint arrays are padded to multiples of 4
- NullIndex lanes in FPW4 are masked out (zero velocity, identity rotation)

### Sub-Step Count
- Default: 4 sub-steps per frame
- More sub-steps = more stable but more expensive
- Configured via `WorldConfigSingleton.SubStepCount`

### Graph Coloring
- Sequential and deterministic (cannot be parallelized)
- Typically fast (O(N) in active contacts)
- Overflow contacts (exceeding color limit) use scalar solver (slower)
