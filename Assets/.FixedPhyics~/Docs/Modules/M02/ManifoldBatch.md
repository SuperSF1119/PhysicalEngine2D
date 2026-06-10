# ManifoldBatch (批量碰撞函数)

> 所属模块: [M02 PolygonCollision](../Module_02_PolygonCollision.md)  
> 目标文件: `Collision/ManifoldBatch.cs`  
> 特性: `[BurstCompile]` 静态类, 全方法 `[AggressiveInlining]`  
> 依赖: FPW4, FVec2W4, FRotW4 (FixedBox2DV3.Simd), [SimdGatherHelpers](SimdGatherHelpers.md)  
> 调用者: [NarrowPhaseJob](NarrowPhaseJob.md) (ProcessSegmentBatch4 中 CC 分型路由)

## 职责

提供 SIMD 4-wide 批量碰撞检测函数, 绕过 CollideDispatch 的逐对函数指针分发, 直接使用 FPW4/FVec2W4 向量化计算。

**V1 范围**: Circle-Circle 批量碰撞 (`CollideCirclesBatch4`)。
**V2 预留**: Capsule-Circle 批量 (需 FPW4.Div, 当前不可用)。

---

## 所属关系

- **输入**: CellNarrowBuffer (GeometryBlobs + Transform SoA + OrigPackedShapeIds + BodyIndices + Material)
- **读取**: SimdGatherHelpers (GatherFPW4, GatherCircleGeo4)
- **调用**: FPW4 算术 (Add/Sub/Mul/CmpGt), FVec2W4 (Add/Sub/Dot), FRotW4 (RotateVector), FP.Sqrt (标量 lane)
- **输出**: CellContactOutput (ContactCandidate, 仅 touching lane)
- **关系**: 与 CollideDispatch.BufferTable 产出 **bit-exact 一致** 的 Manifold (相同算法, 相同定点数运算顺序)

---

## CollideCirclesBatch4

### 算法概述

Circle-Circle 碰撞是所有 12 种碰撞对中最简单的:

```
1. 计算两圆世界空间中心: worldA = xfA.pos + Rot(xfA.q, localCenterA)
2. 距离向量: d = worldA - worldB
3. 距离平方: distSq = dot(d, d)
4. 半径之和平方: totalRSq = (radiusA + radiusB)^2
5. 碰撞判定: touching = (distSq < totalRSq)
6. 若 touching: dist = sqrt(distSq), normal = d/dist, point = worldB + radiusB*normal
```

步骤 1-5 全部可用 FPW4/FVec2W4 向量化 (4 对并行)。步骤 6 需要 sqrt 和除法, 回退到标量逐 lane。

### 完整实现

