// ═══════════════════════════════════════════════════════════════════════════════
// MergeContactsJob.cs
// 计划归属: impl-narrowphase — M02 NarrowPhase 碰撞管线
// 计划文件: .cursor/plans/ecs_physics_full_v1_3c2cbe30.plan.md
// 对应文档: Docs/Modules/M02/NarrowPhaseJob.md §MergeContactsJob
// 功能概述: 合并所有 Cell 的碰撞输出到 ContactStore。
//          单线程执行: 处理跨 Cell 重复 + Contact 新建/更新 + DistanceCache 写回 +
//          WarmStart ManifoldPoint 冲量传递 + stale Contact 清理。
//          输入: CellContactOutput[] (NarrowPhasePerCellJob 输出)
//          输出: ContactStore (全局 Contact 记录)
// ═══════════════════════════════════════════════════════════════════════════════

using System.Runtime.CompilerServices;
using CustomECS;
using Unity.Burst;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Jobs;
using Unity.Mathematics;

namespace CustomECS.Physics
{
    /// <summary>
    /// 合并所有 Cell 的碰撞输出到 ContactStore。单线程 IJob。
    /// <para>1. 遍历所有 Cell 的 ContactCandidate。</para>
    /// <para>2. 用 PackedContactKey = (min(shapeA, shapeB) &lt;&lt; 32 | max(shapeA, shapeB)) 去重。</para>
    /// <para>3. 已有 Contact → 更新 Manifold + DistanceCache + WarmStart 冲量匹配。</para>
    /// <para>4. 新碰撞 → 创建 Contact (Manifold + Cache + Material + PairType)。</para>
    /// <para>5. 跨 Cell 重复 → 跳过。</para>
    /// <para>6. 本帧未出现的已有 Contact → 标记 NotTouching (延迟 1 帧后删除)。</para>
    /// <para>对应文档: Docs/Modules/M02/NarrowPhaseJob.md §MergeContactsJob + §WarmStartMatchPoints</para>
    /// </summary>
    [BurstCompile]
    public unsafe struct MergeContactsJob : IJob
    {
        /// <summary>所有 Cell 的碰撞输出 [CellCount]</summary>
        [ReadOnly] [NativeDisableUnsafePtrRestriction]
        public CellContactOutput* CellOutputs;

        /// <summary>Cell 总数</summary>
        public int CellCount;

        /// <summary>Contact 存储 (读写: ContactMap + Manifolds + Caches + ...)</summary>
        [NativeDisableUnsafePtrRestriction]
        public ContactStore* Store;

        /// <summary>Island 存储 (读写: FindRoot + UnionIslands + LinkContact)。
        /// <para>功能: 新 contact 创建后触发 island union-find 标记 + 链入 island contact 链表。</para></summary>
        [NativeDisableUnsafePtrRestriction]
        public IslandStore* Islands;

        /// <summary>BodyCold SideStoreBlock (读写: HeadContactKey per-body 边链表头)。
        /// <para>功能: 新 contact 插入 bodyA/B 的 per-body contact 边链表。</para></summary>
        [NativeDisableUnsafePtrRestriction]
        public SideStoreBlock* BodyCold;

        /// <summary>
        /// 合并流程:
        /// <para>Phase 1: ClearFrameAliveFlags — 标记所有已有 Contact 为 "本帧未触碰"。</para>
        /// <para>Phase 2: 遍历所有 Cell 输出, 合并到 ContactStore (新建/更新/去重)。</para>
        /// <para>Phase 3: SweepStaleContacts — 清理 stale contacts。</para>
        /// </summary>
        public void Execute()
        {
            // ─── Phase 1: 标记所有已有 Contact 为 "本帧未触碰" ───
            Store->ClearFrameAliveFlags();

            // ─── Phase 2: 遍历所有 Cell 输出, 合并到 ContactStore ───
            for (int c = 0; c < CellCount; c++)
            {
                ref var output = ref CellOutputs[c];
                for (int i = 0; i < output.Count; i++)
                {
                    ref var cand = ref output.Candidates[i];
                    MergeCandidate(ref cand);
                }
            }

            // ─── Phase 3: 清理 stale contacts (含 body edge 和 island 拓扑解链) ───
            // FrameAlive==false → NotTouching; 上帧已 NotTouching → 删除 (允许 M04 发出 ContactEndEvent)
            SweepStaleContactsWithTopology();
        }

