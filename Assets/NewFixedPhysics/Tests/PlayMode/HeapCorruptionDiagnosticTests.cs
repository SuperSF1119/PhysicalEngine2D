// ═══════════════════════════════════════════════════════════════════════════════
// HeapCorruptionDiagnosticTests.cs
// 堆腐蚀诊断测试: 逐步隔离哪个管线阶段引入内存破坏。
// 每个测试在 Create 后只执行到指定步骤, 然后 Dispose。
// 如果 Dispose 时不崩溃, 说明该步骤及之前的步骤没有引入堆腐蚀。
// ═══════════════════════════════════════════════════════════════════════════════

using System.Collections;
using CustomECS;
using NUnit.Framework;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Jobs;
using UnityEngine;
using UnityEngine.TestTools;

namespace CustomECS.Physics.PlayModeTests
{
    /// <summary>
    /// 堆腐蚀逐步诊断测试。每个测试隔离一个管线阶段, 验证 Dispose 不崩溃。
    /// <para>运行顺序: Level0 → Level1 → Level2 → ... → LevelFull。</para>
    /// <para>第一个崩溃的测试即表明该步骤引入了堆腐蚀。</para>
    /// </summary>
    [TestFixture]
    public unsafe class HeapCorruptionDiagnosticTests
    {
        PhysicsWorld _world;
        bool _worldCreated;

        [TearDown]
        public void TearDown()
        {
            if (_worldCreated)
            {
                _world.Dispose();
                _world = default;
                _worldCreated = false;
            }
        }

        /// <summary>
        /// 在 class 字段上原地初始化 PhysicsWorld (8×8 网格)。
        /// </summary>
        void CreateWorld()
        {
            PhysicsSettings settings = PhysicsSettings.Default();
            settings.GridCellSize = 4 << 16;
            settings.GridW = 8;
            settings.GridH = 8;
            settings.EnableContinuous = true;
            settings.EnableSleep = true;

            PhysicsWorld.CreateInPlace(ref _world, settings);
            _worldCreated = true;
        }

