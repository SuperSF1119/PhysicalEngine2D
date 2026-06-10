// ═══════════════════════════════════════════════════════════════════════════════
// JointSolverFunc.cs
// 计划归属: impl-m05 — M05 关节约束 (Prepare + WarmStart + Solve)
// 计划文件: c:\Users\Administrator\.cursor\plans\ecs_physics_full_v1_3c2cbe30.plan.md
// 对应文档: Docs/Modules/M05/JointTypes.md + Module_05_JointConstraints.md
// 功能概述: 七种关节类型的 Prepare / WarmStart / Solve (标量顺序 GS, 每色 JointWorkItems)。
// ═══════════════════════════════════════════════════════════════════════════════

using System.Runtime.CompilerServices;
using Unity.Burst;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Mathematics;
using CustomECS;

namespace CustomECS.Physics
{
    /// <summary>
    /// 关节约束求解静态函数集 (Burst)。
    /// <para>功能: #05 Prepare 填充 JointWorkItem + 各类型 SoA 求解列; TGS 子步 WarmStart/Solve。</para>
    /// </summary>
    [BurstCompile]
    public static unsafe class JointSolverFunc
    {
        static readonly FP Beta = FP.FromFloat(0.2f);

        /// <summary>
        /// 若全局行质量版本快照与当前 <see cref="ContactSolverContext.BodyMassRevisions"/> 不一致,
        /// 将该关节池行上的累计冲量列清零, 避免暖启动在变更后的 InvMass 下复用旧冲量。
        /// <para>功能: M05 文档中 Body 缓存脏检查 — Prepare 前调用, 随后各 Prepare* 重算 K 与偏置。</para>
        /// </summary>
        /// <param name="ctx">求解上下文 (需 JointStore / BodyMassRevisions 已填)</param>
        /// <param name="jt">关节类型</param>
        /// <param name="pool">该类型的 SideStoreBlock</param>
        /// <param name="poolLocal">池内行下标</param>
        /// <param name="globalJointId">全局扁平 jointId</param>
        /// <param name="entityA">体 A EntityIndex</param>
        /// <param name="entityB">体 B EntityIndex</param>
        /// <summary>
        /// 若质量版本快照与当前不一致, 将关节所有冲量累计列清零 (防陈旧缓存导致不稳定)。
        /// <para>功能: Prepare 前置 — 质量变动后冲量缓存无效, 必须从零累积。</para>
        /// </summary>
        static void InvalidateJointWarmStartIfMassRevisionDirty(
            ref ContactSolverContext ctx,
            JointType jt,
            SideStoreBlock* pool,
            int poolLocal,
            int globalJointId,
            int entityA,
            int entityB)
        {
            if (ctx.BodyMassRevisions == null || ctx.JointStore == null || globalJointId < 0)
                return;
            int gCap = ctx.JointStore->GlobalJointBlock.Capacity;
            if ((uint)globalJointId >= (uint)gCap)
                return;
            int* sa = (int*)ctx.JointStore->GlobalJointBlock.GetArrayRaw(JointGlobalFields.MassRevisionSnapA);
            int* sb = (int*)ctx.JointStore->GlobalJointBlock.GetArrayRaw(JointGlobalFields.MassRevisionSnapB);
            int revCap = ctx.BodyMassRevisionCapacity;
            ushort curA = (entityA > 0 && entityA < revCap) ? ctx.BodyMassRevisions[entityA] : (ushort)0;
            ushort curB = (entityB > 0 && entityB < revCap) ? ctx.BodyMassRevisions[entityB] : (ushort)0;
            int snapA = sa[globalJointId];
            int snapB = sb[globalJointId];
            bool dirty = snapA < 0 || snapB < 0 || (ushort)snapA != curA || (ushort)snapB != curB;
            if (!dirty)
                return;

            ZeroAllJointImpulseColumns(jt, pool, poolLocal);
        }

        /// <summary>
        /// 将指定关节行的所有冲量累计列清零。
        /// <para>功能: 质量版本脏/EnableWarmStarting=false 时, 确保 Solve 从零累积开始。</para>
        /// <para>与 <see cref="InvalidateJointWarmStartIfMassRevisionDirty"/> 共享清零逻辑, 避免重复代码。</para>
        /// </summary>
        /// <param name="jt">关节类型</param>
        /// <param name="pool">类型池指针</param>
        /// <param name="poolLocal">池内行下标</param>
        static void ZeroAllJointImpulseColumns(JointType jt, SideStoreBlock* pool, int poolLocal)
        {
            switch (jt)
            {
                case JointType.Distance:
                    ((long*)pool->GetArrayRaw(DistanceJointColumns.Impulse))[poolLocal] = 0;
                    ((long*)pool->GetArrayRaw(DistanceJointColumns.ImpulseLower))[poolLocal] = 0;
                    ((long*)pool->GetArrayRaw(DistanceJointColumns.ImpulseUpper))[poolLocal] = 0;
                    break;
                case JointType.Revolute:
                    ((long*)pool->GetArrayRaw(RevoluteJointColumns.ImpulseX))[poolLocal] = 0;
                    ((long*)pool->GetArrayRaw(RevoluteJointColumns.ImpulseY))[poolLocal] = 0;
                    ((long*)pool->GetArrayRaw(RevoluteJointColumns.SpringImpulse))[poolLocal] = 0;
                    ((long*)pool->GetArrayRaw(RevoluteJointColumns.MotorImpulse))[poolLocal] = 0;
                    ((long*)pool->GetArrayRaw(RevoluteJointColumns.LowerImpulse))[poolLocal] = 0;
                    ((long*)pool->GetArrayRaw(RevoluteJointColumns.UpperImpulse))[poolLocal] = 0;
                    break;
                case JointType.Prismatic:
                    ((long*)pool->GetArrayRaw(PrismaticJointColumns.ImpulseX))[poolLocal] = 0;
                    ((long*)pool->GetArrayRaw(PrismaticJointColumns.ImpulseY))[poolLocal] = 0;
                    ((long*)pool->GetArrayRaw(PrismaticJointColumns.SpringImpulse))[poolLocal] = 0;
                    ((long*)pool->GetArrayRaw(PrismaticJointColumns.MotorImpulse))[poolLocal] = 0;
                    ((long*)pool->GetArrayRaw(PrismaticJointColumns.LowerImpulse))[poolLocal] = 0;
                    ((long*)pool->GetArrayRaw(PrismaticJointColumns.UpperImpulse))[poolLocal] = 0;
                    break;
                case JointType.Weld:
                    ((long*)pool->GetArrayRaw(WeldJointColumns.ImpulseX))[poolLocal] = 0;
                    ((long*)pool->GetArrayRaw(WeldJointColumns.ImpulseY))[poolLocal] = 0;
                    ((long*)pool->GetArrayRaw(WeldJointColumns.ImpulseA))[poolLocal] = 0;
                    break;
                case JointType.Wheel:
                    ((long*)pool->GetArrayRaw(WheelJointColumns.PerpImpulse))[poolLocal] = 0;
                    ((long*)pool->GetArrayRaw(WheelJointColumns.SpringImpulse))[poolLocal] = 0;
                    ((long*)pool->GetArrayRaw(WheelJointColumns.MotorImpulse))[poolLocal] = 0;
                    ((long*)pool->GetArrayRaw(WheelJointColumns.LowerImpulse))[poolLocal] = 0;
                    ((long*)pool->GetArrayRaw(WheelJointColumns.UpperImpulse))[poolLocal] = 0;
                    break;
                case JointType.Motor:
                    ((long*)pool->GetArrayRaw(MotorJointColumns.LinearImpulseX))[poolLocal] = 0;
                    ((long*)pool->GetArrayRaw(MotorJointColumns.LinearImpulseY))[poolLocal] = 0;
                    ((long*)pool->GetArrayRaw(MotorJointColumns.AngularImpulse))[poolLocal] = 0;
                    break;
                case JointType.Mouse:
                    ((long*)pool->GetArrayRaw(MouseJointColumns.ImpulseX))[poolLocal] = 0;
                    ((long*)pool->GetArrayRaw(MouseJointColumns.ImpulseY))[poolLocal] = 0;
                    ((long*)pool->GetArrayRaw(MouseJointColumns.AngularImpulse))[poolLocal] = 0;
                    break;
            }
        }

        /// <summary>
        /// 着色 Compact 完成后, 为每个颜色桶构建 JointWorkItems, 执行 per-type Prepare,
        /// 并为正式颜色打包 <see cref="JointConstraintFPW4"/> SIMD WarmStart 数据。
        /// <para>功能: ConstraintPrepare — 必须在 <see cref="IslandConstraintGraph.CompactAllJoints"/> 之后调用。</para>
        /// <para>EnableWarmStarting=false 时, Prepare 后额外清零所有冲量累计列, 防止陈旧缓存影响 Solve。</para>
        /// <para>Overflow 颜色 (色 11) 不打包 FPW4 (无 body 互斥保证), 保持 scalar JointWorkItems。</para>
        /// </summary>
        /// <param name="ctx">求解上下文 (需已设置 BodyCold / JointStore)</param>
        /// <param name="graph">本 island 约束图</param>
        /// <param name="simStartIndex">本 island Sim 起始下标 (预留)</param>
        /// <param name="invH">1/子步时长 (Prepare 用)</param>
        public static void PrepareJointsForIsland(
            ref ContactSolverContext ctx,
            IslandConstraintGraph* graph,
            int simStartIndex,
            FP invH)
        {
            _ = simStartIndex;
            if (ctx.JointStore == null || ctx.BodyCold == null || ctx.EntityToSim == null)
                return;

            bool warmStartEnabled = ctx.EnableWarmStarting;
            JointWarmStartCache* cacheBuf = stackalloc JointWarmStartCache[4];

            for (int ci = 0; ci < IslandConstraintGraph.MaxColorCount; ci++)
            {
                ref GraphColor col = ref graph->Colors[ci];
                if (!col.JointWorkItems.IsCreated) continue;
                col.JointWorkItems.Clear();

                bool isOverflow = (ci == IslandConstraintGraph.OverflowIndex);
                if (!isOverflow && col.JointConstraints.IsCreated)
                    col.JointConstraints.Clear();

                ref GraphColorJoints jc = ref col.Joints;
                if (jc.Count == 0) continue;

                int4 idxABuf = default;
                int4 idxBBuf = default;
                int cacheCount = 0;

                for (int ti = 0; ti < (int)JointType.Count; ti++)
                {
                    JointType jt = (JointType)ti;
                    jc.GetTypeRange(jt, out int start, out int cnt);
                    if (cnt <= 0) continue;

                    int* poolIdx = (int*)jc.PoolIndices.GetUnsafeReadOnlyPtr() + start;
                    SideStoreBlock* pool = JointStore.GetPoolPointer(ref *ctx.JointStore, jt);

                    for (int i = 0; i < cnt; i++)
                    {
                        int pl = poolIdx[i];
                        int fl = ((int*)pool->GetArrayRaw(JointPoolCommonFields.Flags))[pl];
                        if ((fl & (int)JointUserFlags.Enabled) == 0)
                            continue;

                        int ea = ((int*)pool->GetArrayRaw(JointPoolCommonFields.BodyEntityIdxA))[pl];
                        int eb = ((int*)pool->GetArrayRaw(JointPoolCommonFields.BodyEntityIdxB))[pl];
                        int simA = ctx.EntityToSim[ea];
                        int simB = ctx.EntityToSim[eb];

                        if (jt == JointType.Mouse)
                            simA = BodyStateSoA.NullSimIndex;

                        int gid = ((int*)pool->GetArrayRaw(JointPoolCommonFields.IslandGraphSlot))[pl];
                        InvalidateJointWarmStartIfMassRevisionDirty(ref ctx, jt, pool, pl, gid, ea, eb);

                        switch (jt)
                        {
                            case JointType.Distance:
                                PrepareDistance(ref ctx, pool, pl, simA, simB, ea, eb, invH);
                                break;
                            case JointType.Revolute:
                                PrepareRevolute(ref ctx, pool, pl, simA, simB, ea, eb, invH);
                                break;
                            case JointType.Prismatic:
                                PreparePrismatic(ref ctx, pool, pl, simA, simB, ea, eb, invH);
                                break;
                            case JointType.Weld:
                                PrepareWeld(ref ctx, pool, pl, simA, simB, ea, eb, invH);
                                break;
                            case JointType.Wheel:
                                PrepareWheel(ref ctx, pool, pl, simA, simB, ea, eb, invH);
                                break;
                            case JointType.Motor:
                                PrepareMotor(ref ctx, pool, pl, simA, simB, ea, eb, invH);
                                break;
                            case JointType.Mouse:
                                PrepareMouse(ref ctx, pool, pl, simA, simB, ea, eb, invH);
                                break;
                        }

                        if (!warmStartEnabled)
                            ZeroAllJointImpulseColumns(jt, pool, pl);

                        JointStore.RecordJointMassRevisionSnapshot(ref *ctx.JointStore, gid, ea, eb,
                            ctx.BodyMassRevisions, ctx.BodyMassRevisionCapacity);

                        col.JointWorkItems.Add(new JointWorkItem
                        {
                            Type = jt,
                            PoolLocalIndex = pl,
                            SimA = simA,
                            SimB = simB,
                        });

                        if (!isOverflow && col.JointConstraints.IsCreated)
                        {
                            JointWarmStartCacheBuilder.Build(jt, pool, pl, simA, simB,
                                ctx.BodyStates, ctx.BodySims, out cacheBuf[cacheCount]);
                            switch (cacheCount)
                            {
                                case 0: idxABuf.x = simA; idxBBuf.x = simB; break;
                                case 1: idxABuf.y = simA; idxBBuf.y = simB; break;
                                case 2: idxABuf.z = simA; idxBBuf.z = simB; break;
                                case 3: idxABuf.w = simA; idxBBuf.w = simB; break;
                            }
                            cacheCount++;

                            if (cacheCount == 4)
                            {
                                JointWarmStartCacheBuilder.PackFPW4(cacheBuf, idxABuf, idxBBuf,
                                    ctx.BodySims, out JointConstraintFPW4 block);
                                col.JointConstraints.Add(block);
                                cacheCount = 0;
                            }
                        }
                    }
                }

                if (!isOverflow && col.JointConstraints.IsCreated && cacheCount > 0)
                {
                    for (int pad = cacheCount; pad < 4; pad++)
                    {
                        cacheBuf[pad] = default;
                        switch (pad)
                        {
                            case 0: idxABuf.x = BodyStateSoA.NullSimIndex; idxBBuf.x = BodyStateSoA.NullSimIndex; break;
                            case 1: idxABuf.y = BodyStateSoA.NullSimIndex; idxBBuf.y = BodyStateSoA.NullSimIndex; break;
                            case 2: idxABuf.z = BodyStateSoA.NullSimIndex; idxBBuf.z = BodyStateSoA.NullSimIndex; break;
                            case 3: idxABuf.w = BodyStateSoA.NullSimIndex; idxBBuf.w = BodyStateSoA.NullSimIndex; break;
                        }
                    }
                    JointWarmStartCacheBuilder.PackFPW4(cacheBuf, idxABuf, idxBBuf,
                        ctx.BodySims, out JointConstraintFPW4 lastBlock);
                    col.JointConstraints.Add(lastBlock);
                }
            }
        }

        /// <summary>
        /// 将角误差折叠到 (-π, π] 区间。
        /// <para>功能: Revolute/Weld/Motor 偏置稳定。</para>
        /// </summary>
        static FP UnwindAngle(FP a)
        {
            while (a > FP.Pi) a -= FP.PiTimes2;
            while (a < -FP.Pi) a += FP.PiTimes2;
            return a;
        }

        /// <summary>
        /// Distance Prepare: 世界锚点、轴向、有效质量; 弹簧 Softness 三列; 刚性时写 Baumgarte 偏置缓存。
        /// </summary>
        static void PrepareDistance(
            ref ContactSolverContext ctx,
            SideStoreBlock* pool,
            int pl,
            int simA,
            int simB,
            int entityA,
            int entityB,
            FP invH)
        {
            FVector2 wa = TransformWorldAnchor(ref ctx, simA, entityA,
                FP.FromRaw(((long*)pool->GetArrayRaw(DistanceJointColumns.LocalAnchorAX))[pl]),
                FP.FromRaw(((long*)pool->GetArrayRaw(DistanceJointColumns.LocalAnchorAY))[pl]));
            FVector2 wb = TransformWorldAnchor(ref ctx, simB, entityB,
                FP.FromRaw(((long*)pool->GetArrayRaw(DistanceJointColumns.LocalAnchorBX))[pl]),
                FP.FromRaw(((long*)pool->GetArrayRaw(DistanceJointColumns.LocalAnchorBY))[pl]));

            FVector2 d = wb - wa;
            FVector2 u = FVector2.Normalize(d);
            if (u.LengthSquared() < FP.FromFloat(1e-12f))
                u = new FVector2(FP.One, FP.Zero);

            ((long*)pool->GetArrayRaw(DistanceJointColumns.WorldAnchorAX))[pl] = wa.X.RawValue;
            ((long*)pool->GetArrayRaw(DistanceJointColumns.WorldAnchorAY))[pl] = wa.Y.RawValue;
            ((long*)pool->GetArrayRaw(DistanceJointColumns.WorldAnchorBX))[pl] = wb.X.RawValue;
            ((long*)pool->GetArrayRaw(DistanceJointColumns.WorldAnchorBY))[pl] = wb.Y.RawValue;
            ((long*)pool->GetArrayRaw(DistanceJointColumns.Ux))[pl] = u.X.RawValue;
            ((long*)pool->GetArrayRaw(DistanceJointColumns.Uy))[pl] = u.Y.RawValue;

            FVector2 ra = wa - CenterOfMass(ref ctx, simA, entityA);
            FVector2 rb = wb - CenterOfMass(ref ctx, simB, entityB);

            FP invMassA = simA == BodyStateSoA.NullSimIndex ? FP.Zero : FP.FromRaw(ctx.BodySims.InvMass[simA]);
            FP invMassB = simB == BodyStateSoA.NullSimIndex ? FP.Zero : FP.FromRaw(ctx.BodySims.InvMass[simB]);
            FP invIA = simA == BodyStateSoA.NullSimIndex ? FP.Zero : FP.FromRaw(ctx.BodySims.InvInertia[simA]);
            FP invIB = simB == BodyStateSoA.NullSimIndex ? FP.Zero : FP.FromRaw(ctx.BodySims.InvInertia[simB]);

            FP rnA = FMath.Cross(ra, u);
            FP rnB = FMath.Cross(rb, u);
            FP k = invMassA + invMassB + invIA * rnA * rnA + invIB * rnB * rnB;
            FP invK = k > FP.FromFloat(1e-12f) ? FP.One / k : FP.Zero;

            ((long*)pool->GetArrayRaw(DistanceJointColumns.EffectiveMassInv))[pl] = invK.RawValue;

            int cfg = (int)((long*)pool->GetArrayRaw(DistanceJointColumns.ConfigFlags))[pl];
            bool enableSpring = (cfg & (int)DistanceJointConfig.EnableSpring) != 0;
            FP hz = FP.FromRaw(((long*)pool->GetArrayRaw(DistanceJointColumns.Hertz))[pl]);
            FP zeta = FP.FromRaw(((long*)pool->GetArrayRaw(DistanceJointColumns.DampingRatio))[pl]);
            Softness springSoft = enableSpring && hz.RawValue != 0
                ? Softness.MakeSoft(hz, zeta, ctx.H)
                : Softness.MakeHard();
            ((long*)pool->GetArrayRaw(DistanceJointColumns.SoftBiasRate))[pl] = springSoft.BiasRate.RawValue;
            ((long*)pool->GetArrayRaw(DistanceJointColumns.SoftMassScale))[pl] = springSoft.MassScale.RawValue;
            ((long*)pool->GetArrayRaw(DistanceJointColumns.SoftImpulseScale))[pl] = springSoft.ImpulseScale.RawValue;

            FP s = FMath.Dot(u, d);
            FP targetLen = FP.FromRaw(((long*)pool->GetArrayRaw(DistanceJointColumns.Length))[pl]);
            FP c = s - targetLen;
            ((long*)pool->GetArrayRaw(DistanceJointColumns.Bias))[pl] = (-Beta * invH * c).RawValue;
        }