        /// <summary>
        /// 拓扑感知的 stale contact 清理。在标准 SweepStaleContacts 逻辑基础上,
        /// 对实际释放的 contact 额外执行: body edge 链表解链 + island contact 链表解链 + island dirty 标记。
        /// <para>Phase 3 of MergeContacts: 替代 ContactStore.SweepStaleContacts, 保证拓扑完整性。</para>
        /// </summary>
        void SweepStaleContactsWithTopology()
        {
            int* flags = (int*)Store->Block.GetArrayRaw(ContactFields.Flags);
            int capacity = Store->Block.Capacity;

            int* headContactKeys = (int*)BodyCold->GetArrayRaw(BodyColdFields.HeadContactKey);
            int* contactCounts = (int*)BodyCold->GetArrayRaw(BodyColdFields.ContactCount);
            int* edgeNextKeys = (int*)Store->Block.GetArrayRaw(ContactFields.EdgeNextKeys);
            int* edgeBodies = (int*)Store->Block.GetArrayRaw(ContactFields.EdgeBodies);

            int* islandPrevs = (int*)Store->Block.GetArrayRaw(ContactFields.IslandPrev);
            int* islandNexts = (int*)Store->Block.GetArrayRaw(ContactFields.IslandNext);
            int* islandIdArr = (int*)Store->Block.GetArrayRaw(ContactFields.IslandId);

            for (int i = 0; i < capacity; i++)
            {
                int f = flags[i];
                if ((f & (int)ContactFlag.FrameAlive) != 0) continue;

                bool wasTouching = (f & (int)ContactFlag.Touching) != 0;
                if (wasTouching)
                {
                    flags[i] = (f & ~(int)ContactFlag.Touching) | (int)ContactFlag.StoppedTouching;
                    // 清空 manifold PointCount, 防止 coloring → Prepare 用旧 manifold 产生假约束。
                    // contact 仍留在 island 链表中 (延迟 1 帧释放, 供 M04 事件), 但 Solver 不会产生力。
                    Manifold* manifolds = (Manifold*)Store->Block.GetArrayRaw(ContactFields.Manifolds);
                    manifolds[i].PointCount = 0;
                }
                else if (f != 0)
                {
                    // 实际释放: 先从 body edge 链表和 island 拓扑中摘除
                    int bodyA = edgeBodies[i * 2 + 0];
                    int bodyB = edgeBodies[i * 2 + 1];

                    UnlinkFromBodyEdge(i, 0, bodyA, headContactKeys, edgeNextKeys);
                    UnlinkFromBodyEdge(i, 1, bodyB, headContactKeys, edgeNextKeys);
                    contactCounts[bodyA]--;
                    contactCounts[bodyB]--;

                    int islandId = islandIdArr[i];
                    if (islandId != IslandConstants.NullIndex)
                    {
                        Islands->UnlinkContact(islandId, i, islandPrevs, islandNexts, islandIdArr);
                        Islands->MarkDirty(islandId);
                    }

                    Store->RemoveFromMap(i);
                    flags[i] = 0;
                    Store->Block.Free(i);
                }
            }
        }

