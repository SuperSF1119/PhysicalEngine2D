# Capsule

## 开头综述

- 类型: `struct`
- 命名空间: `CustomECS.Physics`
- 说明: 胶囊体碰撞基元。40B = Center1(16B) + Center2(16B) + Radius(8B)。 可视为线段被半径为 Radius 的圆扫掠形成的区域。 ECS 存储: 对应 CapsuleGeo_N (64B, 额外含预计算 Direction/HalfLength)。 功能: 胶囊碰撞对 (CpC/CpCp/SCp/PCp/ChCp) 的参数。CollideCapsules 内部将其转为 [Polygon](Polygon.md)。
- 源码位置:
  - [Collision/Shapes/ShapeTypes.cs:71](../Collision/Shapes/ShapeTypes.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `Center1` | [FVector2](FVector2.md) | 数据成员，供类型方法读取或更新。 |
| `Center2` | [FVector2](FVector2.md) | 端点 1 (本地空间, Q31.32) |
| `Radius` | [FP](FP.md) | 端点 2 (本地空间, Q31.32) |

### 方法参数总览

| 方法 | 参数 | 类型 | 注解 |
|---|---|---|---|
| [Capsule](#capsule) | `center1` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |
| [Capsule](#capsule) | `center2` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |
| [Capsule](#capsule) | `radius` | [FP](FP.md) | 调用方传入的业务参数。 |

### 内部引用

[FP](FP.md), [FVector2](FVector2.md), [Polygon](Polygon.md)

## Capsule

半径 (Q31.32, > 0)

- 签名:

```csharp
public Capsule(FVector2 center1, FVector2 center2, FP radius)
```

- 源码位置: [Collision/Shapes/ShapeTypes.cs:81](../Collision/Shapes/ShapeTypes.cs)
- 返回值: 构造函数，返回新建对象或完成实例初始化。

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `center1` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |
| `center2` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |
| `radius` | [FP](FP.md) | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `Center1`.
2. 更新 `Center2`.
3. 更新 `Radius`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。

### 关联类型

[FP](FP.md), [FVector2](FVector2.md)
