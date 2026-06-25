# DistanceProxy

## 开头综述

- 类型: `struct`
- 命名空间: `CustomECS.Physics`
- 说明: GJK 支撑函数封装。将任意碰撞形状统一为 "顶点集 + 半径"。 ~140B = Points(128B) + Count(4B) + Radius(8B) 功能: GJK 算法通过 Proxy 获取形状的支撑点 (最远方向投影), 不依赖具体形状类型, 实现通用距离/投射计算。
- 源码位置:
  - [Collision/ManifoldTypes.cs:160](../Collision/ManifoldTypes.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `Points` | [FixedArray8](FixedArray8.md)<[FVector2](FVector2.md)> | 数据成员，供类型方法读取或更新。 |
| `Count` | int | 顶点集 (最多 8 个, 形状的原始顶点) |
| `Radius` | [FP](FP.md) | 实际顶点数 |

### 方法参数总览

未检测到显式方法。

### 内部引用

[FP](FP.md), [FVector2](FVector2.md), [FixedArray8](FixedArray8.md)