        /// <summary>
        /// 从 body 的 per-body contact 边链表中摘除指定 contact 的一侧。
        /// <para>链表结构: HeadContactKey[body] → edgeKey → EdgeNextKeys[slot] → edgeKey → ...
        /// edgeKey = contactIdx &lt;&lt; 1 | edgeIndex (0=A侧, 1=B侧)。</para>
        /// </summary>
        /// <param name="contactIdx">要摘除的 contact 索引</param>
        /// <param name="edgeIndex">0=A侧, 1=B侧</param>
        /// <param name="bodyIdx">body 在 BodyCold 中的索引</param>
        /// <param name="headContactKeys">BodyCold.HeadContactKey SoA 数组</param>
        /// <param name="edgeNextKeys">ContactStore.EdgeNextKeys SoA 数组 [contactIdx*2+edgeIndex]</param>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        static void UnlinkFromBodyEdge(int contactIdx, int edgeIndex, int bodyIdx,
            int* headContactKeys, int* edgeNextKeys)
        {
            int targetKey = (contactIdx << 1) | edgeIndex;
            int slotInEdge = contactIdx * 2 + edgeIndex;
            int nextOfRemoved = edgeNextKeys[slotInEdge];

            // 检查是否为链表头
            if (headContactKeys[bodyIdx] == targetKey)
            {
                headContactKeys[bodyIdx] = nextOfRemoved;
                edgeNextKeys[slotInEdge] = IslandConstants.NullIndex;
                return;
            }

            // 遍历链表找到前驱
            int currentKey = headContactKeys[bodyIdx];
            while (currentKey != IslandConstants.NullIndex)
            {
                int curContactIdx = currentKey >> 1;
                int curEdgeIdx = currentKey & 1;
                int curSlot = curContactIdx * 2 + curEdgeIdx;
                int nextKey = edgeNextKeys[curSlot];

                if (nextKey == targetKey)
                {
                    edgeNextKeys[curSlot] = nextOfRemoved;
                    edgeNextKeys[slotInEdge] = IslandConstants.NullIndex;
                    return;
                }
                currentKey = nextKey;
            }

            // 未找到 (不应发生, 防御性清零)
            edgeNextKeys[slotInEdge] = IslandConstants.NullIndex;
        }

        /// <summary>
        /// 合并单个 ContactCandidate 到 ContactStore。
        /// <para>ContactKey = (min(shapeA, shapeB) &lt;&lt; 32 | max(shapeA, shapeB)), 保证 A/B 顺序一致。</para>
        /// <para>已有 → 更新 Manifold + Cache + Material + FrameAlive + WarmStart 冲量传递。</para>
        /// <para>新碰撞 → 创建 Contact 完整记录。</para>
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        void MergeCandidate(ref ContactCandidate cand)
        {
            int keyA = math.min(cand.PackedShapeIdA, cand.PackedShapeIdB);
            int keyB = math.max(cand.PackedShapeIdA, cand.PackedShapeIdB);
            long contactKey = ((long)keyA << 32) | (uint)keyB;

            if (Store->TryFindContact(contactKey, out int existingIdx))
            {
                // 已有 Contact → WarmStart 冲量匹配 + 元数据更新
                // WarmStartMatchPoints 将匹配后的 manifold 直接写入 store,
                // 之后仅更新 cache/material/flags, 不覆盖已写入的 manifold。
                WarmStartMatchPoints(existingIdx, in cand.Manifold);
                Store->UpdateContactMeta(existingIdx, in cand.Cache,
                                         cand.MixedFriction, cand.MixedRestitution);
                Store->SetFrameAlive(existingIdx, true);
            }
            else
            {
                // 新碰撞 → 创建 + body edge 链入 + island union + island contact 链入
                int contactIdx = Store->CreateContact(contactKey, in cand);
                LinkNewContactTopology(contactIdx, cand.BodyIndexA, cand.BodyIndexB);
            }
        }

