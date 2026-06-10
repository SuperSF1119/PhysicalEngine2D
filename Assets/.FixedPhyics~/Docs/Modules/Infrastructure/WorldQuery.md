# WorldQuery (帧间世界查询)

> 所属: Infrastructure  
> 目标文件: `Core/WorldQuery.cs`  
> 关联: [PhysicsWorld](PhysicsWorld.md) (API 入口), [PerCellBVH](../M02/PerCellBVH.md) (空间索引), [GeometryFunc](../M02/GeometryFunc.md) (精确几何测试), [CollideDispatch](../M02/CollideDispatch.md) (碰撞分发), [FixedQueryFilter](../M01/FixedQueryFilter.md) (查询过滤)  
> 复用参考: `FixedBox2DV3/Dynamics/World.cs` WorldQueryContext (~260 行), `Box2dSource/src/physics_world.c` TreeQueryCallback

---

## 1. 职责

帧间世界查询 API 实现。在 `PhysicsWorld.Step()` 返回后, 用户通过 PhysicsWorld 的 4 个公共 API 执行空间查询:

- **RayCast**: 射线检测 (最近命中)
- **OverlapAABB**: AABB 区域重叠查询 (所有命中)
- **OverlapPoint**: 点包含查询 (所有命中)
- **ShapeCast**: 形状投射 (最近命中)

所有查询**只读** per-Cell BVH, 不修改任何数据。

---

## 2. 调用时序与正确性保证

```
帧时序:
  ① PhysicsWorld.Step(dt)
     #01 BroadPhase → #09 FinalizePositions → #11 BVHRefit
     BVHRefit 在 Step 结束前更新 DynamicTree 中的 FatAABB
  ② Step 返回
  ③ 用户调用 WorldQuery (RayCast / OverlapAABB / OverlapPoint / ShapeCast)
     → 查询 per-Cell BVH 中的 FatAABB
  ④ 下帧 Step()
```

**正确性保证 (零漏报)**:
- per-Cell BVH 中每个 proxy 存储 **FatAABB** (膨胀 AABB), 而非精确 AABB
- `FatAABB = WorldAABB + velocity × dt + fixedMargin`
- FatAABB 覆盖 Body 在 solver 位移后的真实位置
- WorldQuery 查询 FatAABB → 可能多报 (false positive) → 精确几何测试排除
- **零漏报 (false negative)** ✓
- Sleeping Body 的 proxy 保留在 DynamicTree 中, FatAABB 仍覆盖真实位置 → 可查询 ✓

---

## 3. 数据依赖

```
WorldQuery 只读数据:
  ├── PerCellBVHArray (Grid + per-Cell StaticTree + DynamicTree)
  │     └── proxy: FatAABB + ProxyData (64-bit: PackedShapeId + AnchorCell)
  ├── EntityStore (PackedShapeId → EntityIndex + SlotIndex)
  ├── Body Chunk (PhysTransform + *Geo_N) ← 精确几何测试
  ├── Companion Chunk (ShapeBP: Filter + Flags) ← 过滤
  └── PhysicsSettings (WorldMin/WorldMax, CellSize, GridW, GridH)
```

---

## 4. 核心数据结构

### 4.1 GridRayTraverser (DDA 遍历器)

```csharp
/// <summary>
/// Grid DDA 射线遍历器 (Amanatides-Woo 定点数变体)。
/// 从射线起点沿方向逐 Cell 步进, 每次返回射线穿过的下一个 Cell 坐标。
/// 栈上 56B, 完全在寄存器/L1 中运行。
/// </summary>
public struct GridRayTraverser
{
    /// <summary>当前遍历到的 Cell X 坐标 (整数)</summary>
    public int CellX;

    /// <summary>当前遍历到的 Cell Y 坐标 (整数)</summary>
    public int CellY;

    /// <summary>X 方向步进 (+1 或 -1, 0 表示射线平行于 Y 轴)</summary>
    public int StepX;

    /// <summary>Y 方向步进 (+1 或 -1, 0 表示射线平行于 X 轴)</summary>
    public int StepY;

    /// <summary>射线到达下一个 X 方向 Cell 边界的参数 t (Q31.32)</summary>
    public FP TMaxX;

    /// <summary>射线到达下一个 Y 方向 Cell 边界的参数 t (Q31.32)</summary>
    public FP TMaxY;

    /// <summary>穿越一个 Cell 宽度所需的 t 增量 (Q31.32, 平行时为 FP.MaxValue)</summary>
    public FP TDeltaX;

    /// <summary>穿越一个 Cell 高度所需的 t 增量 (Q31.32, 平行时为 FP.MaxValue)</summary>
    public FP TDeltaY;

    /// <summary>射线终止 t (= maxFraction, 随命中逐步收缩)</summary>
    public FP TEnd;

    /// <summary>Grid 宽度 (列数, 用于边界检查)</summary>
    public int GridW;

    /// <summary>Grid 高度 (行数, 用于边界检查)</summary>
    public int GridH;
}
```

### 4.2 QuerySeenSet (跨 Cell 去重)

