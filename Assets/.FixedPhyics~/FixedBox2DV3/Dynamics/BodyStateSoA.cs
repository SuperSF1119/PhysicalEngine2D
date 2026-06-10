using System;
using Unity.Collections;

namespace FixedBox2DV3
{
    /// <summary>
    /// SoA (Structure of Arrays) layout for body state in the solver.
    /// Stores FP values as raw long (FP.RawValue) for NativeArray compatibility.
    /// </summary>
    public struct BodyStateSoA : IDisposable
    {
        public NativeArray<long> VelocityX;
        public NativeArray<long> VelocityY;
        public NativeArray<long> AngularVel;
        public NativeArray<int> Flags;
        public NativeArray<long> DeltaPosX;
        public NativeArray<long> DeltaPosY;
        public NativeArray<long> DeltaRotC;
        public NativeArray<long> DeltaRotS;

        public static BodyStateSoA Create(int count, Allocator allocator)
        {
            return new BodyStateSoA
            {
                VelocityX = new NativeArray<long>(count, allocator),
                VelocityY = new NativeArray<long>(count, allocator),
                AngularVel = new NativeArray<long>(count, allocator),
                Flags = new NativeArray<int>(count, allocator),
                DeltaPosX = new NativeArray<long>(count, allocator),
                DeltaPosY = new NativeArray<long>(count, allocator),
                DeltaRotC = new NativeArray<long>(count, allocator),
                DeltaRotS = new NativeArray<long>(count, allocator)
            };
        }

        public void Dispose()
        {
            if (VelocityX.IsCreated) VelocityX.Dispose();
            if (VelocityY.IsCreated) VelocityY.Dispose();
            if (AngularVel.IsCreated) AngularVel.Dispose();
            if (Flags.IsCreated) Flags.Dispose();
            if (DeltaPosX.IsCreated) DeltaPosX.Dispose();
            if (DeltaPosY.IsCreated) DeltaPosY.Dispose();
            if (DeltaRotC.IsCreated) DeltaRotC.Dispose();
            if (DeltaRotS.IsCreated) DeltaRotS.Dispose();
        }
    }
}
