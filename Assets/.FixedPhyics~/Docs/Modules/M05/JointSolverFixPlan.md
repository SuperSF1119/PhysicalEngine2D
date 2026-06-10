# M05 关节求解器完整修复方案

> 状态: **待实施**  
> 范围: `JointStore.cs` (SoA 列) + `JointLifecycle.cs` / `PhysicsWorld.M05.cs` (CreateDesc/Def/API/运行时配置入口) + `PhysicsSystemGroup.cs` / `IslandConstraintGraph` 调用点 (Mouse 单 body 着色) + `JointSolverFunc.cs` (Prepare/WarmStartCache/Solve)  
> 参考: `FixedBox2DV3/Dynamics/Joints/*.cs` (仅作行为、公式、边界条件和验收口径对照; 不直接复用、不复制实现)  
> 设计: `Docs/Modules/Module_05_JointConstraints.md` + `Docs/Modules/M05/*.md` + `Docs/Modules/M05/JointTypes.md`

---

## 0. 背景

当前 ECS 实现 (`JointSolverFunc.cs`) 是 V1 占位版，所有 7 种关节均存在约束缺失、方程错误或语义偏差。
本方案逐关节列出需修复的 SoA 列、Prepare/WarmStart/Solve 函数变更，以及算法伪代码。

**通用原则:**
- 所有修复只对照 `FixedBox2DV3/Dynamics/Joints/` 的行为和公式, 必须按 `CustomECS.Physics` 的 SoA/Burst/TGS 架构重新实现; 运行时代码不得 `using FixedBox2DV3`, 不得复制旧实现代码
- SoA 列扩展以 `JointTypes.md` 中的 `XxxJointSoA` 定义为目标结构
- Softness 复用 `Softness.MakeSoft(hertz, dampingRatio, h)` 和 `context.JointSoftness`
- 所有约束分支进入求解前必须显式初始化默认值: `bias = 0`, `massScale = 1`, `impulseScale = 0`; 仅在 `useBias` 或启用柔性时覆盖为 Softness 值
- 静态 body 通过 `BodyStateSoA.NullSimIndex` 哨兵处理 (速度读零, 不写)
- 所有新增配置列必须同时补齐 `CreateDesc/Def`、`PhysicsWorld.M05.cs` 公开 API、运行时 setter/getter/default、`JointLifecycle.Create*Joint` 写入和 `InvalidateJointWarmStartIfMassRevisionDirty()` 清零逻辑
- WarmStart 必须符合 M05 集成设计: 各类型 Prepare/CacheBuilder 合成 `JointWarmStartCache`, WarmStart 阶段使用统一 `JointConstraintFPW4` / `WarmStartJointsFPW4`; 标量 `WarmStartXxx` 仅可作为调试或 SIMD 余尾的临时 fallback
- Mouse Joint 是单 body 关节: API、拓扑、图着色、Prepare、WarmStart、Solve 都只使用 body B; body A 必须是 world/sentinel, 不参与 BodySet 和 NoCollide
- `CollideConnected=false` 不允许静默降级: 普通双 body joint 创建前必须预检双方 `NoCollideBodyIds` 容量; 容量不足时创建失败并返回 `JointHandle.Null` / `NoCollideCapacityExceeded`, 不得创建成功后把 flag 改成 `CollideConnected=true`

### 0.1 用户侧配置入口与默认值

本次修复不仅补 solver 方程, 还必须补齐用户可配置入口。否则新增 SoA 列会一直停留在默认值, M05 的 limit/motor/spring 能力仍不可用。

| 关节 | CreateDesc/Def 必须暴露 | 默认值建议 |
|------|--------------------------|------------|
| Distance | `EnableLimit`, `MinLength`, `MaxLength`, `EnableSpring`, `Hertz`, `DampingRatio` | `EnableLimit=false`, `EnableSpring=false`, `Hertz=0`, `DampingRatio=1` |
| Revolute | `EnableLimit`, `LowerAngle`, `UpperAngle`, `EnableMotor`, `MotorSpeed`, `MaxMotorTorque`, `EnableSpring`, `Hertz`, `DampingRatio` | limit/motor/spring 默认关闭 |
| Prismatic | `ReferenceAngle` 或 `LockCurrentAngle`, `EnableLimit`, `LowerTranslation`, `UpperTranslation`, `EnableMotor`, `MotorSpeed`, `MaxMotorForce`, `EnableSpring`, `Hertz`, `DampingRatio` | 创建时默认锁当前相对角 |
| Weld | `LinearHertz`, `LinearDampingRatio`, `AngularHertz`, `AngularDampingRatio` | `0` 表示刚性 |
| Wheel | `EnableSpring`, `Hertz`, `DampingRatio`, `EnableLimit`, `LowerTranslation`, `UpperTranslation`, `EnableMotor`, `MotorSpeed`, `MaxMotorTorque` | spring/limit/motor 默认关闭 |
| Motor | `LinearOffset`, `AngularOffset`, `MaxForce`, `MaxTorque`, `CorrectionFactor` | `CorrectionFactor=0.3~0.8`, 最大力/扭矩由用户指定 |
| Mouse | `BodyB`, `LocalAnchorB`, `TargetWorld`, `Hertz`, `DampingRatio`, `MaxForce` | 无 BodyA, 默认 `DampingRatio=1` |

