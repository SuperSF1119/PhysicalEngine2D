# ChainSegment

## 开头综述

- 类型: `struct`
- 命名空间: `CustomECS.Physics`
- 说明: 链段碰撞基元。一个 [Segment](Segment.md) + 两个 Ghost 顶点 (来自链中相邻段)。 ~52B = Ghost1(16B) + [Segment](Segment.md)(32B) + Ghost2(16B) + ChainId(4B) Ghost 顶点用于消除链条内部碰撞 (法线平滑 + Gauss-map 分类)。 ECS 存储: 对应 ChainSegGeo_N (96B, 含预计算 Direction/Length)。 功能: 链段碰撞对 (ChC/ChCp/ChP) 的参数。ChCp/ChP 使用 GJK warm-start (需 ref [DistanceCache](DistanceCache.md))。
- 源码位置:
  - [Collision/Shapes/ShapeTypes.cs:187](../Collision/Shapes/ShapeTypes.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `Ghost1` | [FVector2](FVector2.md) | 数据成员，供类型方法读取或更新。 |
| `Segment` | [Segment](Segment.md) | 前一段的远端点 (Ghost, 用于法线平滑) |
| `Ghost2` | [FVector2](FVector2.md) | 核心线段 |
| `ChainId` | int | 后一段的远端点 (Ghost, 用于法线平滑) |

### 方法参数总览

未检测到显式方法。

### 内部引用

[DistanceCache](DistanceCache.md), [FVector2](FVector2.md), [Segment](Segment.md)
