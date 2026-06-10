# JointStore (关节存储 — Per-Type Pool 架构)

> 所属: Infrastructure  
> 目标文件: `Stores/JointStore.cs`  
> 字段贡献模块: M05 (Joint types + solve data), M03 (ConstraintGraph 着色), M06 (Island 链表)  
> 架构: **GlobalJointBlock + Per-Type Pool** (M03A/M06 使用扁平 jointId; M05 求解数据进入 7 种关节类型独立 SoA 池, 取代 JointUnion)  
> 状态: 已细化

## 职责

7 种关节类型的数据存储与管理。M03A/M06 岛图通过 `GlobalJointBlock` 使用扁平 `jointId` / `jointKey = jointId * 2 + edgeIndex`; M05 求解通过 `PoolJointType + PoolLocalIndex` 路由到每种类型独立 Pool + 全 SoA 布局, 支持 SIMD 4-wide 求解。关节内**缓存求解所需的 Body 常量** (InvMass/InvI/LocalCenter, Revision 脏检查), Transform 统一由 **BodySimSoA** 提供 (Gather 阶段从 ECS 批量复制)。Prepare + Solve 阶段**完全不碰 ECS Chunk**, 所有数据来源为 Joint 本地 SoA + BodySimSoA + BodyStateSoA。

---

## 架构决策: Per-Type Pool (取代 JointUnion)

### 问题

原 JointUnion 方案将 7 种关节在 `[StructLayout(Explicit)]` union 中重叠存储, 大小等于最大类型 (~320B)。DistanceJoint (120B) 浪费 200B/slot, 且 union 内字段含义随类型不同, 无法 SoA 拆分, 无法 SIMD 批处理。

### 方案

每种关节类型拥有独立的 **JointPool**, 内部全 SoA 布局:

- **零内存浪费**: 每种类型按实际大小存储
- **同类型 SoA 连续**: 可 SIMD 4-wide 批处理
- **消除 type switch**: 每种类型独立 Prepare/Solve 函数, 编译时类型已知
- **ConstraintGraph 按类型分组**: 每色内 per-type 索引数组, 线性遍历无分支
- **Body 数据本地化**: 常量 Body 数据 (InvMass/InvI/LocalCenter) 缓存在 Joint SoA 中; Transform 由 BodySimSoA 统一提供 (Gather 批量复制)。Prepare + Solve 只触碰 Joint 本地 SoA + BodySimSoA + BodyStateSoA, 完全消除 ECS 随机读取

### GlobalJointBlock 桥接层

当前实现使用 `GlobalJointBlock` 解决 M03A 扁平岛图与 M05 per-type Pool 的索引模型差异:

- `jointId`: `GlobalJointBlock` 的扁平槽位下标, 与 `IslandStore.HeadJoint/TailJoint`、`IslandPrev/Next/Id` 一致。
- `jointKey`: body 边链表 key, 编码为 `jointId * 2 + edgeIndex`, 与 Contact 的 key 规则对称。
- `EdgeBodies[jointId * 2 + edge]`: DFS / Split 遍历读取对端 body。
- `EdgeNextKeys[jointId * 2 + edge]`: `BodyColdData.HeadJointKey` 链表 next。
- `PoolJointType[jointId] + PoolLocalIndex[jointId]`: 从扁平 island/body 链表路由到具体 per-type SoA。
- `AwakeJointGlobalIds[i]`: awake 密集列表第 i 项对应的扁平 `jointId`; `JointToAwakePos[jointId]` 负责 swap-back 映射。

### 跨类型引用: PackedJointRef

