# BodyStateFPW4

## 开头综述

- 类型: `struct`
- 命名空间: `CustomECS.Physics`
- 说明: 4 个 body 的状态打包为 SIMD 宽体。 由 [ContactSolverFunc](ContactSolverFunc.md).GatherBodies_FP 从 [BodyStateSoA](BodyStateSoA.md) 中按 IndexA/B 索引读取。 Solve 热循环内使用: R/W 速度, R delta (计算分离 s)。
- 源码位置:
  - [Solver/ContactConstraintTypes.cs:434](../Solver/ContactConstraintTypes.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `V` | [FVec2W4](FVec2W4.md) | 数据成员，供类型方法读取或更新。 |
| `W` | [FPW4](FPW4.md) | 4 个 body 的线速度 (X, Y)。 |
| `Dp` | [FVec2W4](FVec2W4.md) | 4 个 body 的角速度。 |
| `Dq` | [FRotW4](FRotW4.md) | 4 个 body 的增量位移 (X, Y)。 |

### 方法参数总览

未检测到显式方法。

### 内部引用

[BodyStateSoA](BodyStateSoA.md), [ContactSolverFunc](ContactSolverFunc.md), [FPW4](FPW4.md), [FRotW4](FRotW4.md), [FVec2W4](FVec2W4.md)
