# ConstraintPrepareJob

## 开头综述

- 类型: `struct`
- 命名空间: `CustomECS.Physics`
- 说明: [BurstCompile] IJob — #05 ConstraintPrepare 全量 Job 化。 链式调度: gatherHandle → prepareHandle。在 worker 线程执行全部 ConstraintPrepare 逻辑, 释放主线程, 消除 gatherHandle.Complete() 同步点。 包含: 1. RebuildAwakeJointRefsFromAwakeIslands — 重建 Awake 关节密集表; 2. Per-island 图着色 — Contact 链表遍历 + AssignContactColor + Joint 着色 + Compact; 3. PreSolve 回调 — FunctionPointer (Burst-safe), 返回 false 跳过该 contact; 4. Per-color [ContactConstraintFPW4](ContactConstraintFPW4.md) 打包 + Overflow 标量 Prepare; 5. [JointSolverFunc](JointSolverFunc.md).PrepareJointsForIsland。 所有 NativeList 操作 (Clear/ResizeUninitialized/Add) 在单线程 IJob 中安全, 无需 pre-allocate 或 worst-case 容量。
- 源码位置:
  - [Systems/GatherScatterJobs.cs:644](../Systems/GatherScatterJobs.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `SolveDataArray` | [IslandSolveData](IslandSolveData.md)* | 非托管指针字段，需由创建和释放逻辑维护生命周期。 |
| `AwakeIslandIds` | int* | Per-island SolveData 数组 ([IslandSortJob](IslandSortJob.md) 输出)。 功能: 读取 SimStartIndex/SimBodyCount/GraphPtr, 写入 GraphPtr (首帧创建)。 |
| `AwakeIslandCount` | int | Awake island ID 列表 [AwakeIslandCount]。 |
| `Islands` | [Island](Island.md)* | Awake island 数量。 |
| `TotalBodyCount` | int | [Island](Island.md) 元数据 (读 HeadContact/ContactCount/HeadJoint/BodyCount)。 |
| `ContactIslandNexts` | int* | 全局 solver body 总数 (含哨兵偏移, ConstraintPrepare 上下文用)。 |
| `ContactEdgeBodies` | int* | Contact island 链表 IslandNext [ContactCapacity]。 |
| `ContactFlags` | int* | Contact EdgeBodies [ContactCapacity * 2] (交替 bodyA, bodyB)。 |
| `ContactSetIndices` | byte* | Contact Flags [ContactCapacity] (SimFlags+ContactFlags+FrameAlive)。 |
| `ContactPackedShapeIds` | int* | Contact SetIndex [ContactCapacity] (byte)。 |
| `ContactManifolds` | [Manifold](Manifold.md)* | Contact PackedShapeIds [ContactCapacity * 2] (PreSolve 回调用)。 |
| `HasPreSolve` | bool | Contact Manifolds [ContactCapacity] (PreSolve 回调用, 可修改)。 |
| `PreSolveCallback` | FunctionPointer<PreSolveDelegate> | 是否已注册 PreSolve 回调 (PreSolveCallback.IsCreated)。 |
| `WorldIndex` | byte | PreSolve 回调函数指针 (Burst-safe FunctionPointer)。 |
| `EntityToSim` | int* | 世界实例索引 (ResolveShapeHandle 用)。 |
| `EntityStore` | EntityStore* | EntityIndex → SimIndex 映射表 (Gather 输出, Prepare 读)。 |
| `Archetypes` | Archetype* | EntityStore 指针 (ResolveShapeHandle 用)。 |
| `TransformBitIndex` | int | Archetype 数组指针 (ResolveShapeHandle 用)。 |
| `BodyStates` | [BodyStateSoA](BodyStateSoA.md) | Body 可变状态 SoA (TGS R/W, Prepare 构建 [ContactConstraintFPW4](ContactConstraintFPW4.md) 读)。 |
| `BodySims` | [BodySimSoA](BodySimSoA.md) | 数据成员，供类型方法读取或更新。 |
| `ContactStore` | [ContactStore](ContactStore.md)* | Body 常量 SoA (质量/阻尼, Prepare 构建 [FPW4](FPW4.md) 读)。 |
| `BodyCold` | SideStoreBlock* | [ContactStore](ContactStore.md) 指针 (PrepareContactFPW4/Scalar 读)。 |
| `JointStorePtr` | [JointStore](JointStore.md)* | BodyCold SideStoreBlock 指针 (IndexMapped)。 |
| `BodyMassRevisions` | ushort* | [JointStore](JointStore.md) 指针 (RebuildAwakeJointRefs + Joint 着色/Prepare)。 |
| `BodyMassRevisionCapacity` | int | BodyMassRevisions 表 (Joint Prepare 动态质量覆盖)。 |
| `InvH` | [FP](FP.md) | BodyMassRevisions 容量。 |
| `H` | [FP](FP.md) | 1/子步时长。 |
| `ContactSoftness` | [Softness](Softness.md) | 子步时长。 |
| `StaticSoftness` | [Softness](Softness.md) | Dynamic-Dynamic contact softness。 |
| `JointSoftness` | [Softness](Softness.md) | Dynamic-Static contact softness (2× hertz)。 |
| `PushOutVelocity` | [FP](FP.md) | Joint softness。 |
| `RestitutionThreshold` | [FP](FP.md) | Contact push-out 速度限制。 |
| `EnableWarmStarting` | bool | Restitution 阈值。 |

### 方法参数总览

| 方法 | 参数 | 类型 | 注解 |
|---|---|---|---|
| [Execute](#execute) | 无 | 无 | 无 |

### 内部引用

[BodySimSoA](BodySimSoA.md), [BodyStateSoA](BodyStateSoA.md), [ContactConstraintFPW4](ContactConstraintFPW4.md), [ContactStore](ContactStore.md), [FP](FP.md), [FPW4](FPW4.md), [Island](Island.md), [IslandSolveData](IslandSolveData.md), [IslandSortJob](IslandSortJob.md), [JointSolverFunc](JointSolverFunc.md), [JointStore](JointStore.md), [Manifold](Manifold.md), [Softness](Softness.md)

## Execute

是否启用暖启动。

- 签名:

```csharp
public void Execute()
```

- 源码位置: [Systems/GatherScatterJobs.cs:756](../Systems/GatherScatterJobs.cs)
- 返回值: 无返回值

### 入参

无

### 伪代码

1. 调用 `JointStore.RebuildAwakeJointRefsFromAwakeIslands(...)`.
2. 执行 `ref *JointStorePtr, Islands, AwakeIslandIds, AwakeIslandCount);`.
3. 更新 `int* jEdgeBodies`.
4. 更新 `int* jIslandIdGlobal`.
5. 更新 `byte* jointSetIndices`.
6. 循环处理 `for (int islandIdx = 0; islandIdx < AwakeIslandCount; islandIdx++)`.
7. 更新 `int simStart`.
8. 更新 `int simCount`.
9. 如果满足 `simCount == 0`，进入条件分支。
10. 更新 `int islandId`.
11. 更新 `int contactCount`.
12. 更新 `ref IslandSolveData solveData`.
13. 执行 `IslandConstraintGraph graph;`.
14. 如果满足 `solveData.GraphPtr != 0`，进入条件分支。

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[ContactConstraint](ContactConstraint.md), [ContactConstraintFPW4](ContactConstraintFPW4.md), [ContactFlag](ContactFlag.md), [ContactSolverContext](ContactSolverContext.md), [ContactSolverFunc](ContactSolverFunc.md), [ContactStore](ContactStore.md), [EventCollectionSystem](EventCollectionSystem.md), [GraphColor](GraphColor.md), [IslandConstants](IslandConstants.md), [IslandConstraintGraph](IslandConstraintGraph.md), [IslandSolveData](IslandSolveData.md), [JointGlobalFields](JointGlobalFields.md), [JointPoolCommonFields](JointPoolCommonFields.md), [JointSolverFunc](JointSolverFunc.md), [JointStore](JointStore.md), [JointType](JointType.md), [PackedJointRef](PackedJointRef.md)
