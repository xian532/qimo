using Game.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>
    /// 结束界面：胜利/失败标题、统计、星级、再来一局、返回主菜单。
    /// 视图引用由引导层在运行时装配（见 <see cref="EndScreenRefs"/>）。
    /// </summary>
    // @trace UI-001, UI-003
    public sealed class EndScreen : MonoBehaviour
    {
        /// <summary>结束界面视图引用集合。</summary>
        public sealed class EndScreenRefs
        {
            public Text ResultText;
            public Text StatsText;
            public Text StarText;
            public Button RestartButton;
            public Button MenuButton;
        }

        [SerializeField] private Text _resultText;
        [SerializeField] private Text _statsText;
        [SerializeField] private Text _starText;
        [SerializeField] private Button _restartButton;
        [SerializeField] private Button _menuButton;

        public System.Action OnRestartRequested;
        public System.Action OnMenuRequested;

        private int _leakedEnemies;
        private int _killedEnemies;
        private float _elapsed;

        public void Bind(EndScreenRefs refs)
        {
            if (refs == null) return;
            _resultText = refs.ResultText;
            _statsText = refs.StatsText;
            _starText = refs.StarText;
            _restartButton = refs.RestartButton;
            _menuButton = refs.MenuButton;

            // 与 StartScreen 同样的时序约束：Awake 早于 Bind，监听只能在 Bind 里注册。
            if (_restartButton != null) _restartButton.onClick.AddListener(HandleRestart);
            if (_menuButton != null) _menuButton.onClick.AddListener(HandleMenu);
        }

        /// <summary>
        /// 显示结算界面。
        /// 统计数据由引导层在战斗期间采集后传入：结束界面在战斗期间处于未激活状态，
        /// 无法订阅战斗事件，自身计时也会因为未激活而永远为 0。
        /// </summary>
        public void Show(bool victory, int killed, int leaked, float elapsedSeconds)
        {
            gameObject.SetActive(true);

            _killedEnemies = Mathf.Max(0, killed);
            _leakedEnemies = Mathf.Max(0, leaked);
            _elapsed = Mathf.Max(0f, elapsedSeconds);

            if (_resultText != null) _resultText.text = victory ? "关卡完成" : "防线失守";
            if (_statsText != null)
            {
                int minutes = Mathf.FloorToInt(_elapsed / 60f);
                int seconds = Mathf.FloorToInt(_elapsed % 60f);
                _statsText.text = $"用时 {minutes:00}:{seconds:00}\n击杀 {_killedEnemies}\n漏怪 {_leakedEnemies}";
            }

            if (_starText != null)
            {
                _starText.fontSize=54;
                int stars = CalculateStars(victory);
                _starText.text = new string('★', stars) + new string('☆', 3 - stars);
            }
        }

        public void ShowTrial(bool won,Game.Gameplay.HeroController hero,float elapsed)
        {
            Show(won,won?1:0,0,elapsed);
            _resultText.text=won?"试炼通过":"试炼未通过";
            _starText.text=won && hero.DamageTaken==0?"无伤制胜":"余烬领主";
            _starText.fontSize=36;
            _statsText.text=$"用时  {elapsed:F1} 秒     承伤  {hero.DamageTaken}\n完美格挡  {hero.Parries}     反击  {hero.Counters}\n练习成绩不计入战役";
        }

        private int CalculateStars(bool victory)
        {
            if (!victory) return 0;
            if (_leakedEnemies == 0) return 3;
            if (_leakedEnemies <= 3) return 2;
            return 1;
        }

        public void Hide()
        {
            gameObject.SetActive(false);
        }

        private void HandleRestart() => OnRestartRequested?.Invoke();
        private void HandleMenu() => OnMenuRequested?.Invoke();
    }
}