# PhysicsPipelineTestWorld

## 开头综述

- 类型: `class`
- 命名空间: `CustomECS.Physics.Tests`
- 说明: 承载业务逻辑或工具方法的类型。
- 源码位置:
  - [Tests/PhysicsPipelineTestWorld.cs:10](../Tests/PhysicsPipelineTestWorld.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `TestDt` | [FP](FP.md) | 静态缓存或全局共享数据。 |
| `enableContinuous` | void CreateEmptyWorld( [PhysicsWorld](PhysicsWorld.md) world, bool | 静态缓存或全局共享数据。 |
| `density` | void CreateWorldWithOneCircle( [PhysicsWorld](PhysicsWorld.md) world, [FP](FP.md) posX, [FP](FP.md) posY, [FP](FP.md) radius, [FP](FP.md) | 静态缓存或全局共享数据。 |
| `density` | void CreateWorldWithOneCircle( [PhysicsWorld](PhysicsWorld.md) world, [FP](FP.md) posX, [FP](FP.md) posY, [FP](FP.md) radius, out EcsEntity entity, [FP](FP.md) | 静态缓存或全局共享数据。 |
| `density` | void CreateWorldWithTwoCircles( [PhysicsWorld](PhysicsWorld.md) world, [FVector2](FVector2.md) posA, [FVector2](FVector2.md) posB, [FP](FP.md) radius, [FP](FP.md) | 静态缓存或全局共享数据。 |

### 方法参数总览

| 方法 | 参数 | 类型 | 注解 |
|---|---|---|---|
| [AddDynamicCircle](#adddynamiccircle) | `world` | [PhysicsWorld](PhysicsWorld.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [AddDynamicCircle](#adddynamiccircle) | `posX` | [FP](FP.md) | 调用方传入的业务参数。 |
| [AddDynamicCircle](#adddynamiccircle) | `posY` | [FP](FP.md) | 调用方传入的业务参数。 |
| [AddDynamicCircle](#adddynamiccircle) | `radius` | [FP](FP.md) | 调用方传入的业务参数。 |
| [AddDynamicCircle](#adddynamiccircle) | `density` | [FP](FP.md) | 调用方传入的业务参数。 |
| [AddDynamicCircle](#adddynamiccircle) | `linearVel` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |
| [AddDynamicCircle](#adddynamiccircle) | `angularVel` | [FP](FP.md) | 调用方传入的业务参数。 |
| [AddDynamicCircle](#adddynamiccircle) | `gravityScale` | [FP](FP.md) | 调用方传入的业务参数。 |
| [InitBodyCold](#initbodycold) | `world` | [PhysicsWorld](PhysicsWorld.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [InitBodyCold](#initbodycold) | `entityIndex` | int | ECS 实体或实体索引，用于定位组件数据。 |
| [InitBodyCold](#initbodycold) | `bodyType` | [BodyType](BodyType.md) | 调用方传入的业务参数。 |
| [InitBodyCold](#initbodycold) | `enableSleep` | bool | 调用方传入的业务参数。 |
| [BeginFrame](#beginframe) | `world` | [PhysicsWorld](PhysicsWorld.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [Dispose](#dispose) | `world` | [PhysicsWorld](PhysicsWorld.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [CountPhysicsChunks](#countphysicschunks) | `world` | [PhysicsWorld](PhysicsWorld.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [ReadAssetText](#readassettext) | `relativePathUnderAssets` | string | 调用方传入的业务参数。 |
| [AssertContainsInOrder](#assertcontainsinorder) | `source` | string | 调用方传入的业务参数。 |
| [AssertContainsInOrder](#assertcontainsinorder) | `tokens` | string | 调用方传入的业务参数。 |

### 内部引用

[BodyType](BodyType.md), [FP](FP.md), [FVector2](FVector2.md), [PhysicsWorld](PhysicsWorld.md)

## AddDynamicCircle

- 签名:

```csharp
public static EcsEntity AddDynamicCircle( ref PhysicsWorld world, FP posX, FP posY, FP radius, FP density, FVector2 linearVel, FP angularVel, FP gravityScale)
```

- 源码位置: [Tests/PhysicsPipelineTestWorld.cs:114](../Tests/PhysicsPipelineTestWorld.cs)
- 返回值: `EcsEntity`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `world` | ref [PhysicsWorld](PhysicsWorld.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| `posX` | [FP](FP.md) | 调用方传入的业务参数。 |
| `posY` | [FP](FP.md) | 调用方传入的业务参数。 |
| `radius` | [FP](FP.md) | 调用方传入的业务参数。 |
| `density` | [FP](FP.md) | 调用方传入的业务参数。 |
| `linearVel` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |
| `angularVel` | [FP](FP.md) | 调用方传入的业务参数。 |
| `gravityScale` | [FP](FP.md) | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `var sig`.
2. 执行 `PhysTransform, PhysMotion, PhysMassProps, PhysForceAccum,`.
3. 调用 `ShapeMat_S0>(...)`.
4. 调用 `sig.Set(...)`.
5. 更新 `EcsEntity entity`.
6. 更新 `int entityIndex`.
7. 调用 `world.EnsureEntityCapacity(...)`.
8. 更新 `world.ArchetypeCount`.
9. 更新 `world.ArchetypesPtr`.
10. 更新 `world.EntityStorePtr`.
11. 更新 `FP area`.
12. 更新 `FP mass`.
13. 更新 `FP invMass`.
14. 更新 `FP inertia`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[BodyType](BodyType.md), [Circle](Circle.md), [CircleGeo_0](CircleGeo_0.md), [FP](FP.md), [FVector2](FVector2.md), [Island](Island.md), [IslandStore](IslandStore.md), [PhysBodyState](PhysBodyState.md), [PhysForceAccum](PhysForceAccum.md), [PhysMassProps](PhysMassProps.md), [PhysMotion](PhysMotion.md), [PhysTransform](PhysTransform.md), [PhysicsWorld](PhysicsWorld.md), [ShapeBP](ShapeBP.md), [ShapeBPFlags](ShapeBPFlags.md), [ShapeBP_S0](ShapeBP_S0.md), [ShapeCold](ShapeCold.md), [ShapeCold_S0](ShapeCold_S0.md), [ShapeMat](ShapeMat.md), [ShapeMat_S0](ShapeMat_S0.md), [ShapeType](ShapeType.md)

## InitBodyCold

- 签名:

```csharp
static void InitBodyCold(ref PhysicsWorld world, int entityIndex, BodyType bodyType, bool enableSleep)
```

- 源码位置: [Tests/PhysicsPipelineTestWorld.cs:266](../Tests/PhysicsPipelineTestWorld.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `world` | ref [PhysicsWorld](PhysicsWorld.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| `entityIndex` | int | ECS 实体或实体索引，用于定位组件数据。 |
| `bodyType` | [BodyType](BodyType.md) | 调用方传入的业务参数。 |
| `enableSleep` | bool | 调用方传入的业务参数。 |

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
13. 更新 `byte coldFlags`.
14. 更新 `((byte*)bc->GetArrayRaw(BodyColdFields.Flags))[entityIndex]`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[BodyColdFields](BodyColdFields.md), [BodyColdFlags](BodyColdFlags.md), [BodyType](BodyType.md), [FP](FP.md), [IslandConstants](IslandConstants.md), [PhysicsWorld](PhysicsWorld.md)

## BeginFrame

- 签名:

```csharp
public static void BeginFrame(ref PhysicsWorld world)
```

- 源码位置: [Tests/PhysicsPipelineTestWorld.cs:301](../Tests/PhysicsPipelineTestWorld.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `world` | ref [PhysicsWorld](PhysicsWorld.md) | `ref` 参数，方法会直接读写调用方传入的值。 |

### 伪代码

1. 调用 `world.Settings.UpdateDerivedFields(...)`.
2. 调用 `world.Profile.Reset(...)`.
3. 更新 `world.ArchetypeCount`.
4. 更新 `world.ArchetypesPtr`.
5. 更新 `int chunkCount`.
6. 调用 `world.RefitDirtyFlags.ResizeIfNeeded(...)`.
7. 调用 `world.RefitDirtyFlags.ClearAll(...)`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[PhysicsWorld](PhysicsWorld.md)

## Dispose

- 签名:

```csharp
public static void Dispose(ref PhysicsWorld world)
```

- 源码位置: [Tests/PhysicsPipelineTestWorld.cs:318](../Tests/PhysicsPipelineTestWorld.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `world` | ref [PhysicsWorld](PhysicsWorld.md) | `ref` 参数，方法会直接读写调用方传入的值。 |

### 伪代码

1. 调用 `world.Dispose(...)`.

### 代码注解

- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[PhysicsWorld](PhysicsWorld.md)

## CountPhysicsChunks

- 签名:

```csharp
public static int CountPhysicsChunks(ref PhysicsWorld world)
```

- 源码位置: [Tests/PhysicsPipelineTestWorld.cs:327](../Tests/PhysicsPipelineTestWorld.cs)
- 返回值: `int`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `world` | ref [PhysicsWorld](PhysicsWorld.md) | `ref` 参数，方法会直接读写调用方传入的值。 |

### 伪代码

1. 更新 `int total`.
2. 更新 `int xfBitIndex`.
3. 循环处理 `for (int i = 0; i < world.ArchetypeCount; i++)`.
4. 更新 `Archetype* arch`.
5. 如果满足 `arch->Signature.Has(xfBitIndex) && arch->CompanionSlotCount > 0`，进入条件分支。
6. 更新 `total +`.
7. 返回 `total`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[PhysicsWorld](PhysicsWorld.md)

## ReadAssetText

- 签名:

```csharp
public static string ReadAssetText(string relativePathUnderAssets)
```

- 源码位置: [Tests/PhysicsPipelineTestWorld.cs:348](../Tests/PhysicsPipelineTestWorld.cs)
- 返回值: `string`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `relativePathUnderAssets` | string | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `string normalized`.
2. 更新 `string path`.
3. 调用 `Assert.That(...)`.
4. 返回 `File.ReadAllText(path)`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

## AssertContainsInOrder

- 签名:

```csharp
public static void AssertContainsInOrder(string source, params string[] tokens)
```

- 源码位置: [Tests/PhysicsPipelineTestWorld.cs:362](../Tests/PhysicsPipelineTestWorld.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `source` | string | 调用方传入的业务参数。 |
| `tokens` | params string | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `int cursor`.
2. 循环处理 `foreach (string token in tokens)`.
3. 更新 `int index`.
4. 调用 `Assert.That(...)`.
5. 更新 `cursor`.

### 代码注解

- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
