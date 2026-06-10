# SleepWakeLogic (Flag-based 休眠判定 + 唤醒逻辑)

> 所属模块: [M06 SleepSystem](../Module_06_SleepSystem.md)  
> 目标文件: `Island/SleepWake.cs`, `Systems/SleepIslandSystem.cs`  
> 复用参考: `FixedBox2DV3/Dynamics/World.cs` UpdateSleepStates, `Body.cs` WakeBody  
> 特性: `[BurstCompile]`, Flag-based (零 body 数据迁移)

## 职责

1. 休眠判定: 遍历 awake island, 当所有 body 速度低于阈值持续足够时间 → 翻 flag + SleepMask
2. 唤醒触发: 外部刺激 → 清 flag + SleepMask, 恢复 ConstraintGraph

---

## 1. 休眠判定

### 判定指标

```
speedSq = dot(linearVelocity, linearVelocity) + angularVelocity * angularVelocity
thresholdSq = body.SleepThreshold * body.SleepThreshold
```

**综合指标** (线性+角速度平方和), 简单高效, 无需分别设置线性/角度阈值。

### 整岛判定流程

```csharp
/// <summary>
/// [BurstCompile] 遍历 awake island, 判定是否可以休眠。
/// 规则: island 内所有 body 的 speedSq < thresholdSq 才累加 sleepTimer。
/// 任何一个 body 超标 → island sleepTimer 重置为 0。
/// 
/// Kinematic body: 若速度 > 0 则整岛不休眠; 速度 == 0 时不阻止休眠。
/// </summary>
[BurstCompile]
public static bool ShouldIslandSleep(
    ref IslandStore islands,
    int islandId,
    BodyColdData* coldData,
    PhysMotion* motions,        // ECS Chunk 中的速度数据 (通过 EntityStore 解析)
    FP dt,
    FP timeToSleep)
{
    ref var island = ref islands.Get(islandId);
    bool allSlow = true;
    FP minSleepTime = FP.MaxValue;
    
    int bodyIdx = island.HeadBody;
    while (bodyIdx != NullIndex)
    {
        ref var cold = ref coldData[bodyIdx];
        
        // Kinematic body: 检查速度是否为零
        // BodyType 冗余存储在 BodyColdData 中, 消除 ECS Chunk 随机访问
        bool isKinematic = (cold.BodyType == BodyType.Kinematic);
        if (isKinematic)
        {
            FP kinSpeedSq = /* dot(linVel, linVel) + angVel*angVel from motions */;
            if (kinSpeedSq > FP.Zero)
            {
                allSlow = false;
                break; // kinematic 有速度, 整岛不休眠
            }
            // kinematic 速度为 0, 不阻止休眠, 跳过 timer 检查
            bodyIdx = cold.IslandNext;
            continue;
        }
        
        // Dynamic body: 检查 sleep threshold
        if (!cold.EnableSleep)
        {
            allSlow = false;
            break; // 此 body 不允许休眠
        }
        
        FP speedSq = /* dot(linVel, linVel) + angVel*angVel from motions */;
        FP threshold = cold.SleepThreshold;
        
        if (speedSq > threshold * threshold)
        {
            cold.SleepTime = FP.Zero;
            allSlow = false;
            break; // 快速退出
        }
        else
        {
            cold.SleepTime += dt;
            minSleepTime = FMath.Min(minSleepTime, cold.SleepTime);
        }
        
        bodyIdx = cold.IslandNext;
    }
    
    if (!allSlow)
    {
        // 重置整岛所有 body 的 sleepTime
        ResetIslandSleepTimers(ref island, coldData);
        return false;
    }
    
    return minSleepTime >= timeToSleep;
}
```

### 参数默认值

| 参数 | 默认值 | 说明 |
|------|--------|------|
| SleepThreshold | 0.05 * LengthUnitsPerMeter | ~0.05 m/s + rad/s |
| TimeToSleep | 0.5s | 连续低速 0.5 秒才休眠 |
| EnableSleep | true | 全局开关 |
| MaxSplitsPerStep | 4 | 每帧最多拆分 island 数 |

---

## 2. Flag-based 休眠执行 (SleepIslandSystem #12)

当 `ShouldIslandSleep` 返回 true:

**设计变更**: IsSleeping 不再是 per-body flag, 由 SleepMask 单一来源管理。
ConstraintGraph 不需要 Remove/Add 操作 (全量重建策略, 见 IslandGraph.md Section 7)。
SleepingSetIndex 不需要 per-island 分配 (简化为单一 `SleepingSet = 3`)。

