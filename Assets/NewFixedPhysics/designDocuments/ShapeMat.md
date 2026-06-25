# ShapeMat

## 开头综述

- 类型: `struct`
- 命名空间: `CustomECS.Physics`
- 说明: 表面材质数据布局 (每 Shape Slot 一份)。仅在 Phase B Gather 候选碰撞对时读取。 纯数据 struct, 不实现 IEcsComponent。运行时指针转换: ShapeMat* arr = (ShapeMat*)(companionSlotPtr + Cap * 32) 32B = Friction(8B) + Restitution(8B) + RollingResistance(8B) + TangentSpeed(8B) 功能: 碰撞表面材质参数 — Phase B Gather → [ContactStore](ContactStore.md) / MergeContacts 材质混合
- 源码位置:
  - [Components/ShapeCompanionComponents.cs:72](../Components/ShapeCompanionComponents.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `Friction` | long | 数据成员，供类型方法读取或更新。 |
| `Restitution` | long | 摩擦系数 (Q31.32, 默认 0.6) |
| `RollingResistance` | long | 弹性恢复系数 (Q31.32, 0=不弹, 1=完美弹性) |
| `TangentSpeed` | long | 滚动阻力 (Q31.32) |

### 方法参数总览

未检测到显式方法。

### 内部引用

[ContactStore](ContactStore.md)
