# ShapeStore (形状存储 — Body+Shape 合并 Entity, Companion Chunk 架构)

> 所属: Infrastructure  
> 目标文件: `Components/ShapeComponents.cs`, `Components/ShapeGeoComponents.cs`  
> 复用参考: `FixedBox2DV3/Dynamics/Shape.cs` (class), `UnionShape.cs`, `Shapes.cs`  
> 字段贡献模块: M01 (Filter/Material), M02 (Geometry/AABB/Type), M08 (Sensor flags)

## 职责

管理所有 Shape 数据的 **Body+Shape 合并 Entity + Companion Chunk** 架构:

- **Geometry 作为 Body Entity 上的 InChunk 组件**: `*Geo_N` 直接存储在 Body Chunk 的 SoA 列中
- **非几何 Shape 数据存储在 Companion Chunk**: `ShapeBP`, `ShapeMat`, `ShapeCold` 存储在独立的 Companion Chunk 中, 与 Body Chunk 1:1 Row 映射
- **不同形状类型 = 不同 *Geo_N 组件 = 不同 Archetype**: Circle、Polygon、Capsule 等各自拥有独立的几何组件
- **Companion Chunk 通过 ChunkHeader.CompanionSlots 关联**: 每个 Body Chunk 最多 4 个 Companion Slot (对应 4 个 Shape Slot)
- **多 Shape Body 使用 Slot 编号**: 每个 Slot 在 Body Chunk 有一个 `*Geo_N`, 在 Companion 有一组 `ShapeBP+ShapeMat+ShapeCold`

**架构变更**: 消除独立 Shape Entity、ShapeTransformSyncSystem、ShapeLinkage 链表、ShapeBodyRef。Shape 非几何组件从 Body Chunk 拆分到 Companion Chunk, Body Chunk 仅保留 Body 5 + *Geo_N, 大幅提升 Chunk 容量和 TGS Solver SIMD 效率。

**复用说明**: FixedBox2DV3 中 `Shape` 是 `class` (AoS, 堆分配)。我们重新设计为 Body Entity 上的 InChunk 几何组件 + Companion Chunk 非几何组件, 复用 CustomECS Archetype 基础设施。

---

## 设计原则

- **Companion Chunk 1:1 Row 映射, 零间接读**: Body Chunk 的 Row i 与 Companion Chunk 的 Row i 对应同一 Entity, BroadPhase 通过 CompanionSlots 指针直读
- **Per-Type Geometry 组件 (InChunk)**: 每种形状类型有独立大小的几何组件, 存储在 Body Chunk SoA 列中, 消除 UnionShape 144B 联合体 Blob
- **非几何组件外移 Companion**: ShapeBP(32B) + ShapeMat(32B) + ShapeCold(64B) = 128B/shape 存储在 Companion Chunk, 不计入 Body Chunk 16KB 预算
- **Body Chunk 容量大幅提升**: CircleBody 50→83 (+66%), PolygonBody 28→36 (+29%), CapsuleBody 45→71 (+58%)
- **TGS Solver 纯收益**: Solver 完全不读 Companion, 更多 body per Chunk → 更好的 SIMD 向量化
- **32B Cache Line 对齐**: 全部组件大小为 32B 整数倍, SoA 数组零 cache line split
- **即时 Q16.16 量化**: BroadPhase 从 Body PhysTransform (Q31.32 int64) 右移 16 位, 消除 ShapeTransformQ16 组件
- **软删除 + 共享 AliveMask**: Companion Chunk 共享 Body Chunk 的 AliveMask, 无独立生命周期管理
- **Generation 验证**: `ShapeCold.Revision` 防止悬空 ShapeHandle 访问已回收槽位
- **零 GC**: ECS ChunkPool 分配 Body Chunk + ChunkAllocator 分配 Companion Chunk, 无 managed 对象

---

## 所属关系

