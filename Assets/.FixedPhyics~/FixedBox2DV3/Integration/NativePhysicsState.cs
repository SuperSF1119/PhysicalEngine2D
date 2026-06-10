using System;
using Unity.Collections;
using Unity.Entities;

namespace FixedBox2DV3.Integration.ECS
{
    /// <summary>
    /// Managed singleton owning the NativeBroadPhase, NativeConstraintGraph,
    /// and NativeEventBuffers. Created by PhysicsPoolInitSystem alongside the pool.
    /// </summary>
    public class NativePhysicsState : IComponentData, IDisposable
    {
        public NativeBroadPhase BroadPhase;
        public NativeConstraintGraph ConstraintGraph;
        public NativeEventBuffers EventBuffers;
        public bool IsCreated;

        public void Initialize(int bodyCapacity, int shapeCapacity, int contactCapacity)
        {
            BroadPhase = new NativeBroadPhase(shapeCapacity, Allocator.Persistent);
            ConstraintGraph = new NativeConstraintGraph(bodyCapacity, Allocator.Persistent);
            EventBuffers = new NativeEventBuffers(bodyCapacity, Allocator.Persistent);
            IsCreated = true;
        }

        public void Dispose()
        {
            if (IsCreated)
            {
                BroadPhase.Dispose();
                ConstraintGraph.Dispose();
                EventBuffers.Dispose();
                IsCreated = false;
            }
        }
    }
}
