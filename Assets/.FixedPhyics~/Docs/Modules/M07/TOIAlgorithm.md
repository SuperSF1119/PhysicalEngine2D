# TOIAlgorithm (Time of Impact 算法)

> 所属模块: [M07 CCD/TOI](../Module_07_CCD_TOI.md)  
> 目标文件: `Collision/TimeOfImpact.cs`  
> 复用: `FixedBox2DV3/Collision/DistanceFunc.cs` TimeOfImpact (~300行)  
> 特性: `[BurstCompile]`, 标量, GJK + 根查找

## 职责

给定两个 shape 的运动轨迹 (Sweep), 计算首次接触的时刻 t ∈ [0, TMax]。

---

## 算法概述

基于 Erin Catto 的 Box2D v3 TOI 算法:

1. **初始 GJK**: 在 t=0 运行 `ShapeDistance` 获取初始分离距离和 simplex cache
2. **分离函数构建**: 根据 GJK simplex 类型 (points / faceA / faceB) 构建 1D 分离函数
3. **外层循环** (最多 20 次): 在当前时间区间 [t1, TMax] 中查找下一个最小分离
4. **根查找** (最多 50 次): 使用 bisection + secant 方法在 [t1, t2] 中求解 separation = target

---

## 伪代码

```
TimeOfImpact(TOIInput):
    target = max(LinearSlop, totalRadius - LinearSlop)
    tolerance = 0.25 * LinearSlop
    
    t1 = 0
    
    // 初始距离检查
    xfA = GetSweepTransform(SweepA, t1)
    xfB = GetSweepTransform(SweepB, t1)
    distance = ShapeDistance(ProxyA, ProxyB, xfA, xfB, cache)
    
    if distance <= 0 → return Overlapped
    if distance < target + tolerance → return Hit(t=0)
    
    // 构建分离函数 (基于 GJK simplex)
    separationFunc = BuildSeparationFunction(cache, ProxyA, ProxyB, SweepA, SweepB)
    
    for iter = 0..19:  // 外层: 轴搜索
        // 在 t2=TMax 处求最小分离
        (t2, indexA, indexB) = FindMinSeparation(separationFunc, t2=TMax)
        
        if separation(t2) >= target + tolerance:
            return Separated  // 整个区间无碰撞
        
        if separation(t2) <= target - tolerance:
            // 碰撞在 [t1, t2] 之间, 开始根查找
            
            for rootIter = 0..49:  // 根查找
                // bisection + secant 求解 f(t) = target
                t_mid = (bisection 或 secant 估计)
                s_mid = EvaluateSeparation(separationFunc, indexA, indexB, t_mid)
                
                if |s_mid - target| < tolerance:
                    t1 = t_mid; break
                
                if s_mid > target:
                    t1 = t_mid   // 缩小左边界
                else:
                    t2 = t_mid   // 缩小右边界
            
            return Hit(t = t1)
        
        // 推进到下一个分离轴
        t1 = t2
    
    return Failed (未收敛)
```

---

## 分离函数类型

根据 GJK simplex 结果选择:

| 类型 | 条件 | 分离计算 |
|------|------|---------|
| **Points** | simplex 有 2 个顶点 | `dot(pointB - pointA, axis)` |
| **FaceA** | simplex 关联 shape A 的边 | `dot(pointB - pointA, normalA)` |
| **FaceB** | simplex 关联 shape B 的边 | `dot(pointA - pointB, normalB)` |

---

## 迭代限制

| 参数 | 值 | 说明 |
|------|-----|------|
| 外层迭代 | 20 | 轴搜索上限 |
| 根查找迭代 | 50 | bisection/secant 上限 |
| 推退循环 | MaxPolygonVertices (8) | 避免同一轴反复回退 |

### 定点数特殊考虑

- `LinearSlop` 为 ~0.005m (Q31.32 精度充足)
- 旋转 Slerp 用 `FRot.Normalize` 防止累积漂移
- 极小分离 (< tolerance) 直接判定为 Hit, 避免精度死循环

---

## 性能分析

| 情况 | 迭代次数 | Cycles |
|------|---------|--------|
| 快速分离 (无碰撞) | 1-2 outer | ~500 |
| 普通碰撞 | 3-5 outer + 5-10 root | ~2000 |
| 复杂碰撞 (多凸角) | 10-20 outer + 20-50 root | ~5000 |
| 退化 (平行面) | 20 outer + 50 root | ~10000 |

每次 GJK 距离查询 ~100-200 cycles, 分离函数评估 ~20 cycles。
