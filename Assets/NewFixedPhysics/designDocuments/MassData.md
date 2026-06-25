# MassData

## 开头综述

- 类型: `struct`
- 命名空间: `CustomECS.Physics`
- 说明: 形状质量数据。[MassComputation](MassComputation.md).ComputeXxxMass 的输出。 32B = Mass(8B) + Center(16B) + RotationalInertia(8B) 功能: 创建 Shape 时计算, 用于设置 Body 的 [PhysMassProps](PhysMassProps.md) (InvMass/InvInertia)。
- 源码位置:
  - [Collision/Shapes/ShapeTypes.cs:249](../Collision/Shapes/ShapeTypes.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `Mass` | [FP](FP.md) | 数据成员，供类型方法读取或更新。 |
| `Center` | [FVector2](FVector2.md) | 质量 (kg, Q31.32) |
| `RotationalInertia` | [FP](FP.md) | 质心位置 (本地空间) |

### 方法参数总览

未检测到显式方法。

### 内部引用

[FP](FP.md), [FVector2](FVector2.md), [MassComputation](MassComputation.md), [PhysMassProps](PhysMassProps.md)
