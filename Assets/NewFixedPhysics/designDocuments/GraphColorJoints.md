# GraphColorJoints

## 开头综述

- 类型: `struct`
- 命名空间: `CustomECS.Physics`
- 说明: 单个颜色中的关节 Per-Type 分组。 着色阶段:  将 (type, poolLocalIndex) 打包为 int 追加到  (无序)。 Compact 阶段 (M05):  按类型排序并重建 , 使  可用。 打包格式: high 8 bits = [JointType](JointType.md), low 24 bits = poolLocalIndex (支持 16M joints/type)。 ★ 骨架: impl-m05 提供 CompactByType 完整实现。当前提供插入 + 查询接口。
- 源码位置:
  - [Solver/IslandConstraintGraph.cs:151](../Solver/IslandConstraintGraph.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `JointTypeSlots` | int | 数据成员，供类型方法读取或更新。 |
| `IndexMask` | int | [JointType](JointType.md) 枚举值数量 (含 Count 哨兵)。 |
| `TypeShift` | int | poolLocalIndex 掩码 (低 24 bits)。 |
| `TypeStartOffsets` | int | [JointType](JointType.md) 左移位数 (高 8 bits)。 |
| `PoolIndices` | NativeList<int> | 每种类型在 PoolIndices 中的起始偏移 [[JointType](JointType.md).Count + 1]。 TypeStartOffsets[type] .. TypeStartOffsets[type+1] = 该类型索引范围。 仅在  后有效。着色阶段全部为 0。 |
| `Count` | int | 数据成员，供类型方法读取或更新。 |

### 方法参数总览

| 方法 | 参数 | 类型 | 注解 |
|---|---|---|---|
| [PackEntry](#packentry) | `type` | [JointType](JointType.md) | 调用方传入的业务参数。 |
| [PackEntry](#packentry) | `poolLocalIndex` | int | 句柄或标识，用于定位存储记录。 |
| [UnpackType](#unpacktype) | `packed` | int | 调用方传入的业务参数。 |
| [UnpackIndex](#unpackindex) | `packed` | int | 调用方传入的业务参数。 |
| [AddJointUnsorted](#addjointunsorted) | `type` | [JointType](JointType.md) | 调用方传入的业务参数。 |
| [AddJointUnsorted](#addjointunsorted) | `poolLocalIndex` | int | 句柄或标识，用于定位存储记录。 |
| [CompactByType](#compactbytype) | `tempBuffer` | NativeList<int> | 调用方传入的业务参数。 |
| [GetTypeRange](#gettyperange) | `type` | [JointType](JointType.md) | 调用方传入的业务参数。 |
| [GetTypeRange](#gettyperange) | `start` | int | `out` 参数，方法会在返回前写入结果。 |
| [GetTypeRange](#gettyperange) | `count` | int | `out` 参数，方法会在返回前写入结果。 |
| [Clear](#clear) | 无 | 无 | 无 |
| [Create](#create) | `initialCapacity` | int | 数量、容量或边界参数。 |
| [Dispose](#dispose) | 无 | 无 | 无 |

### 内部引用

[JointType](JointType.md)

## PackEntry

关节索引数组。 着色阶段: 无序打包 entry (high 8b = type, low 24b = poolLocalIndex)。 Compact 后: 按类型分段排列的 poolLocalIndex (高位清零)。 功能: Solve per-type 遍历 — PoolIndices[start..start+count] 为同类型关节。

- 签名:

```csharp
public static int PackEntry(JointType type, int poolLocalIndex)
```

- 源码位置: [Solver/IslandConstraintGraph.cs:171](../Solver/IslandConstraintGraph.cs)
- 返回值: `int`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `type` | [JointType](JointType.md) | 调用方传入的业务参数。 |
| `poolLocalIndex` | int | 句柄或标识，用于定位存储记录。 |

### 伪代码

1. 返回 `((int)type << TypeShift) | (poolLocalIndex & IndexMask)`.

### 代码注解

- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[JointType](JointType.md)

## UnpackType

- 签名:

```csharp
public static JointType UnpackType(int packed)
```

- 源码位置: [Solver/IslandConstraintGraph.cs:181](../Solver/IslandConstraintGraph.cs)
- 返回值: `[JointType](JointType.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `packed` | int | 调用方传入的业务参数。 |

### 伪代码

1. 返回 `(JointType)(packed >> TypeShift)`.

### 代码注解

- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[JointType](JointType.md)

## UnpackIndex

- 签名:

```csharp
public static int UnpackIndex(int packed)
```

- 源码位置: [Solver/IslandConstraintGraph.cs:191](../Solver/IslandConstraintGraph.cs)
- 返回值: `int`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `packed` | int | 调用方传入的业务参数。 |

### 伪代码

1. 返回 `packed & IndexMask`.

### 代码注解

- 返回语句决定调用方能获取的结果或提前结束条件。

## AddJointUnsorted

- 签名:

```csharp
public void AddJointUnsorted(JointType type, int poolLocalIndex)
```

- 源码位置: [Solver/IslandConstraintGraph.cs:201](../Solver/IslandConstraintGraph.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `type` | [JointType](JointType.md) | 调用方传入的业务参数。 |
| `poolLocalIndex` | int | 句柄或标识，用于定位存储记录。 |

### 伪代码

1. 调用 `PoolIndices.Add(...)`.

### 代码注解

- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[JointType](JointType.md)

## CompactByType

- 签名:

```csharp
public void CompactByType(NativeList<int> tempBuffer)
```

- 源码位置: [Solver/IslandConstraintGraph.cs:214](../Solver/IslandConstraintGraph.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `tempBuffer` | NativeList<int> | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `var raw`.
2. 更新 `int len`.
3. 如果满足 `len == 0`，进入条件分支。
4. 循环处理 `for (int i = 0; i < JointTypeSlots; i++)`.
5. 更新 `TypeStartOffsets[i]`.
6. 返回 `void`.
7. 更新 `int* counts`.
8. 循环处理 `for (int i = 0; i < JointTypeSlots; i++) counts[i] = 0;`.
9. 循环处理 `for (int i = 0; i < len; i++)`.
10. 调用 `UnpackType(...)`.
11. 更新 `TypeStartOffsets[0]`.
12. 循环处理 `for (int t = 1; t < JointTypeSlots; t++)`.
13. 更新 `TypeStartOffsets[t]`.
14. 调用 `tempBuffer.ResizeUninitialized(...)`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

## GetTypeRange

- 签名:

```csharp
public void GetTypeRange(JointType type, out int start, out int count)
```

- 源码位置: [Solver/IslandConstraintGraph.cs:264](../Solver/IslandConstraintGraph.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `type` | [JointType](JointType.md) | 调用方传入的业务参数。 |
| `start` | out int | `out` 参数，方法会在返回前写入结果。 |
| `count` | out int | `out` 参数，方法会在返回前写入结果。 |

### 伪代码

1. 更新 `start`.
2. 更新 `count`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。

### 关联类型

[JointType](JointType.md)

## Clear

- 签名:

```csharp
public void Clear()
```

- 源码位置: [Solver/IslandConstraintGraph.cs:284](../Solver/IslandConstraintGraph.cs)
- 返回值: 无返回值

### 入参

无

### 伪代码

1. 如果满足 `PoolIndices.IsCreated) PoolIndices.Clear(`，进入条件分支。
2. 循环处理 `for (int i = 0; i < JointTypeSlots; i++)`.
3. 更新 `TypeStartOffsets[i]`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

## Create

- 签名:

```csharp
public static GraphColorJoints Create(int initialCapacity)
```

- 源码位置: [Solver/IslandConstraintGraph.cs:295](../Solver/IslandConstraintGraph.cs)
- 返回值: `[GraphColorJoints](GraphColorJoints.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `initialCapacity` | int | 数量、容量或边界参数。 |

### 伪代码

1. 更新 `var j`.
2. 更新 `j.PoolIndices`.
3. 循环处理 `for (int i = 0; i < JointTypeSlots; i++)`.
4. 更新 `j.TypeStartOffsets[i]`.
5. 返回 `j`.

### 代码注解

- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

## Dispose

- 签名:

```csharp
public void Dispose()
```

- 源码位置: [Solver/IslandConstraintGraph.cs:308](../Solver/IslandConstraintGraph.cs)
- 返回值: 无返回值

### 入参

无

### 伪代码

1. 如果满足 `PoolIndices.IsCreated) PoolIndices.Dispose(`，进入条件分支。

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句依赖其他方法或子系统完成实际工作。
