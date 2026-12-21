using UnityEditor;
using UnityEngine;

namespace Game.Editor
{
    /// <summary>
    /// 播放器设置：把产品名、分辨率、窗口行为等固化下来，
    /// 保证导出的可执行程序有独立窗口标题（便于与 Unity 编辑器区分）与稳定的初始分辨率。
    /// </summary>
    // @trace PLAT-001, PLAT-002
    public static class PlayerSettingsSetup
    {
        public const string ProductName = "EmberWatch";
        public const string CompanyName = "EmberWatch Studio";

        [MenuItem("EmberWatch/5. 应用播放器设置")]
        public static void ApplyMenu()
        {
            Apply();
        }

        public static void Apply()
        {
            PlayerSettings.productName = ProductName;
            PlayerSettings.companyName = CompanyName;
            PlayerSettings.defaultScreenWidth = 1920;
            PlayerSettings.defaultScreenHeight = 1080;
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.runInBackground = true;
            PlayerSettings.defaultIsNativeResolution = false;
            PlayerSettings.visibleInBackground = true;
            PlayerSettings.allowFullscreenSwitch = true;
            PlayerSettings.forceSingleInstance = false;
            PlayerSettings.SetApiCompatibilityLevel(BuildTargetGroup.Standalone, ApiCompatibilityLevel.NET_Standard_2_0);
            PlayerSettings.colorSpace = ColorSpace.Linear;

            AssetDatabase.SaveAssets();
            Debug.Log($"[PlayerSettingsSetup] 玩家设置已应用：{CompanyName} / {ProductName}，1920x1080 窗口（可缩放）。");
        }
    }
}
