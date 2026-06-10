# NarrowPhaseJob (窄相碰撞 Job)

> 所属模块: [M02 PolygonCollision](../Module_02_PolygonCollision.md)  
> 目标文件: `Systems/NarrowPhaseSystem.cs`  
> 新设计 (基于 TransientNarrowPhaseBuffers per-Cell 并行 + DD/DS 分段处理 + **SIMD 4-wide 批处理**)  
> 输入缓冲: [TransientNarrowPhaseBuffer.md](TransientNarrowPhaseBuffer.md) (分离 DD/DS Buffer)  
> SIMD 辅助: [SimdGatherHelpers.md](SimdGatherHelpers.md) (Gather 函数集)  
> 批量碰撞: [ManifoldBatch.md](ManifoldBatch.md) (Circle-Circle 4-wide 碰撞)

## 职责

从 per-Cell CellNarrowBuffer 中执行精确碰撞检测, 创建/更新/删除 ContactStore 中的 Contact。

**采用单 Job 分段 + SIMD 4-wide 批处理**: 同一 `NarrowPhasePerCellJob` 内先处理 DD (Dynamic-Dynamic) 段, 再处理 DS (Dynamic-Static) 段, 共享去重 Shape 池。DD/DS 段各自以 4 对为步长批处理: SIMD 4-wide 碰撞过滤 → SIMD 4-wide Sensor 分类 → 分型路由 (Circle-Circle 走 SIMD 专用路径, 其余标量分发) → SIMD 4-wide 材质混合。

## 所属关系

- **输入**: TransientNarrowPhaseBuffers (BroadPhase Phase B 输出, per-Cell 去重 Shape 数据 + DD/DS 分离候选对索引)
- **读取**: CellNarrowBuffer 内的 Geometry + Filter + Material + Transform + BodyIndices (全 L1 驻留, 无需直接访问 ShapeStore)
- **调用**: CollisionFilterFunc (M01 完整过滤, SIMD 4-wide 批量版), CollideDispatch (碰撞分发, 标量逐对), [ManifoldBatch](ManifoldBatch.md) (Circle-Circle 4-wide), FrictionRestitutionMix (M01 材质混合, SIMD 4-wide 批量版), [SimdGatherHelpers](SimdGatherHelpers.md) (Gather 辅助函数)
- **输出**: ContactStore (创建/更新 ContactSim + Manifold)

---

## 并行策略

```
TransientNarrowPhaseBuffers (CellCount 个 CellNarrowBuffer)
    ↓ IJobParallelFor range [0, CellCount)
NarrowPhasePerCellJob[0]  — 处理 Cell 0 的候选对 (从 Cell 0 Buffer 读)
NarrowPhasePerCellJob[1]  — 处理 Cell 1 的候选对 (从 Cell 1 Buffer 读)
...
NarrowPhasePerCellJob[N]  — 处理 Cell N 的候选对 (从 Cell N Buffer 读)
    ↓
ContactStore (每 Cell 独立写, 通过 OrigPackedShapeIds 作为 Contact Key)
```

### 与旧方案对比

| 指标 | 旧方案 (per-partition IJob) | 新方案 (per-Cell IJobParallelFor) |
|------|---------------------------|----------------------------------|
| 并行粒度 | 4-8 个分区 (by body-pair hash) | ~50+ 活跃 Cell (by spatial hash) |
| 数据源 | 全局 ShapeStore (~730KB, L2) | per-Cell Buffer (~6KB, **L1**) |
| 调度方式 | N 个独立 IJob | 单个 IJobParallelFor |
| Shape 数据读取 | 每对候选随机访问 Store | **per-Cell 去重, L1 连续读** |
| 最大并行度 | 受限于分区数 (4-8) | **受限于活跃 Cell 数 (50+)** |

---

## DD/DS 分段处理设计说明

### 设计思路

BroadPhase Phase B 使用 per-Cell 双树查询时, DD 对 (来自 DynamicTree 查询) 和 DS 对 (来自 StaticTree 查询) 在写入 CellNarrowBuffer 时就已物理分离 (详见 [TransientNarrowPhaseBuffer.md](TransientNarrowPhaseBuffer.md))。若 CellNarrowBuffer 溢出, BroadPhaseSystem 会在同帧完成 Resize + Retry; NarrowPhase 只读取 Retry 完成后的完整 buffer, 并在同一 Job 内以两个纯段循环分别处理。

### 为什么选择单 Job 分段, 而非双 Job

| 方面 | 双 Job (每 Cell 2 个 Job: DDJob + DSJob) | 单 Job 分段 (采用方案) |
|------|----------------------------------------|----------------------|
| Job 调度开销 | ×2 (CellCount 翻倍, ~100 个 Job) | **×1 (CellCount 个 Job)** |
| ContactStore 写入 | 同 Cell 两 Job 可能并发写同一区域 → 需额外同步 | **单 Job 独占 Cell → 零竞争** |
| per-Cell Buffer 访问 | 两 Job 共享同一 Buffer → 需 ReadOnly 标注 | **单 Job 独占 → 无标注负担** |
| 代码复杂度 | 两套 Job 结构 + 两次调度 | **一个 Job, 两段 for 循环** |
| 分支预测 | DD Job 100%, DS Job 100% | **DD 段 100%, DS 段 100% (段内零分支)** |
| DS 特化空间 | DS Job 可独立路径 | **DS 段 for 循环内可调用 DS 特化函数** |

核心优势: 调度成本减半 + ContactStore 零竞争, 同时保留 DD/DS 类型特化能力。

### 分段处理流程 (SIMD 4-wide 批处理)