```csharp
/// <summary>
/// 基于 NativeBitArray 的查询去重集合。
/// 当 Shape 被 FatAABB 多重插入到多个 Cell 时, 同一 Shape 可能在多个 Cell 的 BVH 中被查到。
/// 通过 EntityIndex 位标记实现 O(1) 去重, 零假阳性, 零 GC。
/// 每次查询前 Reset (memset 0), 查询后复用。
/// </summary>
public unsafe struct QuerySeenSet : IDisposable
{
    /// <summary>位数组基地址, 每 bit 对应一个 EntityIndex</summary>
    private ulong* _bits;

    /// <summary>ulong 元素数 = (MaxEntityCapacity + 63) / 64</summary>
    private int _ulongCount;

    /// <summary>
    /// 创建去重集合。容量 = MaxEntityCapacity (从 PhysicsSettings 获取)。
    /// 内存: 100K entities = 12.5KB。
    /// 分配方式: Allocator.Persistent, 在 PhysicsWorld 中持有, 帧间复用。
    /// </summary>
    public static QuerySeenSet Create(int maxEntityCapacity, Allocator allocator);

    /// <summary>释放位数组内存。</summary>
    public void Dispose();

    /// <summary>
    /// 重置所有位为 0。每次查询前调用。
    /// 使用 UnsafeUtility.MemClear, 100K entities 仅需 ~0.5μs。
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Reset();

    /// <summary>
    /// 标记 entityIndex 为已见。返回 true 表示之前未见 (首次), false 表示已见 (重复)。
    /// 等价于 test-and-set 操作。
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool TryMark(int entityIndex);
}
```

### 4.3 WorldQueryContext (查询上下文)

```csharp
/// <summary>
/// WorldQuery 内部上下文。在每次公共 API 调用时栈上创建, 传递给 BVH 遍历回调。
/// 持有只读指针到所有需要的数据源, 避免回调中多层间接访问。
/// </summary>
public unsafe struct WorldQueryContext
{
    /// <summary>PerCellBVHArray 只读指针</summary>
    public PerCellBVHArray* BVH;

    /// <summary>EntityStore 只读指针 (PackedShapeId → EntityIndex)</summary>
    public void* EntityStore;

    /// <summary>查询过滤器</summary>
    public FixedQueryFilter Filter;

    /// <summary>跨 Cell 去重集合</summary>
    public QuerySeenSet* SeenSet;
}
```

---

## 5. RayCast (射线检测)

### 5.1 API 签名

```csharp
/// <summary>
/// 射线检测。Grid DDA + per-Cell BVH ray query + 精确几何测试。
/// 返回射线方向上最近的命中 Shape。
/// 
/// 算法:
///   ① Grid DDA 初始化 → 起点 Cell
///   ② 逐 Cell 步进: StaticTree + DynamicTree BVH ray query
///   ③ 每命中: FixedQueryFilter 过滤 → 精确 RayCast (GeometryFunc) → 更新最近命中 + 收缩 maxFraction
///   ④ 射线超出 Grid 或 tCurrent >= bestFraction → 停止
/// </summary>
/// <param name="origin">射线起点 (世界坐标)</param>
/// <param name="direction">射线方向 (不要求归一化, 长度 = maxDistance)</param>
/// <param name="maxFraction">最大距离参数 [0, ∞), 命中点 = origin + direction * fraction</param>
/// <param name="filter">查询过滤器 (M01 FixedQueryFilter)</param>
/// <param name="output">命中结果 (最近命中的 Shape、点、法线、距离)</param>
/// <returns>true 表示命中</returns>
public bool RayCast(
    FVector2 origin,
    FVector2 direction,
    FP maxFraction,
    FixedQueryFilter filter,
    out RayCastResult output);
```

### 5.2 RayCastResult 结构

```csharp
/// <summary>
/// 射线检测结果。包含命中 Shape 句柄、碰撞点、法线、距离参数。
/// </summary>
public struct RayCastResult
{
    /// <summary>命中的 Shape 句柄 (未命中时为 ShapeHandle.Null)</summary>
    public ShapeHandle Shape;

    /// <summary>碰撞点 (世界坐标)</summary>
    public FVector2 Point;

    /// <summary>碰撞法线 (指向射线来源方向)</summary>
    public FVector2 Normal;

    /// <summary>距离参数 [0, maxFraction], 碰撞点 = origin + direction * Fraction</summary>
    public FP Fraction;
}
```

### 5.3 Grid DDA 算法 (Amanatides-Woo 定点数变体)

