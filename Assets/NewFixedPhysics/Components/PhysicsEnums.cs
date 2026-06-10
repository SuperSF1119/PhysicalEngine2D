// ═══════════════════════════════════════════════════════════════════════════════
// PhysicsEnums.cs
// 计划归属: impl-infra — 基础设施
// 计划文件: .cursor/plans/ecs_physics_full_v1_3c2cbe30.plan.md
// 对应文档: Docs/Modules/Infrastructure/BodyArchetype.md
// 功能概述: 物理系统全局枚举定义 (BodyType / ShapeType / JointType / 标志位)
// ═══════════════════════════════════════════════════════════════════════════════

using System;

namespace CustomECS.Physics
{
    /// <summary>
    /// 刚体类型。决定了 Body 在物理模拟中的行为。
    /// <para>Dynamic: 完全受力/碰撞/约束驱动 (质量 > 0)</para>
    /// <para>Kinematic: 用户直接设定速度驱动, 不受力和碰撞影响, 但会推动 Dynamic body</para>
    /// <para>Static: 不移动, 不参与速度积分, 不参与 Island 构建, 零逆质量</para>
    /// <para>对标 Box2D v3 b2BodyType。</para>
    /// </summary>
    public enum BodyType : byte
    {
        /// <summary>完全动力学 Body, 受力/碰撞/约束驱动</summary>
        Dynamic = 0,
        /// <summary>运动学 Body, 用户驱动速度, 推动 Dynamic body</summary>
        Kinematic = 1,
        /// <summary>静态 Body, 不移动, 质量无穷大</summary>
        Static = 2,
    }

    /// <summary>
    /// 碰撞形状类型。决定了 Body Chunk 中 InChunk 几何组件 (*Geo_N) 的类型。
    /// <para>每种类型有独立大小的 SoA 列 (全部 32B 倍数对齐), 不同类型组合形成不同 Archetype。</para>
    /// <para>对标 Box2D v3 b2ShapeType。</para>
    /// </summary>
    public enum ShapeType : byte
    {
        /// <summary>圆形, CircleGeo_N (32B)</summary>
        Circle = 0,
        /// <summary>胶囊体, CapsuleGeo_N (64B)</summary>
        Capsule = 1,
        /// <summary>线段, SegmentGeo_N (32B)</summary>
        Segment = 2,
        /// <summary>凸多边形 (最多 8 顶点), PolygonGeo_N (288B)</summary>
        Polygon = 3,
        /// <summary>链段 (含 Ghost 顶点), ChainSegGeo_N (96B)</summary>
        ChainSegment = 4,
    }

    /// <summary>
    /// 关节类型。与 Box2D v3 b2JointType 对齐 (字母序)。
    /// <para>7 种关节类型各自拥有独立的 SoA Pool (JointStore 内)。</para>
    /// <para>数值用于 JointHandle 编码 (3 bit)、PackedJointRef 编码、Per-Type Pool 分发。</para>
    /// </summary>
    public enum JointType : byte
    {
        /// <summary>距离关节: 保持两锚点间的距离约束</summary>
        Distance = 0,
        /// <summary>电机关节: 驱动到目标相对位姿</summary>
        Motor = 1,
        /// <summary>鼠标关节: 拖拽 Body 到目标点</summary>
        Mouse = 2,
        /// <summary>滑动关节: 限制一个 Body 沿指定轴线性移动</summary>
        Prismatic = 3,
        /// <summary>铰链关节: 限制两 Body 绕共同锚点旋转</summary>
        Revolute = 4,
        /// <summary>焊接关节: 刚性连接两 Body (可带弹簧)</summary>
        Weld = 5,
        /// <summary>车轮关节: 悬架弹簧 + 驱动电机</summary>
        Wheel = 6,
        /// <summary>类型数量哨兵 (不可用于实例化关节)</summary>
        Count = 7,
    }

    /// <summary>
    /// Body InChunk 标志位, 存储在 <see cref="PhysBodyState"/>.Flags。
    /// <para>仅包含创建时设定的不变标志 (SIMD Chunk 迭代可见)。</para>
    /// <para>每帧可变标志 (IsSpeedCapped/IsFast) 存储在 BodySimSoA (瞬态 SoA),
    /// 避免 TGS 子步内写回 Chunk 造成 cache line 脏化。</para>
    /// <para>对标 Box2D v3 per-body 标志。</para>
    /// </summary>
    [Flags]
    public enum PhysBodyFlags : byte
    {
        None = 0,
        /// <summary>CCD bullet body, 启用连续碰撞检测 (M07)</summary>
        IsBullet = 1 << 0,
        /// <summary>
        /// 跳过角速度钳制。仅用于以 body 原点为中心的圆形形状 (如车轮):
        /// 圆形旋转不改变碰撞包络, 隧穿风险为零。
        /// 对应 Box2D v3 b2_allowFastRotation。
        /// </summary>
        AllowFastRotation = 1 << 1,
        /// <summary>
        /// Body 已禁用 (不参与碰撞/求解/事件, 数据保留可重新启用)。
        /// 冗余存储 (BodyColdFlags.IsDisabled 为权威来源)。
        /// </summary>
        IsDisabled = 1 << 2,
    }