        /// <summary>
        /// 向世界添加一个动态圆形刚体 (自包含实现, 不依赖 Tests 程序集)。
        /// </summary>
        EcsEntity AddCircle(FP posX, FP posY, FP radius)
        {
            ref PhysicsWorld world = ref _world;
            FP density = FP.One;

            var sig = ArchetypeSignature.Of<
                PhysTransform, PhysMotion, PhysMassProps, PhysForceAccum,
                PhysBodyState, CircleGeo_0, ShapeBP_S0, ShapeMat_S0>();
            sig.Set(EcsComponentType<ShapeCold_S0>.BitIndex);

            EcsEntity entity = world.EcsWorld.CreateEntity(sig);
            int entityIndex = entity.Index;

            world.EnsureEntityCapacity(entityIndex + 1);
            world.ArchetypeCount = world.EcsWorld.ArchetypeCount;
            world.ArchetypesPtr = world.EcsWorld.GetArchetype(0);
            world.EntityStorePtr = world.EcsWorld.EntityStorePtr;

            FP area = FP.Pi * radius * radius;
            FP mass = density * area;
            FP invMass = (mass > FP.Zero) ? (FP.One / mass) : FP.Zero;
            FP inertia = FP.Half * mass * radius * radius;
            FP invInertia = (inertia > FP.Zero) ? (FP.One / inertia) : FP.Zero;

            world.EcsWorld.SetComponent(entity, new PhysTransform
            {
                PosX = posX.RawValue, PosY = posY.RawValue,
                RotC = FP.One.RawValue, RotS = FP.Zero.RawValue
            });
            world.EcsWorld.SetComponent(entity, new PhysMotion
            {
                LinVelX = FP.Zero.RawValue, LinVelY = FP.Zero.RawValue,
                AngVel = FP.Zero.RawValue, GravityScale = FP.One.RawValue
            });
            world.EcsWorld.SetComponent(entity, new PhysMassProps
            {
                InvMass = invMass.RawValue, InvInertia = invInertia.RawValue,
                LinDamping = FP.Zero.RawValue, AngDamping = FP.Zero.RawValue
            });
            world.EcsWorld.SetComponent(entity, new PhysForceAccum
            {
                ForceX = FP.Zero.RawValue, ForceY = FP.Zero.RawValue,
                Torque = FP.Zero.RawValue, Pad = 0
            });
            world.EcsWorld.SetComponent(entity, new PhysBodyState
            {
                HalfW = radius.RawValue, HalfH = radius.RawValue,
                BodyType = (byte)BodyType.Dynamic, Flags = 0, MotionLocks = 0
            });
            world.EcsWorld.SetComponent(entity, new CircleGeo_0
            {
                CenterX = FP.Zero.RawValue, CenterY = FP.Zero.RawValue,
                Radius = radius.RawValue, RadiusSq = (radius * radius).RawValue
            });

            // BodyCold 初始化
            fixed (SideStoreBlock* bc = &world.BodyCold)
            {
                ((int*)bc->GetArrayRaw(BodyColdFields.IslandId))[entityIndex] = IslandConstants.NullIndex;
                ((int*)bc->GetArrayRaw(BodyColdFields.IslandPrev))[entityIndex] = IslandConstants.NullIndex;
                ((int*)bc->GetArrayRaw(BodyColdFields.IslandNext))[entityIndex] = IslandConstants.NullIndex;
                ((int*)bc->GetArrayRaw(BodyColdFields.HeadContactKey))[entityIndex] = IslandConstants.NullIndex;
                ((int*)bc->GetArrayRaw(BodyColdFields.HeadJointKey))[entityIndex] = IslandConstants.NullIndex;
                ((int*)bc->GetArrayRaw(BodyColdFields.ContactCount))[entityIndex] = 0;
                ((int*)bc->GetArrayRaw(BodyColdFields.JointCount))[entityIndex] = 0;
                ((long*)bc->GetArrayRaw(BodyColdFields.LocalCenterX))[entityIndex] = FP.Zero.RawValue;
                ((long*)bc->GetArrayRaw(BodyColdFields.LocalCenterY))[entityIndex] = FP.Zero.RawValue;
                ((long*)bc->GetArrayRaw(BodyColdFields.SleepTime))[entityIndex] = FP.Zero.RawValue;
                ((long*)bc->GetArrayRaw(BodyColdFields.SleepThreshold))[entityIndex] = FP.Zero.RawValue;
                ((byte*)bc->GetArrayRaw(BodyColdFields.Flags))[entityIndex] = (byte)BodyColdFlags.EnableSleep;
                ((byte*)bc->GetArrayRaw(BodyColdFields.ColdBodyType))[entityIndex] = (byte)BodyType.Dynamic;
                ((ulong*)bc->GetArrayRaw(BodyColdFields.UserData))[entityIndex] = 0;
                byte* noCollidePtr = (byte*)bc->GetArrayRaw(BodyColdFields.NoCollideBodyIds);
                UnsafeUtility.MemSet(noCollidePtr + entityIndex * 16, 0xFF, 16);
            }

            // Island 分配
            int islandId = world.IslandStore.AllocateIsland();
            fixed (SideStoreBlock* bodyColdPtr = &world.BodyCold)
            {
                world.IslandStore.LinkBody(islandId, entityIndex, bodyColdPtr);
            }

            // Shape 注册
            int radiusQ16 = (int)(radius.RawValue >> 16);
            int fatMarginQ16 = (int)(world.Settings.FatAABBMargin.RawValue >> 16);
            int posXQ16 = (int)(posX.RawValue >> 16);
            int posYQ16 = (int)(posY.RawValue >> 16);

            var shapeBP = new ShapeBP
            {
                ShapeType = (byte)ShapeType.Circle,
                Flags = (byte)(ShapeBPFlags.EnableContactEvents),
                GroupIndex = 0, CategoryBits = 0xFFFFFFFF, MaskBits = 0xFFFFFFFF,
                LocalMinX = -radiusQ16, LocalMinY = -radiusQ16,
                LocalMaxX = radiusQ16, LocalMaxY = radiusQ16
            };
            var shapeMat = new ShapeMat
            {
                Friction = ((FP)0.6m).RawValue, Restitution = FP.Zero.RawValue,
                RollingResistance = FP.Zero.RawValue, TangentSpeed = FP.Zero.RawValue
            };
            var shapeCold = new ShapeCold
            {
                Density = density.RawValue,
                CentroidX = FP.Zero.RawValue, CentroidY = FP.Zero.RawValue,
                FatMinX = posXQ16 - radiusQ16 - fatMarginQ16,
                FatMinY = posYQ16 - radiusQ16 - fatMarginQ16,
                FatMaxX = posXQ16 + radiusQ16 + fatMarginQ16,
                FatMaxY = posYQ16 + radiusQ16 + fatMarginQ16,
                CellTrackerId = -1, Revision = 1, Pad = 0, UserData = 0, UserId = 0
            };

            world.CreateShape(entityIndex, 0, in shapeBP, in shapeMat, in shapeCold);
            return entity;
        }

