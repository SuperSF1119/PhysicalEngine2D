using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using CustomECS;
using NUnit.Framework;
using Unity.Collections.LowLevel.Unsafe;
#if UNITY_EDITOR
using UnityEditor;
#endif
using UnityEngine;
using UnityEngine.TestTools;

namespace CustomECS.Physics.PlayModeTests
{
    [TestFixture]
    public unsafe class RandomCollision1000VisualTest
    {
        const int BodyCount = 2000;
        // Fast diagnostic switches for this manual stress test.
#if UNITY_EDITOR
        const string LogPreferencePrefix = "CustomECS.Physics.PlayModeTests.RandomCollision1000VisualTest.";
        internal static bool EnableRandomCollisionDiagnostics = LoadLogPreference("AllLogs", true);
        internal static bool EnableConsoleInfoLogs = LoadLogPreference("InfoLogs", true);
        internal static bool EnableConsoleWarningLogs = LoadLogPreference("WarningLogs", true);
        internal static bool EnableCellBodyCountLogs = LoadLogPreference("CellBodyCountLogs", true);
        internal static bool EnableTraceDocuments = LoadLogPreference("TraceDocuments", true);
        internal static bool EnableRotationDiagnostics = LoadLogPreference("RotationDiagnostics", true);
        internal static bool EnableJobCompletionTraceLogs = LoadLogPreference("JobCompletionTraceLogs", true);
#else
        internal static bool EnableRandomCollisionDiagnostics = true;
        internal static bool EnableConsoleInfoLogs = true;
        internal static bool EnableConsoleWarningLogs = true;
        internal static bool EnableCellBodyCountLogs = true;
        internal static bool EnableTraceDocuments = true;
        internal static bool EnableRotationDiagnostics = true;
        internal static bool EnableJobCompletionTraceLogs = true;
#endif
        const float RegionLeft = 2f;
        const float RegionRight = 62f;
        const float RegionBottom = 2f;
        const float RegionTop = 34f;
        const float MinBodyRadius = 0.34f;
        const float MaxBodyRadius = 0.42f;
        const int TraceWriteEverySteps = 30;
        const int TraceMaxSnapshots = 120;
        const int TraceMaxBodyRowsPerSnapshot = BodyCount;
        const int TraceMaxPairRowsPerSnapshot = BodyCount * 16;
        const int AnalysisMaxPairRowsPerSnapshot = 128;
        const int CellBodyCountLogEverySteps = TraceWriteEverySteps;
        const int TargetBodiesPerCellForGrid = 32;
        const string TestSettingsConfigAssetPath = "Assets/NewFixedPhysics/Tests/Setting/PhysicsSettingsConfig.asset";
        const string TraceRelativePathUnderAssets = "NewFixedPhysics/Tests/PlayMode/RandomCollision1000_BroadNarrowTrace.md";
        const string AnalysisRelativePathUnderAssets = "NewFixedPhysics/Tests/PlayMode/RandomCollision1000_BroadNarrowTrace_UnityAnalysis.md";

        internal static bool EffectiveConsoleInfoLogs
        {
            get { return EnableRandomCollisionDiagnostics && EnableConsoleInfoLogs; }
        }

        internal static bool EffectiveConsoleWarningLogs
        {
            get { return EnableRandomCollisionDiagnostics && EnableConsoleWarningLogs; }
        }

        internal static bool EffectiveCellBodyCountLogs
        {
            get { return EnableRandomCollisionDiagnostics && EnableCellBodyCountLogs; }
        }

        internal static bool EffectiveTraceDocuments
        {
            get { return EnableRandomCollisionDiagnostics && EnableTraceDocuments; }
        }

        internal static bool EffectiveRotationDiagnostics
        {
            get { return EnableRandomCollisionDiagnostics && EnableRotationDiagnostics; }
        }

        internal static bool EffectiveJobCompletionTraceLogs
        {
            get { return EnableRandomCollisionDiagnostics && EnableJobCompletionTraceLogs; }
        }

#if UNITY_EDITOR
        internal static void SaveLogPreferences()
        {
            EditorPrefs.SetBool(LogPreferencePrefix + "AllLogs", EnableRandomCollisionDiagnostics);
            EditorPrefs.SetBool(LogPreferencePrefix + "InfoLogs", EnableConsoleInfoLogs);
            EditorPrefs.SetBool(LogPreferencePrefix + "WarningLogs", EnableConsoleWarningLogs);
            EditorPrefs.SetBool(LogPreferencePrefix + "CellBodyCountLogs", EnableCellBodyCountLogs);
            EditorPrefs.SetBool(LogPreferencePrefix + "TraceDocuments", EnableTraceDocuments);
            EditorPrefs.SetBool(LogPreferencePrefix + "RotationDiagnostics", EnableRotationDiagnostics);
            EditorPrefs.SetBool(LogPreferencePrefix + "JobCompletionTraceLogs", EnableJobCompletionTraceLogs);
        }

        static bool LoadLogPreference(string key, bool defaultValue)
        {
            return EditorPrefs.GetBool(LogPreferencePrefix + key, defaultValue);
        }
#endif

        static readonly FP Dt = FP.FromFloat(1f / 60f);
        static readonly Color NormalColor = new Color(0.1f, 0.9f, 0.25f, 1f);
        static readonly Color BroadPhasePairColor = new Color(0.12f, 0.45f, 1f, 1f);
        static readonly Color NarrowPhaseContactColor = new Color(1f, 0.12f, 0.08f, 1f);
        static readonly Color CellGridColor = new Color(1f, 0.88f, 0.05f, 0.45f);
        static readonly Color FatAabbColor = new Color(1f, 0.48f, 0.05f, 0.7f);
        const float CellGridLineWidthPixels = 0.5f;

        readonly List<EcsEntity> _dynamicEntities = new List<EcsEntity>(BodyCount);
        readonly List<GameObject> _dynamicVisuals = new List<GameObject>(BodyCount);
        readonly List<GameObject> _fatAabbVisuals = new List<GameObject>(BodyCount);
        readonly List<bool> _dynamicVisualBroadPhasePairs = new List<bool>(BodyCount);
        readonly List<bool> _dynamicVisualNarrowPhaseContacts = new List<bool>(BodyCount);
        readonly List<int> _dynamicVisualBroadPhasePairCounts = new List<int>(BodyCount);
        readonly List<int> _dynamicVisualNarrowPhaseContactCounts = new List<int>(BodyCount);
        readonly List<int> _dynamicVisualSensorOverlapCounts = new List<int>(BodyCount);
        readonly List<List<int>> _dynamicVisualBroadPhaseCellIds = new List<List<int>>(BodyCount);
        readonly List<List<int>> _dynamicVisualNarrowPhaseCellIds = new List<List<int>>(BodyCount);
        readonly List<List<int>> _dynamicVisualSensorCellIds = new List<List<int>>(BodyCount);
        readonly Dictionary<int, int> _visualIndexByEntityIndex = new Dictionary<int, int>(BodyCount);
        readonly Dictionary<int, RandomCollision1000BodyDebugInfo> _bodyInfoByEntityIndex =
            new Dictionary<int, RandomCollision1000BodyDebugInfo>(BodyCount);
        readonly Dictionary<ulong, NarrowPhasePairTrace> _narrowPhaseTraceByPairKey =
            new Dictionary<ulong, NarrowPhasePairTrace>(BodyCount);
        readonly List<GameObject> _ownedObjects = new List<GameObject>(BodyCount + 8);
        readonly StringBuilder _traceBuilder = new StringBuilder(128 * 1024);
        readonly StringBuilder _analysisBuilder = new StringBuilder(128 * 1024);
        readonly StringBuilder _cellBodyCountLogBuilder = new StringBuilder(2048);


        PhysicsWorld _world;
        bool _worldCreated;
        Camera _camera;
        Material _lineMaterial;
        TextMesh _statsText;
        int _frameIndex;
        int _simulationStepIndex;
        int _rotationDiagnosticLogCount;
        int _lastApproxOverlapCount;
        int _traceSnapshotCount;
        int _lastTraceStepIndex;
        int _lastCellBodyCountLogStep;
        int[] _cellBodyCounts;
        string _traceDocumentPath;
        string _analysisDocumentPath;

        enum BasicShape
        {
            Circle,
            Triangle,
            Square
        }

        struct ShapeDebugSnapshot
        {
            public int EntityId;
            public int EntityIndex;
            public int EntityVersion;
            public int SlotIndex;
            public int PackedShapeId;
            public int ShapeType;
            public int ShapeFlags;
            public short GroupIndex;
            public uint CategoryBits;
            public uint MaskBits;
            public int LocalMinX;
            public int LocalMinY;
            public int LocalMaxX;
            public int LocalMaxY;
            public int WorldMinX;
            public int WorldMinY;
            public int WorldMaxX;
            public int WorldMaxY;
            public int AnchorCell;
            public int CellTrackerId;
            public int CellCount;
            public int Revision;
            public string CellIds;
            public string ProxyKeys;
            public int FatMinX;
            public int FatMinY;
            public int FatMaxX;
            public int FatMaxY;
        }


        struct NarrowPhasePairTrace
        {
            public bool HasContact;
            public bool HasSensorOverlap;
            public int CellId;
            public int PointCount;
            public byte PairTypeTag;
            public byte FlagsA;
            public byte FlagsB;
        }

        struct AnalysisPairSnapshot
        {
            public int CellId;
            public byte PairType;
            public ShapeDebugSnapshot ShapeA;
            public ShapeDebugSnapshot ShapeB;
            public string AabbNarrowResult;
            public string UnityResult;
        }

        [SetUp]
        public void SetUp()
        {
            _dynamicEntities.Clear();
            _dynamicVisuals.Clear();
            _fatAabbVisuals.Clear();
            _dynamicVisualBroadPhasePairs.Clear();
            _dynamicVisualNarrowPhaseContacts.Clear();
            _dynamicVisualBroadPhasePairCounts.Clear();
            _dynamicVisualNarrowPhaseContactCounts.Clear();
            _dynamicVisualSensorOverlapCounts.Clear();
            _dynamicVisualBroadPhaseCellIds.Clear();
            _dynamicVisualNarrowPhaseCellIds.Clear();
            _dynamicVisualSensorCellIds.Clear();
            _visualIndexByEntityIndex.Clear();
            _bodyInfoByEntityIndex.Clear();
            _narrowPhaseTraceByPairKey.Clear();
            _ownedObjects.Clear();
            _worldCreated = false;
            _frameIndex = 0;
            _lastApproxOverlapCount = 0;
            _traceSnapshotCount = 0;
            _lastTraceStepIndex = -1;
            _lastCellBodyCountLogStep = -1;
            _cellBodyCounts = null;
            _traceDocumentPath = null;
            _analysisDocumentPath = null;
            _traceBuilder.Length = 0;
            _analysisBuilder.Length = 0;
            _cellBodyCountLogBuilder.Length = 0;

            _lineMaterial = new Material(Shader.Find("Sprites/Default"));
            CreateCamera();
            CreateStatsText();
        }

        [TearDown]
        public void TearDown()
        {
            FinishTraceDocument();

            for (int i = 0; i < _ownedObjects.Count; i++)
            {
                if (_ownedObjects[i] != null)
                    UnityEngine.Object.Destroy(_ownedObjects[i]);
            }

            _ownedObjects.Clear();
            _dynamicEntities.Clear();
            _dynamicVisuals.Clear();
            _fatAabbVisuals.Clear();
            _dynamicVisualBroadPhasePairs.Clear();
            _dynamicVisualNarrowPhaseContacts.Clear();
            _dynamicVisualBroadPhasePairCounts.Clear();
            _dynamicVisualNarrowPhaseContactCounts.Clear();
            _dynamicVisualSensorOverlapCounts.Clear();
            _dynamicVisualBroadPhaseCellIds.Clear();
            _dynamicVisualNarrowPhaseCellIds.Clear();
            _dynamicVisualSensorCellIds.Clear();
            _visualIndexByEntityIndex.Clear();
            _bodyInfoByEntityIndex.Clear();
            _narrowPhaseTraceByPairKey.Clear();
            _cellBodyCounts = null;
            _traceBuilder.Length = 0;
            _analysisBuilder.Length = 0;
            _cellBodyCountLogBuilder.Length = 0;

            if (_lineMaterial != null)
            {
                UnityEngine.Object.Destroy(_lineMaterial);
                _lineMaterial = null;
            }

            if (_worldCreated)
            {
                _world.Dispose();
                _world = default;
                _worldCreated = false;
            }
        }

        [UnityTest]
        [Explicit("Manual visual stress scene. Select and run this test, then stop Play Mode manually when finished.")]
        [Timeout(int.MaxValue)]
        public IEnumerator Visual_10RandomBasicShapes_NoGravity_RunsUntilStopped()
        {
            CreatePhysicsWorld();
            CreateCellGrid();
            CreateBounds();
            CreateRandomBodies();
            InitializeTraceDocument();

            Assert.That(_dynamicEntities.Count, Is.EqualTo(BodyCount));

            while (true)
            {
                ApplyRuntimeLoggingSettings();
                if (EffectiveRotationDiagnostics)
                    DumpInvalidRotations("PreStep");
                _world.Step(Dt);
                _simulationStepIndex++;
                if (EffectiveRotationDiagnostics)
                    DumpInvalidRotations("PostStep");
                if (EffectiveTraceDocuments)
                    WriteTraceSnapshotIfNeeded();
                if (EffectiveCellBodyCountLogs)
                    LogCellBodyCountsIfNeeded();
                KeepBodiesInsideRegion();
                if (EffectiveRotationDiagnostics)
                    DumpInvalidRotations("PostKeepInsideRegion");
                SyncVisuals();
                UpdateStatsText();
                yield return null;
            }
        }

        void CreateCamera()
        {
            var cameraObject = new GameObject("RandomCollision1000_Camera");
            _ownedObjects.Add(cameraObject);

            _camera = cameraObject.AddComponent<Camera>();
            _camera.orthographic = true;
            _camera.orthographicSize = 24f;
            _camera.transform.position = new Vector3(32f, 18f, -10f);
            _camera.backgroundColor = new Color(0.035f, 0.04f, 0.055f);
            _camera.clearFlags = CameraClearFlags.SolidColor;
            cameraObject.tag = "MainCamera";
        }

        void CreateStatsText()
        {
            var textObject = new GameObject("RandomCollision1000_Stats");
            _ownedObjects.Add(textObject);

            _statsText = textObject.AddComponent<TextMesh>();
            _statsText.anchor = TextAnchor.UpperLeft;
            _statsText.alignment = TextAlignment.Left;
            _statsText.characterSize = 0.55f;
            _statsText.fontSize = 48;
            _statsText.color = new Color(0.88f, 0.94f, 1f, 0.9f);
            _statsText.text = $"Bodies: {BodyCount}\nTouching contacts: 0";
            textObject.transform.position = new Vector3(2.2f, 39.5f, 0f);
        }

