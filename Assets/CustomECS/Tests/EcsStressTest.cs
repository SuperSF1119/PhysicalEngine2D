using System;
using System.Collections.Generic;
using System.Diagnostics;
using CustomECS.Bridge;
using Unity.Burst;
#if UNITY_BURST_EXPERIMENTAL_LOOP_INTRINSICS
using Unity.Burst.CompilerServices;
#endif
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Entities;
using Unity.Jobs;
using Unity.Mathematics;
using Unity.Rendering;
using Unity.Transforms;
using UnityEngine;
using UnityEngine.Rendering;
using Unity.Profiling;
using Debug = UnityEngine.Debug;
using World = Unity.Entities.World;

namespace CustomECS.Tests
{
    // ═══════════════════════════════════════════════════════════════════
    //  压测专用组件
    // ═══════════════════════════════════════════════════════════════════

    /// <summary>
    /// 压测专用 Position 组件。包含 xyz 三轴坐标，12 字节。
    /// 标记 [SoALayout] 后 chunk 内按字段连续排列，利于 SIMD 向量化。
    /// </summary>
    public partial struct BenchPosition : IEcsComponent
    {
        [SoALayout] public float x;
        [SoALayout] public float y;
        [SoALayout] public float z;
    }

    /// <summary>
    /// 压测专用 Velocity 组件。包含 xyz 三轴速度，12 字节。
    /// 标记 [SoALayout] 后 chunk 内按字段连续排列，利于 SIMD 向量化。
    /// </summary>
    public partial struct BenchVelocity : IEcsComponent
    {
        [SoALayout] public float x;
        [SoALayout] public float y;
        [SoALayout] public float z;
    }

    /// <summary>
    /// 压测专用 Rotation 组件。包含三轴欧拉角（弧度）和三轴角速度（弧度/秒），
    /// 共 6 个 float 字段。标记 [SoALayout] 后按字段连续排列，利于 SIMD 向量化。
    /// 每帧由 SoAMoveJob 累加角度，由 PoolSyncSystem 的 GatherTransformsJob 转换为 quaternion 同步到 Unity Entity。
    /// </summary>
    public partial struct BenchRotation : IEcsComponent
    {
        [SoALayout] public float rx;
        [SoALayout] public float ry;
        [SoALayout] public float rz;
        [SoALayout] public float wrx;
        [SoALayout] public float wry;
        [SoALayout] public float wrz;
    }

    /// <summary>
    /// 压测专用 Health 组件。用于测试组件添加/移除引发的 Archetype 迁移。
    /// </summary>
    public struct BenchHealth : IEcsComponent
    {
        public float Value;
    }

    /// <summary>
    /// 压测专用 Damage 组件。用于多组件场景扩展测试。
    /// </summary>
    public struct BenchDamage : IEcsComponent
    {
        public float Value;
    }

    // PoolTag 已移至 CustomECS.Bridge.PoolTag（Bridge 程序集拥有 Unity.Entities 引用）

    // ═══════════════════════════════════════════════════════════════════
    //  压测用 Burst Job
    // ═══════════════════════════════════════════════════════════════════

    /// <summary>
    /// Burst 编译的 SoA 位移 Job：遍历 Chunk 内所有存活实体，
    /// 执行 Position.xyz += Velocity.xyz * DeltaTime。
    /// 利用字段级 SoA 布局让每个 float 列连续排列，Burst 可充分 SIMD 向量化。
    /// </summary>
    [BurstCompile(Debug = true)]
    public unsafe struct SoAMoveJob : IEcsJobChunk
    {
        /// <summary>Position.x 字段在 Chunk 内的字节偏移。</summary>
        public int PosXOff;
        /// <summary>Position.y 字段在 Chunk 内的字节偏移。</summary>
        public int PosYOff;
        /// <summary>Position.z 字段在 Chunk 内的字节偏移。</summary>
        public int PosZOff;
        /// <summary>Velocity.x 字段在 Chunk 内的字节偏移。</summary>
        public int VelXOff;
        /// <summary>Velocity.y 字段在 Chunk 内的字节偏移。</summary>
        public int VelYOff;
        /// <summary>Velocity.z 字段在 Chunk 内的字节偏移。</summary>
        public int VelZOff;
        /// <summary>Rotation.rx 字段在 Chunk 内的字节偏移。</summary>
        public int RotRxOff;
        /// <summary>Rotation.ry 字段在 Chunk 内的字节偏移。</summary>
        public int RotRyOff;
        /// <summary>Rotation.rz 字段在 Chunk 内的字节偏移。</summary>
        public int RotRzOff;
        /// <summary>Rotation.wrx 字段在 Chunk 内的字节偏移。</summary>
        public int RotWrxOff;
        /// <summary>Rotation.wry 字段在 Chunk 内的字节偏移。</summary>
        public int RotWryOff;
        /// <summary>Rotation.wrz 字段在 Chunk 内的字节偏移。</summary>
        public int RotWrzOff;

        /// <summary>模拟的帧间隔时间（秒）。</summary>
        public float DeltaTime;

        /// <summary>
        /// 在单个 Chunk 上执行位移 + 旋转计算。
        /// 使用 BitMaskExpand.ToFloat 将 AliveMask 批量展开为连续 float 数组（SIMD 加速：AVX2/SSE2/Neon），
        /// 消除逐实体位提取的数据依赖链，使主循环可被 Burst 完全自动向量化（4-wide SSE / 8-wide AVX）。
        /// 位移：pos.xyz += vel.xyz * dt * alive
        /// 旋转：rot.rxyz += rot.wrxyz * dt * alive（累加欧拉角）
        /// Loop.ExpectVectorized() 标注确认 Burst 已对主循环进行自动向量化，未向量化时产生编译警告。
        /// </summary>
        public void Execute(in GatheredChunkInfo chunkInfo, int chunkIndex)
        {
            float* px = (float*)(chunkInfo.ChunkBuffer + PosXOff);
            float* py = (float*)(chunkInfo.ChunkBuffer + PosYOff);
            float* pz = (float*)(chunkInfo.ChunkBuffer + PosZOff);
            float* vx = (float*)(chunkInfo.ChunkBuffer + VelXOff);
            float* vy = (float*)(chunkInfo.ChunkBuffer + VelYOff);
            float* vz = (float*)(chunkInfo.ChunkBuffer + VelZOff);
            float* rrx = (float*)(chunkInfo.ChunkBuffer + RotRxOff);
            float* rry = (float*)(chunkInfo.ChunkBuffer + RotRyOff);
            float* rrz = (float*)(chunkInfo.ChunkBuffer + RotRzOff);
            float* wrx = (float*)(chunkInfo.ChunkBuffer + RotWrxOff);
            float* wry = (float*)(chunkInfo.ChunkBuffer + RotWryOff);
            float* wrz = (float*)(chunkInfo.ChunkBuffer + RotWrzOff);
            int hwm = chunkInfo.HighWaterMark;
            float dt = DeltaTime;

            // 使用 BitMaskExpand SIMD 加速批量展开 AliveMask → 连续 float[]（0.0f / 1.0f），
            // 替代逐实体 AliveMaskUtil.IsAlive 的变长位移操作，解除数据依赖链阻塞向量化。
            float* alive = stackalloc float[hwm];
            BitMaskExpand.ToFloat(chunkInfo.AliveMask, alive, hwm);

            for (int i = 0; i < hwm; i++)
            {
#if UNITY_BURST_EXPERIMENTAL_LOOP_INTRINSICS
                Loop.ExpectVectorized();
#endif
                float a = alive[i];
                px[i] += vx[i] * dt * a;
                py[i] += vy[i] * dt * a;
                pz[i] += vz[i] * dt * a;
                rrx[i] += wrx[i] * dt * a;
                rry[i] += wry[i] * dt * a;
                rrz[i] += wrz[i] * dt * a;
            }
        }
    }

    // ═══════════════════════════════════════════════════════════════════
    //  压测面板 MonoBehaviour（统一 World 模式）
    // ═══════════════════════════════════════════════════════════════════

    /// <summary>
    /// Custom ECS 压力测试面板（IMGUI，统一 World 模式）。
    /// 所有测试共享同一个 EcsWorld 实例，更贴近真实游戏运行场景。
    ///
    /// 使用流程：
    ///   1. 设置参数 → 点击「初始化 World」创建世界和初始实体
    ///   2. 点击各项测试按钮，操作在同一个 World 上执行
    ///   3. 状态栏实时显示 World 当前实体数、Archetype 数、Chunk 数
    ///   4. 点击「销毁 World」释放所有资源
    ///
    /// 测试项目（11 项）：
    ///  1. 实体创建（逐个）       2. 实体创建（批量）
    ///  3. 实体销毁               4. 组件添加（Archetype 迁移）
    ///  5. 组件移除（Archetype 迁移） 6. 查询迭代（主线程 Run）
    ///  7. 查询迭代（并行 Job）   8. CommandBuffer 录制 + 回放
    ///  9. 碎片整理              10. 内存压力（多波次创销）
    /// 11. 混合负载（模拟真实帧循环）
    /// </summary>
    public unsafe class EcsStressTest : MonoBehaviour
    {
        // ─── 用户配置 ───

        /// <summary>初始化时创建的实体数量。</summary>
        [SerializeField] private int _initCount = 100000;

        /// <summary>每次测试操作的实体数量（创建/销毁/迁移等）。</summary>
        [SerializeField] private int _opCount = 100000;

        /// <summary>查询迭代的重复次数（取平均值）。</summary>
        [SerializeField] private int _iterRepeats = 100;

        /// <summary>混合负载模拟的帧数。</summary>
        [SerializeField] private int _mixedFrames = 1000;

        // ─── 共享 World 状态 ───