        /// <summary>
        /// 模拟帧开始: 更新时间步长、重置 Profile、刷新指针。
        /// </summary>
        void BeginFrame()
        {
            ref PhysicsWorld world = ref _world;
            FP dt = FP.FromFloat(0.016f);
            world.Settings.UpdateDerivedFields(dt);
            world.Profile.Reset();
            world.ArchetypeCount = world.EcsWorld.ArchetypeCount;
            world.ArchetypesPtr = world.EcsWorld.GetArchetype(0);

            int totalChunks = 0;
            int xfBitIndex = world.GatherLookupCache.TransformBitIndex;
            for (int i = 0; i < world.ArchetypeCount; i++)
            {
                Archetype* arch = &world.ArchetypesPtr[i];
                if (arch->Signature.Has(xfBitIndex) && arch->CompanionSlotCount > 0)
                    totalChunks += arch->ChunkCount;
            }
            world.RefitDirtyFlags.ResizeIfNeeded(totalChunks);
            world.RefitDirtyFlags.ClearAll();
        }

        // ════════════════════════════════════════════════════════════════════
        //  Level 0: 只创建空世界 + Dispose (无 Body, 无 Step)
        // ════════════════════════════════════════════════════════════════════

        /// <summary>
        /// Level 0: 创建空世界后立即 Dispose。验证初始化/销毁本身无堆腐蚀。
        /// </summary>
        [UnityTest, Order(0)]
        public IEnumerator Level0_CreateEmptyWorld_DisposeClean()
        {
            CreateWorld();
            yield return null;
            UnityEngine.Debug.Log("[HeapDiag] Level0: 空世界 Create+Dispose — 开始 Dispose");
        }

        // ════════════════════════════════════════════════════════════════════
        //  Level 1: 创建带 Body 的世界 + Dispose (无 Step)
        // ════════════════════════════════════════════════════════════════════

        /// <summary>
        /// Level 1: 创建世界并添加一个刚体后立即 Dispose。
        /// 验证 Entity 创建 + BodyCold 初始化 + Island 分配无堆腐蚀。
        /// </summary>
        [UnityTest, Order(1)]
        public IEnumerator Level1_CreateWorldWithBody_DisposeClean()
        {
            CreateWorld();
            AddCircle(FP.Zero, (FP)5, FP.One);
            yield return null;
            UnityEngine.Debug.Log("[HeapDiag] Level1: 有 Body 世界 Create+Dispose — 开始 Dispose");
        }

        // ════════════════════════════════════════════════════════════════════
        //  Level 2: BeginFrame 但不执行任何管线步骤
        // ════════════════════════════════════════════════════════════════════

        /// <summary>
        /// Level 2: 创建世界 + 添加 Body + BeginFrame 后 Dispose。
        /// 验证帧初始化 (RefitDirtyFlags 等) 无堆腐蚀。
        /// </summary>
        [UnityTest, Order(2)]
        public IEnumerator Level2_BeginFrameOnly_DisposeClean()
        {
            CreateWorld();
            AddCircle(FP.Zero, (FP)5, FP.One);
            BeginFrame();
            yield return null;
            UnityEngine.Debug.Log("[HeapDiag] Level2: BeginFrame Only — 开始 Dispose");
        }

        // ════════════════════════════════════════════════════════════════════
        //  Level 3: 只执行 BroadPhase (#01)
        // ════════════════════════════════════════════════════════════════════

        /// <summary>
        /// Level 3: 只执行 BroadPhase 步骤后 Dispose。
        /// BroadPhase 包含: Pre-A (FatAABBComputeJob) → Phase A (CellBVHUpdateJob) → Post-A → Phase B。
        /// </summary>
        [UnityTest, Order(3)]
        public IEnumerator Level3_BroadPhaseOnly_DisposeClean()
        {
            CreateWorld();
            AddCircle(FP.Zero, (FP)5, FP.One);
            BeginFrame();

            BroadPhaseSystem.Execute(ref _world);

            yield return null;
            UnityEngine.Debug.Log("[HeapDiag] Level3: BroadPhase Only — 开始 Dispose");
        }

        // ════════════════════════════════════════════════════════════════════
        //  Level 4: BroadPhase + NarrowPhase (#01-#02)
        // ════════════════════════════════════════════════════════════════════

