# EventBuffers

## 开头综述

- 类型: `struct`
- 命名空间: `CustomECS.Physics`
- 说明: 物理事件缓冲区容器。每帧 ClearAll → 收集 → 用户消费。 内部使用 NativeList (Allocator.Persistent), 按需 2x 增长, 不回缩。 Contact/Sensor: 单线程 IJob 写入 ([EventCollectorJob](EventCollectorJob.md))。 BodyMove: ParallelWriter 写入 ([BodyMoveCollectorJob](BodyMoveCollectorJob.md), IJobParallelFor)。
- 源码位置:
  - [Events/EventBuffers.cs:25](../Events/EventBuffers.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `ContactBeginEvents` | NativeList<[ContactBeginTouchEvent](ContactBeginTouchEvent.md)> | 集合或缓冲容器，用于保存运行期数据。 |
| `ContactEndEvents` | NativeList<[ContactEndTouchEvent](ContactEndTouchEvent.md)> | 本帧新开始的接触事件 (非 Sensor) |
| `ContactHitEvents` | NativeList<[ContactHitEvent](ContactHitEvent.md)> | 本帧结束的接触事件 (非 Sensor) |
| `SensorBeginEvents` | NativeList<[SensorBeginTouchEvent](SensorBeginTouchEvent.md)> | 本帧碰撞冲击事件 (冲量 > HitEventThreshold) |
| `SensorEndEvents` | NativeList<[SensorEndTouchEvent](SensorEndTouchEvent.md)> | Sensor 与 Visitor 开始重叠事件 |
| `BodyMoveEvents` | NativeList<[BodyMoveEvent](BodyMoveEvent.md)> | Sensor 与 Visitor 结束重叠事件 |

### 方法参数总览

| 方法 | 参数 | 类型 | 注解 |
|---|---|---|---|
| [Create](#create) | `contactCapacity` | int | 数量、容量或边界参数。 |
| [Create](#create) | `sensorCapacity` | int | 数量、容量或边界参数。 |
| [Create](#create) | `bodyCapacity` | int | 数量、容量或边界参数。 |
| [Create](#create) | `initialCapacityPerType` | int | 数量、容量或边界参数。 |
| [ClearAll](#clearall) | 无 | 无 | 无 |
| [EnsureBodyMoveCapacity](#ensurebodymovecapacity) | `awakeBodyCount` | int | 数量、容量或边界参数。 |
| [Dispose](#dispose) | 无 | 无 | 无 |

### 内部引用

[BodyMoveCollectorJob](BodyMoveCollectorJob.md), [BodyMoveEvent](BodyMoveEvent.md), [ContactBeginTouchEvent](ContactBeginTouchEvent.md), [ContactEndTouchEvent](ContactEndTouchEvent.md), [ContactHitEvent](ContactHitEvent.md), [EventCollectorJob](EventCollectorJob.md), [SensorBeginTouchEvent](SensorBeginTouchEvent.md), [SensorEndTouchEvent](SensorEndTouchEvent.md)

## Create

所有 awake body 的 transform 更新事件

- 签名:

```csharp
public static EventBuffers Create(int contactCapacity, int sensorCapacity, int bodyCapacity)
```

- 源码位置: [Events/EventBuffers.cs:55](../Events/EventBuffers.cs)
- 返回值: `[EventBuffers](EventBuffers.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `contactCapacity` | int | 数量、容量或边界参数。 |
| `sensorCapacity` | int | 数量、容量或边界参数。 |
| `bodyCapacity` | int | 数量、容量或边界参数。 |

### 伪代码

1. 返回 `new EventBuffers`.
2. 更新 `ContactBeginEvents`.
3. 更新 `ContactEndEvents`.
4. 更新 `ContactHitEvents`.
5. 更新 `SensorBeginEvents`.
6. 更新 `SensorEndEvents`.
7. 更新 `BodyMoveEvents`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[BodyMoveEvent](BodyMoveEvent.md), [ContactBeginTouchEvent](ContactBeginTouchEvent.md), [ContactEndTouchEvent](ContactEndTouchEvent.md), [ContactHitEvent](ContactHitEvent.md), [SensorBeginTouchEvent](SensorBeginTouchEvent.md), [SensorEndTouchEvent](SensorEndTouchEvent.md)

## Create

- 签名:

```csharp
public static EventBuffers Create(int initialCapacityPerType)
```

- 源码位置: [Events/EventBuffers.cs:76](../Events/EventBuffers.cs)
- 返回值: `[EventBuffers](EventBuffers.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `initialCapacityPerType` | int | 数量、容量或边界参数。 |

### 伪代码

1. 返回 `Create(initialCapacityPerType, initialCapacityPerType / 4, initialCapacityPerType * 2)`.

### 代码注解

- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

## ClearAll

- 签名:

```csharp
public void ClearAll()
```

- 源码位置: [Events/EventBuffers.cs:87](../Events/EventBuffers.cs)
- 返回值: 无返回值

### 入参

无

### 伪代码

1. 调用 `ContactBeginEvents.Clear(...)`.
2. 调用 `ContactEndEvents.Clear(...)`.
3. 调用 `ContactHitEvents.Clear(...)`.
4. 调用 `SensorBeginEvents.Clear(...)`.
5. 调用 `SensorEndEvents.Clear(...)`.
6. 调用 `BodyMoveEvents.Clear(...)`.

### 代码注解

- 该语句依赖其他方法或子系统完成实际工作。

## EnsureBodyMoveCapacity

- 签名:

```csharp
public void EnsureBodyMoveCapacity(int awakeBodyCount)
```

- 源码位置: [Events/EventBuffers.cs:101](../Events/EventBuffers.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `awakeBodyCount` | int | 数量、容量或边界参数。 |

### 伪代码

1. 如果满足 `BodyMoveEvents.Capacity < awakeBodyCount`，进入条件分支。
2. 调用 `BodyMoveEvents.SetCapacity(...)`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句依赖其他方法或子系统完成实际工作。

## Dispose

- 签名:

```csharp
public void Dispose()
```

- 源码位置: [Events/EventBuffers.cs:112](../Events/EventBuffers.cs)
- 返回值: 无返回值

### 入参

无

### 伪代码

1. 如果满足 `ContactBeginEvents.IsCreated) ContactBeginEvents.Dispose(`，进入条件分支。
2. 如果满足 `ContactEndEvents.IsCreated) ContactEndEvents.Dispose(`，进入条件分支。
3. 如果满足 `ContactHitEvents.IsCreated) ContactHitEvents.Dispose(`，进入条件分支。
4. 如果满足 `SensorBeginEvents.IsCreated) SensorBeginEvents.Dispose(`，进入条件分支。
5. 如果满足 `SensorEndEvents.IsCreated) SensorEndEvents.Dispose(`，进入条件分支。
6. 如果满足 `BodyMoveEvents.IsCreated) BodyMoveEvents.Dispose(`，进入条件分支。

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句依赖其他方法或子系统完成实际工作。
