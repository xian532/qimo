using Game.Art;
using Game.Core;
using Game.Data;
using UnityEngine;

namespace Game.Gameplay
{
    /// <summary>
    /// 英雄控制器：WASD 移动、平滑转向、受击击退、鼠标左键普攻、右键格挡、战技、血量与复活。
    /// 输入使用旧输入接口（Input），全工程不混用 Input System。
    /// </summary>
    // @trace MECH-001, MECH-002, MECH-003, MECH-004, MECH-005, MECH-006
    public sealed class HeroController : MonoBehaviour
    {
        [SerializeField] private HeroConfig _config;
        internal readonly RunCombat Combat=new RunCombat();
        public RunBoons Boons=>Combat.Boons;
        public void ShowcaseBoon(int id)
        {
            if((uint)id>=RunBoons.Count || Boons.Rank(id)==0)return;
            RogueEffect.Play((BoonId)id,Boons.Rank(id),transform.position,owner:transform);
            for(int bit=1;bit<=(int)Fusion.StormGuard;bit<<=1)
                if((Boons.Discovered & (Fusion)bit)!=0)RogueEffect.Fuse((Fusion)bit,transform.position,transform);
        }
        public int RunHits(int id)=>Combat.Hits(id);
        public void ResetRunCombat()=>Combat.Reset();

        private readonly StateMachine<HeroState> _stateMachine =
            new StateMachine<HeroState>(HeroState.Idle, HeroState.Dead);

        private Vector3 _knockbackVelocity;
        private float _attackCooldown;
        readonly float[] cooldowns=new float[HeroProgress.Count];
        readonly System.Collections.Generic.List<EnemyActor> victims=new System.Collections.Generic.List<EnemyActor>();
        Transform spirit, knight;
        DawnGuard armor;
        HeroEffects effects;
        internal void Earn(string enemyId,Vector3 at)
        {
            if(Progress.InTrial)return;
            Progress.Reward(enemyId);
            effects?.Collect(at,enemyId=="boss");
        }
        float protectedUntil;
        internal BossDuel WebSource { get; set; }
        public bool Webbed => !IsDead && WebSource != null && WebSource.InWeb(transform.position);
        public bool Protected => Time.time < protectedUntil;
        EnemyActor lockedTarget;
        public EnemyActor LockedTarget
        {
            get => lockedTarget;
            set
            {
                if (ReferenceEquals(lockedTarget, value)) return;
                ResetApproach();
                queuedTarget = null;
                lockedTarget = value;
            }
        }

        public void ResetApproach()
        {
            dashThrough = false;
            AtMeleeLimit = false;
        }
        public bool ActionView { get; set; }
        int ignoreClicksUntil = -1;
        bool suppressAttack, suppressGuard;
        bool MouseReady => Application.isFocused && Time.frameCount > ignoreClicksUntil &&
            (!ActionView || Cursor.lockState == CursorLockMode.Locked);

        public void ConsumeTowerClick()
        {
            suppressAttack = true;
            queuedTarget = null;
        }

        public void DiscardHeldButtons()
        {
            queuedTarget = null;
            suppressAttack = Input.GetMouseButton(0);
            suppressGuard = Input.GetMouseButton(1);
        }

        bool TargetInReach(float reach) => LockedTarget && LockedTarget.isActiveAndEnabled &&
            !LockedTarget.IsDead && (LockedTarget.transform.position - transform.position).sqrMagnitude <= reach * reach;

        public bool Guarding => !IsDead && dash<=0 && ((MouseReady && !suppressGuard && Input.GetMouseButton(1)) || SimulatedGuardHeld);
        public const float ParryWindow=.24f;
        float parryUntil, nextParry, counterUntil;
        bool lastGuard;
        const float CounterDuration=1.6f, GuardRearm=.52f;
        public bool CounterReady => Time.time < counterUntil;
        public float CounterFraction => Mathf.Clamp01((counterUntil-Time.time)/CounterDuration);
        public float GuardCharge => Mathf.Clamp01(1-(nextParry-Time.time)/GuardRearm);
        public bool PerfectWindow => Guarding && Time.time<parryUntil;
        public int Parries {get;private set;}
        public int Counters {get;private set;}
        public int DamageTaken {get;private set;}
        public static bool SimulatedGuardHeld;

        // 同一帧内即便敌人先更新，也能识别按下右键的瞬间。
        void ReadGuard()
        {
            bool held=Guarding;
            if (held && !lastGuard && Time.time>=nextParry &&
                (SimulatedGuardHeld || Input.GetMouseButtonDown(1)))
            {
                parryUntil=Time.time+ParryWindow+Combat.Proc(BoonId.Timing,transform.position);
                nextParry=Time.time+GuardRearm;
            }
            if (!held) parryUntil=0;
            lastGuard=held;
        }

