# BVHNode

## 开头综述

- 类型: `struct`
- 命名空间: `CustomECS.Physics`
- 说明: BVH 树节点。Q16.16 [AABB](AABB.md) + 64-bit ProxyData + 树结构字段。 52B, 低于 64B cache line, 保证单次加载命中全部热数据。 功能: 存储 per-proxy 的 FatAABB、碰撞过滤位和 ProxyData (PackedShapeId + AnchorCell)。 对应文档: Docs/Modules/M02/PerCellBVH.md §2.2
- 源码位置:
  - [BroadPhase/CellBVHTree.cs:28](../BroadPhase/CellBVHTree.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `MinX` | int | 数据成员，供类型方法读取或更新。 |
| `MinY` | int | FatAABB 最小 X (Q16.16 int32) |
| `MaxX` | int | FatAABB 最小 Y (Q16.16 int32) |
| `MaxY` | int | FatAABB 最大 X (Q16.16 int32) |
| `CategoryBits` | ulong | FatAABB 最大 Y (Q16.16 int32) |
| `ProxyData` | long | 碰撞过滤 CategoryBits (与查询 maskBits 做 AND 过滤) |
| `Child1` | int | 64-bit proxy 数据: [0:31] PackedShapeId, [32:47] AnchorCell, [48:63] Reserved。 仅叶节点有效。Phase B pairCallback 从此字段直接解包 AnchorCell 去重。 |
| `Child2` | int | 左子节点索引 (NullNode = -1 表示叶节点) |
| `Parent` | int | 右子节点索引 |
| `Height` | int | 父节点索引 (NullNode = -1 表示根节点) |
| `NextFree` | int | 子树高度 (叶 = 0, 内部 = max(child1.h, child2.h) + 1) |
| `IsLeaf` | bool | 空闲链表下一节点 (仅释放后有效, 活跃节点此字段无意义) |

### 方法参数总览

未检测到显式方法。

### 内部引用

[AABB](AABB.md)