        /// <summary>
        /// Revolute（铰链）关节 Prepare：缓存质心系锚臂、质心连线、相对角误差、角向轴向质量，以及角弹簧 Softness 三列。
        /// <para>
        /// 算法概要（TGS 子步前每岛调用一次）：<br/>
        /// ① 世界锚点 <c>wa/wb</c>：由局部锚经 <see cref="TransformWorldAnchor"/>（已含 LocalCenter 与当前位姿旋转）。<br/>
        /// ② 质心 <c>comA/comB</c>：<see cref="CenterOfMass"/>；质心锚臂 <c>anchorA=wa−comA</c>、<c>anchorB=wb−comB</c>（世界系、自质心指向锚点）。<br/>
        /// ③ <c>deltaCenter=comB−comA</c> 供 Solve 线性块用 TGS 位移修正分离量。<br/>
        /// ④ 相对角误差：<c>deltaAngle = UnwindAngle(RelativeAngle(rotB,rotA) − RefAngle)</c>，<c>RefAngle</c> 来自 SoA。<br/>
        /// ⑤ 角向轴向质量：<c>axialMass = 1/(invIA+invIB)</c>（无 Sim 或惯量逆为 0 时按 0），用于马达/极限/角弹簧共用的标量有效质量。<br/>
        /// ⑥ 角弹簧：<c>EnableSpring≠0</c> 且 <c>Hertz.Raw≠0</c> 时 <see cref="Softness.MakeSoft"/> 写入 SpringSoftBias/MassScale/ImpulseScale；否则三列写 0（刚性、不在此堆叠软约束）。<br/>
        /// ⑦ 将 anchorA/B、deltaCenter、deltaAngle、axialMass 写入 Prepare 列供 Solve 读取。
        /// </para>
        /// <para>
        /// SoA：读配置用 <c>FP.FromRaw(((long*)pool->GetArrayRaw(列))[pl])</c>；写缓存用 <c>.RawValue</c>。
        /// </para>
        /// </summary>
        static void PrepareRevolute(
            ref ContactSolverContext ctx,
            SideStoreBlock* pool,
            int pl,
            int simA,
            int simB,
            int entityA,
            int entityB,
            FP invH)
        {
            _ = invH;
            FVector2 wa = TransformWorldAnchor(ref ctx, simA, entityA,
                FP.FromRaw(((long*)pool->GetArrayRaw(RevoluteJointColumns.LocalAnchorAX))[pl]),
                FP.FromRaw(((long*)pool->GetArrayRaw(RevoluteJointColumns.LocalAnchorAY))[pl]));
            FVector2 wb = TransformWorldAnchor(ref ctx, simB, entityB,
                FP.FromRaw(((long*)pool->GetArrayRaw(RevoluteJointColumns.LocalAnchorBX))[pl]),
                FP.FromRaw(((long*)pool->GetArrayRaw(RevoluteJointColumns.LocalAnchorBY))[pl]));

            FVector2 comA = CenterOfMass(ref ctx, simA, entityA);
            FVector2 comB = CenterOfMass(ref ctx, simB, entityB);
            FVector2 anchorA = wa - comA;
            FVector2 anchorB = wb - comB;
            FVector2 deltaCenter = comB - comA;

            GetBodyWorldPose(ref ctx, simA, entityA, out _, out Rot rotA);
            GetBodyWorldPose(ref ctx, simB, entityB, out _, out Rot rotB);
            FP refAngle = FP.FromRaw(((long*)pool->GetArrayRaw(RevoluteJointColumns.RefAngle))[pl]);
            FP deltaAngle = UnwindAngle(FMath.RelativeAngle(rotB, rotA) - refAngle);

            FP invIA = simA == BodyStateSoA.NullSimIndex ? FP.Zero : FP.FromRaw(ctx.BodySims.InvInertia[simA]);
            FP invIB = simB == BodyStateSoA.NullSimIndex ? FP.Zero : FP.FromRaw(ctx.BodySims.InvInertia[simB]);
            FP kAng = invIA + invIB;
            FP axialMass = kAng > FP.FromFloat(1e-12f) ? FP.One / kAng : FP.Zero;

            long enSpringRaw = ((long*)pool->GetArrayRaw(RevoluteJointColumns.EnableSpring))[pl];
            bool enableSpring = enSpringRaw != 0;
            FP hertz = FP.FromRaw(((long*)pool->GetArrayRaw(RevoluteJointColumns.Hertz))[pl]);
            FP damping = FP.FromRaw(((long*)pool->GetArrayRaw(RevoluteJointColumns.DampingRatio))[pl]);
            if (enableSpring && hertz.RawValue != 0)
            {
                Softness soft = Softness.MakeSoft(hertz, damping, ctx.H);
                ((long*)pool->GetArrayRaw(RevoluteJointColumns.SpringSoftBias))[pl] = soft.BiasRate.RawValue;
                ((long*)pool->GetArrayRaw(RevoluteJointColumns.SpringSoftMassScale))[pl] = soft.MassScale.RawValue;
                ((long*)pool->GetArrayRaw(RevoluteJointColumns.SpringSoftImpulseScale))[pl] = soft.ImpulseScale.RawValue;
            }
            else
            {
                ((long*)pool->GetArrayRaw(RevoluteJointColumns.SpringSoftBias))[pl] = 0;
                ((long*)pool->GetArrayRaw(RevoluteJointColumns.SpringSoftMassScale))[pl] = 0;
                ((long*)pool->GetArrayRaw(RevoluteJointColumns.SpringSoftImpulseScale))[pl] = 0;
            }

            ((long*)pool->GetArrayRaw(RevoluteJointColumns.AnchorAX))[pl] = anchorA.X.RawValue;
            ((long*)pool->GetArrayRaw(RevoluteJointColumns.AnchorAY))[pl] = anchorA.Y.RawValue;
            ((long*)pool->GetArrayRaw(RevoluteJointColumns.AnchorBX))[pl] = anchorB.X.RawValue;
            ((long*)pool->GetArrayRaw(RevoluteJointColumns.AnchorBY))[pl] = anchorB.Y.RawValue;
            ((long*)pool->GetArrayRaw(RevoluteJointColumns.DeltaCenterX))[pl] = deltaCenter.X.RawValue;
            ((long*)pool->GetArrayRaw(RevoluteJointColumns.DeltaCenterY))[pl] = deltaCenter.Y.RawValue;
            ((long*)pool->GetArrayRaw(RevoluteJointColumns.DeltaAngle))[pl] = deltaAngle.RawValue;
            ((long*)pool->GetArrayRaw(RevoluteJointColumns.AxialMass))[pl] = axialMass.RawValue;
        }

        /// <summary>
        /// Prismatic Prepare: 世界横向单位向量 u (垂直滑动轴), 锚点线约束。
        /// </summary>
        static void PreparePrismatic(
            ref ContactSolverContext ctx,
            SideStoreBlock* pool,
            int pl,
            int simA,
            int simB,
            int entityA,
            int entityB,
            FP invH)
        {
            FP lax = FP.FromRaw(((long*)pool->GetArrayRaw(PrismaticJointColumns.LocalAxisX))[pl]);
            FP lay = FP.FromRaw(((long*)pool->GetArrayRaw(PrismaticJointColumns.LocalAxisY))[pl]);
            FVector2 wAxis = RotateLocalToWorld(ref ctx, simA, entityA, lax, lay);
            wAxis = FVector2.Normalize(wAxis);
            if (wAxis.LengthSquared() < FP.FromFloat(1e-16f))
                wAxis = new FVector2(FP.One, FP.Zero);
            FVector2 u = new FVector2(-wAxis.Y, wAxis.X);

            FVector2 wa = TransformWorldAnchor(ref ctx, simA, entityA,
                FP.FromRaw(((long*)pool->GetArrayRaw(PrismaticJointColumns.LocalAnchorAX))[pl]),
                FP.FromRaw(((long*)pool->GetArrayRaw(PrismaticJointColumns.LocalAnchorAY))[pl]));
            FVector2 wb = TransformWorldAnchor(ref ctx, simB, entityB,
                FP.FromRaw(((long*)pool->GetArrayRaw(PrismaticJointColumns.LocalAnchorBX))[pl]),
                FP.FromRaw(((long*)pool->GetArrayRaw(PrismaticJointColumns.LocalAnchorBY))[pl]));

            FVector2 d = wb - wa;
            FP c = FMath.Dot(d, u);

            FVector2 ra = wa - CenterOfMass(ref ctx, simA, entityA);
            FVector2 rb = wb - CenterOfMass(ref ctx, simB, entityB);

            FP invMassA = simA == BodyStateSoA.NullSimIndex ? FP.Zero : FP.FromRaw(ctx.BodySims.InvMass[simA]);
            FP invMassB = simB == BodyStateSoA.NullSimIndex ? FP.Zero : FP.FromRaw(ctx.BodySims.InvMass[simB]);
            FP invIA = simA == BodyStateSoA.NullSimIndex ? FP.Zero : FP.FromRaw(ctx.BodySims.InvInertia[simA]);
            FP invIB = simB == BodyStateSoA.NullSimIndex ? FP.Zero : FP.FromRaw(ctx.BodySims.InvInertia[simB]);
            FP rnA = FMath.Cross(ra, u);
            FP rnB = FMath.Cross(rb, u);
            FP k = invMassA + invMassB + invIA * rnA * rnA + invIB * rnB * rnB;
            FP invK = k > FP.FromFloat(1e-12f) ? FP.One / k : FP.Zero;

            ((long*)pool->GetArrayRaw(PrismaticJointColumns.Ux))[pl] = u.X.RawValue;
            ((long*)pool->GetArrayRaw(PrismaticJointColumns.Uy))[pl] = u.Y.RawValue;
            ((long*)pool->GetArrayRaw(PrismaticJointColumns.InvK))[pl] = invK.RawValue;
            ((long*)pool->GetArrayRaw(PrismaticJointColumns.Bias))[pl] = (-Beta * invH * c).RawValue;
        }

        /// <summary>
        /// Weld 关节 Prepare: 缓存质心系锚点偏移、质心距、角误差、角向轴向质量, 以及线性/角向 Softness 三列。
        /// <para>功能: 局部锚点经 <see cref="TransformWorldAnchor"/> 到世界系后减去质心得 anchorA/B; 写 deltaCenter=deltaCenter_world、
        /// deltaAngle=<see cref="UnwindAngle"/>(<see cref="FMath.RelativeAngle"/>−RefAngle)、axialMass=1/(invIA+invIB);
        /// 线/角赫兹 &gt;0 则 <see cref="Softness.MakeSoft"/> 否则使用 <see cref="ContactSolverContext.JointSoftness"/>。</para>
        /// </summary>
        static void PrepareWeld(
            ref ContactSolverContext ctx,
            SideStoreBlock* pool,
            int pl,
            int simA,
            int simB,
            int entityA,
            int entityB,
            FP invH)
        {
            _ = invH;
            FVector2 wa = TransformWorldAnchor(ref ctx, simA, entityA,
                FP.FromRaw(((long*)pool->GetArrayRaw(WeldJointColumns.LocalAnchorAX))[pl]),
                FP.FromRaw(((long*)pool->GetArrayRaw(WeldJointColumns.LocalAnchorAY))[pl]));
            FVector2 wb = TransformWorldAnchor(ref ctx, simB, entityB,
                FP.FromRaw(((long*)pool->GetArrayRaw(WeldJointColumns.LocalAnchorBX))[pl]),
                FP.FromRaw(((long*)pool->GetArrayRaw(WeldJointColumns.LocalAnchorBY))[pl]));

            FVector2 comA = CenterOfMass(ref ctx, simA, entityA);
            FVector2 comB = CenterOfMass(ref ctx, simB, entityB);
            FVector2 anchorA = wa - comA;
            FVector2 anchorB = wb - comB;
            FVector2 deltaCenter = comB - comA;

            GetBodyWorldPose(ref ctx, simA, entityA, out _, out Rot rA);
            GetBodyWorldPose(ref ctx, simB, entityB, out _, out Rot rB);
            FP refAngle = FP.FromRaw(((long*)pool->GetArrayRaw(WeldJointColumns.RefAngle))[pl]);
            FP deltaAngle = UnwindAngle(FMath.RelativeAngle(rB, rA) - refAngle);

            FP invIA = simA == BodyStateSoA.NullSimIndex ? FP.Zero : FP.FromRaw(ctx.BodySims.InvInertia[simA]);
            FP invIB = simB == BodyStateSoA.NullSimIndex ? FP.Zero : FP.FromRaw(ctx.BodySims.InvInertia[simB]);
            FP sumInvI = invIA + invIB;
            FP axialMass = sumInvI > FP.FromFloat(1e-12f) ? FP.One / sumInvI : FP.Zero;

            FP linearHertz = FP.FromRaw(((long*)pool->GetArrayRaw(WeldJointColumns.LinearHertz))[pl]);
            FP linearZeta = FP.FromRaw(((long*)pool->GetArrayRaw(WeldJointColumns.LinearDampingRatio))[pl]);
            Softness linSoft = linearHertz.RawValue != 0
                ? Softness.MakeSoft(linearHertz, linearZeta, ctx.H)
                : ctx.JointSoftness;

            FP angularHertz = FP.FromRaw(((long*)pool->GetArrayRaw(WeldJointColumns.AngularHertz))[pl]);
            FP angularZeta = FP.FromRaw(((long*)pool->GetArrayRaw(WeldJointColumns.AngularDampingRatio))[pl]);
            Softness angSoft = angularHertz.RawValue != 0
                ? Softness.MakeSoft(angularHertz, angularZeta, ctx.H)
                : ctx.JointSoftness;

            ((long*)pool->GetArrayRaw(WeldJointColumns.AnchorAX))[pl] = anchorA.X.RawValue;
            ((long*)pool->GetArrayRaw(WeldJointColumns.AnchorAY))[pl] = anchorA.Y.RawValue;
            ((long*)pool->GetArrayRaw(WeldJointColumns.AnchorBX))[pl] = anchorB.X.RawValue;
            ((long*)pool->GetArrayRaw(WeldJointColumns.AnchorBY))[pl] = anchorB.Y.RawValue;
            ((long*)pool->GetArrayRaw(WeldJointColumns.DeltaCenterX))[pl] = deltaCenter.X.RawValue;
            ((long*)pool->GetArrayRaw(WeldJointColumns.DeltaCenterY))[pl] = deltaCenter.Y.RawValue;
            ((long*)pool->GetArrayRaw(WeldJointColumns.DeltaAngle))[pl] = deltaAngle.RawValue;
            ((long*)pool->GetArrayRaw(WeldJointColumns.AxialMass))[pl] = axialMass.RawValue;
            ((long*)pool->GetArrayRaw(WeldJointColumns.LinSoftBias))[pl] = linSoft.BiasRate.RawValue;
            ((long*)pool->GetArrayRaw(WeldJointColumns.LinSoftMassScale))[pl] = linSoft.MassScale.RawValue;
            ((long*)pool->GetArrayRaw(WeldJointColumns.LinSoftImpulseScale))[pl] = linSoft.ImpulseScale.RawValue;
            ((long*)pool->GetArrayRaw(WeldJointColumns.AngSoftBias))[pl] = angSoft.BiasRate.RawValue;
            ((long*)pool->GetArrayRaw(WeldJointColumns.AngSoftMassScale))[pl] = angSoft.MassScale.RawValue;
            ((long*)pool->GetArrayRaw(WeldJointColumns.AngSoftImpulseScale))[pl] = angSoft.ImpulseScale.RawValue;
        }

        /// <summary>
        /// Wheel 关节 Prepare：为 TGS 子步预计算几何缓存、轴向/角向标量有效质量与（可选）轴向弹簧 Softness。
        /// </summary>
        /// <remarks>
        /// <para><b>设计要点（相对 V1）</b>：Wheel <b>不锁定两体相对转角</b>，已移除角位姿等式列（如 RefAngle、InvKA、BiasA）。
        /// 悬架仍约束「沿 BodyA 悬架轴的相对平移」+「垂直于该轴的一维平移」；绕轴转动仅由可选角马达（<see cref="WheelJointColumns.MotorImpulse"/>）驱动相对角速度，不固定相对角。</para>
        /// <para><b>输入/输出 SoA</b>（读配置、写 Prepare 缓存，均用行 <c>pl</c>）：<br/>
        /// — 读：<see cref="WheelJointColumns.LocalSuspensionAxisX"/>/<see cref="WheelJointColumns.LocalSuspensionAxisY"/>、
        /// <see cref="WheelJointColumns.LocalAnchorAX"/>…<see cref="WheelJointColumns.LocalAnchorBY"/>、
        /// <see cref="WheelJointColumns.EnableSpring"/>、<see cref="WheelJointColumns.Hertz"/>、<see cref="WheelJointColumns.DampingRatio"/>。<br/>
        /// — 写：<see cref="WheelJointColumns.AnchorAX"/>…<see cref="WheelJointColumns.AnchorBY"/>（质心系锚臂）、
        /// <see cref="WheelJointColumns.AxisAX"/>/<see cref="WheelJointColumns.AxisAY"/>（世界系单位悬架轴）、
        /// <see cref="WheelJointColumns.DeltaCenterX"/>/<see cref="WheelJointColumns.DeltaCenterY"/>（<c>comB−comA</c>）、
        /// <see cref="WheelJointColumns.AxialMass"/>（<c>1/kAxial</c>，即轴向约束 <c>J M⁻¹ Jᵀ</c> 的逆，供弹簧与极限乘子缩放）、<see cref="WheelJointColumns.MotorMass"/>（<c>1/(invIA+invIB)</c>，角马达用）、
        /// 以及弹簧三列 <see cref="WheelJointColumns.SpringSoftBias"/> / <see cref="WheelJointColumns.SpringSoftMassScale"/> / <see cref="WheelJointColumns.SpringSoftImpulseScale"/>（关闭弹簧时清零）。<br/>
        /// 读列模式：<c>FP.FromRaw(((long*)pool-&gt;GetArrayRaw(列))[pl])</c>；写回：<c>.RawValue</c>。</para>
        /// <para><b>算法步骤</b>：<br/>
        /// 1) 世界锚点 <c>wa, wb</c> = <see cref="TransformWorldAnchor"/>；质心 <c>comA, comB</c> = <see cref="CenterOfMass"/>。<br/>
        /// 2) 质心系锚臂 <c>anchorA = wa − comA</c>、<c>anchorB = wb − comB</c>；<c>deltaCenter = comB − comA</c>（与 Prismatic 等关节一致，供 Solve/WarmStart 中 <c>d</c> 与 TGS 位移项拼装）。<br/>
        /// 3) 取 BodyA 当前世界旋转 <c>rotA</c> = <see cref="GetBodyWorldPose"/>，将局部悬架方向 <c>(LocalSuspensionAxisX, LocalSuspensionAxisY)</c> 旋转到世界：
        /// <c>axisA = Normalize(Rotate(rotA, localAxis))</c>；长度过小时退化为 <c>(0,1)</c>。<br/>
        /// 4) 令 <c>d = deltaCenter</c>（Prepare 阶段尚无子步位移），轴向 Jacobian 角杠杆
        /// <c>a1 = Cross(d + anchorA, axisA)</c>、<c>a2 = Cross(anchorB, axisA)</c>。
        /// 标量轴向「有效质量」：<c>kAxial = invMassA + invMassB + invIA·a1² + invIB·a2²</c>，
        /// <c>axialMass = (kAxial &gt; ε) ? 1/kAxial : 0</c>，供轴向弹簧与上下限不等式共用（与单轴 prismatic 质量形式一致）。<br/>
        /// 5) 角马达通道与平移解耦：<c>kMotor = invIA + invIB</c>，<c>motorMass = (kMotor &gt; ε) ? 1/kMotor : 0</c>，仅用于 <c>ωB−ωA</c> 约束。<br/>
        /// 6) 若 <c>EnableSpring</c> 且 <c>Hertz.RawValue != 0</c>，则 <c>Softness.MakeSoft(hertz, damping, ctx.H)</c> 写入弹簧三列；否则三列置 0。</para>
        /// </remarks>
        /// <param name="invH">本帧逆步长；Wheel Prepare 不使用，仅为与其它 Prepare 统一签名保留。</param>
        static void PrepareWheel(
            ref ContactSolverContext ctx,
            SideStoreBlock* pool,
            int pl,
            int simA,
            int simB,
            int entityA,
            int entityB,
            FP invH)
        {
            _ = invH;

            FVector2 wa = TransformWorldAnchor(ref ctx, simA, entityA,
                FP.FromRaw(((long*)pool->GetArrayRaw(WheelJointColumns.LocalAnchorAX))[pl]),
                FP.FromRaw(((long*)pool->GetArrayRaw(WheelJointColumns.LocalAnchorAY))[pl]));
            FVector2 wb = TransformWorldAnchor(ref ctx, simB, entityB,
                FP.FromRaw(((long*)pool->GetArrayRaw(WheelJointColumns.LocalAnchorBX))[pl]),
                FP.FromRaw(((long*)pool->GetArrayRaw(WheelJointColumns.LocalAnchorBY))[pl]));

            FVector2 comA = CenterOfMass(ref ctx, simA, entityA);
            FVector2 comB = CenterOfMass(ref ctx, simB, entityB);
            FVector2 anchorA = wa - comA;
            FVector2 anchorB = wb - comB;
            FVector2 deltaCenter = comB - comA;

            GetBodyWorldPose(ref ctx, simA, entityA, out _, out Rot rotA);
            FP localAxisX = FP.FromRaw(((long*)pool->GetArrayRaw(WheelJointColumns.LocalSuspensionAxisX))[pl]);
            FP localAxisY = FP.FromRaw(((long*)pool->GetArrayRaw(WheelJointColumns.LocalSuspensionAxisY))[pl]);
            FVector2 axisA = FMath.RotateVector(rotA, new FVector2(localAxisX, localAxisY));
            axisA = FVector2.Normalize(axisA);
            if (axisA.LengthSquared() < FP.FromFloat(1e-16f))
                axisA = new FVector2(FP.Zero, FP.One);

            FVector2 d = deltaCenter;
            FP a1Prep = FMath.Cross(d + anchorA, axisA);
            FP a2Prep = FMath.Cross(anchorB, axisA);

            FP invMassA = simA == BodyStateSoA.NullSimIndex ? FP.Zero : FP.FromRaw(ctx.BodySims.InvMass[simA]);
            FP invMassB = simB == BodyStateSoA.NullSimIndex ? FP.Zero : FP.FromRaw(ctx.BodySims.InvMass[simB]);
            FP invIA = simA == BodyStateSoA.NullSimIndex ? FP.Zero : FP.FromRaw(ctx.BodySims.InvInertia[simA]);
            FP invIB = simB == BodyStateSoA.NullSimIndex ? FP.Zero : FP.FromRaw(ctx.BodySims.InvInertia[simB]);

            FP eps = FP.FromFloat(1e-12f);
            FP kAxial = invMassA + invMassB + invIA * a1Prep * a1Prep + invIB * a2Prep * a2Prep;
            FP axialMass = kAxial > eps ? FP.One / kAxial : FP.Zero;

            FP kMotor = invIA + invIB;
            FP motorMass = kMotor > eps ? FP.One / kMotor : FP.Zero;

            bool enableSpring = ((long*)pool->GetArrayRaw(WheelJointColumns.EnableSpring))[pl] != 0;
            FP hertz = FP.FromRaw(((long*)pool->GetArrayRaw(WheelJointColumns.Hertz))[pl]);
            FP damping = FP.FromRaw(((long*)pool->GetArrayRaw(WheelJointColumns.DampingRatio))[pl]);
            if (enableSpring && hertz.RawValue != 0)
            {
                Softness soft = Softness.MakeSoft(hertz, damping, ctx.H);
                ((long*)pool->GetArrayRaw(WheelJointColumns.SpringSoftBias))[pl] = soft.BiasRate.RawValue;
                ((long*)pool->GetArrayRaw(WheelJointColumns.SpringSoftMassScale))[pl] = soft.MassScale.RawValue;
                ((long*)pool->GetArrayRaw(WheelJointColumns.SpringSoftImpulseScale))[pl] = soft.ImpulseScale.RawValue;
            }
            else
            {
                ((long*)pool->GetArrayRaw(WheelJointColumns.SpringSoftBias))[pl] = 0;
                ((long*)pool->GetArrayRaw(WheelJointColumns.SpringSoftMassScale))[pl] = 0;
                ((long*)pool->GetArrayRaw(WheelJointColumns.SpringSoftImpulseScale))[pl] = 0;
            }

            ((long*)pool->GetArrayRaw(WheelJointColumns.AnchorAX))[pl] = anchorA.X.RawValue;
            ((long*)pool->GetArrayRaw(WheelJointColumns.AnchorAY))[pl] = anchorA.Y.RawValue;
            ((long*)pool->GetArrayRaw(WheelJointColumns.AnchorBX))[pl] = anchorB.X.RawValue;
            ((long*)pool->GetArrayRaw(WheelJointColumns.AnchorBY))[pl] = anchorB.Y.RawValue;
            ((long*)pool->GetArrayRaw(WheelJointColumns.AxisAX))[pl] = axisA.X.RawValue;
            ((long*)pool->GetArrayRaw(WheelJointColumns.AxisAY))[pl] = axisA.Y.RawValue;
            ((long*)pool->GetArrayRaw(WheelJointColumns.DeltaCenterX))[pl] = deltaCenter.X.RawValue;
            ((long*)pool->GetArrayRaw(WheelJointColumns.DeltaCenterY))[pl] = deltaCenter.Y.RawValue;
            ((long*)pool->GetArrayRaw(WheelJointColumns.AxialMass))[pl] = axialMass.RawValue;
            ((long*)pool->GetArrayRaw(WheelJointColumns.MotorMass))[pl] = motorMass.RawValue;
        }

