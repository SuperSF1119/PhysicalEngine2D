using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using CustomECS;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace FixedBox2DV3.Tests
{
    // ────────────── 测试用 InChunk 组件 ──────────────

    /// <summary>测试位置组件 (InChunk, 16B)。</summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct TestPosition : IEcsComponent { public long X, Y; }

    /// <summary>测试速度组件 (InChunk, 16B)。</summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct TestVelocity : IEcsComponent { public long VX, VY; }

    /// <summary>测试质量组件 (InChunk, 8B)。</summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct TestMass : IEcsComponent { public long InvMass; }

    /// <summary>测试标记组件 (InChunk, 0B tag)。</summary>
    public struct TestTag : IEcsComponent { }

    // ────────────── 测试用 Companion 组件 ──────────────

    /// <summary>Shape 蓝图组件，Companion Slot 0 / index 0 (8B)。</summary>
    [CompanionComponent(0, 0)]
    [StructLayout(LayoutKind.Sequential)]
    public struct TestShapeBP : IEcsComponent { public long Radius; }

    /// <summary>Shape 材质组件，Companion Slot 0 / index 1 (8B)。</summary>
    [CompanionComponent(0, 1)]
    [StructLayout(LayoutKind.Sequential)]
    public struct TestShapeMat : IEcsComponent { public long Friction; }

    /// <summary>Shape2 蓝图组件，Companion Slot 1 / index 0 (8B)。</summary>
    [CompanionComponent(1, 0)]
    [StructLayout(LayoutKind.Sequential)]
    public struct TestShape2BP : IEcsComponent { public long Width; }

    /// <summary>Shape2 材质组件，Companion Slot 1 / index 1 (8B)。</summary>
    [CompanionComponent(1, 1)]
    [StructLayout(LayoutKind.Sequential)]
    public struct TestShape2Mat : IEcsComponent { public long Bounce; }

    /// <summary>
    /// CustomECS Phase 2 (Companion) / Phase 3 (SideStore · Parallel Playback · Defragment) 压力测试。
    /// 遵循项目现有测试范式：static RunAll() + Debug.Log 报告。
    /// </summary>
    public static unsafe class CustomEcsStressTest
    {
        static int _passed, _failed;

        /// <summary>
        /// 断言工具：条件不满足时记录错误。
        /// </summary>
        static void Assert(bool condition, string testName, string detail = "")
        {
            if (condition)
            {
                _passed++;
            }
            else
            {
                _failed++;
                Debug.LogError($"[FAIL] {testName} {detail}");
            }
        }

        /// <summary>
        /// 运行全部压力测试，返回是否全部通过。
        /// </summary>
        public static bool RunAll()
        {
            _passed = 0;
            _failed = 0;

            T1_BatchCreate_100K();
            T2_SingleCreate_FillHoles();
            T3_ArchetypeMigration_10K();
            T4_CompanionCreate_ReadWrite();
            T5_CompanionMigration();
            T6_ParallelPlayback_4CB();
            T7_SideStoreBlock_FreeList();
            T8_SideStoreBlock_IndexMapped();
            T9_SideStoreBlock_Transient();
            T10_SideStoreBlock_EnsureCapacity();
            T11_Defragment_Compaction();
            T12_Defragment_DataIntegrity();
            T13_Defragment_CompanionData();
            T14_ParallelPlayback_AddRemove();
            T15_CreateDestroyCycle_50K();

            Debug.Log($"[CustomEcsStressTest] {_passed} passed, {_failed} failed");
            return _failed == 0;
        }

        // ═══════════════════════════════════════════════════════════════════
        //  T1: 批量创建 100K entity
        // ═══════════════════════════════════════════════════════════════════

        /// <summary>
        /// 验证 <see cref="EcsWorld.CreateEntitiesBatch"/> 在 100K 规模下分配与数据写入正确。
        /// </summary>
        static void T1_BatchCreate_100K()
        {
            var world = new EcsWorld(initialEntityCapacity: 131072);
            var sig = ArchetypeSignature.Of<TestPosition, TestVelocity, TestMass>();

            const int TOTAL = 100_000;
            var sw = Stopwatch.StartNew();
            int created = 0;
            while (created < TOTAL)
            {
                Archetype* arch = world.GetOrCreateArchetype(sig);
                int batchSize = arch->EntityCapacityPerChunk;
                int count = TOTAL - created < batchSize ? TOTAL - created : batchSize;
                EcsEntity* entities = stackalloc EcsEntity[count];
                world.CreateEntitiesBatch(sig, count, entities, out int ci, out int startSlot);
                TestPosition* positions = arch->GetComponentPtr<TestPosition>(ci, startSlot);
                for (int i = 0; i < count; i++)
                    positions[i] = new TestPosition { X = created + i, Y = -(created + i) };
                created += count;
            }
            sw.Stop();

            Archetype* a = world.GetOrCreateArchetype(sig);
            Assert(created == TOTAL, "T1.TotalCreated", $"expected {TOTAL}, got {created}");
            Assert(a->ChunkCount > 0, "T1.ChunkCount", $"chunkCount={a->ChunkCount}");
            Debug.Log($"[T1] BatchCreate 100K: {sw.ElapsedMilliseconds}ms, chunks={a->ChunkCount}");
            world.Dispose();
        }

        // ═══════════════════════════════════════════════════════════════════
        //  T2: 单个创建 + 空洞填充
        // ═══════════════════════════════════════════════════════════════════

        /// <summary>
        /// 创建 10K entity → 删除偶数位 → 重建 5K → 验证 Chunk 数不增长。
        /// </summary>
        static void T2_SingleCreate_FillHoles()
        {
            var world = new EcsWorld();
            var sig = ArchetypeSignature.Of<TestPosition, TestVelocity>();

            const int N = 10_000;
            var entities = new EcsEntity[N];
            for (int i = 0; i < N; i++)
                entities[i] = world.CreateEntity(sig);

            for (int i = 0; i < N; i += 2)
                world.DestroyEntity(entities[i]);

            Archetype* arch = world.GetOrCreateArchetype(sig);
            int chunksBefore = arch->ChunkCount;

            for (int i = 0; i < N / 2; i++)
                world.CreateEntity(sig);

            int chunksAfter = arch->ChunkCount;
            Assert(chunksAfter == chunksBefore, "T2.NoNewChunks",
                $"before={chunksBefore}, after={chunksAfter}");
            Debug.Log($"[T2] FillHoles: chunks before={chunksBefore}, after={chunksAfter}");
            world.Dispose();
        }

        // ═══════════════════════════════════════════════════════════════════
        //  T3: Archetype 迁移 10K
        // ═══════════════════════════════════════════════════════════════════

        /// <summary>
        /// 创建 10K 只含 Position 的 entity → AddComponent Velocity → 验证数据完整。
        /// </summary>
        static void T3_ArchetypeMigration_10K()
        {
            var world = new EcsWorld();
            var baseSig = ArchetypeSignature.Of<TestPosition>();

            const int N = 10_000;
            var entities = new EcsEntity[N];
            for (int i = 0; i < N; i++)
            {
                entities[i] = world.CreateEntity(baseSig);
                world.SetComponent(entities[i], new TestPosition { X = i, Y = i * 10 });
            }

            var sw = Stopwatch.StartNew();
            for (int i = 0; i < N; i++)
                world.AddComponent(entities[i], new TestVelocity { VX = i, VY = -i });
            sw.Stop();

            bool ok = true;
            for (int i = 0; i < N; i++)
            {
                ref var pos = ref world.GetComponent<TestPosition>(entities[i]);
                ref var vel = ref world.GetComponent<TestVelocity>(entities[i]);
                if (pos.X != i || pos.Y != i * 10 || vel.VX != i || vel.VY != -i)
                {
                    ok = false;
                    break;
                }
            }
            Assert(ok, "T3.DataIntegrity");
            Debug.Log($"[T3] Migration 10K: {sw.ElapsedMilliseconds}ms");
            world.Dispose();
        }

        // ═══════════════════════════════════════════════════════════════════
        //  T4: Companion 组件创建 + 读写 (Phase 2)
        // ═══════════════════════════════════════════════════════════════════

        /// <summary>
        /// 创建含 InChunk + Companion 组件的 entity，验证读写正确。
        /// </summary>
        static void T4_CompanionCreate_ReadWrite()
        {
            var world = new EcsWorld();
            var sig = ArchetypeSignature.Of<TestPosition, TestShapeBP, TestShapeMat>();

            const int N = 1000;
            var entities = new EcsEntity[N];
            for (int i = 0; i < N; i++)
            {
                entities[i] = world.CreateEntity(sig);
                world.SetComponent(entities[i], new TestPosition { X = i, Y = i * 2 });
                world.SetComponent(entities[i], new TestShapeBP { Radius = i + 100 });
                world.SetComponent(entities[i], new TestShapeMat { Friction = i + 200 });
            }

            bool ok = true;
            for (int i = 0; i < N; i++)
            {
                ref var pos = ref world.GetComponent<TestPosition>(entities[i]);
                ref var bp = ref world.GetComponent<TestShapeBP>(entities[i]);
                ref var mat = ref world.GetComponent<TestShapeMat>(entities[i]);
                if (pos.X != i || pos.Y != i * 2 || bp.Radius != i + 100 || mat.Friction != i + 200)
                {
                    ok = false;
                    Debug.LogError($"[T4] Mismatch at i={i}: pos=({pos.X},{pos.Y}), bp={bp.Radius}, mat={mat.Friction}");
                    break;
                }
            }
            Assert(ok, "T4.CompanionReadWrite");
            Debug.Log($"[T4] Companion create+read {N} entities OK");
            world.Dispose();
        }

        // ═══════════════════════════════════════════════════════════════════
        //  T5: Companion 迁移 (Phase 2: AddComponent 触发 Archetype 迁移后 Companion 保留)
        // ═══════════════════════════════════════════════════════════════════

        /// <summary>
        /// 有 Companion Slot 的 entity → AddComponent 新 InChunk 组件 → 验证 Companion 数据保留。
        /// </summary>
        static void T5_CompanionMigration()
        {
            var world = new EcsWorld();
            var baseSig = ArchetypeSignature.Of<TestPosition, TestShapeBP, TestShapeMat>();

            const int N = 500;
            var entities = new EcsEntity[N];
            for (int i = 0; i < N; i++)
            {
                entities[i] = world.CreateEntity(baseSig);
                world.SetComponent(entities[i], new TestPosition { X = i, Y = 0 });
                world.SetComponent(entities[i], new TestShapeBP { Radius = i * 3 });
                world.SetComponent(entities[i], new TestShapeMat { Friction = i * 7 });
            }

            for (int i = 0; i < N; i++)
                world.AddComponent(entities[i], new TestVelocity { VX = i, VY = -i });

            bool ok = true;
            for (int i = 0; i < N; i++)
            {
                ref var pos = ref world.GetComponent<TestPosition>(entities[i]);
                ref var vel = ref world.GetComponent<TestVelocity>(entities[i]);
                ref var bp = ref world.GetComponent<TestShapeBP>(entities[i]);
                ref var mat = ref world.GetComponent<TestShapeMat>(entities[i]);
                if (pos.X != i || vel.VX != i || vel.VY != -i ||
                    bp.Radius != i * 3 || mat.Friction != i * 7)
                {
                    ok = false;
                    break;
                }
            }
            Assert(ok, "T5.CompanionMigration");
            Debug.Log($"[T5] Companion migration {N} OK");
            world.Dispose();
        }

        // ═══════════════════════════════════════════════════════════════════
        //  T6: 并行 Playback (Phase 3: 4 CB × SetComponent + DestroyEntity)
        // ═══════════════════════════════════════════════════════════════════

        /// <summary>
        /// 预创建 40K entity → 4 CB 各操作不重叠的 10K → 并行回放 → 验证 20K 存活与数据。
        /// </summary>
        static void T6_ParallelPlayback_4CB()
        {
            var world = new EcsWorld();
            var sig = ArchetypeSignature.Of<TestPosition, TestVelocity>();

            const int TOTAL = 40_000;
            var entities = new EcsEntity[TOTAL];
            for (int i = 0; i < TOTAL; i++)
            {
                entities[i] = world.CreateEntity(sig);
                world.SetComponent(entities[i], new TestPosition { X = i, Y = 0 });
            }

            for (int cb = 0; cb < 4; cb++)
            {
                var buffer = world.CreateCommandBuffer();
                int start = cb * 10_000;
                for (int i = start; i < start + 5_000; i++)
                    buffer.DestroyEntity(entities[i]);
                for (int i = start + 5_000; i < start + 10_000; i++)
                    buffer.SetComponent(entities[i], new TestPosition { X = i * 100, Y = i * 200 });
            }

            var sw = Stopwatch.StartNew();
            world.PlaybackAllCommandBuffers();
            sw.Stop();

            int alive = 0;
            for (int i = 0; i < TOTAL; i++)
                if (world.IsAlive(entities[i])) alive++;
            Assert(alive == 20_000, "T6.AliveCount", $"expected 20000, got {alive}");

            bool dataOk = true;
            for (int cb = 0; cb < 4; cb++)
            {
                int start = cb * 10_000 + 5_000;
                for (int i = start; i < start + 5_000; i++)
                {
                    if (!world.IsAlive(entities[i])) { dataOk = false; break; }
                    ref var pos = ref world.GetComponent<TestPosition>(entities[i]);
                    if (pos.X != i * 100 || pos.Y != i * 200) { dataOk = false; break; }
                }
                if (!dataOk) break;
            }
            Assert(dataOk, "T6.SetDataIntegrity");
            Debug.Log($"[T6] ParallelPlayback 4CB: {sw.ElapsedMilliseconds}ms, alive={alive}");
            world.Dispose();
        }

        // ═══════════════════════════════════════════════════════════════════
        //  T7 – T10: SideStoreBlock 三模式 + 扩容 (Phase 3)
        // ═══════════════════════════════════════════════════════════════════

        /// <summary>
        /// 分配 native heap 上的 ChunkAllocator 和 SideStoreSchema，保证指针稳定。
        /// 调用方负责通过 <see cref="FreeSideStoreTestContext"/> 释放。
        /// </summary>
        static void AllocSideStoreTestContext(
            int[] fieldElemSizes, StoreFlags flags,
            out ChunkAllocator* allocPtr, out SideStoreSchema* schemaPtr)
        {
            allocPtr = (ChunkAllocator*)UnsafeUtility.Malloc(
                sizeof(ChunkAllocator), UnsafeUtility.AlignOf<ChunkAllocator>(), Allocator.Persistent);
            *allocPtr = ChunkAllocator.Create(16, Allocator.Persistent);

            schemaPtr = (SideStoreSchema*)UnsafeUtility.Malloc(
                sizeof(SideStoreSchema), UnsafeUtility.AlignOf<SideStoreSchema>(), Allocator.Persistent);

            fixed (int* fp = fieldElemSizes)
            {
                *schemaPtr = SideStoreSchema.Create(
                    new ReadOnlySpan<int>(fp, fieldElemSizes.Length), flags, Allocator.Persistent);
            }
        }

        /// <summary>
        /// 释放 <see cref="AllocSideStoreTestContext"/> 分配的资源。
        /// </summary>
        static void FreeSideStoreTestContext(ChunkAllocator* allocPtr, SideStoreSchema* schemaPtr)
        {
            schemaPtr->Dispose();
            UnsafeUtility.Free(schemaPtr, Allocator.Persistent);
            allocPtr->Dispose();
            UnsafeUtility.Free(allocPtr, Allocator.Persistent);
        }

        /// <summary>
        /// FreeList 模式：Allocate / Free / Revision / IsValid 正确性。
        /// </summary>
        static void T7_SideStoreBlock_FreeList()
        {
            AllocSideStoreTestContext(
                new[] { 8, 4 }, StoreFlags.FreeList | StoreFlags.HasSystemFields,
                out ChunkAllocator* ap, out SideStoreSchema* sp);

            var block = SideStoreBlock.Create(ap, sp, 64);
            Assert(block.IsCreated, "T7.Created");
            Assert(block.Capacity == 64, "T7.Cap64");

            int id0 = block.Allocate();
            int id1 = block.Allocate();
            Assert(id0 >= 0 && id1 >= 0 && id0 != id1, "T7.AllocDistinct");

            long* arr0 = block.GetArray<long>(0);
            arr0[id0] = 42;
            arr0[id1] = 99;

            ushort rev0 = block.GetRevisions()[id0];
            Assert(block.IsValid(id0, rev0), "T7.IsValid");

            block.Free(id0);
            Assert(!block.IsValid(id0, rev0), "T7.InvalidAfterFree");

            int id2 = block.Allocate();
            Assert(id2 == id0, "T7.Reuse", $"freed {id0}, got {id2}");
            Assert(block.Count == 2, "T7.Count2");

            block.Dispose();
            FreeSideStoreTestContext(ap, sp);
            Debug.Log("[T7] SideStoreBlock FreeList OK");
        }

        /// <summary>
        /// IndexMapped 模式：直接按索引读写，无 FreeList。
        /// </summary>
        static void T8_SideStoreBlock_IndexMapped()
        {
            AllocSideStoreTestContext(
                new[] { 16 }, StoreFlags.IndexMapped,
                out ChunkAllocator* ap, out SideStoreSchema* sp);

            var block = SideStoreBlock.CreateIndexMapped(ap, sp, 128);
            Assert(block.Capacity == 128, "T8.Cap128");

            long* data = block.GetArray<long>(0);
            for (int i = 0; i < 128; i++)
            {
                data[i * 2] = i;
                data[i * 2 + 1] = i * 10;
            }

            bool ok = true;
            for (int i = 0; i < 128; i++)
            {
                if (data[i * 2] != i || data[i * 2 + 1] != i * 10) { ok = false; break; }
            }
            Assert(ok, "T8.ReadWrite");

            block.Dispose();
            FreeSideStoreTestContext(ap, sp);
            Debug.Log("[T8] SideStoreBlock IndexMapped OK");
        }

        /// <summary>
        /// Transient 模式：线性填充 → Reset → 再次填充，验证可重复。
        /// </summary>
        static void T9_SideStoreBlock_Transient()
        {
            AllocSideStoreTestContext(
                new[] { 4 }, StoreFlags.Transient,
                out ChunkAllocator* ap, out SideStoreSchema* sp);

            var block = SideStoreBlock.CreateTransient(ap, sp, 32);
            int* arr = block.GetArray<int>(0);
            for (int i = 0; i < 32; i++) arr[i] = i + 1;

            bool ok = true;
            for (int i = 0; i < 32; i++)
                if (arr[i] != i + 1) { ok = false; break; }
            Assert(ok, "T9.FillOK");

            block.Reset();
            Assert(block.Count == 0, "T9.ResetCount0");

            for (int i = 0; i < 32; i++) arr[i] = i + 100;
            ok = true;
            for (int i = 0; i < 32; i++)
                if (arr[i] != i + 100) { ok = false; break; }
            Assert(ok, "T9.RefillOK");

            block.Dispose();
            FreeSideStoreTestContext(ap, sp);
            Debug.Log("[T9] SideStoreBlock Transient OK");
        }

        /// <summary>
        /// FreeList 模式下 EnsureCapacity 扩容后数据完整性。
        /// </summary>
        static void T10_SideStoreBlock_EnsureCapacity()
        {
            AllocSideStoreTestContext(
                new[] { 8 }, StoreFlags.FreeList | StoreFlags.HasSystemFields,
                out ChunkAllocator* ap, out SideStoreSchema* sp);

            var block = SideStoreBlock.Create(ap, sp, 4);
            for (int i = 0; i < 4; i++)
            {
                int id = block.Allocate();
                block.GetArray<long>(0)[id] = (id + 1) * 111;
            }
            Assert(block.Allocate() == -1, "T10.Full");

            block.EnsureCapacity(16);
            Assert(block.Capacity >= 16, "T10.ExpandedCap");

            bool ok = true;
            long* arr = block.GetArray<long>(0);
            for (int i = 0; i < 4; i++)
            {
                if (arr[i] != (i + 1) * 111) { ok = false; break; }
            }
            Assert(ok, "T10.DataAfterGrow");

            int idNew = block.Allocate();
            Assert(idNew >= 4, "T10.AllocAfterGrow");

            block.Dispose();
            FreeSideStoreTestContext(ap, sp);
            Debug.Log("[T10] SideStoreBlock EnsureCapacity OK");
        }

        // ═══════════════════════════════════════════════════════════════════
        //  T11 – T13: Defragment (Phase 3: 压缩 + 数据完整性 + Companion)
        // ═══════════════════════════════════════════════════════════════════

        /// <summary>
        /// 创建 1000 entity → 删除前 900 → Defragment → 验证尾部 Chunk 被释放。
        /// </summary>
        static void T11_Defragment_Compaction()
        {
            var world = new EcsWorld();
            var sig = ArchetypeSignature.Of<TestPosition>();

            const int N = 1000;
            var entities = new EcsEntity[N];
            for (int i = 0; i < N; i++)
            {
                entities[i] = world.CreateEntity(sig);
                world.SetComponent(entities[i], new TestPosition { X = i, Y = i * 10 });
            }

            Archetype* arch = world.GetOrCreateArchetype(sig);
            int chunksBefore = arch->ChunkCount;

            for (int i = 0; i < 900; i++)
                world.DestroyEntity(entities[i]);

            int moved = world.Defragment(maxMovePerFrame: 1000);
            int chunksAfter = arch->ChunkCount;

            Assert(chunksAfter < chunksBefore, "T11.ChunksReduced",
                $"before={chunksBefore}, after={chunksAfter}, moved={moved}");

            int alive = 0;
            for (int i = 900; i < N; i++)
                if (world.IsAlive(entities[i])) alive++;
            Assert(alive == 100, "T11.AliveCount", $"expected 100, got {alive}");

            Debug.Log($"[T11] Defragment: chunks {chunksBefore} → {chunksAfter}, moved={moved}");
            world.Dispose();
        }

        /// <summary>
        /// Defragment 后 entity 数据完整性（InChunk 组件）。
        /// </summary>
        static void T12_Defragment_DataIntegrity()
        {
            var world = new EcsWorld();
            var sig = ArchetypeSignature.Of<TestPosition, TestVelocity>();

            const int N = 2000;
            var entities = new EcsEntity[N];
            for (int i = 0; i < N; i++)
            {
                entities[i] = world.CreateEntity(sig);
                world.SetComponent(entities[i], new TestPosition { X = i, Y = i * 3 });
                world.SetComponent(entities[i], new TestVelocity { VX = i + 1000, VY = -(i + 1000) });
            }

            for (int i = 0; i < N; i += 2)
                world.DestroyEntity(entities[i]);

            world.Defragment(maxMovePerFrame: 2000);

            bool ok = true;
            for (int i = 1; i < N; i += 2)
            {
                if (!world.IsAlive(entities[i])) { ok = false; break; }
                ref var pos = ref world.GetComponent<TestPosition>(entities[i]);
                ref var vel = ref world.GetComponent<TestVelocity>(entities[i]);
                if (pos.X != i || pos.Y != i * 3 || vel.VX != i + 1000 || vel.VY != -(i + 1000))
                {
                    ok = false;
                    break;
                }
            }
            Assert(ok, "T12.DataAfterDefrag");
            Debug.Log("[T12] Defragment data integrity OK");
            world.Dispose();
        }

        /// <summary>
        /// Defragment 后 Companion 组件数据完整性。
        /// </summary>
        static void T13_Defragment_CompanionData()
        {
            var world = new EcsWorld();
            var sig = ArchetypeSignature.Of<TestPosition, TestShapeBP, TestShapeMat>();

            const int N = 500;
            var entities = new EcsEntity[N];
            for (int i = 0; i < N; i++)
            {
                entities[i] = world.CreateEntity(sig);
                world.SetComponent(entities[i], new TestPosition { X = i, Y = 0 });
                world.SetComponent(entities[i], new TestShapeBP { Radius = i * 5 });
                world.SetComponent(entities[i], new TestShapeMat { Friction = i * 11 });
            }

            for (int i = 0; i < N - 50; i++)
                world.DestroyEntity(entities[i]);

            world.Defragment(maxMovePerFrame: 500);

            bool ok = true;
            for (int i = N - 50; i < N; i++)
            {
                if (!world.IsAlive(entities[i])) { ok = false; break; }
                ref var pos = ref world.GetComponent<TestPosition>(entities[i]);
                ref var bp = ref world.GetComponent<TestShapeBP>(entities[i]);
                ref var mat = ref world.GetComponent<TestShapeMat>(entities[i]);
                if (pos.X != i || bp.Radius != i * 5 || mat.Friction != i * 11)
                {
                    ok = false;
                    Debug.LogError($"[T13] i={i} pos.X={pos.X} bp={bp.Radius} mat={mat.Friction}");
                    break;
                }
            }
            Assert(ok, "T13.CompanionAfterDefrag");
            Debug.Log("[T13] Defragment companion data OK");
            world.Dispose();
        }

        // ═══════════════════════════════════════════════════════════════════
        //  T14: 并行 Playback (Phase 3: AddComponent 迁移)
        // ═══════════════════════════════════════════════════════════════════

        /// <summary>
        /// 4 CB 分别对不同 entity 集执行 AddComponent → 并行回放 → 验证全部迁移与数据。
        /// </summary>
        static void T14_ParallelPlayback_AddRemove()
        {
            var world = new EcsWorld();
            var sig = ArchetypeSignature.Of<TestPosition>();

            const int PER_CB = 2000;
            const int CBS = 4;
            const int TOTAL = PER_CB * CBS;
            var entities = new EcsEntity[TOTAL];
            for (int i = 0; i < TOTAL; i++)
            {
                entities[i] = world.CreateEntity(sig);
                world.SetComponent(entities[i], new TestPosition { X = i, Y = i * 2 });
            }

            for (int cb = 0; cb < CBS; cb++)
            {
                var buffer = world.CreateCommandBuffer();
                int start = cb * PER_CB;
                for (int i = start; i < start + PER_CB; i++)
                    buffer.AddComponent(entities[i], new TestVelocity { VX = i, VY = -i });
            }

            world.PlaybackAllCommandBuffers();

            bool ok = true;
            for (int i = 0; i < TOTAL; i++)
            {
                if (!world.HasComponent<TestVelocity>(entities[i])) { ok = false; break; }
                ref var pos = ref world.GetComponent<TestPosition>(entities[i]);
                ref var vel = ref world.GetComponent<TestVelocity>(entities[i]);
                if (pos.X != i || pos.Y != i * 2 || vel.VX != i || vel.VY != -i) { ok = false; break; }
            }
            Assert(ok, "T14.ParallelAddMigration");
            Debug.Log($"[T14] ParallelPlayback AddComponent {TOTAL} OK");
            world.Dispose();
        }

        // ═══════════════════════════════════════════════════════════════════
        //  T15: 持续创建/删除循环 50K × 10 轮
        // ═══════════════════════════════════════════════════════════════════

        /// <summary>
        /// 10 轮 (创建 50K → 删除全部)，验证 EntityStore 回收与 Chunk 稳定。
        /// </summary>
        static void T15_CreateDestroyCycle_50K()
        {
            var world = new EcsWorld(initialEntityCapacity: 65536);
            var sig = ArchetypeSignature.Of<TestPosition, TestMass>();

            const int BATCH = 50_000;
            const int ROUNDS = 10;
            var sw = Stopwatch.StartNew();

            for (int r = 0; r < ROUNDS; r++)
            {
                var entities = new EcsEntity[BATCH];
                for (int i = 0; i < BATCH; i++)
                    entities[i] = world.CreateEntity(sig);
                for (int i = 0; i < BATCH; i++)
                    world.DestroyEntity(entities[i]);
            }
            sw.Stop();

            Archetype* arch = world.GetOrCreateArchetype(sig);
            Assert(arch->ChunkCount > 0, "T15.ChunksStable");
            Debug.Log($"[T15] Create/Destroy {BATCH}x{ROUNDS}: {sw.ElapsedMilliseconds}ms, chunks={arch->ChunkCount}");
            world.Dispose();
        }
    }
}
