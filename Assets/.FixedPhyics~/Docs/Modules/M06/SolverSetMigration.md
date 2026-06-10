# SolverSetMigration → Flag-based 休眠/唤醒数据流

> 所属模块: [M06 SleepSystem](../Module_06_SleepSystem.md)  
> 目标文件: `Island/SleepWake.cs` (部分), `Systems/SleepIslandSystem.cs` (部分)  
> 设计决策: **不使用 Box2D v3 的 SolverSet 数据迁移模型**  
> 特性: `[BurstCompile]`, Flag-based 零迁移

## 设计变更说明

原文档描述 Box2D v3 的 SolverSet 迁移模型 (在 AwakeSet ↔ SleepingSet 间 swap-remove 移动 BodySim/ContactSim/JointSim)。

**本框架采用 Flag-based 方案**, 原因:
1. Body 数据存储在 ECS Archetype Chunk 中, 不适合在 SolverSet 数组间移动
2. Flag + SleepMask 方案与 ECS "SIMD 全槽计算" 哲学一致
3. 零数据移动, 只翻 bit flag + 修改 SetIndex, 更简单且性能更优

---

## 1. 数据流对比

### Box2D v3 做法 (不采用)

```
休眠: awakeSet.BodySims → swap-remove → sleepSet.BodySims (数据移动)
唤醒: sleepSet.BodySims → swap-remove → awakeSet.BodySims (数据移动)
```

### 本框架做法

```
休眠:
  Body:    chunk.GetSleepMask(maskBytes)[row>>6] |= (1UL << (row&63))  (SleepMask 在 Payload 区, word 索引访问)
  Contact: contact.SetIndex = sleepSetIndex            (标记)
  Joint:   joint.SetIndex = sleepSetIndex              (标记)

唤醒:
  Body:    chunk.GetSleepMask(maskBytes)[row>>6] &= ~(1UL << (row&63)) (清除 SleepMask bit)
  Contact: contact.SetIndex = AwakeSet                 (标记)
  Joint:   joint.SetIndex = AwakeSet                   (标记)
```

---

## 2. SetIndex 语义 (简化: 单一 SleepingSet)

保留 Box2D v3 的 SetIndex 编号约定, 但仅用于逻辑标记, 不对应实际的数据数组。
**简化**: 所有休眠 island/contact/joint 统一使用 `SleepingSet = 3`, 不需要 per-island unique SetIndex。

```
SetIndex 0 = StaticSet     — static body (不参与 island)
SetIndex 1 = DisabledSet   — 禁用 body (手动管理)
SetIndex 2 = AwakeSet      — 活跃 body/contact/joint
SetIndex 3 = SleepingSet   — 所有休眠 (不区分具体 island)
```

### 与 Box2D v3 的区别

Box2D v3 使用 `FirstSleepingSet = 3` + per-island 递增分配, 每个休眠 island 拥有独立 SolverSet 数据数组。
本框架中:
- body 永远在 ECS Chunk (不迁移)
- contact/joint 永远在 SideStore (不迁移)
- 不存在需要按 SetIndex 索引的数据数组

因此 per-island unique SetIndex 没有实际用途。识别某个 contact 属于哪个 sleeping island, 通过 `contact.IslandId` 确定。

**消除的结构**:
- ~~`AllocateSleepingSetIndex()`~~ / ~~`FreeSleepingSetIndex()`~~ — 不再需要
- ~~`PhysicsWorld.FreeSleepingSetIndices`~~ (NativeList) — 不再需要
- ~~`PhysicsWorld.NextSleepingSetIndex`~~ (int) — 不再需要

休眠时直接赋常量: `island.SetIndex = SolverSetType.SleepingSet` (= 3)

---

## 3. 各数据类型的休眠/唤醒行为

### Body (ECS Chunk 内)

