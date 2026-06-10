using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Mathematics;

namespace CustomECS
{
    /// <summary>
    /// SideStore 块头（对标 <see cref="ChunkHeader"/>）。
    /// 位于 Block 起始位置，与 64B cache-line 对齐。
    /// </summary>
    [StructLayout(LayoutKind.Sequential, Size = 64)]
    internal unsafe struct StoreHeader
    {
        /// <summary>当前最大记录数。</summary>
        public int Capacity;
        /// <summary>已分配（占用）记录数。</summary>
        public int Count;
        /// <summary>FreeList 链表头索引；-1 表示无空闲槽。</summary>
        public int FreeHead;
        /// <summary>用户 SoA 字段数量（= Schema.FieldCount）。</summary>
        public int FieldCount;
        /// <summary>整块内存字节数（Dispose/EnsureCapacity 释放用）。</summary>
        public int TotalBlockBytes;
        /// <summary>模式标志位（= (int)Schema.Flags）。</summary>
        public int Flags;
        /// <summary>各字段在当前 Block 内的字节偏移缓存。最多 10 个字段，超出的字段需回退到 Schema.CalcFieldOffset。</summary>
        public fixed int FieldOffsets[10];
    }

    /// <summary>
    /// SoA 数据块（对标 <see cref="ArchetypeChunk"/>）。
    /// 单一连续内存块内自动布局 Header + 系统字段 + 全部用户 SoA 数组。
    /// 分配/扩容/销毁均通过 <see cref="ChunkAllocator"/> 完成，使用方不直接管理 SoA 数组内存。
    /// 非线程安全：Allocate/Free/EnsureCapacity/Reset 仅限主线程；只读 GetArray 在无结构变更时可多线程并发。
    /// </summary>
    public unsafe struct SideStoreBlock : IDisposable
    {
        /// <summary>FieldOffsets 缓存的最大字段数（对应 <see cref="StoreHeader.FieldOffsets"/> 长度）。</summary>
        public const int MaxCachedFieldOffsets = 10;

        /// <summary>
        /// 连续内存块指针（对标 <see cref="ArchetypeChunk.Buffer"/>）。
        /// 指向 ChunkAllocator.AllocateCompanion 返回的内存，首地址即 <see cref="StoreHeader"/>。
        /// </summary>
        [NativeDisableUnsafePtrRestriction] public byte* Buffer;

        /// <summary>Schema 指针：Block 创建后不可更换；EnsureCapacity 时用于重算 offset。</summary>
        [NativeDisableUnsafePtrRestriction] public SideStoreSchema* Schema;

        /// <summary>共享的 Chunk 内存后端。</summary>
        [NativeDisableUnsafePtrRestriction] private ChunkAllocator* _allocator;

        /// <summary>
        /// Block 是否有效（Buffer != null）。
        /// </summary>
        public bool IsCreated
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => Buffer != null;
        }

        /// <summary>获取 <see cref="StoreHeader"/> 的引用。</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal ref StoreHeader Header() => ref *(StoreHeader*)Buffer;

