// ═══════════════════════════════════════════════════════════════════════════════
// PhysicsCallbacks.cs
// 计划归属: impl-infra — 基础设施 (回调委托类型定义)
// 计划文件: .cursor/plans/ecs_physics_full_v1_3c2cbe30.plan.md
// 对应文档: Docs/Modules/Infrastructure/PhysicsWorld.md §Callbacks
// 功能概述: 定义 PhysicsWorld 使用的 Burst 兼容回调委托类型。
//          CustomFilterDelegate — 自定义碰撞过滤回调;
//          FrictionMixDelegate — 自定义摩擦混合回调;
//          RestitutionMixDelegate — 自定义弹性混合回调。
// ═══════════════════════════════════════════════════════════════════════════════

using System.Runtime.InteropServices;
using Unity.Burst;

namespace CustomECS.Physics
{
    /// <summary>
    /// 自定义碰撞过滤回调委托。NarrowPhase 在 FixedFilter Bits 通过后额外调用。
    /// <para>返回 true 表示允许碰撞, false 表示跳过此碰撞对。</para>
    /// <para>由 PhysicsWorld.CustomFilterCallback 持有, 通过 FunctionPointer 包装。</para>
    /// <para>对应文档: Docs/Modules/M04/PreSolveCallback.md §CustomFilterFcn</para>
    /// </summary>
    /// <param name="shapeA">Shape A 的完整句柄 (含 EntityIndex, SlotIndex, WorldIndex, Revision)</param>
    /// <param name="shapeB">Shape B 的完整句柄 (含 EntityIndex, SlotIndex, WorldIndex, Revision)</param>
    /// <returns>true = 允许碰撞, false = 跳过</returns>
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    public unsafe delegate bool CustomFilterDelegate(ShapeHandle* shapeA, ShapeHandle* shapeB);

    /// <summary>
    /// 自定义摩擦混合回调委托。MergeContactsJob 在创建新 Contact 时调用。
    /// <para>未注册时使用默认 sqrt(frictionA * frictionB)。</para>
    /// <para>materialIdA/B 来自 SurfaceMaterial.UserMaterialId (存储在 ShapeCold.UserId),
    /// 允许用户按材质类型 (冰面/橡胶/金属) 自定义混合逻辑。</para>
    /// </summary>
    /// <param name="frictionA">Shape A 的摩擦系数 (FP.RawValue Q31.32)</param>
    /// <param name="materialIdA">Shape A 的用户材质 ID (SurfaceMaterial.UserMaterialId)</param>
    /// <param name="frictionB">Shape B 的摩擦系数 (FP.RawValue Q31.32)</param>
    /// <param name="materialIdB">Shape B 的用户材质 ID (SurfaceMaterial.UserMaterialId)</param>
    /// <returns>混合后的摩擦系数 (FP.RawValue Q31.32)</returns>
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    public delegate long FrictionMixDelegate(
        long frictionA, ulong materialIdA,
        long frictionB, ulong materialIdB);

    /// <summary>
    /// 自定义弹性混合回调委托。MergeContactsJob 在创建新 Contact 时调用。
    /// <para>未注册时使用默认 max(restitutionA, restitutionB)。</para>
    /// <para>materialIdA/B 来自 SurfaceMaterial.UserMaterialId,
    /// 允许用户按材质类型自定义弹性混合逻辑。</para>
    /// </summary>
    /// <param name="restitutionA">Shape A 的弹性系数 (FP.RawValue Q31.32)</param>
    /// <param name="materialIdA">Shape A 的用户材质 ID (SurfaceMaterial.UserMaterialId)</param>
    /// <param name="restitutionB">Shape B 的弹性系数 (FP.RawValue Q31.32)</param>
    /// <param name="materialIdB">Shape B 的用户材质 ID (SurfaceMaterial.UserMaterialId)</param>
    /// <returns>混合后的弹性系数 (FP.RawValue Q31.32)</returns>
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    public delegate long RestitutionMixDelegate(
        long restitutionA, ulong materialIdA,
        long restitutionB, ulong materialIdB);
}
