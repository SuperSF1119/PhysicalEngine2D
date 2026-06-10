// ═══════════════════════════════════════════════════════════════════════════════
// BodyStateSoA.cs
// 计划归属: impl-m03b — M03B TGS 子步求解 + 图着色
// 计划文件: .cursor/plans/ecs_physics_full_v1_3c2cbe30.plan.md
// 对应文档: Docs/Modules/M03/BodyStateSoA.md
// 功能概述: 求解器瞬态 Body 状态的 **视图 struct** (速度 + 增量位移/旋转)。
//          不持有内存: 指针从 PhysicsWorld.BodyStateBlock (SideStoreBlock Transient) 提取。
//          SideStoreBlock 由统一 ChunkAllocator 管理, 本 struct 仅缓存类型化指针。
//          每帧 GatherSystem 从 SideStoreBlock 重建视图 (FromBlock), 设置 Count。
//          Island-segmented SoA 布局: 按 island 分段连续排列。
//          Index 0 = 哨兵 body (NullSimIndex): 全零速度, 单位旋转增量。
//          56B/body (7 × 8B long), 10K bodies = 560 KB。
// ═══════════════════════════════════════════════════════════════════════════════

using System.Runtime.CompilerServices;
using Unity.Collections.LowLevel.Unsafe;

namespace CustomECS.Physics
{
    /// <summary>
    /// 求解器瞬态 Body 状态的视图 (速度 + 增量位移/旋转)。
    /// <para><b>不持有内存</b>: 所有指针从 <c>PhysicsWorld.BodyStateBlock</c> (SideStoreBlock Transient)
    /// 通过 <see cref="FromBlock"/> 提取。SideStoreBlock 由统一 ChunkAllocator 管理。</para>
    /// <para>每帧 GatherSystem 调用 <see cref="FromBlock"/> 重建视图并设置 <see cref="Count"/>。
    /// SideStoreBlock 扩容后指针可能变化, 必须重新 FromBlock。</para>
    /// <para>与 <see cref="BodySimSoA"/> 完全独立: BodyStateSoA 高频写 (每子步多次),
    /// BodySimSoA 几乎不写, 分离后 Solve 热循环仅触碰 BodyStateSoA → 最小 cache footprint。</para>
    /// <para>Index 0 为哨兵 body (NullSimIndex): 速度/增量全零, DeltaRotationC = FP.One (单位旋转)。
    /// Static body 和 SIMD padding lane 引用此索引, 冲量施加无效果。</para>
    /// </summary>
    public unsafe struct BodyStateSoA
    {
        // ═════════ 速度 (IntegrateVel R/W, Solve R/W, WarmStart R/W, Restitution R/W) ═════════

        /// <summary>线速度 X [Capacity] (Q31.32)。
        /// <para>功能: TGS 全程核心字段 — IntegrateVel/Solve/WarmStart/Restitution 读写。</para></summary>
        [NativeDisableUnsafePtrRestriction] public long* VelocityX;

        /// <summary>线速度 Y [Capacity] (Q31.32)。
        /// <para>功能: 同 VelocityX。</para></summary>
        [NativeDisableUnsafePtrRestriction] public long* VelocityY;

        /// <summary>角速度 [Capacity] (Q31.32, rad/s)。
        /// <para>功能: 同 VelocityX。</para></summary>
        [NativeDisableUnsafePtrRestriction] public long* AngularVelocity;

        // ═════════ 增量位移/旋转 (IntegratePos W, Solve R, Finalize R) ═════════

        /// <summary>增量位移 X (子步积分累积) [Capacity] (Q31.32)。Gather 时初始化为 0。
        /// <para>功能: IntegratePos 写 (v*h → delta); Solve 读 (计算分离量 s); Scatter 读。</para></summary>
        [NativeDisableUnsafePtrRestriction] public long* DeltaPositionX;

        /// <summary>增量位移 Y [Capacity] (Q31.32)。
        /// <para>功能: 同 DeltaPositionX。</para></summary>
        [NativeDisableUnsafePtrRestriction] public long* DeltaPositionY;

        /// <summary>增量旋转 cos [Capacity] (Q31.32)。Gather 时初始化为 FP.One (cos(0)=1)。
        /// <para>功能: IntegratePos 写 (旋转合成); Solve 读 (锚点旋转); Scatter 读。</para></summary>
        [NativeDisableUnsafePtrRestriction] public long* DeltaRotationC;