        void CreatePhysicsWorld()
        {
            PhysicsSettingsConfig config = LoadPhysicsSettingsConfig();
            PhysicsSettings settings;
            if (config != null)
            {
                settings = config.ToPhysicsSettings();
                settings.EnableJobCompletionLogging = EffectiveJobCompletionTraceLogs;
                if (EffectiveConsoleInfoLogs)
                {
                    UnityEngine.Debug.Log(
                        $"[RandomCollision1000] Loaded PhysicsSettingsConfig '{config.name}'. " +
                        $"Grid={settings.GridW}x{settings.GridH}, CellQ16={settings.GridCellSize}, " +
                        $"JobCompletionLog={settings.EnableJobCompletionLogging}");
                }
            }
            else
            {
                settings = PhysicsSettings.Default();
                settings.Gravity = FVector2.Zero;
                settings.SetEstimatedGridFromRadius(
                    FP.FromFloat(RegionRight), FP.FromFloat(RegionTop),
                    FP.FromFloat(MaxBodyRadius), FP.FromFloat(MinBodyRadius));
                settings.FatAABBMargin = FP.FromFloat(0.18f);
                settings.EnableContinuous = false;
                settings.EnableSleep = false;
                settings.EnableWarmStarting = true;
                settings.EnableJobCompletionLogging = EffectiveJobCompletionTraceLogs;
                settings.RestitutionThreshold = FP.FromFloat(0.1f);
            }

            EnsureGridFitsStressRegion(ref settings);

            PhysicsWorld.CreateInPlace(ref _world, settings);
            _worldCreated = true;
            ApplyRuntimeLoggingSettings();
        }

        void ApplyRuntimeLoggingSettings()
        {
            if (!_worldCreated)
                return;

            _world.Settings.EnableJobCompletionLogging = EffectiveJobCompletionTraceLogs;
        }

        static void EnsureGridFitsStressRegion(ref PhysicsSettings settings)
        {
            float currentCellSize = settings.GridCellSize / 65536f;
            float currentWidth = settings.GridW * currentCellSize;
            float currentHeight = settings.GridH * currentCellSize;
            int currentCellCount = settings.GridW * settings.GridH;
            int minCellCountForDensity =
                (BodyCount + TargetBodiesPerCellForGrid - 1) / TargetBodiesPerCellForGrid;

            bool invalidGrid =
                settings.GridCellSize <= 0 ||
                settings.GridW <= 0 ||
                settings.GridH <= 0;
            bool missesRegion =
                currentWidth < RegionRight ||
                currentHeight < RegionTop;
            bool tooCoarseForStress =
                currentCellCount < minCellCountForDensity;

            if (!invalidGrid && !missesRegion && !tooCoarseForStress)
                return;

            float regionWidth = RegionRight;
            float regionHeight = RegionTop;
            float regionArea = regionWidth * regionHeight;
            float densityCellSize = Mathf.Sqrt(regionArea / minCellCountForDensity);
            float radiusCellFloor = MaxBodyRadius * 4f;
            float cellSize = Mathf.Max(radiusCellFloor, densityCellSize);

            settings.GridCellSize = FloatToQ16(cellSize);
            settings.GridW = Mathf.Max(1, Mathf.CeilToInt(regionWidth / cellSize));
            settings.GridH = Mathf.Max(1, Mathf.CeilToInt(regionHeight / cellSize));

            if (EffectiveConsoleWarningLogs)
            {
                UnityEngine.Debug.LogWarning(
                    "[RandomCollision1000] PhysicsSettings grid adjusted for stress test. " +
                    $"reason invalid={invalidGrid}, missesRegion={missesRegion}, tooCoarse={tooCoarseForStress}; " +
                    $"old Grid={currentCellCount} cells ({currentWidth:F2}x{currentHeight:F2}, cell={currentCellSize:F3}), " +
                    $"new Grid={settings.GridW}x{settings.GridH}, cell={cellSize:F3}, " +
                    $"targetBodiesPerCell={TargetBodiesPerCellForGrid}.");
            }
        }

        static int FloatToQ16(float value)
        {
            if (value <= 0f)
                return 0;

            double q16 = value * 65536.0;
            if (q16 >= int.MaxValue)
                return int.MaxValue;

            return Mathf.RoundToInt((float)q16);
        }

        static PhysicsSettingsConfig LoadPhysicsSettingsConfig()
        {
            PhysicsSettingsConfig config =
                Resources.Load<PhysicsSettingsConfig>(PhysicsSettingsConfig.DefaultResourcesPath);
            if (config != null)
            {
                if (EffectiveConsoleInfoLogs)
                {
                    UnityEngine.Debug.Log(
                        $"[RandomCollision1000] Loaded PhysicsSettingsConfig from Resources/{PhysicsSettingsConfig.DefaultResourcesPath}.");
                }
                return config;
            }

#if UNITY_EDITOR
            config = AssetDatabase.LoadAssetAtPath<PhysicsSettingsConfig>(TestSettingsConfigAssetPath);
            if (config != null)
            {
                if (EffectiveConsoleInfoLogs)
                    UnityEngine.Debug.Log($"[RandomCollision1000] Loaded PhysicsSettingsConfig from {TestSettingsConfigAssetPath}.");
                return config;
            }

            string[] guids = AssetDatabase.FindAssets("t:PhysicsSettingsConfig");
            if (guids == null || guids.Length == 0)
                return null;

            var paths = new List<string>(guids.Length);
            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (!string.IsNullOrEmpty(path))
                    paths.Add(path);
            }

            paths.Sort(StringComparer.Ordinal);
            for (int i = 0; i < paths.Count; i++)
            {
                config = AssetDatabase.LoadAssetAtPath<PhysicsSettingsConfig>(paths[i]);
                if (config == null)
                    continue;

                if (paths.Count > 1)
                {
                    if (EffectiveConsoleWarningLogs)
                    {
                        UnityEngine.Debug.LogWarning(
                            $"[RandomCollision1000] Found {paths.Count} PhysicsSettingsConfig assets. " +
                            $"Using first sorted path: {paths[i]}");
                    }
                }
                else
                {
                    if (EffectiveConsoleInfoLogs)
                        UnityEngine.Debug.Log($"[RandomCollision1000] Loaded PhysicsSettingsConfig from {paths[i]}.");
                }

                return config;
            }
#endif

            return null;
        }

        void CreateBounds()
        {
            var bounds = new[]
            {
                new Vector3(RegionLeft, RegionBottom, 0f),
                new Vector3(RegionRight, RegionBottom, 0f),
                new Vector3(RegionRight, RegionTop, 0f),
                new Vector3(RegionLeft, RegionTop, 0f)
            };
            _ownedObjects.Add(CreateLineVisual("RandomCollision1000_Bounds", bounds, true, 0.08f, new Color(0.85f, 0.88f, 0.94f, 0.85f)));
        }

        void CreateCellGrid()
        {
            float cellSize = _world.BroadPhase.GridCellSize / (float)(1 << 16);
            float width = _world.BroadPhase.GridW * cellSize;
            float height = _world.BroadPhase.GridH * cellSize;
            float lineWidth = GetCameraPixelWorldHeight(CellGridLineWidthPixels);

            for (int x = 0; x <= _world.BroadPhase.GridW; x++)
            {
                float px = x * cellSize;
                var points = new[]
                {
                    new Vector3(px, 0f, 0f),
                    new Vector3(px, height, 0f)
                };
                _ownedObjects.Add(CreateLineVisual($"RandomCollision1000_CellGrid_V{x}", points, false, lineWidth, CellGridColor, -10));
            }

            for (int y = 0; y <= _world.BroadPhase.GridH; y++)
            {
                float py = y * cellSize;
                var points = new[]
                {
                    new Vector3(0f, py, 0f),
                    new Vector3(width, py, 0f)
                };
                _ownedObjects.Add(CreateLineVisual($"RandomCollision1000_CellGrid_H{y}", points, false, lineWidth, CellGridColor, -10));
            }
        }

        float GetCameraPixelWorldHeight(float pixels)
        {
            int pixelHeight = _camera != null && _camera.pixelHeight > 0 ? _camera.pixelHeight : Screen.height;
            if (_camera == null || !_camera.orthographic || pixelHeight <= 0)
                return 0.08f;

            return Mathf.Max(0.01f, _camera.orthographicSize * 2f * pixels / pixelHeight);
        }

        void CreateRandomBodies()
        {
            int randomSeed = unchecked((int)(DateTime.UtcNow.Ticks ^ Environment.TickCount));
            var random = new System.Random(randomSeed);
            if (EffectiveConsoleInfoLogs)
                UnityEngine.Debug.Log($"[RandomCollision1000] Random body seed: {randomSeed}");

            float spawnLeft = RegionLeft + 2f;
            float spawnRight = RegionRight - 2f;
            float spawnBottom = RegionBottom + 2f;
            float spawnTop = RegionTop - 2f;

            for (int i = 0; i < BodyCount; i++)
            {
                float x = NextRange(random, spawnLeft, spawnRight);
                float y = NextRange(random, spawnBottom, spawnTop);
                float radius = NextRange(random, MinBodyRadius, MaxBodyRadius);
                float speed = NextRange(random, 4.0f, 7.0f);
                float direction = NextRange(random, 0f, Mathf.PI * 2f);
                float angle = NextRange(random, 0f, Mathf.PI * 2f);
                float angularVelocity = NextRange(random, -3.5f, 3.5f);
                var velocity = new FVector2(
                    FP.FromFloat(Mathf.Cos(direction) * speed),
                    FP.FromFloat(Mathf.Sin(direction) * speed));

                BasicShape shape = (BasicShape)random.Next(0, 3);
                Color color = NormalColor;

                if (shape == BasicShape.Circle)
                {
                    AddDynamicCircle(FP.FromFloat(x), FP.FromFloat(y), FP.FromFloat(radius),
                        velocity, FP.FromFloat(angularVelocity), color);
                }
                else
                {
                    Polygon polygon = shape == BasicShape.Triangle
                        ? MakeTriangle(FP.FromFloat(radius))
                        : ConvexHullBuilder.MakeSquare(FP.FromFloat(radius));

                    AddDynamicPolygon(FP.FromFloat(x), FP.FromFloat(y), polygon,
                        FP.FromFloat(angle), velocity, FP.FromFloat(angularVelocity), color, shape);
                }
            }
        }

        EcsEntity AddDynamicCircle(FP posX, FP posY, FP radius, FVector2 velocity, FP angularVelocity, Color color)
        {
            var sig = ArchetypeSignature.Of<
                PhysTransform, PhysMotion, PhysMassProps, PhysForceAccum,
                PhysBodyState, CircleGeo_0, CircleGeo_1, ShapeBP_S0>();
            sig.Set(EcsComponentType<ShapeMat_S0>.BitIndex);
            sig.Set(EcsComponentType<ShapeCold_S0>.BitIndex);
            sig.Set(EcsComponentType<ShapeBP_S1>.BitIndex);
            sig.Set(EcsComponentType<ShapeMat_S1>.BitIndex);
            sig.Set(EcsComponentType<ShapeCold_S1>.BitIndex);

            EcsEntity entity = _world.EcsWorld.CreateEntity(sig);
            int entityIndex = entity.Index;
            RefreshWorldPointers(entityIndex);

            FP density = FP.One;
            FP area = FP.Pi * radius * radius;
            FP mass = density * area;
            FP inertia = FP.Half * mass * radius * radius;

            SetBodyComponents(entity, posX, posY, FP.Zero, BodyType.Dynamic,
                velocity, angularVelocity, FP.Zero, radius, radius,
                InverseOrZero(mass), InverseOrZero(inertia));

            _world.EcsWorld.SetComponent(entity, new CircleGeo_0
            {
                CenterX = FP.Zero.RawValue,
                CenterY = FP.Zero.RawValue,
                Radius = radius.RawValue,
                RadiusSq = (radius * radius).RawValue
            });
            _world.EcsWorld.SetComponent(entity, new CircleGeo_1
            {
                CenterX = FP.Zero.RawValue,
                CenterY = FP.Zero.RawValue,
                Radius = radius.RawValue,
                RadiusSq = (radius * radius).RawValue
            });

            InitBodyCold(entityIndex, BodyType.Dynamic, enableSleep: false);
            LinkDynamicBody(entityIndex);
            CreateShape(entityIndex, 0, ShapeType.Circle, posX, posY, -radius, -radius, radius, radius,
                density, FP.Zero, FP.Zero, (byte)(ShapeBPFlags.EnableContactEvents | ShapeBPFlags.EnableHitEvents));
            CreateShape(entityIndex, 1, ShapeType.Circle, posX, posY, -radius, -radius, radius, radius,
                FP.Zero, FP.Zero, FP.Zero, (byte)(ShapeBPFlags.IsSensor | ShapeBPFlags.EnableSensorEvents | ShapeBPFlags.PreciseSensor));

            AddDynamicVisual(entity, CreateCircleVisual($"Body_{entityIndex}_Circle", (float)radius, color));
            return entity;
        }

        EcsEntity AddDynamicPolygon(
            FP posX, FP posY, Polygon polygon, FP angle,
            FVector2 velocity, FP angularVelocity, Color color, BasicShape shape)
        {
            var sig = ArchetypeSignature.Of<
                PhysTransform, PhysMotion, PhysMassProps, PhysForceAccum,
                PhysBodyState, PolygonGeo_0, PolygonGeo_1, ShapeBP_S0>();
            sig.Set(EcsComponentType<ShapeMat_S0>.BitIndex);
            sig.Set(EcsComponentType<ShapeCold_S0>.BitIndex);
            sig.Set(EcsComponentType<ShapeBP_S1>.BitIndex);
            sig.Set(EcsComponentType<ShapeMat_S1>.BitIndex);
            sig.Set(EcsComponentType<ShapeCold_S1>.BitIndex);

            EcsEntity entity = _world.EcsWorld.CreateEntity(sig);
            int entityIndex = entity.Index;
            RefreshWorldPointers(entityIndex);

            FP density = FP.One;
            MassData mass = MassComputation.ComputePolygonMass(in polygon, density);
            GetPolygonAabb(in polygon, out FP minX, out FP minY, out FP maxX, out FP maxY);

            FP halfW = MaxAbs(minX, maxX);
            FP halfH = MaxAbs(minY, maxY);
            SetBodyComponents(entity, posX, posY, angle, BodyType.Dynamic,
                velocity, angularVelocity, FP.Zero, halfW, halfH,
                InverseOrZero(mass.Mass), InverseOrZero(mass.RotationalInertia));

            _world.EcsWorld.SetComponent(entity, ToPolygonGeo(in polygon));
            _world.EcsWorld.SetComponent(entity, ToPolygonGeoSlot1(in polygon));

            InitBodyCold(entityIndex, BodyType.Dynamic, enableSleep: false);
            LinkDynamicBody(entityIndex);
            CreateShape(entityIndex, 0, ShapeType.Polygon, posX, posY, minX, minY, maxX, maxY,
                density, polygon.Centroid.X, polygon.Centroid.Y, (byte)(ShapeBPFlags.EnableContactEvents | ShapeBPFlags.EnableHitEvents));
            CreateShape(entityIndex, 1, ShapeType.Polygon, posX, posY, minX, minY, maxX, maxY,
                FP.Zero, polygon.Centroid.X, polygon.Centroid.Y, (byte)(ShapeBPFlags.IsSensor | ShapeBPFlags.EnableSensorEvents | ShapeBPFlags.PreciseSensor));

            AddDynamicVisual(entity, CreatePolygonVisual($"Body_{entityIndex}_{shape}", in polygon, color));
            return entity;
        }

