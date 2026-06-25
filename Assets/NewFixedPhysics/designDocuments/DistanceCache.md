# DistanceCache

## 开头综述

- 类型: `struct`
- 命名空间: `CustomECS.Physics`
- 说明: GJK 单纯形缓存。存储在 [ContactStore](ContactStore.md) 中每个 Contact 旁。 跨帧保持, 实现 warm start, 大幅减少 GJK 迭代次数。 功能: [DistanceFunc](DistanceFunc.md).ShapeDistance / CollideChainSegmentAndXxx 的 warm start 数据。
- 源码位置:
  - [Collision/ManifoldTypes.cs:134](../Collision/ManifoldTypes.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `Count` | ushort | 数据成员，供类型方法读取或更新。 |
| `IndexA` | [FixedArray3](FixedArray3.md)<byte> | 上次单纯形的顶点数 [0, 3] |
| `IndexB` | [FixedArray3](FixedArray3.md)<byte> | Shape A 上的支撑点索引 (3 个, 对应 simplex 的 3 个顶点) |

### 方法参数总览

未检测到显式方法。

### 内部引用

[ContactStore](ContactStore.md), [DistanceFunc](DistanceFunc.md), [FixedArray3](FixedArray3.md)
