# MassComputation

## 开头综述

- 类型: `class`
- 命名空间: `CustomECS.Physics`
- 说明: 形状质量数据计算。为 [Circle](Circle.md)、[Capsule](Capsule.md)、[Polygon](Polygon.md) 计算质量、质心和转动惯量。 仅在 Shape 创建时调用 (一次性), 结果写入 Body 的 [PhysMassProps](PhysMassProps.md)。 行为参考: FixedBox2DV3/Collision/Geometry/Geometry.cs (仅作行为对照, 按 M02 计划重新实现)。
- 源码位置:
  - [Geometry/MassComputation.cs:30](../Geometry/MassComputation.cs)

### 字段与属性概览

未检测到显式字段或属性。

### 方法参数总览

| 方法 | 参数 | 类型 | 注解 |
|---|---|---|---|
| [ComputeCircleMass](#computecirclemass) | `shape` | [Circle](Circle.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [ComputeCircleMass](#computecirclemass) | `density` | [FP](FP.md) | 调用方传入的业务参数。 |
| [ComputeCapsuleMass](#computecapsulemass) | `shape` | [Capsule](Capsule.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [ComputeCapsuleMass](#computecapsulemass) | `density` | [FP](FP.md) | 调用方传入的业务参数。 |
| [ComputePolygonMass](#computepolygonmass) | `shape` | [Polygon](Polygon.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [ComputePolygonMass](#computepolygonmass) | `density` | [FP](FP.md) | 调用方传入的业务参数。 |
| [ComputeMass](#computemass) | `shapeType` | [ShapeType](ShapeType.md) | 调用方传入的业务参数。 |
| [ComputeMass](#computemass) | `shape` | [UnionShape](UnionShape.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [ComputeMass](#computemass) | `density` | [FP](FP.md) | 调用方传入的业务参数。 |

### 内部引用

[Capsule](Capsule.md), [Circle](Circle.md), [FP](FP.md), [MassData](MassData.md), [PhysMassProps](PhysMassProps.md), [Polygon](Polygon.md), [ShapeType](ShapeType.md), [UnionShape](UnionShape.md)

## ComputeCircleMass

- 签名:

```csharp
public static MassData ComputeCircleMass(in Circle shape, FP density)
```

- 源码位置: [Geometry/MassComputation.cs:31](../Geometry/MassComputation.cs)
- 返回值: `[MassData](MassData.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `shape` | in [Circle](Circle.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `density` | [FP](FP.md) | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `FP rr`.
2. 执行 `MassData massData;`.
3. 更新 `massData.Mass`.
4. 更新 `massData.Center`.
5. 更新 `massData.RotationalInertia`.
6. 调用 `B2Math.Dot(...)`.
7. 返回 `massData`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[B2Math](B2Math.md), [Circle](Circle.md), [FP](FP.md), [MassData](MassData.md)

## ComputeCapsuleMass

- 签名:

```csharp
public static MassData ComputeCapsuleMass(in Capsule shape, FP density)
```

- 源码位置: [Geometry/MassComputation.cs:55](../Geometry/MassComputation.cs)
- 返回值: `[MassData](MassData.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `shape` | in [Capsule](Capsule.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `density` | [FP](FP.md) | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `FP radius`.
2. 更新 `FP rr`.
3. 更新 `FVector2 p1`.
4. 更新 `FVector2 p2`.
5. 更新 `var (_, length)`.
6. 更新 `FP ll`.
7. 更新 `FP circleMass`.
8. 更新 `FP boxMass`.
9. 执行 `MassData massData;`.
10. 更新 `massData.Mass`.
11. 更新 `massData.Center.X`.
12. 更新 `massData.Center.Y`.
13. 更新 `FP lc`.
14. 更新 `FP h`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[B2Math](B2Math.md), [Capsule](Capsule.md), [FP](FP.md), [FVector2](FVector2.md), [MassData](MassData.md)

## ComputePolygonMass

- 签名:

```csharp
public static MassData ComputePolygonMass(in Polygon shape, FP density)
```

- 源码位置: [Geometry/MassComputation.cs:98](../Geometry/MassComputation.cs)
- 返回值: `[MassData](MassData.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `shape` | in [Polygon](Polygon.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `density` | [FP](FP.md) | 调用方传入的业务参数。 |

### 伪代码

1. 如果满足 `shape.Count == 1`，进入条件分支。
2. 执行 `Circle circle;`.
3. 更新 `circle.Center`.
4. 更新 `circle.Radius`.
5. 返回 `ComputeCircleMass(circle, density)`.
6. 如果满足 `shape.Count == 2`，进入条件分支。
7. 更新 `Capsule capsule`.
8. 更新 `Center1`.
9. 更新 `Center2`.
10. 更新 `Radius`.
11. 返回 `ComputeCapsuleMass(capsule, density)`.
12. 更新 `Span<FVector2> vertices`.
13. 更新 `int count`.
14. 更新 `FP radius`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[B2Math](B2Math.md), [Capsule](Capsule.md), [Circle](Circle.md), [FP](FP.md), [FVector2](FVector2.md), [MassData](MassData.md), [PhysicsConstants](PhysicsConstants.md), [Polygon](Polygon.md)

## ComputeMass

- 签名:

```csharp
public static MassData ComputeMass(ShapeType shapeType, in UnionShape shape, FP density)
```

- 源码位置: [Geometry/MassComputation.cs:203](../Geometry/MassComputation.cs)
- 返回值: `[MassData](MassData.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `shapeType` | [ShapeType](ShapeType.md) | 调用方传入的业务参数。 |
| `shape` | in [UnionShape](UnionShape.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `density` | [FP](FP.md) | 调用方传入的业务参数。 |

### 伪代码

1. 调用 `switch(...)`.
2. 执行 `case ShapeType.Circle:`.
3. 返回 `ComputeCircleMass(shape.Circle, density)`.
4. 执行 `case ShapeType.Capsule:`.
5. 返回 `ComputeCapsuleMass(shape.Capsule, density)`.
6. 执行 `case ShapeType.Polygon:`.
7. 返回 `ComputePolygonMass(shape.Polygon, density)`.
8. 执行 `default:`.
9. 返回 `default`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[Capsule](Capsule.md), [Circle](Circle.md), [FP](FP.md), [MassData](MassData.md), [Polygon](Polygon.md), [ShapeType](ShapeType.md), [UnionShape](UnionShape.md)
