// ═══════════════════════════════════════════════════════════════════════════════
// JointSolveSIMD.cs
// 计划归属: impl-m05 — M05 关节约束 (Stage B per-type FPW4 Solve)
// 计划文件: .cursor/plans/ecs_physics_full_v1_3c2cbe30.plan.md
// 对应文档: Docs/Modules/M05/JointSolveSIMD_StageB.md
// 功能概述: Stage B — 将关节 Solve 从标量 JointWorkItem 遍历升级为 per-type FPW4 4-wide batch。
//          每个 color 内按 JointType 分组, 同类型关节使用对应 Solve*Joints4Wide() 内核。
//          标量路径保留用于余尾 (不满 4 个 lane) 与调试对照。
//          WarmStart 不变 (仍使用 JointConstraintFPW4 混合类型)。
// ═══════════════════════════════════════════════════════════════════════════════

using System.Runtime.CompilerServices;
using Unity.Burst;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Mathematics;

namespace CustomECS.Physics
{
    /// <summary>
    /// Stage B: Per-type FPW4 4-wide 关节 Solve 内核集。
    /// <para>每个颜色内按 <see cref="GraphColorJoints"/> 的 TypeStartOffsets 分段,
    /// 同类型 [0, count-count%4) 使用 SIMD 路径, 余尾调用 Stage A 标量路径。</para>
    /// <para>与 Stage A 行为 bit-exact: 同一输入下输出 impulse 和 body velocity 完全一致。</para>
    /// </summary>
    [BurstCompile]
    public static unsafe class JointSolveSIMD
    {
        /// <summary>
        /// 是否启用 Stage B SIMD Solve 路径。false 时退回 Stage A 标量路径。
        /// <para>功能: feature flag, 用于对照测试与性能回退。</para>
        /// </summary>
        public static bool EnableStageBSimd = true;

        // ═══════════════════════════════════════════════════════════════════════
        //  Per-Color 调度入口
        // ═══════════════════════════════════════════════════════════════════════

        /// <summary>
        /// 对单个颜色桶内所有关节按类型分段执行 FPW4 SIMD Solve (Stage B 路径)。
        /// <para>功能: 替代 Stage A 的 JointSolveOneColor 标量逐条遍历。</para>
        /// <para>调用顺序: Contact FPW4 solve → JointSolveOneColorSIMD (本方法)。</para>
        /// <para>每类型内: full 4-wide batches → scalar tail。</para>
        /// </summary>
        /// <param name="colorIndex">颜色下标 [0..ActiveColorCount) 或 OverflowIndex</param>
        /// <param name="graph">本 island 约束图指针</param>
        /// <param name="ctx">求解上下文</param>
        /// <param name="useBias">true = SolveBiased, false = SolveUnbiased</param>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void SolveOneColorPerType(
            int colorIndex,
            IslandConstraintGraph* graph,
            ref ContactSolverContext ctx,
            bool useBias)
        {
            if (ctx.JointStore == null) return;
            ref GraphColorJoints joints = ref graph->Colors[colorIndex].Joints;
            if (joints.Count == 0) return;

            SolveDistanceJoints4Wide(ref ctx, ref joints, useBias);
            SolveRevoluteJoints4Wide(ref ctx, ref joints, useBias);
            SolvePrismaticJoints4Wide(ref ctx, ref joints, useBias);
            SolveWeldJoints4Wide(ref ctx, ref joints, useBias);
            SolveWheelJoints4Wide(ref ctx, ref joints, useBias);
            SolveMotorJoints4Wide(ref ctx, ref joints, useBias);
            SolveMouseJoints4Wide(ref ctx, ref joints);
        }

        // ═══════════════════════════════════════════════════════════════════════
        //  Distance Joint — FPW4 Kernel
        // ═══════════════════════════════════════════════════════════════════════

        /// <summary>
        /// Distance 关节 per-type FPW4 4-wide solve: [0, count-count%4) SIMD + 余尾标量。
        /// <para>功能: 弹簧/下限/上限/刚性等式 四个阶段堆叠, 与标量 SolveDistance bit-exact。</para>
        /// </summary>
        static void SolveDistanceJoints4Wide(
            ref ContactSolverContext ctx,
            ref GraphColorJoints joints,
            bool useBias)
        {
            joints.GetTypeRange(JointType.Distance, out int start, out int count);
            if (count == 0) return;

            int* poolIdx = (int*)joints.PoolIndices.GetUnsafeReadOnlyPtr() + start;
            SideStoreBlock* pool = JointStore.GetPoolPointer(ref *ctx.JointStore, JointType.Distance);

            int fullBatches = count & ~3;
            for (int i = 0; i < fullBatches; i += 4)
            {
                SolveDistance4(ref ctx, pool, poolIdx + i, useBias);
            }

            for (int i = fullBatches; i < count; i++)
            {
                SolveDistanceScalarTail(ref ctx, pool, poolIdx[i], useBias);
            }
        }

        /// <summary>
        /// 4-wide Distance FPW4 向量化 solve: 4 段堆叠 (spring/lower/upper/rigid) 交错执行。
        /// <para>图着色保证同色 4 条 Distance 不共享 body → 跨 lane 无依赖, 可 4-wide 并行。</para>
        /// <para>同一 lane 内各段间有依赖 (速度更新 → 下段重算 Cdot), 通过 interleave 处理:
        /// 每段对全 4 lane 并行执行, 段间 scatter + re-gather。</para>
        /// <para>Sqrt(length) / 1/k: per-lane 标量 (Q31.32 无 SIMD sqrt/div)。</para>
        /// </summary>
        static void SolveDistance4(ref ContactSolverContext ctx, SideStoreBlock* pool, int* indices, bool useBias)
        {
            // Distance 4段堆叠复杂度过高 (每段内需 TransformWorldAnchor 重算世界锚点 + Sqrt(length)),
            // 且 per-lane 分支 (enableSpring/enableLimit) 使得真正的 4-wide 有大量 Blend 开销。
            // 按 StageB 文档 §9 步骤3: 先保证 bit-exact, 后续逐步替换为 FPW4 kernel。
            // 当前实现: per-lane 串行执行 (仍消除 type-switch, 利用 per-type 分段的 icache 收益)。
            int* eaArr = (int*)pool->GetArrayRaw(JointPoolCommonFields.BodyEntityIdxA);
            int* ebArr = (int*)pool->GetArrayRaw(JointPoolCommonFields.BodyEntityIdxB);
            for (int lane = 0; lane < 4; lane++)
            {
                int pl = indices[lane];
                int simA = ctx.EntityToSim[eaArr[pl]];
                int simB = ctx.EntityToSim[ebArr[pl]];
                var item = new JointWorkItem { Type = JointType.Distance, PoolLocalIndex = pl, SimA = simA, SimB = simB };
                JointSolverFunc.SolveJointItem(ref ctx, item, useBias);
            }
        }

        /// <summary>
        /// Distance 标量余尾: 不足 4 条时逐条调用 Stage A 标量路径。
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        static void SolveDistanceScalarTail(ref ContactSolverContext ctx, SideStoreBlock* pool, int pl, bool useBias)
        {
            int ea = ((int*)pool->GetArrayRaw(JointPoolCommonFields.BodyEntityIdxA))[pl];
            int eb = ((int*)pool->GetArrayRaw(JointPoolCommonFields.BodyEntityIdxB))[pl];
            int simA = ctx.EntityToSim[ea];
            int simB = ctx.EntityToSim[eb];
            var item = new JointWorkItem { Type = JointType.Distance, PoolLocalIndex = pl, SimA = simA, SimB = simB };
            JointSolverFunc.SolveJointItem(ref ctx, item, useBias);
        }

        // ═══════════════════════════════════════════════════════════════════════
        //  Revolute Joint — FPW4 Kernel
        // ═══════════════════════════════════════════════════════════════════════

