// ═══════════════════════════════════════════════════════════════════════════════
// ContactSolverFunc.cs
// 计划归属: impl-m03b — M03B TGS 子步求解 + 图着色
// 计划文件: .cursor/plans/ecs_physics_full_v1_3c2cbe30.plan.md
// 对应文档: Docs/Modules/M03/TGSStepLoop.md §ContactSolverFunc
// 功能概述: 接触约束求解器的 5 阶段静态函数:
//          1. Prepare      — 从 ContactStore gather 数据, pack 到 FPW4/标量, 缓存 RelativeVelocity
//          2. WarmStart    — 施加上帧缓存冲量 (仅首子步)
//          3. Solve        — TGS 偏置/无偏置迭代 (法向+切向), SIMD 4-lane
//          4. Restitution  — 弹性恢复 (|relVel|>threshold 时施加)
//          5. Store        — 将最终冲量写回 ContactStore (下帧 WarmStart 用)
//          SIMD 路径 (ContactConstraintFPW4) + 标量 Overflow 路径 (ContactConstraint)。
//          所有函数为 static, 接收 ContactSolverContext in ref, 无状态。
//          参考移植: FixedBox2DV3/Dynamics/ContactSolver.cs (Box2D v3 FPW4 端口)。
// ═══════════════════════════════════════════════════════════════════════════════

using System.Runtime.CompilerServices;
using Unity.Burst;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Mathematics;

namespace CustomECS.Physics
{
    /// <summary>
    /// 接触约束求解器核心函数 (全部 static, 无状态)。
    /// <para>所有函数接收 <see cref="ContactSolverContext"/> (by in ref) 提供数据源。</para>
    /// <para>SIMD 路径: 操作 <see cref="ContactConstraintFPW4"/> (4-lane FPW4);
    /// Overflow 路径: 操作 <see cref="ContactConstraint"/> (标量)。</para>
    /// <para>调用者: TGS 子步循环 per-color Job / inline 调用。</para>
    /// </summary>
    [BurstCompile]
    public static unsafe class ContactSolverFunc
    {
        // ════════════════════════════════════════════════════════════════════
        //  SIMD 辅助 (内联, Burst 零开销)
        // ════════════════════════════════════════════════════════════════════

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        static FPW4 ZeroW() => FPW4.Zero;

        /// <summary>标量广播到 4 lane。</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        static FPW4 SplatW(FP scalar) => FPW4.Broadcast(scalar);

        /// <summary>a + b * c (fused multiply-add)。Joint SIMD 内核共用。</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal static FPW4 MulAddW(FPW4 a, FPW4 b, FPW4 c) => FPW4.Add(a, FPW4.Mul(b, c));

        /// <summary>a - b * c (fused multiply-sub)。Joint SIMD 内核共用。</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal static FPW4 MulSubW(FPW4 a, FPW4 b, FPW4 c) => FPW4.Sub(a, FPW4.Mul(b, c));

        /// <summary>2D cross product (a.x*b.y - a.y*b.x)。Joint SIMD 内核共用。</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal static FPW4 CrossW(FVec2W4 a, FVec2W4 b) => FVec2W4.Cross(a, b);

        /// <summary>2D dot product。</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        static FPW4 DotW(FVec2W4 a, FVec2W4 b) => FVec2W4.Dot(a, b);

        /// <summary>旋转向量 (Rot * Vec2)。</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        static FVec2W4 RotateVectorW(FRotW4 q, FVec2W4 v) => FRotW4.RotateVector(q, v);

        // ════════════════════════════════════════════════════════════════════
        //  Phase 1: Prepare — 从 ContactStore gather + pack 到 FPW4/标量
        //  功能: 读取 manifold/material, 计算锚点/有效质量/softness/relVel, 填充约束。
        //  调用时机: #05 ConstraintPrepareSystem, 每帧一次 (非每子步)。
        //  注意: ContactStore 目前为占位骨架。完整 Prepare 需要 ContactStore SoA 字段
        //        (Manifold/Friction/Restitution/BodyEntityIdx) 就绪后对接。
        //        此处实现全部计算逻辑, ContactStore 数据读取用 TODO 标记。
        // ════════════════════════════════════════════════════════════════════

