using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.Timeline;

namespace Game.Editor
{
    /// <summary>
    /// 工程自检：对照《设计冻结清单》逐项核对工程是否落地，并输出可追溯性覆盖率。
    ///
    /// 用途一：交付前自测（资产是否齐、场景是否在构建列表、程序集分层是否健康）。
    /// 用途二：课程报告里的「需求 → 实现」对照表数据来源（@trace 覆盖率）。
    /// </summary>
    // @trace PLAT-001, PLAT-002, PLAT-003
    public static class ProjectValidator
    {
        private const string DefaultFreezePath = @"E:/workbody/2026-12-15-14-10-09/docs/design-freeze.json";
        private const string FreezePathPrefKey = "EmberWatch.FreezePath";

        private static readonly List<string> Errors = new List<string>();
        private static readonly List<string> Warnings = new List<string>();
        private static readonly List<string> Passes = new List<string>();

        [MenuItem("EmberWatch/4. 工程自检", false, 40)]
        public static void ValidateMenu()
        {
            Run();
        }

        public static bool Run()
        {
            Errors.Clear();
            Warnings.Clear();
            Passes.Clear();

            CheckScenes();
            CheckDataAssets();
            CheckMaterials();
            CheckAudio();
            CheckAnimationAndTimeline();
            CheckAssemblies();
            CheckTraceCoverage();
            CheckSourceHygiene();

            var report = new System.Text.StringBuilder();
            report.AppendLine("================ EmberWatch 工程自检 ================");
            foreach (string p in Passes) report.AppendLine("[OK]   " + p);
            foreach (string w in Warnings) report.AppendLine("[WARN] " + w);
            foreach (string e in Errors) report.AppendLine("[ERR]  " + e);
            report.AppendLine($"----------------------------------------------");
            report.AppendLine($"通过 {Passes.Count} 项，警告 {Warnings.Count} 项，错误 {Errors.Count} 项。");

            string text = report.ToString();
            if (Errors.Count == 0)
            {
                Debug.Log(text);
            }
            else
            {
                Debug.LogError(text);
            }

            return Errors.Count == 0;
        }

        // ------------------------------------------------------------------

        private static void CheckScenes()
        {
            var main = AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(SceneBootstrapBuilder.ScenePath);
            if (main == null)
            {
                Errors.Add("主场景缺失：" + SceneBootstrapBuilder.ScenePath + "（执行菜单 EmberWatch/0 生成）");
                return;
            }
            Passes.Add("主场景存在：" + SceneBootstrapBuilder.ScenePath);

            var buildScenes = EditorBuildSettings.scenes.Where(s => s.enabled).ToList();
            if (buildScenes.Count == 0)
            {
                Errors.Add("构建列表为空，打包会产出空包。");
            }
            else
            {
                if (buildScenes[0].path != SceneBootstrapBuilder.ScenePath)
                {
                    Errors.Add($"构建列表第 0 项应为 {SceneBootstrapBuilder.ScenePath}，实际为 {buildScenes[0].path}（否则启动即进入 SampleScene）。");
                }
                else
                {
                    Passes.Add("构建列表第 0 项为主场景，共 " + buildScenes.Count + " 个启用场景。");
                }
            }
        }

        private static void CheckDataAssets()
        {
            int enemies = AssetDatabase.FindAssets("t:EnemyConfig", new[] { "Assets/Settings" }).Length;
            int towers = AssetDatabase.FindAssets("t:TowerConfig", new[] { "Assets/Settings" }).Length;
            int heroes = AssetDatabase.FindAssets("t:HeroConfig", new[] { "Assets/Settings" }).Length;
            int levels = AssetDatabase.FindAssets("t:LevelConfig", new[] { "Assets/Settings" }).Length;

            Expect(enemies, 4, "敌人配置资产", "NUM-006");
            Expect(towers, 3, "防御塔配置资产", "NUM-002");
            Expect(heroes, 1, "英雄配置资产", "MECH-002");
            Expect(levels, 3, "关卡配置资产", "LEV-001");
        }

        private static void CheckMaterials()
        {
            var guids = AssetDatabase.FindAssets("t:Material", new[] { ContentAssetBuilder.MaterialDir });
            if (guids.Length < 7)
            {
                Errors.Add($"URP 材质资产不足：期望 ≥7，实际 {guids.Length}（模板 + 6 色板）。");
            }
            else
            {
                Passes.Add($"URP 材质资产 {guids.Length} 个。");
            }

            // 确认使用的是 URP Shader 而非 Built-in Standard
            var template = AssetDatabase.LoadAssetAtPath<Material>(ContentAssetBuilder.TemplateMaterialPath);
            if (template == null)
            {
                Errors.Add("材质模板缺失：" + ContentAssetBuilder.TemplateMaterialPath);
            }
            else if (template.shader == null)
            {
                Errors.Add("材质模板未绑定 Shader。");
            }
            else if (template.shader.name.StartsWith("Standard"))
            {
                Warnings.Add("材质模板使用了 Built-in Standard，当前工程是 URP，渲染可能异常，应改用 Universal Render Pipeline/Lit。");
            }
            else
            {
                Passes.Add("材质模板 Shader：" + template.shader.name);
            }
        }