`PhysicsWorld.M05.cs` 需要提供与 CreateDesc 对齐的 `Create*Joint` 入口, 并提供运行时可变参数 setter, 至少包括 target、limit、motor、spring/softness 和 enabled flags。setter 修改配置后应清理对应 warm impulse, 并按需要 Wake 相关 island。

---

## 1. Distance Joint

### 1.1 SoA 列变更

现有 `DistanceJointColumns` 只需要覆盖 M05 规格要求的 **range + spring**。本轮不新增 Distance motor；若未来要对齐 Box2D v3 的 distance motor，必须先同步更新 `Module_05_JointConstraints.md`、`DistanceJoint.md`、CreateDesc/Def、公开 API 和验收项，不能混入本轮 M05 修复。

### 1.2 Prepare 变更

无重大变更 (现有 Prepare 已计算 AxialMass, Softness, WorldAnchors)。Prepare 需要确认 `enableSpring && hertz > 0` 时写入 spring softness；硬约束行保持 `bias=0, massScale=1, impulseScale=0` 的默认值。

### 1.3 Solve — 结构重写

**核心问题:** 互斥 if/return → 顺序叠加; spring unbiased 硬化; limit 不衰减。

```
SolveDistance(pool, pl, item, ea, eb, useBias):
    // 公共: 计算 axis, length, translation, rA, rB, invK, Cdot
    
    // 行默认值: bias=0, massScale=1, impulseScale=0
    // ① Spring (始终使用 spring softness; useBias=false 只清 bias)
    if enableSpring && hertz > 0:
        C = length - restLength
        bias = useBias ? springSoftness.BiasRate * C : 0
        massScale = springSoftness.MassScale
        impulseScale = springSoftness.ImpulseScale
        Cdot = dot(axis, vB+ω×rB - vA-ω×rA)
        impulse = -massScale * axialMass * (Cdot + bias) - impulseScale * springImpulse
        springImpulse += impulse
        ApplyAxialImpulse(impulse, axis)
    
    // ② Lower limit (始终, 推测性 bias)
    if enableLimit:
        bias = 0
        massScale = 1
        impulseScale = 0
        C = length - minLength
        if C > 0:
            bias = C * invH   // 推测性: 自然衰减冲量
        elif useBias:
            bias = jointSoftness.BiasRate * C
            massScale = jointSoftness.MassScale
            impulseScale = jointSoftness.ImpulseScale
        impulse = -massScale * axialMass * (Cdot + bias) - impulseScale * lowerImpulse
        newLower = max(0, lowerImpulse + impulse)
        impulse = newLower - lowerImpulse
        lowerImpulse = newLower
        ApplyAxialImpulse(impulse, axis)
    
    // ③ Upper limit (始终, 推测性 bias)
    if enableLimit:
        bias = 0
        massScale = 1
        impulseScale = 0
        C = maxLength - length
        // ... 同 lower, 反向

    // ④ 硬距离等式 (仅在无 spring 时)
    if !enableSpring || hertz == 0:
        bias = useBias ? jointSoftness.BiasRate * (length - restLength) : 0
        massScale = useBias ? jointSoftness.MassScale : 1
        impulseScale = useBias ? jointSoftness.ImpulseScale : 0
        Cdot = dot(axis, vr)
        impulse = -massScale * axialMass * (Cdot + bias) - impulseScale * mainImpulse
        mainImpulse += impulse
        ApplyAxialImpulse(impulse, axis)
```

### 1.4 WarmStart 变更

WarmStart 只回放 M05 Distance 规定的 spring/main + limit 冲量；不包含 motor。Spring 与硬距离等式互斥时可以复用同一列，也可以拆列，但回放时只能取当前激活分支的等式冲量:
```
equalityImpulse = enableSpring && hertz > 0 ? springImpulse : mainImpulse
axialImpulse = equalityImpulse + lowerImpulse - upperImpulse
```

---

## 2. Revolute Joint

### 2.1 SoA 列变更

