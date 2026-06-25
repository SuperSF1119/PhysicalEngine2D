# GatherCopyJob

## 开头综述

- 类型: `struct`
- 命名空间: `CustomECS.Physics`
- 说明: [BurstCompile] IJobParallelFor — 将 body 数据从 ECS 结构拷贝到 SoA。 每个并行索引对应一个 awake body。通过 IslandToSimStart + per-island atomic counter 确定目标 simIndex (island-segmented)。 写入 [BodySimSoA](BodySimSoA.md) (质量/阻尼/力/[Transform](Transform.md)/标志 + SimToEntity) + [BodyStateSoA](BodyStateSoA.md) (速度初始化 + delta 清零) + EntityToSim 映射。 注: 实际集成时需与 CustomECS Chunk 遍历接口对接。 此处定义 per-body 逻辑和字段布局, 具体 Chunk 访问模式由 ECS 框架适配。
- 源码位置:
  - [Systems/GatherScatterJobs.cs:184](../Systems/GatherScatterJobs.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `GatherEntityIndices` | int* | 非托管指针字段，需由创建和释放逻辑维护生命周期。 |
| `GatherIslandIds` | int* | Body entity index 列表 [TotalBodyCount]。 功能: 建立 EntityToSim 映射; SimToEntity 反向映射。 |
| `IslandLocalCounters` | int* | Body 所属 island ID 列表 [TotalBodyCount]。 功能: 查 IslandToSimStart 确定 SoA 段。 |
| `IslandToSimStart` | int* | Per-island atomic counter (写入位置递增) [MaxIslandCapacity]。 功能: Interlocked.Add 确保同 island 内无竞争。 |
| `SrcPosX` | long* | IslandId → SimStartIndex 映射 (Phase 2.5 输出)。 |
| `SrcPosY` | long* | 帧起始位置 X [TotalBodyCount]。 |
| `SrcRotC` | long* | 帧起始位置 Y [TotalBodyCount]。 |
| `SrcRotS` | long* | 帧起始旋转 cos [TotalBodyCount]。 |
| `SrcInvMass` | long* | 帧起始旋转 sin [TotalBodyCount]。 |
| `SrcInvInertia` | long* | 逆质量 [TotalBodyCount]。 |
| `SrcLinDamping` | long* | 逆惯性 [TotalBodyCount]。 |
| `SrcAngDamping` | long* | 线性阻尼 [TotalBodyCount]。 |
| `SrcGravityScale` | long* | 角阻尼 [TotalBodyCount]。 |
| `SrcForceX` | long* | 重力缩放 [TotalBodyCount]。 |
| `SrcForceY` | long* | 累积外力 X [TotalBodyCount]。 |
| `SrcTorque` | long* | 累积外力 Y [TotalBodyCount]。 |
| `SrcFlags` | byte* | 累积力矩 [TotalBodyCount]。 |
| `SrcLinVelX` | long* | Body 标志位 [TotalBodyCount]。 |
| `SrcLinVelY` | long* | 线速度 X [TotalBodyCount]。 |
| `SrcAngVel` | long* | 线速度 Y [TotalBodyCount]。 |
| `DstSim` | [BodySimSoA](BodySimSoA.md) | 角速度 [TotalBodyCount]。 |
| `DstState` | [BodyStateSoA](BodyStateSoA.md) | [BodySimSoA](BodySimSoA.md) 视图 (目标 SoA 写入)。 |
| `EntityToSim` | int* | [BodyStateSoA](BodyStateSoA.md) 视图 (目标 SoA 写入)。 |

### 方法参数总览

| 方法 | 参数 | 类型 | 注解 |
|---|---|---|---|
| [Execute](#execute) | `bodyIdx` | int | 句柄或标识，用于定位存储记录。 |

### 内部引用

[BodySimSoA](BodySimSoA.md), [BodyStateSoA](BodyStateSoA.md), [FPW4](FPW4.md), [Transform](Transform.md)

## Execute

EntityIndex → SimIndex 全局映射表 [MaxEntityCount]。 功能: ConstraintPrepare 时 [FPW4](FPW4.md).IndexA = EntityToSim[contact.BodyEntityIdxA]。

- 签名:

```csharp
public void Execute(int bodyIdx)
```

- 源码位置: [Systems/GatherScatterJobs.cs:253](../Systems/GatherScatterJobs.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `bodyIdx` | int | 句柄或标识，用于定位存储记录。 |

### 伪代码

1. 更新 `int islandId`.
2. 更新 `int islandStart`.
3. 更新 `int localOffset`.
4. 更新 `int simIndex`.
5. 更新 `int entityIndex`.
6. 更新 `DstSim.PosX[simIndex]`.
7. 更新 `DstSim.PosY[simIndex]`.
8. 更新 `DstSim.RotC[simIndex]`.
9. 更新 `DstSim.RotS[simIndex]`.
10. 更新 `DstSim.InvMass[simIndex]`.
11. 更新 `DstSim.InvInertia[simIndex]`.
12. 更新 `DstSim.LinDamping[simIndex]`.
13. 更新 `DstSim.AngDamping[simIndex]`.
14. 更新 `DstSim.GravityScale[simIndex]`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[BodySimSoA](BodySimSoA.md), [BodyStateSoA](BodyStateSoA.md), [FP](FP.md)
