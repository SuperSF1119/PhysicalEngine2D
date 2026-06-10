# ManifoldFunc (碰撞对函数)

> 所属模块: [M02 PolygonCollision](../Module_02_PolygonCollision.md)  
> 目标文件: `Collision/ManifoldFunc.cs`  
> 历史代码参考: `FixedBox2DV3/Collision/ManifoldFunc.cs`（仅作行为对照，不作为实现复用来源）  
> 特性: `[BurstCompile]` 静态类, 全方法 `[AggressiveInlining]`  
> SIMD 批量版: [ManifoldBatch.md](ManifoldBatch.md) (Circle-Circle 4-wide 专用路径, 其余 11 种函数保持标量)

## 职责

12 个碰撞对函数 + SAT/clipping 辅助函数。每个函数接收两个形状的几何数据和世界变换, 输出 Manifold (碰撞流形: 法线 + 接触点 + 穿透深度)。

## 所属关系

- **逻辑**: 无状态函数集, 不属于任何数据结构
- **调用者**: CollideDispatch 通过函数指针表调用
- **读取**: UnionShape 几何数据 (M02 ShapeTypes)
- **输出**: Manifold 写入 ContactStore (Infrastructure)
- **依赖**: DistanceFunc.ShapeDistance (GJK, 用于 ChainSegment 碰撞)

---

## 12 个碰撞对函数

### 基础碰撞

| # | 函数 | 碰撞对 | 算法 | 行数 |
|---|------|--------|------|------|
| 1 | `CollideCircles` | Circle-Circle | 距离检测 + 法线 | ~34 |
| 2 | `CollideCapsuleAndCircle` | Capsule-Circle | 线段最近点 + 圆 | ~62 |
| 3 | `CollidePolygonAndCircle` | Polygon-Circle | SAT 边分离 + 顶点 Voronoi | ~117 |

### 委托碰撞 (通过转换为 Polygon 复用 CollidePolygons)

| # | 函数 | 碰撞对 | 策略 | 行数 |
|---|------|--------|------|------|
| 4 | `CollideCapsules` | Capsule-Capsule | MakeCapsule → 2-vertex Polygon → CollidePolygons | ~6 |
| 5 | `CollideSegmentAndCapsule` | Segment-Capsule | Segment=零半径Capsule → CollideCapsules | ~6 |
| 6 | `CollidePolygonAndCapsule` | Polygon-Capsule | MakeCapsule → CollidePolygons | ~5 |
| 7 | `CollideSegmentAndCircle` | Segment-Circle | =CollideCapsuleAndCircle(radius=0) | ~5 |
| 8 | `CollideSegmentAndPolygon` | Segment-Polygon | =CollidePolygonAndCapsule(radius=0) | ~5 |

### SAT + Clipping 核心

| # | 函数 | 碰撞对 | 算法 | 行数 |
|---|------|--------|------|------|
| 9 | `CollidePolygons` | Polygon-Polygon | FindMaxSeparation (SAT) → ClipPolygons (Sutherland-Hodgman) | ~236 |

### ChainSegment 碰撞 (Ghost + GJK)

| # | 函数 | 碰撞对 | 算法 | 行数 |
|---|------|--------|------|------|
| 10 | `CollideChainSegmentAndCircle` | ChainSeg-Circle | Ghost Voronoi 分类 + 圆距离 | ~89 |
| 11 | `CollideChainSegmentAndCapsule` | ChainSeg-Capsule | GJK (ShapeDistance) + ClipSegments | ~10 |
| 12 | `CollideChainSegmentAndPolygon` | ChainSeg-Polygon | GJK 特征选择 + ClassifyNormal + SAT/Clip | ~404 |

---

## 辅助函数 (private)

| 函数 | 职责 | 行数 |
|------|------|------|
| `MakeCapsule` | 从 Capsule/Segment 构建 2-vertex Polygon | ~20 |
| `FindMaxSeparation` | SAT: 遍历 polyA 的边, 找最大分离距离 (分离轴) | ~37 |
| `ClipPolygons` | Sutherland-Hodgman: 裁剪入射多边形到参考边 | ~136 |
| `ClipSegments` | 线段对裁剪 (用于 ChainSegment-Capsule) | ~79 |
| `ClassifyNormal` | Gauss-map 法线分类 (ChainSegment Ghost 消除) | ~38 |

---

## 实现策略

全部 12 个碰撞函数和辅助函数按 M02 的 ShapeTypes、ManifoldTypes、CollideDispatch 和 NarrowPhase 数据流重新实现。FixedBox2DV3 仅用于行为对照:
- 不直接移植旧函数体，不以字段一致为由复用旧接口适配层
- 函数签名服务于 M02 的 UnionShape/byte* BufferTable 热路径和 Burst 函数指针分发
- 内部逻辑需满足 Burst 友好、无托管分配、固定容量输出和确定性定点数约束
- `ref DistanceCache cache` 只在需要 GJK warm-start 的碰撞对中读写，其余碰撞对保持无状态
- 当旧实现与 M02 的 manifold 输出、缓存继承或 Ghost/Voronoi 约束冲突时，以 M02 文档和测试验收为准

---

## 性能特征

| 碰撞对 | 典型耗时 | 热度 | 说明 |
|--------|---------|------|------|
| Circle-Circle | ~50 cycles | 高 | 最轻, 仅距离+法线 |
| Capsule-Circle | ~100 cycles | 中 | 线段投影 |
| Polygon-Circle | ~200 cycles | 高 | SAT 边搜索 |
| Polygon-Polygon | ~500-2000 cycles | 最高 | SAT + clip, 随顶点数增长 |
| ChainSeg-Polygon | ~1000-3000 cycles | 中 | GJK + SAT/clip + Ghost |