大幅扩展，对齐 `RevoluteJointSoA` 设计:

| 操作 | 列名 | 类型 | 说明 |
|------|------|------|------|
| 保留 | `RefAngle` | long | 参考角度 |
| 保留 | `LocalAnchorAX/AY/BX/BY` | long | 局部锚点 |
| **重命名** | `Impulse` → 拆为 `ImpulseX`, `ImpulseY` | long | 2D 线性冲量 |
| **重命名** | `InvK` → `AxialMass` | long | 角度有效质量 |
| 新增 | `DeltaAngle` | long | Prepare 时角度差 |
| 新增 | `DeltaCenterX`, `DeltaCenterY` | long | Prepare 时质心差 |
| 新增 | `AnchorAX/AY`, `AnchorBX/BY` | long | Prepare 世界锚点 |
| 新增 | `LowerAngle`, `UpperAngle` | long | 角度限制范围 |
| 新增 | `MotorSpeed`, `MaxMotorTorque` | long | 马达参数 |
| 新增 | `Hertz`, `DampingRatio` | long | 角弹簧参数 |
| 新增 | `SpringSoftBias/MassScale/ImpulseScale` | long | 角弹簧 Softness |
| 新增 | `SpringImpulse` | long | 角弹簧冲量 |
| 新增 | `MotorImpulse` | long | 马达冲量 |
| 新增 | `LowerImpulse`, `UpperImpulse` | long | 角限制冲量 |
| 新增 | `EnableSpring`, `EnableLimit`, `EnableMotor` | long(flag) | 开关 |

### 2.2 Prepare

```
PrepareRevolute(pool, pl, simA, simB, entityA, entityB, invH):
    // ① 世界锚点 (LocalAnchor - LocalCenter, 旋转到世界)
    anchorA = Rot(qA) * (localAnchorA - localCenterA)
    anchorB = Rot(qB) * (localAnchorB - localCenterB)
    deltaCenter = centerB - centerA
    deltaAngle = RelativeAngle(qB, qA) - refAngle
    
    // ② 角度有效质量
    axialMass = 1 / (invIA + invIB)
    
    // ③ 弹簧 Softness
    if enableSpring && hertz > 0:
        springSoftness = Softness.MakeSoft(hertz, dampingRatio, h)
    
    // ④ 写入 SoA
    store(anchorA/B, deltaCenter, deltaAngle, axialMass, springSoftness)
    
    // ⑤ 冷启动清零
    if !warmStarting: clear all impulses
```

### 2.3 Solve — 完整 4 块

```
SolveRevolute(pool, pl, item, ea, eb, useBias):
    // ① 角弹簧 (不受 useBias 控制)
    if enableSpring && !fixedRotation:
        C = RelativeAngle(dqB, dqA) + deltaAngle
        bias = springSoftness.BiasRate * C
        Cdot = wB - wA
        impulse = -springSoftness.MassScale * axialMass * (Cdot + bias)
                  - springSoftness.ImpulseScale * springImpulse
        springImpulse += impulse
        ApplyAngular(impulse)
    
    // ② 角马达
    if enableMotor && !fixedRotation:
        Cdot = wB - wA - motorSpeed
        impulse = -axialMass * Cdot
        clamp motorImpulse to [-maxMotorTorque*h, +maxMotorTorque*h]
        ApplyAngular(clamped delta)
    
    // ③ 角限制 (Lower + Upper, 始终执行, 推测性 bias)
    if enableLimit && !fixedRotation:
        // Lower
        C = jointAngle - lowerAngle
        ... speculative bias + clamp ≥ 0 ...
        // Upper
        C = upperAngle - jointAngle
        ... speculative bias + clamp ≥ 0 ...
    
    // ④ 2D 线性约束 (始终执行, 2x2 矩阵)
    rA = Rot(dqA) * anchorA
    rB = Rot(dqB) * anchorB
    Cdot = (vB + ω×rB) - (vA + ω×rA)   // 2D
    
    bias = useBias ? jointSoftness.BiasRate * separation : 0  // 2D
    K = [mA+mB+iA*rAy²+iB*rBy²,  -iA*rAx*rAy-iB*rBx*rBy]  // 2x2
        [sym,                       mA+mB+iA*rAx²+iB*rBx² ]
    b = Solve22(K, Cdot + bias)
    impulse = -massScale * b - impulseScale * linearImpulse
    linearImpulse += impulse
    ApplyLinear(impulse, rA, rB)
```

### 2.4 WarmStart

```
axialImpulse = springImpulse + motorImpulse + lowerImpulse - upperImpulse
P = linearImpulse  // 2D vector
LA = cross(rA, P) + axialImpulse
LB = cross(rB, P) + axialImpulse
Apply to vA, wA, vB, wB
```

