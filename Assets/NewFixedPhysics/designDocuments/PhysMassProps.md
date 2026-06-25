# PhysMassProps

## 开头综述

- 类型: `struct`
- 命名空间: `CustomECS.Physics`
- 说明: Body 逆质量 + 阻尼。Solver 和积分共读的 Body 常数参数。 32B = InvMass(8B) + InvInertia(8B) + LinDamping(8B) + AngDamping(8B) 合并自旧 PhysMassInv + PhysDamping, Solver/积分阶段共读常数。 Static body: InvMass=0, InvInertia=0 (零逆质量表示无穷大质量)。 功能: 质量/惯量/阻尼参数 — Gather → [BodySimSoA](BodySimSoA.md) / VelocityIntegration / Solver 内存布局: SoA (字段连续列) — InvMass[Cap] | InvInertia[Cap] | LinDamping[Cap] | AngDamping[Cap] 各列 64B 对齐。
- 源码位置:
  - [Components/BodyComponents.cs:67](../Components/BodyComponents.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `InvMass` | long | 数据成员，供类型方法读取或更新。 |
| `InvInertia` | long | 逆质量 (Q31.32, Static=0, Dynamic=1/mass) |
| `LinDamping` | long | 逆惯性矩 (Q31.32, Static=0) |
| `AngDamping` | long | 线性阻尼系数 (Q31.32, ≥0, 越大速度衰减越快) |

### 方法参数总览

未检测到显式方法。

### 内部引用

[BodySimSoA](BodySimSoA.md)
