// ═══════════════════════════════════════════════════════════════════════════════
// HeapCorruptionDiagWindow.cs
// 堆腐蚀诊断 Editor 窗口: 提供逐步执行物理管线的按钮,
// 每步执行后自动 Dispose 并报告是否崩溃。
// 打开方式: Unity 菜单 → Physics Debug → Heap Corruption Diagnostic
// ═══════════════════════════════════════════════════════════════════════════════

using System;
using CustomECS;
using CustomECS.Physics.Tests;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Jobs;
using UnityEditor;
using UnityEngine;

namespace CustomECS.Physics.Debug.Editor
{
    /// <summary>
    /// 堆腐蚀诊断窗口。提供按钮逐步执行物理管线各阶段,
    /// 每个按钮在执行后立即 Dispose, 验证该阶段是否引入堆腐蚀。
    /// <para>如果某个按钮点击后 Unity 崩溃, 则该步骤是堆腐蚀的来源。</para>
    /// </summary>
    public unsafe class HeapCorruptionDiagWindow : EditorWindow
    {
        private Vector2 _scrollPos;
        private string _lastResult = "尚未执行任何测试";
        private int _lastPassedLevel = -1;

        /// <summary>
        /// 菜单入口: 打开诊断窗口。
        /// </summary>
        [MenuItem("Physics Debug/Heap Corruption Diagnostic")]
        static void ShowWindow()
        {
            var win = GetWindow<HeapCorruptionDiagWindow>("堆腐蚀诊断");
            win.minSize = new Vector2(400, 500);
        }

        void OnGUI()
        {
            _scrollPos = EditorGUILayout.BeginScrollView(_scrollPos);

            EditorGUILayout.LabelField("物理管线堆腐蚀逐步诊断", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "每个按钮执行到指定管线步骤后立即 Dispose。\n" +
                "如果点击后 Unity 崩溃, 则该步骤引入了堆腐蚀。\n" +
                "请从 Level 0 开始依次点击。", MessageType.Info);

            EditorGUILayout.Space(10);

            EditorGUILayout.LabelField($"上次结果: {_lastResult}",
                _lastResult.Contains("✓") ? EditorStyles.boldLabel : EditorStyles.label);
            EditorGUILayout.LabelField($"已通过最高级别: Level {_lastPassedLevel}");

            EditorGUILayout.Space(10);
            EditorGUILayout.LabelField("═══ 空世界测试 ═══", EditorStyles.boldLabel);

            if (GUILayout.Button("Level 0: 空世界 Create + Dispose (无 Body, 无 Step)", GUILayout.Height(30)))
                RunLevel0();

            EditorGUILayout.Space(5);
            EditorGUILayout.LabelField("═══ 有 Body 但不 Step ═══", EditorStyles.boldLabel);

            if (GUILayout.Button("Level 1: 有 Body Create + Dispose (无 Step)", GUILayout.Height(30)))
                RunLevel1();

            if (GUILayout.Button("Level 2: BeginFrame Only + Dispose", GUILayout.Height(30)))
                RunLevel2();

            EditorGUILayout.Space(5);
            EditorGUILayout.LabelField("═══ 逐步骤管线 ═══", EditorStyles.boldLabel);

            if (GUILayout.Button("Level 3: BroadPhase Only (#01) + Dispose", GUILayout.Height(30)))
                RunLevel3();

            if (GUILayout.Button("Level 4: + NarrowPhase (#01-#02) + Dispose", GUILayout.Height(30)))
                RunLevel4();

            if (GUILayout.Button("Level 5: + IslandSystem (#01-#03) + Dispose", GUILayout.Height(30)))
                RunLevel5();

            if (GUILayout.Button("Level 6: + Solver (#01-#09) + Dispose", GUILayout.Height(30)))
                RunLevel6();

            EditorGUILayout.Space(5);
            EditorGUILayout.LabelField("═══ 完整 Step ═══", EditorStyles.boldLabel);

            if (GUILayout.Button("Level 7: 完整 Step (单帧) + Dispose", GUILayout.Height(30)))
                RunLevel7();

            if (GUILayout.Button("Level 8: 完整 Step × 10 帧 + Dispose", GUILayout.Height(30)))
                RunLevel8();

            if (GUILayout.Button("Level 9: 多 Body 碰撞 × 30 帧 + Dispose", GUILayout.Height(30)))
                RunLevel9();

            EditorGUILayout.Space(10);
            EditorGUILayout.LabelField("═══ 精确帧数测试 (1 Body) ═══", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("已知 10 帧通过, 25 帧崩溃。逐帧测试:", MessageType.None);

            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("15帧")) RunFrameCount(15);
            if (GUILayout.Button("20帧")) RunFrameCount(20);
            if (GUILayout.Button("21帧")) RunFrameCount(21);
            if (GUILayout.Button("22帧")) RunFrameCount(22);
            if (GUILayout.Button("23帧")) RunFrameCount(23);
            EditorGUILayout.EndHorizontal();
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("24帧")) RunFrameCount(24);
            if (GUILayout.Button("25帧")) RunFrameCount(25);
            if (GUILayout.Button("30帧")) RunFrameCount(30);
            if (GUILayout.Button("40帧")) RunFrameCount(40);
            if (GUILayout.Button("50帧")) RunFrameCount(50);
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.Space(10);
            EditorGUILayout.LabelField("═══ 第 21 帧逐步骤诊断 ═══", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("先跑 20 帧正常 Step, 然后第 21 帧逐步执行:", MessageType.None);

            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("20帧+第21帧\nBroadPhase")) Run21stFrame_BroadPhase();
            if (GUILayout.Button("20帧+第21帧\n+NarrowPhase")) Run21stFrame_NarrowPhase();
            if (GUILayout.Button("20帧+第21帧\n+Island")) Run21stFrame_Island();
            EditorGUILayout.EndHorizontal();
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("20帧+第21帧\n+Solver")) Run21stFrame_Solver();
            if (GUILayout.Button("20帧+第21帧\n完整Step")) Run21stFrame_Full();
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.Space(10);
            EditorGUILayout.LabelField("═══ 一键全量运行 ═══", EditorStyles.boldLabel);

