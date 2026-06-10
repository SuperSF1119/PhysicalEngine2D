// ═══════════════════════════════════════════════════════════════════════════════
// SensorOverlap.cs
// 计划归属: impl-m08 — M08 Sensor 形状
// 计划文件: .cursor/plans/ecs_physics_full_v1_3c2cbe30.plan.md
// 对应文档: Docs/Modules/Module_08_Sensor.md + Docs/Modules/M08/SensorOverlap.md
// 功能概述: Sensor 碰撞对轻量级重叠检测 (替代完整 Manifold 计算)。
//          由 NarrowPhasePerCellJob.ProcessSensorBatch4 调用, 结果写入 CellSensorOutput。
//          两种策略:
//            A) AABB 重叠 (默认): 从 GeometryBlob 即时计算真实世界 AABB, 4 次 int 比较 (~30 cycles)
//            B) GJK 精确重叠 (PreciseSensor 标志): 复用 M02 DistanceFunc (~100-200 cycles)
//          BroadPhase 使用 FatAABB (含 margin 膨胀), 不能直接依赖其候选对作为精确 AABB 判定。
//          AABB 模式从 DistanceProxy 顶点+半径即时计算包围盒, 保证语义正确。
// ═══════════════════════════════════════════════════════════════════════════════

using System;
using System.Runtime.CompilerServices;
using Unity.Burst;

namespace CustomECS.Physics
{
    /// <summary>
    /// Sensor 重叠检测静态函数集。
    /// <para>计划: impl-m08 — M08 Sensor 形状</para>
    /// <para>文档: Docs/Modules/M08/SensorOverlap.md</para>
    /// <para>功能: 为 Sensor 碰撞对提供轻量级重叠检测。由 NarrowPhasePerCellJob.ProcessSensorBatch4
    /// 在检测到碰撞对含 Sensor 时调用。</para>
    /// <para>两种策略 (由 ShapeBPFlags.PreciseSensor 控制):
    ///   - AABB 模式 (默认): 从 DistanceProxy 即时计算真实世界 AABB 并比较, ~30 cycles;
    ///   - GJK 精确模式 (PreciseSensor): 调用 TestShapeOverlap, 复用 M02 GJK distance, ~100-200 cycles。</para>
    /// <para>运行时路径:
    ///   ProcessSensorBatch4 → (非 PreciseSensor) → TestWorldAABBOverlap (即时 AABB 计算+比较);
    ///   ProcessSensorBatch4 → (PreciseSensor) → TestShapeOverlap (GJK distance)。</para>
    /// <para>注意: BroadPhase 使用 FatAABB (含 margin 膨胀), 不能直接依赖 BroadPhase 候选对
    /// 作为 Sensor AABB 重叠判定。必须在此处重新计算真实世界 AABB。</para>
    /// </summary>
    [BurstCompile]
    public static unsafe class SensorOverlap
    {
        /// <summary>
        /// Sensor 重叠检测统一入口。
        /// <para>功能: 根据 usePrecise 选择 AABB 或 GJK 策略。
        /// 由 NarrowPhasePerCellJob.ProcessSensorBatch4 调用。
        /// 返回 true 时调用方将候选对写入 CellSensorOutput。</para>
        /// <para>AABB 模式: 从 DistanceProxy 即时计算真实世界 AABB 并比较 (~30 cycles);
        /// GJK 模式: 复用 M02 DistanceFunc 做精确距离检测 (~100-200 cycles)。</para>
        /// </summary>
        /// <param name="proxyA">Shape A 的 DistanceProxy (两种模式均需要)</param>
        /// <param name="proxyB">Shape B 的 DistanceProxy</param>
        /// <param name="xfA">Shape A 的世界变换</param>
        /// <param name="xfB">Shape B 的世界变换</param>
        /// <param name="usePrecise">true=GJK 精确重叠, false=AABB 快速重叠</param>
        /// <returns>true = 重叠 (写入 CellSensorOutput), false = 不重叠 (跳过)</returns>
        [BurstCompile]
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool Test(
            in DistanceProxy proxyA, in DistanceProxy proxyB,
            in Transform xfA, in Transform xfB,
            bool usePrecise)
        {
            return usePrecise
                ? TestShapeOverlap(in proxyA, in proxyB, in xfA, in xfB)
                : TestWorldAABBOverlap(in proxyA, in proxyB, in xfA, in xfB);
        }

