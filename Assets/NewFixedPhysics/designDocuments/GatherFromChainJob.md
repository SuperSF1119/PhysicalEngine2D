# GatherFromChainJob

## 开头综述

- 类型: `struct`
- 命名空间: `CustomECS.Physics`
- 说明: [BurstCompile] IJob — 遍历 awake island body 链表, 将 ECS 数据拷贝到 island-segmented SoA。 替代主线程 GatherFromIslandBodyLists, 链式调度于 [IslandSortJob](IslandSortJob.md) 之后: sortHandle → gatherHandle, 无需中间 Complete。 链表遍历天然单线程, 但在 worker 线程执行, 释放主线程。
- 源码位置:
  - [Systems/GatherScatterJobs.cs:314](../Systems/GatherScatterJobs.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `AwakeIslandIds` | int* | 非托管指针字段，需由创建和释放逻辑维护生命周期。 |
| `AwakeIslandCount` | int | Awake island ID 列表 [AwakeIslandCount]。 |
| `Islands` | [Island](Island.md)* | Awake island 数量。 |
| `IslandToSimStart` | int* | [Island](Island.md) 元数据 (读 HeadBody) [MaxIslandCapacity]。 |
| `IslandNexts` | int* | IslandId → SimStartIndex 映射 ([IslandSortJob](IslandSortJob.md) 输出)。 |
| `EntityStore` | EntityStore* | BodyCold 中的 IslandNext 链表 [MaxEntityCount]。 |
| `Archetypes` | Archetype* | EntityStore 指针 (定位 ECS 数据)。 |
| `Lookup` | [GatherLookup](GatherLookup.md)* | Archetype 数组指针。 |
| `DstSim` | [BodySimSoA](BodySimSoA.md) | Archetype 数组指针。 |
| `DstState` | [BodyStateSoA](BodyStateSoA.md) | 目标 [BodySimSoA](BodySimSoA.md) (island-segmented 写入)。 |
| `EntityToSim` | int* | 目标 [BodyStateSoA](BodyStateSoA.md) (速度初始化 + delta 清零)。 |

### 方法参数总览

| 方法 | 参数 | 类型 | 注解 |
|---|---|---|---|
| [Execute](#execute) | 无 | 无 | 无 |

### 内部引用

[BodySimSoA](BodySimSoA.md), [BodyStateSoA](BodyStateSoA.md), [GatherLookup](GatherLookup.md), [Island](Island.md), [IslandSortJob](IslandSortJob.md)

## Execute

EntityIndex → SimIndex 映射表 [MaxEntityCount]。

- 签名:

```csharp
public void Execute()
```

- 源码位置: [Systems/GatherScatterJobs.cs:347](../Systems/GatherScatterJobs.cs)
- 返回值: 无返回值

### 入参

无

### 伪代码

1. 更新 `int xfBit`.
2. 更新 `int motBit`.
3. 更新 `int mpBit`.
4. 更新 `int faBit`.
5. 更新 `int bsBit`.
6. 循环处理 `for (int i = 0; i < AwakeIslandCount; i++)`.
7. 更新 `int islandId`.
8. 更新 `int simStart`.
9. 更新 `int localOffset`.
10. 更新 `int bodyEntityId`.
11. 循环处理 `while (bodyEntityId != -1)`.
12. 更新 `int simIndex`.
13. 更新 `EntityInfo* info`.
14. 更新 `Archetype* arch`.

### 代码注解

- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[FP](FP.md), [PhysBodyState](PhysBodyState.md)
