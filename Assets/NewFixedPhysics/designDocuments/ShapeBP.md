# ShapeBP

## 开头综述

- 类型: `struct`
- 命名空间: `CustomECS.Physics`
- 说明: BroadPhase 热数据布局 (每 Shape Slot 一份)。每帧每 Shape 必读。 纯数据 struct, 不实现 IEcsComponent。仅用于运行时指针转换: ShapeBP* arr = (ShapeBP*)(companionSlotPtr + 0) 32B = [ShapeType](ShapeType.md)(1B) + Flags(1B) + GroupIndex(2B) + CategoryBits(4B) + MaskBits(4B) + LocalMinX(4B) + LocalMinY(4B) + LocalMaxX(4B) + LocalMaxY(4B) + Pad(4B) 功能: 碰撞过滤 (M01) + 本地 [AABB](AABB.md) — BroadPhase Pre-A / Phase B Gather / NarrowPhase 过滤
- 源码位置:
  - [Components/ShapeCompanionComponents.cs:40](../Components/ShapeCompanionComponents.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `ShapeType` | byte | 数据成员，供类型方法读取或更新。 |
| `Flags` | byte | 形状类型 ([ShapeType](ShapeType.md) 枚举值) |
| `GroupIndex` | short | 标志位 ([ShapeBPFlags](ShapeBPFlags.md): Sensor / [ContactEvents](ContactEvents.md) / [SensorEvents](SensorEvents.md) / HitEvents / PreSolve) |
| `CategoryBits` | uint | 碰撞组索引 (M01 [FixedFilter](FixedFilter.md).GroupIndex, 正值=同组必碰, 负值=同组互斥) |
| `MaskBits` | uint | 碰撞类别位 (M01 [FixedFilter](FixedFilter.md).CategoryBits, 32 层) |
| `LocalMinX` | int | 碰撞掩码位 (M01 [FixedFilter](FixedFilter.md).MaskBits, 32 层) |
| `LocalMinY` | int | 本地空间 [AABB](AABB.md) 左边界 (int32 量化, 创建时一次性计算) |
| `LocalMaxX` | int | 本地空间 [AABB](AABB.md) 下边界 |
| `LocalMaxY` | int | 本地空间 [AABB](AABB.md) 右边界 |
| `Pad` | int | 本地空间 [AABB](AABB.md) 上边界 |

### 方法参数总览

未检测到显式方法。

### 内部引用

[AABB](AABB.md), [ContactEvents](ContactEvents.md), [FixedFilter](FixedFilter.md), [SensorEvents](SensorEvents.md), [ShapeBPFlags](ShapeBPFlags.md), [ShapeType](ShapeType.md)
