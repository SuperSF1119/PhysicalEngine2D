// ═══════════════════════════════════════════════════════════════════════════════
// CollisionFilter.cs
// 计划归属: impl-m01 — M01 碰撞层过滤
// 计划文件: .cursor/plans/ecs_physics_full_v1_3c2cbe30.plan.md
// 对应文档: Docs/Modules/Module_01_CollisionFilter.md
//          Docs/Modules/M01/FixedFilter.md
//          Docs/Modules/M01/FixedQueryFilter.md
//          Docs/Modules/M01/CollisionFilterFunc.md
//          Docs/Modules/M01/FrictionRestitutionMix.md
// 功能概述: M01 碰撞层过滤模块实现。
//          FixedFilter — 碰撞过滤器 (Category/Mask/Group 三级过滤)
//          FixedQueryFilter — 世界查询精简过滤器 (仅 Category/Mask)
//          CollisionFilterFunc — 4 个无状态碰撞过滤判定静态函数
//          FrictionRestitutionMix — 4 个材质混合静态函数
// ═══════════════════════════════════════════════════════════════════════════════

using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using CustomECS;
using Unity.Burst;
using Unity.Collections.LowLevel.Unsafe;

namespace CustomECS.Physics
{
    // ╔═══════════════════════════════════════════════════════════════════════╗
    // ║ FixedFilter — 碰撞过滤器值类型                                      ║
    // ║ 功能: 32 个碰撞层 (uint) + 16-bit 碰撞组索引                        ║
    // ║ 对标 Box2D v3 b2Filter (位宽缩减优化: 20B→12B, 节省 10B/shape)      ║
    // ║ 对应文档: Docs/Modules/M01/FixedFilter.md                           ║
    // ╚═══════════════════════════════════════════════════════════════════════╝

    /// <summary>
    /// 碰撞过滤器。32 个碰撞层 (uint) + 16-bit 碰撞组索引。
    /// <para>逻辑 10 bytes (4+4+2), 物理 12 bytes (CLR 对齐到 4B 边界)。</para>
    /// <para>相比 Box2D 原版 (ulong category/mask + int group = 20B),
    /// 节省 10B/shape, 且 32 个碰撞层对 2D 游戏完全足够。</para>
    /// <para>过滤规则 (优先级从高到低):</para>
    /// <para>1. GroupIndex 优先: 同组正值=强制碰撞, 同组负值=强制不碰撞</para>
    /// <para>2. 不同组或组为 0: 回退到 CategoryBits/MaskBits 双向位掩码检查</para>
    /// <para>存储位置: Companion Chunk ShapeBP 组件 (SoA 拆分: CategoryBits + MaskBits + GroupIndex)</para>
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct FixedFilter
    {
        /// <summary>
        /// 分类位掩码 (32 bit)。标识此 Shape 所属的碰撞类别。
        /// <para>功能: BroadPhase/NarrowPhase 碰撞过滤 — 与对方 MaskBits 进行 AND 测试</para>
        /// </summary>
        public uint CategoryBits;

        /// <summary>
        /// 掩码位掩码 (32 bit)。标识此 Shape 可与哪些类别发生碰撞。
        /// <para>功能: BroadPhase/NarrowPhase 碰撞过滤 — 与对方 CategoryBits 进行 AND 测试</para>
        /// </summary>
        public uint MaskBits;

        /// <summary>
        /// 碰撞组索引 (16 bit)。优先级高于 category/mask。
        /// <para>0 = 使用 category/mask 规则。</para>
        /// <para>正值 = 相同正组号的形状始终碰撞 (忽略 category/mask)。</para>
        /// <para>负值 = 相同负组号的形状永不碰撞 (忽略 category/mask)。</para>
        /// <para>不同组号 = 回退到 category/mask 规则。</para>
        /// <para>功能: NarrowPhase 碰撞过滤 — GroupIndex 优先于 Bits 判断</para>
        /// </summary>
        public short GroupIndex;

        /// <summary>
        /// 创建默认过滤器: category=0x0001 (第 0 层), mask=all (与所有层碰撞), group=0 (无组)。
        /// <para>功能: 标准默认碰撞配置 — 属于第 0 层, 可与所有层碰撞, 不使用组过滤。</para>
        /// </summary>
        public static FixedFilter Default => new FixedFilter
        {
            CategoryBits = 0x0001u,
            MaskBits = uint.MaxValue,
            GroupIndex = 0,
        };

        /// <summary>
        /// 创建指定 category 和 mask 的过滤器 (group=0)。
        /// <para>常用场景: 分配碰撞层但不使用 GroupIndex。</para>
        /// <para>功能: 便捷工厂方法 — 仅指定碰撞层, 无组过滤。</para>
        /// </summary>
        /// <param name="category">该形状的碰撞类别位 (32-bit, 例: 0x0001=玩家, 0x0002=敌人)</param>
        /// <param name="mask">该形状允许碰撞的类别掩码位 (32-bit, 例: 0x0002=只碰敌人)</param>
        /// <returns>填充了 category/mask 的过滤器实例 (GroupIndex=0)</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FixedFilter Create(uint category, uint mask)
        {
            return new FixedFilter
            {
                CategoryBits = category,
                MaskBits = mask,
                GroupIndex = 0,
            };
        }

        /// <summary>
        /// 创建完整过滤器, 包含 category/mask/groupIndex 三级参数。
        /// <para>功能: 完整工厂方法 — 同时指定碰撞层和组过滤。</para>
        /// </summary>
        /// <param name="category">碰撞类别位 (32-bit)</param>
        /// <param name="mask">碰撞掩码位 (32-bit)</param>
        /// <param name="groupIndex">碰撞组索引 (0=无组, 正=强制碰撞, 负=强制不碰撞)</param>
        /// <returns>填充了全部过滤参数的实例</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FixedFilter Create(uint category, uint mask, short groupIndex)
        {
            return new FixedFilter
            {
                CategoryBits = category,
                MaskBits = mask,
                GroupIndex = groupIndex,
            };
        }
    }

