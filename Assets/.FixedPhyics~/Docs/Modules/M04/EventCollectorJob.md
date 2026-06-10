# EventCollectorJob (Contact/Sensor 事件收集)

> 所属模块: [M04 EventSystem](../Module_04_EventSystem.md)  
> 目标文件: `Systems/EventCollectionSystem.cs`  
> 复用参考: `FixedBox2DV3/Dynamics/World.cs` ProcessContactStateChanges (~90行)  
> 特性: `[BurstCompile]` IJob (单线程)

## 职责

两阶段事件收集:
1. 遍历 ContactStore 中所有 awake contact, 检查 SimFlags 中的 `StartedTouching` / `StoppedTouching` 标志, 产生 Contact begin/end/hit 事件, 清除已处理标志。
2. 遍历 SensorStore 中 `HasChanges == true` 的 Sensor, 通过双缓冲 merge 比较 Overlaps1 vs Overlaps2 产生 Sensor begin/end 事件。

## 所属关系

- **调用者**: EventCollectionSystem (管线 Step #13)
- **读取**: ContactStore (SimFlags, ContactFlags, PackedShapeIdA/B, Manifold impulses)
- **读取**: SensorStore (HasChanges, Overlaps1, Overlaps2)
- **写入**: EventBuffers (ContactBegin/End, SensorBegin/End, ContactHit)
- **写入**: ContactStore.SimFlags (清除 StartedTouching/StoppedTouching)

---

## 为何单线程

事件收集不可并行, 原因:
1. `NativeList.Add` 非线程安全 (无 ParallelWriter for 6 个不同类型的 list)
2. 事件顺序应与 contact 遍历顺序一致 (确定性)
3. 工作量轻 (~20 cycles/contact), 1K contacts < 0.02ms, 不值得并行化开销

---

## Job 定义

```csharp
/// <summary>
/// [BurstCompile] 单线程 Job。遍历 awake contacts, 收集事件。
/// 在 SleepSystem 后 (管线 Step #13)、用户帧前执行。
/// </summary>
[BurstCompile]
public struct EventCollectorJob : IJob
{
    // --- 输入 ---
    
    /// <summary>ContactStore 指针 (读 SimFlags, ShapeHandles)</summary>
    [NativeDisableUnsafePtrRestriction] public ContactStore* Contacts;
    
    /// <summary>SensorStore 指针 (读 HasChanges, Overlaps1, Overlaps2)</summary>
    [NativeDisableUnsafePtrRestriction] [ReadOnly] public SensorStore* Sensors;
    
    /// <summary>Hit 事件阈值 (来自 PhysicsSettings)</summary>
    public FP HitEventThreshold;
    
    /// <summary>Awake contact 索引列表 (从 IslandSystem 或 SolverSet 获取)</summary>
    [ReadOnly] public NativeArray<int> AwakeContactIndices;

    // --- 输出 ---
    
    public NativeList<ContactBeginTouchEvent> ContactBeginEvents;
    public NativeList<ContactEndTouchEvent> ContactEndEvents;
    public NativeList<ContactHitEvent> ContactHitEvents;
    public NativeList<SensorBeginTouchEvent> SensorBeginEvents;
    public NativeList<SensorEndTouchEvent> SensorEndEvents;

    /// <summary>
    /// 两阶段事件收集:
    ///
    /// Phase 1: Contact 事件 (遍历 ContactStore awake contacts)
    ///   1. 读取 SimFlags
    ///   2. 若 StartedTouching + ContactFlags.EnableContactEvents → ContactBeginTouchEvent
    ///   3. 若 StoppedTouching + ContactFlags.EnableContactEvents → ContactEndTouchEvent
    ///   4. 若 TouchingFlag + EnableHitEvent + maxImpulse > threshold → ContactHitEvent
    ///   5. 清除 StartedTouching / StoppedTouching 标志
    ///
    /// Phase 2: Sensor 事件 (遍历 SensorStore)
    ///   Sensor 对不存在于 ContactStore 中 (NarrowPhase 路径分离, 见 M08/SensorFlags.md §3-4)。
    ///   遍历 SensorStore 中 HasChanges == true 的 Sensor:
    ///     merge-sort 双指针比较 Overlaps1 vs Overlaps2:
    ///       Overlaps2 新增 → SensorBeginTouchEvent
    ///       Overlaps1 消失 → SensorEndTouchEvent
    /// </summary>
    public void Execute();
}
```

---

## 事件产生逻辑细节

### Phase 1: Contact 事件 (ContactStore 遍历)

ContactStore 中**不含 Sensor 对** (NarrowPhase 路径分离保证)。因此 Contact 事件遍历无需检查 IsSensor:

```csharp
for (int i = 0; i < awakeContactCount; i++)
{
    int idx = AwakeContactIndices[i];
    byte simFlags = Contacts->SimFlags[idx];
    byte contactFlags = Contacts->ContactFlags[idx];
    
    if ((simFlags & StartedTouching) != 0 && (contactFlags & EnableContactEvents) != 0)
        ContactBeginEvents.Add(MakeContactBeginEvent(idx));
    
    if ((simFlags & StoppedTouching) != 0 && (contactFlags & EnableContactEvents) != 0)
        ContactEndEvents.Add(MakeContactEndEvent(idx));
    
    // Hit 事件 (见下方)
    ...
    
    Contacts->SimFlags[idx] &= unchecked((byte)~(StartedTouching | StoppedTouching));
}
```

### Phase 2: Sensor 事件 (SensorStore 遍历)

Sensor 事件来自 SensorStore 双缓冲 merge (见 M08/SensorContactLifecycle.md):

```csharp
for (int s = 0; s < Sensors->Count; s++)
{
    if (!Sensors->HasChanges[s]) continue;
    
    var overlaps1 = Sensors->Overlaps1[s];  // 上一帧 (已排序)
    var overlaps2 = Sensors->Overlaps2[s];  // 当前帧 (已排序)
    
    // merge-sort 双指针比较
    int i = 0, j = 0;
    while (i < overlaps1.Length && j < overlaps2.Length)
    {
        if (overlaps1[i].ShapeIndex < overlaps2[j].ShapeIndex)
            SensorEndEvents.Add(MakeSensorEndEvent(s, overlaps1[i++]));   // 上帧有, 本帧无 → End
        else if (overlaps1[i].ShapeIndex > overlaps2[j].ShapeIndex)
            SensorBeginEvents.Add(MakeSensorBeginEvent(s, overlaps2[j++])); // 本帧新增 → Begin
        else { i++; j++; }  // 相同, 持续重叠
    }
    while (i < overlaps1.Length) SensorEndEvents.Add(MakeSensorEndEvent(s, overlaps1[i++]));
    while (j < overlaps2.Length) SensorBeginEvents.Add(MakeSensorBeginEvent(s, overlaps2[j++]));
}
```

### Hit 事件冲量来源

```
// Manifold 中每个接触点有 NormalImpulse
// Hit 事件使用所有点中的最大值
FP maxImpulse = FP.Zero;
for (int p = 0; p < manifold.PointCount; p++)
    maxImpulse = FMath.Max(maxImpulse, manifold.GetPoint(p).NormalImpulse);

if (maxImpulse > hitEventThreshold)
{
    hitEvents.Add(new ContactHitEvent {
        ShapeA = ...,
        ShapeB = ...,
        Point = manifold.Point1.Point,  // 使用第一个接触点
        Normal = manifold.Normal,
        ApproachSpeed = maxImpulse,
    });
}
```

---

## 性能分析

| 指标 | 值 |
|------|-----|
| 遍历开销 | O(awake contacts) |
| 每 contact | ~20 cycles (flag check + conditional branch + 0-1 push) |
| 事件产生率 | 通常 <5% contacts 产生 begin/end |
| NativeList.Add | ~10ns (检查容量 + 写入) |
| 总计 (1K contacts) | ~0.02ms |
