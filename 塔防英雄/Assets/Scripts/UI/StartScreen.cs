using UnityEngine;
using UnityEngine.UI;
using Game.Gameplay;

namespace Game.UI
{
    /// <summary>
    /// 开始界面：标题、关卡选择、操作说明。
    /// 视图引用由引导层在运行时装配（见 <see cref="StartScreenRefs"/>）。
    /// </summary>
    // @trace UI-001, UI-003
    public sealed class StartScreen : MonoBehaviour
    {
        const string TutorialSeenKey = "EmberWatch.Tutorial.Seen.v1";
        /// <summary>开始界面视图引用集合。</summary>
        [System.Serializable]
        public sealed class StartScreenRefs
        {
            public Button StartButton,TrialButton,EndlessButton,ChallengeButton;
            public Text EndlessRecord,ChallengeRecord;
            public Button HelpButton;
            public GameObject HelpPanel;
            public Button HelpCloseButton;
            public Button SettingsButton;
            public GameObject SettingsPanel;
            public Button SettingsCloseButton;
            public Button SaveButton;
            public GameObject SavePanel;
            public Button SaveCloseButton;
            public SaveSlotPanel SlotPanel;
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
        [SerializeField] private Button _settingsButton, _settingsCloseButton;
        [SerializeField] private GameObject _settingsPanel;
        [SerializeField] private Button _saveButton, _saveCloseButton;
        [SerializeField] private GameObject _savePanel;
        private SaveSlotPanel _slotPanel;

        /// <summary>设置界面里的多存档位面板（由装配层注入）。</summary>
        public SaveSlotPanel SlotPanel => _slotPanel;
        [SerializeField] private Text _titleText;
        [SerializeField] private Text _versionText;
        [SerializeField] private Text _subtitleText;
        [SerializeField] private Button[] _levelButtons;
        [SerializeField] private Text[] _levelLabels;
        private Text[] _levelStars;

        /// <summary>玩家点击「开始」时触发（使用当前选中的关卡）。</summary>
        public System.Action OnStartRequested, OnTrialRequested;
        public System.Action<DefenseMode> OnDefenseRequested;
        StartScreenRefs menu;
        public void SetDefenseRecords(int best,bool won)
        {
            if(menu.EndlessRecord)menu.EndlessRecord.text=$"最佳  {best} 波";
            if(menu.ChallengeRecord)menu.ChallengeRecord.text=won?"已攻克":"未攻克";
        }
        void EnableModes(bool enabled)
        {
            if(menu.EndlessButton)menu.EndlessButton.interactable=enabled;
            if(menu.ChallengeButton)menu.ChallengeButton.interactable=enabled;
        }

        /// <summary>玩家选择关卡时触发，参数为关卡序号（0 起）。</summary>
        public System.Action<int> OnLevelRequested;

        private int _selectedLevel;

        /// <summary>当前选中的关卡序号。</summary>
        public int SelectedLevel => _selectedLevel;

        public void Bind(StartScreenRefs refs)
        {
            if (refs == null) return;

            menu=refs;
            if(refs.EndlessButton)refs.EndlessButton.onClick.AddListener(()=>OnDefenseRequested?.Invoke(DefenseMode.Endless));
            if(refs.ChallengeButton)refs.ChallengeButton.onClick.AddListener(()=>OnDefenseRequested?.Invoke(DefenseMode.Challenge));
            _startButton = refs.StartButton;
            _trialButton=refs.TrialButton;
            if (_trialButton != null) _trialButton.onClick.AddListener(()=>OnTrialRequested?.Invoke());
            _helpButton = refs.HelpButton;
            _helpPanel = refs.HelpPanel;
            _helpCloseButton = refs.HelpCloseButton;
            _settingsButton = refs.SettingsButton;
            _settingsPanel = refs.SettingsPanel;
            _settingsCloseButton = refs.SettingsCloseButton;
            _saveButton = refs.SaveButton;
            _savePanel = refs.SavePanel;
            _saveCloseButton = refs.SaveCloseButton;
            _slotPanel = refs.SlotPanel;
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
            if (_settingsButton != null) _settingsButton.onClick.AddListener(() => SetSettingsVisible(true));
            if (_settingsCloseButton != null) _settingsCloseButton.onClick.AddListener(() => SetSettingsVisible(false));
            if (_saveButton != null) _saveButton.onClick.AddListener(() => SetSaveVisible(true));
            if (_saveCloseButton != null) _saveCloseButton.onClick.AddListener(() => SetSaveVisible(false));

            if (_helpPanel != null) _helpPanel.SetActive(false);
            if (_settingsPanel != null) _settingsPanel.SetActive(false);
            if (_savePanel != null) _savePanel.SetActive(false);
            SelectLevel(_selectedLevel);

            // 第一次进入时直接展示操作与设置，之后由玩家主动打开。
            if (PlayerPrefs.GetInt(TutorialSeenKey, 0) == 0 && _helpPanel != null)
            {
                SetHelpVisible(true);
            }
        }

