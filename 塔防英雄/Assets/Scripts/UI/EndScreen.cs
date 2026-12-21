using Game.Gameplay;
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
            public Button MenuButton, NextButton;
            public Text Chapter, NextLabel, Detail;
        }

        [SerializeField] private Text _resultText;
        [SerializeField] private Text _statsText;
        [SerializeField] private Text _starText;
        [SerializeField] private Button _restartButton;
        [SerializeField] private Button _menuButton;

        public System.Action OnRestartRequested;
        public System.Action OnMenuRequested, OnNextRequested;
        private EndScreenRefs view;

        // Bind once after the runtime UI is constructed.
        public void Bind(EndScreenRefs refs)
        {
            if (refs == null) return;
            view = refs;
            refs.NextButton.onClick.AddListener(() => OnNextRequested?.Invoke());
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
        void Layout(bool advance)
        {
            gameObject.SetActive(true);
            view.NextButton.gameObject.SetActive(advance);
            _restartButton.GetComponent<RectTransform>().anchoredPosition = new Vector2(advance ? -240 : -117, -210);
            _menuButton.GetComponent<RectTransform>().anchoredPosition = new Vector2(advance ? -21 : 117, -210);
        }

        public void Show(bool victory, int killed, int leaked, float elapsedSeconds, string chapter,
                         string next, bool record, int experience, int built, int upgraded)
        {
            Layout(victory && !string.IsNullOrEmpty(next));
            view.Chapter.text = chapter + "    /    防线战报";
            _resultText.text = !victory ? "防线失守" : next == null ? "决战告捷" : "防守成功";
            int stars = HeroProgress.Score(victory, leaked);
            _starText.fontSize = 46;
            _starText.text = new string('★', stars) + new string('☆', 3 - stars);
            int seconds = Mathf.FloorToInt(Mathf.Max(0, elapsedSeconds));
            _statsText.text = $"用时  {seconds/60:00}:{seconds%60:00}       击杀  {killed}       漏怪  {leaked}\n"
                            + $"建塔  {built}       升级  {upgraded}       经验  +{experience}";
            string hint = !victory ? "调整布防后再战，已获得的经验会保留" :
                stars == 3 ? "全程零漏怪" : stars == 2 ? "零漏怪可获三星" : "漏怪不超过 3 名可获二星";
            view.Detail.text = (record ? "最佳战绩刷新    /    " : "") + hint;
            view.NextLabel.text = "前往  " + next;
        }

        public void ShowTrial(bool won, HeroController hero, float elapsed)
        {
            Layout(false);
            view.Chapter.text = "余烬领主    /    首领试炼";
            _resultText.text = won ? "试炼通过" : "试炼未通过";
            _starText.text = won && hero.DamageTaken == 0 ? "无伤制胜" : "首领对决";
            _starText.fontSize = 36;
            _statsText.text = $"用时  {elapsed:F1} 秒     承伤  {hero.DamageTaken}\n完美格挡  {hero.Parries}     反击  {hero.Counters}";
            view.Detail.text = "练习成绩不计入战役";
        }

        public void Hide()
        {
            gameObject.SetActive(false);
        }

        private void HandleRestart() => OnRestartRequested?.Invoke();
        private void HandleMenu() => OnMenuRequested?.Invoke();
    }
}