        /// <summary>
        /// Motor 关节 Prepare：在 TGS 子步开头缓存相对位姿误差与有效质量（线 2×2 + 角标量）。
        /// </summary>
        /// <remarks>
        /// <para>
        /// <b>模型</b>：马达关节将 BodyB 相对 BodyA 的质心（此处用 <see cref="GetBodyWorldPose"/> 的世界原点近似，
        /// 与 Box2D motor 零臂约定一致）驱动到「A 局部线偏移旋转到世界 + 给定相对角偏移」所描述的目标；
        /// 线部分无 r×J 耦合，故有效刚度矩阵 K 为标量 times I，本实现写完整 2×2 逆（对角相等，非对角为 0）。
        /// </para>
        /// <para>
        /// <b>SoA</b>：读配置列 <see cref="MotorJointColumns.LinearOffsetX"/>/<see cref="MotorJointColumns.LinearOffsetY"/>、
        /// <see cref="MotorJointColumns.AngularOffset"/>；写预备列
        /// <see cref="MotorJointColumns.AnchorAX"/>…<see cref="MotorJointColumns.AnchorBY"/>（Motor 语义下锚臂为 0）、
        /// <see cref="MotorJointColumns.DeltaCenterX"/>/<see cref="MotorJointColumns.DeltaCenterY"/>、
        /// <see cref="MotorJointColumns.DeltaAngle"/>、<see cref="MotorJointColumns.AngularMass"/>、
        /// <see cref="MotorJointColumns.LinearMassXX"/>/<see cref="MotorJointColumns.LinearMassXY"/>/<see cref="MotorJointColumns.LinearMassYY"/>。
        /// </para>
        /// <para>访问模式：<c>FP.FromRaw(((long*)pool-&gt;GetArrayRaw(列))[pl])</c> 读；<c>((long*)...)[pl]=v.RawValue</c> 写。</para>
        /// </remarks>
        /// <param name="invH">与其它 Prepare* 统一签名；本函数不使用。</param>
        static void PrepareMotor(
            ref ContactSolverContext ctx,
            SideStoreBlock* pool,
            int pl,
            int simA,
            int simB,
            int entityA,
            int entityB,
            FP invH)
        {
            _ = invH;

            GetBodyWorldPose(ref ctx, simA, entityA, out FVector2 posA, out Rot rotA);
            GetBodyWorldPose(ref ctx, simB, entityB, out FVector2 posB, out Rot rotB);

            FVector2 comA = posA;
            FVector2 comB = posB;

            FP linOx = FP.FromRaw(((long*)pool->GetArrayRaw(MotorJointColumns.LinearOffsetX))[pl]);
            FP linOy = FP.FromRaw(((long*)pool->GetArrayRaw(MotorJointColumns.LinearOffsetY))[pl]);
            FP angularOff = FP.FromRaw(((long*)pool->GetArrayRaw(MotorJointColumns.AngularOffset))[pl]);

            FVector2 worldOff = FMath.RotateVector(rotA, new FVector2(linOx, linOy));
            FVector2 deltaCenter = (comB - comA) - worldOff;
            FP deltaAngle = UnwindAngle(FMath.RelativeAngle(rotB, rotA) - angularOff);

            FP invMassA = simA == BodyStateSoA.NullSimIndex ? FP.Zero : FP.FromRaw(ctx.BodySims.InvMass[simA]);
            FP invMassB = simB == BodyStateSoA.NullSimIndex ? FP.Zero : FP.FromRaw(ctx.BodySims.InvMass[simB]);
            FP invIA = simA == BodyStateSoA.NullSimIndex ? FP.Zero : FP.FromRaw(ctx.BodySims.InvInertia[simA]);
            FP invIB = simB == BodyStateSoA.NullSimIndex ? FP.Zero : FP.FromRaw(ctx.BodySims.InvInertia[simB]);

            FP eps = FP.FromFloat(1e-12f);
            FP k11 = invMassA + invMassB;
            FP k12 = FP.Zero;
            FP k22 = invMassA + invMassB;
            FP det = k11 * k22 - k12 * k12;
            FP lXX = FP.Zero, lXY = FP.Zero, lYY = FP.Zero;
            if (det > eps)
            {
                FP invDet = FP.One / det;
                lXX = invDet * k22;
                lXY = -invDet * k12;
                lYY = invDet * k11;
            }

            FP kAng = invIA + invIB;
            FP angMass = kAng > eps ? FP.One / kAng : FP.Zero;

            ((long*)pool->GetArrayRaw(MotorJointColumns.AnchorAX))[pl] = 0;
            ((long*)pool->GetArrayRaw(MotorJointColumns.AnchorAY))[pl] = 0;
            ((long*)pool->GetArrayRaw(MotorJointColumns.AnchorBX))[pl] = 0;
            ((long*)pool->GetArrayRaw(MotorJointColumns.AnchorBY))[pl] = 0;
            ((long*)pool->GetArrayRaw(MotorJointColumns.DeltaCenterX))[pl] = deltaCenter.X.RawValue;
            ((long*)pool->GetArrayRaw(MotorJointColumns.DeltaCenterY))[pl] = deltaCenter.Y.RawValue;
            ((long*)pool->GetArrayRaw(MotorJointColumns.DeltaAngle))[pl] = deltaAngle.RawValue;
            ((long*)pool->GetArrayRaw(MotorJointColumns.AngularMass))[pl] = angMass.RawValue;
            ((long*)pool->GetArrayRaw(MotorJointColumns.LinearMassXX))[pl] = lXX.RawValue;
            ((long*)pool->GetArrayRaw(MotorJointColumns.LinearMassXY))[pl] = lXY.RawValue;
            ((long*)pool->GetArrayRaw(MotorJointColumns.LinearMassYY))[pl] = lYY.RawValue;
        }

        /// <summary>
        /// Mouse 关节 Prepare：单 Body（B）弹簧-阻尼拽引 + 固定低频角阻尼 Softness；忽略 A 端哨兵。
        /// </summary>
        /// <remarks>
        /// <para>
        /// <b>单体现</b>：<paramref name="simA"/>/<paramref name="entityA"/> 为哨兵（SimA 在岛 Prepare 中被置为 Null），不得用于几何；
        /// 仅根据 B 的局部锚与世界目标点构造质心锚臂与 2×2 线有效质量逆。
        /// </para>
        /// <para>
        /// <b>线质量</b>：K = [[m⁻¹+rBy²·I⁻¹, −rBx·rBy·I⁻¹], 对称, m⁻¹+rBx²·I⁻¹]]（r 为 Prepare 时刻世界系 B 锚臂 wa−comB），
        /// 与 Box2D 点约束有效质量一致；行列式过小则三元素置 0。
        /// </para>
        /// <para>
        /// <b>软参数</b>：线性由 Hertz/DampingRatio + <see cref="Softness.MakeSoft"/> 写入
        /// <see cref="MouseJointColumns.LinSoftBias"/> 三列；角向采用固定 0.5 Hz / 0.1 阻尼比以抑制拖拽时过量自旋。
        /// </para>
        /// <para><b>SoA</b>：读 <see cref="MouseJointColumns.TargetWorldX"/>/<see cref="MouseJointColumns.TargetWorldY"/>、
        /// <see cref="MouseJointColumns.LocalAnchorBX"/>/<see cref="MouseJointColumns.LocalAnchorBY"/>、
        /// <see cref="MouseJointColumns.Hertz"/>/<see cref="MouseJointColumns.DampingRatio"/>；
        /// 写 <see cref="MouseJointColumns.AnchorBX"/>/<see cref="MouseJointColumns.AnchorBY"/>、
        /// <see cref="MouseJointColumns.DeltaCenterX"/>/<see cref="MouseJointColumns.DeltaCenterY"/>、线质量逆与 Softness 六列。</para>
        /// </remarks>
        /// <param name="invH">与其它 Prepare* 统一签名；本函数不使用（Softness 使用 <see cref="ContactSolverContext.H"/>）。</param>
        static void PrepareMouse(
            ref ContactSolverContext ctx,
            SideStoreBlock* pool,
            int pl,
            int simA,
            int simB,
            int entityA,
            int entityB,
            FP invH)
        {
            _ = simA;
            _ = entityA;
            _ = invH;

            FP lax = FP.FromRaw(((long*)pool->GetArrayRaw(MouseJointColumns.LocalAnchorBX))[pl]);
            FP lay = FP.FromRaw(((long*)pool->GetArrayRaw(MouseJointColumns.LocalAnchorBY))[pl]);
            FVector2 wb = TransformWorldAnchor(ref ctx, simB, entityB, lax, lay);
            FVector2 comB = CenterOfMass(ref ctx, simB, entityB);
            FVector2 anchorB = wb - comB;

            FP tx = FP.FromRaw(((long*)pool->GetArrayRaw(MouseJointColumns.TargetWorldX))[pl]);
            FP ty = FP.FromRaw(((long*)pool->GetArrayRaw(MouseJointColumns.TargetWorldY))[pl]);
            FVector2 deltaCenter = comB - new FVector2(tx, ty);

            FP invMassB = simB == BodyStateSoA.NullSimIndex ? FP.Zero : FP.FromRaw(ctx.BodySims.InvMass[simB]);
            FP invIB = simB == BodyStateSoA.NullSimIndex ? FP.Zero : FP.FromRaw(ctx.BodySims.InvInertia[simB]);

            FP rBx = anchorB.X;
            FP rBy = anchorB.Y;
            FP eps = FP.FromFloat(1e-12f);
            FP k11 = invMassB + invIB * rBy * rBy;
            FP k12 = -invIB * rBx * rBy;
            FP k22 = invMassB + invIB * rBx * rBx;
            FP det = k11 * k22 - k12 * k12;
            FP lXX = FP.Zero, lXY = FP.Zero, lYY = FP.Zero;
            if (det > eps)
            {
                FP invDet = FP.One / det;
                lXX = invDet * k22;
                lXY = -invDet * k12;
                lYY = invDet * k11;
            }

            FP hertz = FP.FromRaw(((long*)pool->GetArrayRaw(MouseJointColumns.Hertz))[pl]);
            FP damping = FP.FromRaw(((long*)pool->GetArrayRaw(MouseJointColumns.DampingRatio))[pl]);
            Softness linSoft = Softness.MakeSoft(hertz, damping, ctx.H);
            Softness angSoft = Softness.MakeSoft(FP.FromFloat(0.5f), FP.FromFloat(0.1f), ctx.H);

            ((long*)pool->GetArrayRaw(MouseJointColumns.AnchorBX))[pl] = anchorB.X.RawValue;
            ((long*)pool->GetArrayRaw(MouseJointColumns.AnchorBY))[pl] = anchorB.Y.RawValue;
            ((long*)pool->GetArrayRaw(MouseJointColumns.DeltaCenterX))[pl] = deltaCenter.X.RawValue;
            ((long*)pool->GetArrayRaw(MouseJointColumns.DeltaCenterY))[pl] = deltaCenter.Y.RawValue;
            ((long*)pool->GetArrayRaw(MouseJointColumns.LinearMassXX))[pl] = lXX.RawValue;
            ((long*)pool->GetArrayRaw(MouseJointColumns.LinearMassXY))[pl] = lXY.RawValue;
            ((long*)pool->GetArrayRaw(MouseJointColumns.LinearMassYY))[pl] = lYY.RawValue;
            ((long*)pool->GetArrayRaw(MouseJointColumns.LinSoftBias))[pl] = linSoft.BiasRate.RawValue;
            ((long*)pool->GetArrayRaw(MouseJointColumns.LinSoftMassScale))[pl] = linSoft.MassScale.RawValue;
            ((long*)pool->GetArrayRaw(MouseJointColumns.LinSoftImpulseScale))[pl] = linSoft.ImpulseScale.RawValue;
            ((long*)pool->GetArrayRaw(MouseJointColumns.AngSoftBias))[pl] = angSoft.BiasRate.RawValue;
            ((long*)pool->GetArrayRaw(MouseJointColumns.AngSoftMassScale))[pl] = angSoft.MassScale.RawValue;
            ((long*)pool->GetArrayRaw(MouseJointColumns.AngSoftImpulseScale))[pl] = angSoft.ImpulseScale.RawValue;
        }

        /// <summary>
        /// 求解对称正定 2×2 线性方程组 K·x = b，返回解向量 x。
        /// <para>当行列式接近零 (奇异矩阵) 时返回零向量，防止 NaN 传播。</para>
        /// <para>功能: Revolute/Prismatic/Weld/Motor/Mouse 的 2D 耦合约束求解。</para>
        /// </summary>
        /// <param name="k11">矩阵 K 的 (1,1) 元素</param>
        /// <param name="k12">矩阵 K 的 (1,2) = (2,1) 元素 (对称)</param>
        /// <param name="k22">矩阵 K 的 (2,2) 元素</param>
        /// <param name="b">右端向量 (2D)</param>
        /// <returns>解向量; 奇异时返回 FVector2.Zero</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        static FVector2 Solve22(FP k11, FP k12, FP k22, FVector2 b)
        {
            FP det = k11 * k22 - k12 * k12;
            if (FP.Abs(det) < FP.FromRaw(4L))
                return FVector2.Zero;
            FP invDet = FP.One / det;
            return new FVector2(
                invDet * (k22 * b.X - k12 * b.Y),
                invDet * (k11 * b.Y - k12 * b.X));
        }

        /// <summary>
        /// 从 ECS Body Chunk 读取 <see cref="PhysTransform"/> (世界原点 + 旋转)。
        /// <para>功能: 当 <see cref="BodyStateSoA.NullSimIndex"/> 时 Gather SoA 无有效位姿,
        /// 用与创建关节/渲染一致的权威变换, 避免误读 SoA 索引 0 哨兵全零。</para>
        /// </summary>
        /// <param name="entityStore">实体表指针 (可为 null, 则返回 false)</param>
        /// <param name="archetypes">Archetype 表基址</param>
        /// <param name="entityIndex">Body 实体索引 (EntityIndex)</param>
        /// <param name="pos">输出世界位置 (body 原点)</param>
        /// <param name="rot">输出旋转 (cos/sin)</param>
        /// <returns>成功找到含 PhysTransform 的存活实体则为 true</returns>
        static bool TryReadPhysTransformFromEcs(
            EntityStore* entityStore,
            Archetype* archetypes,
            int transformBitIndex,
            int entityIndex,
            out FVector2 pos,
            out Rot rot)
        {
            pos = default;
            rot = default;
            if (entityStore == null || archetypes == null || entityIndex <= 0)
                return false;
            EntityInfo* info = entityStore->GetInfoUnchecked(entityIndex);
            if (info->ArchetypeIndex < 0)
                return false;
            Archetype* arch = &archetypes[info->ArchetypeIndex];
            if (!arch->Signature.Has(transformBitIndex))
                return false;
            byte* chunkBuf = arch->GetChunk(info->ChunkIndex).Buffer;
            int row = info->RowInChunk;
            int xfLocal = arch->GetComponentLocalIndex(transformBitIndex);
            int xfField = arch->FieldStartIndices[xfLocal];
            long* px = (long*)(chunkBuf + arch->FieldOffsets[xfField + 0]);
            long* py = (long*)(chunkBuf + arch->FieldOffsets[xfField + 1]);
            long* rc = (long*)(chunkBuf + arch->FieldOffsets[xfField + 2]);
            long* rs = (long*)(chunkBuf + arch->FieldOffsets[xfField + 3]);
            pos = new FVector2(FP.FromRaw(px[row]), FP.FromRaw(py[row]));
            rot = new Rot(FP.FromRaw(rc[row]), FP.FromRaw(rs[row]));
            return true;
        }

        /// <summary>
        /// 取得 body 世界原点与旋转: 已 Gather 的体读 BodySimSoA; 否则读 ECS PhysTransform。
        /// </summary>
        /// <param name="ctx">求解上下文 (含 BodySims / EntityStore / Archetypes)</param>
        /// <param name="simIdx">Sim 下标, 0 表示未进入本帧 SoA</param>
        /// <param name="entityIdx">EntityIndex, 用于 BodyCold 与 ECS 回退</param>
        /// <param name="pos">输出世界原点</param>
        /// <param name="rot">输出旋转</param>
        static void GetBodyWorldPose(ref ContactSolverContext ctx, int simIdx, int entityIdx, out FVector2 pos, out Rot rot)
        {
            if (simIdx != BodyStateSoA.NullSimIndex)
            {
                ref readonly BodySimSoA sim = ref ctx.BodySims;
                pos = new FVector2(FP.FromRaw(sim.PosX[simIdx]), FP.FromRaw(sim.PosY[simIdx]));
                rot = new Rot(FP.FromRaw(sim.RotC[simIdx]), FP.FromRaw(sim.RotS[simIdx]));
                return;
            }
            if (TryReadPhysTransformFromEcs(ctx.EntityStore, ctx.Archetypes, ctx.TransformBitIndex, entityIdx, out pos, out rot))
                return;
            pos = FVector2.Zero;
            rot = new Rot(FP.One, FP.Zero);
        }

        /// <summary>
        /// 将 body 局部向量 (原点处, 不减 LocalCenter) 旋转到世界方向。
        /// </summary>
        /// <param name="ctx">求解上下文</param>
        /// <param name="simIdx">Sim 下标</param>
        /// <param name="entityIdx">EntityIndex</param>
        /// <param name="lx">局部 X</param>
        /// <param name="ly">局部 Y</param>
        /// <returns>世界空间向量</returns>
        static FVector2 RotateLocalToWorld(ref ContactSolverContext ctx, int simIdx, int entityIdx, FP lx, FP ly)
        {
            GetBodyWorldPose(ref ctx, simIdx, entityIdx, out _, out Rot rot);
            return FMath.RotateVector(rot, new FVector2(lx, ly));
        }

        /// <summary>
        /// 局部锚点 (body 空间, 相对 body 原点) → 世界坐标 (含 LocalCenter 修正)。
        /// </summary>
        /// <param name="ctx">求解上下文</param>
        /// <param name="simIdx">Sim 下标</param>
        /// <param name="entityIdx">EntityIndex</param>
        /// <param name="localAx">锚点局部 X</param>
        /// <param name="localAy">锚点局部 Y</param>
        /// <returns>世界锚点</returns>
        static FVector2 TransformWorldAnchor(
            ref ContactSolverContext ctx,
            int simIdx,
            int entityIdx,
            FP localAx,
            FP localAy)
        {
            SideStoreBlock* bodyCold = ctx.BodyCold;
            FP lcX = FP.FromRaw(((long*)bodyCold->GetArrayRaw(BodyColdFields.LocalCenterX))[entityIdx]);
            FP lcY = FP.FromRaw(((long*)bodyCold->GetArrayRaw(BodyColdFields.LocalCenterY))[entityIdx]);
            FVector2 local = new FVector2(localAx - lcX, localAy - lcY);
            GetBodyWorldPose(ref ctx, simIdx, entityIdx, out FVector2 pos, out Rot rot);
            return pos + FMath.RotateVector(rot, local);
        }

        /// <summary>
        /// 世界空间质心 (原点 + R * LocalCenter)。
        /// </summary>
        /// <param name="ctx">求解上下文</param>
        /// <param name="simIdx">Sim 下标</param>
        /// <param name="entityIdx">EntityIndex</param>
        /// <returns>世界质心</returns>
        static FVector2 CenterOfMass(ref ContactSolverContext ctx, int simIdx, int entityIdx)
        {
            SideStoreBlock* bodyCold = ctx.BodyCold;
            FP lcX = FP.FromRaw(((long*)bodyCold->GetArrayRaw(BodyColdFields.LocalCenterX))[entityIdx]);
            FP lcY = FP.FromRaw(((long*)bodyCold->GetArrayRaw(BodyColdFields.LocalCenterY))[entityIdx]);
            GetBodyWorldPose(ref ctx, simIdx, entityIdx, out FVector2 pos, out Rot rot);
            return pos + FMath.RotateVector(rot, new FVector2(lcX, lcY));
        }

        /// <summary>
        /// 线冲量沿 u 在 wa/wb 处施加到两体。
        /// </summary>
        static void ApplyImpulsePair(
            ref ContactSolverContext ctx,
            int simA,
            int simB,
            int entityA,
            int entityB,
            FVector2 worldAnchorA,
            FVector2 worldAnchorB,
            FVector2 pWorld)
        {
            ref BodyStateSoA st = ref ctx.BodyStates;
            ref readonly BodySimSoA sim = ref ctx.BodySims;
            if (simA != BodyStateSoA.NullSimIndex)
            {
                FP im = FP.FromRaw(sim.InvMass[simA]);
                FP ii = FP.FromRaw(sim.InvInertia[simA]);
                FVector2 comA = CenterOfMass(ref ctx, simA, entityA);
                FVector2 ra = worldAnchorA - comA;
                st.VelocityX[simA] -= (im * pWorld.X).RawValue;
                st.VelocityY[simA] -= (im * pWorld.Y).RawValue;
                st.AngularVelocity[simA] -= (ii * FMath.Cross(ra, pWorld)).RawValue;
            }

            if (simB != BodyStateSoA.NullSimIndex)
            {
                FP im = FP.FromRaw(sim.InvMass[simB]);
                FP ii = FP.FromRaw(sim.InvInertia[simB]);
                FVector2 comB = CenterOfMass(ref ctx, simB, entityB);
                FVector2 rb = worldAnchorB - comB;
                st.VelocityX[simB] += (im * pWorld.X).RawValue;
                st.VelocityY[simB] += (im * pWorld.Y).RawValue;
                st.AngularVelocity[simB] += (ii * FMath.Cross(rb, pWorld)).RawValue;
            }
        }