```
PhysicsWorld (全局单例)
    └── has-many Body+Shape Archetype (ECS Layer)
          ├── CircleBody Archetype (Body 5 + CircleGeo_0 = 6 InChunk + 1 Companion Slot)
          ├── PolygonBody Archetype (Body 5 + PolygonGeo_0 = 6 InChunk + 1 Companion Slot)
          ├── CapsuleBody Archetype (Body 5 + CapsuleGeo_0 = 6 InChunk + 1 Companion Slot)
          ├── Circle2Body Archetype (Body 5 + CircleGeo_0 + CircleGeo_1 = 7 InChunk + 2 Companion Slots)
          └── ... (其他形状类型组合)

Body Entity 存储架构:
    ├─ Body Chunk (16KB, InChunk 组件, SoA):
    │    ├── ChunkHeader (48B, 含 CompanionSlots[4] 指针)
    │    ├── AliveMask (共享给 Companion)
    │    ├── Body 5 Components (5 × 32B = 160B/entity)
    │    ├── *Geo_0 (CircleGeo_0=32B / PolygonGeo_0=288B / ...)
    │    ├── *Geo_1 (多 Shape, 可选)
    │    └── EntityIndex (4B)
    │
    └─ Companion Chunk Slot N (独立分配, 与 Body Chunk 1:1 Row 映射):
         ├── ShapeBP[Cap]   (32B/entity) — BroadPhase Hot (Pre-A + Phase B), 每帧每 Shape
         ├── ShapeMat[Cap]  (32B/entity) — Phase B Gather, 仅候选对
         └── ShapeCold[Cap] (64B/entity) — Pre-A (FatAABB)/Create/Destroy/BVH, 低频
         Total: 128B/entity/slot

Pipeline 读取路径:
    ├── BroadPhase Pre-A: Body Chunk 读 PhysTransform (即时 Q16 量化)
    │     + Companion Chunk 读 ShapeBP.LocalAABB + ShapeCold.FatAABB (ECS 式 SoA 访问)
    │     → PerCellRequestBuffers (per-Cell moveList/createList/destroyList)
    ├── BroadPhase Phase A: per-Cell BVH 修改 (消费 Pre-A 输出)
    │     + CellTrackerStore 读/写 ProxyKey
    ├── BroadPhase Phase B Gather:
    │     Body Chunk: *Geo_N + PhysTransform (EntityStore lookup)
    │     Companion Chunk: ShapeBP + ShapeMat (ECS 式 SoA: chunk.GetShapeBP(slot).Field(row))
    ├── NarrowPhase: 读 TransientNarrowPhaseBuffers (无需直接访问 ECS)
    ├── TGS Solver: 仅读 Body Chunk (PhysMotion/MassProps/ForceAccum/Transform)
    │     → 完全不读 Companion, 纯收益
    └── WorldQuery: Body Chunk (*Geo_N) + Companion (ShapeBP Filter + ShapeCold FatAABB)
```

---

## 消除项 (相比旧 Shape 独立 Entity 架构 + Body 内嵌 Shape 架构)

| 消除项 | 原因 |
|--------|------|
| **Shape 独立 Entity (11 Components, 302B/entity)** | Shape 组件拆分为 Body InChunk Geo + Companion 非几何 |
| **ShapeTransformSyncSystem** | Body Transform 即 Shape Transform, BroadPhase 即时量化 |
| **ShapeTransformQ16 组件 (16B)** | 消除, BroadPhase 从 PhysTransform 即时右移 16 位 |
| **ShapeBodyRef 组件 (4B)** | Shape 在 Body Entity 上, 无需反向引用 |
| **ShapeLinkage 组件 (8B)** | 无链表, Slot 编号隐含在 Archetype + CompanionSlot 中 |
| **BodyColdData.HeadShapeIndex / ShapeCount** | Archetype 隐含 Shape 数量 |
| **ShapeGeometry 联合体 Blob (144B)** | 被 per-type 精确 *Geo_N InChunk 组件替代 |
| **ShapeBP/Mat/Cold 作为 Body InChunk 组件** | 移至 Companion Chunk, Body Chunk 容量大幅提升 |

---

## Shape 组件设计 (Companion Chunk 架构)

### InChunk: Geometry 组件 (存储在 Body Chunk, 按类型独立, 全 32B 倍数对齐)

