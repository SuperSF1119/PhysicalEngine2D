# ManifoldBatch

## 开头综述

- 类型: `class`
- 命名空间: `CustomECS.Physics`
- 说明: SIMD 4-wide 批量碰撞检测函数集合。[NarrowPhasePerCellJob](NarrowPhasePerCellJob.md) 中 CC 分型路由调用。 V1: CollideCirclesBatch4 ([Circle](Circle.md)-[Circle](Circle.md), 4 对并行)。 V2 预留: CapsuleAndCircleBatch4 (需 [FPW4](FPW4.md).Div)。 与 [CollideDispatch](CollideDispatch.md).BufferTable 产出 bit-exact 一致的 [Manifold](Manifold.md)。 对应文档: Docs/Modules/M02/ManifoldBatch.md
- 源码位置:
  - [Collision/ManifoldBatch.cs:24](../Collision/ManifoldBatch.cs)

### 字段与属性概览

未检测到显式字段或属性。

### 方法参数总览

| 方法 | 参数 | 类型 | 注解 |
|---|---|---|---|
| [CollideCirclesBatch4](#collidecirclesbatch4) | `buf` | [CellNarrowBuffer](CellNarrowBuffer.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [CollideCirclesBatch4](#collidecirclesbatch4) | `idxA` | int4 | 调用方传入的业务参数。 |
| [CollideCirclesBatch4](#collidecirclesbatch4) | `idxB` | int4 | 调用方传入的业务参数。 |
| [CollideCirclesBatch4](#collidecirclesbatch4) | `mask` | bool4 | 调用方传入的业务参数。 |
| [CollideCirclesBatch4](#collidecirclesbatch4) | `pairType` | byte | 调用方传入的业务参数。 |
| [CollideCirclesBatch4](#collidecirclesbatch4) | `maxGeoSize` | int | 数量、容量或边界参数。 |
| [CollideCirclesBatch4](#collidecirclesbatch4) | `output` | [CellContactOutput](CellContactOutput.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [SqrtFPW4](#sqrtfpw4) | `a` | [FPW4](FPW4.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |

### 内部引用

[CellContactOutput](CellContactOutput.md), [CellNarrowBuffer](CellNarrowBuffer.md), [Circle](Circle.md), [CollideDispatch](CollideDispatch.md), [FPW4](FPW4.md), [Manifold](Manifold.md), [NarrowPhasePerCellJob](NarrowPhasePerCellJob.md)

## CollideCirclesBatch4

- 签名:

```csharp
public static void CollideCirclesBatch4( ref CellNarrowBuffer buf, int4 idxA, int4 idxB, bool4 mask, byte pairType, int maxGeoSize, ref CellContactOutput output)
```

- 源码位置: [Collision/ManifoldBatch.cs:26](../Collision/ManifoldBatch.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `buf` | ref [CellNarrowBuffer](CellNarrowBuffer.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| `idxA` | int4 | 调用方传入的业务参数。 |
| `idxB` | int4 | 调用方传入的业务参数。 |
| `mask` | bool4 | 调用方传入的业务参数。 |
| `pairType` | byte | 调用方传入的业务参数。 |
| `maxGeoSize` | int | 数量、容量或边界参数。 |
| `output` | ref [CellContactOutput](CellContactOutput.md) | `ref` 参数，方法会直接读写调用方传入的值。 |

### 伪代码

1. 更新 `FPW4 posXA`.
2. 更新 `FPW4 posYA`.
3. 更新 `FPW4 rotCA`.
4. 更新 `FPW4 rotSA`.
5. 更新 `FPW4 posXB`.
6. 更新 `FPW4 posYB`.
7. 更新 `FPW4 rotCB`.
8. 更新 `FPW4 rotSB`.
9. 调用 `SimdGatherHelpers.GatherCircleGeo4(...)`.
10. 执行 `buf.GeometryBlobs, idxA, maxGeoSize,`.
11. 执行 `out FPW4 localCenterAX, out FPW4 localCenterAY, out FPW4 radiusA);`.
12. 调用 `SimdGatherHelpers.GatherCircleGeo4(...)`.
13. 执行 `buf.GeometryBlobs, idxB, maxGeoSize,`.
14. 执行 `out FPW4 localCenterBX, out FPW4 localCenterBY, out FPW4 radiusB);`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[CellContactOutput](CellContactOutput.md), [CellNarrowBuffer](CellNarrowBuffer.md), [Circle](Circle.md), [ContactCandidate](ContactCandidate.md), [FP](FP.md), [FPW4](FPW4.md), [FRotW4](FRotW4.md), [FVec2W4](FVec2W4.md), [FVector2](FVector2.md), [FrictionRestitutionMix](FrictionRestitutionMix.md), [Manifold](Manifold.md), [ManifoldFunc](ManifoldFunc.md), [PhysicsConstants](PhysicsConstants.md), [Rot](Rot.md), [SimdGatherHelpers](SimdGatherHelpers.md), [Transform](Transform.md)

## SqrtFPW4

- 签名:

```csharp
public static FPW4 SqrtFPW4(in FPW4 a)
```

- 源码位置: [Collision/ManifoldBatch.cs:154](../Collision/ManifoldBatch.cs)
- 返回值: `[FPW4](FPW4.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `a` | in [FPW4](FPW4.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |

### 伪代码

1. 返回 `new FPW4(`.
2. 调用 `FP.Sqrt(...)`.
3. 调用 `FP.Sqrt(...)`.
4. 调用 `FP.Sqrt(...)`.
5. 调用 `FP.Sqrt(...)`.

### 代码注解

- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[FP](FP.md), [FPW4](FPW4.md)
