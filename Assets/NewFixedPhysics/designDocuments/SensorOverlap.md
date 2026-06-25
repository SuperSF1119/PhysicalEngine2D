# SensorOverlap

## 开头综述

- 类型: `class`
- 命名空间: `CustomECS.Physics`
- 说明: Sensor 重叠检测静态函数集。 计划: impl-m08 — M08 Sensor 形状 文档: Docs/Modules/M08/SensorOverlap.md 功能: 为 Sensor 碰撞对提供轻量级重叠检测。由 [NarrowPhasePerCellJob](NarrowPhasePerCellJob.md).ProcessSensorBatch4 在检测到碰撞对含 Sensor 时调用。 两种策略 (由 [ShapeBPFlags](ShapeBPFlags.md).PreciseSensor 控制): - [AABB](AABB.md) 模式 (默认): 从 [DistanceProxy](DistanceProxy.md) 即时计算真实世界 [AABB](AABB.md) 并比较, ~30 cycles; - GJK 精确模式 (PreciseSensor): 调用 TestShapeOverlap, 复用 M02 GJK distance, ~100-200 cycles。 运行时路径: ProcessSensorBatch4 → (非 PreciseSensor) → TestWorldAABBOverlap (即时 [AABB](AABB.md) 计算+比较); ProcessSensorBatch4 → (PreciseSensor) → TestShapeOverlap (GJK distance)。 注意: BroadPhase 使用 FatAABB (含 margin 膨胀), 不能直接依赖 BroadPhase 候选对 作为 Sensor [AABB](AABB.md) 重叠判定。必须在此处重新计算真实世界 [AABB](AABB.md)。
- 源码位置:
  - [Collision/SensorOverlap.cs:36](../Collision/SensorOverlap.cs)

### 字段与属性概览

未检测到显式字段或属性。

### 方法参数总览

