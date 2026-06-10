# PhysicsWorld (物理世界)

> 所属: Infrastructure  
> 目标文件: `Core/PhysicsWorld.cs`  
> 复用参考: `FixedBox2DV3/Dynamics/World.cs` (class, ~5000行)

## 职责

物理世界全局单例。持有所有 Store 引用、全局设置、回调注册、以及公共 API 入口。

**设计原则**: PhysicsWorld 本身是一个 **unsafe struct**, 不是 MonoBehaviour。由 EcsSystem 在初始化时创建, 存储在 Singleton ECS 组件中。

---

## 1. PhysicsWorld struct 完整字段定义

```csharp
/// <summary>
/// 物理世界全局容器。unsafe struct, 零 GC, Burst 兼容。
/// 持有所有 Store 引用、全局设置、回调注册。
/// 由 PhysicsWorldSystem.OnCreate 调用 PhysicsWorld.Create 创建,
/// 存储在 ECS Singleton 组件中, 各 System 通过 ref 访问。
/// </summary>
public unsafe struct PhysicsWorld : IDisposable
{
    // ════════════════════════════════════════════════════════════════════
    //  Memory Backend (ECS 统一内存后端)
    // ════════════════════════════════════════════════════════════════════

    /// <summary>
    /// 统一内存分配器。管理 16KB Body Chunk + 可变大小 Companion/SideStoreBlock。
    /// 所有 SideStoreBlock 的 Allocate/EnsureCapacity/Dispose 最终通过此分配器完成。
    /// </summary>
    public ChunkAllocator ChunkAllocator;

    /// <summary>
    /// ECS 世界。管理 Body Archetype + Companion Chunk + Entity 生命周期。
    /// CreateBody/DestroyBody 通过此访问 ECS 层。
    /// </summary>
    public EcsWorld EcsWorld;

    // ════════════════════════════════════════════════════════════════════
    //  SideStore Schemas (静态, 全生命周期不变, 对标 Archetype 注册)
    // ════════════════════════════════════════════════════════════════════

    /// <summary>ContactStore SoA 字段布局 (13+ 字段)</summary>
    public SideStoreSchema ContactSchema;

    /// <summary>IslandStore SoA 字段布局 (1 字段: Island 64B struct)</summary>
    public SideStoreSchema IslandSchema;

    /// <summary>BodyColdData SoA 字段布局 (12+ 字段, IndexMapped 模式)</summary>
    public SideStoreSchema BodyColdSchema;

    /// <summary>CellTrackerStore SoA 字段布局 (3 字段)</summary>
    public SideStoreSchema CellTrackerSchema;

    /// <summary>SensorStore SoA 字段布局 (双缓冲 Overlap + Visitor, FreeList 模式)</summary>
    public SideStoreSchema SensorSchema;

    /// <summary>7 种关节类型各自的 SoA 字段布局 (共性元数据 + Per-Type 特有字段)</summary>
    public SideStoreSchema DistanceJointSchema;
    public SideStoreSchema RevoluteJointSchema;
    public SideStoreSchema PrismaticJointSchema;
    public SideStoreSchema WeldJointSchema;
    public SideStoreSchema WheelJointSchema;
    public SideStoreSchema MotorJointSchema;
    public SideStoreSchema MouseJointSchema;

    /// <summary>BodyStateSoA 字段布局 (Transient 模式, 速度+delta, 56B/body)</summary>
    public SideStoreSchema BodyStateSchema;

    /// <summary>BodySimSoA 字段布局 (Transient 模式, 质量/阻尼/力/标志, 102B/body)</summary>
    public SideStoreSchema BodySimSchema;

    // ════════════════════════════════════════════════════════════════════
    //  SideStore Layer (SideStoreBlock 管理全部 SoA + 槽位分配)
    // ════════════════════════════════════════════════════════════════════

    /// <summary>
    /// 接触存储 (FreeList 模式)。NarrowPhase 创建/更新, Solver 读取, Island 链接。
    /// 内含 SideStoreBlock + ContactMap (NativeHashMap)。
    /// </summary>
    public ContactStore ContactStore;

    /// <summary>
    /// 关节存储 (7 × FreeList 模式 Pool)。Per-Type SoA + 统一 AwakeJointRefs 密集列表。
    /// </summary>
    public JointStore JointStore;

    /// <summary>
    /// 岛屿存储 (FreeList 模式)。管理 Island 分配/合并/分裂/休眠。
    /// 内含 SideStoreBlock + AwakeIslands 列表 + DirtyIslandIds。
    /// </summary>
    public IslandStore IslandStore;

    /// <summary>
    /// per-Shape Cell 跟踪 (FreeList 模式)。BVH proxy 管理。
    /// </summary>
    public CellTrackerStore CellTracker;

    /// <summary>
    /// 传感器存储 (FreeList 模式)。每个 Sensor shape 一个槽位。
    /// 双缓冲 Overlap 数组 + 排序 merge 检测 Begin/End 事件。
    /// 详见: [SensorStore.md](SensorStore.md)
    /// </summary>
    public SensorStore SensorStore;

    /// <summary>
    /// Body 冷数据 (IndexMapped 模式, 按 EntityIndex 直接索引)。
    /// Island 链表 + 边链表头 + LocalCenter + Sleep + UserData。
    /// </summary>
    public SideStoreBlock BodyCold;

    /// <summary>
    /// per-body Mass Revision 计数器。Shape 增删/质量重算时自增。
    /// Joint 缓存 Body 数据时记录 revision, Prepare 时比较决定是否刷新。
    /// 按 EntityIndex 索引, 与 BodyCold 容量同步。
    /// [MaxEntityCapacity], 通过 ChunkAllocator.AllocateCompanion 分配。
    /// </summary>
    [NativeDisableUnsafePtrRestriction]
    public ushort* BodyMassRevisions;

    // ════════════════════════════════════════════════════════════════════
    //  BroadPhase Layer
    // ════════════════════════════════════════════════════════════════════

    /// <summary>
    /// Grid + per-Cell 双树 BVH (Static + Dynamic)。
    /// BroadPhase Pre-A 增量更新, Phase B per-Cell NarrowPhase 查询。
    /// </summary>
    public PerCellBVHArray BroadPhase;

    // ════════════════════════════════════════════════════════════════════
    //  Transient Layer (帧间瞬态, SideStoreBlock Transient 模式)
    // ════════════════════════════════════════════════════════════════════

    /// <summary>
    /// Solver 瞬态 body 状态 (Transient 模式)。
    /// 每帧 Reset + Gather 填充。存储速度 + delta + 约束相关数据, 56B/body。
    /// SimIndex 0 为哨兵 (全零, Static body 引用此处)。
    /// </summary>
    public SideStoreBlock BodyStateSoA;

    /// <summary>
    /// Solver 瞬态 body 常量 (Transient 模式)。
    /// 每帧 Reset + Gather 填充。存储质量/阻尼/力/Transform/标志, 102B/body。
    /// SimIndex 0 为哨兵。
    /// </summary>
    public SideStoreBlock BodySimSoA;

    // ════════════════════════════════════════════════════════════════════
    //  Runtime State (Step 期间状态)
    // ════════════════════════════════════════════════════════════════════

    /// <summary>
    /// Step 执行期间为 true, 禁止结构性 Body/Shape 变更。
    /// 所有 L1/L2 级别 Setter 在入口 assert(!IsLocked)。
    /// PreSolve 回调中仅允许 ContactSim 材质直写。
    /// 详见 BodyShapeRuntimeAPI.md §1.1。
    /// </summary>
    public bool IsLocked;

    /// <summary>
    /// EntityIndex → SimIndex 映射表。Gather 阶段填充。
    /// 长度 = MaxEntityCapacity。未分配的 body 值为 NullSimIndex (0, 指向哨兵)。
    /// NarrowPhase/Solver 通过此表将 EntityIndex 转换为 SoA 密集索引。
    /// </summary>
    [NativeDisableUnsafePtrRestriction]
    public int* EntityToSim;

    /// <summary>
    /// per-Cell NarrowPhase 瞬态缓冲区。每帧 Phase B 写入候选碰撞对,
    /// MergeContactsJob 消费。per-Cell 独立缓冲, L1 驻留。
    /// </summary>
    public TransientNarrowPhaseBuffers NarrowPhaseBuffers;

    /// <summary>
    /// 事件缓冲区。ContactBegin/End, SensorBegin/End, HitEvent。
    /// 每帧由 EventCollectorJob 填充, Step 结束后由用户消费。
    /// </summary>
    public EventBuffers Events;

    // ════════════════════════════════════════════════════════════════════
    //  Settings + Profile
    // ════════════════════════════════════════════════════════════════════

    /// <summary>
    /// 全局物理设置。包含子步数、重力、休眠阈值、BroadPhase 参数等。
    /// Step 期间各 System 通过 ref readonly 访问。
    /// </summary>
    public PhysicsSettings Settings;

    /// <summary>
    /// 性能统计。每帧 Step 完成后更新。
    /// 包含 BroadPhase/NarrowPhase/Solver 各阶段耗时 + 计数。
    /// </summary>
    public PhysicsProfile Profile;

    // ════════════════════════════════════════════════════════════════════
    //  Callbacks (M01 回调注册)
    // ════════════════════════════════════════════════════════════════════

    /// <summary>
    /// 自定义碰撞过滤回调。NarrowPhase 在 FixedFilter 通过后额外调用。
    /// IsCreated == false 表示未注册 (跳过)。
    /// 签名: bool CustomFilter(ShapeHandle shapeA, ShapeHandle shapeB)
    /// </summary>
    public FunctionPointer<CustomFilterDelegate> CustomFilterCallback;

    /// <summary>
    /// 自定义摩擦混合回调。MergeContactsJob 在创建新 Contact 时调用。
    /// IsCreated == false 时使用默认 sqrt(frictionA * frictionB)。
    /// 签名: FP MixFriction(FP frictionA, FP frictionB)
    /// </summary>
    public FunctionPointer<FrictionMixDelegate> FrictionCallback;

    /// <summary>
    /// 自定义弹性混合回调。MergeContactsJob 在创建新 Contact 时调用。
    /// IsCreated == false 时使用默认 max(restitutionA, restitutionB)。
    /// 签名: FP MixRestitution(FP restitutionA, FP restitutionB)
    /// </summary>
    public FunctionPointer<RestitutionMixDelegate> RestitutionCallback;

    // ════════════════════════════════════════════════════════════════════
    //  容量管理
    // ════════════════════════════════════════════════════════════════════

    /// <summary>
    /// 当前最大 Entity 容量 (EcsWorld.EntityStore 的 MaxCapacity)。
    /// BodyCold, BodyMassRevisions, EntityToSim 的长度上界。
    /// 当 EcsWorld 扩容时同步更新。
    /// </summary>
    public int MaxEntityCapacity;
}
```

