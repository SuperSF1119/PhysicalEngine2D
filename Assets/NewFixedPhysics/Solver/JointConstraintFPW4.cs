// ═══════════════════════════════════════════════════════════════════════════════
// JointConstraintFPW4.cs
// 计划归属: impl-m05 — M05 关节约束 (Stage A 统一 SIMD WarmStart)
// 计划文件: .cursor/plans/joint_warmstart_fpw4_simd_03303839.plan.md
// 对应文档: Docs/Modules/M05/JointSolverIntegration.md §7b
// 功能概述: 关节 WarmStart 统一 SIMD 类型与内核。
//          JointWarmStartCache — 每关节 64B 预计算缓存 (Prepare 输出);
//          JointConstraintFPW4 — 4-lane 打包 WarmStart 数据 (~192B);
//          WarmStartJointFPW4  — 统一 SIMD 内核 (Gather → Apply → Scatter)。
//          混合类型自由打包: Prepare 将 7 种关节归一为统一 P/Axial/r 格式。
// ═══════════════════════════════════════════════════════════════════════════════

using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Unity.Burst;
using Unity.Mathematics;

namespace CustomECS.Physics
{
    // ╔═══════════════════════════════════════════════════════════════════════╗
    // ║ JointWarmStartCache — 每关节 WarmStart 预计算缓存 (64B, 1 cache line) ║
    // ║ 计划: impl-m05 — M05 Stage A 统一 SIMD WarmStart                   ║
    // ║ 文档: Docs/Modules/M05/JointSolverIntegration.md §7b               ║
    // ║ 功能: Prepare 阶段 per-type 填充, 将 7 种关节归一为统一格式;       ║
    // ║       Pack 阶段 4 个 Cache 打包为 JointConstraintFPW4              ║
    // ╚═══════════════════════════════════════════════════════════════════════╝

    /// <summary>
    /// 关节 WarmStart 预计算缓存。Prepare 阶段 per-type 填充,
    /// Pack 阶段 4 个一组打包为 <see cref="JointConstraintFPW4"/>。
    /// <para>64B = 1 cache line。混合类型自由打包。</para>
    /// <para>所有字段为世界空间 Q31.32 定点数。</para>
    /// </summary>
    [StructLayout(LayoutKind.Sequential, Size = 64)]
    public struct JointWarmStartCache
    {
        /// <summary>合成线性冲量 X (世界空间)。</summary>
        public FP Px;

        /// <summary>合成线性冲量 Y (世界空间)。</summary>
        public FP Py;

        /// <summary>Body A 合成角度冲量贡献。对称关节 AxialA==AxialB; Mouse AxialA=0。</summary>
        public FP AxialA;

        /// <summary>Body B 合成角度冲量贡献。</summary>
        public FP AxialB;

        /// <summary>旋转后锚臂 A X (世界空间, 相对于质心)。Motor/Mouse 为 0。</summary>
        public FP rAx;

        /// <summary>旋转后锚臂 A Y。</summary>
        public FP rAy;

        /// <summary>旋转后锚臂 B X (世界空间, 相对于质心)。</summary>
        public FP rBx;

        /// <summary>旋转后锚臂 B Y。</summary>
        public FP rBy;
    }

    // ╔═══════════════════════════════════════════════════════════════════════╗
    // ║ JointConstraintFPW4 — 4 关节 WarmStart SIMD 打包 (~192B)           ║
    // ║ 计划: impl-m05 — M05 Stage A 统一 SIMD WarmStart                   ║
    // ║ 文档: Docs/Modules/M05/JointSolverIntegration.md §7b               ║
    // ║ 功能: 4 个关节的 WarmStart 数据打包。不同类型自由混合              ║
    // ║       (Prepare 已将冲量预计算为统一格式)。                          ║
    // ║       仅用于正式颜色 (0-10); Overflow 不使用 (无 body 互斥保证)。  ║
    // ╚═══════════════════════════════════════════════════════════════════════╝

