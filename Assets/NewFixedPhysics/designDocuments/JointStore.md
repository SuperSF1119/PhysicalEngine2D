# JointStore

## 开头综述

- 类型: `struct`
- 命名空间: `CustomECS.Physics`
- 说明: 关节存储容器 (对标 Box2D v3 JointArray + 全局岛图扁平化)。 功能: 为 M03A [IslandGraph](IslandGraph.md) 提供与 Contact 对称的 joint 边/岛 SoA; 为 M03B/M05 求解准备 Per-Type 连续列; AwakeJointRefs 供 ConstraintPrepare 枚举。
- 源码位置:
  - [Stores/JointStore.cs:666](../Stores/JointStore.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `PoolCount` | int | 数据成员，供类型方法读取或更新。 |
| `GlobalJointBlock` | SideStoreBlock | 类型池个数 (=  可枚举成员数)。 功能: 与 [PhysicsWorld](PhysicsWorld.md) 中 7 份 Schema 一一对应。 |
| `DistancePool` | SideStoreBlock | 全局关节岛图 + 边链表 (扁平 jointId)。 功能: [IslandSystem](IslandSystem.md) / [IslandGraph](IslandGraph.md) 读写 IslandPrev/Next/Id 与 EdgeBodies。 |
| `RevolutePool` | SideStoreBlock | Distance 类型池。 |
| `PrismaticPool` | SideStoreBlock | Revolute 类型池。 |
| `WeldPool` | SideStoreBlock | Prismatic 类型池。 |
| `WheelPool` | SideStoreBlock | Weld 类型池。 |
| `MotorPool` | SideStoreBlock | Wheel 类型池。 |
| `MousePool` | SideStoreBlock | Motor 类型池。 |
| `AwakeJointRefs` | [PackedJointRef](PackedJointRef.md)* | Mouse 类型池。 |
| `AwakeJointGlobalIds` | int* | Awake 关节密集列表 ([PackedJointRef](PackedJointRef.md))。 功能: #05 ConstraintPrepare 线性枚举 (后续子步骤写入/维护)。 |
| `JointToAwakePos` | int* | 与  同长度的并行表: 第 i 项的全局扁平 jointId (gid)。 功能: Awake 列表 swap-remove 时写回被移动 joint 的 。 |
| `AwakeCount` | int | 全局 jointId(gid) → 当前在  中的下标; 不在本帧 Awake 枚举内则为 -1。 功能: DestroyJoint 稠密删 O(1); 与每帧  全量重建二选一可并存。 |
| `AwakeCapacity` | int | 当前 Awake 关节数量。 |
| `NoCollidePairKeys` | ulong* | 分配容量。 |
| `NoCollidePairRefCounts` | int* | 无向体对 (EntityIndex min,max) 的连体碰撞抑制引用计数表 (与 CollideConnected=false 关节一一对应)。 功能: 多关节同对 / 多对并存时维护 BodyCold.NoCollideBodyIds 与 refcount 一致。 |
| `NoCollidePairEntryCount` | int | 与  同行的引用计数 (≥1 表示仍有至少一条关节要求抑制该对)。 |
| `NoCollidePairEntryCapacity` | int | 已占用行数 (稠密数组前缀)。 |

### 方法参数总览

| 方法 | 参数 | 类型 | 注解 |
|---|---|---|---|
| [Create](#create) | `allocator` | ChunkAllocator* | 调用方传入的业务参数。 |
| [Create](#create) | `jointGlobalSchema` | SideStoreSchema* | 调用方传入的业务参数。 |
| [Create](#create) | `distanceSchema` | SideStoreSchema* | 调用方传入的业务参数。 |
| [Create](#create) | `revoluteSchema` | SideStoreSchema* | 调用方传入的业务参数。 |
| [Create](#create) | `prismaticSchema` | SideStoreSchema* | 调用方传入的业务参数。 |
| [Create](#create) | `weldSchema` | SideStoreSchema* | 调用方传入的业务参数。 |
| [Create](#create) | `wheelSchema` | SideStoreSchema* | 调用方传入的业务参数。 |
| [Create](#create) | `motorSchema` | SideStoreSchema* | 调用方传入的业务参数。 |
| [Create](#create) | `mouseSchema` | SideStoreSchema* | 调用方传入的业务参数。 |
| [Create](#create) | `initialCapacityPerType` | int | 数量、容量或边界参数。 |
| [Dispose](#dispose) | 无 | 无 | 无 |
| [PackNoCollidePairKey](#packnocollidepairkey) | `entityA` | int | ECS 实体或实体索引，用于定位组件数据。 |
| [PackNoCollidePairKey](#packnocollidepairkey) | `entityB` | int | ECS 实体或实体索引，用于定位组件数据。 |
| [EnsureNoCollidePairCapacity](#ensurenocollidepaircapacity) | `store` | JointStore | `ref` 参数，方法会直接读写调用方传入的值。 |
| [EnsureNoCollidePairCapacity](#ensurenocollidepaircapacity) | `minCapacity` | int | 数量、容量或边界参数。 |
| [RegisterNoCollideSuppressPair](#registernocollidesuppresspair) | `store` | JointStore | `ref` 参数，方法会直接读写调用方传入的值。 |
| [RegisterNoCollideSuppressPair](#registernocollidesuppresspair) | `entityA` | int | ECS 实体或实体索引，用于定位组件数据。 |
| [RegisterNoCollideSuppressPair](#registernocollidesuppresspair) | `entityB` | int | ECS 实体或实体索引，用于定位组件数据。 |
| [UnregisterNoCollideSuppressPair](#unregisternocollidesuppresspair) | `store` | JointStore | `ref` 参数，方法会直接读写调用方传入的值。 |
| [UnregisterNoCollideSuppressPair](#unregisternocollidesuppresspair) | `entityA` | int | ECS 实体或实体索引，用于定位组件数据。 |
| [UnregisterNoCollideSuppressPair](#unregisternocollidesuppresspair) | `entityB` | int | ECS 实体或实体索引，用于定位组件数据。 |
| [NoCollidePairExists](#nocollidepairexists) | `store` | JointStore | `ref` 参数，方法会直接读写调用方传入的值。 |
| [NoCollidePairExists](#nocollidepairexists) | `entityA` | int | ECS 实体或实体索引，用于定位组件数据。 |
| [NoCollidePairExists](#nocollidepairexists) | `entityB` | int | ECS 实体或实体索引，用于定位组件数据。 |
| [GetPoolPointer](#getpoolpointer) | `store` | JointStore | `ref` 参数，方法会直接读写调用方传入的值。 |
| [GetPoolPointer](#getpoolpointer) | `type` | [JointType](JointType.md) | 调用方传入的业务参数。 |
| [AllocateGlobalJointId](#allocateglobaljointid) | `store` | JointStore | `ref` 参数，方法会直接读写调用方传入的值。 |
| [EnsureAwakeDenseBuffersForGlobalCapacity](#ensureawakedensebuffersforglobalcapacity) | `store` | JointStore | `ref` 参数，方法会直接读写调用方传入的值。 |
| [EnsureAwakeDenseBuffersForGlobalCapacity](#ensureawakedensebuffersforglobalcapacity) | `globalBlockCapacity` | int | 数量、容量或边界参数。 |
| [RemoveJointFromAwakeDenseList](#removejointfromawakedenselist) | `store` | JointStore | `ref` 参数，方法会直接读写调用方传入的值。 |
| [RemoveJointFromAwakeDenseList](#removejointfromawakedenselist) | `globalJointId` | int | 句柄或标识，用于定位存储记录。 |
| [RecordJointMassRevisionSnapshot](#recordjointmassrevisionsnapshot) | `store` | JointStore | `ref` 参数，方法会直接读写调用方传入的值。 |
| [RecordJointMassRevisionSnapshot](#recordjointmassrevisionsnapshot) | `globalJointId` | int | 句柄或标识，用于定位存储记录。 |
| [RecordJointMassRevisionSnapshot](#recordjointmassrevisionsnapshot) | `entityA` | int | ECS 实体或实体索引，用于定位组件数据。 |
| [RecordJointMassRevisionSnapshot](#recordjointmassrevisionsnapshot) | `entityB` | int | ECS 实体或实体索引，用于定位组件数据。 |
| [RecordJointMassRevisionSnapshot](#recordjointmassrevisionsnapshot) | `bodyMassRevisions` | ushort* | 调用方传入的业务参数。 |
| [RecordJointMassRevisionSnapshot](#recordjointmassrevisionsnapshot) | `revisionCapacity` | int | 数量、容量或边界参数。 |
| [FreeGlobalJointId](#freeglobaljointid) | `store` | JointStore | `ref` 参数，方法会直接读写调用方传入的值。 |
| [FreeGlobalJointId](#freeglobaljointid) | `globalJointId` | int | 句柄或标识，用于定位存储记录。 |
| [GetGlobalRoutingArrays](#getglobalroutingarrays) | `store` | JointStore | `ref` 参数，方法会直接读写调用方传入的值。 |
| [GetGlobalRoutingArrays](#getglobalroutingarrays) | `poolTypes` | int* | `out` 参数，方法会在返回前写入结果。 |
| [GetGlobalRoutingArrays](#getglobalroutingarrays) | `poolLocals` | int* | `out` 参数，方法会在返回前写入结果。 |
| [TryResolveJoint](#tryresolvejoint) | `store` | JointStore | `ref` 参数，方法会直接读写调用方传入的值。 |
| [TryResolveJoint](#tryresolvejoint) | `handle` | [JointHandle](JointHandle.md) | 句柄或标识，用于定位存储记录。 |
| [TryResolveJoint](#tryresolvejoint) | `type` | [JointType](JointType.md) | `out` 参数，方法会在返回前写入结果。 |
| [TryResolveJoint](#tryresolvejoint) | `poolLocal` | int | `out` 参数，方法会在返回前写入结果。 |
| [GetPoolRevision](#getpoolrevision) | `store` | JointStore | `ref` 参数，方法会直接读写调用方传入的值。 |
| [GetPoolRevision](#getpoolrevision) | `type` | [JointType](JointType.md) | 调用方传入的业务参数。 |
| [GetPoolRevision](#getpoolrevision) | `poolLocal` | int | 调用方传入的业务参数。 |
| [GetGlobalJointIslandSoA](#getglobaljointislandsoa) | `store` | JointStore | `ref` 参数，方法会直接读写调用方传入的值。 |
| [GetGlobalJointIslandSoA](#getglobaljointislandsoa) | `islandPrevs` | int* | `out` 参数，方法会在返回前写入结果。 |
| [GetGlobalJointIslandSoA](#getglobaljointislandsoa) | `islandNexts` | int* | `out` 参数，方法会在返回前写入结果。 |
| [GetGlobalJointIslandSoA](#getglobaljointislandsoa) | `islandIds` | int* | `out` 参数，方法会在返回前写入结果。 |
| [GetGlobalJointEdgeSoA](#getglobaljointedgesoa) | `store` | JointStore | `ref` 参数，方法会直接读写调用方传入的值。 |
| [GetGlobalJointEdgeSoA](#getglobaljointedgesoa) | `edgeBodies` | int* | `out` 参数，方法会在返回前写入结果。 |
| [GetGlobalJointEdgeSoA](#getglobaljointedgesoa) | `edgeNextKeys` | int* | `out` 参数，方法会在返回前写入结果。 |
| [RebuildAwakeJointRefsFromAwakeIslands](#rebuildawakejointrefsfromawakeislands) | `store` | JointStore | `ref` 参数，方法会直接读写调用方传入的值。 |
| [RebuildAwakeJointRefsFromAwakeIslands](#rebuildawakejointrefsfromawakeislands) | `islands` | [Island](Island.md)* | 调用方传入的业务参数。 |
| [RebuildAwakeJointRefsFromAwakeIslands](#rebuildawakejointrefsfromawakeislands) | `awakeIslandIds` | int* | 调用方传入的业务参数。 |
| [RebuildAwakeJointRefsFromAwakeIslands](#rebuildawakejointrefsfromawakeislands) | `awakeIslandCount` | int | 数量、容量或边界参数。 |

### 内部引用

[Island](Island.md), [IslandGraph](IslandGraph.md), [IslandSystem](IslandSystem.md), [JointHandle](JointHandle.md), [JointType](JointType.md), [PackedJointRef](PackedJointRef.md), [PhysicsWorld](PhysicsWorld.md)

## Create

分配容量。

- 签名:

```csharp
public static JointStore Create( ChunkAllocator* allocator, SideStoreSchema* jointGlobalSchema, SideStoreSchema* distanceSchema, SideStoreSchema* revoluteSchema, SideStoreSchema* prismaticSchema, SideStoreSchema* weldSchema, SideStoreSchema* wheelSchema, SideStoreSchema* motorSchema, SideStoreSchema* mouseSchema, int initialCapacityPerType)
```

- 源码位置: [Stores/JointStore.cs:743](../Stores/JointStore.cs)
- 返回值: `[JointStore](JointStore.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `allocator` | ChunkAllocator* | 调用方传入的业务参数。 |
| `jointGlobalSchema` | SideStoreSchema* | 调用方传入的业务参数。 |
| `distanceSchema` | SideStoreSchema* | 调用方传入的业务参数。 |
| `revoluteSchema` | SideStoreSchema* | 调用方传入的业务参数。 |
| `prismaticSchema` | SideStoreSchema* | 调用方传入的业务参数。 |
| `weldSchema` | SideStoreSchema* | 调用方传入的业务参数。 |
| `wheelSchema` | SideStoreSchema* | 调用方传入的业务参数。 |
| `motorSchema` | SideStoreSchema* | 调用方传入的业务参数。 |
| `mouseSchema` | SideStoreSchema* | 调用方传入的业务参数。 |
| `initialCapacityPerType` | int | 数量、容量或边界参数。 |

### 伪代码

1. 更新 `int globalCap`.
2. 如果满足 `globalCap < 256`，进入条件分支。
3. 更新 `globalCap`.
4. 更新 `var store`.
5. 更新 `GlobalJointBlock`.
6. 更新 `DistancePool`.
7. 更新 `RevolutePool`.
8. 更新 `PrismaticPool`.
9. 更新 `WeldPool`.
10. 更新 `WheelPool`.
11. 更新 `MotorPool`.
12. 更新 `MousePool`.
13. 更新 `AwakeCount`.
14. 更新 `AwakeCapacity`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[ContactStore](ContactStore.md), [IslandConstants](IslandConstants.md), [JointGlobalFields](JointGlobalFields.md), [PackedJointRef](PackedJointRef.md)

## Dispose

- 签名:

```csharp
public void Dispose()
```

- 源码位置: [Stores/JointStore.cs:834](../Stores/JointStore.cs)
- 返回值: 无返回值

### 入参

无

### 伪代码

1. 如果满足 `AwakeJointRefs != null`，进入条件分支。
2. 调用 `UnsafeUtility.Free(...)`.
3. 更新 `AwakeJointRefs`.
4. 如果满足 `AwakeJointGlobalIds != null`，进入条件分支。
5. 调用 `UnsafeUtility.Free(...)`.
6. 更新 `AwakeJointGlobalIds`.
7. 如果满足 `JointToAwakePos != null`，进入条件分支。
8. 调用 `UnsafeUtility.Free(...)`.
9. 更新 `JointToAwakePos`.
10. 如果满足 `NoCollidePairKeys != null`，进入条件分支。
11. 调用 `UnsafeUtility.Free(...)`.
12. 更新 `NoCollidePairKeys`.
13. 如果满足 `NoCollidePairRefCounts != null`，进入条件分支。
14. 调用 `UnsafeUtility.Free(...)`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

## PackNoCollidePairKey

- 签名:

```csharp
public static ulong PackNoCollidePairKey(int entityA, int entityB)
```

- 源码位置: [Stores/JointStore.cs:879](../Stores/JointStore.cs)
- 返回值: `ulong`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `entityA` | int | ECS 实体或实体索引，用于定位组件数据。 |
| `entityB` | int | ECS 实体或实体索引，用于定位组件数据。 |

### 伪代码

1. 更新 `uint ua`.
2. 更新 `uint ub`.
3. 如果满足 `ua > ub`，进入条件分支。
4. 更新 `uint t`.
5. 更新 `ua`.
6. 更新 `ub`.
7. 返回 `((ulong)ua << 32) | ub`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

## EnsureNoCollidePairCapacity

- 签名:

```csharp
static void EnsureNoCollidePairCapacity(ref JointStore store, int minCapacity)
```

- 源码位置: [Stores/JointStore.cs:900](../Stores/JointStore.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `store` | ref JointStore | `ref` 参数，方法会直接读写调用方传入的值。 |
| `minCapacity` | int | 数量、容量或边界参数。 |

### 伪代码

1. 如果满足 `store.NoCollidePairKeys != null && store.NoCollidePairEntryCapacity >= minCapacity`，进入条件分支。
2. 返回 `void`.
3. 更新 `int oldCap`.
4. 更新 `int newCap`.
5. 循环处理 `while (newCap < minCapacity)`.
6. 更新 `newCap *`.
7. 更新 `ulong* newKeys`.
8. 更新 `int* newRefs`.
9. 调用 `UnsafeUtility.MemClear(...)`.
10. 调用 `UnsafeUtility.MemClear(...)`.
11. 如果满足 `store.NoCollidePairKeys != null && store.NoCollidePairEntryCount > 0`，进入条件分支。
12. 调用 `UnsafeUtility.MemCpy(...)`.
13. 调用 `UnsafeUtility.MemCpy(...)`.
14. 调用 `UnsafeUtility.Free(...)`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

## RegisterNoCollideSuppressPair

- 签名:

```csharp
public static bool RegisterNoCollideSuppressPair(ref JointStore store, int entityA, int entityB)
```

- 源码位置: [Stores/JointStore.cs:936](../Stores/JointStore.cs)
- 返回值: `bool`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `store` | ref JointStore | `ref` 参数，方法会直接读写调用方传入的值。 |
| `entityA` | int | ECS 实体或实体索引，用于定位组件数据。 |
| `entityB` | int | ECS 实体或实体索引，用于定位组件数据。 |

### 伪代码

1. 更新 `ulong k`.
2. 循环处理 `for (int i = 0; i < store.NoCollidePairEntryCount; i++)`.
3. 如果满足 `store.NoCollidePairKeys[i] != k`，进入条件分支。
4. 执行 `continue;`.
5. 执行 `store.NoCollidePairRefCounts[i]++;`.
6. 返回 `false`.
7. 调用 `EnsureNoCollidePairCapacity(...)`.
8. 更新 `int w`.
9. 更新 `store.NoCollidePairKeys[w]`.
10. 更新 `store.NoCollidePairRefCounts[w]`.
11. 更新 `store.NoCollidePairEntryCount`.
12. 返回 `true`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

## UnregisterNoCollideSuppressPair

- 签名:

```csharp
public static bool UnregisterNoCollideSuppressPair(ref JointStore store, int entityA, int entityB)
```

- 源码位置: [Stores/JointStore.cs:962](../Stores/JointStore.cs)
- 返回值: `bool`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `store` | ref JointStore | `ref` 参数，方法会直接读写调用方传入的值。 |
| `entityA` | int | ECS 实体或实体索引，用于定位组件数据。 |
| `entityB` | int | ECS 实体或实体索引，用于定位组件数据。 |

### 伪代码

1. 更新 `ulong k`.
2. 循环处理 `for (int i = 0; i < store.NoCollidePairEntryCount; i++)`.
3. 如果满足 `store.NoCollidePairKeys[i] != k`，进入条件分支。
4. 执行 `continue;`.
5. 更新 `int r`.
6. 如果满足 `r > 0`，进入条件分支。
7. 返回 `false`.
8. 更新 `int last`.
9. 如果满足 `i != last`，进入条件分支。
10. 更新 `store.NoCollidePairKeys[i]`.
11. 更新 `store.NoCollidePairRefCounts[i]`.
12. 更新 `store.NoCollidePairKeys[last]`.
13. 更新 `store.NoCollidePairRefCounts[last]`.
14. 更新 `store.NoCollidePairEntryCount`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

## NoCollidePairExists

- 签名:

```csharp
public static bool NoCollidePairExists(ref JointStore store, int entityA, int entityB)
```

- 源码位置: [Stores/JointStore.cs:994](../Stores/JointStore.cs)
- 返回值: `bool`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `store` | ref JointStore | `ref` 参数，方法会直接读写调用方传入的值。 |
| `entityA` | int | ECS 实体或实体索引，用于定位组件数据。 |
| `entityB` | int | ECS 实体或实体索引，用于定位组件数据。 |

### 伪代码

1. 更新 `ulong k`.
2. 循环处理 `for (int i = 0; i < store.NoCollidePairEntryCount; i++)`.
3. 如果满足 `store.NoCollidePairKeys[i] == k`，进入条件分支。
4. 返回 `true`.
5. 返回 `false`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

## GetPoolPointer

- 签名:

```csharp
public static SideStoreBlock* GetPoolPointer(ref JointStore store, JointType type)
```

- 源码位置: [Stores/JointStore.cs:1013](../Stores/JointStore.cs)
- 返回值: `SideStoreBlock*`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `store` | ref JointStore | `ref` 参数，方法会直接读写调用方传入的值。 |
| `type` | [JointType](JointType.md) | 调用方传入的业务参数。 |

### 伪代码

1. 调用 `switch(...)`.
2. 执行 `case JointType.Distance:`.
3. 返回 `(SideStoreBlock*)UnsafeUtility.AddressOf(ref store.DistancePool)`.
4. 执行 `case JointType.Revolute:`.
5. 返回 `(SideStoreBlock*)UnsafeUtility.AddressOf(ref store.RevolutePool)`.
6. 执行 `case JointType.Prismatic:`.
7. 返回 `(SideStoreBlock*)UnsafeUtility.AddressOf(ref store.PrismaticPool)`.
8. 执行 `case JointType.Weld:`.
9. 返回 `(SideStoreBlock*)UnsafeUtility.AddressOf(ref store.WeldPool)`.
10. 执行 `case JointType.Wheel:`.
11. 返回 `(SideStoreBlock*)UnsafeUtility.AddressOf(ref store.WheelPool)`.
12. 执行 `case JointType.Motor:`.
13. 返回 `(SideStoreBlock*)UnsafeUtility.AddressOf(ref store.MotorPool)`.
14. 执行 `case JointType.Mouse:`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[JointType](JointType.md)

## AllocateGlobalJointId

- 签名:

```csharp
public static int AllocateGlobalJointId(ref JointStore store)
```

- 源码位置: [Stores/JointStore.cs:1044](../Stores/JointStore.cs)
- 返回值: `int`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `store` | ref JointStore | `ref` 参数，方法会直接读写调用方传入的值。 |

### 伪代码

1. 更新 `int gid`.
2. 如果满足 `gid < 0`，进入条件分支。
3. 更新 `int* eb`.
4. 更新 `int* en`.
5. 更新 `int* ip`.
6. 更新 `int* inx`.
7. 更新 `int* ii`.
8. 更新 `eb[gid * 2]`.
9. 更新 `en[gid * 2]`.
10. 更新 `ip[gid]`.
11. 调用 `EnsureAwakeDenseBuffersForGlobalCapacity(...)`.
12. 更新 `int* sna`.
13. 更新 `int* snb`.
14. 更新 `sna[gid]`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[IslandConstants](IslandConstants.md), [JointGlobalFields](JointGlobalFields.md)

## EnsureAwakeDenseBuffersForGlobalCapacity

- 签名:

```csharp
static void EnsureAwakeDenseBuffersForGlobalCapacity(ref JointStore store, int globalBlockCapacity)
```

- 源码位置: [Stores/JointStore.cs:1073](../Stores/JointStore.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `store` | ref JointStore | `ref` 参数，方法会直接读写调用方传入的值。 |
| `globalBlockCapacity` | int | 数量、容量或边界参数。 |

### 伪代码

1. 如果满足 `store.AwakeJointRefs == null || store.AwakeJointGlobalIds == null || store.JointToAwakePos == null`，进入条件分支。
2. 返回 `void`.
3. 如果满足 `globalBlockCapacity <= store.AwakeCapacity`，进入条件分支。
4. 返回 `void`.
5. 更新 `int newCap`.
6. 循环处理 `while (newCap < globalBlockCapacity)`.
7. 更新 `newCap *`.
8. 更新 `int oldCap`.
9. 更新 `int awakeN`.
10. 更新 `var newRefs`.
11. 更新 `var newGids`.
12. 更新 `var newPos`.
13. 调用 `UnsafeUtility.MemClear(...)`.
14. 调用 `UnsafeUtility.MemClear(...)`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[PackedJointRef](PackedJointRef.md)

## RemoveJointFromAwakeDenseList

- 签名:

```csharp
public static void RemoveJointFromAwakeDenseList(ref JointStore store, int globalJointId)
```

- 源码位置: [Stores/JointStore.cs:1117](../Stores/JointStore.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `store` | ref JointStore | `ref` 参数，方法会直接读写调用方传入的值。 |
| `globalJointId` | int | 句柄或标识，用于定位存储记录。 |

### 伪代码

1. 如果满足 `store.JointToAwakePos == null || store.AwakeJointRefs == null || store.AwakeJointGlobalIds == null`，进入条件分支。
2. 返回 `void`.
3. 更新 `int cap`.
4. 如果满足 `(uint)globalJointId >= (uint)cap`，进入条件分支。
5. 返回 `void`.
6. 更新 `int pos`.
7. 如果满足 `pos < 0 || pos >= store.AwakeCount`，进入条件分支。
8. 返回 `void`.
9. 更新 `int last`.
10. 如果满足 `pos != last`，进入条件分支。
11. 更新 `store.AwakeJointRefs[pos]`.
12. 更新 `store.AwakeJointGlobalIds[pos]`.
13. 更新 `int movedGid`.
14. 更新 `store.JointToAwakePos[movedGid]`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

## RecordJointMassRevisionSnapshot

- 签名:

```csharp
public static void RecordJointMassRevisionSnapshot(ref JointStore store, int globalJointId, int entityA, int entityB, ushort* bodyMassRevisions, int revisionCapacity)
```

- 源码位置: [Stores/JointStore.cs:1147](../Stores/JointStore.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `store` | ref JointStore | `ref` 参数，方法会直接读写调用方传入的值。 |
| `globalJointId` | int | 句柄或标识，用于定位存储记录。 |
| `entityA` | int | ECS 实体或实体索引，用于定位组件数据。 |
| `entityB` | int | ECS 实体或实体索引，用于定位组件数据。 |
| `bodyMassRevisions` | ushort* | 调用方传入的业务参数。 |
| `revisionCapacity` | int | 数量、容量或边界参数。 |

### 伪代码

1. 如果满足 `bodyMassRevisions == null || globalJointId < 0`，进入条件分支。
2. 返回 `void`.
3. 更新 `int cap`.
4. 如果满足 `(uint)globalJointId >= (uint)cap`，进入条件分支。
5. 返回 `void`.
6. 更新 `int* sa`.
7. 更新 `int* sb`.
8. 更新 `ushort ra`.
9. 更新 `ushort rb`.
10. 更新 `sa[globalJointId]`.
11. 更新 `sb[globalJointId]`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[JointGlobalFields](JointGlobalFields.md)

## FreeGlobalJointId

- 签名:

```csharp
public static void FreeGlobalJointId(ref JointStore store, int globalJointId)
```

- 源码位置: [Stores/JointStore.cs:1173](../Stores/JointStore.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `store` | ref JointStore | `ref` 参数，方法会直接读写调用方传入的值。 |
| `globalJointId` | int | 句柄或标识，用于定位存储记录。 |

### 伪代码

1. 调用 `store.GlobalJointBlock.Free(...)`.

### 代码注解

- 该语句依赖其他方法或子系统完成实际工作。

## GetGlobalRoutingArrays

- 签名:

```csharp
public static void GetGlobalRoutingArrays(ref JointStore store, out int* poolTypes, out int* poolLocals)
```

- 源码位置: [Stores/JointStore.cs:1185](../Stores/JointStore.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `store` | ref JointStore | `ref` 参数，方法会直接读写调用方传入的值。 |
| `poolTypes` | out int* | `out` 参数，方法会在返回前写入结果。 |
| `poolLocals` | out int* | `out` 参数，方法会在返回前写入结果。 |

### 伪代码

1. 更新 `poolTypes`.
2. 更新 `poolLocals`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[JointGlobalFields](JointGlobalFields.md)

## TryResolveJoint

- 签名:

```csharp
public static bool TryResolveJoint(ref JointStore store, JointHandle handle, out JointType type, out int poolLocal)
```

- 源码位置: [Stores/JointStore.cs:1196](../Stores/JointStore.cs)
- 返回值: `bool`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `store` | ref JointStore | `ref` 参数，方法会直接读写调用方传入的值。 |
| `handle` | [JointHandle](JointHandle.md) | 句柄或标识，用于定位存储记录。 |
| `type` | out [JointType](JointType.md) | `out` 参数，方法会在返回前写入结果。 |
| `poolLocal` | out int | `out` 参数，方法会在返回前写入结果。 |

### 伪代码

1. 更新 `type`.
2. 更新 `poolLocal`.
3. 更新 `SideStoreBlock* pool`.
4. 返回 `pool->IsValid(poolLocal, handle.Revision)`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[JointHandle](JointHandle.md), [JointType](JointType.md)

## GetPoolRevision

- 签名:

```csharp
public static ushort GetPoolRevision(ref JointStore store, JointType type, int poolLocal)
```

- 源码位置: [Stores/JointStore.cs:1214](../Stores/JointStore.cs)
- 返回值: `ushort`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `store` | ref JointStore | `ref` 参数，方法会直接读写调用方传入的值。 |
| `type` | [JointType](JointType.md) | 调用方传入的业务参数。 |
| `poolLocal` | int | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `SideStoreBlock* pool`.
2. 返回 `pool->GetRevisions()[poolLocal]`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[JointType](JointType.md)

## GetGlobalJointIslandSoA

- 签名:

```csharp
public static void GetGlobalJointIslandSoA( ref JointStore store, out int* islandPrevs, out int* islandNexts, out int* islandIds)
```

- 源码位置: [Stores/JointStore.cs:1225](../Stores/JointStore.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `store` | ref JointStore | `ref` 参数，方法会直接读写调用方传入的值。 |
| `islandPrevs` | out int* | `out` 参数，方法会在返回前写入结果。 |
| `islandNexts` | out int* | `out` 参数，方法会在返回前写入结果。 |
| `islandIds` | out int* | `out` 参数，方法会在返回前写入结果。 |

### 伪代码

1. 更新 `islandPrevs`.
2. 更新 `islandNexts`.
3. 更新 `islandIds`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[JointGlobalFields](JointGlobalFields.md)

## GetGlobalJointEdgeSoA

- 签名:

```csharp
public static void GetGlobalJointEdgeSoA( ref JointStore store, out int* edgeBodies, out int* edgeNextKeys)
```

- 源码位置: [Stores/JointStore.cs:1245](../Stores/JointStore.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `store` | ref JointStore | `ref` 参数，方法会直接读写调用方传入的值。 |
| `edgeBodies` | out int* | `out` 参数，方法会在返回前写入结果。 |
| `edgeNextKeys` | out int* | `out` 参数，方法会在返回前写入结果。 |

### 伪代码

1. 更新 `edgeBodies`.
2. 更新 `edgeNextKeys`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[JointGlobalFields](JointGlobalFields.md)

## RebuildAwakeJointRefsFromAwakeIslands

- 签名:

```csharp
public static void RebuildAwakeJointRefsFromAwakeIslands( ref JointStore store, Island* islands, int* awakeIslandIds, int awakeIslandCount)
```

- 源码位置: [Stores/JointStore.cs:1262](../Stores/JointStore.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `store` | ref JointStore | `ref` 参数，方法会直接读写调用方传入的值。 |
| `islands` | [Island](Island.md)* | 调用方传入的业务参数。 |
| `awakeIslandIds` | int* | 调用方传入的业务参数。 |
| `awakeIslandCount` | int | 数量、容量或边界参数。 |

### 伪代码

1. 如果满足 `store.AwakeJointRefs == null || store.AwakeJointGlobalIds == null || store.JointToAwakePos == null`，进入条件分支。
2. 返回 `void`.
3. 调用 `EnsureAwakeDenseBuffersForGlobalCapacity(...)`.
4. 更新 `int gCap`.
5. 调用 `UnsafeUtility.MemSet(...)`.
6. 更新 `int* jIslandNext`.
7. 更新 `int* jPoolType`.
8. 更新 `int* jPoolLocal`.
9. 更新 `store.AwakeCount`.
10. 循环处理 `for (int ii = 0; ii < awakeIslandCount; ii++)`.
11. 更新 `int islandId`.
12. 循环处理 `for (int jid = islands[islandId].HeadJoint;`.
13. 更新 `jid !`.
14. 更新 `jid`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[Island](Island.md), [IslandConstants](IslandConstants.md), [JointGlobalFields](JointGlobalFields.md), [JointType](JointType.md), [PackedJointRef](PackedJointRef.md)