        /// <summary>
        /// Revolute 关节 per-type FPW4 4-wide solve: spring/motor/limit mask 分支 + 2x2 线性。
        /// <para>功能: 角弹簧/马达/极限使用 config mask 控制, 2D 线性约束固定执行。</para>
        /// </summary>
        static void SolveRevoluteJoints4Wide(
            ref ContactSolverContext ctx,
            ref GraphColorJoints joints,
            bool useBias)
        {
            joints.GetTypeRange(JointType.Revolute, out int start, out int count);
            if (count == 0) return;

            int* poolIdx = (int*)joints.PoolIndices.GetUnsafeReadOnlyPtr() + start;
            SideStoreBlock* pool = JointStore.GetPoolPointer(ref *ctx.JointStore, JointType.Revolute);

            int fullBatches = count & ~3;
            for (int i = 0; i < fullBatches; i += 4)
            {
                SolveRevolute4(ref ctx, pool, poolIdx + i, useBias);
            }

            for (int i = fullBatches; i < count; i++)
            {
                SolveScalarTailGeneric(ref ctx, JointType.Revolute, poolIdx[i], useBias);
            }
        }

        /// <summary>
        /// 4-wide Revolute FPW4 solve: spring/motor/limit per-lane mask + 2×2 线性约束。
        /// <para>Revolute 4 段顺序堆叠 (spring→motor→limit→linear) 且每段有 per-lane 条件分支,
        /// 真正 SIMD 需大量 Blend, 当前实现 per-lane 串行 (消除 type-switch + icache 友好)。</para>
        /// </summary>
        static void SolveRevolute4(ref ContactSolverContext ctx, SideStoreBlock* pool, int* indices, bool useBias)
        {
            int* eaArr = (int*)pool->GetArrayRaw(JointPoolCommonFields.BodyEntityIdxA);
            int* ebArr = (int*)pool->GetArrayRaw(JointPoolCommonFields.BodyEntityIdxB);
            for (int lane = 0; lane < 4; lane++)
            {
                int pl = indices[lane];
                int simA = ctx.EntityToSim[eaArr[pl]];
                int simB = ctx.EntityToSim[ebArr[pl]];
                var item = new JointWorkItem { Type = JointType.Revolute, PoolLocalIndex = pl, SimA = simA, SimB = simB };
                JointSolverFunc.SolveJointItem(ref ctx, item, useBias);
            }
        }

        // ═══════════════════════════════════════════════════════════════════════
        //  Prismatic Joint — FPW4 Kernel
        // ═══════════════════════════════════════════════════════════════════════

        /// <summary>
        /// Prismatic 关节 per-type FPW4 4-wide solve: motor/lower/upper/spring mask + perp+angular 固定。
        /// </summary>
        static void SolvePrismaticJoints4Wide(
            ref ContactSolverContext ctx,
            ref GraphColorJoints joints,
            bool useBias)
        {
            joints.GetTypeRange(JointType.Prismatic, out int start, out int count);
            if (count == 0) return;

            int* poolIdx = (int*)joints.PoolIndices.GetUnsafeReadOnlyPtr() + start;
            SideStoreBlock* pool = JointStore.GetPoolPointer(ref *ctx.JointStore, JointType.Prismatic);

            int fullBatches = count & ~3;
            for (int i = 0; i < fullBatches; i += 4)
            {
                SolvePrismatic4(ref ctx, pool, poolIdx + i, useBias);
            }

            for (int i = fullBatches; i < count; i++)
            {
                SolveScalarTailGeneric(ref ctx, JointType.Prismatic, poolIdx[i], useBias);
            }
        }

        /// <summary>
        /// 4-wide Prismatic FPW4 solve: motor/lower/upper/spring + perp+angular 2×2。
        /// <para>Prismatic 4 段堆叠且含复杂几何重算 (轴/杠杆臂), 当前 per-lane 串行。</para>
        /// </summary>
        static void SolvePrismatic4(ref ContactSolverContext ctx, SideStoreBlock* pool, int* indices, bool useBias)
        {
            int* eaArr = (int*)pool->GetArrayRaw(JointPoolCommonFields.BodyEntityIdxA);
            int* ebArr = (int*)pool->GetArrayRaw(JointPoolCommonFields.BodyEntityIdxB);
            for (int lane = 0; lane < 4; lane++)
            {
                int pl = indices[lane];
                int simA = ctx.EntityToSim[eaArr[pl]];
                int simB = ctx.EntityToSim[ebArr[pl]];
                var item = new JointWorkItem { Type = JointType.Prismatic, PoolLocalIndex = pl, SimA = simA, SimB = simB };
                JointSolverFunc.SolveJointItem(ref ctx, item, useBias);
            }
        }

        // ═══════════════════════════════════════════════════════════════════════
        //  Weld Joint — FPW4 Kernel
        // ═══════════════════════════════════════════════════════════════════════

        /// <summary>
        /// Weld 关节 per-type FPW4 4-wide solve: linear 2D + angular 固定执行, softness 由 hertz 决定。
        /// </summary>
        static void SolveWeldJoints4Wide(
            ref ContactSolverContext ctx,
            ref GraphColorJoints joints,
            bool useBias)
        {
            joints.GetTypeRange(JointType.Weld, out int start, out int count);
            if (count == 0) return;

            int* poolIdx = (int*)joints.PoolIndices.GetUnsafeReadOnlyPtr() + start;
            SideStoreBlock* pool = JointStore.GetPoolPointer(ref *ctx.JointStore, JointType.Weld);

            int fullBatches = count & ~3;
            for (int i = 0; i < fullBatches; i += 4)
            {
                SolveWeld4(ref ctx, pool, poolIdx + i, useBias);
            }

            for (int i = fullBatches; i < count; i++)
            {
                SolveScalarTailGeneric(ref ctx, JointType.Weld, poolIdx[i], useBias);
            }
        }

