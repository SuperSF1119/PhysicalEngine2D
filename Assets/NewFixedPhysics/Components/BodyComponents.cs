// ═══════════════════════════════════════════════════════════════════════════════
// BodyComponents.cs
// 计划归属: impl-infra — 基础设施 (Body ECS 原型)
// 计划文件: .cursor/plans/ecs_physics_full_v1_3c2cbe30.plan.md
// 对应文档: Docs/Modules/Infrastructure/BodyArchetype.md
// 功能概述: Body 5 个 InChunk ECS 组件 (全部 32B 对齐, cache line 半宽),
//          构成 Body Chunk 的热数据 SoA 列 (160B/entity)
// ═══════════════════════════════════════════════════════════════════════════════

using System.Runtime.InteropServices;
using CustomECS;

namespace CustomECS.Physics
{
    /// <summary>
    /// Body 位置 + 旋转 (Q31.32 定点数)。BroadPhase 热路径, 每帧每 Body 必读。
    /// <para>32B = PosX(8B) + PosY(8B) + RotC(8B) + RotS(8B)</para>
    /// <para>旋转以 cos/sin 形式存储, 避免每帧三角函数计算。</para>
    /// <para>BroadPhase Pre-A 从此组件即时右移 16 位量化为 Q16.16, 消除独立 ShapeTransformQ16 组件。</para>
    /// <para>功能: 存储世界空间位置和旋转 — BroadPhase Pre-A / Phase B Gather / CCD Sweep / FinalizePositions 读写</para>
    /// <para>内存布局: SoA (字段连续列) — PhysicalComponentMemoryLayoutProvider 显式返回字段偏移,
    /// PosX[Cap] | PosY[Cap] | RotC[Cap] | RotS[Cap] 各列 64B 对齐。</para>
    /// </summary>
    [StructLayout(LayoutKind.Sequential, Size = 32)]
    public partial struct PhysTransform : IEcsComponent
    {
        /// <summary>世界位置 X (Q31.32 定点数, long = FP.RawValue)</summary>
        [SoALayout] public long PosX;
        /// <summary>世界位置 Y (Q31.32 定点数)</summary>
        [SoALayout] public long PosY;
        /// <summary>旋转余弦 cos(θ) (Q31.32 定点数)</summary>
        [SoALayout] public long RotC;
        /// <summary>旋转正弦 sin(θ) (Q31.32 定点数)</summary>
        [SoALayout] public long RotS;
    }

    /// <summary>
    /// Body 速度 + 重力缩放。积分阶段一起读 (vel += gravity * gravScale * dt)。
    /// <para>32B = LinVelX(8B) + LinVelY(8B) + AngVel(8B) + GravityScale(8B)</para>
    /// <para>合并自旧 PhysVelocity + PhysGravityScale, 减少 SoA 列数。</para>
    /// <para>功能: 速度积分 + 重力缩放 — VelocityIntegration / Gather / FinalizePositions 读写</para>
    /// <para>内存布局: SoA (字段连续列) — LinVelX[Cap] | LinVelY[Cap] | AngVel[Cap] | GravityScale[Cap]
    /// 各列 64B 对齐, 支持 SIMD 向量化积分。</para>
    /// </summary>
    [StructLayout(LayoutKind.Sequential, Size = 32)]
    public partial struct PhysMotion : IEcsComponent
    {
        /// <summary>线速度 X (Q31.32 定点数)</summary>
        [SoALayout] public long LinVelX;
        /// <summary>线速度 Y (Q31.32 定点数)</summary>
        [SoALayout] public long LinVelY;
        /// <summary>角速度 (Q31.32 定点数, rad/s)</summary>
        [SoALayout] public long AngVel;
        /// <summary>重力缩放因子 (Q31.32, 0=无重力影响, 1=标准, 可为负值)</summary>
        [SoALayout] public long GravityScale;
    }

