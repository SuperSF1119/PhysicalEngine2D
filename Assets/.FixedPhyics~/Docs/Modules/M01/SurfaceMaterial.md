# SurfaceMaterial

> 所属模块: [M01 CollisionFilter](../Module_01_CollisionFilter.md)  
> 目标文件: `Geometry/ShapeGeometry.cs`  
> 对齐: Box2D `b2SurfaceMaterial`

## 职责

定义碰撞形状的物理表面属性。当两个 Shape 碰撞时，NarrowPhase 将两者的材质通过 `FrictionRestitutionMix` 混合为 ContactSim 的实际碰撞参数。

## 所属关系

- **逻辑所属**: Shape 的成员 — 每个 Shape 拥有一个 SurfaceMaterial
- **物理存储**: Companion Chunk 的 **ShapeMat** 组件 (32B), SoA 拆分为 4 个 FP 字段。`UserId` 存储在 **ShapeCold** 组件中 (低频访问)。运行时可直接写入修改, 无 Archetype 迁移
- **混合后写入**: ContactSim (M03) — Friction/Restitution/RollingRes/TangentSpeed 字段
- **使用者**: `FrictionRestitutionMix.MixXxx` 读取两个 SurfaceMaterial 的字段进行混合

> **命名约定**: `SurfaceMaterial` 是用户 API 值类型 (40B, 含 UserId, 用于 ShapeDef / SetMaterial)。
> `ShapeMat` 是 ECS Companion Chunk 组件 (32B, 仅 4 个 FP 字段, 不含 UserId)。
> 两者代表同一概念的不同层面: `SurfaceMaterial` → 拆分存储为 `ShapeMat` (Friction/Restitution/RollingRes/TangentSpeed) + `ShapeCold.UserId`。

## 结构体定义

```csharp
[StructLayout(LayoutKind.Sequential)]
public struct SurfaceMaterial  // 40 bytes (4×8B FP + 8B ulong)
```

## 字段

| 字段 | 类型 | 大小 | 默认值 | 说明 |
|------|------|------|--------|------|
| `Friction` | `FP` | 8B | `0.6` | 库仑摩擦系数 [0,1]。控制接触面的滑动阻力。越大越难滑动 |
| `Restitution` | `FP` | 8B | `0.0` | 恢复系数 (弹性) [0,1]。0=完全非弹性 (不反弹), 1=完全弹性 (完美反弹) |
| `RollingResistance` | `FP` | 8B | `0.0` | 滚动阻力 [0,1]。抵抗圆形物体滚动的力矩 |
| `TangentSpeed` | `FP` | 8B | `0.0` | 切向速度 (m/s)。非零时接触面表现为传送带，推动物体沿切线方向运动 |
| `UserMaterialId` | `ulong` | 8B | `0` | 用户自定义材质 ID。传递给自定义摩擦/恢复系数混合回调，用于区分材质类型 |

## 静态方法

### `Default()`

```csharp
/// <summary>
/// 默认材质: friction=0.6, 其余=0。
/// 模拟中等粗糙度的表面 (如木材、混凝土)。
/// </summary>
public static SurfaceMaterial Default()
```

## 在 Companion Chunk (ShapeMat 组件) 中的 SoA 存储

`SurfaceMaterial` 的 4 个 FP 字段存储在 Companion Chunk 的 **ShapeMat** 组件中 (32B/entity), `UserId` 存储在 **ShapeCold** 组件中。NarrowPhase 通过 TransientNarrowPhaseBuffer 的 per-Cell 缓冲区访问 (已 Gather), 仅读取 Friction + Restitution (16B/shape):

```csharp
// Companion Chunk 内部 — ShapeMat 组件 SoA (32B/entity, 详见 ShapeStore.md)
public long* Friction;         // [Capacity] FP.RawValue — 每帧 Phase B gather (候选对)
public long* Restitution;      // [Capacity] FP.RawValue — 每帧 Phase B gather (候选对)
public long* RollingResistance; // [Capacity] FP.RawValue — 仅 Solver ConstraintPrepare 读
public long* TangentSpeed;     // [Capacity] FP.RawValue — 仅传送带场景

// Companion Chunk 内部 — ShapeCold 组件 (64B/entity)
public ulong UserId;           // 仅自定义摩擦/恢复回调需要
```

运行时调用 `SetMaterial()` 时, 通过 `CompanionSlots[slotN]` 定位 ShapeMat + ShapeCold 直接写入, 下一帧立即生效, 无 Archetype 迁移。

## 物理作用

### 摩擦 (Friction)

约束求解器中的切向冲量计算。每个接触点产生一个切向约束，限制接触面的相对滑动速度。摩擦冲量被钳制为 `|tangentImpulse| <= friction * normalImpulse`。

### 恢复系数 (Restitution)

碰撞后的反弹程度。在 TGS 子步的 Restitution 阶段应用。只有当相对法向速度超过 `PhysicsSettings.RestitutionThreshold` 时才生效，避免低速微振荡。

### 滚动阻力 (RollingResistance)

对圆形和胶囊体施加的角冲量，抵抗纯滚动运动。在约束求解时作为额外的角约束施加。

### 切向速度 (TangentSpeed)

使接触面像传送带一样推动接触物体。在约束求解器中修改切向约束的目标速度为 TangentSpeed 而非 0。

## 使用场景

| 场景 | Friction | Restitution | RollingRes | TangentSpeed |
|------|----------|-------------|------------|--------------|
| 冰面 | 0.05 | 0.0 | 0.0 | 0.0 |
| 木箱 | 0.6 | 0.1 | 0.0 | 0.0 |
| 弹力球 | 0.3 | 0.9 | 0.0 | 0.0 |
| 传送带 | 0.8 | 0.0 | 0.0 | 2.0 |
| 保龄球道 | 0.1 | 0.0 | 0.5 | 0.0 |
