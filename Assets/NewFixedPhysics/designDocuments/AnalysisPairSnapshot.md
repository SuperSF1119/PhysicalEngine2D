# AnalysisPairSnapshot

## 开头综述

- 类型: `struct`
- 命名空间: `CustomECS.Physics.PlayModeTests`
- 父类型: [RandomCollision1000VisualTest](RandomCollision1000VisualTest.md)
- 说明: 值类型数据结构，通常用于 Burst/Job/ECS 热路径数据传递。
- 源码位置:
  - [Tests/PlayMode/RandomCollision1000VisualTest.cs:136](../Tests/PlayMode/RandomCollision1000VisualTest.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `CellId` | int | 数据成员，供类型方法读取或更新。 |
| `PairType` | byte | 数据成员，供类型方法读取或更新。 |
| `ShapeA` | [ShapeDebugSnapshot](ShapeDebugSnapshot.md) | 数据成员，供类型方法读取或更新。 |
| `ShapeB` | [ShapeDebugSnapshot](ShapeDebugSnapshot.md) | 数据成员，供类型方法读取或更新。 |
| `AabbNarrowResult` | string | 数据成员，供类型方法读取或更新。 |
| `UnityResult` | string | 数据成员，供类型方法读取或更新。 |

### 方法参数总览

未检测到显式方法。

### 内部引用

[ShapeDebugSnapshot](ShapeDebugSnapshot.md)