| 方法 | 参数 | 类型 | 注解 |
|---|---|---|---|
| [Test](#test) | `proxyA` | [DistanceProxy](DistanceProxy.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [Test](#test) | `proxyB` | [DistanceProxy](DistanceProxy.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [Test](#test) | `xfA` | [Transform](Transform.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [Test](#test) | `xfB` | [Transform](Transform.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [Test](#test) | `usePrecise` | bool | 调用方传入的业务参数。 |
| [TestWorldAABBOverlap](#testworldaabboverlap) | `proxyA` | [DistanceProxy](DistanceProxy.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [TestWorldAABBOverlap](#testworldaabboverlap) | `proxyB` | [DistanceProxy](DistanceProxy.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [TestWorldAABBOverlap](#testworldaabboverlap) | `xfA` | [Transform](Transform.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [TestWorldAABBOverlap](#testworldaabboverlap) | `xfB` | [Transform](Transform.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [ComputeWorldAABB](#computeworldaabb) | `proxy` | [DistanceProxy](DistanceProxy.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [ComputeWorldAABB](#computeworldaabb) | `xf` | [Transform](Transform.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [ComputeWorldAABB](#computeworldaabb) | `minX` | long | `out` 参数，方法会在返回前写入结果。 |
| [ComputeWorldAABB](#computeworldaabb) | `minY` | long | `out` 参数，方法会在返回前写入结果。 |
| [ComputeWorldAABB](#computeworldaabb) | `maxX` | long | `out` 参数，方法会在返回前写入结果。 |
| [ComputeWorldAABB](#computeworldaabb) | `maxY` | long | `out` 参数，方法会在返回前写入结果。 |
| [TestShapeOverlap](#testshapeoverlap) | `proxyA` | [DistanceProxy](DistanceProxy.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [TestShapeOverlap](#testshapeoverlap) | `proxyB` | [DistanceProxy](DistanceProxy.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [TestShapeOverlap](#testshapeoverlap) | `xfA` | [Transform](Transform.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [TestShapeOverlap](#testshapeoverlap) | `xfB` | [Transform](Transform.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |

### 内部引用

[AABB](AABB.md), [DistanceProxy](DistanceProxy.md), [NarrowPhasePerCellJob](NarrowPhasePerCellJob.md), [ShapeBPFlags](ShapeBPFlags.md), [Transform](Transform.md)

## Test

- 签名:

```csharp
public static bool Test( in DistanceProxy proxyA, in DistanceProxy proxyB, in Transform xfA, in Transform xfB, bool usePrecise)
```

- 源码位置: [Collision/SensorOverlap.cs:38](../Collision/SensorOverlap.cs)
- 返回值: `bool`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `proxyA` | in [DistanceProxy](DistanceProxy.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `proxyB` | in [DistanceProxy](DistanceProxy.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `xfA` | in [Transform](Transform.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `xfB` | in [Transform](Transform.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `usePrecise` | bool | 调用方传入的业务参数。 |

### 伪代码

1. 返回 `usePrecise`.
2. 调用 `TestShapeOverlap(...)`.
3. 调用 `TestWorldAABBOverlap(...)`.

### 代码注解

- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[DistanceProxy](DistanceProxy.md), [Transform](Transform.md)

## TestWorldAABBOverlap

- 签名:

```csharp
public static bool TestWorldAABBOverlap( in DistanceProxy proxyA, in DistanceProxy proxyB, in Transform xfA, in Transform xfB)
```

- 源码位置: [Collision/SensorOverlap.cs:63](../Collision/SensorOverlap.cs)
- 返回值: `bool`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `proxyA` | in [DistanceProxy](DistanceProxy.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `proxyB` | in [DistanceProxy](DistanceProxy.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `xfA` | in [Transform](Transform.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `xfB` | in [Transform](Transform.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |

### 伪代码

1. 调用 `ComputeWorldAABB(...)`.
2. 执行 `out long minAX, out long minAY, out long maxAX, out long maxAY);`.
3. 调用 `ComputeWorldAABB(...)`.
4. 执行 `out long minBX, out long minBY, out long maxBX, out long maxBY);`.
5. 返回 `minAX <= maxBX && minAY <= maxBY`.
6. 更新 `&& minBX <`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[DistanceProxy](DistanceProxy.md), [Transform](Transform.md)

## ComputeWorldAABB

- 签名:

```csharp
private static void ComputeWorldAABB( in DistanceProxy proxy, in Transform xf, out long minX, out long minY, out long maxX, out long maxY)
```

- 源码位置: [Collision/SensorOverlap.cs:96](../Collision/SensorOverlap.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `proxy` | in [DistanceProxy](DistanceProxy.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `xf` | in [Transform](Transform.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `minX` | out long | `out` 参数，方法会在返回前写入结果。 |
| `minY` | out long | `out` 参数，方法会在返回前写入结果。 |
| `maxX` | out long | `out` 参数，方法会在返回前写入结果。 |
| `maxY` | out long | `out` 参数，方法会在返回前写入结果。 |

### 伪代码

1. 更新 `FP rotC`.
2. 更新 `FP rotS`.
3. 更新 `FP posX`.
4. 更新 `FP posY`.
5. 更新 `long curMinX`.
6. 更新 `long curMaxX`.
7. 循环处理 `for (int i = 0; i < proxy.Count; i++)`.
8. 更新 `FP lx`.
9. 更新 `FP ly`.
10. 更新 `long wx`.
11. 更新 `long wy`.
12. 更新 `curMinX`.
13. 更新 `curMinY`.
14. 更新 `curMaxX`.

### 代码注解

- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[DistanceProxy](DistanceProxy.md), [FP](FP.md), [Transform](Transform.md)

## TestShapeOverlap

- 签名:

```csharp
public static bool TestShapeOverlap( in DistanceProxy proxyA, in DistanceProxy proxyB, in Transform xfA, in Transform xfB)
```

- 源码位置: [Collision/SensorOverlap.cs:136](../Collision/SensorOverlap.cs)
- 返回值: `bool`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `proxyA` | in [DistanceProxy](DistanceProxy.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `proxyB` | in [DistanceProxy](DistanceProxy.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `xfA` | in [Transform](Transform.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `xfB` | in [Transform](Transform.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |

### 伪代码

1. 更新 `DistanceInput input`.
2. 更新 `ProxyA`.
3. 更新 `ProxyB`.
4. 更新 `TransformA`.
5. 更新 `TransformB`.
6. 更新 `UseRadii`.
7. 更新 `DistanceCache cache`.
8. 更新 `DistanceOutput output`.
9. 返回 `output.Distance <= FP.Zero`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[DistanceCache](DistanceCache.md), [DistanceFunc](DistanceFunc.md), [DistanceInput](DistanceInput.md), [DistanceOutput](DistanceOutput.md), [DistanceProxy](DistanceProxy.md), [FP](FP.md), [Transform](Transform.md)