---

## 3. Prismatic Joint

### 3.1 SoA 列变更

大幅扩展，对齐 `PrismaticJointSoA` 设计:

| 操作 | 列名 | 说明 |
|------|------|------|
| 保留 | `LocalAxisX/Y`, `LocalAnchorAX/AY/BX/BY`, `Ux/Uy` | |
| **重命名** | `Impulse` → `ImpulseX` (perp), `ImpulseY` (angular) | 2D 联合冲量 |
| **重命名** | `InvK` → 删除, 改为 Solve 时实时计算 2x2 | |
| 新增 | `ReferenceAngle`, `DeltaAngle` | 角度基准 |
| 新增 | `DeltaCenterX/Y` | 质心差 |
| 新增 | `AnchorAX/AY`, `AnchorBX/BY` | 世界锚点 |
| 新增 | `AxisAX/AY` | 世界滑动轴 |
| 新增 | `AxialMass` | 轴向有效质量 |
| 新增 | `Hertz`, `DampingRatio` | 轴向弹簧 |
| 新增 | `SpringSoftBias/MassScale/ImpulseScale` | 弹簧 Softness |
| 新增 | `SpringImpulse` | 弹簧冲量 |
| 新增 | `MotorSpeed`, `MaxMotorForce`, `MotorImpulse` | 马达 |
| 新增 | `LowerTranslation`, `UpperTranslation` | 平移限制 |
| 新增 | `LowerImpulse`, `UpperImpulse` | 限制冲量 |
| 新增 | `EnableSpring`, `EnableLimit`, `EnableMotor` | 开关 |

### 3.2 Solve — 完整 4 块

```
SolvePrismatic(pool, pl, item, ea, eb, useBias):
    // 公共: rA, rB, d, axisA, perpA, translation
    // a1 = cross(d+rA, axisA), a2 = cross(rB, axisA)
    // s1 = cross(d+rA, perpA), s2 = cross(rB, perpA)
    
    // ① 轴向弹簧 (不受 useBias 控制)
    if enableSpring:
        C = translation
        ... springSoftness ...
        Cdot = dot(axisA, vB-vA) + a2*wB - a1*wA
        impulse = -massScale * axialMass * (Cdot + bias) - impulseScale * springImpulse
        springImpulse += impulse
        Apply along axisA
    
    // ② 轴向马达
    if enableMotor:
        Cdot = dot(axisA, vB-vA) + a2*wB - a1*wA
        impulse = axialMass * (motorSpeed - Cdot)
        clamp motorImpulse
        Apply along axisA
    
    // ③ 轴向限制 (Lower + Upper, 始终执行)
    if enableLimit:
        // Lower: C = translation - lowerTranslation
        // Upper: C = upperTranslation - translation
        ... speculative bias + clamp ≥ 0 ...
    
    // ④ 垂直 + 角度 2x2 联合约束 (始终执行)
    Cdot.X = dot(perpA, vB-vA) + s2*wB - s1*wA
    Cdot.Y = wB - wA
    C.X = dot(perpA, d)
    C.Y = RelativeAngle(dqB, dqA) + deltaAngle
    K = [mA+mB+iA*s1²+iB*s2²,  iA*s1+iB*s2]
        [iA*s1+iB*s2,           iA+iB      ]
    b = Solve22(K, Cdot + bias)
    impulse = -massScale * b - impulseScale * Impulse
    Impulse += impulse
    P = impulse.X * perpA
    LA = impulse.X * s1 + impulse.Y
    LB = impulse.X * s2 + impulse.Y
    Apply to vA, wA, vB, wB
```

---

## 4. Weld Joint

### 4.1 SoA 列变更

ECS 已有 3 DOF (X/Y/A)，需补充 Softness:

| 操作 | 列名 | 说明 |
|------|------|------|
| 保留 | `LocalAnchors`, `RefAngle`, `ImpulseX/Y/A`, `BiasX/BiasY/BiasA` | |
| 新增 | `LinearHertz`, `LinearDampingRatio` | 线性柔性参数 |
| 新增 | `AngularHertz`, `AngularDampingRatio` | 角度柔性参数 |
| 新增 | `LinSoftBias/MassScale/ImpulseScale` | 线性 Softness |
| 新增 | `AngSoftBias/MassScale/ImpulseScale` | 角度 Softness |
| 新增 | `DeltaCenterX/Y` | 质心差 |
| 新增 | `DeltaAngle` | 角度差 |
| 新增 | `AxialMass` | 角度有效质量 |
| 重构 | `InvKX/KY` → 删除, Solve 时计算 2x2 | 改为耦合矩阵 |

