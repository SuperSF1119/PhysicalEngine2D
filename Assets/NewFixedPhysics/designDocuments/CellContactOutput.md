# CellContactOutput

## 开头综述

- 类型: `struct`
- 命名空间: `CustomECS.Physics`
- 说明: 单个 Cell 的 NarrowPhase 碰撞输出缓冲。 per-Cell Job 独占写, 无线程同步。[MergeContactsJob](MergeContactsJob.md) 遍历消费。 容量必须覆盖 DD + DS 最大候选: 2 * MaxPairsPerCell (每对最多产出 1 个 [ContactCandidate](ContactCandidate.md))。 满时设置 OverflowFlag, [NarrowPhaseSystem](NarrowPhaseSystem.md) 检测后扩容重跑。不允许静默丢弃接触。 对应文档: Docs/Modules/M02/NarrowPhaseJob.md §CellContactOutput
- 源码位置:
  - [Collision/NarrowPhaseTypes.cs:84](../Collision/NarrowPhaseTypes.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `Candidates` | [ContactCandidate](ContactCandidate.md)* | 非托管指针字段，需由创建和释放逻辑维护生命周期。 |
| `Count` | int | 候选碰撞结果数组 [Capacity] |
| `Capacity` | int | 当前输出数量 |
| `OverflowFlag` | bool | 预分配容量 |

### 方法参数总览

| 方法 | 参数 | 类型 | 注解 |
|---|---|---|---|
| [Create](#create) | `capacity` | int | 数量、容量或边界参数。 |
| [Create](#create) | `allocator` | Allocator | 调用方传入的业务参数。 |
| [Add](#add) | `candidate` | [ContactCandidate](ContactCandidate.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [Reset](#reset) | 无 | 无 | 无 |
| [Dispose](#dispose) | 无 | 无 | 无 |

### 内部引用

[ContactCandidate](ContactCandidate.md), [MergeContactsJob](MergeContactsJob.md), [NarrowPhaseSystem](NarrowPhaseSystem.md)

## Create

溢出标志。Add 在 Count >= Capacity 时设为 true。 [NarrowPhaseSystem](NarrowPhaseSystem.md) 在 Job Complete 后检查此标志, 扩容重跑溢出 Cell。

- 签名:

```csharp
public static CellContactOutput Create(int capacity, Allocator allocator)
```

- 源码位置: [Collision/NarrowPhaseTypes.cs:99](../Collision/NarrowPhaseTypes.cs)
- 返回值: `[CellContactOutput](CellContactOutput.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `capacity` | int | 数量、容量或边界参数。 |
| `allocator` | Allocator | 调用方传入的业务参数。 |

### 伪代码

1. 返回 `new CellContactOutput`.
2. 更新 `Candidates`.
3. 调用 `sizeof(...)`.
4. 更新 `Count`.
5. 更新 `Capacity`.
6. 更新 `OverflowFlag`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[ContactCandidate](ContactCandidate.md)

## Add

- 签名:

```csharp
public void Add(in ContactCandidate candidate)
```

- 源码位置: [Collision/NarrowPhaseTypes.cs:118](../Collision/NarrowPhaseTypes.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `candidate` | in [ContactCandidate](ContactCandidate.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |

### 伪代码

1. 如果满足 `Count < Capacity`，进入条件分支。
2. 更新 `Candidates[Count++]`.
3. 执行 `else`.
4. 更新 `OverflowFlag`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[ContactCandidate](ContactCandidate.md)

## Reset

- 签名:

```csharp
public void Reset()
```

- 源码位置: [Collision/NarrowPhaseTypes.cs:135](../Collision/NarrowPhaseTypes.cs)
- 返回值: 无返回值

### 入参

无

### 伪代码

1. 更新 `Count`.
2. 更新 `OverflowFlag`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。

## Dispose

- 签名:

```csharp
public void Dispose()
```

- 源码位置: [Collision/NarrowPhaseTypes.cs:145](../Collision/NarrowPhaseTypes.cs)
- 返回值: 无返回值

### 入参

无

### 伪代码

1. 执行方法主体逻辑。

### 代码注解

- 保持源码顺序执行，对上下文状态产生影响。
