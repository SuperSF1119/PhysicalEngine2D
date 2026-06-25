# BodyEvents

## 开头综述

- 类型: `struct`
- 命名空间: `CustomECS.Physics`
- 说明: 当前帧所有 awake body 的 transform 更新。只读视图。 通过 [PhysicsWorld](PhysicsWorld.md).GetBodyEvents() 获取。
- 源码位置:
  - [Events/EventTypes.cs:279](../Events/EventTypes.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `MoveEvents` | NativeArray<[BodyMoveEvent](BodyMoveEvent.md)>.ReadOnly | 集合或缓冲容器，用于保存运行期数据。 |
| `MoveCount` | int | 所有 awake body 的最终 transform |

### 方法参数总览

未检测到显式方法。

### 内部引用

[BodyMoveEvent](BodyMoveEvent.md), [PhysicsWorld](PhysicsWorld.md)