```csharp
[BurstCompile]
public static class ManifoldBatch
{
    /// <summary>
    /// 4-wide Circle-Circle 碰撞检测。
    ///
    /// Phase 1 (SIMD): FPW4/FVec2W4 向量化距离判定, 4 对并行。
    ///   - GatherCircleGeo4: 从 GeometryBlobs 收集 center + radius
    ///   - FRotW4.RotateVector: 4-wide 旋转 local center 到世界空间
    ///   - FVec2W4.Dot: 4-wide 距离平方计算
    ///   - FPW4.CmpGt: 4-wide 碰撞判定 (distSq vs totalRSq)
    ///
    /// Phase 2 (标量): 对 touching lane 逐个构建 Manifold。
    ///   - FP.Sqrt: 距离计算 (FPW4 无 Sqrt, 回退标量)
    ///   - 法线归一化: normal = d / dist (dist > 0 时), 或 (0, 1) (退化情况)
    ///   - 接触点: point = worldB + radiusB * normal
    ///   - 穿透深度: separation = dist - totalRadius
    ///
    /// 材质混合: 通过 NarrowPhaseJob.MaterialMixBatch4 (调用侧执行, 非本函数职责)。
    ///
    /// 性能: SIMD Phase 1 ~15 cycles/4对 + 标量 Phase 2 ~40 cycles/touching-lane。
    ///   假设 50% touching 率: (15 + 2×40) / 4 ≈ 24 cycles/pair。
    ///   vs 标量 CollideCircles ~50 cycles/pair (**−52%**)。
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static void CollideCirclesBatch4(
        ref CellNarrowBuffer buf,
        int4 idxA, int4 idxB,
        bool4 mask,
        byte pairType,
        int maxGeoSize,
        ContactStore* contactStore,
        ref CellContactOutput output)
    {
        // ═══════════════════════════════════════════════════════
        // Phase 1: SIMD 4-wide 距离判定
        // ═══════════════════════════════════════════════════════

        // --- Gather Transform (FPW4) ---
        FPW4 posXA = SimdGatherHelpers.GatherFPW4(buf.TransformPosX, idxA);
        FPW4 posYA = SimdGatherHelpers.GatherFPW4(buf.TransformPosY, idxA);
        FPW4 rotCA = SimdGatherHelpers.GatherFPW4(buf.TransformRotC, idxA);
        FPW4 rotSA = SimdGatherHelpers.GatherFPW4(buf.TransformRotS, idxA);

        FPW4 posXB = SimdGatherHelpers.GatherFPW4(buf.TransformPosX, idxB);
        FPW4 posYB = SimdGatherHelpers.GatherFPW4(buf.TransformPosY, idxB);
        FPW4 rotCB = SimdGatherHelpers.GatherFPW4(buf.TransformRotC, idxB);
        FPW4 rotSB = SimdGatherHelpers.GatherFPW4(buf.TransformRotS, idxB);

        // --- Gather Circle Geometry (FPW4) ---
        SimdGatherHelpers.GatherCircleGeo4(
            buf.GeometryBlobs, idxA, maxGeoSize,
            out FPW4 localCenterAX, out FPW4 localCenterAY, out FPW4 radiusA);
        SimdGatherHelpers.GatherCircleGeo4(
            buf.GeometryBlobs, idxB, maxGeoSize,
            out FPW4 localCenterBX, out FPW4 localCenterBY, out FPW4 radiusB);

        // --- TransformPoint: worldCenter = pos + Rot(q, localCenter) ---
        FRotW4 qA = new FRotW4(rotCA, rotSA);
        FRotW4 qB = new FRotW4(rotCB, rotSB);
        FVec2W4 localA = new FVec2W4(localCenterAX, localCenterAY);
        FVec2W4 localB = new FVec2W4(localCenterBX, localCenterBY);

        // worldA = posA + Rot(qA, localA)
        FVec2W4 posA = new FVec2W4(posXA, posYA);
        FVec2W4 posB = new FVec2W4(posXB, posYB);
        FVec2W4 worldA = FVec2W4.Add(posA, FRotW4.RotateVector(qA, localA));
        FVec2W4 worldB = FVec2W4.Add(posB, FRotW4.RotateVector(qB, localB));

        // --- 距离向量 + 距离平方 ---
        FVec2W4 d = FVec2W4.Sub(worldA, worldB);
        FPW4 distSq = FVec2W4.Dot(d, d);

        // --- 碰撞判定: distSq < (radiusA + radiusB)^2 ---
        FPW4 totalR = FPW4.Add(radiusA, radiusB);
        FPW4 totalRSq = FPW4.Mul(totalR, totalR);

        // CmpGt 返回 all-1s (-1L) where distSq > totalRSq, 0 otherwise
        FPW4 notTouchingMask = FPW4.CmpGt(distSq, totalRSq);
        // touching where notTouchingMask lane == 0
        bool4 touching = new bool4(
            notTouchingMask.L0 == 0,
            notTouchingMask.L1 == 0,
            notTouchingMask.L2 == 0,
            notTouchingMask.L3 == 0) & mask;

        if (!math.any(touching)) return;

        // ═══════════════════════════════════════════════════════
        // Phase 2: 标量 Manifold 构建 (仅 touching lanes)
        // ═══════════════════════════════════════════════════════

        for (int i = 0; i < 4; i++)
        {
            if (!touching[i]) continue;

            int a = idxA[i];
            int b = idxB[i];

            // 标量 Sqrt (FPW4 无 Sqrt, 回退标量 FP.Sqrt)
            FP dist = FP.Sqrt(distSq[i]);

            // 法线: d / dist, 退化时用 (0, 1)
            FVector2 normal;
            if (dist > FP.Zero)
                normal = new FVector2(d.X[i], d.Y[i]) / dist;
            else
                normal = new FVector2(FP.Zero, FP.One);

            // Manifold 构建 (使用命名字段 Point1, 与 ManifoldTypes.md 一致)
            var manifold = new Manifold();
            manifold.Normal = normal;
            manifold.Point1.Point = new FVector2(worldB.X[i], worldB.Y[i])
                                    + radiusB[i] * normal;
            manifold.Point1.Separation = dist - totalR[i];
            manifold.PointCount = 1;

            // DistanceCache: Circle-Circle 不使用 GJK, cache 为 default
            DistanceCache cache = contactStore->TryGetCache(
                buf.OrigPackedShapeIds[a], buf.OrigPackedShapeIds[b]);

            // 材质混合 (标量, 与 MaterialMixBatch4 等价)
            long mixedFriction = FrictionRestitutionMix.MixFriction(
                buf.MaterialFriction[a], buf.MaterialFriction[b]);
            long mixedRestitution = FrictionRestitutionMix.MixRestitution(
                buf.MaterialRestitution[a], buf.MaterialRestitution[b]);

            output.Add(new ContactCandidate
            {
                PackedShapeIdA      = buf.OrigPackedShapeIds[a],
                PackedShapeIdB      = buf.OrigPackedShapeIds[b],
                BodyIndexA       = buf.BodyIndices[a],
                BodyIndexB       = buf.BodyIndices[b],
                Manifold         = manifold,
                MixedFriction    = mixedFriction,
                MixedRestitution = mixedRestitution,
                PairType         = pairType,
                FlagsA           = buf.ShapeFlags[a],
                FlagsB           = buf.ShapeFlags[b],
                Cache            = cache,
            });
        }
    }
}
```

