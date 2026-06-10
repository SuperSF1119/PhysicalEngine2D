// ═══════════════════════════════════════════════════════════════════════════════
// ManifoldTypes.cs
// 计划归属: impl-m02 — M02 多边形碰撞 SAT+GJK (碰撞流形与 IO 类型定义)
// 计划文件: .cursor/plans/ecs_physics_full_v1_3c2cbe30.plan.md
// 对应文档: Docs/Modules/M02/ManifoldTypes.md
// 功能概述: 碰撞检测的输入/输出数据类型:
//          - Manifold + ManifoldPoint: NarrowPhase 碰撞检测输出, 写入 ContactStore
//          - DistanceCache/Proxy/Input/Output: GJK 距离算法 IO
//          - SegmentDistanceResult: 线段间距离查询结果
//          - RayCastInput / CastOutput: 射线/形状投射 IO
//          - ShapeCastPairInput: GJK 形状投射配对输入
//          - TOIInput / TOIOutput / TOIState: M07 CCD 连续碰撞检测 IO
//          行为参考: FixedBox2DV3/Collision/Manifold.cs (仅作行为对照, 按 M02 计划重新实现)。
// ═══════════════════════════════════════════════════════════════════════════════

using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
namespace CustomECS.Physics

{
    // ╔═══════════════════════════════════════════════════════════════════════╗
    // ║ ManifoldPoint — 单个接触点                                           ║
    // ║ 计划: impl-m02 — M02 碰撞检测输出                                   ║
    // ║ 文档: Docs/Modules/M02/ManifoldTypes.md                            ║
    // ║ 功能: NarrowPhase 产出的接触点, 含位置/锚点/冲量/ID 等              ║
    // ║ 使用: Manifold.Point1/Point2 → ContactStore → TGS Solver           ║
    // ╚═══════════════════════════════════════════════════════════════════════╝

    /// <summary>
    /// 单个碰撞接触点。Manifold 包含 1-2 个 ManifoldPoint。
    /// <para>功能: NarrowPhase 碰撞检测的细粒度输出。每个接触点记录:</para>
    /// <para>- 世界空间接触位置 (Point)</para>
    /// <para>- 双方锚点 (AnchorA/B, 本地空间, 用于 warm start 位置校正)</para>
    /// <para>- 穿透深度 (Separation, 正=重叠)</para>
    /// <para>- 上一帧求解冲量 (NormalImpulse/TangentImpulse, warm start)</para>
    /// <para>- 跨帧匹配 ID (Id, ushort, 用于接触点持续性追踪)</para>
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct ManifoldPoint
    {
        /// <summary>接触点位置 (世界空间, Shape B 表面上)</summary>
        public FVector2 Point;

        /// <summary>锚点 A (本地空间, Shape A 表面, warm start 位置校正)</summary>
        public FVector2 AnchorA;

        /// <summary>锚点 B (本地空间, Shape B 表面, warm start 位置校正)</summary>
        public FVector2 AnchorB;

        /// <summary>穿透深度 (Q31.32, 正=重叠, 负=分离)</summary>
        public FP Separation;

        /// <summary>法向冲量 (Q31.32, warm start, 上一帧求解结果)</summary>
        public FP NormalImpulse;

        /// <summary>切向冲量 (Q31.32, warm start, 上一帧求解结果)</summary>
        public FP TangentImpulse;

        /// <summary>最大法向冲量 (Q31.32, 用于 restitution 阈值判定)</summary>
        public FP MaxNormalImpulse;

        /// <summary>法向速度 (Q31.32, 碰撞时的相对法向速度投影)</summary>
        public FP NormalVelocity;

        /// <summary>接触点 ID (跨帧匹配 warm start, 由碰撞函数根据特征边/顶点生成)</summary>
        public ushort Id;

        /// <summary>该接触点是否持续存在 (跨帧匹配成功)</summary>
        public bool Persisted;
    }

    // ╔═══════════════════════════════════════════════════════════════════════╗
    // ║ Manifold — 碰撞流形                                                  ║
    // ║ 计划: impl-m02 — M02 NarrowPhase 核心输出                           ║
    // ║ 文档: Docs/Modules/M02/ManifoldTypes.md                            ║
    // ║ 功能: 包含碰撞法线和 1-2 个接触点, pointCount=0 表示无碰撞          ║
    // ║ 数据流: ManifoldFunc → CellContactOutput → MergeContacts → ContactStore ║
    // ╚═══════════════════════════════════════════════════════════════════════╝

