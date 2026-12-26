using Game.Gameplay;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>
    /// 主菜单的多存档位管理：展示每个存档位的名称、进度与最近保存时间，
    /// 并把玩家的「新建 / 切换 / 覆盖 / 删除」点击转交给引导层执行。
    /// 面板自身不改任何存档数据，也不会自动切换存档——切换只发生在玩家点击「切换」之后。
    /// </summary>
    // @trace SAVE-001, SAVE-002, SAVE-003, SAVE-004
    public sealed class SaveSlotPanel : MonoBehaviour
    {
        [System.Serializable]
        public sealed class Row
        {
            public GameObject Root;
            public GameObject Badge;
            public Image Frame,Emblem;
            public Sprite Normal,Current,Empty;
            public Text Name;
            public Text Info;
            public Button Switch;
            public Button Overwrite;
            public Button Delete;
            public Text SwitchLabel;
            public Text OverwriteLabel;
            public Text DeleteLabel;
        }

        [System.Serializable]
        public sealed class Refs
        {
            public Row[] Rows;
            public InputField NameInput;
            public Button CreateButton;
            public Text Status;
        }

        const string SwitchAction = "switch";
        const string OverwriteAction = "overwrite";
        const string DeleteAction = "delete";
        const float ConfirmWindow = 3f;

        /// <summary>玩家点击「新建存档」，参数为输入框里的名称。</summary>
        public System.Action<string> CreateRequested;
        /// <summary>玩家点击「切换」，参数为存档位序号（1 起）。</summary>
        public System.Action<int> SwitchRequested;
        /// <summary>玩家二次确认「覆盖」，参数为存档位序号。</summary>
        public System.Action<int> OverwriteRequested;
        /// <summary>玩家二次确认「删除」，参数为存档位序号。</summary>
        public System.Action<int> DeleteRequested;

        private Refs _refs;
        private string _pendingAction;
        private int _pendingSlot;
        private float _pendingUntil;

        public void Bind(Refs refs)
        {
            _refs = refs;
            if (_refs == null) return;

            if (_refs.Rows != null)
            {
                for (int i = 0; i < _refs.Rows.Length; i++)
                {
                    int number = i + 1;
                    var row = _refs.Rows[i];
                    if (row == null) continue;
                    if (row.Switch != null) row.Switch.onClick.AddListener(() => Request(SwitchAction, number, false));
                    if (row.Overwrite != null) row.Overwrite.onClick.AddListener(() => Request(OverwriteAction, number, true));
                    if (row.Delete != null) row.Delete.onClick.AddListener(() => Request(DeleteAction, number, true));
                }
            }

            if (_refs.CreateButton != null)
                _refs.CreateButton.onClick.AddListener(() =>
                {
                    ClearPending();
                    CreateRequested?.Invoke(_refs.NameInput != null ? _refs.NameInput.text : "");
                });

            Refresh();
        }

        private void OnEnable()
        {
            Refresh();
        }

        private void Update()
        {
            if (_pendingAction != null && Time.realtimeSinceStartup > _pendingUntil)
            {
                ClearPending();
                Refresh();
            }
        }

        /// <summary>按当前存档位索引重画所有行。</summary>
        public void Refresh()
        {
            if (_refs == null || _refs.Rows == null) return;
            SaveSlots.Ensure();

            for (int i = 0; i < _refs.Rows.Length; i++)
            {
                var row = _refs.Rows[i];
                if (row == null || row.Root == null) continue;

                int number = i + 1;
                var slot = SaveSlots.Get(number);
                bool occupied = slot != null && slot.occupied;
                bool active = occupied && SaveSlots.IsActive(number);

                if(row.Frame)row.Frame.sprite=active?row.Current:occupied?row.Normal:row.Empty;
                if(row.Emblem)row.Emblem.color=occupied?Color.white:new Color(.65f,.69f,.8f,.67f);
                if (row.Badge != null) row.Badge.SetActive(active);

                if (occupied)
                {
                    if (row.Name != null) row.Name.text = slot.name;
                    if (row.Info != null) row.Info.text = Describe(slot);
                }
                else
                {
                    if (row.Name != null) row.Name.text = "（空存档位）";
                    if (row.Info != null) row.Info.text = "空 · 在下方填写名称后点「新建存档」";
                }

                if (row.Switch != null)
                {
                    row.Switch.gameObject.SetActive(occupied && !active);
                    row.Switch.interactable = occupied && !active;
                }
                if (row.Overwrite != null) row.Overwrite.gameObject.SetActive(occupied);
                if (row.Delete != null)
                {
                    row.Delete.gameObject.SetActive(occupied);
                    row.Delete.interactable = occupied && !active;
                }

                if (row.SwitchLabel != null) row.SwitchLabel.text = active ? "当前" : "切换";
                if (row.OverwriteLabel != null)
                    row.OverwriteLabel.text = IsPending(OverwriteAction, number) ? "确认覆盖" : "覆盖";
                if (row.DeleteLabel != null)
                    row.DeleteLabel.text = IsPending(DeleteAction, number) ? "确认删除" : "删除";
            }
        }

        /// <summary>在面板底部给玩家一句结果反馈。</summary>
        public void Report(string message, bool ok = true)
        {
            if (_refs == null || _refs.Status == null) return;
            _refs.Status.text = message ?? "";
            _refs.Status.color = ok ? new Color32(180, 212, 255, 255) : new Color32(255, 138, 120, 255);
        }

        private static string Describe(SaveSlots.Slot slot)
        {
            var summary = HeroProgress.Peek(slot.key);
            if (!summary.Exists) return "新存档 · 尚未保存";
            return $"等级 {summary.Level} · 经验 {summary.XP} · 通关 {summary.Cleared} 关 · ★{summary.Stars}"
                 + $"    最近保存 {SaveSlots.FormatTime(slot.savedAtTicks)}";
        }

        private bool IsPending(string action, int number) =>
            _pendingAction == action && _pendingSlot == number;

        private void Request(string action, int number, bool needsConfirm)
        {
            if (needsConfirm)
            {
                if (IsPending(action, number) && Time.realtimeSinceStartup <= _pendingUntil)
                {
                    ClearPending();
                    Dispatch(action, number);
                    return;
                }
                _pendingAction = action;
                _pendingSlot = number;
                _pendingUntil = Time.realtimeSinceStartup + ConfirmWindow;
                Refresh();
                return;
            }

            ClearPending();
            Dispatch(action, number);
        }

        private void Dispatch(string action, int number)
        {
            switch (action)
            {
                case SwitchAction: SwitchRequested?.Invoke(number); break;
                case OverwriteAction: OverwriteRequested?.Invoke(number); break;
                case DeleteAction: DeleteRequested?.Invoke(number); break;
            }
        }

        private void ClearPending()
        {
            _pendingAction = null;
            _pendingSlot = 0;
        }
    }
}
