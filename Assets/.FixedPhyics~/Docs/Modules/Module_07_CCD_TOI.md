# Module 07: CCD / TOI (连续碰撞检测)

> 依赖模块: M02 (GJK/Distance — TOI 内核), M03 (Solver — 位置积分后触发)  
> 被依赖: 无 (管线末端)  
> 复用源码: `DistanceFunc.cs` TimeOfImpact (~300行), ShapeCast (~100行), GetSweepTransform; `Manifold.cs` TOIInput/TOIOutput/Sweep  
> 贡献 Infrastructure: [PhysicsWorld](Infrastructure/PhysicsWorld.md) CCD 配置

---

## 1. 模块职责

防止高速物体穿越 (tunneling):

- **Bullet 检测**: 标记高速 body 为 "bullet" (或自动检测 IsFast)
- **TOI 计算**: 对 bullet body 与其碰撞对象执行 Time of Impact, 找到首次接触时刻
- **子步回退**: 将 body 回退到 TOI 时刻, 执行碰撞响应
- **Sweep 管理**: 维护每帧 body 的运动轨迹 (Center0/Rotation0 → Center/Rotation)

---

## 2. 性能设计原则

- **选择性 CCD**: 仅对标记为 bullet 或自动检测为 fast 的 body 执行 TOI (通常 < 5% bodies)
- **复用 GJK**: TOI 内部调用 M02 的 `ShapeDistance` (GJK), 无额外碰撞算法
- **迭代上限**: TOI 外层 20 次, 根查找 50 次, 防止定点数精度导致死循环
- **单帧完成**: CCD 不跨帧, 在 FinalizePositions 后一次性处理所有 bullet
- **标量处理**: TOI 是 per-body 标量计算, 不适合 SIMD (每对的迭代次数不同)

---

## 3. 类设计文档

- [SweepTypes](M07/SweepTypes.md) — Sweep + TOIInput/TOIOutput + CastOutput
- [TOIAlgorithm](M07/TOIAlgorithm.md) — TimeOfImpact 算法详解
- [CCDPipeline](M07/CCDPipeline.md) — CCD 管线集成 (Bullet 检测 + TOI 求解 + 回退)

---

## 4. 类之间的关系

### 4.1 所属关系

```
PhysicsWorld
    ├── EnableContinuous         — 全局 CCD 开关
    └── Settings.MaxCCDSubSteps  — 单 body 最大 TOI 迭代次数

BodySim (Body Archetype + ColdData)
    ├── IsBullet                 — 用户标记: 始终执行 CCD
    ├── IsFast                   — 自动检测: 本帧位移 > 阈值 (每帧重置)
    ├── Center0 / Rotation0      — 帧起始位置 (Sweep.C1/Q1)
    └── Center / Transform.Q     — 帧结束位置 (Sweep.C2/Q2)

DistanceFunc (M02)
    ├── TimeOfImpact(TOIInput) → TOIOutput
    ├── ShapeCast(ShapeCastPairInput) → CastOutput
    └── GetSweepTransform(Sweep, t) → Transform
```

### 4.2 CCD 在管线中的位置

```
... (TGS sub-step loop) ...
#09 FinalizePositionsSystem
    将 DeltaPosition/DeltaRotation 应用到 Transform
    检测 IsFast: 若 |displacement| > shape.maxExtent → IsFast = true

#10 CCDSystem                                        ← THIS MODULE
    1. 收集 bullet + fast bodies → bulletList
    2. 对每个 bullet body:
       a. 构建 Sweep (Center0/Rotation0 → Center/Transform.Q)
       b. 对其 BroadPhase AABB 扩展后的候选碰撞体:
          构建 TOIInput, 调用 TimeOfImpact
       c. 取最小 TOI fraction t*
       d. 回退 bullet body 到 t* 时刻的 transform
       e. 执行碰撞响应 (接触求解或位置校正)
    3. 清除 IsFast 标志

#11 BVHRefitSystem
    ...
```

---

## 5. 使用说明

### 5.1 启用 CCD

```csharp
// 全局启用
worldDef.EnableContinuous = true;

// 标记 bullet body
bodyDef.IsBullet = true;  // 子弹、快速投射物等
```

### 5.2 自动快速检测

不需要手动标记。FinalizePositions 后自动检测:

```
if (displacement² > maxExtent² * 4) → IsFast = true
```

`maxExtent` 为 body 最大 shape 的 AABB 半径。位移超过 shape 尺寸的 2 倍即视为 "fast"。

---

## 6. 注意事项

### 6.1 TOI 精度与定点数

定点数 (Q31.32) 在极小分离距离时精度有限。TOI 的 `target` 和 `tolerance` 设置为 `LinearSlop` 量级 (~0.005m), 保证不会因精度问题卡死。

### 6.2 CCD 不保证零穿越

CCD 减少但不完全消除穿越:
- 仅处理 bullet/fast body (非 bullet 之间不做 CCD)
- TOI 有迭代上限, 极端情况可能未收敛
- 旋转速度极高时, Sweep 线性插值旋转可能不准确

### 6.3 CCD 与 Sleep 的交互

休眠 body 不执行 CCD。如果 bullet 碰到 sleeping body, BroadPhase 会先唤醒该 island (M06), 然后 CCD 才在 awake body 上运行。

### 6.4 Sensor 不参与 CCD

Box2D v3 明确: Sensor shape 不执行 CCD。使用 ray/shape cast 查询代替。

---

## 7. 性能分析

| 指标 | 值 |
|------|-----|
| Fast 检测 | O(body count), ~5 cycles/body (在 FinalizePositions 中已完成) |
| TOI 计算 | ~2000-5000 cycles/pair (GJK + bisection, 取决于迭代次数) |
| 典型场景 | 5 bullet × 10 候选 = 50 TOI calls ≈ 0.1ms @3GHz |
| 最坏情况 | 20 bullet × 50 候选 = 1000 calls ≈ 2ms (需要限制) |
| 缓解策略 | 限制每帧 CCD 总对数, 超限降级为离散碰撞 |

---

## 8. 目标文件清单

### M07 自有文件

| 文件 | 内容 |
|------|------|
| `Collision/DistanceAlgorithm.cs` (partial) | TOI 算法: `DistanceFunc.TimeOfImpact` 静态方法 (与 GJK 同文件, 复用 DistanceProxy/Simplex) |
| `Systems/CCDSystem.cs` | CCD 管线编排 (Bullet 收集 + TOI + 回退) |

### M07 复用文件 (M02)

| 文件 | 复用内容 |
|------|---------|
| `Collision/DistanceFunc.cs` | ShapeDistance (GJK), GetSweepTransform |
| `Collision/Manifold.cs` | TOIInput, TOIOutput, Sweep, ShapeCastPairInput |

### M07 向 Infrastructure 贡献的字段

| Infrastructure 文件 | M07 贡献 |
|---------------------|---------|
| `Core/PhysicsWorld.cs` | EnableContinuous |
| `Core/PhysicsSettings.cs` | MaxCCDSubSteps |
| `Infrastructure/BodyArchetype.md` | BodySim: IsBullet, IsFast, Center0, Rotation0 |