---

## 2. Create(PhysicsSettings) 初始化流程

```csharp
/// <summary>
/// 创建 PhysicsWorld。
/// 分配顺序: ChunkAllocator → EcsWorld → 容量确定 → IndexMapped 数组 →
///           Schemas → SideStore Blocks → BroadPhase → Transient → Callbacks/Profile。
/// 所有原生内存统一由 ChunkAllocator 管理。
/// </summary>
public static PhysicsWorld Create(PhysicsSettings settings)
{
    var world = new PhysicsWorld();
    world.Settings = settings;

    // ──── 1. 统一内存后端 ────
    world.ChunkAllocator = ChunkAllocator.Create(256, Allocator.Persistent);

    // ──── 2. ECS World ────
    world.EcsWorld = EcsWorld.Create(&world.ChunkAllocator);

    // ──── 3. 容量确定 ────
    world.MaxEntityCapacity = world.EcsWorld.EntityStore.MaxCapacity; // 初始 4096

    // ──── 4. IndexMapped 扁平数组 (按 EntityIndex 索引) ────
    //  BodyMassRevisions: ushort[MaxEntityCapacity], 初始全 0
    int revBytes = world.MaxEntityCapacity * sizeof(ushort);
    world.BodyMassRevisions = (ushort*)world.ChunkAllocator.AllocateCompanion(
        SideStoreSchema.Align64(revBytes));

    //  EntityToSim: int[MaxEntityCapacity], 初始全 0 (NullSimIndex = 0 = 哨兵)
    int simMapBytes = world.MaxEntityCapacity * sizeof(int);
    world.EntityToSim = (int*)world.ChunkAllocator.AllocateCompanion(
        SideStoreSchema.Align64(simMapBytes));

    // ──── 5. SideStore Schemas (静态, 对标 Archetype 注册) ────
    world.ContactSchema = SideStoreSchema.Create(
        ContactFields.ElemSizes, StoreFlags.FreeList | StoreFlags.HasSystemFields);
    world.IslandSchema = SideStoreSchema.Create(
        IslandFields.ElemSizes, StoreFlags.FreeList | StoreFlags.HasSystemFields);
    world.BodyColdSchema = SideStoreSchema.Create(
        BodyColdFields.ElemSizes, StoreFlags.IndexMapped);
    world.CellTrackerSchema = SideStoreSchema.Create(
        CellTrackerFields.ElemSizes, StoreFlags.FreeList | StoreFlags.HasSystemFields);
    world.SensorSchema = SideStoreSchema.Create(
        SensorFields.ElemSizes, StoreFlags.FreeList | StoreFlags.HasSystemFields);

    world.DistanceJointSchema  = SideStoreSchema.Create(DistanceJointFields.ElemSizes,  StoreFlags.FreeList | StoreFlags.HasSystemFields);
    world.RevoluteJointSchema  = SideStoreSchema.Create(RevoluteJointFields.ElemSizes,  StoreFlags.FreeList | StoreFlags.HasSystemFields);
    world.PrismaticJointSchema = SideStoreSchema.Create(PrismaticJointFields.ElemSizes, StoreFlags.FreeList | StoreFlags.HasSystemFields);
    world.WeldJointSchema      = SideStoreSchema.Create(WeldJointFields.ElemSizes,      StoreFlags.FreeList | StoreFlags.HasSystemFields);
    world.WheelJointSchema     = SideStoreSchema.Create(WheelJointFields.ElemSizes,     StoreFlags.FreeList | StoreFlags.HasSystemFields);
    world.MotorJointSchema     = SideStoreSchema.Create(MotorJointFields.ElemSizes,     StoreFlags.FreeList | StoreFlags.HasSystemFields);
    world.MouseJointSchema     = SideStoreSchema.Create(MouseJointFields.ElemSizes,     StoreFlags.FreeList | StoreFlags.HasSystemFields);

    world.BodyStateSchema = SideStoreSchema.Create(BodyStateFields.ElemSizes, StoreFlags.Transient);
    world.BodySimSchema   = SideStoreSchema.Create(BodySimFields.ElemSizes,   StoreFlags.Transient);

    // ──── 6. SideStore Blocks (仅创建空容器, 不填充数据) ────
    world.ContactStore = ContactStore.Create(&world.ChunkAllocator, &world.ContactSchema, 1024);
    world.IslandStore  = IslandStore.Create(&world.ChunkAllocator, &world.IslandSchema, 512);
    world.BodyCold     = SideStoreBlock.CreateIndexMapped(&world.ChunkAllocator, &world.BodyColdSchema, world.MaxEntityCapacity);
    world.CellTracker  = CellTrackerStore.Create(&world.ChunkAllocator, &world.CellTrackerSchema, 1024);
    world.SensorStore  = SensorStore.Create(&world.ChunkAllocator, &world.SensorSchema, 256);

    world.JointStore = JointStore.Create(
        &world.ChunkAllocator,
        &world.DistanceJointSchema, &world.RevoluteJointSchema,
        &world.PrismaticJointSchema, &world.WeldJointSchema,
        &world.WheelJointSchema, &world.MotorJointSchema,
        &world.MouseJointSchema,
        initialCapacityPerType: 64);

    // ──── 7. Transient Blocks (每帧 Reset + Gather, 含哨兵 index 0) ────
    world.BodyStateSoA = SideStoreBlock.CreateTransient(&world.ChunkAllocator, &world.BodyStateSchema, 4096);
    world.BodySimSoA   = SideStoreBlock.CreateTransient(&world.ChunkAllocator, &world.BodySimSchema, 4096);

    // ──── 8. BroadPhase ────
    world.BroadPhase = PerCellBVHArray.Create(settings.GridW, settings.GridH, settings.GridCellSize,
                                               estimatedStaticPerCell: 64, estimatedDynamicPerCell: 64,
                                               Allocator.Persistent);

    // ──── 9. 其他 Transient ────
    int cellCount = world.BroadPhase.CellCount;
    world.NarrowPhaseBuffers = TransientNarrowPhaseBuffers.Create(cellCount);
    world.Events = EventBuffers.Create(256);

    // ──── 10. Profile + Callbacks (默认零/null) ────
    world.Profile = default;
    world.CustomFilterCallback = default; // IsCreated = false
    world.FrictionCallback     = default;
    world.RestitutionCallback  = default;

    return world;
}
```

