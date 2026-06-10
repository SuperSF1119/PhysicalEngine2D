# IslandTypes (岛屿数据类型)

> 所属模块: [M06 SleepSystem](../Module_06_SleepSystem.md)  
> 目标文件: `Stores/IslandStore.cs`  
> 复用: `FixedBox2DV3/Dynamics/Island.cs`  
> 特性: `unsafe struct`, free list 管理

## 职责

定义 Island 元数据结构, IslandSim (逻辑引用), IslandStore 存储, DirtyIslandIds 列表。

---

## 1. Island (元数据)

```csharp
/// <summary>
/// 岛屿元数据。每个连通分量一个 Island。
/// 持有 body/contact/joint 的双向链表头尾 + union-find parent。
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public struct Island
{
    // --- 归属 ---
    public int SetIndex;           // 4B  逻辑标记: AwakeSet(2) 或 SleepingSet(3+)
    public int LocalIndex;         // 4B  在 awake island 列表中的索引 (用于 swap-remove)
    public int IslandId;           // 4B  IslandStore 中的稳定 ID

    // --- Body 链表 ---
    public int HeadBody;           // 4B  第一个 body 的 BodyColdData 索引
    public int TailBody;           // 4B
    public int BodyCount;          // 4B

    // --- Contact 链表 ---
    public int HeadContact;        // 4B
    public int TailContact;        // 4B
    public int ContactCount;       // 4B

    // --- Joint 链表 ---
    public int HeadJoint;          // 4B
    public int TailJoint;          // 4B
    public int JointCount;         // 4B

    // --- Union-Find ---
    public int ParentIsland;       // 4B  NullIndex = 自身为根 (非 self-pointing)
    
    // --- Split ---
    public int ConstraintRemoveCount; // 4B  已移除的约束计数 (>0 → dirty)
    
    // padding                     // 4B  (对齐到 64B)
    public int _pad0;
    
    // Total: 64B (1 cache line)
}
```

### 内存对齐

Island 恰好 **64B = 1 cache line**, 遍历时完美对齐。

### ParentIsland 语义

- `ParentIsland == NullIndex (-1)`: 自身为根 island
- `ParentIsland >= 0`: 指向父 island (union-find 树中的 parent)
- Phase A (LinkContact) 设置 parent, Phase B (MergeAwakeIslands) 实际合并后销毁 child

---

## 2. IslandSim (逻辑引用)

```csharp
/// <summary>
/// 岛屿在 awake island 列表中的引用。
/// 仅持有 IslandId, 通过 IslandStore 反查完整 Island。
/// 用于 MergeAwakeIslands 遍历。
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public struct IslandSim
{
    public int IslandId;    // 4B  → IslandStore[islandId]
}
```

---

## 3. IslandStore

```csharp
/// <summary>
/// 岛屿存储容器。管理所有 Island 的分配/释放/查找。
/// 使用 free list + revision 验证。
/// </summary>
public unsafe struct IslandStore : IDisposable
{
    public Island* Islands;          // 主数组
    public ushort* Revisions;        // 每 slot 的 revision (防止 dangling reference)
    public int* FreeList;            // free list 链表 (slot -> next free slot)
    
    public int Capacity;             // 当前容量
    public int Count;                // 活跃 island 数量
    public int FreeListHead;         // free list 头
    
    /// <summary>
    /// Awake island 引用列表。MergeAwakeIslands 和 SleepIslandSystem 遍历此列表。
    /// </summary>
    public NativeList<IslandSim> AwakeIslands;
    
    /// <summary>
    /// 待分裂 dirty island 列表。UnlinkContact/Joint 时添加, IslandSystem 消费。
    /// 替代 Box2D v3 的单个 SplitIslandId。
    /// </summary>
    public NativeList<int> DirtyIslandIds;
    
    /// <summary>分配一个 island slot, 返回 islandId</summary>
    public int Allocate();
    
    /// <summary>释放一个 island slot (revision++, 加入 free list)</summary>
    public void Free(int islandId);
    
    /// <summary>验证 islandId 是否有效 (revision 匹配)</summary>
    public bool IsValid(int islandId, ushort expectedRevision);
    
    /// <summary>获取 Island 引用</summary>
    public ref Island Get(int islandId);
    
    /// <summary>按需扩容</summary>
    public void EnsureCapacity(int required);
    
    /// <summary>释放所有内存</summary>
    public void Dispose();
}
```

### DirtyIslandIds 管理

```csharp
// UnlinkContact/UnlinkJoint 时:
island.ConstraintRemoveCount += 1;
if (island.ConstraintRemoveCount == 1)  // 第一次从 0 变为 1
{
    islandStore.DirtyIslandIds.Add(islandId);
}

// IslandSystem (#03) Phase 2:
// 按 BodyCount 降序排列, 取前 MaxSplitsPerStep 个处理
// 处理完毕后从列表移除
// 未处理的保留到下帧
```

### Free List + Union-Find 安全性

**关键规则**: `Free(islandId)` 只在以下时机调用:
1. `MergeAwakeIslands` Phase B 中, child island 链表已完全合并到 root 后
2. `SplitIsland` 中, 原 island 数据已完全收集到 bodyIds 数组后
3. 普通 island 销毁 (body 被删除导致 island 为空)

**绝不**在 Phase A (union-find 标记时) 调用 Free, 因为 child island 的 slot 可能被其他 island 的 ParentIsland 引用。

---