```csharp
/// <summary>
/// 初始化 Grid DDA 遍历器。
/// 
/// 定点数精度: Q31.32 精度 ~2.3×10⁻¹⁰, CellSize=8m 时 Cell 边界精度远超浮点。
/// 不存在浮点 DDA 中常见的"跳过 Cell"问题。
/// 
/// 特殊处理:
///   - direction.X == 0: TDeltaX = FP.MaxValue, StepX = 0 (平行于 Y 轴, 永不跨 X 边界)
///   - direction.Y == 0: 同理
///   - 起点在世界范围外: 计算射线进入 Grid 的 t 值, 从进入点开始遍历
///   - 射线完全在 Grid 外: 直接返回 false (no-hit)
/// </summary>
[MethodImpl(MethodImplOptions.AggressiveInlining)]
public static GridRayTraverser InitDDA(
    FVector2 origin, FVector2 direction, FP maxFraction,
    FP worldMinX, FP worldMinY, FP cellSizeFP,
    int gridW, int gridH)
{
    var t = new GridRayTraverser();
    t.GridW = gridW;
    t.GridH = gridH;
    t.TEnd = maxFraction;

    // ① 射线起点 → Cell 坐标 (Floor 语义: 边界上归属当前 Cell)
    FP localX = origin.X - worldMinX;
    FP localY = origin.Y - worldMinY;
    t.CellX = FP.FloorToInt(localX / cellSizeFP);
    t.CellY = FP.FloorToInt(localY / cellSizeFP);

    // ② 步进方向
    t.StepX = (direction.X.RawValue > 0) ? 1 : (direction.X.RawValue < 0) ? -1 : 0;
    t.StepY = (direction.Y.RawValue > 0) ? 1 : (direction.Y.RawValue < 0) ? -1 : 0;

    // ③ TDelta: 穿越一个完整 Cell 所需的 t 增量
    //    TDelta = CellSize / |direction| (分量)
    //    平行时: TDelta = FP.MaxValue (永不跨越)
    if (t.StepX != 0)
    {
        t.TDeltaX = cellSizeFP / FMath.Abs(direction.X);
        // TMaxX: 到下一个 X 边界的 t
        FP nextBoundaryX = (t.StepX > 0)
            ? (FP.FromInt(t.CellX + 1) * cellSizeFP + worldMinX)
            : (FP.FromInt(t.CellX) * cellSizeFP + worldMinX);
        t.TMaxX = (nextBoundaryX - origin.X) / direction.X;
    }
    else
    {
        t.TDeltaX = FP.MaxValue;
        t.TMaxX = FP.MaxValue;
    }

    if (t.StepY != 0)
    {
        t.TDeltaY = cellSizeFP / FMath.Abs(direction.Y);
        FP nextBoundaryY = (t.StepY > 0)
            ? (FP.FromInt(t.CellY + 1) * cellSizeFP + worldMinY)
            : (FP.FromInt(t.CellY) * cellSizeFP + worldMinY);
        t.TMaxY = (nextBoundaryY - origin.Y) / direction.Y;
    }
    else
    {
        t.TDeltaY = FP.MaxValue;
        t.TMaxY = FP.MaxValue;
    }

    // ④ 世界边界 Clamping: 起点在 Grid 外则前进到进入 Grid 的 t
    // (详见 §5.4 世界边界处理)

    return t;
}

/// <summary>
/// DDA 步进到下一个 Cell。
/// 选择 TMaxX 和 TMaxY 中较小的方向步进 (射线先到达的 Cell 边界)。
/// 返回 false 表示已超出 Grid 或超过 TEnd。
/// </summary>
[MethodImpl(MethodImplOptions.AggressiveInlining)]
public static bool StepDDA(ref GridRayTraverser t)
{
    FP tCurrent;
    if (t.TMaxX.RawValue < t.TMaxY.RawValue)
    {
        tCurrent = t.TMaxX;
        t.CellX += t.StepX;
        t.TMaxX += t.TDeltaX;
    }
    else
    {
        tCurrent = t.TMaxY;
        t.CellY += t.StepY;
        t.TMaxY += t.TDeltaY;
    }

    // 越界检查
    if (t.CellX < 0 || t.CellX >= t.GridW) return false;
    if (t.CellY < 0 || t.CellY >= t.GridH) return false;
    if (tCurrent.RawValue > t.TEnd.RawValue) return false;

    return true;
}
```

### 5.4 世界边界处理

```
射线起点在 Grid 外:
  ① 计算射线与 Grid AABB 的交点 t_enter
  ② 若 t_enter > maxFraction → 射线完全不经过 Grid → 返回 no-hit
  ③ 否则: 将起点前移到 t_enter 处, 重新计算 CellX/CellY/TMax

射线终点在 Grid 外:
  → DDA 步进中 CellX/CellY 越界时自动停止

射线完全在 Grid 外:
  → InitDDA 中检测: 起点超限 且 射线与 Grid AABB 无交点 → 返回 no-hit
```

### 5.5 RayCast 完整流程

