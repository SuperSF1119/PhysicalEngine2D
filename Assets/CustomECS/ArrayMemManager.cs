using System;
using System.Threading;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;

/// <summary>
/// Lock-free off-heap free-slot manager built on a Treiber stack with ABA-safe 64-bit CAS.
/// <para>
/// Alloc/Free are lock-free and safe to call from multiple threads concurrently.
/// Expand must be called single-threaded (e.g. main thread between frames).
/// </para>
/// </summary>
public unsafe struct ArrayMemManager : IDisposable
{
    // Treiber stack head packed as [version:32 | slotIndex:32].
    // slotIndex == EMPTY (-1) means the free stack has no recycled slots.
    [NativeDisableUnsafePtrRestriction] private long* _head;

    // Per-slot intrusive linked-list: _next[i] stores the index of the
    // next free slot after slot i in the Treiber stack.
    [NativeDisableUnsafePtrRestriction] private int* _next;

    // Atomic bump-allocator high-water mark — the next never-used slot index.
    [NativeDisableUnsafePtrRestriction] private int* _peak;

    // Total number of slots the _next array can hold.
    [NativeDisableUnsafePtrRestriction] private int* _capacity;

    private Allocator _allocator;

    private const int EMPTY = -1;

    public int Capacity => *_capacity;
    public int Peak => Volatile.Read(ref *_peak);

    public static ArrayMemManager Create(int initialCapacity, Allocator allocator)
    {
        var mgr = new ArrayMemManager { _allocator = allocator };

        mgr._head     = (long*)UnsafeUtility.Malloc(sizeof(long), sizeof(long), allocator);
        mgr._peak     = (int*) UnsafeUtility.Malloc(sizeof(int),  sizeof(int),  allocator);
        mgr._capacity = (int*) UnsafeUtility.Malloc(sizeof(int),  sizeof(int),  allocator);
        mgr._next     = (int*) UnsafeUtility.Malloc(sizeof(int) * initialCapacity, sizeof(int), allocator);

        *mgr._head     = Pack(0, EMPTY);
        *mgr._peak     = 0;
        *mgr._capacity = initialCapacity;

        return mgr;
    }

    /// <summary>
    /// Lock-free slot allocation.
    /// Pops a recycled index from the Treiber stack; if the stack is empty,
    /// falls back to an atomic bump allocator.
    /// </summary>
    public int Alloc()
    {
        while (true)
        {
            long oldHead = Interlocked.Read(ref *_head);
            Unpack(oldHead, out int ver, out int idx);

            if (idx == EMPTY)
                break;

            int nextIdx = Volatile.Read(ref _next[idx]);
            long newHead = Pack(ver + 1, nextIdx);

            if (Interlocked.CompareExchange(ref *_head, newHead, oldHead) == oldHead)
                return idx;
        }

        int slot = Interlocked.Increment(ref *_peak) - 1;
        if (slot >= *_capacity)
        {
            Interlocked.Decrement(ref *_peak);
            throw new InvalidOperationException(
                $"ArrayMemManager: capacity ({*_capacity}) exceeded. Call Expand() on the main thread.");
        }

        return slot;
    }

    /// <summary>
    /// Lock-free slot deallocation. Pushes the index back onto the Treiber stack.
    /// </summary>
    public void Free(int index)
    {
        if ((uint)index >= (uint)*_capacity)
            throw new ArgumentOutOfRangeException(nameof(index));

        while (true)
        {
            long oldHead = Interlocked.Read(ref *_head);
            Unpack(oldHead, out int ver, out int oldIdx);

            _next[index] = oldIdx;
            long newHead = Pack(ver + 1, index);

            if (Interlocked.CompareExchange(ref *_head, newHead, oldHead) == oldHead)
                return;
        }
    }

    /// <summary>
    /// Grows internal capacity. NOT thread-safe — call only when no concurrent Alloc/Free is in flight.
    /// </summary>
    public void Expand(int newCapacity)
    {
        if (newCapacity <= *_capacity)
            throw new ArgumentException(
                $"newCapacity ({newCapacity}) must exceed current capacity ({*_capacity})");

        int* newNext = (int*)UnsafeUtility.Malloc(sizeof(int) * newCapacity, sizeof(int), _allocator);
        UnsafeUtility.MemCpy(newNext, _next, sizeof(int) * (*_capacity));
        UnsafeUtility.Free(_next, _allocator);

        _next = newNext;
        *_capacity = newCapacity;
    }

    public void Dispose()
    {
        if (_next     != null) { UnsafeUtility.Free(_next,     _allocator); _next     = null; }
        if (_head     != null) { UnsafeUtility.Free(_head,     _allocator); _head     = null; }
        if (_peak     != null) { UnsafeUtility.Free(_peak,     _allocator); _peak     = null; }
        if (_capacity != null) { UnsafeUtility.Free(_capacity, _allocator); _capacity = null; }
    }

    private static long Pack(int version, int index)
    {
        return ((long)version << 32) | (uint)index;
    }

    private static void Unpack(long packed, out int version, out int index)
    {
        index   = (int)(packed & 0xFFFFFFFF);
        version = (int)(packed >> 32);
    }
}