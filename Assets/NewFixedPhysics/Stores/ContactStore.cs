// ═══════════════════════════════════════════════════════════════════════════════
// ContactStore.cs
// 计划归属: impl-m03b — M03B TGS 求解器完整接触存储
// 计划文件: .cursor/plans/ecs_physics_full_v1_3c2cbe30.plan.md
// 对应文档: Docs/Modules/Infrastructure/ContactStore.md
// 功能概述: 接触存储容器。FreeList 模式 SideStoreBlock + ContactMap (NativeHashMap)。
//          SoA 布局: Identity(EdgeBodies) + Manifold(AoS) + Material + GJK Cache +
//          Lifecycle(Flags FrameAlive/Touching) + Island Linkage + BodyEdge。
//          NarrowPhase MergeContactsJob 创建/更新, Solver ConstraintPrepare 读取,
//          IslandSystem 链表遍历, StoreImpulses 写回冲量。
//          Solve 热循环完全不访问本容器 — 所有数据已缓存到 ContactConstraintFPW4。
// ═══════════════════════════════════════════════════════════════════════════════

using System;
using System.Runtime.CompilerServices;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Mathematics;
using CustomECS;

namespace CustomECS.Physics
{
    // ╔═══════════════════════════════════════════════════════════════════════╗
    // ║ ContactFlags — Flags 字段位定义                                      ║
    // ║ 计划: impl-m03b — M03B 接触生命周期管理                              ║
    // ║ 文档: Docs/Modules/Infrastructure/ContactStore.md §Group F          ║
    // ║ 功能: 单一 int 字段编码 SimFlags + ContactFlags + FrameAlive        ║
    // ╚═══════════════════════════════════════════════════════════════════════╝

    /// <summary>
    /// Contact Flags 字段位定义。ContactFields.Flags (int, 4B) 编码全部生命周期和事件标志。
    /// <para>低 8 位: SimFlags (per-frame 状态, MergeContactsJob 写入)</para>
    /// <para>位 8-15: ContactFlags (持久标志, 创建时写入)</para>
    /// <para>位 16: FrameAlive (本帧活跃标记, Phase 1 清零 → Phase 2 置位)</para>
    /// </summary>
    [Flags]
    public enum ContactFlag : int
    {
        None              = 0,
        /// <summary>当前正在接触 (PointCount > 0)</summary>
        Touching          = 1 << 0,
        /// <summary>已分离 (用于 Disjoint 跳过检测)</summary>
        Disjoint          = 1 << 1,
        /// <summary>本帧刚开始接触 (事件触发后清除)</summary>
        StartedTouching   = 1 << 2,
        /// <summary>本帧刚停止接触 (事件触发后清除)</summary>
        StoppedTouching   = 1 << 3,
        /// <summary>启用 Hit 事件 (per-contact 粒度)</summary>
        EnableHitEvent    = 1 << 4,
        /// <summary>启用 PreSolve 事件</summary>
        EnablePreSolve    = 1 << 5,
        /// <summary>Sensor 标志 (不参与求解)</summary>
        Sensor            = 1 << 8,
        /// <summary>启用 Sensor 事件发送</summary>
        EnableSensorEvent = 1 << 9,
        /// <summary>启用 Contact 事件发送</summary>
        EnableContactEvent= 1 << 10,
        /// <summary>本帧活跃标记。Phase 1 清零, Phase 2 置位。</summary>
        FrameAlive        = 1 << 16,
    }

    // ╔═══════════════════════════════════════════════════════════════════════╗
    // ║ ContactFields — SoA 字段索引                                        ║
    // ║ 计划: impl-m03b — M03B 完整 SoA 布局                               ║
    // ║ 文档: Docs/Modules/Infrastructure/ContactStore.md §完整 SoA 字段布局 ║
    // ║ 功能: 通过 ContactStore.Block.GetArrayRaw(fieldIndex) 访问对应列     ║
    // ╚═══════════════════════════════════════════════════════════════════════╝