```csharp
/// <summary>
/// RayCast 完整实现。
/// </summary>
public bool RayCast(FVector2 origin, FVector2 direction, FP maxFraction,
                    FixedQueryFilter filter, out RayCastResult output)
{
    output = default;

    // ① 零向量检查
    if (direction.X.RawValue == 0 && direction.Y.RawValue == 0) return false;

    // ② 初始化 DDA
    var dda = InitDDA(origin, direction, maxFraction,
                      Settings.WorldMinX, Settings.WorldMinY, Settings.CellSizeFP,
                      BVH.GridW, BVH.GridH);

    // 起点在 Grid 外且射线不经过 Grid → 无命中
    if (dda.CellX < 0 || dda.CellX >= dda.GridW ||
        dda.CellY < 0 || dda.CellY >= dda.GridH)
    {
        // 尝试前移到 Grid 入口 (参见 §5.4)
        if (!ClampRayToGrid(ref dda, origin, direction)) return false;
    }

    // ③ 去重集合 Reset
    SeenSet.Reset();

    // ④ 最佳命中追踪
    FP bestFraction = maxFraction;
    bool hasHit = false;

    // ⑤ 射线输入 (per-shape 精确测试复用)
    var rayInput = new RayCastInput
    {
        Origin = origin,
        Translation = direction,
        MaxFraction = bestFraction
    };

    // ⑥ DDA 遍历
    do
    {
        int cellIdx = dda.CellY * dda.GridW + dda.CellX;

        // 查询 StaticTree
        QueryBVHTreeForRay(BVH.StaticTrees + cellIdx,
            ref rayInput, filter, ref bestFraction, ref output, ref hasHit);

        // 查询 DynamicTree
        QueryBVHTreeForRay(BVH.DynamicTrees + cellIdx,
            ref rayInput, filter, ref bestFraction, ref output, ref hasHit);

        // early-out: 更新 DDA 终止参数
        dda.TEnd = bestFraction;

    } while (StepDDA(ref dda));

    return hasHit;
}
```

### 5.6 per-Cell BVH RayCast 回调

```csharp
/// <summary>
/// 对单棵 BVH 树执行射线查询。
/// 树遍历回调中: AABB 粗筛 → 去重 → Filter → 精确几何测试 → 更新最近命中。
/// </summary>
private void QueryBVHTreeForRay(
    NativeDynamicTree* tree,
    ref RayCastInput rayInput,
    FixedQueryFilter filter,
    ref FP bestFraction,
    ref RayCastResult output,
    ref bool hasHit)
{
    // tree.RayCast 遍历 BVH, 对每个 FatAABB 与射线重叠的 proxy 回调:
    //
    //   ProxyData (64-bit) → 解码 PackedShapeId
    //   EntityStore lookup → EntityIndex + SlotIndex
    //
    //   去重: if (!SeenSet.TryMark(entityIndex)) → 跳过 (跨 Cell 重复)
    //
    //   过滤: 读 Companion ShapeBP.CategoryBits / MaskBits
    //          CollisionFilterFunc.ShouldQueryHit(filter, shapeCat, shapeMask)
    //          if (!pass) → 跳过
    //
    //   Sensor 检查: if (ShapeBP.Flags & Sensor) → 视查询需求跳过或包含
    //
    //   精确几何测试:
    //     读 Body Chunk PhysTransform → Transform
    //     读 Body Chunk *Geo_N → 类型化几何 (Circle/Capsule/Polygon/Segment)
    //     GeometryFunc.RayCastXxx(rayInput, geometry) → CastOutput
    //     if (castOutput.Hit && castOutput.Fraction < bestFraction):
    //         bestFraction = castOutput.Fraction
    //         rayInput.MaxFraction = bestFraction  ← 收缩后续测试范围
    //         output = { ShapeHandle, Point, Normal, Fraction }
    //         hasHit = true
}
```

### 5.7 early-out 优化

```
RayCast 核心优化: maxFraction 逐步收缩

原理:
  每找到一个更近的命中, bestFraction 减小。
  ① DDA 步进中: dda.TEnd = bestFraction → 后续 Cell 若 tCurrent > TEnd 立即停止
  ② 同 Cell 内 BVH 遍历中: rayInput.MaxFraction = bestFraction → 树遍历跳过更远的分支
  ③ 几何测试中: castOutput.Fraction < bestFraction → 更新

效果:
  典型场景: 100m 射线在第 2 个 Cell 命中, 后续 ~11 个 Cell 全部跳过。
  平均代价远低于最坏情况。
```

### 5.8 性能估算

| 场景 | 典型耗时 | 备注 |
|------|---------|------|
| 短射线 (1m, 1 Cell) | ~0.04μs | 1 Cell × 2 trees × ~6 AABB test |
| 中射线 (10m, ~3 Cells) | ~0.3μs | 含 early-out |
| 长射线 (100m, ~13 Cells) | ~1.0μs | 无命中最坏情况; 有 early-out 时 ~0.2-0.5μs |
| 精确几何测试 | ~0.01-0.05μs/shape | Circle 最快, Polygon 最慢 |

---

## 6. OverlapAABB (区域重叠查询)

### 6.1 API 签名

