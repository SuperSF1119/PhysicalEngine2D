# ContactCandidate

## 开头综述

- 类型: `struct`
- 命名空间: `CustomECS.Physics`
- 说明: NarrowPhase 碰撞候选结果。由 [NarrowPhasePerCellJob](NarrowPhasePerCellJob.md) 产出, [MergeContactsJob](MergeContactsJob.md) 消费合并到 [ContactStore](ContactStore.md)。 PackedShapeIdA/B 使用 OrigPackedShapeIds (EntityIndex(24)|SlotIndex(8)) 作为全局唯一 Key。 对应文档: Docs/Modules/M02/NarrowPhaseJob.md §ContactCandidate
- 源码位置:
  - [Collision/NarrowPhaseTypes.cs:40](../Collision/NarrowPhaseTypes.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `PackedShapeIdA` | int | 数据成员，供类型方法读取或更新。 |
| `PackedShapeIdB` | int | Shape A 的 PackedShapeId (EntityIndex(24)\|SlotIndex(8)), 来自 buf.OrigPackedShapeIds |
| `BodyIndexA` | int | Shape B 的 PackedShapeId |
| `BodyIndexB` | int | Body A Entity 索引 (来自 buf.BodyIndices) |
| `Manifold` | [Manifold](Manifold.md) | Body B Entity 索引 |
| `MixedFriction` | long | 碰撞流形 (PointCount, Normal, Point1/Point2) |
| `MixedRestitution` | long | 混合后的摩擦系数 ([FP](FP.md).RawValue, Q31.32) |
| `PairTypeTag` | byte | 混合后的恢复系数 ([FP](FP.md).RawValue, Q31.32) |
| `FlagsA` | byte | 候选对类型: [PairType](PairType.md).DD 或 [PairType](PairType.md).DS |
| `FlagsB` | byte | Shape A 标志位 (含 Sensor 等) |
| `Cache` | [DistanceCache](DistanceCache.md) | Shape B 标志位 |

### 方法参数总览

未检测到显式方法。

### 内部引用

[ContactStore](ContactStore.md), [DistanceCache](DistanceCache.md), [FP](FP.md), [Manifold](Manifold.md), [MergeContactsJob](MergeContactsJob.md), [NarrowPhasePerCellJob](NarrowPhasePerCellJob.md), [PairType](PairType.md)