    /// <summary>
    /// 运动锁定标志, 存储在 <see cref="PhysBodyState"/>.MotionLocks。
    /// <para>替代旧 FixedRotation 单标志, 支持更精细的运动轴锁定。</para>
    /// <para>锁定后对应速度分量在 Setter 和 Solver (IntegrateVelocities) 中均被归零。</para>
    /// <para>对标 Box2D v3 b2MotionLocks。</para>
    /// </summary>
    [Flags]
    public enum MotionLockFlags : byte
    {
        None = 0,
        /// <summary>锁定 X 轴线速度</summary>
        LockLinearX = 1 << 0,
        /// <summary>锁定 Y 轴线速度</summary>
        LockLinearY = 1 << 1,
        /// <summary>锁定角速度 (等效于旧 FixedRotation)</summary>
        LockAngularZ = 1 << 2,
    }

    /// <summary>
    /// Body 冷数据标志位, 存储在 BodyColdData.Flags (SideStoreBlock IndexMapped 模式)。
    /// <para>对齐 Box2D v3 per-body 标志。低频随机访问场景使用。</para>
    /// </summary>
    [Flags]
    public enum BodyColdFlags : byte
    {
        None = 0,
        /// <summary>M06 DFS 分裂时的临时遍历标记 (帧内使用后清除)</summary>
        IsMarked = 1 << 0,
        /// <summary>M06 per-body 休眠开关 (false = 该 body 永不休眠)</summary>
        EnableSleep = 1 << 1,
        /// <summary>
        /// M04 Body 位移事件开关 (opt-in, 默认 false)。
        /// 设为 true 时, #14 BodyMoveCollectorJob 在该 body 位置变化时产出 BodyMoveEvent。
        /// </summary>
        EnableMoveEvents = 1 << 2,
        /// <summary>
        /// Body 已禁用 (权威来源)。PhysBodyState.Flags.IsDisabled 为冗余副本。
        /// </summary>
        IsDisabled = 1 << 3,
    }

    /// <summary>
    /// ShapeBP 标志位, 存储在 <see cref="ShapeBP"/>.Flags (Companion Chunk)。
    /// <para>M08 Sensor + M04 事件开关。BroadPhase/NarrowPhase 热路径读取。</para>
    /// </summary>
    [Flags]
    public enum ShapeBPFlags : byte
    {
        None = 0,
        /// <summary>M08 Sensor 标志: 仅产生事件, 不参与碰撞求解</summary>
        IsSensor = 1 << 0,
        /// <summary>M04 启用 Contact Begin/End 事件</summary>
        EnableContactEvents = 1 << 1,
        /// <summary>M04 启用 Sensor Begin/End 事件</summary>
        EnableSensorEvents = 1 << 2,
        /// <summary>M04 启用 Hit 事件 (碰撞冲量超阈值)</summary>
        EnableHitEvents = 1 << 3,
        /// <summary>M04 启用 PreSolve 回调</summary>
        EnablePreSolveEvents = 1 << 4,
        /// <summary>
        /// M08 精确 Sensor 重叠检测: 使用 GJK distance 替代真实世界 AABB 重叠。
        /// <para>默认 false (真实世界 AABB): 从 DistanceProxy + Transform 即时计算双方精确世界 AABB
        /// (非 BroadPhase FatAABB), 比较 AABB 是否相交。~30 cycles/pair。</para>
        /// <para>设为 true 时: NarrowPhasePerCellJob Sensor 分支调用 SensorOverlap.TestShapeOverlap
        /// (DistanceFunc.ShapeDistance GJK), distance &lt;= 0 才视为重叠。~100-200 cycles/pair。
        /// 适用于小型 Sensor + 复杂形状需要精确检测的场景。</para>
        /// <para>对标 Box2D v3 sensor.c b2SensorQueryCallback 的 GJK distance 检测。</para>
        /// </summary>
        PreciseSensor = 1 << 5,
    }
}
