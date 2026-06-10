// ═══════════════════════════════════════════════════════════════════════════════
// ContactConstraintTypes.cs
// 计划归属: impl-m03b — M03B TGS 子步求解 + 图着色
// 计划文件: .cursor/plans/ecs_physics_full_v1_3c2cbe30.plan.md
// 对应文档: Docs/Modules/M03/ContactConstraintFPW4.md
//          + Docs/Modules/M03/ContactConstraint.md
//          + Docs/Modules/M03/ContactSolverContext.md
// 功能概述: 约束求解器核心数据类型。
//          ContactConstraintFPW4 — SIMD 4-lane 接触约束 (1088B, 同色 4 约束打包);
//          ContactConstraint     — 标量溢出接触约束 (264B, overflow 桶使用);
//          ContactSolverContext  — Per-Island 求解器上下文 (168B, 栈变量);
//          BodyStateFPW4         — 4 body 状态 SIMD 宽体 (Solve gather 用);
//          BodyVelocityFPW4      — 4 body 速度 SIMD 宽体 (WarmStart 专用, -57% 带宽)。
// ═══════════════════════════════════════════════════════════════════════════════

using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using CustomECS;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Mathematics;

namespace CustomECS.Physics
{
    // ╔═══════════════════════════════════════════════════════════════════════╗
    // ║ ContactConstraintFPW4 — SIMD 4-lane 接触约束 (1088B)                ║
    // ║ 计划: impl-m03b — M03B 约束求解核心数据                             ║
    // ║ 文档: Docs/Modules/M03/ContactConstraintFPW4.md                     ║
    // ║ 功能: 4 个接触约束打包为 SIMD 宽体, 供 ContactSolverFunc 向量化求解 ║
    // ╚═══════════════════════════════════════════════════════════════════════╝