## 4. Island 链表操作

### Body 链入 island

```csharp
/// <summary>将 bodyIndex 链入 island 的 body 链表尾部</summary>
[BurstCompile]
[MethodImpl(MethodImplOptions.AggressiveInlining)]
public static void LinkBodyToIsland(ref Island island, int bodyIndex, BodyColdData* coldData)
{
    coldData[bodyIndex].IslandPrev = island.TailBody;
    coldData[bodyIndex].IslandNext = NullIndex;
    coldData[bodyIndex].IslandId = island.IslandId;
    
    if (island.TailBody != NullIndex)
        coldData[island.TailBody].IslandNext = bodyIndex;
    
    island.TailBody = bodyIndex;
    if (island.HeadBody == NullIndex)
        island.HeadBody = bodyIndex;
    
    island.BodyCount += 1;
}

/// <summary>将 bodyIndex 从 island 的 body 链表移除</summary>
[BurstCompile]
public static void UnlinkBodyFromIsland(ref Island island, int bodyIndex, BodyColdData* coldData)
{
    int prev = coldData[bodyIndex].IslandPrev;
    int next = coldData[bodyIndex].IslandNext;
    
    if (prev != NullIndex) coldData[prev].IslandNext = next;
    if (next != NullIndex) coldData[next].IslandPrev = prev;
    if (island.HeadBody == bodyIndex) island.HeadBody = next;
    if (island.TailBody == bodyIndex) island.TailBody = prev;
    
    island.BodyCount -= 1;
    coldData[bodyIndex].IslandId = NullIndex;
    coldData[bodyIndex].IslandPrev = NullIndex;
    coldData[bodyIndex].IslandNext = NullIndex;
}
```

Contact/Joint 链入逻辑类似, 使用 Contact/Joint 上的 IslandPrev/IslandNext 字段。

---

## 5. BodyFlags / BodyColdFlags 枚举 (职责分离)

IsSleeping 不再作为 per-body flag, 改为由 Payload 区 `SleepMask` (紧跟 AliveMask, word 索引) 单一来源管理。
查询: `bool isSleeping = (chunk.GetSleepMask(maskBytes)[row >> 6] & (1UL << (row & 63))) != 0`

```csharp
/// <summary>
/// Body 状态标志位, 存储在 PhysBodyState.Flags (byte, ECS Chunk InChunk)。
/// 仅包含 SIMD Chunk 迭代相关的标志。
/// </summary>
[Flags]
public enum BodyFlags : byte
{
    None            = 0,
    IsBullet        = 1 << 0,  // CCD bullet (M07)
    FixedRotation   = 1 << 1,  // 固定旋转
    // bit 2-7 reserved for future (M07, etc.)
}

/// <summary>
/// Body 冷数据标志位, 存储在 BodyColdData.Flags (byte, SideStore 随机访问)。
/// 仅包含 island/sleep 管理相关的标志 (非 SIMD 路径)。
/// </summary>
[Flags]
public enum BodyColdFlags : byte
{
    None            = 0,
    IsMarked        = 1 << 0,  // DFS split 临时标记 (M06, 每次 split 前清除)
    EnableSleep     = 1 << 1,  // per-body 允许休眠 (M06, 默认 true)
    // bit 2-7 reserved
}
```

### 设计理由

- **BodyFlags (ECS Chunk)**: IsBullet/FixedRotation 在 TGS Solver 等 Chunk 线性迭代中使用, 适合 SIMD 访问
- **BodyColdFlags (SideStore)**: IsMarked 仅在 DFS split (链表随机遍历) 中使用, EnableSleep 仅在 SleepIslandSystem (链表遍历) 中检查, 放 ColdData 缓存更友好
- **IsSleeping → SleepMask**: 消除冗余, Payload 区 SleepMask (紧跟 AliveMask) 是休眠状态的单一来源。PutIslandToSleep/WakeIsland 只操作 SleepMask, 不维护 per-body flag

---

## 6. SolverSetType 常量 (简化: 单一 SleepingSet)

Flag-based 设计中不存在 per-island 独立 SolverSet 数据数组,
因此不需要 per-island unique SetIndex。所有休眠 island 统一使用 `SleepingSet = 3`。
识别某个 contact 属于哪个 sleeping island, 通过 `contact.IslandId` 确定。

```csharp
/// <summary>
/// SolverSet 逻辑标记 (不对应实际数据数组, 仅用于标记 island/contact/joint 状态)。
/// Flag-based 设计: 不需要 per-island unique sleeping SetIndex,
/// 所有休眠 island/contact/joint 统一使用 SleepingSet(3)。
/// </summary>
public static class SolverSetType
{
    public const int StaticSet   = 0;  // static body (不参与 island)
    public const int DisabledSet = 1;  // 禁用 body
    public const int AwakeSet    = 2;  // 活跃状态
    public const int SleepingSet = 3;  // 所有休眠 (不区分 island)
}
```

### 与 Box2D v3 的区别

Box2D v3 使用 `FirstSleepingSet = 3` + 递增分配, 每个休眠 island 拥有独立 SolverSet (含 BodySim/ContactSim 数据)。
本框架 body 永远在 ECS Chunk, contact/joint 永远在 SideStore, 不存在需要按 SetIndex 索引的数据数组。
简化为单一 `SleepingSet = 3`, 消除 `AllocateSleepingSetIndex` / `FreeSleepingSetIndex` 及其池化结构。
