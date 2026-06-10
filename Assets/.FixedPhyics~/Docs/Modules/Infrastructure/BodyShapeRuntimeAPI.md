# BodyShapeRuntimeAPI (Body/Shape 运行时变更 API)

> 所属: Infrastructure  
> 目标文件: `Core/PhysicsWorld.cs` (公共 API 入口), `Core/BodyMutations.cs` (内部副作用链)  
> 关联: [PhysicsWorld](PhysicsWorld.md), [BodyArchetype](BodyArchetype.md), [ShapeStore](ShapeStore.md), [IslandStore](IslandStore.md), [SleepWakeLogic](../M06/SleepWakeLogic.md)  
> 对标: Box2D v3 `body.c` / `shape.c` (b2Body_* / b2Shape_* API)

---

## 1. 设计原则

### 1.1 调用时序约束

```
帧时序:
  ① 用户代码 (Step 外) ← ★ 全部 Setter/Force/Impulse/Enable/Disable 在此调用
  ② PhysicsWorld.Step(dt)
     ┌─ world.IsLocked = true ─────────────────────────────────────────┐
     │ #01 BroadPhase → #02 NarrowPhase → ... → #14 BodyMoveCollection │
     │   ├── PreSolve 回调 (仅允许: 修改 Contact 材质, 不允许结构变更)  │
     │   └── 任何 Body/Shape Setter 调用 → assert(!world.IsLocked)      │
     └─ world.IsLocked = false ────────────────────────────────────────┘
  ③ 事件消费 (Step 返回后)
  ④ 用户代码 (下一帧 Step 前) ← ★ 再次允许调用
```

**规则**:
- **所有影响解算的修改必须在 Step 外调用**。Step 内 (包括回调) 调用结构性 Setter → `assert(!world.IsLocked)` 断言失败
- **PreSolve 回调** 仅允许修改 Contact 的 friction/restitution (直写 ContactSim, 当帧生效), 不允许 Body/Shape 结构变更
- 所有修改 **在下一次 Step 时生效** (不存在"当前帧立即影响解算"的路径)

### 1.2 副作用分级

| 级别 | 名称 | 副作用 | 代价 | 示例 |
|------|------|--------|------|------|
| **L0** | 纯字段写 | 无需唤醒, 无 BVH/Contact 操作 | ~10ns | GravityScale, Damping, UserData |
| **L1** | 唤醒 Island | WakeIsland → body 从 SleepSet 迁移到 AwakeSet | ~1μs | SetVelocity, ApplyForce, SetAwake |
| **L2** | 结构重建 | 销毁 Contact + BVH proxy 迁移/重建 + Island 变更 + 质量更新 | ~10-100μs | SetBodyType, SetTransform, Enable/Disable, SetFilter |

### 1.3 IsLocked 守卫

```csharp
/// <summary>
/// Step 执行期间 IsLocked = true。
/// 所有 L1/L2 级别 Setter 在入口检查此标志。
/// PreSolve 回调中仅允许 ContactSim 材质直写 (不经过此守卫)。
/// </summary>
public bool IsLocked;
```

---

## 2. Body Getter API (只读, 无 IsLocked 限制)

所有 Getter 直读 ECS 组件或 SideStore, 不修改任何数据, 可在任何时刻调用 (Step 内外均安全)。

```csharp
/// <summary>
/// 获取 Body 世界位置。直读 ECS PhysTransform.PosX/PosY。
/// </summary>
public FVector2 GetBodyPosition(BodyHandle handle)
{
    int idx = ResolveEntityIndex(handle);
    ref var transform = ref GetComponent<PhysTransform>(idx);
    return new FVector2(transform.PosX, transform.PosY);
}

/// <summary>
/// 获取 Body 世界旋转 (cos/sin 对)。直读 ECS PhysTransform.RotC/RotS。
/// </summary>
public FPRotation GetBodyRotation(BodyHandle handle)
{
    int idx = ResolveEntityIndex(handle);
    ref var transform = ref GetComponent<PhysTransform>(idx);
    return new FPRotation(transform.RotC, transform.RotS);
}

/// <summary>
/// 获取 Body 完整变换 (位置 + 旋转)。
/// </summary>
public PhysTransform GetBodyTransform(BodyHandle handle)
{
    int idx = ResolveEntityIndex(handle);
    return GetComponent<PhysTransform>(idx);
}

/// <summary>
/// 获取 Body 线速度。直读 ECS PhysMotion.LinVelX/LinVelY。
/// </summary>
public FVector2 GetBodyLinearVelocity(BodyHandle handle)
{
    int idx = ResolveEntityIndex(handle);
    ref var motion = ref GetComponent<PhysMotion>(idx);
    return new FVector2(motion.LinVelX, motion.LinVelY);
}

/// <summary>
/// 获取 Body 角速度。直读 ECS PhysMotion.AngVel。
/// </summary>
public FP GetBodyAngularVelocity(BodyHandle handle)
{
    int idx = ResolveEntityIndex(handle);
    return GetComponent<PhysMotion>(idx).AngVel;
}

/// <summary>
/// 获取 Body 质量 (InvMass 取倒数; Static/Kinematic 返回 0)。
/// </summary>
public FP GetBodyMass(BodyHandle handle)
{
    int idx = ResolveEntityIndex(handle);
    FP invMass = GetComponent<PhysMassProps>(idx).InvMass;
    return (invMass.RawValue != 0) ? FP.One / invMass : FP.Zero;
}

/// <summary>
/// 获取 Body 转动惯量 (InvInertia 取倒数)。
/// </summary>
public FP GetBodyRotationalInertia(BodyHandle handle)
{
    int idx = ResolveEntityIndex(handle);
    FP invI = GetComponent<PhysMassProps>(idx).InvInertia;
    return (invI.RawValue != 0) ? FP.One / invI : FP.Zero;
}

/// <summary>
/// 获取 Body 质心 (世界坐标)。从 PhysTransform + BodyColdData.LocalCenter 计算。
/// </summary>
public FVector2 GetBodyWorldCenter(BodyHandle handle)
{
    int idx = ResolveEntityIndex(handle);
    ref var transform = ref GetComponent<PhysTransform>(idx);
    FVector2 localCenter = BodyCold.GetField<FVector2>(idx, BodyColdFields.LocalCenter);
    FVector2 pos = new FVector2(transform.PosX, transform.PosY);
    FPRotation rot = new FPRotation(transform.RotC, transform.RotS);
    return pos + FPMath.Rotate(rot, localCenter);
}

/// <summary>
/// 获取 Body 局部质心。
/// </summary>
public FVector2 GetBodyLocalCenter(BodyHandle handle)
{
    int idx = ResolveEntityIndex(handle);
    return BodyCold.GetField<FVector2>(idx, BodyColdFields.LocalCenter);
}

/// <summary>
/// 获取 Body 类型。
/// </summary>
public BodyType GetBodyType(BodyHandle handle)
{
    int idx = ResolveEntityIndex(handle);
    return (BodyType)BodyCold.GetField<byte>(idx, BodyColdFields.BodyType);
}

/// <summary>
/// 获取 Body 是否处于唤醒状态。
/// 通过 Payload 区 SleepMask 判断 (休眠状态的单一来源, word 索引访问)。
/// </summary>
public bool IsBodyAwake(BodyHandle handle)
{
    int idx = ResolveEntityIndex(handle);
    var (chunk, row) = EntityStore.Resolve(idx);
    int word = row >> 6;
    ulong bit = 1UL << (row & 63);
    return (chunk.GetSleepMask(aliveMaskBytes)[word] & bit) == 0;
}

/// <summary>
/// 获取 Body 是否启用。
/// </summary>
public bool IsBodyEnabled(BodyHandle handle)
{
    int idx = ResolveEntityIndex(handle);
    byte flags = BodyCold.GetField<byte>(idx, BodyColdFields.Flags);
    return (flags & (byte)BodyColdFlags.IsDisabled) == 0;
}

/// <summary>
/// 获取 Body 是否为 Bullet (CCD 启用)。
/// </summary>
public bool IsBodyBullet(BodyHandle handle)
{
    int idx = ResolveEntityIndex(handle);
    return (GetComponent<PhysBodyState>(idx).Flags & PhysBodyFlags.IsBullet) != 0;
}

/// <summary>
/// 获取 Body 世界某点的速度。
/// v = linearVelocity + angularVelocity × (worldPoint - worldCenter)
/// </summary>
public FVector2 GetBodyWorldPointVelocity(BodyHandle handle, FVector2 worldPoint)
{
    int idx = ResolveEntityIndex(handle);
    ref var motion = ref GetComponent<PhysMotion>(idx);
    FVector2 center = GetBodyWorldCenter(handle);
    FVector2 r = worldPoint - center;
    return new FVector2(
        motion.LinVelX - motion.AngVel * r.Y,
        motion.LinVelY + motion.AngVel * r.X);
}

/// <summary>
/// 获取 Body 用户自定义数据。
/// </summary>
public ulong GetBodyUserData(BodyHandle handle)
{
    int idx = ResolveEntityIndex(handle);
    return BodyCold.GetField<ulong>(idx, BodyColdFields.UserData);
}
```

