# ContactConstraint (标量溢出接触约束)

> 所属模块: [M03 TGS GraphColoring](../Module_03_TGS_GraphColoring.md)  
> 目标文件: `Solver/ContactConstraintTypes.cs`  
> 特性: `[StructLayout(Sequential)]`, Burst 兼容

## 职责

标量版接触约束, 用于 overflow 桶 (超过 11 色的约束)。结构与 `ContactConstraintFPW4` 一一对应, 但每个字段为单 `FP`/`FVector2` 而非 `FPW4`/`FVec2W4`。

## 所属关系

- **逻辑所属**: ConstraintGraph.GraphColor[OverflowIndex].OverflowConstraints 数组元素
- **物理存储**: 预分配 NativeArray (ConstraintGraph 管理)
- **使用者**: ContactSolverFunc.*Overflow* 系列方法 (标量求解)

---

## 结构定义

```csharp
/// <summary>
/// 标量接触约束。用于 overflow 桶中无法并行的约束。
/// 字段布局与 ContactConstraintFPW4 相同, 但为单值版本。
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public struct ContactConstraint
{
    // --- Body SimIndex (Prepare 阶段: EntityToSim[contact.BodyEntityIdxA]) ---
    // Solve 热循环直接用 IndexA/B 索引 BodyStateSoA, 零间接寻址
    public int IndexA;           // 4B  BodyStateSoA SimIndex
    public int IndexB;           // 4B  BodyStateSoA SimIndex

    // --- 法向 ---
    public FVector2 Normal;      // 16B (FP x, FP y)

    // --- 接触点 1 ---
    public FVector2 AnchorA0;    // 16B body A 上锚点
    public FVector2 AnchorB0;    // 16B body B 上锚点
    public FP BaseSeparation0;   // 8B  初始分离
    public FP NormalImpulse0;    // 8B  法向累积冲量
    public FP TangentImpulse0;   // 8B  切向累积冲量
    public FP NormalMass0;       // 8B  法向有效质量
    public FP TangentMass0;      // 8B  切向有效质量
    public FP MaxNormalImpulse0; // 8B  最大法向冲量 (restitution)

    // --- 接触点 2 ---
    public FVector2 AnchorA1;    // 16B
    public FVector2 AnchorB1;    // 16B
    public FP BaseSeparation1;   // 8B
    public FP NormalImpulse1;    // 8B
    public FP TangentImpulse1;   // 8B
    public FP NormalMass1;       // 8B
    public FP TangentMass1;      // 8B
    public FP MaxNormalImpulse1; // 8B

    // --- 共享参数 ---
    public FP Friction;          // 8B  混合摩擦
    public FP Restitution;       // 8B  混合弹性
    public FP InvMassA;          // 8B
    public FP InvMassB;          // 8B
    public FP InvIA;             // 8B  逆转动惯量 A
    public FP InvIB;             // 8B

    public Softness Softness;    // 24B (BiasRate + MassScale + ImpulseScale)

    public int PointCount;       // 4B  实际接触点数 (1 or 2)
    // padding                   // 4B  (对齐到 8B)
}
```

## 内存对齐分析

| 区段 | 大小 |
|------|------|
| Body 引用 (IndexA, IndexB) | 8B |
| Normal | 16B |
| 接触点 1 (6 字段) | 72B |
| 接触点 2 (6 字段) | 72B |
| 共享参数 (6 FP) | 48B |
| Softness | 24B |
| PointCount + padding | 8B |
| **Total** | **248B** |

---

## 与 ContactConstraintFPW4 的对应关系

| ContactConstraint (标量) | ContactConstraintFPW4 (SIMD) |
|-------------------------|------------------------------|
| `FP NormalImpulse0` | `FPW4 NormalImpulse0` (4 lane) |
| `FVector2 AnchorA0` | `FVec2W4 AnchorA0` (4 lane) |
| `int IndexA` | `int4 IndexA` |
| 单次标量求解 | 一次处理 4 约束 |

Overflow 走标量路径时, `ContactSolverFunc.SolveOverflowContacts` 逐个遍历 `ContactConstraint` 数组, 逻辑与 SIMD 版完全一致, 仅无向量化。

---

## 实现注意事项

### 避免 248B 值拷贝

ContactConstraint 为 248B 的大型 struct。在 overflow 求解路径中, 必须通过 `ref` 或指针传递, 避免栈上值拷贝:

```csharp
// 正确: ref 传递, 零拷贝
ref ContactConstraint c = ref overflowConstraints[i];
SolveOverflowContact(ref c, ref stateA, ref stateB, useBias);

// 错误: 值拷贝 248B 到栈上
ContactConstraint c = overflowConstraints[i];  // 248B 拷贝
SolveOverflowContact(c, ...);                  // 再次 248B 拷贝 (传参)
```

所有 overflow 系列函数 (`PrepareOverflowContacts`, `SolveOverflowContacts`, `WarmStartOverflowContacts`, `ApplyOverflowRestitution`, `StoreOverflowImpulses`) 应使用 `ref ContactConstraint` 参数或通过指针 `ContactConstraint*` 索引。