```csharp
/// <summary>
/// AABB 区域重叠查询。返回所有与 queryAABB 重叠的 Shape。
/// 
/// 算法:
///   ① 计算 queryAABB 覆盖的 Cell 范围 [minCX..maxCX] × [minCY..maxCY]
///   ② 对每个 Cell: StaticTree + DynamicTree BVH overlap query
///   ③ 每命中: 去重 → Filter → 精确 AABB 测试 (可选, FatAABB 已足够严格时跳过) → 追加结果
///   ④ 达到 maxResults → 提前停止
/// </summary>
/// <param name="aabb">查询 AABB (世界坐标)</param>
/// <param name="filter">查询过滤器</param>
/// <param name="results">结果列表 (NativeList, 调用方预分配, 查询结果追加)</param>
/// <param name="maxResults">最大结果数 (0 = 无限制)</param>
public void OverlapAABB(
    AABB aabb,
    FixedQueryFilter filter,
    NativeList<ShapeHandle> results,
    int maxResults = 0);
```

### 6.2 完整流程

```csharp
/// <summary>
/// OverlapAABB 完整实现。不使用 DDA, 直接计算 AABB 覆盖的 Cell 矩形范围。
/// </summary>
public void OverlapAABB(AABB aabb, FixedQueryFilter filter,
                        NativeList<ShapeHandle> results, int maxResults)
{
    // ① 计算覆盖的 Cell 范围
    BVH.GetCellRange(aabb.MinX_Q16, aabb.MinY_Q16, aabb.MaxX_Q16, aabb.MaxY_Q16,
                     out int minCX, out int maxCX, out int minCY, out int maxCY);

    // Clamp 到 Grid 范围
    minCX = math.max(minCX, 0);
    maxCX = math.min(maxCX, BVH.GridW - 1);
    minCY = math.max(minCY, 0);
    maxCY = math.min(maxCY, BVH.GridH - 1);

    if (minCX > maxCX || minCY > maxCY) return; // AABB 完全在 Grid 外

    // ② 去重集合 Reset
    SeenSet.Reset();

    // ③ 遍历 Cell 范围
    for (int cy = minCY; cy <= maxCY; cy++)
    {
        for (int cx = minCX; cx <= maxCX; cx++)
        {
            int cellIdx = cy * BVH.GridW + cx;

            // 查询 StaticTree
            QueryBVHTreeForOverlap(BVH.StaticTrees + cellIdx,
                aabb, filter, results, maxResults);

            // 查询 DynamicTree
            QueryBVHTreeForOverlap(BVH.DynamicTrees + cellIdx,
                aabb, filter, results, maxResults);

            // early-out: 达到 maxResults
            if (maxResults > 0 && results.Length >= maxResults) return;
        }
    }
}
```

### 6.3 per-Cell BVH Overlap 回调

```csharp
/// <summary>
/// 对单棵 BVH 树执行 AABB 重叠查询。
/// </summary>
private void QueryBVHTreeForOverlap(
    NativeDynamicTree* tree,
    AABB queryAABB,
    FixedQueryFilter filter,
    NativeList<ShapeHandle> results,
    int maxResults)
{
    // tree.Query(queryAABB) 遍历 BVH, 对每个 FatAABB 与 queryAABB 重叠的 proxy 回调:
    //
    //   ProxyData → PackedShapeId → EntityIndex + SlotIndex
    //
    //   去重: if (!SeenSet.TryMark(entityIndex)) → 跳过
    //
    //   过滤: CollisionFilterFunc.ShouldQueryHit(filter, shapeCat, shapeMask)
    //
    //   注: FatAABB 重叠 ≈ 精确 AABB 重叠 (膨胀量 < CellSize),
    //       对于 OverlapAABB 查询通常无需额外精确 AABB 测试。
    //       如需更精确, 可读 Shape 几何计算精确 WorldAABB 再比较。
    //
    //   追加: results.Add(ShapeHandle)
    //   early-out: if (maxResults > 0 && results.Length >= maxResults) → 停止遍历
}
```

### 6.4 性能估算

| 场景 | 典型耗时 | 备注 |
|------|---------|------|
| 小区域 (1 Cell) | ~0.07μs | 1 Cell × 2 trees |
| 中区域 (9 Cells) | ~0.5μs | 3×3 Cell 范围 |
| 大区域 (25 Cells) | ~1.4μs | 5×5 Cell 范围 |

---

## 7. OverlapPoint (点包含查询)

### 7.1 API 签名

```csharp
/// <summary>
/// 点包含查询。返回所有包含指定点的 Shape。
/// 
/// 算法:
///   ① 点 → Cell 坐标 (单个 Cell)
///   ② StaticTree + DynamicTree BVH point query (点展开为零面积 AABB)
///   ③ 每命中: 去重 → Filter → 精确点包含测试 (GeometryFunc.PointInXxx) → 追加结果
/// </summary>
/// <param name="point">查询点 (世界坐标)</param>
/// <param name="filter">查询过滤器</param>
/// <param name="results">结果列表</param>
/// <param name="maxResults">最大结果数 (0 = 无限制)</param>
public void OverlapPoint(
    FVector2 point,
    FixedQueryFilter filter,
    NativeList<ShapeHandle> results,
    int maxResults = 0);
```

### 7.2 完整流程

