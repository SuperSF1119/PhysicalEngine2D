# PerCellBVHArray

## 开头综述

- 类型: `struct`
- 命名空间: `CustomECS.Physics`
- 说明: Grid + per-Cell 双树 BVH 数组 (对标 Box2D v3 DynamicTree × GridCellCount × 2)。 每个 Grid Cell 持有 StaticTree + DynamicTree, 各自是一棵 。 Shape 的 FatAABB 可能跨多个 Cell, 每个 Cell 的 BVH 内有独立 proxy。 StaticTree: 仅含 Static Body 的 Shape, 极少 refit, 树结构高度稳定。 DynamicTree: 仅含 Dynamic/Kinematic Body 的 Shape, 每帧增量更新。 对应文档: Docs/Modules/M02/PerCellBVH.md §2.1–§2.2
- 源码位置:
  - [BroadPhase/PerCellBVHArray.cs:28](../BroadPhase/PerCellBVHArray.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `StaticTrees` | [CellBVHTree](CellBVHTree.md)* | 非托管指针字段，需由创建和释放逻辑维护生命周期。 |
| `DynamicTrees` | [CellBVHTree](CellBVHTree.md)* | 每 Cell 一棵 StaticTree [CellCount], 仅含 Static Body shapes。 |
| `GridW` | int | 每 Cell 一棵 DynamicTree [CellCount], 仅含 Dynamic/Kinematic Body shapes。 |
| `GridH` | int | Grid 水平单元格数 (列数)。 |
| `GridCellSize` | int | Grid 垂直单元格数 (行数)。 |
| `CellCount` | int | Grid 单元格大小 (Q16.16 int32)。 |
| `CellSizeInv_Q16` | int | Cell 总数 (= GridW × GridH)。 功能: [TransientNarrowPhaseBuffers](TransientNarrowPhaseBuffers.md) / BroadPhase Job 等根据 CellCount 分配 per-Cell 缓冲。 |
| `_allocator` | Allocator | CellSize 的倒数 (Q16.16), 用于世界坐标→Cell 索引的快速除法。 cellIdx = (worldPos * CellSizeInv) >> 16, 避免整数除法。 |

### 方法参数总览

| 方法 | 参数 | 类型 | 注解 |
|---|---|---|---|
| [Create](#create) | `gridW` | int | 调用方传入的业务参数。 |
| [Create](#create) | `gridH` | int | 调用方传入的业务参数。 |
| [Create](#create) | `gridCellSize` | int | 调用方传入的业务参数。 |
| [Create](#create) | `estimatedStaticPerCell` | int | 调用方传入的业务参数。 |
| [Create](#create) | `estimatedDynamicPerCell` | int | 调用方传入的业务参数。 |
| [Create](#create) | `allocator` | Allocator | 调用方传入的业务参数。 |
| [Dispose](#dispose) | 无 | 无 | 无 |
| [GetCellIndex](#getcellindex) | `worldX_Q16` | int | 调用方传入的业务参数。 |
| [GetCellIndex](#getcellindex) | `worldY_Q16` | int | 调用方传入的业务参数。 |
| [GetCellRange](#getcellrange) | `fatMinX` | int | 调用方传入的业务参数。 |
| [GetCellRange](#getcellrange) | `fatMinY` | int | 调用方传入的业务参数。 |
| [GetCellRange](#getcellrange) | `fatMaxX` | int | 调用方传入的业务参数。 |
| [GetCellRange](#getcellrange) | `fatMaxY` | int | 调用方传入的业务参数。 |
| [GetCellRange](#getcellrange) | `minCX` | int | `out` 参数，方法会在返回前写入结果。 |
| [GetCellRange](#getcellrange) | `maxCX` | int | `out` 参数，方法会在返回前写入结果。 |
| [GetCellRange](#getcellrange) | `minCY` | int | `out` 参数，方法会在返回前写入结果。 |
| [GetCellRange](#getcellrange) | `maxCY` | int | `out` 参数，方法会在返回前写入结果。 |
| [GetTreeForBodyType](#gettreeforbodytype) | `cellIndex` | int | 句柄或标识，用于定位存储记录。 |
| [GetTreeForBodyType](#gettreeforbodytype) | `bodyType` | byte | 调用方传入的业务参数。 |
| [GetStaticTree](#getstatictree) | `cellIndex` | int | 句柄或标识，用于定位存储记录。 |
| [GetDynamicTree](#getdynamictree) | `cellIndex` | int | 句柄或标识，用于定位存储记录。 |
| [CellIndexToXY](#cellindextoxy) | `cellIndex` | int | 句柄或标识，用于定位存储记录。 |
| [CellIndexToXY](#cellindextoxy) | `cx` | int | `out` 参数，方法会在返回前写入结果。 |
| [CellIndexToXY](#cellindextoxy) | `cy` | int | `out` 参数，方法会在返回前写入结果。 |
| [CellXYToIndex](#cellxytoindex) | `cx` | int | 调用方传入的业务参数。 |
| [CellXYToIndex](#cellxytoindex) | `cy` | int | 调用方传入的业务参数。 |

### 内部引用

[CellBVHTree](CellBVHTree.md), [TransientNarrowPhaseBuffers](TransientNarrowPhaseBuffers.md)

## Create

分配器类型 (用于 Dispose)。

- 签名:

```csharp
public static PerCellBVHArray Create( int gridW, int gridH, int gridCellSize, int estimatedStaticPerCell, int estimatedDynamicPerCell, Allocator allocator)
```

- 源码位置: [BroadPhase/PerCellBVHArray.cs:58](../BroadPhase/PerCellBVHArray.cs)
- 返回值: `[PerCellBVHArray](PerCellBVHArray.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `gridW` | int | 调用方传入的业务参数。 |
| `gridH` | int | 调用方传入的业务参数。 |
| `gridCellSize` | int | 调用方传入的业务参数。 |
| `estimatedStaticPerCell` | int | 调用方传入的业务参数。 |
| `estimatedDynamicPerCell` | int | 调用方传入的业务参数。 |
| `allocator` | Allocator | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `int cellCount`.
2. 更新 `int staticInitCap`.
3. 更新 `int dynamicInitCap`.
4. 更新 `var staticTrees`.
5. 调用 `sizeof(...)`.
6. 更新 `var dynamicTrees`.
7. 调用 `sizeof(...)`.
8. 循环处理 `for (int i = 0; i < cellCount; i++)`.
9. 更新 `staticTrees[i]`.
10. 更新 `dynamicTrees[i]`.
11. 更新 `int cellSizeInv`.
12. 执行 `? (int)(((long)1 << 32) / gridCellSize)`.
13. 执行 `: 0;`.
14. 返回 `new PerCellBVHArray`.

### 代码注解

- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[CellBVHTree](CellBVHTree.md)

## Dispose

- 签名:

```csharp
public void Dispose()
```

- 源码位置: [BroadPhase/PerCellBVHArray.cs:112](../BroadPhase/PerCellBVHArray.cs)
- 返回值: 无返回值

### 入参

无

### 伪代码

1. 如果满足 `StaticTrees != null`，进入条件分支。
2. 循环处理 `for (int i = 0; i < CellCount; i++)`.
3. 调用 `Dispose(...)`.
4. 调用 `UnsafeUtility.Free(...)`.
5. 更新 `StaticTrees`.
6. 如果满足 `DynamicTrees != null`，进入条件分支。
7. 循环处理 `for (int i = 0; i < CellCount; i++)`.
8. 调用 `Dispose(...)`.
9. 调用 `UnsafeUtility.Free(...)`.
10. 更新 `DynamicTrees`.
11. 更新 `CellCount`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

## GetCellIndex

- 签名:

```csharp
public int GetCellIndex(int worldX_Q16, int worldY_Q16)
```

- 源码位置: [BroadPhase/PerCellBVHArray.cs:137](../BroadPhase/PerCellBVHArray.cs)
- 返回值: `int`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `worldX_Q16` | int | 调用方传入的业务参数。 |
| `worldY_Q16` | int | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `int cx`.
2. 更新 `int cy`.
3. 返回 `cy * GridW + cx`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

## GetCellRange

- 签名:

```csharp
public void GetCellRange(int fatMinX, int fatMinY, int fatMaxX, int fatMaxY, out int minCX, out int maxCX, out int minCY, out int maxCY)
```

- 源码位置: [BroadPhase/PerCellBVHArray.cs:157](../BroadPhase/PerCellBVHArray.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `fatMinX` | int | 调用方传入的业务参数。 |
| `fatMinY` | int | 调用方传入的业务参数。 |
| `fatMaxX` | int | 调用方传入的业务参数。 |
| `fatMaxY` | int | 调用方传入的业务参数。 |
| `minCX` | out int | `out` 参数，方法会在返回前写入结果。 |
| `maxCX` | out int | `out` 参数，方法会在返回前写入结果。 |
| `minCY` | out int | `out` 参数，方法会在返回前写入结果。 |
| `maxCY` | out int | `out` 参数，方法会在返回前写入结果。 |

### 伪代码

1. 更新 `minCX`.
2. 更新 `maxCX`.
3. 更新 `minCY`.
4. 更新 `maxCY`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

## GetTreeForBodyType

- 签名:

```csharp
public CellBVHTree* GetTreeForBodyType(int cellIndex, byte bodyType)
```

- 源码位置: [BroadPhase/PerCellBVHArray.cs:172](../BroadPhase/PerCellBVHArray.cs)
- 返回值: `[CellBVHTree](CellBVHTree.md)*`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `cellIndex` | int | 句柄或标识，用于定位存储记录。 |
| `bodyType` | byte | 调用方传入的业务参数。 |

### 伪代码

1. 返回 `bodyType == (byte)BodyType.Static`.
2. 执行 `? StaticTrees + cellIndex`.
3. 执行 `: DynamicTrees + cellIndex;`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[BodyType](BodyType.md), [CellBVHTree](CellBVHTree.md)

## GetStaticTree

- 签名:

```csharp
public CellBVHTree* GetStaticTree(int cellIndex)
```

- 源码位置: [BroadPhase/PerCellBVHArray.cs:188](../BroadPhase/PerCellBVHArray.cs)
- 返回值: `[CellBVHTree](CellBVHTree.md)*`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `cellIndex` | int | 句柄或标识，用于定位存储记录。 |

### 伪代码

1. 返回 `StaticTrees + cellIndex`.

### 代码注解

- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[CellBVHTree](CellBVHTree.md)

## GetDynamicTree

- 签名:

```csharp
public CellBVHTree* GetDynamicTree(int cellIndex)
```

- 源码位置: [BroadPhase/PerCellBVHArray.cs:197](../BroadPhase/PerCellBVHArray.cs)
- 返回值: `[CellBVHTree](CellBVHTree.md)*`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `cellIndex` | int | 句柄或标识，用于定位存储记录。 |

### 伪代码

1. 返回 `DynamicTrees + cellIndex`.

### 代码注解

- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[CellBVHTree](CellBVHTree.md)

## CellIndexToXY

- 签名:

```csharp
public void CellIndexToXY(int cellIndex, out int cx, out int cy)
```

- 源码位置: [BroadPhase/PerCellBVHArray.cs:206](../BroadPhase/PerCellBVHArray.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `cellIndex` | int | 句柄或标识，用于定位存储记录。 |
| `cx` | out int | `out` 参数，方法会在返回前写入结果。 |
| `cy` | out int | `out` 参数，方法会在返回前写入结果。 |

### 伪代码

1. 更新 `cx`.
2. 更新 `cy`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。

## CellXYToIndex

- 签名:

```csharp
public int CellXYToIndex(int cx, int cy)
```

- 源码位置: [BroadPhase/PerCellBVHArray.cs:216](../BroadPhase/PerCellBVHArray.cs)
- 返回值: `int`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `cx` | int | 调用方传入的业务参数。 |
| `cy` | int | 调用方传入的业务参数。 |

### 伪代码

1. 返回 `cy * GridW + cx`.

### 代码注解

- 返回语句决定调用方能获取的结果或提前结束条件。
