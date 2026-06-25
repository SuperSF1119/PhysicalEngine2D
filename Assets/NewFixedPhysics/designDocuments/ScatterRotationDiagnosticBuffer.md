# ScatterRotationDiagnosticBuffer

## 开头综述

- 类型: `struct`
- 命名空间: `CustomECS.Physics`
- 说明: 值类型数据结构，通常用于 Burst/Job/ECS 热路径数据传递。
- 源码位置:
  - [Systems/PhysicsSystemGroup.cs:262](../Systems/PhysicsSystemGroup.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `Count` | int | 数据成员，供类型方法读取或更新。 |
| `Dropped` | int | 数据成员，供类型方法读取或更新。 |
| `Capacity` | int | 数据成员，供类型方法读取或更新。 |
| `Records` | [ScatterRotationDiagnosticRecord](ScatterRotationDiagnosticRecord.md)* | 非托管指针字段，需由创建和释放逻辑维护生命周期。 |

### 方法参数总览

未检测到显式方法。

### 内部引用

[ScatterRotationDiagnosticRecord](ScatterRotationDiagnosticRecord.md)
