# IslandConstraintGraph

## 开头综述

- 类型: `struct`
- 命名空间: `CustomECS.Physics`
- 说明: Per-[Island](Island.md) 约束图着色。每个 awake island 持有一个实例。 11 个正式颜色 + 1 个溢出桶 (MaxColorCount=12, OverflowIndex=11)。 1-based 索引约定: [BitSet](BitSet.md) 使用 1-based island-local body 索引。 调用者必须传入: localIndex = SimIndex - SimStartIndex + 1 (real body), localIndex = 0 (static body / NullSimIndex)。 [BitSet](BitSet.md) 容量 = SimBodyCount + 1, 确保 island 第一个真实 body (localIndex=1) 被正确追踪。 颜色数由 island 内最大 body 度数决定, 典型 2-5 (vs 全局 8+)。 [Island](Island.md) 间无共享 body, 着色完全独立, 可并行构建。
- 源码位置:
  - [Solver/IslandConstraintGraph.cs:440](../Solver/IslandConstraintGraph.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `MaxColorCount` | int | 数据成员，供类型方法读取或更新。 |
| `OverflowIndex` | int | 最大颜色数 (含溢出桶)。 |
| `StaticSentinel` | int | 溢出桶索引 (超过 11 色的约束进入此桶, 标量串行求解)。 |
| `Colors` | [GraphColor](GraphColor.md)* | 非托管指针字段，需由创建和释放逻辑维护生命周期。 |
| `ActiveColorCount` | int | 每色的数据 (约束列表 + body 占用位集) [MaxColorCount]。 功能: 正式颜色 [0..10] 有 BodySet + SIMD 约束; 溢出 [11] 无 BodySet + 标量约束。 |
| `JointCompactTemp` | NativeList<int> | 该 island 实际使用的颜色数 (≤11, 由着色过程确定, 不含溢出桶)。 TGS 循环按 [0..ActiveColorCount) 遍历, 然后处理 overflow。 |

### 方法参数总览

| 方法 | 参数 | 类型 | 注解 |
|---|---|---|---|
| [ToLocalColorIndex](#tolocalcolorindex) | `simIndex` | int | 句柄或标识，用于定位存储记录。 |
| [ToLocalColorIndex](#tolocalcolorindex) | `simStartIndex` | int | 句柄或标识，用于定位存储记录。 |
| [Create](#create) | `islandBodyCount` | int | 数量、容量或边界参数。 |
| [Create](#create) | `constraintEstimate` | int | 调用方传入的业务参数。 |
| [PrepareColoring](#preparecoloring) | `islandBodyCount` | int | 数量、容量或边界参数。 |
| [AssignContactColor](#assigncontactcolor) | `localBodyIndexA` | int | 句柄或标识，用于定位存储记录。 |
| [AssignContactColor](#assigncontactcolor) | `localBodyIndexB` | int | 句柄或标识，用于定位存储记录。 |
| [AssignContactColor](#assigncontactcolor) | `contactId` | int | 句柄或标识，用于定位存储记录。 |
| [AssignJointColor](#assignjointcolor) | `localBodyIndexA` | int | 句柄或标识，用于定位存储记录。 |
| [AssignJointColor](#assignjointcolor) | `localBodyIndexB` | int | 句柄或标识，用于定位存储记录。 |
| [AssignJointColor](#assignjointcolor) | `jointType` | [JointType](JointType.md) | 调用方传入的业务参数。 |
| [AssignJointColor](#assignjointcolor) | `poolLocalIndex` | int | 句柄或标识，用于定位存储记录。 |
| [CompactAllJoints](#compactalljoints) | 无 | 无 | 无 |
| [Dispose](#dispose) | 无 | 无 | 无 |

### 内部引用

[BitSet](BitSet.md), [GraphColor](GraphColor.md), [Island](Island.md), [JointType](JointType.md)

## ToLocalColorIndex

Static body 在图着色中的 local index (不参与占用标记)。 调用者: 若 SimIndex == NullSimIndex (0), 传入此值。

- 签名:

```csharp
public static int ToLocalColorIndex(int simIndex, int simStartIndex)
```

- 源码位置: [Solver/IslandConstraintGraph.cs:450](../Solver/IslandConstraintGraph.cs)
- 返回值: `int`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `simIndex` | int | 句柄或标识，用于定位存储记录。 |
| `simStartIndex` | int | 句柄或标识，用于定位存储记录。 |

### 伪代码

1. 返回 `simIndex == BodyStateSoA.NullSimIndex`.
2. 执行 `? StaticSentinel`.
3. 执行 `: simIndex - simStartIndex + 1;`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[BodyStateSoA](BodyStateSoA.md)

## Create

Joint CompactByType 共享 temp buffer (graph 级复用, 跨颜色共享)。 避免 CompactByType 使用 stackalloc int[len] 导致 joint-heavy island 栈溢出。 功能: CompactAllJoints 内部传递给每个颜色的 CompactByType, 容量自动增长。

- 签名:

```csharp
public static IslandConstraintGraph Create(int islandBodyCount, int constraintEstimate)
```

- 源码位置: [Solver/IslandConstraintGraph.cs:481](../Solver/IslandConstraintGraph.cs)
- 返回值: `[IslandConstraintGraph](IslandConstraintGraph.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `islandBodyCount` | int | 数量、容量或边界参数。 |
| `constraintEstimate` | int | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `var graph`.
2. 更新 `int bytes`.
3. 更新 `graph.Colors`.
4. 调用 `UnsafeUtility.MemClear(...)`.
5. 更新 `int bitCapacity`.
6. 更新 `int perColorEstimate`.
7. 循环处理 `for (int i = 0; i < OverflowIndex; i++)`.
8. 更新 `graph.Colors[i]`.
9. 更新 `graph.Colors[OverflowIndex]`.
10. 更新 `graph.ActiveColorCount`.
11. 更新 `graph.JointCompactTemp`.
12. 返回 `graph`.

### 代码注解

- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[GraphColor](GraphColor.md)

## PrepareColoring

- 签名:

```csharp
public void PrepareColoring(int islandBodyCount)
```

- 源码位置: [Solver/IslandConstraintGraph.cs:510](../Solver/IslandConstraintGraph.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `islandBodyCount` | int | 数量、容量或边界参数。 |

### 伪代码

1. 更新 `int bitCapacity`.
2. 循环处理 `for (int i = 0; i < OverflowIndex; i++)`.
3. 调用 `BodySet.Resize(...)`.
4. 调用 `ContactIndices.Clear(...)`.
5. 调用 `Joints.Clear(...)`.
6. 如果满足 `Colors[i].JointWorkItems.IsCreated`，进入条件分支。
7. 调用 `JointWorkItems.Clear(...)`.
8. 如果满足 `Colors[i].ContactConstraints.IsCreated`，进入条件分支。
9. 调用 `ContactConstraints.Clear(...)`.
10. 如果满足 `Colors[i].JointConstraints.IsCreated`，进入条件分支。
11. 调用 `JointConstraints.Clear(...)`.
12. 调用 `ContactIndices.Clear(...)`.
13. 调用 `Joints.Clear(...)`.
14. 如果满足 `Colors[OverflowIndex].JointWorkItems.IsCreated`，进入条件分支。

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

## AssignContactColor

- 签名:

```csharp
public int AssignContactColor(int localBodyIndexA, int localBodyIndexB, int contactId)
```

- 源码位置: [Solver/IslandConstraintGraph.cs:543](../Solver/IslandConstraintGraph.cs)
- 返回值: `int`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `localBodyIndexA` | int | 句柄或标识，用于定位存储记录。 |
| `localBodyIndexB` | int | 句柄或标识，用于定位存储记录。 |
| `contactId` | int | 句柄或标识，用于定位存储记录。 |

### 伪代码

1. 循环处理 `for (int c = 0; c < OverflowIndex; c++)`.
2. 更新 `ref GraphColor color`.
3. 更新 `bool conflictA`.
4. 更新 `bool conflictB`.
5. 如果满足 `!conflictA && !conflictB`，进入条件分支。
6. 如果满足 `localBodyIndexA > 0) color.BodySet.Set(localBodyIndexA`，进入条件分支。
7. 如果满足 `localBodyIndexB > 0) color.BodySet.Set(localBodyIndexB`，进入条件分支。
8. 调用 `color.ContactIndices.Add(...)`.
9. 如果满足 `c >= ActiveColorCount`，进入条件分支。
10. 更新 `ActiveColorCount`.
11. 返回 `c`.
12. 调用 `ContactIndices.Add(...)`.
13. 返回 `OverflowIndex`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[GraphColor](GraphColor.md)

## AssignJointColor

- 签名:

```csharp
public int AssignJointColor(int localBodyIndexA, int localBodyIndexB, JointType jointType, int poolLocalIndex)
```

- 源码位置: [Solver/IslandConstraintGraph.cs:582](../Solver/IslandConstraintGraph.cs)
- 返回值: `int`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `localBodyIndexA` | int | 句柄或标识，用于定位存储记录。 |
| `localBodyIndexB` | int | 句柄或标识，用于定位存储记录。 |
| `jointType` | [JointType](JointType.md) | 调用方传入的业务参数。 |
| `poolLocalIndex` | int | 句柄或标识，用于定位存储记录。 |

### 伪代码

1. 循环处理 `for (int c = 0; c < OverflowIndex; c++)`.
2. 更新 `ref GraphColor color`.
3. 更新 `bool conflictA`.
4. 更新 `bool conflictB`.
5. 如果满足 `!conflictA && !conflictB`，进入条件分支。
6. 如果满足 `localBodyIndexA > 0) color.BodySet.Set(localBodyIndexA`，进入条件分支。
7. 如果满足 `localBodyIndexB > 0) color.BodySet.Set(localBodyIndexB`，进入条件分支。
8. 调用 `color.Joints.AddJointUnsorted(...)`.
9. 如果满足 `c >= ActiveColorCount`，进入条件分支。
10. 更新 `ActiveColorCount`.
11. 返回 `c`.
12. 调用 `Joints.AddJointUnsorted(...)`.
13. 返回 `OverflowIndex`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[GraphColor](GraphColor.md), [JointType](JointType.md)

## CompactAllJoints

- 签名:

```csharp
public void CompactAllJoints()
```

- 源码位置: [Solver/IslandConstraintGraph.cs:624](../Solver/IslandConstraintGraph.cs)
- 返回值: 无返回值

### 入参

无

### 伪代码

1. 循环处理 `for (int i = 0; i < MaxColorCount; i++)`.
2. 如果满足 `Colors[i].Joints.Count > 0`，进入条件分支。
3. 调用 `Joints.CompactByType(...)`.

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

- 源码位置: [Solver/IslandConstraintGraph.cs:639](../Solver/IslandConstraintGraph.cs)
- 返回值: 无返回值

### 入参

无

### 伪代码

1. 如果满足 `Colors != null`，进入条件分支。
2. 循环处理 `for (int i = 0; i < MaxColorCount; i++)`.
3. 调用 `Dispose(...)`.
4. 调用 `UnsafeUtility.Free(...)`.
5. 更新 `Colors`.
6. 如果满足 `JointCompactTemp.IsCreated`，进入条件分支。
7. 调用 `JointCompactTemp.Dispose(...)`.
8. 更新 `ActiveColorCount`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
