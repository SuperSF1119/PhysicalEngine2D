// ═══════════════════════════════════════════════════════════════════════════════
// IntegrateJobs.cs
// 计划归属: impl-m03b — M03B TGS 子步求解 + 图着色
// 计划文件: .cursor/plans/ecs_physics_full_v1_3c2cbe30.plan.md
// 对应文档: Docs/Modules/M03/IntegrateJobs.md
// 功能概述: TGS 子步内的积分 Job 集:
//          IntegrateVelocitiesJob — 外力+重力→阻尼→速度钳制 (IJobParallelFor, Burst)
//          IntegratePositionsJob  — 速度×h→增量位移/旋转 (IJobParallelFor, Burst)
//          全链路 Q31.32 定点数, 零浮点操作。
//          调用者: TGSStepLoop (每子步 Step1 + Step4)。
// ═══════════════════════════════════════════════════════════════════════════════

using System.Runtime.CompilerServices;
using Unity.Burst;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Jobs;

namespace CustomECS.Physics
{
    // ╔═══════════════════════════════════════════════════════════════════════╗
    // ║ IntegrateVelocitiesJob — 速度积分                                    ║
    // ║ 计划: impl-m03b — M03B TGS Step 1                                  ║
    // ║ 文档: Docs/Modules/M03/IntegrateJobs.md §IntegrateVelocitiesJob    ║
    // ║ 功能: Force + Gravity + Damping + Clamp (per-body, Burst)           ║
    // ╚═══════════════════════════════════════════════════════════════════════╝

    /// <summary>
    /// [BurstCompile] IJobParallelFor — 速度积分 (Force + Gravity + Damping + Clamp)。
    /// <para>对每个 body (Gather 时已筛选为 awake Dynamic + Kinematic):
    /// 1. Padé 阻尼近似; 2. 外力+重力→速度增量; 3. 力矩→角速度增量;
    /// 4. 合成 (dv + linDamp*v_old); 5. 线速度钳制; 6. 角速度钳制 (跳过 AllowFastRotation)。</para>
    /// <para>Kinematic: InvMass=0 → 力/重力项归零, 仅阻尼+钳制。Static: 不参与 (NullSimIndex)。</para>
    /// <para>每子步重复执行, 读取相同 Force/Torque (N 子步共计等效完整帧冲量)。</para>
    /// </summary>
    [BurstCompile]
    public struct IntegrateVelocitiesJob : IJobParallelFor
    {
        // ═════════ BodyStateSoA (R/W: 速度) ═════════

        /// <summary>线速度 X [bodyCount] (Q31.32, R/W)。</summary>
        [NativeDisableUnsafePtrRestriction] public unsafe long* VelocityX;

        /// <summary>线速度 Y [bodyCount] (Q31.32, R/W)。</summary>
        [NativeDisableUnsafePtrRestriction] public unsafe long* VelocityY;

        /// <summary>角速度 [bodyCount] (Q31.32, R/W)。</summary>
        [NativeDisableUnsafePtrRestriction] public unsafe long* AngularVelocity;

        // ═════════ BodySimSoA (RO: body 常量) ═════════

        /// <summary>逆质量 [bodyCount] (Q31.32, RO)。</summary>
        [NativeDisableUnsafePtrRestriction] public unsafe long* InvMass;

        /// <summary>逆惯性 [bodyCount] (Q31.32, RO)。</summary>
        [NativeDisableUnsafePtrRestriction] public unsafe long* InvInertia;

        /// <summary>线性阻尼 [bodyCount] (Q31.32, RO)。</summary>
        [NativeDisableUnsafePtrRestriction] public unsafe long* LinDamping;

        /// <summary>角阻尼 [bodyCount] (Q31.32, RO)。</summary>
        [NativeDisableUnsafePtrRestriction] public unsafe long* AngDamping;

        /// <summary>重力缩放 [bodyCount] (Q31.32, RO)。</summary>
        [NativeDisableUnsafePtrRestriction] public unsafe long* GravityScale;

        /// <summary>累积外力 X [bodyCount] (Q31.32, RO)。</summary>
        [NativeDisableUnsafePtrRestriction] public unsafe long* ForceX;

        /// <summary>累积外力 Y [bodyCount] (Q31.32, RO)。</summary>
        [NativeDisableUnsafePtrRestriction] public unsafe long* ForceY;