| 操作 | 行为 | 字段 |
|------|------|------|
| 休眠 | 设置 SleepMask (单一来源) | `GetSleepMask(maskBytes)[row>>6] \|= (1UL << (row&63))` |
| 唤醒 | 清除 SleepMask | `GetSleepMask(maskBytes)[row>>6] &= ~(1UL << (row&63))` |
| 查询 | 检查 SleepMask bit | `(GetSleepMask(maskBytes)[row>>6] & (1UL << (row&63))) != 0` |
| Solver | awakeMask 跳过 | `awakeMask = AliveMask[w] & ~SleepMask[w]` (per-word) |
| 数据移动 | **无** | Body 始终在原 Chunk 原 Slot |

**变更**: 不再维护 per-body `IsSleeping` flag, SleepMask 是休眠状态的单一来源。

### Contact (ContactStore SideStore 内)

| 操作 | 行为 | 字段 |
|------|------|------|
| 休眠 | 标记 SetIndex | `contact.SetIndex = SleepingSet (3)` |
| 唤醒 | 标记 SetIndex | `contact.SetIndex = AwakeSet (2)` |
| Solver | PrepareColoring 只着色 awake contact | `SetIndex == AwakeSet` 的才 AssignColor |
| 数据移动 | **无** | Contact 始终在 ContactStore 原 slot |

### Joint (JointStore SideStore 内)

与 Contact 对称。

---

## 4. ConstraintGraph 与 Sleep 的交互 (全量重建策略)

**设计变更**: 不使用增量 Remove/Add, 改为全量重建。

ConstraintPrepareSystem (#05) 每帧全量重建图着色:
- `PrepareColoring()`: 清空所有颜色
- 遍历所有 contact/joint, 仅对 `SetIndex == AwakeSet` 的执行 `AssignColor`
- Sleeping contact (SetIndex == SleepingSet) 自动被跳过

因此:
- **休眠时**: 只修改 `contact.SetIndex = SleepingSet`, 不调用 ConstraintGraph.Remove
- **唤醒时**: 只修改 `contact.SetIndex = AwakeSet`, 不调用 ConstraintGraph.Add
- 下帧 PrepareColoring 自动正确处理

**消除的接口**:
- ~~`ConstraintGraph.RemoveContact(contactId)`~~ — 不再需要
- ~~`ConstraintGraph.AddContact(contactId)`~~ — 不再需要
- ~~`ConstraintGraph.RemoveJoint(jointId)`~~ — 不再需要
- ~~`ConstraintGraph.AddJoint(jointId)`~~ — 不再需要

### 全量重建的性能

PrepareColoring 对所有 awake contact 重新着色, 开销:
- 1K awake contacts × 12 colors first-fit ≈ 0.02ms
- 这个开销在全量重建中已存在, 不因 sleep/wake 增加额外成本

---

## 5. 性能分析 (全量重建策略)

| 操作 | 复杂度 | 说明 |
|------|--------|------|
| 休眠 Body (翻 SleepMask bit) | O(1) per body | 定位 chunk+row 后, 两次位操作 |
| 休眠 Contact (SetIndex 赋值) | O(1) per contact | `SetIndex = SleepingSet(3)`, 无 ConstraintGraph 操作 |
| 休眠 Joint (SetIndex 赋值) | O(1) per joint | `SetIndex = SleepingSet(3)`, 无 ConstraintGraph 操作 |
| 整岛休眠 | O(body + contact + joint count) | 遍历 island 链表, 逐个翻 bit / 赋 SetIndex |
| 唤醒 Body (清 SleepMask bit) | O(1) per body | 两次位操作 + SleepTime 归零 |
| 唤醒 Contact (SetIndex 赋值) | O(1) per contact | `SetIndex = AwakeSet(2)`, 下帧 PrepareColoring 自动着色 |
| 唤醒 Joint (SetIndex 赋值) | O(1) per joint | `SetIndex = AwakeSet(2)`, 下帧 PrepareColoring 自动着色 |
| 整岛唤醒 | O(body + contact + joint count) | 遍历 island 链表 (无需即时 re-color) |
| 下帧着色开销 | 已含在 PrepareColoring 固定成本中 | 1K awake contacts × 12 色 first-fit ≈ 0.02ms |

典型场景 (50 body island 休眠): ~50 SleepMask bit flip + 100 SetIndex 赋值 ≈ 0.003ms。
无需 ConstraintGraph.Remove/Add 调用 (全量重建策略, 见 §4)。