### 初始容量建议值

| 容器 | 初始容量 | 依据 |
|------|---------|------|
| ContactStore | 1024 | 中型场景 ~5K contacts, 初始 1K 后 O(log) 扩容 |
| IslandStore | 512 | 初始每 body 一个 island, 合并后减少 |
| BodyCold | MaxEntityCapacity (4096) | 与 ECS EntityStore 同步, 按 EntityIndex 索引 |
| CellTrackerStore | 1024 | 与预估 Shape 数对齐 |
| SensorStore | 256 | Sensor shape 通常远少于普通 shape |
| JointPool (per-type) | 64 | Joint 通常远少于 body |
| BodyStateSoA / BodySimSoA | 4096 | 覆盖大部分场景无需首帧扩容 |
| ChunkAllocator pool | 256 | 预分配 256 个 16KB Chunk (4MB) |

---

## 3. Dispose() 释放流程

```csharp
/// <summary>
/// 释放 PhysicsWorld 所有原生内存。
/// 释放顺序与 Create 相反, 确保依赖关系安全:
/// Transient → BroadPhase → SideStore Blocks → IndexMapped 数组 → Schemas → EcsWorld → ChunkAllocator
/// </summary>
public void Dispose()
{
    // ──── Transient ────
    Events.Dispose();
    NarrowPhaseBuffers.Dispose();
    BodySimSoA.Dispose();
    BodyStateSoA.Dispose();

    // ──── BroadPhase ────
    BroadPhase.Dispose();

    // ──── SideStore Blocks ────
    JointStore.Dispose();      // 7 × Pool.Block.Dispose + AwakeJointRefs
    ContactStore.Dispose();    // Block.Dispose + ContactMap.Dispose
    IslandStore.Dispose();     // Block.Dispose + AwakeIslands.Dispose + DirtyIslandIds.Dispose
    CellTracker.Dispose();     // Block.Dispose
    SensorStore.Dispose();     // Block.Dispose (双缓冲 Overlap 数组)
    BodyCold.Dispose();        // IndexMapped Block.Dispose

    // ──── IndexMapped 扁平数组 ────
    int revBytes = SideStoreSchema.Align64(MaxEntityCapacity * sizeof(ushort));
    ChunkAllocator.ReleaseCompanion((byte*)BodyMassRevisions, revBytes);
    BodyMassRevisions = null;

    int simMapBytes = SideStoreSchema.Align64(MaxEntityCapacity * sizeof(int));
    ChunkAllocator.ReleaseCompanion((byte*)EntityToSim, simMapBytes);
    EntityToSim = null;

    // ──── Schemas ────
    ContactSchema.Dispose();
    IslandSchema.Dispose();
    BodyColdSchema.Dispose();
    CellTrackerSchema.Dispose();
    SensorSchema.Dispose();
    DistanceJointSchema.Dispose();
    RevoluteJointSchema.Dispose();
    PrismaticJointSchema.Dispose();
    WeldJointSchema.Dispose();
    WheelJointSchema.Dispose();
    MotorJointSchema.Dispose();
    MouseJointSchema.Dispose();
    BodyStateSchema.Dispose();
    BodySimSchema.Dispose();

    // ──── ECS World (释放所有 Body Chunk + Companion Chunk) ────
    EcsWorld.Dispose();

    // ──── ChunkAllocator (最后释放, 所有 Block/Chunk 已归还) ────
    ChunkAllocator.Dispose();
}
```