        /// <summary>
        /// Level 4: 执行 BroadPhase + NarrowPhase 后 Dispose。
        /// NarrowPhase 对 BroadPhase 产生的候选对进行精确碰撞检测。
        /// </summary>
        [UnityTest, Order(4)]
        public IEnumerator Level4_NarrowPhase_DisposeClean()
        {
            CreateWorld();
            AddCircle(FP.Zero, (FP)5, FP.One);
            BeginFrame();

            BroadPhaseSystem.Execute(ref _world);
            NarrowPhaseSystem.Execute(ref _world);

            yield return null;
            UnityEngine.Debug.Log("[HeapDiag] Level4: BroadPhase + NarrowPhase — 开始 Dispose");
        }

        // ════════════════════════════════════════════════════════════════════
        //  Level 5: BroadPhase + NarrowPhase + IslandSystem (#01-#03)
        // ════════════════════════════════════════════════════════════════════

        /// <summary>
        /// Level 5: 执行碰撞检测全流程 (BroadPhase + NarrowPhase + IslandSystem) 后 Dispose。
        /// IslandSystem 做约束图的连通分量合并/分裂。
        /// </summary>
        [UnityTest, Order(5)]
        public IEnumerator Level5_IslandSystem_DisposeClean()
        {
            CreateWorld();
            AddCircle(FP.Zero, (FP)5, FP.One);
            BeginFrame();

            BroadPhaseSystem.Execute(ref _world);
            NarrowPhaseSystem.Execute(ref _world);
            IslandSystem.Execute(ref _world);

            yield return null;
            UnityEngine.Debug.Log("[HeapDiag] Level5: Zone A 完整 (#01-#03) — 开始 Dispose");
        }

        // ════════════════════════════════════════════════════════════════════
        //  Level 6: Zone A + Solver (#01-#09)
        // ════════════════════════════════════════════════════════════════════

        /// <summary>
        /// Level 6: 执行碰撞检测 + 完整 Solver 管线后 Dispose。
        /// Solver 包含: Gather, ConstraintPrepare, TGS SubSteps, Restitution, StoreImpulses, Scatter。
        /// </summary>
        [UnityTest, Order(6)]
        public IEnumerator Level6_SolverPipeline_DisposeClean()
        {
            CreateWorld();
            AddCircle(FP.Zero, (FP)5, FP.One);
            BeginFrame();

            BroadPhaseSystem.Execute(ref _world);
            NarrowPhaseSystem.Execute(ref _world);
            IslandSystem.Execute(ref _world);

            JobHandle solverHandle = SolverPipeline.Execute(ref _world);
            solverHandle.Complete();

            yield return null;
            UnityEngine.Debug.Log("[HeapDiag] Level6: Zone A + Solver — 开始 Dispose");
        }

        // ════════════════════════════════════════════════════════════════════
        //  Level 7: 完整 Step (一帧)
        // ════════════════════════════════════════════════════════════════════

        /// <summary>
        /// Level 7: 执行完整的一帧 Step 后 Dispose。
        /// 包含 Zone A (碰撞检测) + Zone B (Solver) + Zone C (后处理: CCD, Refit, Sleep, Events)。
        /// </summary>
        [UnityTest, Order(7)]
        public IEnumerator Level7_FullSingleStep_DisposeClean()
        {
            CreateWorld();
            AddCircle(FP.Zero, (FP)5, FP.One);
            BeginFrame();

            PhysicsSystemGroup.Update(ref _world);

            yield return null;
            UnityEngine.Debug.Log("[HeapDiag] Level7: 完整 Step (单帧) — 开始 Dispose");
        }

        // ════════════════════════════════════════════════════════════════════
        //  Level 8: 完整 Step × 多帧 (模拟实际测试场景)
        // ════════════════════════════════════════════════════════════════════

        /// <summary>
        /// Level 8: 执行 10 帧完整 Step 后 Dispose。
        /// 模拟实际 PlayMode 测试场景 (多帧连续 Step), 验证累积效应下无堆腐蚀。
        /// </summary>
        [UnityTest, Order(8)]
        public IEnumerator Level8_MultipleSteps_DisposeClean()
        {
            CreateWorld();
            AddCircle(FP.Zero, (FP)5, FP.One);

            FP dt = FP.FromFloat(0.016f);
            for (int i = 0; i < 10; i++)
            {
                _world.Step(dt);
                yield return null;
            }

            UnityEngine.Debug.Log("[HeapDiag] Level8: 10 帧 Step — 开始 Dispose");
        }

        // ════════════════════════════════════════════════════════════════════
        //  Level 9: 隔离 "多体" vs "帧数" 因素
        // ════════════════════════════════════════════════════════════════════

