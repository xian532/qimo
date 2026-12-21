using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Game.Editor
{
    /// <summary>
    /// Windows 打包入口：菜单触发与命令行批处理共用同一段逻辑。
    /// 命令行示例：
    /// Unity.exe -batchmode -quit -projectPath "&lt;工程&gt;" -executeMethod Game.Editor.BuildRunner.BuildWindowsBatch
    /// </summary>
    // @trace PLAT-001, PLAT-002
    public static class BuildRunner
    {
        public const string OutputDir = "Build/Windows";
        public const string ExeName = "EmberWatch.exe";

        /// <summary>输出根目录（工程目录下的 Build/Windows），用绝对路径避免受进程工作目录影响。</summary>
        public static string OutputRoot =>
            Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Build", "Windows"));

        /// <summary>
        /// 哨兵文件触发打包：把该文件放进输出目录后，编辑器会在下一次资源刷新时自动打包。
        /// 便于自动化流程在不操作菜单的情况下拿到可执行程序。
        /// </summary>
        public static string BuildRequestFile => Path.Combine(OutputRoot, ".build_requested");

        [MenuItem("EmberWatch/3. 打包 Windows x64")]
        public static void BuildWindows64Menu()
        {
            BuildWindows64();
        }

        /// <summary>命令行批处理入口：显式设置退出码，便于 CI 感知失败。</summary>
        public static void BuildWindowsBatch()
        {
            int code = BuildWindows64();
            EditorApplication.Exit(code);
        }

        private static int BuildWindows64()
        {
            var scenes = EditorBuildSettings.scenes
                .Where(s => s.enabled)
                .Select(s => s.path)
                .ToArray();

            if (scenes.Length == 0)
            {
                Debug.LogError("[BuildRunner] 构建列表为空，拒绝打出空包。");
                return 2;
            }

            string outputRoot = OutputRoot;

            try
            {
                Directory.CreateDirectory(outputRoot);
            }
            catch (Exception e)
            {
                Debug.LogError("[BuildRunner] 无法创建输出目录: " + e.Message);
                return 3;
            }

            string exePath = Path.Combine(outputRoot, ExeName);
            var options = new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = exePath,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None
            };

            BuildReport report = BuildPipeline.BuildPlayer(options);
            if (report.summary.result != BuildResult.Succeeded)
            {
                Debug.LogError("[BuildRunner] 打包失败: " + report.summary.result
                    + "（错误 " + report.summary.totalErrors + " 个）");
                return 1;
            }

            double sizeMb = report.summary.totalSize / (1024.0 * 1024.0);
            Debug.Log($"[BuildRunner] 打包成功: {exePath}，体积 {sizeMb:F1} MB，"
                + $"用时 {report.summary.totalTime.TotalSeconds:F1}s，场景 {scenes.Length} 个。");
            return 0;
        }
    }
}
