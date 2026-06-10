# SensorStore (传感器存储)

> 所属: Infrastructure  
> 目标文件: `Stores/SensorStore.cs`  
> 字段贡献模块: M08 (Sensor 重叠 + 事件), M02 (NarrowPhase MergeSensor 写入)  
> 参考实现: Box2D v3 `sensor.h` / `sensor.c` (b2Sensor + 双缓冲 overlaps + 排序 merge 事件)  
> 状态: **已细化** — SoA 布局 + 双缓冲 + MergeSensorJob 集成 + 事件检测

## 职责

SoA 布局的传感器数据容器。每个 Sensor shape 拥有一个 SensorStore 槽位, 存储该 Sensor 当前帧和上一帧的重叠信息。通过排序双缓冲 merge 比较检测 Begin/End 事件, 保证确定性事件顺序。

**核心设计决策**:
- **双缓冲 Overlap 数组 (Box2D v3 方案)**: 每个 Sensor 持有 `Overlaps1` (上一帧) + `Overlaps2` (当前帧), 帧初交换。通过排序 merge 比较精确检测 Begin/End, 无需 Contact 状态标记
- **不做 Post-Solver 重查 (性能优先)**: Box2D v3 在 Solver 后独立查 BroadPhase 树。我们复用 NarrowPhase 碰撞对管线, Sensor 使用 Solver 前位置, 接受亚像素级 1 帧延迟
- **不参与 CCD**: Sensor 无碰撞响应, 不需要 TOI 检测, 无 Hits 数组 (与 Box2D v3 不同)
- **SideStoreBlock 管理**: 槽位分配/释放/Revision/扩容由 SideStoreBlock (FreeList 模式) 统一处理

---

## 分配策略

### SideStoreBlock (FreeList 模式)

> Sensor shape 创建时分配槽位, 销毁时释放。索引通过 ShapeBP.SensorStoreIndex 关联。  
> 详见: [SideStoreSchema](../../../../.cursor/plans/custom-archetype-ecs-details/19-SideStoreSchema.md), [SideStoreBlock](../../../../.cursor/plans/custom-archetype-ecs-details/20-SideStoreBlock.md)

```csharp
/// <summary>SideStoreBlock 管理全部 SoA 字段 + FreeList + Revision</summary>
public SideStoreBlock Block;
```

**分配**: `int id = Block.AllocateOrGrow()` (Sensor shape 创建时)  
**释放**: `Block.Free(idx)` (Sensor shape 销毁时, 补发 EndEvents)  
**悬空检测**: `Block.IsValid(idx, revision)`

---

## 完整 SoA 字段布局

