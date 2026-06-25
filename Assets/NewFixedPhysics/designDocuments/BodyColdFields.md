# BodyColdFields

## 开头综述

- 类型: `class`
- 命名空间: `CustomECS.Physics`
- 说明: Body 冷数据 SoA 字段索引常量。通过 SideStoreBlock.GetArray&lt;T&gt;(fieldIndex) 访问。 所有字段由 SideStoreBlock (IndexMapped 模式) 统一管理, 按 EntityIndex 直接索引。 这些字段由 island 管理系统 (M06) 通过链表随机遍历访问, 不适合放入 ECS Chunk (会降低 Chunk 容量且浪费 SIMD 带宽)。 字段贡献: M02 (NoCollideBodyIds), M03A ([Island](Island.md) 链表), M05 (LocalCenter), M06 (Sleep/Wake), M04 (MoveEvents)
- 源码位置:
  - [Components/BodyColdData.cs:21](../Components/BodyColdData.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `IslandId` | int | 数据成员，供类型方法读取或更新。 |
| `IslandPrev` | int | 所属 island ID (NullIndex=-1 表示 static body 不参与 island)。 功能: M03A 岛屿拓扑 — island body 链表归属标识 |
| `IslandNext` | int | island body 链表前驱 (-1 = 链表头)。 功能: M03A 岛屿拓扑 — DFS 遍历 / island 合并分裂 |
| `HeadContactKey` | int | island body 链表后继 (-1 = 链表尾)。 功能: M03A 岛屿拓扑 — DFS 遍历 / island 合并分裂 |
| `HeadJointKey` | int | contact 边链表头 (contactId &lt;&lt; 1 \| edgeIndex, -1 = 无)。 功能: M06 DFS 分裂 — 遍历 body 的所有 contact 边 |
| `ContactCount` | int | joint 边链表头 ([PackedJointRef](PackedJointRef.md), -1 = 无)。 功能: M06 DFS 分裂 — 遍历 body 的所有 joint 边 |
| `JointCount` | int | 该 body 参与的 contact 数。 功能: 快速统计 — DestroyBody / island 管理 |
| `LocalCenterX` | int | 该 body 参与的 joint 数。 功能: 快速统计 — DestroyBody / island 管理 |
| `LocalCenterY` | int | 质心相对于 body 原点的本地偏移 X (Q31.32)。 单 Shape: LocalCenter = Shape Centroid; 多 Shape: 合并质心 ([MassComputation](MassComputation.md) 重算)。 功能: M05 Joint Prepare — AnchorA = [Rot](Rot.md)(Q, LocalAnchorA - LocalCenter) |
| `SleepTime` | int | 质心相对于 body 原点的本地偏移 Y (Q31.32)。 功能: M05 Joint Prepare + M07 CCD [Sweep](Sweep.md) 数据构建 |
| `SleepThreshold` | int | 累积低速时间 (Q31.32, 秒)。低于阈值时累加, 超速时清零。 功能: M06 休眠判定 — [SleepIslandSystem](SleepIslandSystem.md) #12 计时器 |
| `Flags` | int | per-body 休眠速度阈值 (Q31.32)。可覆盖全局 [PhysicsSettings](PhysicsSettings.md).SleepLinearThreshold。 功能: M06 per-body 休眠阈值 — 允许不同 body 有不同的休眠灵敏度 |
| `ColdBodyType` | int | Body 冷数据标志位 ([BodyColdFlags](BodyColdFlags.md))。 功能: M06 标记/休眠开关 / M04 事件开关 / Disable 权威来源 |
| `UserData` | int | Body 类型 ([BodyType](BodyType.md) 枚举值, byte)。冗余存储, 消除 island 遍历中的 ECS Chunk 随机访问。 功能: island 链表遍历时避免 EntityStore→Chunk→SoA 2-3 次指针跳转 |
| `NoCollideBodyIds` | int | 用户自定义数据 (ulong)。 功能: 用户数据透传 — 游戏逻辑关联数据 |
| `FieldCount` | int | 禁止碰撞的 Body 索引列表 (int4 = 16B, 最多 4 个)。 未使用 slot 填充 -1 (永不匹配)。由 [JointStore](JointStore.md) 维护 (CollideConnected=false 时写入)。 [PairFindingJob](PairFindingJob.md).EnsureGathered 复制到 [CellNarrowBuffer](CellNarrowBuffer.md).NoCollideBodyIds, [NarrowPhasePerCellJob](NarrowPhasePerCellJob.md).ShouldCollideFullBatch4 执行 SIMD 比较过滤。 功能: M02 NarrowPhase 连体过滤 — 抑制关节连接体间的碰撞 |
| `ElemSizes` | int[] | 总字段数 (用于 SideStoreSchema 创建)。 |

### 方法参数总览

未检测到显式方法。

### 内部引用

[BodyColdFlags](BodyColdFlags.md), [BodyType](BodyType.md), [CellNarrowBuffer](CellNarrowBuffer.md), [Island](Island.md), [JointStore](JointStore.md), [MassComputation](MassComputation.md), [NarrowPhasePerCellJob](NarrowPhasePerCellJob.md), [PackedJointRef](PackedJointRef.md), [PairFindingJob](PairFindingJob.md), [PhysicsSettings](PhysicsSettings.md), [Rot](Rot.md), [SleepIslandSystem](SleepIslandSystem.md), [Sweep](Sweep.md)