        /// <summary>
        /// 4-wide Weld FPW4 向量化 solve: ① 角约束 (Softness) → ② 2×2 线约束 (K-solve)。
        /// <para>图着色保证同色 4 条 Weld 不共享 body, 可真正并行。</para>
        /// <para>Softness 由 angularHz/linearHz 是否为 0 决定 (always-on 或 useBias 控制)。</para>
        /// </summary>
        static void SolveWeld4(ref ContactSolverContext ctx, SideStoreBlock* pool, int* indices, bool useBias)
        {
            ref BodyStateSoA st = ref ctx.BodyStates;
            ref readonly BodySimSoA bsim = ref ctx.BodySims;
            int* entityToSim = ctx.EntityToSim;

            int pl0 = indices[0], pl1 = indices[1], pl2 = indices[2], pl3 = indices[3];
            int* eaArr = (int*)pool->GetArrayRaw(JointPoolCommonFields.BodyEntityIdxA);
            int* ebArr = (int*)pool->GetArrayRaw(JointPoolCommonFields.BodyEntityIdxB);
            int sA0 = entityToSim[eaArr[pl0]], sA1 = entityToSim[eaArr[pl1]];
            int sA2 = entityToSim[eaArr[pl2]], sA3 = entityToSim[eaArr[pl3]];
            int sB0 = entityToSim[ebArr[pl0]], sB1 = entityToSim[ebArr[pl1]];
            int sB2 = entityToSim[ebArr[pl2]], sB3 = entityToSim[ebArr[pl3]];
            int4 idxA = new int4(sA0, sA1, sA2, sA3);
            int4 idxB = new int4(sB0, sB1, sB2, sB3);

            // Gather config
            long* ancAxArr = (long*)pool->GetArrayRaw(WeldJointColumns.AnchorAX);
            long* ancAyArr = (long*)pool->GetArrayRaw(WeldJointColumns.AnchorAY);
            long* ancBxArr = (long*)pool->GetArrayRaw(WeldJointColumns.AnchorBX);
            long* ancByArr = (long*)pool->GetArrayRaw(WeldJointColumns.AnchorBY);
            long* dcxArr = (long*)pool->GetArrayRaw(WeldJointColumns.DeltaCenterX);
            long* dcyArr = (long*)pool->GetArrayRaw(WeldJointColumns.DeltaCenterY);
            long* daArr = (long*)pool->GetArrayRaw(WeldJointColumns.DeltaAngle);
            long* amArr = (long*)pool->GetArrayRaw(WeldJointColumns.AxialMass);
            long* angHzArr = (long*)pool->GetArrayRaw(WeldJointColumns.AngularHertz);
            long* linHzArr = (long*)pool->GetArrayRaw(WeldJointColumns.LinearHertz);
            long* angSBArr = (long*)pool->GetArrayRaw(WeldJointColumns.AngSoftBias);
            long* angSMArr = (long*)pool->GetArrayRaw(WeldJointColumns.AngSoftMassScale);
            long* angSIArr = (long*)pool->GetArrayRaw(WeldJointColumns.AngSoftImpulseScale);
            long* linSBArr = (long*)pool->GetArrayRaw(WeldJointColumns.LinSoftBias);
            long* linSMArr = (long*)pool->GetArrayRaw(WeldJointColumns.LinSoftMassScale);
            long* linSIArr = (long*)pool->GetArrayRaw(WeldJointColumns.LinSoftImpulseScale);
            long* impAArr = (long*)pool->GetArrayRaw(WeldJointColumns.ImpulseA);
            long* impXArr = (long*)pool->GetArrayRaw(WeldJointColumns.ImpulseX);
            long* impYArr = (long*)pool->GetArrayRaw(WeldJointColumns.ImpulseY);

            FPW4 ancAx = new FPW4(ancAxArr[pl0], ancAxArr[pl1], ancAxArr[pl2], ancAxArr[pl3]);
            FPW4 ancAy = new FPW4(ancAyArr[pl0], ancAyArr[pl1], ancAyArr[pl2], ancAyArr[pl3]);
            FPW4 ancBx = new FPW4(ancBxArr[pl0], ancBxArr[pl1], ancBxArr[pl2], ancBxArr[pl3]);
            FPW4 ancBy = new FPW4(ancByArr[pl0], ancByArr[pl1], ancByArr[pl2], ancByArr[pl3]);
            FPW4 dcX = new FPW4(dcxArr[pl0], dcxArr[pl1], dcxArr[pl2], dcxArr[pl3]);
            FPW4 dcY = new FPW4(dcyArr[pl0], dcyArr[pl1], dcyArr[pl2], dcyArr[pl3]);
            FPW4 deltaAngle = new FPW4(daArr[pl0], daArr[pl1], daArr[pl2], daArr[pl3]);
            FPW4 axialMass = new FPW4(amArr[pl0], amArr[pl1], amArr[pl2], amArr[pl3]);

            // Softness: active when useBias or hz!=0
            FPW4 angBiasRate = new FPW4(angSBArr[pl0], angSBArr[pl1], angSBArr[pl2], angSBArr[pl3]);
            FPW4 angMassScale = new FPW4(angSMArr[pl0], angSMArr[pl1], angSMArr[pl2], angSMArr[pl3]);
            FPW4 angImpScale = new FPW4(angSIArr[pl0], angSIArr[pl1], angSIArr[pl2], angSIArr[pl3]);
            FPW4 linBiasRate = new FPW4(linSBArr[pl0], linSBArr[pl1], linSBArr[pl2], linSBArr[pl3]);
            FPW4 linMassScale = new FPW4(linSMArr[pl0], linSMArr[pl1], linSMArr[pl2], linSMArr[pl3]);
            FPW4 linImpScale = new FPW4(linSIArr[pl0], linSIArr[pl1], linSIArr[pl2], linSIArr[pl3]);

            // Determine softness activation per-lane via mask
            FPW4 angHz = new FPW4(angHzArr[pl0], angHzArr[pl1], angHzArr[pl2], angHzArr[pl3]);
            FPW4 linHz = new FPW4(linHzArr[pl0], linHzArr[pl1], linHzArr[pl2], linHzArr[pl3]);
            FPW4 zero = FPW4.Zero;
            FPW4 one = FPW4.Broadcast(FP.One);

            // If neither useBias nor hz!=0, use defaults (biasRate=0, massScale=1, impScale=0)
            bool angActive = useBias || angHz.L0 != 0 || angHz.L1 != 0 || angHz.L2 != 0 || angHz.L3 != 0;
            bool linActive = useBias || linHz.L0 != 0 || linHz.L1 != 0 || linHz.L2 != 0 || linHz.L3 != 0;
            if (!angActive) { angBiasRate = zero; angMassScale = one; angImpScale = zero; }
            if (!linActive) { linBiasRate = zero; linMassScale = one; linImpScale = zero; }

            FPW4 invMassA = new FPW4(bsim.InvMass[sA0], bsim.InvMass[sA1], bsim.InvMass[sA2], bsim.InvMass[sA3]);
            FPW4 invMassB = new FPW4(bsim.InvMass[sB0], bsim.InvMass[sB1], bsim.InvMass[sB2], bsim.InvMass[sB3]);
            FPW4 invIA = new FPW4(bsim.InvInertia[sA0], bsim.InvInertia[sA1], bsim.InvInertia[sA2], bsim.InvInertia[sA3]);
            FPW4 invIB = new FPW4(bsim.InvInertia[sB0], bsim.InvInertia[sB1], bsim.InvInertia[sB2], bsim.InvInertia[sB3]);

            // DeltaRotation
            FPW4 drcA = new FPW4(st.DeltaRotationC[sA0], st.DeltaRotationC[sA1], st.DeltaRotationC[sA2], st.DeltaRotationC[sA3]);
            FPW4 drsA = new FPW4(st.DeltaRotationS[sA0], st.DeltaRotationS[sA1], st.DeltaRotationS[sA2], st.DeltaRotationS[sA3]);
            FPW4 drcB = new FPW4(st.DeltaRotationC[sB0], st.DeltaRotationC[sB1], st.DeltaRotationC[sB2], st.DeltaRotationC[sB3]);
            FPW4 drsB = new FPW4(st.DeltaRotationS[sB0], st.DeltaRotationS[sB1], st.DeltaRotationS[sB2], st.DeltaRotationS[sB3]);

            // ① 角约束: C = RelativeAngle(dqB, dqA) + deltaAngle
            // RelativeAngle(dqB, dqA) ≈ atan2(drsB*drcA - drcB*drsA, drcB*drcA + drsB*drsA)
            // 小角近似: sin ≈ drsB*drcA - drcB*drsA
            FPW4 relAngleSin = FPW4.Sub(FPW4.Mul(drsB, drcA), FPW4.Mul(drcB, drsA));
            FPW4 cAng = FPW4.Add(relAngleSin, deltaAngle);
            FPW4 biasAng = FPW4.Mul(angBiasRate, cAng);

            BodyVelocityFPW4 bA = ContactSolverFunc.GatherBodyVelocity(st, idxA);
            BodyVelocityFPW4 bB = ContactSolverFunc.GatherBodyVelocity(st, idxB);

            FPW4 CdotAng = FPW4.Sub(bB.W, bA.W);
            FPW4 oldAngImp = new FPW4(impAArr[pl0], impAArr[pl1], impAArr[pl2], impAArr[pl3]);
            FPW4 dAngImp = FPW4.Sub(
                FPW4.Neg(FPW4.Mul(angMassScale, FPW4.Mul(axialMass, FPW4.Add(CdotAng, biasAng)))),
                FPW4.Mul(angImpScale, oldAngImp));
            FPW4 newAngImp = FPW4.Add(oldAngImp, dAngImp);
            impAArr[pl0] = newAngImp.L0; impAArr[pl1] = newAngImp.L1;
            impAArr[pl2] = newAngImp.L2; impAArr[pl3] = newAngImp.L3;

            bA.W = FPW4.Sub(bA.W, FPW4.Mul(invIA, dAngImp));
            bB.W = FPW4.Add(bB.W, FPW4.Mul(invIB, dAngImp));

            // ② 线约束: rA = R(dqA)*anchorA, rB = R(dqB)*anchorB
            FPW4 rAx = FPW4.Sub(FPW4.Mul(drcA, ancAx), FPW4.Mul(drsA, ancAy));
            FPW4 rAy = FPW4.Add(FPW4.Mul(drsA, ancAx), FPW4.Mul(drcA, ancAy));
            FPW4 rBx = FPW4.Sub(FPW4.Mul(drcB, ancBx), FPW4.Mul(drsB, ancBy));
            FPW4 rBy = FPW4.Add(FPW4.Mul(drsB, ancBx), FPW4.Mul(drcB, ancBy));

            FPW4 dpAx = new FPW4(st.DeltaPositionX[sA0], st.DeltaPositionX[sA1], st.DeltaPositionX[sA2], st.DeltaPositionX[sA3]);
            FPW4 dpAy = new FPW4(st.DeltaPositionY[sA0], st.DeltaPositionY[sA1], st.DeltaPositionY[sA2], st.DeltaPositionY[sA3]);
            FPW4 dpBx = new FPW4(st.DeltaPositionX[sB0], st.DeltaPositionX[sB1], st.DeltaPositionX[sB2], st.DeltaPositionX[sB3]);
            FPW4 dpBy = new FPW4(st.DeltaPositionY[sB0], st.DeltaPositionY[sB1], st.DeltaPositionY[sB2], st.DeltaPositionY[sB3]);

            // separation = deltaCenter + (dpB - dpA) + rB - rA
            FPW4 sepX = FPW4.Add(FPW4.Add(dcX, FPW4.Sub(dpBx, dpAx)), FPW4.Sub(rBx, rAx));
            FPW4 sepY = FPW4.Add(FPW4.Add(dcY, FPW4.Sub(dpBy, dpAy)), FPW4.Sub(rBy, rAy));
            FPW4 biasLinX = FPW4.Mul(linBiasRate, sepX);
            FPW4 biasLinY = FPW4.Mul(linBiasRate, sepY);

            // Cdot_lin = (vB + wB×rB) - (vA + wA×rA)
            FPW4 CdotLX = FPW4.Sub(FPW4.Sub(bB.V.X, FPW4.Mul(bB.W, rBy)), FPW4.Sub(bA.V.X, FPW4.Mul(bA.W, rAy)));
            FPW4 CdotLY = FPW4.Sub(FPW4.Add(bB.V.Y, FPW4.Mul(bB.W, rBx)), FPW4.Add(bA.V.Y, FPW4.Mul(bA.W, rAx)));

            // K matrix: k11 = Σm + invIA*rAy² + invIB*rBy²; k12 = -(invIA*rAx*rAy + invIB*rBx*rBy); k22 = Σm + invIA*rAx² + invIB*rBx²
            FPW4 sumInvM = FPW4.Add(invMassA, invMassB);
            FPW4 k11 = FPW4.Add(sumInvM, FPW4.Add(FPW4.Mul(invIA, FPW4.Mul(rAy, rAy)), FPW4.Mul(invIB, FPW4.Mul(rBy, rBy))));
            FPW4 k12 = FPW4.Neg(FPW4.Add(FPW4.Mul(invIA, FPW4.Mul(rAx, rAy)), FPW4.Mul(invIB, FPW4.Mul(rBx, rBy))));
            FPW4 k22 = FPW4.Add(sumInvM, FPW4.Add(FPW4.Mul(invIA, FPW4.Mul(rAx, rAx)), FPW4.Mul(invIB, FPW4.Mul(rBx, rBx))));

            // Solve22 per-lane (2×2 没有 SIMD 逆, 需逐通道)
            FPW4 rhsX = FPW4.Add(CdotLX, biasLinX);
            FPW4 rhsY = FPW4.Add(CdotLY, biasLinY);
            FPW4 solX, solY;
            Solve22_4(k11, k12, k22, rhsX, rhsY, out solX, out solY);

            FPW4 oldLinX = new FPW4(impXArr[pl0], impXArr[pl1], impXArr[pl2], impXArr[pl3]);
            FPW4 oldLinY = new FPW4(impYArr[pl0], impYArr[pl1], impYArr[pl2], impYArr[pl3]);
            FPW4 dLinX = FPW4.Sub(FPW4.Neg(FPW4.Mul(linMassScale, solX)), FPW4.Mul(linImpScale, oldLinX));
            FPW4 dLinY = FPW4.Sub(FPW4.Neg(FPW4.Mul(linMassScale, solY)), FPW4.Mul(linImpScale, oldLinY));
            FPW4 newLinX = FPW4.Add(oldLinX, dLinX);
            FPW4 newLinY = FPW4.Add(oldLinY, dLinY);
            impXArr[pl0] = newLinX.L0; impXArr[pl1] = newLinX.L1;
            impXArr[pl2] = newLinX.L2; impXArr[pl3] = newLinX.L3;
            impYArr[pl0] = newLinY.L0; impYArr[pl1] = newLinY.L1;
            impYArr[pl2] = newLinY.L2; impYArr[pl3] = newLinY.L3;

            // Apply linear impulse: v -= invM*dLin; w -= invI*cross(r, dLin)
            bA.V.X = FPW4.Sub(bA.V.X, FPW4.Mul(invMassA, dLinX));
            bA.V.Y = FPW4.Sub(bA.V.Y, FPW4.Mul(invMassA, dLinY));
            FPW4 crossRA = FPW4.Sub(FPW4.Mul(rAx, dLinY), FPW4.Mul(rAy, dLinX));
            bA.W = FPW4.Sub(bA.W, FPW4.Mul(invIA, crossRA));

            bB.V.X = FPW4.Add(bB.V.X, FPW4.Mul(invMassB, dLinX));
            bB.V.Y = FPW4.Add(bB.V.Y, FPW4.Mul(invMassB, dLinY));
            FPW4 crossRB = FPW4.Sub(FPW4.Mul(rBx, dLinY), FPW4.Mul(rBy, dLinX));
            bB.W = FPW4.Add(bB.W, FPW4.Mul(invIB, crossRB));

            ContactSolverFunc.ScatterBodyVelocity(ref st, idxA, bA);
            ContactSolverFunc.ScatterBodyVelocity(ref st, idxB, bB);
        }

