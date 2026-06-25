# CellSensorOutput

## 开头综述

- 类型: `struct`
- 命名空间: `CustomECS.Physics`
- 说明: 单个 Cell 的 Sensor 重叠输出缓冲 (M08 [SensorStore](SensorStore.md) 消费)。 per-Cell Job 独占写。Sensor 对产出 SensorCandidate, 不产出 [Manifold](Manifold.md)。 满时设置 OverflowFlag, [NarrowPhaseSystem](NarrowPhaseSystem.md) 检测后扩容重跑。不允许静默丢弃。 对应文档: Docs/Modules/M02/NarrowPhaseJob.md §CellSensorOutput
- 源码位置:
  - [Collision/NarrowPhaseTypes.cs:160](../Collision/NarrowPhaseTypes.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `ShapeIdA` | int* | 非托管指针字段，需由创建和释放逻辑维护生命周期。 |
| `ShapeIdB` | int* | Sensor 重叠结果: ShapeIdA 数组 [Capacity] |
| `Count` | int | Sensor 重叠结果: ShapeIdB 数组 [Capacity] |
| `Capacity` | int | 当前输出数量 |
| `OverflowFlag` | bool | 预分配容量 |

### 方法参数总览

| 方法 | 参数 | 类型 | 注解 |
|---|---|---|---|
| [Add](#add) | `shapeIdA` | int | 调用方传入的业务参数。 |
| [Add](#add) | `shapeIdB` | int | 调用方传入的业务参数。 |
| [Create](#create) | `capacity` | int | 数量、容量或边界参数。 |
| [Create](#create) | `allocator` | Allocator | 调用方传入的业务参数。 |
| [Reset](#reset) | 无 | 无 | 无 |

### 内部引用

[Manifold](Manifold.md), [NarrowPhaseSystem](NarrowPhaseSystem.md), [SensorStore](SensorStore.md)

## Add

溢出标志。Add 在 Count >= Capacity 时设为 true。 [NarrowPhaseSystem](NarrowPhaseSystem.md) 在 Job Complete 后检查此标志, 扩容重跑溢出 Cell。

- 签名:

```csharp
public void Add(int shapeIdA, int shapeIdB)
```

- 源码位置: [Collision/NarrowPhaseTypes.cs:178](../Collision/NarrowPhaseTypes.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `shapeIdA` | int | 调用方传入的业务参数。 |
| `shapeIdB` | int | 调用方传入的业务参数。 |

### 伪代码

1. 如果满足 `Count < Capacity`，进入条件分支。
2. 更新 `ShapeIdA[Count]`.
3. 更新 `ShapeIdB[Count]`.
4. 执行 `Count++;`.
5. 执行 `else`.
6. 更新 `OverflowFlag`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

## Create

- 签名:

```csharp
public static CellSensorOutput Create(int capacity, Allocator allocator)
```

- 源码位置: [Collision/NarrowPhaseTypes.cs:197](../Collision/NarrowPhaseTypes.cs)
- 返回值: `[CellSensorOutput](CellSensorOutput.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `capacity` | int | 数量、容量或边界参数。 |
| `allocator` | Allocator | 调用方传入的业务参数。 |

### 伪代码

1. 返回 `new CellSensorOutput`.
2. 更新 `ShapeIdA`.
3. 更新 `ShapeIdB`.
4. 更新 `Count`.
5. 更新 `Capacity`.
6. 更新 `OverflowFlag`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

## Reset

- 签名:

```csharp
public void Reset()
```

- 源码位置: [Collision/NarrowPhaseTypes.cs:216](../Collision/NarrowPhaseTypes.cs)
- 返回值: 无返回值

### 入参

无

### 伪代码

1. 更新 `Count`.
2. 更新 `OverflowFlag`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
