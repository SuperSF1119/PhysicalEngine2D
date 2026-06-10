# IslandGraph (岛屿连通图)

> 所属模块: [M06 SleepSystem](../Module_06_SleepSystem.md)  
> 目标文件: `Island/IslandGraph.cs`  
> 参考: `Box2DSharp/src~/Solver/Island.cs` LinkContact/LinkJoint/MergeAwakeIslands/SplitIsland  
> 特性: `[BurstCompile]`, 两阶段 Union-Find + DFS

## 职责

通过两阶段 Union-Find 管理 island 合并, 通过 DFS 处理 island 分裂。保证每个 island 恰好是一个连通分量。

---

## 1. 两阶段 Merge

### Phase A: 懒惰 Union-Find (Contact/Joint 创建时)

在 Contact/Joint 创建时调用。只设 `ParentIsland` 指针, 不合并链表。

**线程安全**: Phase A 天然单线程安全:
- **Contact**: 在 `MergeContactsJob.Execute()` (单线程) 中, 新 Contact 创建后立即调用。
  NarrowPhasePerCellJob (多线程) 只产出 ContactCandidate 到 per-cell 缓冲区, 不创建 Contact。
- **Joint**: 在 `EcsCommandBuffer.Playback()` (单线程 SyncPoint) 中, 新 Joint 创建后立即调用。
- 不需要原子操作或锁。

```csharp
/// <summary>
/// Phase A: 将 contact 链入 island, 懒惰 union-find。
/// 调用时机: MergeContactsJob.Execute() 中新 Contact 创建后 (单线程)。
/// 若两个 body 属于不同 island, 只设 ParentIsland 指针。
/// 新 contact 加入 root island 的 contact 链表。
/// O(α(n)) amortized。
/// </summary>
[BurstCompile]
public static void LinkContactToIsland(
    ref IslandStore islands,
    ref Contact contact,
    int bodyIdA, int bodyIdB,
    BodyColdData* coldData)
{
    int islandIdA = coldData[bodyIdA].IslandId;
    int islandIdB = coldData[bodyIdB].IslandId;
    
    // Static body → islandId = NullIndex
    // 至少一方必须有 island (不可能两个都是 static)
    
    if (islandIdA == islandIdB)
    {
        // 已在同一 island, 直接链入 contact
        AddContactToIsland(ref islands, islandIdA, ref contact);
        return;
    }
    
    // --- 若一方 sleeping, 先唤醒 (见 SleepWakeLogic.md) ---
    // WakeIfSleeping(bodyIdA, bodyIdB);
    
    // --- Find roots (with path compression) ---
    int rootA = (islandIdA != NullIndex) ? FindRoot(ref islands, islandIdA) : NullIndex;
    int rootB = (islandIdB != NullIndex) ? FindRoot(ref islands, islandIdB) : NullIndex;
    
    // --- Lazy union: 只设 ParentIsland, 不合并链表 ---
    if (rootA != rootB && rootA != NullIndex && rootB != NullIndex)
    {
        // rootB 成为 rootA 的子节点 (不做 union by size, Phase B 处理)
        islands.Get(rootB).ParentIsland = rootA;
    }
    
    // --- 将 contact 加入 root island 的链表 ---
    int targetIsland = (rootA != NullIndex) ? rootA : rootB;
    AddContactToIsland(ref islands, targetIsland, ref contact);
}

/// <summary>
/// Phase A: 将 joint 链入 island, 懒惰 union-find。
/// 调用时机: EcsCommandBuffer.Playback() 中新 Joint 创建后 (单线程 SyncPoint)。
/// 逻辑与 LinkContactToIsland 对称。
/// Joint 创建可能连接两个不同 island, 只设 ParentIsland 指针,
/// 实际合并延迟到 IslandSystem (#03) Phase B MergeAwakeIslands。
/// </summary>
[BurstCompile]
public static void LinkJointToIsland(
    ref IslandStore islands,
    ref JointStore jointStore,
    JointType type, int poolLocalIndex,
    int bodyIdA, int bodyIdB,
    SideStoreBlock* bodyCold)
{
    // 逻辑同 LinkContactToIsland:
    // 1. FindRoot(islandIdA), FindRoot(islandIdB)
    // 2. 若 root 不同: rootB.ParentIsland = rootA (懒惰 union)
    // 3. 构造 ref = PackedJointRef(type, poolLocalIndex, edgeSide=0)
    // 4. 将 ref 链入 root island 的 joint 链表 (island.HeadJoint/TailJoint)
    //    同时设置 jointPool.IslandId/IslandPrev/IslandNext
}
```

