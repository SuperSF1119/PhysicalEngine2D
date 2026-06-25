# JointConstraintFPW4

## 开头综述

- 类型: `struct`
- 命名空间: `CustomECS.Physics`
- 说明: 4 个关节的 WarmStart SIMD 打包数据。 不同类型可混合打包 (Prepare 已将冲量预计算为统一 P/Axial/r 格式)。 仅用于正式颜色 (0-10); Overflow 色无 body 互斥保证, 不可使用 [FPW4](FPW4.md)。 Padding lane: IndexA=IndexB=NullSimIndex(0), InvMass/InvI=0, 所有冲量=0。 Mouse lane: IndexA=NullSimIndex, InvMassA=InvIA=0, rAx=rAy=0, AxialA=0。
- 源码位置:
  - [Solver/JointConstraintFPW4.cs:78](../Solver/JointConstraintFPW4.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `IndexA` | int4 | 数据成员，供类型方法读取或更新。 |
| `IndexB` | int4 | 4 个关节的 Body A SimIndex (0=sentinel/static)。 |
| `InvMassA` | [FPW4](FPW4.md) | 4 个关节的 Body B SimIndex。 |
| `InvIA` | [FPW4](FPW4.md) | 4 个 Body A 逆质量 (Q31.32)。Sentinel/Static=0。 |
| `InvMassB` | [FPW4](FPW4.md) | 4 个 Body A 逆惯性 (Q31.32)。Sentinel/Static=0。 |
| `InvIB` | [FPW4](FPW4.md) | 4 个 Body B 逆质量 (Q31.32)。 |
| `Px` | [FPW4](FPW4.md) | 4 个 Body B 逆惯性 (Q31.32)。 |
| `Py` | [FPW4](FPW4.md) | 预计算合成线性冲量 X (4-lane)。 |
| `AxialA` | [FPW4](FPW4.md) | 预计算合成线性冲量 Y (4-lane)。 |
| `AxialB` | [FPW4](FPW4.md) | Body A 合成角度冲量 (4-lane)。 |
| `rAx` | [FPW4](FPW4.md) | Body B 合成角度冲量 (4-lane)。 |
| `rAy` | [FPW4](FPW4.md) | 旋转后锚臂 A X (4-lane)。 |
| `rBx` | [FPW4](FPW4.md) | 旋转后锚臂 A Y (4-lane)。 |
| `rBy` | [FPW4](FPW4.md) | 旋转后锚臂 B X (4-lane)。 |

### 方法参数总览

未检测到显式方法。

### 内部引用

[FPW4](FPW4.md)
