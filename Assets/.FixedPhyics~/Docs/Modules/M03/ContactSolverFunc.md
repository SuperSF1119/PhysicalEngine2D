# ContactSolverFunc (约束求解函数)

> 所属模块: [M03 TGS GraphColoring](../Module_03_TGS_GraphColoring.md)  
> 目标文件: `Solver/ContactSolverFunc.cs`  
> 复用: `FixedBox2DV3/Dynamics/ContactSolver.cs` (~1162行, 直接移植)  
> 特性: `[BurstCompile]` 静态类

## 职责

约束求解的核心函数集。每个函数有 SIMD (4-lane) 和 scalar (overflow) 两个版本。

## 所属关系

- **调用者**: TGSStepLoop (按颜色遍历, 调用 SIMD 版; 最后调用 overflow scalar 版)
- **读写**: BodyStateSoA (速度 + 增量位移), ContactConstraintFPW4/ContactConstraint (约束数据 + 冲量)
- **Prepare 读**: BodySimSoA.InvMass/InvInertia (缓存到 FPW4), EntityToSim (解析 BodyEntityIndex → SimIndex)
- **Solve/WarmStart/Restitution**: 不读 BodySimSoA (InvMass/InvI 已缓存在 FPW4 中)
- **依赖**: Softness (BiasRate/MassScale/ImpulseScale)

---

## 5 个求解阶段

### Phase 1: Prepare (构建约束)

```csharp
/// <summary>
/// [SIMD] 从 ContactSim gather 数据, 构建 ContactConstraintFPW4。
/// 每 4 个同色 Contact 打包。计算 effectiveMass, Softness, 锚点。
/// 
/// Body 引用解析:
///   IndexA = EntityToSim[contact.BodyEntityIdxA]  (EntityIndex → SimIndex)
///   IndexB = EntityToSim[contact.BodyEntityIdxB]
///   InvMassA = BodySimSoA.InvMass[IndexA]      (从 BodySimSoA 缓存到 FPW4)
///   InvIA    = BodySimSoA.InvInertia[IndexA]
/// 
/// 缓存后, Solve/WarmStart/Restitution 直接读 FPW4 中的 InvMass/InvI,
/// 不再访问 BodySimSoA, 确保 Solve 热循环的 cache footprint 最小。
/// </summary>
public static void PrepareContactsTask(
    int startIndex, int endIndex,
    ContactSolverContext context);

/// <summary>[标量] overflow 约束构建</summary>
public static void PrepareOverflowContacts(in ContactSolverContext context);
```

### Phase 2: WarmStart (仅首子步)

```csharp
/// <summary>
/// [SIMD] 使用上帧缓存的冲量加速收敛。
/// 将 NormalImpulse/TangentImpulse 施加到 body 速度。
/// 
/// 性能优化: 使用 GatherBodiesVelocityOnly_FP 仅 gather 速度 (3 字段),
/// 不 gather DeltaPosition/DeltaRotation (4 字段), 减少 57% gather 带宽。
/// ScatterBodies_FP 已天然只写速度, 无需拆分。
/// 
/// 前置条件: ManifoldPoint 帧间匹配已在 NarrowPhase MergeContactsJob 中完成,
/// NormalImpulse/TangentImpulse 已正确传递到新帧的匹配接触点 (通过 ManifoldPoint.Id)。
/// 新接触 (无匹配旧点) 的冲量为 0, 等效于不 warm start。
/// </summary>
public static void WarmStartContactsTask(
    int startIndex, int endIndex,
    ContactSolverContext context, int colorIndex);

/// <summary>[标量] overflow warm start</summary>
public static void WarmStartOverflowContacts(in ContactSolverContext context);
```

**颜色间依赖 (WarmStart + Solve 共用)**: WarmStart 修改 BodyStateSoA 中的 body 速度。不同颜色的约束可能共享同一个 body (例如 body B 同时参与 color 0 和 color 1 的约束)。因此 WarmStart 与 Solve 一样, 必须按颜色顺序执行。

**链式调度** (不使用逐色 Complete, 改用 JobHandle 依赖链):

```
handle = WarmStart color 0 .ScheduleParallel(..., handle)
handle = WarmStart color 1 .ScheduleParallel(..., handle)
...
handle = WarmStart color N-1 .ScheduleParallel(..., handle)
handle = WarmStart overflow .Schedule(..., handle)
// 无中间 Complete — 颜色顺序由 JobHandle 依赖链保证
```

