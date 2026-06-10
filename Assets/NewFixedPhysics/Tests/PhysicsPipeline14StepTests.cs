using CustomECS;
using NUnit.Framework;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Jobs;

namespace CustomECS.Physics.Tests
{
    [TestFixture]
    public unsafe class PhysicsPipeline14StepTests
    {

        [Test]
        public void Step01_BroadPhase_EmptyWorldCompletesAndKeepsTransientBuffersClean()
        {
            PhysicsWorld world = default;
            PhysicsPipelineTestWorld.CreateEmptyWorld(ref world);
            try
            {
                PhysicsPipelineTestWorld.BeginFrame(ref world);

                BroadPhaseSystem.Execute(ref world);

                Assert.That(world.RequestBuffers.HasAnyOverflow(), Is.False);
                Assert.That(world.ChangedShapes.Count, Is.EqualTo(0));
                Assert.That(world.ChangedShapes.OverflowFlag, Is.EqualTo(0));
                Assert.That(world.NarrowPhaseBuffers.OverflowCellCount, Is.EqualTo(0));
            }
            finally
            {
                PhysicsPipelineTestWorld.Dispose(ref world);
            }
        }

        [Test]
        public void Step02_NarrowPhase_EmptyWorldProducesNoContactsOrSensorPairs()
        {
            PhysicsWorld world = default;
            PhysicsPipelineTestWorld.CreateEmptyWorld(ref world);
            try
            {
                PhysicsPipelineTestWorld.BeginFrame(ref world);

                NarrowPhaseSystem.Execute(ref world);

                Assert.That(world.ContactStore.Block.Count, Is.EqualTo(0));
                Assert.That(world.SensorStore.Block.Count, Is.EqualTo(0));
            }
            finally
            {
                PhysicsPipelineTestWorld.Dispose(ref world);
            }
        }

        [Test]
        public void Step03_IslandSystem_EmptyWorldLeavesAwakeAndDirtyListsEmpty()
        {
            PhysicsWorld world = default;
            PhysicsPipelineTestWorld.CreateEmptyWorld(ref world);
            try
            {
                PhysicsPipelineTestWorld.BeginFrame(ref world);

                IslandSystem.Execute(ref world);

                Assert.That(world.IslandStore.AwakeIslands.Length, Is.EqualTo(0));
                Assert.That(world.IslandStore.DirtyIslandIds.Length, Is.EqualTo(0));
            }
            finally
            {
                PhysicsPipelineTestWorld.Dispose(ref world);
            }
        }

        [Test]
        public void Step04_GatherSystem_EmptySolverPipelineClearsSolverBodyCount()
        {
            PhysicsWorld world = default;
            PhysicsPipelineTestWorld.CreateEmptyWorld(ref world);
            try
            {
                PhysicsPipelineTestWorld.BeginFrame(ref world);

                JobHandle handle = SolverPipeline.Execute(ref world);
                handle.Complete();

                Assert.That(world.SolverBodyCount, Is.EqualTo(0));
                Assert.That(world.SolverTempAwakeIslandIds, Is.EqualTo(0));
                Assert.That(world.SolverTempIslandToSimStart, Is.EqualTo(0));
            }
            finally
            {
                PhysicsPipelineTestWorld.Dispose(ref world);
            }
        }

        [Test]
        public void Step05_ConstraintPrepare_IsAChainedJobAfterGather()
        {
            Assert.That(typeof(IJob).IsAssignableFrom(typeof(ConstraintPrepareJob)), Is.True);

            string source = PhysicsPipelineTestWorld.ReadAssetText(
                "NewFixedPhysics/Systems/PhysicsSystemGroup.cs");
            PhysicsPipelineTestWorld.AssertContainsInOrder(
                source,
                "GatherFromChainJob",
                "ConstraintPrepareJob",
                "prepareJob.Schedule(gatherHandle)");
        }

