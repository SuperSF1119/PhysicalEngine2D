# Module 02: 多边形碰撞 SAT + GJK (PolygonCollision)

> 依赖模块: M01 (CollisionFilter)  
> 被依赖: M03 (TGS Solver), M07 (CCD/TOI), M08 (Sensor)  
> 历史代码参考: `FixedBox2DV3/Collision/ManifoldFunc.cs`, `FixedBox2DV3/Collision/DistanceFunc.cs`, `FixedBox2DV3/Collision/Geometry/Geometry.cs`（仅作行为对照，不作为实现复用来源）  
> 贡献 Infrastructure: [ShapeStore](Infrastructure/ShapeStore.md) (Body Entity 上的 ShapeBP_N + *Geo_N + ShapeMat_N + ShapeCold_N 组件)

---

## 1. 模块职责

提供完整的碰撞检测基础设施:

- 5 种形状类型: Circle, Capsule, Polygon (凸, 最多 8 顶点), Segment, ChainSegment
- 12 种碰撞对函数 (SAT + Sutherland-Hodgman clipping + GJK fallback)
- GJK 距离算法 (ShapeDistance) + 线性形状投射 (ShapeCast)
- AABB 计算 (4 种形状)
- 凸包计算 (ConvexHull)
- 质量数据计算 (MassData: mass, centroid, rotational inertia)
- 点包含测试、射线投射、形状投射
- NarrowPhase per-Cell 碰撞分发 System/Job
- BroadPhase per-Cell 双树 BVH (Pre-A → Phase A → Post-A → Phase B Gather 融合; 溢出同帧 Resize+Retry)

---

## 2. 性能设计原则

- **碰撞分发零虚调用**: 双函数指针表 `Table` (UnionShape, CCD/Query 用) + `BufferTable` (byte\* 零拷贝, NarrowPhase 用), Burst 内联
- **NarrowPhase per-Cell 并行**: 每空间哈希 Cell 独立 Job, 数据从 L1 驻留的 CellNarrowBuffer 读取
- **Phase B: BVH Query + Gather 融合**: per-Cell 双树 BVH 查询与 Shape 数据收集在同一步完成 (PairFindingJob.EnsureGathered); 正常路径零额外管线步骤, 溢出帧由 BroadPhaseSystem 同帧 Resize + Retry 后再进入 NarrowPhase
- **Shape 去重**: per-Cell 缓冲区中同一 Shape 只收集一次, 候选对通过索引间接引用
- **Body+Shape Archetype Chunk 线性遍历**: Pre-A 以 Body+Shape Archetype Chunk 为主轴, 多 Archetype Query, SoA 线性读取 ShapeBP_N + ShapeCold_N + PhysTransform (即时 Q16 量化), 生成 PerCellRequestBuffers
- **几何函数重新实现**: ManifoldFunc/DistanceFunc/GeometryFunc 按本模块数据架构、Burst/SoA 约束和验收口径重新编写；FixedBox2DV3 仅用于行为对照和边界条件确认，不能直接移植或保留旧接口适配层
- **Per-type 几何组件**: 每种形状类型独立大小的 ECS 组件 (CircleGeo_N 32B / PolygonGeo_N 288B / ..., 全 32B 倍数对齐), 消除 UnionShape 联合体浪费

---

## 3. 类设计文档