### Getter 汇总表

| API | 数据源 | 复杂度 |
|-----|--------|--------|
| GetPosition / GetRotation / GetTransform | ECS `PhysTransform` | O(1) 直读 |
| GetLinearVelocity / GetAngularVelocity | ECS `PhysMotion` | O(1) 直读 |
| GetMass / GetRotationalInertia | ECS `PhysMassProps` 取倒数 | O(1) |
| GetWorldCenter | `PhysTransform` + `BodyColdData.LocalCenter` | O(1) 计算 |
| GetLocalCenter | `BodyColdData.LocalCenter` | O(1) 直读 |
| GetBodyType | `BodyColdData.BodyType` | O(1) 直读 |
| IsAwake / IsEnabled / IsBullet | ECS `PhysBodyState` / BodyColdFlags | O(1) 位检查 |
| GetWorldPointVelocity | `PhysMotion` + WorldCenter | O(1) 计算 |
| GetUserData | `BodyColdData.UserData` | O(1) 直读 |

---

## 3. Body Setter API (L0/L1/L2 副作用链)

### 3.1 L0 — 纯字段写 (无需唤醒, 无 BVH 操作)

```csharp
/// <summary>
/// 设置 Body 重力缩放。L0: 纯字段写, 下一帧 IntegrateVelocities 中生效。
/// 无需唤醒 (睡眠 body 不受重力影响; 唤醒后自然使用新值)。
/// </summary>
public void SetBodyGravityScale(BodyHandle handle, FP scale)
{
    AssertNotLocked();
    int idx = ResolveEntityIndex(handle);
    GetComponent<PhysMotion>(idx).GravityScale = scale;
}

/// <summary>
/// 设置 Body 线性阻尼。L0: 纯字段写。
/// </summary>
public void SetBodyLinearDamping(BodyHandle handle, FP damping)
{
    AssertNotLocked();
    int idx = ResolveEntityIndex(handle);
    GetComponent<PhysMassProps>(idx).LinDamping = damping;
}

/// <summary>
/// 设置 Body 角阻尼。L0: 纯字段写。
/// </summary>
public void SetBodyAngularDamping(BodyHandle handle, FP damping)
{
    AssertNotLocked();
    int idx = ResolveEntityIndex(handle);
    GetComponent<PhysMassProps>(idx).AngDamping = damping;
}

/// <summary>
/// 设置 Body 休眠速度阈值。L0: 纯字段写。
/// </summary>
public void SetBodySleepThreshold(BodyHandle handle, FP threshold)
{
    AssertNotLocked();
    int idx = ResolveEntityIndex(handle);
    BodyCold.SetField(idx, BodyColdFields.SleepThreshold, threshold);
}

/// <summary>
/// 设置 Body 用户自定义数据。L0: 纯字段写。
/// </summary>
public void SetBodyUserData(BodyHandle handle, ulong userData)
{
    AssertNotLocked();
    int idx = ResolveEntityIndex(handle);
    BodyCold.SetField(idx, BodyColdFields.UserData, userData);
}
```

### 3.2 L1 — 唤醒 Island

