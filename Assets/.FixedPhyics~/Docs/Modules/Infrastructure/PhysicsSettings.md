# PhysicsSettings (物理全局参数)

> 所属: Infrastructure  
> 目标文件: `Core/PhysicsSettings.cs`  
> 复用参考: `FixedBox2DV3/Dynamics/WorldDef.cs`, `FixedBox2DV3/Dynamics/SolverTypes.cs` StepContext

## 职责

物理世界的全局参数配置。在 PhysicsWorld.Create 时传入, 运行时部分可修改。

## 核心字段

```csharp
/// <summary>
/// 物理世界全局参数。
/// 在 PhysicsWorld.Create 时传入, 运行时部分字段可修改。
/// 不可变字段在注释中标注。
/// </summary>
public struct PhysicsSettings
{
    // ═══════════════════════════════════════════════
    //  时间步进 + 求解器
    // ═══════════════════════════════════════════════

    /// <summary>
    /// 帧时间步长 (Q31.32)。
    /// 由外部设定, 通常 = 固定 deltaTime (如 1/60)。
    /// 非 PhysicsSettings 持久字段, 每帧由调用方传入。
    /// </summary>
    public FP Dt;

    /// <summary>
    /// 求解器子步数 (TGS)。
    /// 每帧分为 SubStepCount 个子步, 每子步时间 h = Dt / SubStepCount。
    /// 增大提高稳定性 (堆叠、链式约束), 但线性增加 CPU 成本。
    /// 默认 4。
    /// </summary>
    public int SubStepCount;

    // ═══════════════════════════════════════════════
    //  重力 + 速度限制
    // ═══════════════════════════════════════════════

    /// <summary>
    /// 世界重力向量 (Q31.32)。
    /// IntegrateVelocitiesJob 中: dv += h * gravityScale * gravity。
    /// 默认 (0, -10)。
    /// </summary>
    public FVector2 Gravity;

    /// <summary>
    /// 最大线速度 (Q31.32)。
    /// IntegrateVelocitiesJob 中钳制 |v| <= MaxLinearVelocity。
    /// 防止高速穿透和数值爆炸。
    /// 默认 400 (对应 Box2D v3 b2_maxTranslation * invH 量级)。
    /// </summary>
    public FP MaxLinearVelocity;

    /// <summary>
    /// 最大角速度 (Q31.32, rad/s)。
    /// IntegrateVelocitiesJob 中钳制 |w| <= min(MaxAngularVelocity, 0.25 * invH)。
    /// 0.25 * invH 上限确保单子步旋转不超过 ~90° (Box2D v3 MaxRotation = 0.25 * pi)。
    /// 设置 AllowFastRotation 的 body 跳过此限制。
    /// 默认 60 rad/s (~3438°/s)。
    /// </summary>
    public FP MaxAngularVelocity;

    // ═══════════════════════════════════════════════
    //  约束软化 (Softness)
    // ═══════════════════════════════════════════════

    /// <summary>
    /// 接触约束频率 (Hz)。
    /// Softness 弹簧-阻尼模型的自然频率。越高约束越刚。
    /// 实际频率被钳制到 min(ContactHertz, 0.25 * invH)。
    /// 默认 30。
    /// </summary>
    public FP ContactHertz;

    /// <summary>
    /// 接触约束阻尼比。
    /// Softness 弹簧-阻尼模型的阻尼比。1.0 = 临界阻尼。
    /// 默认 1.0。
    /// </summary>
    public FP ContactDampingRatio;

    /// <summary>
    /// 关节约束频率 (Hz)。
    /// 类似 ContactHertz, 用于关节 Softness。
    /// 实际频率被钳制到 min(JointHertz, 0.125 * invH)。
    /// 默认 60。
    /// </summary>
    public FP JointHertz;

    /// <summary>
    /// 关节约束阻尼比。
    /// 默认 1.0。
    /// </summary>
    public FP JointDampingRatio;

    // ═══════════════════════════════════════════════
    //  位置校正 + 弹性恢复
    // ═══════════════════════════════════════════════

    /// <summary>
    /// 接触推出速度上限 (Q31.32, m/s)。
    /// SolveBiased 中, 软偏置速度被钳制: max(BiasRate * separation, -ContactPushOutVelocity)。
    /// 防止深穿透时过度激进的位置校正导致弹射 (尤其在堆叠场景)。
    /// 值越大, 穿透修复越快但越不稳定; 值越小, 修复越慢但更平滑。
    /// 对齐 Box2D v3 b2_maxPushOutVelocity。
    /// 默认 3.0 m/s。
    /// </summary>
    public FP ContactPushOutVelocity;

    /// <summary>
    /// 弹性恢复速度阈值 (Q31.32)。
    /// 仅当接触点相对速度 > RestitutionThreshold 时施加弹性恢复冲量。
    /// 低于此阈值视为"慢碰撞", 不弹跳 (防止微小弹跳抖动)。
    /// 默认 1.0 m/s。
    /// </summary>
    public FP RestitutionThreshold;

    // ═══════════════════════════════════════════════
    //  休眠 (M06)
    // ═══════════════════════════════════════════════

    /// <summary>休眠线速度阈值 (Q31.32)。低于此值累积 SleepTime。默认 0.05</summary>
    public FP SleepLinearThreshold;
    /// <summary>休眠角速度阈值 (Q31.32)。低于此值累积 SleepTime。默认 0.05</summary>
    public FP SleepAngularThreshold;
    /// <summary>休眠时间阈值 (Q31.32, 秒)。SleepTime >= 此值则进入休眠。默认 0.5</summary>
    public FP SleepTimeThreshold;

    // ═══════════════════════════════════════════════
    //  功能开关
    // ═══════════════════════════════════════════════

    /// <summary>是否启用连续碰撞检测 (CCD, M07)。默认 true</summary>
    public bool EnableContinuous;
    /// <summary>是否启用休眠系统 (M06)。默认 true</summary>
    public bool EnableSleep;
    /// <summary>是否启用暖启动 (WarmStart)。默认 true</summary>
    public bool EnableWarmStarting;

    // ═══════════════════════════════════════════════
    //  世界身份 (不可变, Create 后只读)
    // ═══════════════════════════════════════════════

    /// <summary>
    /// 世界实例索引 (0-255)。用于 BodyHandle / ShapeHandle / JointHandle 构造。
    /// 多世界场景 (主世界 + 预测世界) 通过此字段区分 Handle 归属。
    /// 不可变: PhysicsWorld.Create 后只读。
    /// 默认 0。
    /// </summary>
    public byte WorldIndex;

    // ═══════════════════════════════════════════════
    //  BroadPhase 空间分区 (不可变, Create 后只读)
    // ═══════════════════════════════════════════════

    /// <summary>
    /// Grid 单元格大小 (Q16.16 int32)。
    /// 推荐 = 最大物体预估尺寸 × 2, 保证绝大多数 Shape 的 FatAABB 仅跨 1-2 个 Cell。
    /// CellSize 过小 → Cell 数量暴增; CellSize 过大 → per-Cell BVH 树高增加。
    /// 不可变: PhysicsWorld.Create 后只读。
    /// 传入 PerCellBVHArray.Create(GridCellSize, GridW, GridH, ...)。
    /// </summary>
    public int GridCellSize;

    /// <summary>
    /// Grid 水平单元格数。世界宽度 = GridW * CellSize。
    /// 不可变: PhysicsWorld.Create 后只读。
    /// </summary>
    public int GridW;

    /// <summary>
    /// Grid 垂直单元格数。世界高度 = GridH * CellSize。
    /// 不可变: PhysicsWorld.Create 后只读。
    /// </summary>
    public int GridH;

    /// <summary>
    /// FatAABB 膨胀边距 (Q31.32)。
    /// BVH proxy 使用 FatAABB (= WorldAABB 膨胀 margin) 减少帧间 BVH 更新频率。
    /// WorldQuery.PointQuery 也使用此值将点展开为 tiny AABB。
    /// 典型值 0.5m (velocity * dt + fixed margin)。
    /// 默认 (FP)0.5m。
    /// </summary>
    public FP FatAABBMargin;

    // ═══════════════════════════════════════════════
    //  Island 分裂 (M06)
    // ═══════════════════════════════════════════════

    /// <summary>
    /// 每帧最多执行的 island DFS 分裂数。
    /// 按 BodyCount 降序优先拆大岛 (收益最大), 未处理的保留到下帧。
    /// Split 罕见 (需 contact/joint 消失且恰好断裂连通性), 4 已足够。
    /// 默认 4。
    /// </summary>
    public int MaxSplitsPerStep;

    // ═══════════════════════════════════════════════
    //  CCD (M07)
    // ═══════════════════════════════════════════════

    /// <summary>
    /// 单 bullet body 每帧最大 TOI 迭代次数。
    /// 防止极端场景下 CCD 计算量失控。
    /// 对齐 Box2D v3 b2_maxSubSteps。
    /// 默认 4。
    /// </summary>
    public int MaxCCDSubSteps;

    // ═══════════════════════════════════════════════
    //  派生字段 (每帧由 PhysicsWorld.Step 计算, 非用户配置)
    // ═══════════════════════════════════════════════

    /// <summary>
    /// Dt 的倒数 (Q31.32)。Dt == 0 时为 0。
    /// 派生: InvDt = (Dt != 0) ? 1/Dt : 0。
    /// </summary>
    public FP InvDt;

    /// <summary>
    /// 子步时间 (Q31.32)。h = Dt / SubStepCount。
    /// 派生: 每帧 Step() 开始时计算。
    /// </summary>
    public FP SubStepDt;

    /// <summary>
    /// 子步时间的倒数 (Q31.32)。invH = SubStepCount / Dt。
    /// 派生: 每帧 Step() 开始时计算。
    /// 用于速度钳制 (MaxAngVel 与 0.25*invH 取较小值) 和 Softness 计算。
    /// </summary>
    public FP InvSubStepDt;

    /// <summary>
    /// 创建默认物理设置。
    /// </summary>
    public static PhysicsSettings Default()
    {
        return new PhysicsSettings
        {
            Dt = FP.Zero,  // 由调用方每帧设置
            SubStepCount = 4,
            Gravity = new FVector2(FP.Zero, (FP)(-10)),
            MaxLinearVelocity = (FP)400,
            MaxAngularVelocity = (FP)60,
            ContactHertz = (FP)30,
            ContactDampingRatio = FP.One,
            JointHertz = (FP)60,
            JointDampingRatio = FP.One,
            ContactPushOutVelocity = (FP)3,
            RestitutionThreshold = FP.One,
            SleepLinearThreshold = (FP)0.05m,
            SleepAngularThreshold = (FP)0.05m,
            SleepTimeThreshold = (FP)0.5m,
            EnableContinuous = true,
            EnableSleep = true,
            EnableWarmStarting = true,
            WorldIndex = 0,
            GridCellSize = 0,   // 必须由开发者根据场景配置 (推荐: 最大物体尺寸 × 2, Q16.16 编码)
            GridW = 0,          // 必须由开发者根据场景配置
            GridH = 0,          // 必须由开发者根据场景配置
            FatAABBMargin = (FP)0.5m,
            MaxSplitsPerStep = 4,
            MaxCCDSubSteps = 4,
            // 派生字段 (Step 时计算, 此处初始化为 0)
            InvDt = FP.Zero,
            SubStepDt = FP.Zero,
            InvSubStepDt = FP.Zero,
        };
    }
}
```

## VelocityIntegration 使用的参数

IntegrateVelocitiesJob 读取以下 PhysicsSettings 字段:

| 参数 | 用途 | 传递方式 |
|------|------|---------|
| Gravity | 世界重力 (FVector2) | 拆分为 GravityX/GravityY (long) |
| Dt / SubStepCount | 子步时间 h = Dt / SubStepCount | 计算后传入 H (long) |
| MaxLinearVelocity | 线速度钳制上限 | 传入 MaxLinVel + MaxLinVelSq |
| MaxAngularVelocity | 角速度钳制上限 (与 0.25*invH 取较小值) | 传入 MaxAngVel + MaxAngVelSq |

注: per-body 的阻尼 (LinDamping / AngDamping) 和重力缩放 (GravityScale) 不在 PhysicsSettings 中, 而是存储在 ECS 组件 (PhysMassProps / PhysMotion) 中, Gather 到 BodySimSoA。
