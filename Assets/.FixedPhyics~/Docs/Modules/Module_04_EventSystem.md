# Module 04: 事件系统 (Event System)

> 依赖模块: M02 (NarrowPhase 设置 Touching 标志), M03 (Solver 产生冲量 → HitEvent)  
> 被依赖: M06 (Sleep → BodyMoveEvent.FellAsleep), M08 (Sensor → SensorEvents)  
> 复用源码: `ContactEvents.cs`, `SensorEvents.cs`, `BodyEvents.cs`, `World.cs`(ProcessContactStateChanges ~90行), `NativeEventBuffers.cs`  
> 贡献 Infrastructure: [ContactStore](Infrastructure/ContactStore.md) 事件标志字段, [PhysicsWorld](Infrastructure/PhysicsWorld.md) 事件缓冲区

---

## 1. 模块职责

物理事件的收集、缓冲和消费:

- **Contact Begin/End**: 接触对从非接触→接触 或 接触→非接触时产生
- **Contact Hit**: 碰撞冲量超过阈值时产生 (用于音效、粒子等)
- **Sensor Begin/End**: Sensor 形状与 Visitor 形状重叠/分离时产生
- **Body Move**: 每帧所有 awake body 的最终 transform (供渲染同步)
- **Pre-Solve 回调**: 求解前用户可修改/取消接触 (FunctionPointer, 非事件)
- **Custom Filter 回调**: 自定义碰撞过滤 (FunctionPointer, 非事件)

---

## 2. 性能设计原则

- **线性缓冲 + 每步清零**: `NativeList<T>` 逐帧 `Clear()` (Count=0, 不释放内存), 避免 ring buffer 复杂度
- **零 GC**: 所有事件 struct 为 blittable unmanaged, 无 managed 引用
- **Burst 兼容收集**: EventCollectorJob 为 `[BurstCompile]` Job, 遍历 ContactSim flags 产生事件
- **无托管委托**: PreSolve/CustomFilter 使用 `FunctionPointer<T>` (Burst-safe), 不使用 `delegate`/`Func`
- **批量消费 API**: 返回 `NativeArray<T>.ReadOnly` (子切片), 用户 for 循环遍历, 无枚举器开销
- **事件标志驱动**: 仅检查 ContactSim.SimFlags 的 bit, 不需要额外的事件队列或观察者模式

---

## 3. 类设计文档

- [EventTypes](M04/EventTypes.md) — 6 种事件结构体定义
- [EventBuffers](M04/EventBuffers.md) — 事件缓冲区容器 (NativeList per type)
- [EventCollectorJob](M04/EventCollectorJob.md) — Contact/Sensor 事件收集 Job
- [BodyMoveCollectorJob](M04/BodyMoveCollectorJob.md) — Body 移动事件收集 Job
- [PreSolveCallback](M04/PreSolveCallback.md) — Pre-Solve 回调机制 (FunctionPointer)
- [EventConsumerAPI](M04/EventConsumerAPI.md) — 用户侧事件消费 API

---

## 4. 类之间的关系

### 4.1 所属关系

```
PhysicsWorld
    ├── has-a EventBuffers                — 6 个 NativeList (每帧 Clear + Append)
    │     ├── ContactBeginEvents          — NativeList<ContactBeginTouchEvent>
    │     ├── ContactEndEvents            — NativeList<ContactEndTouchEvent>
    │     ├── ContactHitEvents            — NativeList<ContactHitEvent>
    │     ├── SensorBeginEvents           — NativeList<SensorBeginTouchEvent>
    │     ├── SensorEndEvents             — NativeList<SensorEndTouchEvent>
    │     └── BodyMoveEvents              — NativeList<BodyMoveEvent>
    │
    ├── has-val PreSolveFcn               — FunctionPointer (可选, null=不调用)
    └── has-val CustomFilterFcn           — FunctionPointer (可选, null=不调用)

ContactStore
    └── SimFlags per contact              — StartedTouching / StoppedTouching / TouchingFlag
                                            EnableHitEvent / EnablePreSolveEvents
         ContactFlags per contact         — EnableContactEvents
         (注意: Sensor 对不进入 ContactStore, Sensor 事件来自 SensorStore,
          见 M08/SensorFlags.md §3-4 和 M08/SensorContactLifecycle.md)

SensorStore
    └── HasChanges per sensor             — 双缓冲 merge 后置位, 标记 Overlaps 有变化
         Overlaps1 / Overlaps2            — 上帧 vs 当前帧重叠列表 (排序后 merge-sort 比较)
```

### 4.2 事件产生流程

```
Pipeline Step #13 (after sleep):

EventCollectorJob (IJob, single-threaded)
    │
    ├── Phase 1: 遍历所有 awake Contact in ContactStore (不含 Sensor 对)
    │     ├── StartedTouching + ContactFlags.EnableContactEvents → Push ContactBeginTouchEvent
    │     ├── StoppedTouching + ContactFlags.EnableContactEvents → Push ContactEndTouchEvent
    │     ├── TouchingFlag + EnableHitEvent + MaxImpulse > Threshold → Push ContactHitEvent
    │     └── 清除 StartedTouching / StoppedTouching 标志
    │
    ├── Phase 2: 遍历 SensorStore 中 HasChanges == true 的 Sensor
    │     │  (Sensor 对不进入 ContactStore, 走独立 SensorStore 路径,
    │     │   见 M08/SensorFlags.md §3-4 和 M08/SensorContactLifecycle.md)
    │     └── merge-sort 双指针比较 Overlaps1 vs Overlaps2:
    │           ├── Overlaps2 新增 → SensorBeginTouchEvent
    │           └── Overlaps1 消失 → SensorEndTouchEvent
    │
    └── 完成后: ContactStore SimFlags 已清除瞬态位

Pipeline Step #14:

BodyMoveCollectorJob (IJobParallelFor)
    │
    └── 遍历所有 awake body
          └── Push BodyMoveEvent (Transform, BodyId, FellAsleep=false)

User code (after BodyMoveCollection):

User systems read:
    world.GetContactEvents()  → ContactEvents (3 ReadOnly slices)
    world.GetSensorEvents()   → SensorEvents (2 ReadOnly slices)
    world.GetBodyEvents()     → BodyEvents (1 ReadOnly slice)
```

