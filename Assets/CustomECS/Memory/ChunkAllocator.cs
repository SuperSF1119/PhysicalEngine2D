using System;
using System.Runtime.CompilerServices;
using System.Threading;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Mathematics;

namespace CustomECS
{
    /// <summary>
    /// 固定大小 16KB Body Chunk 池分配器。
    /// 采用 LIFO 空闲栈，保证最近释放的 Chunk 优先复用（cache 热）。
    /// 同时提供 Companion Chunk 的按大小分桶 LIFO 空闲池。
    /// 所有 Alloc/Release/AllocateCompanion/ReleaseCompanion 操作通过 <see cref="_allocLock"/> 串行化，
    /// 便于 Phase 3 的并行 CommandBuffer 回放共享同一分配器。
    /// </summary>
    public unsafe struct ChunkAllocator : IDisposable
    {
        /// <summary>
        /// 分配器自身锁：0 = 可用，1 = 已占用。用 <see cref="Interlocked.CompareExchange(ref int, int, int)"/> 获取。
        /// 粒度较粗但对 Phase 3 的并行回放 (每 CB 约几百条命令、AllocNewChunk 只在 Chunk 填满时触发) 足够。
        /// </summary>
        private int _allocLock;

        /// <summary>
        /// 获取 <see cref="_allocLock"/> 自旋锁。调用方负责在 finally 中释放。
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private void AcquireLock()
        {
            while (Interlocked.CompareExchange(ref _allocLock, 1, 0) != 0)
            {
                // 轻量自旋；典型场景下锁竞争极少。
            }
        }

        /// <summary>
        /// 释放 <see cref="_allocLock"/>。
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private void ReleaseLock()
        {
            Volatile.Write(ref _allocLock, 0);
        }

        /// <summary>Body Chunk 固定大小：16 KB。</summary>
        public const int ChunkSize = 16384;

        /// <summary>Chunk 内存对齐要求：64 字节（cache-line）。</summary>
        public const int ChunkAlign = 64;

        [NativeDisableUnsafePtrRestriction] private byte** _freeStack;
        private int _freeTop;
        private int _freeCapacity;

        private int _totalAllocated;
        private int _activeCount;

        private Allocator _allocator;

        [NativeDisableUnsafePtrRestriction] private byte** _companionFreeStack;
        [NativeDisableUnsafePtrRestriction] private int* _companionFreeSizes;
        private int _companionFreeTop;
        private int _companionFreeCapacity;
        private int _companionTotalAllocated;
        private int _companionActiveCount;

        /// <summary>当前被 Archetype 持有的 Body Chunk 数。</summary>
        public int ActiveCount => _activeCount;

        /// <summary>当前空闲池中的 Body Chunk 数。</summary>
        public int FreeCount => _freeTop + 1;

        /// <summary>累计分配过的 Body Chunk 总数（含空闲池中的）。</summary>
        public int TotalCount => _totalAllocated;

        /// <summary>当前被 Archetype 持有的 Companion Chunk 数。</summary>
        public int CompanionActiveCount => _companionActiveCount;

        /// <summary>当前空闲池中的 Companion Chunk 数。</summary>
        public int CompanionFreeCount => _companionFreeTop + 1;

        /// <summary>
        /// 创建分配器，预分配 initialPoolSize 个 16KB 块进入空闲栈。
        /// </summary>
        /// <param name="initialPoolSize">预分配 Chunk 数量。</param>
        /// <param name="allocator">Unity 分配器。</param>
        public static ChunkAllocator Create(int initialPoolSize, Allocator allocator)
        {
            if (initialPoolSize < 1) initialPoolSize = 1;
            var a = new ChunkAllocator { _allocator = allocator };
            a._freeCapacity = initialPoolSize;
            a._freeStack = (byte**)UnsafeUtility.Malloc(
                sizeof(byte*) * (long)initialPoolSize, sizeof(byte*), allocator);
            for (int i = 0; i < initialPoolSize; i++)
            {
                byte* chunk = (byte*)UnsafeUtility.Malloc(ChunkSize, ChunkAlign, allocator);
                UnsafeUtility.MemClear(chunk, ChunkSize);
                a._freeStack[i] = chunk;
            }
            a._freeTop = initialPoolSize - 1;
            a._totalAllocated = initialPoolSize;
            a._activeCount = 0;

            a._companionFreeCapacity = 16;
            a._companionFreeStack = (byte**)UnsafeUtility.Malloc(
                sizeof(byte*) * (long)a._companionFreeCapacity, sizeof(byte*), allocator);
            a._companionFreeSizes = (int*)UnsafeUtility.Malloc(
                sizeof(int) * (long)a._companionFreeCapacity, sizeof(int), allocator);
            a._companionFreeTop = -1;
            return a;
        }

