# CellTrackerFields

## 开头综述

- 类型: `class`
- 命名空间: `CustomECS.Physics`
- 说明: CellTracker SoA 字段索引常量。通过 [CellTrackerStore](CellTrackerStore.md).Block.GetArray / GetArrayRaw 访问。 每个 Shape 对应一个 CellTracker 记录, 最多跨 MaxCellSpan 个 Cell。 对应文档: Docs/Modules/Infrastructure/[CellTrackerStore](CellTrackerStore.md).md §2
- 源码位置:
  - [BroadPhase/CellTrackerStore.cs:23](../BroadPhase/CellTrackerStore.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `ProxyKeys` | int | 数据成员，供类型方法读取或更新。 |
| `CellIndices` | int | per-Shape ProxyKey 数组 (MaxCellSpan × int32 = 16B)。 ProxyKeys[id * MaxCellSpan + slot]: slot 位置的 BVH proxy key, -1 = 无效。 Phase A CreateProxy 写回; destroyList 中携带旧 ProxyKey; Post-A remap。 |
| `CellCounts` | int | per-Shape CellIndex 数组 (MaxCellSpan × int32 = 16B)。 CellIndices[id * MaxCellSpan + slot]: 该 slot 对应的全局 cellIdx, -1 = 无效。 slot 是 Shape 覆盖 Cell 列表的紧凑下标, 不可从 slot/FatAABB 反推 cellIdx。 Pre-A 只读; Post-A 写入 newCellIndices 并 remap。 |
| `TreeTypes` | int | per-Shape 活跃 Cell 数量 (byte, 1B)。 Post-A [CellTrackerFinalizeJob](CellTrackerFinalizeJob.md) 更新。Pre-A 读取用于遍历旧 ProxyKeys/CellIndices。 |
| `FieldCount` | int | per-Shape 树类型标记 (byte, 1B)。0 = StaticTree, 1 = DynamicTree。 AddShape 时设置; Post-A 更新。 |
| `ElemSizes` | int[] | 字段总数。 |

### 方法参数总览

未检测到显式方法。

### 内部引用

[CellTrackerFinalizeJob](CellTrackerFinalizeJob.md), [CellTrackerStore](CellTrackerStore.md)
