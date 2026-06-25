# PhysicalComponentMemoryLayoutProvider

## 开头综述

- 类型: `class`
- 命名空间: `CustomECS.Physics`
- 说明: FixedPhyics 自定义组件内存布局提供者。 物理热路径组件自行声明布局, 不依赖 CustomECS 默认布局推断。 仅处理 FixedPhyics 组件; 非物理组件返回 false, 交回 CustomECS 默认布局。 在创建 EcsWorld 时传入: new EcsWorld(layoutProvider: new PhysicalComponentMemoryLayoutProvider()) Body 4 热路径组件返回 ComponentMemoryLayout.SoA — 每个 [SoALayout] 字段形成独立的 64B 对齐连续列 (stride = fieldSize), 使 VelocityIntegration / Gather 等管线阶段可做 SIMD 向量化 (128-bit / 256-bit load 连续 long 值)。 [PhysBodyState](PhysBodyState.md) 和 Geo 组件返回 ComponentMemoryLayout.AoS — 组件整体 32B 倍数对齐, 偶数 Cap 下 Cap×Size 自然为 64B 倍数, 列间零 padding。
- 源码位置:
  - [Components/PhysicalComponentMemoryLayoutProvider.cs:45](../Components/PhysicalComponentMemoryLayoutProvider.cs)

### 字段与属性概览

未检测到显式字段或属性。

### 方法参数总览

| 方法 | 参数 | 类型 | 注解 |
|---|---|---|---|
| [TryGetComponentLayout](#trygetcomponentlayout) | `request` | ComponentMemoryLayoutRequest | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [TryGetComponentLayout](#trygetcomponentlayout) | `layout` | ComponentMemoryLayout | `out` 参数，方法会在返回前写入结果。 |
| [ComputeSoALayout](#computesoalayout) | `request` | ComponentMemoryLayoutRequest | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [ComputeAoSLayout](#computeaoslayout) | `currentOffset` | int | 调用方传入的业务参数。 |
| [ComputeAoSLayout](#computeaoslayout) | `componentSize` | int | 调用方传入的业务参数。 |
| [ComputeAoSLayout](#computeaoslayout) | `capacity` | int | 数量、容量或边界参数。 |
| [Align64](#align64) | `offset` | int | 调用方传入的业务参数。 |

### 内部引用

[PhysBodyState](PhysBodyState.md)

## TryGetComponentLayout

- 签名:

```csharp
public bool TryGetComponentLayout( in ComponentMemoryLayoutRequest request, out ComponentMemoryLayout layout)
```

- 源码位置: [Components/PhysicalComponentMemoryLayoutProvider.cs:46](../Components/PhysicalComponentMemoryLayoutProvider.cs)
- 返回值: `bool`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `request` | in ComponentMemoryLayoutRequest | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `layout` | out ComponentMemoryLayout | `out` 参数，方法会在返回前写入结果。 |

### 伪代码

1. 更新 `int bitIndex`.
2. 如果满足 `bitIndex == EcsComponentType<PhysTransform>.BitIndex`，进入条件分支。
3. 更新 `layout`.
4. 返回 `true`.
5. 如果满足 `bitIndex == EcsComponentType<PhysMotion>.BitIndex`，进入条件分支。
6. 更新 `layout`.
7. 返回 `true`.
8. 如果满足 `bitIndex == EcsComponentType<PhysMassProps>.BitIndex`，进入条件分支。
9. 更新 `layout`.
10. 返回 `true`.
11. 如果满足 `bitIndex == EcsComponentType<PhysForceAccum>.BitIndex`，进入条件分支。
12. 更新 `layout`.
13. 返回 `true`.
14. 如果满足 `bitIndex == EcsComponentType<PhysBodyState>.BitIndex`，进入条件分支。

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[Capsule](Capsule.md), [CapsuleGeo_0](CapsuleGeo_0.md), [CapsuleGeo_1](CapsuleGeo_1.md), [CapsuleGeo_2](CapsuleGeo_2.md), [CapsuleGeo_3](CapsuleGeo_3.md), [ChainSegGeo_0](ChainSegGeo_0.md), [ChainSegGeo_1](ChainSegGeo_1.md), [ChainSegGeo_2](ChainSegGeo_2.md), [ChainSegGeo_3](ChainSegGeo_3.md), [Circle](Circle.md), [CircleGeo_0](CircleGeo_0.md), [CircleGeo_1](CircleGeo_1.md), [CircleGeo_2](CircleGeo_2.md), [CircleGeo_3](CircleGeo_3.md), [PhysBodyState](PhysBodyState.md), [PhysForceAccum](PhysForceAccum.md), [PhysMassProps](PhysMassProps.md), [PhysMotion](PhysMotion.md), [PhysTransform](PhysTransform.md), [PhysicsFieldMetaRegistration](PhysicsFieldMetaRegistration.md), [Polygon](Polygon.md), [PolygonGeo_0](PolygonGeo_0.md), [PolygonGeo_1](PolygonGeo_1.md), [PolygonGeo_2](PolygonGeo_2.md), [PolygonGeo_3](PolygonGeo_3.md), [Segment](Segment.md), [SegmentGeo_0](SegmentGeo_0.md), [SegmentGeo_1](SegmentGeo_1.md), [SegmentGeo_2](SegmentGeo_2.md), [SegmentGeo_3](SegmentGeo_3.md)

## ComputeSoALayout

- 签名:

```csharp
private static ComponentMemoryLayout ComputeSoALayout(in ComponentMemoryLayoutRequest request)
```

- 源码位置: [Components/PhysicalComponentMemoryLayoutProvider.cs:160](../Components/PhysicalComponentMemoryLayoutProvider.cs)
- 返回值: `ComponentMemoryLayout`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `request` | in ComponentMemoryLayoutRequest | `in` 参数，以只读引用方式传入以减少拷贝。 |

### 伪代码

1. 更新 `int fieldCount`.
2. 更新 `int capacity`.
3. 更新 `int offset`.
4. 更新 `int componentOffset`.
5. 更新 `var fieldOffsets`.
6. 循环处理 `for (int f = 0; f < fieldCount; f++)`.
7. 更新 `fieldOffsets[f]`.
8. 更新 `int columnBytes`.
9. 更新 `offset +`.
10. 如果满足 `f < fieldCount - 1`，进入条件分支。
11. 更新 `offset`.
12. 返回 `ComponentMemoryLayout.SoA(componentOffset, fieldOffsets, offset)`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

## ComputeAoSLayout

- 签名:

```csharp
private static ComponentMemoryLayout ComputeAoSLayout( int currentOffset, int componentSize, int capacity)
```

- 源码位置: [Components/PhysicalComponentMemoryLayoutProvider.cs:195](../Components/PhysicalComponentMemoryLayoutProvider.cs)
- 返回值: `ComponentMemoryLayout`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `currentOffset` | int | 调用方传入的业务参数。 |
| `componentSize` | int | 调用方传入的业务参数。 |
| `capacity` | int | 数量、容量或边界参数。 |

### 伪代码

1. 更新 `int aligned`.
2. 更新 `int endOffset`.
3. 返回 `ComponentMemoryLayout.AoS(aligned, endOffset)`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

## Align64

- 签名:

```csharp
private static int Align64(int offset)
```

- 源码位置: [Components/PhysicalComponentMemoryLayoutProvider.cs:219](../Components/PhysicalComponentMemoryLayoutProvider.cs)
- 返回值: `int`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `offset` | int | 调用方传入的业务参数。 |

### 伪代码

1. 返回 `(offset + 63) & ~63`.

### 代码注解

- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。
