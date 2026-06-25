# SleepWake

## 开头综述

- 类型: `class`
- 命名空间: `CustomECS.Physics`
- 说明: Flag-based 休眠/唤醒静态工具类。所有方法均为 Burst 兼容静态函数。 核心设计: SleepMask (Payload 区, word 索引) 是休眠状态的唯一来源。 不使用 Box2D v3 的 SolverSet 数据迁移; Body 始终在原 Chunk, 只翻 bit flag。 Contact/Joint 通过 SetIndex 标记, 下帧 PrepareColoring 自动跳过 sleeping。
- 源码位置:
  - [Island/SleepWake.cs:38](../Island/SleepWake.cs)

### 字段与属性概览

未检测到显式字段或属性。

### 方法参数总览

| 方法 | 参数 | 类型 | 注解 |
|---|---|---|---|
| [ShouldIslandSleep](#shouldislandsleep) | `islandStore` | [IslandStore](IslandStore.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [ShouldIslandSleep](#shouldislandsleep) | `islandId` | int | 句柄或标识，用于定位存储记录。 |
| [ShouldIslandSleep](#shouldislandsleep) | `bodyCold` | SideStoreBlock* | 调用方传入的业务参数。 |
| [ShouldIslandSleep](#shouldislandsleep) | `entityStorePtr` | EntityStore* | ECS 实体或实体索引，用于定位组件数据。 |
| [ShouldIslandSleep](#shouldislandsleep) | `archetypesPtr` | Archetype* | 调用方传入的业务参数。 |
| [ShouldIslandSleep](#shouldislandsleep) | `motionBitIndex` | int | 句柄或标识，用于定位存储记录。 |
| [ShouldIslandSleep](#shouldislandsleep) | `dt` | long | 时间步长或帧间隔参数。 |
| [ShouldIslandSleep](#shouldislandsleep) | `sleepTimeThreshold` | long | 调用方传入的业务参数。 |
| [ComputeBodySpeedSq](#computebodyspeedsq) | `entityIndex` | int | ECS 实体或实体索引，用于定位组件数据。 |
| [ComputeBodySpeedSq](#computebodyspeedsq) | `entityStorePtr` | EntityStore* | ECS 实体或实体索引，用于定位组件数据。 |
| [ComputeBodySpeedSq](#computebodyspeedsq) | `archetypesPtr` | Archetype* | 调用方传入的业务参数。 |
| [ComputeBodySpeedSq](#computebodyspeedsq) | `motionBitIndex` | int | 句柄或标识，用于定位存储记录。 |
| [ResetIslandSleepTimers](#resetislandsleeptimers) | `islandStore` | [IslandStore](IslandStore.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [ResetIslandSleepTimers](#resetislandsleeptimers) | `islandId` | int | 句柄或标识，用于定位存储记录。 |
| [ResetIslandSleepTimers](#resetislandsleeptimers) | `bodyCold` | SideStoreBlock* | 调用方传入的业务参数。 |
| [PutIslandToSleep](#putislandtosleep) | `islandStore` | [IslandStore](IslandStore.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [PutIslandToSleep](#putislandtosleep) | `islandId` | int | 句柄或标识，用于定位存储记录。 |
| [PutIslandToSleep](#putislandtosleep) | `bodyCold` | SideStoreBlock* | 调用方传入的业务参数。 |
| [PutIslandToSleep](#putislandtosleep) | `contactStore` | [ContactStore](ContactStore.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [PutIslandToSleep](#putislandtosleep) | `jointGlobalBlock` | SideStoreBlock* | 调用方传入的业务参数。 |
| [PutIslandToSleep](#putislandtosleep) | `entityStorePtr` | EntityStore* | ECS 实体或实体索引，用于定位组件数据。 |
| [PutIslandToSleep](#putislandtosleep) | `archetypesPtr` | Archetype* | 调用方传入的业务参数。 |
| [PutIslandToSleep](#putislandtosleep) | `motionBitIndex` | int | 句柄或标识，用于定位存储记录。 |
| [WakeIsland](#wakeisland) | `islandStore` | [IslandStore](IslandStore.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [WakeIsland](#wakeisland) | `islandId` | int | 句柄或标识，用于定位存储记录。 |
| [WakeIsland](#wakeisland) | `bodyCold` | SideStoreBlock* | 调用方传入的业务参数。 |
| [WakeIsland](#wakeisland) | `contactStore` | [ContactStore](ContactStore.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [WakeIsland](#wakeisland) | `jointGlobalBlock` | SideStoreBlock* | 调用方传入的业务参数。 |
| [WakeIsland](#wakeisland) | `entityStorePtr` | EntityStore* | ECS 实体或实体索引，用于定位组件数据。 |
| [WakeIsland](#wakeisland) | `archetypesPtr` | Archetype* | 调用方传入的业务参数。 |
| [WakeBody](#wakebody) | `islandStore` | [IslandStore](IslandStore.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [WakeBody](#wakebody) | `bodyCold` | SideStoreBlock* | 调用方传入的业务参数。 |
| [WakeBody](#wakebody) | `contactStore` | [ContactStore](ContactStore.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [WakeBody](#wakebody) | `jointGlobalBlock` | SideStoreBlock* | 调用方传入的业务参数。 |
| [WakeBody](#wakebody) | `entityStorePtr` | EntityStore* | ECS 实体或实体索引，用于定位组件数据。 |
| [WakeBody](#wakebody) | `archetypesPtr` | Archetype* | 调用方传入的业务参数。 |
| [WakeBody](#wakebody) | `bodyEntityIndex` | int | ECS 实体或实体索引，用于定位组件数据。 |
| [SetBodySleepMask](#setbodysleepmask) | `entityIndex` | int | ECS 实体或实体索引，用于定位组件数据。 |
| [SetBodySleepMask](#setbodysleepmask) | `entityStorePtr` | EntityStore* | ECS 实体或实体索引，用于定位组件数据。 |
| [SetBodySleepMask](#setbodysleepmask) | `archetypesPtr` | Archetype* | 调用方传入的业务参数。 |
| [SetBodySleepMask](#setbodysleepmask) | `sleep` | bool | 调用方传入的业务参数。 |
| [ClearBodyVelocity](#clearbodyvelocity) | `entityIndex` | int | ECS 实体或实体索引，用于定位组件数据。 |
| [ClearBodyVelocity](#clearbodyvelocity) | `entityStorePtr` | EntityStore* | ECS 实体或实体索引，用于定位组件数据。 |
| [ClearBodyVelocity](#clearbodyvelocity) | `archetypesPtr` | Archetype* | 调用方传入的业务参数。 |
| [ClearBodyVelocity](#clearbodyvelocity) | `motionBitIndex` | int | 句柄或标识，用于定位存储记录。 |
| [SetContactSetIndex](#setcontactsetindex) | `contactStore` | [ContactStore](ContactStore.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [SetContactSetIndex](#setcontactsetindex) | `contactIdx` | int | 句柄或标识，用于定位存储记录。 |
| [SetContactSetIndex](#setcontactsetindex) | `setIndex` | int | 句柄或标识，用于定位存储记录。 |
| [GetContactSetIndex](#getcontactsetindex) | `contactStore` | [ContactStore](ContactStore.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [GetContactSetIndex](#getcontactsetindex) | `contactIdx` | int | 句柄或标识，用于定位存储记录。 |
| [SetJointSetIndex](#setjointsetindex) | `jointGlobalBlock` | SideStoreBlock* | 调用方传入的业务参数。 |
| [SetJointSetIndex](#setjointsetindex) | `jointIdx` | int | 句柄或标识，用于定位存储记录。 |
| [SetJointSetIndex](#setjointsetindex) | `setIndex` | int | 句柄或标识，用于定位存储记录。 |
| [GetJointSetIndex](#getjointsetindex) | `jointGlobalBlock` | SideStoreBlock* | 调用方传入的业务参数。 |
| [GetJointSetIndex](#getjointsetindex) | `jointIdx` | int | 句柄或标识，用于定位存储记录。 |
| [MulQ32](#mulq32) | `xl` | long | 调用方传入的业务参数。 |
| [MulQ32](#mulq32) | `yl` | long | 调用方传入的业务参数。 |
| [IsBodySleeping](#isbodysleeping) | `entityIndex` | int | ECS 实体或实体索引，用于定位组件数据。 |
| [IsBodySleeping](#isbodysleeping) | `entityStorePtr` | EntityStore* | ECS 实体或实体索引，用于定位组件数据。 |
| [IsBodySleeping](#isbodysleeping) | `archetypesPtr` | Archetype* | 调用方传入的业务参数。 |

### 内部引用

[ContactStore](ContactStore.md), [IslandStore](IslandStore.md)

## ShouldIslandSleep

- 签名:

```csharp
public static bool ShouldIslandSleep( ref IslandStore islandStore, int islandId, SideStoreBlock* bodyCold, EntityStore* entityStorePtr, Archetype* archetypesPtr, int motionBitIndex, long dt, long sleepTimeThreshold)
```

- 源码位置: [Island/SleepWake.cs:40](../Island/SleepWake.cs)
- 返回值: `bool`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `islandStore` | ref [IslandStore](IslandStore.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| `islandId` | int | 句柄或标识，用于定位存储记录。 |
| `bodyCold` | SideStoreBlock* | 调用方传入的业务参数。 |
| `entityStorePtr` | EntityStore* | ECS 实体或实体索引，用于定位组件数据。 |
| `archetypesPtr` | Archetype* | 调用方传入的业务参数。 |
| `motionBitIndex` | int | 句柄或标识，用于定位存储记录。 |
| `dt` | long | 时间步长或帧间隔参数。 |
| `sleepTimeThreshold` | long | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `ref Island island`.
2. 更新 `int* islandNexts`.
3. 更新 `long* sleepTimes`.
4. 更新 `long* sleepThresholds`.
5. 更新 `byte* coldFlags`.
6. 更新 `byte* coldBodyTypes`.
7. 更新 `bool allSlow`.
8. 更新 `long minSleepTime`.
9. 更新 `int bodyIdx`.
10. 循环处理 `while (bodyIdx != IslandConstants.NullIndex)`.
11. 更新 `byte bodyType`.
12. 如果满足 `bodyType == (byte)BodyType.Kinematic`，进入条件分支。
13. 更新 `long kinSpeedSq`.
14. 如果满足 `kinSpeedSq > 0`，进入条件分支。

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[BodyColdFields](BodyColdFields.md), [BodyColdFlags](BodyColdFlags.md), [BodyType](BodyType.md), [Island](Island.md), [IslandConstants](IslandConstants.md), [IslandStore](IslandStore.md)

## ComputeBodySpeedSq

- 签名:

```csharp
private static long ComputeBodySpeedSq( int entityIndex, EntityStore* entityStorePtr, Archetype* archetypesPtr, int motionBitIndex)
```

- 源码位置: [Island/SleepWake.cs:134](../Island/SleepWake.cs)
- 返回值: `long`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `entityIndex` | int | ECS 实体或实体索引，用于定位组件数据。 |
| `entityStorePtr` | EntityStore* | ECS 实体或实体索引，用于定位组件数据。 |
| `archetypesPtr` | Archetype* | 调用方传入的业务参数。 |
| `motionBitIndex` | int | 句柄或标识，用于定位存储记录。 |

### 伪代码

1. 更新 `EntityInfo* info`.
2. 更新 `Archetype* arch`.
3. 更新 `byte* chunkBuf`.
4. 更新 `int row`.
5. 更新 `int motionLocalIdx`.
6. 更新 `int motionFieldStart`.
7. 更新 `long* linVelXArr`.
8. 更新 `long* linVelYArr`.
9. 更新 `long* angVelArr`.
10. 更新 `long vx`.
11. 更新 `long vy`.
12. 更新 `long av`.
13. 返回 `MulQ32(vx, vx) + MulQ32(vy, vy) + MulQ32(av, av)`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

## ResetIslandSleepTimers

- 签名:

```csharp
public static void ResetIslandSleepTimers( ref IslandStore islandStore, int islandId, SideStoreBlock* bodyCold)
```

- 源码位置: [Island/SleepWake.cs:170](../Island/SleepWake.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `islandStore` | ref [IslandStore](IslandStore.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| `islandId` | int | 句柄或标识，用于定位存储记录。 |
| `bodyCold` | SideStoreBlock* | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `ref Island island`.
2. 更新 `int* islandNexts`.
3. 更新 `long* sleepTimes`.
4. 更新 `int bodyIdx`.
5. 循环处理 `while (bodyIdx != IslandConstants.NullIndex)`.
6. 更新 `sleepTimes[bodyIdx]`.
7. 更新 `bodyIdx`.

### 代码注解

- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[BodyColdFields](BodyColdFields.md), [Island](Island.md), [IslandConstants](IslandConstants.md), [IslandStore](IslandStore.md)

## PutIslandToSleep

- 签名:

```csharp
public static void PutIslandToSleep( ref IslandStore islandStore, int islandId, SideStoreBlock* bodyCold, ref ContactStore contactStore, SideStoreBlock* jointGlobalBlock, EntityStore* entityStorePtr, Archetype* archetypesPtr, int motionBitIndex)
```

- 源码位置: [Island/SleepWake.cs:195](../Island/SleepWake.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `islandStore` | ref [IslandStore](IslandStore.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| `islandId` | int | 句柄或标识，用于定位存储记录。 |
| `bodyCold` | SideStoreBlock* | 调用方传入的业务参数。 |
| `contactStore` | ref [ContactStore](ContactStore.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| `jointGlobalBlock` | SideStoreBlock* | 调用方传入的业务参数。 |
| `entityStorePtr` | EntityStore* | ECS 实体或实体索引，用于定位组件数据。 |
| `archetypesPtr` | Archetype* | 调用方传入的业务参数。 |
| `motionBitIndex` | int | 句柄或标识，用于定位存储记录。 |

### 伪代码

1. 更新 `ref Island island`.
2. 更新 `int* islandNexts`.
3. 更新 `int bodyIdx`.
4. 循环处理 `while (bodyIdx != IslandConstants.NullIndex)`.
5. 调用 `SetBodySleepMask(...)`.
6. 调用 `ClearBodyVelocity(...)`.
7. 更新 `bodyIdx`.
8. 更新 `int* contactIslandNexts`.
9. 更新 `byte* contactSetIndices`.
10. 更新 `int contactIdx`.
11. 循环处理 `while (contactIdx != IslandConstants.NullIndex)`.
12. 更新 `contactSetIndices[contactIdx]`.
13. 更新 `contactIdx`.
14. 如果满足 `jointGlobalBlock != null`，进入条件分支。

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[BodyColdFields](BodyColdFields.md), [ContactFields](ContactFields.md), [ContactStore](ContactStore.md), [Island](Island.md), [IslandConstants](IslandConstants.md), [IslandStore](IslandStore.md), [JointGlobalFields](JointGlobalFields.md)

## WakeIsland

- 签名:

```csharp
public static void WakeIsland( ref IslandStore islandStore, int islandId, SideStoreBlock* bodyCold, ref ContactStore contactStore, SideStoreBlock* jointGlobalBlock, EntityStore* entityStorePtr, Archetype* archetypesPtr)
```

- 源码位置: [Island/SleepWake.cs:265](../Island/SleepWake.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `islandStore` | ref [IslandStore](IslandStore.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| `islandId` | int | 句柄或标识，用于定位存储记录。 |
| `bodyCold` | SideStoreBlock* | 调用方传入的业务参数。 |
| `contactStore` | ref [ContactStore](ContactStore.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| `jointGlobalBlock` | SideStoreBlock* | 调用方传入的业务参数。 |
| `entityStorePtr` | EntityStore* | ECS 实体或实体索引，用于定位组件数据。 |
| `archetypesPtr` | Archetype* | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `ref Island island`.
2. 如果满足 `island.SetIndex == IslandConstants.AwakeSetIndex`，进入条件分支。
3. 更新 `int* islandNexts`.
4. 更新 `long* sleepTimes`.
5. 更新 `int bodyIdx`.
6. 循环处理 `while (bodyIdx != IslandConstants.NullIndex)`.
7. 调用 `SetBodySleepMask(...)`.
8. 更新 `sleepTimes[bodyIdx]`.
9. 更新 `bodyIdx`.
10. 更新 `int* contactIslandNexts`.
11. 更新 `byte* contactSetIndices`.
12. 更新 `int contactIdx`.
13. 循环处理 `while (contactIdx != IslandConstants.NullIndex)`.
14. 更新 `contactSetIndices[contactIdx]`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[BodyColdFields](BodyColdFields.md), [ContactFields](ContactFields.md), [ContactStore](ContactStore.md), [Island](Island.md), [IslandConstants](IslandConstants.md), [IslandStore](IslandStore.md), [JointGlobalFields](JointGlobalFields.md)

## WakeBody

- 签名:

```csharp
public static void WakeBody( ref IslandStore islandStore, SideStoreBlock* bodyCold, ref ContactStore contactStore, SideStoreBlock* jointGlobalBlock, EntityStore* entityStorePtr, Archetype* archetypesPtr, int bodyEntityIndex)
```

- 源码位置: [Island/SleepWake.cs:333](../Island/SleepWake.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `islandStore` | ref [IslandStore](IslandStore.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| `bodyCold` | SideStoreBlock* | 调用方传入的业务参数。 |
| `contactStore` | ref [ContactStore](ContactStore.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| `jointGlobalBlock` | SideStoreBlock* | 调用方传入的业务参数。 |
| `entityStorePtr` | EntityStore* | ECS 实体或实体索引，用于定位组件数据。 |
| `archetypesPtr` | Archetype* | 调用方传入的业务参数。 |
| `bodyEntityIndex` | int | ECS 实体或实体索引，用于定位组件数据。 |

### 伪代码

1. 更新 `byte* coldFlags`.
2. 如果满足 `(coldFlags[bodyEntityIndex] & (byte)BodyColdFlags.IsDisabled) != 0`，进入条件分支。
3. 更新 `int* islandIds`.
4. 更新 `int islandId`.
5. 如果满足 `islandId == IslandConstants.NullIndex`，进入条件分支。
6. 更新 `ref Island island`.
7. 如果满足 `island.SetIndex == IslandConstants.AwakeSetIndex`，进入条件分支。
8. 调用 `WakeIsland(...)`.
9. 执行 `jointGlobalBlock, entityStorePtr, archetypesPtr);`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[BodyColdFields](BodyColdFields.md), [BodyColdFlags](BodyColdFlags.md), [ContactStore](ContactStore.md), [Island](Island.md), [IslandConstants](IslandConstants.md), [IslandStore](IslandStore.md)

## SetBodySleepMask

- 签名:

```csharp
private static void SetBodySleepMask( int entityIndex, EntityStore* entityStorePtr, Archetype* archetypesPtr, bool sleep)
```

- 源码位置: [Island/SleepWake.cs:370](../Island/SleepWake.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `entityIndex` | int | ECS 实体或实体索引，用于定位组件数据。 |
| `entityStorePtr` | EntityStore* | ECS 实体或实体索引，用于定位组件数据。 |
| `archetypesPtr` | Archetype* | 调用方传入的业务参数。 |
| `sleep` | bool | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `EntityInfo* info`.
2. 更新 `Archetype* arch`.
3. 更新 `byte* chunkBuf`.
4. 更新 `int row`.
5. 更新 `int aliveMaskBytes`.
6. 更新 `ulong* sleepMask`.
7. 更新 `int word`.
8. 更新 `ulong bit`.
9. 如果满足 `sleep`，进入条件分支。
10. 更新 `sleepMask[word] |`.
11. 执行 `else`.
12. 更新 `sleepMask[word] &`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

## ClearBodyVelocity

- 签名:

```csharp
private static void ClearBodyVelocity( int entityIndex, EntityStore* entityStorePtr, Archetype* archetypesPtr, int motionBitIndex)
```

- 源码位置: [Island/SleepWake.cs:406](../Island/SleepWake.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `entityIndex` | int | ECS 实体或实体索引，用于定位组件数据。 |
| `entityStorePtr` | EntityStore* | ECS 实体或实体索引，用于定位组件数据。 |
| `archetypesPtr` | Archetype* | 调用方传入的业务参数。 |
| `motionBitIndex` | int | 句柄或标识，用于定位存储记录。 |

### 伪代码

1. 更新 `EntityInfo* info`.
2. 更新 `Archetype* arch`.
3. 更新 `byte* chunkBuf`.
4. 更新 `int row`.
5. 更新 `int motionLocalIdx`.
6. 更新 `int motionFieldStart`.
7. 更新 `long* linVelXArr`.
8. 更新 `long* linVelYArr`.
9. 更新 `long* angVelArr`.
10. 更新 `linVelXArr[row]`.
11. 更新 `linVelYArr[row]`.
12. 更新 `angVelArr[row]`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

## SetContactSetIndex

- 签名:

```csharp
public static void SetContactSetIndex(ref ContactStore contactStore, int contactIdx, int setIndex)
```

- 源码位置: [Island/SleepWake.cs:438](../Island/SleepWake.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `contactStore` | ref [ContactStore](ContactStore.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| `contactIdx` | int | 句柄或标识，用于定位存储记录。 |
| `setIndex` | int | 句柄或标识，用于定位存储记录。 |

### 伪代码

1. 更新 `byte* setIndices`.
2. 更新 `setIndices[contactIdx]`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[ContactFields](ContactFields.md), [ContactStore](ContactStore.md)

## GetContactSetIndex

- 签名:

```csharp
public static int GetContactSetIndex(ref ContactStore contactStore, int contactIdx)
```

- 源码位置: [Island/SleepWake.cs:459](../Island/SleepWake.cs)
- 返回值: `int`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `contactStore` | ref [ContactStore](ContactStore.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| `contactIdx` | int | 句柄或标识，用于定位存储记录。 |

### 伪代码

1. 更新 `byte* setIndices`.
2. 返回 `setIndices[contactIdx]`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[ContactFields](ContactFields.md), [ContactStore](ContactStore.md)

## SetJointSetIndex

- 签名:

```csharp
public static void SetJointSetIndex(SideStoreBlock* jointGlobalBlock, int jointIdx, int setIndex)
```

- 源码位置: [Island/SleepWake.cs:473](../Island/SleepWake.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `jointGlobalBlock` | SideStoreBlock* | 调用方传入的业务参数。 |
| `jointIdx` | int | 句柄或标识，用于定位存储记录。 |
| `setIndex` | int | 句柄或标识，用于定位存储记录。 |

### 伪代码

1. 更新 `byte* setIndices`.
2. 更新 `setIndices[jointIdx]`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[JointGlobalFields](JointGlobalFields.md)

## GetJointSetIndex

- 签名:

```csharp
public static int GetJointSetIndex(SideStoreBlock* jointGlobalBlock, int jointIdx)
```

- 源码位置: [Island/SleepWake.cs:490](../Island/SleepWake.cs)
- 返回值: `int`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `jointGlobalBlock` | SideStoreBlock* | 调用方传入的业务参数。 |
| `jointIdx` | int | 句柄或标识，用于定位存储记录。 |

### 伪代码

1. 更新 `byte* setIndices`.
2. 返回 `setIndices[jointIdx]`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[JointGlobalFields](JointGlobalFields.md)

## MulQ32

- 签名:

```csharp
private static long MulQ32(long xl, long yl)
```

- 源码位置: [Island/SleepWake.cs:504](../Island/SleepWake.cs)
- 返回值: `long`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `xl` | long | 调用方传入的业务参数。 |
| `yl` | long | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `var xlo`.
2. 更新 `var xhi`.
3. 更新 `var ylo`.
4. 更新 `var yhi`.
5. 更新 `var lolo`.
6. 更新 `var lohi`.
7. 更新 `var hilo`.
8. 更新 `var hihi`.
9. 返回 `(long)(lolo >> 32) + lohi + hilo + (hihi << 32)`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

## IsBodySleeping

- 签名:

```csharp
public static bool IsBodySleeping( int entityIndex, EntityStore* entityStorePtr, Archetype* archetypesPtr)
```

- 源码位置: [Island/SleepWake.cs:530](../Island/SleepWake.cs)
- 返回值: `bool`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `entityIndex` | int | ECS 实体或实体索引，用于定位组件数据。 |
| `entityStorePtr` | EntityStore* | ECS 实体或实体索引，用于定位组件数据。 |
| `archetypesPtr` | Archetype* | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `EntityInfo* info`.
2. 更新 `Archetype* arch`.
3. 更新 `byte* chunkBuf`.
4. 更新 `int row`.
5. 更新 `int aliveMaskBytes`.
6. 更新 `ulong* sleepMask`.
7. 更新 `int word`.
8. 更新 `ulong bit`.
9. 返回 `(sleepMask[word] & bit) != 0`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。
