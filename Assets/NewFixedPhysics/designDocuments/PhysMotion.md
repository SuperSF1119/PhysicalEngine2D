# PhysMotion

## 开头综述

- 类型: `struct`
- 命名空间: `CustomECS.Physics`
- 说明: Body 速度 + 重力缩放。积分阶段一起读 (vel += gravity * gravScale * dt)。 32B = LinVelX(8B) + LinVelY(8B) + AngVel(8B) + GravityScale(8B) 合并自旧 PhysVelocity + PhysGravityScale, 减少 SoA 列数。 功能: 速度积分 + 重力缩放 — VelocityIntegration / Gather / FinalizePositions 读写 内存布局: SoA (字段连续列) — LinVelX[Cap] | LinVelY[Cap] | AngVel[Cap] | GravityScale[Cap] 各列 64B 对齐, 支持 SIMD 向量化积分。
- 源码位置:
  - [Components/BodyComponents.cs:45](../Components/BodyComponents.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `LinVelX` | long | 数据成员，供类型方法读取或更新。 |
| `LinVelY` | long | 线速度 X (Q31.32 定点数) |
| `AngVel` | long | 线速度 Y (Q31.32 定点数) |
| `GravityScale` | long | 角速度 (Q31.32 定点数, rad/s) |

### 方法参数总览

未检测到显式方法。

### 内部引用

未检测到与其他 NewFixedPhysics 类型的直接引用。
