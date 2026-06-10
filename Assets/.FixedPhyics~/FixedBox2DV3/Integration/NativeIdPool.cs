using System;
using System.Diagnostics;
using Unity.Collections;

namespace FixedBox2DV3.Integration.ECS
{
    /// <summary>
    /// Blittable, Burst-compatible ID pool using NativeList.
    /// Deterministic allocation order: always returns the most recently freed ID first (LIFO).
    /// </summary>
    public struct NativeIdPool : IDisposable
    {
        NativeList<int> _freeStack;
        int _nextIndex;
        int _capacity;

        public int ActiveCount => _nextIndex - _freeStack.Length;
        public int Capacity => _capacity;

        public NativeIdPool(int initialCapacity, Allocator allocator)
        {
            _freeStack = new NativeList<int>(initialCapacity, allocator);
            _nextIndex = 0;
            _capacity = initialCapacity;
        }

        public void PreFillSlots(int count)
        {
            Debug.Assert(_nextIndex == 0, "PreFillSlots must be called on empty pool");
            _capacity = count;
            _nextIndex = count;
            for (int i = count - 1; i >= 0; i--)
                _freeStack.Add(i);
        }

        public int AllocId()
        {
            if (_freeStack.Length > 0)
            {
                int id = _freeStack[_freeStack.Length - 1];
                _freeStack.RemoveAt(_freeStack.Length - 1);
                return id;
            }

            int newId = _nextIndex;
            _nextIndex++;
            return newId;
        }

        public bool TryAllocId(out int id)
        {
            if (_freeStack.Length > 0)
            {
                id = _freeStack[_freeStack.Length - 1];
                _freeStack.RemoveAt(_freeStack.Length - 1);
                return true;
            }

            if (_nextIndex < _capacity)
            {
                id = _nextIndex++;
                return true;
            }

            id = -1;
            return false;
        }

        public void FreeId(int id)
        {
            Debug.Assert(id >= 0 && id < _nextIndex, "FreeId: id out of range");
            _freeStack.Add(id);
        }

        public void ExpandCapacity(int additionalSlots)
        {
            int oldCap = _capacity;
            _capacity += additionalSlots;
            for (int i = oldCap + additionalSlots - 1; i >= oldCap; i--)
            {
                _freeStack.Add(i);
                _nextIndex = Math.Max(_nextIndex, i + 1);
            }
        }

        public void Dispose()
        {
            if (_freeStack.IsCreated)
                _freeStack.Dispose();
        }
    }
}