```csharp
/// <summary>
/// 跨类型关节引用。4B 紧凑编码, 用于 awake 枚举和 per-type 路由。
/// body→joint 链表和 Island joint 链表使用 GlobalJointBlock 的扁平 jointId / jointKey。
/// 编码: JointType (3 bit) + PoolLocalIndex (21 bit) + EdgeSide (1 bit, 仅链表用) + Reserved (7 bit)。
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public readonly struct PackedJointRef
{
    public readonly int Packed;

    /// <summary>关节类型 (JointType 枚举)</summary>
    public JointType Type         => (JointType)((Packed >> 24) & 0x7);

    /// <summary>类型池内的本地索引</summary>
    public int PoolLocalIndex     => (Packed >> 1) & 0x7FFFFF;

    /// <summary>链表边侧 (0=A 端, 1=B 端), 仅 body→joint 链表使用</summary>
    public int EdgeSide           => Packed & 1;

    /// <summary>构造 PackedJointRef</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public PackedJointRef(JointType type, int localIndex, int edgeSide)
    {
        Packed = ((int)type << 24) | ((localIndex & 0x7FFFFF) << 1) | (edgeSide & 1);
    }

    /// <summary>无效引用 (NullIndex)</summary>
    public static readonly PackedJointRef Null = new PackedJointRef(-1);

    /// <summary>是否为无效引用</summary>
    public bool IsNull => Packed == -1;
}
```

---

## Per-Type SideStoreBlock 池结构

> **架构变更**: 每个关节类型池的全部 SoA 字段 (公共前缀 + Per-Type 关节数据) 统一存储在一个 `SideStoreBlock` (FreeList 模式) 中。  
> `Revisions`, `FreeListNext`, `Count`, `Capacity`, `FreeHead` 由 Block 自动管理。  
> 每种关节类型的 SideStoreSchema 定义其全部 SoA 字段的元素大小列表, Block 自动布局 Header + FreeList + Revision + 全部 SoA 数组。  
> 详见: [SideStoreBlock](../../../../.cursor/plans/custom-archetype-ecs-details/20-SideStoreBlock.md)

每种关节类型一个 `SideStoreBlock` 实例。类型字段由该类型的字段常量定义 (如 `DistanceJointFields`) 描述。

```csharp
/// <summary>
/// 单一类型的关节池。全部 SoA 字段由 SideStoreBlock 统一管理。
/// 公共前缀字段 (BodyHandle, BodyEntityIdx, Flags, IslandGraphSlot)
/// 和关节特有数据均通过 Block.GetArrayRaw(fieldIndex) 访问。
/// Block 自动提供 FreeList + Revision 槽位管理。
/// </summary>
public unsafe struct JointStore
{
    public SideStoreBlock DistancePool;
    public SideStoreBlock RevolutePool;
    public SideStoreBlock PrismaticPool;
    public SideStoreBlock WeldPool;
    public SideStoreBlock WheelPool;
    public SideStoreBlock MotorPool;
    public SideStoreBlock MousePool;

    // === 字段通过 pool.GetArrayRaw 访问 (以下为字段索引常量) ===
    // 共性元数据 SoA:
    //   BodyHandleA / BodyHandleB      // 8B/slot
    //   BodyEntityIdxA / BodyEntityIdxB// 4B/slot
    //   Flags                          // 4B/slot
    //   IslandGraphSlot                // 4B/slot, 指向 GlobalJointBlock 的 jointId

    // Per-Type 关节特有数据 (字段索引由 T 定义, 如 DistanceJointFields):
    //   Block.GetArray<long>(Fields.Lengths)              // 8B/slot
    //   ...

    // 分配管理由 Block 自动提供:
    //   Block.Count      — 已分配数
    //   Block.Capacity   — 总容量
    //   Block.Allocate() — 从 FreeList 弹出
    //   Block.Free(idx)  — 归还 FreeList + Revision++
    //   Block.IsValid(idx, rev) — 悬空引用检测
}
```

---

## JointStore 顶层结构

