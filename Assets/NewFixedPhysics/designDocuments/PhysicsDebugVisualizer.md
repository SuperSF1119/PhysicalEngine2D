# PhysicsDebugVisualizer

## 开头综述

- 类型: `class`
- 命名空间: `CustomECS.Physics.Debug`
- 说明: 物理引擎可视化调试组件。挂载到任意 GameObject 上即可在 Play Mode 中 自动创建物理世界、添加测试刚体、执行物理步进, 并通过 Gizmos 渲染可视化信息。 功能: - 自动创建 [PhysicsWorld](PhysicsWorld.md) 并添加可配置数量的圆形刚体 - FixedUpdate 驱动物理步进 - Gizmos 渲染: 刚体圆形轮廓、速度箭头、[AABB](AABB.md) 包围盒、旋转方向线 - OnGUI 实时显示物理统计信息 (fps, body count, island count 等)
- 源码位置:
  - [Debug/PhysicsDebugVisualizer.cs:28](../Debug/PhysicsDebugVisualizer.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `settingsConfig` | [PhysicsSettingsConfig](PhysicsSettingsConfig.md) | 数据成员，供类型方法读取或更新。 |
| `gridCellSize` | int | 数据成员，供类型方法读取或更新。 |
| `gridW` | int | 数据成员，供类型方法读取或更新。 |
| `gridH` | int | 数据成员，供类型方法读取或更新。 |
| `circleCount` | int | 数据成员，供类型方法读取或更新。 |
| `circleRadius` | float | 数据成员，供类型方法读取或更新。 |
| `density` | float | 数据成员，供类型方法读取或更新。 |
| `spacing` | float | 数据成员，供类型方法读取或更新。 |
| `startHeight` | float | 数据成员，供类型方法读取或更新。 |
| `fixedDt` | float | 数据成员，供类型方法读取或更新。 |
| `enableCCD` | bool | 数据成员，供类型方法读取或更新。 |
| `enableSleep` | bool | 数据成员，供类型方法读取或更新。 |
| `showBodies` | bool | 数据成员，供类型方法读取或更新。 |
| `showVelocity` | bool | 数据成员，供类型方法读取或更新。 |
| `showAABB` | bool | 数据成员，供类型方法读取或更新。 |
| `showRotation` | bool | 数据成员，供类型方法读取或更新。 |
| `showStats` | bool | 数据成员，供类型方法读取或更新。 |
| `velocityScale` | float | 数据成员，供类型方法读取或更新。 |
| `bodyColor` | Color | 数据成员，供类型方法读取或更新。 |
| `velocityColor` | Color | 数据成员，供类型方法读取或更新。 |
| `aabbColor` | Color | 数据成员，供类型方法读取或更新。 |
| `rotationColor` | Color | 数据成员，供类型方法读取或更新。 |
| `sleepingColor` | Color | 数据成员，供类型方法读取或更新。 |
| `GridColor` | Color | 静态缓存或全局共享数据。 |
| `GridLineWidthPixels` | float | 常量配置或固定参数，在运行期不变。 |
| `_world` | [PhysicsWorld](PhysicsWorld.md) | 实例状态字段，由类内部方法读写。 |
| `_worldCreated` | bool | 实例状态字段，由类内部方法读写。 |
| `_trackedEntities` | List<EcsEntity> | 集合或缓冲容器，用于保存运行期数据。 |
| `_frameCount` | int | 实例状态字段，由类内部方法读写。 |
| `_statsUpdateTimer` | float | 实例状态字段，由类内部方法读写。 |
| `_statsText` | string | 实例状态字段，由类内部方法读写。 |
| `_guiStyle` | GUIStyle | 实例状态字段，由类内部方法读写。 |

### 方法参数总览

| 方法 | 参数 | 类型 | 注解 |
|---|---|---|---|
| [OnEnable](#onenable) | 无 | 无 | 无 |
| [OnDisable](#ondisable) | 无 | 无 | 无 |
| [FixedUpdate](#fixedupdate) | 无 | 无 | 无 |
| [OnDrawGizmos](#ondrawgizmos) | 无 | 无 | 无 |
| [OnGUI](#ongui) | 无 | 无 | 无 |
| [CreateWorld](#createworld) | 无 | 无 | 无 |
| [DestroyWorld](#destroyworld) | 无 | 无 | 无 |
| [SpawnTestBodies](#spawntestbodies) | 无 | 无 | 无 |
| [InitBodyCold](#initbodycold) | `entityIndex` | int | ECS 实体或实体索引，用于定位组件数据。 |
| [InitBodyCold](#initbodycold) | `bodyType` | [BodyType](BodyType.md) | 调用方传入的业务参数。 |
| [DrawBodyGizmos](#drawbodygizmos) | `entity` | EcsEntity | ECS 实体或实体索引，用于定位组件数据。 |
| [DrawGridBounds](#drawgridbounds) | 无 | 无 | 无 |
| [DrawGridLine](#drawgridline) | `a` | Vector3 | 调用方传入的业务参数。 |
| [DrawGridLine](#drawgridline) | `b` | Vector3 | 调用方传入的业务参数。 |
| [DrawCircle](#drawcircle) | `center` | Vector3 | 调用方传入的业务参数。 |
| [DrawCircle](#drawcircle) | `radius` | float | 调用方传入的业务参数。 |
| [DrawCircle](#drawcircle) | `segments` | int | 调用方传入的业务参数。 |
| [DrawArrowHead](#drawarrowhead) | `tip` | Vector3 | 调用方传入的业务参数。 |
| [DrawArrowHead](#drawarrowhead) | `direction` | Vector3 | 调用方传入的业务参数。 |
| [DrawArrowHead](#drawarrowhead) | `size` | float | 调用方传入的业务参数。 |
| [BuildStatsText](#buildstatstext) | 无 | 无 | 无 |

### 内部引用

[AABB](AABB.md), [BodyType](BodyType.md), [PhysicsSettingsConfig](PhysicsSettingsConfig.md), [PhysicsWorld](PhysicsWorld.md)

## OnEnable

- 签名:

```csharp
void OnEnable()
```

- 源码位置: [Debug/PhysicsDebugVisualizer.cs:112](../Debug/PhysicsDebugVisualizer.cs)
- 返回值: 无返回值

### 入参

无

### 伪代码

1. 调用 `CreateWorld(...)`.
2. 调用 `SpawnTestBodies(...)`.

### 代码注解

- 该语句依赖其他方法或子系统完成实际工作。

## OnDisable

- 签名:

```csharp
void OnDisable()
```

- 源码位置: [Debug/PhysicsDebugVisualizer.cs:121](../Debug/PhysicsDebugVisualizer.cs)
- 返回值: 无返回值

### 入参

无

### 伪代码

1. 调用 `DestroyWorld(...)`.

### 代码注解

- 该语句依赖其他方法或子系统完成实际工作。

## FixedUpdate

- 签名:

```csharp
void FixedUpdate()
```

- 源码位置: [Debug/PhysicsDebugVisualizer.cs:129](../Debug/PhysicsDebugVisualizer.cs)
- 返回值: 无返回值

### 入参

无

### 伪代码

1. 如果满足 `!_worldCreated`，进入条件分支。
2. 执行 `try`.
3. 调用 `_world.Step(...)`.
4. 执行 `_frameCount++;`.
5. 调用 `catch(...)`.
6. 调用 `UnityEngine.Debug.LogError(...)`.
7. 更新 `enabled`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[FP](FP.md)

## OnDrawGizmos

- 签名:

```csharp
void OnDrawGizmos()
```

- 源码位置: [Debug/PhysicsDebugVisualizer.cs:148](../Debug/PhysicsDebugVisualizer.cs)
- 返回值: 无返回值

### 入参

无

### 伪代码

1. 如果满足 `!_worldCreated || !Application.isPlaying`，进入条件分支。
2. 循环处理 `foreach (var entity in _trackedEntities)`.
3. 执行 `try`.
4. 调用 `DrawBodyGizmos(...)`.
5. 执行 `catch`.
6. 如果满足 `showAABB`，进入条件分支。
7. 调用 `DrawGridBounds(...)`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

## OnGUI

- 签名:

```csharp
void OnGUI()
```

- 源码位置: [Debug/PhysicsDebugVisualizer.cs:174](../Debug/PhysicsDebugVisualizer.cs)
- 返回值: 无返回值

### 入参

无

### 伪代码

1. 如果满足 `!showStats || !_worldCreated`，进入条件分支。
2. 如果满足 `_guiStyle == null`，进入条件分支。
3. 更新 `_guiStyle`.
4. 更新 `fontSize`.
5. 更新 `alignment`.
6. 更新 `richText`.
7. 更新 `padding`.
8. 更新 `_guiStyle.normal.textColor`.
9. 更新 `_statsUpdateTimer -`.
10. 如果满足 `_statsUpdateTimer <= 0f`，进入条件分支。
11. 更新 `_statsUpdateTimer`.
12. 更新 `_statsText`.
13. 调用 `GUI.Box(...)`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

## CreateWorld

- 签名:

```csharp
void CreateWorld()
```

- 源码位置: [Debug/PhysicsDebugVisualizer.cs:203](../Debug/PhysicsDebugVisualizer.cs)
- 返回值: 无返回值

### 入参

无

### 伪代码

1. 如果满足 `_worldCreated`，进入条件分支。
2. 执行 `PhysicsSettings settings;`.
3. 如果满足 `settingsConfig != null`，进入条件分支。
4. 更新 `settings`.
5. 执行 `else`.
6. 更新 `settings`.
7. 更新 `settings.GridCellSize`.
8. 更新 `settings.GridW`.
9. 更新 `settings.GridH`.
10. 更新 `settings.EnableContinuous`.
11. 更新 `settings.EnableSleep`.
12. 调用 `PhysicsWorld.CreateInPlace(...)`.
13. 更新 `_worldCreated`.
14. 调用 `_trackedEntities.Clear(...)`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[PhysicsSettings](PhysicsSettings.md), [PhysicsWorld](PhysicsWorld.md)

## DestroyWorld

- 签名:

```csharp
void DestroyWorld()
```

- 源码位置: [Debug/PhysicsDebugVisualizer.cs:235](../Debug/PhysicsDebugVisualizer.cs)
- 返回值: 无返回值

### 入参

无

### 伪代码

1. 如果满足 `!_worldCreated`，进入条件分支。
2. 执行 `try`.
3. 调用 `_world.Dispose(...)`.
4. 调用 `catch(...)`.
5. 调用 `UnityEngine.Debug.LogWarning(...)`.
6. 更新 `_worldCreated`.
7. 调用 `_trackedEntities.Clear(...)`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

## SpawnTestBodies

- 签名:

```csharp
void SpawnTestBodies()
```

- 源码位置: [Debug/PhysicsDebugVisualizer.cs:255](../Debug/PhysicsDebugVisualizer.cs)
- 返回值: 无返回值

### 入参

无

### 伪代码

1. 如果满足 `!_worldCreated`，进入条件分支。
2. 更新 `FP fpRadius`.
3. 更新 `FP fpDensity`.
4. 更新 `float totalWidth`.
5. 更新 `float startX`.
6. 循环处理 `for (int i = 0; i < circleCount; i++)`.
7. 更新 `float x`.
8. 更新 `FP posX`.
9. 更新 `FP posY`.
10. 更新 `var sig`.
11. 执行 `PhysTransform, PhysMotion, PhysMassProps, PhysForceAccum,`.
12. 调用 `ShapeMat_S0>(...)`.
13. 调用 `sig.Set(...)`.
14. 更新 `EcsEntity entity`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[BodyType](BodyType.md), [Circle](Circle.md), [CircleGeo_0](CircleGeo_0.md), [FP](FP.md), [IslandStore](IslandStore.md), [PhysBodyState](PhysBodyState.md), [PhysForceAccum](PhysForceAccum.md), [PhysMassProps](PhysMassProps.md), [PhysMotion](PhysMotion.md), [PhysTransform](PhysTransform.md), [ShapeBP](ShapeBP.md), [ShapeBPFlags](ShapeBPFlags.md), [ShapeBP_S0](ShapeBP_S0.md), [ShapeCold](ShapeCold.md), [ShapeCold_S0](ShapeCold_S0.md), [ShapeMat](ShapeMat.md), [ShapeMat_S0](ShapeMat_S0.md), [ShapeType](ShapeType.md)

## InitBodyCold

- 签名:

```csharp
void InitBodyCold(int entityIndex, BodyType bodyType)
```

- 源码位置: [Debug/PhysicsDebugVisualizer.cs:382](../Debug/PhysicsDebugVisualizer.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `entityIndex` | int | ECS 实体或实体索引，用于定位组件数据。 |
| `bodyType` | [BodyType](BodyType.md) | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `fixed (SideStoreBlock* bc`.
2. 更新 `((int*)bc->GetArrayRaw(BodyColdFields.IslandId))[entityIndex]`.
3. 更新 `((int*)bc->GetArrayRaw(BodyColdFields.IslandPrev))[entityIndex]`.
4. 更新 `((int*)bc->GetArrayRaw(BodyColdFields.IslandNext))[entityIndex]`.
5. 更新 `((int*)bc->GetArrayRaw(BodyColdFields.HeadContactKey))[entityIndex]`.
6. 更新 `((int*)bc->GetArrayRaw(BodyColdFields.HeadJointKey))[entityIndex]`.
7. 更新 `((int*)bc->GetArrayRaw(BodyColdFields.ContactCount))[entityIndex]`.
8. 更新 `((int*)bc->GetArrayRaw(BodyColdFields.JointCount))[entityIndex]`.
9. 更新 `((long*)bc->GetArrayRaw(BodyColdFields.LocalCenterX))[entityIndex]`.
10. 更新 `((long*)bc->GetArrayRaw(BodyColdFields.LocalCenterY))[entityIndex]`.
11. 更新 `((long*)bc->GetArrayRaw(BodyColdFields.SleepTime))[entityIndex]`.
12. 更新 `((long*)bc->GetArrayRaw(BodyColdFields.SleepThreshold))[entityIndex]`.
13. 更新 `((byte*)bc->GetArrayRaw(BodyColdFields.Flags))[entityIndex]`.
14. 更新 `((byte*)bc->GetArrayRaw(BodyColdFields.ColdBodyType))[entityIndex]`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[BodyColdFields](BodyColdFields.md), [BodyColdFlags](BodyColdFlags.md), [BodyType](BodyType.md), [IslandConstants](IslandConstants.md)

## DrawBodyGizmos

- 签名:

```csharp
void DrawBodyGizmos(EcsEntity entity)
```

- 源码位置: [Debug/PhysicsDebugVisualizer.cs:411](../Debug/PhysicsDebugVisualizer.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `entity` | EcsEntity | ECS 实体或实体索引，用于定位组件数据。 |

### 伪代码

1. 更新 `PhysTransform xf`.
2. 更新 `PhysMotion motion`.
3. 更新 `PhysBodyState state`.
4. 更新 `float px`.
5. 更新 `float py`.
6. 更新 `float rc`.
7. 更新 `float rs`.
8. 更新 `float vx`.
9. 更新 `float vy`.
10. 更新 `float halfW`.
11. 更新 `float halfH`.
12. 更新 `Vector3 pos`.
13. 如果满足 `showBodies`，进入条件分支。
14. 更新 `Gizmos.color`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[FP](FP.md), [PhysBodyState](PhysBodyState.md), [PhysMotion](PhysMotion.md), [PhysTransform](PhysTransform.md)

## DrawGridBounds

- 签名:

```csharp
void DrawGridBounds()
```

- 源码位置: [Debug/PhysicsDebugVisualizer.cs:470](../Debug/PhysicsDebugVisualizer.cs)
- 返回值: 无返回值

### 入参

无

### 伪代码

1. 更新 `float cellSize`.
2. 更新 `float w`.
3. 更新 `float h`.
4. 循环处理 `for (int x = 0; x <= _world.BroadPhase.GridW; x++)`.
5. 更新 `float px`.
6. 调用 `DrawGridLine(...)`.
7. 循环处理 `for (int y = 0; y <= _world.BroadPhase.GridH; y++)`.
8. 更新 `float py`.
9. 调用 `DrawGridLine(...)`.

### 代码注解

- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

## DrawGridLine

- 签名:

```csharp
static void DrawGridLine(Vector3 a, Vector3 b)
```

- 源码位置: [Debug/PhysicsDebugVisualizer.cs:492](../Debug/PhysicsDebugVisualizer.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `a` | Vector3 | 调用方传入的业务参数。 |
| `b` | Vector3 | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `Gizmos.color`.
2. 调用 `Gizmos.DrawLine(...)`.
3. 执行 `#if UNITY_EDITOR`.
4. 更新 `UnityEditor.Handles.color`.
5. 调用 `UnityEditor.Handles.DrawAAPolyLine(...)`.
6. 执行 `#endif`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

## DrawCircle

- 签名:

```csharp
static void DrawCircle(Vector3 center, float radius, int segments)
```

- 源码位置: [Debug/PhysicsDebugVisualizer.cs:503](../Debug/PhysicsDebugVisualizer.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `center` | Vector3 | 调用方传入的业务参数。 |
| `radius` | float | 调用方传入的业务参数。 |
| `segments` | int | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `float angleStep`.
2. 更新 `Vector3 prev`.
3. 循环处理 `for (int i = 1; i <= segments; i++)`.
4. 更新 `float a`.
5. 更新 `Vector3 next`.
6. 调用 `Mathf.Cos(...)`.
7. 调用 `Mathf.Sin(...)`.
8. 调用 `Gizmos.DrawLine(...)`.
9. 更新 `prev`.

### 代码注解

- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

## DrawArrowHead

- 签名:

```csharp
static void DrawArrowHead(Vector3 tip, Vector3 direction, float size)
```

- 源码位置: [Debug/PhysicsDebugVisualizer.cs:524](../Debug/PhysicsDebugVisualizer.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `tip` | Vector3 | 调用方传入的业务参数。 |
| `direction` | Vector3 | 调用方传入的业务参数。 |
| `size` | float | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `Vector3 right`.
2. 更新 `Vector3 left`.
3. 更新 `Vector3 rightPt`.
4. 调用 `Gizmos.DrawLine(...)`.
5. 调用 `Gizmos.DrawLine(...)`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

## BuildStatsText

- 签名:

```csharp
string BuildStatsText()
```

- 源码位置: [Debug/PhysicsDebugVisualizer.cs:539](../Debug/PhysicsDebugVisualizer.cs)
- 返回值: `string`

### 入参

无

### 伪代码

1. 如果满足 `!_worldCreated`，进入条件分支。
2. 更新 `int awakeIslands`.
3. 更新 `int solverBodies`.
4. 更新 `PhysicsSettings settings`.
5. 更新 `string firstBodyInfo`.
6. 如果满足 `_trackedEntities.Count > 0`，进入条件分支。
7. 执行 `try`.
8. 更新 `PhysTransform xf`.
9. 更新 `PhysMotion motion`.
10. 更新 `float py`.
11. 更新 `float vy`.
12. 更新 `firstBodyInfo`.
13. 更新 `catch { firstBodyInfo`.
14. 返回 `$"<b>Physics Debug Visualizer</b>\n" +`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[FP](FP.md), [IslandStore](IslandStore.md), [PhysMotion](PhysMotion.md), [PhysTransform](PhysTransform.md), [PhysicsSettings](PhysicsSettings.md)
