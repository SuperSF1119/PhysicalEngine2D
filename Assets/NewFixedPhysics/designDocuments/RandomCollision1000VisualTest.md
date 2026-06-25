# RandomCollision1000VisualTest

## 开头综述

- 类型: `class`
- 命名空间: `CustomECS.Physics.PlayModeTests`
- 说明: 承载业务逻辑或工具方法的类型。
- 源码位置:
  - [Tests/PlayMode/RandomCollision1000VisualTest.cs:18](../Tests/PlayMode/RandomCollision1000VisualTest.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `BodyCount` | int | 常量配置或固定参数，在运行期不变。 |
| `RegionLeft` | float | 常量配置或固定参数，在运行期不变。 |
| `RegionRight` | float | 常量配置或固定参数，在运行期不变。 |
| `RegionBottom` | float | 常量配置或固定参数，在运行期不变。 |
| `RegionTop` | float | 常量配置或固定参数，在运行期不变。 |
| `MinBodyRadius` | float | 常量配置或固定参数，在运行期不变。 |
| `MaxBodyRadius` | float | 常量配置或固定参数，在运行期不变。 |
| `TraceWriteEverySteps` | int | 常量配置或固定参数，在运行期不变。 |
| `TraceMaxSnapshots` | int | 常量配置或固定参数，在运行期不变。 |
| `TraceMaxBodyRowsPerSnapshot` | int | 常量配置或固定参数，在运行期不变。 |
| `TraceMaxPairRowsPerSnapshot` | int | 常量配置或固定参数，在运行期不变。 |
| `AnalysisMaxPairRowsPerSnapshot` | int | 常量配置或固定参数，在运行期不变。 |
| `CellBodyCountLogEverySteps` | int | 常量配置或固定参数，在运行期不变。 |
| `TargetBodiesPerCellForGrid` | int | 常量配置或固定参数，在运行期不变。 |
| `TestSettingsConfigAssetPath` | string | 常量配置或固定参数，在运行期不变。 |
| `TraceRelativePathUnderAssets` | string | 常量配置或固定参数，在运行期不变。 |
| `AnalysisRelativePathUnderAssets` | string | 常量配置或固定参数，在运行期不变。 |
| `Dt` | [FP](FP.md) | 静态缓存或全局共享数据。 |
| `NormalColor` | Color | 静态缓存或全局共享数据。 |
| `BroadPhasePairColor` | Color | 静态缓存或全局共享数据。 |
| `NarrowPhaseContactColor` | Color | 静态缓存或全局共享数据。 |
| `CellGridColor` | Color | 静态缓存或全局共享数据。 |
| `FatAabbColor` | Color | 静态缓存或全局共享数据。 |
| `CellGridLineWidthPixels` | float | 常量配置或固定参数，在运行期不变。 |
| `_dynamicEntities` | List<EcsEntity> | 集合或缓冲容器，用于保存运行期数据。 |
| `_dynamicVisuals` | List<GameObject> | 集合或缓冲容器，用于保存运行期数据。 |
| `_fatAabbVisuals` | List<GameObject> | 集合或缓冲容器，用于保存运行期数据。 |
| `_dynamicVisualBroadPhasePairs` | List<bool> | 集合或缓冲容器，用于保存运行期数据。 |
| `_dynamicVisualNarrowPhaseContacts` | List<bool> | 集合或缓冲容器，用于保存运行期数据。 |
| `_dynamicVisualBroadPhasePairCounts` | List<int> | 集合或缓冲容器，用于保存运行期数据。 |
| `_dynamicVisualNarrowPhaseContactCounts` | List<int> | 集合或缓冲容器，用于保存运行期数据。 |
| `_dynamicVisualSensorOverlapCounts` | List<int> | 集合或缓冲容器，用于保存运行期数据。 |
| `_dynamicVisualBroadPhaseCellIds` | List<List<int>> | 集合或缓冲容器，用于保存运行期数据。 |
| `_dynamicVisualNarrowPhaseCellIds` | List<List<int>> | 集合或缓冲容器，用于保存运行期数据。 |
| `_dynamicVisualSensorCellIds` | List<List<int>> | 集合或缓冲容器，用于保存运行期数据。 |
| `_visualIndexByEntityIndex` | Dictionary<int, int> | 集合或缓冲容器，用于保存运行期数据。 |
| `_bodyInfoByEntityIndex` | Dictionary<int, [RandomCollision1000BodyDebugInfo](RandomCollision1000BodyDebugInfo.md)> | 集合或缓冲容器，用于保存运行期数据。 |
| `_narrowPhaseTraceByPairKey` | Dictionary<ulong, [NarrowPhasePairTrace](NarrowPhasePairTrace.md)> | 集合或缓冲容器，用于保存运行期数据。 |
| `_ownedObjects` | List<GameObject> | 集合或缓冲容器，用于保存运行期数据。 |
| `_traceBuilder` | StringBuilder | 实例状态字段，由类内部方法读写。 |
| `_analysisBuilder` | StringBuilder | 实例状态字段，由类内部方法读写。 |
| `_cellBodyCountLogBuilder` | StringBuilder | 实例状态字段，由类内部方法读写。 |
| `_world` | [PhysicsWorld](PhysicsWorld.md) | 实例状态字段，由类内部方法读写。 |
| `_worldCreated` | bool | 实例状态字段，由类内部方法读写。 |
| `_camera` | Camera | 实例状态字段，由类内部方法读写。 |
| `_lineMaterial` | Material | 实例状态字段，由类内部方法读写。 |
| `_statsText` | TextMesh | 实例状态字段，由类内部方法读写。 |
| `_frameIndex` | int | 实例状态字段，由类内部方法读写。 |
| `_simulationStepIndex` | int | 实例状态字段，由类内部方法读写。 |
| `_rotationDiagnosticLogCount` | int | 实例状态字段，由类内部方法读写。 |
| `_lastApproxOverlapCount` | int | 实例状态字段，由类内部方法读写。 |
| `_traceSnapshotCount` | int | 实例状态字段，由类内部方法读写。 |
| `_lastTraceStepIndex` | int | 实例状态字段，由类内部方法读写。 |
| `_lastCellBodyCountLogStep` | int | 实例状态字段，由类内部方法读写。 |
| `_cellBodyCounts` | int[] | 实例状态字段，由类内部方法读写。 |
| `_traceDocumentPath` | string | 实例状态字段，由类内部方法读写。 |
| `_analysisDocumentPath` | string | 实例状态字段，由类内部方法读写。 |
| `BasicShape` | enum | 数据成员，供类型方法读取或更新。 |
| `ShapeDebugSnapshot` | struct | 数据成员，供类型方法读取或更新。 |
| `NarrowPhasePairTrace` | struct | 数据成员，供类型方法读取或更新。 |
| `AnalysisPairSnapshot` | struct | 数据成员，供类型方法读取或更新。 |
| `sortingOrder` | GameObject CreateLineVisual(string name, Vector3[] localPoints, bool loop, float width, Color color, int | 数据成员，供类型方法读取或更新。 |

### 方法参数总览

| 方法 | 参数 | 类型 | 注解 |
|---|---|---|---|
| [SetUp](#setup) | 无 | 无 | 无 |
| [TearDown](#teardown) | 无 | 无 | 无 |
| [Visual_10RandomBasicShapes_NoGravity_RunsUntilStopped](#visual-10randombasicshapes-nogravity-runsuntilstopped) | 无 | 无 | 无 |
| [CreateCamera](#createcamera) | 无 | 无 | 无 |
| [CreateStatsText](#createstatstext) | 无 | 无 | 无 |
| [CreatePhysicsWorld](#createphysicsworld) | 无 | 无 | 无 |
| [EnsureGridFitsStressRegion](#ensuregridfitsstressregion) | `settings` | [PhysicsSettings](PhysicsSettings.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [FloatToQ16](#floattoq16) | `value` | float | 调用方传入的业务参数。 |
| [LoadPhysicsSettingsConfig](#loadphysicssettingsconfig) | 无 | 无 | 无 |
| [CreateBounds](#createbounds) | 无 | 无 | 无 |
| [CreateCellGrid](#createcellgrid) | 无 | 无 | 无 |
| [GetCameraPixelWorldHeight](#getcamerapixelworldheight) | `pixels` | float | 调用方传入的业务参数。 |
| [CreateRandomBodies](#createrandombodies) | 无 | 无 | 无 |
| [AddDynamicCircle](#adddynamiccircle) | `posX` | [FP](FP.md) | 调用方传入的业务参数。 |
| [AddDynamicCircle](#adddynamiccircle) | `posY` | [FP](FP.md) | 调用方传入的业务参数。 |
| [AddDynamicCircle](#adddynamiccircle) | `radius` | [FP](FP.md) | 调用方传入的业务参数。 |
| [AddDynamicCircle](#adddynamiccircle) | `velocity` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |
| [AddDynamicCircle](#adddynamiccircle) | `angularVelocity` | [FP](FP.md) | 调用方传入的业务参数。 |
| [AddDynamicCircle](#adddynamiccircle) | `color` | Color | 调用方传入的业务参数。 |
| [AddDynamicPolygon](#adddynamicpolygon) | `posX` | [FP](FP.md) | 调用方传入的业务参数。 |
| [AddDynamicPolygon](#adddynamicpolygon) | `posY` | [FP](FP.md) | 调用方传入的业务参数。 |
| [AddDynamicPolygon](#adddynamicpolygon) | `polygon` | [Polygon](Polygon.md) | 调用方传入的业务参数。 |
| [AddDynamicPolygon](#adddynamicpolygon) | `angle` | [FP](FP.md) | 调用方传入的业务参数。 |
| [AddDynamicPolygon](#adddynamicpolygon) | `velocity` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |
| [AddDynamicPolygon](#adddynamicpolygon) | `angularVelocity` | [FP](FP.md) | 调用方传入的业务参数。 |
| [AddDynamicPolygon](#adddynamicpolygon) | `color` | Color | 调用方传入的业务参数。 |
| [AddDynamicPolygon](#adddynamicpolygon) | `shape` | [BasicShape](BasicShape.md) | 调用方传入的业务参数。 |
| [SetBodyComponents](#setbodycomponents) | `entity` | EcsEntity | ECS 实体或实体索引，用于定位组件数据。 |
| [SetBodyComponents](#setbodycomponents) | `posX` | [FP](FP.md) | 调用方传入的业务参数。 |
| [SetBodyComponents](#setbodycomponents) | `posY` | [FP](FP.md) | 调用方传入的业务参数。 |
| [SetBodyComponents](#setbodycomponents) | `angle` | [FP](FP.md) | 调用方传入的业务参数。 |
| [SetBodyComponents](#setbodycomponents) | `bodyType` | [BodyType](BodyType.md) | 调用方传入的业务参数。 |
| [SetBodyComponents](#setbodycomponents) | `velocity` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |
| [SetBodyComponents](#setbodycomponents) | `angularVelocity` | [FP](FP.md) | 调用方传入的业务参数。 |
| [SetBodyComponents](#setbodycomponents) | `gravityScale` | [FP](FP.md) | 调用方传入的业务参数。 |
| [SetBodyComponents](#setbodycomponents) | `halfW` | [FP](FP.md) | 调用方传入的业务参数。 |
| [SetBodyComponents](#setbodycomponents) | `halfH` | [FP](FP.md) | 调用方传入的业务参数。 |
| [SetBodyComponents](#setbodycomponents) | `invMass` | [FP](FP.md) | 调用方传入的业务参数。 |
| [SetBodyComponents](#setbodycomponents) | `invInertia` | [FP](FP.md) | 调用方传入的业务参数。 |
| [RefreshWorldPointers](#refreshworldpointers) | `minEntityCapacity` | int | ECS 实体或实体索引，用于定位组件数据。 |
| [InitBodyCold](#initbodycold) | `entityIndex` | int | ECS 实体或实体索引，用于定位组件数据。 |
| [InitBodyCold](#initbodycold) | `bodyType` | [BodyType](BodyType.md) | 调用方传入的业务参数。 |
| [InitBodyCold](#initbodycold) | `enableSleep` | bool | 调用方传入的业务参数。 |
| [LinkDynamicBody](#linkdynamicbody) | `entityIndex` | int | ECS 实体或实体索引，用于定位组件数据。 |
| [CreateShape](#createshape) | `entityIndex` | int | ECS 实体或实体索引，用于定位组件数据。 |
| [CreateShape](#createshape) | `slotIndex` | int | 句柄或标识，用于定位存储记录。 |
| [CreateShape](#createshape) | `shapeType` | [ShapeType](ShapeType.md) | 调用方传入的业务参数。 |
| [CreateShape](#createshape) | `posX` | [FP](FP.md) | 调用方传入的业务参数。 |
| [CreateShape](#createshape) | `posY` | [FP](FP.md) | 调用方传入的业务参数。 |
| [CreateShape](#createshape) | `minX` | [FP](FP.md) | 数量、容量或边界参数。 |
| [CreateShape](#createshape) | `minY` | [FP](FP.md) | 数量、容量或边界参数。 |
| [CreateShape](#createshape) | `maxX` | [FP](FP.md) | 数量、容量或边界参数。 |
| [CreateShape](#createshape) | `maxY` | [FP](FP.md) | 数量、容量或边界参数。 |
| [CreateShape](#createshape) | `density` | [FP](FP.md) | 调用方传入的业务参数。 |
| [CreateShape](#createshape) | `centroidX` | [FP](FP.md) | 句柄或标识，用于定位存储记录。 |
| [CreateShape](#createshape) | `centroidY` | [FP](FP.md) | 调用方传入的业务参数。 |
| [CreateShape](#createshape) | `flags` | byte | 调用方传入的业务参数。 |
| [KeepBodiesInsideRegion](#keepbodiesinsideregion) | 无 | 无 | 无 |
| [DumpInvalidRotations](#dumpinvalidrotations) | `stage` | string | 调用方传入的业务参数。 |
| [LogRotationDiagnostic](#logrotationdiagnostic) | `stage` | string | 调用方传入的业务参数。 |
| [LogRotationDiagnostic](#logrotationdiagnostic) | `entity` | EcsEntity | ECS 实体或实体索引，用于定位组件数据。 |
| [LogRotationDiagnostic](#logrotationdiagnostic) | `listIndex` | int | 句柄或标识，用于定位存储记录。 |
| [LogRotationDiagnostic](#logrotationdiagnostic) | `beforeRotC` | long | 调用方传入的业务参数。 |
| [LogRotationDiagnostic](#logrotationdiagnostic) | `beforeRotS` | long | 调用方传入的业务参数。 |
| [LogRotationDiagnostic](#logrotationdiagnostic) | `beforeLenSq` | double | 调用方传入的业务参数。 |
| [LogRotationDiagnostic](#logrotationdiagnostic) | `afterRotC` | long | 调用方传入的业务参数。 |
| [LogRotationDiagnostic](#logrotationdiagnostic) | `afterRotS` | long | 调用方传入的业务参数。 |
| [LogRotationDiagnostic](#logrotationdiagnostic) | `afterLenSq` | double | 调用方传入的业务参数。 |
| [LogRotationDiagnostic](#logrotationdiagnostic) | `posX` | long | 调用方传入的业务参数。 |
| [LogRotationDiagnostic](#logrotationdiagnostic) | `posY` | long | 调用方传入的业务参数。 |
| [LogRotationDiagnostic](#logrotationdiagnostic) | `velX` | long | 调用方传入的业务参数。 |
| [LogRotationDiagnostic](#logrotationdiagnostic) | `velY` | long | 调用方传入的业务参数。 |
| [LogRotationDiagnostic](#logrotationdiagnostic) | `changed` | bool | 调用方传入的业务参数。 |
| [LogRotationDiagnostic](#logrotationdiagnostic) | `rotationChanged` | bool | 调用方传入的业务参数。 |
| [IsSuspiciousRotation](#issuspiciousrotation) | `rotC` | long | 调用方传入的业务参数。 |
| [IsSuspiciousRotation](#issuspiciousrotation) | `rotS` | long | 调用方传入的业务参数。 |
| [IsSuspiciousRotation](#issuspiciousrotation) | `lenSq` | double | `out` 参数，方法会在返回前写入结果。 |
| [RawToDouble](#rawtodouble) | `rawValue` | long | 调用方传入的业务参数。 |
| [SyncVisuals](#syncvisuals) | 无 | 无 | 无 |
| [AddDynamicVisual](#adddynamicvisual) | `entity` | EcsEntity | ECS 实体或实体索引，用于定位组件数据。 |
| [AddDynamicVisual](#adddynamicvisual) | `visual` | GameObject | 调用方传入的业务参数。 |
| [GetVisualLineWidth](#getvisuallinewidth) | `visual` | GameObject | 调用方传入的业务参数。 |
| [GetVisualLineWidth](#getvisuallinewidth) | `fallback` | float | 调用方传入的业务参数。 |
| [UpdateFatAabbVisuals](#updatefataabbvisuals) | 无 | 无 | 无 |
| [TryReadShapeCold](#tryreadshapecold) | `entity` | EcsEntity | ECS 实体或实体索引，用于定位组件数据。 |
| [TryReadShapeCold](#tryreadshapecold) | `slotIndex` | int | 句柄或标识，用于定位存储记录。 |
| [TryReadShapeCold](#tryreadshapecold) | `cold` | [ShapeCold](ShapeCold.md) | `out` 参数，方法会在返回前写入结果。 |
| [TryReadShapeDebugSnapshot](#tryreadshapedebugsnapshot) | `entity` | EcsEntity | ECS 实体或实体索引，用于定位组件数据。 |
| [TryReadShapeDebugSnapshot](#tryreadshapedebugsnapshot) | `slotIndex` | int | 句柄或标识，用于定位存储记录。 |
| [TryReadShapeDebugSnapshot](#tryreadshapedebugsnapshot) | `snapshot` | [ShapeDebugSnapshot](ShapeDebugSnapshot.md) | `out` 参数，方法会在返回前写入结果。 |
| [TryComputeWorldAabb](#trycomputeworldaabb) | `arch` | Archetype* | 调用方传入的业务参数。 |
| [TryComputeWorldAabb](#trycomputeworldaabb) | `chunk` | ArchetypeChunk | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [TryComputeWorldAabb](#trycomputeworldaabb) | `row` | int | 调用方传入的业务参数。 |
| [TryComputeWorldAabb](#trycomputeworldaabb) | `bp` | [ShapeBP](ShapeBP.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [TryComputeWorldAabb](#trycomputeworldaabb) | `minX` | int | `out` 参数，方法会在返回前写入结果。 |
| [TryComputeWorldAabb](#trycomputeworldaabb) | `minY` | int | `out` 参数，方法会在返回前写入结果。 |
| [TryComputeWorldAabb](#trycomputeworldaabb) | `maxX` | int | `out` 参数，方法会在返回前写入结果。 |
| [TryComputeWorldAabb](#trycomputeworldaabb) | `maxY` | int | `out` 参数，方法会在返回前写入结果。 |
| [FillShapeCellSnapshot](#fillshapecellsnapshot) | `snapshot` | [ShapeDebugSnapshot](ShapeDebugSnapshot.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [IsValidCellTrackerId](#isvalidcelltrackerid) | `cellTrackerId` | int | 句柄或标识，用于定位存储记录。 |
| [SyncBodyDebugInfo](#syncbodydebuginfo) | `visualIndex` | int | 句柄或标识，用于定位存储记录。 |
| [SyncBodyDebugInfo](#syncbodydebuginfo) | `entity` | EcsEntity | ECS 实体或实体索引，用于定位组件数据。 |
| [AddUniqueCellId](#adduniquecellid) | `cells` | List<int> | 调用方传入的业务参数。 |
| [AddUniqueCellId](#adduniquecellid) | `cellId` | int | 句柄或标识，用于定位存储记录。 |
| [FormatCellIdList](#formatcellidlist) | `cells` | List<int> | 调用方传入的业务参数。 |
| [FormatIntList](#formatintlist) | `values` | int* | 调用方传入的业务参数。 |
| [FormatIntList](#formatintlist) | `count` | int | 数量、容量或边界参数。 |
| [FormatWorldAabb](#formatworldaabb) | `shape` | [ShapeDebugSnapshot](ShapeDebugSnapshot.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [FormatFatAabb](#formatfataabb) | `shape` | [ShapeDebugSnapshot](ShapeDebugSnapshot.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [FormatLocalAabb](#formatlocalaabb) | `shape` | [ShapeDebugSnapshot](ShapeDebugSnapshot.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [FormatAabb](#formataabb) | `minX` | int | 数量、容量或边界参数。 |
| [FormatAabb](#formataabb) | `minY` | int | 数量、容量或边界参数。 |
| [FormatAabb](#formataabb) | `maxX` | int | 数量、容量或边界参数。 |
| [FormatAabb](#formataabb) | `maxY` | int | 数量、容量或边界参数。 |
| [PackShapeId](#packshapeid) | `entityIndex` | int | ECS 实体或实体索引，用于定位组件数据。 |
| [PackShapeId](#packshapeid) | `slotIndex` | int | 句柄或标识，用于定位存储记录。 |
| [GetPackedShapeEntityIndex](#getpackedshapeentityindex) | `packedShapeId` | int | 句柄或标识，用于定位存储记录。 |
| [GetPackedShapeSlotIndex](#getpackedshapeslotindex) | `packedShapeId` | int | 句柄或标识，用于定位存储记录。 |
| [ComputeAnchorCell](#computeanchorcell) | `worldMinX` | int | 调用方传入的业务参数。 |
| [ComputeAnchorCell](#computeanchorcell) | `worldMinY` | int | 调用方传入的业务参数。 |
| [ComputeWorldAabb](#computeworldaabb) | `bp` | [ShapeBP](ShapeBP.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [ComputeWorldAabb](#computeworldaabb) | `posX` | int | 调用方传入的业务参数。 |
| [ComputeWorldAabb](#computeworldaabb) | `posY` | int | 调用方传入的业务参数。 |
| [ComputeWorldAabb](#computeworldaabb) | `rotC` | int | 调用方传入的业务参数。 |
| [ComputeWorldAabb](#computeworldaabb) | `rotS` | int | 调用方传入的业务参数。 |
| [ComputeWorldAabb](#computeworldaabb) | `minX` | int | `out` 参数，方法会在返回前写入结果。 |
| [ComputeWorldAabb](#computeworldaabb) | `minY` | int | `out` 参数，方法会在返回前写入结果。 |
| [ComputeWorldAabb](#computeworldaabb) | `maxX` | int | `out` 参数，方法会在返回前写入结果。 |
| [ComputeWorldAabb](#computeworldaabb) | `maxY` | int | `out` 参数，方法会在返回前写入结果。 |
| [MulQ16](#mulq16) | `a` | int | 调用方传入的业务参数。 |
| [MulQ16](#mulq16) | `b` | int | 调用方传入的业务参数。 |
| [Clamp](#clamp) | `value` | int | 调用方传入的业务参数。 |
| [Clamp](#clamp) | `min` | int | 数量、容量或边界参数。 |
| [Clamp](#clamp) | `max` | int | 数量、容量或边界参数。 |
| [MakePairKey](#makepairkey) | `packedShapeIdA` | int | 调用方传入的业务参数。 |
| [MakePairKey](#makepairkey) | `packedShapeIdB` | int | 调用方传入的业务参数。 |
| [UpdateVisualPairColors](#updatevisualpaircolors) | 无 | 无 | 无 |
| [RefreshPairDebugState](#refreshpairdebugstate) | 无 | 无 | 无 |
| [MarkBroadPhasePairs](#markbroadphasepairs) | 无 | 无 | 无 |
| [MarkBroadPhasePair](#markbroadphasepair) | `buf` | [CellNarrowBuffer](CellNarrowBuffer.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [MarkBroadPhasePair](#markbroadphasepair) | `localA` | int | 调用方传入的业务参数。 |
| [MarkBroadPhasePair](#markbroadphasepair) | `localB` | int | 调用方传入的业务参数。 |
| [MarkBroadPhasePair](#markbroadphasepair) | `cellId` | int | 句柄或标识，用于定位存储记录。 |
| [MarkNarrowPhaseContacts](#marknarrowphasecontacts) | 无 | 无 | 无 |
| [MarkSensorOverlaps](#marksensoroverlaps) | 无 | 无 | 无 |
| [MarkVisualBroadPhasePair](#markvisualbroadphasepair) | `entityIndex` | int | ECS 实体或实体索引，用于定位组件数据。 |
| [MarkVisualBroadPhasePair](#markvisualbroadphasepair) | `cellId` | int | 句柄或标识，用于定位存储记录。 |
| [MarkVisualNarrowPhaseContact](#markvisualnarrowphasecontact) | `entityIndex` | int | ECS 实体或实体索引，用于定位组件数据。 |
| [MarkVisualNarrowPhaseContact](#markvisualnarrowphasecontact) | `cellId` | int | 句柄或标识，用于定位存储记录。 |
| [MarkVisualSensorOverlap](#markvisualsensoroverlap) | `entityIndex` | int | ECS 实体或实体索引，用于定位组件数据。 |
| [MarkVisualSensorOverlap](#markvisualsensoroverlap) | `cellId` | int | 句柄或标识，用于定位存储记录。 |
| [SetVisualColor](#setvisualcolor) | `visual` | GameObject | 调用方传入的业务参数。 |
| [SetVisualColor](#setvisualcolor) | `color` | Color | 调用方传入的业务参数。 |
| [UpdateStatsText](#updatestatstext) | 无 | 无 | 无 |
| [CountBroadPhasePairs](#countbroadphasepairs) | `ddPairs` | int | `out` 参数，方法会在返回前写入结果。 |
| [CountBroadPhasePairs](#countbroadphasepairs) | `dsPairs` | int | `out` 参数，方法会在返回前写入结果。 |
| [CountContactOutputs](#countcontactoutputs) | 无 | 无 | 无 |
| [CountSensorOutputs](#countsensoroutputs) | 无 | 无 | 无 |
| [LogCellBodyCountsIfNeeded](#logcellbodycountsifneeded) | 无 | 无 | 无 |
| [LogCellBodyCounts](#logcellbodycounts) | 无 | 无 | 无 |
| [EnsureCellBodyCountsCapacity](#ensurecellbodycountscapacity) | `cellCount` | int | 数量、容量或边界参数。 |
| [CellAlreadyCountedForBody](#cellalreadycountedforbody) | `cellIndices` | int* | 调用方传入的业务参数。 |
| [CellAlreadyCountedForBody](#cellalreadycountedforbody) | `currentSlot` | int | 调用方传入的业务参数。 |
| [CellAlreadyCountedForBody](#cellalreadycountedforbody) | `cellId` | int | 句柄或标识，用于定位存储记录。 |
| [InitializeTraceDocument](#initializetracedocument) | 无 | 无 | 无 |
| [InitializeAnalysisDocument](#initializeanalysisdocument) | 无 | 无 | 无 |
| [FinishAnalysisDocument](#finishanalysisdocument) | 无 | 无 | 无 |
| [FinishTraceDocument](#finishtracedocument) | 无 | 无 | 无 |
| [WriteTraceSnapshotIfNeeded](#writetracesnapshotifneeded) | 无 | 无 | 无 |
| [WriteTraceSnapshot](#writetracesnapshot) | 无 | 无 | 无 |
| [RebuildNarrowPhaseTraceCache](#rebuildnarrowphasetracecache) | 无 | 无 | 无 |
| [AddNarrowPhaseTrace](#addnarrowphasetrace) | `packedShapeIdA` | int | 调用方传入的业务参数。 |
| [AddNarrowPhaseTrace](#addnarrowphasetrace) | `packedShapeIdB` | int | 调用方传入的业务参数。 |
| [AddNarrowPhaseTrace](#addnarrowphasetrace) | `cellId` | int | 句柄或标识，用于定位存储记录。 |
| [AddNarrowPhaseTrace](#addnarrowphasetrace) | `hasContact` | bool | 调用方传入的业务参数。 |
| [AddNarrowPhaseTrace](#addnarrowphasetrace) | `hasSensorOverlap` | bool | 调用方传入的业务参数。 |
| [AddNarrowPhaseTrace](#addnarrowphasetrace) | `pointCount` | int | 数量、容量或边界参数。 |
| [AddNarrowPhaseTrace](#addnarrowphasetrace) | `pairTypeTag` | byte | 调用方传入的业务参数。 |
| [AddNarrowPhaseTrace](#addnarrowphasetrace) | `flagsA` | byte | 调用方传入的业务参数。 |
| [AddNarrowPhaseTrace](#addnarrowphasetrace) | `flagsB` | byte | 调用方传入的业务参数。 |
| [WriteAnalysisSnapshot](#writeanalysissnapshot) | `ddPairs` | int | 调用方传入的业务参数。 |
| [WriteAnalysisSnapshot](#writeanalysissnapshot) | `dsPairs` | int | 调用方传入的业务参数。 |
| [WriteAnalysisSnapshot](#writeanalysissnapshot) | `contactOutputs` | int | 调用方传入的业务参数。 |
| [WriteAnalysisSnapshot](#writeanalysissnapshot) | `sensorOutputs` | int | 调用方传入的业务参数。 |
| [CollectAnalysisShapes](#collectanalysisshapes) | `shapes` | List<[ShapeDebugSnapshot](ShapeDebugSnapshot.md)> | `out` 参数，方法会在返回前写入结果。 |
| [CollectAnalysisShapes](#collectanalysisshapes) | `shapeById` | Dictionary<int, [ShapeDebugSnapshot](ShapeDebugSnapshot.md)> | `out` 参数，方法会在返回前写入结果。 |
| [AddAnalysisShape](#addanalysisshape) | `shapes` | List<[ShapeDebugSnapshot](ShapeDebugSnapshot.md)> | 调用方传入的业务参数。 |
| [AddAnalysisShape](#addanalysisshape) | `shapeById` | Dictionary<int, [ShapeDebugSnapshot](ShapeDebugSnapshot.md)> | 句柄或标识，用于定位存储记录。 |
| [AddAnalysisShape](#addanalysisshape) | `shape` | [ShapeDebugSnapshot](ShapeDebugSnapshot.md) | 调用方传入的业务参数。 |
| [CollectUnityAnalysisPairs](#collectunityanalysispairs) | `shapeById` | Dictionary<int, [ShapeDebugSnapshot](ShapeDebugSnapshot.md)> | 句柄或标识，用于定位存储记录。 |
| [CollectUnityAnalysisPairs](#collectunityanalysispairs) | `maxRows` | int | 数量、容量或边界参数。 |
| [CollectUnityAnalysisPairs](#collectunityanalysispairs) | `totalRows` | int | `out` 参数，方法会在返回前写入结果。 |
| [BuildUnityAnalysisPair](#buildunityanalysispair) | `buf` | [CellNarrowBuffer](CellNarrowBuffer.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [BuildUnityAnalysisPair](#buildunityanalysispair) | `cellId` | int | 句柄或标识，用于定位存储记录。 |
| [BuildUnityAnalysisPair](#buildunityanalysispair) | `pairType` | byte | 调用方传入的业务参数。 |
| [BuildUnityAnalysisPair](#buildunityanalysispair) | `localA` | int | 调用方传入的业务参数。 |
| [BuildUnityAnalysisPair](#buildunityanalysispair) | `localB` | int | 调用方传入的业务参数。 |
| [BuildUnityAnalysisPair](#buildunityanalysispair) | `shapeById` | Dictionary<int, [ShapeDebugSnapshot](ShapeDebugSnapshot.md)> | 句柄或标识，用于定位存储记录。 |
| [GetAnalysisShapeSnapshot](#getanalysisshapesnapshot) | `shapeById` | Dictionary<int, [ShapeDebugSnapshot](ShapeDebugSnapshot.md)> | 句柄或标识，用于定位存储记录。 |
| [GetAnalysisShapeSnapshot](#getanalysisshapesnapshot) | `packedShapeId` | int | 句柄或标识，用于定位存储记录。 |
| [WorldAabbOverlaps](#worldaabboverlaps) | `a` | [ShapeDebugSnapshot](ShapeDebugSnapshot.md) | 调用方传入的业务参数。 |
| [WorldAabbOverlaps](#worldaabboverlaps) | `b` | [ShapeDebugSnapshot](ShapeDebugSnapshot.md) | 调用方传入的业务参数。 |
| [PredictAnalysisAabbNarrow](#predictanalysisaabbnarrow) | `a` | [ShapeDebugSnapshot](ShapeDebugSnapshot.md) | 调用方传入的业务参数。 |
| [PredictAnalysisAabbNarrow](#predictanalysisaabbnarrow) | `b` | [ShapeDebugSnapshot](ShapeDebugSnapshot.md) | 调用方传入的业务参数。 |
| [NormalizeAnalysisPair](#normalizeanalysispair) | `pairType` | byte | 调用方传入的业务参数。 |
| [NormalizeAnalysisPair](#normalizeanalysispair) | `shapeA` | [ShapeDebugSnapshot](ShapeDebugSnapshot.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [NormalizeAnalysisPair](#normalizeanalysispair) | `shapeB` | [ShapeDebugSnapshot](ShapeDebugSnapshot.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [CountAnalysisPairsByType](#countanalysispairsbytype) | `pairs` | List<[AnalysisPairSnapshot](AnalysisPairSnapshot.md)> | 调用方传入的业务参数。 |
| [CountAnalysisPairsByType](#countanalysispairsbytype) | `pairType` | byte | 调用方传入的业务参数。 |
| [IncrementCounter](#incrementcounter) | `counter` | Dictionary<string, int> | 数量、容量或边界参数。 |
| [IncrementCounter](#incrementcounter) | `key` | string | 调用方传入的业务参数。 |
| [AppendAnalysisMetricTable](#appendanalysismetrictable) | `ddPairs` | int | 调用方传入的业务参数。 |
| [AppendAnalysisMetricTable](#appendanalysismetrictable) | `dsPairs` | int | 调用方传入的业务参数。 |
| [AppendAnalysisMetricTable](#appendanalysismetrictable) | `contactOutputs` | int | 调用方传入的业务参数。 |
| [AppendAnalysisMetricTable](#appendanalysismetrictable) | `sensorOutputs` | int | 调用方传入的业务参数。 |
| [AppendAnalysisMetricTable](#appendanalysismetrictable) | `unityPairRows` | int | 调用方传入的业务参数。 |
| [AppendAnalysisMetricTable](#appendanalysismetrictable) | `pairRowsComplete` | bool | 调用方传入的业务参数。 |
| [AppendAnalysisMetricTable](#appendanalysismetrictable) | `pipelineDD` | int | 调用方传入的业务参数。 |
| [AppendAnalysisMetricTable](#appendanalysismetrictable) | `pipelineDS` | int | 调用方传入的业务参数。 |
| [AppendAnalysisMetricTable](#appendanalysismetrictable) | `pipelineTotal` | int | 调用方传入的业务参数。 |
| [AppendAnalysisMetricTable](#appendanalysismetrictable) | `shapeCount` | int | 数量、容量或边界参数。 |
| [AppendAnalysisCounterTable](#appendanalysiscountertable) | `keyHeader` | string | 调用方传入的业务参数。 |
| [AppendAnalysisCounterTable](#appendanalysiscountertable) | `valueHeader` | string | 调用方传入的业务参数。 |
| [AppendAnalysisCounterTable](#appendanalysiscountertable) | `counter` | Dictionary<string, int> | 数量、容量或边界参数。 |
| [AppendUnityPipelineAnalysisPairRows](#appendunitypipelineanalysispairrows) | `unityPairs` | List<[AnalysisPairSnapshot](AnalysisPairSnapshot.md)> | 调用方传入的业务参数。 |
| [AppendUnityPipelineAnalysisPairRows](#appendunitypipelineanalysispairrows) | `unityTotalRows` | int | 调用方传入的业务参数。 |
| [AppendAnalysisMetadataRow](#appendanalysismetadatarow) | `key` | string | 调用方传入的业务参数。 |
| [AppendAnalysisMetadataRow](#appendanalysismetadatarow) | `value` | int | 调用方传入的业务参数。 |
| [AppendAnalysisMetadataRow](#appendanalysismetadatarow) | `key` | string | 调用方传入的业务参数。 |
| [AppendAnalysisMetadataRow](#appendanalysismetadatarow) | `value` | string | 调用方传入的业务参数。 |
| [AppendAnalysisTableRow](#appendanalysistablerow) | `key` | string | 调用方传入的业务参数。 |
| [AppendAnalysisTableRow](#appendanalysistablerow) | `value` | int | 调用方传入的业务参数。 |
| [AppendAnalysisTableRow](#appendanalysistablerow) | `key` | string | 调用方传入的业务参数。 |
| [AppendAnalysisTableRow](#appendanalysistablerow) | `value` | string | 调用方传入的业务参数。 |
| [AppendBodyTraceTable](#appendbodytracetable) | 无 | 无 | 无 |
| [AppendBroadPhasePairTraceTable](#appendbroadphasepairtracetable) | 无 | 无 | 无 |
| [AppendBroadPhasePairTraceRow](#appendbroadphasepairtracerow) | `buf` | [CellNarrowBuffer](CellNarrowBuffer.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [AppendBroadPhasePairTraceRow](#appendbroadphasepairtracerow) | `cellId` | int | 句柄或标识，用于定位存储记录。 |
| [AppendBroadPhasePairTraceRow](#appendbroadphasepairtracerow) | `pairType` | byte | 调用方传入的业务参数。 |
| [AppendBroadPhasePairTraceRow](#appendbroadphasepairtracerow) | `localA` | int | 调用方传入的业务参数。 |
| [AppendBroadPhasePairTraceRow](#appendbroadphasepairtracerow) | `localB` | int | 调用方传入的业务参数。 |
| [FormatPairType](#formatpairtype) | `pairType` | byte | 调用方传入的业务参数。 |
| [FormatShapeId](#formatshapeid) | `packedShapeId` | int | 句柄或标识，用于定位存储记录。 |
| [FormatTraceCellText](#formattracecelltext) | `cells` | string | 调用方传入的业务参数。 |
| [CountTouchingContacts](#counttouchingcontacts) | 无 | 无 | 无 |
| [CountApproxBodyOverlaps](#countapproxbodyoverlaps) | 无 | 无 | 无 |
| [CreateCircleVisual](#createcirclevisual) | `name` | string | 调用方传入的业务参数。 |
| [CreateCircleVisual](#createcirclevisual) | `radius` | float | 调用方传入的业务参数。 |
| [CreateCircleVisual](#createcirclevisual) | `color` | Color | 调用方传入的业务参数。 |
| [CreatePolygonVisual](#createpolygonvisual) | `name` | string | 调用方传入的业务参数。 |
| [CreatePolygonVisual](#createpolygonvisual) | `polygon` | [Polygon](Polygon.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [CreatePolygonVisual](#createpolygonvisual) | `color` | Color | 调用方传入的业务参数。 |
| [CreateFatAabbVisual](#createfataabbvisual) | `name` | string | 调用方传入的业务参数。 |
| [CreateFatAabbVisual](#createfataabbvisual) | `lineWidth` | float | 调用方传入的业务参数。 |
| [SetRectangleLinePoints](#setrectanglelinepoints) | `visual` | GameObject | 调用方传入的业务参数。 |
| [SetRectangleLinePoints](#setrectanglelinepoints) | `minX` | float | 数量、容量或边界参数。 |
| [SetRectangleLinePoints](#setrectanglelinepoints) | `minY` | float | 数量、容量或边界参数。 |
| [SetRectangleLinePoints](#setrectanglelinepoints) | `maxX` | float | 数量、容量或边界参数。 |
| [SetRectangleLinePoints](#setrectanglelinepoints) | `maxY` | float | 数量、容量或边界参数。 |
| [MakeTriangle](#maketriangle) | `radius` | [FP](FP.md) | 调用方传入的业务参数。 |
| [ToPolygonGeo](#topolygongeo) | `polygon` | [Polygon](Polygon.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [ToPolygonGeoSlot1](#topolygongeoslot1) | `polygon` | [Polygon](Polygon.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [GetPolygonAabb](#getpolygonaabb) | `polygon` | [Polygon](Polygon.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [GetPolygonAabb](#getpolygonaabb) | `minX` | [FP](FP.md) | `out` 参数，方法会在返回前写入结果。 |
| [GetPolygonAabb](#getpolygonaabb) | `minY` | [FP](FP.md) | `out` 参数，方法会在返回前写入结果。 |
| [GetPolygonAabb](#getpolygonaabb) | `maxX` | [FP](FP.md) | `out` 参数，方法会在返回前写入结果。 |
| [GetPolygonAabb](#getpolygonaabb) | `maxY` | [FP](FP.md) | `out` 参数，方法会在返回前写入结果。 |
| [InverseOrZero](#inverseorzero) | `value` | [FP](FP.md) | 调用方传入的业务参数。 |
| [MaxAbs](#maxabs) | `a` | [FP](FP.md) | 调用方传入的业务参数。 |
| [MaxAbs](#maxabs) | `b` | [FP](FP.md) | 调用方传入的业务参数。 |
| [Abs](#abs) | `value` | [FP](FP.md) | 调用方传入的业务参数。 |
| [NextRange](#nextrange) | `random` | System.Random | 调用方传入的业务参数。 |
| [NextRange](#nextrange) | `min` | float | 数量、容量或边界参数。 |
| [NextRange](#nextrange) | `max` | float | 数量、容量或边界参数。 |

### 内部引用

[AnalysisPairSnapshot](AnalysisPairSnapshot.md), [BasicShape](BasicShape.md), [BodyType](BodyType.md), [CellNarrowBuffer](CellNarrowBuffer.md), [FP](FP.md), [FVector2](FVector2.md), [NarrowPhasePairTrace](NarrowPhasePairTrace.md), [PhysicsSettings](PhysicsSettings.md), [PhysicsSettingsConfig](PhysicsSettingsConfig.md), [PhysicsWorld](PhysicsWorld.md), [Polygon](Polygon.md), [PolygonGeo_0](PolygonGeo_0.md), [PolygonGeo_1](PolygonGeo_1.md), [RandomCollision1000BodyDebugInfo](RandomCollision1000BodyDebugInfo.md), [ShapeBP](ShapeBP.md), [ShapeCold](ShapeCold.md), [ShapeDebugSnapshot](ShapeDebugSnapshot.md), [ShapeType](ShapeType.md)

## SetUp

- 签名:

```csharp
public void SetUp()
```

- 源码位置: [Tests/PlayMode/RandomCollision1000VisualTest.cs:144](../Tests/PlayMode/RandomCollision1000VisualTest.cs)
- 返回值: 无返回值

### 入参

无

### 伪代码

1. 调用 `_dynamicEntities.Clear(...)`.
2. 调用 `_dynamicVisuals.Clear(...)`.
3. 调用 `_fatAabbVisuals.Clear(...)`.
4. 调用 `_dynamicVisualBroadPhasePairs.Clear(...)`.
5. 调用 `_dynamicVisualNarrowPhaseContacts.Clear(...)`.
6. 调用 `_dynamicVisualBroadPhasePairCounts.Clear(...)`.
7. 调用 `_dynamicVisualNarrowPhaseContactCounts.Clear(...)`.
8. 调用 `_dynamicVisualSensorOverlapCounts.Clear(...)`.
9. 调用 `_dynamicVisualBroadPhaseCellIds.Clear(...)`.
10. 调用 `_dynamicVisualNarrowPhaseCellIds.Clear(...)`.
11. 调用 `_dynamicVisualSensorCellIds.Clear(...)`.
12. 调用 `_visualIndexByEntityIndex.Clear(...)`.
13. 调用 `_bodyInfoByEntityIndex.Clear(...)`.
14. 调用 `_narrowPhaseTraceByPairKey.Clear(...)`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

## TearDown

- 签名:

```csharp
public void TearDown()
```

- 源码位置: [Tests/PlayMode/RandomCollision1000VisualTest.cs:180](../Tests/PlayMode/RandomCollision1000VisualTest.cs)
- 返回值: 无返回值

### 入参

无

### 伪代码

1. 调用 `FinishTraceDocument(...)`.
2. 循环处理 `for (int i = 0; i < _ownedObjects.Count; i++)`.
3. 如果满足 `_ownedObjects[i] != null`，进入条件分支。
4. 调用 `UnityEngine.Object.Destroy(...)`.
5. 调用 `_ownedObjects.Clear(...)`.
6. 调用 `_dynamicEntities.Clear(...)`.
7. 调用 `_dynamicVisuals.Clear(...)`.
8. 调用 `_fatAabbVisuals.Clear(...)`.
9. 调用 `_dynamicVisualBroadPhasePairs.Clear(...)`.
10. 调用 `_dynamicVisualNarrowPhaseContacts.Clear(...)`.
11. 调用 `_dynamicVisualBroadPhasePairCounts.Clear(...)`.
12. 调用 `_dynamicVisualNarrowPhaseContactCounts.Clear(...)`.
13. 调用 `_dynamicVisualSensorOverlapCounts.Clear(...)`.
14. 调用 `_dynamicVisualBroadPhaseCellIds.Clear(...)`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

## Visual_10RandomBasicShapes_NoGravity_RunsUntilStopped

- 签名:

```csharp
public IEnumerator Visual_10RandomBasicShapes_NoGravity_RunsUntilStopped()
```

- 源码位置: [Tests/PlayMode/RandomCollision1000VisualTest.cs:225](../Tests/PlayMode/RandomCollision1000VisualTest.cs)
- 返回值: `IEnumerator`

### 入参

无

### 伪代码

1. 调用 `CreatePhysicsWorld(...)`.
2. 调用 `CreateCellGrid(...)`.
3. 调用 `CreateBounds(...)`.
4. 调用 `CreateRandomBodies(...)`.
5. 调用 `InitializeTraceDocument(...)`.
6. 调用 `Assert.That(...)`.
7. 循环处理 `while (true)`.
8. 调用 `DumpInvalidRotations(...)`.
9. 调用 `_world.Step(...)`.
10. 执行 `_simulationStepIndex++;`.
11. 调用 `DumpInvalidRotations(...)`.
12. 调用 `WriteTraceSnapshotIfNeeded(...)`.
13. 调用 `LogCellBodyCountsIfNeeded(...)`.
14. 调用 `KeepBodiesInsideRegion(...)`.

### 代码注解

- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

## CreateCamera

- 签名:

```csharp
void CreateCamera()
```

- 源码位置: [Tests/PlayMode/RandomCollision1000VisualTest.cs:254](../Tests/PlayMode/RandomCollision1000VisualTest.cs)
- 返回值: 无返回值

### 入参

无

### 伪代码

1. 更新 `var cameraObject`.
2. 调用 `_ownedObjects.Add(...)`.
3. 更新 `_camera`.
4. 更新 `_camera.orthographic`.
5. 更新 `_camera.orthographicSize`.
6. 更新 `_camera.transform.position`.
7. 更新 `_camera.backgroundColor`.
8. 更新 `_camera.clearFlags`.
9. 更新 `cameraObject.tag`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

## CreateStatsText

- 签名:

```csharp
void CreateStatsText()
```

- 源码位置: [Tests/PlayMode/RandomCollision1000VisualTest.cs:268](../Tests/PlayMode/RandomCollision1000VisualTest.cs)
- 返回值: 无返回值

### 入参

无

### 伪代码

1. 更新 `var textObject`.
2. 调用 `_ownedObjects.Add(...)`.
3. 更新 `_statsText`.
4. 更新 `_statsText.anchor`.
5. 更新 `_statsText.alignment`.
6. 更新 `_statsText.characterSize`.
7. 更新 `_statsText.fontSize`.
8. 更新 `_statsText.color`.
9. 更新 `_statsText.text`.
10. 更新 `textObject.transform.position`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

## CreatePhysicsWorld

- 签名:

```csharp
void CreatePhysicsWorld()
```

- 源码位置: [Tests/PlayMode/RandomCollision1000VisualTest.cs:283](../Tests/PlayMode/RandomCollision1000VisualTest.cs)
- 返回值: 无返回值

### 入参

无

### 伪代码

1. 更新 `PhysicsSettingsConfig config`.
2. 执行 `PhysicsSettings settings;`.
3. 如果满足 `config != null`，进入条件分支。
4. 更新 `settings`.
5. 调用 `UnityEngine.Debug.Log(...)`.
6. 执行 `$"[RandomCollision1000] Loaded PhysicsSettingsConfig '{config.name}'. " +`.
7. 更新 `$"Grid`.
8. 更新 `$"JobCompletionLog`.
9. 执行 `else`.
10. 更新 `settings`.
11. 更新 `settings.Gravity`.
12. 调用 `settings.SetEstimatedGridFromRadius(...)`.
13. 调用 `FP.FromFloat(...)`.
14. 调用 `FP.FromFloat(...)`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[FP](FP.md), [FVector2](FVector2.md), [PhysicsSettings](PhysicsSettings.md), [PhysicsSettingsConfig](PhysicsSettingsConfig.md), [PhysicsWorld](PhysicsWorld.md)

## EnsureGridFitsStressRegion

- 签名:

```csharp
static void EnsureGridFitsStressRegion(ref PhysicsSettings settings)
```

- 源码位置: [Tests/PlayMode/RandomCollision1000VisualTest.cs:316](../Tests/PlayMode/RandomCollision1000VisualTest.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `settings` | ref [PhysicsSettings](PhysicsSettings.md) | `ref` 参数，方法会直接读写调用方传入的值。 |

### 伪代码

1. 更新 `float currentCellSize`.
2. 更新 `float currentWidth`.
3. 更新 `float currentHeight`.
4. 更新 `int currentCellCount`.
5. 更新 `int minCellCountForDensity`.
6. 执行 `(BodyCount + TargetBodiesPerCellForGrid - 1) / TargetBodiesPerCellForGrid;`.
7. 更新 `bool invalidGrid`.
8. 更新 `settings.GridCellSize <`.
9. 更新 `settings.GridW <`.
10. 更新 `settings.GridH <`.
11. 更新 `bool missesRegion`.
12. 执行 `currentWidth < RegionRight ||`.
13. 执行 `currentHeight < RegionTop;`.
14. 更新 `bool tooCoarseForStress`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[PhysicsSettings](PhysicsSettings.md)

## FloatToQ16

- 签名:

```csharp
static int FloatToQ16(float value)
```

- 源码位置: [Tests/PlayMode/RandomCollision1000VisualTest.cs:357](../Tests/PlayMode/RandomCollision1000VisualTest.cs)
- 返回值: `int`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `value` | float | 调用方传入的业务参数。 |

### 伪代码

1. 如果满足 `value <= 0f`，进入条件分支。
2. 返回 `0`.
3. 更新 `double q16`.
4. 如果满足 `q16 >= int.MaxValue`，进入条件分支。
5. 返回 `int.MaxValue`.
6. 返回 `Mathf.RoundToInt((float)q16)`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

## LoadPhysicsSettingsConfig

- 签名:

```csharp
static PhysicsSettingsConfig LoadPhysicsSettingsConfig()
```

- 源码位置: [Tests/PlayMode/RandomCollision1000VisualTest.cs:369](../Tests/PlayMode/RandomCollision1000VisualTest.cs)
- 返回值: `[PhysicsSettingsConfig](PhysicsSettingsConfig.md)`

### 入参

无

### 伪代码

1. 更新 `PhysicsSettingsConfig config`.
2. 调用 `Resources.Load<PhysicsSettingsConfig>(...)`.
3. 如果满足 `config != null`，进入条件分支。
4. 调用 `UnityEngine.Debug.Log(...)`.
5. 执行 `$"[RandomCollision1000] Loaded PhysicsSettingsConfig from Resources/{PhysicsSettingsConfig.DefaultResourcesPath}.");`.
6. 返回 `config`.
7. 执行 `#if UNITY_EDITOR`.
8. 更新 `config`.
9. 如果满足 `config != null`，进入条件分支。
10. 调用 `UnityEngine.Debug.Log(...)`.
11. 返回 `config`.
12. 更新 `string[] guids`.
13. 如果满足 `guids == null || guids.Length == 0`，进入条件分支。
14. 返回 `null`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[PhysicsSettingsConfig](PhysicsSettingsConfig.md)

## CreateBounds

- 签名:

```csharp
void CreateBounds()
```

- 源码位置: [Tests/PlayMode/RandomCollision1000VisualTest.cs:425](../Tests/PlayMode/RandomCollision1000VisualTest.cs)
- 返回值: 无返回值

### 入参

无

### 伪代码

1. 更新 `var bounds`.
2. 调用 `Vector3(...)`.
3. 调用 `Vector3(...)`.
4. 调用 `Vector3(...)`.
5. 调用 `Vector3(...)`.
6. 调用 `_ownedObjects.Add(...)`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

## CreateCellGrid

- 签名:

```csharp
void CreateCellGrid()
```

- 源码位置: [Tests/PlayMode/RandomCollision1000VisualTest.cs:437](../Tests/PlayMode/RandomCollision1000VisualTest.cs)
- 返回值: 无返回值

### 入参

无

### 伪代码

1. 更新 `float cellSize`.
2. 更新 `float width`.
3. 更新 `float height`.
4. 更新 `float lineWidth`.
5. 循环处理 `for (int x = 0; x <= _world.BroadPhase.GridW; x++)`.
6. 更新 `float px`.
7. 更新 `var points`.
8. 调用 `Vector3(...)`.
9. 调用 `Vector3(...)`.
10. 调用 `_ownedObjects.Add(...)`.
11. 循环处理 `for (int y = 0; y <= _world.BroadPhase.GridH; y++)`.
12. 更新 `float py`.
13. 更新 `var points`.
14. 调用 `Vector3(...)`.

### 代码注解

- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

## GetCameraPixelWorldHeight

- 签名:

```csharp
float GetCameraPixelWorldHeight(float pixels)
```

- 源码位置: [Tests/PlayMode/RandomCollision1000VisualTest.cs:467](../Tests/PlayMode/RandomCollision1000VisualTest.cs)
- 返回值: `float`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `pixels` | float | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `int pixelHeight`.
2. 如果满足 `_camera == null || !_camera.orthographic || pixelHeight <= 0`，进入条件分支。
3. 返回 `0.08f`.
4. 返回 `Mathf.Max(0.01f, _camera.orthographicSize * 2f * pixels / pixelHeight)`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

## CreateRandomBodies

- 签名:

```csharp
void CreateRandomBodies()
```

- 源码位置: [Tests/PlayMode/RandomCollision1000VisualTest.cs:476](../Tests/PlayMode/RandomCollision1000VisualTest.cs)
- 返回值: 无返回值

### 入参

无

### 伪代码

1. 更新 `int randomSeed`.
2. 更新 `var random`.
3. 调用 `UnityEngine.Debug.Log(...)`.
4. 更新 `float spawnLeft`.
5. 更新 `float spawnRight`.
6. 更新 `float spawnBottom`.
7. 更新 `float spawnTop`.
8. 循环处理 `for (int i = 0; i < BodyCount; i++)`.
9. 更新 `float x`.
10. 更新 `float y`.
11. 更新 `float radius`.
12. 更新 `float speed`.
13. 更新 `float direction`.
14. 更新 `float angle`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[BasicShape](BasicShape.md), [Circle](Circle.md), [ConvexHullBuilder](ConvexHullBuilder.md), [FP](FP.md), [FVector2](FVector2.md), [Polygon](Polygon.md)

## AddDynamicCircle

- 签名:

```csharp
EcsEntity AddDynamicCircle(FP posX, FP posY, FP radius, FVector2 velocity, FP angularVelocity, Color color)
```

- 源码位置: [Tests/PlayMode/RandomCollision1000VisualTest.cs:520](../Tests/PlayMode/RandomCollision1000VisualTest.cs)
- 返回值: `EcsEntity`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `posX` | [FP](FP.md) | 调用方传入的业务参数。 |
| `posY` | [FP](FP.md) | 调用方传入的业务参数。 |
| `radius` | [FP](FP.md) | 调用方传入的业务参数。 |
| `velocity` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |
| `angularVelocity` | [FP](FP.md) | 调用方传入的业务参数。 |
| `color` | Color | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `var sig`.
2. 执行 `PhysTransform, PhysMotion, PhysMassProps, PhysForceAccum,`.
3. 调用 `ShapeBP_S0>(...)`.
4. 调用 `sig.Set(...)`.
5. 调用 `sig.Set(...)`.
6. 调用 `sig.Set(...)`.
7. 调用 `sig.Set(...)`.
8. 调用 `sig.Set(...)`.
9. 更新 `EcsEntity entity`.
10. 更新 `int entityIndex`.
11. 调用 `RefreshWorldPointers(...)`.
12. 更新 `FP density`.
13. 更新 `FP area`.
14. 更新 `FP mass`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[BodyType](BodyType.md), [Circle](Circle.md), [CircleGeo_0](CircleGeo_0.md), [CircleGeo_1](CircleGeo_1.md), [FP](FP.md), [FVector2](FVector2.md), [PhysBodyState](PhysBodyState.md), [PhysForceAccum](PhysForceAccum.md), [PhysMassProps](PhysMassProps.md), [PhysMotion](PhysMotion.md), [PhysTransform](PhysTransform.md), [ShapeBPFlags](ShapeBPFlags.md), [ShapeBP_S0](ShapeBP_S0.md), [ShapeBP_S1](ShapeBP_S1.md), [ShapeCold_S0](ShapeCold_S0.md), [ShapeCold_S1](ShapeCold_S1.md), [ShapeMat_S0](ShapeMat_S0.md), [ShapeMat_S1](ShapeMat_S1.md), [ShapeType](ShapeType.md)

## AddDynamicPolygon

- 签名:

```csharp
EcsEntity AddDynamicPolygon( FP posX, FP posY, Polygon polygon, FP angle, FVector2 velocity, FP angularVelocity, Color color, BasicShape shape)
```

- 源码位置: [Tests/PlayMode/RandomCollision1000VisualTest.cs:570](../Tests/PlayMode/RandomCollision1000VisualTest.cs)
- 返回值: `EcsEntity`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `posX` | [FP](FP.md) | 调用方传入的业务参数。 |
| `posY` | [FP](FP.md) | 调用方传入的业务参数。 |
| `polygon` | [Polygon](Polygon.md) | 调用方传入的业务参数。 |
| `angle` | [FP](FP.md) | 调用方传入的业务参数。 |
| `velocity` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |
| `angularVelocity` | [FP](FP.md) | 调用方传入的业务参数。 |
| `color` | Color | 调用方传入的业务参数。 |
| `shape` | [BasicShape](BasicShape.md) | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `var sig`.
2. 执行 `PhysTransform, PhysMotion, PhysMassProps, PhysForceAccum,`.
3. 调用 `ShapeBP_S0>(...)`.
4. 调用 `sig.Set(...)`.
5. 调用 `sig.Set(...)`.
6. 调用 `sig.Set(...)`.
7. 调用 `sig.Set(...)`.
8. 调用 `sig.Set(...)`.
9. 更新 `EcsEntity entity`.
10. 更新 `int entityIndex`.
11. 调用 `RefreshWorldPointers(...)`.
12. 更新 `FP density`.
13. 更新 `MassData mass`.
14. 调用 `GetPolygonAabb(...)`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[BasicShape](BasicShape.md), [BodyType](BodyType.md), [FP](FP.md), [FVector2](FVector2.md), [MassComputation](MassComputation.md), [MassData](MassData.md), [PhysBodyState](PhysBodyState.md), [PhysForceAccum](PhysForceAccum.md), [PhysMassProps](PhysMassProps.md), [PhysMotion](PhysMotion.md), [PhysTransform](PhysTransform.md), [Polygon](Polygon.md), [PolygonGeo_0](PolygonGeo_0.md), [PolygonGeo_1](PolygonGeo_1.md), [ShapeBPFlags](ShapeBPFlags.md), [ShapeBP_S0](ShapeBP_S0.md), [ShapeBP_S1](ShapeBP_S1.md), [ShapeCold_S0](ShapeCold_S0.md), [ShapeCold_S1](ShapeCold_S1.md), [ShapeMat_S0](ShapeMat_S0.md), [ShapeMat_S1](ShapeMat_S1.md), [ShapeType](ShapeType.md)

## SetBodyComponents

- 签名:

```csharp
void SetBodyComponents( EcsEntity entity, FP posX, FP posY, FP angle, BodyType bodyType, FVector2 velocity, FP angularVelocity, FP gravityScale, FP halfW, FP halfH, FP invMass, FP invInertia)
```

- 源码位置: [Tests/PlayMode/RandomCollision1000VisualTest.cs:611](../Tests/PlayMode/RandomCollision1000VisualTest.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `entity` | EcsEntity | ECS 实体或实体索引，用于定位组件数据。 |
| `posX` | [FP](FP.md) | 调用方传入的业务参数。 |
| `posY` | [FP](FP.md) | 调用方传入的业务参数。 |
| `angle` | [FP](FP.md) | 调用方传入的业务参数。 |
| `bodyType` | [BodyType](BodyType.md) | 调用方传入的业务参数。 |
| `velocity` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |
| `angularVelocity` | [FP](FP.md) | 调用方传入的业务参数。 |
| `gravityScale` | [FP](FP.md) | 调用方传入的业务参数。 |
| `halfW` | [FP](FP.md) | 调用方传入的业务参数。 |
| `halfH` | [FP](FP.md) | 调用方传入的业务参数。 |
| `invMass` | [FP](FP.md) | 调用方传入的业务参数。 |
| `invInertia` | [FP](FP.md) | 调用方传入的业务参数。 |

### 伪代码

1. 调用 `_world.EcsWorld.SetComponent(...)`.
2. 更新 `PosX`.
3. 更新 `PosY`.
4. 更新 `RotC`.
5. 更新 `RotS`.
6. 执行 `});`.
7. 调用 `_world.EcsWorld.SetComponent(...)`.
8. 更新 `LinVelX`.
9. 更新 `LinVelY`.
10. 更新 `AngVel`.
11. 更新 `GravityScale`.
12. 执行 `});`.
13. 调用 `_world.EcsWorld.SetComponent(...)`.
14. 更新 `InvMass`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[BodyType](BodyType.md), [FP](FP.md), [FVector2](FVector2.md), [PhysBodyState](PhysBodyState.md), [PhysForceAccum](PhysForceAccum.md), [PhysMassProps](PhysMassProps.md), [PhysMotion](PhysMotion.md), [PhysTransform](PhysTransform.md)

## RefreshWorldPointers

- 签名:

```csharp
void RefreshWorldPointers(int minEntityCapacity)
```

- 源码位置: [Tests/PlayMode/RandomCollision1000VisualTest.cs:658](../Tests/PlayMode/RandomCollision1000VisualTest.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `minEntityCapacity` | int | ECS 实体或实体索引，用于定位组件数据。 |

### 伪代码

1. 调用 `_world.EnsureEntityCapacity(...)`.
2. 更新 `_world.ArchetypeCount`.
3. 更新 `_world.ArchetypesPtr`.
4. 更新 `_world.EntityStorePtr`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

## InitBodyCold

- 签名:

```csharp
void InitBodyCold(int entityIndex, BodyType bodyType, bool enableSleep)
```

- 源码位置: [Tests/PlayMode/RandomCollision1000VisualTest.cs:666](../Tests/PlayMode/RandomCollision1000VisualTest.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `entityIndex` | int | ECS 实体或实体索引，用于定位组件数据。 |
| `bodyType` | [BodyType](BodyType.md) | 调用方传入的业务参数。 |
| `enableSleep` | bool | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `SideStoreBlock* bodyCold`.
2. 更新 `((int*)bodyCold->GetArrayRaw(BodyColdFields.IslandId))[entityIndex]`.
3. 更新 `((int*)bodyCold->GetArrayRaw(BodyColdFields.IslandPrev))[entityIndex]`.
4. 更新 `((int*)bodyCold->GetArrayRaw(BodyColdFields.IslandNext))[entityIndex]`.
5. 更新 `((int*)bodyCold->GetArrayRaw(BodyColdFields.HeadContactKey))[entityIndex]`.
6. 更新 `((int*)bodyCold->GetArrayRaw(BodyColdFields.HeadJointKey))[entityIndex]`.
7. 更新 `((int*)bodyCold->GetArrayRaw(BodyColdFields.ContactCount))[entityIndex]`.
8. 更新 `((int*)bodyCold->GetArrayRaw(BodyColdFields.JointCount))[entityIndex]`.
9. 更新 `((long*)bodyCold->GetArrayRaw(BodyColdFields.LocalCenterX))[entityIndex]`.
10. 更新 `((long*)bodyCold->GetArrayRaw(BodyColdFields.LocalCenterY))[entityIndex]`.
11. 更新 `((long*)bodyCold->GetArrayRaw(BodyColdFields.SleepTime))[entityIndex]`.
12. 更新 `((long*)bodyCold->GetArrayRaw(BodyColdFields.SleepThreshold))[entityIndex]`.
13. 更新 `((byte*)bodyCold->GetArrayRaw(BodyColdFields.Flags))[entityIndex]`.
14. 执行 `enableSleep ? (byte)BodyColdFlags.EnableSleep : (byte)0;`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[BodyColdFields](BodyColdFields.md), [BodyColdFlags](BodyColdFlags.md), [BodyType](BodyType.md), [FP](FP.md), [IslandConstants](IslandConstants.md)

## LinkDynamicBody

- 签名:

```csharp
void LinkDynamicBody(int entityIndex)
```

- 源码位置: [Tests/PlayMode/RandomCollision1000VisualTest.cs:690](../Tests/PlayMode/RandomCollision1000VisualTest.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `entityIndex` | int | ECS 实体或实体索引，用于定位组件数据。 |

### 伪代码

1. 更新 `int islandId`.
2. 更新 `fixed (SideStoreBlock* bodyCold`.
3. 调用 `_world.IslandStore.LinkBody(...)`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[IslandStore](IslandStore.md)

## CreateShape

- 签名:

```csharp
void CreateShape( int entityIndex, int slotIndex, ShapeType shapeType, FP posX, FP posY, FP minX, FP minY, FP maxX, FP maxY, FP density, FP centroidX, FP centroidY, byte flags)
```

- 源码位置: [Tests/PlayMode/RandomCollision1000VisualTest.cs:699](../Tests/PlayMode/RandomCollision1000VisualTest.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `entityIndex` | int | ECS 实体或实体索引，用于定位组件数据。 |
| `slotIndex` | int | 句柄或标识，用于定位存储记录。 |
| `shapeType` | [ShapeType](ShapeType.md) | 调用方传入的业务参数。 |
| `posX` | [FP](FP.md) | 调用方传入的业务参数。 |
| `posY` | [FP](FP.md) | 调用方传入的业务参数。 |
| `minX` | [FP](FP.md) | 数量、容量或边界参数。 |
| `minY` | [FP](FP.md) | 数量、容量或边界参数。 |
| `maxX` | [FP](FP.md) | 数量、容量或边界参数。 |
| `maxY` | [FP](FP.md) | 数量、容量或边界参数。 |
| `density` | [FP](FP.md) | 调用方传入的业务参数。 |
| `centroidX` | [FP](FP.md) | 句柄或标识，用于定位存储记录。 |
| `centroidY` | [FP](FP.md) | 调用方传入的业务参数。 |
| `flags` | byte | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `int fatMarginQ16`.
2. 更新 `int posXQ16`.
3. 更新 `int posYQ16`.
4. 更新 `int minXQ16`.
5. 更新 `int minYQ16`.
6. 更新 `int maxXQ16`.
7. 更新 `int maxYQ16`.
8. 调用 `_world.CreateShape(...)`.
9. 执行 `new ShapeBP`.
10. 更新 `ShapeType`.
11. 更新 `Flags`.
12. 更新 `GroupIndex`.
13. 更新 `CategoryBits`.
14. 更新 `MaskBits`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[FP](FP.md), [ShapeBP](ShapeBP.md), [ShapeCold](ShapeCold.md), [ShapeMat](ShapeMat.md), [ShapeType](ShapeType.md)

## KeepBodiesInsideRegion

- 签名:

```csharp
void KeepBodiesInsideRegion()
```

- 源码位置: [Tests/PlayMode/RandomCollision1000VisualTest.cs:749](../Tests/PlayMode/RandomCollision1000VisualTest.cs)
- 返回值: 无返回值

### 入参

无

### 伪代码

1. 更新 `FP left`.
2. 更新 `FP right`.
3. 更新 `FP bottom`.
4. 更新 `FP top`.
5. 循环处理 `for (int i = 0; i < _dynamicEntities.Count; i++)`.
6. 更新 `EcsEntity entity`.
7. 更新 `PhysTransform xf`.
8. 更新 `PhysMotion motion`.
9. 更新 `PhysBodyState body`.
10. 更新 `FP px`.
11. 更新 `FP py`.
12. 更新 `FP vx`.
13. 更新 `FP vy`.
14. 更新 `FP padX`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[FP](FP.md), [PhysBodyState](PhysBodyState.md), [PhysMotion](PhysMotion.md), [PhysTransform](PhysTransform.md)

## DumpInvalidRotations

- 签名:

```csharp
void DumpInvalidRotations(string stage)
```

- 源码位置: [Tests/PlayMode/RandomCollision1000VisualTest.cs:837](../Tests/PlayMode/RandomCollision1000VisualTest.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `stage` | string | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `const int MaxLogsPerStage`.
2. 如果满足 `_rotationDiagnosticLogCount >= 256`，进入条件分支。
3. 返回 `void`.
4. 更新 `int logs`.
5. 循环处理 `for (int i = 0; i < _dynamicEntities.Count; i++)`.
6. 更新 `EcsEntity entity`.
7. 更新 `PhysTransform xf`.
8. 更新 `PhysMotion motion`.
9. 更新 `PhysBodyState body`.
10. 如果满足 `!IsSuspiciousRotation(xf.RotC, xf.RotS, out double lenSq)`，进入条件分支。
11. 执行 `continue;`.
12. 调用 `UnityEngine.Debug.LogWarning(...)`.
13. 更新 `$"[RandomCollision1000][RotDiag][{stage}] step`.
14. 更新 `$"entity`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[PhysBodyState](PhysBodyState.md), [PhysMotion](PhysMotion.md), [PhysTransform](PhysTransform.md)

## LogRotationDiagnostic

- 签名:

```csharp
void LogRotationDiagnostic( string stage, EcsEntity entity, int listIndex, long beforeRotC, long beforeRotS, double beforeLenSq, long afterRotC, long afterRotS, double afterLenSq, long posX, long posY, long velX, long velY, bool changed, bool rotationChanged)
```

- 源码位置: [Tests/PlayMode/RandomCollision1000VisualTest.cs:871](../Tests/PlayMode/RandomCollision1000VisualTest.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `stage` | string | 调用方传入的业务参数。 |
| `entity` | EcsEntity | ECS 实体或实体索引，用于定位组件数据。 |
| `listIndex` | int | 句柄或标识，用于定位存储记录。 |
| `beforeRotC` | long | 调用方传入的业务参数。 |
| `beforeRotS` | long | 调用方传入的业务参数。 |
| `beforeLenSq` | double | 调用方传入的业务参数。 |
| `afterRotC` | long | 调用方传入的业务参数。 |
| `afterRotS` | long | 调用方传入的业务参数。 |
| `afterLenSq` | double | 调用方传入的业务参数。 |
| `posX` | long | 调用方传入的业务参数。 |
| `posY` | long | 调用方传入的业务参数。 |
| `velX` | long | 调用方传入的业务参数。 |
| `velY` | long | 调用方传入的业务参数。 |
| `changed` | bool | 调用方传入的业务参数。 |
| `rotationChanged` | bool | 调用方传入的业务参数。 |

### 伪代码

1. 如果满足 `_rotationDiagnosticLogCount >= 256`，进入条件分支。
2. 返回 `void`.
3. 调用 `UnityEngine.Debug.LogWarning(...)`.
4. 更新 `$"[RandomCollision1000][RotDiag][{stage}] step`.
5. 更新 `$"entity`.
6. 更新 `$"posRaw`.
7. 更新 `$"velRaw`.
8. 更新 `$"beforeRotRaw`.
9. 更新 `$"afterRotRaw`.
10. 执行 `_rotationDiagnosticLogCount++;`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

## IsSuspiciousRotation

- 签名:

```csharp
static bool IsSuspiciousRotation(long rotC, long rotS, out double lenSq)
```

- 源码位置: [Tests/PlayMode/RandomCollision1000VisualTest.cs:902](../Tests/PlayMode/RandomCollision1000VisualTest.cs)
- 返回值: `bool`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `rotC` | long | 调用方传入的业务参数。 |
| `rotS` | long | 调用方传入的业务参数。 |
| `lenSq` | out double | `out` 参数，方法会在返回前写入结果。 |

### 伪代码

1. 更新 `double c`.
2. 更新 `double s`.
3. 更新 `lenSq`.
4. 返回 `lenSq < 0.99 || lenSq > 1.01`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

## RawToDouble

- 签名:

```csharp
static double RawToDouble(long rawValue)
```

- 源码位置: [Tests/PlayMode/RandomCollision1000VisualTest.cs:910](../Tests/PlayMode/RandomCollision1000VisualTest.cs)
- 返回值: `double`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `rawValue` | long | 调用方传入的业务参数。 |

### 伪代码

1. 返回 `rawValue / 4294967296.0`.

### 代码注解

- 返回语句决定调用方能获取的结果或提前结束条件。

## SyncVisuals

- 签名:

```csharp
void SyncVisuals()
```

- 源码位置: [Tests/PlayMode/RandomCollision1000VisualTest.cs:915](../Tests/PlayMode/RandomCollision1000VisualTest.cs)
- 返回值: 无返回值

### 入参

无

### 伪代码

1. 调用 `UpdateVisualPairColors(...)`.
2. 调用 `UpdateFatAabbVisuals(...)`.
3. 循环处理 `for (int i = 0; i < _dynamicEntities.Count; i++)`.
4. 更新 `GameObject visual`.
5. 如果满足 `visual == null`，进入条件分支。
6. 执行 `continue;`.
7. 更新 `PhysTransform xf`.
8. 更新 `float px`.
9. 更新 `float py`.
10. 更新 `float rc`.
11. 更新 `float rs`.
12. 调用 `visual.transform.SetPositionAndRotation(...)`.
13. 调用 `Vector3(...)`.
14. 调用 `Quaternion.Euler(...)`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[FP](FP.md), [PhysTransform](PhysTransform.md)

## AddDynamicVisual

- 签名:

```csharp
void AddDynamicVisual(EcsEntity entity, GameObject visual)
```

- 源码位置: [Tests/PlayMode/RandomCollision1000VisualTest.cs:940](../Tests/PlayMode/RandomCollision1000VisualTest.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `entity` | EcsEntity | ECS 实体或实体索引，用于定位组件数据。 |
| `visual` | GameObject | 调用方传入的业务参数。 |

### 伪代码

1. 调用 `_dynamicEntities.Add(...)`.
2. 调用 `_dynamicVisuals.Add(...)`.
3. 更新 `float shapeLineWidth`.
4. 更新 `GameObject fatAabbVisual`.
5. 调用 `_fatAabbVisuals.Add(...)`.
6. 调用 `_dynamicVisualBroadPhasePairs.Add(...)`.
7. 调用 `_dynamicVisualNarrowPhaseContacts.Add(...)`.
8. 调用 `_dynamicVisualBroadPhasePairCounts.Add(...)`.
9. 调用 `_dynamicVisualNarrowPhaseContactCounts.Add(...)`.
10. 调用 `_dynamicVisualSensorOverlapCounts.Add(...)`.
11. 调用 `_dynamicVisualBroadPhaseCellIds.Add(...)`.
12. 调用 `_dynamicVisualNarrowPhaseCellIds.Add(...)`.
13. 调用 `_dynamicVisualSensorCellIds.Add(...)`.
14. 更新 `_visualIndexByEntityIndex[entity.Index]`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[CellTrackerStore](CellTrackerStore.md), [FP](FP.md), [PhysTransform](PhysTransform.md), [RandomCollision1000BodyDebugInfo](RandomCollision1000BodyDebugInfo.md)

## GetVisualLineWidth

- 签名:

```csharp
static float GetVisualLineWidth(GameObject visual, float fallback)
```

- 源码位置: [Tests/PlayMode/RandomCollision1000VisualTest.cs:972](../Tests/PlayMode/RandomCollision1000VisualTest.cs)
- 返回值: `float`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `visual` | GameObject | 调用方传入的业务参数。 |
| `fallback` | float | 调用方传入的业务参数。 |

### 伪代码

1. 返回 `visual != null && visual.TryGetComponent(out LineRenderer line)`.
2. 执行 `? line.startWidth`.
3. 执行 `: fallback;`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

## UpdateFatAabbVisuals

- 签名:

```csharp
void UpdateFatAabbVisuals()
```

- 源码位置: [Tests/PlayMode/RandomCollision1000VisualTest.cs:979](../Tests/PlayMode/RandomCollision1000VisualTest.cs)
- 返回值: 无返回值

### 入参

无

### 伪代码

1. 循环处理 `for (int i = 0; i < _dynamicEntities.Count; i++)`.
2. 更新 `GameObject visual`.
3. 如果满足 `visual == null`，进入条件分支。
4. 执行 `continue;`.
5. 如果满足 `!TryReadShapeCold(_dynamicEntities[i], 0, out ShapeCold cold`，进入条件分支。
6. 执行 `cold.FatMinX > cold.FatMaxX ||`.
7. 执行 `cold.FatMinY > cold.FatMaxY)`.
8. 调用 `visual.SetActive(...)`.
9. 执行 `continue;`.
10. 如果满足 `!visual.activeSelf`，进入条件分支。
11. 调用 `visual.SetActive(...)`.
12. 更新 `float minX`.
13. 更新 `float minY`.
14. 更新 `float maxX`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[ShapeCold](ShapeCold.md)

## TryReadShapeCold

- 签名:

```csharp
bool TryReadShapeCold(EcsEntity entity, int slotIndex, out ShapeCold cold)
```

- 源码位置: [Tests/PlayMode/RandomCollision1000VisualTest.cs:1007](../Tests/PlayMode/RandomCollision1000VisualTest.cs)
- 返回值: `bool`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `entity` | EcsEntity | ECS 实体或实体索引，用于定位组件数据。 |
| `slotIndex` | int | 句柄或标识，用于定位存储记录。 |
| `cold` | out [ShapeCold](ShapeCold.md) | `out` 参数，方法会在返回前写入结果。 |

### 伪代码

1. 更新 `cold`.
2. 更新 `EntityInfo* info`.
3. 如果满足 `info->ArchetypeIndex < 0`，进入条件分支。
4. 返回 `false`.
5. 更新 `Archetype* arch`.
6. 如果满足 `slotIndex >= arch->CompanionSlotCount`，进入条件分支。
7. 返回 `false`.
8. 如果满足 `((arch->CompanionSlotMask >> slotIndex) & 1u) == 0`，进入条件分支。
9. 返回 `false`.
10. 更新 `ArchetypeChunk chunk`.
11. 更新 `byte* companion`.
12. 如果满足 `companion == null`，进入条件分支。
13. 返回 `false`.
14. 更新 `ShapeCold* coldArr`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[ShapeCold](ShapeCold.md)

## TryReadShapeDebugSnapshot

- 签名:

```csharp
bool TryReadShapeDebugSnapshot(EcsEntity entity, int slotIndex, out ShapeDebugSnapshot snapshot)
```

- 源码位置: [Tests/PlayMode/RandomCollision1000VisualTest.cs:1032](../Tests/PlayMode/RandomCollision1000VisualTest.cs)
- 返回值: `bool`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `entity` | EcsEntity | ECS 实体或实体索引，用于定位组件数据。 |
| `slotIndex` | int | 句柄或标识，用于定位存储记录。 |
| `snapshot` | out [ShapeDebugSnapshot](ShapeDebugSnapshot.md) | `out` 参数，方法会在返回前写入结果。 |

### 伪代码

1. 更新 `snapshot`.
2. 更新 `EntityId`.
3. 更新 `EntityIndex`.
4. 更新 `EntityVersion`.
5. 更新 `SlotIndex`.
6. 更新 `PackedShapeId`.
7. 更新 `ShapeType`.
8. 更新 `ShapeFlags`.
9. 更新 `GroupIndex`.
10. 更新 `CategoryBits`.
11. 更新 `MaskBits`.
12. 更新 `LocalMinX`.
13. 更新 `LocalMinY`.
14. 更新 `LocalMaxX`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[ShapeBP](ShapeBP.md), [ShapeCold](ShapeCold.md), [ShapeDebugSnapshot](ShapeDebugSnapshot.md), [ShapeType](ShapeType.md)

## TryComputeWorldAabb

- 签名:

```csharp
bool TryComputeWorldAabb( Archetype* arch, in ArchetypeChunk chunk, int row, in ShapeBP bp, out int minX, out int minY, out int maxX, out int maxY)
```

- 源码位置: [Tests/PlayMode/RandomCollision1000VisualTest.cs:1113](../Tests/PlayMode/RandomCollision1000VisualTest.cs)
- 返回值: `bool`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `arch` | Archetype* | 调用方传入的业务参数。 |
| `chunk` | in ArchetypeChunk | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `row` | int | 调用方传入的业务参数。 |
| `bp` | in [ShapeBP](ShapeBP.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `minX` | out int | `out` 参数，方法会在返回前写入结果。 |
| `minY` | out int | `out` 参数，方法会在返回前写入结果。 |
| `maxX` | out int | `out` 参数，方法会在返回前写入结果。 |
| `maxY` | out int | `out` 参数，方法会在返回前写入结果。 |

### 伪代码

1. 更新 `minX`.
2. 更新 `minY`.
3. 更新 `maxX`.
4. 更新 `maxY`.
5. 更新 `int xfLocalIdx`.
6. 如果满足 `xfLocalIdx < 0`，进入条件分支。
7. 返回 `false`.
8. 更新 `int xfStart`.
9. 更新 `long* colPosX`.
10. 更新 `long* colPosY`.
11. 更新 `long* colRotC`.
12. 更新 `long* colRotS`.
13. 调用 `ComputeWorldAabb(...)`.
14. 执行 `in bp,`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[ShapeBP](ShapeBP.md)

## FillShapeCellSnapshot

- 签名:

```csharp
void FillShapeCellSnapshot(ref ShapeDebugSnapshot snapshot)
```

- 源码位置: [Tests/PlayMode/RandomCollision1000VisualTest.cs:1151](../Tests/PlayMode/RandomCollision1000VisualTest.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `snapshot` | ref [ShapeDebugSnapshot](ShapeDebugSnapshot.md) | `ref` 参数，方法会直接读写调用方传入的值。 |

### 伪代码

1. 如果满足 `!IsValidCellTrackerId(snapshot.CellTrackerId)`，进入条件分支。
2. 返回 `void`.
3. 更新 `int count`.
4. 如果满足 `count < 0`，进入条件分支。
5. 更新 `count`.
6. 如果满足 `count > CellTrackerStore.MaxCellSpan`，进入条件分支。
7. 更新 `count`.
8. 更新 `int* cellIndices`.
9. 更新 `int* proxyKeys`.
10. 更新 `snapshot.CellCount`.
11. 更新 `snapshot.CellIds`.
12. 更新 `snapshot.ProxyKeys`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[CellTrackerStore](CellTrackerStore.md), [ShapeDebugSnapshot](ShapeDebugSnapshot.md)

## IsValidCellTrackerId

- 签名:

```csharp
bool IsValidCellTrackerId(int cellTrackerId)
```

- 源码位置: [Tests/PlayMode/RandomCollision1000VisualTest.cs:1169](../Tests/PlayMode/RandomCollision1000VisualTest.cs)
- 返回值: `bool`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `cellTrackerId` | int | 句柄或标识，用于定位存储记录。 |

### 伪代码

1. 返回 `cellTrackerId >= 0 && cellTrackerId < _world.CellTracker.Block.Capacity`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 返回语句决定调用方能获取的结果或提前结束条件。

## SyncBodyDebugInfo

- 签名:

```csharp
void SyncBodyDebugInfo(int visualIndex, EcsEntity entity)
```

- 源码位置: [Tests/PlayMode/RandomCollision1000VisualTest.cs:1174](../Tests/PlayMode/RandomCollision1000VisualTest.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `visualIndex` | int | 句柄或标识，用于定位存储记录。 |
| `entity` | EcsEntity | ECS 实体或实体索引，用于定位组件数据。 |

### 伪代码

1. 如果满足 `!_bodyInfoByEntityIndex.TryGetValue(entity.Index, out RandomCollision1000BodyDebugInfo info`，进入条件分支。
2. 执行 `info == null)`.
3. 返回 `void`.
4. 调用 `TryReadShapeDebugSnapshot(...)`.
5. 调用 `TryReadShapeDebugSnapshot(...)`.
6. 更新 `info.EntityId`.
7. 更新 `info.EntityIndex`.
8. 更新 `info.EntityVersion`.
9. 更新 `info.ShapeId0`.
10. 更新 `info.ShapeId1`.
11. 更新 `info.ShapeType0`.
12. 更新 `info.ShapeType1`.
13. 更新 `info.ShapeFlags0`.
14. 更新 `info.ShapeFlags1`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[RandomCollision1000BodyDebugInfo](RandomCollision1000BodyDebugInfo.md), [ShapeDebugSnapshot](ShapeDebugSnapshot.md), [ShapeType](ShapeType.md)

## AddUniqueCellId

- 签名:

```csharp
static void AddUniqueCellId(List<int> cells, int cellId)
```

- 源码位置: [Tests/PlayMode/RandomCollision1000VisualTest.cs:1217](../Tests/PlayMode/RandomCollision1000VisualTest.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `cells` | List<int> | 调用方传入的业务参数。 |
| `cellId` | int | 句柄或标识，用于定位存储记录。 |

### 伪代码

1. 如果满足 `cellId < 0`，进入条件分支。
2. 返回 `void`.
3. 循环处理 `for (int i = 0; i < cells.Count; i++)`.
4. 如果满足 `cells[i] == cellId`，进入条件分支。
5. 返回 `void`.
6. 调用 `cells.Add(...)`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

## FormatCellIdList

- 签名:

```csharp
static string FormatCellIdList(List<int> cells)
```

- 源码位置: [Tests/PlayMode/RandomCollision1000VisualTest.cs:1231](../Tests/PlayMode/RandomCollision1000VisualTest.cs)
- 返回值: `string`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `cells` | List<int> | 调用方传入的业务参数。 |

### 伪代码

1. 如果满足 `cells == null || cells.Count == 0`，进入条件分支。
2. 返回 `string.Empty`.
3. 如果满足 `cells.Count == 1`，进入条件分支。
4. 返回 `cells[0].ToString(CultureInfo.InvariantCulture)`.
5. 如果满足 `cells.Count == 2`，进入条件分支。
6. 返回 `cells[0].ToString(CultureInfo.InvariantCulture) + "," +`.
7. 调用 `ToString(...)`.
8. 如果满足 `cells.Count == 3`，进入条件分支。
9. 返回 `cells[0].ToString(CultureInfo.InvariantCulture) + "," +`.
10. 调用 `ToString(...)`.
11. 调用 `ToString(...)`.
12. 返回 `cells[0].ToString(CultureInfo.InvariantCulture) + "," +`.
13. 调用 `ToString(...)`.
14. 调用 `ToString(...)`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

## FormatIntList

- 签名:

```csharp
static string FormatIntList(int* values, int count)
```

- 源码位置: [Tests/PlayMode/RandomCollision1000VisualTest.cs:1254](../Tests/PlayMode/RandomCollision1000VisualTest.cs)
- 返回值: `string`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `values` | int* | 调用方传入的业务参数。 |
| `count` | int | 数量、容量或边界参数。 |

### 伪代码

1. 如果满足 `values == null || count <= 0`，进入条件分支。
2. 返回 `string.Empty`.
3. 如果满足 `count == 1`，进入条件分支。
4. 返回 `values[0].ToString(CultureInfo.InvariantCulture)`.
5. 如果满足 `count == 2`，进入条件分支。
6. 返回 `values[0].ToString(CultureInfo.InvariantCulture) + "," +`.
7. 调用 `ToString(...)`.
8. 如果满足 `count == 3`，进入条件分支。
9. 返回 `values[0].ToString(CultureInfo.InvariantCulture) + "," +`.
10. 调用 `ToString(...)`.
11. 调用 `ToString(...)`.
12. 返回 `values[0].ToString(CultureInfo.InvariantCulture) + "," +`.
13. 调用 `ToString(...)`.
14. 调用 `ToString(...)`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

## FormatWorldAabb

- 签名:

```csharp
static string FormatWorldAabb(in ShapeDebugSnapshot shape)
```

- 源码位置: [Tests/PlayMode/RandomCollision1000VisualTest.cs:1277](../Tests/PlayMode/RandomCollision1000VisualTest.cs)
- 返回值: `string`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `shape` | in [ShapeDebugSnapshot](ShapeDebugSnapshot.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |

### 伪代码

1. 返回 `FormatAabb(shape.WorldMinX, shape.WorldMinY, shape.WorldMaxX, shape.WorldMaxY)`.

### 代码注解

- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[ShapeDebugSnapshot](ShapeDebugSnapshot.md)

## FormatFatAabb

- 签名:

```csharp
static string FormatFatAabb(in ShapeDebugSnapshot shape)
```

- 源码位置: [Tests/PlayMode/RandomCollision1000VisualTest.cs:1282](../Tests/PlayMode/RandomCollision1000VisualTest.cs)
- 返回值: `string`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `shape` | in [ShapeDebugSnapshot](ShapeDebugSnapshot.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |

### 伪代码

1. 返回 `FormatAabb(shape.FatMinX, shape.FatMinY, shape.FatMaxX, shape.FatMaxY)`.

### 代码注解

- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[ShapeDebugSnapshot](ShapeDebugSnapshot.md)

## FormatLocalAabb

- 签名:

```csharp
static string FormatLocalAabb(in ShapeDebugSnapshot shape)
```

- 源码位置: [Tests/PlayMode/RandomCollision1000VisualTest.cs:1287](../Tests/PlayMode/RandomCollision1000VisualTest.cs)
- 返回值: `string`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `shape` | in [ShapeDebugSnapshot](ShapeDebugSnapshot.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |

### 伪代码

1. 返回 `FormatAabb(shape.LocalMinX, shape.LocalMinY, shape.LocalMaxX, shape.LocalMaxY)`.

### 代码注解

- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[ShapeDebugSnapshot](ShapeDebugSnapshot.md)

## FormatAabb

- 签名:

```csharp
static string FormatAabb(int minX, int minY, int maxX, int maxY)
```

- 源码位置: [Tests/PlayMode/RandomCollision1000VisualTest.cs:1292](../Tests/PlayMode/RandomCollision1000VisualTest.cs)
- 返回值: `string`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `minX` | int | 数量、容量或边界参数。 |
| `minY` | int | 数量、容量或边界参数。 |
| `maxX` | int | 数量、容量或边界参数。 |
| `maxY` | int | 数量、容量或边界参数。 |

### 伪代码

1. 返回 `minX.ToString(CultureInfo.InvariantCulture) + "," +`.
2. 调用 `minY.ToString(...)`.
3. 调用 `maxX.ToString(...)`.
4. 调用 `maxY.ToString(...)`.

### 代码注解

- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

## PackShapeId

- 签名:

```csharp
static int PackShapeId(int entityIndex, int slotIndex)
```

- 源码位置: [Tests/PlayMode/RandomCollision1000VisualTest.cs:1300](../Tests/PlayMode/RandomCollision1000VisualTest.cs)
- 返回值: `int`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `entityIndex` | int | ECS 实体或实体索引，用于定位组件数据。 |
| `slotIndex` | int | 句柄或标识，用于定位存储记录。 |

### 伪代码

1. 返回 `(entityIndex & 0x00FFFFFF) | ((slotIndex & 0xFF) << 24)`.

### 代码注解

- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

## GetPackedShapeEntityIndex

- 签名:

```csharp
static int GetPackedShapeEntityIndex(int packedShapeId)
```

- 源码位置: [Tests/PlayMode/RandomCollision1000VisualTest.cs:1305](../Tests/PlayMode/RandomCollision1000VisualTest.cs)
- 返回值: `int`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `packedShapeId` | int | 句柄或标识，用于定位存储记录。 |

### 伪代码

1. 返回 `packedShapeId & 0x00FFFFFF`.

### 代码注解

- 返回语句决定调用方能获取的结果或提前结束条件。

## GetPackedShapeSlotIndex

- 签名:

```csharp
static int GetPackedShapeSlotIndex(int packedShapeId)
```

- 源码位置: [Tests/PlayMode/RandomCollision1000VisualTest.cs:1310](../Tests/PlayMode/RandomCollision1000VisualTest.cs)
- 返回值: `int`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `packedShapeId` | int | 句柄或标识，用于定位存储记录。 |

### 伪代码

1. 返回 `(packedShapeId >> 24) & 0xFF`.

### 代码注解

- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

## ComputeAnchorCell

- 签名:

```csharp
int ComputeAnchorCell(int worldMinX, int worldMinY)
```

- 源码位置: [Tests/PlayMode/RandomCollision1000VisualTest.cs:1315](../Tests/PlayMode/RandomCollision1000VisualTest.cs)
- 返回值: `int`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `worldMinX` | int | 调用方传入的业务参数。 |
| `worldMinY` | int | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `int gridW`.
2. 更新 `int gridH`.
3. 如果满足 `gridW <= 0 || gridH <= 0`，进入条件分支。
4. 返回 `-1`.
5. 更新 `int cx`.
6. 更新 `int cy`.
7. 返回 `cx + cy * gridW`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

## ComputeWorldAabb

- 签名:

```csharp
static void ComputeWorldAabb( in ShapeBP bp, int posX, int posY, int rotC, int rotS, out int minX, out int minY, out int maxX, out int maxY)
```

- 源码位置: [Tests/PlayMode/RandomCollision1000VisualTest.cs:1327](../Tests/PlayMode/RandomCollision1000VisualTest.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `bp` | in [ShapeBP](ShapeBP.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `posX` | int | 调用方传入的业务参数。 |
| `posY` | int | 调用方传入的业务参数。 |
| `rotC` | int | 调用方传入的业务参数。 |
| `rotS` | int | 调用方传入的业务参数。 |
| `minX` | out int | `out` 参数，方法会在返回前写入结果。 |
| `minY` | out int | `out` 参数，方法会在返回前写入结果。 |
| `maxX` | out int | `out` 参数，方法会在返回前写入结果。 |
| `maxY` | out int | `out` 参数，方法会在返回前写入结果。 |

### 伪代码

1. 更新 `int halfExtX`.
2. 更新 `int halfExtY`.
3. 更新 `int centerX`.
4. 更新 `int centerY`.
5. 更新 `int absRotC`.
6. 更新 `int absRotS`.
7. 更新 `int worldHalfW`.
8. 更新 `int worldHalfH`.
9. 更新 `int worldCenterX`.
10. 更新 `int worldCenterY`.
11. 更新 `minX`.
12. 更新 `minY`.
13. 更新 `maxX`.
14. 更新 `maxY`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[ShapeBP](ShapeBP.md)

## MulQ16

- 签名:

```csharp
static int MulQ16(int a, int b)
```

- 源码位置: [Tests/PlayMode/RandomCollision1000VisualTest.cs:1356](../Tests/PlayMode/RandomCollision1000VisualTest.cs)
- 返回值: `int`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `a` | int | 调用方传入的业务参数。 |
| `b` | int | 调用方传入的业务参数。 |

### 伪代码

1. 返回 `(int)(((long)a * b) >> 16)`.

### 代码注解

- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

## Clamp

- 签名:

```csharp
static int Clamp(int value, int min, int max)
```

- 源码位置: [Tests/PlayMode/RandomCollision1000VisualTest.cs:1361](../Tests/PlayMode/RandomCollision1000VisualTest.cs)
- 返回值: `int`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `value` | int | 调用方传入的业务参数。 |
| `min` | int | 数量、容量或边界参数。 |
| `max` | int | 数量、容量或边界参数。 |

### 伪代码

1. 如果满足 `value < min`，进入条件分支。
2. 返回 `min`.
3. 返回 `value > max ? max : value`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

## MakePairKey

- 签名:

```csharp
static ulong MakePairKey(int packedShapeIdA, int packedShapeIdB)
```

- 源码位置: [Tests/PlayMode/RandomCollision1000VisualTest.cs:1368](../Tests/PlayMode/RandomCollision1000VisualTest.cs)
- 返回值: `ulong`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `packedShapeIdA` | int | 调用方传入的业务参数。 |
| `packedShapeIdB` | int | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `uint a`.
2. 更新 `uint b`.
3. 如果满足 `a > b`，进入条件分支。
4. 更新 `uint tmp`.
5. 更新 `a`.
6. 更新 `b`.
7. 返回 `((ulong)a << 32) | b`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

## UpdateVisualPairColors

- 签名:

```csharp
void UpdateVisualPairColors()
```

- 源码位置: [Tests/PlayMode/RandomCollision1000VisualTest.cs:1382](../Tests/PlayMode/RandomCollision1000VisualTest.cs)
- 返回值: 无返回值

### 入参

无

### 伪代码

1. 调用 `RefreshPairDebugState(...)`.
2. 循环处理 `for (int i = 0; i < _dynamicVisuals.Count; i++)`.
3. 更新 `Color color`.
4. 如果满足 `_dynamicVisualBroadPhasePairs[i]`，进入条件分支。
5. 更新 `color`.
6. 如果满足 `_dynamicVisualNarrowPhaseContacts[i]`，进入条件分支。
7. 更新 `color`.
8. 调用 `SetVisualColor(...)`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

## RefreshPairDebugState

- 签名:

```csharp
void RefreshPairDebugState()
```

- 源码位置: [Tests/PlayMode/RandomCollision1000VisualTest.cs:1398](../Tests/PlayMode/RandomCollision1000VisualTest.cs)
- 返回值: 无返回值

### 入参

无

### 伪代码

1. 循环处理 `for (int i = 0; i < _dynamicVisuals.Count; i++)`.
2. 更新 `_dynamicVisualBroadPhasePairs[i]`.
3. 更新 `_dynamicVisualNarrowPhaseContacts[i]`.
4. 更新 `_dynamicVisualBroadPhasePairCounts[i]`.
5. 更新 `_dynamicVisualNarrowPhaseContactCounts[i]`.
6. 更新 `_dynamicVisualSensorOverlapCounts[i]`.
7. 调用 `Clear(...)`.
8. 调用 `Clear(...)`.
9. 调用 `Clear(...)`.
10. 调用 `MarkBroadPhasePairs(...)`.
11. 调用 `MarkNarrowPhaseContacts(...)`.
12. 调用 `MarkSensorOverlaps(...)`.

### 代码注解

- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

## MarkBroadPhasePairs

- 签名:

```csharp
void MarkBroadPhasePairs()
```

- 源码位置: [Tests/PlayMode/RandomCollision1000VisualTest.cs:1417](../Tests/PlayMode/RandomCollision1000VisualTest.cs)
- 返回值: 无返回值

### 入参

无

### 伪代码

1. 更新 `int cellCount`.
2. 循环处理 `for (int i = 0; i < cellCount; i++)`.
3. 更新 `ref CellNarrowBuffer buf`.
4. 循环处理 `for (int j = 0; j < buf.DDPairCount; j++)`.
5. 调用 `MarkBroadPhasePair(...)`.
6. 循环处理 `for (int j = 0; j < buf.DSPairCount; j++)`.
7. 调用 `MarkBroadPhasePair(...)`.

### 代码注解

- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[CellNarrowBuffer](CellNarrowBuffer.md)

## MarkBroadPhasePair

- 签名:

```csharp
void MarkBroadPhasePair(ref CellNarrowBuffer buf, int localA, int localB, int cellId)
```

- 源码位置: [Tests/PlayMode/RandomCollision1000VisualTest.cs:1431](../Tests/PlayMode/RandomCollision1000VisualTest.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `buf` | ref [CellNarrowBuffer](CellNarrowBuffer.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| `localA` | int | 调用方传入的业务参数。 |
| `localB` | int | 调用方传入的业务参数。 |
| `cellId` | int | 句柄或标识，用于定位存储记录。 |

### 伪代码

1. 调用 `MarkVisualBroadPhasePair(...)`.
2. 调用 `MarkVisualBroadPhasePair(...)`.

### 代码注解

- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[CellNarrowBuffer](CellNarrowBuffer.md)

## MarkNarrowPhaseContacts

- 签名:

```csharp
void MarkNarrowPhaseContacts()
```

- 源码位置: [Tests/PlayMode/RandomCollision1000VisualTest.cs:1437](../Tests/PlayMode/RandomCollision1000VisualTest.cs)
- 返回值: 无返回值

### 入参

无

### 伪代码

1. 更新 `int cellCount`.
2. 循环处理 `for (int i = 0; i < cellCount; i++)`.
3. 更新 `ref CellContactOutput output`.
4. 循环处理 `for (int j = 0; j < output.Count; j++)`.
5. 更新 `ref ContactCandidate candidate`.
6. 调用 `MarkVisualNarrowPhaseContact(...)`.
7. 调用 `MarkVisualNarrowPhaseContact(...)`.

### 代码注解

- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[CellContactOutput](CellContactOutput.md), [ContactCandidate](ContactCandidate.md)

## MarkSensorOverlaps

- 签名:

```csharp
void MarkSensorOverlaps()
```

- 源码位置: [Tests/PlayMode/RandomCollision1000VisualTest.cs:1452](../Tests/PlayMode/RandomCollision1000VisualTest.cs)
- 返回值: 无返回值

### 入参

无

### 伪代码

1. 更新 `int cellCount`.
2. 循环处理 `for (int i = 0; i < cellCount; i++)`.
3. 更新 `ref CellSensorOutput output`.
4. 循环处理 `for (int j = 0; j < output.Count; j++)`.
5. 调用 `MarkVisualSensorOverlap(...)`.
6. 调用 `MarkVisualSensorOverlap(...)`.

### 代码注解

- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[CellSensorOutput](CellSensorOutput.md)

## MarkVisualBroadPhasePair

- 签名:

```csharp
void MarkVisualBroadPhasePair(int entityIndex, int cellId)
```

- 源码位置: [Tests/PlayMode/RandomCollision1000VisualTest.cs:1466](../Tests/PlayMode/RandomCollision1000VisualTest.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `entityIndex` | int | ECS 实体或实体索引，用于定位组件数据。 |
| `cellId` | int | 句柄或标识，用于定位存储记录。 |

### 伪代码

1. 如果满足 `_visualIndexByEntityIndex.TryGetValue(entityIndex, out int visualIndex)`，进入条件分支。
2. 更新 `_dynamicVisualBroadPhasePairs[visualIndex]`.
3. 执行 `_dynamicVisualBroadPhasePairCounts[visualIndex]++;`.
4. 调用 `AddUniqueCellId(...)`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

## MarkVisualNarrowPhaseContact

- 签名:

```csharp
void MarkVisualNarrowPhaseContact(int entityIndex, int cellId)
```

- 源码位置: [Tests/PlayMode/RandomCollision1000VisualTest.cs:1476](../Tests/PlayMode/RandomCollision1000VisualTest.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `entityIndex` | int | ECS 实体或实体索引，用于定位组件数据。 |
| `cellId` | int | 句柄或标识，用于定位存储记录。 |

### 伪代码

1. 如果满足 `_visualIndexByEntityIndex.TryGetValue(entityIndex, out int visualIndex)`，进入条件分支。
2. 更新 `_dynamicVisualNarrowPhaseContacts[visualIndex]`.
3. 执行 `_dynamicVisualNarrowPhaseContactCounts[visualIndex]++;`.
4. 调用 `AddUniqueCellId(...)`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

## MarkVisualSensorOverlap

- 签名:

```csharp
void MarkVisualSensorOverlap(int entityIndex, int cellId)
```

- 源码位置: [Tests/PlayMode/RandomCollision1000VisualTest.cs:1486](../Tests/PlayMode/RandomCollision1000VisualTest.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `entityIndex` | int | ECS 实体或实体索引，用于定位组件数据。 |
| `cellId` | int | 句柄或标识，用于定位存储记录。 |

### 伪代码

1. 如果满足 `_visualIndexByEntityIndex.TryGetValue(entityIndex, out int visualIndex)`，进入条件分支。
2. 执行 `_dynamicVisualSensorOverlapCounts[visualIndex]++;`.
3. 调用 `AddUniqueCellId(...)`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句依赖其他方法或子系统完成实际工作。

## SetVisualColor

- 签名:

```csharp
static void SetVisualColor(GameObject visual, Color color)
```

- 源码位置: [Tests/PlayMode/RandomCollision1000VisualTest.cs:1495](../Tests/PlayMode/RandomCollision1000VisualTest.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `visual` | GameObject | 调用方传入的业务参数。 |
| `color` | Color | 调用方传入的业务参数。 |

### 伪代码

1. 如果满足 `visual == null || !visual.TryGetComponent(out LineRenderer line)`，进入条件分支。
2. 返回 `void`.
3. 更新 `line.startColor`.
4. 更新 `line.endColor`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

## UpdateStatsText

- 签名:

```csharp
void UpdateStatsText()
```

- 源码位置: [Tests/PlayMode/RandomCollision1000VisualTest.cs:1504](../Tests/PlayMode/RandomCollision1000VisualTest.cs)
- 返回值: 无返回值

### 入参

无

### 伪代码

1. 执行 `_frameIndex++;`.
2. 如果满足 `_statsText == null || (_frameIndex & 7) != 0`，进入条件分支。
3. 返回 `void`.
4. 调用 `CountBroadPhasePairs(...)`.
5. 更新 `int contactOutputs`.
6. 更新 `int sensorOutputs`.
7. 更新 `int touchingContacts`.
8. 如果满足 `(_frameIndex & 31) == 0`，进入条件分支。
9. 更新 `_lastApproxOverlapCount`.
10. 更新 `_statsText.text`.
11. 执行 `$"Bodies: {BodyCount}\n" +`.
12. 执行 `$"BP pairs DD/DS: {ddPairs}/{dsPairs}\n" +`.
13. 执行 `$"NP contact outputs: {contactOutputs}\n" +`.
14. 执行 `$"NP sensor outputs: {sensorOutputs}\n" +`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

## CountBroadPhasePairs

- 签名:

```csharp
void CountBroadPhasePairs(out int ddPairs, out int dsPairs)
```

- 源码位置: [Tests/PlayMode/RandomCollision1000VisualTest.cs:1527](../Tests/PlayMode/RandomCollision1000VisualTest.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `ddPairs` | out int | `out` 参数，方法会在返回前写入结果。 |
| `dsPairs` | out int | `out` 参数，方法会在返回前写入结果。 |

### 伪代码

1. 更新 `ddPairs`.
2. 更新 `dsPairs`.
3. 更新 `int cellCount`.
4. 循环处理 `for (int i = 0; i < cellCount; i++)`.
5. 更新 `ref CellNarrowBuffer buf`.
6. 更新 `ddPairs +`.
7. 更新 `dsPairs +`.

### 代码注解

- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[CellNarrowBuffer](CellNarrowBuffer.md)

## CountContactOutputs

- 签名:

```csharp
int CountContactOutputs()
```

- 源码位置: [Tests/PlayMode/RandomCollision1000VisualTest.cs:1541](../Tests/PlayMode/RandomCollision1000VisualTest.cs)
- 返回值: `int`

### 入参

无

### 伪代码

1. 更新 `int count`.
2. 更新 `int cellCount`.
3. 循环处理 `for (int i = 0; i < cellCount; i++)`.
4. 更新 `count +`.
5. 返回 `count`.

### 代码注解

- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

## CountSensorOutputs

- 签名:

```csharp
int CountSensorOutputs()
```

- 源码位置: [Tests/PlayMode/RandomCollision1000VisualTest.cs:1550](../Tests/PlayMode/RandomCollision1000VisualTest.cs)
- 返回值: `int`

### 入参

无

### 伪代码

1. 更新 `int count`.
2. 更新 `int cellCount`.
3. 循环处理 `for (int i = 0; i < cellCount; i++)`.
4. 更新 `count +`.
5. 返回 `count`.

### 代码注解

- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

## LogCellBodyCountsIfNeeded

- 签名:

```csharp
void LogCellBodyCountsIfNeeded()
```

- 源码位置: [Tests/PlayMode/RandomCollision1000VisualTest.cs:1559](../Tests/PlayMode/RandomCollision1000VisualTest.cs)
- 返回值: 无返回值

### 入参

无

### 伪代码

1. 如果满足 `!_worldCreated || _simulationStepIndex <= 0`，进入条件分支。
2. 返回 `void`.
3. 如果满足 `_simulationStepIndex == _lastCellBodyCountLogStep`，进入条件分支。
4. 返回 `void`.
5. 如果满足 `_simulationStepIndex > 1 && _simulationStepIndex % CellBodyCountLogEverySteps != 0`，进入条件分支。
6. 返回 `void`.
7. 调用 `LogCellBodyCounts(...)`.
8. 更新 `_lastCellBodyCountLogStep`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

## LogCellBodyCounts

- 签名:

```csharp
void LogCellBodyCounts()
```

- 源码位置: [Tests/PlayMode/RandomCollision1000VisualTest.cs:1574](../Tests/PlayMode/RandomCollision1000VisualTest.cs)
- 返回值: 无返回值

### 入参

无

### 伪代码

1. 更新 `int cellCount`.
2. 更新 `int gridW`.
3. 更新 `int gridH`.
4. 如果满足 `cellCount <= 0 || gridW <= 0 || gridH <= 0`，进入条件分支。
5. 返回 `void`.
6. 调用 `EnsureCellBodyCountsCapacity(...)`.
7. 调用 `Array.Clear(...)`.
8. 更新 `int bodiesWithCells`.
9. 更新 `int totalBodyCellMemberships`.
10. 循环处理 `for (int i = 0; i < _dynamicEntities.Count; i++)`.
11. 如果满足 `!TryReadShapeCold(_dynamicEntities[i], 0, out ShapeCold cold`，进入条件分支。
12. 调用 `IsValidCellTrackerId(...)`.
13. 执行 `continue;`.
14. 更新 `int shapeCellCount`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[CellTrackerStore](CellTrackerStore.md), [ShapeCold](ShapeCold.md)

## EnsureCellBodyCountsCapacity

- 签名:

```csharp
void EnsureCellBodyCountsCapacity(int cellCount)
```

- 源码位置: [Tests/PlayMode/RandomCollision1000VisualTest.cs:1659](../Tests/PlayMode/RandomCollision1000VisualTest.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `cellCount` | int | 数量、容量或边界参数。 |

### 伪代码

1. 如果满足 `_cellBodyCounts == null || _cellBodyCounts.Length < cellCount`，进入条件分支。
2. 更新 `_cellBodyCounts`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

## CellAlreadyCountedForBody

- 签名:

```csharp
static bool CellAlreadyCountedForBody(int* cellIndices, int currentSlot, int cellId)
```

- 源码位置: [Tests/PlayMode/RandomCollision1000VisualTest.cs:1665](../Tests/PlayMode/RandomCollision1000VisualTest.cs)
- 返回值: `bool`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `cellIndices` | int* | 调用方传入的业务参数。 |
| `currentSlot` | int | 调用方传入的业务参数。 |
| `cellId` | int | 句柄或标识，用于定位存储记录。 |

### 伪代码

1. 循环处理 `for (int i = 0; i < currentSlot; i++)`.
2. 如果满足 `cellIndices[i] == cellId`，进入条件分支。
3. 返回 `true`.
4. 返回 `false`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

## InitializeTraceDocument

- 签名:

```csharp
void InitializeTraceDocument()
```

- 源码位置: [Tests/PlayMode/RandomCollision1000VisualTest.cs:1676](../Tests/PlayMode/RandomCollision1000VisualTest.cs)
- 返回值: 无返回值

### 入参

无

### 伪代码

1. 更新 `string relativePath`.
2. 更新 `_traceDocumentPath`.
3. 更新 `string directory`.
4. 如果满足 `!string.IsNullOrEmpty(directory)`，进入条件分支。
5. 调用 `Directory.CreateDirectory(...)`.
6. 更新 `_traceBuilder.Length`.
7. 调用 `_traceBuilder.AppendLine(...)`.
8. 调用 `_traceBuilder.AppendLine(...)`.
9. 调用 `_traceBuilder.AppendLine(...)`.
10. 调用 `_traceBuilder.AppendLine(...)`.
11. 调用 `_traceBuilder.AppendLine(...)`.
12. 调用 `_traceBuilder.AppendLine(...)`.
13. 调用 `_traceBuilder.AppendLine(...)`.
14. 调用 `_traceBuilder.AppendLine(...)`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[AABB](AABB.md), [PhysicsWorld](PhysicsWorld.md), [SensorOverlap](SensorOverlap.md)

## InitializeAnalysisDocument

- 签名:

```csharp
void InitializeAnalysisDocument()
```

- 源码位置: [Tests/PlayMode/RandomCollision1000VisualTest.cs:1715](../Tests/PlayMode/RandomCollision1000VisualTest.cs)
- 返回值: 无返回值

### 入参

无

### 伪代码

1. 更新 `string relativePath`.
2. 更新 `_analysisDocumentPath`.
3. 更新 `string directory`.
4. 如果满足 `!string.IsNullOrEmpty(directory)`，进入条件分支。
5. 调用 `Directory.CreateDirectory(...)`.
6. 更新 `_analysisBuilder.Length`.
7. 调用 `_analysisBuilder.AppendLine(...)`.
8. 调用 `_analysisBuilder.AppendLine(...)`.
9. 调用 `_analysisBuilder.Append(...)`.
10. 调用 `_analysisBuilder.AppendLine(...)`.
11. 调用 `_analysisBuilder.AppendLine(...)`.
12. 执行 `"This document only organizes Unity physics pipeline output from CellBuffers, CellContactOutputs, and CellSensorOutputs. " +`.
13. 执行 `"No broadphase pair set replay is performed here; compare it against the Python independent analysis.");`.
14. 调用 `_analysisBuilder.AppendLine(...)`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

## FinishAnalysisDocument

- 签名:

```csharp
void FinishAnalysisDocument()
```

- 源码位置: [Tests/PlayMode/RandomCollision1000VisualTest.cs:1754](../Tests/PlayMode/RandomCollision1000VisualTest.cs)
- 返回值: 无返回值

### 入参

无

### 伪代码

1. 如果满足 `string.IsNullOrEmpty(_analysisDocumentPath)`，进入条件分支。
2. 返回 `void`.
3. 更新 `_analysisBuilder.Length`.
4. 调用 `_analysisBuilder.AppendLine(...)`.
5. 调用 `_analysisBuilder.Append(...)`.
6. 调用 `Append(...)`.
7. 调用 `Append(...)`.
8. 调用 `Append(...)`.
9. 调用 `AppendLine(...)`.
10. 调用 `File.AppendAllText(...)`.
11. 更新 `_analysisDocumentPath`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

## FinishTraceDocument

- 签名:

```csharp
void FinishTraceDocument()
```

- 源码位置: [Tests/PlayMode/RandomCollision1000VisualTest.cs:1771](../Tests/PlayMode/RandomCollision1000VisualTest.cs)
- 返回值: 无返回值

### 入参

无

### 伪代码

1. 调用 `FinishAnalysisDocument(...)`.
2. 如果满足 `string.IsNullOrEmpty(_traceDocumentPath)`，进入条件分支。
3. 返回 `void`.
4. 更新 `_traceBuilder.Length`.
5. 调用 `_traceBuilder.AppendLine(...)`.
6. 调用 `_traceBuilder.Append(...)`.
7. 调用 `Append(...)`.
8. 调用 `Append(...)`.
9. 调用 `Append(...)`.
10. 调用 `AppendLine(...)`.
11. 调用 `File.AppendAllText(...)`.
12. 更新 `_traceDocumentPath`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

## WriteTraceSnapshotIfNeeded

- 签名:

```csharp
void WriteTraceSnapshotIfNeeded()
```

- 源码位置: [Tests/PlayMode/RandomCollision1000VisualTest.cs:1790](../Tests/PlayMode/RandomCollision1000VisualTest.cs)
- 返回值: 无返回值

### 入参

无

### 伪代码

1. 如果满足 `string.IsNullOrEmpty(_traceDocumentPath)`，进入条件分支。
2. 返回 `void`.
3. 如果满足 `_traceSnapshotCount >= TraceMaxSnapshots`，进入条件分支。
4. 返回 `void`.
5. 如果满足 `_simulationStepIndex == _lastTraceStepIndex`，进入条件分支。
6. 返回 `void`.
7. 如果满足 `_traceSnapshotCount > 0 && _simulationStepIndex % TraceWriteEverySteps != 0`，进入条件分支。
8. 返回 `void`.
9. 调用 `WriteTraceSnapshot(...)`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

## WriteTraceSnapshot

- 签名:

```csharp
void WriteTraceSnapshot()
```

- 源码位置: [Tests/PlayMode/RandomCollision1000VisualTest.cs:1807](../Tests/PlayMode/RandomCollision1000VisualTest.cs)
- 返回值: 无返回值

### 入参

无

### 伪代码

1. 调用 `RebuildNarrowPhaseTraceCache(...)`.
2. 调用 `RefreshPairDebugState(...)`.
3. 调用 `CountBroadPhasePairs(...)`.
4. 更新 `int contactOutputs`.
5. 更新 `int sensorOutputs`.
6. 更新 `_traceBuilder.Length`.
7. 调用 `_traceBuilder.AppendLine(...)`.
8. 调用 `_traceBuilder.Append(...)`.
9. 调用 `Append(...)`.
10. 调用 `Append(...)`.
11. 调用 `Append(...)`.
12. 调用 `AppendLine(...)`.
13. 调用 `_traceBuilder.AppendLine(...)`.
14. 更新 `_traceBuilder.Append("Summary: bpDD`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

## RebuildNarrowPhaseTraceCache

- 签名:

```csharp
void RebuildNarrowPhaseTraceCache()
```

- 源码位置: [Tests/PlayMode/RandomCollision1000VisualTest.cs:1839](../Tests/PlayMode/RandomCollision1000VisualTest.cs)
- 返回值: 无返回值

### 入参

无

### 伪代码

1. 调用 `_narrowPhaseTraceByPairKey.Clear(...)`.
2. 更新 `int cellCount`.
3. 循环处理 `for (int i = 0; i < cellCount; i++)`.
4. 更新 `ref CellContactOutput output`.
5. 循环处理 `for (int j = 0; j < output.Count; j++)`.
6. 更新 `ref ContactCandidate candidate`.
7. 调用 `AddNarrowPhaseTrace(...)`.
8. 执行 `i, hasContact: true, hasSensorOverlap: false,`.
9. 执行 `candidate.Manifold.PointCount, candidate.PairTypeTag, candidate.FlagsA, candidate.FlagsB);`.
10. 更新 `ref CellSensorOutput sensorOutput`.
11. 循环处理 `for (int j = 0; j < sensorOutput.Count; j++)`.
12. 调用 `AddNarrowPhaseTrace(...)`.
13. 执行 `i, hasContact: false, hasSensorOverlap: true,`.
14. 执行 `0, PairType.DD, 0, 0);`.

### 代码注解

- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[CellContactOutput](CellContactOutput.md), [CellSensorOutput](CellSensorOutput.md), [ContactCandidate](ContactCandidate.md), [Manifold](Manifold.md), [PairType](PairType.md)

## AddNarrowPhaseTrace

- 签名:

```csharp
void AddNarrowPhaseTrace( int packedShapeIdA, int packedShapeIdB, int cellId, bool hasContact, bool hasSensorOverlap, int pointCount, byte pairTypeTag, byte flagsA, byte flagsB)
```

- 源码位置: [Tests/PlayMode/RandomCollision1000VisualTest.cs:1865](../Tests/PlayMode/RandomCollision1000VisualTest.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `packedShapeIdA` | int | 调用方传入的业务参数。 |
| `packedShapeIdB` | int | 调用方传入的业务参数。 |
| `cellId` | int | 句柄或标识，用于定位存储记录。 |
| `hasContact` | bool | 调用方传入的业务参数。 |
| `hasSensorOverlap` | bool | 调用方传入的业务参数。 |
| `pointCount` | int | 数量、容量或边界参数。 |
| `pairTypeTag` | byte | 调用方传入的业务参数。 |
| `flagsA` | byte | 调用方传入的业务参数。 |
| `flagsB` | byte | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `ulong key`.
2. 调用 `_narrowPhaseTraceByPairKey.TryGetValue(...)`.
3. 更新 `trace.CellId`.
4. 更新 `trace.PairTypeTag`.
5. 如果满足 `hasContact`，进入条件分支。
6. 更新 `trace.HasContact`.
7. 更新 `trace.PointCount`.
8. 更新 `trace.FlagsA`.
9. 更新 `trace.FlagsB`.
10. 如果满足 `hasSensorOverlap`，进入条件分支。
11. 更新 `trace.HasSensorOverlap`.
12. 更新 `_narrowPhaseTraceByPairKey[key]`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[NarrowPhasePairTrace](NarrowPhasePairTrace.md)

## WriteAnalysisSnapshot

- 签名:

```csharp
void WriteAnalysisSnapshot(int ddPairs, int dsPairs, int contactOutputs, int sensorOutputs)
```

- 源码位置: [Tests/PlayMode/RandomCollision1000VisualTest.cs:1895](../Tests/PlayMode/RandomCollision1000VisualTest.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `ddPairs` | int | 调用方传入的业务参数。 |
| `dsPairs` | int | 调用方传入的业务参数。 |
| `contactOutputs` | int | 调用方传入的业务参数。 |
| `sensorOutputs` | int | 调用方传入的业务参数。 |

### 伪代码

1. 如果满足 `string.IsNullOrEmpty(_analysisDocumentPath)`，进入条件分支。
2. 返回 `void`.
3. 调用 `CollectAnalysisShapes(...)`.
4. 更新 `List<AnalysisPairSnapshot> unityPairs`.
5. 更新 `var aabbResultCounts`.
6. 更新 `var unityResultCounts`.
7. 更新 `int impossibleActualHits`.
8. 更新 `int aabbPotentialButRejected`.
9. 循环处理 `for (int i = 0; i < unityPairs.Count; i++)`.
10. 更新 `AnalysisPairSnapshot pair`.
11. 调用 `IncrementCounter(...)`.
12. 如果满足 `if (pair.AabbNarrowResult == "AabbSeparated" &&`，进入条件分支。
13. 执行 `(pair.UnityResult == "Contact" || pair.UnityResult == "SensorOverlap"))`.
14. 执行 `impossibleActualHits++;`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[AABB](AABB.md), [AnalysisPairSnapshot](AnalysisPairSnapshot.md), [PairType](PairType.md), [SensorOverlap](SensorOverlap.md), [ShapeDebugSnapshot](ShapeDebugSnapshot.md)

## CollectAnalysisShapes

- 签名:

```csharp
void CollectAnalysisShapes(out List<ShapeDebugSnapshot> shapes, out Dictionary<int, ShapeDebugSnapshot> shapeById)
```

- 源码位置: [Tests/PlayMode/RandomCollision1000VisualTest.cs:1976](../Tests/PlayMode/RandomCollision1000VisualTest.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `shapes` | out List<[ShapeDebugSnapshot](ShapeDebugSnapshot.md)> | `out` 参数，方法会在返回前写入结果。 |
| `shapeById` | out Dictionary<int, [ShapeDebugSnapshot](ShapeDebugSnapshot.md)> | `out` 参数，方法会在返回前写入结果。 |

### 伪代码

1. 更新 `int rows`.
2. 更新 `shapes`.
3. 更新 `shapeById`.
4. 循环处理 `for (int i = 0; i < rows; i++)`.
5. 更新 `EcsEntity entity`.
6. 如果满足 `TryReadShapeDebugSnapshot(entity, 0, out ShapeDebugSnapshot shape0)`，进入条件分支。
7. 调用 `AddAnalysisShape(...)`.
8. 如果满足 `TryReadShapeDebugSnapshot(entity, 1, out ShapeDebugSnapshot shape1)`，进入条件分支。
9. 调用 `AddAnalysisShape(...)`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[ShapeDebugSnapshot](ShapeDebugSnapshot.md)

## AddAnalysisShape

- 签名:

```csharp
static void AddAnalysisShape( List<ShapeDebugSnapshot> shapes, Dictionary<int, ShapeDebugSnapshot> shapeById, ShapeDebugSnapshot shape)
```

- 源码位置: [Tests/PlayMode/RandomCollision1000VisualTest.cs:1992](../Tests/PlayMode/RandomCollision1000VisualTest.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `shapes` | List<[ShapeDebugSnapshot](ShapeDebugSnapshot.md)> | 调用方传入的业务参数。 |
| `shapeById` | Dictionary<int, [ShapeDebugSnapshot](ShapeDebugSnapshot.md)> | 句柄或标识，用于定位存储记录。 |
| `shape` | [ShapeDebugSnapshot](ShapeDebugSnapshot.md) | 调用方传入的业务参数。 |

### 伪代码

1. 调用 `shapes.Add(...)`.
2. 更新 `shapeById[shape.PackedShapeId]`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[ShapeDebugSnapshot](ShapeDebugSnapshot.md)

## CollectUnityAnalysisPairs

- 签名:

```csharp
List<AnalysisPairSnapshot> CollectUnityAnalysisPairs( Dictionary<int, ShapeDebugSnapshot> shapeById, int maxRows, out int totalRows)
```

- 源码位置: [Tests/PlayMode/RandomCollision1000VisualTest.cs:2001](../Tests/PlayMode/RandomCollision1000VisualTest.cs)
- 返回值: `List<[AnalysisPairSnapshot](AnalysisPairSnapshot.md)>`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `shapeById` | Dictionary<int, [ShapeDebugSnapshot](ShapeDebugSnapshot.md)> | 句柄或标识，用于定位存储记录。 |
| `maxRows` | int | 数量、容量或边界参数。 |
| `totalRows` | out int | `out` 参数，方法会在返回前写入结果。 |

### 伪代码

1. 更新 `totalRows`.
2. 更新 `var pairs`.
3. 更新 `int cellCount`.
4. 循环处理 `for (int cellId = 0; cellId < cellCount; cellId++)`.
5. 更新 `ref CellNarrowBuffer buf`.
6. 循环处理 `for (int j = 0; j < buf.DDPairCount; j++)`.
7. 执行 `totalRows++;`.
8. 如果满足 `pairs.Count < maxRows`，进入条件分支。
9. 调用 `pairs.Add(...)`.
10. 循环处理 `for (int j = 0; j < buf.DSPairCount; j++)`.
11. 执行 `totalRows++;`.
12. 如果满足 `pairs.Count < maxRows`，进入条件分支。
13. 调用 `pairs.Add(...)`.
14. 返回 `pairs`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[AnalysisPairSnapshot](AnalysisPairSnapshot.md), [CellNarrowBuffer](CellNarrowBuffer.md), [PairType](PairType.md), [ShapeDebugSnapshot](ShapeDebugSnapshot.md)

## BuildUnityAnalysisPair

- 签名:

```csharp
AnalysisPairSnapshot BuildUnityAnalysisPair( ref CellNarrowBuffer buf, int cellId, byte pairType, int localA, int localB, Dictionary<int, ShapeDebugSnapshot> shapeById)
```

- 源码位置: [Tests/PlayMode/RandomCollision1000VisualTest.cs:2030](../Tests/PlayMode/RandomCollision1000VisualTest.cs)
- 返回值: `[AnalysisPairSnapshot](AnalysisPairSnapshot.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `buf` | ref [CellNarrowBuffer](CellNarrowBuffer.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| `cellId` | int | 句柄或标识，用于定位存储记录。 |
| `pairType` | byte | 调用方传入的业务参数。 |
| `localA` | int | 调用方传入的业务参数。 |
| `localB` | int | 调用方传入的业务参数。 |
| `shapeById` | Dictionary<int, [ShapeDebugSnapshot](ShapeDebugSnapshot.md)> | 句柄或标识，用于定位存储记录。 |

### 伪代码

1. 更新 `int packedA`.
2. 更新 `int packedB`.
3. 更新 `ShapeDebugSnapshot shapeA`.
4. 更新 `ShapeDebugSnapshot shapeB`.
5. 调用 `NormalizeAnalysisPair(...)`.
6. 更新 `string result`.
7. 更新 `ulong pairKey`.
8. 如果满足 `_narrowPhaseTraceByPairKey.TryGetValue(pairKey, out NarrowPhasePairTrace trace)`，进入条件分支。
9. 如果满足 `trace.HasContact`，进入条件分支。
10. 更新 `result`.
11. 调用 `if(...)`.
12. 更新 `result`.
13. 返回 `new AnalysisPairSnapshot`.
14. 更新 `CellId`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[AnalysisPairSnapshot](AnalysisPairSnapshot.md), [CellNarrowBuffer](CellNarrowBuffer.md), [NarrowPhasePairTrace](NarrowPhasePairTrace.md), [PairType](PairType.md), [SensorOverlap](SensorOverlap.md), [ShapeDebugSnapshot](ShapeDebugSnapshot.md)

## GetAnalysisShapeSnapshot

- 签名:

```csharp
ShapeDebugSnapshot GetAnalysisShapeSnapshot(Dictionary<int, ShapeDebugSnapshot> shapeById, int packedShapeId)
```

- 源码位置: [Tests/PlayMode/RandomCollision1000VisualTest.cs:2065](../Tests/PlayMode/RandomCollision1000VisualTest.cs)
- 返回值: `[ShapeDebugSnapshot](ShapeDebugSnapshot.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `shapeById` | Dictionary<int, [ShapeDebugSnapshot](ShapeDebugSnapshot.md)> | 句柄或标识，用于定位存储记录。 |
| `packedShapeId` | int | 句柄或标识，用于定位存储记录。 |

### 伪代码

1. 如果满足 `shapeById.TryGetValue(packedShapeId, out ShapeDebugSnapshot shape)`，进入条件分支。
2. 返回 `shape`.
3. 更新 `int entity`.
4. 更新 `int slot`.
5. 调用 `TryReadShapeDebugSnapshot(...)`.
6. 返回 `shape`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[ShapeDebugSnapshot](ShapeDebugSnapshot.md)

## WorldAabbOverlaps

- 签名:

```csharp
static bool WorldAabbOverlaps(ShapeDebugSnapshot a, ShapeDebugSnapshot b)
```

- 源码位置: [Tests/PlayMode/RandomCollision1000VisualTest.cs:2076](../Tests/PlayMode/RandomCollision1000VisualTest.cs)
- 返回值: `bool`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `a` | [ShapeDebugSnapshot](ShapeDebugSnapshot.md) | 调用方传入的业务参数。 |
| `b` | [ShapeDebugSnapshot](ShapeDebugSnapshot.md) | 调用方传入的业务参数。 |

### 伪代码

1. 返回 `a.WorldMinX <= b.WorldMaxX && a.WorldMaxX >= b.WorldMinX &&`.
2. 更新 `a.WorldMinY <`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[ShapeDebugSnapshot](ShapeDebugSnapshot.md)

## PredictAnalysisAabbNarrow

- 签名:

```csharp
static string PredictAnalysisAabbNarrow(ShapeDebugSnapshot a, ShapeDebugSnapshot b)
```

- 源码位置: [Tests/PlayMode/RandomCollision1000VisualTest.cs:2082](../Tests/PlayMode/RandomCollision1000VisualTest.cs)
- 返回值: `string`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `a` | [ShapeDebugSnapshot](ShapeDebugSnapshot.md) | 调用方传入的业务参数。 |
| `b` | [ShapeDebugSnapshot](ShapeDebugSnapshot.md) | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `bool sensorA`.
2. 更新 `bool sensorB`.
3. 如果满足 `sensorA && sensorB`，进入条件分支。
4. 返回 `"SkippedSensorSensor"`.
5. 如果满足 `!WorldAabbOverlaps(a, b)`，进入条件分支。
6. 返回 `"AabbSeparated"`.
7. 返回 `sensorA || sensorB ? "AabbSensorOverlap" : "AabbPotentialContact"`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[ShapeBPFlags](ShapeBPFlags.md), [ShapeDebugSnapshot](ShapeDebugSnapshot.md)

## NormalizeAnalysisPair

- 签名:

```csharp
static void NormalizeAnalysisPair(byte pairType, ref ShapeDebugSnapshot shapeA, ref ShapeDebugSnapshot shapeB)
```

- 源码位置: [Tests/PlayMode/RandomCollision1000VisualTest.cs:2093](../Tests/PlayMode/RandomCollision1000VisualTest.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `pairType` | byte | 调用方传入的业务参数。 |
| `shapeA` | ref [ShapeDebugSnapshot](ShapeDebugSnapshot.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| `shapeB` | ref [ShapeDebugSnapshot](ShapeDebugSnapshot.md) | `ref` 参数，方法会直接读写调用方传入的值。 |

### 伪代码

1. 如果满足 `pairType != PairType.DD || (uint)shapeA.PackedShapeId <= (uint)shapeB.PackedShapeId`，进入条件分支。
2. 返回 `void`.
3. 更新 `ShapeDebugSnapshot tmp`.
4. 更新 `shapeA`.
5. 更新 `shapeB`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[PairType](PairType.md), [ShapeDebugSnapshot](ShapeDebugSnapshot.md)

## CountAnalysisPairsByType

- 签名:

```csharp
static int CountAnalysisPairsByType(List<AnalysisPairSnapshot> pairs, byte pairType)
```

- 源码位置: [Tests/PlayMode/RandomCollision1000VisualTest.cs:2103](../Tests/PlayMode/RandomCollision1000VisualTest.cs)
- 返回值: `int`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `pairs` | List<[AnalysisPairSnapshot](AnalysisPairSnapshot.md)> | 调用方传入的业务参数。 |
| `pairType` | byte | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `int count`.
2. 循环处理 `for (int i = 0; i < pairs.Count; i++)`.
3. 如果满足 `pairs[i].PairType == pairType`，进入条件分支。
4. 执行 `count++;`.
5. 返回 `count`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[AnalysisPairSnapshot](AnalysisPairSnapshot.md), [PairType](PairType.md)

## IncrementCounter

- 签名:

```csharp
static void IncrementCounter(Dictionary<string, int> counter, string key)
```

- 源码位置: [Tests/PlayMode/RandomCollision1000VisualTest.cs:2115](../Tests/PlayMode/RandomCollision1000VisualTest.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `counter` | Dictionary<string, int> | 数量、容量或边界参数。 |
| `key` | string | 调用方传入的业务参数。 |

### 伪代码

1. 如果满足 `counter.TryGetValue(key, out int value)`，进入条件分支。
2. 更新 `counter[key]`.
3. 执行 `else`.
4. 更新 `counter[key]`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

## AppendAnalysisMetricTable

- 签名:

```csharp
void AppendAnalysisMetricTable( int ddPairs, int dsPairs, int contactOutputs, int sensorOutputs, int unityPairRows, bool pairRowsComplete, int pipelineDD, int pipelineDS, int pipelineTotal, int shapeCount)
```

- 源码位置: [Tests/PlayMode/RandomCollision1000VisualTest.cs:2123](../Tests/PlayMode/RandomCollision1000VisualTest.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `ddPairs` | int | 调用方传入的业务参数。 |
| `dsPairs` | int | 调用方传入的业务参数。 |
| `contactOutputs` | int | 调用方传入的业务参数。 |
| `sensorOutputs` | int | 调用方传入的业务参数。 |
| `unityPairRows` | int | 调用方传入的业务参数。 |
| `pairRowsComplete` | bool | 调用方传入的业务参数。 |
| `pipelineDD` | int | 调用方传入的业务参数。 |
| `pipelineDS` | int | 调用方传入的业务参数。 |
| `pipelineTotal` | int | 调用方传入的业务参数。 |
| `shapeCount` | int | 数量、容量或边界参数。 |

### 伪代码

1. 调用 `_analysisBuilder.AppendLine(...)`.
2. 调用 `_analysisBuilder.AppendLine(...)`.
3. 调用 `AppendAnalysisTableRow(...)`.
4. 调用 `AppendAnalysisTableRow(...)`.
5. 调用 `AppendAnalysisTableRow(...)`.
6. 调用 `AppendAnalysisTableRow(...)`.
7. 调用 `AppendAnalysisTableRow(...)`.
8. 调用 `AppendAnalysisTableRow(...)`.
9. 调用 `AppendAnalysisTableRow(...)`.
10. 调用 `AppendAnalysisTableRow(...)`.
11. 调用 `AppendAnalysisTableRow(...)`.
12. 调用 `AppendAnalysisTableRow(...)`.
13. 调用 `AppendAnalysisTableRow(...)`.
14. 调用 `AppendAnalysisTableRow(...)`.

### 代码注解

- 该语句依赖其他方法或子系统完成实际工作。

## AppendAnalysisCounterTable

- 签名:

```csharp
void AppendAnalysisCounterTable(string keyHeader, string valueHeader, Dictionary<string, int> counter)
```

- 源码位置: [Tests/PlayMode/RandomCollision1000VisualTest.cs:2151](../Tests/PlayMode/RandomCollision1000VisualTest.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `keyHeader` | string | 调用方传入的业务参数。 |
| `valueHeader` | string | 调用方传入的业务参数。 |
| `counter` | Dictionary<string, int> | 数量、容量或边界参数。 |

### 伪代码

1. 调用 `_analysisBuilder.Append(...)`.
2. 调用 `_analysisBuilder.AppendLine(...)`.
3. 更新 `var keys`.
4. 调用 `keys.Sort(...)`.
5. 循环处理 `for (int i = 0; i < keys.Count; i++)`.
6. 调用 `AppendAnalysisTableRow(...)`.

### 代码注解

- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

## AppendUnityPipelineAnalysisPairRows

- 签名:

```csharp
void AppendUnityPipelineAnalysisPairRows( List<AnalysisPairSnapshot> unityPairs, int unityTotalRows)
```

- 源码位置: [Tests/PlayMode/RandomCollision1000VisualTest.cs:2161](../Tests/PlayMode/RandomCollision1000VisualTest.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `unityPairs` | List<[AnalysisPairSnapshot](AnalysisPairSnapshot.md)> | 调用方传入的业务参数。 |
| `unityTotalRows` | int | 调用方传入的业务参数。 |

### 伪代码

1. 调用 `_analysisBuilder.AppendLine(...)`.
2. 调用 `_analysisBuilder.AppendLine(...)`.
3. 调用 `_analysisBuilder.AppendLine(...)`.
4. 调用 `_analysisBuilder.AppendLine(...)`.
5. 更新 `int rows`.
6. 循环处理 `for (int i = 0; i < rows; i++)`.
7. 更新 `AnalysisPairSnapshot pair`.
8. 调用 `_analysisBuilder.Append(...)`.
9. 调用 `Append(...)`.
10. 调用 `Append(...)`.
11. 调用 `Append(...)`.
12. 调用 `Append(...)`.
13. 调用 `Append(...)`.
14. 调用 `Append(...)`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[AnalysisPairSnapshot](AnalysisPairSnapshot.md), [PairType](PairType.md)

## AppendAnalysisMetadataRow

- 签名:

```csharp
void AppendAnalysisMetadataRow(string key, int value)
```

- 源码位置: [Tests/PlayMode/RandomCollision1000VisualTest.cs:2206](../Tests/PlayMode/RandomCollision1000VisualTest.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `key` | string | 调用方传入的业务参数。 |
| `value` | int | 调用方传入的业务参数。 |

### 伪代码

1. 调用 `AppendAnalysisTableRow(...)`.

### 代码注解

- 该语句依赖其他方法或子系统完成实际工作。

## AppendAnalysisMetadataRow

- 签名:

```csharp
void AppendAnalysisMetadataRow(string key, string value)
```

- 源码位置: [Tests/PlayMode/RandomCollision1000VisualTest.cs:2211](../Tests/PlayMode/RandomCollision1000VisualTest.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `key` | string | 调用方传入的业务参数。 |
| `value` | string | 调用方传入的业务参数。 |

### 伪代码

1. 调用 `AppendAnalysisTableRow(...)`.

### 代码注解

- 该语句依赖其他方法或子系统完成实际工作。

## AppendAnalysisTableRow

- 签名:

```csharp
void AppendAnalysisTableRow(string key, int value)
```

- 源码位置: [Tests/PlayMode/RandomCollision1000VisualTest.cs:2216](../Tests/PlayMode/RandomCollision1000VisualTest.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `key` | string | 调用方传入的业务参数。 |
| `value` | int | 调用方传入的业务参数。 |

### 伪代码

1. 调用 `AppendAnalysisTableRow(...)`.

### 代码注解

- 该语句依赖其他方法或子系统完成实际工作。

## AppendAnalysisTableRow

- 签名:

```csharp
void AppendAnalysisTableRow(string key, string value)
```

- 源码位置: [Tests/PlayMode/RandomCollision1000VisualTest.cs:2221](../Tests/PlayMode/RandomCollision1000VisualTest.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `key` | string | 调用方传入的业务参数。 |
| `value` | string | 调用方传入的业务参数。 |

### 伪代码

1. 调用 `_analysisBuilder.Append(...)`.

### 代码注解

- 该语句依赖其他方法或子系统完成实际工作。

## AppendBodyTraceTable

- 签名:

```csharp
void AppendBodyTraceTable()
```

- 源码位置: [Tests/PlayMode/RandomCollision1000VisualTest.cs:2226](../Tests/PlayMode/RandomCollision1000VisualTest.cs)
- 返回值: 无返回值

### 入参

无

### 伪代码

1. 调用 `_traceBuilder.AppendLine(...)`.
2. 调用 `_traceBuilder.AppendLine(...)`.
3. 调用 `_traceBuilder.AppendLine(...)`.
4. 调用 `_traceBuilder.AppendLine(...)`.
5. 更新 `int rows`.
6. 循环处理 `for (int i = 0; i < rows; i++)`.
7. 更新 `EcsEntity entity`.
8. 调用 `TryReadShapeDebugSnapshot(...)`.
9. 调用 `TryReadShapeDebugSnapshot(...)`.
10. 调用 `_traceBuilder.Append(...)`.
11. 调用 `Append(...)`.
12. 调用 `Append(...)`.
13. 调用 `Append(...)`.
14. 调用 `Append(...)`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[ShapeDebugSnapshot](ShapeDebugSnapshot.md), [ShapeType](ShapeType.md)

## AppendBroadPhasePairTraceTable

- 签名:

```csharp
void AppendBroadPhasePairTraceTable()
```

- 源码位置: [Tests/PlayMode/RandomCollision1000VisualTest.cs:2280](../Tests/PlayMode/RandomCollision1000VisualTest.cs)
- 返回值: 无返回值

### 入参

无

### 伪代码

1. 调用 `_traceBuilder.AppendLine(...)`.
2. 调用 `_traceBuilder.AppendLine(...)`.
3. 调用 `_traceBuilder.AppendLine(...)`.
4. 调用 `_traceBuilder.AppendLine(...)`.
5. 更新 `int totalRows`.
6. 更新 `int writtenRows`.
7. 更新 `int cellCount`.
8. 循环处理 `for (int cellId = 0; cellId < cellCount; cellId++)`.
9. 更新 `ref CellNarrowBuffer buf`.
10. 循环处理 `for (int j = 0; j < buf.DDPairCount; j++)`.
11. 执行 `totalRows++;`.
12. 如果满足 `writtenRows < TraceMaxPairRowsPerSnapshot`，进入条件分支。
13. 调用 `AppendBroadPhasePairTraceRow(...)`.
14. 执行 `writtenRows++;`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[CellNarrowBuffer](CellNarrowBuffer.md), [PairType](PairType.md)

## AppendBroadPhasePairTraceRow

- 签名:

```csharp
void AppendBroadPhasePairTraceRow( ref CellNarrowBuffer buf, int cellId, byte pairType, int localA, int localB)
```

- 源码位置: [Tests/PlayMode/RandomCollision1000VisualTest.cs:2327](../Tests/PlayMode/RandomCollision1000VisualTest.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `buf` | ref [CellNarrowBuffer](CellNarrowBuffer.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| `cellId` | int | 句柄或标识，用于定位存储记录。 |
| `pairType` | byte | 调用方传入的业务参数。 |
| `localA` | int | 调用方传入的业务参数。 |
| `localB` | int | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `int packedA`.
2. 更新 `int packedB`.
3. 更新 `int entityA`.
4. 更新 `int entityB`.
5. 更新 `int slotA`.
6. 更新 `int slotB`.
7. 调用 `TryReadShapeDebugSnapshot(...)`.
8. 调用 `TryReadShapeDebugSnapshot(...)`.
9. 更新 `string result`.
10. 更新 `int resultCell`.
11. 更新 `int pointCount`.
12. 更新 `ulong pairKey`.
13. 如果满足 `_narrowPhaseTraceByPairKey.TryGetValue(pairKey, out NarrowPhasePairTrace trace)`，进入条件分支。
14. 更新 `resultCell`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[CellNarrowBuffer](CellNarrowBuffer.md), [NarrowPhasePairTrace](NarrowPhasePairTrace.md), [SensorOverlap](SensorOverlap.md), [ShapeDebugSnapshot](ShapeDebugSnapshot.md), [ShapeType](ShapeType.md)

## FormatPairType

- 签名:

```csharp
static string FormatPairType(byte pairType)
```

- 源码位置: [Tests/PlayMode/RandomCollision1000VisualTest.cs:2384](../Tests/PlayMode/RandomCollision1000VisualTest.cs)
- 返回值: `string`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `pairType` | byte | 调用方传入的业务参数。 |

### 伪代码

1. 返回 `pairType == PairType.DD ? "DD" : "DS"`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[PairType](PairType.md)

## FormatShapeId

- 签名:

```csharp
static string FormatShapeId(int packedShapeId)
```

- 源码位置: [Tests/PlayMode/RandomCollision1000VisualTest.cs:2389](../Tests/PlayMode/RandomCollision1000VisualTest.cs)
- 返回值: `string`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `packedShapeId` | int | 句柄或标识，用于定位存储记录。 |

### 伪代码

1. 返回 `packedShapeId.ToString(CultureInfo.InvariantCulture) + " (0x" +`.
2. 调用 `packedShapeId.ToString(...)`.

### 代码注解

- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

## FormatTraceCellText

- 签名:

```csharp
static string FormatTraceCellText(string cells)
```

- 源码位置: [Tests/PlayMode/RandomCollision1000VisualTest.cs:2395](../Tests/PlayMode/RandomCollision1000VisualTest.cs)
- 返回值: `string`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `cells` | string | 调用方传入的业务参数。 |

### 伪代码

1. 返回 `string.IsNullOrEmpty(cells) ? "-" : cells`.

### 代码注解

- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

## CountTouchingContacts

- 签名:

```csharp
int CountTouchingContacts()
```

- 源码位置: [Tests/PlayMode/RandomCollision1000VisualTest.cs:2400](../Tests/PlayMode/RandomCollision1000VisualTest.cs)
- 返回值: `int`

### 入参

无

### 伪代码

1. 更新 `int count`.
2. 更新 `int* flags`.
3. 更新 `int capacity`.
4. 更新 `int mask`.
5. 循环处理 `for (int i = 0; i < capacity; i++)`.
6. 更新 `int f`.
7. 如果满足 `(f & mask) == (int)ContactFlag.Touching`，进入条件分支。
8. 执行 `count++;`.
9. 返回 `count`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[ContactFields](ContactFields.md), [ContactFlag](ContactFlag.md), [ContactStore](ContactStore.md)

## CountApproxBodyOverlaps

- 签名:

```csharp
int CountApproxBodyOverlaps()
```

- 源码位置: [Tests/PlayMode/RandomCollision1000VisualTest.cs:2417](../Tests/PlayMode/RandomCollision1000VisualTest.cs)
- 返回值: `int`

### 入参

无

### 伪代码

1. 更新 `int count`.
2. 循环处理 `for (int i = 0; i < _dynamicEntities.Count; i++)`.
3. 更新 `EcsEntity a`.
4. 更新 `PhysTransform xfA`.
5. 更新 `PhysBodyState bodyA`.
6. 更新 `float ax`.
7. 更新 `float ay`.
8. 更新 `float ar`.
9. 循环处理 `for (int j = i + 1; j < _dynamicEntities.Count; j++)`.
10. 更新 `EcsEntity b`.
11. 更新 `PhysTransform xfB`.
12. 更新 `PhysBodyState bodyB`.
13. 更新 `float bx`.
14. 更新 `float by`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[FP](FP.md), [PhysBodyState](PhysBodyState.md), [PhysTransform](PhysTransform.md)

## CreateCircleVisual

- 签名:

```csharp
GameObject CreateCircleVisual(string name, float radius, Color color)
```

- 源码位置: [Tests/PlayMode/RandomCollision1000VisualTest.cs:2448](../Tests/PlayMode/RandomCollision1000VisualTest.cs)
- 返回值: `GameObject`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `name` | string | 调用方传入的业务参数。 |
| `radius` | float | 调用方传入的业务参数。 |
| `color` | Color | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `const int segments`.
2. 更新 `var points`.
3. 循环处理 `for (int i = 0; i < segments; i++)`.
4. 更新 `float angle`.
5. 更新 `points[i]`.
6. 返回 `CreateLineVisual(name, points, true, 0.035f, color)`.

### 代码注解

- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

## CreatePolygonVisual

- 签名:

```csharp
GameObject CreatePolygonVisual(string name, in Polygon polygon, Color color)
```

- 源码位置: [Tests/PlayMode/RandomCollision1000VisualTest.cs:2461](../Tests/PlayMode/RandomCollision1000VisualTest.cs)
- 返回值: `GameObject`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `name` | string | 调用方传入的业务参数。 |
| `polygon` | in [Polygon](Polygon.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `color` | Color | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `var points`.
2. 循环处理 `for (int i = 0; i < polygon.Count; i++)`.
3. 更新 `points[i]`.
4. 返回 `CreateLineVisual(name, points, true, 0.04f, color)`.

### 代码注解

- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[Polygon](Polygon.md)

## CreateFatAabbVisual

- 签名:

```csharp
GameObject CreateFatAabbVisual(string name, float lineWidth)
```

- 源码位置: [Tests/PlayMode/RandomCollision1000VisualTest.cs:2470](../Tests/PlayMode/RandomCollision1000VisualTest.cs)
- 返回值: `GameObject`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `name` | string | 调用方传入的业务参数。 |
| `lineWidth` | float | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `var points`.
2. 执行 `Vector3.zero,`.
3. 执行 `Vector3.zero,`.
4. 执行 `Vector3.zero,`.
5. 执行 `Vector3.zero`.
6. 返回 `CreateLineVisual(name, points, true, lineWidth, FatAabbColor, -4)`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

## SetRectangleLinePoints

- 签名:

```csharp
static void SetRectangleLinePoints(GameObject visual, float minX, float minY, float maxX, float maxY)
```

- 源码位置: [Tests/PlayMode/RandomCollision1000VisualTest.cs:2482](../Tests/PlayMode/RandomCollision1000VisualTest.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `visual` | GameObject | 调用方传入的业务参数。 |
| `minX` | float | 数量、容量或边界参数。 |
| `minY` | float | 数量、容量或边界参数。 |
| `maxX` | float | 数量、容量或边界参数。 |
| `maxY` | float | 数量、容量或边界参数。 |

### 伪代码

1. 如果满足 `visual == null || !visual.TryGetComponent(out LineRenderer line)`，进入条件分支。
2. 返回 `void`.
3. 调用 `line.SetPosition(...)`.
4. 调用 `line.SetPosition(...)`.
5. 调用 `line.SetPosition(...)`.
6. 调用 `line.SetPosition(...)`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

## MakeTriangle

- 签名:

```csharp
static Polygon MakeTriangle(FP radius)
```

- 源码位置: [Tests/PlayMode/RandomCollision1000VisualTest.cs:2515](../Tests/PlayMode/RandomCollision1000VisualTest.cs)
- 返回值: `[Polygon](Polygon.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `radius` | [FP](FP.md) | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `FP halfWidth`.
2. 更新 `Hull hull`.
3. 更新 `hull.Count`.
4. 更新 `hull.Points[0]`.
5. 更新 `hull.Points[1]`.
6. 更新 `hull.Points[2]`.
7. 返回 `ConvexHullBuilder.MakePolygon(in hull, FP.Zero)`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[ConvexHullBuilder](ConvexHullBuilder.md), [FP](FP.md), [FVector2](FVector2.md), [Hull](Hull.md), [Polygon](Polygon.md)

## ToPolygonGeo

- 签名:

```csharp
static PolygonGeo_0 ToPolygonGeo(in Polygon polygon)
```

- 源码位置: [Tests/PlayMode/RandomCollision1000VisualTest.cs:2526](../Tests/PlayMode/RandomCollision1000VisualTest.cs)
- 返回值: `[PolygonGeo_0](PolygonGeo_0.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `polygon` | in [Polygon](Polygon.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |

### 伪代码

1. 更新 `PolygonGeo_0 geo`.
2. 更新 `byte* verticesBytes`.
3. 更新 `byte* normalsBytes`.
4. 更新 `FVector2* vertices`.
5. 更新 `FVector2* normals`.
6. 循环处理 `for (int i = 0; i < polygon.Count; i++)`.
7. 更新 `vertices[i]`.
8. 更新 `normals[i]`.
9. 更新 `geo.CentroidX`.
10. 更新 `geo.CentroidY`.
11. 更新 `geo.Radius`.
12. 更新 `geo.Count`.
13. 更新 `geo.Pad`.
14. 返回 `geo`.

### 代码注解

- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[FVector2](FVector2.md), [Polygon](Polygon.md), [PolygonGeo_0](PolygonGeo_0.md)

## ToPolygonGeoSlot1

- 签名:

```csharp
static PolygonGeo_1 ToPolygonGeoSlot1(in Polygon polygon)
```

- 源码位置: [Tests/PlayMode/RandomCollision1000VisualTest.cs:2547](../Tests/PlayMode/RandomCollision1000VisualTest.cs)
- 返回值: `[PolygonGeo_1](PolygonGeo_1.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `polygon` | in [Polygon](Polygon.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |

### 伪代码

1. 更新 `PolygonGeo_1 geo`.
2. 更新 `byte* verticesBytes`.
3. 更新 `byte* normalsBytes`.
4. 更新 `FVector2* vertices`.
5. 更新 `FVector2* normals`.
6. 循环处理 `for (int i = 0; i < polygon.Count; i++)`.
7. 更新 `vertices[i]`.
8. 更新 `normals[i]`.
9. 更新 `geo.CentroidX`.
10. 更新 `geo.CentroidY`.
11. 更新 `geo.Radius`.
12. 更新 `geo.Count`.
13. 更新 `geo.Pad`.
14. 返回 `geo`.

### 代码注解

- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[FVector2](FVector2.md), [Polygon](Polygon.md), [PolygonGeo_1](PolygonGeo_1.md)

## GetPolygonAabb

- 签名:

```csharp
static void GetPolygonAabb(in Polygon polygon, out FP minX, out FP minY, out FP maxX, out FP maxY)
```

- 源码位置: [Tests/PlayMode/RandomCollision1000VisualTest.cs:2568](../Tests/PlayMode/RandomCollision1000VisualTest.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `polygon` | in [Polygon](Polygon.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `minX` | out [FP](FP.md) | `out` 参数，方法会在返回前写入结果。 |
| `minY` | out [FP](FP.md) | `out` 参数，方法会在返回前写入结果。 |
| `maxX` | out [FP](FP.md) | `out` 参数，方法会在返回前写入结果。 |
| `maxY` | out [FP](FP.md) | `out` 参数，方法会在返回前写入结果。 |

### 伪代码

1. 更新 `minX`.
2. 更新 `minY`.
3. 更新 `maxX`.
4. 更新 `maxY`.
5. 循环处理 `for (int i = 1; i < polygon.Count; i++)`.
6. 更新 `FVector2 p`.
7. 如果满足 `p.X < minX`，进入条件分支。
8. 如果满足 `p.Y < minY`，进入条件分支。
9. 如果满足 `p.X > maxX`，进入条件分支。
10. 如果满足 `p.Y > maxY`，进入条件分支。
11. 更新 `minX -`.
12. 更新 `minY -`.
13. 更新 `maxX +`.
14. 更新 `maxY +`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[FP](FP.md), [FVector2](FVector2.md), [Polygon](Polygon.md)

## InverseOrZero

- 签名:

```csharp
static FP InverseOrZero(FP value)
```

- 源码位置: [Tests/PlayMode/RandomCollision1000VisualTest.cs:2590](../Tests/PlayMode/RandomCollision1000VisualTest.cs)
- 返回值: `[FP](FP.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `value` | [FP](FP.md) | 调用方传入的业务参数。 |

### 伪代码

1. 返回 `value > FP.Zero ? FP.One / value : FP.Zero`.

### 代码注解

- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[FP](FP.md)

## MaxAbs

- 签名:

```csharp
static FP MaxAbs(FP a, FP b)
```

- 源码位置: [Tests/PlayMode/RandomCollision1000VisualTest.cs:2595](../Tests/PlayMode/RandomCollision1000VisualTest.cs)
- 返回值: `[FP](FP.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `a` | [FP](FP.md) | 调用方传入的业务参数。 |
| `b` | [FP](FP.md) | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `FP absA`.
2. 更新 `FP absB`.
3. 返回 `absA > absB ? absA : absB`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[FP](FP.md)

## Abs

- 签名:

```csharp
static FP Abs(FP value)
```

- 源码位置: [Tests/PlayMode/RandomCollision1000VisualTest.cs:2602](../Tests/PlayMode/RandomCollision1000VisualTest.cs)
- 返回值: `[FP](FP.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `value` | [FP](FP.md) | 调用方传入的业务参数。 |

### 伪代码

1. 返回 `value < FP.Zero ? -value : value`.

### 代码注解

- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[FP](FP.md)

## NextRange

- 签名:

```csharp
static float NextRange(System.Random random, float min, float max)
```

- 源码位置: [Tests/PlayMode/RandomCollision1000VisualTest.cs:2607](../Tests/PlayMode/RandomCollision1000VisualTest.cs)
- 返回值: `float`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `random` | System.Random | 调用方传入的业务参数。 |
| `min` | float | 数量、容量或边界参数。 |
| `max` | float | 数量、容量或边界参数。 |

### 伪代码

1. 返回 `min + (float)random.NextDouble() * (max - min)`.

### 代码注解

- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。