```csharp
/// <summary>
/// 设置 Body 线速度。L1: 非零速度时唤醒 Island。
/// 对标 b2Body_SetLinearVelocity: 非零时自动唤醒, 零时不唤醒 (保持可能的休眠)。
/// Static body 调用无效 (invMass = 0, 速度无意义)。
/// </summary>
public void SetBodyLinearVelocity(BodyHandle handle, FVector2 velocity)
{
    AssertNotLocked();
    int idx = ResolveEntityIndex(handle);
    if (IsStaticBody(idx)) return;

    ref var motion = ref GetComponent<PhysMotion>(idx);
    motion.LinVelX = velocity.X;
    motion.LinVelY = velocity.Y;

    if (velocity.X.RawValue != 0 || velocity.Y.RawValue != 0)
        WakeBody(idx);
}

/// <summary>
/// 设置 Body 角速度。L1: 非零时唤醒。
/// MotionLocks 检查: 如果角运动被锁定 (LockAngularZ), 调用无效。
/// </summary>
public void SetBodyAngularVelocity(BodyHandle handle, FP angularVelocity)
{
    AssertNotLocked();
    int idx = ResolveEntityIndex(handle);
    if (IsStaticBody(idx)) return;

    ref var state = ref GetComponent<PhysBodyState>(idx);
    if ((state.MotionLocks & MotionLockFlags.LockAngularZ) != 0) return;

    GetComponent<PhysMotion>(idx).AngVel = angularVelocity;

    if (angularVelocity.RawValue != 0)
        WakeBody(idx);
}

/// <summary>
/// 唤醒 Body 所在 Island。L1: 从 SleepSet 迁移到 AwakeSet。
/// wake=true: 强制唤醒; wake=false: 尝试休眠 (仅当 island 内所有 body 速度低于阈值)。
/// </summary>
public void SetBodyAwake(BodyHandle handle, bool wake)
{
    AssertNotLocked();
    int idx = ResolveEntityIndex(handle);
    if (IsStaticBody(idx)) return;

    if (wake)
        WakeBody(idx);
    else
        TrySleepBody(idx);
}

/// <summary>
/// 设置 Body 休眠启用。L1: 禁用休眠时唤醒。
/// enableSleep=false → 立即唤醒 + 永不自动休眠。
/// enableSleep=true → 恢复自动休眠判定。
/// </summary>
public void SetBodyEnableSleep(BodyHandle handle, bool enableSleep)
{
    AssertNotLocked();
    int idx = ResolveEntityIndex(handle);

    byte flags = BodyCold.GetField<byte>(idx, BodyColdFields.Flags);
    if (enableSleep)
        flags |= (byte)BodyColdFlags.EnableSleep;
    else
    {
        flags &= unchecked((byte)~(byte)BodyColdFlags.EnableSleep);
        WakeBody(idx);
    }
    BodyCold.SetField(idx, BodyColdFields.Flags, flags);
}

/// <summary>
/// 设置 Body 运动锁定 (替代旧 SetFixedRotation)。对标 b2Body_SetMotionLocks。
/// lockFlags: LockLinearX | LockLinearY | LockAngularZ 的组合。
/// 锁定后对应速度分量归零。L1: 可能唤醒。
/// </summary>
public void SetBodyMotionLocks(BodyHandle handle, MotionLockFlags lockFlags)
{
    AssertNotLocked();
    int idx = ResolveEntityIndex(handle);

    ref var state = ref GetComponent<PhysBodyState>(idx);
    state.MotionLocks = lockFlags;

    ref var motion = ref GetComponent<PhysMotion>(idx);
    if ((lockFlags & MotionLockFlags.LockLinearX) != 0) motion.LinVelX = FP.Zero;
    if ((lockFlags & MotionLockFlags.LockLinearY) != 0) motion.LinVelY = FP.Zero;
    if ((lockFlags & MotionLockFlags.LockAngularZ) != 0) motion.AngVel = FP.Zero;
}

/// <summary>
/// 设置 Body 为 Bullet (启用 CCD)。L1: 唤醒。
/// </summary>
public void SetBodyBullet(BodyHandle handle, bool isBullet)
{
    AssertNotLocked();
    int idx = ResolveEntityIndex(handle);

    ref var state = ref GetComponent<PhysBodyState>(idx);
    if (isBullet)
        state.Flags |= PhysBodyFlags.IsBullet;
    else
        state.Flags &= ~PhysBodyFlags.IsBullet;

    WakeBody(idx);
}

/// <summary>
/// 设置 Body 启用/禁用 BodyMove 事件。L0 (仅标志位)。
/// </summary>
public void SetBodyEnableMoveEvents(BodyHandle handle, bool enable)
{
    AssertNotLocked();
    int idx = ResolveEntityIndex(handle);
    byte flags = BodyCold.GetField<byte>(idx, BodyColdFields.Flags);
    if (enable)
        flags |= (byte)BodyColdFlags.EnableMoveEvents;
    else
        flags &= unchecked((byte)~(byte)BodyColdFlags.EnableMoveEvents);
    BodyCold.SetField(idx, BodyColdFields.Flags, flags);
}

/// <summary>
/// 唤醒与 body 所有 Contact 相连的其他 body。
/// 对标 b2Body_WakeTouching: 遍历 body 的 ContactEdge, 唤醒另一端 body。
/// </summary>
public void WakeBodyTouching(BodyHandle handle)
{
    AssertNotLocked();
    int idx = ResolveEntityIndex(handle);
    int contactKey = BodyCold.GetField<int>(idx, BodyColdFields.HeadContactKey);
    while (contactKey != NullIndex)
    {
        int contactId = contactKey >> 1;
        int edgeSide = contactKey & 1;
        ref var contact = ref ContactStore.Get(contactId);
        int otherIdx = (edgeSide == 0) ? contact.BodyEntityIdxB : contact.BodyEntityIdxA;
        WakeBody(otherIdx);
        contactKey = contact.Edges[edgeSide].NextKey;
    }
}
```

### 3.3 L2 — 结构重建

```csharp
/// <summary>
/// 设置 Body 类型 (Dynamic/Kinematic/Static)。L2: 昂贵操作。
/// 副作用链:
///   1. 销毁该 body 所有 Contact
///   2. BVH proxy 迁移 (Static↔Dynamic tree)
///   3. Island 变更 (Static 无 island; Dynamic/Kinematic 需创建/加入 island)
///   4. 质量更新 (Static → invMass=0; Dynamic → 从 Shape 重算)
///   5. 速度归零 (Static/Kinematic)
/// 对标 b2Body_SetType。
/// </summary>
public void SetBodyType(BodyHandle handle, BodyType newType)
{
    AssertNotLocked();
    int idx = ResolveEntityIndex(handle);
    BodyType oldType = (BodyType)BodyCold.GetField<byte>(idx, BodyColdFields.BodyType);
    if (oldType == newType) return;

    // ── 1. 销毁所有 Contact ──
    DestroyBodyContacts(idx, wakeTouchingBodies: true);

    // ── 2. BVH proxy 迁移 ──
    //   Static → Dynamic/Kinematic: 从 StaticTree 删除, 在 DynamicTree 创建
    //   Dynamic/Kinematic → Static: 从 DynamicTree 删除, 在 StaticTree 创建
    if (IsStaticType(oldType) != IsStaticType(newType))
    {
        for (int s = 0; s < GetShapeSlotCount(idx); s++)
            MigrateShapeProxy(idx, s, oldType, newType);
    }

    // ── 3. Island 变更 ──
    if (IsStaticType(oldType) && !IsStaticType(newType))
    {
        IslandStore.CreateIslandForBody(idx);
    }
    else if (!IsStaticType(oldType) && IsStaticType(newType))
    {
        int islandId = BodyCold.GetField<int>(idx, BodyColdFields.IslandId);
        IslandStore.UnlinkBody(islandId, idx, ref BodyCold);
        if (IslandStore.GetBodyCount(islandId) == 0)
            IslandStore.DestroyIsland(islandId);
    }

    // ── 4. 写入新类型 ──
    BodyCold.SetField(idx, BodyColdFields.BodyType, (byte)newType);
    ref var state = ref GetComponent<PhysBodyState>(idx);
    state.BodyType = newType;

    // ── 5. 质量更新 ──
    if (newType == BodyType.Dynamic)
    {
        UpdateBodyMassFromShapes(idx);
    }
    else
    {
        ref var massProps = ref GetComponent<PhysMassProps>(idx);
        massProps.InvMass = FP.Zero;
        massProps.InvInertia = FP.Zero;
    }

    // ── 6. Static/Kinematic 速度归零 ──
    if (newType != BodyType.Dynamic)
    {
        ref var motion = ref GetComponent<PhysMotion>(idx);
        motion.LinVelX = FP.Zero;
        motion.LinVelY = FP.Zero;
        motion.AngVel = FP.Zero;
    }

    // ── 7. 唤醒 ──
    if (!IsStaticType(newType))
        WakeBody(idx);
}

/// <summary>
/// 传送 Body 到指定位姿 (Teleport)。L2: 不推导速度。
/// 副作用链:
///   1. 更新 PhysTransform
///   2. 重算 center (从 pos + Rotate(rot, localCenter))
///   3. 更新 rotation0/center0 (CCD sweep 起点重置)
///   4. 重算所有 Shape 的 AABB
///   5. FatAABB 不再包含 → BroadPhase MoveProxy
/// 对标 b2Body_SetTransform: Teleport, 不设速度。
/// </summary>
public void SetBodyTransform(BodyHandle handle, FVector2 position, FPRotation rotation)
{
    AssertNotLocked();
    int idx = ResolveEntityIndex(handle);

    // ── 1. 写 ECS PhysTransform ──
    ref var transform = ref GetComponent<PhysTransform>(idx);
    transform.PosX = position.X;
    transform.PosY = position.Y;
    transform.RotC = rotation.C;
    transform.RotS = rotation.S;

    // ── 2. 更新 BodySimSoA 起始变换 (供 CCD Sweep 使用) ──
    //   Teleport 后 rotation0/center0 应与当前一致 (无 Sweep 起点差异)
    //   这将在下一帧 Gather 时自然重置

    // ── 3. 重算 Shape AABB + BVH 标记 dirty ──
    for (int s = 0; s < GetShapeSlotCount(idx); s++)
        MarkShapeBVHDirty(idx, s);

    // ── 4. 唤醒 ──
    WakeBody(idx);
}

/// <summary>
/// 设置 Body 质量数据 (直接覆写, 不从 Shape 重算)。L1: 唤醒。
/// 对标 b2Body_SetMassData。
/// </summary>
public void SetBodyMassData(BodyHandle handle, FP mass, FVector2 localCenter, FP rotationalInertia)
{
    AssertNotLocked();
    int idx = ResolveEntityIndex(handle);
    if (IsStaticBody(idx)) return;

    ref var massProps = ref GetComponent<PhysMassProps>(idx);
    massProps.InvMass = (mass.RawValue > 0) ? FP.One / mass : FP.Zero;
    massProps.InvInertia = (rotationalInertia.RawValue > 0) ? FP.One / rotationalInertia : FP.Zero;
    BodyCold.SetField(idx, BodyColdFields.LocalCenter, localCenter);

    WakeBody(idx);
}

/// <summary>
/// 从所有 Shape 重新计算 Body 质量/质心/惯性。L1: 唤醒。
/// 对标 b2Body_ApplyMassFromShapes。
/// 遍历 Companion ShapeCold.Density + Geometry → 累加质量/质心/惯性。
/// </summary>
public void ApplyMassFromShapes(BodyHandle handle)
{
    AssertNotLocked();
    int idx = ResolveEntityIndex(handle);
    if (IsStaticBody(idx)) return;
    UpdateBodyMassFromShapes(idx);
    WakeBody(idx);
}
```

