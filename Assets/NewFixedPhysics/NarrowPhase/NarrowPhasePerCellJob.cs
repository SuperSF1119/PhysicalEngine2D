// ═══════════════════════════════════════════════════════════════════════════════
// NarrowPhasePerCellJob.cs
// 计划归属: impl-narrowphase — M02 NarrowPhase 碰撞管线
// 计划文件: .cursor/plans/ecs_physics_full_v1_3c2cbe30.plan.md
// 对应文档: Docs/Modules/M02/NarrowPhaseJob.md
// 功能概述: per-Cell NarrowPhase 碰撞检测。从 CellNarrowBuffer 读取 (L1 驻留),
//          DD/DS 段各自以 4 对步长 SIMD 批处理: 过滤 → 分类 → 分型碰撞 → 输出。
//          CC (Circle-Circle) 走 ManifoldBatch SIMD 专用路径, 其他走标量 CollideFromBuffer。
//          输出: CellContactOutput (碰撞) + CellSensorOutput (Sensor 重叠)。
//          后续 MergeContactsJob 单线程合并到 ContactStore。
// ═══════════════════════════════════════════════════════════════════════════════

using System.Runtime.CompilerServices;
using CustomECS;
using Unity.Burst;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Jobs;
using Unity.Mathematics;

namespace CustomECS.Physics
{
    /// <summary>
    /// NarrowPhase per-Cell 碰撞检测 Job。IJobParallelFor 范围 [0, CellCount)。
    /// <para>所有 Shape 数据从 CellNarrowBuffer 读取 (L1 驻留, ~6-8KB/Cell, 无需访问全局 Store)。</para>
    /// <para>DD/DS 段各自以 4 对为步长批处理: SIMD 过滤 → 分类 → 分型碰撞 → 材质混合。</para>
    /// <para>CC 对 → CollideCirclesBatch4 (FPW4/FVec2W4 SIMD), 其他 → ProcessPairScalar (标量 CollideFromBuffer)。</para>
    /// <para>对应文档: Docs/Modules/M02/NarrowPhaseJob.md</para>
    /// </summary>
    [BurstCompile]
    public unsafe struct NarrowPhasePerCellJob : IJobParallelFor
    {
        // ─── 输入: per-Cell NarrowPhase 缓冲区 ───

        /// <summary>所有 Cell 的 NarrowPhaseBuffer 数组 [CellCount]</summary>
        [ReadOnly] [NativeDisableUnsafePtrRestriction]
        public CellNarrowBuffer* CellBuffers;

        /// <summary>Geometry Blob 最大尺寸 (用于偏移计算, 全 Archetype 统一)</summary>
        public int MaxGeoSize;

        /// <summary>碰撞分发表 (Burst FunctionPointer, CollideFromBuffer 需要)</summary>
        [ReadOnly] [NativeDisableUnsafePtrRestriction]
        public CollideDispatchTable* DispatchTable;

        /// <summary>用户自定义碰撞过滤回调 (M04)。IsCreated==false 表示未注册 (跳过)。
        /// <para>功能: FixedFilter Bits 通过后额外调用, 返回 false 跳过碰撞对。</para></summary>
        public FunctionPointer<CustomFilterDelegate> CustomFilterCallback;

        /// <summary>EntityStore 指针 (M04 CustomFilter: 构造 ShapeHandle 需 Revision 查询)。</summary>
        [ReadOnly] [NativeDisableUnsafePtrRestriction]
        public EntityStore* EntityStore;

        /// <summary>Archetype 数组指针 (M04 CustomFilter: companion chunk → ShapeCold.Revision)。</summary>
        [ReadOnly] [NativeDisableUnsafePtrRestriction]
        public Archetype* Archetypes;

        /// <summary>物理世界索引 (M04 CustomFilter: ShapeHandle.WorldIndex 字段)。</summary>
        public byte WorldIndex;

        // ─── 读写: Contact/Sensor 输出 ───

        /// <summary>per-Cell 碰撞候选输出 [CellCount]</summary>
        [NativeDisableUnsafePtrRestriction]
        public CellContactOutput* CellContactOutputs;

