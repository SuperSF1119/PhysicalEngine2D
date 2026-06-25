# JointTopology

## 开头综述

- 类型: `class`
- 命名空间: `CustomECS.Physics`
- 说明: 关节拓扑维护 (Body 边链表 + NoCollideBodyIds 连体抑制)。 功能: CreateJoint 链入 / DestroyJoint 摘除, 保证 [IslandGraph](IslandGraph.md) DFS 与 NarrowPhase ShouldCollideConnected 可遍历 joint 图。
- 源码位置:
  - [Joints/JointTopology.cs:22](../Joints/JointTopology.cs)

### 字段与属性概览

未检测到显式字段或属性。

### 方法参数总览

| 方法 | 参数 | 类型 | 注解 |
|---|---|---|---|
| [LinkJointEdges](#linkjointedges) | `bodyCold` | SideStoreBlock* | 调用方传入的业务参数。 |
| [LinkJointEdges](#linkjointedges) | `jointStore` | [JointStore](JointStore.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [LinkJointEdges](#linkjointedges) | `globalJointId` | int | 句柄或标识，用于定位存储记录。 |
| [LinkJointEdges](#linkjointedges) | `entityIndexA` | int | ECS 实体或实体索引，用于定位组件数据。 |
| [LinkJointEdges](#linkjointedges) | `entityIndexB` | int | ECS 实体或实体索引，用于定位组件数据。 |
| [UnlinkJointEdges](#unlinkjointedges) | `bodyCold` | SideStoreBlock* | 调用方传入的业务参数。 |
| [UnlinkJointEdges](#unlinkjointedges) | `jointStore` | [JointStore](JointStore.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [UnlinkJointEdges](#unlinkjointedges) | `globalJointId` | int | 句柄或标识，用于定位存储记录。 |
| [UnlinkJointEdges](#unlinkjointedges) | `entityIndexA` | int | ECS 实体或实体索引，用于定位组件数据。 |
| [UnlinkJointEdges](#unlinkjointedges) | `entityIndexB` | int | ECS 实体或实体索引，用于定位组件数据。 |
| [CanSuppressCollision](#cansuppresscollision) | `bodyCold` | SideStoreBlock* | 调用方传入的业务参数。 |
| [CanSuppressCollision](#cansuppresscollision) | `jointStore` | [JointStore](JointStore.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [CanSuppressCollision](#cansuppresscollision) | `entityA` | int | ECS 实体或实体索引，用于定位组件数据。 |
| [CanSuppressCollision](#cansuppresscollision) | `entityB` | int | ECS 实体或实体索引，用于定位组件数据。 |
| [ApplyNoCollidePair](#applynocollidepair) | `bodyCold` | SideStoreBlock* | 调用方传入的业务参数。 |
| [ApplyNoCollidePair](#applynocollidepair) | `jointStore` | [JointStore](JointStore.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [ApplyNoCollidePair](#applynocollidepair) | `entityA` | int | ECS 实体或实体索引，用于定位组件数据。 |
| [ApplyNoCollidePair](#applynocollidepair) | `entityB` | int | ECS 实体或实体索引，用于定位组件数据。 |
| [ApplyNoCollidePair](#applynocollidepair) | `collideConnected` | bool | 调用方传入的业务参数。 |
| [ClearNoCollidePair](#clearnocollidepair) | `bodyCold` | SideStoreBlock* | 调用方传入的业务参数。 |
| [ClearNoCollidePair](#clearnocollidepair) | `jointStore` | [JointStore](JointStore.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [ClearNoCollidePair](#clearnocollidepair) | `entityA` | int | ECS 实体或实体索引，用于定位组件数据。 |
| [ClearNoCollidePair](#clearnocollidepair) | `entityB` | int | ECS 实体或实体索引，用于定位组件数据。 |
| [HasNoCollideSlotOrPeer](#hasnocollideslotorpeer) | `bodyCold` | SideStoreBlock* | 调用方传入的业务参数。 |
| [HasNoCollideSlotOrPeer](#hasnocollideslotorpeer) | `selfEntity` | int | ECS 实体或实体索引，用于定位组件数据。 |
| [HasNoCollideSlotOrPeer](#hasnocollideslotorpeer) | `peerEntity` | int | ECS 实体或实体索引，用于定位组件数据。 |
| [TryAddNoCollideBodySlot](#tryaddnocollidebodyslot) | `bodyCold` | SideStoreBlock* | 调用方传入的业务参数。 |
| [TryAddNoCollideBodySlot](#tryaddnocollidebodyslot) | `selfEntity` | int | ECS 实体或实体索引，用于定位组件数据。 |
| [TryAddNoCollideBodySlot](#tryaddnocollidebodyslot) | `peerEntity` | int | ECS 实体或实体索引，用于定位组件数据。 |
| [RemoveNoCollideBodySlot](#removenocollidebodyslot) | `bodyCold` | SideStoreBlock* | 调用方传入的业务参数。 |
| [RemoveNoCollideBodySlot](#removenocollidebodyslot) | `selfEntity` | int | ECS 实体或实体索引，用于定位组件数据。 |
| [RemoveNoCollideBodySlot](#removenocollidebodyslot) | `peerEntity` | int | ECS 实体或实体索引，用于定位组件数据。 |
| [RemoveKeyFromBodyList](#removekeyfrombodylist) | `heads` | int* | 调用方传入的业务参数。 |
| [RemoveKeyFromBodyList](#removekeyfrombodylist) | `jcnt` | int* | 调用方传入的业务参数。 |
| [RemoveKeyFromBodyList](#removekeyfrombodylist) | `edgeNext` | int* | 调用方传入的业务参数。 |
| [RemoveKeyFromBodyList](#removekeyfrombodylist) | `globalJointId` | int | 句柄或标识，用于定位存储记录。 |
| [RemoveKeyFromBodyList](#removekeyfrombodylist) | `entity` | int | ECS 实体或实体索引，用于定位组件数据。 |
| [RemoveKeyFromBodyList](#removekeyfrombodylist) | `edgeSide` | int | 调用方传入的业务参数。 |

### 内部引用

[IslandGraph](IslandGraph.md), [JointStore](JointStore.md)

## LinkJointEdges

- 签名:

```csharp
public static void LinkJointEdges( SideStoreBlock* bodyCold, ref JointStore jointStore, int globalJointId, int entityIndexA, int entityIndexB)
```

- 源码位置: [Joints/JointTopology.cs:23](../Joints/JointTopology.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `bodyCold` | SideStoreBlock* | 调用方传入的业务参数。 |
| `jointStore` | ref [JointStore](JointStore.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| `globalJointId` | int | 句柄或标识，用于定位存储记录。 |
| `entityIndexA` | int | ECS 实体或实体索引，用于定位组件数据。 |
| `entityIndexB` | int | ECS 实体或实体索引，用于定位组件数据。 |

### 伪代码

1. 更新 `int* heads`.
2. 更新 `int* jcnt`.
3. 更新 `int* edgeNext`.
4. 如果满足 `entityIndexA > 0`，进入条件分支。
5. 更新 `int keyA`.
6. 更新 `int oldA`.
7. 更新 `edgeNext[globalJointId * 2 + 0]`.
8. 更新 `heads[entityIndexA]`.
9. 执行 `jcnt[entityIndexA]++;`.
10. 执行 `else`.
11. 更新 `edgeNext[globalJointId * 2 + 0]`.
12. 更新 `int keyB`.
13. 更新 `int oldB`.
14. 更新 `edgeNext[globalJointId * 2 + 1]`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[BodyColdFields](BodyColdFields.md), [JointGlobalFields](JointGlobalFields.md), [JointStore](JointStore.md)

## UnlinkJointEdges

- 签名:

```csharp
public static void UnlinkJointEdges( SideStoreBlock* bodyCold, ref JointStore jointStore, int globalJointId, int entityIndexA, int entityIndexB)
```

- 源码位置: [Joints/JointTopology.cs:65](../Joints/JointTopology.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `bodyCold` | SideStoreBlock* | 调用方传入的业务参数。 |
| `jointStore` | ref [JointStore](JointStore.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| `globalJointId` | int | 句柄或标识，用于定位存储记录。 |
| `entityIndexA` | int | ECS 实体或实体索引，用于定位组件数据。 |
| `entityIndexB` | int | ECS 实体或实体索引，用于定位组件数据。 |

### 伪代码

1. 更新 `int* heads`.
2. 更新 `int* jcnt`.
3. 更新 `int* edgeNext`.
4. 如果满足 `entityIndexA > 0`，进入条件分支。
5. 调用 `RemoveKeyFromBodyList(...)`.
6. 调用 `RemoveKeyFromBodyList(...)`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[BodyColdFields](BodyColdFields.md), [JointGlobalFields](JointGlobalFields.md), [JointStore](JointStore.md)

## CanSuppressCollision

- 签名:

```csharp
public static bool CanSuppressCollision(SideStoreBlock* bodyCold, ref JointStore jointStore, int entityA, int entityB)
```

- 源码位置: [Joints/JointTopology.cs:87](../Joints/JointTopology.cs)
- 返回值: `bool`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `bodyCold` | SideStoreBlock* | 调用方传入的业务参数。 |
| `jointStore` | ref [JointStore](JointStore.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| `entityA` | int | ECS 实体或实体索引，用于定位组件数据。 |
| `entityB` | int | ECS 实体或实体索引，用于定位组件数据。 |

### 伪代码

1. 如果满足 `JointStore.NoCollidePairExists(ref jointStore, entityA, entityB)`，进入条件分支。
2. 返回 `true`.
3. 如果满足 `!HasNoCollideSlotOrPeer(bodyCold, entityA, entityB)`，进入条件分支。
4. 返回 `false`.
5. 如果满足 `!HasNoCollideSlotOrPeer(bodyCold, entityB, entityA)`，进入条件分支。
6. 返回 `false`.
7. 返回 `true`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[JointStore](JointStore.md)

## ApplyNoCollidePair

- 签名:

```csharp
public static bool ApplyNoCollidePair(SideStoreBlock* bodyCold, ref JointStore jointStore, int entityA, int entityB, bool collideConnected)
```

- 源码位置: [Joints/JointTopology.cs:110](../Joints/JointTopology.cs)
- 返回值: `bool`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `bodyCold` | SideStoreBlock* | 调用方传入的业务参数。 |
| `jointStore` | ref [JointStore](JointStore.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| `entityA` | int | ECS 实体或实体索引，用于定位组件数据。 |
| `entityB` | int | ECS 实体或实体索引，用于定位组件数据。 |
| `collideConnected` | bool | 调用方传入的业务参数。 |

### 伪代码

1. 如果满足 `collideConnected`，进入条件分支。
2. 如果满足 `JointStore.NoCollidePairExists(ref jointStore, entityA, entityB)`，进入条件分支。
3. 调用 `JointStore.RegisterNoCollideSuppressPair(...)`.
4. 返回 `true`.
5. 如果满足 `!HasNoCollideSlotOrPeer(bodyCold, entityA, entityB) || !HasNoCollideSlotOrPeer(bodyCold, entityB, entityA)`，进入条件分支。
6. 返回 `false`.
7. 如果满足 `!JointStore.RegisterNoCollideSuppressPair(ref jointStore, entityA, entityB)`，进入条件分支。
8. 返回 `false`.
9. 调用 `TryAddNoCollideBodySlot(...)`.
10. 调用 `TryAddNoCollideBodySlot(...)`.
11. 返回 `true`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[JointStore](JointStore.md)

## ClearNoCollidePair

- 签名:

```csharp
public static void ClearNoCollidePair(SideStoreBlock* bodyCold, ref JointStore jointStore, int entityA, int entityB)
```

- 源码位置: [Joints/JointTopology.cs:139](../Joints/JointTopology.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `bodyCold` | SideStoreBlock* | 调用方传入的业务参数。 |
| `jointStore` | ref [JointStore](JointStore.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| `entityA` | int | ECS 实体或实体索引，用于定位组件数据。 |
| `entityB` | int | ECS 实体或实体索引，用于定位组件数据。 |

### 伪代码

1. 如果满足 `!JointStore.UnregisterNoCollideSuppressPair(ref jointStore, entityA, entityB)`，进入条件分支。
2. 返回 `void`.
3. 调用 `RemoveNoCollideBodySlot(...)`.
4. 调用 `RemoveNoCollideBodySlot(...)`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[JointStore](JointStore.md)

## HasNoCollideSlotOrPeer

- 签名:

```csharp
static bool HasNoCollideSlotOrPeer(SideStoreBlock* bodyCold, int selfEntity, int peerEntity)
```

- 源码位置: [Joints/JointTopology.cs:156](../Joints/JointTopology.cs)
- 返回值: `bool`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `bodyCold` | SideStoreBlock* | 调用方传入的业务参数。 |
| `selfEntity` | int | ECS 实体或实体索引，用于定位组件数据。 |
| `peerEntity` | int | ECS 实体或实体索引，用于定位组件数据。 |

### 伪代码

1. 更新 `byte* raw`.
2. 更新 `int* block`.
3. 更新 `bool hasPeer`.
4. 更新 `bool hasFree`.
5. 循环处理 `for (int i = 0; i < 4; i++)`.
6. 如果满足 `block[i] == peerEntity`，进入条件分支。
7. 更新 `hasPeer`.
8. 如果满足 `block[i] == -1`，进入条件分支。
9. 更新 `hasFree`.
10. 返回 `hasPeer || hasFree`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[BodyColdFields](BodyColdFields.md)

## TryAddNoCollideBodySlot

- 签名:

```csharp
static void TryAddNoCollideBodySlot(SideStoreBlock* bodyCold, int selfEntity, int peerEntity)
```

- 源码位置: [Joints/JointTopology.cs:180](../Joints/JointTopology.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `bodyCold` | SideStoreBlock* | 调用方传入的业务参数。 |
| `selfEntity` | int | ECS 实体或实体索引，用于定位组件数据。 |
| `peerEntity` | int | ECS 实体或实体索引，用于定位组件数据。 |

### 伪代码

1. 更新 `byte* raw`.
2. 更新 `int* block`.
3. 循环处理 `for (int i = 0; i < 4; i++)`.
4. 如果满足 `block[i] == peerEntity`，进入条件分支。
5. 返回 `void`.
6. 循环处理 `for (int i = 0; i < 4; i++)`.
7. 如果满足 `block[i] == -1`，进入条件分支。
8. 更新 `block[i]`.
9. 返回 `void`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[BodyColdFields](BodyColdFields.md)

## RemoveNoCollideBodySlot

- 签名:

```csharp
static void RemoveNoCollideBodySlot(SideStoreBlock* bodyCold, int selfEntity, int peerEntity)
```

- 源码位置: [Joints/JointTopology.cs:205](../Joints/JointTopology.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `bodyCold` | SideStoreBlock* | 调用方传入的业务参数。 |
| `selfEntity` | int | ECS 实体或实体索引，用于定位组件数据。 |
| `peerEntity` | int | ECS 实体或实体索引，用于定位组件数据。 |

### 伪代码

1. 更新 `byte* raw`.
2. 更新 `int* block`.
3. 循环处理 `for (int i = 0; i < 4; i++)`.
4. 如果满足 `block[i] == peerEntity`，进入条件分支。
5. 更新 `block[i]`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[BodyColdFields](BodyColdFields.md)

## RemoveKeyFromBodyList

- 签名:

```csharp
private static void RemoveKeyFromBodyList( int* heads, int* jcnt, int* edgeNext, int globalJointId, int entity, int edgeSide)
```

- 源码位置: [Joints/JointTopology.cs:222](../Joints/JointTopology.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `heads` | int* | 调用方传入的业务参数。 |
| `jcnt` | int* | 调用方传入的业务参数。 |
| `edgeNext` | int* | 调用方传入的业务参数。 |
| `globalJointId` | int | 句柄或标识，用于定位存储记录。 |
| `entity` | int | ECS 实体或实体索引，用于定位组件数据。 |
| `edgeSide` | int | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `int targetKey`.
2. 更新 `ref int head`.
3. 如果满足 `head == targetKey`，进入条件分支。
4. 更新 `int next`.
5. 更新 `head`.
6. 更新 `jcnt[entity]`.
7. 返回 `void`.
8. 更新 `int prevKey`.
9. 循环处理 `while (prevKey != -1)`.
10. 更新 `int prevJoint`.
11. 更新 `int prevEdge`.
12. 更新 `int nextKey`.
13. 如果满足 `nextKey == targetKey`，进入条件分支。
14. 更新 `edgeNext[prevJoint * 2 + prevEdge]`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。
