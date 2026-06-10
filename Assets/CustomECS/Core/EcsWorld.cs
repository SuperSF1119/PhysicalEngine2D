using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Jobs;

namespace CustomECS
{
    /// <summary>
    /// ECS 世界容器：管理 EntityStore、ChunkAllocator、Archetype 字典和 CommandBuffer 队列。
    /// 主线程负责 Archetype 字典维护，Job 线程通过 CommandBuffer 录制结构变更，Playback 时回放。
    /// </summary>
    /// <remarks>
    /// 内部 EntityStore 和 ChunkAllocator 通过 <see cref="UnsafeUtility.Malloc"/> 分配在非托管堆上，
    /// 以保证 Archetype / Job 访问到的指针在 GC 下保持稳定。
    /// </remarks>
    public unsafe class EcsWorld : IDisposable
    {
        /// <summary>
        /// Archetype 列表初始预留容量：避免并行 Playback 期间触发 UnsafeList 重分配，
        /// 从而保证 <see cref="ParallelPlaybackJob.Archetypes"/> 指针整帧有效。
        /// </summary>
        private const int InitialArchetypeCapacity = 2048;

        [NativeDisableUnsafePtrRestriction] private EntityStore* _entityStore;
        [NativeDisableUnsafePtrRestriction] private ChunkAllocator* _chunkAllocator;
        private UnsafeList<Archetype> _archetypes;
        private readonly Dictionary<ArchetypeSignature, int> _archetypeMap;
        private int _archetypeVersion;

        private readonly List<EcsCommandBuffer> _pendingCommandBuffers;
        private readonly Allocator _allocator;
        private readonly IComponentAlignmentRule _alignmentRule;
        private readonly IComponentMemoryLayoutProvider _layoutProvider;

        /// <summary>
        /// Archetype 变化版本号：每次新增 Archetype 时递增；Query 用于判定是否需要刷新匹配列表。
        /// </summary>
        public int ArchetypeVersion => _archetypeVersion;

        /// <summary>
        /// 当前 Archetype 数量。
        /// </summary>
        public int ArchetypeCount => _archetypes.Length;

        /// <summary>
        /// 内部 ChunkAllocator 指针（稳定，指向非托管堆）。
        /// </summary>
        public ChunkAllocator* ChunkAllocatorPtr
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => _chunkAllocator;
        }