    // ╔═══════════════════════════════════════════════════════════════════════╗
    // ║ FixedQueryFilter — 世界查询精简过滤器                               ║
    // ║ 功能: 仅 Category/Mask, 不含 GroupIndex (查询不涉及组逻辑)          ║
    // ║ 对标 Box2D v3 b2QueryFilter                                        ║
    // ║ 对应文档: Docs/Modules/M01/FixedQueryFilter.md                     ║
    // ╚═══════════════════════════════════════════════════════════════════════╝

    /// <summary>
    /// 世界查询专用精简过滤器 (8 bytes)。
    /// <para>仅含 CategoryBits + MaskBits, 不含 GroupIndex (查询不涉及形状成组逻辑)。</para>
    /// <para>用于 WorldQuery API: RayCast / OverlapAABB / ShapeCast / OverlapPoint。</para>
    /// <para>是 FixedFilter 的子集, 可通过 FromFilter() 从完整过滤器构造。</para>
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct FixedQueryFilter
    {
        /// <summary>
        /// 查询者自身的碰撞类别位 (32 层)。
        /// <para>功能: WorldQuery 过滤 — 与目标 Shape 的 MaskBits 进行 AND 测试</para>
        /// </summary>
        public uint CategoryBits;

        /// <summary>
        /// 查询可以命中哪些类别的掩码位 (32 层)。
        /// <para>功能: WorldQuery 过滤 — 与目标 Shape 的 CategoryBits 进行 AND 测试</para>
        /// </summary>
        public uint MaskBits;

        /// <summary>
        /// 默认查询过滤器: category=0x0001, mask=all。可命中所有 Shape。
        /// <para>功能: 标准查询配置 — 不过滤任何碰撞层。</para>
        /// </summary>
        public static FixedQueryFilter Default => new FixedQueryFilter
        {
            CategoryBits = 0x0001u,
            MaskBits = uint.MaxValue,
        };

        /// <summary>
        /// 创建指定 category/mask 的查询过滤器。
        /// <para>功能: 便捷工厂方法 — 指定查询者的碰撞层和命中掩码。</para>
        /// </summary>
        /// <param name="category">查询者的碰撞类别位</param>
        /// <param name="mask">查询可命中的碰撞类别掩码</param>
        /// <returns>填充了 category/mask 的查询过滤器实例</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FixedQueryFilter Create(uint category, uint mask)
        {
            return new FixedQueryFilter
            {
                CategoryBits = category,
                MaskBits = mask,
            };
        }

        /// <summary>
        /// 从完整 FixedFilter 构造查询过滤器 (丢弃 GroupIndex)。
        /// <para>用途: 以某个 Shape 的碰撞层配置发起查询。</para>
        /// <para>功能: 派生构造 — 将 Shape 的过滤器降级为查询过滤器。</para>
        /// </summary>
        /// <param name="filter">源碰撞过滤器</param>
        /// <returns>仅含 category/mask 的查询过滤器</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FixedQueryFilter FromFilter(in FixedFilter filter)
        {
            return new FixedQueryFilter
            {
                CategoryBits = filter.CategoryBits,
                MaskBits = filter.MaskBits,
            };
        }
    }