        private void Start()
        {
            if (_titleText != null) _titleText.text = "余烬守望";
            if (_versionText != null)
            {
                _versionText.text = $"V{Application.version}   /   余烬守望";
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
            int count = _levelButtons != null ? _levelButtons.Length : 0;
            _selectedLevel = count == 0 ? 0 : Mathf.Clamp(index, 0, count-1);
            if (count == 0) { OnLevelRequested?.Invoke(_selectedLevel); return; }
            if (_levelLabels != null)
            {
                for (int i = 0; i < _levelLabels.Length; i++)
                {
                    if (_levelLabels[i] == null) continue;
                    var selected=_levelButtons[i].transform.Find("Selected");
                    if(selected)selected.gameObject.SetActive(i==_selectedLevel);
                    _levelButtons[i].image.color = i == _selectedLevel ? Color.white : new Color(.9f,.87f,.95f,.96f);
                    _levelLabels[i].color = i == _selectedLevel
                        ? new Color32(255,250,239,255)
                        : new Color(0.78f, 0.80f, 0.86f);
                }
            }
            if (notify) OnLevelRequested?.Invoke(_selectedLevel);
        }

        void Update()
        {
            if (_settingsPanel != null && _settingsPanel.activeSelf)
            {
                if (Input.GetKeyDown(KeyCode.Escape)) SetSettingsVisible(false);
                return;
            }
            if (_savePanel != null && _savePanel.activeSelf)
            {
                if (Input.GetKeyDown(KeyCode.Escape)) SetSaveVisible(false);
                return;
            }
            if (_helpPanel != null && _helpPanel.activeSelf) { if(Input.GetKeyDown(KeyCode.Escape))HandleHelpToggle();return; }
            if(Input.GetKeyDown(KeyCode.Return)) HandleStart();
        }
        private void HandleStart()
        {
            OnStartRequested?.Invoke();
        }

        private void HandleHelpToggle()
        {
            if (_helpPanel == null) return;
            SetHelpVisible(!_helpPanel.activeSelf);
        }

        private void SetHelpVisible(bool visible)
        {
            EnableModes(!visible);
            if (_levelButtons != null) foreach(var b in _levelButtons) if (b) b.interactable=!visible;
            if (_trialButton) _trialButton.interactable=!visible;
            if (_startButton) _startButton.interactable=!visible;
            if (_helpButton) _helpButton.interactable=!visible;
            if (_saveButton) _saveButton.interactable=!visible;
            _helpPanel.SetActive(visible);
            // 关闭教学时直接关闭设置层，不能再调用“返回教学”的逻辑，避免面板被重新打开。
            if (!visible && _settingsPanel != null) _settingsPanel.SetActive(false);
            if (!visible && _savePanel != null) _savePanel.SetActive(false);
            if (!visible) {
                PlayerPrefs.SetInt(TutorialSeenKey, 1);
                PlayerPrefs.Save();
            }
        }

        private void SetSettingsVisible(bool visible)
        {
            if (_settingsPanel == null) return;
            _settingsPanel.SetActive(visible);
            if (visible && _slotPanel != null) _slotPanel.Refresh();
            if (visible && _helpPanel != null) _helpPanel.SetActive(false);
            if (visible && _savePanel != null) _savePanel.SetActive(false);
            else if (!visible && _helpPanel != null && gameObject.activeSelf) _helpPanel.SetActive(true);
        }

        private void SetSaveVisible(bool visible)
        {
            if (_savePanel == null) return;
            _savePanel.SetActive(visible);
            EnableModes(!visible);
            if (_levelButtons != null) foreach (var b in _levelButtons) if (b) b.interactable = !visible;
            if (_startButton) _startButton.interactable = !visible;
            if (_trialButton) _trialButton.interactable = !visible;
            if (_helpButton) _helpButton.interactable = !visible;
            if (_settingsButton) _settingsButton.interactable = !visible;
            if (visible && _slotPanel != null) _slotPanel.Refresh();
            if (visible && _helpPanel != null) _helpPanel.SetActive(false);
            if (visible && _settingsPanel != null) _settingsPanel.SetActive(false);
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
