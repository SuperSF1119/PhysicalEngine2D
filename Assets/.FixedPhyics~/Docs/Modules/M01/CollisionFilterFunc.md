# CollisionFilterFunc

> 所属模块: [M01 CollisionFilter](../Module_01_CollisionFilter.md)  
> 目标文件: `Collision/CollisionFilter.cs`  
> 特性: `[BurstCompile]` 静态类, 全方法 `[AggressiveInlining]`

## 职责

碰撞过滤判定函数集合。提供 4 个无状态静态函数，覆盖物理管线中所有需要过滤判定的位置。

**设计原则**: 零分配、零虚调用、Burst 可编译。BroadPhase 热路径函数保持无分支以支持 SIMD 向量化。

## 方法一览

| 方法 | 调用位置 | 热度 | 分支 | 说明 |
|------|---------|------|------|------|
| `ShouldCollideFast` | BroadPhase OverlapTestJob | 极热 | 无分支 | 仅 category/mask |
| `ShouldCollideFull` | NarrowPhase 入口 | 温 | 1 branch | category/mask + GroupIndex |
| `ShouldQueryHit` | DynamicTree 遍历回调 | 温 | 无分支 | QueryFilter vs Shape |
| `ShouldCollideConnected` | NarrowPhase 入口 | 冷 | N branches | Joint 连接体检查 |

---

## `ShouldCollideFast`

```csharp
/// <summary>
/// BroadPhase 快速过滤。仅检查 category/mask 位掩码。
/// 在 OverlapTestJob 的 SIMD 内循环中内联调用。
/// 使用非短路 AND (&amp;) 而非短路 AND (&amp;&amp;) 以保持无分支。
/// </summary>
/// <param name="categoryA">Shape A 的碰撞类别位</param>
/// <param name="maskA">Shape A 的碰撞掩码位</param>
/// <param name="categoryB">Shape B 的碰撞类别位</param>
/// <param name="maskB">Shape B 的碰撞掩码位</param>
/// <returns>true = 可能碰撞 (需进一步窄相检查), false = 一定不碰撞</returns>
[MethodImpl(MethodImplOptions.AggressiveInlining)]
public static bool ShouldCollideFast(
    uint categoryA, uint maskA,
    uint categoryB, uint maskB)
```

**实现细节**:
```csharp
return (categoryA & maskB) != 0 & (categoryB & maskA) != 0;
//     ^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^
//     使用 & (bitwise AND) 而非 && (logical AND)
//     避免短路求值产生的分支指令
```

**性能**: ~5 cycles / pair。对于 100K 候选对: ~500K cycles = ~0.17ms @3GHz。

**调用链**: `OverlapTestJob` → SIMD 内循环 → `ShouldCollideFast` (内联)

---

## `ShouldCollideFull`

```csharp
/// <summary>
/// NarrowPhase 完整过滤。在 ShouldCollideFast 已通过的候选对上执行。
/// 增加 GroupIndex 三级优先级检查。
/// 候选对数量远小于 BroadPhase slot 总数，branch 成本可接受。
/// </summary>
/// <param name="categoryA">Shape A 碰撞类别位</param>
/// <param name="maskA">Shape A 碰撞掩码位</param>
/// <param name="groupA">Shape A 碰撞组索引</param>
/// <param name="categoryB">Shape B 碰撞类别位</param>
/// <param name="maskB">Shape B 碰撞掩码位</param>
/// <param name="groupB">Shape B 碰撞组索引</param>
/// <returns>true = 应该碰撞, false = 被过滤器拒绝</returns>
[MethodImpl(MethodImplOptions.AggressiveInlining)]
public static bool ShouldCollideFull(
    uint categoryA, uint maskA, short groupA,
    uint categoryB, uint maskB, short groupB)
```

**实现细节**:
```csharp
// GroupIndex 优先级最高
if (groupA == groupB && groupA != 0)
    return groupA > 0;  // 正组=强制碰撞, 负组=强制不碰撞

// 不同组或组为 0: 回退到 category/mask
return (categoryA & maskB) != 0 & (categoryB & maskA) != 0;
```

**为什么分两步 (Fast + Full)**:
- BroadPhase 处理所有 slot (万级)，必须无分支 SIMD
- NarrowPhase 仅处理候选对 (千级)，1 个 branch 成本可忽略
- GroupIndex 在 Shape Archetype ShapeFilter 组件中，不值得 gather 到 TransientAABBBuffer (但已 gather 到 CellNarrowBuffer)

**调用链**: `NarrowPhasePerCellJob` → 入口 → `ShouldCollideFull` (从 CellNarrowBuffer 读取 Filter 字段)

---

## `ShouldQueryHit`

```csharp
/// <summary>
/// 世界查询过滤。QueryFilter 与 Shape 的 category/mask 双向检查。
/// 用于 DynamicTree 遍历回调、OverlapAABB、RayCast 等。
/// </summary>
/// <param name="queryCat">查询者的碰撞类别位</param>
/// <param name="queryMask">查询者的碰撞掩码位</param>
/// <param name="shapeCat">目标 Shape 的碰撞类别位</param>
/// <param name="shapeMask">目标 Shape 的碰撞掩码位</param>
/// <returns>true = 查询命中, false = 被过滤</returns>
[MethodImpl(MethodImplOptions.AggressiveInlining)]
public static bool ShouldQueryHit(
    uint queryCat, uint queryMask,
    uint shapeCat, uint shapeMask)
```

**实现**: 与 `ShouldCollideFast` 完全相同的位运算逻辑。

**调用链**: `DynamicTree.Query/RayCast/ShapeCast` → 遍历回调 → `ShouldQueryHit`

---

## `ShouldCollideConnected`

```csharp
/// <summary>
/// 检查被 Joint 显式禁止碰撞的两个 Body 是否应跳过碰撞。
/// M05 在创建/销毁关节时维护 BodyCold.NoCollideBodyIds 的对称 int4 槽位。
/// M01/M02 只消费该 fast path, 不在 NarrowPhase 热路径遍历 Joint 链表。
/// </summary>
/// <param name="bodyIndexA">Body A 的实体索引</param>
/// <param name="bodyIndexB">Body B 的实体索引</param>
/// <param name="bodyCold">Body 冷数据 SideStoreBlock</param>
/// <returns>true = 允许碰撞, false = 被 Joint 禁止碰撞</returns>
[MethodImpl(MethodImplOptions.AggressiveInlining)]
public static bool ShouldCollideConnected(
    int bodyIndexA, int bodyIndexB,
    SideStoreBlock* bodyCold)
```

**实现**:
```csharp
int4* noCollideBodyIds = (int4*)bodyCold->GetArrayRaw(BodyColdFields.NoCollideBodyIds);
int4 noCollideA = noCollideBodyIds[bodyIndexA];
int4 noCollideB = noCollideBodyIds[bodyIndexB];
bool blocked =
    math.any(noCollideA == new int4(bodyIndexB)) ||
    math.any(noCollideB == new int4(bodyIndexA));
return !blocked;
```

**调用链**: `NarrowPhasePerCellJob` → `ShouldCollideFull` 通过后 → `NoCollideBodyIds` int4 检查。

**与 M05 的契约**:

- `CollideConnected=false` 的普通双 body joint 创建成功后, M05 必须保证双方 `NoCollideBodyIds` 对称包含对端。
- 若任一 body 的 4 个 no-collide 槽已满且 pair 尚不存在, M05 创建关节必须失败; M01 不做 pair-table fallback。
- Mouse Joint 是单 body 关节, 不写入 `NoCollideBodyIds`。