```csharp
/// <summary>
/// 执行整岛休眠。设置 per-Chunk SleepMask, 修改 contact/joint SetIndex。
/// 不操作 ConstraintGraph (下帧 PrepareColoring 全量重建时自动跳过 sleeping contact)。
/// 零 body 数据迁移。
/// </summary>
[BurstCompile]
public static void PutIslandToSleep(
    ref PhysicsWorld world,
    int islandId)
{
    ref var island = ref world.IslandStore.Get(islandId);
    
    // === 1. Body: 设置 per-Chunk SleepMask + 发出事件 ===
    int bodyIdx = island.HeadBody;
    while (bodyIdx != NullIndex)
    {
        // 定位 ECS Chunk + row
        var (chunk, row) = world.EntityStore.Resolve(bodyIdx);
        
        // SleepMask 是休眠状态的单一来源 (不设置 per-body IsSleeping flag)
        // SleepMask 在 Payload 区 (紧跟 AliveMask), 格式 ulong[ceil(Cap/64)]
        int word = row >> 6;
        ulong bit = 1UL << (row & 63);
        chunk.GetSleepMask(aliveMaskBytes)[word] |= bit;
        
        // 清零速度 (防止唤醒后残留旧速度)
        ref var motion = ref chunk.GetPhysMotion(row);
        motion.LinVelX = 0;
        motion.LinVelY = 0;
        motion.AngVel = 0;
        
        // 发出 FellAsleep 事件
        world.EventBuffers.BodyMoveEvents.Add(new BodyMoveEvent
        {
            Transform = chunk.GetPhysTransform(row),
            BodyHandle = world.GetBodyHandle(bodyIdx),
            FellAsleep = true,
        });
        
        bodyIdx = world.BodyColdData[bodyIdx].IslandNext;
    }
    
    // === 2. Contact: 修改 SetIndex (不调用 ConstraintGraph.Remove) ===
    int contactIdx = island.HeadContact;
    while (contactIdx != NullIndex)
    {
        world.ContactStore.SetSetIndex(contactIdx, SolverSetType.SleepingSet);
        contactIdx = world.ContactStore.GetIslandNext(contactIdx);
    }
    
    // === 3. Joint: 修改 SetIndex (不调用 ConstraintGraph.Remove) ===
    // island.HeadJoint 存储 PackedJointRef 编码值 (type + poolLocalIndex + edgeSide=0),
    // 通过 PackedJointRef 解码后访问对应类型池, 与 IslandGraph.md / JointLifecycle.md 一致。
    var jointRef = new PackedJointRef(island.HeadJoint);
    while (!jointRef.IsNull)
    {
        JointType jType = jointRef.Type;
        int localIndex = jointRef.PoolLocalIndex;
        world.JointStore.GetPool(jType).SetSetIndex(localIndex, SolverSetType.SleepingSet);
        jointRef = new PackedJointRef(world.JointStore.GetPool(jType).IslandNext[localIndex]);
    }
    
    // === 4. 更新 island 元数据 + 从 AwakeIslands 移除 ===
    island.SetIndex = SolverSetType.SleepingSet;
    SwapRemoveFromAwakeIslands(ref world.IslandStore, island.LocalIndex);
}
```

### per-Chunk SleepMask (休眠状态的单一来源)

SleepMask 是判断 body 是否休眠的 **唯一来源**。不再有 per-body `IsSleeping` flag。

```csharp
// SleepMask 在 Payload 区 (紧跟 AliveMask), 格式: ulong[ceil(Cap/64)]
// 与 AliveMask 大小相同, 由 MemClear 初始化为全零 (全部 awake)
// 访问: chunk.GetSleepMask(aliveMaskBytes) → ulong*

// 查询单个 body 是否休眠:
int word = row >> 6;
ulong bit = 1UL << (row & 63);
bool isSleeping = (chunk.GetSleepMask(aliveMaskBytes)[word] & bit) != 0;

// Solver (ConstraintPrepareSystem #05) per-word 使用:
ulong* sleepMask = chunk.GetSleepMask(aliveMaskBytes);
for (int w = 0; w < maskWordCount; w++)
{
    ulong awakeMask = chunk.GetAliveMask()[w] & ~sleepMask[w];
    if (awakeMask == 0) continue; // 该 word 全部 sleeping, 跳过
    // 处理 awakeMask 中的置位 bit (tzcnt 迭代)
}

// SIMD 全槽计算时:
// math.select(zero, value, isAwake) 屏蔽 sleeping slot
```

---

## 3. 唤醒执行

### WakeIsland