### 3.4 Body Setter 汇总表

| API | 级别 | ECS 目标 | 副作用 |
|-----|------|---------|--------|
| SetGravityScale | L0 | PhysMotion.GravityScale | 无 |
| SetLinearDamping | L0 | PhysMassProps.LinDamping | 无 |
| SetAngularDamping | L0 | PhysMassProps.AngDamping | 无 |
| SetSleepThreshold | L0 | BodyColdData.SleepThreshold | 无 |
| SetUserData | L0 | BodyColdData.UserData | 无 |
| SetEnableMoveEvents | L0 | BodyColdFlags.EnableMoveEvents | 无 |
| SetLinearVelocity | L1 | PhysMotion.LinVelX/Y | 非零时 WakeIsland |
| SetAngularVelocity | L1 | PhysMotion.AngVel | 非零时 WakeIsland |
| SetAwake | L1 | Island 状态 | WakeIsland / TrySleep |
| SetEnableSleep | L1 | BodyColdFlags.EnableSleep | 禁用时 WakeIsland |
| SetMotionLocks | L1 | PhysBodyState.MotionLocks | 锁定分量归零 |
| SetBullet | L1 | PhysBodyState.Flags | WakeIsland |
| WakeTouching | L1 | 相邻 body | 遍历 ContactEdge |
| SetMassData | L1 | PhysMassProps + BodyColdData | WakeIsland |
| ApplyMassFromShapes | L1 | PhysMassProps + BodyColdData | 重算 + WakeIsland |
| **SetLinearVelocity** | **L1** | PhysMotion | 非零 WakeIsland |
| **SetBodyType** | **L2** | 全部 | Contact 销毁 + BVH 迁移 + Island 变更 |
| **SetTransform** | **L2** | PhysTransform | AABB 重算 + BVH dirty + WakeIsland |
| **Enable/Disable** | **L2** | 全部 | 见 §6 |

---

## 4. Force / Impulse API

对标 Box2D v3: 全部带 **显式 `bool wake` 参数**。

### 4.1 Force (帧累积, 在 IntegrateVelocities 中消费)

```csharp
/// <summary>
/// 在 body 世界空间某点施加力。L1: wake=true 且在 SleepSet 时唤醒。
/// 力在本帧 Step 的 IntegrateVelocities 中消费, Finalize 后清零。
/// 仅对 DynamicBody 生效。Disabled body 无效。
/// force: 世界空间力向量 (N)。
/// point: 世界空间施力点。
/// wake: 是否唤醒休眠 body (false → 休眠 body 不施力)。
/// </summary>
public void ApplyForce(BodyHandle handle, FVector2 force, FVector2 point, bool wake)
{
    AssertNotLocked();
    int idx = ResolveEntityIndex(handle);
    if (!IsDynamicBody(idx)) return;
    if (IsBodyDisabled(idx)) return;

    if (wake && IsBodySleeping(idx))
        WakeBody(idx);

    if (!IsBodyInAwakeSet(idx)) return;

    ref var accum = ref GetComponent<PhysForceAccum>(idx);
    accum.ForceX += force.X;
    accum.ForceY += force.Y;

    FVector2 center = GetBodyWorldCenterInternal(idx);
    FVector2 r = point - center;
    accum.Torque += FPMath.Cross2D(r, force);
}

/// <summary>
/// 在 body 质心施加力 (不产生扭矩)。L1: wake=true 时唤醒。
/// </summary>
public void ApplyForceToCenter(BodyHandle handle, FVector2 force, bool wake)
{
    AssertNotLocked();
    int idx = ResolveEntityIndex(handle);
    if (!IsDynamicBody(idx)) return;
    if (IsBodyDisabled(idx)) return;

    if (wake && IsBodySleeping(idx))
        WakeBody(idx);

    if (!IsBodyInAwakeSet(idx)) return;

    ref var accum = ref GetComponent<PhysForceAccum>(idx);
    accum.ForceX += force.X;
    accum.ForceY += force.Y;
}

/// <summary>
/// 施加扭矩。L1: wake=true 时唤醒。
/// </summary>
public void ApplyTorque(BodyHandle handle, FP torque, bool wake)
{
    AssertNotLocked();
    int idx = ResolveEntityIndex(handle);
    if (!IsDynamicBody(idx)) return;
    if (IsBodyDisabled(idx)) return;

    if (wake && IsBodySleeping(idx))
        WakeBody(idx);

    if (!IsBodyInAwakeSet(idx)) return;

    GetComponent<PhysForceAccum>(idx).Torque += torque;
}

/// <summary>
/// 清除 body 累积力/扭矩。
/// 正常流程中不需要手动调用 (FinalizePositionsSystem 自动清零)。
/// </summary>
public void ClearBodyForces(BodyHandle handle)
{
    int idx = ResolveEntityIndex(handle);
    ref var accum = ref GetComponent<PhysForceAccum>(idx);
    accum.ForceX = FP.Zero;
    accum.ForceY = FP.Zero;
    accum.Torque = FP.Zero;
}
```