    /// <summary>
    /// Contact SoA 字段索引常量。通过 ContactStore.Block.GetArrayRaw(fieldIndex) 访问。
    /// <para>字段 0: Flags — 生命周期 + 事件标志 (int, 4B, 位定义见 <see cref="ContactFlag"/>);
    /// 字段 1-3: Island 拓扑 (M03A);
    /// 字段 4-5: Body Edge (身份+链表);
    /// 字段 6-7: Material (摩擦/恢复);
    /// 字段 8: Manifolds (碰撞流形 AoS, sizeof(Manifold) per slot);
    /// 字段 9: Caches (GJK warm-start, sizeof(DistanceCache) per slot)。</para>
    /// </summary>
    public static class ContactFields
    {
        /// <summary>Contact 状态标志 (int, 4B)。位定义: <see cref="ContactFlag"/>。
        /// <para>SimFlags(bits 0-7) + ContactFlags(bits 8-15) + FrameAlive(bit 16)。</para></summary>
        public const int Flags = 0;

        /// <summary>Island contact 链表前驱 (int, 4B)。NullIndex(-1) = 链表头。
        /// <para>功能: IslandStore.UnlinkContact/LinkContact 操作。</para></summary>
        public const int IslandPrev = 1;

        /// <summary>Island contact 链表后继 (int, 4B)。NullIndex(-1) = 链表尾。
        /// <para>功能: IslandStore.UnlinkContact/LinkContact 操作。</para></summary>
        public const int IslandNext = 2;

        /// <summary>所属 island ID (int, 4B)。NullIndex(-1) = 未归属。
        /// <para>功能: MergeContactList 更新归属 + SplitSingleIsland 迁移判断。</para></summary>
        public const int IslandId = 3;

        /// <summary>每条 contact 的两端 body EntityIndex (int×2, 8B per slot)。
        /// <para>索引: EdgeBodies[contactId*2+0]=bodyA, EdgeBodies[contactId*2+1]=bodyB。</para>
        /// <para>功能: DFS Split 边遍历 + ConstraintPrepare 读取 body 引用。</para></summary>
        public const int EdgeBodies = 4;

        /// <summary>per-body contact 边链表的下一条 contactKey (int×2, 8B per slot)。
        /// <para>索引: EdgeNextKeys[contactId*2+edgeIndex] = 同 body 的下一条 contactKey。</para>
        /// <para>contactKey 编码: contactId&lt;&lt;1 | edgeIndex。NullIndex(-1) = 链表末端。</para>
        /// <para>功能: DFS Split 边遍历沿 per-body contact 链表前进。</para></summary>
        public const int EdgeNextKeys = 5;

        /// <summary>混合摩擦系数 (long = FP.RawValue, 8B per slot)。
        /// <para>功能: MergeContactsJob 材质混合写入; ConstraintPrepare 读取 → FPW4.Friction。</para></summary>
        public const int Friction = 6;

        /// <summary>混合恢复系数 (long = FP.RawValue, 8B per slot)。
        /// <para>功能: MergeContactsJob 材质混合写入; ApplyRestitution 读取 → 弹性恢复速度。</para></summary>
        public const int Restitution = 7;

        /// <summary>碰撞流形 AoS (Manifold, ~216B per slot)。
        /// <para>功能: MergeContactsJob 写入碰撞结果; Prepare 读取构建 FPW4;
        /// StoreImpulses 写回冲量 (warm start 供下帧)。</para></summary>
        public const int Manifolds = 8;

        /// <summary>GJK warm-start 缓存 (DistanceCache, 8B per slot)。
        /// <para>功能: NarrowPhasePerCellJob 并发只读 TryGetCache; MergeContactsJob 写回。</para></summary>
        public const int Caches = 9;

        /// <summary>PackedContactKey (long, 8B per slot)。64-bit 碰撞键, 与 ContactMap 的 key 一致。
        /// <para>编码: ((long)min(shapeA,shapeB) &lt;&lt; 32) | (uint)max(shapeA,shapeB)。</para>
        /// <para>功能: SweepStale 释放时 O(1) ContactMap.Remove(key), 替代 O(n) 反向查找。</para></summary>
        public const int ContactKey = 10;

        /// <summary>原始 PackedShapeId 对 (int×2, 8B per slot)。保持 ContactCandidate 中的 A/B 顺序。
        /// <para>索引: PackedShapeIds[contactIdx*2+0]=shapeA, PackedShapeIds[contactIdx*2+1]=shapeB。</para>
        /// <para>编码: EntityIndex(24)|SlotIndex(8), 与 BroadPhase OrigPackedShapeIds 一致。</para>
        /// <para>功能: M04 EventCollectionSystem 构造正确的 ShapeHandle (EntityIndex + SlotIndex + Revision 查询)。</para></summary>
        public const int PackedShapeIds = 11;

