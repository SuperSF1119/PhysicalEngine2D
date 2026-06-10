// ═══════════════════════════════════════════════════════════════════════════════
// JointTopology.cs
// 计划归属: impl-m05 — M05 关节约束 (拓扑: Body 边链表 + NoCollide)
// 计划文件: c:\Users\Administrator\.cursor\plans\ecs_physics_full_v1_3c2cbe30.plan.md
// 对应文档: Docs/Modules/M05/JointLifecycle.md (概念) + IslandGraph 双边编码
// 功能概述: 将全局 jointId 链入 BodyCold HeadJointKey 双向边表, 与 Contact 边编码一致:
//          jointKey = jointId * 2 + edgeIndex (0=A 侧, 1=B 侧)。
// ═══════════════════════════════════════════════════════════════════════════════

using System.Runtime.CompilerServices;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Mathematics;
using CustomECS;

namespace CustomECS.Physics
{
    /// <summary>
    /// 关节拓扑维护 (Body 边链表 + NoCollideBodyIds 连体抑制)。
    /// <para>功能: CreateJoint 链入 / DestroyJoint 摘除, 保证 IslandGraph DFS 与
    /// NarrowPhase ShouldCollideConnected 可遍历 joint 图。</para>
    /// </summary>
    public static unsafe class JointTopology
    {
        /// <summary>
        /// 将全局 joint 链入两端 Body 的 joint 边链表头。
        /// 对于 Mouse (单 body) 关节, entityIndexA=0 (sentinel), 此时跳过 A 侧链入,
        /// 避免污染哨兵实体的 HeadJointKey 和 JointCount。
        /// <para>功能: CreateJoint 最后一步 — 写入 EdgeNextKeys 与更新 HeadJointKey。</para>
        /// </summary>
        /// <param name="bodyCold">Body 冷数据块 (IndexMapped)</param>
        /// <param name="jointStore">关节存储 (GlobalJointBlock)</param>
        /// <param name="globalJointId">扁平 jointId</param>
        /// <param name="entityIndexA">Body A EntityIndex (0 表示 sentinel, 跳过 A 侧)</param>
        /// <param name="entityIndexB">Body B EntityIndex</param>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void LinkJointEdges(
            SideStoreBlock* bodyCold,
            ref JointStore jointStore,
            int globalJointId,
            int entityIndexA,
            int entityIndexB)
        {
            int* heads = (int*)bodyCold->GetArrayRaw(BodyColdFields.HeadJointKey);
            int* jcnt = (int*)bodyCold->GetArrayRaw(BodyColdFields.JointCount);
            int* edgeNext = (int*)jointStore.GlobalJointBlock.GetArrayRaw(JointGlobalFields.EdgeNextKeys);

            if (entityIndexA > 0)
            {
                int keyA = (globalJointId << 1) | 0;
                int oldA = heads[entityIndexA];
                edgeNext[globalJointId * 2 + 0] = oldA;
                heads[entityIndexA] = keyA;
                jcnt[entityIndexA]++;
            }
            else
            {
                edgeNext[globalJointId * 2 + 0] = -1;
            }

            int keyB = (globalJointId << 1) | 1;
            int oldB = heads[entityIndexB];
            edgeNext[globalJointId * 2 + 1] = oldB;
            heads[entityIndexB] = keyB;
            jcnt[entityIndexB]++;
        }

        /// <summary>
        /// 从两端 Body 的 joint 边链表摘除指定全局 joint (swap-pop 式单链表删除)。
        /// 对于 Mouse (单 body) 关节, entityIndexA=0 (sentinel), 跳过 A 侧以避免扫描哨兵链表。
        /// <para>功能: DestroyJoint — 与 IslandStore.UnlinkJoint 配合前/后调用。</para>
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void UnlinkJointEdges(
            SideStoreBlock* bodyCold,
            ref JointStore jointStore,
            int globalJointId,
            int entityIndexA,
            int entityIndexB)
        {
            int* heads = (int*)bodyCold->GetArrayRaw(BodyColdFields.HeadJointKey);
            int* jcnt = (int*)bodyCold->GetArrayRaw(BodyColdFields.JointCount);
            int* edgeNext = (int*)jointStore.GlobalJointBlock.GetArrayRaw(JointGlobalFields.EdgeNextKeys);

            if (entityIndexA > 0)
                RemoveKeyFromBodyList(heads, jcnt, edgeNext, globalJointId, entityIndexA, edgeSide: 0);
            RemoveKeyFromBodyList(heads, jcnt, edgeNext, globalJointId, entityIndexB, edgeSide: 1);
        }

