# HeapCorruptionDiagWindow

## 开头综述

- 类型: `class`
- 命名空间: `CustomECS.Physics.Debug.Editor`
- 说明: 堆腐蚀诊断窗口。提供按钮逐步执行物理管线各阶段, 每个按钮在执行后立即 Dispose, 验证该阶段是否引入堆腐蚀。 如果某个按钮点击后 Unity 崩溃, 则该步骤是堆腐蚀的来源。
- 源码位置:
  - [Debug/Editor/HeapCorruptionDiagWindow.cs:23](../Debug/Editor/HeapCorruptionDiagWindow.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `_scrollPos` | Vector2 | 实例状态字段，由类内部方法读写。 |
| `_lastResult` | string | 实例状态字段，由类内部方法读写。 |
| `_lastPassedLevel` | int | 实例状态字段，由类内部方法读写。 |

### 方法参数总览

| 方法 | 参数 | 类型 | 注解 |
|---|---|---|---|
| [ShowWindow](#showwindow) | 无 | 无 | 无 |
| [OnGUI](#ongui) | 无 | 无 | 无 |
| [MakeSettings](#makesettings) | 无 | 无 | 无 |
| [RunLevel0](#runlevel0) | 无 | 无 | 无 |
| [RunLevel1](#runlevel1) | 无 | 无 | 无 |
| [RunLevel2](#runlevel2) | 无 | 无 | 无 |
| [RunLevel3](#runlevel3) | 无 | 无 | 无 |
| [RunLevel4](#runlevel4) | 无 | 无 | 无 |
| [RunLevel5](#runlevel5) | 无 | 无 | 无 |
| [RunLevel6](#runlevel6) | 无 | 无 | 无 |
| [RunLevel7](#runlevel7) | 无 | 无 | 无 |
| [RunLevel8](#runlevel8) | 无 | 无 | 无 |
| [RunLevel9](#runlevel9) | 无 | 无 | 无 |
| [RunFrameCount](#runframecount) | `frameCount` | int | 数量、容量或边界参数。 |
| [Create21stFrameWorld](#create21stframeworld) | 无 | 无 | 无 |
| [Run21stFrame_BroadPhase](#run21stframe-broadphase) | 无 | 无 | 无 |
| [Run21stFrame_NarrowPhase](#run21stframe-narrowphase) | 无 | 无 | 无 |
| [Run21stFrame_Island](#run21stframe-island) | 无 | 无 | 无 |
| [Run21stFrame_Solver](#run21stframe-solver) | 无 | 无 | 无 |
| [Run21stFrame_Full](#run21stframe-full) | 无 | 无 | 无 |
| [RunAllSequential](#runallsequential) | 无 | 无 | 无 |
| [Pass](#pass) | `level` | int | 调用方传入的业务参数。 |
| [Pass](#pass) | `desc` | string | 调用方传入的业务参数。 |
| [Fail](#fail) | `level` | int | 调用方传入的业务参数。 |
| [Fail](#fail) | `e` | Exception | 调用方传入的业务参数。 |

### 内部引用

[PhysicsSettings](PhysicsSettings.md), [PhysicsWorld](PhysicsWorld.md)

## ShowWindow

- 签名:

```csharp
static void ShowWindow()
```

- 源码位置: [Debug/Editor/HeapCorruptionDiagWindow.cs:27](../Debug/Editor/HeapCorruptionDiagWindow.cs)
- 返回值: 无返回值

### 入参

无

### 伪代码

1. 更新 `var win`.
2. 更新 `win.minSize`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

## OnGUI

- 签名:

```csharp
void OnGUI()
```

- 源码位置: [Debug/Editor/HeapCorruptionDiagWindow.cs:37](../Debug/Editor/HeapCorruptionDiagWindow.cs)
- 返回值: 无返回值

### 入参

无

### 伪代码

1. 更新 `_scrollPos`.
2. 调用 `EditorGUILayout.LabelField(...)`.
3. 调用 `EditorGUILayout.HelpBox(...)`.
4. 执行 `"每个按钮执行到指定管线步骤后立即 Dispose。\n" +`.
5. 执行 `"如果点击后 Unity 崩溃, 则该步骤引入了堆腐蚀。\n" +`.
6. 执行 `"请从 Level 0 开始依次点击。", MessageType.Info);`.
7. 调用 `EditorGUILayout.Space(...)`.
8. 调用 `EditorGUILayout.LabelField(...)`.
9. 调用 `_lastResult.Contains(...)`.
10. 调用 `EditorGUILayout.LabelField(...)`.
11. 调用 `EditorGUILayout.Space(...)`.
12. 调用 `EditorGUILayout.LabelField(...)`.
13. 如果满足 `GUILayout.Button("Level 0: 空世界 Create + Dispose (无 Body, 无 Step)", GUILayout.Height(30))`，进入条件分支。
14. 调用 `RunLevel0(...)`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[Island](Island.md), [IslandSystem](IslandSystem.md)

## MakeSettings

- 签名:

```csharp
static PhysicsSettings MakeSettings()
```

- 源码位置: [Debug/Editor/HeapCorruptionDiagWindow.cs:137](../Debug/Editor/HeapCorruptionDiagWindow.cs)
- 返回值: `[PhysicsSettings](PhysicsSettings.md)`

### 入参

无

### 伪代码

1. 更新 `PhysicsSettings settings`.
2. 更新 `settings.GridCellSize`.
3. 更新 `settings.GridW`.
4. 更新 `settings.GridH`.
5. 更新 `settings.EnableContinuous`.
6. 更新 `settings.EnableSleep`.
7. 返回 `settings`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[PhysicsSettings](PhysicsSettings.md)

## RunLevel0

- 签名:

```csharp
void RunLevel0()
```

- 源码位置: [Debug/Editor/HeapCorruptionDiagWindow.cs:155](../Debug/Editor/HeapCorruptionDiagWindow.cs)
- 返回值: 无返回值

### 入参

无

### 伪代码

1. 更新 `PhysicsWorld world`.
2. 调用 `PhysicsWorld.CreateInPlace(...)`.
3. 调用 `world.Dispose(...)`.
4. 调用 `Pass(...)`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[PhysicsWorld](PhysicsWorld.md)

## RunLevel1

- 签名:

```csharp
void RunLevel1()
```

- 源码位置: [Debug/Editor/HeapCorruptionDiagWindow.cs:163](../Debug/Editor/HeapCorruptionDiagWindow.cs)
- 返回值: 无返回值

### 入参

无

### 伪代码

1. 更新 `PhysicsWorld world`.
2. 调用 `PhysicsWorld.CreateInPlace(...)`.
3. 调用 `PhysicsPipelineTestWorld.AddDynamicCircle(...)`.
4. 执行 `ref world, FP.Zero, (FP)5, FP.One, FP.One,`.
5. 执行 `FVector2.Zero, FP.Zero, FP.One);`.
6. 调用 `world.Dispose(...)`.
7. 调用 `Pass(...)`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[FP](FP.md), [FVector2](FVector2.md), [PhysicsPipelineTestWorld](PhysicsPipelineTestWorld.md), [PhysicsWorld](PhysicsWorld.md)

## RunLevel2

- 签名:

```csharp
void RunLevel2()
```

- 源码位置: [Debug/Editor/HeapCorruptionDiagWindow.cs:174](../Debug/Editor/HeapCorruptionDiagWindow.cs)
- 返回值: 无返回值

### 入参

无

### 伪代码

1. 更新 `PhysicsWorld world`.
2. 调用 `PhysicsWorld.CreateInPlace(...)`.
3. 调用 `PhysicsPipelineTestWorld.AddDynamicCircle(...)`.
4. 执行 `ref world, FP.Zero, (FP)5, FP.One, FP.One,`.
5. 执行 `FVector2.Zero, FP.Zero, FP.One);`.
6. 调用 `PhysicsPipelineTestWorld.BeginFrame(...)`.
7. 调用 `world.Dispose(...)`.
8. 调用 `Pass(...)`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[FP](FP.md), [FVector2](FVector2.md), [PhysicsPipelineTestWorld](PhysicsPipelineTestWorld.md), [PhysicsWorld](PhysicsWorld.md)

## RunLevel3

- 签名:

```csharp
void RunLevel3()
```

- 源码位置: [Debug/Editor/HeapCorruptionDiagWindow.cs:186](../Debug/Editor/HeapCorruptionDiagWindow.cs)
- 返回值: 无返回值

### 入参

无

### 伪代码

1. 更新 `PhysicsWorld world`.
2. 调用 `PhysicsWorld.CreateInPlace(...)`.
3. 调用 `PhysicsPipelineTestWorld.AddDynamicCircle(...)`.
4. 执行 `ref world, FP.Zero, (FP)5, FP.One, FP.One,`.
5. 执行 `FVector2.Zero, FP.Zero, FP.One);`.
6. 调用 `PhysicsPipelineTestWorld.BeginFrame(...)`.
7. 调用 `BroadPhaseSystem.Execute(...)`.
8. 调用 `world.Dispose(...)`.
9. 调用 `Pass(...)`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[BroadPhaseSystem](BroadPhaseSystem.md), [FP](FP.md), [FVector2](FVector2.md), [PhysicsPipelineTestWorld](PhysicsPipelineTestWorld.md), [PhysicsWorld](PhysicsWorld.md)

## RunLevel4

- 签名:

```csharp
void RunLevel4()
```

- 源码位置: [Debug/Editor/HeapCorruptionDiagWindow.cs:199](../Debug/Editor/HeapCorruptionDiagWindow.cs)
- 返回值: 无返回值

### 入参

无

### 伪代码

1. 更新 `PhysicsWorld world`.
2. 调用 `PhysicsWorld.CreateInPlace(...)`.
3. 调用 `PhysicsPipelineTestWorld.AddDynamicCircle(...)`.
4. 执行 `ref world, FP.Zero, (FP)5, FP.One, FP.One,`.
5. 执行 `FVector2.Zero, FP.Zero, FP.One);`.
6. 调用 `PhysicsPipelineTestWorld.BeginFrame(...)`.
7. 调用 `BroadPhaseSystem.Execute(...)`.
8. 调用 `NarrowPhaseSystem.Execute(...)`.
9. 调用 `world.Dispose(...)`.
10. 调用 `Pass(...)`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[BroadPhaseSystem](BroadPhaseSystem.md), [FP](FP.md), [FVector2](FVector2.md), [NarrowPhaseSystem](NarrowPhaseSystem.md), [PhysicsPipelineTestWorld](PhysicsPipelineTestWorld.md), [PhysicsWorld](PhysicsWorld.md)

## RunLevel5

- 签名:

```csharp
void RunLevel5()
```

- 源码位置: [Debug/Editor/HeapCorruptionDiagWindow.cs:213](../Debug/Editor/HeapCorruptionDiagWindow.cs)
- 返回值: 无返回值

### 入参

无

### 伪代码

1. 更新 `PhysicsWorld world`.
2. 调用 `PhysicsWorld.CreateInPlace(...)`.
3. 调用 `PhysicsPipelineTestWorld.AddDynamicCircle(...)`.
4. 执行 `ref world, FP.Zero, (FP)5, FP.One, FP.One,`.
5. 执行 `FVector2.Zero, FP.Zero, FP.One);`.
6. 调用 `PhysicsPipelineTestWorld.BeginFrame(...)`.
7. 调用 `BroadPhaseSystem.Execute(...)`.
8. 调用 `NarrowPhaseSystem.Execute(...)`.
9. 调用 `IslandSystem.Execute(...)`.
10. 调用 `world.Dispose(...)`.
11. 调用 `Pass(...)`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[BroadPhaseSystem](BroadPhaseSystem.md), [FP](FP.md), [FVector2](FVector2.md), [IslandSystem](IslandSystem.md), [NarrowPhaseSystem](NarrowPhaseSystem.md), [PhysicsPipelineTestWorld](PhysicsPipelineTestWorld.md), [PhysicsWorld](PhysicsWorld.md)

## RunLevel6

- 签名:

```csharp
void RunLevel6()
```

- 源码位置: [Debug/Editor/HeapCorruptionDiagWindow.cs:228](../Debug/Editor/HeapCorruptionDiagWindow.cs)
- 返回值: 无返回值

### 入参

无

### 伪代码

1. 更新 `PhysicsWorld world`.
2. 调用 `PhysicsWorld.CreateInPlace(...)`.
3. 调用 `PhysicsPipelineTestWorld.AddDynamicCircle(...)`.
4. 执行 `ref world, FP.Zero, (FP)5, FP.One, FP.One,`.
5. 执行 `FVector2.Zero, FP.Zero, FP.One);`.
6. 调用 `PhysicsPipelineTestWorld.BeginFrame(...)`.
7. 调用 `BroadPhaseSystem.Execute(...)`.
8. 调用 `NarrowPhaseSystem.Execute(...)`.
9. 调用 `IslandSystem.Execute(...)`.
10. 更新 `JobHandle solverHandle`.
11. 调用 `solverHandle.Complete(...)`.
12. 调用 `world.Dispose(...)`.
13. 调用 `Pass(...)`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[BroadPhaseSystem](BroadPhaseSystem.md), [FP](FP.md), [FVector2](FVector2.md), [IslandSystem](IslandSystem.md), [NarrowPhaseSystem](NarrowPhaseSystem.md), [PhysicsPipelineTestWorld](PhysicsPipelineTestWorld.md), [PhysicsWorld](PhysicsWorld.md), [SolverPipeline](SolverPipeline.md)

## RunLevel7

- 签名:

```csharp
void RunLevel7()
```

- 源码位置: [Debug/Editor/HeapCorruptionDiagWindow.cs:245](../Debug/Editor/HeapCorruptionDiagWindow.cs)
- 返回值: 无返回值

### 入参

无

### 伪代码

1. 更新 `PhysicsWorld world`.
2. 调用 `PhysicsWorld.CreateInPlace(...)`.
3. 调用 `PhysicsPipelineTestWorld.AddDynamicCircle(...)`.
4. 执行 `ref world, FP.Zero, (FP)5, FP.One, FP.One,`.
5. 执行 `FVector2.Zero, FP.Zero, FP.One);`.
6. 调用 `PhysicsPipelineTestWorld.BeginFrame(...)`.
7. 调用 `PhysicsSystemGroup.Update(...)`.
8. 调用 `world.Dispose(...)`.
9. 调用 `Pass(...)`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[FP](FP.md), [FVector2](FVector2.md), [PhysicsPipelineTestWorld](PhysicsPipelineTestWorld.md), [PhysicsSystemGroup](PhysicsSystemGroup.md), [PhysicsWorld](PhysicsWorld.md)

## RunLevel8

- 签名:

```csharp
void RunLevel8()
```

- 源码位置: [Debug/Editor/HeapCorruptionDiagWindow.cs:258](../Debug/Editor/HeapCorruptionDiagWindow.cs)
- 返回值: 无返回值

### 入参

无

### 伪代码

1. 更新 `PhysicsWorld world`.
2. 调用 `PhysicsWorld.CreateInPlace(...)`.
3. 调用 `PhysicsPipelineTestWorld.AddDynamicCircle(...)`.
4. 执行 `ref world, FP.Zero, (FP)5, FP.One, FP.One,`.
5. 执行 `FVector2.Zero, FP.Zero, FP.One);`.
6. 更新 `FP dt`.
7. 循环处理 `for (int i = 0; i < 10; i++)`.
8. 调用 `world.Step(...)`.
9. 调用 `world.Dispose(...)`.
10. 调用 `Pass(...)`.

### 代码注解

- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[FP](FP.md), [FVector2](FVector2.md), [PhysicsPipelineTestWorld](PhysicsPipelineTestWorld.md), [PhysicsWorld](PhysicsWorld.md)

## RunLevel9

- 签名:

```csharp
void RunLevel9()
```

- 源码位置: [Debug/Editor/HeapCorruptionDiagWindow.cs:272](../Debug/Editor/HeapCorruptionDiagWindow.cs)
- 返回值: 无返回值

### 入参

无

### 伪代码

1. 更新 `PhysicsWorld world`.
2. 调用 `PhysicsWorld.CreateInPlace(...)`.
3. 调用 `PhysicsPipelineTestWorld.AddDynamicCircle(...)`.
4. 执行 `ref world, (FP)(-1), (FP)5, FP.One, FP.One,`.
5. 执行 `FVector2.Zero, FP.Zero, FP.One);`.
6. 调用 `PhysicsPipelineTestWorld.AddDynamicCircle(...)`.
7. 执行 `ref world, (FP)1, (FP)5, FP.One, FP.One,`.
8. 执行 `FVector2.Zero, FP.Zero, FP.One);`.
9. 调用 `PhysicsPipelineTestWorld.AddDynamicCircle(...)`.
10. 执行 `ref world, FP.Zero, (FP)8, FP.One, FP.One,`.
11. 执行 `FVector2.Zero, FP.Zero, FP.One);`.
12. 更新 `FP dt`.
13. 循环处理 `for (int i = 0; i < 30; i++)`.
14. 调用 `world.Step(...)`.

### 代码注解

- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[FP](FP.md), [FVector2](FVector2.md), [PhysicsPipelineTestWorld](PhysicsPipelineTestWorld.md), [PhysicsWorld](PhysicsWorld.md)

## RunFrameCount

- 签名:

```csharp
void RunFrameCount(int frameCount)
```

- 源码位置: [Debug/Editor/HeapCorruptionDiagWindow.cs:292](../Debug/Editor/HeapCorruptionDiagWindow.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `frameCount` | int | 数量、容量或边界参数。 |

### 伪代码

1. 更新 `PhysicsWorld world`.
2. 调用 `PhysicsWorld.CreateInPlace(...)`.
3. 调用 `PhysicsPipelineTestWorld.AddDynamicCircle(...)`.
4. 执行 `ref world, FP.Zero, (FP)5, FP.One, FP.One,`.
5. 执行 `FVector2.Zero, FP.Zero, FP.One);`.
6. 更新 `FP dt`.
7. 循环处理 `for (int i = 0; i < frameCount; i++)`.
8. 调用 `world.Step(...)`.
9. 调用 `world.Dispose(...)`.
10. 调用 `Pass(...)`.

### 代码注解

- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[FP](FP.md), [FVector2](FVector2.md), [PhysicsPipelineTestWorld](PhysicsPipelineTestWorld.md), [PhysicsWorld](PhysicsWorld.md)

## Create21stFrameWorld

- 签名:

```csharp
PhysicsWorld Create21stFrameWorld()
```

- 源码位置: [Debug/Editor/HeapCorruptionDiagWindow.cs:309](../Debug/Editor/HeapCorruptionDiagWindow.cs)
- 返回值: `[PhysicsWorld](PhysicsWorld.md)`

### 入参

无

### 伪代码

1. 更新 `PhysicsWorld world`.
2. 调用 `PhysicsWorld.CreateInPlace(...)`.
3. 调用 `PhysicsPipelineTestWorld.AddDynamicCircle(...)`.
4. 执行 `ref world, FP.Zero, (FP)5, FP.One, FP.One,`.
5. 执行 `FVector2.Zero, FP.Zero, FP.One);`.
6. 更新 `FP dt`.
7. 循环处理 `for (int i = 0; i < 20; i++)`.
8. 调用 `world.Step(...)`.
9. 调用 `world.Settings.UpdateDerivedFields(...)`.
10. 调用 `world.Profile.Reset(...)`.
11. 更新 `world.ArchetypeCount`.
12. 更新 `world.ArchetypesPtr`.
13. 更新 `int totalChunks`.
14. 调用 `world.RefitDirtyFlags.ResizeIfNeeded(...)`.

### 代码注解

- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[FP](FP.md), [FVector2](FVector2.md), [PhysicsPipelineTestWorld](PhysicsPipelineTestWorld.md), [PhysicsWorld](PhysicsWorld.md)

## Run21stFrame_BroadPhase

- 签名:

```csharp
void Run21stFrame_BroadPhase()
```

- 源码位置: [Debug/Editor/HeapCorruptionDiagWindow.cs:333](../Debug/Editor/HeapCorruptionDiagWindow.cs)
- 返回值: 无返回值

### 入参

无

### 伪代码

1. 更新 `PhysicsWorld world`.
2. 调用 `BroadPhaseSystem.Execute(...)`.
3. 调用 `world.Dispose(...)`.
4. 调用 `Pass(...)`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[BroadPhaseSystem](BroadPhaseSystem.md), [PhysicsWorld](PhysicsWorld.md)

## Run21stFrame_NarrowPhase

- 签名:

```csharp
void Run21stFrame_NarrowPhase()
```

- 源码位置: [Debug/Editor/HeapCorruptionDiagWindow.cs:341](../Debug/Editor/HeapCorruptionDiagWindow.cs)
- 返回值: 无返回值

### 入参

无

### 伪代码

1. 更新 `PhysicsWorld world`.
2. 调用 `BroadPhaseSystem.Execute(...)`.
3. 调用 `NarrowPhaseSystem.Execute(...)`.
4. 调用 `world.Dispose(...)`.
5. 调用 `Pass(...)`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[BroadPhaseSystem](BroadPhaseSystem.md), [NarrowPhaseSystem](NarrowPhaseSystem.md), [PhysicsWorld](PhysicsWorld.md)

## Run21stFrame_Island

- 签名:

```csharp
void Run21stFrame_Island()
```

- 源码位置: [Debug/Editor/HeapCorruptionDiagWindow.cs:350](../Debug/Editor/HeapCorruptionDiagWindow.cs)
- 返回值: 无返回值

### 入参

无

### 伪代码

1. 更新 `PhysicsWorld world`.
2. 调用 `BroadPhaseSystem.Execute(...)`.
3. 调用 `NarrowPhaseSystem.Execute(...)`.
4. 调用 `IslandSystem.Execute(...)`.
5. 调用 `world.Dispose(...)`.
6. 调用 `Pass(...)`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[BroadPhaseSystem](BroadPhaseSystem.md), [Island](Island.md), [IslandSystem](IslandSystem.md), [NarrowPhaseSystem](NarrowPhaseSystem.md), [PhysicsWorld](PhysicsWorld.md)

## Run21stFrame_Solver

- 签名:

```csharp
void Run21stFrame_Solver()
```

- 源码位置: [Debug/Editor/HeapCorruptionDiagWindow.cs:360](../Debug/Editor/HeapCorruptionDiagWindow.cs)
- 返回值: 无返回值

### 入参

无

### 伪代码

1. 更新 `PhysicsWorld world`.
2. 调用 `BroadPhaseSystem.Execute(...)`.
3. 调用 `NarrowPhaseSystem.Execute(...)`.
4. 调用 `IslandSystem.Execute(...)`.
5. 更新 `JobHandle h`.
6. 调用 `h.Complete(...)`.
7. 调用 `world.Dispose(...)`.
8. 调用 `Pass(...)`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[BroadPhaseSystem](BroadPhaseSystem.md), [IslandSystem](IslandSystem.md), [NarrowPhaseSystem](NarrowPhaseSystem.md), [PhysicsWorld](PhysicsWorld.md), [SolverPipeline](SolverPipeline.md)

## Run21stFrame_Full

- 签名:

```csharp
void Run21stFrame_Full()
```

- 源码位置: [Debug/Editor/HeapCorruptionDiagWindow.cs:372](../Debug/Editor/HeapCorruptionDiagWindow.cs)
- 返回值: 无返回值

### 入参

无

### 伪代码

1. 更新 `PhysicsWorld world`.
2. 调用 `PhysicsSystemGroup.Update(...)`.
3. 调用 `world.Dispose(...)`.
4. 调用 `Pass(...)`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[PhysicsSystemGroup](PhysicsSystemGroup.md), [PhysicsWorld](PhysicsWorld.md)

## RunAllSequential

- 签名:

```csharp
void RunAllSequential()
```

- 源码位置: [Debug/Editor/HeapCorruptionDiagWindow.cs:380](../Debug/Editor/HeapCorruptionDiagWindow.cs)
- 返回值: 无返回值

### 入参

无

### 伪代码

1. 更新 `_lastPassedLevel`.
2. 更新 `_lastResult`.
3. 调用 `Repaint(...)`.
4. 调用 `RunLevel0(...)`.
5. 调用 `RunLevel1(...)`.
6. 调用 `RunLevel2(...)`.
7. 调用 `RunLevel3(...)`.
8. 调用 `RunLevel4(...)`.
9. 调用 `RunLevel5(...)`.
10. 调用 `RunLevel6(...)`.
11. 调用 `RunLevel7(...)`.
12. 调用 `RunLevel8(...)`.
13. 调用 `RunLevel9(...)`.
14. 更新 `_lastResult`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

## Pass

- 签名:

```csharp
void Pass(int level, string desc)
```

- 源码位置: [Debug/Editor/HeapCorruptionDiagWindow.cs:404](../Debug/Editor/HeapCorruptionDiagWindow.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `level` | int | 调用方传入的业务参数。 |
| `desc` | string | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `_lastPassedLevel`.
2. 更新 `_lastResult`.
3. 调用 `UnityEngine.Debug.Log(...)`.
4. 调用 `Repaint(...)`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

## Fail

- 签名:

```csharp
void Fail(int level, Exception e)
```

- 源码位置: [Debug/Editor/HeapCorruptionDiagWindow.cs:412](../Debug/Editor/HeapCorruptionDiagWindow.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `level` | int | 调用方传入的业务参数。 |
| `e` | Exception | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `_lastResult`.
2. 调用 `UnityEngine.Debug.LogError(...)`.
3. 调用 `Repaint(...)`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
