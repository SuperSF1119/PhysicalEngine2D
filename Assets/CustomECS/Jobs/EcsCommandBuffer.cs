using System;
using System.Runtime.CompilerServices;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Mathematics;

namespace CustomECS
{
    /// <summary>
    /// CommandBuffer 命令类型枚举。
    /// 每种命令后跟固定的字节流格式，详见 <see cref="EcsCommandBuffer"/> 注释。
    /// </summary>
    internal enum EcsCmdType : byte
    {
        /// <summary>创建 entity：+ ArchetypeSignature (32B)。</summary>
        CreateEntity = 1,
        /// <summary>销毁 entity：+ EcsEntity (4B)。</summary>
        DestroyEntity = 2,
        /// <summary>添加组件：+ EcsEntity (4) + bitIndex (2) + dataSize (2) + data[N]。</summary>
        AddComponent = 3,
        /// <summary>移除组件：+ EcsEntity (4) + bitIndex (2)。</summary>
        RemoveComponent = 4,
        /// <summary>写入组件：+ EcsEntity (4) + bitIndex (2) + dataSize (2) + data[N]。</summary>
        SetComponent = 5,
    }

    /// <summary>
    /// 线程安全的延迟命令录制器（单个实例单线程写入，不同 Job 各持有独立实例即无竞争）。
    /// 字节流格式紧凑，Playback 时按字节顺序解析。
    /// </summary>
    public unsafe struct EcsCommandBuffer : IDisposable
    {
        [NativeDisableUnsafePtrRestriction] private byte* _buffer;
        private int _position;
        private int _capacity;
        private int _commandCount;
        private Allocator _allocator;

        /// <summary>当前已录制的命令数。</summary>
        public int CommandCount => _commandCount;

        /// <summary>是否尚未录制任何命令。</summary>
        public bool IsEmpty => _commandCount == 0;

        /// <summary>当前字节流长度。</summary>
        public int Position => _position;

        /// <summary>
        /// 创建 CommandBuffer。
        /// </summary>
        /// <param name="initialCapacity">初始字节缓冲区大小。</param>
        /// <param name="allocator">Unity 分配器（通常 TempJob）。</param>
        public static EcsCommandBuffer Create(int initialCapacity = 4096, Allocator allocator = Allocator.TempJob)
        {
            if (initialCapacity < 64) initialCapacity = 64;
            var cb = new EcsCommandBuffer
            {
                _allocator = allocator,
                _capacity = initialCapacity,
                _position = 0,
                _commandCount = 0,
            };
            cb._buffer = (byte*)UnsafeUtility.Malloc(initialCapacity, 8, allocator);
            return cb;
        }

        /// <summary>
        /// 释放内部缓冲区。
        /// </summary>
        public void Dispose()
        {
            if (_buffer != null) { UnsafeUtility.Free(_buffer, _allocator); _buffer = null; }
            _position = 0;
            _capacity = 0;
            _commandCount = 0;
        }

        /// <summary>
        /// 录制 CreateEntity 命令。写入 36 字节 = [Cmd:1][pad:3][Signature:32]。
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void CreateEntity(ArchetypeSignature signature)
        {
            EnsureCapacity(36);
            int p = _position;
            _buffer[p] = (byte)EcsCmdType.CreateEntity;
            _buffer[p + 1] = 0;
            _buffer[p + 2] = 0;
            _buffer[p + 3] = 0;
            *(ArchetypeSignature*)(_buffer + p + 4) = signature;
            _position += 36;
            _commandCount++;
        }

        /// <summary>
        /// 录制 DestroyEntity 命令。写入 8 字节 = [Cmd:1][pad:3][Entity:4]。
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void DestroyEntity(EcsEntity entity)
        {
            EnsureCapacity(8);
            int p = _position;
            _buffer[p] = (byte)EcsCmdType.DestroyEntity;
            _buffer[p + 1] = 0;
            _buffer[p + 2] = 0;
            _buffer[p + 3] = 0;
            *(EcsEntity*)(_buffer + p + 4) = entity;
            _position += 8;
            _commandCount++;
        }

