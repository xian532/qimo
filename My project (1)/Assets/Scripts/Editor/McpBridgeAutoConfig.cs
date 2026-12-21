using System;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace Game.Editor
{
    /// <summary>
    /// 一次性把 MCP for Unity（com.coplaydev.unity-mcp）的传输方式切到 stdio：
    /// Unity 端随后自动监听 127.0.0.1:6400，外部 MCP 客户端（WorkBuddy）用
    /// uvx --from mcpforunityserver mcp-for-unity --transport stdio 即可连上编辑器。
    ///
    /// 触发条件：工程根目录存在哨兵文件 .mcp_setup_requested。
    /// 执行完成后自动删除哨兵，后续域重载不再重复执行（偏好已写入 EditorPrefs）。
    /// </summary>
    // @trace MECH-018
    [InitializeOnLoad]
    internal static class McpBridgeAutoConfig
    {
        private const string MarkerName = ".mcp_setup_requested";
        private const string PrefUseHttp = "MCPForUnity.UseHttpTransport";
        private const string PrefSetupCompleted = "MCPForUnity.SetupCompleted";
        private const string PrefSetupDismissed = "MCPForUnity.SetupDismissed";

        static McpBridgeAutoConfig()
        {
            if (Application.isBatchMode) return;
            EditorApplication.delayCall += Run;
        }

        private static void Run()
        {
            string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            string marker = Path.Combine(projectRoot, MarkerName);
            if (!File.Exists(marker)) return;

            try
            {
                EditorPrefs.SetBool(PrefUseHttp, false);
                EditorPrefs.SetBool(PrefSetupCompleted, true);
                EditorPrefs.SetBool(PrefSetupDismissed, true);

                var bridgeType = Type.GetType(
                    "MCPForUnity.Editor.Services.Transport.Transports.StdioBridgeHost, MCPForUnity.Editor");
                if (bridgeType != null)
                {
                    var startAuto = bridgeType.GetMethod(
                        "StartAutoConnect", BindingFlags.Public | BindingFlags.Static);
                    startAuto?.Invoke(null, null);
                    Debug.Log("[McpBridgeAutoConfig] MCP for Unity 已切换为 stdio 模式，Unity 桥开始监听 127.0.0.1:6400");
                }
                else
                {
                    Debug.LogWarning("[McpBridgeAutoConfig] 未找到 MCPForUnity.Editor 程序集，桥将由包自身在下次域重载后启动");
                }

                File.Delete(marker);
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[McpBridgeAutoConfig] 配置失败：" + ex.Message);
            }
        }
    }
}
