using System;
using System.Runtime.CompilerServices;
using Unity.Burst;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Jobs;

namespace CustomECS
{
    /// <summary>
    /// 并行命令缓冲回放 Job：每个 index 对应一个 <see cref="EcsCommandBuffer"/>，由 Unity Job System 的
    /// Worker 线程并行执行。
    /// 要求主线程先调用 <see cref="EcsWorld.PreScanCommandBuffersForParallel"/> 保证所有目标 Archetype / 转换边
    /// 已在 <see cref="EcsWorld"/> 中注册。
    /// </summary>
    /// <remarks>
    /// 并发正确性约束：
    /// * <see cref="ChunkAllocator"/> 通过内部自旋锁串行化 Allocate/AllocateCompanion/Release。
    /// * <see cref="Archetype.AllocSingle"/> 内部 SlotAllocator 采用线程局部缓存 + CAS，Chunk 新增走 Archetype 自旋锁。
    /// * <see cref="EntityStore"/> 的 Alloc/Free 基于 Treiber stack，lock-free。
    /// * 不同 CB 不应操作同一 entity，调用方需保证。
    /// </remarks>
    [BurstCompile]
    internal unsafe struct ParallelPlaybackJob : IJobParallelFor
    {
        /// <summary>
        /// 长度为 <see cref="Count"/> 的回放数据数组：每项含字节流指针与末尾位置。
        /// </summary>
        [NativeDisableUnsafePtrRestriction] public CBPlaybackData* CBs;

        /// <summary>CB 数量（= <see cref="IJobParallelFor"/> 的迭代总数）。</summary>
        public int Count;

        /// <summary>全局 EntityStore 指针（稳定分配于非托管堆）。</summary>
        [NativeDisableUnsafePtrRestriction] public EntityStore* EntityStore;

        /// <summary>Archetype 数组基指针（指向 EcsWorld._archetypes.Ptr，PreScan 后不得扩容）。</summary>
        [NativeDisableUnsafePtrRestriction] public Archetype* Archetypes;

        /// <summary>快照时的 Archetype 数量，用于 <see cref="FindArchetypeIndex"/> 的线性查表。</summary>
        public int ArchetypeCount;

        /// <summary>共享 ChunkAllocator 指针（内部自旋锁保证线程安全）。</summary>
        [NativeDisableUnsafePtrRestriction] public ChunkAllocator* ChunkAllocator;

        /// <summary>Unity 注入的 Worker 线程索引，用于 <see cref="ChunkSlotAllocator"/> 的线程局部缓存。</summary>
        [NativeSetThreadIndex] private int _threadIndex;

        /// <summary>
        /// 由 Unity Job System 按每个 CB 一次调用；顺序解析字节流并就地执行结构变更。
        /// </summary>
        /// <param name="cbIndex">CommandBuffer 数组中的索引。</param>
        public void Execute(int cbIndex)
        {
            if ((uint)cbIndex >= (uint)Count) return;
            byte* buffer = CBs[cbIndex].Buffer;
            int end = CBs[cbIndex].Position;
            int pos = 0;
            while (pos < end)
            {
                EcsCmdType cmd = (EcsCmdType)buffer[pos];
                switch (cmd)
                {
                    case EcsCmdType.CreateEntity:
                        pos = ExecuteCreateEntity(buffer, pos);
                        break;
                    case EcsCmdType.DestroyEntity:
                        pos = ExecuteDestroyEntity(buffer, pos);
                        break;
                    case EcsCmdType.AddComponent:
                        pos = ExecuteAddComponent(buffer, pos);
                        break;
                    case EcsCmdType.RemoveComponent:
                        pos = ExecuteRemoveComponent(buffer, pos);
                        break;
                    case EcsCmdType.SetComponent:
                        pos = ExecuteSetComponent(buffer, pos);
                        break;
                    default:
                        return;
                }
            }
        }