        private EcsWorld _world;
        private EcsEntity* _tracked;
        private int _trackedCount;
        private int _trackedCap;
        private EcsQuery _query;
        private bool _queryCreated;
        private bool _worldReady;
        private ArchetypeSignature _baseSig;
        private int _posXOff, _posYOff, _posZOff;
        private int _velXOff, _velYOff, _velZOff;
        private int _rotRxOff, _rotRyOff, _rotRzOff;
        private int _rotWrxOff, _rotWryOff, _rotWrzOff;

        // ─── Pool Sync 状态 ───

        private bool _poolEnabled = true;
        private bool _continuousSim;
        private Mesh _cubeMesh;
        private Material _cubeMaterial;


        /// <summary>Unity DOTS 模板 Entity（含渲染组件），用于批量 Instantiate。</summary>
        private Entity _cubeTemplate;

        /// <summary>预分配的 Unity Entity 池（1:1 按 chunk slot 顺序映射）。</summary>
        private NativeArray<Entity> _unityPool;
        /// <summary>GatherTransformsJob 的输出缓冲区，PoolSyncSystem 通过 SharedStatic 访问。</summary>
        private NativeArray<LocalTransform> _syncBuffer;
        /// <summary>Pool 当前已分配的大小。</summary>
        private int _poolSize;
        /// <summary>每帧填充的 Chunk 描述符数组（Persistent，指针传入 SharedStatic）。</summary>
        private NativeArray<ChunkSyncDescriptor> _chunkDescs;

        // ─── 混合循环模拟 ───

        // ─── Profiler 标记 ───

        private static readonly ProfilerMarker s_markerSimJob = new ProfilerMarker("EcsStress.SimJob");
        private static readonly ProfilerMarker s_markerBridgeSync = new ProfilerMarker("EcsStress.BridgeSync");
        private static readonly ProfilerMarker s_markerMixedCycle = new ProfilerMarker("EcsStress.MixedCycle");
        private static readonly ProfilerMarker s_markerSpawn = new ProfilerMarker("EcsStress.Spawn");
        private static readonly ProfilerMarker s_markerDespawn = new ProfilerMarker("EcsStress.Despawn");

        /// <summary>混合循环模式开关：每帧增减实体，在初始数量和目标数量之间来回。</summary>
        private bool _mixedCycleEnabled;

        /// <summary>目标实体数量（循环增长到此值后开始减少）。</summary>
        private int _targetCount = 200000;

        /// <summary>每帧增加或减少的实体数量。</summary>
        private int _simStepPerFrame = 1000;

        /// <summary>当前循环方向：true = 正在增长，false = 正在缩减。</summary>
        private bool _simGrowing = true;

        // ─── FPS 统计 ───

        /// <summary>FPS 采样累计时间（秒）。</summary>
        private float _fpsDeltaAccum;
        /// <summary>FPS 采样累计帧数。</summary>
        private int _fpsFrameAccum;
        /// <summary>当前显示的 FPS 值（每 0.5 秒刷新一次）。</summary>
        private float _fpsDisplay;
        /// <summary>当前帧的原始 FPS（1/deltaTime）。</summary>
        private float _fpsInstant;
        /// <summary>当前帧的 deltaTime（毫秒）。</summary>
        private float _frameMsDisplay;

        // ─── UI 状态 ───

        private Vector2 _scrollPos;
        private readonly List<string> _results = new List<string>();
        private string _initCountText;
        private string _opCountText;
        private string _targetCountText;
        private string _simStepText;
        private bool _stylesInited;

        private GUIStyle _titleStyle;
        private GUIStyle _sectionStyle;
        private GUIStyle _goodStyle;
        private GUIStyle _warnStyle;
        private GUIStyle _badStyle;
        private GUIStyle _infoStyle;
        private GUIStyle _statusStyle;
        private GUIStyle _fpsStyle;
        private GUIStyle _fpsLabelStyle;

        // ═══════════════════════════════════════════════════════════════
        //  生命周期
        // ═══════════════════════════════════════════════════════════════

        /// <summary>
        /// 初始化文本框默认值。
        /// </summary>
        private void Awake()
        {
            _initCountText = _initCount.ToString();
            _opCountText = _opCount.ToString();
            _targetCountText = _targetCount.ToString();
            _simStepText = _simStepPerFrame.ToString();
        }

        /// <summary>
        /// 每帧更新 FPS 统计：累计 deltaTime 和帧数，每 0.5 秒刷新一次平均 FPS。
        /// 同时记录瞬时 FPS 和当前帧耗时（毫秒）。
        /// </summary>
        private void UpdateFps()
        {
            float dt = Time.unscaledDeltaTime;
            _fpsInstant = dt > 0f ? 1f / dt : 0f;
            _frameMsDisplay = dt * 1000f;

            _fpsDeltaAccum += dt;
            _fpsFrameAccum++;

            if (_fpsDeltaAccum >= 0.5f)
            {
                _fpsDisplay = _fpsFrameAccum / _fpsDeltaAccum;
                _fpsDeltaAccum = 0f;
                _fpsFrameAccum = 0;
            }
        }

        /// <summary>
        /// 每帧执行：
        ///   1. 连续模拟：ScheduleParallel SimJob（不 Complete，存入 SharedStatic）
        ///   2. 混合循环：需要 Complete SimJob 后再修改 World 结构
        ///   3. 填充 SharedStatic → PoolSyncSystem 异步调度 Gather + Scatter Job
        /// 主线程零阻塞（仅诊断帧和混合循环帧例外）。
        /// </summary>
        private int _diagFrame;
        private void Update()
        {
            UpdateFps();

            if (!_worldReady) return;

            JobHandle simHandle = default;

            if (_continuousSim && _trackedCount > 0)
            {
                s_markerSimJob.Begin();
                RefreshOffsets();
                float dt = Time.deltaTime;

                var simJob = new SoAMoveJob
                {
                    PosXOff = _posXOff, PosYOff = _posYOff, PosZOff = _posZOff,
                    VelXOff = _velXOff, VelYOff = _velYOff, VelZOff = _velZOff,
                    RotRxOff = _rotRxOff, RotRyOff = _rotRyOff, RotRzOff = _rotRzOff,
                    RotWrxOff = _rotWrxOff, RotWryOff = _rotWryOff, RotWrzOff = _rotWrzOff,
                    DeltaTime = dt
                };
                simHandle = _query.ScheduleParallel(simJob, _world);

                ++_diagFrame;
                bool needDiag = _diagFrame % 120 == 0;

                if (needDiag || _mixedCycleEnabled)
                {
                    simHandle.Complete();
                    simHandle = default;
                }

                if (needDiag)
                {
                    var posAfter = _world.ReadComponent<BenchPosition>(_tracked[0]);
                    var vel = _world.ReadComponent<BenchVelocity>(_tracked[0]);
                    Debug.Log($"[Sim] dt={dt:F4} vel=({vel.x:F2},{vel.y:F2},{vel.z:F2}) " +
                              $"pos=({posAfter.x:F2},{posAfter.y:F2},{posAfter.z:F2}) " +
                              $"posOff=({_posXOff},{_posYOff},{_posZOff}) velOff=({_velXOff},{_velYOff},{_velZOff}) " +
                              $"chunks={_query.ChunkCount} alive={_query.TotalAliveCount}");
                }

                s_markerSimJob.End();
            }
            else
            {
                _diagFrame++;
            }

            if (_mixedCycleEnabled && _worldReady)
            {
                s_markerMixedCycle.Begin();
                MixedCycleTick();
                s_markerMixedCycle.End();
            }

            if (_unityPool.IsCreated)
            {
                s_markerBridgeSync.Begin();
                FillSyncSharedState(simHandle);
                s_markerBridgeSync.End();
            }
        }

        /// <summary>
        /// 混合循环每帧执行：根据 _simGrowing 方向增减实体，到达边界后切换方向。
        /// 增长时创建新 Custom ECS 实体并链接 Unity Cube（如果 Bridge 启用）。
        /// 缩减时先解除 Bridge 链接再销毁 Custom ECS 实体。
        /// </summary>
        private void MixedCycleTick()
        {
            if (_simGrowing)
            {
                int toAdd = Math.Min(_simStepPerFrame, _targetCount - _trackedCount);
                if (toAdd <= 0)
                {
                    _simGrowing = false;
                    AddResult($"[Cycle] ↓ 到达目标 {_trackedCount:N0}，开始缩减 → {_initCount:N0}");
                    return;
                }
                EnsureTrackedCapacity(_trackedCount + toAdd);
                SpawnEntities(toAdd);
            }
            else
            {
                int toRemove = Math.Min(_simStepPerFrame, _trackedCount - _initCount);
                if (toRemove <= 0)
                {
                    _simGrowing = true;
                    AddResult($"[Cycle] ↑ 回到初始 {_trackedCount:N0}，开始增长 → {_targetCount:N0}");
                    return;
                }
                DespawnEntities(toRemove);
            }
        }

        /// <summary>
        /// 批量创建指定数量的 Custom ECS 实体（带随机 Position/Velocity），
        /// 如果 Bridge 启用则同时创建 Unity Cube 并建立链接。
        /// </summary>
        /// <param name="count">本帧要创建的实体数量。</param>
        private void SpawnEntities(int count)
        {
            s_markerSpawn.Begin();
            float spread = Mathf.Sqrt(_targetCount) * 1.5f;
            const float PI2 = Mathf.PI * 2f;
            int startIdx = _trackedCount;

            for (int i = 0; i < count; i++)
            {
                _tracked[_trackedCount++] = _world.CreateEntity(_baseSig);
                _world.SetComponent(_tracked[_trackedCount - 1], new BenchPosition
                {
                    x = UnityEngine.Random.Range(-spread, spread),
                    y = UnityEngine.Random.Range(0f, spread * 0.5f),
                    z = UnityEngine.Random.Range(-spread, spread)
                });
                _world.SetComponent(_tracked[_trackedCount - 1], new BenchVelocity
                {
                    x = UnityEngine.Random.Range(-2f, 2f),
                    y = 0f,
                    z = UnityEngine.Random.Range(-2f, 2f)
                });
                _world.SetComponent(_tracked[_trackedCount - 1], new BenchRotation
                {
                    rx = UnityEngine.Random.Range(0f, PI2),
                    ry = UnityEngine.Random.Range(0f, PI2),
                    rz = UnityEngine.Random.Range(0f, PI2),
                    wrx = UnityEngine.Random.Range(-3f, 3f),
                    wry = UnityEngine.Random.Range(-3f, 3f),
                    wrz = UnityEngine.Random.Range(-3f, 3f)
                });
            }

            // Pool Sync 模式下不需要额外链接 Unity Entity —
            // 新实体的 SoA 位置会在下一帧的 PoolSyncSystem 中被 Burst Job 自动同步到对应池位。
            s_markerSpawn.End();
        }