```
NarrowPhasePerCellJob.Execute(cellIndex):
    buf = CellBuffers[cellIndex]
    if buf.TotalPairCount == 0 → return

    // ─── DD 段: Dynamic-Dynamic (4-wide 批处理) ───
    ProcessSegmentBatch4(buf, buf.DDPairA, buf.DDPairB, buf.DDPairCount, PairType.DD)
        ↳ 每次加载 4 对, SIMD 过滤 → SIMD Sensor 分类 → 分型路由:
            CC (Circle-Circle) → CollideCirclesBatch4 (FPW4/FVec2W4 SIMD)
            其他 → ProcessPairScalar (标量 CollideFromBuffer)
            Sensor → ProcessSensorBatch4 (复用碰撞, 轻量输出)

    // ─── DS 段: Dynamic-Static (4-wide 批处理) ───
    ProcessSegmentBatch4(buf, buf.DSPairA, buf.DSPairB, buf.DSPairCount, PairType.DS)
        ↳ 同 DD 段逻辑, Static 侧几何帧间不变, 可缓存上帧分离轴方向
        ↳ Contact 标记为 DS, Solver 约束退化为单体

    输出 → CellContactOutput[cellIndex] + CellSensorOutput[cellIndex]
```

### DS 段特化优化 (可选, 后续实现)

DS 对中 Static 侧的几何和 Transform 帧间不变, 可以利用这一特性:

- **分离轴缓存**: 上帧的 GJK 分离方向作为本帧初始猜测, 平均减少 2-3 次 GJK 迭代
- **支撑点缓存**: Static 侧 support point 帧间不变, 仅重算 Dynamic 侧
- **Contact Warming 稳定**: Static 侧 anchor 位置固定, normal 方向漂移小

这些优化在 DD 对中不适用 (两侧都可能移动), 分段处理使得 DS 优化不影响 DD 路径。

---

## PairType 定义

```csharp
/// <summary>
/// 候选对类型标识, 用于 NarrowPhase 分段处理和 Contact 标记。
/// </summary>
public static class PairType
{
    /// <summary>Dynamic-Dynamic 对 (两侧均为 Dynamic/Kinematic Body)</summary>
    public const byte DD = 0;

    /// <summary>Dynamic-Static 对 (一侧 Dynamic/Kinematic, 一侧 Static Body)</summary>
    public const byte DS = 1;
}
```

---

## SIMD 4-wide 批处理架构

### 设计总览

NarrowPhasePerCellJob 的 DD/DS 段各自以 **4 对为步长** 批处理。每批经历 5 个阶段:

```
┌─────────────────────────────────────────────────────────────────────┐
│ 1. SIMD Gather: 加载 4 对 buffer-local 索引 (ushort → int4)        │
│ 2. SIMD Filter: ShouldCollideFullBatch4 (GroupIndex+CatMask+NoColl) │
│ 3. SIMD Classify: ClassifySensor4 + ShapeType 加载 + 分型路由       │
│ 4. Collision: CC 对 → CollideCirclesBatch4 (FPW4 SIMD)              │
│               其他 → ProcessPairScalar (标量 CollideFromBuffer)      │
│               Sensor → ProcessSensorBatch4 (复用碰撞, 轻量输出)     │
│ 5. SIMD Material: MaterialMixBatch4 (FPW4.Max + FPW4.Mul + Sqrt)   │
└─────────────────────────────────────────────────────────────────────┘
```

尾部不足 4 对时, 通过 `alive` mask 屏蔽无效 lane, 保证 SIMD 运算不会读越界数据。

### 各阶段 SIMD 依赖

| 阶段 | SIMD 类型 | 依赖 | 输出 |
|------|----------|------|------|
| Gather | int4 (标量 load → pack) | CellNarrowBuffer SoA 指针 | int4 idxA, idxB |
| Filter | uint4 / int4 / bool4 | FilterCategory/Mask/Group, NoCollideBodyIds | bool4 passFilter |
| Classify | int4 → bool4 | ShapeFlags, ShapeTypes | bool4 isSensor, int4 typeA/typeB |
| CC Collision | FPW4 / FVec2W4 / FRotW4 | GeometryBlobs, Transform SoA | Manifold (per touching lane) |
| Material | FPW4 | MaterialFriction/Restitution | FPW4 mixedFriction/mixedRestitution |

---

## Job 结构

