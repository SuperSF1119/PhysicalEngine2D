# JointLifecycle (关节生命周期)

> 所属模块: [M05 JointConstraints](../Module_05_JointConstraints.md)  
> 目标文件: `Joints/JointLifecycle.cs`, `Core/PhysicsWorld.cs` (部分)  
> 复用参考: `FixedBox2DV3/Dynamics/Joint.cs`, `World.cs`

## 职责

关节的创建、销毁、以及与 body 的双向链表维护。

## 所属关系

- **API 入口**: PhysicsWorld.Create*Joint / DestroyJoint
- **存储**: JointStore (GlobalJointBlock + per-type SideStoreBlock 双分配)
- **关联**: BodyColdData.HeadJointKey / JointCount (body→joint 链表, `jointKey = jointId * 2 + edgeSide`)
- **关联**: GlobalJointBlock.EdgeBodies / EdgeNextKeys (joint→body 与 body→joint 单链表节点)
- **关联**: Island (M06 合并依据)

---

## 1. Body Joint 链表 (GlobalJointBlock 扁平 jointKey 编码)

当前主线使用 `GlobalJointBlock` 桥接 M03A 扁平岛图与 M05 per-type pool:

- `jointId`: `GlobalJointBlock` 的扁平槽位下标。
- `edgeSide`: `0=A`, `1=B`。
- `jointKey`: `jointId * 2 + edgeSide`。
- `BodyColdData.HeadJointKey`: 指向该 body 第一条 joint edge 的 `jointKey`, `-1` 表示空。
- `GlobalJointBlock.EdgeNextKeys[jointKey]`: 同一 body 链表中的下一条 `jointKey`。
- `GlobalJointBlock.EdgeBodies[jointKey]`: 该 edge 对应 body 的 EntityIndex。

`PackedJointRef(type + poolLocalIndex + edgeSide)` 不再用于 body/island 链表; 它只用于 awake 枚举和 per-type 快速分发。

```csharp
// JointStore.GlobalJointBlock:
int* EdgeBodies;      // [jointId*2+0]=bodyA, [jointId*2+1]=bodyB
int* EdgeNextKeys;    // [jointId*2+edge] = next jointKey for that body
int* IslandPrev;      // [jointId]
int* IslandNext;      // [jointId]
int* IslandId;        // [jointId]
int* PoolJointType;   // [jointId] -> JointType
int* PoolLocalIndex;  // [jointId] -> per-type row
```

### body 的链表头

```csharp
// BodyColdData (Infrastructure/BodyArchetype):
public struct BodyColdData
{
    // ... other fields ...
    public int HeadJointKey;  // 第一个关节 edge 的 jointKey = jointId*2+edgeSide, -1 表示空
    public int JointCount;    // body 上的关节总数
}
```

`HeadJointKey` 编码与 Contact key 对齐: `jointKey = jointId * 2 + edgeSide`。`edgeSide=0` 表示此 body 是关节的 A 端, `edgeSide=1` 表示 B 端。

### 跨类型遍历

```csharp
/// <summary>
/// 遍历 body 的所有关节。
/// 先通过 jointKey 取得扁平 jointId, 再由 GlobalJointBlock 路由到 per-type pool。
/// </summary>
var key = bodyCold.HeadJointKey;
while (key != -1)
{
    int jointId = key >> 1;
    int side = key & 1;
    JointType type = (JointType)PoolJointType[jointId];
    int poolLocalIndex = PoolLocalIndex[jointId];
    
    // 处理关节...
    
    key = EdgeNextKeys[jointId * 2 + side];
}
```

---

## 2. 创建关节

```csharp
/// <summary>
/// 创建距离关节。分配 JointStore slot, 初始化 Per-Type SoA 槽位,
/// 将关节插入两端 body 的关节链表, 标记 island dirty。
/// 返回 JointHandle 供后续引用。
/// </summary>
public static JointHandle CreateDistanceJoint(
    ref PhysicsWorld world,
    in DistanceJointDef def);

// 类似: CreateRevoluteJoint, CreatePrismaticJoint, CreateWeldJoint,
//       CreateWheelJoint, CreateMotorJoint, CreateMouseJoint
```

