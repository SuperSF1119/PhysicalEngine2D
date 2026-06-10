using System.Runtime.InteropServices;
using Box2DSharp.Common;
using FixedBox2DV3;
using Unity.Entities;

namespace FixedBox2DV3.Integration.ECS
{
    [StructLayout(LayoutKind.Sequential)]
    public struct ContactSlotMeta : IComponentData
    {
        public int SlotIndex;
        public byte IsActive;
        public byte IsMarked;
        ushort _pad;
        public int SetIndex;
        public int ColorIndex;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct ContactPairData : IComponentData
    {
        public int BodySlotA;
        public int BodySlotB;
        public int ShapeSlotA;
        public int ShapeSlotB;
        public int BodySimIndexA;
        public int BodySimIndexB;
        int _pad0;
        int _pad1;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct ContactEdgesData : IComponentData
    {
        public int Edge0_BodyId;
        public int Edge0_PrevKey;
        public int Edge0_NextKey;
        public int Edge1_BodyId;
        public int Edge1_PrevKey;
        public int Edge1_NextKey;
        int _pad0;
        int _pad1;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct ContactManifoldData : IComponentData
    {
        public Manifold Manifold;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct ContactSolverData : IComponentData
    {
        public FP InvMassA;
        public FP InvIA;
        public FP InvMassB;
        public FP InvIB;
        public FP Friction;
        public FP Restitution;
        public FP TangentSpeed;
        public ContactSimFlags SimFlags;
        int _pad;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct ContactIslandData : IComponentData
    {
        public int IslandId;
        public int IslandPrev;
        public int IslandNext;
        public ContactFlags Flags;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct ContactCacheData : IComponentData
    {
        public DistanceCache Cache;
    }
}