        void SetBodyComponents(
            EcsEntity entity, FP posX, FP posY, FP angle, BodyType bodyType,
            FVector2 velocity, FP angularVelocity, FP gravityScale,
            FP halfW, FP halfH, FP invMass, FP invInertia)
        {
            _world.EcsWorld.SetComponent(entity, new PhysTransform
            {
                PosX = posX.RawValue,
                PosY = posY.RawValue,
                RotC = FP.Cos(angle).RawValue,
                RotS = FP.Sin(angle).RawValue
            });

            _world.EcsWorld.SetComponent(entity, new PhysMotion
            {
                LinVelX = velocity.X.RawValue,
                LinVelY = velocity.Y.RawValue,
                AngVel = angularVelocity.RawValue,
                GravityScale = gravityScale.RawValue
            });

            _world.EcsWorld.SetComponent(entity, new PhysMassProps
            {
                InvMass = invMass.RawValue,
                InvInertia = invInertia.RawValue,
                LinDamping = FP.Zero.RawValue,
                AngDamping = FP.Zero.RawValue
            });

            _world.EcsWorld.SetComponent(entity, new PhysForceAccum
            {
                ForceX = FP.Zero.RawValue,
                ForceY = FP.Zero.RawValue,
                Torque = FP.Zero.RawValue,
                Pad = 0
            });

            _world.EcsWorld.SetComponent(entity, new PhysBodyState
            {
                HalfW = halfW.RawValue,
                HalfH = halfH.RawValue,
                BodyType = (byte)bodyType,
                Flags = 0,
                MotionLocks = 0
            });
        }

        void RefreshWorldPointers(int minEntityCapacity)
        {
            _world.EnsureEntityCapacity(minEntityCapacity + 1);
            _world.ArchetypeCount = _world.EcsWorld.ArchetypeCount;
            _world.ArchetypesPtr = _world.EcsWorld.GetArchetype(0);
            _world.EntityStorePtr = _world.EcsWorld.EntityStorePtr;
        }

        void InitBodyCold(int entityIndex, BodyType bodyType, bool enableSleep)
        {
            SideStoreBlock* bodyCold = (SideStoreBlock*)UnsafeUtility.AddressOf(ref _world.BodyCold);

            ((int*)bodyCold->GetArrayRaw(BodyColdFields.IslandId))[entityIndex] = IslandConstants.NullIndex;
            ((int*)bodyCold->GetArrayRaw(BodyColdFields.IslandPrev))[entityIndex] = IslandConstants.NullIndex;
            ((int*)bodyCold->GetArrayRaw(BodyColdFields.IslandNext))[entityIndex] = IslandConstants.NullIndex;
            ((int*)bodyCold->GetArrayRaw(BodyColdFields.HeadContactKey))[entityIndex] = IslandConstants.NullIndex;
            ((int*)bodyCold->GetArrayRaw(BodyColdFields.HeadJointKey))[entityIndex] = IslandConstants.NullIndex;
            ((int*)bodyCold->GetArrayRaw(BodyColdFields.ContactCount))[entityIndex] = 0;
            ((int*)bodyCold->GetArrayRaw(BodyColdFields.JointCount))[entityIndex] = 0;
            ((long*)bodyCold->GetArrayRaw(BodyColdFields.LocalCenterX))[entityIndex] = FP.Zero.RawValue;
            ((long*)bodyCold->GetArrayRaw(BodyColdFields.LocalCenterY))[entityIndex] = FP.Zero.RawValue;
            ((long*)bodyCold->GetArrayRaw(BodyColdFields.SleepTime))[entityIndex] = FP.Zero.RawValue;
            ((long*)bodyCold->GetArrayRaw(BodyColdFields.SleepThreshold))[entityIndex] = FP.Zero.RawValue;
            ((byte*)bodyCold->GetArrayRaw(BodyColdFields.Flags))[entityIndex] =
                enableSleep ? (byte)BodyColdFlags.EnableSleep : (byte)0;
            ((byte*)bodyCold->GetArrayRaw(BodyColdFields.ColdBodyType))[entityIndex] = (byte)bodyType;
            ((ulong*)bodyCold->GetArrayRaw(BodyColdFields.UserData))[entityIndex] = 0;

            byte* noCollide = (byte*)bodyCold->GetArrayRaw(BodyColdFields.NoCollideBodyIds);
            UnsafeUtility.MemSet(noCollide + entityIndex * 16, 0xFF, 16);
        }

        void LinkDynamicBody(int entityIndex)
        {
            int islandId = _world.IslandStore.AllocateIsland();
            fixed (SideStoreBlock* bodyCold = &_world.BodyCold)
            {
                _world.IslandStore.LinkBody(islandId, entityIndex, bodyCold);
            }
        }

        void CreateShape(
            int entityIndex, int slotIndex, ShapeType shapeType, FP posX, FP posY,
            FP minX, FP minY, FP maxX, FP maxY,
            FP density, FP centroidX, FP centroidY, byte flags)
        {
            int fatMarginQ16 = (int)(_world.Settings.FatAABBMargin.RawValue >> 16);
            int posXQ16 = (int)(posX.RawValue >> 16);
            int posYQ16 = (int)(posY.RawValue >> 16);
            int minXQ16 = (int)(minX.RawValue >> 16);
            int minYQ16 = (int)(minY.RawValue >> 16);
            int maxXQ16 = (int)(maxX.RawValue >> 16);
            int maxYQ16 = (int)(maxY.RawValue >> 16);

            _world.CreateShape(entityIndex, slotIndex,
                new ShapeBP
                {
                    ShapeType = (byte)shapeType,
                    Flags = flags,
                    GroupIndex = 0,
                    CategoryBits = 0xFFFFFFFF,
                    MaskBits = 0xFFFFFFFF,
                    LocalMinX = minXQ16,
                    LocalMinY = minYQ16,
                    LocalMaxX = maxXQ16,
                    LocalMaxY = maxYQ16
                },
                new ShapeMat
                {
                    Friction = FP.EN1.RawValue,
                    Restitution = FP.FromFloat(0.92f).RawValue,
                    RollingResistance = FP.Zero.RawValue,
                    TangentSpeed = FP.Zero.RawValue
                },
                new ShapeCold
                {
                    Density = density.RawValue,
                    CentroidX = centroidX.RawValue,
                    CentroidY = centroidY.RawValue,
                    FatMinX = posXQ16 + minXQ16 - fatMarginQ16,
                    FatMinY = posYQ16 + minYQ16 - fatMarginQ16,
                    FatMaxX = posXQ16 + maxXQ16 + fatMarginQ16,
                    FatMaxY = posYQ16 + maxYQ16 + fatMarginQ16,
                    CellTrackerId = -1,
                    Revision = 1,
                    Pad = 0,
                    UserData = 0,
                    UserId = 0
                });
        }

        void KeepBodiesInsideRegion()
        {
            FP left = FP.FromFloat(RegionLeft);
            FP right = FP.FromFloat(RegionRight);
            FP bottom = FP.FromFloat(RegionBottom);
            FP top = FP.FromFloat(RegionTop);

            for (int i = 0; i < _dynamicEntities.Count; i++)
            {
                EcsEntity entity = _dynamicEntities[i];
                PhysTransform xf = _world.EcsWorld.ReadComponent<PhysTransform>(entity);
                PhysMotion motion = _world.EcsWorld.ReadComponent<PhysMotion>(entity);
                PhysBodyState body = _world.EcsWorld.ReadComponent<PhysBodyState>(entity);

                FP px = FP.FromRaw(xf.PosX);
                FP py = FP.FromRaw(xf.PosY);
                FP vx = FP.FromRaw(motion.LinVelX);
                FP vy = FP.FromRaw(motion.LinVelY);
                FP padX = FP.FromRaw(body.HalfW);
                FP padY = FP.FromRaw(body.HalfH);
                bool changed = false;

                if (px < left + padX)
                {
                    px = left + padX;
                    vx = Abs(vx);
                    changed = true;
                }
                else if (px > right - padX)
                {
                    px = right - padX;
                    vx = -Abs(vx);
                    changed = true;
                }

                if (py < bottom + padY)
                {
                    py = bottom + padY;
                    vy = Abs(vy);
                    changed = true;
                }
                else if (py > top - padY)
                {
                    py = top - padY;
                    vy = -Abs(vy);
                    changed = true;
                }

                if (!changed)
                    continue;

                long beforeRotC = xf.RotC;
                long beforeRotS = xf.RotS;
                bool beforeInvalid = IsSuspiciousRotation(beforeRotC, beforeRotS, out double beforeLenSq);

                xf.PosX = px.RawValue;
                xf.PosY = py.RawValue;
                motion.LinVelX = vx.RawValue;
                motion.LinVelY = vy.RawValue;
                _world.EcsWorld.SetComponent(entity, xf);
                _world.EcsWorld.SetComponent(entity, motion);

                PhysTransform afterXf = _world.EcsWorld.ReadComponent<PhysTransform>(entity);
                bool afterInvalid = IsSuspiciousRotation(afterXf.RotC, afterXf.RotS, out double afterLenSq);
                bool rotationChanged = beforeRotC != afterXf.RotC || beforeRotS != afterXf.RotS;

                if (beforeInvalid || afterInvalid || rotationChanged)
                {
                    LogRotationDiagnostic(
                        "KeepInsideRegionSetComponent",
                        entity,
                        i,
                        beforeRotC,
                        beforeRotS,
                        beforeLenSq,
                        afterXf.RotC,
                        afterXf.RotS,
                        afterLenSq,
                        px.RawValue,
                        py.RawValue,
                        motion.LinVelX,
                        motion.LinVelY,
                        changed,
                        rotationChanged);
                }
            }
        }

        void DumpInvalidRotations(string stage)
        {
            const int MaxLogsPerStage = 8;
            if (!EffectiveRotationDiagnostics || !EffectiveConsoleWarningLogs ||
                _rotationDiagnosticLogCount >= 256)
            {
                return;
            }

            int logs = 0;

            for (int i = 0; i < _dynamicEntities.Count; i++)
            {
                EcsEntity entity = _dynamicEntities[i];
                PhysTransform xf = _world.EcsWorld.ReadComponent<PhysTransform>(entity);
                PhysMotion motion = _world.EcsWorld.ReadComponent<PhysMotion>(entity);
                PhysBodyState body = _world.EcsWorld.ReadComponent<PhysBodyState>(entity);
                if (!IsSuspiciousRotation(xf.RotC, xf.RotS, out double lenSq))
                    continue;

                UnityEngine.Debug.LogWarning(
                    $"[RandomCollision1000][RotDiag][{stage}] step={_simulationStepIndex}, " +
                    $"entity={entity.Index}, listIndex={i}, " +
                    $"posRaw=({xf.PosX}, {xf.PosY}), pos=({RawToDouble(xf.PosX):F6}, {RawToDouble(xf.PosY):F6}), " +
                    $"velRaw=({motion.LinVelX}, {motion.LinVelY}), vel=({RawToDouble(motion.LinVelX):F6}, {RawToDouble(motion.LinVelY):F6}), " +
                    $"angVelRaw={motion.AngVel}, angVel={RawToDouble(motion.AngVel):F6}, " +
                    $"half=({RawToDouble(body.HalfW):F6}, {RawToDouble(body.HalfH):F6}), " +
                    $"rotRaw=(c:{xf.RotC}, s:{xf.RotS}), rot=(c:{RawToDouble(xf.RotC):F6}, s:{RawToDouble(xf.RotS):F6}), " +
                    $"rotLenSq={lenSq:F6}");

                logs++;
                _rotationDiagnosticLogCount++;
                if (logs >= MaxLogsPerStage || _rotationDiagnosticLogCount >= 256)
                    break;
            }
        }

        void LogRotationDiagnostic(
            string stage,
            EcsEntity entity,
            int listIndex,
            long beforeRotC,
            long beforeRotS,
            double beforeLenSq,
            long afterRotC,
            long afterRotS,
            double afterLenSq,
            long posX,
            long posY,
            long velX,
            long velY,
            bool changed,
            bool rotationChanged)
        {
            if (!EffectiveRotationDiagnostics || !EffectiveConsoleWarningLogs ||
                _rotationDiagnosticLogCount >= 256)
            {
                return;
            }

            UnityEngine.Debug.LogWarning(
                $"[RandomCollision1000][RotDiag][{stage}] step={_simulationStepIndex}, " +
                $"entity={entity.Index}, listIndex={listIndex}, changed={changed}, rotationChanged={rotationChanged}, " +
                $"posRaw=({posX}, {posY}), pos=({RawToDouble(posX):F6}, {RawToDouble(posY):F6}), " +
                $"velRaw=({velX}, {velY}), vel=({RawToDouble(velX):F6}, {RawToDouble(velY):F6}), " +
                $"beforeRotRaw=(c:{beforeRotC}, s:{beforeRotS}), beforeRot=(c:{RawToDouble(beforeRotC):F6}, s:{RawToDouble(beforeRotS):F6}), beforeLenSq={beforeLenSq:F6}, " +
                $"afterRotRaw=(c:{afterRotC}, s:{afterRotS}), afterRot=(c:{RawToDouble(afterRotC):F6}, s:{RawToDouble(afterRotS):F6}), afterLenSq={afterLenSq:F6}");

            _rotationDiagnosticLogCount++;
        }

        static bool IsSuspiciousRotation(long rotC, long rotS, out double lenSq)
        {
            double c = RawToDouble(rotC);
            double s = RawToDouble(rotS);
            lenSq = c * c + s * s;
            return lenSq < 0.99 || lenSq > 1.01;
        }

        static double RawToDouble(long rawValue)
        {
            return rawValue / 4294967296.0;
        }

        void SyncVisuals()
        {
            UpdateVisualPairColors();
            UpdateFatAabbVisuals();

            for (int i = 0; i < _dynamicEntities.Count; i++)
            {
                GameObject visual = _dynamicVisuals[i];
                if (visual == null)
                    continue;

                PhysTransform xf = _world.EcsWorld.ReadComponent<PhysTransform>(_dynamicEntities[i]);
                float px = (float)FP.FromRaw(xf.PosX);
                float py = (float)FP.FromRaw(xf.PosY);
                float rc = (float)FP.FromRaw(xf.RotC);
                float rs = (float)FP.FromRaw(xf.RotS);

                visual.transform.SetPositionAndRotation(
                    new Vector3(px, py, 0f),
                    Quaternion.Euler(0f, 0f, Mathf.Atan2(rs, rc) * Mathf.Rad2Deg));

                SyncBodyDebugInfo(i, _dynamicEntities[i]);
            }
        }

        void AddDynamicVisual(EcsEntity entity, GameObject visual)
        {
            _dynamicEntities.Add(entity);
            _dynamicVisuals.Add(visual);
            float shapeLineWidth = GetVisualLineWidth(visual, 0.04f);
            GameObject fatAabbVisual = CreateFatAabbVisual($"Body_{entity.Index}_FatAABB", shapeLineWidth);
            _fatAabbVisuals.Add(fatAabbVisual);
            _dynamicVisualBroadPhasePairs.Add(false);
            _dynamicVisualNarrowPhaseContacts.Add(false);
            _dynamicVisualBroadPhasePairCounts.Add(0);
            _dynamicVisualNarrowPhaseContactCounts.Add(0);
            _dynamicVisualSensorOverlapCounts.Add(0);
            _dynamicVisualBroadPhaseCellIds.Add(new List<int>(CellTrackerStore.MaxCellSpan));
            _dynamicVisualNarrowPhaseCellIds.Add(new List<int>(CellTrackerStore.MaxCellSpan));
            _dynamicVisualSensorCellIds.Add(new List<int>(CellTrackerStore.MaxCellSpan));
            _visualIndexByEntityIndex[entity.Index] = _dynamicVisuals.Count - 1;

            var debugInfo = visual.AddComponent<RandomCollision1000BodyDebugInfo>();
            _bodyInfoByEntityIndex[entity.Index] = debugInfo;

            _ownedObjects.Add(visual);
            _ownedObjects.Add(fatAabbVisual);

            PhysTransform xf = _world.EcsWorld.ReadComponent<PhysTransform>(entity);
            visual.transform.position = new Vector3((float)FP.FromRaw(xf.PosX), (float)FP.FromRaw(xf.PosY), 0f);
            visual.transform.rotation = Quaternion.Euler(
                0f, 0f,
                Mathf.Atan2((float)FP.FromRaw(xf.RotS), (float)FP.FromRaw(xf.RotC)) * Mathf.Rad2Deg);

            SyncBodyDebugInfo(_dynamicVisuals.Count - 1, entity);
        }

