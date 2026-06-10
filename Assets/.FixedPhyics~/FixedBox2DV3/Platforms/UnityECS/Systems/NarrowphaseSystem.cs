using Box2DSharp.Common;
using FixedBox2DV3;
using Unity.Entities;

namespace FixedBox2DV3.Integration.ECS
{
    /// <summary>
    /// [已废弃] 旧版窄相碰撞系统。
    /// 主线程串行遍历所有 Contact，通过 ComponentLookup 随机访问 Shape/Body 组件。
    /// 无 Burst 编译、无并行化、无 SIMD。DistanceCache ref mutation 导致无法并行化。
    ///
    /// 新方案: CustomECS 物理框架中的 NarrowPhasePerCellJob (per-Cell IJobParallelFor)，
    /// 基于 CellNarrowBuffer (L1 驻留 ~6KB per-Cell 去重 SoA 缓冲区)，
    /// BroadPhase Phase B 融合 Gather，DD/DS 分段 + SIMD 4-wide 批处理。
    /// 详见: Docs/Modules/M02/NarrowPhaseJob.md + TransientNarrowPhaseBuffer.md
    /// </summary>
    [System.Obsolete("已废弃: 将被 CustomECS NarrowPhasePerCellJob (per-Cell + SIMD 4-wide) 替代")]
    [UpdateInGroup(typeof(EcsPhysicsSystemGroup))]
    [UpdateAfter(typeof(EcsBroadPhaseSystem))]
    public partial struct EcsNarrowphaseSystem : ISystem
    {
        EntityQuery _poolQuery;

        ComponentLookup<ShapeSlotMeta> _shapeMetaLookup;
        ComponentLookup<ShapeGeometry> _shapeGeomLookup;
        ComponentLookup<ShapeAABBData> _shapeAabbLookup;
        ComponentLookup<ShapeEventFlags> _shapeFlagsLookup;
        ComponentLookup<ShapeProperties> _shapePropsLookup;
        ComponentLookup<FixedTransform2D> _transformLookup;

        ComponentLookup<ContactSlotMeta> _contactMetaLookup;
        ComponentLookup<ContactPairData> _contactPairLookup;
        ComponentLookup<ContactManifoldData> _contactManifoldLookup;
        ComponentLookup<ContactSolverData> _contactSolverLookup;
        ComponentLookup<ContactCacheData> _contactCacheLookup;