        [Test]
        public void Step06_TgsSubStep_IntegratesVelocityAndPositionDeterministically()
        {
            long* velocityX = null;
            long* velocityY = null;
            long* angularVelocity = null;
            long* scalar = null;
            byte* flags = null;
            byte* speedCapped = null;
            long* deltaX = null;
            long* deltaY = null;
            long* deltaRotC = null;
            long* deltaRotS = null;

            try
            {
                velocityX = AllocLong();
                velocityY = AllocLong();
                angularVelocity = AllocLong();
                scalar = (long*)UnsafeUtility.Malloc(sizeof(long) * 7, 8, Allocator.Temp);
                flags = (byte*)UnsafeUtility.Malloc(sizeof(byte), 1, Allocator.Temp);
                speedCapped = (byte*)UnsafeUtility.Malloc(sizeof(byte), 1, Allocator.Temp);
                deltaX = AllocLong();
                deltaY = AllocLong();
                deltaRotC = AllocLong();
                deltaRotS = AllocLong();

                velocityX[0] = FP.Zero.RawValue;
                velocityY[0] = FP.Zero.RawValue;
                angularVelocity[0] = FP.Zero.RawValue;
                flags[0] = 0;
                speedCapped[0] = 0;

                scalar[0] = FP.One.RawValue;  // InvMass
                scalar[1] = FP.One.RawValue;  // InvInertia
                scalar[2] = FP.Zero.RawValue; // LinDamping
                scalar[3] = FP.Zero.RawValue; // AngDamping
                scalar[4] = FP.One.RawValue;  // GravityScale
                scalar[5] = FP.Zero.RawValue; // ForceX
                scalar[6] = FP.Zero.RawValue; // ForceY

                var velJob = new IntegrateVelocitiesJob
                {
                    VelocityX = velocityX,
                    VelocityY = velocityY,
                    AngularVelocity = angularVelocity,
                    InvMass = scalar,
                    InvInertia = scalar + 1,
                    LinDamping = scalar + 2,
                    AngDamping = scalar + 3,
                    GravityScale = scalar + 4,
                    ForceX = scalar + 5,
                    ForceY = scalar + 6,
                    Torque = scalar + 5,
                    Flags = flags,
                    IsSpeedCapped = speedCapped,
                    GravityRawX = FP.Zero.RawValue,
                    GravityRawY = ((FP)(-10)).RawValue,
                    HRaw = FP.One.RawValue,
                    MaxLinVelRaw = ((FP)100).RawValue,
                    MaxLinVelSqRaw = (((FP)100) * ((FP)100)).RawValue,
                    MaxAngVelRaw = ((FP)100).RawValue,
                    MaxAngVelSqRaw = (((FP)100) * ((FP)100)).RawValue,
                };

                velJob.Execute(0);

                deltaX[0] = FP.Zero.RawValue;
                deltaY[0] = FP.Zero.RawValue;
                deltaRotC[0] = FP.One.RawValue;
                deltaRotS[0] = FP.Zero.RawValue;

                var posJob = new IntegratePositionsJob
                {
                    DeltaPositionX = deltaX,
                    DeltaPositionY = deltaY,
                    DeltaRotationC = deltaRotC,
                    DeltaRotationS = deltaRotS,
                    VelocityX = velocityX,
                    VelocityY = velocityY,
                    AngularVelocity = angularVelocity,
                    HRaw = FP.One.RawValue,
                };

                posJob.Execute(0);

                Assert.That(velocityY[0], Is.EqualTo(((FP)(-10)).RawValue));
                Assert.That(deltaY[0], Is.EqualTo(((FP)(-10)).RawValue));
                Assert.That(speedCapped[0], Is.EqualTo(0));
            }
            finally
            {
                Free(deltaRotS);
                Free(deltaRotC);
                Free(deltaY);
                Free(deltaX);
                Free(speedCapped);
                Free(flags);
                Free(scalar);
                Free(angularVelocity);
                Free(velocityY);
                Free(velocityX);
            }
        }

        [Test]
        public void Step07_RestitutionSystem_IsPresentAfterSubStepsAndBeforeStore()
        {
            Assert.That(typeof(IJobParallelFor).IsAssignableFrom(typeof(RestitutionColorJob)), Is.True);
            Assert.That(typeof(IJob).IsAssignableFrom(typeof(RestitutionOverflowJob)), Is.True);

            string source = PhysicsPipelineTestWorld.ReadAssetText(
                "NewFixedPhysics/Systems/SolverJobs.cs");
            PhysicsPipelineTestWorld.AssertContainsInOrder(
                source,
                "Restitution (per-color",
                "ContactSolverFunc.ApplyRestitutionFPW4",
                "StoreImpulses (per-color");
        }

