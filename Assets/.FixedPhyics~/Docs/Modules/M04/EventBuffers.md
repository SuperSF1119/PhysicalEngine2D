# EventBuffers (事件缓冲区)

> 所属模块: [M04 EventSystem](../Module_04_EventSystem.md)  
> 目标文件: `Events/EventBuffers.cs`  
> 特性: `unsafe struct`, `IDisposable`, 全 NativeList

## 职责

统一管理 6 种事件类型的 NativeList 缓冲区。每步开始时 `ClearAll()` (Count=0, 不释放内存), 收集器 Job append 事件, 用户帧读取后下步清零。

## 所属关系

- **逻辑所属**: PhysicsWorld 的成员
- **物理存储**: PhysicsWorld 内部 (Allocator.Persistent)
- **写入者**: EventCollectorJob (Contact/Sensor), BodyMoveCollectorJob
- **读取者**: 用户通过 PhysicsWorld.Get*Events() API

---

## 结构定义

```csharp
/// <summary>
/// 物理事件缓冲区容器。每帧 ClearAll → 收集 → 用户消费。
/// 内部使用 NativeList, 按需增长, 不回缩。
/// </summary>
public struct EventBuffers : IDisposable
{
    public NativeList<ContactBeginTouchEvent> ContactBeginEvents;
    public NativeList<ContactEndTouchEvent> ContactEndEvents;
    public NativeList<ContactHitEvent> ContactHitEvents;
    public NativeList<SensorBeginTouchEvent> SensorBeginEvents;
    public NativeList<SensorEndTouchEvent> SensorEndEvents;
    public NativeList<BodyMoveEvent> BodyMoveEvents;

    /// <summary>
    /// 创建所有缓冲区。initialCapacity 避免前几帧频繁扩容。
    /// 推荐: Contact 256, Sensor 64, BodyMove = maxBodies。
    /// </summary>
    public EventBuffers(int contactCapacity, int sensorCapacity, int bodyCapacity, Allocator allocator);

    /// <summary>
    /// 清零所有缓冲区 (Count=0, 不释放底层内存)。
    /// 每帧 Step 开始时调用。O(1) 操作。
    /// </summary>
    public void ClearAll();

    /// <summary>
    /// 释放所有 NativeList 内存。World 销毁时调用。
    /// </summary>
    public void Dispose();
}
```

---

## 缓冲策略

| 特性 | 说明 |
|------|------|
| 存储模型 | 线性追加 (append-only), 非 ring buffer |
| 清零方式 | `NativeList.Clear()` = Count→0, 不调用 Dispose |
| 扩容 | NativeList 默认 2x 增长, 无回缩 |
| 初始容量 | 构造时指定, 避免前几帧 realloc |
| 线程安全 | Contact/Sensor: 单线程 IJob 写入; BodyMove: ParallelWriter |
| 消费方式 | `AsArray().GetSubArray(0, length)` 或 `AsReadOnly()` |

---

## 为何不用 ring buffer

Ring buffer 适合 "生产者-消费者解耦" 场景 (如音频流)。物理事件的特点:
1. 生产和消费在同一帧内完成 (Step → 用户读取)
2. 不需要跨帧缓存
3. 每帧事件数量波动大

线性缓冲 + 每帧清零更简单, 无 wrap-around 逻辑, 无容量限制 (自动增长), 无丢失风险。

---

## ParallelWriter 说明 (BodyMoveEvents)

BodyMoveCollectorJob 为 `IJobParallelFor`, 需要 `NativeList<BodyMoveEvent>.ParallelWriter`:

```csharp
// 调度前
var writer = eventBuffers.BodyMoveEvents.AsParallelWriter();

// Job 内
writer.AddNoResize(bodyMoveEvent);  // 要求预分配足够容量
```

使用 `AddNoResize` 避免并行扩容。调度前 `SetCapacity(awakeBodyCount)`。