同色内约束互不共享 body (由图着色保证), 可安全并行。

### Phase 3: Solve (每子步调用两次: biased + unbiased)

```csharp
/// <summary>
/// [SIMD] 求解接触约束。核心 PGS 迭代。
/// useBias=true: 施加 Softness 位置校正 (分离收敛)
/// useBias=false: 纯速度约束 (动量守恒)
/// 每接触点: 法向冲量 (分离/穿透) + 切向冲量 (摩擦, 钳制到 friction * normalImpulse)
/// </summary>
public static void SolveContactsTask(
    int startIndex, int endIndex,
    in ContactSolverContext context,
    int colorIndex, bool useBias);

/// <summary>[标量] overflow 求解</summary>
public static void SolveOverflowContacts(
    in ContactSolverContext context, bool useBias);
```

### Phase 4: ApplyRestitution (子步循环后一次)

```csharp
/// <summary>
/// [SIMD] 对满足速度阈值的接触施加弹性恢复冲量。
/// 仅当 relativeVelocity > RestitutionThreshold 时施加。
/// </summary>
public static void ApplyRestitutionTask(
    int startIndex, int endIndex,
    ContactSolverContext context, int colorIndex);

/// <summary>[标量] overflow restitution</summary>
public static void ApplyOverflowRestitution(in ContactSolverContext context);
```

### Phase 5: StoreImpulses (子步循环后一次)

```csharp
/// <summary>
/// [SIMD] 将求解后的冲量写回 ContactSim (warm start 缓存)。
/// 下帧 WarmStart 使用。
/// </summary>
public static void StoreImpulsesTask(
    int startIndex, int endIndex,
    ContactSolverContext context);

/// <summary>[标量] overflow store</summary>
public static void StoreOverflowImpulses(in ContactSolverContext context);
```

---

## SIMD 辅助函数 (private)

| 函数 | 职责 |
|------|------|
| `GatherBodies_FP` | 4 body states (全 7 字段) → BodyStateFPW4 (Solve 用) — **无分支版** |
| `GatherBodiesVelocityOnly_FP` | 4 body 速度 (仅 3 字段) → BodyVelocityFPW4 (**WarmStart 专用**, -57% 带宽, 无分支) |
| `ScatterBodies_FP` | BodyStateFPW4 → 4 body states (仅写速度, WarmStart/Solve 共用) — **无分支版** |
| `ZeroW / SplatW / MulAddW / MulSubW` | FPW4 算术 |
| `DotW / CrossW` | FVec2W4 向量运算 |
| `RotateVectorW4` | FRotW4 旋转向量 |
| `GreaterThanW / EqualsW / BlendW` | FPW4 条件选择 (branchless) |

---

## 无分支 Gather/Scatter 方案 (哨兵 Index=0 优化)

### 问题: 旧实现每 lane 28 次分支

旧 `GatherBodies_FP` 对每个 lane 检查 `NullIndex` (4 lane × 7 字段 = 28 次分支):

```csharp
// 旧实现: 每行一次分支, 7 字段 × 4 lane = 28 次分支
FP.FromRaw(indices.x == Core.NullIndex ? Zero : states.VelocityX[indices.x])
```

旧 `ScatterBodies_FP` 每 lane 一个 if 分支 (4 lane × 3 字段写 = 12 次条件写):

```csharp
// 旧实现: 4 次 if 分支 (每 lane 一次)
if (indices.x != Core.NullIndex) {
    states.VelocityX[indices.x] = body.V.X[0].RawValue;
    states.VelocityY[indices.x] = body.V.Y[0].RawValue;
    states.AngularVel[indices.x] = body.W[0].RawValue;
}
```

### 解决: 哨兵 NullSimIndex = 0

新设计中 BodyStateSoA 的 index 0 保留为哨兵:

- Capacity = MaxBody + 1 (index 0 = 哨兵, 真实 body 从 index 1 开始)
- 哨兵初始化: VelocityX/Y/AngularVelocity = 0, DeltaPosX/Y = 0, DeltaRotC = FP.One, DeltaRotS = 0
- SIMD padding lane 和 static body 的 IndexA/B 设为 0 (而非旧的 NullIndex = -1)
- FPW4 中对应 lane 的 InvMass/InvI = 0 (冲量施加无效果)

