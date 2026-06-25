# PreADiagnosticBuffer

## 开头综述

- 类型: `struct`
- 命名空间: `CustomECS.Physics`
- 说明: 值类型数据结构，通常用于 Burst/Job/ECS 热路径数据传递。
- 源码位置:
  - [BroadPhase/FatAABBComputeJob.cs:75](../BroadPhase/FatAABBComputeJob.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `Records` | [PreADiagnosticRecord](PreADiagnosticRecord.md)* | 非托管指针字段，需由创建和释放逻辑维护生命周期。 |
| `Count` | int | 数据成员，供类型方法读取或更新。 |
| `Capacity` | int | 数据成员，供类型方法读取或更新。 |
| `Dropped` | int | 数据成员，供类型方法读取或更新。 |

### 方法参数总览

| 方法 | 参数 | 类型 | 注解 |
|---|---|---|---|
| [Add](#add) | `record` | [PreADiagnosticRecord](PreADiagnosticRecord.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |

### 内部引用

[PreADiagnosticRecord](PreADiagnosticRecord.md)

## Add

- 签名:

```csharp
public void Add(in PreADiagnosticRecord record)
```

- 源码位置: [BroadPhase/FatAABBComputeJob.cs:80](../BroadPhase/FatAABBComputeJob.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `record` | in [PreADiagnosticRecord](PreADiagnosticRecord.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |

### 伪代码

1. 更新 `int idx`.
2. 如果满足 `idx >= Capacity`，进入条件分支。
3. 调用 `System.Threading.Interlocked.Increment(...)`.
4. 返回 `void`.
5. 更新 `Records[idx]`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[PreADiagnosticRecord](PreADiagnosticRecord.md)
