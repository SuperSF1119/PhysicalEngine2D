using System;
using UnityEngine;

namespace CustomECS.Physics
{
    [CreateAssetMenu(fileName = "PhysicsSettingsConfig", menuName = "Custom ECS Physics/Physics Settings Config")]
    public sealed class PhysicsSettingsConfig : ScriptableObject
    {
        public const string DefaultResourcesPath = "PhysicsSettingsConfig";

        [Header("Time")]
        [Min(0f)]
        [SerializeField] float dt = 0f;
        [Min(1)]
        [SerializeField] int subStepCount = 4;

        [Header("Gravity And Limits")]
        [SerializeField] Vector2 gravity = new Vector2(0f, -10f);
        [Min(0f)]
        [SerializeField] float maxLinearVelocity = 400f;
        [Min(0f)]
        [SerializeField] float maxAngularVelocity = 60f;

        [Header("Softness")]
        [Min(0f)]
        [SerializeField] float contactHertz = 30f;
        [Min(0f)]
        [SerializeField] float contactDampingRatio = 1f;
        [Min(0f)]
        [SerializeField] float jointHertz = 60f;
        [Min(0f)]
        [SerializeField] float jointDampingRatio = 1f;

        [Header("Correction")]
        [Min(0f)]
        [SerializeField] float contactPushOutVelocity = 3f;
        [Min(0f)]
        [SerializeField] float restitutionThreshold = 1f;

        [Header("Sleep")]
        [Min(0f)]
        [SerializeField] float sleepLinearThreshold = 0.05f;
        [Min(0f)]
        [SerializeField] float sleepAngularThreshold = 0.05f;
        [Min(0f)]
        [SerializeField] float sleepTimeThreshold = 0.5f;

        [Header("Events")]
        [Min(0f)]
        [SerializeField] float hitEventThreshold = 1f;

        [Header("Feature Switches")]
        [SerializeField] bool enableContinuous = true;
        [SerializeField] bool enableSleep = true;
        [SerializeField] bool enableWarmStarting = true;
        [Tooltip("Print BroadPhase/NarrowPhase per-cell job completion order and timing.")]
        [SerializeField] bool enableJobCompletionLogging;

        [Header("World And Grid")]
        [Range(0, 255)]
        [SerializeField] int worldIndex;
        [SerializeField] bool useEstimatedGridFromRadius;
        [Min(0f)]
        [SerializeField] float gridCellSize = 4f;
        [Min(0)]
        [SerializeField] int gridW = 8;
        [Min(0)]
        [SerializeField] int gridH = 8;
        [Min(0f)]
        [SerializeField] float estimatedWorldWidth = 32f;
        [Min(0f)]
        [SerializeField] float estimatedWorldHeight = 32f;
        [Min(0f)]
        [SerializeField] float estimatedMaxObjectRadius = 1f;
        [Min(0f)]
        [SerializeField] float estimatedMinObjectRadius = 1f;
        [Min(0f)]
        [SerializeField] float fatAABBMargin = 0.5f;

        [Header("Island And Solver Scheduling")]
        [Min(0)]
        [SerializeField] int maxSplitsPerStep = 4;
        [Min(0)]
        [SerializeField] int largeIslandBodyThreshold = 512;
        [Min(0)]
        [SerializeField] int largeIslandBlockThreshold = 256;
        [Min(1)]
        [SerializeField] int smallIslandBatchSize = 8;
        [Min(0)]
        [SerializeField] int maxCCDSubSteps = 4;

