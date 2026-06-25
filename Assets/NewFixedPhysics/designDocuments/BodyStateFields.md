# BodyStateFields

## 开头综述

- 类型: `class`
- 命名空间: `CustomECS.Physics`
- 说明: [BodyStateSoA](BodyStateSoA.md) 字段索引常量 (Transient 模式)。 存储 Solver 过程中的速度 + 增量位移/旋转, 56B/body (7 × 8B long)。 SimIndex 0 为哨兵 (全零, DeltaRotationC = [FP](FP.md).One, Static body 引用此处)。 功能: 定义 [BodyStateSoA](BodyStateSoA.md) 各 SoA 数组在 SideStoreBlock 中的字段索引, [BodyStateSoA](BodyStateSoA.md).Create 通过 SideStoreSchema 使用此定义。
- 源码位置:
  - [Solver/BodySoAFields.cs:21](../Solver/BodySoAFields.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `VelocityX` | int | 数据成员，供类型方法读取或更新。 |
| `VelocityY` | int | 线速度 X (8B, Q31.32)。 功能: TGS 子步全程 R/W — IntegrateVel 写, Solve/WarmStart/Restitution R/W。 |
| `AngularVelocity` | int | 线速度 Y (8B, Q31.32)。 功能: 同 VelocityX。 |
| `DeltaPositionX` | int | 角速度 (8B, Q31.32, rad/s)。 功能: 同 VelocityX。 |
| `DeltaPositionY` | int | 增量位移 X (8B, Q31.32)。子步积分累积, Gather 时初始化为 0。 功能: IntegratePos 写, Solve 读 (计算分离量 s), Scatter 读 (写回 ECS)。 |
| `DeltaRotationC` | int | 增量位移 Y (8B, Q31.32)。 功能: 同 DeltaPositionX。 |
| `DeltaRotationS` | int | 增量旋转 cos (8B, Q31.32)。Gather 时初始化为 [FP](FP.md).One (cos(0)=1)。 功能: IntegratePos 写 (旋转合成), Solve 读 (锚点旋转), Scatter 读。 |
| `FieldCount` | int | 增量旋转 sin (8B, Q31.32)。Gather 时初始化为 0 (sin(0)=0)。 功能: 同 DeltaRotationC。 |
| `ElemSizes` | int[] | 字段总数。7 字段 × 8B = 56B/body。 |

### 方法参数总览

未检测到显式方法。

### 内部引用

[BodyStateSoA](BodyStateSoA.md), [FP](FP.md)
