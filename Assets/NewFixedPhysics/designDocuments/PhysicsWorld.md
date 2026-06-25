# PhysicsWorld

## 开头综述

- 类型: `struct`
- 命名空间: `CustomECS.Physics`
- 说明: 物理世界全局容器。unsafe struct, 零 GC, Burst 兼容。 持有所有 Store 引用、全局设置、回调注册。 由 PhysicsWorldSystem.OnCreate 调用 PhysicsWorld.Create 创建, 存储在 ECS Singleton 组件中, 各 System 通过 ref 访问。 对标 Box2D v3 b2World (但以性能优先重新设计数据结构)。<br>PhysicsWorld 的 M05 关节扩展方法 (创建/销毁 + 运行时参数配置)。 setter 修改配置列后清零对应暖冲量并 Wake 关联 island。
- 源码位置:
  - [Core/PhysicsWorld.cs:29](../Core/PhysicsWorld.cs)
  - [Core/PhysicsWorld.M05.cs:17](../Core/PhysicsWorld.M05.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `EcsWorld` | EcsWorld | 数据成员，供类型方法读取或更新。 |
| `Allocator` | ChunkAllocator* | ECS 世界。管理 Body Archetype + Companion Chunk + Entity 生命周期。 内部持有 ChunkAllocator (非托管堆), 作为统一内存后端。 Body Chunk / Companion Chunk / SideStoreBlock 全部由 EcsWorld 的 ChunkAllocator 管理。 功能: ECS 内存后端 — CreateBody/DestroyBody 通过此访问 ECS 层。 |
| `ContactSchema` | SideStoreSchema | 统一内存分配器指针。指向 EcsWorld 内部的 ChunkAllocator (非托管堆, UnsafeUtility.Malloc)。 Body Chunk + Companion Chunk + 全部 SideStoreBlock 由同一分配器管理。 Create 时从 EcsWorld.ChunkAllocatorPtr 获取, 指针生命周期 = EcsWorld 生命周期。 Burst 兼容 (原始指针, 无 managed object 访问)。 功能: SideStoreBlock / IndexMapped 数组 的 Allocate/EnsureCapacity/Release 入口。 |
| `IslandSchema` | SideStoreSchema | [ContactStore](ContactStore.md) SoA 字段布局。 功能: 定义 Contact SoA 内存布局元数据, FreeList + HasSystemFields 模式。 |
| `BodyColdSchema` | SideStoreSchema | [IslandStore](IslandStore.md) SoA 字段布局 (1 字段: [Island](Island.md) 64B struct)。 功能: 定义 [Island](Island.md) SoA 内存布局元数据。 |
| `CellTrackerSchema` | SideStoreSchema | BodyColdData SoA 字段布局 (15 字段, IndexMapped 模式)。 功能: 定义 Body 冷数据 SoA 内存布局元数据。 |
| `SensorSchema` | SideStoreSchema | [CellTrackerStore](CellTrackerStore.md) SoA 字段布局 (4 字段: ProxyKeys 16B + CellIndices 16B + CellCounts 1B + TreeTypes 1B)。 功能: 定义 CellTracker SoA 内存布局元数据。每 Shape 34B。 |
| `DistanceJointSchema` | SideStoreSchema | [SensorStore](SensorStore.md) SoA 字段布局 (FreeList 模式)。 功能: 定义 Sensor SoA 内存布局元数据。 |
| `RevoluteJointSchema` | SideStoreSchema | Distance Joint SoA 字段布局。 |
| `PrismaticJointSchema` | SideStoreSchema | Revolute Joint SoA 字段布局。 |
| `WeldJointSchema` | SideStoreSchema | Prismatic Joint SoA 字段布局。 |
| `WheelJointSchema` | SideStoreSchema | Weld Joint SoA 字段布局。 |
| `MotorJointSchema` | SideStoreSchema | Wheel Joint SoA 字段布局。 |
| `MouseJointSchema` | SideStoreSchema | Motor Joint SoA 字段布局。 |
| `JointGlobalSchema` | SideStoreSchema | Mouse Joint SoA 字段布局。 |
| `BodyStateSchema` | SideStoreSchema | 全局关节岛图/边链表 SoA 字段布局 (扁平 jointId, M03A [IslandGraph](IslandGraph.md) + M05 衔接)。 功能: `GlobalJointBlock` 的 Schema, 与七种 Per-Type 池并行。 |
| `BodySimSchema` | SideStoreSchema | [BodyStateSoA](BodyStateSoA.md) 字段布局 (Transient 模式, 速度+delta)。 功能: 定义 Solver 瞬态 body 状态的 SoA 布局。 |
| `ContactStore` | [ContactStore](ContactStore.md) | [BodySimSoA](BodySimSoA.md) 字段布局 (Transient 模式, 质量/阻尼/力/标志)。 功能: 定义 Solver 瞬态 body 常量的 SoA 布局。 |
| `JointStore` | [JointStore](JointStore.md) | 接触存储 (FreeList 模式)。NarrowPhase 创建/更新, Solver 读取, [Island](Island.md) 链接。 内含 SideStoreBlock + ContactMap (NativeHashMap)。 功能: 管理全部活跃碰撞接触的 SoA 数据。 |
| `IslandStore` | [IslandStore](IslandStore.md) | 关节存储 (7 × FreeList 模式 Pool)。Per-Type SoA + 统一 AwakeJointRefs 密集列表。 功能: 管理 7 种关节类型各自的 SoA 数据和生命周期。 |
| `CellTracker` | [CellTrackerStore](CellTrackerStore.md) | 岛屿存储 (FreeList 模式)。管理 [Island](Island.md) 分配/合并/分裂/休眠。 内含 SideStoreBlock + AwakeIslands 列表 + DirtyIslandIds。 功能: 约束图连通分量管理, 休眠粒度控制。 |
| `SensorStore` | [SensorStore](SensorStore.md) | per-Shape Cell 跟踪 (FreeList 模式)。BVH proxy 管理。 功能: 存储每个 Shape 在 BroadPhase Grid 中的 proxy 信息。 |
| `BodyCold` | SideStoreBlock | 传感器存储 (FreeList 模式)。每个 Sensor shape 一个槽位。 双缓冲 Overlap 数组 + 排序 merge 检测 Begin/End 事件。 功能: 管理 Sensor 重叠检测和 Begin/End 事件生成。 |
| `BodyMassRevisions` | ushort* | Body 冷数据 (IndexMapped 模式, 按 EntityIndex 直接索引)。 [Island](Island.md) 链表 + 边链表头 + LocalCenter + Sleep + UserData。 功能: 存储 Body 的非热路径数据, island 遍历等随机访问场景。 |
| `BroadPhase` | [PerCellBVHArray](PerCellBVHArray.md) | per-body Mass Revision 计数器。Shape 增删/质量重算时自增。 按 EntityIndex 索引, 容量跟随 MaxEntityCapacity。 通过 Allocator->AllocateCompanion 分配, 64B 对齐。 功能: Joint 缓存 Body 数据的版本检测 — Prepare 时比较决定是否刷新。 |
| `BroadPhasePairs` | [BroadPhasePairCache](BroadPhasePairCache.md) | Grid + per-Cell 双树 BVH (Static + Dynamic)。 BroadPhase Pre-A 增量更新, Phase B per-Cell NarrowPhase 查询。 功能: 空间加速结构, 碰撞候选对生成的入口。 |
| `RequestBuffers` | [PerCellRequestBuffers](PerCellRequestBuffers.md) | per-Cell persistent BroadPhase candidate-pair cache. |
| `MovedLists` | [CellMovedLists](CellMovedLists.md) | per-Cell BVH 更新请求缓冲 (Pre-A 写入 → Phase A 消费)。帧间复用。 |
| `ChangedShapes` | [ChangedShapeBuffer](ChangedShapeBuffer.md) | per-Cell Moved Shape 列表 (Phase A 写入 → Phase B 消费)。帧间复用。 |
| `EnlargeBuffer` | [EnlargeRequestBuffer](EnlargeRequestBuffer.md) | Pre-A → Post-A staging: tracker 布局变化的 Shape 列表 (Pre-A 写入 → Post-A 消费)。帧间复用。 功能: [FatAABBComputeJob](FatAABBComputeJob.md) 追加 ChangedShapes → [CellTrackerFinalizeJob](CellTrackerFinalizeJob.md) 消费重建 tracker slot。 |
| `RefitDirtyFlags` | [ChunkRefitDirtyFlagsBuffer](ChunkRefitDirtyFlagsBuffer.md) | BVH Refit 膨胀请求缓冲 (Phase R1 写入 → Phase R2 消费)。帧间复用。 |
| `DispatchTable` | [CollideDispatchTable](CollideDispatchTable.md) | per-Chunk Solver 位移标记 (Scatter/CCD 写入 → BVHRefit R1 读取)。帧间复用。 |
| `GatherLookupCache` | [GatherLookup](GatherLookup.md) | 碰撞分发表 (Burst FunctionPointer, NarrowPhase 使用)。Create 时初始化。 |
| `EntityStorePtr` | EntityStore* | Phase B EnsureGathered 查找表 (BitIndex 缓存, 主线程 Build → Job 只读)。 |
| `ArchetypesPtr` | Archetype* | EntityStore 原始指针 (Burst Job 用, 从 EcsWorld.EntityStorePtr 缓存)。 |
| `ArchetypeCount` | int | Archetype 数组起始指针 (Burst Job 用, 从 EcsWorld.GetArchetype(0) 缓存)。 |
| `CellContactOutputs` | [CellContactOutput](CellContactOutput.md)* | 当前 Archetype 数量 (EcsWorld.ArchetypeCount 缓存, 每帧 Step 前更新)。 |
| `CellSensorOutputs` | [CellSensorOutput](CellSensorOutput.md)* | per-Cell NarrowPhase 碰撞输出 [CellCount]。per-Cell Job 独占写。 |
| `DirtyCellIndices` | int* | per-Cell Sensor 重叠输出 [CellCount]。per-Cell Job 独占写。 |
| `DirtyCellCount` | int | Dirty Cell 索引紧凑数组 (Phase A/B 共享)。容量 = CellCount。 |
| `RefitSlotEntries` | byte** | Dirty Cell 数量 (PreACollectJob 写入)。 |
| `SolverBodyCount` | int | BVHRefit Phase R1 per-slot [RefitChunkEntry](RefitChunkEntry.md) 指针缓存。 byte** 指向 4 个 [RefitChunkEntry](RefitChunkEntry.md)* 的数组 (Persistent 分配)。 每帧 R1 调度时写入 Allocator.TempJob 分配的 entries 指针, 下帧 Execute 开头释放, 避免 R1 → R2 链式调度中提前释放。null 表示该 slot 无 entries。 |
| `SolverTempAwakeIslandIds` | long | 本帧 Solver 活跃 body 数 (不含 index 0 哨兵)。 [SolverPipeline](SolverPipeline.md).Execute (#04 Gather) 写入; [CCDSystem](CCDSystem.md) (#10), ClearSpeedFlags, [BodyMoveCollectionSystem](BodyMoveCollectionSystem.md) (#14) 等后续步骤读取。 有效 SoA 索引范围: [1, SolverBodyCount]。 |
| `SolverTempIslandToSimStart` | long | [SolverPipeline](SolverPipeline.md) 临时数据: AwakeIslandIds 指针 (Allocator.TempJob)。 存储为 long (unsafe int*), 被 Sort/Gather/Prepare/Solver 读取, 调用方在 Complete② 后通过 ReleaseSolverTempData UnsafeUtility.Free。 |
| `SolverTempArchChunkBase` | long | [SolverPipeline](SolverPipeline.md) 临时数据: IslandToSimStart 指针 (Allocator.TempJob)。 存储为 long (unsafe int*), 被 Sort(写)/Gather(读) 使用, 调用方在 Complete② 后通过 ReleaseSolverTempData UnsafeUtility.Free。 |
| `SolverTempScatterRotationDiagnostics` | long | [SolverPipeline](SolverPipeline.md) 临时数据: ArchChunkBase 指针 (Allocator.TempJob)。 存储为 long (unsafe int*), 调用方在 Complete② 后 UnsafeUtility.Free。 |
| `SolverTempBodyStateDiagnostics` | long | Temporary ScatterFinalize rotation diagnostics pointer (Allocator.TempJob). |
| `BodyStateBlock` | SideStoreBlock | Temporary Solver BodyState diagnostics pointer (Allocator.TempJob). |
| `BodySimBlock` | SideStoreBlock | Solver 瞬态 body 状态 SideStoreBlock (Transient 模式, 由统一 ChunkAllocator 管理)。 每帧 Reset + Gather 填充。存储速度 + delta + 约束相关数据。 SimIndex 0 为哨兵 (全零, Static body 引用此处)。 功能: TGS 子步求解过程中的 body 可变状态的物理内存持有者。 Solver 使用时通过 `FromBlock` 提取视图 struct 消费。 |
| `IsLocked` | bool | Solver 瞬态 body 常量 SideStoreBlock (Transient 模式, 由统一 ChunkAllocator 管理)。 每帧 Reset + Gather 填充。存储质量/阻尼/力/[Transform](Transform.md)/标志。 SimIndex 0 为哨兵。 功能: TGS 子步求解过程中的 body 只读常量的物理内存持有者。 Solver 使用时通过 `FromBlock` 提取视图 struct 消费。 |
| `EntityToSim` | int* | Step 执行期间为 true, 禁止结构性 Body/Shape 变更。 所有 L1/L2 级别 Setter 在入口 assert(!IsLocked)。 PreSolve 回调中仅允许 ContactSim 材质直写。 功能: 防止 Step 期间非法修改 — Runtime API 入口守卫。 |
| `NarrowPhaseBuffers` | [TransientNarrowPhaseBuffers](TransientNarrowPhaseBuffers.md) | EntityIndex → SimIndex 映射表。Gather 阶段填充。 长度 = MaxEntityCapacity。未分配的 body 值为 0 (NullSimIndex, 指向哨兵)。 通过 Allocator->AllocateCompanion 分配, 64B 对齐。 功能: ECS EntityIndex 到求解器密集 SoA 索引的转换。 |
| `Events` | [EventBuffers](EventBuffers.md) | per-Cell NarrowPhase 瞬态缓冲区。每帧 Phase B 写入候选碰撞对, [MergeContactsJob](MergeContactsJob.md) 消费。per-Cell 独立缓冲, L1 驻留。 功能: BroadPhase → NarrowPhase 候选碰撞对的帧间传递缓冲。 |
| `Settings` | [PhysicsSettings](PhysicsSettings.md) | 事件缓冲区。ContactBegin/End, SensorBegin/End, HitEvent。 每帧由 [EventCollectorJob](EventCollectorJob.md) 填充, Step 结束后由用户消费。 功能: 物理事件收集和用户消费的帧间缓冲。 |
| `StepFrameIndex` | int | 全局物理设置。包含子步数、重力、休眠阈值、BroadPhase 参数等。 功能: 全局参数配置 — Step 期间各 System 通过 ref readonly 访问。 |
| `Profile` | [PhysicsProfile](PhysicsProfile.md) | Zero-based physics frame index. Incremented after each completed Step(). |
| `CustomFilterCallback` | FunctionPointer<CustomFilterDelegate> | 性能统计。每帧 Step 完成后更新。 功能: 性能剖析 — BroadPhase/NarrowPhase/Solver 各阶段耗时 + 计数。 |
| `PreSolveCallback` | FunctionPointer<PreSolveDelegate> | 自定义碰撞过滤回调。NarrowPhase 在 [FixedFilter](FixedFilter.md) 通过后额外调用。 IsCreated == false 表示未注册 (跳过)。 签名: bool CustomFilter([ShapeHandle](ShapeHandle.md) shapeA, [ShapeHandle](ShapeHandle.md) shapeB)。 对应文档: Docs/Modules/M04/PreSolveCallback.md §CustomFilterFcn |
| `FrictionCallback` | FunctionPointer<FrictionMixDelegate> | Pre-Solve 回调。ConstraintPrepare (#05) 阶段对每个 EnablePreSolveEvents 的接触调用。 IsCreated == false 表示未注册 (跳过所有 PreSolve 调用)。 返回 false 跳过该接触的约束构建 (单帧生效, 不影响下帧)。 功能: M04 用户可修改/取消即将求解的接触 (单向平台等)。 |
| `RestitutionCallback` | FunctionPointer<RestitutionMixDelegate> | 自定义摩擦混合回调。[MergeContactsJob](MergeContactsJob.md) 在创建新 Contact 时调用。 IsCreated == false 时使用默认 sqrt(frictionA * frictionB)。 功能: 用户自定义摩擦系数混合逻辑扩展点。 |
| `MaxEntityCapacity` | int | 自定义弹性混合回调。[MergeContactsJob](MergeContactsJob.md) 在创建新 Contact 时调用。 IsCreated == false 时使用默认 max(restitutionA, restitutionB)。 功能: 用户自定义弹性系数混合逻辑扩展点。 |
| `_bodyMassRevisionsBytes` | int | 当前最大 Entity 容量。BodyCold / BodyMassRevisions / EntityToSim 的长度上界。 当 EcsWorld 扩容时同步更新。 功能: 索引映射表长度管理 — CreateBody 时检查是否需要扩容。 |
| `_entityToSimBytes` | int | 实例状态字段，由类内部方法读写。 |

### 方法参数总览

| 方法 | 参数 | 类型 | 注解 |
|---|---|---|---|
| [Create](#create) | `settings` | [PhysicsSettings](PhysicsSettings.md) | 配置或设置数据，用于控制初始化或运行行为。 |
| [CreateInPlace](#createinplace) | `world` | PhysicsWorld | `ref` 参数，方法会直接读写调用方传入的值。 |
| [CreateInPlace](#createinplace) | `settings` | [PhysicsSettings](PhysicsSettings.md) | 配置或设置数据，用于控制初始化或运行行为。 |
| [Dispose](#dispose) | 无 | 无 | 无 |
| [Step](#step) | `dt` | [FP](FP.md) | 时间步长或帧间隔参数。 |
| [EnsureEntityCapacity](#ensureentitycapacity) | `minCapacity` | int | 数量、容量或边界参数。 |
| [BumpBodyMassRevision](#bumpbodymassrevision) | `bodyEntityIndex` | int | ECS 实体或实体索引，用于定位组件数据。 |
| [CreateShape](#createshape) | `entityIndex` | int | ECS 实体或实体索引，用于定位组件数据。 |
| [CreateShape](#createshape) | `slotIndex` | int | 句柄或标识，用于定位存储记录。 |
| [CreateShape](#createshape) | `bp` | [ShapeBP](ShapeBP.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [CreateShape](#createshape) | `mat` | [ShapeMat](ShapeMat.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [CreateShape](#createshape) | `cold` | [ShapeCold](ShapeCold.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [DestroyShape](#destroyshape) | `shapeHandle` | [ShapeHandle](ShapeHandle.md) | 句柄或标识，用于定位存储记录。 |
| [RegisterSensorShape](#registersensorshape) | `packedShapeId` | int | 句柄或标识，用于定位存储记录。 |
| [RegisterSensorShape](#registersensorshape) | `bodyEntityIndex` | int | ECS 实体或实体索引，用于定位组件数据。 |
| [RegisterSensorShape](#registersensorshape) | `shapeGeneration` | ushort | 调用方传入的业务参数。 |
| [RegisterSensorShape](#registersensorshape) | `shapeBPFlags` | byte | 调用方传入的业务参数。 |
| [UnregisterSensorShape](#unregistersensorshape) | `sensorStoreIdx` | int | 句柄或标识，用于定位存储记录。 |
| [UnregisterSensorShape](#unregistersensorshape) | `sensorShapeHandle` | [ShapeHandle](ShapeHandle.md) | 句柄或标识，用于定位存储记录。 |
| [GetContactEvents](#getcontactevents) | 无 | 无 | 无 |
| [GetSensorEvents](#getsensorevents) | 无 | 无 | 无 |
| [GetBodyEvents](#getbodyevents) | 无 | 无 | 无 |
| [Align64](#align64) | `value` | int | 调用方传入的业务参数。 |
| [CreateDistanceJoint](#createdistancejoint) | `desc` | [DistanceJointCreateDesc](DistanceJointCreateDesc.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [CreateRevoluteJoint](#createrevolutejoint) | `desc` | [RevoluteJointCreateDesc](RevoluteJointCreateDesc.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [CreatePrismaticJoint](#createprismaticjoint) | `desc` | [PrismaticJointCreateDesc](PrismaticJointCreateDesc.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [CreateWeldJoint](#createweldjoint) | `desc` | [WeldJointCreateDesc](WeldJointCreateDesc.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [CreateWheelJoint](#createwheeljoint) | `desc` | [WheelJointCreateDesc](WheelJointCreateDesc.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [CreateMotorJoint](#createmotorjoint) | `desc` | [MotorJointCreateDesc](MotorJointCreateDesc.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [CreateMouseJoint](#createmousejoint) | `desc` | [MouseJointCreateDesc](MouseJointCreateDesc.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [DestroyJoint](#destroyjoint) | `handle` | [JointHandle](JointHandle.md) | 句柄或标识，用于定位存储记录。 |
| [TryResolvePool](#tryresolvepool) | `handle` | [JointHandle](JointHandle.md) | 句柄或标识，用于定位存储记录。 |
| [TryResolvePool](#tryresolvepool) | `expectedType` | [JointType](JointType.md) | 调用方传入的业务参数。 |
| [TryResolvePool](#tryresolvepool) | `pool` | SideStoreBlock* | `out` 参数，方法会在返回前写入结果。 |
| [TryResolvePool](#tryresolvepool) | `pl` | int | `out` 参数，方法会在返回前写入结果。 |
| [WriteColumn](#writecolumn) | `pool` | SideStoreBlock* | 调用方传入的业务参数。 |
| [WriteColumn](#writecolumn) | `pl` | int | 调用方传入的业务参数。 |
| [WriteColumn](#writecolumn) | `column` | int | 调用方传入的业务参数。 |
| [WriteColumn](#writecolumn) | `value` | [FP](FP.md) | 调用方传入的业务参数。 |
| [WakeJointBodies](#wakejointbodies) | `pool` | SideStoreBlock* | 调用方传入的业务参数。 |
| [WakeJointBodies](#wakejointbodies) | `pl` | int | 调用方传入的业务参数。 |
| [TryWakeIslandIfSleeping](#trywakeislandifsleeping) | `islandId` | int | 句柄或标识，用于定位存储记录。 |
| [ReadColumn](#readcolumn) | `pool` | SideStoreBlock* | 调用方传入的业务参数。 |
| [ReadColumn](#readcolumn) | `pl` | int | 调用方传入的业务参数。 |
| [ReadColumn](#readcolumn) | `column` | int | 调用方传入的业务参数。 |
| [SetDistanceJointLength](#setdistancejointlength) | `handle` | [JointHandle](JointHandle.md) | 句柄或标识，用于定位存储记录。 |
| [SetDistanceJointLength](#setdistancejointlength) | `length` | [FP](FP.md) | 调用方传入的业务参数。 |
| [SetDistanceJointSpring](#setdistancejointspring) | `handle` | [JointHandle](JointHandle.md) | 句柄或标识，用于定位存储记录。 |
| [SetDistanceJointSpring](#setdistancejointspring) | `enable` | bool | 调用方传入的业务参数。 |
| [SetDistanceJointSpring](#setdistancejointspring) | `hertz` | [FP](FP.md) | 调用方传入的业务参数。 |
| [SetDistanceJointSpring](#setdistancejointspring) | `dampingRatio` | [FP](FP.md) | 调用方传入的业务参数。 |
| [SetDistanceJointLimits](#setdistancejointlimits) | `handle` | [JointHandle](JointHandle.md) | 句柄或标识，用于定位存储记录。 |
| [SetDistanceJointLimits](#setdistancejointlimits) | `enable` | bool | 调用方传入的业务参数。 |
| [SetDistanceJointLimits](#setdistancejointlimits) | `minLength` | [FP](FP.md) | 数量、容量或边界参数。 |
| [SetDistanceJointLimits](#setdistancejointlimits) | `maxLength` | [FP](FP.md) | 数量、容量或边界参数。 |
| [SetRevoluteJointLimits](#setrevolutejointlimits) | `handle` | [JointHandle](JointHandle.md) | 句柄或标识，用于定位存储记录。 |
| [SetRevoluteJointLimits](#setrevolutejointlimits) | `enable` | bool | 调用方传入的业务参数。 |
| [SetRevoluteJointLimits](#setrevolutejointlimits) | `lowerAngle` | [FP](FP.md) | 调用方传入的业务参数。 |
| [SetRevoluteJointLimits](#setrevolutejointlimits) | `upperAngle` | [FP](FP.md) | 调用方传入的业务参数。 |
| [SetRevoluteJointMotor](#setrevolutejointmotor) | `handle` | [JointHandle](JointHandle.md) | 句柄或标识，用于定位存储记录。 |
| [SetRevoluteJointMotor](#setrevolutejointmotor) | `enable` | bool | 调用方传入的业务参数。 |
| [SetRevoluteJointMotor](#setrevolutejointmotor) | `motorSpeed` | [FP](FP.md) | 调用方传入的业务参数。 |
| [SetRevoluteJointMotor](#setrevolutejointmotor) | `maxMotorTorque` | [FP](FP.md) | 数量、容量或边界参数。 |
| [SetRevoluteJointSpring](#setrevolutejointspring) | `handle` | [JointHandle](JointHandle.md) | 句柄或标识，用于定位存储记录。 |
| [SetRevoluteJointSpring](#setrevolutejointspring) | `enable` | bool | 调用方传入的业务参数。 |
| [SetRevoluteJointSpring](#setrevolutejointspring) | `hertz` | [FP](FP.md) | 调用方传入的业务参数。 |
| [SetRevoluteJointSpring](#setrevolutejointspring) | `dampingRatio` | [FP](FP.md) | 调用方传入的业务参数。 |
| [SetPrismaticJointLimits](#setprismaticjointlimits) | `handle` | [JointHandle](JointHandle.md) | 句柄或标识，用于定位存储记录。 |
| [SetPrismaticJointLimits](#setprismaticjointlimits) | `enable` | bool | 调用方传入的业务参数。 |
| [SetPrismaticJointLimits](#setprismaticjointlimits) | `lower` | [FP](FP.md) | 调用方传入的业务参数。 |
| [SetPrismaticJointLimits](#setprismaticjointlimits) | `upper` | [FP](FP.md) | 调用方传入的业务参数。 |
| [SetPrismaticJointMotor](#setprismaticjointmotor) | `handle` | [JointHandle](JointHandle.md) | 句柄或标识，用于定位存储记录。 |
| [SetPrismaticJointMotor](#setprismaticjointmotor) | `enable` | bool | 调用方传入的业务参数。 |
| [SetPrismaticJointMotor](#setprismaticjointmotor) | `motorSpeed` | [FP](FP.md) | 调用方传入的业务参数。 |
| [SetPrismaticJointMotor](#setprismaticjointmotor) | `maxMotorForce` | [FP](FP.md) | 数量、容量或边界参数。 |
| [SetPrismaticJointSpring](#setprismaticjointspring) | `handle` | [JointHandle](JointHandle.md) | 句柄或标识，用于定位存储记录。 |
| [SetPrismaticJointSpring](#setprismaticjointspring) | `enable` | bool | 调用方传入的业务参数。 |
| [SetPrismaticJointSpring](#setprismaticjointspring) | `hertz` | [FP](FP.md) | 调用方传入的业务参数。 |
| [SetPrismaticJointSpring](#setprismaticjointspring) | `dampingRatio` | [FP](FP.md) | 调用方传入的业务参数。 |
| [SetWeldJointLinearSoftness](#setweldjointlinearsoftness) | `handle` | [JointHandle](JointHandle.md) | 句柄或标识，用于定位存储记录。 |
| [SetWeldJointLinearSoftness](#setweldjointlinearsoftness) | `hertz` | [FP](FP.md) | 调用方传入的业务参数。 |
| [SetWeldJointLinearSoftness](#setweldjointlinearsoftness) | `dampingRatio` | [FP](FP.md) | 调用方传入的业务参数。 |
| [SetWeldJointAngularSoftness](#setweldjointangularsoftness) | `handle` | [JointHandle](JointHandle.md) | 句柄或标识，用于定位存储记录。 |
| [SetWeldJointAngularSoftness](#setweldjointangularsoftness) | `hertz` | [FP](FP.md) | 调用方传入的业务参数。 |
| [SetWeldJointAngularSoftness](#setweldjointangularsoftness) | `dampingRatio` | [FP](FP.md) | 调用方传入的业务参数。 |
| [SetWheelJointSpring](#setwheeljointspring) | `handle` | [JointHandle](JointHandle.md) | 句柄或标识，用于定位存储记录。 |
| [SetWheelJointSpring](#setwheeljointspring) | `enable` | bool | 调用方传入的业务参数。 |
| [SetWheelJointSpring](#setwheeljointspring) | `hertz` | [FP](FP.md) | 调用方传入的业务参数。 |
| [SetWheelJointSpring](#setwheeljointspring) | `dampingRatio` | [FP](FP.md) | 调用方传入的业务参数。 |
| [SetWheelJointLimits](#setwheeljointlimits) | `handle` | [JointHandle](JointHandle.md) | 句柄或标识，用于定位存储记录。 |
| [SetWheelJointLimits](#setwheeljointlimits) | `enable` | bool | 调用方传入的业务参数。 |
| [SetWheelJointLimits](#setwheeljointlimits) | `lower` | [FP](FP.md) | 调用方传入的业务参数。 |
| [SetWheelJointLimits](#setwheeljointlimits) | `upper` | [FP](FP.md) | 调用方传入的业务参数。 |
| [SetWheelJointMotor](#setwheeljointmotor) | `handle` | [JointHandle](JointHandle.md) | 句柄或标识，用于定位存储记录。 |
| [SetWheelJointMotor](#setwheeljointmotor) | `enable` | bool | 调用方传入的业务参数。 |
| [SetWheelJointMotor](#setwheeljointmotor) | `motorSpeed` | [FP](FP.md) | 调用方传入的业务参数。 |
| [SetWheelJointMotor](#setwheeljointmotor) | `maxMotorTorque` | [FP](FP.md) | 数量、容量或边界参数。 |
| [SetMotorJointLinearOffset](#setmotorjointlinearoffset) | `handle` | [JointHandle](JointHandle.md) | 句柄或标识，用于定位存储记录。 |
| [SetMotorJointLinearOffset](#setmotorjointlinearoffset) | `offsetX` | [FP](FP.md) | 调用方传入的业务参数。 |
| [SetMotorJointLinearOffset](#setmotorjointlinearoffset) | `offsetY` | [FP](FP.md) | 调用方传入的业务参数。 |
| [SetMotorJointAngularOffset](#setmotorjointangularoffset) | `handle` | [JointHandle](JointHandle.md) | 句柄或标识，用于定位存储记录。 |
| [SetMotorJointAngularOffset](#setmotorjointangularoffset) | `angularOffset` | [FP](FP.md) | 调用方传入的业务参数。 |
| [SetMotorJointForceParams](#setmotorjointforceparams) | `handle` | [JointHandle](JointHandle.md) | 句柄或标识，用于定位存储记录。 |
| [SetMotorJointForceParams](#setmotorjointforceparams) | `maxForce` | [FP](FP.md) | 数量、容量或边界参数。 |
| [SetMotorJointForceParams](#setmotorjointforceparams) | `maxTorque` | [FP](FP.md) | 数量、容量或边界参数。 |
| [SetMotorJointForceParams](#setmotorjointforceparams) | `correctionFactor` | [FP](FP.md) | 调用方传入的业务参数。 |
| [SetMouseJointTarget](#setmousejointtarget) | `handle` | [JointHandle](JointHandle.md) | 句柄或标识，用于定位存储记录。 |
| [SetMouseJointTarget](#setmousejointtarget) | `target` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |
| [SetMouseJointSpring](#setmousejointspring) | `handle` | [JointHandle](JointHandle.md) | 句柄或标识，用于定位存储记录。 |
| [SetMouseJointSpring](#setmousejointspring) | `hertz` | [FP](FP.md) | 调用方传入的业务参数。 |
| [SetMouseJointSpring](#setmousejointspring) | `dampingRatio` | [FP](FP.md) | 调用方传入的业务参数。 |
| [SetMouseJointMaxForce](#setmousejointmaxforce) | `handle` | [JointHandle](JointHandle.md) | 句柄或标识，用于定位存储记录。 |
| [SetMouseJointMaxForce](#setmousejointmaxforce) | `maxForce` | [FP](FP.md) | 数量、容量或边界参数。 |
| [SetFlag](#setflag) | `current` | long | 调用方传入的业务参数。 |
| [SetFlag](#setflag) | `bit` | long | 调用方传入的业务参数。 |
| [SetFlag](#setflag) | `value` | bool | 调用方传入的业务参数。 |

### 内部引用

[BodyEvents](BodyEvents.md), [BodyMoveCollectionSystem](BodyMoveCollectionSystem.md), [BodySimSoA](BodySimSoA.md), [BodyStateSoA](BodyStateSoA.md), [BroadPhasePairCache](BroadPhasePairCache.md), [CCDSystem](CCDSystem.md), [CellContactOutput](CellContactOutput.md), [CellMovedLists](CellMovedLists.md), [CellSensorOutput](CellSensorOutput.md), [CellTrackerFinalizeJob](CellTrackerFinalizeJob.md), [CellTrackerStore](CellTrackerStore.md), [ChangedShapeBuffer](ChangedShapeBuffer.md), [ChunkRefitDirtyFlagsBuffer](ChunkRefitDirtyFlagsBuffer.md), [CollideDispatchTable](CollideDispatchTable.md), [ContactEvents](ContactEvents.md), [ContactStore](ContactStore.md), [DistanceJointCreateDesc](DistanceJointCreateDesc.md), [EnlargeRequestBuffer](EnlargeRequestBuffer.md), [EventBuffers](EventBuffers.md), [EventCollectorJob](EventCollectorJob.md), [FP](FP.md), [FVector2](FVector2.md), [FatAABBComputeJob](FatAABBComputeJob.md), [FixedFilter](FixedFilter.md), [GatherLookup](GatherLookup.md), [Island](Island.md), [IslandGraph](IslandGraph.md), [IslandStore](IslandStore.md), [JointHandle](JointHandle.md), [JointStore](JointStore.md), [JointType](JointType.md), [MergeContactsJob](MergeContactsJob.md), [MotorJointCreateDesc](MotorJointCreateDesc.md), [MouseJointCreateDesc](MouseJointCreateDesc.md), [PerCellBVHArray](PerCellBVHArray.md), [PerCellRequestBuffers](PerCellRequestBuffers.md), [PhysicsProfile](PhysicsProfile.md), [PhysicsSettings](PhysicsSettings.md), [PrismaticJointCreateDesc](PrismaticJointCreateDesc.md), [RefitChunkEntry](RefitChunkEntry.md), [RevoluteJointCreateDesc](RevoluteJointCreateDesc.md), [SensorEvents](SensorEvents.md), [SensorStore](SensorStore.md), [ShapeBP](ShapeBP.md), [ShapeCold](ShapeCold.md), [ShapeHandle](ShapeHandle.md), [ShapeMat](ShapeMat.md), [SolverPipeline](SolverPipeline.md), [Transform](Transform.md), [TransientNarrowPhaseBuffers](TransientNarrowPhaseBuffers.md), [WeldJointCreateDesc](WeldJointCreateDesc.md), [WheelJointCreateDesc](WheelJointCreateDesc.md)

## Create

- 签名:

```csharp
public static PhysicsWorld Create(PhysicsSettings settings)
```

- 源码位置: [Core/PhysicsWorld.cs:401](../Core/PhysicsWorld.cs)
- 返回值: `[PhysicsWorld](PhysicsWorld.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `settings` | [PhysicsSettings](PhysicsSettings.md) | 配置或设置数据，用于控制初始化或运行行为。 |

### 伪代码

1. 更新 `PhysicsWorld world`.
2. 调用 `CreateInPlace(...)`.
3. 返回 `world`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[PhysicsSettings](PhysicsSettings.md)

## CreateInPlace

- 签名:

```csharp
public static void CreateInPlace(ref PhysicsWorld world, PhysicsSettings settings)
```

- 源码位置: [Core/PhysicsWorld.cs:426](../Core/PhysicsWorld.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `world` | ref PhysicsWorld | `ref` 参数，方法会直接读写调用方传入的值。 |
| `settings` | [PhysicsSettings](PhysicsSettings.md) | 配置或设置数据，用于控制初始化或运行行为。 |

### 伪代码

1. 更新 `world`.
2. 更新 `world.Settings`.
3. 更新 `world.EcsWorld`.
4. 执行 `initialEntityCapacity: 4096,`.
5. 执行 `initialChunkPoolSize: 256,`.
6. 调用 `PhysicalComponentMemoryLayoutProvider(...)`.
7. 更新 `world.Allocator`.
8. 更新 `world.MaxEntityCapacity`.
9. 更新 `world._bodyMassRevisionsBytes`.
10. 更新 `world.BodyMassRevisions`.
11. 执行 `world._bodyMassRevisionsBytes);`.
12. 更新 `world._entityToSimBytes`.
13. 更新 `world.EntityToSim`.
14. 执行 `world._entityToSimBytes);`.

### 代码注解

- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[BodyColdFields](BodyColdFields.md), [BodySimFields](BodySimFields.md), [BodySimSoA](BodySimSoA.md), [BodyStateFields](BodyStateFields.md), [BodyStateSoA](BodyStateSoA.md), [BroadPhasePairCache](BroadPhasePairCache.md), [CellContactOutput](CellContactOutput.md), [CellMovedLists](CellMovedLists.md), [CellSensorOutput](CellSensorOutput.md), [CellTrackerFields](CellTrackerFields.md), [CellTrackerStore](CellTrackerStore.md), [ChangedShapeBuffer](ChangedShapeBuffer.md), [ChunkRefitDirtyFlagsBuffer](ChunkRefitDirtyFlagsBuffer.md), [CollideDispatch](CollideDispatch.md), [ContactFields](ContactFields.md), [ContactStore](ContactStore.md), [DistanceJointFields](DistanceJointFields.md), [EnlargeRequestBuffer](EnlargeRequestBuffer.md), [EventBuffers](EventBuffers.md), [FP](FP.md), [GatherLookup](GatherLookup.md), [IslandFields](IslandFields.md), [IslandStore](IslandStore.md), [JointGlobalFields](JointGlobalFields.md), [JointStore](JointStore.md), [MotorJointFields](MotorJointFields.md), [MouseJointFields](MouseJointFields.md), [NarrowPhaseConstants](NarrowPhaseConstants.md), [PerCellBVHArray](PerCellBVHArray.md), [PerCellRequestBuffers](PerCellRequestBuffers.md), [PhysicalComponentMemoryLayoutProvider](PhysicalComponentMemoryLayoutProvider.md), [PhysicsSettings](PhysicsSettings.md), [PrismaticJointFields](PrismaticJointFields.md), [RevoluteJointFields](RevoluteJointFields.md), [SensorFields](SensorFields.md), [SensorStore](SensorStore.md), [TransientNarrowPhaseBuffers](TransientNarrowPhaseBuffers.md), [WeldJointFields](WeldJointFields.md), [WheelJointFields](WheelJointFields.md)

## Dispose

- 签名:

```csharp
public void Dispose()
```

- 源码位置: [Core/PhysicsWorld.cs:644](../Core/PhysicsWorld.cs)
- 返回值: 无返回值

### 入参

无

### 伪代码

1. 如果满足 `DirtyCellIndices != null`，进入条件分支。
2. 调用 `UnsafeUtility.Free(...)`.
3. 更新 `DirtyCellIndices`.
4. 如果满足 `RefitSlotEntries != null`，进入条件分支。
5. 循环处理 `for (int i = 0; i < 4; i++)`.
6. 如果满足 `RefitSlotEntries[i] != null`，进入条件分支。
7. 调用 `UnsafeUtility.Free(...)`.
8. 更新 `RefitSlotEntries[i]`.
9. 调用 `UnsafeUtility.Free(...)`.
10. 更新 `RefitSlotEntries`.
11. 更新 `int cellCount`.
12. 如果满足 `CellContactOutputs != null`，进入条件分支。
13. 循环处理 `for (int i = 0; i < cellCount; i++)`.
14. 如果满足 `CellContactOutputs[i].Candidates != null`，进入条件分支。

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[ContactStore](ContactStore.md), [IslandStore](IslandStore.md), [JointStore](JointStore.md), [SensorStore](SensorStore.md)

## Step

- 签名:

```csharp
public void Step(FP dt)
```

- 源码位置: [Core/PhysicsWorld.cs:763](../Core/PhysicsWorld.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `dt` | [FP](FP.md) | 时间步长或帧间隔参数。 |

### 伪代码

1. 调用 `Settings.UpdateDerivedFields(...)`.
2. 调用 `Profile.Reset(...)`.
3. 更新 `ArchetypeCount`.
4. 更新 `ArchetypesPtr`.
5. 更新 `IsLocked`.
6. 调用 `PhysicsSystemGroup.Update(...)`.
7. 更新 `IsLocked`.
8. 执行 `StepFrameIndex++;`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[FP](FP.md), [PhysicsSystemGroup](PhysicsSystemGroup.md)

## EnsureEntityCapacity

- 签名:

```csharp
public void EnsureEntityCapacity(int minCapacity)
```

- 源码位置: [Core/PhysicsWorld.cs:790](../Core/PhysicsWorld.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `minCapacity` | int | 数量、容量或边界参数。 |

### 伪代码

1. 如果满足 `minCapacity <= MaxEntityCapacity`，进入条件分支。
2. 返回 `void`.
3. 更新 `int newCapacity`.
4. 循环处理 `while (newCapacity < minCapacity)`.
5. 更新 `newCapacity *`.
6. 更新 `int newRevBytes`.
7. 更新 `var newRevisions`.
8. 调用 `UnsafeUtility.MemCpy(...)`.
9. 调用 `ReleaseCompanion(...)`.
10. 更新 `BodyMassRevisions`.
11. 更新 `_bodyMassRevisionsBytes`.
12. 更新 `int newSimBytes`.
13. 更新 `var newSimMap`.
14. 调用 `UnsafeUtility.MemCpy(...)`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

## BumpBodyMassRevision

- 签名:

```csharp
public void BumpBodyMassRevision(int bodyEntityIndex)
```

- 源码位置: [Core/PhysicsWorld.cs:829](../Core/PhysicsWorld.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `bodyEntityIndex` | int | ECS 实体或实体索引，用于定位组件数据。 |

### 伪代码

1. 如果满足 `BodyMassRevisions == null`，进入条件分支。
2. 返回 `void`.
3. 如果满足 `bodyEntityIndex <= 0 || bodyEntityIndex >= MaxEntityCapacity`，进入条件分支。
4. 返回 `void`.
5. 执行 `unchecked`.
6. 执行 `BodyMassRevisions[bodyEntityIndex]++;`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

## CreateShape

- 签名:

```csharp
public ShapeHandle CreateShape(int entityIndex, int slotIndex, in ShapeBP bp, in ShapeMat mat, in ShapeCold cold)
```

- 源码位置: [Core/PhysicsWorld.cs:851](../Core/PhysicsWorld.cs)
- 返回值: `[ShapeHandle](ShapeHandle.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `entityIndex` | int | ECS 实体或实体索引，用于定位组件数据。 |
| `slotIndex` | int | 句柄或标识，用于定位存储记录。 |
| `bp` | in [ShapeBP](ShapeBP.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `mat` | in [ShapeMat](ShapeMat.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `cold` | in [ShapeCold](ShapeCold.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |

### 伪代码

1. 更新 `EntityInfo* info`.
2. 更新 `Archetype* arch`.
3. 更新 `ArchetypeChunk chunk`.
4. 更新 `int row`.
5. 更新 `byte* companion`.
6. 更新 `ShapeBP* bpArr`.
7. 更新 `ShapeMat* matArr`.
8. 更新 `ShapeCold* coldArr`.
9. 更新 `ShapeCold shapeCold`.
10. 如果满足 `shapeCold.CellTrackerId < 0`，进入条件分支。
11. 更新 `shapeCold.CellTrackerId`.
12. 更新 `shapeCold.FatMinX`.
13. 更新 `shapeCold.FatMinY`.
14. 更新 `shapeCold.FatMaxX`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[SensorStore](SensorStore.md), [ShapeBP](ShapeBP.md), [ShapeBPFlags](ShapeBPFlags.md), [ShapeCold](ShapeCold.md), [ShapeHandle](ShapeHandle.md), [ShapeMat](ShapeMat.md)

## DestroyShape

- 签名:

```csharp
public void DestroyShape(ShapeHandle shapeHandle)
```

- 源码位置: [Core/PhysicsWorld.cs:905](../Core/PhysicsWorld.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `shapeHandle` | [ShapeHandle](ShapeHandle.md) | 句柄或标识，用于定位存储记录。 |

### 伪代码

1. 更新 `int entityIndex`.
2. 更新 `int slotIndex`.
3. 更新 `int packedShapeId`.
4. 如果满足 `SensorStore.SensorIndexMap.TryGetValue(packedShapeId, out int sensorIdx)`，进入条件分支。
5. 调用 `SensorStore.DestroySensor(...)`.
6. 更新 `EntityInfo* info`.
7. 如果满足 `info->ArchetypeIndex >= 0`，进入条件分支。
8. 更新 `Archetype* arch`.
9. 更新 `ArchetypeChunk chunk`.
10. 更新 `byte* companion`.
11. 如果满足 `companion != null`，进入条件分支。
12. 更新 `int coldOffset`.
13. 更新 `ShapeCold* coldArr`.
14. 执行 `coldArr[info->RowInChunk].Revision++;`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[SensorStore](SensorStore.md), [ShapeCold](ShapeCold.md), [ShapeHandle](ShapeHandle.md)

## RegisterSensorShape

- 签名:

```csharp
public int RegisterSensorShape(int packedShapeId, int bodyEntityIndex, ushort shapeGeneration, byte shapeBPFlags)
```

- 源码位置: [Core/PhysicsWorld.cs:942](../Core/PhysicsWorld.cs)
- 返回值: `int`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `packedShapeId` | int | 句柄或标识，用于定位存储记录。 |
| `bodyEntityIndex` | int | ECS 实体或实体索引，用于定位组件数据。 |
| `shapeGeneration` | ushort | 调用方传入的业务参数。 |
| `shapeBPFlags` | byte | 调用方传入的业务参数。 |

### 伪代码

1. 返回 `SensorStore.AllocateSensor(packedShapeId, bodyEntityIndex, shapeGeneration, shapeBPFlags)`.

### 代码注解

- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[SensorStore](SensorStore.md)

## UnregisterSensorShape

- 签名:

```csharp
public void UnregisterSensorShape(int sensorStoreIdx, ShapeHandle sensorShapeHandle)
```

- 源码位置: [Core/PhysicsWorld.cs:962](../Core/PhysicsWorld.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `sensorStoreIdx` | int | 句柄或标识，用于定位存储记录。 |
| `sensorShapeHandle` | [ShapeHandle](ShapeHandle.md) | 句柄或标识，用于定位存储记录。 |

### 伪代码

1. 调用 `SensorStore.DestroySensor(...)`.
2. 执行 `ref Events.SensorEndEvents);`.

### 代码注解

- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[SensorStore](SensorStore.md), [ShapeHandle](ShapeHandle.md)

## GetContactEvents

- 签名:

```csharp
public ContactEvents GetContactEvents()
```

- 源码位置: [Core/PhysicsWorld.cs:974](../Core/PhysicsWorld.cs)
- 返回值: `[ContactEvents](ContactEvents.md)`

### 入参

无

### 伪代码

1. 返回 `new ContactEvents`.
2. 更新 `BeginEvents`.
3. 更新 `BeginCount`.
4. 更新 `EndEvents`.
5. 更新 `EndCount`.
6. 更新 `HitEvents`.
7. 更新 `HitCount`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[ContactEvents](ContactEvents.md)

## GetSensorEvents

- 签名:

```csharp
public SensorEvents GetSensorEvents()
```

- 源码位置: [Core/PhysicsWorld.cs:998](../Core/PhysicsWorld.cs)
- 返回值: `[SensorEvents](SensorEvents.md)`

### 入参

无

### 伪代码

1. 返回 `new SensorEvents`.
2. 更新 `BeginEvents`.
3. 更新 `BeginCount`.
4. 更新 `EndEvents`.
5. 更新 `EndCount`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[SensorEvents](SensorEvents.md)

## GetBodyEvents

- 签名:

```csharp
public BodyEvents GetBodyEvents()
```

- 源码位置: [Core/PhysicsWorld.cs:1014](../Core/PhysicsWorld.cs)
- 返回值: `[BodyEvents](BodyEvents.md)`

### 入参

无

### 伪代码

1. 返回 `new BodyEvents`.
2. 更新 `MoveEvents`.
3. 更新 `MoveCount`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[BodyEvents](BodyEvents.md)

## Align64

- 签名:

```csharp
private static int Align64(int value)
```

- 源码位置: [Core/PhysicsWorld.cs:1028](../Core/PhysicsWorld.cs)
- 返回值: `int`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `value` | int | 调用方传入的业务参数。 |

### 伪代码

1. 返回 `(value + 63) & ~63`.

### 代码注解

- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

## CreateDistanceJoint

- 签名:

```csharp
public JointHandle CreateDistanceJoint(in DistanceJointCreateDesc desc)
```

- 源码位置: [Core/PhysicsWorld.M05.cs:18](../Core/PhysicsWorld.M05.cs)
- 返回值: `[JointHandle](JointHandle.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `desc` | in [DistanceJointCreateDesc](DistanceJointCreateDesc.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |

### 伪代码

1. 返回 `JointLifecycle.CreateDistanceJoint(ref this, in desc)`.

### 代码注解

- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[DistanceJointCreateDesc](DistanceJointCreateDesc.md), [JointHandle](JointHandle.md), [JointLifecycle](JointLifecycle.md)

## CreateRevoluteJoint

- 签名:

```csharp
public JointHandle CreateRevoluteJoint(in RevoluteJointCreateDesc desc)
```

- 源码位置: [Core/PhysicsWorld.M05.cs:32](../Core/PhysicsWorld.M05.cs)
- 返回值: `[JointHandle](JointHandle.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `desc` | in [RevoluteJointCreateDesc](RevoluteJointCreateDesc.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |

### 伪代码

1. 返回 `JointLifecycle.CreateRevoluteJoint(ref this, in desc)`.

### 代码注解

- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[JointHandle](JointHandle.md), [JointLifecycle](JointLifecycle.md), [RevoluteJointCreateDesc](RevoluteJointCreateDesc.md)

## CreatePrismaticJoint

- 签名:

```csharp
public JointHandle CreatePrismaticJoint(in PrismaticJointCreateDesc desc)
```

- 源码位置: [Core/PhysicsWorld.M05.cs:41](../Core/PhysicsWorld.M05.cs)
- 返回值: `[JointHandle](JointHandle.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `desc` | in [PrismaticJointCreateDesc](PrismaticJointCreateDesc.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |

### 伪代码

1. 返回 `JointLifecycle.CreatePrismaticJoint(ref this, in desc)`.

### 代码注解

- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[JointHandle](JointHandle.md), [JointLifecycle](JointLifecycle.md), [PrismaticJointCreateDesc](PrismaticJointCreateDesc.md)

## CreateWeldJoint

- 签名:

```csharp
public JointHandle CreateWeldJoint(in WeldJointCreateDesc desc)
```

- 源码位置: [Core/PhysicsWorld.M05.cs:50](../Core/PhysicsWorld.M05.cs)
- 返回值: `[JointHandle](JointHandle.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `desc` | in [WeldJointCreateDesc](WeldJointCreateDesc.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |

### 伪代码

1. 返回 `JointLifecycle.CreateWeldJoint(ref this, in desc)`.

### 代码注解

- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[JointHandle](JointHandle.md), [JointLifecycle](JointLifecycle.md), [WeldJointCreateDesc](WeldJointCreateDesc.md)

## CreateWheelJoint

- 签名:

```csharp
public JointHandle CreateWheelJoint(in WheelJointCreateDesc desc)
```

- 源码位置: [Core/PhysicsWorld.M05.cs:59](../Core/PhysicsWorld.M05.cs)
- 返回值: `[JointHandle](JointHandle.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `desc` | in [WheelJointCreateDesc](WheelJointCreateDesc.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |

### 伪代码

1. 返回 `JointLifecycle.CreateWheelJoint(ref this, in desc)`.

### 代码注解

- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[JointHandle](JointHandle.md), [JointLifecycle](JointLifecycle.md), [WheelJointCreateDesc](WheelJointCreateDesc.md)

## CreateMotorJoint

- 签名:

```csharp
public JointHandle CreateMotorJoint(in MotorJointCreateDesc desc)
```

- 源码位置: [Core/PhysicsWorld.M05.cs:68](../Core/PhysicsWorld.M05.cs)
- 返回值: `[JointHandle](JointHandle.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `desc` | in [MotorJointCreateDesc](MotorJointCreateDesc.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |

### 伪代码

1. 返回 `JointLifecycle.CreateMotorJoint(ref this, in desc)`.

### 代码注解

- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[JointHandle](JointHandle.md), [JointLifecycle](JointLifecycle.md), [MotorJointCreateDesc](MotorJointCreateDesc.md)

## CreateMouseJoint

- 签名:

```csharp
public JointHandle CreateMouseJoint(in MouseJointCreateDesc desc)
```

- 源码位置: [Core/PhysicsWorld.M05.cs:77](../Core/PhysicsWorld.M05.cs)
- 返回值: `[JointHandle](JointHandle.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `desc` | in [MouseJointCreateDesc](MouseJointCreateDesc.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |

### 伪代码

1. 返回 `JointLifecycle.CreateMouseJoint(ref this, in desc)`.

### 代码注解

- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[JointHandle](JointHandle.md), [JointLifecycle](JointLifecycle.md), [MouseJointCreateDesc](MouseJointCreateDesc.md)

## DestroyJoint

- 签名:

```csharp
public bool DestroyJoint(JointHandle handle)
```

- 源码位置: [Core/PhysicsWorld.M05.cs:86](../Core/PhysicsWorld.M05.cs)
- 返回值: `bool`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `handle` | [JointHandle](JointHandle.md) | 句柄或标识，用于定位存储记录。 |

### 伪代码

1. 返回 `JointLifecycle.DestroyJoint(ref this, handle)`.

### 代码注解

- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[JointHandle](JointHandle.md), [JointLifecycle](JointLifecycle.md)

## TryResolvePool

- 签名:

```csharp
private bool TryResolvePool(JointHandle handle, JointType expectedType, out SideStoreBlock* pool, out int pl)
```

- 源码位置: [Core/PhysicsWorld.M05.cs:97](../Core/PhysicsWorld.M05.cs)
- 返回值: `bool`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `handle` | [JointHandle](JointHandle.md) | 句柄或标识，用于定位存储记录。 |
| `expectedType` | [JointType](JointType.md) | 调用方传入的业务参数。 |
| `pool` | out SideStoreBlock* | `out` 参数，方法会在返回前写入结果。 |
| `pl` | out int | `out` 参数，方法会在返回前写入结果。 |

### 伪代码

1. 更新 `pool`.
2. 更新 `pl`.
3. 如果满足 `!JointStore.TryResolveJoint(ref JointStore, handle, out JointType type, out int poolLocal)`，进入条件分支。
4. 返回 `false`.
5. 如果满足 `type != expectedType`，进入条件分支。
6. 返回 `false`.
7. 更新 `pool`.
8. 更新 `pl`.
9. 返回 `true`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[JointHandle](JointHandle.md), [JointStore](JointStore.md), [JointType](JointType.md)

## WriteColumn

- 签名:

```csharp
private static void WriteColumn(SideStoreBlock* pool, int pl, int column, FP value)
```

- 源码位置: [Core/PhysicsWorld.M05.cs:123](../Core/PhysicsWorld.M05.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `pool` | SideStoreBlock* | 调用方传入的业务参数。 |
| `pl` | int | 调用方传入的业务参数。 |
| `column` | int | 调用方传入的业务参数。 |
| `value` | [FP](FP.md) | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `((long*)pool->GetArrayRaw(column))[pl]`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[FP](FP.md)

## WakeJointBodies

- 签名:

```csharp
private void WakeJointBodies(SideStoreBlock* pool, int pl)
```

- 源码位置: [Core/PhysicsWorld.M05.cs:132](../Core/PhysicsWorld.M05.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `pool` | SideStoreBlock* | 调用方传入的业务参数。 |
| `pl` | int | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `int ea`.
2. 更新 `int eb`.
3. 更新 `fixed (SideStoreBlock* bc`.
4. 更新 `int* islandIds`.
5. 调用 `TryWakeIslandIfSleeping(...)`.
6. 调用 `TryWakeIslandIfSleeping(...)`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[BodyColdFields](BodyColdFields.md), [IslandConstants](IslandConstants.md), [JointPoolCommonFields](JointPoolCommonFields.md)

## TryWakeIslandIfSleeping

- 签名:

```csharp
private void TryWakeIslandIfSleeping(int islandId)
```

- 源码位置: [Core/PhysicsWorld.M05.cs:151](../Core/PhysicsWorld.M05.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `islandId` | int | 句柄或标识，用于定位存储记录。 |

### 伪代码

1. 如果满足 `islandId == IslandConstants.NullIndex`，进入条件分支。
2. 更新 `ref Island island`.
3. 如果满足 `island.SetIndex != IslandConstants.SleepingSetIndex`，进入条件分支。
4. 更新 `fixed (SideStoreBlock* bc`.
5. 更新 `fixed (ContactStore* cs`.
6. 更新 `fixed (SideStoreBlock* jg`.
7. 调用 `SleepWake.WakeIsland(...)`.
8. 执行 `ref IslandStore, islandId, bc, ref *cs,`.
9. 执行 `jg, EntityStorePtr, ArchetypesPtr);`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[ContactStore](ContactStore.md), [Island](Island.md), [IslandConstants](IslandConstants.md), [IslandStore](IslandStore.md), [JointStore](JointStore.md), [SleepWake](SleepWake.md)

## ReadColumn

- 签名:

```csharp
private static FP ReadColumn(SideStoreBlock* pool, int pl, int column)
```

- 源码位置: [Core/PhysicsWorld.M05.cs:174](../Core/PhysicsWorld.M05.cs)
- 返回值: `[FP](FP.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `pool` | SideStoreBlock* | 调用方传入的业务参数。 |
| `pl` | int | 调用方传入的业务参数。 |
| `column` | int | 调用方传入的业务参数。 |

### 伪代码

1. 返回 `FP.FromRaw(((long*)pool->GetArrayRaw(column))[pl])`.

### 代码注解

- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[FP](FP.md)

## SetDistanceJointLength

- 签名:

```csharp
public void SetDistanceJointLength(JointHandle handle, FP length)
```

- 源码位置: [Core/PhysicsWorld.M05.cs:183](../Core/PhysicsWorld.M05.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `handle` | [JointHandle](JointHandle.md) | 句柄或标识，用于定位存储记录。 |
| `length` | [FP](FP.md) | 调用方传入的业务参数。 |

### 伪代码

1. 如果满足 `!TryResolvePool(handle, JointType.Distance, out var pool, out int pl)`，进入条件分支。
2. 调用 `WriteColumn(...)`.
3. 调用 `WriteColumn(...)`.
4. 调用 `WriteColumn(...)`.
5. 调用 `WakeJointBodies(...)`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[DistanceJointColumns](DistanceJointColumns.md), [FP](FP.md), [JointHandle](JointHandle.md), [JointType](JointType.md)

## SetDistanceJointSpring

- 签名:

```csharp
public void SetDistanceJointSpring(JointHandle handle, bool enable, FP hertz, FP dampingRatio)
```

- 源码位置: [Core/PhysicsWorld.M05.cs:199](../Core/PhysicsWorld.M05.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `handle` | [JointHandle](JointHandle.md) | 句柄或标识，用于定位存储记录。 |
| `enable` | bool | 调用方传入的业务参数。 |
| `hertz` | [FP](FP.md) | 调用方传入的业务参数。 |
| `dampingRatio` | [FP](FP.md) | 调用方传入的业务参数。 |

### 伪代码

1. 如果满足 `!TryResolvePool(handle, JointType.Distance, out var pool, out int pl)`，进入条件分支。
2. 更新 `((long*)pool->GetArrayRaw(DistanceJointColumns.ConfigFlags))[pl]`.
3. 调用 `SetFlag(...)`.
4. 执行 `(long)DistanceJointConfig.EnableSpring, enable);`.
5. 调用 `WriteColumn(...)`.
6. 调用 `WriteColumn(...)`.
7. 调用 `WriteColumn(...)`.
8. 调用 `WakeJointBodies(...)`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[DistanceJointColumns](DistanceJointColumns.md), [DistanceJointConfig](DistanceJointConfig.md), [FP](FP.md), [JointHandle](JointHandle.md), [JointType](JointType.md)

## SetDistanceJointLimits

- 签名:

```csharp
public void SetDistanceJointLimits(JointHandle handle, bool enable, FP minLength, FP maxLength)
```

- 源码位置: [Core/PhysicsWorld.M05.cs:214](../Core/PhysicsWorld.M05.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `handle` | [JointHandle](JointHandle.md) | 句柄或标识，用于定位存储记录。 |
| `enable` | bool | 调用方传入的业务参数。 |
| `minLength` | [FP](FP.md) | 数量、容量或边界参数。 |
| `maxLength` | [FP](FP.md) | 数量、容量或边界参数。 |

### 伪代码

1. 如果满足 `!TryResolvePool(handle, JointType.Distance, out var pool, out int pl)`，进入条件分支。
2. 更新 `((long*)pool->GetArrayRaw(DistanceJointColumns.ConfigFlags))[pl]`.
3. 调用 `SetFlag(...)`.
4. 执行 `(long)DistanceJointConfig.EnableLimit, enable);`.
5. 调用 `WriteColumn(...)`.
6. 调用 `WriteColumn(...)`.
7. 调用 `WriteColumn(...)`.
8. 调用 `WriteColumn(...)`.
9. 调用 `WakeJointBodies(...)`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[DistanceJointColumns](DistanceJointColumns.md), [DistanceJointConfig](DistanceJointConfig.md), [FP](FP.md), [JointHandle](JointHandle.md), [JointType](JointType.md)

## SetRevoluteJointLimits

- 签名:

```csharp
public void SetRevoluteJointLimits(JointHandle handle, bool enable, FP lowerAngle, FP upperAngle)
```

- 源码位置: [Core/PhysicsWorld.M05.cs:230](../Core/PhysicsWorld.M05.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `handle` | [JointHandle](JointHandle.md) | 句柄或标识，用于定位存储记录。 |
| `enable` | bool | 调用方传入的业务参数。 |
| `lowerAngle` | [FP](FP.md) | 调用方传入的业务参数。 |
| `upperAngle` | [FP](FP.md) | 调用方传入的业务参数。 |

### 伪代码

1. 如果满足 `!TryResolvePool(handle, JointType.Revolute, out var pool, out int pl)`，进入条件分支。
2. 调用 `WriteColumn(...)`.
3. 调用 `WriteColumn(...)`.
4. 调用 `WriteColumn(...)`.
5. 调用 `WriteColumn(...)`.
6. 调用 `WriteColumn(...)`.
7. 调用 `WakeJointBodies(...)`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[FP](FP.md), [JointHandle](JointHandle.md), [JointType](JointType.md), [RevoluteJointColumns](RevoluteJointColumns.md)

## SetRevoluteJointMotor

- 签名:

```csharp
public void SetRevoluteJointMotor(JointHandle handle, bool enable, FP motorSpeed, FP maxMotorTorque)
```

- 源码位置: [Core/PhysicsWorld.M05.cs:248](../Core/PhysicsWorld.M05.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `handle` | [JointHandle](JointHandle.md) | 句柄或标识，用于定位存储记录。 |
| `enable` | bool | 调用方传入的业务参数。 |
| `motorSpeed` | [FP](FP.md) | 调用方传入的业务参数。 |
| `maxMotorTorque` | [FP](FP.md) | 数量、容量或边界参数。 |

### 伪代码

1. 如果满足 `!TryResolvePool(handle, JointType.Revolute, out var pool, out int pl)`，进入条件分支。
2. 调用 `WriteColumn(...)`.
3. 调用 `WriteColumn(...)`.
4. 调用 `WriteColumn(...)`.
5. 调用 `WriteColumn(...)`.
6. 调用 `WakeJointBodies(...)`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[FP](FP.md), [JointHandle](JointHandle.md), [JointType](JointType.md), [RevoluteJointColumns](RevoluteJointColumns.md)

## SetRevoluteJointSpring

- 签名:

```csharp
public void SetRevoluteJointSpring(JointHandle handle, bool enable, FP hertz, FP dampingRatio)
```

- 源码位置: [Core/PhysicsWorld.M05.cs:261](../Core/PhysicsWorld.M05.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `handle` | [JointHandle](JointHandle.md) | 句柄或标识，用于定位存储记录。 |
| `enable` | bool | 调用方传入的业务参数。 |
| `hertz` | [FP](FP.md) | 调用方传入的业务参数。 |
| `dampingRatio` | [FP](FP.md) | 调用方传入的业务参数。 |

### 伪代码

1. 如果满足 `!TryResolvePool(handle, JointType.Revolute, out var pool, out int pl)`，进入条件分支。
2. 调用 `WriteColumn(...)`.
3. 调用 `WriteColumn(...)`.
4. 调用 `WriteColumn(...)`.
5. 调用 `WriteColumn(...)`.
6. 调用 `WakeJointBodies(...)`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[FP](FP.md), [JointHandle](JointHandle.md), [JointType](JointType.md), [RevoluteJointColumns](RevoluteJointColumns.md)

## SetPrismaticJointLimits

- 签名:

```csharp
public void SetPrismaticJointLimits(JointHandle handle, bool enable, FP lower, FP upper)
```

- 源码位置: [Core/PhysicsWorld.M05.cs:274](../Core/PhysicsWorld.M05.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `handle` | [JointHandle](JointHandle.md) | 句柄或标识，用于定位存储记录。 |
| `enable` | bool | 调用方传入的业务参数。 |
| `lower` | [FP](FP.md) | 调用方传入的业务参数。 |
| `upper` | [FP](FP.md) | 调用方传入的业务参数。 |

### 伪代码

1. 如果满足 `!TryResolvePool(handle, JointType.Prismatic, out var pool, out int pl)`，进入条件分支。
2. 调用 `WriteColumn(...)`.
3. 调用 `WriteColumn(...)`.
4. 调用 `WriteColumn(...)`.
5. 调用 `WriteColumn(...)`.
6. 调用 `WriteColumn(...)`.
7. 调用 `WakeJointBodies(...)`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[FP](FP.md), [JointHandle](JointHandle.md), [JointType](JointType.md), [PrismaticJointColumns](PrismaticJointColumns.md)

## SetPrismaticJointMotor

- 签名:

```csharp
public void SetPrismaticJointMotor(JointHandle handle, bool enable, FP motorSpeed, FP maxMotorForce)
```

- 源码位置: [Core/PhysicsWorld.M05.cs:292](../Core/PhysicsWorld.M05.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `handle` | [JointHandle](JointHandle.md) | 句柄或标识，用于定位存储记录。 |
| `enable` | bool | 调用方传入的业务参数。 |
| `motorSpeed` | [FP](FP.md) | 调用方传入的业务参数。 |
| `maxMotorForce` | [FP](FP.md) | 数量、容量或边界参数。 |

### 伪代码

1. 如果满足 `!TryResolvePool(handle, JointType.Prismatic, out var pool, out int pl)`，进入条件分支。
2. 调用 `WriteColumn(...)`.
3. 调用 `WriteColumn(...)`.
4. 调用 `WriteColumn(...)`.
5. 调用 `WriteColumn(...)`.
6. 调用 `WakeJointBodies(...)`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[FP](FP.md), [JointHandle](JointHandle.md), [JointType](JointType.md), [PrismaticJointColumns](PrismaticJointColumns.md)

## SetPrismaticJointSpring

- 签名:

```csharp
public void SetPrismaticJointSpring(JointHandle handle, bool enable, FP hertz, FP dampingRatio)
```

- 源码位置: [Core/PhysicsWorld.M05.cs:305](../Core/PhysicsWorld.M05.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `handle` | [JointHandle](JointHandle.md) | 句柄或标识，用于定位存储记录。 |
| `enable` | bool | 调用方传入的业务参数。 |
| `hertz` | [FP](FP.md) | 调用方传入的业务参数。 |
| `dampingRatio` | [FP](FP.md) | 调用方传入的业务参数。 |

### 伪代码

1. 如果满足 `!TryResolvePool(handle, JointType.Prismatic, out var pool, out int pl)`，进入条件分支。
2. 调用 `WriteColumn(...)`.
3. 调用 `WriteColumn(...)`.
4. 调用 `WriteColumn(...)`.
5. 调用 `WriteColumn(...)`.
6. 调用 `WakeJointBodies(...)`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[FP](FP.md), [JointHandle](JointHandle.md), [JointType](JointType.md), [PrismaticJointColumns](PrismaticJointColumns.md)

## SetWeldJointLinearSoftness

- 签名:

```csharp
public void SetWeldJointLinearSoftness(JointHandle handle, FP hertz, FP dampingRatio)
```

- 源码位置: [Core/PhysicsWorld.M05.cs:318](../Core/PhysicsWorld.M05.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `handle` | [JointHandle](JointHandle.md) | 句柄或标识，用于定位存储记录。 |
| `hertz` | [FP](FP.md) | 调用方传入的业务参数。 |
| `dampingRatio` | [FP](FP.md) | 调用方传入的业务参数。 |

### 伪代码

1. 如果满足 `!TryResolvePool(handle, JointType.Weld, out var pool, out int pl)`，进入条件分支。
2. 调用 `WriteColumn(...)`.
3. 调用 `WriteColumn(...)`.
4. 调用 `WriteColumn(...)`.
5. 调用 `WriteColumn(...)`.
6. 调用 `WakeJointBodies(...)`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[FP](FP.md), [JointHandle](JointHandle.md), [JointType](JointType.md), [WeldJointColumns](WeldJointColumns.md)

## SetWeldJointAngularSoftness

- 签名:

```csharp
public void SetWeldJointAngularSoftness(JointHandle handle, FP hertz, FP dampingRatio)
```

- 源码位置: [Core/PhysicsWorld.M05.cs:335](../Core/PhysicsWorld.M05.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `handle` | [JointHandle](JointHandle.md) | 句柄或标识，用于定位存储记录。 |
| `hertz` | [FP](FP.md) | 调用方传入的业务参数。 |
| `dampingRatio` | [FP](FP.md) | 调用方传入的业务参数。 |

### 伪代码

1. 如果满足 `!TryResolvePool(handle, JointType.Weld, out var pool, out int pl)`，进入条件分支。
2. 调用 `WriteColumn(...)`.
3. 调用 `WriteColumn(...)`.
4. 调用 `WriteColumn(...)`.
5. 调用 `WakeJointBodies(...)`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[FP](FP.md), [JointHandle](JointHandle.md), [JointType](JointType.md), [WeldJointColumns](WeldJointColumns.md)

## SetWheelJointSpring

- 签名:

```csharp
public void SetWheelJointSpring(JointHandle handle, bool enable, FP hertz, FP dampingRatio)
```

- 源码位置: [Core/PhysicsWorld.M05.cs:347](../Core/PhysicsWorld.M05.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `handle` | [JointHandle](JointHandle.md) | 句柄或标识，用于定位存储记录。 |
| `enable` | bool | 调用方传入的业务参数。 |
| `hertz` | [FP](FP.md) | 调用方传入的业务参数。 |
| `dampingRatio` | [FP](FP.md) | 调用方传入的业务参数。 |

### 伪代码

1. 如果满足 `!TryResolvePool(handle, JointType.Wheel, out var pool, out int pl)`，进入条件分支。
2. 调用 `WriteColumn(...)`.
3. 调用 `WriteColumn(...)`.
4. 调用 `WriteColumn(...)`.
5. 调用 `WriteColumn(...)`.
6. 调用 `WakeJointBodies(...)`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[FP](FP.md), [JointHandle](JointHandle.md), [JointType](JointType.md), [WheelJointColumns](WheelJointColumns.md)

## SetWheelJointLimits

- 签名:

```csharp
public void SetWheelJointLimits(JointHandle handle, bool enable, FP lower, FP upper)
```

- 源码位置: [Core/PhysicsWorld.M05.cs:364](../Core/PhysicsWorld.M05.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `handle` | [JointHandle](JointHandle.md) | 句柄或标识，用于定位存储记录。 |
| `enable` | bool | 调用方传入的业务参数。 |
| `lower` | [FP](FP.md) | 调用方传入的业务参数。 |
| `upper` | [FP](FP.md) | 调用方传入的业务参数。 |

### 伪代码

1. 如果满足 `!TryResolvePool(handle, JointType.Wheel, out var pool, out int pl)`，进入条件分支。
2. 调用 `WriteColumn(...)`.
3. 调用 `WriteColumn(...)`.
4. 调用 `WriteColumn(...)`.
5. 调用 `WriteColumn(...)`.
6. 调用 `WriteColumn(...)`.
7. 调用 `WakeJointBodies(...)`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[FP](FP.md), [JointHandle](JointHandle.md), [JointType](JointType.md), [WheelJointColumns](WheelJointColumns.md)

## SetWheelJointMotor

- 签名:

```csharp
public void SetWheelJointMotor(JointHandle handle, bool enable, FP motorSpeed, FP maxMotorTorque)
```

- 源码位置: [Core/PhysicsWorld.M05.cs:378](../Core/PhysicsWorld.M05.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `handle` | [JointHandle](JointHandle.md) | 句柄或标识，用于定位存储记录。 |
| `enable` | bool | 调用方传入的业务参数。 |
| `motorSpeed` | [FP](FP.md) | 调用方传入的业务参数。 |
| `maxMotorTorque` | [FP](FP.md) | 数量、容量或边界参数。 |

### 伪代码

1. 如果满足 `!TryResolvePool(handle, JointType.Wheel, out var pool, out int pl)`，进入条件分支。
2. 调用 `WriteColumn(...)`.
3. 调用 `WriteColumn(...)`.
4. 调用 `WriteColumn(...)`.
5. 调用 `WriteColumn(...)`.
6. 调用 `WakeJointBodies(...)`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[FP](FP.md), [JointHandle](JointHandle.md), [JointType](JointType.md), [WheelJointColumns](WheelJointColumns.md)

## SetMotorJointLinearOffset

- 签名:

```csharp
public void SetMotorJointLinearOffset(JointHandle handle, FP offsetX, FP offsetY)
```

- 源码位置: [Core/PhysicsWorld.M05.cs:391](../Core/PhysicsWorld.M05.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `handle` | [JointHandle](JointHandle.md) | 句柄或标识，用于定位存储记录。 |
| `offsetX` | [FP](FP.md) | 调用方传入的业务参数。 |
| `offsetY` | [FP](FP.md) | 调用方传入的业务参数。 |

### 伪代码

1. 如果满足 `!TryResolvePool(handle, JointType.Motor, out var pool, out int pl)`，进入条件分支。
2. 调用 `WriteColumn(...)`.
3. 调用 `WriteColumn(...)`.
4. 调用 `WriteColumn(...)`.
5. 调用 `WriteColumn(...)`.
6. 调用 `WakeJointBodies(...)`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[FP](FP.md), [JointHandle](JointHandle.md), [JointType](JointType.md), [MotorJointColumns](MotorJointColumns.md)

## SetMotorJointAngularOffset

- 签名:

```csharp
public void SetMotorJointAngularOffset(JointHandle handle, FP angularOffset)
```

- 源码位置: [Core/PhysicsWorld.M05.cs:408](../Core/PhysicsWorld.M05.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `handle` | [JointHandle](JointHandle.md) | 句柄或标识，用于定位存储记录。 |
| `angularOffset` | [FP](FP.md) | 调用方传入的业务参数。 |

### 伪代码

1. 如果满足 `!TryResolvePool(handle, JointType.Motor, out var pool, out int pl)`，进入条件分支。
2. 调用 `WriteColumn(...)`.
3. 调用 `WriteColumn(...)`.
4. 调用 `WakeJointBodies(...)`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[FP](FP.md), [JointHandle](JointHandle.md), [JointType](JointType.md), [MotorJointColumns](MotorJointColumns.md)

## SetMotorJointForceParams

- 签名:

```csharp
public void SetMotorJointForceParams(JointHandle handle, FP maxForce, FP maxTorque, FP correctionFactor)
```

- 源码位置: [Core/PhysicsWorld.M05.cs:419](../Core/PhysicsWorld.M05.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `handle` | [JointHandle](JointHandle.md) | 句柄或标识，用于定位存储记录。 |
| `maxForce` | [FP](FP.md) | 数量、容量或边界参数。 |
| `maxTorque` | [FP](FP.md) | 数量、容量或边界参数。 |
| `correctionFactor` | [FP](FP.md) | 调用方传入的业务参数。 |

### 伪代码

1. 如果满足 `!TryResolvePool(handle, JointType.Motor, out var pool, out int pl)`，进入条件分支。
2. 调用 `WriteColumn(...)`.
3. 调用 `WriteColumn(...)`.
4. 调用 `WriteColumn(...)`.
5. 调用 `WakeJointBodies(...)`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[FP](FP.md), [JointHandle](JointHandle.md), [JointType](JointType.md), [MotorJointColumns](MotorJointColumns.md)

## SetMouseJointTarget

- 签名:

```csharp
public void SetMouseJointTarget(JointHandle handle, FVector2 target)
```

- 源码位置: [Core/PhysicsWorld.M05.cs:431](../Core/PhysicsWorld.M05.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `handle` | [JointHandle](JointHandle.md) | 句柄或标识，用于定位存储记录。 |
| `target` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |

### 伪代码

1. 如果满足 `!TryResolvePool(handle, JointType.Mouse, out var pool, out int pl)`，进入条件分支。
2. 调用 `WriteColumn(...)`.
3. 调用 `WriteColumn(...)`.
4. 调用 `WakeJointBodies(...)`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[FVector2](FVector2.md), [JointHandle](JointHandle.md), [JointType](JointType.md), [MouseJointColumns](MouseJointColumns.md)

## SetMouseJointSpring

- 签名:

```csharp
public void SetMouseJointSpring(JointHandle handle, FP hertz, FP dampingRatio)
```

- 源码位置: [Core/PhysicsWorld.M05.cs:446](../Core/PhysicsWorld.M05.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `handle` | [JointHandle](JointHandle.md) | 句柄或标识，用于定位存储记录。 |
| `hertz` | [FP](FP.md) | 调用方传入的业务参数。 |
| `dampingRatio` | [FP](FP.md) | 调用方传入的业务参数。 |

### 伪代码

1. 如果满足 `!TryResolvePool(handle, JointType.Mouse, out var pool, out int pl)`，进入条件分支。
2. 调用 `WriteColumn(...)`.
3. 调用 `WriteColumn(...)`.
4. 调用 `WriteColumn(...)`.
5. 调用 `WriteColumn(...)`.
6. 调用 `WriteColumn(...)`.
7. 调用 `WakeJointBodies(...)`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[FP](FP.md), [JointHandle](JointHandle.md), [JointType](JointType.md), [MouseJointColumns](MouseJointColumns.md)

## SetMouseJointMaxForce

- 签名:

```csharp
public void SetMouseJointMaxForce(JointHandle handle, FP maxForce)
```

- 源码位置: [Core/PhysicsWorld.M05.cs:460](../Core/PhysicsWorld.M05.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `handle` | [JointHandle](JointHandle.md) | 句柄或标识，用于定位存储记录。 |
| `maxForce` | [FP](FP.md) | 数量、容量或边界参数。 |

### 伪代码

1. 如果满足 `!TryResolvePool(handle, JointType.Mouse, out var pool, out int pl)`，进入条件分支。
2. 调用 `WriteColumn(...)`.
3. 调用 `WakeJointBodies(...)`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[FP](FP.md), [JointHandle](JointHandle.md), [JointType](JointType.md), [MouseJointColumns](MouseJointColumns.md)

## SetFlag

- 签名:

```csharp
private static long SetFlag(long current, long bit, bool value)
```

- 源码位置: [Core/PhysicsWorld.M05.cs:470](../Core/PhysicsWorld.M05.cs)
- 返回值: `long`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `current` | long | 调用方传入的业务参数。 |
| `bit` | long | 调用方传入的业务参数。 |
| `value` | bool | 调用方传入的业务参数。 |

### 伪代码

1. 返回 `value ? (current | bit) : (current & ~bit)`.

### 代码注解

- 返回语句决定调用方能获取的结果或提前结束条件。