        /// <summary>
        /// 将新创建的 contact 链入 body edge 链表和 island 拓扑。
        /// <para>1. 插入 bodyA 的 per-body contact 边链表 (HeadContactKey + EdgeNextKeys)。</para>
        /// <para>2. 插入 bodyB 的 per-body contact 边链表。</para>
        /// <para>3. 查找双方 island, 执行 union-find Phase A (若不同 island 则标记合并)。</para>
        /// <para>4. 将 contact 链入目标 island 的 contact 双向链表。</para>
        /// <para>对应文档: Docs/Modules/Infrastructure/ContactStore.md §MergeContactsJob</para>
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        void LinkNewContactTopology(int contactIdx, int bodyEntityA, int bodyEntityB)
        {
            // ─── 1. Body edge 链表插入 (per-body contact 边链表, 头插法) ───
            // contactKey 编码: contactIdx << 1 | edgeIndex (0=A侧, 1=B侧)
            int* headContactKeys = (int*)BodyCold->GetArrayRaw(BodyColdFields.HeadContactKey);
            int* edgeNextKeys = (int*)Store->Block.GetArrayRaw(ContactFields.EdgeNextKeys);
            int* contactCounts = (int*)BodyCold->GetArrayRaw(BodyColdFields.ContactCount);

            // bodyA 侧: edgeIndex=0
            int contactKeyA = (contactIdx << 1) | 0;
            edgeNextKeys[contactIdx * 2 + 0] = headContactKeys[bodyEntityA];
            headContactKeys[bodyEntityA] = contactKeyA;
            contactCounts[bodyEntityA]++;

            // bodyB 侧: edgeIndex=1
            int contactKeyB = (contactIdx << 1) | 1;
            edgeNextKeys[contactIdx * 2 + 1] = headContactKeys[bodyEntityB];
            headContactKeys[bodyEntityB] = contactKeyB;
            contactCounts[bodyEntityB]++;

            // ─── 2. Island union-find + contact 链入 ───
            int* bodyIslandIds = (int*)BodyCold->GetArrayRaw(BodyColdFields.IslandId);
            int islandA = bodyIslandIds[bodyEntityA];
            int islandB = bodyIslandIds[bodyEntityB];

            // static body (IslandId == -1) 不参与 island → contact 链入动态侧
            int targetIsland;
            if (islandA == IslandConstants.NullIndex && islandB == IslandConstants.NullIndex)
            {
                // 双 static: 理论上不应产生 contact (BroadPhase 过滤), 但安全处理
                return;
            }
            else if (islandA == IslandConstants.NullIndex)
            {
                targetIsland = Islands->FindRoot(islandB);
            }
            else if (islandB == IslandConstants.NullIndex)
            {
                targetIsland = Islands->FindRoot(islandA);
            }
            else
            {
                // 双 dynamic: union-find Phase A, 较大 island 为 root (简化: 选 A 的 root)
                int rootA = Islands->FindRoot(islandA);
                int rootB = Islands->FindRoot(islandB);
                if (rootA != rootB)
                    Islands->UnionIslands(rootA, rootB);
                targetIsland = rootA;
            }

            // 链入 island contact 双向链表
            int* islandPrevs = (int*)Store->Block.GetArrayRaw(ContactFields.IslandPrev);
            int* islandNexts = (int*)Store->Block.GetArrayRaw(ContactFields.IslandNext);
            int* islandIdArr = (int*)Store->Block.GetArrayRaw(ContactFields.IslandId);
            Islands->LinkContact(targetIsland, contactIdx, islandPrevs, islandNexts, islandIdArr);
        }