```csharp
/// <summary>
/// 传感器数据 SoA 容器。全部 SoA 字段由 SideStoreBlock (FreeList 模式) 统一管理。
/// 容量 = Block.Capacity, 已分配数 = Block.Count。
/// 典型规模: ~10-100 个 Sensor (远少于 Contact)。
/// </summary>
public unsafe struct SensorStore : IDisposable
{
    // ════════════════════════════════════════════════════
    //  SideStoreBlock (ECS 扩展模块)
    // ════════════════════════════════════════════════════
    public SideStoreBlock Block;

    // ════════════════════════════════════════════════════
    //  Group A: 身份标识 (Identity)
    //  写入: CreateSensor (shape 创建时)
    //  读取: MergeSensorJob, EventCollectorJob
    // ════════════════════════════════════════════════════

    /// <summary>该 Sensor 对应的 Shape PackedId (ShapeHandle.PackedId)</summary>
    // SoA field: int* ShapeIndex;               // 4B/sensor

    /// <summary>该 Sensor 所属 Body 的 ECS EntityIndex</summary>
    // SoA field: int* BodyEntityIndex;           // 4B/sensor

    /// <summary>Shape generation (用于悬空引用检测)</summary>
    // SoA field: ushort* ShapeGeneration;        // 2B/sensor

    // ════════════════════════════════════════════════════
    //  Group B: 双缓冲重叠列表 (Core — 事件检测的基础)
    //  写入: MergeSensorJob (当前帧 → Overlaps2)
    //  读取: EventCollectorJob (Overlaps1 vs Overlaps2 merge 比较)
    //  交换: MergeSensorJob 帧初 swap(Overlaps1, Overlaps2)
    // ════════════════════════════════════════════════════

    /// <summary>
    /// 上一帧的重叠列表 (已排序)。MergeSensorJob 帧初与 Overlaps2 交换。
    /// EventCollectorJob 将其与当前帧 Overlaps2 merge 比较, 检测 Begin/End。
    /// </summary>
    // SoA field: UnsafeList<SensorVisitor>* Overlaps1;  // 24B/sensor (ptr+count+cap)

    /// <summary>
    /// 当前帧的重叠列表。MergeSensorJob 清空后从 CellSensorOutput 合并写入。
    /// 写入完成后排序 + 去重。
    /// </summary>
    // SoA field: UnsafeList<SensorVisitor>* Overlaps2;  // 24B/sensor (ptr+count+cap)

    // ════════════════════════════════════════════════════
    //  Group C: 帧级标记
    //  写入: MergeSensorJob
    //  读取: EventCollectorJob
    // ════════════════════════════════════════════════════

    /// <summary>
    /// 当前帧是否有重叠变更 (MergeSensorJob 设置)。
    /// EventCollectorJob 仅处理 HasChanges == 1 的 Sensor, 跳过无变更的。
    /// </summary>
    // SoA field: byte* HasChanges;               // 1B/sensor
}
```

### SensorVisitor (重叠访客 — 对标 Box2D v3 `b2Visitor`)

```csharp
/// <summary>
/// Sensor 重叠列表中的一个条目。标识一个与 Sensor 重叠的 shape。
/// 包含 generation 用于检测 shape 被销毁后重新创建的情况。
/// 大小: 8B (可 4-wide SIMD 比较)。
/// </summary>
public struct SensorVisitor
{
    /// <summary>重叠 shape 的 PackedShapeId</summary>
    public int ShapeIndex;      // 4B

    /// <summary>重叠 shape 的 generation (悬空检测)</summary>
    public ushort Generation;   // 2B

    /// <summary>Padding</summary>
    public ushort Pad;          // 2B (对齐到 8B)
}
```

---

## 容量估算

| 指标 | 典型值 | 说明 |
|------|--------|------|
| Sensor 数量 | ~10-100 | 游戏中 Sensor shape 数量远少于普通 shape |
| 初始容量 | 256 | SideStoreBlock 初始分配 (对齐 PhysicsWorld.Create 生产默认值) |
| per-Sensor 内存 | ~90B (SoA) + overlap 列表 | 远小于 ContactStore per-entry |
| per-Sensor 平均重叠数 | ~3-10 | 每个 Sensor 同时重叠的 shape 数 |
| 总内存 (100 Sensor) | ~9KB + ~8KB overlaps | 可忽略 |

---

## 数据流: NarrowPhase → SensorStore → Events

