# JointWarmStartParallelJob

## 开头综述

- 类型: `struct`
- 命名空间: `CustomECS.Physics`
- 说明: [BurstCompile] 对单个颜色桶内关节工作项并行执行暖启动。 功能: 大岛 TGS 链 — 紧随同色接触 WarmStart 之后调度。
- 源码位置:
  - [Systems/SolverJobs.cs:624](../Systems/SolverJobs.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `Ctx` | [ContactSolverContext](ContactSolverContext.md) | 数据成员，供类型方法读取或更新。 |
| `Items` | [JointWorkItem](JointWorkItem.md)* | 求解上下文副本 (含 [JointStore](JointStore.md)/BodyCold 指针)。 |
| `Count` | int | 关节工作项数组指针 (来自 NativeList&lt;[JointWorkItem](JointWorkItem.md)&gt;)。 |
| `WarmStartScaleRaw` | long | 工作项数量。 |

### 方法参数总览

| 方法 | 参数 | 类型 | 注解 |
|---|---|---|---|
| [Execute](#execute) | `index` | int | 句柄或标识，用于定位存储记录。 |

### 内部引用

[ContactSolverContext](ContactSolverContext.md), [JointStore](JointStore.md), [JointWorkItem](JointWorkItem.md)

## Execute

暖启动乘子原始 Q31.32 (0 或 1)。

- 签名:

```csharp
public void Execute(int index)
```

- 源码位置: [Systems/SolverJobs.cs:637](../Systems/SolverJobs.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `index` | int | 句柄或标识，用于定位存储记录。 |

### 伪代码

1. 如果满足 `(uint)index >= (uint)Count`，进入条件分支。
2. 调用 `JointSolverFunc.WarmStartJointItem(...)`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[FP](FP.md), [JointSolverFunc](JointSolverFunc.md)