        public void StartTrial()
        {
            Progress.Save();
            ResetRunCombat();
            Progress=HeroProgress.Trial();
            CurrentHealth=MaxHealth;
            GameEvents.RaiseActorDamaged(ActorKind.Hero,CurrentHealth,MaxHealth);
        }
        public HeroProgress Progress { get; private set; }
        public int NovaLevel => Progress.Rank(0);
        public float Cooldown(int slot) => cooldowns[slot];
        public float AttackPower => _config.AttackDamage+(Progress.Level-1)*HeroProgress.AttackStep+Progress.GearBonus(0);
        public int CounterDamage => Mathf.RoundToInt(AttackPower*3.5f)+Progress.GearBonus(2)+(int)Boons.Value(BoonId.Counter);
        private float _lastDamageTime;
        private float _respawnRemaining;
        private Vector3 _moveDirection;
        private CapsuleCollider _heroCollider;
        public Vector3 TravelVelocity { get; private set; }
        private float _moveLogTimer;
        float dash, dashCd, regen, lastStrike;
        int combo;
        public int StrikeStage {get; private set;}
        Vector3 dashDir;
        bool dashThrough;
        public int ReviveIn=>Mathf.CeilToInt(_respawnRemaining);
        public string DashText=>dashCd>0?$"突进 {Mathf.CeilToInt(dashCd)}s":"突进";
        public bool TryDash(){
            if(IsDead || dashCd>0 || Time.timeScale==0 || !enabled)return false;
            dashDir=_moveDirection.sqrMagnitude>.01f?_moveDirection.normalized:transform.forward;
            dashThrough=ActionView && TargetInReach(18f) &&
                Vector3.Dot(dashDir,(LockedTarget.transform.position-transform.position).normalized)>.8f;
            queuedTarget = null;
            dash=.19f;dashCd=3.2f-Combat.Proc(BoonId.QuickDash,transform.position);_knockbackVelocity=Vector3.zero;
            Combat.OnDash(transform.position);
            GameEvents.RaiseHeroPulse(HeroPulse.Dash,transform,transform.position,0);
            return true;
        }
        // 只暂存一次新按下的攻击，长按仍按原间隔出刀。池对象复用不能继承上一条命的输入。
        const float AttackBuffer = .15f, ComboWindow = 1.5f, CounterRecovery = .28f;
        EnemyActor queuedTarget;
        uint queuedLife;
        float queuedUntil;
        bool queuedCounter, lastSimulatedAttack;
        float SwingInterval => _config.AttackInterval/(1+Boons.Value(BoonId.QuickBlade)*.01f);
        internal float RecoveryDuration => StrikeStage == 4 ? CounterRecovery : SwingInterval;
        public float AttackRecovery => Mathf.Clamp01(_attackCooldown / RecoveryDuration);
        public float ComboRemaining
        {
            get
            {
                if (IsDead || StrikeStage == 0) return 0;
                // 前两刀显示续击窗口，收招后只短暂保留命中提示。
                float duration = StrikeStage <= 2 ? ComboWindow - RecoveryDuration : .24f;
                return Mathf.Clamp01(1 - (Time.time - lastStrike - RecoveryDuration) / Mathf.Max(.01f, duration));
            }
        }

        /// <summary>自检钩子：非零时替代键盘输入，仅 -ew-movetest 使用，正常对局恒为零向量。</summary>
        public static Vector2 SimulatedInput;

        /// <summary>自检钩子：为 true 时等效于「按住鼠标左键」，供自动回归/演示录制使用，正常对局恒为 false。</summary>
        public static bool SimulatedAttackHeld;

        public HeroConfig Config => _config;
        public HeroState State => _stateMachine.Current;
        public int CurrentHealth { get; private set; }
        public int MaxHealth => _config != null ? _config.MaxHealth+((Progress?.Level??1)-1)*HeroProgress.HealthStep+(Progress?.GearBonus(1)??0) : 1;

        public bool TryForge(int slot)
        {
            int before=MaxHealth;
            if(!Progress.Forge(slot))return false;
            if(MaxHealth!=before)
            {
                if(!IsDead)CurrentHealth+=MaxHealth-before;
                GameEvents.RaiseActorDamaged(ActorKind.Hero,CurrentHealth,MaxHealth);
            }
            return true;
        }
        public bool IsDead => _stateMachine.Is(HeroState.Dead);

