using System;
using System.Diagnostics;
using Unity.Collections;
using Box2DSharp.Common;
using B2DTree = Box2DSharp.DynamicTree;

namespace FixedBox2DV3
{
    public struct WorldDef
    {
        public FVector2 Gravity;
        public FP RestitutionThreshold;
        public FP ContactPushoutVelocity;
        public FP HitEventThreshold;
        public FP ContactHertz;
        public FP ContactDampingRatio;
        public FP JointHertz;
        public FP JointDampingRatio;
        public FP MaximumLinearVelocity;
        public bool EnableSleep;
        public bool EnableContinuous;
        public int WorkerCount;

        public static WorldDef DefaultWorldDef()
        {
            WorldDef def = default;
            def.Gravity = new FVector2(FP.Zero, (FP)(-10));
            def.HitEventThreshold = FP.One * Core.LengthUnitsPerMeter;
            def.RestitutionThreshold = FP.One * Core.LengthUnitsPerMeter;
            def.ContactPushoutVelocity = (FP)3 * Core.LengthUnitsPerMeter;
            def.ContactHertz = (FP)30;
            def.ContactDampingRatio = (FP)10;
            def.JointHertz = (FP)60;
            def.JointDampingRatio = (FP)2;
            def.MaximumLinearVelocity = (FP)400 * Core.LengthUnitsPerMeter;
            def.EnableSleep = true;
            def.EnableContinuous = true;
            def.WorkerCount = 1;
            return def;
        }
    }

    public class World : IContactSolverWorld
    {
        FP IContactSolverWorld.ContactPushOutVelocity => ContactPushOutVelocity;
        FP IContactSolverWorld.RestitutionThreshold => RestitutionThreshold;
        bool IContactSolverWorld.EnableWarmStarting => EnableWarmStarting;

        #region Fields

        public static readonly World?[] Worlds = new World[Core.MaxWorlds];

        public BroadPhase BroadPhase = null!;
        public ConstraintGraph ConstraintGraph = null!;

        public IdPool BodyIdPool = null!;
        public B2Array<Body> BodyArray = null!;

        public IdPool SolverSetIdPool = null!;
        public B2Array<SolverSet> SolverSetArray = null!;

        public IdPool JointIdPool = null!;
        public B2Array<Joint> JointArray = null!;

        public IdPool ContactIdPool = null!;
        public B2Array<Contact> ContactArray = null!;

        public IdPool IslandIdPool = null!;
        public B2Array<Island> IslandArray = null!;

        public IdPool ShapeIdPool = null!;
        public IdPool ChainIdPool = null!;

        public B2Array<Shape> ShapeArray = null!;
        public B2Array<ChainShape> ChainArray = null!;

        public B2Array<BodyMoveEvent> BodyMoveEventArray = null!;
        public B2Array<SensorBeginTouchEvent> SensorBeginEventArray = null!;
        public B2Array<SensorEndTouchEvent> SensorEndEventArray = null!;
        public B2Array<ContactBeginTouchEvent> ContactBeginArray = null!;
        public B2Array<ContactEndTouchEvent> ContactEndArray = null!;
        public B2Array<ContactHitEvent> ContactHitArray = null!;

        public BitSet DebugBodySet = null!;
        public BitSet DebugJointSet = null!;
        public BitSet DebugContactSet = null!;

        public ulong StepIndex;
        public int SplitIslandId;

        public FVector2 Gravity;
        public FP HitEventThreshold;
        public FP RestitutionThreshold;
        public FP MaxLinearVelocity;
        public FP ContactPushOutVelocity;
        public FP ContactHertz;
        public FP ContactDampingRatio;
        public FP JointHertz;
        public FP JointDampingRatio;

        public ushort Revision;

        public PreSolveFcn? PreSolveFcn;
        public object? PreSolveContext;
        public CustomFilterFcn? CustomFilterFcn;
        public object? CustomFilterContext;

        public int WorkerCount;
        public FP InvH;

        public int ActiveTaskCount;
        public int TaskCount;

        public ushort WorldId;

        public bool EnableSleep;
        public bool Locked;
        public bool EnableWarmStarting;
        public bool EnableContinuous;
        public bool InUse;

        internal readonly StepContext CachedStepContext = new();

        internal NativeArray<BodySim> CachedNativeSims;
        internal NativeArray<BodyState> CachedNativeStates;
        internal NativeArray<byte> CachedSleeping;
        internal int CachedNativeCapacity;

        internal BodyStateSoA CachedSoA;
        internal int CachedSoACapacity;

        #endregion Fields

        #region World Lifecycle

        public static World GetWorldFromId(WorldId id)
        {
            Debug.Assert(id.Index1 >= 1 && id.Index1 <= Core.MaxWorlds);
            Worlds[id.Index1 - 1] ??= new World();
            var world = Worlds[id.Index1 - 1]!;
            Debug.Assert(id.Index1 == world.WorldId + 1);
            Debug.Assert(id.Revision == world.Revision);
            return world;
        }

        public static World GetWorld(int index)
        {
            Debug.Assert(index >= 0 && index < Core.MaxWorlds);
            Worlds[index] ??= new World();
            var world = Worlds[index]!;
            Debug.Assert(world.WorldId == index);
            return world;
        }