        static float GetVisualLineWidth(GameObject visual, float fallback)
        {
            return visual != null && visual.TryGetComponent(out LineRenderer line)
                ? line.startWidth
                : fallback;
        }

        void UpdateFatAabbVisuals()
        {
            for (int i = 0; i < _dynamicEntities.Count; i++)
            {
                GameObject visual = _fatAabbVisuals[i];
                if (visual == null)
                    continue;

                if (!TryReadShapeCold(_dynamicEntities[i], 0, out ShapeCold cold) ||
                    cold.FatMinX > cold.FatMaxX ||
                    cold.FatMinY > cold.FatMaxY)
                {
                    visual.SetActive(false);
                    continue;
                }

                if (!visual.activeSelf)
                    visual.SetActive(true);

                float minX = cold.FatMinX / (float)(1 << 16);
                float minY = cold.FatMinY / (float)(1 << 16);
                float maxX = cold.FatMaxX / (float)(1 << 16);
                float maxY = cold.FatMaxY / (float)(1 << 16);

                SetRectangleLinePoints(visual, minX, minY, maxX, maxY);
            }
        }

        bool TryReadShapeCold(EcsEntity entity, int slotIndex, out ShapeCold cold)
        {
            cold = default;

            EntityInfo* info = _world.EntityStorePtr->GetInfoUnchecked(entity.Index);
            if (info->ArchetypeIndex < 0)
                return false;

            Archetype* arch = &_world.ArchetypesPtr[info->ArchetypeIndex];
            if (slotIndex >= arch->CompanionSlotCount)
                return false;

            if (((arch->CompanionSlotMask >> slotIndex) & 1u) == 0)
                return false;

            ArchetypeChunk chunk = arch->GetChunk(info->ChunkIndex);
            byte* companion = chunk.GetCompanionSlot(slotIndex);
            if (companion == null)
                return false;

            ShapeCold* coldArr = (ShapeCold*)(companion + arch->CompanionLayouts[2].Offset);
            cold = coldArr[info->RowInChunk];
            return true;
        }

        bool TryReadShapeDebugSnapshot(EcsEntity entity, int slotIndex, out ShapeDebugSnapshot snapshot)
        {
            snapshot = new ShapeDebugSnapshot
            {
                EntityId = entity.Packed,
                EntityIndex = entity.Index,
                EntityVersion = entity.Version,
                SlotIndex = slotIndex,
                PackedShapeId = PackShapeId(entity.Index, slotIndex),
                ShapeType = -1,
                ShapeFlags = 0,
                GroupIndex = 0,
                CategoryBits = 0,
                MaskBits = 0,
                LocalMinX = 0,
                LocalMinY = 0,
                LocalMaxX = 0,
                LocalMaxY = 0,
                WorldMinX = 0,
                WorldMinY = 0,
                WorldMaxX = 0,
                WorldMaxY = 0,
                AnchorCell = -1,
                CellTrackerId = -1,
                CellCount = 0,
                Revision = 0,
                CellIds = string.Empty,
                ProxyKeys = string.Empty,
            };

            EntityInfo* info = _world.EntityStorePtr->GetInfoUnchecked(entity.Index);
            if (info->ArchetypeIndex < 0)
                return false;

            snapshot.EntityVersion = info->Version;
            snapshot.EntityId = new EcsEntity(entity.Index, info->Version).Packed;

            Archetype* arch = &_world.ArchetypesPtr[info->ArchetypeIndex];
            if (slotIndex >= arch->CompanionSlotCount)
                return false;

            if (((arch->CompanionSlotMask >> slotIndex) & 1u) == 0)
                return false;

            ArchetypeChunk chunk = arch->GetChunk(info->ChunkIndex);
            byte* companion = chunk.GetCompanionSlot(slotIndex);
            if (companion == null)
                return false;

            int row = info->RowInChunk;
            ShapeBP* bpArr = (ShapeBP*)(companion + arch->CompanionLayouts[0].Offset);
            ShapeCold* coldArr = (ShapeCold*)(companion + arch->CompanionLayouts[2].Offset);
            ShapeBP bp = bpArr[row];
            ShapeCold cold = coldArr[row];

            snapshot.ShapeType = bp.ShapeType;
            snapshot.ShapeFlags = bp.Flags;
            snapshot.GroupIndex = bp.GroupIndex;
            snapshot.CategoryBits = bp.CategoryBits;
            snapshot.MaskBits = bp.MaskBits;
            snapshot.LocalMinX = bp.LocalMinX;
            snapshot.LocalMinY = bp.LocalMinY;
            snapshot.LocalMaxX = bp.LocalMaxX;
            snapshot.LocalMaxY = bp.LocalMaxY;
            snapshot.CellTrackerId = cold.CellTrackerId;
            snapshot.Revision = cold.Revision;
            snapshot.FatMinX = cold.FatMinX;
            snapshot.FatMinY = cold.FatMinY;
            snapshot.FatMaxX = cold.FatMaxX;
            snapshot.FatMaxY = cold.FatMaxY;
            if (TryComputeWorldAabb(arch, in chunk, row, in bp,
                    out snapshot.WorldMinX, out snapshot.WorldMinY,
                    out snapshot.WorldMaxX, out snapshot.WorldMaxY))
            {
                snapshot.AnchorCell = ComputeAnchorCell(snapshot.WorldMinX, snapshot.WorldMinY);
            }

            FillShapeCellSnapshot(ref snapshot);
            return true;
        }

        bool TryComputeWorldAabb(
            Archetype* arch,
            in ArchetypeChunk chunk,
            int row,
            in ShapeBP bp,
            out int minX,
            out int minY,
            out int maxX,
            out int maxY)
        {
            minX = 0;
            minY = 0;
            maxX = 0;
            maxY = 0;

            int xfLocalIdx = arch->GetComponentLocalIndex(_world.GatherLookupCache.TransformBitIndex);
            if (xfLocalIdx < 0)
                return false;

            int xfStart = arch->FieldStartIndices[xfLocalIdx];
            long* colPosX = (long*)(chunk.Buffer + arch->FieldOffsets[xfStart + 0]);
            long* colPosY = (long*)(chunk.Buffer + arch->FieldOffsets[xfStart + 1]);
            long* colRotC = (long*)(chunk.Buffer + arch->FieldOffsets[xfStart + 2]);
            long* colRotS = (long*)(chunk.Buffer + arch->FieldOffsets[xfStart + 3]);

            ComputeWorldAabb(
                in bp,
                (int)(colPosX[row] >> 16),
                (int)(colPosY[row] >> 16),
                (int)(colRotC[row] >> 16),
                (int)(colRotS[row] >> 16),
                out minX,
                out minY,
                out maxX,
                out maxY);
            return true;
        }

        void FillShapeCellSnapshot(ref ShapeDebugSnapshot snapshot)
        {
            if (!IsValidCellTrackerId(snapshot.CellTrackerId))
                return;

            int count = _world.CellTracker.GetCellCount(snapshot.CellTrackerId);
            if (count < 0)
                count = 0;
            if (count > CellTrackerStore.MaxCellSpan)
                count = CellTrackerStore.MaxCellSpan;

            int* cellIndices = _world.CellTracker.GetCellIndices(snapshot.CellTrackerId);
            int* proxyKeys = _world.CellTracker.GetProxyKeys(snapshot.CellTrackerId);
            snapshot.CellCount = count;
            snapshot.CellIds = FormatIntList(cellIndices, count);
            snapshot.ProxyKeys = FormatIntList(proxyKeys, count);
        }

        bool IsValidCellTrackerId(int cellTrackerId)
        {
            return cellTrackerId >= 0 && cellTrackerId < _world.CellTracker.Block.Capacity;
        }

        void SyncBodyDebugInfo(int visualIndex, EcsEntity entity)
        {
            if (!_bodyInfoByEntityIndex.TryGetValue(entity.Index, out RandomCollision1000BodyDebugInfo info) ||
                info == null)
            {
                return;
            }

            TryReadShapeDebugSnapshot(entity, 0, out ShapeDebugSnapshot shape0);
            TryReadShapeDebugSnapshot(entity, 1, out ShapeDebugSnapshot shape1);

            info.EntityId = entity.Packed;
            info.EntityIndex = entity.Index;
            info.EntityVersion = entity.Version;
            info.ShapeId0 = shape0.PackedShapeId;
            info.ShapeId1 = shape1.PackedShapeId;
            info.ShapeType0 = shape0.ShapeType;
            info.ShapeType1 = shape1.ShapeType;
            info.ShapeFlags0 = shape0.ShapeFlags;
            info.ShapeFlags1 = shape1.ShapeFlags;
            info.CellTrackerId0 = shape0.CellTrackerId;
            info.CellTrackerId1 = shape1.CellTrackerId;
            info.CellCount0 = shape0.CellCount;
            info.CellCount1 = shape1.CellCount;
            info.CellIds0 = shape0.CellIds;
            info.CellIds1 = shape1.CellIds;
            info.ProxyKeys0 = shape0.ProxyKeys;
            info.ProxyKeys1 = shape1.ProxyKeys;
            info.Aabb0 = FormatWorldAabb(shape0);
            info.Aabb1 = FormatWorldAabb(shape1);
            info.FatAabb0 = FormatFatAabb(shape0);
            info.FatAabb1 = FormatFatAabb(shape1);
            info.InBroadPhasePair = _dynamicVisualBroadPhasePairs[visualIndex];
            info.InNarrowPhaseContact = _dynamicVisualNarrowPhaseContacts[visualIndex];
            info.BroadPhasePairCount = _dynamicVisualBroadPhasePairCounts[visualIndex];
            info.NarrowPhaseContactCount = _dynamicVisualNarrowPhaseContactCounts[visualIndex];
            info.SensorOverlapCount = _dynamicVisualSensorOverlapCounts[visualIndex];
            info.BroadPhaseCellIds = FormatCellIdList(_dynamicVisualBroadPhaseCellIds[visualIndex]);
            info.NarrowPhaseCellIds = FormatCellIdList(_dynamicVisualNarrowPhaseCellIds[visualIndex]);
            info.SensorCellIds = FormatCellIdList(_dynamicVisualSensorCellIds[visualIndex]);
            info.LastSyncedStep = _simulationStepIndex;
        }

        static void AddUniqueCellId(List<int> cells, int cellId)
        {
            if (cellId < 0)
                return;

            for (int i = 0; i < cells.Count; i++)
            {
                if (cells[i] == cellId)
                    return;
            }

            cells.Add(cellId);
        }

        static string FormatCellIdList(List<int> cells)
        {
            if (cells == null || cells.Count == 0)
                return string.Empty;

            if (cells.Count == 1)
                return cells[0].ToString(CultureInfo.InvariantCulture);

            if (cells.Count == 2)
                return cells[0].ToString(CultureInfo.InvariantCulture) + "," +
                       cells[1].ToString(CultureInfo.InvariantCulture);

            if (cells.Count == 3)
                return cells[0].ToString(CultureInfo.InvariantCulture) + "," +
                       cells[1].ToString(CultureInfo.InvariantCulture) + "," +
                       cells[2].ToString(CultureInfo.InvariantCulture);

            return cells[0].ToString(CultureInfo.InvariantCulture) + "," +
                   cells[1].ToString(CultureInfo.InvariantCulture) + "," +
                   cells[2].ToString(CultureInfo.InvariantCulture) + "," +
                   cells[3].ToString(CultureInfo.InvariantCulture);
        }

        static string FormatIntList(int* values, int count)
        {
            if (values == null || count <= 0)
                return string.Empty;

            if (count == 1)
                return values[0].ToString(CultureInfo.InvariantCulture);

            if (count == 2)
                return values[0].ToString(CultureInfo.InvariantCulture) + "," +
                       values[1].ToString(CultureInfo.InvariantCulture);

            if (count == 3)
                return values[0].ToString(CultureInfo.InvariantCulture) + "," +
                       values[1].ToString(CultureInfo.InvariantCulture) + "," +
                       values[2].ToString(CultureInfo.InvariantCulture);

            return values[0].ToString(CultureInfo.InvariantCulture) + "," +
                   values[1].ToString(CultureInfo.InvariantCulture) + "," +
                   values[2].ToString(CultureInfo.InvariantCulture) + "," +
                   values[3].ToString(CultureInfo.InvariantCulture);
        }

        static string FormatWorldAabb(in ShapeDebugSnapshot shape)
        {
            return FormatAabb(shape.WorldMinX, shape.WorldMinY, shape.WorldMaxX, shape.WorldMaxY);
        }

        static string FormatFatAabb(in ShapeDebugSnapshot shape)
        {
            return FormatAabb(shape.FatMinX, shape.FatMinY, shape.FatMaxX, shape.FatMaxY);
        }

        static string FormatLocalAabb(in ShapeDebugSnapshot shape)
        {
            return FormatAabb(shape.LocalMinX, shape.LocalMinY, shape.LocalMaxX, shape.LocalMaxY);
        }

        static string FormatAabb(int minX, int minY, int maxX, int maxY)
        {
            return minX.ToString(CultureInfo.InvariantCulture) + "," +
                   minY.ToString(CultureInfo.InvariantCulture) + "," +
                   maxX.ToString(CultureInfo.InvariantCulture) + "," +
                   maxY.ToString(CultureInfo.InvariantCulture);
        }

        static int PackShapeId(int entityIndex, int slotIndex)
        {
            return (entityIndex & 0x00FFFFFF) | ((slotIndex & 0xFF) << 24);
        }

        static int GetPackedShapeEntityIndex(int packedShapeId)
        {
            return packedShapeId & 0x00FFFFFF;
        }

        static int GetPackedShapeSlotIndex(int packedShapeId)
        {
            return (packedShapeId >> 24) & 0xFF;
        }

        int ComputeAnchorCell(int worldMinX, int worldMinY)
        {
            int gridW = _world.BroadPhase.GridW;
            int gridH = _world.BroadPhase.GridH;
            if (gridW <= 0 || gridH <= 0)
                return -1;

            int cx = Clamp((int)(((long)worldMinX * _world.BroadPhase.CellSizeInv_Q16) >> 32), 0, gridW - 1);
            int cy = Clamp((int)(((long)worldMinY * _world.BroadPhase.CellSizeInv_Q16) >> 32), 0, gridH - 1);
            return cx + cy * gridW;
        }

        static void ComputeWorldAabb(
            in ShapeBP bp,
            int posX,
            int posY,
            int rotC,
            int rotS,
            out int minX,
            out int minY,
            out int maxX,
            out int maxY)
        {
            int halfExtX = (bp.LocalMaxX - bp.LocalMinX) >> 1;
            int halfExtY = (bp.LocalMaxY - bp.LocalMinY) >> 1;
            int centerX = (bp.LocalMaxX + bp.LocalMinX) >> 1;
            int centerY = (bp.LocalMaxY + bp.LocalMinY) >> 1;

            int absRotC = Math.Abs(rotC);
            int absRotS = Math.Abs(rotS);
            int worldHalfW = MulQ16(absRotC, halfExtX) + MulQ16(absRotS, halfExtY);
            int worldHalfH = MulQ16(absRotS, halfExtX) + MulQ16(absRotC, halfExtY);
            int worldCenterX = posX + MulQ16(rotC, centerX) - MulQ16(rotS, centerY);
            int worldCenterY = posY + MulQ16(rotS, centerX) + MulQ16(rotC, centerY);

            minX = worldCenterX - worldHalfW;
            minY = worldCenterY - worldHalfH;
            maxX = worldCenterX + worldHalfW;
            maxY = worldCenterY + worldHalfH;
        }

