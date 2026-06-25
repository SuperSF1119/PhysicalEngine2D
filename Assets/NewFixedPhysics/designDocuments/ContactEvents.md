# ContactEvents

## 开头综述

- 类型: `struct`
- 命名空间: `CustomECS.Physics`
- 说明: 当前帧的接触事件集合。只读视图, 下次 Step 后失效。 通过 [PhysicsWorld](PhysicsWorld.md).GetContactEvents() 获取。 零分配: 内部为 NativeArray 子切片, 无复制。
- 源码位置:
  - [Events/EventTypes.cs:221](../Events/EventTypes.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `BeginEvents` | NativeArray<[ContactBeginTouchEvent](ContactBeginTouchEvent.md)>.ReadOnly | 集合或缓冲容器，用于保存运行期数据。 |
| `BeginCount` | int | 本帧新开始的接触 (非 Sensor) |
| `EndEvents` | NativeArray<[ContactEndTouchEvent](ContactEndTouchEvent.md)>.ReadOnly | 接触开始事件数量 |
| `EndCount` | int | 本帧结束的接触 (非 Sensor) |
| `HitEvents` | NativeArray<[ContactHitEvent](ContactHitEvent.md)>.ReadOnly | 接触结束事件数量 |
| `HitCount` | int | 本帧碰撞冲击事件 (冲量 > HitEventThreshold) |

### 方法参数总览

未检测到显式方法。

### 内部引用

[ContactBeginTouchEvent](ContactBeginTouchEvent.md), [ContactEndTouchEvent](ContactEndTouchEvent.md), [ContactHitEvent](ContactHitEvent.md), [PhysicsWorld](PhysicsWorld.md)
