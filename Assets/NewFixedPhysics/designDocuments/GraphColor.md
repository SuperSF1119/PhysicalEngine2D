# GraphColor

## 开头综述

- 类型: `struct`
- 命名空间: `CustomECS.Physics`
- 说明: 图着色中单个颜色的数据。 正式颜色 [0..10]: 有 BodySet 位集, ContactIndices, ContactConstraints (SIMD)。 溢出桶 [11]: 无 BodySet, 使用 OverflowConstraints (标量)。
- 源码位置:
  - [Solver/IslandConstraintGraph.cs:331](../Solver/IslandConstraintGraph.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `BodySet` | [BitSet](BitSet.md) | 数据成员，供类型方法读取或更新。 |
| `ContactIndices` | NativeList<int> | 该色中已占用 body 的位集 (仅 non-overflow 颜色有效)。 功能: AssignColor — O(1) 检查 bodyA/B 是否已被此颜色占用。 |
| `Joints` | [GraphColorJoints](GraphColorJoints.md) | 该色的 Contact 索引列表 (指向 [ContactStore](ContactStore.md) 中的 slot ID)。 功能: PrepareContactsTask — 遍历此列表从 [ContactStore](ContactStore.md) gather 数据。 |
| `JointWorkItems` | NativeList<[JointWorkItem](JointWorkItem.md)> | 该色的 Joint Per-Type 分组数据 (M05 贡献)。 功能: Solve — 按类型分段处理关节约束。 |
| `ContactConstraints` | NativeList<[ContactConstraintFPW4](ContactConstraintFPW4.md)> | 本颜色内待求解关节工作项 (Prepare 填充, TGS 并行消费)。 计划: impl-m05 — M05。 文档: Docs/Modules/Infrastructure/[JointStore](JointStore.md).md。 功能: 图着色保证同色 joint 不共享 body, 可 IJobParallelFor 并行执行。 |
| `OverflowConstraints` | NativeList<[ContactConstraint](ContactConstraint.md)> | SIMD 4-lane 打包后的接触约束数组。 功能: WarmStart/Solve/Restitution/StoreImpulses — per-color SIMD 遍历。 |
| `JointConstraints` | NativeList<[JointConstraintFPW4](JointConstraintFPW4.md)> | 标量溢出约束 (仅 OverflowIndex=11 使用)。 功能: *Overflow* 系列方法 — 标量串行求解。 |

### 方法参数总览

| 方法 | 参数 | 类型 | 注解 |
|---|---|---|---|
| [CreateNormal](#createnormal) | `bodyCapacity` | int | 数量、容量或边界参数。 |
| [CreateNormal](#createnormal) | `constraintCapacity` | int | 数量、容量或边界参数。 |
| [CreateOverflow](#createoverflow) | `overflowCapacity` | int | 数量、容量或边界参数。 |
| [Dispose](#dispose) | 无 | 无 | 无 |

### 内部引用

[BitSet](BitSet.md), [ContactConstraint](ContactConstraint.md), [ContactConstraintFPW4](ContactConstraintFPW4.md), [ContactStore](ContactStore.md), [GraphColorJoints](GraphColorJoints.md), [JointConstraintFPW4](JointConstraintFPW4.md), [JointStore](JointStore.md), [JointWorkItem](JointWorkItem.md)

## CreateNormal

SIMD 4-lane 打包后的关节 WarmStart 约束数组 (仅正式颜色 0-10 使用, Overflow=default)。 计划: impl-m05 — M05 Stage A 统一 SIMD WarmStart。 文档: Docs/Modules/M05/JointSolverIntegration.md §7b。 功能: PrepareJointsForIsland 填充; WarmStart 子步 0 per-color SIMD 遍历。

- 签名:

```csharp
public static GraphColor CreateNormal(int bodyCapacity, int constraintCapacity)
```

- 源码位置: [Solver/IslandConstraintGraph.cs:367](../Solver/IslandConstraintGraph.cs)
- 返回值: `[GraphColor](GraphColor.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `bodyCapacity` | int | 数量、容量或边界参数。 |
| `constraintCapacity` | int | 数量、容量或边界参数。 |

### 伪代码

1. 返回 `new GraphColor`.
2. 更新 `BodySet`.
3. 更新 `ContactIndices`.
4. 更新 `Joints`.
5. 更新 `JointWorkItems`.
6. 更新 `ContactConstraints`.
7. 执行 `(constraintCapacity + 3) / 4, Allocator.Persistent),`.
8. 更新 `OverflowConstraints`.
9. 更新 `JointConstraints`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[BitSet](BitSet.md), [ContactConstraintFPW4](ContactConstraintFPW4.md), [GraphColorJoints](GraphColorJoints.md), [JointConstraintFPW4](JointConstraintFPW4.md), [JointWorkItem](JointWorkItem.md)

## CreateOverflow

- 签名:

```csharp
public static GraphColor CreateOverflow(int overflowCapacity)
```

- 源码位置: [Solver/IslandConstraintGraph.cs:386](../Solver/IslandConstraintGraph.cs)
- 返回值: `[GraphColor](GraphColor.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `overflowCapacity` | int | 数量、容量或边界参数。 |

### 伪代码

1. 返回 `new GraphColor`.
2. 更新 `BodySet`.
3. 更新 `ContactIndices`.
4. 更新 `Joints`.
5. 更新 `JointWorkItems`.
6. 更新 `ContactConstraints`.
7. 更新 `OverflowConstraints`.
8. 执行 `overflowCapacity, Allocator.Persistent),`.
9. 更新 `JointConstraints`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[ContactConstraint](ContactConstraint.md), [GraphColorJoints](GraphColorJoints.md), [JointWorkItem](JointWorkItem.md)

## Dispose

- 签名:

```csharp
public void Dispose()
```

- 源码位置: [Solver/IslandConstraintGraph.cs:405](../Solver/IslandConstraintGraph.cs)
- 返回值: 无返回值

### 入参

无

### 伪代码

1. 调用 `BodySet.Dispose(...)`.
2. 如果满足 `ContactIndices.IsCreated) ContactIndices.Dispose(`，进入条件分支。
3. 调用 `Joints.Dispose(...)`.
4. 如果满足 `JointWorkItems.IsCreated) JointWorkItems.Dispose(`，进入条件分支。
5. 如果满足 `ContactConstraints.IsCreated) ContactConstraints.Dispose(`，进入条件分支。
6. 如果满足 `OverflowConstraints.IsCreated) OverflowConstraints.Dispose(`，进入条件分支。
7. 如果满足 `JointConstraints.IsCreated) JointConstraints.Dispose(`，进入条件分支。

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句依赖其他方法或子系统完成实际工作。
