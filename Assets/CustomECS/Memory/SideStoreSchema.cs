using System;
using System.Runtime.CompilerServices;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;

namespace CustomECS
{
    /// <summary>
    /// SideStoreBlock 模式标志位。
    /// 存储在 <see cref="StoreHeader.Flags"/> 中，决定 Block 内存布局与 API 行为。
    /// </summary>
    [Flags]
    public enum StoreFlags : int
    {
        /// <summary>无标志（不应出现，至少需要一个模式位）。</summary>
        None = 0,
        /// <summary>
        /// Block 包含 Revisions + FreeListNext 系统字段。
        /// FreeList 模式必须设置，IndexMapped / Transient 不设置。
        /// </summary>
        HasSystemFields = 1 << 0,
        /// <summary>FreeList 模式：完整的 FreeList + Revision 槽位管理。</summary>
        FreeList = 1 << 1,
        /// <summary>IndexMapped 模式：无 FreeList，按外部索引直接访问。</summary>
        IndexMapped = 1 << 2,
        /// <summary>Transient 模式：无 FreeList、无 Revision，每帧 Reset 后线性填充。</summary>
        Transient = 1 << 3,
    }

    /// <summary>
    /// SideStore 字段布局描述（对标 <see cref="Archetype"/> 的 offset 预计算）。
    /// 为每种 Store 创建一次，整个生命周期不变；多个 <see cref="SideStoreBlock"/> 可以共享同一 Schema。
    /// </summary>
    public unsafe struct SideStoreSchema : IDisposable
    {
        /// <summary>用户 SoA 字段数量（不含 Revisions/FreeListNext 系统字段）。</summary>
        public int FieldCount;

        /// <summary>
        /// 每个字段的单元素字节大小。长度 = <see cref="FieldCount"/>。
        /// 由 Create 时拷贝自 ReadOnlySpan 输入。
        /// </summary>
        [NativeDisableUnsafePtrRestriction] public int* FieldElemSizes;

        /// <summary>模式标志位。Create 时指定后不可修改。</summary>
        public StoreFlags Flags;

        /// <summary>用户字段单记录字节总和（Σ FieldElemSizes[i]，不含对齐填充与系统字段）。</summary>
        public int UserBytesPerRecord;

        /// <summary>StoreHeader 字节数（固定 64B，与 <see cref="StoreHeader"/> 一致）。</summary>
        public int HeaderBytes;

        private Allocator _allocator;

        /// <summary>
        /// 创建 Schema：拷贝字段大小数组，记录 Flags 与元数据。
        /// </summary>
        /// <param name="fieldElemSizes">每个用户字段的单元素字节大小（所有元素必须 &gt; 0）。</param>
        /// <param name="flags">模式标志位组合。</param>
        /// <param name="allocator">Unity 分配器。</param>
        public static SideStoreSchema Create(
            ReadOnlySpan<int> fieldElemSizes,
            StoreFlags flags,
            Allocator allocator = Allocator.Persistent)
        {
            if (fieldElemSizes.Length == 0)
                throw new ArgumentException("SideStoreSchema.Create: fieldElemSizes must be non-empty.");

            var schema = new SideStoreSchema
            {
                FieldCount = fieldElemSizes.Length,
                Flags = flags,
                HeaderBytes = 64,
                _allocator = allocator,
            };
            schema.FieldElemSizes = (int*)UnsafeUtility.Malloc(
                (long)sizeof(int) * schema.FieldCount, sizeof(int), allocator);
            int total = 0;
            for (int i = 0; i < schema.FieldCount; i++)
            {
                int sz = fieldElemSizes[i];
                if (sz <= 0)
                    throw new ArgumentException(
                        $"SideStoreSchema.Create: field {i} elemSize must be > 0 (was {sz}).");
                schema.FieldElemSizes[i] = sz;
                total += sz;
            }
            schema.UserBytesPerRecord = total;
            return schema;
        }

        /// <summary>
        /// 释放内部分配的 FieldElemSizes 数组。调用后 Schema 不再可用。
        /// </summary>
        public void Dispose()
        {
            if (FieldElemSizes != null)
            {
                UnsafeUtility.Free(FieldElemSizes, _allocator);
                FieldElemSizes = null;
            }
            FieldCount = 0;
            UserBytesPerRecord = 0;
        }

        /// <summary>
        /// 64B 对齐向上取整。
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal static int Align64(int x) => (x + 63) & ~63;

        /// <summary>
        /// 指定 capacity 下，整个 Block 的字节总数。
        /// 用于 <see cref="ChunkAllocator.AllocateCompanion"/> 分配 Block 内存。
        /// </summary>
        /// <param name="capacity">最大记录数。</param>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public int CalcBlockBytes(int capacity)
        {
            int total = HeaderBytes;
            if ((Flags & StoreFlags.HasSystemFields) != 0)
            {
                total += Align64(capacity * sizeof(ushort));
                total += Align64(capacity * sizeof(int));
            }
            for (int i = 0; i < FieldCount; i++)
            {
                total += Align64(capacity * FieldElemSizes[i]);
            }
            return total;
        }

        /// <summary>
        /// 计算指定字段在 Block 内的起始字节偏移。
        /// </summary>
        /// <param name="fieldIndex">字段索引，范围 [0, <see cref="FieldCount"/>)。</param>
        /// <param name="capacity">Block 当前容量。</param>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public int CalcFieldOffset(int fieldIndex, int capacity)
        {
            int offset = HeaderBytes;
            if ((Flags & StoreFlags.HasSystemFields) != 0)
            {
                offset += Align64(capacity * sizeof(ushort));
                offset += Align64(capacity * sizeof(int));
            }
            for (int j = 0; j < fieldIndex; j++)
            {
                offset += Align64(capacity * FieldElemSizes[j]);
            }
            return offset;
        }

        /// <summary>
        /// Revisions 系统字段在 Block 内的起始偏移（= <see cref="HeaderBytes"/>）。
        /// 仅 <see cref="StoreFlags.HasSystemFields"/> 有效。
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public int CalcRevisionsOffset() => HeaderBytes;

        /// <summary>
        /// FreeListNext 系统字段在 Block 内的起始偏移。
        /// 仅 <see cref="StoreFlags.HasSystemFields"/> 有效。
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public int CalcFreeListOffset(int capacity)
            => HeaderBytes + Align64(capacity * sizeof(ushort));
    }
}
