# ContactConstraintFPW4 (SIMD 4-lane 接触约束)

> 所属模块: [M03 TGS GraphColoring](../Module_03_TGS_GraphColoring.md)  
> 目标文件: `Solver/ContactConstraintTypes.cs`  
> 复用: `FixedBox2DV3/Dynamics/ContactSolver.cs` 43-60行

## 职责

4 个接触约束打包的 SIMD 宽体结构。每个 "lane" 对应一个 ContactSim 的求解数据。同色约束按 4 个一组打包, 向量化求解。

## 所属关系

- **逻辑所属**: ConstraintGraph.GraphColor[i].ContactConstraints 数组元素
- **构建者**: ContactSolverFunc.PrepareContactsTask (从 ContactSim gather + pack)
- **使用者**: ContactSolverFunc.WarmStartContactsTask/SolveContactsTask/ApplyRestitutionTask

---

## 结构体定义

```csharp
public struct ContactConstraintFPW4
{
    // --- Body SimIndex (4-lane, BodyStateSoA 中的连续索引) ---
    // Prepare 阶段: IndexA = EntityToSim[contact.BodyEntityIdxA]
    // Solve 热循环: 直接用 IndexA/B 索引 BodyStateSoA, 零间接寻址
    public int4 IndexA;
    public int4 IndexB;

    // --- 逆质量/惯性 (Prepare 阶段从 BodySimSoA 缓存) ---
    // Prepare: InvMassA = BodySimSoA.InvMass[IndexA]
    // Solve 热循环直接读 FPW4 中缓存的值, 不再访问 BodySimSoA
    public FPW4 InvMassA, InvIA;
    public FPW4 InvMassB, InvIB;

    // --- 碰撞法线 (世界空间, 从 A 指向 B) ---
    public FVec2W4 Normal;

    // --- 摩擦系数 (混合后) ---
    public FPW4 Friction;

    // --- Softness 参数 (BiasRate, MassScale, ImpulseScale) ---
    public FPW4 BiasRate;
    public FPW4 MassScale;
    public FPW4 ImpulseScale;

    // --- 接触点 1 ---
    public FVec2W4 AnchorA1, AnchorB1;
    public FPW4 BaseSeparation1;
    public FPW4 NormalMass1, TangentMass1;
    public FPW4 MaxNormalImpulse1;

    // --- 接触点 2 ---
    public FVec2W4 AnchorA2, AnchorB2;
    public FPW4 BaseSeparation2;
    public FPW4 NormalMass2, TangentMass2;
    public FPW4 MaxNormalImpulse2;

    // --- 冲量累积 ---
    public FPW4 NormalImpulse1, TangentImpulse1;
    public FPW4 NormalImpulse2, TangentImpulse2;

    // --- Restitution ---
    public FPW4 Restitution;
    public FPW4 RelativeVelocity1, RelativeVelocity2;

    // --- MaxNormalImpulse (用于 Restitution 跳过判断) ---
    // 语义: Solve 过程中施加的最大 **增量** 法向冲量 (delta, 非 total)。
    // 若 MaxNormalImpulse == 0, 说明约束在全部子步中未产生新冲量 (仅 warm start),
    // ApplyRestitution 跳过此约束 (避免无意义的弹性计算)。
    //
    // ⚠ 旧 FixedBox2DV3 SIMD 路径移植 Bug:
    //   旧代码: MaxNormalImpulse = max(MaxNormalImpulse, newImpulse)  ← total (错误)
    //   Overflow: MaxNormalImpulse = max(MaxNormalImpulse, impulse)   ← delta (正确, 对齐 Box2D v3 C)
    //   新框架统一: MaxNormalImpulse = max(MaxNormalImpulse, delta)
}
```

**Size**: **1088B** (30 个 SIMD 字段, 打包 4 约束 = 272B/constraint)

详细内存拆解:
| 字段组 | 字段数 | 类型 | 小计 |
|--------|--------|------|------|
| IndexA/B | 2 | int4 (16B) | 32B |
| InvMassA/B, InvIA/B | 4 | FPW4 (32B) | 128B |
| Normal | 1 | FVec2W4 (64B) | 64B |
| Friction + Softness (3) | 4 | FPW4 | 128B |
| Anchors (A1/B1/A2/B2) | 4 | FVec2W4 | 256B |
| NormalMass/TangentMass (×2) | 4 | FPW4 | 128B |
| BaseSeparation/MaxNormalImpulse (×2) | 4 | FPW4 | 128B |
| NormalImpulse/TangentImpulse (×2) | 4 | FPW4 | 128B |
| Restitution + RelativeVelocity (×2) | 3 | FPW4 | 96B |
| **总计** | **30** | | **1088B** |

注: 1088B Solve 热循环的 working set (~1088B struct + ~448B body states = ~1536B = 24 cache lines) 可在 L1 驻留。如果 profiling 发现 L1 miss 率过高, 可考虑将 Restitution 相关冷字段 (~192B) 拆分为独立数组。

---

## 填充约束 (Padding)

每色约束数未必是 4 的倍数。不足 4 时用 "空约束" 填充:
- IndexA/IndexB 设为 NullSimIndex = 0 (哨兵 body: 零速度, InvMass=0)
- InvMass/InvI 为 0 (冲量施加到哨兵 body 无效果)
- Friction/Restitution 为 0

**最坏浪费**: 每色最多 3 个 padding, 共 11 色 * 3 = 33 个空约束 (第 12 桶为 overflow 标量, 不 padding)。
