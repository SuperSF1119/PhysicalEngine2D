# DistanceJoint (距离约束)

> 所属模块: [M05 JointConstraints](../Module_05_JointConstraints.md)  
> 目标文件: `Joints/DistanceJointFunc.cs`  
> 复用: `FixedBox2DV3/Dynamics/Joints/DistanceJointFunc.cs` (~271行)  
> 特性: `[BurstCompile]` 静态函数, 标量求解

## 职责

两 body 之间的距离约束。支持:
- 固定距离 (刚杆)
- 弹簧 (Hertz + DampingRatio → Softness)
- 距离限制 (MinLength / MaxLength)

## 所属关系

- **数据存储**: JointStore → `DistancePool` (`SideStoreBlock`, Per-Type SoA 池)
- **调用者**: JointSolverDispatch (type switch)
- **读写**: BodyStateSoA（Prepare 经 `JointPrepareContext` 读 ECS/映射；Solve 经 `JointSolveContext.States`）

---

## DistanceJoint struct

```csharp
/// <summary>
/// 距离关节运行时求解数据。
/// </summary>
public struct DistanceJoint
{
    public FP Length;             // 目标距离
    public FP Hertz;             // 弹簧频率
    public FP DampingRatio;      // 阻尼比
    public FP MinLength;         // 距离下限
    public FP MaxLength;         // 距离上限
    
    public FP Impulse;           // 距离约束累积冲量
    public FP LowerImpulse;      // 下限冲量
    public FP UpperImpulse;      // 上限冲量
    
    public FP EffectiveMass;     // 有效质量 (along axis)
    public FP AxialMass;         // 轴向质量
    public Softness DistanceSoftness; // 弹簧软约束参数
    
    public int IndexA;           // BodyStateSoA 索引
    public int IndexB;
    public FVector2 AnchorA;     // 世界坐标锚点 A
    public FVector2 AnchorB;     // 世界坐标锚点 B
    public FVector2 DeltaCenter; // 质心差
    
    public bool EnableSpring;
    public bool EnableLimit;
}
```

---

## 求解函数

### Prepare（Per-Type Pool）

```csharp
/// <summary>
/// 构建距离约束。计算世界锚点、有效质量、Softness。
/// 从 Per-Type SoA 池槽位与 JointPrepareContext 读取 body 映射与 ECS 变换。
/// static body 的 BodySoA 索引映射为 0 (sentinel)。
/// </summary>
[BurstCompile]
public static void Prepare(
ref SideStoreBlock pool,
    int localIndex,
    in JointPrepareContext context);
```

### WarmStart

各类型不再实现独立 WarmStart：由 **统一 SIMD 内核** `JointConstraintFPW4` / `WarmStartJointsFPW4` 处理（Prepare 写入 `JointWarmStartCache`）。详见 [JointSolverIntegration.md §7b](JointSolverIntegration.md)。

### Solve（Per-Type Pool）

```csharp
/// <summary>
/// 迭代求解距离约束（标量余尾或 4-wide 批内调用）。
/// 1. 计算沿轴相对速度
/// 2. 若 EnableSpring: 使用 Softness bias 软约束
///    否则: 硬距离约束
/// 3. 若 EnableLimit: 钳制到 MinLength/MaxLength
/// 4. 施加冲量增量到 body velocity
/// useBias=true: 位置校正 (分离收敛)
/// useBias=false: 纯速度约束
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
Body A ----[spring/rigid]---- Body B
  ↑ AnchorA                    ↑ AnchorB

沿轴方向: d = |AnchorB - AnchorA|
约束: d == Length (或 MinLength <= d <= MaxLength)

有效质量: 1 / (invMassA + invMassB + cross(rA, axis)² * invIA + cross(rB, axis)² * invIB)
```