        public static WorldId CreateWorld(in WorldDef def)
        {
            Debug.Assert(Core.MaxWorlds < ushort.MaxValue, "MaxWorlds limit exceeded");

            var worldId = Core.NullIndex;
            for (var i = 0; i < Core.MaxWorlds; ++i)
            {
                var w = Worlds[i];
                if (w is { InUse: true })
                    continue;
                worldId = i;
                break;
            }

            if (worldId == Core.NullIndex)
                return FixedBox2DV3.WorldId.NullId;

            Contact.InitializeContactRegisters();

            ref var world = ref Worlds[worldId];
            var revision = world?.Revision ?? 0;

            world = new World();

            world.WorldId = (ushort)worldId;
            world.Revision = (ushort)revision;
            world.InUse = true;

            world.BroadPhase = new BroadPhase();
            world.ConstraintGraph = new ConstraintGraph(16);

            world.BodyIdPool = new IdPool();
            world.BodyArray = new B2Array<Body>(256);
            world.SolverSetArray = new B2Array<SolverSet>();
            world.SolverSetIdPool = new IdPool();

            var staticSet = new SolverSet();
            staticSet.SetIndex = world.SolverSetIdPool.AllocId();
            world.SolverSetArray.Push(staticSet);
            Debug.Assert(world.SolverSetArray[SolverSetType.StaticSet].SetIndex == SolverSetType.StaticSet);

            var disabledSet = new SolverSet();
            disabledSet.SetIndex = world.SolverSetIdPool.AllocId();
            world.SolverSetArray.Push(disabledSet);
            Debug.Assert(world.SolverSetArray[SolverSetType.DisabledSet].SetIndex == SolverSetType.DisabledSet);

            var awakeSet = new SolverSet();
            awakeSet.SetIndex = world.SolverSetIdPool.AllocId();
            world.SolverSetArray.Push(awakeSet);
            Debug.Assert(world.SolverSetArray[SolverSetType.AwakeSet].SetIndex == SolverSetType.AwakeSet);

            world.ShapeIdPool = new IdPool();
            world.ShapeArray = new B2Array<Shape>(256);

            world.ChainIdPool = new IdPool();
            world.ChainArray = new B2Array<ChainShape>(4);

            world.ContactIdPool = new IdPool();
            world.ContactArray = new B2Array<Contact>(256);
            for (int ci = 0; ci < world.ContactArray.Data.Length; ci++)
                if (world.ContactArray.Data[ci] == null)
                    world.ContactArray.Data[ci] = new Contact();

            world.JointIdPool = new IdPool();
            world.JointArray = new B2Array<Joint>(16);

            world.IslandIdPool = new IdPool();
            world.IslandArray = new B2Array<Island>(8);

            world.BodyMoveEventArray = new B2Array<BodyMoveEvent>(256);
            world.SensorBeginEventArray = new B2Array<SensorBeginTouchEvent>(64);
            world.SensorEndEventArray = new B2Array<SensorEndTouchEvent>(64);
            world.ContactBeginArray = new B2Array<ContactBeginTouchEvent>(64);
            world.ContactEndArray = new B2Array<ContactEndTouchEvent>(64);
            world.ContactHitArray = new B2Array<ContactHitEvent>(64);

            world.StepIndex = 0;
            world.SplitIslandId = Core.NullIndex;
            world.ActiveTaskCount = 0;
            world.TaskCount = 0;
            world.Gravity = def.Gravity;
            world.HitEventThreshold = def.HitEventThreshold;
            world.RestitutionThreshold = def.RestitutionThreshold;
            world.MaxLinearVelocity = def.MaximumLinearVelocity;
            world.ContactPushOutVelocity = def.ContactPushoutVelocity;
            world.ContactHertz = def.ContactHertz;
            world.ContactDampingRatio = def.ContactDampingRatio;
            world.JointHertz = def.JointHertz;
            world.JointDampingRatio = def.JointDampingRatio;
            world.EnableSleep = def.EnableSleep;
            world.Locked = false;
            world.EnableWarmStarting = true;
            world.EnableContinuous = def.EnableContinuous;

            world.WorkerCount = Math.Min(def.WorkerCount, Core.MaxWorkers);

            world.DebugBodySet = new BitSet(256);
            world.DebugJointSet = new BitSet(256);
            world.DebugContactSet = new BitSet(256);

            PreWarmPools();

            return new WorldId((ushort)(worldId + 1), world.Revision);
        }

        /// <summary>
        /// Pre-warm object pools to avoid GC allocations during runtime.
        /// Called automatically by CreateWorld.
        /// </summary>
        public static void PreWarmPools(int expectedContacts = 512)
        {
            var contacts = new Contact[expectedContacts];
            for (int i = 0; i < expectedContacts; i++)
                contacts[i] = Contact.Rent();
            for (int i = 0; i < expectedContacts; i++)
                Contact.Return(contacts[i]);

            int constraintCount = expectedContacts / 4;
            var constraints = new ContactConstraint[constraintCount];
            for (int i = 0; i < constraintCount; i++)
                constraints[i] = Solver.RentConstraint();
            for (int i = 0; i < constraintCount; i++)
                Solver.ReturnConstraint(constraints[i]);
        }

        public static void DestroyWorld(WorldId worldId)
        {
            var world = GetWorldFromId(worldId);

            world.DebugBodySet = null!;
            world.DebugJointSet = null!;
            world.DebugContactSet = null!;

            world.BodyMoveEventArray.Dispose();
            world.SensorBeginEventArray.Dispose();
            world.SensorEndEventArray.Dispose();
            world.ContactBeginArray.Dispose();
            world.ContactEndArray.Dispose();
            world.ContactHitArray.Dispose();

            int chainCapacity = world.ChainArray.Count;
            for (var i = 0; i < chainCapacity; ++i)
            {
                ref var chain = ref world.ChainArray[i];
                if (chain.Id != Core.NullIndex)
                    chain.ShapeIndices = null!;
            }

            world.BodyArray.Dispose();
            world.ShapeArray.Dispose();
            world.ChainArray.Dispose();
            world.ContactArray.Dispose();
            world.JointArray.Dispose();
            world.IslandArray.Dispose();

            var setCapacity = world.SolverSetArray.Count;
            for (var i = 0; i < setCapacity; ++i)
            {
                var set = world.SolverSetArray[i];
                if (set.SetIndex != Core.NullIndex)
                    SolverSet.DestroySolverSet(world, i);
            }

            world.SolverSetArray.Dispose();

            if (world.CachedNativeSims.IsCreated) world.CachedNativeSims.Dispose();
            if (world.CachedNativeStates.IsCreated) world.CachedNativeStates.Dispose();
            if (world.CachedSleeping.IsCreated) world.CachedSleeping.Dispose();
            world.CachedNativeCapacity = 0;

            world.CachedSoA.Dispose();
            world.CachedSoACapacity = 0;

            world.ConstraintGraph.DestroyGraph();
            world.BroadPhase.DestroyBroadPhase();

            world.BodyIdPool.DestroyIdPool();
            world.ShapeIdPool.DestroyIdPool();
            world.ChainIdPool.DestroyIdPool();
            world.ContactIdPool.DestroyIdPool();
            world.JointIdPool.DestroyIdPool();
            world.IslandIdPool.DestroyIdPool();
            world.SolverSetIdPool.DestroyIdPool();

            var revision = world.Revision;
            world = new World();
            world.WorldId = unchecked((ushort)Core.NullIndex);
            world.Revision = (ushort)(revision + 1);
            Worlds[worldId.Index1 - 1] = world;
        }

