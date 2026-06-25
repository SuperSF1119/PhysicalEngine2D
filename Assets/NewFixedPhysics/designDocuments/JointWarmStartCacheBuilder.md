# JointWarmStartCacheBuilder

## 开头综述

- 类型: `class`
- 命名空间: `CustomECS.Physics`
- 说明: 7 种关节类型的  构建器。 在 Prepare 完成后调用, 从各类型 SoA 池读取冲量与锚臂填充统一格式。 所有方法为 static, 无状态, Burst-inline。
- 源码位置:
  - [Solver/JointConstraintFPW4.cs:185](../Solver/JointConstraintFPW4.cs)

### 字段与属性概览

未检测到显式字段或属性。

### 方法参数总览

| 方法 | 参数 | 类型 | 注解 |
|---|---|---|---|
| [BuildDistance](#builddistance) | `pool` | SideStoreBlock* | 调用方传入的业务参数。 |
| [BuildDistance](#builddistance) | `pl` | int | 调用方传入的业务参数。 |
| [BuildDistance](#builddistance) | `simA` | int | 调用方传入的业务参数。 |
| [BuildDistance](#builddistance) | `simB` | int | 调用方传入的业务参数。 |
| [BuildDistance](#builddistance) | `states` | [BodyStateSoA](BodyStateSoA.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [BuildDistance](#builddistance) | `sims` | [BodySimSoA](BodySimSoA.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [BuildDistance](#builddistance) | `cache` | [JointWarmStartCache](JointWarmStartCache.md) | `out` 参数，方法会在返回前写入结果。 |
| [BuildRevolute](#buildrevolute) | `pool` | SideStoreBlock* | 调用方传入的业务参数。 |
| [BuildRevolute](#buildrevolute) | `pl` | int | 调用方传入的业务参数。 |
| [BuildRevolute](#buildrevolute) | `cache` | [JointWarmStartCache](JointWarmStartCache.md) | `out` 参数，方法会在返回前写入结果。 |
| [BuildPrismatic](#buildprismatic) | `pool` | SideStoreBlock* | 调用方传入的业务参数。 |
| [BuildPrismatic](#buildprismatic) | `pl` | int | 调用方传入的业务参数。 |
| [BuildPrismatic](#buildprismatic) | `cache` | [JointWarmStartCache](JointWarmStartCache.md) | `out` 参数，方法会在返回前写入结果。 |
| [BuildWeld](#buildweld) | `pool` | SideStoreBlock* | 调用方传入的业务参数。 |
| [BuildWeld](#buildweld) | `pl` | int | 调用方传入的业务参数。 |
| [BuildWeld](#buildweld) | `cache` | [JointWarmStartCache](JointWarmStartCache.md) | `out` 参数，方法会在返回前写入结果。 |
| [BuildWheel](#buildwheel) | `pool` | SideStoreBlock* | 调用方传入的业务参数。 |
| [BuildWheel](#buildwheel) | `pl` | int | 调用方传入的业务参数。 |
| [BuildWheel](#buildwheel) | `cache` | [JointWarmStartCache](JointWarmStartCache.md) | `out` 参数，方法会在返回前写入结果。 |
| [BuildMotor](#buildmotor) | `pool` | SideStoreBlock* | 调用方传入的业务参数。 |
| [BuildMotor](#buildmotor) | `pl` | int | 调用方传入的业务参数。 |
| [BuildMotor](#buildmotor) | `cache` | [JointWarmStartCache](JointWarmStartCache.md) | `out` 参数，方法会在返回前写入结果。 |
| [BuildMouse](#buildmouse) | `pool` | SideStoreBlock* | 调用方传入的业务参数。 |
| [BuildMouse](#buildmouse) | `pl` | int | 调用方传入的业务参数。 |
| [BuildMouse](#buildmouse) | `cache` | [JointWarmStartCache](JointWarmStartCache.md) | `out` 参数，方法会在返回前写入结果。 |
| [Build](#build) | `type` | [JointType](JointType.md) | 调用方传入的业务参数。 |
| [Build](#build) | `pool` | SideStoreBlock* | 调用方传入的业务参数。 |
| [Build](#build) | `pl` | int | 调用方传入的业务参数。 |
| [Build](#build) | `simA` | int | 调用方传入的业务参数。 |
| [Build](#build) | `simB` | int | 调用方传入的业务参数。 |
| [Build](#build) | `states` | [BodyStateSoA](BodyStateSoA.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [Build](#build) | `sims` | [BodySimSoA](BodySimSoA.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [Build](#build) | `cache` | [JointWarmStartCache](JointWarmStartCache.md) | `out` 参数，方法会在返回前写入结果。 |
| [PackFPW4](#packfpw4) | `caches` | [JointWarmStartCache](JointWarmStartCache.md)* | 调用方传入的业务参数。 |
| [PackFPW4](#packfpw4) | `indexA` | int4 | 句柄或标识，用于定位存储记录。 |
| [PackFPW4](#packfpw4) | `indexB` | int4 | 句柄或标识，用于定位存储记录。 |
| [PackFPW4](#packfpw4) | `sims` | [BodySimSoA](BodySimSoA.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [PackFPW4](#packfpw4) | `result` | [JointConstraintFPW4](JointConstraintFPW4.md) | `out` 参数，方法会在返回前写入结果。 |

### 内部引用

[BodySimSoA](BodySimSoA.md), [BodyStateSoA](BodyStateSoA.md), [JointConstraintFPW4](JointConstraintFPW4.md), [JointType](JointType.md), [JointWarmStartCache](JointWarmStartCache.md)

## BuildDistance

- 签名:

```csharp
public static void BuildDistance( SideStoreBlock* pool, int pl, int simA, int simB, in BodyStateSoA states, in BodySimSoA sims, out JointWarmStartCache cache)
```

- 源码位置: [Solver/JointConstraintFPW4.cs:187](../Solver/JointConstraintFPW4.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `pool` | SideStoreBlock* | 调用方传入的业务参数。 |
| `pl` | int | 调用方传入的业务参数。 |
| `simA` | int | 调用方传入的业务参数。 |
| `simB` | int | 调用方传入的业务参数。 |
| `states` | in [BodyStateSoA](BodyStateSoA.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `sims` | in [BodySimSoA](BodySimSoA.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `cache` | out [JointWarmStartCache](JointWarmStartCache.md) | `out` 参数，方法会在返回前写入结果。 |

### 伪代码

1. 更新 `FP ux`.
2. 更新 `FP uy`.
3. 更新 `FP eqImp`.
4. 更新 `FP loImp`.
5. 更新 `FP hiImp`.
6. 更新 `FP axial`.
7. 更新 `cache.Px`.
8. 更新 `cache.Py`.
9. 更新 `cache.AxialA`.
10. 更新 `cache.AxialB`.
11. 更新 `FP waX`.
12. 更新 `FP waY`.
13. 更新 `FP wbX`.
14. 更新 `FP wbY`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[BodySimSoA](BodySimSoA.md), [BodyStateSoA](BodyStateSoA.md), [DistanceJointColumns](DistanceJointColumns.md), [FP](FP.md), [JointWarmStartCache](JointWarmStartCache.md)

## BuildRevolute

- 签名:

```csharp
public static void BuildRevolute( SideStoreBlock* pool, int pl, out JointWarmStartCache cache)
```

- 源码位置: [Solver/JointConstraintFPW4.cs:233](../Solver/JointConstraintFPW4.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `pool` | SideStoreBlock* | 调用方传入的业务参数。 |
| `pl` | int | 调用方传入的业务参数。 |
| `cache` | out [JointWarmStartCache](JointWarmStartCache.md) | `out` 参数，方法会在返回前写入结果。 |

### 伪代码

1. 更新 `cache.Px`.
2. 更新 `cache.Py`.
3. 更新 `FP springI`.
4. 更新 `FP motorI`.
5. 更新 `FP lowerI`.
6. 更新 `FP upperI`.
7. 更新 `FP axial`.
8. 更新 `cache.AxialA`.
9. 更新 `cache.AxialB`.
10. 更新 `cache.rAx`.
11. 更新 `cache.rAy`.
12. 更新 `cache.rBx`.
13. 更新 `cache.rBy`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[FP](FP.md), [JointWarmStartCache](JointWarmStartCache.md), [RevoluteJointColumns](RevoluteJointColumns.md)

## BuildPrismatic

- 签名:

```csharp
public static void BuildPrismatic( SideStoreBlock* pool, int pl, out JointWarmStartCache cache)
```

- 源码位置: [Solver/JointConstraintFPW4.cs:259](../Solver/JointConstraintFPW4.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `pool` | SideStoreBlock* | 调用方传入的业务参数。 |
| `pl` | int | 调用方传入的业务参数。 |
| `cache` | out [JointWarmStartCache](JointWarmStartCache.md) | `out` 参数，方法会在返回前写入结果。 |

### 伪代码

1. 更新 `FP springI`.
2. 更新 `FP motorI`.
3. 更新 `FP lowerI`.
4. 更新 `FP upperI`.
5. 更新 `FP axialImpulse`.
6. 更新 `FP perpIx`.
7. 更新 `FP perpIy`.
8. 更新 `FP rAx`.
9. 更新 `FP rAy`.
10. 更新 `FP rBx`.
11. 更新 `FP rBy`.
12. 更新 `FP axX`.
13. 更新 `FP axY`.
14. 更新 `FP dcX`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[FP](FP.md), [JointWarmStartCache](JointWarmStartCache.md), [PrismaticJointColumns](PrismaticJointColumns.md)

## BuildWeld

- 签名:

```csharp
public static void BuildWeld( SideStoreBlock* pool, int pl, out JointWarmStartCache cache)
```

- 源码位置: [Solver/JointConstraintFPW4.cs:308](../Solver/JointConstraintFPW4.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `pool` | SideStoreBlock* | 调用方传入的业务参数。 |
| `pl` | int | 调用方传入的业务参数。 |
| `cache` | out [JointWarmStartCache](JointWarmStartCache.md) | `out` 参数，方法会在返回前写入结果。 |

### 伪代码

1. 更新 `cache.Px`.
2. 更新 `cache.Py`.
3. 更新 `FP ia`.
4. 更新 `cache.AxialA`.
5. 更新 `cache.AxialB`.
6. 更新 `cache.rAx`.
7. 更新 `cache.rAy`.
8. 更新 `cache.rBx`.
9. 更新 `cache.rBy`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[FP](FP.md), [JointWarmStartCache](JointWarmStartCache.md), [WeldJointColumns](WeldJointColumns.md)

## BuildWheel

- 签名:

```csharp
public static void BuildWheel( SideStoreBlock* pool, int pl, out JointWarmStartCache cache)
```

- 源码位置: [Solver/JointConstraintFPW4.cs:329](../Solver/JointConstraintFPW4.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `pool` | SideStoreBlock* | 调用方传入的业务参数。 |
| `pl` | int | 调用方传入的业务参数。 |
| `cache` | out [JointWarmStartCache](JointWarmStartCache.md) | `out` 参数，方法会在返回前写入结果。 |

### 伪代码

1. 更新 `FP springI`.
2. 更新 `FP lowerI`.
3. 更新 `FP upperI`.
4. 更新 `FP axialImpulse`.
5. 更新 `FP motorImpulse`.
6. 更新 `FP perpImpulse`.
7. 更新 `FP rAx`.
8. 更新 `FP rAy`.
9. 更新 `FP rBx`.
10. 更新 `FP rBy`.
11. 更新 `FP axX`.
12. 更新 `FP axY`.
13. 更新 `FP dcX`.
14. 更新 `FP dcY`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[FP](FP.md), [JointWarmStartCache](JointWarmStartCache.md), [WheelJointColumns](WheelJointColumns.md)

## BuildMotor

- 签名:

```csharp
public static void BuildMotor( SideStoreBlock* pool, int pl, out JointWarmStartCache cache)
```

- 源码位置: [Solver/JointConstraintFPW4.cs:377](../Solver/JointConstraintFPW4.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `pool` | SideStoreBlock* | 调用方传入的业务参数。 |
| `pl` | int | 调用方传入的业务参数。 |
| `cache` | out [JointWarmStartCache](JointWarmStartCache.md) | `out` 参数，方法会在返回前写入结果。 |

### 伪代码

1. 更新 `cache.Px`.
2. 更新 `cache.Py`.
3. 更新 `FP angI`.
4. 更新 `cache.AxialA`.
5. 更新 `cache.AxialB`.
6. 更新 `cache.rAx`.
7. 更新 `cache.rAy`.
8. 更新 `cache.rBx`.
9. 更新 `cache.rBy`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[FP](FP.md), [JointWarmStartCache](JointWarmStartCache.md), [MotorJointColumns](MotorJointColumns.md)

## BuildMouse

- 签名:

```csharp
public static void BuildMouse( SideStoreBlock* pool, int pl, out JointWarmStartCache cache)
```

- 源码位置: [Solver/JointConstraintFPW4.cs:397](../Solver/JointConstraintFPW4.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `pool` | SideStoreBlock* | 调用方传入的业务参数。 |
| `pl` | int | 调用方传入的业务参数。 |
| `cache` | out [JointWarmStartCache](JointWarmStartCache.md) | `out` 参数，方法会在返回前写入结果。 |

### 伪代码

1. 更新 `cache.Px`.
2. 更新 `cache.Py`.
3. 更新 `cache.AxialA`.
4. 更新 `cache.AxialB`.
5. 更新 `cache.rAx`.
6. 更新 `cache.rAy`.
7. 更新 `cache.rBx`.
8. 更新 `cache.rBy`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[FP](FP.md), [JointWarmStartCache](JointWarmStartCache.md), [MouseJointColumns](MouseJointColumns.md)

## Build

- 签名:

```csharp
public static void Build( JointType type, SideStoreBlock* pool, int pl, int simA, int simB, in BodyStateSoA states, in BodySimSoA sims, out JointWarmStartCache cache)
```

- 源码位置: [Solver/JointConstraintFPW4.cs:417](../Solver/JointConstraintFPW4.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `type` | [JointType](JointType.md) | 调用方传入的业务参数。 |
| `pool` | SideStoreBlock* | 调用方传入的业务参数。 |
| `pl` | int | 调用方传入的业务参数。 |
| `simA` | int | 调用方传入的业务参数。 |
| `simB` | int | 调用方传入的业务参数。 |
| `states` | in [BodyStateSoA](BodyStateSoA.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `sims` | in [BodySimSoA](BodySimSoA.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `cache` | out [JointWarmStartCache](JointWarmStartCache.md) | `out` 参数，方法会在返回前写入结果。 |

### 伪代码

1. 调用 `switch(...)`.
2. 执行 `case JointType.Distance:`.
3. 调用 `BuildDistance(...)`.
4. 执行 `break;`.
5. 执行 `case JointType.Revolute:`.
6. 调用 `BuildRevolute(...)`.
7. 执行 `break;`.
8. 执行 `case JointType.Prismatic:`.
9. 调用 `BuildPrismatic(...)`.
10. 执行 `break;`.
11. 执行 `case JointType.Weld:`.
12. 调用 `BuildWeld(...)`.
13. 执行 `break;`.
14. 执行 `case JointType.Wheel:`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[BodySimSoA](BodySimSoA.md), [BodyStateSoA](BodyStateSoA.md), [JointType](JointType.md), [JointWarmStartCache](JointWarmStartCache.md)

## PackFPW4

- 签名:

```csharp
public static void PackFPW4( JointWarmStartCache* caches, int4 indexA, int4 indexB, in BodySimSoA sims, out JointConstraintFPW4 result)
```

- 源码位置: [Solver/JointConstraintFPW4.cs:466](../Solver/JointConstraintFPW4.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `caches` | [JointWarmStartCache](JointWarmStartCache.md)* | 调用方传入的业务参数。 |
| `indexA` | int4 | 句柄或标识，用于定位存储记录。 |
| `indexB` | int4 | 句柄或标识，用于定位存储记录。 |
| `sims` | in [BodySimSoA](BodySimSoA.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `result` | out [JointConstraintFPW4](JointConstraintFPW4.md) | `out` 参数，方法会在返回前写入结果。 |

### 伪代码

1. 更新 `result.IndexA`.
2. 更新 `result.IndexB`.
3. 更新 `result.InvMassA`.
4. 调用 `FP.FromRaw(...)`.
5. 调用 `FP.FromRaw(...)`.
6. 调用 `FP.FromRaw(...)`.
7. 调用 `FP.FromRaw(...)`.
8. 更新 `result.InvIA`.
9. 调用 `FP.FromRaw(...)`.
10. 调用 `FP.FromRaw(...)`.
11. 调用 `FP.FromRaw(...)`.
12. 调用 `FP.FromRaw(...)`.
13. 更新 `result.InvMassB`.
14. 调用 `FP.FromRaw(...)`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[BodySimSoA](BodySimSoA.md), [FP](FP.md), [FPW4](FPW4.md), [JointConstraintFPW4](JointConstraintFPW4.md), [JointWarmStartCache](JointWarmStartCache.md)
