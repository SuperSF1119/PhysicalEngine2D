# Module 06: 休眠/唤醒系统 (Sleep / Wake)

> 依赖模块: M03A (Island Core), M03B (Solver — body 速度判定), M05 (Joints — joint 状态)  
> 被依赖: M04 (Events — BodyMoveEvent.FellAsleep), M08 (Sensor — awake 判定)  
> 复用源码: `Island.cs` (~74行, 数据), `SolverSet.cs` (~256行, 集合管理), `World.cs` UpdateSleepStates (~35行)  
> 参考: `Box2DSharp/src~/Solver/Island.cs` (union-find + split, ~1062行)  
> 贡献 Infrastructure: [IslandStore](Infrastructure/IslandStore.md) Sleep/Wake 字段; Island 拓扑已抽出到 [Module 03A](Module_03A_IslandCore.md)

---

## 1. 模块职责

基于 M03A 产出的 Island 拓扑进行休眠/唤醒管理。M06 不再负责基础 Island 构建; 它只决定 awake island 何时睡眠、何时被唤醒。

- **输入 Island 拓扑**: 读取 M03A 维护的 `IslandStore`、`AwakeIslands`、body/contact/joint 链表
- **Flag-based 休眠**: 当 island 内所有 body 速度低于阈值持续一段时间 → 翻 per-Chunk Payload 区 `SleepMask` bit (紧跟 AliveMask, word 索引访问), 不移动 body 数据
- **唤醒触发**: 外部力/速度/碰撞/API 调用 → 清 `SleepMask` bit, 唤醒整个 island
- **Contact/Joint 休眠标记**: 休眠/唤醒时切换 `SetIndex`, 由下一帧 PrepareColoring 自动跳过或重新着色
- **事件输出**: 产生 FellAsleep / Wake 相关事件标记

基础 Island 构建、Union-Find Merge、DirtyIslandIds、DFS Split、`IslandSystem #03` 均属于 M03A。

---

## 2. 核心设计决策 (审阅确定)

### 2.1 Island Core 已迁移到 M03A

- 两阶段 Merge、`ParentIsland` union-find、`DirtyIslandIds`、DFS Split、`IslandSystem #03` 属于 [Module 03A](Module_03A_IslandCore.md)
- M06 只消费 M03A 输出的稳定 `AwakeIslands` 和 island 链表
- 若 M03A 延迟拆分 over-connected island, M06 的影响仅是休眠收敛变慢, 不影响 TGS 正确性

### 2.2 Sleep/Wake 只消费 IslandStore

- Sleep 判定遍历 awake island 中的 body 链表
- Wake 通过 body 所属 `IslandId` 找到整岛并恢复 `SleepMask` / `SetIndex`
- Contact/Joint 创建/销毁导致的拓扑变化由 M03A 处理

### 2.3 Flag-based 休眠 (不移动 Body 数据)

- Body 数据始终留在 ECS Archetype Chunk 中, 不在 SolverSet 间迁移
- 休眠通过 per-Chunk Payload 区 `SleepMask` 标记 (紧跟 AliveMask, word 索引, 单一来源, 无 per-body IsSleeping flag)
- BodyStateSoA 构建时使用 **方案 B (Chunk 迭代 + SleepMask)**:
  - IEcsJobChunk 并行迭代所有 body chunks
  - `awakeMask = AliveMask[w] & ~SleepMask[w]` (per-word), 全 chunk sleeping 时直接跳过
  - 保持线性内存访问, 可 Burst + SIMD
- Contact/Joint 在 SideStore 中用 `SetIndex` 标记, PrepareColoring 只处理 AwakeSet

**与 Box2D v3 的区别**: Box2D v3 使用 SolverSet 数组实际迁移 BodySim/ContactSim/JointSim 数据 (swap-remove)。我们的方案只翻 flag + 修改 SetIndex, 零数据移动, 更适合 ECS Chunk 架构。

---

