using System;
using System.Runtime.CompilerServices;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Mathematics;

namespace CustomECS
{
    /// <summary>
    /// 极简泛型原生动态数组。使用 <see cref="UnsafeUtility"/> 分配，零 GC，可被 Burst Job 直接访问。
    /// 不做 safety handle 追踪，适用于 ECS 内部核心数据结构。
    /// </summary>
    /// <typeparam name="T">必须为 unmanaged struct。</typeparam>
    public unsafe struct UnsafeList<T> : IDisposable where T : unmanaged
    {
        [NativeDisableUnsafePtrRestriction] private T* _ptr;
        private int _length;
        private int _capacity;
        private Allocator _allocator;

        /// <summary>
        /// 当前已使用的元素数量。
        /// </summary>
        public int Length
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => _length;
        }

        /// <summary>
        /// 当前已分配的容量。
        /// </summary>
        public int Capacity
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => _capacity;
        }

        /// <summary>
        /// 指示内部缓冲区是否已创建。
        /// </summary>
        public bool IsCreated
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => _ptr != null;
        }

        /// <summary>
        /// 直接暴露原始指针给 Burst Job 使用。
        /// </summary>
        public T* Ptr
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => _ptr;
        }

        /// <summary>
        /// 创建一个具有指定初始容量的 UnsafeList。
        /// </summary>
        /// <param name="initialCapacity">初始容量（至少 1）。</param>
        /// <param name="allocator">Unity 分配器。</param>
        public static UnsafeList<T> Create(int initialCapacity, Allocator allocator)
        {
            if (initialCapacity < 1) initialCapacity = 1;
            long bytes = (long)sizeof(T) * initialCapacity;
            T* ptr = (T*)UnsafeUtility.Malloc(bytes, UnsafeUtility.AlignOf<T>(), allocator);
            UnsafeUtility.MemClear(ptr, bytes);
            return new UnsafeList<T>
            {
                _ptr = ptr,
                _length = 0,
                _capacity = initialCapacity,
                _allocator = allocator,
            };
        }

        /// <summary>
        /// 释放内部缓冲区。Dispose 后 IsCreated 为 false。
        /// </summary>
        public void Dispose()
        {
            if (_ptr != null)
            {
                UnsafeUtility.Free(_ptr, _allocator);
                _ptr = null;
            }
            _length = 0;
            _capacity = 0;
        }

        /// <summary>
        /// 索引器。Release 构建中为零开销指针解引用。
        /// </summary>
        public ref T this[int index]
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get
            {
#if ENABLE_UNITY_COLLECTIONS_CHECKS
                if ((uint)index >= (uint)_length)
                    throw new IndexOutOfRangeException($"UnsafeList index {index} out of range [0,{_length})");
#endif
                return ref _ptr[index];
            }
        }

        /// <summary>
        /// 在末尾追加一个元素，必要时触发 2x 扩容。
        /// </summary>
        public void Add(T item)
        {
            if (_length == _capacity) Grow(0);
            _ptr[_length++] = item;
        }

        /// <summary>
        /// 用最后一个元素覆盖 index 位置，长度减 1。O(1) 无序删除。
        /// </summary>
        public void RemoveAtSwapBack(int index)
        {
#if ENABLE_UNITY_COLLECTIONS_CHECKS
            if ((uint)index >= (uint)_length)
                throw new IndexOutOfRangeException($"UnsafeList index {index} out of range [0,{_length})");
#endif
            _length--;
            if (index < _length) _ptr[index] = _ptr[_length];
        }

        /// <summary>
        /// 逻辑清空（仅将长度归零，不释放内存）。
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Clear()
        {
            _length = 0;
        }

        /// <summary>
        /// 将长度调整为指定值，必要时扩容；缩小不清理已有数据。
        /// </summary>
        public void Resize(int newLength)
        {
            if (newLength > _capacity) Grow(newLength);
            _length = newLength;
        }

        /// <summary>
        /// 确保容量不小于 minCapacity，必要时触发扩容并拷贝。
        /// </summary>
        public void EnsureCapacity(int minCapacity)
        {
            if (minCapacity > _capacity) Grow(minCapacity);
        }

        /// <summary>
        /// 2x 增长或扩展到 minCapacity 之间取大值。
        /// </summary>
        private void Grow(int minCapacity)
        {
            int newCap = math.max(minCapacity, math.max(4, _capacity * 2));
            long newBytes = (long)sizeof(T) * newCap;
            T* newPtr = (T*)UnsafeUtility.Malloc(newBytes, UnsafeUtility.AlignOf<T>(), _allocator);
            UnsafeUtility.MemClear(newPtr, newBytes);
            if (_ptr != null && _length > 0)
            {
                UnsafeUtility.MemCpy(newPtr, _ptr, (long)sizeof(T) * _length);
            }
            if (_ptr != null) UnsafeUtility.Free(_ptr, _allocator);
            _ptr = newPtr;
            _capacity = newCap;
        }
    }
}