```csharp
/// <summary>
/// 窄相碰撞 Job。per-Cell 并行执行, 处理该 Cell 的所有候选对。
/// 所有 Shape 数据从 CellNarrowBuffer 读取 (L1 驻留, 无需访问全局 Store)。
/// DD/DS 段各自以 4 对为步长批处理: SIMD 过滤 → 分类 → 分型碰撞 → 材质混合。
/// </summary>
[BurstCompile]
public struct NarrowPhasePerCellJob : IJobParallelFor
{
    // ---- 输入: per-Cell NarrowPhase 缓冲区 ----

    /// <summary>所有 Cell 的 NarrowPhaseBuffer 数组</summary>
    [ReadOnly] [NativeDisableUnsafePtrRestriction]
    public CellNarrowBuffer* CellBuffers;

    /// <summary>Cell 总数 (= Job 的 Execute 范围)</summary>
    public int CellCount;

    /// <summary>Geometry Blob 最大尺寸 (用于偏移计算, 全 Archetype 统一)</summary>
    public int MaxGeoSize;

    // ---- 输入: 关节连接信息 (完整过滤需要) ----

    /// <summary>关节数据 (ShouldCollideConnected 查询)</summary>
    [ReadOnly] [NativeDisableUnsafePtrRestriction]
    public JointStore* JointStore;

    /// <summary>物理世界 (回调 + 设置)</summary>
    [ReadOnly] [NativeDisableUnsafePtrRestriction]
    public PhysicsWorld* World;

    // ---- 读写: Contact 输出 ----

    /// <summary>
    /// Contact 存储 (只读 TryGetCache)。per-Cell Job 通过 OrigPackedShapeIds
    /// 构造全局唯一 Contact Key, 碰撞结果写入 CellContactOutput,
    /// 后续 MergeContactsJob 单线程合并到 ContactStore。
    /// </summary>
    [ReadOnly] [NativeDisableUnsafePtrRestriction]
    public ContactStore* ContactStore;

    /// <summary>
    /// per-Cell 临时 Contact 输出列表 (非 Sensor 碰撞)。
    /// 帧结束由 MergeContactsJob 合并到全局 ContactStore。
    /// </summary>
    [NativeDisableUnsafePtrRestriction]
    public CellContactOutput* CellContactOutputs;

    /// <summary>
    /// per-Cell 临时 Sensor 输出列表 (Sensor 重叠检测)。
    /// 帧结束由 MergeSensorJob 合并到 SensorStore (M08)。
    /// </summary>
    [NativeDisableUnsafePtrRestriction]
    public CellSensorOutput* CellSensorOutputs;

    /// <summary>Sensor 标志位常量 (ShapeFlags 中的 bit 位置)</summary>
    public const byte SENSOR_FLAG = 0x01;

    /// <summary>
    /// 执行单个 Cell 的窄相碰撞检测。
    /// DD/DS 段各自调用 ProcessSegmentBatch4 以 4 对步长批处理。
    /// </summary>
    public void Execute(int cellIndex)
    {
        ref var buf = ref CellBuffers[cellIndex];
        if (buf.TotalPairCount == 0) return;

        ref var contactOutput = ref CellContactOutputs[cellIndex];
        ref var sensorOutput  = ref CellSensorOutputs[cellIndex];
        contactOutput.Count = 0;
        sensorOutput.Count  = 0;

        // DD 段: Dynamic-Dynamic (4-wide 批处理)
        ProcessSegmentBatch4(ref buf, ref contactOutput, ref sensorOutput,
                             buf.DDPairA, buf.DDPairB, buf.DDPairCount, PairType.DD);

        // DS 段: Dynamic-Static (4-wide 批处理)
        ProcessSegmentBatch4(ref buf, ref contactOutput, ref sensorOutput,
                             buf.DSPairA, buf.DSPairB, buf.DSPairCount, PairType.DS);
    }

    /// <summary>
    /// 分段 4-wide 批处理入口。每次加载 4 个候选对, 执行 SIMD 过滤 → 分类 →
    /// 分型碰撞 → 输出。尾部不足 4 对时用 alive mask 屏蔽无效 lane。
    /// </summary>
    void ProcessSegmentBatch4(
        ref CellNarrowBuffer buf,
        ref CellContactOutput contactOutput,
        ref CellSensorOutput sensorOutput,
        ushort* pairA, ushort* pairB, int pairCount,
        byte pairType)
    {
        for (int p = 0; p < pairCount; p += 4)
        {
            int batchSize = math.min(4, pairCount - p);
            bool4 alive = new bool4(batchSize >= 1, batchSize >= 2,
                                    batchSize >= 3, batchSize >= 4);

            // ─── Phase 1: SIMD Gather 4 对索引 ───
            int4 idxA = SimdGatherHelpers.GatherUshort4AsInt(pairA + p, batchSize);
            int4 idxB = SimdGatherHelpers.GatherUshort4AsInt(pairB + p, batchSize);

            // ─── Phase 2: SIMD 4-wide 碰撞过滤 ───
            bool4 passFilter = ShouldCollideFullBatch4(ref buf, idxA, idxB, alive);
            if (!math.any(passFilter)) continue;

            // ─── Phase 3: SIMD 4-wide Sensor 分类 + ShapeType 加载 ───
            bool4 isSensor = ClassifySensor4(ref buf, idxA, idxB, passFilter);
            int4 typeA = SimdGatherHelpers.GatherByte4AsInt(buf.ShapeTypes, idxA);
            int4 typeB = SimdGatherHelpers.GatherByte4AsInt(buf.ShapeTypes, idxB);

            bool4 normalPairs = passFilter & !isSensor;
            bool4 sensorPairs = passFilter & isSensor;

            // ─── Phase 4a: CC (Circle-Circle) → SIMD 专用路径 ───
            bool4 isCC = (typeA == (int)ShapeType.Circle) & (typeB == (int)ShapeType.Circle);
            bool4 ccNormal = isCC & normalPairs;
            bool4 otherNormal = !isCC & normalPairs;

            if (math.any(ccNormal))
                ManifoldBatch.CollideCirclesBatch4(
                    ref buf, idxA, idxB, ccNormal, pairType, MaxGeoSize,
                    ContactStore, ref contactOutput);

            // ─── Phase 4b: Sensor 对 → 碰撞判定 + 轻量输出 ───
            if (math.any(sensorPairs))
                ProcessSensorBatch4(ref buf, idxA, idxB, typeA, typeB,
                                    sensorPairs, pairType, ref sensorOutput);

            // ─── Phase 4c: 其他碰撞对 → 标量逐对处理 ───
            for (int i = 0; i < batchSize; i++)
            {
                if (!otherNormal[i]) continue;
                ProcessPairScalar(ref buf, ref contactOutput,
                    idxA[i], idxB[i], (byte)typeA[i], (byte)typeB[i], pairType);
            }
        }
    }

    /// <summary>
    /// 标量处理单个非 CC 碰撞对 (Polygon-*, Capsule-*, ChainSegment-* 等)。
    /// 通过 CollideDispatch.CollideFromBuffer 分发到 12 种 ManifoldFunc 碰撞函数。
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    void ProcessPairScalar(ref CellNarrowBuffer buf,
                           ref CellContactOutput contactOutput,
                           int a, int b, byte typeA, byte typeB, byte pairType)
    {
        int origA = buf.OrigPackedShapeIds[a];
        int origB = buf.OrigPackedShapeIds[b];

        // DistanceCache: 从 ContactStore 查找已有 Contact 的 GJK warm-start
        DistanceCache cache = ContactStore->TryGetCache(origA, origB);

        // CollideDispatch.CollideFromBuffer: buffer-native 碰撞分发
        var manifold = CollideDispatch.CollideFromBuffer(
            typeA, typeB,
            buf.GeometryBlobs + a * MaxGeoSize,
            buf.TransformPosX[a], buf.TransformPosY[a],
            buf.TransformRotC[a], buf.TransformRotS[a],
            buf.GeometryBlobs + b * MaxGeoSize,
            buf.TransformPosX[b], buf.TransformPosY[b],
            buf.TransformRotC[b], buf.TransformRotS[b],
            ref cache);

        if (manifold.PointCount > 0)
        {
            contactOutput.Add(new ContactCandidate
            {
                PackedShapeIdA = origA,
                PackedShapeIdB = origB,
                BodyIndexA  = buf.BodyIndices[a],
                BodyIndexB  = buf.BodyIndices[b],
                Manifold    = manifold,
                MixedFriction    = FrictionRestitutionMix.MixFriction(
                    buf.MaterialFriction[a], buf.MaterialFriction[b]),
                MixedRestitution = FrictionRestitutionMix.MixRestitution(
                    buf.MaterialRestitution[a], buf.MaterialRestitution[b]),
                PairType = pairType,
                FlagsA   = buf.ShapeFlags[a],
                FlagsB   = buf.ShapeFlags[b],
                Cache    = cache,
            });
        }
    }

    /// <summary>
    /// 标量处理 Sensor 对 (batch 内逐 lane 回退)。
    /// 复用 CollideFromBuffer 做重叠判定, 仅输出 SensorCandidate (无 Material)。
    /// </summary>
    void ProcessSensorBatch4(ref CellNarrowBuffer buf,
                             int4 idxA, int4 idxB, int4 typeA, int4 typeB,
                             bool4 mask, byte pairType,
                             ref CellSensorOutput sensorOutput)
    {
        for (int i = 0; i < 4; i++)
        {
            if (!mask[i]) continue;
            int a = idxA[i], b = idxB[i];
            DistanceCache sensorCache = default;
            var manifold = CollideDispatch.CollideFromBuffer(
                (byte)typeA[i], (byte)typeB[i],
                buf.GeometryBlobs + a * MaxGeoSize,
                buf.TransformPosX[a], buf.TransformPosY[a],
                buf.TransformRotC[a], buf.TransformRotS[a],
                buf.GeometryBlobs + b * MaxGeoSize,
                buf.TransformPosX[b], buf.TransformPosY[b],
                buf.TransformRotC[b], buf.TransformRotS[b],
                ref sensorCache);

            if (manifold.PointCount > 0)
            {
                sensorOutput.Add(new SensorCandidate
                {
                    PackedShapeIdA = buf.OrigPackedShapeIds[a],
                    PackedShapeIdB = buf.OrigPackedShapeIds[b],
                    BodyIndexA  = buf.BodyIndices[a],
                    BodyIndexB  = buf.BodyIndices[b],
                    PairType    = pairType,
                });
            }
        }
    }
}
```