        public bool TryLevelUp()
        {
            if(!Progress.LevelUp()) return false;
            if(!IsDead) CurrentHealth+=HeroProgress.HealthStep;
            GameEvents.RaiseActorDamaged(ActorKind.Hero,CurrentHealth,MaxHealth);
            return true;
        }

        void OnDisable()
        {
            // Trial results freeze game time immediately. Complete only the visible fall.
            if(IsDead && armor)armor.FinishFall();
            TravelVelocity = Vector3.zero;
            effects?.Clear();
            RogueEffect.Clear();
            queuedTarget = null;
            SimulatedGuardHeld=false;
            Progress?.Save();
        }
        void OnApplicationFocus(bool focus)
        {
            if (!focus)
            {
                queuedTarget = null;
                lastGuard=false;
                parryUntil=0;
                Progress?.Save();
            }
            else
            {
                ignoreClicksUntil = Time.frameCount + 1;
                DiscardHeldButtons();
            }
        }

        /// <summary>由引导层注入英雄配置。</summary>
        public void Initialize(HeroConfig config, HeroProgress campaign = null)
        {
            _config = config;
            _heroCollider = GetComponent<CapsuleCollider>();
            _stateMachine.Reset(HeroState.Idle);
            Progress?.Save();
            Progress=campaign ?? new HeroProgress();
            effects?.Clear();
            effects=null;
            LockedTarget = null;
            WebSource = null;
            ActionView = false;
            AtBoundary=AtMeleeLimit=false;
            Parries=Counters=DamageTaken=0;
            nextParry=counterUntil=parryUntil=0;
            lastGuard=false;
            NoticeUntil=protectedUntil=_respawnRemaining=0;
            _moveDirection=Vector3.zero;
            TravelVelocity=Vector3.zero;
            knight=transform.Find("warden");
            armor=knight?knight.GetComponent<DawnGuard>():null;
            if(knight)knight.gameObject.SetActive(true);
            if(armor)armor.BeginCombat();
            if(!spirit)
            {
                spirit=EmberForge.Root(transform,"Soul",Vector3.up);
                EmberForge.Part(spirit,0,0,0,.46f,.76f,0,EmberForge.Ice,6);
                EmberForge.Part(spirit,0,0,0,.46f,.62f,0,EmberForge.Ice,6).localRotation=Quaternion.Euler(180,0,0);
                EmberForge.Part(spirit,0,-.05f,0,.56f,.10f,1,EmberForge.Gold,6);
            }
            spirit.gameObject.SetActive(false);
            System.Array.Clear(cooldowns,0,cooldowns.Length);
            _attackCooldown=0;
            dash=dashCd=regen=0;lastStrike=_lastDamageTime=-100;combo=StrikeStage=0;

            _knockbackVelocity = Vector3.zero;
            queuedTarget = null;
            lastSimulatedAttack = false;
            if (_config != null) CurrentHealth = MaxHealth;
        }

        private void Update()
        {
            TravelVelocity = Vector3.zero;
            if (Time.frameCount <= ignoreClicksUntil) DiscardHeldButtons();
            if (suppressAttack && !Input.GetMouseButton(0)) suppressAttack = false;
            if (suppressGuard && !Input.GetMouseButton(1)) suppressGuard = false;
            if (_config == null) { ResetApproach(); return; }
            // 暂停时镜头和突进都冻结。保留穿身方向，换目标时由 LockedTarget 重置。
            if (Time.timeScale <= 0) { queuedTarget = null; return; }

            if(effects==null && GameEconomy.Waves)
                effects=new HeroEffects(transform,GameEconomy.Waves.transform.parent);
            effects?.Tick();
            for(int i=0;i<cooldowns.Length;i++) cooldowns[i]=Mathf.Max(0,cooldowns[i]-Time.deltaTime);
            ReadGuard();
            UpdateMovement();
            switch (_stateMachine.Current)
            {
                case HeroState.Dead:
                    UpdateDead();
                    break;
                default:
                    UpdateAlive();
                    break;
            }
        }

        void LateUpdate()
        {
            if(!armor || !armor.HasCombatMotion || IsDead || Time.timeScale<=0)return;
            bool held=Guarding;
            armor.Block(held);
            // Only anticipate a buffered or held follow-up. Leave range, damage and recovery unchanged.
            float lead=Mathf.Min(.17f,RecoveryDuration*.32f);
            bool prepare=!held && dash<=0 && !CounterReady && combo>0 && _attackCooldown>0 &&
                _attackCooldown<lead && (queuedTarget || SimulatedAttackHeld ||
                    (MouseReady && !suppressAttack && Input.GetMouseButton(0))) &&
                EnemyRegistry.FindNearest(transform.position,_config.AttackRange);
            armor.PrepareCombo(prepare?combo+1:0,prepare?1-_attackCooldown/lead:0);
        }

