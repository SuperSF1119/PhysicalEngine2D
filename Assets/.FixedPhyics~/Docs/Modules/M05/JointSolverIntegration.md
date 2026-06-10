# JointSolverIntegration (关节求解管线集成)

> 所属模块: [M05 JointConstraints](../Module_05_JointConstraints.md)  
> 目标文件: `Joints/JointSolverDispatch.cs`, `Systems/ConstraintPrepareSystem.cs`  
> 特性: `[BurstCompile]`, 扩展 M03 TGS 管线

## 职责

将 7 种关节集成到 **Per-Island** M03 TGS 子步求解管线中:
1. 关节图着色 — 与 Contact 共享 **Per-Island IslandConstraintGraph** (island-local BodySet), Stage A 产出 per-color `JointWorkItems`
2. 关节准备 — type switch 分发到各 Prepare*Joint, **缓存 Body 数据 Revision 脏刷新**, Transform 从 BodySimSoA 读取
3. 关节 WarmStart — **统一 SIMD 内核** (`JointConstraintFPW4`, 混合类型打包)
4. 关节 Solve — **per-color scalar** (`JointWorkItem` + type switch, `useBias=true/false`)
5. 关节冲量存储 — Solve 直接就地写回 Per-Type SoA Pool, 无需额外 Store 阶段

> Stage B: per-type FPW4 4-wide Solve 是后续优化, 不属于 M05 Stage A 验收范围。设计草案见 [JointSolveSIMD_StageB.md](JointSolveSIMD_StageB.md)。

## 所属关系

- **扩展**: M03 **IslandConstraintGraph** (per-island, 共享 island-local BodySet/颜色)
- **扩展**: M03 TGSStepLoop (**Per-Island** 循环中, 每色先 Contact 后 Joint)
- **读取**: JointStore (SoA/Per-Type Pool 数据)
- **读取 (仅 Prepare)**: **BodySimSoA** (PosX/PosY/RotC/RotS + InvMass/InvInertia), Joint SoA 缓存 (InvMass/InvI/LocalCenter)
- **读写**: BodyStateSoA (通过 JointSolveContext, island-segmented)

---

## 1. 统一 ConstraintPrepare 5 阶段流程

