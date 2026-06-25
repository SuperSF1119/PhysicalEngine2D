# SleepIslandSystem

## 开头综述

- 类型: `class`
- 命名空间: `CustomECS.Physics`
- 说明: 管线步骤 #12: 休眠判定系统调度器。调度 [SleepIslandJob](SleepIslandJob.md) (IJob) 链式消费 refitHandle。 在 BVHRefit (#11) 后执行 (body 位置已确定); 在 EventCollection (#13) 前执行 (FellAsleep 事件在 #14 BodyMove 中产生)。 IJob 单线程: AwakeIslands swap-remove 要求确定性顺序迭代, 但可链式调度避免额外 Complete。 O(awake bodies) 总计, 典型场景 &lt; 0.1ms。
- 源码位置:
  - [Systems/SleepIslandSystem.cs:46](../Systems/SleepIslandSystem.cs)

### 字段与属性概览

未检测到显式字段或属性。

### 方法参数总览

| 方法 | 参数 | 类型 | 注解 |
|---|---|---|---|
| [Schedule](#schedule) | `world` | [PhysicsWorld](PhysicsWorld.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [Schedule](#schedule) | `dependency` | JobHandle | 调用方传入的业务参数。 |

### 内部引用

[PhysicsWorld](PhysicsWorld.md), [SleepIslandJob](SleepIslandJob.md)

## Schedule

- 签名:

```csharp
public static JobHandle Schedule(ref PhysicsWorld world, JobHandle dependency)
```

- 源码位置: [Systems/SleepIslandSystem.cs:47](../Systems/SleepIslandSystem.cs)
- 返回值: `JobHandle`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `world` | ref [PhysicsWorld](PhysicsWorld.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| `dependency` | JobHandle | 调用方传入的业务参数。 |

### 伪代码

1. 如果满足 `!world.Settings.EnableSleep`，进入条件分支。
2. 更新 `var job`.
3. 更新 `IslandStorePtr`.
4. 更新 `BodyCold`.
5. 更新 `ContactStorePtr`.
6. 更新 `JointGlobalBlock`.
7. 更新 `EntityStorePtr`.
8. 更新 `ArchetypesPtr`.
9. 更新 `MotionBitIndex`.
10. 更新 `Dt`.
11. 更新 `SleepTimeThreshold`.
12. 返回 `job.Schedule(dependency)`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[ContactStore](ContactStore.md), [IslandStore](IslandStore.md), [JointStore](JointStore.md), [PhysicsWorld](PhysicsWorld.md), [SleepIslandJob](SleepIslandJob.md)
