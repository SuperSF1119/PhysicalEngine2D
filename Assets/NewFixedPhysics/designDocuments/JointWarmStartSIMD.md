# JointWarmStartSIMD

## 开头综述

- 类型: `class`
- 命名空间: `CustomECS.Physics`
- 说明: 关节 WarmStart 统一 SIMD 函数。无 type-switch, 所有关节使用同一公式: vA -= invMassA * P;  wA -= invIA * (cross(rA, P) + AxialA); vB += invMassB * P;  wB += invIB * (cross(rB, P) + AxialB); 与 `WarmStartContactFPW4` 模式一致。
- 源码位置:
  - [Solver/JointConstraintFPW4.cs:138](../Solver/JointConstraintFPW4.cs)

### 字段与属性概览

未检测到显式字段或属性。

### 方法参数总览

| 方法 | 参数 | 类型 | 注解 |
|---|---|---|---|
| [WarmStartJointFPW4](#warmstartjointfpw4) | `states` | [BodyStateSoA](BodyStateSoA.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| [WarmStartJointFPW4](#warmstartjointfpw4) | `c` | [JointConstraintFPW4](JointConstraintFPW4.md) | `ref` 参数，方法会直接读写调用方传入的值。 |

### 内部引用

[BodyStateSoA](BodyStateSoA.md), [JointConstraintFPW4](JointConstraintFPW4.md)

## WarmStartJointFPW4

- 签名:

```csharp
public static void WarmStartJointFPW4(ref BodyStateSoA states, ref JointConstraintFPW4 c)
```

- 源码位置: [Solver/JointConstraintFPW4.cs:140](../Solver/JointConstraintFPW4.cs)
- 返回值: 无返回值

### 入参

| 参数 | 类型 | 注解 |
|---|---|---|
| `states` | ref [BodyStateSoA](BodyStateSoA.md) | `ref` 参数，方法会直接读写调用方传入的值。 |
| `c` | ref [JointConstraintFPW4](JointConstraintFPW4.md) | `ref` 参数，方法会直接读写调用方传入的值。 |

### 伪代码

1. 更新 `BodyVelocityFPW4 bA`.
2. 更新 `BodyVelocityFPW4 bB`.
3. 更新 `bA.V.X`.
4. 更新 `bA.V.Y`.
5. 更新 `bB.V.X`.
6. 更新 `bB.V.Y`.
7. 更新 `FPW4 crossA`.
8. 更新 `FPW4 crossB`.
9. 更新 `bA.W`.
10. 更新 `bB.W`.
11. 调用 `ContactSolverFunc.ScatterBodyVelocity(...)`.
12. 调用 `ContactSolverFunc.ScatterBodyVelocity(...)`.

### 代码注解

- 该语句会改变局部变量、字段或缓冲区状态。
- 该语句依赖其他方法或子系统完成实际工作。

### 关联类型

[BodyStateSoA](BodyStateSoA.md), [BodyVelocityFPW4](BodyVelocityFPW4.md), [ContactSolverFunc](ContactSolverFunc.md), [FPW4](FPW4.md), [JointConstraintFPW4](JointConstraintFPW4.md)
