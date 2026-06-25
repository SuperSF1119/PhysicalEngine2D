# BVHEnlargeJob

## 开头综述

- 类型: `struct`
- 命名空间: `CustomECS.Physics`
- 说明: Phase R2: per-Cell BVH proxy 膨胀。IJobParallelFor 范围 [0, CellCount)。 全 Cell 调度 + early-exit: 使用 cellCount 范围调度 (帧开始已知), 无请求的 Cell 通过 list.Count == 0 跳过 (~1ns/cell), 消除 BuildEnlargeDirtyCellListJob 及其关联的 Complete() 同步点, 实现 R1 → R2 纯 JobHandle 链式。 对每个有 enlarge 请求的 Cell, 线性消费 [CellEnlargeList](CellEnlargeList.md), 调用 DynamicTree.MoveProxy 更新叶节点 FatAABB。 MoveProxy 内部自动执行 bottom-up refit (祖先 [AABB](AABB.md) 扩展)。 不同 Cell 的 BVH 完全独立, 无数据竞争。 [CellTrackerStore](CellTrackerStore.md): 不写 (ProxyKey 不变, MoveProxy 不改变 ProxyKey)。 对应文档: Docs/Modules/M02/[BVHRefitSystem](BVHRefitSystem.md).md §5.3 BVHEnlargeJob
- 源码位置:
  - [BroadPhase/BVHRefitJobs.cs:564](../BroadPhase/BVHRefitJobs.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `DynamicTrees` | [CellBVHTree](CellBVHTree.md)* | 非托管指针字段，需由创建和释放逻辑维护生命周期。 |
| `EnlargeBuffer` | [EnlargeRequestBuffer](EnlargeRequestBuffer.md)* | per-Cell DynamicTree 数组 (StaticTree 不受 Solver 影响, 不更新) |

### 方法参数总览

| 方法 | 参数 | 类型 | 注解 |
|---|---|---|---|
| [Execute](#execute) | `cellIndex` | int | 句柄或标识，用于定位存储记录。 |

### 内部引用

[AABB](AABB.md), [BVHRefitSystem](BVHRefitSystem.md), [CellBVHTree](CellBVHTree.md), [CellEnlargeList](CellEnlargeList.md), [CellTrackerStore](CellTrackerStore.md), [EnlargeRequestBuffer](EnlargeRequestBuffer.md)

## Execute

per-Cell enlarge 请求 (Phase R1 输出)

- 签名:

```csharp
public void Execute(int cellIndex)
```

- 源码位置: [BroadPhase/BVHRefitJobs.cs:571](../BroadPhase/BVHRefitJobs.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `cellIndex` | int | 句柄或标识，用于定位存储记录。 |

### 伪代码

1. 更新 `ref var list`.
2. 更新 `int safeCount`.
3. 如果满足 `safeCount == 0`，进入条件分支。
4. 更新 `ref var tree`.
5. 更新 `int* pkeys`.
6. 更新 `int* fMinX`.
7. 更新 `int* fMinY`.
8. 更新 `int* fMaxX`.
9. 更新 `int* fMaxY`.
10. 更新 `int count`.
11. 循环处理 `for (int i = 0; i < count; i++)`.
12. 更新 `int proxyKey`.
13. 如果满足 `proxyKey < 0`，进入条件分支。
14. 调用 `tree.MoveProxy(...)`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。