        /// <summary>
        /// Prepare 单个 SIMD 约束块 (4 contacts → 1 FPW4)。
        /// <para>功能: 从 ContactStore 读取 4 个 contact 的 manifold + material, 计算:
        /// anchor (世界空间), normalMass, tangentMass, softness, 初始相对法向速度 (RelativeVelocity),
        /// 缓存 InvMass/InvInertia 到 FPW4 字段。单点碰撞第 2 接触点填零。</para>
        /// </summary>
        /// <param name="ctx">Per-island 求解器上下文</param>
        /// <param name="constraint">待填充的 FPW4 约束 (输出)</param>
        /// <param name="contactIds">4 个 contact slot ID (不足 4 时用 NullContactId 填充)</param>
        /// <param name="contacts">ContactStore 指针</param>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void PrepareContactFPW4(
            in ContactSolverContext ctx,
            ref ContactConstraintFPW4 constraint,
            int* contactIds,
            ContactStore* contacts)
        {
            // 逐 lane 标量收集, 然后打包到 SIMD 字段
            FP* invMassA     = stackalloc FP[4]; FP* invMassB     = stackalloc FP[4];
            FP* invIA        = stackalloc FP[4]; FP* invIB        = stackalloc FP[4];
            FP* normalX      = stackalloc FP[4]; FP* normalY      = stackalloc FP[4];
            FP* friction     = stackalloc FP[4]; FP* restitution  = stackalloc FP[4];
            FP* biasRate     = stackalloc FP[4]; FP* massScale    = stackalloc FP[4];
            FP* impulseScale = stackalloc FP[4];
            FP* ancA1X = stackalloc FP[4]; FP* ancA1Y = stackalloc FP[4];
            FP* ancB1X = stackalloc FP[4]; FP* ancB1Y = stackalloc FP[4];
            FP* baseSep1     = stackalloc FP[4]; FP* nMass1 = stackalloc FP[4]; FP* tMass1 = stackalloc FP[4];
            FP* nImp1        = stackalloc FP[4]; FP* tImp1  = stackalloc FP[4]; FP* maxNImp1 = stackalloc FP[4];
            FP* relVel1      = stackalloc FP[4];
            FP* ancA2X = stackalloc FP[4]; FP* ancA2Y = stackalloc FP[4];
            FP* ancB2X = stackalloc FP[4]; FP* ancB2Y = stackalloc FP[4];
            FP* baseSep2     = stackalloc FP[4]; FP* nMass2 = stackalloc FP[4]; FP* tMass2 = stackalloc FP[4];
            FP* nImp2        = stackalloc FP[4]; FP* tImp2  = stackalloc FP[4]; FP* maxNImp2 = stackalloc FP[4];
            FP* relVel2      = stackalloc FP[4];
            int* idxA        = stackalloc int[4]; int* idxB = stackalloc int[4];

            FP warmStartScale = ctx.EnableWarmStarting ? FP.One : FP.Zero;
            Softness contactSoftness = ctx.ContactSoftness;
            Softness staticSoftness = ctx.StaticSoftness;

            // SoA 指针提前获取 (循环内不变量)
            int* edgeBodies      = (int*)contacts->Block.GetArrayRaw(ContactFields.EdgeBodies);
            long* frictionArr    = (long*)contacts->Block.GetArrayRaw(ContactFields.Friction);
            long* restitutionArr = (long*)contacts->Block.GetArrayRaw(ContactFields.Restitution);

            for (int j = 0; j < 4; j++)
            {
                int cid = contactIds[j];
                if (cid < 0)
                {
                    idxA[j] = BodyStateSoA.NullSimIndex;
                    idxB[j] = BodyStateSoA.NullSimIndex;
                    invMassA[j] = invMassB[j] = invIA[j] = invIB[j] = FP.Zero;
                    normalX[j] = normalY[j] = friction[j] = restitution[j] = FP.Zero;
                    biasRate[j] = massScale[j] = impulseScale[j] = FP.Zero;
                    ancA1X[j] = ancA1Y[j] = ancB1X[j] = ancB1Y[j] = FP.Zero;
                    baseSep1[j] = nMass1[j] = tMass1[j] = nImp1[j] = tImp1[j] = maxNImp1[j] = relVel1[j] = FP.Zero;
                    ancA2X[j] = ancA2Y[j] = ancB2X[j] = ancB2Y[j] = FP.Zero;
                    baseSep2[j] = nMass2[j] = tMass2[j] = nImp2[j] = tImp2[j] = maxNImp2[j] = relVel2[j] = FP.Zero;
                    continue;
                }

                ref Manifold manifold = ref contacts->GetManifoldRef(cid);
                int pointCount = manifold.PointCount;

                // 从 ContactStore EdgeBodies SoA 读取 bodyA/B EntityIndex, 通过 EntityToSim 映射
                int entityA = edgeBodies[cid * 2 + 0];
                int entityB = edgeBodies[cid * 2 + 1];
                int simA = ctx.EntityToSim[entityA];
                int simB = ctx.EntityToSim[entityB];
                idxA[j] = simA;
                idxB[j] = simB;

                // 从 BodySimSoA 读取 invMass/invInertia (NullSimIndex=0 → 哨兵 body, InvMass=0)
                FP mA = FP.FromRaw(ctx.BodySims.InvMass[simA]);
                FP iA = FP.FromRaw(ctx.BodySims.InvInertia[simA]);
                FP mB = FP.FromRaw(ctx.BodySims.InvMass[simB]);
                FP iB = FP.FromRaw(ctx.BodySims.InvInertia[simB]);

                invMassA[j] = mA; invIA[j] = iA;
                invMassB[j] = mB; invIB[j] = iB;

                Softness soft = (simA == BodyStateSoA.NullSimIndex || simB == BodyStateSoA.NullSimIndex)
                    ? staticSoftness : contactSoftness;
                biasRate[j]     = soft.BiasRate;
                massScale[j]    = soft.MassScale;
                impulseScale[j] = soft.ImpulseScale;

                FVector2 normal = manifold.Normal;
                normalX[j] = normal.X;
                normalY[j] = normal.Y;
                friction[j]    = FP.FromRaw(frictionArr[cid]);
                restitution[j] = FP.FromRaw(restitutionArr[cid]);

                FVector2 tangent = new FVector2(normal.Y, -normal.X);

                // SimIndex=0 为哨兵 body (InvMass=0, 速度=0), 直接索引即安全
                FP vAx = FP.FromRaw(ctx.BodyStates.VelocityX[simA]);
                FP vAy = FP.FromRaw(ctx.BodyStates.VelocityY[simA]);
                FP wA  = FP.FromRaw(ctx.BodyStates.AngularVelocity[simA]);
                FP vBx = FP.FromRaw(ctx.BodyStates.VelocityX[simB]);
                FP vBy = FP.FromRaw(ctx.BodyStates.VelocityY[simB]);
                FP wB  = FP.FromRaw(ctx.BodyStates.AngularVelocity[simB]);

                // 接触点 1
                if (pointCount >= 1)
                {
                    ref ManifoldPoint mp = ref manifold.Points[0];
                    FVector2 rA = mp.AnchorA, rB = mp.AnchorB;
                    ancA1X[j] = rA.X; ancA1Y[j] = rA.Y;
                    ancB1X[j] = rB.X; ancB1Y[j] = rB.Y;
                    baseSep1[j] = mp.Separation - FMath.Dot(rB - rA, normal);
                    nImp1[j]    = warmStartScale * mp.NormalImpulse;
                    tImp1[j]    = warmStartScale * mp.TangentImpulse;
                    maxNImp1[j] = FP.Zero;

                    FP rnA = FMath.Cross(rA, normal); FP rnB = FMath.Cross(rB, normal);
                    FP kN = mA + mB + iA * rnA * rnA + iB * rnB * rnB;
                    nMass1[j] = kN > FP.Zero ? FP.One / kN : FP.Zero;

                    FP rtA = FMath.Cross(rA, tangent); FP rtB = FMath.Cross(rB, tangent);
                    FP kT = mA + mB + iA * rtA * rtA + iB * rtB * rtB;
                    tMass1[j] = kT > FP.Zero ? FP.One / kT : FP.Zero;

                    // 初始相对法向速度 = dot(normal, vrB - vrA)
                    // vrA = vA + cross(wA, rA) = (vAx - wA*rA.Y, vAy + wA*rA.X)
                    FP vrAx = vAx - wA * rA.Y; FP vrAy = vAy + wA * rA.X;
                    FP vrBx = vBx - wB * rB.Y; FP vrBy = vBy + wB * rB.X;
                    relVel1[j] = normal.X * (vrBx - vrAx) + normal.Y * (vrBy - vrAy);
                }
                else
                {
                    ancA1X[j] = ancA1Y[j] = ancB1X[j] = ancB1Y[j] = FP.Zero;
                    baseSep1[j] = nMass1[j] = tMass1[j] = nImp1[j] = tImp1[j] = maxNImp1[j] = relVel1[j] = FP.Zero;
                }

                // 接触点 2
                if (pointCount >= 2)
                {
                    ref ManifoldPoint mp = ref manifold.Points[1];
                    FVector2 rA = mp.AnchorA, rB = mp.AnchorB;
                    ancA2X[j] = rA.X; ancA2Y[j] = rA.Y;
                    ancB2X[j] = rB.X; ancB2Y[j] = rB.Y;
                    baseSep2[j] = mp.Separation - FMath.Dot(rB - rA, normal);
                    nImp2[j]    = warmStartScale * mp.NormalImpulse;
                    tImp2[j]    = warmStartScale * mp.TangentImpulse;
                    maxNImp2[j] = FP.Zero;

                    FP rnA = FMath.Cross(rA, normal); FP rnB = FMath.Cross(rB, normal);
                    FP kN = mA + mB + iA * rnA * rnA + iB * rnB * rnB;
                    nMass2[j] = kN > FP.Zero ? FP.One / kN : FP.Zero;

                    FP rtA = FMath.Cross(rA, tangent); FP rtB = FMath.Cross(rB, tangent);
                    FP kT = mA + mB + iA * rtA * rtA + iB * rtB * rtB;
                    tMass2[j] = kT > FP.Zero ? FP.One / kT : FP.Zero;

                    FP vrAx = vAx - wA * rA.Y; FP vrAy = vAy + wA * rA.X;
                    FP vrBx = vBx - wB * rB.Y; FP vrBy = vBy + wB * rB.X;
                    relVel2[j] = normal.X * (vrBx - vrAx) + normal.Y * (vrBy - vrAy);
                }
                else
                {
                    ancA2X[j] = ancA2Y[j] = ancB2X[j] = ancB2Y[j] = FP.Zero;
                    baseSep2[j] = nMass2[j] = tMass2[j] = nImp2[j] = tImp2[j] = maxNImp2[j] = relVel2[j] = FP.Zero;
                }
            }

            // 打包到 FPW4
            constraint.IndexA = new int4(idxA[0], idxA[1], idxA[2], idxA[3]);
            constraint.IndexB = new int4(idxB[0], idxB[1], idxB[2], idxB[3]);
            constraint.InvMassA = new FPW4(invMassA[0], invMassA[1], invMassA[2], invMassA[3]);
            constraint.InvMassB = new FPW4(invMassB[0], invMassB[1], invMassB[2], invMassB[3]);
            constraint.InvIA    = new FPW4(invIA[0], invIA[1], invIA[2], invIA[3]);
            constraint.InvIB    = new FPW4(invIB[0], invIB[1], invIB[2], invIB[3]);
            constraint.Normal   = new FVec2W4(
                new FPW4(normalX[0], normalX[1], normalX[2], normalX[3]),
                new FPW4(normalY[0], normalY[1], normalY[2], normalY[3]));
            constraint.Friction     = new FPW4(friction[0], friction[1], friction[2], friction[3]);
            constraint.BiasRate     = new FPW4(biasRate[0], biasRate[1], biasRate[2], biasRate[3]);
            constraint.MassScale    = new FPW4(massScale[0], massScale[1], massScale[2], massScale[3]);
            constraint.ImpulseScale = new FPW4(impulseScale[0], impulseScale[1], impulseScale[2], impulseScale[3]);
            constraint.AnchorA1     = new FVec2W4(new FPW4(ancA1X[0], ancA1X[1], ancA1X[2], ancA1X[3]),
                                                  new FPW4(ancA1Y[0], ancA1Y[1], ancA1Y[2], ancA1Y[3]));
            constraint.AnchorB1     = new FVec2W4(new FPW4(ancB1X[0], ancB1X[1], ancB1X[2], ancB1X[3]),
                                                  new FPW4(ancB1Y[0], ancB1Y[1], ancB1Y[2], ancB1Y[3]));
            constraint.BaseSeparation1  = new FPW4(baseSep1[0], baseSep1[1], baseSep1[2], baseSep1[3]);
            constraint.NormalMass1      = new FPW4(nMass1[0], nMass1[1], nMass1[2], nMass1[3]);
            constraint.TangentMass1     = new FPW4(tMass1[0], tMass1[1], tMass1[2], tMass1[3]);
            constraint.NormalImpulse1   = new FPW4(nImp1[0], nImp1[1], nImp1[2], nImp1[3]);
            constraint.TangentImpulse1  = new FPW4(tImp1[0], tImp1[1], tImp1[2], tImp1[3]);
            constraint.MaxNormalImpulse1= new FPW4(maxNImp1[0], maxNImp1[1], maxNImp1[2], maxNImp1[3]);
            constraint.AnchorA2     = new FVec2W4(new FPW4(ancA2X[0], ancA2X[1], ancA2X[2], ancA2X[3]),
                                                  new FPW4(ancA2Y[0], ancA2Y[1], ancA2Y[2], ancA2Y[3]));
            constraint.AnchorB2     = new FVec2W4(new FPW4(ancB2X[0], ancB2X[1], ancB2X[2], ancB2X[3]),
                                                  new FPW4(ancB2Y[0], ancB2Y[1], ancB2Y[2], ancB2Y[3]));
            constraint.BaseSeparation2  = new FPW4(baseSep2[0], baseSep2[1], baseSep2[2], baseSep2[3]);
            constraint.NormalMass2      = new FPW4(nMass2[0], nMass2[1], nMass2[2], nMass2[3]);
            constraint.TangentMass2     = new FPW4(tMass2[0], tMass2[1], tMass2[2], tMass2[3]);
            constraint.NormalImpulse2   = new FPW4(nImp2[0], nImp2[1], nImp2[2], nImp2[3]);
            constraint.TangentImpulse2  = new FPW4(tImp2[0], tImp2[1], tImp2[2], tImp2[3]);
            constraint.MaxNormalImpulse2= new FPW4(maxNImp2[0], maxNImp2[1], maxNImp2[2], maxNImp2[3]);
            constraint.Restitution      = new FPW4(restitution[0], restitution[1], restitution[2], restitution[3]);
            constraint.RelativeVelocity1= new FPW4(relVel1[0], relVel1[1], relVel1[2], relVel1[3]);
            constraint.RelativeVelocity2= new FPW4(relVel2[0], relVel2[1], relVel2[2], relVel2[3]);
        }

