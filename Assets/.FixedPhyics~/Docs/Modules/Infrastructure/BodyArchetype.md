# Body Archetype (Body+Shape ECS 原型, Companion Chunk 架构)

> 所属: Infrastructure  
> 目标文件: `Components/PhysBody*.cs`, `Components/ShapeGeoComponents.cs`  
> 定义来源: 主计划 ecs_physics_full_v1, ShapeStore.md  
> 架构: Body Chunk (InChunk: Body 5 + *Geo_N) + Companion Chunk (ShapeBP + ShapeMat + ShapeCold)

## 职责

定义 Body+Shape 在 ECS 层的 Archetype 组件组合。Body Chunk 仅包含 Body 基础组件和几何组件 (InChunk), Shape 非几何数据存储在 Companion Chunk 中 (1:1 Row 映射)。不同形状类型和数量组合形成不同 Archetype。这是物理管线中 **SIMD Chunk 迭代** 的核心数据。

**架构变更**: Shape 不再是独立 ECS Entity。ShapeBP/ShapeMat/ShapeCold 从 Body Chunk 拆分到 Companion Chunk, Body Chunk 仅保留 Body 5 + *Geo_N, 大幅提升 Chunk 容量。Companion Chunk 通过 ChunkHeader.CompanionSlots 与 Body Chunk 关联。

**布局约束**: 物理热路径组件自行实现内存布局, 不依赖 CustomECS 默认布局推断。FixedPhyics 侧提供 `PhysicalComponentMemoryLayoutProvider : IComponentMemoryLayoutProvider`, 在创建 `EcsWorld` / Archetype 时传入, 为 Body 5 个基础组件与各类 `*Geo_N` 组件显式返回 SoA 字段偏移、组件 end offset 与 padding。

---

## Body 基础组件 (所有 Archetype 共有, 5 Components, 160B, 全部 32B 对齐, InChunk)

原 8 个组件按语义相关性合并为 5 个, 每个 32B (cache line 半宽), 消除 SoA 数组中 cache line split。

```
Body Chunk — InChunk 组件 (5 × 32B = 160B):
    ├── PhysTransform  (32B) — PosX/PosY/RotC/RotS (long Q31.32)
    ├── PhysMotion     (32B) — LinVelX/LinVelY/AngVel/GravityScale (long)
    │                          合并 PhysVelocity + PhysGravityScale: 积分阶段一起读
    ├── PhysMassProps   (32B) — InvMass/InvInertia/LinDamping/AngDamping (long)
    │                          合并 PhysMassInv + PhysDamping: Solver/积分共读常数
    ├── PhysForceAccum (32B) — ForceX/ForceY/Torque/Pad (long)
    │                          原 24B + 8B 对齐填充
    └── PhysBodyState  (32B) — HalfW/HalfH(long) + BodyType(1B)/Flags(1B)/MotionLocks(1B)/Pad(13B)
                               合并 PhysExtent + PhysBodyConfig: 低频读, 减少 SoA 列数
                               Flags (PhysBodyFlags): IsBullet(bit0) / AllowFastRotation(bit1) / IsDisabled(bit2)
                               MotionLocks (MotionLockFlags): LockLinearX/Y / LockAngularZ (替代旧 FixedRotation)
                               (SleepTimer 在 BodyColdData.SleepTime, 回收 8B 为 padding)
```

---

## Shape Geometry 组件 (InChunk, 存储在 Body Chunk)

每个 Shape Slot N 的几何组件直接存储在 Body Chunk SoA 列中:

| 组件 | 大小 | 管线阶段 | 说明 |
|------|------|---------|------|
| `CircleGeo_N` | 32B | Phase B Gather, CCD | Center + Radius + RadiusSq |
| `CapsuleGeo_N` | 64B | Phase B Gather, CCD | Centers + Radius + Direction + HalfLength |
| `SegmentGeo_N` | 32B | Phase B Gather | Point1 + Point2 |
| `PolygonGeo_N` | 288B | Phase B Gather | Count + Radius + Centroid + Vertices[8] + Normals[8] |
| `ChainSegGeo_N` | 96B | Phase B Gather | Ghost1 + Segment + Ghost2 + ChainId + Direction + Length |

组件详细定义见 [ShapeStore.md](ShapeStore.md)。

---

## 自定义组件内存布局 (IComponentMemoryLayoutProvider)

物理组件必须由 FixedPhyics 自己声明布局, 以保证 Chunk 容量、SIMD 对齐和后续 Gather/Scatter 字段访问稳定。

### 规则

- `Components/PhysicalComponentMemoryLayoutProvider.cs` 实现 `IComponentMemoryLayoutProvider`
- Provider 只处理 FixedPhyics 组件; 非物理组件返回 `false`, 交回 CustomECS 默认布局
- Body 5 个基础组件固定为 32B, 字段 offset 与文档中的 4×8B/低频 byte 字段布局一致
- `CircleGeo_N` / `CapsuleGeo_N` / `SegmentGeo_N` / `PolygonGeo_N` / `ChainSegGeo_N` 按 per-type 固定大小返回布局, 不走反射/自动 packing
- `SleepMask` 属于 Chunk Payload, `BodyColdData` 属于 `SideStoreBlock`, 二者不作为普通 ECS component field 混入 Chunk 组件布局
- 每次新增或调整物理组件字段时, 必须同步更新 provider 的 field offset / end offset / padding, 并以 `FixedPhyics.csproj --no-restore` 作为构建基线检查

