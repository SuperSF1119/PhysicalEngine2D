# PrismaticJoint (滑轨/平移约束)

> 所属模块: [M05 JointConstraints](../Module_05_JointConstraints.md)  
> 目标文件: `Joints/PrismaticJointFunc.cs`  
> 复用: `FixedBox2DV3/Dynamics/Joints/PrismaticJointFunc.cs` (~327行)  
> 特性: `[BurstCompile]` 静态函数, 标量求解

## 职责

滑轨关节: 约束 body B 沿 body A 的局部轴平移, 禁止垂直方向移动和相对旋转。支持:
- 平移限制 (LowerTranslation / UpperTranslation)
- 平移马达 (MotorSpeed + MaxMotorForce)
- 弹簧柔性 (可选)

## 所属关系

- **数据存储**: JointStore → `PrismaticPool` (`SideStoreBlock`, Per-Type SoA 池)
- **调用者**: JointSolverDispatch
- **读写**: BodyStateSoA

---

## PrismaticJoint struct

```csharp
/// <summary>
/// 滑轨关节运行时求解数据。
/// 约束: 相对旋转=0 (1D angular) + 垂直分离=0 (1D linear) + 可选轴向限制/马达。
/// </summary>
public struct PrismaticJoint
{
    public FVector2 LocalAxisA;          // body A 局部轴方向
    public FP ReferenceAngle;            // 参考角度差
    
    public FP LowerTranslation;          // 平移下限
    public FP UpperTranslation;          // 平移上限
    public FP MotorSpeed;                // 马达目标速度
    public FP MaxMotorForce;             // 马达最大力
    
    public FVector2 Impulse;             // (垂直约束 + 角度约束) 2D 累积冲量
    public FP MotorImpulse;              // 马达冲量
    public FP LowerImpulse;              // 下限冲量
    public FP UpperImpulse;              // 上限冲量
    
    public FP AxialMass;                 // 轴向有效质量
    public Softness PerpSoftness;        // 垂直约束 Softness
    public Softness AxialSoftness;       // 轴向约束 Softness
    
    public int IndexA;
    public int IndexB;
    public FVector2 AnchorA;
    public FVector2 AnchorB;
    public FVector2 Axis;                // 世界坐标轴方向
    public FVector2 DeltaCenter;
    public FP DeltaAngle;
    public FP Translation;               // 当前平移量
    
    public bool EnableSpring;
    public bool EnableLimit;
    public bool EnableMotor;
}
```

---

## 求解函数

```csharp
/// <summary>
/// 构建滑轨约束。计算世界轴方向、垂直/轴向有效质量、当前平移量。
/// Prismatic 是最复杂的关节之一 (2D 线性 + 1D 角度 + 可选轴向限制/马达)。
/// </summary>
[BurstCompile]
public static void Prepare(
ref SideStoreBlock pool,
    int localIndex,
    in JointPrepareContext context);
```

WarmStart 由统一 SIMD（`JointConstraintFPW4`）处理；见 [JointSolverIntegration.md §7b](JointSolverIntegration.md)。

```csharp
/// <summary>
/// 迭代求解:
/// 1. 轴向马达 (沿轴速度差 → 力冲量)
/// 2. 轴向限制 (lower/upper)
/// 3. 垂直 + 角度约束 (2D: perpendicular + angular, 使用 2x2 质量矩阵)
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
Body A:
  LocalAxisA ────────────────→  (轴方向)
         │
         ├── 平移范围: [LowerTranslation, UpperTranslation]
         │
Body B:  ● (沿轴滑动, 不能垂直偏离, 不能旋转)

约束:
  1. 垂直分量 = 0 (body B 不离开轴)
  2. 角度差 = ReferenceAngle (不旋转)
  3. [可选] LowerTranslation <= translation <= UpperTranslation
  4. [可选] 马达驱动轴向速度
```

应用: 电梯、活塞、滑动门。