        /// <summary>
        /// Prepare overflow 标量约束 (单 contact → 1 ContactConstraint)。
        /// <para>功能: 与 PrepareContactFPW4 相同计算, 但写入标量字段。</para>
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void PrepareContactScalar(
            in ContactSolverContext ctx,
            ref ContactConstraint constraint,
            int contactId,
            ContactStore* contacts)
        {
            ref Manifold manifold = ref contacts->GetManifoldRef(contactId);
            int pointCount = manifold.PointCount;

            // 从 ContactStore EdgeBodies SoA 读取 bodyA/B EntityIndex, 通过 EntityToSim 映射
            int* edgeBodies = (int*)contacts->Block.GetArrayRaw(ContactFields.EdgeBodies);
            int entityA = edgeBodies[contactId * 2 + 0];
            int entityB = edgeBodies[contactId * 2 + 1];
            int simA = ctx.EntityToSim[entityA];
            int simB = ctx.EntityToSim[entityB];

            constraint.IndexA = simA;
            constraint.IndexB = simB;
            constraint.Normal = manifold.Normal;
            constraint.PointCount = pointCount;

            // 从 ContactStore 材质 SoA 字段读取混合摩擦/恢复系数
            long* frictionArr    = (long*)contacts->Block.GetArrayRaw(ContactFields.Friction);
            long* restitutionArr = (long*)contacts->Block.GetArrayRaw(ContactFields.Restitution);
            constraint.Friction    = FP.FromRaw(frictionArr[contactId]);
            constraint.Restitution = FP.FromRaw(restitutionArr[contactId]);

            // 从 BodySimSoA 读取 invMass/invInertia (NullSimIndex=0 → 哨兵 body, InvMass=0)
            FP mA = FP.FromRaw(ctx.BodySims.InvMass[simA]);
            FP iA = FP.FromRaw(ctx.BodySims.InvInertia[simA]);
            FP mB = FP.FromRaw(ctx.BodySims.InvMass[simB]);
            FP iB = FP.FromRaw(ctx.BodySims.InvInertia[simB]);

            constraint.InvMassA = mA; constraint.InvIA = iA;
            constraint.InvMassB = mB; constraint.InvIB = iB;
            constraint.Softness = (simA == BodyStateSoA.NullSimIndex || simB == BodyStateSoA.NullSimIndex)
                ? ctx.StaticSoftness : ctx.ContactSoftness;

            FP warmStartScale = ctx.EnableWarmStarting ? FP.One : FP.Zero;
            FVector2 normal = manifold.Normal;
            FVector2 tangent = new FVector2(normal.Y, -normal.X);

            // SimIndex=0 为哨兵 body (InvMass=0, 速度=0), 直接索引即安全
            FP vAx = FP.FromRaw(ctx.BodyStates.VelocityX[simA]);
            FP vAy = FP.FromRaw(ctx.BodyStates.VelocityY[simA]);
            FP wA  = FP.FromRaw(ctx.BodyStates.AngularVelocity[simA]);
            FP vBx = FP.FromRaw(ctx.BodyStates.VelocityX[simB]);
            FP vBy = FP.FromRaw(ctx.BodyStates.VelocityY[simB]);
            FP wB  = FP.FromRaw(ctx.BodyStates.AngularVelocity[simB]);

            // 接触点 0
            if (pointCount >= 1)
            {
                ref ManifoldPoint mp = ref manifold.Points[0];
                FVector2 rA = mp.AnchorA, rB = mp.AnchorB;
                constraint.AnchorA0 = rA; constraint.AnchorB0 = rB;
                constraint.BaseSeparation0 = mp.Separation - FMath.Dot(rB - rA, normal);
                constraint.NormalImpulse0  = warmStartScale * mp.NormalImpulse;
                constraint.TangentImpulse0 = warmStartScale * mp.TangentImpulse;
                constraint.MaxNormalImpulse0 = FP.Zero;

                FP rnA = FMath.Cross(rA, normal); FP rnB = FMath.Cross(rB, normal);
                FP kN = mA + mB + iA * rnA * rnA + iB * rnB * rnB;
                constraint.NormalMass0  = kN > FP.Zero ? FP.One / kN : FP.Zero;
                FP rtA = FMath.Cross(rA, tangent); FP rtB = FMath.Cross(rB, tangent);
                FP kT = mA + mB + iA * rtA * rtA + iB * rtB * rtB;
                constraint.TangentMass0 = kT > FP.Zero ? FP.One / kT : FP.Zero;

                FP vrAx = vAx - wA * rA.Y; FP vrAy = vAy + wA * rA.X;
                FP vrBx = vBx - wB * rB.Y; FP vrBy = vBy + wB * rB.X;
                constraint.RelativeVelocity0 = normal.X * (vrBx - vrAx) + normal.Y * (vrBy - vrAy);
            }

            // 接触点 1
            if (pointCount >= 2)
            {
                ref ManifoldPoint mp = ref manifold.Points[1];
                FVector2 rA = mp.AnchorA, rB = mp.AnchorB;
                constraint.AnchorA1 = rA; constraint.AnchorB1 = rB;
                constraint.BaseSeparation1 = mp.Separation - FMath.Dot(rB - rA, normal);
                constraint.NormalImpulse1  = warmStartScale * mp.NormalImpulse;
                constraint.TangentImpulse1 = warmStartScale * mp.TangentImpulse;
                constraint.MaxNormalImpulse1 = FP.Zero;

                FP rnA = FMath.Cross(rA, normal); FP rnB = FMath.Cross(rB, normal);
                FP kN = mA + mB + iA * rnA * rnA + iB * rnB * rnB;
                constraint.NormalMass1  = kN > FP.Zero ? FP.One / kN : FP.Zero;
                FP rtA = FMath.Cross(rA, tangent); FP rtB = FMath.Cross(rB, tangent);
                FP kT = mA + mB + iA * rtA * rtA + iB * rtB * rtB;
                constraint.TangentMass1 = kT > FP.Zero ? FP.One / kT : FP.Zero;

                FP vrAx = vAx - wA * rA.Y; FP vrAy = vAy + wA * rA.X;
                FP vrBx = vBx - wB * rB.Y; FP vrBy = vBy + wB * rB.X;
                constraint.RelativeVelocity1 = normal.X * (vrBx - vrAx) + normal.Y * (vrBy - vrAy);
            }
        }

        // ════════════════════════════════════════════════════════════════════
        //  Phase 2: WarmStart — 施加上帧缓存冲量 (仅首子步)
        //  功能: Gather body 速度 → 按法向/切向分解施加冲量 → Scatter
        // ════════════════════════════════════════════════════════════════════

        /// <summary>
        /// WarmStart SIMD 路径 — 对单个 FPW4 约束块施加缓存冲量。
        /// <para>功能: Gather 4 对 body 速度 → 合成 P = normalImp*normal + tangentImp*tangent →
        /// 施加到 body 速度 → Scatter。仅读写速度, 不读 delta (-57% 带宽)。</para>
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void WarmStartContactFPW4(in ContactSolverContext ctx, ref ContactConstraintFPW4 c)
        {
            BodyStateSoA bs = ctx.BodyStates;
            BodyVelocityFPW4 bA = GatherBodyVelocity(bs, c.IndexA);
            BodyVelocityFPW4 bB = GatherBodyVelocity(bs, c.IndexB);

            FPW4 tangentX = c.Normal.Y;
            FPW4 tangentY = FPW4.Neg(c.Normal.X);

            // 接触点 1
            {
                FVec2W4 rA = c.AnchorA1, rB = c.AnchorB1;
                FVec2W4 P = new FVec2W4(
                    FPW4.Add(FPW4.Mul(c.NormalImpulse1, c.Normal.X), FPW4.Mul(c.TangentImpulse1, tangentX)),
                    FPW4.Add(FPW4.Mul(c.NormalImpulse1, c.Normal.Y), FPW4.Mul(c.TangentImpulse1, tangentY)));
                bA.W = MulSubW(bA.W, c.InvIA, CrossW(rA, P));
                bA.V = FVec2W4.MulSub(bA.V, c.InvMassA, P);
                bB.W = MulAddW(bB.W, c.InvIB, CrossW(rB, P));
                bB.V = FVec2W4.MulAdd(bB.V, c.InvMassB, P);
            }

            // 接触点 2
            {
                FVec2W4 rA = c.AnchorA2, rB = c.AnchorB2;
                FVec2W4 P = new FVec2W4(
                    FPW4.Add(FPW4.Mul(c.NormalImpulse2, c.Normal.X), FPW4.Mul(c.TangentImpulse2, tangentX)),
                    FPW4.Add(FPW4.Mul(c.NormalImpulse2, c.Normal.Y), FPW4.Mul(c.TangentImpulse2, tangentY)));
                bA.W = MulSubW(bA.W, c.InvIA, CrossW(rA, P));
                bA.V = FVec2W4.MulSub(bA.V, c.InvMassA, P);
                bB.W = MulAddW(bB.W, c.InvIB, CrossW(rB, P));
                bB.V = FVec2W4.MulAdd(bB.V, c.InvMassB, P);
            }

            ScatterBodyVelocity(ref bs, c.IndexA, bA);
            ScatterBodyVelocity(ref bs, c.IndexB, bB);
        }