### 新 GatherBodies_FP: 零分支直读

```csharp
/// <summary>
/// [无分支] Gather 4 body states。Index=0 (哨兵) 天然返回零速度 + 单位旋转。
/// 消除旧实现的 28 次 NullIndex 分支。
/// </summary>
[MethodImpl(MethodImplOptions.AggressiveInlining)]
public static BodyStateFPW4 GatherBodies_FP(in BodyStateSoA states, int4 indices)
{
    var body = new BodyStateFPW4();
    body.V.X = new FPW4(
        FP.FromRaw(states.VelocityX[indices.x]),
        FP.FromRaw(states.VelocityX[indices.y]),
        FP.FromRaw(states.VelocityX[indices.z]),
        FP.FromRaw(states.VelocityX[indices.w]));
    // ... 其余 6 字段同理, 直接索引, 无 if 分支 ...
    return body;
}
```

### 新 ScatterBodies_FP: 零分支直写 — 安全性证明

关键问题: 写入 index=0 (哨兵) 是否安全?

**安全性链式推导:**

```
前提 1: FPW4 中, 哨兵 lane 的 InvMassA/B = 0, InvIA/B = 0
         (由 Prepare 阶段保证: Padding 约束设置 InvMass=0)

前提 2: Solve 内循环:
         impulse = -(NormalMass * massScale * (vn + bias)) - impulseScale * totalNormalImpulse
         vA.X -= InvMassA * Px   ← InvMassA=0 → vA.X 不变
         wA   -= InvIA * cross   ← InvIA=0   → wA 不变

推导: 哨兵 lane 经过 Solve 后, 速度值 ≡ Gather 时读到的值 (即 0)

结论: ScatterBodies_FP 写入 index=0 时:
       states.VelocityX[0] = 0  (等于哨兵初始值)
       states.VelocityY[0] = 0
       states.AngularVel[0] = 0
       → 哨兵值不被污染, 后续 Gather 读到的仍是 0
```

```csharp
/// <summary>
/// [无分支] Scatter 4 body 速度回 SoA。
/// 哨兵 lane (index=0) 写入 0 (因 InvMass=0 → 速度不变), 不污染哨兵。
/// 消除旧实现的 4 次 if 分支。
/// </summary>
[MethodImpl(MethodImplOptions.AggressiveInlining)]
public static void ScatterBodies_FP(ref BodyStateSoA states, int4 indices, in BodyStateFPW4 body)
{
    states.VelocityX[indices.x] = body.V.X[0].RawValue;
    states.VelocityY[indices.x] = body.V.Y[0].RawValue;
    states.AngularVel[indices.x] = body.W[0].RawValue;

    states.VelocityX[indices.y] = body.V.X[1].RawValue;
    states.VelocityY[indices.y] = body.V.Y[1].RawValue;
    states.AngularVel[indices.y] = body.W[1].RawValue;

    states.VelocityX[indices.z] = body.V.X[2].RawValue;
    states.VelocityY[indices.z] = body.V.Y[2].RawValue;
    states.AngularVel[indices.z] = body.W[2].RawValue;

    states.VelocityX[indices.w] = body.V.X[3].RawValue;
    states.VelocityY[indices.w] = body.V.Y[3].RawValue;
    states.AngularVel[indices.w] = body.W[3].RawValue;
}
```

### 多线程写冲突分析

**问: 多个 FPW4 块同时 Scatter 到 index=0 是否有 data race?**

答: 技术上存在并发写 index=0, 但因:
1. 同色内约束不共享 body (图着色保证), 不会有两个不同 FPW4 的非 padding lane 写同一真实 body index
2. 多个 FPW4 的 padding lane 同时写 index=0 = 多个线程写 0 到同一地址
3. 写入值恒为 0 (前述证明), 因此无论哪个线程"赢", 结果都是 0

结论: **无 data race 风险** (同一值的冗余写不构成语义上的竞争)。

但在 `ENABLE_UNITY_COLLECTIONS_CHECKS` 下, Unity 的安全系统可能报告 index=0 的并发写警告。
建议: Job struct 的 NativeArray 标注 `[NativeDisableContainerSafetyRestriction]` 对 BodyStateSoA 的指针数组, 或使用 `unsafe long*` 绕过安全检查 (已在设计中使用)。

### 性能收益估算

