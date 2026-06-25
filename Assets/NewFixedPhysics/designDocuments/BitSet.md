# BitSet

## 开头综述

- 类型: `struct`
- 命名空间: `CustomECS.Physics`
- 说明: 位图集合。每个 bit 对应一个 **1-based** island-local body index。 索引约定: localIndex = SimIndex - SimStartIndex + 1 (real body); localIndex = 0 → Static/Sentinel, 不参与占用检查。 BitSet 容量 = SimBodyCount + 1 以容纳 [1..SimBodyCount] 范围。 用于图着色 first-fit 算法中 O(1) 检查 body 是否已被当前颜色占用。 Per-[Island](Island.md) BitSet 极小: island 50 bodies → ~8B/色 × 11 色 = ~88B (远小于全局 ~14KB)。
- 源码位置:
  - [Solver/IslandConstraintGraph.cs:40](../Solver/IslandConstraintGraph.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `Bits` | ulong* | 非托管指针字段，需由创建和释放逻辑维护生命周期。 |
| `WordCount` | int | 位数组指针 [WordCount]。每个 ulong 承载 64 个 bit。 |

### 方法参数总览

| 方法 | 参数 | 类型 | 注解 |
|---|---|---|---|
| [Create](#create) | `bitCapacity` | int | 数量、容量或边界参数。 |
| [IsSet](#isset) | `index` | int | 句柄或标识，用于定位存储记录。 |
| [Set](#set) | `index` | int | 句柄或标识，用于定位存储记录。 |
| [Clear](#clear) | 无 | 无 | 无 |
| [Dispose](#dispose) | 无 | 无 | 无 |
| [Resize](#resize) | `bitCapacity` | int | 数量、容量或边界参数。 |

### 内部引用

[Island](Island.md)

## Create

ulong 数组长度 = ceil(bodyCapacity / 64)。

- 签名:

```csharp
public static BitSet Create(int bitCapacity)
```

- 源码位置: [Solver/IslandConstraintGraph.cs:46](../Solver/IslandConstraintGraph.cs)
- 返回值: `[BitSet](BitSet.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `bitCapacity` | int | 数量、容量或边界参数。 |

### 伪代码

1. 更新 `int wordCount`.
2. 更新 `int bytes`.
3. 更新 `var bits`.
4. 调用 `UnsafeUtility.MemClear(...)`.
5. 返回 `new BitSet { Bits = bits, WordCount = wordCount }`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

## IsSet

- 签名:

```csharp
public bool IsSet(int index)
```

- 源码位置: [Solver/IslandConstraintGraph.cs:61](../Solver/IslandConstraintGraph.cs)
- 返回值: `bool`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `index` | int | 句柄或标识，用于定位存储记录。 |

### 伪代码

1. 更新 `int word`.
2. 更新 `int bit`.
3. 返回 `(Bits[word] & (1UL << bit)) != 0`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

## Set

- 签名:

```csharp
public void Set(int index)
```

- 源码位置: [Solver/IslandConstraintGraph.cs:73](../Solver/IslandConstraintGraph.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `index` | int | 句柄或标识，用于定位存储记录。 |

### 伪代码

1. 更新 `int word`.
2. 更新 `int bit`.
3. 更新 `Bits[word] |`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。

## Clear

- 签名:

```csharp
public void Clear()
```

- 源码位置: [Solver/IslandConstraintGraph.cs:85](../Solver/IslandConstraintGraph.cs)
- 返回值: 无返回值

### 入参

无

### 伪代码

1. 如果满足 `Bits != null && WordCount > 0`，进入条件分支。
2. 调用 `UnsafeUtility.MemClear(...)`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

## Dispose

- 签名:

```csharp
public void Dispose()
```

- 源码位置: [Solver/IslandConstraintGraph.cs:96](../Solver/IslandConstraintGraph.cs)
- 返回值: 无返回值

### 入参

无

### 伪代码

1. 如果满足 `Bits != null`，进入条件分支。
2. 调用 `UnsafeUtility.Free(...)`.
3. 更新 `Bits`.
4. 更新 `WordCount`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

## Resize

- 签名:

```csharp
public void Resize(int bitCapacity)
```

- 源码位置: [Solver/IslandConstraintGraph.cs:110](../Solver/IslandConstraintGraph.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `bitCapacity` | int | 数量、容量或边界参数。 |

### 伪代码

1. 更新 `int newWordCount`.
2. 如果满足 `newWordCount > WordCount`，进入条件分支。
3. 调用 `Dispose(...)`.
4. 更新 `var created`.
5. 更新 `Bits`.
6. 更新 `WordCount`.
7. 执行 `else`.
8. 更新 `WordCount`.
9. 调用 `Clear(...)`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
