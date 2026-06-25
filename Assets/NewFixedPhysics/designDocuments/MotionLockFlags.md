# MotionLockFlags

## 开头综述

- 类型: `enum`
- 命名空间: `CustomECS.Physics`
- 说明: 运动锁定标志, 存储在 .MotionLocks。 替代旧 FixedRotation 单标志, 支持更精细的运动轴锁定。 锁定后对应速度分量在 Setter 和 Solver (IntegrateVelocities) 中均被归零。 对标 Box2D v3 b2MotionLocks。
- 源码位置:
  - [Components/PhysicsEnums.cs:106](../Components/PhysicsEnums.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `None` | enum value | 枚举类型，用于表达固定状态或分支选项。 |
| `LockLinearX` | enum value | 枚举类型，用于表达固定状态或分支选项。 |

### 方法参数总览

未检测到显式方法。

### 内部引用

未检测到与其他 NewFixedPhysics 类型的直接引用。
