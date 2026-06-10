# Wheel / Motor / Mouse Joint (车轮/马达/鼠标)

> 所属模块: [M05 JointConstraints](../Module_05_JointConstraints.md)  
> 目标文件: `Joints/OtherJointFunc.cs`  
> 复用: `FixedBox2DV3/Dynamics/Joints/OtherJointFunc.cs` (~642行)  
> 特性: `[BurstCompile]` 静态函数, 标量求解

## 职责

三种相对简单或特殊的关节, 共享一个源文件:

---

## 1. WheelJoint (车轮关节)

### 功能

Prismatic (轴向弹簧) + Revolute (旋转) 的组合。body B 可沿 body A 的轴弹簧悬挂, 同时可自由旋转 (或马达驱动旋转)。

### WheelJoint struct

```csharp
/// <summary>
/// 车轮关节: 悬挂弹簧 + 旋转自由度 + 可选马达。
/// </summary>
public struct WheelJoint
{
    public FVector2 LocalAxisA;      // body A 局部悬挂轴
    public FP PerpMass;              // 垂直方向有效质量
    public FP AxialMass;             // 轴向有效质量
    
    public FP MotorSpeed;            // 马达目标角速度
    public FP MaxMotorTorque;        // 马达最大扭矩
    public FP LowerTranslation;      // 轴向下限
    public FP UpperTranslation;      // 轴向上限
    
    public FP Hertz;                 // 悬挂弹簧频率
    public FP DampingRatio;          // 悬挂阻尼
    
    public FP PerpImpulse;           // 垂直约束冲量
    public FP AxialImpulse;          // 轴向弹簧冲量
    public FP MotorImpulse;          // 马达冲量
    public FP LowerImpulse;          // 下限冲量
    public FP UpperImpulse;          // 上限冲量
    
    public Softness AxialSoftness;   // 轴向弹簧 Softness
    
    public int IndexA, IndexB;
    public FVector2 AnchorA, AnchorB;
    public FVector2 Axis, Perp;
    public FVector2 DeltaCenter;
    
    public bool EnableSpring;
    public bool EnableLimit;
    public bool EnableMotor;
}
```

### 求解函数

```csharp
/// <summary>构建车轮约束: 悬挂轴/垂直方向有效质量, Softness</summary>
[BurstCompile]
public static void Prepare(
ref SideStoreBlock pool,
    int localIndex,
    in JointPrepareContext context);
```

WarmStart 由统一 SIMD（`JointConstraintFPW4`）处理；见 [JointSolverIntegration.md §7b](JointSolverIntegration.md)。

```csharp
/// <summary>
/// 求解:
/// 1. 马达约束 (角速度)
/// 2. 轴向限制 (lower/upper)
/// 3. 轴向弹簧 (Softness)
/// 4. 垂直约束 (硬约束, body B 不离开轴)
/// </summary>
[BurstCompile]
public static void Solve(
ref SideStoreBlock pool,
    int localIndex,
    in JointSolveContext context,
    bool useBias);
```

应用: 车辆悬挂、滚轮。

---

## 2. MotorJoint (位置/旋转马达)

### 功能

驱动 body B 到相对于 body A 的目标偏移 (线性 + 角度)。无硬约束, 通过最大力/扭矩软限制。

### MotorJoint struct

```csharp
/// <summary>
/// 马达关节: 驱动 body B 到目标位置/角度偏移。
/// </summary>
public struct MotorJoint
{
    public FVector2 LinearOffset;    // 目标线性偏移 (body A 局部坐标)
    public FP AngularOffset;         // 目标角度偏移
    public FP MaxForce;              // 最大驱动力
    public FP MaxTorque;             // 最大驱动扭矩
    public FP CorrectionFactor;      // 位置校正系数 (0-1)
    
    public FVector2 LinearImpulse;   // 线性累积冲量
    public FP AngularImpulse;        // 角度累积冲量
    
    public int IndexA, IndexB;
    public FVector2 AnchorA, AnchorB;
    public FVector2 DeltaCenter;
    public FP DeltaAngle;
}
```

### 求解函数

```csharp
/// <summary>构建马达约束: 计算目标偏移、有效质量</summary>
[BurstCompile]
public static void Prepare(
ref SideStoreBlock pool,
    int localIndex,
    in JointPrepareContext context);
```

WarmStart 由统一 SIMD（`JointConstraintFPW4`）处理；见 [JointSolverIntegration.md §7b](JointSolverIntegration.md)。

```csharp
/// <summary>
/// 求解:
/// 1. 角度马达 (角速度差 → 钳制到 MaxTorque × h)
/// 2. 线性马达 (2D 位置差 → 钳制到 MaxForce × h)
/// </summary>
[BurstCompile]
public static void Solve(
ref SideStoreBlock pool,
    int localIndex,
    in JointSolveContext context,
    bool useBias);
```

应用: 平台移动、NPC 跟随、软约束动画。

---

## 3. MouseJoint (鼠标拖拽)

### 功能

**单 body 关节** (仅 body B)。将 body B 的锚点拉向世界目标点 (鼠标位置)。

### MouseJoint struct

```csharp
/// <summary>
/// 鼠标关节: 拖拽 body B 到世界目标点。
/// 仅 body B 参与求解, body A 不存在 (IndexA 不使用)。
/// </summary>
public struct MouseJoint
{
    public FVector2 TargetA;         // 世界目标点 (用户每帧更新)
    public FP Hertz;                 // 弹簧频率
    public FP DampingRatio;          // 阻尼
    public FP MaxForce;              // 最大拖拽力
    
    public FVector2 LinearImpulse;   // 线性累积冲量
    
    public Softness Softness;        // 弹簧 Softness
    
    public int IndexB;               // 仅 body B 的索引
    public FVector2 AnchorB;         // body B 世界锚点
    public FVector2 DeltaCenter;
}
```

### 求解函数

```csharp
/// <summary>构建鼠标约束: 计算锚点、2x2 有效质量、Softness</summary>
[BurstCompile]
public static void Prepare(
ref SideStoreBlock pool,
    int localIndex,
    in JointPrepareContext context);
```

WarmStart 由统一 SIMD（`JointConstraintFPW4`）处理；见 [JointSolverIntegration.md §7b](JointSolverIntegration.md)。

```csharp
/// <summary>
/// 求解鼠标约束。注意: 无 useBias 参数 (始终使用 bias)。
/// 将 body B 锚点拉向 TargetA, 力钳制到 MaxForce。
/// </summary>
[BurstCompile]
public static void Solve(
ref SideStoreBlock pool,
    int localIndex,
    in JointSolveContext context);
```

### 特殊性

| 方面 | Mouse Joint | 其他关节 |
|------|-------------|---------|
| Body 数量 | 仅 body B | body A + body B |
| useBias 参数 | 无 (硬 bias) | 有 (biased/unbiased 两阶段) |
| 图着色 | 仅占用 bodyB BitSet | 占用 bodyA + bodyB |
| TargetA | 每帧用户更新 | 固定 (创建时确定) |

应用: 调试工具、拖拽交互。