    /// <summary>
    /// 4 个关节的 WarmStart SIMD 打包数据。
    /// <para>不同类型可混合打包 (Prepare 已将冲量预计算为统一 P/Axial/r 格式)。</para>
    /// <para>仅用于正式颜色 (0-10); Overflow 色无 body 互斥保证, 不可使用 FPW4。</para>
    /// <para>Padding lane: IndexA=IndexB=NullSimIndex(0), InvMass/InvI=0, 所有冲量=0。</para>
    /// <para>Mouse lane: IndexA=NullSimIndex, InvMassA=InvIA=0, rAx=rAy=0, AxialA=0。</para>
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct JointConstraintFPW4
    {
        /// <summary>4 个关节的 Body A SimIndex (0=sentinel/static)。</summary>
        public int4 IndexA;

        /// <summary>4 个关节的 Body B SimIndex。</summary>
        public int4 IndexB;

        /// <summary>4 个 Body A 逆质量 (Q31.32)。Sentinel/Static=0。</summary>
        public FPW4 InvMassA;

        /// <summary>4 个 Body A 逆惯性 (Q31.32)。Sentinel/Static=0。</summary>
        public FPW4 InvIA;

        /// <summary>4 个 Body B 逆质量 (Q31.32)。</summary>
        public FPW4 InvMassB;

        /// <summary>4 个 Body B 逆惯性 (Q31.32)。</summary>
        public FPW4 InvIB;

        /// <summary>预计算合成线性冲量 X (4-lane)。</summary>
        public FPW4 Px;

        /// <summary>预计算合成线性冲量 Y (4-lane)。</summary>
        public FPW4 Py;

        /// <summary>Body A 合成角度冲量 (4-lane)。</summary>
        public FPW4 AxialA;

        /// <summary>Body B 合成角度冲量 (4-lane)。</summary>
        public FPW4 AxialB;

        /// <summary>旋转后锚臂 A X (4-lane)。</summary>
        public FPW4 rAx;

        /// <summary>旋转后锚臂 A Y (4-lane)。</summary>
        public FPW4 rAy;

        /// <summary>旋转后锚臂 B X (4-lane)。</summary>
        public FPW4 rBx;

        /// <summary>旋转后锚臂 B Y (4-lane)。</summary>
        public FPW4 rBy;
    }

    // ╔═══════════════════════════════════════════════════════════════════════╗
    // ║ JointWarmStartSIMD — 统一 SIMD WarmStart 内核                      ║
    // ║ 计划: impl-m05 — M05 Stage A                                       ║
    // ║ 文档: Docs/Modules/M05/JointSolverIntegration.md §7b               ║
    // ║ 功能: GatherVelocityOnly → Apply (P + Cross + Axial) → Scatter    ║
    // ║       与 Contact WarmStart 模式一致, 零 type-switch 开销            ║
    // ╚═══════════════════════════════════════════════════════════════════════╝

