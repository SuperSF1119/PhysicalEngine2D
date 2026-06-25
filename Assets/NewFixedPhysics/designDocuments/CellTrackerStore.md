# CellTrackerStore

## 开头综述

- 类型: `struct`
- 命名空间: `CustomECS.Physics`
- 说明: per-Shape Cell 跟踪存储容器。 FreeList 模式 SideStoreBlock 管理全部 CellTracker 记录。 每个 Shape 通过 [ShapeCold](ShapeCold.md).CellTrackerId 引用此存储。 FatAABB 跨 Cell 时, 一个 Shape 最多在 MaxCellSpan(4) 个 Cell 中各持有独立 BVH proxy。 Pre-A 读 ProxyKeys 生成 move/create/destroy 请求; Phase A 写回新 ProxyKey; Post-A 更新 CellCount 并清理已 destroy 的 slot。 对应文档: Docs/Modules/Infrastructure/CellTrackerStore.md
- 源码位置:
  - [BroadPhase/CellTrackerStore.cs:78](../BroadPhase/CellTrackerStore.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `MaxCellSpan` | int | 数据成员，供类型方法读取或更新。 |
| `InvalidProxyKey` | int | 最大 Cell 跨度 (2D: FatAABB 最多覆盖 2×2 = 4 个 Cell)。 ProxyKeys 字段元素大小 = MaxCellSpan × sizeof(int) = 16B。 |
| `Block` | SideStoreBlock | 无效 ProxyKey 哨兵值。表示该 slot 无 BVH proxy。 |

### 方法参数总览

| 方法 | 参数 | 类型 | 注解 |
|---|---|---|---|
| [Create](#create) | `allocator` | ChunkAllocator* | 调用方传入的业务参数。 |
| [Create](#create) | `schema` | SideStoreSchema* | 调用方传入的业务参数。 |
| [Create](#create) | `initialCapacity` | int | 数量、容量或边界参数。 |
| [Dispose](#dispose) | 无 | 无 | 无 |
| [Allocate](#allocate) | 无 | 无 | 无 |
| [Free](#free) | `cellTrackerId` | int | 句柄或标识，用于定位存储记录。 |
| [GetProxyKeys](#getproxykeys) | `cellTrackerId` | int | 句柄或标识，用于定位存储记录。 |
| [SetProxyKey](#setproxykey) | `cellTrackerId` | int | 句柄或标识，用于定位存储记录。 |
| [SetProxyKey](#setproxykey) | `slot` | int | 调用方传入的业务参数。 |
| [SetProxyKey](#setproxykey) | `proxyKey` | int | 调用方传入的业务参数。 |
| [ClearProxyKey](#clearproxykey) | `cellTrackerId` | int | 句柄或标识，用于定位存储记录。 |
| [ClearProxyKey](#clearproxykey) | `slot` | int | 调用方传入的业务参数。 |
| [GetCellIndices](#getcellindices) | `cellTrackerId` | int | 句柄或标识，用于定位存储记录。 |
| [SetCellIndex](#setcellindex) | `cellTrackerId` | int | 句柄或标识，用于定位存储记录。 |
| [SetCellIndex](#setcellindex) | `slot` | int | 调用方传入的业务参数。 |
| [SetCellIndex](#setcellindex) | `cellIndex` | int | 句柄或标识，用于定位存储记录。 |
| [ClearSlot](#clearslot) | `cellTrackerId` | int | 句柄或标识，用于定位存储记录。 |
| [ClearSlot](#clearslot) | `slot` | int | 调用方传入的业务参数。 |
| [GetCellCount](#getcellcount) | `cellTrackerId` | int | 句柄或标识，用于定位存储记录。 |
| [SetCellCount](#setcellcount) | `cellTrackerId` | int | 句柄或标识，用于定位存储记录。 |
| [SetCellCount](#setcellcount) | `count` | byte | 数量、容量或边界参数。 |
| [GetTreeType](#gettreetype) | `cellTrackerId` | int | 句柄或标识，用于定位存储记录。 |
| [SetTreeType](#settreetype) | `cellTrackerId` | int | 句柄或标识，用于定位存储记录。 |
| [SetTreeType](#settreetype) | `treeType` | byte | 调用方传入的业务参数。 |
| [EnsureCapacity](#ensurecapacity) | `requiredCapacity` | int | 数量、容量或边界参数。 |

### 内部引用

[ShapeCold](ShapeCold.md)

## Create

CellTracker SoA 数据块 (FreeList 模式)。 功能: 管理全部 Shape 的 BVH proxy 跟踪记录。

- 签名:

```csharp
public static CellTrackerStore Create(ChunkAllocator* allocator, SideStoreSchema* schema, int initialCapacity)
```

- 源码位置: [BroadPhase/CellTrackerStore.cs:95](../BroadPhase/CellTrackerStore.cs)
- 返回值: `[CellTrackerStore](CellTrackerStore.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `allocator` | ChunkAllocator* | 调用方传入的业务参数。 |
| `schema` | SideStoreSchema* | 调用方传入的业务参数。 |
| `initialCapacity` | int | 数量、容量或边界参数。 |

### 伪代码

1. 更新 `var store`.
2. 更新 `Block`.
3. 更新 `int* proxyKeys`.
4. 更新 `int* cellIndices`.
5. 循环处理 `for (int i = 0; i < initialCapacity * MaxCellSpan; i++)`.
6. 更新 `proxyKeys[i]`.
7. 更新 `cellIndices[i]`.
8. 返回 `store`.

### 代码注解

- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[CellTrackerFields](CellTrackerFields.md)

## Dispose

- 签名:

```csharp
public void Dispose()
```

- 源码位置: [BroadPhase/CellTrackerStore.cs:126](../BroadPhase/CellTrackerStore.cs)
- 返回值: 无返回值

### 入参

无

### 伪代码

1. 调用 `Block.Dispose(...)`.

### 代码注解

- 该语句依赖其他方法或子系统完成实际工作。

## Allocate

- 签名:

```csharp
public int Allocate()
```

- 源码位置: [BroadPhase/CellTrackerStore.cs:135](../BroadPhase/CellTrackerStore.cs)
- 返回值: `int`

### 入参

无

### 伪代码

1. 更新 `int id`.
2. 更新 `Block.GetArray<byte>(CellTrackerFields.CellCounts)[id]`.
3. 更新 `Block.GetArray<byte>(CellTrackerFields.TreeTypes)[id]`.
4. 更新 `int* keys`.
5. 更新 `int* cells`.
6. 更新 `keys[0]`.
7. 更新 `keys[2]`.
8. 更新 `cells[0]`.
9. 返回 `id`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[CellTrackerFields](CellTrackerFields.md)

## Free

- 签名:

```csharp
public void Free(int cellTrackerId)
```

- 源码位置: [BroadPhase/CellTrackerStore.cs:162](../BroadPhase/CellTrackerStore.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `cellTrackerId` | int | 句柄或标识，用于定位存储记录。 |

### 伪代码

1. 调用 `Block.Free(...)`.

### 代码注解

- 该语句依赖其他方法或子系统完成实际工作。

## GetProxyKeys

- 签名:

```csharp
public int* GetProxyKeys(int cellTrackerId)
```

- 源码位置: [BroadPhase/CellTrackerStore.cs:174](../BroadPhase/CellTrackerStore.cs)
- 返回值: `int*`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `cellTrackerId` | int | 句柄或标识，用于定位存储记录。 |

### 伪代码

1. 返回 `(int*)Block.GetArrayRaw(CellTrackerFields.ProxyKeys) + cellTrackerId * MaxCellSpan`.

### 代码注解

- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[CellTrackerFields](CellTrackerFields.md)

## SetProxyKey

- 签名:

```csharp
public void SetProxyKey(int cellTrackerId, int slot, int proxyKey)
```

- 源码位置: [BroadPhase/CellTrackerStore.cs:191](../BroadPhase/CellTrackerStore.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `cellTrackerId` | int | 句柄或标识，用于定位存储记录。 |
| `slot` | int | 调用方传入的业务参数。 |
| `proxyKey` | int | 调用方传入的业务参数。 |

### 伪代码

1. 调用 `Block.GetArrayRaw(...)`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[CellTrackerFields](CellTrackerFields.md)

## ClearProxyKey

- 签名:

```csharp
public void ClearProxyKey(int cellTrackerId, int slot)
```

- 源码位置: [BroadPhase/CellTrackerStore.cs:206](../BroadPhase/CellTrackerStore.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `cellTrackerId` | int | 句柄或标识，用于定位存储记录。 |
| `slot` | int | 调用方传入的业务参数。 |

### 伪代码

1. 调用 `SetProxyKey(...)`.

### 代码注解

- 该语句依赖其他方法或子系统完成实际工作。

## GetCellIndices

- 签名:

```csharp
public int* GetCellIndices(int cellTrackerId)
```

- 源码位置: [BroadPhase/CellTrackerStore.cs:218](../BroadPhase/CellTrackerStore.cs)
- 返回值: `int*`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `cellTrackerId` | int | 句柄或标识，用于定位存储记录。 |

### 伪代码

1. 返回 `(int*)Block.GetArrayRaw(CellTrackerFields.CellIndices) + cellTrackerId * MaxCellSpan`.

### 代码注解

- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[CellTrackerFields](CellTrackerFields.md)

## SetCellIndex

- 签名:

```csharp
public void SetCellIndex(int cellTrackerId, int slot, int cellIndex)
```

- 源码位置: [BroadPhase/CellTrackerStore.cs:235](../BroadPhase/CellTrackerStore.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `cellTrackerId` | int | 句柄或标识，用于定位存储记录。 |
| `slot` | int | 调用方传入的业务参数。 |
| `cellIndex` | int | 句柄或标识，用于定位存储记录。 |

### 伪代码

1. 调用 `Block.GetArrayRaw(...)`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[CellTrackerFields](CellTrackerFields.md)

## ClearSlot

- 签名:

```csharp
public void ClearSlot(int cellTrackerId, int slot)
```

- 源码位置: [BroadPhase/CellTrackerStore.cs:249](../BroadPhase/CellTrackerStore.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `cellTrackerId` | int | 句柄或标识，用于定位存储记录。 |
| `slot` | int | 调用方传入的业务参数。 |

### 伪代码

1. 调用 `SetProxyKey(...)`.
2. 调用 `SetCellIndex(...)`.

### 代码注解

- 该语句依赖其他方法或子系统完成实际工作。

## GetCellCount

- 签名:

```csharp
public int GetCellCount(int cellTrackerId)
```

- 源码位置: [BroadPhase/CellTrackerStore.cs:262](../BroadPhase/CellTrackerStore.cs)
- 返回值: `int`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `cellTrackerId` | int | 句柄或标识，用于定位存储记录。 |

### 伪代码

1. 返回 `Block.GetArray<byte>(CellTrackerFields.CellCounts)[cellTrackerId]`.

### 代码注解

- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[CellTrackerFields](CellTrackerFields.md)

## SetCellCount

- 签名:

```csharp
public void SetCellCount(int cellTrackerId, byte count)
```

- 源码位置: [BroadPhase/CellTrackerStore.cs:278](../BroadPhase/CellTrackerStore.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `cellTrackerId` | int | 句柄或标识，用于定位存储记录。 |
| `count` | byte | 数量、容量或边界参数。 |

### 伪代码

1. 更新 `Block.GetArray<byte>(CellTrackerFields.CellCounts)[cellTrackerId]`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[CellTrackerFields](CellTrackerFields.md)

## GetTreeType

- 签名:

```csharp
public byte GetTreeType(int cellTrackerId)
```

- 源码位置: [BroadPhase/CellTrackerStore.cs:290](../BroadPhase/CellTrackerStore.cs)
- 返回值: `byte`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `cellTrackerId` | int | 句柄或标识，用于定位存储记录。 |

### 伪代码

1. 返回 `Block.GetArray<byte>(CellTrackerFields.TreeTypes)[cellTrackerId]`.

### 代码注解

- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[CellTrackerFields](CellTrackerFields.md)

## SetTreeType

- 签名:

```csharp
public void SetTreeType(int cellTrackerId, byte treeType)
```

- 源码位置: [BroadPhase/CellTrackerStore.cs:305](../BroadPhase/CellTrackerStore.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `cellTrackerId` | int | 句柄或标识，用于定位存储记录。 |
| `treeType` | byte | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `Block.GetArray<byte>(CellTrackerFields.TreeTypes)[cellTrackerId]`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[CellTrackerFields](CellTrackerFields.md)

## EnsureCapacity

- 签名:

```csharp
public void EnsureCapacity(int requiredCapacity)
```

- 源码位置: [BroadPhase/CellTrackerStore.cs:316](../BroadPhase/CellTrackerStore.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `requiredCapacity` | int | 数量、容量或边界参数。 |

### 伪代码

1. 调用 `Block.EnsureCapacity(...)`.

### 代码注解

- 该语句依赖其他方法或子系统完成实际工作。
