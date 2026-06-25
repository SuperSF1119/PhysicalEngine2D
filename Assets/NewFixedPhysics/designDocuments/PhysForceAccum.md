# PhysForceAccum

## 开头综述

- 类型: `struct`
- 命名空间: `CustomECS.Physics`
- 说明: Body 累积力 + 力矩。ApplyForce API 写入, VelocityIntegration 消费后清零。 32B = ForceX(8B) + ForceY(8B) + Torque(8B) + Pad(8B) 原 24B + 8B 对齐填充, 保证 32B cache line 半宽对齐。 功能: 外力累积器 — ApplyForce/ApplyTorque API 写 / VelocityIntegration 读后清零 内存布局: SoA (字段连续列) — ForceX[Cap] | ForceY[Cap] | Torque[Cap] (3列, Pad 不参与 SoA), Chunk 内占 3×Cap×8B, 相比 AoS 32B 节省 25% 空间。
- 源码位置:
  - [Components/BodyComponents.cs:88](../Components/BodyComponents.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `ForceX` | long | 数据成员，供类型方法读取或更新。 |
| `ForceY` | long | 累积力 X (Q31.32 定点数) |
| `Torque` | long | 累积力 Y (Q31.32 定点数) |
| `Pad` | long | 累积力矩 (Q31.32 定点数) |

### 方法参数总览

未检测到显式方法。

### 内部引用

未检测到与其他 NewFixedPhysics 类型的直接引用。
