// ═══════════════════════════════════════════════════════════════════════════════
// BodySimSoA.cs
// 计划归属: impl-m03b — M03B TGS 子步求解 + 图着色
// 计划文件: .cursor/plans/ecs_physics_full_v1_3c2cbe30.plan.md
// 对应文档: Docs/Modules/M03/BodySimSoA.md
// 功能概述: 求解器瞬态 Body 常量的 **视图 struct** (质量/阻尼/力/Transform/标志)。
//          不持有内存: 指针从 PhysicsWorld.BodySimBlock (SideStoreBlock Transient) 提取。
//          SideStoreBlock 由统一 ChunkAllocator 管理, 本 struct 仅缓存类型化指针。
//          每帧 GatherSystem 从 SideStoreBlock 重建视图 (FromBlock), 设置 Count。
//          Island-segmented SoA 布局: 按 island 分段连续排列。
//          Index 0 = 哨兵 body (NullSimIndex): InvMass=0, InvInertia=0 → 冲量无效果。
//          102B/body (12×8B + 2×1B + 1×4B), 10K bodies = ~1 MB。
// ═══════════════════════════════════════════════════════════════════════════════

using System.Runtime.CompilerServices;
using Unity.Collections.LowLevel.Unsafe;

namespace CustomECS.Physics
{
    /// <summary>
    /// 求解器瞬态 Body 常量的视图 (质量/阻尼/力/Transform/标志)。
    /// <para><b>不持有内存</b>: 所有指针从 <c>PhysicsWorld.BodySimBlock</c> (SideStoreBlock Transient)
    /// 通过 <see cref="FromBlock"/> 提取。SideStoreBlock 由统一 ChunkAllocator 管理。</para>
    /// <para>每帧 GatherSystem 调用 <see cref="FromBlock"/> 重建视图并设置 <see cref="Count"/>。
    /// SideStoreBlock 扩容后指针可能变化, 必须重新 FromBlock。</para>
    /// <para>与 <see cref="BodyStateSoA"/> 访问模式互补: BodySimSoA 在 TGS 内几乎不写 (只有
    /// IsSpeedCapped 在 IntegrateVel 写), 属于 Read-Heavy; BodyStateSoA 高频写。
    /// 分离存储使 Solve 热循环的 cache line 不被 Sim 冷数据污染。</para>
    /// <para>Index 0 为哨兵 body (NullSimIndex): InvMass=InvInertia=0, 所有字段为零,
    /// 使 Static body 在求解时无需特殊分支。</para>
    /// </summary>
    public unsafe struct BodySimSoA
    {
        // ═════════ 帧起始变换 (Gather 从 ECS → SoA, ConstraintPrepare 只读) ═════════

        /// <summary>帧起始位置 X [Capacity] (Q31.32)。
        /// <para>功能: ConstraintPrepare 读 — 计算世界空间锚点 (pos + Rot*localAnchor)。</para></summary>
        [NativeDisableUnsafePtrRestriction] public long* PosX;

        /// <summary>帧起始位置 Y [Capacity] (Q31.32)。
        /// <para>功能: 同 PosX。</para></summary>
        [NativeDisableUnsafePtrRestriction] public long* PosY;

        /// <summary>帧起始旋转余弦 [Capacity] (Q31.32)。
        /// <para>功能: ConstraintPrepare 读 — 旋转锚点到世界空间。</para></summary>
        [NativeDisableUnsafePtrRestriction] public long* RotC;

        /// <summary>帧起始旋转正弦 [Capacity] (Q31.32)。
        /// <para>功能: 同 RotC。</para></summary>
        [NativeDisableUnsafePtrRestriction] public long* RotS;

        // ═════════ 质量属性 (来自 PhysMassProps, Read-only in TGS) ═════════

        /// <summary>逆质量 [Capacity] (Q31.32)。Static/Kinematic = 0。
        /// <para>功能: ConstraintPrepare — 缓存到 FPW4 通道; IntegrateVel — force → dv。</para></summary>
        [NativeDisableUnsafePtrRestriction] public long* InvMass;

        /// <summary>逆惯性 [Capacity] (Q31.32)。Static/Kinematic = 0。
        /// <para>功能: 同 InvMass。</para></summary>
        [NativeDisableUnsafePtrRestriction] public long* InvInertia;

