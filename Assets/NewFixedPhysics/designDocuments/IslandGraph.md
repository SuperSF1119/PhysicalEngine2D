# IslandGraph

## 开头综述

- 类型: `class`
- 命名空间: `CustomECS.Physics`
- 说明: 岛屿拓扑图操作集。提供 MergeAwakeIslands 和 SplitDirtyIslands 两个核心算法。 全部操作在 [IslandSystem](IslandSystem.md) #03 主线程执行 (不可并行, 因修改全局拓扑)。 行为参考: Box2DSharp [Island](Island.md).cs union-find + split (仅行为对照, 不复用代码)。
- 源码位置:
  - [Island/IslandGraph.cs:34](../Island/IslandGraph.cs)

### 字段与属性概览

未检测到显式字段或属性。

### 方法参数总览

| 方法 | 参数 | 类型 | 注解 |
|---|---|---|---|
| [MergeAwakeIslands](#mergeawakeislands) | `store` | [IslandStore](IslandStore.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [MergeAwakeIslands](#mergeawakeislands) | `bodyCold` | SideStoreBlock* | 调用方传入的业务参数。 |
| [MergeAwakeIslands](#mergeawakeislands) | `contactIslandPrevs` | int* | 调用方传入的业务参数。 |
| [MergeAwakeIslands](#mergeawakeislands) | `contactIslandNexts` | int* | 调用方传入的业务参数。 |
| [MergeAwakeIslands](#mergeawakeislands) | `contactIslandIds` | int* | 调用方传入的业务参数。 |
| [MergeAwakeIslands](#mergeawakeislands) | `jointIslandPrevs` | int* | 调用方传入的业务参数。 |
| [MergeAwakeIslands](#mergeawakeislands) | `jointIslandNexts` | int* | 调用方传入的业务参数。 |
| [MergeAwakeIslands](#mergeawakeislands) | `jointIslandIds` | int* | 调用方传入的业务参数。 |
| [MergeBodyList](#mergebodylist) | `root` | [Island](Island.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [MergeBodyList](#mergebodylist) | `child` | [Island](Island.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [MergeBodyList](#mergebodylist) | `bodyCold` | SideStoreBlock* | 调用方传入的业务参数。 |
| [MergeBodyList](#mergebodylist) | `rootId` | int | 句柄或标识，用于定位存储记录。 |
| [MergeContactList](#mergecontactlist) | `root` | [Island](Island.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [MergeContactList](#mergecontactlist) | `child` | [Island](Island.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [MergeContactList](#mergecontactlist) | `rootId` | int | 句柄或标识，用于定位存储记录。 |
| [MergeContactList](#mergecontactlist) | `islandPrevs` | int* | 调用方传入的业务参数。 |
| [MergeContactList](#mergecontactlist) | `islandNexts` | int* | 调用方传入的业务参数。 |
| [MergeContactList](#mergecontactlist) | `islandIds` | int* | 调用方传入的业务参数。 |
| [MergeJointList](#mergejointlist) | `root` | [Island](Island.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [MergeJointList](#mergejointlist) | `child` | [Island](Island.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [MergeJointList](#mergejointlist) | `rootId` | int | 句柄或标识，用于定位存储记录。 |
| [MergeJointList](#mergejointlist) | `islandPrevs` | int* | 调用方传入的业务参数。 |
| [MergeJointList](#mergejointlist) | `islandNexts` | int* | 调用方传入的业务参数。 |
| [MergeJointList](#mergejointlist) | `islandIds` | int* | 调用方传入的业务参数。 |
| [SplitDirtyIslands](#splitdirtyislands) | `store` | [IslandStore](IslandStore.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [SplitDirtyIslands](#splitdirtyislands) | `bodyCold` | SideStoreBlock* | 调用方传入的业务参数。 |
| [SplitDirtyIslands](#splitdirtyislands) | `edgeCtx` | [IslandEdgeContext](IslandEdgeContext.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [SplitDirtyIslands](#splitdirtyislands) | `dfsStack` | NativeList<int> | 调用方传入的业务参数。 |
| [FilterInvalidDirtyIds](#filterinvaliddirtyids) | `store` | [IslandStore](IslandStore.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [FilterInvalidDirtyIds](#filterinvaliddirtyids) | `islands` | [Island](Island.md)* | 调用方传入的业务参数。 |
| [SortDirtyByBodyCountDesc](#sortdirtybybodycountdesc) | `store` | [IslandStore](IslandStore.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [SortDirtyByBodyCountDesc](#sortdirtybybodycountdesc) | `islands` | [Island](Island.md)* | 调用方传入的业务参数。 |
| [SplitSingleIsland](#splitsingleisland) | `store` | [IslandStore](IslandStore.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [SplitSingleIsland](#splitsingleisland) | `islandId` | int | 句柄或标识，用于定位存储记录。 |
| [SplitSingleIsland](#splitsingleisland) | `bodyCold` | SideStoreBlock* | 调用方传入的业务参数。 |
| [SplitSingleIsland](#splitsingleisland) | `edgeCtx` | [IslandEdgeContext](IslandEdgeContext.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [SplitSingleIsland](#splitsingleisland) | `dfsStack` | NativeList<int> | 调用方传入的业务参数。 |
| [DfsMarkOnly](#dfsmarkonly) | `startBody` | int | 调用方传入的业务参数。 |
| [DfsMarkOnly](#dfsmarkonly) | `bodyFlags` | byte* | 调用方传入的业务参数。 |
| [DfsMarkOnly](#dfsmarkonly) | `headContactKeys` | int* | 调用方传入的业务参数。 |
| [DfsMarkOnly](#dfsmarkonly) | `headJointKeys` | int* | 调用方传入的业务参数。 |
| [DfsMarkOnly](#dfsmarkonly) | `bodyIslandIds` | int* | 调用方传入的业务参数。 |
| [DfsMarkOnly](#dfsmarkonly) | `islandId` | int | 句柄或标识，用于定位存储记录。 |
| [DfsMarkOnly](#dfsmarkonly) | `edgeCtx` | [IslandEdgeContext](IslandEdgeContext.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [DfsMarkOnly](#dfsmarkonly) | `dfsStack` | NativeList<int> | 调用方传入的业务参数。 |
| [ReassignContacts](#reassigncontacts) | `store` | [IslandStore](IslandStore.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [ReassignContacts](#reassigncontacts) | `srcIslandId` | int | 句柄或标识，用于定位存储记录。 |
| [ReassignContacts](#reassigncontacts) | `bodyIslandIds` | int* | 调用方传入的业务参数。 |
| [ReassignContacts](#reassigncontacts) | `edgeCtx` | [IslandEdgeContext](IslandEdgeContext.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [ReassignJoints](#reassignjoints) | `store` | [IslandStore](IslandStore.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [ReassignJoints](#reassignjoints) | `srcIslandId` | int | 句柄或标识，用于定位存储记录。 |
| [ReassignJoints](#reassignjoints) | `bodyIslandIds` | int* | 调用方传入的业务参数。 |
| [ReassignJoints](#reassignjoints) | `edgeCtx` | [IslandEdgeContext](IslandEdgeContext.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [ClearIsMarkedSnapshot](#clearismarkedsnapshot) | `bodySnapshot` | NativeList<int> | 调用方传入的业务参数。 |
| [ClearIsMarkedSnapshot](#clearismarkedsnapshot) | `bodyFlags` | byte* | 调用方传入的业务参数。 |

### 内部引用

[Island](Island.md), [IslandEdgeContext](IslandEdgeContext.md), [IslandStore](IslandStore.md), [IslandSystem](IslandSystem.md)

## MergeAwakeIslands

- 签名:

```csharp
public static void MergeAwakeIslands(ref IslandStore store, SideStoreBlock* bodyCold, int* contactIslandPrevs, int* contactIslandNexts, int* contactIslandIds, int* jointIslandPrevs, int* jointIslandNexts, int* jointIslandIds)
```

- 源码位置: [Island/IslandGraph.cs:35](../Island/IslandGraph.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `store` | ref [IslandStore](IslandStore.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| `bodyCold` | SideStoreBlock* | 调用方传入的业务参数。 |
| `contactIslandPrevs` | int* | 调用方传入的业务参数。 |
| `contactIslandNexts` | int* | 调用方传入的业务参数。 |
| `contactIslandIds` | int* | 调用方传入的业务参数。 |
| `jointIslandPrevs` | int* | 调用方传入的业务参数。 |
| `jointIslandNexts` | int* | 调用方传入的业务参数。 |
| `jointIslandIds` | int* | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `Island* islands`.
2. 循环处理 `for (int i = 0; i < store.AwakeIslands.Length; i++)`.
3. 更新 `int islandId`.
4. 如果满足 `islands[islandId].ParentIsland == IslandConstants.NullIndex`，进入条件分支。
5. 执行 `continue;`.
6. 更新 `int rootId`.
7. 如果满足 `rootId != islandId`，进入条件分支。
8. 更新 `islands[islandId].ParentIsland`.
9. 执行 `else`.
10. 更新 `islands[islandId].ParentIsland`.
11. 循环处理 `for (int i = store.AwakeIslands.Length - 1; i >= 0; i--)`.
12. 更新 `int islandId`.
13. 更新 `ref Island island`.
14. 如果满足 `island.ParentIsland == IslandConstants.NullIndex`，进入条件分支。

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[Island](Island.md), [IslandConstants](IslandConstants.md), [IslandStore](IslandStore.md)

## MergeBodyList

- 签名:

```csharp
private static void MergeBodyList(ref Island root, ref Island child, SideStoreBlock* bodyCold, int rootId)
```

- 源码位置: [Island/IslandGraph.cs:119](../Island/IslandGraph.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `root` | ref [Island](Island.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| `child` | ref [Island](Island.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| `bodyCold` | SideStoreBlock* | 调用方传入的业务参数。 |
| `rootId` | int | 句柄或标识，用于定位存储记录。 |

### 伪代码

1. 如果满足 `child.HeadBody == IslandConstants.NullIndex`，进入条件分支。
2. 更新 `int* islandIds`.
3. 更新 `int* prevs`.
4. 更新 `int* nexts`.
5. 更新 `int current`.
6. 循环处理 `while (current != IslandConstants.NullIndex)`.
7. 更新 `islandIds[current]`.
8. 更新 `current`.
9. 如果满足 `root.TailBody != IslandConstants.NullIndex`，进入条件分支。
10. 更新 `nexts[root.TailBody]`.
11. 更新 `prevs[child.HeadBody]`.
12. 执行 `else`.
13. 更新 `root.HeadBody`.
14. 更新 `root.TailBody`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[BodyColdFields](BodyColdFields.md), [Island](Island.md), [IslandConstants](IslandConstants.md)

## MergeContactList

- 签名:

```csharp
private static void MergeContactList(ref Island root, ref Island child, int rootId, int* islandPrevs, int* islandNexts, int* islandIds)
```

- 源码位置: [Island/IslandGraph.cs:152](../Island/IslandGraph.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `root` | ref [Island](Island.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| `child` | ref [Island](Island.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| `rootId` | int | 句柄或标识，用于定位存储记录。 |
| `islandPrevs` | int* | 调用方传入的业务参数。 |
| `islandNexts` | int* | 调用方传入的业务参数。 |
| `islandIds` | int* | 调用方传入的业务参数。 |

### 伪代码

1. 如果满足 `child.HeadContact == IslandConstants.NullIndex`，进入条件分支。
2. 如果满足 `islandIds == null`，进入条件分支。
3. 更新 `int current`.
4. 循环处理 `while (current != IslandConstants.NullIndex)`.
5. 更新 `islandIds[current]`.
6. 更新 `current`.
7. 如果满足 `root.TailContact != IslandConstants.NullIndex`，进入条件分支。
8. 更新 `islandNexts[root.TailContact]`.
9. 更新 `islandPrevs[child.HeadContact]`.
10. 执行 `else`.
11. 更新 `root.HeadContact`.
12. 更新 `root.TailContact`.
13. 更新 `root.ContactCount +`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[Island](Island.md), [IslandConstants](IslandConstants.md)

## MergeJointList

- 签名:

```csharp
private static void MergeJointList(ref Island root, ref Island child, int rootId, int* islandPrevs, int* islandNexts, int* islandIds)
```

- 源码位置: [Island/IslandGraph.cs:187](../Island/IslandGraph.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `root` | ref [Island](Island.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| `child` | ref [Island](Island.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| `rootId` | int | 句柄或标识，用于定位存储记录。 |
| `islandPrevs` | int* | 调用方传入的业务参数。 |
| `islandNexts` | int* | 调用方传入的业务参数。 |
| `islandIds` | int* | 调用方传入的业务参数。 |

### 伪代码

1. 如果满足 `child.HeadJoint == IslandConstants.NullIndex`，进入条件分支。
2. 如果满足 `islandIds == null`，进入条件分支。
3. 更新 `int current`.
4. 循环处理 `while (current != IslandConstants.NullIndex)`.
5. 更新 `islandIds[current]`.
6. 更新 `current`.
7. 如果满足 `root.TailJoint != IslandConstants.NullIndex`，进入条件分支。
8. 更新 `islandNexts[root.TailJoint]`.
9. 更新 `islandPrevs[child.HeadJoint]`.
10. 执行 `else`.
11. 更新 `root.HeadJoint`.
12. 更新 `root.TailJoint`.
13. 更新 `root.JointCount +`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[Island](Island.md), [IslandConstants](IslandConstants.md)

## SplitDirtyIslands

- 签名:

```csharp
public static void SplitDirtyIslands(ref IslandStore store, SideStoreBlock* bodyCold, in IslandEdgeContext edgeCtx, NativeList<int> dfsStack)
```

- 源码位置: [Island/IslandGraph.cs:222](../Island/IslandGraph.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `store` | ref [IslandStore](IslandStore.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| `bodyCold` | SideStoreBlock* | 调用方传入的业务参数。 |
| `edgeCtx` | in [IslandEdgeContext](IslandEdgeContext.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `dfsStack` | NativeList<int> | 调用方传入的业务参数。 |

### 伪代码

1. 如果满足 `store.DirtyIslandIds.Length == 0`，进入条件分支。
2. 如果满足 `!edgeCtx.HasAnyEdges`，进入条件分支。
3. 返回 `void`.
4. 更新 `Island* islands`.
5. 调用 `FilterInvalidDirtyIds(...)`.
6. 如果满足 `store.DirtyIslandIds.Length == 0`，进入条件分支。
7. 调用 `SortDirtyByBodyCountDesc(...)`.
8. 更新 `int processCount`.
9. 循环处理 `for (int i = 0; i < processCount; i++)`.
10. 更新 `int dirtyIslandId`.
11. 更新 `ref Island dirtyIsland`.
12. 如果满足 `dirtyIsland.ConstraintRemoveCount <= 0`，进入条件分支。
13. 如果满足 `dirtyIsland.BodyCount <= 1`，进入条件分支。
14. 更新 `dirtyIsland.ConstraintRemoveCount`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[Island](Island.md), [IslandConstants](IslandConstants.md), [IslandEdgeContext](IslandEdgeContext.md), [IslandStore](IslandStore.md)

## FilterInvalidDirtyIds

- 签名:

```csharp
private static void FilterInvalidDirtyIds(ref IslandStore store, Island* islands)
```

- 源码位置: [Island/IslandGraph.cs:292](../Island/IslandGraph.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `store` | ref [IslandStore](IslandStore.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| `islands` | [Island](Island.md)* | 调用方传入的业务参数。 |

### 伪代码

1. 循环处理 `for (int i = store.DirtyIslandIds.Length - 1; i >= 0; i--)`.
2. 更新 `int id`.
3. 如果满足 `(uint)id >= (uint)store.Block.Capacity || islands[id].ConstraintRemoveCount <= 0`，进入条件分支。
4. 调用 `store.DirtyIslandIds.RemoveAtSwapBack(...)`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[Island](Island.md), [IslandStore](IslandStore.md)

## SortDirtyByBodyCountDesc

- 签名:

```csharp
private static void SortDirtyByBodyCountDesc(ref IslandStore store, Island* islands)
```

- 源码位置: [Island/IslandGraph.cs:308](../Island/IslandGraph.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `store` | ref [IslandStore](IslandStore.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| `islands` | [Island](Island.md)* | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `var list`.
2. 更新 `int count`.
3. 循环处理 `for (int i = 0; i < count - 1; i++)`.
4. 循环处理 `for (int j = i + 1; j < count; j++)`.
5. 如果满足 `islands[list[i]].BodyCount < islands[list[j]].BodyCount`，进入条件分支。
6. 更新 `int tmp`.
7. 更新 `list[i]`.
8. 更新 `list[j]`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[Island](Island.md), [IslandStore](IslandStore.md)

## SplitSingleIsland

- 签名:

```csharp
private static void SplitSingleIsland(ref IslandStore store, int islandId, SideStoreBlock* bodyCold, in IslandEdgeContext edgeCtx, NativeList<int> dfsStack)
```

- 源码位置: [Island/IslandGraph.cs:330](../Island/IslandGraph.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `store` | ref [IslandStore](IslandStore.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| `islandId` | int | 句柄或标识，用于定位存储记录。 |
| `bodyCold` | SideStoreBlock* | 调用方传入的业务参数。 |
| `edgeCtx` | in [IslandEdgeContext](IslandEdgeContext.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `dfsStack` | NativeList<int> | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `int* bodyIslandIds`.
2. 更新 `int* bodyNexts`.
3. 更新 `byte* bodyFlags`.
4. 更新 `int* headContactKeys`.
5. 更新 `int* headJointKeys`.
6. 更新 `var bodySnapshot`.
7. 调用 `bodySnapshot.Clear(...)`.
8. 更新 `int body`.
9. 循环处理 `while (body != IslandConstants.NullIndex)`.
10. 调用 `bodySnapshot.Add(...)`.
11. 更新 `body`.
12. 循环处理 `for (int i = 0; i < bodySnapshot.Length; i++)`.
13. 更新 `bodyFlags[bodySnapshot[i]] &`.
14. 更新 `int headBody`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[BodyColdFields](BodyColdFields.md), [BodyColdFlags](BodyColdFlags.md), [Island](Island.md), [IslandConstants](IslandConstants.md), [IslandEdgeContext](IslandEdgeContext.md), [IslandStore](IslandStore.md)

## DfsMarkOnly

- 签名:

```csharp
private static void DfsMarkOnly(int startBody, byte* bodyFlags, int* headContactKeys, int* headJointKeys, int* bodyIslandIds, int islandId, in IslandEdgeContext edgeCtx, NativeList<int> dfsStack)
```

- 源码位置: [Island/IslandGraph.cs:486](../Island/IslandGraph.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `startBody` | int | 调用方传入的业务参数。 |
| `bodyFlags` | byte* | 调用方传入的业务参数。 |
| `headContactKeys` | int* | 调用方传入的业务参数。 |
| `headJointKeys` | int* | 调用方传入的业务参数。 |
| `bodyIslandIds` | int* | 调用方传入的业务参数。 |
| `islandId` | int | 句柄或标识，用于定位存储记录。 |
| `edgeCtx` | in [IslandEdgeContext](IslandEdgeContext.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `dfsStack` | NativeList<int> | 调用方传入的业务参数。 |

### 伪代码

1. 调用 `dfsStack.Clear(...)`.
2. 调用 `dfsStack.Add(...)`.
3. 更新 `bodyFlags[startBody] |`.
4. 循环处理 `while (dfsStack.Length > 0)`.
5. 更新 `int current`.
6. 调用 `dfsStack.RemoveAtSwapBack(...)`.
7. 如果满足 `edgeCtx.ContactEdgeBodyIds != null`，进入条件分支。
8. 更新 `int contactKey`.
9. 循环处理 `while (contactKey != IslandConstants.NullIndex)`.
10. 更新 `int contactId`.
11. 更新 `int edgeIndex`.
12. 更新 `int otherBody`.
13. 如果满足 `if (otherBody != IslandConstants.NullIndex &&`，进入条件分支。
14. 执行 `bodyIslandIds[otherBody] == islandId &&`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[BodyColdFlags](BodyColdFlags.md), [IslandConstants](IslandConstants.md), [IslandEdgeContext](IslandEdgeContext.md)

## ReassignContacts

- 签名:

```csharp
private static void ReassignContacts(ref IslandStore store, int srcIslandId, int* bodyIslandIds, in IslandEdgeContext edgeCtx)
```

- 源码位置: [Island/IslandGraph.cs:549](../Island/IslandGraph.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `store` | ref [IslandStore](IslandStore.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| `srcIslandId` | int | 句柄或标识，用于定位存储记录。 |
| `bodyIslandIds` | int* | 调用方传入的业务参数。 |
| `edgeCtx` | in [IslandEdgeContext](IslandEdgeContext.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |

### 伪代码

1. 更新 `Island* islands`.
2. 更新 `int contact`.
3. 循环处理 `while (contact != IslandConstants.NullIndex)`.
4. 更新 `int nextContact`.
5. 更新 `int bodyA`.
6. 更新 `int bodyB`.
7. 更新 `int islandA`.
8. 更新 `int islandB`.
9. 执行 `int targetIsland;`.
10. 如果满足 `islandA != IslandConstants.NullIndex && islandA != srcIslandId`，进入条件分支。
11. 更新 `targetIsland`.
12. 更新 `else if (islandB !`.
13. 更新 `targetIsland`.
14. 执行 `else`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[Island](Island.md), [IslandConstants](IslandConstants.md), [IslandEdgeContext](IslandEdgeContext.md), [IslandStore](IslandStore.md)

## ReassignJoints

- 签名:

```csharp
private static void ReassignJoints(ref IslandStore store, int srcIslandId, int* bodyIslandIds, in IslandEdgeContext edgeCtx)
```

- 源码位置: [Island/IslandGraph.cs:593](../Island/IslandGraph.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `store` | ref [IslandStore](IslandStore.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| `srcIslandId` | int | 句柄或标识，用于定位存储记录。 |
| `bodyIslandIds` | int* | 调用方传入的业务参数。 |
| `edgeCtx` | in [IslandEdgeContext](IslandEdgeContext.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |

### 伪代码

1. 更新 `Island* islands`.
2. 更新 `int joint`.
3. 循环处理 `while (joint != IslandConstants.NullIndex)`.
4. 更新 `int nextJoint`.
5. 更新 `int bodyA`.
6. 更新 `int bodyB`.
7. 更新 `int islandA`.
8. 更新 `int islandB`.
9. 执行 `int targetIsland;`.
10. 如果满足 `islandA != IslandConstants.NullIndex && islandA != srcIslandId`，进入条件分支。
11. 更新 `targetIsland`.
12. 更新 `else if (islandB !`.
13. 更新 `targetIsland`.
14. 执行 `else`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[Island](Island.md), [IslandConstants](IslandConstants.md), [IslandEdgeContext](IslandEdgeContext.md), [IslandStore](IslandStore.md)

## ClearIsMarkedSnapshot

- 签名:

```csharp
private static void ClearIsMarkedSnapshot(NativeList<int> bodySnapshot, byte* bodyFlags)
```

- 源码位置: [Island/IslandGraph.cs:641](../Island/IslandGraph.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `bodySnapshot` | NativeList<int> | 调用方传入的业务参数。 |
| `bodyFlags` | byte* | 调用方传入的业务参数。 |

### 伪代码

1. 循环处理 `for (int i = 0; i < bodySnapshot.Length; i++)`.
2. 更新 `bodyFlags[bodySnapshot[i]] &`.

### 代码注解

- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[BodyColdFlags](BodyColdFlags.md)