```csharp
/// <summary>
/// OverlapPoint 完整实现。
/// 
/// 特殊点: 由于 FatAABB 膨胀, 点查询会命中"附近"的 proxy,
/// 因此必须做精确几何测试 (GeometryFunc.PointInXxx) 排除假阳性。
/// 
/// Cell 范围: 点仅属于 1 个 Cell, 但 FatAABB 膨胀可能使邻 Cell 的 Shape 覆盖该点。
/// 解决方案: 查询点所在 Cell + 8 邻 Cell (3×3), 保证零漏报。
/// 或者: 将点展开为膨胀量大小的 AABB, 委托给 OverlapAABB, 然后精确测试过滤。
/// </summary>
public void OverlapPoint(FVector2 point, FixedQueryFilter filter,
                         NativeList<ShapeHandle> results, int maxResults)
{
    // 将点展开为 tiny AABB (半径 = FatAABB 膨胀量, 保证覆盖所有可能包含该点的 proxy)
    FP margin = Settings.FatAABBMargin;
    var pointAABB = new AABB(point.X - margin, point.Y - margin,
                             point.X + margin, point.Y + margin);

    SeenSet.Reset();

    BVH.GetCellRange(pointAABB, out int minCX, out int maxCX, out int minCY, out int maxCY);
    minCX = math.max(minCX, 0);
    maxCX = math.min(maxCX, BVH.GridW - 1);
    minCY = math.max(minCY, 0);
    maxCY = math.min(maxCY, BVH.GridH - 1);

    for (int cy = minCY; cy <= maxCY; cy++)
    {
        for (int cx = minCX; cx <= maxCX; cx++)
        {
            int cellIdx = cy * BVH.GridW + cx;

            QueryBVHTreeForPoint(BVH.StaticTrees + cellIdx,
                point, pointAABB, filter, results, maxResults);
            QueryBVHTreeForPoint(BVH.DynamicTrees + cellIdx,
                point, pointAABB, filter, results, maxResults);

            if (maxResults > 0 && results.Length >= maxResults) return;
        }
    }
}
```

### 7.3 精确点包含测试

```
per-proxy 回调:
  去重 + Filter 后:
  读 Body PhysTransform → Transform
  读 Body *Geo_N → ShapeType
  switch (shapeType):
    Circle:  GeometryFunc.PointInCircle(point, circle, transform)
    Capsule: GeometryFunc.PointInCapsule(point, capsule, transform)
    Polygon: GeometryFunc.PointInPolygon(point, polygon, transform)
    Segment: false (线段无面积, 不包含点)
  if (contains) → results.Add(ShapeHandle)
```

---

## 8. ShapeCast (形状投射)

### 8.1 API 签名

```csharp
/// <summary>
/// 形状投射。将指定形状从起点沿方向移动, 检测首次碰撞。
/// 
/// 算法:
///   ① 计算 swept AABB (起始 AABB ∪ 终止 AABB)
///   ② swept AABB 覆盖的 Cell 范围 → 逐 Cell 查询双树
///   ③ 每命中: 去重 → Filter → GJK ShapeCast (DistanceFunc.ShapeCast) → 更新最近命中
/// 
/// 注: ShapeCast 不使用 Grid DDA, 因为投射形状有体积 (非零宽度)。
/// 使用 swept AABB + Cell 范围遍历更准确且实现更简单。
/// </summary>
/// <param name="input">投射输入 (起始形状、起始 Transform、平移向量)</param>
/// <param name="filter">查询过滤器</param>
/// <param name="output">命中结果</param>
/// <returns>true 表示命中</returns>
public bool ShapeCast(
    in ShapeCastInput input,
    FixedQueryFilter filter,
    out ShapeCastResult output);
```

### 8.2 ShapeCastInput / ShapeCastResult 结构

```csharp
/// <summary>
/// ShapeCast 输入。描述要投射的形状及其运动。
/// </summary>
public struct ShapeCastInput
{
    /// <summary>投射形状的几何 (Circle/Capsule/Polygon)</summary>
    public UnionShape Shape;

    /// <summary>投射形状的类型</summary>
    public ShapeType ShapeType;

    /// <summary>投射形状的起始 Transform</summary>
    public Transform StartTransform;

    /// <summary>平移向量 (投射方向和距离)</summary>
    public FVector2 Translation;

    /// <summary>最大 fraction [0, 1]</summary>
    public FP MaxFraction;
}

/// <summary>
/// ShapeCast 结果。
/// </summary>
public struct ShapeCastResult
{
    /// <summary>命中的 Shape 句柄</summary>
    public ShapeHandle Shape;

    /// <summary>碰撞点 (世界坐标)</summary>
    public FVector2 Point;

    /// <summary>碰撞法线</summary>
    public FVector2 Normal;

    /// <summary>距离参数 [0, MaxFraction]</summary>
    public FP Fraction;
}
```

### 8.3 完整流程