        #endregion World Lifecycle

        #region Step

        /// <summary>
        /// Enable to log per-phase GC allocation counts on the first N frames.
        /// Set to 0 to disable. Logs to UnityEngine.Debug.Log.
        /// </summary>
        public static int GCDiagnosticFrames = 0;

        public static void Step(WorldId worldId, FP timeStep, int subStepCount)
        {
            var world = GetWorldFromId(worldId);
            Debug.Assert(world.Locked == false);
            if (world.Locked)
                return;

            bool gcDiag = GCDiagnosticFrames > 0;
            long gcBefore = 0, gcAfter;
            if (gcDiag) gcBefore = GC.GetTotalMemory(false);

            world.BodyMoveEventArray.Clear();
            world.SensorBeginEventArray.Clear();
            world.SensorEndEventArray.Clear();
            world.ContactBeginArray.Clear();
            world.ContactEndArray.Clear();
            world.ContactHitArray.Clear();

            if (timeStep == FP.Zero)
                return;

            world.Locked = true;
            world.ActiveTaskCount = 0;
            world.TaskCount = 0;

            long gc0 = gcDiag ? GC.GetTotalMemory(false) : 0;
            SyncShapeAABBs(world);
            long gc1 = gcDiag ? GC.GetTotalMemory(false) : 0;

            BroadPhase.UpdateBroadPhasePairs(world);
            long gc2 = gcDiag ? GC.GetTotalMemory(false) : 0;

            var context = world.CachedStepContext;
            context.World = world;
            context.Dt = timeStep;
            context.SubStepCount = Math.Max(1, subStepCount);

            if (timeStep > FP.Zero)
            {
                context.InvDt = FP.One / timeStep;
                context.H = timeStep / context.SubStepCount;
                context.InvH = context.SubStepCount * context.InvDt;
            }
            else
            {
                context.InvDt = FP.Zero;
                context.H = FP.Zero;
                context.InvH = FP.Zero;
            }

            world.InvH = context.InvH;

            FP contactHertz = FMath.Min(world.ContactHertz, (FP)0.25m * context.InvH);
            FP jointHertz = FMath.Min(world.JointHertz, (FP)0.125m * context.InvH);

            context.ContactSoftness = Softness.MakeSoft(contactHertz, world.ContactDampingRatio, context.H);
            context.StaticSoftness = Softness.MakeSoft((FP)2 * contactHertz, world.ContactDampingRatio, context.H);
            context.JointSoftness = Softness.MakeSoft(jointHertz, world.JointDampingRatio, context.H);

            context.RestitutionThreshold = world.RestitutionThreshold;
            context.MaxLinearVelocity = world.MaxLinearVelocity;
            context.EnableWarmStarting = world.EnableWarmStarting;

            Collide(context);
            long gc3 = gcDiag ? GC.GetTotalMemory(false) : 0;

            if (context.Dt > FP.Zero)
            {
                Solver.Solve(context, Allocator.TempJob);
            }
            long gc4 = gcDiag ? GC.GetTotalMemory(false) : 0;

            if (world.EnableSleep)
                UpdateSleepStates(world, timeStep);

            PopulateBodyMoveEvents(world);

            world.Locked = false;

            if (gcDiag)
            {
                gcAfter = GC.GetTotalMemory(false);
                long total = gcAfter - gcBefore;
                if (total > 0)
                {
                    UnityEngine.Debug.Log(
                        $"[PhysGC] Step#{world.StepIndex} total={total}B | " +
                        $"SyncAABB={gc1 - gc0}B BroadPhase={gc2 - gc1}B " +
                        $"Collide={gc3 - gc2}B Solve={gc4 - gc3}B " +
                        $"Events={gcAfter - gc4}B " +
                        $"contacts={world.SolverSetArray[SolverSetType.AwakeSet].Contacts.Count}");
                }
                GCDiagnosticFrames--;
            }
        }

        private static void SyncShapeAABBs(World world)
        {
            var bp = world.BroadPhase;
            var awakeSet = world.SolverSetArray[SolverSetType.AwakeSet];
            int bodyCount = awakeSet.Sims.Count;
            FP aabbMargin = Core.AabbMargin;

            for (int i = 0; i < bodyCount; i++)
            {
                ref var sim = ref awakeSet.Sims.Data[i];
                if (sim.BodyId == Core.NullIndex) continue;

                ref var body = ref world.BodyArray[sim.BodyId];
                if (body.IsSleeping) continue;

                int shapeId = body.HeadShapeId;

                while (shapeId != Core.NullIndex)
                {
                    ref var shape = ref world.ShapeArray[shapeId];
                    AABB aabb = shape.ComputeShapeAABB(sim.Transform);
                    shape.AABB = aabb;

                    bool outsideFat = aabb.LowerBound.X < shape.FatAABB.LowerBound.X ||
                                      aabb.LowerBound.Y < shape.FatAABB.LowerBound.Y ||
                                      aabb.UpperBound.X > shape.FatAABB.UpperBound.X ||
                                      aabb.UpperBound.Y > shape.FatAABB.UpperBound.Y;

                    if (outsideFat)
                    {
                        shape.FatAABB = new AABB(
                            new FVector2(aabb.LowerBound.X - aabbMargin, aabb.LowerBound.Y - aabbMargin),
                            new FVector2(aabb.UpperBound.X + aabbMargin, aabb.UpperBound.Y + aabbMargin));
                        bp.MoveProxy(shape.ProxyKey, shape.FatAABB);
                    }

                    shapeId = shape.NextShapeId;
                }
            }
        }

