// ═══════════════════════════════════════════════════════════════════════════════
// PhysicsSettings.cs
// 计划归属: impl-infra — 基础设施 (全局物理参数)
// 计划文件: .cursor/plans/ecs_physics_full_v1_3c2cbe30.plan.md
// 对应文档: Docs/Modules/Infrastructure/PhysicsSettings.md
// 功能概述: 物理世界的全局参数配置 struct。在 PhysicsWorld.Create 时传入,
//          运行时部分字段可修改, 不可变字段在注释中标注。
// ═══════════════════════════════════════════════════════════════════════════════

using System.Runtime.InteropServices;
namespace CustomECS.Physics
{
    /// <summary>
    /// 物理世界全局参数。在 PhysicsWorld.Create 时传入, 运行时部分字段可修改。
    /// <para>不可变字段 (Create 后只读) 在注释中标注 [Immutable]。</para>
    /// <para>派生字段 (每帧 Step 自动计算) 在注释中标注 [Derived]。</para>
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct PhysicsSettings
    {
        // ═════════════════════════════════════════════════
        //  时间步进 + 求解器
        // ═════════════════════════════════════════════════

        /// <summary>
        /// 帧时间步长 (Q31.32)。由外部每帧传入, 非持久配置字段。
        /// <para>功能: 每帧物理步的时间长度 — Step(dt) 入口设置</para>
        /// </summary>
        public FP Dt;

        /// <summary>
        /// 求解器子步数 (TGS)。每帧分为 SubStepCount 个子步, 每子步时间 h = Dt / SubStepCount。
        /// <para>增大提高稳定性 (堆叠/链式约束), 但线性增加 CPU 成本。默认 4。</para>
        /// <para>功能: TGS 子步循环控制 — SolverSystem #06 子步循环次数</para>
        /// </summary>
        public int SubStepCount;

        // ═════════════════════════════════════════════════
        //  重力 + 速度限制
        // ═════════════════════════════════════════════════

        /// <summary>
        /// 世界重力向量 (Q31.32)。默认 (0, -10)。
        /// <para>功能: 重力加速度 — VelocityIntegration: dv += h * gravityScale * gravity</para>
        /// </summary>
        public FVector2 Gravity;

        /// <summary>
        /// 最大线速度 (Q31.32)。防止高速穿透和数值爆炸。默认 400。
        /// <para>功能: 线速度钳制上限 — VelocityIntegration 中 |v| &lt;= MaxLinearVelocity</para>
        /// </summary>
        public FP MaxLinearVelocity;

        /// <summary>
        /// 最大角速度 (Q31.32, rad/s)。钳制为 min(MaxAngularVelocity, 0.25 * invH)。
        /// <para>0.25 * invH 上限确保单子步旋转不超过 ~90°。设置 AllowFastRotation 的 body 跳过此限制。</para>
        /// <para>默认 60 rad/s (~3438°/s)。</para>
        /// <para>功能: 角速度钳制上限 — VelocityIntegration 角速度限幅</para>
        /// </summary>
        public FP MaxAngularVelocity;

        // ═════════════════════════════════════════════════
        //  约束软化 (Softness)
        // ═════════════════════════════════════════════════

        /// <summary>
        /// 接触约束频率 (Hz)。Softness 弹簧-阻尼模型的自然频率, 越高越刚。默认 30。
        /// <para>实际频率被钳制到 min(ContactHertz, 0.25 * invH)。</para>
        /// <para>功能: 接触约束刚度 — ConstraintPrepare #05 Softness 计算</para>
        /// </summary>
        public FP ContactHertz;

        /// <summary>
        /// 接触约束阻尼比。1.0 = 临界阻尼。默认 1.0。
        /// <para>功能: 接触约束阻尼 — ConstraintPrepare #05 Softness 计算</para>
        /// </summary>
        public FP ContactDampingRatio;

        /// <summary>
        /// 关节约束频率 (Hz)。默认 60。
        /// <para>实际频率被钳制到 min(JointHertz, 0.125 * invH)。</para>
        /// <para>功能: 关节约束刚度 — ConstraintPrepare #05 关节 Softness 计算</para>
        /// </summary>
        public FP JointHertz;

        /// <summary>
        /// 关节约束阻尼比。默认 1.0。
        /// <para>功能: 关节约束阻尼 — ConstraintPrepare #05 关节 Softness 计算</para>
        /// </summary>
        public FP JointDampingRatio;

        // ═════════════════════════════════════════════════
        //  位置校正 + 弹性恢复
        // ═════════════════════════════════════════════════

        /// <summary>
        /// 接触推出速度上限 (Q31.32, m/s)。防止深穿透时过度激进的位置校正。默认 3.0。
        /// <para>对齐 Box2D v3 b2_maxPushOutVelocity。</para>
        /// <para>功能: 位置校正限幅 — SolveBiased 中软偏置速度钳制</para>
        /// </summary>
        public FP ContactPushOutVelocity;

        /// <summary>
        /// 弹性恢复速度阈值 (Q31.32)。低于此值不弹跳 (防微小弹跳抖动)。默认 1.0。
        /// <para>功能: 弹性恢复判定 — RestitutionSystem #07 仅当相对速度 &gt; 此值时施加恢复冲量</para>
        /// </summary>
        public FP RestitutionThreshold;

        // ═════════════════════════════════════════════════
        //  休眠 (M06)
        // ═════════════════════════════════════════════════

        /// <summary>休眠线速度阈值 (Q31.32)。低于此值累积 SleepTime。默认 0.05。
        /// <para>功能: M06 休眠判定 — SleepIslandSystem #12 低速检测</para></summary>
        public FP SleepLinearThreshold;

        /// <summary>休眠角速度阈值 (Q31.32)。默认 0.05。
        /// <para>功能: M06 休眠判定 — SleepIslandSystem #12 低角速检测</para></summary>
        public FP SleepAngularThreshold;

        /// <summary>休眠时间阈值 (Q31.32, 秒)。SleepTime &gt;= 此值则进入休眠。默认 0.5。
        /// <para>功能: M06 休眠判定 — SleepIslandSystem #12 累积时间比较</para></summary>
        public FP SleepTimeThreshold;

        // ═════════════════════════════════════════════════
        //  事件 (M04)
        // ═════════════════════════════════════════════════

        /// <summary>
        /// Hit 事件冲量阈值 (Q31.32)。碰撞冲量 > 此值时产生 ContactHitEvent。默认 1.0。
        /// <para>较高的值减少事件数量 (仅强碰撞), 较低的值使更多碰撞触发 Hit 事件。</para>
        /// <para>功能: M04 Hit 事件触发阈值 — EventCollectorJob #13 判定 MaxNormalImpulse > HitEventThreshold</para>
        /// </summary>
        public FP HitEventThreshold;

        // ═════════════════════════════════════════════════
        //  功能开关
        // ═════════════════════════════════════════════════

        /// <summary>是否启用连续碰撞检测 (CCD, M07)。默认 true。
        /// <para>功能: M07 CCD 总开关 — CCDSystem #10 入口检查</para></summary>
        public bool EnableContinuous;

        /// <summary>是否启用休眠系统 (M06)。默认 true。
        /// <para>功能: M06 休眠总开关 — SleepIslandSystem #12 入口检查</para></summary>
        public bool EnableSleep;

        /// <summary>是否启用暖启动 (WarmStart)。默认 true。
        /// <para>功能: TGS 暖启动开关 — SolverSystem #06 WarmStart 阶段跳过/执行</para></summary>
        public bool EnableWarmStarting;

        // ═════════════════════════════════════════════════
        //  世界身份 [Immutable]
        // ═════════════════════════════════════════════════

        /// <summary>
        /// [Immutable] 世界实例索引 (0-255)。用于 BodyHandle/ShapeHandle/JointHandle 构造。
        /// <para>多世界场景 (主世界 + 预测世界) 通过此字段区分 Handle 归属。默认 0。</para>
        /// <para>功能: Handle 世界标识 — CreateBody/CreateJoint 时嵌入返回的 Handle</para>
        /// </summary>
        public byte WorldIndex;

        // ═════════════════════════════════════════════════
        //  BroadPhase 空间分区 [Immutable]
        // ═════════════════════════════════════════════════

        /// <summary>
        /// [Immutable] Grid 单元格大小 (Q16.16 int32)。推荐 = max(最大物体尺寸 × 2, 最小物体尺寸 × 22)。
        /// <para>功能: BroadPhase 空间网格参数 — PerCellBVHArray.Create 传入</para>
        /// </summary>
        public int GridCellSize;

        /// <summary>[Immutable] Grid 水平单元格数。世界宽度 = GridW × CellSize。
        /// <para>功能: BroadPhase 网格尺寸 — PerCellBVHArray.Create 传入</para></summary>
        public int GridW;

        /// <summary>[Immutable] Grid 垂直单元格数。世界高度 = GridH × CellSize。
        /// <para>功能: BroadPhase 网格尺寸 — PerCellBVHArray.Create 传入</para></summary>
        public int GridH;

        /// <summary>
        /// FatAABB 膨胀边距 (Q31.32)。BVH proxy 使用 FatAABB 减少帧间 BVH 更新频率。默认 0.5m。
        /// <para>功能: FatAABB 膨胀 — BroadPhase Pre-A FatAABB 计算 / WorldQuery 点查询展开</para>
        /// </summary>
        public FP FatAABBMargin;

        /// <summary>
        /// Diagnostic switch for BroadPhase/NarrowPhase per-cell job completion logs.
        /// </summary>
        public bool EnableJobCompletionLogging;

        // ═════════════════════════════════════════════════
        //  Island 分裂 (M06)
        // ═════════════════════════════════════════════════

        /// <summary>
        /// 每帧最多执行的 island DFS 分裂数。按 BodyCount 降序优先拆大岛。默认 4。
        /// <para>功能: M06 岛屿分裂限制 — IslandSystem #03 SplitDirtyIslands 上限</para>
        /// </summary>
        public int MaxSplitsPerStep;

        // ═════════════════════════════════════════════════
        //  Solver 并行调度 (M03B)
        // ═════════════════════════════════════════════════

        /// <summary>
        /// 大岛并行阈值 (body 数)。SimBodyCount >= 此值的 island 使用 per-color IJobParallelFor 链;
        /// 低于此值的 island 使用 SmallIslandBatchSolverJob 内联路径。默认 512。
        /// <para>功能: M03B TGS 并行调度分层 — 大岛 per-color 并行, 小岛 fused batch</para>
        /// </summary>
        public int LargeIslandBodyThreshold;

        /// <summary>
        /// 大岛并行阈值 (FPW4 约束 block 数)。即使 body 数不足, 总 FPW4 block 数 >= 此值时
        /// 也走大岛 per-color 并行路径。默认 256。设为 int.MaxValue 可禁用此条件。
        /// <para>功能: M03B TGS 并行调度分层 — 约束密集 island 也能受益于 intra-color 并行</para>
        /// </summary>
        public int LargeIslandBlockThreshold;

        /// <summary>
        /// 小岛批处理粒度。SmallIslandBatchSolverJob 每 batch 处理的 island 数。默认 8。
        /// <para>值越小并行度越高但 job 开销越大; 值越大每 batch 工作量越多但可能负载不均。</para>
        /// <para>功能: M03B TGS 并行调度 — SmallIslandBatchSolverJob batch 粒度</para>
        /// </summary>
        public int SmallIslandBatchSize;

        // ═════════════════════════════════════════════════
        //  CCD (M07)
        // ═════════════════════════════════════════════════

        /// <summary>
        /// 单 bullet body 每帧最大 TOI 迭代次数。防止极端场景下 CCD 计算量失控。默认 4。
        /// <para>功能: M07 CCD 迭代限制 — CCDSystem #10 per-bullet 迭代上限</para>
        /// </summary>
        public int MaxCCDSubSteps;

        // ═════════════════════════════════════════════════
        //  派生字段 [Derived] (每帧 Step 计算, 非用户配置)
        // ═════════════════════════════════════════════════

        /// <summary>[Derived] Dt 的倒数。Dt == 0 时为 0。
        /// <para>功能: 时间步倒数 — 速度→位移转换、Softness 计算</para></summary>
        public FP InvDt;

        /// <summary>[Derived] 子步时间 h = Dt / SubStepCount。
        /// <para>功能: 子步时间 — TGS 子步积分</para></summary>
        public FP SubStepDt;

        /// <summary>[Derived] 子步时间倒数 invH = SubStepCount / Dt。
        /// <para>功能: 子步时间倒数 — 速度钳制 (MaxAngVel 与 0.25*invH 取较小值) / Softness 计算</para></summary>
        public FP InvSubStepDt;

        /// <summary>
        /// 创建默认物理设置。所有字段均有合理默认值。
        /// <para>功能: 提供标准物理参数的工厂方法, 可在此基础上修改单个参数。</para>
        /// <para>注意: GridCellSize/GridW/GridH 必须由开发者根据场景配置, 默认值为 0。</para>
        /// </summary>
        /// <returns>填充了默认值的 PhysicsSettings 实例</returns>
        public static PhysicsSettings Default()
        {
            return new PhysicsSettings
            {
                Dt = FP.Zero,
                SubStepCount = 4,
                Gravity = new FVector2(FP.Zero, -(FP)10),
                MaxLinearVelocity = (FP)400,
                MaxAngularVelocity = (FP)60,
                ContactHertz = (FP)30,
                ContactDampingRatio = FP.One,
                JointHertz = (FP)60,
                JointDampingRatio = FP.One,
                ContactPushOutVelocity = (FP)3,
                RestitutionThreshold = FP.One,
                SleepLinearThreshold = FP.EN1 / 2,
                SleepAngularThreshold = FP.EN1 / 2,
                SleepTimeThreshold = FP.One / 2,
                HitEventThreshold = FP.One,
                EnableContinuous = true,
                EnableSleep = true,
                EnableWarmStarting = true,
                WorldIndex = 0,
                GridCellSize = 0,
                GridW = 0,
                GridH = 0,
                FatAABBMargin = FP.One / 2,
                EnableJobCompletionLogging = false,
                LargeIslandBodyThreshold = 512,
                LargeIslandBlockThreshold = 256,
                SmallIslandBatchSize = 8,
                MaxSplitsPerStep = 4,
                MaxCCDSubSteps = 4,
                InvDt = FP.Zero,
                SubStepDt = FP.Zero,
                InvSubStepDt = FP.Zero,
            };
        }

        /// <summary>
        /// 估算推荐的 GridCellSize (Q16.16 int32)。
        /// <para>策略: max(maxObjectSizeQ16 * 2, minObjectSizeQ16 * 22)。</para>
        /// <para>输入尺寸为非正数时按 0 处理; 结果超过 int.MaxValue 时钳制。</para>
        /// </summary>
        /// <param name="maxObjectSizeQ16">场景中最大物体尺寸 (Q16.16)。</param>
        /// <param name="minObjectSizeQ16">场景中最小物体尺寸 (Q16.16)。</param>
        /// <returns>推荐的 GridCellSize (Q16.16)。</returns>
        public static int EstimateGridCellSize(int maxObjectSizeQ16, int minObjectSizeQ16)
        {
            long maxSize = maxObjectSizeQ16 > 0 ? maxObjectSizeQ16 : 0L;
            long minSize = minObjectSizeQ16 > 0 ? minObjectSizeQ16 : 0L;
            long fromMax = maxSize * 2L;
            long fromMin = minSize * 22L;
            long estimate = fromMax > fromMin ? fromMax : fromMin;
            return estimate > int.MaxValue ? int.MaxValue : (int)estimate;
        }

        /// <summary>
        /// 估算推荐的 GridCellSize (Q16.16 int32)。
        /// <para>输入尺寸使用 FP(Q31.32), 会先量化为 Q16.16 后再估算。</para>
        /// </summary>
        /// <param name="maxObjectSize">场景中最大物体尺寸。</param>
        /// <param name="minObjectSize">场景中最小物体尺寸。</param>
        /// <returns>推荐的 GridCellSize (Q16.16)。</returns>
        public static int EstimateGridCellSize(FP maxObjectSize, FP minObjectSize)
        {
            return EstimateGridCellSize(ToQ16Size(maxObjectSize), ToQ16Size(minObjectSize));
        }

        /// <summary>
        /// 通过最大/最小物体半径估算推荐的 GridCellSize (Q16.16 int32)。
        /// <para>策略: max((maxRadius * 2) * 2, (minRadius * 2) * 22)。</para>
        /// </summary>
        /// <param name="maxObjectRadiusQ16">场景中最大物体半径 (Q16.16)。</param>
        /// <param name="minObjectRadiusQ16">场景中最小物体半径 (Q16.16)。</param>
        /// <returns>推荐的 GridCellSize (Q16.16)。</returns>
        public static int EstimateGridCellSizeFromRadius(int maxObjectRadiusQ16, int minObjectRadiusQ16)
        {
            long maxRadius = maxObjectRadiusQ16 > 0 ? maxObjectRadiusQ16 : 0L;
            long minRadius = minObjectRadiusQ16 > 0 ? minObjectRadiusQ16 : 0L;
            long fromMax = maxRadius * 4L;
            long fromMin = minRadius * 44L;
            long estimate = fromMax > fromMin ? fromMax : fromMin;
            return SaturateInt32(estimate);
        }

        /// <summary>
        /// 通过最大/最小物体半径估算推荐的 GridCellSize (Q16.16 int32)。
        /// <para>输入半径使用 FP(Q31.32), 会先量化为 Q16.16 后再估算。</para>
        /// </summary>
        /// <param name="maxObjectRadius">场景中最大物体半径。</param>
        /// <param name="minObjectRadius">场景中最小物体半径。</param>
        /// <returns>推荐的 GridCellSize (Q16.16)。</returns>
        public static int EstimateGridCellSizeFromRadius(FP maxObjectRadius, FP minObjectRadius)
        {
            return EstimateGridCellSizeFromRadius(ToQ16Size(maxObjectRadius), ToQ16Size(minObjectRadius));
        }

        /// <summary>
        /// 使用估算值写入 GridCellSize。
        /// </summary>
        /// <param name="maxObjectSizeQ16">场景中最大物体尺寸 (Q16.16)。</param>
        /// <param name="minObjectSizeQ16">场景中最小物体尺寸 (Q16.16)。</param>
        public void SetEstimatedGridCellSize(int maxObjectSizeQ16, int minObjectSizeQ16)
        {
            GridCellSize = EstimateGridCellSize(maxObjectSizeQ16, minObjectSizeQ16);
        }

        /// <summary>
        /// 使用估算值写入 GridCellSize。
        /// </summary>
        /// <param name="maxObjectSize">场景中最大物体尺寸。</param>
        /// <param name="minObjectSize">场景中最小物体尺寸。</param>
        public void SetEstimatedGridCellSize(FP maxObjectSize, FP minObjectSize)
        {
            GridCellSize = EstimateGridCellSize(maxObjectSize, minObjectSize);
        }

        /// <summary>
        /// 使用最大/最小物体半径估算值写入 GridCellSize。
        /// </summary>
        /// <param name="maxObjectRadiusQ16">场景中最大物体半径 (Q16.16)。</param>
        /// <param name="minObjectRadiusQ16">场景中最小物体半径 (Q16.16)。</param>
        public void SetEstimatedGridCellSizeFromRadius(int maxObjectRadiusQ16, int minObjectRadiusQ16)
        {
            GridCellSize = EstimateGridCellSizeFromRadius(maxObjectRadiusQ16, minObjectRadiusQ16);
        }

        /// <summary>
        /// 使用最大/最小物体半径估算值写入 GridCellSize。
        /// </summary>
        /// <param name="maxObjectRadius">场景中最大物体半径。</param>
        /// <param name="minObjectRadius">场景中最小物体半径。</param>
        public void SetEstimatedGridCellSizeFromRadius(FP maxObjectRadius, FP minObjectRadius)
        {
            GridCellSize = EstimateGridCellSizeFromRadius(maxObjectRadius, minObjectRadius);
        }

        /// <summary>
        /// 使用最大/最小物体半径估算 GridCellSize, 并根据世界尺寸设置 GridW/GridH。
        /// <para>用于避免调用方分别手动维护 GridCellSize/GridW/GridH。</para>
        /// </summary>
        /// <param name="worldWidthQ16">Grid 覆盖的世界宽度 (Q16.16)。</param>
        /// <param name="worldHeightQ16">Grid 覆盖的世界高度 (Q16.16)。</param>
        /// <param name="maxObjectRadiusQ16">场景中最大物体半径 (Q16.16)。</param>
        /// <param name="minObjectRadiusQ16">场景中最小物体半径 (Q16.16)。</param>
        public void SetEstimatedGridFromRadius(
            int worldWidthQ16, int worldHeightQ16,
            int maxObjectRadiusQ16, int minObjectRadiusQ16)
        {
            GridCellSize = EstimateGridCellSizeFromRadius(maxObjectRadiusQ16, minObjectRadiusQ16);
            GridW = EstimateGridCellCount(worldWidthQ16, GridCellSize);
            GridH = EstimateGridCellCount(worldHeightQ16, GridCellSize);
        }

        /// <summary>
        /// 使用最大/最小物体半径估算 GridCellSize, 并根据世界尺寸设置 GridW/GridH。
        /// <para>输入尺寸使用 FP(Q31.32), 会先量化为 Q16.16。</para>
        /// </summary>
        /// <param name="worldWidth">Grid 覆盖的世界宽度。</param>
        /// <param name="worldHeight">Grid 覆盖的世界高度。</param>
        /// <param name="maxObjectRadius">场景中最大物体半径。</param>
        /// <param name="minObjectRadius">场景中最小物体半径。</param>
        public void SetEstimatedGridFromRadius(
            FP worldWidth, FP worldHeight,
            FP maxObjectRadius, FP minObjectRadius)
        {
            SetEstimatedGridFromRadius(
                ToQ16Size(worldWidth), ToQ16Size(worldHeight),
                ToQ16Size(maxObjectRadius), ToQ16Size(minObjectRadius));
        }

        static int ToQ16Size(FP size)
        {
            if (size.RawValue <= 0)
                return 0;

            long q16 = size.RawValue >> 16;
            return SaturateInt32(q16);
        }

        static int EstimateGridCellCount(int worldSizeQ16, int gridCellSizeQ16)
        {
            if (worldSizeQ16 <= 0 || gridCellSizeQ16 <= 0)
                return 0;

            long count = ((long)worldSizeQ16 + gridCellSizeQ16 - 1L) / gridCellSizeQ16;
            return count <= 0 ? 1 : SaturateInt32(count);
        }

        static int SaturateInt32(long value)
        {
            return value > int.MaxValue ? int.MaxValue : (int)value;
        }

        /// <summary>
        /// 更新派生字段 (InvDt, SubStepDt, InvSubStepDt)。每帧 Step 入口调用。
        /// <para>功能: 根据当前帧 Dt 和 SubStepCount 计算子步时间及其倒数。</para>
        /// </summary>
        /// <param name="dt">当前帧时间步长</param>
        public void UpdateDerivedFields(FP dt)
        {
            Dt = dt;
            InvDt = (dt.RawValue != 0) ? FP.One / dt : FP.Zero;

            FP subStepFP = (FP)SubStepCount;
            SubStepDt = dt / subStepFP;
            InvSubStepDt = (dt.RawValue != 0) ? subStepFP / dt : FP.Zero;
        }
    }

}