```
#02 NarrowPhasePerCellJob (per-Cell IJobParallelFor):
    检测到 Sensor 碰撞对 → 写入 CellSensorOutput
    (不计算 Manifold, 仅 AABB/GJK overlap 判定)
         │
         ▼
    MergeSensorJob (IJob, 单线程, 与 MergeContactsJob 并行):
    ┌─────────────────────────────────────────┐
    │ for each sensor in SensorStore:         │
    │   swap(Overlaps1, Overlaps2)            │
    │   Overlaps2.Clear()                     │
    │                                         │
    │ for each cell:                          │
    │   for each candidate in CellSensor:     │
    │     sensorIdx = ShapeBP[candidate       │
    │                 .SensorShapeIndex]       │
    │                 .SensorStoreIndex        │
    │     Overlaps2[sensorIdx].Add(visitor)   │
    │                                         │
    │ for each sensor:                        │
    │   Sort(Overlaps2) by ShapeIndex         │
    │   RemoveDuplicates(Overlaps2)           │
    │   HasChanges = (Overlaps1 != Overlaps2) │
    └─────────────────────────────────────────┘
         │
         ▼
    Complete()①
         │
         ▼
#13 EventCollectorJob (M04):
    for each sensor where HasChanges:
      MergeSortedLists(Overlaps1, Overlaps2):
        Overlaps1 有 & Overlaps2 无 → SensorEndTouchEvent
        Overlaps2 有 & Overlaps1 无 → SensorBeginTouchEvent
        两者都有 → persisted (无事件)
```

---

## 事件检测: 排序 Merge 算法 (对标 Box2D v3)

```csharp
/// <summary>
/// 比较上一帧和当前帧的排序重叠列表, 检测 Begin/End 事件。
/// 使用双指针 merge 算法, O(n+m) 复杂度, 保证确定性事件顺序。
/// 对标 Box2D v3 sensor.c 行 296-372。
/// </summary>
[BurstCompile]
public static void DetectSensorEvents(
    in UnsafeList<SensorVisitor> overlaps1,   // 上一帧 (sorted)
    in UnsafeList<SensorVisitor> overlaps2,   // 当前帧 (sorted)
    int sensorShapeIndex,
    ushort sensorGeneration,
    ref NativeList<SensorBeginTouchEvent> beginEvents,
    ref NativeList<SensorEndTouchEvent> endEvents)
{
    int i1 = 0, i2 = 0;
    int count1 = overlaps1.Length, count2 = overlaps2.Length;

    while (i1 < count1 && i2 < count2)
    {
        var r1 = overlaps1[i1];
        var r2 = overlaps2[i2];

        if (r1.ShapeIndex == r2.ShapeIndex)
        {
            if (r1.Generation < r2.Generation)
            {
                // shape 被销毁后重建 → End 旧的
                endEvents.Add(new SensorEndTouchEvent { ... });
                i1++;
            }
            else if (r1.Generation > r2.Generation)
            {
                // 新 generation → Begin 新的
                beginEvents.Add(new SensorBeginTouchEvent { ... });
                i2++;
            }
            else
            {
                // persisted — 无事件
                i1++; i2++;
            }
        }
        else if (r1.ShapeIndex < r2.ShapeIndex)
        {
            // 上一帧有, 当前帧无 → End
            endEvents.Add(new SensorEndTouchEvent { ... });
            i1++;
        }
        else
        {
            // 当前帧有, 上一帧无 → Begin
            beginEvents.Add(new SensorBeginTouchEvent { ... });
            i2++;
        }
    }

    // 剩余 overlaps1 → 全部 End
    while (i1 < count1) { endEvents.Add(...); i1++; }

    // 剩余 overlaps2 → 全部 Begin
    while (i2 < count2) { beginEvents.Add(...); i2++; }
}
```

---

## Sensor 创建与销毁

### 创建 (AddSensorShape)

```csharp
/// <summary>
/// 创建 Sensor shape 时分配 SensorStore 槽位。
/// 1. SideStoreBlock 分配 → sensorStoreIndex
/// 2. 初始化 ShapeIndex, BodyEntityIndex, ShapeGeneration
/// 3. 初始化 Overlaps1/Overlaps2 为空
/// 4. 写入 ShapeBP.SensorStoreIndex = sensorStoreIndex
/// </summary>
public int AllocateSensor(int shapeIndex, int bodyEntityIndex, ushort shapeGeneration)
{
    int idx = Block.AllocateOrGrow();
    // 初始化字段...
    return idx;
}
```

### 销毁 (DestroySensorShape)