        static int MulQ16(int a, int b)
        {
            return (int)(((long)a * b) >> 16);
        }

        static int Clamp(int value, int min, int max)
        {
            if (value < min)
                return min;
            return value > max ? max : value;
        }

        static ulong MakePairKey(int packedShapeIdA, int packedShapeIdB)
        {
            uint a = (uint)packedShapeIdA;
            uint b = (uint)packedShapeIdB;
            if (a > b)
            {
                uint tmp = a;
                a = b;
                b = tmp;
            }

            return ((ulong)a << 32) | b;
        }

        void UpdateVisualPairColors()
        {
            RefreshPairDebugState();

            for (int i = 0; i < _dynamicVisuals.Count; i++)
            {
                Color color = NormalColor;
                if (_dynamicVisualBroadPhasePairs[i])
                    color = BroadPhasePairColor;
                if (_dynamicVisualNarrowPhaseContacts[i])
                    color = NarrowPhaseContactColor;

                SetVisualColor(_dynamicVisuals[i], color);
            }
        }

        void RefreshPairDebugState()
        {
            for (int i = 0; i < _dynamicVisuals.Count; i++)
            {
                _dynamicVisualBroadPhasePairs[i] = false;
                _dynamicVisualNarrowPhaseContacts[i] = false;
                _dynamicVisualBroadPhasePairCounts[i] = 0;
                _dynamicVisualNarrowPhaseContactCounts[i] = 0;
                _dynamicVisualSensorOverlapCounts[i] = 0;
                _dynamicVisualBroadPhaseCellIds[i].Clear();
                _dynamicVisualNarrowPhaseCellIds[i].Clear();
                _dynamicVisualSensorCellIds[i].Clear();
            }

            MarkBroadPhasePairs();
            MarkNarrowPhaseContacts();
            MarkSensorOverlaps();
        }

        void MarkBroadPhasePairs()
        {
            int cellCount = _world.BroadPhase.CellCount;
            for (int i = 0; i < cellCount; i++)
            {
                ref CellNarrowBuffer buf = ref _world.NarrowPhaseBuffers.CellBuffers[i];
                for (int j = 0; j < buf.DDPairCount; j++)
                    MarkBroadPhasePair(ref buf, buf.DDPairA[j], buf.DDPairB[j], i);

                for (int j = 0; j < buf.DSPairCount; j++)
                    MarkBroadPhasePair(ref buf, buf.DSPairA[j], buf.DSPairB[j], i);
            }
        }

        void MarkBroadPhasePair(ref CellNarrowBuffer buf, int localA, int localB, int cellId)
        {
            MarkVisualBroadPhasePair(buf.BodyIndices[localA], cellId);
            MarkVisualBroadPhasePair(buf.BodyIndices[localB], cellId);
        }

        void MarkNarrowPhaseContacts()
        {
            int cellCount = _world.BroadPhase.CellCount;
            for (int i = 0; i < cellCount; i++)
            {
                ref CellContactOutput output = ref _world.CellContactOutputs[i];
                for (int j = 0; j < output.Count; j++)
                {
                    ref ContactCandidate candidate = ref output.Candidates[j];
                    MarkVisualNarrowPhaseContact(candidate.BodyIndexA, i);
                    MarkVisualNarrowPhaseContact(candidate.BodyIndexB, i);
                }
            }
        }

        void MarkSensorOverlaps()
        {
            int cellCount = _world.BroadPhase.CellCount;
            for (int i = 0; i < cellCount; i++)
            {
                ref CellSensorOutput output = ref _world.CellSensorOutputs[i];
                for (int j = 0; j < output.Count; j++)
                {
                    MarkVisualSensorOverlap(GetPackedShapeEntityIndex(output.ShapeIdA[j]), i);
                    MarkVisualSensorOverlap(GetPackedShapeEntityIndex(output.ShapeIdB[j]), i);
                }
            }
        }

        void MarkVisualBroadPhasePair(int entityIndex, int cellId)
        {
            if (_visualIndexByEntityIndex.TryGetValue(entityIndex, out int visualIndex))
            {
                _dynamicVisualBroadPhasePairs[visualIndex] = true;
                _dynamicVisualBroadPhasePairCounts[visualIndex]++;
                AddUniqueCellId(_dynamicVisualBroadPhaseCellIds[visualIndex], cellId);
            }
        }

        void MarkVisualNarrowPhaseContact(int entityIndex, int cellId)
        {
            if (_visualIndexByEntityIndex.TryGetValue(entityIndex, out int visualIndex))
            {
                _dynamicVisualNarrowPhaseContacts[visualIndex] = true;
                _dynamicVisualNarrowPhaseContactCounts[visualIndex]++;
                AddUniqueCellId(_dynamicVisualNarrowPhaseCellIds[visualIndex], cellId);
            }
        }

        void MarkVisualSensorOverlap(int entityIndex, int cellId)
        {
            if (_visualIndexByEntityIndex.TryGetValue(entityIndex, out int visualIndex))
            {
                _dynamicVisualSensorOverlapCounts[visualIndex]++;
                AddUniqueCellId(_dynamicVisualSensorCellIds[visualIndex], cellId);
            }
        }

        static void SetVisualColor(GameObject visual, Color color)
        {
            if (visual == null || !visual.TryGetComponent(out LineRenderer line))
                return;

            line.startColor = color;
            line.endColor = color;
        }

        void UpdateStatsText()
        {
            _frameIndex++;
            if (_statsText == null || (_frameIndex & 7) != 0)
                return;

            CountBroadPhasePairs(out int ddPairs, out int dsPairs);
            int contactOutputs = CountContactOutputs();
            int sensorOutputs = CountSensorOutputs();
            int touchingContacts = CountTouchingContacts();
            if ((_frameIndex & 31) == 0)
                _lastApproxOverlapCount = CountApproxBodyOverlaps();

            _statsText.text =
                $"Bodies: {BodyCount}\n" +
                $"BP pairs DD/DS: {ddPairs}/{dsPairs}\n" +
                $"NP contact outputs: {contactOutputs}\n" +
                $"NP sensor outputs: {sensorOutputs}\n" +
                $"Touching contacts: {touchingContacts}\n" +
                $"Approx overlaps: {_lastApproxOverlapCount}\n" +
                $"Solver bodies: {_world.SolverBodyCount}";
        }

        void CountBroadPhasePairs(out int ddPairs, out int dsPairs)
        {
            ddPairs = 0;
            dsPairs = 0;

            int cellCount = _world.BroadPhase.CellCount;
            for (int i = 0; i < cellCount; i++)
            {
                ref CellNarrowBuffer buf = ref _world.NarrowPhaseBuffers.CellBuffers[i];
                ddPairs += buf.DDPairCount;
                dsPairs += buf.DSPairCount;
            }
        }

        int CountContactOutputs()
        {
            int count = 0;
            int cellCount = _world.BroadPhase.CellCount;
            for (int i = 0; i < cellCount; i++)
                count += _world.CellContactOutputs[i].Count;
            return count;
        }

        int CountSensorOutputs()
        {
            int count = 0;
            int cellCount = _world.BroadPhase.CellCount;
            for (int i = 0; i < cellCount; i++)
                count += _world.CellSensorOutputs[i].Count;
            return count;
        }

        void LogCellBodyCountsIfNeeded()
        {
            if (!EffectiveCellBodyCountLogs || !EffectiveConsoleInfoLogs ||
                !_worldCreated || _simulationStepIndex <= 0)
            {
                return;
            }

            if (_simulationStepIndex == _lastCellBodyCountLogStep)
                return;

            if (_simulationStepIndex > 1 && _simulationStepIndex % CellBodyCountLogEverySteps != 0)
                return;

            LogCellBodyCounts();
            _lastCellBodyCountLogStep = _simulationStepIndex;
        }

        void LogCellBodyCounts()
        {
            int cellCount = _world.BroadPhase.CellCount;
            int gridW = _world.BroadPhase.GridW;
            int gridH = _world.BroadPhase.GridH;
            if (cellCount <= 0 || gridW <= 0 || gridH <= 0)
                return;

            EnsureCellBodyCountsCapacity(cellCount);
            Array.Clear(_cellBodyCounts, 0, cellCount);

            int bodiesWithCells = 0;
            int totalBodyCellMemberships = 0;
            for (int i = 0; i < _dynamicEntities.Count; i++)
            {
                if (!TryReadShapeCold(_dynamicEntities[i], 0, out ShapeCold cold) ||
                    !IsValidCellTrackerId(cold.CellTrackerId))
                {
                    continue;
                }

                int shapeCellCount = _world.CellTracker.GetCellCount(cold.CellTrackerId);
                if (shapeCellCount < 0)
                    continue;
                if (shapeCellCount > CellTrackerStore.MaxCellSpan)
                    shapeCellCount = CellTrackerStore.MaxCellSpan;

                int* cellIndices = _world.CellTracker.GetCellIndices(cold.CellTrackerId);
                bool bodyCounted = false;
                for (int j = 0; j < shapeCellCount; j++)
                {
                    int cellId = cellIndices[j];
                    if (cellId < 0 || cellId >= cellCount ||
                        CellAlreadyCountedForBody(cellIndices, j, cellId))
                    {
                        continue;
                    }

                    _cellBodyCounts[cellId]++;
                    totalBodyCellMemberships++;
                    bodyCounted = true;
                }

                if (bodyCounted)
                    bodiesWithCells++;
            }

            _cellBodyCountLogBuilder.Length = 0;
            _cellBodyCountLogBuilder
                .Append("[RandomCollision1000] Cell body counts at simulation step ")
                .Append(_simulationStepIndex.ToString(CultureInfo.InvariantCulture))
                .Append(" (bodies with cells: ")
                .Append(bodiesWithCells.ToString(CultureInfo.InvariantCulture))
                .Append('/')
                .Append(_dynamicEntities.Count.ToString(CultureInfo.InvariantCulture))
                .Append(", body-cell memberships: ")
                .Append(totalBodyCellMemberships.ToString(CultureInfo.InvariantCulture))
                .AppendLine(")");

            for (int y = gridH - 1; y >= 0; y--)
            {
                _cellBodyCountLogBuilder
                    .Append("y=")
                    .Append(y.ToString(CultureInfo.InvariantCulture))
                    .Append(": ");
                for (int x = 0; x < gridW; x++)
                {
                    int cellId = x + y * gridW;
                    if (x > 0)
                        _cellBodyCountLogBuilder.Append(" | ");
                    _cellBodyCountLogBuilder
                        .Append("cell ")
                        .Append(cellId.ToString(CultureInfo.InvariantCulture))
                        .Append(" (")
                        .Append(x.ToString(CultureInfo.InvariantCulture))
                        .Append(',')
                        .Append(y.ToString(CultureInfo.InvariantCulture))
                        .Append(")=")
                        .Append(_cellBodyCounts[cellId].ToString(CultureInfo.InvariantCulture));
                }
                _cellBodyCountLogBuilder.AppendLine();
            }
            UnityEngine.Debug.Log(_cellBodyCountLogBuilder.ToString());
        }

        void EnsureCellBodyCountsCapacity(int cellCount)
        {
            if (_cellBodyCounts == null || _cellBodyCounts.Length < cellCount)
                _cellBodyCounts = new int[cellCount];
        }

        static bool CellAlreadyCountedForBody(int* cellIndices, int currentSlot, int cellId)
        {
            for (int i = 0; i < currentSlot; i++)
            {
                if (cellIndices[i] == cellId)
                    return true;
            }

            return false;
        }

        void InitializeTraceDocument()
        {
            if (!EffectiveTraceDocuments)
                return;

            string relativePath = TraceRelativePathUnderAssets.Replace('/', Path.DirectorySeparatorChar);
            _traceDocumentPath = Path.Combine(Application.dataPath, relativePath);
            string directory = Path.GetDirectoryName(_traceDocumentPath);
            if (!string.IsNullOrEmpty(directory))
                Directory.CreateDirectory(directory);

            _traceBuilder.Length = 0;
            _traceBuilder.AppendLine("# RandomCollision1000 Broad/Narrow Trace");
            _traceBuilder.AppendLine();
            _traceBuilder.AppendLine("Source: RandomCollision1000VisualTest");
            _traceBuilder.AppendLine("PackedShapeId layout: EntityIndex(24 low bits) | SlotIndex(8 high bits).");
            _traceBuilder.AppendLine("Slot 0 is the solid collision shape. Slot 1 is the sensor shape.");
            _traceBuilder.AppendLine("Broadphase rows are read from PhysicsWorld.NarrowPhaseBuffers.CellBuffers.");
            _traceBuilder.AppendLine("Narrowphase results are read from PhysicsWorld.CellContactOutputs and CellSensorOutputs.");
            _traceBuilder.AppendLine("Result values: Contact, SensorOverlap, RejectedByNarrowPhase.");
            _traceBuilder.AppendLine("AABB and FatAABB fields are Q16.16 int32 values formatted as minX,minY,maxX,maxY.");
            _traceBuilder.AppendLine("Snapshots are written immediately after PhysicsWorld.Step and before KeepBodiesInsideRegion.");
            _traceBuilder.AppendLine();
            _traceBuilder.Append("TraceSchemaVersion: ").AppendLine("2");
            _traceBuilder.Append("BodyCount: ").AppendLine(BodyCount.ToString(CultureInfo.InvariantCulture));
            _traceBuilder.Append("TraceWriteEverySteps: ").AppendLine(TraceWriteEverySteps.ToString(CultureInfo.InvariantCulture));
            _traceBuilder.Append("TraceMaxSnapshots: ").AppendLine(TraceMaxSnapshots.ToString(CultureInfo.InvariantCulture));
            _traceBuilder.Append("TraceMaxBodyRowsPerSnapshot: ").AppendLine(TraceMaxBodyRowsPerSnapshot.ToString(CultureInfo.InvariantCulture));
            _traceBuilder.Append("TraceMaxPairRowsPerSnapshot: ").AppendLine(TraceMaxPairRowsPerSnapshot.ToString(CultureInfo.InvariantCulture));
            _traceBuilder.Append("GridW: ").AppendLine(_world.BroadPhase.GridW.ToString(CultureInfo.InvariantCulture));
            _traceBuilder.Append("GridH: ").AppendLine(_world.BroadPhase.GridH.ToString(CultureInfo.InvariantCulture));
            _traceBuilder.Append("GridCellSizeQ16: ").AppendLine(_world.BroadPhase.GridCellSize.ToString(CultureInfo.InvariantCulture));
            _traceBuilder.Append("CellSizeInvQ16: ").AppendLine(_world.BroadPhase.CellSizeInv_Q16.ToString(CultureInfo.InvariantCulture));
            _traceBuilder.Append("FatAABBMarginQ16: ").AppendLine(((int)(_world.Settings.FatAABBMargin.RawValue >> 16)).ToString(CultureInfo.InvariantCulture));
            _traceBuilder.AppendLine();

            File.WriteAllText(_traceDocumentPath, _traceBuilder.ToString(), Encoding.UTF8);
            if (EffectiveConsoleInfoLogs)
                UnityEngine.Debug.Log($"[RandomCollision1000] Broad/narrow trace document: {_traceDocumentPath}");

            InitializeAnalysisDocument();
        }