        /// <summary>
        /// 释放所有空闲栈中的 Chunk 及栈本身。
        /// Active Chunk 由 Archetype 先行归还后才会被释放。
        /// </summary>
        public void Dispose()
        {
            if (_freeStack != null)
            {
                for (int i = 0; i <= _freeTop; i++)
                {
                    if (_freeStack[i] != null)
                        UnsafeUtility.Free(_freeStack[i], _allocator);
                }
                UnsafeUtility.Free(_freeStack, _allocator);
                _freeStack = null;
            }
            if (_companionFreeStack != null)
            {
                for (int i = 0; i <= _companionFreeTop; i++)
                {
                    if (_companionFreeStack[i] != null)
                        UnsafeUtility.Free(_companionFreeStack[i], _allocator);
                }
                UnsafeUtility.Free(_companionFreeStack, _allocator);
                _companionFreeStack = null;
            }
            if (_companionFreeSizes != null)
            {
                UnsafeUtility.Free(_companionFreeSizes, _allocator);
                _companionFreeSizes = null;
            }
            _freeTop = -1;
            _companionFreeTop = -1;
        }

        /// <summary>
        /// 分配一个 16KB Body Chunk。优先从空闲栈 LIFO 弹出，空闲栈空时新分配。
        /// 返回前 <see cref="UnsafeUtility.MemClear"/> 清零以保证数据安全。
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public byte* Allocate()
        {
            AcquireLock();
            byte* chunk;
            try
            {
                if (_freeTop >= 0)
                {
                    chunk = _freeStack[_freeTop];
                    _freeStack[_freeTop--] = null;
                }
                else
                {
                    chunk = (byte*)UnsafeUtility.Malloc(ChunkSize, ChunkAlign, _allocator);
                    _totalAllocated++;
                }
                _activeCount++;
            }
            finally
            {
                ReleaseLock();
            }
            UnsafeUtility.MemClear(chunk, ChunkSize);
            return chunk;
        }

        /// <summary>
        /// 归还一个 Body Chunk 到空闲栈 LIFO 以便复用。
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Release(byte* chunk)
        {
            if (chunk == null) return;
            AcquireLock();
            try
            {
                if (_freeTop + 1 >= _freeCapacity) GrowFreeStack();
                _freeStack[++_freeTop] = chunk;
                _activeCount--;
            }
            finally
            {
                ReleaseLock();
            }
        }

        /// <summary>
        /// 释放空闲栈中超过 keepCount 的 Chunk，真正归还系统内存。
        /// </summary>
        public void TrimExcess(int keepCount = 16)
        {
            while (_freeTop >= keepCount)
            {
                byte* chunk = _freeStack[_freeTop];
                _freeStack[_freeTop--] = null;
                if (chunk != null) UnsafeUtility.Free(chunk, _allocator);
                _totalAllocated--;
            }
        }

        /// <summary>
        /// 空闲栈 2x 扩容。
        /// </summary>
        private void GrowFreeStack()
        {
            int newCap = math.max(16, _freeCapacity * 2);
            byte** newStack = (byte**)UnsafeUtility.Malloc(
                sizeof(byte*) * (long)newCap, sizeof(byte*), _allocator);
            UnsafeUtility.MemClear(newStack, sizeof(byte*) * (long)newCap);
            if (_freeStack != null)
            {
                UnsafeUtility.MemCpy(newStack, _freeStack, sizeof(byte*) * (long)(_freeTop + 1));
                UnsafeUtility.Free(_freeStack, _allocator);
            }
            _freeStack = newStack;
            _freeCapacity = newCap;
        }

        /// <summary>
        /// 为 Companion Chunk 分配指定大小的内存块。
        /// 按大小匹配 LIFO 复用空闲池；未命中则新分配。返回的内存已清零。
        /// Phase 1 未启用 Companion 功能，此方法保留完整实现以便后续扩展。
        /// </summary>
        public byte* AllocateCompanion(int sizeBytes)
        {
            AcquireLock();
            byte* block;
            try
            {
                block = TryPopCompanionFree(sizeBytes);
                if (block == null)
                {
                    block = (byte*)UnsafeUtility.Malloc(sizeBytes, ChunkAlign, _allocator);
                    _companionTotalAllocated++;
                }
                _companionActiveCount++;
            }
            finally
            {
                ReleaseLock();
            }
            UnsafeUtility.MemClear(block, sizeBytes);
            return block;
        }

        /// <summary>
        /// 归还 Companion Chunk 到空闲池。
        /// </summary>
        public void ReleaseCompanion(byte* companionData, int sizeBytes)
        {
            if (companionData == null) return;
            AcquireLock();
            try
            {
                PushCompanionFree(companionData, sizeBytes);
                _companionActiveCount--;
            }
            finally
            {
                ReleaseLock();
            }
        }

