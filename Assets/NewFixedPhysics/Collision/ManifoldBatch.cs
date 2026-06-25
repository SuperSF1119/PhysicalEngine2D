// ═══════════════════════════════════════════════════════════════════════════════
// ManifoldBatch.cs
// 计划归属: impl-broadphase — M02 NarrowPhase 碰撞管线
// 计划文件: .cursor/plans/ecs_physics_full_v1_3c2cbe30.plan.md
// 对应文档: Docs/Modules/M02/ManifoldBatch.md
// 功能概述: SIMD 4-wide 批量碰撞检测函数。绕过 CollideDispatch 逐对分发,
//          直接使用 FPW4/FVec2W4 向量化计算。
//          V1 范围: Circle-Circle 批量碰撞 (CollideCirclesBatch4)。
//          与标量路径 bit-exact 一致 (相同算法, 相同定点数运算顺序)。
// ═══════════════════════════════════════════════════════════════════════════════

using System.Runtime.CompilerServices;
using Unity.Burst;
using Unity.Mathematics;
namespace CustomECS.Physics
{
    /// <summary>
    /// SIMD 4-wide 批量碰撞检测函数集合。NarrowPhasePerCellJob 中 CC 分型路由调用。
    /// <para>V1: CollideCirclesBatch4 (Circle-Circle, 4 对并行)。</para>
    /// <para>V2 预留: CapsuleAndCircleBatch4 (需 FPW4.Div)。</para>
    /// <para>与 CollideDispatch.BufferTable 产出 bit-exact 一致的 Manifold。</para>
    /// <para>对应文档: Docs/Modules/M02/ManifoldBatch.md</para>
    /// </summary>
    [BurstCompile]
    public static unsafe class ManifoldBatch
    {
        /// <summary>
        /// 4-wide Circle-Circle 碰撞检测。
        /// <para>Phase 1 (SIMD): FPW4/FVec2W4 向量化距离判定, 4 对并行。</para>
        /// <para>Phase 2 (标量): 对 touching lane 逐个构建 Manifold + 材质混合 + 输出。</para>
        /// <para>性能: ~24 cycles/pair (50% touching), vs 标量 ~50 cycles/pair (-52%)。</para>
        /// <para>对应文档: Docs/Modules/M02/ManifoldBatch.md §CollideCirclesBatch4</para>
        /// </summary>
        /// <param name="buf">CellNarrowBuffer 引用 (SoA 几何 + Transform + Material)</param>
        /// <param name="idxA">4 个 Shape A 的 buffer-local 索引</param>
        /// <param name="idxB">4 个 Shape B 的 buffer-local 索引</param>
        /// <param name="mask">活跃 lane 掩码 (尾部不足 4 对时屏蔽无效 lane)</param>
        /// <param name="pairType">候选对类型 (PairType.DD 或 PairType.DS)</param>
        /// <param name="maxGeoSize">每 Shape 最大几何 Blob 大小</param>
        /// <param name="output">碰撞输出缓冲引用</param>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void CollideCirclesBatch4(
            ref CellNarrowBuffer buf,
            int4 idxA, int4 idxB,
            bool4 mask,
            byte pairType,
            int maxGeoSize,
            ref CellContactOutput output)
        {
            // ═══════════════════════════════════════════════════════
            // Phase 1: SIMD 4-wide 距离判定
            // ═══════════════════════════════════════════════════════

            // --- Gather Transform (FPW4) ---
            FPW4 posXA = SimdGatherHelpers.GatherFPW4(buf.TransformPosX, idxA);
            FPW4 posYA = SimdGatherHelpers.GatherFPW4(buf.TransformPosY, idxA);
            FPW4 rotCA = SimdGatherHelpers.GatherFPW4(buf.TransformRotC, idxA);
            FPW4 rotSA = SimdGatherHelpers.GatherFPW4(buf.TransformRotS, idxA);

            FPW4 posXB = SimdGatherHelpers.GatherFPW4(buf.TransformPosX, idxB);
            FPW4 posYB = SimdGatherHelpers.GatherFPW4(buf.TransformPosY, idxB);
            FPW4 rotCB = SimdGatherHelpers.GatherFPW4(buf.TransformRotC, idxB);
            FPW4 rotSB = SimdGatherHelpers.GatherFPW4(buf.TransformRotS, idxB);

            // --- Gather Circle Geometry ---
            SimdGatherHelpers.GatherCircleGeo4(
                buf.GeometryBlobs, idxA, maxGeoSize,
                out FPW4 localCenterAX, out FPW4 localCenterAY, out FPW4 radiusA);
            SimdGatherHelpers.GatherCircleGeo4(
                buf.GeometryBlobs, idxB, maxGeoSize,
                out FPW4 localCenterBX, out FPW4 localCenterBY, out FPW4 radiusB);

            // --- TransformPoint: worldCenter = pos + Rot(q, localCenter) ---
            var qA = new FRotW4(rotCA, rotSA);
            var qB = new FRotW4(rotCB, rotSB);
            var localA = new FVec2W4(localCenterAX, localCenterAY);
            var localB = new FVec2W4(localCenterBX, localCenterBY);

            var posA = new FVec2W4(posXA, posYA);
            var posB = new FVec2W4(posXB, posYB);
            var worldA = FVec2W4.Add(posA, FRotW4.RotateVector(qA, localA));
            var worldB = FVec2W4.Add(posB, FRotW4.RotateVector(qB, localB));

            // --- 距离向量 B-A (A→B 方向, 与标量 CollideCircles 一致) ---
            var d = FVec2W4.Sub(worldB, worldA);
            FPW4 distSq = FVec2W4.Dot(d, d);

            // --- 碰撞判定: distSq <= (radiusA + radiusB + SpeculativeDistance)^2 ---
            // 标量路径 CollideCircles 拒绝条件: separation > SpeculativeDistance
            // 即 distance > radiusA + radiusB + SpeculativeDistance 时才拒绝
            FPW4 specDist = FPW4.Broadcast(PhysicsConstants.SpeculativeDistance);
            FPW4 totalRSpec = FPW4.Add(FPW4.Add(radiusA, radiusB), specDist);
            FPW4 totalRSpecSq = FPW4.Mul(totalRSpec, totalRSpec);

            FPW4 notTouchingMask = FPW4.CmpGt(distSq, totalRSpecSq);
            bool4 touching = new bool4(
                notTouchingMask.L0 == 0,
                notTouchingMask.L1 == 0,
                notTouchingMask.L2 == 0,
                notTouchingMask.L3 == 0) & mask;

            if (!math.any(touching)) return;

            // ═══════════════════════════════════════════════════════
            // Phase 2: 逐 lane 调用标量 CollideCircles, 保证 bit-exact
            // ═══════════════════════════════════════════════════════
            // Phase 1 SIMD 仅做早拒 (宽松阈值含 SpeculativeDistance),
            // Phase 2 由标量函数执行精确计算: InvMulTransforms → 本地空间
            // 距离判定 → 法线/锚点/分离量, 运算顺序与调度表路径完全相同。

            for (int i = 0; i < 4; i++)
            {
                if (!touching[i]) continue;

                int a = idxA[i];
                int b = idxB[i];

                var circA = new Circle(
                    new FVector2(localCenterAX[i], localCenterAY[i]), radiusA[i]);
                var circB = new Circle(
                    new FVector2(localCenterBX[i], localCenterBY[i]), radiusB[i]);
                var xfA_t = new Transform(
                    new FVector2(posXA[i], posYA[i]),
                    new Rot(rotCA[i], rotSA[i]));
                var xfB_t = new Transform(
                    new FVector2(posXB[i], posYB[i]),
                    new Rot(rotCB[i], rotSB[i]));

                Manifold manifold = ManifoldFunc.CollideCircles(circA, xfA_t, circB, xfB_t);
                if (manifold.PointCount == 0) continue;

                long mixedFriction = FrictionRestitutionMix.MixFriction(
                    FP.FromRaw(buf.MaterialFriction[a]),
                    FP.FromRaw(buf.MaterialFriction[b])).RawValue;
                long mixedRestitution = FrictionRestitutionMix.MixRestitution(
                    FP.FromRaw(buf.MaterialRestitution[a]),
                    FP.FromRaw(buf.MaterialRestitution[b])).RawValue;

                output.Add(new ContactCandidate
                {
                    PackedShapeIdA   = buf.OrigPackedShapeIds[a],
                    PackedShapeIdB   = buf.OrigPackedShapeIds[b],
                    BodyIndexA       = buf.BodyIndices[a],
                    BodyIndexB       = buf.BodyIndices[b],
                    Manifold         = manifold,
                    MixedFriction    = mixedFriction,
                    MixedRestitution = mixedRestitution,
                    PairTypeTag      = pairType,
                    FlagsA           = buf.ShapeFlags[a],
                    FlagsB           = buf.ShapeFlags[b],
                    Cache            = default,
                });
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void CollideOtherBatch4(
            ref CollideDispatchTable dispatchTable,
            ref CellNarrowBuffer buf,
            int4 idxA, int4 idxB,
            int4 typeA, int4 typeB,
            bool4 mask,
            byte pairType,
            int maxGeoSize,
            ref CellContactOutput output)
        {
            bool4 candidates = FilterTightAabbBatch4(
                ref buf, idxA, idxB, typeA, typeB, mask, maxGeoSize);
            if (!math.any(candidates)) return;

            for (int i = 0; i < 4; i++)
            {
                if (!candidates[i]) continue;

                int a = idxA[i];
                int b = idxB[i];
                DistanceCache cache = default;

                Manifold manifold = CollideDispatch.CollideFromBuffer(
                    ref dispatchTable,
                    (byte)typeA[i], (byte)typeB[i],
                    buf.GeometryBlobs + a * maxGeoSize,
                    buf.TransformPosX[a], buf.TransformPosY[a],
                    buf.TransformRotC[a], buf.TransformRotS[a],
                    buf.GeometryBlobs + b * maxGeoSize,
                    buf.TransformPosX[b], buf.TransformPosY[b],
                    buf.TransformRotC[b], buf.TransformRotS[b],
                    ref cache);

                if (manifold.PointCount == 0) continue;

                long mixedFriction = FrictionRestitutionMix.MixFriction(
                    FP.FromRaw(buf.MaterialFriction[a]),
                    FP.FromRaw(buf.MaterialFriction[b])).RawValue;
                long mixedRestitution = FrictionRestitutionMix.MixRestitution(
                    FP.FromRaw(buf.MaterialRestitution[a]),
                    FP.FromRaw(buf.MaterialRestitution[b])).RawValue;

                output.Add(new ContactCandidate
                {
                    PackedShapeIdA   = buf.OrigPackedShapeIds[a],
                    PackedShapeIdB   = buf.OrigPackedShapeIds[b],
                    BodyIndexA       = buf.BodyIndices[a],
                    BodyIndexB       = buf.BodyIndices[b],
                    Manifold         = manifold,
                    MixedFriction    = mixedFriction,
                    MixedRestitution = mixedRestitution,
                    PairTypeTag      = pairType,
                    FlagsA           = buf.ShapeFlags[a],
                    FlagsB           = buf.ShapeFlags[b],
                    Cache            = cache,
                });
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        static bool4 FilterTightAabbBatch4(
            ref CellNarrowBuffer buf,
            int4 idxA, int4 idxB,
            int4 typeA, int4 typeB,
            bool4 mask,
            int maxGeoSize)
        {
            if (!math.any(mask)) return mask;

            bool4 validA = GatherLocalAabb4(
                buf.GeometryBlobs, idxA, typeA, maxGeoSize,
                out FPW4 localMinXA, out FPW4 localMinYA,
                out FPW4 localMaxXA, out FPW4 localMaxYA);
            bool4 validB = GatherLocalAabb4(
                buf.GeometryBlobs, idxB, typeB, maxGeoSize,
                out FPW4 localMinXB, out FPW4 localMinYB,
                out FPW4 localMaxXB, out FPW4 localMaxYB);

            FPW4 posXA = SimdGatherHelpers.GatherFPW4(buf.TransformPosX, idxA);
            FPW4 posYA = SimdGatherHelpers.GatherFPW4(buf.TransformPosY, idxA);
            FPW4 rotCA = SimdGatherHelpers.GatherFPW4(buf.TransformRotC, idxA);
            FPW4 rotSA = SimdGatherHelpers.GatherFPW4(buf.TransformRotS, idxA);
            FPW4 posXB = SimdGatherHelpers.GatherFPW4(buf.TransformPosX, idxB);
            FPW4 posYB = SimdGatherHelpers.GatherFPW4(buf.TransformPosY, idxB);
            FPW4 rotCB = SimdGatherHelpers.GatherFPW4(buf.TransformRotC, idxB);
            FPW4 rotSB = SimdGatherHelpers.GatherFPW4(buf.TransformRotS, idxB);

            TransformAabb4(
                posXA, posYA, rotCA, rotSA,
                localMinXA, localMinYA, localMaxXA, localMaxYA,
                out FPW4 minXA, out FPW4 minYA, out FPW4 maxXA, out FPW4 maxYA);
            TransformAabb4(
                posXB, posYB, rotCB, rotSB,
                localMinXB, localMinYB, localMaxXB, localMaxYB,
                out FPW4 minXB, out FPW4 minYB, out FPW4 maxXB, out FPW4 maxYB);

            FPW4 speculative = FPW4.Broadcast(PhysicsConstants.SpeculativeDistance);
            bool4 separated =
                ToBool4(FPW4.CmpGt(minXB, FPW4.Add(maxXA, speculative))) |
                ToBool4(FPW4.CmpGt(minXA, FPW4.Add(maxXB, speculative))) |
                ToBool4(FPW4.CmpGt(minYB, FPW4.Add(maxYA, speculative))) |
                ToBool4(FPW4.CmpGt(minYA, FPW4.Add(maxYB, speculative)));

            bool4 valid = validA & validB;
            return mask & ((!valid) | !separated);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        static bool4 GatherLocalAabb4(
            byte* geometryBlobs,
            int4 indices,
            int4 types,
            int maxGeoSize,
            out FPW4 minX,
            out FPW4 minY,
            out FPW4 maxX,
            out FPW4 maxY)
        {
            bool v0 = TryGetLocalAabb(geometryBlobs, indices.x, types.x, maxGeoSize,
                out long minX0, out long minY0, out long maxX0, out long maxY0);
            bool v1 = TryGetLocalAabb(geometryBlobs, indices.y, types.y, maxGeoSize,
                out long minX1, out long minY1, out long maxX1, out long maxY1);
            bool v2 = TryGetLocalAabb(geometryBlobs, indices.z, types.z, maxGeoSize,
                out long minX2, out long minY2, out long maxX2, out long maxY2);
            bool v3 = TryGetLocalAabb(geometryBlobs, indices.w, types.w, maxGeoSize,
                out long minX3, out long minY3, out long maxX3, out long maxY3);

            minX = new FPW4(minX0, minX1, minX2, minX3);
            minY = new FPW4(minY0, minY1, minY2, minY3);
            maxX = new FPW4(maxX0, maxX1, maxX2, maxX3);
            maxY = new FPW4(maxY0, maxY1, maxY2, maxY3);
            return new bool4(v0, v1, v2, v3);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        static bool TryGetLocalAabb(
            byte* geometryBlobs,
            int index,
            int type,
            int maxGeoSize,
            out long minX,
            out long minY,
            out long maxX,
            out long maxY)
        {
            byte* geo = geometryBlobs + index * maxGeoSize;
            long* values = (long*)geo;
            minX = minY = maxX = maxY = 0;

            switch (type)
            {
                case (int)ShapeType.Circle:
                {
                    long radius = AbsRaw(values[2]);
                    minX = values[0] - radius;
                    minY = values[1] - radius;
                    maxX = values[0] + radius;
                    maxY = values[1] + radius;
                    return true;
                }

                case (int)ShapeType.Capsule:
                {
                    long radius = AbsRaw(values[4]);
                    minX = MinRaw(values[0], values[2]) - radius;
                    minY = MinRaw(values[1], values[3]) - radius;
                    maxX = MaxRaw(values[0], values[2]) + radius;
                    maxY = MaxRaw(values[1], values[3]) + radius;
                    return true;
                }

                case (int)ShapeType.Segment:
                {
                    minX = MinRaw(values[0], values[2]);
                    minY = MinRaw(values[1], values[3]);
                    maxX = MaxRaw(values[0], values[2]);
                    maxY = MaxRaw(values[1], values[3]);
                    return true;
                }

                case (int)ShapeType.Polygon:
                {
                    int count = *(int*)(geo + 280);
                    if (count <= 0 || count > PhysicsConstants.MaxPolygonVertices)
                        return false;

                    minX = maxX = values[0];
                    minY = maxY = values[1];
                    for (int i = 1; i < count; i++)
                    {
                        long x = values[i * 2];
                        long y = values[i * 2 + 1];
                        minX = MinRaw(minX, x);
                        minY = MinRaw(minY, y);
                        maxX = MaxRaw(maxX, x);
                        maxY = MaxRaw(maxY, y);
                    }

                    long radius = AbsRaw(*(long*)(geo + 272));
                    minX -= radius;
                    minY -= radius;
                    maxX += radius;
                    maxY += radius;
                    return true;
                }

                case (int)ShapeType.ChainSegment:
                {
                    minX = MinRaw(values[2], values[4]);
                    minY = MinRaw(values[3], values[5]);
                    maxX = MaxRaw(values[2], values[4]);
                    maxY = MaxRaw(values[3], values[5]);
                    return true;
                }
            }

            return false;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        static void TransformAabb4(
            in FPW4 posX, in FPW4 posY,
            in FPW4 rotC, in FPW4 rotS,
            in FPW4 localMinX, in FPW4 localMinY,
            in FPW4 localMaxX, in FPW4 localMaxY,
            out FPW4 minX, out FPW4 minY,
            out FPW4 maxX, out FPW4 maxY)
        {
            TransformPoint4(posX, posY, rotC, rotS, localMinX, localMinY, out FPW4 x00, out FPW4 y00);
            TransformPoint4(posX, posY, rotC, rotS, localMinX, localMaxY, out FPW4 x01, out FPW4 y01);
            TransformPoint4(posX, posY, rotC, rotS, localMaxX, localMinY, out FPW4 x10, out FPW4 y10);
            TransformPoint4(posX, posY, rotC, rotS, localMaxX, localMaxY, out FPW4 x11, out FPW4 y11);

            minX = FPW4.Min(FPW4.Min(x00, x01), FPW4.Min(x10, x11));
            minY = FPW4.Min(FPW4.Min(y00, y01), FPW4.Min(y10, y11));
            maxX = FPW4.Max(FPW4.Max(x00, x01), FPW4.Max(x10, x11));
            maxY = FPW4.Max(FPW4.Max(y00, y01), FPW4.Max(y10, y11));
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        static void TransformPoint4(
            in FPW4 posX, in FPW4 posY,
            in FPW4 rotC, in FPW4 rotS,
            in FPW4 localX, in FPW4 localY,
            out FPW4 worldX, out FPW4 worldY)
        {
            worldX = FPW4.Add(posX, FPW4.Sub(FPW4.Mul(rotC, localX), FPW4.Mul(rotS, localY)));
            worldY = FPW4.Add(posY, FPW4.Add(FPW4.Mul(rotS, localX), FPW4.Mul(rotC, localY)));
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        static bool4 ToBool4(in FPW4 mask)
        {
            return new bool4(mask.L0 != 0, mask.L1 != 0, mask.L2 != 0, mask.L3 != 0);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        static long MinRaw(long a, long b) => a < b ? a : b;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        static long MaxRaw(long a, long b) => a > b ? a : b;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        static long AbsRaw(long value) => value < 0 ? -value : value;

        /// <summary>
        /// 4-wide FP Sqrt。4 次标量 FP.Sqrt (定点数无硬件 SIMD sqrt), ILP 友好。
        /// <para>功能: CC 批量碰撞中距离计算。Burst 可利用 ILP 交错调度。</para>
        /// <para>对应文档: Docs/Modules/M02/ManifoldBatch.md §FPW4.Sqrt 建议</para>
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FPW4 SqrtFPW4(in FPW4 a)
        {
            return new FPW4(
                FP.Sqrt(FP.FromRaw(a.L0)).RawValue,
                FP.Sqrt(FP.FromRaw(a.L1)).RawValue,
                FP.Sqrt(FP.FromRaw(a.L2)).RawValue,
                FP.Sqrt(FP.FromRaw(a.L3)).RawValue);
        }
    }
}