## 3. 性能设计原则

- **Flag-based 零迁移**: 休眠/唤醒只翻 bit flag, 不移动 body 数据
- **per-Chunk SleepMask**: 全 chunk sleeping 时 solver 完全跳过, 部分 sleeping 用 SIMD select 屏蔽
- **整岛休眠**: 不允许岛内部分 body 休眠, 任何一个 body 速度超标则整岛保持清醒
- **帧间 SleepTimer**: 累积计时器, 简单高效

---

## 4. 类设计文档

- [Module 03A Island Core](Module_03A_IslandCore.md) — Island 元数据 + IslandStore + DirtyIslandIds + Merge/Split
- [SleepWakeLogic](M06/SleepWakeLogic.md) — Flag-based 休眠判定 + per-Chunk SleepMask + 唤醒触发
- [SolverSetMigration](M06/SolverSetMigration.md) — Flag-based 休眠/唤醒数据流 (零 body 迁移)

---

## 5. 类之间的关系

### 5.1 所属关系

```
PhysicsWorld
    ├── has-a IslandStore                  — M03A 维护的 island 拓扑, M06 读取并更新 awake/sleep 状态
    │     ├── Island[N]                    — 每个 island: body/contact/joint 链表, ParentIsland (M03A)
    │     ├── AwakeIslands (NativeList)    — awake island 引用列表 (M03A/M06 共同维护)
    │     └── DirtyIslandIds (NativeList)  — 待分裂检查的 dirty island 列表 (M03A)
    │
    └── (不需要 SolverSet[] / AllocateSleepingSetIndex / FreeSleepingSetIndices)

Body (ECS Chunk + ColdData)
    ├── Payload SleepMask[ceil(Cap/64)]    — per-Chunk 休眠位图 (紧跟 AliveMask, 休眠状态的 **单一来源**)
    ├── PhysBodyState.Flags (BodyFlags)    — IsBullet / FixedRotation (SIMD Chunk 迭代用)
    ├── BodyColdData.IslandId              — 所属 island (M03A)
    ├── BodyColdData.IslandPrev/Next       — island 内 body 双向链表 (M03A)
    ├── BodyColdData.HeadContactKey        — per-body contact 边链表头 (M03A)
    ├── BodyColdData.HeadJointKey          — per-body joint 边链表头 (M03A)
    ├── BodyColdData.SleepTime             — 累积低速时间 (从 PhysBodyState 移入)
    ├── BodyColdData.SleepThreshold        — per-body 休眠阈值 (可覆盖全局)
    └── BodyColdData.Flags (BodyColdFlags) — IsMarked (M03A DFS 临时) / EnableSleep (M06 per-body)

Contact (ContactStore)
    ├── IslandId                           — 所属 island (M03A)
    ├── IslandPrev / IslandNext            — island 内 contact 双向链表 (M03A)
    ├── SetIndex                           — AwakeSet(2) 或 SleepingSet(3), M06 休眠/唤醒时切换
    ├── Edges[2].BodyId                    — 连接的两个 body
    ├── Edges[2].NextKey                   — per-body contact 边链表的下一个 key
    └── IsMarked (bit)                     — DFS split 临时标记 (M03A)

Joint (JointStore)
    ├── IslandId                           — 所属 island (M03A)
    ├── IslandPrev / IslandNext            — M03A
    ├── SetIndex                           — AwakeSet(2) 或 SleepingSet(3), M06 休眠/唤醒时切换
    ├── Edges[2].BodyId
    ├── Edges[2].NextKey
    └── IsMarked (bit)                     — M03A
```

**设计变更 (审阅细化)**:
- `IsSleeping` 不再是 per-body flag → 由 Payload 区 `SleepMask` (紧跟 AliveMask, word 索引) 单一来源管理
- `EnableSleep` / `IsMarked` 从 PhysBodyState.Flags → 移到 BodyColdData.Flags (随机访问模式)
- `SleepTime` / `SleepThreshold` 从 PhysBodyState → 移到 BodyColdData (链表遍历缓存友好)
- `SleepingSetIndex` 不再 per-island 分配 → 统一 `SleepingSet = 3`
- `ConstraintGraph.Remove/Add` 不再需要 → 全量重建策略 (PrepareColoring 每帧重建)