        /// <summary>
        /// 仅检查是否可以为体对写入 NoCollide 抑制 (不修改任何状态)。
        /// 当 CollideConnected=false 时, 在分配 Joint 之前调用此方法进行前置容量校验,
        /// 确保创建失败时无副作用 (无 Global/Pool 分配、无 Island/Edge 变更)。
        /// <para>功能: 前置守卫 — 在 TryAllocateJointRow 前调用, 若返回 false 则直接拒绝创建。</para>
        /// </summary>
        /// <param name="bodyCold">Body 冷数据块 (IndexMapped)</param>
        /// <param name="jointStore">关节存储 (持有对级 refcount 表)</param>
        /// <param name="entityA">体 A EntityIndex</param>
        /// <param name="entityB">体 B EntityIndex</param>
        /// <returns>true 表示可以安全写入 NoCollide 抑制; false 表示槽满无法容纳</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool CanSuppressCollision(SideStoreBlock* bodyCold, ref JointStore jointStore, int entityA, int entityB)
        {
            if (JointStore.NoCollidePairExists(ref jointStore, entityA, entityB))
                return true;
            if (!HasNoCollideSlotOrPeer(bodyCold, entityA, entityB))
                return false;
            if (!HasNoCollideSlotOrPeer(bodyCold, entityB, entityA))
                return false;
            return true;
        }

        /// <summary>
        /// 若 CollideConnected=false, 登记该体对的 NoCollide 引用, 并在首次登记时写入双方 int4 槽位。
        /// 调用方必须先通过 <see cref="CanSuppressCollision"/> 确认容量充足, 否则此方法断言失败。
        /// <para>功能: PairFinding / NarrowPhase 连体过滤 — 与 SIMD int4 路径对齐; 不清空已有槽位。</para>
        /// </summary>
        /// <param name="bodyCold">Body 冷数据块</param>
        /// <param name="jointStore">关节存储 (持有对级 refcount 表)</param>
        /// <param name="entityA">体 A EntityIndex</param>
        /// <param name="entityB">体 B EntityIndex</param>
        /// <param name="collideConnected">true 时不写入抑制</param>
        /// <returns>true 表示抑制已成功写入或已存在; false 表示槽满无法抑制 (不应发生)</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool ApplyNoCollidePair(SideStoreBlock* bodyCold, ref JointStore jointStore, int entityA, int entityB, bool collideConnected)
        {
            if (collideConnected) return true;
            if (JointStore.NoCollidePairExists(ref jointStore, entityA, entityB))
            {
                JointStore.RegisterNoCollideSuppressPair(ref jointStore, entityA, entityB);
                return true;
            }
            if (!HasNoCollideSlotOrPeer(bodyCold, entityA, entityB) || !HasNoCollideSlotOrPeer(bodyCold, entityB, entityA))
                return false;
            if (!JointStore.RegisterNoCollideSuppressPair(ref jointStore, entityA, entityB))
                return false;
            TryAddNoCollideBodySlot(bodyCold, entityA, entityB);
            TryAddNoCollideBodySlot(bodyCold, entityB, entityA);
            return true;
        }

        /// <summary>
        /// 注销一条关节对应的 NoCollide 引用; 仅当该体对 refcount 归零时从 int4 移除对方索引。
        /// <para>功能: DestroyJoint — 与 <see cref="ApplyNoCollidePair"/> 对称。</para>
        /// </summary>
        /// <param name="bodyCold">Body 冷数据块</param>
        /// <param name="jointStore">关节存储</param>
        /// <param name="entityA">体 A EntityIndex</param>
        /// <param name="entityB">体 B EntityIndex</param>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void ClearNoCollidePair(SideStoreBlock* bodyCold, ref JointStore jointStore, int entityA, int entityB)
        {
            if (!JointStore.UnregisterNoCollideSuppressPair(ref jointStore, entityA, entityB))
                return;
            RemoveNoCollideBodySlot(bodyCold, entityA, entityB);
            RemoveNoCollideBodySlot(bodyCold, entityB, entityA);
        }