    /// <summary>
    /// 关节 WarmStart 统一 SIMD 函数。无 type-switch, 所有关节使用同一公式:
    /// <para><c>vA -= invMassA * P;  wA -= invIA * (cross(rA, P) + AxialA);</c></para>
    /// <para><c>vB += invMassB * P;  wB += invIB * (cross(rB, P) + AxialB);</c></para>
    /// <para>与 <see cref="ContactSolverFunc.WarmStartContactFPW4"/> 模式一致。</para>
    /// </summary>
    [BurstCompile]
    public static unsafe class JointWarmStartSIMD
    {
        /// <summary>
        /// 对单个 <see cref="JointConstraintFPW4"/> 块施加预计算冲量到 4 对 body 速度。
        /// <para>功能: 统一 WarmStart — Gather 速度 → Apply P/Axial → Scatter 速度。</para>
        /// <para>安全性: Sentinel lane (IndexA/B=0) 由 InvMass=0 保证 Scatter 写回零。</para>
        /// </summary>
        /// <param name="states">Body 状态 SoA (速度 + 增量)</param>
        /// <param name="c">4-lane 关节 WarmStart 打包数据</param>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void WarmStartJointFPW4(ref BodyStateSoA states, ref JointConstraintFPW4 c)
        {
            BodyVelocityFPW4 bA = ContactSolverFunc.GatherBodyVelocity(states, c.IndexA);
            BodyVelocityFPW4 bB = ContactSolverFunc.GatherBodyVelocity(states, c.IndexB);

            // 线性冲量: vA -= invMassA * P;  vB += invMassB * P
            bA.V.X = FPW4.Sub(bA.V.X, FPW4.Mul(c.InvMassA, c.Px));
            bA.V.Y = FPW4.Sub(bA.V.Y, FPW4.Mul(c.InvMassA, c.Py));
            bB.V.X = FPW4.Add(bB.V.X, FPW4.Mul(c.InvMassB, c.Px));
            bB.V.Y = FPW4.Add(bB.V.Y, FPW4.Mul(c.InvMassB, c.Py));

            // 角度冲量: wA -= invIA * (cross(rA, P) + AxialA)
            //           wB += invIB * (cross(rB, P) + AxialB)
            FPW4 crossA = FPW4.Sub(FPW4.Mul(c.rAx, c.Py), FPW4.Mul(c.rAy, c.Px));
            FPW4 crossB = FPW4.Sub(FPW4.Mul(c.rBx, c.Py), FPW4.Mul(c.rBy, c.Px));
            bA.W = FPW4.Sub(bA.W, FPW4.Mul(c.InvIA, FPW4.Add(crossA, c.AxialA)));
            bB.W = FPW4.Add(bB.W, FPW4.Mul(c.InvIB, FPW4.Add(crossB, c.AxialB)));

            ContactSolverFunc.ScatterBodyVelocity(ref states, c.IndexA, bA);
            ContactSolverFunc.ScatterBodyVelocity(ref states, c.IndexB, bB);
        }
    }

    // ╔═══════════════════════════════════════════════════════════════════════╗
    // ║ JointWarmStartCacheBuilder — 7 种关节 → JointWarmStartCache 构建器  ║
    // ║ 计划: impl-m05 — M05 Stage A 统一 SIMD WarmStart                   ║
    // ║ 文档: Docs/Modules/M05/JointSolverIntegration.md §7b               ║
    // ║ 功能: 在 Prepare 之后读取 SoA 冲量/锚臂列, 填充统一格式 Cache;     ║
    // ║       Pack 阶段 4 个 Cache → JointConstraintFPW4; WarmStart 统一求解 ║
    // ╚═══════════════════════════════════════════════════════════════════════╝

