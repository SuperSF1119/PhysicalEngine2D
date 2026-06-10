# CellTrackerStore (per-Shape Cell 跟踪 SideStore)

> 所属: Infrastructure  
> 目标文件: `BroadPhase/CellTrackerStore.cs`  
> 关联: [PerCellBVH](../M02/PerCellBVH.md) (per-Cell BVH 架构), [ShapeStore](ShapeStore.md) (ShapeCold.CellTrackerId)  
> 类似参考: `ContactStore`, `JointStore` (SideStore 模式)

---

## 1. 职责

为每个 Shape 存储其在 per-Cell BVH 中的 proxy 信息。当 Shape 需要跨 Cell 迁移或从 BVH 中移除时, 通过 CellTrackerStore 查找对应 Cell 的 ProxyKey。

**设计原因**: ShapeCellInfo 仅在 BVH 更新 (Step #01 Phase A) 和 Shape 增删时访问。NarrowPhase、Solver、WorldQuery 均不需要此数据。将其放在独立 SideStore 而非 Companion Chunk ShapeCold 中, 避免了:
1. ShapeCold 从 64B 膨胀到 96-128B
2. Companion Chunk 容量下降
3. NarrowPhase/Solver 缓存中出现无关数据

---

## 2. 数据结构

> **架构变更**: 原手动 FreeStack + SoA 数组管理已替换为 ECS 扩展模块 `SideStoreBlock` (FreeList 模式)。  
> ProxyKeys, CellIndices, CellCounts, TreeTypes 作为 Block 的用户 SoA 字段, 分配/释放/扩容/Revision 由 Block 自动管理。  
> 注意: ProxyKeys 字段的元素大小为 `MaxCellSpan × 4B = 16B` (每 Shape 4 个 ProxyKey slot 打包为一个 SoA 元素)。  
> 注意: CellIndices 字段的元素大小同为 `MaxCellSpan × 4B = 16B`。它是 M02 broadphase 正确性的必需状态, 不能从 slot 或 FatAABB 反推。  
> 详见: [SideStoreBlock](../../../../.cursor/plans/custom-archetype-ecs-details/20-SideStoreBlock.md)

```csharp
/// <summary>
/// per-Shape Cell 跟踪存储。SoA 布局, 按 CellTrackerId 索引。
/// 全部 SoA 字段由 SideStoreBlock (FreeList 模式) 统一管理。
/// 支持 per-Cell 双树 (Static + Dynamic): TreeType 标记 Shape 所在的树类型。
/// </summary>
[BurstCompile]
public unsafe struct CellTrackerStore : IDisposable
{
    /// <summary>最大 Cell 跨度 (FatAABB 最多覆盖 4 个 Cell, 2D: 2×2)</summary>
    public const int MaxCellSpan = 4;
    
    // ---- SideStoreBlock (FreeList 模式) ----
    
    /// <summary>管理全部 SoA 字段 + FreeList + Revision</summary>
    public SideStoreBlock Block;

    // ---- 字段索引常量 ----
    // CellTrackerFields.ProxyKeys   = 0  (elemSize = MaxCellSpan × 4 = 16B)
    // CellTrackerFields.CellIndices = 1  (elemSize = MaxCellSpan × 4 = 16B)
    // CellTrackerFields.CellCounts  = 2  (elemSize = 1B)
    // CellTrackerFields.TreeTypes   = 3  (elemSize = 1B)
    
    // ---- API ----
    
    /// <summary>
    /// 创建 CellTrackerStore。通过 SideStoreBlock.Create 分配。
    /// </summary>
    public static CellTrackerStore Create(
        ChunkAllocator* allocator,
        SideStoreSchema* schema,
        int initialCapacity);
    
    /// <summary>
    /// 分配一个 CellTrackerId。返回值存入 ShapeCold.CellTrackerId。
    /// 初始 CellCount = 0, ProxyKeys 全 -1。
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public int Allocate() => Block.AllocateOrGrow();
    
    /// <summary>
    /// 释放一个 CellTrackerId (Shape 销毁时调用)。
    /// 调用前必须已 DestroyProxy 所有 Cell 的 proxy。
    /// Block.Free 自动归还 FreeList + Revision++。
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Free(int cellTrackerId) => Block.Free(cellTrackerId);
    
    /// <summary>
    /// 读取指定 Shape 的 ProxyKey 数组 (4 个 slot)。
    /// 通过 Block.GetArray 获取 ProxyKeys SoA 数组, 按 id 索引。
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public int* GetProxyKeys(int cellTrackerId)
        => (int*)Block.GetArrayRaw(CellTrackerFields.ProxyKeys) + cellTrackerId * MaxCellSpan;

    /// <summary>
    /// 读取指定 Shape 的 CellIndex 数组 (4 个 slot)。
    /// slot 是该 Shape 当前覆盖 Cell 列表中的紧凑下标, 不是全局 cellIdx。
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public int* GetCellIndices(int cellTrackerId)
        => (int*)Block.GetArrayRaw(CellTrackerFields.CellIndices) + cellTrackerId * MaxCellSpan;
    
    /// <summary>
    /// 读取指定 Shape 的 CellCount。
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public byte GetCellCount(int cellTrackerId)
        => Block.GetArray<byte>(CellTrackerFields.CellCounts)[cellTrackerId];
    
    /// <summary>
    /// 设置指定 Shape 的 ProxyKey (在 slot 位置)。
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void SetProxyKey(int cellTrackerId, int slot, int proxyKey)
    {
        ((int*)Block.GetArrayRaw(CellTrackerFields.ProxyKeys))
            [cellTrackerId * MaxCellSpan + slot] = proxyKey;
    }

    /// <summary>
    /// 设置指定 Shape 的 CellIndex (在 slot 位置)。
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void SetCellIndex(int cellTrackerId, int slot, int cellIndex)
    {
        ((int*)Block.GetArrayRaw(CellTrackerFields.CellIndices))
            [cellTrackerId * MaxCellSpan + slot] = cellIndex;
    }

    /// <summary>
    /// 清空指定 slot。ProxyKey 和 CellIndex 都置为 -1。
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void ClearSlot(int cellTrackerId, int slot)
    {
        SetProxyKey(cellTrackerId, slot, -1);
        SetCellIndex(cellTrackerId, slot, -1);
    }
    
    /// <summary>
    /// 设置指定 Shape 的 CellCount。
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void SetCellCount(int cellTrackerId, byte count)
    {
        Block.GetArray<byte>(CellTrackerFields.CellCounts)[cellTrackerId] = count;
    }
    
    /// <summary>Block.EnsureCapacity 自动管理扩容。</summary>
    public void EnsureCapacity(int requiredCapacity) => Block.EnsureCapacity(requiredCapacity);
    
    /// <summary>释放 Block 内存。</summary>
    public void Dispose() => Block.Dispose();
}
```

---

## 3. 内存布局

```
CellTrackerStore (SoA, 紧凑):

ProxyKeys: [MaxCellSpan × Capacity × 4B]
  ┌───────────────────────────────────────────────────────┐
  │ Shape 0: [pk0, pk1, pk2, pk3] │ Shape 1: [pk0, ...] │ ...
  └───────────────────────────────────────────────────────┘
  每 Shape: 4 × 4B = 16B

CellIndices: [MaxCellSpan × Capacity × 4B]
  ┌──────────────────────────────────────────────────────────┐
  │ Shape 0: [c0, c1, c2, c3] │ Shape 1: [c0, ...] │ ...
  └──────────────────────────────────────────────────────────┘
  每 Shape: 4 × 4B = 16B
  语义: slot → 全局 cellIdx 的显式映射。禁止从 slot 反推 cellIdx。

CellCounts: [Capacity × 1B]
  ┌──────────────────────────┐
  │ [3] [1] [2] [4] [1] ... │
  └──────────────────────────┘
  每 Shape: 1B

TreeTypes: [Capacity × 1B]
  ┌──────────────────────────────┐
  │ [1] [0] [1] [1] [0] ...     │  0=StaticTree, 1=DynamicTree
  └──────────────────────────────┘
  每 Shape: 1B

FreeStack: [Capacity × 4B]
  回收的 CellTrackerId, LIFO

每 Shape 总存储: 16B + 16B + 1B + 1B = 34B
100K shapes: 34B × 100K = 3.4 MB
```

---

## 4. 与 ShapeCold 的关系

```
ShapeCold (Companion Chunk, 64B):
  ...
  int CellTrackerId;  // 4B, 替换旧 ProxyKey
  ...                  // ShapeCold 大小不变 (64B)

访问路径:
  ShapeCold.CellTrackerId
    → CellTrackerStore.GetProxyKeys(id) → ProxyKeys[id*4 + 0..3]
    → CellTrackerStore.GetCellIndices(id) → CellIndices[id*4 + 0..3]
    → CellTrackerStore.GetCellCount(id) → CellCounts[id]
```

### 4.1 AddShape / RemoveShape 生命周期

```
AddShape:
  1. cellTrackerId = CellTrackerStore.Allocate()
  2. ShapeCold.CellTrackerId = cellTrackerId
  3. 计算 FatAABB → 确定 Cells → per-Cell CreateProxy
  4. 存 ProxyKeys + CellIndices + CellCount + TreeType 到 CellTrackerStore

RemoveShape:
  1. 读 CellTrackerStore.GetProxyKeys/GetCellIndices(ShapeCold.CellTrackerId)
  2. 对每个 slot: DestroyProxy(CellIndices[slot], ProxyKeys[slot])
  3. CellTrackerStore.Free(ShapeCold.CellTrackerId)
```

### 4.2 每帧 BroadPhase 更新生命周期 (Pre-A → Phase A → Post-A)

```
Pre-A (per-shape 并行, 读 CellTrackerStore):
  对每个 moved shape:
    1. 读 CellTrackerStore.GetProxyKeys(cellTrackerId) → 获取旧 ProxyKey
    2. 读 CellTrackerStore.GetCellIndices(cellTrackerId) → 获取旧 CellIndex
    3. 读 CellTrackerStore.GetCellCount/GetTreeType(cellTrackerId) → 获取旧覆盖与旧树类型
    4. diff oldCells vs newCells → 生成 per-Cell 请求 (destroyList 含旧 CellIndex + ProxyKey)
    5. 写 ChangedShapes staging, 记录 newCellIndices 和 retained slot remap
    注: Pre-A 只读 CellTrackerStore, 不写

Phase A (per-Cell 并行, 写 CellTrackerStore.ProxyKey):
  对每个 Cell:
    处理 createList:
      proxyKey = DynamicTree.CreateProxy(...)
      CellTrackerStore.SetProxyKey(cellTrackerId, newSlot, proxyKey)
    处理 destroyList:
      DynamicTree.DestroyProxy(oldProxyKey)
      (ProxyKey slot 清理推迟到 Post-A)
    处理 moveList:
      DynamicTree.MoveProxy(proxyKey, newFatAABB)
      (ProxyKey 不变, 无需写 CellTrackerStore)
  
  线程安全: 各 Cell job 写 CellTrackerStore 的不同 newSlot。同一 Shape 最多覆盖
  MaxCellSpan 个 Cell, Pre-A 为每个 new Cell 分配唯一紧凑 slot, 因此无竞争。

Post-A (per-shape, 写 CellTrackerStore):
  对每个有 Cell 变化的 Shape:
    1. 写入 newCellIndices[0..newCellCount)
    2. 将 retained oldSlot 的 ProxyKey remap 到对应 newSlot
    3. 保留 Phase A createList 已写入 newSlot 的新 ProxyKey
    4. 清理 newCellCount..MaxCellSpan 的 ProxyKey/CellIndex → -1
    5. CellTrackerStore.SetCellCount(cellTrackerId, newCellCount)
    6. CellTrackerStore.SetTreeType(cellTrackerId, newTreeType)
  
  线程安全: per-shape 独占更新, 每 Shape 仅修改自己的 entry。
```

### 4.3 Slot 不变量

CellTrackerStore 的 slot 必须满足以下不变量, 供 M02 审查和实现对齐:

1. `slot` 是 Shape 覆盖 Cell 列表中的紧凑下标, 范围为 `[0, MaxCellSpan)`。
2. `CellIndices[slot]` 才是全局 `cellIdx`。不得使用 `slot`、`ShapeCold.FatAABB` 或 grid range 反推出旧 cell。
3. `ProxyKeys[slot]` 与 `CellIndices[slot]` 一一对应, 表示该 Shape 在该 cell 的 BVH proxy。
4. Pre-A 只读旧 `ProxyKeys/CellIndices/CellCount/TreeType`, 并输出 ChangedShapes staging。
5. Phase A 只在 create 请求中写 `ProxyKeys[newSlot]`。destroy/move 不改变 tracker 布局。
6. Post-A 是唯一允许重排/清理 slot 的阶段, 必须在 Phase B 前完成。

当 newCells 与 oldCells 的覆盖范围变化时, `FindOldSlot` 必须通过 `oldCellIndices[i] == cellIdx` 查找旧 slot。`DeriveCellIndexFromSlot` 一类反推函数不属于本设计, 后续实现和审查均应视为错误方向。

---

## 5. 为什么不嵌入 ShapeCold

| 方面 | 嵌入 ShapeCold (方案 A) | SideStore (方案 B, 采用) |
|------|----------------------|------------------------|
| ShapeCold 大小 | 64B → 96-128B (+50-100%) | **64B (不变)** |
| Companion Chunk 影响 | 每 entity +32-64B, 容量下降 | **零影响** |
| NarrowPhase 缓存 | 无关数据占 cache line | **零影响** |
| BVH Update 访问 | 零间接读 (同 cache line) | +1 次 SideStore 查找 (~1 cache miss) |
| 总代价 | Companion 膨胀影响全管线 | SideStore 仅影响 BVH Update (+5-10μs) |

**结论**: NarrowPhase 和 Solver 每帧处理数万次 Companion 访问, 容量下降的影响远大于 BVH Update 每帧 +10μs 的 SideStore 查找开销。

---

## 6. 与其他 SideStore 的对比

| SideStore | 每记录大小 | 索引方式 | 访问频率 |
|-----------|----------|---------|---------|
| ContactStore | ~200B | ContactId | 高 (Solver 每帧) |
| JointStore | ~300B | JointId | 中 (Solver 每帧) |
| IslandStore | ~64B | IslandId | 低 (Sleep 系统) |
| **CellTrackerStore** | **34B** | **CellTrackerId** | **中 (BVH Update 每帧)** |

CellTrackerStore 仍是轻量 SideStore, 每记录 34B (ProxyKeys + CellIndices + CellCount + TreeType), 与 ECS Chunk 体系无关, 纯原生内存管理。额外 16B CellIndices 是跨 Cell 范围变化时恢复旧 Cell → 旧 ProxyKey 映射的正确性成本, 不能省略。