### Phase B: 实际合并 (IslandSystem #03)

```csharp
/// <summary>
/// Phase B: 实际合并 awake islands 的链表。
/// 在 IslandSystem (#03) 的第一步执行。主线程, 不可并行。
/// 
/// Step 1: 全量路径压缩 — 确保每个 child island 直接指向 root。
/// Step 2: 逆序合并 — 合并 body/contact/joint 链表到 root, 销毁 child。
///   逆序遍历保证 swap-remove (DestroyIsland) 不影响未处理元素。
/// </summary>
[BurstCompile]
public static void MergeAwakeIslands(ref PhysicsWorld world)
{
    var awakeIslands = world.GetAwakeIslandSims();
    int awakeCount = awakeIslands.Length;
    
    // --- Step 1: 路径压缩 ---
    for (int i = 0; i < awakeCount; i++)
    {
        int islandId = awakeIslands[i].IslandId;
        ref var island = ref world.IslandStore.Get(islandId);
        
        // 找 root
        int rootId = islandId;
        ref var rootIsland = ref island;
        while (rootIsland.ParentIsland != NullIndex)
        {
            ref var parent = ref world.IslandStore.Get(rootIsland.ParentIsland);
            if (parent.ParentIsland != NullIndex)
            {
                rootIsland.ParentIsland = parent.ParentIsland; // 路径压缩
            }
            rootId = rootIsland.ParentIsland;
            rootIsland = ref parent;
        }
        
        // 确保 child 直接指向 root
        if (rootId != islandId)
        {
            island.ParentIsland = rootId;
        }
    }
    
    // --- Step 2: 逆序合并 + 销毁 child ---
    for (int i = awakeCount - 1; i >= 0; i--)
    {
        int islandId = awakeIslands[i].IslandId;
        ref var island = ref world.IslandStore.Get(islandId);
        
        if (island.ParentIsland == NullIndex)
            continue; // root island, 不合并
        
        MergeIslandIntoRoot(ref world, ref island);
        DestroyIsland(ref world, islandId);
    }
}

/// <summary>
/// 将 child island 的 body/contact/joint 链表合并到 root island。
/// 遍历 child 的每个链表, 重设 IslandId, 然后尾部拼接。
/// </summary>
[BurstCompile]
private static void MergeIslandIntoRoot(ref PhysicsWorld world, ref Island childIsland)
{
    int rootId = childIsland.ParentIsland;
    ref var rootIsland = ref world.IslandStore.Get(rootId);
    
    // 1. 遍历 child body 链表, 将每个 body.IslandId 改为 rootId
    int bodyIdx = childIsland.HeadBody;
    while (bodyIdx != NullIndex)
    {
        world.BodyColdData[bodyIdx].IslandId = rootId;
        bodyIdx = world.BodyColdData[bodyIdx].IslandNext;
    }
    
    // 2. 拼接 body 链表: root.Tail → child.Head
    if (rootIsland.TailBody != NullIndex && childIsland.HeadBody != NullIndex)
    {
        world.BodyColdData[rootIsland.TailBody].IslandNext = childIsland.HeadBody;
        world.BodyColdData[childIsland.HeadBody].IslandPrev = rootIsland.TailBody;
        rootIsland.TailBody = childIsland.TailBody;
        rootIsland.BodyCount += childIsland.BodyCount;
    }
    else if (childIsland.HeadBody != NullIndex)
    {
        rootIsland.HeadBody = childIsland.HeadBody;
        rootIsland.TailBody = childIsland.TailBody;
        rootIsland.BodyCount = childIsland.BodyCount;
    }
    
    // 3. 类似地拼接 contact 链表 (遍历 + 改 IslandId + 尾部拼接)
    // 4. 类似地拼接 joint 链表
    
    // 5. 累加 ConstraintRemoveCount
    rootIsland.ConstraintRemoveCount += childIsland.ConstraintRemoveCount;
}
```

---

## 2. 路径压缩 FindRoot

