# ManifoldFunc

## 开头综述

- 类型: `class`
- 命名空间: `CustomECS.Physics`
- 说明: 碰撞流形生成函数集: 12 种形状对的 NarrowPhase 接触流形计算 (圆/胶囊/线段/多边形/链段)。 供 [CollideDispatch](CollideDispatch.md) 分发表调用, Burst 兼容。
- 源码位置:
  - [Collision/ManifoldFunc.cs:26](../Collision/ManifoldFunc.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `NormalType` | enum | 数据成员，供类型方法读取或更新。 |
| `ChainSegmentParams` | struct | 数据成员，供类型方法读取或更新。 |

### 方法参数总览

| 方法 | 参数 | 类型 | 注解 |
|---|---|---|---|
| [MakeId](#makeid) | `a` | int | 调用方传入的业务参数。 |
| [MakeId](#makeid) | `b)` | int | 调用方传入的业务参数。 |
| [MakeCapsule](#makecapsule) | `p1` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |
| [MakeCapsule](#makecapsule) | `p2` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |
| [MakeCapsule](#makecapsule) | `radius` | [FP](FP.md) | 调用方传入的业务参数。 |
| [CollideCircles](#collidecircles) | `circleA` | [Circle](Circle.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [CollideCircles](#collidecircles) | `xfA` | [Transform](Transform.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [CollideCircles](#collidecircles) | `circleB` | [Circle](Circle.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [CollideCircles](#collidecircles) | `xfB` | [Transform](Transform.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [CollideCapsuleAndCircle](#collidecapsuleandcircle) | `capsuleA` | [Capsule](Capsule.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [CollideCapsuleAndCircle](#collidecapsuleandcircle) | `xfA` | [Transform](Transform.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [CollideCapsuleAndCircle](#collidecapsuleandcircle) | `circleB` | [Circle](Circle.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [CollideCapsuleAndCircle](#collidecapsuleandcircle) | `xfB` | [Transform](Transform.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [CollidePolygonAndCircle](#collidepolygonandcircle) | `polygonA` | [Polygon](Polygon.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [CollidePolygonAndCircle](#collidepolygonandcircle) | `xfA` | [Transform](Transform.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [CollidePolygonAndCircle](#collidepolygonandcircle) | `circleB` | [Circle](Circle.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [CollidePolygonAndCircle](#collidepolygonandcircle) | `xfB` | [Transform](Transform.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [CollideCapsules](#collidecapsules) | `capsuleA` | [Capsule](Capsule.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [CollideCapsules](#collidecapsules) | `xfA` | [Transform](Transform.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [CollideCapsules](#collidecapsules) | `capsuleB` | [Capsule](Capsule.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [CollideCapsules](#collidecapsules) | `xfB` | [Transform](Transform.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [CollideSegmentAndCapsule](#collidesegmentandcapsule) | `segmentA` | [Segment](Segment.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [CollideSegmentAndCapsule](#collidesegmentandcapsule) | `xfA` | [Transform](Transform.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [CollideSegmentAndCapsule](#collidesegmentandcapsule) | `capsuleB` | [Capsule](Capsule.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [CollideSegmentAndCapsule](#collidesegmentandcapsule) | `xfB` | [Transform](Transform.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [CollidePolygonAndCapsule](#collidepolygonandcapsule) | `polygonA` | [Polygon](Polygon.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [CollidePolygonAndCapsule](#collidepolygonandcapsule) | `xfA` | [Transform](Transform.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [CollidePolygonAndCapsule](#collidepolygonandcapsule) | `capsuleB` | [Capsule](Capsule.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [CollidePolygonAndCapsule](#collidepolygonandcapsule) | `xfB` | [Transform](Transform.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [ClipPolygons](#clippolygons) | `polyA` | [Polygon](Polygon.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [ClipPolygons](#clippolygons) | `polyB` | [Polygon](Polygon.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [ClipPolygons](#clippolygons) | `edgeA` | int | 调用方传入的业务参数。 |
| [ClipPolygons](#clippolygons) | `edgeB` | int | 调用方传入的业务参数。 |
| [ClipPolygons](#clippolygons) | `flip` | bool | 调用方传入的业务参数。 |
| [FindMaxSeparation](#findmaxseparation) | `edgeIndex` | int | `out` 参数，方法会在返回前写入结果。 |
| [FindMaxSeparation](#findmaxseparation) | `poly1` | [Polygon](Polygon.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [FindMaxSeparation](#findmaxseparation) | `poly2` | [Polygon](Polygon.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [CollidePolygons](#collidepolygons) | `polygonA` | [Polygon](Polygon.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [CollidePolygons](#collidepolygons) | `xfA` | [Transform](Transform.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [CollidePolygons](#collidepolygons) | `polygonB` | [Polygon](Polygon.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [CollidePolygons](#collidepolygons) | `xfB` | [Transform](Transform.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [CollideSegmentAndCircle](#collidesegmentandcircle) | `segmentA` | [Segment](Segment.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [CollideSegmentAndCircle](#collidesegmentandcircle) | `xfA` | [Transform](Transform.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [CollideSegmentAndCircle](#collidesegmentandcircle) | `circleB` | [Circle](Circle.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [CollideSegmentAndCircle](#collidesegmentandcircle) | `xfB` | [Transform](Transform.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [CollideSegmentAndPolygon](#collidesegmentandpolygon) | `segmentA` | [Segment](Segment.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [CollideSegmentAndPolygon](#collidesegmentandpolygon) | `xfA` | [Transform](Transform.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [CollideSegmentAndPolygon](#collidesegmentandpolygon) | `polygonB` | [Polygon](Polygon.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [CollideSegmentAndPolygon](#collidesegmentandpolygon) | `xfB` | [Transform](Transform.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [CollideChainSegmentAndCircle](#collidechainsegmentandcircle) | `segmentA` | [ChainSegment](ChainSegment.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [CollideChainSegmentAndCircle](#collidechainsegmentandcircle) | `xfA` | [Transform](Transform.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [CollideChainSegmentAndCircle](#collidechainsegmentandcircle) | `circleB` | [Circle](Circle.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [CollideChainSegmentAndCircle](#collidechainsegmentandcircle) | `xfB` | [Transform](Transform.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [CollideChainSegmentAndCapsule](#collidechainsegmentandcapsule) | `segmentA` | [ChainSegment](ChainSegment.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [CollideChainSegmentAndCapsule](#collidechainsegmentandcapsule) | `xfA` | [Transform](Transform.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [CollideChainSegmentAndCapsule](#collidechainsegmentandcapsule) | `capsuleB` | [Capsule](Capsule.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [CollideChainSegmentAndCapsule](#collidechainsegmentandcapsule) | `xfB` | [Transform](Transform.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [CollideChainSegmentAndCapsule](#collidechainsegmentandcapsule) | `cache` | [DistanceCache](DistanceCache.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [ClipSegments](#clipsegments) | `a1` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |
| [ClipSegments](#clipsegments) | `a2` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |
| [ClipSegments](#clipsegments) | `b1` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |
| [ClipSegments](#clipsegments) | `b2` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |
| [ClipSegments](#clipsegments) | `normal` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |
| [ClipSegments](#clipsegments) | `ra` | [FP](FP.md) | 调用方传入的业务参数。 |
| [ClipSegments](#clipsegments) | `rb` | [FP](FP.md) | 调用方传入的业务参数。 |
| [ClipSegments](#clipsegments) | `id1` | ushort | 调用方传入的业务参数。 |
| [ClipSegments](#clipsegments) | `id2` | ushort | 调用方传入的业务参数。 |
| [ClassifyNormal](#classifynormal) | `params` | [ChainSegmentParams](ChainSegmentParams.md) | 调用方传入的业务参数。 |
| [ClassifyNormal](#classifynormal) | `normal` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |
| [CollideChainSegmentAndPolygon](#collidechainsegmentandpolygon) | `segmentA` | [ChainSegment](ChainSegment.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [CollideChainSegmentAndPolygon](#collidechainsegmentandpolygon) | `xfA` | [Transform](Transform.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [CollideChainSegmentAndPolygon](#collidechainsegmentandpolygon) | `polygonB` | [Polygon](Polygon.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [CollideChainSegmentAndPolygon](#collidechainsegmentandpolygon) | `xfB` | [Transform](Transform.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [CollideChainSegmentAndPolygon](#collidechainsegmentandpolygon) | `cache` | [DistanceCache](DistanceCache.md) | `ref` 参数，方法会直接读写调用方传入的值。 |

### 内部引用

[Capsule](Capsule.md), [ChainSegment](ChainSegment.md), [ChainSegmentParams](ChainSegmentParams.md), [Circle](Circle.md), [CollideDispatch](CollideDispatch.md), [DistanceCache](DistanceCache.md), [FP](FP.md), [FVector2](FVector2.md), [Manifold](Manifold.md), [NormalType](NormalType.md), [Polygon](Polygon.md), [Segment](Segment.md), [Transform](Transform.md)

## MakeId

- 签名:

```csharp
public static ushort MakeId(int a, int b) => (ushort)(((byte)a << 8) | (byte)b);
```

- 源码位置: [Collision/ManifoldFunc.cs:28](../Collision/ManifoldFunc.cs)
- 返回值: `ushort`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `a` | int | 调用方传入的业务参数。 |
| `b)` | int | 调用方传入的业务参数。 |

### 伪代码

1. 声明式成员，具体实现由调用方、接口实现或外部系统提供。

### 代码注解

- 保持源码顺序执行，对上下文状态产生影响。

## MakeCapsule

编码接触点特征 ID (顶点/边索引高位+低位打包为 ushort)。

- 签名:

```csharp
private static Polygon MakeCapsule(FVector2 p1, FVector2 p2, FP radius)
```

- 源码位置: [Collision/ManifoldFunc.cs:33](../Collision/ManifoldFunc.cs)
- 返回值: `[Polygon](Polygon.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `p1` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |
| `p2` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |
| `radius` | [FP](FP.md) | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `Polygon shape`.
2. 更新 `shape.Vertices[0]`.
3. 更新 `shape.Vertices[1]`.
4. 更新 `shape.Centroid`.
5. 更新 `FVector2 d`.
6. 更新 `FVector2 axis`.
7. 更新 `FVector2 normal`.
8. 更新 `shape.Normals[0]`.
9. 更新 `shape.Normals[1]`.
10. 更新 `shape.Count`.
11. 更新 `shape.Radius`.
12. 返回 `shape`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[B2Math](B2Math.md), [FP](FP.md), [FVector2](FVector2.md), [Polygon](Polygon.md)

## CollideCircles

- 签名:

```csharp
public static Manifold CollideCircles(in Circle circleA, in Transform xfA, in Circle circleB, in Transform xfB)
```

- 源码位置: [Collision/ManifoldFunc.cs:55](../Collision/ManifoldFunc.cs)
- 返回值: `[Manifold](Manifold.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `circleA` | in [Circle](Circle.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `xfA` | in [Transform](Transform.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `circleB` | in [Circle](Circle.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `xfB` | in [Transform](Transform.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |

### 伪代码

1. 更新 `Manifold manifold`.
2. 更新 `Transform xf`.
3. 更新 `FVector2 pointA`.
4. 更新 `FVector2 pointB`.
5. 更新 `var (normal, distance)`.
6. 更新 `FP radiusA`.
7. 更新 `FP radiusB`.
8. 更新 `FP separation`.
9. 如果满足 `separation > PhysicsConstants.SpeculativeDistance`，进入条件分支。
10. 返回 `manifold`.
11. 更新 `FVector2 cA`.
12. 更新 `FVector2 cB`.
13. 更新 `FVector2 contactPointA`.
14. 更新 `manifold.Normal`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[B2Math](B2Math.md), [Circle](Circle.md), [FP](FP.md), [FVector2](FVector2.md), [Manifold](Manifold.md), [ManifoldPoint](ManifoldPoint.md), [PhysicsConstants](PhysicsConstants.md), [Transform](Transform.md)

## CollideCapsuleAndCircle

- 签名:

```csharp
public static Manifold CollideCapsuleAndCircle(in Capsule capsuleA, in Transform xfA, in Circle circleB, in Transform xfB)
```

- 源码位置: [Collision/ManifoldFunc.cs:94](../Collision/ManifoldFunc.cs)
- 返回值: `[Manifold](Manifold.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `capsuleA` | in [Capsule](Capsule.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `xfA` | in [Transform](Transform.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `circleB` | in [Circle](Circle.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `xfB` | in [Transform](Transform.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |

### 伪代码

1. 更新 `Manifold manifold`.
2. 更新 `Transform xf`.
3. 更新 `FVector2 pB`.
4. 更新 `FVector2 p1`.
5. 更新 `FVector2 p2`.
6. 更新 `FVector2 e`.
7. 执行 `FVector2 pA;`.
8. 更新 `FP s1`.
9. 更新 `FP s2`.
10. 如果满足 `s1 < FP.Zero`，进入条件分支。
11. 更新 `pA`.
12. 调用 `if(...)`.
13. 更新 `pA`.
14. 执行 `else`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[B2Math](B2Math.md), [Capsule](Capsule.md), [Circle](Circle.md), [FP](FP.md), [FVector2](FVector2.md), [Manifold](Manifold.md), [ManifoldPoint](ManifoldPoint.md), [PhysicsConstants](PhysicsConstants.md), [Transform](Transform.md)

## CollidePolygonAndCircle

- 签名:

```csharp
public static Manifold CollidePolygonAndCircle(in Polygon polygonA, in Transform xfA, in Circle circleB, in Transform xfB)
```

- 源码位置: [Collision/ManifoldFunc.cs:153](../Collision/ManifoldFunc.cs)
- 返回值: `[Manifold](Manifold.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `polygonA` | in [Polygon](Polygon.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `xfA` | in [Transform](Transform.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `circleB` | in [Circle](Circle.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `xfB` | in [Transform](Transform.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |

### 伪代码

1. 更新 `Manifold manifold`.
2. 更新 `FP speculativeDistance`.
3. 更新 `Transform xf`.
4. 更新 `FVector2 c`.
5. 更新 `FP radiusA`.
6. 更新 `FP radiusB`.
7. 更新 `FP radius`.
8. 更新 `int normalIndex`.
9. 更新 `FP separation`.
10. 更新 `int vertexCount`.
11. 更新 `ref readonly var vertices`.
12. 更新 `ref readonly var normals`.
13. 循环处理 `for (int i = 0; i < vertexCount; ++i)`.
14. 更新 `FP s`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[B2Math](B2Math.md), [Circle](Circle.md), [FP](FP.md), [FVector2](FVector2.md), [Manifold](Manifold.md), [ManifoldPoint](ManifoldPoint.md), [PhysicsConstants](PhysicsConstants.md), [Polygon](Polygon.md), [Transform](Transform.md)

## CollideCapsules

- 签名:

```csharp
public static Manifold CollideCapsules(in Capsule capsuleA, in Transform xfA, in Capsule capsuleB, in Transform xfB)
```

- 源码位置: [Collision/ManifoldFunc.cs:265](../Collision/ManifoldFunc.cs)
- 返回值: `[Manifold](Manifold.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `capsuleA` | in [Capsule](Capsule.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `xfA` | in [Transform](Transform.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `capsuleB` | in [Capsule](Capsule.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `xfB` | in [Transform](Transform.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |

### 伪代码

1. 更新 `Polygon polyA`.
2. 更新 `Polygon polyB`.
3. 返回 `CollidePolygons(polyA, xfA, polyB, xfB)`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[Capsule](Capsule.md), [Manifold](Manifold.md), [Polygon](Polygon.md), [Transform](Transform.md)

## CollideSegmentAndCapsule

- 签名:

```csharp
public static Manifold CollideSegmentAndCapsule(in Segment segmentA, in Transform xfA, in Capsule capsuleB, in Transform xfB)
```

- 源码位置: [Collision/ManifoldFunc.cs:276](../Collision/ManifoldFunc.cs)
- 返回值: `[Manifold](Manifold.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `segmentA` | in [Segment](Segment.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `xfA` | in [Transform](Transform.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `capsuleB` | in [Capsule](Capsule.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `xfB` | in [Transform](Transform.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |

### 伪代码

1. 更新 `Polygon polyA`.
2. 更新 `Polygon polyB`.
3. 返回 `CollidePolygons(polyA, xfA, polyB, xfB)`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[Capsule](Capsule.md), [FP](FP.md), [Manifold](Manifold.md), [Polygon](Polygon.md), [Segment](Segment.md), [Transform](Transform.md)

## CollidePolygonAndCapsule

- 签名:

```csharp
public static Manifold CollidePolygonAndCapsule(in Polygon polygonA, in Transform xfA, in Capsule capsuleB, in Transform xfB)
```

- 源码位置: [Collision/ManifoldFunc.cs:287](../Collision/ManifoldFunc.cs)
- 返回值: `[Manifold](Manifold.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `polygonA` | in [Polygon](Polygon.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `xfA` | in [Transform](Transform.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `capsuleB` | in [Capsule](Capsule.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `xfB` | in [Transform](Transform.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |

### 伪代码

1. 更新 `Polygon polyB`.
2. 返回 `CollidePolygons(polygonA, xfA, polyB, xfB)`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[Capsule](Capsule.md), [Manifold](Manifold.md), [Polygon](Polygon.md), [Transform](Transform.md)

## ClipPolygons

- 签名:

```csharp
private static Manifold ClipPolygons(in Polygon polyA, in Polygon polyB, int edgeA, int edgeB, bool flip)
```

- 源码位置: [Collision/ManifoldFunc.cs:297](../Collision/ManifoldFunc.cs)
- 返回值: `[Manifold](Manifold.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `polyA` | in [Polygon](Polygon.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `polyB` | in [Polygon](Polygon.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `edgeA` | int | 调用方传入的业务参数。 |
| `edgeB` | int | 调用方传入的业务参数。 |
| `flip` | bool | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `Manifold manifold`.
2. 执行 `int i11, i12, i21, i22;`.
3. 如果满足 `flip`，进入条件分支。
4. 更新 `i11`.
5. 更新 `i12`.
6. 更新 `i21`.
7. 更新 `i22`.
8. 执行 `else`.
9. 更新 `i11`.
10. 更新 `i12`.
11. 更新 `i21`.
12. 更新 `i22`.
13. 更新 `ref readonly Polygon poly1`.
14. 更新 `ref readonly Polygon poly2`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[B2Math](B2Math.md), [FP](FP.md), [FVector2](FVector2.md), [Manifold](Manifold.md), [ManifoldPoint](ManifoldPoint.md), [Polygon](Polygon.md)

## FindMaxSeparation

- 签名:

```csharp
private static FP FindMaxSeparation(out int edgeIndex, ref Polygon poly1, ref Polygon poly2)
```

- 源码位置: [Collision/ManifoldFunc.cs:415](../Collision/ManifoldFunc.cs)
- 返回值: `[FP](FP.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `edgeIndex` | out int | `out` 参数，方法会在返回前写入结果。 |
| `poly1` | ref [Polygon](Polygon.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| `poly2` | ref [Polygon](Polygon.md) | `ref` 参数，方法会直接读写调用方传入的值。 |

### 伪代码

1. 更新 `int count1`.
2. 更新 `int count2`.
3. 更新 `ref readonly var n1s`.
4. 更新 `ref readonly var v1s`.
5. 更新 `ref readonly var v2s`.
6. 更新 `int bestIndex`.
7. 更新 `FP maxSeparation`.
8. 循环处理 `for (int i = 0; i < count1; ++i)`.
9. 更新 `FVector2 n`.
10. 更新 `FVector2 v1`.
11. 更新 `FP si`.
12. 循环处理 `for (int j = 0; j < count2; ++j)`.
13. 更新 `FP sij`.
14. 如果满足 `sij < si`，进入条件分支。

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[FP](FP.md), [FVector2](FVector2.md), [Polygon](Polygon.md)

## CollidePolygons

- 签名:

```csharp
public static Manifold CollidePolygons(in Polygon polygonA, in Transform xfA, in Polygon polygonB, in Transform xfB)
```

- 源码位置: [Collision/ManifoldFunc.cs:454](../Collision/ManifoldFunc.cs)
- 返回值: `[Manifold](Manifold.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `polygonA` | in [Polygon](Polygon.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `xfA` | in [Transform](Transform.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `polygonB` | in [Polygon](Polygon.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `xfB` | in [Transform](Transform.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |

### 伪代码

1. 更新 `FVector2 origin`.
2. 更新 `Transform sfA`.
3. 更新 `Transform xf`.
4. 更新 `Polygon localPolyA`.
5. 更新 `Count`.
6. 更新 `Radius`.
7. 更新 `localPolyA.Vertices.V0`.
8. 更新 `localPolyA.Normals.V0`.
9. 循环处理 `for (int i = 1; i < localPolyA.Count; ++i)`.
10. 更新 `localPolyA.Vertices[i]`.
11. 更新 `localPolyA.Normals[i]`.
12. 更新 `Polygon localPolyB`.
13. 更新 `Count`.
14. 更新 `Radius`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[B2Math](B2Math.md), [DistanceFunc](DistanceFunc.md), [FP](FP.md), [FVector2](FVector2.md), [Manifold](Manifold.md), [PhysicsConstants](PhysicsConstants.md), [Polygon](Polygon.md), [SegmentDistanceResult](SegmentDistanceResult.md), [Transform](Transform.md)

## CollideSegmentAndCircle

- 签名:

```csharp
public static Manifold CollideSegmentAndCircle(in Segment segmentA, in Transform xfA, in Circle circleB, in Transform xfB)
```

- 源码位置: [Collision/ManifoldFunc.cs:672](../Collision/ManifoldFunc.cs)
- 返回值: `[Manifold](Manifold.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `segmentA` | in [Segment](Segment.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `xfA` | in [Transform](Transform.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `circleB` | in [Circle](Circle.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `xfB` | in [Transform](Transform.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |

### 伪代码

1. 更新 `Capsule capsuleA`.
2. 返回 `CollideCapsuleAndCircle(capsuleA, xfA, circleB, xfB)`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[Capsule](Capsule.md), [Circle](Circle.md), [FP](FP.md), [Manifold](Manifold.md), [Segment](Segment.md), [Transform](Transform.md)

## CollideSegmentAndPolygon

- 签名:

```csharp
public static Manifold CollideSegmentAndPolygon(in Segment segmentA, in Transform xfA, in Polygon polygonB, in Transform xfB)
```

- 源码位置: [Collision/ManifoldFunc.cs:682](../Collision/ManifoldFunc.cs)
- 返回值: `[Manifold](Manifold.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `segmentA` | in [Segment](Segment.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `xfA` | in [Transform](Transform.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `polygonB` | in [Polygon](Polygon.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `xfB` | in [Transform](Transform.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |

### 伪代码

1. 更新 `Polygon polygonA`.
2. 返回 `CollidePolygons(polygonA, xfA, polygonB, xfB)`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[FP](FP.md), [Manifold](Manifold.md), [Polygon](Polygon.md), [Segment](Segment.md), [Transform](Transform.md)

## CollideChainSegmentAndCircle

- 签名:

```csharp
public static Manifold CollideChainSegmentAndCircle( in ChainSegment segmentA, in Transform xfA, in Circle circleB, in Transform xfB)
```

- 源码位置: [Collision/ManifoldFunc.cs:692](../Collision/ManifoldFunc.cs)
- 返回值: `[Manifold](Manifold.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `segmentA` | in [ChainSegment](ChainSegment.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `xfA` | in [Transform](Transform.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `circleB` | in [Circle](Circle.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `xfB` | in [Transform](Transform.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |

### 伪代码

1. 更新 `Manifold manifold`.
2. 更新 `Transform xf`.
3. 更新 `FVector2 pB`.
4. 更新 `FVector2 p1`.
5. 更新 `FVector2 p2`.
6. 更新 `FVector2 e`.
7. 更新 `FP offset`.
8. 如果满足 `offset < FP.Zero`，进入条件分支。
9. 返回 `manifold`.
10. 更新 `FP u`.
11. 更新 `FP v`.
12. 执行 `FVector2 pA;`.
13. 如果满足 `v <= FP.Zero`，进入条件分支。
14. 更新 `FVector2 prevEdge`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[B2Math](B2Math.md), [ChainSegment](ChainSegment.md), [Circle](Circle.md), [FP](FP.md), [FVector2](FVector2.md), [Manifold](Manifold.md), [ManifoldPoint](ManifoldPoint.md), [PhysicsConstants](PhysicsConstants.md), [Segment](Segment.md), [Transform](Transform.md)

## CollideChainSegmentAndCapsule

- 签名:

```csharp
public static Manifold CollideChainSegmentAndCapsule( in ChainSegment segmentA, in Transform xfA, in Capsule capsuleB, in Transform xfB, ref DistanceCache cache)
```

- 源码位置: [Collision/ManifoldFunc.cs:778](../Collision/ManifoldFunc.cs)
- 返回值: `[Manifold](Manifold.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `segmentA` | in [ChainSegment](ChainSegment.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `xfA` | in [Transform](Transform.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `capsuleB` | in [Capsule](Capsule.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `xfB` | in [Transform](Transform.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `cache` | ref [DistanceCache](DistanceCache.md) | `ref` 参数，方法会直接读写调用方传入的值。 |

### 伪代码

1. 更新 `Polygon polyB`.
2. 返回 `CollideChainSegmentAndPolygon(segmentA, xfA, polyB, xfB, ref cache)`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[Capsule](Capsule.md), [ChainSegment](ChainSegment.md), [DistanceCache](DistanceCache.md), [Manifold](Manifold.md), [Polygon](Polygon.md), [Transform](Transform.md)

## ClipSegments

- 签名:

```csharp
private static Manifold ClipSegments( FVector2 a1, FVector2 a2, FVector2 b1, FVector2 b2, FVector2 normal, FP ra, FP rb, ushort id1, ushort id2)
```

- 源码位置: [Collision/ManifoldFunc.cs:793](../Collision/ManifoldFunc.cs)
- 返回值: `[Manifold](Manifold.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `a1` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |
| `a2` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |
| `b1` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |
| `b2` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |
| `normal` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |
| `ra` | [FP](FP.md) | 调用方传入的业务参数。 |
| `rb` | [FP](FP.md) | 调用方传入的业务参数。 |
| `id1` | ushort | 调用方传入的业务参数。 |
| `id2` | ushort | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `Manifold manifold`.
2. 更新 `FVector2 tangent`.
3. 更新 `FP lower1`.
4. 更新 `FP upper1`.
5. 更新 `FP upper2`.
6. 更新 `FP lower2`.
7. 如果满足 `upper2 < lower1 || upper1 < lower2`，进入条件分支。
8. 返回 `manifold`.
9. 执行 `FVector2 vLower;`.
10. 如果满足 `lower2 < lower1 && upper2 - lower2 > FP.Epsilon`，进入条件分支。
11. 更新 `vLower`.
12. 执行 `else`.
13. 更新 `vLower`.
14. 执行 `FVector2 vUpper;`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[B2Math](B2Math.md), [FP](FP.md), [FVector2](FVector2.md), [Manifold](Manifold.md), [ManifoldPoint](ManifoldPoint.md)

## ClassifyNormal

- 签名:

```csharp
private static NormalType ClassifyNormal(ChainSegmentParams @params, FVector2 normal)
```

- 源码位置: [Collision/ManifoldFunc.cs:901](../Collision/ManifoldFunc.cs)
- 返回值: `[NormalType](NormalType.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `params` | [ChainSegmentParams](ChainSegmentParams.md) | 调用方传入的业务参数。 |
| `normal` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |

### 伪代码

1. 如果满足 `B2Math.Dot(normal, @params.Edge1) <= FP.Zero`，进入条件分支。
2. 如果满足 `@params.Convex1`，进入条件分支。
3. 如果满足 `B2Math.Cross(normal, @params.Normal0) > FP.EN2`，进入条件分支。
4. 返回 `NormalType.NormalSkip`.
5. 返回 `NormalType.NormalAdmit`.
6. 执行 `else`.
7. 返回 `NormalType.NormalSnap`.
8. 执行 `else`.
9. 如果满足 `@params.Convex2`，进入条件分支。
10. 如果满足 `B2Math.Cross(@params.Normal2, normal) > FP.EN2`，进入条件分支。
11. 返回 `NormalType.NormalSkip`.
12. 返回 `NormalType.NormalAdmit`.
13. 执行 `else`.
14. 返回 `NormalType.NormalSnap`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[B2Math](B2Math.md), [ChainSegmentParams](ChainSegmentParams.md), [FP](FP.md), [FVector2](FVector2.md), [NormalType](NormalType.md)

## CollideChainSegmentAndPolygon

- 签名:

```csharp
public static Manifold CollideChainSegmentAndPolygon( in ChainSegment segmentA, in Transform xfA, in Polygon polygonB, in Transform xfB, ref DistanceCache cache)
```

- 源码位置: [Collision/ManifoldFunc.cs:940](../Collision/ManifoldFunc.cs)
- 返回值: `[Manifold](Manifold.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `segmentA` | in [ChainSegment](ChainSegment.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `xfA` | in [Transform](Transform.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `polygonB` | in [Polygon](Polygon.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `xfB` | in [Transform](Transform.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `cache` | ref [DistanceCache](DistanceCache.md) | `ref` 参数，方法会直接读写调用方传入的值。 |

### 伪代码

1. 更新 `Manifold manifold`.
2. 更新 `Transform xf`.
3. 更新 `FVector2 centroidB`.
4. 更新 `FP radiusB`.
5. 更新 `FVector2 p1`.
6. 更新 `FVector2 p2`.
7. 更新 `FVector2 edge1`.
8. 更新 `ChainSegmentParams smoothParams`.
9. 更新 `Edge1`.
10. 更新 `FVector2 edge0`.
11. 更新 `smoothParams.Normal0`.
12. 更新 `smoothParams.Convex1`.
13. 更新 `FVector2 edge2`.
14. 更新 `smoothParams.Normal2`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[B2Math](B2Math.md), [ChainSegment](ChainSegment.md), [ChainSegmentParams](ChainSegmentParams.md), [DistanceCache](DistanceCache.md), [DistanceFunc](DistanceFunc.md), [DistanceInput](DistanceInput.md), [DistanceOutput](DistanceOutput.md), [FP](FP.md), [FVector2](FVector2.md), [FixedArray8](FixedArray8.md), [Manifold](Manifold.md), [ManifoldPoint](ManifoldPoint.md), [NormalType](NormalType.md), [PhysicsConstants](PhysicsConstants.md), [Polygon](Polygon.md), [Segment](Segment.md), [Transform](Transform.md)