---

## 4. BodyDef / ShapeDef / JointDef 创建定义结构体

### BodyDef

```csharp
/// <summary>
/// Body 创建定义。对标 Box2D v3 b2BodyDef。
/// 传入 PhysicsWorld.CreateBody 创建新 Body。
/// 所有字段有合理默认值 (BodyDef.Default 静态属性)。
/// </summary>
public struct BodyDef
{
    /// <summary>Body 类型: Dynamic(0) / Kinematic(1) / Static(2)</summary>
    public BodyType Type;

    /// <summary>初始世界位置 (Q31.32 定点数)</summary>
    public FVector2 Position;

    /// <summary>初始旋转角 (弧度, Q31.32)。内部转换为 cos/sin 存入 PhysTransform</summary>
    public FP Rotation;

    /// <summary>初始线速度 (仅 Dynamic/Kinematic 有效)</summary>
    public FVector2 LinearVelocity;

    /// <summary>初始角速度 (仅 Dynamic/Kinematic 有效)</summary>
    public FP AngularVelocity;

    /// <summary>重力缩放因子 (默认 1.0, 0=无重力影响)</summary>
    public FP GravityScale;

    /// <summary>线性阻尼 (默认 0, 越大速度衰减越快)</summary>
    public FP LinearDamping;

    /// <summary>角阻尼 (默认 0)</summary>
    public FP AngularDamping;

    /// <summary>
    /// per-body 休眠速度阈值 (Q31.32)。
    /// 0 = 使用 PhysicsSettings.SleepLinearThreshold 全局值。
    /// </summary>
    public FP SleepThreshold;

    /// <summary>是否允许休眠 (默认 true)</summary>
    public bool EnableSleep;

    /// <summary>CCD bullet body (默认 false)</summary>
    public bool IsBullet;

    /// <summary>禁止旋转 (默认 false, 角速度恒为 0)</summary>
    public bool FixedRotation;

    /// <summary>跳过角速度钳制 (默认 false, 仅圆形车轮等)</summary>
    public bool AllowFastRotation;

    /// <summary>用户自定义数据 (存入 BodyColdData.UserData)</summary>
    public ulong UserData;

    /// <summary>默认 BodyDef: Static, Position=0, GravityScale=1, EnableSleep=true</summary>
    public static BodyDef Default => new BodyDef
    {
        Type = BodyType.Static,
        GravityScale = FP.One,
        EnableSleep = true,
    };
}
```

### ShapeDef

```csharp
/// <summary>
/// Shape 创建定义。传入 PhysicsWorld.AddShape 或 CreateBody 时附带。
/// 将被拆分到 InChunk 几何组件 (*Geo_N) + Companion (ShapeBP/ShapeMat/ShapeCold)。
/// 拆分映射详见 ShapeStore.md AddShape 操作详解。
/// </summary>
public struct ShapeDef
{
    /// <summary>形状类型: Circle / Capsule / Polygon / Segment / ChainSegment</summary>
    public ShapeType ShapeType;

    /// <summary>
    /// 几何数据 (union)。根据 ShapeType 解读对应字段。
    /// 存入 Body Chunk InChunk 组件 (*Geo_N)。
    /// </summary>
    public ShapeGeometryUnion Geometry;

    /// <summary>
    /// 碰撞过滤器 (M01)。CategoryBits + MaskBits + GroupIndex。
    /// 存入 Companion ShapeBP.Filter。
    /// </summary>
    public FixedFilter Filter;

    /// <summary>
    /// 表面材质。Friction + Restitution + RollingResistance + TangentSpeed。
    /// 存入 Companion ShapeMat。
    /// </summary>
    public SurfaceMaterial Material;

    /// <summary>
    /// 密度 (Q31.32)。用于质量计算 (Mass = Density × Area)。
    /// 存入 Companion ShapeCold.Density。
    /// </summary>
    public FP Density;

    /// <summary>Sensor 标志 (M08)。Sensor 仅产生事件, 不参与碰撞求解</summary>
    public bool IsSensor;

    /// <summary>启用 Contact Begin/End 事件 (M04)</summary>
    public bool EnableContactEvents;

    /// <summary>启用 Sensor Begin/End 事件 (M04)</summary>
    public bool EnableSensorEvents;

    /// <summary>启用 Hit 事件 (碰撞冲量超阈值, M04)</summary>
    public bool EnableHitEvents;

    /// <summary>启用 PreSolve 回调 (M04)</summary>
    public bool EnablePreSolveEvents;

    /// <summary>用户自定义数据 (存入 ShapeCold.UserData)</summary>
    public ulong UserData;

    /// <summary>默认 ShapeDef: Density=1, Filter=default(全通)</summary>
    public static ShapeDef Default => new ShapeDef
    {
        Filter = FixedFilter.Default,
        Material = SurfaceMaterial.Default,
        Density = FP.One,
    };
}

/// <summary>
/// 几何数据 union。按 ShapeType 解读。
/// 内存大小 = 最大成员 PolygonGeometry (288B)。
/// </summary>
[StructLayout(LayoutKind.Explicit, Size = 288)]
public struct ShapeGeometryUnion
{
    [FieldOffset(0)] public CircleGeometry Circle;
    [FieldOffset(0)] public CapsuleGeometry Capsule;
    [FieldOffset(0)] public PolygonGeometry Polygon;
    [FieldOffset(0)] public SegmentGeometry Segment;
}
```

