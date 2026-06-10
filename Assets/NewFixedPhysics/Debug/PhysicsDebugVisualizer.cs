// ═══════════════════════════════════════════════════════════════════════════════
// PhysicsDebugVisualizer.cs
// 功能概述: 物理引擎可视化调试组件。在 Scene/Game 视图中用 Gizmos 渲染刚体位置、速度、
//          AABB 和碰撞信息, 并在 FixedUpdate 中驱动物理世界步进。
//          支持场景编辑器中实时预览和运行时调试。
// 使用方式: 在场景中创建空 GameObject, 挂载此脚本, 配置参数后进入 Play Mode。
// ═══════════════════════════════════════════════════════════════════════════════

using System;
using System.Collections.Generic;
using CustomECS;
using CustomECS.Physics;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Jobs;
using UnityEngine;

namespace CustomECS.Physics.Debug
{
    /// <summary>
    /// 物理引擎可视化调试组件。挂载到任意 GameObject 上即可在 Play Mode 中
    /// 自动创建物理世界、添加测试刚体、执行物理步进, 并通过 Gizmos 渲染可视化信息。
    /// <para>功能:</para>
    /// <para>- 自动创建 PhysicsWorld 并添加可配置数量的圆形刚体</para>
    /// <para>- FixedUpdate 驱动物理步进</para>
    /// <para>- Gizmos 渲染: 刚体圆形轮廓、速度箭头、AABB 包围盒、旋转方向线</para>
    /// <para>- OnGUI 实时显示物理统计信息 (fps, body count, island count 等)</para>
    /// </summary>
    public unsafe class PhysicsDebugVisualizer : MonoBehaviour
    {
        [Header("Physics Settings Config")]
        [Tooltip("Optional ScriptableObject asset. When assigned, it overrides the inline world settings below.")]
        [SerializeField] PhysicsSettingsConfig settingsConfig;

        // ════════════════════════════════════════════════════════════════════
        //  Inspector 可配置参数
        // ════════════════════════════════════════════════════════════════════

        [Header("世界设置")]
        [Tooltip("网格单元大小 (整数部分, 内部左移 16 位转为 Q16.16)")]
        [SerializeField] int gridCellSize = 4;

        [Tooltip("网格宽度 (单元数)")]
        [SerializeField] int gridW = 8;

        [Tooltip("网格高度 (单元数)")]
        [SerializeField] int gridH = 8;

        [Header("测试刚体")]
        [Tooltip("要创建的圆形刚体数量")]
        [SerializeField] int circleCount = 3;

        [Tooltip("圆形半径")]
        [SerializeField] float circleRadius = 1f;

        [Tooltip("刚体密度")]
        [SerializeField] float density = 1f;

        [Tooltip("刚体之间的水平间距")]
        [SerializeField] float spacing = 3f;

        [Tooltip("初始高度")]
        [SerializeField] float startHeight = 10f;

        [Header("物理参数")]
        [Tooltip("固定时间步长 (秒)")]
        [SerializeField] float fixedDt = 0.016f;

        [Tooltip("是否启用连续碰撞检测")]
        [SerializeField] bool enableCCD = true;

        [Tooltip("是否启用休眠系统")]
        [SerializeField] bool enableSleep = true;

        [Header("可视化设置")]
        [Tooltip("显示刚体轮廓")]
        [SerializeField] bool showBodies = true;

        [Tooltip("显示速度箭头")]
        [SerializeField] bool showVelocity = true;

        [Tooltip("显示 AABB 包围盒")]
        [SerializeField] bool showAABB = true;

        [Tooltip("显示旋转方向")]
        [SerializeField] bool showRotation = true;

        [Tooltip("显示统计信息 (OnGUI)")]
        [SerializeField] bool showStats = true;

        [Tooltip("速度箭头缩放因子")]
        [SerializeField] float velocityScale = 0.1f;

        [Header("颜色设置")]
        [SerializeField] Color bodyColor = Color.green;
        [SerializeField] Color velocityColor = Color.yellow;
        [SerializeField] Color aabbColor = new Color(0.5f, 0.5f, 1f, 0.3f);
        [SerializeField] Color rotationColor = Color.red;
        [SerializeField] Color sleepingColor = Color.gray;
        static readonly Color GridColor = new Color(1f, 0.88f, 0.05f, 0.45f);
        const float GridLineWidthPixels = 0.5f;

        // ════════════════════════════════════════════════════════════════════
        //  内部状态
        // ════════════════════════════════════════════════════════════════════

