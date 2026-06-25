# AABBComputation

## 开头综述

- 类型: `class`
- 命名空间: `CustomECS.Physics`
- 说明: 碰撞形状的 [AABB](AABB.md) (轴对齐包围盒) 计算。 BroadPhase Pre-A 核心热路径函数集。每帧每 Shape 调用一次。 全部函数 [AggressiveInlining], 在 Burst Job 中内联零调用开销。
- 源码位置:
  - [Geometry/AABBComputation.cs:29](../Geometry/AABBComputation.cs)

### 字段与属性概览

未检测到显式字段或属性。

### 方法参数总览

| 方法 | 参数 | 类型 | 注解 |
|---|---|---|---|
| [ComputeCircleAABB](#computecircleaabb) | `shape` | [Circle](Circle.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [ComputeCircleAABB](#computecircleaabb) | `xf` | [Transform](Transform.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [ComputeCapsuleAABB](#computecapsuleaabb) | `shape` | [Capsule](Capsule.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [ComputeCapsuleAABB](#computecapsuleaabb) | `xf` | [Transform](Transform.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [ComputePolygonAABB](#computepolygonaabb) | `shape` | [Polygon](Polygon.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [ComputePolygonAABB](#computepolygonaabb) | `xf` | [Transform](Transform.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [ComputeSegmentAABB](#computesegmentaabb) | `shape` | [Segment](Segment.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [ComputeSegmentAABB](#computesegmentaabb) | `xf` | [Transform](Transform.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [ComputeAABB](#computeaabb) | `shapeType` | [ShapeType](ShapeType.md) | 调用方传入的业务参数。 |
| [ComputeAABB](#computeaabb) | `shape` | [UnionShape](UnionShape.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [ComputeAABB](#computeaabb) | `xf` | [Transform](Transform.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |

### 内部引用

[AABB](AABB.md), [Capsule](Capsule.md), [Circle](Circle.md), [Polygon](Polygon.md), [Segment](Segment.md), [ShapeType](ShapeType.md), [Transform](Transform.md), [UnionShape](UnionShape.md)

## ComputeCircleAABB

- 签名:

```csharp
public static AABB ComputeCircleAABB(in Circle shape, in Transform xf)
```

- 源码位置: [Geometry/AABBComputation.cs:30](../Geometry/AABBComputation.cs)
- 返回值: `[AABB](AABB.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `shape` | in [Circle](Circle.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `xf` | in [Transform](Transform.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |

### 伪代码

1. 更新 `FVector2 p`.
2. 更新 `FP r`.
3. 返回 `new AABB(`.
4. 调用 `FVector2(...)`.
5. 调用 `FVector2(...)`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[AABB](AABB.md), [B2Math](B2Math.md), [Circle](Circle.md), [FP](FP.md), [FVector2](FVector2.md), [Transform](Transform.md)

## ComputeCapsuleAABB

- 签名:

```csharp
public static AABB ComputeCapsuleAABB(in Capsule shape, in Transform xf)
```

- 源码位置: [Geometry/AABBComputation.cs:47](../Geometry/AABBComputation.cs)
- 返回值: `[AABB](AABB.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `shape` | in [Capsule](Capsule.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `xf` | in [Transform](Transform.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |

### 伪代码

1. 更新 `FVector2 v1`.
2. 更新 `FVector2 v2`.
3. 更新 `FVector2 r`.
4. 更新 `FVector2 lower`.
5. 更新 `FVector2 upper`.
6. 返回 `new AABB(lower, upper)`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[AABB](AABB.md), [B2Math](B2Math.md), [Capsule](Capsule.md), [FVector2](FVector2.md), [Transform](Transform.md)

## ComputePolygonAABB

- 签名:

```csharp
public static AABB ComputePolygonAABB(in Polygon shape, in Transform xf)
```

- 源码位置: [Geometry/AABBComputation.cs:68](../Geometry/AABBComputation.cs)
- 返回值: `[AABB](AABB.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `shape` | in [Polygon](Polygon.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `xf` | in [Transform](Transform.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |

### 伪代码

1. 更新 `FVector2 lower`.
2. 更新 `FVector2 upper`.
3. 循环处理 `for (int i = 1; i < shape.Count; ++i)`.
4. 更新 `FVector2 v`.
5. 更新 `lower`.
6. 更新 `upper`.
7. 更新 `FVector2 r`.
8. 更新 `lower`.
9. 更新 `upper`.
10. 返回 `new AABB(lower, upper)`.

### 代码注解

- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[AABB](AABB.md), [B2Math](B2Math.md), [FVector2](FVector2.md), [Polygon](Polygon.md), [Transform](Transform.md)

## ComputeSegmentAABB

- 签名:

```csharp
public static AABB ComputeSegmentAABB(in Segment shape, in Transform xf)
```

- 源码位置: [Geometry/AABBComputation.cs:98](../Geometry/AABBComputation.cs)
- 返回值: `[AABB](AABB.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `shape` | in [Segment](Segment.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `xf` | in [Transform](Transform.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |

### 伪代码

1. 更新 `FVector2 v1`.
2. 更新 `FVector2 v2`.
3. 更新 `FVector2 lower`.
4. 更新 `FVector2 upper`.
5. 返回 `new AABB(lower, upper)`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[AABB](AABB.md), [B2Math](B2Math.md), [FVector2](FVector2.md), [Segment](Segment.md), [Transform](Transform.md)

## ComputeAABB

- 签名:

```csharp
public static AABB ComputeAABB(ShapeType shapeType, in UnionShape shape, in Transform xf)
```

- 源码位置: [Geometry/AABBComputation.cs:118](../Geometry/AABBComputation.cs)
- 返回值: `[AABB](AABB.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `shapeType` | [ShapeType](ShapeType.md) | 调用方传入的业务参数。 |
| `shape` | in [UnionShape](UnionShape.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `xf` | in [Transform](Transform.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |

### 伪代码

1. 调用 `switch(...)`.
2. 执行 `case ShapeType.Circle:`.
3. 返回 `ComputeCircleAABB(shape.Circle, xf)`.
4. 执行 `case ShapeType.Capsule:`.
5. 返回 `ComputeCapsuleAABB(shape.Capsule, xf)`.
6. 执行 `case ShapeType.Polygon:`.
7. 返回 `ComputePolygonAABB(shape.Polygon, xf)`.
8. 执行 `case ShapeType.Segment:`.
9. 返回 `ComputeSegmentAABB(shape.Segment, xf)`.
10. 执行 `case ShapeType.ChainSegment:`.
11. 返回 `ComputeSegmentAABB(shape.ChainSegment.Segment, xf)`.
12. 执行 `default:`.
13. 返回 `default`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[AABB](AABB.md), [Capsule](Capsule.md), [ChainSegment](ChainSegment.md), [Circle](Circle.md), [Polygon](Polygon.md), [Segment](Segment.md), [ShapeType](ShapeType.md), [Transform](Transform.md), [UnionShape](UnionShape.md)