        /// <summary>
        /// Level 9_A1: 3 Body 远距离, 仅 1 帧。
        /// 区分: 多体本身 vs 多帧累积。
        /// </summary>
        [UnityTest, Order(9)]
        public IEnumerator Level9_A1_3Body_1Frame_DisposeClean()
        {
            CreateWorld();
            AddCircle((FP)(-20), (FP)5, FP.One);
            AddCircle((FP)20, (FP)5, FP.One);
            AddCircle(FP.Zero, (FP)30, FP.One);

            _world.Step(FP.FromFloat(0.016f));
            yield return null;

            UnityEngine.Debug.Log("[HeapDiag] Level9_A1: 3 Body 1 帧 — 通过");
        }

        /// <summary>
        /// Level 9_A2: 3 Body 远距离, 5 帧。
        /// </summary>
        [UnityTest, Order(10)]
        public IEnumerator Level9_A2_3Body_5Frames_DisposeClean()
        {
            CreateWorld();
            AddCircle((FP)(-20), (FP)5, FP.One);
            AddCircle((FP)20, (FP)5, FP.One);
            AddCircle(FP.Zero, (FP)30, FP.One);

            FP dt = FP.FromFloat(0.016f);
            for (int i = 0; i < 5; i++)
            {
                _world.Step(dt);
                yield return null;
            }

            UnityEngine.Debug.Log("[HeapDiag] Level9_A2: 3 Body 5 帧 — 通过");
        }

        /// <summary>
        /// Level 9_A3: 3 Body 远距离, 10 帧。
        /// </summary>
        [UnityTest, Order(11)]
        public IEnumerator Level9_A3_3Body_10Frames_DisposeClean()
        {
            CreateWorld();
            AddCircle((FP)(-20), (FP)5, FP.One);
            AddCircle((FP)20, (FP)5, FP.One);
            AddCircle(FP.Zero, (FP)30, FP.One);

            FP dt = FP.FromFloat(0.016f);
            for (int i = 0; i < 10; i++)
            {
                _world.Step(dt);
                yield return null;
            }

            UnityEngine.Debug.Log("[HeapDiag] Level9_A3: 3 Body 10 帧 — 通过");
        }

        /// <summary>
        /// Level 9_A4: 1 Body, 15 帧。二分帧数。
        /// </summary>
        [UnityTest, Order(12)]
        public IEnumerator Level9_A4_1Body_15Frames_DisposeClean()
        {
            CreateWorld();
            AddCircle(FP.Zero, (FP)5, FP.One);

            FP dt = FP.FromFloat(0.016f);
            for (int i = 0; i < 15; i++)
            {
                _world.Step(dt);
                yield return null;
            }

            UnityEngine.Debug.Log("[HeapDiag] Level9_A4: 1 Body 15 帧 — 通过");
        }

        /// <summary>
        /// Level 9_A5: 1 Body, 20 帧。
        /// </summary>
        [UnityTest, Order(13)]
        public IEnumerator Level9_A5_1Body_20Frames_DisposeClean()
        {
            CreateWorld();
            AddCircle(FP.Zero, (FP)5, FP.One);

            FP dt = FP.FromFloat(0.016f);
            for (int i = 0; i < 20; i++)
            {
                _world.Step(dt);
                yield return null;
            }

            UnityEngine.Debug.Log("[HeapDiag] Level9_A5: 1 Body 20 帧 — 通过");
        }

        /// <summary>
        /// Level 9_A6: 1 Body, 21 帧。精确定位崩溃帧。
        /// </summary>
        [UnityTest, Order(14)]
        public IEnumerator Level9_A6_1Body_21Frames_DisposeClean()
        {
            CreateWorld();
            AddCircle(FP.Zero, (FP)5, FP.One);

            FP dt = FP.FromFloat(0.016f);
            for (int i = 0; i < 21; i++)
            {
                _world.Step(dt);
                yield return null;
            }

            UnityEngine.Debug.Log("[HeapDiag] Level9_A6: 1 Body 21 帧 — 通过");
        }

        /// <summary>
        /// Level 9_A7: 1 Body, 22 帧。
        /// </summary>
        [UnityTest, Order(15)]
        public IEnumerator Level9_A7_1Body_22Frames_DisposeClean()
        {
            CreateWorld();
            AddCircle(FP.Zero, (FP)5, FP.One);

            FP dt = FP.FromFloat(0.016f);
            for (int i = 0; i < 22; i++)
            {
                _world.Step(dt);
                yield return null;
            }

            UnityEngine.Debug.Log("[HeapDiag] Level9_A7: 1 Body 22 帧 — 通过");
        }

