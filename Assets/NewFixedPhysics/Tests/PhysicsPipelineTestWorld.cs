using System;
using System.IO;
using CustomECS;
using NUnit.Framework;
using Unity.Collections.LowLevel.Unsafe;
using UnityEngine;

namespace CustomECS.Physics.Tests
{
    public static unsafe class PhysicsPipelineTestWorld
    {
        public static readonly FP TestDt = (FP)0.016m;

        /// <summary>
        /// 在调用方提供的 ref 位置原地初始化一个空物理世界 (4×4 网格)。
        /// 使用 CreateInPlace 确保 Schema* 指向最终地址, 避免 struct 拷贝导致悬空。
        /// </summary>
        /// <param name="world">待初始化的 PhysicsWorld 引用 (初始化后不可移动)</param>
        /// <param name="enableContinuous">是否启用 CCD 连续碰撞检测</param>
        /// <param name="enableSleep">是否启用休眠系统</param>
        public static void CreateEmptyWorld(
            ref PhysicsWorld world,
            bool enableContinuous = true,
            bool enableSleep = true)
        {
            PhysicsSettings settings = PhysicsSettings.Default();
            settings.GridCellSize = 4 << 16;
            settings.GridW = 4;
            settings.GridH = 4;
            settings.EnableContinuous = enableContinuous;
            settings.EnableSleep = enableSleep;
            PhysicsWorld.CreateInPlace(ref world, settings);
        }

        /// <summary>
        /// 在调用方提供的 ref 位置原地初始化包含单个动态圆形刚体的物理世界。
        /// 圆形位于 (posX, posY), 半径为 radius, 质量通过密度和面积自动计算。
        /// </summary>
        /// <param name="world">待初始化的 PhysicsWorld 引用</param>
        /// <param name="posX">初始位置 X</param>
        /// <param name="posY">初始位置 Y</param>
        /// <param name="radius">圆形半径</param>
        /// <param name="density">密度 (默认 1.0)</param>
        /// <param name="enableContinuous">是否启用 CCD</param>
        /// <param name="enableSleep">是否启用休眠</param>
        public static void CreateWorldWithOneCircle(
            ref PhysicsWorld world,
            FP posX, FP posY, FP radius,
            FP density = default,
            bool enableContinuous = true,
            bool enableSleep = true)
        {
            if (density == FP.Zero) density = FP.One;

            CreateEmptyWorld(ref world, enableContinuous, enableSleep);

            AddDynamicCircle(ref world, posX, posY, radius, density,
                FVector2.Zero, FP.Zero, FP.One);
        }

        /// <summary>
        /// 在调用方提供的 ref 位置原地初始化包含单个动态圆形刚体的物理世界,
        /// 同时通过 out 参数返回创建的 Entity。
        /// </summary>
        /// <param name="world">待初始化的 PhysicsWorld 引用</param>
        /// <param name="posX">初始位置 X</param>
        /// <param name="posY">初始位置 Y</param>
        /// <param name="radius">圆形半径</param>
        /// <param name="entity">输出: 创建的 EcsEntity, 可用于后续 ReadComponent</param>
        /// <param name="density">密度 (默认 1.0)</param>
        /// <param name="enableContinuous">是否启用 CCD</param>
        /// <param name="enableSleep">是否启用休眠</param>
        public static void CreateWorldWithOneCircle(
            ref PhysicsWorld world,
            FP posX, FP posY, FP radius,
            out EcsEntity entity,
            FP density = default,
            bool enableContinuous = true,
            bool enableSleep = true)
        {
            if (density == FP.Zero) density = FP.One;

            CreateEmptyWorld(ref world, enableContinuous, enableSleep);

            entity = AddDynamicCircle(ref world, posX, posY, radius, density,
                FVector2.Zero, FP.Zero, FP.One);
        }

