// ═══════════════════════════════════════════════════════════════════════════════
// PhysicsFieldMetaRegistration.cs
// 计划归属: impl-infra — 基础设施 (SoA 字段元数据注册)
// 计划文件: .cursor/plans/ecs_physics_full_v1_3c2cbe30.plan.md
// 对应文档: Docs/Modules/Infrastructure/BodyArchetype.md §自定义组件内存布局
// 功能概述: 在 Domain Reload 时为物理 SoA 组件填充 FieldMeta 静态查找表。
//          确保 Archetype.Create 能识别 Body 4 热路径组件的 SoA 字段数量和大小,
//          使 PhysicalComponentMemoryLayoutProvider 返回的 SoA 布局被正确应用。
//          作为 Source Generator (SoALayoutGenerator) 的运行时等价注册,
//          保证即使 Source Generator 未配置到 Physics 程序集也能正确工作。
// ═══════════════════════════════════════════════════════════════════════════════

using UnityEngine;
using CustomECS;

namespace CustomECS.Physics
{
    /// <summary>
    /// 物理 SoA 组件的 FieldMeta 手动注册。
    /// <para>在 SubsystemRegistration 阶段运行, 早于 EcsWorld 创建和 Archetype 构建。</para>
    /// <para>注册 Body 4 热路径组件 (PhysTransform / PhysMotion / PhysMassProps / PhysForceAccum)
    /// 的字段数量、字段大小和结构体内字段偏移。</para>
    /// <para>PhysBodyState 不注册 (AoS, 混合类型低频读, FieldCounts = 0)。</para>
    /// <para>Geo 组件不注册 (AoS, per-type 固定大小, NarrowPhase 读整结构体)。</para>
    /// </summary>
    internal static class PhysicsFieldMetaRegistration
    {
        /// <summary>
        /// 在 Domain Reload 时填充 FieldMeta, 使 Archetype.Create 能正确识别 SoA 组件。
        /// <para>功能: 为 Body 4 热路径组件注册 FieldCounts / FieldSizes / FieldOffsetsInStruct。</para>
        /// <para>所有 Body 4 组件字段均为 long (8B), StructLayout.Sequential 保证偏移连续。</para>
        /// <para>PhysForceAccum 仅注册 3 个 SoA 字段 (ForceX/ForceY/Torque), Pad 不参与 SoA。</para>
        /// </summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Register()
        {
            int bi;

            // ── PhysTransform: 4 fields × 8B ──
            // PosX(0) | PosY(8) | RotC(16) | RotS(24) — Sequential long layout
            bi = EcsComponentType<PhysTransform>.BitIndex;
            FieldMeta.FieldCounts[bi] = 4;
            FieldMeta.FieldSizes[bi] = new[] { 8, 8, 8, 8 };
            FieldMeta.FieldOffsetsInStruct[bi] = new[] { 0, 8, 16, 24 };

            // ── PhysMotion: 4 fields × 8B ──
            // LinVelX(0) | LinVelY(8) | AngVel(16) | GravityScale(24)
            bi = EcsComponentType<PhysMotion>.BitIndex;
            FieldMeta.FieldCounts[bi] = 4;
            FieldMeta.FieldSizes[bi] = new[] { 8, 8, 8, 8 };
            FieldMeta.FieldOffsetsInStruct[bi] = new[] { 0, 8, 16, 24 };

            // ── PhysMassProps: 4 fields × 8B ──
            // InvMass(0) | InvInertia(8) | LinDamping(16) | AngDamping(24)
            bi = EcsComponentType<PhysMassProps>.BitIndex;
            FieldMeta.FieldCounts[bi] = 4;
            FieldMeta.FieldSizes[bi] = new[] { 8, 8, 8, 8 };
            FieldMeta.FieldOffsetsInStruct[bi] = new[] { 0, 8, 16, 24 };

            // ── PhysForceAccum: 3 fields × 8B (Pad 不参与 SoA) ──
            // ForceX(0) | ForceY(8) | Torque(16) — Pad(24) 仅栈上保持 32B 对齐
            bi = EcsComponentType<PhysForceAccum>.BitIndex;
            FieldMeta.FieldCounts[bi] = 3;
            FieldMeta.FieldSizes[bi] = new[] { 8, 8, 8 };
            FieldMeta.FieldOffsetsInStruct[bi] = new[] { 0, 8, 16 };
        }
    }
}