        /// <summary>
        /// WarmStart overflow 标量路径 — 对单个 ContactConstraint 施加缓存冲量。
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void WarmStartContactScalar(in ContactSolverContext ctx, ref ContactConstraint c)
        {
            BodyStateSoA bs = ctx.BodyStates;
            FP vAx = FP.FromRaw(bs.VelocityX[c.IndexA]), vAy = FP.FromRaw(bs.VelocityY[c.IndexA]);
            FP wA  = FP.FromRaw(bs.AngularVelocity[c.IndexA]);
            FP vBx = FP.FromRaw(bs.VelocityX[c.IndexB]), vBy = FP.FromRaw(bs.VelocityY[c.IndexB]);
            FP wB  = FP.FromRaw(bs.AngularVelocity[c.IndexB]);
            FP mA = c.InvMassA, iA = c.InvIA, mB = c.InvMassB, iB = c.InvIB;
            FVector2 normal = c.Normal;
            FVector2 tangent = new FVector2(normal.Y, -normal.X);

            // 接触点 0
            {
                FVector2 rA = c.AnchorA0, rB = c.AnchorB0;
                FP Px = c.NormalImpulse0 * normal.X + c.TangentImpulse0 * tangent.X;
                FP Py = c.NormalImpulse0 * normal.Y + c.TangentImpulse0 * tangent.Y;
                vAx -= mA * Px; vAy -= mA * Py; wA -= iA * FMath.Cross(rA, new FVector2(Px, Py));
                vBx += mB * Px; vBy += mB * Py; wB += iB * FMath.Cross(rB, new FVector2(Px, Py));
            }

            // 接触点 1
            if (c.PointCount >= 2)
            {
                FVector2 rA = c.AnchorA1, rB = c.AnchorB1;
                FP Px = c.NormalImpulse1 * normal.X + c.TangentImpulse1 * tangent.X;
                FP Py = c.NormalImpulse1 * normal.Y + c.TangentImpulse1 * tangent.Y;
                vAx -= mA * Px; vAy -= mA * Py; wA -= iA * FMath.Cross(rA, new FVector2(Px, Py));
                vBx += mB * Px; vBy += mB * Py; wB += iB * FMath.Cross(rB, new FVector2(Px, Py));
            }

            bs.VelocityX[c.IndexA] = vAx.RawValue; bs.VelocityY[c.IndexA] = vAy.RawValue; bs.AngularVelocity[c.IndexA] = wA.RawValue;
            bs.VelocityX[c.IndexB] = vBx.RawValue; bs.VelocityY[c.IndexB] = vBy.RawValue; bs.AngularVelocity[c.IndexB] = wB.RawValue;
        }

        // ════════════════════════════════════════════════════════════════════
        //  Phase 3: Solve — TGS 偏置/无偏置迭代
        //  功能: 法向约束 (穿透校正 + softness) + 切向约束 (库仑摩擦)。
        // ════════════════════════════════════════════════════════════════════

