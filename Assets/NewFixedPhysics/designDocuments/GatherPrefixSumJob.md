# GatherPrefixSumJob

## 开头综述

- 类型: `struct`
- 命名空间: `CustomECS.Physics`
- 说明: [BurstCompile] IJob — 对 ChunkBodyCounts 执行前缀和, 计算每个 Chunk 在 SoA 中的起始偏移。 输入: ChunkBodyCounts[chunkCount] (Phase 1 输出)。 输出: ChunkOffsets[chunkCount] (从 1 开始, index 0 保留给哨兵); TotalBodyCount (有效 body 总数, 不含哨兵)。 复杂度: O(ChunkCount), 典型 ~172 chunks for 10K bodies, 极低开销。
- 源码位置:
  - [Systems/GatherScatterJobs.cs:76](../Systems/GatherScatterJobs.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `ChunkBodyCounts` | int* | 非托管指针字段，需由创建和释放逻辑维护生命周期。 |
| `ChunkOffsets` | int* | 输入: 每个 Chunk 的有效 body 数 [ChunkCount]。 功能: Phase 1 (CountJob) 统计的 per-Chunk body 计数。 |
| `TotalBodyCount` | int* | 输出: 每个 Chunk 在 SoA 中的起始偏移 [ChunkCount]。 功能: CopyJob 使用此偏移确定每个 Chunk 的 body 写入起始 simIndex。 |
| `ChunkCount` | int | 输出: 有效 body 总数 (设置 [BodySimSoA](BodySimSoA.md).Count 和 [BodyStateSoA](BodyStateSoA.md).Count)。 功能: 供 SolverSystem 确定循环范围; 检查是否需要 SideStoreBlock 扩容。 |

### 方法参数总览

| 方法 | 参数 | 类型 | 注解 |
|---|---|---|---|
| [Execute](#execute) | 无 | 无 | 无 |

### 内部引用

[BodySimSoA](BodySimSoA.md), [BodyStateSoA](BodyStateSoA.md)

## Execute

Chunk 总数。

- 签名:

```csharp
public void Execute()
```

- 源码位置: [Systems/GatherScatterJobs.cs:92](../Systems/GatherScatterJobs.cs)
- 返回值: 无返回值

### 入参

无

### 伪代码

1. 更新 `int offset`.
2. 循环处理 `for (int c = 0; c < ChunkCount; c++)`.
3. 更新 `ChunkOffsets[c]`.
4. 更新 `offset +`.
5. 更新 `*TotalBodyCount`.

### 代码注解

- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
