using Box2DSharp.Common;
using FixedBox2DV3;
using FixedBox2DV3.Integration.ECS;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;
using UnityEngine;

namespace FixedBox2DV3.Demo
{
    /// <summary>
    /// MonoBehaviour that bootstraps the ECS physics demo:
    /// creates 10000 dynamic boxes + boundary walls in a confined area.
    /// Attach to any GameObject in the scene.
    /// </summary>
    public class DemoBootstrap : MonoBehaviour
    {
        [Header("Simulation")]
        public int BoxCount = 10000;
        public float ArenaHalfSize = 50f;
        public float BoxHalfSize = 0.3f;

        [Header("Physics")]
        public int SubStepCount = 4;
        public float Gravity = -10f;
        public float Restitution = 0.5f;
        public float Friction = 0.3f;

        void Start()
        {
            var em = Unity.Entities.World.DefaultGameObjectInjectionWorld.EntityManager;

            // Create singleton entities
            CreateSingletons(em);

            // Initialize pool
            int bodyCapacity = BoxCount + 8;
            int shapeCapacity = BoxCount + 8;
            int contactCapacity = BoxCount * 4;

            var poolEntity = em.CreateEntity();
            var poolSingleton = new PhysicsPoolManagerSingleton();
            poolSingleton.Pool.Initialize(em, bodyCapacity, shapeCapacity, contactCapacity);
            poolSingleton.IsInitialized = true;
            em.AddComponentObject(poolEntity, poolSingleton);

            var nativePhysics = new NativePhysicsState();
            nativePhysics.Initialize(bodyCapacity, shapeCapacity, contactCapacity);
            em.AddComponentObject(poolEntity, nativePhysics);

            // Create arena walls (static boxes)
            FP halfSize = (FP)ArenaHalfSize;
            FP wallThickness = (FP)2;

            CreateStaticBox(em, ref poolSingleton.Pool,
                new FVector2(FP.Zero, -halfSize - wallThickness), halfSize + wallThickness, wallThickness);
            CreateStaticBox(em, ref poolSingleton.Pool,
                new FVector2(FP.Zero, halfSize + wallThickness), halfSize + wallThickness, wallThickness);
            CreateStaticBox(em, ref poolSingleton.Pool,
                new FVector2(-halfSize - wallThickness, FP.Zero), wallThickness, halfSize + wallThickness);
            CreateStaticBox(em, ref poolSingleton.Pool,
                new FVector2(halfSize + wallThickness, FP.Zero), wallThickness, halfSize + wallThickness);

            // Create dynamic boxes
            var rng = new Unity.Mathematics.Random(42);
            FP boxHalf = (FP)BoxHalfSize;

            for (int i = 0; i < BoxCount; i++)
            {
                float px = rng.NextFloat(-ArenaHalfSize * 0.9f, ArenaHalfSize * 0.9f);
                float py = rng.NextFloat(-ArenaHalfSize * 0.9f, ArenaHalfSize * 0.9f);
                float vx = rng.NextFloat(-5f, 5f);
                float vy = rng.NextFloat(-5f, 5f);

                CreateDynamicBox(em, ref poolSingleton.Pool,
                    new FVector2((FP)px, (FP)py),
                    new FVector2((FP)vx, (FP)vy),
                    boxHalf, (FP)Friction, (FP)Restitution);
            }

            Debug.Log($"[DemoBootstrap] Created {BoxCount} dynamic boxes + 4 walls in {ArenaHalfSize*2}x{ArenaHalfSize*2} arena");
        }

        void CreateSingletons(EntityManager em)
        {
            var configEntity = em.CreateEntity();
            em.AddComponentData(configEntity, new WorldConfigSingleton
            {
                Gravity = new FVector2(FP.Zero, (FP)Gravity),
                HitEventThreshold = (FP)1,
                RestitutionThreshold = (FP)1,
                MaxLinearVelocity = (FP)100,
                ContactPushOutVelocity = (FP)3,
                ContactHertz = (FP)30,
                ContactDampingRatio = (FP)10,
                JointHertz = (FP)60,
                JointDampingRatio = (FP)2,
                SubStepCount = SubStepCount,
                EnableWarmStarting = 1,
                EnableTemporalGridBroadPhase = 1,
                BroadPhaseCellSize = FP.One,
                BroadPhaseMaxCellsPerShape = 64,
                BroadPhaseSparsePairwiseThreshold = 8,
                BroadPhaseMicroLeafSize = 4,
                BroadPhaseRebaseInterval = 128
            });

            var worldEntity = em.CreateEntity();
            em.AddComponentData(worldEntity, new PhysicsWorldSingleton
            {
                WorldIndex1 = 0,
                WorldRevision = 0,
                SubSteps = SubStepCount,
                TargetPhysicsHz = 60,
            });
        }