        /// <summary>
        /// Solve SIMD 路径 — 对单个 FPW4 约束块执行一次 TGS 迭代。
        /// <para>法向: 分离量 s → 偏置 bias → 法向冲量 (clamp ≥ 0)。
        /// 切向: 库仑摩擦 (clamp ±friction*normalImpulse)。</para>
        /// <para>带宽: Gather 完整 BodyState (需读 Dp/Dq 计算分离), 仅 Scatter 速度 (V + W)。</para>
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void SolveContactFPW4(in ContactSolverContext ctx, ref ContactConstraintFPW4 c, bool useBias)
        {
            BodyStateSoA bs = ctx.BodyStates;
            BodyStateFPW4 bA = GatherBodyState(bs, c.IndexA);
            BodyStateFPW4 bB = GatherBodyState(bs, c.IndexB);

            FPW4 biasRate, massScale, impulseScale;
            if (useBias)
            {
                biasRate = c.BiasRate; massScale = c.MassScale; impulseScale = c.ImpulseScale;
            }
            else
            {
                biasRate = ZeroW(); massScale = SplatW(FP.One); impulseScale = ZeroW();
            }

            FPW4 invH = SplatW(ctx.InvH);
            FPW4 minBiasVel = FPW4.Neg(SplatW(ctx.PushOutVelocity));
            FVec2W4 dp = FVec2W4.Sub(bB.Dp, bA.Dp);

            // ── 接触点 1 法向 ──
            {
                FVec2W4 rsA = RotateVectorW(bA.Dq, c.AnchorA1);
                FVec2W4 rsB = RotateVectorW(bB.Dq, c.AnchorB1);
                FVec2W4 ds = new FVec2W4(
                    FPW4.Add(dp.X, FPW4.Sub(rsB.X, rsA.X)),
                    FPW4.Add(dp.Y, FPW4.Sub(rsB.Y, rsA.Y)));
                FPW4 s = FPW4.Add(DotW(c.Normal, ds), c.BaseSeparation1);

                // 投机接触: s > 0 → specBias; 穿透: useBias ? softBias : 0
                FPW4 mask = FPW4.CmpGt(s, ZeroW());
                FPW4 specBias = FPW4.Mul(s, invH);
                FPW4 softBias = FPW4.Max(FPW4.Mul(biasRate, s), minBiasVel);
                FPW4 bias = FPW4.Blend(softBias, specBias, mask);

                FVec2W4 rA = c.AnchorA1, rB = c.AnchorB1;
                // 相对速度法向分量 vn = dot(normal, vrB - vrA)
                // vrA = (vA.x - wA*rA.y, vA.y + wA*rA.x)
                FPW4 dvx = FPW4.Sub(FPW4.Sub(bB.V.X, FPW4.Mul(bB.W, rB.Y)), FPW4.Sub(bA.V.X, FPW4.Mul(bA.W, rA.Y)));
                FPW4 dvy = FPW4.Sub(FPW4.Add(bB.V.Y, FPW4.Mul(bB.W, rB.X)), FPW4.Add(bA.V.Y, FPW4.Mul(bA.W, rA.X)));
                FPW4 vn = FPW4.Add(FPW4.Mul(dvx, c.Normal.X), FPW4.Mul(dvy, c.Normal.Y));

                FPW4 negImpulse = FPW4.Add(
                    FPW4.Mul(c.NormalMass1, FPW4.Mul(massScale, FPW4.Add(vn, bias))),
                    FPW4.Mul(impulseScale, c.NormalImpulse1));

                FPW4 newImpulse = FPW4.Max(FPW4.Sub(c.NormalImpulse1, negImpulse), ZeroW());
                FPW4 impulse = FPW4.Sub(newImpulse, c.NormalImpulse1);
                c.NormalImpulse1 = newImpulse;
                c.MaxNormalImpulse1 = FPW4.Max(c.MaxNormalImpulse1, impulse);

                FPW4 Px = FPW4.Mul(impulse, c.Normal.X);
                FPW4 Py = FPW4.Mul(impulse, c.Normal.Y);

                bA.V.X = MulSubW(bA.V.X, c.InvMassA, Px);
                bA.V.Y = MulSubW(bA.V.Y, c.InvMassA, Py);
                bA.W = MulSubW(bA.W, c.InvIA, FPW4.Sub(FPW4.Mul(rA.X, Py), FPW4.Mul(rA.Y, Px)));
                bB.V.X = MulAddW(bB.V.X, c.InvMassB, Px);
                bB.V.Y = MulAddW(bB.V.Y, c.InvMassB, Py);
                bB.W = MulAddW(bB.W, c.InvIB, FPW4.Sub(FPW4.Mul(rB.X, Py), FPW4.Mul(rB.Y, Px)));
            }

            // ── 接触点 2 法向 ──
            {
                FVec2W4 rsA = RotateVectorW(bA.Dq, c.AnchorA2);
                FVec2W4 rsB = RotateVectorW(bB.Dq, c.AnchorB2);
                FVec2W4 ds = new FVec2W4(
                    FPW4.Add(dp.X, FPW4.Sub(rsB.X, rsA.X)),
                    FPW4.Add(dp.Y, FPW4.Sub(rsB.Y, rsA.Y)));
                FPW4 s = FPW4.Add(DotW(c.Normal, ds), c.BaseSeparation2);

                FPW4 mask = FPW4.CmpGt(s, ZeroW());
                FPW4 specBias = FPW4.Mul(s, invH);
                FPW4 softBias = FPW4.Max(FPW4.Mul(biasRate, s), minBiasVel);
                FPW4 bias = FPW4.Blend(softBias, specBias, mask);

                FVec2W4 rA = c.AnchorA2, rB = c.AnchorB2;
                FPW4 dvx = FPW4.Sub(FPW4.Sub(bB.V.X, FPW4.Mul(bB.W, rB.Y)), FPW4.Sub(bA.V.X, FPW4.Mul(bA.W, rA.Y)));
                FPW4 dvy = FPW4.Sub(FPW4.Add(bB.V.Y, FPW4.Mul(bB.W, rB.X)), FPW4.Add(bA.V.Y, FPW4.Mul(bA.W, rA.X)));
                FPW4 vn = FPW4.Add(FPW4.Mul(dvx, c.Normal.X), FPW4.Mul(dvy, c.Normal.Y));

                FPW4 negImpulse = FPW4.Add(
                    FPW4.Mul(c.NormalMass2, FPW4.Mul(massScale, FPW4.Add(vn, bias))),
                    FPW4.Mul(impulseScale, c.NormalImpulse2));

                FPW4 newImpulse = FPW4.Max(FPW4.Sub(c.NormalImpulse2, negImpulse), ZeroW());
                FPW4 impulse = FPW4.Sub(newImpulse, c.NormalImpulse2);
                c.NormalImpulse2 = newImpulse;
                c.MaxNormalImpulse2 = FPW4.Max(c.MaxNormalImpulse2, impulse);

                FPW4 Px = FPW4.Mul(impulse, c.Normal.X);
                FPW4 Py = FPW4.Mul(impulse, c.Normal.Y);

                bA.V.X = MulSubW(bA.V.X, c.InvMassA, Px);
                bA.V.Y = MulSubW(bA.V.Y, c.InvMassA, Py);
                bA.W = MulSubW(bA.W, c.InvIA, FPW4.Sub(FPW4.Mul(rA.X, Py), FPW4.Mul(rA.Y, Px)));
                bB.V.X = MulAddW(bB.V.X, c.InvMassB, Px);
                bB.V.Y = MulAddW(bB.V.Y, c.InvMassB, Py);
                bB.W = MulAddW(bB.W, c.InvIB, FPW4.Sub(FPW4.Mul(rB.X, Py), FPW4.Mul(rB.Y, Px)));
            }

            FPW4 tangentX = c.Normal.Y;
            FPW4 tangentY = FPW4.Neg(c.Normal.X);

            // ── 接触点 1 切向 (库仑摩擦) ──
            {
                FVec2W4 rA = c.AnchorA1, rB = c.AnchorB1;
                FPW4 dvx = FPW4.Sub(FPW4.Sub(bB.V.X, FPW4.Mul(bB.W, rB.Y)), FPW4.Sub(bA.V.X, FPW4.Mul(bA.W, rA.Y)));
                FPW4 dvy = FPW4.Sub(FPW4.Add(bB.V.Y, FPW4.Mul(bB.W, rB.X)), FPW4.Add(bA.V.Y, FPW4.Mul(bA.W, rA.X)));
                FPW4 vt = FPW4.Add(FPW4.Mul(dvx, tangentX), FPW4.Mul(dvy, tangentY));

                FPW4 negImpulse = FPW4.Mul(c.TangentMass1, vt);
                FPW4 maxFriction = FPW4.Mul(c.Friction, c.NormalImpulse1);
                FPW4 newImpulse = FPW4.Sub(c.TangentImpulse1, negImpulse);
                newImpulse = FPW4.Max(FPW4.Neg(maxFriction), FPW4.Min(newImpulse, maxFriction));
                FPW4 impulse = FPW4.Sub(newImpulse, c.TangentImpulse1);
                c.TangentImpulse1 = newImpulse;

                FPW4 Px = FPW4.Mul(impulse, tangentX);
                FPW4 Py = FPW4.Mul(impulse, tangentY);

                bA.V.X = MulSubW(bA.V.X, c.InvMassA, Px);
                bA.V.Y = MulSubW(bA.V.Y, c.InvMassA, Py);
                bA.W = MulSubW(bA.W, c.InvIA, FPW4.Sub(FPW4.Mul(rA.X, Py), FPW4.Mul(rA.Y, Px)));
                bB.V.X = MulAddW(bB.V.X, c.InvMassB, Px);
                bB.V.Y = MulAddW(bB.V.Y, c.InvMassB, Py);
                bB.W = MulAddW(bB.W, c.InvIB, FPW4.Sub(FPW4.Mul(rB.X, Py), FPW4.Mul(rB.Y, Px)));
            }

            // ── 接触点 2 切向 ──
            {
                FVec2W4 rA = c.AnchorA2, rB = c.AnchorB2;
                FPW4 dvx = FPW4.Sub(FPW4.Sub(bB.V.X, FPW4.Mul(bB.W, rB.Y)), FPW4.Sub(bA.V.X, FPW4.Mul(bA.W, rA.Y)));
                FPW4 dvy = FPW4.Sub(FPW4.Add(bB.V.Y, FPW4.Mul(bB.W, rB.X)), FPW4.Add(bA.V.Y, FPW4.Mul(bA.W, rA.X)));
                FPW4 vt = FPW4.Add(FPW4.Mul(dvx, tangentX), FPW4.Mul(dvy, tangentY));

                FPW4 negImpulse = FPW4.Mul(c.TangentMass2, vt);
                FPW4 maxFriction = FPW4.Mul(c.Friction, c.NormalImpulse2);
                FPW4 newImpulse = FPW4.Sub(c.TangentImpulse2, negImpulse);
                newImpulse = FPW4.Max(FPW4.Neg(maxFriction), FPW4.Min(newImpulse, maxFriction));
                FPW4 impulse = FPW4.Sub(newImpulse, c.TangentImpulse2);
                c.TangentImpulse2 = newImpulse;

                FPW4 Px = FPW4.Mul(impulse, tangentX);
                FPW4 Py = FPW4.Mul(impulse, tangentY);

                bA.V.X = MulSubW(bA.V.X, c.InvMassA, Px);
                bA.V.Y = MulSubW(bA.V.Y, c.InvMassA, Py);
                bA.W = MulSubW(bA.W, c.InvIA, FPW4.Sub(FPW4.Mul(rA.X, Py), FPW4.Mul(rA.Y, Px)));
                bB.V.X = MulAddW(bB.V.X, c.InvMassB, Px);
                bB.V.Y = MulAddW(bB.V.Y, c.InvMassB, Py);
                bB.W = MulAddW(bB.W, c.InvIB, FPW4.Sub(FPW4.Mul(rB.X, Py), FPW4.Mul(rB.Y, Px)));
            }

            ScatterBodyStateVelocityOnly(ref bs, c.IndexA, bA);
            ScatterBodyStateVelocityOnly(ref bs, c.IndexB, bB);
        }

