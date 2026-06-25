# DistanceJointColumns

## 开头综述

- 类型: `class`
- 命名空间: `CustomECS.Physics`
- 说明: Distance 关节 Per-Type SoA 中类型特有列下标 (列元素均为 long, Q31.32 或原始位型)。 计划: impl-m05 — M05。 文档: Docs/Modules/M05/JointTypes.md §DistanceJointSoA。 功能: Prepare/Solve 通过列下标读写, 避免魔法数。
- 源码位置:
  - [Stores/JointStore.cs:358](../Stores/JointStore.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `LocalAnchorAX` | int | 数据成员，供类型方法读取或更新。 |
| `LocalAnchorAY` | int | 局部锚点 A.X (相对 body 原点, Q31.32)。 |
| `LocalAnchorBX` | int | 局部锚点 A.Y。 |
| `LocalAnchorBY` | int | 局部锚点 B.X。 |
| `Length` | int | 局部锚点 B.Y。 |
| `Impulse` | int | 目标长度 (Q31.32)。 |
| `WorldAnchorAX` | int | 累积标量冲量 (暖启动 / 写回)。 |
| `WorldAnchorAY` | int | 世界锚点 A.X (Prepare 写)。 |
| `WorldAnchorBX` | int | 世界锚点 A.Y。 |
| `WorldAnchorBY` | int | 世界锚点 B.X。 |
| `Ux` | int | 世界锚点 B.Y。 |
| `Uy` | int | 单位方向 U.X (B→A 分离方向归一化)。 |
| `EffectiveMassInv` | int | 单位方向 U.Y。 |
| `Bias` | int | 有效质量逆 1/K (Q31.32)。 |
| `MinLength` | int | Baumgarte 偏置缓存 (可选; 主路径在 Solve 按当前弧长重算)。 |
| `MaxLength` | int | 距离下限 (Q31.32), `EnableLimit` 时有效。 |
| `Hertz` | int | 距离上限 (Q31.32)。 |
| `DampingRatio` | int | 弹簧频率 Hz (0 则退化为刚性等式)。 |
| `SoftBiasRate` | int | 弹簧阻尼比 (通常 0.5~1)。 |
| `SoftMassScale` | int | 弹簧 [Softness](Softness.md).BiasRate (Prepare 由 Hertz/Damping 与子步 h 写入)。 |
| `SoftImpulseScale` | int | 弹簧 [Softness](Softness.md).MassScale。 |
| `ConfigFlags` | int | 弹簧 [Softness](Softness.md).ImpulseScale。 |
| `ImpulseLower` | int | 位型 (long 存 int)。 |
| `ImpulseUpper` | int | 下限不等式累积冲量 (≥0)。 |

### 方法参数总览

未检测到显式方法。

### 内部引用

[Softness](Softness.md)
