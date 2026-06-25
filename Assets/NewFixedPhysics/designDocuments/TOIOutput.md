# TOIOutput

## 开头综述

- 类型: `struct`
- 命名空间: `CustomECS.Physics`
- 说明: TOI (Time of Impact) 输出。 功能: 返回 TOI 状态和首次碰撞时刻 T。
- 源码位置:
  - [Collision/ManifoldTypes.cs:402](../Collision/ManifoldTypes.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `State` | [TOIState](TOIState.md) | 数据成员，供类型方法读取或更新。 |
| `T` | [FP](FP.md) | TOI 计算终止状态 |

### 方法参数总览

未检测到显式方法。

### 内部引用

[FP](FP.md), [TOIState](TOIState.md)