        /// <summary>
        /// 通用工具：扩容式重分配（分配新块 + 拷贝旧数据 + 释放旧块）。
        /// </summary>
        public byte* ReallocCompanion(byte* oldBlock, int oldSizeBytes, int newSizeBytes)
        {
            if (newSizeBytes <= oldSizeBytes)
                throw new ArgumentException(
                    $"ReallocCompanion: newSize {newSizeBytes} must exceed oldSize {oldSizeBytes}.");
            byte* newBlock = AllocateCompanion(newSizeBytes);
            if (oldBlock != null)
            {
                UnsafeUtility.MemCpy(newBlock, oldBlock, oldSizeBytes);
                ReleaseCompanion(oldBlock, oldSizeBytes);
            }
            return newBlock;
        }

        /// <summary>
        /// 协同分配一个 Body Chunk 及其所有 Companion Chunk。
        /// companionSlotCount 为 0 时仅分配 Body Chunk。
        /// </summary>
        public byte* AllocateWithCompanions(
            int companionSlotCount,
            int companionSizePerSlot,
            byte** outCompanionPtrs)
        {
            byte* bodyChunk = Allocate();
            for (int s = 0; s < companionSlotCount; s++)
            {
                outCompanionPtrs[s] = AllocateCompanion(companionSizePerSlot);
            }
            return bodyChunk;
        }

        /// <summary>
        /// 协同释放一个 Body Chunk 及其所有 Companion Chunk。
        /// </summary>
        public void ReleaseWithCompanions(
            byte* bodyChunk,
            byte** companionPtrs,
            int companionSlotCount,
            int companionSizePerSlot)
        {
            for (int s = 0; s < companionSlotCount; s++)
            {
                if (companionPtrs[s] != null)
                    ReleaseCompanion(companionPtrs[s], companionSizePerSlot);
            }
            Release(bodyChunk);
        }

        /// <summary>
        /// 裁剪 Companion 空闲池中多余的内存块，归还系统内存。
        /// </summary>
        public void TrimCompanionExcess(int keepCount = 8)
        {
            while (_companionFreeTop >= keepCount)
            {
                byte* block = _companionFreeStack[_companionFreeTop];
                _companionFreeStack[_companionFreeTop] = null;
                _companionFreeSizes[_companionFreeTop] = 0;
                _companionFreeTop--;
                if (block != null) UnsafeUtility.Free(block, _allocator);
                _companionTotalAllocated--;
            }
        }

        /// <summary>
        /// 从 Companion 空闲池 LIFO 弹出一个匹配大小的块；未命中返回 null。
        /// </summary>
        private byte* TryPopCompanionFree(int sizeBytes)
        {
            for (int i = _companionFreeTop; i >= 0; i--)
            {
                if (_companionFreeSizes[i] == sizeBytes)
                {
                    byte* block = _companionFreeStack[i];
                    for (int j = i; j < _companionFreeTop; j++)
                    {
                        _companionFreeStack[j] = _companionFreeStack[j + 1];
                        _companionFreeSizes[j] = _companionFreeSizes[j + 1];
                    }
                    _companionFreeStack[_companionFreeTop] = null;
                    _companionFreeSizes[_companionFreeTop] = 0;
                    _companionFreeTop--;
                    return block;
                }
            }
            return null;
        }

        /// <summary>
        /// 将一个 Companion 块压入空闲池（记录大小以便后续匹配）。
        /// </summary>
        private void PushCompanionFree(byte* block, int sizeBytes)
        {
            if (_companionFreeTop + 1 >= _companionFreeCapacity) GrowCompanionFree();
            _companionFreeTop++;
            _companionFreeStack[_companionFreeTop] = block;
            _companionFreeSizes[_companionFreeTop] = sizeBytes;
        }

        /// <summary>
        /// Companion 空闲池 2x 扩容。
        /// </summary>
        private void GrowCompanionFree()
        {
            int newCap = math.max(16, _companionFreeCapacity * 2);
            byte** newStack = (byte**)UnsafeUtility.Malloc(
                sizeof(byte*) * (long)newCap, sizeof(byte*), _allocator);
            int* newSizes = (int*)UnsafeUtility.Malloc(
                sizeof(int) * (long)newCap, sizeof(int), _allocator);
            UnsafeUtility.MemClear(newStack, sizeof(byte*) * (long)newCap);
            UnsafeUtility.MemClear(newSizes, sizeof(int) * (long)newCap);
            if (_companionFreeStack != null)
            {
                UnsafeUtility.MemCpy(newStack, _companionFreeStack,
                    sizeof(byte*) * (long)(_companionFreeTop + 1));
                UnsafeUtility.MemCpy(newSizes, _companionFreeSizes,
                    sizeof(int) * (long)(_companionFreeTop + 1));
                UnsafeUtility.Free(_companionFreeStack, _allocator);
                UnsafeUtility.Free(_companionFreeSizes, _allocator);
            }
            _companionFreeStack = newStack;
            _companionFreeSizes = newSizes;
            _companionFreeCapacity = newCap;
        }
    }
}
