# SensorEvents

## 开头综述

- 类型: `struct`
- 命名空间: `CustomECS.Physics`
- 说明: 当前帧的 Sensor 事件集合。只读视图。 通过 [PhysicsWorld](PhysicsWorld.md).GetSensorEvents() 获取。
- 源码位置:
  - [Events/EventTypes.cs:253](../Events/EventTypes.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `BeginEvents` | NativeArray<[SensorBeginTouchEvent](SensorBeginTouchEvent.md)>.ReadOnly | 集合或缓冲容器，用于保存运行期数据。 |
| `BeginCount` | int | Sensor 与 Visitor 开始重叠 |
| `EndEvents` | NativeArray<[SensorEndTouchEvent](SensorEndTouchEvent.md)>.ReadOnly | 开始重叠事件数量 |
| `EndCount` | int | Sensor 与 Visitor 结束重叠 |

### 方法参数总览

未检测到显式方法。

### 内部引用

[PhysicsWorld](PhysicsWorld.md), [SensorBeginTouchEvent](SensorBeginTouchEvent.md), [SensorEndTouchEvent](SensorEndTouchEvent.md)