### JointDef (以 DistanceJointDef 为代表)

```csharp
/// <summary>
/// 距离关节创建定义。参考 Box2D v3 b2DistanceJointDef。
/// 传入 PhysicsWorld.CreateJoint。
/// 字段映射到 JointStore.DistancePool SoA 字段, 详见 JointLifecycle.md。
/// </summary>
public struct DistanceJointDef
{
    /// <summary>关节连接的 Body A</summary>
    public BodyHandle BodyA;

    /// <summary>关节连接的 Body B</summary>
    public BodyHandle BodyB;

    /// <summary>Body A 本地锚点 (相对于 Body A 原点)</summary>
    public FVector2 LocalAnchorA;

    /// <summary>Body B 本地锚点</summary>
    public FVector2 LocalAnchorB;

    /// <summary>目标距离 (Q31.32)</summary>
    public FP Length;

    /// <summary>距离下限 (EnableLimit 时有效)</summary>
    public FP MinLength;

    /// <summary>距离上限 (EnableLimit 时有效)</summary>
    public FP MaxLength;

    /// <summary>弹簧频率 Hz (EnableSpring 时有效, 0=刚性)</summary>
    public FP Hertz;

    /// <summary>弹簧阻尼比 (0=无阻尼, 1=临界阻尼)</summary>
    public FP DampingRatio;

    /// <summary>启用弹簧行为</summary>
    public bool EnableSpring;

    /// <summary>启用距离限制</summary>
    public bool EnableLimit;

    /// <summary>连接的两个 Body 是否允许碰撞</summary>
    public bool CollideConnected;

    /// <summary>用户自定义数据</summary>
    public ulong UserData;
}

/// <summary>Revolute Joint 创建定义 (铰链关节, 详见 JointTypes.md)</summary>
public struct RevoluteJointDef
{
    public BodyHandle BodyA, BodyB;
    public FVector2 LocalAnchorA, LocalAnchorB;
    public FP ReferenceAngle;
    public FP LowerAngle, UpperAngle;
    public FP MaxMotorTorque, MotorSpeed;
    public FP Hertz, DampingRatio;
    public bool EnableSpring, EnableLimit, EnableMotor;
    public bool CollideConnected;
    public ulong UserData;
}

/// <summary>Prismatic Joint 创建定义 (滑动关节)</summary>
public struct PrismaticJointDef
{
    public BodyHandle BodyA, BodyB;
    public FVector2 LocalAnchorA, LocalAnchorB;
    public FVector2 LocalAxisA;
    public FP ReferenceAngle;
    public FP LowerTranslation, UpperTranslation;
    public FP MaxMotorForce, MotorSpeed;
    public FP Hertz, DampingRatio;
    public bool EnableSpring, EnableLimit, EnableMotor;
    public bool CollideConnected;
    public ulong UserData;
}

/// <summary>Weld Joint 创建定义 (焊接关节)</summary>
public struct WeldJointDef
{
    public BodyHandle BodyA, BodyB;
    public FVector2 LocalAnchorA, LocalAnchorB;
    public FP ReferenceAngle;
    public FP LinearHertz, LinearDampingRatio;
    public FP AngularHertz, AngularDampingRatio;
    public bool CollideConnected;
    public ulong UserData;
}

/// <summary>Wheel Joint 创建定义 (车轮关节)</summary>
public struct WheelJointDef
{
    public BodyHandle BodyA, BodyB;
    public FVector2 LocalAnchorA, LocalAnchorB;
    public FVector2 LocalAxisA;
    public FP Hertz, DampingRatio;
    public FP LowerTranslation, UpperTranslation;
    public FP MaxMotorTorque, MotorSpeed;
    public bool EnableSpring, EnableLimit, EnableMotor;
    public bool CollideConnected;
    public ulong UserData;
}

/// <summary>Motor Joint 创建定义 (电机关节)</summary>
public struct MotorJointDef
{
    public BodyHandle BodyA, BodyB;
    public FVector2 LinearOffset;
    public FP AngularOffset;
    public FP MaxForce, MaxTorque;
    public FP CorrectionFactor;
    public bool CollideConnected;
    public ulong UserData;
}

/// <summary>Mouse Joint 创建定义 (鼠标关节, 仅 body B 参与)</summary>
public struct MouseJointDef
{
    public BodyHandle BodyA, BodyB;
    public FVector2 Target;
    public FP Hertz, DampingRatio;
    public FP MaxForce;
    public ulong UserData;
}
```

---

## 5. CreateBody 完整链路