        public void OnCreate(ref SystemState state)
        {
            _poolQuery = state.GetEntityQuery(ComponentType.ReadOnly<PhysicsPoolManagerSingleton>());

            _shapeMetaLookup = state.GetComponentLookup<ShapeSlotMeta>(true);
            _shapeGeomLookup = state.GetComponentLookup<ShapeGeometry>(true);
            _shapeAabbLookup = state.GetComponentLookup<ShapeAABBData>(true);
            _shapeFlagsLookup = state.GetComponentLookup<ShapeEventFlags>(true);
            _shapePropsLookup = state.GetComponentLookup<ShapeProperties>(true);
            _transformLookup = state.GetComponentLookup<FixedTransform2D>(true);

            _contactMetaLookup = state.GetComponentLookup<ContactSlotMeta>(true);
            _contactPairLookup = state.GetComponentLookup<ContactPairData>(true);
            _contactManifoldLookup = state.GetComponentLookup<ContactManifoldData>(false);
            _contactSolverLookup = state.GetComponentLookup<ContactSolverData>(false);
            _contactCacheLookup = state.GetComponentLookup<ContactCacheData>(false);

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
            _shapeAabbLookup.Update(ref state);
            _shapeFlagsLookup.Update(ref state);
            _shapePropsLookup.Update(ref state);
            _transformLookup.Update(ref state);
            _contactMetaLookup.Update(ref state);
            _contactPairLookup.Update(ref state);
            _contactManifoldLookup.Update(ref state);
            _contactSolverLookup.Update(ref state);
            _contactCacheLookup.Update(ref state);

            ref var pool = ref poolSingleton.Pool;
            var shapeEntities = pool.ShapeEntities;
            var bodyEntities = pool.BodyEntities;
            var contactEntities = pool.ContactEntities;

            for (int i = 0; i < pool.ContactCapacity; i++)
            {
                var contactEntity = contactEntities[i];
                var contactMeta = _contactMetaLookup[contactEntity];
                if (contactMeta.IsActive == 0) continue;

                var pair = _contactPairLookup[contactEntity];
                int shapeSlotA = pair.ShapeSlotA;
                int shapeSlotB = pair.ShapeSlotB;

                if (shapeSlotA < 0 || shapeSlotA >= shapeEntities.Length ||
                    shapeSlotB < 0 || shapeSlotB >= shapeEntities.Length)
                    continue;

                var shapeEntityA = shapeEntities[shapeSlotA];
                var shapeEntityB = shapeEntities[shapeSlotB];

                if (!_shapeAabbLookup.HasComponent(shapeEntityA) ||
                    !_shapeAabbLookup.HasComponent(shapeEntityB))
                    continue;

                var aabbA = _shapeAabbLookup[shapeEntityA];
                var aabbB = _shapeAabbLookup[shapeEntityB];
                var sd = _contactSolverLookup[contactEntity];
                bool wasTouching = sd.SimFlags.IsSet(ContactSimFlags.TouchingFlag);

                if (!AABB.Overlaps(aabbA.FatAABB, aabbB.FatAABB))
                {
                    if (wasTouching)
                        sd.SimFlags |= ContactSimFlags.StoppedTouching;
                    sd.SimFlags &= ~ContactSimFlags.TouchingFlag;
                    sd.SimFlags |= ContactSimFlags.Disjoint;
                    _contactSolverLookup[contactEntity] = sd;
                    continue;
                }

                var metaA = _shapeMetaLookup[shapeEntityA];
                var metaB = _shapeMetaLookup[shapeEntityB];
                if (metaA.IsActive == 0 || metaB.IsActive == 0)
                {
                    if (wasTouching)
                        sd.SimFlags |= ContactSimFlags.StoppedTouching;
                    sd.SimFlags &= ~ContactSimFlags.TouchingFlag;
                    sd.SimFlags |= ContactSimFlags.Disjoint;
                    _contactSolverLookup[contactEntity] = sd;
                    continue;
                }

                var propsA = _shapePropsLookup[shapeEntityA];
                var propsB = _shapePropsLookup[shapeEntityB];
                int bodySlotA = propsA.OwnerBodySlot;
                int bodySlotB = propsB.OwnerBodySlot;

                if (bodySlotA < 0 || bodySlotA >= bodyEntities.Length ||
                    bodySlotB < 0 || bodySlotB >= bodyEntities.Length)
                    continue;

                var bodyEntityA = bodyEntities[bodySlotA];
                var bodyEntityB = bodyEntities[bodySlotB];

                if (!_transformLookup.HasComponent(bodyEntityA) ||
                    !_transformLookup.HasComponent(bodyEntityB))
                    continue;

                var ftA = _transformLookup[bodyEntityA];
                var ftB = _transformLookup[bodyEntityB];
                var xfA = new Transform(ftA.P, ftA.Q);
                var xfB = new Transform(ftB.P, ftB.Q);

                var flagsA = _shapeFlagsLookup[shapeEntityA];
                var flagsB = _shapeFlagsLookup[shapeEntityB];
                bool isSensor = flagsA.IsSensor != 0 || flagsB.IsSensor != 0;

                var geomA = _shapeGeomLookup[shapeEntityA];
                var geomB = _shapeGeomLookup[shapeEntityB];

                bool touching;
                var md = _contactManifoldLookup[contactEntity];
                var cd = _contactCacheLookup[contactEntity];

                if (isSensor)
                {
                    touching = false;
                    md.Manifold = default;
                }
                else
                {
                    md.Manifold = NarrowphaseDispatch(
                        (ShapeType)metaA.ShapeType, in geomA.Union, in xfA,
                        (ShapeType)metaB.ShapeType, in geomB.Union, in xfB,
                        ref cd.Cache);
                    touching = md.Manifold.PointCount > 0;
                }

                if (touching) sd.SimFlags |= ContactSimFlags.TouchingFlag;
                else sd.SimFlags &= ~ContactSimFlags.TouchingFlag;

                if (!wasTouching && touching) sd.SimFlags |= ContactSimFlags.StartedTouching;
                if (wasTouching && !touching) sd.SimFlags |= ContactSimFlags.StoppedTouching;

                _contactManifoldLookup[contactEntity] = md;
                _contactSolverLookup[contactEntity] = sd;
                _contactCacheLookup[contactEntity] = cd;
            }
        }