### 4.2 Impulse (立即改变速度)

```csharp
/// <summary>
/// 在 body 世界空间某点施加线性冲量。L1: wake=true 时唤醒。
/// 立即修改线速度和角速度: v += invMass * impulse, ω += invI * cross(r, impulse)。
/// 仅对 DynamicBody 生效。Disabled body 无效。
/// </summary>
public void ApplyLinearImpulse(BodyHandle handle, FVector2 impulse, FVector2 point, bool wake)
{
    AssertNotLocked();
    int idx = ResolveEntityIndex(handle);
    if (!IsDynamicBody(idx)) return;
    if (IsBodyDisabled(idx)) return;

    if (wake && IsBodySleeping(idx))
        WakeBody(idx);

    if (!IsBodyInAwakeSet(idx)) return;

    ref var massProps = ref GetComponent<PhysMassProps>(idx);
    ref var motion = ref GetComponent<PhysMotion>(idx);

    motion.LinVelX += massProps.InvMass * impulse.X;
    motion.LinVelY += massProps.InvMass * impulse.Y;

    FVector2 center = GetBodyWorldCenterInternal(idx);
    FVector2 r = point - center;
    motion.AngVel += massProps.InvInertia * FPMath.Cross2D(r, impulse);
}

/// <summary>
/// 在 body 质心施加线性冲量 (不影响角速度)。L1: wake=true 时唤醒。
/// </summary>
public void ApplyLinearImpulseToCenter(BodyHandle handle, FVector2 impulse, bool wake)
{
    AssertNotLocked();
    int idx = ResolveEntityIndex(handle);
    if (!IsDynamicBody(idx)) return;
    if (IsBodyDisabled(idx)) return;

    if (wake && IsBodySleeping(idx))
        WakeBody(idx);

    if (!IsBodyInAwakeSet(idx)) return;

    ref var massProps = ref GetComponent<PhysMassProps>(idx);
    ref var motion = ref GetComponent<PhysMotion>(idx);
    motion.LinVelX += massProps.InvMass * impulse.X;
    motion.LinVelY += massProps.InvMass * impulse.Y;
}

/// <summary>
/// 施加角冲量。L1: wake=true 时唤醒。
/// 立即修改角速度: ω += invI * impulse。
/// </summary>
public void ApplyAngularImpulse(BodyHandle handle, FP impulse, bool wake)
{
    AssertNotLocked();
    int idx = ResolveEntityIndex(handle);
    if (!IsDynamicBody(idx)) return;
    if (IsBodyDisabled(idx)) return;

    if (wake && IsBodySleeping(idx))
        WakeBody(idx);

    if (!IsBodyInAwakeSet(idx)) return;

    ref var massProps = ref GetComponent<PhysMassProps>(idx);
    ref var motion = ref GetComponent<PhysMotion>(idx);
    motion.AngVel += massProps.InvInertia * impulse;
}
```

### 4.3 Force/Impulse 汇总表

| API | 类型 | 生效时机 | wake 参数 | MotionLock 遵守 |
|-----|------|---------|-----------|----------------|
| ApplyForce | 帧累积 | 下一次 IntegrateVelocities | 显式 bool | 不检查 (Force 方向可能任意) |
| ApplyForceToCenter | 帧累积 | 同上 | 显式 bool | 同上 |
| ApplyTorque | 帧累积 | 同上 | 显式 bool | 不检查 (可由用户自行判断) |
| ApplyLinearImpulse | 立即改速 | 当即 | 显式 bool | 不检查 |
| ApplyLinearImpulseToCenter | 立即改速 | 当即 | 显式 bool | 不检查 |
| ApplyAngularImpulse | 立即改速 | 当即 | 显式 bool | 不检查 |
| ClearForces | 立即清零 | 当即 | 无 | — |

---

## 5. Kinematic Target API

### 5.1 SetTargetTransform

```csharp
/// <summary>
/// 为 Kinematic body 设置下一帧的目标位姿 (平滑运动)。
/// 内部将目标位姿与当前位姿的差值转换为线速度和角速度:
///   linearVelocity = (targetCenter - currentCenter) / timeStep
///   angularVelocity = DeltaAngle(targetRotation, currentRotation) / timeStep
/// 然后 Solver 通过正常积分自然到达目标 (Kinematic invMass=0, 不受 Contact/Joint 力影响)。
///
/// 与 SetTransform (Teleport) 的区别:
///   SetTransform — 直接设位姿, 不推导速度, 碰撞对象可能穿透
///   SetTargetTransform — 推导速度, Solver 自然推进, 碰撞对象被正确推开
///
/// timeStep: 应与即将调用的 PhysicsWorld.Step(dt) 的 dt 一致。
/// wake: 是否唤醒休眠 body (速度低于阈值时自动跳过唤醒)。
///
/// 对标 b2Body_SetTargetTransform。
/// </summary>
public void SetTargetTransform(BodyHandle handle, FVector2 targetPosition, FPRotation targetRotation, FP timeStep, bool wake)
{
    AssertNotLocked();
    int idx = ResolveEntityIndex(handle);
    if (IsBodyDisabled(idx)) return;
    if (IsStaticBody(idx)) return;
    if (timeStep.RawValue <= 0) return;

    // ── 1. 读取当前变换 ──
    ref var transform = ref GetComponent<PhysTransform>(idx);
    FVector2 localCenter = BodyCold.GetField<FVector2>(idx, BodyColdFields.LocalCenter);

    FPRotation currentRot = new FPRotation(transform.RotC, transform.RotS);
    FVector2 currentPos = new FVector2(transform.PosX, transform.PosY);

    FVector2 currentCenter = currentPos + FPMath.Rotate(currentRot, localCenter);
    FVector2 targetCenter = targetPosition + FPMath.Rotate(targetRotation, localCenter);

    // ── 2. 计算速度 ──
    FP invDt = FP.One / timeStep;
    FVector2 linearVelocity = (targetCenter - currentCenter) * invDt;
    FP angularVelocity = FPMath.DeltaAngle(targetRotation, currentRot) * invDt;

    // ── 3. 休眠阈值检查 ──
    if (IsBodySleeping(idx))
    {
        if (!wake) return;

        FP maxExtent = GetBodyMaxExtent(idx);
        FP speed = FPMath.Length(linearVelocity) + FPMath.Abs(angularVelocity) * maxExtent;
        FP sleepThreshold = BodyCold.GetField<FP>(idx, BodyColdFields.SleepThreshold);
        if (speed < sleepThreshold) return;
    }

    // ── 4. 唤醒 + 写速度 ──
    WakeBody(idx);
    ref var motion = ref GetComponent<PhysMotion>(idx);
    motion.LinVelX = linearVelocity.X;
    motion.LinVelY = linearVelocity.Y;
    motion.AngVel = angularVelocity;
}
```

### 5.2 Kinematic 行为在 Solver 中的自然兼容