### 5.2 Island 生命周期流程

```
IslandSystem (#03, M03A):
    1. MergeAwakeIslands
    2. SplitDirtyIslands
    3. 产出稳定 AwakeIslands + island 链表

SleepIslandSystem (#12):
    遍历所有 awake island:
      若所有 body speedSq < thresholdSq 持续 TimeToSleep:
        → chunk.GetSleepMask(maskBytes)[row>>6] |= (1UL << (row&63))  (SleepMask 在 Payload 区, word 索引)
        → 清零速度 (防止唤醒后残留)
        → contact.SetIndex = SleepingSet(3)  (不调 ConstraintGraph.Remove, 全量重建)
        → joint.SetIndex = SleepingSet(3)
        → SwapRemoveFromAwakeIslands(island)
        → 发出 FellAsleep 事件

唤醒 (WakeIsland, 任意时机):
    → chunk.GetSleepMask(maskBytes)[row>>6] &= ~(1UL << (row&63))
    → contact.SetIndex = AwakeSet(2)  (不调 ConstraintGraph.Add, 下帧 PrepareColoring 自动着色)
    → joint.SetIndex = AwakeSet(2)
    → coldData.SleepTime = 0
    → AwakeIslands.Add(island)
```

---

## 6. 使用说明

### 6.1 配置休眠参数

```csharp
var settings = PhysicsSettings.Default();
settings.EnableSleep = true;
settings.SleepThreshold = FP.FromFloat(0.05f);  // m/s + rad/s 综合阈值
settings.TimeToSleep = FP.FromFloat(0.5f);       // 连续低速时间 (秒)
```

### 6.2 每 body 覆盖

```csharp
var bodyDef = BodyDef.Default();
bodyDef.EnableSleep = true;       // 允许此 body 参与休眠 (默认 true)
bodyDef.SleepThreshold = FP.FromFloat(0.1f);  // 此 body 的自定义阈值
```

### 6.3 手动唤醒

```csharp
PhysicsWorld.WakeBody(ref world, bodyHandle);
// 唤醒 body 所在的整个 island
```

---

## 7. 注意事项

### 7.1 整岛休眠 vs 逐 body 休眠

FixedBox2DV3 当前实现为逐 body 休眠 (简化版)。本框架设计为 **整岛休眠** (Box2D v3 完整版): island 内任何一个 body 不满足休眠条件, 整岛保持清醒。原因: 逐 body 休眠会导致同一个接触对的两端状态不一致。

### 7.2 分裂的开销

DFS 分裂属于 M03A。M06 只依赖拆分后的 island 拓扑; 若某帧延迟拆分, 只会让 over-connected island 晚一点进入休眠。

### 7.3 Flag-based 休眠 vs SolverSet 迁移

本框架不使用 Box2D v3 的 SolverSet 数据迁移模型。Body 数据始终在 ECS Chunk 中, 通过 flag + SleepMask 标记休眠。Contact/Joint 通过 SetIndex 标记, 下一帧 PrepareColoring 自动跳过或重新着色。零数据移动, 更适合 ECS Chunk 架构。

### 7.4 Static body 不参与 island

Static body (invMass=0) 不加入任何 island。它们参与碰撞但不影响 island 连通性。只有 dynamic/kinematic body 参与 island。

### 7.5 FellAsleep 事件

当 island 从 awake→sleep, 其所有 body 的最后一帧 BodyMoveEvent 应设置 `FellAsleep = true`。用户据此停止渲染插值。

### 7.6 Kinematic body 特殊处理

