# BroadPhasePairCache

## 开头综述

- 类型: `struct`
- 命名空间: `CustomECS.Physics`
- 说明: 值类型数据结构，通常用于 Burst/Job/ECS 热路径数据传递。
- 源码位置:
  - [BroadPhase/BroadPhasePairCache.cs:78](../BroadPhase/BroadPhasePairCache.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `CellPairs` | [CellBroadPhasePairList](CellBroadPhasePairList.md)* | 非托管指针字段，需由创建和释放逻辑维护生命周期。 |
| `CellCount` | int | 数据成员，供类型方法读取或更新。 |
| `InitialCapacityPerCell` | int | 数据成员，供类型方法读取或更新。 |
| `_allocator` | Allocator | 实例状态字段，由类内部方法读写。 |

### 方法参数总览

| 方法 | 参数 | 类型 | 注解 |
|---|---|---|---|
| [Create](#create) | `cellCount` | int | 数量、容量或边界参数。 |
| [Create](#create) | `initialCapacityPerCell` | int | 数量、容量或边界参数。 |
| [Create](#create) | `allocator` | Allocator | 调用方传入的业务参数。 |
| [ResetOverflowFlags](#resetoverflowflags) | 无 | 无 | 无 |
| [ClearAll](#clearall) | 无 | 无 | 无 |
| [HasAnyOverflow](#hasanyoverflow) | 无 | 无 | 无 |
| [ResizeOverflowed](#resizeoverflowed) | 无 | 无 | 无 |
| [Dispose](#dispose) | 无 | 无 | 无 |
| [AllocateList](#allocatelist) | `list` | [CellBroadPhasePairList](CellBroadPhasePairList.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [AllocateList](#allocatelist) | `capacity` | int | 数量、容量或边界参数。 |
| [AllocateList](#allocatelist) | `allocator` | Allocator | 调用方传入的业务参数。 |
| [ResizeList](#resizelist) | `list` | [CellBroadPhasePairList](CellBroadPhasePairList.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [ResizeList](#resizelist) | `newCapacity` | int | 数量、容量或边界参数。 |
| [ResizeList](#resizelist) | `allocator` | Allocator | 调用方传入的业务参数。 |
| [FreeList](#freelist) | `list` | [CellBroadPhasePairList](CellBroadPhasePairList.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [FreeList](#freelist) | `allocator` | Allocator | 调用方传入的业务参数。 |
| [FreePtr<T>](#freeptr-t) | `ptr` | T* | `ref` 参数，方法会直接读写调用方传入的值。 |
| [FreePtr<T>](#freeptr-t) | `allocator` | Allocator | 调用方传入的业务参数。 |

### 内部引用

[CellBroadPhasePairList](CellBroadPhasePairList.md)

## Create

- 签名:

```csharp
public static BroadPhasePairCache Create(int cellCount, int initialCapacityPerCell, Allocator allocator)
```

- 源码位置: [BroadPhase/BroadPhasePairCache.cs:84](../BroadPhase/BroadPhasePairCache.cs)
- 返回值: `[BroadPhasePairCache](BroadPhasePairCache.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `cellCount` | int | 数量、容量或边界参数。 |
| `initialCapacityPerCell` | int | 数量、容量或边界参数。 |
| `allocator` | Allocator | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `var result`.
2. 更新 `CellCount`.
3. 更新 `InitialCapacityPerCell`.
4. 更新 `_allocator`.
5. 更新 `result.CellPairs`.
6. 调用 `sizeof(...)`.
7. 调用 `UnsafeUtility.MemClear(...)`.
8. 循环处理 `for (int i = 0; i < cellCount; i++)`.
9. 调用 `AllocateList(...)`.
10. 返回 `result`.

### 代码注解

- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[CellBroadPhasePairList](CellBroadPhasePairList.md)

## ResetOverflowFlags

- 签名:

```csharp
public void ResetOverflowFlags()
```

- 源码位置: [BroadPhase/BroadPhasePairCache.cs:103](../BroadPhase/BroadPhasePairCache.cs)
- 返回值: 无返回值

### 入参

无

### 伪代码

1. 循环处理 `for (int i = 0; i < CellCount; i++)`.
2. 调用 `ResetOverflow(...)`.

### 代码注解

- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

## ClearAll

- 签名:

```csharp
public void ClearAll()
```

- 源码位置: [BroadPhase/BroadPhasePairCache.cs:109](../BroadPhase/BroadPhasePairCache.cs)
- 返回值: 无返回值

### 入参

无

### 伪代码

1. 循环处理 `for (int i = 0; i < CellCount; i++)`.
2. 调用 `Clear(...)`.

### 代码注解

- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

## HasAnyOverflow

- 签名:

```csharp
public bool HasAnyOverflow()
```

- 源码位置: [BroadPhase/BroadPhasePairCache.cs:115](../BroadPhase/BroadPhasePairCache.cs)
- 返回值: `bool`

### 入参

无

### 伪代码

1. 循环处理 `for (int i = 0; i < CellCount; i++)`.
2. 如果满足 `CellPairs[i].OverflowFlag != 0`，进入条件分支。
3. 返回 `true`.
4. 返回 `false`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

## ResizeOverflowed

- 签名:

```csharp
public void ResizeOverflowed()
```

- 源码位置: [BroadPhase/BroadPhasePairCache.cs:126](../BroadPhase/BroadPhasePairCache.cs)
- 返回值: 无返回值

### 入参

无

### 伪代码

1. 循环处理 `for (int i = 0; i < CellCount; i++)`.
2. 如果满足 `CellPairs[i].OverflowFlag == 0`，进入条件分支。
3. 执行 `continue;`.
4. 更新 `int newCapacity`.
5. 调用 `ResizeList(...)`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

## Dispose

- 签名:

```csharp
public void Dispose()
```

- 源码位置: [BroadPhase/BroadPhasePairCache.cs:138](../BroadPhase/BroadPhasePairCache.cs)
- 返回值: 无返回值

### 入参

无

### 伪代码

1. 如果满足 `CellPairs != null`，进入条件分支。
2. 循环处理 `for (int i = 0; i < CellCount; i++)`.
3. 调用 `FreeList(...)`.
4. 调用 `UnsafeUtility.Free(...)`.
5. 更新 `CellPairs`.
6. 更新 `CellCount`.
7. 更新 `InitialCapacityPerCell`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

## AllocateList

- 签名:

```csharp
static void AllocateList(ref CellBroadPhasePairList list, int capacity, Allocator allocator)
```

- 源码位置: [BroadPhase/BroadPhasePairCache.cs:153](../BroadPhase/BroadPhasePairCache.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `list` | ref [CellBroadPhasePairList](CellBroadPhasePairList.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| `capacity` | int | 数量、容量或边界参数。 |
| `allocator` | Allocator | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `list.PackedShapeIdA`.
2. 更新 `list.PackedShapeIdB`.
3. 更新 `list.AnchorCellA`.
4. 更新 `list.AnchorCellB`.
5. 更新 `list.PairTypes`.
6. 更新 `list.Count`.
7. 更新 `list.Capacity`.
8. 更新 `list.OverflowFlag`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[CellBroadPhasePairList](CellBroadPhasePairList.md)

## ResizeList

- 签名:

```csharp
static void ResizeList(ref CellBroadPhasePairList list, int newCapacity, Allocator allocator)
```

- 源码位置: [BroadPhase/BroadPhasePairCache.cs:165](../BroadPhase/BroadPhasePairCache.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `list` | ref [CellBroadPhasePairList](CellBroadPhasePairList.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| `newCapacity` | int | 数量、容量或边界参数。 |
| `allocator` | Allocator | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `newCapacity`.
2. 更新 `int* newA`.
3. 更新 `int* newB`.
4. 更新 `ushort* newAnchorA`.
5. 更新 `ushort* newAnchorB`.
6. 更新 `byte* newTypes`.
7. 如果满足 `list.Count > 0`，进入条件分支。
8. 调用 `UnsafeUtility.MemCpy(...)`.
9. 调用 `UnsafeUtility.MemCpy(...)`.
10. 调用 `UnsafeUtility.MemCpy(...)`.
11. 调用 `UnsafeUtility.MemCpy(...)`.
12. 调用 `UnsafeUtility.MemCpy(...)`.
13. 调用 `FreeList(...)`.
14. 更新 `list.PackedShapeIdA`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[CellBroadPhasePairList](CellBroadPhasePairList.md)

## FreeList

- 签名:

```csharp
static void FreeList(ref CellBroadPhasePairList list, Allocator allocator)
```

- 源码位置: [BroadPhase/BroadPhasePairCache.cs:195](../BroadPhase/BroadPhasePairCache.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `list` | ref [CellBroadPhasePairList](CellBroadPhasePairList.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| `allocator` | Allocator | 调用方传入的业务参数。 |

### 伪代码

1. 调用 `FreePtr(...)`.
2. 调用 `FreePtr(...)`.
3. 调用 `FreePtr(...)`.
4. 调用 `FreePtr(...)`.
5. 调用 `FreePtr(...)`.
6. 更新 `list.Count`.
7. 更新 `list.Capacity`.
8. 更新 `list.OverflowFlag`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[CellBroadPhasePairList](CellBroadPhasePairList.md)

## FreePtr<T>

- 签名:

```csharp
static void FreePtr<T>(ref T* ptr, Allocator allocator)
```

- 源码位置: [BroadPhase/BroadPhasePairCache.cs:208](../BroadPhase/BroadPhasePairCache.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `ptr` | ref T* | `ref` 参数，方法会直接读写调用方传入的值。 |
| `allocator` | Allocator | 调用方传入的业务参数。 |

### 伪代码

1. 如果满足 `ptr == null`，进入条件分支。
2. 调用 `UnsafeUtility.Free(...)`.
3. 更新 `ptr`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。
