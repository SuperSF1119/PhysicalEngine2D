# SensorOverlap (Sensor 重叠检测)

> 所属模块: [M08 Sensor](../Module_08_Sensor.md)  
> 目标文件: `Collision/SensorOverlap.cs`  
> 特性: `[BurstCompile]` 静态函数  
> 调用位置: NarrowPhasePerCellJob (per-Cell 并行) → 结果写入 CellSensorOutput → MergeSensorJob 合并到 [SensorStore](../Infrastructure/SensorStore.md)

## 职责

为 Sensor 碰撞对提供轻量级重叠检测 (替代完整的 Manifold 计算)。由 NarrowPhasePerCellJob 在 Sensor 分支中调用, 检测结果写入 CellSensorOutput, 由 MergeSensorJob 合并到 SensorStore。

---

## 1. 检测策略

### 策略 A: AABB 重叠 (默认, 最快)

```csharp
/// <summary>
/// 使用 AABB 检测 Sensor 重叠。最快但精度低。
/// 适用: 大多数触发器场景 (矩形区域, 粗略检测)。
/// </summary>
[BurstCompile]
public static bool TestAABBOverlap(
    in AABB aabbA,
    in AABB aabbB)
{
    return aabbA.LowerBound.X <= aabbB.UpperBound.X
        && aabbA.LowerBound.Y <= aabbB.UpperBound.Y
        && aabbB.LowerBound.X <= aabbA.UpperBound.X
        && aabbB.LowerBound.Y <= aabbA.UpperBound.Y;
}
```

~5 cycles, 4 次比较。

### 策略 B: GJK 距离 (可选, 精确)

```csharp
/// <summary>
/// 使用 GJK distance 检测精确重叠。distance <= 0 为重叠。
/// 适用: 需要精确检测的场景 (小型 Sensor, 复杂形状)。
/// 复用 M02 DistanceFunc.ShapeDistance。
/// 对标 Box2D v3 sensor.c b2SensorQueryCallback (行 103-112)。
/// </summary>
[BurstCompile]
public static bool TestShapeOverlap(
    in DistanceProxy proxyA,
    in DistanceProxy proxyB,
    in Transform xfA,
    in Transform xfB)
{
    DistanceInput input = new DistanceInput
    {
        ProxyA = proxyA,
        ProxyB = proxyB,
        TransformA = xfA,
        TransformB = xfB,
        UseRadii = true,
    };
    
    DistanceOutput output = DistanceFunc.ShapeDistance(ref cache, input);
    return output.Distance <= FP.Zero;
}
```

~100-200 cycles, GJK 迭代。

---

## 2. 统一入口

```csharp
/// <summary>
/// Sensor 重叠检测统一入口。
/// 由 NarrowPhasePerCellJob 在 Sensor 分支中调用。
/// 默认: AABB。shape 设置 PreciseSensor 标志时使用 GJK。
/// 返回 true 时调用方将候选对写入 CellSensorOutput。
/// </summary>
[BurstCompile]
public static bool Test(
    ShapeType typeA, ShapeType typeB,
    in UnionShape shapeA, in UnionShape shapeB,
    in Transform xfA, in Transform xfB,
    in AABB aabbA, in AABB aabbB,
    bool usePrecise)
{
    if (!usePrecise)
        return TestAABBOverlap(aabbA, aabbB);
    
    var proxyA = MakeDistanceProxy(typeA, shapeA);
    var proxyB = MakeDistanceProxy(typeB, shapeB);
    return TestShapeOverlap(proxyA, proxyB, xfA, xfB);
}
```

---

## 3. 调用上下文

```
NarrowPhasePerCellJob.Execute(cellIndex):
    ...
    if (isSensorA || isSensorB):
        bool overlapping = SensorOverlap.Test(...)
        if (overlapping):
            cellSensorOutput.Add(SensorCandidate { ... })
    ...

    ↓ (帧内)

MergeSensorJob.Execute():
    for each cell → merge CellSensorOutput → SensorStore.Overlaps2
    Sort + Dedup + HasChanges

    ↓ (帧末)

EventCollectorJob:
    for each sensor where HasChanges:
        DetectSensorEvents(Overlaps1, Overlaps2) → Begin/End events
```

---

## 4. 性能对比

| 策略 | Cycles | 精度 | 适用场景 |
|------|--------|------|---------|
| AABB | ~5 | 低 (矩形包围盒) | 大区域触发器, 粗略检测 |
| GJK | ~100-200 | 精确 | 小型 Sensor, 复杂形状 |

大多数游戏 Sensor 使用较大的区域 (如视野锥包围盒, 拾取范围), AABB 精度足够。

---

## 5. 与 Box2D v3 的对比

| 方面 | Box2D v3 | 本设计 |
|------|----------|--------|
| 检测时机 | Solver 后独立步骤 | NarrowPhase 内 (Solver 前) |
| 检测方式 | 独立 BroadPhase 树查询 + GJK | 复用 BroadPhase 候选对 + AABB/GJK 选择 |
| 默认精度 | GJK (distance < epsilon) | AABB (可选 GJK via PreciseSensor) |
| 结果写入 | 直接写入 b2Sensor.overlaps2 | per-Cell CellSensorOutput → MergeSensorJob → SensorStore |