```csharp
/// <summary>
/// 圆形几何 (Slot N)。最紧凑的碰撞基元。
/// 存储在 Body Chunk SoA 列中 (InChunk 组件)。
/// 32B = center(16B) + radius(8B) + radiusSq(8B)
/// 预计算 RadiusSq 加速 Circle-Circle 距离判定 (省去运行时乘法)。
/// </summary>
public struct CircleGeo_0 : IEcsComponent  // 同理 CircleGeo_1, CircleGeo_2, CircleGeo_3
{
    /// <summary>圆心 (本地空间, Q31.32 FVector2)</summary>
    public long CenterX;
    public long CenterY;
    /// <summary>半径 (Q31.32 FP)</summary>
    public long Radius;
    /// <summary>半径平方 (Q31.32 FP, 预计算: Radius * Radius, 加速距离判定)</summary>
    public long RadiusSq;
}

/// <summary>
/// 胶囊体几何 (Slot N)。两端点 + 半径 + 预计算方向和半长。
/// 存储在 Body Chunk SoA 列中 (InChunk 组件)。
/// 64B = center1(16B) + center2(16B) + radius(8B) + direction(16B) + halfLength(8B)
/// </summary>
public struct CapsuleGeo_0 : IEcsComponent
{
    public long Center1X, Center1Y;
    public long Center2X, Center2Y;
    public long Radius;
    /// <summary>归一化方向 Center1→Center2 (Q31.32 FVector2, 预计算)</summary>
    public long DirectionX, DirectionY;
    /// <summary>半长 (Q31.32 FP, 预计算: |Center2 - Center1| / 2)</summary>
    public long HalfLength;
}

/// <summary>
/// 线段几何 (Slot N)。两端点定义, 零厚度。
/// 存储在 Body Chunk SoA 列中 (InChunk 组件)。
/// 32B = point1(16B) + point2(16B)
/// </summary>
public struct SegmentGeo_0 : IEcsComponent
{
    public long Point1X, Point1Y;
    public long Point2X, Point2Y;
}

/// <summary>
/// 凸多边形几何 (Slot N)。最多 8 顶点, 含预计算法线。
/// 存储在 Body Chunk SoA 列中 (InChunk 组件)。
/// 288B = count(4B) + pad(4B) + radius(8B) + centroid(16B) + vertices(128B) + normals(128B)
/// </summary>
public struct PolygonGeo_0 : IEcsComponent
{
    /// <summary>实际顶点数 [3,8]</summary>
    public int Count;
    /// <summary>32B 对齐填充</summary>
    public int Pad;
    /// <summary>圆角半径 (Q31.32 FP, >0 为圆角多边形)</summary>
    public long Radius;
    /// <summary>几何质心 (Q31.32 FVector2)</summary>
    public long CentroidX, CentroidY;
    /// <summary>顶点数组 (逆时针序, 本地空间, 8×16B = 128B)</summary>
    public unsafe fixed byte Vertices[128];
    /// <summary>边法线数组 (外向, 与 Vertices 对应, 8×16B = 128B)</summary>
    public unsafe fixed byte Normals[128];
}

/// <summary>
/// 链段几何 (Slot N)。一个 Segment + 两个 Ghost 顶点 + 预计算方向和长度。
/// 存储在 Body Chunk SoA 列中 (InChunk 组件)。
/// 96B = ghost1(16B) + segment(32B) + ghost2(16B) + chainId(4B) + pad(4B)
///       + direction(16B) + length(8B)
/// </summary>
public struct ChainSegGeo_0 : IEcsComponent
{
    public long Ghost1X, Ghost1Y;
    public long Point1X, Point1Y;
    public long Point2X, Point2Y;
    public long Ghost2X, Ghost2Y;
    /// <summary>所属 Chain 的 ID</summary>
    public int ChainId;
    /// <summary>32B 对齐填充</summary>
    public int Pad;
    /// <summary>线段归一化方向 Point1→Point2 (Q31.32 FVector2, 预计算)</summary>
    public long DirectionX, DirectionY;
    /// <summary>线段长度 (Q31.32 FP, 预计算: |Point2 - Point1|)</summary>
    public long Length;
}
```

### Companion: ShapeBP (BroadPhase Hot, 每帧每 Shape)

```csharp
/// <summary>
/// BroadPhase 热数据 (每 Shape Slot 一份)。
/// 存储在 Companion Chunk SoA 数组中 (通过 CompanionSlots[slotN] 访问)。
/// 32B: shapeType(1B) + flags(1B) + groupIndex(2B) + categoryBits(4B) + maskBits(4B)
///      + localMinX(4B) + localMinY(4B) + localMaxX(4B) + localMaxY(4B) + pad(4B)
/// </summary>
public struct ShapeBP : IEcsComponent  // Companion Chunk 内, 每 Slot 一个 SoA 数组
{
    /// <summary>形状类型: Circle(0)/Capsule(1)/Segment(2)/Polygon(3)/ChainSegment(4)</summary>
    public byte ShapeType;
    /// <summary>标志位: Sensor, EnableContacts, PreciseSensor 等 (M08)</summary>
    public byte Flags;
    /// <summary>碰撞组索引 (M01 FixedFilter.GroupIndex)</summary>
    public short GroupIndex;
    /// <summary>碰撞类别位 (M01 FixedFilter.CategoryBits, 32 层)</summary>
    public uint CategoryBits;
    /// <summary>碰撞掩码位 (M01 FixedFilter.MaskBits, 32 层)</summary>
    public uint MaskBits;
    /// <summary>本地空间 AABB 左边界 (int32 量化, 创建时一次性计算)</summary>
    public int LocalMinX;
    /// <summary>本地空间 AABB 下边界</summary>
    public int LocalMinY;
    /// <summary>本地空间 AABB 右边界</summary>
    public int LocalMaxX;
    /// <summary>本地空间 AABB 上边界</summary>
    public int LocalMaxY;
    /// <summary>对齐填充 (4B, 使组件 32B 整对齐, 无需 PackedBodyRef)</summary>
    public int Pad;
}
```

