# Simplex

## 开头综述

- 类型: `struct`
- 命名空间: `CustomECS.Physics`
- 说明: GJK 单纯形。最多 3 个顶点, 用于 GJK 距离算法迭代。
- 源码位置:
  - [Collision/DistanceFunc.cs:50](../Collision/DistanceFunc.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `Vertices` | [FixedArray3](FixedArray3.md)<[SimplexVertex](SimplexVertex.md)> | 数据成员，供类型方法读取或更新。 |
| `Count` | int | 单纯形顶点集 (最多 3 个) |
| `V1` | [SimplexVertex](SimplexVertex.md) | 当前顶点数 [0, 3] |
| `V2` | [SimplexVertex](SimplexVertex.md) | 数据成员，供类型方法读取或更新。 |
| `V3` | [SimplexVertex](SimplexVertex.md) | 数据成员，供类型方法读取或更新。 |

### 方法参数总览

未检测到显式方法。

### 内部引用

[FixedArray3](FixedArray3.md), [SimplexVertex](SimplexVertex.md)
