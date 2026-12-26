using Game.Gameplay;
using Game.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>
    /// HUD：英雄血条、双资源、技能按钮与冷却环、建造面板、波次进度与预告。
    /// 全部基于 Canvas + RectTransform + EventSystem（指导书 UI 模块硬性要求）。
    /// 视图引用由引导层在运行时装配（见 <see cref="HudRefs"/>），不依赖资产手拖。
    /// </summary>
    // @trace UI-002, UI-003
    [DefaultExecutionOrder(40)] // 在战斗镜头构图后定位目标，先于头顶血条更新。
    public sealed class HudController : MonoBehaviour
    {
        [System.Serializable]
        public sealed class ObjectiveTag
        {
            public RectTransform Root;
            public Text Label;
            public Image Health;
        }

        /// <summary>HUD 视图引用集合：引导层创建控件后一次性注入。</summary>
        [System.Serializable]
        public sealed class HudRefs
        {
            public Image HeroHealthFill;
            public Text HeroHealthText;
            public Image BaseHealthFill;
            public Text BaseHealthText;
            public Text GoldText;
            public Text CrystalText;
            public Text WaveText;
            public Text PreviewText;
            public Image WaveProgressFill;
            public Button Book;
            public Text XP,Guard,Reward,State,TrialStats;
            public Image CastMeter;
            public GameObject MeleePanel;
            public Text MeleeText;
            public Image MeleeIcon, MeleeTimer;
            public Image[] MeleeSteps = new Image[3];
            public ObjectiveTag[] Objectives = new ObjectiveTag[2];
            public Image GoldIcon,CrystalIcon,GateIcon,GuardIcon,ResourceDivider;
            public Image[] ArtIcons=new Image[HeroProgress.Count];
            public Text[] ArtKeys=new Text[HeroProgress.Count];
            public Button[] Spells=new Button[HeroProgress.Count];
            public Text[] Captions=new Text[HeroProgress.Count];
            public Image[] Bars=new Image[HeroProgress.Count];
            public Image[] ChoiceLines=new Image[3];
            public Button BuildArrowButton;
            public Button BuildCannonButton;
            public Button BuildFrostButton;
            public Button UpgradeButton;
            public Text UpgradeButtonText;
            public Text InteractionHint;
        }

        [Header("英雄血条")]
        [SerializeField] private Image _heroHealthFill;
        [SerializeField] private Text _heroHealthText;

        [Header("基地血量")]
        [SerializeField] private Image _baseHealthFill;
        [SerializeField] private Text _baseHealthText;

        [Header("资源")]
        [SerializeField] private Text _goldText;
        [SerializeField] private Text _crystalText;

        [Header("波次")]
        [SerializeField] private Text _waveText;
        [SerializeField] private Text _previewText;
        [SerializeField] private Image _waveProgressFill;

        HudRefs bar;
        public Button BookButton=>bar.Book;
        [Header("建造面板")]
        [SerializeField] private Button _buildArrowButton;
        [SerializeField] private Button _buildCannonButton;
        [SerializeField] private Button _buildFrostButton;
        [SerializeField] private Button _upgradeButton;
        [SerializeField] private Text _upgradeButtonText;

        [Header("交互提示")]
        [SerializeField] private Text _interactionHint;

        /// <summary>注入视图引用。调用方为引导层的 UI 装配器。</summary>
        public void Bind(HudRefs refs)
        {
            if (refs == null) return;

            _heroHealthFill = refs.HeroHealthFill;
            _heroHealthText = refs.HeroHealthText;
            _baseHealthFill = refs.BaseHealthFill;
            _baseHealthText = refs.BaseHealthText;
            _goldText = refs.GoldText;
            _crystalText = refs.CrystalText;
            _waveText = refs.WaveText;
            _previewText = refs.PreviewText;
            _waveProgressFill = refs.WaveProgressFill;
            bar=refs;
            _buildArrowButton = refs.BuildArrowButton;
            _buildCannonButton = refs.BuildCannonButton;
            _buildFrostButton = refs.BuildFrostButton;
            _upgradeButton = refs.UpgradeButton;
            _upgradeButtonText = refs.UpgradeButtonText;
            _interactionHint = refs.InteractionHint;

            RefreshAll();
        }

        // 只读访问器：引导层据此挂接交互回调，避免反射或运行时查找
        public Button BuildArrowButton => _buildArrowButton;
        public Button BuildCannonButton => _buildCannonButton;
        public Button BuildFrostButton => _buildFrostButton;
        public Button UpgradeButton => _upgradeButton;

        public void RefreshAll()
        {
            ShowChallenge(null);
            if(GameEconomy.Hero)OnActorDamaged(ActorKind.Hero,GameEconomy.Hero.CurrentHealth,GameEconomy.Hero.MaxHealth);
            if (_goldText != null) _goldText.text = $"{GameEconomy.Gold}";
            if (_crystalText != null) _crystalText.text = $"{GameEconomy.Crystals}";
            if (_baseHealthFill != null) _baseHealthFill.fillAmount = GameEconomy.BaseMaxHealth <= 0 ? 0f : 1f;
            if (_baseHealthText != null)
            {
                _baseHealthText.text = $"基地 {GameEconomy.BaseMaxHealth} / {GameEconomy.BaseMaxHealth}";
            }
            if (_waveText != null) _waveText.text = $"波次 0 / {GameEconomy.WaveCount}";
            if (_waveProgressFill != null) _waveProgressFill.fillAmount = 0f;
            if (_previewText != null) _previewText.text = string.Empty;
            if (_interactionHint != null) _interactionHint.text = string.Empty;
        }

        private void OnEnable()
        {
            lastGold=-1;
            OnCrystalChanged(0);
            var hero=GameEconomy.Hero;
            if(hero && _heroHealthText)OnActorDamaged(ActorKind.Hero,hero.CurrentHealth,hero.MaxHealth);
            GameEvents.ActorDamaged += OnActorDamaged;
            GameEvents.GoldChanged += OnGoldChanged;
            GameEvents.CrystalTotalChanged += OnCrystalChanged;
            GameEvents.WaveStarted += OnWaveStarted;
            GameEvents.WavePreview += OnWavePreview;
            GameEvents.BaseHealthChanged += OnBaseHealthChanged;
        }

        private void OnDisable()
        {
            GameEvents.ActorDamaged -= OnActorDamaged;
            GameEvents.GoldChanged -= OnGoldChanged;
            GameEvents.CrystalTotalChanged -= OnCrystalChanged;
            GameEvents.WaveStarted -= OnWaveStarted;
            GameEvents.WavePreview -= OnWavePreview;
            GameEvents.BaseHealthChanged -= OnBaseHealthChanged;
        }

        private void OnActorDamaged(ActorKind kind, float current, float max)
        {
            if (kind != ActorKind.Hero) return;
            if (_heroHealthFill != null) _heroHealthFill.fillAmount = max <= 0f ? 0f : Mathf.Clamp01(current / max);
            if (_heroHealthText != null) _heroHealthText.text = $"英雄   {Mathf.CeilToInt(current)} / {Mathf.CeilToInt(max)}";
        }

        private void OnGoldChanged(int delta)
        {
            if (_goldText != null) _goldText.text = $"{GameEconomy.Gold}";
        }

        private void OnCrystalChanged(int delta)
        {
            if (_crystalText != null) _crystalText.text = $"{GameEconomy.Crystals}";
        }

        private void OnBaseHealthChanged(int current)
        {
            if (_baseHealthFill != null) _baseHealthFill.fillAmount = GameEconomy.BaseMaxHealth <= 0
                ? 0f : Mathf.Clamp01((float)current / GameEconomy.BaseMaxHealth);
            if (_baseHealthText != null) _baseHealthText.text = $"基地 {current} / {GameEconomy.BaseMaxHealth}";
        }

        private void OnWaveStarted(int levelIndex, int waveIndex)
        {
            var waves=GameEconomy.Waves;
            bool endless=waves && waves.Endless;
            int total=GameEconomy.WaveCount;
            int position=endless && total>0 ? waveIndex%total+1 : waveIndex+1;
            if (_waveText != null) _waveText.text = endless
                ? $"无尽  第 {waveIndex+1} 波    ·    {(position==total?"首领来袭":$"距首领 {total-position} 波")}"
                : $"{(waves && waves.Challenge?"挑战 · 一命":"波次")} {waveIndex+1} / {total}";
            if (_waveProgressFill != null)
            {
                _waveProgressFill.fillAmount = GameEconomy.WaveCount <= 0
                    ? 0f : (float)position / total;
            }
        }

        private void OnWavePreview(string previewText)
        {
            if (_previewText != null) _previewText.text = previewText;
            var waves=GameEconomy.Waves;
            if(waves && !string.IsNullOrEmpty(waves.CurrentNotice))
                SetInteractionHint(waves.CurrentNotice);
        }

        string lastMove,lastCue;
        bool challenge;
        Color baseColor;
        bool colorCached;
        Text bookCaption,viewHelp;
        EnemyActor seen;
        internal bool ShowsBoss(EnemyActor enemy) => seen == enemy;
        int lastHp=-1,lastParries=-1,lastCounters=-1;
        static readonly Color Warm = new Color32(255,198,103,255);
        static readonly Color Flame = new Color32(255,98,90,255);
        static readonly Color Aqua = new Color32(180,212,255,255);

        public void ShowChallenge(HeroController player)
        {
            challenge=player && player.Progress.InTrial;
            if(!colorCached){baseColor=_baseHealthFill.color;colorCached=true;}
            _baseHealthFill.color=baseColor;
            seen=null;lastCue=null;
            HideSpareObjectives(0);
            bar.MeleePanel.SetActive(false);
            lastHp=lastParries=lastCounters=-1;
            bar.TrialStats.gameObject.SetActive(challenge);
            bar.ResourceDivider.gameObject.SetActive(!challenge);
            bar.GoldIcon.gameObject.SetActive(!challenge);
            bar.CrystalIcon.gameObject.SetActive(!challenge);
            bar.GateIcon.gameObject.SetActive(!challenge);
            bar.GuardIcon.gameObject.SetActive(challenge);

            _goldText.gameObject.SetActive(!challenge);
            _crystalText.gameObject.SetActive(!challenge);
            if(!bookCaption)bookCaption=bar.Book.GetComponentInChildren<Text>(true);
            bookCaption.text=challenge?"试炼   Lv.5":"K   成长";
            if(!viewHelp)viewHelp=transform.Find("ActionView/CameraControls")?.GetComponent<Text>();
            if(viewHelp)viewHelp.text=challenge?"滚轮  远近      Esc  暂停或退出":"滚轮  远近      V  俯视建塔      Esc  暂停";
            bar.CastMeter.transform.parent.parent.gameObject.SetActive(false);
            _waveText.color=Color.white;
            _waveProgressFill.color=Aqua;
            _previewText.color=Color.white;
            lastXP=-1;
            for(int i=0;i<lastSeconds.Length;i++)lastSeconds[i]=-1;
            nextInfo=0;
        }

        Camera objectiveCamera;

        bool ShowObjective(EnemyActor enemy, int index)
        {
            if (index >= bar.Objectives.Length) return false;
            if (!objectiveCamera) objectiveCamera = Camera.main;
            if (!objectiveCamera) return false;
            var point = enemy.transform.position + Vector3.up * (enemy.Config.VisualScale.y * .96f);
            var uv = objectiveCamera.WorldToViewportPoint(point);
            if (uv.z <= 0 || uv.x < 0 || uv.x > 1 || uv.y < 0 || uv.y > 1) return false;

            var half = ((RectTransform)transform).rect.size * .5f;
            float ceiling = half.y - 180;
            var pos = new Vector2(Mathf.Clamp((uv.x * 2 - 1) * half.x, 46 - half.x, half.x - 46),
                Mathf.Clamp((uv.y * 2 - 1) * half.y + 48, 190 - half.y, ceiling));
            if (index > 0)
            {
                // 从侧面看两枚卵囊可能投影到同一位置，错开标签，保留两个独立的血量读数。
                var first = bar.Objectives[0].Root.anchoredPosition;
                if (Mathf.Abs(first.x - pos.x) < 82 && Mathf.Abs(first.y - pos.y) < 58)
                    pos.y = first.y + (first.y + 58 <= ceiling ? 58 : -58);
            }
            var tag = bar.Objectives[index];
            tag.Label.text = enemy.Config.EnemyId == Data.BossRoster.Egg ? "卵囊" : "祭柱";
            tag.Health.fillAmount = enemy.HealthRatio;
            tag.Root.anchoredPosition = pos;
            if (!tag.Root.gameObject.activeSelf) tag.Root.gameObject.SetActive(true);
            return true;
        }

        void HideSpareObjectives(int count)
        {
            for (int i = count; i < bar.Objectives.Length; i++)
            {
                var tag = bar.Objectives[i].Root.gameObject;
                if (tag.activeSelf) tag.SetActive(false);
            }
        }

        EnemyActor FocusBoss(HeroController hero)
        {
            EnemyActor best=null;
            int tags=0;
            float score=float.MaxValue;
            var list=EnemyRegistry.Active;
            for(int i=0;i<list.Count;i++)
            {
                var e=list[i];
                if(!e || e.IsDead)continue;
                if(e.IsObjective && ShowObjective(e,tags))tags++;
                if(e.Boss==null)continue;
                float d=Vector3.Distance(e.transform.position,hero.transform.position);
                if(!challenge && d>12 && e!=hero.LockedTarget)continue;
                // 双首领时优先显示即将打中玩家的招式。
                if (e.Boss.Casting) d = (e.Boss.Threatens(hero.transform.position) ? -100 : -66) - e.Boss.CastFraction;
                else if(e==hero.LockedTarget)d-=20;
                if(d<score){best=e;score=d;}
            }
            HideSpareObjectives(tags);
            return best;
        }

        bool DrawBoss(HeroController hero, WaveManager waves)
        {
            var enemy=FocusBoss(hero);
            if(!enemy)
            {
                if(lastHp!=-1)
                {
                    _waveText.color=Color.white;
                    _waveProgressFill.color=Aqua;
                    _previewText.color=Color.white;
                    OnWaveStarted(0,waves.CurrentWaveIndex);
                    _previewText.text="";
                    bar.CastMeter.transform.parent.parent.gameObject.SetActive(false);
                    seen=null;lastCue=null;lastHp=-1;nextInfo=0;
                }
                return false;
            }
            var boss=enemy.Boss;
            if(seen!=enemy || lastHp!=enemy.CurrentHealth)
            {
                lastHp=enemy.CurrentHealth;
                seen=enemy;
                _waveText.text=$"{boss.Name}   /   {boss.PhaseLabel}     {lastHp} / {enemy.MaxHealth}";
                _waveText.color=boss.Phase>1?Flame:Color.white;
                _waveProgressFill.color=Flame;
                _waveProgressFill.fillAmount=enemy.HealthRatio;
            }
            var strip=bar.CastMeter.transform.parent.parent.gameObject;
            bool showCast=boss.Casting && !hero.IsDead;
            if(strip.activeSelf!=showCast)strip.SetActive(showCast);
            if(hero.IsDead)
            {
                lastCue=null;
                _previewText.color=Color.white;
                _previewText.text="灵体移动中";
            }
            else if(boss.Casting)
            {
                bool danger=boss.Threatens(hero.transform.position);
                bool ready=hero.GuardCharge>=1;
                bool timely=boss.GoldWindow && (hero.PerfectWindow || ready && !hero.Guarding);
                var shade=boss.Objective!=null?Warm:!danger?Aqua:timely?Warm:Flame;
                _previewText.color=bar.CastMeter.color=shade;
                bar.CastMeter.fillAmount=boss.CastFraction;
                string cue=boss.Objective!=null?boss.Objective:!danger?"已避开":!boss.CanParry?boss.AvoidHint:
                    hero.PerfectWindow && boss.GoldWindow?"保持举盾":
                    !ready?(hero.Guarding?"举盾减伤中 · 完美格挡恢复中":"格挡恢复中 · 出圈或举盾减伤"):
                    hero.Guarding?(boss.GoldWindow?"松开并立即按右键":"松开右键 · 等金光再按"):
                    boss.GoldWindow?"现在按右键":"出圈或等金光格挡";
                if (lastCue!=cue || lastMove!=boss.Title)
                {
                    lastMove=boss.Title;lastCue=cue;
                    _previewText.text=lastMove+"    /    "+lastCue;
                }
            }
            else
            {
                lastCue=null;
                _previewText.color=hero.CounterReady?Warm:boss.Exposed?Aqua:Color.white;
                _previewText.text=hero.CounterReady?(hero.Guarding?"松开右键 · 左键反击":"左键反击"):
                    boss.CoreOpen?"炉心暴露    /    集火伤害 +30%":boss.ClutchBroken?"孵化中断    /    趁机进攻":
                    boss.RitualBroken?"祭柱破碎    /    趁机进攻":boss.LeapStopped?"飞扑被拦截    /    趁机进攻":
                    boss.Exposed?"破绽    /    趁机进攻":hero.Webbed?"蛛网减速    /    空格突进脱离":challenge?"首领试炼    /    金光亮起时按右键":"首领波    /    留意地面预警";
            }
            if(challenge && (lastParries!=hero.Parries || lastCounters!=hero.Counters))
            {
                lastParries=hero.Parries;lastCounters=hero.Counters;
                bar.TrialStats.text=$"完美格挡  {lastParries}     /     反击  {lastCounters}";
            }
            return true;
        }

        private Text status;
        private float hintUntil;
        private int lastGold=-1;
        private int lastXP=-1,lastLevel=-1;
        private const int DeadSlot=-3;
        private readonly int[] lastSeconds={-1,-1,-1,-1};
        private float nextInfo;
        private SpikeLine traps;
        // 在英雄和首领处理本帧输入及攻击后再读取格挡状态。
        private void LateUpdate()
        {
            if(Time.timeScale<=0)return;
            if(!status)status=transform.Find("ActionStatus").GetComponent<Text>();
            if(lastGold!=GameEconomy.Gold){lastGold=GameEconomy.Gold;OnGoldChanged(0);}
            if(Time.time>hintUntil && _interactionHint.text.Length>0)_interactionHint.text="";
            var w=GameEconomy.Waves;var h=GameEconomy.Hero;
            if(w && h){
                bool fightingBoss=DrawBoss(h,w);
                if(challenge)
                {
                    bool counter=!h.IsDead && h.CounterReady;
                    _baseHealthFill.fillAmount=h.IsDead?0:counter?h.CounterFraction:h.GuardCharge;
                    _baseHealthFill.color=!h.IsDead && (counter || h.PerfectWindow) ? Warm : baseColor;
                    _baseHealthText.text=h.IsDead?"阵亡·不可用":counter ? (h.Guarding?"松开右键，再按左键":"左键反击") :
                        h.PerfectWindow ? "完美格挡判定中" : h.GuardCharge<1 ? "格挡恢复中" :
                        h.Guarding ? "松开后可再次格挡" : "完美格挡就绪";
                }
                if(!traps)traps=w.transform.parent.GetComponent<SpikeLine>();
                if(Time.unscaledTime>=nextInfo)
                {
                nextInfo=Time.unscaledTime+.1f;
                if(!fightingBoss)
                {
                    if(w.Preparation>0)_waveText.text=$"{(w.Challenge?"一命挑战    ":w.Endless?"无尽    ":"")}布防  {Mathf.CeilToInt(w.Preparation)} 秒    G 提前开波  +{Mathf.Min(20,Mathf.CeilToInt(w.Preparation*2))}";
                    else if(w.WaveActive)
                    {
                        int alive=w.AliveEnemyCount, pending=w.PendingEnemyCount;
                        _previewText.text=pending>0
                            ? (alive==0 ? $"敌军增援中   /   还有 {pending} 名" : $"场上 {alive}   /   待入场 {pending}")
                            : (alive==1 ? "最后一名敌人" : alive==0 ? "本波已清空" : $"场上敌人   {alive}");
                    }
                    else _previewText.text="防线稳固";
                }
                status.text=h.IsDead?"灵体移动中    /    无法攻击":$"空格  {h.DashText}     R  {(traps ? traps.Status : "地刺")}{(h.ActionView?"":"     V  视角")}";
                }
                UpdateArts(h);
            }
            var build=GameEconomy.Build;
            if(build){
                var choice=build.ChosenTower;
                Tint(_buildArrowButton,0,choice && choice.TowerId=="arrow");
                Tint(_buildCannonButton,1,choice && choice.TowerId=="cannon");
                Tint(_buildFrostButton,2,choice && choice.TowerId=="frost");
                if(build.SelectedSlot && !build.SelectedSlot.HasTower)GameEconomy.SelectedTowerCost=-1;
            }
            UpdateUpgradeButtons();
        }

        void Tint(Button button,int index,bool selected){
            var line=bar.ChoiceLines[index];
            if(line.enabled==selected)return;
            line.enabled=selected;
            button.image.color=selected?new Color(1,.88f,.56f):new Color(.82f,.82f,.91f,.95f);
        }

        void UpdateMelee(HeroController h)
        {
            bool counter = h.CounterReady;
            bool recovering = h.AttackRecovery > 0;
            bool visible = counter || h.ComboRemaining > 0;
            if (bar.MeleePanel.activeSelf != visible) bar.MeleePanel.SetActive(visible);
            if (!visible) return;

            Color color = counter || h.StrikeStage == 4 ? Aqua : Warm;
            bar.MeleeIcon.color = bar.MeleeText.color = color;
            bar.MeleeText.text = counter ? (h.Guarding ? "松盾反击" : "反击就绪") :
                h.StrikeStage == 4 ? "破势反击" : h.StrikeStage == 3 ? "三段横扫" :
                h.Guarding ? "松盾续击" :
                h.StrikeStage == 2 ? (recovering ? "二段上挑" : "横扫就绪") :
                recovering ? "一段斩击" : "二段就绪";
            bar.MeleeTimer.color = color;
            bar.MeleeTimer.fillAmount = counter ? h.CounterFraction : recovering ? 1 - h.AttackRecovery :
                h.ComboRemaining;
            for (int i=0;i<bar.MeleeSteps.Length;i++)
            {
                var step = bar.MeleeSteps[i];
                step.color = counter || i < h.StrikeStage ? color : new Color32(88,79,70,255);
            }
        }

        void UpdateArts(HeroController h)
        {
            UpdateMelee(h);
            var p=h.Progress;
            if(lastXP!=p.XP || lastLevel!=p.Level)
            {
                lastXP=p.XP;
                lastLevel=p.Level;
                bar.XP.text=challenge?"全技能  Lv.2":$"Lv.{p.Level}   {p.XP} 经验";
            }
            bar.Guard.text=challenge?"":h.IsDead?"阵亡·不可用":
                h.CounterReady?(h.Guarding?"松开右键":"左键  反击"):h.Guarding?"举盾中  ·  减伤 80%":"右键  格挡";
            bar.Guard.color=h.IsDead?Color.gray:h.Guarding?new Color(1,.79f,.35f):new Color(.82f,.86f,.99f);
            bar.State.text=!Application.isFocused?"点击游戏画面恢复键盘操作":
                h.AtBoundary?"已到地图边缘，请向内移动":
                h.IsDead?$"灵体   /   WASD 移动     {h.ReviveIn} 秒后复活":
                h.Protected?"复活保护中":Time.time<h.NoticeUntil?h.Notice:
                h.AtMeleeLimit?"已贴身   A / D 绕行   S 后退   空格穿身":"";
            bar.Reward.text=Time.time<p.RewardUntil?$"+ {p.RecentReward} 经验":"";
            for(int i=0;i<HeroProgress.Count;i++)
            {
                if(h.IsDead)
                {
                    if(lastSeconds[i]==DeadSlot) continue;
                    lastSeconds[i]=DeadSlot;
                    bar.Spells[i].interactable=false;
                    bar.ArtKeys[i].text="";
                    bar.ArtIcons[i].color=bar.Captions[i].color=new Color32(155,155,155,255);
                    bar.Captions[i].text="禁用";
                    bar.Captions[i].fontStyle=FontStyle.Normal;
                    bar.Bars[i].enabled=false;
                    bar.Bars[i].fillAmount=0;
                    continue;
                }
                bool locked=p.Rank(i)==0;
                float cd=h.Cooldown(i);
                bar.Spells[i].image.color=locked?new Color(.53f,.53f,.65f,.85f):Color.white;
                bar.Captions[i].color=locked?new Color(.68f,.72f,.77f):Color.white;
                int seconds=Mathf.CeilToInt(cd);
                int state=locked?-2:seconds;
                if(lastSeconds[i]!=state)
                {
                    lastSeconds[i]=state;
                    bar.Spells[i].interactable=true;
                    bar.Captions[i].text=seconds>0?seconds+" 秒":HeroProgress.Names[i];
                    bar.ArtIcons[i].color=locked?new Color32(135,152,153,255):Color.white;
                    bar.ArtKeys[i].text=locked?"未学":HeroProgress.Keys[i].ToString();
                    bar.ArtKeys[i].fontSize=locked?17:23;
                    bar.Bars[i].enabled=!locked && seconds>0;
                    if(!locked && seconds>0)bar.ArtIcons[i].color=new Color(.55f,.55f,.55f);
                    bar.Captions[i].fontStyle=seconds>0?FontStyle.Bold:FontStyle.Normal;
                }
                bar.Bars[i].fillAmount=locked?0:1-cd/h.SkillStats(i,p.Rank(i)).Cooldown;
            }
        }

        private void UpdateUpgradeButtons()
        {
            if (_upgradeButtonText != null)
            {
                bool selected=GameEconomy.SelectedTowerCost>=0;
                if(_upgradeButton && _upgradeButton.gameObject.activeSelf!=selected)
                    _upgradeButton.gameObject.SetActive(selected);
                _upgradeButtonText.text = GameEconomy.SelectedTowerCost >= 0
                    ? (GameEconomy.SelectedTowerCost == 0 ? "U  升级塔\n免费" : $"U  升级塔\n{GameEconomy.SelectedTowerCost} 金币")
                    : "U  升级塔";
                if (_upgradeButton != null)
                {
                    _upgradeButton.interactable = GameEconomy.SelectedTowerCost >= 0 && GameEconomy.Gold >= GameEconomy.SelectedTowerCost;
                }
            }
        }

        public void SetInteractionHint(string hint)
        {
            hintUntil=Time.time+2.5f;
            if (_interactionHint != null) _interactionHint.text = hint ?? string.Empty;
        }
    }
}