```csharp
/// <summary>
/// 关节存储。GlobalJointBlock + 7 种关节类型独立 Pool + 统一 Awake 密集列表。
/// GlobalJointBlock 提供扁平 jointId 岛图/边链表; Pool 提供 per-type 求解 SoA。
/// </summary>
public unsafe struct JointStore
{
    // === 全局扁平 jointId 桥接层 (M03A/M06 消费) ===
    public SideStoreBlock GlobalJointBlock;

    // === 7 种类型的独立 Pool ===
    public SideStoreBlock DistancePool;
    public SideStoreBlock RevolutePool;
    public SideStoreBlock PrismaticPool;
    public SideStoreBlock WeldPool;
    public SideStoreBlock WheelPool;
    public SideStoreBlock MotorPool;
    public SideStoreBlock MousePool;

    // === 统一 Awake Joint 密集列表 (全类型, ConstraintPrepare 枚举) ===
    public PackedJointRef* AwakeJointRefs;   // 密集 awake 关节引用数组
    public int* AwakeJointGlobalIds;         // 与 AwakeJointRefs 并行: awake 项对应的扁平 jointId
    public int* JointToAwakePos;             // jointId → awakeList 位置 (-1 = sleeping)
    public int AwakeCount;                   // 当前 awake 关节数
    public int AwakeCapacity;                // awakeList 容量

    // === Body Mass Revision (脏检查, Joint 缓存刷新) ===
    public ushort* BodyMassRevisions;        // per-body mass revision 计数器
    //   存储在 JointStore 或 PhysicsWorld 中, Shape 增删/质量重算时自增。
    //   Joint 缓存 Body 数据时记录 revision, Prepare 时比较决定是否刷新。
}
```

---

## Body 数据缓存策略

### 原则

Joint 内**存储所有求解所需的 Body 数据**, 而非仅持有指针/索引。Solve 阶段只接触 Joint 本地 SoA + BodyStateSoA (速度)。

### 数据分类

| Body 数据 | 变化频率 | 存储位置 | 更新策略 |
|----------|---------|---------|---------|
| InvMass / InvInertia | 极少变 (Shape 增删) | **Joint SoA (缓存)** | Revision 脏检查, 命中时刷新 |
| LocalCenterX / LocalCenterY | 极少变 (Shape 增删) | **Joint SoA (缓存)** | 同上 |
| PhysTransform (Pos/Rot) | 每帧变 | **BodySimSoA (Gather 阶段批量复制)** | Gather 从 ECS 写入 BodySimSoA.PosX/PosY/RotC/RotS |
| AnchorA / AnchorB (世界锚点) | 每帧变 (Transform 变) | **Joint SoA (Prepare 计算)** | Prepare 从 **BodySimSoA** 读 Transform 计算世界锚点 |
| Softness 参数 | 每帧 (依赖子步时间) | **Joint SoA (Prepare 计算)** | Prepare 每帧计算写入 |
| BodySoAIndex A/B | 每帧 (Gather 后确定) | **Joint SoA (Prepare 写入)** | Prepare 从 EntityToSim 映射表写入 |
| LinVel / AngVel (速度) | 每子步变 | **BodyStateSoA (共享)** | Solve 通过 BodySoAIndex Gather/Scatter |

> **关键设计**: PhysTransform 不在 Joint SoA 中缓存, 而是统一存入 BodySimSoA (Gather 阶段从 ECS 批量复制)。Joint Prepare 通过 BodySoAIndex 从 BodySimSoA 密集索引读取, 无需 ECS Chunk 随机访问。这使得 Joint Prepare 阶段 **完全不碰 ECS**, 所有数据来源为 Joint 本地 SoA + BodySimSoA。

### Revision 脏检查