---

## ShouldCollideFullBatch4 (SIMD 4-wide 碰撞过滤)

```csharp
/// <summary>
/// 4-wide 碰撞过滤。同时对 4 个候选对执行三级过滤:
///   1. GroupIndex: int4 相等比较 + math.select 无分支条件选择
///   2. Category/Mask: uint4 位运算双向检查
///   3. NoCollideBodyIds: per-lane int4 比较 (4 对 × 4 slot = 16 次比较)
///
/// 返回 bool4, true 表示该 lane 通过全部过滤。
/// 尾部不足 4 对时由 alive mask 屏蔽, 保证不会读越界。
///
/// Kinematic-Kinematic 不碰撞: 由 M01 Category/Mask 配置保证, 本函数不检查 BodyType。
/// </summary>
[MethodImpl(MethodImplOptions.AggressiveInlining)]
static bool4 ShouldCollideFullBatch4(
    ref CellNarrowBuffer buf, int4 idxA, int4 idxB, bool4 alive)
{
    // ─── 1. GroupIndex SIMD ───
    // Gather 4 对的 GroupIndex, 转为 int4 进行比较
    int4 groupA = SimdGatherHelpers.GatherShort4AsInt(buf.FilterGroup, idxA);
    int4 groupB = SimdGatherHelpers.GatherShort4AsInt(buf.FilterGroup, idxB);

    // sameNonZero: 两侧 GroupIndex 相同且非零 → GroupIndex 优先决定
    bool4 sameNonZero = (groupA != 0) & (groupA == groupB);
    // groupResult: 正组=碰撞(true), 负组=不碰撞(false)
    bool4 groupResult = (groupA > 0);

    // ─── 2. Category/Mask SIMD ───
    uint4 catA  = SimdGatherHelpers.GatherUint4(buf.FilterCategory, idxA);
    uint4 maskA = SimdGatherHelpers.GatherUint4(buf.FilterMask, idxA);
    uint4 catB  = SimdGatherHelpers.GatherUint4(buf.FilterCategory, idxB);
    uint4 maskB = SimdGatherHelpers.GatherUint4(buf.FilterMask, idxB);
    // 双向检查: catA&maskB 和 catB&maskA 均不为零
    bool4 catMaskPass = ((catA & maskB) != 0u) & ((catB & maskA) != 0u);

    // 合并: sameNonZero 时用 groupResult, 否则用 catMaskPass
    bool4 filterPass = math.select(catMaskPass, groupResult, sameNonZero);

    // ─── 3. NoCollideBodyIds SIMD (per-lane, 每 lane 内部 int4 4-wide 比较) ───
    int4 bodyA = SimdGatherHelpers.GatherInt4(buf.BodyIndices, idxA);
    int4 bodyB = SimdGatherHelpers.GatherInt4(buf.BodyIndices, idxB);

    // 每对需要检查: bodyA 的 NoCollide 列表是否包含 bodyB (+ 反向)
    // 4 对 × 2 方向 × int4 比较 = 8 次 int4 比较 (32 次整数比较)
    bool4 noCollidePass = true;
    for (int i = 0; i < 4; i++)
    {
        if (!alive[i]) continue;
        int4 ncA = buf.NoCollideBodyIds[idxA[i]];
        int4 ncB = buf.NoCollideBodyIds[idxB[i]];
        bool anyBlock = math.any((ncA == new int4(bodyB[i])) | (ncB == new int4(bodyA[i])));
        noCollidePass[i] = !anyBlock;
    }

    return filterPass & noCollidePass & alive;
}
```