        PhysicsWorld _world;
        bool _worldCreated;
        List<EcsEntity> _trackedEntities = new List<EcsEntity>();
        int _frameCount;
        float _statsUpdateTimer;
        string _statsText = "";
        GUIStyle _guiStyle;

        /// <summary>
        /// 初始化: 创建物理世界并添加测试刚体。
        /// </summary>
        void OnEnable()
        {
            CreateWorld();
            SpawnTestBodies();
        }

        /// <summary>
        /// 销毁: 释放物理世界资源。
        /// </summary>
        void OnDisable()
        {
            DestroyWorld();
        }

        /// <summary>
        /// 固定时间步长更新: 执行一次物理步进。
        /// </summary>
        void FixedUpdate()
        {
            if (!_worldCreated) return;

            try
            {
                _world.Step(FP.FromFloat(fixedDt));
                _frameCount++;
            }
            catch (Exception e)
            {
                UnityEngine.Debug.LogError($"[PhysicsDebugVisualizer] Step failed: {e.Message}\n{e.StackTrace}");
                enabled = false;
            }
        }

        /// <summary>
        /// 绘制 Gizmos: 在 Scene 和 Game 视图中渲染物理刚体的可视化信息。
        /// 包括刚体轮廓、速度箭头、AABB 和旋转方向。
        /// </summary>
        void OnDrawGizmos()
        {
            if (!_worldCreated || !Application.isPlaying) return;

            foreach (var entity in _trackedEntities)
            {
                try
                {
                    DrawBodyGizmos(entity);
                }
                catch
                {
                    // Entity 可能已失效, 跳过
                }
            }

            if (showAABB)
            {
                DrawGridBounds();
            }
        }

        /// <summary>
        /// 在 Game 视图左上角显示物理统计信息。
        /// </summary>
        void OnGUI()
        {
            if (!showStats || !_worldCreated) return;

            if (_guiStyle == null)
            {
                _guiStyle = new GUIStyle(GUI.skin.box)
                {
                    fontSize = 14,
                    alignment = TextAnchor.UpperLeft,
                    richText = true,
                    padding = new RectOffset(8, 8, 4, 4)
                };
                _guiStyle.normal.textColor = Color.white;
            }

            _statsUpdateTimer -= Time.deltaTime;
            if (_statsUpdateTimer <= 0f)
            {
                _statsUpdateTimer = 0.25f;
                _statsText = BuildStatsText();
            }

            GUI.Box(new Rect(10, 10, 360, 200), _statsText, _guiStyle);
        }

        // ════════════════════════════════════════════════════════════════════
        //  世界管理
        // ════════════════════════════════════════════════════════════════════

        /// <summary>
        /// 创建物理世界并初始化所有子系统。
        /// </summary>
        void CreateWorld()
        {
            if (_worldCreated) return;

            PhysicsSettings settings;
            if (settingsConfig != null)
            {
                settings = settingsConfig.ToPhysicsSettings();
            }
            else
            {
                settings = PhysicsSettings.Default();
                settings.GridCellSize = gridCellSize << 16;
                settings.GridW = gridW;
                settings.GridH = gridH;
                settings.EnableContinuous = enableCCD;
                settings.EnableSleep = enableSleep;
            }

            PhysicsWorld.CreateInPlace(ref _world, settings);
            _worldCreated = true;
            _trackedEntities.Clear();
            _frameCount = 0;
        }

        /// <summary>
        /// 安全释放物理世界和所有相关资源。
        /// </summary>
        void DestroyWorld()
        {
            if (!_worldCreated) return;

            try
            {
                _world.Dispose();
            }
            catch (Exception e)
            {
                UnityEngine.Debug.LogWarning($"[PhysicsDebugVisualizer] Dispose warning: {e.Message}");
            }

            _worldCreated = false;
            _trackedEntities.Clear();
        }

        // ════════════════════════════════════════════════════════════════════
        //  测试刚体生成
        // ════════════════════════════════════════════════════════════════════

