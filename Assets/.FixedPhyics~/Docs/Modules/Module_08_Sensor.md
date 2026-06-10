# Module 08: Sensor 形状 (Sensor Shapes)

> 依赖模块: M01 (Filter), M02 (Overlap 检测 + CellSensorOutput + MergeSensorJob), M04 (SensorEvents), M06 (Island/Sleep)  
> 被依赖: 无  
> 复用源码: Box2D v3 `sensor.c` (双缓冲 overlap + 排序 merge 事件), `FixedBox2DV3/Dynamics/World.cs`  
> 贡献 Infrastructure: [SensorStore](Infrastructure/SensorStore.md) (双缓冲重叠存储), ShapeBP.Flags 中的 IsSensor/EnableSensorEvents/PreciseSensor 位

---

## 1. 模块职责

Sensor 是一种特殊 shape: 检测重叠但不产生碰撞响应 (无冲量)。

- **Sensor 标志管理**: ShapeBP.Flags 中的 `IsSensor` 位 + `EnableSensorEvents` 位 + `PreciseSensor` 位
- **重叠检测**: NarrowPhase 中 Sensor 对默认使用 AABB 重叠; 设置 `PreciseSensor` 时使用 GJK 精确检测
- **重叠存储**: [SensorStore](Infrastructure/SensorStore.md) 双缓冲 Overlap 数组, 排序 merge 检测 Begin/End 事件
- **Sensor 事件**: SensorBeginTouchEvent / SensorEndTouchEvent (通过 SensorStore 排序 merge 产生)
- **Solver 豁免**: Sensor 接触不进入 Solver、Island、CCD, 不产生冲量

---

## 2. 性能设计原则

- **无 Manifold 计算**: Sensor 对仅做 AABB 重叠或简化的 shape overlap, 跳过 SAT/GJK
- **不进入 Solver**: Sensor 接触不分配到 ConstraintGraph, 不占用求解资源
- **不参与 CCD**: Sensor 无碰撞响应, 无需连续检测
- **不参与 Island**: Sensor 接触不连接 body 到 island (不影响 sleep)
- **事件复用**: 利用 M04 EventBuffers 中已有的 SensorBegin/EndEvents
- **双缓冲排序 Merge**: 对标 Box2D v3, 每个 Sensor 双缓冲 overlap 列表, 排序后 merge 比较确保确定性事件顺序

---

## 3. 类设计文档

- [SensorFlags](M08/SensorFlags.md) — IsSensor 标志 + EnableSensorEvents + 行为规则
- [SensorOverlap](M08/SensorOverlap.md) — Sensor 重叠检测逻辑
- [SensorContactLifecycle](M08/SensorContactLifecycle.md) — Sensor 接触的创建/更新/销毁

---

## 4. 类之间的关系

### 4.1 所属关系

```
Body Entity, ShapeBP.Flags (Companion Chunk)
    └── IsSensor bit          — per shape slot (M08 贡献)
    └── EnableSensorEvents bit — per shape slot (M08 贡献, 控制是否产生事件)
    └── PreciseSensor bit      — per shape slot (M08 贡献, AABB 或 GJK 精确)

ShapeBP (Companion Chunk)
    └── SensorStoreIndex      — per Sensor shape, 指向 SensorStore 槽位 (-1 = 非 Sensor)

SensorStore (Infrastructure, SideStoreBlock FreeList)
    └── ShapeIndex            — 该 Sensor 的 ShapeId
    └── BodyEntityIndex       — 该 Sensor 所属 Body
    └── ShapeGeneration       — 悬空引用检测
    └── Overlaps1             — 上一帧重叠列表 (已排序)
    └── Overlaps2             — 当前帧重叠列表 (已排序)
    └── HasChanges            — 本帧是否有变更 (事件优化)

ContactStore (Infrastructure)
    └── Sensor 对不进入 ContactStore (NarrowPhase 路径分离, 见 SensorFlags.md §3-4)

EventBuffers (M04)
    └── SensorBeginEvents  — NativeList<SensorBeginTouchEvent>
    └── SensorEndEvents    — NativeList<SensorEndTouchEvent>
```

### 4.2 Sensor 在管线中的路径

