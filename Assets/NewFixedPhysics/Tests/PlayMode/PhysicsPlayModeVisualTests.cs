// ═══════════════════════════════════════════════════════════════════════════════
// PhysicsPlayModeVisualTests.cs
// 功能概述: Play Mode 可视化物理测试。在运行时场景中创建 GameObject 同步显示物理刚体位置,
//          通过 UnityTest (IEnumerator) 驱动多帧物理步进, 验证积分和碰撞行为的同时
//          在 Game 视图中提供实时可视化反馈。
// 使用方式: Unity Test Runner → PlayMode 标签页 → 选中测试 → Run
// ═══════════════════════════════════════════════════════════════════════════════

using System.Collections;
using System.Collections.Generic;
using CustomECS;
using CustomECS.Physics;
using NUnit.Framework;
using Unity.Collections.LowLevel.Unsafe;
using UnityEngine;
using UnityEngine.TestTools;

namespace CustomECS.Physics.PlayModeTests
{
    /// <summary>
    /// Play Mode 可视化物理测试类。每个 [UnityTest] 方法创建临时场景,
    /// 生成圆形 LineRenderer 跟随物理刚体运动, 多帧步进后验证结果。
    /// <para>PhysicsWorld 通过 CreateInPlace 原地初始化在 class 字段上,
    /// Schema* 指针始终指向自身字段地址, 无需非托管堆分配。</para>
    /// <para>测试结束后自动清理所有 GameObject 和 PhysicsWorld 资源。</para>
    /// </summary>
    [TestFixture]
    public unsafe class PhysicsPlayModeVisualTests
    {
        /// <summary>
        /// PhysicsWorld 实例 (class 字段地址稳定)。
        /// 通过 CreateInPlace 原地初始化, Schema* 直接指向此字段内的 Schema 成员。
        /// </summary>
        PhysicsWorld _world;
        bool _worldCreated;
        List<EcsEntity> _entities = new List<EcsEntity>();
        List<GameObject> _visuals = new List<GameObject>();
        Camera _camera;

        static readonly FP TestDt = FP.FromFloat(0.016f);

        /// <summary>
        /// 每个测试前的初始化: 创建正交相机, 清空追踪列表。
        /// </summary>
        [SetUp]
        public void SetUp()
        {
            _entities.Clear();
            _visuals.Clear();
            _worldCreated = false;

            var camObj = new GameObject("TestCamera");
            _camera = camObj.AddComponent<Camera>();
            _camera.orthographic = true;
            _camera.orthographicSize = 15f;
            _camera.transform.position = new Vector3(0, 5, -10);
            _camera.backgroundColor = new Color(0.1f, 0.1f, 0.15f);
        }

        /// <summary>
        /// 每个测试后的清理: 销毁所有 visual GameObject, 释放 PhysicsWorld, 移除相机。
        /// </summary>
        [TearDown]
        public void TearDown()
        {
            foreach (var go in _visuals)
            {
                if (go != null) Object.Destroy(go);
            }
            _visuals.Clear();

            if (_camera != null)
            {
                Object.Destroy(_camera.gameObject);
                _camera = null;
            }

            if (_worldCreated)
            {
                try { _world.Dispose(); } catch { }
                _world = default;
                _worldCreated = false;
            }
        }

        // ════════════════════════════════════════════════════════════════════
        //  Play Mode 可视化测试
        // ════════════════════════════════════════════════════════════════════

        [UnityTest]
        public IEnumerator Visual_SingleCircle_FallsUnderGravity()
        {
            /// <summary>
            /// 可视化测试: 单个圆形刚体在重力下自由落体。
            /// 在 Game 视图中能看到绿色圆圈从高处下落。
            /// 运行 60 帧 (约 1 秒) 后验证 Y 坐标减小。
            /// </summary>
            CreatePhysicsWorld();

            FP startY = (FP)10;
            EcsEntity entity = AddCircleBody(FP.Zero, startY, FP.One, Color.green);

            int stepCount = 60;
            for (int i = 0; i < stepCount; i++)
            {
                StepAndSync();
                yield return null;
            }

            PhysTransform xf = _world.EcsWorld.ReadComponent<PhysTransform>(entity);
            FP endY = FP.FromRaw(xf.PosY);

            Assert.That((float)endY, Is.LessThan((float)startY),
                $"重力落体: 期望 endY < {(float)startY}, 实际 endY = {(float)endY}");
        }

