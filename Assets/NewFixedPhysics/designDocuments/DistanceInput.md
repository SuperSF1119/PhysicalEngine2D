# DistanceInput

## 开头综述

- 类型: `struct`
- 命名空间: `CustomECS.Physics`
- 说明: GJK 距离查询输入。 功能: 定义两个形状的 Proxy + 世界变换, 供 [DistanceFunc](DistanceFunc.md).ShapeDistance 使用。
- 源码位置:
  - [Collision/ManifoldTypes.cs:184](../Collision/ManifoldTypes.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `ProxyA` | [DistanceProxy](DistanceProxy.md) | 数据成员，供类型方法读取或更新。 |
| `ProxyB` | [DistanceProxy](DistanceProxy.md) | Shape A 的 GJK Proxy |
| `TransformA` | [Transform](Transform.md) | Shape B 的 GJK Proxy |
| `TransformB` | [Transform](Transform.md) | Shape A 的世界变换 |
| `UseRadii` | bool | Shape B 的世界变换 |

### 方法参数总览

未检测到显式方法。

### 内部引用

[DistanceFunc](DistanceFunc.md), [DistanceProxy](DistanceProxy.md), [Transform](Transform.md)