**M05 契约**: `NoCollideBodyIds` 是 NarrowPhase 的唯一 Stage A 连接体禁碰撞查询来源。普通双 body joint 若以 `CollideConnected=false` 创建成功, M05 必须保证双方 int4 槽位对称包含对端; 若四槽容量不足, joint 创建失败而不是静默允许碰撞。Stage A 不提供 pair-table fallback。

---

## ClassifySensor4 (SIMD 4-wide Sensor 分类)

```csharp
/// <summary>
/// 4-wide Sensor 标志检查。从 SoA ShapeFlags gather 后 OR + AND 判定。
/// 任一侧 Shape 带 SENSOR_FLAG → 该对为 Sensor 对。
/// 仅对 passFilter=true 的 lane 有意义。
/// </summary>
[MethodImpl(MethodImplOptions.AggressiveInlining)]
static bool4 ClassifySensor4(
    ref CellNarrowBuffer buf, int4 idxA, int4 idxB, bool4 mask)
{
    int4 flagsA = SimdGatherHelpers.GatherByte4AsInt(buf.ShapeFlags, idxA);
    int4 flagsB = SimdGatherHelpers.GatherByte4AsInt(buf.ShapeFlags, idxB);
    return ((flagsA | flagsB) & new int4(SENSOR_FLAG)) != 0 & mask;
}
```

---

## MaterialMixBatch4 (SIMD 4-wide 材质混合)

```csharp
/// <summary>
/// 4-wide 材质混合。Box2D v3 的混合规则:
///   MixFriction    = sqrt(frictionA * frictionB)
///   MixRestitution = max(restitutionA, restitutionB)
///
/// Restitution: 全 SIMD (FPW4.Max, ~2 cycles/4对)。
/// Friction: 乘积用 FPW4.Mul (SIMD), sqrt 逐 lane 标量 FP.Sqrt (~25 cycles/lane)。
///   已有 FP4 乘积中间结果, 4 次独立 FP.Sqrt 可利用 ILP (指令级并行)。
///
/// 仅对 mask=true 的 lane 执行 Sqrt, 减少不必要计算。
/// </summary>
[MethodImpl(MethodImplOptions.AggressiveInlining)]
static void MaterialMixBatch4(
    ref CellNarrowBuffer buf, int4 idxA, int4 idxB, bool4 mask,
    out FPW4 mixedFriction, out FPW4 mixedRestitution)
{
    // Gather 4 对的材质数据
    FPW4 fA = SimdGatherHelpers.GatherFPW4(buf.MaterialFriction, idxA);
    FPW4 fB = SimdGatherHelpers.GatherFPW4(buf.MaterialFriction, idxB);
    FPW4 rA = SimdGatherHelpers.GatherFPW4(buf.MaterialRestitution, idxA);
    FPW4 rB = SimdGatherHelpers.GatherFPW4(buf.MaterialRestitution, idxB);

    // Restitution: 全 SIMD max
    mixedRestitution = FPW4.Max(rA, rB);

    // Friction: SIMD 乘积 + 逐 lane 标量 sqrt
    FPW4 fProduct = FPW4.Mul(fA, fB);
    mixedFriction = new FPW4(
        mask.x ? FP.Sqrt(FP.FromRaw(fProduct.L0)).RawValue : 0L,
        mask.y ? FP.Sqrt(FP.FromRaw(fProduct.L1)).RawValue : 0L,
        mask.z ? FP.Sqrt(FP.FromRaw(fProduct.L2)).RawValue : 0L,
        mask.w ? FP.Sqrt(FP.FromRaw(fProduct.L3)).RawValue : 0L);
}
```

---

## Contact 生命周期 (含 Cell 分区)

### 写冲突处理

不同 Cell 的候选对可能涉及相同 Shape 对 (跨 Cell 边界的大 AABB 被插入多个 Cell)。为避免 ContactStore 写竞争:

```
策略: per-Cell 暂存 + 帧内合并

BroadPhase Phase B (per-Cell 双树 pair-finding): 填充 CellNarrowBuffer (DD/DS 分离)
    ↓
NarrowPhasePerCellJob: DD 段 → DS 段, 输出到 CellContactOutput (独立, 无竞争)
    ↓
MergeContactsJob (IJob, 单线程):
    对所有 CellContactOutput 中的 ContactCandidate:
        用 (min(shapeA, shapeB), max(shapeA, shapeB)) 作为 Key
        查找 ContactStore 中是否已有该 Contact:
            新建 → 创建 ContactSim (Touching, 记录 PairType)
            已有 → 更新 Manifold + warm start 匹配
            重复 (另一 Cell 已处理) → 跳过
```

### Contact 完整生命周期

```
BroadPhase Phase B 收集候选对 (DD/DS 分离写入 CellNarrowBuffer)
    → NarrowPhasePerCellJob 分段检测碰撞 (DD → DS) → ContactCandidate 输出 (含 PairType)
    → MergeContactsJob 合并 → Contact 创建/更新 (Touching, PairType 传递给 Solver)
    ↓ 每帧更新 Manifold + warm start
    ↓ 碰撞结束: Contact 标记 NotTouching
    ↓ M04 EventSystem 发出 ContactEndEvent
    ↓ Contact 延迟销毁 (下帧)
```

