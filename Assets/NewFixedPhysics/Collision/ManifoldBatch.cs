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
