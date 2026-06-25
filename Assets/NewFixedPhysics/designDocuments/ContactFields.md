# ContactFields

## 开头综述

- 类型: `class`
- 命名空间: `CustomECS.Physics`
- 说明: Contact SoA 字段索引常量。通过 [ContactStore](ContactStore.md).Block.GetArrayRaw(fieldIndex) 访问。 字段 0: Flags — 生命周期 + 事件标志 (int, 4B, 位定义见 ); 字段 1-3: [Island](Island.md) 拓扑 (M03A); 字段 4-5: Body Edge (身份+链表); 字段 6-7: Material (摩擦/恢复); 字段 8: Manifolds (碰撞流形 AoS, sizeof([Manifold](Manifold.md)) per slot); 字段 9: Caches (GJK warm-start, sizeof([DistanceCache](DistanceCache.md)) per slot)。
- 源码位置:
  - [Stores/ContactStore.cs:78](../Stores/ContactStore.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `Flags` | int | 数据成员，供类型方法读取或更新。 |
| `IslandPrev` | int | Contact 状态标志 (int, 4B)。位定义: 。 SimFlags(bits 0-7) + ContactFlags(bits 8-15) + FrameAlive(bit 16)。 |
| `IslandNext` | int | [Island](Island.md) contact 链表前驱 (int, 4B)。NullIndex(-1) = 链表头。 功能: [IslandStore](IslandStore.md).UnlinkContact/LinkContact 操作。 |
| `IslandId` | int | [Island](Island.md) contact 链表后继 (int, 4B)。NullIndex(-1) = 链表尾。 功能: [IslandStore](IslandStore.md).UnlinkContact/LinkContact 操作。 |
| `EdgeBodies` | int | 所属 island ID (int, 4B)。NullIndex(-1) = 未归属。 功能: MergeContactList 更新归属 + SplitSingleIsland 迁移判断。 |
| `EdgeNextKeys` | int | 每条 contact 的两端 body EntityIndex (int×2, 8B per slot)。 索引: EdgeBodies[contactId*2+0]=bodyA, EdgeBodies[contactId*2+1]=bodyB。 功能: DFS Split 边遍历 + ConstraintPrepare 读取 body 引用。 |
| `Friction` | int | per-body contact 边链表的下一条 contactKey (int×2, 8B per slot)。 索引: EdgeNextKeys[contactId*2+edgeIndex] = 同 body 的下一条 contactKey。 contactKey 编码: contactId&lt;&lt;1 \| edgeIndex。NullIndex(-1) = 链表末端。 功能: DFS Split 边遍历沿 per-body contact 链表前进。 |
| `Restitution` | int | 混合摩擦系数 (long = [FP](FP.md).RawValue, 8B per slot)。 功能: [MergeContactsJob](MergeContactsJob.md) 材质混合写入; ConstraintPrepare 读取 → [FPW4](FPW4.md).Friction。 |
| `Manifolds` | int | 混合恢复系数 (long = [FP](FP.md).RawValue, 8B per slot)。 功能: [MergeContactsJob](MergeContactsJob.md) 材质混合写入; ApplyRestitution 读取 → 弹性恢复速度。 |
| `Caches` | int | 碰撞流形 AoS ([Manifold](Manifold.md), ~216B per slot)。 功能: [MergeContactsJob](MergeContactsJob.md) 写入碰撞结果; Prepare 读取构建 [FPW4](FPW4.md); StoreImpulses 写回冲量 (warm start 供下帧)。 |
| `ContactKey` | int | GJK warm-start 缓存 ([DistanceCache](DistanceCache.md), 8B per slot)。 功能: [NarrowPhasePerCellJob](NarrowPhasePerCellJob.md) 并发只读 TryGetCache; [MergeContactsJob](MergeContactsJob.md) 写回。 |
| `PackedShapeIds` | int | PackedContactKey (long, 8B per slot)。64-bit 碰撞键, 与 ContactMap 的 key 一致。 编码: ((long)min(shapeA,shapeB) &lt;&lt; 32) \| (uint)max(shapeA,shapeB)。 功能: SweepStale 释放时 O(1) ContactMap.Remove(key), 替代 O(n) 反向查找。 |
| `SetIndex` | int | 原始 PackedShapeId 对 (int×2, 8B per slot)。保持 [ContactCandidate](ContactCandidate.md) 中的 A/B 顺序。 索引: PackedShapeIds[contactIdx*2+0]=shapeA, PackedShapeIds[contactIdx*2+1]=shapeB。 编码: EntityIndex(24)\|SlotIndex(8), 与 BroadPhase OrigPackedShapeIds 一致。 功能: M04 [EventCollectionSystem](EventCollectionSystem.md) 构造正确的 [ShapeHandle](ShapeHandle.md) (EntityIndex + SlotIndex + Revision 查询)。 |
| `FieldCount` | int | SetIndex (byte, 1B per slot)。M06 贡献: Sleep/Wake 时标记 AwakeSet(2) / SleepingSet(3)。 PrepareColoring 仅对 SetIndex == AwakeSet(2) 的 contact 着色 (跳过 sleeping)。 创建时初始化为 AwakeSetIndex(2)。休眠时设为 SleepingSetIndex(3)。唤醒时恢复 AwakeSetIndex(2)。 功能: M06 休眠/唤醒 — contact 状态标记 (不迁移数据, 只翻标记)。 |
| `ManifoldSize` | int | 当前字段总数。 |
| `DistanceCacheSize` | int | [Manifold](Manifold.md) 结构体字节大小。[ManifoldPoint](ManifoldPoint.md)(96B)×2 + [FVector2](FVector2.md)(16B) + int(4B) = 212B → pad to 216B。 |
| `ElemSizes` | int[] | [DistanceCache](DistanceCache.md) 结构体字节大小。ushort(2B) + [FixedArray3](FixedArray3.md) byte ×2 (6B) = 8B。 |

### 方法参数总览

未检测到显式方法。

### 内部引用

[ContactCandidate](ContactCandidate.md), [ContactStore](ContactStore.md), [DistanceCache](DistanceCache.md), [EventCollectionSystem](EventCollectionSystem.md), [FP](FP.md), [FPW4](FPW4.md), [FVector2](FVector2.md), [FixedArray3](FixedArray3.md), [Island](Island.md), [IslandStore](IslandStore.md), [Manifold](Manifold.md), [ManifoldPoint](ManifoldPoint.md), [MergeContactsJob](MergeContactsJob.md), [NarrowPhasePerCellJob](NarrowPhasePerCellJob.md), [ShapeHandle](ShapeHandle.md)
