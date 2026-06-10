# EventConsumerAPI (事件消费 API)

> 所属模块: [M04 EventSystem](../Module_04_EventSystem.md)  
> 目标文件: `Core/PhysicsWorld.cs` (部分方法)  
> 特性: 零分配只读视图

## 职责

提供用户侧读取物理事件的公开 API。返回只读切片, 用户 for 循环遍历。事件在下次 Step 开始时被清除。

## 所属关系

- **位于**: PhysicsWorld 的公开方法
- **读取**: EventBuffers 内部的 NativeList
- **调用者**: 用户的游戏逻辑 System (管线 Step #14 (BodyMoveCollection) 之后)

---

## 返回类型

### ContactEvents (接触事件视图)

```csharp
/// <summary>
/// 当前帧的接触事件集合。只读视图, 下次 Step 后失效。
/// </summary>
public struct ContactEvents
{
    /// <summary>本帧新开始的接触 (非 Sensor)</summary>
    public NativeArray<ContactBeginTouchEvent>.ReadOnly BeginEvents;
    public int BeginCount;
    
    /// <summary>本帧结束的接触 (非 Sensor)</summary>
    public NativeArray<ContactEndTouchEvent>.ReadOnly EndEvents;
    public int EndCount;
    
    /// <summary>本帧碰撞冲击事件 (冲量 > 阈值)</summary>
    public NativeArray<ContactHitEvent>.ReadOnly HitEvents;
    public int HitCount;
}
```

### SensorEvents (Sensor 事件视图)

```csharp
/// <summary>
/// 当前帧的 Sensor 事件集合。只读视图。
/// </summary>
public struct SensorEvents
{
    /// <summary>Sensor 与 Visitor 开始重叠</summary>
    public NativeArray<SensorBeginTouchEvent>.ReadOnly BeginEvents;
    public int BeginCount;
    
    /// <summary>Sensor 与 Visitor 结束重叠</summary>
    public NativeArray<SensorEndTouchEvent>.ReadOnly EndEvents;
    public int EndCount;
}
```

### BodyEvents (Body 移动事件视图)

```csharp
/// <summary>
/// 当前帧所有 awake body 的 transform 更新。只读视图。
/// </summary>
public struct BodyEvents
{
    /// <summary>所有 awake body 的最终 transform</summary>
    public NativeArray<BodyMoveEvent>.ReadOnly MoveEvents;
    public int MoveCount;
}
```

---

## PhysicsWorld API

```csharp
public partial struct PhysicsWorld
{
    /// <summary>
    /// 获取当前帧的接触事件。仅在 Step 完成后至下次 Step 前有效。
    /// 返回的 NativeArray.ReadOnly 为原 NativeList 的子切片, 零分配。
    /// </summary>
    public ContactEvents GetContactEvents();

    /// <summary>
    /// 获取当前帧的 Sensor 事件。同上生命周期。
    /// </summary>
    public SensorEvents GetSensorEvents();

    /// <summary>
    /// 获取当前帧的 body 移动事件。同上生命周期。
    /// </summary>
    public BodyEvents GetBodyEvents();
}
```

---

## 消费模式

### 标准 for 循环 (推荐)

```csharp
var contacts = world.GetContactEvents();
for (int i = 0; i < contacts.BeginCount; i++)
{
    var e = contacts.BeginEvents[i];
    // 处理: e.ShapeA, e.ShapeB
}

for (int i = 0; i < contacts.HitCount; i++)
{
    var hit = contacts.HitEvents[i];
    if (hit.ApproachSpeed > damageThreshold)
    {
        // 造成伤害, 播放音效
    }
}
```

### 在 Burst Job 中消费 (高级)

```csharp
[BurstCompile]
struct ProcessHitsJob : IJob
{
    [ReadOnly] public NativeArray<ContactHitEvent> Hits;
    public int HitCount;
    // ...output buffers...
    
    public void Execute()
    {
        for (int i = 0; i < HitCount; i++)
        {
            var hit = Hits[i];
            // Burst-compiled event processing
        }
    }
}
```

---

## 生命周期说明

```
Frame N:
    Step()
        ├── ClearAll()          ← Frame N-1 的事件被清除
        ├── ... physics ...
        ├── EventCollectorJob   ← 收集 Frame N 事件
        └── BodyMoveCollectorJob
    
    GetContactEvents()          ← 返回 Frame N 事件 (有效)
    GetSensorEvents()           ← 有效
    GetBodyEvents()             ← 有效

Frame N+1:
    Step()
        ├── ClearAll()          ← Frame N 的事件被清除, 之前的引用失效
        ...
```

**关键**: 不要跨帧持有 `NativeArray.ReadOnly` 引用, 下次 Step 后底层内存内容变化。
