# PhysTransform

## 开头综述

- 类型: `struct`
- 命名空间: `CustomECS.Physics`
- 说明: Body 位置 + 旋转 (Q31.32 定点数)。BroadPhase 热路径, 每帧每 Body 必读。 32B = PosX(8B) + PosY(8B) + RotC(8B) + RotS(8B) 旋转以 cos/sin 形式存储, 避免每帧三角函数计算。 BroadPhase Pre-A 从此组件即时右移 16 位量化为 Q16.16, 消除独立 ShapeTransformQ16 组件。 功能: 存储世界空间位置和旋转 — BroadPhase Pre-A / Phase B Gather / CCD [Sweep](Sweep.md) / FinalizePositions 读写 内存布局: SoA (字段连续列) — [PhysicalComponentMemoryLayoutProvider](PhysicalComponentMemoryLayoutProvider.md) 显式返回字段偏移, PosX[Cap] | PosY[Cap] | RotC[Cap] | RotS[Cap] 各列 64B 对齐。
- 源码位置:
  - [Components/BodyComponents.cs:24](../Components/BodyComponents.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `PosX` | long | 数据成员，供类型方法读取或更新。 |
| `PosY` | long | 世界位置 X (Q31.32 定点数, long = [FP](FP.md).RawValue) |
| `RotC` | long | 世界位置 Y (Q31.32 定点数) |
| `RotS` | long | 旋转余弦 cos(θ) (Q31.32 定点数) |

### 方法参数总览

未检测到显式方法。

### 内部引用

[FP](FP.md), [PhysicalComponentMemoryLayoutProvider](PhysicalComponentMemoryLayoutProvider.md), [Sweep](Sweep.md)
