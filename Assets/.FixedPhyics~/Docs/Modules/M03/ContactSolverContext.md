# ContactSolverContext (求解器上下文)

> 所属模块: [M03 TGS GraphColoring](../Module_03_TGS_GraphColoring.md)  
> 目标文件: `Solver/ContactSolverContext.cs`  
> 特性: `unsafe struct`, 只在栈上存活

## 职责

打包 **per-island** 求解器所需的全部引用和参数, 避免逐函数传递大量指针。每个 island task 构建一个实例, 作为 ContactSolverFunc 所有方法的统一入参。

## 所属关系

- **创建者**: ScheduleIslandSolverChain (每个 island task 入口构建)
- **消费者**: ContactSolverFunc 的所有 5 阶段方法
- **生命周期**: 栈变量, 单帧内有效

---

## 结构定义

```csharp
/// <summary>
/// 约束求解器上下文 (Per-Island)。打包所有求解相关的指针和参数。
/// 每个 island task 开始时由 ScheduleIslandSolverChain 构建, 传递给 ContactSolverFunc。
/// </summary>
public unsafe struct ContactSolverContext
{
    // --- 数据源 ---
    
    /// <summary>Body 可变状态 SoA (速度 + 增量位移, TGS 全程 R/W)</summary>
    public BodyStateSoA* BodyStates;
    
    /// <summary>
    /// Body 常量 SoA (质量/阻尼/力/标志, Prepare 时读取 InvMass/InvInertia)。
    /// VelocityIntegration 审阅新增。
    /// </summary>
    public BodySimSoA* BodySims;
    
    /// <summary>
    /// EntityIndex → SimIndex 映射表。
    /// Prepare 时将 ContactStore.BodyEntityIdxA/B 解析为 SimIndex,
    /// 缓存到 FPW4.IndexA/IndexB, Solve 热循环零间接寻址。
    /// VelocityIntegration 审阅新增。
    /// </summary>
    public int* EntityToSim;
    
    /// <summary>Per-Island 约束图着色 (颜色 → 约束列表, 取代全局 ConstraintGraph)</summary>
    public IslandConstraintGraph* Graph;
    
    /// <summary>ContactStore 引用 (读取 ContactSim 数据)</summary>
    public ContactStore* Contacts;
    
    /// <summary>ShapeStore 引用 (读取 shape anchor)</summary>
    public ShapeStore* Shapes;

    // --- 求解参数 ---
    
    /// <summary>子步逆时间步长 (1/h)</summary>
    public FP InvH;
    
    /// <summary>子步时间步长 (h)</summary>
    public FP H;
    
    /// <summary>dynamic-dynamic 接触软约束参数</summary>
    public Softness ContactSoftness;
    
    /// <summary>dynamic-static 接触软约束参数 (频率 × 2)</summary>
    public Softness StaticSoftness;
    
    /// <summary>
    /// 接触推出速度上限 (Q31.32, m/s)。
    /// SolveBiased 中软偏置钳制: max(BiasRate * s, -PushOutVelocity)。
    /// 防止深穿透过度校正。对齐 Box2D v3 b2_maxPushOutVelocity。
    /// </summary>
    public FP PushOutVelocity;

    /// <summary>弹性恢复速度阈值</summary>
    public FP RestitutionThreshold;
    
    /// <summary>当前帧 body 总数 (用于 bounds check)</summary>
    public int BodyCount;
    
    /// <summary>活跃颜色数量</summary>
    public int ActiveColorCount;

    // --- SIMD 约束缓冲区 ---
    
    /// <summary>
    /// 每个颜色的 FPW4 packed 约束数组指针。
    /// 索引: [colorIndex] → ContactConstraintFPW4*
    /// </summary>
    public ContactConstraintFPW4** ColorConstraints;
    
    /// <summary>每个颜色的约束数量 (FPW4 块数)</summary>
    public int* ColorConstraintCounts;
    
    /// <summary>Overflow (非图着色) 约束, 标量处理</summary>
    public ContactConstraint* OverflowConstraints;
    
    /// <summary>Overflow 约束数量</summary>
    public int OverflowConstraintCount;
}
```

---

## 内存布局

| 字段 | Size | 累积 |
|------|------|------|
| BodyStates* | 8B | 8 |
| BodySims* | 8B | 16 |
| EntityToSim* | 8B | 24 |
| Graph* (IslandConstraintGraph) | 8B | 32 |
| Contacts* | 8B | 40 |
| Shapes* | 8B | 48 |
| InvH | 8B | 56 |
| H | 8B | 64 |
| ContactSoftness | 24B | 88 |
| StaticSoftness | 24B | 112 |
| PushOutVelocity | 8B | 120 |
| RestitutionThreshold | 8B | 128 |
| BodyCount | 4B | 132 |
| ActiveColorCount | 4B | 136 |
| ColorConstraints** | 8B | 144 |
| ColorConstraintCounts* | 8B | 152 |
| OverflowConstraints* | 8B | 160 |
| OverflowConstraintCount | 4B | 164 |
| **padding** | 4B | **168B** |

168B 整体 (≈ 2.6 cache lines)。通常作为栈变量传 `in`, 零堆分配。

SolveBiased 审阅变更: 新增 PushOutVelocity (8B), 总大小从 160B 增长到 168B。

---

## 实现注意事项

### 仅限栈变量, 不可持久化

ContactSolverContext 包含原始指针 (`BodyStateSoA*`, `IslandConstraintGraph*` 等), 这些指针在帧间可能因扩容而失效。**严禁**:
- 将 ContactSolverContext 存入 `NativeArray` 或任何持久容器
- 将 ContactSolverContext 作为 Job struct 的字段 (Job 执行时指针可能悬空)
- 跨帧缓存 ContactSolverContext 实例

**正确用法**: 每个 island task 在 `ScheduleIslandSolverChain` 入口构建, 通过 `in` 参数传递给各 Schedule 辅助函数, 函数内将所需指针拆解到具体 Job struct 的字段中 (Job struct 持有 `long*` 等原始指针, 不持有整个 Context)。

### 开发期安全检查

在 `#if ENABLE_UNITY_COLLECTIONS_CHECKS` 条件下, 可在 Context 构建时添加指针有效性断言:
```csharp
#if ENABLE_UNITY_COLLECTIONS_CHECKS
Debug.Assert(BodyStates != null, "BodyStateSoA not initialized");
Debug.Assert(BodySims != null, "BodySimSoA not initialized");
Debug.Assert(Graph != null, "IslandConstraintGraph not initialized");
Debug.Assert(BodyCount > 0, "No bodies to solve");
#endif
```