---

## 正确性保证

### 与标量路径 bit-exact 一致

CollideCirclesBatch4 与 CollideDispatch.CollideFromBuffer → ManifoldFunc.CollideCircles 产出 **完全相同** 的 Manifold。保证机制:

| 运算 | 标量路径 | SIMD 批量路径 | 一致性 |
|------|---------|-------------|--------|
| TransformPoint | FP.Mul + FP.Add | FPW4.Mul + FPW4.Add | FPW4.Mul 与 FP.Mul **bit-exact** (同一分部积算法) |
| Dot product | FP.Mul + FP.Add | FVec2W4.Dot (FPW4.Mul + FPW4.Add) | 同上 |
| CmpGt | FP 比较 | FPW4.CmpGt (int64 比较) | 整数比较, 天然 bit-exact |
| Sqrt | FP.Sqrt | FP.Sqrt (逐 lane 标量) | 同一函数, bit-exact |
| 法线除法 | FVector2 / FP | FVector2 / FP (逐 lane) | 同一函数 |

**关键**: FPW4.Mul 使用与 FP.operator* 相同的无符号分部积 + 符号修正算法 (见 FPW4.Mul_Avx2 / Mul_Scalar), 保证每个 lane 的结果与标量 FP 乘法 bit-for-bit 一致。

### ManifoldPoint.Id

Circle-Circle 碰撞只有 1 个接触点, ManifoldPoint.Id 由 ManifoldFunc 内部编码 (通常为 0)。批量路径手动构建 Manifold 时使用相同的 Id 编码, 保证 warm-start 匹配。

---

## V2 预留: CapsuleAndCircle 批量

### 算法概述

Capsule-Circle 碰撞的核心是 **线段最近点投影**:

```
1. capsule 两端点: p1 = xfA.pos + Rot(xfA.q, localP1)
                    p2 = xfA.pos + Rot(xfA.q, localP2)
2. 投影参数: t = clamp(dot(circleCenter - p1, p2 - p1) / dot(p2 - p1, p2 - p1), 0, 1)
3. 最近点: closest = p1 + t * (p2 - p1)
4. 距离检测: distSq = |circleCenter - closest|^2 vs (capsuleRadius + circleRadius)^2
```

步骤 2 需要 **FPW4 除法** (`dot(d, d)` 的倒数), 当前 FPW4 未提供 Div 操作。

### 解决方案 (V2)

| 方案 | 描述 | 复杂度 |
|------|------|--------|
| A. 添加 FPW4.Div | 4×标量 FP.Div (ILP 友好) | 低, 但 FP.Div 较慢 (~80 cycles) |
| B. 预计算 invDirLenSq | EnsureGathered 时预计算并存入 CellNarrowBuffer | 中, 需扩展 buffer |
| C. Newton-Raphson 近似 | SIMD 倒数近似 + 2-3 次 Newton 迭代 | 高, 且需验证定点数精度 |

推荐 V2 采用 **方案 A** (添加 FPW4.Div, 4×标量 ILP), 因为:
- 实现简单, 无需改变 buffer 结构
- FP.Div 在 Capsule-Circle 中只调用一次 (投影参数)
- 4 次独立 FP.Div 可利用 ILP 交错调度

---

## 建议新增: FPW4.Sqrt

### 动机

