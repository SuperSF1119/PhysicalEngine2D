# SimdGatherHelpers (SIMD Gather 辅助函数)

> 所属模块: [M02 PolygonCollision](../Module_02_PolygonCollision.md)  
> 目标文件: `Collision/SimdGatherHelpers.cs`  
> 特性: `[BurstCompile]` 静态类, 全方法 `[AggressiveInlining]`  
> 调用者: [NarrowPhaseJob](NarrowPhaseJob.md) (ShouldCollideFullBatch4, ClassifySensor4, MaterialMixBatch4), [ManifoldBatch](ManifoldBatch.md) (CollideCirclesBatch4)

## 职责

提供 NarrowPhase SIMD 4-wide 批处理所需的全部 Gather 辅助函数。将 CellNarrowBuffer 中 SoA 布局的标量数据按索引收集到 int4/uint4/FPW4 等 SIMD 寄存器类型中。

---

## 平台差异

| 平台 | 硬件 Gather 支持 | 实现方式 |
|------|------------------|---------|
| x86 AVX2 | `_mm256_i32gather_epi32` (int32), `_mm256_i64gather_epi64` (int64) | Burst 可能自动向量化, 但不保证 |
| x86 SSE4 | 无硬件 gather | 4 次标量 load + pack |
| ARM NEON | 无硬件 gather | 4 次标量 load + pack |
| Scalar fallback | — | 4 次标量 load + 构造 int4/FPW4 |

**设计选择**: 全部使用 **标量 load + pack** 实现, 保证跨平台一致性。Burst 编译器可能在 AVX2 目标上自动替换为硬件 gather, 但不依赖此优化。

每次 gather 的开销: ~4 cycles (4 次 L1 load, 流水线重叠)。对比 SIMD 批量运算节省 (~8-20 cycles/4对), gather 开销可接受。

---

## 函数清单

### 基础类型 Gather

```csharp
/// <summary>
/// 从 int* 数组中按 4 个索引 gather 为 int4。
/// 用于: BodyIndices, OrigPackedShapeIds。
/// </summary>
[BurstCompile]
public static class SimdGatherHelpers
{
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static int4 GatherInt4(int* array, int4 indices)
    {
        return new int4(
            array[indices.x],
            array[indices.y],
            array[indices.z],
            array[indices.w]);
    }

    /// <summary>
    /// 从 uint* 数组中按 4 个索引 gather 为 uint4。
    /// 用于: FilterCategory, FilterMask。
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static uint4 GatherUint4(uint* array, int4 indices)
    {
        return new uint4(
            array[indices.x],
            array[indices.y],
            array[indices.z],
            array[indices.w]);
    }

    /// <summary>
    /// 从 short* 数组中按 4 个索引 gather, 提升为 int4。
    /// 用于: FilterGroup (short → int 以便 SIMD 比较)。
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static int4 GatherShort4AsInt(short* array, int4 indices)
    {
        return new int4(
            (int)array[indices.x],
            (int)array[indices.y],
            (int)array[indices.z],
            (int)array[indices.w]);
    }

    /// <summary>
    /// 从 byte* 数组中按 4 个索引 gather, 提升为 int4。
    /// 用于: ShapeTypes (byte → int 以便 SIMD 比较), ShapeFlags。
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static int4 GatherByte4AsInt(byte* array, int4 indices)
    {
        return new int4(
            (int)array[indices.x],
            (int)array[indices.y],
            (int)array[indices.z],
            (int)array[indices.w]);
    }

    /// <summary>
    /// 从 long* 数组中按 4 个索引 gather 为 FPW4 (4-wide Q31.32 定点数)。
    /// 用于: TransformPosX/PosY/RotC/RotS, MaterialFriction/Restitution。
    /// FPW4 构造函数接收 4 个 long (FP.RawValue)。
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static FPW4 GatherFPW4(long* array, int4 indices)
    {
        return new FPW4(
            array[indices.x],
            array[indices.y],
            array[indices.z],
            array[indices.w]);
    }
}
```

### 候选对索引 Gather (处理尾部)

```csharp
/// <summary>
/// 从 ushort* 候选对数组中连续加载最多 4 个索引, 提升为 int4。
/// 处理尾部不足 4 个的情况: 无效 lane 填充 0 (安全索引, 由 alive mask 屏蔽)。
/// 用于: DDPairA/DDPairB, DSPairA/DSPairB。
///
/// 注意: 填充 0 而非 -1, 因为后续 gather 会用这些索引访问 SoA 数组,
/// 索引 0 始终是有效的 buffer 位置 (UniqueCount >= 1 时)。
/// alive mask 确保无效 lane 的计算结果被丢弃。
/// </summary>
[MethodImpl(MethodImplOptions.AggressiveInlining)]
public static int4 GatherUshort4AsInt(ushort* array, int count)
{
    return new int4(
        count > 0 ? (int)array[0] : 0,
        count > 1 ? (int)array[1] : 0,
        count > 2 ? (int)array[2] : 0,
        count > 3 ? (int)array[3] : 0);
}
```