### 布局提供者职责

```csharp
public sealed class PhysicalComponentMemoryLayoutProvider : IComponentMemoryLayoutProvider
{
    public bool TryGetComponentLayout(
        in ComponentMemoryLayoutRequest request,
        out ComponentMemoryLayout layout)
    {
        // 根据 FixedPhyics component bit/index 返回 ComponentMemoryLayout.SoA(...)
        // 未识别的组件返回 false。
    }
}
```

该 provider 是物理框架和 CustomECS 内存布局之间的唯一契约点。物理代码不得依赖默认字段顺序碰巧等于期望布局。

---

## Companion Chunk 组件 (非几何 Shape 数据, per-Slot)

每个 Shape Slot 的 Companion Chunk 包含 3 个 SoA 数组:

| 组件 | 大小 | 管线阶段 | 说明 |
|------|------|---------|------|
| `ShapeBP[Cap]` | 32B | BroadPhase Pre-A + Phase B (每帧) | ShapeType + Flags + Filter + LocalAABB |
| `ShapeMat[Cap]` | 32B | Phase B Gather (仅候选对) | Friction + Restitution + RollingRes + TangentSpeed |
| `ShapeCold[Cap]` | 64B | Pre-A (FatAABB) / Create/Destroy/BVH | Density + Centroid + FatAABB + CellTrackerId + Revision + UserData + UserId |

**Total**: 128B per entity per Companion Slot

Companion Chunk 通过 `bodyChunk->ChunkHeader.CompanionSlots[slotN]` 访问, 与 Body Chunk 共享 AliveMask / HighWaterMark / Capacity。

---

## 常见 Archetype 定义 (Companion 架构)

### 单 Shape Body (约 80%)

```
CircleBody Archetype:
    InChunk: Body 5 + CircleGeo_0 = 6 Components
    Companion: 1 Slot (ShapeBP + ShapeMat + ShapeCold)
    Body Chunk: 160B (Body) + 32B (CircleGeo_0) + 4B (EI) = 196B/entity
    Body Cap: 82 (偶数约束, 64B SoA 对齐精确计算)
    Companion: 82 × 128B = 10,496B

PolygonBody Archetype:
    InChunk: Body 5 + PolygonGeo_0 = 6 Components
    Companion: 1 Slot
    Body Chunk: 160B + 288B (PolygonGeo_0) + 4B = 452B/entity
    Body Cap: 36 (精确计算, 100% Chunk 利用率)
    Companion: 36 × 128B = 4,608B

CapsuleBody Archetype:
    InChunk: Body 5 + CapsuleGeo_0 = 6 Components
    Companion: 1 Slot
    Body Chunk: 160B + 64B (CapsuleGeo_0) + 4B = 228B/entity
    Body Cap: 70 (偶数约束)
    Companion: 70 × 128B = 8,960B

SegmentBody Archetype:
    InChunk: Body 5 + SegmentGeo_0 = 6 Components
    Companion: 1 Slot
    Body Chunk: 160B + 32B + 4B = 196B/entity
    Body Cap: 82 (同 CircleBody)
    Companion: 82 × 128B = 10,496B

ChainSegBody Archetype:
    InChunk: Body 5 + ChainSegGeo_0 = 6 Components
    Companion: 1 Slot
    Body Chunk: 160B + 96B + 4B = 260B/entity
    Body Cap: 62 (偶数, 精确验证通过)
    Companion: 62 × 128B = 7,936B
```

### 多 Shape Body (约 20%)

```
Circle2Body Archetype:
    InChunk: Body 5 + CircleGeo_0 + CircleGeo_1 = 7 Components
    Companion: 2 Slots
    Body Chunk: 160B + 32B + 32B + 4B = 228B/entity
    Body Cap: 70 (偶数约束, 同 CapsuleBody)
    Companion: 70 × 128B × 2 = 17,920B

CirclePolyBody Archetype:
    InChunk: Body 5 + CircleGeo_0 + PolygonGeo_1 = 7 Components
    Companion: 2 Slots
    Body Chunk: 160B + 32B + 288B + 4B = 484B/entity
    Body Cap: 33 (奇数但精确验证通过: 总 16,288B, 大 PolygonGeo 吸收 padding)
    Companion: 33 × 128B × 2 = 8,448B

Polygon2Body Archetype:
    InChunk: Body 5 + PolygonGeo_0 + PolygonGeo_1 = 7 Components
    Companion: 2 Slots
    Body Chunk: 160B + 288B + 288B + 4B = 740B/entity
    Body Cap: 22 (偶数, 100% 利用率)
    Companion: 22 × 128B × 2 = 5,632B
```