        private static void Collide(StepContext context)
        {
            var world = context.World;
            var awakeSet = world.SolverSetArray[SolverSetType.AwakeSet];
            int contactCount = awakeSet.Contacts.Count;

            for (int i = contactCount - 1; i >= 0; --i)
            {
                var contactSim = awakeSet.Contacts.Data[i];
                if (contactSim == null || contactSim.ContactId == Core.NullIndex)
                    continue;

                int shapeIdA = contactSim.ShapeIdA;
                int shapeIdB = contactSim.ShapeIdB;

                if (shapeIdA < 0 || shapeIdA >= world.ShapeArray.Count ||
                    shapeIdB < 0 || shapeIdB >= world.ShapeArray.Count)
                    continue;

                var shapeA = world.ShapeArray[shapeIdA];
                var shapeB = world.ShapeArray[shapeIdB];

                if (shapeA.Id == Core.NullIndex || shapeB.Id == Core.NullIndex)
                {
                    contactSim.SimFlags |= ContactSimFlags.Disjoint;
                    continue;
                }

                int bodyIdA = contactSim.BodyIdA;
                int bodyIdB = contactSim.BodyIdB;
                bool validA = bodyIdA >= 0 && bodyIdA < world.BodyArray.Count;
                bool validB = bodyIdB >= 0 && bodyIdB < world.BodyArray.Count;

                if (validA && validB)
                {
                    bool sleepA = world.BodyArray[bodyIdA].IsSleeping;
                    bool sleepB = world.BodyArray[bodyIdB].IsSleeping;
                    if (sleepA && sleepB) continue;
                    if (sleepA && !sleepB) Body.WakeBody(world, world.BodyArray[bodyIdA]);
                    else if (sleepB && !sleepA) Body.WakeBody(world, world.BodyArray[bodyIdB]);
                }

                if (!AABB.Overlaps(shapeA.FatAABB, shapeB.FatAABB))
                {
                    contactSim.SimFlags |= ContactSimFlags.Disjoint;
                }
            }

            PhysicsParallel.Collide(world, awakeSet.Contacts.Data, contactCount);

            ProcessContactStateChanges(world);
            CompactContactArray(world);
            PrepareStepContext(world, context);
        }

        private static void ProcessContactStateChanges(World world)
        {
            var awakeSet = world.SolverSetArray[SolverSetType.AwakeSet];
            int contactCount = awakeSet.Contacts.Count;

            for (int i = contactCount - 1; i >= 0; --i)
            {
                var contactSim = awakeSet.Contacts.Data[i];
                if (contactSim == null || contactSim.ContactId == Core.NullIndex)
                    continue;

                var contact = world.ContactArray[contactSim.ContactId];

                bool disjoint = contactSim.SimFlags.IsSet(ContactSimFlags.Disjoint);
                bool startedTouching = contactSim.SimFlags.IsSet(ContactSimFlags.StartedTouching);
                bool stoppedTouching = contactSim.SimFlags.IsSet(ContactSimFlags.StoppedTouching);

                contactSim.SimFlags &= ~(ContactSimFlags.Disjoint | ContactSimFlags.StartedTouching | ContactSimFlags.StoppedTouching);

                if (disjoint)
                {
                    if (contact.ContactId != Core.NullIndex &&
                        contact.Flags.IsSet(ContactFlags.ContactEnableContactEvents))
                    {
                        int sA = contact.ShapeIdA, sB = contact.ShapeIdB;
                        if (sA >= 0 && sA < world.ShapeArray.Count &&
                            sB >= 0 && sB < world.ShapeArray.Count &&
                            world.ShapeArray[sA].Id != Core.NullIndex &&
                            world.ShapeArray[sB].Id != Core.NullIndex)
                        {
                            var idA = new ShapeId(sA + 1, world.WorldId, world.ShapeArray[sA].Revision);
                            var idB = new ShapeId(sB + 1, world.WorldId, world.ShapeArray[sB].Revision);
                            world.ContactEndArray.Push(new ContactEndTouchEvent(idA, idB));
                        }
                    }
                    Contact.DestroyContact(world, contactSim.ContactId, true);
                    contactSim.ContactId = Core.NullIndex;
                    continue;
                }

                if (startedTouching)
                {
                    bool isSensor = contact.Flags.IsSet(ContactFlags.ContactSensorFlag);
                    if (isSensor)
                    {
                        if (contact.Flags.IsSet(ContactFlags.ContactEnableSensorEvents))
                        {
                            EmitSensorBeginEvent(world, contact);
                        }
                        contact.Flags |= ContactFlags.ContactSensorTouchingFlag;
                    }
                    else
                    {
                        if (contact.Flags.IsSet(ContactFlags.ContactEnableContactEvents))
                        {
                            var idA = new ShapeId(contact.ShapeIdA + 1, world.WorldId, world.ShapeArray[contact.ShapeIdA].Revision);
                            var idB = new ShapeId(contact.ShapeIdB + 1, world.WorldId, world.ShapeArray[contact.ShapeIdB].Revision);
                            world.ContactBeginArray.Push(new ContactBeginTouchEvent(idA, idB));
                        }
                        contact.Flags |= ContactFlags.ContactTouchingFlag;

                        // TODO: Link to island, add to constraint graph color
                    }
                }

                if (stoppedTouching)
                {
                    bool isSensor = contact.Flags.IsSet(ContactFlags.ContactSensorFlag);
                    if (isSensor)
                    {
                        if (contact.Flags.IsSet(ContactFlags.ContactEnableSensorEvents))
                        {
                            EmitSensorEndEvent(world, contact);
                        }
                        contact.Flags &= ~ContactFlags.ContactSensorTouchingFlag;
                    }
                    else
                    {
                        if (contact.Flags.IsSet(ContactFlags.ContactEnableContactEvents))
                        {
                            var idA = new ShapeId(contact.ShapeIdA + 1, world.WorldId, world.ShapeArray[contact.ShapeIdA].Revision);
                            var idB = new ShapeId(contact.ShapeIdB + 1, world.WorldId, world.ShapeArray[contact.ShapeIdB].Revision);
                            world.ContactEndArray.Push(new ContactEndTouchEvent(idA, idB));
                        }
                        contact.Flags &= ~ContactFlags.ContactTouchingFlag;

                        // TODO: Unlink from island, remove from constraint graph color
                    }
                }
            }
        }

