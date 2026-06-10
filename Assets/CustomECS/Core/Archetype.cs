using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Threading;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Mathematics;

namespace CustomECS
{
    public readonly struct ComponentLayoutContext
    {
        public readonly int ComponentBitIndex;
        public readonly int ComponentIndex;
        public readonly int ComponentSize;
        public readonly int FieldCount;
        public readonly int Capacity;
        public readonly int CurrentOffset;

        public ComponentLayoutContext(
            int componentBitIndex,
            int componentIndex,
            int componentSize,
            int fieldCount,
            int capacity,
            int currentOffset)
        {
            ComponentBitIndex = componentBitIndex;
            ComponentIndex = componentIndex;
            ComponentSize = componentSize;
            FieldCount = fieldCount;
            Capacity = capacity;
            CurrentOffset = currentOffset;
        }
    }

    public readonly struct SoAFieldLayoutContext
    {
        public readonly int ComponentBitIndex;
        public readonly int ComponentIndex;
        public readonly int FieldIndex;
        public readonly int FieldSize;
        public readonly int FieldCount;
        public readonly int Capacity;

        public SoAFieldLayoutContext(
            int componentBitIndex,
            int componentIndex,
            int fieldIndex,
            int fieldSize,
            int fieldCount,
            int capacity)
        {
            ComponentBitIndex = componentBitIndex;
            ComponentIndex = componentIndex;
            FieldIndex = fieldIndex;
            FieldSize = fieldSize;
            FieldCount = fieldCount;
            Capacity = capacity;
        }
    }

    public readonly struct ComponentMemoryLayoutRequest
    {
        public readonly int ComponentBitIndex;
        public readonly int ComponentIndex;
        public readonly int ComponentSize;
        public readonly int FieldCount;
        public readonly int Capacity;
        public readonly int CurrentOffset;
        public readonly int[] FieldSizes;

        public bool IsSoA => FieldCount > 0;

        public ComponentMemoryLayoutRequest(
            int componentBitIndex,
            int componentIndex,
            int componentSize,
            int fieldCount,
            int capacity,
            int currentOffset,
            int[] fieldSizes)
        {
            ComponentBitIndex = componentBitIndex;
            ComponentIndex = componentIndex;
            ComponentSize = componentSize;
            FieldCount = fieldCount;
            Capacity = capacity;
            CurrentOffset = currentOffset;
            FieldSizes = fieldSizes;
        }
    }

    public sealed class ComponentMemoryLayout
    {
        public int ComponentOffset;
        public int EndOffset;
        public int[] FieldOffsets;

        public static ComponentMemoryLayout AoS(int componentOffset, int endOffset)
        {
            return new ComponentMemoryLayout
            {
                ComponentOffset = componentOffset,
                EndOffset = endOffset,
                FieldOffsets = null
            };
        }

        public static ComponentMemoryLayout SoA(int componentOffset, int[] fieldOffsets, int endOffset)
        {
            return new ComponentMemoryLayout
            {
                ComponentOffset = componentOffset,
                EndOffset = endOffset,
                FieldOffsets = fieldOffsets
            };
        }
    }

    public interface IComponentAlignmentRule
    {
        int AlignInChunkDataStart(int offset);

        int AlignSoAFieldStart(int offset, in SoAFieldLayoutContext context);

        int AdvanceAfterSoAField(int fieldStart, int byteCount, in SoAFieldLayoutContext context);

        int AlignAoSComponentEnd(int offset, in ComponentLayoutContext context);
    }

    public interface IComponentMemoryLayoutProvider
    {
        bool TryGetComponentLayout(in ComponentMemoryLayoutRequest request, out ComponentMemoryLayout layout);
    }

    public sealed class SimdSkewComponentAlignmentRule : IComponentAlignmentRule
    {
        public static readonly SimdSkewComponentAlignmentRule Instance = new SimdSkewComponentAlignmentRule();

        public const int SimdColumnAlign = 16;
        public const int CacheLineBytes = 64;