```csharp
/// <summary>
/// Prepare 阶段检查 Body 质量数据是否变化。
/// 仅当 Body 的 MassRevision 与 Joint 缓存的 CachedRevision 不同时刷新。
/// Shape 增删/质量重算时 BodyMassRevisions[entityIdx]++。
/// 
/// 典型命中率: >99% (质量极少变), 仅需 2 次 ushort 比较/joint。
/// 未命中时从 ECS 读取 PhysMassProps + BodyColdData.LocalCenter (一次性)。
/// </summary>
[MethodImpl(MethodImplOptions.AggressiveInlining)]
static void RefreshCachedBodyData(
    ref SideStoreBlock pool, int poolLocalIndex,
    ushort* bodyMassRevisions,
    /* ECS access for mass/center */)
{
    int* entityAArray = (int*)pool.GetArrayRaw(JointPoolCommonFields.BodyEntityIdxA);
    int entityA = entityAArray[poolLocalIndex];
    ushort currentRevA = bodyMassRevisions[entityA];
    if (currentRevA != cachedRevA[poolLocalIndex])
    {
        // 刷新 Body A 的缓存数据
        invMassA[poolLocalIndex] = ReadInvMass(entityA);
        invIA[poolLocalIndex]    = ReadInvInertia(entityA);
        localCenterAX[poolLocalIndex] = ReadLocalCenterX(entityA);
        localCenterAY[poolLocalIndex] = ReadLocalCenterY(entityA);
        cachedRevA[poolLocalIndex] = currentRevA;
    }
    // Body B 同理
}
```

---

## Per-Type SoA 数据结构 (以 DistanceJoint 为例)

每种关节类型定义独立的 SoA 容器。详细字段定义见 [JointTypes.md](../M05/JointTypes.md)。

```csharp
/// <summary>
/// 距离关节 Per-Type SoA 容器。
/// 所有字段为指针数组, 第 i 个元素对应 PoolLocalIndex = i 的距离关节。
/// 全 SoA 布局支持 SIMD 4-wide 批量 Prepare/Solve。
/// </summary>
public unsafe struct DistanceJointSoA
{
    // ═══════════ 配置 (创建时写入, 运行时可修改) ═══════════
    public long* Lengths;          // 目标距离 (Q31.32)
    public long* MinLengths;       // 距离下限
    public long* MaxLengths;       // 距离上限
    public long* HertzValues;      // 弹簧频率
    public long* DampingRatios;    // 弹簧阻尼
    public byte* EnableSpring;     // 弹簧开关
    public byte* EnableLimit;      // 限制开关

    // ═══════════ 缓存 Body 数据 (创建时复制, Revision 脏刷新) ═══════════
    public long* InvMassA;         // body A 逆质量 (Q31.32)
    public long* InvMassB;
    public long* InvIA;            // body A 逆惯性 (Q31.32)
    public long* InvIB;
    public long* LocalCenterAX;    // body A 局部质心 X (Q31.32)
    public long* LocalCenterAY;
    public long* LocalCenterBX;
    public long* LocalCenterBY;
    public ushort* CachedRevA;     // 缓存时的 body A mass revision
    public ushort* CachedRevB;

    // ═══════════ Prepare 计算 (每帧写入) ═══════════
    public long* AnchorAX;         // 世界锚点 A.X
    public long* AnchorAY;
    public long* AnchorBX;
    public long* AnchorBY;
    public long* DeltaX;           // 分离向量 X (anchorB - anchorA 归一化)
    public long* DeltaY;
    public long* DeltaCenterX;     // 质心差 X (centerB - centerA)
    public long* DeltaCenterY;
    public long* AxialMass;        // 轴向有效质量
    public long* SoftBias;         // Softness.BiasRate × separation
    public long* SoftMassScale;    // Softness.MassScale
    public long* SoftImpulseScale; // Softness.ImpulseScale
    public int*  BodySoAIdxA;      // BodyStateSoA 索引 (Solve 时 Gather/Scatter 速度)
    public int*  BodySoAIdxB;

    // ═══════════ 冲量 (Solve 读写, 跨帧暖启动) ═══════════
    public long* Impulses;         // 距离约束累积冲量
    public long* LowerImpulses;    // 下限冲量
    public long* UpperImpulses;    // 上限冲量
}
```

