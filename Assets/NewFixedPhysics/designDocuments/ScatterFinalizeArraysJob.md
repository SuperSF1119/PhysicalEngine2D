# ScatterFinalizeArraysJob

## 开头综述

- 类型: `struct`
- 命名空间: `CustomECS.Physics`
- 说明: [BurstCompile] IJobParallelFor — 将 TGS 结果写回 ECS。 对每个 simIndex: 1. 位置更新: position += DeltaPosition; 2. 旋转更新: rotation = Normalize(Mul(DeltaRotation, rotation)); 3. 质心换算: position = center - Rotate(rotation, localCenter); 4. 速度回写: LinVel/AngVel = [BodyStateSoA](BodyStateSoA.md) 最终速度; 5. Force 清零。 IsSpeedCapped 保留不清零: #10 CCD 系统需读取此标志判定高速 body 是否需要 TOI 扫描。 清零由 CCD 完成后的 [ClearSpeedFlagsJob](ClearSpeedFlagsJob.md) (#10.5) 负责。 无竞争: 每个 entity 在 SoA 中唯一, 不会有两个 simIndex 写同一 entity。
- 源码位置:
  - [Systems/GatherScatterJobs.cs:460](../Systems/GatherScatterJobs.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `VelocityX` | long* | 非托管指针字段，需由创建和释放逻辑维护生命周期。 |
| `VelocityY` | long* | 最终线速度 X [bodyCount] (RO)。 |
| `AngularVelocity` | long* | 最终线速度 Y [bodyCount] (RO)。 |
| `DeltaPositionX` | long* | 最终角速度 [bodyCount] (RO)。 |
| `DeltaPositionY` | long* | 增量位移 X [bodyCount] (RO)。 |
| `DeltaRotationC` | long* | 增量位移 Y [bodyCount] (RO)。 |
| `DeltaRotationS` | long* | 增量旋转 cos [bodyCount] (RO)。 |
| `SimToEntity` | int* | 增量旋转 sin [bodyCount] (RO)。 |
| `SimPosX` | long* | simIndex → entityIndex 反向映射 [bodyCount]。 |
| `SimPosY` | long* | 帧起始位置 X (计算质心用) [bodyCount]。 |
| `SimRotC` | long* | 帧起始位置 Y [bodyCount]。 |
| `SimRotS` | long* | 帧起始旋转 cos [bodyCount]。 |
| `DstPosX` | long* | 帧起始旋转 sin [bodyCount]。 |
| `DstPosY` | long* | ECS 位置 X 目标 [MaxEntityCount]。 |
| `DstRotC` | long* | ECS 位置 Y 目标 [MaxEntityCount]。 |
| `DstRotS` | long* | ECS 旋转 cos 目标 [MaxEntityCount]。 |
| `DstLinVelX` | long* | ECS 旋转 sin 目标 [MaxEntityCount]。 |
| `DstLinVelY` | long* | ECS 线速度 X 目标 [MaxEntityCount]。 |
| `DstAngVel` | long* | ECS 线速度 Y 目标 [MaxEntityCount]。 |
| `DstForceX` | long* | ECS 角速度目标 [MaxEntityCount]。 |
| `DstForceY` | long* | ECS 累积力 X 目标 (清零) [MaxEntityCount]。 |
| `DstTorque` | long* | ECS 累积力 Y 目标 (清零) [MaxEntityCount]。 |
| `LocalCenterX` | long* | ECS 力矩目标 (清零) [MaxEntityCount]。 |
| `LocalCenterY` | long* | Local center X [MaxEntityCount] (RO)。 |

### 方法参数总览

| 方法 | 参数 | 类型 | 注解 |
|---|---|---|---|
| [Execute](#execute) | `simIndex` | int | 句柄或标识，用于定位存储记录。 |

### 内部引用

[BodyStateSoA](BodyStateSoA.md), [ClearSpeedFlagsJob](ClearSpeedFlagsJob.md)

## Execute

Local center Y [MaxEntityCount] (RO)。

- 签名:

```csharp
public void Execute(int simIndex)
```

- 源码位置: [Systems/GatherScatterJobs.cs:521](../Systems/GatherScatterJobs.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `simIndex` | int | 句柄或标识，用于定位存储记录。 |

### 伪代码

1. 更新 `int entityIndex`.
2. 更新 `FP cx`.
3. 更新 `FP cy`.
4. 更新 `FP oldC`.
5. 更新 `FP oldS`.
6. 更新 `FP dC`.
7. 更新 `FP dS`.
8. 更新 `FP newC`.
9. 更新 `FP newS`.
10. 更新 `Rot newRot`.
11. 更新 `newC`.
12. 更新 `newS`.
13. 更新 `FP lcx`.
14. 更新 `FP lcy`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[ClearSpeedFlagsJob](ClearSpeedFlagsJob.md), [FMath](FMath.md), [FP](FP.md), [Rot](Rot.md), [Transform](Transform.md)
