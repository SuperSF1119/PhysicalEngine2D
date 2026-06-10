using System.Runtime.InteropServices;
using Box2DSharp.Common;
using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using UnityEngine;

namespace FixedBox2DV3.Tests
{
    #region ECS Components

    [StructLayout(LayoutKind.Sequential)]
    public struct PhysicsBodyComponent
    {
        public BodyId BodyId;
        public ShapeId ShapeId;
        public int EntityIndex;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct TransformComponent
    {
        public float PosX;
        public float PosY;
        public float RotC;
        public float RotS;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct RenderComponent
    {
        public float Radius;
        public int ShapeType; // 0=circle, 1=box
        public int Asleep;
    }

    #endregion

    #region ECS Systems (Burst Jobs)

    [BurstCompile]
    public struct SyncTransformsJob : IJobParallelFor
    {
        [ReadOnly] public NativeArray<long> SimCenterX;
        [ReadOnly] public NativeArray<long> SimCenterY;
        [ReadOnly] public NativeArray<long> SimRotC;
        [ReadOnly] public NativeArray<long> SimRotS;
        [WriteOnly] public NativeArray<TransformComponent> Transforms;

        public void Execute(int index)
        {
            const double scale = 1.0 / (1L << 32);
            Transforms[index] = new TransformComponent
            {
                PosX = (float)(SimCenterX[index] * scale),
                PosY = (float)(SimCenterY[index] * scale),
                RotC = (float)(SimRotC[index] * scale),
                RotS = (float)(SimRotS[index] * scale)
            };
        }
    }

    #endregion

    /// <summary>
    /// ECS-style stress test: 1000+ bodies with NativeArray components and Burst jobs.
    /// Attach to a GameObject. Configure body count and arena size in Inspector.
    /// </summary>
    public class PhysicsStressTest : MonoBehaviour
    {
        [Header("Arena")]
        public float ArenaHalfWidth = 50f;
        public float ArenaHalfHeight = 30f;
        public float WallThickness = 2f;

        [Header("Bodies")]
        public int BodyCount = 1000;
        public float BodyRadius = 0.3f;
        public float MaxInitialSpeed = 20f;
        public bool UseCircles = true;

        [Header("Simulation")]
        public int SubSteps = 4;
        public bool AutoStep = true;

        [Header("Visuals")]
        public Color WallColor = Color.green;
        public Color BodyColor = Color.cyan;
        public Color BodySleepColor = new Color(0.3f, 0.3f, 0.5f, 1f);

        WorldId _worldId;
        bool _initialized;
        int _stepCount;
        float _lastStepMs;
        Material _glMat;
        readonly System.Diagnostics.Stopwatch _sw = new();

        // ECS NativeArray storage
        NativeArray<PhysicsBodyComponent> _bodies;
        NativeArray<TransformComponent> _transforms;
        NativeArray<RenderComponent> _renders;
        int _entityCount;

        void Start()
        {
            CreateGLMaterial();
            InitWorld();
        }

        void OnDestroy()
        {
            DisposeNativeArrays();
            if (_initialized && _worldId.IsNotNull)
            {
                World.DestroyWorld(_worldId);
                _initialized = false;
            }
        }

        void DisposeNativeArrays()
        {
            if (_bodies.IsCreated) _bodies.Dispose();
            if (_transforms.IsCreated) _transforms.Dispose();
            if (_renders.IsCreated) _renders.Dispose();
        }

        void FixedUpdate()
        {
            if (!_initialized || !AutoStep) return;

            _sw.Restart();
            World.Step(_worldId, (FP)0.016m, SubSteps);
            _sw.Stop();
            _lastStepMs = (float)_sw.Elapsed.TotalMilliseconds;
            _stepCount++;

            SyncTransformSystem();
        }

        [ContextMenu("Init World")]
        void InitWorld()
        {
            if (_initialized && _worldId.IsNotNull)
                World.DestroyWorld(_worldId);
            DisposeNativeArrays();

            _stepCount = 0;
            _entityCount = 0;

            var worldDef = WorldDef.DefaultWorldDef();
            worldDef.Gravity = new FVector2(FP.Zero, (FP)(-10));
            _worldId = World.CreateWorld(worldDef);
            if (_worldId.IsNull)
            {
                Debug.LogError("[StressTest] Failed to create world");
                return;
            }

            _initialized = true;

            _bodies = new NativeArray<PhysicsBodyComponent>(BodyCount, Allocator.Persistent);
            _transforms = new NativeArray<TransformComponent>(BodyCount, Allocator.Persistent);
            _renders = new NativeArray<RenderComponent>(BodyCount, Allocator.Persistent);

            CreateWalls();
            SpawnBodies();

            Debug.Log($"[StressTest ECS] Initialized: {_entityCount} entities in {ArenaHalfWidth * 2}x{ArenaHalfHeight * 2} arena");
        }

        void CreateWalls()
        {
            FP hw = (FP)(decimal)ArenaHalfWidth;
            FP hh = (FP)(decimal)ArenaHalfHeight;
            FP wt = (FP)(decimal)WallThickness;
            FP halfWt = wt / 2;

            var shapeDef = ShapeDef.DefaultShapeDef();
            shapeDef.Friction = (FP)0.3m;
            shapeDef.Restitution = (FP)0.5m;

            CreateWall(new FVector2(FP.Zero, -hh - halfWt), hw + wt, halfWt, shapeDef);
            CreateWall(new FVector2(FP.Zero, hh + halfWt), hw + wt, halfWt, shapeDef);
            CreateWall(new FVector2(-hw - halfWt, FP.Zero), halfWt, hh, shapeDef);
            CreateWall(new FVector2(hw + halfWt, FP.Zero), halfWt, hh, shapeDef);
        }

        void CreateWall(FVector2 pos, FP halfW, FP halfH, ShapeDef shapeDef)
        {
            var bodyDef = BodyDef.DefaultBodyDef();
            bodyDef.Type = BodyType.StaticBody;
            bodyDef.Position = pos;
            var bodyId = World.CreateBody(_worldId, bodyDef);

            var box = Geometry.MakeBox(halfW, halfH);
            World.CreatePolygonShape(_worldId, bodyId, shapeDef, box);
        }

        void SpawnBodies()
        {
            var shapeDef = ShapeDef.DefaultShapeDef();
            shapeDef.Density = (FP)1;
            shapeDef.Friction = (FP)0.4m;
            shapeDef.Restitution = (FP)0.6m;

            FP spawnW = (FP)(decimal)(ArenaHalfWidth * 0.9f);
            FP spawnH = (FP)(decimal)(ArenaHalfHeight * 0.9f);
            FP maxSpeed = (FP)(decimal)MaxInitialSpeed;
            FP radius = (FP)(decimal)BodyRadius;

            uint seed = 12345;

            for (int i = 0; i < BodyCount; i++)
            {
                seed = LCG(seed);
                FP px = FPFromNorm(seed) * spawnW;
                seed = LCG(seed);
                FP py = FPFromNorm(seed) * spawnH;
                seed = LCG(seed);
                FP vx = FPFromNorm(seed) * maxSpeed;
                seed = LCG(seed);
                FP vy = FPFromNorm(seed) * maxSpeed;

                var bodyDef = BodyDef.DefaultBodyDef();
                bodyDef.Type = BodyType.DynamicBody;
                bodyDef.Position = new FVector2(px, py);
                bodyDef.LinearVelocity = new FVector2(vx, vy);

                var bodyId = World.CreateBody(_worldId, bodyDef);
                ShapeId shapeId;

                if (UseCircles)
                {
                    var circle = new Circle(FVector2.Zero, radius);
                    shapeId = World.CreateCircleShape(_worldId, bodyId, shapeDef, circle);
                }
                else
                {
                    var box = Geometry.MakeBox(radius, radius);
                    shapeId = World.CreatePolygonShape(_worldId, bodyId, shapeDef, box);
                }

                _bodies[i] = new PhysicsBodyComponent
                {
                    BodyId = bodyId,
                    ShapeId = shapeId,
                    EntityIndex = i
                };

                _renders[i] = new RenderComponent
                {
                    Radius = BodyRadius,
                    ShapeType = UseCircles ? 0 : 1,
                    Asleep = 0
                };

                _entityCount++;
            }
        }

        /// <summary>
        /// Sync transform system: reads body positions from solver and writes to ECS TransformComponent array.
        /// Uses BodyMoveEvents from the physics world.
        /// </summary>
        void SyncTransformSystem()
        {
            if (!_initialized || _entityCount == 0) return;

            var events = World.GetBodyEvents(_worldId);
            int count = events.MoveCount;
            var span = events.MoveEvents.Span;

            for (int i = 0; i < count && i < _entityCount; i++)
            {
                var ev = span[i];
                _transforms[i] = new TransformComponent
                {
                    PosX = (float)ev.Transform.P.X,
                    PosY = (float)ev.Transform.P.Y,
                    RotC = (float)ev.Transform.Q.C,
                    RotS = (float)ev.Transform.Q.S
                };
            }
        }

        static uint LCG(uint s) => s * 1664525u + 1013904223u;

        static FP FPFromNorm(uint s)
        {
            int signed = (int)(s >> 1);
            return (FP)signed / (FP)(int.MaxValue / 2);
        }

        #region Render System (GL)

        void CreateGLMaterial()
        {
            var shader = Shader.Find("Hidden/Internal-Colored");
            if (shader == null) return;
            _glMat = new Material(shader);
            _glMat.hideFlags = HideFlags.HideAndDontSave;
            _glMat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            _glMat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            _glMat.SetInt("_Cull", 0);
            _glMat.SetInt("_ZWrite", 0);
        }

        void OnRenderObject()
        {
            if (!_initialized || _glMat == null) return;

            _glMat.SetPass(0);
            GL.PushMatrix();
            GL.MultMatrix(transform.localToWorldMatrix);

            RenderWallSystem();
            RenderBodySystem();

            GL.PopMatrix();
        }

        void RenderWallSystem()
        {
            GL.Begin(GL.LINES);
            GL.Color(WallColor);

            float w = ArenaHalfWidth;
            float h = ArenaHalfHeight;

            GL.Vertex3(-w, -h, 0); GL.Vertex3(w, -h, 0);
            GL.Vertex3(-w, h, 0); GL.Vertex3(w, h, 0);
            GL.Vertex3(-w, -h, 0); GL.Vertex3(-w, h, 0);
            GL.Vertex3(w, -h, 0); GL.Vertex3(w, h, 0);

            GL.End();
        }

        void RenderBodySystem()
        {
            GL.Begin(GL.LINES);

            for (int i = 0; i < _entityCount; i++)
            {
                var t = _transforms[i];
                var r = _renders[i];

                GL.Color(r.Asleep != 0 ? BodySleepColor : BodyColor);

                if (r.ShapeType == 0)
                    DrawCircleGL(t.PosX, t.PosY, r.Radius, 8);
                else
                    DrawBoxGL(t.PosX, t.PosY, r.Radius, r.Radius, t.RotC, t.RotS);
            }

            GL.End();
        }

        static void DrawCircleGL(float cx, float cy, float r, int segments)
        {
            float step = 2f * Mathf.PI / segments;
            for (int i = 0; i < segments; i++)
            {
                float a0 = i * step;
                float a1 = (i + 1) * step;
                GL.Vertex3(cx + Mathf.Cos(a0) * r, cy + Mathf.Sin(a0) * r, 0);
                GL.Vertex3(cx + Mathf.Cos(a1) * r, cy + Mathf.Sin(a1) * r, 0);
            }
        }

        static void DrawBoxGL(float cx, float cy, float hw, float hh, float cosA, float sinA)
        {
            float[] lx = { -hw, hw, hw, -hw };
            float[] ly = { -hh, -hh, hh, hh };
            for (int i = 0; i < 4; i++)
            {
                int j = (i + 1) % 4;
                float x0 = cx + lx[i] * cosA - ly[i] * sinA;
                float y0 = cy + lx[i] * sinA + ly[i] * cosA;
                float x1 = cx + lx[j] * cosA - ly[j] * sinA;
                float y1 = cy + lx[j] * sinA + ly[j] * cosA;
                GL.Vertex3(x0, y0, 0);
                GL.Vertex3(x1, y1, 0);
            }
        }

        #endregion

        void OnGUI()
        {
            if (!_initialized) return;
            GUILayout.BeginArea(new Rect(10, 10, 400, 140));
            var style = new GUIStyle(GUI.skin.label) { richText = true, fontSize = 16 };
            GUILayout.Label("<b>FixedBox2DV3 ECS Stress Test</b>", style);
            GUILayout.Label($"Entities: {_entityCount} | Steps: {_stepCount}");
            GUILayout.Label($"Step: {_lastStepMs:F2}ms | Components: Body/Transform/Render");
            GUILayout.Label($"NativeArrays: {_bodies.Length} PhysicsBody + {_transforms.Length} Transform + {_renders.Length} Render");
            if (GUILayout.Button("Reset"))
                InitWorld();
            GUILayout.EndArea();
        }
    }
}
