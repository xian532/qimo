using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Game.Editor
{
    /// <summary>
    /// 自动装配入口。
    ///
    /// 设计意图：整个原型的「数值资产 / 材质 / 音频 / 动画状态机 / Timeline / 主场景」
    /// 全部由代码生成，避免手工拖拽引用造成的版本冲突，也让策划数值可以一键重建。
    /// 打开工程后编辑器完成首次编译，这里会自动跑一遍生成链；
    /// 之后如需重建，用菜单「EmberWatch/0. 一键生成全部资产与场景」。
    ///
    /// 另外提供「哨兵文件」打包通道：在 Build/Windows 下放置 .build_requested，
    /// 编辑器会在下一次轮询时自动打包 Windows x64 可执行程序，便于自动化流程。
    /// </summary>
    // @trace MECH-018, ART-001
    public static class ProjectAutoSetup
    {
        private static int _retryBudget = 120;

        [InitializeOnLoadMethod]
        private static void OnEditorLoad()
        {
            // 等编辑器完成一次导入与编译后再执行，否则 AssetDatabase 状态不稳定。
            EditorApplication.delayCall += TryAutoSetup;
            // 打包哨兵文件轮询
            EditorApplication.update += PollBuildRequest;
        }

        [MenuItem("EmberWatch/0. 一键生成全部资产与场景", false, 0)]
        public static void GenerateAllMenu()
        {
            GenerateAll();
        }

        private static void TryAutoSetup()
        {
            // 关键守卫：进入 Play 模式会触发一次域重载，若此时再生成场景，
            // EditorSceneManager.NewScene 会把正在运行的场景冲掉，导致 Play 模式被强行退出。
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isPlaying) return;

            if (EditorApplication.isCompiling || EditorApplication.isUpdating)
            {
                if (_retryBudget > 0)
                {
                    _retryBudget--;
                    EditorApplication.delayCall += TryAutoSetup;
                }
                return;
            }

            // 幂等守卫：主场景已存在就不再重复生成（避免用户手改场景后被覆盖）。
            // 用磁盘文件判断而不是 AssetDatabase —— 域重载期间资源库可能尚未就绪，
            // 此时 LoadAssetAtPath 会返回 null，导致误判并重复生成。
            // 注意：不能用 SessionState 做二次守卫，它在域重载后依然保留，
            // 会导致「场景被删除后无法重建」。
            if (File.Exists(SceneFilePath)) return;

            Debug.Log("[ProjectAutoSetup] 未检测到主场景，开始自动生成内容资产与场景……");
            GenerateAll();
        }

        /// <summary>轮询打包请求：存在 .build_requested 即触发一次 Windows 打包；存在 .regen_requested 则重生成内容资产。</summary>
        private static void PollBuildRequest()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isPlaying) return;

            string request = BuildRunner.BuildRequestFile;
            string dir = Path.GetDirectoryName(request);
            string regen = dir == null ? null : Path.Combine(dir, ".regen_requested");
            if (regen != null && File.Exists(regen))
            {
                try
                {
                    File.Delete(regen);
                }
                catch (Exception e)
                {
                    Debug.LogWarning("[ProjectAutoSetup] 无法删除重生成请求文件: " + e.Message);
                    return;
                }

                Debug.Log("[ProjectAutoSetup] 收到内容资产重生成请求，开始重建……");
                ContentAssetBuilder.CreateAll();
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();
                Debug.Log("[ProjectAutoSetup] 内容资产已重生成。");
                return;
            }

            if (!File.Exists(request)) return;

            try
            {
                File.Delete(request);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[ProjectAutoSetup] 无法删除打包请求文件: " + e.Message);
                return;
            }

            Debug.Log("[ProjectAutoSetup] 收到打包请求，开始构建 Windows x64 可执行程序……");
            PlayerSettingsSetup.Apply();
            BuildRunner.BuildWindows64Menu();
        }

        /// <summary>主场景在磁盘上的绝对路径。</summary>
        public static string SceneFilePath =>
            Path.GetFullPath(Path.Combine(Application.dataPath, "Scenes", "Main.unity"));

        /// <summary>执行完整生成链：数值资产 → 材质 → 音频 → 状态机 → Timeline → 主场景。</summary>
        public static void GenerateAll()
        {
            try
            {
                if (EditorApplication.isCompiling)
                {
                    Debug.LogWarning("[ProjectAutoSetup] 编辑器正在编译，请稍后重试（菜单 EmberWatch/0）。");
                    return;
                }

                if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isPlaying)
                {
                    Debug.LogWarning("[ProjectAutoSetup] 运行期不允许重建场景，已跳过。");
                    return;
                }

                ContentAssetBuilder.CreateAll();
                PlayerSettingsSetup.Apply();
                SceneBootstrapBuilder.BuildScene();
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();

                Debug.Log("[ProjectAutoSetup] 完成：内容资产与主场景已就绪 —— " + SceneBootstrapBuilder.ScenePath);
            }
            catch (Exception ex)
            {
                Debug.LogError("[ProjectAutoSetup] 自动生成失败：" + ex);
            }
        }
    }
}