        /// <summary>
        /// Solve overflow 标量路径 — 对单个 ContactConstraint 执行一次 TGS 迭代。
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void SolveContactScalar(in ContactSolverContext ctx, ref ContactConstraint c, bool useBias)
        {
            BodyStateSoA bs = ctx.BodyStates;
            FP mA = c.InvMassA, iA = c.InvIA, mB = c.InvMassB, iB = c.InvIB;

            FP vAx = FP.FromRaw(bs.VelocityX[c.IndexA]), vAy = FP.FromRaw(bs.VelocityY[c.IndexA]);
            FP wA  = FP.FromRaw(bs.AngularVelocity[c.IndexA]);
            FP dpAx = FP.FromRaw(bs.DeltaPositionX[c.IndexA]), dpAy = FP.FromRaw(bs.DeltaPositionY[c.IndexA]);
            Rot dqA = new Rot(FP.FromRaw(bs.DeltaRotationC[c.IndexA]), FP.FromRaw(bs.DeltaRotationS[c.IndexA]));

            FP vBx = FP.FromRaw(bs.VelocityX[c.IndexB]), vBy = FP.FromRaw(bs.VelocityY[c.IndexB]);
            FP wB  = FP.FromRaw(bs.AngularVelocity[c.IndexB]);
            FP dpBx = FP.FromRaw(bs.DeltaPositionX[c.IndexB]), dpBy = FP.FromRaw(bs.DeltaPositionY[c.IndexB]);
            Rot dqB = new Rot(FP.FromRaw(bs.DeltaRotationC[c.IndexB]), FP.FromRaw(bs.DeltaRotationS[c.IndexB]));

            FVector2 dpDiff = new FVector2(dpBx - dpAx, dpBy - dpAy);
            FVector2 normal = c.Normal;
            FVector2 tangent = new FVector2(normal.Y, -normal.X);
            FP friction = c.Friction;
            Softness softness = c.Softness;
            FP invH = ctx.InvH;
            FP pushout = ctx.PushOutVelocity;

            // ── 法向约束 ──
            // 接触点 0
            {
                FVector2 rA = c.AnchorA0, rB = c.AnchorB0;
                FVector2 rsA = FMath.RotateVector(dqA, rA);
                FVector2 rsB = FMath.RotateVector(dqB, rB);
                FVector2 ds = dpDiff + rsB - rsA;
                FP s = FMath.Dot(ds, normal) + c.BaseSeparation0;

                FP velocityBias = FP.Zero; FP ms = FP.One; FP isc = FP.Zero;
                if (s > FP.Zero) { velocityBias = s * invH; }
                else if (useBias) { velocityBias = FP.Max(softness.BiasRate * s, -pushout); ms = softness.MassScale; isc = softness.ImpulseScale; }

                FP vrAx = vAx - wA * rA.Y; FP vrAy = vAy + wA * rA.X;
                FP vrBx = vBx - wB * rB.Y; FP vrBy = vBy + wB * rB.X;
                FP vn = normal.X * (vrBx - vrAx) + normal.Y * (vrBy - vrAy);

                FP impulse = -c.NormalMass0 * ms * (vn + velocityBias) - isc * c.NormalImpulse0;
                FP newImpulse = FP.Max(c.NormalImpulse0 + impulse, FP.Zero);
                impulse = newImpulse - c.NormalImpulse0;
                c.NormalImpulse0 = newImpulse;
                c.MaxNormalImpulse0 = FP.Max(c.MaxNormalImpulse0, impulse);

                FP Px = impulse * normal.X; FP Py = impulse * normal.Y;
                vAx -= mA * Px; vAy -= mA * Py; wA -= iA * FMath.Cross(rA, new FVector2(Px, Py));
                vBx += mB * Px; vBy += mB * Py; wB += iB * FMath.Cross(rB, new FVector2(Px, Py));
            }

            // 接触点 1
            if (c.PointCount >= 2)
            {
                FVector2 rA = c.AnchorA1, rB = c.AnchorB1;
                FVector2 rsA = FMath.RotateVector(dqA, rA);
                FVector2 rsB = FMath.RotateVector(dqB, rB);
                FVector2 ds = dpDiff + rsB - rsA;
                FP s = FMath.Dot(ds, normal) + c.BaseSeparation1;

                FP velocityBias = FP.Zero; FP ms = FP.One; FP isc = FP.Zero;
                if (s > FP.Zero) { velocityBias = s * invH; }
                else if (useBias) { velocityBias = FP.Max(softness.BiasRate * s, -pushout); ms = softness.MassScale; isc = softness.ImpulseScale; }

                FP vrAx = vAx - wA * rA.Y; FP vrAy = vAy + wA * rA.X;
                FP vrBx = vBx - wB * rB.Y; FP vrBy = vBy + wB * rB.X;
                FP vn = normal.X * (vrBx - vrAx) + normal.Y * (vrBy - vrAy);

                FP impulse = -c.NormalMass1 * ms * (vn + velocityBias) - isc * c.NormalImpulse1;
                FP newImpulse = FP.Max(c.NormalImpulse1 + impulse, FP.Zero);
                impulse = newImpulse - c.NormalImpulse1;
                c.NormalImpulse1 = newImpulse;
                c.MaxNormalImpulse1 = FP.Max(c.MaxNormalImpulse1, impulse);

                FP Px = impulse * normal.X; FP Py = impulse * normal.Y;
                vAx -= mA * Px; vAy -= mA * Py; wA -= iA * FMath.Cross(rA, new FVector2(Px, Py));
                vBx += mB * Px; vBy += mB * Py; wB += iB * FMath.Cross(rB, new FVector2(Px, Py));
            }

            // ── 切向约束 ──
            // 接触点 0
            {
                FVector2 rA = c.AnchorA0, rB = c.AnchorB0;
                FP vrAx = vAx - wA * rA.Y; FP vrAy = vAy + wA * rA.X;
                FP vrBx = vBx - wB * rB.Y; FP vrBy = vBy + wB * rB.X;
                FP vt = tangent.X * (vrBx - vrAx) + tangent.Y * (vrBy - vrAy);

                FP impulse = c.TangentMass0 * (-vt);
                FP maxFriction = friction * c.NormalImpulse0;
                FP newImpulse = FMath.Clamp(c.TangentImpulse0 + impulse, -maxFriction, maxFriction);
                impulse = newImpulse - c.TangentImpulse0;
                c.TangentImpulse0 = newImpulse;

                FP Px = impulse * tangent.X; FP Py = impulse * tangent.Y;
                vAx -= mA * Px; vAy -= mA * Py; wA -= iA * FMath.Cross(rA, new FVector2(Px, Py));
                vBx += mB * Px; vBy += mB * Py; wB += iB * FMath.Cross(rB, new FVector2(Px, Py));
            }

            if (c.PointCount >= 2)
            {
                FVector2 rA = c.AnchorA1, rB = c.AnchorB1;
                FP vrAx = vAx - wA * rA.Y; FP vrAy = vAy + wA * rA.X;
                FP vrBx = vBx - wB * rB.Y; FP vrBy = vBy + wB * rB.X;
                FP vt = tangent.X * (vrBx - vrAx) + tangent.Y * (vrBy - vrAy);

                FP impulse = c.TangentMass1 * (-vt);
                FP maxFriction = friction * c.NormalImpulse1;
                FP newImpulse = FMath.Clamp(c.TangentImpulse1 + impulse, -maxFriction, maxFriction);
                impulse = newImpulse - c.TangentImpulse1;
                c.TangentImpulse1 = newImpulse;

                FP Px = impulse * tangent.X; FP Py = impulse * tangent.Y;
                vAx -= mA * Px; vAy -= mA * Py; wA -= iA * FMath.Cross(rA, new FVector2(Px, Py));
                vBx += mB * Px; vBy += mB * Py; wB += iB * FMath.Cross(rB, new FVector2(Px, Py));
            }

            bs.VelocityX[c.IndexA] = vAx.RawValue; bs.VelocityY[c.IndexA] = vAy.RawValue; bs.AngularVelocity[c.IndexA] = wA.RawValue;
            bs.VelocityX[c.IndexB] = vBx.RawValue; bs.VelocityY[c.IndexB] = vBy.RawValue; bs.AngularVelocity[c.IndexB] = wB.RawValue;
        }

        // ════════════════════════════════════════════════════════════════════
        //  Phase 4: Restitution — 弹性恢复
        //  功能: |RelativeVelocity| > threshold && MaxNormalImpulse > 0 时施加。
        // ════════════════════════════════════════════════════════════════════

        /// <summary>
        /// Restitution SIMD 路径 — 对单个 FPW4 约束块施加弹性恢复。
        /// <para>SIMD mask (branchless): relVel + threshold > 0 → skip; maxNormalImpulse == 0 → skip。</para>
        /// <para>带宽: 仅 Gather/Scatter 速度 (V + W), 不读写 delta (-57% 带宽)。</para>
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void ApplyRestitutionFPW4(in ContactSolverContext ctx, ref ContactConstraintFPW4 c)
        {
            BodyStateSoA bs = ctx.BodyStates;
            BodyVelocityFPW4 bA = GatherBodyVelocity(bs, c.IndexA);
            BodyVelocityFPW4 bB = GatherBodyVelocity(bs, c.IndexB);

            FPW4 threshold = SplatW(ctx.RestitutionThreshold);
            FPW4 zero = ZeroW();

            // ── 接触点 1 ──
            {
                FPW4 maskR = FPW4.CmpEq(c.Restitution, zero);
                FPW4 mask1 = FPW4.CmpGt(FPW4.Add(c.RelativeVelocity1, threshold), zero);
                FPW4 mask2 = FPW4.CmpEq(c.MaxNormalImpulse1, zero);
                FPW4 mask = FPW4.Or(FPW4.Or(maskR, mask1), mask2);
                FPW4 mass = FPW4.Blend(c.NormalMass1, zero, mask);

                FVec2W4 rA = c.AnchorA1, rB = c.AnchorB1;
                FPW4 dvx = FPW4.Sub(FPW4.Sub(bB.V.X, FPW4.Mul(bB.W, rB.Y)), FPW4.Sub(bA.V.X, FPW4.Mul(bA.W, rA.Y)));
                FPW4 dvy = FPW4.Sub(FPW4.Add(bB.V.Y, FPW4.Mul(bB.W, rB.X)), FPW4.Add(bA.V.Y, FPW4.Mul(bA.W, rA.X)));
                FPW4 vn = FPW4.Add(FPW4.Mul(dvx, c.Normal.X), FPW4.Mul(dvy, c.Normal.Y));

                FPW4 negImpulse = FPW4.Mul(mass, FPW4.Add(vn, FPW4.Mul(c.Restitution, c.RelativeVelocity1)));
                FPW4 newImpulse = FPW4.Max(FPW4.Sub(c.NormalImpulse1, negImpulse), zero);
                FPW4 impulse = FPW4.Sub(newImpulse, c.NormalImpulse1);
                c.NormalImpulse1 = newImpulse;

                FPW4 Px = FPW4.Mul(impulse, c.Normal.X);
                FPW4 Py = FPW4.Mul(impulse, c.Normal.Y);

                bA.V.X = MulSubW(bA.V.X, c.InvMassA, Px);
                bA.V.Y = MulSubW(bA.V.Y, c.InvMassA, Py);
                bA.W = MulSubW(bA.W, c.InvIA, FPW4.Sub(FPW4.Mul(rA.X, Py), FPW4.Mul(rA.Y, Px)));
                bB.V.X = MulAddW(bB.V.X, c.InvMassB, Px);
                bB.V.Y = MulAddW(bB.V.Y, c.InvMassB, Py);
                bB.W = MulAddW(bB.W, c.InvIB, FPW4.Sub(FPW4.Mul(rB.X, Py), FPW4.Mul(rB.Y, Px)));
            }

            // ── 接触点 2 ──
            {
                FPW4 maskR = FPW4.CmpEq(c.Restitution, zero);
                FPW4 mask1 = FPW4.CmpGt(FPW4.Add(c.RelativeVelocity2, threshold), zero);
                FPW4 mask2 = FPW4.CmpEq(c.MaxNormalImpulse2, zero);
                FPW4 mask = FPW4.Or(FPW4.Or(maskR, mask1), mask2);
                FPW4 mass = FPW4.Blend(c.NormalMass2, zero, mask);

                FVec2W4 rA = c.AnchorA2, rB = c.AnchorB2;
                FPW4 dvx = FPW4.Sub(FPW4.Sub(bB.V.X, FPW4.Mul(bB.W, rB.Y)), FPW4.Sub(bA.V.X, FPW4.Mul(bA.W, rA.Y)));
                FPW4 dvy = FPW4.Sub(FPW4.Add(bB.V.Y, FPW4.Mul(bB.W, rB.X)), FPW4.Add(bA.V.Y, FPW4.Mul(bA.W, rA.X)));
                FPW4 vn = FPW4.Add(FPW4.Mul(dvx, c.Normal.X), FPW4.Mul(dvy, c.Normal.Y));

                FPW4 negImpulse = FPW4.Mul(mass, FPW4.Add(vn, FPW4.Mul(c.Restitution, c.RelativeVelocity2)));
                FPW4 newImpulse = FPW4.Max(FPW4.Sub(c.NormalImpulse2, negImpulse), zero);
                FPW4 impulse = FPW4.Sub(newImpulse, c.NormalImpulse2);
                c.NormalImpulse2 = newImpulse;

                FPW4 Px = FPW4.Mul(impulse, c.Normal.X);
                FPW4 Py = FPW4.Mul(impulse, c.Normal.Y);

                bA.V.X = MulSubW(bA.V.X, c.InvMassA, Px);
                bA.V.Y = MulSubW(bA.V.Y, c.InvMassA, Py);
                bA.W = MulSubW(bA.W, c.InvIA, FPW4.Sub(FPW4.Mul(rA.X, Py), FPW4.Mul(rA.Y, Px)));
                bB.V.X = MulAddW(bB.V.X, c.InvMassB, Px);
                bB.V.Y = MulAddW(bB.V.Y, c.InvMassB, Py);
                bB.W = MulAddW(bB.W, c.InvIB, FPW4.Sub(FPW4.Mul(rB.X, Py), FPW4.Mul(rB.Y, Px)));
            }

            ScatterBodyVelocity(ref bs, c.IndexA, bA);
            ScatterBodyVelocity(ref bs, c.IndexB, bB);
        }

