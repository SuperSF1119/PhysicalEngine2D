using FixedBox2DV3;
using Unity.Entities;
using Unity.Mathematics;

namespace FixedBox2DV3.Integration.ECS
{
    public struct PhysicsBodyRef : IComponentData
    {
        public int BodyIndex1;
        public ushort WorldIndex;
        public ushort Revision;

        public BodyId ToBodyId() => new BodyId(BodyIndex1, WorldIndex, Revision);

        public static PhysicsBodyRef FromBodyId(BodyId id) => new PhysicsBodyRef
        {
            BodyIndex1 = id.Index1,
            WorldIndex = id.World0,
            Revision = id.Revision
        };
    }

    public struct PhysicsResult : IComponentData
    {
        public float3 Position;
        public quaternion Rotation;
        public long DeterministicPosX;
        public long DeterministicPosY;
        public long DeterministicRotC;
        public long DeterministicRotS;
    }

    public struct PhysicsForceInput : IComponentData
    {
        public long ForceX;
        public long ForceY;
        public long ImpulseX;
        public long ImpulseY;
        public long Torque;
        public byte Flags;

        public bool HasForce => (Flags & 1) != 0;
        public bool HasImpulse => (Flags & 2) != 0;
        public bool HasTorque => (Flags & 4) != 0;

        public void SetForce(Box2DSharp.Common.FVector2 force)
        {
            ForceX = force.X.RawValue;
            ForceY = force.Y.RawValue;
            Flags |= 1;
        }

        public void SetImpulse(Box2DSharp.Common.FVector2 impulse)
        {
            ImpulseX = impulse.X.RawValue;
            ImpulseY = impulse.Y.RawValue;
            Flags |= 2;
        }

        public void SetTorque(Box2DSharp.Common.FP torque)
        {
            Torque = torque.RawValue;
            Flags |= 4;
        }

        public void Clear()
        {
            ForceX = ForceY = ImpulseX = ImpulseY = Torque = 0;
            Flags = 0;
        }
    }

    public struct PhysicsVelocity : IComponentData
    {
        public float2 LinearVelocity;
        public float AngularVelocity;
    }

    public struct PhysicsBodyType : ISharedComponentData
    {
        public BodyType Value;
    }

    public struct PhysicsSleeping : IComponentData, IEnableableComponent { }
}