    // ╔═══════════════════════════════════════════════════════════════════════╗
    // ║ CollisionFilterFunc — 碰撞过滤判定函数集合                          ║
    // ║ 功能: 4 个无状态静态函数, 覆盖管线中全部过滤判定位置                  ║
    // ║ 特性: [BurstCompile] + [AggressiveInlining], 零分配/零虚调用        ║
    // ║ 对应文档: Docs/Modules/M01/CollisionFilterFunc.md                   ║
    // ╚═══════════════════════════════════════════════════════════════════════╝

    /// <summary>
    /// 碰撞过滤判定函数集合。提供 4 个无状态静态函数, 覆盖物理管线中所有需要过滤判定的位置。
    /// <para>设计原则: 零分配、零虚调用、Burst 可编译。BroadPhase 热路径保持无分支以支持 SIMD 向量化。</para>
    /// <para>方法概览:</para>
    /// <para>- ShouldCollideFast: BroadPhase Phase B 热路径, 仅 category/mask, 无分支 (~5 cycles/pair)</para>
    /// <para>- ShouldCollideFull: NarrowPhase 入口, category/mask + GroupIndex, 1 branch</para>
    /// <para>- ShouldQueryHit: WorldQuery 过滤, QueryFilter vs Shape, 无分支</para>
    /// <para>- ShouldCollideConnected: NarrowPhase 入口, Joint 连接体检查 (M05 依赖)</para>
    /// </summary>
    [BurstCompile]
    public static class CollisionFilterFunc
    {
        /// <summary>
        /// BroadPhase 快速过滤。仅检查 category/mask 位掩码, 无分支, SIMD 友好。
        /// <para>在 PairFindingJob 的 per-Cell 双树遍历中内联调用。</para>
        /// <para>使用非短路 AND (&amp;) 而非短路 AND (&amp;&amp;) 以消除分支指令。</para>
        /// <para>功能: BroadPhase Phase B 热路径碰撞过滤 — 快速排除不可能碰撞的形状对</para>
        /// </summary>
        /// <param name="categoryA">Shape A 的碰撞类别位</param>
        /// <param name="maskA">Shape A 的碰撞掩码位</param>
        /// <param name="categoryB">Shape B 的碰撞类别位</param>
        /// <param name="maskB">Shape B 的碰撞掩码位</param>
        /// <returns>true = 可能碰撞 (需进一步窄相检查), false = 一定不碰撞</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool ShouldCollideFast(
            uint categoryA, uint maskA,
            uint categoryB, uint maskB)
        {
            // 双向位掩码交叉测试:
            //   A 的类别必须在 B 的掩码中, 且 B 的类别必须在 A 的掩码中。
            //   使用 & (bitwise AND) 而非 && (logical AND) 避免短路分支。
            return (categoryA & maskB) != 0 & (categoryB & maskA) != 0;
        }

