# MouseJointCreateDesc

## 开头综述

- 类型: `struct`
- 命名空间: `CustomECS.Physics`
- 说明: 鼠标关节: 将 BodyB 上局部锚点拉向世界目标; 单 body 关节, 无 BodyA。 功能: `CreateMouseJoint`。 设计: Mouse 为单 body 关节, A 端为 world/sentinel, 不参与 island 合并和 NoCollide。
- 源码位置:
  - [Joints/JointLifecycle.cs:218](../Joints/JointLifecycle.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `BodyB` | [BodyHandle](BodyHandle.md) | 数据成员，供类型方法读取或更新。 |
| `LocalAnchorBx` | [FP](FP.md) | 被拖拽的刚体 (唯一参与体)。 |
| `LocalAnchorBy` | [FP](FP.md) | BodyB 局部锚点 X。 |
| `TargetWorld` | [FVector2](FVector2.md) | BodyB 局部锚点 Y。 |
| `Hertz` | [FP](FP.md) | 世界空间拖拽目标点。 |
| `DampingRatio` | [FP](FP.md) | 弹簧频率 (Hz, 推荐 5~30)。 |
| `MaxForce` | [FP](FP.md) | 弹簧阻尼比 (推荐 0.7~1.0)。 |

### 方法参数总览

未检测到显式方法。

### 内部引用

[BodyHandle](BodyHandle.md), [FP](FP.md), [FVector2](FVector2.md)