```
Solver 中 Kinematic body 的 invMass = 0, invInertia = 0:
  - IntegrateVelocities: 重力项 = mass × gravityScale × gravity → invMass=0 不影响 (但 Kinematic 不受重力)
    ★ 注意: Kinematic 的 GravityScale 应为 0 或在 Integrate 中跳过 (由 BodyType 判断)
  - SolveBiased/SolveUnbiased: Contact 求解时 Kinematic 的 invMass 贡献 = 0, 只影响对方
  - IntegratePositions: v * subStepDt → 正常积分到目标
  - 结果: Kinematic body 匀速直线/匀速旋转到目标, 沿途正确推开 Dynamic body
```

---

## 6. Body Enable / Disable API

对标 Box2D v3 `b2Body_Enable` / `b2Body_Disable`。

### 6.1 Disable (昂贵操作)

```csharp
/// <summary>
/// 禁用 Body。L2: 昂贵操作。
/// Body 从物理世界中完全移除 (不参与碰撞/求解/事件), 但保留数据 (可重新启用)。
///
/// 副作用链 (对标 b2Body_Disable):
///   1. 销毁所有 Contact (wakeTouchingBodies=true)
///   2. 禁用所有 Joint (如果另一端 body 不在 DisabledSet, 将 Joint 标记为 disabled)
///   3. 销毁所有 Shape 的 BVH proxy (完全从树中移除, 不是 Move)
///   4. 从 Island 移除 (Island 为空时销毁)
///   5. 标记 BodyColdFlags.IsDisabled
///   6. 标记 PhysBodyState 使 Chunk SIMD 扫描跳过 (通过 AliveMask 或 DisabledMask)
///
/// 与 Sleep 的区别:
///   Sleep: 框架自动, BVH proxy 保留, Contact 保留, 恢复代价低
///   Disable: 用户主动, BVH proxy 销毁, Contact 销毁, 恢复代价高
/// </summary>
public void DisableBody(BodyHandle handle)
{
    AssertNotLocked();
    int idx = ResolveEntityIndex(handle);
    if (IsBodyDisabled(idx)) return;

    // ── 1. 销毁所有 Contact ──
    DestroyBodyContacts(idx, wakeTouchingBodies: true);

    // ── 2. 禁用 Joint ──
    int jointKey = BodyCold.GetField<int>(idx, BodyColdFields.HeadJointKey);
    while (jointKey != NullIndex)
    {
        var packed = new PackedJointRef(jointKey);
        JointType type = packed.Type;
        int poolLocalIndex = packed.PoolLocalIndex;
        int edgeSide = packed.EdgeSide;
        jointKey = JointStore.GetEdgeNextKey(type, poolLocalIndex, edgeSide);

        int otherIdx = JointStore.GetOtherBodyEntity(type, poolLocalIndex, edgeSide);
        if (!IsBodyDisabled(otherIdx))
            JointStore.SetDisabled(type, poolLocalIndex, true);
    }

    // ── 3. 销毁 BVH proxy ──
    for (int s = 0; s < GetShapeSlotCount(idx); s++)
    {
        int cellTrackerId = GetShapeColdField<int>(idx, s, ShapeColdFields.CellTrackerId);
        CellTracker.DestroyAllProxies(cellTrackerId, ref BroadPhase);
    }

    // ── 4. 从 Island 移除 ──
    if (!IsStaticBody(idx))
    {
        int islandId = BodyCold.GetField<int>(idx, BodyColdFields.IslandId);
        if (islandId != NullIndex)
        {
            IslandStore.UnlinkBody(islandId, idx, ref BodyCold);
            if (IslandStore.GetBodyCount(islandId) == 0)
                IslandStore.DestroyIsland(islandId);
        }
    }

    // ── 5. 标记 Disabled ──
    byte flags = BodyCold.GetField<byte>(idx, BodyColdFields.Flags);
    flags |= (byte)BodyColdFlags.IsDisabled;
    BodyCold.SetField(idx, BodyColdFields.Flags, flags);

    ref var state = ref GetComponent<PhysBodyState>(idx);
    state.Flags |= PhysBodyFlags.IsDisabled;
}
```

### 6.2 Enable (昂贵操作)

```csharp
/// <summary>
/// 启用 Body (从 Disabled 恢复)。L2: 昂贵操作。
/// 副作用链 (对标 b2Body_Enable):
///   1. 清除 IsDisabled 标志
///   2. 重建所有 Shape 的 BVH proxy (forcePairCreation=true)
///   3. 非 Static → 创建/加入 Island
///   4. 恢复 Joint (如果另一端 body 也 enabled → 重新激活)
///   5. 唤醒 body
/// </summary>
public void EnableBody(BodyHandle handle)
{
    AssertNotLocked();
    int idx = ResolveEntityIndex(handle);
    if (!IsBodyDisabled(idx)) return;

    // ── 1. 清除 Disabled 标志 ──
    byte flags = BodyCold.GetField<byte>(idx, BodyColdFields.Flags);
    flags &= unchecked((byte)~(byte)BodyColdFlags.IsDisabled);
    BodyCold.SetField(idx, BodyColdFields.Flags, flags);

    ref var state = ref GetComponent<PhysBodyState>(idx);
    state.Flags &= ~PhysBodyFlags.IsDisabled;

    // ── 2. 重建 BVH proxy ──
    BodyType bodyType = (BodyType)BodyCold.GetField<byte>(idx, BodyColdFields.BodyType);
    for (int s = 0; s < GetShapeSlotCount(idx); s++)
    {
        CreateShapeProxy(idx, s, bodyType, forcePairCreation: true);
    }

    // ── 3. Island ──
    if (!IsStaticType(bodyType))
    {
        IslandStore.CreateIslandForBody(idx);
    }

    // ── 4. 恢复 Joint ──
    int jointKey = BodyCold.GetField<int>(idx, BodyColdFields.HeadJointKey);
    while (jointKey != NullIndex)
    {
        var packed = new PackedJointRef(jointKey);
        JointType type = packed.Type;
        int poolLocalIndex = packed.PoolLocalIndex;
        int edgeSide = packed.EdgeSide;
        jointKey = JointStore.GetEdgeNextKey(type, poolLocalIndex, edgeSide);

        int otherIdx = JointStore.GetOtherBodyEntity(type, poolLocalIndex, edgeSide);
        if (!IsBodyDisabled(otherIdx))
        {
            JointStore.SetDisabled(type, poolLocalIndex, false);
            if (!IsStaticBody(otherIdx))
                WakeBody(otherIdx);
        }
    }

    // ── 5. 唤醒 ──
    if (!IsStaticType(bodyType))
        WakeBody(idx);
}
```

### 6.3 Disable vs Sleep 对比

| | Sleep | Disable |
|---|---|---|
| **触发者** | 框架自动 (速度低于阈值, island 内全部 body 满足) | 用户主动 `DisableBody` |
| **BVH proxy** | **保留** (FatAABB 在树中, 不参与 pair-finding) | **销毁** (完全从树中移除) |
| **Contact** | **保留** 在 SleepSet (唤醒时无需重配对) | **销毁** (Enable 时 forcePairCreation 重配对) |
| **Joint** | 保留在 SleepSet | 标记 disabled (另一端 enabled 时恢复) |
| **Island** | 整个 island 休眠 | body 从 island 摘除 |
| **恢复代价** | 低 (~1μs, 直接迁移 AwakeSet) | 高 (~10-100μs, 重建 proxy + 强制配对 + Island) |
| **管线可见性** | Gather 跳过 sleeping body; BroadPhase 跳过 | **完全不可见** (proxy 不存在, Contact 不存在) |