        /// <summary>
        /// 解析并执行 CreateEntity 命令，完成 EntityStore.Alloc + Archetype 分配。
        /// </summary>
        /// <param name="buffer">字节流基址。</param>
        /// <param name="pos">命令起始偏移。</param>
        /// <returns>下一命令起始偏移。</returns>
        private int ExecuteCreateEntity(byte* buffer, int pos)
        {
            var sig = *(ArchetypeSignature*)(buffer + pos + 4);
            int archIdx = FindArchetypeIndex(sig);
            if (archIdx < 0) return pos + 36;
            EcsEntity entity = EntityStore->Alloc();
            Archetype* arch = Archetypes + archIdx;
            arch->AllocSingle(entity.Index, _threadIndex, ChunkAllocator, EntityStore);
            return pos + 36;
        }

        /// <summary>
        /// 解析并执行 DestroyEntity 命令：SoftDelete + EntityStore.Free。
        /// </summary>
        /// <param name="buffer">字节流基址。</param>
        /// <param name="pos">命令起始偏移。</param>
        /// <returns>下一命令起始偏移。</returns>
        private int ExecuteDestroyEntity(byte* buffer, int pos)
        {
            EcsEntity entity = *(EcsEntity*)(buffer + pos + 4);
            EntityInfo* info = EntityStore->GetInfo(entity);
            if (info != null && info->ArchetypeIndex >= 0)
            {
                Archetype* arch = Archetypes + info->ArchetypeIndex;
                arch->SoftDelete(info->ChunkIndex, info->RowInChunk);
                EntityStore->Free(entity);
            }
            return pos + 8;
        }

        /// <summary>
        /// 解析并执行 AddComponent 命令：若已拥有则退化为 Set；否则迁移到缓存的目标 Archetype。
        /// </summary>
        /// <param name="buffer">字节流基址。</param>
        /// <param name="pos">命令起始偏移。</param>
        /// <returns>下一命令起始偏移。</returns>
        private int ExecuteAddComponent(byte* buffer, int pos)
        {
            ushort bitIndex = *(ushort*)(buffer + pos + 2);
            EcsEntity entity = *(EcsEntity*)(buffer + pos + 4);
            ushort dataSize = *(ushort*)(buffer + pos + 8);
            void* dataPtr = buffer + pos + 12;
            int next = pos + 12 + Align4(dataSize);

            EntityInfo* info = EntityStore->GetInfo(entity);
            if (info == null || info->ArchetypeIndex < 0) return next;
            Archetype* srcArch = Archetypes + info->ArchetypeIndex;
            if (srcArch->Signature.Has(bitIndex))
            {
                WriteComponent(srcArch, info->ChunkIndex, info->RowInChunk, bitIndex, dataPtr, dataSize);
                return next;
            }
            int dstArchIdx = srcArch->GetAddTarget(bitIndex);
            if (dstArchIdx < 0) return next;
            Archetype* dstArch = Archetypes + dstArchIdx;
            int srcCi = info->ChunkIndex;
            int srcRow = info->RowInChunk;
            var (dstCi, dstSlot) = dstArch->AllocSingle(
                entity.Index, _threadIndex, ChunkAllocator, EntityStore);

            MigrateInChunkData(srcArch, srcCi, srcRow, dstArch, dstCi, dstSlot, entity.Index);
            MigrateCompanionData(srcArch, srcCi, srcRow, dstArch, dstCi, dstSlot);
            WriteComponent(dstArch, dstCi, dstSlot, bitIndex, dataPtr, dataSize);
            srcArch->SoftDelete(srcCi, srcRow);
            return next;
        }

        /// <summary>
        /// 解析并执行 RemoveComponent 命令：迁移共有字段后软删除源槽。
        /// </summary>
        /// <param name="buffer">字节流基址。</param>
        /// <param name="pos">命令起始偏移。</param>
        /// <returns>下一命令起始偏移。</returns>
        private int ExecuteRemoveComponent(byte* buffer, int pos)
        {
            ushort bitIndex = *(ushort*)(buffer + pos + 2);
            EcsEntity entity = *(EcsEntity*)(buffer + pos + 4);
            int next = pos + 8;

            EntityInfo* info = EntityStore->GetInfo(entity);
            if (info == null || info->ArchetypeIndex < 0) return next;
            Archetype* srcArch = Archetypes + info->ArchetypeIndex;
            if (!srcArch->Signature.Has(bitIndex)) return next;
            int dstArchIdx = srcArch->GetRemoveTarget(bitIndex);
            if (dstArchIdx < 0) return next;
            Archetype* dstArch = Archetypes + dstArchIdx;
            int srcCi = info->ChunkIndex;
            int srcRow = info->RowInChunk;
            var (dstCi, dstSlot) = dstArch->AllocSingle(
                entity.Index, _threadIndex, ChunkAllocator, EntityStore);

            MigrateInChunkData(srcArch, srcCi, srcRow, dstArch, dstCi, dstSlot, entity.Index);
            MigrateCompanionData(srcArch, srcCi, srcRow, dstArch, dstCi, dstSlot);
            srcArch->SoftDelete(srcCi, srcRow);
            return next;
        }

