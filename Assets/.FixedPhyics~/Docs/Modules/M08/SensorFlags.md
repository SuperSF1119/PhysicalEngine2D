# SensorFlags (Sensor 标志)

> 所属模块: [M08 Sensor](../Module_08_Sensor.md)  
> 目标文件: `Components/ShapeCompanionComponents.cs` (ShapeBP 贡献字段), `Stores/ContactStore.cs` (SimFlags 贡献位)  
> 特性: Bit-packed flags, 零开销查询

## 职责

定义 Sensor 相关的标志位及其行为规则。标志位分为 Shape 级别 (ShapeBP.Flags) 和 Contact 级别 (ContactSimFlags)。

---

## 1. ShapeBP.Flags 中的 Sensor 位 (Companion Chunk)

```csharp
/// <summary>
/// ShapeBP.Flags byte 位定义 (Companion Chunk, per shape slot)。
/// M01/M08 共同贡献。全部 Sensor 相关位由 M08 定义。
/// </summary>
[Flags]
public enum ShapeFlags : byte
{
    // M08 贡献:
    /// <summary>标记此 shape 为 Sensor (不产生碰撞响应)</summary>
    IsSensor             = 1 << 0,   // bit 0

    /// <summary>启用 Sensor Begin/End 事件 (需配合 IsSensor)</summary>
    EnableSensorEvents   = 1 << 1,   // bit 1

    /// <summary>使用 GJK 精确重叠检测 (默认 AABB)</summary>
    PreciseSensor        = 1 << 2,   // bit 2

    // M04 贡献 (对齐 Box2D v3 per-shape 事件标志):
    /// <summary>
    /// 启用 ContactBegin/End 事件。默认 true。
    /// 至少一方 shape 设置此标志时, 该碰撞对才产出 ContactBeginTouchEvent/ContactEndTouchEvent。
    /// 对齐 Box2D v3 b2ShapeDef.enableContactEvents。
    /// </summary>
    EnableContactEvents  = 1 << 3,   // bit 3

    /// <summary>
    /// 启用 ContactHit 事件 (碰撞冲量超阈值)。默认 false。
    /// 至少一方 shape 设置此标志时, 碰撞法向冲量超过 HitEventThreshold 才产出 ContactHitEvent。
    /// 对齐 Box2D v3 b2ShapeDef.enableHitEvents。
    /// </summary>
    EnableHitEvents      = 1 << 4,   // bit 4

    /// <summary>
    /// 启用 PreSolve 回调。默认 false。
    /// 至少一方 shape 设置此标志时, 该碰撞对在每子步求解前触发 PreSolve 回调。
    /// 对齐 Box2D v3 b2ShapeDef.enablePreSolveEvents。
    /// 详见 PreSolveCallback.md。
    /// </summary>
    EnablePreSolveEvents = 1 << 5,   // bit 5

    // bit 6-7: 保留
}
```

**访问**: `ShapeBP.Flags` 作为 Companion Chunk SoA 字段, NarrowPhasePerCellJob 通过 CompanionSlots 读取。

### ShapeBP.SensorStoreIndex

```csharp
/// <summary>
/// Sensor shape 在 SensorStore 中的槽位索引。
/// 非 Sensor shape 此字段为 -1。
/// Sensor shape 创建时由 SensorStore.AllocateSensor() 设置。
/// 存储在 ShapeBP 结构体内 (Companion Chunk SoA)。
/// </summary>
public int SensorStoreIndex;  // 4B, -1 = 非 Sensor
```

---

## 2. 行为规则矩阵

| Shape A | Shape B | 结果 |
|---------|---------|------|
| Sensor | Normal | Sensor 重叠检测 + 写入 CellSensorOutput → SensorStore |
| Normal | Sensor | Sensor 重叠检测 + 写入 CellSensorOutput → SensorStore |
| Sensor | Sensor | **无操作** (不产生事件, 不检测) |
| Normal | Normal | 正常碰撞 (M02/M03) → CellContactOutput → ContactStore |

---

## 3. Sensor 不进入 ContactStore

Sensor 碰撞对完全绕过 ContactStore, 走独立的 SensorStore 双缓冲路径:

- NarrowPhasePerCellJob 检测到任一方为 Sensor 后, 写入 **CellSensorOutput** (而非 CellContactOutput), 然后 `continue` 跳出。
- Sensor 对**不创建 Contact**, 不写入 ContactStore, 不分配 SimFlags/ContactFlags。
- 因此 **ContactStore 中不存在 Sensor 对**, ConstraintGraph/ConstraintPrepare/Solver 无需检查 IsSensorContact。
- Sensor 事件由 **SensorStore 双缓冲 merge** 产生 (MergeSensorJob → HasChanges → EventCollectorJob 遍历 SensorStore)。

> **历史说明**: 早期设计曾在 `ContactSimFlags : uint` 枚举中定义 `IsSensorContact (bit 8)` 和 `EnableSensorEvents (bit 9)`,
> 并在 ConstraintGraph.AssignContactColor 和 ConstraintPrepareJob 中检查 IsSensorContact 跳过 Sensor 对。
> 该方案已被 SensorStore 双缓冲方案取代 — Sensor 对根本不进入 ContactStore, 无需在 Solver 阶段跳过。

---

## 4. NarrowPhase 中的分支

```csharp
/// <summary>
/// NarrowPhasePerCellJob 中的 Sensor 分支。
/// 检测到任一方为 Sensor 时, 走 CellSensorOutput 路径而非 CellContactOutput。
/// </summary>
bool isSensorA = (shapeBP_A.Flags & ShapeFlags.IsSensor) != 0;
bool isSensorB = (shapeBP_B.Flags & ShapeFlags.IsSensor) != 0;

if (isSensorA && isSensorB)
{
    continue;  // Sensor-Sensor: 跳过
}

if (isSensorA || isSensorB)
{
    bool usePrecise = (shapeBP_A.Flags & ShapeFlags.PreciseSensor) != 0
                   || (shapeBP_B.Flags & ShapeFlags.PreciseSensor) != 0;

    bool overlapping = SensorOverlap.Test(
        typeA, typeB, shapeA, shapeB, xfA, xfB,
        aabbA, aabbB, usePrecise);

    if (overlapping)
    {
        int sensorIdx = isSensorA
            ? shapeBP_A.SensorStoreIndex
            : shapeBP_B.SensorStoreIndex;
        int visitorShapeIdx = isSensorA ? shapeIndexB : shapeIndexA;

        cellSensorOutput.Add(new SensorCandidate
        {
            SensorShapeIndex = isSensorA ? shapeIndexA : shapeIndexB,
            VisitorShapeIndex = visitorShapeIdx,
            VisitorGeneration = isSensorA ? shapeBP_B.Generation : shapeBP_A.Generation,
        });
    }
    continue;  // Sensor 对不进入 CellContactOutput
}

// 正常碰撞路径...
```

---

## 5. 不进入 Solver 的保证

Sensor 对**不存在于 ContactStore 中** (NarrowPhase §4 的 `continue` 已保证)。因此:

- ConstraintGraph.AssignContactColor 不会遇到 Sensor 对 — 无需额外检查
- ConstraintPrepareJob 不会为 Sensor 构建约束 — ContactStore 中无 Sensor 条目
- Solver 不会为 Sensor 求解冲量 — 约束数组中不含 Sensor

**零开销保证来自 NarrowPhase 入口的路径分离, 而非 Solver 阶段的运行时检查。**