        /// <summary>SetIndex (byte, 1B per slot)。M06 贡献: Sleep/Wake 时标记 AwakeSet(2) / SleepingSet(3)。
        /// <para>PrepareColoring 仅对 SetIndex == AwakeSet(2) 的 contact 着色 (跳过 sleeping)。</para>
        /// <para>创建时初始化为 AwakeSetIndex(2)。休眠时设为 SleepingSetIndex(3)。唤醒时恢复 AwakeSetIndex(2)。</para>
        /// <para>功能: M06 休眠/唤醒 — contact 状态标记 (不迁移数据, 只翻标记)。</para></summary>
        public const int SetIndex = 12;

        /// <summary>当前字段总数。</summary>
        public const int FieldCount = 13;

        /// <summary>Manifold 结构体字节大小。ManifoldPoint(96B)×2 + FVector2(16B) + int(4B) = 212B → pad to 216B。</summary>
        public const int ManifoldSize = 216;

        /// <summary>DistanceCache 结构体字节大小。ushort(2B) + FixedArray3 byte ×2 (6B) = 8B。</summary>
        public const int DistanceCacheSize = 8;

        /// <summary>
        /// 各字段元素大小数组 (字节)。传入 SideStoreSchema.Create。
        /// <para>布局: [Flags(4), IslandPrev(4), IslandNext(4), IslandId(4),
        /// EdgeBodies(8), EdgeNextKeys(8), Friction(8), Restitution(8),
        /// Manifolds(216), Caches(8), ContactKey(8), PackedShapeIds(8), SetIndex(1)]。</para>
        /// </summary>
        public static readonly int[] ElemSizes = new int[FieldCount]
        {
            sizeof(int),        // 0: Flags (int, 包含 SimFlags+ContactFlags+FrameAlive)
            sizeof(int),        // 1: IslandPrev
            sizeof(int),        // 2: IslandNext
            sizeof(int),        // 3: IslandId
            sizeof(int) * 2,    // 4: EdgeBodies (bodyA + bodyB per contact)
            sizeof(int) * 2,    // 5: EdgeNextKeys (nextKeyA + nextKeyB per contact)
            sizeof(long),       // 6: Friction (FP.RawValue, 8B)
            sizeof(long),       // 7: Restitution (FP.RawValue, 8B)
            ManifoldSize,       // 8: Manifolds (Manifold AoS, 216B)
            DistanceCacheSize,  // 9: Caches (DistanceCache, 8B)
            sizeof(long),       // 10: ContactKey (PackedContactKey, 8B)
            sizeof(int) * 2,    // 11: PackedShapeIds (shapeA + shapeB per contact, 8B)
            sizeof(byte),       // 12: SetIndex (M06: AwakeSet=2 / SleepingSet=3)
        };
    }

    // ╔═══════════════════════════════════════════════════════════════════════╗
    // ║ ContactStore — 接触存储容器                                          ║
    // ║ 计划: impl-m03b — M03B 完整实现                                     ║
    // ║ 文档: Docs/Modules/Infrastructure/ContactStore.md                   ║
    // ║ 功能: FreeList SideStoreBlock + ContactMap, 管理全部活跃碰撞接触     ║
    // ╚═══════════════════════════════════════════════════════════════════════╝

    /// <summary>
    /// 接触存储容器 (对标 Box2D v3 ContactArray + ContactMap)。
    /// <para>FreeList 模式 SideStoreBlock 管理全部 Contact SoA 数据。</para>
    /// <para>NarrowPhase MergeContactsJob 创建/更新, Solver ConstraintPrepare 读取。</para>
    /// <para>数据流: NarrowPhase → MergeContacts → ContactStore ← Prepare → FPW4 → Solve (不再回访)。</para>
    /// </summary>
    public unsafe struct ContactStore : IDisposable
    {
        /// <summary>
        /// Contact SoA 数据块 (FreeList 模式)。
        /// <para>功能: 管理全部 Contact 记录的分配/释放/SoA 访问。字段布局见 <see cref="ContactFields"/>。</para>
        /// </summary>
        public SideStoreBlock Block;

        /// <summary>
        /// Contact 查找表。Key = PackedContactKey (long), Value = ContactStore 内索引。
        /// <para>PackedContactKey 编码: ((long)min(shapeA, shapeB) &lt;&lt; 32) | (uint)max(shapeA, shapeB)。</para>
        /// <para>NarrowPhasePerCellJob 并发只读 (TryGetCache); MergeContactsJob 单线程读写。</para>
        /// </summary>
        public NativeHashMap<long, int> ContactMap;

