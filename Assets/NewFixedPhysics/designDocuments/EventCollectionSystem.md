# EventCollectionSystem

## 开头综述

- 类型: `class`
- 命名空间: `CustomECS.Physics`
- 说明: 管线步骤 #13: 事件收集。ClearAll → [EventCollectorJob](EventCollectorJob.md)。 在 SleepSystem (#12) 后执行, 确保 [ContactStore](ContactStore.md) 的 Touching/Hit 状态已最终确定。 执行后 [EventBuffers](EventBuffers.md) 中包含当前帧所有 Contact/Sensor 事件, 用户可消费。
- 源码位置:
  - [Systems/EventCollectionSystem.cs:35](../Systems/EventCollectionSystem.cs)

### 字段与属性概览

未检测到显式字段或属性。

### 方法参数总览

| 方法 | 参数 | 类型 | 注解 |
|---|---|---|---|
| [Schedule](#schedule) | `world` | [PhysicsWorld](PhysicsWorld.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [Schedule](#schedule) | `dependency` | JobHandle | 调用方传入的业务参数。 |
| [CollectContactEventsInternal](#collectcontacteventsinternal) | `flags` | int* | 调用方传入的业务参数。 |
| [CollectContactEventsInternal](#collectcontacteventsinternal) | `packedShapeIds` | int* | 调用方传入的业务参数。 |
| [CollectContactEventsInternal](#collectcontacteventsinternal) | `manifolds` | byte* | 调用方传入的业务参数。 |
| [CollectContactEventsInternal](#collectcontacteventsinternal) | `contactCapacity` | int | 数量、容量或边界参数。 |
| [CollectContactEventsInternal](#collectcontacteventsinternal) | `hitThresholdRaw` | long | 调用方传入的业务参数。 |
| [CollectContactEventsInternal](#collectcontacteventsinternal) | `worldIndex` | byte | 句柄或标识，用于定位存储记录。 |
| [CollectContactEventsInternal](#collectcontacteventsinternal) | `entityStore` | EntityStore* | ECS 实体或实体索引，用于定位组件数据。 |
| [CollectContactEventsInternal](#collectcontacteventsinternal) | `archetypes` | Archetype* | 调用方传入的业务参数。 |
| [CollectContactEventsInternal](#collectcontacteventsinternal) | `events` | [EventBuffers](EventBuffers.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [ResolveShapeHandle](#resolveshapehandle) | `packedShapeId` | int | 句柄或标识，用于定位存储记录。 |
| [ResolveShapeHandle](#resolveshapehandle) | `worldIndex` | byte | 句柄或标识，用于定位存储记录。 |
| [ResolveShapeHandle](#resolveshapehandle) | `entityStore` | EntityStore* | ECS 实体或实体索引，用于定位组件数据。 |
| [ResolveShapeHandle](#resolveshapehandle) | `archetypes` | Archetype* | 调用方传入的业务参数。 |
| [CollectHitEvent](#collecthitevent) | `packedShapeIds` | int* | 调用方传入的业务参数。 |
| [CollectHitEvent](#collecthitevent) | `manifolds` | byte* | 调用方传入的业务参数。 |
| [CollectHitEvent](#collecthitevent) | `contactIdx` | int | 句柄或标识，用于定位存储记录。 |
| [CollectHitEvent](#collecthitevent) | `hitThresholdRaw` | long | 调用方传入的业务参数。 |
| [CollectHitEvent](#collecthitevent) | `worldIndex` | byte | 句柄或标识，用于定位存储记录。 |
| [CollectHitEvent](#collecthitevent) | `entityStore` | EntityStore* | ECS 实体或实体索引，用于定位组件数据。 |
| [CollectHitEvent](#collecthitevent) | `archetypes` | Archetype* | 调用方传入的业务参数。 |
| [CollectHitEvent](#collecthitevent) | `events` | [EventBuffers](EventBuffers.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [MakeContactBeginEvent](#makecontactbeginevent) | `packedShapeIds` | int* | 调用方传入的业务参数。 |
| [MakeContactBeginEvent](#makecontactbeginevent) | `contactIdx` | int | 句柄或标识，用于定位存储记录。 |
| [MakeContactBeginEvent](#makecontactbeginevent) | `worldIndex` | byte | 句柄或标识，用于定位存储记录。 |
| [MakeContactBeginEvent](#makecontactbeginevent) | `entityStore` | EntityStore* | ECS 实体或实体索引，用于定位组件数据。 |
| [MakeContactBeginEvent](#makecontactbeginevent) | `archetypes` | Archetype* | 调用方传入的业务参数。 |
| [MakeContactEndEvent](#makecontactendevent) | `packedShapeIds` | int* | 调用方传入的业务参数。 |
| [MakeContactEndEvent](#makecontactendevent) | `contactIdx` | int | 句柄或标识，用于定位存储记录。 |
| [MakeContactEndEvent](#makecontactendevent) | `worldIndex` | byte | 句柄或标识，用于定位存储记录。 |
| [MakeContactEndEvent](#makecontactendevent) | `entityStore` | EntityStore* | ECS 实体或实体索引，用于定位组件数据。 |
| [MakeContactEndEvent](#makecontactendevent) | `archetypes` | Archetype* | 调用方传入的业务参数。 |
| [CollectSensorEventsInternal](#collectsensoreventsinternal) | `sensorStore` | [SensorStore](SensorStore.md)* | 调用方传入的业务参数。 |
| [CollectSensorEventsInternal](#collectsensoreventsinternal) | `worldIndex` | byte | 句柄或标识，用于定位存储记录。 |
| [CollectSensorEventsInternal](#collectsensoreventsinternal) | `entityStore` | EntityStore* | ECS 实体或实体索引，用于定位组件数据。 |
| [CollectSensorEventsInternal](#collectsensoreventsinternal) | `archetypes` | Archetype* | 调用方传入的业务参数。 |
| [CollectSensorEventsInternal](#collectsensoreventsinternal) | `events` | [EventBuffers](EventBuffers.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [DetectSensorEvents](#detectsensorevents) | `prev` | [SensorOverlapList](SensorOverlapList.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [DetectSensorEvents](#detectsensorevents) | `curr` | [SensorOverlapList](SensorOverlapList.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [DetectSensorEvents](#detectsensorevents) | `sensorHandle` | [ShapeHandle](ShapeHandle.md) | 句柄或标识，用于定位存储记录。 |
| [DetectSensorEvents](#detectsensorevents) | `worldIndex` | byte | 句柄或标识，用于定位存储记录。 |
| [DetectSensorEvents](#detectsensorevents) | `entityStore` | EntityStore* | ECS 实体或实体索引，用于定位组件数据。 |
| [DetectSensorEvents](#detectsensorevents) | `archetypes` | Archetype* | 调用方传入的业务参数。 |
| [DetectSensorEvents](#detectsensorevents) | `events` | [EventBuffers](EventBuffers.md) | `ref` 参数，方法会直接读写调用方传入的值。 |

### 内部引用

[ContactBeginTouchEvent](ContactBeginTouchEvent.md), [ContactEndTouchEvent](ContactEndTouchEvent.md), [ContactStore](ContactStore.md), [EventBuffers](EventBuffers.md), [EventCollectorJob](EventCollectorJob.md), [PhysicsWorld](PhysicsWorld.md), [SensorOverlapList](SensorOverlapList.md), [SensorStore](SensorStore.md), [ShapeHandle](ShapeHandle.md)

## Schedule

- 签名:

```csharp
public static JobHandle Schedule(ref PhysicsWorld world, JobHandle dependency)
```

- 源码位置: [Systems/EventCollectionSystem.cs:36](../Systems/EventCollectionSystem.cs)
- 返回值: `JobHandle`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `world` | ref [PhysicsWorld](PhysicsWorld.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| `dependency` | JobHandle | 调用方传入的业务参数。 |

### 伪代码

1. 调用 `world.Events.ClearAll(...)`.
2. 更新 `int contactCount`.
3. 更新 `bool hasContacts`.
4. 更新 `var job`.
5. 更新 `ContactFlags`.
6. 调用 `world.ContactStore.Block.GetArrayRaw(...)`.
7. 更新 `ContactPackedShapeIds`.
8. 调用 `world.ContactStore.Block.GetArrayRaw(...)`.
9. 更新 `ContactManifolds`.
10. 调用 `world.ContactStore.Block.GetArrayRaw(...)`.
11. 更新 `ContactCapacity`.
12. 更新 `HitThresholdRaw`.
13. 更新 `WorldIndex`.
14. 更新 `EntityStore`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[ContactFields](ContactFields.md), [ContactStore](ContactStore.md), [EventBuffers](EventBuffers.md), [EventCollectorJob](EventCollectorJob.md), [PhysicsWorld](PhysicsWorld.md), [SensorStore](SensorStore.md)

## CollectContactEventsInternal

- 签名:

```csharp
internal static void CollectContactEventsInternal( int* flags, int* packedShapeIds, byte* manifolds, int contactCapacity, long hitThresholdRaw, byte worldIndex, EntityStore* entityStore, Archetype* archetypes, ref EventBuffers events)
```

- 源码位置: [Systems/EventCollectionSystem.cs:74](../Systems/EventCollectionSystem.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `flags` | int* | 调用方传入的业务参数。 |
| `packedShapeIds` | int* | 调用方传入的业务参数。 |
| `manifolds` | byte* | 调用方传入的业务参数。 |
| `contactCapacity` | int | 数量、容量或边界参数。 |
| `hitThresholdRaw` | long | 调用方传入的业务参数。 |
| `worldIndex` | byte | 句柄或标识，用于定位存储记录。 |
| `entityStore` | EntityStore* | ECS 实体或实体索引，用于定位组件数据。 |
| `archetypes` | Archetype* | 调用方传入的业务参数。 |
| `events` | ref [EventBuffers](EventBuffers.md) | `ref` 参数，方法会直接读写调用方传入的值。 |

### 伪代码

1. 更新 `const int startedTouching`.
2. 更新 `const int stoppedTouching`.
3. 更新 `const int enableHitEvent`.
4. 更新 `const int enableContactEvent`.
5. 更新 `const int touching`.
6. 更新 `const int frameAlive`.
7. 更新 `const int clearMask`.
8. 循环处理 `for (int i = 0; i < contactCapacity; i++)`.
9. 更新 `int f`.
10. 如果满足 `(f & (frameAlive | stoppedTouching)) == 0`，进入条件分支。
11. 执行 `continue;`.
12. 更新 `bool hasContactEvent`.
13. 如果满足 `(f & startedTouching) != 0 && hasContactEvent`，进入条件分支。
14. 调用 `events.ContactBeginEvents.Add(...)`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[ContactBeginTouchEvent](ContactBeginTouchEvent.md), [ContactEndTouchEvent](ContactEndTouchEvent.md), [ContactFlag](ContactFlag.md), [ContactHitEvent](ContactHitEvent.md), [EventBuffers](EventBuffers.md), [Sweep](Sweep.md)

## ResolveShapeHandle

- 签名:

```csharp
internal static ShapeHandle ResolveShapeHandle( int packedShapeId, byte worldIndex, EntityStore* entityStore, Archetype* archetypes)
```

- 源码位置: [Systems/EventCollectionSystem.cs:144](../Systems/EventCollectionSystem.cs)
- 返回值: `[ShapeHandle](ShapeHandle.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `packedShapeId` | int | 句柄或标识，用于定位存储记录。 |
| `worldIndex` | byte | 句柄或标识，用于定位存储记录。 |
| `entityStore` | EntityStore* | ECS 实体或实体索引，用于定位组件数据。 |
| `archetypes` | Archetype* | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `int entityIndex`.
2. 更新 `int slotIndex`.
3. 更新 `EntityInfo* info`.
4. 如果满足 `info->ArchetypeIndex < 0`，进入条件分支。
5. 返回 `new ShapeHandle(packedShapeId, worldIndex, 0)`.
6. 更新 `Archetype* arch`.
7. 更新 `ArchetypeChunk chunk`.
8. 更新 `byte* companion`.
9. 如果满足 `companion == null`，进入条件分支。
10. 返回 `new ShapeHandle(packedShapeId, worldIndex, 0)`.
11. 更新 `int coldOffset`.
12. 更新 `ShapeCold* coldArr`.
13. 更新 `ushort revision`.
14. 返回 `new ShapeHandle(packedShapeId, worldIndex, revision)`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[ShapeCold](ShapeCold.md), [ShapeHandle](ShapeHandle.md)

## CollectHitEvent

- 签名:

```csharp
private static void CollectHitEvent( int* packedShapeIds, byte* manifolds, int contactIdx, long hitThresholdRaw, byte worldIndex, EntityStore* entityStore, Archetype* archetypes, ref EventBuffers events)
```

- 源码位置: [Systems/EventCollectionSystem.cs:180](../Systems/EventCollectionSystem.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `packedShapeIds` | int* | 调用方传入的业务参数。 |
| `manifolds` | byte* | 调用方传入的业务参数。 |
| `contactIdx` | int | 句柄或标识，用于定位存储记录。 |
| `hitThresholdRaw` | long | 调用方传入的业务参数。 |
| `worldIndex` | byte | 句柄或标识，用于定位存储记录。 |
| `entityStore` | EntityStore* | ECS 实体或实体索引，用于定位组件数据。 |
| `archetypes` | Archetype* | 调用方传入的业务参数。 |
| `events` | ref [EventBuffers](EventBuffers.md) | `ref` 参数，方法会直接读写调用方传入的值。 |

### 伪代码

1. 更新 `ref Manifold m`.
2. 如果满足 `m.PointCount <= 0`，进入条件分支。
3. 返回 `void`.
4. 更新 `long maxImpulse`.
5. 如果满足 `m.PointCount > 1 && m.Point2.MaxNormalImpulse.RawValue > maxImpulse`，进入条件分支。
6. 更新 `maxImpulse`.
7. 如果满足 `maxImpulse > hitThresholdRaw`，进入条件分支。
8. 更新 `int packedA`.
9. 更新 `int packedB`.
10. 调用 `events.ContactHitEvents.Add(...)`.
11. 更新 `ShapeA`.
12. 更新 `ShapeB`.
13. 更新 `Point`.
14. 更新 `Normal`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[ContactFields](ContactFields.md), [ContactHitEvent](ContactHitEvent.md), [EventBuffers](EventBuffers.md), [FP](FP.md), [Manifold](Manifold.md)

## MakeContactBeginEvent

- 签名:

```csharp
private static ContactBeginTouchEvent MakeContactBeginEvent( int* packedShapeIds, int contactIdx, byte worldIndex, EntityStore* entityStore, Archetype* archetypes)
```

- 源码位置: [Systems/EventCollectionSystem.cs:217](../Systems/EventCollectionSystem.cs)
- 返回值: `[ContactBeginTouchEvent](ContactBeginTouchEvent.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `packedShapeIds` | int* | 调用方传入的业务参数。 |
| `contactIdx` | int | 句柄或标识，用于定位存储记录。 |
| `worldIndex` | byte | 句柄或标识，用于定位存储记录。 |
| `entityStore` | EntityStore* | ECS 实体或实体索引，用于定位组件数据。 |
| `archetypes` | Archetype* | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `int packedA`.
2. 更新 `int packedB`.
3. 返回 `new ContactBeginTouchEvent`.
4. 更新 `ShapeA`.
5. 更新 `ShapeB`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[ContactBeginTouchEvent](ContactBeginTouchEvent.md)

## MakeContactEndEvent

- 签名:

```csharp
private static ContactEndTouchEvent MakeContactEndEvent( int* packedShapeIds, int contactIdx, byte worldIndex, EntityStore* entityStore, Archetype* archetypes)
```

- 源码位置: [Systems/EventCollectionSystem.cs:235](../Systems/EventCollectionSystem.cs)
- 返回值: `[ContactEndTouchEvent](ContactEndTouchEvent.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `packedShapeIds` | int* | 调用方传入的业务参数。 |
| `contactIdx` | int | 句柄或标识，用于定位存储记录。 |
| `worldIndex` | byte | 句柄或标识，用于定位存储记录。 |
| `entityStore` | EntityStore* | ECS 实体或实体索引，用于定位组件数据。 |
| `archetypes` | Archetype* | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `int packedA`.
2. 更新 `int packedB`.
3. 返回 `new ContactEndTouchEvent`.
4. 更新 `ShapeA`.
5. 更新 `ShapeB`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[ContactEndTouchEvent](ContactEndTouchEvent.md)

## CollectSensorEventsInternal

- 签名:

```csharp
internal static void CollectSensorEventsInternal( SensorStore* sensorStore, byte worldIndex, EntityStore* entityStore, Archetype* archetypes, ref EventBuffers events)
```

- 源码位置: [Systems/EventCollectionSystem.cs:253](../Systems/EventCollectionSystem.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `sensorStore` | [SensorStore](SensorStore.md)* | 调用方传入的业务参数。 |
| `worldIndex` | byte | 句柄或标识，用于定位存储记录。 |
| `entityStore` | EntityStore* | ECS 实体或实体索引，用于定位组件数据。 |
| `archetypes` | Archetype* | 调用方传入的业务参数。 |
| `events` | ref [EventBuffers](EventBuffers.md) | `ref` 参数，方法会直接读写调用方传入的值。 |

### 伪代码

1. 更新 `int capacity`.
2. 更新 `int* hasChanges`.
3. 更新 `int* shapeIndices`.
4. 更新 `int* shapeGens`.
5. 更新 `int* sensorFlags`.
6. 循环处理 `for (int i = 0; i < capacity; i++)`.
7. 更新 `int f`.
8. 如果满足 `(f & SensorFields.FlagAlive) == 0`，进入条件分支。
9. 如果满足 `(f & SensorFields.FlagEnableEvents) == 0`，进入条件分支。
10. 如果满足 `hasChanges[i] == 0`，进入条件分支。
11. 更新 `int sensorPackedId`.
12. 更新 `ShapeHandle sensorHandle`.
13. 执行 `sensorPackedId, worldIndex, entityStore, archetypes);`.
14. 调用 `DetectSensorEvents(...)`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[EventBuffers](EventBuffers.md), [SensorFields](SensorFields.md), [SensorStore](SensorStore.md), [ShapeHandle](ShapeHandle.md)

## DetectSensorEvents

- 签名:

```csharp
private static void DetectSensorEvents( ref SensorOverlapList prev, ref SensorOverlapList curr, ShapeHandle sensorHandle, byte worldIndex, EntityStore* entityStore, Archetype* archetypes, ref EventBuffers events)
```

- 源码位置: [Systems/EventCollectionSystem.cs:304](../Systems/EventCollectionSystem.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `prev` | ref [SensorOverlapList](SensorOverlapList.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| `curr` | ref [SensorOverlapList](SensorOverlapList.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| `sensorHandle` | [ShapeHandle](ShapeHandle.md) | 句柄或标识，用于定位存储记录。 |
| `worldIndex` | byte | 句柄或标识，用于定位存储记录。 |
| `entityStore` | EntityStore* | ECS 实体或实体索引，用于定位组件数据。 |
| `archetypes` | Archetype* | 调用方传入的业务参数。 |
| `events` | ref [EventBuffers](EventBuffers.md) | `ref` 参数，方法会直接读写调用方传入的值。 |

### 伪代码

1. 更新 `int i1`.
2. 更新 `int count1`.
3. 循环处理 `while (i1 < count1 && i2 < count2)`.
4. 更新 `var r1`.
5. 更新 `var r2`.
6. 如果满足 `r1.ShapeIndex == r2.ShapeIndex`，进入条件分支。
7. 如果满足 `r1.Generation < r2.Generation`，进入条件分支。
8. 调用 `events.SensorEndEvents.Add(...)`.
9. 更新 `SensorShapeId`.
10. 更新 `VisitorShapeId`.
11. 执行 `});`.
12. 执行 `i1++;`.
13. 调用 `if(...)`.
14. 调用 `events.SensorBeginEvents.Add(...)`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[EventBuffers](EventBuffers.md), [SensorBeginTouchEvent](SensorBeginTouchEvent.md), [SensorEndTouchEvent](SensorEndTouchEvent.md), [SensorOverlapList](SensorOverlapList.md), [ShapeHandle](ShapeHandle.md)