| 指标 | 旧 (带分支) | 新 (无分支) | 节省 |
|------|------------|-----------|------|
| Gather 分支数 | 28/FPW4 | 0 | -100% |
| Scatter 分支数 | 4/FPW4 | 0 | -100% |
| 分支预测失败 (worst case) | ~3-5/FPW4 | 0 | 消除流水线 stall |
| 对 1K contacts × 4 sub-steps | ~32K 分支 | 0 | 对 Burst 编译器友好, 更好的自动向量化 |

`unsafe long*` 直接索引 (非 NativeArray), Burst 可将 12 条 store 连续发射, 无 branch penalty。

---

## 求解核心逻辑 (Solve 内循环)

### 分离状态三分支 (Speculative Contact 对齐 Box2D v3)

每个接触点的 separation `s` 决定偏置策略。`s` 的计算:

```
rsA = Rotate(deltaRotA, anchorA)     // 锚点随增量旋转
rsB = Rotate(deltaRotB, anchorB)
ds  = (deltaPosB - deltaPosA) + (rsB - rsA)   // 增量位移向量
s   = dot(normal, ds) + BaseSeparation         // 当前分离量 (>0=已分离, <0=穿透)
```

三种分离状态及其偏置参数:

| # | 状态 | 条件 | velocityBias | massScale | impulseScale | 物理含义 |
|---|------|------|-------------|-----------|-------------|---------|
| 1 | **投机分离** | s > 0 | `s * invH` | 1.0 | 0.0 | 物体已分离，以恰好下步结束分离的速率推开，防止鬼碰撞 |
| 2 | **穿透 + biased** | s ≤ 0, useBias=true | `max(BiasRate * s, -PushOutVelocity)` | softness.MassScale | softness.ImpulseScale | 物体穿透，Softness 弹簧-阻尼位置校正 (钳制防止过冲) |
| 3 | **穿透 + unbiased** | s ≤ 0, useBias=false | 0 | 1.0 | 0.0 | 纯速度约束，动量守恒，不做位置修正 |

SIMD 无分支实现 (对齐旧 FixedBox2DV3 已验证逻辑):

```csharp
// biasRate/massScale/impulseScale 在 useBias=false 时为 0/1/0 (外层设置)
FPW4 specBias = s * invH;                                     // 投机偏置
FPW4 softBias = FPW4.Max(biasRate * s, negPushOutVelocity);   // 软偏置 (钳制)
FPW4 mask = FPW4.CmpGt(s, FPW4.Zero);                        // s > 0 掩码
FPW4 bias = FPW4.Blend(softBias, specBias, mask);             // 无分支选择
```

当 useBias=false 时: biasRate=0 → softBias = max(0, -pushout) = 0 (因 pushout > 0)。
投机分离 (s > 0) 无论 useBias 为何值都生效，物理正确 — 已分离物体始终应被推开。

### 法向冲量求解

```
对每个接触点 (Point 1, Point 2):
    1. 计算分离量 s (三分支) → velocityBias, massScale, impulseScale
    2. 计算相对法向速度 vn = dot(vB + cross(wB, rB) - vA - cross(wA, rA), normal)
    3. 法向冲量增量 = -(NormalMass * massScale * (vn + bias)) - (impulseScale * totalNormalImpulse)
    4. 钳制: newTotal = max(0, totalNormalImpulse + impulse); delta = newTotal - totalNormalImpulse
    5. 更新 MaxNormalImpulse = max(MaxNormalImpulse, delta)  // 注意: 用 delta 非 total (修复旧 SIMD bug)
    6. 施加法向冲量 delta 到 body A/B velocity
```

### 切向冲量求解 (摩擦)

```
对每个接触点:
    5. 计算切向相对速度 vt = dot(relativeV, tangent)
    6. 切向冲量增量 = TangentMass * (-vt)
    7. 库仑摩擦钳制: |totalTangentImpulse| ≤ friction * totalNormalImpulse
    8. 施加切向冲量 delta 到 body A/B velocity
```

### 数据流: Solve 阶段的 BodyStateSoA 访问

```
Solve (biased/unbiased) 对 BodyStateSoA 的访问模式:
  READ:  DeltaPositionX/Y, DeltaRotationC/S  (计算 ds → 分离量 s)
  R/W:   VelocityX/Y, AngularVelocity        (施加冲量)
  注意:  Solve 不写 DeltaPos/DeltaRot — 仅 IntegratePositions 写入 delta
```