ConstraintPrepareSystem (#05) 统一处理 Contact 和 Joint 的准备:

```
Phase 0: GatherBodyStates
    遍历 awake body chunks, 为每个 awake body 分配 BodyStateSoA 密集索引
    建立 EntityToSim[entityIndex] → soaIndex
    填充 BodyStateSoA 初始速度 (从 ECS PhysMotion gather)
    BodyStateSoA[0] = sentinel (零速度 + 单位增量旋转, static body 映射到此)
    
Phase 1: graph.PrepareColoring(bodyCapacity)
    重置 11 色 BitSet, 清空 ContactIndices + JointWorkItems
    Stage B 若启用 per-type SIMD, 同步清空 GraphColorJoints (PoolIndices + TypeStartOffsets)

Phase 2: Contact Coloring (主线程顺序, 确定性)
    for each awake touching contact:
        AssignContactColor(bodySimIndexA, bodySimIndexB) → colorIndex
    
Phase 3: Build Contact Constraints
    per-color: BuildSimdConstraints → ContactConstraintFPW4 (SIMD 打包)
    overflow: BuildOverflowConstraints → ContactConstraint (标量)

Phase 4: Joint Coloring + WorkItem 收集 (主线程顺序, Contact 着色之后)
    for i = 0 to jointStore.AwakeCount:                  // 密集列表遍历
        ref = jointStore.AwakeJointRefs[i]               // PackedJointRef (type + poolLocalIndex)
        jointId = jointStore.AwakeJointGlobalIds[i]      // GlobalJointBlock 扁平拓扑 id
        type = ref.Type
        poolLocalIndex = ref.PoolLocalIndex
        pool = jointStore.GetPoolMeta(type)
        bodyEntityB = pool.BodyEntityIdxB[poolLocalIndex]
        bodySimB = EntityToSim[bodyEntityB]
        if type == JointType.Mouse:
            bodySimA = BodyStateSoA.NullSimIndex        // Mouse 只占 bodyB, 不索引 A 端
        else:
            bodyEntityA = pool.BodyEntityIdxA[poolLocalIndex]
            bodySimA = EntityToSim[bodyEntityA]         // static/未 Gather 映射到 sentinel
        colorIdx = graph.AssignJointColor(bodySimA, bodySimB)
        pool.ColorIndices[poolLocalIndex] = colorIdx
        // Stage A: 写入 per-color scalar work item
        graph.Colors[colorIdx].JointWorkItems.Add(new JointWorkItem(type, poolLocalIndex, bodySimA, bodySimB))

Phase 5: Joint Prepare (主线程顺序, Per-Type dispatch + Body 缓存刷新)
    for i = 0 to jointStore.AwakeCount:
        ref = jointStore.AwakeJointRefs[i]
        type = ref.Type
        poolLocalIndex = ref.PoolLocalIndex
        对 (type, poolLocalIndex) 执行 PrepareJoint:
            // 1. Revision 脏检查刷新 Body 缓存 (InvMass/InvI/LocalCenter)
            RefreshCachedBodyData(pool, poolLocalIndex, bodyMassRevisions)
            
            // 2. 每帧必读: BodySimSoA Transform (Gather 阶段已从 ECS 批量复制)
            从 BodySimSoA 读取 Pos/Rot; static 或未 Gather 端走 cached transform / sentinel 策略
            
            // 3. 从缓存 Body 数据 + BodySimSoA Transform 计算世界锚点
            localCenter = (pool.SoA.LocalCenterAX[i], ...) // 已缓存在 Joint SoA
            AnchorA = Rot(Q, LocalAnchorA - localCenter)
            DeltaCenter = CenterB - CenterA
            
            // 4. 从缓存 InvMass 计算有效质量 + Softness
            // 5. 写入 BodySoAIdxA/B (从 EntityToSim 查询)
            // 6. 预计算 JointWarmStartCache (统一 SIMD WarmStart 用)
```

**顺序说明**: Phase 2 先着色 Contact, Phase 4 后着色 Joint。Contact 数量多 (~1000), 优先获得低编号颜色减少 overflow。Joint 数量少 (~100), 后着色进 overflow 概率低。

---

## 2. Context 拆分 (Prepare vs Solve)

Prepare 和 Solve 读取完全不同的数据源, 拆分为两个 Context:

### JointPrepareContext (Phase 5 使用, 仅 SoA / Gather 后数据)

```csharp
/// <summary>
/// 关节准备阶段上下文。读取 Gather 后的 BodySimSoA 与 Joint SoA 缓存,
/// 不在 Prepare 热路径随机访问 ECS Chunk。
/// 每帧构建一次, 仅 Phase 5 使用。
/// </summary>
public unsafe struct JointPrepareContext
{
    /// <summary>entityIndex → BodyStateSoA 密集索引 (0=sentinel/static)</summary>
    public int*           EntityToSim;
    
    /// <summary>Gather 后的 BodySimSoA (Pos/Rot/BodyIndex 等, index 0=sentinel)</summary>
    public BodySimSoA*    BodySims;

    /// <summary>Body 质量版本数组; 与 Joint 缓存 revision 比对, 必要时刷新缓存并清冲量</summary>
    public ushort*        BodyMassRevisions;
    
    /// <summary>子步时间步</summary>
    public FP             H;
    
    /// <summary>是否启用暖启动 (false 时重置冲量)</summary>
    public bool           EnableWarmStarting;
}
```

### JointSolveContext (WarmStart/Solve 使用, 仅 SoA)

```csharp
/// <summary>
/// 关节求解阶段上下文。仅引用 SoA 缓冲区, 不接触 ECS Chunk。
/// 每帧构建一次, WarmStart/Solve 阶段使用 (SubStepCount × 2 + 1 次调用)。
/// 紧凑设计: Solve 是热路径, Context 应最小化以利于缓存。
/// </summary>
public unsafe struct JointSolveContext
{
    /// <summary>Body 状态 SoA (速度 + 增量位移/旋转, index 0 = sentinel)</summary>
    public BodyStateSoA*   States;
    
    /// <summary>关节数据存储</summary>
    public JointStore*     JointStore;
    
    /// <summary>子步时间步</summary>
    public FP              H;
    
    /// <summary>逆子步时间步</summary>
    public FP              InvH;
    
    /// <summary>默认关节 Softness (PhysicsSettings.JointHertz/JointDamping)</summary>
    public Softness        JointSoftness;
}
```

**设计理由**:
- Prepare 运行 1 次/帧, 读取 BodySimSoA + Joint SoA 缓存; ECS Chunk 访问集中在 Gather/质量变更刷新路径
- Solve 运行 SubStepCount × 2 次/帧 (biased + unbiased), 仅需 BodyStateSoA + Per-Type Joint SoA
- 紧凑的 SolveContext 对 Solve 热路径的缓存更友好
- 拆分消除了 Prepare/Solve 对 EntityStore 等 ECS 层随机访问的依赖

---

## 3. JointSolverDispatch (type switch 分发)

```csharp
/// <summary>
/// [BurstCompile] 关节求解分发。
/// Stage A: Prepare/Solve 根据 JointType 分发; WarmStart 使用 JointConstraintFPW4 统一内核。
/// Burst 内联使 Prepare/Solve switch 开销可控。
/// </summary>
[BurstCompile]
public static class JointSolverDispatch
{
    /// <summary>
    /// 分发 PrepareJoint。读取 JointType, switch 到对应函数。
    /// 使用 JointPrepareContext (SoA/Gather 后数据)。
    /// </summary>
    [BurstCompile]
    public static void PrepareJoint(int jointIdx, ref JointStore store, in JointPrepareContext context)
    {
        JointType type = store.Types[jointIdx];
        int poolLocalIndex = store.PoolIndices[jointIdx];
        switch (type)
        {
            case JointType.Distance:  DistanceJointFunc.Prepare(ref store.DistancePool, poolLocalIndex, context);  break;
            case JointType.Revolute:  RevoluteJointFunc.Prepare(ref store.RevolutePool, poolLocalIndex, context);  break;
            case JointType.Prismatic: PrismaticJointFunc.Prepare(ref store.PrismaticPool, poolLocalIndex, context); break;
            case JointType.Weld:      WeldJointFunc.Prepare(ref store.WeldPool, poolLocalIndex, context);          break;
            case JointType.Wheel:     WheelJointFunc.Prepare(ref store.WheelPool, poolLocalIndex, context);        break;
            case JointType.Motor:     MotorJointFunc.Prepare(ref store.MotorPool, poolLocalIndex, context);        break;
            case JointType.Mouse:     MouseJointFunc.Prepare(ref store.MousePool, poolLocalIndex, context);        break;
        }
    }

    /// <summary>
    /// Stage A 不再做 per-type WarmStart 分发。
    /// Prepare 生成 JointConstraintFPW4 输入, WarmStart 阶段统一调用 WarmStartJointsFPW4。
    /// </summary>
    [BurstCompile]
    public static void BuildWarmStartConstraint(int jointIdx, ref JointStore store, in JointPrepareContext context, out JointWarmStartCache cache);

    /// <summary>
    /// 分发 SolveJoint。Mouse Joint 不传 useBias。
    /// 使用 JointSolveContext (仅 SoA)。
    /// </summary>
    [BurstCompile]
    public static void SolveJoint(int jointIdx, ref JointStore store, in JointSolveContext context, bool useBias);
}
```

---

## 4. 图着色集成

### 扩展 IslandConstraintGraph (per-island)

```csharp
/// <summary>
/// GraphColor: Per-Island 图着色的单个颜色 (对齐 ConstraintGraph.md 权威定义)。
/// Stage A: Joint 使用 JointWorkItems 做 per-color scalar Solve。
/// Stage B: 可额外构建 GraphColorJoints 做 per-type SIMD Solve。
/// </summary>
public struct GraphColor
{
    /// <summary>该色中已占用 body 的位集 (Contact + Joint 共用)</summary>
    public BitSet BodySet;

    /// <summary>该色的 ContactSim 索引列表 (指向 ContactStore 中的索引)</summary>
    public NativeList<int> ContactIndices;

    /// <summary>
    /// 该色的 Joint scalar work items。Solve 通过 type switch 分发到对应 per-type pool。
    /// </summary>
    public NativeList<JointWorkItem> JointWorkItems;

    /// <summary>
    /// Stage B deferred: per-type SIMD 分组数据。
    /// 详见 JointSolveSIMD_StageB.md。
    /// </summary>
    public GraphColorJoints Joints;

    /// <summary>SIMD 打包后的接触约束数组</summary>
    public NativeList<ContactConstraintFPW4> ContactConstraints;

    /// <summary>溢出约束 (仅 OverflowIndex 使用)</summary>
    public NativeList<ContactConstraint> OverflowConstraints;
}
```

### 关节着色

```csharp
/// <summary>
/// 为一个 awake joint 分配图颜色 (per-island)。
/// 与 AssignContactColor 共享相同的 island-local BodySet:
/// 若 bodyA 和 bodyB 在某色的 BodySet 中均未占用, 则分配到该色。
/// Mouse Joint 的 bodySimIndexA = 0 (sentinel), 仅检查 bodyB。
/// Static body 的 simIndex = 0 (sentinel), BitSet 中 bit 0 始终不设置。
/// </summary>
[BurstCompile]
public static int AssignJointColor(
    ref IslandConstraintGraph graph,  // per-island 图着色 (取代全局 ConstraintGraph)
    int bodySimIndexA,  // 0 for Mouse Joint or static body A
    int bodySimIndexB);
```

**着色顺序**: Phase 2 先着色所有 Contact, Phase 4 再着色所有 Joint。

---

## 5. TGS 循环扩展 (Stage A: Per-Color Scalar Solve)

在 M03 TGSStepLoop 的每色循环中, Contact 求解之后追加 **per-color scalar** Joint 求解。图着色保证同色内 joint 不共享动态 body, 因此可与 Contact 一样按颜色顺序执行:

```csharp
// 每色循环 (Stage A: scalar work items):
for (int color = 0; color < graph.ActiveColorCount; color++)
{
    // Contact (SIMD, 已有)
    ContactSolverFunc.SolveContactsTask(..., color, useBias);

    ref var joints = ref graph.Colors[color].JointWorkItems;
    for (int i = 0; i < joints.Length; i++)
        JointSolverDispatch.SolveJoint(joints[i], solveCtx, useBias);
}

// Overflow (Contact)
ContactSolverFunc.SolveOverflowContacts(context, useBias);

// Overflow joints (同样 scalar)
ref var overflowJoints = ref graph.Colors[OverflowIndex].JointWorkItems;
for (int i = 0; i < overflowJoints.Length; i++)
    JointSolverDispatch.SolveJoint(overflowJoints[i], solveCtx, useBias);
```

### Stage B 引用

Per-type FPW4 Solve 需要额外定义 `GraphColorJoints` 构建、lane mask、7 类 SolveXxxJoints4Wide 方程与 job 调度。该内容移至 [JointSolveSIMD_StageB.md](JointSolveSIMD_StageB.md), 当前文档只规定 Stage A 的 scalar Solve。

---

## 6. 并行策略

| 场景 | 策略 |
|------|------|
| 每色关节数较少 | 主线程或单 job 内 scalar 遍历 `JointWorkItems` |
| 每色关节数较多 | `IJobParallelFor` 遍历 `JointWorkItems`, 仍保持 per-color 依赖链 |
| Overflow 关节 | 串行 scalar 遍历, 排在常规颜色之后 |
| Stage B | per-type FPW4 batch, 详见 [JointSolveSIMD_StageB.md](JointSolveSIMD_StageB.md) |

**性能**: Stage A 的主要收益来自 SoA 缓存、Joint WarmStart FPW4 和 per-island/per-color 调度。Solve 不承诺 FPW4 加速, Stage B 才评估 per-type SIMD 收益。

---

## 7. 冲量存储

子步循环结束后, 关节冲量已在 Per-Type SoA Pool 内就地更新 (Solve 直接写 `pool.Impulse[poolLocalIndex]` 等字段), 无需额外 Store 阶段 (与 Contact 不同, Contact 有 FPW4→ContactSim 的回写需求)。

---

## 7b. WarmStart SIMD 统一方案 (审阅细化 2026-04-13)

### 设计思路

所有 7 种关节的 WarmStart 执行同一通用冲量施加公式:

```
vA -= invMassA * P;    wA -= invIA * (cross(rA, P) + axialA);
vB += invMassB * P;    wB += invIB * (cross(rB, P) + axialB);
```

区别仅在于 P、AxialA、AxialB 如何从缓存冲量中计算——这是 Prepare 阶段的 per-type 预计算。WarmStart 使用统一 SIMD 内核。

### JointWarmStartCache (Prepare 阶段预计算)

```csharp
/// <summary>
/// 关节 WarmStart 预计算缓存。Prepare 阶段 per-type 填充,
/// WarmStart 阶段统一 SIMD 施加。64B = 1 cache line。
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public struct JointWarmStartCache  // 64B
{
    /// <summary>合成线性冲量 X (16B, 含 Y)</summary>
    public FP Px, Py;
    /// <summary>Body A 轴向冲量贡献</summary>
    public FP AxialA;
    /// <summary>Body B 轴向冲量贡献</summary>
    public FP AxialB;
    /// <summary>旋转后锚点 A (世界空间)</summary>
    public FP rAx, rAy;
    /// <summary>旋转后锚点 B (世界空间)</summary>
    public FP rBx, rBy;
}
```

### 7 种关节的 Prepare 预计算映射

| 关节类型 | P 计算 | AxialA / AxialB |
|---------|--------|----------------|
| **Revolute** | `LinearImpulse` | `SpringImpulse + MotorImpulse + Lower - Upper` (A=B) |
| **Distance** | `totalAxialImpulse * Normalize(separation)` | 0 (已合入 P) |
| **Weld** | `LinearImpulse` | `AngularImpulse` (A=B) |
| **Motor** | `LinearImpulse` | `AngularImpulse` (A=B) |
| **Mouse** | `LinearImpulse` | `AngularImpulse` (A=B, bodyA=sentinel) |
| **Prismatic** | `axial*axis + perp*perpImpulse` | `axial*a1 + perp*s1 + motor` / `axial*a2 + perp*s2 + motor` |
| **Wheel** | `axial*axisA + perp*perpA` | `axial*a1 + perp*s1 + motor` / `axial*a2 + perp*s2 + motor` |

### JointConstraintFPW4 (4 关节打包)

```csharp
/// <summary>
/// 4 个关节的 WarmStart 数据打包。不同类型的关节可混合打包
/// (因为 Prepare 已将冲量预计算为统一格式)。
/// </summary>
public struct JointConstraintFPW4  // ~192B
{
    public int4 IndexA, IndexB;       // Body SimIndex
    public FPW4 InvMassA, InvIA;      // 逆质量/惯性 A
    public FPW4 InvMassB, InvIB;      // 逆质量/惯性 B
    public FPW4 Px, Py;              // 预计算线性冲量
    public FPW4 AxialA, AxialB;      // 预计算角度冲量
    public FPW4 rAx, rAy;            // 旋转后锚点 A
    public FPW4 rBx, rBy;            // 旋转后锚点 B
}
```

### 统一 SIMD WarmStart 内核

```csharp
/// <summary>
/// [SIMD] 统一关节 WarmStart。与 Contact WarmStart 模式一致:
/// GatherVelocityOnly → Apply → Scatter。
/// 使用 GatherBodiesVelocityOnly_FP 仅 gather 速度 (3 字段, -57% 带宽)。
/// </summary>
[BurstCompile]
public static void WarmStartJointsFPW4(
    int startIndex, int endIndex,
    JointConstraintFPW4* constraints,
    BodyStateSoA* states)
{
    for (int i = startIndex; i < endIndex; i++)
    {
        ref JointConstraintFPW4 c = ref constraints[i];
        var bA = GatherBodiesVelocityOnly_FP(states, c.IndexA);
        var bB = GatherBodiesVelocityOnly_FP(states, c.IndexB);

        // 线性冲量
        bA.V.X = MulSubW(bA.V.X, c.InvMassA, c.Px);
        bA.V.Y = MulSubW(bA.V.Y, c.InvMassA, c.Py);
        bB.V.X = MulAddW(bB.V.X, c.InvMassB, c.Px);
        bB.V.Y = MulAddW(bB.V.Y, c.InvMassB, c.Py);

        // 角度冲量 = cross(r, P) + axial
        FPW4 crossA = FPW4.Sub(FPW4.Mul(c.rAx, c.Py), FPW4.Mul(c.rAy, c.Px));
        FPW4 crossB = FPW4.Sub(FPW4.Mul(c.rBx, c.Py), FPW4.Mul(c.rBy, c.Px));
        bA.W = MulSubW(bA.W, c.InvIA, FPW4.Add(crossA, c.AxialA));
        bB.W = MulAddW(bB.W, c.InvIB, FPW4.Add(crossB, c.AxialB));

        ScatterBodiesVelocityOnly_FP(states, c.IndexA, bA);
        ScatterBodiesVelocityOnly_FP(states, c.IndexB, bB);
    }
}
```

### 性能评估

| 维度 | 值 |
|------|-----|
| 混合类型打包 | 同色不同类型关节自由打包 (格式统一) |
| 填充浪费 | 每色最多 3 个 padding, 100 关节 / 12 色 ≈ 8/色 |
| 额外内存 | JointWarmStartCache 64B × 100 = 6.4KB; FPW4 块 192B × 25 = 4.8KB |
| 性能收益 | 100 关节: 标量 ~5000 cycles → SIMD ~1500 cycles (**-70%**) |
| 代码统一性 | WarmStart 内核与 Contact 的模式一致, type switch 不在 WarmStart 路径中 |

**Solve 保持标量**: M05 Stage A 正式定义为 per-color scalar Solve。各关节的 Solve 逻辑差异大 (限制、马达、弹簧), 不进入 `JointConstraintFPW4` 统一内核；per-type SIMD Solve 留给 Stage B。

---

## 8. Prepare 与 Solve 的数据依赖

```
Prepare 阶段 (每帧一次, 子步循环前):
    数据来源: BodySimSoA (Gather 后 Pos/Rot) + JointStore per-type SoA 缓存 + BodyMassRevisions
    输出: 写入 Per-Type SideStoreBlock 的世界锚点、有效质量、Softness、BodySoAIndex、JointWarmStartCache

Solve 阶段 (每子步两次: biased + unbiased):
    数据来源: BodyStateSoA (速度+增量) + Per-Type SideStoreBlock (Prepare 预计算数据)
    输出: 修改 BodyStateSoA velocity + Per-Type SoA impulse cache

关键约束:
    ECS PhysTransform 只在 Gather/Finalize 边界批量读写
    Prepare/Solve 均不随机访问 ECS Chunk
    FinalizePositions (#09) 在全部子步完成后才写回 ECS PhysTransform
    → Prepare 与 Solve 之间无读写竞争
```