        private static void CheckAudio()
        {
            var sfx = AssetDatabase.FindAssets("t:AudioClip", new[] { "Assets/Audio" })
                .Select(g => AssetDatabase.GUIDToAssetPath(g))
                .Where(p => Path.GetFileName(p).StartsWith("sfx_", StringComparison.OrdinalIgnoreCase))
                .ToList();
            var bgm = AssetDatabase.FindAssets("t:AudioClip", new[] { "Assets/Audio" })
                .Select(g => AssetDatabase.GUIDToAssetPath(g))
                .Where(p => Path.GetFileName(p).StartsWith("bgm_", StringComparison.OrdinalIgnoreCase))
                .ToList();

            if (sfx.Count < 19)
            {
                Errors.Add($"音效资产不足：策划案 §10.1 要求 19 项，实际 {sfx.Count}。");
            }
            else
            {
                Passes.Add($"音效资产 {sfx.Count} 个（策划案 §10.1 要求 19 项）。");
            }

            if (bgm.Count < 1)
            {
                Errors.Add("缺少背景音乐 bgm_ember_watch.wav。");
            }
            else
            {
                Passes.Add("背景音乐资产就绪。");
            }
        }

        private static void CheckAnimationAndTimeline()
        {
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>("Assets/Animations/Hero.controller");
            if (controller == null)
            {
                Errors.Add("Hero.controller 缺失。");
            }
            else
            {
                var names = controller.layers.SelectMany(l => l.stateMachine.states.Select(s => s.state.name)).ToList();
                foreach (string expected in new[] { "Idle", "Walk", "Attack", "Dead" })
                {
                    if (!names.Contains(expected))
                    {
                        Errors.Add($"Hero.controller 缺少状态 {expected}。");
                    }
                }
                if (names.Count >= 4) Passes.Add("Hero.controller 四态齐备：" + string.Join("/", names));
            }

            var timeline = AssetDatabase.LoadAssetAtPath<TimelineAsset>("Assets/Animations/IntroTimeline.playable");
            if (timeline == null)
            {
                Errors.Add("IntroTimeline.playable 缺失。");
                return;
            }

            int tracks = timeline.GetOutputTracks().Count();
            int animationTracks = timeline.GetOutputTracks().OfType<AnimationTrack>().Count();
            if (tracks < 3) Errors.Add($"过场 Timeline 轨道不足：期望 ≥3，实际 {tracks}。");
            else Passes.Add($"过场 Timeline 轨道 {tracks} 条（动画 {animationTracks} 条 + 音效轨）。");

            if (animationTracks < 2) Errors.Add("过场 Timeline 缺少镜头/英雄两条动画轨道。");
        }

        private static void CheckAssemblies()
        {
            var guids = AssetDatabase.FindAssets("t:AssemblyDefinitionAsset", new[] { "Assets/Scripts" });
            if (guids.Length != 8)
            {
                Errors.Add($"程序集定义数量异常：期望 8，实际 {guids.Length}。");
            }
            else
            {
                Passes.Add("程序集分层 8 个（Core/Data/Art/Gameplay/Presentation/UI/Boot/Editor）。");
            }

            // 依赖必须单向向下：Core 不得引用任何其它层
            var corePath = "Assets/Scripts/Core/EmberWatch.Core.asmdef";
            var core = ReadAsmdef(corePath);
            if (core == null)
            {
                Errors.Add("Core 程序集定义缺失：" + corePath);
            }
            else if (core.references != null && core.references.Length > 0)
            {
                Errors.Add("Core 层存在跨层引用：" + string.Join(", ", core.references) + "（Core 只能依赖引擎）。");
            }
            else
            {
                Passes.Add("Core 层零跨层依赖，反向依赖风险已消除。");
            }

            // Gameplay 不得被 Core/Data/Art 引用
            foreach (string lower in new[] { "Core", "Data", "Art" })
            {
                var asm = ReadAsmdef($"Assets/Scripts/{lower}/EmberWatch.{lower}.asmdef");
                if (asm == null) continue;
                if (asm.references != null &&
                    asm.references.Any(r => r.Contains("Gameplay") || r.Contains("Presentation") || r.Contains("UI") || r.Contains("Boot")))
                {
                    Errors.Add($"{lower} 层引用了上层程序集，破坏单向依赖树。");
                }
            }
        }

