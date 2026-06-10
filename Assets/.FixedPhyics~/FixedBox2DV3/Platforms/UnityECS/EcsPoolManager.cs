using System;
using Box2DSharp.Common;
using FixedBox2DV3;
using Unity.Collections;
using Unity.Entities;

namespace FixedBox2DV3.Integration.ECS
{
    /// <summary>
    /// Manages pre-allocated Entity pools for Body, Shape, and Contact.
    /// All entities share a fixed Archetype (zero structural changes).
    /// Slot allocation/deallocation is done via NativeIdPool + data mutation.
    /// Migrated from Integration/PhysicsPoolManager.cs -- standalone ECS pool authority.
    /// </summary>
    public struct PhysicsPoolManager : IDisposable
    {
        public const int BODY_PER_CHUNK = 45;
        public const int SHAPE_PER_CHUNK = 35;
        public const int CONTACT_PER_CHUNK = 42;

        public NativeArray<Entity> BodyEntities;
        public NativeArray<Entity> ShapeEntities;
        public NativeArray<Entity> ContactEntities;

        public NativeIdPool BodyIdPool;
        public NativeIdPool ShapeIdPool;
        public NativeIdPool ContactIdPool;

        public int BodyCapacity;
        public int ShapeCapacity;
        public int ContactCapacity;

        EntityArchetype _bodyArchetype;
        EntityArchetype _shapeArchetype;
        EntityArchetype _contactArchetype;

        static int AlignToChunk(int requested, int entitiesPerChunk)
        {
            return ((requested + entitiesPerChunk - 1) / entitiesPerChunk) * entitiesPerChunk;
        }

        public void Initialize(EntityManager em, int bodyCount, int shapeCount, int contactCount)
        {
            BodyCapacity = AlignToChunk(bodyCount, BODY_PER_CHUNK);
            ShapeCapacity = AlignToChunk(shapeCount, SHAPE_PER_CHUNK);
            ContactCapacity = AlignToChunk(contactCount, CONTACT_PER_CHUNK);

            _bodyArchetype = em.CreateArchetype(
                typeof(PhysicsSlotMeta), typeof(FixedTransform2D), typeof(FixedCenterOfMass),
                typeof(FixedVelocity2D), typeof(FixedMassData), typeof(FixedBodyDynamics),
                typeof(FixedPrevState), typeof(FixedDeltaState), typeof(BodyLinkData),
                typeof(BodyIslandSleep));

            _shapeArchetype = em.CreateArchetype(
                typeof(ShapeSlotMeta), typeof(ShapeGeometry), typeof(ShapeProperties),
                typeof(ShapeAABBData), typeof(ShapeFilterData), typeof(ShapeEventFlags));

            _contactArchetype = em.CreateArchetype(
                typeof(ContactSlotMeta), typeof(ContactPairData), typeof(ContactEdgesData),
                typeof(ContactManifoldData), typeof(ContactSolverData), typeof(ContactIslandData),
                typeof(ContactCacheData));

            BodyEntities = new NativeArray<Entity>(BodyCapacity, Allocator.Persistent);
            ShapeEntities = new NativeArray<Entity>(ShapeCapacity, Allocator.Persistent);
            ContactEntities = new NativeArray<Entity>(ContactCapacity, Allocator.Persistent);

            em.CreateEntity(_bodyArchetype, BodyEntities);
            em.CreateEntity(_shapeArchetype, ShapeEntities);
            em.CreateEntity(_contactArchetype, ContactEntities);

            BodyIdPool = new NativeIdPool(BodyCapacity, Allocator.Persistent);
            BodyIdPool.PreFillSlots(BodyCapacity);
            ShapeIdPool = new NativeIdPool(ShapeCapacity, Allocator.Persistent);
            ShapeIdPool.PreFillSlots(ShapeCapacity);
            ContactIdPool = new NativeIdPool(ContactCapacity, Allocator.Persistent);
            ContactIdPool.PreFillSlots(ContactCapacity);

            InitializeDeadSlots(em);
        }

        void InitializeDeadSlots(EntityManager em)
        {
            for (int i = 0; i < BodyCapacity; i++)
            {
                em.SetComponentData(BodyEntities[i], new PhysicsSlotMeta
                {
                    SlotIndex = i, IsActive = 0, BodyType = 0, Revision = 0,
                    UserDataHandle = Core.NullIndex, BodyMoveIndex = Core.NullIndex
                });
                em.SetComponentData(BodyEntities[i], new BodyLinkData
                {
                    HeadShapeSlot = Core.NullIndex, HeadChainSlot = Core.NullIndex,
                    HeadJointKey = Core.NullIndex, HeadContactKey = Core.NullIndex
                });
                em.SetComponentData(BodyEntities[i], new BodyIslandSleep
                {
                    IslandId = Core.NullIndex, IslandPrev = Core.NullIndex,
                    IslandNext = Core.NullIndex
                });
            }

            var degenerateAABB = new AABB(
                new FVector2(FP.MaxValue, FP.MaxValue),
                new FVector2(FP.MinValue, FP.MinValue));

            for (int i = 0; i < ShapeCapacity; i++)
            {
                em.SetComponentData(ShapeEntities[i], new ShapeSlotMeta
                {
                    SlotIndex = i, IsActive = 0, ProxyKey = Core.NullIndex
                });
                em.SetComponentData(ShapeEntities[i], new ShapeAABBData
                {
                    AABB = degenerateAABB, FatAABB = degenerateAABB
                });
                em.SetComponentData(ShapeEntities[i], new ShapeProperties
                {
                    OwnerBodySlot = Core.NullIndex, PrevShapeSlot = Core.NullIndex,
                    NextShapeSlot = Core.NullIndex, UserDataHandle = Core.NullIndex
                });
            }

            for (int i = 0; i < ContactCapacity; i++)
            {
                em.SetComponentData(ContactEntities[i], new ContactSlotMeta
                {
                    SlotIndex = i, IsActive = 0,
                    SetIndex = Core.NullIndex, ColorIndex = Core.NullIndex
                });
                em.SetComponentData(ContactEntities[i], new ContactIslandData
                {
                    IslandId = Core.NullIndex, IslandPrev = Core.NullIndex,
                    IslandNext = Core.NullIndex
                });
            }
        }