```csharp
/// <summary>
/// ShapeCast 完整实现。
/// </summary>
public bool ShapeCast(in ShapeCastInput input, FixedQueryFilter filter,
                      out ShapeCastResult output)
{
    output = default;

    // ① 计算起始 AABB 和终止 AABB
    AABB startAABB = GeometryFunc.ComputeAABB(input.Shape, input.ShapeType, input.StartTransform);
    Transform endTransform = input.StartTransform;
    endTransform.Position += input.Translation * input.MaxFraction;
    AABB endAABB = GeometryFunc.ComputeAABB(input.Shape, input.ShapeType, endTransform);

    // ② swept AABB = 两者的并集
    AABB sweptAABB = AABB.Union(startAABB, endAABB);

    // ③ Cell 范围
    BVH.GetCellRange(sweptAABB, out int minCX, out int maxCX, out int minCY, out int maxCY);
    minCX = math.max(minCX, 0);
    maxCX = math.min(maxCX, BVH.GridW - 1);
    minCY = math.max(minCY, 0);
    maxCY = math.min(maxCY, BVH.GridH - 1);

    if (minCX > maxCX || minCY > maxCY) return false;

    SeenSet.Reset();

    FP bestFraction = input.MaxFraction;
    bool hasHit = false;

    // ④ 遍历 Cell 范围
    for (int cy = minCY; cy <= maxCY; cy++)
    {
        for (int cx = minCX; cx <= maxCX; cx++)
        {
            int cellIdx = cy * BVH.GridW + cx;

            QueryBVHTreeForShapeCast(BVH.StaticTrees + cellIdx,
                input, sweptAABB, filter, ref bestFraction, ref output, ref hasHit);
            QueryBVHTreeForShapeCast(BVH.DynamicTrees + cellIdx,
                input, sweptAABB, filter, ref bestFraction, ref output, ref hasHit);
        }
    }

    return hasHit;
}
```

### 8.4 精确 ShapeCast 测试

```
per-proxy 回调:
  去重 + Filter 后:
  读目标 Shape 几何 + Transform
  构建 ShapeCastPairInput:
    proxyA = DistanceProxy.Make(input.Shape, input.ShapeType)
    proxyB = DistanceProxy.Make(targetShape, targetShapeType)
    transformA = input.StartTransform
    transformB = targetTransform
    translationA = input.Translation
    translationB = FVector2.Zero (目标静止)
    maxFraction = bestFraction
  
  CastOutput result = DistanceFunc.ShapeCast(pairInput)
  if (result.Hit && result.Fraction < bestFraction):
      bestFraction = result.Fraction
      output = { ShapeHandle, Point, Normal, Fraction }
      hasHit = true
```

### 8.5 性能估算

| 场景 | 典型耗时 | 备注 |
|------|---------|------|
| 小形状短投射 (1m, 1-2 Cells) | ~0.1μs | 含 GJK |
| 中形状中投射 (10m, ~6 Cells) | ~0.5-1.0μs | GJK per candidate |
| 大形状长投射 (50m, ~20 Cells) | ~2-5μs | 依赖候选数量 |

---

## 9. 批量查询 Job 化

### 9.1 BatchRayCast

```csharp
/// <summary>
/// 批量射线检测。Burst IJobParallelFor, 每条射线独立并行。
/// 适用于 AI 感知 (100+ 敌人各发射感知射线)、弹幕系统等。
/// 
/// 每条射线完全独立 (只读 per-Cell BVH), 天然可并行, 零同步。
/// 每 worker 线程拥有独立的 QuerySeenSet (per-thread 预分配)。
/// </summary>
public JobHandle ScheduleBatchRayCast(
    NativeArray<BatchRayCastInput> inputs,
    NativeArray<RayCastResult> outputs,
    FixedQueryFilter filter,
    JobHandle dependency);

/// <summary>
/// 批量射线输入。
/// </summary>
public struct BatchRayCastInput
{
    /// <summary>射线起点</summary>
    public FVector2 Origin;

    /// <summary>射线方向</summary>
    public FVector2 Direction;

    /// <summary>最大距离参数</summary>
    public FP MaxFraction;
}
```

### 9.2 BatchOverlapAABB

```csharp
/// <summary>
/// 批量 AABB 重叠查询。每查询独立并行, 结果写入 per-query 段。
/// </summary>
public JobHandle ScheduleBatchOverlapAABB(
    NativeArray<AABB> queryAABBs,
    NativeArray<FixedQueryFilter> filters,
    NativeArray<BatchOverlapResult> outputs,
    int maxResultsPerQuery,
    JobHandle dependency);

/// <summary>
/// 批量重叠结果。使用 offset+count 索引共享结果数组。
/// </summary>
public struct BatchOverlapResult
{
    /// <summary>结果在共享数组中的起始偏移</summary>
    public int Offset;

    /// <summary>结果数量</summary>
    public int Count;
}
```

### 9.3 Job 实现要点

```
BatchRayCastJob (IJobParallelFor):
  ① 每 worker 线程持有独立的 QuerySeenSet (per-thread)
  ② Execute(int index):
     读 inputs[index] → 调用内部 RayCast 逻辑
     写 outputs[index]
  ③ 所有线程只读 BVH, 无写入, 零竞争

per-thread QuerySeenSet 分配策略:
  - PhysicsWorld 预分配 workerCount 个 QuerySeenSet
  - BatchJob 中通过 ThreadIndex 获取对应 SeenSet
  - 每 Execute 前 Reset (memclear ~0.5μs)
```