        [Test]
        public void Step08_StoreImpulsesSystem_IsPresentAfterRestitution()
        {
            Assert.That(typeof(IJobParallelFor).IsAssignableFrom(typeof(StoreColorJob)), Is.True);
            Assert.That(typeof(IJob).IsAssignableFrom(typeof(StoreOverflowJob)), Is.True);

            string source = PhysicsPipelineTestWorld.ReadAssetText(
                "NewFixedPhysics/Systems/SolverJobs.cs");
            PhysicsPipelineTestWorld.AssertContainsInOrder(
                source,
                "ContactSolverFunc.ApplyRestitutionScalar",
                "StoreImpulses (per-color",
                "ContactSolverFunc.StoreImpulsesFPW4");
        }

        [Test]
        public void Step09_FinalizePositions_IsScatterJobAtSolverPipelineTail()
        {
            Assert.That(typeof(IJobParallelFor).IsAssignableFrom(typeof(ScatterFinalizeJob)), Is.True);

            string source = PhysicsPipelineTestWorld.ReadAssetText(
                "NewFixedPhysics/Systems/PhysicsSystemGroup.cs");
            PhysicsPipelineTestWorld.AssertContainsInOrder(
                source,
                "ScheduleAllIslandSolver",
                "ScheduleScatterFinalizeJob",
                "return scatterHandle");
        }

        [Test]
        public void Step10_CcdSystem_EmptyWorldCompletesAndPreservesSolverBodyCount()
        {
            PhysicsWorld world = default;
            PhysicsPipelineTestWorld.CreateEmptyWorld(ref world, enableContinuous: true);
            try
            {
                PhysicsPipelineTestWorld.BeginFrame(ref world);
                world.SolverBodyCount = 0;

                JobHandle handle = CCDSystem.Schedule(ref world, default);
                handle.Complete();

                Assert.That(world.SolverBodyCount, Is.EqualTo(0));
            }
            finally
            {
                PhysicsPipelineTestWorld.Dispose(ref world);
            }
        }

        [Test]
        public void Step11_BvhRefitSystem_EmptyWorldCompletesWithoutEnlargeOverflow()
        {
            PhysicsWorld world = default;
            PhysicsPipelineTestWorld.CreateEmptyWorld(ref world);
            try
            {
                PhysicsPipelineTestWorld.BeginFrame(ref world);

                JobHandle handle = BVHRefitSystem.Execute(ref world, default);
                handle.Complete();

                Assert.That(world.EnlargeBuffer.OverflowFlag, Is.EqualTo(0));
            }
            finally
            {
                PhysicsPipelineTestWorld.Dispose(ref world);
            }
        }

        [Test]
        public void Step12_SleepIslandSystem_EmptyWorldCompletesWithNoAwakeIslands()
        {
            PhysicsWorld world = default;
            PhysicsPipelineTestWorld.CreateEmptyWorld(ref world, enableSleep: true);
            try
            {
                PhysicsPipelineTestWorld.BeginFrame(ref world);

                JobHandle handle = SleepIslandSystem.Schedule(ref world, default);
                handle.Complete();

                Assert.That(world.IslandStore.AwakeIslands.Length, Is.EqualTo(0));
            }
            finally
            {
                PhysicsPipelineTestWorld.Dispose(ref world);
            }
        }

        [Test]
        public void Step13_EventCollectionSystem_EmptyWorldClearsAndProducesNoEvents()
        {
            PhysicsWorld world = default;
            PhysicsPipelineTestWorld.CreateEmptyWorld(ref world);
            try
            {
                PhysicsPipelineTestWorld.BeginFrame(ref world);

                JobHandle handle = EventCollectionSystem.Schedule(ref world, default);
                handle.Complete();
                ContactEvents contactEvents = world.GetContactEvents();
                SensorEvents sensorEvents = world.GetSensorEvents();

                Assert.That(contactEvents.BeginCount, Is.EqualTo(0));
                Assert.That(contactEvents.EndCount, Is.EqualTo(0));
                Assert.That(contactEvents.HitCount, Is.EqualTo(0));
                Assert.That(sensorEvents.BeginCount, Is.EqualTo(0));
                Assert.That(sensorEvents.EndCount, Is.EqualTo(0));
            }
            finally
            {
                PhysicsPipelineTestWorld.Dispose(ref world);
            }
        }