    /// <summary>
    /// 碰撞流形。NarrowPhase 碰撞检测的核心输出。
    /// <para>包含碰撞法线 (从 A 指向 B, 世界空间) 和 1-2 个接触点。</para>
    /// <para>pointCount=0 表示无碰撞。</para>
    /// <para>功能: ManifoldFunc 12 种碰撞对函数的统一输出类型。</para>
    /// <para>数据流: ManifoldFunc → CellContactOutput → MergeContactsJob → ContactStore → TGS Solver。</para>
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct Manifold
    {
        /// <summary>接触点 1</summary>
        public ManifoldPoint Point1;

        /// <summary>接触点 2</summary>
        public ManifoldPoint Point2;

        /// <summary>碰撞法线 (从 Shape A 指向 Shape B, 世界空间, 单位向量)</summary>
        public FVector2 Normal;

        /// <summary>实际接触点数量 [0, 2]</summary>
        public int PointCount;

        /// <summary>
        /// 以 Span 形式访问接触点数组 (Point1, Point2), 支持 ref 索引。
        /// <para>功能: 允许 solver 通过 manifold.Points[i] 获取接触点引用, 零拷贝读写。</para>
        /// </summary>
        public Span<ManifoldPoint> Points
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => MemoryMarshal.CreateSpan(ref Point1, 2);
        }

