# BodyMoveCollectionSystem

## 开头综述

- 类型: `class`
- 命名空间: `CustomECS.Physics`
- 说明: 管线步骤 #14: Body 移动事件收集。调度 [BodyMoveCollectorJob](BodyMoveCollectorJob.md) (IJobParallelFor)。 与 [EventCollectionSystem](EventCollectionSystem.md) (#13) 从同一依赖 Fork 并行, 最后 Join + Complete②。 使用 ParallelWriter + AddNoResize 并行写入 (需预分配容量 = awakeBodyCount)。 用户通过 [PhysicsWorld](PhysicsWorld.md).GetBodyEvents() 获取只读视图消费。
- 源码位置:
  - [Systems/BodyMoveCollectionSystem.cs:38](../Systems/BodyMoveCollectionSystem.cs)

### 字段与属性概览

未检测到显式字段或属性。

### 方法参数总览

| 方法 | 参数 | 类型 | 注解 |
|---|---|---|---|
| [Schedule](#schedule) | `world` | [PhysicsWorld](PhysicsWorld.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [Schedule](#schedule) | `dependency` | JobHandle | 调用方传入的业务参数。 |

### 内部引用

[BodyMoveCollectorJob](BodyMoveCollectorJob.md), [EventCollectionSystem](EventCollectionSystem.md), [PhysicsWorld](PhysicsWorld.md)

## Schedule

- 签名:

```csharp
public static JobHandle Schedule(ref PhysicsWorld world, JobHandle dependency)
```

- 源码位置: [Systems/BodyMoveCollectionSystem.cs:39](../Systems/BodyMoveCollectionSystem.cs)
- 返回值: `JobHandle`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `world` | ref [PhysicsWorld](PhysicsWorld.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| `dependency` | JobHandle | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `var bodySimSoA`.
2. 更新 `int awakeBodyCount`.
3. 如果满足 `awakeBodyCount <= 0`，进入条件分支。
4. 返回 `dependency`.
5. 调用 `world.Events.EnsureBodyMoveCapacity(...)`.
6. 更新 `var job`.
7. 更新 `SimToEntity`.
8. 更新 `EntityStore`.
9. 更新 `Archetypes`.
10. 更新 `TransformBitIndex`.
11. 更新 `WorldIndex`.
12. 更新 `Writer`.
13. 返回 `job.Schedule(awakeBodyCount, 64, dependency)`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[BodyMoveCollectorJob](BodyMoveCollectorJob.md), [BodySimSoA](BodySimSoA.md), [PhysicsWorld](PhysicsWorld.md)