        void InitializeAnalysisDocument()
        {
            if (!EffectiveTraceDocuments)
                return;

            string relativePath = AnalysisRelativePathUnderAssets.Replace('/', Path.DirectorySeparatorChar);
            _analysisDocumentPath = Path.Combine(Application.dataPath, relativePath);
            string directory = Path.GetDirectoryName(_analysisDocumentPath);
            if (!string.IsNullOrEmpty(directory))
                Directory.CreateDirectory(directory);

            _analysisBuilder.Length = 0;
            _analysisBuilder.AppendLine("# RandomCollision1000 Unity Pipeline Trace Analysis");
            _analysisBuilder.AppendLine();
            _analysisBuilder.Append("Source trace: ").AppendLine(_traceDocumentPath);
            _analysisBuilder.AppendLine();
            _analysisBuilder.AppendLine(
                "This document only organizes Unity physics pipeline output from CellBuffers, CellContactOutputs, and CellSensorOutputs. " +
                "No broadphase pair set replay is performed here; compare it against the Python independent analysis.");
            _analysisBuilder.AppendLine();
            _analysisBuilder.AppendLine("## Metadata");
            _analysisBuilder.AppendLine();
            _analysisBuilder.AppendLine("|key|value|");
            _analysisBuilder.AppendLine("|---|---|");
            AppendAnalysisMetadataRow("BodyCount", BodyCount);
            AppendAnalysisMetadataRow("CellSizeInvQ16", _world.BroadPhase.CellSizeInv_Q16);
            AppendAnalysisMetadataRow("FatAABBMarginQ16", (int)(_world.Settings.FatAABBMargin.RawValue >> 16));
            AppendAnalysisMetadataRow("GridCellSizeQ16", _world.BroadPhase.GridCellSize);
            AppendAnalysisMetadataRow("GridH", _world.BroadPhase.GridH);
            AppendAnalysisMetadataRow("GridW", _world.BroadPhase.GridW);
            AppendAnalysisMetadataRow("Source", "RandomCollision1000VisualTest");
            AppendAnalysisMetadataRow("TraceMaxBodyRowsPerSnapshot", TraceMaxBodyRowsPerSnapshot);
            AppendAnalysisMetadataRow("TraceMaxPairRowsPerSnapshot", TraceMaxPairRowsPerSnapshot);
            AppendAnalysisMetadataRow("TraceMaxSnapshots", TraceMaxSnapshots);
            AppendAnalysisMetadataRow("TraceSchemaVersion", 2);
            AppendAnalysisMetadataRow("TraceWriteEverySteps", TraceWriteEverySteps);
            _analysisBuilder.AppendLine();

            File.WriteAllText(_analysisDocumentPath, _analysisBuilder.ToString(), Encoding.UTF8);
            if (EffectiveConsoleInfoLogs)
                UnityEngine.Debug.Log($"[RandomCollision1000] Unity analysis document: {_analysisDocumentPath}");
        }

        void FinishAnalysisDocument()
        {
            if (string.IsNullOrEmpty(_analysisDocumentPath))
                return;

            _analysisBuilder.Length = 0;
            _analysisBuilder.AppendLine();
            _analysisBuilder.Append("Analysis stopped at simulation step ")
                .Append(_simulationStepIndex.ToString(CultureInfo.InvariantCulture))
                .Append(", snapshots written: ")
                .Append(_traceSnapshotCount.ToString(CultureInfo.InvariantCulture))
                .AppendLine(".");

            File.AppendAllText(_analysisDocumentPath, _analysisBuilder.ToString(), Encoding.UTF8);
            _analysisDocumentPath = null;
        }

        void FinishTraceDocument()
        {
            FinishAnalysisDocument();

            if (string.IsNullOrEmpty(_traceDocumentPath))
                return;

            _traceBuilder.Length = 0;
            _traceBuilder.AppendLine();
            _traceBuilder.Append("Trace stopped at simulation step ")
                .Append(_simulationStepIndex.ToString(CultureInfo.InvariantCulture))
                .Append(", snapshots written: ")
                .Append(_traceSnapshotCount.ToString(CultureInfo.InvariantCulture))
                .AppendLine(".");

            File.AppendAllText(_traceDocumentPath, _traceBuilder.ToString(), Encoding.UTF8);
            _traceDocumentPath = null;
        }

        void WriteTraceSnapshotIfNeeded()
        {
            if (!EffectiveTraceDocuments)
                return;

            if (string.IsNullOrEmpty(_traceDocumentPath))
                InitializeTraceDocument();

            if (string.IsNullOrEmpty(_traceDocumentPath))
                return;

            if (_traceSnapshotCount >= TraceMaxSnapshots)
                return;

            if (_simulationStepIndex == _lastTraceStepIndex)
                return;

            if (_traceSnapshotCount > 0 && _simulationStepIndex % TraceWriteEverySteps != 0)
                return;

            WriteTraceSnapshot();
        }

        void WriteTraceSnapshot()
        {
            RebuildNarrowPhaseTraceCache();
            RefreshPairDebugState();
            CountBroadPhasePairs(out int ddPairs, out int dsPairs);
            int contactOutputs = CountContactOutputs();
            int sensorOutputs = CountSensorOutputs();

            _traceBuilder.Length = 0;
            _traceBuilder.AppendLine();
            _traceBuilder.Append("## Step ")
                .Append(_simulationStepIndex.ToString(CultureInfo.InvariantCulture))
                .Append(" Snapshot ")
                .Append((_traceSnapshotCount + 1).ToString(CultureInfo.InvariantCulture))
                .AppendLine();
            _traceBuilder.AppendLine();
            _traceBuilder.Append("Summary: bpDD=").Append(ddPairs.ToString(CultureInfo.InvariantCulture))
                .Append(", bpDS=").Append(dsPairs.ToString(CultureInfo.InvariantCulture))
                .Append(", contactOutputs=").Append(contactOutputs.ToString(CultureInfo.InvariantCulture))
                .Append(", sensorOutputs=").Append(sensorOutputs.ToString(CultureInfo.InvariantCulture))
                .AppendLine();
            _traceBuilder.AppendLine();

            AppendBodyTraceTable();
            AppendBroadPhasePairTraceTable();
            WriteAnalysisSnapshot(ddPairs, dsPairs, contactOutputs, sensorOutputs);

            File.AppendAllText(_traceDocumentPath, _traceBuilder.ToString(), Encoding.UTF8);
            _traceSnapshotCount++;
            _lastTraceStepIndex = _simulationStepIndex;
        }

        void RebuildNarrowPhaseTraceCache()
        {
            _narrowPhaseTraceByPairKey.Clear();

            int cellCount = _world.BroadPhase.CellCount;
            for (int i = 0; i < cellCount; i++)
            {
                ref CellContactOutput output = ref _world.CellContactOutputs[i];
                for (int j = 0; j < output.Count; j++)
                {
                    ref ContactCandidate candidate = ref output.Candidates[j];
                    AddNarrowPhaseTrace(candidate.PackedShapeIdA, candidate.PackedShapeIdB,
                        i, hasContact: true, hasSensorOverlap: false,
                        candidate.Manifold.PointCount, candidate.PairTypeTag, candidate.FlagsA, candidate.FlagsB);
                }

                ref CellSensorOutput sensorOutput = ref _world.CellSensorOutputs[i];
                for (int j = 0; j < sensorOutput.Count; j++)
                {
                    AddNarrowPhaseTrace(sensorOutput.ShapeIdA[j], sensorOutput.ShapeIdB[j],
                        i, hasContact: false, hasSensorOverlap: true,
                        0, PairType.DD, 0, 0);
                }
            }
        }

        void AddNarrowPhaseTrace(
            int packedShapeIdA,
            int packedShapeIdB,
            int cellId,
            bool hasContact,
            bool hasSensorOverlap,
            int pointCount,
            byte pairTypeTag,
            byte flagsA,
            byte flagsB)
        {
            ulong key = MakePairKey(packedShapeIdA, packedShapeIdB);
            _narrowPhaseTraceByPairKey.TryGetValue(key, out NarrowPhasePairTrace trace);

            trace.CellId = cellId;
            trace.PairTypeTag = pairTypeTag;
            if (hasContact)
            {
                trace.HasContact = true;
                trace.PointCount = Math.Max(trace.PointCount, pointCount);
                trace.FlagsA = flagsA;
                trace.FlagsB = flagsB;
            }

            if (hasSensorOverlap)
                trace.HasSensorOverlap = true;

            _narrowPhaseTraceByPairKey[key] = trace;
        }

        void WriteAnalysisSnapshot(int ddPairs, int dsPairs, int contactOutputs, int sensorOutputs)
        {
            if (string.IsNullOrEmpty(_analysisDocumentPath))
                return;

            CollectAnalysisShapes(out List<ShapeDebugSnapshot> shapes, out Dictionary<int, ShapeDebugSnapshot> shapeById);
            List<AnalysisPairSnapshot> unityPairs = CollectUnityAnalysisPairs(shapeById, TraceMaxPairRowsPerSnapshot, out int unityTotalRows);

            var aabbResultCounts = new Dictionary<string, int>();
            var unityResultCounts = new Dictionary<string, int>();
            int impossibleActualHits = 0;
            int aabbPotentialButRejected = 0;
            for (int i = 0; i < unityPairs.Count; i++)
            {
                AnalysisPairSnapshot pair = unityPairs[i];
                IncrementCounter(aabbResultCounts, pair.AabbNarrowResult);
                if (pair.AabbNarrowResult == "AabbSeparated" &&
                    (pair.UnityResult == "Contact" || pair.UnityResult == "SensorOverlap"))
                    impossibleActualHits++;

                if ((pair.AabbNarrowResult == "AabbPotentialContact" || pair.AabbNarrowResult == "AabbSensorOverlap") &&
                    pair.UnityResult == "RejectedByNarrowPhase")
                    aabbPotentialButRejected++;
            }

            for (int i = 0; i < unityPairs.Count; i++)
                IncrementCounter(unityResultCounts, unityPairs[i].UnityResult);

            int unitySummaryTotal = ddPairs + dsPairs;
            bool pairRowsComplete = unityTotalRows <= TraceMaxPairRowsPerSnapshot && unityPairs.Count == unitySummaryTotal;
            int pipelineDD = CountAnalysisPairsByType(unityPairs, PairType.DD);
            int pipelineDS = CountAnalysisPairsByType(unityPairs, PairType.DS);

            _analysisBuilder.Length = 0;
            _analysisBuilder.AppendLine();
            _analysisBuilder.Append("## Step ")
                .Append(_simulationStepIndex.ToString(CultureInfo.InvariantCulture))
                .Append(" Snapshot ")
                .Append((_traceSnapshotCount + 1).ToString(CultureInfo.InvariantCulture))
                .AppendLine();
            _analysisBuilder.AppendLine();
            AppendAnalysisMetricTable(ddPairs, dsPairs, contactOutputs, sensorOutputs, unityPairs.Count,
                pairRowsComplete, pipelineDD, pipelineDS, unityTotalRows, shapes.Count);

            if (unityTotalRows > unityPairs.Count)
            {
                _analysisBuilder.AppendLine();
                _analysisBuilder.Append("Pair rows were truncated in the Unity trace: ")
                    .Append(unityPairs.Count.ToString(CultureInfo.InvariantCulture))
                    .Append(" of ")
                    .Append(unityTotalRows.ToString(CultureInfo.InvariantCulture))
                    .AppendLine(" rows were written.");
            }

            _analysisBuilder.AppendLine();
            _analysisBuilder.AppendLine("### Narrow AABB Replay");
            _analysisBuilder.AppendLine();
            AppendAnalysisCounterTable("result", "count", aabbResultCounts);
            _analysisBuilder.AppendLine();
            AppendAnalysisCounterTable("unity result", "count", unityResultCounts);
            _analysisBuilder.AppendLine();
            _analysisBuilder.AppendLine("|check|count|");
            _analysisBuilder.AppendLine("|---|---|");
            AppendAnalysisTableRow("actual contact/sensor while AABB separated", impossibleActualHits);
            AppendAnalysisTableRow("AABB potential but Unity rejected", aabbPotentialButRejected);
            _analysisBuilder.AppendLine();

            _analysisBuilder.AppendLine("### Broadphase Pair Set Diff");
            _analysisBuilder.AppendLine();
            _analysisBuilder.AppendLine("Not computed in UnityAnalysis. This file only organizes Unity physics pipeline output; compare this section against the Python independent analysis.");
            _analysisBuilder.AppendLine();
            _analysisBuilder.AppendLine("|diff|count|");
            _analysisBuilder.AppendLine("|---|---|");
            AppendAnalysisTableRow("independent missing from Unity", "not computed");
            AppendAnalysisTableRow("Unity extra vs independent", "not computed");
            _analysisBuilder.AppendLine();

            AppendUnityPipelineAnalysisPairRows(unityPairs, unityTotalRows);
            File.AppendAllText(_analysisDocumentPath, _analysisBuilder.ToString(), Encoding.UTF8);
        }

        void CollectAnalysisShapes(out List<ShapeDebugSnapshot> shapes, out Dictionary<int, ShapeDebugSnapshot> shapeById)
        {
            int rows = Math.Min(_dynamicEntities.Count, TraceMaxBodyRowsPerSnapshot);
            shapes = new List<ShapeDebugSnapshot>(rows * 2);
            shapeById = new Dictionary<int, ShapeDebugSnapshot>(rows * 2);

            for (int i = 0; i < rows; i++)
            {
                EcsEntity entity = _dynamicEntities[i];
                if (TryReadShapeDebugSnapshot(entity, 0, out ShapeDebugSnapshot shape0))
                    AddAnalysisShape(shapes, shapeById, shape0);
                if (TryReadShapeDebugSnapshot(entity, 1, out ShapeDebugSnapshot shape1))
                    AddAnalysisShape(shapes, shapeById, shape1);
            }
        }

        static void AddAnalysisShape(
            List<ShapeDebugSnapshot> shapes,
            Dictionary<int, ShapeDebugSnapshot> shapeById,
            ShapeDebugSnapshot shape)
        {
            shapes.Add(shape);
            shapeById[shape.PackedShapeId] = shape;
        }

        List<AnalysisPairSnapshot> CollectUnityAnalysisPairs(
            Dictionary<int, ShapeDebugSnapshot> shapeById,
            int maxRows,
            out int totalRows)
        {
            totalRows = 0;
            var pairs = new List<AnalysisPairSnapshot>(Math.Min(maxRows, TraceMaxPairRowsPerSnapshot));
            int cellCount = _world.BroadPhase.CellCount;
            for (int cellId = 0; cellId < cellCount; cellId++)
            {
                ref CellNarrowBuffer buf = ref _world.NarrowPhaseBuffers.CellBuffers[cellId];
                for (int j = 0; j < buf.DDPairCount; j++)
                {
                    totalRows++;
                    if (pairs.Count < maxRows)
                        pairs.Add(BuildUnityAnalysisPair(ref buf, cellId, PairType.DD, buf.DDPairA[j], buf.DDPairB[j], shapeById));
                }

                for (int j = 0; j < buf.DSPairCount; j++)
                {
                    totalRows++;
                    if (pairs.Count < maxRows)
                        pairs.Add(BuildUnityAnalysisPair(ref buf, cellId, PairType.DS, buf.DSPairA[j], buf.DSPairB[j], shapeById));
                }
            }

            return pairs;
        }

