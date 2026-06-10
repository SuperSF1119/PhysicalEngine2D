# JointSolveSIMD Stage B (Deferred)

> 所属模块: [M05 JointConstraints](../Module_05_JointConstraints.md)  
> 状态: Deferred / 后续优化  
> 前置口径: M05 Stage A 正式定义为 `JointConstraintFPW4` 只服务 WarmStart, Solve 保持 per-color scalar。

## 1. 目标

Stage B 的目标是在不改变 M05 Stage A 行为语义的前提下, 将关节 Solve 从 `JointWorkItem` 标量遍历升级为 **per-type FPW4 4-wide batch**:

- 每个 island color 内仍沿用 M03/M05 图着色结果, 保证同色动态 body 不冲突。
- 每个 color 内按 `JointType` 分组, 同类型关节使用对应 `SolveXxxJoints4Wide()`。
- 不再尝试把 7 种关节 Solve 统一为单个内核; `JointConstraintFPW4` 继续只用于 WarmStart。
- 标量路径必须保留, 用于同类型余尾、不满 4 个 lane、调试对照和确定性验证。

## 2. 非目标

- 不改变 `JointStore` 的 per-type SoA 总体架构。
- 不改变 `JointHandle` / `PackedJointRef` / `GlobalJointBlock` 的路由语义。
- 不改变 Box2D v3 行为目标, 不引入近似替代方程。
- 不把 optional limit/motor/spring 分支合并进统一 mixed-type solve kernel。

## 3. 数据结构

Stage A 的权威执行结构保持:

```csharp
public NativeList<JointWorkItem> JointWorkItems;
```

Stage B 新增或启用 per-color 分组结构:

```csharp
public unsafe struct GraphColorJoints
{
    // 7 types + 1 sentinel. TypeStartOffsets[t]..TypeStartOffsets[t+1]
    // 是该类型在 PoolIndices 中的连续范围。
    public fixed int TypeStartOffsets[8];
    public NativeList<int> PoolIndices;
}
```

`GraphColorJoints` 不应通过单次 `InsertByType()` 做 O(n) 搬移维护。正式构建采用两遍流程:

1. Count: 遍历 `JointWorkItems`, 统计每个 `JointType` 的数量。
2. Prefix: 根据计数写入 `TypeStartOffsets[0..7]`, 并 resize `PoolIndices`。
3. Fill: 再次遍历 `JointWorkItems`, 使用每类型写指针将 `PoolLocalIndex` 写入对应分段。

该流程可以在 `graph.CompactAllJoints()` 或 `BuildJointTypeGroupsForColor()` 中完成。Stage A 可完全不调用它。

## 4. 调度设计

Stage B 的 TGS 每色执行顺序:

```csharp
for (int color = 0; color < graph.ActiveColorCount; color++)
{
    SolveContactsForColor(color, useBias);

    ref GraphColorJoints joints = ref graph.Colors[color].Joints;
    SolveDistanceJoints4Wide(ref store.DistancePool, joints, ctx, useBias);
    SolveRevoluteJoints4Wide(ref store.RevolutePool, joints, ctx, useBias);
    SolvePrismaticJoints4Wide(ref store.PrismaticPool, joints, ctx, useBias);
    SolveWeldJoints4Wide(ref store.WeldPool, joints, ctx, useBias);
    SolveWheelJoints4Wide(ref store.WheelPool, joints, ctx, useBias);
    SolveMotorJoints4Wide(ref store.MotorPool, joints, ctx, useBias);
    SolveMouseJoints4Wide(ref store.MousePool, joints, ctx);
}

SolveOverflowContacts(useBias);
SolveOverflowJointsPerType(useBias);
```

依赖规则:

- 不同 color 之间保持 Gauss-Seidel 依赖链。
- 同一 color 内 contact solve 先于 joint solve, 与 Stage A 保持一致。
- 同一 color 内 7 个 joint type 默认顺序执行; 只有在证明 body scatter 不冲突且收益足够后才允许拆成并行 job。
- Large island 可在 color 级别使用 `IJobParallelFor`, 但每个 job 必须只处理单个 color/type 分段。