### CellContactOutput 结构

```csharp
/// <summary>
/// 单个 Cell 的 NarrowPhase 碰撞输出缓冲。
/// per-Cell Job 独占写, 不需要线程同步。
/// </summary>
public unsafe struct CellContactOutput
{
    /// <summary>候选碰撞结果 [MaxContactsPerCell]</summary>
    public ContactCandidate* Candidates;

    /// <summary>当前输出数量</summary>
    public int Count;

    /// <summary>预分配容量</summary>
    public int Capacity;

    /// <summary>添加一个碰撞候选结果</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Add(in ContactCandidate candidate);
}

/// <summary>
/// NarrowPhase 碰撞候选结果。由 MergeContactsJob 合并到 ContactStore。
/// PackedShapeIdA/B 使用 OrigPackedShapeIds (EntityIndex(24)|SlotIndex(8)) 作为全局唯一 Key。
/// </summary>
public struct ContactCandidate
{
    /// <summary>Shape A 的 PackedShapeId (EntityIndex(24)|SlotIndex(8)), 来自 buf.OrigPackedShapeIds</summary>
    public int PackedShapeIdA;

    /// <summary>Shape B 的 PackedShapeId</summary>
    public int PackedShapeIdB;

    /// <summary>Body A Entity 索引 (来自 buf.BodyIndices)</summary>
    public int BodyIndexA;

    /// <summary>Body B Entity 索引</summary>
    public int BodyIndexB;

    /// <summary>碰撞流形</summary>
    public Manifold Manifold;

    /// <summary>混合后的摩擦系数 (FP.RawValue)</summary>
    public long MixedFriction;

    /// <summary>混合后的恢复系数 (FP.RawValue)</summary>
    public long MixedRestitution;

    /// <summary>
    /// GJK 缓存 (ChainSegment 碰撞对的 warm-start)。
    /// 由 CollideFromBuffer 返回, MergeContactsJob 写回 ContactStore。
    /// </summary>
    public DistanceCache Cache;

    /// <summary>
    /// 候选对类型 (PairType.DD / PairType.DS)。
    /// Solver 利用此标记选择约束路径: DS 退化为单体约束。
    /// </summary>
    public byte PairType;

    /// <summary>Shape A 标志位</summary>
    public byte FlagsA;

    /// <summary>Shape B 标志位</summary>
    public byte FlagsB;
}

/// <summary>
/// 单个 Cell 的 Sensor 重叠输出缓冲。
/// per-Cell Job 独占写, 由 MergeSensorJob 合并到 SensorStore (M08)。
/// </summary>
public unsafe struct CellSensorOutput
{
    /// <summary>Sensor 重叠候选 [MaxSensorsPerCell]</summary>
    public SensorCandidate* Candidates;

    /// <summary>当前输出数量</summary>
    public int Count;

    /// <summary>预分配容量</summary>
    public int Capacity;

    /// <summary>添加一个 Sensor 候选结果</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Add(in SensorCandidate candidate);
}

/// <summary>
/// NarrowPhase Sensor 重叠候选。轻量结构 (无 Manifold, 无 Material)。
/// 由 MergeSensorJob 合并到 SensorStore, 供 M08 SensorSystem 生成事件。
/// </summary>
public struct SensorCandidate  // ~20B
{
    /// <summary>Shape A 的 PackedShapeId</summary>
    public int PackedShapeIdA;

    /// <summary>Shape B 的 PackedShapeId</summary>
    public int PackedShapeIdB;

    /// <summary>Body A Entity 索引</summary>
    public int BodyIndexA;

    /// <summary>Body B Entity 索引</summary>
    public int BodyIndexB;

    /// <summary>候选对类型 (PairType.DD / PairType.DS)</summary>
    public byte PairType;
}
```

---

## MergeContactsJob