---

## Chunk 分配器 SoA 数组 64B 对齐要求

ECS Chunk 分配器需保证**每个 SoA 数组的起始地址在 64B 边界** (cache line start)。
布局顺序对齐 [ArchetypeChunk.cs](../../../../.cursor/plans/custom-archetype-ecs-details/07-ArchetypeChunk.md):

```
Body Chunk Layout (64B 对齐, 精确偏移):
  [ChunkHeader 48B]                    offset 0x000
  [UserData 16B]                       offset 0x030 → 用户自定义数据区 (到 64B 边界)
  ──── 64B boundary ────
  [AliveMask: ceil(Cap/64)*8 bytes]    offset 0x040 (64B aligned)
  [SleepMask: ceil(Cap/64)*8 bytes]    紧跟 AliveMask (M06 休眠状态单一来源)
  [EntityIndices: Cap*4 bytes]         紧跟 SleepMask (无需 64B 对齐)
  [Pad to 64B boundary]               → 第一个 SoA 列在 64B 边界
  [T0[Cap]: InChunk Component 0]       (64B aligned)
  [Pad to 64B boundary]               仅当 Cap*sizeof(T) 不是 64B 倍数时
  [T1[Cap]: InChunk Component 1]       (64B aligned)
  ...
  [TN[Cap]: InChunk Component N]       最后一列无需尾部对齐

UserData 区 (16B):
  - Header(48B) 到 64B 边界的间隙, 由用户自定义
  - 由 ChunkAllocator.MemClear 初始化为全零
  - 物理框架可存放 per-Chunk 级元数据

SleepMask:
  - 格式与 AliveMask 完全相同: ulong[ceil(Cap/64)]
  - bit=1 → slot 正在休眠, bit=0 → slot 清醒
  - 热路径: awakeMask = AliveMask[word] & ~SleepMask[word]

对齐约束:
  - Cap 为偶数时: Cap×32B = 64B 倍数 → 32B 组件列之间零 padding
  - Cap 为奇数时: Cap×32B ≡ 32 mod 64 → 每列后 32B padding (N 列共 N×32B 浪费)
  → 所有 32B 组件的 Archetype: Cap 限制为偶数, 消除全部 inter-column padding

所有 InChunk 组件大小为 32B 倍数, 零 cache line split
Companion Chunk 同样 64B 对齐, SoA 数组线性排列 (无需 inter-column padding, 组件固定 32B/64B)
```

---

## Chunk 容量计算 (精确公式)

### 通用公式

```
输入:
  ChunkSize       = 16384 bytes
  HeaderSize      = 48 bytes (ChunkHeader, 含 CompanionSlots[4])
  UserDataSize    = 16 bytes (Header 到 64B 边界的间隙, 用户自定义)
  HeaderAlign     = 64 bytes (Header 48B + UserData 16B)
  Components      = [(size_0, align_0), (size_1, align_1), ...] (InChunk 组件列表)
  EntityIndexSize = 4 bytes

公式 (迭代求解):
  1. 初始估算:
     perEntity = EntityIndexSize + sum(component_sizes)
     Cap_guess = (ChunkSize - HeaderAlign) / perEntity

  2. 约束 Cap 为偶数 (当所有组件 ≤64B 且 32B 倍数时):
     Cap = Cap_guess & ~1    // 向下取偶, 消除 inter-column 64B padding

  3. 精确验证:
     offset = HeaderAlign    // 64 (Header 48B + UserData 16B)
     aliveMaskBytes = ceil(Cap / 64) * 8
     sleepMaskBytes = ceil(Cap / 64) * 8    // 与 AliveMask 相同
     offset += aliveMaskBytes + sleepMaskBytes
     offset += Cap * EntityIndexSize
     offset = alignUp(offset, 64)   // 第一个 SoA 列 64B 对齐
     for each component of size S:
         assert(offset % 64 == 0)   // 列起始 64B 对齐
         offset += Cap * S
         if (not last column):
             offset = alignUp(offset, 64)   // 列间 64B 对齐
     assert(offset <= ChunkSize)

  4. 若 offset > ChunkSize: Cap -= 2, 重试步骤 3
```

### CircleBody (最常见, ~60%)