        /// <summary>
        /// 内部 EntityStore 指针（稳定，指向非托管堆）。
        /// </summary>
        public EntityStore* EntityStorePtr
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => _entityStore;
        }

        /// <summary>
        /// 创建 EcsWorld。
        /// </summary>
        /// <param name="initialEntityCapacity">EntityStore 初始容量。</param>
        /// <param name="initialChunkPoolSize">ChunkAllocator 预分配 Chunk 数量。</param>
        public EcsWorld(
            int initialEntityCapacity = 4096,
            int initialChunkPoolSize = 64,
            IComponentAlignmentRule alignmentRule = null,
            IComponentMemoryLayoutProvider layoutProvider = null)
        {
            _allocator = Allocator.Persistent;
            _alignmentRule = alignmentRule ?? SimdSkewComponentAlignmentRule.Instance;
            _layoutProvider = layoutProvider;
            _entityStore = (EntityStore*)UnsafeUtility.Malloc(
                sizeof(EntityStore), sizeof(IntPtr), _allocator);
            *_entityStore = EntityStore.Create(initialEntityCapacity, _allocator);
            _chunkAllocator = (ChunkAllocator*)UnsafeUtility.Malloc(
                sizeof(ChunkAllocator), sizeof(IntPtr), _allocator);
            *_chunkAllocator = ChunkAllocator.Create(initialChunkPoolSize, _allocator);
            _archetypes = UnsafeList<Archetype>.Create(InitialArchetypeCapacity, _allocator);
            _archetypeMap = new Dictionary<ArchetypeSignature, int>(64);
            _pendingCommandBuffers = new List<EcsCommandBuffer>();
            _archetypeVersion = 0;
        }

        /// <summary>
        /// 释放世界：归还所有 Chunk + 释放所有 Archetype + 释放 EntityStore / ChunkAllocator。
        /// </summary>
        public void Dispose()
        {
            for (int i = 0; i < _pendingCommandBuffers.Count; i++)
            {
                var cb = _pendingCommandBuffers[i];
                cb.Dispose();
            }
            _pendingCommandBuffers.Clear();

            for (int ai = 0; ai < _archetypes.Length; ai++)
            {
                ref Archetype arch = ref _archetypes[ai];
                for (int ci = 0; ci < arch.Chunks.Length; ci++)
                {
                    byte* buf = (byte*)arch.Chunks[ci];
                    if (arch.CompanionSlotMask != 0 && arch.CompanionBytesPerSlot > 0)
                    {
                        var chunk = new ArchetypeChunk { Buffer = buf };
                        for (int s = 0; s < Archetype.MaxCompanionSlots; s++)
                        {
                            if (((arch.CompanionSlotMask >> s) & 1u) == 0) continue;
                            byte* cp = chunk.GetCompanionSlot(s);
                            if (cp != null)
                                _chunkAllocator->ReleaseCompanion(cp, arch.CompanionBytesPerSlot);
                        }
                    }
                    _chunkAllocator->Release(buf);
                }
                arch.Dispose();
            }
            _archetypes.Dispose();
            _archetypeMap.Clear();

            if (_chunkAllocator != null)
            {
                _chunkAllocator->Dispose();
                UnsafeUtility.Free(_chunkAllocator, _allocator);
                _chunkAllocator = null;
            }
            if (_entityStore != null)
            {
                _entityStore->Dispose();
                UnsafeUtility.Free(_entityStore, _allocator);
                _entityStore = null;
            }
        }

        /// <summary>
        /// 返回指定索引的 Archetype 指针（稳定：底层 UnsafeList 使用非托管内存）。
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public Archetype* GetArchetype(int index) => _archetypes.Ptr + index;

        /// <summary>
        /// 获取或创建指定 signature 对应的 Archetype。主线程调用（_archetypeMap 非线程安全）。
        /// </summary>
        public Archetype* GetOrCreateArchetype(ArchetypeSignature sig)
        {
            if (_archetypeMap.TryGetValue(sig, out int idx))
            {
                return _archetypes.Ptr + idx;
            }
            int newIdx = _archetypes.Length;
            var arch = Archetype.Create(sig, newIdx, _allocator, _alignmentRule, _layoutProvider);
            _archetypes.Add(arch);
            _archetypeMap[sig] = newIdx;
            _archetypeVersion++;
            return _archetypes.Ptr + newIdx;
        }

        /// <summary>
        /// 创建一个 entity（单个），指定签名。
        /// 主线程调用或通过 CommandBuffer 回放。
        /// </summary>
        public EcsEntity CreateEntity(ArchetypeSignature signature, int threadIndex = 0)
        {
            EcsEntity entity = _entityStore->Alloc();
            Archetype* arch = GetOrCreateArchetype(signature);
            arch->AllocSingle(entity.Index, threadIndex, _chunkAllocator, _entityStore);
            return entity;
        }

        /// <summary>
        /// 创建单个只含 T1 组件的 entity。
        /// </summary>
        public EcsEntity CreateEntity<T1>(int threadIndex = 0)
            where T1 : unmanaged, IEcsComponent
            => CreateEntity(ArchetypeSignature.Of<T1>(), threadIndex);

        /// <summary>
        /// 创建只含 T1, T2 组件的 entity。
        /// </summary>
        public EcsEntity CreateEntity<T1, T2>(int threadIndex = 0)
            where T1 : unmanaged, IEcsComponent
            where T2 : unmanaged, IEcsComponent
            => CreateEntity(ArchetypeSignature.Of<T1, T2>(), threadIndex);

        /// <summary>
        /// 创建只含 T1..T3 组件的 entity。
        /// </summary>
        public EcsEntity CreateEntity<T1, T2, T3>(int threadIndex = 0)
            where T1 : unmanaged, IEcsComponent
            where T2 : unmanaged, IEcsComponent
            where T3 : unmanaged, IEcsComponent
            => CreateEntity(ArchetypeSignature.Of<T1, T2, T3>(), threadIndex);

        /// <summary>
        /// 批量创建 count 个同类 entity。使用 AllocContiguous 分配连续槽位，返回连续指针。
        /// </summary>
        /// <param name="signature">组件签名。</param>
        /// <param name="count">数量。</param>
        /// <param name="entities">调用方分配的输出数组，长度至少 count。</param>
        /// <param name="chunkIndex">out：连续槽位所在 Chunk 索引。</param>
        /// <param name="startSlot">out：起始槽号。</param>
        /// <returns>实际分配数量。</returns>
        public int CreateEntitiesBatch(
            ArchetypeSignature signature,
            int count,
            EcsEntity* entities,
            out int chunkIndex,
            out int startSlot)
        {
            if (count <= 0) { chunkIndex = -1; startSlot = -1; return 0; }
            Archetype* arch = GetOrCreateArchetype(signature);
            if (count > arch->EntityCapacityPerChunk)
            {
                throw new InvalidOperationException(
                    $"CreateEntitiesBatch: count {count} exceeds EntityCapacityPerChunk {arch->EntityCapacityPerChunk}. Call multiple times.");
            }
            var (ci, start) = arch->AllocContiguous(count, _chunkAllocator);
            chunkIndex = ci;
            startSlot = start;
            var chunk = arch->GetChunk(ci);
            int* entityIndices = chunk.GetEntityIndices(arch->AliveMaskBytesPerChunk);
            for (int i = 0; i < count; i++)
            {
                EcsEntity e = _entityStore->Alloc();
                entityIndices[start + i] = e.Index;
                _entityStore->SetLocation(e.Index, arch->Index, ci, start + i);
                entities[i] = e;
            }
            return count;
        }

        /// <summary>
        /// 获取批量创建后某类组件的连续 SoA 指针。
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public T* GetBatchComponentPtr<T>(ArchetypeSignature signature, int chunkIndex, int startSlot)
            where T : unmanaged, IEcsComponent
        {
            Archetype* arch = GetOrCreateArchetype(signature);
            return arch->GetComponentPtr<T>(chunkIndex, startSlot);
        }

        /// <summary>
        /// 软删除 entity：清除其 AliveMask 位 + EntityStore 递增版本。不移动数据。
        /// </summary>
        public void DestroyEntity(EcsEntity entity)
        {
            EntityInfo* info = _entityStore->GetInfo(entity);
            if (info == null || info->ArchetypeIndex < 0) return;
            Archetype* arch = GetArchetype(info->ArchetypeIndex);
            arch->SoftDelete(info->ChunkIndex, info->RowInChunk);
            _entityStore->Free(entity);
        }

        /// <summary>
        /// 添加组件 T（立即执行，主线程）。运行时推荐使用 CommandBuffer。
        /// </summary>
        public void AddComponent<T>(EcsEntity entity, T value = default, int threadIndex = 0)
            where T : unmanaged, IEcsComponent
        {
            AddComponentRaw(entity, EcsComponentType<T>.BitIndex, &value, EcsComponentType<T>.Size, threadIndex);
        }

        /// <summary>
        /// 移除组件 T（立即执行，主线程）。
        /// </summary>
        public void RemoveComponent<T>(EcsEntity entity, int threadIndex = 0)
            where T : unmanaged, IEcsComponent
        {
            RemoveComponentByBitIndex(entity, EcsComponentType<T>.BitIndex, threadIndex);
        }

        /// <summary>
        /// 返回 entity 的组件 T 的引用（仅 AoS 组件可用）。
        /// SoA 组件（含 [SoALayout] 字段）在 chunk 内字段散布，无法返回连续 ref T，
        /// 请改用 <see cref="ReadComponent{T}"/> 或 Source Generator 生成的 Ref 包装器。
        /// </summary>
        public ref T GetComponent<T>(EcsEntity entity) where T : unmanaged, IEcsComponent
        {
            int bi = EcsComponentType<T>.BitIndex;
            if (FieldMeta.FieldCounts[bi] > 0)
                throw new InvalidOperationException(
                    $"GetComponent<{typeof(T).Name}>: SoA layout component cannot return ref T. " +
                    $"Use ReadComponent<{typeof(T).Name}>() or the generated Ref wrapper.");
            EntityInfo* info = _entityStore->GetInfo(entity);
            if (info == null || info->ArchetypeIndex < 0)
                throw new InvalidOperationException("GetComponent: entity is not alive.");
            Archetype* arch = GetArchetype(info->ArchetypeIndex);
            int offset = arch->GetComponentOffset(bi);
            if (offset < 0)
                throw new InvalidOperationException($"GetComponent: entity does not have component {typeof(T).Name}.");
            var chunk = arch->GetChunk(info->ChunkIndex);
            return ref chunk.GetComponentArray<T>(offset)[info->RowInChunk];
        }

        /// <summary>
        /// 判断 entity 是否仍然存活（未被销毁、版本匹配且已分配到 Archetype）。
        /// </summary>
        public bool IsAlive(EcsEntity entity) => _entityStore->IsAlive(entity);

        /// <summary>
        /// 判断 entity 是否拥有组件 T。
        /// </summary>
        public bool HasComponent<T>(EcsEntity entity) where T : unmanaged, IEcsComponent
        {
            EntityInfo* info = _entityStore->GetInfo(entity);
            if (info == null || info->ArchetypeIndex < 0) return false;
            Archetype* arch = GetArchetype(info->ArchetypeIndex);
            return arch->Signature.Has(EcsComponentType<T>.BitIndex);
        }

        /// <summary>
        /// 写入 entity 的组件 T（支持 AoS 和 SoA）。
        /// AoS 路径：直接整体写入；
        /// SoA 路径：利用 FieldMeta 中记录的字段数量/大小/struct 内偏移做 scatter 写入。
        /// </summary>
        public void SetComponent<T>(EcsEntity entity, T value) where T : unmanaged, IEcsComponent
        {
            int bi = EcsComponentType<T>.BitIndex;
            int fc = FieldMeta.FieldCounts[bi];
            if (fc <= 0)
            {
                GetComponent<T>(entity) = value;
                return;
            }
            EntityInfo* info = _entityStore->GetInfo(entity);
            if (info == null || info->ArchetypeIndex < 0)
                throw new InvalidOperationException("SetComponent: entity is not alive.");
            Archetype* arch = GetArchetype(info->ArchetypeIndex);
            int localIdx = arch->GetComponentLocalIndex(bi);
            if (localIdx < 0)
                throw new InvalidOperationException($"SetComponent: entity does not have component {typeof(T).Name}.");
            var chunk = arch->GetChunk(info->ChunkIndex);
            int cap = arch->EntityCapacityPerChunk;
            int slot = info->RowInChunk;
            int startFld = arch->FieldStartIndices[localIdx];
            byte* src = (byte*)&value;
            int[] structOff = FieldMeta.FieldOffsetsInStruct[bi];
            for (int f = 0; f < fc; f++)
            {
                int fSz = arch->FieldSizes[startFld + f];
                byte* dst = chunk.Buffer + arch->FieldOffsets[startFld + f] + slot * fSz;
                UnsafeUtility.MemCpy(dst, src + structOff[f], fSz);
            }
        }

        /// <summary>
        /// 从 SoA 布局中 gather 出完整结构体 T（仅 SoA 组件需要；AoS 组件直接读取）。
        /// 返回值拷贝语义，不影响 chunk 内数据。
        /// </summary>
        public T ReadComponent<T>(EcsEntity entity) where T : unmanaged, IEcsComponent
        {
            int bi = EcsComponentType<T>.BitIndex;
            int fc = FieldMeta.FieldCounts[bi];
            EntityInfo* info = _entityStore->GetInfo(entity);
            if (info == null || info->ArchetypeIndex < 0)
                throw new InvalidOperationException("ReadComponent: entity is not alive.");
            Archetype* arch = GetArchetype(info->ArchetypeIndex);

            if (fc <= 0)
            {
                int offset = arch->GetComponentOffset(bi);
                if (offset < 0)
                    throw new InvalidOperationException($"ReadComponent: entity does not have component {typeof(T).Name}.");
                var c = arch->GetChunk(info->ChunkIndex);
                return c.GetComponentArray<T>(offset)[info->RowInChunk];
            }

            int localIdx = arch->GetComponentLocalIndex(bi);
            if (localIdx < 0)
                throw new InvalidOperationException($"ReadComponent: entity does not have component {typeof(T).Name}.");
            var chunk = arch->GetChunk(info->ChunkIndex);
            int slot = info->RowInChunk;
            int startFld = arch->FieldStartIndices[localIdx];
            T result = default;
            byte* dst = (byte*)&result;
            int[] structOff = FieldMeta.FieldOffsetsInStruct[bi];
            for (int f = 0; f < fc; f++)
            {
                int fSz = arch->FieldSizes[startFld + f];
                byte* src = chunk.Buffer + arch->FieldOffsets[startFld + f] + slot * fSz;
                UnsafeUtility.MemCpy(dst + structOff[f], src, fSz);
            }
            return result;
        }

        /// <summary>
        /// 返回 entity 的 SoA 组件在 chunk 中的基础信息，供 Source Generator 生成的
        /// <c>T.Ref</c> 包装器构造函数使用。
        /// 通过 out 参数返回：首字段在 chunk 内的 byte 指针、entity 槽号、chunk 容量。
        /// </summary>
        public void GetSoAInfo<T>(EcsEntity entity, out byte* basePtr, out int slot, out int capacity)
            where T : unmanaged, IEcsComponent
        {
            GetSoAInfo<T>(
                entity,
                out byte* chunkBuffer,
                out int* fieldOffsets,
                out int startFieldIndex,
                out slot,
                out capacity);
            basePtr = chunkBuffer + fieldOffsets[startFieldIndex];
        }

        /// <summary>
        /// 返回 entity 的 SoA 组件在 chunk 中的基础信息，供自定义布局感知的 Ref 包装器使用。
        /// </summary>
        public void GetSoAInfo<T>(
            EcsEntity entity,
            out byte* chunkBuffer,
            out int* fieldOffsets,
            out int startFieldIndex,
            out int slot,
            out int capacity)
            where T : unmanaged, IEcsComponent
        {
            int bi = EcsComponentType<T>.BitIndex;
            EntityInfo* info = _entityStore->GetInfo(entity);
            if (info == null || info->ArchetypeIndex < 0)
                throw new InvalidOperationException("GetSoAInfo: entity is not alive.");
            Archetype* arch = GetArchetype(info->ArchetypeIndex);
            int localIdx = arch->GetComponentLocalIndex(bi);
            if (localIdx < 0)
                throw new InvalidOperationException($"GetSoAInfo: entity does not have component {typeof(T).Name}.");
            var chunk = arch->GetChunk(info->ChunkIndex);
            int startFld = arch->FieldStartIndices[localIdx];
            chunkBuffer = chunk.Buffer;
            fieldOffsets = arch->FieldOffsets;
            startFieldIndex = startFld;
            slot = info->RowInChunk;
            capacity = arch->EntityCapacityPerChunk;
        }

        /// <summary>
        /// 非泛型 AddComponent：供 CommandBuffer Playback 用。
        /// 若 entity 已拥有该组件则等价于 SetComponent。
        /// </summary>
        internal void AddComponentRaw(EcsEntity entity, int bitIndex, void* data, int size, int threadIndex = 0)
        {
            EntityInfo* info = _entityStore->GetInfo(entity);
            if (info == null || info->ArchetypeIndex < 0) return;
            Archetype* srcArch = GetArchetype(info->ArchetypeIndex);
            if (srcArch->Signature.Has(bitIndex))
            {
                SetComponentRaw(entity, bitIndex, data, size);
                return;
            }
            int targetIdx = srcArch->GetAddTarget(bitIndex);
            if (targetIdx < 0)
            {
                var newSig = srcArch->Signature;
                newSig.Set(bitIndex);
                Archetype* targetArch = GetOrCreateArchetype(newSig);
                srcArch = GetArchetype(info->ArchetypeIndex);
                srcArch->SetAddTarget(bitIndex, targetArch->Index);
                targetIdx = targetArch->Index;
            }
            Archetype* dstArch = GetArchetype(targetIdx);
            int srcCi = info->ChunkIndex;
            int srcRow = info->RowInChunk;
            var (dstCi, dstSlot) = dstArch->AllocSingle(entity.Index, threadIndex, _chunkAllocator, _entityStore);
            MigrateInChunkData(srcArch, srcCi, srcRow, dstArch, dstCi, dstSlot, entity.Index);
            MigrateCompanionData(srcArch, srcCi, srcRow, dstArch, dstCi, dstSlot);

            if (dstArch->IsCompanionComponent(bitIndex))
            {
                var (slotIdx, _) = dstArch->GetCompanionMapping(bitIndex);
                var dstChunk = dstArch->GetChunk(dstCi);
                byte* companion = dstChunk.GetCompanionSlot(slotIdx);
                if (companion != null && size > 0)
                {
                    var entry = dstArch->FindCompanionLayoutByBitIndex(bitIndex);
                    if (entry.BitIndex >= 0)
                    {
                        UnsafeUtility.MemCpy(
                            companion + entry.Offset + dstSlot * size,
                            data, size);
                    }
                }
            }
            else
            {
                int fc = FieldMeta.FieldCounts[bitIndex];
                if (fc > 0 && size > 0)
                {
                    int localIdx = dstArch->GetComponentLocalIndex(bitIndex);
                    if (localIdx >= 0)
                    {
                        var dstChunk = dstArch->GetChunk(dstCi);
                        int startFld = dstArch->FieldStartIndices[localIdx];
                        byte* src = (byte*)data;
                        int[] structOff = FieldMeta.FieldOffsetsInStruct[bitIndex];
                        for (int f = 0; f < fc; f++)
                        {
                            int fSz = dstArch->FieldSizes[startFld + f];
                            byte* dst = dstChunk.Buffer + dstArch->FieldOffsets[startFld + f] + dstSlot * fSz;
                            UnsafeUtility.MemCpy(dst, src + structOff[f], fSz);
                        }
                    }
                }
                else
                {
                    int off = dstArch->GetComponentOffset(bitIndex);
                    if (off >= 0 && size > 0)
                    {
                        var dstChunk = dstArch->GetChunk(dstCi);
                        UnsafeUtility.MemCpy(dstChunk.Buffer + off + dstSlot * size, data, size);
                    }
                }
            }
            srcArch->SoftDelete(srcCi, srcRow);
        }

        /// <summary>
        /// 非泛型 RemoveComponent：供 CommandBuffer Playback 用。
        /// </summary>
        internal void RemoveComponentByBitIndex(EcsEntity entity, int bitIndex, int threadIndex = 0)
        {
            EntityInfo* info = _entityStore->GetInfo(entity);
            if (info == null || info->ArchetypeIndex < 0) return;
            Archetype* srcArch = GetArchetype(info->ArchetypeIndex);
            if (!srcArch->Signature.Has(bitIndex)) return;
            int targetIdx = srcArch->GetRemoveTarget(bitIndex);
            if (targetIdx < 0)
            {
                var newSig = srcArch->Signature;
                newSig.Clear(bitIndex);
                Archetype* targetArch = GetOrCreateArchetype(newSig);
                srcArch = GetArchetype(info->ArchetypeIndex);
                srcArch->SetRemoveTarget(bitIndex, targetArch->Index);
                targetIdx = targetArch->Index;
            }
            Archetype* dstArch = GetArchetype(targetIdx);
            int srcCi = info->ChunkIndex;
            int srcRow = info->RowInChunk;
            var (dstCi, dstSlot) = dstArch->AllocSingle(entity.Index, threadIndex, _chunkAllocator, _entityStore);
            MigrateInChunkData(srcArch, srcCi, srcRow, dstArch, dstCi, dstSlot, entity.Index);
            MigrateCompanionData(srcArch, srcCi, srcRow, dstArch, dstCi, dstSlot);
            srcArch->SoftDelete(srcCi, srcRow);
        }

        /// <summary>
        /// 非泛型 SetComponent：供 CommandBuffer Playback 用。
        /// 支持 AoS / SoA 两种布局：SoA 时按 FieldMeta 做 scatter 写入。
        /// </summary>
        internal void SetComponentRaw(EcsEntity entity, int bitIndex, void* data, int size)
        {
            EntityInfo* info = _entityStore->GetInfo(entity);
            if (info == null || info->ArchetypeIndex < 0) return;
            Archetype* arch = GetArchetype(info->ArchetypeIndex);
            if (arch->IsCompanionComponent(bitIndex))
            {
                var (slotIdx, _) = arch->GetCompanionMapping(bitIndex);
                if (((arch->CompanionSlotMask >> slotIdx) & 1u) == 0) return;
                var chunk = arch->GetChunk(info->ChunkIndex);
                byte* companion = chunk.GetCompanionSlot(slotIdx);
                if (companion == null) return;
                var entry = arch->FindCompanionLayoutByBitIndex(bitIndex);
                if (entry.BitIndex < 0) return;
                UnsafeUtility.MemCpy(companion + entry.Offset + info->RowInChunk * size, data, size);
            }
            else
            {
                int fc = FieldMeta.FieldCounts[bitIndex];
                if (fc > 0)
                {
                    int localIdx = arch->GetComponentLocalIndex(bitIndex);
                    if (localIdx < 0) return;
                    var chunk = arch->GetChunk(info->ChunkIndex);
                    int slot = info->RowInChunk;
                    int startFld = arch->FieldStartIndices[localIdx];
                    byte* src = (byte*)data;
                    int[] structOff = FieldMeta.FieldOffsetsInStruct[bitIndex];
                    for (int f = 0; f < fc; f++)
                    {
                        int fSz = arch->FieldSizes[startFld + f];
                        byte* dst = chunk.Buffer + arch->FieldOffsets[startFld + f] + slot * fSz;
                        UnsafeUtility.MemCpy(dst, src + structOff[f], fSz);
                    }
                }
                else
                {
                    int off = arch->GetComponentOffset(bitIndex);
                    if (off < 0) return;
                    var chunk = arch->GetChunk(info->ChunkIndex);
                    UnsafeUtility.MemCpy(chunk.Buffer + off + info->RowInChunk * size, data, size);
                }
            }
        }

        /// <summary>
        /// 将 src (chunkIndex, row) 上的共有 InChunk 字段拷贝到 dst (dstCi, dstSlot)，并写入 entityIndex。
        /// 按字段粒度操作：AoS 组件贡献 1 个字段（等价整块 memcpy），SoA 组件贡献 N 个字段（逐字段拷贝）。
        /// 用于 Add/Remove 导致的 Archetype 迁移。
        /// </summary>
        private void MigrateInChunkData(
            Archetype* srcArch, int srcCi, int srcRow,
            Archetype* dstArch, int dstCi, int dstSlot, int entityIndex)
        {
            int totalFields = 0;
            int* srcFO = stackalloc int[srcArch->TotalFieldCount];
            int* dstFO = stackalloc int[srcArch->TotalFieldCount];
            int* fSz = stackalloc int[srcArch->TotalFieldCount];

            for (int i = 0; i < srcArch->ComponentCount; i++)
            {
                int bi = srcArch->ComponentBitIndices[i];
                int dstLocal = dstArch->GetComponentLocalIndex(bi);
                if (dstLocal < 0) continue;

                int srcFC = srcArch->ComponentFieldCounts[i];
                int srcStart = srcArch->FieldStartIndices[i];
                int dstStart = dstArch->FieldStartIndices[dstLocal];
                for (int f = 0; f < srcFC; f++)
                {
                    srcFO[totalFields] = srcArch->FieldOffsets[srcStart + f];
                    dstFO[totalFields] = dstArch->FieldOffsets[dstStart + f];
                    fSz[totalFields] = srcArch->FieldSizes[srcStart + f];
                    totalFields++;
                }
            }

            var srcChunk = srcArch->GetChunk(srcCi);
            var dstChunk = dstArch->GetChunk(dstCi);
            dstChunk.CopySlotFrom(
                srcChunk, srcRow, dstSlot, entityIndex,
                srcFO, dstFO, fSz, totalFields,
                dstArch->AliveMaskBytesPerChunk);
        }

        /// <summary>
        /// 迁移共有 Companion 组件数据：对 src/dst 都占用的逻辑 Slot，按 bitIndex 匹配逐个组件拷贝。
        /// Phase 2 中所有占用 Slot 共享同一布局，因此只需以 srcArch 的 CompanionLayouts 为模板遍历。
        /// </summary>
        /// <param name="srcArch">源 Archetype。</param>
        /// <param name="srcCi">源 Chunk 索引。</param>
        /// <param name="srcRow">源行号。</param>
        /// <param name="dstArch">目标 Archetype。</param>
        /// <param name="dstCi">目标 Chunk 索引。</param>
        /// <param name="dstSlot">目标槽号。</param>
        private void MigrateCompanionData(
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
        /// 确保 (entity 所在 Archetype) 对给定 bitIndex 的 AddEdge 已缓存。
        /// 供 CommandBuffer Phase 1 PreScan 使用。
        /// </summary>
        internal void EnsureAddTransition(EcsEntity entity, int bitIndex)
        {
            EntityInfo* info = _entityStore->GetInfo(entity);
            if (info == null || info->ArchetypeIndex < 0) return;
            Archetype* srcArch = GetArchetype(info->ArchetypeIndex);
            if (srcArch->GetAddTarget(bitIndex) >= 0) return;
            var newSig = srcArch->Signature;
            newSig.Set(bitIndex);
            Archetype* dstArch = GetOrCreateArchetype(newSig);
            srcArch = GetArchetype(info->ArchetypeIndex);
            srcArch->SetAddTarget(bitIndex, dstArch->Index);
        }

        /// <summary>
        /// 确保 (entity 所在 Archetype) 对给定 bitIndex 的 RemoveEdge 已缓存。
        /// </summary>
        internal void EnsureRemoveTransition(EcsEntity entity, int bitIndex)
        {
            EntityInfo* info = _entityStore->GetInfo(entity);
            if (info == null || info->ArchetypeIndex < 0) return;
            Archetype* srcArch = GetArchetype(info->ArchetypeIndex);
            if (srcArch->GetRemoveTarget(bitIndex) >= 0) return;
            var newSig = srcArch->Signature;
            newSig.Clear(bitIndex);
            Archetype* dstArch = GetOrCreateArchetype(newSig);
            srcArch = GetArchetype(info->ArchetypeIndex);
            srcArch->SetRemoveTarget(bitIndex, dstArch->Index);
        }

        /// <summary>
        /// 创建一个 Query Builder。通过链式调用构造 <see cref="EcsQuery"/>。
        /// </summary>
        public EcsQueryBuilder CreateQuery() => new EcsQueryBuilder(this);

        /// <summary>
        /// 分配一个新的 CommandBuffer，所有权由 World 持有，在 <see cref="PlaybackAllCommandBuffers"/> 后释放。
        /// </summary>
        public EcsCommandBuffer CreateCommandBuffer()
        {
            var cb = EcsCommandBuffer.Create(4096, Allocator.TempJob);
            _pendingCommandBuffers.Add(cb);
            return cb;
        }

        /// <summary>
        /// 回放所有 pending CommandBuffer：CB 数 &gt;= <paramref name="parallelThreshold"/> 时走并行路径，
        /// 否则使用串行回放以规避 Job 调度开销。
        /// </summary>
        /// <param name="parallelThreshold">切换到并行的最小 CB 数量（默认 3）。</param>
        public void PlaybackAllCommandBuffers(int parallelThreshold = 3)
        {
            if (_pendingCommandBuffers.Count >= parallelThreshold)
            {
                PlaybackAllCommandBuffersParallel();
            }
            else
            {
                PlaybackAllCommandBuffersSerial();
            }
        }

        /// <summary>
        /// 显式串行回放：主线程按注册顺序执行所有 CB，然后释放它们。
        /// </summary>
        public void PlaybackAllCommandBuffersSerial()
        {
            for (int i = 0; i < _pendingCommandBuffers.Count; i++)
            {
                var cb = _pendingCommandBuffers[i];
                if (!cb.IsEmpty) cb.Playback(this);
                cb.Dispose();
            }
            _pendingCommandBuffers.Clear();
        }

        /// <summary>
        /// 并行回放：主线程先 PreScan 确保所有 Archetype / 转换边就绪，然后调度
        /// <see cref="ParallelPlaybackJob"/> 在 Job Worker 线程上并行回放各 CB，最后统一 Dispose。
        /// </summary>
        /// <remarks>
        /// 前置条件：
        /// * 不同 CB 间不得对同一 entity 进行冲突写入（物理引擎各 System 通常天然满足）。
        /// * <see cref="_archetypes"/> 预留容量 <see cref="InitialArchetypeCapacity"/>，Job 运行期间不会触发扩容；
        ///   若 PreScan 期间新增 Archetype 超出容量会抛异常。
        /// </remarks>
        public void PlaybackAllCommandBuffersParallel()
        {
            int count = _pendingCommandBuffers.Count;
            if (count == 0) return;

            int nonEmpty = 0;
            for (int i = 0; i < count; i++)
            {
                var cb = _pendingCommandBuffers[i];
                if (cb.IsEmpty) continue;
                cb.PreScanArchetypes(this);
                nonEmpty++;
            }

            if (nonEmpty == 0)
            {
                for (int i = 0; i < count; i++) _pendingCommandBuffers[i].Dispose();
                _pendingCommandBuffers.Clear();
                return;
            }

            var cbArray = new NativeArray<CBPlaybackData>(nonEmpty, Allocator.TempJob);
            int slot = 0;
            for (int i = 0; i < count; i++)
            {
                var cb = _pendingCommandBuffers[i];
                if (cb.IsEmpty) continue;
                cbArray[slot++] = cb.GetPlaybackData();
            }

            try
            {
                var job = new ParallelPlaybackJob
                {
                    CBs = (CBPlaybackData*)cbArray.GetUnsafePtr(),
                    Count = nonEmpty,
                    EntityStore = _entityStore,
                    Archetypes = _archetypes.Ptr,
                    ArchetypeCount = _archetypes.Length,
                    ChunkAllocator = _chunkAllocator,
                };
                job.Schedule(nonEmpty, 1).Complete();
            }
            finally
            {
                cbArray.Dispose();
                for (int i = 0; i < count; i++) _pendingCommandBuffers[i].Dispose();
                _pendingCommandBuffers.Clear();
            }
        }

        /// <summary>
        /// 帧间维护：归还多余的 Chunk 给系统。
        /// </summary>
        public void TrimExcess(int keepFreeChunks = 16)
        {
            _chunkAllocator->TrimExcess(keepFreeChunks);
            _chunkAllocator->TrimCompanionExcess(keepFreeChunks);
        }

        /// <summary>
        /// 碎片整理：遍历所有 Archetype，将尾部稀疏 Chunk 中的存活 entity 前移到前面 Chunk 的空洞中，
        /// 然后释放空尾 Chunk。帧预算 <paramref name="maxMovePerFrame"/> 在各 Archetype 间共享，
        /// 避免单帧 CPU 尖峰。
        /// <para>仅限主线程、帧间调用（确保无并发 Job 正在访问 Chunk）。</para>
        /// </summary>
        /// <param name="maxMovePerFrame">本帧最多搬运的 entity 数。</param>
        /// <returns>实际搬运的 entity 总数。</returns>
        public int Defragment(int maxMovePerFrame = 256)
        {
            int totalMoved = 0;
            int remaining = maxMovePerFrame;
            for (int ai = 0; ai < _archetypes.Length && remaining > 0; ai++)
            {
                int moved = _archetypes.Ptr[ai].Defragment(
                    _entityStore, _chunkAllocator, remaining);
                totalMoved += moved;
                remaining -= moved;
            }
            return totalMoved;
        }
    }
}
