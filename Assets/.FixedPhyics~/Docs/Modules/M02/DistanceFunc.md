# DistanceFunc (GJK 距离算法)

> 所属模块: [M02 PolygonCollision](../Module_02_PolygonCollision.md)  
> 目标文件: `Collision/DistanceFunc.cs`  
> 历史代码参考: `FixedBox2DV3/Collision/DistanceFunc.cs`（仅作行为对照，不作为实现复用来源）  
> 特性: `[BurstCompile]` 静态类

## 职责

GJK (Gilbert-Johnson-Keerthi) 距离算法核心。提供任意凸形状对之间的:
- 最短距离计算 (ShapeDistance)
- 线性形状投射 (ShapeCast)
- 时间冲击计算 (TimeOfImpact, 供 M07 CCD 使用)

## 所属关系

- **调用者**: ManifoldFunc.CollideChainSegmentAndXxx (GJK 特征选择), M07 CCD/TOI System
- **依赖**: DistanceProxy (形状支撑函数封装), DistanceCache (warm start)
- **输出**: DistanceOutput (距离 + 见证点), CastOutput (投射命中), TOIOutput (冲击时间)

---

## 核心方法

### `ShapeDistance` (GJK 主入口)

```csharp
/// <summary>
/// 计算两个凸形状之间的最短距离。GJK 迭代算法。
/// 使用 DistanceCache 进行 warm start, 通常 1-3 次迭代收敛。
/// </summary>
/// <param name="cache">GJK 单纯形缓存 (跨帧保持, warm start)</param>
/// <param name="input">输入: 两个 DistanceProxy + 两个 Transform</param>
/// <param name="simplexes">可选: 输出单纯形历史 (调试用, 通常 null)</param>
/// <param name="simplexCapacity">单纯形历史容量</param>
/// <returns>距离 + 见证点 A/B + 迭代次数</returns>
public static DistanceOutput ShapeDistance(
    ref DistanceCache cache,
    in DistanceInput input,
    Simplex* simplexes = null,
    int simplexCapacity = 0)
```

**GJK 算法概述**:
1. 从缓存恢复上次的单纯形 (warm start)
2. 循环: 计算搜索方向 → 找支撑点 → 更新单纯形 → 检查收敛
3. 最多 20 次迭代 (实际通常 1-8 次)
4. 输出距离 + 两个见证点 (形状 A/B 上最近的点)

### `ShapeCast` (线性投射)

```csharp
/// <summary>
/// 线性形状投射。计算形状 A 沿 translation 方向移动时首次接触形状 B 的时间参数。
/// 用于 WorldQuery.ShapeCast 和 CCD 子步中的扫掠检测。
/// </summary>
/// <param name="input">投射输入: 两个 DistanceProxy + Transform + 平移向量</param>
/// <returns>命中结果: fraction [0,1], normal, point</returns>
public static CastOutput ShapeCast(in ShapeCastPairInput input)
```

### `TimeOfImpact` (冲击时间, M07 使用)

```csharp
/// <summary>
/// 计算两个扫掠形状的首次冲击时间 (TOI)。
/// 使用 ShapeDistance + 分离函数 + 二分根查找。
/// 核心 CCD 算法, 由 M07 CCDSystem 调用。
/// </summary>
/// <param name="input">TOI 输入: 两个 DistanceProxy + 两个 Sweep</param>
/// <returns>TOI 状态 + 时间参数 t</returns>
public static TOIOutput TimeOfImpact(in TOIInput input)
```

---

## 辅助方法

| 方法 | 职责 |
|------|------|
| `GetSweepTransform` | 从 Sweep 在时间 t 插值出 Transform |
| `SegmentDistance` | 两线段最近点 (Ericson 算法, 非 GJK) |
| `MakeProxy` (3 重载) | 从点/FixedArray8/Span 构建 DistanceProxy |
| `FindSupport` | DistanceProxy 上沿方向的支撑点索引 |
| `SolveSimplex2/3` | 单纯形约简 (2D/3D) |
| `ComputeSimplexSearchDirection` | GJK 搜索方向 |
| `ComputeSimplexClosestPoint` | CSO 单纯形到原点最近点 |
| `ComputeSimplexWitnessPoints` | 从 CSO 恢复世界空间见证点 |
| `MakeSeparationFunction` | 构建 TOI 用分离函数 |
| `EvaluateSeparation` | 在时间 t 评估分离距离 |

---

## IO 类型 (定义在 ManifoldTypes.cs)

| 类型 | 大小 | 用途 |
|------|------|------|
| `DistanceProxy` | ~140B | 形状的 GJK 支撑函数封装 (顶点集 + 半径) |
| `DistanceCache` | ~12B | GJK warm start 缓存 (单纯形顶点索引 + count) |
| `DistanceInput` | ~340B | ShapeDistance 输入 (两个 Proxy + 两个 Transform) |
| `DistanceOutput` | ~40B | ShapeDistance 输出 (距离 + 见证点 + 迭代数) |
| `TOIInput` | ~700B | TimeOfImpact 输入 (两个 Proxy + 两个 Sweep) |
| `TOIOutput` | ~16B | TOI 输出 (state + t) |
| `ShapeCastPairInput` | ~350B | ShapeCast 输入 |
| `CastOutput` | ~32B | ShapeCast 输出 (point + normal + fraction) |

---

## 实现策略

DistanceFunc 必须按当前 M02 计划重新实现，旧 FixedBox2DV3 代码只用于确认 GJK/ShapeCast/TOI 的行为目标、边界条件和验收样例。实现约束:
- 不直接移植旧算法代码，不保留旧接口适配层
- 使用 M02 自有的 DistanceProxy/DistanceCache/IO DTO，并保持 Burst 友好、无托管分配
- 所有临时内存使用固定容量结构、栈上缓冲区或调用方传入缓冲区
- 当旧实现与本计划的数据布局、Burst/SoA/SIMD 约束冲突时，以本计划为准

---

## 性能特征

| 操作 | 典型耗时 | 迭代次数 |
|------|---------|---------|
| ShapeDistance (warm) | ~200 cycles | 1-3 |
| ShapeDistance (cold) | ~800 cycles | 5-8 |
| ShapeCast | ~500-2000 cycles | 取决于路径长度 |
| TimeOfImpact | ~2000-10000 cycles | 多次 ShapeDistance + 根查找 |
| SegmentDistance | ~50 cycles | 非迭代 (解析解) |
