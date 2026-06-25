# IntegrateVelocitiesJob

## 开头综述

- 类型: `struct`
- 命名空间: `CustomECS.Physics`
- 说明: [BurstCompile] IJobParallelFor — 速度积分 (Force + Gravity + Damping + Clamp)。 对每个 body (Gather 时已筛选为 awake Dynamic + Kinematic): 1. Padé 阻尼近似; 2. 外力+重力→速度增量; 3. 力矩→角速度增量; 4. 合成 (dv + linDamp*v_old); 5. 线速度钳制; 6. 角速度钳制 (跳过 AllowFastRotation)。 Kinematic: InvMass=0 → 力/重力项归零, 仅阻尼+钳制。Static: 不参与 (NullSimIndex)。 每子步重复执行, 读取相同 Force/Torque (N 子步共计等效完整帧冲量)。
- 源码位置:
  - [Systems/IntegrateJobs.cs:35](../Systems/IntegrateJobs.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `VelocityX` | long* | 非托管指针字段，需由创建和释放逻辑维护生命周期。 |
| `VelocityY` | long* | 线速度 X [bodyCount] (Q31.32, R/W)。 |
| `AngularVelocity` | long* | 线速度 Y [bodyCount] (Q31.32, R/W)。 |
| `InvMass` | long* | 角速度 [bodyCount] (Q31.32, R/W)。 |
| `InvInertia` | long* | 逆质量 [bodyCount] (Q31.32, RO)。 |
| `LinDamping` | long* | 逆惯性 [bodyCount] (Q31.32, RO)。 |
| `AngDamping` | long* | 线性阻尼 [bodyCount] (Q31.32, RO)。 |
| `GravityScale` | long* | 角阻尼 [bodyCount] (Q31.32, RO)。 |
| `ForceX` | long* | 重力缩放 [bodyCount] (Q31.32, RO)。 |
| `ForceY` | long* | 累积外力 X [bodyCount] (Q31.32, RO)。 |
| `Torque` | long* | 累积外力 Y [bodyCount] (Q31.32, RO)。 |
| `Flags` | byte* | 累积力矩 [bodyCount] (Q31.32, RO)。 |
| `IsSpeedCapped` | byte* | Body 标志位 [bodyCount] (1B, RO)。bit0=IsBullet, bit1=AllowFastRotation。 |
| `GravityRawX` | long | 速度是否被钳制 [bodyCount] (1B, W)。CCD 判断高速 body。 |
| `GravityRawY` | long | 世界重力 X (Q31.32)。 |
| `HRaw` | long | 世界重力 Y (Q31.32)。 |
| `MaxLinVelSqRaw` | long | 子步时间 h = Dt / SubStepCount (Q31.32)。 |
| `MaxAngVelSqRaw` | long | 最大线速度平方 (Q31.32)。 |
| `MaxLinVelRaw` | long | 最大角速度平方 (Q31.32)。 |
| `MaxAngVelRaw` | long | 最大线速度 (Q31.32)。 |

### 方法参数总览

| 方法 | 参数 | 类型 | 注解 |
|---|---|---|---|
| [Execute](#execute) | `i` | int | 调用方传入的业务参数。 |

### 内部引用

未检测到与其他 NewFixedPhysics 类型的直接引用。

## Execute

最大角速度 (Q31.32)。

- 签名:

```csharp
public unsafe void Execute(int i)
```

- 源码位置: [Systems/IntegrateJobs.cs:104](../Systems/IntegrateJobs.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `i` | int | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `FP h`.
2. 更新 `FP one`.
3. 更新 `FP linDampCoeff`.
4. 更新 `FP angDampCoeff`.
5. 更新 `FP invMass`.
6. 更新 `FP gScale`.
7. 更新 `FP dvx`.
8. 更新 `FP dvy`.
9. 更新 `FP invInertia`.
10. 更新 `FP dw`.
11. 更新 `FP vx`.
12. 更新 `FP vy`.
13. 更新 `FP w`.
14. 更新 `byte capped`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[FP](FP.md), [PhysBodyFlags](PhysBodyFlags.md)
