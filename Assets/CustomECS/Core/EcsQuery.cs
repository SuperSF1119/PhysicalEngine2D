using System;
using System.Runtime.CompilerServices;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;

namespace CustomECS
{
    /// <summary>
    /// Query 收集到的单个 Chunk 的迭代信息，供 Burst Job 直接消费。
    /// </summary>
    public unsafe struct GatheredChunkInfo
    {
        /// <summary>Chunk 内存起始指针。</summary>
        [NativeDisableUnsafePtrRestriction] public byte* ChunkBuffer;
        /// <summary>AliveMask 起始地址。</summary>
        [NativeDisableUnsafePtrRestriction] public ulong* AliveMask;
        /// <summary>AliveMask 的 ulong word 数。</summary>
        public int AliveMaskWordCount;
        /// <summary>存活 entity 数。</summary>
        public int AliveCount;
        /// <summary>SIMD 迭代上界（= 已使用过的最高槽+1）。</summary>
        public int HighWaterMark;
        /// <summary>Chunk 总容量。</summary>
        public int Capacity;
        /// <summary>截至该 Chunk 起始之前的全局前缀和（存活计数）。</summary>
        public int FirstEntityIndex;
    }

    /// <summary>
    /// 流式 Query Builder：链式调用 WithAll / WithNone 构造 <see cref="EcsQuery"/>。
    /// </summary>
    public struct EcsQueryBuilder
    {
        private ArchetypeSignature _all;
        private ArchetypeSignature _none;
        private readonly EcsWorld _world;

        /// <summary>
        /// 构造函数。由 <see cref="EcsWorld.CreateQuery"/> 调用。
        /// </summary>
        internal EcsQueryBuilder(EcsWorld world)
        {
            _all = default;
            _none = default;
            _world = world;
        }

        /// <summary>添加单个 WithAll 组件约束。</summary>
        public EcsQueryBuilder WithAll<T1>() where T1 : unmanaged, IEcsComponent
        {
            _all.Set(EcsComponentType<T1>.BitIndex);
            return this;
        }

        /// <summary>添加两个 WithAll 组件约束。</summary>
        public EcsQueryBuilder WithAll<T1, T2>()
            where T1 : unmanaged, IEcsComponent
            where T2 : unmanaged, IEcsComponent
        {
            _all.Set(EcsComponentType<T1>.BitIndex);
            _all.Set(EcsComponentType<T2>.BitIndex);
            return this;
        }

        /// <summary>添加三个 WithAll 组件约束。</summary>
        public EcsQueryBuilder WithAll<T1, T2, T3>()
            where T1 : unmanaged, IEcsComponent
            where T2 : unmanaged, IEcsComponent
            where T3 : unmanaged, IEcsComponent
        {
            _all.Set(EcsComponentType<T1>.BitIndex);
            _all.Set(EcsComponentType<T2>.BitIndex);
            _all.Set(EcsComponentType<T3>.BitIndex);
            return this;
        }

        /// <summary>添加四个 WithAll 组件约束。</summary>
        public EcsQueryBuilder WithAll<T1, T2, T3, T4>()
            where T1 : unmanaged, IEcsComponent
            where T2 : unmanaged, IEcsComponent
            where T3 : unmanaged, IEcsComponent
            where T4 : unmanaged, IEcsComponent
        {
            _all.Set(EcsComponentType<T1>.BitIndex);
            _all.Set(EcsComponentType<T2>.BitIndex);
            _all.Set(EcsComponentType<T3>.BitIndex);
            _all.Set(EcsComponentType<T4>.BitIndex);
            return this;
        }

        /// <summary>添加单个 WithNone 组件约束。</summary>
        public EcsQueryBuilder WithNone<T1>() where T1 : unmanaged, IEcsComponent
        {
            _none.Set(EcsComponentType<T1>.BitIndex);
            return this;
        }

        /// <summary>添加两个 WithNone 组件约束。</summary>
        public EcsQueryBuilder WithNone<T1, T2>()
            where T1 : unmanaged, IEcsComponent
            where T2 : unmanaged, IEcsComponent
        {
            _none.Set(EcsComponentType<T1>.BitIndex);
            _none.Set(EcsComponentType<T2>.BitIndex);
            return this;
        }

        /// <summary>
        /// 构建 <see cref="EcsQuery"/>。内部缓存 Archetype 列表与 GatheredChunks。
        /// </summary>
        public EcsQuery Build()
        {
            return EcsQuery.Create(_all, _none, _world, Allocator.Persistent);
        }
    }

    /// <summary>
    /// 查询对象：缓存匹配的 Archetype 和已收集的 Chunk 信息。
    /// 每帧调用 <see cref="GatherChunks"/> 以刷新 Chunk 指针列表。
    /// </summary>
    public unsafe struct EcsQuery : IDisposable
    {
        private ArchetypeSignature _all;
        private ArchetypeSignature _none;

        private UnsafeList<int> _matchedArchetypeIndices;
        private int _cachedArchetypeVersion;

        private UnsafeList<GatheredChunkInfo> _gatheredChunks;
        private int _totalAliveCount;

        private Allocator _allocator;

