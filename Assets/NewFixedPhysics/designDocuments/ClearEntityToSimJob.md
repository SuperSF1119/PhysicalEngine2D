# ClearEntityToSimJob

## 开头综述

- 类型: `struct`
- 命名空间: `CustomECS.Physics`
- 说明: [BurstCompile] IJob — 在 Gather Copy 之前将 EntityToSim 映射表全部清零为 NullSimIndex (0)。 文档要求: "初始化: Gather 前 memset 整表为 0 (NullSimIndex), Gather 时仅写有效 body 的映射。" 必要性: 上帧被 gather 的 body 本帧可能休眠、禁用、销毁或从 Dynamic 切换为 Static, 若不清零, 其旧 SimIndex 残留在 EntityToSim 中, ConstraintPrepare 会把涉及这些 body 的 contact 解析到过期 BodyState 槽 (可能已被其他 body 覆写), 而不是安全的哨兵 (NullSimIndex=0)。 成本: memset 4B × MaxEntityCount, 典型 10K entities = 40KB, ~0.2μs (L1 热)。 调度位置: Gather 调度链最前端, 在 CountJob 之前或与 CountJob 并行均可 (两者无数据依赖), 但必须在 CopyJob 之前完成。
- 源码位置:
  - [Systems/GatherScatterJobs.cs:42](../Systems/GatherScatterJobs.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `EntityToSim` | int* | 非托管指针字段，需由创建和释放逻辑维护生命周期。 |
| `MaxEntityCount` | int | EntityIndex → SimIndex 映射表 [MaxEntityCount]。 功能: 全部清零为 NullSimIndex (0), 确保未被本帧 Gather 的 entity 解析到哨兵。 |

### 方法参数总览

| 方法 | 参数 | 类型 | 注解 |
|---|---|---|---|
| [Execute](#execute) | 无 | 无 | 无 |

### 内部引用

未检测到与其他 NewFixedPhysics 类型的直接引用。

## Execute

映射表容量 (= EntityStore.MaxEntityCount)。

- 签名:

```csharp
public void Execute()
```

- 源码位置: [Systems/GatherScatterJobs.cs:50](../Systems/GatherScatterJobs.cs)
- 返回值: 无返回值

### 入参

无

### 伪代码

1. 调用 `UnsafeUtility.MemClear(...)`.

### 代码注解

- 该语句依赖其他方法或子系统完成实际工作。