        /// <summary>
        /// 录制 AddComponent 命令。写入 12 + ceil(size,4) 字节。
        /// 格式 = [Cmd:1][pad:1][bitIndex:2][Entity:4][dataSize:2][pad:2][data:size]。
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void AddComponent<T>(EcsEntity entity, T value = default) where T : unmanaged, IEcsComponent
        {
            int size = EcsComponentType<T>.Size;
            int padded = Align4(size);
            EnsureCapacity(12 + padded);
            int p = _position;
            _buffer[p] = (byte)EcsCmdType.AddComponent;
            _buffer[p + 1] = 0;
            *(ushort*)(_buffer + p + 2) = (ushort)EcsComponentType<T>.BitIndex;
            *(EcsEntity*)(_buffer + p + 4) = entity;
            *(ushort*)(_buffer + p + 8) = (ushort)size;
            _buffer[p + 10] = 0;
            _buffer[p + 11] = 0;
            *(T*)(_buffer + p + 12) = value;
            _position += 12 + padded;
            _commandCount++;
        }

        /// <summary>
        /// 录制 RemoveComponent 命令。写入 8 字节 = [Cmd:1][pad:1][bitIndex:2][Entity:4]。
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void RemoveComponent<T>(EcsEntity entity) where T : unmanaged, IEcsComponent
        {
            EnsureCapacity(8);
            int p = _position;
            _buffer[p] = (byte)EcsCmdType.RemoveComponent;
            _buffer[p + 1] = 0;
            *(ushort*)(_buffer + p + 2) = (ushort)EcsComponentType<T>.BitIndex;
            *(EcsEntity*)(_buffer + p + 4) = entity;
            _position += 8;
            _commandCount++;
        }

        /// <summary>
        /// 录制 SetComponent 命令（格式与 AddComponent 相同）。
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void SetComponent<T>(EcsEntity entity, T value) where T : unmanaged, IEcsComponent
        {
            int size = EcsComponentType<T>.Size;
            int padded = Align4(size);
            EnsureCapacity(12 + padded);
            int p = _position;
            _buffer[p] = (byte)EcsCmdType.SetComponent;
            _buffer[p + 1] = 0;
            *(ushort*)(_buffer + p + 2) = (ushort)EcsComponentType<T>.BitIndex;
            *(EcsEntity*)(_buffer + p + 4) = entity;
            *(ushort*)(_buffer + p + 8) = (ushort)size;
            _buffer[p + 10] = 0;
            _buffer[p + 11] = 0;
            *(T*)(_buffer + p + 12) = value;
            _position += 12 + padded;
            _commandCount++;
        }

        /// <summary>
        /// 确保缓冲区能容纳额外 additionalBytes 字节，否则触发 Grow。
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private void EnsureCapacity(int additionalBytes)
        {
            if (_position + additionalBytes > _capacity) Grow(_position + additionalBytes);
        }

        /// <summary>
        /// 扩容到至少 minCapacity（至少翻倍）。
        /// </summary>
        private void Grow(int minCapacity)
        {
            int newCap = math.max(minCapacity, _capacity * 2);
            byte* newBuffer = (byte*)UnsafeUtility.Malloc(newCap, 8, _allocator);
            if (_buffer != null && _position > 0)
            {
                UnsafeUtility.MemCpy(newBuffer, _buffer, _position);
                UnsafeUtility.Free(_buffer, _allocator);
            }
            _buffer = newBuffer;
            _capacity = newCap;
        }

