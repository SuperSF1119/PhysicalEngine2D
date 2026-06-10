using Box2DSharp.Common;
using Unity.Burst;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Entities;
using Unity.Jobs;

namespace FixedBox2DV3.Integration.ECS
{
    /// <summary>
    /// Computes world-space AABBs for all active shapes via a parallel Burst job.
    /// Job reads/writes ECS data directly through ComponentLookup (zero intermediate copies).
    /// </summary>
    [UpdateInGroup(typeof(EcsPhysicsSystemGroup))]
    [UpdateAfter(typeof(EcsInputSystem))]
    public partial struct EcsAABBSyncSystem : ISystem
    {
        EntityQuery _poolQuery;

        ComponentLookup<ShapeSlotMeta> _shapeMetaLookup;
        ComponentLookup<ShapeGeometry> _shapeGeomLookup;
        ComponentLookup<ShapeProperties> _shapePropsLookup;
        ComponentLookup<ShapeAABBData> _shapeAabbLookup;
        ComponentLookup<PhysicsSlotMeta> _bodyMetaLookup;
        ComponentLookup<FixedTransform2D> _bodyTransformLookup;

        public void OnCreate(ref SystemState state)
        {
            _poolQuery = state.GetEntityQuery(ComponentType.ReadOnly<PhysicsPoolManagerSingleton>());

            _shapeMetaLookup = state.GetComponentLookup<ShapeSlotMeta>(true);
            _shapeGeomLookup = state.GetComponentLookup<ShapeGeometry>(true);
            _shapePropsLookup = state.GetComponentLookup<ShapeProperties>(true);
            _shapeAabbLookup = state.GetComponentLookup<ShapeAABBData>(false);
            _bodyMetaLookup = state.GetComponentLookup<PhysicsSlotMeta>(true);
            _bodyTransformLookup = state.GetComponentLookup<FixedTransform2D>(true);

            state.RequireForUpdate<PhysicsPoolManagerSingleton>();
        }

        public void OnUpdate(ref SystemState state)
        {
            if (_poolQuery.IsEmpty) return;

            var poolSingleton = state.EntityManager.GetComponentObject<PhysicsPoolManagerSingleton>(
                _poolQuery.GetSingletonEntity());
            if (!poolSingleton.IsInitialized) return;

            _shapeMetaLookup.Update(ref state);
            _shapeGeomLookup.Update(ref state);
            _shapePropsLookup.Update(ref state);
            _shapeAabbLookup.Update(ref state);
            _bodyMetaLookup.Update(ref state);
            _bodyTransformLookup.Update(ref state);

            ref var pool = ref poolSingleton.Pool;

            new SyncShapeAABBsJob
            {
                ShapeEntities = pool.ShapeEntities,
                BodyEntities = pool.BodyEntities,
                ShapeMetaLookup = _shapeMetaLookup,
                ShapeGeomLookup = _shapeGeomLookup,
                ShapePropsLookup = _shapePropsLookup,
                ShapeAabbLookup = _shapeAabbLookup,
                BodyMetaLookup = _bodyMetaLookup,
                BodyTransformLookup = _bodyTransformLookup,
                AabbMargin = Core.AabbMargin,
            }.Schedule(pool.ShapeCapacity, PhysicsConstants.MIN_PHYSICS_JOB_BATCH).Complete();
        }
    }

    [BurstCompile]
    struct SyncShapeAABBsJob : IJobParallelFor
    {
        [ReadOnly] public NativeArray<Entity> ShapeEntities;
        [ReadOnly] public NativeArray<Entity> BodyEntities;

        [ReadOnly] public ComponentLookup<ShapeSlotMeta> ShapeMetaLookup;
        [ReadOnly] public ComponentLookup<ShapeGeometry> ShapeGeomLookup;
        [ReadOnly] public ComponentLookup<ShapeProperties> ShapePropsLookup;
        [ReadOnly] public ComponentLookup<PhysicsSlotMeta> BodyMetaLookup;
        [ReadOnly] public ComponentLookup<FixedTransform2D> BodyTransformLookup;

        [NativeDisableParallelForRestriction]
        public ComponentLookup<ShapeAABBData> ShapeAabbLookup;

