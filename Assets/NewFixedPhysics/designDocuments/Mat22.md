# Mat22

## 开头综述

- 类型: `struct`
- 命名空间: `CustomECS.Physics`
- 父类型: [B2Math](B2Math.md)
- 说明: 2×2 列主序矩阵。2×2 column-major matrix.
- 源码位置:
  - [FixedPointMath.cs:1558](../FixedPointMath.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `Cx` | [FVector2](FVector2.md) | 数据成员，供类型方法读取或更新。 |
| `Cy` | [FVector2](FVector2.md) | 列 0。Column 0. |

### 方法参数总览

| 方法 | 参数 | 类型 | 注解 |
|---|---|---|---|
| [Mat22](#mat22) | `cx` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |
| [Mat22](#mat22) | `cy` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |

### 内部引用

[FVector2](FVector2.md)

## Mat22

列 1。Column 1.

- 签名:

```csharp
public Mat22(FVector2 cx, FVector2 cy)
```

- 源码位置: [FixedPointMath.cs:1563](../FixedPointMath.cs)
- 返回值: 构造函数，返回新建对象或完成实例初始化。

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `cx` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |
| `cy` | [FVector2](FVector2.md) | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `Cx`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。

### 关联类型

[FVector2](FVector2.md)