```
#01 BroadPhaseSystem:
    Sensor shape 正常参与 AABB 碰撞对生成
    (不因 IsSensor 跳过)

#02 NarrowPhaseSystem:
    NarrowPhasePerCellJob (per-Cell IJobParallelFor):
      检测到碰撞对含 Sensor:
        → 不计算 Manifold
        → 执行简化重叠测试 (AABB 或 GJK distance)
        → 写入 CellSensorOutput (per-Cell 独占)

    MergeSensorJob (IJob, 单线程, 与 MergeContactsJob 并行):
      → swap(Overlaps1, Overlaps2) for all sensors
      → 合并全部 CellSensorOutput → SensorStore.Overlaps2
      → 排序 + 去重
      → 比较 Overlaps1 vs Overlaps2, 设置 HasChanges

#04-#09 Gather / ConstraintPrepare / Solver 子步 / Restitution / StoreImpulses / FinalizePositions:
    Sensor 接触不进入 ConstraintGraph
    → 不分配颜色, 不 Prepare, 不 Solve

#10 CCDSystem:
    Sensor 跳过 CCD

#13 EventCollectorJob (M04):
    遍历 SensorStore 中 HasChanges == true 的 Sensor:
      → 排序 merge 比较 Overlaps1 vs Overlaps2
      → Overlaps1 有 & Overlaps2 无 → SensorEndTouchEvent
      → Overlaps2 有 & Overlaps1 无 → SensorBeginTouchEvent
```

---

## 5. 使用说明

### 5.1 创建 Sensor Shape

```csharp
var shapeDef = ShapeDef.Default();
shapeDef.IsSensor = true;
shapeDef.EnableSensorEvents = true;  // 产生 begin/end 事件
shapeDef.PreciseSensor = false;      // false=AABB 重叠 (默认, 快), true=GJK 精确重叠
shapeDef.Filter = FixedFilter.Default();

// Sensor 可以是任何形状类型
ShapeHandle sensor = world.AddShape(bodyHandle, shapeDef);
```

### 5.2 消费 Sensor 事件

```csharp
var sensorEvents = world.GetSensorEvents();
for (int i = 0; i < sensorEvents.BeginCount; i++)
{
    var e = sensorEvents.BeginEvents[i];
    // e.SensorShapeId = Sensor 方
    // e.VisitorShapeId = 进入 Sensor 的非 Sensor 方
}
```

### 5.3 用例

- 触发器区域 (进入/离开)
- 检测区域 (视野锥、搜索范围)
- 拾取区域 (道具掉落范围)

---

## 6. 注意事项

### 6.1 两个 Sensor 之间直接跳过检测

若碰撞对的双方都是 Sensor, **不执行重叠检测也不产生任何事件** (Box2D v3 规则)。NarrowPhase 入口检查 `IsSensor(A) && IsSensor(B)` 时直接 skip, 不创建 Contact。

### 6.2 Sensor 不影响 Island

Sensor 接触不作为 island 连通性的边。因此 Sensor 不会导致 body 合并到同一 island, 也不影响 sleep。

### 6.3 Sensor Shape 的碰撞过滤

Sensor 正常参与 M01 碰撞过滤 (Category/Mask/Group)。仅过滤通过的对才执行重叠检测。

### 6.4 重叠检测精度

两种策略:
- **AABB 重叠** (简单, 快速): 仅检查 AABB 是否重叠。低精度, 可能产生假阳性。
- **精确 Shape Overlap** (GJK distance <= 0): 精确检测, 但开销更大。

**推荐**: 默认使用 AABB 重叠 (够用于大多数触发器场景)。提供可选的精确模式。

### 6.5 Kinematic body + Sensor

Kinematic body 可以携带 Sensor shape。常用于: 移动的检测区域 (如 NPC 视野)。

---

## 7. 管线集成点

```
#02 NarrowPhasePerCellJob:
    if (isSensorA || isSensorB):
        if (isSensorA && isSensorB): skip  // Sensor-Sensor 不检测
        bool overlapping = SensorOverlap.Test(...)  // AABB 或 GJK
        if (overlapping):
            CellSensorOutput.Add(SensorCandidate{sensorShapeIdx, visitorShapeIdx, ...})
    else:
        normal Manifold path → CellContactOutput

#02 MergeSensorJob (IJob, 与 MergeContactsJob 并行):
    1. for each sensor: swap(Overlaps1, Overlaps2); Overlaps2.Clear()
    2. for each cell: merge CellSensorOutput → SensorStore.Overlaps2
    3. for each sensor: Sort(Overlaps2); RemoveDuplicates; HasChanges = (O1 != O2)

#13 EventCollectorJob (M04):
    for each sensor where HasChanges:
        DetectSensorEvents(Overlaps1, Overlaps2) → Begin/End events
```

