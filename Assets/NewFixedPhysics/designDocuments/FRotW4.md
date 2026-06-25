# FRotW4

## 开头综述

- 类型: `struct`
- 命名空间: `CustomECS.Physics`
- 说明: 四路旋转 (余弦/正弦 SoA: C,S 各为 )。 4-wide rotation: cosine/sine lanes in .
- 源码位置:
  - [FixedPointSimd.cs:426](../FixedPointSimd.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `C` | [FPW4](FPW4.md) | 数据成员，供类型方法读取或更新。 |
| `S` | [FPW4](FPW4.md) | 数据成员，供类型方法读取或更新。 |
| `Identity` | FRotW4 | 静态缓存或全局共享数据。 |

### 方法参数总览

| 方法 | 参数 | 类型 | 注解 |
|---|---|---|---|
| [FRotW4](#frotw4) | `c` | [FPW4](FPW4.md) | 调用方传入的业务参数。 |
| [FRotW4](#frotw4) | `s` | [FPW4](FPW4.md) | 调用方传入的业务参数。 |
| [RotateVector](#rotatevector) | `q` | FRotW4 | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [RotateVector](#rotatevector) | `v` | [FVec2W4](FVec2W4.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [InvRotateVector](#invrotatevector) | `q` | FRotW4 | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [InvRotateVector](#invrotatevector) | `v` | [FVec2W4](FVec2W4.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [IntegrateRotation](#integraterotation) | `dq` | FRotW4 | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [IntegrateRotation](#integraterotation) | `hw` | [FPW4](FPW4.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [Normalize](#normalize) | `q` | FRotW4 | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [MulRot](#mulrot) | `a` | FRotW4 | `in` 参数，以只读引用方式传入以减少拷贝。 |
| [MulRot](#mulrot) | `b` | FRotW4 | `in` 参数，以只读引用方式传入以减少拷贝。 |

### 内部引用

[FPW4](FPW4.md), [FVec2W4](FVec2W4.md)

## FRotW4

- 签名:

```csharp
public FRotW4(FPW4 c, FPW4 s)
```

- 源码位置: [FixedPointSimd.cs:430](../FixedPointSimd.cs)
- 返回值: 构造函数，返回新建对象或完成实例初始化。

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `c` | [FPW4](FPW4.md) | 调用方传入的业务参数。 |
| `s` | [FPW4](FPW4.md) | 调用方传入的业务参数。 |

### 伪代码

1. 更新 `C`.
2. 更新 `S`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。

### 关联类型

[FPW4](FPW4.md)

## RotateVector

单位旋转 (C=`One` 广播, S=0)。 Identity: C.broadcast(One), S zero.

- 签名:

```csharp
public static FVec2W4 RotateVector(in FRotW4 q, in FVec2W4 v)
```

- 源码位置: [FixedPointSimd.cs:447](../FixedPointSimd.cs)
- 返回值: `[FVec2W4](FVec2W4.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `q` | in FRotW4 | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `v` | in [FVec2W4](FVec2W4.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |

### 伪代码

1. 返回 `new FVec2W4(`.
2. 调用 `FPW4.Sub(...)`.
3. 调用 `FPW4.Add(...)`.

### 代码注解

- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[FPW4](FPW4.md), [FVec2W4](FVec2W4.md)

## InvRotateVector

- 签名:

```csharp
public static FVec2W4 InvRotateVector(in FRotW4 q, in FVec2W4 v)
```

- 源码位置: [FixedPointSimd.cs:459](../FixedPointSimd.cs)
- 返回值: `[FVec2W4](FVec2W4.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `q` | in FRotW4 | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `v` | in [FVec2W4](FVec2W4.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |

### 伪代码

1. 返回 `new FVec2W4(`.
2. 调用 `FPW4.Add(...)`.
3. 调用 `FPW4.Sub(...)`.

### 代码注解

- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[FPW4](FPW4.md), [FVec2W4](FVec2W4.md)

## IntegrateRotation

- 签名:

```csharp
public static FRotW4 IntegrateRotation(in FRotW4 dq, in FPW4 hw)
```

- 源码位置: [FixedPointSimd.cs:471](../FixedPointSimd.cs)
- 返回值: `[FRotW4](FRotW4.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `dq` | in FRotW4 | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `hw` | in [FPW4](FPW4.md) | `in` 参数，以只读引用方式传入以减少拷贝。 |

### 伪代码

1. 更新 `var newC`.
2. 更新 `var newS`.
3. 返回 `Normalize(new FRotW4(newC, newS))`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[FPW4](FPW4.md)

## Normalize

- 签名:

```csharp
public static FRotW4 Normalize(in FRotW4 q)
```

- 源码位置: [FixedPointSimd.cs:483](../FixedPointSimd.cs)
- 返回值: `[FRotW4](FRotW4.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `q` | in FRotW4 | `in` 参数，以只读引用方式传入以减少拷贝。 |

### 伪代码

1. 更新 `var mag2`.
2. 更新 `long m0`.
3. 更新 `long m1`.
4. 更新 `long m2`.
5. 更新 `long m3`.
6. 更新 `long inv0`.
7. 更新 `long inv1`.
8. 更新 `long inv2`.
9. 更新 `long inv3`.
10. 更新 `var invMag`.
11. 返回 `new FRotW4(FPW4.Mul(q.C, invMag), FPW4.Mul(q.S, invMag))`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[FP](FP.md), [FPW4](FPW4.md)

## MulRot

- 签名:

```csharp
public static FRotW4 MulRot(in FRotW4 a, in FRotW4 b)
```

- 源码位置: [FixedPointSimd.cs:508](../FixedPointSimd.cs)
- 返回值: `[FRotW4](FRotW4.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `a` | in FRotW4 | `in` 参数，以只读引用方式传入以减少拷贝。 |
| `b` | in FRotW4 | `in` 参数，以只读引用方式传入以减少拷贝。 |

### 伪代码

1. 返回 `new FRotW4(`.
2. 调用 `FPW4.Sub(...)`.
3. 调用 `FPW4.Add(...)`.

### 代码注解

- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[FPW4](FPW4.md)