```csharp
/// <summary>
/// 创建物理 Body。
/// 1. 在 ECS 中分配 Entity (BareBody Archetype, 仅 Body 5 组件, 无 Shape)
/// 2. 初始化 ECS 组件 (InChunk)
/// 3. 初始化 BodyColdData (IndexMapped SideStore)
/// 4. Dynamic body 创建单 body island
/// 5. 设置容量监控
/// 返回 BodyHandle (EcsEntity.Packed + WorldIndex)。
/// </summary>
public BodyHandle CreateBody(in BodyDef def)
{
    // ──── 1. ECS Entity 分配 ────
    //  BareBody Archetype: 仅 Body 5 组件 (PhysTransform + PhysMotion + PhysMassProps +
    //  PhysForceAccum + PhysBodyState), 无 Shape 几何组件, 无 Companion。
    //  后续 AddShape 时通过 Archetype 迁移添加几何组件 + Companion Slot。
    int entityIndex = EcsWorld.CreateEntity(BareBodyArchetypeIndex);
    ushort version = EcsWorld.EntityStore.GetVersion(entityIndex);

    // ──── 2. 写入 ECS InChunk 组件 ────
    var (chunkIndex, slot) = EcsWorld.EntityStore.GetLocation(entityIndex);
    var chunk = EcsWorld.GetArchetype(BareBodyArchetypeIndex).GetChunk(chunkIndex);

    //  PhysTransform: 位置 + 旋转 (cos/sin)
    var transform = chunk.GetComponentArray<PhysTransform>(PhysTransformOffset) + slot;
    transform->PosX = def.Position.X.RawValue;
    transform->PosY = def.Position.Y.RawValue;
    (long cosR, long sinR) = FPMath.SinCos(def.Rotation);
    transform->RotC = cosR;
    transform->RotS = sinR;

    //  PhysMotion: 速度 + 重力缩放
    var motion = chunk.GetComponentArray<PhysMotion>(PhysMotionOffset) + slot;
    motion->LinVelX = def.LinearVelocity.X.RawValue;
    motion->LinVelY = def.LinearVelocity.Y.RawValue;
    motion->AngVel = def.AngularVelocity.RawValue;
    motion->GravityScale = def.GravityScale.RawValue;

    //  PhysMassProps: 无 Shape 时 InvMass=0 (视为 Static), Damping 来自 def
    var mass = chunk.GetComponentArray<PhysMassProps>(PhysMassPropsOffset) + slot;
    mass->InvMass = 0;      // 无 Shape, 后续 AddShape 时由 MassComputation 计算
    mass->InvInertia = 0;
    mass->LinDamping = def.LinearDamping.RawValue;
    mass->AngDamping = def.AngularDamping.RawValue;

    //  PhysForceAccum: 全零
    var force = chunk.GetComponentArray<PhysForceAccum>(PhysForceAccumOffset) + slot;
    *force = default;

    //  PhysBodyState: HalfExtent=0 (无 Shape), Type + Flags
    var state = chunk.GetComponentArray<PhysBodyState>(PhysBodyStateOffset) + slot;
    state->HalfW = 0;
    state->HalfH = 0;
    state->BodyType = (byte)def.Type;
    state->Flags = (byte)(
        (def.IsBullet ? BodyFlags.IsBullet : 0) |
        (def.FixedRotation ? BodyFlags.FixedRotation : 0) |
        (def.AllowFastRotation ? BodyFlags.AllowFastRotation : 0));

    // ──── 3. BodyColdData 初始化 (IndexMapped SideStoreBlock) ────
    if (entityIndex >= BodyCold.Capacity)
        BodyCold.EnsureCapacity(EcsWorld.EntityStore.MaxCapacity);

    BodyCold.GetArray<int>(BodyColdFields.IslandId)[entityIndex]        = -1; // NullIndex
    BodyCold.GetArray<int>(BodyColdFields.IslandPrev)[entityIndex]      = -1;
    BodyCold.GetArray<int>(BodyColdFields.IslandNext)[entityIndex]      = -1;
    BodyCold.GetArray<int>(BodyColdFields.HeadContactKey)[entityIndex]  = -1;
    BodyCold.GetArray<int>(BodyColdFields.HeadJointKey)[entityIndex]    = -1;
    BodyCold.GetArray<int>(BodyColdFields.ContactCount)[entityIndex]    = 0;
    BodyCold.GetArray<int>(BodyColdFields.JointCount)[entityIndex]      = 0;
    BodyCold.GetArray<long>(BodyColdFields.LocalCenterX)[entityIndex]   = 0;
    BodyCold.GetArray<long>(BodyColdFields.LocalCenterY)[entityIndex]   = 0;
    BodyCold.GetArray<long>(BodyColdFields.SleepTime)[entityIndex]      = 0;
    BodyCold.GetArray<long>(BodyColdFields.SleepThreshold)[entityIndex] =
        def.SleepThreshold.RawValue != 0 ? def.SleepThreshold.RawValue : Settings.SleepLinearThreshold.RawValue;
    BodyCold.GetArray<byte>(BodyColdFields.Flags)[entityIndex]          =
        (byte)(def.EnableSleep ? BodyColdFlags.EnableSleep : 0);
    BodyCold.GetArray<ulong>(BodyColdFields.UserData)[entityIndex]      = def.UserData;

    // ──── 4. BodyMassRevisions 初始化 ────
    if (entityIndex >= MaxEntityCapacity) EnsureEntityCapacity(entityIndex + 1);
    BodyMassRevisions[entityIndex] = 1;
    EntityToSim[entityIndex] = 0; // NullSimIndex, 下帧 Gather 填充

    // ──── 5. Island 创建 (仅 Dynamic body) ────
    if (def.Type == BodyType.Dynamic)
    {
        int islandId = IslandStore.CreateIslandForBody(entityIndex);
        BodyCold.GetArray<int>(BodyColdFields.IslandId)[entityIndex] = islandId;
    }
    // Kinematic body: 无 island (参与碰撞检测但不受约束求解驱动)
    // Static body: 无 island (不移动, 不休眠)

    // ──── 6. 构造并返回 BodyHandle ────
    // BodyHandle 嵌入 EcsEntity (见 HandleTypes.md 权威定义):
    //   BodyHandle(EcsEntity entity, byte worldIndex)
    var entity = new EcsEntity(entityIndex, version);
    return new BodyHandle(entity, Settings.WorldIndex);
}
```

---

## 6. DestroyBody 完整链路