        // ═══════════════════════════════════════════════════════════════════════
        //  Create / Dispose
        // ═══════════════════════════════════════════════════════════════════════

        /// <summary>
        /// 创建 ContactStore。初始化 FreeList 模式 SideStoreBlock + ContactMap。
        /// <para>功能: 分配 Contact SoA 存储 + HashMap, 初始容量由 PhysicsWorld.Create 传入。</para>
        /// </summary>
        /// <param name="allocator">ChunkAllocator 指针, Block 生命周期内必须有效</param>
        /// <param name="schema">ContactSchema 指针, Flags 必须包含 FreeList | HasSystemFields</param>
        /// <param name="initialCapacity">初始 Contact 容量 (推荐 1024)</param>
        /// <returns>初始化完成的 ContactStore 实例</returns>
        public static ContactStore Create(ChunkAllocator* allocator, SideStoreSchema* schema, int initialCapacity)
        {
            var store = new ContactStore
            {
                Block = SideStoreBlock.Create(allocator, schema, initialCapacity),
                ContactMap = new NativeHashMap<long, int>(initialCapacity, Allocator.Persistent),
            };

            // Island 链表 + 边字段全部初始化为 NullIndex (-1 = 0xFF per byte)。
            UnsafeUtility.MemSet(store.Block.GetArrayRaw(ContactFields.IslandPrev),
                0xFF, sizeof(int) * initialCapacity);
            UnsafeUtility.MemSet(store.Block.GetArrayRaw(ContactFields.IslandNext),
                0xFF, sizeof(int) * initialCapacity);
            UnsafeUtility.MemSet(store.Block.GetArrayRaw(ContactFields.IslandId),
                0xFF, sizeof(int) * initialCapacity);
            UnsafeUtility.MemSet(store.Block.GetArrayRaw(ContactFields.EdgeBodies),
                0xFF, sizeof(int) * 2 * initialCapacity);
            UnsafeUtility.MemSet(store.Block.GetArrayRaw(ContactFields.EdgeNextKeys),
                0xFF, sizeof(int) * 2 * initialCapacity);

            // Manifolds + Caches 零初始化 (PointCount=0, Count=0)
            UnsafeUtility.MemClear(store.Block.GetArrayRaw(ContactFields.Manifolds),
                (long)ContactFields.ManifoldSize * initialCapacity);
            UnsafeUtility.MemClear(store.Block.GetArrayRaw(ContactFields.Caches),
                (long)ContactFields.DistanceCacheSize * initialCapacity);

            return store;
        }

        /// <summary>
        /// 释放 ContactStore 所有原生内存。
        /// <para>功能: 释放 SideStoreBlock + ContactMap 原生容器。</para>
        /// </summary>
        public void Dispose()
        {
            if (ContactMap.IsCreated) ContactMap.Dispose();
            Block.Dispose();
        }

        // ═══════════════════════════════════════════════════════════════════════
        //  Accessor — SoA 字段快速访问
        // ═══════════════════════════════════════════════════════════════════════

        /// <summary>
        /// 获取 Manifold 的 ref 引用 (用于 Prepare 读取 + StoreImpulses 写回)。
        /// <para>功能: 返回 SoA Manifold 数组中指定索引的引用, 零拷贝读写。</para>
        /// </summary>
        /// <param name="contactIdx">Contact 索引 [0, Capacity)</param>
        /// <returns>Manifold 引用 (可读写)</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public ref Manifold GetManifoldRef(int contactIdx)
        {
            Manifold* manifolds = (Manifold*)Block.GetArrayRaw(ContactFields.Manifolds);
            return ref manifolds[contactIdx];
        }

        /// <summary>
        /// 获取 DistanceCache 的 ref 引用 (GJK warm-start 读写)。
        /// <para>功能: NarrowPhase 读取上帧缓存; MergeContacts 写回本帧结果。</para>
        /// </summary>
        /// <param name="contactIdx">Contact 索引 [0, Capacity)</param>
        /// <returns>DistanceCache 引用</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public ref DistanceCache GetCacheRef(int contactIdx)
        {
            DistanceCache* caches = (DistanceCache*)Block.GetArrayRaw(ContactFields.Caches);
            return ref caches[contactIdx];
        }

