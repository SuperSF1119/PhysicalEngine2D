# Module 03A: Island Core (岛屿拓扑核心)

> 依赖模块: M02 (ContactStore / NarrowPhase contact 生命周期), M05 前只预留 Joint 边接口  
> 被依赖: M03B (TGS Solver), M04 (Events), M05 (Joints), M06 (Sleep/Wake), M07 (CCD)  
> 复用源码: `Island.cs` (~74行 数据), `Box2DSharp/src~/Solver/Island.cs` union-find + split 逻辑  
> 贡献 Infrastructure: [IslandStore](Infrastructure/IslandStore.md) 基础拓扑字段与 `IslandSolveData` 基础范围

---

## 1. 模块职责

建立并维护物理 island 的基础拓扑, 让后续求解器按稳定的 awake island 分区工作。

- **Island 分配/释放**: 管理 island slot, revision, free list, `LocalIndex`
- **Body/Contact/Joint 归属**: 维护 `IslandId`, `IslandPrev/Next`, body-contact-joint 链表
- **AwakeIslands**: 维护 awake island 列表, 提供 solver/sleep 遍历入口
- **两阶段 Merge**: Contact/Joint 创建时只做 union-find 标记, `IslandSystem #03` 中实际合并链表
- **Dirty Split**: Contact/Joint 销毁或 body disable 后标记 dirty, 每帧限量 DFS split
- **IslandSolveData 基础范围**: 为 M03B Gather/Solver 提供 per-island SoA range 的承载位置

M03A 只负责“连通分量拓扑”。它不执行 TGS 求解, 也不判定休眠。

---

## 2. 核心设计决策

### 2.1 两阶段 Merge

- **Phase A**: 在 Contact/Joint 创建路径中只设置 `ParentIsland` (union-find), 不合并链表
- **Phase B**: `IslandSystem #03` 遍历 awake islands, 路径压缩后实际合并 body/contact/joint 链表
- child island 只在 Phase B 安全释放, 避免 NarrowPhase/API 路径中并发修改链表

### 2.2 DirtyIslandIds + 限量 Split

- `NativeList<int> DirtyIslandIds` 替代单个 `SplitIslandId`
- 每帧最多处理 `MaxSplitsPerStep` 个 dirty island
- 按 `BodyCount` 降序处理, 优先拆收益最大的过度连通 island
- Split 使用 DFS 显式栈, 标记 body/contact/joint 后创建新 island

### 2.3 Static Body 不入岛

Static body 不参与 island 拓扑。它们可参与碰撞, 但不贡献连通性。

---

## 3. 类设计文档

- [IslandStore](Infrastructure/IslandStore.md) — island 基础存储、AwakeIslands、DirtyIslandIds、IslandSolveData
- [Module 03B TGS](Module_03_TGS_GraphColoring.md) — 消费 M03A 输出的 island 分区进行 Gather/TGS/Scatter
- [Module 06 Sleep/Wake](Module_06_SleepSystem.md) — 消费 M03A island 拓扑进行休眠/唤醒

---

## 4. 管线集成点

```
#03 IslandSystem — M03A
    Phase 1: MergeAwakeIslands
        - find root + path compression
        - reverse iterate awake islands
        - merge body/contact/joint linked lists into root
        - destroy child island slot

    Phase 2: SplitDirtyIslands
        - filter invalid/merged dirty island ids
        - sort by BodyCount desc
        - process at most MaxSplitsPerStep
        - DFS connected components
        - create new island and relink body/contact/joint

#04 GatherSystem — M03B consumes stable AwakeIslands
#05 ConstraintPrepareSystem — M03B builds per-island graph
#06 SolverSystem — M03B solves per island
#12 SleepIslandSystem — M06 consumes AwakeIslands after solve
```

---

## 5. 目标文件清单

### M03A 自有文件

| 文件 | 内容 |
|------|------|
| `Stores/IslandStore.cs` | Island 基础拓扑、free list、revision、AwakeIslands、DirtyIslandIds、IslandSolveData 基础范围 |
| `Island/IslandGraph.cs` | Union-Find, MergeAwakeIslands, SplitDirtyIslands, DFS split |
| `Systems/IslandSystem.cs` | #03 Island 拓扑维护系统 |

### M03A 向 Infrastructure 贡献的字段

| Infrastructure 文件 | M03A 贡献 |
|---------------------|----------|
| `Stores/IslandStore.cs` | Island, AwakeIslands, DirtyIslandIds, ParentIsland, ConstraintRemoveCount |
| `Core/PhysicsWorld.cs` | IslandStore 引用 |
| `Stores/ContactStore.cs` | Contact IslandId, IslandPrev/Next, Edges[2], IsMarked |
| `Stores/JointStore.cs` | Joint IslandId, IslandPrev/Next, Edges[2], IsMarked |
| `Infrastructure/BodyArchetype.md` | BodyColdData IslandId, IslandPrev/Next, HeadContactKey, HeadJointKey, ContactCount, JointCount, DFS mark |

---

## 6. 与其他模块的边界

- **M03B**: 读取 `AwakeIslands` 和 `IslandSolveData`, 填充 SoA 范围和 graph coloring 数据
- **M05**: Joint 创建/销毁时接入 M03A 的 island 边生命周期
- **M06**: 读取 island 拓扑做 Sleep/Wake, 但不拥有 Merge/Split
- **M07**: CCD/TOI 使用稳定 island 分区和 awake 状态