```
CircleBody Body Chunk (16,384 Bytes):

组件: 5 Body × 32B + CircleGeo_0 × 32B = 6 列, 全部 32B
perEntity = 4 + 6×32 = 196B
Cap_guess = (16384 - 64) / 196 = 83.2 → 83 → 偶数约束 → 82

精确验证 (Cap=82):
  offset 0x000: Header 48B + UserData 16B = 64B
  offset 0x040: AliveMask = ceil(82/64)*8 = 16B          → ends 0x050 (80)
  offset 0x050: SleepMask = ceil(82/64)*8 = 16B          → ends 0x060 (96)
  offset 0x060: EntityIndices = 82×4 = 328B               → ends 0x1A8 (424)
  offset 0x1A8: Pad to 64B → 0x1C0 (448)                  padding = 24B
  offset 0x1C0: PhysTransform[82] = 82×32 = 2624B         → ends 0x0C00 (3072) ✓ 64B aligned
  offset 0x0C00: PhysMotion[82] = 2624B                   → ends 0x1640 (5696)  ✓
  offset 0x1640: PhysMassProps[82] = 2624B                → ends 0x2080 (8320)  ✓
  offset 0x2080: PhysForceAccum[82] = 2624B               → ends 0x2AC0 (10944) ✓
  offset 0x2AC0: PhysBodyState[82] = 2624B                → ends 0x3500 (13568) ✓
  offset 0x3500: CircleGeo_0[82] = 2624B                  → ends 0x3F40 (16192) ✓
  总计: 16192 / 16384 = 98.8% 利用率. 余 192B.

  (Cap=83 odd → 每列 83×32=2656, 不是 64B 倍数, 6 列需 5×32B=160B padding → 总 16544 > 16384 溢出)
  (SleepMask 16B 被原 Pad 40B→24B 吸收, Cap=82 不变)

CircleBody Companion Chunk: 82 × 128B = 10,496B
```

### PolygonBody (~30%)

```
PolygonBody Body Chunk:

组件: 5 Body × 32B + PolygonGeo_0 × 288B = 6 列
perEntity = 4 + 160 + 288 = 452B
Cap_guess = (16384 - 64) / 452 = 36.1 → 36 (偶数 ✓)

精确验证 (Cap=36):
  offset 0x040: AliveMask = ceil(36/64)*8 = 8B            → ends 72
  offset 72: EntityIndices = 36×4 = 144B                   → ends 216
  Pad to 256 (40B)
  5 Body 列 × 36×32 = 1152B (1152/64=18 ✓), 连续 5 列: 256+5×1152 = 6016
  PolygonGeo_0: 36×288 = 10368B (10368/64=162 ✓)          → 6016+10368 = 16384
  总计: 16384 / 16384 = 100% 利用率. ✓

Companion Chunk: 36 × 128B = 4,608B
```

### CapsuleBody (~10%)

```
CapsuleBody Body Chunk:

组件: 5 Body × 32B + CapsuleGeo_0 × 64B = 6 列
perEntity = 4 + 160 + 64 = 228B
Cap_guess = (16384 - 64) / 228 = 71.6 → 71 → 偶数约束 → 70

精确验证 (Cap=70):
  offset 0x040: AliveMask = 16B                            → ends 80
  offset 80: EntityIndices = 70×4 = 280B                   → ends 360
  Pad to 384 (24B)
  5 Body 列 × 70×32 = 2240B (2240/64=35 ✓): 384+5×2240 = 11584
  CapsuleGeo_0: 70×64 = 4480B (4480/64=70 ✓)              → 11584+4480 = 16064
  总计: 16064 / 16384 = 98.0%. 余 320B.

Companion Chunk: 70 × 128B = 8,960B
```

### 各 Archetype 容量总览 (64B 对齐精确计算)

| Archetype | 每 Entity (Body Chunk) | Body Cap | 旧 Cap | 提升 | Companion Size | Chunk 利用率 |
|-----------|----------------------|----------|--------|------|---------------|-------------|
| CircleBody | 196B | **82** | 50 | **+64%** | 10,496B | 98.8% |
| PolygonBody | 452B | **36** | 28 | **+29%** | 4,608B | 100% |
| CapsuleBody | 228B | **70** | 45 | **+56%** | 8,960B | 98.0% |
| SegmentBody | 196B | **82** | 50 | **+64%** | 10,496B | 98.8% |
| ChainSegBody | 260B | **62** | 42 | **+48%** | 7,936B | 98.8% |
| Circle2Body | 228B | **70** | 33 | **+112%** | 17,920B | 98.0% |
| CirclePolyBody | 484B | **33** | 22 | **+50%** | 8,448B | 99.4% |
| Polygon2Body | 740B | **22** | — | — | 5,632B | 100% |

**偶数 Cap 约束说明**: CircleBody/SegmentBody (83→82), CapsuleBody (71→70), Circle2Body (71→70) 因偶数约束各减 1。偶数 Cap 保证 32B 组件列 (Cap×32) 自然 64B 对齐, 消除全部 inter-column padding。已为偶数的 Archetype (Polygon 36, ChainSeg 62, CirclePoly 33→33, Polygon2 22) 不受影响。注: ChainSegBody Cap=62 已为偶数; CirclePolyBody Cap=33 虽为奇数, 但精确验证通过 (总 16288B < 16384B, 大 PolygonGeo 列吸收了 padding)。

### 10K Bodies Chunk 数量对比