    /// <summary>
    /// 7 种关节类型的 <see cref="JointWarmStartCache"/> 构建器。
    /// <para>在 Prepare 完成后调用, 从各类型 SoA 池读取冲量与锚臂填充统一格式。</para>
    /// <para>所有方法为 static, 无状态, Burst-inline。</para>
    /// </summary>
    [BurstCompile]
    public static unsafe class JointWarmStartCacheBuilder
    {
        /// <summary>
        /// Distance 关节 WarmStart 缓存构建: P = u * (equalityImpulse + lowerImpulse - upperImpulse)。
        /// <para>功能: 从 Prepare 缓存读 WorldAnchor/U 与冲量列, 输出统一 P/rA/rB, AxialA=AxialB=0 (纯线性)。</para>
        /// </summary>
        /// <param name="pool">Distance SoA 池指针</param>
        /// <param name="pl">池内行下标</param>
        /// <param name="simA">Body A SimIndex</param>
        /// <param name="simB">Body B SimIndex</param>
        /// <param name="states">Body 状态 SoA (用于读 COM)</param>
        /// <param name="sims">Body Sim SoA (用于读 COM position)</param>
        /// <param name="cache">输出缓存</param>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void BuildDistance(
            SideStoreBlock* pool, int pl,
            int simA, int simB,
            in BodyStateSoA states, in BodySimSoA sims,
            out JointWarmStartCache cache)
        {
            FP ux = FP.FromRaw(((long*)pool->GetArrayRaw(DistanceJointColumns.Ux))[pl]);
            FP uy = FP.FromRaw(((long*)pool->GetArrayRaw(DistanceJointColumns.Uy))[pl]);

            FP eqImp = FP.FromRaw(((long*)pool->GetArrayRaw(DistanceJointColumns.Impulse))[pl]);
            FP loImp = FP.FromRaw(((long*)pool->GetArrayRaw(DistanceJointColumns.ImpulseLower))[pl]);
            FP hiImp = FP.FromRaw(((long*)pool->GetArrayRaw(DistanceJointColumns.ImpulseUpper))[pl]);
            FP axial = eqImp + loImp - hiImp;

            cache.Px = ux * axial;
            cache.Py = uy * axial;
            cache.AxialA = FP.Zero;
            cache.AxialB = FP.Zero;

            FP waX = FP.FromRaw(((long*)pool->GetArrayRaw(DistanceJointColumns.WorldAnchorAX))[pl]);
            FP waY = FP.FromRaw(((long*)pool->GetArrayRaw(DistanceJointColumns.WorldAnchorAY))[pl]);
            FP wbX = FP.FromRaw(((long*)pool->GetArrayRaw(DistanceJointColumns.WorldAnchorBX))[pl]);
            FP wbY = FP.FromRaw(((long*)pool->GetArrayRaw(DistanceJointColumns.WorldAnchorBY))[pl]);

            FP comAx = simA != BodyStateSoA.NullSimIndex ? FP.FromRaw(sims.PosX[simA]) : FP.Zero;
            FP comAy = simA != BodyStateSoA.NullSimIndex ? FP.FromRaw(sims.PosY[simA]) : FP.Zero;
            FP comBx = simB != BodyStateSoA.NullSimIndex ? FP.FromRaw(sims.PosX[simB]) : FP.Zero;
            FP comBy = simB != BodyStateSoA.NullSimIndex ? FP.FromRaw(sims.PosY[simB]) : FP.Zero;

            cache.rAx = waX - comAx;
            cache.rAy = waY - comAy;
            cache.rBx = wbX - comBx;
            cache.rBy = wbY - comBy;
        }

        /// <summary>
        /// Revolute 关节 WarmStart 缓存构建: P = (ImpulseX, ImpulseY), Axial = spring + motor + lower - upper。
        /// <para>功能: 从 Prepare 缓存读 AnchorA/B (COM-relative 锚臂) 与冲量列。</para>
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void BuildRevolute(
            SideStoreBlock* pool, int pl,
            out JointWarmStartCache cache)
        {
            cache.Px = FP.FromRaw(((long*)pool->GetArrayRaw(RevoluteJointColumns.ImpulseX))[pl]);
            cache.Py = FP.FromRaw(((long*)pool->GetArrayRaw(RevoluteJointColumns.ImpulseY))[pl]);

            FP springI = FP.FromRaw(((long*)pool->GetArrayRaw(RevoluteJointColumns.SpringImpulse))[pl]);
            FP motorI = FP.FromRaw(((long*)pool->GetArrayRaw(RevoluteJointColumns.MotorImpulse))[pl]);
            FP lowerI = FP.FromRaw(((long*)pool->GetArrayRaw(RevoluteJointColumns.LowerImpulse))[pl]);
            FP upperI = FP.FromRaw(((long*)pool->GetArrayRaw(RevoluteJointColumns.UpperImpulse))[pl]);
            FP axial = springI + motorI + lowerI - upperI;
            cache.AxialA = axial;
            cache.AxialB = axial;

            cache.rAx = FP.FromRaw(((long*)pool->GetArrayRaw(RevoluteJointColumns.AnchorAX))[pl]);
            cache.rAy = FP.FromRaw(((long*)pool->GetArrayRaw(RevoluteJointColumns.AnchorAY))[pl]);
            cache.rBx = FP.FromRaw(((long*)pool->GetArrayRaw(RevoluteJointColumns.AnchorBX))[pl]);
            cache.rBy = FP.FromRaw(((long*)pool->GetArrayRaw(RevoluteJointColumns.AnchorBY))[pl]);
        }

