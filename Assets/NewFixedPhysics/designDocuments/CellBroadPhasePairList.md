# CellBroadPhasePairList

## 开头综述

- 类型: `struct`
- 命名空间: `CustomECS.Physics`
- 说明: 值类型数据结构，通常用于 Burst/Job/ECS 热路径数据传递。
- 源码位置:
  - [BroadPhase/BroadPhasePairCache.cs:9](../BroadPhase/BroadPhasePairCache.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `PackedShapeIdA` | int* | 非托管指针字段，需由创建和释放逻辑维护生命周期。 |
| `PackedShapeIdB` | int* | 非托管指针字段，需由创建和释放逻辑维护生命周期。 |
| `AnchorCellA` | ushort* | 非托管指针字段，需由创建和释放逻辑维护生命周期。 |
| `AnchorCellB` | ushort* | 非托管指针字段，需由创建和释放逻辑维护生命周期。 |
| `PairTypes` | byte* | 非托管指针字段，需由创建和释放逻辑维护生命周期。 |
| `Count` | int | 数据成员，供类型方法读取或更新。 |
| `Capacity` | int | 数据成员，供类型方法读取或更新。 |
| `OverflowFlag` | int | 数据成员，供类型方法读取或更新。 |

### 方法参数总览

| 方法 | 参数 | 类型 | 注解 |
|---|---|---|---|
| [ResetOverflow](#resetoverflow) | 无 | 无 | 无 |
| [Clear](#clear) | 无 | 无 | 无 |
| [TryAppendOrKeep](#tryappendorkeep) | `packedA` | int | 调用方传入的业务参数。 |
| [TryAppendOrKeep](#tryappendorkeep) | `packedB` | int | 调用方传入的业务参数。 |
| [TryAppendOrKeep](#tryappendorkeep) | `anchorA` | ushort | 调用方传入的业务参数。 |
| [TryAppendOrKeep](#tryappendorkeep) | `anchorB` | ushort | 调用方传入的业务参数。 |
| [TryAppendOrKeep](#tryappendorkeep) | `pairType` | byte | 调用方传入的业务参数。 |
| [RemoveAtSwapBack](#removeatswapback) | `index` | int | 句柄或标识，用于定位存储记录。 |

### 内部引用

未检测到与其他 NewFixedPhysics 类型的直接引用。

## ResetOverflow

- 签名:

```csharp
public void ResetOverflow()
```

- 源码位置: [BroadPhase/BroadPhasePairCache.cs:19](../BroadPhase/BroadPhasePairCache.cs)
- 返回值: 无返回值

### 入参

无

### 伪代码

1. 更新 `OverflowFlag`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。

## Clear

- 签名:

```csharp
public void Clear()
```

- 源码位置: [BroadPhase/BroadPhasePairCache.cs:25](../BroadPhase/BroadPhasePairCache.cs)
- 返回值: 无返回值

### 入参

无

### 伪代码

1. 更新 `Count`.
2. 更新 `OverflowFlag`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。

## TryAppendOrKeep

- 签名:

```csharp
public bool TryAppendOrKeep(int packedA, int packedB, ushort anchorA, ushort anchorB, byte pairType)
```

- 源码位置: [BroadPhase/BroadPhasePairCache.cs:32](../BroadPhase/BroadPhasePairCache.cs)
- 返回值: `bool`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `packedA` | int | 调用方传入的业务参数。 |
| `packedB` | int | 调用方传入的业务参数。 |
| `anchorA` | ushort | 调用方传入的业务参数。 |
| `anchorB` | ushort | 调用方传入的业务参数。 |
| `pairType` | byte | 调用方传入的业务参数。 |

### 伪代码

1. 循环处理 `for (int i = 0; i < Count; i++)`.
2. 如果满足 `if (PackedShapeIdA[i] == packedA &&`，进入条件分支。
3. 执行 `PackedShapeIdB[i] == packedB &&`.
4. 执行 `PairTypes[i] == pairType)`.
5. 更新 `AnchorCellA[i]`.
6. 更新 `AnchorCellB[i]`.
7. 返回 `false`.
8. 如果满足 `Count >= Capacity`，进入条件分支。
9. 更新 `OverflowFlag`.
10. 返回 `false`.
11. 更新 `int idx`.
12. 更新 `PackedShapeIdA[idx]`.
13. 更新 `PackedShapeIdB[idx]`.
14. 更新 `AnchorCellA[idx]`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

## RemoveAtSwapBack

- 签名:

```csharp
public void RemoveAtSwapBack(int index)
```

- 源码位置: [BroadPhase/BroadPhasePairCache.cs:62](../BroadPhase/BroadPhasePairCache.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `index` | int | 句柄或标识，用于定位存储记录。 |

### 伪代码

1. 更新 `int last`.
2. 如果满足 `index == last`，进入条件分支。
3. 更新 `PackedShapeIdA[index]`.
4. 更新 `PackedShapeIdB[index]`.
5. 更新 `AnchorCellA[index]`.
6. 更新 `AnchorCellB[index]`.
7. 更新 `PairTypes[index]`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。
