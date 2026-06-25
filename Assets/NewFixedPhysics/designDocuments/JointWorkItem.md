# JointWorkItem

## 开头综述

- 类型: `struct`
- 命名空间: `CustomECS.Physics`
- 说明: 单条关节求解工作项。与  中 Compact 后的 ([JointType](JointType.md), PoolLocalIndex) 一一对应, 并缓存本帧 Gather 后的 SimIndex。 功能: 并行求解器按索引分发到  具体类型分支。
- 源码位置:
  - [Solver/JointWorkItem.cs:17](../Solver/JointWorkItem.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `Type` | [JointType](JointType.md) | 数据成员，供类型方法读取或更新。 |
| `PoolLocalIndex` | int | 关节类型 (决定访问哪个 Per-Type Pool)。 |
| `SimA` | int | Per-Type Pool 内 SoA 行下标。 |
| `SimB` | int | Body A 的全局 SimIndex (0 = 哨兵/静态)。 |

### 方法参数总览

未检测到显式方法。

### 内部引用

[JointType](JointType.md)
