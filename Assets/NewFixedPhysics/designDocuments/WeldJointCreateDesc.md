# WeldJointCreateDesc

## 开头综述

- 类型: `struct`
- 命名空间: `CustomECS.Physics`
- 说明: 焊接关节: 创建时抓取当前相对位姿为参考 (锚点 + 质心修正后世界点)。 功能: `CreateWeldJoint`。
- 源码位置:
  - [Joints/JointLifecycle.cs:134](../Joints/JointLifecycle.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `BodyA` | [BodyHandle](BodyHandle.md) | 数据成员，供类型方法读取或更新。 |
| `BodyB` | [BodyHandle](BodyHandle.md) | 数据成员，供类型方法读取或更新。 |
| `LocalAnchorAx` | [FP](FP.md) | 数据成员，供类型方法读取或更新。 |
| `LocalAnchorAy` | [FP](FP.md) | 数据成员，供类型方法读取或更新。 |
| `LocalAnchorBx` | [FP](FP.md) | 数据成员，供类型方法读取或更新。 |
| `LocalAnchorBy` | [FP](FP.md) | 数据成员，供类型方法读取或更新。 |
| `LinearHertz` | [FP](FP.md) | 数据成员，供类型方法读取或更新。 |
| `LinearDampingRatio` | [FP](FP.md) | 线性柔性频率 (Hz, 0 表示刚性焊接)。 |
| `AngularHertz` | [FP](FP.md) | 线性柔性阻尼比。 |
| `AngularDampingRatio` | [FP](FP.md) | 角度柔性频率 (Hz, 0 表示刚性角锁)。 |
| `CollideConnected` | bool | 角度柔性阻尼比。 |

### 方法参数总览

未检测到显式方法。

### 内部引用

[BodyHandle](BodyHandle.md), [FP](FP.md)