        /// <summary>
        /// 按索引获取接触点 (0=Point1, 1=Point2)。Burst 兼容。
        /// <para>功能: 纯值拷贝, 零 managed 依赖。Burst 内联。</para>
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public readonly ManifoldPoint GetPoint(int index)
            => index == 0 ? Point1 : Point2;
    }

    // ╔═══════════════════════════════════════════════════════════════════════╗
    // ║ DistanceCache — GJK 单纯形缓存 (~8B)                                ║
    // ║ 计划: impl-m02 — M02 GJK 距离算法 warm start                       ║
    // ║ 文档: Docs/Modules/M02/ManifoldTypes.md                            ║
    // ║ 功能: 跨帧保持 GJK 单纯形, 减少迭代次数 (通常 1-3 次 vs 冷启 5-8 次) ║
    // ╚═══════════════════════════════════════════════════════════════════════╝

    /// <summary>
    /// GJK 单纯形缓存。存储在 ContactStore 中每个 Contact 旁。
    /// <para>跨帧保持, 实现 warm start, 大幅减少 GJK 迭代次数。</para>
    /// <para>功能: DistanceFunc.ShapeDistance / CollideChainSegmentAndXxx 的 warm start 数据。</para>
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct DistanceCache
    {
        /// <summary>上次单纯形的顶点数 [0, 3]</summary>
        public ushort Count;

        /// <summary>Shape A 上的支撑点索引 (3 个, 对应 simplex 的 3 个顶点)</summary>
        public FixedArray3<byte> IndexA;

        /// <summary>Shape B 上的支撑点索引</summary>
        public FixedArray3<byte> IndexB;
    }

    // ╔═══════════════════════════════════════════════════════════════════════╗
    // ║ DistanceProxy — GJK 支撑函数封装 (~140B)                            ║
    // ║ 计划: impl-m02 — M02 GJK 距离算法输入                               ║
    // ║ 文档: Docs/Modules/M02/ManifoldTypes.md                            ║
    // ║ 功能: 将任意碰撞形状统一为 "顶点集 + 半径", 供 GJK 支撑函数使用      ║
    // ╚═══════════════════════════════════════════════════════════════════════╝

    /// <summary>
    /// GJK 支撑函数封装。将任意碰撞形状统一为 "顶点集 + 半径"。
    /// <para>~140B = Points(128B) + Count(4B) + Radius(8B)</para>
    /// <para>功能: GJK 算法通过 Proxy 获取形状的支撑点 (最远方向投影),
    /// 不依赖具体形状类型, 实现通用距离/投射计算。</para>
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct DistanceProxy
    {
        /// <summary>顶点集 (最多 8 个, 形状的原始顶点)</summary>
        public FixedArray8<FVector2> Points;

        /// <summary>实际顶点数</summary>
        public int Count;

        /// <summary>形状半径 (GJK Minkowski 膨胀, 对应 Shape.Radius)</summary>
        public FP Radius;
    }

    // ╔═══════════════════════════════════════════════════════════════════════╗
    // ║ DistanceInput / DistanceOutput — GJK 距离查询 IO                     ║
    // ║ 计划: impl-m02 — M02 GJK 距离算法 IO                                ║
    // ║ 文档: Docs/Modules/M02/ManifoldTypes.md                            ║
    // ║ 功能: ShapeDistance 的输入和输出                                      ║
    // ╚═══════════════════════════════════════════════════════════════════════╝

    /// <summary>
    /// GJK 距离查询输入。
    /// <para>功能: 定义两个形状的 Proxy + 世界变换, 供 DistanceFunc.ShapeDistance 使用。</para>
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct DistanceInput
    {
        /// <summary>Shape A 的 GJK Proxy</summary>
        public DistanceProxy ProxyA;

        /// <summary>Shape B 的 GJK Proxy</summary>
        public DistanceProxy ProxyB;

        /// <summary>Shape A 的世界变换</summary>
        public Transform TransformA;

        /// <summary>Shape B 的世界变换</summary>
        public Transform TransformB;

        /// <summary>是否使用半径膨胀 (true=GJK 结果加入半径, false=核心距离)</summary>
        public bool UseRadii;
    }

    /// <summary>
    /// GJK 距离查询输出。
    /// <para>功能: 返回两形状间最近点对、距离值和迭代统计。</para>
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct DistanceOutput
    {
        /// <summary>Shape A 上最近点 (世界空间)</summary>
        public FVector2 PointA;

        /// <summary>Shape B 上最近点 (世界空间)</summary>
        public FVector2 PointB;

        /// <summary>两形状间距离 (Q31.32, >= 0)</summary>
        public FP Distance;

        /// <summary>GJK 迭代次数 (性能监控)</summary>
        public int Iterations;

        /// <summary>最终单纯形顶点数 [1, 3]</summary>
        public int SimplexCount;
    }

    // ╔═══════════════════════════════════════════════════════════════════════╗
    // ║ SegmentDistanceResult — 线段间距离查询结果                            ║
    // ║ 计划: impl-m02 — M02 距离查询辅助                                   ║
    // ║ 文档: Docs/Modules/M02/ManifoldTypes.md                            ║
    // ║ 功能: 两条线段之间的最近点对和距离平方                                ║
    // ╚═══════════════════════════════════════════════════════════════════════╝

    /// <summary>
    /// 两条线段之间的最近点对和距离平方。
    /// <para>功能: 线段间距离查询的结果, 用于 Capsule/Segment 碰撞预判。</para>
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct SegmentDistanceResult
    {
        /// <summary>线段 1 上的最近点</summary>
        public FVector2 Closest1;

        /// <summary>线段 2 上的最近点</summary>
        public FVector2 Closest2;

        /// <summary>线段 1 上最近点的参数 [0, 1]</summary>
        public FP Fraction1;

        /// <summary>线段 2 上最近点的参数 [0, 1]</summary>
        public FP Fraction2;

        /// <summary>最近点对的距离平方</summary>
        public FP DistanceSquared;
    }

    // ╔═══════════════════════════════════════════════════════════════════════╗
    // ║ RayCastInput / CastOutput — 射线/形状投射 IO                         ║
    // ║ 计划: impl-m02 — M02 WorldQuery 射线/投射 IO                        ║
    // ║ 文档: Docs/Modules/M02/ManifoldTypes.md                            ║
    // ║ 功能: 射线投射和形状投射的通用输入输出                                ║
    // ╚═══════════════════════════════════════════════════════════════════════╝

    /// <summary>
    /// 射线投射输入。
    /// <para>功能: 定义射线的起点、方向和最大投射比例, 供 RayCastXxx 系列函数使用。</para>
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct RayCastInput
    {
        /// <summary>射线起点 (世界空间)</summary>
        public FVector2 Origin;

        /// <summary>射线方向向量 (非归一化, 长度即最大距离的基准)</summary>
        public FVector2 Translation;

        /// <summary>最大投射比例 [0, huge), 实际距离 = |Translation| * MaxFraction</summary>
        public FP MaxFraction;

        /// <summary>
        /// 构造射线投射输入。
        /// <para>功能: 指定起点、方向和最大投射比例创建射线。</para>
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public RayCastInput(FVector2 origin, FVector2 translation, FP maxFraction)
        {
            Origin = origin;
            Translation = translation;
            MaxFraction = maxFraction;
        }
    }

    /// <summary>
    /// 射线/形状投射输出。
    /// <para>功能: 返回命中点、法线、投射比例和命中标志。</para>
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct CastOutput
    {
        /// <summary>命中点法线 (世界空间, 从被投射物体表面指出)</summary>
        public FVector2 Normal;

        /// <summary>命中点位置 (世界空间)</summary>
        public FVector2 Point;

        /// <summary>投射比例 [0, MaxFraction], 实际距离 = |Translation| * Fraction</summary>
        public FP Fraction;

        /// <summary>GJK 迭代次数 (ShapeCast 场景下有效)</summary>
        public int Iterations;

        /// <summary>是否命中</summary>
        public bool Hit;
    }

    // ╔═══════════════════════════════════════════════════════════════════════╗
    // ║ ShapeCastPairInput — GJK 形状投射配对输入                            ║
    // ║ 计划: impl-m02 — M02 GJK ShapeCast IO                              ║
    // ║ 文档: Docs/Modules/M02/ManifoldTypes.md                            ║
    // ║ 功能: 两个形状 Proxy + 变换 + 平移, 供 DistanceFunc.ShapeCast 使用   ║
    // ╚═══════════════════════════════════════════════════════════════════════╝

    /// <summary>
    /// GJK 形状投射配对输入。
    /// <para>功能: 定义 A/B 双方的 DistanceProxy + 世界变换 + B 的平移方向, 
    /// 供 DistanceFunc.ShapeCast 计算扫掠碰撞。</para>
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct ShapeCastPairInput
    {
        /// <summary>Shape A 的 GJK Proxy</summary>
        public DistanceProxy ProxyA;

        /// <summary>Shape B 的 GJK Proxy</summary>
        public DistanceProxy ProxyB;

        /// <summary>Shape A 的世界变换</summary>
        public Transform TransformA;

        /// <summary>Shape B 的世界变换</summary>
        public Transform TransformB;

        /// <summary>Shape B 的平移方向和距离</summary>
        public FVector2 TranslationB;

        /// <summary>最大投射比例 [0, huge)</summary>
        public FP MaxFraction;
    }

    // ╔═══════════════════════════════════════════════════════════════════════╗
    // ║ TOI IO 类型 — M07 CCD 连续碰撞检测                                  ║
    // ║ 计划: impl-m02 — M02 基础类型定义, M07 CCD 使用                     ║
    // ║ 文档: Docs/Modules/M07/TOIAlgorithm.md                             ║
    // ║ 功能: TimeOfImpact 算法的输入输出                                    ║
    // ╚═══════════════════════════════════════════════════════════════════════╝

    /// <summary>
    /// TOI 算法状态。
    /// <para>功能: 指示 TimeOfImpact 计算的终止原因。</para>
    /// </summary>
    public enum TOIState : byte
    {
        /// <summary>未计算</summary>
        Unknown,
        /// <summary>计算失败 (迭代超限)</summary>
        Failed,
        /// <summary>初始时刻已重叠</summary>
        Overlapped,
        /// <summary>在 [0, TMax] 区间内命中</summary>
        Hit,
        /// <summary>整个区间内分离 (无碰撞)</summary>
        Separated
    }

    /// <summary>
    /// TOI (Time of Impact) 输入。
    /// <para>功能: 定义双方的 DistanceProxy + Sweep 轨迹 + 最大时间 TMax,
    /// 供 DistanceFunc.TimeOfImpact (M07) 计算首次碰撞时刻。</para>
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct TOIInput
    {
        /// <summary>Shape A 的 GJK Proxy</summary>
        public DistanceProxy ProxyA;

        /// <summary>Shape B 的 GJK Proxy</summary>
        public DistanceProxy ProxyB;

        /// <summary>Body A 的扫掠轨迹</summary>
        public Sweep SweepA;

        /// <summary>Body B 的扫掠轨迹</summary>
        public Sweep SweepB;

        /// <summary>最大计算时间 (归一化 [0, 1])</summary>
        public FP TMax;
    }

    /// <summary>
    /// TOI (Time of Impact) 输出。
    /// <para>功能: 返回 TOI 状态和首次碰撞时刻 T。</para>
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct TOIOutput
    {
        /// <summary>TOI 计算终止状态</summary>
        public TOIState State;

        /// <summary>首次碰撞时刻 (归一化 [0, TMax])</summary>
        public FP T;
    }
}
