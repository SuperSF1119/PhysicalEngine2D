# IslandSortJob

## 开头综述

- 类型: `struct`
- 命名空间: `CustomECS.Physics`
- 说明: [BurstCompile] IJob — 按 island 分组计算 SoA 分段偏移。 按 AwakeIslands 顺序累积偏移 (prefix sum by island): SimStartIndex[0] = 1 (跳过哨兵); SimStartIndex[i] = SimStartIndex[i-1] + island_{i-1}.BodyCount。 输出: [IslandSolveData](IslandSolveData.md)[i].SimStartIndex / SimBodyCount; IslandToSimStart 查表。
- 源码位置:
  - [Systems/GatherScatterJobs.cs:125](../Systems/GatherScatterJobs.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `AwakeIslandIds` | int* | 非托管指针字段，需由创建和释放逻辑维护生命周期。 |
| `AwakeIslandCount` | int | Awake island ID 列表 [AwakeIslandCount]。 功能: 确定 island 在 SoA 中的排列顺序。 |
| `Islands` | [Island](Island.md)* | Awake island 数量。 |
| `SolveData` | [IslandSolveData](IslandSolveData.md)* | [Island](Island.md) 元数据 (读 BodyCount) [MaxIslandCapacity]。 功能: 从 [IslandStore](IslandStore.md) 获取每个 island 的 body 数。 |
| `IslandToSimStart` | int* | 输出: per-island 求解数据 [AwakeIslandCount]。 功能: SimStartIndex + SimBodyCount, 传递给 TGS 循环。 |

### 方法参数总览

| 方法 | 参数 | 类型 | 注解 |
|---|---|---|---|
| [Execute](#execute) | 无 | 无 | 无 |

### 内部引用

[Island](Island.md), [IslandSolveData](IslandSolveData.md), [IslandStore](IslandStore.md)

## Execute

输出: IslandId → SimStartIndex 映射 [MaxIslandCapacity]。 功能: CopyJob 使用 — body.IslandId → SoA 段起始。

- 签名:

```csharp
public void Execute()
```

- 源码位置: [Systems/GatherScatterJobs.cs:145](../Systems/GatherScatterJobs.cs)
- 返回值: 无返回值

### 入参

无

### 伪代码

1. 更新 `int offset`.
2. 循环处理 `for (int i = 0; i < AwakeIslandCount; i++)`.
3. 更新 `int islandId`.
4. 更新 `int bodyCount`.
5. 更新 `SolveData[i].SimStartIndex`.
6. 更新 `SolveData[i].SimBodyCount`.
7. 更新 `IslandToSimStart[islandId]`.
8. 更新 `offset +`.

### 代码注解

- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