        /// <summary>
        /// 从追踪数组尾部批量销毁指定数量的实体。
        /// 如果 Bridge 启用则先解除链接（同时销毁 Unity Entity）。
        /// </summary>
        /// <param name="count">本帧要销毁的实体数量。</param>
        /// <summary>
        /// 从追踪数组尾部批量销毁指定数量的 Custom ECS 实体。
        /// Pool Sync 模式下无需额外操作 Unity Entity — 销毁后 AliveMask=0，
        /// 下一帧 Burst Job 自动将对应 Unity Entity 位置设为 far。
        /// </summary>
        private void DespawnEntities(int count)
        {
            s_markerDespawn.Begin();
            for (int i = 0; i < count; i++)
            {
                int idx = _trackedCount - 1;
                if (idx < 0) break;
                EcsEntity ce = _tracked[idx];

                if (_world.IsAlive(ce))
                    _world.DestroyEntity(ce);

                _trackedCount--;
            }
            s_markerDespawn.End();
        }

        /// <summary>
        /// MonoBehaviour 销毁时自动释放共享 World 资源。
        /// </summary>
        private void OnDestroy()
        {
            DisposeWorld();
        }

        /// <summary>
        /// 延迟初始化 IMGUI 样式（GUI.skin 仅在 OnGUI 中可用）。
        /// </summary>
        private void InitStyles()
        {
            if (_stylesInited) return;
            _stylesInited = true;

            _titleStyle = new GUIStyle(GUI.skin.box)
            {
                fontSize = 18, fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
            };
            _titleStyle.normal.textColor = Color.white;

            _sectionStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 13, fontStyle = FontStyle.Bold,
            };
            _sectionStyle.normal.textColor = new Color(1f, 0.95f, 0.6f);

            _statusStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 13, fontStyle = FontStyle.Bold,
            };
            _statusStyle.normal.textColor = new Color(0.5f, 1f, 0.7f);

            _goodStyle = new GUIStyle(GUI.skin.label) { richText = true, fontSize = 12 };
            _goodStyle.normal.textColor = new Color(0.4f, 1f, 0.4f);

            _warnStyle = new GUIStyle(GUI.skin.label) { richText = true, fontSize = 12 };
            _warnStyle.normal.textColor = new Color(1f, 0.9f, 0.3f);

            _badStyle = new GUIStyle(GUI.skin.label) { richText = true, fontSize = 12 };
            _badStyle.normal.textColor = new Color(1f, 0.4f, 0.4f);

            _infoStyle = new GUIStyle(GUI.skin.label) { richText = true, fontSize = 12 };
            _infoStyle.normal.textColor = new Color(0.7f, 0.85f, 1f);

            _fpsStyle = new GUIStyle(GUI.skin.box)
            {
                fontSize = 14, fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                padding = new RectOffset(8, 8, 4, 4),
            };
            _fpsStyle.normal.textColor = Color.white;

