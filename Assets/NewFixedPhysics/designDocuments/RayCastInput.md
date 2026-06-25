# RayCastInput

## 开头综述

- 类型: `struct`
- 命名空间: `CustomECS.Physics`
- 说明: 射线投射输入。 功能: 定义射线的起点、方向和最大投射比例, 供 RayCastXxx 系列函数使用。
- 源码位置:
  - [Collision/ManifoldTypes.cs:267](../Collision/ManifoldTypes.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `Origin` | [FVector2](FVector2.md) | 数据成员，供类型方法读取或更新。 |
| `Translation` | [FVector2](FVector2.md) | 射线起点 (世界空间) |
| `MaxFraction` | [FP](FP.md) | 射线方向向量 (非归一化, 长度即最大距离的基准) |

### 方法参数总览

| 方法 | 参数 | 类型 | 注解 |
|---|---|---|---|
| [RayCastInput](#raycastinput) | `origin` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |
| [RayCastInput](#raycastinput) | `translation` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |
| [RayCastInput](#raycastinput) | `maxFraction` | [FP](FP.md) | 数量、容量或边界参数。 |

### 内部引用

[FP](FP.md), [FVector2](FVector2.md)

## RayCastInput

最大投射比例 [0, huge), 实际距离 = |Translation| * MaxFraction

- 签名:

```csharp
public RayCastInput(FVector2 origin, FVector2 translation, FP maxFraction)
```

- 源码位置: [Collision/ManifoldTypes.cs:277](../Collision/ManifoldTypes.cs)
- 返回值: 构造函数，返回新建对象或完成实例初始化。

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `origin` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |
| `translation` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |
| `maxFraction` | [FP](FP.md) | 数量、容量或边界参数。 |

### 伪代码

1. 更新 `Origin`.
2. 更新 `Translation`.
3. 更新 `MaxFraction`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。

### 关联类型

[FP](FP.md), [FVector2](FVector2.md)