```csharp
/// <summary>
/// 销毁物理 Body。
/// 1. 验证 Handle
/// 2. 清理所有 Contact (从 body 边链表遍历)
/// 3. 清理所有 Joint (从 body JointEdge 链表遍历)
/// 4. 清理所有 Shape (Archetype 推断 Slot 数, 逐 Slot RemoveShape)
/// 5. Island 摘除
/// 6. BodyColdData + BodyMassRevisions 清理
/// 7. ECS Entity 销毁 (软删除)
/// </summary>
public void DestroyBody(BodyHandle handle)
{
    // ──── 1. 验证 Handle ────
    int entityIndex = handle.EntityIndex;
    if (!EcsWorld.EntityStore.IsValid(entityIndex, handle.Version))
        return; // 或 Assert 失败

    // ──── 2. 清理所有 Contact ────
    int contactKey = BodyCold.GetArray<int>(BodyColdFields.HeadContactKey)[entityIndex];
    while (contactKey != -1)
    {
        int contactIdx = contactKey >> 1;
        int edgeIndex  = contactKey & 1;

        // 记录下一个 key (当前 contact 即将被 Free)
        int nextKey = (edgeIndex == 0)
            ? ContactStore.Block.GetArray<int>(ContactFields.EdgeNextKeyA)[contactIdx]
            : ContactStore.Block.GetArray<int>(ContactFields.EdgeNextKeyB)[contactIdx];

        // 从 Island Contact 链表摘除
        ContactStore.UnlinkFromIsland(contactIdx, ref IslandStore);

        // 从对方 Body 的 Contact 边链表摘除
        int otherEntity = (edgeIndex == 0)
            ? ContactStore.Block.GetArray<int>(ContactFields.BodyEntityIdxB)[contactIdx]
            : ContactStore.Block.GetArray<int>(ContactFields.BodyEntityIdxA)[contactIdx];
        ContactStore.UnlinkFromBodyEdge(contactIdx, edgeIndex ^ 1, otherEntity, ref BodyCold);

        // 从 ContactMap 移除
        ContactStore.RemoveFromMap(contactIdx);

        // 释放 Contact 槽位 (FreeList + Revision++)
        ContactStore.Block.Free(contactIdx);

        // island 标记 dirty (可能需要 Split)
        int islandId = ContactStore.Block.GetArray<int>(ContactFields.IslandId)[contactIdx];
        if (islandId != -1)
            IslandStore.MarkDirty(islandId);

        contactKey = nextKey;
    }

    // ──── 3. 清理所有 Joint ────
    int jointKey = BodyCold.GetArray<int>(BodyColdFields.HeadJointKey)[entityIndex];
    while (jointKey != -1)
    {
        // 解码 PackedJointRef
        var jointRef = new PackedJointRef(jointKey);
        JointType type = jointRef.Type;
        int poolLocalIndex = jointRef.PoolLocalIndex;
        int edgeSide = jointRef.EdgeSide;

        // 获取下一个 key
        int nextKey = JointStore.GetNextJointKey(type, poolLocalIndex, edgeSide);

        // 从 AwakeJointRefs 移除 (swap-back)
        JointStore.RemoveFromAwakeList(type, poolLocalIndex);

        // 从对方 Body 的 JointEdge 摘除
        int otherEntity = JointStore.GetOtherBodyEntity(type, poolLocalIndex, edgeSide);
        JointStore.UnlinkFromBodyEdge(type, poolLocalIndex, edgeSide ^ 1, otherEntity, ref BodyCold);

        // 从 Island Joint 链表摘除
        int islandId = JointStore.GetIslandId(type, poolLocalIndex);
        if (islandId != -1)
        {
            JointStore.UnlinkFromIsland(type, poolLocalIndex, ref IslandStore);
            IslandStore.MarkDirty(islandId);
        }

        // 释放 Joint 槽位
        JointStore.FreeSlot(type, poolLocalIndex);

        jointKey = nextKey;
    }

    // ──── 4. 清理所有 Shape ────
    int companionSlotCount = EcsWorld.GetArchetypeForEntity(entityIndex).CompanionSlotCount;
    for (int s = companionSlotCount - 1; s >= 0; s--)
    {
        // 从高位 Slot 向低位 Slot 移除, 避免重编号问题
        int cellTrackerId = GetShapeColdField<int>(entityIndex, s, ShapeColdFields.CellTrackerId);
        // per-Cell BVH proxy 清理
        CellTracker.DestroyAllProxies(cellTrackerId, ref BroadPhase);
        CellTracker.Free(cellTrackerId);
        // Archetype 迁移 (移除 Slot s 的几何组件 + Companion)
        EcsWorld.MigrateRemoveShape(entityIndex, s);
    }

    // ──── 5. Island 摘除 ────
    int bodyIslandId = BodyCold.GetArray<int>(BodyColdFields.IslandId)[entityIndex];
    if (bodyIslandId != -1)
    {
        IslandStore.UnlinkBody(bodyIslandId, entityIndex, ref BodyCold);
        if (IslandStore.GetBodyCount(bodyIslandId) == 0)
            IslandStore.DestroyIsland(bodyIslandId);
    }

    // ──── 6. BodyColdData + BodyMassRevisions 清理 ────
    BodyCold.GetArray<int>(BodyColdFields.IslandId)[entityIndex] = -1;
    BodyCold.GetArray<int>(BodyColdFields.HeadContactKey)[entityIndex] = -1;
    BodyCold.GetArray<int>(BodyColdFields.HeadJointKey)[entityIndex] = -1;
    BodyMassRevisions[entityIndex]++;
    EntityToSim[entityIndex] = 0; // NullSimIndex

    // ──── 7. ECS Entity 软删除 ────
    EcsWorld.DestroyEntity(entityIndex);
}
```

---

## 7. CreateJoint / DestroyJoint API 入口

PhysicsWorld 作为 API 入口, 内部委托 `JointLifecycle` 静态方法 (详见 [JointLifecycle.md](../M05/JointLifecycle.md)):

```csharp
/// <summary>
/// 创建距离关节。委托 JointLifecycle.CreateDistanceJoint。
/// </summary>
public JointHandle CreateJoint(in DistanceJointDef def)
    => JointLifecycle.CreateDistanceJoint(ref this, in def);

/// <summary>创建铰链关节</summary>
public JointHandle CreateJoint(in RevoluteJointDef def)
    => JointLifecycle.CreateRevoluteJoint(ref this, in def);

/// <summary>创建滑动关节</summary>
public JointHandle CreateJoint(in PrismaticJointDef def)
    => JointLifecycle.CreatePrismaticJoint(ref this, in def);

/// <summary>创建焊接关节</summary>
public JointHandle CreateJoint(in WeldJointDef def)
    => JointLifecycle.CreateWeldJoint(ref this, in def);

/// <summary>创建车轮关节</summary>
public JointHandle CreateJoint(in WheelJointDef def)
    => JointLifecycle.CreateWheelJoint(ref this, in def);

/// <summary>创建电机关节</summary>
public JointHandle CreateJoint(in MotorJointDef def)
    => JointLifecycle.CreateMotorJoint(ref this, in def);

/// <summary>创建鼠标关节</summary>
public JointHandle CreateJoint(in MouseJointDef def)
    => JointLifecycle.CreateMouseJoint(ref this, in def);

/// <summary>
/// 销毁关节。委托 JointLifecycle.DestroyJoint。
/// 内部: TryResolve → AwakeJointRefs 移除 → JointEdge 摘除 → Island 标记 dirty → Block.Free
/// </summary>
public void DestroyJoint(JointHandle handle)
    => JointLifecycle.DestroyJoint(ref this, handle);
```