    /// <summary>
    /// Body 逆质量 + 阻尼。Solver 和积分共读的 Body 常数参数。
    /// <para>32B = InvMass(8B) + InvInertia(8B) + LinDamping(8B) + AngDamping(8B)</para>
    /// <para>合并自旧 PhysMassInv + PhysDamping, Solver/积分阶段共读常数。</para>
    /// <para>Static body: InvMass=0, InvInertia=0 (零逆质量表示无穷大质量)。</para>
    /// <para>功能: 质量/惯量/阻尼参数 — Gather → BodySimSoA / VelocityIntegration / Solver</para>
    /// <para>内存布局: SoA (字段连续列) — InvMass[Cap] | InvInertia[Cap] | LinDamping[Cap] | AngDamping[Cap]
    /// 各列 64B 对齐。</para>
    /// </summary>
    [StructLayout(LayoutKind.Sequential, Size = 32)]
    public partial struct PhysMassProps : IEcsComponent
    {
        /// <summary>逆质量 (Q31.32, Static=0, Dynamic=1/mass)</summary>
        [SoALayout] public long InvMass;
        /// <summary>逆惯性矩 (Q31.32, Static=0)</summary>
        [SoALayout] public long InvInertia;
        /// <summary>线性阻尼系数 (Q31.32, ≥0, 越大速度衰减越快)</summary>
        [SoALayout] public long LinDamping;
        /// <summary>角阻尼系数 (Q31.32, ≥0)</summary>
        [SoALayout] public long AngDamping;
    }

    /// <summary>
    /// Body 累积力 + 力矩。ApplyForce API 写入, VelocityIntegration 消费后清零。
    /// <para>32B = ForceX(8B) + ForceY(8B) + Torque(8B) + Pad(8B)</para>
    /// <para>原 24B + 8B 对齐填充, 保证 32B cache line 半宽对齐。</para>
    /// <para>功能: 外力累积器 — ApplyForce/ApplyTorque API 写 / VelocityIntegration 读后清零</para>
    /// <para>内存布局: SoA (字段连续列) — ForceX[Cap] | ForceY[Cap] | Torque[Cap] (3列, Pad 不参与 SoA),
    /// Chunk 内占 3×Cap×8B, 相比 AoS 32B 节省 25% 空间。</para>
    /// </summary>
    [StructLayout(LayoutKind.Sequential, Size = 32)]
    public partial struct PhysForceAccum : IEcsComponent
    {
        /// <summary>累积力 X (Q31.32 定点数)</summary>
        [SoALayout] public long ForceX;
        /// <summary>累积力 Y (Q31.32 定点数)</summary>
        [SoALayout] public long ForceY;
        /// <summary>累积力矩 (Q31.32 定点数)</summary>
        [SoALayout] public long Torque;
        /// <summary>32B 对齐填充 (栈上保持 32B 结构体大小, SoA 模式下不占用 Chunk 空间)</summary>
        public long Pad;
    }

    /// <summary>
    /// Body AABB 半范围 + 配置信息。低频读, 合并减少 SoA 列数。
    /// <para>32B = HalfW(8B) + HalfH(8B) + BodyType(1B) + Flags(1B) + MotionLocks(1B) + Pad(13B)</para>
    /// <para>合并自旧 PhysExtent + PhysBodyConfig。</para>
    /// <para>SleepTimer 已移至 BodyColdData.SleepTime (M06, island 链表随机遍历更友好)。</para>
    /// <para>IsSleeping 已改为 Payload 区 SleepMask (紧跟 AliveMask, word 索引) 单一来源。</para>
    /// <para>功能: Body 类型/标志/范围 — BroadPhase / Gather / BVHRefit 读取</para>
    /// </summary>
    [StructLayout(LayoutKind.Sequential, Size = 32)]
    public struct PhysBodyState : IEcsComponent
    {
        /// <summary>AABB 半宽 (Q31.32, 所有 Shape 合并后的包络半范围)</summary>
        public long HalfW;
        /// <summary>AABB 半高 (Q31.32)</summary>
        public long HalfH;
        /// <summary>Body 类型: Dynamic(0) / Kinematic(1) / Static(2)</summary>
        public byte BodyType;
        /// <summary>Body 标志位 (PhysBodyFlags: IsBullet / AllowFastRotation / IsDisabled)</summary>
        public byte Flags;
        /// <summary>运动锁定标志 (MotionLockFlags: LockLinearX/Y / LockAngularZ)</summary>
        public byte MotionLocks;
        /// <summary>对齐填充</summary>
        public byte Pad0;
        /// <summary>对齐填充 (4B)</summary>
        public int Pad1;
        /// <summary>对齐填充 (8B, 回收自 SleepTimer, 留作未来扩展)</summary>
        public long Pad2;
    }
}