```
旧方案 (Shape InChunk):
  CircleBody: 6K / 50 = 120 Chunks
  PolygonBody: 3K / 28 = 108 Chunks
  CapsuleBody: 1K / 45 = 23 Chunks
  总计: 251 Chunks

新方案 (Companion, 64B 对齐精确 Cap):
  CircleBody: 6K / 82 = 74 Body Chunks + 74 Companion Chunks = 148
  PolygonBody: 3K / 36 = 84 Body Chunks + 84 Companion = 168
  CapsuleBody: 1K / 70 = 15 Body Chunks + 15 Companion = 30
  Body Chunks 总计: 173 (−31%)
  Companion Chunks 总计: 173
  全部 Chunks: 346 (Companion 大小远小于 16KB, 总内存持平)
```

---

## Body 侧冷数据 (SideStore, 非 ECS)

频繁随机访问但不参与 Chunk SIMD 迭代的 Body 数据。包含 M06 (Island/Sleep) 贡献的全部链表字段。

> **架构变更**: BodyColdData 的全部 SoA 字段由 ECS 扩展模块 `SideStoreBlock` (**IndexMapped 模式**) 统一管理。  
> 无 FreeList, 无自有 Revision。槽位直接用 `EntityIndex` 索引。容量跟随 `MaxEntityCount`。  
> CreateBody 时直接按 EntityIndex 写入; DestroyBody 时由外部清理。  
> 详见: [SideStoreBlock](../../../../.cursor/plans/custom-archetype-ecs-details/20-SideStoreBlock.md) 变体 B

```csharp
/// <summary>
/// Body 冷数据。全部 SoA 字段由 SideStoreBlock (IndexMapped 模式) 管理。
/// per-body 一条记录, 索引 = EntityIndex。
/// 字段通过 Block.GetArray&lt;T&gt;(fieldIndex) 访问。
/// 
/// 包含 island 链表指针、per-body 边链表头、休眠参数等。
/// 这些字段由 island 管理系统 (M06) 通过链表随机遍历访问,
/// 不适合放入 ECS Chunk (会降低 Chunk 容量且浪费 SIMD 带宽)。
/// </summary>
BodyColdData (Infrastructure, SoA in PhysicsWorld, ~72B per body)
    // --- Island body 双向链表 (M06) ---
    ├── IslandId         (int)   — 所属 island (NullIndex = static body)
    ├── IslandPrev       (int)   — island body 链表前驱
    ├── IslandNext       (int)   — island body 链表后继
    
    // --- per-body 边链表头 (DFS split 遍历, M06) ---
    ├── HeadContactKey   (int)   — (contactId << 1 | edgeIndex), NullIndex = 无
    ├── HeadJointKey     (int)   — jointKey = jointId*2+edgeSide, NullIndex = 无
    ├── ContactCount     (int)   — 该 body 参与的 contact 数
    ├── JointCount       (int)   — 该 body 参与的 joint 数
    
    // --- 质心 (M05 Joint Prepare + M07 CCD 需要) ---
    ├── LocalCenterX     (long)  — 质心相对于 body 原点的本地偏移 X (Q31.32)
    ├── LocalCenterY     (long)  — 质心相对于 body 原点的本地偏移 Y (Q31.32)
    //   单 Shape body: LocalCenter = Shape Centroid (ShapeCold.CentroidX/Y)
    //   多 Shape body: LocalCenter = 合并质心 (MassComputation 在 Shape 增删时重算)
    //   Joint Prepare: AnchorA = Rot(Q, LocalAnchorA - LocalCenter)
    //   世界质心: Center = Position + Rot(Rotation, LocalCenter)
    
    // --- 休眠参数 (M06, 从 PhysBodyState 移入) ---
    ├── SleepTime        (long)  — 累积低速时间 (Q31.32, 休眠判定计时器)
    ├── SleepThreshold   (long)  — per-body 休眠阈值 (Q31.32, 可覆盖全局)
    
    // --- 标志 + Body 类型 ---
    ├── Flags            (byte)  — BodyColdFlags (见下方枚举)
    ├── BodyType         (byte)  — Dynamic(0)/Kinematic(1)/Static(2), 冗余存储 (消除 island 遍历中的 ECS Chunk 随机访问)
    ├── _pad             (2B)    — 对齐填充
    └── UserData         (ulong) — 用户自定义数据
```

**M06 审阅扩展**: `IslandPrev/Next`, `HeadContactKey`, `ContactCount`, `SleepTime`, `SleepThreshold`, `Flags` 均为 M06 贡献, 从 PhysBodyState 和早期简化的 ColdData 定义中调整而来。

**M05 审阅扩展**: `LocalCenterX/Y` 为 M05 (Joint) + M07 (CCD) 贡献。Joint Prepare 需要读取 body 的局部质心以计算世界空间锚点 (`AnchorA = Rot(Q, LocalAnchorA - LocalCenter)`)。单 Shape body 的 LocalCenter 等于 Shape 的 Centroid (来自 ShapeCold)；多 Shape body 的 LocalCenter 在 MassComputation 中合并计算。CCD Sweep 同样需要 LocalCenter 构建 Sweep 数据。

