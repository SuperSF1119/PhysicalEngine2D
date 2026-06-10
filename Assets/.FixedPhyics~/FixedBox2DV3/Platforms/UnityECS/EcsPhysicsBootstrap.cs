using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;

namespace FixedBox2DV3.Integration.ECS
{
    /// <summary>
    /// Entity factory helpers for creating physics entities in the ECS pool system.
    /// Migrated from ECSSystems.cs PhysicsEntityFactory.
    /// These create game entities with PhysicsBodyRef + allocate pool body/shape slots.
    /// </summary>
    public static class EcsPhysicsBootstrap
    {
        /// <summary>
        /// Create a game entity with PhysicsBodyRef pointing to a pre-allocated pool body slot.
        /// The caller is responsible for populating the body slot data on the pool entity.
        /// </summary>
        public static Entity CreateGameEntity(EntityManager em, int bodySlot)
        {
            var entity = em.CreateEntity(
                typeof(PhysicsBodyRef),
                typeof(PhysicsResult),
                typeof(PhysicsForceInput),
                typeof(LocalTransform),
                typeof(LocalToWorld));

            em.SetComponentData(entity, new PhysicsBodyRef
            {
                BodyIndex1 = bodySlot, WorldIndex = 0, Revision = 0
            });

            em.SetComponentData(entity, LocalTransform.FromPosition(float3.zero));

            return entity;
        }

        /// <summary>
        /// Allocate a body slot from the pool and mark it active.
        /// Returns the slot index, or -1 if pool is full.
        /// </summary>
        public static int AllocBodySlot(ref PhysicsPoolManager pool, EntityManager em, BodyType type)
        {
            int slot = pool.BodyIdPool.AllocId();
            if (slot >= pool.BodyCapacity)
            {
                pool.ExpandBodyPool(em);
            }

            em.SetComponentData(pool.BodyEntities[slot], new PhysicsSlotMeta
            {
                SlotIndex = slot,
                IsActive = 1,
                BodyType = (byte)type,
                Revision = 0,
                UserDataHandle = Core.NullIndex,
                BodyMoveIndex = Core.NullIndex
            });

            return slot;
        }

        /// <summary>
        /// Allocate a shape slot from the pool and mark it active.
        /// Returns the slot index, or -1 if pool is full.
        /// </summary>
        public static int AllocShapeSlot(ref PhysicsPoolManager pool, EntityManager em,
            int ownerBodySlot, ShapeType shapeType, UnionShape geometry)
        {
            int slot = pool.ShapeIdPool.AllocId();
            if (slot >= pool.ShapeCapacity)
            {
                pool.ExpandShapePool(em);
            }

            em.SetComponentData(pool.ShapeEntities[slot], new ShapeSlotMeta
            {
                SlotIndex = slot,
                IsActive = 1,
                ShapeType = (byte)shapeType,
                ProxyKey = Core.NullIndex,
                Revision = 0
            });

            em.SetComponentData(pool.ShapeEntities[slot], new ShapeGeometry
            {
                Union = geometry
            });

            em.SetComponentData(pool.ShapeEntities[slot], new ShapeProperties
            {
                OwnerBodySlot = ownerBodySlot,
                PrevShapeSlot = Core.NullIndex,
                NextShapeSlot = Core.NullIndex,
                UserDataHandle = Core.NullIndex
            });

            return slot;
        }

        /// <summary>
        /// Release a body slot back to the pool.
        /// </summary>
        public static void FreeBodySlot(ref PhysicsPoolManager pool, EntityManager em, int slot)
        {
            em.SetComponentData(pool.BodyEntities[slot], new PhysicsSlotMeta
            {
                SlotIndex = slot, IsActive = 0
            });
            pool.BodyIdPool.FreeId(slot);
        }

        /// <summary>
        /// Release a shape slot back to the pool.
        /// </summary>
        public static void FreeShapeSlot(ref PhysicsPoolManager pool, EntityManager em, int slot)
        {
            em.SetComponentData(pool.ShapeEntities[slot], new ShapeSlotMeta
            {
                SlotIndex = slot, IsActive = 0, ProxyKey = Core.NullIndex
            });
            pool.ShapeIdPool.FreeId(slot);
        }
    }
}
