# CollideDispatch (碰撞分发表)

> 所属模块: [M02 PolygonCollision](../Module_02_PolygonCollision.md)  
> 目标文件: `Collision/CollideDispatch.cs`  
> 特性: `[BurstCompile]` 静态类

## 职责

碰撞对分发表。将 `(ShapeType, ShapeType)` 映射到对应的 ManifoldFunc 碰撞函数。零虚调用, 零分支, Burst 内联。

提供两套 API:
- **Collide** (UnionShape + Transform): 用于 CCD (#10)、世界查询 (RayCast/ShapeCast)、非 buffer 场景
- **CollideFromBuffer** (byte\* + long 分量): 用于 NarrowPhasePerCellJob, 从 CellNarrowBuffer SoA 数据零拷贝分发

## 所属关系

- **调用者**: NarrowPhasePerCellJob (CollideFromBuffer), CCDSystem (Collide), WorldQuery (Collide)
- **被调用**: ManifoldFunc 的 12 个碰撞函数
- **依赖**: ManifoldFunc, ShapeTypes

---

## 双表设计

### 委托定义

```csharp
/// <summary>
/// 标准碰撞函数委托 (Burst 兼容, 非 managed delegate)。
/// 用于 CCD、世界查询等非 buffer 场景。
/// </summary>
public delegate Manifold CollideFunc(
    in UnionShape shapeA, in Transform xfA,
    in UnionShape shapeB, in Transform xfB,
    ref DistanceCache cache);

/// <summary>
/// Buffer-native 碰撞函数委托。
/// 几何数据通过 byte* 传入 (从 CellNarrowBuffer.GeometryBlobs 偏移),
/// 各 table entry 内部 zero-copy cast 为类型化 struct (Circle*/Polygon*/...)。
/// 用于 NarrowPhasePerCellJob 热路径。
/// </summary>
public delegate Manifold BufferCollideFunc(
    byte* geoA, in Transform xfA,
    byte* geoB, in Transform xfB,
    ref DistanceCache cache);
```

### 分发表

```csharp
/// <summary>
/// 碰撞分发表。查表复杂度 O(1)。
/// 表大小: ShapeTypeCount * ShapeTypeCount = 5 * 5 = 25 entries。
/// 下三角有效 (typeA >= typeB), 上三角为 null (交换 A/B 后查下三角)。
/// 维护两张函数指针表: Table (UnionShape) + BufferTable (byte*)。
/// </summary>
[BurstCompile]
public static class CollideDispatch
{
    /// <summary>标准碰撞函数表 (CCD/WorldQuery 用)</summary>
    private static readonly FunctionPointer<CollideFunc>[] Table;

    /// <summary>Buffer-native 碰撞函数表 (NarrowPhasePerCellJob 用)</summary>
    private static readonly FunctionPointer<BufferCollideFunc>[] BufferTable;

    /// <summary>
    /// 初始化两张分发表。在 PhysicsWorld.Create 时调用一次。
    /// Table: 12 个 ManifoldFunc 碰撞函数编译为 Burst 函数指针。
    /// BufferTable: 12 个 buffer wrapper 函数 (byte* → 类型化 struct cast → ManifoldFunc)。
    /// </summary>
    public static void Initialize();

    // ===== API 1: 标准分发 (UnionShape + Transform) =====

    /// <summary>
    /// 执行碰撞检测。自动处理 typeA/typeB 排序和 Manifold 法线翻转。
    /// 用于 CCD (#10)、世界查询 (RayCast/ShapeCast) 等非 buffer 场景。
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Manifold Collide(
        ShapeType typeA, ShapeType typeB,
        in UnionShape shapeA, in Transform xfA,
        in UnionShape shapeB, in Transform xfB,
        ref DistanceCache cache);

    // ===== API 2: Buffer-native 分发 (byte* + long 分量) =====

    /// <summary>
    /// Buffer-native 碰撞分发。直接从 CellNarrowBuffer SoA 数据执行碰撞检测。
    /// Transform 从 4 个 FP.RawValue (long) 分量重建 (零分配, 仅栈上 struct)。
    /// Geometry 从 byte* 由各 BufferTable entry 零拷贝 cast 为类型化 struct。
    /// 用于 NarrowPhasePerCellJob 热路径。
    /// </summary>
    /// <param name="typeA">Shape A 的类型 (byte, 从 CellNarrowBuffer.ShapeTypes 读取)</param>
    /// <param name="typeB">Shape B 的类型</param>
    /// <param name="geoA">Shape A 几何数据指针 (= buf.GeometryBlobs + a * MaxGeoSize)</param>
    /// <param name="posXA">Shape A 位置 X (FP.RawValue, 从 buf.TransformPosX[a])</param>
    /// <param name="posYA">Shape A 位置 Y</param>
    /// <param name="rotCA">Shape A 旋转 Cos</param>
    /// <param name="rotSA">Shape A 旋转 Sin</param>
    /// <param name="geoB">Shape B 几何数据指针</param>
    /// <param name="posXB">Shape B 位置 X</param>
    /// <param name="posYB">Shape B 位置 Y</param>
    /// <param name="rotCB">Shape B 旋转 Cos</param>
    /// <param name="rotSB">Shape B 旋转 Sin</param>
    /// <param name="cache">GJK 缓存 (ChainSegment 对需要, 其余忽略)</param>
    /// <returns>碰撞流形 (无碰撞时 pointCount=0)</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Manifold CollideFromBuffer(
        byte typeA, byte typeB,
        byte* geoA, long posXA, long posYA, long rotCA, long rotSA,
        byte* geoB, long posXB, long posYB, long rotCB, long rotSB,
        ref DistanceCache cache)
    {
        // 1. 从 FP RawValue 重建 Transform (零分配, 仅栈上 struct)
        var xfA = new Transform(
            new FVector2(FP.FromRaw(posXA), FP.FromRaw(posYA)),
            new FRot(FP.FromRaw(rotCA), FP.FromRaw(rotSA)));
        var xfB = new Transform(
            new FVector2(FP.FromRaw(posXB), FP.FromRaw(posYB)),
            new FRot(FP.FromRaw(rotCB), FP.FromRaw(rotSB)));

        // 2. 排序保证 typeA >= typeB (查下三角)
        bool swapped = typeA < typeB;
        if (swapped)
        {
            var tmpType = typeA; typeA = typeB; typeB = tmpType;
            var tmpGeo = geoA;  geoA = geoB;   geoB = tmpGeo;
            var tmpXf = xfA;    xfA = xfB;     xfB = tmpXf;
        }

        // 3. 查 BufferTable + 执行 (零拷贝: byte* 在 table entry 内 cast)
        int idx = typeA * ShapeTypeCount + typeB;
        var manifold = BufferTable[idx].Invoke(geoA, xfA, geoB, xfB, ref cache);

        // 4. 若交换了 A/B, 翻转 Manifold
        if (swapped)
            manifold = FlipManifold(manifold);

        return manifold;
    }

    /// <summary>
    /// 从 FP.RawValue 分量重建 Transform (栈上, 零分配)。
    /// 供 CollideFromBuffer 内部使用。
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static Transform TransformFromRaw(long posX, long posY, long rotC, long rotS)
        => new Transform(
            new FVector2(FP.FromRaw(posX), FP.FromRaw(posY)),
            new FRot(FP.FromRaw(rotC), FP.FromRaw(rotS)));

    /// <summary>
    /// 翻转 Manifold (交换 A/B 后恢复正确法线方向)。
    /// Normal 取反, 每个 ManifoldPoint 的 AnchorA/AnchorB 交换。
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static Manifold FlipManifold(in Manifold m);
}
```

---

## 12 个 BufferTable Wrapper 函数

每个 wrapper 将 `byte*` 零拷贝 cast 为类型化几何 struct, 然后调用对应的 ManifoldFunc。
ChainSegment 对传递 `ref cache` (GJK warm-start); 其余对忽略 cache。

```csharp
// ─── Circle (0) ───
[BurstCompile]
static Manifold BufCC(byte* geoA, in Transform xfA, byte* geoB, in Transform xfB, ref DistanceCache cache)
    => ManifoldFunc.CollideCircles(*(Circle*)geoA, xfA, *(Circle*)geoB, xfB);

// ─── Capsule (1) ───
[BurstCompile]
static Manifold BufCpC(byte* geoA, in Transform xfA, byte* geoB, in Transform xfB, ref DistanceCache cache)
    => ManifoldFunc.CollideCapsuleAndCircle(*(Capsule*)geoA, xfA, *(Circle*)geoB, xfB);

[BurstCompile]
static Manifold BufCpCp(byte* geoA, in Transform xfA, byte* geoB, in Transform xfB, ref DistanceCache cache)
    => ManifoldFunc.CollideCapsules(*(Capsule*)geoA, xfA, *(Capsule*)geoB, xfB);

// ─── Segment (2) ───
[BurstCompile]
static Manifold BufSC(byte* geoA, in Transform xfA, byte* geoB, in Transform xfB, ref DistanceCache cache)
    => ManifoldFunc.CollideSegmentAndCircle(*(Segment*)geoA, xfA, *(Circle*)geoB, xfB);

[BurstCompile]
static Manifold BufSCp(byte* geoA, in Transform xfA, byte* geoB, in Transform xfB, ref DistanceCache cache)
    => ManifoldFunc.CollideSegmentAndCapsule(*(Segment*)geoA, xfA, *(Capsule*)geoB, xfB);

// ─── Polygon (3) ───
[BurstCompile]
static Manifold BufPC(byte* geoA, in Transform xfA, byte* geoB, in Transform xfB, ref DistanceCache cache)
    => ManifoldFunc.CollidePolygonAndCircle(*(Polygon*)geoA, xfA, *(Circle*)geoB, xfB);

[BurstCompile]
static Manifold BufPCp(byte* geoA, in Transform xfA, byte* geoB, in Transform xfB, ref DistanceCache cache)
    => ManifoldFunc.CollidePolygonAndCapsule(*(Polygon*)geoA, xfA, *(Capsule*)geoB, xfB);

[BurstCompile]
static Manifold BufSP(byte* geoA, in Transform xfA, byte* geoB, in Transform xfB, ref DistanceCache cache)
    => ManifoldFunc.CollideSegmentAndPolygon(*(Segment*)geoA, xfA, *(Polygon*)geoB, xfB);

[BurstCompile]
static Manifold BufPP(byte* geoA, in Transform xfA, byte* geoB, in Transform xfB, ref DistanceCache cache)
    => ManifoldFunc.CollidePolygons(*(Polygon*)geoA, xfA, *(Polygon*)geoB, xfB);

// ─── ChainSegment (4) — 需要 ref cache (GJK warm-start) ───
[BurstCompile]
static Manifold BufChC(byte* geoA, in Transform xfA, byte* geoB, in Transform xfB, ref DistanceCache cache)
    => ManifoldFunc.CollideChainSegmentAndCircle(*(ChainSegment*)geoA, xfA, *(Circle*)geoB, xfB);

[BurstCompile]
static Manifold BufChCp(byte* geoA, in Transform xfA, byte* geoB, in Transform xfB, ref DistanceCache cache)
    => ManifoldFunc.CollideChainSegmentAndCapsule(*(ChainSegment*)geoA, xfA, *(Capsule*)geoB, xfB, ref cache);

[BurstCompile]
static Manifold BufChP(byte* geoA, in Transform xfA, byte* geoB, in Transform xfB, ref DistanceCache cache)
    => ManifoldFunc.CollideChainSegmentAndPolygon(*(ChainSegment*)geoA, xfA, *(Polygon*)geoB, xfB, ref cache);
```

### BufferTable 填充 (Initialize 内)

```csharp
// Initialize() 内, BufferTable 填充 (对应 Table 的同位置):
BufferTable[0*5+0] = BurstCompiler.CompileFunctionPointer<BufferCollideFunc>(BufCC);     // [0,0] CC
BufferTable[1*5+0] = BurstCompiler.CompileFunctionPointer<BufferCollideFunc>(BufCpC);    // [1,0] CpC
BufferTable[1*5+1] = BurstCompiler.CompileFunctionPointer<BufferCollideFunc>(BufCpCp);   // [1,1] CpCp
BufferTable[2*5+0] = BurstCompiler.CompileFunctionPointer<BufferCollideFunc>(BufSC);     // [2,0] SC
BufferTable[2*5+1] = BurstCompiler.CompileFunctionPointer<BufferCollideFunc>(BufSCp);    // [2,1] SCp
BufferTable[3*5+0] = BurstCompiler.CompileFunctionPointer<BufferCollideFunc>(BufPC);     // [3,0] PC
BufferTable[3*5+1] = BurstCompiler.CompileFunctionPointer<BufferCollideFunc>(BufPCp);    // [3,1] PCp
BufferTable[3*5+2] = BurstCompiler.CompileFunctionPointer<BufferCollideFunc>(BufSP);     // [3,2] SP
BufferTable[3*5+3] = BurstCompiler.CompileFunctionPointer<BufferCollideFunc>(BufPP);     // [3,3] PP
BufferTable[4*5+0] = BurstCompiler.CompileFunctionPointer<BufferCollideFunc>(BufChC);    // [4,0] ChC
BufferTable[4*5+1] = BurstCompiler.CompileFunctionPointer<BufferCollideFunc>(BufChCp);   // [4,1] ChCp
BufferTable[4*5+3] = BurstCompiler.CompileFunctionPointer<BufferCollideFunc>(BufChP);    // [4,3] ChP
// null 位 ([2,2], [4,2], [4,4]) 不填充 — 运行时不可能触达
```

---

## 分发矩阵 (下三角)

```
索引 = typeA * ShapeTypeCount + typeB

        Circle(0)  Capsule(1)  Segment(2)  Polygon(3)  ChainSeg(4)
Circ(0)   [0,0]CC     -           -           -           -
Caps(1)   [1,0]CpC  [1,1]CpCp    -           -           -
Segm(2)   [2,0]SC   [2,1]SCp     null        -           -
Poly(3)   [3,0]PC   [3,1]PCp   [3,2]SP    [3,3]PP       -
ChSg(4)   [4,0]ChC  [4,1]ChCp    null     [4,3]ChP      null

null = 不存在的碰撞对 (Segment-Segment, ChainSeg-Segment, ChainSeg-ChainSeg)
```

**自动排序**: 若 `typeA < typeB`, 交换 A/B 使 typeA >= typeB, 然后查下三角。碰撞后将 Manifold 法线翻转 (`FlipManifold`: normal 取反, AnchorA/B 交换)。

**双表一致性**: Table 和 BufferTable 在相同 `[typeA, typeB]` 位置分别存储标准版和 buffer-native 版, 碰撞算法结果完全一致 (BufferTable entry 内部调用同一 ManifoldFunc 函数)。

---

## Batch Collision API (Circle-Circle SIMD 专用)

### 与 BufferTable 的关系

Circle-Circle 4-wide 批量碰撞 (`ManifoldBatch.CollideCirclesBatch4`) **绕过 BufferTable**, 直接使用 FPW4/FVec2W4/FRotW4 向量化距离判定。原因:

- BufferTable 是 **逐对标量分发**: 1 次函数指针查表 + 1 次间接调用, 无法批量
- Circle-Circle 算法足够简单 (距离判定 + 法线归一化), 可完整 SIMD 化
- 其余 11 种碰撞对 (SAT/GJK 分支密集) 仍走 BufferTable 标量逐对分发

### 路由选择 (NarrowPhasePerCellJob 内)

```
4 对候选的 ShapeType 加载后:
  bool4 isCC = (typeA == Circle) & (typeB == Circle)
  isCC 为 true 的 lane → ManifoldBatch.CollideCirclesBatch4 (SIMD)
  isCC 为 false 的 lane → CollideDispatch.CollideFromBuffer (标量, BufferTable)
```

CC 路径与 BufferTable 产出的 Manifold **完全一致** (相同的距离计算、相同的法线方向和接触点)。差异仅在计算方式: FPW4 向量化 vs 标量。定点数 bit-exact 保证确定性。

### GatherCircleGeo4

Circle-Circle SIMD 路径需要从 CellNarrowBuffer.GeometryBlobs 中 gather 4 个 Circle 的几何数据。详见 [SimdGatherHelpers.md](SimdGatherHelpers.md) 中的 `GatherCircleGeo4` 函数。

---

## 性能分析

| 指标 | 值 |
|------|-----|
| 分发查表 (CollideFromBuffer) | 1 次数组索引 + 1 次函数指针调用 = ~5 cycles |
| Transform 重建 (4 × FP.FromRaw) | ~4 cycles (Burst 内联, 无内存访问) |
| Geometry cast (byte* → 类型 struct) | 0 cycles (零拷贝指针 cast, Burst 消除) |
| Burst 优化 | 函数指针表在 Burst AOT 编译后内联, 实际无间接调用开销 |
| 双表总大小 | 2 × 25 × 8B = 400B, 完全在 L1 cache |
| vs switch 分支 | switch 需 12 个比较 + 跳转, 平均 ~6 分支; 函数表无分支 |
| CollideFromBuffer 总额外开销 | ~9 cycles (Transform 重建 + 排序检查), vs Collide ~5 cycles |
| **CC Batch 路径 (SIMD)** | ~24 cycles/pair (FPW4 距离 + 标量 Manifold), vs 标量 ~50 cycles/pair (**−52%**) |
| **CC Batch 不经过 BufferTable** | 直接 FPW4 运算, 零函数指针调用, 零排序检查 |