- [ShapeTypes](M02/ShapeTypes.md) — 5 种形状几何 struct + UnionShape 联合体
- [ManifoldTypes](M02/ManifoldTypes.md) — Manifold + ManifoldPoint + 碰撞IO类型
- [ManifoldFunc](M02/ManifoldFunc.md) — 12 种碰撞对函数 + SAT helpers
- [DistanceFunc](M02/DistanceFunc.md) — GJK + ShapeDistance + ShapeCast + TOI
- [GeometryFunc](M02/GeometryFunc.md) — AABB + Hull + Mass + PointTest + RayCast
- [CollideDispatch](M02/CollideDispatch.md) — 碰撞分发表 (双函数指针表: Table + BufferTable + Batch CC API)
- [NarrowPhaseJob](M02/NarrowPhaseJob.md) — NarrowPhase per-Cell 并行 Job 设计 (SIMD 4-wide 批处理)
- [ManifoldBatch](M02/ManifoldBatch.md) — SIMD 4-wide 批量碰撞函数 (Circle-Circle FPW4 专用路径)
- [SimdGatherHelpers](M02/SimdGatherHelpers.md) — SIMD Gather 辅助函数集 (int4/uint4/FPW4 gather + 平台差异)
- [BroadPhaseJobs](M02/BroadPhaseJobs.md) — BroadPhase Pre-A + Phase A + Post-A + Phase B (PairFinding+Gather) + Overflow Retry Jobs
- [TransientNarrowPhaseBuffer](M02/TransientNarrowPhaseBuffer.md) — per-Cell 去重 NarrowPhase 瞬态缓冲区 (SIMD 对齐, 溢出同帧扩容重试)
- [BVHRefitSystem](M02/BVHRefitSystem.md) — #11 BVH 树 Refit (AABB 更新 + 树节点调整, Solver 后执行)

---

## 4. 类之间的关系

### 4.1 所属关系

```
Shape (Body Entity 上的 Slot N 组件, 详见 ShapeStore.md)
    ├── ShapeBP_N (Hot, 32B): ShapeType + Flags + Filter(cat/mask/group) + LocalAABB
    ├── *Geo_N (Medium, 按类型, 32B 倍数): CircleGeo_N(32B) / PolygonGeo_N(288B) / CapsuleGeo_N(64B) / ...
    ├── ShapeMat_N (Medium, 32B): Friction/Restitution/RollingRes/TangentSpeed
    └── ShapeCold_N (Cold, 64B): Density/Centroid/FatAABB/CellTrackerId/Revision/UserData/UserId

Manifold (碰撞流形, NarrowPhase 输出)
    ├── has-many ManifoldPoint (1-2 个接触点)
    └── 写入 ContactStore (M03) 供 Solver 使用

PerCellBVH (持久, per-Cell 双树 BVH)
    ├── StaticTree + DynamicTree (per Cell, 增量更新)
    ├── BVH proxy userData: PackedShapeId (32-bit) + AnchorCell (16-bit)
    └── Pre-A → Phase A → Post-A 增量维护, Phase B 双树查询 + Overflow Retry

CellTrackerStore (持久, per-Shape SideStore)
    ├── ProxyKeys[MaxCellSpan] + CellIndices[MaxCellSpan]
    ├── CellCount + TreeType
    └── slot 是紧凑下标, CellIndices[slot] 才是全局 cellIdx

PerCellRequestBuffers (帧瞬态, Pre-A → Phase A)
    ├── destroyList / moveList / createList (per Cell)
    └── 由 Pre-A 生成, Phase A 消费

ChangedShapes (帧瞬态, Pre-A → Post-A)
    ├── newCellIndices[MaxCellSpan] + SourceOldSlots[MaxCellSpan]
    └── Post-A 重建 CellTrackerStore slot 布局

TransientNarrowPhaseBuffers (帧瞬态, per-Cell, L1 驻留, DD/DS 分离)
    ├── 去重 Shape 数据 (Geometry + Transform + Filter + Material)
    ├── DD/DS 候选对索引 (ushort PairA, PairB)
    └── 溢出同帧扩容重试完成后 → NarrowPhasePerCellJob → ContactStore
```

### 4.2 碰撞检测数据流