        [UnityTest]
        public IEnumerator Visual_ThreeCircles_FallIndependently()
        {
            /// <summary>
            /// 可视化测试: 三个不同位置的圆形刚体同时自由落体。
            /// 在 Game 视图中能看到三个彩色圆圈同步下落。
            /// 运行 90 帧后验证所有刚体的 Y 坐标均减小。
            /// </summary>
            CreatePhysicsWorld();

            FP startY = (FP)12;
            EcsEntity e1 = AddCircleBody((FP)(-3), startY, FP.One, Color.green);
            EcsEntity e2 = AddCircleBody(FP.Zero, startY, (FP)1.5m, Color.cyan);
            EcsEntity e3 = AddCircleBody((FP)3, startY, FP.Half, Color.yellow);

            int stepCount = 90;
            for (int i = 0; i < stepCount; i++)
            {
                StepAndSync();
                yield return null;
            }

            PhysTransform xf1 = _world.EcsWorld.ReadComponent<PhysTransform>(e1);
            PhysTransform xf2 = _world.EcsWorld.ReadComponent<PhysTransform>(e2);
            PhysTransform xf3 = _world.EcsWorld.ReadComponent<PhysTransform>(e3);

            Assert.That((float)FP.FromRaw(xf1.PosY), Is.LessThan((float)startY), "Body 1 应下落");
            Assert.That((float)FP.FromRaw(xf2.PosY), Is.LessThan((float)startY), "Body 2 应下落");
            Assert.That((float)FP.FromRaw(xf3.PosY), Is.LessThan((float)startY), "Body 3 应下落");
        }

        [UnityTest]
        public IEnumerator Visual_TwoCircles_ApartNoCollision()
        {
            /// <summary>
            /// 可视化测试: 两个相距甚远的圆在同一高度自由落体。
            /// 在 Game 视图中能看到两个圆平行下落, 互不影响。
            /// 验证它们的 X 坐标保持不变 (无水平碰撞力)。
            /// </summary>
            CreatePhysicsWorld();

            FP y = (FP)8;
            FP leftX = (FP)(-5);
            FP rightX = (FP)5;
            EcsEntity eLeft = AddCircleBody(leftX, y, FP.One, Color.red);
            EcsEntity eRight = AddCircleBody(rightX, y, FP.One, Color.blue);

            int stepCount = 60;
            for (int i = 0; i < stepCount; i++)
            {
                StepAndSync();
                yield return null;
            }

            PhysTransform xfL = _world.EcsWorld.ReadComponent<PhysTransform>(eLeft);
            PhysTransform xfR = _world.EcsWorld.ReadComponent<PhysTransform>(eRight);

            float endLeftX = (float)FP.FromRaw(xfL.PosX);
            float endRightX = (float)FP.FromRaw(xfR.PosX);

            Assert.That(endLeftX, Is.EqualTo((float)leftX).Within(0.01f),
                $"左侧圆 X 应不变, 期望 {(float)leftX}, 实际 {endLeftX}");
            Assert.That(endRightX, Is.EqualTo((float)rightX).Within(0.01f),
                $"右侧圆 X 应不变, 期望 {(float)rightX}, 实际 {endRightX}");
        }

        // ════════════════════════════════════════════════════════════════════
        //  内部工具方法
        // ════════════════════════════════════════════════════════════════════