        private static void CompactContactArray(World world)
        {
            var awakeSet = world.SolverSetArray[SolverSetType.AwakeSet];
            var contacts = awakeSet.Contacts;

            int write = 0;
            for (int read = 0; read < contacts.Count; read++)
            {
                var cs = contacts.Data[read];
                if (cs == null || cs.ContactId == Core.NullIndex)
                    continue;

                if (write != read)
                {
                    var dead = contacts.Data[write];
                    contacts.Data[write] = cs;
                    contacts.Data[read] = dead;

                    var contact = world.ContactArray[cs.ContactId];
                    contact.LocalIndex = write;
                }
                write++;
            }
            contacts.Count = write;
        }

        private static void EmitSensorBeginEvent(World world, Contact contact)
        {
            var shapeA = world.ShapeArray[contact.ShapeIdA];
            var shapeB = world.ShapeArray[contact.ShapeIdB];
            var idA = new ShapeId(contact.ShapeIdA + 1, world.WorldId, shapeA.Revision);
            var idB = new ShapeId(contact.ShapeIdB + 1, world.WorldId, shapeB.Revision);

            if (shapeA.IsSensor)
                world.SensorBeginEventArray.Push(new SensorBeginTouchEvent(idA, idB));
            if (shapeB.IsSensor)
                world.SensorBeginEventArray.Push(new SensorBeginTouchEvent(idB, idA));
        }

        private static void EmitSensorEndEvent(World world, Contact contact)
        {
            var shapeA = world.ShapeArray[contact.ShapeIdA];
            var shapeB = world.ShapeArray[contact.ShapeIdB];
            var idA = new ShapeId(contact.ShapeIdA + 1, world.WorldId, shapeA.Revision);
            var idB = new ShapeId(contact.ShapeIdB + 1, world.WorldId, shapeB.Revision);

            if (shapeA.IsSensor)
                world.SensorEndEventArray.Push(new SensorEndTouchEvent(idA, idB));
            if (shapeB.IsSensor)
                world.SensorEndEventArray.Push(new SensorEndTouchEvent(idB, idA));
        }

        private static void PopulateBodyMoveEvents(World world)
        {
            var awakeSet = world.SolverSetArray[SolverSetType.AwakeSet];
            int bodyCount = awakeSet.Sims.Count;

            for (int i = 0; i < bodyCount; ++i)
            {
                var sim = awakeSet.Sims.Data[i];
                if (sim.BodyId == Core.NullIndex)
                    continue;

                var body = world.BodyArray[sim.BodyId];
                body.BodyMoveIndex = world.BodyMoveEventArray.Count;

                world.BodyMoveEventArray.Push(new BodyMoveEvent
                {
                    Transform = sim.Transform,
                    BodyId = new BodyId(sim.BodyId + 1, world.WorldId, body.Revision),
                    UserData = body.UserData,
                    FellAsleep = false
                });
            }
        }

        private static void UpdateSleepStates(World world, FP dt)
        {
            var awakeSet = world.SolverSetArray[SolverSetType.AwakeSet];
            int bodyCount = awakeSet.Sims.Count;

            for (int i = 0; i < bodyCount; i++)
            {
                ref var sim = ref awakeSet.Sims.Data[i];
                if (sim.BodyId == Core.NullIndex) continue;

                ref var body = ref world.BodyArray[sim.BodyId];
                if (!body.EnableSleep) continue;
                if (body.Type == BodyType.StaticBody) continue;

                ref var state = ref awakeSet.States.Data[i];
                FP speedSq = B2Math.Dot(state.LinearVelocity, state.LinearVelocity)
                           + state.AngularVelocity * state.AngularVelocity;
                FP thresholdSq = body.SleepThreshold * body.SleepThreshold;

                if (speedSq > thresholdSq)
                {
                    body.SleepTime = FP.Zero;
                    if (body.IsSleeping)
                        Body.WakeBody(world, body);
                }
                else
                {
                    body.SleepTime += dt;
                    if (!body.IsSleeping && body.SleepTime >= Core.TimeToSleep)
                    {
                        body.IsSleeping = true;
                        state.LinearVelocity = FVector2.Zero;
                        state.AngularVelocity = FP.Zero;
                    }
                }
            }
        }

        internal static void CollideContactAt(World world, ContactSim contactSim)
        {
            if (contactSim == null || contactSim.ContactId == Core.NullIndex)
                return;
            if (contactSim.SimFlags.IsSet(ContactSimFlags.Disjoint))
                return;

            int shapeIdA = contactSim.ShapeIdA;
            int shapeIdB = contactSim.ShapeIdB;
            if (shapeIdA < 0 || shapeIdA >= world.ShapeArray.Count ||
                shapeIdB < 0 || shapeIdB >= world.ShapeArray.Count)
                return;

            var shapeA = world.ShapeArray[shapeIdA];
            var shapeB = world.ShapeArray[shapeIdB];
            if (shapeA.Id == Core.NullIndex || shapeB.Id == Core.NullIndex)
                return;

            var bodyA = Body.GetBody(world, contactSim.BodyIdA);
            var bodyB = Body.GetBody(world, contactSim.BodyIdB);

            if (bodyA.SetIndex == Core.NullIndex || bodyB.SetIndex == Core.NullIndex)
            {
                contactSim.SimFlags |= ContactSimFlags.Disjoint;
                return;
            }

            var xfA = Body.GetBodyTransformQuick(world, bodyA);
            var xfB = Body.GetBodyTransformQuick(world, bodyB);

            Contact.UpdateContact(world, contactSim, shapeA, xfA, FVector2.Zero, shapeB, xfB, FVector2.Zero);
        }

        private static void PrepareStepContext(World world, StepContext context)
        {
            var awakeSet = world.SolverSetArray[SolverSetType.AwakeSet];
            context.Sims = awakeSet.Sims;
            context.States = awakeSet.States;
            context.Graph = world.ConstraintGraph;
            context.Gravity = world.Gravity;
        }