        /// <summary>
        /// Level 9_A8: 1 Body, 23 帧。
        /// </summary>
        [UnityTest, Order(16)]
        public IEnumerator Level9_A8_1Body_23Frames_DisposeClean()
        {
            CreateWorld();
            AddCircle(FP.Zero, (FP)5, FP.One);

            FP dt = FP.FromFloat(0.016f);
            for (int i = 0; i < 23; i++)
            {
                _world.Step(dt);
                yield return null;
            }

            UnityEngine.Debug.Log("[HeapDiag] Level9_A8: 1 Body 23 帧 — 通过");
        }

        /// <summary>
        /// Level 9_A9: 1 Body, 24 帧。
        /// </summary>
        [UnityTest, Order(17)]
        public IEnumerator Level9_A9_1Body_24Frames_DisposeClean()
        {
            CreateWorld();
            AddCircle(FP.Zero, (FP)5, FP.One);

            FP dt = FP.FromFloat(0.016f);
            for (int i = 0; i < 24; i++)
            {
                _world.Step(dt);
                yield return null;
            }

            UnityEngine.Debug.Log("[HeapDiag] Level9_A9: 1 Body 24 帧 — 通过");
        }

        /// <summary>
        /// Level 9_A10: 1 Body, 25 帧 (原始崩溃帧)。
        /// </summary>
        [UnityTest, Order(18)]
        public IEnumerator Level9_A10_1Body_25Frames_DisposeClean()
        {
            CreateWorld();
            AddCircle(FP.Zero, (FP)5, FP.One);

            FP dt = FP.FromFloat(0.016f);
            for (int i = 0; i < 25; i++)
            {
                _world.Step(dt);
                yield return null;
            }

            UnityEngine.Debug.Log("[HeapDiag] Level9_A10: 1 Body 25 帧 — 通过");
        }

        // ════════════════════════════════════════════════════════════════════
        //  Frame21: 第 21 帧逐步骤分解 (20帧正常 + 第21帧逐步)
        // ════════════════════════════════════════════════════════════════════

        /// <summary>
        /// 辅助: 跑 20 帧后准备第 21 帧的帧初始化。
        /// </summary>
        void Run20FramesThenBeginFrame21()
        {
            FP dt = FP.FromFloat(0.016f);
            for (int i = 0; i < 20; i++)
                _world.Step(dt);

            // 第21帧 BeginFrame (复制自 Step 内部逻辑)
            _world.Settings.UpdateDerivedFields(dt);
            _world.Profile.Reset();
            _world.ArchetypeCount = _world.EcsWorld.ArchetypeCount;
            _world.ArchetypesPtr = _world.EcsWorld.GetArchetype(0);

            int totalChunks = 0;
            int xfBitIndex = _world.GatherLookupCache.TransformBitIndex;
            for (int i = 0; i < _world.ArchetypeCount; i++)
            {
                Archetype* arch = &_world.ArchetypesPtr[i];
                if (arch->Signature.Has(xfBitIndex) && arch->CompanionSlotCount > 0)
                    totalChunks += arch->ChunkCount;
            }
            _world.RefitDirtyFlags.ResizeIfNeeded(totalChunks);
            _world.RefitDirtyFlags.ClearAll();
        }

        /// <summary>
        /// Frame21_A: 20帧正常 + 第21帧只跑 BroadPhase。
        /// </summary>
        [UnityTest, Order(19)]
        public IEnumerator Frame21_BroadPhaseOnly_DisposeClean()
        {
            CreateWorld();
            AddCircle(FP.Zero, (FP)5, FP.One);
            Run20FramesThenBeginFrame21();

            BroadPhaseSystem.Execute(ref _world);

            yield return null;
            UnityEngine.Debug.Log("[HeapDiag] Frame21: BroadPhase Only — 通过");
        }

        /// <summary>
        /// Frame21_B: 20帧正常 + 第21帧 BroadPhase + NarrowPhase。
        /// </summary>
        [UnityTest, Order(19)]
        public IEnumerator Frame21_NarrowPhase_DisposeClean()
        {
            CreateWorld();
            AddCircle(FP.Zero, (FP)5, FP.One);
            Run20FramesThenBeginFrame21();

            BroadPhaseSystem.Execute(ref _world);
            NarrowPhaseSystem.Execute(ref _world);

            yield return null;
            UnityEngine.Debug.Log("[HeapDiag] Frame21: +NarrowPhase — 通过");
        }