### Companion: ShapeMat (Phase B Gather, 仅候选对)

```csharp
/// <summary>
/// 表面材质数据 (每 Shape Slot 一份)。
/// 存储在 Companion Chunk SoA 数组中。Phase B Gather (PairFindingJob.EnsureGathered) 时通过 CompanionSlots 读取。
/// 运行时可直接写入修改 (通过 EntityStore 定位 Body Chunk → CompanionSlots), 下帧生效, 无迁移。
/// 32B = friction(8B) + restitution(8B) + rollingRes(8B) + tangentSpeed(8B)
/// </summary>
public struct ShapeMat : IEcsComponent  // Companion Chunk 内
{
    /// <summary>摩擦系数 (FP Q31.32 RawValue)</summary>
    public long Friction;
    /// <summary>恢复系数 (FP Q31.32 RawValue)</summary>
    public long Restitution;
    /// <summary>滚动阻力 (FP Q31.32 RawValue)</summary>
    public long RollingResistance;
    /// <summary>传送带切向速度 (FP Q31.32 RawValue)</summary>
    public long TangentSpeed;
}
```

### Companion: ShapeCold (Create/Destroy/BVH/Query, 低频)

```csharp
/// <summary>
/// Shape 低频数据 (每 Shape Slot 一份)。
/// 存储在 Companion Chunk SoA 数组中。
/// 64B = density(8B) + centroidX(8B) + centroidY(8B) + fatAABB(16B)
///       + cellTrackerId(4B) + revision(2B) + pad(2B) + userData(8B) + userId(8B)
/// </summary>
public struct ShapeCold : IEcsComponent  // Companion Chunk 内
{
    /// <summary>密度 (FP Q31.32 RawValue)</summary>
    public long Density;
    /// <summary>本地质心 X (FP Q31.32 RawValue)</summary>
    public long CentroidX;
    /// <summary>本地质心 Y (FP Q31.32 RawValue)</summary>
    public long CentroidY;
    /// <summary>胖 AABB 左边界 (int32, 含 margin 膨胀, BVH 用)</summary>
    public int FatMinX;
    /// <summary>胖 AABB 下边界</summary>
    public int FatMinY;
    /// <summary>胖 AABB 右边界</summary>
    public int FatMaxX;
    /// <summary>胖 AABB 上边界</summary>
    public int FatMaxY;
    /// <summary>CellTrackerStore 索引 (-1 = 未注册)。per-Cell BVH proxy 信息存储在 CellTrackerStore 中 (SideStore)。详见 CellTrackerStore.md</summary>
    public int CellTrackerId;
    /// <summary>代际版本号, 回收时递增, 防止悬空 ShapeHandle</summary>
    public ushort Revision;
    /// <summary>对齐填充 (2B)</summary>
    public ushort Pad;
    /// <summary>用户自定义数据</summary>
    public ulong UserData;
    /// <summary>用户材质 ID (低频访问)</summary>
    public ulong UserId;
}
```

---

## Companion Chunk SoA 布局

每个 Companion Chunk 对应一个 Body Chunk 的一个 Shape Slot:

```
Companion Chunk (Slot N) — 独立分配, Cap × 128B:

偏移                内容                  大小
────────────────────────────────────────────────
0                   ShapeBP[Cap]          Cap × 32B
Cap × 32            ShapeMat[Cap]         Cap × 32B
Cap × 64            ShapeCold[Cap]        Cap × 64B
────────────────────────────────────────────────
总计                                      Cap × 128B

访问方式:
  byte* companion = bodyChunk->CompanionSlots[slotN];
  ShapeBP*   bpArr   = (ShapeBP*)(companion);
  ShapeMat*  matArr  = (ShapeMat*)(companion + Cap * 32);
  ShapeCold* coldArr = (ShapeCold*)(companion + Cap * 64);

  同 Row 访问: bpArr[row], matArr[row], coldArr[row]

共享机制:
  - AliveMask: 复用 Body Chunk 的 AliveMask (Companion 无独立 Header)
  - HighWaterMark: 复用 Body Chunk 的 HWM
  - Capacity: 与 Body Chunk 相同
```