        private void UpdateAlive()
        {
            UpdateAttack();
            UpdateAbilities();
            UpdateRegen();
        }

        bool SingleLife => GameEconomy.Waves && GameEconomy.Waves.Challenge;
        private void UpdateDead()
        {
            if(SingleLife)return;
            float rise=Mathf.SmoothStep(0,1,(_config.RespawnSeconds-_respawnRemaining)/.65f);
            spirit.localScale=Vector3.one*(rise*.5f);
            spirit.localPosition=Vector3.up*(1+rise*(.70f+.09f*Mathf.Sin(Time.time*5)));
            spirit.Rotate(Vector3.up,110f*Time.deltaTime);
            _respawnRemaining -= Time.deltaTime;
            if (_respawnRemaining <= 0f)
            {
                Respawn();
            }
        }

        public bool AtMeleeLimit { get; private set; }
        public bool AtBoundary { get; private set; }
        private static Vector2 ReadMove()
        {
            if(SimulatedInput.sqrMagnitude>.01f)return SimulatedInput;
            int x=(Input.GetKey(KeyCode.D)||Input.GetKey(KeyCode.RightArrow)?1:0)
                -(Input.GetKey(KeyCode.A)||Input.GetKey(KeyCode.LeftArrow)?1:0);
            int y=(Input.GetKey(KeyCode.W)||Input.GetKey(KeyCode.UpArrow)?1:0)
                -(Input.GetKey(KeyCode.S)||Input.GetKey(KeyCode.DownArrow)?1:0);
            if(x!=0 || y!=0)return new Vector2(x,y);
            return new Vector2(Input.GetAxisRaw("Horizontal"),Input.GetAxisRaw("Vertical"));
        }

