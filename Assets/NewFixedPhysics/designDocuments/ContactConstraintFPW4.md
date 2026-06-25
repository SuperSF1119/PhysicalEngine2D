# ContactConstraintFPW4

## 开头综述

- 类型: `struct`
- 命名空间: `CustomECS.Physics`
- 说明: SIMD 4-lane 接触约束。4 个 ContactSim 的求解数据打包为向量化布局。 同色约束按 4 个一组打包, 不足 4 时用哨兵填充 (IndexA/B=0, InvMass=0)。 构建者: [ContactSolverFunc](ContactSolverFunc.md).PrepareContactsTask (从 ContactSim gather + pack)。 使用者: WarmStart/Solve/ApplyRestitution/StoreImpulses (per-color SIMD 路径)。 存储: [IslandConstraintGraph](IslandConstraintGraph.md).[GraphColor](GraphColor.md)[i].ContactConstraints 数组元素。 Size: 1088B (30 个 SIMD 字段, 打包 4 约束 = 272B/constraint)。
- 源码位置:
  - [Solver/ContactConstraintTypes.cs:39](../Solver/ContactConstraintTypes.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `IndexA` | int4 | 数据成员，供类型方法读取或更新。 |
| `IndexB` | int4 | 4 个约束的 body A SimIndex。Solve 直接索引 [BodyStateSoA](BodyStateSoA.md), 零间接寻址。 功能: Solve/WarmStart Gather — [BodyStateSoA](BodyStateSoA.md).VelocityX[IndexA.x] 等。 |
| `InvMassA` | [FPW4](FPW4.md) | 4 个约束的 body B SimIndex。 功能: 同 IndexA。 |
| `InvIA` | [FPW4](FPW4.md) | 4 个 body A 的逆质量 (Q31.32)。Static/Kinematic=0, 冲量施加无效果。 功能: Solve — impulse * InvMassA → body A 速度变化。 |
| `InvMassB` | [FPW4](FPW4.md) | 4 个 body A 的逆惯性 (Q31.32)。 功能: Solve — cross(anchor, impulse) * InvIA → body A 角速度变化。 |
| `InvIB` | [FPW4](FPW4.md) | 4 个 body B 的逆质量 (Q31.32)。 功能: 同 InvMassA (body B 侧)。 |
| `Normal` | [FVec2W4](FVec2W4.md) | 4 个 body B 的逆惯性 (Q31.32)。 功能: 同 InvIA (body B 侧)。 |
| `Friction` | [FPW4](FPW4.md) | 碰撞法线 (4-lane [FVec2W4](FVec2W4.md), 世界空间)。 功能: Solve — 法向/切向冲量分解; 分离量 s = dot(normal, ds)。 |
| `BiasRate` | [FPW4](FPW4.md) | 混合摩擦系数 (4-lane)。 功能: Solve — 库仑摩擦钳制 \|tangentImpulse\| ≤ friction * normalImpulse。 |
| `MassScale` | [FPW4](FPW4.md) | 偏置比率 (4-lane)。SolveBiased: bias = max(BiasRate * s, -PushOutVelocity)。 功能: 控制穿透→速度修正的响应灵敏度。 |
| `ImpulseScale` | [FPW4](FPW4.md) | 有效质量缩放 (4-lane)。 功能: effectiveMass *= MassScale。 |
| `AnchorA1` | [FVec2W4](FVec2W4.md) | 冲量累积缩放 (4-lane)。 功能: impulseCorrection = ImpulseScale * totalNormalImpulse。 |
| `AnchorB1` | [FVec2W4](FVec2W4.md) | body A 上锚点 (接触点 1, 世界空间, 4-lane)。 功能: Solve — 力矩臂 cross(anchorA1, impulse)。 |
| `BaseSeparation1` | [FPW4](FPW4.md) | body B 上锚点 (接触点 1, 世界空间, 4-lane)。 功能: 同 AnchorA1 (body B 侧)。 |
| `NormalMass1` | [FPW4](FPW4.md) | 初始分离量 (接触点 1, 4-lane)。Prepare 时从 [Manifold](Manifold.md) 计算。 功能: Solve — s = dot(normal, ds) + BaseSeparation1。 |
| `TangentMass1` | [FPW4](FPW4.md) | 法向有效质量 (接触点 1, 4-lane)。 功能: Solve — normalImpulse = NormalMass * (vn + bias)。 |
| `MaxNormalImpulse1` | [FPW4](FPW4.md) | 切向有效质量 (接触点 1, 4-lane)。 功能: Solve — tangentImpulse = TangentMass * (-vt)。 |
| `AnchorA2` | [FVec2W4](FVec2W4.md) | 最大法向冲量增量 (接触点 1, 4-lane)。Restitution 跳过判断用。 功能: ApplyRestitution — 若 MaxNormalImpulse==0 则跳过 (未产生新冲量)。 语义: Solve 中施加的最大 delta (非 total), 修复旧 SIMD 移植 bug。 |
| `AnchorB2` | [FVec2W4](FVec2W4.md) | body A 上锚点 (接触点 2, 4-lane)。 功能: 同接触点 1。多数碰撞有 2 个接触点, 单点碰撞第 2 点 NormalMass=0。 |
| `BaseSeparation2` | [FPW4](FPW4.md) | body B 上锚点 (接触点 2, 4-lane)。 |
| `NormalMass2` | [FPW4](FPW4.md) | 初始分离量 (接触点 2, 4-lane)。 |
| `TangentMass2` | [FPW4](FPW4.md) | 法向有效质量 (接触点 2, 4-lane)。 |
| `MaxNormalImpulse2` | [FPW4](FPW4.md) | 切向有效质量 (接触点 2, 4-lane)。 |
| `NormalImpulse1` | [FPW4](FPW4.md) | 最大法向冲量增量 (接触点 2, 4-lane)。 |
| `TangentImpulse1` | [FPW4](FPW4.md) | 法向累积冲量 (接触点 1, 4-lane)。WarmStart 初始化, Solve 更新。 功能: 冲量钳制基础 + Restitution 判断 + StoreImpulses 缓存。 |
| `NormalImpulse2` | [FPW4](FPW4.md) | 切向累积冲量 (接触点 1, 4-lane)。 功能: 库仑摩擦钳制 newTotal = clamp(old+delta, -friction*normalImpulse, ...)。 |
| `TangentImpulse2` | [FPW4](FPW4.md) | 法向累积冲量 (接触点 2, 4-lane)。 |
| `Restitution` | [FPW4](FPW4.md) | 切向累积冲量 (接触点 2, 4-lane)。 |
| `RelativeVelocity1` | [FPW4](FPW4.md) | 混合弹性恢复系数 (4-lane)。 功能: ApplyRestitution — 超阈值时施加 restitution * relativeVelocity 冲量。 |
| `RelativeVelocity2` | [FPW4](FPW4.md) | Prepare 时记录的初始相对法向速度 (接触点 1, 4-lane)。 功能: ApplyRestitution — 只对 \|relVel\| > threshold 的接触施加弹性恢复。 |

### 方法参数总览

未检测到显式方法。

### 内部引用

[BodyStateSoA](BodyStateSoA.md), [ContactSolverFunc](ContactSolverFunc.md), [FPW4](FPW4.md), [FVec2W4](FVec2W4.md), [GraphColor](GraphColor.md), [IslandConstraintGraph](IslandConstraintGraph.md), [Manifold](Manifold.md)
