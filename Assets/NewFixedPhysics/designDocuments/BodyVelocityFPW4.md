# BodyVelocityFPW4

## 开头综述

- 类型: `struct`
- 命名空间: `CustomECS.Physics`
- 说明: 4 个 body 的速度打包 (WarmStart 专用, 仅 3 字段)。 由 [ContactSolverFunc](ContactSolverFunc.md).GatherBodiesVelocityOnly_FP 从 [BodyStateSoA](BodyStateSoA.md) 读取。 对比 [BodyStateFPW4](BodyStateFPW4.md) (7 字段 × 4 lane = 224B/batch), 本结构仅 3 字段 × 4 lane = 96B/batch, 减少 57% 内存带宽。
- 源码位置:
  - [Solver/ContactConstraintTypes.cs:462](../Solver/ContactConstraintTypes.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `V` | [FVec2W4](FVec2W4.md) | 数据成员，供类型方法读取或更新。 |
| `W` | [FPW4](FPW4.md) | 4 个 body 的线速度 (X, Y)。 |

### 方法参数总览

未检测到显式方法。

### 内部引用

[BodyStateFPW4](BodyStateFPW4.md), [BodyStateSoA](BodyStateSoA.md), [ContactSolverFunc](ContactSolverFunc.md), [FPW4](FPW4.md), [FVec2W4](FVec2W4.md)