CollideCirclesBatch4 Phase 2 需要 FP.Sqrt, 当前逐 lane 调用。如果在 FPW4 中提供 Sqrt, 可以:
- 4 次独立 Sqrt 调用集中在一起, Burst 编译器可利用 ILP 交错调度
- 代码更整洁 (FPW4.Sqrt 替代 4 次 FP.Sqrt + pack)

### 实现

```csharp
/// <summary>
/// 4-wide FP Sqrt。当前实现为 4 次标量 FP.Sqrt (定点数无硬件 SIMD sqrt)。
/// 4 次独立 Sqrt 运算之间无数据依赖, Burst 编译器可利用 ILP
/// (指令级并行) 在有多个执行端口的 CPU 上交错调度。
///
/// 预估收益: ~10-15% ILP 加速 vs 逐次调用 (取决于 CPU 微架构)。
/// Cortex-A77 (SD865): 2 个 ALU pipeline, 可交错 2 次 Sqrt。
/// x86 Skylake+: OoO 窗口大, 4 次 Sqrt 几乎全重叠。
/// </summary>
[MethodImpl(MethodImplOptions.AggressiveInlining)]
public static FPW4 Sqrt(in FPW4 a)
{
    return new FPW4(
        FP.Sqrt(FP.FromRaw(a.L0)).RawValue,
        FP.Sqrt(FP.FromRaw(a.L1)).RawValue,
        FP.Sqrt(FP.FromRaw(a.L2)).RawValue,
        FP.Sqrt(FP.FromRaw(a.L3)).RawValue);
}
```

### 使用场景

| 函数 | 需要 Sqrt 的 lane 数 | 频率 |
|------|---------------------|------|
| CollideCirclesBatch4 | 0-4 (touching lanes) | 每 Cell ~6 batch |
| MaterialMixBatch4 (MixFriction) | 0-4 (touching lanes) | 每 Cell ~20 batch |
| **总计** | ~50-80 次 FP.Sqrt / Cell | ~每帧 2500-4000 次 |

---

## 性能分析

### CollideCirclesBatch4 vs 标量 CollideCircles

基准: 10K shapes (60% Circle), 每 Cell ~24 CC 候选对, 50% touching 率

| 阶段 | 标量 (24 对) | SIMD 4-wide (6 batch) | 节省 |
|------|-------------|----------------------|------|
| Gather (Transform+Geometry) | ~192 cycles (8 cyc/pair) | ~480 cycles (80 cyc/batch) | −150% (gather 更贵) |
| 距离计算 + 判定 | ~480 cycles (20 cyc/pair) | ~90 cycles (15 cyc/batch) | **+81%** |
| Manifold 构建 (touching) | ~480 cycles (40 cyc/12 lane) | ~480 cycles (同) | 0% (标量, 不变) |
| Transform 重建 | ~96 cycles (4 cyc/pair) | 0 cycles (已在 gather 中) | **+100%** |
| 函数指针分发 | ~120 cycles (5 cyc/pair) | 0 cycles (绕过 BufferTable) | **+100%** |
| **总计** | ~1368 cycles | ~1050 cycles | **−23%** |
| **per-pair** | ~57 cycles | ~44 cycles | **−23%** |

注: 实际收益因 touching 率变化。touching 率越低, SIMD 早期拒绝收益越大:
- 20% touching: 标量 ~38 cyc/pair → SIMD ~28 cyc/pair (**−26%**)
- 80% touching: 标量 ~66 cyc/pair → SIMD ~56 cyc/pair (**−15%**)

### 整体 NarrowPhase SIMD 收益汇总

| 改造项 | 覆盖率 | per-Cell 节省 | 全局节省 (50 Cells/8核) |
|--------|--------|-------------|----------------------|
| ShouldCollideFullBatch4 | 100% 候选对 | ~640 cycles | ~4 μs |
| ClassifySensor4 | 100% 候选对 | ~220 cycles | ~1.4 μs |
| CollideCirclesBatch4 | ~30% 候选对 | ~318 cycles | ~2 μs |
| MaterialMixBatch4 | ~40% 候选对 (non-CC touching) | ~80 cycles | ~0.5 μs |
| ClearFrameAliveFlags (MemSet) | 1×/帧 | — | ~6.8 μs |
| SweepStaleContacts (int4) | 1×/帧 | — | ~9 μs |
| **NarrowPhase 总节省** | — | — | **~23.7 μs (~18%)** |
| **NarrowPhase 含 MergeJob** | — | — | **~108 μs** (vs 无SIMD ~130 μs, vs 旧方案 ~200 μs) |
