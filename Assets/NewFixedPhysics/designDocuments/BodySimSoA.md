# BodySimSoA

## 开头综述

- 类型: `struct`
- 命名空间: `CustomECS.Physics`
- 说明: 求解器瞬态 Body 常量的视图 (质量/阻尼/力/[Transform](Transform.md)/标志)。 不持有内存: 所有指针从 [PhysicsWorld](PhysicsWorld.md).BodySimBlock (SideStoreBlock Transient) 通过  提取。SideStoreBlock 由统一 ChunkAllocator 管理。 每帧 GatherSystem 调用  重建视图并设置 。 SideStoreBlock 扩容后指针可能变化, 必须重新 FromBlock。 与  访问模式互补: BodySimSoA 在 TGS 内几乎不写 (只有 IsSpeedCapped 在 IntegrateVel 写), 属于 Read-Heavy; [BodyStateSoA](BodyStateSoA.md) 高频写。 分离存储使 Solve 热循环的 cache line 不被 Sim 冷数据污染。 Index 0 为哨兵 body (NullSimIndex): InvMass=InvInertia=0, 所有字段为零, 使 Static body 在求解时无需特殊分支。
- 源码位置:
  - [Solver/BodySimSoA.cs:32](../Solver/BodySimSoA.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `PosX` | long* | 非托管指针字段，需由创建和释放逻辑维护生命周期。 |
| `PosY` | long* | 帧起始位置 X [Capacity] (Q31.32)。 功能: ConstraintPrepare 读 — 计算世界空间锚点 (pos + [Rot](Rot.md)*localAnchor)。 |
| `RotC` | long* | 帧起始位置 Y [Capacity] (Q31.32)。 功能: 同 PosX。 |
| `RotS` | long* | 帧起始旋转余弦 [Capacity] (Q31.32)。 功能: ConstraintPrepare 读 — 旋转锚点到世界空间。 |
| `InvMass` | long* | 帧起始旋转正弦 [Capacity] (Q31.32)。 功能: 同 RotC。 |
| `InvInertia` | long* | 逆质量 [Capacity] (Q31.32)。Static/Kinematic = 0。 功能: ConstraintPrepare — 缓存到 [FPW4](FPW4.md) 通道; IntegrateVel — force → dv。 |
| `LinDamping` | long* | 逆惯性 [Capacity] (Q31.32)。Static/Kinematic = 0。 功能: 同 InvMass。 |
| `AngDamping` | long* | 线性阻尼系数 [Capacity] (Q31.32)。 功能: IntegrateVel 读 — linDamp = 1/(1 + h*LinDamping)。 |
| `GravityScale` | long* | 角阻尼系数 [Capacity] (Q31.32)。 功能: IntegrateVel 读 — angDamp = 1/(1 + h*AngDamping)。 |
| `ForceX` | long* | 重力缩放因子 [Capacity] (Q31.32)。Static = 0。 功能: IntegrateVel 读 — dv += h * gravityScale * gravity。 |
| `ForceY` | long* | 累积外力 X [Capacity] (Q31.32)。 功能: IntegrateVel 读 — dv += h * invMass * forceX。Scatter 后清零。 |
| `Torque` | long* | 累积外力 Y [Capacity] (Q31.32)。 功能: 同 ForceX。 |
| `Flags` | byte* | 累积力矩 [Capacity] (Q31.32)。 功能: IntegrateVel 读 — dw += h * invInertia * torque。Scatter 后清零。 |
| `IsSpeedCapped` | byte* | Body 标志位 [Capacity] (1B)。bit0=IsBullet, bit1=FixedRotation, bit2=AllowFastRotation。 功能: IntegrateVel 读 (AllowFastRotation 跳过角速度钳制); CCD (IsBullet)。 |
| `SimToEntity` | int* | 本帧速度是否被钳制 [Capacity] (1B)。IntegrateVel 写, CCD 读, Scatter 清零。 功能: CCD 判断高速 body 条件 (IsBullet \|\| IsSpeedCapped)。 |
| `Count` | int | simIndex → entityIndex 反向映射 [Capacity] (4B, int)。 功能: [ScatterFinalizeJob](ScatterFinalizeJob.md) 通过 SimToEntity[simIndex] 定位 ECS entity 写回。 |

### 方法参数总览

| 方法 | 参数 | 类型 | 注解 |
|---|---|---|---|
| [FromBlock](#fromblock) | `block` | SideStoreBlock | `ref` 参数，方法会直接读写调用方传入的值。 |
| [InitializeSentinel](#initializesentinel) | `block` | SideStoreBlock | `ref` 参数，方法会直接读写调用方传入的值。 |

### 内部引用

[BodyStateSoA](BodyStateSoA.md), [FPW4](FPW4.md), [PhysicsWorld](PhysicsWorld.md), [Rot](Rot.md), [ScatterFinalizeJob](ScatterFinalizeJob.md), [Transform](Transform.md)

## FromBlock

当前有效 body 数 (GatherJob 后设置, 不含哨兵; 实际占用 SoA 索引 [1..Count])。 与 [BodyStateSoA](BodyStateSoA.md).Count 相同。

- 签名:

```csharp
public static BodySimSoA FromBlock(ref SideStoreBlock block)
```

- 源码位置: [Solver/BodySimSoA.cs:112](../Solver/BodySimSoA.cs)
- 返回值: `[BodySimSoA](BodySimSoA.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `block` | ref SideStoreBlock | `ref` 参数，方法会直接读写调用方传入的值。 |

### 伪代码

1. 返回 `new BodySimSoA`.
2. 更新 `PosX`.
3. 更新 `PosY`.
4. 更新 `RotC`.
5. 更新 `RotS`.
6. 更新 `InvMass`.
7. 更新 `InvInertia`.
8. 更新 `LinDamping`.
9. 更新 `AngDamping`.
10. 更新 `GravityScale`.
11. 更新 `ForceX`.
12. 更新 `ForceY`.
13. 更新 `Torque`.
14. 更新 `Flags`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[BodySimFields](BodySimFields.md)

## InitializeSentinel

- 签名:

```csharp
public static void InitializeSentinel(ref SideStoreBlock block)
```

- 源码位置: [Solver/BodySimSoA.cs:148](../Solver/BodySimSoA.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `block` | ref SideStoreBlock | `ref` 参数，方法会直接读写调用方传入的值。 |

### 伪代码

1. 更新 `long* posX`.
2. 更新 `long* posY`.
3. 更新 `long* rotC`.
4. 更新 `long* rotS`.
5. 更新 `long* invMass`.
6. 更新 `long* invInertia`.
7. 更新 `long* linDamp`.
8. 更新 `long* angDamp`.
9. 更新 `long* gravScale`.
10. 更新 `long* forceX`.
11. 更新 `long* forceY`.
12. 更新 `long* torque`.
13. 更新 `byte* flags`.
14. 更新 `byte* speedCap`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[BodySimFields](BodySimFields.md), [FP](FP.md)
