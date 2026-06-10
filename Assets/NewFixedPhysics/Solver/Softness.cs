// ═══════════════════════════════════════════════════════════════════════════════
// Softness.cs
// 计划归属: impl-m03b — M03B TGS 子步求解 + 图着色
// 计划文件: .cursor/plans/ecs_physics_full_v1_3c2cbe30.plan.md
// 对应文档: Docs/Modules/M03/Softness.md
// 功能概述: TGS 软约束参数三元组, 替代传统 Baumgarte 稳定化。
//          使用隐式弹簧-阻尼模型将约束求解产生的位置校正平滑化。
//          24B (3 × FP), 栈变量传递, 零堆分配。
//          由 ContactSolverContext 持有, 供 SolveBiased 阶段使用。
// ═══════════════════════════════════════════════════════════════════════════════

using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Unity.Burst;

namespace CustomECS.Physics
{
    /// <summary>
    /// 软约束参数三元组。控制 TGS 偏置求解的收敛行为, 替代传统 Baumgarte 位置校正。
    /// <para>BiasRate: 分离误差 → 偏置速度的比率 (类似弹簧刚度, s*BiasRate = 偏置速度)。</para>
    /// <para>MassScale: 有效质量缩放 (1 = 刚性, &lt;1 = 柔性, 降低单次冲量幅度)。</para>
    /// <para>ImpulseScale: 冲量累积缩放 (0 = 无累积修正, &gt;0 = 抑制过冲)。</para>
    /// <para>分离状态三分支:
    /// (1) s&gt;0 投机分离: bias=s*invH, massScale=1, impulseScale=0;
    /// (2) s≤0 穿透 biased: bias=max(BiasRate*s, -PushOutVelocity), massScale=MassScale, impulseScale=ImpulseScale;
    /// (3) s≤0 穿透 unbiased: bias=0, massScale=1, impulseScale=0。</para>
    /// <para>参考: Erin Catto "Solver2D" softness model。</para>
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct Softness
    {
        /// <summary>偏置比率 (Q31.32)。s * BiasRate = 偏置速度 (穿透校正)。
        /// <para>功能: SolveBiased — 控制穿透→速度修正的响应灵敏度。</para></summary>
        public FP BiasRate;

        /// <summary>有效质量缩放 (Q31.32)。1.0 = 刚性; &lt;1 = 柔性。
        /// <para>功能: SolveBiased — effectiveMass *= MassScale, 降低单次冲量使收敛更平滑。</para></summary>
        public FP MassScale;

        /// <summary>冲量累积缩放 (Q31.32)。0 = 无修正; &gt;0 = 抑制过冲。
        /// <para>功能: SolveBiased — impulseCorrection = ImpulseScale * totalNormalImpulse, 负反馈。</para></summary>
        public FP ImpulseScale;

        /// <summary>
        /// 根据赫兹频率和阻尼比计算软约束三元组。
        /// <para>推导 (隐式弹簧-阻尼):
        ///   omega = 2 * pi * hertz;
        ///   d = 2 * dampingRatio * omega (阻尼系数);
        ///   k = omega * omega (弹簧刚度);
        ///   softness = 1 / (h*d + h*h*k);
        ///   BiasRate = h * k * softness;
        ///   MassScale = d * softness;
        ///   ImpulseScale = h * k * softness。</para>
        /// <para>注: BiasRate == ImpulseScale (数学上等价, 分别命名便于语义理解)。</para>
        /// </summary>
        /// <param name="hertz">约束频率 Hz (30~120 typical, 越高越刚)。
        /// dynamic-dynamic 用 ContactHertz, dynamic-static 用 2×ContactHertz。</param>
        /// <param name="dampingRatio">阻尼比 (1.0 = 临界阻尼)</param>
        /// <param name="h">子步时间步长 (dt / subStepCount)</param>
        /// <returns>计算后的 Softness 参数</returns>
        [BurstCompile]
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Softness MakeSoft(FP hertz, FP dampingRatio, FP h)
        {
            if (hertz.RawValue == 0)
                return MakeHard();

            FP omega = FP.PiTimes2 * hertz;
            FP d = (FP)2 * dampingRatio * omega;
            FP k = omega * omega;

            FP hd = h * d;
            FP hhk = h * h * k;
            FP denom = hd + hhk;

            if (denom.RawValue == 0)
                return MakeHard();

            FP softness = FP.One / denom;
            FP hk = h * k;
            FP biasRate = hk * softness;
            FP massScale = d * softness;

            return new Softness
            {
                BiasRate = biasRate,
                MassScale = massScale,
                ImpulseScale = biasRate,
            };
        }

        /// <summary>
        /// 返回硬约束参数 (BiasRate=0.3, MassScale=1, ImpulseScale=0)。
        /// <para>功能: 用于不需要软化的约束 (如关节极限、hertz=0 的退化情况)。</para>
        /// <para>BiasRate=0.3: 保留适度的穿透修正; MassScale=1: 全刚性; ImpulseScale=0: 无累积修正。</para>
        /// </summary>
        /// <returns>硬约束 Softness 参数</returns>
        [BurstCompile]
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Softness MakeHard()
        {
            return new Softness
            {
                BiasRate = FP.EN1 * 3,
                MassScale = FP.One,
                ImpulseScale = FP.Zero,
            };
        }
    }
}
