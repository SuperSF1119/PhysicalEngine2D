# CellMovedList

## 开头综述

- 类型: `struct`
- 命名空间: `CustomECS.Physics`
- 说明: per-Cell 的 moved shape 列表。Phase A 写入, Phase B 消费。 存储 PackedShapeId + FatAABB + AnchorCell + ProxyKey, Phase B 直接使用无需回查 BVH/EntityStore。 容量 = moveList.Cap + createList.Cap (取 request 最大值), 不会溢出。 对应文档: Docs/Modules/M02/BroadPhaseJobs.md §Phase A (MovedShapeList)
- 源码位置:
  - [BroadPhase/BroadPhaseJobs.cs:41](../BroadPhase/BroadPhaseJobs.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `PackedShapeIds` | int* | 非托管指针字段，需由创建和释放逻辑维护生命周期。 |
| `ProxyKeys` | int* | PackedShapeId 数组 [Capacity] |
| `FatMinX` | int* | BVH ProxyKey 数组 [Capacity]: Phase B 用于排除自查询命中 |
| `FatMinY` | int* | FatAABB MinX 数组 [Capacity] (Q16.16): Phase B 用作查询 [AABB](AABB.md) |
| `FatMaxX` | int* | FatAABB MinY 数组 [Capacity] (Q16.16) |
| `FatMaxY` | int* | FatAABB MaxX 数组 [Capacity] (Q16.16) |
| `AnchorCells` | ushort* | FatAABB MaxY 数组 [Capacity] (Q16.16) |
| `Count` | int | AnchorCell 数组 [Capacity]: Phase B AnchorCell 去重 |
| `Capacity` | int | 当前 moved shape 数量 |

### 方法参数总览

| 方法 | 参数 | 类型 | 注解 |
|---|---|---|---|
| [Add](#add) | `packedShapeId` | int | 句柄或标识，用于定位存储记录。 |
| [Add](#add) | `proxyKey` | int | 调用方传入的业务参数。 |
| [Add](#add) | `fatMinX` | int | 调用方传入的业务参数。 |
| [Add](#add) | `fatMinY` | int | 调用方传入的业务参数。 |
| [Add](#add) | `fatMaxX` | int | 调用方传入的业务参数。 |
| [Add](#add) | `fatMaxY` | int | 调用方传入的业务参数。 |
| [Add](#add) | `anchorCell` | ushort | 调用方传入的业务参数。 |
| [LogOverflow](#logoverflow) | `count` | int | 数量、容量或边界参数。 |
| [LogOverflow](#logoverflow) | `capacity` | int | 数量、容量或边界参数。 |
| [LogOverflow](#logoverflow) | `packedShapeId` | int | 句柄或标识，用于定位存储记录。 |
| [Reset](#reset) | 无 | 无 | 无 |

### 内部引用

[AABB](AABB.md)

## Add

容量

- 签名:

```csharp
public void Add(int packedShapeId, int proxyKey, int fatMinX, int fatMinY, int fatMaxX, int fatMaxY, ushort anchorCell)
```

- 源码位置: [BroadPhase/BroadPhaseJobs.cs:65](../BroadPhase/BroadPhaseJobs.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `packedShapeId` | int | 句柄或标识，用于定位存储记录。 |
| `proxyKey` | int | 调用方传入的业务参数。 |
| `fatMinX` | int | 调用方传入的业务参数。 |
| `fatMinY` | int | 调用方传入的业务参数。 |
| `fatMaxX` | int | 调用方传入的业务参数。 |
| `fatMaxY` | int | 调用方传入的业务参数。 |
| `anchorCell` | ushort | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `int idx`.
2. 执行 `#if UNITY_EDITOR || DEVELOPMENT_BUILD`.
3. 如果满足 `idx >= Capacity`，进入条件分支。
4. 调用 `LogOverflow(...)`.
5. 执行 `Count--;`.
6. 返回 `void`.
7. 执行 `#endif`.
8. 更新 `PackedShapeIds[idx]`.
9. 更新 `ProxyKeys[idx]`.
10. 更新 `FatMinX[idx]`.
11. 更新 `FatMinY[idx]`.
12. 更新 `FatMaxX[idx]`.
13. 更新 `FatMaxY[idx]`.
14. 更新 `AnchorCells[idx]`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

## LogOverflow

- 签名:

```csharp
static void LogOverflow(int count, int capacity, int packedShapeId)
```

- 源码位置: [BroadPhase/BroadPhaseJobs.cs:99](../BroadPhase/BroadPhaseJobs.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `count` | int | 数量、容量或边界参数。 |
| `capacity` | int | 数量、容量或边界参数。 |
| `packedShapeId` | int | 句柄或标识，用于定位存储记录。 |

### 伪代码

1. 调用 `UnityEngine.Debug.LogError(...)`.
2. 更新 `$"[CellMovedList] OVERFLOW: Count`.
3. 更新 `$"packedShapeId`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

## Reset

- 签名:

```csharp
public void Reset()
```

- 源码位置: [BroadPhase/BroadPhaseJobs.cs:107](../BroadPhase/BroadPhaseJobs.cs)
- 返回值: 无返回值

### 入参

无

### 伪代码

1. 更新 `Count`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
