# IslandStore (岛屿存储)

> 所属: Infrastructure  
> 目标文件: `Stores/IslandStore.cs`  
> 字段贡献模块: M03A (Island Core), **M03B (TGS Solve 分区)**, M06 (Sleep/Wake)  
> 状态: M03A 拆分确定 + Per-Island Solve 扩展 + Sleep/Wake 扩展
> 架构: **Island 驱动 Solve** — M03A 维护拓扑, M03B 使用 island 分区求解, M06 使用 island 分区休眠/唤醒

## 职责

SoA 布局的岛屿数据容器。M03A 管理物理岛屿的分配/释放/查找, 并配合 IslandGraph 处理合并/分裂。M03B 在其上扩展 per-island 求解数据 (SoA 范围 + 图着色)。M06 只扩展休眠/唤醒相关状态与规则。

## 复用参考

- `FixedBox2DV3/Dynamics/Island.cs` (class → struct 64B, 数据字段复用)
- `Box2DSharp/src~/Solver/Island.cs` (完整逻辑参考)

## 核心字段 (M03A Island Core)

### Island 结构体 (64B, 1 cache line)

- **归属**: SetIndex (逻辑标记), LocalIndex (awake list 索引), IslandId (稳定 ID)
- **Body 链表**: HeadBody, TailBody, BodyCount (BodyColdData 双向链表)
- **Contact 链表**: HeadContact, TailContact, ContactCount (ContactStore 双向链表)
- **Joint 链表**: HeadJoint, TailJoint, JointCount (JointStore 双向链表)
- **Union-Find**: ParentIsland (NullIndex = 自身为根)
- **Split**: ConstraintRemoveCount (>0 → dirty)

### IslandStore 容器

> **架构变更**: Island 主数组 + Revisions + FreeList 由 ECS 扩展模块 `SideStoreBlock` (FreeList 模式) 统一管理。  
> Island 结构体 (64B) 作为 Block 的一个 SoA 字段存储。  
> 详见: [SideStoreBlock](../../../../.cursor/plans/custom-archetype-ecs-details/20-SideStoreBlock.md)

- `SideStoreBlock Block` — 管理 Island 主数组 + FreeList + Revision (替代原 Islands* + Revisions* + FreeList*)
  - `Block.GetArray<Island>(IslandFields.Data)` — 主数组
  - `Block.Allocate()` / `Block.Free(id)` — 槽位管理
  - `Block.IsValid(id, revision)` — 悬空引用检测
- `NativeList<IslandSim> AwakeIslands` — awake island 引用列表 (MergeAwakeIslands/SleepIslandSystem 遍历)
- `NativeList<int> DirtyIslandIds` — 待分裂 dirty island 列表 (替代 Box2D v3 单个 SplitIslandId)

## Per-Island Solve 数据 (M03B 贡献)

### IslandSolveData (per awake island, 每帧重建)

```csharp
/// <summary>
/// Per-Island 求解数据。每帧 Gather 后填充, TGS Solve 期间只读。
/// 存储在 IslandStore.SolveDataArray 中, 与 AwakeIslands 对齐。
/// </summary>
public unsafe struct IslandSolveData
{
    /// <summary>该 island 在全局 BodySimSoA/BodyStateSoA 中的起始 SimIndex</summary>
    public int SimStartIndex;

    /// <summary>该 island 中参与求解的 body 数 (awake dynamic + kinematic)</summary>
    public int SimBodyCount;

    /// <summary>该 island 的 per-island 图着色 (着色后填充)</summary>
    public IslandConstraintGraph Graph;

    /// <summary>该 island 的 contact 数</summary>
    public int ContactCount;

    /// <summary>该 island 的 joint 数 (所有类型合计)</summary>
    public int JointCount;
}
```

### IslandStore 新增成员

```csharp
// === Per-Island Solve 数据 (M03B TGS 贡献) ===

/// <summary>
/// per-island 求解数据, 与 AwakeIslands 索引对齐。
/// Gather 后填充 SimStartIndex/SimBodyCount。
/// ConstraintPrepare 后填充 Graph。
/// TGS Solve 期间只读。
/// </summary>
public IslandSolveData* SolveDataArray;  // [AwakeCapacity]

/// <summary>SolveDataArray 容量</summary>
public int SolveDataCapacity;
```