        /// <summary>per-Cell Sensor 重叠输出 [CellCount]</summary>
        [NativeDisableUnsafePtrRestriction]
        public CellSensorOutput* CellSensorOutputs;

        [NativeDisableUnsafePtrRestriction]
        public PhysicsJobCompletionTraceBuffer* CompletionTrace;

#pragma warning disable 0649
        [NativeSetThreadIndex] int _threadIndex;
#pragma warning restore 0649

        /// <summary>Sensor 标志位常量 (ShapeFlags 中的 bit 位置)</summary>
        public const byte SENSOR_FLAG = 0x01;

        /// <summary>
        /// 执行单个 Cell 的窄相碰撞检测。
        /// <para>DD/DS 段各自调用 ProcessSegmentBatch4 以 4 对步长批处理。</para>
        /// <para>输出写入 CellContactOutputs[cellIndex] 和 CellSensorOutputs[cellIndex]。</para>
        /// </summary>
        /// <param name="cellIndex">Cell 索引 [0, CellCount)</param>
        public void Execute(int cellIndex)
        {
            ref var buf = ref CellBuffers[cellIndex];
            int pairCount = buf.TotalPairCount;

            ref var contactOutput = ref CellContactOutputs[cellIndex];
            ref var sensorOutput = ref CellSensorOutputs[cellIndex];
            contactOutput.Count = 0;
            sensorOutput.Count = 0;

            if (pairCount > 0)
            {

            // DD 段: Dynamic-Dynamic (4-wide 批处理)
            ProcessSegmentBatch4(ref buf, ref contactOutput, ref sensorOutput,
                                 buf.DDPairA, buf.DDPairB, buf.DDPairCount, PairType.DD);

            // DS 段: Dynamic-Static (4-wide 批处理)
            ProcessSegmentBatch4(ref buf, ref contactOutput, ref sensorOutput,
                                 buf.DSPairA, buf.DSPairB, buf.DSPairCount, PairType.DS);
            }

            RecordCompletionTrace(cellIndex, pairCount, ref contactOutput, ref sensorOutput);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        void RecordCompletionTrace(
            int cellIndex,
            int pairCount,
            ref CellContactOutput contactOutput,
            ref CellSensorOutput sensorOutput)
        {
            PhysicsJobCompletionTrace.Record(
                CompletionTrace,
                PhysicsJobCompletionTracePhase.NarrowPhasePerCell,
                _threadIndex,
                cellIndex,
                pairCount,
                contactOutput.Count,
                sensorOutput.Count,
                0,
                contactOutput.OverflowFlag || sensorOutput.OverflowFlag ? 1 : 0,
                0);
        }

        // ═══════════════════════════════════════════════════════════════════════
        //  ProcessSegmentBatch4 — DD/DS 段 4-wide 批处理入口
        // ═══════════════════════════════════════════════════════════════════════

        /// <summary>
        /// DD/DS 段 4-wide 批处理。每次加载 4 个候选对, 执行 SIMD 过滤 → 分类 →
        /// 分型碰撞 → 输出。尾部不足 4 对时用 alive mask 屏蔽无效 lane。
        /// <para>功能: Execute 内部, DD/DS 各调用一次。段内零分支 (SIMD mask 屏蔽)。</para>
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

                // ─── Phase 2b: CustomFilter 标量回调 (M04, FixedFilter 通过后额外检查) ───
                if (CustomFilterCallback.IsCreated)
                    passFilter = ApplyCustomFilter(ref buf, idxA, idxB, passFilter);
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
                        ref contactOutput);

                // ─── Phase 4b: Sensor 对 → 碰撞判定 + 轻量输出 ───
                if (math.any(sensorPairs))
                    ProcessSensorBatch4(ref buf, ref sensorOutput,
                                        idxA, idxB, typeA, typeB, sensorPairs);

