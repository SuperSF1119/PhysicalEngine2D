# ChunkRefitDirtyFlagsBuffer

## 开头综述

- 类型: `struct`
- 命名空间: `CustomECS.Physics`
- 说明: per-Chunk 位移标记容器。Scatter (#09) 和 [CCDJob](CCDJob.md) (#10) 写入, BVHRefit (#11) 读取。 帧开始时 memset 0。Scatter 中若 |deltaPos|² &gt; halfMarginSq 则 atomic OR 置 1。 BVHRefit Phase R1 中 flag==0 的 Chunk 整体跳过 (预期跳过 60-80%)。 对应文档: Docs/Modules/M02/[BVHRefitSystem](BVHRefitSystem.md).md §4.1 ChunkRefitDirtyFlags
- 源码位置:
  - [BroadPhase/BVHRefitJobs.cs:621](../BroadPhase/BVHRefitJobs.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `Flags` | int* | 非托管指针字段，需由创建和释放逻辑维护生命周期。 |
| `MaxChunkCount` | int | per-Chunk dirty 标记数组 [MaxChunkCount] |
| `HalfMarginSq` | long | 最大 Chunk 数量 |
| `_allocator` | Allocator | 阈值: (FatMargin / 2)² (Q31.32 [FP](FP.md) RawValue)。 若 Solver 位移 &gt; FatMargin/2, body 有较大概率超出 FatAABB。 |

### 方法参数总览

| 方法 | 参数 | 类型 | 注解 |
|---|---|---|---|
| [Create](#create) | `maxChunkCount` | int | 数量、容量或边界参数。 |
| [Create](#create) | `halfMarginSq` | long | 调用方传入的业务参数。 |
| [Create](#create) | `allocator` | Allocator | 调用方传入的业务参数。 |
| [ResizeIfNeeded](#resizeifneeded) | `requiredCount` | int | 数量、容量或边界参数。 |
| [ClearAll](#clearall) | 无 | 无 | 无 |
| [MarkDirty](#markdirty) | `chunkIndex` | int | 句柄或标识，用于定位存储记录。 |
| [Dispose](#dispose) | 无 | 无 | 无 |

### 内部引用

[BVHRefitSystem](BVHRefitSystem.md), [CCDJob](CCDJob.md), [FP](FP.md)

## Create

- 签名:

```csharp
public static ChunkRefitDirtyFlagsBuffer Create(int maxChunkCount, long halfMarginSq, Allocator allocator)
```

- 源码位置: [BroadPhase/BVHRefitJobs.cs:635](../BroadPhase/BVHRefitJobs.cs)
- 返回值: `[ChunkRefitDirtyFlagsBuffer](ChunkRefitDirtyFlagsBuffer.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `maxChunkCount` | int | 数量、容量或边界参数。 |
| `halfMarginSq` | long | 调用方传入的业务参数。 |
| `allocator` | Allocator | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `var result`.
2. 更新 `MaxChunkCount`.
3. 更新 `HalfMarginSq`.
4. 更新 `_allocator`.
5. 更新 `result.Flags`.
6. 调用 `UnsafeUtility.MemClear(...)`.
7. 返回 `result`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

## ResizeIfNeeded

- 签名:

```csharp
public void ResizeIfNeeded(int requiredCount)
```

- 源码位置: [BroadPhase/BVHRefitJobs.cs:655](../BroadPhase/BVHRefitJobs.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `requiredCount` | int | 数量、容量或边界参数。 |

### 伪代码

1. 如果满足 `requiredCount <= MaxChunkCount`，进入条件分支。
2. 更新 `int newCapacity`.
3. 更新 `int* newFlags`.
4. 调用 `sizeof(...)`.
5. 调用 `UnsafeUtility.MemClear(...)`.
6. 如果满足 `Flags != null`，进入条件分支。
7. 调用 `UnsafeUtility.Free(...)`.
8. 更新 `Flags`.
9. 更新 `MaxChunkCount`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

## ClearAll

- 签名:

```csharp
public void ClearAll()
```

- 源码位置: [BroadPhase/BVHRefitJobs.cs:674](../BroadPhase/BVHRefitJobs.cs)
- 返回值: 无返回值

### 入参

无

### 伪代码

1. 调用 `UnsafeUtility.MemClear(...)`.

### 代码注解

- 该语句依赖其他方法或子系统完成实际工作。

## MarkDirty

- 签名:

```csharp
public void MarkDirty(int chunkIndex)
```

- 源码位置: [BroadPhase/BVHRefitJobs.cs:682](../BroadPhase/BVHRefitJobs.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `chunkIndex` | int | 句柄或标识，用于定位存储记录。 |

### 伪代码

1. 执行 `int oldValue;`.
2. 执行 `int newValue;`.
3. 执行 `do`.
4. 更新 `oldValue`.
5. 更新 `newValue`.
6. 循环处理 `while (Interlocked.CompareExchange(ref Flags[chunkIndex], newValue, oldValue) != oldValue);`.

### 代码注解

- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

## Dispose

- 签名:

```csharp
public void Dispose()
```

- 源码位置: [BroadPhase/BVHRefitJobs.cs:699](../BroadPhase/BVHRefitJobs.cs)
- 返回值: 无返回值

### 入参

无

### 伪代码

1. 如果满足 `Flags != null) { UnsafeUtility.Free(Flags, _allocator`，进入条件分支。

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