        /// <summary>
        /// 相对角冲量 (lambda) 施加: A 减 B 加。
        /// </summary>
        static void ApplyAngularImpulsePair(
            ref BodyStateSoA st,
            in BodySimSoA sim,
            int simA,
            int simB,
            FP lambda)
        {
            if (simA != BodyStateSoA.NullSimIndex)
                st.AngularVelocity[simA] -= (FP.FromRaw(sim.InvInertia[simA]) * lambda).RawValue;
            if (simB != BodyStateSoA.NullSimIndex)
                st.AngularVelocity[simB] += (FP.FromRaw(sim.InvInertia[simB]) * lambda).RawValue;
        }

        /// <summary>
        /// 点线速度在世界轴 u 上的投影差 jv = dot(vB+ωB×rb, u) - dot(vA+ωA×ra, u)。
        /// </summary>
        static FP ScalarLinearJv(
            ref BodyStateSoA st,
            int simA,
            int simB,
            FVector2 ra,
            FVector2 rb,
            FVector2 u)
        {
            FP vAx = FP.FromRaw(st.VelocityX[simA]);
            FP vAy = FP.FromRaw(st.VelocityY[simA]);
            FP wA = FP.FromRaw(st.AngularVelocity[simA]);
            FP vBx = FP.FromRaw(st.VelocityX[simB]);
            FP vBy = FP.FromRaw(st.VelocityY[simB]);
            FP wB = FP.FromRaw(st.AngularVelocity[simB]);

            FP jvA = FMath.Dot(u, new FVector2(vAx - wA * ra.Y, vAy + wA * ra.X));
            FP jvB = FMath.Dot(u, new FVector2(vBx - wB * rb.Y, vBy + wB * rb.X));
            return jvB - jvA;
        }

        /// <summary>
        /// 单关节暖启动 — 七种类型分发。
        /// </summary>
        public static void WarmStartJointItem(
            ref ContactSolverContext ctx,
            in JointWorkItem item,
            FP warmScale)
        {
            if (ctx.JointStore == null) return;
            SideStoreBlock* pool = JointStore.GetPoolPointer(ref *ctx.JointStore, item.Type);
            int pl = item.PoolLocalIndex;
            int ea = ((int*)pool->GetArrayRaw(JointPoolCommonFields.BodyEntityIdxA))[pl];
            int eb = ((int*)pool->GetArrayRaw(JointPoolCommonFields.BodyEntityIdxB))[pl];

            switch (item.Type)
            {
                case JointType.Distance:
                {
                    FVector2 wa = TransformWorldAnchor(ref ctx, item.SimA, ea,
                        FP.FromRaw(((long*)pool->GetArrayRaw(DistanceJointColumns.LocalAnchorAX))[pl]),
                        FP.FromRaw(((long*)pool->GetArrayRaw(DistanceJointColumns.LocalAnchorAY))[pl]));
                    FVector2 wb = TransformWorldAnchor(ref ctx, item.SimB, eb,
                        FP.FromRaw(((long*)pool->GetArrayRaw(DistanceJointColumns.LocalAnchorBX))[pl]),
                        FP.FromRaw(((long*)pool->GetArrayRaw(DistanceJointColumns.LocalAnchorBY))[pl]));
                    FVector2 d = wb - wa;
                    FP lenEpsWs = FP.FromFloat(1e-12f);
                    FP dLen = d.Length();
                    FVector2 u = dLen > lenEpsWs ? d / dLen : new FVector2(FP.Zero, FP.One);
                    // 与 SolveDistance 对齐：equalityImpulse 来自 Impulse 列
                    //（enableSpring 且 Hertz>0 时语义为弹簧 λ，否则为刚性等式 λ；物理上仍是一列标量）。
                    FP equalityImpulse = FP.FromRaw(((long*)pool->GetArrayRaw(DistanceJointColumns.Impulse))[pl]) * warmScale;
                    FP impLo = FP.FromRaw(((long*)pool->GetArrayRaw(DistanceJointColumns.ImpulseLower))[pl]) * warmScale;
                    FP impHi = FP.FromRaw(((long*)pool->GetArrayRaw(DistanceJointColumns.ImpulseUpper))[pl]) * warmScale;
                    FP axialImpulse = equalityImpulse + impLo - impHi;
                    ApplyImpulsePair(ref ctx, item.SimA, item.SimB, ea, eb, wa, wb, u * axialImpulse);
                    break;
                }
                case JointType.Revolute:
                {
                    // Revolute 暖启动：回放上一子步/帧累积的线冲量 (ImpulseX/Y) 与合成角冲量。
                    // 角向 λ 合成 = SpringImpulse + MotorImpulse + LowerImpulse − UpperImpulse（与上限不等式符号约定一致）。
                    // 线冲量施加在世界锚点 wa/wb（与 ApplyImpulsePair 内部用 wa−COM 求杠杆一致）。
                    FP springImp = FP.FromRaw(((long*)pool->GetArrayRaw(RevoluteJointColumns.SpringImpulse))[pl]);
                    FP motorImp = FP.FromRaw(((long*)pool->GetArrayRaw(RevoluteJointColumns.MotorImpulse))[pl]);
                    FP lowerImp = FP.FromRaw(((long*)pool->GetArrayRaw(RevoluteJointColumns.LowerImpulse))[pl]);
                    FP upperImp = FP.FromRaw(((long*)pool->GetArrayRaw(RevoluteJointColumns.UpperImpulse))[pl]);
                    FP axialImpulse = (springImp + motorImp + lowerImp - upperImp) * warmScale;

                    FP ix = FP.FromRaw(((long*)pool->GetArrayRaw(RevoluteJointColumns.ImpulseX))[pl]) * warmScale;
                    FP iy = FP.FromRaw(((long*)pool->GetArrayRaw(RevoluteJointColumns.ImpulseY))[pl]) * warmScale;
                    FVector2 p = new FVector2(ix, iy);

                    FVector2 wa = TransformWorldAnchor(ref ctx, item.SimA, ea,
                        FP.FromRaw(((long*)pool->GetArrayRaw(RevoluteJointColumns.LocalAnchorAX))[pl]),
                        FP.FromRaw(((long*)pool->GetArrayRaw(RevoluteJointColumns.LocalAnchorAY))[pl]));
                    FVector2 wb = TransformWorldAnchor(ref ctx, item.SimB, eb,
                        FP.FromRaw(((long*)pool->GetArrayRaw(RevoluteJointColumns.LocalAnchorBX))[pl]),
                        FP.FromRaw(((long*)pool->GetArrayRaw(RevoluteJointColumns.LocalAnchorBY))[pl]));

                    ApplyImpulsePair(ref ctx, item.SimA, item.SimB, ea, eb, wa, wb, p);
                    ApplyAngularImpulsePair(ref ctx.BodyStates, in ctx.BodySims, item.SimA, item.SimB, axialImpulse);
                    break;
                }
                case JointType.Prismatic:
                {
                    // Prismatic 暖启动：轴向冲量为弹簧+马达+下限−上限之代数和；横向(X)+角(Y)为 2×2 块累计冲量。
                    // 几何在子步开头用当前位姿与世界轴重算，与 Box2D WarmStartPrismaticJoint 一致。
                    ref BodyStateSoA st = ref ctx.BodyStates;
                    ref readonly BodySimSoA bsim = ref ctx.BodySims;
                    int simA = item.SimA;
                    int simB = item.SimB;

                    FP springI = FP.FromRaw(((long*)pool->GetArrayRaw(PrismaticJointColumns.SpringImpulse))[pl]);
                    FP motorI = FP.FromRaw(((long*)pool->GetArrayRaw(PrismaticJointColumns.MotorImpulse))[pl]);
                    FP lowerI = FP.FromRaw(((long*)pool->GetArrayRaw(PrismaticJointColumns.LowerImpulse))[pl]);
                    FP upperI = FP.FromRaw(((long*)pool->GetArrayRaw(PrismaticJointColumns.UpperImpulse))[pl]);
                    FP axialImpulse = (springI + motorI + lowerI - upperI) * warmScale;

                    FP perpIx = FP.FromRaw(((long*)pool->GetArrayRaw(PrismaticJointColumns.ImpulseX))[pl]) * warmScale;
                    FP perpIy = FP.FromRaw(((long*)pool->GetArrayRaw(PrismaticJointColumns.ImpulseY))[pl]) * warmScale;

                    FVector2 wa = TransformWorldAnchor(ref ctx, simA, ea,
                        FP.FromRaw(((long*)pool->GetArrayRaw(PrismaticJointColumns.LocalAnchorAX))[pl]),
                        FP.FromRaw(((long*)pool->GetArrayRaw(PrismaticJointColumns.LocalAnchorAY))[pl]));
                    FVector2 wb = TransformWorldAnchor(ref ctx, simB, eb,
                        FP.FromRaw(((long*)pool->GetArrayRaw(PrismaticJointColumns.LocalAnchorBX))[pl]),
                        FP.FromRaw(((long*)pool->GetArrayRaw(PrismaticJointColumns.LocalAnchorBY))[pl]));

                    FP lax = FP.FromRaw(((long*)pool->GetArrayRaw(PrismaticJointColumns.LocalAxisX))[pl]);
                    FP lay = FP.FromRaw(((long*)pool->GetArrayRaw(PrismaticJointColumns.LocalAxisY))[pl]);
                    GetBodyWorldPose(ref ctx, simA, ea, out _, out Rot rotA);
                    FVector2 axisA = FMath.RotateVector(rotA, new FVector2(lax, lay));
                    axisA = FVector2.Normalize(axisA);
                    if (axisA.LengthSquared() < FP.FromFloat(1e-16f))
                        axisA = new FVector2(FP.One, FP.Zero);
                    FVector2 perpA = new FVector2(-axisA.Y, axisA.X);

                    FVector2 comA = CenterOfMass(ref ctx, simA, ea);
                    FVector2 comB = CenterOfMass(ref ctx, simB, eb);
                    FVector2 rA = wa - comA;
                    FVector2 rB = wb - comB;
                    FVector2 d = comB + rB - comA - rA;

                    FP a1 = FMath.Cross(d + rA, axisA);
                    FP a2 = FMath.Cross(rB, axisA);
                    FP s1 = FMath.Cross(d + rA, perpA);
                    FP s2 = FMath.Cross(rB, perpA);

                    FVector2 P = axisA * axialImpulse + perpA * perpIx;
                    FP la = axialImpulse * a1 + perpIx * s1 + perpIy;
                    FP lb = axialImpulse * a2 + perpIx * s2 + perpIy;

                    if (simA != BodyStateSoA.NullSimIndex)
                    {
                        FP im = FP.FromRaw(bsim.InvMass[simA]);
                        FP ii = FP.FromRaw(bsim.InvInertia[simA]);
                        st.VelocityX[simA] -= (im * P.X).RawValue;
                        st.VelocityY[simA] -= (im * P.Y).RawValue;
                        st.AngularVelocity[simA] -= (ii * la).RawValue;
                    }
                    if (simB != BodyStateSoA.NullSimIndex)
                    {
                        FP im = FP.FromRaw(bsim.InvMass[simB]);
                        FP ii = FP.FromRaw(bsim.InvInertia[simB]);
                        st.VelocityX[simB] += (im * P.X).RawValue;
                        st.VelocityY[simB] += (im * P.Y).RawValue;
                        st.AngularVelocity[simB] += (ii * lb).RawValue;
                    }
                    break;
                }
                case JointType.Weld:
                    WarmStartWeld(ref ctx, pool, pl, item, ea, eb, warmScale);
                    break;
                case JointType.Wheel:
                    WarmStartWheel(ref ctx, pool, pl, item, ea, eb, warmScale);
                    break;
                case JointType.Motor:
                {
                    // 马达暖启动：角冲量走 ApplyAngularImpulsePair；线冲量沿质心直接分配（无锚臂）。
                    ref BodyStateSoA st = ref ctx.BodyStates;
                    ref readonly BodySimSoA bsim = ref ctx.BodySims;
                    int simA = item.SimA;
                    int simB = item.SimB;
                    FP linIx = FP.FromRaw(((long*)pool->GetArrayRaw(MotorJointColumns.LinearImpulseX))[pl]) * warmScale;
                    FP linIy = FP.FromRaw(((long*)pool->GetArrayRaw(MotorJointColumns.LinearImpulseY))[pl]) * warmScale;
                    FP angImp = FP.FromRaw(((long*)pool->GetArrayRaw(MotorJointColumns.AngularImpulse))[pl]) * warmScale;
                    ApplyAngularImpulsePair(ref ctx.BodyStates, in ctx.BodySims, simA, simB, angImp);
                    if (simA != BodyStateSoA.NullSimIndex)
                    {
                        FP im = FP.FromRaw(bsim.InvMass[simA]);
                        st.VelocityX[simA] -= (im * linIx).RawValue;
                        st.VelocityY[simA] -= (im * linIy).RawValue;
                    }
                    if (simB != BodyStateSoA.NullSimIndex)
                    {
                        FP im = FP.FromRaw(bsim.InvMass[simB]);
                        st.VelocityX[simB] += (im * linIx).RawValue;
                        st.VelocityY[simB] += (im * linIy).RawValue;
                    }
                    break;
                }
                case JointType.Mouse:
                    WarmStartMouse(ref ctx, pool, pl, item, ea, eb, warmScale);
                    break;
            }
        }

        /// <summary>
        /// Weld 暖启动: 回放累计冲量 (ImpulseX/Y 合成世界系 2D 线冲量 + ImpulseA 角冲量)。
        /// <para>功能: 与 TGS Solve 一致在同对世界锚点施加 <see cref="ApplyImpulsePair"/> 与 <see cref="ApplyAngularImpulsePair"/>,
        /// warmScale 缩放上一帧冲量以适应质量版本或开关。</para>
        /// </summary>
        static void WarmStartWeld(
            ref ContactSolverContext ctx,
            SideStoreBlock* pool,
            int pl,
            in JointWorkItem item,
            int ea,
            int eb,
            FP warmScale)
        {
            FVector2 wa = TransformWorldAnchor(ref ctx, item.SimA, ea,
                FP.FromRaw(((long*)pool->GetArrayRaw(WeldJointColumns.LocalAnchorAX))[pl]),
                FP.FromRaw(((long*)pool->GetArrayRaw(WeldJointColumns.LocalAnchorAY))[pl]));
            FVector2 wb = TransformWorldAnchor(ref ctx, item.SimB, eb,
                FP.FromRaw(((long*)pool->GetArrayRaw(WeldJointColumns.LocalAnchorBX))[pl]),
                FP.FromRaw(((long*)pool->GetArrayRaw(WeldJointColumns.LocalAnchorBY))[pl]));
            FP ix = FP.FromRaw(((long*)pool->GetArrayRaw(WeldJointColumns.ImpulseX))[pl]) * warmScale;
            FP iy = FP.FromRaw(((long*)pool->GetArrayRaw(WeldJointColumns.ImpulseY))[pl]) * warmScale;
            FP ia = FP.FromRaw(((long*)pool->GetArrayRaw(WeldJointColumns.ImpulseA))[pl]) * warmScale;
            ApplyImpulsePair(ref ctx, item.SimA, item.SimB, ea, eb, wa, wb, new FVector2(ix, iy));
            ApplyAngularImpulsePair(ref ctx.BodyStates, in ctx.BodySims, item.SimA, item.SimB, ia);
        }

        /// <summary>
        /// Wheel 关节暖启动：把上一子步/帧累积的标量冲量按 <paramref name="warmScale"/> 回放进线速度与角速度初值。
        /// </summary>
        /// <remarks>
        /// <para><b>轴向合成</b>：<c>axialImpulse = (SpringImpulse + LowerImpulse − UpperImpulse) * warmScale</c>。
        /// 上限块在 Solve 中沿 <c>−axisA</c> 施力，故累积的 <see cref="WheelJointColumns.UpperImpulse"/> 在合成时相减，与 Prismatic/Distance 符号约定一致。</para>
        /// <para><b>角马达</b>：<c>motorImpulse_scaled = MotorImpulse * warmScale</c>，最后单独 <see cref="ApplyAngularImpulsePair"/>（只改 <c>ωA/ωB</c>，无相对角位姿锁通道）。</para>
        /// <para><b>几何与 Solve 对齐</b>：由 Prepare 写入的质心系 <c>anchorK</c>、<c>axisPrep</c>、<c>deltaCenter</c> 出发，
        /// 乘 TGS 子步内已预测的 <c>ΔqA/ΔqB</c> 与平移增量 <c>ΔpA/ΔpB</c>，构造
        /// <c>rK = R(ΔqK)·anchorK</c>，<c>axisA = Normalize(R(ΔqA)·axisPrep)</c>，<c>perpA = (−axisA.Y, axisA.X)</c>，
        /// <c>d = deltaCenter + ΔpB + rB − ΔpA − rA</c>（与 <see cref="SolveWheel"/> 中 <c>d</c> 定义一致，避免暖启动与迭代 Jacobian 不一致）。</para>
        /// <para><b>线冲量分解</b>：<c>P = axialImpulse·axisA + perpImpulse_scaled·perpA</c>；
        /// 角冲量杠杆与 Solve 相同：<c>LA = axialImpulse·a1 + perpImpulse_scaled·s1</c>、<c>LB = axialImpulse·a2 + perpImpulse_scaled·s2</c>，
        /// 其中 <c>a1 = Cross(d+rA, axisA)</c>、<c>a2 = Cross(rB, axisA)</c>、<c>s1 = Cross(d+rA, perpA)</c>、<c>s2 = Cross(rB, perpA)</c>。
        /// 再按逆质量/惯量写入 <c>vA, ωA, vB, ωB</c>。</para>
        /// <para>SoA 读：<c>FP.FromRaw(((long*)pool-&gt;GetArrayRaw(列))[pl])</c>。</para>
        /// </remarks>
        static void WarmStartWheel(
            ref ContactSolverContext ctx,
            SideStoreBlock* pool,
            int pl,
            in JointWorkItem item,
            int ea,
            int eb,
            FP warmScale)
        {
            _ = ea;
            _ = eb;
            ref BodyStateSoA st = ref ctx.BodyStates;
            ref readonly BodySimSoA bsim = ref ctx.BodySims;
            int simA = item.SimA;
            int simB = item.SimB;

            FP springI = FP.FromRaw(((long*)pool->GetArrayRaw(WheelJointColumns.SpringImpulse))[pl]);
            FP lowerI = FP.FromRaw(((long*)pool->GetArrayRaw(WheelJointColumns.LowerImpulse))[pl]);
            FP upperI = FP.FromRaw(((long*)pool->GetArrayRaw(WheelJointColumns.UpperImpulse))[pl]);
            FP axialImpulse = (springI + lowerI - upperI) * warmScale;

            FP motorImpulseScaled = FP.FromRaw(((long*)pool->GetArrayRaw(WheelJointColumns.MotorImpulse))[pl]) * warmScale;
            FP perpImpulseScaled = FP.FromRaw(((long*)pool->GetArrayRaw(WheelJointColumns.PerpImpulse))[pl]) * warmScale;

            FVector2 anchorA = new FVector2(
                FP.FromRaw(((long*)pool->GetArrayRaw(WheelJointColumns.AnchorAX))[pl]),
                FP.FromRaw(((long*)pool->GetArrayRaw(WheelJointColumns.AnchorAY))[pl]));
            FVector2 anchorB = new FVector2(
                FP.FromRaw(((long*)pool->GetArrayRaw(WheelJointColumns.AnchorBX))[pl]),
                FP.FromRaw(((long*)pool->GetArrayRaw(WheelJointColumns.AnchorBY))[pl]));
            FVector2 deltaCenter = new FVector2(
                FP.FromRaw(((long*)pool->GetArrayRaw(WheelJointColumns.DeltaCenterX))[pl]),
                FP.FromRaw(((long*)pool->GetArrayRaw(WheelJointColumns.DeltaCenterY))[pl]));
            FVector2 axisPrep = new FVector2(
                FP.FromRaw(((long*)pool->GetArrayRaw(WheelJointColumns.AxisAX))[pl]),
                FP.FromRaw(((long*)pool->GetArrayRaw(WheelJointColumns.AxisAY))[pl]));

            Rot dqA = new Rot(
                simA == BodyStateSoA.NullSimIndex ? FP.One : FP.FromRaw(st.DeltaRotationC[simA]),
                simA == BodyStateSoA.NullSimIndex ? FP.Zero : FP.FromRaw(st.DeltaRotationS[simA]));
            Rot dqB = new Rot(
                simB == BodyStateSoA.NullSimIndex ? FP.One : FP.FromRaw(st.DeltaRotationC[simB]),
                simB == BodyStateSoA.NullSimIndex ? FP.Zero : FP.FromRaw(st.DeltaRotationS[simB]));

            FVector2 dpA = simA == BodyStateSoA.NullSimIndex ? FVector2.Zero : new FVector2(
                FP.FromRaw(st.DeltaPositionX[simA]), FP.FromRaw(st.DeltaPositionY[simA]));
            FVector2 dpB = simB == BodyStateSoA.NullSimIndex ? FVector2.Zero : new FVector2(
                FP.FromRaw(st.DeltaPositionX[simB]), FP.FromRaw(st.DeltaPositionY[simB]));

            FVector2 rA = FMath.RotateVector(dqA, anchorA);
            FVector2 rB = FMath.RotateVector(dqB, anchorB);
            FVector2 axisA = FMath.RotateVector(dqA, axisPrep);
            axisA = FVector2.Normalize(axisA);
            if (axisA.LengthSquared() < FP.FromFloat(1e-16f))
                axisA = new FVector2(FP.Zero, FP.One);
            FVector2 perpA = new FVector2(-axisA.Y, axisA.X);

            FVector2 d = deltaCenter + dpB + rB - dpA - rA;
            FP a1 = FMath.Cross(d + rA, axisA);
            FP a2 = FMath.Cross(rB, axisA);
            FP s1 = FMath.Cross(d + rA, perpA);
            FP s2 = FMath.Cross(rB, perpA);

            FVector2 P = axisA * axialImpulse + perpA * perpImpulseScaled;
            FP la = axialImpulse * a1 + perpImpulseScaled * s1;
            FP lb = axialImpulse * a2 + perpImpulseScaled * s2;

            if (simA != BodyStateSoA.NullSimIndex)
            {
                FP im = FP.FromRaw(bsim.InvMass[simA]);
                FP ii = FP.FromRaw(bsim.InvInertia[simA]);
                st.VelocityX[simA] -= (im * P.X).RawValue;
                st.VelocityY[simA] -= (im * P.Y).RawValue;
                st.AngularVelocity[simA] -= (ii * la).RawValue;
            }
            if (simB != BodyStateSoA.NullSimIndex)
            {
                FP im = FP.FromRaw(bsim.InvMass[simB]);
                FP ii = FP.FromRaw(bsim.InvInertia[simB]);
                st.VelocityX[simB] += (im * P.X).RawValue;
                st.VelocityY[simB] += (im * P.Y).RawValue;
                st.AngularVelocity[simB] += (ii * lb).RawValue;
            }

            ApplyAngularImpulsePair(ref ctx.BodyStates, in ctx.BodySims, simA, simB, motorImpulseScaled);
        }