        /// <summary>
        /// 按配置参数生成测试用的圆形刚体。
        /// 刚体沿 X 轴等距排列, 初始位置在 startHeight 高度。
        /// </summary>
        void SpawnTestBodies()
        {
            if (!_worldCreated) return;

            FP fpRadius = FP.FromFloat(circleRadius);
            FP fpDensity = FP.FromFloat(density);
            float totalWidth = (circleCount - 1) * spacing;
            float startX = -totalWidth / 2f;

            for (int i = 0; i < circleCount; i++)
            {
                float x = startX + i * spacing;
                FP posX = FP.FromFloat(x);
                FP posY = FP.FromFloat(startHeight);

                var sig = ArchetypeSignature.Of<
                    PhysTransform, PhysMotion, PhysMassProps, PhysForceAccum,
                    PhysBodyState, CircleGeo_0, ShapeBP_S0, ShapeMat_S0>();
                sig.Set(EcsComponentType<ShapeCold_S0>.BitIndex);

                EcsEntity entity = _world.EcsWorld.CreateEntity(sig);
                int entityIndex = entity.Index;

                _world.EnsureEntityCapacity(entityIndex + 1);
                _world.ArchetypeCount = _world.EcsWorld.ArchetypeCount;
                _world.ArchetypesPtr = _world.EcsWorld.GetArchetype(0);
                _world.EntityStorePtr = _world.EcsWorld.EntityStorePtr;

                FP area = FP.Pi * fpRadius * fpRadius;
                FP mass = fpDensity * area;
                FP invMass = (mass > FP.Zero) ? (FP.One / mass) : FP.Zero;
                FP inertia = FP.Half * mass * fpRadius * fpRadius;
                FP invInertia = (inertia > FP.Zero) ? (FP.One / inertia) : FP.Zero;

                _world.EcsWorld.SetComponent(entity, new PhysTransform
                {
                    PosX = posX.RawValue, PosY = posY.RawValue,
                    RotC = FP.One.RawValue, RotS = FP.Zero.RawValue
                });

                _world.EcsWorld.SetComponent(entity, new PhysMotion
                {
                    LinVelX = FP.Zero.RawValue, LinVelY = FP.Zero.RawValue,
                    AngVel = FP.Zero.RawValue, GravityScale = FP.One.RawValue
                });

                _world.EcsWorld.SetComponent(entity, new PhysMassProps
                {
                    InvMass = invMass.RawValue, InvInertia = invInertia.RawValue,
                    LinDamping = FP.Zero.RawValue, AngDamping = FP.Zero.RawValue
                });

                _world.EcsWorld.SetComponent(entity, new PhysForceAccum
                {
                    ForceX = 0, ForceY = 0, Torque = 0, Pad = 0
                });

                _world.EcsWorld.SetComponent(entity, new PhysBodyState
                {
                    HalfW = fpRadius.RawValue, HalfH = fpRadius.RawValue,
                    BodyType = (byte)CustomECS.Physics.BodyType.Dynamic,
                    Flags = 0, MotionLocks = 0
                });

                _world.EcsWorld.SetComponent(entity, new CircleGeo_0
                {
                    CenterX = 0, CenterY = 0,
                    Radius = fpRadius.RawValue,
                    RadiusSq = (fpRadius * fpRadius).RawValue
                });

                InitBodyCold(entityIndex, CustomECS.Physics.BodyType.Dynamic);

                int islandId = _world.IslandStore.AllocateIsland();
                fixed (SideStoreBlock* bodyColdPtr = &_world.BodyCold)
                {
                    _world.IslandStore.LinkBody(islandId, entityIndex, bodyColdPtr);
                }

                int radiusQ16 = (int)(fpRadius.RawValue >> 16);
                int fatMarginQ16 = (int)(_world.Settings.FatAABBMargin.RawValue >> 16);
                int pxQ16 = (int)(posX.RawValue >> 16);
                int pyQ16 = (int)(posY.RawValue >> 16);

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
                    Density = fpDensity.RawValue,
                    CentroidX = 0, CentroidY = 0,
                    FatMinX = pxQ16 - radiusQ16 - fatMarginQ16,
                    FatMinY = pyQ16 - radiusQ16 - fatMarginQ16,
                    FatMaxX = pxQ16 + radiusQ16 + fatMarginQ16,
                    FatMaxY = pyQ16 + radiusQ16 + fatMarginQ16,
                    CellTrackerId = -1, Revision = 1, Pad = 0,
                    UserData = 0, UserId = 0
                };

                _world.CreateShape(entityIndex, 0, in shapeBP, in shapeMat, in shapeCold);

                _trackedEntities.Add(entity);
            }

            UnityEngine.Debug.Log($"[PhysicsDebugVisualizer] 已创建 {circleCount} 个圆形刚体");
        }