        // ═════════ 阻尼 (来自 PhysMassProps, per-body) ═════════

        /// <summary>线性阻尼系数 [Capacity] (Q31.32)。
        /// <para>功能: IntegrateVel 读 — linDamp = 1/(1 + h*LinDamping)。</para></summary>
        [NativeDisableUnsafePtrRestriction] public long* LinDamping;

        /// <summary>角阻尼系数 [Capacity] (Q31.32)。
        /// <para>功能: IntegrateVel 读 — angDamp = 1/(1 + h*AngDamping)。</para></summary>
        [NativeDisableUnsafePtrRestriction] public long* AngDamping;

        // ═════════ 重力 ═════════

        /// <summary>重力缩放因子 [Capacity] (Q31.32)。Static = 0。
        /// <para>功能: IntegrateVel 读 — dv += h * gravityScale * gravity。</para></summary>
        [NativeDisableUnsafePtrRestriction] public long* GravityScale;

        // ═════════ 累积力 (IntegrateVel 读, Scatter 后清零) ═════════

        /// <summary>累积外力 X [Capacity] (Q31.32)。
        /// <para>功能: IntegrateVel 读 — dv += h * invMass * forceX。Scatter 后清零。</para></summary>
        [NativeDisableUnsafePtrRestriction] public long* ForceX;

        /// <summary>累积外力 Y [Capacity] (Q31.32)。
        /// <para>功能: 同 ForceX。</para></summary>
        [NativeDisableUnsafePtrRestriction] public long* ForceY;

        /// <summary>累积力矩 [Capacity] (Q31.32)。
        /// <para>功能: IntegrateVel 读 — dw += h * invInertia * torque。Scatter 后清零。</para></summary>
        [NativeDisableUnsafePtrRestriction] public long* Torque;

        // ═════════ 标志 ═════════

        /// <summary>Body 标志位 [Capacity] (1B)。bit0=IsBullet, bit1=FixedRotation, bit2=AllowFastRotation。
        /// <para>功能: IntegrateVel 读 (AllowFastRotation 跳过角速度钳制); CCD (IsBullet)。</para></summary>
        [NativeDisableUnsafePtrRestriction] public byte* Flags;

        /// <summary>本帧速度是否被钳制 [Capacity] (1B)。IntegrateVel 写, CCD 读, Scatter 清零。
        /// <para>功能: CCD 判断高速 body 条件 (IsBullet || IsSpeedCapped)。</para></summary>
        [NativeDisableUnsafePtrRestriction] public byte* IsSpeedCapped;

        // ═════════ 映射 ═════════

        /// <summary>simIndex → entityIndex 反向映射 [Capacity] (4B, int)。
        /// <para>功能: ScatterFinalizeJob 通过 SimToEntity[simIndex] 定位 ECS entity 写回。</para></summary>
        [NativeDisableUnsafePtrRestriction] public int* SimToEntity;

        // ═════════ Solver 管理的帧状态 ═════════

        /// <summary>当前有效 body 数 (GatherJob 后设置, 不含哨兵; 实际占用 SoA 索引 [1..Count])。
        /// <para>与 BodyStateSoA.Count 相同。</para></summary>
        public int Count;

        // ════════════════════════════════════════════════════════════════════
        //  视图构建 (从 SideStoreBlock 提取指针, 不持有内存)
        // ════════════════════════════════════════════════════════════════════

