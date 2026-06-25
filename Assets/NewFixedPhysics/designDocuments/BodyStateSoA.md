# BodyStateSoA

## 开头综述

- 类型: `struct`
- 命名空间: `CustomECS.Physics`
- 说明: 求解器瞬态 Body 状态的视图 (速度 + 增量位移/旋转)。 不持有内存: 所有指针从 [PhysicsWorld](PhysicsWorld.md).BodyStateBlock (SideStoreBlock Transient) 通过  提取。SideStoreBlock 由统一 ChunkAllocator 管理。 每帧 GatherSystem 调用  重建视图并设置 。 SideStoreBlock 扩容后指针可能变化, 必须重新 FromBlock。 与  完全独立: BodyStateSoA 高频写 (每子步多次), [BodySimSoA](BodySimSoA.md) 几乎不写, 分离后 Solve 热循环仅触碰 BodyStateSoA → 最小 cache footprint。 Index 0 为哨兵 body (NullSimIndex): 速度/增量全零, DeltaRotationC = [FP](FP.md).One (单位旋转)。 Static body 和 SIMD padding lane 引用此索引, 冲量施加无效果。
- 源码位置:
  - [Solver/BodyStateSoA.cs:31](../Solver/BodyStateSoA.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `VelocityX` | long* | 非托管指针字段，需由创建和释放逻辑维护生命周期。 |
| `VelocityY` | long* | 线速度 X [Capacity] (Q31.32)。 功能: TGS 全程核心字段 — IntegrateVel/Solve/WarmStart/Restitution 读写。 |
| `AngularVelocity` | long* | 线速度 Y [Capacity] (Q31.32)。 功能: 同 VelocityX。 |
| `DeltaPositionX` | long* | 角速度 [Capacity] (Q31.32, rad/s)。 功能: 同 VelocityX。 |
| `DeltaPositionY` | long* | 增量位移 X (子步积分累积) [Capacity] (Q31.32)。Gather 时初始化为 0。 功能: IntegratePos 写 (v*h → delta); Solve 读 (计算分离量 s); Scatter 读。 |
| `DeltaRotationC` | long* | 增量位移 Y [Capacity] (Q31.32)。 功能: 同 DeltaPositionX。 |
| `DeltaRotationS` | long* | 增量旋转 cos [Capacity] (Q31.32)。Gather 时初始化为 [FP](FP.md).One (cos(0)=1)。 功能: IntegratePos 写 (旋转合成); Solve 读 (锚点旋转); Scatter 读。 |
| `Count` | int | 增量旋转 sin [Capacity] (Q31.32)。Gather 时初始化为 0 (sin(0)=0)。 功能: 同 DeltaRotationC。 |
| `NullSimIndex` | int | 当前有效 body 数 (GatherJob 后设置, 不含哨兵; 实际占用 SoA 索引 [1..Count])。 与 [BodySimSoA](BodySimSoA.md).Count 相同。 |

### 方法参数总览

| 方法 | 参数 | 类型 | 注解 |
|---|---|---|---|
| [FromBlock](#fromblock) | `block` | SideStoreBlock | `ref` 参数，方法会直接读写调用方传入的值。 |
| [InitializeSentinel](#initializesentinel) | `block` | SideStoreBlock | `ref` 参数，方法会直接读写调用方传入的值。 |

### 内部引用

[BodySimSoA](BodySimSoA.md), [FP](FP.md), [PhysicsWorld](PhysicsWorld.md)

## FromBlock

哨兵 SimIndex, 代表无效/Static body。速度全零, 冲量施加无效果。

- 签名:

```csharp
public static BodyStateSoA FromBlock(ref SideStoreBlock block)
```

- 源码位置: [Solver/BodyStateSoA.cs:72](../Solver/BodyStateSoA.cs)
- 返回值: `[BodyStateSoA](BodyStateSoA.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `block` | ref SideStoreBlock | `ref` 参数，方法会直接读写调用方传入的值。 |

### 伪代码

1. 返回 `new BodyStateSoA`.
2. 更新 `VelocityX`.
3. 更新 `VelocityY`.
4. 更新 `AngularVelocity`.
5. 更新 `DeltaPositionX`.
6. 更新 `DeltaPositionY`.
7. 更新 `DeltaRotationC`.
8. 更新 `DeltaRotationS`.
9. 更新 `Count`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[BodyStateFields](BodyStateFields.md)

## InitializeSentinel

- 签名:

```csharp
public static void InitializeSentinel(ref SideStoreBlock block)
```

- 源码位置: [Solver/BodyStateSoA.cs:100](../Solver/BodyStateSoA.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `block` | ref SideStoreBlock | `ref` 参数，方法会直接读写调用方传入的值。 |

### 伪代码

1. 更新 `long* velX`.
2. 更新 `long* velY`.
3. 更新 `long* angVel`.
4. 更新 `long* dpX`.
5. 更新 `long* dpY`.
6. 更新 `long* drC`.
7. 更新 `long* drS`.
8. 更新 `velX[0]`.
9. 更新 `velY[0]`.
10. 更新 `angVel[0]`.
11. 更新 `dpX[0]`.
12. 更新 `dpY[0]`.
13. 更新 `drC[0]`.
14. 更新 `drS[0]`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[BodyStateFields](BodyStateFields.md), [FP](FP.md)