        /// <summary>
        /// Mouse 暖启动：仅 BodyB；将 Prepare 质心系锚臂经子步 <c>Δq</c> 旋转后施加线冲量，角冲量与 r×P 合成写入 <c>ωB</c>。
        /// </summary>
        /// <remarks>
        /// <para>与 <see cref="SolveMouse"/> / Box2D 一致：<c>rB = R(Δq)·anchorPrep</c>，线冲量不改变 A 端（哨兵）。</para>
        /// <para>SoA：<c>AnchorBX/BY</c> 来自 Prepare（世界系 prepare 姿态下的 com→锚矢量，与 Wheel 关节缓存用法一致）。</para>
        /// </remarks>
        static void WarmStartMouse(
            ref ContactSolverContext ctx,
            SideStoreBlock* pool,
            int pl,
            in JointWorkItem item,
            int ea,
            int eb,
            FP warmScale)
        {
            _ = ea;
            _ = eb;
            ref BodyStateSoA st = ref ctx.BodyStates;
            ref readonly BodySimSoA bsim = ref ctx.BodySims;
            int simB = item.SimB;
            if (simB == BodyStateSoA.NullSimIndex)
                return;

            FP abx = FP.FromRaw(((long*)pool->GetArrayRaw(MouseJointColumns.AnchorBX))[pl]);
            FP aby = FP.FromRaw(((long*)pool->GetArrayRaw(MouseJointColumns.AnchorBY))[pl]);
            FP dcB = FP.FromRaw(st.DeltaRotationC[simB]);
            FP dsB = FP.FromRaw(st.DeltaRotationS[simB]);
            FP rBx = dcB * abx - dsB * aby;
            FP rBy = dsB * abx + dcB * aby;

            FP linImpX = FP.FromRaw(((long*)pool->GetArrayRaw(MouseJointColumns.ImpulseX))[pl]) * warmScale;
            FP linImpY = FP.FromRaw(((long*)pool->GetArrayRaw(MouseJointColumns.ImpulseY))[pl]) * warmScale;
            FP angImpulse = FP.FromRaw(((long*)pool->GetArrayRaw(MouseJointColumns.AngularImpulse))[pl]) * warmScale;

            FP invMassB = FP.FromRaw(bsim.InvMass[simB]);
            FP invIB = FP.FromRaw(bsim.InvInertia[simB]);

            st.VelocityX[simB] += (invMassB * linImpX).RawValue;
            st.VelocityY[simB] += (invMassB * linImpY).RawValue;
            FP crossRbLin = rBx * linImpY - rBy * linImpX;
            st.AngularVelocity[simB] += (invIB * (crossRbLin + angImpulse)).RawValue;
        }

        /// <summary>
        /// 单关节求解一步 — 七种类型分发。
        /// </summary>
        public static void SolveJointItem(ref ContactSolverContext ctx, in JointWorkItem item, bool useBias)
        {
            if (ctx.JointStore == null) return;
            SideStoreBlock* pool = JointStore.GetPoolPointer(ref *ctx.JointStore, item.Type);
            int pl = item.PoolLocalIndex;
            int ea = ((int*)pool->GetArrayRaw(JointPoolCommonFields.BodyEntityIdxA))[pl];
            int eb = ((int*)pool->GetArrayRaw(JointPoolCommonFields.BodyEntityIdxB))[pl];

            switch (item.Type)
            {
                case JointType.Distance:
                    SolveDistance(ref ctx, pool, pl, item, ea, eb, useBias);
                    break;
                case JointType.Revolute:
                    SolveRevolute(ref ctx, pool, pl, item, ea, eb, useBias);
                    break;
                case JointType.Prismatic:
                    SolvePrismatic(ref ctx, pool, pl, item, ea, eb, useBias);
                    break;
                case JointType.Weld:
                    SolveWeld(ref ctx, pool, pl, item, ea, eb, useBias);
                    break;
                case JointType.Wheel:
                    SolveWheel(ref ctx, pool, pl, item, ea, eb, useBias);
                    break;
                case JointType.Motor:
                    SolveMotor(ref ctx, pool, pl, item, useBias);
                    break;
                case JointType.Mouse:
                    SolveMouse(ref ctx, pool, pl, item, eb);
                    break;
            }
        }

        /// <summary>
        /// Distance 关节：一次求解迭代内按顺序堆叠弹簧、下限、上限与刚性等式（与互斥分支相反）。
        /// <para>
        /// 功能：在 TGS 子步中对两锚点当前世界位置求轴单位向量 axis、锚间距 length 与相对轴向速度 Cdot，
        /// 按「① 软弹簧 → ② 最小长度不等式 → ③ 最大长度不等式 → ④ 刚性长度等式（无弹簧或 Hertz=0 时）」
        /// 依次施加标量冲量并写回 SoA 冲量列。与 Dynamics 侧 DistanceJointFunc 的堆叠顺序一致，避免弹簧与极限/等式二选一。
        /// </para>
        /// <para>
        /// 几何：`wa/wb` 由 TransformWorldAnchor 每步更新；`d=wb-wa`，`length=|d|`；若长度过小则 axis 按约定退化为 (0,1)。
        /// `ra/rb` 为锚点相对质心杠杆，用于 ScalarLinearJv 与有效质量系数 `invK`（与 PrepareDistance 相同：`k = Σ invM + invI*(r×axis)²`，`invK=1/k`；
        /// SoA 列 EffectiveMassInv 名含 Inv，实际存的是沿轴的 `J M⁻¹ Jᵀ` 之逆，即 1/K，与 Dynamics 里 AxialMass 字段含义一致）。
        /// </para>
        /// <para>
        /// ① 弹簧：`enableSpring` 且 Hertz 非零时，`bias = useBias ? SoftBiasRate * (length-rest) : 0`，
        /// `Δλ = -SoftMassScale*invK*(Cdot+bias) - SoftImpulseScale*λ`，累积到 Impulse 列并与 +axis 方向施加。
        /// `useBias==false` 仅关闭位置偏置项，仍保留弹簧 Softness 的质量/冲量衰减系数。
        /// </para>
        /// <para>
        /// ② 下限：`C = length - minLength`。`C&gt;0`（未触及最小长）时 `bias=C*InvH` 作衰减猜测；`C≤0` 且 `useBias` 时用 `ctx.JointSoftness` 的 Bias/Mass/Impulse 三系数。
        /// 不等式 `λ≥0`，投影后沿 +axis 施加冲量；其后重算 Cdot。
        /// </para>
        /// <para>
        /// ③ 上限：`C = maxLength - length`（在限长内为正）。偏置规则同下限，但 Cdot 取与 Box2D 参考一致的 **反向** 相对速度投影（`-ScalarLinearJv`），
        /// 冲量沿 **-axis** 施加以推回超长；再重算 Cdot。
        /// </para>
        /// <para>
        /// ④ 刚性等式：当 `!enableSpring` 或 Hertz=0 时执行，使用 `ctx.JointSoftness`（由 useBias 决定 bias 及 MassScale/ImpulseScale），
        /// 主冲量仍存 Impulse 列（与弹簧互斥使用同一槽位）。
        /// </para>
        /// <para>
        /// SoA：`FP.FromRaw(((long*)pool->GetArrayRaw(col))[pl])` 读；`((long*)...)[pl] = value.RawValue` 写。
        /// </para>
        /// </summary>
        /// <param name="ctx">求解上下文（InvH、JointSoftness、体速度）</param>
        /// <param name="pool">关节池 SoA</param>
        /// <param name="pl">池内行下标</param>
        /// <param name="item">工作项（SimA/SimB）</param>
        /// <param name="ea">实体 A 索引</param>
        /// <param name="eb">实体 B 索引</param>
        /// <param name="useBias">是否叠加位置校正（Baumgarte/soft bias），false 时部分项仅保留速度级求解</param>
        static void SolveDistance(ref ContactSolverContext ctx, SideStoreBlock* pool, int pl, in JointWorkItem item, int ea, int eb, bool useBias)
        {
            ref BodyStateSoA st = ref ctx.BodyStates;
            int simA = item.SimA;
            int simB = item.SimB;

            FVector2 wa = TransformWorldAnchor(ref ctx, simA, ea,
                FP.FromRaw(((long*)pool->GetArrayRaw(DistanceJointColumns.LocalAnchorAX))[pl]),
                FP.FromRaw(((long*)pool->GetArrayRaw(DistanceJointColumns.LocalAnchorAY))[pl]));
            FVector2 wb = TransformWorldAnchor(ref ctx, simB, eb,
                FP.FromRaw(((long*)pool->GetArrayRaw(DistanceJointColumns.LocalAnchorBX))[pl]),
                FP.FromRaw(((long*)pool->GetArrayRaw(DistanceJointColumns.LocalAnchorBY))[pl]));

            FVector2 comA = CenterOfMass(ref ctx, simA, ea);
            FVector2 comB = CenterOfMass(ref ctx, simB, eb);
            FVector2 ra = wa - comA;
            FVector2 rb = wb - comB;

            FVector2 d = wb - wa;
            FP lenEps = FP.FromFloat(1e-12f);
            FP length = d.Length();
            FVector2 axis = length > lenEps ? d / length : new FVector2(FP.Zero, FP.One);

            FP invMassA = simA == BodyStateSoA.NullSimIndex ? FP.Zero : FP.FromRaw(ctx.BodySims.InvMass[simA]);
            FP invMassB = simB == BodyStateSoA.NullSimIndex ? FP.Zero : FP.FromRaw(ctx.BodySims.InvMass[simB]);
            FP invIA = simA == BodyStateSoA.NullSimIndex ? FP.Zero : FP.FromRaw(ctx.BodySims.InvInertia[simA]);
            FP invIB = simB == BodyStateSoA.NullSimIndex ? FP.Zero : FP.FromRaw(ctx.BodySims.InvInertia[simB]);
            FP rnA = FMath.Cross(ra, axis);
            FP rnB = FMath.Cross(rb, axis);
            FP k = invMassA + invMassB + invIA * rnA * rnA + invIB * rnB * rnB;
            FP invK = k > lenEps ? FP.One / k : FP.Zero;

            int cfg = (int)((long*)pool->GetArrayRaw(DistanceJointColumns.ConfigFlags))[pl];
            bool enableLimit = (cfg & (int)DistanceJointConfig.EnableLimit) != 0;
            bool enableSpring = (cfg & (int)DistanceJointConfig.EnableSpring) != 0;
            FP hz = FP.FromRaw(((long*)pool->GetArrayRaw(DistanceJointColumns.Hertz))[pl]);
            bool hzValid = hz.RawValue != 0;

            FP restLen = FP.FromRaw(((long*)pool->GetArrayRaw(DistanceJointColumns.Length))[pl]);
            FP minLen = FP.FromRaw(((long*)pool->GetArrayRaw(DistanceJointColumns.MinLength))[pl]);
            FP maxLen = FP.FromRaw(((long*)pool->GetArrayRaw(DistanceJointColumns.MaxLength))[pl]);
            FP invH = ctx.InvH;

            FP springSoftBias = FP.FromRaw(((long*)pool->GetArrayRaw(DistanceJointColumns.SoftBiasRate))[pl]);
            FP springSoftMass = FP.FromRaw(((long*)pool->GetArrayRaw(DistanceJointColumns.SoftMassScale))[pl]);
            FP springSoftImpulse = FP.FromRaw(((long*)pool->GetArrayRaw(DistanceJointColumns.SoftImpulseScale))[pl]);

            FP mainSpringImp = FP.FromRaw(((long*)pool->GetArrayRaw(DistanceJointColumns.Impulse))[pl]);
            FP lowerImp = FP.FromRaw(((long*)pool->GetArrayRaw(DistanceJointColumns.ImpulseLower))[pl]);
            FP upperImp = FP.FromRaw(((long*)pool->GetArrayRaw(DistanceJointColumns.ImpulseUpper))[pl]);

            FP Cdot = ScalarLinearJv(ref st, simA, simB, ra, rb, axis);

            if (enableSpring && hzValid)
            {
                FP Csp = length - restLen;
                FP bias = useBias ? springSoftBias * Csp : FP.Zero;
                FP imp = -springSoftMass * invK * (Cdot + bias) - springSoftImpulse * mainSpringImp;
                mainSpringImp += imp;
                ApplyImpulsePair(ref ctx, simA, simB, ea, eb, wa, wb, axis * imp);
            }

            if (enableLimit)
            {
                Cdot = ScalarLinearJv(ref st, simA, simB, ra, rb, axis);
                FP Clo = length - minLen;
                FP bias = FP.Zero;
                FP massScale = FP.One;
                FP impulseScale = FP.Zero;
                if (Clo > FP.Zero)
                    bias = Clo * invH;
                else if (useBias)
                {
                    bias = ctx.JointSoftness.BiasRate * Clo;
                    massScale = ctx.JointSoftness.MassScale;
                    impulseScale = ctx.JointSoftness.ImpulseScale;
                }

                FP impLo = -massScale * invK * (Cdot + bias) - impulseScale * lowerImp;
                FP newLower = FP.Max(FP.Zero, lowerImp + impLo);
                impLo = newLower - lowerImp;
                lowerImp = newLower;
                ApplyImpulsePair(ref ctx, simA, simB, ea, eb, wa, wb, axis * impLo);
            }

            if (enableLimit)
            {
                // 与 DistanceJointFunc 一致：上限块用 dot(axis, vA-vB+ωA×rA-ωB×rB) = -ScalarLinearJv。
                Cdot = -ScalarLinearJv(ref st, simA, simB, ra, rb, axis);
                FP Chi = maxLen - length;
                FP bias = FP.Zero;
                FP massScale = FP.One;
                FP impulseScale = FP.Zero;
                if (Chi > FP.Zero)
                    bias = Chi * invH;
                else if (useBias)
                {
                    bias = ctx.JointSoftness.BiasRate * Chi;
                    massScale = ctx.JointSoftness.MassScale;
                    impulseScale = ctx.JointSoftness.ImpulseScale;
                }

                FP impHi = -massScale * invK * (Cdot + bias) - impulseScale * upperImp;
                FP newUpper = FP.Max(FP.Zero, upperImp + impHi);
                impHi = newUpper - upperImp;
                upperImp = newUpper;
                ApplyImpulsePair(ref ctx, simA, simB, ea, eb, wa, wb, (-axis) * impHi);
            }

            if (!enableSpring || !hzValid)
            {
                Cdot = ScalarLinearJv(ref st, simA, simB, ra, rb, axis);
                FP Ceq = length - restLen;
                FP bias = useBias ? ctx.JointSoftness.BiasRate * Ceq : FP.Zero;
                FP massScale = useBias ? ctx.JointSoftness.MassScale : FP.One;
                FP impulseScale = useBias ? ctx.JointSoftness.ImpulseScale : FP.Zero;
                FP impEq = -massScale * invK * (Cdot + bias) - impulseScale * mainSpringImp;
                mainSpringImp += impEq;
                ApplyImpulsePair(ref ctx, simA, simB, ea, eb, wa, wb, axis * impEq);
            }

            ((long*)pool->GetArrayRaw(DistanceJointColumns.Impulse))[pl] = mainSpringImp.RawValue;
            if (enableLimit)
            {
                ((long*)pool->GetArrayRaw(DistanceJointColumns.ImpulseLower))[pl] = lowerImp.RawValue;
                ((long*)pool->GetArrayRaw(DistanceJointColumns.ImpulseUpper))[pl] = upperImp.RawValue;
            }
        }

