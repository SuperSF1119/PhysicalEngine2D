# SurfaceMaterial

## 开头综述

- 类型: `struct`
- 命名空间: `CustomECS.Physics`
- 说明: 碰撞表面材质。定义碰撞形状的物理表面属性。 40B = Friction(8B) + Restitution(8B) + RollingResistance(8B) + TangentSpeed(8B) + UserMaterialId(8B) 当两个 Shape 碰撞时, NarrowPhase 将双方材质通过 [FrictionRestitutionMix](FrictionRestitutionMix.md) 混合为 ContactSim 的实际碰撞参数。 存储映射: Friction/Restitution/RollingResistance/TangentSpeed → Companion [ShapeMat](ShapeMat.md) (32B), UserMaterialId → Companion [ShapeCold](ShapeCold.md).UserId (8B)。 运行时通过 SetMaterial() 直接写入 Companion Chunk, 下一帧立即生效, 无 Archetype 迁移。
- 源码位置:
  - [Geometry/ShapeGeometry.cs:30](../Geometry/ShapeGeometry.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `Friction` | [FP](FP.md) | 数据成员，供类型方法读取或更新。 |
| `Restitution` | [FP](FP.md) | 库仑摩擦系数 (Q31.32, [0,1])。控制接触面的滑动阻力。越大越难滑动。 约束求解器中: \|tangentImpulse\| &lt;= friction * normalImpulse。 混合算法: sqrt(frictionA * frictionB) (几何平均, 可通过回调替代)。 功能: 接触摩擦参数 — Phase B Gather → ContactSim.Friction |
| `RollingResistance` | [FP](FP.md) | 恢复系数 (弹性) (Q31.32, [0,1])。0=完全非弹性 (不反弹), 1=完全弹性 (完美反弹)。 仅当相对法向速度超过 [PhysicsSettings](PhysicsSettings.md).RestitutionThreshold 时生效。 混合算法: max(restitutionA, restitutionB) (取较大者, 可通过回调替代)。 功能: 弹性恢复参数 — RestitutionSystem #07 施加恢复冲量 |
| `TangentSpeed` | [FP](FP.md) | 滚动阻力 (Q31.32, [0,1])。抵抗圆形/胶囊体纯滚动运动的角冲量。 在约束求解时作为额外的角约束施加。 混合算法: sqrt(rollingA * rollingB) (几何平均)。 功能: 滚动阻力参数 — ConstraintPrepare #05 角约束构建 |
| `UserMaterialId` | ulong | 传送带切向速度 (Q31.32, m/s)。非零时接触面表现为传送带, 推动物体沿切线方向运动。 约束求解器中修改切向约束的目标速度为 TangentSpeed 而非 0。 混合算法: speedA + speedB (速度叠加)。 功能: 传送带效果参数 — SolveBiased/SolveUnbiased 切向约束目标速度 |
| `Default` | SurfaceMaterial | 用户自定义材质 ID。传递给自定义摩擦/恢复系数混合回调, 用于区分材质类型。 存储位置: Companion [ShapeCold](ShapeCold.md).UserId (低频访问, 仅自定义回调需要)。 功能: 自定义混合回调的材质标识 — 冰面/橡胶/金属等材质类型区分 |

### 方法参数总览

未检测到显式方法。

### 内部引用

[FP](FP.md), [FrictionRestitutionMix](FrictionRestitutionMix.md), [PhysicsSettings](PhysicsSettings.md), [ShapeCold](ShapeCold.md), [ShapeMat](ShapeMat.md)
