# RevoluteJoint (铰链/旋转约束)

> 所属模块: [M05 JointConstraints](../Module_05_JointConstraints.md)  
> 目标文件: `Joints/RevoluteJointFunc.cs`  
> 复用: `FixedBox2DV3/Dynamics/Joints/RevoluteJointFunc.cs` (~258行)  
> 特性: `[BurstCompile]` 静态函数, 标量求解

## 职责

铰链关节: 两 body 共享一个旋转点, 允许相对旋转。支持:
- 角度限制 (LowerAngle / UpperAngle)
- 旋转马达 (MotorSpeed + MaxMotorTorque)
- 弹簧柔性 (可选)

## 所属关系

- **数据存储**: JointStore → `RevolutePool` (`SideStoreBlock`, Per-Type SoA 池)
- **调用者**: JointSolverDispatch
- **读写**: BodyStateSoA

---

## RevoluteJoint struct

```csharp
/// <summary>
/// 铰链关节运行时求解数据。
/// 约束: 两 body 锚点重合 (2D linear) + 可选角度限制/马达 (1D angular)。
/// </summary>
public struct RevoluteJoint
{
    public FP ReferenceAngle;        // 创建时的参考角度差
    public FP LowerAngle;            // 角度下限
    public FP UpperAngle;            // 角度上限
    public FP MotorSpeed;            // 马达目标速度 (rad/s)
    public FP MaxMotorTorque;        // 马达最大扭矩
    
    public FVector2 Impulse;         // 线性约束累积冲量 (2D)
    public FP MotorImpulse;          // 马达累积冲量
    public FP LowerImpulse;          // 角度下限冲量
    public FP UpperImpulse;          // 角度上限冲量
    
    public FP AxialMass;             // 角度方向有效质量
    public Softness LinearSoftness;  // 线性约束 Softness
    public Softness AngularSoftness; // 角度约束 Softness
    
    public int IndexA;
    public int IndexB;
    public FVector2 AnchorA;         // 世界锚点 A
    public FVector2 AnchorB;         // 世界锚点 B
    public FVector2 DeltaCenter;
    public FP DeltaAngle;            // 当前角度差
    
    public bool EnableSpring;
    public bool EnableLimit;
    public bool EnableMotor;
}
```

---

## 求解函数

```csharp
/// <summary>
/// 构建铰链约束。计算世界锚点、2x2 有效质量矩阵、角度有效质量。
/// 若 EnableLimit: 计算当前角度, 判断是否在限制范围内。
/// </summary>
[BurstCompile]
public static void Prepare(
ref SideStoreBlock pool,
    int localIndex,
    in JointPrepareContext context);
```

WarmStart 由统一 SIMD（`JointConstraintFPW4`）处理，无 per-type WarmStart；见 [JointSolverIntegration.md §7b](JointSolverIntegration.md)。

```csharp
/// <summary>
/// 迭代求解:
/// 1. 马达约束 (角速度差 → 扭矩冲量, 钳制到 MaxMotorTorque × h)
/// 2. 角度限制 (lower/upper 分别求解, 非负钳制)
/// 3. 线性约束 (2D: 锚点分离 → 冲量, 使用 Softness)
/// </summary>
[BurstCompile]
public static void Solve(
ref SideStoreBlock pool,
    int localIndex,
    in JointSolveContext context,
    bool useBias);
```

---

## 物理模型

```
Body A ──┐
         │ 铰链点 (AnchorA == AnchorB 世界坐标)
Body B ──┘

线性约束 (2D): AnchorA_world == AnchorB_world
角度约束 (1D): LowerAngle <= angleB - angleA - ReferenceAngle <= UpperAngle
马达: angularVelocity(B) - angularVelocity(A) → MotorSpeed
```

Revolute 是最常用的关节类型 (门、摆锤、链条连接等)。