        /// <summary>
        /// Frame21_C: 20帧正常 + 第21帧 Zone A 完整 (BroadPhase + NarrowPhase + Island)。
        /// </summary>
        [UnityTest, Order(19)]
        public IEnumerator Frame21_ZoneA_DisposeClean()
        {
            CreateWorld();
            AddCircle(FP.Zero, (FP)5, FP.One);
            Run20FramesThenBeginFrame21();

            BroadPhaseSystem.Execute(ref _world);
            NarrowPhaseSystem.Execute(ref _world);
            IslandSystem.Execute(ref _world);

            yield return null;
            UnityEngine.Debug.Log("[HeapDiag] Frame21: +Island — 通过");
        }

        /// <summary>
        /// Frame21_D: 20帧正常 + 第21帧 Zone A + Solver。
        /// </summary>
        [UnityTest, Order(19)]
        public IEnumerator Frame21_Solver_DisposeClean()
        {
            CreateWorld();
            AddCircle(FP.Zero, (FP)5, FP.One);
            Run20FramesThenBeginFrame21();

            BroadPhaseSystem.Execute(ref _world);
            NarrowPhaseSystem.Execute(ref _world);
            IslandSystem.Execute(ref _world);
            JobHandle h = SolverPipeline.Execute(ref _world);
            h.Complete();

            yield return null;
            UnityEngine.Debug.Log("[HeapDiag] Frame21: +Solver — 通过");
        }

        /// <summary>
        /// Frame21_E: 20帧正常 + 第21帧完整 Step。
        /// </summary>
        [UnityTest, Order(19)]
        public IEnumerator Frame21_FullStep_DisposeClean()
        {
            CreateWorld();
            AddCircle(FP.Zero, (FP)5, FP.One);
            Run20FramesThenBeginFrame21();

            PhysicsSystemGroup.Update(ref _world);

            yield return null;
            UnityEngine.Debug.Log("[HeapDiag] Frame21: 完整 Step — 通过");
        }

        // ════════════════════════════════════════════════════════════════════
        //  Level 9B: 多 Body 碰撞但只跑 1 帧
        // ════════════════════════════════════════════════════════════════════

        /// <summary>
        /// Level 9B: 多个紧邻刚体 (会碰撞) 但只执行 1 帧。
        /// 如果崩溃: 第一帧碰撞处理就引入腐蚀。
        /// </summary>
        [UnityTest, Order(20)]
        public IEnumerator Level9B_MultiBodyCollision_1Frame_DisposeClean()
        {
            CreateWorld();
            AddCircle((FP)(-1), (FP)5, FP.One);
            AddCircle((FP)1, (FP)5, FP.One);
            AddCircle(FP.Zero, (FP)8, FP.One);

            _world.Step(FP.FromFloat(0.016f));
            yield return null;

            UnityEngine.Debug.Log("[HeapDiag] Level9B: 多 Body 碰撞 1 帧 — 通过");
        }

        // ════════════════════════════════════════════════════════════════════
        //  Level 9C: 多 Body 碰撞 5 帧
        // ════════════════════════════════════════════════════════════════════

        /// <summary>
        /// Level 9C: 多个紧邻刚体碰撞, 5 帧。
        /// 如果 9B 通过但 9C 崩溃: 碰撞后续帧 (contact update / island merge) 有问题。
        /// </summary>
        [UnityTest, Order(21)]
        public IEnumerator Level9C_MultiBodyCollision_5Frames_DisposeClean()
        {
            CreateWorld();
            AddCircle((FP)(-1), (FP)5, FP.One);
            AddCircle((FP)1, (FP)5, FP.One);
            AddCircle(FP.Zero, (FP)8, FP.One);

            FP dt = FP.FromFloat(0.016f);
            for (int i = 0; i < 5; i++)
            {
                _world.Step(dt);
                yield return null;
            }

            UnityEngine.Debug.Log("[HeapDiag] Level9C: 多 Body 碰撞 5 帧 — 通过");
        }

        // ════════════════════════════════════════════════════════════════════
        //  Level 9D: 多 Body 碰撞 - 逐步骤第一帧
        // ════════════════════════════════════════════════════════════════════

