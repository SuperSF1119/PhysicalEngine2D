# IntegratePositionsJob

## 开头综述

- 类型: `struct`
- 命名空间: `CustomECS.Physics`
- 说明: [BurstCompile] IJobParallelFor — 位置积分。 对每个 body: deltaPosition += velocity * h; deltaRotation = IntegrateRotation(deltaRotation, w*h)。 仅操作 [BodyStateSoA](BodyStateSoA.md), 不读 [BodySimSoA](BodySimSoA.md)。Kinematic 的速度由用户设定, 积分正常累积。
- 源码位置:
  - [Systems/IntegrateJobs.cs:182](../Systems/IntegrateJobs.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `DeltaPositionX` | long* | 非托管指针字段，需由创建和释放逻辑维护生命周期。 |
| `DeltaPositionY` | long* | 增量位移 X [bodyCount] (Q31.32, R/W)。 |
| `DeltaRotationC` | long* | 增量位移 Y [bodyCount] (Q31.32, R/W)。 |
| `DeltaRotationS` | long* | 增量旋转 cos [bodyCount] (Q31.32, R/W)。 |
| `VelocityX` | long* | 增量旋转 sin [bodyCount] (Q31.32, R/W)。 |
| `VelocityY` | long* | 线速度 X [bodyCount] (Q31.32, RO)。 |
| `AngularVelocity` | long* | 线速度 Y [bodyCount] (Q31.32, RO)。 |
| `HRaw` | long | 角速度 [bodyCount] (Q31.32, RO)。 |

### 方法参数总览

| 方法 | 参数 | 类型 | 注解 |
|---|---|---|---|
| [Execute](#execute) | `i` | int | 调用方传入的业务参数。 |

### 内部引用

[BodySimSoA](BodySimSoA.md), [BodyStateSoA](BodyStateSoA.md)

## Execute

子步时间 h = Dt / SubStepCount (Q31.32)。

- 签名:

```csharp
public unsafe void Execute(int i)
```

- 源码位置: [Systems/IntegrateJobs.cs:213](../Systems/IntegrateJobs.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `i` | int | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `FP h`.
2. 更新 `FP vx`.
3. 更新 `FP vy`.
4. 更新 `DeltaPositionX[i]`.
5. 更新 `DeltaPositionY[i]`.
6. 更新 `FP w`.
7. 更新 `FP dAngle`.
8. 更新 `Rot currentDeltaRot`.
9. 更新 `Rot newDeltaRot`.
10. 更新 `DeltaRotationC[i]`.
11. 更新 `DeltaRotationS[i]`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[FMath](FMath.md), [FP](FP.md), [Rot](Rot.md)
