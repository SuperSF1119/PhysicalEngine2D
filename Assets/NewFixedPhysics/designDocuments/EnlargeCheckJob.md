# EnlargeCheckJob

## 开头综述

- 类型: `struct`
- 命名空间: `CustomECS.Physics`
- 说明: Phase R1: Post-Solver FatAABB 包含检测。IJobParallelFor 范围 [0, ChunkEntryCount)。 以 Body Chunk 为主轴, per-Chunk SIMD 4-wide 全槽扫描: Pass 1 — SIMD: WorldAABB + Containment + 条件 FatAABB 写回 Pass 2 — 标量: needsEnlarge slot → [CellTrackerStore](CellTrackerStore.md) 读 cell/proxyKey → per-Cell 请求发射 与 Pre-A [FatAABBComputeJob](FatAABBComputeJob.md) 的差异: 无 Cell diff, 无 ChangedShapes, 仅膨胀 + MoveProxy。 ChunkRefitDirtyFlags 过滤: flag==0 的 Chunk 整体跳过 (预期 60-80% 跳过)。 ★ ChunkRefitDirtyFlags 由 Scatter (#09) / CCD (#10) 设置; 这两步未实现时所有 flag=0, Phase R1 不会产出请求 — 这是正确行为: 无 Solver 位移则无需膨胀。 ★ ForceRefit: overflow retry 时强制跳过 Containment, 与 [FatAABBComputeJob](FatAABBComputeJob.md).ForceUpdateAll 相同模式 — 上轮 R1 已写回新 FatAABB, retry 时 WorldAABB ⊆ newFatAABB 恒 true, 必须强制所有 active shape 重新发射 enlarge 请求以修复丢失的 MoveProxy。 对应文档: Docs/Modules/M02/[BVHRefitSystem](BVHRefitSystem.md).md §5.1 EnlargeCheckJob
- 源码位置:
  - [BroadPhase/BVHRefitJobs.cs:273](../BroadPhase/BVHRefitJobs.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `ChunkEntries` | [RefitChunkEntry](RefitChunkEntry.md)* | 非托管指针字段，需由创建和释放逻辑维护生命周期。 |
| `SlotIndex` | int | per-Chunk 输入数组 [ChunkEntryCount]: 主线程预收集的 (ChunkBuffer, Arch, HWM, GlobalChunkIdx) |
| `Lookup` | [GatherLookup](GatherLookup.md)* | 当前处理的 Companion Slot 索引 (0-3) |
| `DirtyFlags` | int* | ChunkRefitDirtyFlags 指针 (Scatter/CCD 输出, flag==0 跳过) |
| `CellTracker` | [CellTrackerStore](CellTrackerStore.md)* | ChunkRefitDirtyFlags 指针 (Scatter/CCD 输出, flag==0 跳过) |
| `EnlargeBuffer` | [EnlargeRequestBuffer](EnlargeRequestBuffer.md)* | [CellTrackerStore](CellTrackerStore.md) 指针 (Pass 2 读 CellCount + ProxyKeys + CellIndices) |
| `FatMargin_Q16` | int | per-Cell enlarge 请求缓冲 (Pass 2 atomic append) |
| `ForceRefit` | int | FatAABB 膨胀距离 (Q16.16) |
| `MAX_CAP` | int | 强制全量重新检测标志 (0 = 正常, 1 = 强制)。 overflow retry 时设置为 1: 上轮 R1 已将新 FatAABB 写回 [ShapeCold](ShapeCold.md), 重试时 Containment 恒 true (WorldAABB ⊆ newFatAABB), 必须跳过 Containment 使所有 active shape 重新发射 enlarge 请求。 与 [FatAABBComputeJob](FatAABBComputeJob.md).ForceUpdateAll 相同模式。 |

### 方法参数总览

| 方法 | 参数 | 类型 | 注解 |
|---|---|---|---|
| [Execute](#execute) | `entryIndex` | int | 句柄或标识，用于定位存储记录。 |
| [MulQ16](#mulq16) | `a` | int4 | 调用方传入的业务参数。 |
| [MulQ16](#mulq16) | `b` | int4 | 调用方传入的业务参数。 |
| [LoadMask4](#loadmask4) | `mask` | ulong* | 调用方传入的业务参数。 |
| [LoadMask4](#loadmask4) | `row` | int | 调用方传入的业务参数。 |
| [QuantizeLoad4](#quantizeload4) | `col` | long* | 调用方传入的业务参数。 |
| [QuantizeLoad4](#quantizeload4) | `row` | int | 调用方传入的业务参数。 |
| [QuantizeLoad4](#quantizeload4) | `hwm` | int | 调用方传入的业务参数。 |
| [LoadLocalAABB4](#loadlocalaabb4) | `bpArr` | [ShapeBP](ShapeBP.md)* | 调用方传入的业务参数。 |
| [LoadLocalAABB4](#loadlocalaabb4) | `row` | int | 调用方传入的业务参数。 |
| [LoadLocalAABB4](#loadlocalaabb4) | `hwm` | int | 调用方传入的业务参数。 |
| [LoadLocalAABB4](#loadlocalaabb4) | `minX` | int4 | `out` 参数，方法会在返回前写入结果。 |
| [LoadLocalAABB4](#loadlocalaabb4) | `minY` | int4 | `out` 参数，方法会在返回前写入结果。 |
| [LoadLocalAABB4](#loadlocalaabb4) | `maxX` | int4 | `out` 参数，方法会在返回前写入结果。 |
| [LoadLocalAABB4](#loadlocalaabb4) | `maxY` | int4 | `out` 参数，方法会在返回前写入结果。 |
| [LoadOldFatAABB4](#loadoldfataabb4) | `coldArr` | [ShapeCold](ShapeCold.md)* | 调用方传入的业务参数。 |
| [LoadOldFatAABB4](#loadoldfataabb4) | `row` | int | 调用方传入的业务参数。 |
| [LoadOldFatAABB4](#loadoldfataabb4) | `hwm` | int | 调用方传入的业务参数。 |
| [LoadOldFatAABB4](#loadoldfataabb4) | `minX` | int4 | `out` 参数，方法会在返回前写入结果。 |
| [LoadOldFatAABB4](#loadoldfataabb4) | `minY` | int4 | `out` 参数，方法会在返回前写入结果。 |
| [LoadOldFatAABB4](#loadoldfataabb4) | `maxX` | int4 | `out` 参数，方法会在返回前写入结果。 |
| [LoadOldFatAABB4](#loadoldfataabb4) | `maxY` | int4 | `out` 参数，方法会在返回前写入结果。 |
| [WriteBackFatAABB4](#writebackfataabb4) | `coldArr` | [ShapeCold](ShapeCold.md)* | 调用方传入的业务参数。 |
| [WriteBackFatAABB4](#writebackfataabb4) | `row` | int | 调用方传入的业务参数。 |
| [WriteBackFatAABB4](#writebackfataabb4) | `hwm` | int | 调用方传入的业务参数。 |
| [WriteBackFatAABB4](#writebackfataabb4) | `minX` | int4 | 数量、容量或边界参数。 |
| [WriteBackFatAABB4](#writebackfataabb4) | `minY` | int4 | 数量、容量或边界参数。 |
| [WriteBackFatAABB4](#writebackfataabb4) | `maxX` | int4 | 数量、容量或边界参数。 |
| [WriteBackFatAABB4](#writebackfataabb4) | `maxY` | int4 | 数量、容量或边界参数。 |

### 内部引用

[BVHRefitSystem](BVHRefitSystem.md), [CellTrackerStore](CellTrackerStore.md), [EnlargeRequestBuffer](EnlargeRequestBuffer.md), [FatAABBComputeJob](FatAABBComputeJob.md), [GatherLookup](GatherLookup.md), [RefitChunkEntry](RefitChunkEntry.md), [ShapeBP](ShapeBP.md), [ShapeCold](ShapeCold.md)

## Execute

Chunk 最大容量 (stackalloc 上限)

- 签名:

```csharp
public void Execute(int entryIndex)
```

- 源码位置: [BroadPhase/BVHRefitJobs.cs:306](../BroadPhase/BVHRefitJobs.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `entryIndex` | int | 句柄或标识，用于定位存储记录。 |

### 伪代码

1. 更新 `ref var entry`.
2. 如果满足 `DirtyFlags[entry.GlobalChunkIndex] == 0`，进入条件分支。
3. 更新 `Archetype* arch`.
4. 更新 `byte* chunkBuf`.
5. 更新 `int hwm`.
6. 如果满足 `hwm <= 0`，进入条件分支。
7. 更新 `int hwm4`.
8. 更新 `int aliveMaskBytes`.
9. 更新 `int xfLocalIdx`.
10. 更新 `int xfFieldStart`.
11. 更新 `long* colPosX`.
12. 更新 `long* colPosY`.
13. 更新 `long* colRotC`.
14. 更新 `long* colRotS`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[CellTrackerStore](CellTrackerStore.md), [PhysTransform](PhysTransform.md), [ShapeBP](ShapeBP.md), [ShapeCold](ShapeCold.md)

## MulQ16

- 签名:

```csharp
static int4 MulQ16(int4 a, int4 b)
```

- 源码位置: [BroadPhase/BVHRefitJobs.cs:449](../BroadPhase/BVHRefitJobs.cs)
- 返回值: `int4`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `a` | int4 | 调用方传入的业务参数。 |
| `b` | int4 | 调用方传入的业务参数。 |

### 伪代码

1. 返回 `new int4(`.
2. 执行 `(int)(((long)a.x * b.x) >> 16),`.
3. 执行 `(int)(((long)a.y * b.y) >> 16),`.
4. 执行 `(int)(((long)a.z * b.z) >> 16),`.
5. 执行 `(int)(((long)a.w * b.w) >> 16));`.

### 代码注解

- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

## LoadMask4

- 签名:

```csharp
static bool4 LoadMask4(ulong* mask, int row)
```

- 源码位置: [BroadPhase/BVHRefitJobs.cs:464](../BroadPhase/BVHRefitJobs.cs)
- 返回值: `bool4`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `mask` | ulong* | 调用方传入的业务参数。 |
| `row` | int | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `int word`.
2. 更新 `int bit`.
3. 更新 `ulong w`.
4. 返回 `new bool4(`.
5. 更新 `((w >> bit) & 1) !`.
6. 更新 `((w >> (bit + 1)) & 1) !`.
7. 更新 `((w >> (bit + 2)) & 1) !`.
8. 更新 `((w >> (bit + 3)) & 1) !`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

## QuantizeLoad4

- 签名:

```csharp
static int4 QuantizeLoad4(long* col, int row, int hwm)
```

- 源码位置: [BroadPhase/BVHRefitJobs.cs:478](../BroadPhase/BVHRefitJobs.cs)
- 返回值: `int4`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `col` | long* | 调用方传入的业务参数。 |
| `row` | int | 调用方传入的业务参数。 |
| `hwm` | int | 调用方传入的业务参数。 |

### 伪代码

1. 返回 `new int4(`.
2. 执行 `row + 0 < hwm ? (int)(col[row + 0] >> 16) : 0,`.
3. 执行 `row + 1 < hwm ? (int)(col[row + 1] >> 16) : 0,`.
4. 执行 `row + 2 < hwm ? (int)(col[row + 2] >> 16) : 0,`.
5. 执行 `row + 3 < hwm ? (int)(col[row + 3] >> 16) : 0);`.

### 代码注解

- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

## LoadLocalAABB4

- 签名:

```csharp
static void LoadLocalAABB4(ShapeBP* bpArr, int row, int hwm, out int4 minX, out int4 minY, out int4 maxX, out int4 maxY)
```

- 源码位置: [BroadPhase/BVHRefitJobs.cs:489](../BroadPhase/BVHRefitJobs.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `bpArr` | [ShapeBP](ShapeBP.md)* | 调用方传入的业务参数。 |
| `row` | int | 调用方传入的业务参数。 |
| `hwm` | int | 调用方传入的业务参数。 |
| `minX` | out int4 | `out` 参数，方法会在返回前写入结果。 |
| `minY` | out int4 | `out` 参数，方法会在返回前写入结果。 |
| `maxX` | out int4 | `out` 参数，方法会在返回前写入结果。 |
| `maxY` | out int4 | `out` 参数，方法会在返回前写入结果。 |

### 伪代码

1. 更新 `minX`.
2. 循环处理 `for (int i = 0; i < 4 && row + i < hwm; i++)`.
3. 更新 `ref var bp`.
4. 更新 `minX[i]`.
5. 更新 `maxX[i]`.

### 代码注解

- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[ShapeBP](ShapeBP.md)

## LoadOldFatAABB4

- 签名:

```csharp
static void LoadOldFatAABB4(ShapeCold* coldArr, int row, int hwm, out int4 minX, out int4 minY, out int4 maxX, out int4 maxY)
```

- 源码位置: [BroadPhase/BVHRefitJobs.cs:503](../BroadPhase/BVHRefitJobs.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `coldArr` | [ShapeCold](ShapeCold.md)* | 调用方传入的业务参数。 |
| `row` | int | 调用方传入的业务参数。 |
| `hwm` | int | 调用方传入的业务参数。 |
| `minX` | out int4 | `out` 参数，方法会在返回前写入结果。 |
| `minY` | out int4 | `out` 参数，方法会在返回前写入结果。 |
| `maxX` | out int4 | `out` 参数，方法会在返回前写入结果。 |
| `maxY` | out int4 | `out` 参数，方法会在返回前写入结果。 |

### 伪代码

1. 更新 `minX`.
2. 循环处理 `for (int i = 0; i < 4 && row + i < hwm; i++)`.
3. 更新 `ref var cold`.
4. 更新 `minX[i]`.
5. 更新 `maxX[i]`.

### 代码注解

- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[ShapeCold](ShapeCold.md)

## WriteBackFatAABB4

- 签名:

```csharp
static void WriteBackFatAABB4(ShapeCold* coldArr, int row, int hwm, int4 minX, int4 minY, int4 maxX, int4 maxY)
```

- 源码位置: [BroadPhase/BVHRefitJobs.cs:517](../BroadPhase/BVHRefitJobs.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `coldArr` | [ShapeCold](ShapeCold.md)* | 调用方传入的业务参数。 |
| `row` | int | 调用方传入的业务参数。 |
| `hwm` | int | 调用方传入的业务参数。 |
| `minX` | int4 | 数量、容量或边界参数。 |
| `minY` | int4 | 数量、容量或边界参数。 |
| `maxX` | int4 | 数量、容量或边界参数。 |
| `maxY` | int4 | 数量、容量或边界参数。 |

### 伪代码

1. 循环处理 `for (int i = 0; i < 4 && row + i < hwm; i++)`.
2. 更新 `coldArr[row + i].FatMinX`.
3. 更新 `coldArr[row + i].FatMaxX`.

### 代码注解

- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[ShapeCold](ShapeCold.md)
