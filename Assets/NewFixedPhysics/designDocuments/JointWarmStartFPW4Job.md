# JointWarmStartFPW4Job

## 开头综述

- 类型: `struct`
- 命名空间: `CustomECS.Physics`
- 说明: [BurstCompile] 大岛 per-color 关节 SIMD WarmStart。IJobParallelFor over  blocks。 图着色保证同色 blocks 不共享 body, 并行安全。 仅用于正式颜色 (0-10); Overflow 色保持 scalar 。
- 源码位置:
  - [Systems/SolverJobs.cs:663](../Systems/SolverJobs.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `BodyStates` | [BodyStateSoA](BodyStateSoA.md) | 数据成员，供类型方法读取或更新。 |
| `Constraints` | [JointConstraintFPW4](JointConstraintFPW4.md)* | Body 状态 SoA (速度读写目标)。 |

### 方法参数总览

| 方法 | 参数 | 类型 | 注解 |
|---|---|---|---|
| [Execute](#execute) | `blockIndex` | int | 句柄或标识，用于定位存储记录。 |

### 内部引用

[BodyStateSoA](BodyStateSoA.md), [JointConstraintFPW4](JointConstraintFPW4.md)

## Execute

当前颜色的 [JointConstraintFPW4](JointConstraintFPW4.md) 数组指针。

- 签名:

```csharp
public void Execute(int blockIndex)
```

- 源码位置: [Systems/SolverJobs.cs:670](../Systems/SolverJobs.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `blockIndex` | int | 句柄或标识，用于定位存储记录。 |

### 伪代码

1. 调用 `JointWarmStartSIMD.WarmStartJointFPW4(...)`.

### 代码注解

- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[JointWarmStartSIMD](JointWarmStartSIMD.md)
