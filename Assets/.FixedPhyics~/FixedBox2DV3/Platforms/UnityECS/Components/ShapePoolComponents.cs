using System.Runtime.InteropServices;
using Box2DSharp.Common;
using FixedBox2DV3;
using Unity.Entities;

namespace FixedBox2DV3.Integration.ECS
{
    [StructLayout(LayoutKind.Sequential)]
    public struct ShapeSlotMeta : IComponentData
    {
        public int SlotIndex;
        public int ProxyKey;
        public ushort Revision;
        public byte IsActive;
        public byte ShapeType;
        public uint CustomColor;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct ShapeGeometry : IComponentData
    {
        public UnionShape Union;
        int _pad;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct ShapeProperties : IComponentData
    {
        public FP Density;
        public FP Friction;
        public FP Restitution;
        public int OwnerBodySlot;
        public int PrevShapeSlot;
        public int NextShapeSlot;
        public int UserDataHandle;
        public FVector2 LocalCentroid;
        int _pad0;
        int _pad1;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct ShapeAABBData : IComponentData
    {
        public AABB AABB;
        public AABB FatAABB;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct ShapeFilterData : IComponentData
    {
        public ulong CategoryBits;
        public ulong MaskBits;
        public int GroupIndex;
        int _pad;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct ShapeEventFlags : IComponentData
    {
        public byte IsSensor;
        public byte EnableSensorEvents;
        public byte EnableContactEvents;
        public byte EnableHitEvents;
        public byte EnablePreSolveEvents;
        public byte EnlargedAABB;
        public byte IsFast;
        byte _pad;
    }
}
