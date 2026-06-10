// ═══════════════════════════════════════════════════════════════════════════════
// PerCellBVHArray.cs
// 计划归属: impl-broadphase — M02 BroadPhase 碰撞管线
// 计划文件: .cursor/plans/ecs_physics_full_v1_3c2cbe30.plan.md
// 对应文档: Docs/Modules/M02/PerCellBVH.md §2.1–§2.2 (Grid + per-Cell 双树 BVH)
// 功能概述: Grid + per-Cell 双树 BVH 数组。每个 Grid Cell 持有 Static/Dynamic 两棵 CellBVHTree。
//          BroadPhase Pre-A 增量更新, Phase B per-Cell pair-finding 查询。
//          双树统一服务 pair-finding、WorldQuery、CCD 三种用途。
// ═══════════════════════════════════════════════════════════════════════════════

using System;
using System.Runtime.CompilerServices;
using Unity.Burst;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Mathematics;

namespace CustomECS.Physics
{
    /// <summary>
    /// Grid + per-Cell 双树 BVH 数组 (对标 Box2D v3 DynamicTree × GridCellCount × 2)。
    /// <para>每个 Grid Cell 持有 StaticTree + DynamicTree, 各自是一棵 <see cref="CellBVHTree"/>。</para>
    /// <para>Shape 的 FatAABB 可能跨多个 Cell, 每个 Cell 的 BVH 内有独立 proxy。</para>
    /// <para>StaticTree: 仅含 Static Body 的 Shape, 极少 refit, 树结构高度稳定。</para>
    /// <para>DynamicTree: 仅含 Dynamic/Kinematic Body 的 Shape, 每帧增量更新。</para>
    /// <para>对应文档: Docs/Modules/M02/PerCellBVH.md §2.1–§2.2</para>
    /// </summary>
    public unsafe struct PerCellBVHArray : IDisposable
    {
        /// <summary>每 Cell 一棵 StaticTree [CellCount], 仅含 Static Body shapes。</summary>
        public CellBVHTree* StaticTrees;

        /// <summary>每 Cell 一棵 DynamicTree [CellCount], 仅含 Dynamic/Kinematic Body shapes。</summary>
        public CellBVHTree* DynamicTrees;

        /// <summary>Grid 水平单元格数 (列数)。</summary>
        public int GridW;

        /// <summary>Grid 垂直单元格数 (行数)。</summary>
        public int GridH;

        /// <summary>Grid 单元格大小 (Q16.16 int32)。</summary>
        public int GridCellSize;

        /// <summary>
        /// Cell 总数 (= GridW × GridH)。
        /// <para>功能: TransientNarrowPhaseBuffers / BroadPhase Job 等根据 CellCount 分配 per-Cell 缓冲。</para>
        /// </summary>
        public int CellCount;

        /// <summary>
        /// CellSize 的倒数 (Q16.16), 用于世界坐标→Cell 索引的快速除法。
        /// <para>cellIdx = (worldPos * CellSizeInv) >> 16, 避免整数除法。</para>
        /// </summary>
        public int CellSizeInv_Q16;

        /// <summary>分配器类型 (用于 Dispose)。</summary>
        Allocator _allocator;

        // ─────────────────────────────────────────────────────────────
        //  构造 / 释放
        // ─────────────────────────────────────────────────────────────

        /// <summary>
        /// 创建 PerCellBVHArray。为每个 Cell 分配 Static + Dynamic 两棵 CellBVHTree。
        /// <para>功能: PhysicsWorld.Create 调用, 初始化 BroadPhase Grid 和 per-Cell BVH。</para>
        /// <para>对应文档: Docs/Modules/M02/PerCellBVH.md §2.2 Create</para>
        /// </summary>
        /// <param name="gridW">Grid 水平单元格数</param>
        /// <param name="gridH">Grid 垂直单元格数</param>
        /// <param name="gridCellSize">Grid 单元格大小 (Q16.16)</param>
        /// <param name="estimatedStaticPerCell">每 Cell 预估 Static proxy 数 (用于初始容量)</param>
        /// <param name="estimatedDynamicPerCell">每 Cell 预估 Dynamic proxy 数 (用于初始容量)</param>
        /// <param name="allocator">Unity 分配器</param>
        /// <returns>初始化完成的 PerCellBVHArray 实例</returns>
        public static PerCellBVHArray Create(
            int gridW, int gridH, int gridCellSize,
            int estimatedStaticPerCell, int estimatedDynamicPerCell,
            Allocator allocator)
        {
            int cellCount = gridW * gridH;

            int staticInitCap = math.max(estimatedStaticPerCell * 2, 16);
            int dynamicInitCap = math.max(estimatedDynamicPerCell * 2, 16);

            var staticTrees = (CellBVHTree*)UnsafeUtility.Malloc(
                sizeof(CellBVHTree) * cellCount, 64, allocator);
            var dynamicTrees = (CellBVHTree*)UnsafeUtility.Malloc(
                sizeof(CellBVHTree) * cellCount, 64, allocator);

            for (int i = 0; i < cellCount; i++)
            {
                staticTrees[i] = CellBVHTree.Create(staticInitCap, allocator);
                dynamicTrees[i] = CellBVHTree.Create(dynamicInitCap, allocator);
            }

            int cellSizeInv = gridCellSize > 0
                ? (int)(((long)1 << 32) / gridCellSize)
                : 0;

            return new PerCellBVHArray
            {
                StaticTrees = staticTrees,
                DynamicTrees = dynamicTrees,
                GridW = gridW,
                GridH = gridH,
                GridCellSize = gridCellSize,
                CellCount = cellCount,
                CellSizeInv_Q16 = cellSizeInv,
                _allocator = allocator,
            };
        }