### 4.2 Solve — 修复 Softness + 2x2 耦合

```
SolveWeld(pool, pl, item, ea, eb, useBias):
    // ① 角度约束 (Softness: useBias || angularHertz > 0)
    if useBias || angularHertz > 0:
        C = RelativeAngle(dqB, dqA) + deltaAngle
        bias = angSoftness.BiasRate * C
        massScale = angSoftness.MassScale
        impulseScale = angSoftness.ImpulseScale
    Cdot = wB - wA
    impulse = -massScale * axialMass * (Cdot + bias) - impulseScale * angImpulse
    angImpulse += impulse
    ApplyAngular(impulse)
    
    // ② 线性约束 (2x2 耦合, Softness: useBias || linearHertz > 0)
    rA = Rot(dqA) * anchorA
    rB = Rot(dqB) * anchorB
    if useBias || linearHertz > 0:
        C = separation
        bias = linSoftness.BiasRate * C
        massScale = linSoftness.MassScale
        impulseScale = linSoftness.ImpulseScale
    Cdot = (vB + ω×rB) - (vA + ω×rA)
    K = [2x2 matrix]
    b = Solve22(K, Cdot + bias)
    impulse = -massScale * b - impulseScale * linearImpulse
    linearImpulse += impulse
    Apply 2D impulse to vA, wA, vB, wB
```

**关键修复:** 
- 对角标量 → 2x2 耦合矩阵
- 硬 Beta → 可配置 Softness
- Softness 条件: `useBias || hertz > 0` (柔性时始终生效)

---

## 5. Wheel Joint

### 5.1 SoA 列变更

大幅重构:

| 操作 | 列名 | 说明 |
|------|------|------|
| 保留 | `LocalSuspensionAxisX/Y`, `LocalAnchors`, `Ux/Uy` | |
| 保留 | `ImpulseT` → 重命名 `PerpImpulse` | 垂直冲量 |
| **删除** | `ImpulseA`, `InvKA`, `BiasA`, `RefAngle` | 错误的角度约束 |
| 新增 | `Hertz`, `DampingRatio` | 悬挂弹簧 |
| 新增 | `SpringSoftBias/MassScale/ImpulseScale` | 弹簧 Softness |
| 新增 | `AxialMass` | 轴向有效质量 |
| 新增 | `MotorMass` | 旋转马达有效质量 |
| 新增 | `SpringImpulse` | 弹簧冲量 |
| 新增 | `MotorSpeed`, `MaxMotorTorque`, `MotorImpulse` | 旋转马达 |
| 新增 | `LowerTranslation`, `UpperTranslation` | 轴向限制 |
| 新增 | `LowerImpulse`, `UpperImpulse` | 限制冲量 |
| 新增 | `EnableSpring`, `EnableLimit`, `EnableMotor` | 开关 |
| 新增 | `DeltaCenterX/Y`, `AnchorAX/AY`, `AnchorBX/BY`, `AxisAX/AY` | Prepare 缓存 |

### 5.2 Solve — 完整 4 块, 无角度锁

```
SolveWheel(pool, pl, item, ea, eb, useBias):
    // 公共: rA, rB, d, axisA, perpA, translation
    // a1, a2 (轴向力臂), s1, s2 (垂直力臂)
    
    // ① 旋转马达 (角速度, 非位移!)
    if enableMotor && !fixedRotation:
        Cdot = wB - wA - motorSpeed
        impulse = -motorMass * Cdot
        clamp motorImpulse to [-maxMotorTorque*h, +maxMotorTorque*h]
        wA -= iA * delta;  wB += iB * delta
    
    // ② 轴向弹簧 (不受 useBias 控制)
    if enableSpring:
        C = translation
        ... springSoftness ...
        Cdot = dot(axisA, vB-vA) + a2*wB - a1*wA
        impulse = -massScale * axialMass * (Cdot + bias) - impulseScale * springImpulse
        springImpulse += impulse
        Apply along axisA
    
    // ③ 轴向限制 (Lower + Upper, 始终执行)
    if enableLimit:
        translation = dot(axisA, d)
        // Lower: C = translation - lowerTranslation
        // Upper: C = upperTranslation - translation
        ... speculative bias + clamp ≥ 0 ...
    
    // ④ 垂直约束 (标量, 始终执行, 无角度!)
    bias = useBias ? jointSoftness.BiasRate * dot(perpA, d) : 0
    ... 标量垂直约束 ...
    
    // 注意: 无角度约束! 车轮自由旋转
```

---

## 6. Motor Joint

### 6.1 SoA 列变更

完全重写:

| 操作 | 列名 | 说明 |
|------|------|------|
| **删除** | `TargetOmega` | 概念错误 |
| **删除** | `Impulse` (单标量) | |
| **删除** | `InvK` (单标量) | |
| **删除** | `Bias` | |
| 新增 | `LinearOffsetX`, `LinearOffsetY` | 目标线性偏移 |
| 新增 | `AngularOffset` | 目标角度偏移 |
| 新增 | `MaxForce` | 最大线性力 |
| 新增 | `MaxTorque` | 最大扭矩 |
| 新增 | `CorrectionFactor` | 位置校正系数 |
| 新增 | `LinearImpulseX`, `LinearImpulseY` | 线性冲量 |
| 新增 | `AngularImpulse` | 角度冲量 |
| 新增 | `AngularMass` | 角度有效质量 |
| 新增 | `LinearMassXX/XY/YY` | 2x2 线性质量矩阵 |
| 新增 | `DeltaCenterX/Y` | 位置误差 |
| 新增 | `DeltaAngle` | 角度误差 |
| 新增 | `AnchorAX/AY`, `AnchorBX/BY` | 世界锚点 |

### 6.2 Prepare — 完整重写

```
PrepareMotor(pool, pl, simA, simB, entityA, entityB, invH):
    anchorA = Rot(qA) * (localAnchorA - localCenterA)
    anchorB = Rot(qB) * (localAnchorB - localCenterB)
    deltaCenter = (centerB - centerA) - linearOffset
    deltaAngle = UnwindAngle(RelativeAngle(qB, qA) - angularOffset)
    
    // 2x2 线性质量矩阵
    K = compute 2x2 from rA, rB, invMass, invI
    linearMass = Inverse(K)
    
    // 角度质量
    angularMass = 1 / (invIA + invIB)
```

### 6.3 Solve — 完整重写

```
SolveMotor(pool, pl, item, ea, eb, useBias):
    // ① 角度驱动 (位置级, 非速度级!)
    angSep = RelativeAngle(dqB, dqA) + deltaAngle
    angSep = UnwindAngle(angSep)
    angBias = invH * correctionFactor * angSep
    Cdot = wB - wA
    impulse = -angularMass * (Cdot + angBias)
    // 钳制: max(−maxTorque*h, min(maxTorque*h, angImpulse + impulse))
    Apply angular
    
    // ② 线性驱动 (位置级, 2D)
    rA = Rot(dqA) * anchorA
    rB = Rot(dqB) * anchorB
    linSep = deltaCenter + ds
    linBias = invH * correctionFactor * linSep
    Cdot = (vB + ω×rB) - (vA + ω×rA)
    b = linearMass * (Cdot + linBias)
    impulse = -b
    // 钳制: if |linImpulse + impulse| > maxForce*h → normalize
    Apply linear 2D
```

---

## 7. Mouse Joint

### 7.1 SoA 列变更

重构为单 body:

| 操作 | 列名 | 说明 |
|------|------|------|
| 保留 | `TargetWorldX/Y` | 世界目标点 |
| **重命名** | `LocalAnchorAX/AY` → `LocalAnchorBX/BY` | 被拖拽的是 body B |
| 保留 | `ImpulseX/Y` | 线性冲量 |
| **删除** | `BiasX/BiasY` | 改为动态计算 |
| **重命名** | `InvKX/KY` → `LinearMassXX/XY/YY` | 2x2 耦合 |
| 新增 | `Hertz`, `DampingRatio` | 弹簧参数 |
| 新增 | `MaxForce` | 最大拖拽力 |
| 新增 | `LinSoftBias/MassScale/ImpulseScale` | 线性 Softness |
| 新增 | `AngSoftBias/MassScale/ImpulseScale` | 角度 Softness |
| 新增 | `AngularImpulse` | 角度阻尼冲量 |
| 新增 | `AnchorBX/BY` | 世界锚点 B |
| 新增 | `DeltaCenterX/Y` | centerB - targetA |

### 7.2 Prepare — 仅 body B

```
PrepareMouse(pool, pl, simB, entityB, invH):
    // 无 bodyA! 仅 bodyB
    anchorB = Rot(qB) * (localAnchorB - localCenterB)
    deltaCenter = centerB - targetA
    
    // 2x2 线性质量 (仅 body B)
    K = [mB + iB*rBy², -iB*rBx*rBy]
        [sym,           mB + iB*rBx²]
    linearMass = Inverse(K)
    
    linearSoftness = Softness.MakeSoft(hertz, dampingRatio, h)
    angularSoftness = Softness.MakeSoft(0.5, 0.1, h)  // 固定低频角阻尼
```