### 9.4 批量查询性能

| 场景 | 单线程 | 8 核并行 | 备注 |
|------|--------|---------|------|
| 100 条短射线 | ~4μs | ~0.6μs | AI 感知 |
| 1000 条短射线 | ~40μs | ~6μs | 弹幕系统 |
| 100 条长射线 | ~100μs | ~15μs | 视线检测 |

---

## 10. 线程安全与调用约束

### 10.1 调用约束

```
WorldQuery 公共 API 的调用约束:

  ✓ Step() 返回后 → 下帧 Step() 之前: 安全
  ✗ Step() 执行中 (管线并行运行时): 不安全 (BVH 正在修改)

  ✓ 主线程单线程调用 (RayCast / OverlapAABB / OverlapPoint / ShapeCast): 安全
  ✓ 批量查询 Job (ScheduleBatch*): 安全 (只读 BVH)
  ✗ 主线程 WorldQuery + 同时创建/销毁 Body/Shape: 不安全 (CreateBody 修改 ECS 数据)

规则: WorldQuery 与修改物理世界的操作 (Create/Destroy Body/Shape/Joint) 互斥。
      在用户代码中: 先做完所有查询, 再做修改; 或先做修改, 再做查询。
```

### 10.2 批量 Job 与主线程查询不能同时进行

```
BatchRayCast Job 和主线程 RayCast 共享 QuerySeenSet 资源。
  → 同时调用会导致去重集合数据竞争。
  → 规则: 批量 Job 完成 (Complete) 后才能调用主线程查询, 或反之。
```

---

## 11. 与旧实现 (FixedBox2DV3) 的差异

| 方面 | 旧 (FixedBox2DV3 World.cs) | 新 (WorldQuery.cs) |
|------|---------------------------|-------------------|
| BVH 结构 | 3 棵 Global DynamicTree | Grid + per-Cell 双树 |
| 遍历方式 | 全局树 O(log N) | Grid DDA + per-Cell O(log D), D << N |
| 过滤 | managed QueryFilter + GC | 值类型 FixedQueryFilter, 零 GC |
| 回调 | managed delegate + object context | Burst FunctionPointer / 内联 |
| 去重 | 无需 (全局树每 Shape 仅一个 proxy) | NativeBitArray (多 Cell 多 proxy) |
| 批量查询 | 不支持 | BatchRayCast/BatchOverlapAABB Job |
| Burst | 不支持 | 全链路 `[BurstCompile]` |
| 确定性 | FP 但有 managed 代码路径 | 全链路 FP + 纯 unmanaged |

---

## 12. 目标文件与代码规模

| 文件 | 估算行数 | 内容 |
|------|---------|------|
| `Core/WorldQuery.cs` | ~500 行 | GridRayTraverser + 4 个查询实现 + 回调逻辑 |
| `Core/WorldQueryBatch.cs` | ~200 行 | BatchRayCastJob + BatchOverlapAABBJob |
| `Core/QuerySeenSet.cs` | ~60 行 | NativeBitArray 去重 |

总计: ~760 行

---

## 13. 复用策略

| 来源 | 复用内容 | 改动 |
|------|---------|------|
| `FixedBox2DV3/Dynamics/World.cs` WorldQueryContext | 回调结构、遍历逻辑骨架 | 全部重写为 unmanaged + Grid DDA |
| `FixedBox2DV3/Collision/Geometry.cs` | RayCast/PointIn/ShapeCast 几何函数 | 已移植到 GeometryFunc.cs |
| `FixedBox2DV3/Collision/DynamicTree.cs` | BVH 树遍历 API (RayCast/Query) | 已移植到 NativeDynamicTree |

---

## 14. 接口契约

### 14.1 对 PerCellBVH 的要求

- BVH proxy 存储 FatAABB + 64-bit ProxyData (PackedShapeId + AnchorCell)
- `NativeDynamicTree.RayCast(ray, callback)` 遍历接口
- `NativeDynamicTree.Query(aabb, callback)` 遍历接口
- BVHRefit (#11) 必须在 Step 内完成, 保证帧间查询使用最新 FatAABB

### 14.2 对 EntityStore 的要求

- `PackedShapeId → EntityIndex + SlotIndex` 解码
- O(1) 查找

### 14.3 对 GeometryFunc 的要求

- `RayCastCircle/Capsule/Segment/Polygon(in RayCastInput, in Geo)` → `CastOutput`
- `PointInCircle/Capsule/Polygon(point, geo, transform)` → `bool`
- `ShapeCastCircle/Capsule/Segment/Polygon(in ShapeCastInput, in Geo, in Transform)` → `CastOutput`

### 14.4 对 CollisionFilterFunc 的要求

- `ShouldQueryHit(FixedQueryFilter, uint shapeCat, uint shapeMask)` → `bool`
