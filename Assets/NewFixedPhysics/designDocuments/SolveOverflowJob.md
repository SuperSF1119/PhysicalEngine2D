# SolveOverflowJob

## 开头综述

- 类型: `struct`
- 命名空间: `CustomECS.Physics`
- 说明: [BurstCompile] Overflow Solve (标量, IJob)。 功能: 对溢出桶中的 [ContactConstraint](ContactConstraint.md) 逐个执行 Solve。
- 源码位置:
  - [Systems/SolverJobs.cs:883](../Systems/SolverJobs.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `Ctx` | [ContactSolverContext](ContactSolverContext.md) | 数据成员，供类型方法读取或更新。 |
| `Constraints` | [ContactConstraint](ContactConstraint.md)* | 约束求解器上下文。 |
| `Count` | int | 溢出约束数组。 |
| `UseBias` | bool | 溢出约束数量。 |

### 方法参数总览

| 方法 | 参数 | 类型 | 注解 |
|---|---|---|---|
| [Execute](#execute) | 无 | 无 | 无 |

### 内部引用

[ContactConstraint](ContactConstraint.md), [ContactSolverContext](ContactSolverContext.md)

## Execute

是否使用偏置。

- 签名:

```csharp
public void Execute()
```

- 源码位置: [Systems/SolverJobs.cs:896](../Systems/SolverJobs.cs)
- 返回值: 无返回值

### 入参

无

### 伪代码

1. 循环处理 `for (int i = 0; i < Count; i++)`.
2. 调用 `ContactSolverFunc.SolveContactScalar(...)`.

### 代码注解

- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[ContactSolverFunc](ContactSolverFunc.md)
