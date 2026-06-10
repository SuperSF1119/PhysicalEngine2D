# GeometryFunc (几何辅助函数)

> 所属模块: [M02 PolygonCollision](../Module_02_PolygonCollision.md)  
> 目标文件 (3 文件拆分):  
>   - `Geometry/AABBComputation.cs` — 各形状 AABB 计算 (BroadPhase 热路径)  
>   - `Geometry/ConvexHull.cs` — 凸包构建 + 验证 + Polygon 工厂  
>   - `Geometry/MassComputation.cs` — 形状质量/惯性计算  
>   - 点包含测试、射线/形状投射保留在 `Collision/GeometryFunc.cs` (WorldQuery 辅助)  
> 历史代码参考: `FixedBox2DV3/Collision/Geometry/Geometry.cs`（仅作行为对照，不作为实现复用来源）  
> 特性: `[BurstCompile]` 静态类

## 职责

几何计算辅助函数集。覆盖 AABB 计算、凸包构建、质量数据、点包含测试、射线/形状投射。

**文件拆分策略**: 按调用频率和职责拆分为 3+1 个文件:
- `AABBComputation.cs` — 每帧高频调用 (BroadPhase Pre-A per-shape), 独立以便 Burst 编译单元优化
- `ConvexHull.cs` — 仅创建时调用, 含递归辅助函数
- `MassComputation.cs` — 仅创建时 / Shape 增删时调用
- `GeometryFunc.cs` — WorldQuery 辅助 (点包含/射线/形状投射), 用户 API 调用频率低

## 所属关系

- **调用者**: BroadPhaseSystem (AABBComputation), PhysicsWorld.CreateShape (ConvexHull + MassComputation), WorldQuery (GeometryFunc: RayCast/ShapeCast/PointTest)
- **依赖**: ShapeTypes (形状几何结构), DistanceFunc (ShapeCast 内部使用 GJK)

---

## 函数分类

### AABB 计算 → `Geometry/AABBComputation.cs` (BroadPhase 核心, 每帧调用)

| 函数 | 输入 | 说明 |
|------|------|------|
| `ComputeCircleAABB(in Circle, in Transform)` | Circle + 世界变换 | → AABB |
| `ComputeCapsuleAABB(in Capsule, in Transform)` | Capsule + 世界变换 | → AABB |
| `ComputePolygonAABB(in Polygon, in Transform)` | Polygon + 世界变换 | → AABB |
| `ComputeSegmentAABB(in Segment, in Transform)` | Segment + 世界变换 | → AABB |

**性能**: AABB 计算在 FusedCountComputeJob 中批量执行, 按 ShapeType switch 分发。每次 ~20-50 cycles。

### 凸包构建 → `Geometry/ConvexHull.cs` (创建时一次性)

| 函数 | 说明 |
|------|------|
| `ComputeHull(FVector2* points, int count)` | 从点集计算凸包 (Graham scan 变体) |
| `ValidateHull(in Hull)` | 验证凸包有效性 (凸性 + 面积) |
| `RecurseHull(...)` | 递归凸包辅助 |

### 质量数据计算 → `Geometry/MassComputation.cs` (创建时一次性)

| 函数 | 说明 |
|------|------|
| `ComputeCircleMass(in Circle, FP density)` | → MassData (mass, center, inertia) |
| `ComputeCapsuleMass(in Capsule, FP density)` | → MassData |
| `ComputePolygonMass(in Polygon, FP density)` | → MassData (Green's theorem 面积积分) |

### Polygon 构建辅助 → `Geometry/ConvexHull.cs` (与凸包同文件)

| 函数 | 说明 |
|------|------|
| `MakePolygon(in Hull, FP radius)` | Hull → Polygon (计算法线 + 质心) |
| `MakeSquare(FP halfSize)` | → 正方形 Polygon |
| `MakeBox(FP halfWidth, FP halfHeight)` | → 矩形 Polygon |
| `MakeRoundedBox(FP hW, FP hH, FP radius)` | → 圆角矩形 |
| `MakeOffsetBox(FP hW, FP hH, FVector2 center, FP angle)` | → 偏移旋转矩形 |
| `TransformPolygon(in Transform, in Polygon)` | → 世界空间 Polygon |

### 点包含测试 → `Collision/GeometryFunc.cs` (WorldQuery)

| 函数 | 说明 |
|------|------|
| `PointInCircle(FVector2 point, in Circle, in Transform)` | → bool |
| `PointInCapsule(FVector2 point, in Capsule, in Transform)` | → bool |
| `PointInPolygon(FVector2 point, in Polygon, in Transform)` | → bool (uses ShapeDistance) |

### 射线投射 → `Collision/GeometryFunc.cs` (WorldQuery)

| 函数 | 说明 |
|------|------|
| `RayCastCircle(in RayCastInput, in Circle)` | → CastOutput |
| `RayCastCapsule(in RayCastInput, in Capsule)` | → CastOutput |
| `RayCastSegment(in RayCastInput, in Segment, bool oneSided)` | → CastOutput |
| `RayCastPolygon(in RayCastInput, in Polygon)` | → CastOutput |

### 形状投射 → `Collision/GeometryFunc.cs` (WorldQuery, 封装 DistanceFunc.ShapeCast)

| 函数 | 说明 |
|------|------|
| `ShapeCastCircle(in ShapeCastInput, in Circle, in Transform)` | → CastOutput |
| `ShapeCastCapsule(in ShapeCastInput, in Capsule, in Transform)` | → CastOutput |
| `ShapeCastSegment(in ShapeCastInput, in Segment, in Transform)` | → CastOutput |
| `ShapeCastPolygon(in ShapeCastInput, in Polygon, in Transform)` | → CastOutput |

---

## 实现策略

全部几何辅助函数按 M02 文件拆分和 ECS/Burst 约束重新实现，FixedBox2DV3/Geometry.cs 仅用于行为目标、边界条件和验收样例对照。实现约束:
- 不直接移植旧函数体，不保留旧 Geometry 类或旧接口适配层
- 按职责拆分为 `AABBComputation.cs` / `ConvexHull.cs` / `MassComputation.cs` / `GeometryFunc.cs`
- 使用 M02 ShapeTypes/IO 类型，保持 `[BurstCompile]` + `[AggressiveInlining]`
- Hull、RayCast、ShapeCast 等路径不得引入托管分配；临时数据使用固定容量结构或栈上缓冲区
- 当旧实现与 M02 的 BroadPhase/WorldQuery 数据流或定点数约束冲突时，以当前计划为准