        /// <summary>
        /// 从 SideStoreBlock (Transient 模式) 提取类型化指针, 构建视图。
        /// <para>每帧 Gather 前调用, 或 SideStoreBlock 扩容后重新调用。</para>
        /// <para>功能: 将 SideStoreBlock 的 GetArrayRaw(fieldIndex) 缓存为类型化指针,
        /// 供 Solver Jobs 高效直接索引, 避免逐次 GetArrayRaw 调用开销。</para>
        /// </summary>
        /// <param name="block">PhysicsWorld.BodySimBlock (SideStoreBlock Transient, 由统一 allocator 管理)</param>
        /// <returns>视图 struct (指针指向 block 内部内存, 不持有所有权)</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static BodySimSoA FromBlock(ref SideStoreBlock block)
        {
            return new BodySimSoA
            {
                PosX         = (long*)block.GetArrayRaw(BodySimFields.PosX),
                PosY         = (long*)block.GetArrayRaw(BodySimFields.PosY),
                RotC         = (long*)block.GetArrayRaw(BodySimFields.RotC),
                RotS         = (long*)block.GetArrayRaw(BodySimFields.RotS),
                InvMass      = (long*)block.GetArrayRaw(BodySimFields.InvMass),
                InvInertia   = (long*)block.GetArrayRaw(BodySimFields.InvInertia),
                LinDamping   = (long*)block.GetArrayRaw(BodySimFields.LinDamping),
                AngDamping   = (long*)block.GetArrayRaw(BodySimFields.AngDamping),
                GravityScale = (long*)block.GetArrayRaw(BodySimFields.GravityScale),
                ForceX       = (long*)block.GetArrayRaw(BodySimFields.ForceX),
                ForceY       = (long*)block.GetArrayRaw(BodySimFields.ForceY),
                Torque       = (long*)block.GetArrayRaw(BodySimFields.Torque),
                Flags        = (byte*)block.GetArrayRaw(BodySimFields.Flags),
                IsSpeedCapped= (byte*)block.GetArrayRaw(BodySimFields.IsSpeedCapped),
                SimToEntity  = (int*) block.GetArrayRaw(BodySimFields.SimToEntity),
                Count        = 0,
            };
        }

        // ════════════════════════════════════════════════════════════════════
        //  哨兵初始化 (操作 SideStoreBlock 内存, 非视图自身)
        // ════════════════════════════════════════════════════════════════════

        /// <summary>
        /// 初始化哨兵 body (index 0): 所有字段清零 (InvMass=0, InvInertia=0)。
        /// <para>直接写入 SideStoreBlock 内存。PhysicsWorld.Create 后调用一次, 帧间不变。</para>
        /// <para>功能: Static body SimIndex=0 → InvMass/InvInertia=0,
        /// 使约束求解中施加的冲量乘以 0, 无分支地跳过 static body。</para>
        /// </summary>
        /// <param name="block">PhysicsWorld.BodySimBlock (必须已分配, Capacity >= 1)</param>
        public static void InitializeSentinel(ref SideStoreBlock block)
        {
            long* posX       = (long*)block.GetArrayRaw(BodySimFields.PosX);
            long* posY       = (long*)block.GetArrayRaw(BodySimFields.PosY);
            long* rotC       = (long*)block.GetArrayRaw(BodySimFields.RotC);
            long* rotS       = (long*)block.GetArrayRaw(BodySimFields.RotS);
            long* invMass    = (long*)block.GetArrayRaw(BodySimFields.InvMass);
            long* invInertia = (long*)block.GetArrayRaw(BodySimFields.InvInertia);
            long* linDamp    = (long*)block.GetArrayRaw(BodySimFields.LinDamping);
            long* angDamp    = (long*)block.GetArrayRaw(BodySimFields.AngDamping);
            long* gravScale  = (long*)block.GetArrayRaw(BodySimFields.GravityScale);
            long* forceX     = (long*)block.GetArrayRaw(BodySimFields.ForceX);
            long* forceY     = (long*)block.GetArrayRaw(BodySimFields.ForceY);
            long* torque     = (long*)block.GetArrayRaw(BodySimFields.Torque);
            byte* flags      = (byte*)block.GetArrayRaw(BodySimFields.Flags);
            byte* speedCap   = (byte*)block.GetArrayRaw(BodySimFields.IsSpeedCapped);
            int*  simToEnt   = (int*) block.GetArrayRaw(BodySimFields.SimToEntity);

            posX[0]       = 0;
            posY[0]       = 0;
            rotC[0]       = FP.One.RawValue;
            rotS[0]       = 0;
            invMass[0]    = 0;
            invInertia[0] = 0;
            linDamp[0]    = 0;
            angDamp[0]    = 0;
            gravScale[0]  = 0;
            forceX[0]     = 0;
            forceY[0]     = 0;
            torque[0]     = 0;
            flags[0]      = 0;
            speedCap[0]   = 0;
            simToEnt[0]   = -1; // 哨兵无对应 entity
        }
    }
}
