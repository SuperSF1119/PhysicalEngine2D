# FrictionRestitutionMix

> 所属模块: [M01 CollisionFilter](../Module_01_CollisionFilter.md)  
> 目标文件: `Collision/CollisionFilter.cs`  
> 特性: `[BurstCompile]` 静态类, 全方法 `[AggressiveInlining]`

## 职责

碰撞材质混合函数集合。当 NarrowPhase 创建或更新 Contact 时，将两个碰撞 Shape 的 `SurfaceMaterial` 混合为 ContactSim 的实际碰撞参数。

**设计原则**: 默认混合函数为纯数学运算，Burst 内联。自定义混合通过 `PhysicsWorld` 上注册的 `FunctionPointer` 回调替代。

## 方法一览

| 方法 | 默认算法 | 对齐 Box2D | 说明 |
|------|---------|-----------|------|
| `MixFriction` | `sqrt(a * b)` | 是 | 几何平均，物理上合理的摩擦混合 |
| `MixRestitution` | `max(a, b)` | 是 | 取较大者，确保弹性物体总是反弹 |
| `MixRollingResistance` | `sqrt(a * b)` | 是 | 几何平均，与摩擦一致 |
| `MixTangentSpeed` | `a + b` | 自定义 | 传送带速度叠加 |

---

## `MixFriction`

```csharp
/// <summary>
/// 默认摩擦混合: 几何平均 sqrt(frictionA * frictionB)。
/// 物理意义: 两个表面的摩擦力取决于双方材质的综合效果。
/// 几何平均使得一个光滑表面 (friction=0.1) 与任何表面碰撞都会产生较低摩擦。
/// </summary>
/// <param name="frictionA">Shape A 的摩擦系数</param>
/// <param name="frictionB">Shape B 的摩擦系数</param>
/// <returns>混合后的摩擦系数</returns>
[MethodImpl(MethodImplOptions.AggressiveInlining)]
public static FP MixFriction(FP frictionA, FP frictionB)
```

**可被替代**: 当 `PhysicsWorld.FrictionCallback.IsCreated` 时，NarrowPhase 调用回调而非此方法。

---

## `MixRestitution`

```csharp
/// <summary>
/// 默认恢复系数混合: max(restitutionA, restitutionB)。
/// 物理意义: 只要碰撞双方有一个是弹性材质，碰撞就会有弹性。
/// 例如: 弹力球 (restitution=0.9) 撞墙 (restitution=0.0) → 0.9 (弹力球主导)。
/// </summary>
/// <param name="restitutionA">Shape A 的恢复系数</param>
/// <param name="restitutionB">Shape B 的恢复系数</param>
/// <returns>混合后的恢复系数</returns>
[MethodImpl(MethodImplOptions.AggressiveInlining)]
public static FP MixRestitution(FP restitutionA, FP restitutionB)
```

**可被替代**: 当 `PhysicsWorld.RestitutionCallback.IsCreated` 时使用回调。

---

## `MixRollingResistance`

```csharp
/// <summary>
/// 默认滚动阻力混合: 几何平均 sqrt(rollingA * rollingB)。
/// 与摩擦混合保持一致的算法。
/// </summary>
[MethodImpl(MethodImplOptions.AggressiveInlining)]
public static FP MixRollingResistance(FP rollingA, FP rollingB)
```

---

## `MixTangentSpeed`

```csharp
/// <summary>
/// 默认切向速度混合: 求和 speedA + speedB。
/// 传送带效果: 两个传送带面碰撞时速度叠加。
/// 一个传送带面与普通面碰撞时，普通面 tangentSpeed=0，结果为传送带速度。
/// </summary>
[MethodImpl(MethodImplOptions.AggressiveInlining)]
public static FP MixTangentSpeed(FP speedA, FP speedB)
```

---

## 调用时机

在 NarrowPhase 中，当新 Contact 创建或已有 Contact 更新时调用混合：

```
NarrowPhaseJob:
    对每个候选对:
        1. ShouldCollideFull() → 过滤
        2. 碰撞检测 → ContactManifold
        3. 若有接触:
           创建/更新 ContactSim:
               contactSim.Friction = MixFriction(matA.Friction, matB.Friction)
               contactSim.Restitution = MixRestitution(matA.Restitution, matB.Restitution)
               contactSim.RollingResistance = MixRollingResistance(matA.RollingRes, matB.RollingRes)
               contactSim.TangentSpeed = MixTangentSpeed(matA.TangentSpeed, matB.TangentSpeed)
```

## 自定义混合回调

通过 `PhysicsWorld` 注册函数指针替代默认混合。签名使用 `long` (FP.RawValue) 以保持 Burst 兼容：

```csharp
// 注册
world.SetFrictionCallback(BurstCompiler.CompileFunctionPointer<FrictionMixDelegate>(MyMixFriction));

// 回调签名
[BurstCompile, AOT.MonoPInvokeCallback(typeof(FrictionMixDelegate))]
static long MyMixFriction(long frictionRawA, ulong materialIdA, long frictionRawB, ulong materialIdB)
{
    // 根据 materialId 自定义混合逻辑
    // 例如: 冰面+橡胶 = 特殊摩擦
    return FP.FromFloat(0.02f).RawValue;
}
```