---

## Archetype 示例与内存分析

### 常见 Archetype (Companion Chunk 架构)

| Archetype | Body Chunk InChunk | Companion/Slot | 每 Entity (Body Chunk) | Body Cap | Companion Size |
|-----------|-------------------|----------------|----------------------|----------|---------------|
| **CircleBody** | 160B (Body) + 32B (CircleGeo) + 4B (EI) = 196B | 128B | **196B** | **82** | 82×128 = 10,496B |
| **PolygonBody** | 160B + 288B (PolygonGeo) + 4B = 452B | 128B | **452B** | **36** | 36×128 = 4,608B |
| **CapsuleBody** | 160B + 64B (CapsuleGeo) + 4B = 228B | 128B | **228B** | **70** | 70×128 = 8,960B |
| **SegmentBody** | 160B + 32B (SegmentGeo) + 4B = 196B | 128B | **196B** | **82** | 82×128 = 10,496B |
| **ChainSegBody** | 160B + 96B (ChainSegGeo) + 4B = 260B | 128B | **260B** | **62** | 62×128 = 7,936B |
| **Circle2Body** | 160B + 32B + 32B + 4B = 228B | 128B × 2 slots | **228B** | **70** | 70×128×2 = 17,920B |

### 容量对比 (旧合并方案 vs 新 Companion 方案)

| Archetype | 旧 (Shape InChunk) | 新 (Companion) | 提升 |
|-----------|-------------------|----------------|------|
| CircleBody | 50 | **82** | **+64%** |
| PolygonBody | 28 | **36** | **+29%** |
| CapsuleBody | 45 | **70** | **+56%** |
| SegmentBody | 50 | **82** | **+64%** |
| Circle2Body | 33 | **70** | **+112%** |

### Chunk 容量计算 (CircleBody 示例)

```
CircleBody Body Chunk (16,384 Bytes):
  ChunkHeader: 48B (含 CompanionSlots[4])
  UserData: 16B (用户自定义, 到 64B 边界)
  AliveMask: 16B (for Cap=82, ceil(82/64)*8 = 16B)
  SleepMask: 16B (与 AliveMask 相同格式, M06 休眠单一来源)

  Body Components (InChunk, SoA, 5 × 32B):
    PhysTransform[Cap]   (32B)    ← BroadPhase Hot
    PhysMotion[Cap]      (32B)    ← Solver Hot
    PhysMassProps[Cap]   (32B)    ← Solver Cold
    PhysForceAccum[Cap]  (32B)    ← Cold
    PhysBodyState[Cap]   (32B)    ← Cold
  合计: Cap × 160B

  Shape Geometry (InChunk, SoA):
    CircleGeo_0[Cap]     (32B)    ← Phase B Gather
  合计: Cap × 32B

  EntityIndex[Cap]                 Cap × 4B

  每 Entity (Body Chunk) = 160 + 32 + 4 = 196B
  HeaderAlign = 64B, AliveMask + SleepMask = 32B
  偶数 Cap 约束 + 64B SoA 对齐 → Cap = 82 (详见 BodyArchetype.md)

CircleBody Companion Chunk (Slot 0, Cap=82):
  ShapeBP[82]    = 82 × 32B  = 2,624B
  ShapeMat[82]   = 82 × 32B  = 2,624B
  ShapeCold[82]  = 82 × 64B  = 5,248B
  Total: 82 × 128B = 10,496B
```

### 内存对比 (10K bodies, 6K Circle / 3K Polygon / 1K Capsule, 全单 Shape)

| 方案 | 计算 | 总量 |
|------|------|------|
| **旧方案** (Body+Shape 全 InChunk) | Circle 6K×324B + Polygon 3K×580B + Capsule 1K×356B | **~3.9 MB** |
| **新 Companion 方案** | Body Chunks: 6K×196B+3K×452B+1K×228B + Companion: 10K×128B | **~4.0 MB (~+2%)** |

**总内存基本持平**, 但 Body Chunk 容量大幅提升 → TGS Solver SIMD 效率全面提升。

### SoA 访问热度分析

BroadPhase Pre-A 每帧每 Entity 读取:

```
Per-Chunk Hot 读取量 (CircleBody, Cap=82):
  Body Chunk: PhysTransform PosX/PosY/RotC/RotS (各 8B × 82): 82 × 32B = 2,624B
  Companion: ShapeBP (32B × 82): 2,624B

  Hot 读取量: 82 × 64B = 5,248B ≈ 5.1 KB
  L1D 64KB → ~12 个 Chunk 的 Hot 数据可同时驻留 L1
  零 cache line split
  Companion 指针: CompanionSlots[slotN] per-Chunk 解析一次 (8B), 可忽略
```

TGS Solver (#04-#09):

```
Per-Chunk 读取量 (CircleBody, Cap=82):
  仅 Body Chunk: PhysTransform + PhysMotion + PhysMassProps + PhysForceAccum
  82 × 128B = 10,496B ≈ 10.2 KB
  完全不读 Companion → 纯收益 (vs 旧方案需跳过 Shape SoA 列)
  更多 entity per Chunk → 更好的 SIMD 向量化利用率
```

---

## AddShape 操作详解 (Companion 架构)

```
PhysicsWorld.AddShape(BodyHandle bodyHandle, ShapeDef def) → ShapeHandle
```

### Step 1: 确定新 Archetype

```csharp
/// <summary>
/// 读取 Body 当前 Archetype, 计算添加新 Shape Slot 后的目标 Archetype。
/// 新 Archetype = 当前 Archetype + *Geo_N InChunk 组件。
/// Companion Slot 自动增加 (Archetype 的 CompanionSlotCount++)。
/// N = 当前 Shape Slot 数 (从 Archetype 组件集推断)。
/// </summary>
int bodyIdx = bodyHandle.Entity.Index;
var currentArchetype = EcsWorld.GetArchetype(bodyIdx);
int slotN = currentArchetype.CompanionSlotCount;

if (slotN >= MAX_SHAPE_SLOTS)
    throw new InvalidOperationException("Body 已达最大 Shape Slot 数");

var targetArchetype = ArchetypeRegistry.GetOrCreate(
    currentArchetype, slotN, def.shapeType);
```

### Step 2: ECS Entity 迁移 (Archetype 变更)

```csharp
/// <summary>
/// 将 Body Entity 从当前 Archetype 迁移到目标 Archetype。
/// ECS 自动复制所有已有 InChunk 组件 + Companion 数据到新 Chunk。
/// 新 Chunk 的 Companion Slot 已在 AllocNewChunk 时协同分配。
/// </summary>
EcsWorld.MigrateEntity(bodyIdx, targetArchetype);
```

### Step 3: 写入新 Shape 数据

```csharp
/// <summary>
/// 写入新 Shape Slot N 的数据:
/// - Body Chunk: *Geo_N InChunk 组件
/// - Companion Chunk: ShapeBP + ShapeMat + ShapeCold (通过 CompanionSlots[slotN])
/// </summary>
ref var chunk = ref GetChunk(bodyIdx);
int row = GetRow(bodyIdx);
byte* companion = chunk.GetCompanionSlot(slotN);
int cap = chunk.Capacity;

// === *Geo_N (InChunk, Body Chunk SoA) ===
switch (def.shapeType)
{
    case ShapeType.CircleShape:
        chunk->CircleGeo_N_CenterX[row] = def.circle.Center.X;
        chunk->CircleGeo_N_CenterY[row] = def.circle.Center.Y;
        chunk->CircleGeo_N_Radius[row]  = def.circle.Radius;
        chunk->CircleGeo_N_RadiusSq[row] = def.circle.RadiusSq;
        break;
    case ShapeType.PolygonShape:
        // ... 同理写入 PolygonGeo_N
        break;
    // Capsule, Segment, ChainSegment 类似...
}

// === ShapeBP (Companion, offset=0) ===
ShapeBP* bpArr = (ShapeBP*)companion;
bpArr[row].ShapeType    = (byte)def.shapeType;
bpArr[row].Flags        = def.flags;
bpArr[row].GroupIndex   = def.filter.GroupIndex;
bpArr[row].CategoryBits = def.filter.CategoryBits;
bpArr[row].MaskBits     = def.filter.MaskBits;
var localAABB = GeometryFunc.ComputeLocalAABB(def.shapeType, def.geometry);
bpArr[row].LocalMinX = localAABB.MinX;
bpArr[row].LocalMinY = localAABB.MinY;
bpArr[row].LocalMaxX = localAABB.MaxX;
bpArr[row].LocalMaxY = localAABB.MaxY;

// === ShapeMat (Companion, offset=Cap×32) ===
ShapeMat* matArr = (ShapeMat*)(companion + cap * 32);
matArr[row].Friction         = def.material.Friction;
matArr[row].Restitution      = def.material.Restitution;
matArr[row].RollingResistance = def.material.RollingResistance;
matArr[row].TangentSpeed     = def.material.TangentSpeed;

// === ShapeCold (Companion, offset=Cap×64) ===
ShapeCold* coldArr = (ShapeCold*)(companion + cap * 64);
var centroid = GeometryFunc.ComputeLocalCentroid(def.shapeType, def.geometry);
coldArr[row].Density   = def.density;
coldArr[row].CentroidX = centroid.X;
coldArr[row].CentroidY = centroid.Y;
coldArr[row].ProxyKey  = -1;
coldArr[row].Revision  = 1;
coldArr[row].UserData  = def.userData;
coldArr[row].UserId    = def.material.UserId;
```

### Step 4: 返回 ShapeHandle

```csharp
/// <summary>
/// 构造 ShapeHandle: [EntityIndex:24 | SlotIndex:3 | Reserved:5 | WorldIndex:16 | Revision:16]
/// </summary>
return new ShapeHandle(bodyIdx, slotN, worldIndex, revision: 1);
```

---

## RemoveShape 操作详解

```
PhysicsWorld.RemoveShape(ShapeHandle handle)
```

### Step 1: 验证 + 解析

```csharp
/// <summary>
/// 从 ShapeHandle 提取 EntityIndex 和 SlotIndex, 验证 Revision。
/// 通过 CompanionSlots 访问 ShapeCold。
/// </summary>
int entityIdx = handle.EntityIndex;
int slotIdx = handle.SlotIndex;
ref var chunk = ref GetChunk(entityIdx);
int row = GetRow(entityIdx);
byte* companion = chunk.GetCompanionSlot(slotIdx);
int cap = chunk.Capacity;
ShapeCold* coldArr = (ShapeCold*)(companion + cap * 64);

if (coldArr[row].Revision != handle.Revision)
    return;
```

### Step 2: per-Cell BVH Proxy 清理 + Revision 递增

```csharp
/// <summary>
/// 从所有 Cell 的 BVH 中移除该 Shape 的 proxy, 释放 CellTrackerStore 资源。
/// Revision++ 使旧 ShapeHandle 失效。
/// 详见 CellTrackerStore.md 和 PerCellBVH.md。
/// </summary>
int trackerId = coldArr[row].CellTrackerId;
if (trackerId != -1)
{
    int* proxyKeys = cellTrackerStore.GetProxyKeys(trackerId);
    byte cellCount = cellTrackerStore.GetCellCount(trackerId);
    for (int c = 0; c < cellCount; c++)
    {
        if (proxyKeys[c] != -1)
            perCellBVH.Trees[GetCellIndexFromFatAABB(coldArr[row], c)].DestroyProxy(proxyKeys[c]);
    }
    cellTrackerStore.Free(trackerId);
}
coldArr[row].Revision++;
```

### Step 3: Archetype 迁移

```csharp
/// <summary>
/// 计算移除 Slot N 后的目标 Archetype, 迁移 Entity。
/// Companion 数据由 CopyCompanionSlotFrom 同步迁移。
/// 后续 Slot 的 Companion 数据重编号 (slot K+1 → slot K)。
/// </summary>
var targetArchetype = ArchetypeRegistry.GetOrCreateWithoutSlot(
    currentArchetype, slotIdx);
EcsWorld.MigrateEntity(entityIdx, targetArchetype);
```

### Step 4: 质量重算触发

```csharp
/// <summary>标记 Body 需要重算 Mass/Inertia (延迟到下一帧)。</summary>
BodyNeedsMassRecalc.Set(entityIdx);
```

---

## 运行时材质/Filter 修改 (直接 Companion 写入)

```csharp
/// <summary>
/// 运行时修改 Shape 的材质属性。
/// 通过 EntityStore 定位 Body Chunk → CompanionSlots[slotN] → ShapeMat 写入。
/// 下一帧立即生效, 无 Archetype 迁移。
/// </summary>
public void SetMaterial(ShapeHandle handle, in SurfaceMaterial newMaterial)
{
    int entityIdx = handle.EntityIndex;
    int slotIdx = handle.SlotIndex;
    var info = EntityStore.GetInfo(entityIdx);
    var chunk = GetChunk(info.chunkIndex);
    int row = info.row;
    byte* companion = chunk.GetCompanionSlot(slotIdx);
    int cap = chunk.Capacity;

    ShapeMat* matArr = (ShapeMat*)(companion + cap * 32);
    matArr[row].Friction         = newMaterial.Friction;
    matArr[row].Restitution      = newMaterial.Restitution;
    matArr[row].RollingResistance = newMaterial.RollingResistance;
    matArr[row].TangentSpeed     = newMaterial.TangentSpeed;

    ShapeCold* coldArr = (ShapeCold*)(companion + cap * 64);
    coldArr[row].UserId = newMaterial.UserId;
}

/// <summary>
/// 运行时修改 Shape 的碰撞过滤器。
/// 通过 CompanionSlots[slotN] → ShapeBP 写入。
/// 下一帧 BroadPhase 自动使用新 Filter。
/// </summary>
public void SetFilter(ShapeHandle handle, in FixedFilter newFilter)
{
    int entityIdx = handle.EntityIndex;
    int slotIdx = handle.SlotIndex;
    var info = EntityStore.GetInfo(entityIdx);
    var chunk = GetChunk(info.chunkIndex);
    int row = info.row;
    byte* companion = chunk.GetCompanionSlot(slotIdx);

    ShapeBP* bpArr = (ShapeBP*)companion;
    bpArr[row].GroupIndex   = newFilter.GroupIndex;
    bpArr[row].CategoryBits = newFilter.CategoryBits;
    bpArr[row].MaskBits     = newFilter.MaskBits;
}
```

---

## BroadPhase 即时 Q16.16 量化 (不变)

```csharp
/// <summary>
/// BroadPhase Pre-A 中即时量化 Body Transform。
/// 直接从 PhysTransform (Q31.32 int64) 右移 16 位得到 Q16.16 int32。
/// 从 Body Chunk 读取 (InChunk 组件)。
/// </summary>
int posX_q16 = (int)(chunk->PhysTransform_PosX[row] >> 16);
int posY_q16 = (int)(chunk->PhysTransform_PosY[row] >> 16);
int rotC_q16 = (int)(chunk->PhysTransform_RotC[row] >> 16);
int rotS_q16 = (int)(chunk->PhysTransform_RotS[row] >> 16);
```

---

## 线程安全

- **AddShape / RemoveShape**: Archetype 迁移 + Companion 数据迁移, 通过 `EcsCommandBuffer` 延迟到帧结尾执行
- **BroadPhase Pre-A (FatAABBComputeJob)**: per-shape 并行, 读 Body Chunk (PhysTransform) + Companion (ShapeBP, ShapeCold), 写 ShapeCold.FatAABB (per-shape 独占)
- **BroadPhase Phase A (CellBVHUpdateJob)**: per-Cell 并行, 不直接访问 Companion (通过 PerCellRequestBuffers 间接)
- **BroadPhase Phase B (PairFindingJob)**: per-Cell 并行, 只读 Body Chunk (*Geo_N + PhysTransform) + 只读 Companion Chunk (ShapeBP + ShapeMat), ECS 式 SoA 访问
- **NarrowPhase**: 只读 TransientNarrowPhaseBuffers, 写 ContactStore
- **TGS Solver**: 仅读写 Body Chunk, 完全不接触 Companion Chunk
- **SetMaterial / SetFilter**: 直接写入 Companion Chunk (无 Archetype 迁移), 通过安全读取窗口 (帧间隙)

---

## 架构对比

| 方面 | 旧方案 (Shape 全 InChunk) | **新方案 (Companion Chunk)** |
|------|--------------------------|---------------------------|
| Body Chunk 内容 | Body 5 + ShapeBP + *Geo + ShapeMat + ShapeCold | **Body 5 + *Geo (更精简)** |
| Shape 非几何数据 | Body Chunk SoA 列 | **Companion Chunk (独立分配)** |
| CircleBody Cap | 50 | **83 (+66%)** |
| PolygonBody Cap | 28 | **36 (+29%)** |
| TGS Solver | 跳过 Shape SoA 列 | **Chunk 无 Shape 列, 纯收益** |
| BroadPhase Pre-A | 同 Chunk 直读 | **Body + Companion 双源读, ECS 式 SoA 访问** |
| Phase B Gather | 同 Chunk 直读 | **Body (*Geo+Transform) + Companion (ShapeBP+ShapeMat), ECS 式 SoA** |
| 总内存 | ~3.9 MB | **~4.0 MB (+2%)** |
| Chunk 总数 (10K) | ~251 | **~173 (−31%)** |
