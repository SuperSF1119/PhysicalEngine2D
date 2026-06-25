# ContactConstraint

## 开头综述

- 类型: `struct`
- 命名空间: `CustomECS.Physics`
- 说明: 标量接触约束。overflow 桶中无法并行的约束使用此类型, 逐个串行求解。 字段布局与  一一对应, 但为单值版本。 264B 大型 struct: overflow 求解路径必须通过 ref 或指针传递, 避免栈上值拷贝。 存储: [IslandConstraintGraph](IslandConstraintGraph.md).[GraphColor](GraphColor.md)[OverflowIndex].OverflowConstraints 数组元素。
- 源码位置:
  - [Solver/ContactConstraintTypes.cs:187](../Solver/ContactConstraintTypes.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `IndexA` | int | 数据成员，供类型方法读取或更新。 |
| `IndexB` | int | body A 的 SimIndex (Solve 直接索引 [BodyStateSoA](BodyStateSoA.md))。 功能: SolveOverflow — [BodyStateSoA](BodyStateSoA.md).VelocityX[IndexA]。 |
| `Normal` | [FVector2](FVector2.md) | body B 的 SimIndex。 功能: 同 IndexA (body B 侧)。 |
| `AnchorA0` | [FVector2](FVector2.md) | 碰撞法线 (世界空间, 16B)。 功能: Solve — 法向/切向冲量分解。 |
| `AnchorB0` | [FVector2](FVector2.md) | body A 上锚点 (接触点 1, 世界空间, 16B)。 |
| `BaseSeparation0` | [FP](FP.md) | body B 上锚点 (接触点 1, 世界空间, 16B)。 |
| `NormalImpulse0` | [FP](FP.md) | 初始分离量 (接触点 1, 8B)。 |
| `TangentImpulse0` | [FP](FP.md) | 法向累积冲量 (接触点 1, 8B)。 |
| `NormalMass0` | [FP](FP.md) | 切向累积冲量 (接触点 1, 8B)。 |
| `TangentMass0` | [FP](FP.md) | 法向有效质量 (接触点 1, 8B)。 |
| `MaxNormalImpulse0` | [FP](FP.md) | 切向有效质量 (接触点 1, 8B)。 |
| `AnchorA1` | [FVector2](FVector2.md) | 最大法向冲量增量 (接触点 1, 8B)。Restitution 跳过判断用 (delta, 非 total)。 |
| `AnchorB1` | [FVector2](FVector2.md) | body A 上锚点 (接触点 2, 16B)。 |
| `BaseSeparation1` | [FP](FP.md) | body B 上锚点 (接触点 2, 16B)。 |
| `NormalImpulse1` | [FP](FP.md) | 初始分离量 (接触点 2, 8B)。 |
| `TangentImpulse1` | [FP](FP.md) | 法向累积冲量 (接触点 2, 8B)。 |
| `NormalMass1` | [FP](FP.md) | 切向累积冲量 (接触点 2, 8B)。 |
| `TangentMass1` | [FP](FP.md) | 法向有效质量 (接触点 2, 8B)。 |
| `MaxNormalImpulse1` | [FP](FP.md) | 切向有效质量 (接触点 2, 8B)。 |
| `Friction` | [FP](FP.md) | 最大法向冲量增量 (接触点 2, 8B)。 |
| `Restitution` | [FP](FP.md) | 混合摩擦系数 (8B)。 功能: 库仑摩擦钳制。 |
| `RelativeVelocity0` | [FP](FP.md) | 混合弹性恢复系数 (8B)。 功能: ApplyOverflowRestitution。 |
| `RelativeVelocity1` | [FP](FP.md) | Prepare 时记录的初始相对法向速度 (接触点 0, 8B)。 功能: ApplyOverflowRestitution — 只对 \|relVel\| > threshold 施加弹性恢复, 与 SIMD 路径 `RelativeVelocity1` 语义一致。 |
| `InvMassA` | [FP](FP.md) | Prepare 时记录的初始相对法向速度 (接触点 1, 8B)。 功能: 同 RelativeVelocity0 (第二接触点)。 与 SIMD 路径 `RelativeVelocity2` 语义一致。 |
| `InvMassB` | [FP](FP.md) | body A 逆质量 (8B)。 |
| `InvIA` | [FP](FP.md) | body B 逆质量 (8B)。 |
| `InvIB` | [FP](FP.md) | body A 逆惯性 (8B)。 |
| `Softness` | [Softness](Softness.md) | body B 逆惯性 (8B)。 |
| `PointCount` | int | 软约束参数 (24B)。 功能: SolveBiased — BiasRate/MassScale/ImpulseScale。 |
| `_pad0` | int | 实际接触点数 (1 或 2)。单点碰撞时第 2 接触点无效。 功能: SolveOverflow — 循环次数 (1 or 2)。 |

### 方法参数总览

未检测到显式方法。

### 内部引用

[BodyStateSoA](BodyStateSoA.md), [FP](FP.md), [FVector2](FVector2.md), [GraphColor](GraphColor.md), [IslandConstraintGraph](IslandConstraintGraph.md), [Softness](Softness.md)