```
Body+Shape Archetype Chunks (多 Archetype Query, Per-Slot)
    ↓ [FatAABBComputeJob] — Pre-A (PhysTransform 即时 Q16 + ShapeBP + ShapeCold, ECS 式 SoA)
    │   计算 newFatAABB, 读取 CellTrackerStore.CellIndices 做 Cell diff
    │   写入 PerCellRequestBuffers + ChangedShapes
PerCellRequestBuffers (destroyList / moveList / createList, per-Cell)
    ↓ [CellBVHUpdateJob] — Phase A (per-Cell 并行, 不同 Cell 完全独立)
    │   处理请求: BVH Remove/Move/Insert, create 写入 CellTrackerStore.ProxyKeys[newSlot]
    │   生成 per-Cell MovedShapeList
    ↓ [CellTrackerFinalizeJob] — Post-A (per-shape 轻量汇总)
    │   按 ChangedShapes 写 CellIndices/CellCount/TreeType, remap retained ProxyKey, 清理无效槽
PerCellBVH (StaticTree + DynamicTree, per-Cell 持久)
    ↓ [PairFindingJob] — Phase B (per-Cell 并行, 双树查询 + Gather 融合)
    │   ├── DD: DynamicTree vs DynamicTree 查询
    │   ├── DS: DynamicTree vs StaticTree 查询
    │   ├── AnchorCell 去重 (BVH proxy userData 64-bit)
    │   ├── ShouldCollideFast (M01, uint category/mask)
    │   └── EnsureGathered → CellNarrowBuffer (去重 Shape 数据)
    │       读取: 同一 Entity Chunk (*Geo_N + ShapeMat_N + ShapeBP_N + PhysTransform)
    │       ECS 式 SoA 访问: chunk.GetShapeBP(slot).Field(row)
    ↓ [Overflow Detect→Resize→Retry] — rare path, BroadPhaseSystem 内部正确性屏障
    │   若 OverflowCellIds 非空: Complete Phase B → Resize CellNarrowBuffer → 仅重跑溢出 Cell
TransientNarrowPhaseBuffers (per-Cell, L1 驻留, DD/DS 分离)
    ↓ [NarrowPhasePerCellJob] — per-Cell IJobParallelFor
    │   DD 循环 + DS 循环 (零分支, 分开处理)
    │   ShouldCollideFull (M01, 含 GroupIndex + ShouldCollideConnected)
    │   → CollideDispatch.CollideFromBuffer(typeA, typeB, byte* geo, long pos/rot, ref cache)
    │     → BufferTable entry: byte* zero-copy cast → ManifoldFunc.CollideXxx
    │   → FrictionRestitutionMix (M01) → CellContactOutput (含 DistanceCache)
    ↓ [MergeContactsJob] — 合并 per-Cell 输出, 去重跨 Cell 候选
ContactStore (Manifold + mixed material data)
    ↓ M03 TGS Solver
```

### 4.3 碰撞对矩阵 (12 函数)

```
                Circle    Capsule    Polygon    Segment    ChainSeg
Circle          CC        --         --         --         --
Capsule         CpC       CpCp       --         --         --
Polygon         PC        PCp        PP         --         --
Segment         SC        SCp        SP         --         --
ChainSegment    ChC       ChCp       ChP        --         --

CC   = CollideCircles
CpC  = CollideCapsuleAndCircle
PC   = CollidePolygonAndCircle
CpCp = CollideCapsules (→ MakeCapsule + CollidePolygons)
SCp  = CollideSegmentAndCapsule (→ as zero-radius capsule)
PCp  = CollidePolygonAndCapsule
PP   = CollidePolygons (SAT + ClipPolygons)
SC   = CollideSegmentAndCircle (→ CollideCapsuleAndCircle)
SP   = CollideSegmentAndPolygon
ChC  = CollideChainSegmentAndCircle (ghost Voronoi)
ChCp = CollideChainSegmentAndCapsule (GJK + clip)
ChP  = CollideChainSegmentAndPolygon (GJK + SAT/clip, ~404行)
```

矩阵是下三角: 碰撞分发表自动交换 A/B 使 typeA >= typeB, 避免重复函数。

---

## 5. 使用说明

### 5.1 创建形状