        /// <summary>
        /// 解析并执行 SetComponent 命令：直接写入当前 Archetype 对应 InChunk / Companion 位置。
        /// </summary>
        /// <param name="buffer">字节流基址。</param>
        /// <param name="pos">命令起始偏移。</param>
        /// <returns>下一命令起始偏移。</returns>
        private int ExecuteSetComponent(byte* buffer, int pos)
        {
            ushort bitIndex = *(ushort*)(buffer + pos + 2);
            EcsEntity entity = *(EcsEntity*)(buffer + pos + 4);
            ushort dataSize = *(ushort*)(buffer + pos + 8);
            void* dataPtr = buffer + pos + 12;
            int next = pos + 12 + Align4(dataSize);

            EntityInfo* info = EntityStore->GetInfo(entity);
            if (info == null || info->ArchetypeIndex < 0) return next;
            Archetype* arch = Archetypes + info->ArchetypeIndex;
            WriteComponent(arch, info->ChunkIndex, info->RowInChunk, bitIndex, dataPtr, dataSize);
            return next;
        }

        /// <summary>
        /// 在 (arch, chunkIndex, row) 位置写入 bitIndex 对应组件。根据 InChunk / Companion 分派不同路径。
        /// </summary>
        /// <param name="arch">目标 Archetype 指针。</param>
        /// <param name="chunkIndex">目标 Chunk 索引。</param>
        /// <param name="row">目标槽号。</param>
        /// <param name="bitIndex">组件 bitIndex。</param>
        /// <param name="data">数据源指针。</param>
        /// <param name="size">数据字节数（0 表示无数据，tag 组件）。</param>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static void WriteComponent(
            Archetype* arch, int chunkIndex, int row, int bitIndex,
            void* data, int size)
        {
            if (size <= 0) return;
            if (arch->IsCompanionComponent(bitIndex))
            {
                var (slotIdx, _) = arch->GetCompanionMapping(bitIndex);
                if (((arch->CompanionSlotMask >> slotIdx) & 1u) == 0) return;
                var chunk = arch->GetChunk(chunkIndex);
                byte* companion = chunk.GetCompanionSlot(slotIdx);
                if (companion == null) return;
                var entry = arch->FindCompanionLayoutByBitIndex(bitIndex);
                if (entry.BitIndex < 0) return;
                UnsafeUtility.MemCpy(companion + entry.Offset + row * size, data, size);
            }
            else
            {
                int off = arch->GetComponentOffset(bitIndex);
                if (off < 0) return;
                var chunk = arch->GetChunk(chunkIndex);
                UnsafeUtility.MemCpy(chunk.Buffer + off + row * size, data, size);
            }
        }