其他 6 种类型 (RevoluteJointSoA, PrismaticJointSoA, WeldJointSoA, WheelJointSoA, MotorJointSoA, MouseJointSoA) 遵循相同的 4 层 SoA 模式: **配置 → 缓存 Body → Prepare 计算 → 冲量**。Body 缓存字段 (InvMass/InvI/LocalCenter/CachedRev) 8 种类型完全相同。

---

## Stage B SIMD 4-Wide 求解 (Deferred)

### 按类型分组 (ConstraintGraph 集成)

M05 Stage A 正式定义为 `JointConstraintFPW4` 只服务 WarmStart, Solve 保持 per-color scalar。以下 per-type 索引数组是 Stage B 的后续优化接口, 目标是消除 Solve 时的 type switch:

```csharp
/// <summary>
/// 单个图着色颜色中的关节数据。
/// 关节按类型分组存储, 每种类型的索引连续排列。
/// Stage B Solve 时按类型依次批量处理, 无 type switch。
/// </summary>
public struct GraphColorJoints
{
    /// <summary>每种类型在 PoolIndices 中的起始偏移 [JointType.Count + 1]</summary>
    public fixed int TypeStartOffsets[8];
    
    /// <summary>紧凑池内索引数组 (按类型分段: [Distance...][Revolute...][...])</summary>
    public NativeList<int> PoolIndices;
    
    /// <summary>获取某类型在此颜色中的索引范围</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void GetTypeRange(JointType type, out int start, out int count)
    {
        start = TypeStartOffsets[(int)type];
        count = TypeStartOffsets[(int)type + 1] - start;
    }
}
```

### 求解循环

```
Per Color:
  // Contact SIMD (已有, M03)
  SolveContactConstraintsFPW4(...)

  // Stage A: Joint scalar work items
  SolveJointWorkItemsScalar(...)

  // Stage B: Joint Per-Type SIMD Batch
  color.GetTypeRange(JointType.Distance, out start, out count);
  SolveDistanceJoints4Wide(distancePool, &poolIndices[start], count, bodyState);

  color.GetTypeRange(JointType.Revolute, out start, out count);
  SolveRevoluteJoints4Wide(revolutePool, &poolIndices[start], count, bodyState);

  // ... 其余 5 种类型 ...
```

### Stage B SIMD 适配分类

| 类型 | DOF | 分支 | SIMD 策略 |
|------|-----|------|----------|
| Distance | 1 | EnableSpring + EnableLimit | FPW4 + `math.select` |
| Weld | 3 (2 linear + 1 angular) | 无 | FPW4 直接 |
| Motor | 3 (2 linear + 1 angular) | 无 | FPW4 直接 |
| Mouse | 2 (linear) | 无 (单 body, 硬约束) | FPW4 直接 |
| Revolute | 2+1+2 | EnableLimit + EnableMotor | FPW4 + `math.select` 掩码 |
| Prismatic | 2+1+2 | EnableLimit + EnableMotor | FPW4 + `math.select` 掩码 |
| Wheel | 1+1+1 | Spring + Motor | FPW4 + `math.select` 掩码 |

### Stage B 性能预估 (100 joints, 4 sub-steps, 8 colors)

| 指标 | 标量 (旧 JointUnion) | Per-Type SIMD | 加速比 |
|------|---------------------|--------------|--------|
| Prepare | ~25K cycles | ~18K cycles | 1.4x |
| Solve per sub-step | ~15K cycles | ~6-8K cycles | ~2x |
| 总计 per frame | ~85K cycles (~28μs) | ~45K cycles (~15μs) | **~1.9x** |

> Stage B 完整方案见 [../M05/JointSolveSIMD_StageB.md](../M05/JointSolveSIMD_StageB.md)。当前 JointStore 只需保证 per-type SoA、PoolJointType/PoolLocalIndex 路由与 AwakeJointRefs 能支持后续构建分组。

---

## Awake Joint 密集列表

统一管理所有类型的 awake 关节, ConstraintPrepare 高效枚举。

