# EnlargeRequestBuffer

## 开头综述

- 类型: `struct`
- 命名空间: `CustomECS.Physics`
- 说明: BVHRefit 阶段的膨胀请求缓冲区。Phase R1 写入, Phase R2 消费。 帧间复用 (Reset 不 Free), 与 [PhysicsWorld](PhysicsWorld.md) 其他 TransientBuffer 生命周期一致。 设计为 per-Cell 分桶, Phase R2 可 per-Cell 并行消费。 对应文档: Docs/Modules/M02/[BVHRefitSystem](BVHRefitSystem.md).md §4.2 EnlargeRequestBuffer
- 源码位置:
  - [BroadPhase/BVHRefitJobs.cs:115](../BroadPhase/BVHRefitJobs.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `CellLists` | [CellEnlargeList](CellEnlargeList.md)* | 非托管指针字段，需由创建和释放逻辑维护生命周期。 |
| `CellCount` | int | per-Cell 请求列表 [CellCount] |
| `OverflowFlag` | int | Grid Cell 总数 |
| `_allocator` | Allocator | 全局溢出标志: 0 = 无溢出, 1 = 至少一个 Cell 的 EnlargeList 写满。 Phase R1 中 TryAppend 失败时原子设置; Complete()② 后主线程检查, 触发同帧扩容 + ForceRefit 全量重跑 R1→R2, 修复丢失的 MoveProxy。 |

### 方法参数总览

| 方法 | 参数 | 类型 | 注解 |
|---|---|---|---|
| [Create](#create) | `cellCount` | int | 数量、容量或边界参数。 |
| [Create](#create) | `capacityPerCell` | int | 数量、容量或边界参数。 |
| [Create](#create) | `allocator` | Allocator | 调用方传入的业务参数。 |
| [AppendEnlarge](#appendenlarge) | `cellIdx` | int | 句柄或标识，用于定位存储记录。 |
| [AppendEnlarge](#appendenlarge) | `packedShapeId` | int | 句柄或标识，用于定位存储记录。 |
| [AppendEnlarge](#appendenlarge) | `proxyKey` | int | 调用方传入的业务参数。 |
| [AppendEnlarge](#appendenlarge) | `fatMinX` | int | 调用方传入的业务参数。 |
| [AppendEnlarge](#appendenlarge) | `fatMinY` | int | 调用方传入的业务参数。 |
| [AppendEnlarge](#appendenlarge) | `fatMaxX` | int | 调用方传入的业务参数。 |
| [AppendEnlarge](#appendenlarge) | `fatMaxY` | int | 调用方传入的业务参数。 |
| [ResetAll](#resetall) | 无 | 无 | 无 |
| [GrowOverflowed](#growoverflowed) | 无 | 无 | 无 |
| [Dispose](#dispose) | 无 | 无 | 无 |

### 内部引用

[BVHRefitSystem](BVHRefitSystem.md), [CellEnlargeList](CellEnlargeList.md), [PhysicsWorld](PhysicsWorld.md)

## Create

- 签名:

```csharp
public static EnlargeRequestBuffer Create(int cellCount, int capacityPerCell, Allocator allocator)
```

- 源码位置: [BroadPhase/BVHRefitJobs.cs:130](../BroadPhase/BVHRefitJobs.cs)
- 返回值: `[EnlargeRequestBuffer](EnlargeRequestBuffer.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `cellCount` | int | 数量、容量或边界参数。 |
| `capacityPerCell` | int | 数量、容量或边界参数。 |
| `allocator` | Allocator | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `var result`.
2. 更新 `CellCount`.
3. 更新 `_allocator`.
4. 更新 `result.CellLists`.
5. 调用 `sizeof(...)`.
6. 循环处理 `for (int i = 0; i < cellCount; i++)`.
7. 更新 `int cap`.
8. 更新 `result.CellLists[i]`.
9. 更新 `PackedShapeIds`.
10. 更新 `ProxyKeys`.
11. 更新 `FatMinX`.
12. 更新 `FatMinY`.
13. 更新 `FatMaxX`.
14. 更新 `FatMaxY`.

### 代码注解

- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[CellEnlargeList](CellEnlargeList.md)

## AppendEnlarge

- 签名:

```csharp
public void AppendEnlarge(int cellIdx, int packedShapeId, int proxyKey, int fatMinX, int fatMinY, int fatMaxX, int fatMaxY)
```

- 源码位置: [BroadPhase/BVHRefitJobs.cs:168](../BroadPhase/BVHRefitJobs.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `cellIdx` | int | 句柄或标识，用于定位存储记录。 |
| `packedShapeId` | int | 句柄或标识，用于定位存储记录。 |
| `proxyKey` | int | 调用方传入的业务参数。 |
| `fatMinX` | int | 调用方传入的业务参数。 |
| `fatMinY` | int | 调用方传入的业务参数。 |
| `fatMaxX` | int | 调用方传入的业务参数。 |
| `fatMaxY` | int | 调用方传入的业务参数。 |

### 伪代码

1. 如果满足 `!CellLists[cellIdx].TryAppend(packedShapeId, proxyKey, fatMinX, fatMinY, fatMaxX, fatMaxY)`，进入条件分支。
2. 调用 `Interlocked.Exchange(...)`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句依赖其他方法或子系统完成实际工作。

## ResetAll

- 签名:

```csharp
public void ResetAll()
```

- 源码位置: [BroadPhase/BVHRefitJobs.cs:189](../BroadPhase/BVHRefitJobs.cs)
- 返回值: 无返回值

### 入参

无

### 伪代码

1. 更新 `OverflowFlag`.
2. 循环处理 `for (int i = 0; i < CellCount; i++)`.
3. 调用 `Reset(...)`.

### 代码注解

- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

## GrowOverflowed

- 签名:

```csharp
public void GrowOverflowed()
```

- 源码位置: [BroadPhase/BVHRefitJobs.cs:199](../BroadPhase/BVHRefitJobs.cs)
- 返回值: 无返回值

### 入参

无

### 伪代码

1. 循环处理 `for (int i = 0; i < CellCount; i++)`.
2. 更新 `ref var list`.
3. 如果满足 `list.Count <= list.Capacity`，进入条件分支。
4. 更新 `int newCap`.
5. 如果满足 `newCap < 16`，进入条件分支。
6. 调用 `UnsafeUtility.Free(...)`.
7. 调用 `UnsafeUtility.Free(...)`.
8. 调用 `UnsafeUtility.Free(...)`.
9. 调用 `UnsafeUtility.Free(...)`.
10. 调用 `UnsafeUtility.Free(...)`.
11. 调用 `UnsafeUtility.Free(...)`.
12. 更新 `list.PackedShapeIds`.
13. 更新 `list.ProxyKeys`.
14. 更新 `list.FatMinX`.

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

- 源码位置: [BroadPhase/BVHRefitJobs.cs:233](../BroadPhase/BVHRefitJobs.cs)
- 返回值: 无返回值

### 入参

无

### 伪代码

1. 循环处理 `for (int i = 0; i < CellCount; i++)`.
2. 更新 `ref var list`.
3. 如果满足 `list.PackedShapeIds != null) UnsafeUtility.Free(list.PackedShapeIds, _allocator`，进入条件分支。
4. 如果满足 `list.ProxyKeys != null) UnsafeUtility.Free(list.ProxyKeys, _allocator`，进入条件分支。
5. 如果满足 `list.FatMinX != null) UnsafeUtility.Free(list.FatMinX, _allocator`，进入条件分支。
6. 如果满足 `list.FatMinY != null) UnsafeUtility.Free(list.FatMinY, _allocator`，进入条件分支。
7. 如果满足 `list.FatMaxX != null) UnsafeUtility.Free(list.FatMaxX, _allocator`，进入条件分支。
8. 如果满足 `list.FatMaxY != null) UnsafeUtility.Free(list.FatMaxY, _allocator`，进入条件分支。
9. 如果满足 `CellLists != null) { UnsafeUtility.Free(CellLists, _allocator`，进入条件分支。
10. 更新 `CellCount`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