        #endregion Step

        #region Body Lifecycle

        public static BodyId CreateBody(WorldId worldId, in BodyDef def)
        {
            var world = GetWorldFromId(worldId);
            Debug.Assert(world.Locked == false);
            if (world.Locked)
                return BodyId.NullId;

            int bodyId = world.BodyIdPool.AllocId();
            if (bodyId == world.BodyArray.Count)
                world.BodyArray.Push(new Body());

            ref var body = ref world.BodyArray[bodyId];
            body.Id = bodyId;
            body.Revision = (ushort)(body.Revision + 1);
            body.SetIndex = Core.NullIndex;
            body.LocalIndex = Core.NullIndex;
            body.Type = def.Type;
            body.UserData = def.UserData;
            body.EnableSleep = def.EnableSleep;
            body.FixedRotation = def.FixedRotation;
            body.AutomaticMass = def.AutomaticMass;
            body.SleepThreshold = def.SleepThreshold;
            body.HeadContactKey = Core.NullIndex;
            body.ContactCount = 0;
            body.HeadShapeId = Core.NullIndex;
            body.ShapeCount = 0;
            body.HeadChainId = Core.NullIndex;
            body.HeadJointKey = Core.NullIndex;
            body.JointCount = 0;
            body.IslandId = Core.NullIndex;
            body.IslandPrev = Core.NullIndex;
            body.IslandNext = Core.NullIndex;

            SolverSet.AddBodyToSet(world, bodyId, def);

            return new BodyId(bodyId + 1, world.WorldId, body.Revision);
        }

        public static void DestroyBody(WorldId worldId, BodyId id)
        {
            var world = GetWorldFromId(worldId);
            Debug.Assert(world.Locked == false);
            if (world.Locked)
                return;

            int bodyId = id.Index1 - 1;
            if (bodyId < 0 || bodyId >= world.BodyArray.Count)
                return;

            var body = world.BodyArray[bodyId];
            if (body.SetIndex == Core.NullIndex)
                return;
            if (body.Revision != id.Revision)
                return;

            SolverSet.RemoveBodyFromSet(world, bodyId);
            world.BodyIdPool.FreeId(bodyId);
        }

        #endregion Body Lifecycle

        #region Shape Lifecycle

        public static ShapeId CreateShape(WorldId worldId, BodyId bodyId, in ShapeDef def)
        {
            var world = GetWorldFromId(worldId);
            Debug.Assert(world.Locked == false);
            if (world.Locked)
                return ShapeId.NullId;

            int bid = bodyId.Index1 - 1;
            world.BodyArray.CheckIndex(bid);
            var body = world.BodyArray[bid];
            if (body.Revision != bodyId.Revision)
                return ShapeId.NullId;

            int shapeId = world.ShapeIdPool.AllocId();
            if (shapeId == world.ShapeArray.Count)
                world.ShapeArray.Push(new Shape());

            ref var shape = ref world.ShapeArray[shapeId];
            Shape.CreateShape(world, ref shape, shapeId, bid, def);

            return new ShapeId(shapeId + 1, world.WorldId, shape.Revision);
        }

        public static void DestroyShape(WorldId worldId, ShapeId id)
        {
            var world = GetWorldFromId(worldId);
            Debug.Assert(world.Locked == false);
            if (world.Locked)
                return;

            int shapeId = id.Index1 - 1;
            if (shapeId < 0 || shapeId >= world.ShapeArray.Count)
                return;

            var shape = world.ShapeArray[shapeId];
            if (shape.Id == Core.NullIndex)
                return;

            Shape.DestroyShape(world, ref shape);
            world.ShapeIdPool.FreeId(shapeId);
        }

        public static ShapeId CreatePolygonShape(WorldId worldId, BodyId bodyId, in ShapeDef def, in Polygon polygon)
        {
            var world = GetWorldFromId(worldId);
            Debug.Assert(world.Locked == false);
            if (world.Locked)
                return ShapeId.NullId;

            int bid = bodyId.Index1 - 1;
            world.BodyArray.CheckIndex(bid);
            var body = world.BodyArray[bid];
            if (body.Revision != bodyId.Revision)
                return ShapeId.NullId;

            int shapeId = world.ShapeIdPool.AllocId();
            if (shapeId == world.ShapeArray.Count)
                world.ShapeArray.Push(new Shape());

            ref var shape = ref world.ShapeArray[shapeId];
            Shape.CreatePolygonShape(world, ref shape, shapeId, bid, def, polygon);

            return new ShapeId(shapeId + 1, world.WorldId, shape.Revision);
        }

        public static ShapeId CreateCircleShape(WorldId worldId, BodyId bodyId, in ShapeDef def, in Circle circle)
        {
            var world = GetWorldFromId(worldId);
            Debug.Assert(world.Locked == false);
            if (world.Locked)
                return ShapeId.NullId;

            int bid = bodyId.Index1 - 1;
            world.BodyArray.CheckIndex(bid);
            var body = world.BodyArray[bid];
            if (body.Revision != bodyId.Revision)
                return ShapeId.NullId;

            int shapeId = world.ShapeIdPool.AllocId();
            if (shapeId == world.ShapeArray.Count)
                world.ShapeArray.Push(new Shape());

            ref var shape = ref world.ShapeArray[shapeId];
            Shape.CreateCircleShape(world, ref shape, shapeId, bid, def, circle);

            return new ShapeId(shapeId + 1, world.WorldId, shape.Revision);
        }

        #endregion Shape Lifecycle

        #region Joint Lifecycle

        public static JointId CreateJoint(WorldId worldId, in JointDef def)
        {
            var world = GetWorldFromId(worldId);
            Debug.Assert(world.Locked == false);
            if (world.Locked)
                return JointId.NullId;

            int jointId = world.JointIdPool.AllocId();
            if (jointId == world.JointArray.Count)
                world.JointArray.Push(new Joint());

            ref var joint = ref world.JointArray[jointId];
            Joint.CreateJoint(world, ref joint, jointId, def);

            return new JointId(jointId + 1, world.WorldId, joint.Revision);
        }

