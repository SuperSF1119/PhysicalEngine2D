// ═══════════════════════════════════════════════════════════════════════════════
// GatherLookup.cs
// 计划归属: impl-broadphase — M02 Phase B EnsureGathered 查找表
// 计划文件: .cursor/plans/ecs_physics_full_v1_3c2cbe30.plan.md
// 对应文档: Docs/Modules/M02/BroadPhaseJobs.md §Phase B (EnsureGathered)
// 功能概述: 将 EcsComponentType<T>.BitIndex (泛型静态, 仅主线程可访问) 预缓存为
//          Burst/Job 可安全读取的 blittable 结构体。PhysicsWorld.Create 时构建一次。
//          PairFindingJob 通过 GatherLookup* 只读指针访问。
// ═══════════════════════════════════════════════════════════════════════════════

using System.Runtime.InteropServices;
using CustomECS;
using Unity.Collections.LowLevel.Unsafe;

namespace CustomECS.Physics
{
    /// <summary>
    /// Phase B EnsureGathered 所需的 ECS BitIndex / Size 查找表。
    /// <para>Burst Job 不能访问泛型静态 EcsComponentType&lt;T&gt;.BitIndex,
    /// 所以在 PhysicsWorld.Create (主线程) 预填充此表, Job 通过只读指针读取。</para>
    /// <para>包含 PhysTransform SoA 列 BitIndex + 5 × 4 几何组件 BitIndex + 几何 Size。</para>
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    public unsafe struct GatherLookup
    {
        /// <summary>PhysTransform 的 ECS BitIndex (SoA 4 列: PosX/PosY/RotC/RotS)。</summary>
        public int TransformBitIndex;
        public int MotionBitIndex;
        public int MassPropsBitIndex;
        public int ForceAccumBitIndex;
        public int BodyStateBitIndex;

        /// <summary>
        /// 几何组件 BitIndex 查找表 [ShapeType × 4 + Slot]。
        /// <para>ShapeType: 0=Circle, 1=Capsule, 2=Segment, 3=Polygon, 4=ChainSegment。</para>
        /// <para>Slot: 0-3 (对应 *Geo_0 .. *Geo_3)。</para>
        /// <para>值为 -1 表示该 (ShapeType, Slot) 组合在当前 Archetype 配置中不存在。</para>
        /// </summary>
        public fixed int GeoBitIndices[20];

        /// <summary>
        /// 每种 ShapeType 的几何数据大小 (字节)。
        /// <para>[0]=32 Circle, [1]=64 Capsule, [2]=32 Segment, [3]=288 Polygon, [4]=96 ChainSeg。</para>
        /// </summary>
        public fixed int GeoSizes[5];

        /// <summary>
        /// 在主线程构建查找表。必须在 EcsComponentType 注册完成后调用。
        /// <para>功能: 缓存所有 EcsComponentType&lt;T&gt;.BitIndex 到 blittable 数组。</para>
        /// </summary>
        /// <returns>填充完毕的 GatherLookup</returns>
        public static GatherLookup Build()
        {
            var lk = new GatherLookup();

            lk.TransformBitIndex = EcsComponentType<PhysTransform>.BitIndex;
            lk.MotionBitIndex = EcsComponentType<PhysMotion>.BitIndex;
            lk.MassPropsBitIndex = EcsComponentType<PhysMassProps>.BitIndex;
            lk.ForceAccumBitIndex = EcsComponentType<PhysForceAccum>.BitIndex;
            lk.BodyStateBitIndex = EcsComponentType<PhysBodyState>.BitIndex;

            for (int i = 0; i < 20; i++) lk.GeoBitIndices[i] = -1;

            lk.GeoBitIndices[0 * 4 + 0] = EcsComponentType<CircleGeo_0>.BitIndex;
            lk.GeoBitIndices[0 * 4 + 1] = EcsComponentType<CircleGeo_1>.BitIndex;
            lk.GeoBitIndices[0 * 4 + 2] = EcsComponentType<CircleGeo_2>.BitIndex;
            lk.GeoBitIndices[0 * 4 + 3] = EcsComponentType<CircleGeo_3>.BitIndex;

            lk.GeoBitIndices[1 * 4 + 0] = EcsComponentType<CapsuleGeo_0>.BitIndex;
            lk.GeoBitIndices[1 * 4 + 1] = EcsComponentType<CapsuleGeo_1>.BitIndex;
            lk.GeoBitIndices[1 * 4 + 2] = EcsComponentType<CapsuleGeo_2>.BitIndex;
            lk.GeoBitIndices[1 * 4 + 3] = EcsComponentType<CapsuleGeo_3>.BitIndex;

            lk.GeoBitIndices[2 * 4 + 0] = EcsComponentType<SegmentGeo_0>.BitIndex;
            lk.GeoBitIndices[2 * 4 + 1] = EcsComponentType<SegmentGeo_1>.BitIndex;
            lk.GeoBitIndices[2 * 4 + 2] = EcsComponentType<SegmentGeo_2>.BitIndex;
            lk.GeoBitIndices[2 * 4 + 3] = EcsComponentType<SegmentGeo_3>.BitIndex;

            lk.GeoBitIndices[3 * 4 + 0] = EcsComponentType<PolygonGeo_0>.BitIndex;
            lk.GeoBitIndices[3 * 4 + 1] = EcsComponentType<PolygonGeo_1>.BitIndex;
            lk.GeoBitIndices[3 * 4 + 2] = EcsComponentType<PolygonGeo_2>.BitIndex;
            lk.GeoBitIndices[3 * 4 + 3] = EcsComponentType<PolygonGeo_3>.BitIndex;

            lk.GeoBitIndices[4 * 4 + 0] = EcsComponentType<ChainSegGeo_0>.BitIndex;
            lk.GeoBitIndices[4 * 4 + 1] = EcsComponentType<ChainSegGeo_1>.BitIndex;
            lk.GeoBitIndices[4 * 4 + 2] = EcsComponentType<ChainSegGeo_2>.BitIndex;
            lk.GeoBitIndices[4 * 4 + 3] = EcsComponentType<ChainSegGeo_3>.BitIndex;

            lk.GeoSizes[0] = 32;   // Circle
            lk.GeoSizes[1] = 64;   // Capsule
            lk.GeoSizes[2] = 32;   // Segment
            lk.GeoSizes[3] = 288;  // Polygon
            lk.GeoSizes[4] = 96;   // ChainSegment

            return lk;
        }
    }
}
