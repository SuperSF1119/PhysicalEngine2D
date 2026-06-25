# Circle

## 开头综述

- 类型: `struct`
- 命名空间: `CustomECS.Physics`
- 说明: 圆形碰撞基元。24B = Center(16B) + Radius(8B)。 碰撞计算中最轻量的形状 (~50 cycles/pair)。 ECS 存储: 对应 CircleGeo_N (32B, 额外含预计算 RadiusSq 加速距离判定)。 功能: 圆-圆 (CC)、胶囊-圆 (CpC)、多边形-圆 (PC)、线段-圆 (SC)、链段-圆 (ChC) 碰撞对的参数。
- 源码位置:
  - [Collision/Shapes/ShapeTypes.cs:33](../Collision/Shapes/ShapeTypes.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `Center` | [FVector2](FVector2.md) | 数据成员，供类型方法读取或更新。 |
| `Radius` | [FP](FP.md) | 圆心位置 (本地空间, Q31.32) |

### 方法参数总览

| 方法 | 参数 | 类型 | 注解 |
|---|---|---|---|
| [Circle](#circle) | `center` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |
| [Circle](#circle) | `radius` | [FP](FP.md) | 调用方传入的业务参数。 |

### 内部引用

[FP](FP.md), [FVector2](FVector2.md)

## Circle

半径 (Q31.32, > 0)

- 签名:

```csharp
public Circle(FVector2 center, FP radius)
```

- 源码位置: [Collision/Shapes/ShapeTypes.cs:40](../Collision/Shapes/ShapeTypes.cs)
- 返回值: 构造函数，返回新建对象或完成实例初始化。

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `center` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |
| `radius` | [FP](FP.md) | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `Center`.
2. 更新 `Radius`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。

### 关联类型

[FP](FP.md), [FVector2](FVector2.md)