### Circle 几何 Gather (CollideCirclesBatch4 专用)

```csharp
/// <summary>
/// 从 GeometryBlobs 中 gather 4 个 Circle 的几何数据 (center + radius)。
/// CircleGeo_N 内存布局: { centerX: long (8B), centerY: long (8B), radius: long (8B), pad: long (8B) } = 32B。
/// 每个 Circle 在 GeometryBlobs 中的偏移 = idx * maxGeoSize。
///
/// 输出 3 个 FPW4: localCenterX, localCenterY, radius (各含 4 lane 的 FP.RawValue)。
///
/// 性能: 12 次标量 load (4 circles × 3 fields) + 3 次 FPW4 构造 ≈ 16 cycles。
/// 相比逐对标量 (4 × geometry cast ~0 cycles + 4 × field access ~8 cycles = ~8 cycles),
/// gather 多 ~8 cycles, 但后续 FPW4 向量化距离计算节省 ~40 cycles。
/// </summary>
[MethodImpl(MethodImplOptions.AggressiveInlining)]
public static void GatherCircleGeo4(
    byte* geometryBlobs, int4 indices, int maxGeoSize,
    out FPW4 localCenterX, out FPW4 localCenterY, out FPW4 radius)
{
    // 4 个 Circle 的起始地址 (byte* + idx * maxGeoSize)
    long* geo0 = (long*)(geometryBlobs + indices.x * maxGeoSize);
    long* geo1 = (long*)(geometryBlobs + indices.y * maxGeoSize);
    long* geo2 = (long*)(geometryBlobs + indices.z * maxGeoSize);
    long* geo3 = (long*)(geometryBlobs + indices.w * maxGeoSize);

    // CircleGeo_N layout: [0]=centerX, [1]=centerY, [2]=radius, [3]=pad
    localCenterX = new FPW4(geo0[0], geo1[0], geo2[0], geo3[0]);
    localCenterY = new FPW4(geo0[1], geo1[1], geo2[1], geo3[1]);
    radius       = new FPW4(geo0[2], geo1[2], geo2[2], geo3[2]);
}
```

---

## 性能分析

| Gather 函数 | 数据类型 | load 次数 | 预估 cycles | 用于 |
|------------|---------|----------|------------|------|
| GatherInt4 | int* → int4 | 4 | ~4 | BodyIndices, OrigPackedShapeIds |
| GatherUint4 | uint* → uint4 | 4 | ~4 | FilterCategory, FilterMask |
| GatherShort4AsInt | short* → int4 | 4 | ~5 (含 sign extend) | FilterGroup |
| GatherByte4AsInt | byte* → int4 | 4 | ~5 (含 zero extend) | ShapeTypes, ShapeFlags |
| GatherFPW4 | long* → FPW4 | 4 | ~6 (64-bit load) | Transform, Material |
| GatherUshort4AsInt | ushort[N] → int4 | 1-4 | ~5 (含分支) | DDPairA/B, DSPairA/B |
| GatherCircleGeo4 | byte* → 3×FPW4 | 12 | ~16 | Circle 几何 (center+radius) |

### ShouldCollideFullBatch4 总 Gather 开销

```
Filter 4 对:
  GatherShort4AsInt × 2 (groupA, groupB)         = ~10 cycles
  GatherUint4 × 4 (catA, maskA, catB, maskB)     = ~16 cycles
  GatherInt4 × 2 (bodyA, bodyB)                   = ~8 cycles
  NoCollideBodyIds load × 8 (4 对 × 2 方向)       = ~16 cycles (int4 天然 16B 对齐)
  ──────────────────────────────────────────────
  总 Gather: ~50 cycles / 4 对 = ~12.5 cycles/pair

SIMD 运算: ~8 cycles / 4 对 = ~2 cycles/pair
总过滤: ~14.5 cycles/pair (vs 标量 ~20 cycles/pair, −27%)
```

### CollideCirclesBatch4 总 Gather 开销

```
CC 4 对:
  GatherFPW4 × 8 (posXA/YA/rotCA/SA + posXB/YB/rotCB/SB) = ~48 cycles
  GatherCircleGeo4 × 2 (A + B)                              = ~32 cycles
  ──────────────────────────────────────────────
  总 Gather: ~80 cycles / 4 对 = ~20 cycles/pair

SIMD 距离判定 (FPW4 Mul/Add/CmpGt): ~15 cycles / 4 对 = ~4 cycles/pair
标量 Manifold (per touching lane): ~40 cycles/lane × ~50% = ~20 cycles/pair (均摊)
总 CC: ~44 cycles/pair (vs 标量 ~50 cycles/pair, −12%)

注: CC 单独 SIMD 化收益有限 (gather 开销占比大), 但结合过滤 SIMD 化的全链路收益更显著。
```
