using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Threading;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Jobs.LowLevel.Unsafe;
using Unity.Mathematics;

namespace CustomECS
{
    /// <summary>
    /// 线程局部槽位缓存：每个 Worker 线程持有一个实例，用于摊还全局 CAS 开销。
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct ThreadSlotCache
    {
        /// <summary>当前缓存关联的 Chunk 索引；-1 表示无效。</summary>
        public int ChunkIndex;

        /// <summary>AliveMask 中的 ulong word 索引。</summary>
        public int WordIndex;

        /// <summary>本地可分配位图 (bit=1 = 可分配)。</summary>
        public ulong FreeMask;

        /// <summary>
        /// 空缓存占位实例：ChunkIndex=-1, FreeMask=0。
        /// </summary>
        public static readonly ThreadSlotCache Empty = new ThreadSlotCache { ChunkIndex = -1 };

        /// <summary>
        /// 是否存在可分配的本地槽位。
        /// </summary>
        public bool HasFreeSlot
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => FreeMask != 0;
        }

        /// <summary>
        /// 弹出一个本地空位，返回该位对应的 Chunk 内槽号 (= WordIndex*64 + tzcnt(bit))。
        /// 使用 Kernighan 技巧 <c>FreeMask &amp; (FreeMask - 1)</c> 清除最低置位。
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public int PopSlot()
        {
            int bit = math.tzcnt(FreeMask);
            FreeMask &= FreeMask - 1;
            return WordIndex * 64 + bit;
        }
    }

    /// <summary>
    /// 分层无锁位图槽分配器 + 线程局部缓存。每个 <see cref="Archetype"/> 持有一个实例。
    /// L1 Summary 位图快速定位有空位的 Chunk；L0 Detail 位图即 Chunk 内 AliveMask。
    /// </summary>
    public unsafe struct ChunkSlotAllocator : IDisposable
    {
        [NativeDisableUnsafePtrRestriction] private ulong* _l1Summary;
        private int _l1WordCount;
        private int _maxChunks;

        [NativeDisableUnsafePtrRestriction] private int* _chunkAliveCounts;
        [NativeDisableUnsafePtrRestriction] private int* _chunkHighWaterMarks;

        [NativeDisableUnsafePtrRestriction] private ThreadSlotCache* _threadCaches;
        private int _maxThreads;

        private int _aliveMaskWordsPerChunk;
        private int _aliveMaskBytesPerChunk;
        private int _capacityPerChunk;

        [NativeDisableUnsafePtrRestriction] private IntPtr* _chunkPtrsRef;
        private int _registeredChunks;

        private Allocator _allocator;

        /// <summary>
        /// 已注册的 Chunk 数量（由 Archetype 每次 AllocNewChunk 后 RegisterChunk）。
        /// </summary>
        public int RegisteredChunkCount => _registeredChunks;

        /// <summary>
        /// 每个 Chunk 的 AliveMask word 数量（= ceil(capacity/64)）。
        /// </summary>
        public int AliveMaskWordsPerChunk
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => _aliveMaskWordsPerChunk;
        }

        /// <summary>
        /// 每个 Chunk 的 AliveMask 字节数（= AliveMaskWordsPerChunk * 8）。
        /// </summary>
        public int AliveMaskBytesPerChunk
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => _aliveMaskBytesPerChunk;
        }

        /// <summary>
        /// 每个 Chunk 的容量（由 Archetype 预计算）。
        /// </summary>
        public int CapacityPerChunk
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => _capacityPerChunk;
        }

        /// <summary>
        /// 读取指定 Chunk 的存活计数。
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public int GetAliveCount(int chunkIndex) => _chunkAliveCounts[chunkIndex];

        /// <summary>
        /// 读取指定 Chunk 的 HighWaterMark。
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public int GetHighWaterMark(int chunkIndex) => _chunkHighWaterMarks[chunkIndex];

        /// <summary>
        /// 创建分配器。必须在 Archetype.Create 中通过 <see cref="SetChunkPtrsRef"/> 绑定 Chunks 列表。
        /// </summary>
        /// <param name="capacityPerChunk">Chunk 容量（由 Archetype 计算）。</param>
        /// <param name="initialMaxChunks">初始预留的 Chunk 数量上限。</param>
        /// <param name="allocator">Unity 分配器。</param>
        public static ChunkSlotAllocator Create(int capacityPerChunk, int initialMaxChunks, Allocator allocator)
        {
            if (initialMaxChunks < 64) initialMaxChunks = 64;
            var a = new ChunkSlotAllocator
            {
                _allocator = allocator,
                _capacityPerChunk = capacityPerChunk,
                _aliveMaskWordsPerChunk = (capacityPerChunk + 63) >> 6,
            };
            a._aliveMaskBytesPerChunk = a._aliveMaskWordsPerChunk * 8;
            a._maxChunks = initialMaxChunks;
            a._l1WordCount = (initialMaxChunks + 63) >> 6;

            a._l1Summary = (ulong*)UnsafeUtility.Malloc(
                sizeof(ulong) * (long)a._l1WordCount, sizeof(ulong), allocator);
            UnsafeUtility.MemClear(a._l1Summary, sizeof(ulong) * (long)a._l1WordCount);

            a._chunkAliveCounts = (int*)UnsafeUtility.Malloc(
                sizeof(int) * (long)initialMaxChunks, sizeof(int), allocator);
            UnsafeUtility.MemClear(a._chunkAliveCounts, sizeof(int) * (long)initialMaxChunks);

            a._chunkHighWaterMarks = (int*)UnsafeUtility.Malloc(
                sizeof(int) * (long)initialMaxChunks, sizeof(int), allocator);
            UnsafeUtility.MemClear(a._chunkHighWaterMarks, sizeof(int) * (long)initialMaxChunks);

            a._maxThreads = JobsUtility.MaxJobThreadCount + 1;
            a._threadCaches = (ThreadSlotCache*)UnsafeUtility.Malloc(
                sizeof(ThreadSlotCache) * (long)a._maxThreads, sizeof(ThreadSlotCache), allocator);
            for (int i = 0; i < a._maxThreads; i++) a._threadCaches[i] = ThreadSlotCache.Empty;

            a._chunkPtrsRef = null;
            a._registeredChunks = 0;
            return a;
        }

        /// <summary>
        /// 绑定 Archetype.Chunks 底层指针数组。允许 SlotAllocator 在运行时通过索引读取 Chunk buffer。
        /// </summary>
        /// <param name="chunkPtrsRef">指向 <see cref="UnsafeList{IntPtr}"/> 内部 Ptr 的指针。</param>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void SetChunkPtrsRef(IntPtr* chunkPtrsRef)
        {
            _chunkPtrsRef = chunkPtrsRef;
        }

        /// <summary>
        /// 释放所有内部分配。
        /// </summary>
        public void Dispose()
        {
            if (_l1Summary != null) { UnsafeUtility.Free(_l1Summary, _allocator); _l1Summary = null; }
            if (_chunkAliveCounts != null) { UnsafeUtility.Free(_chunkAliveCounts, _allocator); _chunkAliveCounts = null; }
            if (_chunkHighWaterMarks != null) { UnsafeUtility.Free(_chunkHighWaterMarks, _allocator); _chunkHighWaterMarks = null; }
            if (_threadCaches != null) { UnsafeUtility.Free(_threadCaches, _allocator); _threadCaches = null; }
        }

        /// <summary>
        /// 注册新 Chunk：设置 L1 对应位 = 1（表示该 Chunk 全空），并将 HWM 和 AliveCount 清零。
        /// 必要时扩容内部数组。
        /// </summary>
        /// <param name="chunkIndex">新 Chunk 在 Archetype.Chunks 中的索引。</param>
        public void RegisterChunk(int chunkIndex)
        {
            if (chunkIndex >= _maxChunks)
            {
                GrowChunkArrays(chunkIndex + 1);
            }
            _chunkAliveCounts[chunkIndex] = 0;
            _chunkHighWaterMarks[chunkIndex] = 0;
            SetL1Bit(chunkIndex);
            if (chunkIndex >= _registeredChunks) _registeredChunks = chunkIndex + 1;
        }

        /// <summary>
        /// 注销 Chunk：清除 L1 对应位，重置计数。
        /// </summary>
        public void UnregisterChunk(int chunkIndex)
        {
            ClearL1Bit(chunkIndex);
            _chunkAliveCounts[chunkIndex] = 0;
            _chunkHighWaterMarks[chunkIndex] = 0;
        }

        /// <summary>
        /// 从 threadIndex 对应的本地缓存或全局 L0/L1 分配一个槽位。
        /// </summary>
        /// <param name="threadIndex">Unity Job 线程索引 (0..MaxJobThreadCount)。</param>
        /// <returns>(chunkIndex, slot)；chunkIndex=-1 时表示所有 Chunk 已满，调用方需新建 Chunk 后重试。</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public (int chunkIndex, int slot) AllocSingle(int threadIndex)
        {
            if ((uint)threadIndex >= (uint)_maxThreads) threadIndex = 0;
            ref var cache = ref _threadCaches[threadIndex];
            if (cache.HasFreeSlot)
            {
                int slot = cache.PopSlot();
                return (cache.ChunkIndex, slot);
            }
            return RefillAndAlloc(threadIndex);
        }

        /// <summary>
        /// 本地缓存耗尽时的补货逻辑：扫描 L1 找有空位的 Chunk，
        /// 再通过 <see cref="TryClaimWordFromChunk"/> 原子声称一个 word 的空位。
        /// </summary>
        private (int chunkIndex, int slot) RefillAndAlloc(int threadIndex)
        {
            for (int w = 0; w < _l1WordCount; w++)
            {
                ulong summary = Volatile.Read(ref _l1Summary[w]);
                while (summary != 0)
                {
                    int chunkBit = math.tzcnt(summary);
                    int ci = w * 64 + chunkBit;
                    if (ci >= _registeredChunks)
                    {
                        summary &= summary - 1;
                        continue;
                    }
                    if (TryClaimWordFromChunk(ci, threadIndex, out int slot))
                        return (ci, slot);
                    summary &= summary - 1;
                }
            }
            return (-1, -1);
        }

        /// <summary>
        /// 尝试从指定 Chunk 声称一个 word 的全部空位到 threadIndex 的本地缓存。
        /// 双阶段：先扫描 [0, HWM) 的死槽，再扫描 [HWM, Capacity) 的 virgin 槽并同步推进 HWM。
        /// </summary>
        /// <param name="chunkIndex">目标 Chunk 索引。</param>
        /// <param name="threadIndex">调用线程索引。</param>
        /// <param name="slot">输出：弹出的首个 slot。</param>
        /// <returns>声称成功返回 true；该 Chunk 全满或竞争失败返回 false。</returns>
        private bool TryClaimWordFromChunk(int chunkIndex, int threadIndex, out int slot)
        {
            ArchetypeChunk chunk = GetChunk(chunkIndex);
            ulong* aliveMask = chunk.GetAliveMask();
            int hwm = Volatile.Read(ref chunk.Header().HighWaterMark);
            int hwmWord = hwm >> 6;
            int hwmBit = hwm & 63;

            int maxWord = _aliveMaskWordsPerChunk;
            int phase1End = math.min(maxWord - 1, hwmWord);
            for (int wi = 0; wi <= phase1End; wi++)
            {
                ulong oldMask = Volatile.Read(ref aliveMask[wi]);
                ulong validMask;
                if (wi < hwmWord)
                {
                    validMask = ~0UL;
                }
                else if (hwmBit == 0)
                {
                    break;
                }
                else
                {
                    validMask = (1UL << hwmBit) - 1;
                }
                validMask &= GetValidMask(wi);
                ulong freeBits = ~oldMask & validMask;
                if (freeBits == 0) continue;
                ulong newMask = oldMask | freeBits;
                if (Interlocked.CompareExchange(
                        ref ((long*)aliveMask)[wi], (long)newMask, (long)oldMask) == (long)oldMask)
                {
                    ref var cache = ref _threadCaches[threadIndex];
                    cache.ChunkIndex = chunkIndex;
                    cache.WordIndex = wi;
                    cache.FreeMask = freeBits;
                    slot = cache.PopSlot();
                    int newAlive = Interlocked.Add(ref _chunkAliveCounts[chunkIndex], math.countbits(freeBits));
                    if (newAlive >= _capacityPerChunk) ClearL1Bit(chunkIndex);
                    return true;
                }
            }

            int phase2Start = math.max(0, hwmWord);
            for (int wi = phase2Start; wi < maxWord; wi++)
            {
                ulong oldMask = Volatile.Read(ref aliveMask[wi]);
                ulong lowerBound = (wi == hwmWord && hwmBit > 0) ? (1UL << hwmBit) - 1 : 0UL;
                ulong upperBound = GetValidMask(wi);
                ulong validMask = upperBound & ~lowerBound;
                ulong freeBits = ~oldMask & validMask;
                if (freeBits == 0) continue;
                ulong newMask = oldMask | freeBits;
                if (Interlocked.CompareExchange(
                        ref ((long*)aliveMask)[wi], (long)newMask, (long)oldMask) == (long)oldMask)
                {
                    int highestClaimedBit = wi * 64 + (63 - math.lzcnt(freeBits));
                    chunk.AdvanceHighWaterMarkTo(highestClaimedBit + 1);
                    UpdateHighWaterMarkCache(chunkIndex, highestClaimedBit + 1);
                    ref var cache = ref _threadCaches[threadIndex];
                    cache.ChunkIndex = chunkIndex;
                    cache.WordIndex = wi;
                    cache.FreeMask = freeBits;
                    slot = cache.PopSlot();
                    int newAlive = Interlocked.Add(ref _chunkAliveCounts[chunkIndex], math.countbits(freeBits));
                    if (newAlive >= _capacityPerChunk) ClearL1Bit(chunkIndex);
                    return true;
                }
            }

            slot = -1;
            return false;
        }

        /// <summary>
        /// 在指定 Chunk 的 HighWaterMark 处连续分配 count 个槽，返回起始 slot。
        /// 空间不足返回 -1 并回滚 HWM。
        /// </summary>
        /// <param name="chunkIndex">目标 Chunk 索引。</param>
        /// <param name="count">连续槽数量。</param>
        public int AllocContiguous(int chunkIndex, int count)
        {
            int hwm = Interlocked.Add(ref _chunkHighWaterMarks[chunkIndex], count) - count;
            if (hwm + count > _capacityPerChunk)
            {
                Interlocked.Add(ref _chunkHighWaterMarks[chunkIndex], -count);
                return -1;
            }
            SetAliveRange(chunkIndex, hwm, count);
            Interlocked.Add(ref _chunkAliveCounts[chunkIndex], count);
            ArchetypeChunk chunk = GetChunk(chunkIndex);
            chunk.AdvanceHighWaterMarkTo(hwm + count);
            int newAlive = Volatile.Read(ref _chunkAliveCounts[chunkIndex]);
            if (newAlive >= _capacityPerChunk) ClearL1Bit(chunkIndex);
            return hwm;
        }

        /// <summary>
        /// 为连续分配寻找具有足够尾部空间的 Chunk；找不到返回 -1。
        /// 从最近注册的 Chunk 开始向前搜索（更大概率尾部有空间）。
        /// </summary>
        public int FindChunkForContiguous(int count)
        {
            for (int ci = _registeredChunks - 1; ci >= 0; ci--)
            {
                int remaining = _capacityPerChunk - _chunkHighWaterMarks[ci];
                if (remaining >= count) return ci;
            }
            return -1;
        }

        /// <summary>
        /// 软删除一个槽位：原子清除 AliveMask 中的位并递减存活计数。
        /// 同时重置 L1 对应位（表示该 Chunk 现在有空位可分配）。
        /// </summary>
        public void FreeSlot(int chunkIndex, int slot)
        {
            int wi = slot >> 6;
            ulong bit = 1UL << (slot & 63);
            ArchetypeChunk chunk = GetChunk(chunkIndex);
            ulong* aliveMask = chunk.GetAliveMask();
            long oldVal, newVal;
            do
            {
                oldVal = (long)Volatile.Read(ref aliveMask[wi]);
                newVal = (long)((ulong)oldVal & ~bit);
            } while (Interlocked.CompareExchange(ref ((long*)aliveMask)[wi], newVal, oldVal) != oldVal);
            Interlocked.Decrement(ref _chunkAliveCounts[chunkIndex]);
            SetL1Bit(chunkIndex);
        }

        /// <summary>
        /// 获取指定 Chunk 的 AliveMask 起始指针。
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public ulong* GetAliveMask(int chunkIndex) => GetChunk(chunkIndex).GetAliveMask();

        /// <summary>
        /// 计算给定 word 中实际有效位的掩码（最后一个 word 可能只有部分位有效）。
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private ulong GetValidMask(int wordIndex)
        {
            int bitsInWord = _capacityPerChunk - wordIndex * 64;
            if (bitsInWord >= 64) return ~0UL;
            if (bitsInWord <= 0) return 0UL;
            return (1UL << bitsInWord) - 1;
        }

        /// <summary>
        /// 批量将 [startSlot, startSlot+count) 范围的 AliveMask 位设为 1。
        /// 使用 CAS 保证与其他并发操作的正确性。
        /// </summary>
        private void SetAliveRange(int chunkIndex, int startSlot, int count)
        {
            ArchetypeChunk chunk = GetChunk(chunkIndex);
            ulong* aliveMask = chunk.GetAliveMask();
            int endSlot = startSlot + count;
            int firstWord = startSlot >> 6;
            int lastWord = (endSlot - 1) >> 6;
            for (int wi = firstWord; wi <= lastWord; wi++)
            {
                int lo = math.max(0, startSlot - wi * 64);
                int hi = math.min(63, endSlot - 1 - wi * 64);
                ulong mask = (hi - lo + 1 == 64)
                    ? ~0UL
                    : (((1UL << (hi - lo + 1)) - 1) << lo);
                long oldVal, newVal;
                do
                {
                    oldVal = (long)Volatile.Read(ref aliveMask[wi]);
                    newVal = (long)((ulong)oldVal | mask);
                } while (Interlocked.CompareExchange(ref ((long*)aliveMask)[wi], newVal, oldVal) != oldVal);
            }
        }

        /// <summary>
        /// 原子地将 _chunkHighWaterMarks[chunkIndex] 推进至 target。
        /// </summary>
        private void UpdateHighWaterMarkCache(int chunkIndex, int target)
        {
            int current;
            do
            {
                current = Volatile.Read(ref _chunkHighWaterMarks[chunkIndex]);
                if (target <= current) return;
            } while (Interlocked.CompareExchange(ref _chunkHighWaterMarks[chunkIndex], target, current) != current);
        }

        /// <summary>
        /// 原子将 L1 Summary 中对应位置 1。
        /// </summary>
        private void SetL1Bit(int chunkIndex)
        {
            int wi = chunkIndex >> 6;
            ulong bit = 1UL << (chunkIndex & 63);
            long oldVal, newVal;
            do
            {
                oldVal = (long)Volatile.Read(ref _l1Summary[wi]);
                newVal = (long)((ulong)oldVal | bit);
            } while (Interlocked.CompareExchange(ref ((long*)_l1Summary)[wi], newVal, oldVal) != oldVal);
        }

        /// <summary>
        /// 原子将 L1 Summary 中对应位置 0。
        /// </summary>
        private void ClearL1Bit(int chunkIndex)
        {
            int wi = chunkIndex >> 6;
            ulong bit = 1UL << (chunkIndex & 63);
            long oldVal, newVal;
            do
            {
                oldVal = (long)Volatile.Read(ref _l1Summary[wi]);
                newVal = (long)((ulong)oldVal & ~bit);
            } while (Interlocked.CompareExchange(ref ((long*)_l1Summary)[wi], newVal, oldVal) != oldVal);
        }

        /// <summary>
        /// 从 Archetype.Chunks 列表获取指定索引的 Chunk 视图。
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private ArchetypeChunk GetChunk(int chunkIndex)
        {
            byte* buffer = (byte*)_chunkPtrsRef[chunkIndex];
            return new ArchetypeChunk { Buffer = buffer };
        }

        // ─────────── Defragment 专用方法（仅限主线程，帧间调用） ───────────

        /// <summary>
        /// 单线程直写：在指定 Chunk 的指定 slot 上设置 AliveMask 位为 1，递增 AliveCount，必要时推进 HighWaterMark。
        /// 仅供 <see cref="Archetype.Defragment"/> 使用；并行场景下请使用 <see cref="AllocSingle"/>。
        /// </summary>
        /// <param name="chunkIndex">目标 Chunk 索引。</param>
        /// <param name="slot">目标槽号（调用方已确认该位为 0 / 空闲）。</param>
        internal void ForceClaimSlot(int chunkIndex, int slot)
        {
            ArchetypeChunk chunk = GetChunk(chunkIndex);
            ulong* aliveMask = chunk.GetAliveMask();
            int wi = slot >> 6;
            aliveMask[wi] |= 1UL << (slot & 63);
            _chunkAliveCounts[chunkIndex]++;
            if (slot + 1 > _chunkHighWaterMarks[chunkIndex])
            {
                _chunkHighWaterMarks[chunkIndex] = slot + 1;
                chunk.AdvanceHighWaterMarkTo(slot + 1);
            }
            if (_chunkAliveCounts[chunkIndex] >= _capacityPerChunk)
                ClearL1Bit(chunkIndex);
            else
                SetL1Bit(chunkIndex);
        }

        /// <summary>
        /// 单线程直写：清除 AliveMask 位、递减 AliveCount、恢复 L1 位。
        /// 仅供 <see cref="Archetype.Defragment"/> 使用；并行场景下请使用 <see cref="FreeSlot"/>。
        /// </summary>
        /// <param name="chunkIndex">源 Chunk 索引。</param>
        /// <param name="slot">源槽号（调用方已确认该位为 1 / 存活）。</param>
        internal void ForceReleaseSlot(int chunkIndex, int slot)
        {
            ArchetypeChunk chunk = GetChunk(chunkIndex);
            ulong* aliveMask = chunk.GetAliveMask();
            int wi = slot >> 6;
            aliveMask[wi] &= ~(1UL << (slot & 63));
            _chunkAliveCounts[chunkIndex]--;
            SetL1Bit(chunkIndex);
        }

        /// <summary>
        /// 清空所有线程的 SlotCache，防止碎片整理后缓存指向已释放 / 已迁移的 Chunk。
        /// </summary>
        internal void InvalidateAllCaches()
        {
            for (int t = 0; t < _maxThreads; t++)
                _threadCaches[t] = ThreadSlotCache.Empty;
        }

        /// <summary>
        /// 将 <see cref="RegisteredChunkCount"/> 缩减到 <paramref name="newCount"/>（碎片整理释放尾部空 Chunk 后）。
        /// </summary>
        /// <param name="newCount">新的已注册 Chunk 数量。</param>
        internal void ShrinkRegisteredCount(int newCount)
        {
            if (newCount < _registeredChunks)
                _registeredChunks = newCount;
        }

        // ─────────── 内部扩容 ───────────

        /// <summary>
        /// 扩容内部 per-chunk 数组到至少 newMaxChunks。
        /// </summary>
        private void GrowChunkArrays(int newMaxChunks)
        {
            int newCap = math.max(newMaxChunks, _maxChunks * 2);
            int newL1WordCount = (newCap + 63) >> 6;

            int* newCounts = (int*)UnsafeUtility.Malloc(sizeof(int) * (long)newCap, sizeof(int), _allocator);
            int* newHwm = (int*)UnsafeUtility.Malloc(sizeof(int) * (long)newCap, sizeof(int), _allocator);
            ulong* newL1 = (ulong*)UnsafeUtility.Malloc(sizeof(ulong) * (long)newL1WordCount, sizeof(ulong), _allocator);
            UnsafeUtility.MemClear(newCounts, sizeof(int) * (long)newCap);
            UnsafeUtility.MemClear(newHwm, sizeof(int) * (long)newCap);
            UnsafeUtility.MemClear(newL1, sizeof(ulong) * (long)newL1WordCount);

            UnsafeUtility.MemCpy(newCounts, _chunkAliveCounts, sizeof(int) * (long)_maxChunks);
            UnsafeUtility.MemCpy(newHwm, _chunkHighWaterMarks, sizeof(int) * (long)_maxChunks);
            UnsafeUtility.MemCpy(newL1, _l1Summary, sizeof(ulong) * (long)_l1WordCount);

            UnsafeUtility.Free(_chunkAliveCounts, _allocator);
            UnsafeUtility.Free(_chunkHighWaterMarks, _allocator);
            UnsafeUtility.Free(_l1Summary, _allocator);

            _chunkAliveCounts = newCounts;
            _chunkHighWaterMarks = newHwm;
            _l1Summary = newL1;
            _maxChunks = newCap;
            _l1WordCount = newL1WordCount;
        }
    }
}