        /// <summary>
        /// 在调用方提供的 ref 位置原地初始化包含两个动态圆形刚体的物理世界, 用于碰撞测试。
        /// 刚体 A 在左侧, 刚体 B 在右侧, 均使用相同的半径和密度。
        /// </summary>
        /// <param name="world">待初始化的 PhysicsWorld 引用</param>
        /// <param name="posA">刚体 A 位置</param>
        /// <param name="posB">刚体 B 位置</param>
        /// <param name="radius">两个圆的半径</param>
        /// <param name="density">密度 (默认 1.0)</param>
        /// <param name="velA">刚体 A 初始线速度 (默认零)</param>
        /// <param name="velB">刚体 B 初始线速度 (默认零)</param>
        public static void CreateWorldWithTwoCircles(
            ref PhysicsWorld world,
            FVector2 posA, FVector2 posB, FP radius,
            FP density = default,
            FVector2 velA = default, FVector2 velB = default)
        {
            if (density == FP.Zero) density = FP.One;

            CreateEmptyWorld(ref world);

            AddDynamicCircle(ref world, posA.X, posA.Y, radius, density,
                velA, FP.Zero, FP.One);
            AddDynamicCircle(ref world, posB.X, posB.Y, radius, density,
                velB, FP.Zero, FP.One);
        }

