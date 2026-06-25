# PhysicsPlayModeVisualTests

## 开头综述

- 类型: `class`
- 命名空间: `CustomECS.Physics.PlayModeTests`
- 说明: Play Mode 可视化物理测试类。每个 [UnityTest] 方法创建临时场景, 生成圆形 LineRenderer 跟随物理刚体运动, 多帧步进后验证结果。 [PhysicsWorld](PhysicsWorld.md) 通过 CreateInPlace 原地初始化在 class 字段上, Schema* 指针始终指向自身字段地址, 无需非托管堆分配。 测试结束后自动清理所有 GameObject 和 [PhysicsWorld](PhysicsWorld.md) 资源。
- 源码位置:
  - [Tests/PlayMode/PhysicsPlayModeVisualTests.cs:27](../Tests/PlayMode/PhysicsPlayModeVisualTests.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `_world` | [PhysicsWorld](PhysicsWorld.md) | 实例状态字段，由类内部方法读写。 |
| `_worldCreated` | bool | [PhysicsWorld](PhysicsWorld.md) 实例 (class 字段地址稳定)。 通过 CreateInPlace 原地初始化, Schema* 直接指向此字段内的 Schema 成员。 |
| `_entities` | List<EcsEntity> | 集合或缓冲容器，用于保存运行期数据。 |
| `_visuals` | List<GameObject> | 集合或缓冲容器，用于保存运行期数据。 |
| `_camera` | Camera | 实例状态字段，由类内部方法读写。 |
| `TestDt` | [FP](FP.md) | 静态缓存或全局共享数据。 |

### 方法参数总览

| 方法 | 参数 | 类型 | 注解 |
|---|---|---|---|
| [SetUp](#setup) | 无 | 无 | 无 |
| [TearDown](#teardown) | 无 | 无 | 无 |
| [Visual_SingleCircle_FallsUnderGravity](#visual-singlecircle-fallsundergravity) | 无 | 无 | 无 |
| [Visual_ThreeCircles_FallIndependently](#visual-threecircles-fallindependently) | 无 | 无 | 无 |
| [Visual_TwoCircles_ApartNoCollision](#visual-twocircles-apartnocollision) | 无 | 无 | 无 |
| [CreatePhysicsWorld](#createphysicsworld) | 无 | 无 | 无 |
| [AddCircleBody](#addcirclebody) | `posX` | [FP](FP.md) | 调用方传入的业务参数。 |
| [AddCircleBody](#addcirclebody) | `posY` | [FP](FP.md) | 调用方传入的业务参数。 |
| [AddCircleBody](#addcirclebody) | `radius` | [FP](FP.md) | 调用方传入的业务参数。 |
| [AddCircleBody](#addcirclebody) | `color` | Color | 调用方传入的业务参数。 |
| [InitBodyCold](#initbodycold) | `world` | [PhysicsWorld](PhysicsWorld.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [InitBodyCold](#initbodycold) | `entityIndex` | int | ECS 实体或实体索引，用于定位组件数据。 |
| [InitBodyCold](#initbodycold) | `bodyType` | [BodyType](BodyType.md) | 调用方传入的业务参数。 |
| [StepAndSync](#stepandsync) | 无 | 无 | 无 |
| [CreateCircleVisual](#createcirclevisual) | `x` | float | 调用方传入的业务参数。 |
| [CreateCircleVisual](#createcirclevisual) | `y` | float | 调用方传入的业务参数。 |
| [CreateCircleVisual](#createcirclevisual) | `radius` | float | 调用方传入的业务参数。 |
| [CreateCircleVisual](#createcirclevisual) | `color` | Color | 调用方传入的业务参数。 |
| [CreateCircleVisual](#createcirclevisual) | `name` | string | 调用方传入的业务参数。 |

### 内部引用

[BodyType](BodyType.md), [FP](FP.md), [PhysicsWorld](PhysicsWorld.md)

## SetUp

- 签名:

```csharp
public void SetUp()
```

- 源码位置: [Tests/PlayMode/PhysicsPlayModeVisualTests.cs:40](../Tests/PlayMode/PhysicsPlayModeVisualTests.cs)
- 返回值: 无返回值

### 入参

无

### 伪代码

1. 调用 `_entities.Clear(...)`.
2. 调用 `_visuals.Clear(...)`.
3. 更新 `_worldCreated`.
4. 更新 `var camObj`.
5. 更新 `_camera`.
6. 更新 `_camera.orthographic`.
7. 更新 `_camera.orthographicSize`.
8. 更新 `_camera.transform.position`.
9. 更新 `_camera.backgroundColor`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

## TearDown

- 签名:

```csharp
public void TearDown()
```

- 源码位置: [Tests/PlayMode/PhysicsPlayModeVisualTests.cs:58](../Tests/PlayMode/PhysicsPlayModeVisualTests.cs)
- 返回值: 无返回值

### 入参

无

### 伪代码

1. 循环处理 `foreach (var go in _visuals)`.
2. 如果满足 `go != null) Object.Destroy(go`，进入条件分支。
3. 调用 `_visuals.Clear(...)`.
4. 如果满足 `_camera != null`，进入条件分支。
5. 调用 `Object.Destroy(...)`.
6. 更新 `_camera`.
7. 如果满足 `_worldCreated`，进入条件分支。
8. 调用 `_world.Dispose(...)`.
9. 更新 `_world`.
10. 更新 `_worldCreated`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

## Visual_SingleCircle_FallsUnderGravity

- 签名:

```csharp
public IEnumerator Visual_SingleCircle_FallsUnderGravity()
```

- 源码位置: [Tests/PlayMode/PhysicsPlayModeVisualTests.cs:84](../Tests/PlayMode/PhysicsPlayModeVisualTests.cs)
- 返回值: `IEnumerator`

### 入参

无

### 伪代码

1. 调用 `CreatePhysicsWorld(...)`.
2. 更新 `FP startY`.
3. 更新 `EcsEntity entity`.
4. 更新 `int stepCount`.
5. 循环处理 `for (int i = 0; i < stepCount; i++)`.
6. 调用 `StepAndSync(...)`.
7. 执行 `yield return null;`.
8. 更新 `PhysTransform xf`.
9. 更新 `FP endY`.
10. 调用 `Assert.That(...)`.
11. 更新 `$"重力落体: 期望 endY < {(float)startY}, 实际 endY`.

### 代码注解

- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[FP](FP.md), [PhysTransform](PhysTransform.md)

## Visual_ThreeCircles_FallIndependently

- 签名:

```csharp
public IEnumerator Visual_ThreeCircles_FallIndependently()
```

- 源码位置: [Tests/PlayMode/PhysicsPlayModeVisualTests.cs:115](../Tests/PlayMode/PhysicsPlayModeVisualTests.cs)
- 返回值: `IEnumerator`

### 入参

无

### 伪代码

1. 调用 `CreatePhysicsWorld(...)`.
2. 更新 `FP startY`.
3. 更新 `EcsEntity e1`.
4. 更新 `EcsEntity e2`.
5. 更新 `EcsEntity e3`.
6. 更新 `int stepCount`.
7. 循环处理 `for (int i = 0; i < stepCount; i++)`.
8. 调用 `StepAndSync(...)`.
9. 执行 `yield return null;`.
10. 更新 `PhysTransform xf1`.
11. 更新 `PhysTransform xf2`.
12. 更新 `PhysTransform xf3`.
13. 调用 `Assert.That(...)`.
14. 调用 `Assert.That(...)`.

### 代码注解

- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[FP](FP.md), [PhysTransform](PhysTransform.md)

## Visual_TwoCircles_ApartNoCollision

- 签名:

```csharp
public IEnumerator Visual_TwoCircles_ApartNoCollision()
```

- 源码位置: [Tests/PlayMode/PhysicsPlayModeVisualTests.cs:146](../Tests/PlayMode/PhysicsPlayModeVisualTests.cs)
- 返回值: `IEnumerator`

### 入参

无

### 伪代码

1. 调用 `CreatePhysicsWorld(...)`.
2. 更新 `FP y`.
3. 更新 `FP leftX`.
4. 更新 `FP rightX`.
5. 更新 `EcsEntity eLeft`.
6. 更新 `EcsEntity eRight`.
7. 更新 `int stepCount`.
8. 循环处理 `for (int i = 0; i < stepCount; i++)`.
9. 调用 `StepAndSync(...)`.
10. 执行 `yield return null;`.
11. 更新 `PhysTransform xfL`.
12. 更新 `PhysTransform xfR`.
13. 更新 `float endLeftX`.
14. 更新 `float endRightX`.

### 代码注解

- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[FP](FP.md), [PhysTransform](PhysTransform.md)

## CreatePhysicsWorld

- 签名:

```csharp
void CreatePhysicsWorld()
```

- 源码位置: [Tests/PlayMode/PhysicsPlayModeVisualTests.cs:181](../Tests/PlayMode/PhysicsPlayModeVisualTests.cs)
- 返回值: 无返回值

### 入参

无

### 伪代码

1. 如果满足 `_worldCreated`，进入条件分支。
2. 更新 `PhysicsSettings settings`.
3. 更新 `settings.GridCellSize`.
4. 更新 `settings.GridW`.
5. 更新 `settings.GridH`.
6. 更新 `settings.EnableContinuous`.
7. 更新 `settings.EnableSleep`.
8. 调用 `PhysicsWorld.CreateInPlace(...)`.
9. 更新 `_worldCreated`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[PhysicsSettings](PhysicsSettings.md), [PhysicsWorld](PhysicsWorld.md)

## AddCircleBody

- 签名:

```csharp
EcsEntity AddCircleBody(FP posX, FP posY, FP radius, Color color)
```

- 源码位置: [Tests/PlayMode/PhysicsPlayModeVisualTests.cs:204](../Tests/PlayMode/PhysicsPlayModeVisualTests.cs)
- 返回值: `EcsEntity`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `posX` | [FP](FP.md) | 调用方传入的业务参数。 |
| `posY` | [FP](FP.md) | 调用方传入的业务参数。 |
| `radius` | [FP](FP.md) | 调用方传入的业务参数。 |
| `color` | Color | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `ref PhysicsWorld world`.
2. 更新 `var sig`.
3. 执行 `PhysTransform, PhysMotion, PhysMassProps, PhysForceAccum,`.
4. 调用 `ShapeMat_S0>(...)`.
5. 调用 `sig.Set(...)`.
6. 更新 `EcsEntity entity`.
7. 更新 `int entityIndex`.
8. 调用 `world.EnsureEntityCapacity(...)`.
9. 更新 `world.ArchetypeCount`.
10. 更新 `world.ArchetypesPtr`.
11. 更新 `world.EntityStorePtr`.
12. 更新 `FP density`.
13. 更新 `FP area`.
14. 更新 `FP mass`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[BodyType](BodyType.md), [Circle](Circle.md), [CircleGeo_0](CircleGeo_0.md), [FP](FP.md), [IslandStore](IslandStore.md), [PhysBodyState](PhysBodyState.md), [PhysForceAccum](PhysForceAccum.md), [PhysMassProps](PhysMassProps.md), [PhysMotion](PhysMotion.md), [PhysTransform](PhysTransform.md), [PhysicsWorld](PhysicsWorld.md), [ShapeBP](ShapeBP.md), [ShapeBPFlags](ShapeBPFlags.md), [ShapeBP_S0](ShapeBP_S0.md), [ShapeCold](ShapeCold.md), [ShapeCold_S0](ShapeCold_S0.md), [ShapeMat](ShapeMat.md), [ShapeMat_S0](ShapeMat_S0.md), [ShapeType](ShapeType.md)

## InitBodyCold

- 签名:

```csharp
static void InitBodyCold(ref PhysicsWorld world, int entityIndex, BodyType bodyType)
```

- 源码位置: [Tests/PlayMode/PhysicsPlayModeVisualTests.cs:317](../Tests/PlayMode/PhysicsPlayModeVisualTests.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `world` | ref [PhysicsWorld](PhysicsWorld.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| `entityIndex` | int | ECS 实体或实体索引，用于定位组件数据。 |
| `bodyType` | [BodyType](BodyType.md) | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `SideStoreBlock* bc`.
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

[BodyColdFields](BodyColdFields.md), [BodyColdFlags](BodyColdFlags.md), [BodyType](BodyType.md), [PhysicsWorld](PhysicsWorld.md)

## StepAndSync

- 签名:

```csharp
void StepAndSync()
```

- 源码位置: [Tests/PlayMode/PhysicsPlayModeVisualTests.cs:343](../Tests/PlayMode/PhysicsPlayModeVisualTests.cs)
- 返回值: 无返回值

### 入参

无

### 伪代码

1. 如果满足 `!_worldCreated`，进入条件分支。
2. 调用 `_world.Step(...)`.
3. 循环处理 `for (int i = 0; i < _entities.Count; i++)`.
4. 如果满足 `i >= _visuals.Count || _visuals[i] == null`，进入条件分支。
5. 执行 `try`.
6. 更新 `PhysTransform xf`.
7. 更新 `float px`.
8. 更新 `float py`.
9. 更新 `float rc`.
10. 更新 `float rs`.
11. 更新 `float angle`.
12. 更新 `_visuals[i].transform.position`.
13. 更新 `_visuals[i].transform.rotation`.
14. 执行 `catch { }`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[FP](FP.md), [PhysTransform](PhysTransform.md)

## CreateCircleVisual

- 签名:

```csharp
static GameObject CreateCircleVisual(float x, float y, float radius, Color color, string name)
```

- 源码位置: [Tests/PlayMode/PhysicsPlayModeVisualTests.cs:372](../Tests/PlayMode/PhysicsPlayModeVisualTests.cs)
- 返回值: `GameObject`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `x` | float | 调用方传入的业务参数。 |
| `y` | float | 调用方传入的业务参数。 |
| `radius` | float | 调用方传入的业务参数。 |
| `color` | Color | 调用方传入的业务参数。 |
| `name` | string | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `var go`.
2. 更新 `go.transform.position`.
3. 更新 `var lr`.
4. 更新 `lr.useWorldSpace`.
5. 更新 `lr.loop`.
6. 更新 `lr.startWidth`.
7. 更新 `lr.endWidth`.
8. 更新 `lr.material`.
9. 更新 `lr.startColor`.
10. 更新 `lr.endColor`.
11. 更新 `int segments`.
12. 更新 `lr.positionCount`.
13. 循环处理 `for (int i = 0; i < segments; i++)`.
14. 更新 `float a`.

### 代码注解

- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。