```csharp
/// <summary>
/// 路径压缩查找根。O(α(n)) amortized。
/// 使用祖父压缩 (每步跳两级), 减少树高。
/// </summary>
[BurstCompile]
[MethodImpl(MethodImplOptions.AggressiveInlining)]
public static int FindRoot(ref IslandStore islands, int islandId)
{
    while (islands.Get(islandId).ParentIsland != NullIndex)
    {
        int parent = islands.Get(islandId).ParentIsland;
        int grandparent = islands.Get(parent).ParentIsland;
        if (grandparent != NullIndex)
        {
            islands.Get(islandId).ParentIsland = grandparent; // 祖父压缩
        }
        islandId = parent;
    }
    return islandId;
}
```

**注意**: `ParentIsland == NullIndex` 表示自身为根 (不同于 Box2D v3 原版中 `ParentIsland == self`)。采用 NullIndex 作为根标记, 与 IslandStore free list 语义一致。

---

## 3. Unlink (Contact/Joint 移除)

### UnlinkContact

```csharp
/// <summary>
/// 从 island 中移除一个 contact。
/// 更新 island 双向链表, 增加 ConstraintRemoveCount, 标记 dirty。
/// </summary>
[BurstCompile]
public static void UnlinkContactFromIsland(
    ref IslandStore islands,
    ref NativeList<int> dirtyIslandIds,
    ref Contact contact,
    Contact* contactArray)
{
    int islandId = contact.IslandId;
    ref var island = ref islands.Get(islandId);
    
    // 从 island contact 双向链表中移除
    if (contact.IslandPrev != NullIndex)
        contactArray[contact.IslandPrev].IslandNext = contact.IslandNext;
    if (contact.IslandNext != NullIndex)
        contactArray[contact.IslandNext].IslandPrev = contact.IslandPrev;
    if (island.HeadContact == contact.ContactId)
        island.HeadContact = contact.IslandNext;
    if (island.TailContact == contact.ContactId)
        island.TailContact = contact.IslandPrev;
    
    island.ContactCount -= 1;
    
    // 标记 dirty
    island.ConstraintRemoveCount += 1;
    if (island.ConstraintRemoveCount == 1)
    {
        dirtyIslandIds.Add(islandId); // 第一次变 dirty 时加入列表
    }
    
    contact.IslandId = NullIndex;
    contact.IslandPrev = NullIndex;
    contact.IslandNext = NullIndex;
}
```

UnlinkJoint 逻辑对称。

---

## 4. DFS 分裂

### 触发时机