    /// <summary>
    /// SIMD 4-lane 接触约束。4 个 ContactSim 的求解数据打包为向量化布局。
    /// <para>同色约束按 4 个一组打包, 不足 4 时用哨兵填充 (IndexA/B=0, InvMass=0)。</para>
    /// <para>构建者: ContactSolverFunc.PrepareContactsTask (从 ContactSim gather + pack)。</para>
    /// <para>使用者: WarmStart/Solve/ApplyRestitution/StoreImpulses (per-color SIMD 路径)。</para>
    /// <para>存储: IslandConstraintGraph.GraphColor[i].ContactConstraints 数组元素。</para>
    /// <para>Size: 1088B (30 个 SIMD 字段, 打包 4 约束 = 272B/constraint)。</para>
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct ContactConstraintFPW4
    {
        // ═════════ Body SimIndex (Prepare: IndexA = EntityToSim[contact.BodyEntityIdxA]) ═════════

        /// <summary>4 个约束的 body A SimIndex。Solve 直接索引 BodyStateSoA, 零间接寻址。
        /// <para>功能: Solve/WarmStart Gather — BodyStateSoA.VelocityX[IndexA.x] 等。</para></summary>
        public int4 IndexA;

        /// <summary>4 个约束的 body B SimIndex。
        /// <para>功能: 同 IndexA。</para></summary>
        public int4 IndexB;

        // ═════════ 逆质量/惯性 (Prepare 从 BodySimSoA 缓存, Solve 热循环零 BodySimSoA 访问) ═════════

        /// <summary>4 个 body A 的逆质量 (Q31.32)。Static/Kinematic=0, 冲量施加无效果。
        /// <para>功能: Solve — impulse * InvMassA → body A 速度变化。</para></summary>
        public FPW4 InvMassA;

        /// <summary>4 个 body A 的逆惯性 (Q31.32)。
        /// <para>功能: Solve — cross(anchor, impulse) * InvIA → body A 角速度变化。</para></summary>
        public FPW4 InvIA;

        /// <summary>4 个 body B 的逆质量 (Q31.32)。
        /// <para>功能: 同 InvMassA (body B 侧)。</para></summary>
        public FPW4 InvMassB;

        /// <summary>4 个 body B 的逆惯性 (Q31.32)。
        /// <para>功能: 同 InvIA (body B 侧)。</para></summary>
        public FPW4 InvIB;

        // ═════════ 碰撞法线 (世界空间, 从 A 指向 B) ═════════

        /// <summary>碰撞法线 (4-lane FVec2W4, 世界空间)。
        /// <para>功能: Solve — 法向/切向冲量分解; 分离量 s = dot(normal, ds)。</para></summary>
        public FVec2W4 Normal;

        // ═════════ 摩擦系数 ═════════

        /// <summary>混合摩擦系数 (4-lane)。
        /// <para>功能: Solve — 库仑摩擦钳制 |tangentImpulse| ≤ friction * normalImpulse。</para></summary>
        public FPW4 Friction;

        // ═════════ Softness 参数 ═════════

        /// <summary>偏置比率 (4-lane)。SolveBiased: bias = max(BiasRate * s, -PushOutVelocity)。
        /// <para>功能: 控制穿透→速度修正的响应灵敏度。</para></summary>
        public FPW4 BiasRate;

        /// <summary>有效质量缩放 (4-lane)。
        /// <para>功能: effectiveMass *= MassScale。</para></summary>
        public FPW4 MassScale;

        /// <summary>冲量累积缩放 (4-lane)。
        /// <para>功能: impulseCorrection = ImpulseScale * totalNormalImpulse。</para></summary>
        public FPW4 ImpulseScale;

        // ═════════ 接触点 1 ═════════

        /// <summary>body A 上锚点 (接触点 1, 世界空间, 4-lane)。
        /// <para>功能: Solve — 力矩臂 cross(anchorA1, impulse)。</para></summary>
        public FVec2W4 AnchorA1;

        /// <summary>body B 上锚点 (接触点 1, 世界空间, 4-lane)。
        /// <para>功能: 同 AnchorA1 (body B 侧)。</para></summary>
        public FVec2W4 AnchorB1;

        /// <summary>初始分离量 (接触点 1, 4-lane)。Prepare 时从 Manifold 计算。
        /// <para>功能: Solve — s = dot(normal, ds) + BaseSeparation1。</para></summary>
        public FPW4 BaseSeparation1;

        /// <summary>法向有效质量 (接触点 1, 4-lane)。
        /// <para>功能: Solve — normalImpulse = NormalMass * (vn + bias)。</para></summary>
        public FPW4 NormalMass1;

        /// <summary>切向有效质量 (接触点 1, 4-lane)。
        /// <para>功能: Solve — tangentImpulse = TangentMass * (-vt)。</para></summary>
        public FPW4 TangentMass1;

        /// <summary>最大法向冲量增量 (接触点 1, 4-lane)。Restitution 跳过判断用。
        /// <para>功能: ApplyRestitution — 若 MaxNormalImpulse==0 则跳过 (未产生新冲量)。</para>
        /// <para>语义: Solve 中施加的最大 delta (非 total), 修复旧 SIMD 移植 bug。</para></summary>
        public FPW4 MaxNormalImpulse1;

        // ═════════ 接触点 2 ═════════

        /// <summary>body A 上锚点 (接触点 2, 4-lane)。
        /// <para>功能: 同接触点 1。多数碰撞有 2 个接触点, 单点碰撞第 2 点 NormalMass=0。</para></summary>
        public FVec2W4 AnchorA2;

        /// <summary>body B 上锚点 (接触点 2, 4-lane)。</summary>
        public FVec2W4 AnchorB2;

        /// <summary>初始分离量 (接触点 2, 4-lane)。</summary>
        public FPW4 BaseSeparation2;

        /// <summary>法向有效质量 (接触点 2, 4-lane)。</summary>
        public FPW4 NormalMass2;

        /// <summary>切向有效质量 (接触点 2, 4-lane)。</summary>
        public FPW4 TangentMass2;

        /// <summary>最大法向冲量增量 (接触点 2, 4-lane)。</summary>
        public FPW4 MaxNormalImpulse2;

        // ═════════ 冲量累积 ═════════

        /// <summary>法向累积冲量 (接触点 1, 4-lane)。WarmStart 初始化, Solve 更新。
        /// <para>功能: 冲量钳制基础 + Restitution 判断 + StoreImpulses 缓存。</para></summary>
        public FPW4 NormalImpulse1;

        /// <summary>切向累积冲量 (接触点 1, 4-lane)。
        /// <para>功能: 库仑摩擦钳制 newTotal = clamp(old+delta, -friction*normalImpulse, ...)。</para></summary>
        public FPW4 TangentImpulse1;

        /// <summary>法向累积冲量 (接触点 2, 4-lane)。</summary>
        public FPW4 NormalImpulse2;

        /// <summary>切向累积冲量 (接触点 2, 4-lane)。</summary>
        public FPW4 TangentImpulse2;

        // ═════════ Restitution ═════════

        /// <summary>混合弹性恢复系数 (4-lane)。
        /// <para>功能: ApplyRestitution — 超阈值时施加 restitution * relativeVelocity 冲量。</para></summary>
        public FPW4 Restitution;

        /// <summary>Prepare 时记录的初始相对法向速度 (接触点 1, 4-lane)。
        /// <para>功能: ApplyRestitution — 只对 |relVel| > threshold 的接触施加弹性恢复。</para></summary>
        public FPW4 RelativeVelocity1;

        /// <summary>初始相对法向速度 (接触点 2, 4-lane)。</summary>
        public FPW4 RelativeVelocity2;
    }

