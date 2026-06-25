# IslandStore

## 开头综述

- 类型: `struct`
- 命名空间: `CustomECS.Physics`
- 说明: 岛屿存储容器 (对标 Box2D v3 IslandArray)。 FreeList 模式 SideStoreBlock 管理 [Island](Island.md) 64B 结构体。 维护 AwakeIslands 密集列表 (swap-remove 紧凑), DirtyIslandIds 分裂队列。 提供 [Island](Island.md) 分配/释放/查询, Body/Contact/Joint 链表操作, Union-Find 标记。 M03A 负责拓扑维护; M03B 消费 AwakeIslands + SolveData 做 Gather/Solve; M06 做 Sleep/Wake。
- 源码位置:
  - [Stores/IslandStore.cs:269](../Stores/IslandStore.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `Block` | SideStoreBlock | 集合或缓冲容器，用于保存运行期数据。 |
| `AwakeIslands` | NativeList<[IslandSim](IslandSim.md)> | [Island](Island.md) SoA 数据块 (FreeList 模式)。管理 [Island](Island.md) 记录的分配/释放/SoA 访问。 功能: [Island](Island.md) 生命周期管理 — Allocate/Free/GetArray&lt;[Island](Island.md)&gt;(0) |
| `DirtyIslandIds` | NativeList<int> | 清醒 island 引用列表。GatherSystem/[SleepIslandSystem](SleepIslandSystem.md) 遍历入口。 使用 swap-remove 保持紧凑, 无空洞。 不变量: island.LocalIndex 始终等于该 island 在此列表中的实际下标。 功能: M03B Gather/Solve + M06 Sleep 判定遍历入口。 |
| `DfsStack` | NativeList<int> | 待分裂 dirty island 列表。Contact/Joint 销毁或 body disable 后追加。 每帧 [IslandSystem](IslandSystem.md) #03 Phase 2 按 BodyCount 降序处理, 最多 MaxSplitsPerStep 个。 未处理的保留到下帧。处理前过滤已失效条目。 功能: M03A SplitDirtyIslands — 维护岛屿连通性。 |
| `SplitBodyBuffer` | NativeList<int> | DFS 显式栈 (Split Phase C 使用)。持久分配, 每次使用前 Clear, 帧间复用避免反复 alloc/free。 功能: M03A SplitSingleIsland DFS 遍历连通分量时的工作栈。 设计依据: 全局计划 "瞬态缓冲区帧间复用, Reset 不 Free" 原则。 |
| `SolveDataArray` | [IslandSolveData](IslandSolveData.md)* | Split body 快照缓冲 (Split Phase A 使用)。持久分配, 每次 SplitSingleIsland 前 Clear 复用。 功能: 在 body 链表被 Unlink/Link 修改前快照所有 body ID, 保证迭代安全。 设计依据: 全局计划 "瞬态缓冲区帧间复用, Reset 不 Free" 原则。 |
| `SolveDataCapacity` | int | Per-island 求解数据, 与 AwakeIslands 索引对齐。 Gather 后填充 SimStartIndex/SimBodyCount, ConstraintPrepare 后填充 Graph。 TGS Solve 期间只读。容量 = SolveDataCapacity, 按需扩容。 功能: M03B TGS Solver — 每个 island 的 SoA 范围和图着色入口。 |

### 方法参数总览

| 方法 | 参数 | 类型 | 注解 |
|---|---|---|---|
| [Create](#create) | `allocator` | ChunkAllocator* | 调用方传入的业务参数。 |
| [Create](#create) | `schema` | SideStoreSchema* | 调用方传入的业务参数。 |
| [Create](#create) | `initialCapacity` | int | 数量、容量或边界参数。 |
| [Dispose](#dispose) | 无 | 无 | 无 |
| [AllocateIsland](#allocateisland) | 无 | 无 | 无 |
| [DestroyIsland](#destroyisland) | `islandId` | int | 句柄或标识，用于定位存储记录。 |
| [GetIslandRef](#getislandref) | `islandId` | int | 句柄或标识，用于定位存储记录。 |
| [GetIslandArray](#getislandarray) | 无 | 无 | 无 |
| [AddToAwakeList](#addtoawakelist) | `islandId` | int | 句柄或标识，用于定位存储记录。 |
| [RemoveFromAwakeList](#removefromawakelist) | `islandId` | int | 句柄或标识，用于定位存储记录。 |
| [LinkBody](#linkbody) | `islandId` | int | 句柄或标识，用于定位存储记录。 |
| [LinkBody](#linkbody) | `entityIndex` | int | ECS 实体或实体索引，用于定位组件数据。 |
| [LinkBody](#linkbody) | `bodyCold` | SideStoreBlock* | 调用方传入的业务参数。 |
| [UnlinkBody](#unlinkbody) | `islandId` | int | 句柄或标识，用于定位存储记录。 |
| [UnlinkBody](#unlinkbody) | `entityIndex` | int | ECS 实体或实体索引，用于定位组件数据。 |
| [UnlinkBody](#unlinkbody) | `bodyCold` | SideStoreBlock* | 调用方传入的业务参数。 |
| [LinkContact](#linkcontact) | `islandId` | int | 句柄或标识，用于定位存储记录。 |
| [LinkContact](#linkcontact) | `contactId` | int | 句柄或标识，用于定位存储记录。 |
| [LinkContact](#linkcontact) | `islandPrevs` | int* | 调用方传入的业务参数。 |
| [LinkContact](#linkcontact) | `islandNexts` | int* | 调用方传入的业务参数。 |
| [LinkContact](#linkcontact) | `islandIdArr` | int* | 调用方传入的业务参数。 |
| [UnlinkContact](#unlinkcontact) | `islandId` | int | 句柄或标识，用于定位存储记录。 |
| [UnlinkContact](#unlinkcontact) | `contactId` | int | 句柄或标识，用于定位存储记录。 |
| [UnlinkContact](#unlinkcontact) | `islandPrevs` | int* | 调用方传入的业务参数。 |
| [UnlinkContact](#unlinkcontact) | `islandNexts` | int* | 调用方传入的业务参数。 |
| [UnlinkContact](#unlinkcontact) | `islandIdArr` | int* | 调用方传入的业务参数。 |
| [LinkJoint](#linkjoint) | `islandId` | int | 句柄或标识，用于定位存储记录。 |
| [LinkJoint](#linkjoint) | `jointId` | int | 句柄或标识，用于定位存储记录。 |
| [LinkJoint](#linkjoint) | `islandPrevs` | int* | 调用方传入的业务参数。 |
| [LinkJoint](#linkjoint) | `islandNexts` | int* | 调用方传入的业务参数。 |
| [LinkJoint](#linkjoint) | `islandIdArr` | int* | 调用方传入的业务参数。 |
| [UnlinkJoint](#unlinkjoint) | `islandId` | int | 句柄或标识，用于定位存储记录。 |
| [UnlinkJoint](#unlinkjoint) | `jointId` | int | 句柄或标识，用于定位存储记录。 |
| [UnlinkJoint](#unlinkjoint) | `islandPrevs` | int* | 调用方传入的业务参数。 |
| [UnlinkJoint](#unlinkjoint) | `islandNexts` | int* | 调用方传入的业务参数。 |
| [UnlinkJoint](#unlinkjoint) | `islandIdArr` | int* | 调用方传入的业务参数。 |
| [FindRoot](#findroot) | `islandId` | int | 句柄或标识，用于定位存储记录。 |
| [UnionIslands](#unionislands) | `rootIslandId` | int | 句柄或标识，用于定位存储记录。 |
| [UnionIslands](#unionislands) | `childIslandId` | int | 句柄或标识，用于定位存储记录。 |
| [MarkDirty](#markdirty) | `islandId` | int | 句柄或标识，用于定位存储记录。 |
| [EnsureSolveDataCapacity](#ensuresolvedatacapacity) | `requiredCapacity` | int | 数量、容量或边界参数。 |

### 内部引用

[Island](Island.md), [IslandSim](IslandSim.md), [IslandSolveData](IslandSolveData.md), [IslandSystem](IslandSystem.md), [SleepIslandSystem](SleepIslandSystem.md)

## Create

SolveDataArray 当前容量。

- 签名:

```csharp
public static IslandStore Create(ChunkAllocator* allocator, SideStoreSchema* schema, int initialCapacity)
```

- 源码位置: [Stores/IslandStore.cs:333](../Stores/IslandStore.cs)
- 返回值: `[IslandStore](IslandStore.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `allocator` | ChunkAllocator* | 调用方传入的业务参数。 |
| `schema` | SideStoreSchema* | 调用方传入的业务参数。 |
| `initialCapacity` | int | 数量、容量或边界参数。 |

### 伪代码

1. 更新 `var store`.
2. 更新 `Block`.
3. 更新 `AwakeIslands`.
4. 更新 `DirtyIslandIds`.
5. 更新 `DfsStack`.
6. 更新 `SplitBodyBuffer`.
7. 更新 `SolveDataArray`.
8. 更新 `SolveDataCapacity`.
9. 调用 `store.EnsureSolveDataCapacity(...)`.
10. 返回 `store`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[IslandSim](IslandSim.md)

## Dispose

- 签名:

```csharp
public void Dispose()
```

- 源码位置: [Stores/IslandStore.cs:361](../Stores/IslandStore.cs)
- 返回值: 无返回值

### 入参

无

### 伪代码

1. 如果满足 `SolveDataArray != null`，进入条件分支。
2. 循环处理 `for (int i = 0; i < SolveDataCapacity; i++)`.
3. 更新 `long gp`.
4. 如果满足 `gp != 0`，进入条件分支。
5. 更新 `var graph`.
6. 调用 `Dispose(...)`.
7. 调用 `UnsafeUtility.Free(...)`.
8. 调用 `UnsafeUtility.Free(...)`.
9. 更新 `SolveDataArray`.
10. 更新 `SolveDataCapacity`.
11. 如果满足 `SplitBodyBuffer.IsCreated) SplitBodyBuffer.Dispose(`，进入条件分支。
12. 如果满足 `DfsStack.IsCreated) DfsStack.Dispose(`，进入条件分支。
13. 如果满足 `DirtyIslandIds.IsCreated) DirtyIslandIds.Dispose(`，进入条件分支。
14. 如果满足 `AwakeIslands.IsCreated) AwakeIslands.Dispose(`，进入条件分支。

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[IslandConstraintGraph](IslandConstraintGraph.md)

## AllocateIsland

- 签名:

```csharp
public int AllocateIsland()
```

- 源码位置: [Stores/IslandStore.cs:394](../Stores/IslandStore.cs)
- 返回值: `int`

### 入参

无

### 伪代码

1. 更新 `int id`.
2. 更新 `ref Island island`.
3. 更新 `island`.
4. 更新 `island.LocalIndex`.
5. 调用 `AwakeIslands.Add(...)`.
6. 返回 `id`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[Island](Island.md), [IslandSim](IslandSim.md)

## DestroyIsland

- 签名:

```csharp
public void DestroyIsland(int islandId)
```

- 源码位置: [Stores/IslandStore.cs:415](../Stores/IslandStore.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `islandId` | int | 句柄或标识，用于定位存储记录。 |

### 伪代码

1. 更新 `ref Island island`.
2. 如果满足 `island.SetIndex == IslandConstants.AwakeSetIndex && island.LocalIndex >= 0`，进入条件分支。
3. 调用 `RemoveFromAwakeList(...)`.
4. 更新 `island`.
5. 调用 `Block.Free(...)`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[Island](Island.md), [IslandConstants](IslandConstants.md)

## GetIslandRef

- 签名:

```csharp
public ref Island GetIslandRef(int islandId)
```

- 源码位置: [Stores/IslandStore.cs:433](../Stores/IslandStore.cs)
- 返回值: `[Island](Island.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `islandId` | int | 句柄或标识，用于定位存储记录。 |

### 伪代码

1. 更新 `Island* arr`.
2. 返回 `ref arr[islandId]`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[Island](Island.md), [IslandFields](IslandFields.md)

## GetIslandArray

- 签名:

```csharp
public Island* GetIslandArray()
```

- 源码位置: [Stores/IslandStore.cs:444](../Stores/IslandStore.cs)
- 返回值: `[Island](Island.md)*`

### 入参

无

### 伪代码

1. 返回 `(Island*)Block.GetArrayRaw(IslandFields.IslandData)`.

### 代码注解

- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[Island](Island.md), [IslandFields](IslandFields.md)

## AddToAwakeList

- 签名:

```csharp
public void AddToAwakeList(int islandId)
```

- 源码位置: [Stores/IslandStore.cs:454](../Stores/IslandStore.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `islandId` | int | 句柄或标识，用于定位存储记录。 |

### 伪代码

1. 更新 `ref Island island`.
2. 更新 `island.LocalIndex`.
3. 更新 `island.SetIndex`.
4. 调用 `AwakeIslands.Add(...)`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[Island](Island.md), [IslandConstants](IslandConstants.md), [IslandSim](IslandSim.md)

## RemoveFromAwakeList

- 签名:

```csharp
public void RemoveFromAwakeList(int islandId)
```

- 源码位置: [Stores/IslandStore.cs:471](../Stores/IslandStore.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `islandId` | int | 句柄或标识，用于定位存储记录。 |

### 伪代码

1. 更新 `ref Island island`.
2. 更新 `int localIdx`.
3. 更新 `int lastIdx`.
4. 如果满足 `localIdx < lastIdx`，进入条件分支。
5. 更新 `IslandSim movedSim`.
6. 更新 `AwakeIslands[localIdx]`.
7. 更新 `ref Island movedIsland`.
8. 更新 `movedIsland.LocalIndex`.
9. 调用 `AwakeIslands.RemoveAtSwapBack(...)`.
10. 更新 `island.LocalIndex`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[Island](Island.md), [IslandConstants](IslandConstants.md), [IslandSim](IslandSim.md)

## LinkBody

- 签名:

```csharp
public void LinkBody(int islandId, int entityIndex, SideStoreBlock* bodyCold)
```

- 源码位置: [Stores/IslandStore.cs:493](../Stores/IslandStore.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `islandId` | int | 句柄或标识，用于定位存储记录。 |
| `entityIndex` | int | ECS 实体或实体索引，用于定位组件数据。 |
| `bodyCold` | SideStoreBlock* | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `ref Island island`.
2. 更新 `int* islandIds`.
3. 更新 `int* prevs`.
4. 更新 `int* nexts`.
5. 更新 `islandIds[entityIndex]`.
6. 更新 `prevs[entityIndex]`.
7. 更新 `nexts[entityIndex]`.
8. 如果满足 `island.TailBody != IslandConstants.NullIndex`，进入条件分支。
9. 更新 `nexts[island.TailBody]`.
10. 执行 `else`.
11. 更新 `island.HeadBody`.
12. 更新 `island.TailBody`.
13. 执行 `island.BodyCount++;`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[BodyColdFields](BodyColdFields.md), [Island](Island.md), [IslandConstants](IslandConstants.md)

## UnlinkBody

- 签名:

```csharp
public void UnlinkBody(int islandId, int entityIndex, SideStoreBlock* bodyCold)
```

- 源码位置: [Stores/IslandStore.cs:528](../Stores/IslandStore.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `islandId` | int | 句柄或标识，用于定位存储记录。 |
| `entityIndex` | int | ECS 实体或实体索引，用于定位组件数据。 |
| `bodyCold` | SideStoreBlock* | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `ref Island island`.
2. 更新 `int* prevs`.
3. 更新 `int* nexts`.
4. 更新 `int prev`.
5. 更新 `int next`.
6. 如果满足 `prev != IslandConstants.NullIndex`，进入条件分支。
7. 更新 `nexts[prev]`.
8. 执行 `else`.
9. 更新 `island.HeadBody`.
10. 如果满足 `next != IslandConstants.NullIndex`，进入条件分支。
11. 更新 `prevs[next]`.
12. 执行 `else`.
13. 更新 `island.TailBody`.
14. 更新 `prevs[entityIndex]`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[BodyColdFields](BodyColdFields.md), [Island](Island.md), [IslandConstants](IslandConstants.md)

## LinkContact

- 签名:

```csharp
public void LinkContact(int islandId, int contactId, int* islandPrevs, int* islandNexts, int* islandIdArr)
```

- 源码位置: [Stores/IslandStore.cs:564](../Stores/IslandStore.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `islandId` | int | 句柄或标识，用于定位存储记录。 |
| `contactId` | int | 句柄或标识，用于定位存储记录。 |
| `islandPrevs` | int* | 调用方传入的业务参数。 |
| `islandNexts` | int* | 调用方传入的业务参数。 |
| `islandIdArr` | int* | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `ref Island island`.
2. 更新 `islandIdArr[contactId]`.
3. 更新 `islandPrevs[contactId]`.
4. 更新 `islandNexts[contactId]`.
5. 如果满足 `island.TailContact != IslandConstants.NullIndex`，进入条件分支。
6. 更新 `islandNexts[island.TailContact]`.
7. 执行 `else`.
8. 更新 `island.HeadContact`.
9. 更新 `island.TailContact`.
10. 执行 `island.ContactCount++;`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[Island](Island.md), [IslandConstants](IslandConstants.md)

## UnlinkContact

- 签名:

```csharp
public void UnlinkContact(int islandId, int contactId, int* islandPrevs, int* islandNexts, int* islandIdArr)
```

- 源码位置: [Stores/IslandStore.cs:595](../Stores/IslandStore.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `islandId` | int | 句柄或标识，用于定位存储记录。 |
| `contactId` | int | 句柄或标识，用于定位存储记录。 |
| `islandPrevs` | int* | 调用方传入的业务参数。 |
| `islandNexts` | int* | 调用方传入的业务参数。 |
| `islandIdArr` | int* | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `ref Island island`.
2. 更新 `int prev`.
3. 更新 `int next`.
4. 如果满足 `prev != IslandConstants.NullIndex`，进入条件分支。
5. 更新 `islandNexts[prev]`.
6. 执行 `else`.
7. 更新 `island.HeadContact`.
8. 如果满足 `next != IslandConstants.NullIndex`，进入条件分支。
9. 更新 `islandPrevs[next]`.
10. 执行 `else`.
11. 更新 `island.TailContact`.
12. 更新 `islandPrevs[contactId]`.
13. 更新 `islandNexts[contactId]`.
14. 更新 `islandIdArr[contactId]`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[Island](Island.md), [IslandConstants](IslandConstants.md)

## LinkJoint

- 签名:

```csharp
public void LinkJoint(int islandId, int jointId, int* islandPrevs, int* islandNexts, int* islandIdArr)
```

- 源码位置: [Stores/IslandStore.cs:629](../Stores/IslandStore.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `islandId` | int | 句柄或标识，用于定位存储记录。 |
| `jointId` | int | 句柄或标识，用于定位存储记录。 |
| `islandPrevs` | int* | 调用方传入的业务参数。 |
| `islandNexts` | int* | 调用方传入的业务参数。 |
| `islandIdArr` | int* | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `ref Island island`.
2. 更新 `islandIdArr[jointId]`.
3. 更新 `islandPrevs[jointId]`.
4. 更新 `islandNexts[jointId]`.
5. 如果满足 `island.TailJoint != IslandConstants.NullIndex`，进入条件分支。
6. 更新 `islandNexts[island.TailJoint]`.
7. 执行 `else`.
8. 更新 `island.HeadJoint`.
9. 更新 `island.TailJoint`.
10. 执行 `island.JointCount++;`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[Island](Island.md), [IslandConstants](IslandConstants.md)

## UnlinkJoint

- 签名:

```csharp
public void UnlinkJoint(int islandId, int jointId, int* islandPrevs, int* islandNexts, int* islandIdArr)
```

- 源码位置: [Stores/IslandStore.cs:661](../Stores/IslandStore.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `islandId` | int | 句柄或标识，用于定位存储记录。 |
| `jointId` | int | 句柄或标识，用于定位存储记录。 |
| `islandPrevs` | int* | 调用方传入的业务参数。 |
| `islandNexts` | int* | 调用方传入的业务参数。 |
| `islandIdArr` | int* | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `ref Island island`.
2. 更新 `int prev`.
3. 更新 `int next`.
4. 如果满足 `prev != IslandConstants.NullIndex`，进入条件分支。
5. 更新 `islandNexts[prev]`.
6. 执行 `else`.
7. 更新 `island.HeadJoint`.
8. 如果满足 `next != IslandConstants.NullIndex`，进入条件分支。
9. 更新 `islandPrevs[next]`.
10. 执行 `else`.
11. 更新 `island.TailJoint`.
12. 更新 `islandPrevs[jointId]`.
13. 更新 `islandNexts[jointId]`.
14. 更新 `islandIdArr[jointId]`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[Island](Island.md), [IslandConstants](IslandConstants.md)

## FindRoot

- 签名:

```csharp
public int FindRoot(int islandId)
```

- 源码位置: [Stores/IslandStore.cs:695](../Stores/IslandStore.cs)
- 返回值: `int`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `islandId` | int | 句柄或标识，用于定位存储记录。 |

### 伪代码

1. 更新 `Island* islands`.
2. 更新 `int current`.
3. 循环处理 `while (islands[current].ParentIsland != IslandConstants.NullIndex)`.
4. 更新 `int parent`.
5. 更新 `int grandparent`.
6. 如果满足 `grandparent != IslandConstants.NullIndex`，进入条件分支。
7. 更新 `islands[current].ParentIsland`.
8. 更新 `current`.
9. 返回 `current`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[Island](Island.md), [IslandConstants](IslandConstants.md)

## UnionIslands

- 签名:

```csharp
public void UnionIslands(int rootIslandId, int childIslandId)
```

- 源码位置: [Stores/IslandStore.cs:721](../Stores/IslandStore.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `rootIslandId` | int | 句柄或标识，用于定位存储记录。 |
| `childIslandId` | int | 句柄或标识，用于定位存储记录。 |

### 伪代码

1. 如果满足 `rootIslandId == childIslandId`，进入条件分支。
2. 更新 `ref Island child`.
3. 更新 `child.ParentIsland`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[Island](Island.md)

## MarkDirty

- 签名:

```csharp
public void MarkDirty(int islandId)
```

- 源码位置: [Stores/IslandStore.cs:735](../Stores/IslandStore.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `islandId` | int | 句柄或标识，用于定位存储记录。 |

### 伪代码

1. 更新 `ref Island island`.
2. 执行 `island.ConstraintRemoveCount++;`.
3. 如果满足 `island.ConstraintRemoveCount == 1`，进入条件分支。
4. 调用 `DirtyIslandIds.Add(...)`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[Island](Island.md)

## EnsureSolveDataCapacity

- 签名:

```csharp
public void EnsureSolveDataCapacity(int requiredCapacity)
```

- 源码位置: [Stores/IslandStore.cs:755](../Stores/IslandStore.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `requiredCapacity` | int | 数量、容量或边界参数。 |

### 伪代码

1. 如果满足 `requiredCapacity <= SolveDataCapacity`，进入条件分支。
2. 更新 `int newCap`.
3. 更新 `newCap`.
4. 更新 `int oldCap`.
5. 更新 `var newPtr`.
6. 调用 `sizeof(...)`.
7. 调用 `UnsafeUtility.AlignOf<IslandSolveData>(...)`.
8. 执行 `Allocator.Persistent);`.
9. 如果满足 `SolveDataArray != null && oldCap > 0`，进入条件分支。
10. 调用 `UnsafeUtility.MemCpy(...)`.
11. 调用 `sizeof(...)`.
12. 调用 `UnsafeUtility.Free(...)`.
13. 更新 `int newBytes`.
14. 调用 `UnsafeUtility.MemClear(...)`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[IslandSolveData](IslandSolveData.md)
