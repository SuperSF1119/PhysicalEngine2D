# GeometryFunc

## 开头综述

- 类型: `class`
- 命名空间: `CustomECS.Physics`
- 说明: WorldQuery 几何查询辅助函数集: 点包含测试、射线投射、形状投射。 供 BroadPhase 叶节点回调和 WorldQuery API 使用, Burst 兼容。
- 源码位置:
  - [Collision/GeometryFunc.cs:23](../Collision/GeometryFunc.cs)

### 字段与属性概览

未检测到显式字段或属性。

### 方法参数总览

| 方法 | 参数 | 类型 | 注解 |
|---|---|---|---|
| [IsValidRay](#isvalidray) | `input` | [RayCastInput](RayCastInput.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [PointInCircle](#pointincircle) | `point` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |
| [PointInCircle](#pointincircle) | `shape` | [Circle](Circle.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [PointInCapsule](#pointincapsule) | `point` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |
| [PointInCapsule](#pointincapsule) | `shape` | [Capsule](Capsule.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [PointInPolygon](#pointinpolygon) | `point` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |
| [PointInPolygon](#pointinpolygon) | `shape` | [Polygon](Polygon.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [RayCastCircle](#raycastcircle) | `input` | [RayCastInput](RayCastInput.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [RayCastCircle](#raycastcircle) | `shape` | [Circle](Circle.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [RayCastCapsule](#raycastcapsule) | `input` | [RayCastInput](RayCastInput.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [RayCastCapsule](#raycastcapsule) | `shape` | [Capsule](Capsule.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [RayCastSegment](#raycastsegment) | `input` | [RayCastInput](RayCastInput.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [RayCastSegment](#raycastsegment) | `shape` | [Segment](Segment.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [RayCastSegment](#raycastsegment) | `oneSided` | bool | 调用方传入的业务参数。 |
| [RayCastPolygon](#raycastpolygon) | `input` | [RayCastInput](RayCastInput.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [RayCastPolygon](#raycastpolygon) | `shape` | [Polygon](Polygon.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [ShapeCastCircle](#shapecastcircle) | `input` | [ShapeCastInput](ShapeCastInput.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [ShapeCastCircle](#shapecastcircle) | `shape` | [Circle](Circle.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [ShapeCastCapsule](#shapecastcapsule) | `input` | [ShapeCastInput](ShapeCastInput.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [ShapeCastCapsule](#shapecastcapsule) | `shape` | [Capsule](Capsule.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [ShapeCastSegment](#shapecastsegment) | `input` | [ShapeCastInput](ShapeCastInput.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [ShapeCastSegment](#shapecastsegment) | `shape` | [Segment](Segment.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [ShapeCastPolygon](#shapecastpolygon) | `input` | [ShapeCastInput](ShapeCastInput.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [ShapeCastPolygon](#shapecastpolygon) | `shape` | [Polygon](Polygon.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |

### 内部引用

[Capsule](Capsule.md), [CastOutput](CastOutput.md), [Circle](Circle.md), [FVector2](FVector2.md), [Polygon](Polygon.md), [RayCastInput](RayCastInput.md), [Segment](Segment.md), [ShapeCastInput](ShapeCastInput.md)

## IsValidRay

- 签名:

```csharp
public static bool IsValidRay(in RayCastInput input)
```

- 源码位置: [Collision/GeometryFunc.cs:25](../Collision/GeometryFunc.cs)
- 返回值: `bool`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `input` | in [RayCastInput](RayCastInput.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |

### 伪代码

1. 返回 `B2Math.Vec2_IsValid(input.Origin)`.
2. 调用 `B2Math.Vec2_IsValid(...)`.
3. 调用 `PhysicsConstants.IsValid(...)`.
4. 更新 `&& FP.Zero <`.
5. 执行 `&& input.MaxFraction < PhysicsConstants.Huge;`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[B2Math](B2Math.md), [FP](FP.md), [PhysicsConstants](PhysicsConstants.md), [RayCastInput](RayCastInput.md)

## PointInCircle

- 签名:

```csharp
public static bool PointInCircle(FVector2 point, in Circle shape)
```

- 源码位置: [Collision/GeometryFunc.cs:41](../Collision/GeometryFunc.cs)
- 返回值: `bool`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `point` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |
| `shape` | in [Circle](Circle.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |

### 伪代码

1. 返回 `B2Math.DistanceSquared(point, shape.Center) <= shape.Radius * shape.Radius`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[B2Math](B2Math.md), [Circle](Circle.md), [FVector2](FVector2.md)

## PointInCapsule

- 签名:

```csharp
public static bool PointInCapsule(FVector2 point, in Capsule shape)
```

- 源码位置: [Collision/GeometryFunc.cs:55](../Collision/GeometryFunc.cs)
- 返回值: `bool`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `point` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |
| `shape` | in [Capsule](Capsule.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |

### 伪代码

1. 更新 `FP rr`.
2. 更新 `FVector2 p1`.
3. 更新 `FVector2 p2`.
4. 更新 `FVector2 d`.
5. 更新 `FP dd`.
6. 如果满足 `dd == FP.Zero`，进入条件分支。
7. 返回 `B2Math.DistanceSquared(point, p1) <= rr`.
8. 更新 `FP t`.
9. 更新 `t`.
10. 更新 `FVector2 c`.
11. 返回 `B2Math.DistanceSquared(point, c) <= rr`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[B2Math](B2Math.md), [Capsule](Capsule.md), [FP](FP.md), [FVector2](FVector2.md)

## PointInPolygon

- 签名:

```csharp
public static bool PointInPolygon(FVector2 point, in Polygon shape)
```

- 源码位置: [Collision/GeometryFunc.cs:80](../Collision/GeometryFunc.cs)
- 返回值: `bool`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `point` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |
| `shape` | in [Polygon](Polygon.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |

### 伪代码

1. 更新 `DistanceInput input`.
2. 更新 `input.ProxyA`.
3. 更新 `input.ProxyB`.
4. 更新 `input.TransformA`.
5. 更新 `input.TransformB`.
6. 更新 `input.UseRadii`.
7. 更新 `DistanceCache cache`.
8. 更新 `DistanceOutput output`.
9. 返回 `output.Distance <= shape.Radius`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[DistanceCache](DistanceCache.md), [DistanceFunc](DistanceFunc.md), [DistanceInput](DistanceInput.md), [DistanceOutput](DistanceOutput.md), [FP](FP.md), [FVector2](FVector2.md), [Polygon](Polygon.md), [Transform](Transform.md)

## RayCastCircle

- 签名:

```csharp
public static CastOutput RayCastCircle(in RayCastInput input, in Circle shape)
```

- 源码位置: [Collision/GeometryFunc.cs:100](../Collision/GeometryFunc.cs)
- 返回值: `[CastOutput](CastOutput.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `input` | in [RayCastInput](RayCastInput.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `shape` | in [Circle](Circle.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |

### 伪代码

1. 更新 `FVector2 p`.
2. 更新 `CastOutput output`.
3. 更新 `FVector2 s`.
4. 更新 `var (d, length)`.
5. 如果满足 `length == FP.Zero`，进入条件分支。
6. 返回 `output`.
7. 更新 `FP t`.
8. 更新 `FVector2 c`.
9. 更新 `FP cc`.
10. 更新 `FP r`.
11. 更新 `FP rr`.
12. 如果满足 `cc > rr`，进入条件分支。
13. 返回 `output`.
14. 更新 `FP h`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[B2Math](B2Math.md), [CastOutput](CastOutput.md), [Circle](Circle.md), [FP](FP.md), [FVector2](FVector2.md), [RayCastInput](RayCastInput.md)

## RayCastCapsule

- 签名:

```csharp
public static CastOutput RayCastCapsule(in RayCastInput input, in Capsule shape)
```

- 源码位置: [Collision/GeometryFunc.cs:150](../Collision/GeometryFunc.cs)
- 返回值: `[CastOutput](CastOutput.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `input` | in [RayCastInput](RayCastInput.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `shape` | in [Capsule](Capsule.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |

### 伪代码

1. 更新 `CastOutput output`.
2. 更新 `FVector2 v1`.
3. 更新 `FVector2 v2`.
4. 更新 `FVector2 e`.
5. 更新 `var (a, capsuleLength)`.
6. 如果满足 `capsuleLength < FP.Epsilon`，进入条件分支。
7. 更新 `Circle circle`.
8. 返回 `RayCastCircle(input, circle)`.
9. 更新 `FVector2 p1`.
10. 更新 `FVector2 d`.
11. 更新 `FVector2 q`.
12. 更新 `FP qa`.
13. 更新 `FVector2 qp`.
14. 更新 `FP radius`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[B2Math](B2Math.md), [Capsule](Capsule.md), [CastOutput](CastOutput.md), [Circle](Circle.md), [FP](FP.md), [FVector2](FVector2.md), [RayCastInput](RayCastInput.md)

## RayCastSegment

- 签名:

```csharp
public static CastOutput RayCastSegment(in RayCastInput input, in Segment shape, bool oneSided)
```

- 源码位置: [Collision/GeometryFunc.cs:254](../Collision/GeometryFunc.cs)
- 返回值: `[CastOutput](CastOutput.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `input` | in [RayCastInput](RayCastInput.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `shape` | in [Segment](Segment.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `oneSided` | bool | 调用方传入的业务参数。 |

### 伪代码

1. 如果满足 `oneSided`，进入条件分支。
2. 更新 `FP offset`.
3. 如果满足 `offset < FP.Zero`，进入条件分支。
4. 返回 `new CastOutput()`.
5. 更新 `FVector2 p1`.
6. 更新 `FVector2 d`.
7. 更新 `FVector2 v1`.
8. 更新 `FVector2 v2`.
9. 更新 `FVector2 e`.
10. 更新 `CastOutput output`.
11. 更新 `var (eUnit, length)`.
12. 如果满足 `length == FP.Zero`，进入条件分支。
13. 返回 `output`.
14. 更新 `FVector2 normal`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[B2Math](B2Math.md), [CastOutput](CastOutput.md), [FP](FP.md), [FVector2](FVector2.md), [RayCastInput](RayCastInput.md), [Segment](Segment.md)

## RayCastPolygon

- 签名:

```csharp
public static CastOutput RayCastPolygon(in RayCastInput input, in Polygon shape)
```

- 源码位置: [Collision/GeometryFunc.cs:319](../Collision/GeometryFunc.cs)
- 返回值: `[CastOutput](CastOutput.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `input` | in [RayCastInput](RayCastInput.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `shape` | in [Polygon](Polygon.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |

### 伪代码

1. 如果满足 `shape.Radius == FP.Zero`，进入条件分支。
2. 更新 `FVector2 p1`.
3. 更新 `FVector2 d`.
4. 更新 `FP lower`.
5. 更新 `int index`.
6. 更新 `CastOutput output`.
7. 循环处理 `for (int i = 0; i < shape.Count; ++i)`.
8. 更新 `FP numerator`.
9. 更新 `FP denominator`.
10. 如果满足 `denominator == FP.Zero`，进入条件分支。
11. 如果满足 `numerator < FP.Zero`，进入条件分支。
12. 返回 `output`.
13. 执行 `else`.
14. 如果满足 `denominator < FP.Zero && numerator < lower * denominator`，进入条件分支。

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[B2Math](B2Math.md), [CastOutput](CastOutput.md), [DistanceFunc](DistanceFunc.md), [FP](FP.md), [FVector2](FVector2.md), [Polygon](Polygon.md), [RayCastInput](RayCastInput.md), [ShapeCastPairInput](ShapeCastPairInput.md), [Transform](Transform.md)

## ShapeCastCircle

- 签名:

```csharp
public static CastOutput ShapeCastCircle(in ShapeCastInput input, in Circle shape)
```

- 源码位置: [Collision/GeometryFunc.cs:389](../Collision/GeometryFunc.cs)
- 返回值: `[CastOutput](CastOutput.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `input` | in [ShapeCastInput](ShapeCastInput.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `shape` | in [Circle](Circle.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |

### 伪代码

1. 执行 `ShapeCastPairInput pairInput;`.
2. 更新 `pairInput.ProxyA`.
3. 更新 `pairInput.ProxyB`.
4. 更新 `pairInput.TransformA`.
5. 更新 `pairInput.TransformB`.
6. 更新 `pairInput.TranslationB`.
7. 更新 `pairInput.MaxFraction`.
8. 返回 `DistanceFunc.ShapeCast(pairInput)`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[CastOutput](CastOutput.md), [Circle](Circle.md), [DistanceFunc](DistanceFunc.md), [ShapeCastInput](ShapeCastInput.md), [ShapeCastPairInput](ShapeCastPairInput.md), [Transform](Transform.md)

## ShapeCastCapsule

- 签名:

```csharp
public static CastOutput ShapeCastCapsule(in ShapeCastInput input, in Capsule shape)
```

- 源码位置: [Collision/GeometryFunc.cs:410](../Collision/GeometryFunc.cs)
- 返回值: `[CastOutput](CastOutput.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `input` | in [ShapeCastInput](ShapeCastInput.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `shape` | in [Capsule](Capsule.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |

### 伪代码

1. 更新 `FixedArray8<FVector2> capPoints`.
2. 更新 `capPoints[0]`.
3. 更新 `capPoints[1]`.
4. 执行 `ShapeCastPairInput pairInput;`.
5. 更新 `pairInput.ProxyA`.
6. 更新 `pairInput.ProxyB`.
7. 更新 `pairInput.TransformA`.
8. 更新 `pairInput.TransformB`.
9. 更新 `pairInput.TranslationB`.
10. 更新 `pairInput.MaxFraction`.
11. 返回 `DistanceFunc.ShapeCast(pairInput)`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[Capsule](Capsule.md), [CastOutput](CastOutput.md), [DistanceFunc](DistanceFunc.md), [FVector2](FVector2.md), [FixedArray8](FixedArray8.md), [ShapeCastInput](ShapeCastInput.md), [ShapeCastPairInput](ShapeCastPairInput.md), [Transform](Transform.md)

## ShapeCastSegment

- 签名:

```csharp
public static CastOutput ShapeCastSegment(in ShapeCastInput input, in Segment shape)
```

- 源码位置: [Collision/GeometryFunc.cs:431](../Collision/GeometryFunc.cs)
- 返回值: `[CastOutput](CastOutput.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `input` | in [ShapeCastInput](ShapeCastInput.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `shape` | in [Segment](Segment.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |

### 伪代码

1. 更新 `FixedArray8<FVector2> segPoints`.
2. 更新 `segPoints[0]`.
3. 更新 `segPoints[1]`.
4. 执行 `ShapeCastPairInput pairInput;`.
5. 更新 `pairInput.ProxyA`.
6. 更新 `pairInput.ProxyB`.
7. 更新 `pairInput.TransformA`.
8. 更新 `pairInput.TransformB`.
9. 更新 `pairInput.TranslationB`.
10. 更新 `pairInput.MaxFraction`.
11. 返回 `DistanceFunc.ShapeCast(pairInput)`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[CastOutput](CastOutput.md), [DistanceFunc](DistanceFunc.md), [FP](FP.md), [FVector2](FVector2.md), [FixedArray8](FixedArray8.md), [Segment](Segment.md), [ShapeCastInput](ShapeCastInput.md), [ShapeCastPairInput](ShapeCastPairInput.md), [Transform](Transform.md)

## ShapeCastPolygon

- 签名:

```csharp
public static CastOutput ShapeCastPolygon(in ShapeCastInput input, in Polygon shape)
```

- 源码位置: [Collision/GeometryFunc.cs:452](../Collision/GeometryFunc.cs)
- 返回值: `[CastOutput](CastOutput.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `input` | in [ShapeCastInput](ShapeCastInput.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `shape` | in [Polygon](Polygon.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |

### 伪代码

1. 执行 `ShapeCastPairInput pairInput;`.
2. 更新 `pairInput.ProxyA`.
3. 更新 `pairInput.ProxyB`.
4. 更新 `pairInput.TransformA`.
5. 更新 `pairInput.TransformB`.
6. 更新 `pairInput.TranslationB`.
7. 更新 `pairInput.MaxFraction`.
8. 返回 `DistanceFunc.ShapeCast(pairInput)`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[CastOutput](CastOutput.md), [DistanceFunc](DistanceFunc.md), [Polygon](Polygon.md), [ShapeCastInput](ShapeCastInput.md), [ShapeCastPairInput](ShapeCastPairInput.md), [Transform](Transform.md)