        /// <summary>
        /// Prismatic 关节 WarmStart 缓存构建: P = axis*axial + perp*perpIx; AxialA/B 用 a1/a2 + s1/s2 杠杆臂。
        /// <para>功能: 需从 Prepare 缓存读 AnchorA/B、AxisA、DeltaCenter, 重建 lever arms。</para>
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void BuildPrismatic(
            SideStoreBlock* pool, int pl,
            out JointWarmStartCache cache)
        {
            FP springI = FP.FromRaw(((long*)pool->GetArrayRaw(PrismaticJointColumns.SpringImpulse))[pl]);
            FP motorI = FP.FromRaw(((long*)pool->GetArrayRaw(PrismaticJointColumns.MotorImpulse))[pl]);
            FP lowerI = FP.FromRaw(((long*)pool->GetArrayRaw(PrismaticJointColumns.LowerImpulse))[pl]);
            FP upperI = FP.FromRaw(((long*)pool->GetArrayRaw(PrismaticJointColumns.UpperImpulse))[pl]);
            FP axialImpulse = springI + motorI + lowerI - upperI;

            FP perpIx = FP.FromRaw(((long*)pool->GetArrayRaw(PrismaticJointColumns.ImpulseX))[pl]);
            FP perpIy = FP.FromRaw(((long*)pool->GetArrayRaw(PrismaticJointColumns.ImpulseY))[pl]);

            FP rAx = FP.FromRaw(((long*)pool->GetArrayRaw(PrismaticJointColumns.AnchorAX))[pl]);
            FP rAy = FP.FromRaw(((long*)pool->GetArrayRaw(PrismaticJointColumns.AnchorAY))[pl]);
            FP rBx = FP.FromRaw(((long*)pool->GetArrayRaw(PrismaticJointColumns.AnchorBX))[pl]);
            FP rBy = FP.FromRaw(((long*)pool->GetArrayRaw(PrismaticJointColumns.AnchorBY))[pl]);

            FP axX = FP.FromRaw(((long*)pool->GetArrayRaw(PrismaticJointColumns.AxisAX))[pl]);
            FP axY = FP.FromRaw(((long*)pool->GetArrayRaw(PrismaticJointColumns.AxisAY))[pl]);

            FP dcX = FP.FromRaw(((long*)pool->GetArrayRaw(PrismaticJointColumns.DeltaCenterX))[pl]);
            FP dcY = FP.FromRaw(((long*)pool->GetArrayRaw(PrismaticJointColumns.DeltaCenterY))[pl]);

            FP perpX = -axY;
            FP perpY = axX;

            FP dPlusRaX = dcX + rAx;
            FP dPlusRaY = dcY + rAy;
            FP a1 = dPlusRaX * axY - dPlusRaY * axX;
            FP a2 = rBx * axY - rBy * axX;
            FP s1 = dPlusRaX * perpY - dPlusRaY * perpX;
            FP s2 = rBx * perpY - rBy * perpX;

            cache.Px = axX * axialImpulse + perpX * perpIx;
            cache.Py = axY * axialImpulse + perpY * perpIx;
            cache.AxialA = axialImpulse * a1 + perpIx * s1 + perpIy;
            cache.AxialB = axialImpulse * a2 + perpIx * s2 + perpIy;
            cache.rAx = FP.Zero;
            cache.rAy = FP.Zero;
            cache.rBx = FP.Zero;
            cache.rBy = FP.Zero;
        }

