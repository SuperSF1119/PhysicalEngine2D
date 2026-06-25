# ClearSpeedFlagsJob

## 开头综述

- 类型: `struct`
- 命名空间: `CustomECS.Physics`
- 说明: [BurstCompile] IJobParallelFor — CCD 完成后清零 IsSpeedCapped 标志。 调度位置: #10 CCD 系统完成后 (PostCCD barrier), 在 Scatter 写回 ECS 之后。 为什么不在 [ScatterFinalizeJob](ScatterFinalizeJob.md) 中清零: [ScatterFinalizeJob](ScatterFinalizeJob.md) 属于 #09, 但 #10 CCD 需要读取 IsSpeedCapped 来收集 speed-capped / IsFast body 进行 TOI 扫描。 若在 Scatter 中提前清零, 非 bullet 的高速 body 会漏过 CCD。 IsSpeedCapped 标志生命周期: IntegrateVelocities (#06) 设置 → TGS 子步 (#07-#08) 保持 → ScatterFinalize (#09) 保留 → CCD (#10) 读取 → 本 Job 清零。
- 源码位置:
  - [Systems/GatherScatterJobs.cs:601](../Systems/GatherScatterJobs.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `IsSpeedCapped` | byte* | 非托管指针字段，需由创建和释放逻辑维护生命周期。 |

### 方法参数总览

| 方法 | 参数 | 类型 | 注解 |
|---|---|---|---|
| [Execute](#execute) | `index` | int | 句柄或标识，用于定位存储记录。 |

### 内部引用

[BodySimSoA](BodySimSoA.md), [ScatterFinalizeJob](ScatterFinalizeJob.md)

## Execute

IsSpeedCapped 标志数组 [bodyCount] (从 [BodySimSoA](BodySimSoA.md))。 功能: 清零 — 为下帧 IntegrateVelocities 重新判定做准备。

- 签名:

```csharp
public void Execute(int index)
```

- 源码位置: [Systems/GatherScatterJobs.cs:606](../Systems/GatherScatterJobs.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `index` | int | 句柄或标识，用于定位存储记录。 |

### 伪代码

1. 更新 `IsSpeedCapped[index]`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
