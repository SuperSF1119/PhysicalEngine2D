// ═══════════════════════════════════════════════════════════════════════════════
// PreSolveCallback.cs
// 计划归属: impl-m04 — M04 事件系统 (Pre-Solve 回调机制)
// 计划文件: .cursor/plans/ecs_physics_full_v1_3c2cbe30.plan.md
// 对应文档: Docs/Modules/M04/PreSolveCallback.md
// 功能概述: 提供 Pre-Solve 回调机制:
//          1. PreSolveFcn: 约束求解前允许用户检查/修改/取消接触 (ConstraintPrepare #05 调用);
//          两者都不是 "事件" (不缓冲), 而是同步回调 (FunctionPointer, Burst-safe)。
//          存储在 PhysicsWorld 的字段中, IsCreated==false 表示未注册 (跳过)。
// ═══════════════════════════════════════════════════════════════════════════════

using System.Runtime.InteropServices;
using Unity.Burst;

namespace CustomECS.Physics
{
    // ╔═══════════════════════════════════════════════════════════════════════╗
    // ║ PreSolveFcn — Pre-Solve 回调委托                                     ║
    // ║ 计划: impl-m04 — M04 Pre-Solve 回调                                 ║
    // ║ 文档: Docs/Modules/M04/PreSolveCallback.md §委托签名                ║
    // ║ 功能: 约束求解前 ConstraintPrepare #05 每接触调用一次 (非每子步),    ║
    // ║       返回 false 跳过该接触的约束构建 (不影响后续帧)                 ║
    // ╚═══════════════════════════════════════════════════════════════════════╝

    /// <summary>
    /// Pre-Solve 回调委托。在 ConstraintPrepare (#05) 阶段每帧调用一次 (非每子步)。
    /// <para>返回 false 可跳过本帧该接触的约束构建 (不影响下帧)。</para>
    /// <para>manifold 为 ref, 高级用法可修改法线/接触点 (单向平台等)。</para>
    /// <para>用户实现必须标记 [BurstCompile] + [AOT.MonoPInvokeCallback]。</para>
    /// </summary>
    /// <param name="shapeIdA">碰撞对 Shape A 的句柄</param>
    /// <param name="shapeIdB">碰撞对 Shape B 的句柄</param>
    /// <param name="manifold">碰撞流形 (ref, 可修改法线/接触点)</param>
    /// <returns>true = 正常构建约束并求解; false = 跳过该接触</returns>
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    public unsafe delegate bool PreSolveDelegate(
        ShapeHandle* shapeIdA,
        ShapeHandle* shapeIdB,
        Manifold* manifold);

    // ╔═══════════════════════════════════════════════════════════════════════╗
    // ║ PhysicsCallbacksM04 — M04 回调注册 API (静态工具)                    ║
    // ║ 计划: impl-m04 — M04 回调注册                                        ║
    // ║ 文档: Docs/Modules/M04/PreSolveCallback.md §注册 API                ║
    // ║ 功能: 设置/清除 PhysicsWorld 上的 PreSolve 回调                      ║
    // ╚═══════════════════════════════════════════════════════════════════════╝

    /// <summary>
    /// M04 回调注册工具。提供 PreSolve + CustomFilter 回调的设置/清除方法。
    /// <para>回调仅在 Step 外注册/清除。Step 期间 PhysicsWorld.IsLocked 为 true 时禁止修改。</para>
    /// </summary>
    public static class PhysicsCallbacksM04
    {
        // ════════════════════════════════════════════════════════════════════
        //  Pre-Solve 回调 (ConstraintPrepare #05)
        // ════════════════════════════════════════════════════════════════════

        /// <summary>
        /// 设置 Pre-Solve 回调。传 default (IsCreated==false) 可清除回调。
        /// <para>功能: 注册用户 Pre-Solve 逻辑 — ConstraintPrepare #05 在构建约束前对每个
        /// EnablePreSolveEvents 的接触调用, 返回 false 跳过该接触的约束构建。</para>
        /// <para>仅在 Step 外调用。Burst 编译的静态方法通过 BurstCompiler.CompileFunctionPointer 获得。</para>
        /// </summary>
        /// <param name="world">物理世界引用</param>
        /// <param name="callback">Burst 兼容的函数指针, 或 default 清除</param>
        public static void SetPreSolveCallback(
            ref PhysicsWorld world,
            FunctionPointer<PreSolveDelegate> callback)
        {
            world.PreSolveCallback = callback;
        }

        /// <summary>
        /// 清除 Pre-Solve 回调。等价于 SetPreSolveCallback(ref world, default)。
        /// <para>功能: 移除 Pre-Solve 回调, 所有接触恢复正常求解。</para>
        /// </summary>
        /// <param name="world">物理世界引用</param>
        public static void ClearPreSolveCallback(ref PhysicsWorld world)
        {
            world.PreSolveCallback = default;
        }

        // ════════════════════════════════════════════════════════════════════
        //  Custom Filter 回调 (NarrowPhase #02)
        // ════════════════════════════════════════════════════════════════════

        /// <summary>
        /// 设置自定义碰撞过滤回调。传 default (IsCreated==false) 可清除回调。
        /// <para>功能: 注册用户自定义过滤逻辑 — NarrowPhasePerCellJob 在 FixedFilter Bits
        /// 通过后对每个候选碰撞对额外调用, 返回 false 跳过该碰撞对。</para>
        /// <para>典型用途: 单向碰撞、特定 Entity 对排除、游戏逻辑过滤。</para>
        /// <para>仅在 Step 外调用。Burst 编译的静态方法通过 BurstCompiler.CompileFunctionPointer 获得。</para>
        /// </summary>
        /// <param name="world">物理世界引用</param>
        /// <param name="callback">Burst 兼容的函数指针, 或 default 清除</param>
        public static void SetCustomFilterCallback(
            ref PhysicsWorld world,
            FunctionPointer<CustomFilterDelegate> callback)
        {
            world.CustomFilterCallback = callback;
        }

        /// <summary>
        /// 清除自定义碰撞过滤回调。等价于 SetCustomFilterCallback(ref world, default)。
        /// <para>功能: 移除自定义过滤, 仅使用 FixedFilter Bits 标准过滤。</para>
        /// </summary>
        /// <param name="world">物理世界引用</param>
        public static void ClearCustomFilterCallback(ref PhysicsWorld world)
        {
            world.CustomFilterCallback = default;
        }
    }
}