### 创建流程 (Global + Per-Type 双分配)

```
1. 验证 def.BodyIdA, def.BodyIdB 有效
2. 若为普通双 body 关节且 `CollideConnected=false`, 预检 NoCollide 容量:
   - 若 pair 已存在, 可继续创建并复用已有对称槽位
   - 若 pair 不存在, 两端 `NoCollideBodyIds` 都必须有空槽
   - 若任一端四槽已满, 创建失败并返回 `JointHandle.Null` / `NoCollideCapacityExceeded`
   - 失败不得分配 slot、不得写拓扑、不得把 flag 静默改成 `CollideConnected=true`
   - Mouse 为单 body 关节, 跳过该步骤
3. JointStore.AllocateGlobalJointId() → jointId (全局扁平拓扑槽)
4. JointStore.GetPool(type).AllocateOrGrow() → localIndex (类型池内索引)
5. 写入 GlobalJointBlock 路由与拓扑列:
   - EdgeBodies[jointId*2+0/1] = bodyA/bodyB EntityIndex
   - PoolJointType[jointId] = JointType.Distance
   - PoolLocalIndex[jointId] = localIndex
   - IslandPrev/Next/Id[jointId] = NullIndex
6. 填充 Per-Type SoA 配置层:
   - pool.SoA.Lengths[localIndex] = def.Length
   - pool.SoA.LocalAnchorAX/AY[localIndex] = def.LocalAnchorA
   - ... 其余配置字段
7. 填充 Body 缓存层 (从 ECS/BodyCold 初始读取并复制到 Joint SoA; 后续 Prepare 用 BodyMassRevisions 脏刷新):
   - pool.SoA.InvMassA[localIndex] = body A 的 InvMass
   - pool.SoA.InvIA[localIndex] = body A 的 InvInertia
   - pool.SoA.LocalCenterAX/AY[localIndex] = body A 的 LocalCenter
   - pool.SoA.CachedRevA[localIndex] = bodyMassRevisions[entityA]
   - Body B 同理
8. 填充 per-type 公共前缀:
   - pool.BodyHandleA[localIndex] = def.BodyIdA
   - pool.BodyEntityIdxA[localIndex] = def.BodyIdA.Entity.Index
   - pool.Flags[localIndex] = CollideConnected 等标志
   - pool.IslandGraphSlot[localIndex] = jointId
9. 链入 body→joint 链表 (jointKey):
   - EdgeNextKeys[jointId*2+0] = bodyA.HeadJointKey
   - bodyA.HeadJointKey = jointId*2+0
   - bodyA.JointCount++
   - Body B 同理 (jointId*2+1)
10. 链入/合并 Island:
   - 双 body 关节按两个 body 的 IslandId 进行 Union/LinkJoint
   - Mouse 为单 body 关节, A 端为 world/sentinel, 不参与 UnionIslands / NoCollide
11. 若 `CollideConnected=false`, 注册 NoCollide pair:
   - 首条 pair 写入双方 `NoCollideBodyIds` 空槽并建立 refcount
   - 已存在 pair 仅增加 refcount
   - 这里理论上必须成功; 若预检后仍失败, 必须完整回滚前面所有分配和拓扑写入
12. 加入 Awake 密集列表:
   - AwakeJointRefs.Add(PackedJointRef(type, localIndex, 0))
   - AwakeJointGlobalIds.Add(jointId)
   - JointToAwakePos[jointId] = awakeIndex
13. 返回 JointHandle (type=Distance, localIndex, revision, worldIndex)
```

---

## 3. 销毁关节

```csharp
/// <summary>
/// 销毁关节。从两端 body 链表移除, 从图着色移除, 
/// 释放 JointStore slot, 可选产生关节 end 事件。
/// </summary>
public static void DestroyJoint(
    ref PhysicsWorld world,
    JointHandle jointHandle);
```