```csharp
// 创建圆形
var circle = new Circle { Center = FVector2.Zero, Radius = FP.FromFloat(0.5f) };
var shapeHandle = world.CreateCircleShape(bodyHandle, circle, filter, material);

// 创建凸多边形 (最多 8 顶点, 自动计算 ConvexHull)
var vertices = stackalloc FVector2[4] { ... };
var hull = GeometryFunc.ComputeHull(vertices, 4);
var polygon = GeometryFunc.MakePolygon(hull, FP.Zero); // radius=0
var shapeHandle = world.CreatePolygonShape(bodyHandle, polygon, filter, material);

// 创建 Box (快捷方法)
var box = GeometryFunc.MakeBox(halfWidth, halfHeight);
var shapeHandle = world.CreatePolygonShape(bodyHandle, box, filter, material);
```

### 5.2 世界查询

```csharp
// 射线投射
world.RayCast(origin, direction, maxDistance, queryFilter, out var hit);

// AABB 区域查询
world.OverlapAABB(aabb, queryFilter, results, maxResults);

// 形状投射 (sweep)
world.ShapeCast(shape, startTransform, translation, queryFilter, out var cast);
```

---

## 6. 注意事项

### 6.1 Polygon 最多 8 顶点

Box2D v3 限制凸多边形最多 8 个顶点 (FixedArray8)。这不是任意限制 -- SAT 分离轴数量 = 顶点数, 超过 8 顶点性能急剧下降。复杂形状应分解为多个凸多边形。

### 6.2 ChainSegment 的 Ghost 顶点

ChainSegment 包含 Ghost1/Ghost2 顶点用于消除内部碰撞。Ghost 顶点来自 Chain 中相邻 Segment, 在 CollideChainSegmentAndXxx 中用于法线平滑和 Gauss-map 分类。

### 6.3 碰撞分发表的对称性

12 个碰撞函数覆盖下三角矩阵 (typeA >= typeB)。分发表在 typeA < typeB 时交换 A/B 后查表。交换后 Manifold 的 normalDirection 翻转。

### 6.4 Per-type 几何组件 vs UnionShape

新架构使用 per-type 独立 ECS 组件 (CircleGeo_N 32B / PolygonGeo_N 288B / ..., 全 32B 倍数对齐, 含预计算值), 消除了旧 UnionShape 联合体 (144B Blob) 对小形状的内存浪费 (Circle 从 144B → 32B)。UnionShape (~296B) 仍用于碰撞计算 (ManifoldFunc), 但数据来源是 CellNarrowBuffer, 非直接从 ECS。

### 6.5 GJK vs SAT 的使用场景

- **SAT**: Polygon-Polygon (CollidePolygons), Polygon-Circle, Polygon-Capsule — 精确, 无迭代
- **GJK**: ShapeDistance (任意形状对的距离), ChainSegment-Polygon/Capsule (特征选择), ShapeCast (线性扫掠)
- SAT 优先用于 NarrowPhase 碰撞检测 (因为需要接触点); GJK 用于距离查询和 TOI

---

## 7. 管线集成点

