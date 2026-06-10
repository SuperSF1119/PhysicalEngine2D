// ═══════════════════════════════════════════════════════════════════════════════
// SimdGatherHelpers.cs
// 计划归属: impl-broadphase — M02 BroadPhase/NarrowPhase 碰撞管线
// 计划文件: .cursor/plans/ecs_physics_full_v1_3c2cbe30.plan.md
// 对应文档: Docs/Modules/M02/SimdGatherHelpers.md
// 功能概述: NarrowPhase SIMD 4-wide 批处理所需的 Gather 辅助函数。
//          将 CellNarrowBuffer SoA 数据按索引收集到 int4/uint4/FPW4 等 SIMD 类型。
//          全部使用标量 load + pack 实现 (跨平台一致), Burst 可能在 AVX2 上自动替换为硬件 gather。
// ═══════════════════════════════════════════════════════════════════════════════

using System.Runtime.CompilerServices;
using Unity.Burst;
using Unity.Mathematics;
namespace CustomECS.Physics
{
    /// <summary>
    /// SIMD Gather 辅助函数集合。NarrowPhasePerCellJob / ManifoldBatch 依赖。
    /// <para>全方法 [AggressiveInlining], 标量 load + pack, 每次 gather ~4-16 cycles。</para>
    /// <para>对应文档: Docs/Modules/M02/SimdGatherHelpers.md</para>
    /// </summary>
    [BurstCompile]
    public static unsafe class SimdGatherHelpers
    {
        // ─────────────────────────────────────────────────────────────
        //  基础类型 Gather
        // ─────────────────────────────────────────────────────────────

        /// <summary>
        /// 从 int* 数组中按 4 个索引 gather 为 int4。
        /// <para>功能: 收集 BodyIndices, OrigPackedShapeIds 等 int SoA 数据。</para>
        /// <para>性能: ~4 cycles (4 次 L1 load)。</para>
        /// </summary>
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
        /// <para>功能: 收集 FilterCategory, FilterMask 等 uint SoA 数据。</para>
        /// <para>性能: ~4 cycles。</para>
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
        /// <para>功能: 收集 FilterGroup (short → int 以便 SIMD 比较)。</para>
        /// <para>性能: ~5 cycles (含 sign extend)。</para>
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int4 GatherShort4AsInt(short* array, int4 indices)
        {
            return new int4(
                array[indices.x],
                array[indices.y],
                array[indices.z],
                array[indices.w]);
        }

        /// <summary>
        /// 从 byte* 数组中按 4 个索引 gather, 提升为 int4。
        /// <para>功能: 收集 ShapeTypes, ShapeFlags (byte → int 以便 SIMD 比较)。</para>
        /// <para>性能: ~5 cycles (含 zero extend)。</para>
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int4 GatherByte4AsInt(byte* array, int4 indices)
        {
            return new int4(
                array[indices.x],
                array[indices.y],
                array[indices.z],
                array[indices.w]);
        }

        /// <summary>
        /// 从 long* 数组中按 4 个索引 gather 为 FPW4 (4-wide Q31.32 定点数)。
        /// <para>功能: 收集 TransformPosX/PosY/RotC/RotS, MaterialFriction/Restitution。</para>
        /// <para>性能: ~6 cycles (4 次 64-bit load)。</para>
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

        // ─────────────────────────────────────────────────────────────
        //  候选对索引 Gather (连续加载, 处理尾部)
        // ─────────────────────────────────────────────────────────────

        /// <summary>
        /// 从 ushort* 候选对数组中连续加载最多 4 个索引, 提升为 int4。
        /// <para>功能: 加载 DDPairA/DDPairB, DSPairA/DSPairB。尾部不足 4 个时无效 lane 填充 0。</para>
        /// <para>填充 0 而非 -1, 因为后续 gather 用这些索引访问 SoA 数组, 索引 0 始终有效。alive mask 屏蔽无效 lane。</para>
        /// <para>性能: ~5 cycles (含条件分支)。</para>
        /// </summary>
        /// <param name="array">候选对索引数组起始地址</param>
        /// <param name="count">剩余可用元素数 (1-4)</param>
        /// <returns>int4, 无效 lane 填充 0</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int4 GatherUshort4AsInt(ushort* array, int count)
        {
            return new int4(
                count > 0 ? array[0] : 0,
                count > 1 ? array[1] : 0,
                count > 2 ? array[2] : 0,
                count > 3 ? array[3] : 0);
        }

        // ─────────────────────────────────────────────────────────────
        //  Circle 几何 Gather (CollideCirclesBatch4 专用)
        // ─────────────────────────────────────────────────────────────

        /// <summary>
        /// 从 GeometryBlobs 中 gather 4 个 Circle 的几何数据 (center + radius)。
        /// <para>CircleGeo_N 内存布局: { centerX: long (8B), centerY: long (8B), radius: long (8B), pad: long (8B) } = 32B。</para>
        /// <para>每个 Circle 在 GeometryBlobs 中的偏移 = idx * maxGeoSize。</para>
        /// <para>输出 3 个 FPW4: localCenterX, localCenterY, radius (各 4 lane FP.RawValue)。</para>
        /// <para>性能: 12 次标量 load + 3 次 FPW4 构造 ≈ 16 cycles。</para>
        /// <para>对应文档: Docs/Modules/M02/SimdGatherHelpers.md §Circle 几何 Gather</para>
        /// </summary>
        /// <param name="geometryBlobs">GeometryBlobs 基地址</param>
        /// <param name="indices">4 个 Shape 的 buffer-local 索引</param>
        /// <param name="maxGeoSize">每 Shape 的最大几何 Blob 大小 (字节)</param>
        /// <param name="localCenterX">输出: 4 个 Circle 的 local center X (FP.RawValue)</param>
        /// <param name="localCenterY">输出: 4 个 Circle 的 local center Y</param>
        /// <param name="radius">输出: 4 个 Circle 的半径</param>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void GatherCircleGeo4(
            byte* geometryBlobs, int4 indices, int maxGeoSize,
            out FPW4 localCenterX, out FPW4 localCenterY, out FPW4 radius)
        {
            long* geo0 = (long*)(geometryBlobs + indices.x * maxGeoSize);
            long* geo1 = (long*)(geometryBlobs + indices.y * maxGeoSize);
            long* geo2 = (long*)(geometryBlobs + indices.z * maxGeoSize);
            long* geo3 = (long*)(geometryBlobs + indices.w * maxGeoSize);

            localCenterX = new FPW4(geo0[0], geo1[0], geo2[0], geo3[0]);
            localCenterY = new FPW4(geo0[1], geo1[1], geo2[1], geo3[1]);
            radius       = new FPW4(geo0[2], geo1[2], geo2[2], geo3[2]);
        }

        // ─────────────────────────────────────────────────────────────
        //  NoCollideBodyIds Gather (ShouldCollideFullBatch4 专用)
        // ─────────────────────────────────────────────────────────────

        /// <summary>
        /// 从 int4* 数组中按索引加载 NoCollideBodyIds。
        /// <para>功能: ShouldCollideFullBatch4 中加载每 Body 的禁止碰撞列表 (4 个 Body 索引)。</para>
        /// <para>int4 天然 16B 对齐, 无 alignment 问题。</para>
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int4 GatherNoCollide(int4* array, int index)
        {
            return array[index];
        }
    }
}
