# PhysicsConstants

## 开头综述

- 类型: `class`
- 命名空间: `CustomECS.Physics`
- 说明: 物理引擎常量。集中管理碰撞检测和几何计算使用的常量。 对标 Box2D v3 Core 常量。
- 源码位置:
  - [Collision/Shapes/ShapeTypes.cs:376](../Collision/Shapes/ShapeTypes.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `MaxPolygonVertices` | int | 数据成员，供类型方法读取或更新。 |
| `LinearSlop` | [FP](FP.md) | 凸多边形最大顶点数 (Box2D v3 限制, SAT 性能保证) |
| `AngularSlop` | [FP](FP.md) | 线性容差 (用于凸包去重、几何近似判定, ~0.005) |
| `Huge` | [FP](FP.md) | 角度容差 (弧度, ~2°) |
| `SpeculativeDistance` | [FP](FP.md) | 极大值 (用于 MaxFraction 上限等) |
| `MaxRotation` | [FP](FP.md) | 推测距离 (speculative contacts 窗口, = 4 * LinearSlop, ~0.02) |
| `AabbMargin` | [FP](FP.md) | 最大单步旋转角度 (弧度, = π/4, ~45°, CCD 步长上限) |

### 方法参数总览

| 方法 | 参数 | 类型 | 注解 |
|---|---|---|---|
| [IsValid](#isvalid) | `value` | [FP](FP.md) | 调用方传入的业务参数。 |

### 内部引用

[AABB](AABB.md), [FP](FP.md)

## IsValid

[AABB](AABB.md) 边距 (BroadPhase 膨胀, = 0.1)

- 签名:

```csharp
public static bool IsValid(FP value)
```

- 源码位置: [Collision/Shapes/ShapeTypes.cs:397](../Collision/Shapes/ShapeTypes.cs)
- 返回值: `bool`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `value` | [FP](FP.md) | 调用方传入的业务参数。 |

### 伪代码

1. 返回 `value.RawValue != long.MaxValue && value.RawValue != long.MinValue`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[FP](FP.md)