```csharp
// JointStore 成员:

/// <summary>密集 awake 关节引用数组 (全类型统一)</summary>
public PackedJointRef* AwakeJointRefs;

/// <summary>
/// 全局映射: 从 PackedJointRef.Packed (去掉 EdgeSide) → awakeList 位置。
/// -1 = sleeping。使用 NativeHashMap 或编码后的扁平数组。
/// </summary>
public int* JointToAwakePos;

/// <summary>当前 awake 关节数</summary>
public int AwakeCount;
```

### 维护操作

```
Wake Joint (island wake 时):
  ref = PackedJointRef(type, poolLocalIndex, 0)
  JointToAwakePos[EncodeKey(ref)] = AwakeCount
  AwakeJointRefs[AwakeCount] = ref
  AwakeCount++

Sleep Joint (island sleep 时):
  pos = JointToAwakePos[EncodeKey(ref)]
  // swap-back 移除
  lastRef = AwakeJointRefs[AwakeCount - 1]
  AwakeJointRefs[pos] = lastRef
  JointToAwakePos[EncodeKey(lastRef)] = pos
  JointToAwakePos[EncodeKey(ref)] = -1
  AwakeCount--

Create Joint (新建, 默认 awake):
  → Wake Joint 同逻辑

Destroy Joint (销毁前):
  → Sleep Joint 同逻辑 (swap-back)
```

### 枚举 (ConstraintPrepare Phase 4-5)

```csharp
for (int i = 0; i < jointStore.AwakeCount; i++)
{
    PackedJointRef ref = jointStore.AwakeJointRefs[i];
    JointType type = ref.Type;
    int poolLocalIndex = ref.PoolLocalIndex;
    
    // Phase 4: AssignColor
    // Phase 5: PrepareJoint (type dispatch, 从 BodySimSoA 读 Transform, 刷新缓存, 计算锚点)
}
```

---

## Allocate / Free / Resolve 接口

```csharp
/// <summary>
/// 从指定类型的 Pool 中分配一个 slot。
/// 优先从 free list 复用, 否则扩容。Revision++。
/// </summary>
[MethodImpl(MethodImplOptions.AggressiveInlining)]
public int Allocate(JointType type)
{
    // 根据 type 获取对应 Pool, 从 FreeHead 弹出或扩容
    // 初始化元数据字段 (BodyHandle, Edges, Island, Graph = NullIndex)
    // Revision[slot]++
    // Count++
    // 返回 PoolLocalIndex
}

/// <summary>
/// 释放指定类型 Pool 中的 slot。
/// 加入 free list, Revision++, 从 AwakeJointRefs 移除。
/// </summary>
public void Free(JointType type, int localIndex)
{
    // 从 Awake 列表移除 (swap-back)
    // FreeListNext[localIndex] = Pool.FreeHead
    // Pool.FreeHead = localIndex
    // Revision[localIndex]++
    // Count--
}

/// <summary>
/// 验证 JointHandle 有效性并返回 PoolLocalIndex。
/// 比较 handle.Revision 与 Pool.Revisions[localIndex]。
/// </summary>
[MethodImpl(MethodImplOptions.AggressiveInlining)]
public bool TryResolve(JointHandle handle, out JointType type, out int localIndex)
{
    type = handle.Type;
    localIndex = handle.PoolLocalIndex;
    var pool = GetPoolMetaByType(type);
    return localIndex < pool.Capacity 
        && pool.Revisions[localIndex] == handle.Revision;
}
```

---

## 内存预算

### 每 slot 共性元数据

| 字段 | 大小 |
|------|------|
| BodyHandleA/B | 16B |
| BodyEntityIdxA/B | 8B |
| Flags | 1B |
| JointEdge A/B | 32B |
| Island (Id, Set, Prev, Next) | 16B |
| Graph (Color, Local) | 8B |
| Revision + FreeListNext | 6B |
| **共性合计** | **87B/slot** |

### Per-Type 关节数据 (SoA, 含缓存 Body 数据)

