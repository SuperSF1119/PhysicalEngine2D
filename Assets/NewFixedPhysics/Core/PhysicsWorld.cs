// ═══════════════════════════════════════════════════════════════════════════════
// PhysicsWorld.cs
// 计划归属: impl-infra — 基础设施 (物理世界全局容器, 完整字段 + Create/Dispose)
// 计划文件: .cursor/plans/ecs_physics_full_v1_3c2cbe30.plan.md
// 对应文档: Docs/Modules/Infrastructure/PhysicsWorld.md
// 功能概述: 物理世界全局容器。unsafe struct, 零 GC, Burst 兼容。
//          持有: EcsWorld (owns ChunkAllocator) → 16 个 SideStoreSchema → 所有 Store →
//                BroadPhase → Transient SoA → NarrowPhaseBuffers → Events → Callbacks。
//          Create 按照文档 §2 的 10 步顺序初始化, Dispose 按照文档 §3 的逆序释放。
//          Step 设置参数后锁定, 委托 PhysicsSystemGroup 执行 14 步管线。
// ═══════════════════════════════════════════════════════════════════════════════

using System;
using System.Runtime.InteropServices;
using CustomECS;
using Unity.Burst;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;

namespace CustomECS.Physics
{
    /// <summary>
    /// 物理世界全局容器。unsafe struct, 零 GC, Burst 兼容。
    /// <para>持有所有 Store 引用、全局设置、回调注册。</para>
    /// <para>由 PhysicsWorldSystem.OnCreate 调用 PhysicsWorld.Create 创建,
    /// 存储在 ECS Singleton 组件中, 各 System 通过 ref 访问。</para>
    /// <para>对标 Box2D v3 b2World (但以性能优先重新设计数据结构)。</para>
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    public unsafe partial  struct PhysicsWorld : IDisposable
    {
        // ════════════════════════════════════════════════════════════════════
        //  Memory Backend (统一内存后端)
        //  EcsWorld owns ChunkAllocator; Body Chunk / Companion Chunk / SideStoreBlock
        //  全部由同一个 ChunkAllocator 管理。
        // ════════════════════════════════════════════════════════════════════

        /// <summary>
        /// ECS 世界。管理 Body Archetype + Companion Chunk + Entity 生命周期。
        /// <para>内部持有 ChunkAllocator (非托管堆), 作为统一内存后端。</para>
        /// <para>Body Chunk / Companion Chunk / SideStoreBlock 全部由 EcsWorld 的 ChunkAllocator 管理。</para>
        /// <para>功能: ECS 内存后端 — CreateBody/DestroyBody 通过此访问 ECS 层。</para>
        /// </summary>
        public EcsWorld EcsWorld;

        /// <summary>
        /// 统一内存分配器指针。指向 EcsWorld 内部的 ChunkAllocator (非托管堆, UnsafeUtility.Malloc)。
        /// <para>Body Chunk + Companion Chunk + 全部 SideStoreBlock 由同一分配器管理。</para>
        /// <para>Create 时从 EcsWorld.ChunkAllocatorPtr 获取, 指针生命周期 = EcsWorld 生命周期。</para>
        /// <para>Burst 兼容 (原始指针, 无 managed object 访问)。</para>
        /// <para>功能: SideStoreBlock / IndexMapped 数组 的 Allocate/EnsureCapacity/Release 入口。</para>
        /// </summary>
        [NativeDisableUnsafePtrRestriction]
        public ChunkAllocator* Allocator;

        // ════════════════════════════════════════════════════════════════════
        //  SideStore Schemas (静态, 全生命周期不变, 对标 Archetype 注册)
        //  PhysicsWorld.md §1 字段定义
        // ════════════════════════════════════════════════════════════════════

        /// <summary>ContactStore SoA 字段布局。
        /// <para>功能: 定义 Contact SoA 内存布局元数据, FreeList + HasSystemFields 模式。</para></summary>
        public SideStoreSchema ContactSchema;

        /// <summary>IslandStore SoA 字段布局 (1 字段: Island 64B struct)。
        /// <para>功能: 定义 Island SoA 内存布局元数据。</para></summary>
        public SideStoreSchema IslandSchema;

        /// <summary>BodyColdData SoA 字段布局 (15 字段, IndexMapped 模式)。
        /// <para>功能: 定义 Body 冷数据 SoA 内存布局元数据。</para></summary>
        public SideStoreSchema BodyColdSchema;

        /// <summary>CellTrackerStore SoA 字段布局 (4 字段: ProxyKeys 16B + CellIndices 16B + CellCounts 1B + TreeTypes 1B)。
        /// <para>功能: 定义 CellTracker SoA 内存布局元数据。每 Shape 34B。</para></summary>
        public SideStoreSchema CellTrackerSchema;

        /// <summary>SensorStore SoA 字段布局 (FreeList 模式)。
        /// <para>功能: 定义 Sensor SoA 内存布局元数据。</para></summary>
        public SideStoreSchema SensorSchema;

        /// <summary>Distance Joint SoA 字段布局。</summary>
        public SideStoreSchema DistanceJointSchema;
        /// <summary>Revolute Joint SoA 字段布局。</summary>
        public SideStoreSchema RevoluteJointSchema;
        /// <summary>Prismatic Joint SoA 字段布局。</summary>
        public SideStoreSchema PrismaticJointSchema;
        /// <summary>Weld Joint SoA 字段布局。</summary>
        public SideStoreSchema WeldJointSchema;
        /// <summary>Wheel Joint SoA 字段布局。</summary>
        public SideStoreSchema WheelJointSchema;
        /// <summary>Motor Joint SoA 字段布局。</summary>
        public SideStoreSchema MotorJointSchema;
        /// <summary>Mouse Joint SoA 字段布局。</summary>
        public SideStoreSchema MouseJointSchema;

        /// <summary>
        /// 全局关节岛图/边链表 SoA 字段布局 (扁平 jointId, M03A IslandGraph + M05 衔接)。
        /// <para>功能: <see cref="JointStore.GlobalJointBlock"/> 的 Schema, 与七种 Per-Type 池并行。</para>
        /// </summary>
        public SideStoreSchema JointGlobalSchema;

        /// <summary>BodyStateSoA 字段布局 (Transient 模式, 速度+delta)。
        /// <para>功能: 定义 Solver 瞬态 body 状态的 SoA 布局。</para></summary>
        public SideStoreSchema BodyStateSchema;

        /// <summary>BodySimSoA 字段布局 (Transient 模式, 质量/阻尼/力/标志)。
        /// <para>功能: 定义 Solver 瞬态 body 常量的 SoA 布局。</para></summary>
        public SideStoreSchema BodySimSchema;

        // ════════════════════════════════════════════════════════════════════
        //  SideStore Layer (SideStoreBlock 管理全部 SoA + 槽位分配)
        //  PhysicsWorld.md §1 字段定义
        // ════════════════════════════════════════════════════════════════════

        /// <summary>
        /// 接触存储 (FreeList 模式)。NarrowPhase 创建/更新, Solver 读取, Island 链接。
        /// <para>内含 SideStoreBlock + ContactMap (NativeHashMap)。</para>
        /// <para>功能: 管理全部活跃碰撞接触的 SoA 数据。</para>
        /// </summary>
        public ContactStore ContactStore;

        /// <summary>
        /// 关节存储 (7 × FreeList 模式 Pool)。Per-Type SoA + 统一 AwakeJointRefs 密集列表。
        /// <para>功能: 管理 7 种关节类型各自的 SoA 数据和生命周期。</para>
        /// </summary>
        public JointStore JointStore;

        /// <summary>
        /// 岛屿存储 (FreeList 模式)。管理 Island 分配/合并/分裂/休眠。
        /// <para>内含 SideStoreBlock + AwakeIslands 列表 + DirtyIslandIds。</para>
        /// <para>功能: 约束图连通分量管理, 休眠粒度控制。</para>
        /// </summary>
        public IslandStore IslandStore;

        /// <summary>
        /// per-Shape Cell 跟踪 (FreeList 模式)。BVH proxy 管理。
        /// <para>功能: 存储每个 Shape 在 BroadPhase Grid 中的 proxy 信息。</para>
        /// </summary>
        public CellTrackerStore CellTracker;

        /// <summary>
        /// 传感器存储 (FreeList 模式)。每个 Sensor shape 一个槽位。
        /// <para>双缓冲 Overlap 数组 + 排序 merge 检测 Begin/End 事件。</para>
        /// <para>功能: 管理 Sensor 重叠检测和 Begin/End 事件生成。</para>
        /// </summary>
        public SensorStore SensorStore;

        /// <summary>
        /// Body 冷数据 (IndexMapped 模式, 按 EntityIndex 直接索引)。
        /// <para>Island 链表 + 边链表头 + LocalCenter + Sleep + UserData。</para>
        /// <para>功能: 存储 Body 的非热路径数据, island 遍历等随机访问场景。</para>
        /// </summary>
        public SideStoreBlock BodyCold;

        /// <summary>
        /// per-body Mass Revision 计数器。Shape 增删/质量重算时自增。
        /// <para>按 EntityIndex 索引, 容量跟随 MaxEntityCapacity。</para>
        /// <para>通过 Allocator->AllocateCompanion 分配, 64B 对齐。</para>
        /// <para>功能: Joint 缓存 Body 数据的版本检测 — Prepare 时比较决定是否刷新。</para>
        /// </summary>
        [NativeDisableUnsafePtrRestriction] public ushort* BodyMassRevisions;

        // ════════════════════════════════════════════════════════════════════
        //  BroadPhase Layer
        //  PhysicsWorld.md §1 字段定义
        // ════════════════════════════════════════════════════════════════════

        /// <summary>
        /// Grid + per-Cell 双树 BVH (Static + Dynamic)。
        /// <para>BroadPhase Pre-A 增量更新, Phase B per-Cell NarrowPhase 查询。</para>
        /// <para>功能: 空间加速结构, 碰撞候选对生成的入口。</para>
        /// </summary>
        public PerCellBVHArray BroadPhase;

        /// <summary>per-Cell persistent BroadPhase candidate-pair cache.</summary>
        public BroadPhasePairCache BroadPhasePairs;

        /// <summary>per-Cell BVH 更新请求缓冲 (Pre-A 写入 → Phase A 消费)。帧间复用。</summary>
        public PerCellRequestBuffers RequestBuffers;

        /// <summary>per-Cell Moved Shape 列表 (Phase A 写入 → Phase B 消费)。帧间复用。</summary>
        public CellMovedLists MovedLists;

        /// <summary>
        /// Pre-A → Post-A staging: tracker 布局变化的 Shape 列表 (Pre-A 写入 → Post-A 消费)。帧间复用。
        /// <para>功能: FatAABBComputeJob 追加 ChangedShapes → CellTrackerFinalizeJob 消费重建 tracker slot。</para>
        /// </summary>
        public ChangedShapeBuffer ChangedShapes;

        /// <summary>BVH Refit 膨胀请求缓冲 (Phase R1 写入 → Phase R2 消费)。帧间复用。</summary>
        public EnlargeRequestBuffer EnlargeBuffer;

        /// <summary>per-Chunk Solver 位移标记 (Scatter/CCD 写入 → BVHRefit R1 读取)。帧间复用。</summary>
        public ChunkRefitDirtyFlagsBuffer RefitDirtyFlags;

        /// <summary>碰撞分发表 (Burst FunctionPointer, NarrowPhase 使用)。Create 时初始化。</summary>
        public CollideDispatchTable DispatchTable;

        /// <summary>Phase B EnsureGathered 查找表 (BitIndex 缓存, 主线程 Build → Job 只读)。</summary>
        public GatherLookup GatherLookupCache;

        /// <summary>EntityStore 原始指针 (Burst Job 用, 从 EcsWorld.EntityStorePtr 缓存)。</summary>
        [NativeDisableUnsafePtrRestriction] public EntityStore* EntityStorePtr;

        /// <summary>Archetype 数组起始指针 (Burst Job 用, 从 EcsWorld.GetArchetype(0) 缓存)。</summary>
        [NativeDisableUnsafePtrRestriction] public Archetype* ArchetypesPtr;

        /// <summary>当前 Archetype 数量 (EcsWorld.ArchetypeCount 缓存, 每帧 Step 前更新)。</summary>
        public int ArchetypeCount;

        /// <summary>per-Cell NarrowPhase 碰撞输出 [CellCount]。per-Cell Job 独占写。</summary>
        [NativeDisableUnsafePtrRestriction] public CellContactOutput* CellContactOutputs;

        /// <summary>per-Cell Sensor 重叠输出 [CellCount]。per-Cell Job 独占写。</summary>
        [NativeDisableUnsafePtrRestriction] public CellSensorOutput* CellSensorOutputs;

        /// <summary>Dirty Cell 索引紧凑数组 (Phase A/B 共享)。容量 = CellCount。</summary>
        [NativeDisableUnsafePtrRestriction] public int* DirtyCellIndices;

        /// <summary>Dirty Cell 数量 (PreACollectJob 写入)。</summary>
        public int DirtyCellCount;

        /// <summary>
        /// BVHRefit Phase R1 per-slot RefitChunkEntry 指针缓存。
        /// <para>byte** 指向 4 个 RefitChunkEntry* 的数组 (Persistent 分配)。
        /// 每帧 R1 调度时写入 Allocator.TempJob 分配的 entries 指针, 下帧 Execute 开头释放,
        /// 避免 R1 → R2 链式调度中提前释放。null 表示该 slot 无 entries。</para>
        /// </summary>
        [NativeDisableUnsafePtrRestriction] public unsafe byte** RefitSlotEntries;

        /// <summary>
        /// 本帧 Solver 活跃 body 数 (不含 index 0 哨兵)。
        /// <para>SolverPipeline.Execute (#04 Gather) 写入; CCDSystem (#10), ClearSpeedFlags,
        /// BodyMoveCollectionSystem (#14) 等后续步骤读取。</para>
        /// <para>有效 SoA 索引范围: [1, SolverBodyCount]。</para>
        /// </summary>
        public int SolverBodyCount;

        /// <summary>
        /// SolverPipeline 临时数据: AwakeIslandIds 指针 (Allocator.TempJob)。
        /// <para>存储为 long (unsafe int*), 被 Sort/Gather/Prepare/Solver 读取,
        /// 调用方在 Complete② 后通过 ReleaseSolverTempData UnsafeUtility.Free。</para>
        /// </summary>
        public long SolverTempAwakeIslandIds;

        /// <summary>
        /// SolverPipeline 临时数据: IslandToSimStart 指针 (Allocator.TempJob)。
        /// <para>存储为 long (unsafe int*), 被 Sort(写)/Gather(读) 使用,
        /// 调用方在 Complete② 后通过 ReleaseSolverTempData UnsafeUtility.Free。</para>
        /// </summary>
        public long SolverTempIslandToSimStart;

        /// <summary>
        /// SolverPipeline 临时数据: ArchChunkBase 指针 (Allocator.TempJob)。
        /// <para>存储为 long (unsafe int*), 调用方在 Complete② 后 UnsafeUtility.Free。</para>
        /// </summary>
        public long SolverTempArchChunkBase;

        /// <summary>
        /// Temporary ScatterFinalize rotation diagnostics pointer (Allocator.TempJob).
        /// </summary>
        public long SolverTempScatterRotationDiagnostics;

        /// <summary>
        /// Temporary Solver BodyState diagnostics pointer (Allocator.TempJob).
        /// </summary>
        public long SolverTempBodyStateDiagnostics;

        // ════════════════════════════════════════════════════════════════════
        //  Transient Layer (帧间瞬态, SideStoreBlock Transient 模式)
        //  PhysicsWorld.md §1 字段定义
        // ════════════════════════════════════════════════════════════════════

        /// <summary>
        /// Solver 瞬态 body 状态 SideStoreBlock (Transient 模式, 由统一 ChunkAllocator 管理)。
        /// <para>每帧 Reset + Gather 填充。存储速度 + delta + 约束相关数据。</para>
        /// <para>SimIndex 0 为哨兵 (全零, Static body 引用此处)。</para>
        /// <para>功能: TGS 子步求解过程中的 body 可变状态的物理内存持有者。</para>
        /// <para>Solver 使用时通过 <see cref="BodyStateSoA.FromBlock"/> 提取视图 struct 消费。</para>
        /// </summary>
        public SideStoreBlock BodyStateBlock;

        /// <summary>
        /// Solver 瞬态 body 常量 SideStoreBlock (Transient 模式, 由统一 ChunkAllocator 管理)。
        /// <para>每帧 Reset + Gather 填充。存储质量/阻尼/力/Transform/标志。</para>
        /// <para>SimIndex 0 为哨兵。</para>
        /// <para>功能: TGS 子步求解过程中的 body 只读常量的物理内存持有者。</para>
        /// <para>Solver 使用时通过 <see cref="BodySimSoA.FromBlock"/> 提取视图 struct 消费。</para>
        /// </summary>
        public SideStoreBlock BodySimBlock;

        // ════════════════════════════════════════════════════════════════════
        //  Runtime State (Step 期间状态)
        //  PhysicsWorld.md §1 字段定义
        // ════════════════════════════════════════════════════════════════════

        /// <summary>
        /// Step 执行期间为 true, 禁止结构性 Body/Shape 变更。
        /// <para>所有 L1/L2 级别 Setter 在入口 assert(!IsLocked)。</para>
        /// <para>PreSolve 回调中仅允许 ContactSim 材质直写。</para>
        /// <para>功能: 防止 Step 期间非法修改 — Runtime API 入口守卫。</para>
        /// </summary>
        public bool IsLocked;

        /// <summary>
        /// EntityIndex → SimIndex 映射表。Gather 阶段填充。
        /// <para>长度 = MaxEntityCapacity。未分配的 body 值为 0 (NullSimIndex, 指向哨兵)。</para>
        /// <para>通过 Allocator->AllocateCompanion 分配, 64B 对齐。</para>
        /// <para>功能: ECS EntityIndex 到求解器密集 SoA 索引的转换。</para>
        /// </summary>
        [NativeDisableUnsafePtrRestriction] public int* EntityToSim;

        /// <summary>
        /// per-Cell NarrowPhase 瞬态缓冲区。每帧 Phase B 写入候选碰撞对,
        /// MergeContactsJob 消费。per-Cell 独立缓冲, L1 驻留。
        /// <para>功能: BroadPhase → NarrowPhase 候选碰撞对的帧间传递缓冲。</para>
        /// </summary>
        public TransientNarrowPhaseBuffers NarrowPhaseBuffers;

        /// <summary>
        /// 事件缓冲区。ContactBegin/End, SensorBegin/End, HitEvent。
        /// <para>每帧由 EventCollectorJob 填充, Step 结束后由用户消费。</para>
        /// <para>功能: 物理事件收集和用户消费的帧间缓冲。</para>
        /// </summary>
        public EventBuffers Events;

        // ════════════════════════════════════════════════════════════════════
        //  Settings + Profile
        //  PhysicsWorld.md §1 字段定义
        // ════════════════════════════════════════════════════════════════════

        /// <summary>
        /// 全局物理设置。包含子步数、重力、休眠阈值、BroadPhase 参数等。
        /// <para>功能: 全局参数配置 — Step 期间各 System 通过 ref readonly 访问。</para>
        /// </summary>
        public PhysicsSettings Settings;

        /// <summary>
        /// Zero-based physics frame index. Incremented after each completed Step().
        /// </summary>
        public int StepFrameIndex;

        /// <summary>
        /// 性能统计。每帧 Step 完成后更新。
        /// <para>功能: 性能剖析 — BroadPhase/NarrowPhase/Solver 各阶段耗时 + 计数。</para>
        /// </summary>
        public PhysicsProfile Profile;

        // ════════════════════════════════════════════════════════════════════
        //  Callbacks (回调注册)
        //  PhysicsWorld.md §1 字段定义
        // ════════════════════════════════════════════════════════════════════

        /// <summary>
        /// 自定义碰撞过滤回调。NarrowPhase 在 FixedFilter 通过后额外调用。
        /// <para>IsCreated == false 表示未注册 (跳过)。</para>
        /// <para>签名: bool CustomFilter(ShapeHandle shapeA, ShapeHandle shapeB)。
        /// 对应文档: Docs/Modules/M04/PreSolveCallback.md §CustomFilterFcn</para>
        /// </summary>
        public FunctionPointer<CustomFilterDelegate> CustomFilterCallback;

        /// <summary>
        /// Pre-Solve 回调。ConstraintPrepare (#05) 阶段对每个 EnablePreSolveEvents 的接触调用。
        /// <para>IsCreated == false 表示未注册 (跳过所有 PreSolve 调用)。</para>
        /// <para>返回 false 跳过该接触的约束构建 (单帧生效, 不影响下帧)。</para>
        /// <para>功能: M04 用户可修改/取消即将求解的接触 (单向平台等)。</para>
        /// </summary>
        public FunctionPointer<PreSolveDelegate> PreSolveCallback;

        /// <summary>
        /// 自定义摩擦混合回调。MergeContactsJob 在创建新 Contact 时调用。
        /// <para>IsCreated == false 时使用默认 sqrt(frictionA * frictionB)。</para>
        /// <para>功能: 用户自定义摩擦系数混合逻辑扩展点。</para>
        /// </summary>
        public FunctionPointer<FrictionMixDelegate> FrictionCallback;

        /// <summary>
        /// 自定义弹性混合回调。MergeContactsJob 在创建新 Contact 时调用。
        /// <para>IsCreated == false 时使用默认 max(restitutionA, restitutionB)。</para>
        /// <para>功能: 用户自定义弹性系数混合逻辑扩展点。</para>
        /// </summary>
        public FunctionPointer<RestitutionMixDelegate> RestitutionCallback;

        // ════════════════════════════════════════════════════════════════════
        //  容量管理
        //  PhysicsWorld.md §1 字段定义
        // ════════════════════════════════════════════════════════════════════

        /// <summary>
        /// 当前最大 Entity 容量。BodyCold / BodyMassRevisions / EntityToSim 的长度上界。
        /// <para>当 EcsWorld 扩容时同步更新。</para>
        /// <para>功能: 索引映射表长度管理 — CreateBody 时检查是否需要扩容。</para>
        /// </summary>
        public int MaxEntityCapacity;

        // ════════════════════════════════════════════════════════════════════
        //  BodyMassRevisions / EntityToSim 的已分配字节数 (Dispose 时归还用)
        // ════════════════════════════════════════════════════════════════════

        private int _bodyMassRevisionsBytes;
        private int _entityToSimBytes;

        // ════════════════════════════════════════════════════════════════════
        //  Create (PhysicsWorld.md §2)
        // ════════════════════════════════════════════════════════════════════

        /// <summary>
        /// 创建 PhysicsWorld。
        /// <para>分配顺序 (对应 PhysicsWorld.md §2, 10 步):</para>
        /// <para>1. EcsWorld (owns ChunkAllocator, poolSize=256) → 2. 缓存 Allocator 指针 →</para>
        /// <para>3. 容量确定 → 4. IndexMapped 扁平数组 → 5. Schemas → 6. SideStore Blocks →</para>
        /// <para>7. Transient Blocks → 8. BroadPhase → 9. 其他 Transient → 10. Profile/Callbacks</para>
        /// <para>Body Chunk / Companion Chunk / 全部 SideStoreBlock 由 EcsWorld 的 ChunkAllocator 统一管理。</para>
        /// <para>功能: 初始化物理世界全局容器, 分配核心内存后端和全部子系统存储。</para>
        /// <para>⚠️ 内部 SideStoreBlock.Schema* 指向 PhysicsWorld 自身的 Schema 字段地址。
        /// 返回值 struct 拷贝会导致 Schema* 悬空 (指向已销毁的栈帧)。
        /// 建议使用 <see cref="CreateInPlace"/> 在最终存储位置原地初始化。</para>
        /// </summary>
        /// <param name="settings">物理全局参数 (可通过 PhysicsSettings.Default() 获取默认值后修改)</param>
        /// <returns>初始化完成的 PhysicsWorld 实例 (注意: Schema* 指向调用方的栈帧, 不可再拷贝)</returns>
        public static PhysicsWorld Create(PhysicsSettings settings)
        {
            PhysicsWorld world = default;
            CreateInPlace(ref world, settings);
            return world;
        }

        /// <summary>
        /// 在调用方提供的 ref 位置原地初始化 PhysicsWorld。
        /// 所有内部 SideStoreBlock.Schema* 指针直接指向 world 自身的 Schema 字段,
        /// 避免 struct 拷贝导致的指针悬空。
        /// <para>使用此方法时, world 变量在初始化完成后不可移动/拷贝,
        /// 所有后续访问必须通过 ref 或固定地址。</para>
        /// <para>典型用法:</para>
        /// <code>
        /// PhysicsWorld world;
        /// PhysicsWorld.CreateInPlace(ref world, settings);
        /// // world 自此不可再赋值给其他变量
        /// world.Step(dt);
        /// </code>
        /// </summary>
        /// <param name="world">待初始化的 PhysicsWorld 引用 (必须位于最终存储位置, 初始化后不可移动)</param>
        /// <param name="settings">物理全局参数</param>
        public static void CreateInPlace(ref PhysicsWorld world, PhysicsSettings settings)
        {
            world = default;
            world.Settings = settings;

            // ──── 1. EcsWorld (owns ChunkAllocator, 统一内存后端) ────
            // poolSize=256 (预分配 256×16KB=4MB), 覆盖 Body Chunk + SideStore 需求。
            world.EcsWorld = new EcsWorld(
                initialEntityCapacity: 4096,
                initialChunkPoolSize: 256,
                layoutProvider: new PhysicalComponentMemoryLayoutProvider());

            // ──── 2. 缓存 Allocator 指针 (非托管堆, Burst 兼容) ────
            world.Allocator = world.EcsWorld.ChunkAllocatorPtr;

            // ──── 3. 容量确定 ────
            world.MaxEntityCapacity = 4096;

            // ──── 4. IndexMapped 扁平数组 (按 EntityIndex 索引, 由统一 Allocator 分配) ────
            world._bodyMassRevisionsBytes = Align64(world.MaxEntityCapacity * sizeof(ushort));
            world.BodyMassRevisions = (ushort*)world.Allocator->AllocateCompanion(
                world._bodyMassRevisionsBytes);

            world._entityToSimBytes = Align64(world.MaxEntityCapacity * sizeof(int));
            world.EntityToSim = (int*)world.Allocator->AllocateCompanion(
                world._entityToSimBytes);

            // ──── 5. SideStore Schemas (静态, 全生命周期不变) ────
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

            world.JointGlobalSchema = SideStoreSchema.Create(
                JointGlobalFields.ElemSizes, StoreFlags.FreeList | StoreFlags.HasSystemFields);

            world.DistanceJointSchema  = SideStoreSchema.Create(
                DistanceJointFields.ElemSizes,  StoreFlags.FreeList | StoreFlags.HasSystemFields);
            world.RevoluteJointSchema  = SideStoreSchema.Create(
                RevoluteJointFields.ElemSizes,  StoreFlags.FreeList | StoreFlags.HasSystemFields);
            world.PrismaticJointSchema = SideStoreSchema.Create(
                PrismaticJointFields.ElemSizes, StoreFlags.FreeList | StoreFlags.HasSystemFields);
            world.WeldJointSchema      = SideStoreSchema.Create(
                WeldJointFields.ElemSizes,      StoreFlags.FreeList | StoreFlags.HasSystemFields);
            world.WheelJointSchema     = SideStoreSchema.Create(
                WheelJointFields.ElemSizes,     StoreFlags.FreeList | StoreFlags.HasSystemFields);
            world.MotorJointSchema     = SideStoreSchema.Create(
                MotorJointFields.ElemSizes,     StoreFlags.FreeList | StoreFlags.HasSystemFields);
            world.MouseJointSchema     = SideStoreSchema.Create(
                MouseJointFields.ElemSizes,     StoreFlags.FreeList | StoreFlags.HasSystemFields);

            world.BodyStateSchema = SideStoreSchema.Create(
                BodyStateFields.ElemSizes, StoreFlags.Transient);
            world.BodySimSchema   = SideStoreSchema.Create(
                BodySimFields.ElemSizes,   StoreFlags.Transient);

            // ──── 6. SideStore Blocks (FreeList / IndexMapped, 仅创建空容器) ────
            // 全部 SideStoreBlock 使用 EcsWorld 的统一 Allocator
            // fixed 块固定 world 中所有 Schema 字段地址, 保证 Store 内部持有的 Schema*
            // 在 Boehm GC 下不被移动 (虽然 Unity Boehm GC 不压缩, 但 C# 编译器要求 fixed)。
            fixed (SideStoreSchema* contactSchemaPtr    = &world.ContactSchema,
                                    islandSchemaPtr     = &world.IslandSchema,
                                    bodyColdSchemaPtr   = &world.BodyColdSchema,
                                    cellTrackerSchemaPtr = &world.CellTrackerSchema,
                                    sensorSchemaPtr     = &world.SensorSchema,
                                    jointGlobalSchemaPtr = &world.JointGlobalSchema,
                                    distanceSchemaPtr   = &world.DistanceJointSchema,
                                    revoluteSchemaPtr   = &world.RevoluteJointSchema,
                                    prismaticSchemaPtr  = &world.PrismaticJointSchema,
                                    weldSchemaPtr       = &world.WeldJointSchema,
                                    wheelSchemaPtr      = &world.WheelJointSchema,
                                    motorSchemaPtr      = &world.MotorJointSchema,
                                    mouseSchemaPtr      = &world.MouseJointSchema,
                                    bodyStateSchemaPtr  = &world.BodyStateSchema,
                                    bodySimSchemaPtr    = &world.BodySimSchema)
            {
                world.ContactStore = ContactStore.Create(
                    world.Allocator, contactSchemaPtr, 1024);
                world.IslandStore  = IslandStore.Create(
                    world.Allocator, islandSchemaPtr, 512);
                world.BodyCold     = SideStoreBlock.CreateIndexMapped(
                    world.Allocator, bodyColdSchemaPtr, world.MaxEntityCapacity);

                // BodyCold 链表/边字段全部初始化为 -1 (NullIndex = 0xFFFFFFFF)。
                // 保证 DFS Split 读取未使用 body 的 HeadContactKey/HeadJointKey 时得到安全的 NullIndex,
                // 而不是 0 或随机值 (0 会被误判为有效 contactKey, 导致越界或无限循环)。
                // int(-1) = 0xFFFFFFFF, MemSet(0xFF) 对 int/int4 数组等价于全部填充 -1。
                UnsafeUtility.MemSet(
                    world.BodyCold.GetArrayRaw(BodyColdFields.IslandId),
                    0xFF,
                    sizeof(int) * world.MaxEntityCapacity);
                UnsafeUtility.MemSet(
                    world.BodyCold.GetArrayRaw(BodyColdFields.IslandPrev),
                    0xFF,
                    sizeof(int) * world.MaxEntityCapacity);
                UnsafeUtility.MemSet(
                    world.BodyCold.GetArrayRaw(BodyColdFields.IslandNext),
                    0xFF,
                    sizeof(int) * world.MaxEntityCapacity);
                UnsafeUtility.MemSet(
                    world.BodyCold.GetArrayRaw(BodyColdFields.HeadContactKey),
                    0xFF,
                    sizeof(int) * world.MaxEntityCapacity);
                UnsafeUtility.MemSet(
                    world.BodyCold.GetArrayRaw(BodyColdFields.HeadJointKey),
                    0xFF,
                    sizeof(int) * world.MaxEntityCapacity);
                UnsafeUtility.MemSet(
                    world.BodyCold.GetArrayRaw(BodyColdFields.NoCollideBodyIds),
                    0xFF,
                    16 * world.MaxEntityCapacity);

                world.CellTracker  = CellTrackerStore.Create(
                    world.Allocator, cellTrackerSchemaPtr, 1024);
                world.SensorStore  = SensorStore.Create(
                    world.Allocator, sensorSchemaPtr, 256);

                world.JointStore = JointStore.Create(
                    world.Allocator,
                    jointGlobalSchemaPtr,
                    distanceSchemaPtr,  revoluteSchemaPtr,
                    prismaticSchemaPtr, weldSchemaPtr,
                    wheelSchemaPtr,     motorSchemaPtr,
                    mouseSchemaPtr,
                    initialCapacityPerType: 64);

                // ──── 7. Transient Blocks (每帧 Reset + Gather, 含哨兵 index 0) ────
                world.BodyStateBlock = SideStoreBlock.CreateTransient(
                    world.Allocator, bodyStateSchemaPtr, 4096);
                world.BodySimBlock   = SideStoreBlock.CreateTransient(
                    world.Allocator, bodySimSchemaPtr, 4096);
            }

            // 哨兵初始化 (index 0 = NullSimIndex): Static body 引用此处, 全零速度 + InvMass=0
            BodyStateSoA.InitializeSentinel(ref world.BodyStateBlock);
            BodySimSoA.InitializeSentinel(ref world.BodySimBlock);

            // ──── 8. BroadPhase ────
            world.BroadPhase = PerCellBVHArray.Create(
                settings.GridW, settings.GridH, settings.GridCellSize,
                estimatedStaticPerCell: 64, estimatedDynamicPerCell: 64,
                Unity.Collections.Allocator.Persistent);

            // ──── 9. 其他 Transient (NarrowPhaseBuffers + Events) ────
            int cellCount = world.BroadPhase.CellCount;
            world.BroadPhasePairs = BroadPhasePairCache.Create(
                cellCount, NarrowPhaseConstants.DefaultMaxPairsPerCell, Unity.Collections.Allocator.Persistent);
            world.NarrowPhaseBuffers = TransientNarrowPhaseBuffers.Create(cellCount);
            world.Events = EventBuffers.Create(
                contactCapacity: 256, sensorCapacity: 64, bodyCapacity: 1024);

            // ──── 10. M02 管线瞬态 (RequestBuffers, MovedLists, EnlargeBuffer, 输出, DirtyLists) ────
            world.RequestBuffers = PerCellRequestBuffers.Create(cellCount, 64, Unity.Collections.Allocator.Persistent);
            world.MovedLists = CellMovedLists.Create(cellCount, 128, Unity.Collections.Allocator.Persistent);
            world.ChangedShapes = ChangedShapeBuffer.Create(1024, Unity.Collections.Allocator.Persistent);
            world.EnlargeBuffer = EnlargeRequestBuffer.Create(cellCount, 64, Unity.Collections.Allocator.Persistent);
            long halfMarginRaw = (settings.FatAABBMargin / new FP(2)).RawValue;
            long halfMarginSq  = (halfMarginRaw * halfMarginRaw) >> 32;
            world.RefitDirtyFlags = ChunkRefitDirtyFlagsBuffer.Create(
                256, halfMarginSq, Unity.Collections.Allocator.Persistent);
            world.DispatchTable = CollideDispatch.CreateTable();
            world.GatherLookupCache = GatherLookup.Build();
            world.EntityStorePtr = world.EcsWorld.EntityStorePtr;
            world.ArchetypesPtr = world.EcsWorld.GetArchetype(0);

            // DD + DS 共 2 * MaxPairsPerCell 个候选对; Sensor 按 1/4 估算
            int contactOutputCap = NarrowPhaseConstants.DefaultMaxPairsPerCell * 2;
            int sensorOutputCap  = NarrowPhaseConstants.DefaultMaxPairsPerCell / 2;
            world.CellContactOutputs = (CellContactOutput*)UnsafeUtility.Malloc(
                sizeof(CellContactOutput) * cellCount, 64, Unity.Collections.Allocator.Persistent);
            world.CellSensorOutputs = (CellSensorOutput*)UnsafeUtility.Malloc(
                sizeof(CellSensorOutput) * cellCount, 64, Unity.Collections.Allocator.Persistent);
            for (int i = 0; i < cellCount; i++)
            {
                world.CellContactOutputs[i] = CellContactOutput.Create(contactOutputCap, Unity.Collections.Allocator.Persistent);
                world.CellSensorOutputs[i]  = CellSensorOutput.Create(sensorOutputCap, Unity.Collections.Allocator.Persistent);
            }

            world.DirtyCellIndices = (int*)UnsafeUtility.Malloc(
                sizeof(int) * cellCount, 64, Unity.Collections.Allocator.Persistent);
            world.DirtyCellCount = 0;

            // BVHRefit per-slot entries 缓存 (4 个指针, Persistent)
            world.RefitSlotEntries = (byte**)UnsafeUtility.Malloc(
                sizeof(byte*) * 4, 64, Unity.Collections.Allocator.Persistent);
            for (int i = 0; i < 4; i++) world.RefitSlotEntries[i] = null;

            // ──── 11. Profile + Callbacks (默认零/null) ────
            world.Profile = default;
            world.IsLocked = false;
            world.CustomFilterCallback = default;
            world.PreSolveCallback     = default;
            world.FrictionCallback     = default;
            world.RestitutionCallback  = default;
        }

        // ════════════════════════════════════════════════════════════════════
        //  Dispose (PhysicsWorld.md §3)
        // ════════════════════════════════════════════════════════════════════

        /// <summary>
        /// 释放 PhysicsWorld 所有原生内存。
        /// <para>释放顺序与 Create 相反 (PhysicsWorld.md §3), 确保依赖关系安全:</para>
        /// <para>Transient → BroadPhase → SideStore Blocks → IndexMapped 数组 →</para>
        /// <para>Schemas → EcsWorld (释放 Body/Companion Chunk + ChunkAllocator)。</para>
        /// <para>SideStore 必须在 EcsWorld 之前释放, 因为 EcsWorld.Dispose 会销毁 ChunkAllocator。</para>
        /// <para>功能: 释放所有原生内存, 避免内存泄漏。必须在 PhysicsWorldSystem.OnDestroy 中调用。</para>
        /// </summary>
        public void Dispose()
        {
            // ──── M02 管线瞬态 ────
            if (DirtyCellIndices != null)
            {
                UnsafeUtility.Free(DirtyCellIndices, Unity.Collections.Allocator.Persistent);
                DirtyCellIndices = null;
            }
            if (RefitSlotEntries != null)
            {
                for (int i = 0; i < 4; i++)
                {
                    if (RefitSlotEntries[i] != null)
                    {
                        UnsafeUtility.Free(RefitSlotEntries[i], Unity.Collections.Allocator.TempJob);
                        RefitSlotEntries[i] = null;
                    }
                }
                UnsafeUtility.Free(RefitSlotEntries, Unity.Collections.Allocator.Persistent);
                RefitSlotEntries = null;
            }

            int cellCount = BroadPhase.CellCount;
            if (CellContactOutputs != null)
            {
                for (int i = 0; i < cellCount; i++)
                {
                    if (CellContactOutputs[i].Candidates != null)
                        UnsafeUtility.Free(CellContactOutputs[i].Candidates, Unity.Collections.Allocator.Persistent);
                }
                UnsafeUtility.Free(CellContactOutputs, Unity.Collections.Allocator.Persistent);
                CellContactOutputs = null;
            }
            if (CellSensorOutputs != null)
            {
                for (int i = 0; i < cellCount; i++)
                {
                    if (CellSensorOutputs[i].ShapeIdA != null)
                        UnsafeUtility.Free(CellSensorOutputs[i].ShapeIdA, Unity.Collections.Allocator.Persistent);
                    if (CellSensorOutputs[i].ShapeIdB != null)
                        UnsafeUtility.Free(CellSensorOutputs[i].ShapeIdB, Unity.Collections.Allocator.Persistent);
                }
                UnsafeUtility.Free(CellSensorOutputs, Unity.Collections.Allocator.Persistent);
                CellSensorOutputs = null;
            }

            EnlargeBuffer.Dispose();
            RefitDirtyFlags.Dispose();
            MovedLists.Dispose();
            ChangedShapes.Dispose();
            RequestBuffers.Dispose();

            // ──── Transient ────
            Events.Dispose();
            NarrowPhaseBuffers.Dispose();
            BodySimBlock.Dispose();
            BodyStateBlock.Dispose();

            // ──── BroadPhase ────
            BroadPhasePairs.Dispose();
            BroadPhase.Dispose();

            // ──── SideStore Blocks (内部调用 Allocator->ReleaseCompanion) ────
            JointStore.Dispose();
            ContactStore.Dispose();
            IslandStore.Dispose();
            CellTracker.Dispose();
            SensorStore.Dispose();
            BodyCold.Dispose();

            // ──── IndexMapped 扁平数组 (归还到统一 Allocator) ────
            if (BodyMassRevisions != null)
            {
                Allocator->ReleaseCompanion(
                    (byte*)BodyMassRevisions, _bodyMassRevisionsBytes);
                BodyMassRevisions = null;
            }

            if (EntityToSim != null)
            {
                Allocator->ReleaseCompanion(
                    (byte*)EntityToSim, _entityToSimBytes);
                EntityToSim = null;
            }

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
            JointGlobalSchema.Dispose();
            BodyStateSchema.Dispose();
            BodySimSchema.Dispose();

            // ──── EcsWorld (最后释放: Body/Companion Chunks + ChunkAllocator) ────
            EcsWorld.Dispose();
            Allocator = null;
        }

        // ════════════════════════════════════════════════════════════════════
        //  Step (PhysicsWorld.md §8)
        // ════════════════════════════════════════════════════════════════════

        /// <summary>
        /// 执行一个物理步。设置 dt 后触发 PhysicsSystemGroup 14 步管线。
        /// <para>PhysicsWorld.Step 仅设置参数并触发管线, 不直接包含物理逻辑。</para>
        /// <para>管线编排详见 PhysicsSystemGroup 设计文档。</para>
        /// <para>功能: 物理步进入口 — 设置时间参数 → 锁定 → 执行 14 步管线 → 解锁。</para>
        /// </summary>
        /// <param name="dt">当前帧时间步长 (定点数)</param>
        public void Step(FP dt)
        {
            Settings.UpdateDerivedFields(dt);
            Profile.Reset();

            ArchetypeCount = EcsWorld.ArchetypeCount;
            ArchetypesPtr = EcsWorld.GetArchetype(0);

            IsLocked = true;

            PhysicsSystemGroup.Update(ref this);

            IsLocked = false;
            StepFrameIndex++;
        }

        // ════════════════════════════════════════════════════════════════════
        //  容量管理 (PhysicsWorld.md §SideStoreBlock 扩容策略)
        // ════════════════════════════════════════════════════════════════════

        /// <summary>
        /// 确保 EntityIndex 映射表容量足够。当 ECS 扩容时调用。
        /// <para>扩容 BodyMassRevisions / EntityToSim 到新的 MaxEntityCapacity。</para>
        /// <para>BodyCold 扩容由 SideStoreBlock.EnsureCapacity 自动处理。</para>
        /// <para>功能: 索引映射表容量管理 — CreateBody 时检查是否需要扩容。</para>
        /// </summary>
        /// <param name="minCapacity">所需最小容量</param>
        public void EnsureEntityCapacity(int minCapacity)
        {
            if (minCapacity <= MaxEntityCapacity)
                return;

            int newCapacity = MaxEntityCapacity;
            while (newCapacity < minCapacity)
                newCapacity *= 2;

            // ── BodyMassRevisions 扩容 (通过统一 Allocator 重新分配) ──
            int newRevBytes = Align64(newCapacity * sizeof(ushort));
            var newRevisions = (ushort*)Allocator->AllocateCompanion(newRevBytes);
            UnsafeUtility.MemCpy(newRevisions, BodyMassRevisions, _bodyMassRevisionsBytes);
            Allocator->ReleaseCompanion((byte*)BodyMassRevisions, _bodyMassRevisionsBytes);
            BodyMassRevisions = newRevisions;
            _bodyMassRevisionsBytes = newRevBytes;

            // ── EntityToSim 扩容 ──
            int newSimBytes = Align64(newCapacity * sizeof(int));
            var newSimMap = (int*)Allocator->AllocateCompanion(newSimBytes);
            UnsafeUtility.MemCpy(newSimMap, EntityToSim, _entityToSimBytes);
            Allocator->ReleaseCompanion((byte*)EntityToSim, _entityToSimBytes);
            EntityToSim = newSimMap;
            _entityToSimBytes = newSimBytes;

            MaxEntityCapacity = newCapacity;
        }

        // ════════════════════════════════════════════════════════════════════
        //  Shape 生命周期 API (统一入口: 写入 Companion + 自动注册 Sensor)
        //  对应文档: Docs/Modules/Infrastructure/ShapeStore.md §生命周期
        // ════════════════════════════════════════════════════════════════════

        /// <summary>
        /// 在 Body 质量属性或形状集合发生变化后递增其 MassRevision, 供关节 Prepare 与缓存快照比对。
        /// <para>功能: M05 BodyMassRevisions 合约 — 与 JointGlobalFields.MassRevisionSnap* 联合使用。</para>
        /// </summary>
        /// <param name="bodyEntityIndex">Body 的 ECS EntityIndex (&gt;0 且 &lt; MaxEntityCapacity)</param>
        public void BumpBodyMassRevision(int bodyEntityIndex)
        {
            if (BodyMassRevisions == null)
                return;
            if (bodyEntityIndex <= 0 || bodyEntityIndex >= MaxEntityCapacity)
                return;
            unchecked
            {
                BodyMassRevisions[bodyEntityIndex]++;
            }
        }

        /// <summary>
        /// 创建 Shape: 写入 Companion 数据 (ShapeBP + ShapeMat + ShapeCold) 并自动注册 Sensor。
        /// <para>功能: 统一的 Shape 初始化入口。调用后该 Shape 立即参与 BroadPhase/NarrowPhase。
        /// 若 ShapeBP.Flags 包含 IsSensor, 自动分配 SensorStore 槽位并注册 SensorIndexMap,
        /// 后续 MergeSensorsJob 即可正确定位该 sensor 的 overlap 数据。</para>
        /// <para>调用时机: Body Entity 创建完成后, 对其每个 Shape Slot 调用一次。</para>
        /// <para>前置条件: Body Entity 已通过 EcsWorld.CreateEntity 创建, 且 Archetype 包含目标 Companion Slot。</para>
        /// </summary>
        /// <param name="entityIndex">Body Entity 的 ECS EntityIndex</param>
        /// <param name="slotIndex">Shape 在 Body 上的 Companion Slot 编号 (0-3)</param>
        /// <param name="bp">BroadPhase 热数据 (ShapeType, Flags, Filter, LocalAABB)</param>
        /// <param name="mat">表面材质 (Friction, Restitution, RollingResistance, TangentSpeed)</param>
        /// <param name="cold">冷数据 (Density, Centroid, FatAABB, CellTrackerId, Revision, UserData)</param>
        /// <returns>ShapeHandle (含正确的 EntityIndex, SlotIndex, WorldIndex, Revision)</returns>
        public ShapeHandle CreateShape(int entityIndex, int slotIndex,
            in ShapeBP bp, in ShapeMat mat, in ShapeCold cold)
        {
            // ── 写入 Companion Chunk (通过 CompanionLayouts 偏移访问) ──
            EntityInfo* info = EntityStorePtr->GetInfoUnchecked(entityIndex);
            Archetype* arch = &ArchetypesPtr[info->ArchetypeIndex];
            ArchetypeChunk chunk = arch->GetChunk(info->ChunkIndex);
            int row = info->RowInChunk;

            byte* companion = chunk.GetCompanionSlot(slotIndex);
            ShapeBP* bpArr = (ShapeBP*)(companion + arch->CompanionLayouts[0].Offset);
            ShapeMat* matArr = (ShapeMat*)(companion + arch->CompanionLayouts[1].Offset);
            ShapeCold* coldArr = (ShapeCold*)(companion + arch->CompanionLayouts[2].Offset);

            ShapeCold shapeCold = cold;
            if (shapeCold.CellTrackerId < 0)
            {
                shapeCold.CellTrackerId = CellTracker.Allocate();
            }
            shapeCold.FatMinX = int.MaxValue;
            shapeCold.FatMinY = int.MaxValue;
            shapeCold.FatMaxX = int.MinValue;
            shapeCold.FatMaxY = int.MinValue;

            bpArr[row] = bp;
            matArr[row] = mat;
            coldArr[row] = shapeCold;

            // ── Sensor 自动注册 ──
            int packedShapeId = (entityIndex & 0x00FFFFFF) | ((slotIndex & 0xFF) << 24);
            if ((bp.Flags & (byte)ShapeBPFlags.IsSensor) != 0)
            {
                SensorStore.AllocateSensor(packedShapeId, entityIndex, shapeCold.Revision, bp.Flags);
            }

            BumpBodyMassRevision(entityIndex);

            return new ShapeHandle(entityIndex, slotIndex, Settings.WorldIndex, shapeCold.Revision);
        }

        /// <summary>
        /// 销毁 Shape: 清理 Sensor 注册 (若为 Sensor) 并标记 Companion 数据无效。
        /// <para>功能: 统一的 Shape 销毁入口。若该 Shape 为 Sensor, 自动注销 SensorStore 槽位
        /// 并为仍在重叠的 visitor 补发 SensorEndTouchEvent。</para>
        /// <para>调用时机: 销毁 Body Entity 前对其每个 Shape Slot 调用, 或单独移除某个 Shape 时调用。</para>
        /// </summary>
        /// <param name="shapeHandle">要销毁的 Shape 的句柄 (CreateShape 返回值)</param>
        public void DestroyShape(ShapeHandle shapeHandle)
        {
            int entityIndex = shapeHandle.EntityIndex;
            int slotIndex = shapeHandle.SlotIndex;
            int packedShapeId = (entityIndex & 0x00FFFFFF) | ((slotIndex & 0xFF) << 24);

            // ── Sensor 自动注销 ──
            if (SensorStore.SensorIndexMap.TryGetValue(packedShapeId, out int sensorIdx))
            {
                SensorStore.DestroySensor(sensorIdx, shapeHandle, ref Events.SensorEndEvents);
            }

            // ── 递增 Revision 防止悬空句柄 (ShapeCold.Revision++) ──
            EntityInfo* info = EntityStorePtr->GetInfoUnchecked(entityIndex);
            if (info->ArchetypeIndex >= 0)
            {
                Archetype* arch = &ArchetypesPtr[info->ArchetypeIndex];
                ArchetypeChunk chunk = arch->GetChunk(info->ChunkIndex);
                byte* companion = chunk.GetCompanionSlot(slotIndex);
                if (companion != null)
                {
                    int coldOffset = arch->CompanionLayouts[2].Offset;
                    ShapeCold* coldArr = (ShapeCold*)(companion + coldOffset);
                    coldArr[info->RowInChunk].Revision++;
                }
            }

            BumpBodyMassRevision(entityIndex);
        }

        // ════════════════════════════════════════════════════════════════════
        //  Sensor Shape 内部注册/注销 (低级 API, CreateShape/DestroyShape 内部调用)
        //  对应文档: Docs/Modules/Infrastructure/SensorStore.md §生命周期
        // ════════════════════════════════════════════════════════════════════

        /// <summary>
        /// 低级 API: 直接注册 Sensor Shape 到 SensorStore (不写 Companion)。
        /// <para>功能: 当调用方已自行写入 Companion 数据时使用。推荐使用 CreateShape 替代。</para>
        /// </summary>
        /// <param name="packedShapeId">Sensor Shape 的 PackedShapeId: EntityIndex(24)|SlotIndex(8)</param>
        /// <param name="bodyEntityIndex">所属 Body 的 ECS EntityIndex</param>
        /// <param name="shapeGeneration">Shape 版本号 (ShapeCold.Revision)</param>
        /// <param name="shapeBPFlags">ShapeBP.Flags 原始值 (ShapeBPFlags 枚举)</param>
        /// <returns>SensorStore 内部槽位索引</returns>
        public int RegisterSensorShape(int packedShapeId, int bodyEntityIndex, ushort shapeGeneration,
            byte shapeBPFlags)
        {
            return SensorStore.AllocateSensor(packedShapeId, bodyEntityIndex, shapeGeneration, shapeBPFlags);
        }

        /// <summary>
        /// 低级 API: 直接注销 Sensor Shape (不改 Companion)。
        /// <para>功能: 当调用方已自行管理 Companion 数据时使用。推荐使用 DestroyShape 替代。</para>
        /// </summary>
        /// <param name="sensorStoreIdx">RegisterSensorShape 返回的槽位索引</param>
        /// <param name="sensorShapeHandle">Sensor 方的 ShapeHandle (补发 End 事件构造用)</param>
        public void UnregisterSensorShape(int sensorStoreIdx, ShapeHandle sensorShapeHandle)
        {
            SensorStore.DestroySensor(sensorStoreIdx, sensorShapeHandle,
                ref Events.SensorEndEvents);
        }

        // ════════════════════════════════════════════════════════════════════
        //  事件消费 API (M04 EventConsumerAPI)
        //  PhysicsWorld.md §EventConsumerAPI
        // ════════════════════════════════════════════════════════════════════

        /// <summary>
        /// 获取当前帧的接触事件。仅在 Step 完成后至下次 Step 前有效。
        /// <para>返回的 ReadOnly 视图为原 NativeList 的子切片, 零分配。</para>
        /// <para>功能: M04 用户侧事件消费入口 — 读取 Contact begin/end/hit 事件。</para>
        /// </summary>
        /// <returns>当前帧接触事件的只读视图</returns>
        public ContactEvents GetContactEvents()
        {
            return new ContactEvents
            {
                BeginEvents = Events.ContactBeginEvents.AsArray().AsReadOnly(),
                BeginCount = Events.ContactBeginEvents.Length,
                EndEvents = Events.ContactEndEvents.AsArray().AsReadOnly(),
                EndCount = Events.ContactEndEvents.Length,
                HitEvents = Events.ContactHitEvents.AsArray().AsReadOnly(),
                HitCount = Events.ContactHitEvents.Length,
            };
        }

        /// <summary>
        /// 获取当前帧的 Sensor 事件。仅在 Step 完成后至下次 Step 前有效。
        /// <para>功能: M04 用户侧事件消费入口 — 读取 Sensor begin/end 事件。</para>
        /// </summary>
        /// <returns>当前帧 Sensor 事件的只读视图</returns>
        public SensorEvents GetSensorEvents()
        {
            return new SensorEvents
            {
                BeginEvents = Events.SensorBeginEvents.AsArray().AsReadOnly(),
                BeginCount = Events.SensorBeginEvents.Length,
                EndEvents = Events.SensorEndEvents.AsArray().AsReadOnly(),
                EndCount = Events.SensorEndEvents.Length,
            };
        }

        /// <summary>
        /// 获取当前帧的 body 移动事件。仅在 Step 完成后至下次 Step 前有效。
        /// <para>功能: M04 用户侧事件消费入口 — 读取所有 awake body 的 transform 更新。</para>
        /// </summary>
        /// <returns>当前帧 body 移动事件的只读视图</returns>
        public BodyEvents GetBodyEvents()
        {
            return new BodyEvents
            {
                MoveEvents = Events.BodyMoveEvents.AsArray().AsReadOnly(),
                MoveCount = Events.BodyMoveEvents.Length,
            };
        }

        // ════════════════════════════════════════════════════════════════════
        //  内部工具
        // ════════════════════════════════════════════════════════════════════

        /// <summary>
        /// 将偏移向上对齐到 64 字节边界。
        /// <para>功能: 内存分配对齐辅助 — 保证数组起始 64B 对齐, 避免 cache-line split。</para>
        /// </summary>
        /// <param name="value">待对齐的字节数</param>
        /// <returns>对齐后的字节数 (≥ value, 且为 64 的倍数)</returns>
        private static int Align64(int value)
        {
            return (value + 63) & ~63;
        }
    }
}
