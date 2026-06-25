# JointType

## 开头综述

- 类型: `enum`
- 命名空间: `CustomECS.Physics`
- 说明: 关节类型。与 Box2D v3 b2JointType 对齐 (字母序)。 7 种关节类型各自拥有独立的 SoA Pool ([JointStore](JointStore.md) 内)。 数值用于 [JointHandle](JointHandle.md) 编码 (3 bit)、[PackedJointRef](PackedJointRef.md) 编码、Per-Type Pool 分发。
- 源码位置:
  - [Components/PhysicsEnums.cs:54](../Components/PhysicsEnums.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `Distance` | enum value | 枚举类型，用于表达固定状态或分支选项。 |
| `Motor` | enum value | 枚举类型，用于表达固定状态或分支选项。 |
| `Mouse` | enum value | 枚举类型，用于表达固定状态或分支选项。 |
| `Prismatic` | enum value | 枚举类型，用于表达固定状态或分支选项。 |
| `Revolute` | enum value | 枚举类型，用于表达固定状态或分支选项。 |
| `Weld` | enum value | 枚举类型，用于表达固定状态或分支选项。 |
| `Wheel` | enum value | 枚举类型，用于表达固定状态或分支选项。 |
| `Count` | enum value | 枚举类型，用于表达固定状态或分支选项。 |

### 方法参数总览

未检测到显式方法。

### 内部引用

[JointHandle](JointHandle.md), [JointStore](JointStore.md), [PackedJointRef](PackedJointRef.md)