        /// <summary>
        /// 主线程串行回放：按顺序读取命令并调用 EcsWorld 的 Raw 接口。
        /// </summary>
        public void Playback(EcsWorld world)
        {
            int pos = 0;
            while (pos < _position)
            {
                EcsCmdType cmd = (EcsCmdType)_buffer[pos];
                switch (cmd)
                {
                    case EcsCmdType.CreateEntity:
                    {
                        var sig = *(ArchetypeSignature*)(_buffer + pos + 4);
                        world.CreateEntity(sig);
                        pos += 36;
                        break;
                    }
                    case EcsCmdType.DestroyEntity:
                    {
                        var entity = *(EcsEntity*)(_buffer + pos + 4);
                        world.DestroyEntity(entity);
                        pos += 8;
                        break;
                    }
                    case EcsCmdType.AddComponent:
                    {
                        ushort bitIndex = *(ushort*)(_buffer + pos + 2);
                        var entity = *(EcsEntity*)(_buffer + pos + 4);
                        ushort dataSize = *(ushort*)(_buffer + pos + 8);
                        void* data = _buffer + pos + 12;
                        world.AddComponentRaw(entity, bitIndex, data, dataSize);
                        pos += 12 + Align4(dataSize);
                        break;
                    }
                    case EcsCmdType.RemoveComponent:
                    {
                        ushort bitIndex = *(ushort*)(_buffer + pos + 2);
                        var entity = *(EcsEntity*)(_buffer + pos + 4);
                        world.RemoveComponentByBitIndex(entity, bitIndex);
                        pos += 8;
                        break;
                    }
                    case EcsCmdType.SetComponent:
                    {
                        ushort bitIndex = *(ushort*)(_buffer + pos + 2);
                        var entity = *(EcsEntity*)(_buffer + pos + 4);
                        ushort dataSize = *(ushort*)(_buffer + pos + 8);
                        void* data = _buffer + pos + 12;
                        world.SetComponentRaw(entity, bitIndex, data, dataSize);
                        pos += 12 + Align4(dataSize);
                        break;
                    }
                    default:
                        throw new InvalidOperationException(
                            $"EcsCommandBuffer: unknown command {(int)cmd} at byte {pos}.");
                }
            }
        }

        /// <summary>
        /// 主线程预扫描：确保所有目标 Archetype 和转换边都已就绪。
        /// 供 <see cref="EcsWorld.PlaybackAllCommandBuffers"/> 的 Phase 1 使用。
        /// </summary>
        public void PreScanArchetypes(EcsWorld world)
        {
            int pos = 0;
            while (pos < _position)
            {
                EcsCmdType cmd = (EcsCmdType)_buffer[pos];
                switch (cmd)
                {
                    case EcsCmdType.CreateEntity:
                    {
                        var sig = *(ArchetypeSignature*)(_buffer + pos + 4);
                        world.GetOrCreateArchetype(sig);
                        pos += 36;
                        break;
                    }
                    case EcsCmdType.AddComponent:
                    {
                        ushort bitIndex = *(ushort*)(_buffer + pos + 2);
                        var entity = *(EcsEntity*)(_buffer + pos + 4);
                        ushort dataSize = *(ushort*)(_buffer + pos + 8);
                        world.EnsureAddTransition(entity, bitIndex);
                        pos += 12 + Align4(dataSize);
                        break;
                    }
                    case EcsCmdType.RemoveComponent:
                    {
                        ushort bitIndex = *(ushort*)(_buffer + pos + 2);
                        var entity = *(EcsEntity*)(_buffer + pos + 4);
                        world.EnsureRemoveTransition(entity, bitIndex);
                        pos += 8;
                        break;
                    }
                    case EcsCmdType.DestroyEntity:
                        pos += 8;
                        break;
                    case EcsCmdType.SetComponent:
                    {
                        ushort dataSize = *(ushort*)(_buffer + pos + 8);
                        pos += 12 + Align4(dataSize);
                        break;
                    }
                    default:
                        throw new InvalidOperationException(
                            $"EcsCommandBuffer: unknown command {(int)cmd} during PreScan at byte {pos}.");
                }
            }
        }

        /// <summary>
        /// 内部字节流与位置的快照（供 ParallelPlaybackJob 使用）。
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal CBPlaybackData GetPlaybackData()
        {
            return new CBPlaybackData { Buffer = _buffer, Position = _position };
        }

        /// <summary>
        /// 向上取整至 4 字节对齐。
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal static int Align4(int size) => (size + 3) & ~3;
    }

    /// <summary>
    /// 传递给 ParallelPlaybackJob 的紧凑回放数据（指针 + 长度）。
    /// </summary>
    internal unsafe struct CBPlaybackData
    {
        /// <summary>字节流指针。</summary>
        [NativeDisableUnsafePtrRestriction] public byte* Buffer;
        /// <summary>字节流末尾位置。</summary>
        public int Position;
    }
}