        /// <summary>
        /// 释放所有 Cell 的 StaticTree 和 DynamicTree, 以及树数组本身。
        /// <para>功能: PhysicsWorld.Dispose 调用。</para>
        /// </summary>
        public void Dispose()
        {
            if (StaticTrees != null)
            {
                for (int i = 0; i < CellCount; i++)
                    StaticTrees[i].Dispose();
                UnsafeUtility.Free(StaticTrees, _allocator);
                StaticTrees = null;
            }

            if (DynamicTrees != null)
            {
                for (int i = 0; i < CellCount; i++)
                    DynamicTrees[i].Dispose();
                UnsafeUtility.Free(DynamicTrees, _allocator);
                DynamicTrees = null;
            }

            CellCount = 0;
        }

        // ─────────────────────────────────────────────────────────────
        //  Grid 坐标映射
        // ─────────────────────────────────────────────────────────────

        /// <summary>
        /// 根据世界坐标获取 Cell 索引 (clamp 到 Grid 边界)。
        /// <para>功能: Pre-A FatAABBComputeJob 中计算 AnchorCell, Phase B 中 WorldQuery DDA。</para>
        /// <para>对应文档: Docs/Modules/M02/PerCellBVH.md §2.2 GetCellIndex</para>
        /// </summary>
        /// <param name="worldX_Q16">世界 X 坐标 (Q16.16)</param>
        /// <param name="worldY_Q16">世界 Y 坐标 (Q16.16)</param>
        /// <returns>Cell 线性索引 = cy * GridW + cx</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public int GetCellIndex(int worldX_Q16, int worldY_Q16)
        {
            int cx = math.clamp((int)(((long)worldX_Q16 * CellSizeInv_Q16) >> 32), 0, GridW - 1);
            int cy = math.clamp((int)(((long)worldY_Q16 * CellSizeInv_Q16) >> 32), 0, GridH - 1);
            return cy * GridW + cx;
        }

        /// <summary>
        /// 获取 FatAABB 覆盖的 Cell 范围 [minCX, maxCX] × [minCY, maxCY], clamp 到 Grid 边界。
        /// <para>功能: Pre-A Cell diff 计算, Phase B per-Cell 查询范围确定。</para>
        /// <para>对应文档: Docs/Modules/M02/PerCellBVH.md §2.2 GetCellRange</para>
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void GetCellRange(int fatMinX, int fatMinY, int fatMaxX, int fatMaxY,
                                 out int minCX, out int maxCX, out int minCY, out int maxCY)
        {
            minCX = math.clamp((int)(((long)fatMinX * CellSizeInv_Q16) >> 32), 0, GridW - 1);
            maxCX = math.clamp((int)(((long)fatMaxX * CellSizeInv_Q16) >> 32), 0, GridW - 1);
            minCY = math.clamp((int)(((long)fatMinY * CellSizeInv_Q16) >> 32), 0, GridH - 1);
            maxCY = math.clamp((int)(((long)fatMaxY * CellSizeInv_Q16) >> 32), 0, GridH - 1);
        }

        /// <summary>
        /// 根据 BodyType 选择目标树。Static→StaticTree, Dynamic/Kinematic→DynamicTree。
        /// <para>功能: Phase A CreateProxy/DestroyProxy 选择目标树, BodyType 变更时迁移。</para>
        /// <para>对应文档: Docs/Modules/M02/PerCellBVH.md §3.5 BodyType 变更处理</para>
        /// </summary>
        /// <param name="cellIndex">Cell 线性索引</param>
        /// <param name="bodyType">BodyType 枚举值 (byte)</param>
        /// <returns>目标树指针</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public CellBVHTree* GetTreeForBodyType(int cellIndex, byte bodyType)
        {
            return bodyType == (byte)BodyType.Static
                ? StaticTrees + cellIndex
                : DynamicTrees + cellIndex;
        }

        /// <summary>
        /// 获取指定 Cell 的 StaticTree 指针。
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public CellBVHTree* GetStaticTree(int cellIndex)
        {
            return StaticTrees + cellIndex;
        }

        /// <summary>
        /// 获取指定 Cell 的 DynamicTree 指针。
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public CellBVHTree* GetDynamicTree(int cellIndex)
        {
            return DynamicTrees + cellIndex;
        }

        /// <summary>
        /// 将 Cell 线性索引转换为 (cx, cy) 二维坐标。
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void CellIndexToXY(int cellIndex, out int cx, out int cy)
        {
            cx = cellIndex % GridW;
            cy = cellIndex / GridW;
        }

        /// <summary>
        /// 将 (cx, cy) 二维坐标转换为 Cell 线性索引。
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public int CellXYToIndex(int cx, int cy)
        {
            return cy * GridW + cx;
        }
    }
}