    // ╔═══════════════════════════════════════════════════════════════════════╗
    // ║ ContactConstraint — 标量溢出接触约束 (264B)                          ║
    // ║ 计划: impl-m03b — M03B overflow 桶约束                              ║
    // ║ 文档: Docs/Modules/M03/ContactConstraint.md                         ║
    // ║ 功能: overflow 桶 (超过 11 色) 使用的标量版接触约束, 逐个串行求解   ║
    // ╚═══════════════════════════════════════════════════════════════════════╝

    /// <summary>
    /// 标量接触约束。overflow 桶中无法并行的约束使用此类型, 逐个串行求解。
    /// <para>字段布局与 <see cref="ContactConstraintFPW4"/> 一一对应, 但为单值版本。</para>
    /// <para>264B 大型 struct: overflow 求解路径必须通过 ref 或指针传递, 避免栈上值拷贝。</para>
    /// <para>存储: IslandConstraintGraph.GraphColor[OverflowIndex].OverflowConstraints 数组元素。</para>
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct ContactConstraint
    {
        // ═════════ Body SimIndex ═════════

        /// <summary>body A 的 SimIndex (Solve 直接索引 BodyStateSoA)。
        /// <para>功能: SolveOverflow — BodyStateSoA.VelocityX[IndexA]。</para></summary>
        public int IndexA;

        /// <summary>body B 的 SimIndex。
        /// <para>功能: 同 IndexA (body B 侧)。</para></summary>
        public int IndexB;

        // ═════════ 法向 ═════════

        /// <summary>碰撞法线 (世界空间, 16B)。
        /// <para>功能: Solve — 法向/切向冲量分解。</para></summary>
        public FVector2 Normal;

        // ═════════ 接触点 1 ═════════

        /// <summary>body A 上锚点 (接触点 1, 世界空间, 16B)。</summary>
        public FVector2 AnchorA0;
        /// <summary>body B 上锚点 (接触点 1, 世界空间, 16B)。</summary>
        public FVector2 AnchorB0;
        /// <summary>初始分离量 (接触点 1, 8B)。</summary>
        public FP BaseSeparation0;
        /// <summary>法向累积冲量 (接触点 1, 8B)。</summary>
        public FP NormalImpulse0;
        /// <summary>切向累积冲量 (接触点 1, 8B)。</summary>
        public FP TangentImpulse0;
        /// <summary>法向有效质量 (接触点 1, 8B)。</summary>
        public FP NormalMass0;
        /// <summary>切向有效质量 (接触点 1, 8B)。</summary>
        public FP TangentMass0;
        /// <summary>最大法向冲量增量 (接触点 1, 8B)。Restitution 跳过判断用 (delta, 非 total)。</summary>
        public FP MaxNormalImpulse0;

        // ═════════ 接触点 2 ═════════

        /// <summary>body A 上锚点 (接触点 2, 16B)。</summary>
        public FVector2 AnchorA1;
        /// <summary>body B 上锚点 (接触点 2, 16B)。</summary>
        public FVector2 AnchorB1;
        /// <summary>初始分离量 (接触点 2, 8B)。</summary>
        public FP BaseSeparation1;
        /// <summary>法向累积冲量 (接触点 2, 8B)。</summary>
        public FP NormalImpulse1;
        /// <summary>切向累积冲量 (接触点 2, 8B)。</summary>
        public FP TangentImpulse1;
        /// <summary>法向有效质量 (接触点 2, 8B)。</summary>
        public FP NormalMass1;
        /// <summary>切向有效质量 (接触点 2, 8B)。</summary>
        public FP TangentMass1;
        /// <summary>最大法向冲量增量 (接触点 2, 8B)。</summary>
        public FP MaxNormalImpulse1;

        // ═════════ 共享参数 ═════════

        /// <summary>混合摩擦系数 (8B)。
        /// <para>功能: 库仑摩擦钳制。</para></summary>
        public FP Friction;

        /// <summary>混合弹性恢复系数 (8B)。
        /// <para>功能: ApplyOverflowRestitution。</para></summary>
        public FP Restitution;

        /// <summary>Prepare 时记录的初始相对法向速度 (接触点 0, 8B)。
        /// <para>功能: ApplyOverflowRestitution — 只对 |relVel| > threshold 施加弹性恢复,
        /// 与 SIMD 路径 <see cref="ContactConstraintFPW4.RelativeVelocity1"/> 语义一致。</para></summary>
        public FP RelativeVelocity0;

        /// <summary>Prepare 时记录的初始相对法向速度 (接触点 1, 8B)。
        /// <para>功能: 同 RelativeVelocity0 (第二接触点)。
        /// 与 SIMD 路径 <see cref="ContactConstraintFPW4.RelativeVelocity2"/> 语义一致。</para></summary>
        public FP RelativeVelocity1;

        /// <summary>body A 逆质量 (8B)。</summary>
        public FP InvMassA;
        /// <summary>body B 逆质量 (8B)。</summary>
        public FP InvMassB;
        /// <summary>body A 逆惯性 (8B)。</summary>
        public FP InvIA;
        /// <summary>body B 逆惯性 (8B)。</summary>
        public FP InvIB;

        /// <summary>软约束参数 (24B)。
        /// <para>功能: SolveBiased — BiasRate/MassScale/ImpulseScale。</para></summary>
        public Softness Softness;

        /// <summary>实际接触点数 (1 或 2)。单点碰撞时第 2 接触点无效。
        /// <para>功能: SolveOverflow — 循环次数 (1 or 2)。</para></summary>
        public int PointCount;

        /// <summary>对齐填充 (PointCount 后 4B 补齐, 使 struct 尾部 8B 对齐)。</summary>
        public int _pad0;
    }