### 7.3 Solve — 无 useBias, 仅 body B

```
SolveMouse(pool, pl, item, eb):     // 无 useBias 参数!
    // ① 角度阻尼 (防止拖拽时过度旋转)
    impulse = (iB > 0) ? -wB / iB : 0
    impulse = angSoftness.MassScale * impulse - angSoftness.ImpulseScale * angImpulse
    angImpulse += impulse
    wB += iB * impulse
    
    // ② 线性弹簧拉向 TargetA
    rB = Rot(dqB) * anchorB
    Cdot = vB + ω×rB   // 仅 body B 速度!
    separation = deltaCenter + deltaPos + rB
    bias = linSoftness.BiasRate * separation
    b = linearMass * (Cdot + bias)
    impulse = -linSoftness.MassScale * b - linSoftness.ImpulseScale * linImpulse
    // 钳制: if |linImpulse + impulse| > maxForce*h → normalize
    linImpulse += clamped impulse
    
    // 仅施加到 body B
    vB += invMassB * impulse
    wB += invIB * cross(rB, impulse)
```

### 7.4 WarmStart — 仅 body B

```
WarmStartMouse(pool, pl, item, eb):
    rB = Rot(dqB) * anchorB
    vB += invMassB * linearImpulse
    wB += invIB * (cross(rB, linearImpulse) + angularImpulse)
```

### 7.5 调度 / 拓扑 / 着色变更

Mouse 的 solver 改成单 body 后，调度层必须一起改，否则仍会被双 body 图着色和 `ApplyImpulsePair` 语义破坏。

- `MouseJointCreateDesc/Def` 只暴露 `BodyB`、`LocalAnchorB`、`TargetWorld` 和 softness / max force 参数；不再要求用户传 `BodyA`。
- `JointLifecycle.CreateMouseJoint` 写入 Global 时使用 world/sentinel 作为 A 端、真实拖拽体作为 B 端；只把 joint 链接到 bodyB 的边链表，不对 world/sentinel 端建边。
- Mouse 不参与 `CollideConnected` / `NoCollideBodyIds` 维护；`CollideConnected` 字段可忽略或固定为 true。
- `PrepareJointsForIsland` / `IslandConstraintGraph` 分配 Mouse 颜色时只占用 bodyB。实现方式可保留 `JointWorkItem`，但必须令 `SimA = NullSimIndex`、`SimB = bodyB`，并让 coloring 对 Mouse 跳过 A 端。
- `PrepareMouse`、`WarmStartMouse`、`SolveMouse` 不接收 `useBias`，不读取 `EdgeBodies.A` 的真实 body，不对 A 端施加冲量。
- `JointLifecycle.CreateMouseJoint` 不得用 world/sentinel A 端参与 `UnionIslands(rootIslandId, childIslandId)`。Mouse 创建时直接归属 bodyB 当前 island；若公共创建路径无法绕过合并，则 `UnionIslands` 入口必须先判断 `NullIndex` 并把 sentinel 端作为 no-op，避免访问 `islands[-1]`。

---

## 8. 实施顺序

按依赖关系和复杂度排序:

| 阶段 | 关节 | 优先级 | 理由 |
|------|------|--------|------|
| P-2 | **公共契约/API** | 最高 | 先补 CreateDesc/Def、`PhysicsWorld.M05.cs` 入口、setter/default、冲量清零规则，避免新增列无入口 |
| P-1 | **WarmStartCache + Mouse 调度** | 最高 | 先落地统一 `JointWarmStartCache` / FPW4 路径，并把 Mouse 改成只占 bodyB |
| P0 | **Weld** | 最高 | 最接近完成; 仅需加 Softness + 2x2 耦合 |
| P1 | **Distance** | 高 | 算法结构重写; 数据列基本齐全; 不新增 motor |
| P2 | **Revolute** | 高 | 核心关节; 需加 2D 线性 + limit/motor |
| P3 | **Prismatic** | 高 | 类似 Revolute; 需加角度行 + limit/motor |
| P4 | **Wheel** | 中 | 需删除错误角度锁 + 加悬挂 spring / limit / motor |
| P5 | **Motor** | 中 | 需完全重写 (线性+角度偏移、MaxForce/MaxTorque) |
| P6 | **Mouse** | 中 | solver 方程简单，但依赖 P-1 的单 body 调度 |