        /// <summary>
        /// Level 9D: 多体碰撞场景, 第一帧只跑 BroadPhase。
        /// 定位碰撞帧中哪一步引入腐蚀。
        /// </summary>
        [UnityTest, Order(22)]
        public IEnumerator Level9D_Collision_BroadPhaseOnly_DisposeClean()
        {
            CreateWorld();
            AddCircle((FP)(-1), (FP)5, FP.One);
            AddCircle((FP)1, (FP)5, FP.One);
            AddCircle(FP.Zero, (FP)8, FP.One);
            BeginFrame();

            BroadPhaseSystem.Execute(ref _world);

            yield return null;
            UnityEngine.Debug.Log("[HeapDiag] Level9D: 碰撞场景 BroadPhase Only — 通过");
        }

        /// <summary>
        /// Level 9E: 多体碰撞场景, 第一帧 BroadPhase + NarrowPhase。
        /// </summary>
        [UnityTest, Order(23)]
        public IEnumerator Level9E_Collision_NarrowPhase_DisposeClean()
        {
            CreateWorld();
            AddCircle((FP)(-1), (FP)5, FP.One);
            AddCircle((FP)1, (FP)5, FP.One);
            AddCircle(FP.Zero, (FP)8, FP.One);
            BeginFrame();

            BroadPhaseSystem.Execute(ref _world);
            NarrowPhaseSystem.Execute(ref _world);

            yield return null;
            UnityEngine.Debug.Log("[HeapDiag] Level9E: 碰撞场景 NarrowPhase — 通过");
        }

        /// <summary>
        /// Level 9F: 多体碰撞场景, 第一帧 Zone A 全部 (#01-#03)。
        /// </summary>
        [UnityTest, Order(24)]
        public IEnumerator Level9F_Collision_ZoneA_DisposeClean()
        {
            CreateWorld();
            AddCircle((FP)(-1), (FP)5, FP.One);
            AddCircle((FP)1, (FP)5, FP.One);
            AddCircle(FP.Zero, (FP)8, FP.One);
            BeginFrame();

            BroadPhaseSystem.Execute(ref _world);
            NarrowPhaseSystem.Execute(ref _world);
            IslandSystem.Execute(ref _world);

            yield return null;
            UnityEngine.Debug.Log("[HeapDiag] Level9F: 碰撞场景 Zone A — 通过");
        }

        /// <summary>
        /// Level 9G: 多体碰撞场景, 第一帧 Zone A + Solver。
        /// </summary>
        [UnityTest, Order(25)]
        public IEnumerator Level9G_Collision_Solver_DisposeClean()
        {
            CreateWorld();
            AddCircle((FP)(-1), (FP)5, FP.One);
            AddCircle((FP)1, (FP)5, FP.One);
            AddCircle(FP.Zero, (FP)8, FP.One);
            BeginFrame();

            BroadPhaseSystem.Execute(ref _world);
            NarrowPhaseSystem.Execute(ref _world);
            IslandSystem.Execute(ref _world);
            JobHandle solverHandle = SolverPipeline.Execute(ref _world);
            solverHandle.Complete();

            yield return null;
            UnityEngine.Debug.Log("[HeapDiag] Level9G: 碰撞场景 Solver — 通过");
        }

        /// <summary>
        /// Level 9H: 多体碰撞场景, 完整单帧 Step。
        /// </summary>
        [UnityTest, Order(26)]
        public IEnumerator Level9H_Collision_FullStep_DisposeClean()
        {
            CreateWorld();
            AddCircle((FP)(-1), (FP)5, FP.One);
            AddCircle((FP)1, (FP)5, FP.One);
            AddCircle(FP.Zero, (FP)8, FP.One);
            BeginFrame();

            PhysicsSystemGroup.Update(ref _world);

            yield return null;
            UnityEngine.Debug.Log("[HeapDiag] Level9H: 碰撞场景完整 Step — 通过");
        }

        // ════════════════════════════════════════════════════════════════════
        //  Level 10: 原始崩溃复现 (多体碰撞 30 帧)
        // ════════════════════════════════════════════════════════════════════

        /// <summary>
        /// Level 10: 原始崩溃复现。多个紧邻刚体碰撞, 30 帧 Step。
        /// </summary>
        [UnityTest, Order(30)]
        public IEnumerator Level10_OriginalCrash_MultiBodyCollision30Frames()
        {
            CreateWorld();
            AddCircle((FP)(-1), (FP)5, FP.One);
            AddCircle((FP)1, (FP)5, FP.One);
            AddCircle(FP.Zero, (FP)8, FP.One);

            FP dt = FP.FromFloat(0.016f);
            for (int i = 0; i < 30; i++)
            {
                _world.Step(dt);
                yield return null;
            }

            UnityEngine.Debug.Log("[HeapDiag] Level10: 多 Body 碰撞 30 帧 — 通过");
        }
    }
}

