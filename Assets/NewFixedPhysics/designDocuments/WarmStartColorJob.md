# WarmStartColorJob

## 开头综述

- 类型: `struct`
- 命名空间: `CustomECS.Physics`
- 说明: [BurstCompile] 大岛 per-color WarmStart。IJobParallelFor over [FPW4](FPW4.md) blocks。 图着色保证同色 blocks 不共享 body, 并行安全。 调用者: [SolverPipeline](SolverPipeline.md).ScheduleLargeIslandSolver (per-color chain)。
- 源码位置:
  - [Systems/SolverJobs.cs:725](../Systems/SolverJobs.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `Ctx` | [ContactSolverContext](ContactSolverContext.md) | 数据成员，供类型方法读取或更新。 |
| `Constraints` | [ContactConstraintFPW4](ContactConstraintFPW4.md)* | 约束求解器上下文 (per-island, by-value copy)。 |

### 方法参数总览

| 方法 | 参数 | 类型 | 注解 |
|---|---|---|---|
| [Execute](#execute) | `blockIndex` | int | 句柄或标识，用于定位存储记录。 |

### 内部引用

[ContactConstraintFPW4](ContactConstraintFPW4.md), [ContactSolverContext](ContactSolverContext.md), [FPW4](FPW4.md), [SolverPipeline](SolverPipeline.md)

## Execute

当前颜色的 [FPW4](FPW4.md) 约束数组。

- 签名:

```csharp
public void Execute(int blockIndex)
```

- 源码位置: [Systems/SolverJobs.cs:732](../Systems/SolverJobs.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `blockIndex` | int | 句柄或标识，用于定位存储记录。 |

### 伪代码

1. 调用 `ContactSolverFunc.WarmStartContactFPW4(...)`.

### 代码注解

- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[ContactSolverFunc](ContactSolverFunc.md)