        /// <summary>
        /// Weld 关节 WarmStart 缓存构建: P = (ImpulseX, ImpulseY), Axial = ImpulseA。
        /// <para>功能: 从 Prepare 缓存读 AnchorA/B (COM-relative 锚臂) 与冲量列。</para>
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void BuildWeld(
            SideStoreBlock* pool, int pl,
            out JointWarmStartCache cache)
        {
            cache.Px = FP.FromRaw(((long*)pool->GetArrayRaw(WeldJointColumns.ImpulseX))[pl]);
            cache.Py = FP.FromRaw(((long*)pool->GetArrayRaw(WeldJointColumns.ImpulseY))[pl]);
            FP ia = FP.FromRaw(((long*)pool->GetArrayRaw(WeldJointColumns.ImpulseA))[pl]);
            cache.AxialA = ia;
            cache.AxialB = ia;

            cache.rAx = FP.FromRaw(((long*)pool->GetArrayRaw(WeldJointColumns.AnchorAX))[pl]);
            cache.rAy = FP.FromRaw(((long*)pool->GetArrayRaw(WeldJointColumns.AnchorAY))[pl]);
            cache.rBx = FP.FromRaw(((long*)pool->GetArrayRaw(WeldJointColumns.AnchorBX))[pl]);
            cache.rBy = FP.FromRaw(((long*)pool->GetArrayRaw(WeldJointColumns.AnchorBY))[pl]);
        }

        /// <summary>
        /// Wheel 关节 WarmStart 缓存构建: P = axis*axial + perp*perpImpulse; AxialA/B 用 lever arms + 马达。
        /// <para>功能: 需从 Prepare 缓存读 AnchorA/B、AxisA、DeltaCenter, 重建 lever arms; 马达冲量作为独立角冲量。</para>
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void BuildWheel(
            SideStoreBlock* pool, int pl,
            out JointWarmStartCache cache)
        {
            FP springI = FP.FromRaw(((long*)pool->GetArrayRaw(WheelJointColumns.SpringImpulse))[pl]);
            FP lowerI = FP.FromRaw(((long*)pool->GetArrayRaw(WheelJointColumns.LowerImpulse))[pl]);
            FP upperI = FP.FromRaw(((long*)pool->GetArrayRaw(WheelJointColumns.UpperImpulse))[pl]);
            FP axialImpulse = springI + lowerI - upperI;

            FP motorImpulse = FP.FromRaw(((long*)pool->GetArrayRaw(WheelJointColumns.MotorImpulse))[pl]);
            FP perpImpulse = FP.FromRaw(((long*)pool->GetArrayRaw(WheelJointColumns.PerpImpulse))[pl]);

            FP rAx = FP.FromRaw(((long*)pool->GetArrayRaw(WheelJointColumns.AnchorAX))[pl]);
            FP rAy = FP.FromRaw(((long*)pool->GetArrayRaw(WheelJointColumns.AnchorAY))[pl]);
            FP rBx = FP.FromRaw(((long*)pool->GetArrayRaw(WheelJointColumns.AnchorBX))[pl]);
            FP rBy = FP.FromRaw(((long*)pool->GetArrayRaw(WheelJointColumns.AnchorBY))[pl]);

            FP axX = FP.FromRaw(((long*)pool->GetArrayRaw(WheelJointColumns.AxisAX))[pl]);
            FP axY = FP.FromRaw(((long*)pool->GetArrayRaw(WheelJointColumns.AxisAY))[pl]);

            FP dcX = FP.FromRaw(((long*)pool->GetArrayRaw(WheelJointColumns.DeltaCenterX))[pl]);
            FP dcY = FP.FromRaw(((long*)pool->GetArrayRaw(WheelJointColumns.DeltaCenterY))[pl]);

            FP perpX = -axY;
            FP perpY = axX;

            FP dPlusRaX = dcX + rAx;
            FP dPlusRaY = dcY + rAy;
            FP a1 = dPlusRaX * axY - dPlusRaY * axX;
            FP a2 = rBx * axY - rBy * axX;
            FP s1 = dPlusRaX * perpY - dPlusRaY * perpX;
            FP s2 = rBx * perpY - rBy * perpX;

            cache.Px = axX * axialImpulse + perpX * perpImpulse;
            cache.Py = axY * axialImpulse + perpY * perpImpulse;
            cache.AxialA = axialImpulse * a1 + perpImpulse * s1 + motorImpulse;
            cache.AxialB = axialImpulse * a2 + perpImpulse * s2 + motorImpulse;
            cache.rAx = FP.Zero;
            cache.rAy = FP.Zero;
            cache.rBx = FP.Zero;
            cache.rBy = FP.Zero;
        }