```csharp
/// <summary>
/// 合并所有 Cell 的碰撞输出到 ContactStore。
/// 单线程执行, 处理跨 Cell 重复 + Contact 新建/更新/删除 + DistanceCache 写回。
/// </summary>
[BurstCompile]
public struct MergeContactsJob : IJob
{
    /// <summary>所有 Cell 的碰撞输出</summary>
    [ReadOnly] [NativeDisableUnsafePtrRestriction]
    public CellContactOutput* CellOutputs;
    public int CellCount;

    /// <summary>Contact 存储 (读写: ContactMap + Manifolds + Caches + ...)</summary>
    [NativeDisableUnsafePtrRestriction]
    public ContactStore* ContactStore;

    /// <summary>
    /// 合并流程:
    /// 1. 遍历所有 Cell 的 ContactCandidate
    /// 2. 用 PackedContactKey = (min(shapeA, shapeB) << 32 | max(shapeA, shapeB)) 去重
    /// 3. 已有 Contact → 更新 Manifold + DistanceCache 写回 + warm start 匹配
    /// 4. 新碰撞 → 创建 Contact (Manifold + Cache + Material + PairType)
    /// 5. 跨 Cell 重复 (同一 pair 在多个 Cell 中计算) → 跳过
    /// 6. 本帧未出现的已有 Contact → 标记 NotTouching (延迟 1 帧后删除)
    /// </summary>
    public void Execute()
    {
        // ─── Phase 1: 标记所有已有 Contact 为 "本帧未触碰" ───
        ContactStore->ClearFrameAliveFlags();

        // ─── Phase 2: 遍历所有 Cell 输出, 合并到 ContactStore ───
        for (int c = 0; c < CellCount; c++)
        {
            ref var output = ref CellOutputs[c];
            for (int i = 0; i < output.Count; i++)
            {
                ref var cand = ref output.Candidates[i];
                int keyA = math.min(cand.PackedShapeIdA, cand.PackedShapeIdB);
                int keyB = math.max(cand.PackedShapeIdA, cand.PackedShapeIdB);
                long key = ((long)keyA << 32) | (uint)keyB;

                if (ContactStore->ContactMap.TryGetValue(key, out int existingIdx))
                {
                    // 已有 Contact → 更新
                    ContactStore->Manifolds[existingIdx] = cand.Manifold;
                    ContactStore->Caches[existingIdx] = cand.Cache;
                    ContactStore->MixedFrictions[existingIdx] = cand.MixedFriction;
                    ContactStore->MixedRestitutions[existingIdx] = cand.MixedRestitution;
                    ContactStore->FrameAlive[existingIdx] = true;

                    // Warm-start 匹配: ManifoldPoint.Id 比较 (O(N), N<=2)
                    // 将上帧 NormalImpulse/TangentImpulse 传递到本帧相同 Id 的点
                    WarmStartMatchPoints(existingIdx, cand.Manifold);
                }
                else
                {
                    // 新 Contact → 创建
                    int newIdx = ContactStore->AllocContact();
                    ContactStore->PackedShapeIdA[newIdx] = cand.PackedShapeIdA;
                    ContactStore->PackedShapeIdB[newIdx] = cand.PackedShapeIdB;
                    ContactStore->BodyIdA[newIdx] = cand.BodyIndexA;
                    ContactStore->BodyIdB[newIdx] = cand.BodyIndexB;
                    ContactStore->Manifolds[newIdx] = cand.Manifold;
                    ContactStore->Caches[newIdx] = cand.Cache;
                    ContactStore->MixedFrictions[newIdx] = cand.MixedFriction;
                    ContactStore->MixedRestitutions[newIdx] = cand.MixedRestitution;
                    ContactStore->PairTypes[newIdx] = cand.PairType;
                    ContactStore->FrameAlive[newIdx] = true;
                    ContactStore->ContactMap.Add(key, newIdx);
                }
            }
        }

        // ─── Phase 3: 清理 stale contacts ───
        // FrameAlive==false → 标记 NotTouching
        // 上帧已 NotTouching → 删除 (允许 M04 发出 ContactEndEvent)
        ContactStore->SweepStaleContacts();
    }
}
```

---

## WarmStartMatchPoints — ManifoldPoint 帧间冲量传递 (审阅细化 2026-04-13)

### 背景

Box2D v3 原版在 NarrowPhase 更新 Manifold 时, 会将上帧已存在的接触点冲量 (NormalImpulse / TangentImpulse) 传递到本帧匹配的接触点, 使 TGS Solver 的 WarmStart 阶段可以利用上帧缓存冲量加速收敛。

**FixedBox2DV3 历史实现缺失此逻辑** — 直接覆盖 `ContactSim.Manifold`, 导致每帧冲量归零, WarmStart 完全失效。新 ECS 框架在 `MergeContactsJob` 中修复此问题。

### ManifoldPoint.Id 匹配原理

每个 `ManifoldPoint` 携带一个 `ushort Id` (拓扑标识符), 由碰撞函数根据接触点几何来源生成:

- Circle-Circle: 固定 Id (仅一个接触点)
- Polygon-Polygon: 根据参考面 + 入射面 edge index 编码
- Capsule-Polygon: 根据端点 / edge 位置编码

同一对 Shape 在帧间几何缓慢变化时, 相同 edge/vertex 组合产生的接触点会保持相同 Id。通过比较新旧帧的 `ManifoldPoint.Id`, 可以精确匹配帧间"同一个"接触点并传递其累积冲量。

### 为什么不影响 Solver SIMD

`WarmStartMatchPoints` 在 `MergeContactsJob` 中执行 (单线程, NarrowPhase 阶段), 远在 TGS Solver 的 SIMD WarmStart 内核之前。每个 Contact 最多 2 个 ManifoldPoint, 匹配为 O(N*M) (N<=2, M<=2) = 最多 4 次 ushort 比较, 对整体性能无影响。

### 函数实现

```csharp
/// <summary>
/// 将上帧 ContactStore 中已有 Contact 的 ManifoldPoint 冲量传递到本帧新计算的 Manifold。
/// 通过 ManifoldPoint.Id (ushort 拓扑标识符) 匹配新旧帧的接触点:
///   - Id 匹配 → 传递 NormalImpulse, TangentImpulse, MaxNormalImpulse, NormalVelocity, 标记 Persisted=true
///   - Id 不匹配 (新接触点) → 冲量保持零, Persisted=false
///
/// 复杂度: O(newCount * oldCount), newCount<=2, oldCount<=2 → 最多 4 次 ushort 比较。
/// 在 MergeContactsJob 单线程执行, 不影响后续 Solver SIMD 路径。
/// </summary>
[MethodImpl(MethodImplOptions.AggressiveInlining)]
void WarmStartMatchPoints(int contactIdx, in Manifold newManifold)
{
    // 获取 ContactStore 中上帧保存的旧 Manifold
    ref var oldManifold = ref ContactStore->Manifolds[contactIdx];
    int oldCount = oldManifold.PointCount;

    // 若上帧无接触点, 无需匹配 (新 Contact 的首帧, 全部冲量为 0)
    if (oldCount == 0)
    {
        ContactStore->Manifolds[contactIdx] = newManifold;
        return;
    }

    // 构建本帧 Manifold 的可修改副本
    // 使用命名字段 Point1/Point2 + GetPoint(index) 读访问, 与 ManifoldTypes.md 一致
    var result = newManifold;

    for (int i = 0; i < result.PointCount; i++)
    {
        // 写入使用 ref 辅助: SetPointField 或 直接 Point1/Point2
        ref ManifoldPoint rp = ref (i == 0 ? ref result.Point1 : ref result.Point2);
        rp.NormalImpulse = FP.Zero;
        rp.TangentImpulse = FP.Zero;
        rp.MaxNormalImpulse = FP.Zero;
        rp.NormalVelocity = FP.Zero;
        rp.Persisted = false;

        // 在旧帧中查找相同 Id 的接触点 (只读通过 GetPoint)
        ushort newId = rp.Id;
        for (int j = 0; j < oldCount; j++)
        {
            ManifoldPoint oldPt = oldManifold.GetPoint(j);
            if (newId == oldPt.Id)
            {
                // Id 匹配: 传递上帧累积冲量, 使 WarmStart 生效
                rp.NormalImpulse    = oldPt.NormalImpulse;
                rp.TangentImpulse   = oldPt.TangentImpulse;
                rp.MaxNormalImpulse  = oldPt.MaxNormalImpulse;
                rp.NormalVelocity    = oldPt.NormalVelocity;
                rp.Persisted = true;
                break;
            }
        }
    }

    // 写回匹配后的 Manifold
    ContactStore->Manifolds[contactIdx] = result;
}
```