        /// <summary>
        /// 真实世界 AABB 重叠检测 (策略 A, 默认模式)。
        /// <para>功能: 从 DistanceProxy (含顶点集+半径) + Transform 即时计算两 Shape 的真实世界 AABB,
        /// 然后做 4 次 long 比较判定是否重叠。不使用 FatAABB margin。</para>
        /// <para>计算步骤:
        ///   1. 对每个 proxy 顶点: worldPt = Rot * localPt + Pos;
        ///   2. 求所有 worldPt 的 min/max → 紧致 AABB;
        ///   3. 向外膨胀 proxy.Radius (形状膨胀半径);
        ///   4. 比较两 AABB 是否有交集。</para>
        /// <para>性能: ~30 cycles/pair (Polygon 8 顶点, 2 × 8 旋转+比较 + 4 次 AABB 比较)。
        /// 远低于完整 Manifold (~2000-5000 cycles) 和 GJK (~100-200 cycles)。</para>
        /// <para>调用位置: NarrowPhasePerCellJob.ProcessSensorBatch4 (非 PreciseSensor 路径)。</para>
        /// </summary>
        /// <param name="proxyA">Shape A 的 DistanceProxy (含顶点集 + 半径)</param>
        /// <param name="proxyB">Shape B 的 DistanceProxy</param>
        /// <param name="xfA">Shape A 的世界变换</param>
        /// <param name="xfB">Shape B 的世界变换</param>
        /// <returns>true = 真实世界 AABB 有交集</returns>
        [BurstCompile]
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool TestWorldAABBOverlap(
            in DistanceProxy proxyA, in DistanceProxy proxyB,
            in Transform xfA, in Transform xfB)
        {
            ComputeWorldAABB(in proxyA, in xfA,
                out long minAX, out long minAY, out long maxAX, out long maxAY);
            ComputeWorldAABB(in proxyB, in xfB,
                out long minBX, out long minBY, out long maxBX, out long maxBY);

            return minAX <= maxBX && minAY <= maxBY
                && minBX <= maxAX && minBY <= maxAY;
        }

        /// <summary>
        /// 从 DistanceProxy + Transform 即时计算真实世界 AABB (Q31.32 FP 坐标)。
        /// <para>功能: 遍历 proxy 所有顶点, 旋转+平移到世界空间, 取 min/max 后膨胀 Radius。</para>
        /// <para>性能: ~12 cycles/vertex (旋转 4 次乘法 + 2 次加法 + min/max 比较)。
        /// Polygon (8 顶点) ~96 cycles, Circle (1 顶点) ~12 cycles。</para>
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static void ComputeWorldAABB(
            in DistanceProxy proxy, in Transform xf,
            out long minX, out long minY, out long maxX, out long maxY)
        {
            FP rotC = xf.Q.C;
            FP rotS = xf.Q.S;
            FP posX = xf.P.X;
            FP posY = xf.P.Y;

            long curMinX = long.MaxValue, curMinY = long.MaxValue;
            long curMaxX = long.MinValue, curMaxY = long.MinValue;

            for (int i = 0; i < proxy.Count; i++)
            {
                FP lx = proxy.Points[i].X;
                FP ly = proxy.Points[i].Y;

                long wx = (rotC * lx - rotS * ly + posX).RawValue;
                long wy = (rotS * lx + rotC * ly + posY).RawValue;

                curMinX = Math.Min(curMinX, wx);
                curMinY = Math.Min(curMinY, wy);
                curMaxX = Math.Max(curMaxX, wx);
                curMaxY = Math.Max(curMaxY, wy);
            }

            long radiusRaw = proxy.Radius.RawValue;
            minX = curMinX - radiusRaw;
            minY = curMinY - radiusRaw;
            maxX = curMaxX + radiusRaw;
            maxY = curMaxY + radiusRaw;
        }

        /// <summary>
        /// GJK 精确重叠检测 (策略 B, PreciseSensor 启用时)。
        /// <para>功能: 复用 M02 DistanceFunc.ShapeDistance (GJK 算法) 计算两 Shape 的精确距离。
        /// distance &lt;= 0 判定为重叠。</para>
        /// <para>对标 Box2D v3 sensor.c b2SensorQueryCallback (行 103-112):
        /// 使用 GJK distance 判定重叠。</para>
        /// <para>性能: ~100-200 cycles/pair (GJK 迭代次数取决于形状复杂度)。
        /// 仅在 PreciseSensor 标志开启时使用, 适合小型 Sensor + 复杂形状场景。</para>
        /// <para>调用位置: NarrowPhasePerCellJob.ProcessSensorBatch4 (PreciseSensor 路径)。
        /// DistanceProxy 由 CollideDispatch.MakeProxyFromBuffer 从 CellNarrowBuffer.GeometryBlobs 构建,
        /// Transform 从 CellNarrowBuffer.TransformPosX/Y/RotC/S 构建。</para>
        /// </summary>
        /// <param name="proxyA">Shape A 的 GJK DistanceProxy (包含顶点集和半径)</param>
        /// <param name="proxyB">Shape B 的 GJK DistanceProxy</param>
        /// <param name="xfA">Shape A 的世界变换</param>
        /// <param name="xfB">Shape B 的世界变换</param>
        /// <returns>true = 形状重叠 (GJK distance &lt;= 0)</returns>
        [BurstCompile]
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool TestShapeOverlap(
            in DistanceProxy proxyA, in DistanceProxy proxyB,
            in Transform xfA, in Transform xfB)
        {
            DistanceInput input = new DistanceInput
            {
                ProxyA = proxyA,
                ProxyB = proxyB,
                TransformA = xfA,
                TransformB = xfB,
                UseRadii = true,
            };

            DistanceCache cache = default;
            DistanceOutput output = DistanceFunc.ShapeDistance(ref cache, in input);
            return output.Distance <= FP.Zero;
        }
    }
}
