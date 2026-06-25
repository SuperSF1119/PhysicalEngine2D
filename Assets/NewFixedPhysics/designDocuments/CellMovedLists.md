# CellMovedLists

## 开头综述

- 类型: `struct`
- 命名空间: `CustomECS.Physics`
- 说明: [CellMovedList](CellMovedList.md) 数组的全局容器。管理所有 Cell 的 MovedList 分配/释放。 对应文档: Docs/Modules/M02/BroadPhaseJobs.md §Phase A
- 源码位置:
  - [BroadPhase/BroadPhaseJobs.cs:123](../BroadPhase/BroadPhaseJobs.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `Lists` | [CellMovedList](CellMovedList.md)* | 非托管指针字段，需由创建和释放逻辑维护生命周期。 |
| `CellCount` | int | per-Cell MovedList 数组 [CellCount] |
| `_allocator` | Allocator | Cell 总数 |

### 方法参数总览

| 方法 | 参数 | 类型 | 注解 |
|---|---|---|---|
| [Create](#create) | `cellCount` | int | 数量、容量或边界参数。 |
| [Create](#create) | `capacityPerCell` | int | 数量、容量或边界参数。 |
| [Create](#create) | `allocator` | Allocator | 调用方传入的业务参数。 |
| [ResetAll](#resetall) | 无 | 无 | 无 |
| [EnsureCapacity](#ensurecapacity) | `cellIdx` | int | 句柄或标识，用于定位存储记录。 |
| [EnsureCapacity](#ensurecapacity) | `requiredCapacity` | int | 数量、容量或边界参数。 |
| [Dispose](#dispose) | 无 | 无 | 无 |

### 内部引用

[CellMovedList](CellMovedList.md)

## Create

- 签名:

```csharp
public static CellMovedLists Create(int cellCount, int capacityPerCell, Allocator allocator)
```

- 源码位置: [BroadPhase/BroadPhaseJobs.cs:131](../BroadPhase/BroadPhaseJobs.cs)
- 返回值: `[CellMovedLists](CellMovedLists.md)`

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
4. 更新 `result.Lists`.
5. 调用 `sizeof(...)`.
6. 循环处理 `for (int i = 0; i < cellCount; i++)`.
7. 更新 `result.Lists[i]`.
8. 更新 `PackedShapeIds`.
9. 更新 `ProxyKeys`.
10. 更新 `FatMinX`.
11. 更新 `FatMinY`.
12. 更新 `FatMaxX`.
13. 更新 `FatMaxY`.
14. 更新 `AnchorCells`.

### 代码注解

- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[CellMovedList](CellMovedList.md)

## ResetAll

- 签名:

```csharp
public void ResetAll()
```

- 源码位置: [BroadPhase/BroadPhaseJobs.cs:169](../BroadPhase/BroadPhaseJobs.cs)
- 返回值: 无返回值

### 入参

无

### 伪代码

1. 循环处理 `for (int i = 0; i < CellCount; i++)`.
2. 调用 `Reset(...)`.

### 代码注解

- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

## EnsureCapacity

- 签名:

```csharp
public void EnsureCapacity(int cellIdx, int requiredCapacity)
```

- 源码位置: [BroadPhase/BroadPhaseJobs.cs:178](../BroadPhase/BroadPhaseJobs.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `cellIdx` | int | 句柄或标识，用于定位存储记录。 |
| `requiredCapacity` | int | 数量、容量或边界参数。 |

### 伪代码

1. 更新 `ref var list`.
2. 如果满足 `list.Capacity >= requiredCapacity`，进入条件分支。
3. 如果满足 `list.PackedShapeIds != null) UnsafeUtility.Free(list.PackedShapeIds, _allocator`，进入条件分支。
4. 如果满足 `list.ProxyKeys != null) UnsafeUtility.Free(list.ProxyKeys, _allocator`，进入条件分支。
5. 如果满足 `list.FatMinX != null) UnsafeUtility.Free(list.FatMinX, _allocator`，进入条件分支。
6. 如果满足 `list.FatMinY != null) UnsafeUtility.Free(list.FatMinY, _allocator`，进入条件分支。
7. 如果满足 `list.FatMaxX != null) UnsafeUtility.Free(list.FatMaxX, _allocator`，进入条件分支。
8. 如果满足 `list.FatMaxY != null) UnsafeUtility.Free(list.FatMaxY, _allocator`，进入条件分支。
9. 如果满足 `list.AnchorCells != null) UnsafeUtility.Free(list.AnchorCells, _allocator`，进入条件分支。
10. 更新 `int cap`.
11. 更新 `list.PackedShapeIds`.
12. 更新 `list.ProxyKeys`.
13. 更新 `list.FatMinX`.
14. 更新 `list.FatMinY`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

## Dispose

- 签名:

```csharp
public void Dispose()
```

- 源码位置: [BroadPhase/BroadPhaseJobs.cs:210](../BroadPhase/BroadPhaseJobs.cs)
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
9. 如果满足 `list.AnchorCells != null) UnsafeUtility.Free(list.AnchorCells, _allocator`，进入条件分支。
10. 如果满足 `Lists != null) { UnsafeUtility.Free(Lists, _allocator`，进入条件分支。
11. 更新 `CellCount`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