`DirtyIslandIds` 非空时, 在 IslandSystem (#03) Phase 2 中执行。

### 算法

**销毁顺序**: 先创建新 island 并重新分配 body/contact/joint, 最后销毁原 island。
避免 "已销毁 island slot 被 CreateIsland 复用" 的风险, 保证数据始终一致。

```csharp
/// <summary>
/// DFS 分裂: 检测 dirty island 是否因约束移除而断裂。
/// 从 island 内每个 body 作为种子开始 DFS。
/// 
/// 安全销毁顺序:
///   1. 收集原 island 内所有 bodyIds
///   2. 清除 IsMarked 标志
///   3. DFS 创建新 island, 将 body/contact/joint 链入新 island
///   4. 全部 DFS 完成后, 销毁原 island (此时原链表已无有效引用)
/// 
/// 复杂度: O(bodyCount + contactCount + jointCount) for the island。
/// </summary>
[BurstCompile]
public static void SplitIsland(ref PhysicsWorld world, int baseIslandId)
{
    ref var baseIsland = ref world.IslandStore.Get(baseIslandId);
    
    // 只能拆分 awake island
    if (baseIsland.SetIndex != SolverSetType.AwakeSet) return;
    if (baseIsland.ConstraintRemoveCount == 0) return;
    
    int bodyCount = baseIsland.BodyCount;
    
    // --- Step 1: 预分配 DFS 工作内存 (帧瞬态) ---
    var stack = world.TransientIntBuffer.GetSpan(bodyCount);     // DFS 栈
    var bodyIds = world.TransientIntBuffer.GetSpan(bodyCount);   // island 内所有 body id
    
    // --- Step 2: 收集 island 内所有 body id, 同时清除 IsMarked ---
    int index = 0;
    int nextBody = baseIsland.HeadBody;
    while (nextBody != NullIndex)
    {
        bodyIds[index++] = nextBody;
        world.BodyColdData[nextBody].Flags &= ~BodyColdFlags.IsMarked;
        nextBody = world.BodyColdData[nextBody].IslandNext;
    }
    
    // 清除 contact/joint IsMarked
    int nextContact = baseIsland.HeadContact;
    while (nextContact != NullIndex)
    {
        world.ContactStore.ClearMarked(nextContact);
        nextContact = world.ContactStore.GetIslandNext(nextContact);
    }
    // island joint 链表使用 GlobalJointBlock 扁平 jointId
    int nextJointId = baseIsland.HeadJoint;
    while (nextJointId != NullIndex)
    {
        JointType jType = (JointType)world.JointStore.PoolJointType[nextJointId];
        int jLocalIdx = world.JointStore.PoolLocalIndex[nextJointId];
        world.JointStore.ClearMarked(jType, jLocalIdx);
        nextJointId = world.JointStore.GetIslandNext(nextJointId);
    }
    
    // --- Step 3: DFS: 每个未访问 body 作为种子, 创建新 island ---
    for (int i = 0; i < bodyCount; i++)
    {
        int seedId = bodyIds[i];
        if ((world.BodyColdData[seedId].Flags & BodyColdFlags.IsMarked) != 0)
            continue; // 已被之前的 DFS 访问
        
        int stackCount = 0;
        stack[stackCount++] = seedId;
        world.BodyColdData[seedId].Flags |= BodyColdFlags.IsMarked;
        
        // 创建新 island
        int newIslandId = CreateIsland(ref world, SolverSetType.AwakeSet);
        ref var newIsland = ref world.IslandStore.Get(newIslandId);
        
        // DFS 遍历
        while (stackCount > 0)
        {
            int bodyId = stack[--stackCount];
            
            // 加入新 island 的 body 链表 (同时更新 body.IslandId 指向新 island)
            AddBodyToIsland(ref newIsland, bodyId, world.BodyColdData);
            
            // 遍历此 body 的所有 contact (per-body edge list)
            int contactKey = world.BodyColdData[bodyId].HeadContactKey;
            while (contactKey != NullIndex)
            {
                int contactId = contactKey >> 1;
                int edgeIndex = contactKey & 1;
                ref var contact = ref world.ContactStore.Get(contactId);
                contactKey = contact.Edges[edgeIndex].NextKey;
                
                if (contact.IsMarked) continue;
                if (contact.IsSensor) continue;
                if (!contact.IsTouching) continue;
                
                contact.IsMarked = true;
                
                // 将 contact 加入新 island (同时更新 contact.IslandId)
                AddContactToIsland(ref world.IslandStore, newIslandId, ref contact);
                
                // 对端 body 入栈 (若未访问且非 static)
                int otherEdge = edgeIndex ^ 1;
                int otherBodyId = contact.Edges[otherEdge].BodyId;
                if ((world.BodyColdData[otherBodyId].Flags & BodyColdFlags.IsMarked) == 0
                    && !world.IsStaticBody(otherBodyId))
                {
                    stack[stackCount++] = otherBodyId;
                    world.BodyColdData[otherBodyId].Flags |= BodyColdFlags.IsMarked;
                }
            }
            
            // 遍历此 body 的所有 joint (per-body edge list, PackedJointRef 编码)
            var jointRef = new PackedJointRef(world.BodyColdData[bodyId].HeadJointKey);
            while (!jointRef.IsNull)
            {
                JointType jType = jointRef.Type;
                int jLocalIdx = jointRef.PoolLocalIndex;
                int edgeSide = jointRef.EdgeSide;

                // 获取链表后继 (PackedJointRef 编码)
                var nextKey = world.JointStore.GetEdgeNextKey(jType, jLocalIdx, edgeSide);

                if (!world.JointStore.IsMarked(jType, jLocalIdx))
                {
                    world.JointStore.SetMarked(jType, jLocalIdx, true);

                    // 将 joint 加入新 island (PackedJointRef 编码链入 island 链表)
                    AddJointToIsland(ref world.IslandStore, ref world.JointStore,
                                     jType, jLocalIdx, newIslandId);

                    int otherEdge = edgeSide ^ 1;
                    int otherBodyId = world.JointStore.GetEdgeBodyId(jType, jLocalIdx, otherEdge);
                    if ((world.BodyColdData[otherBodyId].Flags & BodyColdFlags.IsMarked) == 0
                        && !world.IsStaticBody(otherBodyId))
                    {
                        stack[stackCount++] = otherBodyId;
                        world.BodyColdData[otherBodyId].Flags |= BodyColdFlags.IsMarked;
                    }
                }

                jointRef = new PackedJointRef(nextKey);
            }
        }
    }
    
    // --- Step 4: 所有 DFS 完成后, 销毁原 island ---
    // 此时原 island 的 body/contact/joint 链表已无有效引用
    // (所有元素已链入新 island, IslandId 已更新)
    DestroyIsland(ref world, baseIslandId);
}
```

### 复杂度

- 单次 DFS: O(bodyCount + contactCount + jointCount) for the island
- 实际场景: Split 罕见, island 通常 < 100 body
- 每帧最多 MaxSplitsPerStep 个

---

## 5. 新 body 创建

```csharp
/// <summary>
/// 为新 dynamic/kinematic body 创建单 body island。
/// Static body 不创建 island (IslandId = NullIndex)。
/// </summary>
public static int CreateIslandForBody(
    ref IslandStore islands,
    int bodyIndex,
    BodyColdData* coldData)
{
    int islandId = islands.Allocate();
    ref var island = ref islands.Get(islandId);
    island.HeadBody = island.TailBody = bodyIndex;
    island.BodyCount = 1;
    island.ParentIsland = NullIndex; // 自身为根
    island.ConstraintRemoveCount = 0;
    island.SetIndex = SolverSetType.AwakeSet;
    
    coldData[bodyIndex].IslandId = islandId;
    coldData[bodyIndex].IslandPrev = NullIndex;
    coldData[bodyIndex].IslandNext = NullIndex;
    
    return islandId;
}
```

---

## 6. Contact/Joint Edge Key 编码

### Contact Edge Key (per-body contact 链表)

per-body 的 contact 边链表使用 packed key:

```
contactKey = (contactId << 1) | edgeIndex
  - contactId: ContactStore 中的 contact 扁平索引
  - edgeIndex: 0 或 1, 表示此 body 是 contact 的 bodyA(0) 还是 bodyB(1)
```

每个 Contact 有 `Edges[2]`:
```csharp
public struct ContactEdge
{
    public int BodyId;    // 连接的 body
    public int NextKey;   // per-body contact 链表的下一个 packed key
}
```

### Joint Edge Key (per-body joint 链表, jointKey)

per-body 的 joint 边链表使用与 Contact 对齐的扁平 `jointKey` 编码 (4B, 详见 [JointStore.md](../Infrastructure/JointStore.md)):

```csharp
jointKey = (jointId << 1) | edgeIndex
  - jointId: GlobalJointBlock 的扁平 joint 槽位
  - edgeIndex: 0 或 1, 表示此 body 是 joint 的 bodyA(0) 还是 bodyB(1)

路由:
  type = PoolJointType[jointId]
  poolLocalIndex = PoolLocalIndex[jointId]

解码:
  jointId   = key >> 1
  edgeSide  = key & 1

BodyColdData.HeadJointKey            = jointKey (链表头)
GlobalJointBlock.EdgeNextKeys[key]   = next jointKey (链表后继)
```

### Island-level Joint 链表

Island 的 `HeadJoint` / `TailJoint` 使用扁平 `jointId`:
```
island.HeadJoint / TailJoint = jointId
```
`GlobalJointBlock.IslandPrev` / `GlobalJointBlock.IslandNext` 以 `jointId` 为下标,
形成跨类型池的 island 双向链表。per-type pool 通过 `IslandGraphSlot` 反查对应 `jointId`。

---

## 7. 与 IslandConstraintGraph 的关系

Island 和 IslandConstraintGraph 现为 **Per-Island 一对一** 关系 (取代旧的全局正交设计):
- **Island**: 管理连通分量和休眠 + **驱动求解分区**
- **IslandConstraintGraph**: 每个 awake island 持有独立的着色数据, island 间零交叉

每个 awake island 的 `IslandSolveData` 包含:
- `IslandConstraintGraph`: 该 island 内的 per-island 颜色分组
- `SimStartIndex` + `SimBodyCount`: 该 island 在全局 BodySimSoA/BodyStateSoA 中的段

**Per-Island 全量重建策略**: ConstraintPrepareSystem 每帧为每个 awake island 全量重建着色:
- 遍历 island 的 contact/joint 链表, 对 awake 约束着色
- Sleep/Wake 只需修改 SetIndex, 下帧自动根据 awake island 重建
- 不需要增量着色接口

---

## 8. IslandSystem (#03) System/Job 具体结构

### System 定义

```csharp
/// <summary>
/// IslandSystem (#03): 管线步骤 #03, 在 NarrowPhase 后、TGS 子步前执行。
/// 维护 island 连通分量: 合并 pending union-find, 分裂 dirty islands。
/// 
/// 单线程执行, 不调度 Job。原因:
/// - Phase 1 MergeAwakeIslands: 修改多个共享数据结构 (island 链表, BodyColdData, ContactStore, JointStore 链表字段)
/// - Phase 2 ProcessDirtyIslands: MaxSplitsPerStep=4, 并行收益极小; IslandStore.Allocate/AwakeIslands.Add 是共享写
/// 
/// 典型耗时: <0.05ms @10K bodies (Merge ~0.02ms + Split ~0.03ms)。
/// </summary>
public struct IslandSystem : IEcsSystem
{
    public void Update(ref PhysicsWorld world)
    {
        // Phase 1: 合并 pending union-find
        // 遍历 AwakeIslands, 路径压缩, 逆序合并链表, 销毁 child island
        IslandGraph.MergeAwakeIslands(ref world);
        
        // Phase 2: 分裂 dirty islands
        // 按 BodyCount 降序, 取前 MaxSplitsPerStep 个执行 DFS split
        if (world.IslandStore.DirtyIslandIds.Length > 0)
        {
            IslandGraph.ProcessDirtyIslands(ref world, world.Settings.MaxSplitsPerStep);
        }
    }
}
```

### ProcessDirtyIslands 流程

```csharp
/// <summary>
/// 处理 DirtyIslandIds 列表中的 dirty islands。
/// 1. 过滤无效 dirty island (已被 Merge 销毁 或 ConstraintRemoveCount 被重置为 0)
/// 2. 按 BodyCount 降序排列 (优先拆大岛, 收益最大)
/// 3. 取前 maxSplits 个执行 SplitIsland
/// 4. 移除已处理的, 未处理的保留到下帧
/// </summary>
[BurstCompile]
public static void ProcessDirtyIslands(ref PhysicsWorld world, int maxSplits)
{
    var dirtyIds = world.IslandStore.DirtyIslandIds;
    
    // 过滤: 移除已销毁或不再 dirty 的 island
    for (int i = dirtyIds.Length - 1; i >= 0; i--)
    {
        int islandId = dirtyIds[i];
        if (!world.IslandStore.IsValid(islandId)
            || world.IslandStore.Get(islandId).ConstraintRemoveCount == 0
            || world.IslandStore.Get(islandId).SetIndex != SolverSetType.AwakeSet)
        {
            dirtyIds.RemoveAtSwapBack(i);
        }
    }
    
    if (dirtyIds.Length == 0) return;
    
    // 按 BodyCount 降序排列 (简单插入排序, 元素极少)
    SortByBodyCountDescending(ref world.IslandStore, ref dirtyIds);
    
    // 执行 split (最多 maxSplits 个)
    int count = math.min(maxSplits, dirtyIds.Length);
    for (int i = 0; i < count; i++)
    {
        SplitIsland(ref world, dirtyIds[i]);
    }
    
    // 移除已处理的
    dirtyIds.RemoveRangeSwapBack(0, count);
}
```

### 耗时预估

| 操作 | 复杂度 | 10K bodies 典型值 |
|------|--------|-------------------|
| MergeAwakeIslands | O(awake islands * avg merge size) | ~0.02ms (10-50 merge/frame) |
| ProcessDirtyIslands (filter+sort) | O(dirtyCount) | ~0.001ms (0-4 dirty) |
| SplitIsland (per island) | O(bodyCount + contactCount + jointCount) | ~0.01ms (avg 20 body island) |
| **IslandSystem 总计** | — | **<0.05ms** |
