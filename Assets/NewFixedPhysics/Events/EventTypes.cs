// ═══════════════════════════════════════════════════════════════════════════════
// EventTypes.cs
// 计划归属: impl-m04 — M04 事件系统 (事件结构体定义)
// 计划文件: .cursor/plans/ecs_physics_full_v1_3c2cbe30.plan.md
// 对应文档: Docs/Modules/M04/EventTypes.md
// 功能概述: 定义框架产生的 6 种物理事件结构体 + 3 种用户消费视图 struct。
//          全部 blittable unmanaged struct, [StructLayout(Sequential)], 零 GC。
//          事件由 EventCollectorJob (#13) 和 BodyMoveCollectorJob (#14) 填充,
//          用户通过 PhysicsWorld.Get*Events() 获取 ReadOnly 视图消费。
// ═══════════════════════════════════════════════════════════════════════════════

using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Unity.Collections;

namespace CustomECS.Physics
{
    // ╔═══════════════════════════════════════════════════════════════════════╗
    // ║ FRot — 标量旋转 (Cos + Sin, 16B)                                    ║
    // ║ 计划: impl-m04 — BodyMoveEvent 需要的旋转表达                       ║
    // ║ 功能: 以 cos/sin 形式存储旋转, 避免三角函数逆向; 对齐 PhysTransform  ║
    // ╚═══════════════════════════════════════════════════════════════════════╝

    /// <summary>
    /// 定点数 2D 旋转 (cos, sin 形式)。16B = FP(8B) × 2。
    /// <para>对齐 PhysTransform 的 RotC/RotS 字段, 公共 API 使用此类型传递旋转。</para>
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct FRot
    {
        /// <summary>旋转角余弦 cos(θ) (Q31.32 定点数)</summary>
        public FP Cos;

        /// <summary>旋转角正弦 sin(θ) (Q31.32 定点数)</summary>
        public FP Sin;

        /// <summary>
        /// 从 cos/sin 构造旋转。
        /// <para>功能: 从 PhysTransform SoA (RotC/RotS) 构建公共 API 旋转值。</para>
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public FRot(FP cos, FP sin)
        {
            Cos = cos;
            Sin = sin;
        }

        /// <summary>单位旋转 (θ=0: cos=1, sin=0)</summary>
        public static readonly FRot Identity = new FRot(FP.One, FP.Zero);
    }

    // ╔═══════════════════════════════════════════════════════════════════════╗
    // ║ ContactBeginTouchEvent — 接触开始事件                                ║
    // ║ 计划: impl-m04 — M04 Contact 事件                                   ║
    // ║ 文档: Docs/Modules/M04/EventTypes.md §1                            ║
    // ║ 功能: 两个非 Sensor 形状从非接触变为接触时产生                       ║
    // ╚═══════════════════════════════════════════════════════════════════════╝

    /// <summary>
    /// 两个非 Sensor 形状从非接触变为接触时产生。
    /// <para>仅当至少一方 shape 设置了 EnableContactEvents 标志时产生。</para>
    /// <para>大小: 16B (2 × ShapeHandle 8B)</para>
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct ContactBeginTouchEvent
    {
        /// <summary>碰撞对 Shape A 的句柄</summary>
        public ShapeHandle ShapeA;

        /// <summary>碰撞对 Shape B 的句柄</summary>
        public ShapeHandle ShapeB;
    }

    // ╔═══════════════════════════════════════════════════════════════════════╗
    // ║ ContactEndTouchEvent — 接触结束事件                                  ║
    // ║ 计划: impl-m04 — M04 Contact 事件                                   ║
    // ║ 文档: Docs/Modules/M04/EventTypes.md §2                            ║
    // ║ 功能: 两个非 Sensor 形状从接触变为非接触时产生; 也在销毁时补发       ║
    // ╚═══════════════════════════════════════════════════════════════════════╝

    /// <summary>
    /// 两个非 Sensor 形状从接触变为非接触时产生。
    /// <para>也在 shape/body 销毁时为活跃接触补发。</para>
    /// <para>大小: 16B (2 × ShapeHandle 8B)</para>
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct ContactEndTouchEvent
    {
        /// <summary>碰撞对 Shape A 的句柄</summary>
        public ShapeHandle ShapeA;

        /// <summary>碰撞对 Shape B 的句柄</summary>
        public ShapeHandle ShapeB;
    }