        /// <summary>
        /// Revolute（铰链）关节一次 GS 迭代求解：四块顺序堆叠 — 角软弹簧、角马达、角极限（下/上）、2×2 线性锚点。
        /// <para>
        /// ① 角软弹簧：<c>EnableSpring≠0</c> 且 <c>axialMass&gt;0</c> 时，<c>C</c> 取 Prepare 的 <c>deltaAngle</c>（TGS 近似），
        /// <c>Cdot=ωB−ωA</c>，Softness 来自 SpringSoft* 三列；<b>不因 useBias 关闭</b>（与马达/极限分支独立）。<br/>
        /// ② 角马达：<c>EnableMotor≠0</c>，<c>Cdot=ωB−ωA−MotorSpeed</c>，冲量限幅 <c>±MaxMotorTorque·H</c>，累积写入 MotorImpulse。<br/>
        /// ③ 角极限：下隔 <c>C=jointAngle−Lower</c>，上隔 <c>C=Upper−jointAngle</c>；<c>jointAngle≈deltaAngle</c>。
        /// <c>C&gt;0</c> 用 <c>InvH</c> 猜测偏置；<c>C≤0</c> 且 useBias 时用 <see cref="ContactSolverContext.JointSoftness"/>。
        /// 上限块 <c>Cdot</c> 取 <c>ωA−ωB</c>，施加角冲量时对 <see cref="ApplyAngularImpulsePair"/> 传入 <b>−Δλ</b>。<br/>
        /// ④ 2×2 锚点线约束：将 Prepare 锚臂用子步 <see cref="BodyStateSoA.DeltaRotationC"/>/<c>S</c> 旋转得 <c>rA/rB</c>，
        /// 速度约束与 Weld 对齐；useBias 时用 <c>JointSoftness</c> 对位置分离（deltaCenter + dp + r 差）偏置，<see cref="Solve22"/> 解耦合刚度，
        /// 冲量写 ImpulseX/Y，在世界锚点（质心+<c>r</c>）处 <see cref="ApplyImpulsePair"/>。
        /// </para>
        /// <para>
        /// SoA：统一 <c>FP.FromRaw(((long*)pool->GetArrayRaw(RevoluteJointColumns.列名))[pl])</c> 读取；写回 <c>.RawValue</c>。
        /// </para>
        /// </summary>
        static void SolveRevolute(
            ref ContactSolverContext ctx,
            SideStoreBlock* pool,
            int pl,
            in JointWorkItem item,
            int ea,
            int eb,
            bool useBias)
        {
            ref BodyStateSoA st = ref ctx.BodyStates;
            int simA = item.SimA;
            int simB = item.SimB;

            FVector2 anchorA = new FVector2(
                FP.FromRaw(((long*)pool->GetArrayRaw(RevoluteJointColumns.AnchorAX))[pl]),
                FP.FromRaw(((long*)pool->GetArrayRaw(RevoluteJointColumns.AnchorAY))[pl]));
            FVector2 anchorB = new FVector2(
                FP.FromRaw(((long*)pool->GetArrayRaw(RevoluteJointColumns.AnchorBX))[pl]),
                FP.FromRaw(((long*)pool->GetArrayRaw(RevoluteJointColumns.AnchorBY))[pl]));
            FP deltaAngle = FP.FromRaw(((long*)pool->GetArrayRaw(RevoluteJointColumns.DeltaAngle))[pl]);
            FP axialMass = FP.FromRaw(((long*)pool->GetArrayRaw(RevoluteJointColumns.AxialMass))[pl]);

            bool enableSpring = ((long*)pool->GetArrayRaw(RevoluteJointColumns.EnableSpring))[pl] != 0;
            bool enableLimit = ((long*)pool->GetArrayRaw(RevoluteJointColumns.EnableLimit))[pl] != 0;
            bool enableMotor = ((long*)pool->GetArrayRaw(RevoluteJointColumns.EnableMotor))[pl] != 0;

            FP invIA = simA == BodyStateSoA.NullSimIndex ? FP.Zero : FP.FromRaw(ctx.BodySims.InvInertia[simA]);
            FP invIB = simB == BodyStateSoA.NullSimIndex ? FP.Zero : FP.FromRaw(ctx.BodySims.InvInertia[simB]);
            FP invMassA = simA == BodyStateSoA.NullSimIndex ? FP.Zero : FP.FromRaw(ctx.BodySims.InvMass[simA]);
            FP invMassB = simB == BodyStateSoA.NullSimIndex ? FP.Zero : FP.FromRaw(ctx.BodySims.InvMass[simB]);

            FP wA = simA == BodyStateSoA.NullSimIndex ? FP.Zero : FP.FromRaw(st.AngularVelocity[simA]);
            FP wB = simB == BodyStateSoA.NullSimIndex ? FP.Zero : FP.FromRaw(st.AngularVelocity[simB]);

            FP invH = ctx.InvH;

            // ① 角弹簧
            if (enableSpring && axialMass > FP.Zero)
            {
                FP springSoftBias = FP.FromRaw(((long*)pool->GetArrayRaw(RevoluteJointColumns.SpringSoftBias))[pl]);
                FP springSoftMassScale = FP.FromRaw(((long*)pool->GetArrayRaw(RevoluteJointColumns.SpringSoftMassScale))[pl]);
                FP springSoftImpulseScale = FP.FromRaw(((long*)pool->GetArrayRaw(RevoluteJointColumns.SpringSoftImpulseScale))[pl]);
                FP C = deltaAngle;
                FP bias = springSoftBias * C;
                FP Cdot = wB - wA;
                FP springImpulseOld = FP.FromRaw(((long*)pool->GetArrayRaw(RevoluteJointColumns.SpringImpulse))[pl]);
                FP imp = -springSoftMassScale * axialMass * (Cdot + bias) - springSoftImpulseScale * springImpulseOld;
                ((long*)pool->GetArrayRaw(RevoluteJointColumns.SpringImpulse))[pl] = (springImpulseOld + imp).RawValue;
                ApplyAngularImpulsePair(ref ctx.BodyStates, in ctx.BodySims, simA, simB, imp);
                wA = simA == BodyStateSoA.NullSimIndex ? FP.Zero : FP.FromRaw(st.AngularVelocity[simA]);
                wB = simB == BodyStateSoA.NullSimIndex ? FP.Zero : FP.FromRaw(st.AngularVelocity[simB]);
            }

            // ② 角马达
            if (enableMotor && axialMass > FP.Zero)
            {
                FP motorSpeed = FP.FromRaw(((long*)pool->GetArrayRaw(RevoluteJointColumns.MotorSpeed))[pl]);
                FP maxTorque = FP.FromRaw(((long*)pool->GetArrayRaw(RevoluteJointColumns.MaxMotorTorque))[pl]);
                FP Cdot = wB - wA - motorSpeed;
                FP imp = -axialMass * Cdot;
                FP motorImpulseOld = FP.FromRaw(((long*)pool->GetArrayRaw(RevoluteJointColumns.MotorImpulse))[pl]);
                FP maxImp = maxTorque * ctx.H;
                FP newMotor = FMath.Clamp(motorImpulseOld + imp, -maxImp, maxImp);
                imp = newMotor - motorImpulseOld;
                ((long*)pool->GetArrayRaw(RevoluteJointColumns.MotorImpulse))[pl] = newMotor.RawValue;
                ApplyAngularImpulsePair(ref ctx.BodyStates, in ctx.BodySims, simA, simB, imp);
                wA = simA == BodyStateSoA.NullSimIndex ? FP.Zero : FP.FromRaw(st.AngularVelocity[simA]);
                wB = simB == BodyStateSoA.NullSimIndex ? FP.Zero : FP.FromRaw(st.AngularVelocity[simB]);
            }

            // ③ 角极限
            if (enableLimit && axialMass > FP.Zero)
            {
                FP jointAngle = deltaAngle;
                FP lowerAngle = FP.FromRaw(((long*)pool->GetArrayRaw(RevoluteJointColumns.LowerAngle))[pl]);
                FP upperAngle = FP.FromRaw(((long*)pool->GetArrayRaw(RevoluteJointColumns.UpperAngle))[pl]);

                // Lower
                FP C = jointAngle - lowerAngle;
                FP bias = FP.Zero;
                FP massScale = FP.One;
                FP impulseScale = FP.Zero;
                if (C > FP.Zero)
                    bias = C * invH;
                else if (useBias)
                {
                    bias = ctx.JointSoftness.BiasRate * C;
                    massScale = ctx.JointSoftness.MassScale;
                    impulseScale = ctx.JointSoftness.ImpulseScale;
                }
                FP Cdot = wB - wA;
                FP lowerImpulseOld = FP.FromRaw(((long*)pool->GetArrayRaw(RevoluteJointColumns.LowerImpulse))[pl]);
                FP imp = -massScale * axialMass * (Cdot + bias) - impulseScale * lowerImpulseOld;
                FP newLower = FP.Max(FP.Zero, lowerImpulseOld + imp);
                imp = newLower - lowerImpulseOld;
                ((long*)pool->GetArrayRaw(RevoluteJointColumns.LowerImpulse))[pl] = newLower.RawValue;
                ApplyAngularImpulsePair(ref ctx.BodyStates, in ctx.BodySims, simA, simB, imp);
                wA = simA == BodyStateSoA.NullSimIndex ? FP.Zero : FP.FromRaw(st.AngularVelocity[simA]);
                wB = simB == BodyStateSoA.NullSimIndex ? FP.Zero : FP.FromRaw(st.AngularVelocity[simB]);

                // Upper
                C = upperAngle - jointAngle;
                bias = FP.Zero;
                massScale = FP.One;
                impulseScale = FP.Zero;
                if (C > FP.Zero)
                    bias = C * invH;
                else if (useBias)
                {
                    bias = ctx.JointSoftness.BiasRate * C;
                    massScale = ctx.JointSoftness.MassScale;
                    impulseScale = ctx.JointSoftness.ImpulseScale;
                }
                Cdot = wA - wB;
                FP upperImpulseOld = FP.FromRaw(((long*)pool->GetArrayRaw(RevoluteJointColumns.UpperImpulse))[pl]);
                imp = -massScale * axialMass * (Cdot + bias) - impulseScale * upperImpulseOld;
                FP newUpper = FP.Max(FP.Zero, upperImpulseOld + imp);
                imp = newUpper - upperImpulseOld;
                ((long*)pool->GetArrayRaw(RevoluteJointColumns.UpperImpulse))[pl] = newUpper.RawValue;
                ApplyAngularImpulsePair(ref ctx.BodyStates, in ctx.BodySims, simA, simB, -imp);
                wA = simA == BodyStateSoA.NullSimIndex ? FP.Zero : FP.FromRaw(st.AngularVelocity[simA]);
                wB = simB == BodyStateSoA.NullSimIndex ? FP.Zero : FP.FromRaw(st.AngularVelocity[simB]);
            }

            // ④ 2×2 线性锚点
            Rot dqA = new Rot(
                simA == BodyStateSoA.NullSimIndex ? FP.One : FP.FromRaw(st.DeltaRotationC[simA]),
                simA == BodyStateSoA.NullSimIndex ? FP.Zero : FP.FromRaw(st.DeltaRotationS[simA]));
            Rot dqB = new Rot(
                simB == BodyStateSoA.NullSimIndex ? FP.One : FP.FromRaw(st.DeltaRotationC[simB]),
                simB == BodyStateSoA.NullSimIndex ? FP.Zero : FP.FromRaw(st.DeltaRotationS[simB]));
            FVector2 rA = FMath.RotateVector(dqA, anchorA);
            FVector2 rB = FMath.RotateVector(dqB, anchorB);

            FP vAx = simA == BodyStateSoA.NullSimIndex ? FP.Zero : FP.FromRaw(st.VelocityX[simA]);
            FP vAy = simA == BodyStateSoA.NullSimIndex ? FP.Zero : FP.FromRaw(st.VelocityY[simA]);
            FP vBx = simB == BodyStateSoA.NullSimIndex ? FP.Zero : FP.FromRaw(st.VelocityX[simB]);
            FP vBy = simB == BodyStateSoA.NullSimIndex ? FP.Zero : FP.FromRaw(st.VelocityY[simB]);
            wA = simA == BodyStateSoA.NullSimIndex ? FP.Zero : FP.FromRaw(st.AngularVelocity[simA]);
            wB = simB == BodyStateSoA.NullSimIndex ? FP.Zero : FP.FromRaw(st.AngularVelocity[simB]);

            FP CdotX = (vBx - wB * rB.Y) - (vAx - wA * rA.Y);
            FP CdotY = (vBy + wB * rB.X) - (vAy + wA * rA.X);

            FP biasX = FP.Zero, biasY = FP.Zero;
            FP massScaleLin = FP.One;
            FP impulseScaleLin = FP.Zero;
            if (useBias)
            {
                FVector2 dpA = simA == BodyStateSoA.NullSimIndex ? FVector2.Zero : new FVector2(
                    FP.FromRaw(st.DeltaPositionX[simA]), FP.FromRaw(st.DeltaPositionY[simA]));
                FVector2 dpB = simB == BodyStateSoA.NullSimIndex ? FVector2.Zero : new FVector2(
                    FP.FromRaw(st.DeltaPositionX[simB]), FP.FromRaw(st.DeltaPositionY[simB]));
                FP dcX = FP.FromRaw(((long*)pool->GetArrayRaw(RevoluteJointColumns.DeltaCenterX))[pl]);
                FP dcY = FP.FromRaw(((long*)pool->GetArrayRaw(RevoluteJointColumns.DeltaCenterY))[pl]);
                FP sepX = dcX + (dpB.X + rB.X) - (dpA.X + rA.X);
                FP sepY = dcY + (dpB.Y + rB.Y) - (dpA.Y + rA.Y);
                biasX = ctx.JointSoftness.BiasRate * sepX;
                biasY = ctx.JointSoftness.BiasRate * sepY;
                massScaleLin = ctx.JointSoftness.MassScale;
                impulseScaleLin = ctx.JointSoftness.ImpulseScale;
            }

            FP k11 = invMassA + invMassB + invIA * rA.Y * rA.Y + invIB * rB.Y * rB.Y;
            FP k12 = -(invIA * rA.X * rA.Y + invIB * rB.X * rB.Y);
            FP k22 = invMassA + invMassB + invIA * rA.X * rA.X + invIB * rB.X * rB.X;

            FVector2 rhs = new FVector2(CdotX + biasX, CdotY + biasY);
            FVector2 bSol = Solve22(k11, k12, k22, rhs);

            FP oldImpX = FP.FromRaw(((long*)pool->GetArrayRaw(RevoluteJointColumns.ImpulseX))[pl]);
            FP oldImpY = FP.FromRaw(((long*)pool->GetArrayRaw(RevoluteJointColumns.ImpulseY))[pl]);
            FP impX = -massScaleLin * bSol.X - impulseScaleLin * oldImpX;
            FP impY = -massScaleLin * bSol.Y - impulseScaleLin * oldImpY;
            ((long*)pool->GetArrayRaw(RevoluteJointColumns.ImpulseX))[pl] = (oldImpX + impX).RawValue;
            ((long*)pool->GetArrayRaw(RevoluteJointColumns.ImpulseY))[pl] = (oldImpY + impY).RawValue;

            FVector2 waImp = CenterOfMass(ref ctx, simA, ea) + rA;
            FVector2 wbImp = CenterOfMass(ref ctx, simB, eb) + rB;
            ApplyImpulsePair(ref ctx, simA, simB, ea, eb, waImp, wbImp, new FVector2(impX, impY));
        }

        /// <summary>
        /// Prismatic 关节单 GS 子迭代：四块顺序叠加——①轴向软弹簧 ②轴向马达 ③轴向限位（下/上）④横向+相对角 2×2 耦合。
        /// <para>
        /// 子步内几何：Prepare 缓存的质心系锚点偏移与轴向经 TGS 累积位移/转动更新——
        /// <c>rK = R(ΔqK)·anchorK</c>，<c>axA = R(ΔqA)·axisPrep</c>，
        /// <c>d = deltaCenter + ΔpB − ΔpA + rB − rA</c>（完整分离向量），
        /// 轴向位移误差 <c>translation = dot(axA, d)</c>。
        /// </para>
        /// <para>
        /// 块①：<c>Cdot = dot(axA,vB−vA)+a2·ωB−a1·ωA</c> 与 Prepare 所得 <c>axialMass</c>、
        /// SpringSoft* 三列配合；冲量沿 ±axA 施加，扭矩杠杆 <c>a1/a2</c> 同参考实现。
        /// </para>
        /// <para>
        /// 块②：马达目标线速度 <see cref="PrismaticJointColumns.MotorSpeed"/>，冲量限幅 <c>maxForce·ctx.H</c>。
        /// 块③：下限/上限不等式与 Distance 极限一致——分离偏差 &gt;0 时用 <c>C·InvH</c> 作投机偏置，
        /// 否则在 <c>useBias</c> 下用 <see cref="ContactSolverContext.JointSoftness"/>；上限块
        /// <c>Cdot</c> 取与下限相反的相对速度投影，冲量沿 −axA 施加（与 Box2D 一致）。
        /// </para>
        /// <para>
        /// 块④：<c>perp = (−axY, axX)</c>，<c>CdotX</c> 为横向线速度差在 perp 上投影 + 杠杆项，
        /// <c>CdotY = ωB−ωA</c>；<c>useBias</c> 时用 <c>JointSoftness</c> 对
        /// <c>perpSep = dot(perp,d)</c> 与 <c>FMath.RelativeAngle(ΔqB,ΔqA)+deltaAngle</c> 施加软偏置；
        /// <see cref="Solve22"/> 解 2×2 有效质量方程，冲量写入 ImpulseX/Y 并对 perp 与角速度施加。
        /// </para>
        /// </summary>
        static void SolvePrismatic(ref ContactSolverContext ctx, SideStoreBlock* pool, int pl, in JointWorkItem item, int ea, int eb, bool useBias)
        {
            _ = ea;
            _ = eb;
            ref BodyStateSoA st = ref ctx.BodyStates;
            int simA = item.SimA;
            int simB = item.SimB;

            FVector2 anchorA = new FVector2(
                FP.FromRaw(((long*)pool->GetArrayRaw(PrismaticJointColumns.AnchorAX))[pl]),
                FP.FromRaw(((long*)pool->GetArrayRaw(PrismaticJointColumns.AnchorAY))[pl]));
            FVector2 anchorB = new FVector2(
                FP.FromRaw(((long*)pool->GetArrayRaw(PrismaticJointColumns.AnchorBX))[pl]),
                FP.FromRaw(((long*)pool->GetArrayRaw(PrismaticJointColumns.AnchorBY))[pl]));
            FVector2 deltaCenter = new FVector2(
                FP.FromRaw(((long*)pool->GetArrayRaw(PrismaticJointColumns.DeltaCenterX))[pl]),
                FP.FromRaw(((long*)pool->GetArrayRaw(PrismaticJointColumns.DeltaCenterY))[pl]));
            FVector2 axisPrep = new FVector2(
                FP.FromRaw(((long*)pool->GetArrayRaw(PrismaticJointColumns.AxisAX))[pl]),
                FP.FromRaw(((long*)pool->GetArrayRaw(PrismaticJointColumns.AxisAY))[pl]));
            FP deltaAngle = FP.FromRaw(((long*)pool->GetArrayRaw(PrismaticJointColumns.DeltaAngle))[pl]);
            FP axialMass = FP.FromRaw(((long*)pool->GetArrayRaw(PrismaticJointColumns.AxialMass))[pl]);

            bool enableSpring = FP.FromRaw(((long*)pool->GetArrayRaw(PrismaticJointColumns.EnableSpring))[pl]).RawValue != 0;
            bool enableLimit = FP.FromRaw(((long*)pool->GetArrayRaw(PrismaticJointColumns.EnableLimit))[pl]).RawValue != 0;
            bool enableMotor = FP.FromRaw(((long*)pool->GetArrayRaw(PrismaticJointColumns.EnableMotor))[pl]).RawValue != 0;
            FP hz = FP.FromRaw(((long*)pool->GetArrayRaw(PrismaticJointColumns.Hertz))[pl]);

            FP invMassA = simA == BodyStateSoA.NullSimIndex ? FP.Zero : FP.FromRaw(ctx.BodySims.InvMass[simA]);
            FP invMassB = simB == BodyStateSoA.NullSimIndex ? FP.Zero : FP.FromRaw(ctx.BodySims.InvMass[simB]);
            FP invIA = simA == BodyStateSoA.NullSimIndex ? FP.Zero : FP.FromRaw(ctx.BodySims.InvInertia[simA]);
            FP invIB = simB == BodyStateSoA.NullSimIndex ? FP.Zero : FP.FromRaw(ctx.BodySims.InvInertia[simB]);

            Rot dqA = new Rot(
                simA == BodyStateSoA.NullSimIndex ? FP.One : FP.FromRaw(st.DeltaRotationC[simA]),
                simA == BodyStateSoA.NullSimIndex ? FP.Zero : FP.FromRaw(st.DeltaRotationS[simA]));
            Rot dqB = new Rot(
                simB == BodyStateSoA.NullSimIndex ? FP.One : FP.FromRaw(st.DeltaRotationC[simB]),
                simB == BodyStateSoA.NullSimIndex ? FP.Zero : FP.FromRaw(st.DeltaRotationS[simB]));

            FVector2 rA = FMath.RotateVector(dqA, anchorA);
            FVector2 rB = FMath.RotateVector(dqB, anchorB);
            FVector2 dpA = simA == BodyStateSoA.NullSimIndex ? FVector2.Zero : new FVector2(
                FP.FromRaw(st.DeltaPositionX[simA]), FP.FromRaw(st.DeltaPositionY[simA]));
            FVector2 dpB = simB == BodyStateSoA.NullSimIndex ? FVector2.Zero : new FVector2(
                FP.FromRaw(st.DeltaPositionX[simB]), FP.FromRaw(st.DeltaPositionY[simB]));

            FVector2 axA = FMath.RotateVector(dqA, axisPrep);
            FVector2 perpA = new FVector2(-axA.Y, axA.X);

            FVector2 d = deltaCenter + dpB - dpA + rB - rA;
            FP translation = FMath.Dot(axA, d);

            FP a1 = FMath.Cross(d + rA, axA);
            FP a2 = FMath.Cross(rB, axA);
            FP s1 = FMath.Cross(d + rA, perpA);
            FP s2 = FMath.Cross(rB, perpA);

            FP vAx = simA == BodyStateSoA.NullSimIndex ? FP.Zero : FP.FromRaw(st.VelocityX[simA]);
            FP vAy = simA == BodyStateSoA.NullSimIndex ? FP.Zero : FP.FromRaw(st.VelocityY[simA]);
            FP wA = simA == BodyStateSoA.NullSimIndex ? FP.Zero : FP.FromRaw(st.AngularVelocity[simA]);
            FP vBx = simB == BodyStateSoA.NullSimIndex ? FP.Zero : FP.FromRaw(st.VelocityX[simB]);
            FP vBy = simB == BodyStateSoA.NullSimIndex ? FP.Zero : FP.FromRaw(st.VelocityY[simB]);
            FP wB = simB == BodyStateSoA.NullSimIndex ? FP.Zero : FP.FromRaw(st.AngularVelocity[simB]);

            FP springI = FP.FromRaw(((long*)pool->GetArrayRaw(PrismaticJointColumns.SpringImpulse))[pl]);
            FP motorI = FP.FromRaw(((long*)pool->GetArrayRaw(PrismaticJointColumns.MotorImpulse))[pl]);
            FP lowerI = FP.FromRaw(((long*)pool->GetArrayRaw(PrismaticJointColumns.LowerImpulse))[pl]);
            FP upperI = FP.FromRaw(((long*)pool->GetArrayRaw(PrismaticJointColumns.UpperImpulse))[pl]);
            FP impX = FP.FromRaw(((long*)pool->GetArrayRaw(PrismaticJointColumns.ImpulseX))[pl]);
            FP impY = FP.FromRaw(((long*)pool->GetArrayRaw(PrismaticJointColumns.ImpulseY))[pl]);

            FP springSoftBias = FP.FromRaw(((long*)pool->GetArrayRaw(PrismaticJointColumns.SpringSoftBias))[pl]);
            FP springSoftMass = FP.FromRaw(((long*)pool->GetArrayRaw(PrismaticJointColumns.SpringSoftMassScale))[pl]);
            FP springSoftImpulseS = FP.FromRaw(((long*)pool->GetArrayRaw(PrismaticJointColumns.SpringSoftImpulseScale))[pl]);

            // ① 轴向弹簧
            if (enableSpring && hz.RawValue != 0)
            {
                FP C = translation;
                FP bias = springSoftBias * C;
                FP Cdot = FMath.Dot(axA, new FVector2(vBx - vAx, vBy - vAy)) + a2 * wB - a1 * wA;
                FP imp = -springSoftMass * axialMass * (Cdot + bias) - springSoftImpulseS * springI;
                springI += imp;
                FVector2 P = axA * imp;
                FP la = imp * a1;
                FP lb = imp * a2;
                vAx -= invMassA * P.X;
                vAy -= invMassA * P.Y;
                wA -= invIA * la;
                vBx += invMassB * P.X;
                vBy += invMassB * P.Y;
                wB += invIB * lb;
            }

            // ② 轴向马达
            if (enableMotor)
            {
                FP motorSpeed = FP.FromRaw(((long*)pool->GetArrayRaw(PrismaticJointColumns.MotorSpeed))[pl]);
                FP maxForce = FP.FromRaw(((long*)pool->GetArrayRaw(PrismaticJointColumns.MaxMotorForce))[pl]);
                FP Cdot = FMath.Dot(axA, new FVector2(vBx - vAx, vBy - vAy)) + a2 * wB - a1 * wA;
                FP imp = axialMass * (motorSpeed - Cdot);
                FP maxImp = maxForce * ctx.H;
                FP newMotor = FP.Max(-maxImp, FP.Min(maxImp, motorI + imp));
                imp = newMotor - motorI;
                motorI = newMotor;
                FVector2 P = axA * imp;
                FP la = imp * a1;
                FP lb = imp * a2;
                vAx -= invMassA * P.X;
                vAy -= invMassA * P.Y;
                wA -= invIA * la;
                vBx += invMassB * P.X;
                vBy += invMassB * P.Y;
                wB += invIB * lb;
            }

            FP invH = ctx.InvH;
            FP lowerTrans = FP.FromRaw(((long*)pool->GetArrayRaw(PrismaticJointColumns.LowerTranslation))[pl]);
            FP upperTrans = FP.FromRaw(((long*)pool->GetArrayRaw(PrismaticJointColumns.UpperTranslation))[pl]);

            // ③ 轴向极限：下限
            if (enableLimit)
            {
                FP Clo = translation - lowerTrans;
                FP bias = FP.Zero;
                FP massScale = FP.One;
                FP impulseScale = FP.Zero;
                if (Clo > FP.Zero)
                    bias = Clo * invH;
                else if (useBias)
                {
                    bias = ctx.JointSoftness.BiasRate * Clo;
                    massScale = ctx.JointSoftness.MassScale;
                    impulseScale = ctx.JointSoftness.ImpulseScale;
                }

                FP CdotLo = FMath.Dot(axA, new FVector2(vBx - vAx, vBy - vAy)) + a2 * wB - a1 * wA;
                FP impLo = -massScale * axialMass * (CdotLo + bias) - impulseScale * lowerI;
                FP newLower = FP.Max(FP.Zero, lowerI + impLo);
                impLo = newLower - lowerI;
                lowerI = newLower;

                FVector2 P = axA * impLo;
                FP la = impLo * a1;
                FP lb = impLo * a2;
                vAx -= invMassA * P.X;
                vAy -= invMassA * P.Y;
                wA -= invIA * la;
                vBx += invMassB * P.X;
                vBy += invMassB * P.Y;
                wB += invIB * lb;
            }

            // ③ 轴向极限：上限（相对速度与施力方向与下限镜像）
            if (enableLimit)
            {
                FP Chi = upperTrans - translation;
                FP bias = FP.Zero;
                FP massScale = FP.One;
                FP impulseScale = FP.Zero;
                if (Chi > FP.Zero)
                    bias = Chi * invH;
                else if (useBias)
                {
                    bias = ctx.JointSoftness.BiasRate * Chi;
                    massScale = ctx.JointSoftness.MassScale;
                    impulseScale = ctx.JointSoftness.ImpulseScale;
                }

                FP CdotHi = FMath.Dot(axA, new FVector2(vAx - vBx, vAy - vBy)) + a1 * wA - a2 * wB;
                FP impHi = -massScale * axialMass * (CdotHi + bias) - impulseScale * upperI;
                FP newUpper = FP.Max(FP.Zero, upperI + impHi);
                impHi = newUpper - upperI;
                upperI = newUpper;

                FVector2 P = axA * impHi;
                FP la = impHi * a1;
                FP lb = impHi * a2;
                vAx += invMassA * P.X;
                vAy += invMassA * P.Y;
                wA += invIA * la;
                vBx -= invMassB * P.X;
                vBy -= invMassB * P.Y;
                wB -= invIB * lb;
            }

            // ④ 横向 + 角 2×2
            FP CdotX = FMath.Dot(perpA, new FVector2(vBx - vAx, vBy - vAy)) + s2 * wB - s1 * wA;
            FP CdotY = wB - wA;

            FP biasX = FP.Zero;
            FP biasY = FP.Zero;
            FP massScale22 = FP.One;
            FP impulseScale22 = FP.Zero;
            if (useBias)
            {
                FP perpSep = FMath.Dot(perpA, d);
                FP angSep = FMath.RelativeAngle(dqB, dqA) + deltaAngle;
                biasX = ctx.JointSoftness.BiasRate * perpSep;
                biasY = ctx.JointSoftness.BiasRate * angSep;
                massScale22 = ctx.JointSoftness.MassScale;
                impulseScale22 = ctx.JointSoftness.ImpulseScale;
            }

            FP k11 = invMassA + invMassB + invIA * s1 * s1 + invIB * s2 * s2;
            FP k12 = invIA * s1 + invIB * s2;
            FP k22 = invIA + invIB;
            if (FP.Abs(k22) < FP.FromFloat(1e-20f))
                k22 = FP.One;

            FVector2 rhs = new FVector2(CdotX + biasX, CdotY + biasY);
            FVector2 bSol = Solve22(k11, k12, k22, rhs);
            FP dImpX = -massScale22 * bSol.X - impulseScale22 * impX;
            FP dImpY = -massScale22 * bSol.Y - impulseScale22 * impY;
            impX += dImpX;
            impY += dImpY;

            FVector2 P2 = perpA * dImpX;
            FP la2 = dImpX * s1 + dImpY;
            FP lb2 = dImpX * s2 + dImpY;
            vAx -= invMassA * P2.X;
            vAy -= invMassA * P2.Y;
            wA -= invIA * la2;
            vBx += invMassB * P2.X;
            vBy += invMassB * P2.Y;
            wB += invIB * lb2;

            if (simA != BodyStateSoA.NullSimIndex)
            {
                st.VelocityX[simA] = vAx.RawValue;
                st.VelocityY[simA] = vAy.RawValue;
                st.AngularVelocity[simA] = wA.RawValue;
            }
            if (simB != BodyStateSoA.NullSimIndex)
            {
                st.VelocityX[simB] = vBx.RawValue;
                st.VelocityY[simB] = vBy.RawValue;
                st.AngularVelocity[simB] = wB.RawValue;
            }

            ((long*)pool->GetArrayRaw(PrismaticJointColumns.SpringImpulse))[pl] = springI.RawValue;
            ((long*)pool->GetArrayRaw(PrismaticJointColumns.MotorImpulse))[pl] = motorI.RawValue;
            ((long*)pool->GetArrayRaw(PrismaticJointColumns.LowerImpulse))[pl] = lowerI.RawValue;
            ((long*)pool->GetArrayRaw(PrismaticJointColumns.UpperImpulse))[pl] = upperI.RawValue;
            ((long*)pool->GetArrayRaw(PrismaticJointColumns.ImpulseX))[pl] = impX.RawValue;
            ((long*)pool->GetArrayRaw(PrismaticJointColumns.ImpulseY))[pl] = impY.RawValue;
        }

