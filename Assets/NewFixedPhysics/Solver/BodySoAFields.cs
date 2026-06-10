// ═══════════════════════════════════════════════════════════════════════════════
// BodySoAFields.cs
// 计划归属: impl-m03b — M03B TGS 子步求解 + 图着色 (完整字段定义)
// 计划文件: .cursor/plans/ecs_physics_full_v1_3c2cbe30.plan.md
// 对应文档: Docs/Modules/M03/BodyStateSoA.md + Docs/Modules/M03/BodySimSoA.md
// 功能概述: Solver 瞬态 SoA 字段索引常量。
//          BodyStateFields — 速度+delta (56B/body, 7 × 8B long);
//          BodySimFields   — 质量/阻尼/力/Transform/标志 (15 字段, 混合尺寸)。
//          用于 BodyStateSoA / BodySimSoA 的 SideStoreBlock Transient 模式初始化。
// ═══════════════════════════════════════════════════════════════════════════════

namespace CustomECS.Physics
{
    /// <summary>
    /// BodyStateSoA 字段索引常量 (Transient 模式)。
    /// <para>存储 Solver 过程中的速度 + 增量位移/旋转, 56B/body (7 × 8B long)。</para>
    /// <para>SimIndex 0 为哨兵 (全零, DeltaRotationC = FP.One, Static body 引用此处)。</para>
    /// <para>功能: 定义 BodyStateSoA 各 SoA 数组在 SideStoreBlock 中的字段索引,
    /// BodyStateSoA.Create 通过 SideStoreSchema 使用此定义。</para>
    /// </summary>
    public static class BodyStateFields
    {
        /// <summary>线速度 X (8B, Q31.32)。
        /// <para>功能: TGS 子步全程 R/W — IntegrateVel 写, Solve/WarmStart/Restitution R/W。</para></summary>
        public const int VelocityX = 0;

        /// <summary>线速度 Y (8B, Q31.32)。
        /// <para>功能: 同 VelocityX。</para></summary>
        public const int VelocityY = 1;

        /// <summary>角速度 (8B, Q31.32, rad/s)。
        /// <para>功能: 同 VelocityX。</para></summary>
        public const int AngularVelocity = 2;

        /// <summary>增量位移 X (8B, Q31.32)。子步积分累积, Gather 时初始化为 0。
        /// <para>功能: IntegratePos 写, Solve 读 (计算分离量 s), Scatter 读 (写回 ECS)。</para></summary>
        public const int DeltaPositionX = 3;

        /// <summary>增量位移 Y (8B, Q31.32)。
        /// <para>功能: 同 DeltaPositionX。</para></summary>
        public const int DeltaPositionY = 4;

        /// <summary>增量旋转 cos (8B, Q31.32)。Gather 时初始化为 FP.One (cos(0)=1)。
        /// <para>功能: IntegratePos 写 (旋转合成), Solve 读 (锚点旋转), Scatter 读。</para></summary>
        public const int DeltaRotationC = 5;

        /// <summary>增量旋转 sin (8B, Q31.32)。Gather 时初始化为 0 (sin(0)=0)。
        /// <para>功能: 同 DeltaRotationC。</para></summary>
        public const int DeltaRotationS = 6;

        /// <summary>字段总数。7 字段 × 8B = 56B/body。</summary>
        public const int FieldCount = 7;

        /// <summary>
        /// 各字段元素大小数组 (字节)。传入 SideStoreSchema.Create (Transient 模式)。
        /// <para>全部为 8B (long, Q31.32 定点数), 自然 8B 对齐。</para>
        /// </summary>
        public static readonly int[] ElemSizes = new int[FieldCount]
        {
            sizeof(long), // 0: VelocityX
            sizeof(long), // 1: VelocityY
            sizeof(long), // 2: AngularVelocity
            sizeof(long), // 3: DeltaPositionX
            sizeof(long), // 4: DeltaPositionY
            sizeof(long), // 5: DeltaRotationC
            sizeof(long), // 6: DeltaRotationS
        };
    }

    /// <summary>
    /// BodySimSoA 字段索引常量 (Transient 模式)。
    /// <para>存储 Solver 过程中的质量/阻尼/力/Transform/标志, 15 字段, 混合尺寸。</para>
    /// <para>每 Body: 12×8B (long) + 2×1B (byte) + 1×4B (int) = 102B (SoA 各数组独立分配, 无 struct padding)。</para>
    /// <para>SimIndex 0 为哨兵 (InvMass=0, InvInertia=0, 全部字段为零)。</para>
    /// <para>功能: 定义 BodySimSoA 各 SoA 数组在 SideStoreBlock 中的字段索引。</para>
    /// </summary>
    public static class BodySimFields
    {
        // ═══════ 帧起始变换 (来自 PhysTransform, ConstraintPrepare 只读) ═══════

        /// <summary>帧起始位置 X (8B, Q31.32)。Gather 时从 ECS PhysTransform 复制。
        /// <para>功能: ConstraintPrepare 读 — 计算世界锚点。</para></summary>
        public const int PosX = 0;

