# MouseJointFields

## 开头综述

- 类型: `class`
- 命名空间: `CustomECS.Physics`
- 说明: Mouse 关节池 SoA 元数据。 计划: impl-m05 — M05。 文档: Docs/Modules/M05/JointTypes.md。 功能: 单 body 弹簧拖拽 + 角阻尼 + 力限制全列。
- 源码位置:
  - [Stores/JointStore.cs:303](../Stores/JointStore.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `FirstTypeSpecific` | int | 数据成员，供类型方法读取或更新。 |
| `FieldCount` | int | 首个类型特有列下标。 |
| `ElemSizes` | int[] | 总列数 (公共 6 + Mouse 特有 23 列 long, 列 6..28)。 |

### 方法参数总览

未检测到显式方法。

### 内部引用

未检测到与其他 NewFixedPhysics 类型的直接引用。