        private void UpdateMovement()
        {
            // 键盘 WASD + 方向键；手柄左摇杆作为备用映射，映射到同一逻辑动作。
            Vector2 move=ReadMove();
            float horizontal=move.x, vertical=move.y;

            // 移动输入相对当前相机朝向：2.5D 固定镜头下即世界轴；第三人称下随鼠标转镜头而变，
            // 始终「屏幕上方 = 向前」，相机不跟随英雄朝向，因此不存在转向反馈环。
            var camera = Camera.main;
            Vector3 forward = camera != null ? camera.transform.forward : Vector3.forward;
            Vector3 right = camera != null ? camera.transform.right : Vector3.right;
            // 锁敌时以敌人为圆心。侧后方的镜头偏移不能改变横移半径。
            bool orbit = !IsDead && TargetInReach(18f);
            if (orbit)
            {
                var toward = LockedTarget.transform.position - transform.position;
                toward.y = 0;
                if (toward.sqrMagnitude > .01f) forward = toward;
            }
            forward.y = 0f;
            right.y = 0f;
            if (forward.sqrMagnitude < .0001f)
                forward = Vector3.Cross(right, Vector3.up);
            forward.Normalize();
            right = Vector3.Cross(Vector3.up, forward);

            Vector3 desired = (right * horizontal + forward * vertical);
            if (desired.sqrMagnitude > 1f) desired.Normalize();
            // 穿身后持续前推，先沿屏幕前方走，等镜头追上再靠近目标。
            if (dashThrough)
            {
                if (!orbit || !camera || vertical<-.1f || Mathf.Abs(horizontal)>.1f)
                    dashThrough=false;
                else if (dash<=0)
                {
                    Vector3 view=Vector3.ProjectOnPlane(camera.transform.forward,Vector3.up).normalized;
                    float alignment=Vector3.Dot(view,forward);
                    if (alignment>=.65f) dashThrough=false;
                    else if(vertical>0) desired=Vector3.Slerp(view,forward,Mathf.InverseLerp(.1f,.65f,alignment))*vertical;
                }
            }
            _moveDirection = desired;

            // 自检诊断：验证键盘输入是否真正驱动位移（仅 -ew-* 参数开启 Verbose 时输出）
            if (Diagnostics.Verbose && desired.sqrMagnitude > 0.01f)
            {
                _moveLogTimer -= Time.deltaTime;
                if (_moveLogTimer <= 0f)
                {
                    _moveLogTimer = 0.5f;
                    Debug.Log($"[Hero] 移动输入 h={horizontal:F1} v={vertical:F1}，位置 ({transform.position.x:F2},{transform.position.z:F2})");
                }
            }

            AtMeleeLimit=false;
            if(Guarding) _knockbackVelocity=Vector3.zero;
            // 蛛网只影响步行，不削弱突进距离或击退。
            Vector3 velocity=desired*(_config.MoveSpeed*(Guarding ? .68f : 1f)*(Webbed ? .48f : 1f))+_knockbackVelocity;
            // 击退叠加时速度上限为 knockbackSpeed
            float maxSpeed = Mathf.Max(_config.MoveSpeed, _config.KnockbackSpeed);
            if (velocity.magnitude > maxSpeed) velocity = velocity.normalized * maxSpeed;

            dashCd=Mathf.Max(0,dashCd-Time.deltaTime);
            if(Input.GetKeyDown(KeyCode.Space))TryDash();
            Vector3 next=transform.position;
            bool dashing = dash > 0;
            if(dashing){
                next+=dashDir*(Mathf.Min(dash,Time.deltaTime)*22);
                dash=Mathf.Max(0,dash-Time.deltaTime);
            }
            else if(orbit)
            {
                // 用极坐标绕敌。限制按住前进时的径向位移，横移、后退及突进始终可用。
                Vector3 focus=LockedTarget.transform.position;
                focus.y=0;
                float distance=Vector3.Distance(transform.position,focus);
                float comfort=Mathf.Min(_config.AttackRange*.85f,LockedTarget.Boss!=null?1.85f:1.15f);
                // 进入近战区后只减缓向前的分量，轻推和短按也能继续接近。
                float inner=Mathf.Min(comfort,LockedTarget.Boss!=null?1.05f:.7f);
                float approach=Vector3.Dot(velocity,forward)*Time.deltaTime;
                float outside=Mathf.Max(0f,distance-comfort);
                if(approach>outside && vertical>0f)
                    approach=outside+(approach-outside)*.45f;
                AtMeleeLimit=vertical>.1f && Mathf.Abs(horizontal)<.1f && distance<=inner+.001f;
                float radius=Mathf.Max(Mathf.Min(distance,inner),distance-approach);
                if(distance<inner)radius=Mathf.Max(radius,Mathf.Min(inner,distance+Time.deltaTime*4));
                float travel=Vector3.Dot(velocity,right)*Time.deltaTime;
                float degrees=travel/Mathf.Max(.25f,(distance+radius)*.5f)*Mathf.Rad2Deg;
                // 静止时不反复重建坐标，仍允许击退和重叠解离。
                if (velocity.sqrMagnitude>0f || distance<inner)
                    next=focus-Quaternion.AngleAxis(-degrees,Vector3.up)*forward*radius;
            }
            else next+=velocity*Time.deltaTime;
            float bound=GameEconomy.Waves?GameEconomy.Waves.Level.GroundSize*.5f-.6f:19;
            AtBoundary=move.sqrMagnitude>.01f && (Mathf.Abs(next.x)>bound || Mathf.Abs(next.z)>bound);
            var clamped = new Vector3(Mathf.Clamp(next.x,-bound,bound),0,Mathf.Clamp(next.z,-bound,bound));
            clamped = BuildingCollider.ResolveHeroPosition(_heroCollider, clamped, bound);
            if (dashing && dash == 0) GameEvents.RaiseIceEffect(clamped, 3f);
            if (Time.deltaTime > 0 && (dashing || desired.sqrMagnitude > .001f))
                TravelVelocity = (clamped - transform.position) / Time.deltaTime;
            transform.position = clamped;
            _knockbackVelocity = Vector3.MoveTowards(_knockbackVelocity, Vector3.zero, 30f * Time.deltaTime);

            if(IsDead)return;
            Vector3 facing = desired;
            if (orbit) facing = LockedTarget.transform.position - transform.position;
            else if (ActionView && Guarding) facing = forward;
            facing.y = 0f;
            if (facing.sqrMagnitude > .01f)
                transform.rotation = Quaternion.RotateTowards(transform.rotation,
                    Quaternion.LookRotation(facing), _config.TurnSpeedDegrees * Time.deltaTime);
            _stateMachine.TryChange(!AtMeleeLimit && desired.sqrMagnitude > .01f ? HeroState.Moving : HeroState.Idle);
        }

