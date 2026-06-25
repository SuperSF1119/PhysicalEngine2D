# ChainSegmentParams

## 开头综述

- 类型: `struct`
- 命名空间: `CustomECS.Physics`
- 父类型: [ManifoldFunc](ManifoldFunc.md)
- 说明: 链段平滑参数: 邻接边方向、法线与端点凸性标志。
- 源码位置:
  - [Collision/ManifoldFunc.cs:885](../Collision/ManifoldFunc.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `Edge1` | [FVector2](FVector2.md) | 数据成员，供类型方法读取或更新。 |
| `Normal0` | [FVector2](FVector2.md) | 主边单位方向 (p1→p2) |
| `Normal2` | [FVector2](FVector2.md) | 前驱边外侧法线 |
| `Convex1` | bool | 后继边外侧法线 |
| `Convex2` | bool | p1 处是否为凸铰链 |

### 方法参数总览

未检测到显式方法。

### 内部引用

[FVector2](FVector2.md)