---

## 7. Shape Setter API

### 7.1 L0 材质写入 (下帧自然刷新)

```csharp
/// <summary>
/// 设置 Shape 摩擦系数。L0: 写 Companion ShapeMat.Friction。
/// 已有 Contact 中的混合摩擦 (MixFriction) 不会立即更新。
/// 下一帧 NarrowPhase UpdateContact 时自然从 ShapeMat 重新混合。
/// ★ 如需当帧生效: 在 PreSolve 回调中直接修改 ContactSim.Friction。
/// </summary>
public void SetShapeFriction(BodyHandle bodyHandle, int shapeSlot, FP friction)
{
    AssertNotLocked();
    int idx = ResolveEntityIndex(bodyHandle);
    SetCompanionField<FP>(idx, shapeSlot, ShapeMatFields.Friction, friction);
}

/// <summary>
/// 设置 Shape 弹性系数。L0: 写 Companion ShapeMat.Restitution。
/// 行为同 SetShapeFriction: 已有 Contact 保持旧值, 下帧刷新。
/// </summary>
public void SetShapeRestitution(BodyHandle bodyHandle, int shapeSlot, FP restitution)
{
    AssertNotLocked();
    int idx = ResolveEntityIndex(bodyHandle);
    SetCompanionField<FP>(idx, shapeSlot, ShapeMatFields.Restitution, restitution);
}
```

### 7.2 L1 质量变更

```csharp
/// <summary>
/// 设置 Shape 密度。L1: 写 Companion ShapeCold.Density。
/// updateBodyMass=true 时立即重算 Body 质量/质心/惯性 (遍历所有 Shape)。
/// 对标 b2Shape_SetDensity。
/// </summary>
public void SetShapeDensity(BodyHandle bodyHandle, int shapeSlot, FP density, bool updateBodyMass)
{
    AssertNotLocked();
    int idx = ResolveEntityIndex(bodyHandle);
    SetCompanionField<FP>(idx, shapeSlot, ShapeColdFields.Density, density);

    if (updateBodyMass && IsDynamicBody(idx))
    {
        UpdateBodyMassFromShapes(idx);
        WakeBody(idx);
    }
}
```

### 7.3 L2 结构变更

```csharp
/// <summary>
/// 设置 Shape 碰撞过滤器。L2: 立即处理结构性副作用。
/// 副作用链 (对标 b2Shape_SetFilter):
///   1. 写 Companion ShapeBP.Filter
///   2. 销毁涉及该 Shape 的所有 Contact
///   3. 如果 categoryBits 变化 → 销毁 BVH proxy → 下一帧 BroadPhase 重建
///      (BVH 树按 categoryBits 排序/分桶; bits 变化必须重建 proxy)
///   4. 如果仅 maskBits/groupIndex 变化 → 移动 proxy (不需重建)
///   5. Sensor overlap 更新延迟到下一步 (Box2D v3 行为)
/// </summary>
public void SetShapeFilter(BodyHandle bodyHandle, int shapeSlot, FixedFilter filter)
{
    AssertNotLocked();
    int idx = ResolveEntityIndex(bodyHandle);

    FixedFilter oldFilter = GetCompanionField<FixedFilter>(idx, shapeSlot, ShapeBPFields.Filter);
    if (oldFilter.Equals(filter)) return;

    bool categoryChanged = (oldFilter.CategoryBits != filter.CategoryBits);

    // ── 1. 写 Filter ──
    SetCompanionField(idx, shapeSlot, ShapeBPFields.Filter, filter);

    // ── 2. 销毁涉及该 Shape 的 Contact ──
    DestroyShapeContacts(idx, shapeSlot, wakeTouchingBodies: true);

    // ── 3. BVH proxy 处理 ──
    int cellTrackerId = GetShapeColdField<int>(idx, shapeSlot, ShapeColdFields.CellTrackerId);
    if (categoryChanged)
    {
        CellTracker.DestroyAllProxies(cellTrackerId, ref BroadPhase);
        BodyType bodyType = (BodyType)BodyCold.GetField<byte>(idx, BodyColdFields.BodyType);
        CreateShapeProxy(idx, shapeSlot, bodyType, forcePairCreation: true);
    }
    else
    {
        CellTracker.TouchAllProxies(cellTrackerId, ref BroadPhase);
    }
}

/// <summary>
/// 设置 Shape 事件标志 (per-shape 事件控制)。L0: 纯标志写入。
/// flags: EnableContactEvents | EnableHitEvents | EnablePreSolveEvents。
/// 对标 Box2D v3 per-shape 事件标志。
/// </summary>
public void SetShapeEventFlags(BodyHandle bodyHandle, int shapeSlot, ShapeEventFlags flags)
{
    AssertNotLocked();
    int idx = ResolveEntityIndex(bodyHandle);
    byte currentFlags = GetCompanionField<byte>(idx, shapeSlot, ShapeBPFields.Flags);
    currentFlags = (byte)((currentFlags & 0x07) | ((byte)flags & 0x38));
    SetCompanionField(idx, shapeSlot, ShapeBPFields.Flags, currentFlags);
}
```

### 7.4 Shape Setter 汇总表

| API | 级别 | Companion 目标 | 副作用 | 生效时机 |
|-----|------|---------------|--------|---------|
| SetFriction | L0 | ShapeMat.Friction | 无 | 下帧 NarrowPhase 重混合 |
| SetRestitution | L0 | ShapeMat.Restitution | 无 | 下帧 NarrowPhase 重混合 |
| SetEventFlags | L0 | ShapeBP.Flags | 无 | 下帧 EventCollector |
| SetDensity | L1 | ShapeCold.Density | updateBodyMass → 重算质量 + Wake | 立即 (质量); 下帧 (Solver) |
| **SetFilter** | **L2** | ShapeBP.Filter | 销毁 Contact + BVH proxy 重建 | 立即 (Contact/proxy); 下帧 (配对) |

---

## 8. 内部辅助函数

### 8.1 WakeBody

```csharp
/// <summary>
/// 唤醒 body 所在 island 的全部 body (对齐 Box2D v3 WakeIsland 语义)。
/// 如果 body 已在 AwakeSet → 无操作。
/// 如果 body 在 SleepSet → 迁移整个 island 到 AwakeSet。
/// 如果 body 在 DisabledSet → 无操作。
/// Static body → 无操作。
/// </summary>
private void WakeBody(int entityIndex)
{
    if (IsStaticBody(entityIndex)) return;
    if (IsBodyDisabled(entityIndex)) return;

    var (chunk, row) = EntityStore.Resolve(entityIndex);
    if ((chunk.GetSleepMask(aliveMaskBytes)[row >> 6] & (1UL << (row & 63))) == 0) return; // 未休眠则无操作

    int islandId = BodyCold.GetField<int>(entityIndex, BodyColdFields.IslandId);
    IslandStore.WakeIsland(islandId, ref this);
}
```

### 8.2 DestroyBodyContacts