```csharp
/// <summary>
/// 销毁 Sensor shape 时释放 SensorStore 槽位。
/// 对标 Box2D v3 b2DestroySensor:
/// 1. 遍历 Overlaps2, 为每个仍在重叠的 shape 补发 SensorEndTouchEvent
/// 2. 释放 Overlaps1/Overlaps2 内存
/// 3. Block.Free(idx)
/// </summary>
public void DestroySensor(int idx, ref NativeList<SensorEndTouchEvent> endEvents)
{
    // 补发 End 事件 (对标 Box2D v3 sensor.c L383-420)
    var overlaps = GetOverlaps2(idx);
    for (int i = 0; i < overlaps.Length; i++)
    {
        endEvents.Add(new SensorEndTouchEvent { ... });
    }
    // 释放 + 回收
    GetOverlaps1(idx).Dispose();
    GetOverlaps2(idx).Dispose();
    Block.Free(idx);
}
```

---

## 与 Box2D v3 的差异

| 方面 | Box2D v3 | SensorStore (本设计) |
|------|----------|---------------------|
| 存储 | `b2SensorArray` (per-sensor struct) | SideStoreBlock SoA |
| 管线位置 | Solver 后独立 `b2OverlapSensors` | NarrowPhase #02 fused (Solver 前) |
| 重叠检测 | 独立 BroadPhase 树查询 + GJK | 复用 NarrowPhase per-Cell 碰撞对 |
| 双缓冲 | ✅ overlaps1/overlaps2 | ✅ 相同 |
| 事件算法 | 排序 merge 比较 | ✅ 相同 |
| TOI Hits | ✅ `hits` 数组 | ❌ Sensor 不参与 CCD |
| 并行策略 | per-Sensor 并行 | per-Cell 并行 (复用 NarrowPhase) |

---

## 管线集成

| 步骤 | 系统 | SensorStore 角色 |
|------|------|-----------------|
| #02 | NarrowPhaseSystem | MergeSensorJob 写入 Overlaps2 |
| #13 | EventCollectorJob | 读取 Overlaps1 vs Overlaps2, 产生 Begin/End 事件 |
| — | Shape 创建/销毁 | AllocateSensor / DestroySensor |

---

## 查询 API

```csharp
/// <summary>
/// 获取某个 Sensor 当前帧的所有重叠 shape。
/// 返回排序后的 SensorVisitor 列表 (只读)。
/// 调用时机: Step 完成后, 下一帧 Step 前。
/// </summary>
public ReadOnlySpan<SensorVisitor> GetCurrentOverlaps(int sensorStoreIndex)
{
    return GetOverlaps2(sensorStoreIndex).AsReadOnlySpan();
}

/// <summary>
/// 检查某个 Sensor 是否与指定 shape 重叠。
/// 在排序列表中二分查找, O(log n)。
/// </summary>
public bool IsOverlapping(int sensorStoreIndex, int targetShapeIndex)
{
    var overlaps = GetOverlaps2(sensorStoreIndex);
    return BinarySearch(overlaps, targetShapeIndex) >= 0;
}
```

---

## 性能分析

| 操作 | 复杂度 | 典型耗时 (100 Sensor, 平均 5 overlap) |
|------|--------|--------------------------------------|
| MergeSensorJob (swap + merge + sort + dedup) | O(S × K log K) | ~5μs |
| EventCollectorJob Sensor 部分 (merge compare) | O(S × K) | ~2μs |
| 查询单个 Sensor 所有重叠 | O(1) (返回列表引用) | ~0 |
| 查询是否与特定 shape 重叠 | O(log K) | <0.1μs |
| Sensor 创建 | O(1) | ~0.1μs |
| Sensor 销毁 (含补发事件) | O(K) | ~0.5μs |

S = Sensor 数量 (~10-100), K = 平均 overlap 数 (~3-10)

**总 Sensor 开销**: <10μs/帧, 占物理总耗时 <0.1%。
