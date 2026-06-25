# DistanceJointCreateDesc

## 开头综述

- 类型: `struct`
- 命名空间: `CustomECS.Physics`
- 说明: 距离关节创建参数 (局部锚点为 body 空间, 相对 body 原点)。 功能: `CreateDistanceJoint` 输入。
- 源码位置:
  - [Joints/JointLifecycle.cs:20](../Joints/JointLifecycle.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `BodyA` | [BodyHandle](BodyHandle.md) | 数据成员，供类型方法读取或更新。 |
| `BodyB` | [BodyHandle](BodyHandle.md) | 刚体 A 句柄。 |
| `LocalAnchorAx` | [FP](FP.md) | 刚体 B 句柄。 |
| `LocalAnchorAy` | [FP](FP.md) | 锚点 A 局部 X (Q31.32)。 |
| `LocalAnchorBx` | [FP](FP.md) | 锚点 A 局部 Y。 |
| `LocalAnchorBy` | [FP](FP.md) | 锚点 B 局部 X。 |
| `Length` | [FP](FP.md) | 锚点 B 局部 Y。 |
| `EnableLimit` | bool | 目标/静长弧长 (Q31.32); 弹簧时为平衡长度。 |
| `MinLength` | [FP](FP.md) | 为 true 时启用 / 不等式极限。 |
| `MaxLength` | [FP](FP.md) | 距离下限 (需 ≤  当启用极限)。 |
| `EnableSpring` | bool | 距离上限。 |
| `Hertz` | [FP](FP.md) | 为 true 时沿轴使用 Hertz/DampingRatio 软约束 (隐式弹簧-阻尼)。 |
| `DampingRatio` | [FP](FP.md) | 弹簧频率 Hz (仅  时; 0 则退化为刚性)。 |
| `CollideConnected` | bool | 阻尼比 (通常 0.5~1)。 |

### 方法参数总览

未检测到显式方法。

### 内部引用

[BodyHandle](BodyHandle.md), [FP](FP.md)