Kinematic body (invMass=0, 可有速度) 参与 island 但:
- 不检查 sleep threshold (kinematic 永远不自发休眠)
- 若 kinematic 速度 > 0, 整岛不休眠
- Kinematic 速度设为 0 后, 不阻止岛休眠

---

## 8. 管线集成点

```
#03 IslandSystem (M03A, 在 TGS 前, 单线程):
    产出稳定 AwakeIslands + island 链表

#05 ConstraintPrepareSystem:
    构建 BodyStateSoA 时: awakeMask = AliveMask[w] & ~SleepMask[w] (per-word), 跳过 sleeping bodies
    PrepareColoring 全量重建: 仅对 SetIndex == AwakeSet 的 contact/joint 着色
    (不需要增量 Remove/Add, sleeping contact 自动跳过)

#12 SleepIslandSystem (在 Solver/CCD/BVHRefit 后, 单线程):
    遍历 awake islands:
      计算 island sleep timer (通过 BodyColdData.SleepTime)
      若满足 → 设 SleepMask (单一来源) + 修改 contact/joint SetIndex = SleepingSet(3)
      SwapRemoveFromAwakeIslands + 产生 FellAsleep 事件

Contact/Joint 链入 island:
    属于 M03A。M06 只在休眠/唤醒时切换 contact/joint SetIndex。

BroadPhaseSystem / NarrowPhaseSystem:
    检测到 sleeping body 参与碰撞 → WakeIsland (清 SleepMask + 恢复 SetIndex)

API 调用 (SetVelocity, ApplyForce, etc.):
    → WakeBody → WakeIsland
```

---

## 9. 性能分析

| 指标 | 值 |
|------|-----|
| Sleep 判定 | O(awake bodies), ~5 cycles/body (speed check) |
| Flag-based 休眠 | O(island body+contact+joint count), 翻 bit + SetIndex 标记 |
| Flag-based 唤醒 | O(island body+contact+joint count) + 下帧 PrepareColoring re-color |
| 总计 | <0.1ms for typical scenes |

---

## 10. 目标文件清单

### M06 自有文件

| 文件 | 内容 |
|------|------|
| `Island/SleepWake.cs` | Flag-based 休眠判定 + per-Chunk SleepMask + 唤醒逻辑 |
| `Systems/SleepIslandSystem.cs` | #12 休眠判定 + flag 翻转 + contact/joint SetIndex 切换 |

### M06 向 Infrastructure 贡献的字段

| Infrastructure 文件 | M06 贡献 |
|---------------------|---------|
| `Stores/IslandStore.cs` | Sleep/Wake 相关 SetIndex 状态约定、AwakeIslands 休眠/唤醒时维护规则 |
| `Core/PhysicsSettings.cs` | EnableSleep, SleepThreshold, TimeToSleep |
| `Infrastructure/BodyArchetype.md` | PhysBodyState.Flags: IsBullet/FixedRotation (M06 不贡献, 保持精简) |
| `Infrastructure/BodyArchetype.md` | Payload 区 SleepMask (紧跟 AliveMask, 休眠状态的单一来源) |
| `Infrastructure/BodyArchetype.md` | BodyColdData 扩展: SleepTime, SleepThreshold, Flags(BodyColdFlags.EnableSleep) |
| `Stores/ContactStore.cs` | Contact SetIndex 的 SleepingSet/AwakeSet 切换规则 |
| `Stores/JointStore.cs` | Joint SetIndex 的 SleepingSet/AwakeSet 切换规则 |

**审阅变更**:
- ~~PhysBodyState.Flags: IsSleeping/EnableSleep/IsMarked~~ → IsSleeping 改为 SleepMask, EnableSleep/IsMarked 移到 BodyColdData.Flags
- ~~AllocateSleepingSetIndex/FreeSleepingSetIndex~~ → 统一 SleepingSet=3, 不需要池化
- ~~ConstraintGraph.Remove/AddContact/Joint~~ → 全量重建, 不需要增量接口
