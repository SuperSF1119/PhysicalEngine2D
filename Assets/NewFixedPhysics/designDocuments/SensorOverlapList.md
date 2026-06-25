# SensorOverlapList

## 开头综述

- 类型: `struct`
- 命名空间: `CustomECS.Physics`
- 说明: 轻量级非托管变长列表 (不含 Allocator 字段, 由 [SensorStore](SensorStore.md) 统一管理内存)。 每个 Sensor 槽位持有两份: Overlaps1 (上帧) + Overlaps2 (本帧)。 大小: 16B (指针 8B + Length 4B + Capacity 4B)。
- 源码位置:
  - [Stores/SensorStore.cs:63](../Stores/SensorStore.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `Ptr` | [SensorVisitor](SensorVisitor.md)* | 非托管指针字段，需由创建和释放逻辑维护生命周期。 |
| `Length` | int | 数据指针 (UnsafeUtility.Malloc 分配, 由 [SensorStore](SensorStore.md).Dispose 释放) |
| `Capacity` | int | 当前元素数量 |

### 方法参数总览

| 方法 | 参数 | 类型 | 注解 |
|---|---|---|---|
| [Add](#add) | `visitor` | [SensorVisitor](SensorVisitor.md) | 调用方传入的业务参数。 |
| [Clear](#clear) | 无 | 无 | 无 |
| [Sort](#sort) | 无 | 无 | 无 |
| [RemoveDuplicates](#removeduplicates) | 无 | 无 | 无 |
| [Dispose](#dispose) | 无 | 无 | 无 |
| [Grow](#grow) | 无 | 无 | 无 |

### 内部引用

[SensorStore](SensorStore.md), [SensorVisitor](SensorVisitor.md)

## Add

已分配容量 (元素数)

- 签名:

```csharp
public void Add(SensorVisitor visitor)
```

- 源码位置: [Stores/SensorStore.cs:72](../Stores/SensorStore.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `visitor` | [SensorVisitor](SensorVisitor.md) | 调用方传入的业务参数。 |

### 伪代码

1. 如果满足 `Length >= Capacity`，进入条件分支。
2. 调用 `Grow(...)`.
3. 更新 `Ptr[Length++]`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[SensorVisitor](SensorVisitor.md)

## Clear

- 签名:

```csharp
public void Clear() => Length = 0;
```

- 源码位置: [Stores/SensorStore.cs:84](../Stores/SensorStore.cs)
- 返回值: 无返回值

### 入参

无

### 伪代码

1. 声明式成员，具体实现由调用方、接口实现或外部系统提供。

### 代码注解

- 保持源码顺序执行，对上下文状态产生影响。

## Sort

清空列表 (Length=0, 不释放内存)。 功能: MergeSensorJob 帧初清空 Overlaps2 准备接收本帧数据。

- 签名:

```csharp
public void Sort()
```

- 源码位置: [Stores/SensorStore.cs:91](../Stores/SensorStore.cs)
- 返回值: 无返回值

### 入参

无

### 伪代码

1. 循环处理 `for (int i = 1; i < Length; i++)`.
2. 更新 `var key`.
3. 更新 `int j`.
4. 循环处理 `while (j >= 0 && Ptr[j].ShapeIndex > key.ShapeIndex)`.
5. 更新 `Ptr[j + 1]`.
6. 执行 `j--;`.
7. 更新 `Ptr[j + 1]`.

### 代码注解

- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

## RemoveDuplicates

- 签名:

```csharp
public void RemoveDuplicates()
```

- 源码位置: [Stores/SensorStore.cs:110](../Stores/SensorStore.cs)
- 返回值: 无返回值

### 入参

无

### 伪代码

1. 如果满足 `Length <= 1`，进入条件分支。
2. 更新 `int write`.
3. 循环处理 `for (int read = 1; read < Length; read++)`.
4. 如果满足 `Ptr[read].ShapeIndex != Ptr[write].ShapeIndex`，进入条件分支。
5. 更新 `Ptr[++write]`.
6. 调用 `if(...)`.
7. 更新 `Ptr[write]`.
8. 更新 `Length`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

## Dispose

- 签名:

```csharp
public void Dispose()
```

- 源码位置: [Stores/SensorStore.cs:129](../Stores/SensorStore.cs)
- 返回值: 无返回值

### 入参

无

### 伪代码

1. 如果满足 `Ptr != null`，进入条件分支。
2. 调用 `UnsafeUtility.Free(...)`.
3. 更新 `Ptr`.
4. 更新 `Length`.
5. 更新 `Capacity`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

## Grow

- 签名:

```csharp
void Grow()
```

- 源码位置: [Stores/SensorStore.cs:143](../Stores/SensorStore.cs)
- 返回值: 无返回值

### 入参

无

### 伪代码

1. 更新 `int newCap`.
2. 更新 `var newPtr`.
3. 调用 `sizeof(...)`.
4. 执行 `Allocator.Persistent);`.
5. 如果满足 `Ptr != null && Length > 0`，进入条件分支。
6. 调用 `UnsafeUtility.MemCpy(...)`.
7. 调用 `UnsafeUtility.Free(...)`.
8. 更新 `Ptr`.
9. 更新 `Capacity`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[SensorVisitor](SensorVisitor.md)
