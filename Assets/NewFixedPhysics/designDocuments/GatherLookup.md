# GatherLookup

## 开头综述

- 类型: `struct`
- 命名空间: `CustomECS.Physics`
- 说明: Phase B EnsureGathered 所需的 ECS BitIndex / Size 查找表。 Burst Job 不能访问泛型静态 EcsComponentType&lt;T&gt;.BitIndex, 所以在 [PhysicsWorld](PhysicsWorld.md).Create (主线程) 预填充此表, Job 通过只读指针读取。 包含 [PhysTransform](PhysTransform.md) SoA 列 BitIndex + 5 × 4 几何组件 BitIndex + 几何 Size。
- 源码位置:
  - [BroadPhase/GatherLookup.cs:23](../BroadPhase/GatherLookup.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `TransformBitIndex` | int | 数据成员，供类型方法读取或更新。 |
| `MotionBitIndex` | int | [PhysTransform](PhysTransform.md) 的 ECS BitIndex (SoA 4 列: PosX/PosY/RotC/RotS)。 |
| `MassPropsBitIndex` | int | 数据成员，供类型方法读取或更新。 |
| `ForceAccumBitIndex` | int | 数据成员，供类型方法读取或更新。 |
| `BodyStateBitIndex` | int | 数据成员，供类型方法读取或更新。 |
| `GeoBitIndices` | int | 数据成员，供类型方法读取或更新。 |
| `GeoSizes` | int | 几何组件 BitIndex 查找表 [[ShapeType](ShapeType.md) × 4 + Slot]。 [ShapeType](ShapeType.md): 0=[Circle](Circle.md), 1=[Capsule](Capsule.md), 2=[Segment](Segment.md), 3=[Polygon](Polygon.md), 4=[ChainSegment](ChainSegment.md)。 Slot: 0-3 (对应 *Geo_0 .. *Geo_3)。 值为 -1 表示该 ([ShapeType](ShapeType.md), Slot) 组合在当前 Archetype 配置中不存在。 |

### 方法参数总览

| 方法 | 参数 | 类型 | 注解 |
|---|---|---|---|
| [Build](#build) | 无 | 无 | 无 |

### 内部引用

[Capsule](Capsule.md), [ChainSegment](ChainSegment.md), [Circle](Circle.md), [PhysTransform](PhysTransform.md), [PhysicsWorld](PhysicsWorld.md), [Polygon](Polygon.md), [Segment](Segment.md), [ShapeType](ShapeType.md)

## Build

每种 [ShapeType](ShapeType.md) 的几何数据大小 (字节)。 [0]=32 [Circle](Circle.md), [1]=64 [Capsule](Capsule.md), [2]=32 [Segment](Segment.md), [3]=288 [Polygon](Polygon.md), [4]=96 ChainSeg。

- 签名:

```csharp
public static GatherLookup Build()
```

- 源码位置: [BroadPhase/GatherLookup.cs:45](../BroadPhase/GatherLookup.cs)
- 返回值: `[GatherLookup](GatherLookup.md)`

### 入参

无

### 伪代码

1. 更新 `var lk`.
2. 更新 `lk.TransformBitIndex`.
3. 更新 `lk.MotionBitIndex`.
4. 更新 `lk.MassPropsBitIndex`.
5. 更新 `lk.ForceAccumBitIndex`.
6. 更新 `lk.BodyStateBitIndex`.
7. 循环处理 `for (int i = 0; i < 20; i++) lk.GeoBitIndices[i] = -1;`.
8. 更新 `lk.GeoBitIndices[0 * 4 + 0]`.
9. 更新 `lk.GeoBitIndices[0 * 4 + 1]`.
10. 更新 `lk.GeoBitIndices[0 * 4 + 2]`.
11. 更新 `lk.GeoBitIndices[0 * 4 + 3]`.
12. 更新 `lk.GeoBitIndices[1 * 4 + 0]`.
13. 更新 `lk.GeoBitIndices[1 * 4 + 1]`.
14. 更新 `lk.GeoBitIndices[1 * 4 + 2]`.

### 代码注解

- 循环路径可能是性能热点，容量与边界检查需保持一致。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[Capsule](Capsule.md), [CapsuleGeo_0](CapsuleGeo_0.md), [CapsuleGeo_1](CapsuleGeo_1.md), [CapsuleGeo_2](CapsuleGeo_2.md), [CapsuleGeo_3](CapsuleGeo_3.md), [ChainSegGeo_0](ChainSegGeo_0.md), [ChainSegGeo_1](ChainSegGeo_1.md), [ChainSegGeo_2](ChainSegGeo_2.md), [ChainSegGeo_3](ChainSegGeo_3.md), [ChainSegment](ChainSegment.md), [Circle](Circle.md), [CircleGeo_0](CircleGeo_0.md), [CircleGeo_1](CircleGeo_1.md), [CircleGeo_2](CircleGeo_2.md), [CircleGeo_3](CircleGeo_3.md), [PhysBodyState](PhysBodyState.md), [PhysForceAccum](PhysForceAccum.md), [PhysMassProps](PhysMassProps.md), [PhysMotion](PhysMotion.md), [PhysTransform](PhysTransform.md), [Polygon](Polygon.md), [PolygonGeo_0](PolygonGeo_0.md), [PolygonGeo_1](PolygonGeo_1.md), [PolygonGeo_2](PolygonGeo_2.md), [PolygonGeo_3](PolygonGeo_3.md), [Segment](Segment.md), [SegmentGeo_0](SegmentGeo_0.md), [SegmentGeo_1](SegmentGeo_1.md), [SegmentGeo_2](SegmentGeo_2.md), [SegmentGeo_3](SegmentGeo_3.md)
