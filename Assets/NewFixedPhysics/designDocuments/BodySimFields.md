# BodySimFields

## 开头综述

- 类型: `class`
- 命名空间: `CustomECS.Physics`
- 说明: [BodySimSoA](BodySimSoA.md) 字段索引常量 (Transient 模式)。 存储 Solver 过程中的质量/阻尼/力/[Transform](Transform.md)/标志, 15 字段, 混合尺寸。 每 Body: 12×8B (long) + 2×1B (byte) + 1×4B (int) = 102B (SoA 各数组独立分配, 无 struct padding)。 SimIndex 0 为哨兵 (InvMass=0, InvInertia=0, 全部字段为零)。 功能: 定义 [BodySimSoA](BodySimSoA.md) 各 SoA 数组在 SideStoreBlock 中的字段索引。
- 源码位置:
  - [Solver/BodySoAFields.cs:77](../Solver/BodySoAFields.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `PosX` | int | 数据成员，供类型方法读取或更新。 |
| `PosY` | int | 帧起始位置 X (8B, Q31.32)。Gather 时从 ECS [PhysTransform](PhysTransform.md) 复制。 功能: ConstraintPrepare 读 — 计算世界锚点。 |
| `RotC` | int | 帧起始位置 Y (8B, Q31.32)。 功能: 同 PosX。 |
| `RotS` | int | 帧起始旋转余弦 (8B, Q31.32)。 功能: ConstraintPrepare 读 — 旋转锚点到世界空间。 |
| `InvMass` | int | 帧起始旋转正弦 (8B, Q31.32)。 功能: 同 RotC。 |
| `InvInertia` | int | 逆质量 (8B, Q31.32)。Static/Kinematic = 0。 功能: ConstraintPrepare 缓存到 [FPW4](FPW4.md); IntegrateVel 读 (力→速度)。 |
| `LinDamping` | int | 逆惯性 (8B, Q31.32)。Static/Kinematic = 0。 功能: 同 InvMass。 |
| `AngDamping` | int | 线性阻尼系数 (8B, Q31.32)。 功能: IntegrateVel 读 — Padé 阻尼近似 linDamp = 1/(1+h*LinDamping)。 |
| `GravityScale` | int | 角阻尼系数 (8B, Q31.32)。 功能: IntegrateVel 读 — Padé 阻尼近似 angDamp = 1/(1+h*AngDamping)。 |
| `ForceX` | int | 重力缩放因子 (8B, Q31.32)。Static = 0。 功能: IntegrateVel 读 — dv += h * gravityScale * gravity。 |
| `ForceY` | int | 累积外力 X (8B, Q31.32)。 功能: IntegrateVel 读 — dv += h * invMass * forceX。Scatter 后清零。 |
| `Torque` | int | 累积外力 Y (8B, Q31.32)。 功能: 同 ForceX。 |
| `Flags` | int | 累积力矩 (8B, Q31.32)。 功能: IntegrateVel 读 — dw += h * invInertia * torque。Scatter 后清零。 |
| `IsSpeedCapped` | int | Body 标志位 (1B)。bit0=IsBullet, bit1=FixedRotation, bit2=AllowFastRotation。 功能: IntegrateVel 读 (角速度钳制跳过 AllowFastRotation); CCD 读 (IsBullet)。 |
| `SimToEntity` | int | 本帧速度是否被钳制 (1B)。IntegrateVel 写, CCD 读, Finalize 清零。 功能: CCD 收集高速 body 条件: (IsBullet \|\| IsSpeedCapped)。 |
| `FieldCount` | int | simIndex → entityIndex 反向映射 (4B, int)。Scatter 用于写回 ECS Chunks。 功能: [ScatterFinalizeJob](ScatterFinalizeJob.md) 通过 SimToEntity[simIndex] 定位 ECS entity。 |
| `ElemSizes` | int[] | 字段总数。15 字段: 12×8B + 2×1B + 1×4B = 102B/body。 |

### 方法参数总览

未检测到显式方法。

### 内部引用

[BodySimSoA](BodySimSoA.md), [FPW4](FPW4.md), [PhysTransform](PhysTransform.md), [ScatterFinalizeJob](ScatterFinalizeJob.md), [Transform](Transform.md)