```csharp
/// <summary>
/// 销毁 body 的全部 Contact。
/// 遍历 body 的 ContactEdge 链表, 逐个 DestroyContact。
/// wakeTouchingBodies: 是否唤醒 Contact 另一端的 body。
/// </summary>
private void DestroyBodyContacts(int entityIndex, bool wakeTouchingBodies)
{
    int contactKey = BodyCold.GetField<int>(entityIndex, BodyColdFields.HeadContactKey);
    while (contactKey != NullIndex)
    {
        int contactId = contactKey >> 1;
        int edgeSide = contactKey & 1;
        ref var contact = ref ContactStore.Get(contactId);
        contactKey = contact.Edges[edgeSide].NextKey;

        if (wakeTouchingBodies)
        {
            int otherIdx = (edgeSide == 0) ? contact.BodyEntityIdxB : contact.BodyEntityIdxA;
            WakeBody(otherIdx);
        }

        ContactStore.DestroyContact(contactId, ref this);
    }
}
```

### 8.3 UpdateBodyMassFromShapes

```csharp
/// <summary>
/// 从 body 所有 Shape 重算质量/质心/惯性。
/// 遍历 Companion ShapeCold.Density + InChunk *Geo_N 计算:
///   1. 各 Shape 质量 = Density × Area
///   2. 总质量 = Σ shape mass
///   3. 质心 = Σ (shape mass × shape centroid) / totalMass
///   4. 惯性 = Σ (shape inertia + shape mass × |centroid - COM|²)
/// 写 PhysMassProps.InvMass/InvInertia + BodyColdData.LocalCenter。
/// </summary>
private void UpdateBodyMassFromShapes(int entityIndex)
{
    FP totalMass = FP.Zero;
    FVector2 weightedCenter = FVector2.Zero;
    FP totalInertia = FP.Zero;

    int slotCount = GetShapeSlotCount(entityIndex);
    for (int s = 0; s < slotCount; s++)
    {
        FP density = GetShapeColdField<FP>(entityIndex, s, ShapeColdFields.Density);
        if (density.RawValue <= 0) continue;

        MassData massData = MassComputation.ComputeShapeMass(entityIndex, s, density, ref this);
        totalMass += massData.Mass;
        weightedCenter += massData.Mass * massData.Center;
        totalInertia += massData.I;
    }

    ref var massProps = ref GetComponent<PhysMassProps>(entityIndex);
    if (totalMass.RawValue > 0)
    {
        FVector2 localCenter = weightedCenter / totalMass;
        massProps.InvMass = FP.One / totalMass;
        massProps.InvInertia = (totalInertia.RawValue > 0) ? FP.One / totalInertia : FP.Zero;
        BodyCold.SetField(entityIndex, BodyColdFields.LocalCenter, localCenter);
    }
    else
    {
        massProps.InvMass = FP.Zero;
        massProps.InvInertia = FP.Zero;
    }
}
```

---

## 9. 新增类型定义

### 9.1 MotionLockFlags

```csharp
/// <summary>
/// 运动锁定标志。对标 Box2D v3 b2MotionLocks (替代旧 SetFixedRotation)。
/// 锁定后对应速度分量在 Setter 和 Solver 中均被归零。
/// </summary>
[Flags]
public enum MotionLockFlags : byte
{
    None         = 0,
    LockLinearX  = 1 << 0,
    LockLinearY  = 1 << 1,
    LockAngularZ = 1 << 2,
}
```

### 9.2 BodyColdFlags 更新

```csharp
[Flags]
public enum BodyColdFlags : byte
{
    None             = 0,
    IsMarked         = 1 << 0,
    EnableSleep      = 1 << 1,
    EnableMoveEvents = 1 << 2,
    IsDisabled       = 1 << 3,   // ★ 新增: Enable/Disable 支持
    // bit 4-7: 保留
}
```

### 9.3 PhysBodyFlags 更新

```csharp
[Flags]
public enum PhysBodyFlags : byte
{
    None              = 0,
    /// <summary>CCD bullet body, 启用连续碰撞检测</summary>
    IsBullet          = 1 << 0,
    /// <summary>
    /// 跳过角速度钳制 (MaxAngularVelocity 限制不生效)。
    /// 仅用于以 body 原点为中心的圆形形状 (如车轮)。
    /// 对应 Box2D v3 b2_allowFastRotation。
    /// </summary>
    AllowFastRotation = 1 << 1,
    /// <summary>
    /// Body 已禁用。冗余存储 (BodyColdFlags.IsDisabled 为权威来源),
    /// 避免 Chunk SIMD 扫描访问 ColdData。
    /// </summary>
    IsDisabled        = 1 << 2,
    // bit 3-7: 保留 (MotionLocks 使用独立字段)
}
```

> **对齐说明**: 权威源为 [BodyArchetype.md](BodyArchetype.md) §PhysBodyFlags。
> `AllowFastRotation` (bit1) 和 `IsDisabled` (bit2) 的位号必须与 BodyArchetype 保持一致。

### 9.4 PhysBodyState 更新

```
PhysBodyState 32B (更新后):
├── HalfW         (FP, 8B)  — MaxExtent width
├── HalfH         (FP, 8B)  — MaxExtent height
├── BodyType      (byte)     — Dynamic(0)/Kinematic(1)/Static(2)
├── Flags         (byte)     — PhysBodyFlags (IsBullet, AllowFastRotation, IsDisabled)
├── MotionLocks   (byte)     — MotionLockFlags (LockLinearX/Y, LockAngularZ) ★ 替代旧 FixedRotation
├── Pad0          (byte)     — 对齐填充
├── Pad1          (int, 4B)  — 对齐填充
└── Pad2          (FP, 8B)   — 对齐至 32B (回收自 SleepTimer, SleepTimer 在 BodyColdData)
```

**注意**: `IsSleeping` 不在 PhysBodyState 中, 由 Payload 区 `SleepMask` (紧跟 AliveMask, word 索引访问) 作为单一来源 (见 M06 设计)。
`SleepTimer` 保留在 `BodyColdData.SleepTime` (island 链表随机遍历场景缓存更友好)。

---

## 10. 关联文档更新清单

| 文档 | 需更新内容 |
|------|-----------|
| [BodyArchetype.md](BodyArchetype.md) | BodyColdFlags 增加 IsDisabled; PhysBodyState 增加 MotionLocks + Flags 更新 |
| [PhysicsWorld.md](PhysicsWorld.md) | 链接本文档; IsLocked 字段; 补充 Runtime API 概览 |
| [SleepWakeLogic.md](../M06/SleepWakeLogic.md) | WakeBody 与 Disable 的交互; Disable 不参与 Sleep 判定 |
| [IslandStore.md](IslandStore.md) | CreateIslandForBody (Enable 恢复); Disable 时 UnlinkBody |
| [BroadPhaseJobs.md](../M02/BroadPhaseJobs.md) | DisabledMask 在 Pre-A SIMD 扫描中的跳过策略 |
| [PhysicsSystemGroup.md](PhysicsSystemGroup.md) | IsLocked 设置时机; PreSolve 回调允许范围 |
| [ContactStore.md](ContactStore.md) | DestroyContact 完整链路 (graph/island 清理) |
| [GatherScatterJobs.md](../M03/GatherScatterJobs.md) | Gather 阶段跳过 Disabled body |