```
#01 BroadPhaseSystem
    Pre-A: FatAABBComputeJob (per-Archetype-Chunk, 多 Archetype Query, Per-Slot):
        以 Body+Shape Archetype Chunk 为主轴
        SoA 线性读: PhysTransform (即时 Q16 量化) + ShapeBP_N (Filter + LocalAABB) + ShapeCold_N (FatAABB)
        ECS 式 SoA 访问: chunk.GetShapeBP(slot).LocalAABB(row) 等
        零间接读 (消除 ShapeTransformSyncSystem 和 EntityStore.GetInfo)
        计算 newFatAABB, 读取 CellTrackerStore.CellIndices 做 Cell diff
        → 写入 PerCellRequestBuffers + ChangedShapes

    Phase A: CellBVHUpdateJob (per-Cell 并行, 不同 Cell 完全独立):
        消费 PerCellRequestBuffers (destroyList / moveList / createList)
        BVH Remove / MoveProxy / Insert → create 写入 CellTrackerStore.ProxyKeys[newSlot]
        生成 per-Cell MovedShapeList

    Post-A: CellTrackerFinalizeJob (per-shape 轻量):
        按 ChangedShapes 写 CellIndices/CellCount/TreeType
        remap retained ProxyKey, 保留 create ProxyKey, 清理无效槽

    Phase B: PairFindingJob (per-Cell 并行, 双树 BVH Query + Gather 融合):
        DD: DynamicTree vs DynamicTree 查询
        DS: DynamicTree vs StaticTree 查询
        AnchorCell 去重 (BVH proxy userData 64-bit: PackedShapeId + AnchorCell)
        + ShouldCollideFast (M01, uint category/mask)
        + EnsureGathered → CellNarrowBuffer (去重 Shape 数据, ECS 式 Companion Chunk 访问):
            PackedShapeId → EntityIndex + SlotIndex → 同一 Entity Chunk 直读
            (*Geo_N + ShapeMat_N + ShapeBP_N + PhysTransform, 零跨 Entity 间接)
        输出: TransientNarrowPhaseBuffers (每 Cell 一个 Buffer, DD/DS 分离)
        若 OverflowCellIds 非空: Complete Phase B → Resize CellNarrowBuffer → PairFindingRetryJob 仅重跑溢出 Cell
        约束: NarrowPhaseSystem 只能读取 Retry 完成后的完整 TransientNarrowPhaseBuffers

#02 NarrowPhaseSystem
    NarrowPhasePerCellJob (per-Cell, IJobParallelFor):
        从 CellNarrowBuffer 读取所有数据 (L1 完全命中)
        DD 循环 + DS 循环 (零分支, 分开处理)
        ShouldCollideFullFromBuffer (M01, 含 GroupIndex + ShouldCollideConnected)
        CollideDispatch.CollideFromBuffer(typeA, typeB, byte* geo, long pos/rot, ref cache)
        → BufferTable[typeA*5+typeB]: byte* zero-copy cast → ManifoldFunc.CollideXxx
        MixFriction/Restitution (M01) → CellContactOutput (含 Manifold + DistanceCache)

    MergeContactsJob (单线程):
        合并所有 Cell 的 ContactCandidate → ContactStore
        处理跨 Cell 去重, Contact 新建/更新/删除

#11 BVHRefitSystem
    更新 DynamicTree 中 Shape 的 FatAABB
    (用于 WorldQuery, 不用于帧内 BroadPhase)
```

---

## 8. 性能分析

| 指标 | 值 |
|------|-----|
| 碰撞分发 (CollideFromBuffer) | BufferTable 查表 ~5 cycles + Transform 重建 ~4 cycles = ~9 cycles, Burst 内联消除调用开销, Geometry 零拷贝 cast |
| Circle-Circle | ~50 cycles (最轻碰撞对) |
| Polygon-Polygon | ~500-2000 cycles (SAT + clip, 取决于顶点数) |
| ChainSegment-Polygon | ~1000-3000 cycles (GJK + SAT/clip) |
| GJK ShapeDistance | ~200-1000 cycles (取决于迭代次数, 通常 3-8 次) |
| AABB 计算 (per shape) | ~20-50 cycles (取决于形状类型) |
| ConvexHull (8 点) | ~500 cycles (一次性, 创建时) |
| MassData 计算 | ~100-300 cycles (一次性, 创建时) |
| NarrowPhase per-Cell 并行度 | ~50+ 活跃 Cell (vs 旧方案 4-8 分区) |
| NarrowPhase 数据读延迟 | ~4 cycle/load (L1, vs 旧方案 ~12-30 cycle L2/L3) |
| BroadPhase Pre-A + Phase A + Post-A | ~319 μs (10K shapes, 50×50 grid, 8核) |
| TransientNarrowPhaseBuffer 每 unique shape | ~196B (Geometry + Transform + Filter + Material) |
| NarrowPhase 总耗时改善 | **~35%** (L1 vs L2 + 去重) |

---

## 9. 目标文件清单

### M02 自有文件

