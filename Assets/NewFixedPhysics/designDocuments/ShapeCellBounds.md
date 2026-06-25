# ShapeCellBounds

## 开头综述

- 类型: `struct`
- 命名空间: `CustomECS.Physics`
- 父类型: [PairFindingJob](PairFindingJob.md)
- 说明: 值类型数据结构，通常用于 Burst/Job/ECS 热路径数据传递。
- 源码位置:
  - [BroadPhase/PairFindingJob.cs:99](../BroadPhase/PairFindingJob.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `Cold` | [ShapeCold](ShapeCold.md) | 数据成员，供类型方法读取或更新。 |
| `WorldMinX` | int | 数据成员，供类型方法读取或更新。 |
| `WorldMinY` | int | 数据成员，供类型方法读取或更新。 |
| `WorldMaxX` | int | 数据成员，供类型方法读取或更新。 |
| `WorldMaxY` | int | 数据成员，供类型方法读取或更新。 |

### 方法参数总览

未检测到显式方法。

### 内部引用

[ShapeCold](ShapeCold.md)
