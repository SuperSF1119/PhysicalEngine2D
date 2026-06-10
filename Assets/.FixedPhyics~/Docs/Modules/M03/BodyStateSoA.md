# BodyStateSoA (求解器瞬态 Body 状态)

> 所属模块: [M03 TGS GraphColoring](../Module_03_TGS_GraphColoring.md)  
> 目标文件: `Solver/BodyStateSoA.cs`  
> 复用参考: `FixedBox2DV3/Dynamics/BodyState.cs`  
> 关联: [BodySimSoA](BodySimSoA.md) (独立 struct, body 常量数据)

## 职责

求解器工作用的瞬态 Body 状态。存储速度和增量位移/旋转, 在 **Per-Island TGS** 子步循环内被频繁读写。从 ECS Body Archetype Gather 到 **island-segmented SoA** 布局 (按 island 分段连续), 供 per-island 约束求解器高效读写。帧间复用 (Reset 不 Free)。

## 所属关系

- **逻辑所属**: PhysicsWorld 的成员 (唯一实例, 与 BodySimSoA 并列)
- **布局**: **Island-segmented** — 全局单一分配, 按 island 分段连续排列, 与 BodySimSoA 共享相同的 island 分段
- **写入来源**: [GatherScatterJobs](GatherScatterJobs.md) GatherJob (初始化速度, delta 清零, 按 island 分组)
- **TGS 内修改**: Per-Island IntegrateVelocitiesJob (速度), Per-Island ContactSolverFunc (速度+delta), Per-Island IntegratePositionsJob (delta)
- **写回目标**: [GatherScatterJobs](GatherScatterJobs.md) ScatterJob (写回 ECS PhysTransform/PhysMotion)

---

## Island-Segmented 布局

与 [BodySimSoA](BodySimSoA.md) 共享相同的 island-segmented 排列。Per-Island TGS 通过 `IslandSolveData.SimStartIndex + SimBodyCount` 确定操作范围。详细图示见 BodySimSoA.md。

---

## 与 BodySimSoA 的关系

BodyStateSoA 和 [BodySimSoA](BodySimSoA.md) 是两个 **完全独立** 的内存分配, 具有不同的读写模式:

| | BodyStateSoA | BodySimSoA |
|---|---|---|
| **内容** | 速度 + 增量位移/旋转 (可变) | 质量/阻尼/力/标志 (常量) |
| **TGS 内读写** | 每个阶段都 R/W | 仅 IntegrateVel 读 + IsSpeedCapped 写 |
| **Solve 热循环** | R/W (速度 + delta) | **不接触** (InvMass/InvI 已缓存到 FPW4) |
| **每 Body 大小** | 56B (7 × 8B) | 102B (12×8B + 2×1B + 1×4B, SoA 无 padding) |
| **10K bodies** | 560 KB | 1020 KB |

分离理由:
1. Solve 热循环 (最耗时) 只触碰 BodyStateSoA → 减少 cache 占用
2. BodyStateSoA 高频写 (每子步多次), BodySimSoA 几乎不写 → 避免 cache line 脏化传播
3. 独立分配 → 各自 64B 对齐, 无交叉 cache line 竞争

---

## SoA 字段

```csharp
/// <summary>
/// 求解器瞬态 Body 状态 (速度 + 增量位移/旋转)。
/// 
/// TGS 子步循环内被频繁读写的核心数据。
/// 从 ECS Body Archetype Gather 到 SoA 布局 (速度拷贝自 PhysMotion, delta 初始化为零/单位旋转)。
/// TGS 结束后由 ScatterJob 写回 ECS Chunks。
/// 帧间复用 (Reset 不 Free, 仅更新 Count)。
/// 
/// Index 0 = 哨兵 body (NullSimIndex):
///   速度/增量全部为零, DeltaRotationC = FP.One (单位旋转)。
///   Static body 和 SIMD padding lane 引用此索引, 冲量施加无效果。
///   Create 时一次性初始化, 帧间不变。真实 body 从 index 1 开始。
///   Capacity = MaxBody + 1 (含哨兵位)。
/// </summary>
public unsafe struct BodyStateSoA : IDisposable
{
    // --- 速度 (IntegrateVel R/W, Solve R/W, WarmStart R/W, Restitution R/W) ---

    /// <summary>线速度 X [Capacity] (Q31.32)</summary>
    public long* VelocityX;
    /// <summary>线速度 Y [Capacity] (Q31.32)</summary>
    public long* VelocityY;
    /// <summary>角速度 [Capacity] (Q31.32)</summary>
    public long* AngularVelocity;

    // --- 增量位移/旋转 (IntegratePos W, Solve R/W, Finalize R) ---

    /// <summary>增量位移 X (子步积分累积) [Capacity] (Q31.32)</summary>
    public long* DeltaPositionX;
    /// <summary>增量位移 Y [Capacity] (Q31.32)</summary>
    public long* DeltaPositionY;
    /// <summary>增量旋转 cos [Capacity] (Q31.32, 初始化为 FP.One)</summary>
    public long* DeltaRotationC;
    /// <summary>增量旋转 sin [Capacity] (Q31.32, 初始化为 0)</summary>
    public long* DeltaRotationS;

    /// <summary>当前分配容量 (所有指针的数组长度)</summary>
    public int Capacity;
    /// <summary>当前有效 body 数 (GatherJob 后设置, 与 BodySimSoA.Count 相同)</summary>
    public int Count;
}
```