| 文件 | 内容 |
|------|------|
| `Collision/Shapes/ShapeTypes.cs` | Circle, Capsule, Polygon, Segment, ChainSegment, UnionShape, ShapeType enum |
| `Collision/ManifoldTypes.cs` | Manifold, ManifoldPoint, DistanceCache, DistanceProxy, IO structs |
| `Collision/ManifoldFunc.cs` | 12 碰撞对函数 + ClipPolygons + FindMaxSeparation |
| `Collision/DistanceFunc.cs` | GJK core + ShapeDistance + ShapeCast |
| `Collision/GeometryFunc.cs` | AABB + Hull + Mass + PointTest + RayCast + ShapeCast wrappers |
| `Collision/CollideDispatch.cs` | 碰撞分发表 (双函数指针表: Table + BufferTable, 12×2=24 entries) |
| `Collision/ManifoldBatch.cs` | SIMD 4-wide 批量碰撞 (CollideCirclesBatch4, 绕过 BufferTable) |
| `Collision/SimdGatherHelpers.cs` | SIMD Gather 辅助函数集 (int4/uint4/FPW4/CircleGeo4 gather) |
| `Systems/NarrowPhaseSystem.cs` | NarrowPhase per-Cell Job 分发 + MergeContactsJob |
| `Systems/BroadPhaseSystem.cs` | BroadPhase Pre-A + Phase A + Post-A + Phase B + Overflow Retry Jobs |
| `BroadPhase/PerCellBVH.cs` | per-Cell 双树 BVH (Static + Dynamic) |
| `BroadPhase/CellTrackerStore.cs` | per-Shape BVH proxy 跟踪 (SideStore) |
| `BroadPhase/PerCellRequestBuffers.cs` | Pre-A → Phase A 帧瞬态请求缓冲 |
| `BroadPhase/TransientNarrowPhaseBuffer.cs` | CellNarrowBuffer + TransientNarrowPhaseBuffers (DD/DS, 溢出同帧扩容重试) |

### M02 向 Infrastructure 贡献的字段

| Infrastructure 文件 | M02 贡献 | 详细设计 |
|---------------------|---------|---------|
| `Components/ShapeComponents.cs` | ShapeBP_N (ShapeType+Flags+Filter+LocalAABB), ShapeMat_N (Material), ShapeCold_N (Density+Centroid+FatAABB+CellTrackerId+Revision+UserData) | [ShapeStore.md](Infrastructure/ShapeStore.md) |
| `Components/ShapeGeoComponents.cs` | CircleGeo_N, CapsuleGeo_N, PolygonGeo_N, SegmentGeo_N, ChainSegGeo_N (per-type 独立大小) | [ShapeStore.md](Infrastructure/ShapeStore.md) |
| `Components/PhysicalComponentMemoryLayoutProvider.cs` | ShapeGeo_N 与 Body 热路径组件的显式 SoA 字段偏移 / end offset / padding, 通过 `IComponentMemoryLayoutProvider` 注入 CustomECS | [BodyArchetype.md](Infrastructure/BodyArchetype.md) |
| `BroadPhase/TransientAABBBuffer.cs` | [调试/辅助] AABB 字段, PackedShapeIds (仅首帧全量建树) | [TransientAABBBuffer.md](Infrastructure/TransientAABBBuffer.md) |
| `BroadPhase/PerCellBVH.cs` | per-Cell StaticTree + DynamicTree | [PerCellBVH.md](M02/PerCellBVH.md) |
| `BroadPhase/CellTrackerStore.cs` | per-Shape ProxyKeys + CellCounts + TreeTypes | [CellTrackerStore.md](Infrastructure/CellTrackerStore.md) |
| `BroadPhase/PerCellRequestBuffers.cs` | per-Cell destroyList/moveList/createList | [BroadPhaseJobs.md](M02/BroadPhaseJobs.md) |
| `BroadPhase/TransientNarrowPhaseBuffer.cs` | CellNarrowBuffer, TransientNarrowPhaseBuffers (DD/DS, 溢出同帧扩容重试) | [TransientNarrowPhaseBuffer.md](M02/TransientNarrowPhaseBuffer.md) |