        private void UpdateAttack()
        {
            _attackCooldown -= Time.deltaTime;
            bool simulated = SimulatedAttackHeld;
            bool mouse = MouseReady && !suppressAttack;
            bool pressed = (simulated && !lastSimulatedAttack) || (mouse && Input.GetMouseButtonDown(0));
            lastSimulatedAttack = simulated;
            bool held = simulated || (mouse && Input.GetMouseButton(0));
            bool counter = CounterReady;
            bool guarding = Guarding;
            if (dash > 0 || (guarding && !counter) || (suppressAttack && !simulated))
            {
                queuedTarget = null;
                return;
            }

            bool waiting = _attackCooldown > 0 || guarding;
            if (queuedTarget && (queuedCounter != counter || queuedTarget.SpawnVersion != queuedLife ||
                queuedTarget.IsDead || !queuedTarget.isActiveAndEnabled || (queuedCounter && Time.time > queuedUntil)))
                queuedTarget = null;
            if (waiting && (!pressed || _attackCooldown > AttackBuffer)) return;
            if (!held && !pressed && !queuedTarget) return;
            if (!ActionView && !simulated && UnityEngine.EventSystems.EventSystem.current &&
                UnityEngine.EventSystems.EventSystem.current.IsPointerOverGameObject())
            {
                queuedTarget = null;
                return;
            }

            float reach = counter ? 3.75f : _config.AttackRange;
            EnemyActor primary;
            if (held || pressed)
                primary = TargetInReach(reach) ? LockedTarget : EnemyRegistry.FindNearest(transform.position, reach);
            else
                primary = queuedTarget;
            queuedTarget = null;
            if (!primary || (primary.transform.position - transform.position).sqrMagnitude > reach * reach) return;
            if (waiting)
            {
                queuedTarget = primary;
                queuedLife = primary.SpawnVersion;
                queuedCounter = counter;
                // 普攻已在冷却最后一小段内按下，首个可用帧执行，避免跨帧丢失。
                // 只有松盾时间不确定，需另设过期时间。
                if (counter) queuedUntil = Time.time + AttackBuffer;
                return;
            }

            _attackCooldown = SwingInterval;
            _stateMachine.TryChange(HeroState.Attacking);

            // 出刀时面向目标（仅水平面），让刀光方向与攻击目标一致
            Vector3 toTarget = primary.transform.position - transform.position;
            toTarget.y = 0f;
            if (toTarget.sqrMagnitude > 0.001f)
            {
                transform.rotation = Quaternion.LookRotation(toTarget.normalized, Vector3.up);
            }

            if (!counter) combo = Time.time - lastStrike > ComboWindow ? 1 : combo + 1;
            lastStrike = Time.time;
            StrikeStage = counter ? 4 : combo;
            // 判定仍在出刀当帧。火星落在目标迎击面，远距离反击由剑气衔接。
            float inset = primary.Config.VisualScale.z * .34f;
            Vector3 contact = transform.position + Vector3.up * 1.02f
                + transform.forward * Mathf.Max(.35f, toTarget.magnitude - inset);
            if(!counter)Combat.Proc(BoonId.QuickBlade,contact);
            GameEvents.RaiseMeleeSwing(contact, transform.forward, StrikeStage);

            if(counter)
            {
                counterUntil=0;
                Counters++;
                _attackCooldown=CounterRecovery;
                combo=0;
                var victim=primary;
                GameEvents.RaiseHeroAbilityUsed("counter");
                GameEvents.RaiseSplashEffect(primary.transform.position,1.8f);
                Combat.OnCounter(this);
                victim.TakeDamage(CounterDamage,transform.position);
                Combat.Chain(victim,BoonId.ArcCounter);
                bool boosted=false, focusing=false;
                foreach(var tower in TowerRegistry.All)
                {
                    if(!tower || !tower.IsAlive || (tower.transform.position-transform.position).sqrMagnitude>36f)continue;
                    tower.ApplyCounterFocus(victim);
                    focusing |= tower.FocusTarget!=null;
                    GameEvents.RaiseIceEffect(tower.transform.position,3f);
                    boosted=true;
                }
                Explain(!boosted ? "破势反击" : focusing ? "反击集火   附近塔攻速 +30%  3秒" : "反击共鸣   附近塔攻速 +30%  3秒");
                return;
            }

            if(combo>=3){
                GameEvents.RaiseHeroAbilityUsed("finisher");
                combo=0;
                float radius=Combat.Expand(BoonId.WideSweep,transform.position,_config.AttackRange+.7f);
                GameEvents.RaiseSplashEffect(transform.position,radius);
                // 连爆可能在同一帧移除多名敌人，横扫要遍历命中时的快照。
                EnemyRegistry.FindWithin(transform.position,radius,victims);
                for(int i=victims.Count-1;i>=0;i--){
                    var victim=victims[i];
                    if(!victim || victim.IsDead)continue;
                    int bonus=Combat.OnBlade(victim,true);
                    victim.TakeDamage(DamageResolver.Resolve(AttackPower,1.5f,0,1,victim.Armor)+bonus,transform.position);
                }
            }
            else
            {
                int bonus=Combat.OnBlade(primary,false);
                primary.TakeDamage(DamageResolver.Resolve(AttackPower,1,0,1,primary.Armor)+bonus,transform.position);
            }
            Combat.Chain(primary,BoonId.ArcBlade);
        }