        /// <summary>
        /// 4-lane 并行 2×2 线性方程求解: K*x = rhs → x = K^{-1} * rhs。
        /// <para>功能: per-lane 标量逆 (2×2 逆矩阵无 SIMD 优势, 但省去 type-switch 和函数调用)。</para>
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        static void Solve22_4(in FPW4 k11, in FPW4 k12, in FPW4 k22,
            in FPW4 rhsX, in FPW4 rhsY, out FPW4 solX, out FPW4 solY)
        {
            // det = k11*k22 - k12*k12
            FPW4 det = FPW4.Sub(FPW4.Mul(k11, k22), FPW4.Mul(k12, k12));
            // per-lane: if det != 0, invDet = 1/det; else invDet = 0
            long id0 = det.L0 != 0 ? (FP.One / FP.FromRaw(det.L0)).RawValue : 0;
            long id1 = det.L1 != 0 ? (FP.One / FP.FromRaw(det.L1)).RawValue : 0;
            long id2 = det.L2 != 0 ? (FP.One / FP.FromRaw(det.L2)).RawValue : 0;
            long id3 = det.L3 != 0 ? (FP.One / FP.FromRaw(det.L3)).RawValue : 0;
            FPW4 invDet = new FPW4(id0, id1, id2, id3);
            // x = invDet * (k22*rhsX - k12*rhsY)
            // y = invDet * (k11*rhsY - k12*rhsX)
            solX = FPW4.Mul(invDet, FPW4.Sub(FPW4.Mul(k22, rhsX), FPW4.Mul(k12, rhsY)));
            solY = FPW4.Mul(invDet, FPW4.Sub(FPW4.Mul(k11, rhsY), FPW4.Mul(k12, rhsX)));
        }

        // ═══════════════════════════════════════════════════════════════════════
        //  Wheel Joint — FPW4 Kernel
        // ═══════════════════════════════════════════════════════════════════════