        [Serializable]
        private class AsmdefData
        {
            public string name;
            public string[] references;
            public string[] includePlatforms;
        }

        /// <summary>直接读 asmdef JSON：AssemblyDefinitionAsset 未公开 references 成员。</summary>
        private static AsmdefData ReadAsmdef(string assetPath)
        {
            string full = Path.GetFullPath(Path.Combine(Application.dataPath, "..", assetPath));
            if (!File.Exists(full)) return null;
            try
            {
                return JsonUtility.FromJson<AsmdefData>(File.ReadAllText(full));
            }
            catch
            {
                return null;
            }
        }

        private static void CheckTraceCoverage()
        {
            string freezePath = ResolveFreezePath();
            if (string.IsNullOrEmpty(freezePath) || !File.Exists(freezePath))
            {
                Warnings.Add("未找到 design-freeze.json，跳过 @trace 覆盖率校验。");
                return;
            }

            string json = File.ReadAllText(freezePath);
            var ids = new List<string>();
            foreach (Match m in Regex.Matches(json, "\"id\"\\s*:\\s*\"([A-Z]+-\\d+)\""))
            {
                ids.Add(m.Groups[1].Value);
            }

            var covered = new HashSet<string>();
            foreach (string file in Directory.GetFiles(Application.dataPath, "*.cs", SearchOption.AllDirectories))
            {
                string text = File.ReadAllText(file);
                foreach (Match m in Regex.Matches(text, "@trace\\s+([^\\r\\n]+)"))
                {
                    foreach (string raw in m.Groups[1].Value.Split(','))
                    {
                        string id = raw.Trim();
                        if (Regex.IsMatch(id, "^[A-Z]+-\\d+$")) covered.Add(id);
                    }
                }
            }

            var missing = ids.Where(id => !covered.Contains(id)).ToList();
            if (missing.Count == 0)
            {
                Passes.Add($"@trace 可追溯性全覆盖：{ids.Count}/{ids.Count} 条冻结需求均有实现标记。");
            }
            else
            {
                Errors.Add($"@trace 覆盖率 {ids.Count - missing.Count}/{ids.Count}，缺失：{string.Join(", ", missing)}");
            }
        }

        private static void CheckSourceHygiene()
        {
            // 不得残留 Hardcoded 的 TMP 依赖（工程未导入 TMP Essentials）
            int tmpHits = 0;
            foreach (string file in Directory.GetFiles(Application.dataPath, "*.cs", SearchOption.AllDirectories))
            {
                string text = File.ReadAllText(file);
                if (text.Contains("TMPro") || text.Contains("TextMeshPro")) tmpHits++;
            }
            if (tmpHits > 0)
            {
                Errors.Add($"检测到 {tmpHits} 个文件引用 TextMeshPro，但工程未导入 TMP Essentials（改用 UnityEngine.UI.Text）。");
            }
            else
            {
                Passes.Add("无 TMP 依赖，UI 走内置 UnityEngine.UI.Text + 系统中文字体。");
            }

            // 不应出现 Build-in Standard 材质的硬引用
            int standardHits = 0;
            foreach (string file in Directory.GetFiles(Application.dataPath, "*.cs", SearchOption.AllDirectories))
            {
                string text = File.ReadAllText(file);
                if (text.Contains("Shader.Find(\"Standard\")")) standardHits++;
            }
            if (standardHits > 0)
            {
                Warnings.Add($"检测到 {standardHits} 处 Shader.Find(\"Standard\")，URP 工程下请确认有回退逻辑。");
            }
        }

        private static void Expect(int actual, int expected, string label, string traceId)
        {
            if (actual == expected)
            {
                Passes.Add($"{label}：{actual} 个（{traceId}）。");
            }
            else
            {
                Errors.Add($"{label}数量不符：期望 {expected}，实际 {actual}（{traceId}）。");
            }
        }

        private static string ResolveFreezePath()
        {
            string custom = EditorPrefs.GetString(FreezePathPrefKey, string.Empty);
            if (!string.IsNullOrEmpty(custom) && File.Exists(custom)) return custom;

            string projectLocal = Path.GetFullPath(Path.Combine(Application.dataPath, "../Documents/design-freeze.json"));
            if (File.Exists(projectLocal)) return projectLocal;

            return File.Exists(DefaultFreezePath) ? DefaultFreezePath : null;
        }
    }
}