详见: [SensorStore](Infrastructure/SensorStore.md), [NarrowPhaseJob](M02/NarrowPhaseJob.md)

---

## 8. 性能分析

| 指标 | 值 |
|------|-----|
| AABB 重叠 | ~5 cycles/pair (4 比较) |
| Shape Overlap (GJK) | ~100-200 cycles/pair |
| Sensor 对总数 | 通常 << Contact 对 (~10-50) |
| 事件开销 | O(sensor events), ~10 cycles/event (已在 M04 分析) |
| 总计 | <0.01ms (可忽略) |

---

## 9. 目标文件清单

### M08 自有文件

| 文件 | 内容 |
|------|------|
| `Collision/SensorOverlap.cs` | Sensor 重叠检测 (AABB / GJK distance) |
| `Stores/SensorStore.cs` | SensorStore (双缓冲 overlap 存储 + 事件检测) |

### M08 向 Infrastructure 贡献的字段

| Infrastructure 文件 | M08 贡献 |
|---------------------|---------|
| `Components/ShapeCompanionComponents.cs` | ShapeBP.Flags 中的 IsSensor (bit 0), EnableSensorEvents (bit 1), PreciseSensor (bit 2) |
| `Components/ShapeCompanionComponents.cs` | ShapeBP.SensorStoreIndex (int, Sensor 指向 SensorStore 的索引, -1 = 非 Sensor) |
| `Stores/ContactStore.cs` | Sensor 对不进入 ContactStore (NarrowPhase 路径分离, 无 Sensor 相关 flag) |

### M08 修改的其他模块文件

| 文件 | 修改内容 |
|------|---------|
| `BroadPhase/BroadPhaseJobs.cs` (M02) | NarrowPhasePerCellJob 中 Sensor 分支 → CellSensorOutput |
| `BroadPhase/TransientNarrowPhaseBuffer.cs` (M02) | CellSensorOutput + SensorCandidate 结构体 |
| `Systems/NarrowPhaseSystem.cs` | MergeSensorJob 调度 (与 MergeContactsJob 并行) |
| `Events/EventBuffers.cs` (M04) | EventCollectorJob Sensor 事件检测 (读 SensorStore) |

---

## 10. 设计决策

### 10.1 独立 SensorSystem 步骤消除 (保留 SensorStore)

**决策**: 原管线 #12 SensorSystem 独立步骤被消除。Sensor 重叠检测融入 #02 NarrowPhase, 重叠数据合并到 SensorStore (MergeSensorJob), 事件在 #13 EventCollector 中通过 SensorStore 双缓冲 merge 产生。管线从 15 步缩减为 14 步。

**注意**: 虽然独立步骤被消除, 但 **SensorStore 作为独立 Infrastructure 存储保留**, 用于:
- 双缓冲 overlap 列表 (精确 Begin/End 事件检测)
- 查询 API (获取某 Sensor 当前所有重叠 shape)
- 确定性事件排序 (排序 merge 比较)

### 10.2 与 Box2D v3 的差异

Box2D v3 (sensor.c) 实际上**有**独立的 `b2OverlapSensors()` 步骤, 在 Solver **之后**执行, 每个 Sensor 独立查询 BroadPhase 树 + GJK 距离检测。

我们选择不做 post-solver 重查, 原因:
1. **性能优先**: 消除第二次 BroadPhase 树查询, 复用 NarrowPhase 碰撞对
2. **延迟可接受**: Solver 修正后位置差异通常为亚像素级, 对触发器场景 1 帧延迟不可感知
3. **Sensor 不参与 Solver/Island/CCD**: 在 NarrowPhase 和 EventCollector 之间无需额外处理

### 10.3 保留 SensorStore 的理由 (vs 纯 ContactStore 标记方案)

| 方面 | SensorStore 方案 (采用) | 纯 ContactStore 标记方案 |
|------|----------------------|------------------------|
| 事件确定性 | 排序 merge 保证确定性顺序 | 依赖 Contact 迭代顺序 |
| 查询 API | `GetCurrentOverlaps(sensorIdx)` O(1) | 遍历全部 Contact 筛选 O(n) |
| 双缓冲 Begin/End | 精确, 处理 shape 销毁重建 | 仅靠 flag, 不检测 generation 变化 |
| 代码一致性 | 对标 Box2D v3 b2Sensor 结构 | 自定义方案, 偏离参考实现 |
| 额外开销 | ~10μs/帧 (MergeSensor + 排序) | ~0 |