    // ╔═══════════════════════════════════════════════════════════════════════╗
    // ║ ContactHitEvent — 碰撞冲击事件                                       ║
    // ║ 计划: impl-m04 — M04 Hit 事件                                       ║
    // ║ 文档: Docs/Modules/M04/EventTypes.md §3                            ║
    // ║ 功能: 碰撞冲量超过 HitEventThreshold 时产生, 用于音效/粒子/伤害     ║
    // ╚═══════════════════════════════════════════════════════════════════════╝

    /// <summary>
    /// 碰撞冲量超过 HitEventThreshold 时产生。
    /// <para>用于触发音效、粒子、伤害判定等。</para>
    /// <para>ApproachSpeed: 所有接触点中最大法向冲量 (近似接近速度)。</para>
    /// <para>大小: 56B</para>
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct ContactHitEvent
    {
        /// <summary>碰撞对 Shape A 的句柄 (8B)</summary>
        public ShapeHandle ShapeA;

        /// <summary>碰撞对 Shape B 的句柄 (8B)</summary>
        public ShapeHandle ShapeB;

        /// <summary>碰撞点 (世界坐标, 使用第一个接触点) (16B)</summary>
        public FVector2 Point;

        /// <summary>碰撞法线 (从 A 指向 B, 世界空间) (16B)</summary>
        public FVector2 Normal;

        /// <summary>最大法向冲量 (所有接触点中最大值, Q31.32) (8B)</summary>
        public FP ApproachSpeed;
    }

    // ╔═══════════════════════════════════════════════════════════════════════╗
    // ║ SensorBeginTouchEvent — Sensor 重叠开始事件                          ║
    // ║ 计划: impl-m04 — M04 Sensor 事件                                    ║
    // ║ 文档: Docs/Modules/M04/EventTypes.md §4                            ║
    // ║ 功能: Sensor 形状与 Visitor 形状首次重叠时产生                       ║
    // ╚═══════════════════════════════════════════════════════════════════════╝

    /// <summary>
    /// Sensor 形状与 Visitor 形状首次重叠时产生。
    /// <para>SensorShapeId 始终是标记为 IsSensor 的那个。</para>
    /// <para>若两者都是 Sensor, 不产生事件。</para>
    /// <para>大小: 16B (2 × ShapeHandle 8B)</para>
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct SensorBeginTouchEvent
    {
        /// <summary>Sensor 方 Shape 句柄</summary>
        public ShapeHandle SensorShapeId;

        /// <summary>非 Sensor 方 (Visitor) Shape 句柄</summary>
        public ShapeHandle VisitorShapeId;
    }

    // ╔═══════════════════════════════════════════════════════════════════════╗
    // ║ SensorEndTouchEvent — Sensor 重叠结束事件                            ║
    // ║ 计划: impl-m04 — M04 Sensor 事件                                    ║
    // ║ 文档: Docs/Modules/M04/EventTypes.md §5                            ║
    // ║ 功能: Sensor 形状与 Visitor 形状从重叠变为分离时产生; 销毁时补发     ║
    // ╚═══════════════════════════════════════════════════════════════════════╝

    /// <summary>
    /// Sensor 形状与 Visitor 形状从重叠变为分离时产生。
    /// <para>也在 shape/body 销毁时为活跃重叠补发。</para>
    /// <para>大小: 16B (2 × ShapeHandle 8B)</para>
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct SensorEndTouchEvent
    {
        /// <summary>Sensor 方 Shape 句柄</summary>
        public ShapeHandle SensorShapeId;

        /// <summary>非 Sensor 方 (Visitor) Shape 句柄</summary>
        public ShapeHandle VisitorShapeId;
    }

    // ╔═══════════════════════════════════════════════════════════════════════╗
    // ║ BodyMoveEvent — Body 位移事件                                        ║
    // ║ 计划: impl-m04 — M04 Body 移动事件                                  ║
    // ║ 文档: Docs/Modules/M04/EventTypes.md §6                            ║
    // ║ 功能: 每帧每个 awake body 产生, 供渲染侧同步 transform              ║
    // ╚═══════════════════════════════════════════════════════════════════════╝

