# ShapeCold

## 开头综述

- 类型: `struct`
- 命名空间: `CustomECS.Physics`
- 说明: Shape 低频冷数据布局 (每 Shape Slot 一份)。Create/Destroy/BVH/Query 时访问。 纯数据 struct, 不实现 IEcsComponent。运行时指针转换: ShapeCold* arr = (ShapeCold*)(companionSlotPtr + Cap * 64) 64B = Density(8B) + CentroidX(8B) + CentroidY(8B) + FatAABB(16B) + CellTrackerId(4B) + Revision(2B) + Pad(2B) + UserData(8B) + UserId(8B) 功能: 密度/质心/FatAABB/BVH跟踪/版本号 — Pre-A (FatAABB) / [MassComputation](MassComputation.md) / WorldQuery
- 源码位置:
  - [Components/ShapeCompanionComponents.cs:93](../Components/ShapeCompanionComponents.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `Density` | long | 数据成员，供类型方法读取或更新。 |
| `CentroidX` | long | 密度 (Q31.32, Mass = Density × Area) |
| `CentroidY` | long | 本地质心 X (Q31.32, [MassComputation](MassComputation.md) 计算) |
| `FatMinX` | int | 本地质心 Y (Q31.32) |
| `FatMinY` | int | 胖 [AABB](AABB.md) 左边界 (int32, 含 FatAABBMargin 膨胀, BVH proxy 用) |
| `FatMaxX` | int | 胖 [AABB](AABB.md) 下边界 |
| `FatMaxY` | int | 胖 [AABB](AABB.md) 右边界 |
| `CellTrackerId` | int | 胖 [AABB](AABB.md) 上边界 |
| `Revision` | ushort | [CellTrackerStore](CellTrackerStore.md) 索引 (-1 = 未注册), per-Cell BVH proxy 追踪 |
| `Pad` | ushort | 代际版本号, 回收时递增, 防止悬空 [ShapeHandle](ShapeHandle.md) 访问已释放槽位 |
| `UserData` | ulong | 对齐填充 (2B) |
| `UserId` | ulong | 用户自定义数据 |

### 方法参数总览

未检测到显式方法。

### 内部引用

[AABB](AABB.md), [CellTrackerStore](CellTrackerStore.md), [MassComputation](MassComputation.md), [ShapeHandle](ShapeHandle.md)