**冲突分析审阅扩展**: `BodyType` (1B) 冗余存储, 消除 SleepWakeLogic / IslandGraph / MergeContactsJob 等 island 链表遍历场景中的 ECS Chunk 随机访问 (避免 EntityStore→Chunk→SoA 2-3 次指针跳转)。`Flags` 增加 `EnableMoveEvents` (bit 2), 对齐 Box2D v3 `b2_enableBodyMoveEvents`, 控制 #14 BodyMoveCollectorJob 是否产出该 body 的位移事件 (默认 false, opt-in)。利用原有 3B padding 中的 2B, 总大小不变 (~72B)。

**BodyColdFlags 枚举定义**:

```csharp
/// <summary>
/// Body 冷数据标志位 (存储在 BodyColdData.Flags)。
/// 对齐 Box2D v3 per-body 标志。
/// </summary>
[Flags]
public enum BodyColdFlags : byte
{
    None             = 0,
    /// <summary>M06 DFS 分裂时的临时遍历标记 (帧内使用后清除)</summary>
    IsMarked         = 1 << 0,
    /// <summary>M06 per-body 休眠开关 (false = 该 body 永不休眠)</summary>
    EnableSleep      = 1 << 1,
    /// <summary>
    /// M04 Body 位移事件开关 (对齐 Box2D v3 b2_enableBodyMoveEvents)。
    /// 默认 false (opt-in)。设为 true 时, #14 BodyMoveCollectorJob 在该 body
    /// 位置变化时产出 BodyMoveEvent。大部分 body 不需要 move 事件,
    /// 默认关闭避免 10K body 每帧产出 10K 无用事件。
    /// </summary>
    EnableMoveEvents = 1 << 2,
    /// <summary>
    /// Body 已禁用 (权威来源)。对应 BodyShapeRuntimeAPI.md §6 Enable/Disable。
    /// PhysBodyState.Flags.IsDisabled 为冗余副本 (Chunk SIMD 快速跳过)。
    /// </summary>
    IsDisabled       = 1 << 3,
    // bit 4-7: 保留
}
```

**大小计算**: int×7 (28B) + long×4 (32B) + byte×2 (2B) + pad (2B) + ulong (8B) = **72B per body**。10K bodies = 720KB。

**已移除**: `HeadShapeIndex` 和 `ShapeCount` — Shape 数量和类型由 Archetype + CompanionSlotCount 隐含。`SolverSetIndex` — island 级 SetIndex 已通过 `IslandStore.Get(islandId).SetIndex` 访问, 不需要 per-body 冗余存储。

---

## Body ↔ BodyHandle 关系

```
BodyHandle (8B, 公共 API 句柄):
    ├── 前 4B: EcsEntity.Packed [Index:24 | Version:8]
    ├── 第 5B: WorldIndex (8-bit)
    └── 后 3B: 保留

从 BodyHandle 到 Body 数据:
    bodyHandle.Entity.Index → EntityStore.GetInfo(index) → ChunkIndex + RowInChunk
    → Body Chunk:
        chunk.GetComponentArray<PhysTransform>()[row] (InChunk 热数据)
        chunk.GetComponentArray<CircleGeo_0>()[row] (InChunk 几何)
    → Companion Chunk:
        chunk.GetCompanionSlot(slotN) → ShapeBP/ShapeMat/ShapeCold (同 Row)
    → BodyColdData[bodyHandle.Entity.Index] (SideStore 冷数据)
```

---

## Body Chunk Zone 分区布局 (Cache-Aware)

### 布局原则

- **全部 InChunk 组件 32B 倍数对齐**: 消除 SoA 数组中 cache line split
- **SoA 数组 64B 对齐**: Chunk 分配器保证每个 SoA 数组的起始地址在 64B 边界
- **ChunkHeader 48B + UserData 16B = 64B**: CompanionSlots[4] 在 Header 中; UserData 区可存放 per-Chunk 自定义数据
- **Body Chunk 无 Shape 非几何列**: ShapeBP/ShapeMat/ShapeCold 在 Companion, TGS Solver 无需跳过

### BroadPhase Pre-A 缓存工作集 (CircleBody, Companion 架构)

```
Pre-A 访问量 (Cap=82):
  Body Chunk: PhysTransform (32B × 82) = 2,624B
  Companion: ShapeBP.LocalAABB (16B × 82) = 1,312B
  Companion: ShapeCold.FatAABB (16B × 82) = 1,312B

  Hot 读取量: 82 × 64B = 5,248B ≈ 5.1 KB
  ECS 式 SoA 访问: chunk.GetShapeBP(slot).LocalMinX(row)
  CompanionSlots 解析: per-Chunk 一次 (8B), 可忽略
  L1D 64KB → ~12 个 Chunk 的 Hot 数据可同时驻留 L1
  两个数据源均 SoA 线性, 零 cache line split
```

### TGS Solver 缓存工作集

```
Solver 访问量 (CircleBody, Cap=82):
  Body Chunk: PhysTransform + PhysMotion + PhysMassProps + PhysForceAccum
  82 × 128B = 10,496B ≈ 10.2 KB
  完全不读 Companion Chunk
  更多 entity per Chunk (82 vs 旧 50) → SIMD 向量化利用率提升 +64%
```