        /// <summary>
        /// Motor 关节 WarmStart 缓存构建: P = (LinearImpX, LinearImpY) 直接作用于质心 (rA=rB=0), Axial = AngularImpulse。
        /// <para>功能: 马达关节没有锚臂, 线冲量在 COM 直接施加。</para>
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void BuildMotor(
            SideStoreBlock* pool, int pl,
            out JointWarmStartCache cache)
        {
            cache.Px = FP.FromRaw(((long*)pool->GetArrayRaw(MotorJointColumns.LinearImpulseX))[pl]);
            cache.Py = FP.FromRaw(((long*)pool->GetArrayRaw(MotorJointColumns.LinearImpulseY))[pl]);
            FP angI = FP.FromRaw(((long*)pool->GetArrayRaw(MotorJointColumns.AngularImpulse))[pl]);
            cache.AxialA = angI;
            cache.AxialB = angI;
            cache.rAx = FP.Zero;
            cache.rAy = FP.Zero;
            cache.rBx = FP.Zero;
            cache.rBy = FP.Zero;
        }

        /// <summary>
        /// Mouse 关节 WarmStart 缓存构建: 单 body (BodyB), IndexA=NullSimIndex, InvMassA=InvIA=0, rA=0, AxialA=0。
        /// <para>功能: P = (ImpulseX, ImpulseY), AxialB = AngularImpulse, rBx/rBy 从 Prepare 缓存 AnchorBX/BY 读取。</para>
        /// <para>安全: Sentinel slot[0] InvMass/InvI=0 保证 Scatter 写回 0。</para>
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void BuildMouse(
            SideStoreBlock* pool, int pl,
            out JointWarmStartCache cache)
        {
            cache.Px = FP.FromRaw(((long*)pool->GetArrayRaw(MouseJointColumns.ImpulseX))[pl]);
            cache.Py = FP.FromRaw(((long*)pool->GetArrayRaw(MouseJointColumns.ImpulseY))[pl]);
            cache.AxialA = FP.Zero;
            cache.AxialB = FP.FromRaw(((long*)pool->GetArrayRaw(MouseJointColumns.AngularImpulse))[pl]);
            cache.rAx = FP.Zero;
            cache.rAy = FP.Zero;
            cache.rBx = FP.FromRaw(((long*)pool->GetArrayRaw(MouseJointColumns.AnchorBX))[pl]);
            cache.rBy = FP.FromRaw(((long*)pool->GetArrayRaw(MouseJointColumns.AnchorBY))[pl]);
        }

