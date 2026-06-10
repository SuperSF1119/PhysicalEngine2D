# BodyMoveCollectorJob (Body 移动事件收集)

> 所属模块: [M04 EventSystem](../Module_04_EventSystem.md)  
> 目标文件: `Systems/BodyMoveCollectionSystem.cs`  
> 复用参考: `FixedBox2DV3/Dynamics/World.cs` PopulateBodyMoveEvents  
> 特性: `[BurstCompile]` IJobParallelFor

## 职责

遍历所有 awake body, 收集最终 transform 到 BodyMoveEvent 缓冲区。供渲染侧同步位置。

## 所属关系

- **调用者**: BodyMoveCollectionSystem (管线 Step #14, 与 EventCollectorJob 并行 Fork)
- **读取**: ECS Body Archetype (PhysTransform), BodyHandle
- **读取**: Sleep 标志 (M06 贡献, 用于 FellAsleep)
- **写入**: EventBuffers.BodyMoveEvents (ParallelWriter)

---

## Job 定义

```csharp
/// <summary>
/// [BurstCompile] 并行收集 body transform 变化事件。
/// 每个 awake body 产生一个 BodyMoveEvent。
/// 使用 NativeList.ParallelWriter 避免锁, 但需预分配足够容量。
/// </summary>
[BurstCompile]
public struct BodyMoveCollectorJob : IJobParallelFor
{
    // --- 输入 (ReadOnly) ---
    
    /// <summary>Awake body 索引列表 (Body Archetype entity index)</summary>
    [ReadOnly] public NativeArray<int> AwakeBodyIndices;
    
    /// <summary>ECS PhysTransform.PositionX (FinalizePositions #09 已写回世界坐标)</summary>
    [NativeDisableUnsafePtrRestriction] [ReadOnly] public long* PositionX;
    
    /// <summary>ECS PhysTransform.PositionY (FinalizePositions #09 已写回世界坐标)</summary>
    [NativeDisableUnsafePtrRestriction] [ReadOnly] public long* PositionY;
    
    /// <summary>ECS PhysTransform.RotationCos (FinalizePositions #09 已写回世界坐标)</summary>
    [NativeDisableUnsafePtrRestriction] [ReadOnly] public long* RotationCos;
    
    /// <summary>ECS PhysTransform.RotationSin (FinalizePositions #09 已写回世界坐标)</summary>
    [NativeDisableUnsafePtrRestriction] [ReadOnly] public long* RotationSin;
    
    /// <summary>BodyHandle SoA (含 revision)</summary>
    [NativeDisableUnsafePtrRestriction] [ReadOnly] public BodyHandle* BodyHandles;
    
    /// <summary>Body sleep 状态 SoA (0=awake, 1=fell asleep this step)</summary>
    [NativeDisableUnsafePtrRestriction] [ReadOnly] public int* FellAsleepFlags;
    
    // --- 输出 ---
    
    /// <summary>并行写入器</summary>
    public NativeList<BodyMoveEvent>.ParallelWriter MoveEvents;

    /// <summary>
    /// 从 AwakeBodyIndices[index] 读取 body 数据, 构建 BodyMoveEvent。
    /// 使用 AddNoResize (要求预分配容量 >= awakeBodyCount)。
    /// </summary>
    public void Execute(int index);
}
```

---

## 调度流程

```csharp
// BodyMoveCollectionSystem.OnUpdate:

int awakeCount = awakeBodyIndices.Length;

// 预分配容量 (避免并行扩容)
eventBuffers.BodyMoveEvents.SetCapacity(awakeCount);

// 从 ECS Body Archetype PhysTransform chunk 获取指针 (FinalizePositions #09 已写回)
// 注意: 不使用 BodyStateSoA (仅含速度和 delta 增量, 无世界坐标)
var transformPtrs = bodyQuery.GetComponentDataPtrRO<PhysTransform>();

var job = new BodyMoveCollectorJob
{
    AwakeBodyIndices = awakeBodyIndices,
    PositionX = transformPtrs.PositionX,
    PositionY = transformPtrs.PositionY,
    RotationCos = transformPtrs.RotationCos,
    RotationSin = transformPtrs.RotationSin,
    BodyHandles = bodyHandles,
    FellAsleepFlags = fellAsleepFlags,
    MoveEvents = eventBuffers.BodyMoveEvents.AsParallelWriter(),
};

// Fork: 与 #13 EventCollectorJob 并行, 返回 handle 用于 Join
// (不单独 Complete, 由 PhysicsSystemGroup 在 Complete()② 统一等待)
JobHandle bodyMoveHandle = job.Schedule(awakeCount, batchSize: 64, sleepHandle);
return bodyMoveHandle;  // → CombineDependencies(eventHandle, bodyMoveHandle).Complete()②
```

---

## FellAsleep 标志

`FellAsleep` 由 M06 SleepSystem 在当步设置。当 body 从 awake → sleep:
- 最后一次产生 BodyMoveEvent, `FellAsleep = 1`
- 后续帧该 body 不在 AwakeBodyIndices 中, 不再产生事件

用户可根据 `FellAsleep` 停止插值、切换渲染状态等。

---

## 性能分析

| 指标 | 值 |
|------|-----|
| 并行度 | IJobParallelFor, awakeCount / 64 batch |
| 每 body | ~10 cycles (4 FP 读取 + 1 handle + 1 flag + AddNoResize) |
| 内存访问 | SoA 顺序遍历, 高缓存命中 |
| 总计 (500 awake bodies) | <0.01ms |