### 销毁流程 (Global + Per-Type 双释放)

```
1. JointStore.TryResolve(jointHandle) → (type, localIndex) + revision 验证
2. 从 per-type 公共前缀读取 jointId = pool.IslandGraphSlot[localIndex]
3. 从 GlobalJointBlock.EdgeBodies 读取 bodyA/bodyB EntityIndex
4. 从 body A 的关节链表中 unlink jointKey = jointId*2+0:
   - 单链表扫描 HeadJointKey / EdgeNextKeys
   - 找到目标 key 后把前驱 next 指向 EdgeNextKeys[targetKey]
   - bodyA.JointCount--
5. 从 body B 的关节链表中 unlink jointKey = jointId*2+1 (Mouse 只处理 bodyB)
6. 若 `CollideConnected=false`, 注销 NoCollide pair:
   - pair refcount--, 仍大于 0 时保留双方 `NoCollideBodyIds`
   - refcount 归零时从双方 int4 槽位移除对端实体
7. 从 Island 链表中 UnlinkJoint(jointId), 并标记 island dirty (M06 可能分裂)
8. 从 Awake 密集列表按 jointId swap-back 移除:
   - pos = JointToAwakePos[jointId]
   - movedGid = AwakeJointGlobalIds[last]
   - JointToAwakePos[movedGid] = pos
   - JointToAwakePos[jointId] = -1
9. 释放 per-type slot 与 global slot:
   - pool.Free(localIndex)
   - GlobalJointBlock.Free(jointId)
```

---

## 4. CollideConnected / NoCollide 维护

`CollideConnected=false` 的正式语义由 M05 创建/销毁维护, 由 M01/M02 NarrowPhase 消费。Stage A 不再在碰撞过滤阶段遍历 joint 链表; 过滤阶段只检查 `BodyCold.NoCollideBodyIds` 的 int4 fast path。

```csharp
/// <summary>
/// 创建普通双 body 关节前的 no-collide 预检。
/// true 表示 pair 已存在或双方都有空槽; false 表示无法满足 CollideConnected=false。
/// </summary>
[MethodImpl(MethodImplOptions.AggressiveInlining)]
static bool CanRegisterNoCollidePair(SideStoreBlock* bodyCold, ref JointStore jointStore, int entityA, int entityB)
{
    if (JointStore.NoCollidePairExists(ref jointStore, entityA, entityB))
        return true;
    return HasNoCollideSlotOrPeer(bodyCold, entityA, entityB)
        && HasNoCollideSlotOrPeer(bodyCold, entityB, entityA);
}
```

**创建失败策略**:

- `Create*Joint` 保持返回 `JointHandle`; 无法满足 `CollideConnected=false` 时返回 `JointHandle.Null`。
- `TryCreate*Joint` / 诊断 API 可额外返回 `JointCreateFailure.NoCollideCapacityExceeded`, 但不允许用静默成功表达失败。
- 失败路径必须无副作用; 如果实现选择先分配再注册, 注册失败时必须反向回滚 global slot、per-type slot、body 边、island 链和 awake 列表。

**不变式**:

- 任意 live 的普通双 body joint 若 `CollideConnected=false`, 双方 `NoCollideBodyIds` 必须对称包含对端, 且 pair refcount > 0。
- `pool.Flags.CollideConnected` 必须反映用户请求的有效语义; 不得因为容量不足被悄悄改写。
- Mouse Joint 不参与 NoCollide 维护, 也不占用 world/sentinel 端槽位。

**容量策略**: 每个 body 当前只支持 4 个 no-collide peer, 这是 NarrowPhase SIMD fast path 的硬上限。超过上限时创建失败。若未来需要超过 4 个 peer, 必须新增 pair-table fallback 并同步扩展 NarrowPhase 查询, 不能只改创建端。

---

## 4b. Awake Joint 密集列表 (ConstraintPrepare 枚举)

ConstraintPrepare 需要高效枚举所有 awake joint。采用**密集 Awake 列表**方案: JointStore 维护一个线性数组 `AwakeJointRefs`，在 Wake/Sleep/Create/Destroy 时同步维护。