    // ╔═══════════════════════════════════════════════════════════════════════╗
    // ║ ContactSolverContext — Per-Island 求解器上下文                       ║
    // ║ 计划: impl-m03b — M03B TGS 求解器参数打包                          ║
    // ║ 文档: Docs/Modules/M03/ContactSolverContext.md                      ║
    // ║ 功能: 打包 per-island 求解器所需的全部引用和参数, 栈变量传递        ║
    // ║ 架构: BodyStates/BodySims 为视图 struct (by-value), 指针来自        ║
    // ║       PhysicsWorld.BodyStateBlock/BodySimBlock (SideStoreBlock),     ║
    // ║       由统一 ChunkAllocator 管理, 无独立内存分配。                   ║
    // ╚═══════════════════════════════════════════════════════════════════════╝

    /// <summary>
    /// 约束求解器上下文 (Per-Island)。打包所有求解相关的引用和参数。
    /// <para>每个 island task 开始时由 ScheduleIslandSolverChain 构建, 传递给 ContactSolverFunc。</para>
    /// <para>仅限栈变量, 不可持久化 (含原始指针, 帧间可能因 SideStoreBlock 扩容失效)。</para>
    /// <para><b>统一 SoA 设计</b>: BodyStates/BodySims 是从 PhysicsWorld.BodyStateBlock/BodySimBlock
    /// (SideStoreBlock Transient) 提取的视图 struct, 不持有内存, 所有指针直接消费 PhysicsWorld 的 SoA 缓冲,
    /// 确保 SolverSystem 与 PhysicsWorld 共享同一块 transient buffer, 零重复拷贝。</para>
    /// </summary>
    public unsafe struct ContactSolverContext
    {
        // ═════════ SoA 视图 (by-value, 从 PhysicsWorld SideStoreBlock 提取) ═════════

        /// <summary>Body 可变状态 SoA 视图 (速度 + 增量位移, TGS 全程 R/W)。
        /// <para>视图 struct, 不持有内存。指针来自 PhysicsWorld.BodyStateBlock (SideStoreBlock Transient)。</para>
        /// <para>功能: Solve/WarmStart/Restitution 读写速度; IntegratePos 写增量。</para></summary>
        public BodyStateSoA BodyStates;

        /// <summary>Body 常量 SoA 视图 (质量/阻尼/力/标志, TGS 内基本只读)。
        /// <para>视图 struct, 不持有内存。指针来自 PhysicsWorld.BodySimBlock (SideStoreBlock Transient)。</para>
        /// <para>功能: ConstraintPrepare 缓存到 FPW4; IntegrateVel 读。</para></summary>
        public BodySimSoA BodySims;

