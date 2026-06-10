using Box2DSharp.Common;
using Unity.Entities;
using UnityEngine;

namespace FixedBox2DV3.Integration.ECS
{
    /// <summary>
    /// Debug validation system for ECS pool data integrity.
    /// Runs standalone without World reference -- validates pool-internal consistency.
    /// Enable via PhysicsPoolValidationConfig singleton.
    /// </summary>
    public struct PhysicsPoolValidationConfig : IComponentData
    {
        public byte ValidateBodies;
        public byte ValidateShapes;
        public byte ValidateContacts;
        public int MaxErrorsPerTick;
    }

    [UpdateInGroup(typeof(EcsPhysicsSystemGroup))]
    [UpdateAfter(typeof(EcsSleepSystem))]
    public partial struct EcsPoolValidationSystem : ISystem
    {
        EntityQuery _poolQuery;
        int _tickCount;

        public void OnCreate(ref SystemState state)
        {
            state.RequireForUpdate<PhysicsPoolValidationConfig>();
            _poolQuery = state.GetEntityQuery(ComponentType.ReadOnly<PhysicsPoolManagerSingleton>());
        }

        public void OnUpdate(ref SystemState state)
        {
            if (_poolQuery.IsEmpty) return;

            var config = SystemAPI.GetSingleton<PhysicsPoolValidationConfig>();
            var poolSingleton = state.EntityManager.GetComponentObject<PhysicsPoolManagerSingleton>(
                _poolQuery.GetSingletonEntity());
            if (!poolSingleton.IsInitialized) return;

            _tickCount++;
            int maxErrors = config.MaxErrorsPerTick > 0 ? config.MaxErrorsPerTick : 10;
            int errors = 0;

            if (config.ValidateBodies != 0)
                errors += ValidateBodies(state.EntityManager, ref poolSingleton.Pool, maxErrors);
            if (config.ValidateShapes != 0)
                errors += ValidateShapes(state.EntityManager, ref poolSingleton.Pool, maxErrors - errors);
            if (config.ValidateContacts != 0)
                errors += ValidateContacts(state.EntityManager, ref poolSingleton.Pool, maxErrors - errors);

            if (errors > 0)
                Debug.LogWarning($"[EcsPoolValidation] tick={_tickCount}: {errors} issue(s) found");
        }

        static int ValidateBodies(EntityManager em, ref PhysicsPoolManager pool, int maxErrors)
        {
            int errors = 0;
            for (int i = 0; i < pool.BodyCapacity && errors < maxErrors; i++)
            {
                var entity = pool.BodyEntities[i];
                var meta = em.GetComponentData<PhysicsSlotMeta>(entity);
                if (meta.SlotIndex != i)
                {
                    errors++;
                    Debug.LogError($"[Validation] Body slot {i} has wrong SlotIndex={meta.SlotIndex}");
                }
            }
            return errors;
        }

        static int ValidateShapes(EntityManager em, ref PhysicsPoolManager pool, int maxErrors)
        {
            int errors = 0;
            for (int i = 0; i < pool.ShapeCapacity && errors < maxErrors; i++)
            {
                var entity = pool.ShapeEntities[i];
                var meta = em.GetComponentData<ShapeSlotMeta>(entity);
                if (meta.SlotIndex != i)
                {
                    errors++;
                    Debug.LogError($"[Validation] Shape slot {i} has wrong SlotIndex={meta.SlotIndex}");
                }
                if (meta.IsActive != 0)
                {
                    var props = em.GetComponentData<ShapeProperties>(entity);
                    if (props.OwnerBodySlot < 0 || props.OwnerBodySlot >= pool.BodyCapacity)
                    {
                        errors++;
                        Debug.LogError($"[Validation] Shape {i} has invalid OwnerBodySlot={props.OwnerBodySlot}");
                    }
                }
            }
            return errors;
        }

        static int ValidateContacts(EntityManager em, ref PhysicsPoolManager pool, int maxErrors)
        {
            int errors = 0;
            for (int i = 0; i < pool.ContactCapacity && errors < maxErrors; i++)
            {
                var entity = pool.ContactEntities[i];
                var meta = em.GetComponentData<ContactSlotMeta>(entity);
                if (meta.SlotIndex != i)
                {
                    errors++;
                    Debug.LogError($"[Validation] Contact slot {i} has wrong SlotIndex={meta.SlotIndex}");
                }
                if (meta.IsActive != 0)
                {
                    var pair = em.GetComponentData<ContactPairData>(entity);
                    if (pair.ShapeSlotA < 0 || pair.ShapeSlotA >= pool.ShapeCapacity ||
                        pair.ShapeSlotB < 0 || pair.ShapeSlotB >= pool.ShapeCapacity)
                    {
                        errors++;
                        Debug.LogError($"[Validation] Contact {i} has invalid shape slots");
                    }
                }
            }
            return errors;
        }
    }
}
