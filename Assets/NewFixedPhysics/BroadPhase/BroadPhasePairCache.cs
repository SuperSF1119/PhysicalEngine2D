using System;
using System.Runtime.CompilerServices;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Mathematics;

namespace CustomECS.Physics
{
    public unsafe struct CellBroadPhasePairList
    {
        public int* PackedShapeIdA;
        public int* PackedShapeIdB;
        public ushort* AnchorCellA;
        public ushort* AnchorCellB;
        public byte* PairTypes;

        public int Count;
        public int Capacity;
        public int OverflowFlag;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void ResetOverflow()
        {
            OverflowFlag = 0;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Clear()
        {
            Count = 0;
            OverflowFlag = 0;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool TryAppendOrKeep(int packedA, int packedB, ushort anchorA, ushort anchorB, byte pairType)
        {
            for (int i = 0; i < Count; i++)
            {
                if (PackedShapeIdA[i] == packedA &&
                    PackedShapeIdB[i] == packedB &&
                    PairTypes[i] == pairType)
                {
                    AnchorCellA[i] = anchorA;
                    AnchorCellB[i] = anchorB;
                    return false;
                }
            }

            if (Count >= Capacity)
            {
                OverflowFlag = 1;
                return false;
            }

            int idx = Count++;
            PackedShapeIdA[idx] = packedA;
            PackedShapeIdB[idx] = packedB;
            AnchorCellA[idx] = anchorA;
            AnchorCellB[idx] = anchorB;
            PairTypes[idx] = pairType;
            return true;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void RemoveAtSwapBack(int index)
        {
            int last = --Count;
            if (index == last) return;

            PackedShapeIdA[index] = PackedShapeIdA[last];
            PackedShapeIdB[index] = PackedShapeIdB[last];
            AnchorCellA[index] = AnchorCellA[last];
            AnchorCellB[index] = AnchorCellB[last];
            PairTypes[index] = PairTypes[last];
        }
    }

    public unsafe struct BroadPhasePairCache : IDisposable
    {
        public CellBroadPhasePairList* CellPairs;
        public int CellCount;
        public int InitialCapacityPerCell;

        Allocator _allocator;

        public static BroadPhasePairCache Create(int cellCount, int initialCapacityPerCell, Allocator allocator)
        {
            var result = new BroadPhasePairCache
            {
                CellCount = cellCount,
                InitialCapacityPerCell = math.max(1, initialCapacityPerCell),
                _allocator = allocator
            };

            result.CellPairs = (CellBroadPhasePairList*)UnsafeUtility.Malloc(
                sizeof(CellBroadPhasePairList) * cellCount, 64, allocator);
            UnsafeUtility.MemClear(result.CellPairs, sizeof(CellBroadPhasePairList) * cellCount);

            for (int i = 0; i < cellCount; i++)
                AllocateList(ref result.CellPairs[i], result.InitialCapacityPerCell, allocator);

            return result;
        }

        public void ResetOverflowFlags()
        {
            for (int i = 0; i < CellCount; i++)
                CellPairs[i].ResetOverflow();
        }

        public void ClearAll()
        {
            for (int i = 0; i < CellCount; i++)
                CellPairs[i].Clear();
        }

        public bool HasAnyOverflow()
        {
            for (int i = 0; i < CellCount; i++)
            {
                if (CellPairs[i].OverflowFlag != 0)
                    return true;
            }

            return false;
        }

        public void ResizeOverflowed()
        {
            for (int i = 0; i < CellCount; i++)
            {
                if (CellPairs[i].OverflowFlag == 0)
                    continue;

                int newCapacity = math.max(CellPairs[i].Capacity * 2, CellPairs[i].Count + 1);
                ResizeList(ref CellPairs[i], newCapacity, _allocator);
            }
        }

        public void Dispose()
        {
            if (CellPairs != null)
            {
                for (int i = 0; i < CellCount; i++)
                    FreeList(ref CellPairs[i], _allocator);

                UnsafeUtility.Free(CellPairs, _allocator);
                CellPairs = null;
            }

            CellCount = 0;
            InitialCapacityPerCell = 0;
        }

        static void AllocateList(ref CellBroadPhasePairList list, int capacity, Allocator allocator)
        {
            list.PackedShapeIdA = (int*)UnsafeUtility.Malloc(sizeof(int) * capacity, 64, allocator);
            list.PackedShapeIdB = (int*)UnsafeUtility.Malloc(sizeof(int) * capacity, 64, allocator);
            list.AnchorCellA = (ushort*)UnsafeUtility.Malloc(sizeof(ushort) * capacity, 64, allocator);
            list.AnchorCellB = (ushort*)UnsafeUtility.Malloc(sizeof(ushort) * capacity, 64, allocator);
            list.PairTypes = (byte*)UnsafeUtility.Malloc(sizeof(byte) * capacity, 64, allocator);
            list.Count = 0;
            list.Capacity = capacity;
            list.OverflowFlag = 0;
        }

        static void ResizeList(ref CellBroadPhasePairList list, int newCapacity, Allocator allocator)
        {
            newCapacity = math.max(newCapacity, list.Count);

            int* newA = (int*)UnsafeUtility.Malloc(sizeof(int) * newCapacity, 64, allocator);
            int* newB = (int*)UnsafeUtility.Malloc(sizeof(int) * newCapacity, 64, allocator);
            ushort* newAnchorA = (ushort*)UnsafeUtility.Malloc(sizeof(ushort) * newCapacity, 64, allocator);
            ushort* newAnchorB = (ushort*)UnsafeUtility.Malloc(sizeof(ushort) * newCapacity, 64, allocator);
            byte* newTypes = (byte*)UnsafeUtility.Malloc(sizeof(byte) * newCapacity, 64, allocator);

            if (list.Count > 0)
            {
                UnsafeUtility.MemCpy(newA, list.PackedShapeIdA, sizeof(int) * list.Count);
                UnsafeUtility.MemCpy(newB, list.PackedShapeIdB, sizeof(int) * list.Count);
                UnsafeUtility.MemCpy(newAnchorA, list.AnchorCellA, sizeof(ushort) * list.Count);
                UnsafeUtility.MemCpy(newAnchorB, list.AnchorCellB, sizeof(ushort) * list.Count);
                UnsafeUtility.MemCpy(newTypes, list.PairTypes, sizeof(byte) * list.Count);
            }

            FreeList(ref list, allocator);

            list.PackedShapeIdA = newA;
            list.PackedShapeIdB = newB;
            list.AnchorCellA = newAnchorA;
            list.AnchorCellB = newAnchorB;
            list.PairTypes = newTypes;
            list.Capacity = newCapacity;
            list.OverflowFlag = 0;
        }

        static void FreeList(ref CellBroadPhasePairList list, Allocator allocator)
        {
            FreePtr(ref list.PackedShapeIdA, allocator);
            FreePtr(ref list.PackedShapeIdB, allocator);
            FreePtr(ref list.AnchorCellA, allocator);
            FreePtr(ref list.AnchorCellB, allocator);
            FreePtr(ref list.PairTypes, allocator);

            list.Count = 0;
            list.Capacity = 0;
            list.OverflowFlag = 0;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        static void FreePtr<T>(ref T* ptr, Allocator allocator) where T : unmanaged
        {
            if (ptr == null) return;
            UnsafeUtility.Free(ptr, allocator);
            ptr = null;
        }
    }
}
