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
    public sealed class HudController : MonoBehaviour
    {
        /// <summary>HUD 视图引用集合：引导层创建控件后一次性注入。</summary>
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
            public Button[] Spells=new Button[HeroProgress.Count];
            public Text[] Captions=new Text[HeroProgress.Count];
            public Image[] Bars=new Image[HeroProgress.Count];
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
            if (_goldText != null) _goldText.text = $"金币 {GameEconomy.Gold}";
            if (_crystalText != null) _crystalText.text = $"晶石 {GameEconomy.Crystals}";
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
            if (_goldText != null) _goldText.text = $"金币 {GameEconomy.Gold}";
        }

        private void OnCrystalChanged(int delta)
        {
            if (_crystalText != null) _crystalText.text = $"晶石 {GameEconomy.Crystals}";
        }

        private void OnBaseHealthChanged(int current)
        {
            if (_baseHealthFill != null) _baseHealthFill.fillAmount = GameEconomy.BaseMaxHealth <= 0
                ? 0f : Mathf.Clamp01((float)current / GameEconomy.BaseMaxHealth);
            if (_baseHealthText != null) _baseHealthText.text = $"基地 {current} / {GameEconomy.BaseMaxHealth}";
        }

        private void OnWaveStarted(int levelIndex, int waveIndex)
        {
            if (_waveText != null) _waveText.text = $"波次 {waveIndex + 1} / {GameEconomy.WaveCount}";
            if (_waveProgressFill != null)
            {
                _waveProgressFill.fillAmount = GameEconomy.WaveCount <= 0
                    ? 0f : (float)(waveIndex + 1) / GameEconomy.WaveCount;
            }
        }

        private void OnWavePreview(string previewText)
        {
            if (_previewText != null) _previewText.text = previewText;
        }

        string lastMove,lastCue;
        bool challenge;
        Color baseColor;
        bool colorCached;
        Text bookCaption,viewHelp;
        EnemyActor seen;
        int lastHp=-1,lastParries=-1,lastCounters=-1;
        static readonly Color Warm = new Color32(255,198,103,255);
        static readonly Color Flame = new Color32(255,105,67,255);
        static readonly Color Aqua = new Color32(100,246,227,255);

        public void ShowChallenge(HeroController player)
        {
            challenge=player && player.Progress.InTrial;
            if(!colorCached){baseColor=_baseHealthFill.color;colorCached=true;}
            _baseHealthFill.color=baseColor;
            seen=null;lastCue=null;
            lastHp=lastParries=lastCounters=-1;
            bar.TrialStats.gameObject.SetActive(challenge);
            _goldText.gameObject.SetActive(!challenge);
            _crystalText.gameObject.SetActive(!challenge);
            if(!bookCaption)bookCaption=bar.Book.GetComponentInChildren<Text>(true);
            bookCaption.text=challenge?"试炼   Lv.5":"K   技能库";
            if(!viewHelp)viewHelp=transform.Find("ActionView/CameraControls")?.GetComponent<Text>();
            if(viewHelp)viewHelp.text=challenge?"滚轮  远近      Esc  暂停或退出":"滚轮  远近      V  俯视建塔      Esc  暂停";
            bar.CastMeter.transform.parent.parent.gameObject.SetActive(false);
            _waveText.color=_waveProgressFill.color=Warm;
            _previewText.color=Color.white;
            lastXP=-1;
            nextInfo=0;
        }

        EnemyActor FocusBoss(HeroController hero)
        {
            EnemyActor best=null;
            float score=float.MaxValue;
            var list=EnemyRegistry.Active;
            for(int i=0;i<list.Count;i++)
            {
                var e=list[i];
                if(!e || e.IsDead || e.Boss==null)continue;
                float d=Vector3.Distance(e.transform.position,hero.transform.position);
                if(!challenge && d>12 && e!=hero.LockedTarget)continue;
                // 双首领时优先显示即将打中玩家的招式。
                if(e.Boss.Winding && e.Boss.Threatens(hero.transform.position)) d=-100-e.Boss.Progress;
                else if(e==hero.LockedTarget)d-=20;
                if(d<score){best=e;score=d;}
            }
            return best;
        }

        bool DrawBoss(HeroController hero, WaveManager waves)
        {
            var enemy=FocusBoss(hero);
            if(!enemy)
            {
                if(lastHp!=-1)
                {
                    _waveText.color=_waveProgressFill.color=Warm;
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
                _waveText.text=$"余烬领主   /   {(enemy.HealthRatio<=.5f?"狂怒":"守势")}     {lastHp} / {enemy.Config.MaxHealth}";
                _waveText.color=enemy.HealthRatio<=.5f?Flame:Warm;
                _waveProgressFill.color=Flame;
                _waveProgressFill.fillAmount=enemy.HealthRatio;
            }
            var strip=bar.CastMeter.transform.parent.parent.gameObject;
            if(strip.activeSelf!=boss.Winding)strip.SetActive(boss.Winding);
            if(boss.Winding)
            {
                bool danger=boss.Threatens(hero.transform.position);
                var shade=!danger?Aqua:boss.GoldWindow?Warm:Flame;
                _previewText.color=bar.CastMeter.color=shade;
                bar.CastMeter.fillAmount=boss.Progress;
                string cue=!danger?"已避开":hero.PerfectWindow?"保持举盾":hero.Guarding?"举盾减伤中":boss.GoldWindow && hero.GuardCharge>=1?"现在按右键":"出圈或等金光格挡";
                if (lastCue!=cue || lastMove!=boss.Title)
                {
                    lastMove=boss.Title;lastCue=cue;
                    _previewText.text=lastMove+"    /    "+lastCue;
                }
            }
            else
            {
                lastCue=null;
                _previewText.color=boss.Exposed?Aqua:Color.white;
                _previewText.text=boss.Exposed?"破绽    /    趁机进攻":challenge?"首领试炼    /    金光亮起时按右键":"首领波    /    留意地面预警";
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
        private readonly int[] lastSeconds={-1,-1,-1,-1};
        private float nextInfo;
        private SpikeLine traps;
        private void Update()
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
                    bool counter=h.CounterReady;
                    _baseHealthFill.fillAmount=counter?h.CounterFraction:h.GuardCharge;
                    _baseHealthFill.color=counter || h.PerfectWindow ? new Color32(187,108,26,255) : baseColor;
                    _baseHealthText.text=counter ? (h.Guarding?"松开右键，再按左键":"左键反击") :
                        h.PerfectWindow ? "完美格挡判定中" : h.Guarding ? "举盾中  ·  松开可再格挡" :
                        h.GuardCharge<1 ? "格挡恢复中" : "完美格挡就绪";
                }
                if(!traps)traps=w.transform.parent.GetComponent<SpikeLine>();
                if(Time.unscaledTime>=nextInfo)
                {
                nextInfo=Time.unscaledTime+.1f;
                if(!fightingBoss)
                {
                    if(w.Preparation>0)_waveText.text=$"布防  {Mathf.CeilToInt(w.Preparation)} 秒    G 提前开波  +{Mathf.Min(20,Mathf.CeilToInt(w.Preparation*2))}";
                    else if(w.WaveActive)
                    {
                        int alive=w.AliveEnemyCount, pending=w.PendingEnemyCount;
                        _previewText.text=pending>0
                            ? (alive==0 ? $"敌军增援中   /   还有 {pending} 名" : $"场上 {alive}   /   待入场 {pending}")
                            : (alive==1 ? "最后一名敌人" : alive==0 ? "本波已清空" : $"场上敌人   {alive}");
                    }
                    else _previewText.text="防线稳固";
                }
                status.text=h.IsDead?"灵体移动中    /    无法攻击":$"空格  {h.DashText}     R  {(traps ? traps.Status : "地刺")}     {(challenge?"Esc  暂停":"V  视角")}";
                }
                UpdateArts(h);
            }
            var build=GameEconomy.Build;
            if(build){
                var choice=build.ChosenTower;
                Tint(_buildArrowButton,choice && choice.TowerId=="arrow");
                Tint(_buildCannonButton,choice && choice.TowerId=="cannon");
                Tint(_buildFrostButton,choice && choice.TowerId=="frost");
                if(build.SelectedSlot && !build.SelectedSlot.HasTower)GameEconomy.SelectedTowerCost=-1;
            }
            UpdateUpgradeButtons();
        }

        void Tint(Button button,bool selected){
            button.image.color=selected?new Color32(175,86,32,255):new Color32(31,77,85,255);
        }

        void UpdateArts(HeroController h)
        {
            var p=h.Progress;
            if(lastXP!=p.XP || lastLevel!=p.Level)
            {
                lastXP=p.XP;
                lastLevel=p.Level;
                bar.XP.text=challenge?"全技能  Lv.2":$"Lv.{p.Level}   {p.XP} 经验";
            }
            bar.Guard.text=h.CounterReady?(h.Guarding?"松开右键":"左键  反击"):h.Guarding?"举盾中  ·  减伤 80%":"按住右键  格挡";
            bar.Guard.color=h.Guarding?new Color(1,.79f,.35f):new Color(.45f,.92f,.86f);
            bar.State.text=!Application.isFocused?"点击游戏画面恢复键盘操作":
                h.AtBoundary?"已到地图边缘，请向内移动":
                h.IsDead?$"灵体   /   WASD 移动     {h.ReviveIn} 秒后复活":
                h.Protected?"复活保护中":Time.time<h.NoticeUntil?h.Notice:
                h.AtMeleeLimit?"已贴身   A / D 绕行   S 后退   空格穿身":"";
            bar.Reward.text=Time.time<p.RewardUntil?$"+ {p.RecentReward} 经验":"";
            for(int i=0;i<HeroProgress.Count;i++)
            {
                bool locked=p.Rank(i)==0;
                float cd=h.Cooldown(i);
                bar.Spells[i].image.color=locked?new Color32(44,54,65,255):new Color32(31,77,85,255);
                bar.Captions[i].color=locked?new Color(.68f,.72f,.77f):Color.white;
                int seconds=Mathf.CeilToInt(cd);
                if(lastSeconds[i]!=seconds)
                {
                    lastSeconds[i]=seconds;
                    string name=seconds>0?seconds+" 秒":HeroProgress.Names[i];
                    bar.Captions[i].text=HeroProgress.Keys[i]+"  "+name;
                }
                bar.Bars[i].fillAmount=locked?0:1-cd/HeroProgress.Stats(h.Config,i,p.Rank(i)).Cooldown;
            }
        }

        private void UpdateUpgradeButtons()
        {
            if (_upgradeButtonText != null)
            {
                _upgradeButtonText.text = GameEconomy.SelectedTowerCost >= 0
                    ? (GameEconomy.SelectedTowerCost == 0 ? "免费升级" : $"升级塔 ({GameEconomy.SelectedTowerCost} 金币)")
                    : "升级塔";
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