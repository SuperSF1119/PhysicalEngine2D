using System;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Collections;
using UnityEngine;
using FixedBox2DV3;

public struct WorldGlobalData 
{
    NativeArray<MassData> massDatas;

    public void InitWorldData()
    {
        massDatas = new NativeArray<MassData>(256, Allocator.Persistent);  
    }

    public static unsafe NativeArray<T> CreatArray<T>(int length, Allocator allocator) where T : unmanaged
    {
        int sizeOf = UnsafeUtility.SizeOf<T>();
        int alignOf = UnsafeUtility.AlignOf<T>();
        void* buffer = UnsafeUtility.Malloc(sizeOf * length, alignOf, allocator);
        UnsafeUtility.MemClear(buffer, sizeOf * length);

        NativeArray<T> array = NativeArrayUnsafeUtility.ConvertExistingDataToNativeArray<T>(buffer, length, allocator);

#if ENABLE_UNITY_COLLECTIONS_CHECKS
        AtomicSafetyHandle safetyHandle = AtomicSafetyHandle.Create();
        NativeArrayUnsafeUtility.SetAtomicSafetyHandle(ref array, safetyHandle);
#endif

        return array;
    }

    public static unsafe NativeArray<T> Expansion<T>(ref NativeArray<T> source, int newLength, Allocator allocator) where T : unmanaged
    {
        if (newLength <= source.Length)
            throw new ArgumentException($"newLength ({newLength}) must be greater than current length ({source.Length})");

        int sizeOf = UnsafeUtility.SizeOf<T>();
        int alignOf = UnsafeUtility.AlignOf<T>();
        void* newBuffer = UnsafeUtility.Malloc(sizeOf * newLength, alignOf, allocator);
        UnsafeUtility.MemClear(newBuffer, sizeOf * newLength);

        void* srcBuffer = NativeArrayUnsafeUtility.GetUnsafeBufferPointerWithoutChecks(source);
        UnsafeUtility.MemCpy(newBuffer, srcBuffer, sizeOf * source.Length);

        source.Dispose();

        NativeArray<T> newArray = NativeArrayUnsafeUtility.ConvertExistingDataToNativeArray<T>(newBuffer, newLength, allocator);

#if ENABLE_UNITY_COLLECTIONS_CHECKS
        AtomicSafetyHandle safetyHandle = AtomicSafetyHandle.Create();
        NativeArrayUnsafeUtility.SetAtomicSafetyHandle(ref newArray, safetyHandle);
#endif

        return newArray;
    }
}