        void UpdateAbilities()
        {
            for(int i=0;i<HeroProgress.Count;i++)
                if(Input.GetKeyDown(HeroProgress.Keys[i])) TryCast(i);
        }

        private void UpdateRegen()
        {
            if (Time.time - _lastDamageTime < _config.RegenDelay) return;
            if (CurrentHealth >= MaxHealth) return;
            regen+=(_config.RegenPerSecond+Boons.Value(BoonId.Regen))*Time.deltaTime;
            int points=Mathf.FloorToInt(regen);
            if(points==0)return;
            regen-=points;
            Combat.Proc(BoonId.Regen,transform.position);
            RestoreHealth(points);
        }

        internal void RestoreHealth(int points)
        {
            if(IsDead || points<=0 || CurrentHealth>=MaxHealth)return;
            CurrentHealth = Mathf.Min(MaxHealth, CurrentHealth + points);
            GameEvents.RaiseActorDamaged(ActorKind.Hero, CurrentHealth, MaxHealth);
        }

        public string Notice {get;private set;}
        public float NoticeUntil {get;private set;}
        bool Explain(string message)
        {
            Notice=message;
            NoticeUntil=Time.time+1.4f;
            return false;
        }

        public ArtStats SkillStats(int slot,int rank)
        {
            var skill=HeroProgress.Stats(_config,slot,rank);
            float radius=skill.Radius>0 ? skill.Radius+Boons.Value(BoonId.Reach) : 0;
            return new ArtStats(skill.Power,radius,skill.Cooldown*(1-Boons.Value(BoonId.Haste)*.01f),skill.Duration);
        }

        public bool TryUseNova()=>TryCast(0);
        public bool TryCast(int slot)
        {
            if(!isActiveAndEnabled || IsDead || Time.timeScale<=0 || dash>0 ||
                slot<0 || slot>=cooldowns.Length || cooldowns[slot]>0)return false;
            int rank=Progress.Rank(slot);
            if(rank==0)return Explain("按 K 打开成长页，学习"+HeroProgress.Names[slot]);
            if(Guarding)return Explain("松开右键后施放技能");
            var skill=SkillStats(slot,rank);
            var id=(ArtId)slot;
            Vector3 center=transform.position;
            if(id==ArtId.Renewal)
            {
                if(CurrentHealth>=MaxHealth)return Explain("生命已满");
                RestoreHealth((int)skill.Power);
                GameEvents.RaiseHeroAbilityUsed("heal");
                GameEvents.RaiseHeroPulse(HeroPulse.Renewal,transform,center,0);
            }
            else
            {
                if(id==ArtId.Sunfall)
                {
                    var target=TargetInReach(10) ? LockedTarget : EnemyRegistry.FindNearest(center,10);
                    if(!target)return Explain("十米内没有目标");
                    center=target.transform.position;
                }
                var pulse=id==ArtId.Quake ? HeroPulse.Quake : id==ArtId.Frost ? HeroPulse.Frost : HeroPulse.Sunfall;
                GameEvents.RaiseHeroPulse(pulse,transform,center,skill.Radius);
                GameEvents.RaiseHeroAbilityUsed(id==ArtId.Quake?"nova":id==ArtId.Frost?"frost":"sun");
                Combat.Proc(BoonId.Reach,center,skill.Radius);
                EnemyRegistry.FindWithin(center,skill.Radius,victims);
                foreach(var enemy in victims)
                {
                    if(!enemy || enemy.IsDead) continue;
                    if(id==ArtId.Frost) enemy.ApplySlow(.7f,skill.Duration);
                    int damage=DamageResolver.Resolve(skill.Power,1,0,id==ArtId.Quake?1.6f:1,enemy.Armor);
                    if(id==ArtId.Quake)damage+=Combat.QuakeBonus(enemy);
                    damage+=(int)Combat.Proc(BoonId.Scorch,enemy.transform.position);
                    enemy.TakeDamage(damage,center);
                }
            }
            queuedTarget = null;
            effects?.Cast(id,center,skill.Radius);
            Combat.Proc(BoonId.Haste,transform.position);
            cooldowns[slot]=skill.Cooldown;
            return true;
        }

        internal bool ReceiveStrike(int amount,Vector3 source) => ReceiveTimedStrike(amount,source,0);

