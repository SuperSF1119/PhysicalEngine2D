// ═══════════════════════════════════════════════════════════════════════════════
// PhysicalComponentMemoryLayoutProvider.cs
// 计划归属: impl-infra — 基础设施 (自定义 ECS 组件内存布局)
// 计划文件: .cursor/plans/ecs_physics_full_v1_3c2cbe30.plan.md
// 对应文档: Docs/Modules/Infrastructure/BodyArchetype.md §自定义组件内存布局
// 功能概述: 实现 IComponentMemoryLayoutProvider, 为物理框架的 Body/ShapeGeo 组件
//          提供显式内存布局, 保证 Chunk 容量、SIMD 对齐和管线字段访问稳定。
//          该 Provider 是物理框架和 CustomECS 内存布局之间的唯一契约点。
//
// 布局策略:
//   Body 4 热路径组件 (PhysTransform/Motion/MassProps/ForceAccum)
//     → SoA: 字段连续列, 每列 64B 起始对齐, SIMD 向量化友好
//     → PhysForceAccum 仅 3 列 (Pad 不参与), 节省 25% Chunk 空间
//   PhysBodyState
//     → AoS: 混合类型 (long+byte+int), 低频读, "减少 SoA 列数" (BodyArchetype.md)
//   Geo 组件 (*Geo_N)
//     → AoS: per-type 固定大小, NarrowPhase 读整结构体, PolygonGeo 36 字段 SoA 不实际
//
// Chunk 容量影响 (SoA vs 全 AoS):
//   CircleBody: Cap 82 → 80 (-2.4%, PosX/LinVelX 等形成连续列, SIMD 吞吐提升)
//   CapsuleBody: Cap 70 不变 (70×8=560, Align64=576, 低 padding)
//   PolygonBody: Cap 36 不变 (Body SoA 节省由 ForceAccum 3列补偿)
// ═══════════════════════════════════════════════════════════════════════════════

using System.Runtime.CompilerServices;
using CustomECS;