        /// <summary>
        /// 按类型分发构建 WarmStart 缓存 (统一入口)。
        /// <para>功能: PrepareJointsForIsland 在 per-type 循环中调用, 避免调用方重复 switch。</para>
        /// </summary>
        /// <param name="type">关节类型</param>
        /// <param name="pool">对应类型 SoA 池指针</param>
        /// <param name="pl">池内行下标</param>
        /// <param name="simA">Body A SimIndex</param>
        /// <param name="simB">Body B SimIndex</param>
        /// <param name="states">Body 状态 SoA</param>
        /// <param name="sims">Body Sim SoA</param>
        /// <param name="cache">输出缓存</param>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void Build(
            JointType type,
            SideStoreBlock* pool, int pl,
            int simA, int simB,
            in BodyStateSoA states, in BodySimSoA sims,
            out JointWarmStartCache cache)
        {
            switch (type)
            {
                case JointType.Distance:
                    BuildDistance(pool, pl, simA, simB, states, sims, out cache);
                    break;
                case JointType.Revolute:
                    BuildRevolute(pool, pl, out cache);
                    break;
                case JointType.Prismatic:
                    BuildPrismatic(pool, pl, out cache);
                    break;
                case JointType.Weld:
                    BuildWeld(pool, pl, out cache);
                    break;
                case JointType.Wheel:
                    BuildWheel(pool, pl, out cache);
                    break;
                case JointType.Motor:
                    BuildMotor(pool, pl, out cache);
                    break;
                case JointType.Mouse:
                    BuildMouse(pool, pl, out cache);
                    break;
                default:
                    cache = default;
                    break;
            }
        }

        /// <summary>
        /// 将 4 个 <see cref="JointWarmStartCache"/> 打包为一个 <see cref="JointConstraintFPW4"/>。
        /// <para>功能: Pack 阶段 — 每 4 个 cache 填入 SIMD 宽体; 不足 4 个时 padding lane 用 NullSimIndex + 全零。</para>
        /// </summary>
        /// <param name="caches">4 个缓存 (不足时调用方填 default)</param>
        /// <param name="indexA">4 个 Body A SimIndex</param>
        /// <param name="indexB">4 个 Body B SimIndex</param>
        /// <param name="sims">Body Sim SoA (读取 InvMass/InvInertia)</param>
        /// <param name="result">输出 FPW4 打包块</param>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void PackFPW4(
            JointWarmStartCache* caches,
            int4 indexA, int4 indexB,
            in BodySimSoA sims,
            out JointConstraintFPW4 result)
        {
            result.IndexA = indexA;
            result.IndexB = indexB;

            result.InvMassA = new FPW4(
                FP.FromRaw(sims.InvMass[indexA.x]),
                FP.FromRaw(sims.InvMass[indexA.y]),
                FP.FromRaw(sims.InvMass[indexA.z]),
                FP.FromRaw(sims.InvMass[indexA.w]));
            result.InvIA = new FPW4(
                FP.FromRaw(sims.InvInertia[indexA.x]),
                FP.FromRaw(sims.InvInertia[indexA.y]),
                FP.FromRaw(sims.InvInertia[indexA.z]),
                FP.FromRaw(sims.InvInertia[indexA.w]));
            result.InvMassB = new FPW4(
                FP.FromRaw(sims.InvMass[indexB.x]),
                FP.FromRaw(sims.InvMass[indexB.y]),
                FP.FromRaw(sims.InvMass[indexB.z]),
                FP.FromRaw(sims.InvMass[indexB.w]));
            result.InvIB = new FPW4(
                FP.FromRaw(sims.InvInertia[indexB.x]),
                FP.FromRaw(sims.InvInertia[indexB.y]),
                FP.FromRaw(sims.InvInertia[indexB.z]),
                FP.FromRaw(sims.InvInertia[indexB.w]));

            result.Px = new FPW4(caches[0].Px, caches[1].Px, caches[2].Px, caches[3].Px);
            result.Py = new FPW4(caches[0].Py, caches[1].Py, caches[2].Py, caches[3].Py);
            result.AxialA = new FPW4(caches[0].AxialA, caches[1].AxialA, caches[2].AxialA, caches[3].AxialA);
            result.AxialB = new FPW4(caches[0].AxialB, caches[1].AxialB, caches[2].AxialB, caches[3].AxialB);
            result.rAx = new FPW4(caches[0].rAx, caches[1].rAx, caches[2].rAx, caches[3].rAx);
            result.rAy = new FPW4(caches[0].rAy, caches[1].rAy, caches[2].rAy, caches[3].rAy);
            result.rBx = new FPW4(caches[0].rBx, caches[1].rBx, caches[2].rBx, caches[3].rBx);
            result.rBy = new FPW4(caches[0].rBy, caches[1].rBy, caches[2].rBy, caches[3].rBy);
        }
    }
}