        [Test]
        public void Step14_BodyMoveCollectionSystem_EmptyWorldProducesNoMoveEvents()
        {
            PhysicsWorld world = default;
            PhysicsPipelineTestWorld.CreateEmptyWorld(ref world);
            try
            {
                PhysicsPipelineTestWorld.BeginFrame(ref world);
                world.SolverBodyCount = 0;

                JobHandle handle = BodyMoveCollectionSystem.Schedule(ref world, default);
                handle.Complete();
                BodyEvents bodyEvents = world.GetBodyEvents();

                Assert.That(bodyEvents.MoveCount, Is.EqualTo(0));
            }
            finally
            {
                PhysicsPipelineTestWorld.Dispose(ref world);
            }
        }

        [Test]
        public void FullPipelineSchedule_ContainsFourteenStepsInOrder()
        {
            string source = PhysicsPipelineTestWorld.ReadAssetText(
                "NewFixedPhysics/Systems/PhysicsSystemGroup.cs");

            // Step 方法内顶层调用顺序 (#01-#14)
            PhysicsPipelineTestWorld.AssertContainsInOrder(
                source,
                "BroadPhaseSystem.Execute",
                "NarrowPhaseSystem.Execute",
                "IslandSystem.Execute",
                "SolverPipeline.Execute",
                "CCDSystem.Schedule",
                "SolverPipeline.ClearSpeedFlags",
                "BVHRefitSystem.Execute",
                "SleepIslandSystem.Schedule",
                "EventCollectionSystem.Schedule",
                "BodyMoveCollectionSystem.Schedule");

            // SolverPipeline 内部子步骤顺序 (#04-#09)
            PhysicsPipelineTestWorld.AssertContainsInOrder(
                source,
                "GatherFromChainJob",
                "ConstraintPrepareJob",
                "IslandBatchSolverJob",
                "ScheduleScatterFinalizeJob");
        }

        // ════════════════════════════════════════════════════════════════════
        //  带刚体的管线测试 (单个动态圆形 Body)
        // ════════════════════════════════════════════════════════════════════

        [Test]
        public void RigidBody_BroadPhase_SingleCircleRegistersInGrid()
        {
            /// <summary>
            /// 验证包含一个动态圆形刚体的世界执行 BroadPhase 后,
            /// ChangedShapes 计数大于 0 (新 Shape 被标记为已变化) 且无缓冲区溢出。
            /// </summary>
            PhysicsWorld world = default;
            EcsEntity entity;
            PhysicsPipelineTestWorld.CreateWorldWithOneCircle(
                ref world, FP.Zero, FP.Zero, FP.One, out entity);
            try
            {
                PhysicsPipelineTestWorld.BeginFrame(ref world);

                BroadPhaseSystem.Execute(ref world);

                ShapeCold cold = ReadShapeCold(ref world, entity, 0);
                Assert.That(cold.CellTrackerId, Is.GreaterThanOrEqualTo(0),
                    "CreateShape should allocate a valid CellTrackerId for BroadPhase jobs");
                Assert.That(world.CellTracker.GetCellCount(cold.CellTrackerId), Is.GreaterThan(0),
                    "The first BroadPhase pass should insert the new shape into at least one cell");
                Assert.That(world.RequestBuffers.HasAnyOverflow(), Is.False,
                    "BroadPhase 不应有缓冲区溢出");
            }
            finally
            {
                PhysicsPipelineTestWorld.Dispose(ref world);
            }
        }