        /// <summary>累积力矩 [bodyCount] (Q31.32, RO)。</summary>
        [NativeDisableUnsafePtrRestriction] public unsafe long* Torque;

        /// <summary>Body 标志位 [bodyCount] (1B, RO)。bit0=IsBullet, bit1=AllowFastRotation。</summary>
        [NativeDisableUnsafePtrRestriction] public unsafe byte* Flags;

        // ═════════ BodySimSoA (W: 每帧可变) ═════════

        /// <summary>速度是否被钳制 [bodyCount] (1B, W)。CCD 判断高速 body。</summary>
        [NativeDisableUnsafePtrRestriction] public unsafe byte* IsSpeedCapped;

        // ═════════ 全局常量 (PhysicsSettings) ═════════

        /// <summary>世界重力 X (Q31.32)。</summary>
        public long GravityRawX;

        /// <summary>世界重力 Y (Q31.32)。</summary>
        public long GravityRawY;

        /// <summary>子步时间 h = Dt / SubStepCount (Q31.32)。</summary>
        public long HRaw;

        /// <summary>最大线速度平方 (Q31.32)。</summary>
        public long MaxLinVelSqRaw;

        /// <summary>最大角速度平方 (Q31.32)。</summary>
        public long MaxAngVelSqRaw;

        /// <summary>最大线速度 (Q31.32)。</summary>
        public long MaxLinVelRaw;

        /// <summary>最大角速度 (Q31.32)。</summary>
        public long MaxAngVelRaw;

        /// <summary>
        /// 对单个 body 执行速度积分 (全链路 Q31.32 定点数)。
        /// <para>功能: TGS Step 1 — Force/Gravity → Padé 阻尼 → 速度钳制。</para>
        /// <para>公式: vNew = (h * (invM * F + gScale * g)) + linDamp * vOld;
        /// wNew = (h * invI * torque) + angDamp * wOld;
        /// 然后对 vNew/wNew 做上限钳制。</para>
        /// </summary>
        public unsafe void Execute(int i)
        {
            FP h = FP.FromRaw(HRaw);
            FP one = FP.One;

            // Step 1: Padé 阻尼 — exp(-c*h) ≈ 1/(1+c*h)
            FP linDampCoeff = one / (one + h * FP.FromRaw(LinDamping[i]));
            FP angDampCoeff = one / (one + h * FP.FromRaw(AngDamping[i]));

            // Step 2: 外力+重力 → 线速度增量
            FP invMass = FP.FromRaw(InvMass[i]);
            FP gScale = FP.FromRaw(GravityScale[i]);
            FP dvx = h * (invMass * FP.FromRaw(ForceX[i]) + gScale * FP.FromRaw(GravityRawX));
            FP dvy = h * (invMass * FP.FromRaw(ForceY[i]) + gScale * FP.FromRaw(GravityRawY));

            // Step 3: 力矩 → 角速度增量
            FP invInertia = FP.FromRaw(InvInertia[i]);
            FP dw = h * invInertia * FP.FromRaw(Torque[i]);

            // Step 4: 合成 (增量 + 阻尼后旧速度)
            FP vx = dvx + linDampCoeff * FP.FromRaw(VelocityX[i]);
            FP vy = dvy + linDampCoeff * FP.FromRaw(VelocityY[i]);
            FP w = dw + angDampCoeff * FP.FromRaw(AngularVelocity[i]);

            byte capped = 0;

            // Step 5: 线速度钳制
            FP maxLinVelSq = FP.FromRaw(MaxLinVelSqRaw);
            FP speedSq = vx * vx + vy * vy;
            if (speedSq > maxLinVelSq)
            {
                FP ratio = FP.FromRaw(MaxLinVelRaw) / FP.Sqrt(speedSq);
                vx *= ratio;
                vy *= ratio;
                capped = 1;
            }

            // Step 6: 角速度钳制 (跳过 AllowFastRotation)
            FP maxAngVelSq = FP.FromRaw(MaxAngVelSqRaw);
            FP wSq = w * w;
            byte flags = Flags[i];
            bool allowFastRot = (flags & (byte)PhysBodyFlags.AllowFastRotation) != 0;
            if (wSq > maxAngVelSq && !allowFastRot)
            {
                FP absW = FP.Abs(w);
                w *= FP.FromRaw(MaxAngVelRaw) / absW;
                capped = 1;
            }

            // 写回
            VelocityX[i] = vx.RawValue;
            VelocityY[i] = vy.RawValue;
            AngularVelocity[i] = w.RawValue;
            IsSpeedCapped[i] |= capped;
        }
    }