---

## Archetype 迁移 (AddShape / RemoveShape)

Shape 的添加和移除涉及 Archetype 变更 (InChunk 组件集改变 + Companion Slot 数变化):

```
AddShape(CircleBody entity, PolygonDef):
  CircleBody → CirclePolyBody
  Body Chunk 迁移: 复制 Body 5 + CircleGeo_0, 新增 PolygonGeo_1
  Companion 迁移: 复制 Slot 0 Companion 数据, 新增 Slot 1 Companion 数据
  新 Chunk 的 Companion Slots 已在 AllocNewChunk 时协同分配

RemoveShape(CirclePolyBody entity, Slot 0):
  CirclePolyBody → PolygonBody
  Slot 1 数据逻辑上成为 Slot 0 (Body Chunk *Geo 重编号 + Companion Slot 重映射)
  Body Chunk + Companion 同步迁移
```

**频率**: AddShape/RemoveShape 是低频操作, 通过 `EcsCommandBuffer` 延迟到帧结尾批量执行。Archetype 迁移成本: O(1) Chunk 分配 + O(ComponentCount) InChunk 数据复制 + O(CompanionSlotCount) Companion 数据复制。

---

## 多 Shape Body 的 BroadPhase 处理

多 Shape Body 的每个 Slot 独立参与 BroadPhase Pre-A:

```
CirclePolyBody Entity:
  Slot 0 (Circle): Body Chunk CircleGeo_0 + Companion[0] ShapeBP/ShapeCold
  Slot 1 (Polygon): Body Chunk PolygonGeo_1 + Companion[1] ShapeBP/ShapeCold

BroadPhase Pre-A 遍历策略 (per-Slot Query):
  Query Slot 0: 匹配所有有 Companion Slot 0 的 Archetype (100% Body)
    → Body Chunk 读 PhysTransform (即时 Q16 量化)
    → Companion[0]: chunk.GetShapeBP(0).LocalAABB(row) + chunk.GetShapeCold(0).FatAABB(row)
    → 计算 WorldAABB, FatAABB containment, 生成 per-Cell 请求
  Query Slot 1: 匹配所有有 Companion Slot 1 的 Archetype (~20%)
    → 同 Slot 0 流程, 使用 Companion[1]
  
  每个 Slot 的 Shape 独立拥有 CellTrackerStore entry (独立 BVH proxy 集合)。
  同 Body 的多个 Shape 在 Phase B pairCallback 中通过 自碰撞排除 跳过。
```

---

## 各组件详细定义

### Body 组件 (5 × 32B = 160B, InChunk, 全部 cache line 半宽对齐)