        public static void DestroyJoint(WorldId worldId, JointId id)
        {
            var world = GetWorldFromId(worldId);
            Debug.Assert(world.Locked == false);
            if (world.Locked)
                return;

            int jointId = id.Index1 - 1;
            if (jointId < 0 || jointId >= world.JointArray.Count)
                return;

            var joint = world.JointArray[jointId];
            if (joint.JointId == Core.NullIndex)
                return;

            Joint.DestroyJoint(world, ref joint);
            world.JointIdPool.FreeId(jointId);
        }

        #endregion Joint Lifecycle

        #region Query Functions

        public static void OverlapAABB(WorldId worldId, in AABB aabb, in QueryFilter filter, OverlapResultFcn fcn, object context)
        {
            var world = GetWorldFromId(worldId);
            Debug.Assert(world.Locked == false);
            if (world.Locked)
                return;

            Debug.Assert(aabb.IsValid);

            var worldContext = new WorldQueryContext(world, fcn, filter, context);

            for (int i = 0; i < Core.BodyTypeCount; ++i)
            {
                world.BroadPhase.Trees[i].Query(aabb, filter.MaskBits, TreeQueryCallback, worldContext);
            }
        }

        public static RayResult CastRayClosest(WorldId worldId, FVector2 origin, FVector2 translation, QueryFilter filter)
        {
            var world = GetWorldFromId(worldId);
            Debug.Assert(world.Locked == false);
            if (world.Locked)
                return default;

            var fpInput = new Box2DSharp.RayCastInput(origin, translation, FP.One);
            var worldContext = new WorldRayCastContext(world, RayCastClosestFcn, filter, FP.One, null!);

            for (int i = 0; i < Core.BodyTypeCount; ++i)
            {
                world.BroadPhase.Trees[i].RayCast(ref fpInput, filter.MaskBits, RayCastCallback, worldContext);
                if (worldContext.Fraction == FP.Zero)
                    return worldContext.ClosestResult;
                fpInput.MaxFraction = worldContext.Fraction;
            }

            return worldContext.ClosestResult;
        }

        public static void CastRay(WorldId worldId, FVector2 origin, FVector2 translation, QueryFilter filter, CastResultFcn fcn, object context)
        {
            var world = GetWorldFromId(worldId);
            Debug.Assert(world.Locked == false);
            if (world.Locked)
                return;

            var fpInput = new Box2DSharp.RayCastInput(origin, translation, FP.One);
            var worldContext = new WorldRayCastContext(world, fcn, filter, FP.One, context);

            for (int i = 0; i < Core.BodyTypeCount; ++i)
            {
                world.BroadPhase.Trees[i].RayCast(ref fpInput, filter.MaskBits, RayCastCallback, worldContext);
                if (worldContext.Fraction == FP.Zero)
                    return;
                fpInput.MaxFraction = worldContext.Fraction;
            }
        }

        private static readonly CastResultFcn RayCastClosestFcn = (shapeId, point, normal, fraction, context) => fraction;

        private static bool TreeQueryCallback(int proxyId, int shapeId, object ctx)
        {
            var worldContext = (WorldQueryContext)ctx;
            var world = worldContext.World;
            world.ShapeArray.CheckId(shapeId);
            var shape = world.ShapeArray[shapeId];
            var shapeFilter = shape.Filter;
            var queryFilter = worldContext.Filter;

            if ((shapeFilter.CategoryBits & queryFilter.MaskBits) == 0 || (shapeFilter.MaskBits & queryFilter.CategoryBits) == 0)
                return true;

            var id = new ShapeId(shapeId + 1, world.WorldId, shape.Revision);
            return worldContext.Fcn(id, worldContext.UserContext);
        }

        private static FP RayCastCallback(ref Box2DSharp.RayCastInput input, int proxyId, int shapeId, object ctx)
        {
            var worldContext = (WorldRayCastContext)ctx;
            var world = worldContext.World;
            world.ShapeArray.CheckId(shapeId);
            var shape = world.ShapeArray[shapeId];
            var shapeFilter = shape.Filter;
            var queryFilter = worldContext.Filter;

            if ((shapeFilter.CategoryBits & queryFilter.MaskBits) == 0 || (shapeFilter.MaskBits & queryFilter.CategoryBits) == 0)
                return input.MaxFraction;

            var body = Body.GetBody(world, shape.BodyId);
            var transform = Body.GetBodyTransformQuick(world, body);

            var localInput = new RayCastInput
            {
                Origin = input.Origin,
                Translation = input.Translation,
                MaxFraction = input.MaxFraction
            };
            var output = Shape.RayCastShape(localInput, shape, transform);

            if (output.Hit)
            {
                var id = new ShapeId(shapeId + 1, world.WorldId, shape.Revision);
                FP fraction = worldContext.Fcn(id, output.Point, output.Normal, output.Fraction, worldContext.UserContext);
                worldContext.Fraction = fraction;
                worldContext.ClosestResult = new RayResult
                {
                    ShapeId = id,
                    Point = output.Point,
                    Normal = output.Normal,
                    Fraction = output.Fraction,
                    Hit = true
                };
                return fraction;
            }

            return input.MaxFraction;
        }

        #endregion Query Functions

        #region Helpers

        public Shape GetShape(ShapeId shapeId)
        {
            int id = shapeId.Index1 - 1;
            ShapeArray.CheckIdAndRevision(id, shapeId.Revision);
            return ShapeArray[id];
        }

        public ref ChainShape GetChainShape(ChainId chainId)
        {
            int id = chainId.Index1 - 1;
            ChainArray.CheckIdAndRevision(id, chainId.Revision);
            return ref ChainArray[id];
        }

        public static bool World_IsValid(WorldId id)
        {
            if (id.Index1 < 1 || Core.MaxWorlds < id.Index1)
                return false;
            var world = Worlds[id.Index1 - 1];
            if (world == null || world.WorldId != id.Index1 - 1)
                return false;
            return id.Revision == world.Revision;
        }

        public static void SetGravity(WorldId worldId, FVector2 gravity)
        {
            var world = GetWorldFromId(worldId);
            world.Gravity = gravity;
        }