每个关节的实施步骤:
1. 扩展 `XxxJointColumns` 列定义，并补齐 CreateDesc/Def、`PhysicsWorld.M05.cs` 创建 API、运行时 setter/default。
2. 修改 `JointLifecycle.cs` 创建流程填充新列；普通双 body 关节需要在分配前执行 NoCollide 容量预检并在失败时无副作用返回，Mouse 需要同步调整 bodyB-only 链表、着色和 NoCollide 语义。
3. 重写 `PrepareXxx()`，并输出统一 `JointWarmStartCache` / `JointConstraintFPW4` 所需字段。
4. 实现 `WarmStartJointsFPW4` 统一回放路径；逐类型 `WarmStartXxx()` 只作为 scalar fallback 或过渡验证，不作为最终 M05 集成形态。
5. 重写 `SolveXxx()`。
6. 更新 `InvalidateJointWarmStartIfMassRevisionDirty()` 和所有 setter，清零对应冲量列并 Wake 相关 island。

---

## 9. 公用辅助函数

### 9.1 Solve22 (2x2 线性方程求解)

当前不存在，需新增:

```csharp
/// <summary>
/// 求解 2x2 线性方程 K * x = b，返回 x。
/// 当 K 接近奇异时返回零向量。
/// </summary>
static FVector2 Solve22(FP k11, FP k12, FP k22, FVector2 b)
{
    FP det = k11 * k22 - k12 * k12;
    if (FP.Abs(det) < FP.FromFloat(1e-12f))
        return FVector2.Zero;
    FP invDet = FP.One / det;
    return new FVector2(
        invDet * (k22 * b.X - k12 * b.Y),
        invDet * (k11 * b.Y - k12 * b.X));
}
```

### 9.2 ApplyLinearImpulsePair (2D 力冲量施加)

已有 `ApplyImpulsePair`，但需确保支持 2D 向量 (非仅 axis*scalar)。
现有实现已接收 `FVector2 pWorld`，可复用。

### 9.3 RelativeAngle + UnwindAngle

已有，可复用。

---

## 10. 保持不变与必须调整项

以下结构可以保留，但需要按 M05 合约补齐调用点:

- `BodyStateSoA` / `BodySimSoA` 保持不变。
- `JointLifecycle` 的 Allocate/Free、revision、Global + Per-Type 双块同步分配和普通双 body 边链表机制保持不变；但必须补齐各类型 CreateDesc/Def/API 写入新列，Mouse 创建必须改成 bodyB-only 拓扑。
- `IslandConstraintGraph` 的数据结构可以保留；但 coloring 对 Mouse 必须只占 bodyB，不能把 world/sentinel A 端加入 BodySet。
- `JointWorkItem` 可以保留；但 Mouse item 必须显式携带 `SimA = NullSimIndex`、`SimB = bodyB`。如果现有结构无法表达单 body，需新增 Mouse 专用 work item 字段。
- `PrepareJointsForIsland` 的 switch 分发框架可以保留；但每个 case 必须生成统一 `JointWarmStartCache` / `JointConstraintFPW4` 输入，Mouse case 不传 `useBias` 且不读取 A 端 body。

---

## 11. 跨模块同步检查

- `GlobalJointBlock` 与 M03A 不冲突: M03A/M06 侧仍使用扁平 `jointId` 和 `jointKey = jointId * 2 + edgeIndex`; `PoolJointType` + `PoolLocalIndex` 只作为桥接到 per-type SoA 的路由。
- 统一 WarmStart 不冲突: 本方案要求的 `JointWarmStartCache` → `JointConstraintFPW4` / `WarmStartJointsFPW4` 与主计划中 `JointConstraintFPW4.cs` 的“混合类型打包”目标一致。
- Softness 不冲突: 继续复用 `Softness.MakeSoft(hertz, dampingRatio, h)` 和 `context.JointSoftness`，不引入另一套柔性参数算法。
- Mouse 需要 M03A/M03B 配合: M03A 创建/合并路径要跳过 sentinel island 或对 `UnionIslands` 增加 `NullIndex` 守卫；M03B `IslandConstraintGraph` / `ConstraintPrepare` 要支持单 body 占用。
- `JointStore.md` 需要与实际实现同步: Island 链表和 body 边链表使用扁平 `jointId` / `jointKey`，`PackedJointRef` 只用于 per-type 路由和 awake 枚举中的类型引用。
- 主计划状态需要修正: 在本修复方案完成前，`impl-m05` 不应作为最终完成状态；建议新增 `fix-m05` 任务并标记为 `in_progress`，或把 `impl-m05` 回退为 `in_progress`。
- 目录结构不冲突: `Joints/*.cs` 可承载 Def/Desc/API/生命周期类型定义，`JointSolverFunc.cs` 承载 Prepare/Solve 标量热路径，`JointConstraintFPW4.cs` 仅承载统一 WarmStart 打包与内核；per-type FPW4 Solve 另见 `JointSolveSIMD_StageB.md`。