### 性能影响

| 指标 | 值 |
|------|-----|
| 每 Contact 匹配开销 | ~8-16 cycles (2×2 ushort 比较 + 条件拷贝 4 个 FP 字段) |
| 典型场景 (2000 contacts) | ~16K-32K cycles ≈ 5-10 μs @3GHz |
| 占 MergeContactsJob 比例 | ~25-40% (MergeJob 总计 ~25 μs) |
| 占 NarrowPhase 总比例 | <5% |

---

## 性能分析

### SIMD vs 标量对比 (per-Cell, 80 候选对)

| 阶段 | 标量 (cycles/Cell) | SIMD 4-wide (cycles/Cell) | 节省 |
|------|-------------------|--------------------------|------|
| 过滤 (80 对) | ~1600 (20 cyc/pair) | ~960 (12 cyc/pair, 含 gather) | **−40%** |
| Sensor 分类 (80 对) | ~320 (4 cyc/pair) | ~100 (1.25 cyc/pair) | **−69%** |
| Circle-Circle (~24 CC 对) | ~1200 (50 cyc/pair) | ~570 (24 cyc/pair, FPW4) | **−52%** |
| 材质混合 (~40 touching 对) | ~200 (5 cyc/pair) | ~120 (3 cyc/pair) | **−40%** |
| 其他碰撞对 (~56 非CC对) | 不变 | 不变 (标量 CollideFromBuffer) | — |
| **per-Cell 总节省** | — | — | **~1570 cycles** |

### 全局指标

| 指标 | 值 |
|------|-----|
| 并行度 | CellCount 个独立 Job (~50+ 活跃 Cell) |
| 每候选对开销 (CC) | Filter ~3 cyc + CC SIMD ~24 cyc + TryGetCache ~15 cyc = **~42 cyc** (vs 标量 ~75 cyc) |
| 每候选对开销 (非CC) | Filter ~3 cyc + TryGetCache ~15 cyc + 碰撞 500-3000 cyc (不变) |
| 数据读取延迟 | ~4 cycles/load (L1) vs 旧方案 ~12-30 cycles (L2/L3) |
| DD/DS 段内分支 | **零** (4-wide 批处理, alive mask 屏蔽尾部) |
| Contact 查找 (MergeJob) | HashMap (shapeA×prime + shapeB) → O(1) 均摊 |
| Warm start 匹配 | ManifoldPoint.Id 比较 → O(N) N<=2 |
| MergeJob 开销 | 单线程, ~10-25 μs (SIMD ClearFlags + SweepStale) |
| **NarrowPhase 总耗时** | **~108 μs (8核)** vs 旧方案 ~200 μs (**−46%**, vs 无SIMD ~130 μs **−17%**) |

### 缓存行为

```
NarrowPhasePerCellJob 处理 Cell[k]:
  buf = CellBuffers[k]
  buf.UniqueCount ≈ 30, buf.TotalPairCount ≈ 80 (DD ≈ 50 + DS ≈ 30)

  Shape 数据总量: 30 × 212B ≈ 6.4 KB (DD/DS 共享去重池, 含 NoCollideBodyIds)
  候选对索引: DDPairA/B = 50×2B×2 + DSPairA/B = 30×2B×2 = 320B
  总计: ~6.7 KB → L1 (64KB) 中占 10%

  SIMD 批处理 (4 对/批):
    DD 段 (50 对): 13 个 batch (12×4 + 1×2) → 每 batch gather 8 个 SoA 元素
    DS 段 (30 对): 8 个 batch (7×4 + 1×2)
    CC 批量路径: gather Circle Geo 4 对 → FPW4 距离判定 → 仅 touching lane 标量 Manifold
    gather 总开销: ~4 cycles/load (L1, 标量 gather, ARM 无硬件 gather)
    SIMD 批量运算: uint4/int4/bool4 ~1-2 cycles/op, FPW4.Mul ~8 cycles/op

  两段共享同一 unique shape 池 → 不重复加载
  所有数据读取 100% L1 命中 (buf 远小于 L1 容量)
```

### SIMD 分型路由统计 (典型场景)

```
10K shapes (6K Circle / 3K Polygon / 1K Capsule), 50 active Cells, 8 核:

  每 Cell 80 候选对:
    CC (Circle-Circle): ~24 对 (30%) → CollideCirclesBatch4 SIMD 路径
    PC/PP/CpC/...: ~48 对 (60%) → ProcessPairScalar 标量路径
    Sensor: ~8 对 (10%) → ProcessSensorBatch4

  CC SIMD 路径覆盖率: ~30% 的候选对数量, 但仅 ~6% 的碰撞计算时间
  (CC 本身最轻: ~50 cyc/pair, PP 最重: ~2000 cyc/pair)
  主要收益来自: 过滤 SIMD 化 (覆盖 100% 候选对) + CC SIMD 化 + 材质混合 SIMD 化
```