```csharp
/// <summary>
/// 唤醒整个 island。清 SleepMask, 恢复 contact/joint SetIndex 为 AwakeSet。
/// 不调用 ConstraintGraph.Add (全量重建策略: 下帧 PrepareColoring 自动包含 awake contact)。
/// 不需要释放 SleepingSetIndex (简化: 所有休眠统一 SleepingSet=3)。
/// </summary>
[BurstCompile]
public static void WakeIsland(ref PhysicsWorld world, int islandId)
{
    ref var island = ref world.IslandStore.Get(islandId);
    if (island.SetIndex == SolverSetType.AwakeSet) return; // 已 awake
    
    // === 1. Body: 清 SleepMask + 重置 SleepTime ===
    int bodyIdx = island.HeadBody;
    while (bodyIdx != NullIndex)
    {
        var (chunk, row) = world.EntityStore.Resolve(bodyIdx);
        
        // SleepMask 是休眠状态的单一来源 (Payload 区, word 索引访问)
        int word = row >> 6;
        ulong bit = 1UL << (row & 63);
        chunk.GetSleepMask(aliveMaskBytes)[word] &= ~bit;
        
        // 重置累积低速时间
        world.BodyColdData[bodyIdx].SleepTime = FP.Zero;
        
        bodyIdx = world.BodyColdData[bodyIdx].IslandNext;
    }
    
    // === 2. Contact: 恢复 AwakeSet (不调用 ConstraintGraph.Add) ===
    int contactIdx = island.HeadContact;
    while (contactIdx != NullIndex)
    {
        world.ContactStore.SetSetIndex(contactIdx, SolverSetType.AwakeSet);
        contactIdx = world.ContactStore.GetIslandNext(contactIdx);
    }
    
    // === 3. Joint: 恢复 AwakeSet (不调用 ConstraintGraph.Add) ===
    // island.HeadJoint 存储 PackedJointRef 编码值, 需解码后访问对应类型池。
    var jointRef = new PackedJointRef(island.HeadJoint);
    while (!jointRef.IsNull)
    {
        JointType jType = jointRef.Type;
        int localIndex = jointRef.PoolLocalIndex;
        world.JointStore.GetPool(jType).SetSetIndex(localIndex, SolverSetType.AwakeSet);
        jointRef = new PackedJointRef(world.JointStore.GetPool(jType).IslandNext[localIndex]);
    }
    
    // === 4. 更新 island + 加入 AwakeIslands ===
    island.SetIndex = SolverSetType.AwakeSet;
    island.LocalIndex = world.IslandStore.AwakeIslands.Length;
    world.IslandStore.AwakeIslands.Add(new IslandSim { IslandId = islandId });
}
```

### 唤醒触发点

| 触发源 | 说明 |
|--------|------|
| BroadPhase Phase B | sleeping body 与 awake body 产生 AABB 重叠 → 唤醒 |
| NarrowPhase | sleeping body 参与碰撞确认 → 唤醒 |
| API: SetVelocity | 设置速度 → 唤醒该 body 的 island |
| API: ApplyForce/Impulse | 施加力/冲量 (wake=true) → 唤醒 |
| API: SetTransform | 传送位姿 → 唤醒 |
| API: SetTargetTransform | Kinematic 目标位姿 (速度高于阈值时) → 唤醒 |
| API: SetAwake(true) | 显式唤醒 |
| API: EnableBody | 从 Disabled 恢复 → 创建 island + 唤醒 |
| API: SetBodyType | 类型变更 → 唤醒 (如果新类型非 Static) |
| API: SetBullet | 启用 CCD → 唤醒 |
| API: SetEnableSleep(false) | 禁用休眠 → 立即唤醒 |
| 关节目标变更 | MotorJoint/MouseJoint 目标改变 → 唤醒 |
| API: WakeTouching | 遍历 ContactEdge → 唤醒所有相邻 body |

**Disabled body 的唤醒**: WakeBody 对 Disabled body 为 **no-op** (BodyColdFlags.IsDisabled 检查)。
Disabled body 不在任何 island 中, 唤醒无意义。需先 `EnableBody` 恢复后再唤醒。

### WakeBody 入口