            if (GUILayout.Button("▶ 顺序运行全部 Level (第一个崩溃即定位)", GUILayout.Height(35)))
                RunAllSequential();

            EditorGUILayout.EndScrollView();
        }

        // ════════════════════════════════════════════════════════════════════
        //  各 Level 实现
        // ════════════════════════════════════════════════════════════════════

        /// <summary>
        /// 创建一个标准的 8×8 网格物理世界。
        /// </summary>
        static PhysicsSettings MakeSettings()
        {
            PhysicsSettings settings = PhysicsSettings.Default();
            settings.GridCellSize = 4 << 16;
            settings.GridW = 8;
            settings.GridH = 8;
            settings.EnableContinuous = true;
            settings.EnableSleep = true;
            return settings;
        }

        void RunLevel0()
        {
            PhysicsWorld world = default;
            PhysicsWorld.CreateInPlace(ref world, MakeSettings());
            world.Dispose();
            Pass(0, "空世界 Create+Dispose");
        }

        void RunLevel1()
        {
            PhysicsWorld world = default;
            PhysicsWorld.CreateInPlace(ref world, MakeSettings());
            PhysicsPipelineTestWorld.AddDynamicCircle(
                ref world, FP.Zero, (FP)5, FP.One, FP.One,
                FVector2.Zero, FP.Zero, FP.One);
            world.Dispose();
            Pass(1, "有 Body Create+Dispose");
        }

        void RunLevel2()
        {
            PhysicsWorld world = default;
            PhysicsWorld.CreateInPlace(ref world, MakeSettings());
            PhysicsPipelineTestWorld.AddDynamicCircle(
                ref world, FP.Zero, (FP)5, FP.One, FP.One,
                FVector2.Zero, FP.Zero, FP.One);
            PhysicsPipelineTestWorld.BeginFrame(ref world);
            world.Dispose();
            Pass(2, "BeginFrame Only");
        }

        void RunLevel3()
        {
            PhysicsWorld world = default;
            PhysicsWorld.CreateInPlace(ref world, MakeSettings());
            PhysicsPipelineTestWorld.AddDynamicCircle(
                ref world, FP.Zero, (FP)5, FP.One, FP.One,
                FVector2.Zero, FP.Zero, FP.One);
            PhysicsPipelineTestWorld.BeginFrame(ref world);
            BroadPhaseSystem.Execute(ref world);
            world.Dispose();
            Pass(3, "BroadPhase Only");
        }

        void RunLevel4()
        {
            PhysicsWorld world = default;
            PhysicsWorld.CreateInPlace(ref world, MakeSettings());
            PhysicsPipelineTestWorld.AddDynamicCircle(
                ref world, FP.Zero, (FP)5, FP.One, FP.One,
                FVector2.Zero, FP.Zero, FP.One);
            PhysicsPipelineTestWorld.BeginFrame(ref world);
            BroadPhaseSystem.Execute(ref world);
            NarrowPhaseSystem.Execute(ref world);
            world.Dispose();
            Pass(4, "BroadPhase + NarrowPhase");
        }

        void RunLevel5()
        {
            PhysicsWorld world = default;
            PhysicsWorld.CreateInPlace(ref world, MakeSettings());
            PhysicsPipelineTestWorld.AddDynamicCircle(
                ref world, FP.Zero, (FP)5, FP.One, FP.One,
                FVector2.Zero, FP.Zero, FP.One);
            PhysicsPipelineTestWorld.BeginFrame(ref world);
            BroadPhaseSystem.Execute(ref world);
            NarrowPhaseSystem.Execute(ref world);
            IslandSystem.Execute(ref world);
            world.Dispose();
            Pass(5, "Zone A 完整 (#01-#03)");
        }

        void RunLevel6()
        {
            PhysicsWorld world = default;
            PhysicsWorld.CreateInPlace(ref world, MakeSettings());
            PhysicsPipelineTestWorld.AddDynamicCircle(
                ref world, FP.Zero, (FP)5, FP.One, FP.One,
                FVector2.Zero, FP.Zero, FP.One);
            PhysicsPipelineTestWorld.BeginFrame(ref world);
            BroadPhaseSystem.Execute(ref world);
            NarrowPhaseSystem.Execute(ref world);
            IslandSystem.Execute(ref world);
            JobHandle solverHandle = SolverPipeline.Execute(ref world);
            solverHandle.Complete();
            world.Dispose();
            Pass(6, "Zone A + Solver");
        }

        void RunLevel7()
        {
            PhysicsWorld world = default;
            PhysicsWorld.CreateInPlace(ref world, MakeSettings());
            PhysicsPipelineTestWorld.AddDynamicCircle(
                ref world, FP.Zero, (FP)5, FP.One, FP.One,
                FVector2.Zero, FP.Zero, FP.One);
            PhysicsPipelineTestWorld.BeginFrame(ref world);
            PhysicsSystemGroup.Update(ref world);
            world.Dispose();
            Pass(7, "完整 Step (单帧)");
        }

        void RunLevel8()
        {
            PhysicsWorld world = default;
            PhysicsWorld.CreateInPlace(ref world, MakeSettings());
            PhysicsPipelineTestWorld.AddDynamicCircle(
                ref world, FP.Zero, (FP)5, FP.One, FP.One,
                FVector2.Zero, FP.Zero, FP.One);
            FP dt = FP.FromFloat(0.016f);
            for (int i = 0; i < 10; i++)
                world.Step(dt);
            world.Dispose();
            Pass(8, "10 帧 Step");
        }

        void RunLevel9()
        {
            PhysicsWorld world = default;
            PhysicsWorld.CreateInPlace(ref world, MakeSettings());
            PhysicsPipelineTestWorld.AddDynamicCircle(
                ref world, (FP)(-1), (FP)5, FP.One, FP.One,
                FVector2.Zero, FP.Zero, FP.One);
            PhysicsPipelineTestWorld.AddDynamicCircle(
                ref world, (FP)1, (FP)5, FP.One, FP.One,
                FVector2.Zero, FP.Zero, FP.One);
            PhysicsPipelineTestWorld.AddDynamicCircle(
                ref world, FP.Zero, (FP)8, FP.One, FP.One,
                FVector2.Zero, FP.Zero, FP.One);
            FP dt = FP.FromFloat(0.016f);
            for (int i = 0; i < 30; i++)
                world.Step(dt);
            world.Dispose();
            Pass(9, "多 Body 碰撞 30 帧");
        }

        /// <summary>
        /// 运行指定帧数的 1 Body Step 测试。用于精确定位崩溃帧。
        /// </summary>
        void RunFrameCount(int frameCount)
        {
            PhysicsWorld world = default;
            PhysicsWorld.CreateInPlace(ref world, MakeSettings());
            PhysicsPipelineTestWorld.AddDynamicCircle(
                ref world, FP.Zero, (FP)5, FP.One, FP.One,
                FVector2.Zero, FP.Zero, FP.One);
            FP dt = FP.FromFloat(0.016f);
            for (int i = 0; i < frameCount; i++)
                world.Step(dt);
            world.Dispose();
            Pass(100 + frameCount, $"1 Body {frameCount} 帧");
        }

        /// <summary>
        /// 先跑 20 帧正常 Step, 然后分解第 21 帧。共用的初始化部分。
        /// </summary>
        PhysicsWorld Create21stFrameWorld()
        {
            PhysicsWorld world = default;
            PhysicsWorld.CreateInPlace(ref world, MakeSettings());
            PhysicsPipelineTestWorld.AddDynamicCircle(
                ref world, FP.Zero, (FP)5, FP.One, FP.One,
                FVector2.Zero, FP.Zero, FP.One);
            FP dt = FP.FromFloat(0.016f);
            for (int i = 0; i < 20; i++)
                world.Step(dt);
            // 第 21 帧的帧初始化
            world.Settings.UpdateDerivedFields(dt);
            world.Profile.Reset();
            world.ArchetypeCount = world.EcsWorld.ArchetypeCount;
            world.ArchetypesPtr = world.EcsWorld.GetArchetype(0);
            int totalChunks = PhysicsPipelineTestWorld.CountPhysicsChunks(ref world);
            world.RefitDirtyFlags.ResizeIfNeeded(totalChunks);
            world.RefitDirtyFlags.ClearAll();
            return world;
        }

        void Run21stFrame_BroadPhase()
        {
            PhysicsWorld world = Create21stFrameWorld();
            BroadPhaseSystem.Execute(ref world);
            world.Dispose();
            Pass(210, "第21帧 BroadPhase Only");
        }

        void Run21stFrame_NarrowPhase()
        {
            PhysicsWorld world = Create21stFrameWorld();
            BroadPhaseSystem.Execute(ref world);
            NarrowPhaseSystem.Execute(ref world);
            world.Dispose();
            Pass(211, "第21帧 +NarrowPhase");
        }

        void Run21stFrame_Island()
        {
            PhysicsWorld world = Create21stFrameWorld();
            BroadPhaseSystem.Execute(ref world);
            NarrowPhaseSystem.Execute(ref world);
            IslandSystem.Execute(ref world);
            world.Dispose();
            Pass(212, "第21帧 +Island");
        }

        void Run21stFrame_Solver()
        {
            PhysicsWorld world = Create21stFrameWorld();
            BroadPhaseSystem.Execute(ref world);
            NarrowPhaseSystem.Execute(ref world);
            IslandSystem.Execute(ref world);
            JobHandle h = SolverPipeline.Execute(ref world);
            h.Complete();
            world.Dispose();
            Pass(213, "第21帧 +Solver");
        }

        void Run21stFrame_Full()
        {
            PhysicsWorld world = Create21stFrameWorld();
            PhysicsSystemGroup.Update(ref world);
            world.Dispose();
            Pass(214, "第21帧 完整Step");
        }

        /// <summary>
        /// 顺序运行全部 Level, 第一个抛异常的即定位腐蚀源。
        /// </summary>
        void RunAllSequential()
        {
            _lastPassedLevel = -1;
            _lastResult = "正在运行...";
            Repaint();

            try { RunLevel0(); } catch (Exception e) { Fail(0, e); return; }
            try { RunLevel1(); } catch (Exception e) { Fail(1, e); return; }
            try { RunLevel2(); } catch (Exception e) { Fail(2, e); return; }
            try { RunLevel3(); } catch (Exception e) { Fail(3, e); return; }
            try { RunLevel4(); } catch (Exception e) { Fail(4, e); return; }
            try { RunLevel5(); } catch (Exception e) { Fail(5, e); return; }
            try { RunLevel6(); } catch (Exception e) { Fail(6, e); return; }
            try { RunLevel7(); } catch (Exception e) { Fail(7, e); return; }
            try { RunLevel8(); } catch (Exception e) { Fail(8, e); return; }
            try { RunLevel9(); } catch (Exception e) { Fail(9, e); return; }

            _lastResult = "✓ 全部 Level 通过! 无堆腐蚀检测到。";
            Repaint();
        }

        void Pass(int level, string desc)
        {
            _lastPassedLevel = level;
            _lastResult = $"✓ Level {level} 通过: {desc}";
            UnityEngine.Debug.Log($"[HeapDiag] ✓ Level {level} 通过: {desc}");
            Repaint();
        }

        void Fail(int level, Exception e)
        {
            _lastResult = $"✗ Level {level} 失败: {e.Message}";
            UnityEngine.Debug.LogError($"[HeapDiag] ✗ Level {level} 失败: {e}");
            Repaint();
        }
    }
}
