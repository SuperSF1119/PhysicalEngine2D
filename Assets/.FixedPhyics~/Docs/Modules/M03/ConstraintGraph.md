# IslandConstraintGraph (Per-Island 约束图着色)

> 所属模块: [M03 TGS GraphColoring](../Module_03_TGS_GraphColoring.md)  
> 目标文件: `Solver/IslandConstraintGraph.cs`  
> 复用: `FixedBox2DV3/Dynamics/ConstraintGraph.cs` (~74行), 适配为 per-island
> 架构: **Per-Island 着色** (取代全局 ConstraintGraph)

## 职责

为**单个 island** 内的 Contact/Joint 约束着色, 使同色约束互不共享 body, 可安全并行求解。每个 awake island 拥有独立的 `IslandConstraintGraph`, island 间无交叉依赖。

## 所属关系

- **逻辑所属**: IslandSolveData 的成员 (per-island, IslandStore 管理)
- **构建时机**: #05 ConstraintPrepareSystem (每帧, per-island 并行或顺序)
  - Phase 1: `PrepareColoring` 重置该 island 的颜色
  - Phase 2: `AssignContactColor` 为 island 内 awake contact 着色
  - Phase 4: `AssignJointColor` 为 island 内 awake joint 着色 (M05, Contact 之后)
- **使用者**: Per-Island TGS 子步循环 — 按 island-local 颜色遍历
- **Body 索引约定**: 使用 **island-local SimIndex** (该 island 在全局 SoA 中的偏移范围)。Index 0 = sentinel (全局), BitSet 使用 island-local 相对索引
- **颜色数**: 典型 2-5 (island 内连通度低), 远少于全局着色的 8+

---

## Per-Island 图着色算法 (First-Fit)

```csharp
/// <summary>
/// Per-Island 约束图着色。每个 awake island 持有一个实例。
/// 11 个正式颜色 + 1 个溢出桶。
/// BitSet 使用 island-local body 索引 (相对于 island.SimStartIndex)。
/// 
/// 设计要点:
///   - 颜色数由 island 内最大 body 度数决定, 典型 2-5 (vs 全局 8+)
///   - Island 间无共享 body, 着色完全独立, 可并行构建
///   - 小 island (≤8 bodies) 可能只需 1-2 色, 几乎无 overflow
/// </summary>
public unsafe struct IslandConstraintGraph : IDisposable
{
    public const int MaxColorCount = 12;
    public const int OverflowIndex = 11;

    /// <summary>每色的数据 (约束列表 + body 占用位集)</summary>
    public GraphColor* Colors;  // [MaxColorCount]

    /// <summary>该 island 实际使用的颜色数 (≤11, 由着色过程确定)</summary>
    public int ActiveColorCount;

    /// <summary>
    /// 重置所有颜色的 body 占用位集和约束计数。
    /// bodyCapacity = island.SimBodyCount (不是全局 body 数)。
    /// </summary>
    public void PrepareColoring(int islandBodyCapacity);

    /// <summary>
    /// 为一个 Contact 约束分配颜色 (island 内 Phase 2 调用)。
    /// bodyIndexA/B 为 island-local 索引 (全局 SimIndex - island.SimStartIndex)。
    /// Static body 的 island-local 索引映射到 0 (sentinel)。
    /// </summary>
    public int AssignContactColor(int localBodyIndexA, int localBodyIndexB);

    /// <summary>
    /// 为一个 Joint 约束分配颜色 (island 内 Phase 4 调用)。
    /// </summary>
    public int AssignJointColor(int localBodyIndexA, int localBodyIndexB);

    public void Dispose();
}
```

---

## GraphColor (每色数据)

```csharp
public struct GraphColor
{
    /// <summary>该色中已占用 body 的位集 (non-overflow 颜色)</summary>
    public BitSet BodySet;

    /// <summary>该色的 ContactSim 列表 (指向 ContactStore 中的索引)</summary>
    public NativeList<int> ContactIndices;

    /// <summary>
    /// 该色的 Joint scalar work items (M05 Stage A)。
    /// 图着色保证同色内动态 body 不冲突, Solve 仍通过 type switch 分发。
    /// </summary>
    public NativeList<JointWorkItem> JointWorkItems;

    /// <summary>
    /// Stage B deferred: per-type SIMD Solve 的分组索引。
    /// 详见 M05/JointSolveSIMD_StageB.md。
    /// </summary>
    public GraphColorJoints Joints;

    /// <summary>SIMD 打包后的接触约束数组</summary>
    public NativeList<ContactConstraintFPW4> ContactConstraints;

    /// <summary>溢出约束 (仅 OverflowIndex 使用)</summary>
    public NativeList<ContactConstraint> OverflowConstraints;
}

/// <summary>
/// Stage B: 单个颜色中的关节 Per-Type 分组。
/// PoolIndices 按类型连续分段: [Distance...][Revolute...][Prismatic...]...
/// TypeStartOffsets[type] ~ TypeStartOffsets[type+1] 为该类型的索引范围。
/// Stage A 不依赖该结构; Solve 使用 JointWorkItems 标量遍历。
/// Stage B Solve 时按类型依次 FPW4 4-wide 批处理, 无 type switch。
/// </summary>
public struct GraphColorJoints
{
    /// <summary>每种类型在 PoolIndices 中的起始偏移 [JointType.Count + 1]</summary>
    public fixed int TypeStartOffsets[8];  // 7 types + 1 sentinel

    /// <summary>紧凑池内索引数组 (按类型分段)</summary>
    public NativeList<int> PoolIndices;

    /// <summary>获取某类型在此颜色中的索引范围</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void GetTypeRange(JointType type, out int start, out int count)
    {
        start = TypeStartOffsets[(int)type];
        count = TypeStartOffsets[(int)type + 1] - start;
    }

    /// <summary>
    /// 插入关节索引到对应类型段的末尾。
    /// 着色阶段 (Phase 4) 调用, 主线程顺序。
    /// </summary>
    public void InsertByType(JointType type, int poolLocalIndex);

    /// <summary>清空所有类型段 (PrepareColoring 调用)</summary>
    public void Clear();
}
```

---

## BitSet (body 占用位集)

```csharp
/// <summary>
/// 位图集合。每个 bit 对应一个 body index。
/// 用于 O(1) 检查 body 是否已被当前颜色占用。
/// </summary>
public unsafe struct BitSet : IDisposable
{
    public ulong* Bits;   // ceil(bodyCapacity / 64) 个 ulong
    public int WordCount;

    /// <summary>检查 bit 是否已设置</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool IsSet(int index);

    /// <summary>设置 bit</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Set(int index);

    /// <summary>清除所有 bit</summary>
    public void Clear();
}
```

**Per-Island BitSet 大小**: island 50 bodies → 50/64 * 8B = ~8B/色 * 11 色 = ~88B (远小于全局 ~14KB)

---

## 性能分析 (Per-Island)

| 指标 | 值 |
|------|-----|
| AssignContactColor (per contact) | ~5 BitSet 查询 (典型, island 颜色数少) = ~10 cycles |
| AssignJointColor (per joint) | 同上 |
| PrepareColoring (per island) | memset island-local BitSets = ~几十 B (vs 全局 ~15KB) |
| 典型颜色分布 (50 body island, 100 contacts) | 颜色 0-2: 各 ~30 contacts, overflow: 0 |
| 并行度 | **island 间完全并行**; 大 island 内 per-color 并行 |
| 全局 barrier | **0** (island 间无同步) |
| 总着色成本 (100 islands) | ~0.01ms (并行处理, 每 island 极低开销) |
