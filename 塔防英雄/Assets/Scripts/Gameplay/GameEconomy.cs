using Game.Data;
using Game.Gameplay;
using UnityEngine;

namespace Game.Core
{
    /// <summary>
    /// 运行期共享状态访问器。由引导层（Boot）统一注入，避免各处运行时查找对象。
    /// 放在 Gameplay 层是因为它直接暴露 Hero / Build / Waves 三个玩法对象；
    /// 命名空间保留 Game.Core 以便既有 using 引用无需改动。
    /// </summary>
    // @trace UI-002, NUM-004
    public static class GameEconomy
    {
        public static int Gold { get; set; }
        public static int Crystals { get; set; }
        public static int BaseMaxHealth { get; set; } = 20;
        public static int WaveCount { get; set; }

        /// <summary>当前选中塔的升级费用；-1 表示当前不可升级。</summary>
        public static int SelectedTowerCost { get; set; } = -1;

        public static HeroController Hero { get; set; }
        public static BuildSystem Build { get; set; }
        public static WaveManager Waves { get; set; }

        public static void Reset()
        {
            Gold = 0;
            Crystals = 0;
            BaseMaxHealth = 20;
            WaveCount = 0;
            SelectedTowerCost = -1;
            Hero = null;
            Build = null;
            Waves = null;
        }
    }
}
