# IslandSolveData

## 开头综述

- 类型: `struct`
- 命名空间: `CustomECS.Physics`
- 说明: Per-[Island](Island.md) 求解数据。每帧 Gather 后填充, TGS Solve 期间只读。 存储在 [IslandStore](IslandStore.md).SolveDataArray 中, 与 AwakeIslands 索引对齐。 M03A 提供基础范围承载 (SimStartIndex/SimBodyCount), M03B 扩展 Graph/约束数据。
- 源码位置:
  - [Stores/IslandStore.cs:200](../Stores/IslandStore.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `SimStartIndex` | int | 数据成员，供类型方法读取或更新。 |
| `SimBodyCount` | int | 该 island 在全局 [BodySimSoA](BodySimSoA.md)/[BodyStateSoA](BodyStateSoA.md) 中的起始 SimIndex。 功能: M03B Gather — 连续排列各 island 的 body 数据, 零碎散读转线性。 |
| `ContactCount` | int | 该 island 中参与求解的 body 数 (awake dynamic + kinematic)。 功能: M03B Solver — 确定每个 island 的 body range。 |
| `JointCount` | int | 该 island 的 contact 数。 功能: M03B ConstraintPrepare — 分配约束内存。 |
| `GraphPtr` | long | 该 island 的 joint 数 (所有类型合计)。 功能: M03B ConstraintPrepare — 分配约束内存。 |

### 方法参数总览

未检测到显式方法。

### 内部引用

[BodySimSoA](BodySimSoA.md), [BodyStateSoA](BodyStateSoA.md), [Island](Island.md), [IslandStore](IslandStore.md)