namespace CustomECS.Physics
{
    /// <summary>
    /// FixedPhyics 自定义组件内存布局提供者。
    /// <para>物理热路径组件自行声明布局, 不依赖 CustomECS 默认布局推断。</para>
    /// <para>仅处理 FixedPhyics 组件; 非物理组件返回 false, 交回 CustomECS 默认布局。</para>
    /// <para>在创建 EcsWorld 时传入: new EcsWorld(layoutProvider: new PhysicalComponentMemoryLayoutProvider())</para>
    /// <para>
    /// Body 4 热路径组件返回 ComponentMemoryLayout.SoA — 每个 [SoALayout] 字段形成独立的
    /// 64B 对齐连续列 (stride = fieldSize), 使 VelocityIntegration / Gather 等管线阶段可做
    /// SIMD 向量化 (128-bit / 256-bit load 连续 long 值)。
    /// </para>
    /// <para>
    /// PhysBodyState 和 Geo 组件返回 ComponentMemoryLayout.AoS — 组件整体 32B 倍数对齐,
    /// 偶数 Cap 下 Cap×Size 自然为 64B 倍数, 列间零 padding。
    /// </para>
    /// </summary>
    public sealed class PhysicalComponentMemoryLayoutProvider : IComponentMemoryLayoutProvider
    {
        /// <summary>
        /// 尝试为指定物理组件返回自定义内存布局。
        /// <para>功能: 拦截物理组件的布局请求。Body 4 热路径 → SoA; PhysBodyState / Geo → AoS。</para>
        /// <para>对于非物理组件 (bitIndex 不匹配), 返回 false 交由 CustomECS 默认规则处理。</para>
        /// </summary>
        /// <param name="request">布局请求, 包含 ComponentBitIndex / ComponentSize / FieldCount / FieldSizes / Capacity / CurrentOffset</param>
        /// <param name="layout">输出的布局结果 (SoA: ComponentOffset + FieldOffsets[] + EndOffset; AoS: ComponentOffset + EndOffset)</param>
        /// <returns>true = 已处理该组件布局; false = 该组件非物理组件, 交由默认处理</returns>
        public bool TryGetComponentLayout(
            in ComponentMemoryLayoutRequest request,
            out ComponentMemoryLayout layout)
        {
            int bitIndex = request.ComponentBitIndex;

            // ══════════════════════════════════════════════════
            // Body 4 热路径组件 → SoA (字段连续列)
            // FieldMeta 已由 PhysicsFieldMetaRegistration 填充
            // ══════════════════════════════════════════════════

            // ── PhysTransform: 4 fields × 8B → SoA ──
            if (bitIndex == EcsComponentType<PhysTransform>.BitIndex)
            {
                layout = ComputeSoALayout(request);
                return true;
            }

            // ── PhysMotion: 4 fields × 8B → SoA ──
            if (bitIndex == EcsComponentType<PhysMotion>.BitIndex)
            {
                layout = ComputeSoALayout(request);
                return true;
            }

            // ── PhysMassProps: 4 fields × 8B → SoA ──
            if (bitIndex == EcsComponentType<PhysMassProps>.BitIndex)
            {
                layout = ComputeSoALayout(request);
                return true;
            }

            // ── PhysForceAccum: 3 fields × 8B → SoA (Pad 不参与) ──
            if (bitIndex == EcsComponentType<PhysForceAccum>.BitIndex)
            {
                layout = ComputeSoALayout(request);
                return true;
            }

            // ══════════════════════════════════════════════════
            // PhysBodyState → AoS (混合类型, 低频读)
            // ══════════════════════════════════════════════════

            if (bitIndex == EcsComponentType<PhysBodyState>.BitIndex)
            {
                layout = ComputeAoSLayout(request.CurrentOffset, 32, request.Capacity);
                return true;
            }

            // ══════════════════════════════════════════════════
            // Geo 组件 → AoS (per-type 固定大小)
            // ══════════════════════════════════════════════════

            // ── Circle Geo (32B, Slot 0-3) ──
            if (bitIndex == EcsComponentType<CircleGeo_0>.BitIndex ||
                bitIndex == EcsComponentType<CircleGeo_1>.BitIndex ||
                bitIndex == EcsComponentType<CircleGeo_2>.BitIndex ||
                bitIndex == EcsComponentType<CircleGeo_3>.BitIndex)
            {
                layout = ComputeAoSLayout(request.CurrentOffset, 32, request.Capacity);
                return true;
            }

            // ── Capsule Geo (64B, Slot 0-3) ──
            if (bitIndex == EcsComponentType<CapsuleGeo_0>.BitIndex ||
                bitIndex == EcsComponentType<CapsuleGeo_1>.BitIndex ||
                bitIndex == EcsComponentType<CapsuleGeo_2>.BitIndex ||
                bitIndex == EcsComponentType<CapsuleGeo_3>.BitIndex)
            {
                layout = ComputeAoSLayout(request.CurrentOffset, 64, request.Capacity);
                return true;
            }

            // ── Segment Geo (32B, Slot 0-3) ──
            if (bitIndex == EcsComponentType<SegmentGeo_0>.BitIndex ||
                bitIndex == EcsComponentType<SegmentGeo_1>.BitIndex ||
                bitIndex == EcsComponentType<SegmentGeo_2>.BitIndex ||
                bitIndex == EcsComponentType<SegmentGeo_3>.BitIndex)
            {
                layout = ComputeAoSLayout(request.CurrentOffset, 32, request.Capacity);
                return true;
            }

            // ── Polygon Geo (288B, Slot 0-3) ──
            if (bitIndex == EcsComponentType<PolygonGeo_0>.BitIndex ||
                bitIndex == EcsComponentType<PolygonGeo_1>.BitIndex ||
                bitIndex == EcsComponentType<PolygonGeo_2>.BitIndex ||
                bitIndex == EcsComponentType<PolygonGeo_3>.BitIndex)
            {
                layout = ComputeAoSLayout(request.CurrentOffset, 288, request.Capacity);
                return true;
            }

            // ── ChainSeg Geo (96B, Slot 0-3) ──
            if (bitIndex == EcsComponentType<ChainSegGeo_0>.BitIndex ||
                bitIndex == EcsComponentType<ChainSegGeo_1>.BitIndex ||
                bitIndex == EcsComponentType<ChainSegGeo_2>.BitIndex ||
                bitIndex == EcsComponentType<ChainSegGeo_3>.BitIndex)
            {
                layout = ComputeAoSLayout(request.CurrentOffset, 96, request.Capacity);
                return true;
            }

            layout = default;
            return false;
        }

