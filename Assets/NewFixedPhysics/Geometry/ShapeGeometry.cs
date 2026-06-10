// ═══════════════════════════════════════════════════════════════════════════════
// ShapeGeometry.cs
// 计划归属: impl-m01 — M01 碰撞层过滤 (SurfaceMaterial 为 M01 贡献)
// 计划文件: .cursor/plans/ecs_physics_full_v1_3c2cbe30.plan.md
// 对应文档: Docs/Modules/M01/SurfaceMaterial.md
// 功能概述: 碰撞形状的表面材质定义。用户 API 值类型 (40B, 含 UserMaterialId)。
//          ShapeDef 传入 / SetMaterial API 写入。
//          存储位置: 4 个 FP 字段 → Companion ShapeMat, UserMaterialId → Companion ShapeCold.UserId。
//          后续 M02 将在此文件中追加形状几何类型定义 (Circle/Capsule/Polygon/Segment)。
// ═══════════════════════════════════════════════════════════════════════════════

using System.Runtime.InteropServices;
namespace CustomECS.Physics
{
    // ╔═══════════════════════════════════════════════════════════════════════╗
    // ║ SurfaceMaterial — 碰撞表面材质                                      ║
    // ║ 功能: 定义碰撞形状的物理表面属性 (摩擦/弹性/滚动阻力/传送带速度)     ║
    // ║ 对标 Box2D v3 b2SurfaceMaterial                                    ║
    // ║ 对应文档: Docs/Modules/M01/SurfaceMaterial.md                      ║
    // ╚═══════════════════════════════════════════════════════════════════════╝

    /// <summary>
    /// 碰撞表面材质。定义碰撞形状的物理表面属性。
    /// <para>40B = Friction(8B) + Restitution(8B) + RollingResistance(8B) + TangentSpeed(8B) + UserMaterialId(8B)</para>
    /// <para>当两个 Shape 碰撞时, NarrowPhase 将双方材质通过 FrictionRestitutionMix 混合为 ContactSim 的实际碰撞参数。</para>
    /// <para>存储映射: Friction/Restitution/RollingResistance/TangentSpeed → Companion ShapeMat (32B),
    /// UserMaterialId → Companion ShapeCold.UserId (8B)。</para>
    /// <para>运行时通过 SetMaterial() 直接写入 Companion Chunk, 下一帧立即生效, 无 Archetype 迁移。</para>
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct SurfaceMaterial
    {
        /// <summary>
        /// 库仑摩擦系数 (Q31.32, [0,1])。控制接触面的滑动阻力。越大越难滑动。
        /// <para>约束求解器中: |tangentImpulse| &lt;= friction * normalImpulse。</para>
        /// <para>混合算法: sqrt(frictionA * frictionB) (几何平均, 可通过回调替代)。</para>
        /// <para>功能: 接触摩擦参数 — Phase B Gather → ContactSim.Friction</para>
        /// </summary>
        public FP Friction;

        /// <summary>
        /// 恢复系数 (弹性) (Q31.32, [0,1])。0=完全非弹性 (不反弹), 1=完全弹性 (完美反弹)。
        /// <para>仅当相对法向速度超过 PhysicsSettings.RestitutionThreshold 时生效。</para>
        /// <para>混合算法: max(restitutionA, restitutionB) (取较大者, 可通过回调替代)。</para>
        /// <para>功能: 弹性恢复参数 — RestitutionSystem #07 施加恢复冲量</para>
        /// </summary>
        public FP Restitution;

        /// <summary>
        /// 滚动阻力 (Q31.32, [0,1])。抵抗圆形/胶囊体纯滚动运动的角冲量。
        /// <para>在约束求解时作为额外的角约束施加。</para>
        /// <para>混合算法: sqrt(rollingA * rollingB) (几何平均)。</para>
        /// <para>功能: 滚动阻力参数 — ConstraintPrepare #05 角约束构建</para>
        /// </summary>
        public FP RollingResistance;

        /// <summary>
        /// 传送带切向速度 (Q31.32, m/s)。非零时接触面表现为传送带,
        /// 推动物体沿切线方向运动。
        /// <para>约束求解器中修改切向约束的目标速度为 TangentSpeed 而非 0。</para>
        /// <para>混合算法: speedA + speedB (速度叠加)。</para>
        /// <para>功能: 传送带效果参数 — SolveBiased/SolveUnbiased 切向约束目标速度</para>
        /// </summary>
        public FP TangentSpeed;

        /// <summary>
        /// 用户自定义材质 ID。传递给自定义摩擦/恢复系数混合回调, 用于区分材质类型。
        /// <para>存储位置: Companion ShapeCold.UserId (低频访问, 仅自定义回调需要)。</para>
        /// <para>功能: 自定义混合回调的材质标识 — 冰面/橡胶/金属等材质类型区分</para>
        /// </summary>
        public ulong UserMaterialId;

        /// <summary>
        /// 创建默认材质: friction=0.6, 其余=0。模拟中等粗糙度的表面 (如木材、混凝土)。
        /// <para>功能: 标准默认材质 — 适用于大多数场景的合理默认值。</para>
        /// </summary>
        public static SurfaceMaterial Default => new SurfaceMaterial
        {
            Friction = FP.EN1 * 6, // 0.6
            Restitution = FP.Zero,
            RollingResistance = FP.Zero,
            TangentSpeed = FP.Zero,
            UserMaterialId = 0,
        };
    }
}