    // ╔═══════════════════════════════════════════════════════════════════════╗
    // ║ IntegratePositionsJob — 位置积分                                     ║
    // ║ 计划: impl-m03b — M03B TGS Step 4                                  ║
    // ║ 文档: Docs/Modules/M03/IntegrateJobs.md §IntegratePositionsJob     ║
    // ║ 功能: 速度 × h → 增量位移/旋转 (per-body, Burst)                   ║
    // ╚═══════════════════════════════════════════════════════════════════════╝

    /// <summary>
    /// [BurstCompile] IJobParallelFor — 位置积分。
    /// <para>对每个 body: deltaPosition += velocity * h; deltaRotation = IntegrateRotation(deltaRotation, w*h)。</para>
    /// <para>仅操作 BodyStateSoA, 不读 BodySimSoA。Kinematic 的速度由用户设定, 积分正常累积。</para>
    /// </summary>
    [BurstCompile]
    public struct IntegratePositionsJob : IJobParallelFor
    {
        // ═════════ BodyStateSoA (W: 增量位移/旋转) ═════════

        /// <summary>增量位移 X [bodyCount] (Q31.32, R/W)。</summary>
        [NativeDisableUnsafePtrRestriction] public unsafe long* DeltaPositionX;

        /// <summary>增量位移 Y [bodyCount] (Q31.32, R/W)。</summary>
        [NativeDisableUnsafePtrRestriction] public unsafe long* DeltaPositionY;

        /// <summary>增量旋转 cos [bodyCount] (Q31.32, R/W)。</summary>
        [NativeDisableUnsafePtrRestriction] public unsafe long* DeltaRotationC;

        /// <summary>增量旋转 sin [bodyCount] (Q31.32, R/W)。</summary>
        [NativeDisableUnsafePtrRestriction] public unsafe long* DeltaRotationS;

        // ═════════ BodyStateSoA (RO: 速度) ═════════

        /// <summary>线速度 X [bodyCount] (Q31.32, RO)。</summary>
        [NativeDisableUnsafePtrRestriction] public unsafe long* VelocityX;

        /// <summary>线速度 Y [bodyCount] (Q31.32, RO)。</summary>
        [NativeDisableUnsafePtrRestriction] public unsafe long* VelocityY;

        /// <summary>角速度 [bodyCount] (Q31.32, RO)。</summary>
        [NativeDisableUnsafePtrRestriction] public unsafe long* AngularVelocity;

        // ═════════ 全局常量 ═════════

        /// <summary>子步时间 h = Dt / SubStepCount (Q31.32)。</summary>
        public long HRaw;

        /// <summary>
        /// 对单个 body 执行位置积分。
        /// <para>功能: TGS Step 4 — 速度 → 增量位移 (累加); 角速度 → 增量旋转 (合成)。</para>
        /// <para>旋转积分: deltaRot' = Normalize(deltaRot.C - hw*deltaRot.S, deltaRot.S + hw*deltaRot.C),
        /// 等效 Box2D v3 IntegrateRotation (Padé 一阶近似 + 归一化防漂移)。</para>
        /// </summary>
        public unsafe void Execute(int i)
        {
            FP h = FP.FromRaw(HRaw);

            // 增量位移累加: delta += v * h
            FP vx = FP.FromRaw(VelocityX[i]);
            FP vy = FP.FromRaw(VelocityY[i]);
            DeltaPositionX[i] = (FP.FromRaw(DeltaPositionX[i]) + vx * h).RawValue;
            DeltaPositionY[i] = (FP.FromRaw(DeltaPositionY[i]) + vy * h).RawValue;

            // 增量旋转合成: 使用 FMath.IntegrateRotation
            FP w = FP.FromRaw(AngularVelocity[i]);
            FP dAngle = w * h;
            Rot currentDeltaRot = new Rot(FP.FromRaw(DeltaRotationC[i]), FP.FromRaw(DeltaRotationS[i]));
            Rot newDeltaRot = FMath.IntegrateRotation(currentDeltaRot, dAngle);

            DeltaRotationC[i] = newDeltaRot.C.RawValue;
            DeltaRotationS[i] = newDeltaRot.S.RawValue;
        }
    }
}
