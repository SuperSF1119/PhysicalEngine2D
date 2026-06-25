# Segment

## 开头综述

- 类型: `struct`
- 命名空间: `CustomECS.Physics`
- 说明: 线段碰撞基元。32B = Point1(16B) + Point2(16B)。 零厚度: 只用于单面碰撞检测 (如地形边缘)。 ECS 存储: 对应 SegmentGeo_N (32B, 已天然对齐)。 功能: 线段碰撞对 (SC/SCp/SP) 的参数。也是 [ChainSegment](ChainSegment.md) 的核心组成部分。
- 源码位置:
  - [Collision/Shapes/ShapeTypes.cs:114](../Collision/Shapes/ShapeTypes.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `Point1` | [FVector2](FVector2.md) | 数据成员，供类型方法读取或更新。 |
| `Point2` | [FVector2](FVector2.md) | 端点 1 (本地空间, Q31.32) |

### 方法参数总览

| 方法 | 参数 | 类型 | 注解 |
|---|---|---|---|
| [Segment](#segment) | `point1` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |
| [Segment](#segment) | `point2` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |

### 内部引用

[ChainSegment](ChainSegment.md), [FVector2](FVector2.md)

## Segment

端点 2 (本地空间, Q31.32)

- 签名:

```csharp
public Segment(FVector2 point1, FVector2 point2)
```

- 源码位置: [Collision/Shapes/ShapeTypes.cs:121](../Collision/Shapes/ShapeTypes.cs)
- 返回值: 构造函数，返回新建对象或完成实例初始化。

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `point1` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |
| `point2` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `Point1`.
2. 更新 `Point2`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。

### 关联类型

[FVector2](FVector2.md)
