# BodyMoveEvent

## 开头综述

- 类型: `struct`
- 命名空间: `CustomECS.Physics`
- 说明: 每帧每个 awake body 产生一个 BodyMoveEvent。 用于渲染侧同步 transform (视觉 interpolation 的源数据)。 FellAsleep: body 在本步从 awake → sleep (由 M06 SleepSystem 设置)。 大小: 48B
- 源码位置:
  - [Events/EventTypes.cs:186](../Events/EventTypes.cs)

### 字段与属性概览

| 名称 | 类型 | 注解 |
|---|---|---|
| `Position` | [FVector2](FVector2.md) | 数据成员，供类型方法读取或更新。 |
| `Rotation` | [FRot](FRot.md) | 世界坐标位置 (16B, Q31.32) |
| `BodyId` | [BodyHandle](BodyHandle.md) | 旋转 (16B, cos/sin 形式) |
| `FellAsleep` | int | Body 句柄 (8B, 含 EcsEntity + WorldIndex) |
| `_pad0` | int | 是否在本步进入休眠 (4B, 0=false, 1=true)。 使用 int 而非 bool 避免 blittable 问题。 用户可根据此标志停止插值、切换渲染状态等。 |

### 方法参数总览

未检测到显式方法。

### 内部引用

[BodyHandle](BodyHandle.md), [FRot](FRot.md), [FVector2](FVector2.md)