        static Manifold FlipManifold(Manifold m)
        {
            m.Normal = B2Math.Neg(m.Normal);
            return m;
        }

        static Manifold NarrowphaseDispatch(
            ShapeType typeA, in UnionShape uA, in Transform xfA,
            ShapeType typeB, in UnionShape uB, in Transform xfB,
            ref DistanceCache cache)
        {
            if (typeA == ShapeType.CircleShape && typeB == ShapeType.CircleShape)
                return ManifoldFunc.CollideCircles(in uA.Circle, in xfA, in uB.Circle, in xfB);
            if (typeA == ShapeType.CapsuleShape && typeB == ShapeType.CircleShape)
                return ManifoldFunc.CollideCapsuleAndCircle(in uA.Capsule, in xfA, in uB.Circle, in xfB);
            if (typeA == ShapeType.CircleShape && typeB == ShapeType.CapsuleShape)
                return FlipManifold(ManifoldFunc.CollideCapsuleAndCircle(in uB.Capsule, in xfB, in uA.Circle, in xfA));
            if (typeA == ShapeType.CapsuleShape && typeB == ShapeType.CapsuleShape)
                return ManifoldFunc.CollideCapsules(in uA.Capsule, in xfA, in uB.Capsule, in xfB);
            if (typeA == ShapeType.PolygonShape && typeB == ShapeType.CircleShape)
                return ManifoldFunc.CollidePolygonAndCircle(in uA.Polygon, in xfA, in uB.Circle, in xfB);
            if (typeA == ShapeType.CircleShape && typeB == ShapeType.PolygonShape)
                return FlipManifold(ManifoldFunc.CollidePolygonAndCircle(in uB.Polygon, in xfB, in uA.Circle, in xfA));
            if (typeA == ShapeType.PolygonShape && typeB == ShapeType.CapsuleShape)
                return ManifoldFunc.CollidePolygonAndCapsule(in uA.Polygon, in xfA, in uB.Capsule, in xfB);
            if (typeA == ShapeType.CapsuleShape && typeB == ShapeType.PolygonShape)
                return FlipManifold(ManifoldFunc.CollidePolygonAndCapsule(in uB.Polygon, in xfB, in uA.Capsule, in xfA));
            if (typeA == ShapeType.PolygonShape && typeB == ShapeType.PolygonShape)
                return ManifoldFunc.CollidePolygons(in uA.Polygon, in xfA, in uB.Polygon, in xfB);
            if (typeA == ShapeType.SegmentShape && typeB == ShapeType.CircleShape)
                return ManifoldFunc.CollideSegmentAndCircle(in uA.Segment, in xfA, in uB.Circle, in xfB);
            if (typeA == ShapeType.SegmentShape && typeB == ShapeType.CapsuleShape)
                return ManifoldFunc.CollideSegmentAndCapsule(in uA.Segment, in xfA, in uB.Capsule, in xfB);
            if (typeA == ShapeType.SegmentShape && typeB == ShapeType.PolygonShape)
                return ManifoldFunc.CollideSegmentAndPolygon(in uA.Segment, in xfA, in uB.Polygon, in xfB);
            if (typeA == ShapeType.ChainSegmentShape && typeB == ShapeType.CircleShape)
                return ManifoldFunc.CollideChainSegmentAndCircle(in uA.ChainSegment, in xfA, in uB.Circle, in xfB);
            if (typeA == ShapeType.ChainSegmentShape && typeB == ShapeType.CapsuleShape)
                return ManifoldFunc.CollideChainSegmentAndCapsule(in uA.ChainSegment, in xfA, in uB.Capsule, in xfB, ref cache);
            if (typeA == ShapeType.ChainSegmentShape && typeB == ShapeType.PolygonShape)
                return ManifoldFunc.CollideChainSegmentAndPolygon(in uA.ChainSegment, in xfA, in uB.Polygon, in xfB, ref cache);

            return default;
        }
    }
}
