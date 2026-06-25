# ManifoldPoint

## 开头综述

- 类型: `struct`
- 命名空间: `CustomECS.Physics`
- 说明: 单个碰撞接触点。[Manifold](Manifold.md) 包含 1-2 个 ManifoldPoint。 功能: NarrowPhase 碰撞检测的细粒度输出。每个接触点记录: - 世界空间接触位置 (Point) - 双方锚点 (AnchorA/B, 本地空间, 用于 warm start 位置校正) - 穿透深度 (Separation, 正=重叠) - 上一帧求解冲量 (NormalImpulse/TangentImpulse, warm start) - 跨帧匹配 ID (Id, ushort, 用于接触点持续性追踪)
- 源码位置:
  - [Collision/ManifoldTypes.cs:39](../Collision/ManifoldTypes.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `Point` | [FVector2](FVector2.md) | 数据成员，供类型方法读取或更新。 |
| `AnchorA` | [FVector2](FVector2.md) | 接触点位置 (世界空间, Shape B 表面上) |
| `AnchorB` | [FVector2](FVector2.md) | 锚点 A (本地空间, Shape A 表面, warm start 位置校正) |
| `Separation` | [FP](FP.md) | 锚点 B (本地空间, Shape B 表面, warm start 位置校正) |
| `NormalImpulse` | [FP](FP.md) | 穿透深度 (Q31.32, 正=重叠, 负=分离) |
| `TangentImpulse` | [FP](FP.md) | 法向冲量 (Q31.32, warm start, 上一帧求解结果) |
| `MaxNormalImpulse` | [FP](FP.md) | 切向冲量 (Q31.32, warm start, 上一帧求解结果) |
| `NormalVelocity` | [FP](FP.md) | 最大法向冲量 (Q31.32, 用于 restitution 阈值判定) |
| `Id` | ushort | 法向速度 (Q31.32, 碰撞时的相对法向速度投影) |
| `Persisted` | bool | 接触点 ID (跨帧匹配 warm start, 由碰撞函数根据特征边/顶点生成) |

### 方法参数总览

未检测到显式方法。

### 内部引用

[FP](FP.md), [FVector2](FVector2.md), [Manifold](Manifold.md)