        /// <summary>
        /// Weld 关节求解一步: 先角向标量 (Softness + 轴向质量), 再 2×2 耦合线约束 (K 矩阵 + <see cref="Solve22"/>)。
        /// <para>功能: 角向 C=RelativeAngle(ΔqB,ΔqA)+deltaAngle,Cdot=ωB−ωA; 线向 r 由 Prepare 锚点经 DeltaRotation 旋转,
        /// separation=deltaCenter+ΔpB−ΔpA+rB−rA, Cdot 为锚点线速度差; 冲量写入 ImpulseX/Y/A 并施加。</para>
        /// </summary>
        static void SolveWeld(ref ContactSolverContext ctx, SideStoreBlock* pool, int pl, in JointWorkItem item, int ea, int eb, bool useBias)
        {
            ref BodyStateSoA st = ref ctx.BodyStates;
            FVector2 anchorA = new FVector2(
                FP.FromRaw(((long*)pool->GetArrayRaw(WeldJointColumns.AnchorAX))[pl]),
                FP.FromRaw(((long*)pool->GetArrayRaw(WeldJointColumns.AnchorAY))[pl]));
            FVector2 anchorB = new FVector2(
                FP.FromRaw(((long*)pool->GetArrayRaw(WeldJointColumns.AnchorBX))[pl]),
                FP.FromRaw(((long*)pool->GetArrayRaw(WeldJointColumns.AnchorBY))[pl]));
            FVector2 deltaCenter = new FVector2(
                FP.FromRaw(((long*)pool->GetArrayRaw(WeldJointColumns.DeltaCenterX))[pl]),
                FP.FromRaw(((long*)pool->GetArrayRaw(WeldJointColumns.DeltaCenterY))[pl]));
            FP deltaAngle = FP.FromRaw(((long*)pool->GetArrayRaw(WeldJointColumns.DeltaAngle))[pl]);
            FP axialMass = FP.FromRaw(((long*)pool->GetArrayRaw(WeldJointColumns.AxialMass))[pl]);
            FP linearHz = FP.FromRaw(((long*)pool->GetArrayRaw(WeldJointColumns.LinearHertz))[pl]);
            FP angularHz = FP.FromRaw(((long*)pool->GetArrayRaw(WeldJointColumns.AngularHertz))[pl]);

            Rot dqA = new Rot(
                item.SimA == BodyStateSoA.NullSimIndex ? FP.One : FP.FromRaw(st.DeltaRotationC[item.SimA]),
                item.SimA == BodyStateSoA.NullSimIndex ? FP.Zero : FP.FromRaw(st.DeltaRotationS[item.SimA]));
            Rot dqB = new Rot(
                item.SimB == BodyStateSoA.NullSimIndex ? FP.One : FP.FromRaw(st.DeltaRotationC[item.SimB]),
                item.SimB == BodyStateSoA.NullSimIndex ? FP.Zero : FP.FromRaw(st.DeltaRotationS[item.SimB]));

            // ① 角约束
            FP angBiasRate = FP.Zero, angMassScale = FP.One, angImpulseScale = FP.Zero;
            if (useBias || angularHz.RawValue != 0)
            {
                angBiasRate = FP.FromRaw(((long*)pool->GetArrayRaw(WeldJointColumns.AngSoftBias))[pl]);
                angMassScale = FP.FromRaw(((long*)pool->GetArrayRaw(WeldJointColumns.AngSoftMassScale))[pl]);
                angImpulseScale = FP.FromRaw(((long*)pool->GetArrayRaw(WeldJointColumns.AngSoftImpulseScale))[pl]);
            }
            FP cAng = FMath.RelativeAngle(dqB, dqA) + deltaAngle;
            FP biasAng = (useBias || angularHz.RawValue != 0) ? angBiasRate * cAng : FP.Zero;

            FP wA = item.SimA == BodyStateSoA.NullSimIndex ? FP.Zero : FP.FromRaw(st.AngularVelocity[item.SimA]);
            FP wB = item.SimB == BodyStateSoA.NullSimIndex ? FP.Zero : FP.FromRaw(st.AngularVelocity[item.SimB]);
            FP cdotAng = wB - wA;
            FP oldAngImp = FP.FromRaw(((long*)pool->GetArrayRaw(WeldJointColumns.ImpulseA))[pl]);
            FP dAngImp = -angMassScale * axialMass * (cdotAng + biasAng) - angImpulseScale * oldAngImp;
            ((long*)pool->GetArrayRaw(WeldJointColumns.ImpulseA))[pl] = (oldAngImp + dAngImp).RawValue;
            ApplyAngularImpulsePair(ref ctx.BodyStates, in ctx.BodySims, item.SimA, item.SimB, dAngImp);

            // ② 2×2 线约束
            FVector2 rA = FMath.RotateVector(dqA, anchorA);
            FVector2 rB = FMath.RotateVector(dqB, anchorB);
            FVector2 dpA = item.SimA == BodyStateSoA.NullSimIndex ? FVector2.Zero : new FVector2(
                FP.FromRaw(st.DeltaPositionX[item.SimA]), FP.FromRaw(st.DeltaPositionY[item.SimA]));
            FVector2 dpB = item.SimB == BodyStateSoA.NullSimIndex ? FVector2.Zero : new FVector2(
                FP.FromRaw(st.DeltaPositionX[item.SimB]), FP.FromRaw(st.DeltaPositionY[item.SimB]));
            FVector2 separation = deltaCenter + (dpB - dpA) + rB - rA;

            FP linBiasRate = FP.Zero, linMassScale = FP.One, linImpulseScale = FP.Zero;
            if (useBias || linearHz.RawValue != 0)
            {
                linBiasRate = FP.FromRaw(((long*)pool->GetArrayRaw(WeldJointColumns.LinSoftBias))[pl]);
                linMassScale = FP.FromRaw(((long*)pool->GetArrayRaw(WeldJointColumns.LinSoftMassScale))[pl]);
                linImpulseScale = FP.FromRaw(((long*)pool->GetArrayRaw(WeldJointColumns.LinSoftImpulseScale))[pl]);
            }
            FVector2 biasLin = FVector2.Zero;
            if (useBias || linearHz.RawValue != 0)
                biasLin = new FVector2(linBiasRate * separation.X, linBiasRate * separation.Y);

            FP vAx = item.SimA == BodyStateSoA.NullSimIndex ? FP.Zero : FP.FromRaw(st.VelocityX[item.SimA]);
            FP vAy = item.SimA == BodyStateSoA.NullSimIndex ? FP.Zero : FP.FromRaw(st.VelocityY[item.SimA]);
            FP vBx = item.SimB == BodyStateSoA.NullSimIndex ? FP.Zero : FP.FromRaw(st.VelocityX[item.SimB]);
            FP vBy = item.SimB == BodyStateSoA.NullSimIndex ? FP.Zero : FP.FromRaw(st.VelocityY[item.SimB]);
            wA = item.SimA == BodyStateSoA.NullSimIndex ? FP.Zero : FP.FromRaw(st.AngularVelocity[item.SimA]);
            wB = item.SimB == BodyStateSoA.NullSimIndex ? FP.Zero : FP.FromRaw(st.AngularVelocity[item.SimB]);

            FVector2 cdotLin = new FVector2(
                (vBx + wB * (-rB.Y)) - (vAx + wA * (-rA.Y)),
                (vBy + wB * rB.X) - (vAy + wA * rA.X));

            FP invMassA = item.SimA == BodyStateSoA.NullSimIndex ? FP.Zero : FP.FromRaw(ctx.BodySims.InvMass[item.SimA]);
            FP invMassB = item.SimB == BodyStateSoA.NullSimIndex ? FP.Zero : FP.FromRaw(ctx.BodySims.InvMass[item.SimB]);
            FP invIA = item.SimA == BodyStateSoA.NullSimIndex ? FP.Zero : FP.FromRaw(ctx.BodySims.InvInertia[item.SimA]);
            FP invIB = item.SimB == BodyStateSoA.NullSimIndex ? FP.Zero : FP.FromRaw(ctx.BodySims.InvInertia[item.SimB]);

            FP k11 = invMassA + invMassB + invIA * rA.Y * rA.Y + invIB * rB.Y * rB.Y;
            FP k12 = -(invIA * rA.X * rA.Y + invIB * rB.X * rB.Y);
            FP k22 = invMassA + invMassB + invIA * rA.X * rA.X + invIB * rB.X * rB.X;

            FVector2 rhs = cdotLin + biasLin;
            FVector2 bSol = Solve22(k11, k12, k22, rhs);
            FVector2 oldLin = new FVector2(
                FP.FromRaw(((long*)pool->GetArrayRaw(WeldJointColumns.ImpulseX))[pl]),
                FP.FromRaw(((long*)pool->GetArrayRaw(WeldJointColumns.ImpulseY))[pl]));
            FVector2 dLin = -linMassScale * bSol - new FVector2(linImpulseScale * oldLin.X, linImpulseScale * oldLin.Y);
            FVector2 newLin = oldLin + dLin;
            ((long*)pool->GetArrayRaw(WeldJointColumns.ImpulseX))[pl] = newLin.X.RawValue;
            ((long*)pool->GetArrayRaw(WeldJointColumns.ImpulseY))[pl] = newLin.Y.RawValue;

            FVector2 waImp = CenterOfMass(ref ctx, item.SimA, ea) + rA;
            FVector2 wbImp = CenterOfMass(ref ctx, item.SimB, eb) + rB;
            ApplyImpulsePair(ref ctx, item.SimA, item.SimB, ea, eb, waImp, wbImp, dLin);
        }

        /// <summary>
        /// Wheel 关节单次 Gauss–Seidel 子迭代：按固定顺序堆叠四个标量约束（无相对转角锁）。
        /// </summary>
        /// <remarks>
        /// <para><b>与 V1 的根本差异</b>：不再对「相对姿态角」施加等式；两体可自由相对转动。
        /// 唯一与角速度相关的可控项是可选马达块（①），仅以 <c>Cdot = ωB − ωA − MotorSpeed</c> 为残差。</para>
        /// <para><b>TGS 几何</b>（与 Prismatic 轴向块一致）：从 Prepare 缓存读取质心系 <c>anchorK</c>、<c>axisPrep</c>、<c>deltaCenter</c>，
        /// 用当前子步累积的 <c>ΔpK</c>、<c>ΔqK</c> 更新
        /// <c>rK = R(ΔqK)·anchorK</c>，<c>axA = Normalize(R(ΔqA)·axisPrep)</c>，<c>perpA = (−axA.Y, axA.X)</c>，
        /// <c>d = deltaCenter + ΔpB − ΔpA + rB − rA</c>，轴向坐标 <c>translation = dot(axA, d)</c>。
        /// Jacobian 杠杆：<c>a1 = Cross(d+rA, axA)</c>、<c>a2 = Cross(rB, axA)</c>；垂直向 <c>s1 = Cross(d+rA, perpA)</c>、<c>s2 = Cross(rB, perpA)</c>。</para>
        /// <para><b>① 角马达</b>（若 <see cref="WheelJointColumns.EnableMotor"/>）：纯角标量；<c>imp = −motorMass·(ωB−ωA−MotorSpeed)</c>，
        /// <c>λ</c> 投影到 <c>[−MaxMotorTorque·h, +MaxMotorTorque·h]</c>；速度更新 <c>ωA −= invIA·Δλ</c>、<c>ωB += invIB·Δλ</c>。</para>
        /// <para><b>② 轴向弹簧</b>（若启用且 <c>Hertz.Raw≠0</c>）：位置项 <c>C = translation</c>；速度项
        /// <c>Cdot = dot(axA, vB−vA) + a2·ωB − a1·ωA</c>。
        /// 软阻尼与隐式冲量衰减使用 Prepare 写入的 <see cref="WheelJointColumns.SpringSoftBias"/> / MassScale / ImpulseScale；
        /// <b>不因 <paramref name="useBias"/> 关闭</b>（位置型 bias 仍来自 SpringSoftBias·C）。冲量沿 <c>+axA</c> 施加。</para>
        /// <para><b>③ 轴向极限</b>（若 <see cref="WheelJointColumns.EnableLimit"/>）：下限 <c>Clo = translation − Lower</c>，上限 <c>Chi = Upper − translation</c>。
        /// 当 <c>C&gt;0</c>（未压紧）时 <c>bias = C·InvH</c> 作分离猜测；当 <c>C≤0</c> 且 <paramref name="useBias"/> 时改用 <see cref="ContactSolverContext.JointSoftness"/>。
        /// 下限非负投影 <c>λ≥0</c>，冲量沿 <c>+axA</c>；上限 <c>Cdot</c> 取镜像（<c>vA−vB</c> 形式）且冲量沿 <c>−axA</c> 写入速度（与 <see cref="SolvePrismatic"/> 一致）。</para>
        /// <para><b>④ 垂直标量约束</b>（始终激活）：有效质量每步重算 <c>kPerp = Σ invM + invI·s²</c>，<c>invKPerp = 1/kPerp</c>（极小则 0）。
        /// <paramref name="useBias"/> 时对 <c>perpSep = dot(perpA, d)</c> 施加 <c>JointSoftness</c> 的 bias/质量/冲量缩放；否则刚性求解（MassScale=1, ImpulseScale=0, bias=0）。</para>
        /// <para>SoA：读 <c>FP.FromRaw(((long*)pool-&gt;GetArrayRaw(WheelJointColumns.列))[pl])</c>；写回 <c>.RawValue</c>。</para>
        /// </remarks>
        static void SolveWheel(ref ContactSolverContext ctx, SideStoreBlock* pool, int pl, in JointWorkItem item, int ea, int eb, bool useBias)
        {
            _ = ea;
            _ = eb;
            ref BodyStateSoA st = ref ctx.BodyStates;
            int simA = item.SimA;
            int simB = item.SimB;

            FVector2 anchorA = new FVector2(
                FP.FromRaw(((long*)pool->GetArrayRaw(WheelJointColumns.AnchorAX))[pl]),
                FP.FromRaw(((long*)pool->GetArrayRaw(WheelJointColumns.AnchorAY))[pl]));
            FVector2 anchorB = new FVector2(
                FP.FromRaw(((long*)pool->GetArrayRaw(WheelJointColumns.AnchorBX))[pl]),
                FP.FromRaw(((long*)pool->GetArrayRaw(WheelJointColumns.AnchorBY))[pl]));
            FVector2 deltaCenter = new FVector2(
                FP.FromRaw(((long*)pool->GetArrayRaw(WheelJointColumns.DeltaCenterX))[pl]),
                FP.FromRaw(((long*)pool->GetArrayRaw(WheelJointColumns.DeltaCenterY))[pl]));
            FVector2 axisPrep = new FVector2(
                FP.FromRaw(((long*)pool->GetArrayRaw(WheelJointColumns.AxisAX))[pl]),
                FP.FromRaw(((long*)pool->GetArrayRaw(WheelJointColumns.AxisAY))[pl]));
            FP axialMass = FP.FromRaw(((long*)pool->GetArrayRaw(WheelJointColumns.AxialMass))[pl]);
            FP motorMass = FP.FromRaw(((long*)pool->GetArrayRaw(WheelJointColumns.MotorMass))[pl]);

            bool enableSpring = ((long*)pool->GetArrayRaw(WheelJointColumns.EnableSpring))[pl] != 0;
            bool enableLimit = ((long*)pool->GetArrayRaw(WheelJointColumns.EnableLimit))[pl] != 0;
            bool enableMotor = ((long*)pool->GetArrayRaw(WheelJointColumns.EnableMotor))[pl] != 0;
            FP hz = FP.FromRaw(((long*)pool->GetArrayRaw(WheelJointColumns.Hertz))[pl]);

            FP invMassA = simA == BodyStateSoA.NullSimIndex ? FP.Zero : FP.FromRaw(ctx.BodySims.InvMass[simA]);
            FP invMassB = simB == BodyStateSoA.NullSimIndex ? FP.Zero : FP.FromRaw(ctx.BodySims.InvMass[simB]);
            FP invIA = simA == BodyStateSoA.NullSimIndex ? FP.Zero : FP.FromRaw(ctx.BodySims.InvInertia[simA]);
            FP invIB = simB == BodyStateSoA.NullSimIndex ? FP.Zero : FP.FromRaw(ctx.BodySims.InvInertia[simB]);

            Rot dqA = new Rot(
                simA == BodyStateSoA.NullSimIndex ? FP.One : FP.FromRaw(st.DeltaRotationC[simA]),
                simA == BodyStateSoA.NullSimIndex ? FP.Zero : FP.FromRaw(st.DeltaRotationS[simA]));
            Rot dqB = new Rot(
                simB == BodyStateSoA.NullSimIndex ? FP.One : FP.FromRaw(st.DeltaRotationC[simB]),
                simB == BodyStateSoA.NullSimIndex ? FP.Zero : FP.FromRaw(st.DeltaRotationS[simB]));

            FVector2 rA = FMath.RotateVector(dqA, anchorA);
            FVector2 rB = FMath.RotateVector(dqB, anchorB);
            FVector2 dpA = simA == BodyStateSoA.NullSimIndex ? FVector2.Zero : new FVector2(
                FP.FromRaw(st.DeltaPositionX[simA]), FP.FromRaw(st.DeltaPositionY[simA]));
            FVector2 dpB = simB == BodyStateSoA.NullSimIndex ? FVector2.Zero : new FVector2(
                FP.FromRaw(st.DeltaPositionX[simB]), FP.FromRaw(st.DeltaPositionY[simB]));

            FVector2 axA = FMath.RotateVector(dqA, axisPrep);
            axA = FVector2.Normalize(axA);
            if (axA.LengthSquared() < FP.FromFloat(1e-16f))
                axA = new FVector2(FP.Zero, FP.One);
            FVector2 perpA = new FVector2(-axA.Y, axA.X);

            FVector2 d = deltaCenter + dpB - dpA + rB - rA;
            FP translation = FMath.Dot(axA, d);

            FP a1 = FMath.Cross(d + rA, axA);
            FP a2 = FMath.Cross(rB, axA);
            FP s1 = FMath.Cross(d + rA, perpA);
            FP s2 = FMath.Cross(rB, perpA);

            FP vAx = simA == BodyStateSoA.NullSimIndex ? FP.Zero : FP.FromRaw(st.VelocityX[simA]);
            FP vAy = simA == BodyStateSoA.NullSimIndex ? FP.Zero : FP.FromRaw(st.VelocityY[simA]);
            FP wA = simA == BodyStateSoA.NullSimIndex ? FP.Zero : FP.FromRaw(st.AngularVelocity[simA]);
            FP vBx = simB == BodyStateSoA.NullSimIndex ? FP.Zero : FP.FromRaw(st.VelocityX[simB]);
            FP vBy = simB == BodyStateSoA.NullSimIndex ? FP.Zero : FP.FromRaw(st.VelocityY[simB]);
            FP wB = simB == BodyStateSoA.NullSimIndex ? FP.Zero : FP.FromRaw(st.AngularVelocity[simB]);

            FP springI = FP.FromRaw(((long*)pool->GetArrayRaw(WheelJointColumns.SpringImpulse))[pl]);
            FP lowerI = FP.FromRaw(((long*)pool->GetArrayRaw(WheelJointColumns.LowerImpulse))[pl]);
            FP upperI = FP.FromRaw(((long*)pool->GetArrayRaw(WheelJointColumns.UpperImpulse))[pl]);
            FP perpI = FP.FromRaw(((long*)pool->GetArrayRaw(WheelJointColumns.PerpImpulse))[pl]);
            FP motorI = FP.FromRaw(((long*)pool->GetArrayRaw(WheelJointColumns.MotorImpulse))[pl]);

            FP springSoftBias = FP.FromRaw(((long*)pool->GetArrayRaw(WheelJointColumns.SpringSoftBias))[pl]);
            FP springSoftMassScale = FP.FromRaw(((long*)pool->GetArrayRaw(WheelJointColumns.SpringSoftMassScale))[pl]);
            FP springSoftImpulseScale = FP.FromRaw(((long*)pool->GetArrayRaw(WheelJointColumns.SpringSoftImpulseScale))[pl]);

            FP eps = FP.FromFloat(1e-12f);

            // ① 旋转马达（相对角速度，无限位姿角通道）
            if (enableMotor)
            {
                FP motorSpeed = FP.FromRaw(((long*)pool->GetArrayRaw(WheelJointColumns.MotorSpeed))[pl]);
                FP maxTorque = FP.FromRaw(((long*)pool->GetArrayRaw(WheelJointColumns.MaxMotorTorque))[pl]);
                FP CdotMotor = wB - wA - motorSpeed;
                FP imp = -motorMass * CdotMotor;
                FP maxImp = maxTorque * ctx.H;
                FP newMotor = FMath.Clamp(motorI + imp, -maxImp, maxImp);
                FP dMotor = newMotor - motorI;
                motorI = newMotor;
                wA -= invIA * dMotor;
                wB += invIB * dMotor;
            }

            // ② 轴向弹簧（沿悬架轴，Hertz=0 则此块跳过）
            if (enableSpring && hz.RawValue != 0)
            {
                FP C = translation;
                FP bias = springSoftBias * C;
                FP Cdot = FMath.Dot(axA, new FVector2(vBx - vAx, vBy - vAy)) + a2 * wB - a1 * wA;
                FP imp = -springSoftMassScale * axialMass * (Cdot + bias) - springSoftImpulseScale * springI;
                springI += imp;
                FVector2 P = axA * imp;
                FP la = imp * a1;
                FP lb = imp * a2;
                vAx -= invMassA * P.X;
                vAy -= invMassA * P.Y;
                wA -= invIA * la;
                vBx += invMassB * P.X;
                vBy += invMassB * P.Y;
                wB += invIB * lb;
            }

            FP invH = ctx.InvH;
            FP lowerTrans = FP.FromRaw(((long*)pool->GetArrayRaw(WheelJointColumns.LowerTranslation))[pl]);
            FP upperTrans = FP.FromRaw(((long*)pool->GetArrayRaw(WheelJointColumns.UpperTranslation))[pl]);

            // ③ 轴向极限：下限
            if (enableLimit)
            {
                FP Clo = translation - lowerTrans;
                FP bias = FP.Zero;
                FP massScale = FP.One;
                FP impulseScale = FP.Zero;
                if (Clo > FP.Zero)
                    bias = Clo * invH;
                else if (useBias)
                {
                    bias = ctx.JointSoftness.BiasRate * Clo;
                    massScale = ctx.JointSoftness.MassScale;
                    impulseScale = ctx.JointSoftness.ImpulseScale;
                }

                FP CdotLo = FMath.Dot(axA, new FVector2(vBx - vAx, vBy - vAy)) + a2 * wB - a1 * wA;
                FP impLo = -massScale * axialMass * (CdotLo + bias) - impulseScale * lowerI;
                FP newLower = FP.Max(FP.Zero, lowerI + impLo);
                impLo = newLower - lowerI;
                lowerI = newLower;

                FVector2 P = axA * impLo;
                FP la = impLo * a1;
                FP lb = impLo * a2;
                vAx -= invMassA * P.X;
                vAy -= invMassA * P.Y;
                wA -= invIA * la;
                vBx += invMassB * P.X;
                vBy += invMassB * P.Y;
                wB += invIB * lb;
            }

            // ③ 轴向极限：上限
            if (enableLimit)
            {
                FP Chi = upperTrans - translation;
                FP bias = FP.Zero;
                FP massScale = FP.One;
                FP impulseScale = FP.Zero;
                if (Chi > FP.Zero)
                    bias = Chi * invH;
                else if (useBias)
                {
                    bias = ctx.JointSoftness.BiasRate * Chi;
                    massScale = ctx.JointSoftness.MassScale;
                    impulseScale = ctx.JointSoftness.ImpulseScale;
                }

                FP CdotHi = FMath.Dot(axA, new FVector2(vAx - vBx, vAy - vBy)) + a1 * wA - a2 * wB;
                FP impHi = -massScale * axialMass * (CdotHi + bias) - impulseScale * upperI;
                FP newUpper = FP.Max(FP.Zero, upperI + impHi);
                impHi = newUpper - upperI;
                upperI = newUpper;

                FVector2 P = axA * impHi;
                FP la = impHi * a1;
                FP lb = impHi * a2;
                vAx += invMassA * P.X;
                vAy += invMassA * P.Y;
                wA += invIA * la;
                vBx -= invMassB * P.X;
                vBy -= invMassB * P.Y;
                wB -= invIB * lb;
            }

            // ④ 垂直约束（标量，始终激活；无角锁定）
            FP perpSep = FMath.Dot(perpA, d);
            FP biasPerp = useBias ? ctx.JointSoftness.BiasRate * perpSep : FP.Zero;
            FP massScalePerp = useBias ? ctx.JointSoftness.MassScale : FP.One;
            FP impulseScalePerp = useBias ? ctx.JointSoftness.ImpulseScale : FP.Zero;
            FP CdotPerp = FMath.Dot(perpA, new FVector2(vBx - vAx, vBy - vAy)) + s2 * wB - s1 * wA;
            FP kPerp = invMassA + invMassB + invIA * s1 * s1 + invIB * s2 * s2;
            FP invKPerp = kPerp > eps ? FP.One / kPerp : FP.Zero;
            FP impPerp = -massScalePerp * invKPerp * (CdotPerp + biasPerp) - impulseScalePerp * perpI;
            perpI += impPerp;

            FVector2 Pp = perpA * impPerp;
            FP lap = impPerp * s1;
            FP lbp = impPerp * s2;
            vAx -= invMassA * Pp.X;
            vAy -= invMassA * Pp.Y;
            wA -= invIA * lap;
            vBx += invMassB * Pp.X;
            vBy += invMassB * Pp.Y;
            wB += invIB * lbp;

            if (simA != BodyStateSoA.NullSimIndex)
            {
                st.VelocityX[simA] = vAx.RawValue;
                st.VelocityY[simA] = vAy.RawValue;
                st.AngularVelocity[simA] = wA.RawValue;
            }
            if (simB != BodyStateSoA.NullSimIndex)
            {
                st.VelocityX[simB] = vBx.RawValue;
                st.VelocityY[simB] = vBy.RawValue;
                st.AngularVelocity[simB] = wB.RawValue;
            }

            ((long*)pool->GetArrayRaw(WheelJointColumns.SpringImpulse))[pl] = springI.RawValue;
            ((long*)pool->GetArrayRaw(WheelJointColumns.LowerImpulse))[pl] = lowerI.RawValue;
            ((long*)pool->GetArrayRaw(WheelJointColumns.UpperImpulse))[pl] = upperI.RawValue;
            ((long*)pool->GetArrayRaw(WheelJointColumns.PerpImpulse))[pl] = perpI.RawValue;
            ((long*)pool->GetArrayRaw(WheelJointColumns.MotorImpulse))[pl] = motorI.RawValue;
        }