        /// <summary>
        /// Restitution overflow 标量路径 — 对单个 ContactConstraint 施加弹性恢复。
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void ApplyRestitutionScalar(in ContactSolverContext ctx, ref ContactConstraint c)
        {
            if (c.Restitution == FP.Zero) return;

            BodyStateSoA bs = ctx.BodyStates;
            FP mA = c.InvMassA, iA = c.InvIA, mB = c.InvMassB, iB = c.InvIB;
            FP vAx = FP.FromRaw(bs.VelocityX[c.IndexA]), vAy = FP.FromRaw(bs.VelocityY[c.IndexA]);
            FP wA  = FP.FromRaw(bs.AngularVelocity[c.IndexA]);
            FP vBx = FP.FromRaw(bs.VelocityX[c.IndexB]), vBy = FP.FromRaw(bs.VelocityY[c.IndexB]);
            FP wB  = FP.FromRaw(bs.AngularVelocity[c.IndexB]);
            FVector2 normal = c.Normal;
            FP threshold = ctx.RestitutionThreshold;

            // 接触点 0
            if (c.RelativeVelocity0 <= -threshold && c.MaxNormalImpulse0 != FP.Zero)
            {
                FVector2 rA = c.AnchorA0, rB = c.AnchorB0;
                FP vrAx = vAx - wA * rA.Y; FP vrAy = vAy + wA * rA.X;
                FP vrBx = vBx - wB * rB.Y; FP vrBy = vBy + wB * rB.X;
                FP vn = normal.X * (vrBx - vrAx) + normal.Y * (vrBy - vrAy);

                FP impulse = -c.NormalMass0 * (vn + c.Restitution * c.RelativeVelocity0);
                FP newImpulse = FP.Max(c.NormalImpulse0 + impulse, FP.Zero);
                impulse = newImpulse - c.NormalImpulse0;
                c.NormalImpulse0 = newImpulse;
                c.MaxNormalImpulse0 = FP.Max(c.MaxNormalImpulse0, impulse);

                FP Px = impulse * normal.X; FP Py = impulse * normal.Y;
                vAx -= mA * Px; vAy -= mA * Py; wA -= iA * FMath.Cross(rA, new FVector2(Px, Py));
                vBx += mB * Px; vBy += mB * Py; wB += iB * FMath.Cross(rB, new FVector2(Px, Py));
            }

            // 接触点 1
            if (c.PointCount >= 2 && c.RelativeVelocity1 <= -threshold && c.MaxNormalImpulse1 != FP.Zero)
            {
                FVector2 rA = c.AnchorA1, rB = c.AnchorB1;
                FP vrAx = vAx - wA * rA.Y; FP vrAy = vAy + wA * rA.X;
                FP vrBx = vBx - wB * rB.Y; FP vrBy = vBy + wB * rB.X;
                FP vn = normal.X * (vrBx - vrAx) + normal.Y * (vrBy - vrAy);

                FP impulse = -c.NormalMass1 * (vn + c.Restitution * c.RelativeVelocity1);
                FP newImpulse = FP.Max(c.NormalImpulse1 + impulse, FP.Zero);
                impulse = newImpulse - c.NormalImpulse1;
                c.NormalImpulse1 = newImpulse;
                c.MaxNormalImpulse1 = FP.Max(c.MaxNormalImpulse1, impulse);

                FP Px = impulse * normal.X; FP Py = impulse * normal.Y;
                vAx -= mA * Px; vAy -= mA * Py; wA -= iA * FMath.Cross(rA, new FVector2(Px, Py));
                vBx += mB * Px; vBy += mB * Py; wB += iB * FMath.Cross(rB, new FVector2(Px, Py));
            }

            bs.VelocityX[c.IndexA] = vAx.RawValue; bs.VelocityY[c.IndexA] = vAy.RawValue; bs.AngularVelocity[c.IndexA] = wA.RawValue;
            bs.VelocityX[c.IndexB] = vBx.RawValue; bs.VelocityY[c.IndexB] = vBy.RawValue; bs.AngularVelocity[c.IndexB] = wB.RawValue;
        }

        // ════════════════════════════════════════════════════════════════════
        //  Phase 5: StoreImpulses — 冲量写回 ContactStore 的 Manifold
        //  功能: FPW4/标量约束的最终冲量 → ContactStore Manifold, 供下帧 WarmStart。
        //  注意: 依赖 ContactStore.GetManifoldRef (当前为占位接口)。
        // ════════════════════════════════════════════════════════════════════

        /// <summary>
        /// StoreImpulses SIMD 路径 — 将 FPW4 冲量按 lane 写回 ContactStore Manifold。
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void StoreImpulsesFPW4(
            in ContactSolverContext ctx,
            in ContactConstraintFPW4 c,
            int* contactIds)
        {
            ContactStore* contacts = ctx.Contacts;

            for (int lane = 0; lane < 4; lane++)
            {
                int cid = contactIds[lane];
                if (cid < 0) continue;

                ref Manifold m = ref contacts->GetManifoldRef(cid);
                // 接触点 1 → m.Points[0]
                m.Points[0].NormalImpulse    = lane == 0 ? FP.FromRaw(c.NormalImpulse1.L0) :
                                               lane == 1 ? FP.FromRaw(c.NormalImpulse1.L1) :
                                               lane == 2 ? FP.FromRaw(c.NormalImpulse1.L2) : FP.FromRaw(c.NormalImpulse1.L3);
                m.Points[0].TangentImpulse   = lane == 0 ? FP.FromRaw(c.TangentImpulse1.L0) :
                                               lane == 1 ? FP.FromRaw(c.TangentImpulse1.L1) :
                                               lane == 2 ? FP.FromRaw(c.TangentImpulse1.L2) : FP.FromRaw(c.TangentImpulse1.L3);
                m.Points[0].MaxNormalImpulse  = lane == 0 ? FP.FromRaw(c.MaxNormalImpulse1.L0) :
                                               lane == 1 ? FP.FromRaw(c.MaxNormalImpulse1.L1) :
                                               lane == 2 ? FP.FromRaw(c.MaxNormalImpulse1.L2) : FP.FromRaw(c.MaxNormalImpulse1.L3);
                m.Points[0].NormalVelocity   = lane == 0 ? FP.FromRaw(c.RelativeVelocity1.L0) :
                                               lane == 1 ? FP.FromRaw(c.RelativeVelocity1.L1) :
                                               lane == 2 ? FP.FromRaw(c.RelativeVelocity1.L2) : FP.FromRaw(c.RelativeVelocity1.L3);
                // 接触点 2 → m.Points[1]
                m.Points[1].NormalImpulse    = lane == 0 ? FP.FromRaw(c.NormalImpulse2.L0) :
                                               lane == 1 ? FP.FromRaw(c.NormalImpulse2.L1) :
                                               lane == 2 ? FP.FromRaw(c.NormalImpulse2.L2) : FP.FromRaw(c.NormalImpulse2.L3);
                m.Points[1].TangentImpulse   = lane == 0 ? FP.FromRaw(c.TangentImpulse2.L0) :
                                               lane == 1 ? FP.FromRaw(c.TangentImpulse2.L1) :
                                               lane == 2 ? FP.FromRaw(c.TangentImpulse2.L2) : FP.FromRaw(c.TangentImpulse2.L3);
                m.Points[1].MaxNormalImpulse  = lane == 0 ? FP.FromRaw(c.MaxNormalImpulse2.L0) :
                                               lane == 1 ? FP.FromRaw(c.MaxNormalImpulse2.L1) :
                                               lane == 2 ? FP.FromRaw(c.MaxNormalImpulse2.L2) : FP.FromRaw(c.MaxNormalImpulse2.L3);
                m.Points[1].NormalVelocity   = lane == 0 ? FP.FromRaw(c.RelativeVelocity2.L0) :
                                               lane == 1 ? FP.FromRaw(c.RelativeVelocity2.L1) :
                                               lane == 2 ? FP.FromRaw(c.RelativeVelocity2.L2) : FP.FromRaw(c.RelativeVelocity2.L3);
            }
        }

