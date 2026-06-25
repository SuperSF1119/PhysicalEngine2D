# PhysBodyState

## 开头综述

- 类型: `struct`
- 命名空间: `CustomECS.Physics`
- 说明: Body [AABB](AABB.md) 半范围 + 配置信息。低频读, 合并减少 SoA 列数。 32B = HalfW(8B) + HalfH(8B) + [BodyType](BodyType.md)(1B) + Flags(1B) + MotionLocks(1B) + Pad(13B) 合并自旧 PhysExtent + PhysBodyConfig。 SleepTimer 已移至 BodyColdData.SleepTime (M06, island 链表随机遍历更友好)。 IsSleeping 已改为 Payload 区 SleepMask (紧跟 AliveMask, word 索引) 单一来源。 功能: Body 类型/标志/范围 — BroadPhase / Gather / BVHRefit 读取
- 源码位置:
  - [Components/BodyComponents.cs:109](../Components/BodyComponents.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `HalfW` | long | 数据成员，供类型方法读取或更新。 |
| `HalfH` | long | [AABB](AABB.md) 半宽 (Q31.32, 所有 Shape 合并后的包络半范围) |
| `BodyType` | byte | [AABB](AABB.md) 半高 (Q31.32) |
| `Flags` | byte | Body 类型: Dynamic(0) / Kinematic(1) / Static(2) |
| `MotionLocks` | byte | Body 标志位 ([PhysBodyFlags](PhysBodyFlags.md): IsBullet / AllowFastRotation / IsDisabled) |
| `Pad0` | byte | 运动锁定标志 ([MotionLockFlags](MotionLockFlags.md): LockLinearX/Y / LockAngularZ) |
| `Pad1` | int | 对齐填充 |
| `Pad2` | long | 对齐填充 (4B) |

### 方法参数总览

未检测到显式方法。

### 内部引用

[AABB](AABB.md), [BodyType](BodyType.md), [MotionLockFlags](MotionLockFlags.md), [PhysBodyFlags](PhysBodyFlags.md)