        public PhysicsSettings ToPhysicsSettings()
        {
            PhysicsSettings settings = PhysicsSettings.Default();

            settings.SubStepCount = Math.Max(1, subStepCount);
            settings.Gravity = new FVector2(FP.FromFloat(gravity.x), FP.FromFloat(gravity.y));
            settings.MaxLinearVelocity = FP.FromFloat(ClampNonNegative(maxLinearVelocity));
            settings.MaxAngularVelocity = FP.FromFloat(ClampNonNegative(maxAngularVelocity));
            settings.ContactHertz = FP.FromFloat(ClampNonNegative(contactHertz));
            settings.ContactDampingRatio = FP.FromFloat(ClampNonNegative(contactDampingRatio));
            settings.JointHertz = FP.FromFloat(ClampNonNegative(jointHertz));
            settings.JointDampingRatio = FP.FromFloat(ClampNonNegative(jointDampingRatio));
            settings.ContactPushOutVelocity = FP.FromFloat(ClampNonNegative(contactPushOutVelocity));
            settings.RestitutionThreshold = FP.FromFloat(ClampNonNegative(restitutionThreshold));
            settings.SleepLinearThreshold = FP.FromFloat(ClampNonNegative(sleepLinearThreshold));
            settings.SleepAngularThreshold = FP.FromFloat(ClampNonNegative(sleepAngularThreshold));
            settings.SleepTimeThreshold = FP.FromFloat(ClampNonNegative(sleepTimeThreshold));
            settings.HitEventThreshold = FP.FromFloat(ClampNonNegative(hitEventThreshold));
            settings.EnableContinuous = enableContinuous;
            settings.EnableSleep = enableSleep;
            settings.EnableWarmStarting = enableWarmStarting;
            settings.WorldIndex = (byte)Mathf.Clamp(worldIndex, 0, 255);

            if (useEstimatedGridFromRadius)
            {
                settings.SetEstimatedGridFromRadius(
                    FP.FromFloat(ClampNonNegative(estimatedWorldWidth)),
                    FP.FromFloat(ClampNonNegative(estimatedWorldHeight)),
                    FP.FromFloat(ClampNonNegative(estimatedMaxObjectRadius)),
                    FP.FromFloat(ClampNonNegative(estimatedMinObjectRadius)));
            }
            else
            {
                settings.GridCellSize = ToQ16(ClampNonNegative(gridCellSize));
                settings.GridW = Math.Max(0, gridW);
                settings.GridH = Math.Max(0, gridH);
            }

            settings.FatAABBMargin = FP.FromFloat(ClampNonNegative(fatAABBMargin));
            settings.EnableJobCompletionLogging = enableJobCompletionLogging;
            settings.MaxSplitsPerStep = Math.Max(0, maxSplitsPerStep);
            settings.LargeIslandBodyThreshold = Math.Max(0, largeIslandBodyThreshold);
            settings.LargeIslandBlockThreshold = Math.Max(0, largeIslandBlockThreshold);
            settings.SmallIslandBatchSize = Math.Max(1, smallIslandBatchSize);
            settings.MaxCCDSubSteps = Math.Max(0, maxCCDSubSteps);
            settings.UpdateDerivedFields(FP.FromFloat(ClampNonNegative(dt)));

            return settings;
        }

        void OnValidate()
        {
            dt = ClampNonNegative(dt);
            subStepCount = Math.Max(1, subStepCount);
            maxLinearVelocity = ClampNonNegative(maxLinearVelocity);
            maxAngularVelocity = ClampNonNegative(maxAngularVelocity);
            contactHertz = ClampNonNegative(contactHertz);
            contactDampingRatio = ClampNonNegative(contactDampingRatio);
            jointHertz = ClampNonNegative(jointHertz);
            jointDampingRatio = ClampNonNegative(jointDampingRatio);
            contactPushOutVelocity = ClampNonNegative(contactPushOutVelocity);
            restitutionThreshold = ClampNonNegative(restitutionThreshold);
            sleepLinearThreshold = ClampNonNegative(sleepLinearThreshold);
            sleepAngularThreshold = ClampNonNegative(sleepAngularThreshold);
            sleepTimeThreshold = ClampNonNegative(sleepTimeThreshold);
            hitEventThreshold = ClampNonNegative(hitEventThreshold);
            worldIndex = Mathf.Clamp(worldIndex, 0, 255);
            gridCellSize = ClampNonNegative(gridCellSize);
            gridW = Math.Max(0, gridW);
            gridH = Math.Max(0, gridH);
            estimatedWorldWidth = ClampNonNegative(estimatedWorldWidth);
            estimatedWorldHeight = ClampNonNegative(estimatedWorldHeight);
            estimatedMaxObjectRadius = ClampNonNegative(estimatedMaxObjectRadius);
            estimatedMinObjectRadius = ClampNonNegative(estimatedMinObjectRadius);
            fatAABBMargin = ClampNonNegative(fatAABBMargin);
            maxSplitsPerStep = Math.Max(0, maxSplitsPerStep);
            largeIslandBodyThreshold = Math.Max(0, largeIslandBodyThreshold);
            largeIslandBlockThreshold = Math.Max(0, largeIslandBlockThreshold);
            smallIslandBatchSize = Math.Max(1, smallIslandBatchSize);
            maxCCDSubSteps = Math.Max(0, maxCCDSubSteps);
        }

        static float ClampNonNegative(float value)
        {
            return float.IsNaN(value) || value < 0f ? 0f : value;
        }

        static int ToQ16(float value)
        {
            if (value <= 0f)
                return 0;

            double q16 = value * 65536.0;
            if (q16 >= int.MaxValue)
                return int.MaxValue;

            return Mathf.RoundToInt((float)q16);
        }
    }
}
