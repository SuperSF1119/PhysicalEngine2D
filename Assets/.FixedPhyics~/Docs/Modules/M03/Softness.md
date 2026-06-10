# Softness (软约束参数)

> 所属模块: [M03 TGS GraphColoring](../Module_03_TGS_GraphColoring.md)  
> 目标文件: `Solver/Softness.cs`  
> 复用: `FixedBox2DV3/Dynamics/ContactSolver.cs` Softness 段  
> 特性: `[StructLayout(Sequential)]`, 无 GC

## 职责

封装 TGS 软约束的 3 个参数, 替代传统 Baumgarte 稳定化。使用隐式弹簧-阻尼模型将约束求解产生的位置校正平滑化, 提升稳定性。

## 所属关系

- **逻辑所属**: M03 Solver, 贡献给 ContactSolverContext
- **物理存储**: 栈变量 / ContactSolverContext 字段
- **使用者**: ContactSolverFunc.SolveContactsTask (biased phase)
- **参考**: Erin Catto "Solver2D" softness model

---

## 结构定义

```csharp
/// <summary>
/// 软约束参数三元组。控制 TGS 偏置求解的收敛行为。
/// BiasRate: 分离误差 → 偏置速度的比率 (类似弹簧刚度)
/// MassScale: 有效质量缩放 (1 = 刚性, <1 = 柔性)
/// ImpulseScale: 冲量累积缩放 (0 = 无累积修正)
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public struct Softness
{
    public FP BiasRate;      // 8B
    public FP MassScale;     // 8B
    public FP ImpulseScale;  // 8B
    // Total: 24B, 自然 8B 对齐
}
```

## 内存对齐

| 字段 | Offset | Size | 对齐 |
|------|--------|------|------|
| BiasRate | 0 | 8B | 8B (FP) |
| MassScale | 8 | 8B | 8B |
| ImpulseScale | 16 | 8B | 8B |
| **Total** | — | **24B** | 无 padding |

---

## 静态工厂方法

```csharp
/// <summary>
/// 根据赫兹频率和阻尼比计算软约束三元组。
/// hertz: 约束频率 (30~120 Hz typical, 越高越刚性)
/// dampingRatio: 阻尼比 (1.0 = 临界阻尼)
/// h: 子步时间步长 (dt / subStepCount)
/// 推导:
///   omega = 2 * pi * hertz
///   d = 2 * dampingRatio * omega (damping coefficient)
///   k = omega * omega (spring stiffness)
///   softness = 1 / (h*d + h*h*k) 
///   BiasRate = h * k * softness
///   MassScale = d * softness (→ 在 effective mass 上缩放)
///   ImpulseScale = h * k * softness (→ 在旧冲量上缩放)
/// </summary>
[BurstCompile]
public static Softness MakeSoft(FP hertz, FP dampingRatio, FP h);

/// <summary>
/// 返回硬约束参数 (BiasRate=0.3, MassScale=1, ImpulseScale=0)。
/// 用于不需要软化的约束 (如关节极限)。
/// </summary>
[BurstCompile]
public static Softness MakeHard();
```

---

## 在求解中的应用 (完整三分支, 对齐 Box2D v3)

### 分离状态三分支

每个接触点根据当前分离量 `s` 选择不同的偏置策略。`s` 的计算详见 [ContactSolverFunc](ContactSolverFunc.md)。

```
s = dot(normal, ds) + BaseSeparation    // 当前分离量 (>0=已分离, <0=穿透)
```

| # | 条件 | velocityBias | massScale | impulseScale | 应用场景 |
|---|------|-------------|-----------|-------------|---------|
| 1 | **s > 0** (投机分离) | `s * invH` | 1.0 | 0.0 | 物体已分离 (speculative contact), 推回接触面 |
| 2 | **s ≤ 0, useBias=true** (穿透校正) | `max(BiasRate * s, -PushOutVelocity)` | MassScale | ImpulseScale | 物体穿透, Softness 弹簧-阻尼位置校正 |
| 3 | **s ≤ 0, useBias=false** (纯速度) | 0 | 1.0 | 0.0 | 动量守恒, 不做位置修正 |

### 完整冲量公式

```
// 1. 根据分离状态选择参数 (上表)
//    SIMD 无分支实现: 用 CmpGt(s, 0) 掩码 Blend 投机偏置 vs 软偏置

// 2. 法向冲量 (Normal impulse)
delta = -(NormalMass * massScale * (vn + velocityBias)) - (impulseScale * totalNormalImpulse)
newTotal = max(0, totalNormalImpulse + delta)       // 钳制: 法向冲量不允许为负 (只推不拉)
appliedDelta = newTotal - totalNormalImpulse         // 实际施加的增量
totalNormalImpulse = newTotal
maxNormalImpulse = max(maxNormalImpulse, appliedDelta)  // 追踪最大增量 (非 total! 修复旧 SIMD bug)

// 3. 施加法向冲量
vA -= InvMassA * appliedDelta * normal
wA -= InvIA * cross(anchorA, appliedDelta * normal)
vB += InvMassB * appliedDelta * normal
wB += InvIB * cross(anchorB, appliedDelta * normal)

// 4. 切向冲量 (Tangent/Friction impulse)
vtDelta = -(TangentMass * vt)
newTotal = clamp(totalTangentImpulse + vtDelta, -friction * totalNormalImpulse, friction * totalNormalImpulse)
appliedDelta = newTotal - totalTangentImpulse
totalTangentImpulse = newTotal

// 5. 施加切向冲量 (类似法向)
```

### Softness 参数在三分支中的作用

| 参数 | 分支 1 (投机) | 分支 2 (穿透 biased) | 分支 3 (穿透 unbiased) |
|------|-------------|---------------------|----------------------|
| BiasRate | ✗ 不使用 | ✓ `BiasRate * s` → 偏置速度 | ✗ 不使用 |
| MassScale | 1.0 (刚性) | `MassScale < 1` → 柔化约束 | 1.0 (刚性) |
| ImpulseScale | 0.0 (无修正) | `ImpulseScale * totalImpulse` → 抑制累积过冲 | 0.0 (无修正) |

`MassScale` 和 `ImpulseScale` 共同确保迭代收敛时不会产生过冲或振荡:
- `MassScale < 1` 降低有效质量 → 单次冲量更小 → 收敛更慢但更稳定
- `ImpulseScale > 0` 引入已累积冲量的负反馈 → 抑制过冲
- 二者由弹簧-阻尼模型导出, 在物理上等价于阻尼弹簧约束

### PushOutVelocity 钳制

`max(BiasRate * s, -PushOutVelocity)` 确保:
- 深穿透 (大负 s) 时偏置速度不超过 PushOutVelocity (默认 3.0 m/s)
- 防止堆叠场景中底部物体被瞬间弹射
- PushOutVelocity 越大, 穿透修复越快但越不稳定; 越小, 越平滑但修复慢
