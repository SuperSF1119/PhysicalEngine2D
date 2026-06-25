# HeapCorruptionDiagnosticTests

## 开头综述

- 类型: `class`
- 命名空间: `CustomECS.Physics.PlayModeTests`
- 说明: 堆腐蚀逐步诊断测试。每个测试隔离一个管线阶段, 验证 Dispose 不崩溃。 运行顺序: Level0 → Level1 → Level2 → ... → LevelFull。 第一个崩溃的测试即表明该步骤引入了堆腐蚀。
- 源码位置:
  - [Tests/PlayMode/HeapCorruptionDiagnosticTests.cs:23](../Tests/PlayMode/HeapCorruptionDiagnosticTests.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `_world` | [PhysicsWorld](PhysicsWorld.md) | 实例状态字段，由类内部方法读写。 |
| `_worldCreated` | bool | 实例状态字段，由类内部方法读写。 |

### 方法参数总览

| 方法 | 参数 | 类型 | 注解 |
|---|---|---|---|
| [TearDown](#teardown) | 无 | 无 | 无 |
| [CreateWorld](#createworld) | 无 | 无 | 无 |
| [AddCircle](#addcircle) | `posX` | [FP](FP.md) | 调用方传入的业务参数。 |
| [AddCircle](#addcircle) | `posY` | [FP](FP.md) | 调用方传入的业务参数。 |
| [AddCircle](#addcircle) | `radius` | [FP](FP.md) | 调用方传入的业务参数。 |
| [BeginFrame](#beginframe) | 无 | 无 | 无 |
| [Level0_CreateEmptyWorld_DisposeClean](#level0-createemptyworld-disposeclean) | 无 | 无 | 无 |
| [Level1_CreateWorldWithBody_DisposeClean](#level1-createworldwithbody-disposeclean) | 无 | 无 | 无 |
| [Level2_BeginFrameOnly_DisposeClean](#level2-beginframeonly-disposeclean) | 无 | 无 | 无 |
| [Level3_BroadPhaseOnly_DisposeClean](#level3-broadphaseonly-disposeclean) | 无 | 无 | 无 |
| [Level4_NarrowPhase_DisposeClean](#level4-narrowphase-disposeclean) | 无 | 无 | 无 |
| [Level5_IslandSystem_DisposeClean](#level5-islandsystem-disposeclean) | 无 | 无 | 无 |
| [Level6_SolverPipeline_DisposeClean](#level6-solverpipeline-disposeclean) | 无 | 无 | 无 |
| [Level7_FullSingleStep_DisposeClean](#level7-fullsinglestep-disposeclean) | 无 | 无 | 无 |
| [Level8_MultipleSteps_DisposeClean](#level8-multiplesteps-disposeclean) | 无 | 无 | 无 |
| [Level9_A1_3Body_1Frame_DisposeClean](#level9-a1-3body-1frame-disposeclean) | 无 | 无 | 无 |
| [Level9_A2_3Body_5Frames_DisposeClean](#level9-a2-3body-5frames-disposeclean) | 无 | 无 | 无 |
| [Level9_A3_3Body_10Frames_DisposeClean](#level9-a3-3body-10frames-disposeclean) | 无 | 无 | 无 |
| [Level9_A4_1Body_15Frames_DisposeClean](#level9-a4-1body-15frames-disposeclean) | 无 | 无 | 无 |
| [Level9_A5_1Body_20Frames_DisposeClean](#level9-a5-1body-20frames-disposeclean) | 无 | 无 | 无 |
| [Level9_A6_1Body_21Frames_DisposeClean](#level9-a6-1body-21frames-disposeclean) | 无 | 无 | 无 |
| [Level9_A7_1Body_22Frames_DisposeClean](#level9-a7-1body-22frames-disposeclean) | 无 | 无 | 无 |
| [Level9_A8_1Body_23Frames_DisposeClean](#level9-a8-1body-23frames-disposeclean) | 无 | 无 | 无 |
| [Level9_A9_1Body_24Frames_DisposeClean](#level9-a9-1body-24frames-disposeclean) | 无 | 无 | 无 |
| [Level9_A10_1Body_25Frames_DisposeClean](#level9-a10-1body-25frames-disposeclean) | 无 | 无 | 无 |
| [Run20FramesThenBeginFrame21](#run20framesthenbeginframe21) | 无 | 无 | 无 |
| [Frame21_BroadPhaseOnly_DisposeClean](#frame21-broadphaseonly-disposeclean) | 无 | 无 | 无 |
| [Frame21_NarrowPhase_DisposeClean](#frame21-narrowphase-disposeclean) | 无 | 无 | 无 |
| [Frame21_ZoneA_DisposeClean](#frame21-zonea-disposeclean) | 无 | 无 | 无 |
| [Frame21_Solver_DisposeClean](#frame21-solver-disposeclean) | 无 | 无 | 无 |
| [Frame21_FullStep_DisposeClean](#frame21-fullstep-disposeclean) | 无 | 无 | 无 |
| [Level9B_MultiBodyCollision_1Frame_DisposeClean](#level9b-multibodycollision-1frame-disposeclean) | 无 | 无 | 无 |
| [Level9C_MultiBodyCollision_5Frames_DisposeClean](#level9c-multibodycollision-5frames-disposeclean) | 无 | 无 | 无 |
| [Level9D_Collision_BroadPhaseOnly_DisposeClean](#level9d-collision-broadphaseonly-disposeclean) | 无 | 无 | 无 |
| [Level9E_Collision_NarrowPhase_DisposeClean](#level9e-collision-narrowphase-disposeclean) | 无 | 无 | 无 |
| [Level9F_Collision_ZoneA_DisposeClean](#level9f-collision-zonea-disposeclean) | 无 | 无 | 无 |
| [Level9G_Collision_Solver_DisposeClean](#level9g-collision-solver-disposeclean) | 无 | 无 | 无 |
| [Level9H_Collision_FullStep_DisposeClean](#level9h-collision-fullstep-disposeclean) | 无 | 无 | 无 |
| [Level10_OriginalCrash_MultiBodyCollision30Frames](#level10-originalcrash-multibodycollision30frames) | 无 | 无 | 无 |

### 内部引用

[FP](FP.md), [PhysicsWorld](PhysicsWorld.md)

## TearDown

- 签名:

```csharp
public void TearDown()
```

- 源码位置: [Tests/PlayMode/HeapCorruptionDiagnosticTests.cs:27](../Tests/PlayMode/HeapCorruptionDiagnosticTests.cs)
- 返回值: 无返回值

### 入参

无

### 伪代码

1. 如果满足 `_worldCreated`，进入条件分支。
2. 调用 `_world.Dispose(...)`.
3. 更新 `_world`.
4. 更新 `_worldCreated`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

## CreateWorld

- 签名:

```csharp
void CreateWorld()
```

- 源码位置: [Tests/PlayMode/HeapCorruptionDiagnosticTests.cs:38](../Tests/PlayMode/HeapCorruptionDiagnosticTests.cs)
- 返回值: 无返回值

### 入参

无

### 伪代码

1. 更新 `PhysicsSettings settings`.
2. 更新 `settings.GridCellSize`.
3. 更新 `settings.GridW`.
4. 更新 `settings.GridH`.
5. 更新 `settings.EnableContinuous`.
6. 更新 `settings.EnableSleep`.
7. 调用 `PhysicsWorld.CreateInPlace(...)`.
8. 更新 `_worldCreated`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[PhysicsSettings](PhysicsSettings.md), [PhysicsWorld](PhysicsWorld.md)

## AddCircle

- 签名:

```csharp
EcsEntity AddCircle(FP posX, FP posY, FP radius)
```

- 源码位置: [Tests/PlayMode/HeapCorruptionDiagnosticTests.cs:54](../Tests/PlayMode/HeapCorruptionDiagnosticTests.cs)
- 返回值: `EcsEntity`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `posX` | [FP](FP.md) | 调用方传入的业务参数。 |
| `posY` | [FP](FP.md) | 调用方传入的业务参数。 |
| `radius` | [FP](FP.md) | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `ref PhysicsWorld world`.
2. 更新 `FP density`.
3. 更新 `var sig`.
4. 执行 `PhysTransform, PhysMotion, PhysMassProps, PhysForceAccum,`.
5. 调用 `ShapeMat_S0>(...)`.
6. 调用 `sig.Set(...)`.
7. 更新 `EcsEntity entity`.
8. 更新 `int entityIndex`.
9. 调用 `world.EnsureEntityCapacity(...)`.
10. 更新 `world.ArchetypeCount`.
11. 更新 `world.ArchetypesPtr`.
12. 更新 `world.EntityStorePtr`.
13. 更新 `FP area`.
14. 更新 `FP mass`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[BodyColdFields](BodyColdFields.md), [BodyColdFlags](BodyColdFlags.md), [BodyType](BodyType.md), [Circle](Circle.md), [CircleGeo_0](CircleGeo_0.md), [FP](FP.md), [Island](Island.md), [IslandConstants](IslandConstants.md), [IslandStore](IslandStore.md), [PhysBodyState](PhysBodyState.md), [PhysForceAccum](PhysForceAccum.md), [PhysMassProps](PhysMassProps.md), [PhysMotion](PhysMotion.md), [PhysTransform](PhysTransform.md), [PhysicsWorld](PhysicsWorld.md), [ShapeBP](ShapeBP.md), [ShapeBPFlags](ShapeBPFlags.md), [ShapeBP_S0](ShapeBP_S0.md), [ShapeCold](ShapeCold.md), [ShapeCold_S0](ShapeCold_S0.md), [ShapeMat](ShapeMat.md), [ShapeMat_S0](ShapeMat_S0.md), [ShapeType](ShapeType.md)

## BeginFrame

- 签名:

```csharp
void BeginFrame()
```

- 源码位置: [Tests/PlayMode/HeapCorruptionDiagnosticTests.cs:174](../Tests/PlayMode/HeapCorruptionDiagnosticTests.cs)
- 返回值: 无返回值

### 入参

无

### 伪代码

1. 更新 `ref PhysicsWorld world`.
2. 更新 `FP dt`.
3. 调用 `world.Settings.UpdateDerivedFields(...)`.
4. 调用 `world.Profile.Reset(...)`.
5. 更新 `world.ArchetypeCount`.
6. 更新 `world.ArchetypesPtr`.
7. 更新 `int totalChunks`.
8. 更新 `int xfBitIndex`.
9. 循环处理 `for (int i = 0; i < world.ArchetypeCount; i++)`.
10. 更新 `Archetype* arch`.
11. 如果满足 `arch->Signature.Has(xfBitIndex) && arch->CompanionSlotCount > 0`，进入条件分支。
12. 更新 `totalChunks +`.
13. 调用 `world.RefitDirtyFlags.ResizeIfNeeded(...)`.
14. 调用 `world.RefitDirtyFlags.ClearAll(...)`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[FP](FP.md), [PhysicsWorld](PhysicsWorld.md)

## Level0_CreateEmptyWorld_DisposeClean

- 签名:

```csharp
public IEnumerator Level0_CreateEmptyWorld_DisposeClean()
```

- 源码位置: [Tests/PlayMode/HeapCorruptionDiagnosticTests.cs:198](../Tests/PlayMode/HeapCorruptionDiagnosticTests.cs)
- 返回值: `IEnumerator`

### 入参

无

### 伪代码

1. 调用 `CreateWorld(...)`.
2. 执行 `yield return null;`.
3. 调用 `UnityEngine.Debug.Log(...)`.

### 代码注解

- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

## Level1_CreateWorldWithBody_DisposeClean

- 签名:

```csharp
public IEnumerator Level1_CreateWorldWithBody_DisposeClean()
```

- 源码位置: [Tests/PlayMode/HeapCorruptionDiagnosticTests.cs:213](../Tests/PlayMode/HeapCorruptionDiagnosticTests.cs)
- 返回值: `IEnumerator`

### 入参

无

### 伪代码

1. 调用 `CreateWorld(...)`.
2. 调用 `AddCircle(...)`.
3. 执行 `yield return null;`.
4. 调用 `UnityEngine.Debug.Log(...)`.

### 代码注解

- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[FP](FP.md)

## Level2_BeginFrameOnly_DisposeClean

- 签名:

```csharp
public IEnumerator Level2_BeginFrameOnly_DisposeClean()
```

- 源码位置: [Tests/PlayMode/HeapCorruptionDiagnosticTests.cs:230](../Tests/PlayMode/HeapCorruptionDiagnosticTests.cs)
- 返回值: `IEnumerator`

### 入参

无

### 伪代码

1. 调用 `CreateWorld(...)`.
2. 调用 `AddCircle(...)`.
3. 调用 `BeginFrame(...)`.
4. 执行 `yield return null;`.
5. 调用 `UnityEngine.Debug.Log(...)`.

### 代码注解

- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[FP](FP.md)

## Level3_BroadPhaseOnly_DisposeClean

- 签名:

```csharp
public IEnumerator Level3_BroadPhaseOnly_DisposeClean()
```

- 源码位置: [Tests/PlayMode/HeapCorruptionDiagnosticTests.cs:248](../Tests/PlayMode/HeapCorruptionDiagnosticTests.cs)
- 返回值: `IEnumerator`

### 入参

无

### 伪代码

1. 调用 `CreateWorld(...)`.
2. 调用 `AddCircle(...)`.
3. 调用 `BeginFrame(...)`.
4. 调用 `BroadPhaseSystem.Execute(...)`.
5. 执行 `yield return null;`.
6. 调用 `UnityEngine.Debug.Log(...)`.

### 代码注解

- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[BroadPhaseSystem](BroadPhaseSystem.md), [FP](FP.md)

## Level4_NarrowPhase_DisposeClean

- 签名:

```csharp
public IEnumerator Level4_NarrowPhase_DisposeClean()
```

- 源码位置: [Tests/PlayMode/HeapCorruptionDiagnosticTests.cs:269](../Tests/PlayMode/HeapCorruptionDiagnosticTests.cs)
- 返回值: `IEnumerator`

### 入参

无

### 伪代码

1. 调用 `CreateWorld(...)`.
2. 调用 `AddCircle(...)`.
3. 调用 `BeginFrame(...)`.
4. 调用 `BroadPhaseSystem.Execute(...)`.
5. 调用 `NarrowPhaseSystem.Execute(...)`.
6. 执行 `yield return null;`.
7. 调用 `UnityEngine.Debug.Log(...)`.

### 代码注解

- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[BroadPhaseSystem](BroadPhaseSystem.md), [FP](FP.md), [NarrowPhaseSystem](NarrowPhaseSystem.md)

## Level5_IslandSystem_DisposeClean

- 签名:

```csharp
public IEnumerator Level5_IslandSystem_DisposeClean()
```

- 源码位置: [Tests/PlayMode/HeapCorruptionDiagnosticTests.cs:291](../Tests/PlayMode/HeapCorruptionDiagnosticTests.cs)
- 返回值: `IEnumerator`

### 入参

无

### 伪代码

1. 调用 `CreateWorld(...)`.
2. 调用 `AddCircle(...)`.
3. 调用 `BeginFrame(...)`.
4. 调用 `BroadPhaseSystem.Execute(...)`.
5. 调用 `NarrowPhaseSystem.Execute(...)`.
6. 调用 `IslandSystem.Execute(...)`.
7. 执行 `yield return null;`.
8. 调用 `UnityEngine.Debug.Log(...)`.

### 代码注解

- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[BroadPhaseSystem](BroadPhaseSystem.md), [FP](FP.md), [IslandSystem](IslandSystem.md), [NarrowPhaseSystem](NarrowPhaseSystem.md)

## Level6_SolverPipeline_DisposeClean

- 签名:

```csharp
public IEnumerator Level6_SolverPipeline_DisposeClean()
```

- 源码位置: [Tests/PlayMode/HeapCorruptionDiagnosticTests.cs:314](../Tests/PlayMode/HeapCorruptionDiagnosticTests.cs)
- 返回值: `IEnumerator`

### 入参

无

### 伪代码

1. 调用 `CreateWorld(...)`.
2. 调用 `AddCircle(...)`.
3. 调用 `BeginFrame(...)`.
4. 调用 `BroadPhaseSystem.Execute(...)`.
5. 调用 `NarrowPhaseSystem.Execute(...)`.
6. 调用 `IslandSystem.Execute(...)`.
7. 更新 `JobHandle solverHandle`.
8. 调用 `solverHandle.Complete(...)`.
9. 执行 `yield return null;`.
10. 调用 `UnityEngine.Debug.Log(...)`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[BroadPhaseSystem](BroadPhaseSystem.md), [FP](FP.md), [IslandSystem](IslandSystem.md), [NarrowPhaseSystem](NarrowPhaseSystem.md), [SolverPipeline](SolverPipeline.md)

## Level7_FullSingleStep_DisposeClean

- 签名:

```csharp
public IEnumerator Level7_FullSingleStep_DisposeClean()
```

- 源码位置: [Tests/PlayMode/HeapCorruptionDiagnosticTests.cs:340](../Tests/PlayMode/HeapCorruptionDiagnosticTests.cs)
- 返回值: `IEnumerator`

### 入参

无

### 伪代码

1. 调用 `CreateWorld(...)`.
2. 调用 `AddCircle(...)`.
3. 调用 `BeginFrame(...)`.
4. 调用 `PhysicsSystemGroup.Update(...)`.
5. 执行 `yield return null;`.
6. 调用 `UnityEngine.Debug.Log(...)`.

### 代码注解

- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[FP](FP.md), [PhysicsSystemGroup](PhysicsSystemGroup.md)

## Level8_MultipleSteps_DisposeClean

- 签名:

```csharp
public IEnumerator Level8_MultipleSteps_DisposeClean()
```

- 源码位置: [Tests/PlayMode/HeapCorruptionDiagnosticTests.cs:361](../Tests/PlayMode/HeapCorruptionDiagnosticTests.cs)
- 返回值: `IEnumerator`

### 入参

无

### 伪代码

1. 调用 `CreateWorld(...)`.
2. 调用 `AddCircle(...)`.
3. 更新 `FP dt`.
4. 循环处理 `for (int i = 0; i < 10; i++)`.
5. 调用 `_world.Step(...)`.
6. 执行 `yield return null;`.
7. 调用 `UnityEngine.Debug.Log(...)`.

### 代码注解

- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[FP](FP.md)

## Level9_A1_3Body_1Frame_DisposeClean

- 签名:

```csharp
public IEnumerator Level9_A1_3Body_1Frame_DisposeClean()
```

- 源码位置: [Tests/PlayMode/HeapCorruptionDiagnosticTests.cs:385](../Tests/PlayMode/HeapCorruptionDiagnosticTests.cs)
- 返回值: `IEnumerator`

### 入参

无

### 伪代码

1. 调用 `CreateWorld(...)`.
2. 调用 `AddCircle(...)`.
3. 调用 `AddCircle(...)`.
4. 调用 `AddCircle(...)`.
5. 调用 `_world.Step(...)`.
6. 执行 `yield return null;`.
7. 调用 `UnityEngine.Debug.Log(...)`.

### 代码注解

- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[FP](FP.md)

## Level9_A2_3Body_5Frames_DisposeClean

- 签名:

```csharp
public IEnumerator Level9_A2_3Body_5Frames_DisposeClean()
```

- 源码位置: [Tests/PlayMode/HeapCorruptionDiagnosticTests.cs:407](../Tests/PlayMode/HeapCorruptionDiagnosticTests.cs)
- 返回值: `IEnumerator`

### 入参

无

### 伪代码

1. 调用 `CreateWorld(...)`.
2. 调用 `AddCircle(...)`.
3. 调用 `AddCircle(...)`.
4. 调用 `AddCircle(...)`.
5. 更新 `FP dt`.
6. 循环处理 `for (int i = 0; i < 5; i++)`.
7. 调用 `_world.Step(...)`.
8. 执行 `yield return null;`.
9. 调用 `UnityEngine.Debug.Log(...)`.

### 代码注解

- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[FP](FP.md)

## Level9_A3_3Body_10Frames_DisposeClean

- 签名:

```csharp
public IEnumerator Level9_A3_3Body_10Frames_DisposeClean()
```

- 源码位置: [Tests/PlayMode/HeapCorruptionDiagnosticTests.cs:428](../Tests/PlayMode/HeapCorruptionDiagnosticTests.cs)
- 返回值: `IEnumerator`

### 入参

无

### 伪代码

1. 调用 `CreateWorld(...)`.
2. 调用 `AddCircle(...)`.
3. 调用 `AddCircle(...)`.
4. 调用 `AddCircle(...)`.
5. 更新 `FP dt`.
6. 循环处理 `for (int i = 0; i < 10; i++)`.
7. 调用 `_world.Step(...)`.
8. 执行 `yield return null;`.
9. 调用 `UnityEngine.Debug.Log(...)`.

### 代码注解

- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[FP](FP.md)

## Level9_A4_1Body_15Frames_DisposeClean

- 签名:

```csharp
public IEnumerator Level9_A4_1Body_15Frames_DisposeClean()
```

- 源码位置: [Tests/PlayMode/HeapCorruptionDiagnosticTests.cs:449](../Tests/PlayMode/HeapCorruptionDiagnosticTests.cs)
- 返回值: `IEnumerator`

### 入参

无

### 伪代码

1. 调用 `CreateWorld(...)`.
2. 调用 `AddCircle(...)`.
3. 更新 `FP dt`.
4. 循环处理 `for (int i = 0; i < 15; i++)`.
5. 调用 `_world.Step(...)`.
6. 执行 `yield return null;`.
7. 调用 `UnityEngine.Debug.Log(...)`.

### 代码注解

- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[FP](FP.md)

## Level9_A5_1Body_20Frames_DisposeClean

- 签名:

```csharp
public IEnumerator Level9_A5_1Body_20Frames_DisposeClean()
```

- 源码位置: [Tests/PlayMode/HeapCorruptionDiagnosticTests.cs:468](../Tests/PlayMode/HeapCorruptionDiagnosticTests.cs)
- 返回值: `IEnumerator`

### 入参

无

### 伪代码

1. 调用 `CreateWorld(...)`.
2. 调用 `AddCircle(...)`.
3. 更新 `FP dt`.
4. 循环处理 `for (int i = 0; i < 20; i++)`.
5. 调用 `_world.Step(...)`.
6. 执行 `yield return null;`.
7. 调用 `UnityEngine.Debug.Log(...)`.

### 代码注解

- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[FP](FP.md)

## Level9_A6_1Body_21Frames_DisposeClean

- 签名:

```csharp
public IEnumerator Level9_A6_1Body_21Frames_DisposeClean()
```

- 源码位置: [Tests/PlayMode/HeapCorruptionDiagnosticTests.cs:487](../Tests/PlayMode/HeapCorruptionDiagnosticTests.cs)
- 返回值: `IEnumerator`

### 入参

无

### 伪代码

1. 调用 `CreateWorld(...)`.
2. 调用 `AddCircle(...)`.
3. 更新 `FP dt`.
4. 循环处理 `for (int i = 0; i < 21; i++)`.
5. 调用 `_world.Step(...)`.
6. 执行 `yield return null;`.
7. 调用 `UnityEngine.Debug.Log(...)`.

### 代码注解

- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[FP](FP.md)

## Level9_A7_1Body_22Frames_DisposeClean

- 签名:

```csharp
public IEnumerator Level9_A7_1Body_22Frames_DisposeClean()
```

- 源码位置: [Tests/PlayMode/HeapCorruptionDiagnosticTests.cs:506](../Tests/PlayMode/HeapCorruptionDiagnosticTests.cs)
- 返回值: `IEnumerator`

### 入参

无

### 伪代码

1. 调用 `CreateWorld(...)`.
2. 调用 `AddCircle(...)`.
3. 更新 `FP dt`.
4. 循环处理 `for (int i = 0; i < 22; i++)`.
5. 调用 `_world.Step(...)`.
6. 执行 `yield return null;`.
7. 调用 `UnityEngine.Debug.Log(...)`.

### 代码注解

- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[FP](FP.md)

## Level9_A8_1Body_23Frames_DisposeClean

- 签名:

```csharp
public IEnumerator Level9_A8_1Body_23Frames_DisposeClean()
```

- 源码位置: [Tests/PlayMode/HeapCorruptionDiagnosticTests.cs:525](../Tests/PlayMode/HeapCorruptionDiagnosticTests.cs)
- 返回值: `IEnumerator`

### 入参

无

### 伪代码

1. 调用 `CreateWorld(...)`.
2. 调用 `AddCircle(...)`.
3. 更新 `FP dt`.
4. 循环处理 `for (int i = 0; i < 23; i++)`.
5. 调用 `_world.Step(...)`.
6. 执行 `yield return null;`.
7. 调用 `UnityEngine.Debug.Log(...)`.

### 代码注解

- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[FP](FP.md)

## Level9_A9_1Body_24Frames_DisposeClean

- 签名:

```csharp
public IEnumerator Level9_A9_1Body_24Frames_DisposeClean()
```

- 源码位置: [Tests/PlayMode/HeapCorruptionDiagnosticTests.cs:544](../Tests/PlayMode/HeapCorruptionDiagnosticTests.cs)
- 返回值: `IEnumerator`

### 入参

无

### 伪代码

1. 调用 `CreateWorld(...)`.
2. 调用 `AddCircle(...)`.
3. 更新 `FP dt`.
4. 循环处理 `for (int i = 0; i < 24; i++)`.
5. 调用 `_world.Step(...)`.
6. 执行 `yield return null;`.
7. 调用 `UnityEngine.Debug.Log(...)`.

### 代码注解

- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[FP](FP.md)

## Level9_A10_1Body_25Frames_DisposeClean

- 签名:

```csharp
public IEnumerator Level9_A10_1Body_25Frames_DisposeClean()
```

- 源码位置: [Tests/PlayMode/HeapCorruptionDiagnosticTests.cs:563](../Tests/PlayMode/HeapCorruptionDiagnosticTests.cs)
- 返回值: `IEnumerator`

### 入参

无

### 伪代码

1. 调用 `CreateWorld(...)`.
2. 调用 `AddCircle(...)`.
3. 更新 `FP dt`.
4. 循环处理 `for (int i = 0; i < 25; i++)`.
5. 调用 `_world.Step(...)`.
6. 执行 `yield return null;`.
7. 调用 `UnityEngine.Debug.Log(...)`.

### 代码注解

- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[FP](FP.md)

## Run20FramesThenBeginFrame21

- 签名:

```csharp
void Run20FramesThenBeginFrame21()
```

- 源码位置: [Tests/PlayMode/HeapCorruptionDiagnosticTests.cs:582](../Tests/PlayMode/HeapCorruptionDiagnosticTests.cs)
- 返回值: 无返回值

### 入参

无

### 伪代码

1. 更新 `FP dt`.
2. 循环处理 `for (int i = 0; i < 20; i++)`.
3. 调用 `_world.Step(...)`.
4. 调用 `_world.Settings.UpdateDerivedFields(...)`.
5. 调用 `_world.Profile.Reset(...)`.
6. 更新 `_world.ArchetypeCount`.
7. 更新 `_world.ArchetypesPtr`.
8. 更新 `int totalChunks`.
9. 更新 `int xfBitIndex`.
10. 循环处理 `for (int i = 0; i < _world.ArchetypeCount; i++)`.
11. 更新 `Archetype* arch`.
12. 如果满足 `arch->Signature.Has(xfBitIndex) && arch->CompanionSlotCount > 0`，进入条件分支。
13. 更新 `totalChunks +`.
14. 调用 `_world.RefitDirtyFlags.ResizeIfNeeded(...)`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[FP](FP.md)

## Frame21_BroadPhaseOnly_DisposeClean

- 签名:

```csharp
public IEnumerator Frame21_BroadPhaseOnly_DisposeClean()
```

- 源码位置: [Tests/PlayMode/HeapCorruptionDiagnosticTests.cs:613](../Tests/PlayMode/HeapCorruptionDiagnosticTests.cs)
- 返回值: `IEnumerator`

### 入参

无

### 伪代码

1. 调用 `CreateWorld(...)`.
2. 调用 `AddCircle(...)`.
3. 调用 `Run20FramesThenBeginFrame21(...)`.
4. 调用 `BroadPhaseSystem.Execute(...)`.
5. 执行 `yield return null;`.
6. 调用 `UnityEngine.Debug.Log(...)`.

### 代码注解

- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[BroadPhaseSystem](BroadPhaseSystem.md), [FP](FP.md)

## Frame21_NarrowPhase_DisposeClean

- 签名:

```csharp
public IEnumerator Frame21_NarrowPhase_DisposeClean()
```

- 源码位置: [Tests/PlayMode/HeapCorruptionDiagnosticTests.cs:629](../Tests/PlayMode/HeapCorruptionDiagnosticTests.cs)
- 返回值: `IEnumerator`

### 入参

无

### 伪代码

1. 调用 `CreateWorld(...)`.
2. 调用 `AddCircle(...)`.
3. 调用 `Run20FramesThenBeginFrame21(...)`.
4. 调用 `BroadPhaseSystem.Execute(...)`.
5. 调用 `NarrowPhaseSystem.Execute(...)`.
6. 执行 `yield return null;`.
7. 调用 `UnityEngine.Debug.Log(...)`.

### 代码注解

- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[BroadPhaseSystem](BroadPhaseSystem.md), [FP](FP.md), [NarrowPhaseSystem](NarrowPhaseSystem.md)

## Frame21_ZoneA_DisposeClean

- 签名:

```csharp
public IEnumerator Frame21_ZoneA_DisposeClean()
```

- 源码位置: [Tests/PlayMode/HeapCorruptionDiagnosticTests.cs:646](../Tests/PlayMode/HeapCorruptionDiagnosticTests.cs)
- 返回值: `IEnumerator`

### 入参

无

### 伪代码

1. 调用 `CreateWorld(...)`.
2. 调用 `AddCircle(...)`.
3. 调用 `Run20FramesThenBeginFrame21(...)`.
4. 调用 `BroadPhaseSystem.Execute(...)`.
5. 调用 `NarrowPhaseSystem.Execute(...)`.
6. 调用 `IslandSystem.Execute(...)`.
7. 执行 `yield return null;`.
8. 调用 `UnityEngine.Debug.Log(...)`.

### 代码注解

- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[BroadPhaseSystem](BroadPhaseSystem.md), [FP](FP.md), [Island](Island.md), [IslandSystem](IslandSystem.md), [NarrowPhaseSystem](NarrowPhaseSystem.md)

## Frame21_Solver_DisposeClean

- 签名:

```csharp
public IEnumerator Frame21_Solver_DisposeClean()
```

- 源码位置: [Tests/PlayMode/HeapCorruptionDiagnosticTests.cs:664](../Tests/PlayMode/HeapCorruptionDiagnosticTests.cs)
- 返回值: `IEnumerator`

### 入参

无

### 伪代码

1. 调用 `CreateWorld(...)`.
2. 调用 `AddCircle(...)`.
3. 调用 `Run20FramesThenBeginFrame21(...)`.
4. 调用 `BroadPhaseSystem.Execute(...)`.
5. 调用 `NarrowPhaseSystem.Execute(...)`.
6. 调用 `IslandSystem.Execute(...)`.
7. 更新 `JobHandle h`.
8. 调用 `h.Complete(...)`.
9. 执行 `yield return null;`.
10. 调用 `UnityEngine.Debug.Log(...)`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[BroadPhaseSystem](BroadPhaseSystem.md), [FP](FP.md), [IslandSystem](IslandSystem.md), [NarrowPhaseSystem](NarrowPhaseSystem.md), [SolverPipeline](SolverPipeline.md)

## Frame21_FullStep_DisposeClean

- 签名:

```csharp
public IEnumerator Frame21_FullStep_DisposeClean()
```

- 源码位置: [Tests/PlayMode/HeapCorruptionDiagnosticTests.cs:684](../Tests/PlayMode/HeapCorruptionDiagnosticTests.cs)
- 返回值: `IEnumerator`

### 入参

无

### 伪代码

1. 调用 `CreateWorld(...)`.
2. 调用 `AddCircle(...)`.
3. 调用 `Run20FramesThenBeginFrame21(...)`.
4. 调用 `PhysicsSystemGroup.Update(...)`.
5. 执行 `yield return null;`.
6. 调用 `UnityEngine.Debug.Log(...)`.

### 代码注解

- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[FP](FP.md), [PhysicsSystemGroup](PhysicsSystemGroup.md)

## Level9B_MultiBodyCollision_1Frame_DisposeClean

- 签名:

```csharp
public IEnumerator Level9B_MultiBodyCollision_1Frame_DisposeClean()
```

- 源码位置: [Tests/PlayMode/HeapCorruptionDiagnosticTests.cs:700](../Tests/PlayMode/HeapCorruptionDiagnosticTests.cs)
- 返回值: `IEnumerator`

### 入参

无

### 伪代码

1. 调用 `CreateWorld(...)`.
2. 调用 `AddCircle(...)`.
3. 调用 `AddCircle(...)`.
4. 调用 `AddCircle(...)`.
5. 调用 `_world.Step(...)`.
6. 执行 `yield return null;`.
7. 调用 `UnityEngine.Debug.Log(...)`.

### 代码注解

- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[FP](FP.md)

## Level9C_MultiBodyCollision_5Frames_DisposeClean

- 签名:

```csharp
public IEnumerator Level9C_MultiBodyCollision_5Frames_DisposeClean()
```

- 源码位置: [Tests/PlayMode/HeapCorruptionDiagnosticTests.cs:722](../Tests/PlayMode/HeapCorruptionDiagnosticTests.cs)
- 返回值: `IEnumerator`

### 入参

无

### 伪代码

1. 调用 `CreateWorld(...)`.
2. 调用 `AddCircle(...)`.
3. 调用 `AddCircle(...)`.
4. 调用 `AddCircle(...)`.
5. 更新 `FP dt`.
6. 循环处理 `for (int i = 0; i < 5; i++)`.
7. 调用 `_world.Step(...)`.
8. 执行 `yield return null;`.
9. 调用 `UnityEngine.Debug.Log(...)`.

### 代码注解

- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[FP](FP.md)

## Level9D_Collision_BroadPhaseOnly_DisposeClean

- 签名:

```csharp
public IEnumerator Level9D_Collision_BroadPhaseOnly_DisposeClean()
```

- 源码位置: [Tests/PlayMode/HeapCorruptionDiagnosticTests.cs:748](../Tests/PlayMode/HeapCorruptionDiagnosticTests.cs)
- 返回值: `IEnumerator`

### 入参

无

### 伪代码

1. 调用 `CreateWorld(...)`.
2. 调用 `AddCircle(...)`.
3. 调用 `AddCircle(...)`.
4. 调用 `AddCircle(...)`.
5. 调用 `BeginFrame(...)`.
6. 调用 `BroadPhaseSystem.Execute(...)`.
7. 执行 `yield return null;`.
8. 调用 `UnityEngine.Debug.Log(...)`.

### 代码注解

- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[BroadPhaseSystem](BroadPhaseSystem.md), [FP](FP.md)

## Level9E_Collision_NarrowPhase_DisposeClean

- 签名:

```csharp
public IEnumerator Level9E_Collision_NarrowPhase_DisposeClean()
```

- 源码位置: [Tests/PlayMode/HeapCorruptionDiagnosticTests.cs:771](../Tests/PlayMode/HeapCorruptionDiagnosticTests.cs)
- 返回值: `IEnumerator`

### 入参

无

### 伪代码

1. 调用 `CreateWorld(...)`.
2. 调用 `AddCircle(...)`.
3. 调用 `AddCircle(...)`.
4. 调用 `AddCircle(...)`.
5. 调用 `BeginFrame(...)`.
6. 调用 `BroadPhaseSystem.Execute(...)`.
7. 调用 `NarrowPhaseSystem.Execute(...)`.
8. 执行 `yield return null;`.
9. 调用 `UnityEngine.Debug.Log(...)`.

### 代码注解

- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[BroadPhaseSystem](BroadPhaseSystem.md), [FP](FP.md), [NarrowPhaseSystem](NarrowPhaseSystem.md)

## Level9F_Collision_ZoneA_DisposeClean

- 签名:

```csharp
public IEnumerator Level9F_Collision_ZoneA_DisposeClean()
```

- 源码位置: [Tests/PlayMode/HeapCorruptionDiagnosticTests.cs:790](../Tests/PlayMode/HeapCorruptionDiagnosticTests.cs)
- 返回值: `IEnumerator`

### 入参

无

### 伪代码

1. 调用 `CreateWorld(...)`.
2. 调用 `AddCircle(...)`.
3. 调用 `AddCircle(...)`.
4. 调用 `AddCircle(...)`.
5. 调用 `BeginFrame(...)`.
6. 调用 `BroadPhaseSystem.Execute(...)`.
7. 调用 `NarrowPhaseSystem.Execute(...)`.
8. 调用 `IslandSystem.Execute(...)`.
9. 执行 `yield return null;`.
10. 调用 `UnityEngine.Debug.Log(...)`.

### 代码注解

- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[BroadPhaseSystem](BroadPhaseSystem.md), [FP](FP.md), [IslandSystem](IslandSystem.md), [NarrowPhaseSystem](NarrowPhaseSystem.md)

## Level9G_Collision_Solver_DisposeClean

- 签名:

```csharp
public IEnumerator Level9G_Collision_Solver_DisposeClean()
```

- 源码位置: [Tests/PlayMode/HeapCorruptionDiagnosticTests.cs:810](../Tests/PlayMode/HeapCorruptionDiagnosticTests.cs)
- 返回值: `IEnumerator`

### 入参

无

### 伪代码

1. 调用 `CreateWorld(...)`.
2. 调用 `AddCircle(...)`.
3. 调用 `AddCircle(...)`.
4. 调用 `AddCircle(...)`.
5. 调用 `BeginFrame(...)`.
6. 调用 `BroadPhaseSystem.Execute(...)`.
7. 调用 `NarrowPhaseSystem.Execute(...)`.
8. 调用 `IslandSystem.Execute(...)`.
9. 更新 `JobHandle solverHandle`.
10. 调用 `solverHandle.Complete(...)`.
11. 执行 `yield return null;`.
12. 调用 `UnityEngine.Debug.Log(...)`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[BroadPhaseSystem](BroadPhaseSystem.md), [FP](FP.md), [IslandSystem](IslandSystem.md), [NarrowPhaseSystem](NarrowPhaseSystem.md), [SolverPipeline](SolverPipeline.md)

## Level9H_Collision_FullStep_DisposeClean

- 签名:

```csharp
public IEnumerator Level9H_Collision_FullStep_DisposeClean()
```

- 源码位置: [Tests/PlayMode/HeapCorruptionDiagnosticTests.cs:832](../Tests/PlayMode/HeapCorruptionDiagnosticTests.cs)
- 返回值: `IEnumerator`

### 入参

无

### 伪代码

1. 调用 `CreateWorld(...)`.
2. 调用 `AddCircle(...)`.
3. 调用 `AddCircle(...)`.
4. 调用 `AddCircle(...)`.
5. 调用 `BeginFrame(...)`.
6. 调用 `PhysicsSystemGroup.Update(...)`.
7. 执行 `yield return null;`.
8. 调用 `UnityEngine.Debug.Log(...)`.

### 代码注解

- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[FP](FP.md), [PhysicsSystemGroup](PhysicsSystemGroup.md)

## Level10_OriginalCrash_MultiBodyCollision30Frames

- 签名:

```csharp
public IEnumerator Level10_OriginalCrash_MultiBodyCollision30Frames()
```

- 源码位置: [Tests/PlayMode/HeapCorruptionDiagnosticTests.cs:850](../Tests/PlayMode/HeapCorruptionDiagnosticTests.cs)
- 返回值: `IEnumerator`

### 入参

无

### 伪代码

1. 调用 `CreateWorld(...)`.
2. 调用 `AddCircle(...)`.
3. 调用 `AddCircle(...)`.
4. 调用 `AddCircle(...)`.
5. 更新 `FP dt`.
6. 循环处理 `for (int i = 0; i < 30; i++)`.
7. 调用 `_world.Step(...)`.
8. 执行 `yield return null;`.
9. 调用 `UnityEngine.Debug.Log(...)`.

### 代码注解

- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[FP](FP.md)