        /// <summary>
        /// 向已有的 PhysicsWorld 中添加一个动态圆形刚体。
        /// 完成全部 ECS Entity 创建、InChunk 组件写入、BodyCold 初始化、Island 链接和 Shape 注册。
        /// </summary>
        /// <param name="world">目标物理世界 (ref, 因为 EcsWorld 可能扩容)</param>
        /// <param name="posX">世界位置 X</param>
        /// <param name="posY">世界位置 Y</param>
        /// <param name="radius">圆形半径 (Q31.32 定点数)</param>
        /// <param name="density">密度, 质量 = density × π × radius²</param>
        /// <param name="linearVel">初始线速度</param>
        /// <param name="angularVel">初始角速度</param>
        /// <param name="gravityScale">重力缩放因子 (1.0 = 标准重力)</param>
        /// <returns>创建的 EcsEntity</returns>
        public static EcsEntity AddDynamicCircle(
            ref PhysicsWorld world,
            FP posX, FP posY, FP radius, FP density,
            FVector2 linearVel, FP angularVel, FP gravityScale)
        {
            // ── 1. 构建 CircleBody 原型签名 (9 组件: 5 Body + 1 Geo + 3 Companion) ──
            var sig = ArchetypeSignature.Of<
                PhysTransform, PhysMotion, PhysMassProps, PhysForceAccum,
                PhysBodyState, CircleGeo_0, ShapeBP_S0, ShapeMat_S0>();
            sig.Set(EcsComponentType<ShapeCold_S0>.BitIndex);

            // ── 2. 创建 Entity ──
            EcsEntity entity = world.EcsWorld.CreateEntity(sig);
            int entityIndex = entity.Index;

            // ── 3. 确保 PhysicsWorld 缓冲区容量足够 ──
            world.EnsureEntityCapacity(entityIndex + 1);

            // ── 4. 刷新 Archetype 指针 (CreateEntity 可能导致扩容) ──
            world.ArchetypeCount = world.EcsWorld.ArchetypeCount;
            world.ArchetypesPtr = world.EcsWorld.GetArchetype(0);
            world.EntityStorePtr = world.EcsWorld.EntityStorePtr;

            // ── 5. 计算质量属性: mass = density × π × r², inertia = 0.5 × m × r² ──
            FP area = FP.Pi * radius * radius;
            FP mass = density * area;
            FP invMass = (mass > FP.Zero) ? (FP.One / mass) : FP.Zero;
            FP inertia = FP.Half * mass * radius * radius;
            FP invInertia = (inertia > FP.Zero) ? (FP.One / inertia) : FP.Zero;

            // ── 6. 写入 InChunk 组件 ──
            world.EcsWorld.SetComponent(entity, new PhysTransform
            {
                PosX = posX.RawValue,
                PosY = posY.RawValue,
                RotC = FP.One.RawValue,
                RotS = FP.Zero.RawValue
            });

            world.EcsWorld.SetComponent(entity, new PhysMotion
            {
                LinVelX = linearVel.X.RawValue,
                LinVelY = linearVel.Y.RawValue,
                AngVel = angularVel.RawValue,
                GravityScale = gravityScale.RawValue
            });

            world.EcsWorld.SetComponent(entity, new PhysMassProps
            {
                InvMass = invMass.RawValue,
                InvInertia = invInertia.RawValue,
                LinDamping = FP.Zero.RawValue,
                AngDamping = FP.Zero.RawValue
            });

            world.EcsWorld.SetComponent(entity, new PhysForceAccum
            {
                ForceX = FP.Zero.RawValue,
                ForceY = FP.Zero.RawValue,
                Torque = FP.Zero.RawValue,
                Pad = 0
            });

            world.EcsWorld.SetComponent(entity, new PhysBodyState
            {
                HalfW = radius.RawValue,
                HalfH = radius.RawValue,
                BodyType = (byte)CustomECS.Physics.BodyType.Dynamic,
                Flags = 0,
                MotionLocks = 0
            });

            world.EcsWorld.SetComponent(entity, new CircleGeo_0
            {
                CenterX = FP.Zero.RawValue,
                CenterY = FP.Zero.RawValue,
                Radius = radius.RawValue,
                RadiusSq = (radius * radius).RawValue
            });

            // ── 7. 初始化 BodyCold SideStore (链表指针全部 -1) ──
            InitBodyCold(ref world, entityIndex, CustomECS.Physics.BodyType.Dynamic, enableSleep: true);

            // ── 8. 分配 Island 并链入 Body ──
            int islandId = world.IslandStore.AllocateIsland();
            fixed (SideStoreBlock* bodyColdPtr = &world.BodyCold)
            {
                world.IslandStore.LinkBody(islandId, entityIndex, bodyColdPtr);
            }

            // ── 9. 构建 Shape 数据并通过 CreateShape 注册 ──
            int radiusQ16 = (int)(radius.RawValue >> 16);

            var shapeBP = new ShapeBP
            {
                ShapeType = (byte)ShapeType.Circle,
                Flags = (byte)(ShapeBPFlags.EnableContactEvents),
                GroupIndex = 0,
                CategoryBits = 0xFFFFFFFF,
                MaskBits = 0xFFFFFFFF,
                LocalMinX = -radiusQ16,
                LocalMinY = -radiusQ16,
                LocalMaxX = radiusQ16,
                LocalMaxY = radiusQ16
            };

            var shapeMat = new ShapeMat
            {
                Friction = ((FP)0.6m).RawValue,
                Restitution = FP.Zero.RawValue,
                RollingResistance = FP.Zero.RawValue,
                TangentSpeed = FP.Zero.RawValue
            };

            int fatMarginQ16 = (int)(world.Settings.FatAABBMargin.RawValue >> 16);
            int posXQ16 = (int)(posX.RawValue >> 16);
            int posYQ16 = (int)(posY.RawValue >> 16);

            var shapeCold = new ShapeCold
            {
                Density = density.RawValue,
                CentroidX = FP.Zero.RawValue,
                CentroidY = FP.Zero.RawValue,
                FatMinX = posXQ16 - radiusQ16 - fatMarginQ16,
                FatMinY = posYQ16 - radiusQ16 - fatMarginQ16,
                FatMaxX = posXQ16 + radiusQ16 + fatMarginQ16,
                FatMaxY = posYQ16 + radiusQ16 + fatMarginQ16,
                CellTrackerId = -1,
                Revision = 1,
                Pad = 0,
                UserData = 0,
                UserId = 0
            };

            world.CreateShape(entityIndex, 0, in shapeBP, in shapeMat, in shapeCold);

            return entity;
        }