        /// <summary>
        /// 通过 CreateInPlace 在 class 字段上原地初始化 PhysicsWorld。
        /// Schema* 直接指向 _world 字段内的 Schema 成员, 无悬空指针风险。
        /// </summary>
        void CreatePhysicsWorld()
        {
            if (_worldCreated) return;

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
        /// 添加一个动态圆形刚体并创建对应的可视化 GameObject。
        /// 通过 ref _world 操作, 不产生 struct 拷贝。
        /// </summary>
        /// <param name="posX">初始 X 坐标</param>
        /// <param name="posY">初始 Y 坐标</param>
        /// <param name="radius">半径</param>
        /// <param name="color">圆形颜色</param>
        /// <returns>创建的 EcsEntity</returns>
        EcsEntity AddCircleBody(FP posX, FP posY, FP radius, Color color)
        {
            ref PhysicsWorld world = ref _world;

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

            FP density = FP.One;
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
                LinVelX = 0, LinVelY = 0, AngVel = 0,
                GravityScale = FP.One.RawValue
            });
            world.EcsWorld.SetComponent(entity, new PhysMassProps
            {
                InvMass = invMass.RawValue, InvInertia = invInertia.RawValue,
                LinDamping = 0, AngDamping = 0
            });
            world.EcsWorld.SetComponent(entity, new PhysForceAccum
            {
                ForceX = 0, ForceY = 0, Torque = 0, Pad = 0
            });
            world.EcsWorld.SetComponent(entity, new PhysBodyState
            {
                HalfW = radius.RawValue, HalfH = radius.RawValue,
                BodyType = (byte)CustomECS.Physics.BodyType.Dynamic,
                Flags = 0, MotionLocks = 0
            });
            world.EcsWorld.SetComponent(entity, new CircleGeo_0
            {
                CenterX = 0, CenterY = 0,
                Radius = radius.RawValue,
                RadiusSq = (radius * radius).RawValue
            });

            InitBodyCold(ref world, entityIndex, CustomECS.Physics.BodyType.Dynamic);

            int islandId = world.IslandStore.AllocateIsland();
            fixed (SideStoreBlock* bodyColdPtr = &_world.BodyCold)
            {
                world.IslandStore.LinkBody(islandId, entityIndex, bodyColdPtr);
            }

            int radiusQ16 = (int)(radius.RawValue >> 16);
            int fatQ16 = (int)(world.Settings.FatAABBMargin.RawValue >> 16);
            int pxQ16 = (int)(posX.RawValue >> 16);
            int pyQ16 = (int)(posY.RawValue >> 16);

            world.CreateShape(entityIndex, 0,
                new ShapeBP
                {
                    ShapeType = (byte)ShapeType.Circle,
                    Flags = (byte)ShapeBPFlags.EnableContactEvents,
                    GroupIndex = 0, CategoryBits = 0xFFFFFFFF, MaskBits = 0xFFFFFFFF,
                    LocalMinX = -radiusQ16, LocalMinY = -radiusQ16,
                    LocalMaxX = radiusQ16, LocalMaxY = radiusQ16
                },
                new ShapeMat
                {
                    Friction = ((FP)0.6m).RawValue, Restitution = 0,
                    RollingResistance = 0, TangentSpeed = 0
                },
                new ShapeCold
                {
                    Density = density.RawValue, CentroidX = 0, CentroidY = 0,
                    FatMinX = pxQ16 - radiusQ16 - fatQ16,
                    FatMinY = pyQ16 - radiusQ16 - fatQ16,
                    FatMaxX = pxQ16 + radiusQ16 + fatQ16,
                    FatMaxY = pyQ16 + radiusQ16 + fatQ16,
                    CellTrackerId = -1, Revision = 1, Pad = 0,
                    UserData = 0, UserId = 0
                });

            _entities.Add(entity);

            GameObject visual = CreateCircleVisual(
                (float)posX, (float)posY, (float)radius, color,
                $"Body_{entityIndex}");
            _visuals.Add(visual);

            return entity;
        }