        /// <summary>帧起始位置 Y (8B, Q31.32)。
        /// <para>功能: 同 PosX。</para></summary>
        public const int PosY = 1;

        /// <summary>帧起始旋转余弦 (8B, Q31.32)。
        /// <para>功能: ConstraintPrepare 读 — 旋转锚点到世界空间。</para></summary>
        public const int RotC = 2;

        /// <summary>帧起始旋转正弦 (8B, Q31.32)。
        /// <para>功能: 同 RotC。</para></summary>
        public const int RotS = 3;

        // ═══════ 质量属性 (来自 PhysMassProps) ═══════

        /// <summary>逆质量 (8B, Q31.32)。Static/Kinematic = 0。
        /// <para>功能: ConstraintPrepare 缓存到 FPW4; IntegrateVel 读 (力→速度)。</para></summary>
        public const int InvMass = 4;

        /// <summary>逆惯性 (8B, Q31.32)。Static/Kinematic = 0。
        /// <para>功能: 同 InvMass。</para></summary>
        public const int InvInertia = 5;

        // ═══════ 阻尼 (来自 PhysMassProps, per-body) ═══════

        /// <summary>线性阻尼系数 (8B, Q31.32)。
        /// <para>功能: IntegrateVel 读 — Padé 阻尼近似 linDamp = 1/(1+h*LinDamping)。</para></summary>
        public const int LinDamping = 6;

        /// <summary>角阻尼系数 (8B, Q31.32)。
        /// <para>功能: IntegrateVel 读 — Padé 阻尼近似 angDamp = 1/(1+h*AngDamping)。</para></summary>
        public const int AngDamping = 7;

        // ═══════ 重力 (来自 PhysMotion) ═══════

        /// <summary>重力缩放因子 (8B, Q31.32)。Static = 0。
        /// <para>功能: IntegrateVel 读 — dv += h * gravityScale * gravity。</para></summary>
        public const int GravityScale = 8;

        // ═══════ 累积力 (来自 PhysForceAccum, Scatter 时清零) ═══════

        /// <summary>累积外力 X (8B, Q31.32)。
        /// <para>功能: IntegrateVel 读 — dv += h * invMass * forceX。Scatter 后清零。</para></summary>
        public const int ForceX = 9;

        /// <summary>累积外力 Y (8B, Q31.32)。
        /// <para>功能: 同 ForceX。</para></summary>
        public const int ForceY = 10;

        /// <summary>累积力矩 (8B, Q31.32)。
        /// <para>功能: IntegrateVel 读 — dw += h * invInertia * torque。Scatter 后清零。</para></summary>
        public const int Torque = 11;

        // ═══════ 标志 (来自 PhysBodyState.Flags) ═══════

        /// <summary>Body 标志位 (1B)。bit0=IsBullet, bit1=FixedRotation, bit2=AllowFastRotation。
        /// <para>功能: IntegrateVel 读 (角速度钳制跳过 AllowFastRotation); CCD 读 (IsBullet)。</para></summary>
        public const int Flags = 12;

        // ═══════ 每帧可变 (TGS 内写) ═══════

        /// <summary>本帧速度是否被钳制 (1B)。IntegrateVel 写, CCD 读, Finalize 清零。
        /// <para>功能: CCD 收集高速 body 条件: (IsBullet || IsSpeedCapped)。</para></summary>
        public const int IsSpeedCapped = 13;

        // ═══════ 映射 (Gather 时建立) ═══════

        /// <summary>simIndex → entityIndex 反向映射 (4B, int)。Scatter 用于写回 ECS Chunks。
        /// <para>功能: ScatterFinalizeJob 通过 SimToEntity[simIndex] 定位 ECS entity。</para></summary>
        public const int SimToEntity = 14;

        /// <summary>字段总数。15 字段: 12×8B + 2×1B + 1×4B = 102B/body。</summary>
        public const int FieldCount = 15;

        /// <summary>
        /// 各字段元素大小数组 (字节)。传入 SideStoreSchema.Create (Transient 模式)。
        /// <para>混合尺寸: 12 个 long (8B) + 2 个 byte (1B) + 1 个 int (4B)。</para>
        /// </summary>
        public static readonly int[] ElemSizes = new int[FieldCount]
        {
            sizeof(long), //  0: PosX
            sizeof(long), //  1: PosY
            sizeof(long), //  2: RotC
            sizeof(long), //  3: RotS
            sizeof(long), //  4: InvMass
            sizeof(long), //  5: InvInertia
            sizeof(long), //  6: LinDamping
            sizeof(long), //  7: AngDamping
            sizeof(long), //  8: GravityScale
            sizeof(long), //  9: ForceX
            sizeof(long), // 10: ForceY
            sizeof(long), // 11: Torque
            sizeof(byte), // 12: Flags
            sizeof(byte), // 13: IsSpeedCapped
            sizeof(int),  // 14: SimToEntity
        };
    }
}
