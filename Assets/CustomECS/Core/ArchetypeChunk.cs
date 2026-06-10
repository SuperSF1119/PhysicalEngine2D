using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Threading;
using Unity.Collections.LowLevel.Unsafe;

namespace CustomECS
{
    /// <summary>
    /// Chunk 头部元数据，占据 Chunk 起始 48 字节。
    /// 包含 Archetype 索引、容量、存活计数、HighWaterMark 以及 Companion Slot 指针数组。
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    internal unsafe struct ChunkHeader
    {
        /// <summary>该 Chunk 所属 Archetype 的索引。</summary>
        public int ArchetypeIndex;

        /// <summary>该 Chunk 可容纳的最大 entity 数（由 Archetype 预计算）。</summary>
        public int Capacity;

        /// <summary>当前存活 entity 数量，原子更新。</summary>
        public int AliveCount;

        /// <summary>已使用过的最高槽 + 1；SIMD 迭代以此为上界。</summary>
        public int HighWaterMark;

        /// <summary>
        /// Companion Chunk 指针数组。4 × 8B = 32B。
        /// 每个 slot 存放对应 Companion Chunk 的数据起始地址（byte* 以 long 存放）。
        /// Phase 1 未启用时全部为 0。
        /// </summary>
        public fixed long CompanionSlots[4];
    }

    /// <summary>
    /// 16KB 定长 Chunk 视图结构。SoA 列式存储，软删除 + AliveMask。
    /// 本结构仅是对 <see cref="Buffer"/> 字节数组的轻量封装，内部无额外字段。
    /// </summary>
    public unsafe struct ArchetypeChunk
    {
        /// <summary>
        /// Chunk 的原始内存起始地址（16KB 对齐分配）。
        /// </summary>
        [NativeDisableUnsafePtrRestriction] public byte* Buffer;

        /// <summary>UserData 相对于 Buffer 的偏移量：48B（紧随 ChunkHeader）。</summary>
        public const int UserDataOffset = 48;

        /// <summary>UserData 区域大小：16B（至 64B 边界）。</summary>
        public const int UserDataSize = 16;

        /// <summary>AliveMask 相对于 Buffer 的偏移量：64B（ChunkHeader 48B + UserData 16B）。</summary>
        public const int AliveMaskOffset = 64;

        /// <summary>
        /// 返回 ChunkHeader 的引用（可直接读写）。
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal ref ChunkHeader Header() => ref *(ChunkHeader*)Buffer;

        /// <summary>
        /// 该 Chunk 的容量（固定常量）。
        /// </summary>
        public int Capacity
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => Header().Capacity;
        }

