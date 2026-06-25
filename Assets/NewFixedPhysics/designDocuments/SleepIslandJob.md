# SleepIslandJob

## 开头综述

- 类型: `struct`
- 命名空间: `CustomECS.Physics`
- 说明: 管线步骤 #12 休眠判定 IJob。链式消费 refitHandle, 避免额外 Complete 同步点。 逆序遍历 AwakeIslands (swap-remove 安全), 对每个 island 判定并执行休眠。 单线程 IJob: AwakeIslands swap-remove + SleepMask/SetIndex 修改需要确定性顺序。
- 源码位置:
  - [Systems/SleepIslandSystem.cs:97](../Systems/SleepIslandSystem.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `IslandStorePtr` | [IslandStore](IslandStore.md)* | 非托管指针字段，需由创建和释放逻辑维护生命周期。 |
| `BodyCold` | SideStoreBlock* | [IslandStore](IslandStore.md) 指针 (遍历 AwakeIslands + GetIslandRef + RemoveFromAwakeList) |
| `ContactStorePtr` | [ContactStore](ContactStore.md)* | BodyColdData SideStoreBlock 指针 (读取 SleepTime/Threshold/Flags/[BodyType](BodyType.md)/IslandNext) |
| `JointGlobalBlock` | SideStoreBlock* | [ContactStore](ContactStore.md) 指针 (修改 contact SetIndex) |
| `EntityStorePtr` | EntityStore* | [JointStore](JointStore.md) 全局块指针 (修改 joint SetIndex) |
| `ArchetypesPtr` | Archetype* | EntityStore 指针 (解析 EntityIndex → Chunk+Row, 读取速度) |
| `MotionBitIndex` | int | Archetype 数组指针 (获取 SoA 列偏移) |
| `Dt` | long | Archetype 数组指针 (获取 SoA 列偏移) |
| `SleepTimeThreshold` | long | 帧时间步长 (累加到 SleepTime), Q31.32 raw |

### 方法参数总览

| 方法 | 参数 | 类型 | 注解 |
|---|---|---|---|
| [Execute](#execute) | 无 | 无 | 无 |

### 内部引用

[BodyType](BodyType.md), [ContactStore](ContactStore.md), [IslandStore](IslandStore.md), [JointStore](JointStore.md)

## Execute

休眠时间阈值 (SleepTime >= 此值才休眠), Q31.32 raw

- 签名:

```csharp
public void Execute()
```

- 源码位置: [Systems/SleepIslandSystem.cs:124](../Systems/SleepIslandSystem.cs)
- 返回值: 无返回值

### 入参

无

### 伪代码

1. 更新 `ref IslandStore islandStore`.
2. 循环处理 `for (int i = islandStore.AwakeIslands.Length - 1; i >= 0; i--)`.
3. 更新 `int islandId`.
4. 更新 `ref Island island`.
5. 如果满足 `island.BodyCount == 0`，进入条件分支。
6. 更新 `bool shouldSleep`.
7. 执行 `ref islandStore,`.
8. 执行 `islandId,`.
9. 执行 `BodyCold,`.
10. 执行 `EntityStorePtr,`.
11. 执行 `ArchetypesPtr,`.
12. 执行 `MotionBitIndex,`.
13. 执行 `Dt,`.
14. 执行 `SleepTimeThreshold);`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[Island](Island.md), [IslandStore](IslandStore.md), [SleepWake](SleepWake.md)