        [Test]
        public void RigidBody_BroadPhase_FatAabbPairAcrossAnchorCellsIsEmitted()
        {
            PhysicsWorld world = default;
            PhysicsPipelineTestWorld.CreateEmptyWorld(
                ref world, enableContinuous: false, enableSleep: false);
            try
            {
                PhysicsPipelineTestWorld.AddDynamicCircle(
                    ref world, (FP)3, (FP)2, FP.One, FP.One,
                    FVector2.Zero, FP.Zero, FP.One);
                PhysicsPipelineTestWorld.AddDynamicCircle(
                    ref world, (FP)5.5m, (FP)2, FP.One, FP.One,
                    FVector2.Zero, FP.Zero, FP.One);

                PhysicsPipelineTestWorld.BeginFrame(ref world);

                BroadPhaseSystem.Execute(ref world);

                int ddPairs = 0;
                int cellCount = world.BroadPhase.CellCount;
                for (int i = 0; i < cellCount; i++)
                    ddPairs += world.NarrowPhaseBuffers.CellBuffers[i].DDPairCount;

                Assert.That(ddPairs, Is.GreaterThan(0),
                    "FatAABB-overlapping dynamic bodies must emit a broad-phase DD pair even when their anchor cells differ.");
            }
            finally
            {
                PhysicsPipelineTestWorld.Dispose(ref world);
            }
        }

        [Test]
        public void RigidBody_BroadPhase_FatAabbOnlyOverlapAcrossTrueCellsIsNotEmitted()
        {
            PhysicsWorld world = default;
            PhysicsPipelineTestWorld.CreateEmptyWorld(
                ref world, enableContinuous: false, enableSleep: false);
            try
            {
                PhysicsPipelineTestWorld.AddDynamicCircle(
                    ref world, (FP)3.3m, (FP)2, (FP)0.4m, FP.One,
                    FVector2.Zero, FP.Zero, FP.One);
                PhysicsPipelineTestWorld.AddDynamicCircle(
                    ref world, (FP)4.7m, (FP)2, (FP)0.4m, FP.One,
                    FVector2.Zero, FP.Zero, FP.One);

                PhysicsPipelineTestWorld.BeginFrame(ref world);

                BroadPhaseSystem.Execute(ref world);

                int ddPairs = 0;
                int cellCount = world.BroadPhase.CellCount;
                for (int i = 0; i < cellCount; i++)
                    ddPairs += world.NarrowPhaseBuffers.CellBuffers[i].DDPairCount;

                Assert.That(ddPairs, Is.EqualTo(0),
                    "FatAABB overlap alone should not emit a broad-phase pair when true AABB cell ownership does not overlap.");
            }
            finally
            {
                PhysicsPipelineTestWorld.Dispose(ref world);
            }
        }

        [Test]
        public void RigidBody_IslandSystem_SingleBodyCreatesOneAwakeIsland()
        {
            /// <summary>
            /// 验证包含一个动态刚体的世界执行 IslandSystem 后,
            /// 至少存在一个唤醒的 island (因为新创建的 body 不可能处于休眠状态)。
            /// </summary>
            PhysicsWorld world = default;
            PhysicsPipelineTestWorld.CreateWorldWithOneCircle(
                ref world, FP.Zero, (FP)5, FP.One);
            try
            {
                PhysicsPipelineTestWorld.BeginFrame(ref world);

                IslandSystem.Execute(ref world);

                Assert.That(world.IslandStore.AwakeIslands.Length, Is.GreaterThanOrEqualTo(1),
                    "含一个动态 body 的世界应至少有 1 个 awake island");
            }
            finally
            {
                PhysicsPipelineTestWorld.Dispose(ref world);
            }
        }

        [Test]
        public void RigidBody_SolverPipeline_SingleBodyHasPositiveSolverBodyCount()
        {
            /// <summary>
            /// 验证含一个动态刚体的世界经过 Solver 管线后,
            /// SolverBodyCount > 0 (即有至少一个 body 参与了求解)。
            /// </summary>
            PhysicsWorld world = default;
            PhysicsPipelineTestWorld.CreateWorldWithOneCircle(
                ref world, FP.Zero, FP.Zero, FP.One);
            try
            {
                PhysicsPipelineTestWorld.BeginFrame(ref world);

                BroadPhaseSystem.Execute(ref world);
                NarrowPhaseSystem.Execute(ref world);
                IslandSystem.Execute(ref world);

                JobHandle handle = SolverPipeline.Execute(ref world);
                handle.Complete();

                Assert.That(world.SolverBodyCount, Is.GreaterThan(0),
                    "含一个动态 body 的世界 SolverBodyCount 应 > 0");
            }
            finally
            {
                PhysicsPipelineTestWorld.Dispose(ref world);
            }
        }