        // ═════════ 映射与引用 ═════════

        /// <summary>EntityIndex → SimIndex 映射表。Prepare 时将 BodyEntityIdx 解析为 SimIndex。
        /// <para>功能: FPW4.IndexA = EntityToSim[contact.BodyEntityIdxA]。</para></summary>
        [NativeDisableUnsafePtrRestriction] public int* EntityToSim;

        /// <summary>Per-Island 约束图着色 (颜色 → 约束列表)。
        /// <para>功能: 遍历各颜色的 ContactConstraints / OverflowConstraints。</para></summary>
        [NativeDisableUnsafePtrRestriction] public IslandConstraintGraph* Graph;

        /// <summary>ContactStore 引用 (读取 ContactSim 数据)。
        /// <para>功能: PrepareContactsTask — 读取 Manifold/Material/Bodies。</para></summary>
        [NativeDisableUnsafePtrRestriction] public ContactStore* Contacts;

        /// <summary>
        /// BodyCold SideStoreBlock 指针 (IndexMapped, 按 EntityIndex 索引)。
        /// <para>计划: impl-m05 — M05。</para>
        /// <para>功能: Joint Prepare 读取 LocalCenterX/Y 将局部锚点变换到世界空间。</para>
        /// </summary>
        [NativeDisableUnsafePtrRestriction] public SideStoreBlock* BodyCold;

        /// <summary>
        /// ECS EntityStore 指针 (与 PhysicsWorld.EntityStorePtr 同源)。
        /// <para>功能: EntityToSim 为 <see cref="BodyStateSoA.NullSimIndex"/> 时,
        /// 关节锚点/质心从 Chunk <see cref="PhysTransform"/> 回退读取, 避免误用 SoA 哨兵槽位 0。</para>
        /// </summary>
        [NativeDisableUnsafePtrRestriction] public EntityStore* EntityStore;

        /// <summary>
        /// ECS Archetype 表基址 (与 PhysicsWorld.ArchetypesPtr 同源, 下标为 EntityInfo.ArchetypeIndex)。
        /// <para>功能: 配合 <see cref="EntityStore"/> 解析 Chunk 内 PhysTransform 字段偏移。</para>
        /// </summary>
        [NativeDisableUnsafePtrRestriction] public Archetype* Archetypes;

        public int TransformBitIndex;

        /// <summary>
        /// JointStore 指针 (7 Pool + GlobalJointBlock)。
        /// <para>计划: impl-m05 — M05。</para>
        /// <para>功能: Prepare/WarmStart/Solve/Store 读写关节 SoA。</para>
        /// </summary>
        [NativeDisableUnsafePtrRestriction] public JointStore* JointStore;

        /// <summary>
        /// per-body 质量版本计数 (与 PhysicsWorld.BodyMassRevisions 同源, 可为 null)。
        /// <para>功能: 关节 Prepare 与全局行 <see cref="JointGlobalFields.MassRevisionSnapA"/> 快照比对, 判定冲量缓存是否失效。</para>
        /// </summary>
        [NativeDisableUnsafePtrRestriction] public ushort* BodyMassRevisions;

        /// <summary>
        /// <see cref="BodyMassRevisions"/> 的安全索引上界 (通常为 PhysicsWorld.MaxEntityCapacity)。
        /// <para>功能: 防止无效 EntityIndex 越界读。</para>
        /// </summary>
        public int BodyMassRevisionCapacity;

        // ═════════ 求解参数 ═════════

        /// <summary>子步逆时间步长 1/h (Q31.32)。
        /// <para>功能: 投机接触偏置 bias = s * InvH; 角速度钳制。</para></summary>
        public FP InvH;

        /// <summary>子步时间步长 h (Q31.32)。
        /// <para>功能: IntegratePos — delta += velocity * H。</para></summary>
        public FP H;

        /// <summary>dynamic-dynamic 接触软约束参数。
        /// <para>功能: SolveBiased — 穿透校正 Softness (ContactHertz)。</para></summary>
        public Softness ContactSoftness;

        /// <summary>dynamic-static 接触软约束参数 (频率 × 2, 更刚性)。
        /// <para>功能: SolveBiased — static body 侧使用更高频率确保稳定接触。</para></summary>
        public Softness StaticSoftness;