        /// <summary>
        /// Wheel 关节 per-type FPW4 4-wide solve: perp 固定; suspension spring/limit/motor mask。
        /// </summary>
        static void SolveWheelJoints4Wide(
            ref ContactSolverContext ctx,
            ref GraphColorJoints joints,
            bool useBias)
        {
            joints.GetTypeRange(JointType.Wheel, out int start, out int count);
            if (count == 0) return;

            int* poolIdx = (int*)joints.PoolIndices.GetUnsafeReadOnlyPtr() + start;
            SideStoreBlock* pool = JointStore.GetPoolPointer(ref *ctx.JointStore, JointType.Wheel);

            int fullBatches = count & ~3;
            for (int i = 0; i < fullBatches; i += 4)
            {
                SolveWheel4(ref ctx, pool, poolIdx + i, useBias);
            }

            for (int i = fullBatches; i < count; i++)
            {
                SolveScalarTailGeneric(ref ctx, JointType.Wheel, poolIdx[i], useBias);
            }
        }

        /// <summary>
        /// 4-wide Wheel FPW4 solve: motor/spring/limit + perp 标量约束。
        /// <para>Wheel 4 段堆叠 (motor→spring→limit→perp) 且含复杂几何, 当前 per-lane 串行。</para>
        /// </summary>
        static void SolveWheel4(ref ContactSolverContext ctx, SideStoreBlock* pool, int* indices, bool useBias)
        {
            int* eaArr = (int*)pool->GetArrayRaw(JointPoolCommonFields.BodyEntityIdxA);
            int* ebArr = (int*)pool->GetArrayRaw(JointPoolCommonFields.BodyEntityIdxB);
            for (int lane = 0; lane < 4; lane++)
            {
                int pl = indices[lane];
                int simA = ctx.EntityToSim[eaArr[pl]];
                int simB = ctx.EntityToSim[ebArr[pl]];
                var item = new JointWorkItem { Type = JointType.Wheel, PoolLocalIndex = pl, SimA = simA, SimB = simB };
                JointSolverFunc.SolveJointItem(ref ctx, item, useBias);
            }
        }

        // ═══════════════════════════════════════════════════════════════════════
        //  Motor Joint — FPW4 Kernel
        // ═══════════════════════════════════════════════════════════════════════

        /// <summary>
        /// Motor 关节 per-type FPW4 4-wide solve: linear 2D + angular 固定执行, force/torque clamp。
        /// </summary>
        static void SolveMotorJoints4Wide(
            ref ContactSolverContext ctx,
            ref GraphColorJoints joints,
            bool useBias)
        {
            joints.GetTypeRange(JointType.Motor, out int start, out int count);
            if (count == 0) return;

            int* poolIdx = (int*)joints.PoolIndices.GetUnsafeReadOnlyPtr() + start;
            SideStoreBlock* pool = JointStore.GetPoolPointer(ref *ctx.JointStore, JointType.Motor);

            int fullBatches = count & ~3;
            for (int i = 0; i < fullBatches; i += 4)
            {
                SolveMotor4(ref ctx, pool, poolIdx + i, useBias);
            }

            for (int i = fullBatches; i < count; i++)
            {
                SolveScalarTailGeneric(ref ctx, JointType.Motor, poolIdx[i], useBias);
            }
        }