    /// <summary>
    /// 每帧每个 awake body 产生一个 BodyMoveEvent。
    /// <para>用于渲染侧同步 transform (视觉 interpolation 的源数据)。</para>
    /// <para>FellAsleep: body 在本步从 awake → sleep (由 M06 SleepSystem 设置)。</para>
    /// <para>大小: 48B</para>
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct BodyMoveEvent
    {
        /// <summary>世界坐标位置 (16B, Q31.32)</summary>
        public FVector2 Position;

        /// <summary>旋转 (16B, cos/sin 形式)</summary>
        public FRot Rotation;

        /// <summary>Body 句柄 (8B, 含 EcsEntity + WorldIndex)</summary>
        public BodyHandle BodyId;

        /// <summary>
        /// 是否在本步进入休眠 (4B, 0=false, 1=true)。
        /// <para>使用 int 而非 bool 避免 blittable 问题。</para>
        /// <para>用户可根据此标志停止插值、切换渲染状态等。</para>
        /// </summary>
        public int FellAsleep;

        /// <summary>对齐填充 (4B), 确保结构体总大小 48B</summary>
        private int _pad0;
    }

    // ╔═══════════════════════════════════════════════════════════════════════╗
    // ║ ContactEvents — 接触事件消费视图                                     ║
    // ║ 计划: impl-m04 — M04 用户侧事件消费 API                             ║
    // ║ 文档: Docs/Modules/M04/EventConsumerAPI.md §ContactEvents           ║
    // ║ 功能: PhysicsWorld.GetContactEvents() 返回值, 只读零分配视图         ║
    // ╚═══════════════════════════════════════════════════════════════════════╝

    /// <summary>
    /// 当前帧的接触事件集合。只读视图, 下次 Step 后失效。
    /// <para>通过 PhysicsWorld.GetContactEvents() 获取。</para>
    /// <para>零分配: 内部为 NativeArray 子切片, 无复制。</para>
    /// </summary>
    public struct ContactEvents
    {
        /// <summary>本帧新开始的接触 (非 Sensor)</summary>
        public NativeArray<ContactBeginTouchEvent>.ReadOnly BeginEvents;

        /// <summary>接触开始事件数量</summary>
        public int BeginCount;

        /// <summary>本帧结束的接触 (非 Sensor)</summary>
        public NativeArray<ContactEndTouchEvent>.ReadOnly EndEvents;

        /// <summary>接触结束事件数量</summary>
        public int EndCount;

        /// <summary>本帧碰撞冲击事件 (冲量 > HitEventThreshold)</summary>
        public NativeArray<ContactHitEvent>.ReadOnly HitEvents;

        /// <summary>碰撞冲击事件数量</summary>
        public int HitCount;
    }

    // ╔═══════════════════════════════════════════════════════════════════════╗
    // ║ SensorEvents — Sensor 事件消费视图                                   ║
    // ║ 计划: impl-m04 — M04 用户侧事件消费 API                             ║
    // ║ 文档: Docs/Modules/M04/EventConsumerAPI.md §SensorEvents            ║
    // ║ 功能: PhysicsWorld.GetSensorEvents() 返回值, 只读零分配视图          ║
    // ╚═══════════════════════════════════════════════════════════════════════╝

    /// <summary>
    /// 当前帧的 Sensor 事件集合。只读视图。
    /// <para>通过 PhysicsWorld.GetSensorEvents() 获取。</para>
    /// </summary>
    public struct SensorEvents
    {
        /// <summary>Sensor 与 Visitor 开始重叠</summary>
        public NativeArray<SensorBeginTouchEvent>.ReadOnly BeginEvents;

        /// <summary>开始重叠事件数量</summary>
        public int BeginCount;

        /// <summary>Sensor 与 Visitor 结束重叠</summary>
        public NativeArray<SensorEndTouchEvent>.ReadOnly EndEvents;

        /// <summary>结束重叠事件数量</summary>
        public int EndCount;
    }

    // ╔═══════════════════════════════════════════════════════════════════════╗
    // ║ BodyEvents — Body 移动事件消费视图                                   ║
    // ║ 计划: impl-m04 — M04 用户侧事件消费 API                             ║
    // ║ 文档: Docs/Modules/M04/EventConsumerAPI.md §BodyEvents              ║
    // ║ 功能: PhysicsWorld.GetBodyEvents() 返回值, 只读零分配视图            ║
    // ╚═══════════════════════════════════════════════════════════════════════╝

    /// <summary>
    /// 当前帧所有 awake body 的 transform 更新。只读视图。
    /// <para>通过 PhysicsWorld.GetBodyEvents() 获取。</para>
    /// </summary>
    public struct BodyEvents
    {
        /// <summary>所有 awake body 的最终 transform</summary>
        public NativeArray<BodyMoveEvent>.ReadOnly MoveEvents;

        /// <summary>Body 移动事件数量</summary>
        public int MoveCount;
    }
}