        /// <summary>
        /// Motor 关节单次 GS 迭代：① 相对角误差 + <c>ωB−ωA</c> 的扭矩限幅冲量；② 线质心误差 + 相对线速度的力限幅冲量。
        /// </summary>
        /// <remarks>
        /// <para>偏置：<c>bias = useBias ? InvH·CorrectionFactor·分离项 : 0</c>，分离项分别取 Prepare 缓存角/线误差叠加 TGS 线位移差。</para>
        /// <para>线方程：<c>rhs = Cdot + bias</c>，<c>Δλ = −M·rhs</c>（M 为 Prepare 写的 2×2 逆质量块），累积后按 <c>MaxForce·h</c> 圆域投影。</para>
        /// <para>SoA：冲量写入 <see cref="MotorJointColumns.AngularImpulse"/>、<see cref="MotorJointColumns.LinearImpulseX"/>/<see cref="MotorJointColumns.LinearImpulseY"/>。</para>
        /// </remarks>
        static void SolveMotor(ref ContactSolverContext ctx, SideStoreBlock* pool, int pl, in JointWorkItem item, bool useBias)
        {
            ref BodyStateSoA st = ref ctx.BodyStates;
            ref readonly BodySimSoA bsim = ref ctx.BodySims;
            int simA = item.SimA;
            int simB = item.SimB;

            FP correction = FP.FromRaw(((long*)pool->GetArrayRaw(MotorJointColumns.CorrectionFactor))[pl]);
            FP maxForce = FP.FromRaw(((long*)pool->GetArrayRaw(MotorJointColumns.MaxForce))[pl]);
            FP maxTorque = FP.FromRaw(((long*)pool->GetArrayRaw(MotorJointColumns.MaxTorque))[pl]);

            FP deltaAngle = FP.FromRaw(((long*)pool->GetArrayRaw(MotorJointColumns.DeltaAngle))[pl]);
            FVector2 deltaCenter = new FVector2(
                FP.FromRaw(((long*)pool->GetArrayRaw(MotorJointColumns.DeltaCenterX))[pl]),
                FP.FromRaw(((long*)pool->GetArrayRaw(MotorJointColumns.DeltaCenterY))[pl]));
            FP angularMass = FP.FromRaw(((long*)pool->GetArrayRaw(MotorJointColumns.AngularMass))[pl]);
            FP lXX = FP.FromRaw(((long*)pool->GetArrayRaw(MotorJointColumns.LinearMassXX))[pl]);
            FP lXY = FP.FromRaw(((long*)pool->GetArrayRaw(MotorJointColumns.LinearMassXY))[pl]);
            FP lYY = FP.FromRaw(((long*)pool->GetArrayRaw(MotorJointColumns.LinearMassYY))[pl]);

            FP invMassA = simA == BodyStateSoA.NullSimIndex ? FP.Zero : FP.FromRaw(bsim.InvMass[simA]);
            FP invMassB = simB == BodyStateSoA.NullSimIndex ? FP.Zero : FP.FromRaw(bsim.InvMass[simB]);

            FP wA = simA == BodyStateSoA.NullSimIndex ? FP.Zero : FP.FromRaw(st.AngularVelocity[simA]);
            FP wB = simB == BodyStateSoA.NullSimIndex ? FP.Zero : FP.FromRaw(st.AngularVelocity[simB]);
            FP vAx = simA == BodyStateSoA.NullSimIndex ? FP.Zero : FP.FromRaw(st.VelocityX[simA]);
            FP vAy = simA == BodyStateSoA.NullSimIndex ? FP.Zero : FP.FromRaw(st.VelocityY[simA]);
            FP vBx = simB == BodyStateSoA.NullSimIndex ? FP.Zero : FP.FromRaw(st.VelocityX[simB]);
            FP vBy = simB == BodyStateSoA.NullSimIndex ? FP.Zero : FP.FromRaw(st.VelocityY[simB]);

            FP angSep = deltaAngle;
            FP angBias = useBias ? ctx.InvH * correction * angSep : FP.Zero;
            FP CdotAng = wB - wA;
            FP impAng = -angularMass * (CdotAng + angBias);
            FP angOld = FP.FromRaw(((long*)pool->GetArrayRaw(MotorJointColumns.AngularImpulse))[pl]);
            FP maxAngImp = maxTorque * ctx.H;
            FP newAng = FMath.Clamp(angOld + impAng, -maxAngImp, maxAngImp);
            impAng = newAng - angOld;
            ((long*)pool->GetArrayRaw(MotorJointColumns.AngularImpulse))[pl] = newAng.RawValue;
            ApplyAngularImpulsePair(ref st, in bsim, simA, simB, impAng);

            FP dpAx = simA == BodyStateSoA.NullSimIndex ? FP.Zero : FP.FromRaw(st.DeltaPositionX[simA]);
            FP dpAy = simA == BodyStateSoA.NullSimIndex ? FP.Zero : FP.FromRaw(st.DeltaPositionY[simA]);
            FP dpBx = simB == BodyStateSoA.NullSimIndex ? FP.Zero : FP.FromRaw(st.DeltaPositionX[simB]);
            FP dpBy = simB == BodyStateSoA.NullSimIndex ? FP.Zero : FP.FromRaw(st.DeltaPositionY[simB]);

            FP linSepX = deltaCenter.X + dpBx - dpAx;
            FP linSepY = deltaCenter.Y + dpBy - dpAy;
            FP linBiasX = useBias ? ctx.InvH * correction * linSepX : FP.Zero;
            FP linBiasY = useBias ? ctx.InvH * correction * linSepY : FP.Zero;

            vAx = simA == BodyStateSoA.NullSimIndex ? FP.Zero : FP.FromRaw(st.VelocityX[simA]);
            vAy = simA == BodyStateSoA.NullSimIndex ? FP.Zero : FP.FromRaw(st.VelocityY[simA]);
            vBx = simB == BodyStateSoA.NullSimIndex ? FP.Zero : FP.FromRaw(st.VelocityX[simB]);
            vBy = simB == BodyStateSoA.NullSimIndex ? FP.Zero : FP.FromRaw(st.VelocityY[simB]);

            FP CdotX = vBx - vAx;
            FP CdotY = vBy - vAy;
            FP rhsX = CdotX + linBiasX;
            FP rhsY = CdotY + linBiasY;
            FP impX = -(lXX * rhsX + lXY * rhsY);
            FP impY = -(lXY * rhsX + lYY * rhsY);

            FP linIxOld = FP.FromRaw(((long*)pool->GetArrayRaw(MotorJointColumns.LinearImpulseX))[pl]);
            FP linIyOld = FP.FromRaw(((long*)pool->GetArrayRaw(MotorJointColumns.LinearImpulseY))[pl]);
            FP newX = linIxOld + impX;
            FP newY = linIyOld + impY;
            FP maxLinImp = maxForce * ctx.H;
            FP lenSq = newX * newX + newY * newY;
            FP maxSq = maxLinImp * maxLinImp;
            if (lenSq > maxSq && lenSq > FP.Zero)
            {
                FP scale = maxLinImp / FP.Sqrt(lenSq);
                newX *= scale;
                newY *= scale;
            }
            impX = newX - linIxOld;
            impY = newY - linIyOld;
            ((long*)pool->GetArrayRaw(MotorJointColumns.LinearImpulseX))[pl] = newX.RawValue;
            ((long*)pool->GetArrayRaw(MotorJointColumns.LinearImpulseY))[pl] = newY.RawValue;

            if (simA != BodyStateSoA.NullSimIndex)
            {
                st.VelocityX[simA] -= (invMassA * impX).RawValue;
                st.VelocityY[simA] -= (invMassA * impY).RawValue;
            }
            if (simB != BodyStateSoA.NullSimIndex)
            {
                st.VelocityX[simB] += (invMassB * impX).RawValue;
                st.VelocityY[simB] += (invMassB * impY).RawValue;
            }
        }

        /// <summary>
        /// Mouse 关节单次 GS：① Softness 角阻尼（目标 <c>ω→0</c>）；② 锚点线速度 + 隐式弹簧偏置，力按 <c>MaxForce·h</c> 截断。
        /// </summary>
        /// <remarks>
        /// <para>不使用 <c>useBias</c> 形参：线性/角向均始终经由 Prepare 写入的 Softness 三元组求解。</para>
        /// <para>几何：与 WarmStart 相同，将 <see cref="MouseJointColumns.AnchorBX"/> 用 <see cref="BodyStateSoA.DeltaRotationC"/>/<c>S</c> 旋转得当前子步 rB。</para>
        /// </remarks>
        /// <param name="eb">B 实体下标（与其它 Solve* 签名对齐；当前实现仅从 <paramref name="item"/>.SimB 读取速度）。</param>
        static void SolveMouse(ref ContactSolverContext ctx, SideStoreBlock* pool, int pl, in JointWorkItem item, int eb)
        {
            _ = eb;
            ref BodyStateSoA st = ref ctx.BodyStates;
            ref readonly BodySimSoA bsim = ref ctx.BodySims;
            int simB = item.SimB;
            if (simB == BodyStateSoA.NullSimIndex)
                return;

            FP invMassB = FP.FromRaw(bsim.InvMass[simB]);
            FP invIB = FP.FromRaw(bsim.InvInertia[simB]);

            FVector2 anchorBPrep = new FVector2(
                FP.FromRaw(((long*)pool->GetArrayRaw(MouseJointColumns.AnchorBX))[pl]),
                FP.FromRaw(((long*)pool->GetArrayRaw(MouseJointColumns.AnchorBY))[pl]));
            FVector2 deltaCenter = new FVector2(
                FP.FromRaw(((long*)pool->GetArrayRaw(MouseJointColumns.DeltaCenterX))[pl]),
                FP.FromRaw(((long*)pool->GetArrayRaw(MouseJointColumns.DeltaCenterY))[pl]));
            FP lXX = FP.FromRaw(((long*)pool->GetArrayRaw(MouseJointColumns.LinearMassXX))[pl]);
            FP lXY = FP.FromRaw(((long*)pool->GetArrayRaw(MouseJointColumns.LinearMassXY))[pl]);
            FP lYY = FP.FromRaw(((long*)pool->GetArrayRaw(MouseJointColumns.LinearMassYY))[pl]);

            FP linSoftBias = FP.FromRaw(((long*)pool->GetArrayRaw(MouseJointColumns.LinSoftBias))[pl]);
            FP linSoftMassScale = FP.FromRaw(((long*)pool->GetArrayRaw(MouseJointColumns.LinSoftMassScale))[pl]);
            FP linSoftImpulseScale = FP.FromRaw(((long*)pool->GetArrayRaw(MouseJointColumns.LinSoftImpulseScale))[pl]);
            FP angSoftMassScale = FP.FromRaw(((long*)pool->GetArrayRaw(MouseJointColumns.AngSoftMassScale))[pl]);
            FP angSoftImpulseScale = FP.FromRaw(((long*)pool->GetArrayRaw(MouseJointColumns.AngSoftImpulseScale))[pl]);

            FP dcB = FP.FromRaw(st.DeltaRotationC[simB]);
            FP dsB = FP.FromRaw(st.DeltaRotationS[simB]);
            FP rBx = dcB * anchorBPrep.X - dsB * anchorBPrep.Y;
            FP rBy = dsB * anchorBPrep.X + dcB * anchorBPrep.Y;

            FP vBx = FP.FromRaw(st.VelocityX[simB]);
            FP vBy = FP.FromRaw(st.VelocityY[simB]);
            FP wB = FP.FromRaw(st.AngularVelocity[simB]);

            FP eps = FP.FromFloat(1e-12f);
            FP angMass = invIB > eps ? FP.One / invIB : FP.Zero;
            FP angImpOld = FP.FromRaw(((long*)pool->GetArrayRaw(MouseJointColumns.AngularImpulse))[pl]);
            FP impAng = -angMass * wB;
            impAng = angSoftMassScale * impAng - angSoftImpulseScale * angImpOld;
            ((long*)pool->GetArrayRaw(MouseJointColumns.AngularImpulse))[pl] = (angImpOld + impAng).RawValue;
            wB += invIB * impAng;

            FP dpBx = FP.FromRaw(st.DeltaPositionX[simB]);
            FP dpBy = FP.FromRaw(st.DeltaPositionY[simB]);
            FP sepX = deltaCenter.X + dpBx + rBx;
            FP sepY = deltaCenter.Y + dpBy + rBy;
            FP biasX = linSoftBias * sepX;
            FP biasY = linSoftBias * sepY;

            FP CdotX = vBx - wB * rBy;
            FP CdotY = vBy + wB * rBx;

            FP rhsX = CdotX + biasX;
            FP rhsY = CdotY + biasY;
            FP bX = lXX * rhsX + lXY * rhsY;
            FP bY = lXY * rhsX + lYY * rhsY;

            FP linIxOld = FP.FromRaw(((long*)pool->GetArrayRaw(MouseJointColumns.ImpulseX))[pl]);
            FP linIyOld = FP.FromRaw(((long*)pool->GetArrayRaw(MouseJointColumns.ImpulseY))[pl]);
            FP impX = -linSoftMassScale * bX - linSoftImpulseScale * linIxOld;
            FP impY = -linSoftMassScale * bY - linSoftImpulseScale * linIyOld;

            FP maxForce = FP.FromRaw(((long*)pool->GetArrayRaw(MouseJointColumns.MaxForce))[pl]);
            FP maxImp = maxForce * ctx.H;
            FP newX = linIxOld + impX;
            FP newY = linIyOld + impY;
            FP lenSq = newX * newX + newY * newY;
            FP maxSq = maxImp * maxImp;
            if (lenSq > maxSq && lenSq > FP.Zero)
            {
                FP scale = maxImp / FP.Sqrt(lenSq);
                newX *= scale;
                newY *= scale;
            }
            impX = newX - linIxOld;
            impY = newY - linIyOld;
            ((long*)pool->GetArrayRaw(MouseJointColumns.ImpulseX))[pl] = newX.RawValue;
            ((long*)pool->GetArrayRaw(MouseJointColumns.ImpulseY))[pl] = newY.RawValue;

            vBx += invMassB * impX;
            vBy += invMassB * impY;
            wB += invIB * (rBx * impY - rBy * impX);

            st.VelocityX[simB] = vBx.RawValue;
            st.VelocityY[simB] = vBy.RawValue;
            st.AngularVelocity[simB] = wB.RawValue;
        }
    }
}