**每 Body**: 7 × 8B = **56B**  
**10K bodies**: **560 KB**

---

## 各管线阶段使用矩阵

```
管线阶段                    BodyStateSoA 字段访问
──────────────────────────────────────────────────────────────────────────
#04 GatherSystem           WRITE VelocityX/Y/AngVel (从 PhysMotion 拷贝)
                           WRITE DeltaPos/Rot (初始化: pos=0, rot=identity)

#05 ConstraintPrepare      READ  VelocityX/Y/AngVel (计算相对速度, 构建约束)

┌─ TGS SubStep × N ──────────────────────────────────────────────────────
│ IntegrateVelocities      R/W   VelocityX/Y/AngVel
│
│ WarmStart (sub==0)       R/W   VelocityX/Y/AngVel
│
│ SolveBiased              R/W   VelocityX/Y/AngVel  (施加冲量)
│                          READ  DeltaPosX/Y, DeltaRotC/S  (计算分离量 s)
│                          ⚠ 注意: Solve 不写 Delta — 仅 IntegratePositions 写入
│
│ IntegratePositions       READ  VelocityX/Y/AngVel
│                          R/W   DeltaPosX/Y, DeltaRotC/S  (累积增量)
│
│ SolveUnbiased            R/W   VelocityX/Y/AngVel  (施加冲量)
│                          READ  DeltaPosX/Y, DeltaRotC/S  (计算分离量 s)
│                          ⚠ 同上: 不写 Delta
└─────────────────────────────────────────────────────────────────────────

#07 Restitution            R/W   VelocityX/Y/AngVel

#08 StoreImpulses          READ  (冲量缓存在约束中, 不直接读 BodyStateSoA)

#09 FinalizePositions (Scatter)   READ  全部 7 字段 → 写回 ECS PhysTransform + PhysMotion
```

---

## Gather / Scatter 流程

```
ECS PhysMotion Chunks  ──[GatherCopyJob]──►  BodyStateSoA (速度初始化, delta=0)
                                                    │
                                    [TGS 子步循环 × N: IntegrateVel → Solve → IntegratePos → Solve]
                                                    │
BodyStateSoA  ──[ScatterFinalizeJob]──►  ECS PhysTransform (位置更新)
                                         ECS PhysMotion (速度回写)
```

详见 [GatherScatterJobs](GatherScatterJobs.md)。

### SIMD Gather (ContactSolverFunc.GatherBodies_FP)

约束求解器内部将 4 个 body 的状态 gather 到 BodyStateFPW4 (宽体) 进行 4-lane SIMD 求解:

```csharp
/// <summary>
/// 4 个 body 的状态打包为 SIMD 宽体。
/// 由 ContactSolverFunc.GatherBodies_FP 从 BodyStateSoA 中按 IndexA/B 索引读取。
/// </summary>
public struct BodyStateFPW4
{
    public FVec2W4 V;    // 4 线速度
    public FPW4 W;       // 4 角速度
    public FVec2W4 Dp;   // 4 增量位移
    public FRotW4 Dq;    // 4 增量旋转
}
```

---

## 内存管理

- **分配**: PhysicsWorld.Create 时分配初始容量 (与 BodySimSoA 同步, 建议 4095+1, +1 为哨兵, 总 4096 = 2^12), 同时初始化 index 0 (哨兵: 全零, DeltaRotationC = FP.One)
- **扩容**: 与 BodySimSoA 同步扩容 (GatherPrefixSumJob 后检查 TotalBodyCount + 1 > Capacity), 扩容后哨兵位自动保留 (index 0 内容不变, 新内存由 Gather 填充)
- **释放**: PhysicsWorld.Dispose 时释放
- **帧间复用**: Reset 仅将 Count 设为 0, 不释放内存, 不重置哨兵 (零 GC)