        // ═══════════════════════════════════════════════════════════════════════
        //  NarrowPhase 接口 — TryGetCache (并发只读)
        //  对应文档: Docs/Modules/Infrastructure/ContactStore.md §TryGetCache
        // ═══════════════════════════════════════════════════════════════════════

        /// <summary>
        /// 查找已有 Contact 的 DistanceCache (GJK warm-start)。
        /// <para>Key = PackedContactKey。若无已有 Contact, 返回 default (Count=0, GJK 从零开始)。</para>
        /// <para>线程安全: 只读访问 ContactMap + Caches 数组, 多个 NarrowPhasePerCellJob 并发安全。</para>
        /// </summary>
        /// <param name="packedShapeIdA">Shape A 的 PackedShapeId</param>
        /// <param name="packedShapeIdB">Shape B 的 PackedShapeId</param>
        /// <returns>DistanceCache (Count=0 表示无缓存)</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public readonly DistanceCache TryGetCache(int packedShapeIdA, int packedShapeIdB)
        {
            int keyA = math.min(packedShapeIdA, packedShapeIdB);
            int keyB = math.max(packedShapeIdA, packedShapeIdB);
            long key = ((long)keyA << 32) | (uint)keyB;

            if (ContactMap.TryGetValue(key, out int contactIdx))
            {
                DistanceCache* caches = (DistanceCache*)Block.GetArrayRaw(ContactFields.Caches);
                return caches[contactIdx];
            }
            return default;
        }

        // ═══════════════════════════════════════════════════════════════════════
        //  MergeContactsJob 接口 — 生命周期管理
        //  对应文档: Docs/Modules/Infrastructure/ContactStore.md §MergeContactsJob
        // ═══════════════════════════════════════════════════════════════════════

        /// <summary>
        /// 清除本帧 FrameAlive 标记 (Phase 1)。将所有 Contact 的 FrameAlive 位清零。
        /// <para>功能: MergeContacts 开始前调用, 标记所有 Contact 为 "本帧未触碰"。
        /// Phase 2 中被触碰到的 Contact 会重新置位。</para>
        /// <para>实现: 遍历 Flags 数组, AND 掉 FrameAlive 位。使用 Capacity 而非 Count,
        /// 因为 FreeList 模式下活跃 slot 不连续, 但位清除对空闲 slot 无害。</para>
        /// </summary>
        public void ClearFrameAliveFlags()
        {
            int* flags = (int*)Block.GetArrayRaw(ContactFields.Flags);
            int capacity = Block.Capacity;
            int mask = ~(int)ContactFlag.FrameAlive;
            for (int i = 0; i < capacity; i++)
                flags[i] &= mask;
        }

        /// <summary>
        /// 按 ContactKey 查找已有 Contact。
        /// <para>ContactKey = ((long)min(shapeA, shapeB) &lt;&lt; 32) | (uint)max(shapeA, shapeB)。</para>
        /// <para>功能: MergeContactsJob Phase 2 判断 "更新" 或 "创建"。</para>
        /// </summary>
        /// <param name="contactKey">64-bit 碰撞键</param>
        /// <param name="index">找到时输出 Contact 索引; 未找到时为 -1</param>
        /// <returns>true = 找到已有 Contact</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool TryFindContact(long contactKey, out int index)
        {
            return ContactMap.TryGetValue(contactKey, out index);
        }

        /// <summary>
        /// 设置 Contact 的 FrameAlive 标记。
        /// <para>功能: MergeContacts Phase 2 中, 被本帧碰撞对触碰到的 Contact 调用此方法保活。</para>
        /// </summary>
        /// <param name="contactIdx">Contact 索引</param>
        /// <param name="alive">true = 本帧活跃</param>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void SetFrameAlive(int contactIdx, bool alive)
        {
            int* flags = (int*)Block.GetArrayRaw(ContactFields.Flags);
            if (alive)
                flags[contactIdx] |= (int)ContactFlag.FrameAlive;
            else
                flags[contactIdx] &= ~(int)ContactFlag.FrameAlive;
        }