        /// <summary>
        /// 当前存活 entity 数量。
        /// </summary>
        public int AliveCount
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => Header().AliveCount;
        }

        /// <summary>
        /// 已使用过的最高槽 + 1。
        /// </summary>
        public int HighWaterMark
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => Header().HighWaterMark;
        }

        /// <summary>
        /// 获取 16B 用户自定义数据区起始指针（紧随 ChunkHeader）。
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public byte* GetUserData() => Buffer + UserDataOffset;

        /// <summary>
        /// 获取 AliveMask 位图起始指针。位于 64B 边界。
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public ulong* GetAliveMask() => (ulong*)(Buffer + AliveMaskOffset);

        /// <summary>
        /// 原子读取 AliveMask 指定 word 的当前值，适合并发场景下读取。
        /// </summary>
        /// <param name="wordIndex">ulong word 索引。</param>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public ulong GetAliveMaskWord(int wordIndex)
        {
            ref ulong word = ref GetAliveMask()[wordIndex];
            return Volatile.Read(ref word);
        }

        /// <summary>
        /// 计算给定容量所需的 AliveMask ulong word 数量。
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int AliveMaskWordCount(int capacity) => (capacity + 63) >> 6;

        /// <summary>
        /// 获取 SleepMask 位图起始指针。SleepMask 紧随 AliveMask 排列，大小相同。
        /// </summary>
        /// <param name="aliveMaskBytes">AliveMask 的字节数（由 Archetype 预计算）。</param>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public ulong* GetSleepMask(int aliveMaskBytes)
            => (ulong*)(Buffer + AliveMaskOffset + aliveMaskBytes);

        /// <summary>
        /// 获取 EntityIndices（int[Capacity]）数组起始指针。
        /// 布局紧跟 AliveMask + SleepMask（两者同大小）。
        /// </summary>
        /// <param name="aliveMaskBytes">AliveMask 字节数。</param>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public int* GetEntityIndices(int aliveMaskBytes)
            => (int*)(Buffer + AliveMaskOffset + aliveMaskBytes * 2);

        /// <summary>
        /// 获取指定偏移处的组件 SoA 列指针（InChunk 组件）。
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public T* GetComponentArray<T>(int offsetInChunk) where T : unmanaged
            => (T*)(Buffer + offsetInChunk);

        /// <summary>
        /// 非泛型版本：按偏移返回组件列的 void* 起始指针。
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void* GetComponentArrayRaw(int offsetInChunk) => Buffer + offsetInChunk;

        /// <summary>
        /// 获取指定 Companion Slot 的数据指针（无 Companion 时返回 null）。
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public byte* GetCompanionSlot(int slotIndex) => (byte*)Header().CompanionSlots[slotIndex];

        /// <summary>
        /// 获取指定 Companion Slot 中某个 SoA 组件数组的泛型指针。
        /// offsetInCompanion 由 <see cref="Archetype"/> 预计算的 <c>CompanionLayouts</c> 给出。
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public T* GetCompanionArray<T>(int slotIndex, int offsetInCompanion) where T : unmanaged
        {
            byte* companion = GetCompanionSlot(slotIndex);
            return (T*)(companion + offsetInCompanion);
        }

        /// <summary>
        /// 在 Chunk 创建阶段设置指定 Companion Slot 的数据指针。
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void SetCompanionSlot(int slotIndex, byte* companionData)
        {
            Header().CompanionSlots[slotIndex] = (long)companionData;
        }

        /// <summary>
        /// 初始化新 Chunk 的 Header。ChunkAllocator 分配后调用。
        /// </summary>
        /// <param name="archetypeIndex">所属 Archetype 索引。</param>
        /// <param name="capacity">该 Chunk 的容量。</param>
        /// <param name="companionCount">Companion Slot 数量 [0,4]。</param>
        /// <param name="companionPtrs">Companion Chunk 内存指针数组（长度 >= companionCount，可为 null）。</param>
        public void Initialize(int archetypeIndex, int capacity, int companionCount, byte** companionPtrs)
        {
            ref var hdr = ref Header();
            hdr.ArchetypeIndex = archetypeIndex;
            hdr.Capacity = capacity;
            hdr.AliveCount = 0;
            hdr.HighWaterMark = 0;
            for (int i = 0; i < 4; i++)
            {
                hdr.CompanionSlots[i] = (i < companionCount && companionPtrs != null)
                    ? (long)companionPtrs[i]
                    : 0;
            }
        }

        /// <summary>
        /// 原子地将 HighWaterMark 推进至 max(current, target)。
        /// 用于 ChunkSlotAllocator 声称 virgin 槽和 AllocSingle 的安全兜底。
        /// 当 target <= 当前值时零 CAS 开销退出。
        /// </summary>
        /// <param name="target">建议的最小 HWM 值。</param>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void AdvanceHighWaterMarkTo(int target)
        {
            ref int hwm = ref Header().HighWaterMark;
            int current;
            do
            {
                current = Volatile.Read(ref hwm);
                if (target <= current) return;
            } while (Interlocked.CompareExchange(ref hwm, target, current) != current);
        }

        /// <summary>
        /// 从 srcChunk.srcSlot 拷贝共有 InChunk 字段到 this.dstSlot。
        /// 统一按字段粒度操作：AoS 组件的 fieldCount=1 等价原整块 memcpy；
        /// SoA 组件的 fieldCount=N 逐字段拷贝，正确处理散布寻址。
        /// 仅处理 Body Chunk 内组件，Companion 数据由 <see cref="CopyCompanionSlotFrom"/> 处理。
        /// </summary>
        /// <param name="srcChunk">源 Chunk。</param>
        /// <param name="srcSlot">源槽号。</param>
        /// <param name="dstSlot">目标槽号。</param>
        /// <param name="entityIndex">要写入目标 EntityIndices 的 entity index。</param>
        /// <param name="srcFieldOffsets">源字段偏移数组（扁平，所有共享组件的所有字段）。</param>
        /// <param name="dstFieldOffsets">目标字段偏移数组。</param>
        /// <param name="fieldSizes">每个字段的字节大小。</param>
        /// <param name="totalFieldCount">总字段数。</param>
        /// <param name="aliveMaskBytes">this 的 AliveMask 字节数。</param>
        public void CopySlotFrom(
            in ArchetypeChunk srcChunk,
            int srcSlot,
            int dstSlot,
            int entityIndex,
            int* srcFieldOffsets, int* dstFieldOffsets, int* fieldSizes, int totalFieldCount,
            int aliveMaskBytes)
        {
            GetEntityIndices(aliveMaskBytes)[dstSlot] = entityIndex;
            for (int f = 0; f < totalFieldCount; f++)
            {
                int fSz = fieldSizes[f];
                UnsafeUtility.MemCpy(
                    Buffer + dstFieldOffsets[f] + dstSlot * fSz,
                    srcChunk.Buffer + srcFieldOffsets[f] + srcSlot * fSz,
                    fSz);
            }
        }

        /// <summary>
        /// 从源 Chunk 的 Companion Slot 拷贝数据到 this 的 Companion Slot（同 Row 映射）。
        /// Phase 1 占位：仅当 sharedCompanionCount &gt; 0 时才遍历（通常为 0）。
        /// </summary>
        /// <param name="srcChunk">源 Chunk。</param>
        /// <param name="srcRow">源行号。</param>
        /// <param name="dstRow">目标行号。</param>
        /// <param name="srcSlotIndices">源 Companion Slot 索引数组。</param>
        /// <param name="dstSlotIndices">目标 Companion Slot 索引数组。</param>
        /// <param name="sharedCompanionCount">需要迁移的 Slot 数量。</param>
        /// <param name="companionBytesPerEntity">每个 entity 的 Companion 总字节数。</param>
        public void CopyCompanionSlotFrom(
            in ArchetypeChunk srcChunk,
            int srcRow, int dstRow,
            int* srcSlotIndices, int* dstSlotIndices,
            int sharedCompanionCount,
            int companionBytesPerEntity)
        {
            for (int s = 0; s < sharedCompanionCount; s++)
            {
                byte* srcComp = (byte*)srcChunk.Header().CompanionSlots[srcSlotIndices[s]];
                byte* dstComp = (byte*)Header().CompanionSlots[dstSlotIndices[s]];
                if (srcComp == null || dstComp == null) continue;
                UnsafeUtility.MemCpy(
                    dstComp + dstRow * companionBytesPerEntity,
                    srcComp + srcRow * companionBytesPerEntity,
                    companionBytesPerEntity);
            }
        }
    }
}
