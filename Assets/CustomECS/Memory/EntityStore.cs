using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Mathematics;

namespace CustomECS
{
    /// <summary>
    /// EntityStore 内部元数据：记录 entity 当前所在 Archetype/Chunk/Row 以及版本号。
    /// </summary>
    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    public struct EntityInfo
    {
        /// <summary>所在 Archetype 索引；-1 表示已销毁 / 未分配。</summary>
        public int ArchetypeIndex;
        /// <summary>所在 Chunk 索引。</summary>
        public int ChunkIndex;
        /// <summary>Chunk 内行号（槽号）。</summary>
        public ushort RowInChunk;
        /// <summary>版本号（与 EcsEntity.Version 配套用于 ABA 检测）。</summary>
        public byte Version;
        /// <summary>保留位，用于未来扩展。</summary>
        public byte Flags;
    }

    /// <summary>
    /// 全局 Entity 元数据仓库。
    /// 使用 <see cref="ArrayMemManager"/> 做无锁 slot 分配，使用 <see cref="EntityInfo"/> 记录位置。
    /// 软删除方案下，<see cref="Free"/> 仅标记死亡 + 递增版本，不触碰位置信息。
    /// </summary>
    public unsafe struct EntityStore : IDisposable
    {
        [NativeDisableUnsafePtrRestriction] private EntityInfo* _infos;
        private int _capacity;
        private ArrayMemManager _slotManager;
        private Allocator _allocator;

        /// <summary>
        /// 当前容量（可容纳的最大 entity 数）。
        /// </summary>
        public int Capacity => _capacity;

        /// <summary>
        /// 曾被使用过的最高 slot 索引（来自 ArrayMemManager.Peak）。
        /// </summary>
        public int AliveCount => _slotManager.Peak;

        /// <summary>
        /// 创建 EntityStore，预留 slot 0 作为 Null 哨兵。
        /// </summary>
        /// <param name="initialCapacity">初始容量（至少 64）。</param>
        /// <param name="allocator">Unity 分配器。</param>
        public static EntityStore Create(int initialCapacity, Allocator allocator)
        {
            if (initialCapacity < 64) initialCapacity = 64;
            var s = new EntityStore { _allocator = allocator, _capacity = initialCapacity };
            s._infos = (EntityInfo*)UnsafeUtility.Malloc(
                sizeof(EntityInfo) * (long)initialCapacity, sizeof(int), allocator);
            UnsafeUtility.MemClear(s._infos, sizeof(EntityInfo) * (long)initialCapacity);
            s._slotManager = ArrayMemManager.Create(initialCapacity, allocator);
            int nullIdx = s._slotManager.Alloc();
            s._infos[nullIdx].ArchetypeIndex = -1;
            return s;
        }

        /// <summary>
        /// 释放所有内部分配。
        /// </summary>
        public void Dispose()
        {
            if (_infos != null) { UnsafeUtility.Free(_infos, _allocator); _infos = null; }
            _slotManager.Dispose();
        }

        /// <summary>
        /// 分配一个 entity slot，返回封装好的 <see cref="EcsEntity"/> 句柄。
        /// 若需要扩容但容量已满则抛异常（调用方应先保证 Capacity）。
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public EcsEntity Alloc()
        {
            int idx = _slotManager.Alloc();
            ref EntityInfo info = ref _infos[idx];
            info.ArchetypeIndex = -1;
            info.ChunkIndex = 0;
            info.RowInChunk = 0;
            byte version = info.Version;
            return new EcsEntity(idx, version);
        }

        /// <summary>
        /// 释放一个 entity slot：标记为已销毁 + 递增版本号。
        /// 位置信息 (ChunkIndex/RowInChunk) 保留但失效。
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Free(EcsEntity entity)
        {
            int idx = entity.Index;
            if (idx <= 0 || idx >= _capacity) return;
            ref EntityInfo info = ref _infos[idx];
            info.ArchetypeIndex = -1;
            info.Version = (byte)((info.Version + 1) & 0xFF);
            _slotManager.Free(idx);
        }

        /// <summary>
        /// 获取 entity 对应的 <see cref="EntityInfo"/> 指针。
        /// 返回前进行 version 校验；校验失败返回 null。
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public EntityInfo* GetInfo(EcsEntity entity)
        {
            int idx = entity.Index;
            if ((uint)idx >= (uint)_capacity) return null;
            EntityInfo* info = _infos + idx;
            if (info->Version != entity.Version) return null;
            return info;
        }

        /// <summary>
        /// 跳过版本校验直接返回 EntityInfo 指针（供并行 Playback Job 热路径使用）。
        /// 调用方需保证 entity 有效。
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public EntityInfo* GetInfoUnchecked(int entityIndex) => _infos + entityIndex;

        /// <summary>
        /// 判断 entity 句柄是否仍然有效（存活）。
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool IsAlive(EcsEntity entity)
        {
            EntityInfo* info = GetInfo(entity);
            return info != null && info->ArchetypeIndex >= 0;
        }

        /// <summary>
        /// 更新 entity 的位置（archetypeIndex + chunkIndex + rowInChunk）。
        /// 软删除方案下仅在创建、Archetype 迁移或 Defragment 时调用。
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void SetLocation(int entityIndex, int archetypeIndex, int chunkIndex, int rowInChunk)
        {
            ref EntityInfo info = ref _infos[entityIndex];
            info.ArchetypeIndex = archetypeIndex;
            info.ChunkIndex = chunkIndex;
            info.RowInChunk = (ushort)rowInChunk;
        }

        /// <summary>
        /// 主线程单线程扩容（调用前需确保无并发 Alloc/Free）。
        /// </summary>
        public void Expand(int newCapacity)
        {
            if (newCapacity <= _capacity) return;
            EntityInfo* newInfos = (EntityInfo*)UnsafeUtility.Malloc(
                sizeof(EntityInfo) * (long)newCapacity, sizeof(int), _allocator);
            UnsafeUtility.MemClear(newInfos, sizeof(EntityInfo) * (long)newCapacity);
            UnsafeUtility.MemCpy(newInfos, _infos, sizeof(EntityInfo) * (long)_capacity);
            UnsafeUtility.Free(_infos, _allocator);
            _infos = newInfos;
            _slotManager.Expand(newCapacity);
            _capacity = newCapacity;
        }
    }
}