### 数据结构 (PackedJointRef + jointId 并行映射)

```csharp
// JointStore 内成员:
public PackedJointRef* AwakeJointRefs;  // 密集 awake 关节引用数组 (type + poolLocalIndex)
public int* AwakeJointGlobalIds;        // 与 AwakeJointRefs 并行: 第 i 项对应的扁平 jointId
public int* JointToAwakePos;            // jointId → awakeList 位置 (-1 = sleeping)
public int   AwakeCount;               // 当前 awake 关节数
public int   AwakeCapacity;            // awakeList 容量
```

### 维护操作 (以 jointId 为主键)

```
Wake Joint (island wake 时批量唤醒):
  ref = PackedJointRef(type, poolLocalIndex, 0)
  if JointToAwakePos[jointId] == -1:
    JointToAwakePos[jointId] = AwakeCount
    AwakeJointRefs[AwakeCount] = ref
    AwakeJointGlobalIds[AwakeCount] = jointId
    AwakeCount++

Sleep Joint (island sleep 时批量休眠):
  pos = JointToAwakePos[jointId]
  if pos != -1:
    lastRef = AwakeJointRefs[AwakeCount - 1]
    lastGid = AwakeJointGlobalIds[AwakeCount - 1]
    AwakeJointRefs[pos] = lastRef
    AwakeJointGlobalIds[pos] = lastGid
    JointToAwakePos[lastGid] = pos
    JointToAwakePos[jointId] = -1
    AwakeCount--

Create Joint (新建关节, 默认 awake):
  → Wake Joint 同逻辑

Destroy Joint (销毁前从 awake 列表移除):
  → Sleep Joint 同逻辑 (swap-back)
```

### 枚举 (ConstraintPrepare Phase 4-5 使用)

```csharp
// O(AwakeCount) 纯线性遍历, 每个 ref 携带 type + poolLocalIndex
for (int i = 0; i < jointStore.AwakeCount; i++)
{
    PackedJointRef ref = jointStore.AwakeJointRefs[i];
    JointType type = ref.Type;
    int poolLocalIndex = ref.PoolLocalIndex;
    // Phase 4: AssignJointColor
    // Phase 5: PrepareJoint (type dispatch + Body 缓存刷新)
}
```

### 性能

| 指标 | 值 |
|------|-----|
| 枚举全部 awake joint | O(AwakeCount), 纯线性, L1 友好 |
| Wake/Sleep 单个 joint | O(1), swap-back |
| 额外内存 | 4B (AwakeJointRefs) + 4B (AwakeJointGlobalIds) + 4B (JointToAwakePos) = 12B/joint |
| 100 joints | ~1.2KB 额外内存 |

---

## 5. 关节查询 API

```csharp
/// <summary>获取关节类型</summary>
public static JointType GetJointType(ref PhysicsWorld world, JointHandle handle);

/// <summary>获取关节连接的 body A</summary>
public static BodyHandle GetJointBodyA(ref PhysicsWorld world, JointHandle handle);

/// <summary>获取关节连接的 body B</summary>
public static BodyHandle GetJointBodyB(ref PhysicsWorld world, JointHandle handle);

/// <summary>
/// 解析句柄得到 (JointType, poolLocalIndex) 后，从对应 Per-Type <c>SideStoreBlock</c> SoA 读取该槽位
/// （或提供按类型分派的只读访问器；不再返回统一 JointSim AoS）。
/// </summary>
public static bool TryGetJointPoolSlot(
    ref PhysicsWorld world,
    JointHandle handle,
    out JointType type,
    out int poolLocalIndex);

/// <summary>获取关节当前的反作用力 (从冲量 / h 反推)</summary>
public static FVector2 GetJointForce(ref PhysicsWorld world, JointHandle handle);

/// <summary>获取关节当前的反作用扭矩</summary>
public static FP GetJointTorque(ref PhysicsWorld world, JointHandle handle);
```
