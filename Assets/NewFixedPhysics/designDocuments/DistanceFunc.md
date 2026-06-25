# DistanceFunc

## 开头综述

- 类型: `class`
- 命名空间: `CustomECS.Physics`
- 说明: GJK 距离、线段最近点、形状投射与 TOI 的静态算法集合。 功能: 提供与 Box2D v3 对标的窄相距离与连续碰撞检测核心数学, Burst 可编译。
- 源码位置:
  - [Collision/DistanceFunc.cs:113](../Collision/DistanceFunc.cs)

### 字段与属性概览

未检测到显式字段或属性。

### 方法参数总览

| 方法 | 参数 | 类型 | 注解 |
|---|---|---|---|
| [GetSweepTransform](#getsweeptransform) | `sweep` | [Sweep](Sweep.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [GetSweepTransform](#getsweeptransform) | `time` | [FP](FP.md) | 调用方传入的业务参数。 |
| [SegmentDistance](#segmentdistance) | `p1` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |
| [SegmentDistance](#segmentdistance) | `q1` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |
| [SegmentDistance](#segmentdistance) | `p2` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |
| [SegmentDistance](#segmentdistance) | `q2` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |
| [MakeProxy](#makeproxy) | `vec` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |
| [MakeProxy](#makeproxy) | `radius` | [FP](FP.md) | 调用方传入的业务参数。 |
| [MakeProxy](#makeproxy) | `vertices` | [FixedArray8](FixedArray8.md)<[FVector2](FVector2.md)> | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [MakeProxy](#makeproxy) | `count` | int | 数量、容量或边界参数。 |
| [MakeProxy](#makeproxy) | `radius` | [FP](FP.md) | 调用方传入的业务参数。 |
| [Weight2](#weight2) | `a1` | [FP](FP.md) | 调用方传入的业务参数。 |
| [Weight2](#weight2) | `w1` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |
| [Weight2](#weight2) | `a2` | [FP](FP.md) | 调用方传入的业务参数。 |
| [Weight2](#weight2) | `w2` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |
| [Weight3](#weight3) | `a1` | [FP](FP.md) | 调用方传入的业务参数。 |
| [Weight3](#weight3) | `w1` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |
| [Weight3](#weight3) | `a2` | [FP](FP.md) | 调用方传入的业务参数。 |
| [Weight3](#weight3) | `w2` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |
| [Weight3](#weight3) | `a3` | [FP](FP.md) | 调用方传入的业务参数。 |
| [Weight3](#weight3) | `w3` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |
| [FindSupport](#findsupport) | `proxy` | [DistanceProxy](DistanceProxy.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [FindSupport](#findsupport) | `direction` | [FVector2](FVector2.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [MakeSimplexFromCache](#makesimplexfromcache) | `cache` | [DistanceCache](DistanceCache.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [MakeSimplexFromCache](#makesimplexfromcache) | `proxyA` | [DistanceProxy](DistanceProxy.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [MakeSimplexFromCache](#makesimplexfromcache) | `transformA` | [Transform](Transform.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [MakeSimplexFromCache](#makesimplexfromcache) | `proxyB` | [DistanceProxy](DistanceProxy.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [MakeSimplexFromCache](#makesimplexfromcache) | `transformB` | [Transform](Transform.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [MakeSimplexCache](#makesimplexcache) | `cache` | [DistanceCache](DistanceCache.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [MakeSimplexCache](#makesimplexcache) | `simplex` | [Simplex](Simplex.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [ComputeSimplexSearchDirection](#computesimplexsearchdirection) | `simplex` | [Simplex](Simplex.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [ComputeSimplexClosestPoint](#computesimplexclosestpoint) | `s` | [Simplex](Simplex.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [ComputeSimplexWitnessPoints](#computesimplexwitnesspoints) | `a` | [FVector2](FVector2.md) | `out` 参数，方法会在返回前写入结果。 |
| [ComputeSimplexWitnessPoints](#computesimplexwitnesspoints) | `b` | [FVector2](FVector2.md) | `out` 参数，方法会在返回前写入结果。 |
| [ComputeSimplexWitnessPoints](#computesimplexwitnesspoints) | `s` | [Simplex](Simplex.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [SolveSimplex2](#solvesimplex2) | `s` | [Simplex](Simplex.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [SolveSimplex3](#solvesimplex3) | `s` | [Simplex](Simplex.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [ShapeDistance](#shapedistance) | `cache` | [DistanceCache](DistanceCache.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [ShapeDistance](#shapedistance) | `input` | [DistanceInput](DistanceInput.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [ShapeCast](#shapecast) | `input` | [ShapeCastPairInput](ShapeCastPairInput.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [MakeSeparationFunction](#makeseparationfunction) | `cache` | [DistanceCache](DistanceCache.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [MakeSeparationFunction](#makeseparationfunction) | `proxyA` | [DistanceProxy](DistanceProxy.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [MakeSeparationFunction](#makeseparationfunction) | `sweepA` | [Sweep](Sweep.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [MakeSeparationFunction](#makeseparationfunction) | `proxyB` | [DistanceProxy](DistanceProxy.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [MakeSeparationFunction](#makeseparationfunction) | `sweepB` | [Sweep](Sweep.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [MakeSeparationFunction](#makeseparationfunction) | `t1` | [FP](FP.md) | 调用方传入的业务参数。 |
| [FindMinSeparation](#findminseparation) | `f` | [SeparationFunction](SeparationFunction.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [FindMinSeparation](#findminseparation) | `indexA` | int | `out` 参数，方法会在返回前写入结果。 |
| [FindMinSeparation](#findminseparation) | `indexB` | int | `out` 参数，方法会在返回前写入结果。 |
| [FindMinSeparation](#findminseparation) | `t` | [FP](FP.md) | 调用方传入的业务参数。 |
| [EvaluateSeparation](#evaluateseparation) | `f` | [SeparationFunction](SeparationFunction.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [EvaluateSeparation](#evaluateseparation) | `indexA` | int | 句柄或标识，用于定位存储记录。 |
| [EvaluateSeparation](#evaluateseparation) | `indexB` | int | 句柄或标识，用于定位存储记录。 |
| [EvaluateSeparation](#evaluateseparation) | `t` | [FP](FP.md) | 调用方传入的业务参数。 |
| [TimeOfImpact](#timeofimpact) | `input` | [TOIInput](TOIInput.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |

### 内部引用

[CastOutput](CastOutput.md), [DistanceCache](DistanceCache.md), [DistanceInput](DistanceInput.md), [DistanceOutput](DistanceOutput.md), [DistanceProxy](DistanceProxy.md), [FP](FP.md), [FVector2](FVector2.md), [FixedArray8](FixedArray8.md), [SegmentDistanceResult](SegmentDistanceResult.md), [SeparationFunction](SeparationFunction.md), [ShapeCastPairInput](ShapeCastPairInput.md), [Simplex](Simplex.md), [Sweep](Sweep.md), [TOIInput](TOIInput.md), [TOIOutput](TOIOutput.md), [Transform](Transform.md)

## GetSweepTransform

- 签名:

```csharp
public static Transform GetSweepTransform(in Sweep sweep, FP time)
```

- 源码位置: [Collision/DistanceFunc.cs:115](../Collision/DistanceFunc.cs)
- 返回值: `[Transform](Transform.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `sweep` | in [Sweep](Sweep.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `time` | [FP](FP.md) | 调用方传入的业务参数。 |

### 伪代码

1. 执行 `Transform xf;`.
2. 更新 `xf.P`.
3. 更新 `Rot q`.
4. 执行 `(FP.One - time) * sweep.Q1.C + time * sweep.Q2.C,`.
5. 执行 `(FP.One - time) * sweep.Q1.S + time * sweep.Q2.S);`.
6. 更新 `xf.Q`.
7. 更新 `xf.P`.
8. 返回 `xf`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[B2Math](B2Math.md), [FP](FP.md), [Rot](Rot.md), [Sweep](Sweep.md), [Transform](Transform.md)

## SegmentDistance

- 签名:

```csharp
public static SegmentDistanceResult SegmentDistance(FVector2 p1, FVector2 q1, FVector2 p2, FVector2 q2)
```

- 源码位置: [Collision/DistanceFunc.cs:136](../Collision/DistanceFunc.cs)
- 返回值: `[SegmentDistanceResult](SegmentDistanceResult.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `p1` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |
| `q1` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |
| `p2` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |
| `q2` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `SegmentDistanceResult result`.
2. 更新 `FVector2 d1`.
3. 更新 `FVector2 d2`.
4. 更新 `FVector2 r`.
5. 更新 `FP dd1`.
6. 更新 `FP dd2`.
7. 更新 `FP rd2`.
8. 更新 `FP rd1`.
9. 更新 `FP epsSqr`.
10. 如果满足 `dd1 < epsSqr || dd2 < epsSqr`，进入条件分支。
11. 如果满足 `dd1 >= epsSqr`，进入条件分支。
12. 更新 `result.Fraction1`.
13. 更新 `result.Fraction2`.
14. 更新 `else if (dd2 >`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[B2Math](B2Math.md), [FP](FP.md), [FVector2](FVector2.md), [SegmentDistanceResult](SegmentDistanceResult.md)

## MakeProxy

- 签名:

```csharp
public static DistanceProxy MakeProxy(FVector2 vec, FP radius)
```

- 源码位置: [Collision/DistanceFunc.cs:211](../Collision/DistanceFunc.cs)
- 返回值: `[DistanceProxy](DistanceProxy.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `vec` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |
| `radius` | [FP](FP.md) | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `DistanceProxy proxy`.
2. 更新 `proxy.Points[0]`.
3. 更新 `proxy.Count`.
4. 更新 `proxy.Radius`.
5. 返回 `proxy`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[DistanceProxy](DistanceProxy.md), [FP](FP.md), [FVector2](FVector2.md)

## MakeProxy

- 签名:

```csharp
public static DistanceProxy MakeProxy(in FixedArray8<FVector2> vertices, int count, FP radius)
```

- 源码位置: [Collision/DistanceFunc.cs:227](../Collision/DistanceFunc.cs)
- 返回值: `[DistanceProxy](DistanceProxy.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `vertices` | in [FixedArray8](FixedArray8.md)<[FVector2](FVector2.md)> | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `count` | int | 数量、容量或边界参数。 |
| `radius` | [FP](FP.md) | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `count`.
2. 更新 `DistanceProxy proxy`.
3. 循环处理 `for (int i = 0; i < count; ++i)`.
4. 更新 `proxy.Points[i]`.
5. 更新 `proxy.Count`.
6. 更新 `proxy.Radius`.
7. 返回 `proxy`.

### 代码注解

- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[DistanceProxy](DistanceProxy.md), [FP](FP.md), [FVector2](FVector2.md), [FixedArray8](FixedArray8.md), [PhysicsConstants](PhysicsConstants.md)

## Weight2

- 签名:

```csharp
public static FVector2 Weight2(FP a1, FVector2 w1, FP a2, FVector2 w2)
```

- 源码位置: [Collision/DistanceFunc.cs:249](../Collision/DistanceFunc.cs)
- 返回值: `[FVector2](FVector2.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `a1` | [FP](FP.md) | 调用方传入的业务参数。 |
| `w1` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |
| `a2` | [FP](FP.md) | 调用方传入的业务参数。 |
| `w2` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |

### 伪代码

1. 返回 `new FVector2(a1 * w1.X + a2 * w2.X, a1 * w1.Y + a2 * w2.Y)`.

### 代码注解

- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[FP](FP.md), [FVector2](FVector2.md)

## Weight3

- 签名:

```csharp
public static FVector2 Weight3(FP a1, FVector2 w1, FP a2, FVector2 w2, FP a3, FVector2 w3)
```

- 源码位置: [Collision/DistanceFunc.cs:258](../Collision/DistanceFunc.cs)
- 返回值: `[FVector2](FVector2.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `a1` | [FP](FP.md) | 调用方传入的业务参数。 |
| `w1` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |
| `a2` | [FP](FP.md) | 调用方传入的业务参数。 |
| `w2` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |
| `a3` | [FP](FP.md) | 调用方传入的业务参数。 |
| `w3` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |

### 伪代码

1. 返回 `new FVector2(a1 * w1.X + a2 * w2.X + a3 * w3.X, a1 * w1.Y + a2 * w2.Y + a3 * w3.Y)`.

### 代码注解

- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[FP](FP.md), [FVector2](FVector2.md)

## FindSupport

- 签名:

```csharp
public static int FindSupport(in DistanceProxy proxy, in FVector2 direction)
```

- 源码位置: [Collision/DistanceFunc.cs:267](../Collision/DistanceFunc.cs)
- 返回值: `int`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `proxy` | in [DistanceProxy](DistanceProxy.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `direction` | in [FVector2](FVector2.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |

### 伪代码

1. 更新 `int bestIndex`.
2. 更新 `FP bestValue`.
3. 循环处理 `for (int i = 1; i < proxy.Count; ++i)`.
4. 更新 `FP value`.
5. 如果满足 `value > bestValue`，进入条件分支。
6. 更新 `bestIndex`.
7. 更新 `bestValue`.
8. 返回 `bestIndex`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[B2Math](B2Math.md), [DistanceProxy](DistanceProxy.md), [FP](FP.md), [FVector2](FVector2.md)

## MakeSimplexFromCache

- 签名:

```csharp
private static Simplex MakeSimplexFromCache( in DistanceCache cache, in DistanceProxy proxyA, in Transform transformA, in DistanceProxy proxyB, in Transform transformB)
```

- 源码位置: [Collision/DistanceFunc.cs:291](../Collision/DistanceFunc.cs)
- 返回值: `[Simplex](Simplex.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `cache` | in [DistanceCache](DistanceCache.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `proxyA` | in [DistanceProxy](DistanceProxy.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `transformA` | in [Transform](Transform.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `proxyB` | in [DistanceProxy](DistanceProxy.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `transformB` | in [Transform](Transform.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |

### 伪代码

1. 更新 `Simplex s`.
2. 更新 `s.Count`.
3. 更新 `ref var vertices`.
4. 循环处理 `for (int i = 0; i < s.Count; ++i)`.
5. 更新 `ref SimplexVertex v`.
6. 更新 `v.IndexA`.
7. 更新 `v.IndexB`.
8. 更新 `FVector2 wALocal`.
9. 更新 `FVector2 wBLocal`.
10. 更新 `v.WA`.
11. 更新 `v.WB`.
12. 更新 `v.W`.
13. 更新 `v.A`.
14. 如果满足 `s.Count == 0`，进入条件分支。

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[B2Math](B2Math.md), [DistanceCache](DistanceCache.md), [DistanceProxy](DistanceProxy.md), [FP](FP.md), [FVector2](FVector2.md), [Simplex](Simplex.md), [SimplexVertex](SimplexVertex.md), [Transform](Transform.md)

## MakeSimplexCache

- 签名:

```csharp
public static void MakeSimplexCache(ref DistanceCache cache, ref Simplex simplex)
```

- 源码位置: [Collision/DistanceFunc.cs:337](../Collision/DistanceFunc.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `cache` | ref [DistanceCache](DistanceCache.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| `simplex` | ref [Simplex](Simplex.md) | `ref` 参数，方法会直接读写调用方传入的值。 |

### 伪代码

1. 更新 `cache.Count`.
2. 更新 `ref var vertices`.
3. 循环处理 `for (int i = 0; i < simplex.Count; ++i)`.
4. 更新 `cache.IndexA[i]`.
5. 更新 `cache.IndexB[i]`.

### 代码注解

- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[DistanceCache](DistanceCache.md), [Simplex](Simplex.md)

## ComputeSimplexSearchDirection

- 签名:

```csharp
public static FVector2 ComputeSimplexSearchDirection(ref Simplex simplex)
```

- 源码位置: [Collision/DistanceFunc.cs:352](../Collision/DistanceFunc.cs)
- 返回值: `[FVector2](FVector2.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `simplex` | ref [Simplex](Simplex.md) | `ref` 参数，方法会直接读写调用方传入的值。 |

### 伪代码

1. 调用 `switch(...)`.
2. 执行 `case 1:`.
3. 返回 `B2Math.Neg(simplex.V1.W)`.
4. 执行 `case 2:`.
5. 更新 `FVector2 e12`.
6. 更新 `FP sgn`.
7. 如果满足 `sgn > FP.Zero`，进入条件分支。
8. 返回 `B2Math.LeftPerp(e12)`.
9. 执行 `else`.
10. 返回 `B2Math.RightPerp(e12)`.
11. 执行 `default:`.
12. 返回 `FVector2.Zero`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[B2Math](B2Math.md), [FP](FP.md), [FVector2](FVector2.md), [Simplex](Simplex.md)

## ComputeSimplexClosestPoint

- 签名:

```csharp
public static FVector2 ComputeSimplexClosestPoint(ref Simplex s)
```

- 源码位置: [Collision/DistanceFunc.cs:382](../Collision/DistanceFunc.cs)
- 返回值: `[FVector2](FVector2.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `s` | ref [Simplex](Simplex.md) | `ref` 参数，方法会直接读写调用方传入的值。 |

### 伪代码

1. 调用 `switch(...)`.
2. 执行 `case 0:`.
3. 返回 `FVector2.Zero`.
4. 执行 `case 1:`.
5. 返回 `s.V1.W`.
6. 执行 `case 2:`.
7. 返回 `Weight2(s.V1.A, s.V1.W, s.V2.A, s.V2.W)`.
8. 执行 `case 3:`.
9. 返回 `FVector2.Zero`.
10. 执行 `default:`.
11. 返回 `FVector2.Zero`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[FVector2](FVector2.md), [Simplex](Simplex.md)

## ComputeSimplexWitnessPoints

- 签名:

```csharp
public static void ComputeSimplexWitnessPoints(out FVector2 a, out FVector2 b, ref Simplex s)
```

- 源码位置: [Collision/DistanceFunc.cs:407](../Collision/DistanceFunc.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `a` | out [FVector2](FVector2.md) | `out` 参数，方法会在返回前写入结果。 |
| `b` | out [FVector2](FVector2.md) | `out` 参数，方法会在返回前写入结果。 |
| `s` | ref [Simplex](Simplex.md) | `ref` 参数，方法会直接读写调用方传入的值。 |

### 伪代码

1. 调用 `switch(...)`.
2. 执行 `case 0:`.
3. 更新 `a`.
4. 更新 `b`.
5. 执行 `break;`.
6. 执行 `case 1:`.
7. 更新 `a`.
8. 更新 `b`.
9. 执行 `break;`.
10. 执行 `case 2:`.
11. 更新 `a`.
12. 更新 `b`.
13. 执行 `break;`.
14. 执行 `case 3:`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[FVector2](FVector2.md), [Simplex](Simplex.md)

## SolveSimplex2

- 签名:

```csharp
public static void SolveSimplex2(ref Simplex s)
```

- 源码位置: [Collision/DistanceFunc.cs:442](../Collision/DistanceFunc.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `s` | ref [Simplex](Simplex.md) | `ref` 参数，方法会直接读写调用方传入的值。 |

### 伪代码

1. 更新 `FVector2 w1`.
2. 更新 `FVector2 w2`.
3. 更新 `FVector2 e12`.
4. 更新 `FP d12_2`.
5. 如果满足 `d12_2 <= FP.Zero`，进入条件分支。
6. 更新 `s.V1.A`.
7. 更新 `s.Count`.
8. 返回 `void`.
9. 更新 `FP d12_1`.
10. 如果满足 `d12_1 <= FP.Zero`，进入条件分支。
11. 更新 `s.V2.A`.
12. 更新 `s.Count`.
13. 更新 `s.V1`.
14. 返回 `void`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[B2Math](B2Math.md), [FP](FP.md), [FVector2](FVector2.md), [Simplex](Simplex.md)

## SolveSimplex3

- 签名:

```csharp
public static void SolveSimplex3(ref Simplex s)
```

- 源码位置: [Collision/DistanceFunc.cs:475](../Collision/DistanceFunc.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `s` | ref [Simplex](Simplex.md) | `ref` 参数，方法会直接读写调用方传入的值。 |

### 伪代码

1. 更新 `FVector2 w1`.
2. 更新 `FVector2 w2`.
3. 更新 `FVector2 w3`.
4. 更新 `FVector2 e12`.
5. 更新 `FP w1e12`.
6. 更新 `FP w2e12`.
7. 更新 `FP d12_1`.
8. 更新 `FP d12_2`.
9. 更新 `FVector2 e13`.
10. 更新 `FP w1e13`.
11. 更新 `FP w3e13`.
12. 更新 `FP d13_1`.
13. 更新 `FP d13_2`.
14. 更新 `FVector2 e23`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[B2Math](B2Math.md), [FP](FP.md), [FVector2](FVector2.md), [Simplex](Simplex.md)

## ShapeDistance

- 签名:

```csharp
public static DistanceOutput ShapeDistance(ref DistanceCache cache, in DistanceInput input)
```

- 源码位置: [Collision/DistanceFunc.cs:568](../Collision/DistanceFunc.cs)
- 返回值: `[DistanceOutput](DistanceOutput.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `cache` | ref [DistanceCache](DistanceCache.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| `input` | in [DistanceInput](DistanceInput.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |

### 伪代码

1. 更新 `DistanceOutput output`.
2. 更新 `ref readonly DistanceProxy proxyA`.
3. 更新 `ref readonly DistanceProxy proxyB`.
4. 更新 `Transform transformA`.
5. 更新 `Transform transformB`.
6. 更新 `Simplex simplex`.
7. 更新 `ref var vertices`.
8. 更新 `const int k_maxIters`.
9. 更新 `FixedArray3<int> saveA`.
10. 更新 `FixedArray3<int> saveB`.
11. 更新 `int iter`.
12. 循环处理 `while (iter < k_maxIters)`.
13. 更新 `int saveCount`.
14. 循环处理 `for (int i = 0; i < saveCount; ++i)`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[B2Math](B2Math.md), [DistanceCache](DistanceCache.md), [DistanceInput](DistanceInput.md), [DistanceOutput](DistanceOutput.md), [DistanceProxy](DistanceProxy.md), [FP](FP.md), [FVector2](FVector2.md), [FixedArray3](FixedArray3.md), [Simplex](Simplex.md), [SimplexVertex](SimplexVertex.md), [Transform](Transform.md)

## ShapeCast

- 签名:

```csharp
public static CastOutput ShapeCast(in ShapeCastPairInput input)
```

- 源码位置: [Collision/DistanceFunc.cs:691](../Collision/DistanceFunc.cs)
- 返回值: `[CastOutput](CastOutput.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `input` | in [ShapeCastPairInput](ShapeCastPairInput.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |

### 伪代码

1. 更新 `CastOutput output`.
2. 更新 `output.Fraction`.
3. 更新 `ref readonly DistanceProxy proxyA`.
4. 更新 `Transform xfA`.
5. 更新 `Transform xfB`.
6. 更新 `Transform xf`.
7. 更新 `DistanceProxy proxyB`.
8. 更新 `proxyB.Count`.
9. 更新 `proxyB.Radius`.
10. 循环处理 `for (int i = 0; i < proxyB.Count; ++i)`.
11. 更新 `proxyB.Points[i]`.
12. 更新 `FP radius`.
13. 更新 `FVector2 r`.
14. 更新 `FP lambda`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[B2Math](B2Math.md), [CastOutput](CastOutput.md), [DistanceProxy](DistanceProxy.md), [FP](FP.md), [FVector2](FVector2.md), [PhysicsConstants](PhysicsConstants.md), [ShapeCastPairInput](ShapeCastPairInput.md), [Simplex](Simplex.md), [SimplexVertex](SimplexVertex.md), [Transform](Transform.md)

## MakeSeparationFunction

- 签名:

```csharp
public static SeparationFunction MakeSeparationFunction( in DistanceCache cache, in DistanceProxy proxyA, in Sweep sweepA, in DistanceProxy proxyB, in Sweep sweepB, FP t1)
```

- 源码位置: [Collision/DistanceFunc.cs:823](../Collision/DistanceFunc.cs)
- 返回值: `[SeparationFunction](SeparationFunction.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `cache` | in [DistanceCache](DistanceCache.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `proxyA` | in [DistanceProxy](DistanceProxy.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `sweepA` | in [Sweep](Sweep.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `proxyB` | in [DistanceProxy](DistanceProxy.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `sweepB` | in [Sweep](Sweep.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `t1` | [FP](FP.md) | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `SeparationFunction f`.
2. 更新 `f.ProxyA`.
3. 更新 `f.ProxyB`.
4. 更新 `int count`.
5. 更新 `f.SweepA`.
6. 更新 `f.SweepB`.
7. 更新 `Transform xfA`.
8. 更新 `Transform xfB`.
9. 如果满足 `count == 1`，进入条件分支。
10. 更新 `f.Type`.
11. 更新 `FVector2 localPointA`.
12. 更新 `FVector2 localPointB`.
13. 更新 `FVector2 pointA`.
14. 更新 `FVector2 pointB`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[B2Math](B2Math.md), [DistanceCache](DistanceCache.md), [DistanceProxy](DistanceProxy.md), [FP](FP.md), [FVector2](FVector2.md), [SeparationFunction](SeparationFunction.md), [SeparationType](SeparationType.md), [Sweep](Sweep.md), [Transform](Transform.md)

## FindMinSeparation

- 签名:

```csharp
private static FP FindMinSeparation(in SeparationFunction f, out int indexA, out int indexB, FP t)
```

- 源码位置: [Collision/DistanceFunc.cs:915](../Collision/DistanceFunc.cs)
- 返回值: `[FP](FP.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `f` | in [SeparationFunction](SeparationFunction.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `indexA` | out int | `out` 参数，方法会在返回前写入结果。 |
| `indexB` | out int | `out` 参数，方法会在返回前写入结果。 |
| `t` | [FP](FP.md) | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `Transform xfA`.
2. 更新 `Transform xfB`.
3. 调用 `switch(...)`.
4. 执行 `case SeparationType.PointsType:`.
5. 更新 `FVector2 axisA`.
6. 更新 `FVector2 axisB`.
7. 更新 `indexA`.
8. 更新 `indexB`.
9. 更新 `FVector2 localPointA`.
10. 更新 `FVector2 localPointB`.
11. 更新 `FVector2 pointA`.
12. 更新 `FVector2 pointB`.
13. 更新 `FP separation`.
14. 返回 `separation`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[B2Math](B2Math.md), [FP](FP.md), [FVector2](FVector2.md), [SeparationFunction](SeparationFunction.md), [SeparationType](SeparationType.md), [Transform](Transform.md)

## EvaluateSeparation

- 签名:

```csharp
public static FP EvaluateSeparation(in SeparationFunction f, int indexA, int indexB, FP t)
```

- 源码位置: [Collision/DistanceFunc.cs:985](../Collision/DistanceFunc.cs)
- 返回值: `[FP](FP.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `f` | in [SeparationFunction](SeparationFunction.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `indexA` | int | 句柄或标识，用于定位存储记录。 |
| `indexB` | int | 句柄或标识，用于定位存储记录。 |
| `t` | [FP](FP.md) | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `Transform xfA`.
2. 更新 `Transform xfB`.
3. 调用 `switch(...)`.
4. 执行 `case SeparationType.PointsType:`.
5. 更新 `FVector2 localPointA`.
6. 更新 `FVector2 localPointB`.
7. 更新 `FVector2 pointA`.
8. 更新 `FVector2 pointB`.
9. 更新 `FP separation`.
10. 返回 `separation`.
11. 执行 `case SeparationType.FaceAType:`.
12. 更新 `FVector2 normal`.
13. 更新 `FVector2 pointA`.
14. 更新 `FVector2 localPointB`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[B2Math](B2Math.md), [FP](FP.md), [FVector2](FVector2.md), [SeparationFunction](SeparationFunction.md), [SeparationType](SeparationType.md), [Transform](Transform.md)

## TimeOfImpact

- 签名:

```csharp
public static TOIOutput TimeOfImpact(in TOIInput input)
```

- 源码位置: [Collision/DistanceFunc.cs:1037](../Collision/DistanceFunc.cs)
- 返回值: `[TOIOutput](TOIOutput.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `input` | in [TOIInput](TOIInput.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |

### 伪代码

1. 执行 `TOIOutput output;`.
2. 更新 `output.State`.
3. 更新 `output.T`.
4. 更新 `ref readonly DistanceProxy proxyA`.
5. 更新 `ref readonly DistanceProxy proxyB`.
6. 更新 `ref readonly Sweep sweepA`.
7. 更新 `ref readonly Sweep sweepB`.
8. 更新 `FP tMax`.
9. 更新 `FP totalRadius`.
10. 更新 `FP target`.
11. 更新 `FP tolerance`.
12. 更新 `FP t1`.
13. 更新 `const int k_maxIterations`.
14. 更新 `int iter`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[DistanceCache](DistanceCache.md), [DistanceInput](DistanceInput.md), [DistanceOutput](DistanceOutput.md), [DistanceProxy](DistanceProxy.md), [FP](FP.md), [PhysicsConstants](PhysicsConstants.md), [SeparationFunction](SeparationFunction.md), [Sweep](Sweep.md), [TOIInput](TOIInput.md), [TOIOutput](TOIOutput.md), [TOIState](TOIState.md), [Transform](Transform.md)
