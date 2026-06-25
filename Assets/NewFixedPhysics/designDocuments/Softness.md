# Softness

## 开头综述

- 类型: `struct`
- 命名空间: `CustomECS.Physics`
- 说明: 软约束参数三元组。控制 TGS 偏置求解的收敛行为, 替代传统 Baumgarte 位置校正。 BiasRate: 分离误差 → 偏置速度的比率 (类似弹簧刚度, s*BiasRate = 偏置速度)。 MassScale: 有效质量缩放 (1 = 刚性, &lt;1 = 柔性, 降低单次冲量幅度)。 ImpulseScale: 冲量累积缩放 (0 = 无累积修正, &gt;0 = 抑制过冲)。 分离状态三分支: (1) s&gt;0 投机分离: bias=s*invH, massScale=1, impulseScale=0; (2) s≤0 穿透 biased: bias=max(BiasRate*s, -PushOutVelocity), massScale=MassScale, impulseScale=ImpulseScale; (3) s≤0 穿透 unbiased: bias=0, massScale=1, impulseScale=0。 参考: Erin Catto "Solver2D" softness model。
- 源码位置:
  - [Solver/Softness.cs:29](../Solver/Softness.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `BiasRate` | [FP](FP.md) | 数据成员，供类型方法读取或更新。 |
| `MassScale` | [FP](FP.md) | 偏置比率 (Q31.32)。s * BiasRate = 偏置速度 (穿透校正)。 功能: SolveBiased — 控制穿透→速度修正的响应灵敏度。 |
| `ImpulseScale` | [FP](FP.md) | 有效质量缩放 (Q31.32)。1.0 = 刚性; &lt;1 = 柔性。 功能: SolveBiased — effectiveMass *= MassScale, 降低单次冲量使收敛更平滑。 |

### 方法参数总览

| 方法 | 参数 | 类型 | 注解 |
|---|---|---|---|
| [MakeSoft](#makesoft) | `hertz` | [FP](FP.md) | 调用方传入的业务参数。 |
| [MakeSoft](#makesoft) | `dampingRatio` | [FP](FP.md) | 调用方传入的业务参数。 |
| [MakeSoft](#makesoft) | `h` | [FP](FP.md) | 调用方传入的业务参数。 |
| [MakeHard](#makehard) | 无 | 无 | 无 |

### 内部引用

[FP](FP.md)

## MakeSoft

冲量累积缩放 (Q31.32)。0 = 无修正; &gt;0 = 抑制过冲。 功能: SolveBiased — impulseCorrection = ImpulseScale * totalNormalImpulse, 负反馈。

- 签名:

```csharp
public static Softness MakeSoft(FP hertz, FP dampingRatio, FP h)
```

- 源码位置: [Solver/Softness.cs:42](../Solver/Softness.cs)
- 返回值: `[Softness](Softness.md)`

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `hertz` | [FP](FP.md) | 调用方传入的业务参数。 |
| `dampingRatio` | [FP](FP.md) | 调用方传入的业务参数。 |
| `h` | [FP](FP.md) | 调用方传入的业务参数。 |

### 伪代码

1. 如果满足 `hertz.RawValue == 0`，进入条件分支。
2. 返回 `MakeHard()`.
3. 更新 `FP omega`.
4. 更新 `FP d`.
5. 更新 `FP k`.
6. 更新 `FP hd`.
7. 更新 `FP hhk`.
8. 更新 `FP denom`.
9. 如果满足 `denom.RawValue == 0`，进入条件分支。
10. 返回 `MakeHard()`.
11. 更新 `FP softness`.
12. 更新 `FP hk`.
13. 更新 `FP biasRate`.
14. 更新 `FP massScale`.

### 代码注解

- 分支条件会改变后续执行路径，需关注边界值。
- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[FP](FP.md)

## MakeHard

- 签名:

```csharp
public static Softness MakeHard()
```

- 源码位置: [Solver/Softness.cs:90](../Solver/Softness.cs)
- 返回值: `[Softness](Softness.md)`

### 入参

无

### 伪代码

1. 返回 `new Softness`.
2. 更新 `BiasRate`.
3. 更新 `MassScale`.
4. 更新 `ImpulseScale`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 返回语句决定调用方能获取的结果或提前结束条件。

### 关联类型

[FP](FP.md)