```csharp
/// <summary>
/// 唤醒单个 body。实际唤醒其所在的整个 island。
/// 若 body 已 awake、static 或 disabled, 不操作。
///
/// RuntimeAPI 审阅变更:
///   - 新增 Disabled 检查: Disabled body 不在任何 island (IslandId = NullIndex),
///     且 BodyColdFlags.IsDisabled 标志被设置。WakeBody 对 disabled body 为 no-op。
///   - EnableBody 恢复后, body 重新创建 island, 此时 WakeBody 自然生效。
///   - 详见 BodyShapeRuntimeAPI.md §6 (Enable/Disable) 和 §8.1 (WakeBody)。
/// </summary>
public static void WakeBody(ref PhysicsWorld world, BodyHandle bodyHandle)
{
    int bodyIndex = world.ResolveBody(bodyHandle);
    
    byte coldFlags = world.BodyCold.GetField<byte>(bodyIndex, BodyColdFields.Flags);
    if ((coldFlags & (byte)BodyColdFlags.IsDisabled) != 0) return; // disabled → no-op
    
    int islandId = world.BodyCold.GetField<int>(bodyIndex, BodyColdFields.IslandId);
    if (islandId == NullIndex) return; // static body (无 island)
    
    ref var island = ref world.IslandStore.Get(islandId);
    if (island.SetIndex == SolverSetType.AwakeSet) return; // 已唤醒
    
    WakeIsland(ref world, islandId);
}
```

---

## 4. BroadPhase 唤醒机制

当 sleeping body 的 shape 仍在 BVH 中时:

1. **Phase B (pair-finding)**: awake body 的 fatAABB 扩大后与 sleeping body 的 fatAABB 重叠
2. **输出 pair**: `(awakeShapeId, sleepingShapeId)` 进入 NarrowPhase 候选
3. **NarrowPhase 入口**: 检测到 pair 中一方为 sleeping body
4. **唤醒**: 在执行碰撞检测前, 先 `WakeIsland(sleepingBody.IslandId)`
5. **当帧参与**: 唤醒后, 该 body 立即参与本帧的 NarrowPhase + Solver

---

## 5. Kinematic body 的特殊处理

Kinematic body (invMass=0, 但可有速度) 参与 island 但:

| 状态 | 行为 |
|------|------|
| kinematic 有速度 (linVel/angVel > 0) | 整岛不休眠 (视为"永远超标") |
| kinematic 速度 == 0 | 不阻止岛休眠 (跳过 threshold 检查) |
| kinematic 从有速度变为 0 | 不自动唤醒岛 (岛已在 awake, 等待下次 sleep 判定) |
| kinematic 从 0 变为有速度 | API SetVelocity → WakeBody → WakeIsland |

---

## 6. BodyStateSoA 构建 (方案 B: Chunk 迭代 + SleepMask)

```csharp
/// <summary>
/// ConstraintPrepareSystem (#05) 构建 BodyStateSoA。
/// 使用 IEcsJobChunk 并行迭代所有 body chunks。
/// awakeMask = AliveMask & ~SleepMask, 全 chunk sleeping 时跳过。
/// </summary>
[BurstCompile]
struct GatherAwakeBodiesJob : IEcsJobChunk
{
    [WriteOnly] public NativeArray<FP> SolverPosX, SolverPosY;
    [WriteOnly] public NativeArray<FP> SolverLinVelX, SolverLinVelY, SolverAngVel;
    // ... 其他 SoA 数组
    
    public void Execute(ref ArchetypeChunk chunk, int chunkIndex, int baseIndex)
    {
        ulong* aliveMask = chunk.GetAliveMask();
        ulong* sleepMask = chunk.GetSleepMask(aliveMaskBytes);
        int maskWords = chunk.AliveMaskWordCount(chunk.Capacity);
        
        // per-word 检查: 全 chunk sleeping 时跳过
        bool allSleeping = true;
        for (int w = 0; w < maskWords; w++)
            if ((aliveMask[w] & ~sleepMask[w]) != 0) { allSleeping = false; break; }
        if (allSleeping) return;
        
        int hwm = chunk.HighWaterMark;
        var transforms = chunk.GetPhysTransformArray();
        var motions = chunk.GetPhysMotionArray();
        
        for (int row = 0; row < hwm; row++)
        {
            bool isAwake = ((awakeMask >> row) & 1) != 0;
            int solverIdx = baseIndex + row;
            
            // SIMD: math.select(zero, value, isAwake) 屏蔽 sleeping
            SolverPosX[solverIdx] = math.select(FP.Zero, transforms[row].PosX, isAwake);
            SolverPosY[solverIdx] = math.select(FP.Zero, transforms[row].PosY, isAwake);
            SolverLinVelX[solverIdx] = math.select(FP.Zero, motions[row].LinVelX, isAwake);
            // ... etc
        }
    }
}
```

**优势**:
- 线性内存访问 (cache friendly)
- Burst + IJobParallelFor 并行
- 全 chunk sleeping → 完全跳过 (零开销)
- 与 ECS "SIMD 全槽计算" 哲学一致