        // ────────────────────────────────────────────────────────────────────────
        // SoA 布局计算
        // ────────────────────────────────────────────────────────────────────────

        /// <summary>
        /// 为 SoA 组件计算 Chunk 内字段级布局。
        /// <para>功能: 每个 [SoALayout] 字段形成独立的 64B 对齐连续列。</para>
        /// <para>布局: [Field0: Cap×FieldSize, 64B align] [Field1: Cap×FieldSize, 64B align] ...</para>
        /// <para>最后一列后不做尾部对齐 (由下一个组件的起始对齐负责)。</para>
        /// <para>前置条件: request.FieldCount > 0 且 request.FieldSizes 已由 FieldMeta 填充。</para>
        /// </summary>
        /// <param name="request">包含 FieldCount / FieldSizes / Capacity / CurrentOffset 的布局请求</param>
        /// <returns>SoA 布局: ComponentOffset (首字段列起始) + FieldOffsets[] + EndOffset</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static ComponentMemoryLayout ComputeSoALayout(in ComponentMemoryLayoutRequest request)
        {
            int fieldCount = request.FieldCount;
            int capacity = request.Capacity;
            int offset = Align64(request.CurrentOffset);
            int componentOffset = offset;
            var fieldOffsets = new int[fieldCount];

            for (int f = 0; f < fieldCount; f++)
            {
                fieldOffsets[f] = offset;
                int columnBytes = capacity * request.FieldSizes[f];
                offset += columnBytes;

                if (f < fieldCount - 1)
                    offset = Align64(offset);
            }

            return ComponentMemoryLayout.SoA(componentOffset, fieldOffsets, offset);
        }

        // ────────────────────────────────────────────────────────────────────────
        // AoS 布局计算
        // ────────────────────────────────────────────────────────────────────────

        /// <summary>
        /// 为 AoS 组件计算 Chunk 内整体布局 (结构体数组, 无字段拆解)。
        /// <para>功能: 将 CurrentOffset 向上对齐到 64B 边界 (SoA/AoS 数组起始 64B 对齐),
        /// 然后以 Cap × componentSize 计算 EndOffset。</para>
        /// <para>由于物理 AoS 组件大小均为 32B 倍数, 偶数 Cap 下 Cap×Size 自然为 64B 倍数,
        /// 列间零 padding (详见 BodyArchetype.md Chunk 容量计算)。</para>
        /// </summary>
        /// <param name="currentOffset">当前 Chunk 偏移 (上一个组件列的 EndOffset)</param>
        /// <param name="componentSize">组件大小 (字节, 必须为 32B 倍数)</param>
        /// <param name="capacity">Chunk 容量 (entity 数)</param>
        /// <returns>AoS 布局: ComponentOffset = 64B 对齐起始, EndOffset = 起始 + Cap × Size</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static ComponentMemoryLayout ComputeAoSLayout(
            int currentOffset, int componentSize, int capacity)
        {
            int aligned = Align64(currentOffset);
            int endOffset = aligned + capacity * componentSize;
            return ComponentMemoryLayout.AoS(aligned, endOffset);
        }

        /// <summary>
        /// 将偏移向上对齐到 64 字节边界 (cache line 对齐)。
        /// <para>功能: 保证 SoA 字段列和 AoS 数组的起始地址在 64B 边界, 消除 cache line split。</para>
        /// </summary>
        /// <param name="offset">待对齐的字节偏移</param>
        /// <returns>对齐后的偏移 (≥ offset, 且为 64 的倍数)</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static int Align64(int offset)
        {
            return (offset + 63) & ~63;
        }
    }
}