        /// <summary>
        /// 将上帧 ContactStore 中已有 Contact 的 ManifoldPoint 冲量传递到本帧新计算的 Manifold。
        /// <para>通过 ManifoldPoint.Id (ushort 拓扑标识符) 匹配新旧帧的接触点:</para>
        /// <para>Id 匹配 → 传递 NormalImpulse, TangentImpulse, MaxNormalImpulse, NormalVelocity, Persisted=true。</para>
        /// <para>Id 不匹配 (新接触点) → 冲量保持零, Persisted=false。</para>
        /// <para>复杂度: O(newCount * oldCount), newCount &lt;= 2, oldCount &lt;= 2 → 最多 4 次 ushort 比较。</para>
        /// <para>对应文档: Docs/Modules/M02/NarrowPhaseJob.md §WarmStartMatchPoints</para>
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        void WarmStartMatchPoints(int contactIdx, in Manifold newManifold)
        {
            ref var oldManifold = ref Store->GetManifoldRef(contactIdx);
            int oldCount = oldManifold.PointCount;

            if (oldCount == 0)
            {
                oldManifold = newManifold;
                return;
            }

            var result = newManifold;

            for (int i = 0; i < result.PointCount; i++)
            {
                ref ManifoldPoint rp = ref (i == 0 ? ref result.Point1 : ref result.Point2);
                rp.NormalImpulse = FP.Zero;
                rp.TangentImpulse = FP.Zero;
                rp.MaxNormalImpulse = FP.Zero;
                rp.NormalVelocity = FP.Zero;
                rp.Persisted = false;

                ushort newId = rp.Id;
                for (int j = 0; j < oldCount; j++)
                {
                    ManifoldPoint oldPt = oldManifold.GetPoint(j);
                    if (newId == oldPt.Id)
                    {
                        rp.NormalImpulse = oldPt.NormalImpulse;
                        rp.TangentImpulse = oldPt.TangentImpulse;
                        rp.MaxNormalImpulse = oldPt.MaxNormalImpulse;
                        rp.NormalVelocity = oldPt.NormalVelocity;
                        rp.Persisted = true;
                        break;
                    }
                }
            }

            oldManifold = result;
        }
    }

    /// <summary>
    /// 合并所有 Cell 的 Sensor 输出到 SensorStore。单线程 IJob。
    /// <para>Phase 0: SwapAndClearOverlaps (交换双缓冲, 清空 Overlaps2)。</para>
    /// <para>Phase 1: 遍历所有 Cell 的 SensorCandidate, 通过 SensorIndexMap 定位 sensor 槽位,
    /// 将 visitor 写入 Overlaps2。</para>
    /// <para>Phase 2: 对每个活跃 sensor 的 Overlaps2 排序+去重, 比较 Overlaps1 设置 HasChanges。</para>
    /// <para>对应文档: Docs/Modules/Infrastructure/SensorStore.md §数据流</para>
    /// </summary>
    [BurstCompile]
    public unsafe struct MergeSensorsJob : IJob
    {
        /// <summary>所有 Cell 的 Sensor 输出 [CellCount]</summary>
        [ReadOnly] [NativeDisableUnsafePtrRestriction]
        public CellSensorOutput* CellOutputs;

        /// <summary>Cell 总数</summary>
        public int CellCount;

        /// <summary>SensorStore (读写: SwapAndClear + Overlaps2 写入 + HasChanges 设置)</summary>
        [NativeDisableUnsafePtrRestriction]
        public SensorStore* Store;

        /// <summary>EntityStore (读取: ShapeCold.Revision → SensorVisitor.Generation)</summary>
        [NativeDisableUnsafePtrRestriction]
        public EntityStore* EntityStore;

        /// <summary>Archetype 数组 (读取: companion chunk → ShapeCold)</summary>
        [NativeDisableUnsafePtrRestriction]
        public Archetype* Archetypes;

        /// <summary>
        /// 执行 Sensor 合并: SwapAndClear → 写入 Overlaps2 → 排序去重 → 设置 HasChanges。
        /// <para>功能: M04 事件系统上游数据源 — EventCollectionSystem Phase 2 依赖此处产出的
        /// Overlaps1/Overlaps2 双缓冲做 merge 比较。</para>
        /// </summary>
        public void Execute()
        {
            // ─── Phase 0: 交换双缓冲 + 清空 Overlaps2 + 重置 HasChanges ───
            Store->SwapAndClearOverlaps();

            // ─── Phase 1: 遍历所有 Cell 输出, 将 visitor 写入对应 sensor 的 Overlaps2 ───
            for (int c = 0; c < CellCount; c++)
            {
                ref var output = ref CellOutputs[c];
                for (int i = 0; i < output.Count; i++)
                {
                    int shapeIdA = output.ShapeIdA[i];
                    int shapeIdB = output.ShapeIdB[i];

                    // 确定哪个是 sensor, 哪个是 visitor
                    int sensorSlot;
                    int visitorPackedId;
                    if (Store->SensorIndexMap.TryGetValue(shapeIdA, out sensorSlot))
                    {
                        visitorPackedId = shapeIdB;
                    }
                    else if (Store->SensorIndexMap.TryGetValue(shapeIdB, out sensorSlot))
                    {
                        visitorPackedId = shapeIdA;
                    }
                    else
                    {
                        continue; // 双方都不在 SensorIndexMap 中 (不应发生)
                    }

                    // 读取 visitor shape 的 Generation (ShapeCold.Revision)
                    ushort visitorGen = ReadShapeRevision(visitorPackedId);

                    Store->Overlaps2[sensorSlot].Add(new SensorVisitor
                    {
                        ShapeIndex = visitorPackedId,
                        Generation = visitorGen,
                    });
                }
            }

            // ─── Phase 2: 每个活跃 sensor 的 Overlaps2 排序+去重, 比较设置 HasChanges ───
            int capacity = Store->Block.Capacity;
            int* sensorFlags = (int*)Store->Block.GetArrayRaw(SensorFields.Flags);
            int* hasChanges = (int*)Store->Block.GetArrayRaw(SensorFields.HasChanges);

            for (int i = 0; i < capacity; i++)
            {
                if (sensorFlags[i] == 0) continue; // free slot

                ref var overlaps2 = ref Store->Overlaps2[i];
                if (overlaps2.Length > 1)
                {
                    overlaps2.Sort();
                    overlaps2.RemoveDuplicates();
                }

                // 比较 Overlaps1 vs Overlaps2 判定是否有变更
                hasChanges[i] = ListsChanged(ref Store->Overlaps1[i], ref overlaps2) ? 1 : 0;
            }
        }

        /// <summary>
        /// 比较两个已排序 SensorVisitor 列表是否存在差异 (长度不同或任意元素不同)。
        /// <para>功能: 仅 HasChanges==1 的 sensor 才需要 EventCollector merge 检测。</para>
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        static bool ListsChanged(ref SensorOverlapList a, ref SensorOverlapList b)
        {
            if (a.Length != b.Length) return true;
            for (int i = 0; i < a.Length; i++)
            {
                if (a.Ptr[i].ShapeIndex != b.Ptr[i].ShapeIndex ||
                    a.Ptr[i].Generation != b.Ptr[i].Generation)
                    return true;
            }
            return false;
        }

        /// <summary>
        /// 从 companion chunk 读取 Shape 的 ShapeCold.Revision 作为 visitor Generation。
        /// <para>功能: 检测 shape 销毁后重建 (同 slot, generation 递增)。
        /// 访问路径: PackedShapeId → EntityStore → Archetype → Chunk → CompanionSlot → ShapeCold[row].Revision。</para>
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        ushort ReadShapeRevision(int packedShapeId)
        {
            int entityIndex = packedShapeId & 0x00FFFFFF;
            int slotIndex = (packedShapeId >> 24) & 0xFF;

            EntityInfo* info = EntityStore->GetInfoUnchecked(entityIndex);
            if (info->ArchetypeIndex < 0) return 0;

            Archetype* arch = &Archetypes[info->ArchetypeIndex];
            ArchetypeChunk chunk = arch->GetChunk(info->ChunkIndex);
            byte* companion = chunk.GetCompanionSlot(slotIndex);
            if (companion == null) return 0;

            int coldOffset = arch->CompanionLayouts[2].Offset;
            ShapeCold* coldArr = (ShapeCold*)(companion + coldOffset);
            return coldArr[info->RowInChunk].Revision;
        }
    }
}