        int CreateStaticBox(EntityManager em, ref PhysicsPoolManager pool,
            FVector2 position, FP halfW, FP halfH)
        {
            int bodySlot = EcsPhysicsBootstrap.AllocBodySlot(ref pool, em, BodyType.StaticBody);
            var bodyEntity = pool.BodyEntities[bodySlot];

            em.SetComponentData(bodyEntity, new FixedTransform2D
            {
                P = position, Q = Rot.Identity
            });
            em.SetComponentData(bodyEntity, new FixedCenterOfMass { Center = position });
            em.SetComponentData(bodyEntity, new FixedMassData
            {
                Mass = FP.Zero, InvMass = FP.Zero,
                Inertia = FP.Zero, InvInertia = FP.Zero,
            });
            em.SetComponentData(bodyEntity, new FixedBodyDynamics());

            var polygon = Geometry.MakeBox(halfW, halfH);
            int shapeSlot = EcsPhysicsBootstrap.AllocShapeSlot(
                ref pool, em, bodySlot, ShapeType.PolygonShape,
                new UnionShape { Polygon = polygon });

            em.SetComponentData(pool.ShapeEntities[shapeSlot], new ShapeFilterData
            {
                CategoryBits = ulong.MaxValue, MaskBits = ulong.MaxValue
            });
            em.SetComponentData(pool.ShapeEntities[shapeSlot], new ShapeProperties
            {
                OwnerBodySlot = bodySlot,
                Friction = (FP)Friction,
                Restitution = (FP)Restitution,
                Density = FP.Zero,
                PrevShapeSlot = Core.NullIndex,
                NextShapeSlot = Core.NullIndex,
                UserDataHandle = Core.NullIndex,
            });

            return bodySlot;
        }

        void CreateDynamicBox(EntityManager em, ref PhysicsPoolManager pool,
            FVector2 position, FVector2 velocity, FP halfSize, FP friction, FP restitution)
        {
            int bodySlot = EcsPhysicsBootstrap.AllocBodySlot(ref pool, em, BodyType.DynamicBody);
            var bodyEntity = pool.BodyEntities[bodySlot];

            FP density = FP.One;
            FP area = (FP)4 * halfSize * halfSize;
            FP mass = density * area;
            FP inertia = mass * ((FP)2 * halfSize * halfSize + (FP)2 * halfSize * halfSize) / (FP)12;

            em.SetComponentData(bodyEntity, new FixedTransform2D
            {
                P = position, Q = Rot.Identity
            });
            em.SetComponentData(bodyEntity, new FixedCenterOfMass { Center = position });
            em.SetComponentData(bodyEntity, new FixedVelocity2D
            {
                Linear = velocity, Angular = FP.Zero, Flags = 0
            });
            em.SetComponentData(bodyEntity, new FixedMassData
            {
                Mass = mass,
                InvMass = mass > FP.Zero ? FP.One / mass : FP.Zero,
                Inertia = inertia,
                InvInertia = inertia > FP.Zero ? FP.One / inertia : FP.Zero,
                MinExtent = halfSize,
                MaxExtent = halfSize * FP.Sqrt((FP)2),
            });
            em.SetComponentData(bodyEntity, new FixedBodyDynamics
            {
                GravityScale = FP.One,
                LinearDamping = (FP)0.1m,
                AngularDamping = (FP)0.1m,
            });
            em.SetComponentData(bodyEntity, new FixedDeltaState
            {
                DeltaPosition = FVector2.Zero,
                DeltaRotation = Rot.Identity,
            });
            em.SetComponentData(bodyEntity, new FixedPrevState
            {
                Rotation0 = Rot.Identity,
                Center0 = position,
            });
            em.SetComponentData(bodyEntity, new BodyIslandSleep
            {
                IslandId = Core.NullIndex, IslandPrev = Core.NullIndex, IslandNext = Core.NullIndex,
                SleepThreshold = (FP)0.05m,
            });

            var polygon = Geometry.MakeBox(halfSize, halfSize);
            int shapeSlot = EcsPhysicsBootstrap.AllocShapeSlot(
                ref pool, em, bodySlot, ShapeType.PolygonShape,
                new UnionShape { Polygon = polygon });

            em.SetComponentData(pool.ShapeEntities[shapeSlot], new ShapeFilterData
            {
                CategoryBits = ulong.MaxValue, MaskBits = ulong.MaxValue
            });
            em.SetComponentData(pool.ShapeEntities[shapeSlot], new ShapeProperties
            {
                OwnerBodySlot = bodySlot,
                Friction = friction,
                Restitution = restitution,
                Density = density,
                PrevShapeSlot = Core.NullIndex,
                NextShapeSlot = Core.NullIndex,
                UserDataHandle = Core.NullIndex,
            });

            // Create game entity
            var gameEntity = EcsPhysicsBootstrap.CreateGameEntity(em, bodySlot);
            em.SetComponentData(gameEntity, LocalTransform.FromPosition(
                new float3((float)position.X, (float)position.Y, 0f)));
        }
    }
}
