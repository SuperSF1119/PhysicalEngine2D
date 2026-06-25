# MergeContactsJob

## 开头综述

- 类型: `struct`
- 命名空间: `CustomECS.Physics`
- 说明: 合并所有 Cell 的碰撞输出到 [ContactStore](ContactStore.md)。单线程 IJob。 1. 遍历所有 Cell 的 [ContactCandidate](ContactCandidate.md)。 2. 用 PackedContactKey = (min(shapeA, shapeB) &lt;&lt; 32 | max(shapeA, shapeB)) 去重。 3. 已有 Contact → 更新 [Manifold](Manifold.md) + [DistanceCache](DistanceCache.md) + WarmStart 冲量匹配。 4. 新碰撞 → 创建 Contact ([Manifold](Manifold.md) + Cache + Material + [PairType](PairType.md))。 5. 跨 Cell 重复 → 跳过。 6. 本帧未出现的已有 Contact → 标记 NotTouching (延迟 1 帧后删除)。 对应文档: Docs/Modules/M02/NarrowPhaseJob.md §MergeContactsJob + §WarmStartMatchPoints
- 源码位置:
  - [NarrowPhase/MergeContactsJob.cs:33](../NarrowPhase/MergeContactsJob.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `CellOutputs` | [CellContactOutput](CellContactOutput.md)* | 非托管指针字段，需由创建和释放逻辑维护生命周期。 |
| `CellCount` | int | 所有 Cell 的碰撞输出 [CellCount] |
| `Store` | [ContactStore](ContactStore.md)* | Cell 总数 |
| `Islands` | [IslandStore](IslandStore.md)* | Contact 存储 (读写: ContactMap + Manifolds + Caches + ...) |
| `BodyCold` | SideStoreBlock* | [Island](Island.md) 存储 (读写: FindRoot + UnionIslands + LinkContact)。 功能: 新 contact 创建后触发 island union-find 标记 + 链入 island contact 链表。 |

### 方法参数总览

| 方法 | 参数 | 类型 | 注解 |
|---|---|---|---|
| [Execute](#execute) | 无 | 无 | 无 |
| [SweepStaleContactsWithTopology](#sweepstalecontactswithtopology) | 无 | 无 | 无 |
| [UnlinkFromBodyEdge](#unlinkfrombodyedge) | `contactIdx` | int | 句柄或标识，用于定位存储记录。 |
| [UnlinkFromBodyEdge](#unlinkfrombodyedge) | `edgeIndex` | int | 句柄或标识，用于定位存储记录。 |
| [UnlinkFromBodyEdge](#unlinkfrombodyedge) | `bodyIdx` | int | 句柄或标识，用于定位存储记录。 |
| [UnlinkFromBodyEdge](#unlinkfrombodyedge) | `headContactKeys` | int* | 调用方传入的业务参数。 |
| [UnlinkFromBodyEdge](#unlinkfrombodyedge) | `edgeNextKeys` | int* | 调用方传入的业务参数。 |
| [MergeCandidate](#mergecandidate) | `cand` | [ContactCandidate](ContactCandidate.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [LinkNewContactTopology](#linknewcontacttopology) | `contactIdx` | int | 句柄或标识，用于定位存储记录。 |
| [LinkNewContactTopology](#linknewcontacttopology) | `bodyEntityA` | int | ECS 实体或实体索引，用于定位组件数据。 |
| [LinkNewContactTopology](#linknewcontacttopology) | `bodyEntityB` | int | ECS 实体或实体索引，用于定位组件数据。 |
| [WarmStartMatchPoints](#warmstartmatchpoints) | `contactIdx` | int | 句柄或标识，用于定位存储记录。 |
| [WarmStartMatchPoints](#warmstartmatchpoints) | `newManifold` | [Manifold](Manifold.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |

### 内部引用

[CellContactOutput](CellContactOutput.md), [ContactCandidate](ContactCandidate.md), [ContactStore](ContactStore.md), [DistanceCache](DistanceCache.md), [Island](Island.md), [IslandStore](IslandStore.md), [Manifold](Manifold.md), [PairType](PairType.md)

## Execute

BodyCold SideStoreBlock (读写: HeadContactKey per-body 边链表头)。 功能: 新 contact 插入 bodyA/B 的 per-body contact 边链表。

- 签名:

```csharp
public void Execute()
```

- 源码位置: [NarrowPhase/MergeContactsJob.cs:55](../NarrowPhase/MergeContactsJob.cs)
- 返回值: 无返回值

### 入参

无

### 伪代码

1. 调用 `ClearFrameAliveFlags(...)`.
2. 循环处理 `for (int c = 0; c < CellCount; c++)`.
3. 更新 `ref var output`.
4. 循环处理 `for (int i = 0; i < output.Count; i++)`.
5. 更新 `ref var cand`.
6. 调用 `MergeCandidate(...)`.
7. 调用 `SweepStaleContactsWithTopology(...)`.

### 代码注解

- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[ContactStore](ContactStore.md)

## SweepStaleContactsWithTopology

- 签名:

```csharp
void SweepStaleContactsWithTopology()
```

- 源码位置: [NarrowPhase/MergeContactsJob.cs:82](../NarrowPhase/MergeContactsJob.cs)
- 返回值: 无返回值

### 入参

无

### 伪代码

1. 更新 `int* flags`.
2. 更新 `int capacity`.
3. 更新 `int* headContactKeys`.
4. 更新 `int* contactCounts`.
5. 更新 `int* edgeNextKeys`.
6. 更新 `int* edgeBodies`.
7. 更新 `int* islandPrevs`.
8. 更新 `int* islandNexts`.
9. 更新 `int* islandIdArr`.
10. 循环处理 `for (int i = 0; i < capacity; i++)`.
11. 更新 `int f`.
12. 如果满足 `(f & (int)ContactFlag.FrameAlive) != 0`，进入条件分支。
13. 更新 `bool wasTouching`.
14. 如果满足 `wasTouching`，进入条件分支。

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[BodyColdFields](BodyColdFields.md), [ContactFields](ContactFields.md), [ContactFlag](ContactFlag.md), [IslandConstants](IslandConstants.md), [Manifold](Manifold.md)

## UnlinkFromBodyEdge

- 签名:

```csharp
static void UnlinkFromBodyEdge(int contactIdx, int edgeIndex, int bodyIdx, int* headContactKeys, int* edgeNextKeys)
```

- 源码位置: [NarrowPhase/MergeContactsJob.cs:140](../NarrowPhase/MergeContactsJob.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `contactIdx` | int | 句柄或标识，用于定位存储记录。 |
| `edgeIndex` | int | 句柄或标识，用于定位存储记录。 |
| `bodyIdx` | int | 句柄或标识，用于定位存储记录。 |
| `headContactKeys` | int* | 调用方传入的业务参数。 |
| `edgeNextKeys` | int* | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `int targetKey`.
2. 更新 `int slotInEdge`.
3. 更新 `int nextOfRemoved`.
4. 如果满足 `headContactKeys[bodyIdx] == targetKey`，进入条件分支。
5. 更新 `headContactKeys[bodyIdx]`.
6. 更新 `edgeNextKeys[slotInEdge]`.
7. 返回 `void`.
8. 更新 `int currentKey`.
9. 循环处理 `while (currentKey != IslandConstants.NullIndex)`.
10. 更新 `int curContactIdx`.
11. 更新 `int curEdgeIdx`.
12. 更新 `int curSlot`.
13. 更新 `int nextKey`.
14. 如果满足 `nextKey == targetKey`，进入条件分支。

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[IslandConstants](IslandConstants.md)

## MergeCandidate

- 签名:

```csharp
void MergeCandidate(ref ContactCandidate cand)
```

- 源码位置: [NarrowPhase/MergeContactsJob.cs:188](../NarrowPhase/MergeContactsJob.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `cand` | ref [ContactCandidate](ContactCandidate.md) | `ref` 参数，方法会直接读写调用方传入的值。 |

### 伪代码

1. 更新 `int keyA`.
2. 更新 `int keyB`.
3. 更新 `long contactKey`.
4. 如果满足 `Store->TryFindContact(contactKey, out int existingIdx)`，进入条件分支。
5. 调用 `WarmStartMatchPoints(...)`.
6. 调用 `UpdateContactMeta(...)`.
7. 执行 `cand.MixedFriction, cand.MixedRestitution);`.
8. 调用 `SetFrameAlive(...)`.
9. 执行 `else`.
10. 更新 `int contactIdx`.
11. 调用 `LinkNewContactTopology(...)`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[ContactCandidate](ContactCandidate.md), [Manifold](Manifold.md)

## LinkNewContactTopology

- 签名:

```csharp
void LinkNewContactTopology(int contactIdx, int bodyEntityA, int bodyEntityB)
```

- 源码位置: [NarrowPhase/MergeContactsJob.cs:219](../NarrowPhase/MergeContactsJob.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `contactIdx` | int | 句柄或标识，用于定位存储记录。 |
| `bodyEntityA` | int | ECS 实体或实体索引，用于定位组件数据。 |
| `bodyEntityB` | int | ECS 实体或实体索引，用于定位组件数据。 |

### 伪代码

1. 更新 `int* headContactKeys`.
2. 更新 `int* edgeNextKeys`.
3. 更新 `int* contactCounts`.
4. 更新 `int contactKeyA`.
5. 更新 `edgeNextKeys[contactIdx * 2 + 0]`.
6. 更新 `headContactKeys[bodyEntityA]`.
7. 执行 `contactCounts[bodyEntityA]++;`.
8. 更新 `int contactKeyB`.
9. 更新 `edgeNextKeys[contactIdx * 2 + 1]`.
10. 更新 `headContactKeys[bodyEntityB]`.
11. 执行 `contactCounts[bodyEntityB]++;`.
12. 更新 `int* bodyIslandIds`.
13. 更新 `int islandA`.
14. 更新 `int islandB`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[BodyColdFields](BodyColdFields.md), [ContactFields](ContactFields.md), [Island](Island.md), [IslandConstants](IslandConstants.md)

## WarmStartMatchPoints

- 签名:

```csharp
void WarmStartMatchPoints(int contactIdx, in Manifold newManifold)
```

- 源码位置: [NarrowPhase/MergeContactsJob.cs:285](../NarrowPhase/MergeContactsJob.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `contactIdx` | int | 句柄或标识，用于定位存储记录。 |
| `newManifold` | in [Manifold](Manifold.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |

### 伪代码

1. 更新 `ref var oldManifold`.
2. 更新 `int oldCount`.
3. 如果满足 `oldCount == 0`，进入条件分支。
4. 更新 `oldManifold`.
5. 返回 `void`.
6. 更新 `var result`.
7. 循环处理 `for (int i = 0; i < result.PointCount; i++)`.
8. 调用 `ref(...)`.
9. 更新 `rp.NormalImpulse`.
10. 更新 `rp.TangentImpulse`.
11. 更新 `rp.MaxNormalImpulse`.
12. 更新 `rp.NormalVelocity`.
13. 更新 `rp.Persisted`.
14. 更新 `ushort newId`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[FP](FP.md), [Manifold](Manifold.md), [ManifoldPoint](ManifoldPoint.md)