        internal bool ReceiveTimedStrike(int amount,Vector3 source,float overdue)
        {
            if(IsDead || Protected || dash>0 || amount<=0)return false;
            ReadGuard();
            // 结算帧可能晚于落击时刻。只校正本帧超出的时间，普通攻击、格挡时长及重置条件不变。
            float contactTime=Time.time-Mathf.Clamp(overdue,0,Time.deltaTime);
            if(Guarding && parryUntil>0 && contactTime<parryUntil)
            {
                parryUntil=0;
                counterUntil=Time.time+CounterDuration;
                Parries++;
                _attackCooldown=0;
                _knockbackVelocity=Vector3.zero;
                GameEvents.RaiseHeroAbilityUsed("parry");
                GameEvents.RaiseCombatCue("parry",transform.position+Vector3.up*1.05f+transform.forward*.71f-transform.right*.13f);
                GameEvents.RaiseSplashEffect(transform.position,1.89f);
                Combat.OnParry(this);
                Explain("完美格挡    松开右键，左键反击");
                return true;
            }
            TakeDamage(amount,source);
            return false;
        }

        public void TakeDamage(int amount, Vector3 sourcePosition)
        {
            if (IsDead || amount <= 0) return;
            if (Protected || dash>0) return;
            if(Guarding)
            {
                amount=Mathf.Max(1,Mathf.RoundToInt(amount*.2f));
                if(Time.time-_lastDamageTime>.12f)
                {
                    GameEvents.RaiseIceEffect(transform.position+Vector3.up*.7f,2.8f);
                    GameEvents.RaiseHeroAbilityUsed("block");
                    GameEvents.RaiseCombatCue("guard",transform.position+Vector3.up*1.05f+transform.forward*.71f-transform.right*.13f);
                }
            }
            if(CurrentHealth<=MaxHealth*.4f && Boons.Rank(BoonId.LastStand)>0)
                amount=Mathf.Max(1,Mathf.RoundToInt(amount*(1-Combat.Proc(BoonId.LastStand,transform.position)*.01f)));
            DamageTaken+=Mathf.Min(CurrentHealth,amount);
            CurrentHealth = Mathf.Max(0, CurrentHealth - amount);
            _lastDamageTime = Time.time;
            if(!Guarding && CurrentHealth>0) GameEvents.RaiseCombatCue("hurt",transform.position);
            GameEvents.RaiseActorDamaged(ActorKind.Hero, CurrentHealth, MaxHealth);

            // A full movement input must always be able to overcome an impact.
            _knockbackVelocity=Guarding?Vector3.zero:
                (transform.position-sourcePosition).normalized*(_config.MoveSpeed*.35f);

            if (CurrentHealth <= 0)
            {
                Die();
            }
        }

        private void Die()
        {
            _stateMachine.TryChange(HeroState.Dead);
            _respawnRemaining = SingleLife ? 0 : _config.RespawnSeconds;
            _knockbackVelocity=Vector3.zero;
            counterUntil=parryUntil=0;
            dash=_attackCooldown=regen=0;
            queuedTarget = null;
            combo=StrikeStage=0;
            if(knight && (!armor || !armor.Fall()))knight.gameObject.SetActive(false);
            spirit.localScale=Vector3.zero;
            spirit.gameObject.SetActive(!SingleLife);
            GameEvents.RaiseActorDied(ActorKind.Hero);
            GameEvents.RaiseHeroDeathEffect(transform.position);
            if(SingleLife)GameEvents.RaiseBattleStateChanged(BattleState.Defeat);
        }

        private void Respawn()
        {
            CurrentHealth = MaxHealth;
            _respawnRemaining=0;
            dashCd=0;
            protectedUntil=Time.time+2;
            if(knight)knight.gameObject.SetActive(true);
            if(armor)armor.Ready();
            spirit.gameObject.SetActive(false);
            GameEvents.RaiseIceEffect(transform.position,5);
            // Dead 为终态，必须走强制复位，否则英雄阵亡后永远无法复活
            _stateMachine.Reset(HeroState.Idle);
            GameEvents.RaiseActorRespawned(ActorKind.Hero);
            GameEvents.RaiseActorDamaged(ActorKind.Hero, CurrentHealth, MaxHealth);
        }

        /// <summary>守望光环：范围内敌人攻击力下降。供 EnemyActor 查询。</summary>
        public float GetAuraAttackReduction(Vector3 worldPosition)
        {
            if (_config == null || _stateMachine.Is(HeroState.Dead)) return 0f;
            float sqr = (worldPosition - transform.position).sqrMagnitude;
            float radius = _config.AuraRadius;
            return sqr <= radius * radius ? _config.AuraAttackReduction : 0f;
        }
    }

    public enum HeroState
    {
        Idle,
        Moving,
        Attacking,
        Dead
    }
}