        /// <summary>
        /// NarrowPhase 完整过滤。在 ShouldCollideFast 已通过的候选对上执行。
        /// <para>增加 GroupIndex 三级优先级检查: 同组正值=强制碰撞, 同组负值=强制不碰撞。</para>
        /// <para>候选对数量远小于 BroadPhase slot 总数, 1 branch 成本可接受。</para>
        /// <para>功能: NarrowPhase 入口完整碰撞过滤 — GroupIndex 优先 + category/mask 回退</para>
        /// </summary>
        /// <param name="categoryA">Shape A 碰撞类别位</param>
        /// <param name="maskA">Shape A 碰撞掩码位</param>
        /// <param name="groupA">Shape A 碰撞组索引</param>
        /// <param name="categoryB">Shape B 碰撞类别位</param>
        /// <param name="maskB">Shape B 碰撞掩码位</param>
        /// <param name="groupB">Shape B 碰撞组索引</param>
        /// <returns>true = 应该碰撞, false = 被过滤器拒绝</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool ShouldCollideFull(
            uint categoryA, uint maskA, short groupA,
            uint categoryB, uint maskB, short groupB)
        {
            // GroupIndex 优先级最高: 同组且非零时直接决定
            if (groupA == groupB && groupA != 0)
                return groupA > 0; // 正组=强制碰撞, 负组=强制不碰撞

            // 不同组或组为 0: 回退到 category/mask 双向位掩码测试
            return (categoryA & maskB) != 0 & (categoryB & maskA) != 0;
        }

        /// <summary>
        /// 世界查询过滤。QueryFilter 与 Shape 的 category/mask 双向检查, 无分支。
        /// <para>用于 WorldQuery API 的 per-Cell BVH 遍历回调: RayCast / OverlapAABB / ShapeCast / OverlapPoint。</para>
        /// <para>功能: WorldQuery 过滤 — 查询者 vs 目标 Shape 的双向位掩码测试</para>
        /// </summary>
        /// <param name="queryCat">查询者的碰撞类别位</param>
        /// <param name="queryMask">查询者的碰撞掩码位</param>
        /// <param name="shapeCat">目标 Shape 的碰撞类别位</param>
        /// <param name="shapeMask">目标 Shape 的碰撞掩码位</param>
        /// <returns>true = 查询命中, false = 被过滤</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool ShouldQueryHit(
            uint queryCat, uint queryMask,
            uint shapeCat, uint shapeMask)
        {
            // 与 ShouldCollideFast 完全相同的双向位掩码逻辑
            return (queryCat & shapeMask) != 0 & (shapeCat & queryMask) != 0;
        }

        /// <summary>
        /// 检查被 Joint 连接的两个 Body 的 Shape 是否应跳过碰撞。
        /// <para>遍历 bodyA 的关节链表 (jointKey = jointId&lt;&lt;1|edge), 若存在连接 bodyB 且
        /// <see cref="JointUserFlags.CollideConnected"/> 未置位, 返回 false (不碰撞)。</para>
        /// <para>功能: NarrowPhase 入口 Joint 连接体过滤 — impl-m05 完整实现。</para>
        /// </summary>
        /// <param name="bodyIndexA">Body A 的实体索引 (EntityIndex)</param>
        /// <param name="bodyIndexB">Body B 的实体索引 (EntityIndex)</param>
        /// <param name="headJointKeyA">Body A 的 HeadJointKey (从 BodyColdData 读取, -1=无关节)</param>
        /// <param name="jointStore">关节存储引用 (M05 JointStore)</param>
        /// <returns>true = 允许碰撞, false = 被 Joint 禁止碰撞</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static unsafe bool ShouldCollideConnected(
            int bodyIndexA, int bodyIndexB,
            int headJointKeyA, ref JointStore jointStore)
        {
            if (headJointKeyA == -1)
                return true;

            int* edgeNext = (int*)jointStore.GlobalJointBlock.GetArrayRaw(JointGlobalFields.EdgeNextKeys);
            int* edgeBodies = (int*)jointStore.GlobalJointBlock.GetArrayRaw(JointGlobalFields.EdgeBodies);
            int* poolTypes = (int*)jointStore.GlobalJointBlock.GetArrayRaw(JointGlobalFields.PoolJointType);
            int* poolLocals = (int*)jointStore.GlobalJointBlock.GetArrayRaw(JointGlobalFields.PoolLocalIndex);

            for (int key = headJointKeyA; key != -1;)
            {
                int jid = key >> 1;
                int edge = key & 1;
                int ea = edgeBodies[jid * 2 + 0];
                int eb = edgeBodies[jid * 2 + 1];
                int other = edge == 0 ? eb : ea;
                if (other == bodyIndexB)
                {
                    JointType jt = (JointType)poolTypes[jid];
                    int pl = poolLocals[jid];
                    SideStoreBlock* pool = JointStore.GetPoolPointer(ref jointStore, jt);
                    int fl = ((int*)pool->GetArrayRaw(JointPoolCommonFields.Flags))[pl];
                    if ((fl & (int)JointUserFlags.CollideConnected) == 0)
                        return false;
                }
                key = edgeNext[jid * 2 + edge];
            }

            return true;
        }
    }

    // ╔═══════════════════════════════════════════════════════════════════════╗
    // ║ FrictionRestitutionMix — 材质混合函数集合                            ║
    // ║ 功能: 4 个无状态静态函数, NarrowPhase 创建/更新 Contact 时混合材质    ║
    // ║ 特性: [BurstCompile] + [AggressiveInlining], 可被 FunctionPointer  ║
    // ║        回调替代                                                     ║
    // ║ 对应文档: Docs/Modules/M01/FrictionRestitutionMix.md               ║
    // ╚═══════════════════════════════════════════════════════════════════════╝

    /// <summary>
    /// 碰撞材质混合函数集合。当 NarrowPhase 创建或更新 Contact 时,
    /// 将两个碰撞 Shape 的表面材质混合为 ContactSim 的实际碰撞参数。
    /// <para>默认混合函数为纯数学运算, Burst 内联。</para>
    /// <para>可通过 PhysicsWorld 上注册的 FunctionPointer 回调替代默认混合逻辑。</para>
    /// <para>方法概览:</para>
    /// <para>- MixFriction: sqrt(a*b) 几何平均 (对标 Box2D v3)</para>
    /// <para>- MixRestitution: max(a,b) 取较大值 (对标 Box2D v3)</para>
    /// <para>- MixRollingResistance: sqrt(a*b) 几何平均</para>
    /// <para>- MixTangentSpeed: a+b 传送带速度叠加</para>
    /// </summary>
    [BurstCompile]
    public static class FrictionRestitutionMix
    {
        /// <summary>
        /// 默认摩擦混合: 几何平均 sqrt(frictionA * frictionB)。
        /// <para>物理意义: 两个表面的摩擦力取决于双方材质的综合效果。
        /// 几何平均使得一个光滑表面 (friction=0.1) 与任何表面碰撞都会产生较低摩擦。</para>
        /// <para>可被替代: 当 PhysicsWorld.FrictionCallback.IsCreated 时, NarrowPhase 调用回调而非此方法。</para>
        /// <para>功能: 摩擦系数混合 — NarrowPhase 创建 ContactSim 时调用</para>
        /// </summary>
        /// <param name="frictionA">Shape A 的摩擦系数 (Q31.32)</param>
        /// <param name="frictionB">Shape B 的摩擦系数 (Q31.32)</param>
        /// <returns>混合后的摩擦系数 (Q31.32)</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FP MixFriction(FP frictionA, FP frictionB)
        {
            return FMath.Sqrt(frictionA * frictionB);
        }

        /// <summary>
        /// 默认恢复系数混合: max(restitutionA, restitutionB)。
        /// <para>物理意义: 只要碰撞双方有一个是弹性材质, 碰撞就会有弹性。
        /// 例如: 弹力球 (restitution=0.9) 撞墙 (restitution=0.0) → 结果 0.9 (弹力球主导)。</para>
        /// <para>可被替代: 当 PhysicsWorld.RestitutionCallback.IsCreated 时使用回调。</para>
        /// <para>功能: 弹性系数混合 — NarrowPhase 创建 ContactSim 时调用</para>
        /// </summary>
        /// <param name="restitutionA">Shape A 的恢复系数 (Q31.32)</param>
        /// <param name="restitutionB">Shape B 的恢复系数 (Q31.32)</param>
        /// <returns>混合后的恢复系数 (Q31.32)</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FP MixRestitution(FP restitutionA, FP restitutionB)
        {
            return FMath.Max(restitutionA, restitutionB);
        }

        /// <summary>
        /// 默认滚动阻力混合: 几何平均 sqrt(rollingA * rollingB)。
        /// <para>与摩擦混合保持一致的算法, 物理意义相似。</para>
        /// <para>功能: 滚动阻力混合 — ConstraintPrepare 读取 ContactSim 时使用</para>
        /// </summary>
        /// <param name="rollingA">Shape A 的滚动阻力 (Q31.32)</param>
        /// <param name="rollingB">Shape B 的滚动阻力 (Q31.32)</param>
        /// <returns>混合后的滚动阻力 (Q31.32)</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FP MixRollingResistance(FP rollingA, FP rollingB)
        {
            return FMath.Sqrt(rollingA * rollingB);
        }

        /// <summary>
        /// 默认切向速度混合: 求和 speedA + speedB。
        /// <para>物理意义: 传送带效果 — 两个传送带面碰撞时速度叠加。
        /// 一个传送带面与普通面碰撞时, 普通面 tangentSpeed=0, 结果为传送带速度。</para>
        /// <para>功能: 传送带切向速度混合 — Solver 中修改切向约束目标速度</para>
        /// </summary>
        /// <param name="speedA">Shape A 的切向速度 (Q31.32)</param>
        /// <param name="speedB">Shape B 的切向速度 (Q31.32)</param>
        /// <returns>混合后的切向速度 (Q31.32)</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FP MixTangentSpeed(FP speedA, FP speedB)
        {
            return speedA + speedB;
        }
    }
}
