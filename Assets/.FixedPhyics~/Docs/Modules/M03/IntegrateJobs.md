# IntegrateJobs (积分 Job 集)

> 所属模块: [M03 TGS GraphColoring](../Module_03_TGS_GraphColoring.md)  
> 目标文件: `Systems/IntegrateJobs.cs`  
> 复用参考: `FixedBox2DV3/Dynamics/SolverJobs.cs` IntegrateVelocitiesJob / IntegratePositionsJob  
> 数据依赖: [BodyStateSoA](BodyStateSoA.md) (速度+增量, R/W), [BodySimSoA](BodySimSoA.md) (常量+标志, RO)

## 职责

在 TGS 子步循环内执行两类积分:
1. **速度积分**: 外力 + 重力 → 阻尼 → 速度钳制 (对齐 Box2D v3 `IntegrateVelocitiesTask`)
2. **位置积分**: 速度 × h → 增量位移/旋转

## 所属关系

- **调用者**: [TGSStepLoop](TGSStepLoop.md) (每子步 Step1 + Step4)
- **速度积分读写**: BodyStateSoA.VelocityX/Y/AngularVelocity (R/W)
- **速度积分只读**: BodySimSoA 全部字段 (InvMass/InvInertia/LinDamping/AngDamping/GravityScale/ForceX/Y/Torque/Flags)
- **速度积分写**: BodySimSoA.IsSpeedCapped (每帧可变标志)
- **位置积分读写**: BodyStateSoA.DeltaPosition/DeltaRotation (W), Velocity/AngularVelocity (R)
- **全局只读**: PhysicsSettings (Gravity, MaxLinearVelocity, MaxAngularVelocity)

---

## IntegrateVelocitiesJob

### 物理公式 (对齐 Box2D v3, 化简后)

```
对每个 body (Dynamic + Kinematic, Gather 时已筛选; Kinematic 的 InvMass=0 自动跳过力/重力):

  Step 1: Padé 阻尼近似
    微分方程: dv/dt + c * v = 0  →  解: v(t) = v0 * exp(-c * t)
    时间步进: v(t+h) = v(t) * exp(-c * h)
    Padé 近似: exp(-c * h) ≈ 1 / (1 + c * h)
    
    linDamp = 1 / (1 + h * linDamping[i])     // per-body 线性阻尼
    angDamp = 1 / (1 + h * angDamping[i])     // per-body 角阻尼

  Step 2: 外力 + 重力 → 速度增量
    原始公式: dv = h * invMass * (force + mass * gravityScale * gravity)
    化简 (invMass * mass = 1):
      dvx = h * (invMass[i] * forceX[i] + gravityScale[i] * gravityX)
      dvy = h * (invMass[i] * forceY[i] + gravityScale[i] * gravityY)
    
    注: Static/Kinematic 的 InvMass=0, 力项自动归零
    注: Static 的 GravityScale=0 (创建时设置), 重力项也归零

  Step 3: 力矩 → 角速度增量
    刚体定轴转动定律: 合力矩 = 转动惯量 × 角加速度
    角加速度 = invInertia * torque
    dw = h * invInertia[i] * torque[i]

  Step 4: 合成 (增量 + 阻尼后旧速度)
    vx = dvx + linDamp * velocityX[i]
    vy = dvy + linDamp * velocityY[i]
    w  = dw  + angDamp * angularVelocity[i]

  Step 5: 线速度钳制 (防止数值爆炸)
    if (vx*vx + vy*vy > maxLinVelSq):
      ratio = maxLinVel / sqrt(vx*vx + vy*vy)
      vx *= ratio; vy *= ratio
      isSpeedCapped[i] = 1

  Step 6: 角速度钳制 (跳过 AllowFastRotation)
    if (w*w > maxAngVelSq && !(flags[i] & AllowFastRotation)):
      w *= maxAngVel / abs(w)
      isSpeedCapped[i] = 1
    
    AllowFastRotation: 用于以 body 原点为中心的圆形 (如车轮),
    旋转不改变碰撞包络, 隧穿风险为零, 允许高速旋转。
```

### 每子步 Force 复用说明

每个子步的 IntegrateVelocities 读取 **相同的** Force/Torque 值 (从 BodySimSoA, 不在子步内修改)。N 个子步共计施加冲量:

```
N × h × invMass × F = (N × h) × invMass × F = Dt × invMass × F
```

这等于完整一帧的冲量，物理行为正确。Force/Torque 在 #09 FinalizePositionsSystem (Scatter 阶段) 清零。

### Job 签名

