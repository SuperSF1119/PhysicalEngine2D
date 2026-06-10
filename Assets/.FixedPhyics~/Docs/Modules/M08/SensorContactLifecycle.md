# SensorContactLifecycle (Sensor 重叠生命周期)

> 所属模块: [M08 Sensor](../Module_08_Sensor.md)  
> 目标文件: `Systems/NarrowPhaseSystem.cs` (MergeSensorJob), `Events/EventBuffers.cs` (EventCollectorJob Sensor 部分)  
> 关联 Infrastructure: [SensorStore](../Infrastructure/SensorStore.md)

## 职责

Sensor 重叠的创建、更新、销毁流程, 以及与普通 Contact 的区别。基于 SensorStore 双缓冲 overlap 列表实现 Begin/End 事件检测。

---

## 1. 生命周期对比

| 阶段 | 普通 Contact | Sensor Overlap |
|------|-------------|----------------|
| BroadPhase | 产生候选对 | 产生候选对 (相同) |
| NarrowPhase 检测 | 计算 Manifold → CellContactOutput | **AABB/GJK overlap → CellSensorOutput** |
| NarrowPhase 合并 | MergeContactsJob → ContactStore | **MergeSensorJob → SensorStore.Overlaps2** |
| Graph 着色 | 分配颜色 | **跳过** |
| TGS Prepare | 构建约束 | **跳过** |
| TGS Solve | 求解冲量 | **跳过** |
| 事件检测 | ContactStore flags → Begin/End/Hit | **SensorStore Overlaps1 vs Overlaps2 merge** |
| Island | 连接 body | **不连接** |
| CCD | TOI 检测 | **跳过** |

---

## 2. 每帧数据流

### Phase 1: NarrowPhasePerCellJob (per-Cell 并行)

```
BroadPhase 候选对 (shapeA, shapeB)
    ↓
碰撞过滤 M01 (ShouldCollide)
    ↓
检查 IsSensor:
    ├── 双方都是 Sensor → skip (不检测)
    ├── 任一方是 Sensor:
    │     重叠检测 (AABB 或 GJK)
    │     overlapping → 写入 CellSensorOutput
    │     not overlapping → 不写入 (自然消失)
    └── 都不是 Sensor → 正常碰撞路径
```

### Phase 2: MergeSensorJob (单线程, 与 MergeContactsJob 并行)

```
Step 1: 双缓冲交换
    for each sensor in SensorStore:
        swap(Overlaps1, Overlaps2)
        Overlaps2.Clear()

Step 2: 合并 per-Cell 输出
    for each cell:
        for each candidate in CellSensorOutput[cell]:
            sensorIdx = ShapeBP[candidate.SensorShapeIndex].SensorStoreIndex
            SensorStore.Overlaps2[sensorIdx].Add(SensorVisitor {
                ShapeIndex = candidate.VisitorShapeIndex,
                Generation = candidate.VisitorGeneration,
            })

Step 3: 排序 + 去重 + 变更检测
    for each sensor:
        Sort(Overlaps2) by ShapeIndex
        RemoveDuplicates(Overlaps2)
        HasChanges = !SequenceEqual(Overlaps1, Overlaps2)
```

### Phase 3: EventCollectorJob (#13, 帧末)

```
for each sensor where HasChanges == true:
    DetectSensorEvents(Overlaps1, Overlaps2):
        merge-sort 双指针比较 (见 SensorStore.md §事件检测)
        → SensorBeginTouchEvent / SensorEndTouchEvent
```

---

## 3. Sensor Shape 创建

```csharp
/// <summary>
/// 创建 Sensor Shape 时:
/// 1. 创建 Body Entity 的 Shape Slot (正常 shape 创建流程)
/// 2. 设置 ShapeBP.Flags |= IsSensor | EnableSensorEvents
/// 3. 分配 SensorStore 槽位: sensorIdx = SensorStore.AllocateSensor(...)
/// 4. 设置 ShapeBP.SensorStoreIndex = sensorIdx
/// </summary>
ShapeHandle CreateSensorShape(BodyHandle body, ShapeDef def)
{
    // 正常 shape 创建...
    ShapeHandle handle = CreateShape(body, def);

    // Sensor 特有: 分配 SensorStore 槽位
    int sensorIdx = world.SensorStore.AllocateSensor(
        handle.PackedId, body.Entity.Index, handle.Generation);
    SetShapeBP_SensorStoreIndex(handle, sensorIdx);

    return handle;
}
```

