# JointWarmStartCache

## 开头综述

- 类型: `struct`
- 命名空间: `CustomECS.Physics`
- 说明: 关节 WarmStart 预计算缓存。Prepare 阶段 per-type 填充, Pack 阶段 4 个一组打包为 。 64B = 1 cache line。混合类型自由打包。 所有字段为世界空间 Q31.32 定点数。
- 源码位置:
  - [Solver/JointConstraintFPW4.cs:34](../Solver/JointConstraintFPW4.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `Px` | [FP](FP.md) | 数据成员，供类型方法读取或更新。 |
| `Py` | [FP](FP.md) | 合成线性冲量 X (世界空间)。 |
| `AxialA` | [FP](FP.md) | 合成线性冲量 Y (世界空间)。 |
| `AxialB` | [FP](FP.md) | Body A 合成角度冲量贡献。对称关节 AxialA==AxialB; Mouse AxialA=0。 |
| `rAx` | [FP](FP.md) | Body B 合成角度冲量贡献。 |
| `rAy` | [FP](FP.md) | 旋转后锚臂 A X (世界空间, 相对于质心)。Motor/Mouse 为 0。 |
| `rBx` | [FP](FP.md) | 旋转后锚臂 A Y。 |
| `rBy` | [FP](FP.md) | 旋转后锚臂 B X (世界空间, 相对于质心)。 |

### 方法参数总览

未检测到显式方法。

### 内部引用

[FP](FP.md)