```csharp
/// <summary>
/// 位置 + 旋转 (Q31.32 定点数)。BroadPhase 热路径。
/// 32B = PosX(8B) + PosY(8B) + RotC(8B) + RotS(8B)
/// </summary>
public struct PhysTransform : IEcsComponent  // 32B, InChunk
{
    public long PosX, PosY;   // 世界位置 (Q31.32)
    public long RotC, RotS;   // 旋转 cos/sin (Q31.32)
}

/// <summary>
/// 速度 + 重力缩放。积分阶段一起读 (vel += gravity * gravScale * dt)。
/// 32B = LinVelX(8B) + LinVelY(8B) + AngVel(8B) + GravityScale(8B)
/// </summary>
public struct PhysMotion : IEcsComponent  // 32B, InChunk
{
    public long LinVelX, LinVelY;  // 线速度 (Q31.32)
    public long AngVel;            // 角速度 (Q31.32)
    public long GravityScale;      // 重力缩放 (Q31.32)
}

/// <summary>
/// 逆质量 + 阻尼。Solver 和积分共读的 Body 常数参数。
/// 32B = InvMass(8B) + InvInertia(8B) + LinDamping(8B) + AngDamping(8B)
/// </summary>
public struct PhysMassProps : IEcsComponent  // 32B, InChunk
{
    public long InvMass;       // 逆质量 (Q31.32, Static=0)
    public long InvInertia;    // 逆惯性 (Q31.32, Static=0)
    public long LinDamping;    // 线性阻尼 (Q31.32)
    public long AngDamping;    // 角阻尼 (Q31.32)
}

/// <summary>
/// 累积力 + 力矩。原 24B + 8B 对齐填充。
/// 32B = ForceX(8B) + ForceY(8B) + Torque(8B) + Pad(8B)
/// </summary>
public struct PhysForceAccum : IEcsComponent  // 32B, InChunk
{
    public long ForceX, ForceY;  // 累积力 (Q31.32)
    public long Torque;          // 累积力矩 (Q31.32)
    public long Pad;             // 32B 对齐填充
}

/// <summary>
/// AABB 半范围 + Body 配置。低频读, 合并减少 SoA 列数。
/// 32B = HalfW(8B) + HalfH(8B) + BodyType(1B) + Flags(1B) + MotionLocks(1B) + Pad(13B)
/// 
/// M06 审阅变更:
/// - SleepTimer 移到 BodyColdData.SleepTime (island 链表随机遍历场景, ColdData 缓存更友好)
/// - Flags 简化: 仅保留创建时设定的不变标志 (SIMD Chunk 迭代用)
/// - IsSleeping 改为 Payload 区 SleepMask (紧跟 AliveMask, word 索引) 单一来源
/// - EnableSleep/IsMarked 移到 BodyColdData.Flags (随机访问模式)
/// 
/// VelocityIntegration 审阅变更:
/// - Flags 增加 AllowFastRotation: 跳过角速度钳制,
///   用于以 body 原点为中心的圆形 (如车轮), 旋转不改变碰撞包络。
///   对应 Box2D v3 body.h 中 b2_allowFastRotation = 0x00000080。
/// - 每帧可变标志 (IsSpeedCapped/IsFast) 不放在 InChunk,
///   存储在 BodySimSoA (瞬态 SoA), 避免 TGS 子步内写回 Chunk
///   造成 cache line 脏化和 false sharing。
///
/// RuntimeAPI 审阅变更 (对标 Box2D v3):
/// - FixedRotation (bit 1) 移除 → 替换为独立 MotionLocks 字段 (MotionLockFlags),
///   对标 Box2D v3 b2MotionLocks (支持 LockLinearX/Y/AngularZ, 更通用)
/// - Flags 新增 IsDisabled (bit 2): Enable/Disable 冗余存储 (避免 Chunk SIMD 扫描访问 ColdData)
/// - 新增 MotionLocks (byte): 从 Pad1 回收 1B
/// </summary>
public struct PhysBodyState : IEcsComponent  // 32B, InChunk
{
    public long HalfW, HalfH;    // AABB 半范围 (Q31.32)
    public byte BodyType;         // Dynamic(0)/Kinematic(1)/Static(2)
    public byte Flags;            // PhysBodyFlags (见下方枚举)
    public byte MotionLocks;      // MotionLockFlags (LockLinearX/Y, LockAngularZ), 替代旧 FixedRotation
    public byte Pad0;             // 对齐填充
    public int Pad1;              // 对齐填充
    public long Pad2;             // 对齐填充 (回收自 SleepTimer, 留作未来扩展)
}

/// <summary>
/// Body 标志位 (SIMD Chunk 迭代可见)。
/// 存储在 PhysBodyState.Flags (InChunk), Gather 时拷贝到 BodySimSoA.Flags。
/// 
/// 每帧可变标志 (IsSpeedCapped, IsFast) 不在此枚举中,
/// 它们存储在 BodySimSoA (瞬态扁平 SoA) 以避免 TGS 内写回 Chunk。
///
/// 变更记录: FixedRotation 已移除, 由 PhysBodyState.MotionLocks (MotionLockFlags) 替代。
/// </summary>
[Flags]
public enum PhysBodyFlags : byte
{
    None              = 0,
    /// <summary>CCD bullet body, 启用连续碰撞检测</summary>
    IsBullet          = 1 << 0,
    /// <summary>
    /// 跳过角速度钳制 (MaxAngularVelocity 限制不生效)。
    /// 仅用于以 body 原点为中心的圆形形状 (如车轮):
    /// 圆形旋转不改变碰撞包络, 隧穿风险为零, 允许高速旋转。
    /// 对应 Box2D v3 b2_allowFastRotation。
    /// </summary>
    AllowFastRotation = 1 << 1,
    /// <summary>
    /// Body 已禁用 (不参与碰撞/求解/事件, 但数据保留可重新启用)。
    /// 冗余存储 (BodyColdFlags.IsDisabled 为权威来源), 避免 Chunk SIMD 扫描
    /// 访问 ColdData。Gather/BroadPhase 等 per-Chunk Job 使用此标志跳过 disabled body。
    /// 详见 BodyShapeRuntimeAPI.md §6 Enable/Disable。
    /// </summary>
    IsDisabled        = 1 << 2,
    // bit 3-7: 保留
}

/// <summary>
/// 运动锁定标志。对标 Box2D v3 b2MotionLocks (替代旧 FixedRotation 单标志)。
/// 存储在 PhysBodyState.MotionLocks。
/// 锁定后对应速度分量在 Setter 和 Solver (IntegrateVelocities) 中均被归零。
/// 详见 BodyShapeRuntimeAPI.md §3.2 SetBodyMotionLocks。
/// </summary>
[Flags]
public enum MotionLockFlags : byte
{
    None         = 0,
    /// <summary>锁定 X 轴线速度</summary>
    LockLinearX  = 1 << 0,
    /// <summary>锁定 Y 轴线速度</summary>
    LockLinearY  = 1 << 1,
    /// <summary>锁定角速度 (等效于旧 FixedRotation)</summary>
    LockAngularZ = 1 << 2,
}
```

### Shape 组件 (Geometry InChunk + 非几何 Companion)

Shape 组件详细定义见 [ShapeStore.md](ShapeStore.md)。