```csharp
/// <summary>
/// [BurstCompile] IJobParallelFor — 速度积分 (Force + Gravity + Damping + Clamp)。
/// 
/// 对每个 body (Gather 时已筛选为 awake Dynamic + Kinematic):
///   1. 计算 per-body Padé 阻尼系数 linDamp, angDamp
///   2. 计算外力+重力的速度增量 dv = h * (invMass * force + gravityScale * gravity)
///   3. 计算力矩的角速度增量 dw = h * invInertia * torque
///   4. 合成: v = dv + linDamp * v_old, w = dw + angDamp * w_old
///   5. 线速度钳制 (所有 body)
///   6. 角速度钳制 (跳过 AllowFastRotation 的 body)
/// 
/// Kinematic body 的 InvMass=0, 力/重力项自动归零, 仅阻尼和钳制生效。
/// Static body 不参与 (Gather 时排除或 InvMass=0 + GravityScale=0)。
/// </summary>
[BurstCompile]
public struct IntegrateVelocitiesJob : IJobParallelFor
{
    // --- BodyStateSoA (R/W: 速度) ---
    [NativeDisableUnsafePtrRestriction] public long* VelocityX;
    [NativeDisableUnsafePtrRestriction] public long* VelocityY;
    [NativeDisableUnsafePtrRestriction] public long* AngularVelocity;

    // --- BodySimSoA (RO: body 常量) ---
    [ReadOnly, NativeDisableUnsafePtrRestriction] public long* InvMass;
    [ReadOnly, NativeDisableUnsafePtrRestriction] public long* InvInertia;
    [ReadOnly, NativeDisableUnsafePtrRestriction] public long* LinDamping;
    [ReadOnly, NativeDisableUnsafePtrRestriction] public long* AngDamping;
    [ReadOnly, NativeDisableUnsafePtrRestriction] public long* GravityScale;
    [ReadOnly, NativeDisableUnsafePtrRestriction] public long* ForceX;
    [ReadOnly, NativeDisableUnsafePtrRestriction] public long* ForceY;
    [ReadOnly, NativeDisableUnsafePtrRestriction] public long* Torque;
    [ReadOnly, NativeDisableUnsafePtrRestriction] public byte* Flags;

    // --- BodySimSoA (W: 每帧可变) ---
    [NativeDisableUnsafePtrRestriction] public byte* IsSpeedCapped;

    // --- 全局常量 (PhysicsSettings) ---
    /// <summary>世界重力 X (Q31.32)</summary>
    public long GravityX;
    /// <summary>世界重力 Y (Q31.32)</summary>
    public long GravityY;
    /// <summary>子步时间 h = Dt / SubStepCount (Q31.32)</summary>
    public long H;
    /// <summary>最大线速度平方 (Q31.32)</summary>
    public long MaxLinVelSq;
    /// <summary>最大角速度平方 (Q31.32)</summary>
    public long MaxAngVelSq;
    /// <summary>最大线速度 (Q31.32)</summary>
    public long MaxLinVel;
    /// <summary>最大角速度 (Q31.32)</summary>
    public long MaxAngVel;

    /// <summary>
    /// 对单个 body 执行速度积分。
    /// 全链路定点数 (Q31.32), 无浮点操作, Burst 自动向量化。
    /// </summary>
    public void Execute(int i);
}
```

---

## IntegratePositionsJob

```csharp
/// <summary>
/// [BurstCompile] IJobParallelFor — 位置积分。
/// 对每个 body:
///   deltaPosition += linearVelocity * h
///   deltaRotation = IntegrateRotation(deltaRotation, angularVelocity, h)
/// 
/// 仅操作 BodyStateSoA, 不读 BodySimSoA。
/// InvMass=0 的 body (Static/Kinematic) 通过 math.select 将增量保持为零,
/// 或由 Gather 阶段将 Kinematic 的速度设为用户指定值 (由外部 API 控制)。
/// </summary>
[BurstCompile]
public struct IntegratePositionsJob : IJobParallelFor
{
    // --- BodyStateSoA (W: 增量) ---
    [NativeDisableUnsafePtrRestriction] public long* DeltaPositionX;
    [NativeDisableUnsafePtrRestriction] public long* DeltaPositionY;
    [NativeDisableUnsafePtrRestriction] public long* DeltaRotationCos;
    [NativeDisableUnsafePtrRestriction] public long* DeltaRotationSin;

    // --- BodyStateSoA (RO: 速度) ---
    [ReadOnly, NativeDisableUnsafePtrRestriction] public long* VelocityX;
    [ReadOnly, NativeDisableUnsafePtrRestriction] public long* VelocityY;
    [ReadOnly, NativeDisableUnsafePtrRestriction] public long* AngularVelocity;

    /// <summary>子步时间 h = Dt / SubStepCount (Q31.32)</summary>
    public long H;

    /// <summary>
    /// 对单个 body 执行位置积分。
    /// </summary>
    public void Execute(int i);
}
```

---

## 旋转积分方法

Box2D v3 使用 `FRot` (cos, sin) 表示 2D 旋转。增量旋转积分:

```
// 方案: 标准旋转合成
FP dAngle = angularVelocity * h;
FRot dRot = FRot.FromAngle(dAngle);           // (cos(dAngle), sin(dAngle))
currentRot = FRot.Mul(dRot, currentRot);       // 旋转合成
currentRot = FRot.Normalize(currentRot);        // 保持单位长度 (定点数防漂移)
```

`FRot.Normalize` 在定点数下尤为重要, 防止多子步累积导致旋转矩阵漂移。

---

## 性能分析

| 指标 | 说明 |
|------|------|
| **内存访问 (速度积分)** | 顺序遍历 BodyStateSoA (3列R/W) + BodySimSoA (10列RO), 完美利用 L1 cache line |
| **内存访问 (位置积分)** | 顺序遍历 BodyStateSoA (7列), 纯 BodyStateSoA 操作 |
| **分支** | branchless: InvMass=0 自动跳过力项; 速度钳制用 math.select; AllowFastRotation 用位测试 |
| **并行度** | IJobParallelFor, bodyCount / 64 batch |
| **计算密度 (速度积分)** | 每 body ~20 FP ops (8乘 + 4加 + 2除 + 2比较 + 2 select) |
| **计算密度 (位置积分)** | 每 body ~10 FP ops (3乘 + 2加 + cos/sin + normalize) |
| **Solve 隔离** | 速度积分是 TGS 子步中唯一读 BodySimSoA 的阶段; Solve 热循环完全不接触 BodySimSoA |