## 5. Kernel 契约

每个 per-type SIMD kernel 采用同一外形:

```csharp
static void SolveXxxJoints4Wide(
    ref SideStoreBlock pool,
    in GraphColorJoints joints,
    in JointSolveContext ctx,
    bool useBias);
```

Mouse 例外:

```csharp
static void SolveMouseJoints4Wide(
    ref SideStoreBlock pool,
    in GraphColorJoints joints,
    in JointSolveContext ctx);
```

每个 kernel 内部:

1. `GetTypeRange(type, out start, out count)`。
2. `[0, count - count % 4)` 使用 FPW4 full lanes。
3. 余尾 `[count - count % 4, count)` 调用 Stage A 标量 solve。
4. 从 per-type SoA gather joint 配置、prepare 缓存、冲量列。
5. 从 `BodySoAIdxA/B` gather `BodyStateSoA` 速度/角速度。
6. 计算增量冲量并写回 per-type SoA impulse columns。
7. scatter body velocity/angular velocity。

Sentinel 规则:

- `BodyStateSoA.NullSimIndex` / static body lane 读零速度。
- 写回 sentinel lane 必须 no-op, 或通过 lane mask 保证不写 index 0。
- Mouse 只占用 body B; A 端不得参与 BodySet, 不得写 NoCollide, 不得 scatter A。

## 6. 分支与 Mask

Optional branch 必须以 FPW4 mask 表达, 标量逻辑作为行为基准。

| 类型 | SIMD 处理策略 |
|------|---------------|
| Distance | spring / min / max 使用 config mask, 每个分支的 impulse clamp 与标量一致 |
| Revolute | linear 2D 约束固定执行; spring / motor / lower / upper 分别使用 mask |
| Prismatic | perp + angular 固定执行; motor / lower / upper / spring 使用 mask |
| Weld | linear 2D + angular 固定执行; softness 由 hertz 是否为 0 决定 |
| Wheel | perp 固定执行; suspension spring / limit / motor 使用 mask |
| Motor | linear 2D + angular 固定执行; force/torque clamp 与标量一致 |
| Mouse | linear 2D 固定执行; maxForce clamp 与标量一致 |

所有 mask 分支必须显式初始化默认值:

```csharp
bias = 0;
massScale = 1;
impulseScale = 0;
```

仅在 `useBias` 或启用柔性时覆盖为对应 Softness 参数。

## 7. WarmStart 边界

Stage B 不改变 WarmStart:

- Prepare 仍生成统一 WarmStart 输入。
- WarmStart 仍使用 `JointConstraintFPW4` mixed-type packing。
- Solve 不读取 `JointConstraintFPW4`; Solve 直接读取 per-type SoA。

这条边界用于避免把差异很大的 Solve 方程强行塞进统一 mixed-type 内核。

## 8. 验收

Stage B 完成前, M05 验收不得依赖 per-type FPW4 Solve。

Stage B 自身验收:

- 每种 joint 都有标量与 FPW4 对照测试, 同一输入下输出 impulse 和 body velocity bit-exact 或在定点允许范围内完全一致。
- 每个 optional flag 组合都有覆盖: disabled、enabled、limit inactive、limit active、motor clamp、softness hertz=0/non-zero。
- Tail path 覆盖 count = 0, 1, 2, 3, 4, 5, 7, 8。
- Mouse 单 body、static body、mixed static/dynamic lane 不写 sentinel。
- Large island job 与主线程路径结果一致。

## 9. 实施顺序

1. 保持 Stage A `JointWorkItems` 路径为权威行为基准。
2. 增加 `GraphColorJoints` 两遍构建, 只做 debug dump, 不接入 solve。
3. 先实现 Distance/Weld/Motor/Mouse 的 FPW4 kernel。
4. 再实现 Revolute/Prismatic/Wheel 的 mask 分支 kernel。
5. 用 feature flag 切换 Stage A scalar / Stage B SIMD。
6. 通过对照测试后再将 Stage B 设为默认路径。