        /// <summary>
        /// 若 <paramref name="selfEntity"/> 的 NoCollideBodyIds 中已有 <paramref name="peerEntity"/> 或存在空槽 (-1), 返回 true。
        /// <para>功能: 首条抑制边写入前检查双方是否都能容纳 SIMD 路径所需的对称项。</para>
        /// </summary>
        /// <param name="bodyCold">BodyCold 块</param>
        /// <param name="selfEntity">被检查槽位的实体</param>
        /// <param name="peerEntity">对端实体</param>
        /// <returns>可写入或已存在则为 true</returns>
        static bool HasNoCollideSlotOrPeer(SideStoreBlock* bodyCold, int selfEntity, int peerEntity)
        {
            byte* raw = (byte*)bodyCold->GetArrayRaw(BodyColdFields.NoCollideBodyIds);
            int* block = (int*)(raw + selfEntity * 16);
            bool hasPeer = false;
            bool hasFree = false;
            for (int i = 0; i < 4; i++)
            {
                if (block[i] == peerEntity)
                    hasPeer = true;
                if (block[i] == -1)
                    hasFree = true;
            }
            return hasPeer || hasFree;
        }

        /// <summary>
        /// 在单体的 NoCollideBodyIds (最多 4 槽) 中写入 <paramref name="peerEntity"/>, 若已存在则跳过。
        /// </summary>
        /// <param name="bodyCold">BodyCold 块指针</param>
        /// <param name="selfEntity">被写入槽位的实体索引</param>
        /// <param name="peerEntity">要抑制碰撞的对端实体索引</param>
        static void TryAddNoCollideBodySlot(SideStoreBlock* bodyCold, int selfEntity, int peerEntity)
        {
            byte* raw = (byte*)bodyCold->GetArrayRaw(BodyColdFields.NoCollideBodyIds);
            int* block = (int*)(raw + selfEntity * 16);
            for (int i = 0; i < 4; i++)
            {
                if (block[i] == peerEntity)
                    return;
            }
            for (int i = 0; i < 4; i++)
            {
                if (block[i] == -1)
                {
                    block[i] = peerEntity;
                    return;
                }
            }
        }

        /// <summary>
        /// 从单体的 NoCollideBodyIds 中移除所有等于 <paramref name="peerEntity"/> 的槽位 (置 -1)。
        /// </summary>
        /// <param name="bodyCold">BodyCold 块指针</param>
        /// <param name="selfEntity">被修改槽位的实体索引</param>
        /// <param name="peerEntity">对端实体索引</param>
        static void RemoveNoCollideBodySlot(SideStoreBlock* bodyCold, int selfEntity, int peerEntity)
        {
            byte* raw = (byte*)bodyCold->GetArrayRaw(BodyColdFields.NoCollideBodyIds);
            int* block = (int*)(raw + selfEntity * 16);
            for (int i = 0; i < 4; i++)
            {
                if (block[i] == peerEntity)
                    block[i] = -1;
            }
        }

        /// <summary>
        /// 从指定 body 的 joint 边链表中移除 key=(jointId&lt;&lt;1|edgeSide)。
        /// <para>功能: UnlinkJointEdges 内部 — 单链表扫描删除。</para>
        /// </summary>
        private static void RemoveKeyFromBodyList(
            int* heads, int* jcnt, int* edgeNext, int globalJointId, int entity, int edgeSide)
        {
            int targetKey = (globalJointId << 1) | (edgeSide & 1);
            ref int head = ref heads[entity];
            if (head == targetKey)
            {
                int next = edgeNext[globalJointId * 2 + edgeSide];
                head = next;
                jcnt[entity] = math.max(0, jcnt[entity] - 1);
                return;
            }

            int prevKey = head;
            while (prevKey != -1)
            {
                int prevJoint = prevKey >> 1;
                int prevEdge = prevKey & 1;
                int nextKey = edgeNext[prevJoint * 2 + prevEdge];
                if (nextKey == targetKey)
                {
                    edgeNext[prevJoint * 2 + prevEdge] = edgeNext[globalJointId * 2 + edgeSide];
                    jcnt[entity] = math.max(0, jcnt[entity] - 1);
                    return;
                }
                prevKey = nextKey;
            }
        }
    }
}