        public void ExpandBodyPool(EntityManager em)
        {
            int oldCap = BodyCapacity;
            int newCap = oldCap + BODY_PER_CHUNK;
            var newArr = new NativeArray<Entity>(newCap, Allocator.Persistent);
            NativeArray<Entity>.Copy(BodyEntities, newArr, oldCap);
            var expansion = new NativeArray<Entity>(BODY_PER_CHUNK, Allocator.Temp);
            em.CreateEntity(_bodyArchetype, expansion);
            for (int i = 0; i < BODY_PER_CHUNK; i++)
            {
                newArr[oldCap + i] = expansion[i];
                em.SetComponentData(expansion[i], new PhysicsSlotMeta { SlotIndex = oldCap + i, IsActive = 0 });
                em.SetComponentData(expansion[i], new BodyLinkData
                {
                    HeadShapeSlot = Core.NullIndex, HeadChainSlot = Core.NullIndex,
                    HeadJointKey = Core.NullIndex, HeadContactKey = Core.NullIndex
                });
                em.SetComponentData(expansion[i], new BodyIslandSleep
                {
                    IslandId = Core.NullIndex, IslandPrev = Core.NullIndex, IslandNext = Core.NullIndex
                });
            }
            expansion.Dispose();
            BodyEntities.Dispose();
            BodyEntities = newArr;
            BodyCapacity = newCap;
            BodyIdPool.ExpandCapacity(BODY_PER_CHUNK);
        }

        public void ExpandShapePool(EntityManager em)
        {
            int oldCap = ShapeCapacity;
            int newCap = oldCap + SHAPE_PER_CHUNK;
            var newArr = new NativeArray<Entity>(newCap, Allocator.Persistent);
            NativeArray<Entity>.Copy(ShapeEntities, newArr, oldCap);
            var expansion = new NativeArray<Entity>(SHAPE_PER_CHUNK, Allocator.Temp);
            em.CreateEntity(_shapeArchetype, expansion);
            var degenerateAABB = new AABB(
                new FVector2(FP.MaxValue, FP.MaxValue), new FVector2(FP.MinValue, FP.MinValue));
            for (int i = 0; i < SHAPE_PER_CHUNK; i++)
            {
                newArr[oldCap + i] = expansion[i];
                em.SetComponentData(expansion[i], new ShapeSlotMeta
                {
                    SlotIndex = oldCap + i, IsActive = 0, ProxyKey = Core.NullIndex
                });
                em.SetComponentData(expansion[i], new ShapeAABBData
                {
                    AABB = degenerateAABB, FatAABB = degenerateAABB
                });
                em.SetComponentData(expansion[i], new ShapeProperties
                {
                    OwnerBodySlot = Core.NullIndex, PrevShapeSlot = Core.NullIndex,
                    NextShapeSlot = Core.NullIndex, UserDataHandle = Core.NullIndex
                });
            }
            expansion.Dispose();
            ShapeEntities.Dispose();
            ShapeEntities = newArr;
            ShapeCapacity = newCap;
            ShapeIdPool.ExpandCapacity(SHAPE_PER_CHUNK);
        }

        public void ExpandContactPool(EntityManager em)
        {
            int oldCap = ContactCapacity;
            int newCap = oldCap + CONTACT_PER_CHUNK;
            var newArr = new NativeArray<Entity>(newCap, Allocator.Persistent);
            NativeArray<Entity>.Copy(ContactEntities, newArr, oldCap);
            var expansion = new NativeArray<Entity>(CONTACT_PER_CHUNK, Allocator.Temp);
            em.CreateEntity(_contactArchetype, expansion);
            for (int i = 0; i < CONTACT_PER_CHUNK; i++)
            {
                newArr[oldCap + i] = expansion[i];
                em.SetComponentData(expansion[i], new ContactSlotMeta
                {
                    SlotIndex = oldCap + i, IsActive = 0,
                    SetIndex = Core.NullIndex, ColorIndex = Core.NullIndex
                });
                em.SetComponentData(expansion[i], new ContactIslandData
                {
                    IslandId = Core.NullIndex, IslandPrev = Core.NullIndex, IslandNext = Core.NullIndex
                });
            }
            expansion.Dispose();
            ContactEntities.Dispose();
            ContactEntities = newArr;
            ContactCapacity = newCap;
            ContactIdPool.ExpandCapacity(CONTACT_PER_CHUNK);
        }

        public void Dispose()
        {
            if (BodyEntities.IsCreated) BodyEntities.Dispose();
            if (ShapeEntities.IsCreated) ShapeEntities.Dispose();
            if (ContactEntities.IsCreated) ContactEntities.Dispose();
            BodyIdPool.Dispose();
            ShapeIdPool.Dispose();
            ContactIdPool.Dispose();
        }
    }
}
