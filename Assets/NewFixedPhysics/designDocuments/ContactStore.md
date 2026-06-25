# ContactStore

## 开头综述

- 类型: `struct`
- 命名空间: `CustomECS.Physics`
- 说明: 接触存储容器 (对标 Box2D v3 ContactArray + ContactMap)。 FreeList 模式 SideStoreBlock 管理全部 Contact SoA 数据。 NarrowPhase [MergeContactsJob](MergeContactsJob.md) 创建/更新, Solver ConstraintPrepare 读取。 数据流: NarrowPhase → MergeContacts → ContactStore ← Prepare → [FPW4](FPW4.md) → Solve (不再回访)。
- 源码位置:
  - [Stores/ContactStore.cs:187](../Stores/ContactStore.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `Block` | SideStoreBlock | 集合或缓冲容器，用于保存运行期数据。 |
| `ContactMap` | NativeHashMap<long, int> | Contact SoA 数据块 (FreeList 模式)。 功能: 管理全部 Contact 记录的分配/释放/SoA 访问。字段布局见 。 |

### 方法参数总览

| 方法 | 参数 | 类型 | 注解 |
|---|---|---|---|
| [Create](#create) | `allocator` | ChunkAllocator* | 调用方传入的业务参数。 |
| [Create](#create) | `schema` | SideStoreSchema* | 调用方传入的业务参数。 |
| [Create](#create) | `initialCapacity` | int | 数量、容量或边界参数。 |
| [Dispose](#dispose) | 无 | 无 | 无 |
| [GetManifoldRef](#getmanifoldref) | `contactIdx` | int | 句柄或标识，用于定位存储记录。 |
| [GetCacheRef](#getcacheref) | `contactIdx` | int | 句柄或标识，用于定位存储记录。 |
| [TryGetCache](#trygetcache) | `packedShapeIdA` | int | 调用方传入的业务参数。 |
| [TryGetCache](#trygetcache) | `packedShapeIdB` | int | 调用方传入的业务参数。 |
| [ClearFrameAliveFlags](#clearframealiveflags) | 无 | 无 | 无 |
| [TryFindContact](#tryfindcontact) | `contactKey` | long | 调用方传入的业务参数。 |
| [TryFindContact](#tryfindcontact) | `index` | int | `out` 参数，方法会在返回前写入结果。 |
| [SetFrameAlive](#setframealive) | `contactIdx` | int | 句柄或标识，用于定位存储记录。 |
| [SetFrameAlive](#setframealive) | `alive` | bool | 调用方传入的业务参数。 |
| [UpdateContact](#updatecontact) | `contactIdx` | int | 句柄或标识，用于定位存储记录。 |
| [UpdateContact](#updatecontact) | `manifold` | [Manifold](Manifold.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [UpdateContact](#updatecontact) | `cache` | [DistanceCache](DistanceCache.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [UpdateContact](#updatecontact) | `mixedFriction` | long | 调用方传入的业务参数。 |
| [UpdateContact](#updatecontact) | `mixedRestitution` | long | 调用方传入的业务参数。 |
| [UpdateContactMeta](#updatecontactmeta) | `contactIdx` | int | 句柄或标识，用于定位存储记录。 |
| [UpdateContactMeta](#updatecontactmeta) | `cache` | [DistanceCache](DistanceCache.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [UpdateContactMeta](#updatecontactmeta) | `mixedFriction` | long | 调用方传入的业务参数。 |
| [UpdateContactMeta](#updatecontactmeta) | `mixedRestitution` | long | 调用方传入的业务参数。 |
| [CreateContact](#createcontact) | `contactKey` | long | 调用方传入的业务参数。 |
| [CreateContact](#createcontact) | `candidate` | [ContactCandidate](ContactCandidate.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [MapShapeFlagsToContactFlags](#mapshapeflagstocontactflags) | `flagsA` | byte | 调用方传入的业务参数。 |
| [MapShapeFlagsToContactFlags](#mapshapeflagstocontactflags) | `flagsB` | byte | 调用方传入的业务参数。 |
| [RemoveFromMap](#removefrommap) | `contactIdx` | int | 句柄或标识，用于定位存储记录。 |
| [FreeContact](#freecontact) | `contactIdx` | int | 句柄或标识，用于定位存储记录。 |
| [FreeContact](#freecontact) | `contactKey` | long | 调用方传入的业务参数。 |
| [FreeContact](#freecontact) | `contactIdx` | int | 句柄或标识，用于定位存储记录。 |
| [MakeContactKey](#makecontactkey) | `packedShapeIdA` | int | 调用方传入的业务参数。 |
| [MakeContactKey](#makecontactkey) | `packedShapeIdB` | int | 调用方传入的业务参数。 |

### 内部引用

[ContactCandidate](ContactCandidate.md), [DistanceCache](DistanceCache.md), [FPW4](FPW4.md), [Manifold](Manifold.md), [MergeContactsJob](MergeContactsJob.md), [NarrowPhasePerCellJob](NarrowPhasePerCellJob.md)

## Create

Contact 查找表。Key = PackedContactKey (long), Value = ContactStore 内索引。 PackedContactKey 编码: ((long)min(shapeA, shapeB) &lt;&lt; 32) | (uint)max(shapeA, shapeB)。 [NarrowPhasePerCellJob](NarrowPhasePerCellJob.md) 并发只读 (TryGetCache); [MergeContactsJob](MergeContactsJob.md) 单线程读写。

- 签名:

```csharp
public static ContactStore Create(ChunkAllocator* allocator, SideStoreSchema* schema, int initialCapacity)
```

- 源码位置: [Stores/ContactStore.cs:200](../Stores/ContactStore.cs)
- 返回值: `[ContactStore](ContactStore.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `allocator` | ChunkAllocator* | 调用方传入的业务参数。 |
| `schema` | SideStoreSchema* | 调用方传入的业务参数。 |
| `initialCapacity` | int | 数量、容量或边界参数。 |

### 伪代码

1. 更新 `var store`.
2. 更新 `Block`.
3. 更新 `ContactMap`.
4. 调用 `UnsafeUtility.MemSet(...)`.
5. 调用 `sizeof(...)`.
6. 调用 `UnsafeUtility.MemSet(...)`.
7. 调用 `sizeof(...)`.
8. 调用 `UnsafeUtility.MemSet(...)`.
9. 调用 `sizeof(...)`.
10. 调用 `UnsafeUtility.MemSet(...)`.
11. 调用 `sizeof(...)`.
12. 调用 `UnsafeUtility.MemSet(...)`.
13. 调用 `sizeof(...)`.
14. 调用 `UnsafeUtility.MemClear(...)`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[ContactFields](ContactFields.md), [Island](Island.md)

## Dispose

- 签名:

```csharp
public void Dispose()
```

- 源码位置: [Stores/ContactStore.cs:241](../Stores/ContactStore.cs)
- 返回值: 无返回值

### 入参

无

### 伪代码

1. 如果满足 `ContactMap.IsCreated) ContactMap.Dispose(`，进入条件分支。
2. 调用 `Block.Dispose(...)`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句依赖其他方法或子系统完成实际工作。

## GetManifoldRef

- 签名:

```csharp
public ref Manifold GetManifoldRef(int contactIdx)
```

- 源码位置: [Stores/ContactStore.cs:251](../Stores/ContactStore.cs)
- 返回值: `[Manifold](Manifold.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `contactIdx` | int | 句柄或标识，用于定位存储记录。 |

### 伪代码

1. 更新 `Manifold* manifolds`.
2. 返回 `ref manifolds[contactIdx]`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[ContactFields](ContactFields.md), [Manifold](Manifold.md)

## GetCacheRef

- 签名:

```csharp
public ref DistanceCache GetCacheRef(int contactIdx)
```

- 源码位置: [Stores/ContactStore.cs:268](../Stores/ContactStore.cs)
- 返回值: `[DistanceCache](DistanceCache.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `contactIdx` | int | 句柄或标识，用于定位存储记录。 |

### 伪代码

1. 更新 `DistanceCache* caches`.
2. 返回 `ref caches[contactIdx]`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[ContactFields](ContactFields.md), [DistanceCache](DistanceCache.md)

## TryGetCache

- 签名:

```csharp
public readonly DistanceCache TryGetCache(int packedShapeIdA, int packedShapeIdB)
```

- 源码位置: [Stores/ContactStore.cs:281](../Stores/ContactStore.cs)
- 返回值: `[DistanceCache](DistanceCache.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `packedShapeIdA` | int | 调用方传入的业务参数。 |
| `packedShapeIdB` | int | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `int keyA`.
2. 更新 `int keyB`.
3. 更新 `long key`.
4. 如果满足 `ContactMap.TryGetValue(key, out int contactIdx)`，进入条件分支。
5. 更新 `DistanceCache* caches`.
6. 返回 `caches[contactIdx]`.
7. 返回 `default`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[ContactFields](ContactFields.md), [DistanceCache](DistanceCache.md)

## ClearFrameAliveFlags

- 签名:

```csharp
public void ClearFrameAliveFlags()
```

- 源码位置: [Stores/ContactStore.cs:309](../Stores/ContactStore.cs)
- 返回值: 无返回值

### 入参

无

### 伪代码

1. 更新 `int* flags`.
2. 更新 `int capacity`.
3. 更新 `int mask`.
4. 循环处理 `for (int i = 0; i < capacity; i++)`.
5. 更新 `flags[i] &`.

### 代码注解

- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[ContactFields](ContactFields.md), [ContactFlag](ContactFlag.md)

## TryFindContact

- 签名:

```csharp
public bool TryFindContact(long contactKey, out int index)
```

- 源码位置: [Stores/ContactStore.cs:330](../Stores/ContactStore.cs)
- 返回值: `bool`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `contactKey` | long | 调用方传入的业务参数。 |
| `index` | out int | `out` 参数，方法会在返回前写入结果。 |

### 伪代码

1. 返回 `ContactMap.TryGetValue(contactKey, out index)`.

### 代码注解

- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

## SetFrameAlive

- 签名:

```csharp
public void SetFrameAlive(int contactIdx, bool alive)
```

- 源码位置: [Stores/ContactStore.cs:344](../Stores/ContactStore.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `contactIdx` | int | 句柄或标识，用于定位存储记录。 |
| `alive` | bool | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `int* flags`.
2. 如果满足 `alive`，进入条件分支。
3. 更新 `flags[contactIdx] |`.
4. 执行 `else`.
5. 更新 `flags[contactIdx] &`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[ContactFields](ContactFields.md), [ContactFlag](ContactFlag.md)

## UpdateContact

- 签名:

```csharp
public void UpdateContact(int contactIdx, in Manifold manifold, in DistanceCache cache, long mixedFriction, long mixedRestitution)
```

- 源码位置: [Stores/ContactStore.cs:360](../Stores/ContactStore.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `contactIdx` | int | 句柄或标识，用于定位存储记录。 |
| `manifold` | in [Manifold](Manifold.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `cache` | in [DistanceCache](DistanceCache.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `mixedFriction` | long | 调用方传入的业务参数。 |
| `mixedRestitution` | long | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `Manifold* manifolds`.
2. 更新 `manifolds[contactIdx]`.
3. 更新 `DistanceCache* caches`.
4. 更新 `caches[contactIdx]`.
5. 更新 `((long*)Block.GetArrayRaw(ContactFields.Friction))[contactIdx]`.
6. 更新 `((long*)Block.GetArrayRaw(ContactFields.Restitution))[contactIdx]`.
7. 更新 `int* flags`.
8. 更新 `bool wasTouching`.
9. 更新 `bool nowTouching`.
10. 如果满足 `nowTouching`，进入条件分支。
11. 更新 `flags[contactIdx] |`.
12. 执行 `else`.
13. 更新 `flags[contactIdx] &`.
14. 如果满足 `!wasTouching && nowTouching`，进入条件分支。

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[ContactFields](ContactFields.md), [ContactFlag](ContactFlag.md), [DistanceCache](DistanceCache.md), [Manifold](Manifold.md)

## UpdateContactMeta

- 签名:

```csharp
public void UpdateContactMeta(int contactIdx, in DistanceCache cache, long mixedFriction, long mixedRestitution)
```

- 源码位置: [Stores/ContactStore.cs:404](../Stores/ContactStore.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `contactIdx` | int | 句柄或标识，用于定位存储记录。 |
| `cache` | in [DistanceCache](DistanceCache.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `mixedFriction` | long | 调用方传入的业务参数。 |
| `mixedRestitution` | long | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `DistanceCache* caches`.
2. 更新 `caches[contactIdx]`.
3. 更新 `((long*)Block.GetArrayRaw(ContactFields.Friction))[contactIdx]`.
4. 更新 `((long*)Block.GetArrayRaw(ContactFields.Restitution))[contactIdx]`.
5. 更新 `Manifold* manifolds`.
6. 更新 `int pointCount`.
7. 更新 `int* flags`.
8. 更新 `bool wasTouching`.
9. 更新 `bool nowTouching`.
10. 如果满足 `nowTouching`，进入条件分支。
11. 更新 `flags[contactIdx] |`.
12. 执行 `else`.
13. 更新 `flags[contactIdx] &`.
14. 如果满足 `!wasTouching && nowTouching`，进入条件分支。

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[ContactFields](ContactFields.md), [ContactFlag](ContactFlag.md), [DistanceCache](DistanceCache.md), [Manifold](Manifold.md)

## CreateContact

- 签名:

```csharp
public int CreateContact(long contactKey, in ContactCandidate candidate)
```

- 源码位置: [Stores/ContactStore.cs:447](../Stores/ContactStore.cs)
- 返回值: `int`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `contactKey` | long | 调用方传入的业务参数。 |
| `candidate` | in [ContactCandidate](ContactCandidate.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |

### 伪代码

1. 更新 `int idx`.
2. 更新 `int* edgeBodies`.
3. 更新 `edgeBodies[idx * 2 + 0]`.
4. 更新 `edgeBodies[idx * 2 + 1]`.
5. 更新 `Manifold* manifolds`.
6. 更新 `manifolds[idx]`.
7. 更新 `((long*)Block.GetArrayRaw(ContactFields.Friction))[idx]`.
8. 更新 `((long*)Block.GetArrayRaw(ContactFields.Restitution))[idx]`.
9. 更新 `DistanceCache* caches`.
10. 更新 `caches[idx]`.
11. 更新 `int* flags`.
12. 更新 `int initFlags`.
13. 如果满足 `candidate.Manifold.PointCount > 0`，进入条件分支。
14. 更新 `initFlags |`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[ContactCandidate](ContactCandidate.md), [ContactFields](ContactFields.md), [ContactFlag](ContactFlag.md), [DistanceCache](DistanceCache.md), [Island](Island.md), [IslandConstants](IslandConstants.md), [IslandSystem](IslandSystem.md), [Manifold](Manifold.md), [ShapeBPFlags](ShapeBPFlags.md), [ShapeHandle](ShapeHandle.md)

## MapShapeFlagsToContactFlags

- 签名:

```csharp
private static int MapShapeFlagsToContactFlags(byte flagsA, byte flagsB)
```

- 源码位置: [Stores/ContactStore.cs:513](../Stores/ContactStore.cs)
- 返回值: `int`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `flagsA` | byte | 调用方传入的业务参数。 |
| `flagsB` | byte | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `int combined`.
2. 更新 `int result`.
3. 如果满足 `(combined & (int)ShapeBPFlags.EnableContactEvents) != 0`，进入条件分支。
4. 更新 `result |`.
5. 如果满足 `(combined & (int)ShapeBPFlags.EnableHitEvents) != 0`，进入条件分支。
6. 更新 `result |`.
7. 如果满足 `(combined & (int)ShapeBPFlags.EnablePreSolveEvents) != 0`，进入条件分支。
8. 更新 `result |`.
9. 返回 `result`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[ContactFlag](ContactFlag.md), [ShapeBPFlags](ShapeBPFlags.md)

## RemoveFromMap

- 签名:

```csharp
public void RemoveFromMap(int contactIdx)
```

- 源码位置: [Stores/ContactStore.cs:544](../Stores/ContactStore.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `contactIdx` | int | 句柄或标识，用于定位存储记录。 |

### 伪代码

1. 更新 `long key`.
2. 调用 `ContactMap.Remove(...)`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[ContactFields](ContactFields.md)

## FreeContact

- 签名:

```csharp
public void FreeContact(int contactIdx, long contactKey)
```

- 源码位置: [Stores/ContactStore.cs:564](../Stores/ContactStore.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `contactIdx` | int | 句柄或标识，用于定位存储记录。 |
| `contactKey` | long | 调用方传入的业务参数。 |

### 伪代码

1. 调用 `ContactMap.Remove(...)`.
2. 更新 `int* flags`.
3. 更新 `flags[contactIdx]`.
4. 调用 `Block.Free(...)`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[ContactFields](ContactFields.md)

## FreeContact

- 签名:

```csharp
public void FreeContact(int contactIdx)
```

- 源码位置: [Stores/ContactStore.cs:578](../Stores/ContactStore.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `contactIdx` | int | 句柄或标识，用于定位存储记录。 |

### 伪代码

1. 调用 `RemoveFromMap(...)`.
2. 更新 `int* flags`.
3. 更新 `flags[contactIdx]`.
4. 调用 `Block.Free(...)`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[ContactFields](ContactFields.md)

## MakeContactKey

- 签名:

```csharp
public static long MakeContactKey(int packedShapeIdA, int packedShapeIdB)
```

- 源码位置: [Stores/ContactStore.cs:592](../Stores/ContactStore.cs)
- 返回值: `long`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `packedShapeIdA` | int | 调用方传入的业务参数。 |
| `packedShapeIdB` | int | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `int keyA`.
2. 更新 `int keyB`.
3. 返回 `((long)keyA << 32) | (uint)keyB`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。
