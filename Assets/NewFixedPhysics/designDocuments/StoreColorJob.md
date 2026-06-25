# StoreColorJob

## 开头综述

- 类型: `struct`
- 命名空间: `CustomECS.Physics`
- 说明: [BurstCompile] 大岛 per-color store impulses。IJobParallelFor over [FPW4](FPW4.md) blocks。 每个 contact 属于唯一 island, island-level 写回无冲突。
- 源码位置:
  - [Systems/SolverJobs.cs:816](../Systems/SolverJobs.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `Ctx` | [ContactSolverContext](ContactSolverContext.md) | 数据成员，供类型方法读取或更新。 |
| `Constraints` | [ContactConstraintFPW4](ContactConstraintFPW4.md)* | 约束求解器上下文 (per-island, by-value copy)。 |
| `ContactIds` | int* | 当前颜色的 [FPW4](FPW4.md) 约束数组。 |
| `ColorContactCount` | int | 当前颜色的 contact index 数组 (对应 [ContactStore](ContactStore.md) slot ID)。 |

### 方法参数总览

| 方法 | 参数 | 类型 | 注解 |
|---|---|---|---|
| [Execute](#execute) | `blockIndex` | int | 句柄或标识，用于定位存储记录。 |

### 内部引用

[ContactConstraintFPW4](ContactConstraintFPW4.md), [ContactSolverContext](ContactSolverContext.md), [ContactStore](ContactStore.md), [FPW4](FPW4.md)

## Execute

当前颜色中 contact 总数 (用于尾块 lane 填充判断)。

- 签名:

```csharp
public void Execute(int blockIndex)
```

- 源码位置: [Systems/SolverJobs.cs:829](../Systems/SolverJobs.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `blockIndex` | int | 句柄或标识，用于定位存储记录。 |

### 伪代码

1. 更新 `int baseIdx`.
2. 更新 `int* laneIds`.
3. 更新 `laneIds[0]`.
4. 更新 `laneIds[1]`.
5. 更新 `laneIds[2]`.
6. 更新 `laneIds[3]`.
7. 调用 `ContactSolverFunc.StoreImpulsesFPW4(...)`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[ContactSolverFunc](ContactSolverFunc.md)