        public static FVector2 GetGravity(WorldId worldId)
        {
            var world = GetWorldFromId(worldId);
            return world.Gravity;
        }

        public static Transform GetBodyTransform(WorldId worldId, BodyId bodyId)
        {
            var world = GetWorldFromId(worldId);
            int id = bodyId.Index1 - 1;
            var body = world.BodyArray[id];
            return Body.GetBodyTransformQuick(world, body);
        }

        public static FVector2 GetBodyLinearVelocity(WorldId worldId, BodyId bodyId)
        {
            var world = GetWorldFromId(worldId);
            int id = bodyId.Index1 - 1;
            ref var body = ref world.BodyArray[id];
            if (body.SetIndex == Core.NullIndex) return FVector2.Zero;
            var set = world.SolverSetArray[body.SetIndex];
            return set.States.Data[body.LocalIndex].LinearVelocity;
        }

        public static void SetBodyLinearVelocity(WorldId worldId, BodyId bodyId, FVector2 velocity)
        {
            var world = GetWorldFromId(worldId);
            int id = bodyId.Index1 - 1;
            ref var body = ref world.BodyArray[id];
            if (body.SetIndex == Core.NullIndex) return;
            Body.WakeBody(world, body);
            var set = world.SolverSetArray[body.SetIndex];
            set.States.Data[body.LocalIndex].LinearVelocity = velocity;
        }

        public static void ApplyForceToCenter(WorldId worldId, BodyId bodyId, FVector2 force)
        {
            var world = GetWorldFromId(worldId);
            int id = bodyId.Index1 - 1;
            ref var body = ref world.BodyArray[id];
            if (body.SetIndex == Core.NullIndex || body.Type != BodyType.DynamicBody) return;
            Body.WakeBody(world, body);
            var set = world.SolverSetArray[body.SetIndex];
            ref var sim = ref set.Sims.Data[body.LocalIndex];
            sim.Force = B2Math.Add(sim.Force, force);
        }

        public static void ApplyLinearImpulseToCenter(WorldId worldId, BodyId bodyId, FVector2 impulse)
        {
            var world = GetWorldFromId(worldId);
            int id = bodyId.Index1 - 1;
            ref var body = ref world.BodyArray[id];
            if (body.SetIndex == Core.NullIndex || body.Type != BodyType.DynamicBody) return;
            Body.WakeBody(world, body);
            var set = world.SolverSetArray[body.SetIndex];
            ref var sim = ref set.Sims.Data[body.LocalIndex];
            ref var state = ref set.States.Data[body.LocalIndex];
            state.LinearVelocity = B2Math.MulAdd(state.LinearVelocity, sim.InvMass, impulse);
        }

        public static void ApplyTorque(WorldId worldId, BodyId bodyId, FP torque)
        {
            var world = GetWorldFromId(worldId);
            int id = bodyId.Index1 - 1;
            ref var body = ref world.BodyArray[id];
            if (body.SetIndex == Core.NullIndex || body.Type != BodyType.DynamicBody) return;
            Body.WakeBody(world, body);
            var set = world.SolverSetArray[body.SetIndex];
            ref var sim = ref set.Sims.Data[body.LocalIndex];
            sim.Torque += torque;
        }

        public static void SetBodyPosition(WorldId worldId, BodyId bodyId, FVector2 position)
        {
            var world = GetWorldFromId(worldId);
            int id = bodyId.Index1 - 1;
            ref var body = ref world.BodyArray[id];
            if (body.SetIndex == Core.NullIndex) return;
            Body.WakeBody(world, body);
            var set = world.SolverSetArray[body.SetIndex];
            ref var sim = ref set.Sims.Data[body.LocalIndex];
            sim.Center = position;
            sim.Transform.P = B2Math.Sub(sim.Center, B2Math.RotateVector(sim.Transform.Q, sim.LocalCenter));
        }

        #endregion Helpers

        #region Event Retrieval

        public static BodyEvents GetBodyEvents(WorldId worldId)
        {
            var world = GetWorldFromId(worldId);
            return new BodyEvents(
                world.BodyMoveEventArray.Memory.Slice(0, world.BodyMoveEventArray.Count),
                world.BodyMoveEventArray.Count);
        }

        public static SensorEvents GetSensorEvents(WorldId worldId)
        {
            var world = GetWorldFromId(worldId);
            return new SensorEvents(
                world.SensorBeginEventArray.Memory.Slice(0, world.SensorBeginEventArray.Count),
                world.SensorEndEventArray.Memory.Slice(0, world.SensorEndEventArray.Count),
                world.SensorBeginEventArray.Count,
                world.SensorEndEventArray.Count);
        }

        public static ContactEvents GetContactEvents(WorldId worldId)
        {
            var world = GetWorldFromId(worldId);
            return new ContactEvents(
                world.ContactBeginArray.Memory.Slice(0, world.ContactBeginArray.Count),
                world.ContactEndArray.Memory.Slice(0, world.ContactEndArray.Count),
                world.ContactHitArray.Memory.Slice(0, world.ContactHitArray.Count),
                world.ContactBeginArray.Count,
                world.ContactEndArray.Count,
                world.ContactHitArray.Count);
        }

        #endregion Event Retrieval
    }

    #region Query Context Types

    public class WorldQueryContext
    {
        public World World;
        public OverlapResultFcn Fcn;
        public QueryFilter Filter;
        public object UserContext;

        public WorldQueryContext(World world, OverlapResultFcn fcn, QueryFilter filter, object userContext)
        {
            World = world;
            Fcn = fcn;
            Filter = filter;
            UserContext = userContext;
        }
    }

    public class WorldRayCastContext
    {
        public World World;
        public CastResultFcn Fcn;
        public QueryFilter Filter;
        public FP Fraction;
        public object UserContext;
        public RayResult ClosestResult;

        public WorldRayCastContext(World world, CastResultFcn fcn, QueryFilter filter, FP fraction, object userContext)
        {
            World = world;
            Fcn = fcn;
            Filter = filter;
            Fraction = fraction;
            UserContext = userContext;
        }
    }

    #endregion Query Context Types
}
