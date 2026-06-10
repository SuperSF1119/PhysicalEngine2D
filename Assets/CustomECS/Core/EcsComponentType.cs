using System;
using System.Runtime.CompilerServices;
using System.Threading;
using Unity.Collections.LowLevel.Unsafe;

namespace CustomECS
{
    /// <summary>
    /// 组件标记接口。所有 ECS 组件 struct 必须实现此接口且必须为 unmanaged (unmanaged struct)。
    /// </summary>
    public interface IEcsComponent { }

    /// <summary>
    /// 标记一个组件为 Companion 组件（存储在 Companion Chunk 中）的特性。
    /// 未标记此特性的组件默认为 InChunk 组件（存储在 Body Chunk 的 SoA 列中）。
    /// Phase 1 占位：框架读取此特性以决定组件分流，但暂未在 Phase 1 启用 Companion Chunk 逻辑。
    /// </summary>
    /// <remarks>
    /// slot 用于指定 Companion 组件所属的 Shape Slot (0-3)。同一 Slot 的 Companion 组件
    /// 被一起存储在对应的 Companion Chunk 中，共享 Body Chunk 的 AliveMask。
    /// componentIndex 指定组件在该 Slot 内的 SoA 顺序，用于计算 CompanionLayouts 偏移。
    /// </remarks>
    [AttributeUsage(AttributeTargets.Struct, AllowMultiple = false, Inherited = false)]
    public sealed class CompanionComponentAttribute : Attribute
    {
        /// <summary>
        /// Companion Slot 索引，范围 [0, 3]，对应 ChunkHeader.CompanionSlots[slot]。
        /// </summary>
        public int Slot { get; }

        /// <summary>
        /// 在该 Slot 内部 SoA 中的组件序号 (0-based)。
        /// </summary>
        public int ComponentIndex { get; }

        /// <summary>
        /// 构造函数。
        /// </summary>
        /// <param name="slot">Companion Slot 索引 [0,3]。</param>
        /// <param name="componentIndex">同一 Slot 内的 SoA 序号。</param>
        public CompanionComponentAttribute(int slot, int componentIndex)
        {
            Slot = slot;
            ComponentIndex = componentIndex;
        }
    }

    /// <summary>
    /// 内部组件类型注册表：线程安全、单调递增 ID 分配、O(1) size/align 查表。
    /// 避免使用 managed Dictionary 以消除 GC 压力。
    /// </summary>
    internal static class EcsTypeRegistry
    {
        /// <summary>
        /// 组件 bitIndex 的最大数量，对应 ArchetypeSignature 的 256-bit 位集。
        /// </summary>
        public const int MaxComponentTypes = 256;

        private static int _nextId;
        private static readonly int[] _sizes = new int[MaxComponentTypes];
        private static readonly int[] _aligns = new int[MaxComponentTypes];
        private static readonly bool[] _isCompanion = new bool[MaxComponentTypes];
        private static readonly int[] _companionSlots = new int[MaxComponentTypes];
        private static readonly int[] _companionComponentIndices = new int[MaxComponentTypes];

        /// <summary>
        /// 注册一个组件类型 T，返回分配到的 bitIndex。线程安全。
        /// 同时记录该类型的 size、align 及 Companion 元数据（若存在 <see cref="CompanionComponentAttribute"/>）。
        /// </summary>
        /// <typeparam name="T">unmanaged struct 类型。</typeparam>
        /// <returns>分配到的 bitIndex [0, MaxComponentTypes)。</returns>
        public static int Register<T>() where T : unmanaged
        {
            int id = Interlocked.Increment(ref _nextId) - 1;
            if (id >= MaxComponentTypes)
            {
                throw new InvalidOperationException(
                    $"EcsTypeRegistry: component type limit ({MaxComponentTypes}) exceeded.");
            }
            _sizes[id] = UnsafeUtility.SizeOf<T>();
            _aligns[id] = UnsafeUtility.AlignOf<T>();

            var attr = (CompanionComponentAttribute[])typeof(T)
                .GetCustomAttributes(typeof(CompanionComponentAttribute), false);
            if (attr.Length > 0)
            {
                _isCompanion[id] = true;
                _companionSlots[id] = attr[0].Slot;
                _companionComponentIndices[id] = attr[0].ComponentIndex;
            }
            return id;
        }

        /// <summary>
        /// 查表获取指定 bitIndex 组件的字节大小。Burst 友好（内联的数组索引）。
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int GetSize(int bitIndex) => _sizes[bitIndex];

        /// <summary>
        /// 查表获取指定 bitIndex 组件的内存对齐要求（字节数）。
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int GetAlign(int bitIndex) => _aligns[bitIndex];

        /// <summary>
        /// 查表判定指定 bitIndex 是否为 Companion 组件。
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool IsCompanion(int bitIndex) => _isCompanion[bitIndex];

        /// <summary>
        /// 获取指定 bitIndex 的 Companion Slot；未标记则返回 0。
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int GetCompanionSlot(int bitIndex) => _companionSlots[bitIndex];

        /// <summary>
        /// 获取指定 bitIndex 的 Companion 组件内部序号；未标记则返回 0。
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int GetCompanionComponentIndex(int bitIndex) => _companionComponentIndices[bitIndex];

        /// <summary>
        /// 当前已注册的组件类型总数。
        /// </summary>
        public static int RegisteredCount => Volatile.Read(ref _nextId);
    }

    /// <summary>
    /// 静态泛型类型桥：每种组件类型 T 的 BitIndex/Size/Align 通过此类访问。
    /// 首次访问时触发 <see cref="EcsTypeRegistry.Register{T}"/>，后续访问为直接字段读取。
    /// </summary>
    /// <typeparam name="T">unmanaged 组件结构，必须实现 <see cref="IEcsComponent"/>。</typeparam>
    public static class EcsComponentType<T> where T : unmanaged, IEcsComponent
    {
        /// <summary>
        /// 该组件在 ArchetypeSignature 中占据的位索引 [0, 256)。
        /// </summary>
        public static readonly int BitIndex;

        /// <summary>
        /// 组件的字节大小，等同 UnsafeUtility.SizeOf&lt;T&gt;()。
        /// </summary>
        public static readonly int Size;

        /// <summary>
        /// 组件的对齐字节数，等同 UnsafeUtility.AlignOf&lt;T&gt;()。
        /// </summary>
        public static readonly int Align;

        /// <summary>
        /// 静态构造：执行一次注册并缓存元数据。
        /// </summary>
        static EcsComponentType()
        {
            BitIndex = EcsTypeRegistry.Register<T>();
            Size = UnsafeUtility.SizeOf<T>();
            Align = UnsafeUtility.AlignOf<T>();
        }
    }
}