        /// <summary>
        /// 更新已有 Contact 的 Manifold + DistanceCache + 材质。
        /// <para>功能: MergeContacts Phase 2 对已有 Contact 写入本帧碰撞结果。
        /// 同时更新 SimFlags 的 Touching/StartedTouching/StoppedTouching 状态转换。</para>
        /// </summary>
        /// <param name="contactIdx">Contact 索引</param>
        /// <param name="manifold">本帧碰撞流形</param>
        /// <param name="cache">GJK warm-start 缓存</param>
        /// <param name="mixedFriction">混合摩擦系数 (FP.RawValue)</param>
        /// <param name="mixedRestitution">混合恢复系数 (FP.RawValue)</param>
        public void UpdateContact(int contactIdx, in Manifold manifold, in DistanceCache cache,
                                  long mixedFriction, long mixedRestitution)
        {
            // 写入碰撞流形
            Manifold* manifolds = (Manifold*)Block.GetArrayRaw(ContactFields.Manifolds);
            manifolds[contactIdx] = manifold;

            // 写入 GJK 缓存
            DistanceCache* caches = (DistanceCache*)Block.GetArrayRaw(ContactFields.Caches);
            caches[contactIdx] = cache;

            // 写入材质
            ((long*)Block.GetArrayRaw(ContactFields.Friction))[contactIdx] = mixedFriction;
            ((long*)Block.GetArrayRaw(ContactFields.Restitution))[contactIdx] = mixedRestitution;

            // 更新 SimFlags: Touching 状态转换
            int* flags = (int*)Block.GetArrayRaw(ContactFields.Flags);
            bool wasTouching = (flags[contactIdx] & (int)ContactFlag.Touching) != 0;
            bool nowTouching = manifold.PointCount > 0;

            if (nowTouching)
                flags[contactIdx] |= (int)ContactFlag.Touching;
            else
                flags[contactIdx] &= ~(int)ContactFlag.Touching;

            if (!wasTouching && nowTouching)
                flags[contactIdx] |= (int)ContactFlag.StartedTouching;
            if (wasTouching && !nowTouching)
                flags[contactIdx] |= (int)ContactFlag.StoppedTouching;

            // 置位 FrameAlive
            flags[contactIdx] |= (int)ContactFlag.FrameAlive;
        }

        /// <summary>
        /// 更新已有 Contact 的元数据 (cache/material/flags), 不覆盖 manifold。
        /// <para>功能: MergeContactsJob 对已有 Contact 先执行 WarmStartMatchPoints 将匹配后
        /// 的 manifold 直接写入 store, 随后仅需更新 cache/material 和 Touching 状态。
        /// 与 UpdateContact 的区别: 不写入 manifold, 从 store 已有的 manifold 读取 PointCount。</para>
        /// </summary>
        /// <param name="contactIdx">Contact 索引</param>
        /// <param name="cache">GJK warm-start 缓存</param>
        /// <param name="mixedFriction">混合摩擦系数 (FP.RawValue)</param>
        /// <param name="mixedRestitution">混合恢复系数 (FP.RawValue)</param>
        public void UpdateContactMeta(int contactIdx, in DistanceCache cache,
                                      long mixedFriction, long mixedRestitution)
        {
            // 写入 GJK 缓存
            DistanceCache* caches = (DistanceCache*)Block.GetArrayRaw(ContactFields.Caches);
            caches[contactIdx] = cache;

            // 写入材质
            ((long*)Block.GetArrayRaw(ContactFields.Friction))[contactIdx] = mixedFriction;
            ((long*)Block.GetArrayRaw(ContactFields.Restitution))[contactIdx] = mixedRestitution;

            // 更新 SimFlags: 从 store manifold 读取 PointCount (WarmStartMatchPoints 已写入)
            Manifold* manifolds = (Manifold*)Block.GetArrayRaw(ContactFields.Manifolds);
            int pointCount = manifolds[contactIdx].PointCount;

            int* flags = (int*)Block.GetArrayRaw(ContactFields.Flags);
            bool wasTouching = (flags[contactIdx] & (int)ContactFlag.Touching) != 0;
            bool nowTouching = pointCount > 0;

            if (nowTouching)
                flags[contactIdx] |= (int)ContactFlag.Touching;
            else
                flags[contactIdx] &= ~(int)ContactFlag.Touching;

            if (!wasTouching && nowTouching)
                flags[contactIdx] |= (int)ContactFlag.StartedTouching;
            if (wasTouching && !nowTouching)
                flags[contactIdx] |= (int)ContactFlag.StoppedTouching;

            // 置位 FrameAlive
            flags[contactIdx] |= (int)ContactFlag.FrameAlive;
        }