---

## 4. Sensor Shape 销毁

```csharp
/// <summary>
/// 销毁 Sensor Shape 时:
/// 1. 补发 SensorEndTouchEvent (对标 Box2D v3 b2DestroySensor)
///    - 遍历 SensorStore.Overlaps2[sensorIdx], 为每个仍重叠的 shape 补发 End 事件
/// 2. 释放 SensorStore 槽位: SensorStore.DestroySensor(sensorIdx)
/// 3. 正常 shape 销毁流程
/// </summary>
void DestroySensorShape(ShapeHandle handle)
{
    int sensorIdx = GetShapeBP_SensorStoreIndex(handle);

    // 补发 End 事件 + 释放
    world.SensorStore.DestroySensor(sensorIdx, ref world.EventBuffers.SensorEndEvents);

    // 正常 shape 销毁...
    DestroyShape(handle);
}
```

### Body 销毁时

Body 销毁时, 其所有 Shape 逐个销毁。如果 Shape 是 Sensor, 会触发上述 DestroySensorShape 流程。

---

## 5. 与 Sleep 的交互

Sensor 重叠 **不连接 body 到 island**。因此:
- Sensor 对中 bodyA 和 bodyB 可能在不同 island
- bodyA 休眠不阻止 bodyB 休眠 (通过 Sensor 连接不传播)

### 休眠 Body 的 Sensor 处理

```
NarrowPhasePerCellJob 中:
    // 通过 Payload 区 SleepMask 判断 body 是否休眠 (word 索引访问)
    bool sleepA = (chunkA.GetSleepMask(aliveMaskBytes)[rowA >> 6] & (1UL << (rowA & 63))) != 0;
    bool sleepB = (chunkB.GetSleepMask(aliveMaskBytes)[rowB >> 6] & (1UL << (rowB & 63))) != 0;

    if (sleepA && sleepB):
        continue  // 两端都 sleep → BroadPhase 不产生候选对 (已在 sleep)

    if (sleepA || sleepB):
        正常检测  // 一端 awake → 仍可能重叠
        (不需要唤醒 sleeping 方, 因为 Sensor 不产生碰撞力)
```

### Sleep 后的 Overlap 衰减

当 Body 进入 sleep 后, BroadPhase 不再为其产生候选对。因此:
- MergeSensorJob 在下一帧 swap 后, Overlaps2 不再包含该 Body 的 shape
- EventCollectorJob 检测到 Overlaps1 有 & Overlaps2 无 → 自动产生 SensorEndTouchEvent
- 无需特殊处理, 双缓冲机制自然处理 sleep 过渡

---

## 6. Filter 变更

当 Shape 的 Filter 发生变更时:
- 下一帧 NarrowPhase 中碰撞过滤可能 reject 之前通过的对
- 被 reject 的对不写入 CellSensorOutput
- MergeSensorJob merge 后 Overlaps2 自然不包含该对
- EventCollectorJob 检测到差异 → SensorEndTouchEvent

无需特殊处理, 与 Sleep 相同, 双缓冲自然衰减。

---

## 7. 性能影响

Sensor 重叠对整体物理开销的影响极小:
- 不进入 Solver (最大的性能消耗者)
- 不参与 Island/Sleep 计算
- NarrowPhase 中仅增加 ~5-200 cycles/pair (取决于 overlap 策略)
- MergeSensorJob: ~5μs (100 Sensor, 排序 + 去重)
- EventCollectorJob Sensor 部分: ~2μs (merge 比较)

典型游戏中 Sensor 对数量远少于 Contact 对 (~10-50 vs ~1000)。

---

## 8. 与旧 ContactStore 标记方案的对比

| 方面 | SensorStore 双缓冲方案 (当前) | 旧 ContactStore 标记方案 |
|------|------------------------------|------------------------|
| 事件检测 | 排序 merge 比较 (Box2D v3 同源) | StartedTouching/StoppedTouching 标记 |
| 确定性 | 排序保证确定性事件顺序 | 依赖 Contact 迭代顺序 |
| 销毁补发 | 直接遍历 Overlaps2 补发 | 需扫描 ContactStore 找 Sensor 对 |
| 查询 API | GetCurrentOverlaps() O(1) | 遍历全部 Contact O(n) |
| Generation 处理 | merge 比较 generation, 检测销毁重建 | 无 generation 比较 |
