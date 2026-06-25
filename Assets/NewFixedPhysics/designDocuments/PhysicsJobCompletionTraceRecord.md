# PhysicsJobCompletionTraceRecord

## 开头综述

- 类型: `struct`
- 命名空间: `CustomECS.Physics`
- 说明: 值类型数据结构，通常用于 Burst/Job/ECS 热路径数据传递。
- 源码位置:
  - [Systems/PhysicsSystemGroup.cs:44](../Systems/PhysicsSystemGroup.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `Order` | int | 数据成员，供类型方法读取或更新。 |
| `ThreadIndex` | int | 数据成员，供类型方法读取或更新。 |
| `ThreadOrder` | int | 数据成员，供类型方法读取或更新。 |
| `Phase` | int | 数据成员，供类型方法读取或更新。 |
| `CellIndex` | int | 数据成员，供类型方法读取或更新。 |
| `LocalEvent0` | int | 数据成员，供类型方法读取或更新。 |
| `LocalEvent1` | int | 数据成员，供类型方法读取或更新。 |
| `LocalEvent2` | int | 数据成员，供类型方法读取或更新。 |
| `LocalEvent3` | int | 数据成员，供类型方法读取或更新。 |
| `OverflowFlag` | int | 数据成员，供类型方法读取或更新。 |
| `OverflowReasonFlags` | int | 数据成员，供类型方法读取或更新。 |
| `CompletedTicks` | long | 数据成员，供类型方法读取或更新。 |

### 方法参数总览

未检测到显式方法。

### 内部引用

未检测到与其他 NewFixedPhysics 类型的直接引用。