        AnalysisPairSnapshot BuildUnityAnalysisPair(
            ref CellNarrowBuffer buf,
            int cellId,
            byte pairType,
            int localA,
            int localB,
            Dictionary<int, ShapeDebugSnapshot> shapeById)
        {
            int packedA = buf.OrigPackedShapeIds[localA];
            int packedB = buf.OrigPackedShapeIds[localB];
            ShapeDebugSnapshot shapeA = GetAnalysisShapeSnapshot(shapeById, packedA);
            ShapeDebugSnapshot shapeB = GetAnalysisShapeSnapshot(shapeById, packedB);
            NormalizeAnalysisPair(pairType, ref shapeA, ref shapeB);

            string result = "RejectedByNarrowPhase";
            ulong pairKey = MakePairKey(packedA, packedB);
            if (_narrowPhaseTraceByPairKey.TryGetValue(pairKey, out NarrowPhasePairTrace trace))
            {
                if (trace.HasContact)
                    result = "Contact";
                else if (trace.HasSensorOverlap)
                    result = "SensorOverlap";
            }

            return new AnalysisPairSnapshot
            {
                CellId = cellId,
                PairType = pairType,
                ShapeA = shapeA,
                ShapeB = shapeB,
                AabbNarrowResult = PredictAnalysisAabbNarrow(shapeA, shapeB),
                UnityResult = result
            };
        }

        ShapeDebugSnapshot GetAnalysisShapeSnapshot(Dictionary<int, ShapeDebugSnapshot> shapeById, int packedShapeId)
        {
            if (shapeById.TryGetValue(packedShapeId, out ShapeDebugSnapshot shape))
                return shape;

            int entity = GetPackedShapeEntityIndex(packedShapeId);
            int slot = GetPackedShapeSlotIndex(packedShapeId);
            TryReadShapeDebugSnapshot(new EcsEntity(entity, 0), slot, out shape);
            return shape;
        }

        static bool WorldAabbOverlaps(ShapeDebugSnapshot a, ShapeDebugSnapshot b)
        {
            return a.WorldMinX <= b.WorldMaxX && a.WorldMaxX >= b.WorldMinX &&
                   a.WorldMinY <= b.WorldMaxY && a.WorldMaxY >= b.WorldMinY;
        }

        static string PredictAnalysisAabbNarrow(ShapeDebugSnapshot a, ShapeDebugSnapshot b)
        {
            bool sensorA = (a.ShapeFlags & (byte)ShapeBPFlags.IsSensor) != 0;
            bool sensorB = (b.ShapeFlags & (byte)ShapeBPFlags.IsSensor) != 0;
            if (sensorA && sensorB)
                return "SkippedSensorSensor";
            if (!WorldAabbOverlaps(a, b))
                return "AabbSeparated";
            return sensorA || sensorB ? "AabbSensorOverlap" : "AabbPotentialContact";
        }

        static void NormalizeAnalysisPair(byte pairType, ref ShapeDebugSnapshot shapeA, ref ShapeDebugSnapshot shapeB)
        {
            if (pairType != PairType.DD || (uint)shapeA.PackedShapeId <= (uint)shapeB.PackedShapeId)
                return;

            ShapeDebugSnapshot tmp = shapeA;
            shapeA = shapeB;
            shapeB = tmp;
        }

        static int CountAnalysisPairsByType(List<AnalysisPairSnapshot> pairs, byte pairType)
        {
            int count = 0;
            for (int i = 0; i < pairs.Count; i++)
            {
                if (pairs[i].PairType == pairType)
                    count++;
            }

            return count;
        }

        static void IncrementCounter(Dictionary<string, int> counter, string key)
        {
            if (counter.TryGetValue(key, out int value))
                counter[key] = value + 1;
            else
                counter[key] = 1;
        }

        void AppendAnalysisMetricTable(
            int ddPairs,
            int dsPairs,
            int contactOutputs,
            int sensorOutputs,
            int unityPairRows,
            bool pairRowsComplete,
            int pipelineDD,
            int pipelineDS,
            int pipelineTotal,
            int shapeCount)
        {
            _analysisBuilder.AppendLine("|metric|value|");
            _analysisBuilder.AppendLine("|---|---|");
            AppendAnalysisTableRow("unity bpDD", ddPairs);
            AppendAnalysisTableRow("unity bpDS", dsPairs);
            AppendAnalysisTableRow("unity contactOutputs", contactOutputs);
            AppendAnalysisTableRow("unity sensorOutputs", sensorOutputs);
            AppendAnalysisTableRow("unity pair rows written", unityPairRows);
            AppendAnalysisTableRow("unity pair rows complete", pairRowsComplete ? "yes" : "no");
            AppendAnalysisTableRow("pipeline bpDD", pipelineDD);
            AppendAnalysisTableRow("pipeline bpDS", pipelineDS);
            AppendAnalysisTableRow("pipeline total pairs", pipelineTotal);
            AppendAnalysisTableRow("body shapes parsed", shapeCount);
            AppendAnalysisTableRow("anchor mismatches", "not computed");
            AppendAnalysisTableRow("cell-id mismatches", "not computed");
        }

        void AppendAnalysisCounterTable(string keyHeader, string valueHeader, Dictionary<string, int> counter)
        {
            _analysisBuilder.Append('|').Append(keyHeader).Append('|').Append(valueHeader).AppendLine("|");
            _analysisBuilder.AppendLine("|---|---|");
            var keys = new List<string>(counter.Keys);
            keys.Sort(StringComparer.Ordinal);
            for (int i = 0; i < keys.Count; i++)
                AppendAnalysisTableRow(keys[i], counter[keys[i]]);
        }

        void AppendUnityPipelineAnalysisPairRows(
            List<AnalysisPairSnapshot> unityPairs,
            int unityTotalRows)
        {
            _analysisBuilder.AppendLine("### Unity Pipeline Pair Rows");
            _analysisBuilder.AppendLine();
            _analysisBuilder.AppendLine("|cellId|pairType|aabbNarrow|unityResult|entityA|slotA|shapeIdA|aabbA|fatAabbA|entityB|slotB|shapeIdB|aabbB|fatAabbB|");
            _analysisBuilder.AppendLine("|---|---|---|---|---|---|---|---|---|---|---|---|---|---|");

            int rows = Math.Min(unityPairs.Count, AnalysisMaxPairRowsPerSnapshot);
            for (int i = 0; i < rows; i++)
            {
                AnalysisPairSnapshot pair = unityPairs[i];

                _analysisBuilder.Append('|')
                    .Append(pair.CellId.ToString(CultureInfo.InvariantCulture)).Append('|')
                    .Append(FormatPairType(pair.PairType)).Append('|')
                    .Append(pair.AabbNarrowResult).Append('|')
                    .Append(pair.UnityResult).Append('|')
                    .Append(pair.ShapeA.EntityIndex.ToString(CultureInfo.InvariantCulture)).Append('|')
                    .Append(pair.ShapeA.SlotIndex.ToString(CultureInfo.InvariantCulture)).Append('|')
                    .Append(pair.ShapeA.PackedShapeId.ToString(CultureInfo.InvariantCulture)).Append('|')
                    .Append(FormatWorldAabb(pair.ShapeA)).Append('|')
                    .Append(FormatFatAabb(pair.ShapeA)).Append('|')
                    .Append(pair.ShapeB.EntityIndex.ToString(CultureInfo.InvariantCulture)).Append('|')
                    .Append(pair.ShapeB.SlotIndex.ToString(CultureInfo.InvariantCulture)).Append('|')
                    .Append(pair.ShapeB.PackedShapeId.ToString(CultureInfo.InvariantCulture)).Append('|')
                    .Append(FormatWorldAabb(pair.ShapeB)).Append('|')
                    .Append(FormatFatAabb(pair.ShapeB)).Append('|')
                    .AppendLine();
            }

            if (unityTotalRows > rows)
            {
                _analysisBuilder.AppendLine();
                _analysisBuilder.Append("Unity pipeline pair rows truncated in this analysis: ")
                    .Append(rows.ToString(CultureInfo.InvariantCulture))
                    .Append(" of ")
                    .Append(unityTotalRows.ToString(CultureInfo.InvariantCulture))
                    .AppendLine(".");
            }

            _analysisBuilder.AppendLine();
        }

        void AppendAnalysisMetadataRow(string key, int value)
        {
            AppendAnalysisTableRow(key, value);
        }

        void AppendAnalysisMetadataRow(string key, string value)
        {
            AppendAnalysisTableRow(key, value);
        }

        void AppendAnalysisTableRow(string key, int value)
        {
            AppendAnalysisTableRow(key, value.ToString(CultureInfo.InvariantCulture));
        }

        void AppendAnalysisTableRow(string key, string value)
        {
            _analysisBuilder.Append('|').Append(key).Append('|').Append(value).AppendLine("|");
        }

        void AppendBodyTraceTable()
        {
            _traceBuilder.AppendLine("### Body Shape Cell Snapshot");
            _traceBuilder.AppendLine();
            _traceBuilder.AppendLine("|entityIndex|entityId|shapeId0|shapeType0|shapeFlags0|localAabb0|aabb0|fatAabb0|anchorCell0|cellTracker0|cellIds0|shapeId1|shapeType1|shapeFlags1|localAabb1|aabb1|fatAabb1|anchorCell1|cellTracker1|cellIds1|bpPairCount|npContactCount|sensorOverlapCount|");
            _traceBuilder.AppendLine("|---:|---:|---:|---:|---:|---|---|---|---:|---:|---|---:|---:|---:|---|---|---|---:|---:|---|---:|---:|---:|");

            int rows = Math.Min(_dynamicEntities.Count, TraceMaxBodyRowsPerSnapshot);
            for (int i = 0; i < rows; i++)
            {
                EcsEntity entity = _dynamicEntities[i];
                TryReadShapeDebugSnapshot(entity, 0, out ShapeDebugSnapshot shape0);
                TryReadShapeDebugSnapshot(entity, 1, out ShapeDebugSnapshot shape1);

                _traceBuilder.Append('|')
                    .Append(entity.Index.ToString(CultureInfo.InvariantCulture)).Append('|')
                    .Append(shape0.EntityId.ToString(CultureInfo.InvariantCulture)).Append('|')
                    .Append(FormatShapeId(shape0.PackedShapeId)).Append('|')
                    .Append(shape0.ShapeType.ToString(CultureInfo.InvariantCulture)).Append('|')
                    .Append(shape0.ShapeFlags.ToString(CultureInfo.InvariantCulture)).Append('|')
                    .Append(FormatLocalAabb(shape0)).Append('|')
                    .Append(FormatWorldAabb(shape0)).Append('|')
                    .Append(FormatFatAabb(shape0)).Append('|')
                    .Append(shape0.AnchorCell.ToString(CultureInfo.InvariantCulture)).Append('|')
                    .Append(shape0.CellTrackerId.ToString(CultureInfo.InvariantCulture)).Append('|')
                    .Append(FormatTraceCellText(shape0.CellIds)).Append('|')
                    .Append(FormatShapeId(shape1.PackedShapeId)).Append('|')
                    .Append(shape1.ShapeType.ToString(CultureInfo.InvariantCulture)).Append('|')
                    .Append(shape1.ShapeFlags.ToString(CultureInfo.InvariantCulture)).Append('|')
                    .Append(FormatLocalAabb(shape1)).Append('|')
                    .Append(FormatWorldAabb(shape1)).Append('|')
                    .Append(FormatFatAabb(shape1)).Append('|')
                    .Append(shape1.AnchorCell.ToString(CultureInfo.InvariantCulture)).Append('|')
                    .Append(shape1.CellTrackerId.ToString(CultureInfo.InvariantCulture)).Append('|')
                    .Append(FormatTraceCellText(shape1.CellIds)).Append('|')
                    .Append(_dynamicVisualBroadPhasePairCounts[i].ToString(CultureInfo.InvariantCulture)).Append('|')
                    .Append(_dynamicVisualNarrowPhaseContactCounts[i].ToString(CultureInfo.InvariantCulture)).Append('|')
                    .Append(_dynamicVisualSensorOverlapCounts[i].ToString(CultureInfo.InvariantCulture)).Append('|')
                    .AppendLine();
            }

            if (_dynamicEntities.Count > rows)
            {
                _traceBuilder.AppendLine();
                _traceBuilder.Append("Body rows truncated: ")
                    .Append(rows.ToString(CultureInfo.InvariantCulture))
                    .Append(" of ")
                    .Append(_dynamicEntities.Count.ToString(CultureInfo.InvariantCulture))
                    .AppendLine(".");
            }

            _traceBuilder.AppendLine();
        }

        void AppendBroadPhasePairTraceTable()
        {
            _traceBuilder.AppendLine("### Broadphase Pair To Narrowphase Result");
            _traceBuilder.AppendLine();
            _traceBuilder.AppendLine("|cellId|pairType|result|resultCell|points|entityA|slotA|shapeIdA|shapeTypeA|shapeFlagsA|anchorCellA|cellIdsA|aabbA|fatAabbA|entityB|slotB|shapeIdB|shapeTypeB|shapeFlagsB|anchorCellB|cellIdsB|aabbB|fatAabbB|");
            _traceBuilder.AppendLine("|---:|---|---|---:|---:|---:|---:|---:|---:|---:|---:|---|---|---|---:|---:|---:|---:|---:|---:|---|---|---|");

            int totalRows = 0;
            int writtenRows = 0;
            int cellCount = _world.BroadPhase.CellCount;
            for (int cellId = 0; cellId < cellCount; cellId++)
            {
                ref CellNarrowBuffer buf = ref _world.NarrowPhaseBuffers.CellBuffers[cellId];
                for (int j = 0; j < buf.DDPairCount; j++)
                {
                    totalRows++;
                    if (writtenRows < TraceMaxPairRowsPerSnapshot)
                    {
                        AppendBroadPhasePairTraceRow(ref buf, cellId, PairType.DD, buf.DDPairA[j], buf.DDPairB[j]);
                        writtenRows++;
                    }
                }

                for (int j = 0; j < buf.DSPairCount; j++)
                {
                    totalRows++;
                    if (writtenRows < TraceMaxPairRowsPerSnapshot)
                    {
                        AppendBroadPhasePairTraceRow(ref buf, cellId, PairType.DS, buf.DSPairA[j], buf.DSPairB[j]);
                        writtenRows++;
                    }
                }
            }

            if (totalRows > writtenRows)
            {
                _traceBuilder.AppendLine();
                _traceBuilder.Append("Pair rows truncated: ")
                    .Append(writtenRows.ToString(CultureInfo.InvariantCulture))
                    .Append(" of ")
                    .Append(totalRows.ToString(CultureInfo.InvariantCulture))
                    .AppendLine(".");
            }

            _traceBuilder.AppendLine();
        }

