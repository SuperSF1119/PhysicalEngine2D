# CellEnlargeList

## 开头综述

- 类型: `struct`
- 命名空间: `CustomECS.Physics`
- 说明: 单个 Cell 的 BVH 膨胀请求列表 (append-only, atomic Count)。 Phase R1 [EnlargeCheckJob](EnlargeCheckJob.md) 写入, Phase R2 [BVHEnlargeJob](BVHEnlargeJob.md) 消费。 SoA 布局: PackedShapeId + ProxyKey + FatAABB 四边界。 每条请求 = 4B(id) + 4B(proxyKey) + 16B([AABB](AABB.md)) = 24B。 对应文档: Docs/Modules/M02/[BVHRefitSystem](BVHRefitSystem.md).md §4.2 CellEnlargeList
- 源码位置:
  - [BroadPhase/BVHRefitJobs.cs:39](../BroadPhase/BVHRefitJobs.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `PackedShapeIds` | int* | 非托管指针字段，需由创建和释放逻辑维护生命周期。 |
| `ProxyKeys` | int* | 需要 MoveProxy 的 Shape 标识 [Capacity] |
| `FatMinX` | int* | BVH ProxyKey [Capacity]: 该 Shape 在此 Cell 的 BVH proxy 索引。 由 Phase R1 从 [CellTrackerStore](CellTrackerStore.md) 读取, Phase R2 直接使用, 无需回查。 |
| `FatMinY` | int* | 新 FatAABB MinX [Capacity] (Q16.16 int32) |
| `FatMaxX` | int* | 新 FatAABB MinY [Capacity] (Q16.16) |
| `FatMaxY` | int* | 新 FatAABB MaxX [Capacity] (Q16.16) |
| `Count` | int | 新 FatAABB MaxY [Capacity] (Q16.16) |
| `Capacity` | int | 当前请求数 (Phase R1 atomic 写; 溢出时可能 > Capacity) |
| `SafeCount` | int | 预分配容量 |

### 方法参数总览

| 方法 | 参数 | 类型 | 注解 |
|---|---|---|---|
| [TryAppend](#tryappend) | `packedShapeId` | int | 句柄或标识，用于定位存储记录。 |
| [TryAppend](#tryappend) | `proxyKey` | int | 调用方传入的业务参数。 |
| [TryAppend](#tryappend) | `fatMinX` | int | 调用方传入的业务参数。 |
| [TryAppend](#tryappend) | `fatMinY` | int | 调用方传入的业务参数。 |
| [TryAppend](#tryappend) | `fatMaxX` | int | 调用方传入的业务参数。 |
| [TryAppend](#tryappend) | `fatMaxY` | int | 调用方传入的业务参数。 |
| [Reset](#reset) | 无 | 无 | 无 |

### 内部引用

[AABB](AABB.md), [BVHEnlargeJob](BVHEnlargeJob.md), [BVHRefitSystem](BVHRefitSystem.md), [CellTrackerStore](CellTrackerStore.md), [EnlargeCheckJob](EnlargeCheckJob.md)

## TryAppend

- 签名:

```csharp
public bool TryAppend(int packedShapeId, int proxyKey, int fatMinX, int fatMinY, int fatMaxX, int fatMaxY)
```

- 源码位置: [BroadPhase/BVHRefitJobs.cs:73](../BroadPhase/BVHRefitJobs.cs)
- 返回值: `bool`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `packedShapeId` | int | 句柄或标识，用于定位存储记录。 |
| `proxyKey` | int | 调用方传入的业务参数。 |
| `fatMinX` | int | 调用方传入的业务参数。 |
| `fatMinY` | int | 调用方传入的业务参数。 |
| `fatMaxX` | int | 调用方传入的业务参数。 |
| `fatMaxY` | int | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `int idx`.
2. 如果满足 `idx >= Capacity`，进入条件分支。
3. 返回 `false`.
4. 更新 `PackedShapeIds[idx]`.
5. 更新 `ProxyKeys[idx]`.
6. 更新 `FatMinX[idx]`.
7. 更新 `FatMinY[idx]`.
8. 更新 `FatMaxX[idx]`.
9. 更新 `FatMaxY[idx]`.
10. 返回 `true`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

## Reset

- 签名:

```csharp
public void Reset()
```

- 源码位置: [BroadPhase/BVHRefitJobs.cs:95](../BroadPhase/BVHRefitJobs.cs)
- 返回值: 无返回值

### 入参

无

### 伪代码

1. 更新 `Count`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
