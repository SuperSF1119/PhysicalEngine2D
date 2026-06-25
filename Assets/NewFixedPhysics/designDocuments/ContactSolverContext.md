# ContactSolverContext

## 开头综述

- 类型: `struct`
- 命名空间: `CustomECS.Physics`
- 说明: 约束求解器上下文 (Per-[Island](Island.md))。打包所有求解相关的引用和参数。 每个 island task 开始时由 ScheduleIslandSolverChain 构建, 传递给 [ContactSolverFunc](ContactSolverFunc.md)。 仅限栈变量, 不可持久化 (含原始指针, 帧间可能因 SideStoreBlock 扩容失效)。 统一 SoA 设计: BodyStates/BodySims 是从 [PhysicsWorld](PhysicsWorld.md).BodyStateBlock/BodySimBlock (SideStoreBlock Transient) 提取的视图 struct, 不持有内存, 所有指针直接消费 [PhysicsWorld](PhysicsWorld.md) 的 SoA 缓冲, 确保 SolverSystem 与 [PhysicsWorld](PhysicsWorld.md) 共享同一块 transient buffer, 零重复拷贝。
- 源码位置:
  - [Solver/ContactConstraintTypes.cs:303](../Solver/ContactConstraintTypes.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `BodyStates` | [BodyStateSoA](BodyStateSoA.md) | 数据成员，供类型方法读取或更新。 |
| `BodySims` | [BodySimSoA](BodySimSoA.md) | Body 可变状态 SoA 视图 (速度 + 增量位移, TGS 全程 R/W)。 视图 struct, 不持有内存。指针来自 [PhysicsWorld](PhysicsWorld.md).BodyStateBlock (SideStoreBlock Transient)。 功能: Solve/WarmStart/Restitution 读写速度; IntegratePos 写增量。 |
| `EntityToSim` | int* | Body 常量 SoA 视图 (质量/阻尼/力/标志, TGS 内基本只读)。 视图 struct, 不持有内存。指针来自 [PhysicsWorld](PhysicsWorld.md).BodySimBlock (SideStoreBlock Transient)。 功能: ConstraintPrepare 缓存到 [FPW4](FPW4.md); IntegrateVel 读。 |
| `Graph` | [IslandConstraintGraph](IslandConstraintGraph.md)* | EntityIndex → SimIndex 映射表。Prepare 时将 BodyEntityIdx 解析为 SimIndex。 功能: [FPW4](FPW4.md).IndexA = EntityToSim[contact.BodyEntityIdxA]。 |
| `Contacts` | [ContactStore](ContactStore.md)* | Per-[Island](Island.md) 约束图着色 (颜色 → 约束列表)。 功能: 遍历各颜色的 ContactConstraints / OverflowConstraints。 |
| `BodyCold` | SideStoreBlock* | [ContactStore](ContactStore.md) 引用 (读取 ContactSim 数据)。 功能: PrepareContactsTask — 读取 [Manifold](Manifold.md)/Material/Bodies。 |
| `EntityStore` | EntityStore* | BodyCold SideStoreBlock 指针 (IndexMapped, 按 EntityIndex 索引)。 计划: impl-m05 — M05。 功能: Joint Prepare 读取 LocalCenterX/Y 将局部锚点变换到世界空间。 |
| `Archetypes` | Archetype* | ECS EntityStore 指针 (与 [PhysicsWorld](PhysicsWorld.md).EntityStorePtr 同源)。 功能: EntityToSim 为 `NullSimIndex` 时, 关节锚点/质心从 Chunk  回退读取, 避免误用 SoA 哨兵槽位 0。 |
| `TransformBitIndex` | int | ECS Archetype 表基址 (与 [PhysicsWorld](PhysicsWorld.md).ArchetypesPtr 同源, 下标为 EntityInfo.ArchetypeIndex)。 功能: 配合  解析 Chunk 内 [PhysTransform](PhysTransform.md) 字段偏移。 |
| `JointStore` | [JointStore](JointStore.md)* | ECS Archetype 表基址 (与 [PhysicsWorld](PhysicsWorld.md).ArchetypesPtr 同源, 下标为 EntityInfo.ArchetypeIndex)。 功能: 配合  解析 Chunk 内 [PhysTransform](PhysTransform.md) 字段偏移。 |
| `BodyMassRevisions` | ushort* | [JointStore](JointStore.md) 指针 (7 Pool + GlobalJointBlock)。 计划: impl-m05 — M05。 功能: Prepare/WarmStart/Solve/Store 读写关节 SoA。 |
| `BodyMassRevisionCapacity` | int | per-body 质量版本计数 (与 [PhysicsWorld](PhysicsWorld.md).BodyMassRevisions 同源, 可为 null)。 功能: 关节 Prepare 与全局行 `MassRevisionSnapA` 快照比对, 判定冲量缓存是否失效。 |
| `InvH` | [FP](FP.md) | 的安全索引上界 (通常为 [PhysicsWorld](PhysicsWorld.md).MaxEntityCapacity)。 功能: 防止无效 EntityIndex 越界读。 |
| `H` | [FP](FP.md) | 子步逆时间步长 1/h (Q31.32)。 功能: 投机接触偏置 bias = s * InvH; 角速度钳制。 |
| `ContactSoftness` | [Softness](Softness.md) | 子步时间步长 h (Q31.32)。 功能: IntegratePos — delta += velocity * H。 |
| `StaticSoftness` | [Softness](Softness.md) | dynamic-dynamic 接触软约束参数。 功能: SolveBiased — 穿透校正 [Softness](Softness.md) (ContactHertz)。 |
| `JointSoftness` | [Softness](Softness.md) | dynamic-static 接触软约束参数 (频率 × 2, 更刚性)。 功能: SolveBiased — static body 侧使用更高频率确保稳定接触。 |
| `PushOutVelocity` | [FP](FP.md) | 关节约束软约束参数 (由 [PhysicsSettings](PhysicsSettings.md).JointHertz / JointDampingRatio 计算)。 功能: M05 JointSolve — 关节限制、刚性线性/角度约束的 Baumgarte 稳定化参数。 |
| `RestitutionThreshold` | [FP](FP.md) | 接触推出速度上限 (Q31.32, m/s)。防止深穿透过度校正。默认 3.0。 功能: SolveBiased — max(BiasRate * s, -PushOutVelocity)。 |
| `SimStartIndex` | int | 弹性恢复速度阈值 (Q31.32)。 功能: ApplyRestitution — 仅当 \|relativeVelocity\| > threshold 时施加。 |
| `SimBodyCount` | int | 该 island 在全局 SoA 中的起始 SimIndex。 功能: IntegrateJobs 偏移 — pointer + SimStartIndex。 |
| `BodyCount` | int | 该 island 的 body 数。 功能: IntegrateJobs 循环范围 — ScheduleParallel(SimBodyCount, ...)。 |
| `ActiveColorCount` | int | 当前帧 body 总数 (用于 bounds check)。 |
| `EnableWarmStarting` | bool | 该 island 活跃颜色数量。 功能: TGS 循环 — for (color = 0; color &lt; ActiveColorCount; color++)。 |

### 方法参数总览

未检测到显式方法。

### 内部引用

[BodySimSoA](BodySimSoA.md), [BodyStateSoA](BodyStateSoA.md), [ContactSolverFunc](ContactSolverFunc.md), [ContactStore](ContactStore.md), [FP](FP.md), [FPW4](FPW4.md), [Island](Island.md), [IslandConstraintGraph](IslandConstraintGraph.md), [JointStore](JointStore.md), [Manifold](Manifold.md), [PhysTransform](PhysTransform.md), [PhysicsSettings](PhysicsSettings.md), [PhysicsWorld](PhysicsWorld.md), [Softness](Softness.md)
