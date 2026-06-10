using System;
using System.Runtime.InteropServices;
using Box2DSharp.Common;
using Unity.Collections;

namespace FixedBox2DV3.Integration.ECS
{
    [StructLayout(LayoutKind.Sequential)]
    public struct BodyMoveEventNative
    {
        public Transform Transform;
        public int BodySlot;
        public ushort Revision;
        public byte FellAsleep;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct ContactEventNative
    {
        public int ShapeSlotA;
        public int ShapeSlotB;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct ContactHitEventNative
    {
        public int ShapeSlotA;
        public int ShapeSlotB;
        public FVector2 Point;
        public FVector2 Normal;
        public FP ApproachSpeed;
    }

    /// <summary>
    /// Blittable event storage for one physics step.
    /// All events use slot indices (not managed ShapeId/BodyId).
    /// Cleared at the start of each step, populated during collision/solver.
    /// </summary>
    public struct NativeEventBuffers : IDisposable
    {
        public NativeList<BodyMoveEventNative> BodyMoveEvents;
        public NativeList<ContactEventNative> ContactBeginEvents;
        public NativeList<ContactEventNative> ContactEndEvents;
        public NativeList<ContactHitEventNative> ContactHitEvents;
        public NativeList<ContactEventNative> SensorBeginEvents;
        public NativeList<ContactEventNative> SensorEndEvents;

        public NativeEventBuffers(int initialCapacity, Allocator allocator)
        {
            BodyMoveEvents = new NativeList<BodyMoveEventNative>(initialCapacity, allocator);
            ContactBeginEvents = new NativeList<ContactEventNative>(initialCapacity / 4, allocator);
            ContactEndEvents = new NativeList<ContactEventNative>(initialCapacity / 4, allocator);
            ContactHitEvents = new NativeList<ContactHitEventNative>(initialCapacity / 8, allocator);
            SensorBeginEvents = new NativeList<ContactEventNative>(initialCapacity / 8, allocator);
            SensorEndEvents = new NativeList<ContactEventNative>(initialCapacity / 8, allocator);
        }

        public void ClearAll()
        {
            BodyMoveEvents.Clear();
            ContactBeginEvents.Clear();
            ContactEndEvents.Clear();
            ContactHitEvents.Clear();
            SensorBeginEvents.Clear();
            SensorEndEvents.Clear();
        }

        public void Dispose()
        {
            if (BodyMoveEvents.IsCreated) BodyMoveEvents.Dispose();
            if (ContactBeginEvents.IsCreated) ContactBeginEvents.Dispose();
            if (ContactEndEvents.IsCreated) ContactEndEvents.Dispose();
            if (ContactHitEvents.IsCreated) ContactHitEvents.Dispose();
            if (SensorBeginEvents.IsCreated) SensorBeginEvents.Dispose();
            if (SensorEndEvents.IsCreated) SensorEndEvents.Dispose();
        }
    }
}
