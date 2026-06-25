# NarrowPhasePerCellJob

## 开头综述

- 类型: `struct`
- 命名空间: `CustomECS.Physics`
- 说明: NarrowPhase per-Cell 碰撞检测 Job。IJobParallelFor 范围 [0, CellCount)。 所有 Shape 数据从 [CellNarrowBuffer](CellNarrowBuffer.md) 读取 (L1 驻留, ~6-8KB/Cell, 无需访问全局 Store)。 DD/DS 段各自以 4 对为步长批处理: SIMD 过滤 → 分类 → 分型碰撞 → 材质混合。 CC 对 → CollideCirclesBatch4 ([FPW4](FPW4.md)/[FVec2W4](FVec2W4.md) SIMD), 其他 → ProcessPairScalar (标量 CollideFromBuffer)。 对应文档: Docs/Modules/M02/NarrowPhaseJob.md
- 源码位置:
  - [NarrowPhase/NarrowPhasePerCellJob.cs:30](../NarrowPhase/NarrowPhasePerCellJob.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `CellBuffers` | [CellNarrowBuffer](CellNarrowBuffer.md)* | 非托管指针字段，需由创建和释放逻辑维护生命周期。 |
| `MaxGeoSize` | int | 所有 Cell 的 NarrowPhaseBuffer 数组 [CellCount] |
| `DispatchTable` | [CollideDispatchTable](CollideDispatchTable.md)* | Geometry Blob 最大尺寸 (用于偏移计算, 全 Archetype 统一) |
| `CustomFilterCallback` | FunctionPointer<CustomFilterDelegate> | 碰撞分发表 (Burst FunctionPointer, CollideFromBuffer 需要) |
| `EntityStore` | EntityStore* | 用户自定义碰撞过滤回调 (M04)。IsCreated==false 表示未注册 (跳过)。 功能: [FixedFilter](FixedFilter.md) Bits 通过后额外调用, 返回 false 跳过碰撞对。 |
| `Archetypes` | Archetype* | EntityStore 指针 (M04 CustomFilter: 构造 [ShapeHandle](ShapeHandle.md) 需 Revision 查询)。 |
| `WorldIndex` | byte | Archetype 数组指针 (M04 CustomFilter: companion chunk → [ShapeCold](ShapeCold.md).Revision)。 |
| `CellContactOutputs` | [CellContactOutput](CellContactOutput.md)* | 物理世界索引 (M04 CustomFilter: [ShapeHandle](ShapeHandle.md).WorldIndex 字段)。 |
| `CellSensorOutputs` | [CellSensorOutput](CellSensorOutput.md)* | per-Cell 碰撞候选输出 [CellCount] |
| `CompletionTrace` | [PhysicsJobCompletionTraceBuffer](PhysicsJobCompletionTraceBuffer.md)* | per-Cell Sensor 重叠输出 [CellCount] |
| `_threadIndex` | #pragma warning disable 0649 [NativeSetThreadIndex] int | 实例状态字段，由类内部方法读写。 |
| `SENSOR_FLAG` | #pragma warning restore 0649 byte | 数据成员，供类型方法读取或更新。 |

### 方法参数总览

| 方法 | 参数 | 类型 | 注解 |
|---|---|---|---|
| [Execute](#execute) | `cellIndex` | int | 句柄或标识，用于定位存储记录。 |
| [RecordCompletionTrace](#recordcompletiontrace) | `cellIndex` | int | 句柄或标识，用于定位存储记录。 |
| [RecordCompletionTrace](#recordcompletiontrace) | `pairCount` | int | 数量、容量或边界参数。 |
| [RecordCompletionTrace](#recordcompletiontrace) | `contactOutput` | [CellContactOutput](CellContactOutput.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [RecordCompletionTrace](#recordcompletiontrace) | `sensorOutput` | [CellSensorOutput](CellSensorOutput.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [ProcessSegmentBatch4](#processsegmentbatch4) | `buf` | [CellNarrowBuffer](CellNarrowBuffer.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [ProcessSegmentBatch4](#processsegmentbatch4) | `contactOutput` | [CellContactOutput](CellContactOutput.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [ProcessSegmentBatch4](#processsegmentbatch4) | `sensorOutput` | [CellSensorOutput](CellSensorOutput.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [ProcessSegmentBatch4](#processsegmentbatch4) | `pairA` | ushort* | 调用方传入的业务参数。 |
| [ProcessSegmentBatch4](#processsegmentbatch4) | `pairB` | ushort* | 调用方传入的业务参数。 |
| [ProcessSegmentBatch4](#processsegmentbatch4) | `pairCount` | int | 数量、容量或边界参数。 |
| [ProcessSegmentBatch4](#processsegmentbatch4) | `pairType` | byte | 调用方传入的业务参数。 |
| [ApplyCustomFilter](#applycustomfilter) | `buf` | [CellNarrowBuffer](CellNarrowBuffer.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [ApplyCustomFilter](#applycustomfilter) | `idxA` | int4 | 调用方传入的业务参数。 |
| [ApplyCustomFilter](#applycustomfilter) | `idxB` | int4 | 调用方传入的业务参数。 |
| [ApplyCustomFilter](#applycustomfilter) | `passFilter` | bool4 | 调用方传入的业务参数。 |
| [ShouldCollideFullBatch4](#shouldcollidefullbatch4) | `buf` | [CellNarrowBuffer](CellNarrowBuffer.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [ShouldCollideFullBatch4](#shouldcollidefullbatch4) | `idxA` | int4 | 调用方传入的业务参数。 |
| [ShouldCollideFullBatch4](#shouldcollidefullbatch4) | `idxB` | int4 | 调用方传入的业务参数。 |
| [ShouldCollideFullBatch4](#shouldcollidefullbatch4) | `alive` | bool4 | 调用方传入的业务参数。 |
| [ClassifySensor4](#classifysensor4) | `buf` | [CellNarrowBuffer](CellNarrowBuffer.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [ClassifySensor4](#classifysensor4) | `idxA` | int4 | 调用方传入的业务参数。 |
| [ClassifySensor4](#classifysensor4) | `idxB` | int4 | 调用方传入的业务参数。 |
| [ClassifySensor4](#classifysensor4) | `mask` | bool4 | 调用方传入的业务参数。 |
| [ProcessPairScalar](#processpairscalar) | `buf` | [CellNarrowBuffer](CellNarrowBuffer.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [ProcessPairScalar](#processpairscalar) | `contactOutput` | [CellContactOutput](CellContactOutput.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [ProcessPairScalar](#processpairscalar) | `a` | int | 调用方传入的业务参数。 |
| [ProcessPairScalar](#processpairscalar) | `b` | int | 调用方传入的业务参数。 |
| [ProcessPairScalar](#processpairscalar) | `typeA` | byte | 调用方传入的业务参数。 |
| [ProcessPairScalar](#processpairscalar) | `typeB` | byte | 调用方传入的业务参数。 |
| [ProcessPairScalar](#processpairscalar) | `pairType` | byte | 调用方传入的业务参数。 |
| [ProcessSensorBatch4](#processsensorbatch4) | `buf` | [CellNarrowBuffer](CellNarrowBuffer.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [ProcessSensorBatch4](#processsensorbatch4) | `sensorOutput` | [CellSensorOutput](CellSensorOutput.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [ProcessSensorBatch4](#processsensorbatch4) | `idxA` | int4 | 调用方传入的业务参数。 |
| [ProcessSensorBatch4](#processsensorbatch4) | `idxB` | int4 | 调用方传入的业务参数。 |
| [ProcessSensorBatch4](#processsensorbatch4) | `typeA` | int4 | 调用方传入的业务参数。 |
| [ProcessSensorBatch4](#processsensorbatch4) | `typeB` | int4 | 调用方传入的业务参数。 |
| [ProcessSensorBatch4](#processsensorbatch4) | `mask` | bool4 | 调用方传入的业务参数。 |

### 内部引用

[CellContactOutput](CellContactOutput.md), [CellNarrowBuffer](CellNarrowBuffer.md), [CellSensorOutput](CellSensorOutput.md), [CollideDispatchTable](CollideDispatchTable.md), [FPW4](FPW4.md), [FVec2W4](FVec2W4.md), [FixedFilter](FixedFilter.md), [PhysicsJobCompletionTraceBuffer](PhysicsJobCompletionTraceBuffer.md), [ShapeCold](ShapeCold.md), [ShapeHandle](ShapeHandle.md)

## Execute

Sensor 标志位常量 (ShapeFlags 中的 bit 位置)

- 签名:

```csharp
public void Execute(int cellIndex)
```

- 源码位置: [NarrowPhase/NarrowPhasePerCellJob.cs:79](../NarrowPhase/NarrowPhasePerCellJob.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `cellIndex` | int | 句柄或标识，用于定位存储记录。 |

### 伪代码

1. 更新 `ref var buf`.
2. 更新 `int pairCount`.
3. 更新 `ref var contactOutput`.
4. 更新 `ref var sensorOutput`.
5. 更新 `contactOutput.Count`.
6. 更新 `sensorOutput.Count`.
7. 如果满足 `pairCount > 0`，进入条件分支。
8. 调用 `ProcessSegmentBatch4(...)`.
9. 执行 `buf.DDPairA, buf.DDPairB, buf.DDPairCount, PairType.DD);`.
10. 调用 `ProcessSegmentBatch4(...)`.
11. 执行 `buf.DSPairA, buf.DSPairB, buf.DSPairCount, PairType.DS);`.
12. 调用 `RecordCompletionTrace(...)`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[PairType](PairType.md)

## RecordCompletionTrace

- 签名:

```csharp
void RecordCompletionTrace( int cellIndex, int pairCount, ref CellContactOutput contactOutput, ref CellSensorOutput sensorOutput)
```

- 源码位置: [NarrowPhase/NarrowPhasePerCellJob.cs:110](../NarrowPhase/NarrowPhasePerCellJob.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `cellIndex` | int | 句柄或标识，用于定位存储记录。 |
| `pairCount` | int | 数量、容量或边界参数。 |
| `contactOutput` | ref [CellContactOutput](CellContactOutput.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| `sensorOutput` | ref [CellSensorOutput](CellSensorOutput.md) | `ref` 参数，方法会直接读写调用方传入的值。 |

### 伪代码

1. 调用 `PhysicsJobCompletionTrace.Record(...)`.
2. 执行 `CompletionTrace,`.
3. 执行 `PhysicsJobCompletionTracePhase.NarrowPhasePerCell,`.
4. 执行 `_threadIndex,`.
5. 执行 `cellIndex,`.
6. 执行 `pairCount,`.
7. 执行 `contactOutput.Count,`.
8. 执行 `sensorOutput.Count,`.
9. 执行 `0,`.
10. 执行 `contactOutput.OverflowFlag || sensorOutput.OverflowFlag ? 1 : 0,`.
11. 执行 `0);`.

### 代码注解

- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[CellContactOutput](CellContactOutput.md), [CellSensorOutput](CellSensorOutput.md), [PhysicsJobCompletionTrace](PhysicsJobCompletionTrace.md), [PhysicsJobCompletionTracePhase](PhysicsJobCompletionTracePhase.md)

## ProcessSegmentBatch4

- 签名:

```csharp
void ProcessSegmentBatch4( ref CellNarrowBuffer buf, ref CellContactOutput contactOutput, ref CellSensorOutput sensorOutput, ushort* pairA, ushort* pairB, int pairCount, byte pairType)
```

- 源码位置: [NarrowPhase/NarrowPhasePerCellJob.cs:130](../NarrowPhase/NarrowPhasePerCellJob.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `buf` | ref [CellNarrowBuffer](CellNarrowBuffer.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| `contactOutput` | ref [CellContactOutput](CellContactOutput.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| `sensorOutput` | ref [CellSensorOutput](CellSensorOutput.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| `pairA` | ushort* | 调用方传入的业务参数。 |
| `pairB` | ushort* | 调用方传入的业务参数。 |
| `pairCount` | int | 数量、容量或边界参数。 |
| `pairType` | byte | 调用方传入的业务参数。 |

### 伪代码

1. 循环处理 `for (int p = 0; p < pairCount; p += 4)`.
2. 更新 `int batchSize`.
3. 更新 `bool4 alive`.
4. 更新 `batchSize >`.
5. 更新 `int4 idxA`.
6. 更新 `int4 idxB`.
7. 更新 `bool4 passFilter`.
8. 如果满足 `!math.any(passFilter)`，进入条件分支。
9. 如果满足 `CustomFilterCallback.IsCreated`，进入条件分支。
10. 更新 `passFilter`.
11. 如果满足 `!math.any(passFilter)`，进入条件分支。
12. 更新 `bool4 isSensor`.
13. 更新 `int4 typeA`.
14. 更新 `int4 typeB`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[CellContactOutput](CellContactOutput.md), [CellNarrowBuffer](CellNarrowBuffer.md), [CellSensorOutput](CellSensorOutput.md), [Circle](Circle.md), [FixedFilter](FixedFilter.md), [ManifoldBatch](ManifoldBatch.md), [ShapeType](ShapeType.md), [SimdGatherHelpers](SimdGatherHelpers.md)

## ApplyCustomFilter

- 签名:

```csharp
bool4 ApplyCustomFilter(ref CellNarrowBuffer buf, int4 idxA, int4 idxB, bool4 passFilter)
```

- 源码位置: [NarrowPhase/NarrowPhasePerCellJob.cs:198](../NarrowPhase/NarrowPhasePerCellJob.cs)
- 返回值: `bool4`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `buf` | ref [CellNarrowBuffer](CellNarrowBuffer.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| `idxA` | int4 | 调用方传入的业务参数。 |
| `idxB` | int4 | 调用方传入的业务参数。 |
| `passFilter` | bool4 | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `bool4 result`.
2. 循环处理 `for (int i = 0; i < 4; i++)`.
3. 如果满足 `!passFilter[i]`，进入条件分支。
4. 更新 `int packedA`.
5. 更新 `int packedB`.
6. 更新 `ShapeHandle handleA`.
7. 执行 `packedA, WorldIndex, EntityStore, Archetypes);`.
8. 更新 `ShapeHandle handleB`.
9. 执行 `packedB, WorldIndex, EntityStore, Archetypes);`.
10. 如果满足 `!CustomFilterCallback.Invoke(&handleA, &handleB)`，进入条件分支。
11. 更新 `result[i]`.
12. 返回 `result`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[CellNarrowBuffer](CellNarrowBuffer.md), [EventCollectionSystem](EventCollectionSystem.md), [ShapeHandle](ShapeHandle.md)

## ShouldCollideFullBatch4

- 签名:

```csharp
static bool4 ShouldCollideFullBatch4( ref CellNarrowBuffer buf, int4 idxA, int4 idxB, bool4 alive)
```

- 源码位置: [NarrowPhase/NarrowPhasePerCellJob.cs:237](../NarrowPhase/NarrowPhasePerCellJob.cs)
- 返回值: `bool4`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `buf` | ref [CellNarrowBuffer](CellNarrowBuffer.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| `idxA` | int4 | 调用方传入的业务参数。 |
| `idxB` | int4 | 调用方传入的业务参数。 |
| `alive` | bool4 | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `int4 groupA`.
2. 更新 `int4 groupB`.
3. 执行 `bool4 sameNonZero = (groupA != 0) & (groupA == groupB);`.
4. 更新 `bool4 groupResult`.
5. 更新 `uint4 catA`.
6. 更新 `uint4 maskA`.
7. 更新 `uint4 catB`.
8. 更新 `uint4 maskB`.
9. 更新 `bool4 catMaskPass`.
10. 更新 `bool4 filterPass`.
11. 更新 `int4 bodyA`.
12. 更新 `int4 bodyB`.
13. 更新 `bool4 noCollidePass`.
14. 循环处理 `for (int i = 0; i < 4; i++)`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[CellNarrowBuffer](CellNarrowBuffer.md), [SimdGatherHelpers](SimdGatherHelpers.md)

## ClassifySensor4

- 签名:

```csharp
static bool4 ClassifySensor4( ref CellNarrowBuffer buf, int4 idxA, int4 idxB, bool4 mask)
```

- 源码位置: [NarrowPhase/NarrowPhasePerCellJob.cs:286](../NarrowPhase/NarrowPhasePerCellJob.cs)
- 返回值: `bool4`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `buf` | ref [CellNarrowBuffer](CellNarrowBuffer.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| `idxA` | int4 | 调用方传入的业务参数。 |
| `idxB` | int4 | 调用方传入的业务参数。 |
| `mask` | bool4 | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `int4 flagsA`.
2. 更新 `int4 flagsB`.
3. 返回 `((((flagsA | flagsB) & new int4((int)SENSOR_FLAG)) != new int4(0)) & mask)`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[CellNarrowBuffer](CellNarrowBuffer.md), [SimdGatherHelpers](SimdGatherHelpers.md)

## ProcessPairScalar

- 签名:

```csharp
void ProcessPairScalar(ref CellNarrowBuffer buf, ref CellContactOutput contactOutput, int a, int b, byte typeA, byte typeB, byte pairType)
```

- 源码位置: [NarrowPhase/NarrowPhasePerCellJob.cs:304](../NarrowPhase/NarrowPhasePerCellJob.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `buf` | ref [CellNarrowBuffer](CellNarrowBuffer.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| `contactOutput` | ref [CellContactOutput](CellContactOutput.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| `a` | int | 调用方传入的业务参数。 |
| `b` | int | 调用方传入的业务参数。 |
| `typeA` | byte | 调用方传入的业务参数。 |
| `typeB` | byte | 调用方传入的业务参数。 |
| `pairType` | byte | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `DistanceCache cache`.
2. 更新 `Manifold manifold`.
3. 执行 `ref *DispatchTable,`.
4. 执行 `typeA, typeB,`.
5. 执行 `buf.GeometryBlobs + a * MaxGeoSize,`.
6. 执行 `buf.TransformPosX[a], buf.TransformPosY[a],`.
7. 执行 `buf.TransformRotC[a], buf.TransformRotS[a],`.
8. 执行 `buf.GeometryBlobs + b * MaxGeoSize,`.
9. 执行 `buf.TransformPosX[b], buf.TransformPosY[b],`.
10. 执行 `buf.TransformRotC[b], buf.TransformRotS[b],`.
11. 执行 `ref cache);`.
12. 如果满足 `manifold.PointCount == 0`，进入条件分支。
13. 更新 `long mixedFriction`.
14. 调用 `FP.FromRaw(...)`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[CellContactOutput](CellContactOutput.md), [CellNarrowBuffer](CellNarrowBuffer.md), [CollideDispatch](CollideDispatch.md), [ContactCandidate](ContactCandidate.md), [DistanceCache](DistanceCache.md), [FP](FP.md), [FrictionRestitutionMix](FrictionRestitutionMix.md), [Manifold](Manifold.md)

## ProcessSensorBatch4

- 签名:

```csharp
void ProcessSensorBatch4(ref CellNarrowBuffer buf, ref CellSensorOutput sensorOutput, int4 idxA, int4 idxB, int4 typeA, int4 typeB, bool4 mask)
```

- 源码位置: [NarrowPhase/NarrowPhasePerCellJob.cs:356](../NarrowPhase/NarrowPhasePerCellJob.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `buf` | ref [CellNarrowBuffer](CellNarrowBuffer.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| `sensorOutput` | ref [CellSensorOutput](CellSensorOutput.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| `idxA` | int4 | 调用方传入的业务参数。 |
| `idxB` | int4 | 调用方传入的业务参数。 |
| `typeA` | int4 | 调用方传入的业务参数。 |
| `typeB` | int4 | 调用方传入的业务参数。 |
| `mask` | bool4 | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `const byte PRECISE_FLAG`.
2. 循环处理 `for (int i = 0; i < 4; i++)`.
3. 如果满足 `!mask[i]`，进入条件分支。
4. 更新 `int a`.
5. 更新 `byte flagsA`.
6. 更新 `byte flagsB`.
7. 如果满足 `(flagsA & SENSOR_FLAG) != 0 && (flagsB & SENSOR_FLAG) != 0`，进入条件分支。
8. 执行 `continue;`.
9. 更新 `DistanceProxy proxyA`.
10. 执行 `(byte)typeA[i], buf.GeometryBlobs + a * MaxGeoSize);`.
11. 更新 `DistanceProxy proxyB`.
12. 执行 `(byte)typeB[i], buf.GeometryBlobs + b * MaxGeoSize);`.
13. 执行 `Transform xfA;`.
14. 更新 `xfA.P`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[CellNarrowBuffer](CellNarrowBuffer.md), [CellSensorOutput](CellSensorOutput.md), [CollideDispatch](CollideDispatch.md), [DistanceProxy](DistanceProxy.md), [FP](FP.md), [FVector2](FVector2.md), [Rot](Rot.md), [SensorOverlap](SensorOverlap.md), [ShapeBPFlags](ShapeBPFlags.md), [Transform](Transform.md)
