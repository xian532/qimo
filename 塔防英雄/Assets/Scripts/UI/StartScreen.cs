using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>
    /// 开始界面：标题、关卡选择、操作说明。
    /// 视图引用由引导层在运行时装配（见 <see cref="StartScreenRefs"/>）。
    /// </summary>
    // @trace UI-001, UI-003
    public sealed class StartScreen : MonoBehaviour
    {
        /// <summary>开始界面视图引用集合。</summary>
        public sealed class StartScreenRefs
        {
            public Button StartButton,TrialButton;
            public Button HelpButton;
            public GameObject HelpPanel;
            public Button HelpCloseButton;
            public Text TitleText;
            public Text VersionText;
            public Text SubtitleText;
            public Button[] LevelButtons;
            public Text[] LevelLabels, LevelStars;
        }

        [SerializeField] private Button _startButton, _trialButton;
        [SerializeField] private Button _helpButton;
        [SerializeField] private GameObject _helpPanel;
        [SerializeField] private Button _helpCloseButton;
        [SerializeField] private Text _titleText;
        [SerializeField] private Text _versionText;
        [SerializeField] private Text _subtitleText;
        [SerializeField] private Button[] _levelButtons;
        [SerializeField] private Text[] _levelLabels;
        private Text[] _levelStars;

        /// <summary>玩家点击「开始」时触发（使用当前选中的关卡）。</summary>
        public System.Action OnStartRequested, OnTrialRequested;

        /// <summary>玩家选择关卡时触发，参数为关卡序号（0 起）。</summary>
        public System.Action<int> OnLevelRequested;

        private int _selectedLevel;

        /// <summary>当前选中的关卡序号。</summary>
        public int SelectedLevel => _selectedLevel;

        public void Bind(StartScreenRefs refs)
        {
            if (refs == null) return;

            _startButton = refs.StartButton;
            _trialButton=refs.TrialButton;
            _trialButton.onClick.AddListener(()=>OnTrialRequested?.Invoke());
            _helpButton = refs.HelpButton;
            _helpPanel = refs.HelpPanel;
            _helpCloseButton = refs.HelpCloseButton;
            _titleText = refs.TitleText;
            _versionText = refs.VersionText;
            _subtitleText = refs.SubtitleText;
            _levelButtons = refs.LevelButtons;
            _levelLabels = refs.LevelLabels;
            _levelStars = refs.LevelStars;

            if (_levelButtons != null)
            {
                for (int i = 0; i < _levelButtons.Length; i++)
                {
                    int index = i;
                    if (_levelButtons[i] != null)
                    {
                        _levelButtons[i].onClick.AddListener(() => SelectLevel(index));
                    }
                }
            }

            // 注意：按钮回调必须在 Bind 里注册。
            // Awake 在 AddComponent 时就执行，此时视图引用尚未注入，_startButton 等仍为 null，
            // 若在 Awake 注册监听会静默失效（按钮点了没反应）。
            if (_startButton != null) _startButton.onClick.AddListener(HandleStart);
            if (_helpButton != null) _helpButton.onClick.AddListener(HandleHelpToggle);
            if (_helpCloseButton != null) _helpCloseButton.onClick.AddListener(HandleHelpToggle);

            if (_helpPanel != null) _helpPanel.SetActive(false);
            SelectLevel(_selectedLevel);
        }

        private void Start()
        {
            if (_titleText != null) _titleText.text = "余烬守望";
            if (_versionText != null)
            {
                _versionText.text = "";
            }
        }

        public void SetRecord(int index, int stars)
        {
            if (_levelStars == null || index < 0 || index >= _levelStars.Length) return;
            _levelStars[index].text = stars > 0 ? new string('★', stars) + new string('☆', 3 - stars) : "未通关";
            _levelStars[index].color = stars > 0 ? new Color32(255,213,139,255) : new Color32(144,170,182,255);
        }

        public void SelectLevel(int index, bool notify=true)
        {
            _selectedLevel = Mathf.Clamp(index, 0, _levelButtons.Length-1);
            if (_levelLabels != null)
            {
                for (int i = 0; i < _levelLabels.Length; i++)
                {
                    if (_levelLabels[i] == null) continue;
                    var selected=_levelButtons[i].transform.Find("Selected");
                    if(selected)selected.gameObject.SetActive(i==_selectedLevel);
                    _levelButtons[i].image.color = i == _selectedLevel ? new Color32(65,65,76,240) : new Color32(37,37,44,192);
                    _levelLabels[i].color = i == _selectedLevel
                        ? new Color32(255,250,239,255)
                        : new Color(0.78f, 0.80f, 0.86f);
                }
            }
            if (notify) OnLevelRequested?.Invoke(_selectedLevel);
        }

        void Update()
        {
            if (_helpPanel.activeSelf) { if(Input.GetKeyDown(KeyCode.Escape))HandleHelpToggle();return; }
            if(Input.GetKeyDown(KeyCode.Return)) HandleStart();
        }
        private void HandleStart()
        {
            OnStartRequested?.Invoke();
        }

        private void HandleHelpToggle()
        {
            if (_helpPanel == null) return;
            foreach(var b in _levelButtons)b.interactable=_helpPanel.activeSelf;
            _trialButton.interactable=_startButton.interactable=_helpButton.interactable=_helpPanel.activeSelf;
            _helpPanel.SetActive(!_helpPanel.activeSelf);
        }

        public void Show()
        {
            gameObject.SetActive(true);
        }

        public void Hide()
        {
            gameObject.SetActive(false);
        }
    }
}