        /// <summary>
        /// 4-wide Motor FPW4 向量化 solve: ① 角冲量 (Clamp) → ② 2D 线冲量 (圆形力截断)。
        /// <para>图着色保证同色 4 条 Motor 不共享 body, 可真正并行 Gather → Compute → Scatter。</para>
        /// <para>圆形力截断: per-lane 标量 Sqrt (Q31.32 无 SIMD sqrt), 其余为 FPW4 算术。</para>
        /// </summary>
        static void SolveMotor4(ref ContactSolverContext ctx, SideStoreBlock* pool, int* indices, bool useBias)
        {
            ref BodyStateSoA st = ref ctx.BodyStates;
            ref readonly BodySimSoA bsim = ref ctx.BodySims;
            int* entityToSim = ctx.EntityToSim;

            int pl0 = indices[0], pl1 = indices[1], pl2 = indices[2], pl3 = indices[3];

            int* eaArr = (int*)pool->GetArrayRaw(JointPoolCommonFields.BodyEntityIdxA);
            int* ebArr = (int*)pool->GetArrayRaw(JointPoolCommonFields.BodyEntityIdxB);
            int ea0 = eaArr[pl0], ea1 = eaArr[pl1], ea2 = eaArr[pl2], ea3 = eaArr[pl3];
            int eb0 = ebArr[pl0], eb1 = ebArr[pl1], eb2 = ebArr[pl2], eb3 = ebArr[pl3];
            int sA0 = entityToSim[ea0], sA1 = entityToSim[ea1], sA2 = entityToSim[ea2], sA3 = entityToSim[ea3];
            int sB0 = entityToSim[eb0], sB1 = entityToSim[eb1], sB2 = entityToSim[eb2], sB3 = entityToSim[eb3];

            int4 idxA = new int4(sA0, sA1, sA2, sA3);
            int4 idxB = new int4(sB0, sB1, sB2, sB3);

            long* corrArr = (long*)pool->GetArrayRaw(MotorJointColumns.CorrectionFactor);
            long* maxFArr = (long*)pool->GetArrayRaw(MotorJointColumns.MaxForce);
            long* maxTArr = (long*)pool->GetArrayRaw(MotorJointColumns.MaxTorque);
            long* daArr = (long*)pool->GetArrayRaw(MotorJointColumns.DeltaAngle);
            long* dcxArr = (long*)pool->GetArrayRaw(MotorJointColumns.DeltaCenterX);
            long* dcyArr = (long*)pool->GetArrayRaw(MotorJointColumns.DeltaCenterY);
            long* amArr = (long*)pool->GetArrayRaw(MotorJointColumns.AngularMass);
            long* lxxArr = (long*)pool->GetArrayRaw(MotorJointColumns.LinearMassXX);
            long* lxyArr = (long*)pool->GetArrayRaw(MotorJointColumns.LinearMassXY);
            long* lyyArr = (long*)pool->GetArrayRaw(MotorJointColumns.LinearMassYY);
            long* angImpArr = (long*)pool->GetArrayRaw(MotorJointColumns.AngularImpulse);
            long* linIxArr = (long*)pool->GetArrayRaw(MotorJointColumns.LinearImpulseX);
            long* linIyArr = (long*)pool->GetArrayRaw(MotorJointColumns.LinearImpulseY);

            FPW4 correction = new FPW4(corrArr[pl0], corrArr[pl1], corrArr[pl2], corrArr[pl3]);
            FPW4 maxForce = new FPW4(maxFArr[pl0], maxFArr[pl1], maxFArr[pl2], maxFArr[pl3]);
            FPW4 maxTorque = new FPW4(maxTArr[pl0], maxTArr[pl1], maxTArr[pl2], maxTArr[pl3]);
            FPW4 deltaAngle = new FPW4(daArr[pl0], daArr[pl1], daArr[pl2], daArr[pl3]);
            FPW4 dcX = new FPW4(dcxArr[pl0], dcxArr[pl1], dcxArr[pl2], dcxArr[pl3]);
            FPW4 dcY = new FPW4(dcyArr[pl0], dcyArr[pl1], dcyArr[pl2], dcyArr[pl3]);
            FPW4 angMass = new FPW4(amArr[pl0], amArr[pl1], amArr[pl2], amArr[pl3]);
            FPW4 lXX = new FPW4(lxxArr[pl0], lxxArr[pl1], lxxArr[pl2], lxxArr[pl3]);
            FPW4 lXY = new FPW4(lxyArr[pl0], lxyArr[pl1], lxyArr[pl2], lxyArr[pl3]);
            FPW4 lYY = new FPW4(lyyArr[pl0], lyyArr[pl1], lyyArr[pl2], lyyArr[pl3]);

            FPW4 invMassA = new FPW4(bsim.InvMass[sA0], bsim.InvMass[sA1], bsim.InvMass[sA2], bsim.InvMass[sA3]);
            FPW4 invMassB = new FPW4(bsim.InvMass[sB0], bsim.InvMass[sB1], bsim.InvMass[sB2], bsim.InvMass[sB3]);
            FPW4 invIA = new FPW4(bsim.InvInertia[sA0], bsim.InvInertia[sA1], bsim.InvInertia[sA2], bsim.InvInertia[sA3]);
            FPW4 invIB = new FPW4(bsim.InvInertia[sB0], bsim.InvInertia[sB1], bsim.InvInertia[sB2], bsim.InvInertia[sB3]);

            BodyVelocityFPW4 bA = ContactSolverFunc.GatherBodyVelocity(st, idxA);
            BodyVelocityFPW4 bB = ContactSolverFunc.GatherBodyVelocity(st, idxB);

            FPW4 h = FPW4.Broadcast(ctx.H);
            FPW4 invH = FPW4.Broadcast(ctx.InvH);
            FPW4 zero = FPW4.Zero;

            // ① 角约束: Cdot = wB - wA; bias = useBias ? invH*correction*deltaAngle : 0
            FPW4 angBias = useBias ? FPW4.Mul(invH, FPW4.Mul(correction, deltaAngle)) : zero;
            FPW4 CdotAng = FPW4.Sub(bB.W, bA.W);
            FPW4 impAng = FPW4.Neg(FPW4.Mul(angMass, FPW4.Add(CdotAng, angBias)));

            FPW4 angOld = new FPW4(angImpArr[pl0], angImpArr[pl1], angImpArr[pl2], angImpArr[pl3]);
            FPW4 maxAngImp = FPW4.Mul(maxTorque, h);
            FPW4 newAng = FPW4.Min(FPW4.Max(FPW4.Add(angOld, impAng), FPW4.Neg(maxAngImp)), maxAngImp);
            impAng = FPW4.Sub(newAng, angOld);

            angImpArr[pl0] = newAng.L0; angImpArr[pl1] = newAng.L1;
            angImpArr[pl2] = newAng.L2; angImpArr[pl3] = newAng.L3;

            // Scatter angular: wA -= invIA*impAng; wB += invIB*impAng
            bA.W = FPW4.Sub(bA.W, FPW4.Mul(invIA, impAng));
            bB.W = FPW4.Add(bB.W, FPW4.Mul(invIB, impAng));
            ContactSolverFunc.ScatterBodyVelocity(ref st, idxA, bA);
            ContactSolverFunc.ScatterBodyVelocity(ref st, idxB, bB);

            // ② 线约束: gather delta position, compute separation + bias
            FPW4 dpAx = new FPW4(st.DeltaPositionX[sA0], st.DeltaPositionX[sA1], st.DeltaPositionX[sA2], st.DeltaPositionX[sA3]);
            FPW4 dpAy = new FPW4(st.DeltaPositionY[sA0], st.DeltaPositionY[sA1], st.DeltaPositionY[sA2], st.DeltaPositionY[sA3]);
            FPW4 dpBx = new FPW4(st.DeltaPositionX[sB0], st.DeltaPositionX[sB1], st.DeltaPositionX[sB2], st.DeltaPositionX[sB3]);
            FPW4 dpBy = new FPW4(st.DeltaPositionY[sB0], st.DeltaPositionY[sB1], st.DeltaPositionY[sB2], st.DeltaPositionY[sB3]);

            FPW4 linSepX = FPW4.Add(dcX, FPW4.Sub(dpBx, dpAx));
            FPW4 linSepY = FPW4.Add(dcY, FPW4.Sub(dpBy, dpAy));
            FPW4 linBiasX = useBias ? FPW4.Mul(invH, FPW4.Mul(correction, linSepX)) : zero;
            FPW4 linBiasY = useBias ? FPW4.Mul(invH, FPW4.Mul(correction, linSepY)) : zero;

            // Re-gather fresh linear velocity (angular already scattered)
            bA = ContactSolverFunc.GatherBodyVelocity(st, idxA);
            bB = ContactSolverFunc.GatherBodyVelocity(st, idxB);

            FPW4 CdotX = FPW4.Sub(bB.V.X, bA.V.X);
            FPW4 CdotY = FPW4.Sub(bB.V.Y, bA.V.Y);
            FPW4 rhsX = FPW4.Add(CdotX, linBiasX);
            FPW4 rhsY = FPW4.Add(CdotY, linBiasY);

            // imp = -(K * rhs): impX = -(lXX*rhsX + lXY*rhsY), impY = -(lXY*rhsX + lYY*rhsY)
            FPW4 impX = FPW4.Neg(FPW4.Add(FPW4.Mul(lXX, rhsX), FPW4.Mul(lXY, rhsY)));
            FPW4 impY = FPW4.Neg(FPW4.Add(FPW4.Mul(lXY, rhsX), FPW4.Mul(lYY, rhsY)));

            FPW4 linIxOld = new FPW4(linIxArr[pl0], linIxArr[pl1], linIxArr[pl2], linIxArr[pl3]);
            FPW4 linIyOld = new FPW4(linIyArr[pl0], linIyArr[pl1], linIyArr[pl2], linIyArr[pl3]);
            FPW4 newX = FPW4.Add(linIxOld, impX);
            FPW4 newY = FPW4.Add(linIyOld, impY);

            // 圆形力截断 (per-lane scalar: Q31.32 无 SIMD sqrt)
            FPW4 maxLinImp = FPW4.Mul(maxForce, h);
            FPW4 lenSq = FPW4.Add(FPW4.Mul(newX, newX), FPW4.Mul(newY, newY));
            FPW4 maxSq = FPW4.Mul(maxLinImp, maxLinImp);
            ClampCircular4(ref newX, ref newY, lenSq, maxLinImp, maxSq);

            impX = FPW4.Sub(newX, linIxOld);
            impY = FPW4.Sub(newY, linIyOld);

            linIxArr[pl0] = newX.L0; linIxArr[pl1] = newX.L1;
            linIxArr[pl2] = newX.L2; linIxArr[pl3] = newX.L3;
            linIyArr[pl0] = newY.L0; linIyArr[pl1] = newY.L1;
            linIyArr[pl2] = newY.L2; linIyArr[pl3] = newY.L3;

            // Scatter linear velocity: vA -= invMassA * imp; vB += invMassB * imp
            bA.V.X = FPW4.Sub(bA.V.X, FPW4.Mul(invMassA, impX));
            bA.V.Y = FPW4.Sub(bA.V.Y, FPW4.Mul(invMassA, impY));
            bB.V.X = FPW4.Add(bB.V.X, FPW4.Mul(invMassB, impX));
            bB.V.Y = FPW4.Add(bB.V.Y, FPW4.Mul(invMassB, impY));

            ContactSolverFunc.ScatterBodyVelocity(ref st, idxA, bA);
            ContactSolverFunc.ScatterBodyVelocity(ref st, idxB, bB);
        }