        /// <summary>
        /// 创建新 Contact (AllocateOrGrow + 写入全部 SoA 字段 + ContactMap 插入)。
        /// <para>功能: MergeContacts Phase 2 检测到新碰撞对时调用。分配 FreeList 槽位,
        /// 写入 Identity/Manifold/Material/Cache/Flags, 插入 ContactMap。</para>
        /// <para>Island 链表归属 (IslandId/Prev/Next) 由后续 IslandSystem.MergeContactList 处理。</para>
        /// </summary>
        /// <param name="contactKey">64-bit 碰撞键 (已由调用方计算)</param>
        /// <param name="candidate">碰撞候选结果 (Manifold + Material + Cache + PairType + ...)</param>
        /// <returns>新分配的 Contact 索引 (用于后续 Island 链表操作)</returns>
        public int CreateContact(long contactKey, in ContactCandidate candidate)
        {
            int idx = Block.AllocateOrGrow();

            // Group B: Identity (EdgeBodies)
            int* edgeBodies = (int*)Block.GetArrayRaw(ContactFields.EdgeBodies);
            edgeBodies[idx * 2 + 0] = candidate.BodyIndexA;
            edgeBodies[idx * 2 + 1] = candidate.BodyIndexB;

            // Group C: Manifold
            Manifold* manifolds = (Manifold*)Block.GetArrayRaw(ContactFields.Manifolds);
            manifolds[idx] = candidate.Manifold;

            // Group D: Material
            ((long*)Block.GetArrayRaw(ContactFields.Friction))[idx] = candidate.MixedFriction;
            ((long*)Block.GetArrayRaw(ContactFields.Restitution))[idx] = candidate.MixedRestitution;

            // Group E: GJK Cache
            DistanceCache* caches = (DistanceCache*)Block.GetArrayRaw(ContactFields.Caches);
            caches[idx] = candidate.Cache;

            // Group F: Flags (FrameAlive + Touching + ShapeBPFlags → ContactFlag 映射)
            // 事件使能位从双方 Shape 的 ShapeBPFlags 合并 (任一方启用即启用)
            int* flags = (int*)Block.GetArrayRaw(ContactFields.Flags);
            int initFlags = (int)ContactFlag.FrameAlive;
            if (candidate.Manifold.PointCount > 0)
                initFlags |= (int)ContactFlag.Touching | (int)ContactFlag.StartedTouching;
            initFlags |= MapShapeFlagsToContactFlags(candidate.FlagsA, candidate.FlagsB);
            flags[idx] = initFlags;

            // Group G: Island (未归属, 由 IslandSystem.MergeContactList 后续处理)
            ((int*)Block.GetArrayRaw(ContactFields.IslandPrev))[idx] = -1;
            ((int*)Block.GetArrayRaw(ContactFields.IslandNext))[idx] = -1;
            ((int*)Block.GetArrayRaw(ContactFields.IslandId))[idx] = -1;

            // Group H: BodyEdge (初始化为未链接, 由 IslandSystem 后续维护)
            int* edgeNextKeys = (int*)Block.GetArrayRaw(ContactFields.EdgeNextKeys);
            edgeNextKeys[idx * 2 + 0] = -1;
            edgeNextKeys[idx * 2 + 1] = -1;

            // Group I: PackedShapeIds (M04 事件构造 ShapeHandle 所需的原始 Shape 标识)
            int* packedShapeIds = (int*)Block.GetArrayRaw(ContactFields.PackedShapeIds);
            packedShapeIds[idx * 2 + 0] = candidate.PackedShapeIdA;
            packedShapeIds[idx * 2 + 1] = candidate.PackedShapeIdB;

            // ContactKey SoA 持久化 (释放时 O(1) Remove)
            ((long*)Block.GetArrayRaw(ContactFields.ContactKey))[idx] = contactKey;

            // M06: SetIndex 初始化为 AwakeSet(2) — 新创建的 contact 默认 awake
            ((byte*)Block.GetArrayRaw(ContactFields.SetIndex))[idx] = (byte)IslandConstants.AwakeSetIndex;

            // ContactMap 插入
            ContactMap.Add(contactKey, idx);

            return idx;
        }

