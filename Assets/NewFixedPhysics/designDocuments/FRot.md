# FRot

## 开头综述

- 类型: `struct`
- 命名空间: `CustomECS.Physics`
- 说明: 定点数 2D 旋转 (cos, sin 形式)。16B = [FP](FP.md)(8B) × 2。 对齐 [PhysTransform](PhysTransform.md) 的 RotC/RotS 字段, 公共 API 使用此类型传递旋转。
- 源码位置:
  - [Events/EventTypes.cs:28](../Events/EventTypes.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `Cos` | [FP](FP.md) | 数据成员，供类型方法读取或更新。 |
| `Sin` | [FP](FP.md) | 旋转角余弦 cos(θ) (Q31.32 定点数) |
| `Identity` | FRot | 静态缓存或全局共享数据。 |

### 方法参数总览

| 方法 | 参数 | 类型 | 注解 |
|---|---|---|---|
| [FRot](#frot) | `cos` | [FP](FP.md) | 调用方传入的业务参数。 |
| [FRot](#frot) | `sin` | [FP](FP.md) | 调用方传入的业务参数。 |

### 内部引用

[FP](FP.md), [PhysTransform](PhysTransform.md)

## FRot

旋转角正弦 sin(θ) (Q31.32 定点数)

- 签名:

```csharp
public FRot(FP cos, FP sin)
```

- 源码位置: [Events/EventTypes.cs:35](../Events/EventTypes.cs)
- 返回值: 构造函数，返回新建对象或完成实例初始化。

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `cos` | [FP](FP.md) | 调用方传入的业务参数。 |
| `sin` | [FP](FP.md) | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `Cos`.
2. 更新 `Sin`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。

### 关联类型

[FP](FP.md)
