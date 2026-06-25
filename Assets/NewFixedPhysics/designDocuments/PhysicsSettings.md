# PhysicsSettings

## 开头综述

- 类型: `struct`
- 命名空间: `CustomECS.Physics`
- 说明: 物理世界全局参数。在 [PhysicsWorld](PhysicsWorld.md).Create 时传入, 运行时部分字段可修改。 不可变字段 (Create 后只读) 在注释中标注 [Immutable]。 派生字段 (每帧 Step 自动计算) 在注释中标注 [Derived]。
- 源码位置:
  - [Core/PhysicsSettings.cs:18](../Core/PhysicsSettings.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `Dt` | [FP](FP.md) | 数据成员，供类型方法读取或更新。 |
| `SubStepCount` | int | 帧时间步长 (Q31.32)。由外部每帧传入, 非持久配置字段。 功能: 每帧物理步的时间长度 — Step(dt) 入口设置 |
| `Gravity` | [FVector2](FVector2.md) | 求解器子步数 (TGS)。每帧分为 SubStepCount 个子步, 每子步时间 h = Dt / SubStepCount。 增大提高稳定性 (堆叠/链式约束), 但线性增加 CPU 成本。默认 4。 功能: TGS 子步循环控制 — SolverSystem #06 子步循环次数 |
| `MaxLinearVelocity` | [FP](FP.md) | 世界重力向量 (Q31.32)。默认 (0, -10)。 功能: 重力加速度 — VelocityIntegration: dv += h * gravityScale * gravity |
| `MaxAngularVelocity` | [FP](FP.md) | 最大线速度 (Q31.32)。防止高速穿透和数值爆炸。默认 400。 功能: 线速度钳制上限 — VelocityIntegration 中 \|v\| &lt;= MaxLinearVelocity |
| `ContactHertz` | [FP](FP.md) | 最大角速度 (Q31.32, rad/s)。钳制为 min(MaxAngularVelocity, 0.25 * invH)。 0.25 * invH 上限确保单子步旋转不超过 ~90°。设置 AllowFastRotation 的 body 跳过此限制。 默认 60 rad/s (~3438°/s)。 功能: 角速度钳制上限 — VelocityIntegration 角速度限幅 |
| `ContactDampingRatio` | [FP](FP.md) | 接触约束频率 (Hz)。[Softness](Softness.md) 弹簧-阻尼模型的自然频率, 越高越刚。默认 30。 实际频率被钳制到 min(ContactHertz, 0.25 * invH)。 功能: 接触约束刚度 — ConstraintPrepare #05 [Softness](Softness.md) 计算 |
| `JointHertz` | [FP](FP.md) | 接触约束阻尼比。1.0 = 临界阻尼。默认 1.0。 功能: 接触约束阻尼 — ConstraintPrepare #05 [Softness](Softness.md) 计算 |
| `JointDampingRatio` | [FP](FP.md) | 关节约束频率 (Hz)。默认 60。 实际频率被钳制到 min(JointHertz, 0.125 * invH)。 功能: 关节约束刚度 — ConstraintPrepare #05 关节 [Softness](Softness.md) 计算 |
| `ContactPushOutVelocity` | [FP](FP.md) | 关节约束阻尼比。默认 1.0。 功能: 关节约束阻尼 — ConstraintPrepare #05 关节 [Softness](Softness.md) 计算 |
| `RestitutionThreshold` | [FP](FP.md) | 接触推出速度上限 (Q31.32, m/s)。防止深穿透时过度激进的位置校正。默认 3.0。 对齐 Box2D v3 b2_maxPushOutVelocity。 功能: 位置校正限幅 — SolveBiased 中软偏置速度钳制 |
| `SleepLinearThreshold` | [FP](FP.md) | 弹性恢复速度阈值 (Q31.32)。低于此值不弹跳 (防微小弹跳抖动)。默认 1.0。 功能: 弹性恢复判定 — RestitutionSystem #07 仅当相对速度 &gt; 此值时施加恢复冲量 |
| `SleepAngularThreshold` | [FP](FP.md) | 休眠线速度阈值 (Q31.32)。低于此值累积 SleepTime。默认 0.05。 功能: M06 休眠判定 — [SleepIslandSystem](SleepIslandSystem.md) #12 低速检测 |
| `SleepTimeThreshold` | [FP](FP.md) | 休眠角速度阈值 (Q31.32)。默认 0.05。 功能: M06 休眠判定 — [SleepIslandSystem](SleepIslandSystem.md) #12 低角速检测 |
| `HitEventThreshold` | [FP](FP.md) | 休眠时间阈值 (Q31.32, 秒)。SleepTime &gt;= 此值则进入休眠。默认 0.5。 功能: M06 休眠判定 — [SleepIslandSystem](SleepIslandSystem.md) #12 累积时间比较 |
| `EnableContinuous` | bool | Hit 事件冲量阈值 (Q31.32)。碰撞冲量 > 此值时产生 [ContactHitEvent](ContactHitEvent.md)。默认 1.0。 较高的值减少事件数量 (仅强碰撞), 较低的值使更多碰撞触发 Hit 事件。 功能: M04 Hit 事件触发阈值 — [EventCollectorJob](EventCollectorJob.md) #13 判定 MaxNormalImpulse > HitEventThreshold |
| `EnableSleep` | bool | 是否启用连续碰撞检测 (CCD, M07)。默认 true。 功能: M07 CCD 总开关 — [CCDSystem](CCDSystem.md) #10 入口检查 |
| `EnableWarmStarting` | bool | 是否启用休眠系统 (M06)。默认 true。 功能: M06 休眠总开关 — [SleepIslandSystem](SleepIslandSystem.md) #12 入口检查 |
| `WorldIndex` | byte | 是否启用暖启动 (WarmStart)。默认 true。 功能: TGS 暖启动开关 — SolverSystem #06 WarmStart 阶段跳过/执行 |
| `GridCellSize` | int | [Immutable] 世界实例索引 (0-255)。用于 [BodyHandle](BodyHandle.md)/[ShapeHandle](ShapeHandle.md)/[JointHandle](JointHandle.md) 构造。 多世界场景 (主世界 + 预测世界) 通过此字段区分 Handle 归属。默认 0。 功能: Handle 世界标识 — CreateBody/CreateJoint 时嵌入返回的 Handle |
| `GridW` | int | [Immutable] Grid 单元格大小 (Q16.16 int32)。推荐 = max(最大物体尺寸 × 2, 最小物体尺寸 × 22)。 功能: BroadPhase 空间网格参数 — [PerCellBVHArray](PerCellBVHArray.md).Create 传入 |
| `GridH` | int | [Immutable] Grid 水平单元格数。世界宽度 = GridW × CellSize。 功能: BroadPhase 网格尺寸 — [PerCellBVHArray](PerCellBVHArray.md).Create 传入 |
| `FatAABBMargin` | [FP](FP.md) | [Immutable] Grid 垂直单元格数。世界高度 = GridH × CellSize。 功能: BroadPhase 网格尺寸 — [PerCellBVHArray](PerCellBVHArray.md).Create 传入 |
| `EnableJobCompletionLogging` | bool | FatAABB 膨胀边距 (Q31.32)。BVH proxy 使用 FatAABB 减少帧间 BVH 更新频率。默认 0.5m。 功能: FatAABB 膨胀 — BroadPhase Pre-A FatAABB 计算 / WorldQuery 点查询展开 |
| `MaxSplitsPerStep` | int | Diagnostic switch for BroadPhase/NarrowPhase per-cell job completion logs. |
| `LargeIslandBodyThreshold` | int | 每帧最多执行的 island DFS 分裂数。按 BodyCount 降序优先拆大岛。默认 4。 功能: M06 岛屿分裂限制 — [IslandSystem](IslandSystem.md) #03 SplitDirtyIslands 上限 |
| `LargeIslandBlockThreshold` | int | 大岛并行阈值 (body 数)。SimBodyCount >= 此值的 island 使用 per-color IJobParallelFor 链; 低于此值的 island 使用 SmallIslandBatchSolverJob 内联路径。默认 512。 功能: M03B TGS 并行调度分层 — 大岛 per-color 并行, 小岛 fused batch |
| `SmallIslandBatchSize` | int | 大岛并行阈值 ([FPW4](FPW4.md) 约束 block 数)。即使 body 数不足, 总 [FPW4](FPW4.md) block 数 >= 此值时 也走大岛 per-color 并行路径。默认 256。设为 int.MaxValue 可禁用此条件。 功能: M03B TGS 并行调度分层 — 约束密集 island 也能受益于 intra-color 并行 |
| `MaxCCDSubSteps` | int | 小岛批处理粒度。SmallIslandBatchSolverJob 每 batch 处理的 island 数。默认 8。 值越小并行度越高但 job 开销越大; 值越大每 batch 工作量越多但可能负载不均。 功能: M03B TGS 并行调度 — SmallIslandBatchSolverJob batch 粒度 |
| `InvDt` | [FP](FP.md) | 单 bullet body 每帧最大 TOI 迭代次数。防止极端场景下 CCD 计算量失控。默认 4。 功能: M07 CCD 迭代限制 — [CCDSystem](CCDSystem.md) #10 per-bullet 迭代上限 |
| `SubStepDt` | [FP](FP.md) | [Derived] Dt 的倒数。Dt == 0 时为 0。 功能: 时间步倒数 — 速度→位移转换、[Softness](Softness.md) 计算 |
| `InvSubStepDt` | [FP](FP.md) | [Derived] 子步时间 h = Dt / SubStepCount。 功能: 子步时间 — TGS 子步积分 |

### 方法参数总览

| 方法 | 参数 | 类型 | 注解 |
|---|---|---|---|
| [Default](#default) | 无 | 无 | 无 |
| [EstimateGridCellSize](#estimategridcellsize) | `maxObjectSizeQ16` | int | 数量、容量或边界参数。 |
| [EstimateGridCellSize](#estimategridcellsize) | `minObjectSizeQ16` | int | 数量、容量或边界参数。 |
| [EstimateGridCellSize](#estimategridcellsize) | `maxObjectSize` | [FP](FP.md) | 数量、容量或边界参数。 |
| [EstimateGridCellSize](#estimategridcellsize) | `minObjectSize` | [FP](FP.md) | 数量、容量或边界参数。 |
| [EstimateGridCellSizeFromRadius](#estimategridcellsizefromradius) | `maxObjectRadiusQ16` | int | 数量、容量或边界参数。 |
| [EstimateGridCellSizeFromRadius](#estimategridcellsizefromradius) | `minObjectRadiusQ16` | int | 数量、容量或边界参数。 |
| [EstimateGridCellSizeFromRadius](#estimategridcellsizefromradius) | `maxObjectRadius` | [FP](FP.md) | 数量、容量或边界参数。 |
| [EstimateGridCellSizeFromRadius](#estimategridcellsizefromradius) | `minObjectRadius` | [FP](FP.md) | 数量、容量或边界参数。 |
| [SetEstimatedGridCellSize](#setestimatedgridcellsize) | `maxObjectSizeQ16` | int | 数量、容量或边界参数。 |
| [SetEstimatedGridCellSize](#setestimatedgridcellsize) | `minObjectSizeQ16` | int | 数量、容量或边界参数。 |
| [SetEstimatedGridCellSize](#setestimatedgridcellsize) | `maxObjectSize` | [FP](FP.md) | 数量、容量或边界参数。 |
| [SetEstimatedGridCellSize](#setestimatedgridcellsize) | `minObjectSize` | [FP](FP.md) | 数量、容量或边界参数。 |
| [SetEstimatedGridCellSizeFromRadius](#setestimatedgridcellsizefromradius) | `maxObjectRadiusQ16` | int | 数量、容量或边界参数。 |
| [SetEstimatedGridCellSizeFromRadius](#setestimatedgridcellsizefromradius) | `minObjectRadiusQ16` | int | 数量、容量或边界参数。 |
| [SetEstimatedGridCellSizeFromRadius](#setestimatedgridcellsizefromradius) | `maxObjectRadius` | [FP](FP.md) | 数量、容量或边界参数。 |
| [SetEstimatedGridCellSizeFromRadius](#setestimatedgridcellsizefromradius) | `minObjectRadius` | [FP](FP.md) | 数量、容量或边界参数。 |
| [SetEstimatedGridFromRadius](#setestimatedgridfromradius) | `worldWidthQ16` | int | 调用方传入的业务参数。 |
| [SetEstimatedGridFromRadius](#setestimatedgridfromradius) | `worldHeightQ16` | int | 调用方传入的业务参数。 |
| [SetEstimatedGridFromRadius](#setestimatedgridfromradius) | `maxObjectRadiusQ16` | int | 数量、容量或边界参数。 |
| [SetEstimatedGridFromRadius](#setestimatedgridfromradius) | `minObjectRadiusQ16` | int | 数量、容量或边界参数。 |
| [SetEstimatedGridFromRadius](#setestimatedgridfromradius) | `worldWidth` | [FP](FP.md) | 调用方传入的业务参数。 |
| [SetEstimatedGridFromRadius](#setestimatedgridfromradius) | `worldHeight` | [FP](FP.md) | 调用方传入的业务参数。 |
| [SetEstimatedGridFromRadius](#setestimatedgridfromradius) | `maxObjectRadius` | [FP](FP.md) | 数量、容量或边界参数。 |
| [SetEstimatedGridFromRadius](#setestimatedgridfromradius) | `minObjectRadius` | [FP](FP.md) | 数量、容量或边界参数。 |
| [ToQ16Size](#toq16size) | `size` | [FP](FP.md) | 调用方传入的业务参数。 |
| [EstimateGridCellCount](#estimategridcellcount) | `worldSizeQ16` | int | 调用方传入的业务参数。 |
| [EstimateGridCellCount](#estimategridcellcount) | `gridCellSizeQ16` | int | 调用方传入的业务参数。 |
| [SaturateInt32](#saturateint32) | `value` | long | 调用方传入的业务参数。 |
| [UpdateDerivedFields](#updatederivedfields) | `dt` | [FP](FP.md) | 时间步长或帧间隔参数。 |

### 内部引用

[BodyHandle](BodyHandle.md), [CCDSystem](CCDSystem.md), [ContactHitEvent](ContactHitEvent.md), [EventCollectorJob](EventCollectorJob.md), [FP](FP.md), [FPW4](FPW4.md), [FVector2](FVector2.md), [IslandSystem](IslandSystem.md), [JointHandle](JointHandle.md), [PerCellBVHArray](PerCellBVHArray.md), [PhysicsWorld](PhysicsWorld.md), [ShapeHandle](ShapeHandle.md), [SleepIslandSystem](SleepIslandSystem.md), [Softness](Softness.md)

## Default

[Derived] 子步时间倒数 invH = SubStepCount / Dt。 功能: 子步时间倒数 — 速度钳制 (MaxAngVel 与 0.25*invH 取较小值) / [Softness](Softness.md) 计算

- 签名:

```csharp
public static PhysicsSettings Default()
```

- 源码位置: [Core/PhysicsSettings.cs:251](../Core/PhysicsSettings.cs)
- 返回值: `[PhysicsSettings](PhysicsSettings.md)`

### 入参

无

### 伪代码

1. 返回 `new PhysicsSettings`.
2. 更新 `Dt`.
3. 更新 `SubStepCount`.
4. 更新 `Gravity`.
5. 更新 `MaxLinearVelocity`.
6. 更新 `MaxAngularVelocity`.
7. 更新 `ContactHertz`.
8. 更新 `ContactDampingRatio`.
9. 更新 `JointHertz`.
10. 更新 `JointDampingRatio`.
11. 更新 `ContactPushOutVelocity`.
12. 更新 `RestitutionThreshold`.
13. 更新 `SleepLinearThreshold`.
14. 更新 `SleepAngularThreshold`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[FP](FP.md), [FVector2](FVector2.md)

## EstimateGridCellSize

- 签名:

```csharp
public static int EstimateGridCellSize(int maxObjectSizeQ16, int minObjectSizeQ16)
```

- 源码位置: [Core/PhysicsSettings.cs:296](../Core/PhysicsSettings.cs)
- 返回值: `int`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `maxObjectSizeQ16` | int | 数量、容量或边界参数。 |
| `minObjectSizeQ16` | int | 数量、容量或边界参数。 |

### 伪代码

1. 更新 `long maxSize`.
2. 更新 `long minSize`.
3. 更新 `long fromMax`.
4. 更新 `long fromMin`.
5. 更新 `long estimate`.
6. 返回 `estimate > int.MaxValue ? int.MaxValue : (int)estimate`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 返回语句决定调用方能获取的结果或提前结束条件。

## EstimateGridCellSize

- 签名:

```csharp
public static int EstimateGridCellSize(FP maxObjectSize, FP minObjectSize)
```

- 源码位置: [Core/PhysicsSettings.cs:314](../Core/PhysicsSettings.cs)
- 返回值: `int`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `maxObjectSize` | [FP](FP.md) | 数量、容量或边界参数。 |
| `minObjectSize` | [FP](FP.md) | 数量、容量或边界参数。 |

### 伪代码

1. 返回 `EstimateGridCellSize(ToQ16Size(maxObjectSize), ToQ16Size(minObjectSize))`.

### 代码注解

- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[FP](FP.md)

## EstimateGridCellSizeFromRadius

- 签名:

```csharp
public static int EstimateGridCellSizeFromRadius(int maxObjectRadiusQ16, int minObjectRadiusQ16)
```

- 源码位置: [Core/PhysicsSettings.cs:326](../Core/PhysicsSettings.cs)
- 返回值: `int`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `maxObjectRadiusQ16` | int | 数量、容量或边界参数。 |
| `minObjectRadiusQ16` | int | 数量、容量或边界参数。 |

### 伪代码

1. 更新 `long maxRadius`.
2. 更新 `long minRadius`.
3. 更新 `long fromMax`.
4. 更新 `long fromMin`.
5. 更新 `long estimate`.
6. 返回 `SaturateInt32(estimate)`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

## EstimateGridCellSizeFromRadius

- 签名:

```csharp
public static int EstimateGridCellSizeFromRadius(FP maxObjectRadius, FP minObjectRadius)
```

- 源码位置: [Core/PhysicsSettings.cs:343](../Core/PhysicsSettings.cs)
- 返回值: `int`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `maxObjectRadius` | [FP](FP.md) | 数量、容量或边界参数。 |
| `minObjectRadius` | [FP](FP.md) | 数量、容量或边界参数。 |

### 伪代码

1. 返回 `EstimateGridCellSizeFromRadius(ToQ16Size(maxObjectRadius), ToQ16Size(minObjectRadius))`.

### 代码注解

- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[FP](FP.md)

## SetEstimatedGridCellSize

- 签名:

```csharp
public void SetEstimatedGridCellSize(int maxObjectSizeQ16, int minObjectSizeQ16)
```

- 源码位置: [Core/PhysicsSettings.cs:355](../Core/PhysicsSettings.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `maxObjectSizeQ16` | int | 数量、容量或边界参数。 |
| `minObjectSizeQ16` | int | 数量、容量或边界参数。 |

### 伪代码

1. 更新 `GridCellSize`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

## SetEstimatedGridCellSize

- 签名:

```csharp
public void SetEstimatedGridCellSize(FP maxObjectSize, FP minObjectSize)
```

- 源码位置: [Core/PhysicsSettings.cs:365](../Core/PhysicsSettings.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `maxObjectSize` | [FP](FP.md) | 数量、容量或边界参数。 |
| `minObjectSize` | [FP](FP.md) | 数量、容量或边界参数。 |

### 伪代码

1. 更新 `GridCellSize`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[FP](FP.md)

## SetEstimatedGridCellSizeFromRadius

- 签名:

```csharp
public void SetEstimatedGridCellSizeFromRadius(int maxObjectRadiusQ16, int minObjectRadiusQ16)
```

- 源码位置: [Core/PhysicsSettings.cs:375](../Core/PhysicsSettings.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `maxObjectRadiusQ16` | int | 数量、容量或边界参数。 |
| `minObjectRadiusQ16` | int | 数量、容量或边界参数。 |

### 伪代码

1. 更新 `GridCellSize`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

## SetEstimatedGridCellSizeFromRadius

- 签名:

```csharp
public void SetEstimatedGridCellSizeFromRadius(FP maxObjectRadius, FP minObjectRadius)
```

- 源码位置: [Core/PhysicsSettings.cs:385](../Core/PhysicsSettings.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `maxObjectRadius` | [FP](FP.md) | 数量、容量或边界参数。 |
| `minObjectRadius` | [FP](FP.md) | 数量、容量或边界参数。 |

### 伪代码

1. 更新 `GridCellSize`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[FP](FP.md)

## SetEstimatedGridFromRadius

- 签名:

```csharp
public void SetEstimatedGridFromRadius( int worldWidthQ16, int worldHeightQ16, int maxObjectRadiusQ16, int minObjectRadiusQ16)
```

- 源码位置: [Core/PhysicsSettings.cs:395](../Core/PhysicsSettings.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `worldWidthQ16` | int | 调用方传入的业务参数。 |
| `worldHeightQ16` | int | 调用方传入的业务参数。 |
| `maxObjectRadiusQ16` | int | 数量、容量或边界参数。 |
| `minObjectRadiusQ16` | int | 数量、容量或边界参数。 |

### 伪代码

1. 更新 `GridCellSize`.
2. 更新 `GridW`.
3. 更新 `GridH`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

## SetEstimatedGridFromRadius

- 签名:

```csharp
public void SetEstimatedGridFromRadius( FP worldWidth, FP worldHeight, FP maxObjectRadius, FP minObjectRadius)
```

- 源码位置: [Core/PhysicsSettings.cs:412](../Core/PhysicsSettings.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `worldWidth` | [FP](FP.md) | 调用方传入的业务参数。 |
| `worldHeight` | [FP](FP.md) | 调用方传入的业务参数。 |
| `maxObjectRadius` | [FP](FP.md) | 数量、容量或边界参数。 |
| `minObjectRadius` | [FP](FP.md) | 数量、容量或边界参数。 |

### 伪代码

1. 调用 `SetEstimatedGridFromRadius(...)`.
2. 调用 `ToQ16Size(...)`.
3. 调用 `ToQ16Size(...)`.

### 代码注解

- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[FP](FP.md)

## ToQ16Size

- 签名:

```csharp
static int ToQ16Size(FP size)
```

- 源码位置: [Core/PhysicsSettings.cs:429](../Core/PhysicsSettings.cs)
- 返回值: `int`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `size` | [FP](FP.md) | 调用方传入的业务参数。 |

### 伪代码

1. 如果满足 `size.RawValue <= 0`，进入条件分支。
2. 返回 `0`.
3. 更新 `long q16`.
4. 返回 `SaturateInt32(q16)`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[FP](FP.md)

## EstimateGridCellCount

- 签名:

```csharp
static int EstimateGridCellCount(int worldSizeQ16, int gridCellSizeQ16)
```

- 源码位置: [Core/PhysicsSettings.cs:438](../Core/PhysicsSettings.cs)
- 返回值: `int`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `worldSizeQ16` | int | 调用方传入的业务参数。 |
| `gridCellSizeQ16` | int | 调用方传入的业务参数。 |

### 伪代码

1. 如果满足 `worldSizeQ16 <= 0 || gridCellSizeQ16 <= 0`，进入条件分支。
2. 返回 `0`.
3. 更新 `long count`.
4. 返回 `count <= 0 ? 1 : SaturateInt32(count)`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

## SaturateInt32

- 签名:

```csharp
static int SaturateInt32(long value)
```

- 源码位置: [Core/PhysicsSettings.cs:447](../Core/PhysicsSettings.cs)
- 返回值: `int`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `value` | long | 调用方传入的业务参数。 |

### 伪代码

1. 返回 `value > int.MaxValue ? int.MaxValue : (int)value`.

### 代码注解

- 返回语句决定调用方能获取的结果或提前结束条件。

## UpdateDerivedFields

- 签名:

```csharp
public void UpdateDerivedFields(FP dt)
```

- 源码位置: [Core/PhysicsSettings.cs:452](../Core/PhysicsSettings.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `dt` | [FP](FP.md) | 时间步长或帧间隔参数。 |

### 伪代码

1. 更新 `Dt`.
2. 更新 `InvDt`.
3. 更新 `FP subStepFP`.
4. 更新 `SubStepDt`.
5. 更新 `InvSubStepDt`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。

### 关联类型

[FP](FP.md)