        /// <summary>
        /// 将双方 Shape 的 ShapeBPFlags 合并映射为 ContactFlag 事件使能位。
        /// <para>功能: M04 事件系统依赖 ContactFlag 中的 EnableContactEvent / EnableHitEvent / EnablePreSolve 位。
        /// 这些位必须在 CreateContact 时从 ContactCandidate.FlagsA/B (ShapeBPFlags) 合并写入。
        /// 语义: 任一方 Shape 启用某事件标志 → 该 contact 启用对应事件。</para>
        /// </summary>
        /// <param name="flagsA">Shape A 的 ShapeBPFlags (byte)</param>
        /// <param name="flagsB">Shape B 的 ShapeBPFlags (byte)</param>
        /// <returns>合并后的 ContactFlag 事件使能位 (int, 仅含事件位)</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static int MapShapeFlagsToContactFlags(byte flagsA, byte flagsB)
        {
            // 合并双方标志: 任一方启用即启用
            int combined = flagsA | flagsB;
            int result = 0;

            // ShapeBPFlags.EnableContactEvents (1<<1) → ContactFlag.EnableContactEvent (1<<10)
            if ((combined & (int)ShapeBPFlags.EnableContactEvents) != 0)
                result |= (int)ContactFlag.EnableContactEvent;

            // ShapeBPFlags.EnableHitEvents (1<<3) → ContactFlag.EnableHitEvent (1<<4)
            if ((combined & (int)ShapeBPFlags.EnableHitEvents) != 0)
                result |= (int)ContactFlag.EnableHitEvent;

            // ShapeBPFlags.EnablePreSolveEvents (1<<4) → ContactFlag.EnablePreSolve (1<<5)
            if ((combined & (int)ShapeBPFlags.EnablePreSolveEvents) != 0)
                result |= (int)ContactFlag.EnablePreSolve;

            return result;
        }

        // ════════════════════════════════════════════════════════════════════
        // SweepStaleContacts 已移至 MergeContactsJob.SweepStaleContactsWithTopology()。
        // 该方法在释放 contact 时需同时从 body edge 链表和 island contact 链表中摘除,
        // 并 MarkDirty island。单纯在 ContactStore 内执行无法访问 IslandStore/BodyCold,
        // 故不再提供无拓扑保护的公开 Sweep 接口, 防止悬空链表引用。
        // ════════════════════════════════════════════════════════════════════

        /// <summary>
        /// O(1) 从 ContactMap 中移除指定 contact 的条目。
        /// <para>功能: SweepStale 释放 Contact 时通过 ContactKey SoA 字段直接获取 key 并 Remove。
        /// 零分配, 零扫描, 符合 M03 零 GC 设计。</para>
        /// </summary>
        /// <param name="contactIdx">要移除的 Contact 索引</param>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void RemoveFromMap(int contactIdx)
        {
            long key = ((long*)Block.GetArrayRaw(ContactFields.ContactKey))[contactIdx];
            ContactMap.Remove(key);
        }

        /// <summary>
        /// 释放指定 Contact (直接按 key 移除, 用于已知 contactKey 的场景)。
        /// <para>功能: DestroyBody 时批量释放该 body 相关的 Contact。</para>
        /// </summary>
        /// <param name="contactIdx">Contact 索引</param>
        /// <param name="contactKey">已知的 64-bit 碰撞键</param>
        public void FreeContact(int contactIdx, long contactKey)
        {
            ContactMap.Remove(contactKey);
            int* flags = (int*)Block.GetArrayRaw(ContactFields.Flags);
            flags[contactIdx] = 0;
            Block.Free(contactIdx);
        }

        /// <summary>
        /// 释放指定 Contact (从 SoA 读取 key, 无需外部传入)。
        /// <para>功能: 通用释放路径, 从 ContactKey SoA 字段获取 key 后调用 ContactMap.Remove。</para>
        /// </summary>
        /// <param name="contactIdx">Contact 索引</param>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void FreeContact(int contactIdx)
        {
            RemoveFromMap(contactIdx);
            int* flags = (int*)Block.GetArrayRaw(ContactFields.Flags);
            flags[contactIdx] = 0;
            Block.Free(contactIdx);
        }

        /// <summary>
        /// 生成 PackedContactKey (静态工具方法)。
        /// <para>功能: 统一 Key 生成逻辑, 确保 min/max 对称性。</para>
        /// </summary>
        /// <param name="packedShapeIdA">Shape A 的 PackedShapeId</param>
        /// <param name="packedShapeIdB">Shape B 的 PackedShapeId</param>
        /// <returns>64-bit ContactKey</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static long MakeContactKey(int packedShapeIdA, int packedShapeIdB)
        {
            int keyA = math.min(packedShapeIdA, packedShapeIdB);
            int keyB = math.max(packedShapeIdA, packedShapeIdB);
            return ((long)keyA << 32) | (uint)keyB;
        }
    }
}
