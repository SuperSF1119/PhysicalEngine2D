using Box2DSharp.Common;
using FixedBox2DV3.Pipeline;
using Unity.Collections;
using Unity.Entities;

namespace FixedBox2DV3.Integration.ECS
{
    /// <summary>
    /// Full ECS solver: gathers body + contact data via ComponentLookup into PipelineContext,
    /// builds constraints via ConstraintBuilder, schedules the complete solver pipeline
    /// via PipelineScheduler, then scatters results back via ComponentLookup.
    /// </summary>
    [UpdateInGroup(typeof(EcsPhysicsSystemGroup))]
    [UpdateAfter(typeof(EcsNarrowphaseSystem))]
    public partial struct EcsSolverSystem : ISystem
    {
        EntityQuery _poolQuery;
        EntityQuery _nativePhysicsQuery;

        NativeConstraintGraph _constraintGraph;

        ComponentLookup<PhysicsSlotMeta> _metaLookup;
        ComponentLookup<FixedTransform2D> _transformLookup;
        ComponentLookup<FixedCenterOfMass> _centerLookup;
        ComponentLookup<FixedVelocity2D> _velocityLookup;
        ComponentLookup<FixedMassData> _massLookup;
        ComponentLookup<FixedBodyDynamics> _dynamicsLookup;
        ComponentLookup<FixedPrevState> _prevStateLookup;
        ComponentLookup<FixedDeltaState> _deltaStateLookup;

        ComponentLookup<ContactSlotMeta> _contactMetaLookup;
        ComponentLookup<ContactPairData> _contactPairLookup;
        ComponentLookup<ContactManifoldData> _contactManifoldLookup;
        ComponentLookup<ContactSolverData> _contactSolverLookup;

        public void OnCreate(ref SystemState state)
        {
            _poolQuery = state.GetEntityQuery(ComponentType.ReadOnly<PhysicsPoolManagerSingleton>());
            _nativePhysicsQuery = state.GetEntityQuery(ComponentType.ReadWrite<NativePhysicsState>());

            _constraintGraph = new NativeConstraintGraph(256, Allocator.Persistent);

            _metaLookup = state.GetComponentLookup<PhysicsSlotMeta>(true);
            _transformLookup = state.GetComponentLookup<FixedTransform2D>(false);
            _centerLookup = state.GetComponentLookup<FixedCenterOfMass>(false);
            _velocityLookup = state.GetComponentLookup<FixedVelocity2D>(false);
            _massLookup = state.GetComponentLookup<FixedMassData>(true);
            _dynamicsLookup = state.GetComponentLookup<FixedBodyDynamics>(false);
            _prevStateLookup = state.GetComponentLookup<FixedPrevState>(true);
            _deltaStateLookup = state.GetComponentLookup<FixedDeltaState>(false);

            _contactMetaLookup = state.GetComponentLookup<ContactSlotMeta>(true);
            _contactPairLookup = state.GetComponentLookup<ContactPairData>(true);
            _contactManifoldLookup = state.GetComponentLookup<ContactManifoldData>(false);
            _contactSolverLookup = state.GetComponentLookup<ContactSolverData>(true);

            state.RequireForUpdate<PhysicsPoolManagerSingleton>();
            state.RequireForUpdate<WorldConfigSingleton>();
        }

        public void OnDestroy(ref SystemState state)
        {
            if (_constraintGraph.ContactSlots.IsCreated)
                _constraintGraph.Dispose();
        }

