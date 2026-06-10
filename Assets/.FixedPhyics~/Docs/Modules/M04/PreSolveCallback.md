# PreSolveCallback (Pre-Solve 回调机制)

> 所属模块: [M04 EventSystem](../Module_04_EventSystem.md)  
> 目标文件: `Events/PreSolveCallback.cs`  
> 复用参考: `FixedBox2DV3/Common/QueryTypes.cs` PreSolveFcn, `Box2dSource/solver.c`  
> 特性: `FunctionPointer`, Burst 兼容

## 职责

提供 Pre-Solve 和 Custom Filter 两种回调机制:
1. **Pre-Solve**: 在约束求解前, 允许用户检查/修改/取消即将求解的接触
2. **Custom Filter**: 在 NarrowPhase 后, 额外的自定义碰撞过滤

两者都不是"事件" (不缓冲), 而是同步回调 (每调用立即返回结果)。

## 所属关系

- **存储**: PhysicsWorld 的字段 (FunctionPointer, 可为 default/null)
- **调用者**: M03 SolverSystem (Pre-Solve), M02 NarrowPhaseJob (Custom Filter)
- **注册者**: 用户在 Step 前通过 PhysicsWorld API 设置

---

## 委托签名

```csharp
/// <summary>
/// Pre-Solve 回调委托。在每子步每接触求解前调用。
/// 返回 false 可跳过本步该接触的求解 (不影响下步)。
/// manifold 为 ref, 用户可修改法线/接触点 (高级用法)。
/// </summary>
[UnmanagedFunctionPointer(CallingConvention.Cdecl)]
public delegate bool PreSolveFcn(
    ShapeHandle shapeIdA,
    ShapeHandle shapeIdB,
    ref Manifold manifold);

/// <summary>
/// 自定义碰撞过滤回调委托。在 NarrowPhase 后, 标准 Filter 通过后额外调用。
/// 返回 false 阻止该碰撞对的接触创建。
/// </summary>
[UnmanagedFunctionPointer(CallingConvention.Cdecl)]
public delegate bool CustomFilterFcn(
    ShapeHandle shapeIdA,
    ShapeHandle shapeIdB);
```

---

## PhysicsWorld 中的存储

```csharp
// PhysicsWorld 字段:
public FunctionPointer<PreSolveFcn> PreSolveFcn;       // default = 不调用
public FunctionPointer<CustomFilterFcn> CustomFilterFcn; // default = 不调用
```

## 注册 API

```csharp
/// <summary>
/// 设置 Pre-Solve 回调。传 default 清除回调。
/// 仅在 Step 外调用。Burst 编译的静态方法可用 BurstCompiler.CompileFunctionPointer。
/// </summary>
public static void SetPreSolveCallback(
    ref PhysicsWorld world,
    FunctionPointer<PreSolveFcn> callback);

/// <summary>
/// 设置自定义碰撞过滤回调。
/// </summary>
public static void SetCustomFilterCallback(
    ref PhysicsWorld world,
    FunctionPointer<CustomFilterFcn> callback);
```

---

## 调用时机

### Pre-Solve 调用点

在 M03 TGSStepLoop 的 **Prepare 阶段** (构建 ContactConstraintFPW4 前):

```
for each contact in awake contacts:
    if contact.EnablePreSolveEvents:
        bool proceed = world.PreSolveFcn.Invoke(shapeA, shapeB, ref manifold);
        if (!proceed):
            skip this contact (不构建约束, 不求解)
```

**注意**: Pre-Solve 在每帧 Prepare 阶段调用一次 (非每子步), 因为约束构建只做一次。

### Custom Filter 调用点

在 M02 NarrowPhaseJob 中, 标准 Filter 通过后:

```
if (ShouldCollideFull(filterA, filterB)):
    if world.CustomFilterFcn.IsCreated:
        if (!world.CustomFilterFcn.Invoke(shapeA, shapeB)):
            skip contact creation
```

---

## 性能注意事项

| 方面 | 说明 |
|------|------|
| 开销 | 每次调用 ~50 cycles (FunctionPointer 间接调用 + 用户逻辑) |
| 频率 | Pre-Solve: O(contacts with EnablePreSolveEvents); Custom Filter: O(narrowphase pairs) |
| 建议 | 仅对少数特殊 shape 启用 EnablePreSolveEvents |
| Burst 兼容 | 用户回调函数必须标记 `[BurstCompile]` + `[AOT.MonoPInvokeCallback]` |
| 无 GC | FunctionPointer 非托管, 不产生 GC |

---

## 使用示例

```csharp
[BurstCompile]
[AOT.MonoPInvokeCallback(typeof(PreSolveFcn))]
private static bool MyPreSolve(ShapeHandle a, ShapeHandle b, ref Manifold manifold)
{
    // 单向平台: 法线向下时取消碰撞
    if (manifold.Normal.Y < FP.Zero)
        return false;
    return true;
}

// 注册
var ptr = BurstCompiler.CompileFunctionPointer<PreSolveFcn>(MyPreSolve);
PhysicsWorld.SetPreSolveCallback(ref world, ptr);
```