        /// <summary>
        /// 初始化 BodyCold SideStore 字段 (island 链表指针 = -1, 类型和标志位)。
        /// </summary>
        /// <param name="entityIndex">Entity 索引</param>
        /// <param name="bodyType">刚体类型</param>
        void InitBodyCold(int entityIndex, BodyType bodyType)
        {
            fixed (SideStoreBlock* bc = &_world.BodyCold)
            {
                ((int*)bc->GetArrayRaw(BodyColdFields.IslandId))[entityIndex] = IslandConstants.NullIndex;
                ((int*)bc->GetArrayRaw(BodyColdFields.IslandPrev))[entityIndex] = IslandConstants.NullIndex;
                ((int*)bc->GetArrayRaw(BodyColdFields.IslandNext))[entityIndex] = IslandConstants.NullIndex;
                ((int*)bc->GetArrayRaw(BodyColdFields.HeadContactKey))[entityIndex] = IslandConstants.NullIndex;
                ((int*)bc->GetArrayRaw(BodyColdFields.HeadJointKey))[entityIndex] = IslandConstants.NullIndex;
                ((int*)bc->GetArrayRaw(BodyColdFields.ContactCount))[entityIndex] = 0;
                ((int*)bc->GetArrayRaw(BodyColdFields.JointCount))[entityIndex] = 0;
                ((long*)bc->GetArrayRaw(BodyColdFields.LocalCenterX))[entityIndex] = 0;
                ((long*)bc->GetArrayRaw(BodyColdFields.LocalCenterY))[entityIndex] = 0;
                ((long*)bc->GetArrayRaw(BodyColdFields.SleepTime))[entityIndex] = 0;
                ((long*)bc->GetArrayRaw(BodyColdFields.SleepThreshold))[entityIndex] = 0;
                ((byte*)bc->GetArrayRaw(BodyColdFields.Flags))[entityIndex] = (byte)BodyColdFlags.EnableSleep;
                ((byte*)bc->GetArrayRaw(BodyColdFields.ColdBodyType))[entityIndex] = (byte)bodyType;
                ((ulong*)bc->GetArrayRaw(BodyColdFields.UserData))[entityIndex] = 0;

                byte* noCollidePtr = (byte*)bc->GetArrayRaw(BodyColdFields.NoCollideBodyIds);
                UnsafeUtility.MemSet(noCollidePtr + entityIndex * 16, 0xFF, 16);
            }
        }

        // ════════════════════════════════════════════════════════════════════
        //  Gizmos 渲染
        // ════════════════════════════════════════════════════════════════════

        /// <summary>
        /// 为单个刚体绘制所有启用的 Gizmo 信息。
        /// 读取 ECS 组件获取位置/速度/旋转, 然后用 Gizmos API 渲染。
        /// </summary>
        /// <param name="entity">要绘制的 Entity</param>
        void DrawBodyGizmos(EcsEntity entity)
        {
            PhysTransform xf = _world.EcsWorld.ReadComponent<PhysTransform>(entity);
            PhysMotion motion = _world.EcsWorld.ReadComponent<PhysMotion>(entity);
            PhysBodyState state = _world.EcsWorld.ReadComponent<PhysBodyState>(entity);

            float px = (float)FP.FromRaw(xf.PosX);
            float py = (float)FP.FromRaw(xf.PosY);
            float rc = (float)FP.FromRaw(xf.RotC);
            float rs = (float)FP.FromRaw(xf.RotS);
            float vx = (float)FP.FromRaw(motion.LinVelX);
            float vy = (float)FP.FromRaw(motion.LinVelY);
            float halfW = (float)FP.FromRaw(state.HalfW);
            float halfH = (float)FP.FromRaw(state.HalfH);

            Vector3 pos = new Vector3(px, py, 0);

            if (showBodies)
            {
                Gizmos.color = bodyColor;
                DrawCircle(pos, halfW, 32);
            }

            if (showRotation)
            {
                Gizmos.color = rotationColor;
                Vector3 dir = new Vector3(rc, rs, 0) * halfW;
                Gizmos.DrawLine(pos, pos + dir);
            }

            if (showVelocity)
            {
                float speed = Mathf.Sqrt(vx * vx + vy * vy);
                if (speed > 0.01f)
                {
                    Gizmos.color = velocityColor;
                    Vector3 vel = new Vector3(vx, vy, 0) * velocityScale;
                    Gizmos.DrawLine(pos, pos + vel);
                    DrawArrowHead(pos + vel, vel.normalized, 0.15f);
                }
            }

            if (showAABB)
            {
                Gizmos.color = aabbColor;
                Vector3 size = new Vector3(halfW * 2, halfH * 2, 0);
                Gizmos.DrawWireCube(pos, size);
            }
        }