        /// <summary>
        /// StoreImpulses overflow 标量路径 — 将标量约束冲量写回 ContactStore Manifold。
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void StoreImpulsesScalar(
            in ContactSolverContext ctx,
            in ContactConstraint c,
            int contactId)
        {
            ref Manifold m = ref ctx.Contacts->GetManifoldRef(contactId);

            m.Points[0].NormalImpulse   = c.NormalImpulse0;
            m.Points[0].TangentImpulse  = c.TangentImpulse0;
            m.Points[0].MaxNormalImpulse = c.MaxNormalImpulse0;
            m.Points[0].NormalVelocity  = c.RelativeVelocity0;

            if (c.PointCount >= 2)
            {
                m.Points[1].NormalImpulse   = c.NormalImpulse1;
                m.Points[1].TangentImpulse  = c.TangentImpulse1;
                m.Points[1].MaxNormalImpulse = c.MaxNormalImpulse1;
                m.Points[1].NormalVelocity  = c.RelativeVelocity1;
            }
        }

        // ════════════════════════════════════════════════════════════════════
        //  Gather/Scatter 辅助 (SIMD body state 读写)
        // ════════════════════════════════════════════════════════════════════

        /// <summary>
        /// Gather 4 个 body 的完整状态到 BodyStateFPW4 (速度 + delta)。
        /// <para>NullSimIndex (0) lane 通过哨兵 body 自动读到零速度 + 单位旋转。</para>
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static BodyStateFPW4 GatherBodyState(in BodyStateSoA bs, int4 indices)
        {
            BodyStateFPW4 result;
            result.V.X = new FPW4(
                bs.VelocityX[indices.x], bs.VelocityX[indices.y],
                bs.VelocityX[indices.z], bs.VelocityX[indices.w]);
            result.V.Y = new FPW4(
                bs.VelocityY[indices.x], bs.VelocityY[indices.y],
                bs.VelocityY[indices.z], bs.VelocityY[indices.w]);
            result.W = new FPW4(
                bs.AngularVelocity[indices.x], bs.AngularVelocity[indices.y],
                bs.AngularVelocity[indices.z], bs.AngularVelocity[indices.w]);
            result.Dp.X = new FPW4(
                bs.DeltaPositionX[indices.x], bs.DeltaPositionX[indices.y],
                bs.DeltaPositionX[indices.z], bs.DeltaPositionX[indices.w]);
            result.Dp.Y = new FPW4(
                bs.DeltaPositionY[indices.x], bs.DeltaPositionY[indices.y],
                bs.DeltaPositionY[indices.z], bs.DeltaPositionY[indices.w]);
            result.Dq.C = new FPW4(
                bs.DeltaRotationC[indices.x], bs.DeltaRotationC[indices.y],
                bs.DeltaRotationC[indices.z], bs.DeltaRotationC[indices.w]);
            result.Dq.S = new FPW4(
                bs.DeltaRotationS[indices.x], bs.DeltaRotationS[indices.y],
                bs.DeltaRotationS[indices.z], bs.DeltaRotationS[indices.w]);
            return result;
        }

        /// <summary>
        /// Scatter 4 个 body 的完整状态回 BodyStateSoA (速度 + delta)。
        /// <para>仅用于需同时写回 delta 的特殊情形。Solve/WarmStart/Restitution 应使用窄版本。</para>
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void ScatterBodyState(ref BodyStateSoA bs, int4 indices, in BodyStateFPW4 state)
        {
            bs.VelocityX[indices.x] = state.V.X.L0; bs.VelocityX[indices.y] = state.V.X.L1;
            bs.VelocityX[indices.z] = state.V.X.L2; bs.VelocityX[indices.w] = state.V.X.L3;
            bs.VelocityY[indices.x] = state.V.Y.L0; bs.VelocityY[indices.y] = state.V.Y.L1;
            bs.VelocityY[indices.z] = state.V.Y.L2; bs.VelocityY[indices.w] = state.V.Y.L3;
            bs.AngularVelocity[indices.x] = state.W.L0; bs.AngularVelocity[indices.y] = state.W.L1;
            bs.AngularVelocity[indices.z] = state.W.L2; bs.AngularVelocity[indices.w] = state.W.L3;
            bs.DeltaPositionX[indices.x] = state.Dp.X.L0; bs.DeltaPositionX[indices.y] = state.Dp.X.L1;
            bs.DeltaPositionX[indices.z] = state.Dp.X.L2; bs.DeltaPositionX[indices.w] = state.Dp.X.L3;
            bs.DeltaPositionY[indices.x] = state.Dp.Y.L0; bs.DeltaPositionY[indices.y] = state.Dp.Y.L1;
            bs.DeltaPositionY[indices.z] = state.Dp.Y.L2; bs.DeltaPositionY[indices.w] = state.Dp.Y.L3;
            bs.DeltaRotationC[indices.x] = state.Dq.C.L0; bs.DeltaRotationC[indices.y] = state.Dq.C.L1;
            bs.DeltaRotationC[indices.z] = state.Dq.C.L2; bs.DeltaRotationC[indices.w] = state.Dq.C.L3;
            bs.DeltaRotationS[indices.x] = state.Dq.S.L0; bs.DeltaRotationS[indices.y] = state.Dq.S.L1;
            bs.DeltaRotationS[indices.z] = state.Dq.S.L2; bs.DeltaRotationS[indices.w] = state.Dq.S.L3;
        }

        /// <summary>
        /// Gather 4 个 body 的速度到 BodyVelocityFPW4 (仅 V + W, 不读 delta)。
        /// <para>功能: WarmStart / Restitution — 仅读写速度, 减少 57% gather 带宽。</para>
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static BodyVelocityFPW4 GatherBodyVelocity(in BodyStateSoA bs, int4 indices)
        {
            BodyVelocityFPW4 result;
            result.V.X = new FPW4(
                bs.VelocityX[indices.x], bs.VelocityX[indices.y],
                bs.VelocityX[indices.z], bs.VelocityX[indices.w]);
            result.V.Y = new FPW4(
                bs.VelocityY[indices.x], bs.VelocityY[indices.y],
                bs.VelocityY[indices.z], bs.VelocityY[indices.w]);
            result.W = new FPW4(
                bs.AngularVelocity[indices.x], bs.AngularVelocity[indices.y],
                bs.AngularVelocity[indices.z], bs.AngularVelocity[indices.w]);
            return result;
        }

        /// <summary>
        /// Scatter 4 个 body 的速度回 BodyStateSoA (仅 V + W, 不写 delta)。
        /// <para>功能: WarmStart / Restitution — 仅写回修改的速度字段, 减少 57% scatter 带宽。</para>
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void ScatterBodyVelocity(ref BodyStateSoA bs, int4 indices, in BodyVelocityFPW4 vel)
        {
            bs.VelocityX[indices.x] = vel.V.X.L0; bs.VelocityX[indices.y] = vel.V.X.L1;
            bs.VelocityX[indices.z] = vel.V.X.L2; bs.VelocityX[indices.w] = vel.V.X.L3;
            bs.VelocityY[indices.x] = vel.V.Y.L0; bs.VelocityY[indices.y] = vel.V.Y.L1;
            bs.VelocityY[indices.z] = vel.V.Y.L2; bs.VelocityY[indices.w] = vel.V.Y.L3;
            bs.AngularVelocity[indices.x] = vel.W.L0; bs.AngularVelocity[indices.y] = vel.W.L1;
            bs.AngularVelocity[indices.z] = vel.W.L2; bs.AngularVelocity[indices.w] = vel.W.L3;
        }

        /// <summary>
        /// Scatter 4 个 body 的速度回 BodyStateSoA (从 BodyStateFPW4 中仅写 V + W, 跳过 Dp/Dq)。
        /// <para>功能: Solve — 需要完整 gather (读 Dp/Dq 计算分离), 但只修改速度。</para>
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void ScatterBodyStateVelocityOnly(ref BodyStateSoA bs, int4 indices, in BodyStateFPW4 state)
        {
            bs.VelocityX[indices.x] = state.V.X.L0; bs.VelocityX[indices.y] = state.V.X.L1;
            bs.VelocityX[indices.z] = state.V.X.L2; bs.VelocityX[indices.w] = state.V.X.L3;
            bs.VelocityY[indices.x] = state.V.Y.L0; bs.VelocityY[indices.y] = state.V.Y.L1;
            bs.VelocityY[indices.z] = state.V.Y.L2; bs.VelocityY[indices.w] = state.V.Y.L3;
            bs.AngularVelocity[indices.x] = state.W.L0; bs.AngularVelocity[indices.y] = state.W.L1;
            bs.AngularVelocity[indices.z] = state.W.L2; bs.AngularVelocity[indices.w] = state.W.L3;
        }
    }
}
