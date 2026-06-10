using System.Runtime.InteropServices;
using Box2DSharp.Common;
using FixedBox2DV3;
using Unity.Entities;

namespace FixedBox2DV3.Integration.ECS
{
    [StructLayout(LayoutKind.Sequential)]
    public struct PhysicsSlotMeta : IComponentData
    {
        public int SlotIndex;
        public ushort Revision;
        public byte IsActive;
        public byte BodyType;
        public int UserDataHandle;
        public int BodyMoveIndex;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct FixedTransform2D : IComponentData
    {
        public FVector2 P;
        public Rot Q;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct FixedCenterOfMass : IComponentData
    {
        public FVector2 Center;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct FixedVelocity2D : IComponentData
    {
        public FVector2 Linear;
        public FP Angular;
        public int Flags;
        int _pad;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct FixedMassData : IComponentData
    {
        public FP Mass;
        public FP InvMass;
        public FP Inertia;
        public FP InvInertia;
        public FVector2 LocalCenter;
        public FP MinExtent;
        public FP MaxExtent;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct FixedBodyDynamics : IComponentData
    {
        public FVector2 Force;
        public FP Torque;
        public FP LinearDamping;
        public FP AngularDamping;
        public FP GravityScale;
        public byte IsFast;
        public byte IsBullet;
        public byte IsSpeedCapped;
        public byte AllowFastRotation;
        public byte EnlargeAABB;
        byte _pad0;
        byte _pad1;
        byte _pad2;
        int _pad3;
        int _pad4;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct FixedPrevState : IComponentData
    {
        public Rot Rotation0;
        public FVector2 Center0;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct FixedDeltaState : IComponentData
    {
        public FVector2 DeltaPosition;
        public Rot DeltaRotation;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct BodyLinkData : IComponentData
    {
        public int HeadShapeSlot;
        public int ShapeCount;
        public int HeadChainSlot;
        public int HeadJointKey;
        public int JointCount;
        public int HeadContactKey;
        public int ContactCount;
        public byte EnableSleep;
        public byte FixedRotation;
        public byte AutomaticMass;
        public byte IsMarked;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct BodyIslandSleep : IComponentData
    {
        public int IslandId;
        public int IslandPrev;
        public int IslandNext;
        public byte IsSleeping;
        byte _pad0;
        byte _pad1;
        byte _pad2;
        public FP SleepThreshold;
        public FP SleepTime;
    }
}