---

## 5. 使用说明

### 5.1 启用事件

事件默认不启用。必须在 ShapeDef 上设置标志:

```csharp
// 启用碰撞事件
shapeDef.EnableContactEvents = true;

// 启用 hit 事件 (需额外设置阈值)
shapeDef.EnableHitEvent = true;
settings.HitEventThreshold = FP.FromFloat(1.0f);

// 启用 sensor 事件 (shape 必须 IsSensor)
shapeDef.IsSensor = true;
shapeDef.EnableSensorEvents = true;

// 启用 pre-solve (每接触每步调用, 开销大)
shapeDef.EnablePreSolveEvents = true;
```

### 5.2 消费事件

```csharp
var contactEvents = world.GetContactEvents();
for (int i = 0; i < contactEvents.BeginCount; i++)
{
    ref var e = ref contactEvents.BeginEvents[i];
    // e.ShapeA, e.ShapeB
}

var sensorEvents = world.GetSensorEvents();
for (int i = 0; i < sensorEvents.BeginCount; i++)
{
    ref var e = ref sensorEvents.BeginEvents[i];
    // e.SensorShapeId, e.VisitorShapeId
}
```

---

## 6. 注意事项

### 6.1 事件仅在 Step 后有效

事件在下一次 `Step` 开始时被 `Clear()`, 用户必须在当前帧消费完毕。不支持跨帧缓存事件引用。

### 6.2 单线程收集

EventCollectorJob 为 IJob (单线程), 因为需要 append 到共享的 NativeList。body move 可以并行 (使用 NativeList.ParallelWriter)。

### 6.3 Shape 销毁与 End 事件

当 shape 在 Step 外被销毁时, 相关的 end 事件需在下一步开始时补发。Box2D v3 C 版本使用双缓冲 end 事件数组来隔离这种情况。本框架简化为: 销毁时立即 push end event 到当前缓冲, 在下一帧 Clear 前仍可读。

### 6.4 PreSolve 性能开销

PreSolve 在每帧 Prepare 阶段调用一次 (非每子步), 因为约束构建仅执行一次。复杂度为 O(contacts with EnablePreSolveEvents)。虽然开销低于 per-substep, 仍应仅对少数需要特殊处理的 shape 启用, 因为回调是逐对串行的。

### 6.5 HitEvent 冲量来源

ContactHitEvent 的 ApproachSpeed 来自 Solver 求解后的 MaxNormalImpulse (所有接触点中的最大值)。仅在 StoreImpulses 后可用。

---

## 7. 管线集成点

```
#13 EventCollectionSystem (after SleepSystem)
    EventBuffers.ClearAll()
    EventCollectorJob Phase 1: 遍历 ContactStore → 收集 Contact begin/end/hit events
    EventCollectorJob Phase 2: 遍历 SensorStore → 收集 Sensor begin/end events
    
#14 BodyMoveCollectionSystem
    BodyMoveCollectorJob: 遍历 awake bodies → 收集 BodyMoveEvent

(用户帧) UserSystems
    world.GetContactEvents() / GetSensorEvents() / GetBodyEvents()
    消费事件, 触发游戏逻辑 (音效, 特效, 伤害等)
```

---

## 8. 性能分析

| 指标 | 值 |
|------|-----|
| EventCollectorJob | O(awake contacts), ~20 cycles/contact (flag check + conditional push) |
| BodyMoveCollectorJob | O(awake bodies), ~10 cycles/body (copy transform) |
| Clear | O(1) per buffer (Count=0, 不释放) |
| 内存 | 6 × NativeList, 初始 256 容量, 按需 2x 增长 |
| GC | 零 (全 unmanaged struct, NativeList 不走 GC) |
| PreSolve 回调 | ~50 cycles/call (FunctionPointer indirect call) |
| 总计 (1K contacts, 500 bodies) | <0.1ms |

---

## 9. 目标文件清单

### M04 自有文件

| 文件 | 内容 |
|------|------|
| `Events/EventTypes.cs` | 6 种事件结构体 |
| `Events/EventBuffers.cs` | NativeList 容器 + ClearAll + Dispose |
| `Systems/EventCollectionSystem.cs` | Contact/Sensor 事件收集 Job |
| `Systems/BodyMoveCollectionSystem.cs` | Body 移动事件收集 Job |
| `Events/PreSolveCallback.cs` | FunctionPointer pre-solve + custom filter |

### M04 向 Infrastructure 贡献的字段

| Infrastructure 文件 | M04 贡献 |
|---------------------|---------|
| `Stores/ContactStore.cs` | SimFlags: StartedTouching, StoppedTouching, EnableHitEvent, EnablePreSolveEvents; ContactFlags: EnableContactEvents |
| `Core/PhysicsWorld.cs` | EventBuffers 引用, PreSolveFcn, CustomFilterFcn, HitEventThreshold |
| `Core/PhysicsSettings.cs` | HitEventThreshold 默认值 |
