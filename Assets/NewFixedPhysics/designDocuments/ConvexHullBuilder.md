# ConvexHullBuilder

## 开头综述

- 类型: `class`
- 命名空间: `CustomECS.Physics`
- 说明: 凸包计算。提供从点集构建凸包、验证凸包、以及快捷创建 [Polygon](Polygon.md) 的工厂方法。 全部方法仅在 Shape 创建时调用 (一次性), 非热路径。 行为参考: FixedBox2DV3/Collision/Geometry/Geometry.cs (仅作行为对照, 按 M02 计划重新实现)。
- 源码位置:
  - [Geometry/ConvexHull.cs:32](../Geometry/ConvexHull.cs)

### 字段与属性概览

未检测到显式字段或属性。

### 方法参数总览

| 方法 | 参数 | 类型 | 注解 |
|---|---|---|---|
| [RecurseHull](#recursehull) | `p1` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |
| [RecurseHull](#recursehull) | `p2` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |
| [RecurseHull](#recursehull) | `ps` | Span<[FVector2](FVector2.md)> | 调用方传入的业务参数。 |
| [RecurseHull](#recursehull) | `count` | int | 数量、容量或边界参数。 |
| [ComputeHull](#computehull) | `points` | Span<[FVector2](FVector2.md)> | 调用方传入的业务参数。 |
| [ComputeHull](#computehull) | `count` | int | 数量、容量或边界参数。 |
| [ValidateHull](#validatehull) | `hull` | [Hull](Hull.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [ComputePolygonCentroid](#computepolygoncentroid) | `vertices` | Span<[FVector2](FVector2.md)> | 调用方传入的业务参数。 |
| [ComputePolygonCentroid](#computepolygoncentroid) | `count` | int | 数量、容量或边界参数。 |
| [MakePolygon](#makepolygon) | `hull` | [Hull](Hull.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [MakePolygon](#makepolygon) | `radius` | [FP](FP.md) | 调用方传入的业务参数。 |
| [MakeOffsetPolygon](#makeoffsetpolygon) | `hull` | [Hull](Hull.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [MakeOffsetPolygon](#makeoffsetpolygon) | `radius` | [FP](FP.md) | 调用方传入的业务参数。 |
| [MakeOffsetPolygon](#makeoffsetpolygon) | `transform` | [Transform](Transform.md) | 调用方传入的业务参数。 |
| [MakeSquare](#makesquare) | `h` | [FP](FP.md) | 调用方传入的业务参数。 |
| [MakeBox](#makebox) | `hx` | [FP](FP.md) | 调用方传入的业务参数。 |
| [MakeBox](#makebox) | `hy` | [FP](FP.md) | 调用方传入的业务参数。 |
| [MakeRoundedBox](#makeroundedbox) | `hx` | [FP](FP.md) | 调用方传入的业务参数。 |
| [MakeRoundedBox](#makeroundedbox) | `hy` | [FP](FP.md) | 调用方传入的业务参数。 |
| [MakeRoundedBox](#makeroundedbox) | `radius` | [FP](FP.md) | 调用方传入的业务参数。 |
| [MakeOffsetBox](#makeoffsetbox) | `hx` | [FP](FP.md) | 调用方传入的业务参数。 |
| [MakeOffsetBox](#makeoffsetbox) | `hy` | [FP](FP.md) | 调用方传入的业务参数。 |
| [MakeOffsetBox](#makeoffsetbox) | `center` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |
| [MakeOffsetBox](#makeoffsetbox) | `rotation` | [Rot](Rot.md) | 调用方传入的业务参数。 |
| [TransformPolygon](#transformpolygon) | `transform` | [Transform](Transform.md) | 调用方传入的业务参数。 |
| [TransformPolygon](#transformpolygon) | `polygon` | [Polygon](Polygon.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |

### 内部引用

[FP](FP.md), [FVector2](FVector2.md), [Hull](Hull.md), [Polygon](Polygon.md), [Rot](Rot.md), [Transform](Transform.md)

## RecurseHull

- 签名:

```csharp
public static Hull RecurseHull(FVector2 p1, FVector2 p2, Span<FVector2> ps, int count)
```

- 源码位置: [Geometry/ConvexHull.cs:33](../Geometry/ConvexHull.cs)
- 返回值: `[Hull](Hull.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `p1` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |
| `p2` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |
| `ps` | Span<[FVector2](FVector2.md)> | 调用方传入的业务参数。 |
| `count` | int | 数量、容量或边界参数。 |

### 伪代码

1. 更新 `Hull hull`.
2. 更新 `hull.Count`.
3. 如果满足 `count == 0`，进入条件分支。
4. 返回 `hull`.
5. 更新 `FVector2 e`.
6. 更新 `Span<FVector2> rightPoints`.
7. 更新 `int rightCount`.
8. 更新 `int bestIndex`.
9. 更新 `FP bestDistance`.
10. 如果满足 `bestDistance > FP.Zero`，进入条件分支。
11. 更新 `rightPoints[rightCount++]`.
12. 循环处理 `for (int i = 1; i < count; ++i)`.
13. 更新 `FP distance`.
14. 如果满足 `distance > bestDistance`，进入条件分支。

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[B2Math](B2Math.md), [FP](FP.md), [FVector2](FVector2.md), [Hull](Hull.md), [PhysicsConstants](PhysicsConstants.md)

## ComputeHull

- 签名:

```csharp
public static Hull ComputeHull(Span<FVector2> points, int count)
```

- 源码位置: [Geometry/ConvexHull.cs:92](../Geometry/ConvexHull.cs)
- 返回值: `[Hull](Hull.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `points` | Span<[FVector2](FVector2.md)> | 调用方传入的业务参数。 |
| `count` | int | 数量、容量或边界参数。 |

### 伪代码

1. 更新 `Hull hull`.
2. 更新 `hull.Count`.
3. 如果满足 `count < 3 || count > PhysicsConstants.MaxPolygonVertices`，进入条件分支。
4. 返回 `hull`.
5. 更新 `count`.
6. 更新 `AABB aabb`.
7. 调用 `FVector2(...)`.
8. 调用 `FVector2(...)`.
9. 更新 `Span<FVector2> ps`.
10. 更新 `int n`.
11. 更新 `FP linearSlop`.
12. 更新 `FP tolSqr`.
13. 循环处理 `for (int i = 0; i < count; ++i)`.
14. 更新 `aabb.LowerBound`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[AABB](AABB.md), [B2Math](B2Math.md), [FP](FP.md), [FVector2](FVector2.md), [Hull](Hull.md), [PhysicsConstants](PhysicsConstants.md)

## ValidateHull

- 签名:

```csharp
public static bool ValidateHull(in Hull hull)
```

- 源码位置: [Geometry/ConvexHull.cs:251](../Geometry/ConvexHull.cs)
- 返回值: `bool`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `hull` | in [Hull](Hull.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |

### 伪代码

1. 如果满足 `hull.Count < 3 || PhysicsConstants.MaxPolygonVertices < hull.Count`，进入条件分支。
2. 返回 `false`.
3. 循环处理 `for (int i = 0; i < hull.Count; ++i)`.
4. 更新 `int i1`.
5. 更新 `int i2`.
6. 更新 `FVector2 p`.
7. 更新 `FVector2 e`.
8. 循环处理 `for (int j = 0; j < hull.Count; ++j)`.
9. 如果满足 `j == i1 || j == i2`，进入条件分支。
10. 执行 `continue;`.
11. 更新 `FP distance`.
12. 如果满足 `distance >= FP.Zero`，进入条件分支。
13. 返回 `false`.
14. 更新 `FP linearSlopVal`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[B2Math](B2Math.md), [FP](FP.md), [FVector2](FVector2.md), [Hull](Hull.md), [PhysicsConstants](PhysicsConstants.md)

## ComputePolygonCentroid

- 签名:

```csharp
public static FVector2 ComputePolygonCentroid(Span<FVector2> vertices, int count)
```

- 源码位置: [Geometry/ConvexHull.cs:302](../Geometry/ConvexHull.cs)
- 返回值: `[FVector2](FVector2.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `vertices` | Span<[FVector2](FVector2.md)> | 调用方传入的业务参数。 |
| `count` | int | 数量、容量或边界参数。 |

### 伪代码

1. 更新 `FVector2 center`.
2. 更新 `FP area`.
3. 更新 `FVector2 origin`.
4. 更新 `FP inv3`.
5. 循环处理 `for (int i = 1; i < count - 1; ++i)`.
6. 更新 `FVector2 e1`.
7. 更新 `FVector2 e2`.
8. 更新 `FP a`.
9. 更新 `center`.
10. 更新 `area +`.
11. 更新 `FP invArea`.
12. 更新 `center.X *`.
13. 更新 `center.Y *`.
14. 更新 `center`.

### 代码注解

- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[B2Math](B2Math.md), [FP](FP.md), [FVector2](FVector2.md)

## MakePolygon

- 签名:

```csharp
public static Polygon MakePolygon(in Hull hull, FP radius)
```

- 源码位置: [Geometry/ConvexHull.cs:336](../Geometry/ConvexHull.cs)
- 返回值: `[Polygon](Polygon.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `hull` | in [Hull](Hull.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `radius` | [FP](FP.md) | 调用方传入的业务参数。 |

### 伪代码

1. 如果满足 `hull.Count < 3`，进入条件分支。
2. 返回 `MakeSquare(FP.Half)`.
3. 更新 `Polygon shape`.
4. 更新 `shape.Count`.
5. 更新 `shape.Radius`.
6. 循环处理 `for (int i = 0; i < shape.Count; ++i)`.
7. 更新 `shape.Vertices[i]`.
8. 循环处理 `for (int i = 0; i < shape.Count; ++i)`.
9. 更新 `int i1`.
10. 更新 `int i2`.
11. 更新 `FVector2 edge`.
12. 更新 `shape.Normals[i]`.
13. 更新 `shape.Centroid`.
14. 返回 `shape`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[B2Math](B2Math.md), [FP](FP.md), [FVector2](FVector2.md), [Hull](Hull.md), [Polygon](Polygon.md)

## MakeOffsetPolygon

- 签名:

```csharp
public static Polygon MakeOffsetPolygon(in Hull hull, FP radius, Transform transform)
```

- 源码位置: [Geometry/ConvexHull.cs:371](../Geometry/ConvexHull.cs)
- 返回值: `[Polygon](Polygon.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `hull` | in [Hull](Hull.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `radius` | [FP](FP.md) | 调用方传入的业务参数。 |
| `transform` | [Transform](Transform.md) | 调用方传入的业务参数。 |

### 伪代码

1. 如果满足 `hull.Count < 3`，进入条件分支。
2. 返回 `MakeSquare(FP.Half)`.
3. 更新 `Polygon shape`.
4. 更新 `shape.Count`.
5. 更新 `shape.Radius`.
6. 循环处理 `for (int i = 0; i < shape.Count; ++i)`.
7. 更新 `shape.Vertices[i]`.
8. 循环处理 `for (int i = 0; i < shape.Count; ++i)`.
9. 更新 `int i1`.
10. 更新 `int i2`.
11. 更新 `FVector2 edge`.
12. 更新 `shape.Normals[i]`.
13. 更新 `shape.Centroid`.
14. 返回 `shape`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[B2Math](B2Math.md), [FP](FP.md), [FVector2](FVector2.md), [Hull](Hull.md), [Polygon](Polygon.md), [Transform](Transform.md)

## MakeSquare

- 签名:

```csharp
public static Polygon MakeSquare(FP h)
```

- 源码位置: [Geometry/ConvexHull.cs:405](../Geometry/ConvexHull.cs)
- 返回值: `[Polygon](Polygon.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `h` | [FP](FP.md) | 调用方传入的业务参数。 |

### 伪代码

1. 返回 `MakeBox(h, h)`.

### 代码注解

- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[FP](FP.md), [Polygon](Polygon.md)

## MakeBox

- 签名:

```csharp
public static Polygon MakeBox(FP hx, FP hy)
```

- 源码位置: [Geometry/ConvexHull.cs:417](../Geometry/ConvexHull.cs)
- 返回值: `[Polygon](Polygon.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `hx` | [FP](FP.md) | 调用方传入的业务参数。 |
| `hy` | [FP](FP.md) | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `Polygon shape`.
2. 更新 `shape.Count`.
3. 更新 `shape.Vertices[0]`.
4. 更新 `shape.Vertices[1]`.
5. 更新 `shape.Vertices[2]`.
6. 更新 `shape.Vertices[3]`.
7. 更新 `shape.Normals[0]`.
8. 更新 `shape.Normals[1]`.
9. 更新 `shape.Normals[2]`.
10. 更新 `shape.Normals[3]`.
11. 更新 `shape.Radius`.
12. 更新 `shape.Centroid`.
13. 返回 `shape`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[FP](FP.md), [FVector2](FVector2.md), [Polygon](Polygon.md)

## MakeRoundedBox

- 签名:

```csharp
public static Polygon MakeRoundedBox(FP hx, FP hy, FP radius)
```

- 源码位置: [Geometry/ConvexHull.cs:444](../Geometry/ConvexHull.cs)
- 返回值: `[Polygon](Polygon.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `hx` | [FP](FP.md) | 调用方传入的业务参数。 |
| `hy` | [FP](FP.md) | 调用方传入的业务参数。 |
| `radius` | [FP](FP.md) | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `Polygon shape`.
2. 更新 `shape.Radius`.
3. 返回 `shape`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[FP](FP.md), [Polygon](Polygon.md)

## MakeOffsetBox

- 签名:

```csharp
public static Polygon MakeOffsetBox(FP hx, FP hy, FVector2 center, Rot rotation)
```

- 源码位置: [Geometry/ConvexHull.cs:461](../Geometry/ConvexHull.cs)
- 返回值: `[Polygon](Polygon.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `hx` | [FP](FP.md) | 调用方传入的业务参数。 |
| `hy` | [FP](FP.md) | 调用方传入的业务参数。 |
| `center` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |
| `rotation` | [Rot](Rot.md) | 调用方传入的业务参数。 |

### 伪代码

1. 执行 `Transform xf;`.
2. 更新 `xf.P`.
3. 更新 `xf.Q`.
4. 更新 `Polygon shape`.
5. 更新 `shape.Count`.
6. 更新 `shape.Vertices[0]`.
7. 更新 `shape.Vertices[1]`.
8. 更新 `shape.Vertices[2]`.
9. 更新 `shape.Vertices[3]`.
10. 更新 `shape.Normals[0]`.
11. 更新 `shape.Normals[1]`.
12. 更新 `shape.Normals[2]`.
13. 更新 `shape.Normals[3]`.
14. 更新 `shape.Radius`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[B2Math](B2Math.md), [FP](FP.md), [FVector2](FVector2.md), [Polygon](Polygon.md), [Rot](Rot.md), [Transform](Transform.md)

## TransformPolygon

- 签名:

```csharp
public static Polygon TransformPolygon(Transform transform, in Polygon polygon)
```

- 源码位置: [Geometry/ConvexHull.cs:493](../Geometry/ConvexHull.cs)
- 返回值: `[Polygon](Polygon.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `transform` | [Transform](Transform.md) | 调用方传入的业务参数。 |
| `polygon` | in [Polygon](Polygon.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |

### 伪代码

1. 更新 `Polygon p`.
2. 循环处理 `for (int i = 0; i < p.Count; ++i)`.
3. 更新 `p.Vertices[i]`.
4. 更新 `p.Normals[i]`.
5. 更新 `p.Centroid`.
6. 返回 `p`.

### 代码注解

- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[B2Math](B2Math.md), [Polygon](Polygon.md), [Transform](Transform.md)