        /// <summary>
        /// 构造一个 Query。All/None 可以是零签名（默认匹配所有 Archetype）。
        /// </summary>
        /// <param name="all">必须全部包含的位集。</param>
        /// <param name="none">必须全部不包含的位集。</param>
        /// <param name="world">关联的 EcsWorld（用于初始 UpdateMatchingArchetypes）。</param>
        /// <param name="allocator">Unity 分配器。</param>
        public static EcsQuery Create(
            ArchetypeSignature all, ArchetypeSignature none, EcsWorld world, Allocator allocator)
        {
            var q = new EcsQuery
            {
                _all = all,
                _none = none,
                _allocator = allocator,
                _cachedArchetypeVersion = -1,
                _totalAliveCount = 0,
            };
            q._matchedArchetypeIndices = UnsafeList<int>.Create(8, allocator);
            q._gatheredChunks = UnsafeList<GatheredChunkInfo>.Create(16, allocator);
            q.UpdateMatchingArchetypes(world);
            return q;
        }

        /// <summary>
        /// 释放内部分配。
        /// </summary>
        public void Dispose()
        {
            if (_matchedArchetypeIndices.IsCreated) _matchedArchetypeIndices.Dispose();
            if (_gatheredChunks.IsCreated) _gatheredChunks.Dispose();
        }

        /// <summary>
        /// 匹配的 Chunk 数量（最近一次 GatherChunks 后）。
        /// </summary>
        public int ChunkCount => _gatheredChunks.Length;

        /// <summary>
        /// 所有匹配 Chunk 的存活 entity 总数。
        /// </summary>
        public int TotalAliveCount => _totalAliveCount;

        /// <summary>
        /// 返回收集到的 <see cref="GatheredChunkInfo"/> 数组原始指针。
        /// </summary>
        public GatheredChunkInfo* GatheredChunksPtr => _gatheredChunks.Ptr;

        /// <summary>
        /// 根据 world 的当前 Archetype 版本刷新匹配列表。仅当版本变动时实际执行重扫。
        /// </summary>
        public void UpdateMatchingArchetypes(EcsWorld world)
        {
            int ver = world.ArchetypeVersion;
            if (ver == _cachedArchetypeVersion) return;
            _matchedArchetypeIndices.Clear();
            int count = world.ArchetypeCount;
            for (int i = 0; i < count; i++)
            {
                Archetype* arch = world.GetArchetype(i);
                if (arch->Signature.ContainsAll(_all) && arch->Signature.ContainsNone(_none))
                {
                    _matchedArchetypeIndices.Add(i);
                }
            }
            _cachedArchetypeVersion = ver;
        }

        /// <summary>
        /// 扫描所有匹配 Archetype 的非空 Chunk，填充 GatheredChunkInfo 列表。
        /// 每帧调用一次。使用 SlotAllocator 的计数器作为存活数和高水位的权威数据源，
        /// 因为 ArchetypeChunk.Header().AliveCount 在分配器中未被维护。
        /// </summary>
        public void GatherChunks(EcsWorld world)
        {
            UpdateMatchingArchetypes(world);
            _gatheredChunks.Clear();
            int runningAlive = 0;
            for (int i = 0; i < _matchedArchetypeIndices.Length; i++)
            {
                int ai = _matchedArchetypeIndices[i];
                Archetype* arch = world.GetArchetype(ai);
                int chunkCount = arch->ChunkCount;
                int maskWords = arch->AliveMaskBytesPerChunk / 8;
                for (int ci = 0; ci < chunkCount; ci++)
                {
                    var chunk = arch->GetChunk(ci);
                    int alive = arch->SlotAllocator.GetAliveCount(ci);
                    if (alive == 0) continue;
                    int hwm = arch->SlotAllocator.GetHighWaterMark(ci);
                    _gatheredChunks.Add(new GatheredChunkInfo
                    {
                        ChunkBuffer = chunk.Buffer,
                        AliveMask = chunk.GetAliveMask(),
                        AliveMaskWordCount = maskWords,
                        AliveCount = alive,
                        HighWaterMark = hwm,
                        Capacity = chunk.Capacity,
                        FirstEntityIndex = runningAlive,
                    });
                    runningAlive += alive;
                }
            }
            _totalAliveCount = runningAlive;
        }

        /// <summary>
        /// 主线程同步遍历接口：返回一个可枚举的 ChunkEnumerator。
        /// </summary>
        public ChunkEnumerator GetEnumerator() => new ChunkEnumerator(_gatheredChunks.Ptr, _gatheredChunks.Length);
    }

    /// <summary>
    /// Chunk 枚举器：支持 foreach 遍历 GatheredChunkInfo。
    /// </summary>
    public unsafe struct ChunkEnumerator
    {
        [NativeDisableUnsafePtrRestriction] private GatheredChunkInfo* _infos;
        private int _count;
        private int _current;

        /// <summary>
        /// 构造枚举器。
        /// </summary>
        internal ChunkEnumerator(GatheredChunkInfo* infos, int count)
        {
            _infos = infos;
            _count = count;
            _current = -1;
        }

        /// <summary>
        /// 当前值。
        /// </summary>
        public GatheredChunkInfo Current
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => _infos[_current];
        }

        /// <summary>
        /// 推进至下一个 Chunk。
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool MoveNext() => ++_current < _count;
    }
}