        /// <summary>增量旋转 sin [Capacity] (Q31.32)。Gather 时初始化为 0 (sin(0)=0)。
        /// <para>功能: 同 DeltaRotationC。</para></summary>
        [NativeDisableUnsafePtrRestriction] public long* DeltaRotationS;

        // ═════════ Solver 管理的帧状态 ═════════

        /// <summary>当前有效 body 数 (GatherJob 后设置, 不含哨兵; 实际占用 SoA 索引 [1..Count])。
        /// <para>与 BodySimSoA.Count 相同。</para></summary>
        public int Count;

        /// <summary>哨兵 SimIndex, 代表无效/Static body。速度全零, 冲量施加无效果。</summary>
        public const int NullSimIndex = 0;

        // ════════════════════════════════════════════════════════════════════
        //  视图构建 (从 SideStoreBlock 提取指针, 不持有内存)
        // ════════════════════════════════════════════════════════════════════

        /// <summary>
        /// 从 SideStoreBlock (Transient 模式) 提取类型化指针, 构建视图。
        /// <para>每帧 Gather 前调用, 或 SideStoreBlock 扩容后重新调用。</para>
        /// <para>功能: 将 SideStoreBlock 的 GetArrayRaw(fieldIndex) 缓存为类型化指针,
        /// 供 Solver Jobs 高效直接索引, 避免逐次 GetArrayRaw 调用开销。</para>
        /// </summary>
        /// <param name="block">PhysicsWorld.BodyStateBlock (SideStoreBlock Transient, 由统一 allocator 管理)</param>
        /// <returns>视图 struct (指针指向 block 内部内存, 不持有所有权)</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static BodyStateSoA FromBlock(ref SideStoreBlock block)
        {
            return new BodyStateSoA
            {
                VelocityX        = (long*)block.GetArrayRaw(BodyStateFields.VelocityX),
                VelocityY        = (long*)block.GetArrayRaw(BodyStateFields.VelocityY),
                AngularVelocity  = (long*)block.GetArrayRaw(BodyStateFields.AngularVelocity),
                DeltaPositionX   = (long*)block.GetArrayRaw(BodyStateFields.DeltaPositionX),
                DeltaPositionY   = (long*)block.GetArrayRaw(BodyStateFields.DeltaPositionY),
                DeltaRotationC   = (long*)block.GetArrayRaw(BodyStateFields.DeltaRotationC),
                DeltaRotationS   = (long*)block.GetArrayRaw(BodyStateFields.DeltaRotationS),
                Count            = 0,
            };
        }

        // ════════════════════════════════════════════════════════════════════
        //  哨兵初始化 (操作 SideStoreBlock 内存, 非视图自身)
        // ════════════════════════════════════════════════════════════════════

        /// <summary>
        /// 初始化哨兵 body (index 0): 速度全零, 增量位移全零, DeltaRotationC = FP.One (单位旋转)。
        /// <para>直接写入 SideStoreBlock 内存。PhysicsWorld.Create 后调用一次, 帧间不变。</para>
        /// <para>功能: SIMD 无分支 Gather/Scatter — Index=0 的哨兵 body 读到全零速度 + 单位旋转,
        /// InvMass=0 使冲量施加无效果, Scatter 写回 0 不污染哨兵。</para>
        /// </summary>
        /// <param name="block">PhysicsWorld.BodyStateBlock (必须已分配, Capacity >= 1)</param>
        public static void InitializeSentinel(ref SideStoreBlock block)
        {
            long* velX   = (long*)block.GetArrayRaw(BodyStateFields.VelocityX);
            long* velY   = (long*)block.GetArrayRaw(BodyStateFields.VelocityY);
            long* angVel = (long*)block.GetArrayRaw(BodyStateFields.AngularVelocity);
            long* dpX    = (long*)block.GetArrayRaw(BodyStateFields.DeltaPositionX);
            long* dpY    = (long*)block.GetArrayRaw(BodyStateFields.DeltaPositionY);
            long* drC    = (long*)block.GetArrayRaw(BodyStateFields.DeltaRotationC);
            long* drS    = (long*)block.GetArrayRaw(BodyStateFields.DeltaRotationS);

            velX[0]   = 0;
            velY[0]   = 0;
            angVel[0] = 0;
            dpX[0]    = 0;
            dpY[0]    = 0;
            drC[0]    = FP.One.RawValue;
            drS[0]    = 0;
        }
    }
}