        /// <summary>
        /// 初始化 BodyCold SideStore (链表指针全部 -1)。通过 ref 操作避免 struct 拷贝。
        /// </summary>
        static void InitBodyCold(ref PhysicsWorld world, int entityIndex, BodyType bodyType)
        {
            SideStoreBlock* bc = (SideStoreBlock*)UnsafeUtility.AddressOf(ref world.BodyCold);

            ((int*)bc->GetArrayRaw(BodyColdFields.IslandId))[entityIndex] = -1;
            ((int*)bc->GetArrayRaw(BodyColdFields.IslandPrev))[entityIndex] = -1;
            ((int*)bc->GetArrayRaw(BodyColdFields.IslandNext))[entityIndex] = -1;
            ((int*)bc->GetArrayRaw(BodyColdFields.HeadContactKey))[entityIndex] = -1;
            ((int*)bc->GetArrayRaw(BodyColdFields.HeadJointKey))[entityIndex] = -1;
            ((int*)bc->GetArrayRaw(BodyColdFields.ContactCount))[entityIndex] = 0;
            ((int*)bc->GetArrayRaw(BodyColdFields.JointCount))[entityIndex] = 0;
            ((long*)bc->GetArrayRaw(BodyColdFields.LocalCenterX))[entityIndex] = 0;
            ((long*)bc->GetArrayRaw(BodyColdFields.LocalCenterY))[entityIndex] = 0;
            ((long*)bc->GetArrayRaw(BodyColdFields.SleepTime))[entityIndex] = 0;
            ((long*)bc->GetArrayRaw(BodyColdFields.SleepThreshold))[entityIndex] = 0;
            ((byte*)bc->GetArrayRaw(BodyColdFields.Flags))[entityIndex] = (byte)BodyColdFlags.EnableSleep;
            ((byte*)bc->GetArrayRaw(BodyColdFields.ColdBodyType))[entityIndex] = (byte)bodyType;
            ((ulong*)bc->GetArrayRaw(BodyColdFields.UserData))[entityIndex] = 0;

            byte* noCollide = (byte*)bc->GetArrayRaw(BodyColdFields.NoCollideBodyIds);
            UnsafeUtility.MemSet(noCollide + entityIndex * 16, 0xFF, 16);
        }

        /// <summary>
        /// 执行一次物理步进, 然后同步所有可视化 GameObject 的位置和旋转到物理状态。
        /// </summary>
        void StepAndSync()
        {
            if (!_worldCreated) return;

            _world.Step(TestDt);

            for (int i = 0; i < _entities.Count; i++)
            {
                if (i >= _visuals.Count || _visuals[i] == null) continue;

                try
                {
                    PhysTransform xf = _world.EcsWorld.ReadComponent<PhysTransform>(_entities[i]);
                    float px = (float)FP.FromRaw(xf.PosX);
                    float py = (float)FP.FromRaw(xf.PosY);
                    float rc = (float)FP.FromRaw(xf.RotC);
                    float rs = (float)FP.FromRaw(xf.RotS);
                    float angle = Mathf.Atan2(rs, rc) * Mathf.Rad2Deg;

                    _visuals[i].transform.position = new Vector3(px, py, 0);
                    _visuals[i].transform.rotation = Quaternion.Euler(0, 0, angle);
                }
                catch { }
            }
        }

        /// <summary>
        /// 创建一个表示圆形刚体的 GameObject (LineRenderer 圆形 + 方向指示)。
        /// </summary>
        /// <param name="x">初始 X 坐标</param>
        /// <param name="y">初始 Y 坐标</param>
        /// <param name="radius">半径</param>
        /// <param name="color">圆形颜色</param>
        /// <param name="name">GameObject 名称</param>
        /// <returns>创建的 GameObject</returns>
        static GameObject CreateCircleVisual(float x, float y, float radius, Color color, string name)
        {
            var go = new GameObject(name);
            go.transform.position = new Vector3(x, y, 0);

            var lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = false;
            lr.loop = true;
            lr.startWidth = 0.05f;
            lr.endWidth = 0.05f;
            lr.material = new Material(Shader.Find("Sprites/Default"));
            lr.startColor = color;
            lr.endColor = color;

            int segments = 32;
            lr.positionCount = segments;
            for (int i = 0; i < segments; i++)
            {
                float a = 2f * Mathf.PI * i / segments;
                lr.SetPosition(i, new Vector3(
                    Mathf.Cos(a) * radius,
                    Mathf.Sin(a) * radius, 0));
            }

            var dirObj = new GameObject("Direction");
            dirObj.transform.SetParent(go.transform, false);
            var dirLr = dirObj.AddComponent<LineRenderer>();
            dirLr.useWorldSpace = false;
            dirLr.startWidth = 0.03f;
            dirLr.endWidth = 0.03f;
            dirLr.material = new Material(Shader.Find("Sprites/Default"));
            dirLr.startColor = Color.red;
            dirLr.endColor = Color.red;
            dirLr.positionCount = 2;
            dirLr.SetPosition(0, Vector3.zero);
            dirLr.SetPosition(1, new Vector3(radius, 0, 0));

            return go;
        }
    }
}