        /// <summary>
        /// 绘制物理网格的边界范围 (基于 GridW × GridH × GridCellSize)。
        /// </summary>
        void DrawGridBounds()
        {
            float cellSize = _world.BroadPhase.GridCellSize / (float)(1 << 16);
            float w = _world.BroadPhase.GridW * cellSize;
            float h = _world.BroadPhase.GridH * cellSize;

            for (int x = 0; x <= _world.BroadPhase.GridW; x++)
            {
                float px = x * cellSize;
                DrawGridLine(new Vector3(px, 0f, 0f), new Vector3(px, h, 0f));
            }

            for (int y = 0; y <= _world.BroadPhase.GridH; y++)
            {
                float py = y * cellSize;
                DrawGridLine(new Vector3(0f, py, 0f), new Vector3(w, py, 0f));
            }
        }

        static void DrawGridLine(Vector3 a, Vector3 b)
        {
            Gizmos.color = GridColor;
            Gizmos.DrawLine(a, b);

#if UNITY_EDITOR
            UnityEditor.Handles.color = GridColor;
            UnityEditor.Handles.DrawAAPolyLine(GridLineWidthPixels, a, b);
#endif
        }

        /// <summary>
        /// 在 pos 处绘制一个圆形 (由 segments 条线段近似)。
        /// </summary>
        /// <param name="center">圆心位置</param>
        /// <param name="radius">半径</param>
        /// <param name="segments">线段数 (越多越圆滑)</param>
        static void DrawCircle(Vector3 center, float radius, int segments)
        {
            float angleStep = 2f * Mathf.PI / segments;
            Vector3 prev = center + new Vector3(radius, 0, 0);
            for (int i = 1; i <= segments; i++)
            {
                float a = i * angleStep;
                Vector3 next = center + new Vector3(
                    Mathf.Cos(a) * radius,
                    Mathf.Sin(a) * radius, 0);
                Gizmos.DrawLine(prev, next);
                prev = next;
            }
        }

        /// <summary>
        /// 在指定位置绘制箭头头部 (速度方向指示)。
        /// </summary>
        /// <param name="tip">箭头尖端位置</param>
        /// <param name="direction">箭头方向 (归一化)</param>
        /// <param name="size">箭头大小</param>
        static void DrawArrowHead(Vector3 tip, Vector3 direction, float size)
        {
            Vector3 right = new Vector3(-direction.y, direction.x, 0);
            Vector3 left = tip - direction * size + right * size * 0.5f;
            Vector3 rightPt = tip - direction * size - right * size * 0.5f;
            Gizmos.DrawLine(tip, left);
            Gizmos.DrawLine(tip, rightPt);
        }

        // ════════════════════════════════════════════════════════════════════
        //  统计信息
        // ════════════════════════════════════════════════════════════════════

        /// <summary>
        /// 构建物理统计信息文本, 包括帧数、刚体数量、island 数量等。
        /// </summary>
        /// <returns>格式化的统计信息字符串</returns>
        string BuildStatsText()
        {
            if (!_worldCreated) return "World not created";

            int awakeIslands = _world.IslandStore.AwakeIslands.Length;
            int solverBodies = _world.SolverBodyCount;
            PhysicsSettings settings = _world.Settings;

            string firstBodyInfo = "";
            if (_trackedEntities.Count > 0)
            {
                try
                {
                    PhysTransform xf = _world.EcsWorld.ReadComponent<PhysTransform>(_trackedEntities[0]);
                    PhysMotion motion = _world.EcsWorld.ReadComponent<PhysMotion>(_trackedEntities[0]);
                    float py = (float)FP.FromRaw(xf.PosY);
                    float vy = (float)FP.FromRaw(motion.LinVelY);
                    firstBodyInfo = $"\n<color=cyan>Body[0]: Y={py:F3}  VelY={vy:F3}</color>";
                }
                catch { firstBodyInfo = "\n<color=red>Body[0]: read failed</color>"; }
            }

            return $"<b>Physics Debug Visualizer</b>\n" +
                   $"Frame: {_frameCount}  |  dt: {fixedDt:F4}s\n" +
                   $"Bodies: {_trackedEntities.Count}  |  Awake Islands: {awakeIslands}\n" +
                   $"SolverBodyCount: {solverBodies}\n" +
                   $"CCD: {(settings.EnableContinuous ? "ON" : "OFF")}  |  Sleep: {(settings.EnableSleep ? "ON" : "OFF")}\n" +
                   $"Settings: {(settingsConfig != null ? settingsConfig.name : "Inline")}" +
                   firstBodyInfo;
        }
    }
}
