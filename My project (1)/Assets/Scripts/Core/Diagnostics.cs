using UnityEngine;

namespace Game.Core
{
    /// <summary>
    /// 全局诊断开关。
    /// 正常对局时高频日志（每敌人生成、每次计数递减）保持关闭，只保留里程碑事件；
    /// 命令行自检模式（-ew-autoplay / -ew-timescale / -ew-level）会打开它，便于自动化回归取证。
    /// </summary>
    // @trace MECH-001
    public static class Diagnostics
    {
        /// <summary>是否输出高频诊断日志。</summary>
        public static bool Verbose { get; set; }

        /// <summary>仅在诊断模式下输出日志。</summary>
        public static void LogVerbose(object message)
        {
            if (Verbose) Debug.Log(message);
        }
    }
}