| 类型 | 配置 | 缓存 Body | Prepare | 冲量 | 合计/slot |
|------|------|----------|---------|------|----------|
| Distance | 56B | 68B | 112B | 24B | **~260B** |
| Revolute | 56B | 68B | 144B | 40B | **~308B** |
| Prismatic | 72B | 68B | 144B | 40B | **~324B** |
| Weld | 40B | 68B | 144B | 24B | **~276B** |
| Wheel | 64B | 68B | 128B | 32B | **~292B** |
| Motor | 40B | 68B | 112B | 24B | **~244B** |
| Mouse | 32B | 36B | 80B | 16B | **~164B** |

注: Mouse Joint 仅 body B 参与, 缓存 Body 数据减半。

### 典型场景内存对比

```
场景: 50 Distance + 30 Revolute + 20 Weld = 100 joints

Per-Type Pool (新方案):
  共性: 100 × 87B = 8,700B
  Distance: 50 × 260B = 13,000B
  Revolute: 30 × 308B = 9,240B
  Weld: 20 × 276B = 5,520B
  Awake list: 100 × 8B = 800B
  ──────────────────────────────
  Total: ~37.3 KB

JointUnion (旧方案):
  共性: 100 × 87B = 8,700B
  JointSim (含 Union ~400B): 100 × 400B = 40,000B
  Awake list: 100 × 8B = 800B
  ──────────────────────────────
  Total: ~49.5 KB

节省: ~12.2 KB (−25%)
```

### 1000 joints 场景

```
Per-Type (500D + 300R + 200W):
  共性: 87 KB + Distance: 130 KB + Revolute: 92 KB + Weld: 55 KB + Awake: 8 KB
  Total: ~372 KB

JointUnion:
  共性: 87 KB + JointSim: 400 KB + Awake: 8 KB
  Total: ~495 KB

节省: ~123 KB (−25%)
```

---

## 与其他模块的接口

### M03 ConstraintGraph

- GraphColor.JointWorkItems: M05 Stage A per-color scalar Solve
- GraphColor.GraphColorJoints: Stage B per-type 索引分组 (TypeStartOffsets + PoolIndices)
- AssignJointColor(): 通过 `GlobalJointBlock.EdgeBodies` / per-type 公共前缀读取 BodyEntityIdxA/B → 查 BitSet → 分配颜色；Mouse 只占 bodyB
- 详见 [ConstraintGraph.md](../M03/ConstraintGraph.md)

### M06 Island

- Island joint 双向链表: `IslandStore.HeadJoint / TailJoint` 使用扁平 `jointId` (int)
- `GlobalJointBlock.IslandId/IslandPrev/IslandNext`: 以 `jointId` 为下标的全局 SoA
- `GlobalJointBlock.EdgeBodies/EdgeNextKeys`: 以 `jointKey = jointId * 2 + edgeIndex` 为下标的 body 边链表 SoA
- Wake/Sleep 或每帧重建时同步维护 `AwakeJointRefs`、`AwakeJointGlobalIds`、`JointToAwakePos`
- 详见 [IslandGraph.md](../M06/IslandGraph.md)

### M05 JointLifecycle

- body→joint 链表: `BodyColdData.HeadJointKey` 使用 `jointKey = jointId * 2 + edgeIndex`
- 分配时同时申请 `GlobalJointBlock` 扁平 `jointId` 和对应 per-type PoolLocalIndex, 并写入 `PoolJointType/PoolLocalIndex`
- 释放时同时移除 body 边链表、island 链表、awake 密集表, 再释放 per-type slot 和 global slot
- 详见 [JointLifecycle.md](../M05/JointLifecycle.md)

### HandleTypes

- JointHandle: 增加 TypeTag (3 bit) 编码 JointType
- Resolve: 从 handle 提取 type → 定位 Pool → 验证 revision
- 详见 [HandleTypes.md](HandleTypes.md)