        void AppendBroadPhasePairTraceRow(
            ref CellNarrowBuffer buf,
            int cellId,
            byte pairType,
            int localA,
            int localB)
        {
            int packedA = buf.OrigPackedShapeIds[localA];
            int packedB = buf.OrigPackedShapeIds[localB];
            int entityA = GetPackedShapeEntityIndex(packedA);
            int entityB = GetPackedShapeEntityIndex(packedB);
            int slotA = GetPackedShapeSlotIndex(packedA);
            int slotB = GetPackedShapeSlotIndex(packedB);
            TryReadShapeDebugSnapshot(new EcsEntity(entityA, 0), slotA, out ShapeDebugSnapshot shapeA);
            TryReadShapeDebugSnapshot(new EcsEntity(entityB, 0), slotB, out ShapeDebugSnapshot shapeB);

            string result = "RejectedByNarrowPhase";
            int resultCell = -1;
            int pointCount = 0;
            ulong pairKey = MakePairKey(packedA, packedB);
            if (_narrowPhaseTraceByPairKey.TryGetValue(pairKey, out NarrowPhasePairTrace trace))
            {
                resultCell = trace.CellId;
                pointCount = trace.PointCount;
                if (trace.HasContact)
                    result = "Contact";
                else if (trace.HasSensorOverlap)
                    result = "SensorOverlap";
            }

            _traceBuilder.Append('|')
                .Append(cellId.ToString(CultureInfo.InvariantCulture)).Append('|')
                .Append(FormatPairType(pairType)).Append('|')
                .Append(result).Append('|')
                .Append(resultCell.ToString(CultureInfo.InvariantCulture)).Append('|')
                .Append(pointCount.ToString(CultureInfo.InvariantCulture)).Append('|')
                .Append(entityA.ToString(CultureInfo.InvariantCulture)).Append('|')
                .Append(slotA.ToString(CultureInfo.InvariantCulture)).Append('|')
                .Append(FormatShapeId(packedA)).Append('|')
                .Append(shapeA.ShapeType.ToString(CultureInfo.InvariantCulture)).Append('|')
                .Append(shapeA.ShapeFlags.ToString(CultureInfo.InvariantCulture)).Append('|')
                .Append(buf.AnchorCells[localA].ToString(CultureInfo.InvariantCulture)).Append('|')
                .Append(FormatTraceCellText(shapeA.CellIds)).Append('|')
                .Append(FormatWorldAabb(shapeA)).Append('|')
                .Append(FormatFatAabb(shapeA)).Append('|')
                .Append(entityB.ToString(CultureInfo.InvariantCulture)).Append('|')
                .Append(slotB.ToString(CultureInfo.InvariantCulture)).Append('|')
                .Append(FormatShapeId(packedB)).Append('|')
                .Append(shapeB.ShapeType.ToString(CultureInfo.InvariantCulture)).Append('|')
                .Append(shapeB.ShapeFlags.ToString(CultureInfo.InvariantCulture)).Append('|')
                .Append(buf.AnchorCells[localB].ToString(CultureInfo.InvariantCulture)).Append('|')
                .Append(FormatTraceCellText(shapeB.CellIds)).Append('|')
                .Append(FormatWorldAabb(shapeB)).Append('|')
                .Append(FormatFatAabb(shapeB)).Append('|')
                .AppendLine();
        }

        static string FormatPairType(byte pairType)
        {
            return pairType == PairType.DD ? "DD" : "DS";
        }

        static string FormatShapeId(int packedShapeId)
        {
            return packedShapeId.ToString(CultureInfo.InvariantCulture) + " (0x" +
                   packedShapeId.ToString("X8", CultureInfo.InvariantCulture) + ")";
        }

        static string FormatTraceCellText(string cells)
        {
            return string.IsNullOrEmpty(cells) ? "-" : cells;
        }

        int CountTouchingContacts()
        {
            int count = 0;
            int* flags = (int*)_world.ContactStore.Block.GetArrayRaw(ContactFields.Flags);
            int capacity = _world.ContactStore.Block.Capacity;
            int mask = (int)(ContactFlag.Touching | ContactFlag.Sensor);

            for (int i = 0; i < capacity; i++)
            {
                int f = flags[i];
                if ((f & mask) == (int)ContactFlag.Touching)
                    count++;
            }

            return count;
        }

        int CountApproxBodyOverlaps()
        {
            int count = 0;
            for (int i = 0; i < _dynamicEntities.Count; i++)
            {
                EcsEntity a = _dynamicEntities[i];
                PhysTransform xfA = _world.EcsWorld.ReadComponent<PhysTransform>(a);
                PhysBodyState bodyA = _world.EcsWorld.ReadComponent<PhysBodyState>(a);
                float ax = (float)FP.FromRaw(xfA.PosX);
                float ay = (float)FP.FromRaw(xfA.PosY);
                float ar = Mathf.Max((float)FP.FromRaw(bodyA.HalfW), (float)FP.FromRaw(bodyA.HalfH));

                for (int j = i + 1; j < _dynamicEntities.Count; j++)
                {
                    EcsEntity b = _dynamicEntities[j];
                    PhysTransform xfB = _world.EcsWorld.ReadComponent<PhysTransform>(b);
                    PhysBodyState bodyB = _world.EcsWorld.ReadComponent<PhysBodyState>(b);
                    float bx = (float)FP.FromRaw(xfB.PosX);
                    float by = (float)FP.FromRaw(xfB.PosY);
                    float br = Mathf.Max((float)FP.FromRaw(bodyB.HalfW), (float)FP.FromRaw(bodyB.HalfH));
                    float rr = ar + br;
                    float dx = bx - ax;
                    float dy = by - ay;
                    if (dx * dx + dy * dy <= rr * rr)
                        count++;
                }
            }

            return count;
        }

        GameObject CreateCircleVisual(string name, float radius, Color color)
        {
            const int segments = 12;
            var points = new Vector3[segments];
            for (int i = 0; i < segments; i++)
            {
                float angle = Mathf.PI * 2f * i / segments;
                points[i] = new Vector3(Mathf.Cos(angle) * radius, Mathf.Sin(angle) * radius, 0f);
            }

            return CreateLineVisual(name, points, true, 0.035f, color);
        }

        GameObject CreatePolygonVisual(string name, in Polygon polygon, Color color)
        {
            var points = new Vector3[polygon.Count];
            for (int i = 0; i < polygon.Count; i++)
                points[i] = new Vector3((float)polygon.Vertices[i].X, (float)polygon.Vertices[i].Y, 0f);

            return CreateLineVisual(name, points, true, 0.04f, color);
        }

        GameObject CreateFatAabbVisual(string name, float lineWidth)
        {
            var points = new[]
            {
                Vector3.zero,
                Vector3.zero,
                Vector3.zero,
                Vector3.zero
            };
            return CreateLineVisual(name, points, true, lineWidth, FatAabbColor, -4);
        }

        static void SetRectangleLinePoints(GameObject visual, float minX, float minY, float maxX, float maxY)
        {
            if (visual == null || !visual.TryGetComponent(out LineRenderer line))
                return;

            line.SetPosition(0, new Vector3(minX, minY, 0f));
            line.SetPosition(1, new Vector3(maxX, minY, 0f));
            line.SetPosition(2, new Vector3(maxX, maxY, 0f));
            line.SetPosition(3, new Vector3(minX, maxY, 0f));
        }

        GameObject CreateLineVisual(string name, Vector3[] localPoints, bool loop, float width, Color color, int sortingOrder = 0)
        {
            var go = new GameObject(name);
            var line = go.AddComponent<LineRenderer>();
            line.useWorldSpace = false;
            line.loop = loop;
            line.positionCount = localPoints.Length;
            line.startWidth = width;
            line.endWidth = width;
            line.sharedMaterial = _lineMaterial;
            line.startColor = color;
            line.endColor = color;
            line.sortingOrder = sortingOrder;
            line.alignment = LineAlignment.View;
            line.numCapVertices = 2;

            for (int i = 0; i < localPoints.Length; i++)
                line.SetPosition(i, localPoints[i]);

            return go;
        }

        static Polygon MakeTriangle(FP radius)
        {
            FP halfWidth = FP.FromFloat(0.8660254f) * radius;
            Hull hull = default;
            hull.Count = 3;
            hull.Points[0] = new FVector2(-halfWidth, -FP.Half * radius);
            hull.Points[1] = new FVector2(halfWidth, -FP.Half * radius);
            hull.Points[2] = new FVector2(FP.Zero, radius);
            return ConvexHullBuilder.MakePolygon(in hull, FP.Zero);
        }

        static PolygonGeo_0 ToPolygonGeo(in Polygon polygon)
        {
            PolygonGeo_0 geo = default;
            byte* verticesBytes = geo.Vertices;
            byte* normalsBytes = geo.Normals;
            FVector2* vertices = (FVector2*)verticesBytes;
            FVector2* normals = (FVector2*)normalsBytes;
            for (int i = 0; i < polygon.Count; i++)
            {
                vertices[i] = polygon.Vertices[i];
                normals[i] = polygon.Normals[i];
            }

            geo.CentroidX = polygon.Centroid.X.RawValue;
            geo.CentroidY = polygon.Centroid.Y.RawValue;
            geo.Radius = polygon.Radius.RawValue;
            geo.Count = polygon.Count;
            geo.Pad = 0;
            return geo;
        }

        static PolygonGeo_1 ToPolygonGeoSlot1(in Polygon polygon)
        {
            PolygonGeo_1 geo = default;
            byte* verticesBytes = geo.Vertices;
            byte* normalsBytes = geo.Normals;
            FVector2* vertices = (FVector2*)verticesBytes;
            FVector2* normals = (FVector2*)normalsBytes;
            for (int i = 0; i < polygon.Count; i++)
            {
                vertices[i] = polygon.Vertices[i];
                normals[i] = polygon.Normals[i];
            }

            geo.CentroidX = polygon.Centroid.X.RawValue;
            geo.CentroidY = polygon.Centroid.Y.RawValue;
            geo.Radius = polygon.Radius.RawValue;
            geo.Count = polygon.Count;
            geo.Pad = 0;
            return geo;
        }

        static void GetPolygonAabb(in Polygon polygon, out FP minX, out FP minY, out FP maxX, out FP maxY)
        {
            minX = polygon.Vertices[0].X;
            minY = polygon.Vertices[0].Y;
            maxX = polygon.Vertices[0].X;
            maxY = polygon.Vertices[0].Y;

            for (int i = 1; i < polygon.Count; i++)
            {
                FVector2 p = polygon.Vertices[i];
                if (p.X < minX) minX = p.X;
                if (p.Y < minY) minY = p.Y;
                if (p.X > maxX) maxX = p.X;
                if (p.Y > maxY) maxY = p.Y;
            }

            minX -= polygon.Radius;
            minY -= polygon.Radius;
            maxX += polygon.Radius;
            maxY += polygon.Radius;
        }

        static FP InverseOrZero(FP value)
        {
            return value > FP.Zero ? FP.One / value : FP.Zero;
        }

        static FP MaxAbs(FP a, FP b)
        {
            FP absA = Abs(a);
            FP absB = Abs(b);
            return absA > absB ? absA : absB;
        }

        static FP Abs(FP value)
        {
            return value < FP.Zero ? -value : value;
        }

        static float NextRange(System.Random random, float min, float max)
        {
            return min + (float)random.NextDouble() * (max - min);
        }
    }

#if UNITY_EDITOR
    static class RandomCollision1000LogMenu
    {
        const string MenuRoot = "Tools/NewFixedPhysics/RandomCollision1000 Logs/";
        const string AllLogsPath = MenuRoot + "All Logs";
        const string InfoLogsPath = MenuRoot + "Info Logs";
        const string WarningLogsPath = MenuRoot + "Warning Logs";
        const string CellCountsPath = MenuRoot + "Cell Counts";
        const string TraceFilesPath = MenuRoot + "Trace Files";
        const string RotationDiagPath = MenuRoot + "Rotation Diag";
        const string JobTracePath = MenuRoot + "Job Trace";

        [MenuItem(AllLogsPath)]
        static void ToggleAllLogs()
        {
            RandomCollision1000VisualTest.EnableRandomCollisionDiagnostics =
                !RandomCollision1000VisualTest.EnableRandomCollisionDiagnostics;
            RandomCollision1000VisualTest.SaveLogPreferences();
            UpdateChecks();
        }

        [MenuItem(AllLogsPath, true)]
        static bool ValidateAllLogs()
        {
            UpdateChecks();
            return true;
        }

        [MenuItem(InfoLogsPath)]
        static void ToggleInfoLogs()
        {
            Toggle(ref RandomCollision1000VisualTest.EnableConsoleInfoLogs);
        }

        [MenuItem(InfoLogsPath, true)]
        static bool ValidateInfoLogs()
        {
            UpdateChecks();
            return true;
        }

        [MenuItem(WarningLogsPath)]
        static void ToggleWarningLogs()
        {
            Toggle(ref RandomCollision1000VisualTest.EnableConsoleWarningLogs);
        }

        [MenuItem(WarningLogsPath, true)]
        static bool ValidateWarningLogs()
        {
            UpdateChecks();
            return true;
        }

        [MenuItem(CellCountsPath)]
        static void ToggleCellCounts()
        {
            Toggle(ref RandomCollision1000VisualTest.EnableCellBodyCountLogs);
        }

        [MenuItem(CellCountsPath, true)]
        static bool ValidateCellCounts()
        {
            UpdateChecks();
            return true;
        }

        [MenuItem(TraceFilesPath)]
        static void ToggleTraceFiles()
        {
            Toggle(ref RandomCollision1000VisualTest.EnableTraceDocuments);
        }

        [MenuItem(TraceFilesPath, true)]
        static bool ValidateTraceFiles()
        {
            UpdateChecks();
            return true;
        }

        [MenuItem(RotationDiagPath)]
        static void ToggleRotationDiag()
        {
            Toggle(ref RandomCollision1000VisualTest.EnableRotationDiagnostics);
        }

        [MenuItem(RotationDiagPath, true)]
        static bool ValidateRotationDiag()
        {
            UpdateChecks();
            return true;
        }

        [MenuItem(JobTracePath)]
        static void ToggleJobTrace()
        {
            Toggle(ref RandomCollision1000VisualTest.EnableJobCompletionTraceLogs);
        }

        [MenuItem(JobTracePath, true)]
        static bool ValidateJobTrace()
        {
            UpdateChecks();
            return true;
        }

        static void Toggle(ref bool value)
        {
            value = !value;
            RandomCollision1000VisualTest.SaveLogPreferences();
            UpdateChecks();
        }

        static void UpdateChecks()
        {
            Menu.SetChecked(AllLogsPath, RandomCollision1000VisualTest.EnableRandomCollisionDiagnostics);
            Menu.SetChecked(InfoLogsPath, RandomCollision1000VisualTest.EnableConsoleInfoLogs);
            Menu.SetChecked(WarningLogsPath, RandomCollision1000VisualTest.EnableConsoleWarningLogs);
            Menu.SetChecked(CellCountsPath, RandomCollision1000VisualTest.EnableCellBodyCountLogs);
            Menu.SetChecked(TraceFilesPath, RandomCollision1000VisualTest.EnableTraceDocuments);
            Menu.SetChecked(RotationDiagPath, RandomCollision1000VisualTest.EnableRotationDiagnostics);
            Menu.SetChecked(JobTracePath, RandomCollision1000VisualTest.EnableJobCompletionTraceLogs);
        }
    }
#endif

    [DisallowMultipleComponent]
    public sealed class RandomCollision1000BodyDebugInfo : MonoBehaviour
    {
        public int EntityId;
        public int EntityIndex;
        public int EntityVersion;
        public int ShapeId0;
        public int ShapeId1;
        public int ShapeType0;
        public int ShapeType1;
        public int ShapeFlags0;
        public int ShapeFlags1;
        public int CellTrackerId0 = -1;
        public int CellTrackerId1 = -1;
        public int CellCount0;
        public int CellCount1;
        public string CellIds0 = string.Empty;
        public string CellIds1 = string.Empty;
        public string ProxyKeys0 = string.Empty;
        public string ProxyKeys1 = string.Empty;
        public string Aabb0 = string.Empty;
        public string Aabb1 = string.Empty;
        public string FatAabb0 = string.Empty;
        public string FatAabb1 = string.Empty;
        public bool InBroadPhasePair;
        public bool InNarrowPhaseContact;
        public int BroadPhasePairCount;
        public int NarrowPhaseContactCount;
        public int SensorOverlapCount;
        public string BroadPhaseCellIds = string.Empty;
        public string NarrowPhaseCellIds = string.Empty;
        public string SensorCellIds = string.Empty;
        public int LastSyncedStep;
    }
}