        /// <summary>
        /// 初始化指定 EntityIndex 处的 BodyCold SoA 字段。
        /// 将 island 链表指针、边链表头全部设为 -1 (NullIndex), 并写入 bodyType 和 sleep 标志。
        /// </summary>
        /// <param name="world">物理世界引用</param>
        /// <param name="entityIndex">Entity 索引</param>
        /// <param name="bodyType">刚体类型 (Dynamic / Kinematic / Static)</param>
        /// <param name="enableSleep">是否允许该刚体休眠</param>
        static void InitBodyCold(ref PhysicsWorld world, int entityIndex,
            BodyType bodyType, bool enableSleep)
        {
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

                byte coldFlags = enableSleep ? (byte)BodyColdFlags.EnableSleep : (byte)0;
                ((byte*)bc->GetArrayRaw(BodyColdFields.Flags))[entityIndex] = coldFlags;
                ((byte*)bc->GetArrayRaw(BodyColdFields.ColdBodyType))[entityIndex] = (byte)bodyType;
                ((ulong*)bc->GetArrayRaw(BodyColdFields.UserData))[entityIndex] = 0;

                byte* noCollidePtr = (byte*)bc->GetArrayRaw(BodyColdFields.NoCollideBodyIds);
                UnsafeUtility.MemSet(noCollidePtr + entityIndex * 16, 0xFF, 16);
            }
        }

        /// <summary>
        /// 模拟帧开始: 更新时间步长派生字段、重置 Profile、刷新 Archetype 指针、清除脏标记。
        /// 调用后可安全执行管线各步骤。
        /// </summary>
        /// <param name="world">物理世界引用</param>
        public static void BeginFrame(ref PhysicsWorld world)
        {
            world.Settings.UpdateDerivedFields(TestDt);
            world.Profile.Reset();
            world.ArchetypeCount = world.EcsWorld.ArchetypeCount;
            world.ArchetypesPtr = world.EcsWorld.GetArchetype(0);

            int chunkCount = CountPhysicsChunks(ref world);
            world.RefitDirtyFlags.ResizeIfNeeded(chunkCount);
            world.RefitDirtyFlags.ClearAll();
        }

        /// <summary>
        /// 释放 PhysicsWorld 占用的所有非托管资源。
        /// </summary>
        /// <param name="world">要释放的物理世界引用</param>
        public static void Dispose(ref PhysicsWorld world)
        {
            world.Dispose();
        }

        /// <summary>
        /// 统计包含 PhysTransform 且有 Companion Slot 的 Archetype 拥有的 Chunk 总数。
        /// 用于 RefitDirtyFlags 容量预分配。
        /// </summary>
        /// <param name="world">物理世界引用</param>
        /// <returns>物理相关 Chunk 总数</returns>
        public static int CountPhysicsChunks(ref PhysicsWorld world)
        {
            int total = 0;
            int xfBitIndex = world.GatherLookupCache.TransformBitIndex;

            for (int i = 0; i < world.ArchetypeCount; i++)
            {
                Archetype* arch = &world.ArchetypesPtr[i];
                if (arch->Signature.Has(xfBitIndex) && arch->CompanionSlotCount > 0)
                    total += arch->ChunkCount;
            }

            return total;
        }

        /// <summary>
        /// 读取 Assets 目录下指定相对路径的源码文件文本内容。
        /// 用于验证代码结构的测试 (如 AssertContainsInOrder)。
        /// </summary>
        /// <param name="relativePathUnderAssets">相对于 Assets 目录的路径 (使用 '/' 分隔)</param>
        /// <returns>文件完整文本内容</returns>
        public static string ReadAssetText(string relativePathUnderAssets)
        {
            string normalized = relativePathUnderAssets.Replace('/', Path.DirectorySeparatorChar);
            string path = Path.Combine(Application.dataPath, normalized);
            Assert.That(File.Exists(path), Is.True, $"Missing asset source: {path}");
            return File.ReadAllText(path);
        }

        /// <summary>
        /// 断言源码文本中按顺序包含指定的关键字序列。
        /// 每个关键字必须在前一个之后出现, 用于验证管线步骤的代码执行顺序。
        /// </summary>
        /// <param name="source">要搜索的源码文本</param>
        /// <param name="tokens">按顺序排列的关键字</param>
        public static void AssertContainsInOrder(string source, params string[] tokens)
        {
            int cursor = 0;
            foreach (string token in tokens)
            {
                int index = source.IndexOf(token, cursor, StringComparison.Ordinal);
                Assert.That(index, Is.GreaterThanOrEqualTo(0), $"Missing or out-of-order token: {token}");
                cursor = index + token.Length;
            }
        }
    }
}