        public void OnUpdate(ref SystemState state)
        {
            if (_poolQuery.IsEmpty) return;

            var poolSingleton = state.EntityManager.GetComponentObject<PhysicsPoolManagerSingleton>(
                _poolQuery.GetSingletonEntity());
            if (!poolSingleton.IsInitialized) return;

            var config = SystemAPI.GetSingleton<WorldConfigSingleton>();
            int subStepCount = config.SubStepCount > 0 ? config.SubStepCount : 4;
            FP dt = (FP)SystemAPI.Time.DeltaTime;
            if (dt <= FP.Zero) return;
            FP invDt = FP.One / dt;
            FP h = dt / (FP)subStepCount;
            FP invH = (FP)subStepCount / dt;

            _metaLookup.Update(ref state);
            _transformLookup.Update(ref state);
            _centerLookup.Update(ref state);
            _velocityLookup.Update(ref state);
            _massLookup.Update(ref state);
            _dynamicsLookup.Update(ref state);
            _prevStateLookup.Update(ref state);
            _deltaStateLookup.Update(ref state);
            _contactMetaLookup.Update(ref state);
            _contactPairLookup.Update(ref state);
            _contactManifoldLookup.Update(ref state);
            _contactSolverLookup.Update(ref state);

            ref var pool = ref poolSingleton.Pool;
            var bodyEntities = pool.BodyEntities;
            var contactEntities = pool.ContactEntities;

            // 1. Gather body data via ComponentLookup
            int totalBodies = pool.BodyCapacity;
            int awakeCount = 0;
            for (int i = 0; i < totalBodies; i++)
            {
                var meta = _metaLookup[bodyEntities[i]];
                if (meta.IsActive != 0 && meta.BodyType != (byte)BodyType.StaticBody)
                    awakeCount++;
            }

            if (awakeCount == 0) return;

            var ctx = new PipelineContext();

            ctx.BodySims = new NativeArray<BodySim>(awakeCount, Allocator.TempJob);
            ctx.BodyStates = new NativeArray<BodyState>(awakeCount, Allocator.TempJob);
            ctx.Sleeping = new NativeArray<byte>(awakeCount, Allocator.TempJob);
            ctx.SimToSlot = new NativeArray<int>(awakeCount, Allocator.TempJob);
            ctx.AwakeBodyCount = awakeCount;

            int j = 0;
            for (int i = 0; i < totalBodies; i++)
            {
                var bodyEntity = bodyEntities[i];
                var meta = _metaLookup[bodyEntity];
                if (meta.IsActive == 0 || meta.BodyType == (byte)BodyType.StaticBody)
                    continue;

                ctx.SimToSlot[j] = i;

                var tf = _transformLookup[bodyEntity];
                var center = _centerLookup[bodyEntity];
                var prevState = _prevStateLookup[bodyEntity];
                var mass = _massLookup[bodyEntity];
                var dyn = _dynamicsLookup[bodyEntity];
                var vel = _velocityLookup[bodyEntity];
                var delta = _deltaStateLookup[bodyEntity];

                ctx.BodySims[j] = new BodySim
                {
                    Transform = new Transform(tf.P, tf.Q),
                    Center = center.Center,
                    Rotation0 = prevState.Rotation0,
                    Center0 = prevState.Center0,
                    LocalCenter = mass.LocalCenter,
                    Force = dyn.Force,
                    Torque = dyn.Torque,
                    Mass = mass.Mass,
                    InvMass = mass.InvMass,
                    Inertia = mass.Inertia,
                    InvInertia = mass.InvInertia,
                    MinExtent = mass.MinExtent,
                    MaxExtent = mass.MaxExtent,
                    LinearDamping = dyn.LinearDamping,
                    AngularDamping = dyn.AngularDamping,
                    GravityScale = dyn.GravityScale,
                    BodyId = meta.SlotIndex,
                    IsFast = dyn.IsFast != 0,
                    IsBullet = dyn.IsBullet != 0,
                    IsSpeedCapped = dyn.IsSpeedCapped != 0,
                    AllowFastRotation = dyn.AllowFastRotation != 0,
                    EnlargeAABB = dyn.EnlargeAABB != 0
                };

                ctx.BodyStates[j] = new BodyState(
                    vel.Linear,
                    vel.Angular,
                    vel.Flags,
                    delta.DeltaPosition,
                    delta.DeltaRotation);

                j++;
            }

            // Build slot-to-sim reverse map for contacts
            var slotToSim = new NativeHashMap<int, int>(awakeCount, Allocator.Temp);
            for (int k = 0; k < awakeCount; k++)
                slotToSim.TryAdd(ctx.SimToSlot[k], k);

            // 2. Gather contact data via ComponentLookup
            int totalContacts = pool.ContactCapacity;
            int activeContacts = 0;
            for (int i = 0; i < totalContacts; i++)
            {
                var contactEntity = contactEntities[i];
                var cMeta = _contactMetaLookup[contactEntity];
                if (cMeta.IsActive != 0 &&
                    _contactSolverLookup[contactEntity].SimFlags.IsSet(ContactSimFlags.TouchingFlag))
                    activeContacts++;
            }

            ctx.ActiveContactCount = activeContacts;

            if (activeContacts > 0)
            {
                ctx.ContactBodySimA = new NativeArray<int>(activeContacts, Allocator.TempJob);
                ctx.ContactBodySimB = new NativeArray<int>(activeContacts, Allocator.TempJob);
                ctx.ContactShapeSlotA = new NativeArray<int>(activeContacts, Allocator.TempJob);
                ctx.ContactShapeSlotB = new NativeArray<int>(activeContacts, Allocator.TempJob);
                ctx.ContactManifolds = new NativeArray<Manifold>(activeContacts, Allocator.TempJob);
                ctx.ContactFlags = new NativeArray<ContactSimFlags>(activeContacts, Allocator.TempJob);
                ctx.ContactFriction = new NativeArray<FP>(activeContacts, Allocator.TempJob);
                ctx.ContactRestitution = new NativeArray<FP>(activeContacts, Allocator.TempJob);
                ctx.ContactInvMassA = new NativeArray<FP>(activeContacts, Allocator.TempJob);
                ctx.ContactInvIA = new NativeArray<FP>(activeContacts, Allocator.TempJob);
                ctx.ContactInvMassB = new NativeArray<FP>(activeContacts, Allocator.TempJob);
                ctx.ContactInvIB = new NativeArray<FP>(activeContacts, Allocator.TempJob);

                int ci = 0;
                for (int i = 0; i < totalContacts; i++)
                {
                    var contactEntity = contactEntities[i];
                    var cMeta = _contactMetaLookup[contactEntity];
                    var cSolver = _contactSolverLookup[contactEntity];

                    if (cMeta.IsActive == 0 ||
                        !cSolver.SimFlags.IsSet(ContactSimFlags.TouchingFlag))
                        continue;

                    var pair = _contactPairLookup[contactEntity];

                    int simA = Core.NullIndex;
                    int simB = Core.NullIndex;
                    FP invMassA = FP.Zero, invIA = FP.Zero;
                    FP invMassB = FP.Zero, invIB = FP.Zero;

                    if (slotToSim.TryGetValue(pair.BodySlotA, out int sA))
                    {
                        simA = sA;
                        invMassA = ctx.BodySims[sA].InvMass;
                        invIA = ctx.BodySims[sA].InvInertia;
                    }
                    if (slotToSim.TryGetValue(pair.BodySlotB, out int sB))
                    {
                        simB = sB;
                        invMassB = ctx.BodySims[sB].InvMass;
                        invIB = ctx.BodySims[sB].InvInertia;
                    }

                    ctx.ContactBodySimA[ci] = simA;
                    ctx.ContactBodySimB[ci] = simB;
                    ctx.ContactShapeSlotA[ci] = pair.ShapeSlotA;
                    ctx.ContactShapeSlotB[ci] = pair.ShapeSlotB;
                    ctx.ContactManifolds[ci] = _contactManifoldLookup[contactEntity].Manifold;
                    ctx.ContactFlags[ci] = cSolver.SimFlags;
                    ctx.ContactFriction[ci] = cSolver.Friction;
                    ctx.ContactRestitution[ci] = cSolver.Restitution;
                    ctx.ContactInvMassA[ci] = invMassA;
                    ctx.ContactInvIA[ci] = invIA;
                    ctx.ContactInvMassB[ci] = invMassB;
                    ctx.ContactInvIB[ci] = invIB;
                    ci++;
                }
            }

            slotToSim.Dispose();

            // 3. Fill step parameters
            ctx.Gravity = config.Gravity;
            ctx.Dt = dt;
            ctx.InvDt = invDt;
            ctx.H = h;
            ctx.InvH = invH;
            ctx.SubStepCount = subStepCount;
            ctx.MaxLinearVelocity = config.MaxLinearVelocity;
            ctx.RestitutionThreshold = config.RestitutionThreshold;
            ctx.EnableWarmStarting = config.EnableWarmStarting;

            ctx.ContactSoftness = Softness.MakeSoft(config.ContactHertz, config.ContactDampingRatio, h);
            ctx.StaticSoftness = Softness.MakeSoft((FP)2 * config.ContactHertz, config.ContactDampingRatio, h);

            // 4. Build constraints
            ConstraintBuilder.PrepareConstraints(ref ctx, ref _constraintGraph);

            // 5. Allocate SoA
            ctx.SoA = BodyStateSoA.Create(awakeCount, Allocator.TempJob);

            // 6. Schedule and complete the full pipeline
            var handle = PipelineScheduler.ScheduleFullStep(ref ctx, default);
            handle.Complete();

            // 7. Scatter body results back to ECS via ComponentLookup
            for (int k = 0; k < awakeCount; k++)
            {
                int slot = ctx.SimToSlot[k];
                var bodyEntity = bodyEntities[slot];
                var sim = ctx.BodySims[k];
                var st = ctx.BodyStates[k];

                _transformLookup[bodyEntity] = new FixedTransform2D { P = sim.Transform.P, Q = sim.Transform.Q };
                _centerLookup[bodyEntity] = new FixedCenterOfMass { Center = sim.Center };

                var dyn = _dynamicsLookup[bodyEntity];
                dyn.Force = sim.Force;
                dyn.Torque = sim.Torque;
                dyn.IsSpeedCapped = sim.IsSpeedCapped ? (byte)1 : (byte)0;
                dyn.IsFast = sim.IsFast ? (byte)1 : (byte)0;
                _dynamicsLookup[bodyEntity] = dyn;

                _velocityLookup[bodyEntity] = new FixedVelocity2D
                {
                    Linear = st.LinearVelocity,
                    Angular = st.AngularVelocity,
                    Flags = st.Flags
                };

                _deltaStateLookup[bodyEntity] = new FixedDeltaState
                {
                    DeltaPosition = st.DeltaPosition,
                    DeltaRotation = st.DeltaRotation
                };
            }

            // 8. Scatter manifold impulses back to contact entities via ComponentLookup
            if (activeContacts > 0)
            {
                int ci = 0;
                for (int i = 0; i < totalContacts; i++)
                {
                    var contactEntity = contactEntities[i];
                    var cMeta = _contactMetaLookup[contactEntity];
                    if (cMeta.IsActive == 0 ||
                        !_contactSolverLookup[contactEntity].SimFlags.IsSet(ContactSimFlags.TouchingFlag))
                        continue;

                    _contactManifoldLookup[contactEntity] = new ContactManifoldData { Manifold = ctx.ContactManifolds[ci] };
                    ci++;
                }
            }

            // 9. Dispose
            ctx.Dispose();
        }
    }
}
