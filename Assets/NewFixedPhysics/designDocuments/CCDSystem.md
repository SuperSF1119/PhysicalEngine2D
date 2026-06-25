# CCDSystem

## 开头综述

- 类型: `class`
- 命名空间: `CustomECS.Physics`
- 说明: CCD 系统静态入口。管线步骤 #10, 在 FinalizePositions (#09) 之后执行。 计划: impl-m07 — M07 CCD/TOI 文档: Docs/Modules/M07/CCDPipeline.md 功能: 当 [PhysicsSettings](PhysicsSettings.md).EnableContinuous == true 时, 调度 [CCDJob](CCDJob.md) (IJob) 收集 bullet/fast body 并执行 TOI 碰撞检测 + 位置回退, 防止高速隧穿。 链式调度: scatterHandle → [CCDJob](CCDJob.md).Schedule(scatterHandle) → ccdHandle, 不引入额外 Complete 同步点, 由 Complete()② 统一等待。
- 源码位置:
  - [Systems/CCDSystem.cs:42](../Systems/CCDSystem.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `MaxCandidatesPerBullet` | int | 数据成员，供类型方法读取或更新。 |
| `MaxBulletsPerFrame` | int | 每个 bullet body 的最大候选碰撞体数量。超限截断, 保证 CCD 开销可控。 功能: 限制单 bullet 的 BroadPhase 查询结果, 防止极端场景 TOI 计算量爆炸。 |

### 方法参数总览

| 方法 | 参数 | 类型 | 注解 |
|---|---|---|---|
| [Schedule](#schedule) | `world` | [PhysicsWorld](PhysicsWorld.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [Schedule](#schedule) | `dependency` | JobHandle | 调用方传入的业务参数。 |
| [CollectBulletBodies](#collectbulletbodies) | `bodySims` | [BodySimSoA](BodySimSoA.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [CollectBulletBodies](#collectbulletbodies) | `simCount` | int | 数量、容量或边界参数。 |
| [CollectBulletBodies](#collectbulletbodies) | `bulletSimIndices` | int* | 调用方传入的业务参数。 |
| [CollectBulletBodies](#collectbulletbodies) | `bulletCount` | int | `ref` 参数，方法会直接读写调用方传入的值。 |
| [ProcessSingleBullet](#processsinglebullet) | `entityStore` | EntityStore* | ECS 实体或实体索引，用于定位组件数据。 |
| [ProcessSingleBullet](#processsinglebullet) | `archetypes` | Archetype* | 调用方传入的业务参数。 |
| [ProcessSingleBullet](#processsinglebullet) | `entityToSim` | int* | ECS 实体或实体索引，用于定位组件数据。 |
| [ProcessSingleBullet](#processsinglebullet) | `broadPhase` | [PerCellBVHArray](PerCellBVHArray.md)* | 调用方传入的业务参数。 |
| [ProcessSingleBullet](#processsinglebullet) | `gatherLookup` | [GatherLookup](GatherLookup.md)* | 调用方传入的业务参数。 |
| [ProcessSingleBullet](#processsinglebullet) | `fatAABBMargin` | [FP](FP.md) | 调用方传入的业务参数。 |
| [ProcessSingleBullet](#processsinglebullet) | `bodySims` | [BodySimSoA](BodySimSoA.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [ProcessSingleBullet](#processsinglebullet) | `localCenterX` | long* | 调用方传入的业务参数。 |
| [ProcessSingleBullet](#processsinglebullet) | `localCenterY` | long* | 调用方传入的业务参数。 |
| [ProcessSingleBullet](#processsinglebullet) | `simIdx` | int | 句柄或标识，用于定位存储记录。 |
| [ProcessSingleBullet](#processsinglebullet) | `entityIdx` | int | ECS 实体或实体索引，用于定位组件数据。 |
| [ProcessSingleBullet](#processsinglebullet) | `anyRollback` | bool | `ref` 参数，方法会直接读写调用方传入的值。 |
| [BuildSweep](#buildsweep) | `bodySims` | [BodySimSoA](BodySimSoA.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [BuildSweep](#buildsweep) | `localCenterX` | long* | 调用方传入的业务参数。 |
| [BuildSweep](#buildsweep) | `localCenterY` | long* | 调用方传入的业务参数。 |
| [BuildSweep](#buildsweep) | `entityStore` | EntityStore* | ECS 实体或实体索引，用于定位组件数据。 |
| [BuildSweep](#buildsweep) | `archetypes` | Archetype* | 调用方传入的业务参数。 |
| [BuildSweep](#buildsweep) | `gatherLookup` | [GatherLookup](GatherLookup.md)* | 调用方传入的业务参数。 |
| [BuildSweep](#buildsweep) | `simIdx` | int | 句柄或标识，用于定位存储记录。 |
| [BuildSweep](#buildsweep) | `entityIdx` | int | ECS 实体或实体索引，用于定位组件数据。 |
| [BuildCandidateSweep](#buildcandidatesweep) | `bodySims` | [BodySimSoA](BodySimSoA.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [BuildCandidateSweep](#buildcandidatesweep) | `localCenterX` | long* | 调用方传入的业务参数。 |
| [BuildCandidateSweep](#buildcandidatesweep) | `localCenterY` | long* | 调用方传入的业务参数。 |
| [BuildCandidateSweep](#buildcandidatesweep) | `entityStore` | EntityStore* | ECS 实体或实体索引，用于定位组件数据。 |
| [BuildCandidateSweep](#buildcandidatesweep) | `archetypes` | Archetype* | 调用方传入的业务参数。 |
| [BuildCandidateSweep](#buildcandidatesweep) | `gatherLookup` | [GatherLookup](GatherLookup.md)* | 调用方传入的业务参数。 |
| [BuildCandidateSweep](#buildcandidatesweep) | `candEntityIdx` | int | ECS 实体或实体索引，用于定位组件数据。 |
| [BuildCandidateSweep](#buildcandidatesweep) | `candSimIdx` | int | 句柄或标识，用于定位存储记录。 |
| [ComputeSweepBoundsQ16](#computesweepboundsq16) | `sweep` | [Sweep](Sweep.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [ComputeSweepBoundsQ16](#computesweepboundsq16) | `entityStore` | EntityStore* | ECS 实体或实体索引，用于定位组件数据。 |
| [ComputeSweepBoundsQ16](#computesweepboundsq16) | `archetypes` | Archetype* | 调用方传入的业务参数。 |
| [ComputeSweepBoundsQ16](#computesweepboundsq16) | `gatherLookup` | [GatherLookup](GatherLookup.md)* | 调用方传入的业务参数。 |
| [ComputeSweepBoundsQ16](#computesweepboundsq16) | `entityIdx` | int | ECS 实体或实体索引，用于定位组件数据。 |
| [ComputeSweepBoundsQ16](#computesweepboundsq16) | `margin` | [FP](FP.md) | 调用方传入的业务参数。 |
| [ComputeSweepBoundsQ16](#computesweepboundsq16) | `minX` | int | `out` 参数，方法会在返回前写入结果。 |
| [ComputeSweepBoundsQ16](#computesweepboundsq16) | `minY` | int | `out` 参数，方法会在返回前写入结果。 |
| [ComputeSweepBoundsQ16](#computesweepboundsq16) | `maxX` | int | `out` 参数，方法会在返回前写入结果。 |
| [ComputeSweepBoundsQ16](#computesweepboundsq16) | `maxY` | int | `out` 参数，方法会在返回前写入结果。 |
| [QueryBroadPhaseCandidates](#querybroadphasecandidates) | `broadPhase` | [PerCellBVHArray](PerCellBVHArray.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [QueryBroadPhaseCandidates](#querybroadphasecandidates) | `sweepMinX` | int | 调用方传入的业务参数。 |
| [QueryBroadPhaseCandidates](#querybroadphasecandidates) | `sweepMinY` | int | 调用方传入的业务参数。 |
| [QueryBroadPhaseCandidates](#querybroadphasecandidates) | `sweepMaxX` | int | 调用方传入的业务参数。 |
| [QueryBroadPhaseCandidates](#querybroadphasecandidates) | `sweepMaxY` | int | 调用方传入的业务参数。 |
| [QueryBroadPhaseCandidates](#querybroadphasecandidates) | `bulletEntityIdx` | int | ECS 实体或实体索引，用于定位组件数据。 |
| [QueryBroadPhaseCandidates](#querybroadphasecandidates) | `candidatePackedIds` | int* | 调用方传入的业务参数。 |
| [QueryBroadPhaseCandidates](#querybroadphasecandidates) | `candidateCount` | int | `ref` 参数，方法会直接读写调用方传入的值。 |
| [ExtractUniqueShapes](#extractuniqueshapes) | `nodes` | [BVHNode](BVHNode.md)* | 调用方传入的业务参数。 |
| [ExtractUniqueShapes](#extractuniqueshapes) | `rawNodeIds` | int* | 调用方传入的业务参数。 |
| [ExtractUniqueShapes](#extractuniqueshapes) | `rawCount` | int | 数量、容量或边界参数。 |
| [ExtractUniqueShapes](#extractuniqueshapes) | `bulletEntityIdx` | int | ECS 实体或实体索引，用于定位组件数据。 |
| [ExtractUniqueShapes](#extractuniqueshapes) | `candidatePackedIds` | int* | 调用方传入的业务参数。 |
| [ExtractUniqueShapes](#extractuniqueshapes) | `candidateCount` | int | `ref` 参数，方法会直接读写调用方传入的值。 |
| [MakeProxyForShape](#makeproxyforshape) | `entityStore` | EntityStore* | ECS 实体或实体索引，用于定位组件数据。 |
| [MakeProxyForShape](#makeproxyforshape) | `archetypes` | Archetype* | 调用方传入的业务参数。 |
| [MakeProxyForShape](#makeproxyforshape) | `lookup` | [GatherLookup](GatherLookup.md)* | 调用方传入的业务参数。 |
| [MakeProxyForShape](#makeproxyforshape) | `entityIdx` | int | ECS 实体或实体索引，用于定位组件数据。 |
| [MakeProxyForShape](#makeproxyforshape) | `slotIndex` | int | 句柄或标识，用于定位存储记录。 |
| [BuildCircleProxyFromGeo](#buildcircleproxyfromgeo) | `geoData` | byte* | 调用方传入的业务参数。 |
| [BuildCapsuleProxyFromGeo](#buildcapsuleproxyfromgeo) | `geoData` | byte* | 调用方传入的业务参数。 |
| [BuildSegmentProxyFromGeo](#buildsegmentproxyfromgeo) | `geoData` | byte* | 调用方传入的业务参数。 |
| [BuildChainSegProxyFromGeo](#buildchainsegproxyfromgeo) | `geoData` | byte* | 调用方传入的业务参数。 |
| [BuildPolygonProxyFromGeo](#buildpolygonproxyfromgeo) | `geoData` | byte* | 调用方传入的业务参数。 |
| [ReadTransformFromEntity](#readtransformfromentity) | `entityStore` | EntityStore* | ECS 实体或实体索引，用于定位组件数据。 |
| [ReadTransformFromEntity](#readtransformfromentity) | `archetypes` | Archetype* | 调用方传入的业务参数。 |
| [ReadTransformFromEntity](#readtransformfromentity) | `gatherLookup` | [GatherLookup](GatherLookup.md)* | 调用方传入的业务参数。 |
| [ReadTransformFromEntity](#readtransformfromentity) | `entityIdx` | int | ECS 实体或实体索引，用于定位组件数据。 |
| [ReadTransformFromEntity](#readtransformfromentity) | `posX` | long | `out` 参数，方法会在返回前写入结果。 |
| [ReadTransformFromEntity](#readtransformfromentity) | `posY` | long | `out` 参数，方法会在返回前写入结果。 |
| [ReadTransformFromEntity](#readtransformfromentity) | `rotC` | long | `out` 参数，方法会在返回前写入结果。 |
| [ReadTransformFromEntity](#readtransformfromentity) | `rotS` | long | `out` 参数，方法会在返回前写入结果。 |
| [WriteTransformToEntity](#writetransformtoentity) | `entityStore` | EntityStore* | ECS 实体或实体索引，用于定位组件数据。 |
| [WriteTransformToEntity](#writetransformtoentity) | `archetypes` | Archetype* | 调用方传入的业务参数。 |
| [WriteTransformToEntity](#writetransformtoentity) | `gatherLookup` | [GatherLookup](GatherLookup.md)* | 调用方传入的业务参数。 |
| [WriteTransformToEntity](#writetransformtoentity) | `entityIdx` | int | ECS 实体或实体索引，用于定位组件数据。 |
| [WriteTransformToEntity](#writetransformtoentity) | `posX` | long | 调用方传入的业务参数。 |
| [WriteTransformToEntity](#writetransformtoentity) | `posY` | long | 调用方传入的业务参数。 |
| [WriteTransformToEntity](#writetransformtoentity) | `rotC` | long | 调用方传入的业务参数。 |
| [WriteTransformToEntity](#writetransformtoentity) | `rotS` | long | 调用方传入的业务参数。 |
| [ReadBodyHalfExtent](#readbodyhalfextent) | `entityStore` | EntityStore* | ECS 实体或实体索引，用于定位组件数据。 |
| [ReadBodyHalfExtent](#readbodyhalfextent) | `archetypes` | Archetype* | 调用方传入的业务参数。 |
| [ReadBodyHalfExtent](#readbodyhalfextent) | `gatherLookup` | [GatherLookup](GatherLookup.md)* | 调用方传入的业务参数。 |
| [ReadBodyHalfExtent](#readbodyhalfextent) | `entityIdx` | int | ECS 实体或实体索引，用于定位组件数据。 |
| [ReadBodyHalfExtent](#readbodyhalfextent) | `halfW` | [FP](FP.md) | `out` 参数，方法会在返回前写入结果。 |
| [ReadBodyHalfExtent](#readbodyhalfextent) | `halfH` | [FP](FP.md) | `out` 参数，方法会在返回前写入结果。 |
| [ReadShapeFilter](#readshapefilter) | `entityStore` | EntityStore* | ECS 实体或实体索引，用于定位组件数据。 |
| [ReadShapeFilter](#readshapefilter) | `archetypes` | Archetype* | 调用方传入的业务参数。 |
| [ReadShapeFilter](#readshapefilter) | `entityIdx` | int | ECS 实体或实体索引，用于定位组件数据。 |
| [ReadShapeFilter](#readshapefilter) | `slotIndex` | int | 句柄或标识，用于定位存储记录。 |
| [ReadShapeFilter](#readshapefilter) | `shapeFlags` | byte | `out` 参数，方法会在返回前写入结果。 |
| [ReadShapeFilter](#readshapefilter) | `categoryBits` | uint | `out` 参数，方法会在返回前写入结果。 |
| [ReadShapeFilter](#readshapefilter) | `maskBits` | uint | `out` 参数，方法会在返回前写入结果。 |
| [ReadShapeFilter](#readshapefilter) | `groupIndex` | short | `out` 参数，方法会在返回前写入结果。 |
| [RollbackBodyToTOI](#rollbackbodytotoi) | `entityStore` | EntityStore* | ECS 实体或实体索引，用于定位组件数据。 |
| [RollbackBodyToTOI](#rollbackbodytotoi) | `archetypes` | Archetype* | 调用方传入的业务参数。 |
| [RollbackBodyToTOI](#rollbackbodytotoi) | `gatherLookup` | [GatherLookup](GatherLookup.md)* | 调用方传入的业务参数。 |
| [RollbackBodyToTOI](#rollbackbodytotoi) | `entityIdx` | int | ECS 实体或实体索引，用于定位组件数据。 |
| [RollbackBodyToTOI](#rollbackbodytotoi) | `sweep` | [Sweep](Sweep.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [RollbackBodyToTOI](#rollbackbodytotoi) | `toi` | [FP](FP.md) | 调用方传入的业务参数。 |

### 内部引用

[BVHNode](BVHNode.md), [BodySimSoA](BodySimSoA.md), [CCDJob](CCDJob.md), [DistanceProxy](DistanceProxy.md), [FP](FP.md), [GatherLookup](GatherLookup.md), [PerCellBVHArray](PerCellBVHArray.md), [PhysicsSettings](PhysicsSettings.md), [PhysicsWorld](PhysicsWorld.md), [Sweep](Sweep.md)

## Schedule

最大 bullet body 数量 (每帧)。超限按 SimIndex 顺序截断。 功能: 全局 CCD 开销上限保护。20 bullet × 64 候选 = 1280 TOI ≈ 2-5ms。

- 签名:

```csharp
public static JobHandle Schedule(ref PhysicsWorld world, JobHandle dependency)
```

- 源码位置: [Systems/CCDSystem.cs:55](../Systems/CCDSystem.cs)
- 返回值: `JobHandle`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `world` | ref [PhysicsWorld](PhysicsWorld.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| `dependency` | JobHandle | 调用方传入的业务参数。 |

### 伪代码

1. 如果满足 `!world.Settings.EnableContinuous`，进入条件分支。
2. 返回 `dependency`.
3. 更新 `int simCount`.
4. 如果满足 `simCount <= 0`，进入条件分支。
5. 返回 `dependency`.
6. 更新 `var job`.
7. 更新 `BodySimBlockPtr`.
8. 更新 `EntityStore`.
9. 更新 `Archetypes`.
10. 更新 `EntityToSim`.
11. 更新 `LocalCenterX`.
12. 更新 `LocalCenterY`.
13. 更新 `BroadPhase`.
14. 更新 `GatherLookup`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[BodyColdFields](BodyColdFields.md), [CCDJob](CCDJob.md), [GatherLookup](GatherLookup.md), [PerCellBVHArray](PerCellBVHArray.md), [PhysicsWorld](PhysicsWorld.md)

## CollectBulletBodies

- 签名:

```csharp
internal static void CollectBulletBodies(in BodySimSoA bodySims, int simCount, int* bulletSimIndices, ref int bulletCount)
```

- 源码位置: [Systems/CCDSystem.cs:97](../Systems/CCDSystem.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `bodySims` | in [BodySimSoA](BodySimSoA.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `simCount` | int | 数量、容量或边界参数。 |
| `bulletSimIndices` | int* | 调用方传入的业务参数。 |
| `bulletCount` | ref int | `ref` 参数，方法会直接读写调用方传入的值。 |

### 伪代码

1. 更新 `byte* flags`.
2. 更新 `byte* speedCapped`.
3. 循环处理 `for (int simIdx = 1; simIdx <= simCount; simIdx++)`.
4. 更新 `bool isBullet`.
5. 更新 `bool isFast`.
6. 如果满足 `isBullet || isFast`，进入条件分支。
7. 更新 `bulletSimIndices[bulletCount++]`.
8. 如果满足 `bulletCount >= MaxBulletsPerFrame`，进入条件分支。
9. 执行 `break;`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[BodySimSoA](BodySimSoA.md), [PhysBodyFlags](PhysBodyFlags.md)

## ProcessSingleBullet

- 签名:

```csharp
internal static void ProcessSingleBullet( EntityStore* entityStore, Archetype* archetypes, int* entityToSim, PerCellBVHArray* broadPhase, GatherLookup* gatherLookup, FP fatAABBMargin, in BodySimSoA bodySims, long* localCenterX, long* localCenterY, int simIdx, int entityIdx, ref bool anyRollback)
```

- 源码位置: [Systems/CCDSystem.cs:129](../Systems/CCDSystem.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `entityStore` | EntityStore* | ECS 实体或实体索引，用于定位组件数据。 |
| `archetypes` | Archetype* | 调用方传入的业务参数。 |
| `entityToSim` | int* | ECS 实体或实体索引，用于定位组件数据。 |
| `broadPhase` | [PerCellBVHArray](PerCellBVHArray.md)* | 调用方传入的业务参数。 |
| `gatherLookup` | [GatherLookup](GatherLookup.md)* | 调用方传入的业务参数。 |
| `fatAABBMargin` | [FP](FP.md) | 调用方传入的业务参数。 |
| `bodySims` | in [BodySimSoA](BodySimSoA.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `localCenterX` | long* | 调用方传入的业务参数。 |
| `localCenterY` | long* | 调用方传入的业务参数。 |
| `simIdx` | int | 句柄或标识，用于定位存储记录。 |
| `entityIdx` | int | ECS 实体或实体索引，用于定位组件数据。 |
| `anyRollback` | ref bool | `ref` 参数，方法会直接读写调用方传入的值。 |

### 伪代码

1. 更新 `Sweep bulletSweep`.
2. 执行 `entityStore, archetypes, gatherLookup, simIdx, entityIdx);`.
3. 调用 `ComputeSweepBoundsQ16(...)`.
4. 执行 `fatAABBMargin,`.
5. 执行 `out int sweepMinX, out int sweepMinY, out int sweepMaxX, out int sweepMaxY);`.
6. 更新 `int candidateCount`.
7. 更新 `int* candidatePackedIds`.
8. 调用 `QueryBroadPhaseCandidates(...)`.
9. 执行 `sweepMinX, sweepMinY, sweepMaxX, sweepMaxY,`.
10. 执行 `entityIdx, candidatePackedIds, ref candidateCount);`.
11. 如果满足 `candidateCount == 0`，进入条件分支。
12. 返回 `void`.
13. 更新 `EntityInfo* bulletInfo`.
14. 更新 `Archetype* bulletArch`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[BodySimSoA](BodySimSoA.md), [CollisionFilterFunc](CollisionFilterFunc.md), [DistanceFunc](DistanceFunc.md), [DistanceProxy](DistanceProxy.md), [FP](FP.md), [GatherLookup](GatherLookup.md), [PerCellBVHArray](PerCellBVHArray.md), [PhysBodyFlags](PhysBodyFlags.md), [ShapeBPFlags](ShapeBPFlags.md), [Sweep](Sweep.md), [TOIInput](TOIInput.md), [TOIOutput](TOIOutput.md), [TOIState](TOIState.md)

## BuildSweep

- 签名:

```csharp
private static Sweep BuildSweep(in BodySimSoA bodySims, long* localCenterX, long* localCenterY, EntityStore* entityStore, Archetype* archetypes, GatherLookup* gatherLookup, int simIdx, int entityIdx)
```

- 源码位置: [Systems/CCDSystem.cs:238](../Systems/CCDSystem.cs)
- 返回值: `[Sweep](Sweep.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `bodySims` | in [BodySimSoA](BodySimSoA.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `localCenterX` | long* | 调用方传入的业务参数。 |
| `localCenterY` | long* | 调用方传入的业务参数。 |
| `entityStore` | EntityStore* | ECS 实体或实体索引，用于定位组件数据。 |
| `archetypes` | Archetype* | 调用方传入的业务参数。 |
| `gatherLookup` | [GatherLookup](GatherLookup.md)* | 调用方传入的业务参数。 |
| `simIdx` | int | 句柄或标识，用于定位存储记录。 |
| `entityIdx` | int | ECS 实体或实体索引，用于定位组件数据。 |

### 伪代码

1. 更新 `FVector2 localCenter`.
2. 调用 `FP.FromRaw(...)`.
3. 调用 `FP.FromRaw(...)`.
4. 更新 `Rot q1`.
5. 调用 `FP.FromRaw(...)`.
6. 调用 `FP.FromRaw(...)`.
7. 更新 `FVector2 pos0`.
8. 调用 `FP.FromRaw(...)`.
9. 调用 `FP.FromRaw(...)`.
10. 更新 `FVector2 c1`.
11. 调用 `ReadTransformFromEntity(...)`.
12. 执行 `out long rawPosX, out long rawPosY, out long rawRotC, out long rawRotS);`.
13. 更新 `Rot q2`.
14. 更新 `FVector2 pos1`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[B2Math](B2Math.md), [BodySimSoA](BodySimSoA.md), [FP](FP.md), [FVector2](FVector2.md), [GatherLookup](GatherLookup.md), [Rot](Rot.md), [Sweep](Sweep.md)

## BuildCandidateSweep

- 签名:

```csharp
private static Sweep BuildCandidateSweep(in BodySimSoA bodySims, long* localCenterX, long* localCenterY, EntityStore* entityStore, Archetype* archetypes, GatherLookup* gatherLookup, int candEntityIdx, int candSimIdx)
```

- 源码位置: [Systems/CCDSystem.cs:285](../Systems/CCDSystem.cs)
- 返回值: `[Sweep](Sweep.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `bodySims` | in [BodySimSoA](BodySimSoA.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `localCenterX` | long* | 调用方传入的业务参数。 |
| `localCenterY` | long* | 调用方传入的业务参数。 |
| `entityStore` | EntityStore* | ECS 实体或实体索引，用于定位组件数据。 |
| `archetypes` | Archetype* | 调用方传入的业务参数。 |
| `gatherLookup` | [GatherLookup](GatherLookup.md)* | 调用方传入的业务参数。 |
| `candEntityIdx` | int | ECS 实体或实体索引，用于定位组件数据。 |
| `candSimIdx` | int | 句柄或标识，用于定位存储记录。 |

### 伪代码

1. 更新 `FVector2 localCenter`.
2. 调用 `FP.FromRaw(...)`.
3. 调用 `FP.FromRaw(...)`.
4. 调用 `ReadTransformFromEntity(...)`.
5. 执行 `out long rawPosX, out long rawPosY, out long rawRotC, out long rawRotS);`.
6. 更新 `Rot qCurrent`.
7. 更新 `FVector2 posCurrent`.
8. 更新 `FVector2 cCurrent`.
9. 如果满足 `candSimIdx <= 0`，进入条件分支。
10. 返回 `new Sweep`.
11. 更新 `LocalCenter`.
12. 更新 `C1`.
13. 更新 `Q1`.
14. 更新 `Rot q0`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[B2Math](B2Math.md), [BodySimSoA](BodySimSoA.md), [FP](FP.md), [FVector2](FVector2.md), [GatherLookup](GatherLookup.md), [Rot](Rot.md), [Sweep](Sweep.md)

## ComputeSweepBoundsQ16

- 签名:

```csharp
private static void ComputeSweepBoundsQ16(in Sweep sweep, EntityStore* entityStore, Archetype* archetypes, GatherLookup* gatherLookup, int entityIdx, FP margin, out int minX, out int minY, out int maxX, out int maxY)
```

- 源码位置: [Systems/CCDSystem.cs:332](../Systems/CCDSystem.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `sweep` | in [Sweep](Sweep.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `entityStore` | EntityStore* | ECS 实体或实体索引，用于定位组件数据。 |
| `archetypes` | Archetype* | 调用方传入的业务参数。 |
| `gatherLookup` | [GatherLookup](GatherLookup.md)* | 调用方传入的业务参数。 |
| `entityIdx` | int | ECS 实体或实体索引，用于定位组件数据。 |
| `margin` | [FP](FP.md) | 调用方传入的业务参数。 |
| `minX` | out int | `out` 参数，方法会在返回前写入结果。 |
| `minY` | out int | `out` 参数，方法会在返回前写入结果。 |
| `maxX` | out int | `out` 参数，方法会在返回前写入结果。 |
| `maxY` | out int | `out` 参数，方法会在返回前写入结果。 |

### 伪代码

1. 调用 `ReadBodyHalfExtent(...)`.
2. 更新 `FP extX`.
3. 更新 `FP extY`.
4. 更新 `FP aMinX`.
5. 更新 `FP aMinY`.
6. 更新 `FP aMaxX`.
7. 更新 `FP aMaxY`.
8. 更新 `minX`.
9. 更新 `minY`.
10. 更新 `maxX`.
11. 更新 `maxY`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[FP](FP.md), [GatherLookup](GatherLookup.md), [Sweep](Sweep.md)

## QueryBroadPhaseCandidates

- 签名:

```csharp
private static void QueryBroadPhaseCandidates(ref PerCellBVHArray broadPhase, int sweepMinX, int sweepMinY, int sweepMaxX, int sweepMaxY, int bulletEntityIdx, int* candidatePackedIds, ref int candidateCount)
```

- 源码位置: [Systems/CCDSystem.cs:362](../Systems/CCDSystem.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `broadPhase` | ref [PerCellBVHArray](PerCellBVHArray.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| `sweepMinX` | int | 调用方传入的业务参数。 |
| `sweepMinY` | int | 调用方传入的业务参数。 |
| `sweepMaxX` | int | 调用方传入的业务参数。 |
| `sweepMaxY` | int | 调用方传入的业务参数。 |
| `bulletEntityIdx` | int | ECS 实体或实体索引，用于定位组件数据。 |
| `candidatePackedIds` | int* | 调用方传入的业务参数。 |
| `candidateCount` | ref int | `ref` 参数，方法会直接读写调用方传入的值。 |

### 伪代码

1. 更新 `int gridW`.
2. 更新 `int gridH`.
3. 更新 `int cellSizeInv`.
4. 更新 `int cellMinCol`.
5. 更新 `int cellMinRow`.
6. 更新 `int cellMaxCol`.
7. 更新 `int cellMaxRow`.
8. 更新 `int* rawNodeIds`.
9. 循环处理 `for (int row = cellMinRow; row <= cellMaxRow && candidateCount < MaxCandidatesPerBullet; row++)`.
10. 循环处理 `for (int col = cellMinCol; col <= cellMaxCol && candidateCount < MaxCandidatesPerBullet; col++)`.
11. 更新 `int cellIdx`.
12. 更新 `int rawCount`.
13. 调用 `QueryAll(...)`.
14. 执行 `sweepMinX, sweepMinY, sweepMaxX, sweepMaxY,`.

### 代码注解

- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[PerCellBVHArray](PerCellBVHArray.md)

## ExtractUniqueShapes

- 签名:

```csharp
private static void ExtractUniqueShapes(BVHNode* nodes, int* rawNodeIds, int rawCount, int bulletEntityIdx, int* candidatePackedIds, ref int candidateCount)
```

- 源码位置: [Systems/CCDSystem.cs:415](../Systems/CCDSystem.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `nodes` | [BVHNode](BVHNode.md)* | 调用方传入的业务参数。 |
| `rawNodeIds` | int* | 调用方传入的业务参数。 |
| `rawCount` | int | 数量、容量或边界参数。 |
| `bulletEntityIdx` | int | ECS 实体或实体索引，用于定位组件数据。 |
| `candidatePackedIds` | int* | 调用方传入的业务参数。 |
| `candidateCount` | ref int | `ref` 参数，方法会直接读写调用方传入的值。 |

### 伪代码

1. 循环处理 `for (int i = 0; i < rawCount && candidateCount < MaxCandidatesPerBullet; i++)`.
2. 更新 `int nodeId`.
3. 更新 `long proxyData`.
4. 更新 `int packedShapeId`.
5. 更新 `int entityIdx`.
6. 如果满足 `entityIdx == bulletEntityIdx || entityIdx <= 0`，进入条件分支。
7. 执行 `continue;`.
8. 更新 `bool isDuplicate`.
9. 循环处理 `for (int j = 0; j < candidateCount; j++)`.
10. 如果满足 `candidatePackedIds[j] == packedShapeId`，进入条件分支。
11. 更新 `isDuplicate`.
12. 执行 `break;`.
13. 如果满足 `!isDuplicate`，进入条件分支。
14. 更新 `candidatePackedIds[candidateCount++]`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[BVHNode](BVHNode.md)

## MakeProxyForShape

- 签名:

```csharp
private static DistanceProxy MakeProxyForShape( EntityStore* entityStore, Archetype* archetypes, GatherLookup* lookup, int entityIdx, int slotIndex)
```

- 源码位置: [Systems/CCDSystem.cs:454](../Systems/CCDSystem.cs)
- 返回值: `[DistanceProxy](DistanceProxy.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `entityStore` | EntityStore* | ECS 实体或实体索引，用于定位组件数据。 |
| `archetypes` | Archetype* | 调用方传入的业务参数。 |
| `lookup` | [GatherLookup](GatherLookup.md)* | 调用方传入的业务参数。 |
| `entityIdx` | int | ECS 实体或实体索引，用于定位组件数据。 |
| `slotIndex` | int | 句柄或标识，用于定位存储记录。 |

### 伪代码

1. 更新 `EntityInfo* info`.
2. 更新 `Archetype* arch`.
3. 更新 `ArchetypeChunk chunk`.
4. 更新 `int row`.
5. 更新 `byte* companion`.
6. 如果满足 `companion == null`，进入条件分支。
7. 返回 `DistanceFunc.MakeProxy(FVector2.Zero, FP.Zero)`.
8. 更新 `ShapeBP* bpArr`.
9. 更新 `byte shapeType`.
10. 更新 `int geoBitIndex`.
11. 如果满足 `geoBitIndex < 0`，进入条件分支。
12. 返回 `DistanceFunc.MakeProxy(FVector2.Zero, FP.Zero)`.
13. 更新 `int geoOffset`.
14. 如果满足 `geoOffset < 0`，进入条件分支。

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[Capsule](Capsule.md), [ChainSegment](ChainSegment.md), [Circle](Circle.md), [DistanceFunc](DistanceFunc.md), [DistanceProxy](DistanceProxy.md), [FP](FP.md), [FVector2](FVector2.md), [GatherLookup](GatherLookup.md), [Polygon](Polygon.md), [Segment](Segment.md), [ShapeBP](ShapeBP.md), [ShapeType](ShapeType.md)

## BuildCircleProxyFromGeo

- 签名:

```csharp
private static DistanceProxy BuildCircleProxyFromGeo(byte* geoData)
```

- 源码位置: [Systems/CCDSystem.cs:521](../Systems/CCDSystem.cs)
- 返回值: `[DistanceProxy](DistanceProxy.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `geoData` | byte* | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `long* longs`.
2. 更新 `FVector2 center`.
3. 更新 `FP radius`.
4. 返回 `DistanceFunc.MakeProxy(center, radius)`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[DistanceFunc](DistanceFunc.md), [DistanceProxy](DistanceProxy.md), [FP](FP.md), [FVector2](FVector2.md)

## BuildCapsuleProxyFromGeo

- 签名:

```csharp
private static DistanceProxy BuildCapsuleProxyFromGeo(byte* geoData)
```

- 源码位置: [Systems/CCDSystem.cs:535](../Systems/CCDSystem.cs)
- 返回值: `[DistanceProxy](DistanceProxy.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `geoData` | byte* | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `long* longs`.
2. 更新 `FVector2 c1`.
3. 更新 `FVector2 c2`.
4. 更新 `FP radius`.
5. 更新 `FixedArray8<FVector2> verts`.
6. 更新 `verts[0]`.
7. 更新 `verts[1]`.
8. 返回 `DistanceFunc.MakeProxy(in verts, 2, radius)`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[DistanceFunc](DistanceFunc.md), [DistanceProxy](DistanceProxy.md), [FP](FP.md), [FVector2](FVector2.md), [FixedArray8](FixedArray8.md)

## BuildSegmentProxyFromGeo

- 签名:

```csharp
private static DistanceProxy BuildSegmentProxyFromGeo(byte* geoData)
```

- 源码位置: [Systems/CCDSystem.cs:553](../Systems/CCDSystem.cs)
- 返回值: `[DistanceProxy](DistanceProxy.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `geoData` | byte* | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `long* longs`.
2. 更新 `FVector2 p1`.
3. 更新 `FVector2 p2`.
4. 更新 `FixedArray8<FVector2> verts`.
5. 更新 `verts[0]`.
6. 更新 `verts[1]`.
7. 返回 `DistanceFunc.MakeProxy(in verts, 2, FP.Zero)`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[DistanceFunc](DistanceFunc.md), [DistanceProxy](DistanceProxy.md), [FP](FP.md), [FVector2](FVector2.md), [FixedArray8](FixedArray8.md)

## BuildChainSegProxyFromGeo

- 签名:

```csharp
private static DistanceProxy BuildChainSegProxyFromGeo(byte* geoData)
```

- 源码位置: [Systems/CCDSystem.cs:570](../Systems/CCDSystem.cs)
- 返回值: `[DistanceProxy](DistanceProxy.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `geoData` | byte* | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `long* longs`.
2. 更新 `FVector2 p1`.
3. 更新 `FVector2 p2`.
4. 更新 `FixedArray8<FVector2> verts`.
5. 更新 `verts[0]`.
6. 更新 `verts[1]`.
7. 返回 `DistanceFunc.MakeProxy(in verts, 2, FP.Zero)`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[DistanceFunc](DistanceFunc.md), [DistanceProxy](DistanceProxy.md), [FP](FP.md), [FVector2](FVector2.md), [FixedArray8](FixedArray8.md)

## BuildPolygonProxyFromGeo

- 签名:

```csharp
private static DistanceProxy BuildPolygonProxyFromGeo(byte* geoData)
```

- 源码位置: [Systems/CCDSystem.cs:589](../Systems/CCDSystem.cs)
- 返回值: `[DistanceProxy](DistanceProxy.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `geoData` | byte* | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `int count`.
2. 如果满足 `count <= 0 || count > PhysicsConstants.MaxPolygonVertices`，进入条件分支。
3. 返回 `DistanceFunc.MakeProxy(FVector2.Zero, FP.Zero)`.
4. 更新 `FP radius`.
5. 更新 `FixedArray8<FVector2> verts`.
6. 更新 `long* vertBase`.
7. 循环处理 `for (int v = 0; v < count; v++)`.
8. 更新 `verts[v]`.
9. 调用 `FP.FromRaw(...)`.
10. 调用 `FP.FromRaw(...)`.
11. 返回 `DistanceFunc.MakeProxy(in verts, count, radius)`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[DistanceFunc](DistanceFunc.md), [DistanceProxy](DistanceProxy.md), [FP](FP.md), [FVector2](FVector2.md), [FixedArray8](FixedArray8.md), [PhysicsConstants](PhysicsConstants.md)

## ReadTransformFromEntity

- 签名:

```csharp
private static void ReadTransformFromEntity(EntityStore* entityStore, Archetype* archetypes, GatherLookup* gatherLookup, int entityIdx, out long posX, out long posY, out long rotC, out long rotS)
```

- 源码位置: [Systems/CCDSystem.cs:622](../Systems/CCDSystem.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `entityStore` | EntityStore* | ECS 实体或实体索引，用于定位组件数据。 |
| `archetypes` | Archetype* | 调用方传入的业务参数。 |
| `gatherLookup` | [GatherLookup](GatherLookup.md)* | 调用方传入的业务参数。 |
| `entityIdx` | int | ECS 实体或实体索引，用于定位组件数据。 |
| `posX` | out long | `out` 参数，方法会在返回前写入结果。 |
| `posY` | out long | `out` 参数，方法会在返回前写入结果。 |
| `rotC` | out long | `out` 参数，方法会在返回前写入结果。 |
| `rotS` | out long | `out` 参数，方法会在返回前写入结果。 |

### 伪代码

1. 更新 `EntityInfo* info`.
2. 更新 `Archetype* arch`.
3. 更新 `ArchetypeChunk chunk`.
4. 更新 `int row`.
5. 更新 `int xfLocal`.
6. 更新 `int xfField`.
7. 更新 `long* colPosX`.
8. 更新 `long* colPosY`.
9. 更新 `long* colRotC`.
10. 更新 `long* colRotS`.
11. 更新 `posX`.
12. 更新 `posY`.
13. 更新 `rotC`.
14. 更新 `rotS`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[GatherLookup](GatherLookup.md)

## WriteTransformToEntity

- 签名:

```csharp
private static void WriteTransformToEntity(EntityStore* entityStore, Archetype* archetypes, GatherLookup* gatherLookup, int entityIdx, long posX, long posY, long rotC, long rotS)
```

- 源码位置: [Systems/CCDSystem.cs:654](../Systems/CCDSystem.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `entityStore` | EntityStore* | ECS 实体或实体索引，用于定位组件数据。 |
| `archetypes` | Archetype* | 调用方传入的业务参数。 |
| `gatherLookup` | [GatherLookup](GatherLookup.md)* | 调用方传入的业务参数。 |
| `entityIdx` | int | ECS 实体或实体索引，用于定位组件数据。 |
| `posX` | long | 调用方传入的业务参数。 |
| `posY` | long | 调用方传入的业务参数。 |
| `rotC` | long | 调用方传入的业务参数。 |
| `rotS` | long | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `EntityInfo* info`.
2. 更新 `Archetype* arch`.
3. 更新 `ArchetypeChunk chunk`.
4. 更新 `int row`.
5. 更新 `int xfLocal`.
6. 更新 `int xfField`.
7. 更新 `long* colPosX`.
8. 更新 `long* colPosY`.
9. 更新 `long* colRotC`.
10. 更新 `long* colRotS`.
11. 更新 `colPosX[row]`.
12. 更新 `colPosY[row]`.
13. 更新 `colRotC[row]`.
14. 更新 `colRotS[row]`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[GatherLookup](GatherLookup.md)

## ReadBodyHalfExtent

- 签名:

```csharp
private static void ReadBodyHalfExtent(EntityStore* entityStore, Archetype* archetypes, GatherLookup* gatherLookup, int entityIdx, out FP halfW, out FP halfH)
```

- 源码位置: [Systems/CCDSystem.cs:680](../Systems/CCDSystem.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `entityStore` | EntityStore* | ECS 实体或实体索引，用于定位组件数据。 |
| `archetypes` | Archetype* | 调用方传入的业务参数。 |
| `gatherLookup` | [GatherLookup](GatherLookup.md)* | 调用方传入的业务参数。 |
| `entityIdx` | int | ECS 实体或实体索引，用于定位组件数据。 |
| `halfW` | out [FP](FP.md) | `out` 参数，方法会在返回前写入结果。 |
| `halfH` | out [FP](FP.md) | `out` 参数，方法会在返回前写入结果。 |

### 伪代码

1. 更新 `EntityInfo* info`.
2. 更新 `Archetype* arch`.
3. 更新 `ArchetypeChunk chunk`.
4. 更新 `int row`.
5. 更新 `int bsLocal`.
6. 更新 `PhysBodyState* bodyStateArr`.
7. 更新 `halfW`.
8. 更新 `halfH`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[FP](FP.md), [GatherLookup](GatherLookup.md), [PhysBodyState](PhysBodyState.md)

## ReadShapeFilter

- 签名:

```csharp
private static void ReadShapeFilter(EntityStore* entityStore, Archetype* archetypes, int entityIdx, int slotIndex, out byte shapeFlags, out uint categoryBits, out uint maskBits, out short groupIndex)
```

- 源码位置: [Systems/CCDSystem.cs:702](../Systems/CCDSystem.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `entityStore` | EntityStore* | ECS 实体或实体索引，用于定位组件数据。 |
| `archetypes` | Archetype* | 调用方传入的业务参数。 |
| `entityIdx` | int | ECS 实体或实体索引，用于定位组件数据。 |
| `slotIndex` | int | 句柄或标识，用于定位存储记录。 |
| `shapeFlags` | out byte | `out` 参数，方法会在返回前写入结果。 |
| `categoryBits` | out uint | `out` 参数，方法会在返回前写入结果。 |
| `maskBits` | out uint | `out` 参数，方法会在返回前写入结果。 |
| `groupIndex` | out short | `out` 参数，方法会在返回前写入结果。 |

### 伪代码

1. 更新 `EntityInfo* info`.
2. 更新 `Archetype* arch`.
3. 更新 `ArchetypeChunk chunk`.
4. 更新 `int row`.
5. 更新 `byte* companion`.
6. 如果满足 `companion == null`，进入条件分支。
7. 更新 `shapeFlags`.
8. 更新 `categoryBits`.
9. 更新 `maskBits`.
10. 更新 `groupIndex`.
11. 返回 `void`.
12. 更新 `ShapeBP* bpArr`.
13. 更新 `ShapeBP bp`.
14. 更新 `shapeFlags`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[ShapeBP](ShapeBP.md)

## RollbackBodyToTOI

- 签名:

```csharp
private static void RollbackBodyToTOI(EntityStore* entityStore, Archetype* archetypes, GatherLookup* gatherLookup, int entityIdx, in Sweep sweep, FP toi)
```

- 源码位置: [Systems/CCDSystem.cs:745](../Systems/CCDSystem.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `entityStore` | EntityStore* | ECS 实体或实体索引，用于定位组件数据。 |
| `archetypes` | Archetype* | 调用方传入的业务参数。 |
| `gatherLookup` | [GatherLookup](GatherLookup.md)* | 调用方传入的业务参数。 |
| `entityIdx` | int | ECS 实体或实体索引，用于定位组件数据。 |
| `sweep` | in [Sweep](Sweep.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `toi` | [FP](FP.md) | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `Transform xf`.
2. 调用 `WriteTransformToEntity(...)`.
3. 执行 `xf.P.X.RawValue, xf.P.Y.RawValue, xf.Q.C.RawValue, xf.Q.S.RawValue);`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[DistanceFunc](DistanceFunc.md), [FP](FP.md), [GatherLookup](GatherLookup.md), [Sweep](Sweep.md), [Transform](Transform.md)