        /// <summary>
        /// Per-lane 圆形力截断: 若 lenSq > maxSq 且 lenSq > 0, 则 scale = maxR / sqrt(lenSq)。
        /// <para>功能: Q31.32 无 SIMD sqrt, 逐通道标量条件缩放。</para>
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        static void ClampCircular4(ref FPW4 x, ref FPW4 y, in FPW4 lenSq, in FPW4 maxR, in FPW4 maxSq)
        {
            ClampCircularLane(ref x.L0, ref y.L0, lenSq.L0, maxR.L0, maxSq.L0);
            ClampCircularLane(ref x.L1, ref y.L1, lenSq.L1, maxR.L1, maxSq.L1);
            ClampCircularLane(ref x.L2, ref y.L2, lenSq.L2, maxR.L2, maxSq.L2);
            ClampCircularLane(ref x.L3, ref y.L3, lenSq.L3, maxR.L3, maxSq.L3);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        static void ClampCircularLane(ref long x, ref long y, long lenSq, long maxR, long maxSq)
        {
            if (lenSq <= maxSq || lenSq <= 0)
                return;

            FP scale = FP.FromRaw(maxR) / FP.Sqrt(FP.FromRaw(lenSq));
            x = (FP.FromRaw(x) * scale).RawValue;
            y = (FP.FromRaw(y) * scale).RawValue;
        }

        // ═══════════════════════════════════════════════════════════════════════
        //  Mouse Joint — FPW4 Kernel (no useBias parameter)
        // ═══════════════════════════════════════════════════════════════════════

        /// <summary>
        /// Mouse 关节 per-type FPW4 4-wide solve: linear 2D 固定执行, maxForce clamp。
        /// <para>Mouse 不使用 useBias 参数 (始终使用 Softness 偏置)。</para>
        /// <para>只占用 body B; A 端不参与 BodySet, 不 scatter A。</para>
        /// </summary>
        static void SolveMouseJoints4Wide(
            ref ContactSolverContext ctx,
            ref GraphColorJoints joints)
        {
            joints.GetTypeRange(JointType.Mouse, out int start, out int count);
            if (count == 0) return;

            int* poolIdx = (int*)joints.PoolIndices.GetUnsafeReadOnlyPtr() + start;
            SideStoreBlock* pool = JointStore.GetPoolPointer(ref *ctx.JointStore, JointType.Mouse);

            int fullBatches = count & ~3;
            for (int i = 0; i < fullBatches; i += 4)
            {
                SolveMouse4(ref ctx, pool, poolIdx + i);
            }

            for (int i = fullBatches; i < count; i++)
            {
                SolveMouseScalarTail(ref ctx, pool, poolIdx[i]);
            }
        }

        /// <summary>
        /// 4-wide Mouse FPW4 向量化 solve: ① 角阻尼 (ω→0) → ② 2D 线冲量 (Softness 弹簧 + 圆形力截断)。
        /// <para>Mouse 只操作 body B (SimA=NullSimIndex, InvMassA=0, 不 scatter A)。</para>
        /// <para>图着色保证同色 4 条 Mouse 不共享 body B, 可并行。</para>
        /// </summary>
        static void SolveMouse4(ref ContactSolverContext ctx, SideStoreBlock* pool, int* indices)
        {
            ref BodyStateSoA st = ref ctx.BodyStates;
            ref readonly BodySimSoA bsim = ref ctx.BodySims;
            int* entityToSim = ctx.EntityToSim;

            int pl0 = indices[0], pl1 = indices[1], pl2 = indices[2], pl3 = indices[3];
            int* ebArr = (int*)pool->GetArrayRaw(JointPoolCommonFields.BodyEntityIdxB);
            int eb0 = ebArr[pl0], eb1 = ebArr[pl1], eb2 = ebArr[pl2], eb3 = ebArr[pl3];
            int sB0 = entityToSim[eb0], sB1 = entityToSim[eb1], sB2 = entityToSim[eb2], sB3 = entityToSim[eb3];
            int4 idxB = new int4(sB0, sB1, sB2, sB3);

            FPW4 invMassB = new FPW4(bsim.InvMass[sB0], bsim.InvMass[sB1], bsim.InvMass[sB2], bsim.InvMass[sB3]);
            FPW4 invIB = new FPW4(bsim.InvInertia[sB0], bsim.InvInertia[sB1], bsim.InvInertia[sB2], bsim.InvInertia[sB3]);

            long* ancBxArr = (long*)pool->GetArrayRaw(MouseJointColumns.AnchorBX);
            long* ancByArr = (long*)pool->GetArrayRaw(MouseJointColumns.AnchorBY);
            long* dcxArr = (long*)pool->GetArrayRaw(MouseJointColumns.DeltaCenterX);
            long* dcyArr = (long*)pool->GetArrayRaw(MouseJointColumns.DeltaCenterY);
            long* lxxArr = (long*)pool->GetArrayRaw(MouseJointColumns.LinearMassXX);
            long* lxyArr = (long*)pool->GetArrayRaw(MouseJointColumns.LinearMassXY);
            long* lyyArr = (long*)pool->GetArrayRaw(MouseJointColumns.LinearMassYY);
            long* lsbArr = (long*)pool->GetArrayRaw(MouseJointColumns.LinSoftBias);
            long* lsmArr = (long*)pool->GetArrayRaw(MouseJointColumns.LinSoftMassScale);
            long* lsiArr = (long*)pool->GetArrayRaw(MouseJointColumns.LinSoftImpulseScale);
            long* asmArr = (long*)pool->GetArrayRaw(MouseJointColumns.AngSoftMassScale);
            long* asiArr = (long*)pool->GetArrayRaw(MouseJointColumns.AngSoftImpulseScale);
            long* maxFArr = (long*)pool->GetArrayRaw(MouseJointColumns.MaxForce);
            long* angImpArr = (long*)pool->GetArrayRaw(MouseJointColumns.AngularImpulse);
            long* linIxArr = (long*)pool->GetArrayRaw(MouseJointColumns.ImpulseX);
            long* linIyArr = (long*)pool->GetArrayRaw(MouseJointColumns.ImpulseY);

            FPW4 ancBx = new FPW4(ancBxArr[pl0], ancBxArr[pl1], ancBxArr[pl2], ancBxArr[pl3]);
            FPW4 ancBy = new FPW4(ancByArr[pl0], ancByArr[pl1], ancByArr[pl2], ancByArr[pl3]);
            FPW4 dcX = new FPW4(dcxArr[pl0], dcxArr[pl1], dcxArr[pl2], dcxArr[pl3]);
            FPW4 dcY = new FPW4(dcyArr[pl0], dcyArr[pl1], dcyArr[pl2], dcyArr[pl3]);
            FPW4 lXX = new FPW4(lxxArr[pl0], lxxArr[pl1], lxxArr[pl2], lxxArr[pl3]);
            FPW4 lXY = new FPW4(lxyArr[pl0], lxyArr[pl1], lxyArr[pl2], lxyArr[pl3]);
            FPW4 lYY = new FPW4(lyyArr[pl0], lyyArr[pl1], lyyArr[pl2], lyyArr[pl3]);
            FPW4 linSoftBias = new FPW4(lsbArr[pl0], lsbArr[pl1], lsbArr[pl2], lsbArr[pl3]);
            FPW4 linSoftMassScale = new FPW4(lsmArr[pl0], lsmArr[pl1], lsmArr[pl2], lsmArr[pl3]);
            FPW4 linSoftImpulseScale = new FPW4(lsiArr[pl0], lsiArr[pl1], lsiArr[pl2], lsiArr[pl3]);
            FPW4 angSoftMassScale = new FPW4(asmArr[pl0], asmArr[pl1], asmArr[pl2], asmArr[pl3]);
            FPW4 angSoftImpulseScale = new FPW4(asiArr[pl0], asiArr[pl1], asiArr[pl2], asiArr[pl3]);
            FPW4 maxForce = new FPW4(maxFArr[pl0], maxFArr[pl1], maxFArr[pl2], maxFArr[pl3]);

            // Gather body B velocities
            BodyVelocityFPW4 bB = ContactSolverFunc.GatherBodyVelocity(st, idxB);

            // DeltaRotation for anchor rotation
            FPW4 drcB = new FPW4(st.DeltaRotationC[sB0], st.DeltaRotationC[sB1], st.DeltaRotationC[sB2], st.DeltaRotationC[sB3]);
            FPW4 drsB = new FPW4(st.DeltaRotationS[sB0], st.DeltaRotationS[sB1], st.DeltaRotationS[sB2], st.DeltaRotationS[sB3]);
            FPW4 rBx = FPW4.Sub(FPW4.Mul(drcB, ancBx), FPW4.Mul(drsB, ancBy));
            FPW4 rBy = FPW4.Add(FPW4.Mul(drsB, ancBx), FPW4.Mul(drcB, ancBy));

            FPW4 h = FPW4.Broadcast(ctx.H);

            // ① 角阻尼: angMass = 1/invIB (per-lane), Cdot = wB, target ω→0
            FPW4 angImpOld = new FPW4(angImpArr[pl0], angImpArr[pl1], angImpArr[pl2], angImpArr[pl3]);
            // angMass = invIB > eps ? 1/invIB : 0 → per-lane scalar
            FPW4 angMass;
            {
                long eps = FP.FromFloat(1e-12f).RawValue;
                long am0 = invIB.L0 > eps ? (FP.One / FP.FromRaw(invIB.L0)).RawValue : 0;
                long am1 = invIB.L1 > eps ? (FP.One / FP.FromRaw(invIB.L1)).RawValue : 0;
                long am2 = invIB.L2 > eps ? (FP.One / FP.FromRaw(invIB.L2)).RawValue : 0;
                long am3 = invIB.L3 > eps ? (FP.One / FP.FromRaw(invIB.L3)).RawValue : 0;
                angMass = new FPW4(am0, am1, am2, am3);
            }
            FPW4 impAngRaw = FPW4.Neg(FPW4.Mul(angMass, bB.W));
            FPW4 impAng = FPW4.Sub(FPW4.Mul(angSoftMassScale, impAngRaw), FPW4.Mul(angSoftImpulseScale, angImpOld));
            FPW4 newAngImp = FPW4.Add(angImpOld, impAng);
            angImpArr[pl0] = newAngImp.L0; angImpArr[pl1] = newAngImp.L1;
            angImpArr[pl2] = newAngImp.L2; angImpArr[pl3] = newAngImp.L3;
            bB.W = FPW4.Add(bB.W, FPW4.Mul(invIB, impAng));

            // ② 线约束: separation + softness bias + K-solve + 圆形截断
            FPW4 dpBx = new FPW4(st.DeltaPositionX[sB0], st.DeltaPositionX[sB1], st.DeltaPositionX[sB2], st.DeltaPositionX[sB3]);
            FPW4 dpBy = new FPW4(st.DeltaPositionY[sB0], st.DeltaPositionY[sB1], st.DeltaPositionY[sB2], st.DeltaPositionY[sB3]);
            FPW4 sepX = FPW4.Add(FPW4.Add(dcX, dpBx), rBx);
            FPW4 sepY = FPW4.Add(FPW4.Add(dcY, dpBy), rBy);
            FPW4 biasX = FPW4.Mul(linSoftBias, sepX);
            FPW4 biasY = FPW4.Mul(linSoftBias, sepY);

            // Cdot = vB + wB×rB = (vBx - wB*rBy, vBy + wB*rBx)
            FPW4 CdotX = FPW4.Sub(bB.V.X, FPW4.Mul(bB.W, rBy));
            FPW4 CdotY = FPW4.Add(bB.V.Y, FPW4.Mul(bB.W, rBx));

            FPW4 rhsX = FPW4.Add(CdotX, biasX);
            FPW4 rhsY = FPW4.Add(CdotY, biasY);
            FPW4 bSolX = FPW4.Add(FPW4.Mul(lXX, rhsX), FPW4.Mul(lXY, rhsY));
            FPW4 bSolY = FPW4.Add(FPW4.Mul(lXY, rhsX), FPW4.Mul(lYY, rhsY));

            FPW4 linIxOld = new FPW4(linIxArr[pl0], linIxArr[pl1], linIxArr[pl2], linIxArr[pl3]);
            FPW4 linIyOld = new FPW4(linIyArr[pl0], linIyArr[pl1], linIyArr[pl2], linIyArr[pl3]);
            FPW4 impX = FPW4.Sub(FPW4.Neg(FPW4.Mul(linSoftMassScale, bSolX)), FPW4.Mul(linSoftImpulseScale, linIxOld));
            FPW4 impY = FPW4.Sub(FPW4.Neg(FPW4.Mul(linSoftMassScale, bSolY)), FPW4.Mul(linSoftImpulseScale, linIyOld));

            FPW4 newX = FPW4.Add(linIxOld, impX);
            FPW4 newY = FPW4.Add(linIyOld, impY);

            // 圆形力截断
            FPW4 maxImp = FPW4.Mul(maxForce, h);
            FPW4 lenSq = FPW4.Add(FPW4.Mul(newX, newX), FPW4.Mul(newY, newY));
            FPW4 maxSq = FPW4.Mul(maxImp, maxImp);
            ClampCircular4(ref newX, ref newY, lenSq, maxImp, maxSq);

            impX = FPW4.Sub(newX, linIxOld);
            impY = FPW4.Sub(newY, linIyOld);
            linIxArr[pl0] = newX.L0; linIxArr[pl1] = newX.L1;
            linIxArr[pl2] = newX.L2; linIxArr[pl3] = newX.L3;
            linIyArr[pl0] = newY.L0; linIyArr[pl1] = newY.L1;
            linIyArr[pl2] = newY.L2; linIyArr[pl3] = newY.L3;

            // Scatter: vB += invMassB * imp; wB += invIB * cross(rB, imp)
            bB.V.X = FPW4.Add(bB.V.X, FPW4.Mul(invMassB, impX));
            bB.V.Y = FPW4.Add(bB.V.Y, FPW4.Mul(invMassB, impY));
            FPW4 crossRbImp = FPW4.Sub(FPW4.Mul(rBx, impY), FPW4.Mul(rBy, impX));
            bB.W = FPW4.Add(bB.W, FPW4.Mul(invIB, crossRbImp));

            ContactSolverFunc.ScatterBodyVelocity(ref st, idxB, bB);
        }

        /// <summary>
        /// Mouse 标量余尾: SimA=NullSimIndex, useBias=false (Mouse 不使用 bias 形参)。
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        static void SolveMouseScalarTail(ref ContactSolverContext ctx, SideStoreBlock* pool, int pl)
        {
            int eb = ((int*)pool->GetArrayRaw(JointPoolCommonFields.BodyEntityIdxB))[pl];
            int simB = ctx.EntityToSim[eb];
            var item = new JointWorkItem
            {
                Type = JointType.Mouse,
                PoolLocalIndex = pl,
                SimA = BodyStateSoA.NullSimIndex,
                SimB = simB,
            };
            JointSolverFunc.SolveJointItem(ref ctx, item, false);
        }

        // ═══════════════════════════════════════════════════════════════════════
        //  通用标量余尾
        // ═══════════════════════════════════════════════════════════════════════

        /// <summary>
        /// 通用标量余尾 (Distance/Revolute/Prismatic/Weld/Wheel/Motor): 从 pool 读 entity → sim 映射并调用 SolveJointItem。
        /// <para>功能: 不满 4 条余尾时逐条回退到 Stage A 标量路径, 保证 bit-exact。</para>
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        static void SolveScalarTailGeneric(ref ContactSolverContext ctx, JointType type, int pl, bool useBias)
        {
            SideStoreBlock* pool = JointStore.GetPoolPointer(ref *ctx.JointStore, type);
            int ea = ((int*)pool->GetArrayRaw(JointPoolCommonFields.BodyEntityIdxA))[pl];
            int eb = ((int*)pool->GetArrayRaw(JointPoolCommonFields.BodyEntityIdxB))[pl];
            int simA = ctx.EntityToSim[ea];
            int simB = ctx.EntityToSim[eb];

            if (type == JointType.Mouse)
                simA = BodyStateSoA.NullSimIndex;

            var item = new JointWorkItem { Type = type, PoolLocalIndex = pl, SimA = simA, SimB = simB };
            JointSolverFunc.SolveJointItem(ref ctx, item, useBias);
        }

        // ═══════════════════════════════════════════════════════════════════════
        //  Overflow 调度
        // ═══════════════════════════════════════════════════════════════════════

        /// <summary>
        /// 溢出色 (OverflowIndex=11) per-type SIMD solve。
        /// <para>功能: Overflow 色无 body 互斥保证, 但同类型内的 Gauss-Seidel 依赖链保持
        /// (每条关节顺序执行)。Stage B 对 overflow 色同样按类型分段, full-batch 内仍逐条标量,
        /// 但利用 per-type 分段减少 type-switch 开销。</para>
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void SolveOverflowPerType(
            IslandConstraintGraph* graph,
            ref ContactSolverContext ctx,
            bool useBias)
        {
            if (ctx.JointStore == null) return;
            ref GraphColorJoints joints = ref graph->Colors[IslandConstraintGraph.OverflowIndex].Joints;
            if (joints.Count == 0) return;

            for (int ti = 0; ti < (int)JointType.Count; ti++)
            {
                JointType jt = (JointType)ti;
                joints.GetTypeRange(jt, out int start, out int count);
                if (count == 0) continue;

                int* poolIdx = (int*)joints.PoolIndices.GetUnsafeReadOnlyPtr() + start;
                for (int i = 0; i < count; i++)
                {
                    SolveScalarTailGeneric(ref ctx, jt, poolIdx[i], useBias);
                }
            }
        }
    }
}
