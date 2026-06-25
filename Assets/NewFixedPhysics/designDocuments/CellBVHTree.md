# CellBVHTree

## 开头综述

- 类型: `struct`
- 命名空间: `CustomECS.Physics`
- 说明: Burst-compatible 动态 [AABB](AABB.md) 树。per-Cell BVH 的核心数据结构。 Q16.16 int32 [AABB](AABB.md) 节点 (52B), SAH 启发式插入, AVL 平衡旋转。 栈式查询返回 proxyId 列表, 零 managed 分配, 适合 Burst Job 调用。 对应文档: Docs/Modules/M02/PerCellBVH.md §2.2 (NativeDynamicTree) 功能: 支持 CreateProxy / DestroyProxy / MoveProxy / EnlargeAABB / Query。
- 源码位置:
  - [BroadPhase/CellBVHTree.cs:75](../BroadPhase/CellBVHTree.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `NullNode` | int | 数据成员，供类型方法读取或更新。 |
| `QueryStackCap` | int | 无效节点索引常量 |
| `Nodes` | [BVHNode](BVHNode.md)* | 查询遍历栈的固定容量 (支持 2^256 个叶节点的树高度) |
| `Capacity` | int | 节点数组原始指针 |
| `NextId` | int | 节点数组已分配容量 |
| `NodeCount` | int | 下一个可用的新节点 ID (高水位) |
| `Root` | int | 活跃节点计数 (含叶和内部节点, 不含已释放) |
| `FreeList` | int | 树根节点索引 |
| `AllocatorLabel` | Allocator | 空闲链表头部索引 |
| `LeafCount` | int | 数据成员，供类型方法读取或更新。 |

### 方法参数总览

| 方法 | 参数 | 类型 | 注解 |
|---|---|---|---|
| [Create](#create) | `initialCapacity` | int | 数量、容量或边界参数。 |
| [Create](#create) | `allocator` | Allocator | 调用方传入的业务参数。 |
| [Dispose](#dispose) | 无 | 无 | 无 |
| [CreateProxy](#createproxy) | `minX` | int | 数量、容量或边界参数。 |
| [CreateProxy](#createproxy) | `minY` | int | 数量、容量或边界参数。 |
| [CreateProxy](#createproxy) | `maxX` | int | 数量、容量或边界参数。 |
| [CreateProxy](#createproxy) | `maxY` | int | 数量、容量或边界参数。 |
| [CreateProxy](#createproxy) | `categoryBits` | ulong | 调用方传入的业务参数。 |
| [CreateProxy](#createproxy) | `proxyData` | long | 调用方传入的业务参数。 |
| [DestroyProxy](#destroyproxy) | `proxyId` | int | 句柄或标识，用于定位存储记录。 |
| [MoveProxy](#moveproxy) | `proxyId` | int | 句柄或标识，用于定位存储记录。 |
| [MoveProxy](#moveproxy) | `newMinX` | int | 调用方传入的业务参数。 |
| [MoveProxy](#moveproxy) | `newMinY` | int | 调用方传入的业务参数。 |
| [MoveProxy](#moveproxy) | `newMaxX` | int | 调用方传入的业务参数。 |
| [MoveProxy](#moveproxy) | `newMaxY` | int | 调用方传入的业务参数。 |
| [EnlargeAABB](#enlargeaabb) | `proxyId` | int | 句柄或标识，用于定位存储记录。 |
| [EnlargeAABB](#enlargeaabb) | `newMinX` | int | 调用方传入的业务参数。 |
| [EnlargeAABB](#enlargeaabb) | `newMinY` | int | 调用方传入的业务参数。 |
| [EnlargeAABB](#enlargeaabb) | `newMaxX` | int | 调用方传入的业务参数。 |
| [EnlargeAABB](#enlargeaabb) | `newMaxY` | int | 调用方传入的业务参数。 |
| [SetProxyData](#setproxydata) | `proxyId` | int | 句柄或标识，用于定位存储记录。 |
| [SetProxyData](#setproxydata) | `newProxyData` | long | 调用方传入的业务参数。 |
| [LogProxyOutOfBounds](#logproxyoutofbounds) | `operation` | int | 调用方传入的业务参数。 |
| [LogProxyOutOfBounds](#logproxyoutofbounds) | `proxyId` | int | 句柄或标识，用于定位存储记录。 |
| [LogProxyOutOfBounds](#logproxyoutofbounds) | `capacity` | int | 数量、容量或边界参数。 |
| [GetProxyData](#getproxydata) | `proxyId` | int | 句柄或标识，用于定位存储记录。 |
| [GetCategoryBits](#getcategorybits) | `proxyId` | int | 句柄或标识，用于定位存储记录。 |
| [GetAABB](#getaabb) | `proxyId` | int | 句柄或标识，用于定位存储记录。 |
| [GetAABB](#getaabb) | `minX` | int | `out` 参数，方法会在返回前写入结果。 |
| [GetAABB](#getaabb) | `minY` | int | `out` 参数，方法会在返回前写入结果。 |
| [GetAABB](#getaabb) | `maxX` | int | `out` 参数，方法会在返回前写入结果。 |
| [GetAABB](#getaabb) | `maxY` | int | `out` 参数，方法会在返回前写入结果。 |
| [Query](#query) | `qMinX` | int | 调用方传入的业务参数。 |
| [Query](#query) | `qMinY` | int | 调用方传入的业务参数。 |
| [Query](#query) | `qMaxX` | int | 调用方传入的业务参数。 |
| [Query](#query) | `qMaxY` | int | 调用方传入的业务参数。 |
| [Query](#query) | `maskBits` | ulong | 调用方传入的业务参数。 |
| [Query](#query) | `results` | int* | 调用方传入的业务参数。 |
| [Query](#query) | `count` | int | `ref` 参数，方法会直接读写调用方传入的值。 |
| [Query](#query) | `maxCount` | int | 数量、容量或边界参数。 |
| [QueryAll](#queryall) | `qMinX` | int | 调用方传入的业务参数。 |
| [QueryAll](#queryall) | `qMinY` | int | 调用方传入的业务参数。 |
| [QueryAll](#queryall) | `qMaxX` | int | 调用方传入的业务参数。 |
| [QueryAll](#queryall) | `qMaxY` | int | 调用方传入的业务参数。 |
| [QueryAll](#queryall) | `results` | int* | 调用方传入的业务参数。 |
| [QueryAll](#queryall) | `count` | int | `ref` 参数，方法会直接读写调用方传入的值。 |
| [QueryAll](#queryall) | `maxCount` | int | 数量、容量或边界参数。 |
| [AllocNode](#allocnode) | 无 | 无 | 无 |
| [FreeNode](#freenode) | `id` | int | 句柄或标识，用于定位存储记录。 |
| [Grow](#grow) | 无 | 无 | 无 |
| [InsertLeaf](#insertleaf) | `leaf` | int | 调用方传入的业务参数。 |
| [RemoveLeaf](#removeleaf) | `leaf` | int | 调用方传入的业务参数。 |
| [FixHeightsAndAABBs](#fixheightsandaabbs) | `index` | int | 句柄或标识，用于定位存储记录。 |
| [Balance](#balance) | `iA` | int | 调用方传入的业务参数。 |
| [RotateRight](#rotateright) | `iA` | int | 调用方传入的业务参数。 |
| [RotateRight](#rotateright) | `iB` | int | 调用方传入的业务参数。 |
| [RotateRight](#rotateright) | `iC` | int | 调用方传入的业务参数。 |
| [RotateLeft](#rotateleft) | `iA` | int | 调用方传入的业务参数。 |
| [RotateLeft](#rotateleft) | `iB` | int | 调用方传入的业务参数。 |
| [RotateLeft](#rotateleft) | `iC` | int | 调用方传入的业务参数。 |
| [MergeAABB](#mergeaabb) | `minX` | int | `out` 参数，方法会在返回前写入结果。 |
| [MergeAABB](#mergeaabb) | `minY` | int | `out` 参数，方法会在返回前写入结果。 |
| [MergeAABB](#mergeaabb) | `maxX` | int | `out` 参数，方法会在返回前写入结果。 |
| [MergeAABB](#mergeaabb) | `maxY` | int | `out` 参数，方法会在返回前写入结果。 |
| [MergeAABB](#mergeaabb) | `aMinX` | int | 调用方传入的业务参数。 |
| [MergeAABB](#mergeaabb) | `aMinY` | int | 调用方传入的业务参数。 |
| [MergeAABB](#mergeaabb) | `aMaxX` | int | 调用方传入的业务参数。 |
| [MergeAABB](#mergeaabb) | `aMaxY` | int | 调用方传入的业务参数。 |
| [MergeAABB](#mergeaabb) | `bMinX` | int | 调用方传入的业务参数。 |
| [MergeAABB](#mergeaabb) | `bMinY` | int | 调用方传入的业务参数。 |
| [MergeAABB](#mergeaabb) | `bMaxX` | int | 调用方传入的业务参数。 |
| [MergeAABB](#mergeaabb) | `bMaxY` | int | 调用方传入的业务参数。 |
| [Perimeter](#perimeter) | `minX` | int | 数量、容量或边界参数。 |
| [Perimeter](#perimeter) | `minY` | int | 数量、容量或边界参数。 |
| [Perimeter](#perimeter) | `maxX` | int | 数量、容量或边界参数。 |
| [Perimeter](#perimeter) | `maxY` | int | 数量、容量或边界参数。 |
| [ComputeChildCost](#computechildcost) | `child` | int | 调用方传入的业务参数。 |
| [ComputeChildCost](#computechildcost) | `leafMinX` | int | 调用方传入的业务参数。 |
| [ComputeChildCost](#computechildcost) | `leafMinY` | int | 调用方传入的业务参数。 |
| [ComputeChildCost](#computechildcost) | `leafMaxX` | int | 调用方传入的业务参数。 |
| [ComputeChildCost](#computechildcost) | `leafMaxY` | int | 调用方传入的业务参数。 |
| [ComputeChildCost](#computechildcost) | `inheritanceCost` | int | 调用方传入的业务参数。 |

### 内部引用

[AABB](AABB.md), [BVHNode](BVHNode.md)

## Create

分配器类型 (用于 Grow/Dispose)

- 签名:

```csharp
public static CellBVHTree Create(int initialCapacity, Allocator allocator)
```

- 源码位置: [BroadPhase/CellBVHTree.cs:97](../BroadPhase/CellBVHTree.cs)
- 返回值: `[CellBVHTree](CellBVHTree.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `initialCapacity` | int | 数量、容量或边界参数。 |
| `allocator` | Allocator | 调用方传入的业务参数。 |

### 伪代码

1. 如果满足 `initialCapacity < 16`，进入条件分支。
2. 更新 `initialCapacity`.
3. 更新 `var tree`.
4. 更新 `Capacity`.
5. 更新 `NextId`.
6. 更新 `NodeCount`.
7. 更新 `Root`.
8. 更新 `FreeList`.
9. 更新 `AllocatorLabel`.
10. 更新 `tree.Nodes`.
11. 调用 `sizeof(...)`.
12. 调用 `UnsafeUtility.MemClear(...)`.
13. 返回 `tree`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[BVHNode](BVHNode.md)

## Dispose

- 签名:

```csharp
public void Dispose()
```

- 源码位置: [BroadPhase/CellBVHTree.cs:128](../BroadPhase/CellBVHTree.cs)
- 返回值: 无返回值

### 入参

无

### 伪代码

1. 如果满足 `Nodes != null`，进入条件分支。
2. 调用 `UnsafeUtility.Free(...)`.
3. 更新 `Nodes`.
4. 更新 `Root`.
5. 更新 `FreeList`.
6. 更新 `NodeCount`.
7. 更新 `NextId`.
8. 更新 `Capacity`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

## CreateProxy

- 签名:

```csharp
public int CreateProxy(int minX, int minY, int maxX, int maxY, ulong categoryBits, long proxyData)
```

- 源码位置: [BroadPhase/CellBVHTree.cs:146](../BroadPhase/CellBVHTree.cs)
- 返回值: `int`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `minX` | int | 数量、容量或边界参数。 |
| `minY` | int | 数量、容量或边界参数。 |
| `maxX` | int | 数量、容量或边界参数。 |
| `maxY` | int | 数量、容量或边界参数。 |
| `categoryBits` | ulong | 调用方传入的业务参数。 |
| `proxyData` | long | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `int proxyId`.
2. 更新 `ref var node`.
3. 更新 `node.MinX`.
4. 更新 `node.MinY`.
5. 更新 `node.MaxX`.
6. 更新 `node.MaxY`.
7. 更新 `node.CategoryBits`.
8. 更新 `node.ProxyData`.
9. 更新 `node.Height`.
10. 更新 `node.Child1`.
11. 更新 `node.Child2`.
12. 调用 `InsertLeaf(...)`.
13. 返回 `proxyId`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

## DestroyProxy

- 签名:

```csharp
public void DestroyProxy(int proxyId)
```

- 源码位置: [BroadPhase/CellBVHTree.cs:181](../BroadPhase/CellBVHTree.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `proxyId` | int | 句柄或标识，用于定位存储记录。 |

### 伪代码

1. 执行 `#if UNITY_EDITOR || DEVELOPMENT_BUILD`.
2. 如果满足 `proxyId < 0 || proxyId >= Capacity`，进入条件分支。
3. 调用 `LogProxyOutOfBounds(...)`.
4. 返回 `void`.
5. 执行 `#endif`.
6. 调用 `RemoveLeaf(...)`.
7. 调用 `FreeNode(...)`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

## MoveProxy

- 签名:

```csharp
public bool MoveProxy(int proxyId, int newMinX, int newMinY, int newMaxX, int newMaxY)
```

- 源码位置: [BroadPhase/CellBVHTree.cs:200](../BroadPhase/CellBVHTree.cs)
- 返回值: `bool`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `proxyId` | int | 句柄或标识，用于定位存储记录。 |
| `newMinX` | int | 调用方传入的业务参数。 |
| `newMinY` | int | 调用方传入的业务参数。 |
| `newMaxX` | int | 调用方传入的业务参数。 |
| `newMaxY` | int | 调用方传入的业务参数。 |

### 伪代码

1. 执行 `#if UNITY_EDITOR || DEVELOPMENT_BUILD`.
2. 如果满足 `proxyId < 0 || proxyId >= Capacity`，进入条件分支。
3. 调用 `LogProxyOutOfBounds(...)`.
4. 返回 `false`.
5. 执行 `#endif`.
6. 更新 `ref var node`.
7. 如果满足 `if (newMinX >= node.MinX && newMinY >= node.MinY &&`，进入条件分支。
8. 更新 `newMaxX <`.
9. 返回 `false`.
10. 调用 `RemoveLeaf(...)`.
11. 更新 `node.MinX`.
12. 更新 `node.MinY`.
13. 更新 `node.MaxX`.
14. 更新 `node.MaxY`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

## EnlargeAABB

- 签名:

```csharp
public void EnlargeAABB(int proxyId, int newMinX, int newMinY, int newMaxX, int newMaxY)
```

- 源码位置: [BroadPhase/CellBVHTree.cs:234](../BroadPhase/CellBVHTree.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `proxyId` | int | 句柄或标识，用于定位存储记录。 |
| `newMinX` | int | 调用方传入的业务参数。 |
| `newMinY` | int | 调用方传入的业务参数。 |
| `newMaxX` | int | 调用方传入的业务参数。 |
| `newMaxY` | int | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `ref var node`.
2. 更新 `node.MinX`.
3. 更新 `node.MinY`.
4. 更新 `node.MaxX`.
5. 更新 `node.MaxY`.
6. 更新 `int parent`.
7. 循环处理 `while (parent != NullNode)`.
8. 更新 `ref var p`.
9. 更新 `int c1`.
10. 更新 `int c2`.
11. 更新 `p.MinX`.
12. 更新 `p.MinY`.
13. 更新 `p.MaxX`.
14. 更新 `p.MaxY`.

### 代码注解

- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

## SetProxyData

- 签名:

```csharp
public void SetProxyData(int proxyId, long newProxyData)
```

- 源码位置: [BroadPhase/CellBVHTree.cs:266](../BroadPhase/CellBVHTree.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `proxyId` | int | 句柄或标识，用于定位存储记录。 |
| `newProxyData` | long | 调用方传入的业务参数。 |

### 伪代码

1. 执行 `#if UNITY_EDITOR || DEVELOPMENT_BUILD`.
2. 如果满足 `proxyId < 0 || proxyId >= Capacity`，进入条件分支。
3. 调用 `LogProxyOutOfBounds(...)`.
4. 返回 `void`.
5. 执行 `#endif`.
6. 更新 `Nodes[proxyId].ProxyData`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

## LogProxyOutOfBounds

- 签名:

```csharp
static void LogProxyOutOfBounds(int operation, int proxyId, int capacity)
```

- 源码位置: [BroadPhase/CellBVHTree.cs:285](../BroadPhase/CellBVHTree.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `operation` | int | 调用方传入的业务参数。 |
| `proxyId` | int | 句柄或标识，用于定位存储记录。 |
| `capacity` | int | 数量、容量或边界参数。 |

### 伪代码

1. 执行 `string operationName = operation == 0`.
2. 执行 `? "DestroyProxy"`.
3. 执行 `: operation == 1`.
4. 执行 `? "MoveProxy"`.
5. 执行 `: "SetProxyData";`.
6. 调用 `UnityEngine.Debug.LogError(...)`.
7. 更新 `$"[CellBVHTree.{operationName}] proxyId`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

## GetProxyData

- 签名:

```csharp
public long GetProxyData(int proxyId)
```

- 源码位置: [BroadPhase/CellBVHTree.cs:297](../BroadPhase/CellBVHTree.cs)
- 返回值: `long`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `proxyId` | int | 句柄或标识，用于定位存储记录。 |

### 伪代码

1. 返回 `Nodes[proxyId].ProxyData`.

### 代码注解

- 返回语句决定调用方能获取的结果或提前结束条件。

## GetCategoryBits

- 签名:

```csharp
public ulong GetCategoryBits(int proxyId)
```

- 源码位置: [BroadPhase/CellBVHTree.cs:307](../BroadPhase/CellBVHTree.cs)
- 返回值: `ulong`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `proxyId` | int | 句柄或标识，用于定位存储记录。 |

### 伪代码

1. 返回 `Nodes[proxyId].CategoryBits`.

### 代码注解

- 返回语句决定调用方能获取的结果或提前结束条件。

## GetAABB

- 签名:

```csharp
public void GetAABB(int proxyId, out int minX, out int minY, out int maxX, out int maxY)
```

- 源码位置: [BroadPhase/CellBVHTree.cs:317](../BroadPhase/CellBVHTree.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `proxyId` | int | 句柄或标识，用于定位存储记录。 |
| `minX` | out int | `out` 参数，方法会在返回前写入结果。 |
| `minY` | out int | `out` 参数，方法会在返回前写入结果。 |
| `maxX` | out int | `out` 参数，方法会在返回前写入结果。 |
| `maxY` | out int | `out` 参数，方法会在返回前写入结果。 |

### 伪代码

1. 更新 `ref var n`.
2. 更新 `minX`.
3. 更新 `minY`.
4. 更新 `maxX`.
5. 更新 `maxY`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。

## Query

- 签名:

```csharp
public bool Query(int qMinX, int qMinY, int qMaxX, int qMaxY, ulong maskBits, int* results, ref int count, int maxCount)
```

- 源码位置: [BroadPhase/CellBVHTree.cs:330](../BroadPhase/CellBVHTree.cs)
- 返回值: `bool`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `qMinX` | int | 调用方传入的业务参数。 |
| `qMinY` | int | 调用方传入的业务参数。 |
| `qMaxX` | int | 调用方传入的业务参数。 |
| `qMaxY` | int | 调用方传入的业务参数。 |
| `maskBits` | ulong | 调用方传入的业务参数。 |
| `results` | int* | 调用方传入的业务参数。 |
| `count` | ref int | `ref` 参数，方法会直接读写调用方传入的值。 |
| `maxCount` | int | 数量、容量或边界参数。 |

### 伪代码

1. 如果满足 `Root == NullNode`，进入条件分支。
2. 返回 `false`.
3. 更新 `bool truncated`.
4. 更新 `int* stack`.
5. 更新 `int stackTop`.
6. 更新 `stack[stackTop++]`.
7. 循环处理 `while (stackTop > 0)`.
8. 更新 `int nodeId`.
9. 如果满足 `nodeId == NullNode`，进入条件分支。
10. 执行 `continue;`.
11. 更新 `ref var node`.
12. 如果满足 `if (node.MaxX < qMinX || node.MaxY < qMinY ||`，进入条件分支。
13. 执行 `qMaxX < node.MinX || qMaxY < node.MinY)`.
14. 执行 `continue;`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

## QueryAll

- 签名:

```csharp
public bool QueryAll(int qMinX, int qMinY, int qMaxX, int qMaxY, int* results, ref int count, int maxCount)
```

- 源码位置: [BroadPhase/CellBVHTree.cs:393](../BroadPhase/CellBVHTree.cs)
- 返回值: `bool`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `qMinX` | int | 调用方传入的业务参数。 |
| `qMinY` | int | 调用方传入的业务参数。 |
| `qMaxX` | int | 调用方传入的业务参数。 |
| `qMaxY` | int | 调用方传入的业务参数。 |
| `results` | int* | 调用方传入的业务参数。 |
| `count` | ref int | `ref` 参数，方法会直接读写调用方传入的值。 |
| `maxCount` | int | 数量、容量或边界参数。 |

### 伪代码

1. 如果满足 `Root == NullNode`，进入条件分支。
2. 返回 `false`.
3. 更新 `bool truncated`.
4. 更新 `int* stack`.
5. 更新 `int stackTop`.
6. 更新 `stack[stackTop++]`.
7. 循环处理 `while (stackTop > 0)`.
8. 更新 `int nodeId`.
9. 如果满足 `nodeId == NullNode`，进入条件分支。
10. 执行 `continue;`.
11. 更新 `ref var node`.
12. 如果满足 `if (node.MaxX < qMinX || node.MaxY < qMinY ||`，进入条件分支。
13. 执行 `qMaxX < node.MinX || qMaxY < node.MinY)`.
14. 执行 `continue;`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

## AllocNode

- 签名:

```csharp
int AllocNode()
```

- 源码位置: [BroadPhase/CellBVHTree.cs:454](../BroadPhase/CellBVHTree.cs)
- 返回值: `int`

### 入参

无

### 伪代码

1. 执行 `int id;`.
2. 如果满足 `FreeList != NullNode`，进入条件分支。
3. 更新 `id`.
4. 更新 `FreeList`.
5. 执行 `else`.
6. 如果满足 `NextId >= Capacity`，进入条件分支。
7. 调用 `Grow(...)`.
8. 更新 `id`.
9. 更新 `Nodes[id]`.
10. 更新 `Nodes[id].Parent`.
11. 更新 `Nodes[id].Child1`.
12. 更新 `Nodes[id].Child2`.
13. 更新 `Nodes[id].NextFree`.
14. 更新 `Nodes[id].Height`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

## FreeNode

- 签名:

```csharp
void FreeNode(int id)
```

- 源码位置: [BroadPhase/CellBVHTree.cs:488](../BroadPhase/CellBVHTree.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `id` | int | 句柄或标识，用于定位存储记录。 |

### 伪代码

1. 更新 `Nodes[id]`.
2. 更新 `Nodes[id].Parent`.
3. 更新 `Nodes[id].Child1`.
4. 更新 `Nodes[id].Child2`.
5. 更新 `Nodes[id].Height`.
6. 更新 `Nodes[id].NextFree`.
7. 更新 `FreeList`.
8. 执行 `NodeCount--;`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。

## Grow

- 签名:

```csharp
void Grow()
```

- 源码位置: [BroadPhase/CellBVHTree.cs:505](../BroadPhase/CellBVHTree.cs)
- 返回值: 无返回值

### 入参

无

### 伪代码

1. 更新 `int newCapacity`.
2. 更新 `var newNodes`.
3. 调用 `sizeof(...)`.
4. 调用 `UnsafeUtility.MemCpy(...)`.
5. 调用 `UnsafeUtility.MemClear(...)`.
6. 调用 `UnsafeUtility.Free(...)`.
7. 更新 `Nodes`.
8. 更新 `Capacity`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[BVHNode](BVHNode.md)

## InsertLeaf

- 签名:

```csharp
void InsertLeaf(int leaf)
```

- 源码位置: [BroadPhase/CellBVHTree.cs:521](../BroadPhase/CellBVHTree.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `leaf` | int | 调用方传入的业务参数。 |

### 伪代码

1. 如果满足 `Root == NullNode`，进入条件分支。
2. 更新 `Root`.
3. 更新 `Nodes[leaf].Parent`.
4. 返回 `void`.
5. 更新 `int leafMinX`.
6. 更新 `int leafMaxX`.
7. 更新 `int index`.
8. 循环处理 `while (!Nodes[index].IsLeaf)`.
9. 更新 `int child1`.
10. 更新 `int child2`.
11. 更新 `int area`.
12. 执行 `Nodes[index].MaxX, Nodes[index].MaxY);`.
13. 调用 `MergeAABB(...)`.
14. 执行 `Nodes[index].MinX, Nodes[index].MinY, Nodes[index].MaxX, Nodes[index].MaxY,`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

## RemoveLeaf

- 签名:

```csharp
void RemoveLeaf(int leaf)
```

- 源码位置: [BroadPhase/CellBVHTree.cs:601](../BroadPhase/CellBVHTree.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `leaf` | int | 调用方传入的业务参数。 |

### 伪代码

1. 如果满足 `leaf == Root`，进入条件分支。
2. 更新 `Root`.
3. 返回 `void`.
4. 更新 `int parent`.
5. 更新 `int grandParent`.
6. 执行 `int sibling = Nodes[parent].Child1 == leaf`.
7. 执行 `? Nodes[parent].Child2`.
8. 执行 `: Nodes[parent].Child1;`.
9. 如果满足 `grandParent != NullNode`，进入条件分支。
10. 更新 `ref var gp`.
11. 如果满足 `gp.Child1 == parent`，进入条件分支。
12. 更新 `gp.Child1`.
13. 执行 `else`.
14. 更新 `gp.Child2`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

## FixHeightsAndAABBs

- 签名:

```csharp
void FixHeightsAndAABBs(int index)
```

- 源码位置: [BroadPhase/CellBVHTree.cs:638](../BroadPhase/CellBVHTree.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `index` | int | 句柄或标识，用于定位存储记录。 |

### 伪代码

1. 循环处理 `while (index != NullNode)`.
2. 更新 `index`.
3. 更新 `int c1`.
4. 更新 `int c2`.
5. 如果满足 `c1 == NullNode || c2 == NullNode`，进入条件分支。
6. 执行 `break;`.
7. 更新 `ref var node`.
8. 更新 `node.Height`.
9. 调用 `MergeAABB(...)`.
10. 执行 `Nodes[c1].MinX, Nodes[c1].MinY, Nodes[c1].MaxX, Nodes[c1].MaxY,`.
11. 执行 `Nodes[c2].MinX, Nodes[c2].MinY, Nodes[c2].MaxX, Nodes[c2].MaxY);`.
12. 更新 `index`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

## Balance

- 签名:

```csharp
int Balance(int iA)
```

- 源码位置: [BroadPhase/CellBVHTree.cs:661](../BroadPhase/CellBVHTree.cs)
- 返回值: `int`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `iA` | int | 调用方传入的业务参数。 |

### 伪代码

1. 如果满足 `Nodes[iA].IsLeaf || Nodes[iA].Height < 2`，进入条件分支。
2. 返回 `iA`.
3. 更新 `int iB`.
4. 更新 `int iC`.
5. 更新 `int balance`.
6. 如果满足 `balance > 1`，进入条件分支。
7. 返回 `RotateRight(iA, iB, iC)`.
8. 如果满足 `balance < -1`，进入条件分支。
9. 返回 `RotateLeft(iA, iB, iC)`.
10. 返回 `iA`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

## RotateRight

- 签名:

```csharp
int RotateRight(int iA, int iB, int iC)
```

- 源码位置: [BroadPhase/CellBVHTree.cs:681](../BroadPhase/CellBVHTree.cs)
- 返回值: `int`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `iA` | int | 调用方传入的业务参数。 |
| `iB` | int | 调用方传入的业务参数。 |
| `iC` | int | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `int iF`.
2. 更新 `int iG`.
3. 更新 `Nodes[iC].Child1`.
4. 更新 `Nodes[iC].Parent`.
5. 更新 `Nodes[iA].Parent`.
6. 如果满足 `Nodes[iC].Parent != NullNode`，进入条件分支。
7. 更新 `ref var p`.
8. 如果满足 `p.Child1 == iA`，进入条件分支。
9. 更新 `else p.Child2`.
10. 执行 `else`.
11. 更新 `Root`.
12. 如果满足 `Nodes[iF].Height > Nodes[iG].Height`，进入条件分支。
13. 更新 `Nodes[iC].Child2`.
14. 更新 `Nodes[iA].Child2`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

## RotateLeft

- 签名:

```csharp
int RotateLeft(int iA, int iB, int iC)
```

- 源码位置: [BroadPhase/CellBVHTree.cs:736](../BroadPhase/CellBVHTree.cs)
- 返回值: `int`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `iA` | int | 调用方传入的业务参数。 |
| `iB` | int | 调用方传入的业务参数。 |
| `iC` | int | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `int iD`.
2. 更新 `int iE`.
3. 更新 `Nodes[iB].Child1`.
4. 更新 `Nodes[iB].Parent`.
5. 更新 `Nodes[iA].Parent`.
6. 如果满足 `Nodes[iB].Parent != NullNode`，进入条件分支。
7. 更新 `ref var p`.
8. 如果满足 `p.Child1 == iA`，进入条件分支。
9. 更新 `else p.Child2`.
10. 执行 `else`.
11. 更新 `Root`.
12. 如果满足 `Nodes[iD].Height > Nodes[iE].Height`，进入条件分支。
13. 更新 `Nodes[iB].Child2`.
14. 更新 `Nodes[iA].Child1`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

## MergeAABB

- 签名:

```csharp
static void MergeAABB(out int minX, out int minY, out int maxX, out int maxY, int aMinX, int aMinY, int aMaxX, int aMaxY, int bMinX, int bMinY, int bMaxX, int bMaxY)
```

- 源码位置: [BroadPhase/CellBVHTree.cs:791](../BroadPhase/CellBVHTree.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `minX` | out int | `out` 参数，方法会在返回前写入结果。 |
| `minY` | out int | `out` 参数，方法会在返回前写入结果。 |
| `maxX` | out int | `out` 参数，方法会在返回前写入结果。 |
| `maxY` | out int | `out` 参数，方法会在返回前写入结果。 |
| `aMinX` | int | 调用方传入的业务参数。 |
| `aMinY` | int | 调用方传入的业务参数。 |
| `aMaxX` | int | 调用方传入的业务参数。 |
| `aMaxY` | int | 调用方传入的业务参数。 |
| `bMinX` | int | 调用方传入的业务参数。 |
| `bMinY` | int | 调用方传入的业务参数。 |
| `bMaxX` | int | 调用方传入的业务参数。 |
| `bMaxY` | int | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `minX`.
2. 更新 `minY`.
3. 更新 `maxX`.
4. 更新 `maxY`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

## Perimeter

- 签名:

```csharp
static int Perimeter(int minX, int minY, int maxX, int maxY)
```

- 源码位置: [BroadPhase/CellBVHTree.cs:809](../BroadPhase/CellBVHTree.cs)
- 返回值: `int`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `minX` | int | 数量、容量或边界参数。 |
| `minY` | int | 数量、容量或边界参数。 |
| `maxX` | int | 数量、容量或边界参数。 |
| `maxY` | int | 数量、容量或边界参数。 |

### 伪代码

1. 返回 `2 * ((maxX - minX) + (maxY - minY))`.

### 代码注解

- 返回语句决定调用方能获取的结果或提前结束条件。

## ComputeChildCost

- 签名:

```csharp
int ComputeChildCost(int child, int leafMinX, int leafMinY, int leafMaxX, int leafMaxY, int inheritanceCost)
```

- 源码位置: [BroadPhase/CellBVHTree.cs:818](../BroadPhase/CellBVHTree.cs)
- 返回值: `int`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `child` | int | 调用方传入的业务参数。 |
| `leafMinX` | int | 调用方传入的业务参数。 |
| `leafMinY` | int | 调用方传入的业务参数。 |
| `leafMaxX` | int | 调用方传入的业务参数。 |
| `leafMaxY` | int | 调用方传入的业务参数。 |
| `inheritanceCost` | int | 调用方传入的业务参数。 |

### 伪代码

1. 调用 `MergeAABB(...)`.
2. 执行 `leafMinX, leafMinY, leafMaxX, leafMaxY,`.
3. 执行 `Nodes[child].MinX, Nodes[child].MinY, Nodes[child].MaxX, Nodes[child].MaxY);`.
4. 如果满足 `Nodes[child].IsLeaf`，进入条件分支。
5. 返回 `Perimeter(mMinX, mMinY, mMaxX, mMaxY) + inheritanceCost`.
6. 执行 `else`.
7. 更新 `int oldArea`.
8. 执行 `Nodes[child].MaxX, Nodes[child].MaxY);`.
9. 更新 `int newArea`.
10. 返回 `(newArea - oldArea) + inheritanceCost`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。