                // ─── Phase 4c: 其他碰撞对 → 标量逐对处理 ───
                for (int i = 0; i < batchSize; i++)
                {
                    if (!otherNormal[i]) continue;
                    ProcessPairScalar(ref buf, ref contactOutput,
                        idxA[i], idxB[i], (byte)typeA[i], (byte)typeB[i], pairType);
                }
            }
        }

        // ═══════════════════════════════════════════════════════════════════════
        //  ApplyCustomFilter — per-lane 标量自定义过滤回调 (M04)
        // ═══════════════════════════════════════════════════════════════════════

        /// <summary>
        /// 对 SIMD 过滤通过的 lane 逐一调用 CustomFilterCallback(ShapeHandle, ShapeHandle)。
        /// <para>功能: FixedFilter Bits 通过后, 用户自定义过滤逻辑的扩展点。
        /// ShapeHandle 含正确的 EntityIndex, SlotIndex, WorldIndex, Revision,
        /// 通过 ResolveShapeHandle 从 ShapeCold companion chunk 查询 Revision。</para>
        /// <para>仅在 CustomFilterCallback.IsCreated 时调用 (热路径提前退出)。</para>
        /// <para>对应文档: Docs/Modules/M04/PreSolveCallback.md §CustomFilterFcn</para>
        /// </summary>
        /// <param name="buf">Cell 缓冲区 (读取 OrigPackedShapeIds)</param>
        /// <param name="idxA">4 个候选对的 A 侧本地索引</param>
        /// <param name="idxB">4 个候选对的 B 侧本地索引</param>
        /// <param name="passFilter">SIMD 过滤结果 (仅 true 的 lane 需要检查)</param>
        /// <returns>更新后的 passFilter (CustomFilter 拒绝的 lane 被清除)</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        bool4 ApplyCustomFilter(ref CellNarrowBuffer buf, int4 idxA, int4 idxB, bool4 passFilter)
        {
            bool4 result = passFilter;
            for (int i = 0; i < 4; i++)
            {
                if (!passFilter[i]) continue;

                int packedA = buf.OrigPackedShapeIds[idxA[i]];
                int packedB = buf.OrigPackedShapeIds[idxB[i]];

                ShapeHandle handleA = EventCollectionSystem.ResolveShapeHandle(
                    packedA, WorldIndex, EntityStore, Archetypes);
                ShapeHandle handleB = EventCollectionSystem.ResolveShapeHandle(
                    packedB, WorldIndex, EntityStore, Archetypes);

                if (!CustomFilterCallback.Invoke(&handleA, &handleB))
                    result[i] = false;
            }
            return result;
        }

        // ═══════════════════════════════════════════════════════════════════════
        //  ShouldCollideFullBatch4 — SIMD 4-wide 碰撞过滤
        // ═══════════════════════════════════════════════════════════════════════

        /// <summary>
        /// 4-wide 碰撞过滤。同时对 4 个候选对执行三级过滤:
        /// <para>1. GroupIndex: int4 相等比较 + math.select 无分支条件选择。</para>
        /// <para>2. Category/Mask: uint4 位运算双向检查。</para>
        /// <para>3. NoCollideBodyIds: per-lane int4 比较 (4 对 × 4 slot)。</para>
        /// <para>对应文档: Docs/Modules/M02/NarrowPhaseJob.md §ShouldCollideFullBatch4</para>
        /// </summary>
        /// <returns>bool4, true = 该 lane 通过全部过滤</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        static bool4 ShouldCollideFullBatch4(
            ref CellNarrowBuffer buf, int4 idxA, int4 idxB, bool4 alive)
        {
            // ─── 1. GroupIndex SIMD ───
            int4 groupA = SimdGatherHelpers.GatherShort4AsInt(buf.FilterGroup, idxA);
            int4 groupB = SimdGatherHelpers.GatherShort4AsInt(buf.FilterGroup, idxB);

            bool4 sameNonZero = (groupA != 0) & (groupA == groupB);
            bool4 groupResult = (groupA > 0);

            // ─── 2. Category/Mask SIMD ───
            uint4 catA = SimdGatherHelpers.GatherUint4(buf.FilterCategory, idxA);
            uint4 maskA = SimdGatherHelpers.GatherUint4(buf.FilterMask, idxA);
            uint4 catB = SimdGatherHelpers.GatherUint4(buf.FilterCategory, idxB);
            uint4 maskB = SimdGatherHelpers.GatherUint4(buf.FilterMask, idxB);
            bool4 catMaskPass = ((catA & maskB) != 0u) & ((catB & maskA) != 0u);

            bool4 filterPass = (sameNonZero & groupResult) | (!sameNonZero & catMaskPass);

            // ─── 3. NoCollideBodyIds (per-lane int4 4-wide 比较) ───
            int4 bodyA = SimdGatherHelpers.GatherInt4(buf.BodyIndices, idxA);
            int4 bodyB = SimdGatherHelpers.GatherInt4(buf.BodyIndices, idxB);

            bool4 noCollidePass = true;
            for (int i = 0; i < 4; i++)
            {
                if (!alive[i]) continue;
                int4 ncA = buf.NoCollideBodyIds[idxA[i]];
                int4 ncB = buf.NoCollideBodyIds[idxB[i]];
                bool anyBlock = math.any((ncA == new int4((int)bodyB[i])) | (ncB == new int4((int)bodyA[i])));
                noCollidePass[i] = !anyBlock;
            }

            return filterPass & noCollidePass & alive;
        }

        // ═══════════════════════════════════════════════════════════════════════
        //  ClassifySensor4 — SIMD 4-wide Sensor 分类
        // ═══════════════════════════════════════════════════════════════════════

        /// <summary>
        /// 4-wide Sensor 标志检查。任一侧 Shape 带 SENSOR_FLAG → 该对为 Sensor 对。
        /// <para>仅对 passFilter=true 的 lane 有意义。</para>
        /// <para>对应文档: Docs/Modules/M02/NarrowPhaseJob.md §ClassifySensor4</para>
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        static bool4 ClassifySensor4(
            ref CellNarrowBuffer buf, int4 idxA, int4 idxB, bool4 mask)
        {
            int4 flagsA = SimdGatherHelpers.GatherByte4AsInt(buf.ShapeFlags, idxA);
            int4 flagsB = SimdGatherHelpers.GatherByte4AsInt(buf.ShapeFlags, idxB);
            return ((((flagsA | flagsB) & new int4((int)SENSOR_FLAG)) != new int4(0)) & mask);
        }

        // ═══════════════════════════════════════════════════════════════════════
        //  ProcessPairScalar — 标量处理单个非 CC 碰撞对
        // ═══════════════════════════════════════════════════════════════════════

        /// <summary>
        /// 标量处理单个非 CC 碰撞对 (Polygon-*, Capsule-*, ChainSegment-* 等)。
        /// <para>通过 CollideDispatch.CollideFromBuffer 分发到 12 种 ManifoldFunc 碰撞函数。</para>
        /// <para>碰撞结果 + 材质混合 → ContactCandidate → 写入 CellContactOutput。</para>
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        void ProcessPairScalar(ref CellNarrowBuffer buf,
                               ref CellContactOutput contactOutput,
                               int a, int b, byte typeA, byte typeB, byte pairType)
        {
            DistanceCache cache = default;

            Manifold manifold = CollideDispatch.CollideFromBuffer(
                ref *DispatchTable,
                typeA, typeB,
                buf.GeometryBlobs + a * MaxGeoSize,
                buf.TransformPosX[a], buf.TransformPosY[a],
                buf.TransformRotC[a], buf.TransformRotS[a],
                buf.GeometryBlobs + b * MaxGeoSize,
                buf.TransformPosX[b], buf.TransformPosY[b],
                buf.TransformRotC[b], buf.TransformRotS[b],
                ref cache);

            if (manifold.PointCount == 0) return;

            long mixedFriction = FrictionRestitutionMix.MixFriction(
                FP.FromRaw(buf.MaterialFriction[a]),
                FP.FromRaw(buf.MaterialFriction[b])).RawValue;
            long mixedRestitution = FrictionRestitutionMix.MixRestitution(
                FP.FromRaw(buf.MaterialRestitution[a]),
                FP.FromRaw(buf.MaterialRestitution[b])).RawValue;

            contactOutput.Add(new ContactCandidate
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

        // ═══════════════════════════════════════════════════════════════════════
        //  ProcessSensorBatch4 — Sensor 对处理 (M08 轻量重叠检测)
        // ═══════════════════════════════════════════════════════════════════════

        /// <summary>
        /// Sensor 对轻量重叠检测。替代旧的 CollideFromBuffer 完整 Manifold 计算。
        /// <para>计划: impl-m08 — M08 Sensor 形状</para>
        /// <para>文档: Docs/Modules/M08/SensorOverlap.md</para>
        /// <para>功能: batch 内逐 lane 处理 Sensor 碰撞对:
        ///   1. Sensor/Sensor 双方都是 Sensor → 跳过 (Box2D v3 规则);
        ///   2. AABB 模式 (默认, PreciseSensor 未设): 从 GeometryBlob 即时计算真实世界 AABB
        ///      并比较 (BroadPhase 使用 FatAABB 带 margin, 不能直接依赖), ~30 cycles;
        ///   3. GJK 精确模式 (PreciseSensor 设置): 调用 SensorOverlap.TestShapeOverlap,
        ///      distance &lt;= 0 才视为重叠, ~100-200 cycles。</para>
        /// <para>输出写入 CellSensorOutput, 仅含 ShapeIdA/B (无 Material/Manifold)。</para>
        /// <para>两种模式都需要构建 DistanceProxy + Transform, 但 AABB 模式仅做顶点旋转+比较,
        /// 不执行 GJK 迭代, 开销远低于完整 Manifold (~2000-5000 cycles)。</para>
        /// <para>Sensor 对数量少 (典型 &lt;50), SIMD 化收益不大, 使用逐 lane 标量处理。</para>
        /// </summary>
        void ProcessSensorBatch4(ref CellNarrowBuffer buf,
                                 ref CellSensorOutput sensorOutput,
                                 int4 idxA, int4 idxB, int4 typeA, int4 typeB,
                                 bool4 mask)
        {
            const byte PRECISE_FLAG = (byte)ShapeBPFlags.PreciseSensor;

            for (int i = 0; i < 4; i++)
            {
                if (!mask[i]) continue;
                int a = idxA[i], b = idxB[i];
                byte flagsA = buf.ShapeFlags[a];
                byte flagsB = buf.ShapeFlags[b];

                if ((flagsA & SENSOR_FLAG) != 0 && (flagsB & SENSOR_FLAG) != 0)
                    continue;

                DistanceProxy proxyA = CollideDispatch.MakeProxyFromBuffer(
                    (byte)typeA[i], buf.GeometryBlobs + a * MaxGeoSize);
                DistanceProxy proxyB = CollideDispatch.MakeProxyFromBuffer(
                    (byte)typeB[i], buf.GeometryBlobs + b * MaxGeoSize);

                Transform xfA;
                xfA.P = new FVector2(FP.FromRaw(buf.TransformPosX[a]), FP.FromRaw(buf.TransformPosY[a]));
                xfA.Q = new Rot(FP.FromRaw(buf.TransformRotC[a]), FP.FromRaw(buf.TransformRotS[a]));
                Transform xfB;
                xfB.P = new FVector2(FP.FromRaw(buf.TransformPosX[b]), FP.FromRaw(buf.TransformPosY[b]));
                xfB.Q = new Rot(FP.FromRaw(buf.TransformRotC[b]), FP.FromRaw(buf.TransformRotS[b]));

                bool usePrecise = ((flagsA | flagsB) & PRECISE_FLAG) != 0;
                bool overlapping = SensorOverlap.Test(
                    in proxyA, in proxyB, in xfA, in xfB, usePrecise);

                if (overlapping)
                    sensorOutput.Add(buf.OrigPackedShapeIds[a], buf.OrigPackedShapeIds[b]);
            }
        }
    }
}