---

## 8. Step 调度入口 + WorldQuery API 签名

### Step(FP dt)

```csharp
/// <summary>
/// 执行一个物理步。设置 dt 后触发 PhysicsSystemGroup 14 步管线。
/// PhysicsWorld.Step 仅设置参数并触发管线, 不直接包含物理逻辑。
/// 管线详细编排见 PhysicsSystemGroup 设计文档 (独立)。
/// </summary>
public void Step(FP dt)
{
    Settings.Dt = dt;
    Settings.InvDt = (dt.RawValue != 0) ? FP.One / dt : FP.Zero;
    Settings.SubStepDt = dt / FP.FromInt(Settings.SubStepCount);
    Settings.InvSubStepDt = FP.FromInt(Settings.SubStepCount) / dt;

    Profile = default;
    IsLocked = true;     // ★ 禁止 Step 内调用结构性 Setter
    PhysicsSystemGroup.Update(ref this);
    IsLocked = false;    // ★ Step 完成, 允许用户调用 Runtime API
}
```

### WorldQuery API 签名

```csharp
/// <summary>
/// 射线检测。Grid DDA + per-Cell BVH ray query。
/// 从 origin 沿 direction 发射射线, maxFraction = 最大距离 / |direction|。
/// filter: 碰撞过滤 (M01 FixedQueryFilter)。
/// 返回 true 表示命中, output 包含命中点/法线/距离/ShapeHandle。
/// </summary>
public bool RayCast(
    FVector2 origin,
    FVector2 direction,
    FP maxFraction,
    FixedQueryFilter filter,
    out RayCastOutput output);

/// <summary>
/// AABB 重叠查询。Grid Cell 范围 + per-Cell BVH overlap query。
/// 返回所有与 aabb 重叠的 Shape。
/// results: 预分配 NativeList, 查询结果追加。
/// maxResults: 最大结果数 (0 = 无限制)。
/// </summary>
public void OverlapAABB(
    AABB aabb,
    FixedQueryFilter filter,
    NativeList<ShapeHandle> results,
    int maxResults = 0);

/// <summary>
/// Shape 投射。Grid DDA + per-Cell BVH + GJK sweep。
/// 将指定形状从起点沿方向移动, 检测首次碰撞。
/// 返回 true 表示命中。
/// </summary>
public bool ShapeCast(
    in ShapeCastInput input,
    FixedQueryFilter filter,
    out ShapeCastOutput output);

/// <summary>
/// 点查询。返回包含 point 的所有 Shape。
/// </summary>
public void OverlapPoint(
    FVector2 point,
    FixedQueryFilter filter,
    NativeList<ShapeHandle> results,
    int maxResults = 0);
```

WorldQuery 的完整实现设计 (Grid DDA + per-Cell BVH 遍历 + 批量 Job 化) 详见 [WorldQuery.md](WorldQuery.md)。FixedQueryFilter 已在 [M01/FixedQueryFilter.md](../M01/FixedQueryFilter.md) 中定义。

---

## SideStoreBlock 扩容策略

### FreeList 模式 (ContactStore, JointStore.Pools, IslandStore, CellTrackerStore, SensorStore)

```
触发时机: Allocate() 返回 -1 (FreeList 为空, 所有槽位已占用)
触发方式: AllocateOrGrow() 内部自动调用 EnsureCapacity(Capacity * 2)
扩容步骤:
  1. newCap = max(minCap, oldCap × 2)
  2. newBlockBytes = Schema.CalcBlockBytes(newCap)
  3. newBuffer = ChunkAllocator.AllocateCompanion(newBlockBytes)  // 64B 对齐 + MemClear
  4. 逐字段拷贝旧数据 (Revisions + FreeListNext + 全部用户 SoA)
  5. 初始化新 FreeList 区间 [oldCap, newCap) → 链接到旧 FreeHead
  6. ChunkAllocator.ReleaseCompanion(oldBuffer)
  7. Buffer = newBuffer, Header 更新

注意: 扩容后所有 GetArray<T> 返回的指针失效。
物理框架中各访问属性每次从 Block.GetArray 获取, 不缓存指针。
```

### IndexMapped 模式 (BodyColdData, BodyMassRevisions, EntityToSim)

```
触发时机: CreateBody 时 entityIndex >= 当前容量
触发方式: EnsureCapacity(EcsWorld.EntityStore.MaxCapacity)
扩容特点: 仅在 ECS 分配的 entity 空间超过容量时触发, 极少发生
```

### Transient 模式 (BodyStateSoA, BodySimSoA)

```
触发时机: 每帧 Step 开始 Gather 阶段
触发方式:
  1. Block.Reset()                          // Count = 0, O(1)
  2. Block.EnsureCapacity(totalAwakeBodies) // 仅在 body 数增长时
  3. 线性填充 Gather 数据
```

---

## 运行时变更 API (Runtime API)

Body/Shape 运行时 Getter/Setter、Force/Impulse、Enable/Disable、Kinematic Target 的完整设计已独立为 [BodyShapeRuntimeAPI.md](BodyShapeRuntimeAPI.md)。

**要点概述**:
- 所有 Setter 必须在 **Step 外** 调用 (`assert(!world.IsLocked)`)
- 副作用分 3 级: L0 纯字段写 / L1 唤醒 Island / L2 结构重建 (Contact 销毁 + BVH 迁移)
- Force/Impulse 带显式 `bool wake` 参数, Force 帧累积, Impulse 立即改速
- Enable/Disable 对标 Box2D v3: Disable 销毁 Contact + BVH proxy, Enable 重建
- Kinematic Target: SetTargetTransform 将目标位姿转为速度, Solver 无特殊分支

---

## 不在本文档范围

- PhysicsSystemGroup 管线编排 (独立设计文档)
- ~~WorldQuery 详细实现算法~~ → 已完成: [WorldQuery.md](WorldQuery.md)
- ~~Body/Shape Runtime API~~ → 已完成: [BodyShapeRuntimeAPI.md](BodyShapeRuntimeAPI.md)
- PhysicsProfile 字段定义 → 已在 [PhysicsSystemGroup.md](PhysicsSystemGroup.md) §9
- AddShape / RemoveShape 完整实现 (详见 [ShapeStore.md](ShapeStore.md))
- JointLifecycle 内部实现 (详见 [JointLifecycle.md](../M05/JointLifecycle.md))