        /// <summary>
        /// 将 src (chunkIndex, row) 处所有与 dst 共有的 InChunk 组件拷贝到 dst (dstCi, dstSlot)，
        /// 并写入目标 EntityIndices。
        /// </summary>
        /// <param name="srcArch">源 Archetype。</param>
        /// <param name="srcCi">源 Chunk 索引。</param>
        /// <param name="srcRow">源槽号。</param>
        /// <param name="dstArch">目标 Archetype。</param>
        /// <param name="dstCi">目标 Chunk 索引。</param>
        /// <param name="dstSlot">目标槽号。</param>
        /// <param name="entityIndex">目标 entity index。</param>
        private static void MigrateInChunkData(
            Archetype* srcArch, int srcCi, int srcRow,
            Archetype* dstArch, int dstCi, int dstSlot, int entityIndex)
        {
            int sharedCount = 0;
            int* srcOffsets = stackalloc int[srcArch->ComponentCount];
            int* dstOffsets = stackalloc int[srcArch->ComponentCount];
            int* sizes = stackalloc int[srcArch->ComponentCount];
            for (int i = 0; i < srcArch->ComponentCount; i++)
            {
                int bi = srcArch->ComponentBitIndices[i];
                int dstLocal = dstArch->GetComponentLocalIndex(bi);
                if (dstLocal < 0) continue;
                srcOffsets[sharedCount] = srcArch->ComponentOffsets[i];
                dstOffsets[sharedCount] = dstArch->ComponentOffsets[dstLocal];
                sizes[sharedCount] = srcArch->ComponentSizes[i];
                sharedCount++;
            }
            var srcChunk = srcArch->GetChunk(srcCi);
            var dstChunk = dstArch->GetChunk(dstCi);
            dstChunk.CopySlotFrom(
                srcChunk, srcRow, dstSlot, entityIndex,
                srcOffsets, dstOffsets, sizes, sharedCount,
                dstArch->AliveMaskBytesPerChunk);
        }

        /// <summary>
        /// 按 srcArch/dstArch CompanionSlotMask 的交集逐 Slot、逐组件拷贝 Companion 数据。
        /// 依赖 Phase 2 约束：所有占用 Slot 共享同一布局。
        /// </summary>
        /// <param name="srcArch">源 Archetype。</param>
        /// <param name="srcCi">源 Chunk 索引。</param>
        /// <param name="srcRow">源槽号。</param>
        /// <param name="dstArch">目标 Archetype。</param>
        /// <param name="dstCi">目标 Chunk 索引。</param>
        /// <param name="dstSlot">目标槽号。</param>
        private static void MigrateCompanionData(
            Archetype* srcArch, int srcCi, int srcRow,
            Archetype* dstArch, int dstCi, int dstSlot)
        {
            uint sharedMask = srcArch->CompanionSlotMask & dstArch->CompanionSlotMask;
            if (sharedMask == 0) return;
            if (srcArch->CompanionComponentsPerSlot == 0 || dstArch->CompanionComponentsPerSlot == 0) return;
            var srcChunk = srcArch->GetChunk(srcCi);
            var dstChunk = dstArch->GetChunk(dstCi);
            for (int s = 0; s < Archetype.MaxCompanionSlots; s++)
            {
                if (((sharedMask >> s) & 1u) == 0) continue;
                byte* srcComp = srcChunk.GetCompanionSlot(s);
                byte* dstComp = dstChunk.GetCompanionSlot(s);
                if (srcComp == null || dstComp == null) continue;
                for (int i = 0; i < srcArch->CompanionComponentsPerSlot; i++)
                {
                    var srcEntry = srcArch->CompanionLayouts[i];
                    if (srcEntry.BitIndex < 0) continue;
                    var dstEntry = dstArch->FindCompanionLayoutByBitIndex(srcEntry.BitIndex);
                    if (dstEntry.BitIndex < 0) continue;
                    int size = srcEntry.Size;
                    UnsafeUtility.MemCpy(
                        dstComp + dstEntry.Offset + dstSlot * size,
                        srcComp + srcEntry.Offset + srcRow * size,
                        size);
                }
            }
        }

        /// <summary>
        /// 线性扫描 Archetypes 数组，匹配签名；Burst 下 4 个 ulong 等值比较远快于 256bit 哈希。
        /// </summary>
        /// <param name="sig">要查找的签名。</param>
        /// <returns>匹配索引；未找到返回 -1。</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private int FindArchetypeIndex(in ArchetypeSignature sig)
        {
            for (int i = 0; i < ArchetypeCount; i++)
            {
                if (Archetypes[i].Signature.Equals(sig)) return i;
            }
            return -1;
        }

        /// <summary>
        /// 向上取整至 4 字节对齐（与 <see cref="EcsCommandBuffer"/> 的字节流打包规则一致）。
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static int Align4(int size) => (size + 3) & ~3;
    }
}