        [Test]
        public void RigidBody_GravityFall_SingleCircleMovesDownAfterOneStep()
        {
            /// <summary>
            /// 验证一个置于 y=10 的圆形刚体在重力作用下, 执行一次完整帧后 y 坐标减小。
            /// 确保积分逻辑正确将重力转化为位移。
            /// </summary>
            FP startY = (FP)10;
            EcsEntity entity;
            PhysicsWorld world = default;
            PhysicsPipelineTestWorld.CreateWorldWithOneCircle(
                ref world, FP.Zero, startY, FP.One, out entity);
            try
            {
                PhysicsPipelineTestWorld.BeginFrame(ref world);

                BroadPhaseSystem.Execute(ref world);
                NarrowPhaseSystem.Execute(ref world);
                IslandSystem.Execute(ref world);

                JobHandle solverHandle = SolverPipeline.Execute(ref world);
                solverHandle.Complete();

                PhysTransform xf = world.EcsWorld.ReadComponent<PhysTransform>(entity);
                FP endY = FP.FromRaw(xf.PosY);

                Assert.That(endY, Is.LessThan(startY),
                    $"重力作用下 body 应向下移动, 期望 endY < {startY}, 实际 endY = {endY}");
            }
            finally
            {
                PhysicsPipelineTestWorld.Dispose(ref world);
            }
        }

        [Test]
        public void RigidBody_TwoCircles_EventCollectionProducesNoEventsWhenApart()
        {
            /// <summary>
            /// 验证两个相距甚远的圆形刚体执行完整管线后不产生碰撞事件。
            /// 确保碰撞事件系统在无碰撞时不误报。
            /// </summary>
            FP radius = FP.One;
            FVector2 posA = new FVector2((FP)(-10), FP.Zero);
            FVector2 posB = new FVector2((FP)10, FP.Zero);

            PhysicsWorld world = default;
            PhysicsPipelineTestWorld.CreateWorldWithTwoCircles(
                ref world, posA, posB, radius);
            try
            {
                PhysicsPipelineTestWorld.BeginFrame(ref world);

                BroadPhaseSystem.Execute(ref world);
                NarrowPhaseSystem.Execute(ref world);
                IslandSystem.Execute(ref world);

                JobHandle solverHandle = SolverPipeline.Execute(ref world);
                solverHandle.Complete();

                JobHandle eventHandle = EventCollectionSystem.Schedule(ref world, solverHandle);
                eventHandle.Complete();

                ContactEvents contactEvents = world.GetContactEvents();
                Assert.That(contactEvents.BeginCount, Is.EqualTo(0),
                    "远离的两个圆不应产生 ContactBegin 事件");
                Assert.That(contactEvents.HitCount, Is.EqualTo(0),
                    "远离的两个圆不应产生 Hit 事件");
            }
            finally
            {
                PhysicsPipelineTestWorld.Dispose(ref world);
            }
        }

        static long* AllocLong()
        {
            return (long*)UnsafeUtility.Malloc(sizeof(long), 8, Allocator.Temp);
        }

        static void Free(void* ptr)
        {
            if (ptr != null)
                UnsafeUtility.Free(ptr, Allocator.Temp);
        }

        static ShapeCold ReadShapeCold(ref PhysicsWorld world, EcsEntity entity, int slotIndex)
        {
            EntityInfo* info = world.EntityStorePtr->GetInfoUnchecked(entity.Index);
            Archetype* arch = &world.ArchetypesPtr[info->ArchetypeIndex];
            ArchetypeChunk chunk = arch->GetChunk(info->ChunkIndex);
            byte* companion = chunk.GetCompanionSlot(slotIndex);
            ShapeCold* coldArr = (ShapeCold*)(companion + arch->CompanionLayouts[2].Offset);
            return coldArr[info->RowInChunk];
        }
    }
}
