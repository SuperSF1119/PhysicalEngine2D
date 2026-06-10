# WeldJoint (焊接约束)

> 所属模块: [M05 JointConstraints](../Module_05_JointConstraints.md)  
> 目标文件: `Joints/WeldJointFunc.cs`  
> 复用: `FixedBox2DV3/Dynamics/Joints/WeldJointFunc.cs` (~201行)  
> 特性: `[BurstCompile]` 静态函数, 标量求解

## 职责

焊接关节: 将两个 body 刚性连接 (消除所有相对运动)。可配置柔性使连接略有弹性 (用于可变形结构)。

- 3 约束: 2D 线性 (锚点重合) + 1D 角度 (相对角度固定)
- 柔性: LinearHertz/DampingRatio + AngularHertz/DampingRatio

## 所属关系

- **数据存储**: JointStore → `WeldPool` (`SideStoreBlock`, Per-Type SoA 池)
- **调用者**: JointSolverDispatch
- **读写**: BodyStateSoA

---

## WeldJoint struct

```csharp
/// <summary>
/// 焊接关节运行时求解数据。
/// 刚性连接: 线性 (2D) + 角度 (1D) = 3 约束。
/// 支持柔性配置 (弹簧-阻尼)。
/// </summary>
public struct WeldJoint
{
    public FP ReferenceAngle;            // 参考角度差
    
    public FP LinearHertz;               // 线性弹簧频率
    public FP LinearDampingRatio;        // 线性阻尼比
    public FP AngularHertz;              // 角度弹簧频率
    public FP AngularDampingRatio;       // 角度阻尼比
    
    public FVector2 LinearImpulse;       // 线性累积冲量 (2D)
    public FP AngularImpulse;            // 角度累积冲量
    
    public Softness LinearSoftness;      // 线性 Softness (from Hertz/Damping)
    public Softness AngularSoftness;     // 角度 Softness
    
    public int IndexA;
    public int IndexB;
    public FVector2 AnchorA;
    public FVector2 AnchorB;
    public FVector2 DeltaCenter;
    public FP DeltaAngle;
}
```

---

## 求解函数

```csharp
/// <summary>
/// 构建焊接约束。计算 2x2 线性有效质量、角度有效质量。
/// LinearHertz/AngularHertz > 0 时启用 Softness, 否则硬约束。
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
/// 1. 角度约束 (角速度差 → 扭矩冲量, Softness)
/// 2. 线性约束 (2D 锚点分离 → 力冲量, 2x2 质量矩阵, Softness)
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
Body A ═══╪═══ Body B   (焊接)

约束:
  1. AnchorA_world == AnchorB_world    (2D linear)
  2. angleB - angleA == ReferenceAngle (1D angular)

柔性时: 弹簧允许微小变形 (用于桥梁、建筑物等)
刚性时: Hertz=0 → 完全锁定
```

应用: 复合体构建、可破坏结构、刚性连接件。