        /// <summary>关节约束软约束参数 (由 PhysicsSettings.JointHertz / JointDampingRatio 计算)。
        /// <para>功能: M05 JointSolve — 关节限制、刚性线性/角度约束的 Baumgarte 稳定化参数。</para></summary>
        public Softness JointSoftness;

        /// <summary>接触推出速度上限 (Q31.32, m/s)。防止深穿透过度校正。默认 3.0。
        /// <para>功能: SolveBiased — max(BiasRate * s, -PushOutVelocity)。</para></summary>
        public FP PushOutVelocity;

        /// <summary>弹性恢复速度阈值 (Q31.32)。
        /// <para>功能: ApplyRestitution — 仅当 |relativeVelocity| > threshold 时施加。</para></summary>
        public FP RestitutionThreshold;

        /// <summary>该 island 在全局 SoA 中的起始 SimIndex。
        /// <para>功能: IntegrateJobs 偏移 — pointer + SimStartIndex。</para></summary>
        public int SimStartIndex;

        /// <summary>该 island 的 body 数。
        /// <para>功能: IntegrateJobs 循环范围 — ScheduleParallel(SimBodyCount, ...)。</para></summary>
        public int SimBodyCount;

        /// <summary>当前帧 body 总数 (用于 bounds check)。</summary>
        public int BodyCount;

        /// <summary>该 island 活跃颜色数量。
        /// <para>功能: TGS 循环 — for (color = 0; color &lt; ActiveColorCount; color++)。</para></summary>
        public int ActiveColorCount;

        /// <summary>是否启用暖启动 (全局开关)。
        /// <para>功能: TGS Step 2 — if (sub==0 &amp;&amp; EnableWarmStarting)。</para></summary>
        public bool EnableWarmStarting;
    }

    // ╔═══════════════════════════════════════════════════════════════════════╗
    // ║ BodyStateFPW4 — 4 body 状态 SIMD 宽体 (Solve gather)               ║
    // ║ 计划: impl-m03b — M03B Solve SIMD 辅助类型                         ║
    // ║ 文档: Docs/Modules/M03/BodyStateSoA.md §SIMD Gather                ║
    // ║ 功能: 4 个 body 的完整状态 (速度+delta) 打包为 SIMD 宽体           ║
    // ╚═══════════════════════════════════════════════════════════════════════╝

    /// <summary>
    /// 4 个 body 的状态打包为 SIMD 宽体。
    /// <para>由 ContactSolverFunc.GatherBodies_FP 从 BodyStateSoA 中按 IndexA/B 索引读取。</para>
    /// <para>Solve 热循环内使用: R/W 速度, R delta (计算分离 s)。</para>
    /// </summary>
    public struct BodyStateFPW4
    {
        /// <summary>4 个 body 的线速度 (X, Y)。</summary>
        public FVec2W4 V;

        /// <summary>4 个 body 的角速度。</summary>
        public FPW4 W;

        /// <summary>4 个 body 的增量位移 (X, Y)。</summary>
        public FVec2W4 Dp;

        /// <summary>4 个 body 的增量旋转 (cos, sin)。</summary>
        public FRotW4 Dq;
    }

    // ╔═══════════════════════════════════════════════════════════════════════╗
    // ║ BodyVelocityFPW4 — 4 body 速度 SIMD 宽体 (WarmStart 专用)          ║
    // ║ 计划: impl-m03b — M03B WarmStart 优化                              ║
    // ║ 文档: Docs/Modules/M03/TGSStepLoop.md §WarmStart 审阅              ║
    // ║ 功能: WarmStart 仅修改速度, 不需要 delta — 减少 57% gather 带宽     ║
    // ╚═══════════════════════════════════════════════════════════════════════╝

    /// <summary>
    /// 4 个 body 的速度打包 (WarmStart 专用, 仅 3 字段)。
    /// <para>由 ContactSolverFunc.GatherBodiesVelocityOnly_FP 从 BodyStateSoA 读取。</para>
    /// <para>对比 BodyStateFPW4 (7 字段 × 4 lane = 224B/batch),
    /// 本结构仅 3 字段 × 4 lane = 96B/batch, 减少 57% 内存带宽。</para>
    /// </summary>
    public struct BodyVelocityFPW4
    {
        /// <summary>4 个 body 的线速度 (X, Y)。</summary>
        public FVec2W4 V;

        /// <summary>4 个 body 的角速度。</summary>
        public FPW4 W;
    }
}