        /// <summary>当前容量。</summary>
        public int Capacity
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => Header().Capacity;
        }

        /// <summary>已分配记录数。</summary>
        public int Count
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => Header().Count;
        }

        /// <summary>
        /// 创建 FreeList 模式的 SideStoreBlock：拥有 Revisions + FreeListNext 系统字段。
        /// </summary>
        /// <param name="allocator">ChunkAllocator 指针，Block 生命周期内必须有效。</param>
        /// <param name="schema">SideStoreSchema 指针，Flags 必须包含 FreeList | HasSystemFields。</param>
        /// <param name="initialCapacity">初始容量，必须 &gt; 0。</param>
        public static SideStoreBlock Create(
            ChunkAllocator* allocator,
            SideStoreSchema* schema,
            int initialCapacity)
        {
            if (initialCapacity <= 0)
                throw new ArgumentException("SideStoreBlock.Create: initialCapacity must be > 0.");
            if ((schema->Flags & StoreFlags.FreeList) == 0 ||
                (schema->Flags & StoreFlags.HasSystemFields) == 0)
            {
                throw new ArgumentException(
                    "SideStoreBlock.Create: schema.Flags must include FreeList | HasSystemFields.");
            }

            int blockBytes = schema->CalcBlockBytes(initialCapacity);
            byte* buffer = allocator->AllocateCompanion(blockBytes);
            var block = new SideStoreBlock
            {
                Buffer = buffer,
                Schema = schema,
                _allocator = allocator,
            };
            ref var hdr = ref block.Header();
            hdr.Capacity = initialCapacity;
            hdr.Count = 0;
            hdr.FreeHead = 0;
            hdr.FieldCount = schema->FieldCount;
            hdr.TotalBlockBytes = blockBytes;
            hdr.Flags = (int)schema->Flags;
            int cacheCount = math.min(schema->FieldCount, MaxCachedFieldOffsets);
            for (int i = 0; i < cacheCount; i++)
            {
                hdr.FieldOffsets[i] = schema->CalcFieldOffset(i, initialCapacity);
            }
            int* freeList = block.GetFreeListNext();
            for (int i = 0; i < initialCapacity - 1; i++)
                freeList[i] = i + 1;
            freeList[initialCapacity - 1] = -1;
            return block;
        }

        /// <summary>
        /// 创建 IndexMapped 模式：无 FreeList / 无 Revision，由外部索引直接访问（如 BodyColdData）。
        /// </summary>
        /// <param name="allocator">ChunkAllocator 指针。</param>
        /// <param name="schema">Schema 指针，Flags 必须包含 IndexMapped，不能有 HasSystemFields。</param>
        /// <param name="maxCount">最大索引值 + 1。</param>
        public static SideStoreBlock CreateIndexMapped(
            ChunkAllocator* allocator,
            SideStoreSchema* schema,
            int maxCount)
        {
            if (maxCount <= 0)
                throw new ArgumentException("SideStoreBlock.CreateIndexMapped: maxCount must be > 0.");
            if ((schema->Flags & StoreFlags.IndexMapped) == 0 ||
                (schema->Flags & StoreFlags.HasSystemFields) != 0)
            {
                throw new ArgumentException(
                    "SideStoreBlock.CreateIndexMapped: schema.Flags must include IndexMapped and exclude HasSystemFields.");
            }
            return CreateNoSysFields(allocator, schema, maxCount);
        }

        /// <summary>
        /// 创建 Transient 模式：无 FreeList / 无 Revision，每帧 Reset + 线性填充。
        /// </summary>
        /// <param name="allocator">ChunkAllocator 指针。</param>
        /// <param name="schema">Schema 指针，Flags 必须包含 Transient，不能有 HasSystemFields。</param>
        /// <param name="initialCapacity">初始容量。</param>
        public static SideStoreBlock CreateTransient(
            ChunkAllocator* allocator,
            SideStoreSchema* schema,
            int initialCapacity)
        {
            if (initialCapacity <= 0)
                throw new ArgumentException("SideStoreBlock.CreateTransient: initialCapacity must be > 0.");
            if ((schema->Flags & StoreFlags.Transient) == 0 ||
                (schema->Flags & StoreFlags.HasSystemFields) != 0)
            {
                throw new ArgumentException(
                    "SideStoreBlock.CreateTransient: schema.Flags must include Transient and exclude HasSystemFields.");
            }
            return CreateNoSysFields(allocator, schema, initialCapacity);
        }

        /// <summary>
        /// 内部共用的无系统字段创建路径（IndexMapped / Transient）。
        /// </summary>
        private static SideStoreBlock CreateNoSysFields(
            ChunkAllocator* allocator,
            SideStoreSchema* schema,
            int capacity)
        {
            int blockBytes = schema->CalcBlockBytes(capacity);
            byte* buffer = allocator->AllocateCompanion(blockBytes);
            var block = new SideStoreBlock
            {
                Buffer = buffer,
                Schema = schema,
                _allocator = allocator,
            };
            ref var hdr = ref block.Header();
            hdr.Capacity = capacity;
            hdr.Count = 0;
            hdr.FreeHead = -1;
            hdr.FieldCount = schema->FieldCount;
            hdr.TotalBlockBytes = blockBytes;
            hdr.Flags = (int)schema->Flags;
            int cacheCount = math.min(schema->FieldCount, MaxCachedFieldOffsets);
            for (int i = 0; i < cacheCount; i++)
                hdr.FieldOffsets[i] = schema->CalcFieldOffset(i, capacity);
            return block;
        }

        /// <summary>
        /// 释放整块内存。调用后 Buffer = null，不可再使用。
        /// </summary>
        public void Dispose()
        {
            if (Buffer != null)
            {
                _allocator->ReleaseCompanion(Buffer, Header().TotalBlockBytes);
                Buffer = null;
                Schema = null;
                _allocator = null;
            }
        }

        /// <summary>
        /// 从 FreeList 弹出一个槽位（仅 FreeList 模式）。
        /// 返回槽位 index [0, Capacity)；FreeList 为空时返回 -1（调用方需 EnsureCapacity 后重试）。
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public int Allocate()
        {
            ref var hdr = ref Header();
            if ((hdr.Flags & (int)StoreFlags.FreeList) == 0)
                throw new InvalidOperationException("SideStoreBlock.Allocate: block is not FreeList mode.");
            if (hdr.FreeHead == -1) return -1;
            int index = hdr.FreeHead;
            int* freeList = GetFreeListNext();
            hdr.FreeHead = freeList[index];
            freeList[index] = -1;
            hdr.Count++;
            return index;
        }

        /// <summary>
        /// 释放槽位（仅 FreeList 模式）：Revision++，加入 FreeList 头部。
        /// </summary>
        /// <param name="index">要释放的槽位（必须为已占用状态）。</param>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Free(int index)
        {
            ref var hdr = ref Header();
            if ((hdr.Flags & (int)StoreFlags.FreeList) == 0)
                throw new InvalidOperationException("SideStoreBlock.Free: block is not FreeList mode.");
            if ((uint)index >= (uint)hdr.Capacity)
                throw new ArgumentOutOfRangeException(nameof(index));
            ushort* revs = GetRevisions();
            unchecked { revs[index]++; }
            int* freeList = GetFreeListNext();
            freeList[index] = hdr.FreeHead;
            hdr.FreeHead = index;
            hdr.Count--;
        }

        /// <summary>
        /// 悬空引用检测（仅 FreeList 模式）：比较 Revisions[index] 是否与 <paramref name="revision"/> 匹配。
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool IsValid(int index, ushort revision)
        {
            if ((uint)index >= (uint)Header().Capacity) return false;
            return GetRevisions()[index] == revision;
        }

        /// <summary>
        /// 读取指定用户字段的 SoA 数组指针。可 [0, Capacity) 索引；扩容后失效。
        /// </summary>
        /// <typeparam name="T">字段元素类型（unmanaged）。</typeparam>
        /// <param name="fieldIndex">字段索引。</param>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public T* GetArray<T>(int fieldIndex) where T : unmanaged
        {
            int offset = fieldIndex < MaxCachedFieldOffsets
                ? ((StoreHeader*)Buffer)->FieldOffsets[fieldIndex]
                : Schema->CalcFieldOffset(fieldIndex, Header().Capacity);
            return (T*)(Buffer + offset);
        }

        /// <summary>
        /// 非泛型版本：按字段索引返回对应 SoA 列的 void*。
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void* GetArrayRaw(int fieldIndex)
        {
            int offset = fieldIndex < MaxCachedFieldOffsets
                ? ((StoreHeader*)Buffer)->FieldOffsets[fieldIndex]
                : Schema->CalcFieldOffset(fieldIndex, Header().Capacity);
            return Buffer + offset;
        }

        /// <summary>
        /// 获取系统字段 Revisions 数组指针（仅 HasSystemFields 模式）。
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public ushort* GetRevisions()
        {
            if ((Header().Flags & (int)StoreFlags.HasSystemFields) == 0)
                throw new InvalidOperationException("SideStoreBlock.GetRevisions: block has no system fields.");
            return (ushort*)(Buffer + Schema->CalcRevisionsOffset());
        }

        /// <summary>
        /// 获取系统字段 FreeListNext 数组指针（仅 HasSystemFields 模式）。
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public int* GetFreeListNext()
        {
            if ((Header().Flags & (int)StoreFlags.HasSystemFields) == 0)
                throw new InvalidOperationException("SideStoreBlock.GetFreeListNext: block has no system fields.");
            return (int*)(Buffer + Schema->CalcFreeListOffset(Header().Capacity));
        }

        /// <summary>
        /// 扩容至至少 <paramref name="minCapacity"/>：分配更大的块 → 逐字段拷贝 → 释放旧块。
        /// 扩容后所有 GetArray/GetRevisions/GetFreeListNext 返回的指针失效，需重新获取。
        /// </summary>
        /// <param name="minCapacity">目标最小容量。</param>
        public void EnsureCapacity(int minCapacity)
        {
            ref var hdr = ref Header();
            if (minCapacity <= hdr.Capacity) return;
            int oldCap = hdr.Capacity;
            int newCap = math.max(minCapacity, oldCap * 2);
            int oldBlockBytes = hdr.TotalBlockBytes;
            int newBlockBytes = Schema->CalcBlockBytes(newCap);

            byte* newBuffer = _allocator->AllocateCompanion(newBlockBytes);
            bool hasSysFields = (hdr.Flags & (int)StoreFlags.HasSystemFields) != 0;

            if (hasSysFields)
            {
                int oldRevOff = Schema->CalcRevisionsOffset();
                int newRevOff = oldRevOff;
                UnsafeUtility.MemCpy(newBuffer + newRevOff, Buffer + oldRevOff,
                    (long)oldCap * sizeof(ushort));
                int oldFreeOff = Schema->CalcFreeListOffset(oldCap);
                int newFreeOff = Schema->CalcFreeListOffset(newCap);
                UnsafeUtility.MemCpy(newBuffer + newFreeOff, Buffer + oldFreeOff,
                    (long)oldCap * sizeof(int));
            }

            for (int i = 0; i < Schema->FieldCount; i++)
            {
                int oldOff = Schema->CalcFieldOffset(i, oldCap);
                int newOff = Schema->CalcFieldOffset(i, newCap);
                long copyBytes = (long)oldCap * Schema->FieldElemSizes[i];
                UnsafeUtility.MemCpy(newBuffer + newOff, Buffer + oldOff, copyBytes);
            }

            ref var newHdr = ref *(StoreHeader*)newBuffer;
            newHdr.Capacity = newCap;
            newHdr.Count = hdr.Count;
            newHdr.FieldCount = hdr.FieldCount;
            newHdr.TotalBlockBytes = newBlockBytes;
            newHdr.Flags = hdr.Flags;
            int cacheCount = math.min(Schema->FieldCount, MaxCachedFieldOffsets);
            for (int i = 0; i < cacheCount; i++)
                newHdr.FieldOffsets[i] = Schema->CalcFieldOffset(i, newCap);

            if (hasSysFields)
            {
                int newFreeOff = Schema->CalcFreeListOffset(newCap);
                int* newFreeList = (int*)(newBuffer + newFreeOff);
                for (int i = oldCap; i < newCap - 1; i++)
                    newFreeList[i] = i + 1;
                newFreeList[newCap - 1] = hdr.FreeHead;
                newHdr.FreeHead = oldCap;
            }
            else
            {
                newHdr.FreeHead = -1;
            }

            _allocator->ReleaseCompanion(Buffer, oldBlockBytes);
            Buffer = newBuffer;
        }

        /// <summary>
        /// 重置为空（保留容量，不释放内存）。
        /// FreeList 模式重建 FreeList，Revisions 保留代际不清零。
        /// IndexMapped / Transient 模式仅 Count=0。
        /// </summary>
        public void Reset()
        {
            ref var hdr = ref Header();
            hdr.Count = 0;
            if ((hdr.Flags & (int)StoreFlags.HasSystemFields) != 0)
            {
                int* freeList = GetFreeListNext();
                for (int i = 0; i < hdr.Capacity - 1; i++)
                    freeList[i] = i + 1;
                freeList[hdr.Capacity - 1] = -1;
                hdr.FreeHead = 0;
            }
            else
            {
                hdr.FreeHead = -1;
            }
        }

        /// <summary>
        /// 便利方法：Allocate 失败时自动 EnsureCapacity 并重试。仅 FreeList 模式。
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public int AllocateOrGrow()
        {
            int id = Allocate();
            if (id == -1)
            {
                EnsureCapacity(Header().Capacity * 2);
                id = Allocate();
            }
            return id;
        }
    }
}