        private SimdSkewComponentAlignmentRule() { }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public int AlignInChunkDataStart(int offset) => AlignCacheLine(offset);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public int AlignSoAFieldStart(int offset, in SoAFieldLayoutContext context)
        {
            offset = AlignSimdColumn(offset);
            int desiredPhase = (context.FieldIndex & 3) * SimdColumnAlign;
            int currentPhase = offset & (CacheLineBytes - 1);
            int delta = (desiredPhase - currentPhase) & (CacheLineBytes - 1);
            return offset + delta;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public int AdvanceAfterSoAField(int fieldStart, int byteCount, in SoAFieldLayoutContext context)
        {
            int offset = fieldStart + byteCount;
            offset = AlignSimdColumn(offset);
            offset += CacheLineBytes;
            var next = new SoAFieldLayoutContext(
                context.ComponentBitIndex,
                context.ComponentIndex,
                context.FieldIndex + 1,
                context.FieldSize,
                context.FieldCount,
                context.Capacity);
            return AlignSoAFieldStart(offset, next);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public int AlignAoSComponentEnd(int offset, in ComponentLayoutContext context) => Align8(offset);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static int Align8(int value) => (value + 7) & ~7;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static int AlignSimdColumn(int value) => (value + SimdColumnAlign - 1) & ~(SimdColumnAlign - 1);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static int AlignCacheLine(int value) => (value + CacheLineBytes - 1) & ~(CacheLineBytes - 1);
    }

    /// <summary>
    /// 描述一条从 srcArchetype +/-组件 迁移到 targetArchetype 的边。
    /// 包含目标索引以及可选的 Companion Slot 映射（Phase 2 起启用）。
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    public unsafe struct TransitionEdge
    {
        /// <summary>触发该迁移的组件 bitIndex。</summary>
        public int BitIndex;
        /// <summary>迁移目标 Archetype 的索引；-1 表示未缓存。</summary>
        public int TargetArchetypeIndex;
        /// <summary>
        /// 可选的 Companion Slot 映射数组 (srcSlot -> dstSlot)。
        /// Phase 2 中物理框架 Companion Slot 保持逻辑一致 (0..3)，
        /// 通常可以根据 Mask &amp; 直接映射，因此保留为 null；后续可用于非对称重排场景。
        /// </summary>
        [NativeDisableUnsafePtrRestriction] public int* CompanionSlotMap;
    }

    /// <summary>
    /// Companion 布局条目：记录一个 Companion 组件在其 Slot 中的 Offset 和 Size。
    /// 所有被占用的逻辑 Slot 共享同一张布局 (Phase 2 假设所有 Slot 组件结构一致)。
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct CompanionLayoutEntry
    {
        /// <summary>该组件在其 Companion Chunk 中的字节偏移（从 slot 起始）。</summary>
        public int Offset;
        /// <summary>该组件的单个元素字节大小。</summary>
        public int Size;
        /// <summary>该组件的 bitIndex（-1 表示未占用）。</summary>
        public int BitIndex;
    }

    /// <summary>
    /// Archetype：同签名 entity 的聚合容器。
    /// 管理一组 <see cref="ArchetypeChunk"/>，负责槽位分配 (<see cref="ChunkSlotAllocator"/>)、组件布局、迁移边缓存。
    /// </summary>
    public unsafe struct Archetype : IDisposable
    {
        /// <summary>
        /// 一个 Archetype 支持的最大 Companion Slot 数，对应 <see cref="ChunkHeader.CompanionSlots"/> 长度。
        /// </summary>
        public const int MaxCompanionSlots = 4;

        /// <summary>该 Archetype 的 256-bit 签名。</summary>
        public ArchetypeSignature Signature;

        /// <summary>该 Archetype 在 World._archetypes 中的索引。</summary>
        public int Index;

        /// <summary>每个 Chunk 可容纳的 entity 数量（由 InChunk 组件大小与 16KB Chunk 决定）。</summary>
        public int EntityCapacityPerChunk;

        /// <summary>每个 Chunk 的 AliveMask 字节数。</summary>
        public int AliveMaskBytesPerChunk;

        /// <summary>InChunk 组件数量。</summary>
        public int ComponentCount;

        /// <summary>InChunk 组件的 bitIndex 数组（长度 = ComponentCount）。</summary>
        [NativeDisableUnsafePtrRestriction] public int* ComponentBitIndices;

        /// <summary>InChunk 组件在 Chunk Buffer 中的字节偏移数组。</summary>
        [NativeDisableUnsafePtrRestriction] public int* ComponentOffsets;

        /// <summary>InChunk 组件的字节大小数组。</summary>
        [NativeDisableUnsafePtrRestriction] public int* ComponentSizes;

        // ─── 字段级 SoA 元数据 ───

        /// <summary>
        /// 每个 InChunk 组件的字段数（AoS = 1，SoA = N）。长度 = ComponentCount。
        /// </summary>
        [NativeDisableUnsafePtrRestriction] public int* ComponentFieldCounts;

        /// <summary>
        /// 扁平字段偏移数组：所有 InChunk 组件的所有字段在 Chunk 内的偏移。
        /// 索引方式：<c>FieldOffsets[FieldStartIndices[comp] + f]</c>。
        /// 长度 = TotalFieldCount。
        /// </summary>
        [NativeDisableUnsafePtrRestriction] public int* FieldOffsets;

        /// <summary>
        /// 扁平字段大小数组，与 FieldOffsets 一一对应。长度 = TotalFieldCount。
        /// </summary>
        [NativeDisableUnsafePtrRestriction] public int* FieldSizes;

        /// <summary>
        /// 每个 InChunk 组件的首字段在 FieldOffsets/FieldSizes 中的起始索引。
        /// 长度 = ComponentCount。
        /// </summary>
        [NativeDisableUnsafePtrRestriction] public int* FieldStartIndices;

        /// <summary>
        /// 所有 InChunk 组件字段累加总数。AoS 组件贡献 1，SoA 组件贡献 N。
        /// </summary>
        public int TotalFieldCount;

        /// <summary>当前已分配的 Chunk 缓冲区指针列表。</summary>
        public UnsafeList<IntPtr> Chunks;

        /// <summary>槽位分配器（每个 Archetype 独立一个）。</summary>
        public ChunkSlotAllocator SlotAllocator;

        /// <summary>
        /// 标记各 Companion Slot 是否被占用的位图 (bit s = 1 代表逻辑 slot s 有 Companion Chunk)。
        /// Phase 2 中仅使用低 4 位。
        /// </summary>
        public uint CompanionSlotMask;

        /// <summary>占用的 Companion Slot 数 = popcount(CompanionSlotMask)。</summary>
        public int CompanionSlotCount;

        /// <summary>每个 Companion Slot 中的组件数量（Phase 2 假设所有占用 Slot 布局一致）。</summary>
        public int CompanionComponentsPerSlot;

        /// <summary>每个 Companion Slot 的字节大小（= Σ Align64(Capacity * elemSize)）。</summary>
        public int CompanionBytesPerSlot;

        /// <summary>
        /// Companion 布局数组（长度 = CompanionComponentsPerSlot）。
        /// 所有占用 Slot 共享同一张布局：<c>CompanionLayouts[componentIndex] = (Offset, Size, BitIndex)</c>。
        /// </summary>
        [NativeDisableUnsafePtrRestriction] public CompanionLayoutEntry* CompanionLayouts;

        [NativeDisableUnsafePtrRestriction] private int* _addTargetByBit;
        [NativeDisableUnsafePtrRestriction] private int* _removeTargetByBit;

        private Allocator _allocator;

        /// <summary>
        /// 结构扩容锁：保护 <see cref="AllocNewChunk"/> 对 <see cref="Chunks"/> / <see cref="SlotAllocator"/> 的并发修改。
        /// 0 = 空闲，1 = 被持有。用 <see cref="Interlocked.CompareExchange(ref int, int, int)"/> 获取。
        /// </summary>
        private int _chunkAddLock;

        /// <summary>
        /// Chunks 初始预留容量：避免并行 Playback 期间触发 UnsafeList 重分配导致 <see cref="ChunkSlotAllocator"/>
        /// 持有的 _chunkPtrsRef 指针失效。
        /// 16384 个 Chunk 可支撑单 Archetype 约 5M 实体（按每 Chunk ~300 slot 估算），
        /// 额外内存开销约 258KB/Archetype（128KB Chunks 列表 + 130KB SlotAllocator 数组）。
        /// </summary>
        private const int InitialChunkCapacity = 16384;

        /// <summary>
        /// 当前 Chunk 数。
        /// </summary>
        public int ChunkCount
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => Chunks.Length;
        }

        /// <summary>
        /// 创建 Archetype：根据 signature 计算组件布局、Chunk 容量、初始化 SlotAllocator。
        /// InChunk 组件按 bitIndex 升序分列到 Body Chunk；Companion 组件按 (slot, componentIndex) 归类到独立的 Companion Chunk。
        /// </summary>
        /// <param name="signature">组件签名。</param>
        /// <param name="index">World._archetypes 中分配到的索引。</param>
        /// <param name="allocator">Unity 分配器。</param>
        public static Archetype Create(
            ArchetypeSignature signature,
            int index,
            Allocator allocator,
            IComponentAlignmentRule alignmentRule = null,
            IComponentMemoryLayoutProvider layoutProvider = null)
        {
            alignmentRule ??= SimdSkewComponentAlignmentRule.Instance;
            var arch = new Archetype
            {
                Signature = signature,
                Index = index,
                _allocator = allocator,
            };

            int inChunkCount = 0;
            int companionCount = 0;
            uint slotMask = 0;
            foreach (int bi in signature)
            {
                if (EcsTypeRegistry.IsCompanion(bi))
                {
                    companionCount++;
                    int s = EcsTypeRegistry.GetCompanionSlot(bi);
                    if ((uint)s >= (uint)MaxCompanionSlots)
                    {
                        throw new InvalidOperationException(
                            $"Archetype.Create: Companion Slot {s} for bitIndex {bi} out of range [0,{MaxCompanionSlots}).");
                    }
                    slotMask |= 1u << s;
                }
                else
                {
                    inChunkCount++;
                }
            }
            int slotCount = PopCount4(slotMask);
            int componentsPerSlot = slotCount > 0 ? companionCount / slotCount : 0;
            if (slotCount > 0 && componentsPerSlot * slotCount != companionCount)
            {
                throw new InvalidOperationException(
                    $"Archetype.Create: Companion components ({companionCount}) not divisible by occupied slot count ({slotCount}). " +
                    "Phase 2 requires all occupied Companion Slots to have an identical component set.");
            }

            arch.ComponentCount = inChunkCount;
            int perEntityBytes = 4; // EntityIndex 4B per entity
            int totalFields = 0;
            if (inChunkCount > 0)
            {
                arch.ComponentBitIndices = (int*)UnsafeUtility.Malloc(
                    sizeof(int) * (long)inChunkCount, sizeof(int), allocator);
                arch.ComponentOffsets = (int*)UnsafeUtility.Malloc(
                    sizeof(int) * (long)inChunkCount, sizeof(int), allocator);
                arch.ComponentSizes = (int*)UnsafeUtility.Malloc(
                    sizeof(int) * (long)inChunkCount, sizeof(int), allocator);
                arch.ComponentFieldCounts = (int*)UnsafeUtility.Malloc(
                    sizeof(int) * (long)inChunkCount, sizeof(int), allocator);
                arch.FieldStartIndices = (int*)UnsafeUtility.Malloc(
                    sizeof(int) * (long)inChunkCount, sizeof(int), allocator);

                int ci = 0;
                foreach (int bi in signature)
                {
                    if (EcsTypeRegistry.IsCompanion(bi)) continue;
                    arch.ComponentBitIndices[ci] = bi;
                    int size = EcsTypeRegistry.GetSize(bi);
                    arch.ComponentSizes[ci] = size;
                    perEntityBytes += size;

                    int fc = FieldMeta.FieldCounts[bi];
                    arch.ComponentFieldCounts[ci] = fc > 0 ? fc : 1;
                    totalFields += fc > 0 ? fc : 1;
                    ci++;
                }

                arch.FieldOffsets = (int*)UnsafeUtility.Malloc(
                    sizeof(int) * (long)totalFields, sizeof(int), allocator);
                arch.FieldSizes = (int*)UnsafeUtility.Malloc(
                    sizeof(int) * (long)totalFields, sizeof(int), allocator);
            }
            arch.TotalFieldCount = totalFields;

            arch.EntityCapacityPerChunk = inChunkCount > 0
                ? CalculateEntityCapacity(arch.ComponentBitIndices, inChunkCount, perEntityBytes, alignmentRule, layoutProvider)
                : 1024;
            int capacity = arch.EntityCapacityPerChunk;
            int maskBytes = ((capacity + 63) >> 6) * 8;
            arch.AliveMaskBytesPerChunk = maskBytes;

            if (inChunkCount > 0)
            {
                int offset = BeginInChunkDataOffset(capacity, maskBytes, alignmentRule);

                int fieldIdx = 0;
                for (int i = 0; i < inChunkCount; i++)
                {
                    int bi = arch.ComponentBitIndices[i];
                    int fc = FieldMeta.FieldCounts[bi];
                    arch.FieldStartIndices[i] = fieldIdx;
                    var componentLayout = new ComponentLayoutContext(
                        bi, i, arch.ComponentSizes[i], fc, capacity, offset);

                    if (TryApplyCustomComponentLayout(
                            layoutProvider, in componentLayout, fieldIdx,
                            arch.ComponentOffsets, arch.FieldOffsets, arch.FieldSizes,
                            out int customEnd))
                    {
                        offset = customEnd;
                        fieldIdx += fc > 0 ? fc : 1;
                    }
                    else if (fc > 0)
                    {
                        var firstField = new SoAFieldLayoutContext(
                            bi, i, 0, FieldMeta.FieldSizes[bi][0], fc, capacity);
                        offset = alignmentRule.AlignSoAFieldStart(offset, in firstField);
                        arch.ComponentOffsets[i] = offset;
                        // SoA 组件：每个字段单独一列
                        arch.ComponentOffsets[i] = offset;
                        for (int f = 0; f < fc; f++)
                        {
                            if (f > 0)
                            {
                                var alignField = new SoAFieldLayoutContext(
                                    bi, i, f, FieldMeta.FieldSizes[bi][f], fc, capacity);
                                offset = alignmentRule.AlignSoAFieldStart(offset, in alignField);
                            }
                            arch.FieldOffsets[fieldIdx] = offset;
                            int fSz = FieldMeta.FieldSizes[bi][f];
                            arch.FieldSizes[fieldIdx] = fSz;
                            var advanceField = new SoAFieldLayoutContext(
                                bi, i, f, fSz, fc, capacity);
                            offset = alignmentRule.AdvanceAfterSoAField(offset, capacity * fSz, in advanceField);
                            fieldIdx++;
                        }
                    }
                    else
                    {
                        arch.ComponentOffsets[i] = offset;
                        arch.FieldOffsets[fieldIdx] = offset;
                        // AoS 组件：整体作为 1 个字段
                        arch.FieldOffsets[fieldIdx] = offset;
                        arch.FieldSizes[fieldIdx] = arch.ComponentSizes[i];
                        offset += capacity * arch.ComponentSizes[i];
                        offset = alignmentRule.AlignAoSComponentEnd(offset, in componentLayout);
                        fieldIdx++;
                    }
                }
                if (offset > ChunkAllocator.ChunkSize)
                {
                    throw new InvalidOperationException(
                        $"Archetype layout overflow: InChunk size {offset} > 16KB. Reduce InChunk component set.");
                }
            }

            arch.CompanionSlotMask = slotMask;
            arch.CompanionSlotCount = slotCount;
            arch.CompanionComponentsPerSlot = componentsPerSlot;
            arch.CompanionBytesPerSlot = 0;
            arch.CompanionLayouts = null;
            if (slotCount > 0)
            {
                BuildCompanionLayout(ref arch, signature, slotMask, componentsPerSlot, capacity, allocator);
            }

            arch.Chunks = UnsafeList<IntPtr>.Create(InitialChunkCapacity, allocator);
            arch.SlotAllocator = ChunkSlotAllocator.Create(
                arch.EntityCapacityPerChunk, InitialChunkCapacity, allocator);
            arch.SlotAllocator.SetChunkPtrsRef((IntPtr*)arch.Chunks.Ptr);

            arch._addTargetByBit = (int*)UnsafeUtility.Malloc(
                sizeof(int) * (long)EcsTypeRegistry.MaxComponentTypes, sizeof(int), allocator);
            arch._removeTargetByBit = (int*)UnsafeUtility.Malloc(
                sizeof(int) * (long)EcsTypeRegistry.MaxComponentTypes, sizeof(int), allocator);
            for (int i = 0; i < EcsTypeRegistry.MaxComponentTypes; i++)
            {
                arch._addTargetByBit[i] = -1;
                arch._removeTargetByBit[i] = -1;
            }

            return arch;
        }

        /// <summary>
        /// 基于 <paramref name="signature"/> 构建 Companion Slot 的组件布局。
        /// 取第一个占用的 Slot 作为代表，验证所有 Slot 的组件集合一致（Phase 2 约束）。
        /// </summary>
        private static void BuildCompanionLayout(
            ref Archetype arch,
            ArchetypeSignature signature,
            uint slotMask,
            int componentsPerSlot,
            int capacity,
            Allocator allocator)
        {
            int firstSlot = FirstSetBit(slotMask);
            var layoutPtr = (CompanionLayoutEntry*)UnsafeUtility.Malloc(
                (long)sizeof(CompanionLayoutEntry) * componentsPerSlot,
                sizeof(int), allocator);
            for (int i = 0; i < componentsPerSlot; i++)
            {
                layoutPtr[i] = new CompanionLayoutEntry { Offset = 0, Size = 0, BitIndex = -1 };
            }
            foreach (int bi in signature)
            {
                if (!EcsTypeRegistry.IsCompanion(bi)) continue;
                if (EcsTypeRegistry.GetCompanionSlot(bi) != firstSlot) continue;
                int cIdx = EcsTypeRegistry.GetCompanionComponentIndex(bi);
                if ((uint)cIdx >= (uint)componentsPerSlot)
                {
                    UnsafeUtility.Free(layoutPtr, allocator);
                    throw new InvalidOperationException(
                        $"Archetype.Create: CompanionComponentIndex {cIdx} out of range [0,{componentsPerSlot}) for bitIndex {bi}.");
                }
                if (layoutPtr[cIdx].BitIndex >= 0)
                {
                    UnsafeUtility.Free(layoutPtr, allocator);
                    throw new InvalidOperationException(
                        $"Archetype.Create: duplicate CompanionComponentIndex {cIdx} in slot {firstSlot}.");
                }
                layoutPtr[cIdx] = new CompanionLayoutEntry
                {
                    BitIndex = bi,
                    Size = EcsTypeRegistry.GetSize(bi),
                    Offset = 0,
                };
            }

            int off = 0;
            for (int i = 0; i < componentsPerSlot; i++)
            {
                if (layoutPtr[i].BitIndex < 0)
                {
                    UnsafeUtility.Free(layoutPtr, allocator);
                    throw new InvalidOperationException(
                        $"Archetype.Create: slot {firstSlot} missing CompanionComponentIndex {i}.");
                }
                layoutPtr[i].Offset = off;
                off += capacity * layoutPtr[i].Size;
                off = (off + 63) & ~63;
            }
            arch.CompanionBytesPerSlot = off;
            arch.CompanionLayouts = layoutPtr;

            for (int s = 0; s < MaxCompanionSlots; s++)
            {
                if (s == firstSlot) continue;
                if (((slotMask >> s) & 1u) == 0) continue;
                int seen = 0;
                foreach (int bi in signature)
                {
                    if (!EcsTypeRegistry.IsCompanion(bi)) continue;
                    if (EcsTypeRegistry.GetCompanionSlot(bi) != s) continue;
                    int cIdx = EcsTypeRegistry.GetCompanionComponentIndex(bi);
                    if ((uint)cIdx >= (uint)componentsPerSlot)
                    {
                        UnsafeUtility.Free(layoutPtr, allocator);
                        arch.CompanionLayouts = null;
                        throw new InvalidOperationException(
                            $"Archetype.Create: slot {s} CompanionComponentIndex {cIdx} out of representative range.");
                    }
                    int expectedSize = layoutPtr[cIdx].Size;
                    int actualSize = EcsTypeRegistry.GetSize(bi);
                    if (expectedSize != actualSize)
                    {
                        UnsafeUtility.Free(layoutPtr, allocator);
                        arch.CompanionLayouts = null;
                        throw new InvalidOperationException(
                            $"Archetype.Create: slot {s} componentIndex {cIdx} size {actualSize} mismatches representative slot {firstSlot} size {expectedSize}.");
                    }
                    seen++;
                }
                if (seen != componentsPerSlot)
                {
                    UnsafeUtility.Free(layoutPtr, allocator);
                    arch.CompanionLayouts = null;
                    throw new InvalidOperationException(
                        $"Archetype.Create: slot {s} has {seen} companion components, expected {componentsPerSlot}.");
                }
            }
        }

        /// <summary>
        /// 统计 <paramref name="mask"/> 低 4 位中为 1 的位数。
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static int PopCount4(uint mask)
        {
            int c = 0;
            for (int i = 0; i < MaxCompanionSlots; i++)
                if (((mask >> i) & 1u) != 0) c++;
            return c;
        }

        /// <summary>
        /// 返回 <paramref name="mask"/> 中最低设置位的索引；若无返回 -1。
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static int FirstSetBit(uint mask)
        {
            for (int i = 0; i < MaxCompanionSlots; i++)
                if (((mask >> i) & 1u) != 0) return i;
            return -1;
        }

        /// <summary>
        /// 根据每 entity 字节数计算 Chunk 可容纳的 entity 数量。
        /// 考虑 ChunkHeader、UserData、AliveMask、SleepMask、EntityIndices、组件 SoA 的总字节占用。
        /// </summary>
        /// <param name="perEntityBytes">每 entity 所占字节（含 EntityIndex 4B + 所有 InChunk 组件）。</param>
        private static unsafe int CalculateEntityCapacity(
            int* componentBitIndices,
            int componentCount,
            int perEntityBytes,
            IComponentAlignmentRule alignmentRule,
            IComponentMemoryLayoutProvider layoutProvider)
        {
            const int reserved = ArchetypeChunk.AliveMaskOffset;
            const int slackForAlignment = 512;
            int available = ChunkAllocator.ChunkSize - reserved - slackForAlignment;
            int upperBound = available * 8 / (perEntityBytes * 8 + 2);
            for (int n = upperBound; n >= 8; n--)
            {
                int totalOffset = CalculateInChunkBytes(componentBitIndices, componentCount, n, alignmentRule, layoutProvider);
                if (totalOffset <= ChunkAllocator.ChunkSize) return n;
            }
            throw new InvalidOperationException(
                $"Archetype: cannot fit any entity into 16KB chunk (perEntity={perEntityBytes}).");
        }

        private static unsafe int CalculateInChunkBytes(
            int* componentBitIndices,
            int componentCount,
            int capacity,
            IComponentAlignmentRule alignmentRule,
            IComponentMemoryLayoutProvider layoutProvider)
        {
            int maskBytes = ((capacity + 63) >> 6) * 8;
            int offset = BeginInChunkDataOffset(capacity, maskBytes, alignmentRule);
            for (int i = 0; i < componentCount; i++)
            {
                int bi = componentBitIndices[i];
                int fc = FieldMeta.FieldCounts[bi];
                var componentLayout = new ComponentLayoutContext(
                    bi, i, EcsTypeRegistry.GetSize(bi), fc, capacity, offset);

                if (TryApplyCustomComponentLayout(
                        layoutProvider, in componentLayout, 0, null, null, null,
                        out int customEnd))
                {
                    offset = customEnd;
                }
                else if (fc > 0)
                {
                    for (int f = 0; f < fc; f++)
                    {
                        int fSz = FieldMeta.FieldSizes[bi][f];
                        var fieldLayout = new SoAFieldLayoutContext(bi, i, f, fSz, fc, capacity);
                        offset = alignmentRule.AlignSoAFieldStart(offset, in fieldLayout);
                        offset = alignmentRule.AdvanceAfterSoAField(offset, capacity * fSz, in fieldLayout);
                    }
                }
                else
                {
                    offset += capacity * EcsTypeRegistry.GetSize(bi);
                    offset = alignmentRule.AlignAoSComponentEnd(offset, in componentLayout);
                }
            }
            return offset;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static int BeginInChunkDataOffset(int capacity, int maskBytes, IComponentAlignmentRule alignmentRule)
        {
            int offset = ArchetypeChunk.AliveMaskOffset + maskBytes * 2;
            offset += capacity * 4;
            return alignmentRule.AlignInChunkDataStart(offset);
        }

        private static unsafe bool TryApplyCustomComponentLayout(
            IComponentMemoryLayoutProvider layoutProvider,
            in ComponentLayoutContext context,
            int fieldStartIndex,
            int* componentOffsets,
            int* fieldOffsets,
            int* fieldSizes,
            out int endOffset)
        {
            endOffset = context.CurrentOffset;
            if (layoutProvider == null)
                return false;

            int[] sourceFieldSizes = context.FieldCount > 0
                ? FieldMeta.FieldSizes[context.ComponentBitIndex]
                : null;
            var request = new ComponentMemoryLayoutRequest(
                context.ComponentBitIndex,
                context.ComponentIndex,
                context.ComponentSize,
                context.FieldCount,
                context.Capacity,
                context.CurrentOffset,
                sourceFieldSizes);

            if (!layoutProvider.TryGetComponentLayout(in request, out ComponentMemoryLayout layout))
                return false;

            ValidateCustomComponentLayout(in request, layout);

            if (componentOffsets != null)
                componentOffsets[context.ComponentIndex] = layout.ComponentOffset;

            if (fieldOffsets != null && fieldSizes != null)
            {
                if (context.FieldCount > 0)
                {
                    for (int f = 0; f < context.FieldCount; f++)
                    {
                        fieldOffsets[fieldStartIndex + f] = layout.FieldOffsets[f];
                        fieldSizes[fieldStartIndex + f] = sourceFieldSizes[f];
                    }
                }
                else
                {
                    fieldOffsets[fieldStartIndex] = layout.ComponentOffset;
                    fieldSizes[fieldStartIndex] = context.ComponentSize;
                }
            }

            endOffset = layout.EndOffset;
            return true;
        }

        private static void ValidateCustomComponentLayout(
            in ComponentMemoryLayoutRequest request,
            ComponentMemoryLayout layout)
        {
            if (layout == null)
                throw new InvalidOperationException(
                    $"Component layout provider returned null for bitIndex {request.ComponentBitIndex}.");
            if (layout.ComponentOffset < request.CurrentOffset)
                throw new InvalidOperationException(
                    $"Component layout provider returned ComponentOffset {layout.ComponentOffset} before current offset {request.CurrentOffset} for bitIndex {request.ComponentBitIndex}.");
            if (layout.EndOffset < layout.ComponentOffset)
                throw new InvalidOperationException(
                    $"Component layout provider returned EndOffset {layout.EndOffset} before ComponentOffset {layout.ComponentOffset} for bitIndex {request.ComponentBitIndex}.");

            long requiredEnd;
            if (request.FieldCount > 0)
            {
                if (layout.FieldOffsets == null || layout.FieldOffsets.Length < request.FieldCount)
                    throw new InvalidOperationException(
                        $"Component layout provider must return {request.FieldCount} field offsets for SoA bitIndex {request.ComponentBitIndex}.");

                requiredEnd = layout.ComponentOffset;
                for (int f = 0; f < request.FieldCount; f++)
                {
                    int fieldOffset = layout.FieldOffsets[f];
                    if (fieldOffset < request.CurrentOffset)
                        throw new InvalidOperationException(
                            $"Component layout provider returned field offset {fieldOffset} before current offset {request.CurrentOffset} for bitIndex {request.ComponentBitIndex}, field {f}.");
                    long fieldEnd = (long)fieldOffset + (long)request.Capacity * request.FieldSizes[f];
                    if (fieldEnd > requiredEnd)
                        requiredEnd = fieldEnd;
                }
            }
            else
            {
                requiredEnd = (long)layout.ComponentOffset + (long)request.Capacity * request.ComponentSize;
            }

            if (layout.EndOffset < requiredEnd)
                throw new InvalidOperationException(
                    $"Component layout provider returned EndOffset {layout.EndOffset} but layout requires {requiredEnd} bytes for bitIndex {request.ComponentBitIndex}.");
            if (layout.EndOffset > ChunkAllocator.ChunkSize)
                throw new InvalidOperationException(
                    $"Component layout provider returned EndOffset {layout.EndOffset} beyond chunk size {ChunkAllocator.ChunkSize} for bitIndex {request.ComponentBitIndex}.");
        }

        /// <summary>
        /// 释放所有内部分配。调用前由 World 负责归还 Chunk 缓冲区给 ChunkAllocator。
        /// </summary>
        /// <summary>
        /// 释放所有内部分配。调用前由 World 负责归还 Chunk 缓冲区给 ChunkAllocator。
        /// </summary>
        public void Dispose()
        {
            if (ComponentBitIndices != null)
                UnsafeUtility.Free(ComponentBitIndices, _allocator);
            if (ComponentOffsets != null)
                UnsafeUtility.Free(ComponentOffsets, _allocator);
            if (ComponentSizes != null)
                UnsafeUtility.Free(ComponentSizes, _allocator);
            if (ComponentFieldCounts != null)
                UnsafeUtility.Free(ComponentFieldCounts, _allocator);
            if (FieldOffsets != null)
                UnsafeUtility.Free(FieldOffsets, _allocator);
            if (FieldSizes != null)
                UnsafeUtility.Free(FieldSizes, _allocator);
            if (FieldStartIndices != null)
                UnsafeUtility.Free(FieldStartIndices, _allocator);
            if (CompanionLayouts != null)
                UnsafeUtility.Free(CompanionLayouts, _allocator);
            if (_addTargetByBit != null)
                UnsafeUtility.Free(_addTargetByBit, _allocator);
            if (_removeTargetByBit != null)
                UnsafeUtility.Free(_removeTargetByBit, _allocator);
            if (Chunks.IsCreated)
                Chunks.Dispose();
            SlotAllocator.Dispose();
            ComponentBitIndices = null;
            ComponentOffsets = null;
            ComponentSizes = null;
            ComponentFieldCounts = null;
            FieldOffsets = null;
            FieldSizes = null;
            FieldStartIndices = null;
            CompanionLayouts = null;
        }

        /// <summary>
        /// 获取指定 chunkIndex 的 <see cref="ArchetypeChunk"/> 视图。
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public ArchetypeChunk GetChunk(int chunkIndex)
        {
            return new ArchetypeChunk { Buffer = (byte*)Chunks[chunkIndex] };
        }

        /// <summary>
        /// 按 bitIndex 查找组件在 Archetype 中的本地索引 (0..ComponentCount)；未找到返回 -1。
        /// 对小规模 ComponentCount 使用线性扫描（通常 &lt;8 组件）。
        /// </summary>
        public int GetComponentLocalIndex(int bitIndex)
        {
            for (int i = 0; i < ComponentCount; i++)
            {
                if (ComponentBitIndices[i] == bitIndex) return i;
            }
            return -1;
        }

        /// <summary>
        /// 按 bitIndex 查找组件在 Chunk Buffer 中的字节偏移；未找到返回 -1。
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public int GetComponentOffset(int bitIndex)
        {
            int idx = GetComponentLocalIndex(bitIndex);
            return idx < 0 ? -1 : ComponentOffsets[idx];
        }

        /// <summary>
        /// 泛型辅助：返回 (chunkIndex, startSlot) 起始位置的组件 SoA 列指针。
        /// 仅支持 InChunk 组件；Companion 组件请使用 <see cref="GetCompanionPtr{T}"/>。
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public T* GetComponentPtr<T>(int chunkIndex, int startSlot) where T : unmanaged, IEcsComponent
        {
            int off = GetComponentOffset(EcsComponentType<T>.BitIndex);
            return (T*)((byte*)Chunks[chunkIndex] + off + startSlot * sizeof(T));
        }

        /// <summary>
        /// 查询 bitIndex 对应的 AddEdge 目标 Archetype 索引；未缓存返回 -1。
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public int GetAddTarget(int bitIndex) => _addTargetByBit[bitIndex];

        /// <summary>
        /// 查询 bitIndex 对应的 RemoveEdge 目标 Archetype 索引；未缓存返回 -1。
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public int GetRemoveTarget(int bitIndex) => _removeTargetByBit[bitIndex];

        /// <summary>
        /// 缓存 bitIndex -> 目标 Archetype 的 AddEdge。
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void SetAddTarget(int bitIndex, int targetArchetypeIndex)
            => _addTargetByBit[bitIndex] = targetArchetypeIndex;

        /// <summary>
        /// 缓存 bitIndex -> 目标 Archetype 的 RemoveEdge。
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void SetRemoveTarget(int bitIndex, int targetArchetypeIndex)
            => _removeTargetByBit[bitIndex] = targetArchetypeIndex;

        /// <summary>
        /// 查询 bitIndex 是否为 Companion 组件（查 <see cref="EcsTypeRegistry"/>）。
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool IsCompanionComponent(int bitIndex) => EcsTypeRegistry.IsCompanion(bitIndex);

        /// <summary>
        /// 查询 bitIndex 在本 Archetype 的 Companion 映射：(slotIndex, componentIndex)。
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public (int slot, int compIndex) GetCompanionMapping(int bitIndex)
        {
            return (EcsTypeRegistry.GetCompanionSlot(bitIndex),
                    EcsTypeRegistry.GetCompanionComponentIndex(bitIndex));
        }

        /// <summary>
        /// 在 Companion 布局中按 bitIndex 查找条目。未找到返回 BitIndex == -1 的空条目。
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public CompanionLayoutEntry FindCompanionLayoutByBitIndex(int bitIndex)
        {
            if (CompanionLayouts == null) return new CompanionLayoutEntry { BitIndex = -1 };
            for (int i = 0; i < CompanionComponentsPerSlot; i++)
            {
                if (CompanionLayouts[i].BitIndex == bitIndex) return CompanionLayouts[i];
            }
            return new CompanionLayoutEntry { BitIndex = -1 };
        }

        /// <summary>
        /// 获取指定 (chunkIndex, slotIndex) 的 Companion 组件 SoA 列指针。
        /// 组件需存在于该 Archetype 中且为 Companion 组件，否则返回 null。
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public T* GetCompanionPtr<T>(int chunkIndex, int slotIndex, int startRow = 0)
            where T : unmanaged, IEcsComponent
        {
            int bi = EcsComponentType<T>.BitIndex;
            var layout = FindCompanionLayoutByBitIndex(bi);
            if (layout.BitIndex < 0) return null;
            if (((CompanionSlotMask >> slotIndex) & 1u) == 0) return null;
            var chunk = GetChunk(chunkIndex);
            byte* companion = chunk.GetCompanionSlot(slotIndex);
            if (companion == null) return null;
            return (T*)(companion + layout.Offset + startRow * sizeof(T));
        }

        /// <summary>
        /// 分配单个槽：调用 SlotAllocator.AllocSingle；若所有 Chunk 都满则新分配 Chunk 并重试。
        /// 同时写 EntityIndices、EntityStore.SetLocation。
        /// </summary>
        /// <param name="entityIndex">要写入 EntityIndices 的 entity index。</param>
        /// <param name="threadIndex">调用线程索引。</param>
        /// <param name="allocator">ChunkAllocator 指针。</param>
        /// <param name="entityStore">EntityStore 指针。</param>
        /// <returns>(chunkIndex, slot) 元组。</returns>
        public (int chunkIndex, int slot) AllocSingle(
            int entityIndex, int threadIndex,
            ChunkAllocator* allocator, EntityStore* entityStore)
        {
            var (ci, slot) = SlotAllocator.AllocSingle(threadIndex);
            if (ci < 0)
            {
                AllocNewChunk(allocator);
                (ci, slot) = SlotAllocator.AllocSingle(threadIndex);
                if (ci < 0)
                    throw new InvalidOperationException(
                        "Archetype.AllocSingle: failed to allocate slot after adding new chunk.");
            }
            var chunk = GetChunk(ci);
            chunk.GetEntityIndices(AliveMaskBytesPerChunk)[slot] = entityIndex;
            entityStore->SetLocation(entityIndex, Index, ci, slot);
            return (ci, slot);
        }

        /// <summary>
        /// 连续分配 count 个槽：先在已有 Chunk 尾部寻找空间，不足则新建 Chunk。
        /// </summary>
        /// <param name="count">连续槽数。</param>
        /// <param name="allocator">ChunkAllocator 指针。</param>
        /// <returns>(chunkIndex, startSlot)。</returns>
        public (int chunkIndex, int startSlot) AllocContiguous(int count, ChunkAllocator* allocator)
        {
            int ci = SlotAllocator.FindChunkForContiguous(count);
            if (ci < 0)
            {
                ci = AllocNewChunk(allocator);
            }
            int slot = SlotAllocator.AllocContiguous(ci, count);
            if (slot < 0)
            {
                ci = AllocNewChunk(allocator);
                slot = SlotAllocator.AllocContiguous(ci, count);
                if (slot < 0)
                    throw new InvalidOperationException(
                        $"Archetype.AllocContiguous: cannot allocate {count} slots; exceeds capacity {EntityCapacityPerChunk}.");
            }
            return (ci, slot);
        }

        /// <summary>
        /// 软删除：清除 AliveMask 对应位，不移动数据。调用方应先完成 EntityStore.Free。
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void SoftDelete(int chunkIndex, int slot)
        {
            SlotAllocator.FreeSlot(chunkIndex, slot);
        }

        /// <summary>
        /// 获取 <see cref="_chunkAddLock"/>。进入时自旋等待，常见路径无竞争（仅在 Chunk 填满时触发一次扩容）。
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private void AcquireChunkAddLock()
        {
            while (Interlocked.CompareExchange(ref _chunkAddLock, 1, 0) != 0)
            {
            }
        }

        /// <summary>
        /// 释放 <see cref="_chunkAddLock"/>。
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private void ReleaseChunkAddLock()
        {
            Volatile.Write(ref _chunkAddLock, 0);
        }

        /// <summary>
        /// 新建一个 Chunk 并注册到 SlotAllocator。
        /// 若 CompanionSlotMask 非零，则按 mask 对应位为每个逻辑 slot 分配 Companion Chunk，
        /// 并写入 <see cref="ChunkHeader.CompanionSlots"/>[s]。
        /// 并行 Playback 下通过 <see cref="_chunkAddLock"/> 串行化 Chunks.Add 与 SlotAllocator.RegisterChunk；
        /// <see cref="Chunks"/> 使用预留容量 <see cref="InitialChunkCapacity"/>，确保内部指针在增长时不会失效。
        /// </summary>
        /// <param name="allocator">共享的 <see cref="ChunkAllocator"/> 指针。</param>
        /// <returns>新 Chunk 在 <see cref="Chunks"/> 中的索引。</returns>
        private int AllocNewChunk(ChunkAllocator* allocator)
        {
            byte* buf = allocator->Allocate();
            byte** slotPtrs = stackalloc byte*[MaxCompanionSlots];
            for (int s = 0; s < MaxCompanionSlots; s++)
            {
                slotPtrs[s] = ((CompanionSlotMask >> s) & 1u) != 0
                    ? allocator->AllocateCompanion(CompanionBytesPerSlot)
                    : null;
            }
            var view = new ArchetypeChunk { Buffer = buf };
            view.Initialize(Index, EntityCapacityPerChunk, MaxCompanionSlots, slotPtrs);

            AcquireChunkAddLock();
            int newIdx;
            try
            {
                if (Chunks.Length >= Chunks.Capacity)
                {
                    throw new InvalidOperationException(
                        $"Archetype.AllocNewChunk: Chunks.Length {Chunks.Length} reached preallocated capacity " +
                        $"{Chunks.Capacity}; raise InitialChunkCapacity or call EcsWorld.TrimExcess.");
                }
                newIdx = Chunks.Length;
                Chunks.Add((IntPtr)buf);
                SlotAllocator.SetChunkPtrsRef((IntPtr*)Chunks.Ptr);
                SlotAllocator.RegisterChunk(newIdx);
            }
            finally
            {
                ReleaseChunkAddLock();
            }
            return newIdx;
        }

        // ─────────── 碎片整理 ───────────

        /// <summary>
        /// 碎片整理：将尾部 Chunk 中存活 entity 前移到前面 Chunk 的空洞中，然后释放空尾 Chunk。
        /// <para>
        /// 算法概要（双指针压缩）：
        /// <list type="number">
        ///   <item>从最后一个 Chunk (<c>srcCi</c>) 向前扫描存活 slot。</item>
        ///   <item>从第一个 Chunk 向后扫描空洞 slot (<c>dstCi / dstSlot</c>)。</item>
        ///   <item>若 <c>dstCi &lt; srcCi</c>，将 entity 连同 InChunk + Companion 数据一起搬运；
        ///         更新 <see cref="EntityStore.SetLocation"/>。</item>
        ///   <item>当两个指针相遇 (<c>dstCi &gt;= srcCi</c>) 或预算耗尽时停止。</item>
        ///   <item>释放所有 AliveCount == 0 的尾部 Chunk。</item>
        /// </list>
        /// </para>
        /// 仅限主线程、帧间调用（无并发 Job 正在访问本 Archetype 的 Chunk）。
        /// </summary>
        /// <param name="entityStore">全局 EntityStore 指针。</param>
        /// <param name="allocator">共享 ChunkAllocator 指针。</param>
        /// <param name="maxMovePerFrame">本次调用最多搬运的 entity 数，避免帧间尖峰。</param>
        /// <returns>实际搬运的 entity 数。</returns>
        public int Defragment(EntityStore* entityStore, ChunkAllocator* allocator, int maxMovePerFrame = 256)
        {
            int chunkCount = ChunkCount;
            if (chunkCount <= 1) return 0;

            SlotAllocator.InvalidateAllCaches();

            int moved = 0;
            int dstCi = 0;
            int dstSlot = -1;
            int srcCi = chunkCount - 1;

            while (moved < maxMovePerFrame && srcCi > 0)
            {
                if (SlotAllocator.GetAliveCount(srcCi) == 0)
                {
                    srcCi--;
                    continue;
                }

                int srcSlot = FindFirstAliveSlot(srcCi, -1);
                while (srcSlot >= 0 && moved < maxMovePerFrame)
                {
                    dstSlot = AdvanceToNextDeadSlot(ref dstCi, dstSlot, srcCi);
                    if (dstSlot < 0) goto done;

                    MoveEntityForDefrag(srcCi, srcSlot, dstCi, dstSlot, entityStore);
                    moved++;

                    int nextSrc = FindFirstAliveSlot(srcCi, srcSlot);
                    if (nextSrc < 0) break;
                    srcSlot = nextSrc;
                }

                if (SlotAllocator.GetAliveCount(srcCi) == 0)
                    srcCi--;
                else
                    break;
            }

        done:
            int released = ReleaseEmptyTailChunks(allocator);
            if (released > 0)
                SlotAllocator.ShrinkRegisteredCount(Chunks.Length);

            SlotAllocator.InvalidateAllCaches();
            return moved;
        }

        /// <summary>
        /// 在 Chunk(<paramref name="chunkIndex"/>) 的 AliveMask 中，从 <paramref name="afterSlot"/> + 1 开始
        /// 向前搜索第一个存活 slot。
        /// 仅扫描 [0, HighWaterMark) 范围。
        /// </summary>
        /// <param name="chunkIndex">要扫描的 Chunk 索引。</param>
        /// <param name="afterSlot">上次返回的 slot（-1 表示从头开始）。</param>
        /// <returns>存活 slot 索引；无更多则返回 -1。</returns>
        private int FindFirstAliveSlot(int chunkIndex, int afterSlot)
        {
            var chunk = GetChunk(chunkIndex);
            int hwm = SlotAllocator.GetHighWaterMark(chunkIndex);
            if (hwm <= 0) return -1;
            ulong* aliveMask = chunk.GetAliveMask();

            int start = afterSlot + 1;
            int startWord = start >> 6;
            int startBit = start & 63;
            int endWord = (hwm + 63) >> 6;

            for (int wi = startWord; wi < endWord; wi++)
            {
                ulong alive = aliveMask[wi];
                if (wi == startWord && startBit > 0)
                    alive &= ~((1UL << startBit) - 1);
                int bitsValid = hwm - wi * 64;
                if (bitsValid < 64)
                    alive &= (1UL << bitsValid) - 1;
                if (alive == 0) continue;
                return wi * 64 + math.tzcnt(alive);
            }
            return -1;
        }

        /// <summary>
        /// 在 [<paramref name="dstCi"/>, <paramref name="limitCi"/>) 范围内，从 (<paramref name="dstCi"/>,
        /// <paramref name="afterSlot"/>) 之后搜索第一个空洞 (AliveMask 为 0 且在 [0, HWM) 内) 或 virgin slot。
        /// 找到时更新 <paramref name="dstCi"/> 并返回 slot 索引；搜索到 <paramref name="limitCi"/> 则返回 -1。
        /// </summary>
        /// <param name="dstCi">当前搜索的 Chunk 索引（ref, 可能递增到下一个非满 Chunk）。</param>
        /// <param name="afterSlot">上次返回的 slot（-1 表示从头开始）。</param>
        /// <param name="limitCi">搜索不得达到或超过此 Chunk 索引。</param>
        /// <returns>空洞 slot 索引；穿越 limitCi 则返回 -1。</returns>
        private int AdvanceToNextDeadSlot(ref int dstCi, int afterSlot, int limitCi)
        {
            while (dstCi < limitCi)
            {
                if (SlotAllocator.GetAliveCount(dstCi) >= EntityCapacityPerChunk)
                {
                    dstCi++;
                    afterSlot = -1;
                    continue;
                }

                int slot = FindFirstDeadSlot(dstCi, afterSlot);
                if (slot >= 0) return slot;
                dstCi++;
                afterSlot = -1;
            }
            return -1;
        }

        /// <summary>
        /// 在 Chunk(<paramref name="chunkIndex"/>) 中，从 <paramref name="afterSlot"/> + 1 开始
        /// 搜索第一个未存活 slot（含 HWM 范围内空洞和 virgin slot）。
        /// </summary>
        /// <param name="chunkIndex">要扫描的 Chunk 索引。</param>
        /// <param name="afterSlot">上次返回的 slot（-1 表示从头开始）。</param>
        /// <returns>空闲 slot 索引；无更多则返回 -1。</returns>
        private int FindFirstDeadSlot(int chunkIndex, int afterSlot)
        {
            var chunk = GetChunk(chunkIndex);
            ulong* aliveMask = chunk.GetAliveMask();
            int cap = EntityCapacityPerChunk;

            int start = afterSlot + 1;
            if (start >= cap) return -1;
            int startWord = start >> 6;
            int startBit = start & 63;
            int endWord = (cap + 63) >> 6;

            for (int wi = startWord; wi < endWord; wi++)
            {
                ulong alive = aliveMask[wi];
                ulong dead = ~alive;
                if (wi == startWord && startBit > 0)
                    dead &= ~((1UL << startBit) - 1);
                int bitsValid = cap - wi * 64;
                if (bitsValid < 64)
                    dead &= (1UL << bitsValid) - 1;
                if (dead == 0) continue;
                return wi * 64 + math.tzcnt(dead);
            }
            return -1;
        }

        /// <summary>
        /// 将一个 entity 从 (<paramref name="srcCi"/>, <paramref name="srcSlot"/>) 搬运到
        /// (<paramref name="dstCi"/>, <paramref name="dstSlot"/>)。
        /// 拷贝 EntityIndices、所有 InChunk 组件、所有 Companion 组件；
        /// 在 SlotAllocator 中标记目标存活、源死亡；更新 EntityStore 位置。
        /// </summary>
        /// <param name="srcCi">源 Chunk 索引。</param>
        /// <param name="srcSlot">源槽号。</param>
        /// <param name="dstCi">目标 Chunk 索引。</param>
        /// <param name="dstSlot">目标槽号。</param>
        /// <param name="entityStore">全局 EntityStore 指针。</param>
        private void MoveEntityForDefrag(
            int srcCi, int srcSlot, int dstCi, int dstSlot,
            EntityStore* entityStore)
        {
            var srcChunk = GetChunk(srcCi);
            var dstChunk = GetChunk(dstCi);
            int* srcEI = srcChunk.GetEntityIndices(AliveMaskBytesPerChunk);
            int* dstEI = dstChunk.GetEntityIndices(AliveMaskBytesPerChunk);
            int entityIndex = srcEI[srcSlot];
            dstEI[dstSlot] = entityIndex;

            for (int i = 0; i < ComponentCount; i++)
            {
                int off = ComponentOffsets[i];
                int sz = ComponentSizes[i];
                UnsafeUtility.MemCpy(
                    dstChunk.Buffer + off + dstSlot * sz,
                    srcChunk.Buffer + off + srcSlot * sz,
                    sz);
            }

            if (CompanionSlotMask != 0 && CompanionComponentsPerSlot > 0)
            {
                for (int s = 0; s < MaxCompanionSlots; s++)
                {
                    if (((CompanionSlotMask >> s) & 1u) == 0) continue;
                    byte* srcComp = srcChunk.GetCompanionSlot(s);
                    byte* dstComp = dstChunk.GetCompanionSlot(s);
                    if (srcComp == null || dstComp == null) continue;
                    for (int c = 0; c < CompanionComponentsPerSlot; c++)
                    {
                        int compOff = CompanionLayouts[c].Offset;
                        int compSz = CompanionLayouts[c].Size;
                        UnsafeUtility.MemCpy(
                            dstComp + compOff + dstSlot * compSz,
                            srcComp + compOff + srcSlot * compSz,
                            compSz);
                    }
                }
            }

            SlotAllocator.ForceClaimSlot(dstCi, dstSlot);
            SlotAllocator.ForceReleaseSlot(srcCi, srcSlot);
            entityStore->SetLocation(entityIndex, Index, dstCi, dstSlot);
        }

        /// <summary>
        /// 从尾部开始释放所有 AliveCount == 0 的空 Chunk（保留至少 1 个 Chunk）。
        /// 归还 Body Chunk 和 Companion Chunk 给 <see cref="ChunkAllocator"/>。
        /// </summary>
        /// <param name="allocator">共享 ChunkAllocator 指针。</param>
        /// <returns>释放的 Chunk 数量。</returns>
        private int ReleaseEmptyTailChunks(ChunkAllocator* allocator)
        {
            int released = 0;
            while (Chunks.Length > 1)
            {
                int lastCi = Chunks.Length - 1;
                if (SlotAllocator.GetAliveCount(lastCi) > 0) break;

                byte* buf = (byte*)Chunks[lastCi];
                if (CompanionSlotMask != 0)
                {
                    var view = new ArchetypeChunk { Buffer = buf };
                    for (int s = 0; s < MaxCompanionSlots; s++)
                    {
                        if (((CompanionSlotMask >> s) & 1u) == 0) continue;
                        byte* cp = view.GetCompanionSlot(s);
                        if (cp != null)
                            allocator->ReleaseCompanion(cp, CompanionBytesPerSlot);
                    }
                }
                allocator->Release(buf);
                SlotAllocator.UnregisterChunk(lastCi);
                Chunks.RemoveAtSwapBack(lastCi);
                released++;
            }
            return released;
        }
    }
}