        public FP AabbMargin;

        public void Execute(int i)
        {
            Entity shapeEntity = ShapeEntities[i];
            var meta = ShapeMetaLookup[shapeEntity];
            if (meta.IsActive == 0) return;

            var props = ShapePropsLookup[shapeEntity];
            int bodySlot = props.OwnerBodySlot;
            if (bodySlot < 0 || bodySlot >= BodyEntities.Length) return;

            Entity bodyEntity = BodyEntities[bodySlot];
            if (BodyMetaLookup[bodyEntity].IsActive == 0) return;

            var bodyTf = BodyTransformLookup[bodyEntity];
            var xf = new Transform(bodyTf.P, bodyTf.Q);
            var geom = ShapeGeomLookup[shapeEntity];
            AABB aabb = ComputeShapeAABB((ShapeType)meta.ShapeType, geom.Union, xf);

            var aabbData = ShapeAabbLookup[shapeEntity];
            aabbData.AABB = aabb;

            bool outsideFat = aabb.LowerBound.X < aabbData.FatAABB.LowerBound.X ||
                              aabb.LowerBound.Y < aabbData.FatAABB.LowerBound.Y ||
                              aabb.UpperBound.X > aabbData.FatAABB.UpperBound.X ||
                              aabb.UpperBound.Y > aabbData.FatAABB.UpperBound.Y;

            if (outsideFat)
            {
                aabbData.FatAABB = new AABB(
                    new FVector2(aabb.LowerBound.X - AabbMargin, aabb.LowerBound.Y - AabbMargin),
                    new FVector2(aabb.UpperBound.X + AabbMargin, aabb.UpperBound.Y + AabbMargin));
            }

            ShapeAabbLookup[shapeEntity] = aabbData;
        }

        static AABB ComputeShapeAABB(ShapeType type, in UnionShape union, in Transform xf)
        {
            switch (type)
            {
                case ShapeType.CircleShape:
                {
                    FVector2 p = B2Math.TransformPoint(xf, union.Circle.Center);
                    FP r = union.Circle.Radius;
                    return new AABB(new FVector2(p.X - r, p.Y - r), new FVector2(p.X + r, p.Y + r));
                }
                case ShapeType.CapsuleShape:
                {
                    FVector2 v1 = B2Math.TransformPoint(xf, union.Capsule.Center1);
                    FVector2 v2 = B2Math.TransformPoint(xf, union.Capsule.Center2);
                    FVector2 r = new FVector2(union.Capsule.Radius, union.Capsule.Radius);
                    return new AABB(B2Math.Sub(B2Math.Min(v1, v2), r), B2Math.Add(B2Math.Max(v1, v2), r));
                }
                case ShapeType.PolygonShape:
                {
                    FVector2 lower = B2Math.TransformPoint(xf, union.Polygon.Vertices[0]);
                    FVector2 upper = lower;
                    for (int v = 1; v < union.Polygon.Count; v++)
                    {
                        FVector2 p = B2Math.TransformPoint(xf, union.Polygon.Vertices[v]);
                        lower = B2Math.Min(lower, p);
                        upper = B2Math.Max(upper, p);
                    }
                    FVector2 r = new FVector2(union.Polygon.Radius, union.Polygon.Radius);
                    return new AABB(B2Math.Sub(lower, r), B2Math.Add(upper, r));
                }
                case ShapeType.SegmentShape:
                {
                    FVector2 v1 = B2Math.TransformPoint(xf, union.Segment.Point1);
                    FVector2 v2 = B2Math.TransformPoint(xf, union.Segment.Point2);
                    return new AABB(B2Math.Min(v1, v2), B2Math.Max(v1, v2));
                }
                case ShapeType.ChainSegmentShape:
                {
                    FVector2 v1 = B2Math.TransformPoint(xf, union.ChainSegment.Segment.Point1);
                    FVector2 v2 = B2Math.TransformPoint(xf, union.ChainSegment.Segment.Point2);
                    return new AABB(B2Math.Min(v1, v2), B2Math.Max(v1, v2));
                }
                default:
                    return new AABB(xf.P, xf.P);
            }
        }
    }
}