            _fpsLabelStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 12, fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleRight,
            };
            _fpsLabelStyle.normal.textColor = new Color(0.9f, 0.9f, 0.9f);
        }

        // ═══════════════════════════════════════════════════════════════
        //  World 管理
        // ═══════════════════════════════════════════════════════════════

        /// <summary>
        /// 初始化共享 World：创建 EcsWorld + EntityStore 容量、分配实体追踪数组、
        /// 创建初始实体、缓存 Archetype 偏移、构建共享 Query。
        /// 如果已存在旧 World，先执行 Dispose。
        /// </summary>
        private void InitWorld()
        {
            DisposeWorld();

            int cap = Math.Max(2_000_000, _initCount * 4);
            int chunkPool = Math.Max(64, Math.Min(_initCount / 250 + 128, 8192));
            _world = new EcsWorld(cap, chunkPool);
            _baseSig = ArchetypeSignature.Of<BenchPosition, BenchVelocity, BenchRotation>();

            _trackedCap = cap;
            _tracked = (EcsEntity*)UnsafeUtility.Malloc(
                sizeof(EcsEntity) * _trackedCap, 4, Allocator.Persistent);
            _trackedCount = 0;

            float spread = Mathf.Sqrt(_initCount) * 1.5f;
            const float PI2 = Mathf.PI * 2f;
            for (int i = 0; i < _initCount; i++)
            {
                _tracked[_trackedCount++] = _world.CreateEntity(_baseSig);
                _world.SetComponent(_tracked[_trackedCount - 1], new BenchPosition
                {
                    x = UnityEngine.Random.Range(-spread, spread),
                    y = UnityEngine.Random.Range(0f, spread * 0.5f),
                    z = UnityEngine.Random.Range(-spread, spread)
                });
                _world.SetComponent(_tracked[_trackedCount - 1], new BenchVelocity
                {
                    x = UnityEngine.Random.Range(-2f, 2f),
                    y = 0f,
                    z = UnityEngine.Random.Range(-2f, 2f)
                });
                _world.SetComponent(_tracked[_trackedCount - 1], new BenchRotation
                {
                    rx = UnityEngine.Random.Range(0f, PI2),
                    ry = UnityEngine.Random.Range(0f, PI2),
                    rz = UnityEngine.Random.Range(0f, PI2),
                    wrx = UnityEngine.Random.Range(-3f, 3f),
                    wry = UnityEngine.Random.Range(-3f, 3f),
                    wrz = UnityEngine.Random.Range(-3f, 3f)
                });
            }

            RefreshOffsets();

            _query = _world.CreateQuery().WithAll<BenchPosition, BenchVelocity, BenchRotation>().Build();
            _queryCreated = true;
            _worldReady = true;

            // SoA 诊断：验证 Source Generator 是否正确填充 FieldMeta
            {
                int posBi = EcsComponentType<BenchPosition>.BitIndex;
                int velBi = EcsComponentType<BenchVelocity>.BitIndex;
                int rotBi = EcsComponentType<BenchRotation>.BitIndex;
                int posFC = FieldMeta.FieldCounts[posBi];
                int velFC = FieldMeta.FieldCounts[velBi];
                int rotFC = FieldMeta.FieldCounts[rotBi];
                Debug.Log($"[SoA-Diag] BenchPosition bitIndex={posBi} fieldCount={posFC} " +
                          $"sizes={FormatArr(FieldMeta.FieldSizes[posBi])} " +
                          $"structOffsets={FormatArr(FieldMeta.FieldOffsetsInStruct[posBi])}");
                Debug.Log($"[SoA-Diag] BenchVelocity bitIndex={velBi} fieldCount={velFC} " +
                          $"sizes={FormatArr(FieldMeta.FieldSizes[velBi])} " +
                          $"structOffsets={FormatArr(FieldMeta.FieldOffsetsInStruct[velBi])}");
                Debug.Log($"[SoA-Diag] BenchRotation bitIndex={rotBi} fieldCount={rotFC} " +
                          $"sizes={FormatArr(FieldMeta.FieldSizes[rotBi])} " +
                          $"structOffsets={FormatArr(FieldMeta.FieldOffsetsInStruct[rotBi])}");

                RefreshOffsets();
                Debug.Log($"[SoA-Diag] PosFieldOffsets=({_posXOff},{_posYOff},{_posZOff}) " +
                          $"VelFieldOffsets=({_velXOff},{_velYOff},{_velZOff}) " +
                          $"RotFieldOffsets=({_rotRxOff},{_rotRyOff},{_rotRzOff},{_rotWrxOff},{_rotWryOff},{_rotWrzOff})");

                if (posFC == 0 || velFC == 0 || rotFC == 0)
                    Debug.LogWarning("[SoA-Diag] FieldMeta 未填充! Source Generator 可能未正常工作。请检查 Analyzers/ 中 DLL 的 meta 是否标记了 RoslynAnalyzer。");
            }

            if (_poolEnabled)
                SetupPool();

            AddResult(_unityPool.IsCreated
                ? $"[INFO] World 已初始化: {_initCount:N0} entities | Cap: {cap:N0} | ChunkPool: {chunkPool} | Pool: ON ({_poolSize:N0} cubes)"
                : $"[INFO] World 已初始化: {_initCount:N0} entities | Cap: {cap:N0} | ChunkPool: {chunkPool} | Pool: OFF");
        }

        /// <summary>
        /// 初始化 Pool Sync：预分配 max(_initCount, _targetCount) 个 Unity DOTS Entity 组成池，
        /// 按 Custom ECS Chunk slot 顺序一一对应。所有池 Entity 永不销毁，
        /// 死实体通过 alive*pos + dead*far 无分支隐藏。
        /// 使用两者的较大值确保混合循环中 initCount > targetCount 时 Pool 仍然足够。
        /// </summary>
        private void SetupPool()
        {
            var unityWorld = World.DefaultGameObjectInjectionWorld;
            if (unityWorld == null || !unityWorld.IsCreated)
            {
                AddResult("[ERR] Pool: Unity DOTS World 不可用");
                return;
            }

            EnsureCubeAssets();
            EntityManager em = unityWorld.EntityManager;

            _cubeTemplate = em.CreateEntity(
                ComponentType.ReadWrite<PoolTag>(),
                ComponentType.ReadWrite<LocalTransform>(),
                ComponentType.ReadWrite<LocalToWorld>());
            em.SetComponentData(_cubeTemplate, LocalTransform.FromPosition(99999f, 99999f, 99999f));
            em.AddComponent<Prefab>(_cubeTemplate);

            var desc = new RenderMeshDescription(ShadowCastingMode.Off);
            var meshArray = new RenderMeshArray(new[] { _cubeMaterial }, new[] { _cubeMesh });
            RenderMeshUtility.AddComponents(_cubeTemplate, em, desc, meshArray,
                MaterialMeshInfo.FromRenderMeshArrayIndices(0, 0));

            _poolSize = Math.Max(_initCount, _targetCount);
            _unityPool = new NativeArray<Entity>(_poolSize, Allocator.Persistent);
            em.Instantiate(_cubeTemplate, _unityPool);

            _syncBuffer = new NativeArray<LocalTransform>(_poolSize, Allocator.Persistent);
            for (int i = 0; i < _poolSize; i++)
                _syncBuffer[i] = LocalTransform.FromPosition(99999f, 99999f, 99999f);

            int maxChunks = _poolSize / 64 + 128;
            _chunkDescs = new NativeArray<ChunkSyncDescriptor>(maxChunks, Allocator.Persistent);
        }

        /// <summary>
        /// 延迟创建 Cube Mesh 和 Material（仅首次调用时创建）。
        /// Material 从 Resources/EcsCubeMat 加载预制资产，确保 URP Lit Shader
        /// 及其 DOTS Instancing variant 在 Build 中被正确包含。
        /// </summary>
        private void EnsureCubeAssets()
        {
            if (_cubeMesh == null)
            {
                var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
                _cubeMesh = cube.GetComponent<MeshFilter>().sharedMesh;
                DestroyImmediate(cube);
            }

            if (_cubeMaterial == null)
            {
                _cubeMaterial = Resources.Load<Material>("EcsCubeMat");
                if (_cubeMaterial == null)
                {
                    Debug.LogWarning("[EcsStressTest] Resources/EcsCubeMat 未找到，使用 Primitive 默认材质。");
                    var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    _cubeMaterial = new Material(cube.GetComponent<Renderer>().sharedMaterial);
                    DestroyImmediate(cube);
                }
            }
        }

        /// <summary>
        /// 释放共享 World 的所有资源：Bridge → Query → 追踪数组 → EcsWorld。
        /// Bridge 必须在 World 之前销毁（需要访问两侧 Entity 进行清理）。
        /// </summary>
        private void DisposeWorld()
        {
            ref var shared = ref SyncShared.FrameData.Data;
            shared.IsValid = false;
            shared.SimJobHandle.Complete();

            if (_chunkDescs.IsCreated) { _chunkDescs.Dispose(); }
            if (_syncBuffer.IsCreated) { _syncBuffer.Dispose(); }
            if (_unityPool.IsCreated) { _unityPool.Dispose(); }
            _poolSize = 0;
            DestroyCubeTemplate();
            if (_queryCreated) { _query.Dispose(); _queryCreated = false; }
            if (_tracked != null)
            {
                UnsafeUtility.Free(_tracked, Allocator.Persistent);
                _tracked = null;
            }
            _world?.Dispose();
            _world = null;
            _trackedCount = 0;
            _trackedCap = 0;
            _worldReady = false;
            _mixedCycleEnabled = false;
        }

        /// <summary>
        /// 销毁 Unity DOTS 模板 Entity（如果存在且 World 仍然有效）。
        /// </summary>
        private void DestroyCubeTemplate()
        {
            if (_cubeTemplate == Entity.Null) return;
            var uw = World.DefaultGameObjectInjectionWorld;
            if (uw != null && uw.IsCreated && uw.EntityManager.Exists(_cubeTemplate))
                uw.EntityManager.DestroyEntity(_cubeTemplate);
            _cubeTemplate = Entity.Null;
        }

        /// <summary>
        /// 刷新 BenchPosition / BenchVelocity 各 SoA 字段在 Chunk Buffer 中的偏移。
        /// 选择存活实体数最多的 Archetype，从其 FieldOffsets/FieldStartIndices 获取 6 个字段偏移。
        /// </summary>
        private void RefreshOffsets()
        {
            int posBit = EcsComponentType<BenchPosition>.BitIndex;
            int velBit = EcsComponentType<BenchVelocity>.BitIndex;
            int rotBit = EcsComponentType<BenchRotation>.BitIndex;

            int bestArchIdx = -1;
            int bestAlive = 0;

            for (int ai = 0; ai < _world.ArchetypeCount; ai++)
            {
                Archetype* arch = _world.GetArchetype(ai);
                if (!arch->Signature.Has(posBit) || !arch->Signature.Has(velBit)) continue;
                if (arch->ChunkCount == 0) continue;

                int totalAlive = 0;
                for (int ci = 0; ci < arch->ChunkCount; ci++)
                    totalAlive += arch->SlotAllocator.GetAliveCount(ci);

                if (totalAlive > bestAlive)
                {
                    bestAlive = totalAlive;
                    bestArchIdx = ai;
                }
            }

            Archetype* target = bestArchIdx >= 0
                ? _world.GetArchetype(bestArchIdx)
                : _world.GetOrCreateArchetype(_baseSig);

            ExtractFieldOffsets3(target, posBit, out _posXOff, out _posYOff, out _posZOff);
            ExtractFieldOffsets3(target, velBit, out _velXOff, out _velYOff, out _velZOff);
            ExtractFieldOffsets6(target, rotBit,
                out _rotRxOff, out _rotRyOff, out _rotRzOff,
                out _rotWrxOff, out _rotWryOff, out _rotWrzOff);
        }

        /// <summary>
        /// 从 Archetype 的字段级偏移数组提取指定组件的前 3 个 float 字段偏移。
        /// 适用于 3 字段 SoA 组件（如 BenchPosition、BenchVelocity）。
        /// </summary>
        private static void ExtractFieldOffsets3(Archetype* arch, int bitIndex,
            out int off0, out int off1, out int off2)
        {
            int localIdx = arch->GetComponentLocalIndex(bitIndex);
            if (localIdx < 0)
            {
                off0 = off1 = off2 = 0;
                return;
            }
            int start = arch->FieldStartIndices[localIdx];
            off0 = arch->FieldOffsets[start + 0];
            off1 = arch->FieldOffsets[start + 1];
            off2 = arch->FieldOffsets[start + 2];
        }

        /// <summary>
        /// 从 Archetype 的字段级偏移数组提取指定组件的 6 个 float 字段偏移。
        /// 适用于 6 字段 SoA 组件（如 BenchRotation：rx/ry/rz + wrx/wry/wrz）。
        /// </summary>
        private static void ExtractFieldOffsets6(Archetype* arch, int bitIndex,
            out int off0, out int off1, out int off2,
            out int off3, out int off4, out int off5)
        {
            int localIdx = arch->GetComponentLocalIndex(bitIndex);
            if (localIdx < 0)
            {
                off0 = off1 = off2 = off3 = off4 = off5 = 0;
                return;
            }
            int start = arch->FieldStartIndices[localIdx];
            off0 = arch->FieldOffsets[start + 0];
            off1 = arch->FieldOffsets[start + 1];
            off2 = arch->FieldOffsets[start + 2];
            off3 = arch->FieldOffsets[start + 3];
            off4 = arch->FieldOffsets[start + 4];
            off5 = arch->FieldOffsets[start + 5];
        }

        /// <summary>
        /// 填充 SharedStatic&lt;SyncFrameData&gt;：遍历 Custom ECS Archetype/Chunk，
        /// 将 SoA 列指针打包为 ChunkSyncDescriptor 数组，连同 SimJobHandle 和 SyncBuffer 指针
        /// 写入 SharedStatic。PoolSyncSystem 在之后的 SimulationSystemGroup 中读取并异步调度。
        ///
        /// 此方法只读 Chunk 元数据（指针、偏移、HWM），不读写实际数据，
        /// 因此可以在 SimJob 仍在 Worker Thread 上执行时安全调用。
        /// </summary>
        /// <param name="simHandle">Custom ECS SimJob 的 JobHandle（ISystem 用作前置依赖）。</param>
        private void FillSyncSharedState(JobHandle simHandle)
        {
            int posBit = EcsComponentType<BenchPosition>.BitIndex;
            int rotBit = EcsComponentType<BenchRotation>.BitIndex;
            int outputIdx = 0;
            int descCount = 0;

            for (int ai = 0; ai < _world.ArchetypeCount; ai++)
            {
                Archetype* arch = _world.GetArchetype(ai);
                if (!arch->Signature.Has(posBit)) continue;

                int posLocalIdx = arch->GetComponentLocalIndex(posBit);
                if (posLocalIdx < 0) continue;
                int posFld = arch->FieldStartIndices[posLocalIdx];
                int pxOff = arch->FieldOffsets[posFld + 0];
                int pyOff = arch->FieldOffsets[posFld + 1];
                int pzOff = arch->FieldOffsets[posFld + 2];

                int rxOff = 0, ryOff = 0, rzOff = 0;
                bool hasRot = arch->Signature.Has(rotBit);
                if (hasRot)
                {
                    int rotLocalIdx = arch->GetComponentLocalIndex(rotBit);
                    if (rotLocalIdx >= 0)
                    {
                        int rotFld = arch->FieldStartIndices[rotLocalIdx];
                        rxOff = arch->FieldOffsets[rotFld + 0];
                        ryOff = arch->FieldOffsets[rotFld + 1];
                        rzOff = arch->FieldOffsets[rotFld + 2];
                    }
                    else
                    {
                        hasRot = false;
                    }
                }

                for (int ci = 0; ci < arch->ChunkCount; ci++)
                {
                    int hwm = arch->SlotAllocator.GetHighWaterMark(ci);
                    if (hwm == 0) continue;
                    if (outputIdx + hwm > _poolSize) hwm = _poolSize - outputIdx;
                    if (hwm <= 0) break;
                    if (descCount >= _chunkDescs.Length) break;

                    var chunk = arch->GetChunk(ci);
                    _chunkDescs[descCount++] = new ChunkSyncDescriptor
                    {
                        PosX = (float*)(chunk.Buffer + pxOff),
                        PosY = (float*)(chunk.Buffer + pyOff),
                        PosZ = (float*)(chunk.Buffer + pzOff),
                        RotX = hasRot ? (float*)(chunk.Buffer + rxOff) : null,
                        RotY = hasRot ? (float*)(chunk.Buffer + ryOff) : null,
                        RotZ = hasRot ? (float*)(chunk.Buffer + rzOff) : null,
                        AliveMask = chunk.GetAliveMask(),
                        Count = hwm,
                        StartOutput = outputIdx
                    };
                    outputIdx += hwm;
                }
            }

            ref var shared = ref SyncShared.FrameData.Data;
            shared.Descriptors = (ChunkSyncDescriptor*)_chunkDescs.GetUnsafeReadOnlyPtr();
            shared.DescriptorCount = descCount;
            shared.PoolSize = _poolSize;
            shared.SimJobHandle = simHandle;
            shared.SyncBuffer = (LocalTransform*)_syncBuffer.GetUnsafePtr();
            shared.SyncBufferLength = _syncBuffer.Length;
            shared.IsValid = true;
        }

        /// <summary>
        /// 确保追踪数组有足够容量。不足时 2 倍扩容并拷贝旧数据。
        /// </summary>
        /// <param name="needed">所需的最小容量。</param>
        private void EnsureTrackedCapacity(int needed)
        {
            if (needed <= _trackedCap) return;
            int newCap = Math.Max(needed, _trackedCap * 2);
            var newArr = (EcsEntity*)UnsafeUtility.Malloc(
                sizeof(EcsEntity) * newCap, 4, Allocator.Persistent);
            if (_tracked != null)
            {
                UnsafeUtility.MemCpy(newArr, _tracked, sizeof(EcsEntity) * _trackedCount);
                UnsafeUtility.Free(_tracked, Allocator.Persistent);
            }
            _tracked = newArr;
            _trackedCap = newCap;
        }

        /// <summary>
        /// 遍历所有 Archetype，使用 SlotAllocator.GetAliveCount 求和存活实体总数。
        /// 注意：chunk.Header().AliveCount 未被 SlotAllocator 更新，必须使用 SlotAllocator 的计数器。
        /// </summary>
        /// <returns>存活实体总数。</returns>
        private int GetWorldAliveCount()
        {
            if (!_worldReady) return 0;
            int total = 0;
            for (int ai = 0; ai < _world.ArchetypeCount; ai++)
            {
                Archetype* arch = _world.GetArchetype(ai);
                for (int ci = 0; ci < arch->ChunkCount; ci++)
                    total += arch->SlotAllocator.GetAliveCount(ci);
            }
            return total;
        }

        // ═══════════════════════════════════════════════════════════════
        //  IMGUI 绘制
        // ═══════════════════════════════════════════════════════════════

        /// <summary>
        /// 每帧绘制完整的压力测试 UI 面板（580px 宽，左侧固定），
        /// 并在屏幕右上角绘制实时 FPS 信息悬浮提示。
        /// </summary>
        private void OnGUI()
        {
            InitStyles();

            float pw = 580f;
            GUILayout.BeginArea(new Rect(10, 10, pw, Screen.height - 20f));

            GUILayout.Label("Custom ECS 压力测试面板", _titleStyle, GUILayout.Height(34));
            GUILayout.Space(2);
            DrawFpsHint();
            GUILayout.Space(4);

            DrawConfigSection();
            GUILayout.Space(2);
            DrawWorldControl();
            GUILayout.Space(2);
            DrawWorldStatus();
            GUILayout.Space(2);
            DrawTestButtons();
            GUILayout.Space(4);
            DrawResults();

            GUILayout.EndArea();
        }

        /// <summary>
        /// 在面板内绘制实时 FPS 信息行。
        /// 显示内容：平均 FPS、瞬时 FPS、帧耗时（ms）、Target FrameRate、VSync 状态。
        /// 根据 FPS 数值自动着色：≥60 绿色，30~59 黄色，＜30 红色。
        /// </summary>
        private void DrawFpsHint()
        {
            Color fpsColor;
            if (_fpsDisplay >= 60f)
                fpsColor = new Color(0.3f, 1f, 0.3f);
            else if (_fpsDisplay >= 30f)
                fpsColor = new Color(1f, 0.9f, 0.3f);
            else
                fpsColor = new Color(1f, 0.4f, 0.4f);

            GUILayout.BeginVertical(GUI.skin.box);
            GUILayout.BeginHorizontal();

            _fpsStyle.normal.textColor = fpsColor;
            GUILayout.Label($"FPS: {_fpsDisplay:F1}", _fpsStyle, GUILayout.Width(100));

            _fpsLabelStyle.normal.textColor = new Color(0.85f, 0.85f, 0.85f);
            GUILayout.Label($"瞬时: {_fpsInstant:F1}  |  帧耗时: {_frameMsDisplay:F2}ms", _fpsLabelStyle);

            GUILayout.FlexibleSpace();

            _fpsLabelStyle.normal.textColor = new Color(0.7f, 0.7f, 0.7f);
            GUILayout.Label($"Target:{Application.targetFrameRate} VSync:{QualitySettings.vSyncCount}", _fpsLabelStyle);

            GUILayout.EndHorizontal();
            GUILayout.EndVertical();
        }

        /// <summary>
        /// 绘制参数配置区：初始实体数、操作数、迭代重复次数，以及快速设置按钮。
        /// </summary>
        private void DrawConfigSection()
        {
            GUILayout.BeginVertical(GUI.skin.box);
            GUILayout.Label("参数配置", _sectionStyle);

            GUILayout.BeginHorizontal();
            GUILayout.Label("初始Entity:", GUILayout.Width(80));
            _initCountText = GUILayout.TextField(_initCountText, GUILayout.Width(130));
            if (int.TryParse(_initCountText, out int ic) && ic > 0) _initCount = ic;
            GUILayout.Space(10);
            GUILayout.Label("操作数量:", GUILayout.Width(70));
            _opCountText = GUILayout.TextField(_opCountText, GUILayout.Width(130));
            if (int.TryParse(_opCountText, out int oc) && oc > 0) _opCount = oc;
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            GUILayout.Label("快速设置:", GUILayout.Width(80));
            if (GUILayout.Button("1K", GUILayout.Width(36)))   SetCounts(1_000);
            if (GUILayout.Button("10K", GUILayout.Width(36)))  SetCounts(10_000);
            if (GUILayout.Button("50K", GUILayout.Width(40)))  SetCounts(50_000);
            if (GUILayout.Button("100K", GUILayout.Width(46))) SetCounts(100_000);
            if (GUILayout.Button("500K", GUILayout.Width(46))) SetCounts(500_000);
            if (GUILayout.Button("1M", GUILayout.Width(36)))   SetCounts(1_000_000);
            if (GUILayout.Button("2M", GUILayout.Width(36)))   SetCounts(2_000_000);
            GUILayout.Space(10);
            GUILayout.Label("迭代:", GUILayout.Width(35));
            string rt = GUILayout.TextField(_iterRepeats.ToString(), GUILayout.Width(45));
            if (int.TryParse(rt, out int rv) && rv > 0) _iterRepeats = rv;
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            _poolEnabled = GUILayout.Toggle(_poolEnabled, " Pool Sync (预分配 Unity Cube, SIMD 同步)", GUILayout.Width(320));
            if (_unityPool.IsCreated)
                GUILayout.Label($"Pool: {_poolSize:N0}", _statusStyle);
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            bool wasSim = _continuousSim;
            _continuousSim = GUILayout.Toggle(_continuousSim, " 连续模拟 (每帧并行 Burst Job 更新 Position + 同步)", GUILayout.Width(420));
            if (_continuousSim && !wasSim && _worldReady)
                AddResult("[INFO] 连续模拟已开启：ScheduleParallel + Burst SIMD 每帧更新");
            if (!_continuousSim && wasSim)
                AddResult("[INFO] 连续模拟已关闭");
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            bool wasCycle = _mixedCycleEnabled;
            _mixedCycleEnabled = GUILayout.Toggle(_mixedCycleEnabled, " 混合循环 (增减实体来回切换)", GUILayout.Width(260));
            if (_mixedCycleEnabled && !wasCycle && _worldReady)
            {
                _simGrowing = true;
                AddResult($"[INFO] 混合循环已开启：{_initCount:N0} ⇄ {_targetCount:N0}，步进 {_simStepPerFrame:N0}/帧");
            }
            if (!_mixedCycleEnabled && wasCycle)
                AddResult("[INFO] 混合循环已关闭");
            GUILayout.Space(10);
            GUILayout.Label("目标:", GUILayout.Width(35));
            _targetCountText = GUILayout.TextField(_targetCountText, GUILayout.Width(130));
            if (int.TryParse(_targetCountText, out int tc) && tc > 0) _targetCount = tc;
            GUILayout.Space(6);
            if (GUILayout.Button("500K", GUILayout.Width(42))) SetTarget(500_000);
            if (GUILayout.Button("1M", GUILayout.Width(32)))   SetTarget(1_000_000);
            if (GUILayout.Button("2M", GUILayout.Width(32)))   SetTarget(2_000_000);
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            GUILayout.Label("步进/帧:", GUILayout.Width(80));
            _simStepText = GUILayout.TextField(_simStepText, GUILayout.Width(80));
            if (int.TryParse(_simStepText, out int ss) && ss > 0) _simStepPerFrame = ss;
            GUILayout.Space(10);
            string dir = _simGrowing ? "↑增长" : "↓缩减";
            GUILayout.Label($"[{dir}] 当前:{_trackedCount:N0}", _statusStyle);
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();

            GUILayout.EndVertical();
        }

        /// <summary>
        /// 同步设置初始实体数和操作数量。
        /// 当新值超过当前目标数量时，自动将目标数量上调为 initCount × 2，
        /// 确保混合循环有合理的增长空间。
        /// </summary>
        private void SetCounts(int n)
        {
            _initCount = n; _opCount = n;
            _initCountText = n.ToString();
            _opCountText = n.ToString();
            if (_targetCount < n)
            {
                _targetCount = n * 2;
                _targetCountText = _targetCount.ToString();
            }
        }

        /// <summary>
        /// 设置混合循环的目标实体数量，并同步更新文本框。
        /// </summary>
        private void SetTarget(int n)
        {
            _targetCount = n;
            _targetCountText = n.ToString();
        }

        /// <summary>
        /// 绘制 World 初始化/销毁/重置按钮行。
        /// </summary>
        private void DrawWorldControl()
        {
            GUILayout.BeginHorizontal();
            var origBg = GUI.backgroundColor;

            GUI.backgroundColor = _worldReady ? new Color(0.5f, 0.5f, 0.5f) : new Color(0.3f, 0.8f, 0.3f);
            if (GUILayout.Button(_worldReady ? "重新初始化 World" : "初始化 World", GUILayout.Height(26)))
                InitWorld();

            GUI.backgroundColor = _worldReady ? new Color(0.8f, 0.4f, 0.3f) : new Color(0.5f, 0.5f, 0.5f);
            GUI.enabled = _worldReady;
            if (GUILayout.Button("销毁 World", GUILayout.Height(26)))
            {
                DisposeWorld();
                AddResult("[INFO] World 已销毁");
            }
            GUI.enabled = true;
            GUI.backgroundColor = origBg;
            GUILayout.EndHorizontal();
        }

        /// <summary>
        /// 绘制 World 实时状态栏：存活实体数、追踪数、Archetype 数。
        /// </summary>
        private void DrawWorldStatus()
        {
            if (!_worldReady) return;
            int alive = GetWorldAliveCount();
            GUILayout.BeginVertical(GUI.skin.box);
            GUILayout.Label(
                $"World 状态:  存活实体: {alive:N0}  |  追踪数: {_trackedCount:N0}  |  " +
                $"Archetypes: {_world.ArchetypeCount}",
                _statusStyle);
            GUILayout.EndVertical();
        }

        /// <summary>
        /// 绘制测试按钮区域：每行 2 个，底部放全部运行和清除。
        /// </summary>
        private void DrawTestButtons()
        {
            GUI.enabled = _worldReady;
            GUILayout.BeginVertical(GUI.skin.box);
            GUILayout.Label("测试项目 (操作共享 World)", _sectionStyle);

            const float bw = 265f;
            BtnRow("1. 创建Entity(逐个)",   TestCreateSingle,
                   "2. 创建Entity(批量)",   TestCreateBatch, bw);
            BtnRow("3. 销毁Entity",         TestDestroy,
                   "4. 组件添加(迁移)",     TestAddComponent, bw);
            BtnRow("5. 组件移除(迁移)",     TestRemoveComponent,
                   "6. 查询迭代(主线程)",   TestQuerySingle, bw);
            BtnRow("7. 查询迭代(并行Job)",  TestQueryParallel,
                   "8. CommandBuffer回放",   TestCommandBuffer, bw);
            BtnRow("9. 碎片整理",           TestDefragment,
                   "10. 内存压力(多波次)",   TestMemoryPressure, bw);

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("11. 混合负载(帧模拟)", GUILayout.Width(bw))) TestMixedWorkload();
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();

            GUILayout.Space(6);
            GUILayout.BeginHorizontal();
            var origBg = GUI.backgroundColor;
            GUI.backgroundColor = new Color(0.3f, 0.7f, 1f);
            if (GUILayout.Button("▶ 全部运行", GUILayout.Width(bw), GUILayout.Height(26)))
                RunAllTests();
            GUI.backgroundColor = new Color(0.7f, 0.5f, 0.4f);
            if (GUILayout.Button("清除结果", GUILayout.Width(bw), GUILayout.Height(26)))
                _results.Clear();
            GUI.backgroundColor = origBg;
            GUILayout.EndHorizontal();

            GUILayout.EndVertical();
            GUI.enabled = true;
        }

        /// <summary>
        /// 辅助方法：绘制包含两个测试按钮的水平行。
        /// </summary>
        private void BtnRow(string a, Action actA, string b, Action actB, float bw)
        {
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(a, GUILayout.Width(bw))) actA();
            if (GUILayout.Button(b, GUILayout.Width(bw))) actB();
            GUILayout.EndHorizontal();
        }

        /// <summary>
        /// 绘制滚动的结果列表。根据前缀和耗时自动着色。
        /// </summary>
        private void DrawResults()
        {
            GUILayout.BeginVertical(GUI.skin.box, GUILayout.ExpandHeight(true));
            GUILayout.Label($"测试结果 ({_results.Count} 条)", _sectionStyle);
            _scrollPos = GUILayout.BeginScrollView(_scrollPos);
            for (int i = 0; i < _results.Count; i++)
                GUILayout.Label(_results[i], PickStyle(_results[i]));
            GUILayout.EndScrollView();
            GUILayout.EndVertical();
        }

        /// <summary>
        /// 根据结果文本选择样式：[ERR]=红, [INFO]=蓝, 其余按耗时分绿/黄/红。
        /// </summary>
        private GUIStyle PickStyle(string line)
        {
            if (line.StartsWith("[ERR]")) return _badStyle;
            if (line.StartsWith("[INFO]")) return _infoStyle;
            int idx = line.IndexOf("耗时:", StringComparison.Ordinal);
            if (idx < 0) idx = line.IndexOf("平均:", StringComparison.Ordinal);
            if (idx < 0) return _infoStyle;
            string after = line.Substring(idx + 3);
            int msEnd = after.IndexOf("ms", StringComparison.Ordinal);
            if (msEnd > 0 && double.TryParse(after.Substring(0, msEnd).Trim(), out double ms))
            {
                if (ms < 50) return _goodStyle;
                if (ms < 200) return _warnStyle;
                return _badStyle;
            }
            return _infoStyle;
        }

        // ═══════════════════════════════════════════════════════════════
        //  辅助方法
        // ═══════════════════════════════════════════════════════════════

        /// <summary>
        /// 添加一条结果并自动滚动到底部。
        /// </summary>
        private void AddResult(string text)
        {
            _results.Add(text);
            _scrollPos.y = float.MaxValue;
        }

        /// <summary>
        /// 将吞吐量格式化为 M/K ops/s。
        /// </summary>
        /// <summary>
        /// 格式化 int[] 为 "(v0,v1,...)" 字符串，null 时返回 "null"。用于 SoA 诊断日志。
        /// </summary>
        private static string FormatArr(int[] arr)
        {
            if (arr == null) return "null";
            return "(" + string.Join(",", arr) + ")";
        }

        private static string Tps(int count, double ms)
        {
            if (ms <= 0.001) return "∞";
            double ops = count / (ms / 1000.0);
            if (ops >= 1_000_000) return $"{ops / 1_000_000:F2}M ops/s";
            if (ops >= 1_000) return $"{ops / 1_000:F1}K ops/s";
            return $"{ops:F0} ops/s";
        }

        /// <summary>
        /// 按顺序运行全部 11 项测试（在同一个 World 上）。
        /// 首先重新初始化 World 以确保起始状态一致。
        /// </summary>
        private void RunAllTests()
        {
            _results.Clear();
            InitWorld();
            AddResult($"[INFO] ═══ 开始全部测试 (init:{_initCount:N0} op:{_opCount:N0}) ═══");

            TestCreateSingle();
            TestCreateBatch();
            TestDestroy();
            TestAddComponent();
            TestRemoveComponent();
            TestQuerySingle();
            TestQueryParallel();
            TestCommandBuffer();
            TestDefragment();
            TestMemoryPressure();
            TestMixedWorkload();

            AddResult($"[INFO] ═══ 全部测试完成 | World 存活: {GetWorldAliveCount():N0} ═══");
        }

        // ═══════════════════════════════════════════════════════════════
        //  Test 1: 创建 Entity（逐个）
        // ═══════════════════════════════════════════════════════════════

        /// <summary>
        /// 在共享 World 中逐个创建 _opCount 个 (Position, Velocity) 实体。
        /// 新实体追加到追踪数组，World 中实体总数累加。
        /// 测量完整的 CreateEntity 路径：EntityStore.Alloc + Archetype.AllocSingle。
        /// </summary>
        private void TestCreateSingle()
        {
            if (!_worldReady) return;
            GC.Collect();
            try
            {
                EnsureTrackedCapacity(_trackedCount + _opCount);

                var sw = Stopwatch.StartNew();
                for (int i = 0; i < _opCount; i++)
                    _tracked[_trackedCount++] = _world.CreateEntity(_baseSig);
                sw.Stop();

                double ms = sw.Elapsed.TotalMilliseconds;
                AddResult($"[1] 创建(逐个): +{_opCount:N0} | 耗时: {ms:F2}ms | {Tps(_opCount, ms)} | " +
                          $"总计: {GetWorldAliveCount():N0}");
            }
            catch (Exception e) { AddResult($"[ERR] Test1: {e.Message}"); }
        }

        // ═══════════════════════════════════════════════════════════════
        //  Test 2: 创建 Entity（批量）
        // ═══════════════════════════════════════════════════════════════

        /// <summary>
        /// 在共享 World 中使用 CreateEntitiesBatch 批量创建 _opCount 个实体。
        /// 每批不超过 EntityCapacityPerChunk，使用 AllocContiguous 连续分配。
        /// 批量实体同样追加到追踪数组。
        /// </summary>
        private void TestCreateBatch()
        {
            if (!_worldReady) return;
            GC.Collect();
            EcsEntity* buf = null;
            try
            {
                EnsureTrackedCapacity(_trackedCount + _opCount);
                Archetype* arch = _world.GetOrCreateArchetype(_baseSig);
                int cap = arch->EntityCapacityPerChunk;
                buf = (EcsEntity*)UnsafeUtility.Malloc(sizeof(EcsEntity) * cap, 4, Allocator.Persistent);

                var sw = Stopwatch.StartNew();
                int remaining = _opCount;
                while (remaining > 0)
                {
                    int batch = Math.Min(remaining, cap);
                    _world.CreateEntitiesBatch(_baseSig, batch, buf, out _, out _);
                    for (int i = 0; i < batch; i++)
                        _tracked[_trackedCount++] = buf[i];
                    remaining -= batch;
                }
                sw.Stop();

                double ms = sw.Elapsed.TotalMilliseconds;
                AddResult($"[2] 创建(批量): +{_opCount:N0} | 耗时: {ms:F2}ms | {Tps(_opCount, ms)} | " +
                          $"每批: {cap} | 总计: {GetWorldAliveCount():N0}");
            }
            catch (Exception e) { AddResult($"[ERR] Test2: {e.Message}"); }
            finally { if (buf != null) UnsafeUtility.Free(buf, Allocator.Persistent); }
        }

        // ═══════════════════════════════════════════════════════════════
        //  Test 3: 销毁 Entity
        // ═══════════════════════════════════════════════════════════════

        /// <summary>
        /// 从共享 World 中销毁 _opCount 个实体（从追踪数组尾部取）。
        /// 测量 DestroyEntity 路径：AliveMask 位清除 + EntityStore.Free (ID 回收)。
        /// 销毁后 _trackedCount 相应减少。
        /// </summary>
        private void TestDestroy()
        {
            if (!_worldReady) return;
            GC.Collect();
            try
            {
                int toDestroy = Math.Min(_opCount, _trackedCount);
                if (toDestroy == 0) { AddResult("[INFO] Test3: 无可销毁的实体"); return; }

                var sw = Stopwatch.StartNew();
                for (int i = 0; i < toDestroy; i++)
                    _world.DestroyEntity(_tracked[--_trackedCount]);
                sw.Stop();

                double ms = sw.Elapsed.TotalMilliseconds;
                AddResult($"[3] 销毁: -{toDestroy:N0} | 耗时: {ms:F2}ms | {Tps(toDestroy, ms)} | " +
                          $"剩余: {GetWorldAliveCount():N0}");
            }
            catch (Exception e) { AddResult($"[ERR] Test3: {e.Message}"); }
        }

        // ═══════════════════════════════════════════════════════════════
        //  Test 4: 组件添加（Archetype 迁移）
        // ═══════════════════════════════════════════════════════════════

        /// <summary>
        /// 对共享 World 中前 _opCount 个追踪实体执行 AddComponent&lt;BenchHealth&gt;。
        /// 触发从 (Pos,Vel) → (Pos,Vel,Health) 的 Archetype 迁移。
        /// 首次迁移建立 TransitionEdge 缓存，后续走快速路径。
        /// 注意：迁移后实体所在 Archetype 发生变化。
        /// </summary>
        private void TestAddComponent()
        {
            if (!_worldReady) return;
            GC.Collect();
            try
            {
                int count = Math.Min(_opCount, _trackedCount);
                if (count == 0) { AddResult("[INFO] Test4: 无可操作的实体"); return; }

                var sw = Stopwatch.StartNew();
                for (int i = 0; i < count; i++)
                    _world.AddComponent(_tracked[i], new BenchHealth { Value = 100f });
                sw.Stop();

                double ms = sw.Elapsed.TotalMilliseconds;
                AddResult($"[4] 组件添加(迁移): {count:N0} | 耗时: {ms:F2}ms | {Tps(count, ms)} | " +
                          $"Archetypes: {_world.ArchetypeCount}");
            }
            catch (Exception e) { AddResult($"[ERR] Test4: {e.Message}"); }
        }

        // ═══════════════════════════════════════════════════════════════
        //  Test 5: 组件移除（Archetype 迁移）
        // ═══════════════════════════════════════════════════════════════

        /// <summary>
        /// 对共享 World 中拥有 BenchHealth 的追踪实体执行 RemoveComponent。
        /// 触发从 (Pos,Vel,Health) → (Pos,Vel) 的反向迁移。
        /// 配合 Test4 使用可测试迁移往返性能；单独运行时仅处理有 Health 的实体。
        /// </summary>
        private void TestRemoveComponent()
        {
            if (!_worldReady) return;
            GC.Collect();
            try
            {
                int removed = 0;
                int limit = Math.Min(_opCount, _trackedCount);

                var sw = Stopwatch.StartNew();
                for (int i = 0; i < limit; i++)
                {
                    if (_world.IsAlive(_tracked[i]) && _world.HasComponent<BenchHealth>(_tracked[i]))
                    {
                        _world.RemoveComponent<BenchHealth>(_tracked[i]);
                        removed++;
                    }
                }
                sw.Stop();

                double ms = sw.Elapsed.TotalMilliseconds;
                AddResult(removed > 0
                    ? $"[5] 组件移除(迁移): {removed:N0} | 耗时: {ms:F2}ms | {Tps(removed, ms)} | " +
                      $"Archetypes: {_world.ArchetypeCount}"
                    : "[INFO] Test5: 无实体拥有 BenchHealth 组件");
            }
            catch (Exception e) { AddResult($"[ERR] Test5: {e.Message}"); }
        }

        // ═══════════════════════════════════════════════════════════════
        //  Test 6: 查询迭代（主线程 Run）
        // ═══════════════════════════════════════════════════════════════

        /// <summary>
        /// 在共享 World 上使用 EcsQuery.Run 执行主线程查询迭代。
        /// 对所有匹配 (Pos,Vel) 的实体执行 SoAMoveJob。
        /// 运行 _iterRepeats 次取平均值以降低噪声。
        /// Run 模式为纯 C# 单线程执行（不经过 Burst 编译）。
        /// </summary>
        private void TestQuerySingle()
        {
            if (!_worldReady) return;
            GC.Collect();
            try
            {
                RefreshOffsets();

                var sample = _trackedCount > 0 ? _world.ReadComponent<BenchPosition>(_tracked[0]) : default;
                string before = _trackedCount > 0
                    ? $"({sample.x:F2},{sample.y:F2},{sample.z:F2})"
                    : "N/A";

                var job = new SoAMoveJob
                {
                    PosXOff = _posXOff, PosYOff = _posYOff, PosZOff = _posZOff,
                    VelXOff = _velXOff, VelYOff = _velYOff, VelZOff = _velZOff,
                    RotRxOff = _rotRxOff, RotRyOff = _rotRyOff, RotRzOff = _rotRzOff,
                    RotWrxOff = _rotWrxOff, RotWryOff = _rotWryOff, RotWrzOff = _rotWrzOff,
                    DeltaTime = 0.016f
                };

                _query.Run(job, _world);

                var sw = Stopwatch.StartNew();
                for (int r = 0; r < _iterRepeats; r++)
                    _query.Run(job, _world);
                sw.Stop();

                var sampleAfter = _trackedCount > 0 ? _world.ReadComponent<BenchPosition>(_tracked[0]) : default;
                string after = _trackedCount > 0
                    ? $"({sampleAfter.x:F2},{sampleAfter.y:F2},{sampleAfter.z:F2})"
                    : "N/A";

                double total = sw.Elapsed.TotalMilliseconds;
                double avg = total / _iterRepeats;
                int alive = GetWorldAliveCount();
                AddResult($"[6] 迭代(主线程): {alive:N0} entities x{_iterRepeats} | " +
                          $"平均: {avg:F3}ms | 总计: {total:F1}ms | {Tps(alive, avg)}");
                AddResult($"[INFO] Pos[0] 前:{before} 后:{after} | PosOff:({_posXOff},{_posYOff},{_posZOff}) VelOff:({_velXOff},{_velYOff},{_velZOff}) Arch:{_world.ArchetypeCount}");
            }
            catch (Exception e) { AddResult($"[ERR] Test6: {e.Message}"); }
        }

        // ═══════════════════════════════════════════════════════════════
        //  Test 7: 查询迭代（并行 Job + Burst）
        // ═══════════════════════════════════════════════════════════════

        /// <summary>
        /// 在共享 World 上使用 ScheduleParallel 执行并行 Job 查询迭代。
        /// 首次调用触发 Burst JIT 编译作为 Warmup。
        /// Chunk 级并行粒度：每 Chunk 一个 Job Worker。
        /// 运行 _iterRepeats 次取平均值。
        /// </summary>
        private void TestQueryParallel()
        {
            if (!_worldReady) return;
            GC.Collect();
            try
            {
                RefreshOffsets();
                var job = new SoAMoveJob
                {
                    PosXOff = _posXOff, PosYOff = _posYOff, PosZOff = _posZOff,
                    VelXOff = _velXOff, VelYOff = _velYOff, VelZOff = _velZOff,
                    RotRxOff = _rotRxOff, RotRyOff = _rotRyOff, RotRzOff = _rotRzOff,
                    RotWrxOff = _rotWrxOff, RotWryOff = _rotWryOff, RotWrzOff = _rotWrzOff,
                    DeltaTime = 0.016f
                };

                _query.ScheduleParallel(job, _world).Complete();

                var sw = Stopwatch.StartNew();
                for (int r = 0; r < _iterRepeats; r++)
                    _query.ScheduleParallel(job, _world).Complete();
                sw.Stop();

                double total = sw.Elapsed.TotalMilliseconds;
                double avg = total / _iterRepeats;
                int alive = GetWorldAliveCount();
                AddResult($"[7] 迭代(并行Job): {alive:N0} entities x{_iterRepeats} | " +
                          $"平均: {avg:F3}ms | 总计: {total:F1}ms | {Tps(alive, avg)}");
            }
            catch (Exception e) { AddResult($"[ERR] Test7: {e.Message}"); }
        }

        // ═══════════════════════════════════════════════════════════════
        //  Test 8: CommandBuffer 录制 + 回放
        // ═══════════════════════════════════════════════════════════════

        /// <summary>
        /// 在共享 World 上测试 CommandBuffer 录制与回放。
        /// 将 _opCount 个 CreateEntity 命令分配到多个 CB（按 CPU 核心数），
        /// 分别测量录制耗时和串行回放耗时。新实体追加到追踪数组。
        /// </summary>
        private void TestCommandBuffer()
        {
            if (!_worldReady) return;
            GC.Collect();
            EcsCommandBuffer[] cbs = null;
            try
            {
                EnsureTrackedCapacity(_trackedCount + _opCount);

                int cbCount = Math.Max(4, SystemInfo.processorCount);
                int perCB = _opCount / cbCount;
                int remainder = _opCount % cbCount;
                cbs = new EcsCommandBuffer[cbCount];

                var swRec = Stopwatch.StartNew();
                for (int c = 0; c < cbCount; c++)
                {
                    int n = perCB + (c < remainder ? 1 : 0);
                    cbs[c] = EcsCommandBuffer.Create(Math.Max(4096, n * 40), Allocator.TempJob);
                    for (int i = 0; i < n; i++)
                        cbs[c].CreateEntity(_baseSig);
                }
                swRec.Stop();

                int beforeCount = GetWorldAliveCount();
                var swPb = Stopwatch.StartNew();
                for (int c = 0; c < cbCount; c++)
                    cbs[c].Playback(_world);
                swPb.Stop();

                int created = GetWorldAliveCount() - beforeCount;
                double recMs = swRec.Elapsed.TotalMilliseconds;
                double pbMs = swPb.Elapsed.TotalMilliseconds;
                AddResult($"[8] CB回放: {_opCount:N0} cmds / {cbCount}CB | " +
                          $"录制: {recMs:F2}ms | 回放: {pbMs:F2}ms | 耗时: {recMs + pbMs:F2}ms | " +
                          $"新增: {created:N0}");
            }
            catch (Exception e) { AddResult($"[ERR] Test8: {e.Message}"); }
            finally
            {
                if (cbs != null)
                    for (int c = 0; c < cbs.Length; c++)
                        cbs[c].Dispose();
            }
        }

        // ═══════════════════════════════════════════════════════════════
        //  Test 9: 碎片整理
        // ═══════════════════════════════════════════════════════════════

        /// <summary>
        /// 对共享 World 执行碎片整理。
        /// 先销毁当前追踪实体的 50%（偶数索引）制造碎片，然后调用 Defragment + TrimExcess。
        /// 测量搬运耗时和实际搬运数量。销毁的实体从追踪数组中压缩移除。
        /// </summary>
        private void TestDefragment()
        {
            if (!_worldReady) return;
            GC.Collect();
            try
            {
                int destroyed = 0;
                for (int i = 0; i < _trackedCount; i += 2)
                {
                    if (_world.IsAlive(_tracked[i]))
                    {
                        _world.DestroyEntity(_tracked[i]);
                        _tracked[i] = EcsEntity.Null;
                        destroyed++;
                    }
                }

                int write = 0;
                for (int i = 0; i < _trackedCount; i++)
                {
                    if (!_tracked[i].IsNull)
                        _tracked[write++] = _tracked[i];
                }
                _trackedCount = write;

                var sw = Stopwatch.StartNew();
                int moved = _world.Defragment(_trackedCount + destroyed);
                _world.TrimExcess();
                sw.Stop();

                double ms = sw.Elapsed.TotalMilliseconds;
                AddResult($"[9] 碎片整理: 销毁{destroyed:N0} | 耗时: {ms:F2}ms | 搬运: {moved:N0} | " +
                          $"剩余: {GetWorldAliveCount():N0}");
            }
            catch (Exception e) { AddResult($"[ERR] Test9: {e.Message}"); }
        }

        // ═══════════════════════════════════════════════════════════════
        //  Test 10: 内存压力（多波次创销）
        // ═══════════════════════════════════════════════════════════════

        /// <summary>
        /// 在共享 World 上执行 10 波次创建/销毁，测试内存回收和 Chunk 池化复用。
        /// 每波创建 _opCount/10 实体 → 销毁其中一半（奇数索引）。
        /// 最终执行 Defragment + TrimExcess。
        /// 波次结束后保留存活的实体在 World 中（不追踪）。
        /// </summary>
        private void TestMemoryPressure()
        {
            if (!_worldReady) return;
            GC.Collect();
            EcsEntity* buf = null;
            try
            {
                int waveSize = Math.Max(_opCount / 10, 100);
                buf = (EcsEntity*)UnsafeUtility.Malloc(
                    sizeof(EcsEntity) * waveSize, 4, Allocator.Persistent);

                var sw = Stopwatch.StartNew();
                for (int wave = 0; wave < 10; wave++)
                {
                    for (int i = 0; i < waveSize; i++)
                        buf[i] = _world.CreateEntity(_baseSig);
                    for (int i = 1; i < waveSize; i += 2)
                        _world.DestroyEntity(buf[i]);
                }
                _world.Defragment(waveSize * 10);
                _world.TrimExcess();
                sw.Stop();

                double ms = sw.Elapsed.TotalMilliseconds;
                int totalOps = waveSize * 10 + (waveSize / 2) * 10;
                AddResult($"[10] 内存压力: 10波 x {waveSize:N0} | 耗时: {ms:F2}ms | " +
                          $"总操作: {totalOps:N0} | {Tps(totalOps, ms)} | " +
                          $"存活: {GetWorldAliveCount():N0}");
            }
            catch (Exception e) { AddResult($"[ERR] Test10: {e.Message}"); }
            finally { if (buf != null) UnsafeUtility.Free(buf, Allocator.Persistent); }
        }

        // ═══════════════════════════════════════════════════════════════
        //  Test 11: 混合负载（模拟真实帧循环）
        // ═══════════════════════════════════════════════════════════════

        /// <summary>
        /// 在共享 World 上模拟 _mixedFrames 帧的真实游戏循环：
        ///   Phase 1: 并行 Job 查询迭代（SoAMoveJob）
        ///   Phase 2: 销毁 100 个旧实体
        ///   Phase 3: 创建 100 个新实体
        ///   Phase 4: 每 100 帧 Defragment + TrimExcess
        /// 使用追踪数组的 head/tail 指针管理 spawn/despawn 实体。
        /// </summary>
        private void TestMixedWorkload()
        {
            if (!_worldReady) return;
            GC.Collect();
            EcsEntity* mixBuf = null;
            try
            {
                int mixCap = GetWorldAliveCount() + _mixedFrames * 100 + 2048;
                mixBuf = (EcsEntity*)UnsafeUtility.Malloc(
                    sizeof(EcsEntity) * mixCap, 4, Allocator.Persistent);

                int mCount = 0, mHead = 0;
                int alive = GetWorldAliveCount();

                for (int i = 0; i < _trackedCount && mCount < mixCap; i++)
                {
                    if (_world.IsAlive(_tracked[i]))
                        mixBuf[mCount++] = _tracked[i];
                }

                RefreshOffsets();
                var job = new SoAMoveJob
                {
                    PosXOff = _posXOff, PosYOff = _posYOff, PosZOff = _posZOff,
                    VelXOff = _velXOff, VelYOff = _velYOff, VelZOff = _velZOff,
                    RotRxOff = _rotRxOff, RotRyOff = _rotRyOff, RotRzOff = _rotRzOff,
                    RotWrxOff = _rotWrxOff, RotWryOff = _rotWryOff, RotWrzOff = _rotWrzOff,
                    DeltaTime = 0.016f
                };
                _query.ScheduleParallel(job, _world).Complete();

                var sw = Stopwatch.StartNew();
                for (int frame = 0; frame < _mixedFrames; frame++)
                {
                    _query.ScheduleParallel(job, _world).Complete();

                    int toDestroy = Math.Min(100, mCount - mHead);
                    for (int d = 0; d < toDestroy; d++)
                    {
                        if (_world.IsAlive(mixBuf[mHead]))
                            _world.DestroyEntity(mixBuf[mHead]);
                        mHead++;
                    }

                    for (int c = 0; c < 100 && mCount < mixCap; c++)
                        mixBuf[mCount++] = _world.CreateEntity(_baseSig);

                    if (frame % 100 == 99)
                    {
                        _world.Defragment(2000);
                        _world.TrimExcess();
                    }
                }
                sw.Stop();

                double totalMs = sw.Elapsed.TotalMilliseconds;
                double avgFrame = totalMs / _mixedFrames;
                AddResult($"[11] 混合负载: {alive:N0} base + {_mixedFrames}帧 | " +
                          $"总计: {totalMs:F1}ms | 平均帧: {avgFrame:F3}ms | " +
                          $"存活: {GetWorldAliveCount():N0}");
            }
            catch (Exception e) { AddResult($"[ERR] Test11: {e.Message}"); }
            finally { if (mixBuf != null) UnsafeUtility.Free(mixBuf, Allocator.Persistent); }
        }
    }
}
