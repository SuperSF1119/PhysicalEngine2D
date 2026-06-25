# SimdGatherHelpers

## 开头综述

- 类型: `class`
- 命名空间: `CustomECS.Physics`
- 说明: SIMD Gather 辅助函数集合。[NarrowPhasePerCellJob](NarrowPhasePerCellJob.md) / [ManifoldBatch](ManifoldBatch.md) 依赖。 全方法 [AggressiveInlining], 标量 load + pack, 每次 gather ~4-16 cycles。 对应文档: Docs/Modules/M02/SimdGatherHelpers.md
- 源码位置:
  - [Collision/SimdGatherHelpers.cs:21](../Collision/SimdGatherHelpers.cs)

### 字段与属性概览

未检测到显式字段或属性。

### 方法参数总览

| 方法 | 参数 | 类型 | 注解 |
|---|---|---|---|
| [GatherInt4](#gatherint4) | `array` | int* | 调用方传入的业务参数。 |
| [GatherInt4](#gatherint4) | `indices` | int4 | 调用方传入的业务参数。 |
| [GatherUint4](#gatheruint4) | `array` | uint* | 调用方传入的业务参数。 |
| [GatherUint4](#gatheruint4) | `indices` | int4 | 调用方传入的业务参数。 |
| [GatherShort4AsInt](#gathershort4asint) | `array` | short* | 调用方传入的业务参数。 |
| [GatherShort4AsInt](#gathershort4asint) | `indices` | int4 | 调用方传入的业务参数。 |
| [GatherByte4AsInt](#gatherbyte4asint) | `array` | byte* | 调用方传入的业务参数。 |
| [GatherByte4AsInt](#gatherbyte4asint) | `indices` | int4 | 调用方传入的业务参数。 |
| [GatherFPW4](#gatherfpw4) | `array` | long* | 调用方传入的业务参数。 |
| [GatherFPW4](#gatherfpw4) | `indices` | int4 | 调用方传入的业务参数。 |
| [GatherUshort4AsInt](#gatherushort4asint) | `array` | ushort* | 调用方传入的业务参数。 |
| [GatherUshort4AsInt](#gatherushort4asint) | `count` | int | 数量、容量或边界参数。 |
| [GatherCircleGeo4](#gathercirclegeo4) | `geometryBlobs` | byte* | 调用方传入的业务参数。 |
| [GatherCircleGeo4](#gathercirclegeo4) | `indices` | int4 | 调用方传入的业务参数。 |
| [GatherCircleGeo4](#gathercirclegeo4) | `maxGeoSize` | int | 数量、容量或边界参数。 |
| [GatherCircleGeo4](#gathercirclegeo4) | `localCenterX` | [FPW4](FPW4.md) | `out` 参数，方法会在返回前写入结果。 |
| [GatherCircleGeo4](#gathercirclegeo4) | `localCenterY` | [FPW4](FPW4.md) | `out` 参数，方法会在返回前写入结果。 |
| [GatherCircleGeo4](#gathercirclegeo4) | `radius` | [FPW4](FPW4.md) | `out` 参数，方法会在返回前写入结果。 |
| [GatherNoCollide](#gathernocollide) | `array` | int4* | 调用方传入的业务参数。 |
| [GatherNoCollide](#gathernocollide) | `index` | int | 句柄或标识，用于定位存储记录。 |

### 内部引用

[FPW4](FPW4.md), [ManifoldBatch](ManifoldBatch.md), [NarrowPhasePerCellJob](NarrowPhasePerCellJob.md)

## GatherInt4

- 签名:

```csharp
public static int4 GatherInt4(int* array, int4 indices)
```

- 源码位置: [Collision/SimdGatherHelpers.cs:23](../Collision/SimdGatherHelpers.cs)
- 返回值: `int4`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `array` | int* | 调用方传入的业务参数。 |
| `indices` | int4 | 调用方传入的业务参数。 |

### 伪代码

1. 返回 `new int4(`.
2. 执行 `array[indices.x],`.
3. 执行 `array[indices.y],`.
4. 执行 `array[indices.z],`.
5. 执行 `array[indices.w]);`.

### 代码注解

- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

## GatherUint4

- 签名:

```csharp
public static uint4 GatherUint4(uint* array, int4 indices)
```

- 源码位置: [Collision/SimdGatherHelpers.cs:41](../Collision/SimdGatherHelpers.cs)
- 返回值: `uint4`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `array` | uint* | 调用方传入的业务参数。 |
| `indices` | int4 | 调用方传入的业务参数。 |

### 伪代码

1. 返回 `new uint4(`.
2. 执行 `array[indices.x],`.
3. 执行 `array[indices.y],`.
4. 执行 `array[indices.z],`.
5. 执行 `array[indices.w]);`.

### 代码注解

- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

## GatherShort4AsInt

- 签名:

```csharp
public static int4 GatherShort4AsInt(short* array, int4 indices)
```

- 源码位置: [Collision/SimdGatherHelpers.cs:56](../Collision/SimdGatherHelpers.cs)
- 返回值: `int4`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `array` | short* | 调用方传入的业务参数。 |
| `indices` | int4 | 调用方传入的业务参数。 |

### 伪代码

1. 返回 `new int4(`.
2. 执行 `array[indices.x],`.
3. 执行 `array[indices.y],`.
4. 执行 `array[indices.z],`.
5. 执行 `array[indices.w]);`.

### 代码注解

- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

## GatherByte4AsInt

- 签名:

```csharp
public static int4 GatherByte4AsInt(byte* array, int4 indices)
```

- 源码位置: [Collision/SimdGatherHelpers.cs:71](../Collision/SimdGatherHelpers.cs)
- 返回值: `int4`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `array` | byte* | 调用方传入的业务参数。 |
| `indices` | int4 | 调用方传入的业务参数。 |

### 伪代码

1. 返回 `new int4(`.
2. 执行 `array[indices.x],`.
3. 执行 `array[indices.y],`.
4. 执行 `array[indices.z],`.
5. 执行 `array[indices.w]);`.

### 代码注解

- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

## GatherFPW4

- 签名:

```csharp
public static FPW4 GatherFPW4(long* array, int4 indices)
```

- 源码位置: [Collision/SimdGatherHelpers.cs:86](../Collision/SimdGatherHelpers.cs)
- 返回值: `[FPW4](FPW4.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `array` | long* | 调用方传入的业务参数。 |
| `indices` | int4 | 调用方传入的业务参数。 |

### 伪代码

1. 返回 `new FPW4(`.
2. 执行 `array[indices.x],`.
3. 执行 `array[indices.y],`.
4. 执行 `array[indices.z],`.
5. 执行 `array[indices.w]);`.

### 代码注解

- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[FPW4](FPW4.md)

## GatherUshort4AsInt

- 签名:

```csharp
public static int4 GatherUshort4AsInt(ushort* array, int count)
```

- 源码位置: [Collision/SimdGatherHelpers.cs:101](../Collision/SimdGatherHelpers.cs)
- 返回值: `int4`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `array` | ushort* | 调用方传入的业务参数。 |
| `count` | int | 数量、容量或边界参数。 |

### 伪代码

1. 返回 `new int4(`.
2. 执行 `count > 0 ? array[0] : 0,`.
3. 执行 `count > 1 ? array[1] : 0,`.
4. 执行 `count > 2 ? array[2] : 0,`.
5. 执行 `count > 3 ? array[3] : 0);`.

### 代码注解

- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

## GatherCircleGeo4

- 签名:

```csharp
public static void GatherCircleGeo4( byte* geometryBlobs, int4 indices, int maxGeoSize, out FPW4 localCenterX, out FPW4 localCenterY, out FPW4 radius)
```

- 源码位置: [Collision/SimdGatherHelpers.cs:124](../Collision/SimdGatherHelpers.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `geometryBlobs` | byte* | 调用方传入的业务参数。 |
| `indices` | int4 | 调用方传入的业务参数。 |
| `maxGeoSize` | int | 数量、容量或边界参数。 |
| `localCenterX` | out [FPW4](FPW4.md) | `out` 参数，方法会在返回前写入结果。 |
| `localCenterY` | out [FPW4](FPW4.md) | `out` 参数，方法会在返回前写入结果。 |
| `radius` | out [FPW4](FPW4.md) | `out` 参数，方法会在返回前写入结果。 |

### 伪代码

1. 更新 `long* geo0`.
2. 更新 `long* geo1`.
3. 更新 `long* geo2`.
4. 更新 `long* geo3`.
5. 更新 `localCenterX`.
6. 更新 `localCenterY`.
7. 更新 `radius`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[FPW4](FPW4.md)

## GatherNoCollide

- 签名:

```csharp
public static int4 GatherNoCollide(int4* array, int index)
```

- 源码位置: [Collision/SimdGatherHelpers.cs:157](../Collision/SimdGatherHelpers.cs)
- 返回值: `int4`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `array` | int4* | 调用方传入的业务参数。 |
| `index` | int | 句柄或标识，用于定位存储记录。 |

### 伪代码

1. 返回 `array[index]`.

### 代码注解

- 返回语句决定调用方能获取的结果或提前结束条件。