### Gather 阶段 Island-Segmented SoA 排列

```
全局 BodySimSoA / BodyStateSoA 按 island 分段连续排列:

SimIndex: [0]    [1  ...  50]    [51  ...  120]    [121  ...  135]   ...
           │        │                  │                  │
         哨兵   Island A            Island B           Island C
                (50 bodies)        (70 bodies)        (15 bodies)

IslandSolveData[0]: SimStartIndex=1,   SimBodyCount=50
IslandSolveData[1]: SimStartIndex=51,  SimBodyCount=70
IslandSolveData[2]: SimStartIndex=121, SimBodyCount=15
```

---

## 设计决策

### Flag-based 休眠 (M06, 非 SolverSet 迁移)

- Body 数据不在 SolverSet 间迁移, 始终在 ECS Chunk 中
- Island.SetIndex 仅为逻辑标记: AwakeSet(2) 或 SleepingSet(3), 所有休眠 island 统一 SetIndex=3
- Contact/Joint 通过 SetIndex 标记 (不调用 ConstraintGraph Remove/Add, 全量重建策略)
- IsSleeping 不是 per-body flag, 由 Payload 区 SleepMask (紧跟 AliveMask, word 索引) 单一来源管理
- 详见 [SolverSetMigration.md](../M06/SolverSetMigration.md)

### DirtyIslandIds 列表 (M03A)

- 替代 Box2D v3 的 `SplitIslandId` (单个 int)
- 每帧最多处理 `MaxSplitsPerStep = 4` 个, 按 BodyCount 降序优先拆大岛
- 处理前过滤无效条目 (已被 Merge 销毁 或 ConstraintRemoveCount 重置为 0 的)
- 未处理的保留到下帧

### Free List + Union-Find 安全性 (M03A)

- Free 只在 Phase B (MergeAwakeIslands 实际合并后) 或 SplitIsland (全部 DFS 完成后) 调用
- Phase A (union-find 标记时) 绝不 Free child island
- SplitIsland 安全销毁顺序: 先创建新 island → 更改 body/contact/joint 指向 → 最后销毁原 island

### AwakeIslands 列表维护 (M03A/M06)

AwakeIslands (NativeList) 使用 swap-remove 保持紧凑。维护 7 种操作:
- **CreateIsland**: `Add()` + 设 `island.LocalIndex`
- **CreateIslandForBody** (Enable 恢复): 创建新 island → 将 body 链入 → `Add()` (见 RuntimeAPI §6.2)
- **DestroyIsland**: swap-remove + 修复被移动元素的 `LocalIndex`
- **MergeAwakeIslands**: 逆序遍历保证 swap-remove 不影响未处理元素
- **PutIslandToSleep** (M06): swap-remove (不 Free island slot, island 仍存在)
- **WakeIsland** (M06): `Add()` + 设 `island.LocalIndex`
- **UnlinkBody** (Disable/SetBodyType→Static): 从 island body 链表中摘除 body; 如果摘除后 island body 链为空 → DestroyIsland

不变量: `island.LocalIndex` 始终等于该 island 在 AwakeIslands 中的实际下标

### Enable/Disable 对 Island 的影响 (RuntimeAPI §6)

```
DisableBody(bodyHandle):
  1. 读取 body 的 IslandId
  2. UnlinkBody(islandId, entityIndex): 从 island body 双向链表摘除
     - 更新 IslandPrev/IslandNext 跳过被摘除的 body
     - island.BodyCount--
  3. 如果 island.BodyCount == 0: DestroyIsland(islandId)
     - 此时 island 中无 body (Contact/Joint 已在 DisableBody 早期步骤中清理)
  4. 否则: MarkDirty(islandId) (下帧 DFS Split 检查连通性, 可能分裂)

EnableBody(bodyHandle):
  1. CreateIslandForBody(entityIndex):
     - 分配新 island slot
     - 设置 island.HeadBody = entityIndex, island.BodyCount = 1
     - body 的 BodyColdData.IslandId = 新 islandId
     - AwakeIslands.Add(islandId)
  2. 下帧 IslandSystem (#03):
     - MergeAwakeIslands 将新 island 与相邻 island 合并 (通过 Contact/Joint 边)
     - 最终 body 融入正确的连通分量
```
