# ContactSolverFunc

## 开头综述

- 类型: `class`
- 命名空间: `CustomECS.Physics`
- 说明: 接触约束求解器核心函数 (全部 static, 无状态)。 所有函数接收  (by in ref) 提供数据源。 SIMD 路径: 操作  (4-lane [FPW4](FPW4.md)); Overflow 路径: 操作  (标量)。 调用者: TGS 子步循环 per-color Job / inline 调用。
- 源码位置:
  - [Solver/ContactSolverFunc.cs:31](../Solver/ContactSolverFunc.cs)

### 字段与属性概览

未检测到显式字段或属性。

### 方法参数总览

| 方法 | 参数 | 类型 | 注解 |
|---|---|---|---|
| [ZeroW](#zerow) | 无 | 无 | 无 |
| [SplatW](#splatw) | `scalar)` | [FP](FP.md) | 调用方传入的业务参数。 |
| [MulAddW](#muladdw) | `a` | [FPW4](FPW4.md) | 调用方传入的业务参数。 |
| [MulAddW](#muladdw) | `b` | [FPW4](FPW4.md) | 调用方传入的业务参数。 |
| [MulAddW](#muladdw) | `c)` | [FPW4](FPW4.md) | 调用方传入的业务参数。 |
| [MulSubW](#mulsubw) | `a` | [FPW4](FPW4.md) | 调用方传入的业务参数。 |
| [MulSubW](#mulsubw) | `b` | [FPW4](FPW4.md) | 调用方传入的业务参数。 |
| [MulSubW](#mulsubw) | `c)` | [FPW4](FPW4.md) | 调用方传入的业务参数。 |
| [CrossW](#crossw) | `a` | [FVec2W4](FVec2W4.md) | 调用方传入的业务参数。 |
| [CrossW](#crossw) | `b)` | [FVec2W4](FVec2W4.md) | 调用方传入的业务参数。 |
| [DotW](#dotw) | `a` | [FVec2W4](FVec2W4.md) | 调用方传入的业务参数。 |
| [DotW](#dotw) | `b)` | [FVec2W4](FVec2W4.md) | 调用方传入的业务参数。 |
| [RotateVectorW](#rotatevectorw) | `q` | [FRotW4](FRotW4.md) | 调用方传入的业务参数。 |
| [RotateVectorW](#rotatevectorw) | `v)` | [FVec2W4](FVec2W4.md) | 调用方传入的业务参数。 |
| [PrepareContactFPW4](#preparecontactfpw4) | `ctx` | [ContactSolverContext](ContactSolverContext.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [PrepareContactFPW4](#preparecontactfpw4) | `constraint` | [ContactConstraintFPW4](ContactConstraintFPW4.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [PrepareContactFPW4](#preparecontactfpw4) | `contactIds` | int* | 调用方传入的业务参数。 |
| [PrepareContactFPW4](#preparecontactfpw4) | `contacts` | [ContactStore](ContactStore.md)* | 调用方传入的业务参数。 |
| [PrepareContactScalar](#preparecontactscalar) | `ctx` | [ContactSolverContext](ContactSolverContext.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [PrepareContactScalar](#preparecontactscalar) | `constraint` | [ContactConstraint](ContactConstraint.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [PrepareContactScalar](#preparecontactscalar) | `contactId` | int | 句柄或标识，用于定位存储记录。 |
| [PrepareContactScalar](#preparecontactscalar) | `contacts` | [ContactStore](ContactStore.md)* | 调用方传入的业务参数。 |
| [WarmStartContactFPW4](#warmstartcontactfpw4) | `ctx` | [ContactSolverContext](ContactSolverContext.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [WarmStartContactFPW4](#warmstartcontactfpw4) | `c` | [ContactConstraintFPW4](ContactConstraintFPW4.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [WarmStartContactScalar](#warmstartcontactscalar) | `ctx` | [ContactSolverContext](ContactSolverContext.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [WarmStartContactScalar](#warmstartcontactscalar) | `c` | [ContactConstraint](ContactConstraint.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [SolveContactFPW4](#solvecontactfpw4) | `ctx` | [ContactSolverContext](ContactSolverContext.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [SolveContactFPW4](#solvecontactfpw4) | `c` | [ContactConstraintFPW4](ContactConstraintFPW4.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [SolveContactFPW4](#solvecontactfpw4) | `useBias` | bool | 调用方传入的业务参数。 |
| [SolveContactScalar](#solvecontactscalar) | `ctx` | [ContactSolverContext](ContactSolverContext.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [SolveContactScalar](#solvecontactscalar) | `c` | [ContactConstraint](ContactConstraint.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [SolveContactScalar](#solvecontactscalar) | `useBias` | bool | 调用方传入的业务参数。 |
| [ApplyRestitutionFPW4](#applyrestitutionfpw4) | `ctx` | [ContactSolverContext](ContactSolverContext.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [ApplyRestitutionFPW4](#applyrestitutionfpw4) | `c` | [ContactConstraintFPW4](ContactConstraintFPW4.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [ApplyRestitutionScalar](#applyrestitutionscalar) | `ctx` | [ContactSolverContext](ContactSolverContext.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [ApplyRestitutionScalar](#applyrestitutionscalar) | `c` | [ContactConstraint](ContactConstraint.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [StoreImpulsesFPW4](#storeimpulsesfpw4) | `ctx` | [ContactSolverContext](ContactSolverContext.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [StoreImpulsesFPW4](#storeimpulsesfpw4) | `c` | [ContactConstraintFPW4](ContactConstraintFPW4.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [StoreImpulsesFPW4](#storeimpulsesfpw4) | `contactIds` | int* | 调用方传入的业务参数。 |
| [StoreImpulsesScalar](#storeimpulsesscalar) | `ctx` | [ContactSolverContext](ContactSolverContext.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [StoreImpulsesScalar](#storeimpulsesscalar) | `c` | [ContactConstraint](ContactConstraint.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [StoreImpulsesScalar](#storeimpulsesscalar) | `contactId` | int | 句柄或标识，用于定位存储记录。 |
| [GatherBodyState](#gatherbodystate) | `bs` | [BodyStateSoA](BodyStateSoA.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [GatherBodyState](#gatherbodystate) | `indices` | int4 | 调用方传入的业务参数。 |
| [ScatterBodyState](#scatterbodystate) | `bs` | [BodyStateSoA](BodyStateSoA.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [ScatterBodyState](#scatterbodystate) | `indices` | int4 | 调用方传入的业务参数。 |
| [ScatterBodyState](#scatterbodystate) | `state` | [BodyStateFPW4](BodyStateFPW4.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [GatherBodyVelocity](#gatherbodyvelocity) | `bs` | [BodyStateSoA](BodyStateSoA.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [GatherBodyVelocity](#gatherbodyvelocity) | `indices` | int4 | 调用方传入的业务参数。 |
| [ScatterBodyVelocity](#scatterbodyvelocity) | `bs` | [BodyStateSoA](BodyStateSoA.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [ScatterBodyVelocity](#scatterbodyvelocity) | `indices` | int4 | 调用方传入的业务参数。 |
| [ScatterBodyVelocity](#scatterbodyvelocity) | `vel` | [BodyVelocityFPW4](BodyVelocityFPW4.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [ScatterBodyStateVelocityOnly](#scatterbodystatevelocityonly) | `bs` | [BodyStateSoA](BodyStateSoA.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [ScatterBodyStateVelocityOnly](#scatterbodystatevelocityonly) | `indices` | int4 | 调用方传入的业务参数。 |
| [ScatterBodyStateVelocityOnly](#scatterbodystatevelocityonly) | `state` | [BodyStateFPW4](BodyStateFPW4.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |

### 内部引用

[BodyStateFPW4](BodyStateFPW4.md), [BodyStateSoA](BodyStateSoA.md), [BodyVelocityFPW4](BodyVelocityFPW4.md), [ContactConstraint](ContactConstraint.md), [ContactConstraintFPW4](ContactConstraintFPW4.md), [ContactSolverContext](ContactSolverContext.md), [ContactStore](ContactStore.md), [FP](FP.md), [FPW4](FPW4.md), [FRotW4](FRotW4.md), [FVec2W4](FVec2W4.md), [Rot](Rot.md)

## ZeroW

- 签名:

```csharp
static FPW4 ZeroW() => FPW4.Zero;
```

- 源码位置: [Solver/ContactSolverFunc.cs:33](../Solver/ContactSolverFunc.cs)
- 返回值: `[FPW4](FPW4.md)`

### 入参

无

### 伪代码

1. 声明式成员，具体实现由调用方、接口实现或外部系统提供。

### 代码注解

- 保持源码顺序执行，对上下文状态产生影响。

### 关联类型

[FPW4](FPW4.md)

## SplatW

- 签名:

```csharp
static FPW4 SplatW(FP scalar) => FPW4.Broadcast(scalar);
```

- 源码位置: [Solver/ContactSolverFunc.cs:39](../Solver/ContactSolverFunc.cs)
- 返回值: `[FPW4](FPW4.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `scalar)` | [FP](FP.md) | 调用方传入的业务参数。 |

### 伪代码

1. 声明式成员，具体实现由调用方、接口实现或外部系统提供。

### 代码注解

- 保持源码顺序执行，对上下文状态产生影响。

### 关联类型

[FP](FP.md), [FPW4](FPW4.md)

## MulAddW

标量广播到 4 lane。

- 签名:

```csharp
internal static FPW4 MulAddW(FPW4 a, FPW4 b, FPW4 c) => FPW4.Add(a, FPW4.Mul(b, c));
```

- 源码位置: [Solver/ContactSolverFunc.cs:43](../Solver/ContactSolverFunc.cs)
- 返回值: `[FPW4](FPW4.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `a` | [FPW4](FPW4.md) | 调用方传入的业务参数。 |
| `b` | [FPW4](FPW4.md) | 调用方传入的业务参数。 |
| `c)` | [FPW4](FPW4.md) | 调用方传入的业务参数。 |

### 伪代码

1. 声明式成员，具体实现由调用方、接口实现或外部系统提供。

### 代码注解

- 保持源码顺序执行，对上下文状态产生影响。

### 关联类型

[FPW4](FPW4.md)

## MulSubW

a + b * c (fused multiply-add)。Joint SIMD 内核共用。

- 签名:

```csharp
internal static FPW4 MulSubW(FPW4 a, FPW4 b, FPW4 c) => FPW4.Sub(a, FPW4.Mul(b, c));
```

- 源码位置: [Solver/ContactSolverFunc.cs:47](../Solver/ContactSolverFunc.cs)
- 返回值: `[FPW4](FPW4.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `a` | [FPW4](FPW4.md) | 调用方传入的业务参数。 |
| `b` | [FPW4](FPW4.md) | 调用方传入的业务参数。 |
| `c)` | [FPW4](FPW4.md) | 调用方传入的业务参数。 |

### 伪代码

1. 声明式成员，具体实现由调用方、接口实现或外部系统提供。

### 代码注解

- 保持源码顺序执行，对上下文状态产生影响。

### 关联类型

[FPW4](FPW4.md)

## CrossW

a - b * c (fused multiply-sub)。Joint SIMD 内核共用。

- 签名:

```csharp
internal static FPW4 CrossW(FVec2W4 a, FVec2W4 b) => FVec2W4.Cross(a, b);
```

- 源码位置: [Solver/ContactSolverFunc.cs:51](../Solver/ContactSolverFunc.cs)
- 返回值: `[FPW4](FPW4.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `a` | [FVec2W4](FVec2W4.md) | 调用方传入的业务参数。 |
| `b)` | [FVec2W4](FVec2W4.md) | 调用方传入的业务参数。 |

### 伪代码

1. 声明式成员，具体实现由调用方、接口实现或外部系统提供。

### 代码注解

- 保持源码顺序执行，对上下文状态产生影响。

### 关联类型

[FPW4](FPW4.md), [FVec2W4](FVec2W4.md)

## DotW

2D cross product (a.x*b.y - a.y*b.x)。Joint SIMD 内核共用。

- 签名:

```csharp
static FPW4 DotW(FVec2W4 a, FVec2W4 b) => FVec2W4.Dot(a, b);
```

- 源码位置: [Solver/ContactSolverFunc.cs:55](../Solver/ContactSolverFunc.cs)
- 返回值: `[FPW4](FPW4.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `a` | [FVec2W4](FVec2W4.md) | 调用方传入的业务参数。 |
| `b)` | [FVec2W4](FVec2W4.md) | 调用方传入的业务参数。 |

### 伪代码

1. 声明式成员，具体实现由调用方、接口实现或外部系统提供。

### 代码注解

- 保持源码顺序执行，对上下文状态产生影响。

### 关联类型

[FPW4](FPW4.md), [FVec2W4](FVec2W4.md)

## RotateVectorW

2D dot product。

- 签名:

```csharp
static FVec2W4 RotateVectorW(FRotW4 q, FVec2W4 v) => FRotW4.RotateVector(q, v);
```

- 源码位置: [Solver/ContactSolverFunc.cs:59](../Solver/ContactSolverFunc.cs)
- 返回值: `[FVec2W4](FVec2W4.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `q` | [FRotW4](FRotW4.md) | 调用方传入的业务参数。 |
| `v)` | [FVec2W4](FVec2W4.md) | 调用方传入的业务参数。 |

### 伪代码

1. 声明式成员，具体实现由调用方、接口实现或外部系统提供。

### 代码注解

- 保持源码顺序执行，对上下文状态产生影响。

### 关联类型

[FRotW4](FRotW4.md), [FVec2W4](FVec2W4.md)

## PrepareContactFPW4

旋转向量 ([Rot](Rot.md) * Vec2)。

- 签名:

```csharp
public static void PrepareContactFPW4( in ContactSolverContext ctx, ref ContactConstraintFPW4 constraint, int* contactIds, ContactStore* contacts)
```

- 源码位置: [Solver/ContactSolverFunc.cs:63](../Solver/ContactSolverFunc.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `ctx` | in [ContactSolverContext](ContactSolverContext.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `constraint` | ref [ContactConstraintFPW4](ContactConstraintFPW4.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| `contactIds` | int* | 调用方传入的业务参数。 |
| `contacts` | [ContactStore](ContactStore.md)* | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `FP* invMassA`.
2. 更新 `FP* invIA`.
3. 更新 `FP* normalX`.
4. 更新 `FP* friction`.
5. 更新 `FP* biasRate`.
6. 更新 `FP* impulseScale`.
7. 更新 `FP* ancA1X`.
8. 更新 `FP* ancB1X`.
9. 更新 `FP* baseSep1`.
10. 更新 `FP* nImp1`.
11. 更新 `FP* relVel1`.
12. 更新 `FP* ancA2X`.
13. 更新 `FP* ancB2X`.
14. 更新 `FP* baseSep2`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[BodySimSoA](BodySimSoA.md), [BodyStateSoA](BodyStateSoA.md), [ContactConstraintFPW4](ContactConstraintFPW4.md), [ContactFields](ContactFields.md), [ContactSolverContext](ContactSolverContext.md), [ContactStore](ContactStore.md), [FMath](FMath.md), [FP](FP.md), [FPW4](FPW4.md), [FVec2W4](FVec2W4.md), [FVector2](FVector2.md), [Manifold](Manifold.md), [ManifoldPoint](ManifoldPoint.md), [Softness](Softness.md)

## PrepareContactScalar

- 签名:

```csharp
public static void PrepareContactScalar( in ContactSolverContext ctx, ref ContactConstraint constraint, int contactId, ContactStore* contacts)
```

- 源码位置: [Solver/ContactSolverFunc.cs:278](../Solver/ContactSolverFunc.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `ctx` | in [ContactSolverContext](ContactSolverContext.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `constraint` | ref [ContactConstraint](ContactConstraint.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| `contactId` | int | 句柄或标识，用于定位存储记录。 |
| `contacts` | [ContactStore](ContactStore.md)* | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `ref Manifold manifold`.
2. 更新 `int pointCount`.
3. 更新 `int* edgeBodies`.
4. 更新 `int entityA`.
5. 更新 `int entityB`.
6. 更新 `int simA`.
7. 更新 `int simB`.
8. 更新 `constraint.IndexA`.
9. 更新 `constraint.IndexB`.
10. 更新 `constraint.Normal`.
11. 更新 `constraint.PointCount`.
12. 更新 `long* frictionArr`.
13. 更新 `long* restitutionArr`.
14. 更新 `constraint.Friction`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[BodySimSoA](BodySimSoA.md), [BodyStateSoA](BodyStateSoA.md), [ContactConstraint](ContactConstraint.md), [ContactFields](ContactFields.md), [ContactSolverContext](ContactSolverContext.md), [ContactStore](ContactStore.md), [FMath](FMath.md), [FP](FP.md), [FVector2](FVector2.md), [Manifold](Manifold.md), [ManifoldPoint](ManifoldPoint.md), [Softness](Softness.md)

## WarmStartContactFPW4

- 签名:

```csharp
public static void WarmStartContactFPW4(in ContactSolverContext ctx, ref ContactConstraintFPW4 c)
```

- 源码位置: [Solver/ContactSolverFunc.cs:380](../Solver/ContactSolverFunc.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `ctx` | in [ContactSolverContext](ContactSolverContext.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `c` | ref [ContactConstraintFPW4](ContactConstraintFPW4.md) | `ref` 参数，方法会直接读写调用方传入的值。 |

### 伪代码

1. 更新 `BodyStateSoA bs`.
2. 更新 `BodyVelocityFPW4 bA`.
3. 更新 `BodyVelocityFPW4 bB`.
4. 更新 `FPW4 tangentX`.
5. 更新 `FPW4 tangentY`.
6. 更新 `FVec2W4 rA`.
7. 更新 `FVec2W4 P`.
8. 调用 `FPW4.Add(...)`.
9. 调用 `FPW4.Add(...)`.
10. 更新 `bA.W`.
11. 更新 `bA.V`.
12. 更新 `bB.W`.
13. 更新 `bB.V`.
14. 更新 `FVec2W4 rA`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[BodyStateSoA](BodyStateSoA.md), [BodyVelocityFPW4](BodyVelocityFPW4.md), [ContactConstraintFPW4](ContactConstraintFPW4.md), [ContactSolverContext](ContactSolverContext.md), [FPW4](FPW4.md), [FVec2W4](FVec2W4.md)

## WarmStartContactScalar

- 签名:

```csharp
public static void WarmStartContactScalar(in ContactSolverContext ctx, ref ContactConstraint c)
```

- 源码位置: [Solver/ContactSolverFunc.cs:428](../Solver/ContactSolverFunc.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `ctx` | in [ContactSolverContext](ContactSolverContext.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `c` | ref [ContactConstraint](ContactConstraint.md) | `ref` 参数，方法会直接读写调用方传入的值。 |

### 伪代码

1. 更新 `BodyStateSoA bs`.
2. 更新 `FP vAx`.
3. 更新 `FP wA`.
4. 更新 `FP vBx`.
5. 更新 `FP wB`.
6. 更新 `FP mA`.
7. 更新 `FVector2 normal`.
8. 更新 `FVector2 tangent`.
9. 更新 `FVector2 rA`.
10. 更新 `FP Px`.
11. 更新 `FP Py`.
12. 更新 `vAx -`.
13. 更新 `vBx +`.
14. 如果满足 `c.PointCount >= 2`，进入条件分支。

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[BodyStateSoA](BodyStateSoA.md), [ContactConstraint](ContactConstraint.md), [ContactSolverContext](ContactSolverContext.md), [FMath](FMath.md), [FP](FP.md), [FVector2](FVector2.md)

## SolveContactFPW4

- 签名:

```csharp
public static void SolveContactFPW4(in ContactSolverContext ctx, ref ContactConstraintFPW4 c, bool useBias)
```

- 源码位置: [Solver/ContactSolverFunc.cs:466](../Solver/ContactSolverFunc.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `ctx` | in [ContactSolverContext](ContactSolverContext.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `c` | ref [ContactConstraintFPW4](ContactConstraintFPW4.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| `useBias` | bool | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `BodyStateSoA bs`.
2. 更新 `BodyStateFPW4 bA`.
3. 更新 `BodyStateFPW4 bB`.
4. 执行 `FPW4 biasRate, massScale, impulseScale;`.
5. 如果满足 `useBias`，进入条件分支。
6. 更新 `biasRate`.
7. 执行 `else`.
8. 更新 `biasRate`.
9. 更新 `FPW4 invH`.
10. 更新 `FPW4 minBiasVel`.
11. 更新 `FVec2W4 dp`.
12. 更新 `FVec2W4 rsA`.
13. 更新 `FVec2W4 rsB`.
14. 更新 `FVec2W4 ds`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[BodyStateFPW4](BodyStateFPW4.md), [BodyStateSoA](BodyStateSoA.md), [ContactConstraintFPW4](ContactConstraintFPW4.md), [ContactSolverContext](ContactSolverContext.md), [FP](FP.md), [FPW4](FPW4.md), [FVec2W4](FVec2W4.md)

## SolveContactScalar

- 签名:

```csharp
public static void SolveContactScalar(in ContactSolverContext ctx, ref ContactConstraint c, bool useBias)
```

- 源码位置: [Solver/ContactSolverFunc.cs:636](../Solver/ContactSolverFunc.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `ctx` | in [ContactSolverContext](ContactSolverContext.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `c` | ref [ContactConstraint](ContactConstraint.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| `useBias` | bool | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `BodyStateSoA bs`.
2. 更新 `FP mA`.
3. 更新 `FP vAx`.
4. 更新 `FP wA`.
5. 更新 `FP dpAx`.
6. 更新 `Rot dqA`.
7. 更新 `FP vBx`.
8. 更新 `FP wB`.
9. 更新 `FP dpBx`.
10. 更新 `Rot dqB`.
11. 更新 `FVector2 dpDiff`.
12. 更新 `FVector2 normal`.
13. 更新 `FVector2 tangent`.
14. 更新 `FP friction`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[BodyStateSoA](BodyStateSoA.md), [ContactConstraint](ContactConstraint.md), [ContactSolverContext](ContactSolverContext.md), [FMath](FMath.md), [FP](FP.md), [FVector2](FVector2.md), [Rot](Rot.md), [Softness](Softness.md)

## ApplyRestitutionFPW4

- 签名:

```csharp
public static void ApplyRestitutionFPW4(in ContactSolverContext ctx, ref ContactConstraintFPW4 c)
```

- 源码位置: [Solver/ContactSolverFunc.cs:760](../Solver/ContactSolverFunc.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `ctx` | in [ContactSolverContext](ContactSolverContext.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `c` | ref [ContactConstraintFPW4](ContactConstraintFPW4.md) | `ref` 参数，方法会直接读写调用方传入的值。 |

### 伪代码

1. 更新 `BodyStateSoA bs`.
2. 更新 `BodyVelocityFPW4 bA`.
3. 更新 `BodyVelocityFPW4 bB`.
4. 更新 `FPW4 threshold`.
5. 更新 `FPW4 zero`.
6. 更新 `FPW4 maskR`.
7. 更新 `FPW4 mask1`.
8. 更新 `FPW4 mask2`.
9. 更新 `FPW4 mask`.
10. 更新 `FPW4 mass`.
11. 更新 `FVec2W4 rA`.
12. 更新 `FPW4 dvx`.
13. 更新 `FPW4 dvy`.
14. 更新 `FPW4 vn`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[BodyStateSoA](BodyStateSoA.md), [BodyVelocityFPW4](BodyVelocityFPW4.md), [ContactConstraintFPW4](ContactConstraintFPW4.md), [ContactSolverContext](ContactSolverContext.md), [FPW4](FPW4.md), [FVec2W4](FVec2W4.md)

## ApplyRestitutionScalar

- 签名:

```csharp
public static void ApplyRestitutionScalar(in ContactSolverContext ctx, ref ContactConstraint c)
```

- 源码位置: [Solver/ContactSolverFunc.cs:842](../Solver/ContactSolverFunc.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `ctx` | in [ContactSolverContext](ContactSolverContext.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `c` | ref [ContactConstraint](ContactConstraint.md) | `ref` 参数，方法会直接读写调用方传入的值。 |

### 伪代码

1. 如果满足 `c.Restitution == FP.Zero`，进入条件分支。
2. 更新 `BodyStateSoA bs`.
3. 更新 `FP mA`.
4. 更新 `FP vAx`.
5. 更新 `FP wA`.
6. 更新 `FP vBx`.
7. 更新 `FP wB`.
8. 更新 `FVector2 normal`.
9. 更新 `FP threshold`.
10. 如果满足 `c.RelativeVelocity0 <= -threshold && c.MaxNormalImpulse0 != FP.Zero`，进入条件分支。
11. 更新 `FVector2 rA`.
12. 更新 `FP vrAx`.
13. 更新 `FP vrBx`.
14. 更新 `FP vn`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[BodyStateSoA](BodyStateSoA.md), [ContactConstraint](ContactConstraint.md), [ContactSolverContext](ContactSolverContext.md), [FMath](FMath.md), [FP](FP.md), [FVector2](FVector2.md)

## StoreImpulsesFPW4

- 签名:

```csharp
public static void StoreImpulsesFPW4( in ContactSolverContext ctx, in ContactConstraintFPW4 c, int* contactIds)
```

- 源码位置: [Solver/ContactSolverFunc.cs:901](../Solver/ContactSolverFunc.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `ctx` | in [ContactSolverContext](ContactSolverContext.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `c` | in [ContactConstraintFPW4](ContactConstraintFPW4.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `contactIds` | int* | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `ContactStore* contacts`.
2. 循环处理 `for (int lane = 0; lane < 4; lane++)`.
3. 更新 `int cid`.
4. 如果满足 `cid < 0`，进入条件分支。
5. 更新 `ref Manifold m`.
6. 调用 `FP.FromRaw(...)`.
7. 调用 `FP.FromRaw(...)`.
8. 调用 `FP.FromRaw(...)`.
9. 调用 `FP.FromRaw(...)`.
10. 调用 `FP.FromRaw(...)`.
11. 调用 `FP.FromRaw(...)`.
12. 调用 `FP.FromRaw(...)`.
13. 调用 `FP.FromRaw(...)`.
14. 调用 `FP.FromRaw(...)`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[ContactConstraintFPW4](ContactConstraintFPW4.md), [ContactSolverContext](ContactSolverContext.md), [ContactStore](ContactStore.md), [FP](FP.md), [Manifold](Manifold.md)

## StoreImpulsesScalar

- 签名:

```csharp
public static void StoreImpulsesScalar( in ContactSolverContext ctx, in ContactConstraint c, int contactId)
```

- 源码位置: [Solver/ContactSolverFunc.cs:953](../Solver/ContactSolverFunc.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `ctx` | in [ContactSolverContext](ContactSolverContext.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `c` | in [ContactConstraint](ContactConstraint.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `contactId` | int | 句柄或标识，用于定位存储记录。 |

### 伪代码

1. 更新 `ref Manifold m`.
2. 更新 `m.Points[0].NormalImpulse`.
3. 更新 `m.Points[0].TangentImpulse`.
4. 更新 `m.Points[0].MaxNormalImpulse`.
5. 更新 `m.Points[0].NormalVelocity`.
6. 如果满足 `c.PointCount >= 2`，进入条件分支。
7. 更新 `m.Points[1].NormalImpulse`.
8. 更新 `m.Points[1].TangentImpulse`.
9. 更新 `m.Points[1].MaxNormalImpulse`.
10. 更新 `m.Points[1].NormalVelocity`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[ContactConstraint](ContactConstraint.md), [ContactSolverContext](ContactSolverContext.md), [Manifold](Manifold.md)

## GatherBodyState

- 签名:

```csharp
public static BodyStateFPW4 GatherBodyState(in BodyStateSoA bs, int4 indices)
```

- 源码位置: [Solver/ContactSolverFunc.cs:978](../Solver/ContactSolverFunc.cs)
- 返回值: `[BodyStateFPW4](BodyStateFPW4.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `bs` | in [BodyStateSoA](BodyStateSoA.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `indices` | int4 | 调用方传入的业务参数。 |

### 伪代码

1. 执行 `BodyStateFPW4 result;`.
2. 更新 `result.V.X`.
3. 执行 `bs.VelocityX[indices.x], bs.VelocityX[indices.y],`.
4. 执行 `bs.VelocityX[indices.z], bs.VelocityX[indices.w]);`.
5. 更新 `result.V.Y`.
6. 执行 `bs.VelocityY[indices.x], bs.VelocityY[indices.y],`.
7. 执行 `bs.VelocityY[indices.z], bs.VelocityY[indices.w]);`.
8. 更新 `result.W`.
9. 执行 `bs.AngularVelocity[indices.x], bs.AngularVelocity[indices.y],`.
10. 执行 `bs.AngularVelocity[indices.z], bs.AngularVelocity[indices.w]);`.
11. 更新 `result.Dp.X`.
12. 执行 `bs.DeltaPositionX[indices.x], bs.DeltaPositionX[indices.y],`.
13. 执行 `bs.DeltaPositionX[indices.z], bs.DeltaPositionX[indices.w]);`.
14. 更新 `result.Dp.Y`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[BodyStateFPW4](BodyStateFPW4.md), [BodyStateSoA](BodyStateSoA.md), [FPW4](FPW4.md)

## ScatterBodyState

- 签名:

```csharp
public static void ScatterBodyState(ref BodyStateSoA bs, int4 indices, in BodyStateFPW4 state)
```

- 源码位置: [Solver/ContactSolverFunc.cs:1014](../Solver/ContactSolverFunc.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `bs` | ref [BodyStateSoA](BodyStateSoA.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| `indices` | int4 | 调用方传入的业务参数。 |
| `state` | in [BodyStateFPW4](BodyStateFPW4.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |

### 伪代码

1. 更新 `bs.VelocityX[indices.x]`.
2. 更新 `bs.VelocityX[indices.z]`.
3. 更新 `bs.VelocityY[indices.x]`.
4. 更新 `bs.VelocityY[indices.z]`.
5. 更新 `bs.AngularVelocity[indices.x]`.
6. 更新 `bs.AngularVelocity[indices.z]`.
7. 更新 `bs.DeltaPositionX[indices.x]`.
8. 更新 `bs.DeltaPositionX[indices.z]`.
9. 更新 `bs.DeltaPositionY[indices.x]`.
10. 更新 `bs.DeltaPositionY[indices.z]`.
11. 更新 `bs.DeltaRotationC[indices.x]`.
12. 更新 `bs.DeltaRotationC[indices.z]`.
13. 更新 `bs.DeltaRotationS[indices.x]`.
14. 更新 `bs.DeltaRotationS[indices.z]`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。

### 关联类型

[BodyStateFPW4](BodyStateFPW4.md), [BodyStateSoA](BodyStateSoA.md)

## GatherBodyVelocity

- 签名:

```csharp
public static BodyVelocityFPW4 GatherBodyVelocity(in BodyStateSoA bs, int4 indices)
```

- 源码位置: [Solver/ContactSolverFunc.cs:1037](../Solver/ContactSolverFunc.cs)
- 返回值: `[BodyVelocityFPW4](BodyVelocityFPW4.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `bs` | in [BodyStateSoA](BodyStateSoA.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `indices` | int4 | 调用方传入的业务参数。 |

### 伪代码

1. 执行 `BodyVelocityFPW4 result;`.
2. 更新 `result.V.X`.
3. 执行 `bs.VelocityX[indices.x], bs.VelocityX[indices.y],`.
4. 执行 `bs.VelocityX[indices.z], bs.VelocityX[indices.w]);`.
5. 更新 `result.V.Y`.
6. 执行 `bs.VelocityY[indices.x], bs.VelocityY[indices.y],`.
7. 执行 `bs.VelocityY[indices.z], bs.VelocityY[indices.w]);`.
8. 更新 `result.W`.
9. 执行 `bs.AngularVelocity[indices.x], bs.AngularVelocity[indices.y],`.
10. 执行 `bs.AngularVelocity[indices.z], bs.AngularVelocity[indices.w]);`.
11. 返回 `result`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[BodyStateSoA](BodyStateSoA.md), [BodyVelocityFPW4](BodyVelocityFPW4.md), [FPW4](FPW4.md)

## ScatterBodyVelocity

- 签名:

```csharp
public static void ScatterBodyVelocity(ref BodyStateSoA bs, int4 indices, in BodyVelocityFPW4 vel)
```

- 源码位置: [Solver/ContactSolverFunc.cs:1057](../Solver/ContactSolverFunc.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `bs` | ref [BodyStateSoA](BodyStateSoA.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| `indices` | int4 | 调用方传入的业务参数。 |
| `vel` | in [BodyVelocityFPW4](BodyVelocityFPW4.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |

### 伪代码

1. 更新 `bs.VelocityX[indices.x]`.
2. 更新 `bs.VelocityX[indices.z]`.
3. 更新 `bs.VelocityY[indices.x]`.
4. 更新 `bs.VelocityY[indices.z]`.
5. 更新 `bs.AngularVelocity[indices.x]`.
6. 更新 `bs.AngularVelocity[indices.z]`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。

### 关联类型

[BodyStateSoA](BodyStateSoA.md), [BodyVelocityFPW4](BodyVelocityFPW4.md)

## ScatterBodyStateVelocityOnly

- 签名:

```csharp
public static void ScatterBodyStateVelocityOnly(ref BodyStateSoA bs, int4 indices, in BodyStateFPW4 state)
```

- 源码位置: [Solver/ContactSolverFunc.cs:1072](../Solver/ContactSolverFunc.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `bs` | ref [BodyStateSoA](BodyStateSoA.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| `indices` | int4 | 调用方传入的业务参数。 |
| `state` | in [BodyStateFPW4](BodyStateFPW4.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |

### 伪代码

1. 更新 `bs.VelocityX[indices.x]`.
2. 更新 `bs.VelocityX[indices.z]`.
3. 更新 `bs.VelocityY[indices.x]`.
4. 更新 `bs.VelocityY[indices.z]`.
5. 更新 `bs.AngularVelocity[indices.x]`.
6. 更新 `bs.AngularVelocity[indices.z]`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。

### 关联类型

[BodyStateFPW4](BodyStateFPW4.md), [BodyStateSoA](BodyStateSoA.md)
