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

        private readonly StateMachine<HeroState> _stateMachine =
            new StateMachine<HeroState>(HeroState.Idle, HeroState.Dead);

        private Vector3 _knockbackVelocity;
        private float _attackCooldown;
        readonly float[] cooldowns=new float[HeroProgress.Count];
        readonly System.Collections.Generic.List<EnemyActor> victims=new System.Collections.Generic.List<EnemyActor>();
        Transform spirit, knight;
        HeroEffects effects;
        internal void Earn(string enemyId,Vector3 at)
        {
            if(Progress.InTrial)return;
            Progress.Reward(enemyId);
            effects?.Collect(at,enemyId=="boss");
        }
        float protectedUntil;
        public bool Protected => Time.time < protectedUntil;
        EnemyActor lockedTarget;
        public EnemyActor LockedTarget
        {
            get => lockedTarget;
            set
            {
                if (ReferenceEquals(lockedTarget, value)) return;
                ResetApproach();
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

        public void ConsumeTowerClick() => suppressAttack = true;

        public void DiscardHeldButtons()
        {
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
                parryUntil=Time.time+ParryWindow;
                nextParry=Time.time+GuardRearm;
            }
            if (!held) parryUntil=0;
            lastGuard=held;
        }

        public void StartTrial()
        {
            Progress.Save();
            Progress=HeroProgress.Trial();
            CurrentHealth=MaxHealth;
            GameEvents.RaiseActorDamaged(ActorKind.Hero,CurrentHealth,MaxHealth);
        }
        public HeroProgress Progress { get; private set; }
        public int NovaLevel => Progress.Rank(0);
        public float Cooldown(int slot) => cooldowns[slot];
        public float AttackPower => _config.AttackDamage+(Progress.Level-1)*HeroProgress.AttackStep+Progress.GearBonus(0);
        public int CounterDamage => Mathf.RoundToInt(AttackPower*3.5f)+Progress.GearBonus(2);
        private float _lastDamageTime;
        private float _respawnRemaining;
        private Vector3 _moveDirection;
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
            dash=.19f;dashCd=3.2f;_knockbackVelocity=Vector3.zero;
            GameEvents.RaiseIceEffect(transform.position,2f);
            return true;
        }
        private Transform _currentTarget;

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
            TravelVelocity = Vector3.zero;
            effects?.Clear();
            SimulatedGuardHeld=false;
            Progress?.Save();
        }
        void OnApplicationFocus(bool focus)
        {
            if (!focus)
            {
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
            _stateMachine.Reset(HeroState.Idle);
            Progress?.Save();
            Progress=campaign ?? new HeroProgress();
            effects?.Clear();
            effects=null;
            LockedTarget = null;
            ActionView = false;
            AtBoundary=AtMeleeLimit=false;
            Parries=Counters=DamageTaken=0;
            nextParry=counterUntil=parryUntil=0;
            lastGuard=false;
            NoticeUntil=protectedUntil=_respawnRemaining=0;
            _moveDirection=Vector3.zero;
            TravelVelocity=Vector3.zero;
            knight=transform.Find("warden");
            if(knight)knight.gameObject.SetActive(true);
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
            _currentTarget = null;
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
            if (Time.timeScale <= 0) return;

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

        private void UpdateAlive()
        {
            UpdateAttack();
            UpdateAbilities();
            UpdateRegen();
        }

        private void UpdateDead()
        {
            spirit.localPosition=Vector3.up*(1.15f+.14f*Mathf.Sin(Time.time*5));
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
            Vector3 velocity=desired*(_config.MoveSpeed*(Guarding ? .68f : 1f))+_knockbackVelocity;
            // 击退叠加时速度上限为 knockbackSpeed
            float maxSpeed = Mathf.Max(_config.MoveSpeed, _config.KnockbackSpeed);
            if (velocity.magnitude > maxSpeed) velocity = velocity.normalized * maxSpeed;

            dashCd=Mathf.Max(0,dashCd-Time.deltaTime);
            if(Input.GetKeyDown(KeyCode.Space))TryDash();
            Vector3 next=transform.position;
            if(dash>0){
                next+=dashDir*(Mathf.Min(dash,Time.deltaTime)*22);
                dash=Mathf.Max(0,dash-Time.deltaTime);
                if(dash==0)GameEvents.RaiseIceEffect(next,3f);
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
            if (Time.deltaTime > 0 && (dash > 0 || desired.sqrMagnitude > .001f))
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
            if (_attackCooldown > 0f) return;

            // 普攻由玩家按住鼠标左键触发（按住可持续攻击，间隔 AttackInterval）；
            // 自检模式下由 SimulatedAttackHeld 模拟「按住左键」，正常对局该静态字段恒为 false。
            bool attackHeld = SimulatedAttackHeld || (MouseReady && !suppressAttack && Input.GetMouseButton(0));
            if (Guarding || !attackHeld || dash>0 || (!ActionView && !SimulatedAttackHeld && UnityEngine.EventSystems.EventSystem.current && UnityEngine.EventSystems.EventSystem.current.IsPointerOverGameObject())) return;

            float reach=CounterReady?3.75f:_config.AttackRange;
            _currentTarget = TargetInReach(reach) ? LockedTarget.transform : FindNearestEnemy(reach);
            if (_currentTarget == null) return;

            _attackCooldown = _config.AttackInterval;
            _stateMachine.TryChange(HeroState.Attacking);

            // 出刀时面向目标（仅水平面），让刀光方向与攻击目标一致
            Vector3 toTarget = _currentTarget.position - transform.position;
            toTarget.y = 0f;
            if (toTarget.sqrMagnitude > 0.001f)
            {
                transform.rotation = Quaternion.LookRotation(toTarget.normalized, Vector3.up);
            }

            if(!CounterReady){combo=Time.time-lastStrike>1.5f?1:combo+1;lastStrike=Time.time;}
            StrikeStage=CounterReady?4:combo;
            // 判定仍在出刀当帧。火星落在目标迎击面，远距离反击由剑气衔接。
            var primary = _currentTarget.GetComponent<EnemyActor>();
            float inset = primary.Config.VisualScale.z * .34f;
            Vector3 contact = transform.position + Vector3.up * 1.02f
                + transform.forward * Mathf.Max(.35f, toTarget.magnitude - inset);
            GameEvents.RaiseMeleeSwing(contact, transform.forward, StrikeStage);

            if(CounterReady)
            {
                counterUntil=0;
                Counters++;
                _attackCooldown=.28f;
                combo=0;
                var victim=primary;
                GameEvents.RaiseHeroAbilityUsed("counter");
                GameEvents.RaiseSplashEffect(_currentTarget.position,1.8f);
                victim.TakeDamage(CounterDamage,transform.position);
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
                float radius=_config.AttackRange+.7f;
                GameEvents.RaiseSplashEffect(transform.position,radius);
                for(int i=EnemyRegistry.Active.Count-1;i>=0;i--){
                    var victim=EnemyRegistry.Active[i];
                    if(victim && (victim.transform.position-transform.position).sqrMagnitude<=radius*radius)
                        victim.TakeDamage(DamageResolver.Resolve(AttackPower,1.5f,0,1,victim.Armor),transform.position);
                }
                return;
            }
            var enemy = primary;
            if (enemy != null)
            {
                enemy.TakeDamage(DamageResolver.Resolve(AttackPower, 1f, 0f, 1f, enemy.Armor), transform.position);
            }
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
            regen+=_config.RegenPerSecond*Time.deltaTime;
            int points=Mathf.FloorToInt(regen);
            if(points==0)return;
            regen-=points;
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

        public bool TryUseNova()=>TryCast(0);
        public bool TryCast(int slot)
        {
            if(!isActiveAndEnabled || IsDead || Time.timeScale<=0 || dash>0 ||
                slot<0 || slot>=cooldowns.Length || cooldowns[slot]>0)return false;
            int rank=Progress.Rank(slot);
            if(rank==0)return Explain("按 K 打开成长页，学习"+HeroProgress.Names[slot]);
            if(Guarding)return Explain("松开右键后施放技能");
            var skill=HeroProgress.Stats(_config,slot,rank);
            var id=(ArtId)slot;
            Vector3 center=transform.position;
            if(id==ArtId.Renewal)
            {
                if(CurrentHealth>=MaxHealth)return Explain("生命已满");
                CurrentHealth=Mathf.Min(MaxHealth,CurrentHealth+(int)skill.Power);
                GameEvents.RaiseActorDamaged(ActorKind.Hero,CurrentHealth,MaxHealth);
                GameEvents.RaiseHeroAbilityUsed("heal");
                GameEvents.RaiseIceEffect(center,4);
                GameEvents.RaiseIceEffect(center+Vector3.up,2);
            }
            else
            {
                if(id==ArtId.Sunfall)
                {
                    var target=TargetInReach(10) ? LockedTarget : EnemyRegistry.FindNearest(center,10);
                    if(!target)return Explain("十米内没有目标");
                    center=target.transform.position;
                    GameEvents.RaiseSplashEffect(center+Vector3.up*2,.65f);
                }
                if(id==ArtId.Frost) GameEvents.RaiseIceEffect(center,skill.Radius/.35f);
                else GameEvents.RaiseSplashEffect(center,skill.Radius);
                GameEvents.RaiseHeroAbilityUsed(id==ArtId.Quake?"nova":id==ArtId.Frost?"frost":"sun");
                EnemyRegistry.FindWithin(center,skill.Radius,victims);
                foreach(var enemy in victims)
                {
                    if(!enemy || enemy.IsDead) continue;
                    if(id==ArtId.Frost) enemy.ApplySlow(.7f,skill.Duration);
                    enemy.TakeDamage(DamageResolver.Resolve(skill.Power,1,0,id==ArtId.Quake?1.6f:1,enemy.Armor),center);
                }
            }
            effects?.Cast(id,center,skill.Radius);
            cooldowns[slot]=skill.Cooldown;
            return true;
        }

        internal bool ReceiveStrike(int amount,Vector3 source)
        {
            if(IsDead || Protected || dash>0 || amount<=0)return false;
            ReadGuard();
            if(Guarding && Time.time<parryUntil)
            {
                parryUntil=0;
                counterUntil=Time.time+CounterDuration;
                Parries++;
                _attackCooldown=0;
                _knockbackVelocity=Vector3.zero;
                GameEvents.RaiseHeroAbilityUsed("parry");
                GameEvents.RaiseIceEffect(transform.position+Vector3.up*.62f,5.4f);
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
                }
            }
            DamageTaken+=Mathf.Min(CurrentHealth,amount);
            CurrentHealth = Mathf.Max(0, CurrentHealth - amount);
            _lastDamageTime = Time.time;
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
            _respawnRemaining = _config.RespawnSeconds;
            _knockbackVelocity=Vector3.zero;
            counterUntil=parryUntil=0;
            dash=_attackCooldown=regen=0;
            combo=0;
            if(knight)knight.gameObject.SetActive(false);
            spirit.gameObject.SetActive(true);
            GameEvents.RaiseActorDied(ActorKind.Hero);
            GameEvents.RaiseHeroDeathEffect(transform.position);
        }

        private void Respawn()
        {
            CurrentHealth = MaxHealth;
            _respawnRemaining=0;
            dashCd=0;
            protectedUntil=Time.time+2;
            if(knight)knight.gameObject.SetActive(true);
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

        private Transform FindNearestEnemy(float reach)
        {
            var enemies = EnemyRegistry.Active;
            Transform nearest = null;
            float bestSqr = reach * reach;

            for (int i = 0; i < enemies.Count; i++)
            {
                var enemy = enemies[i];
                if (enemy == null || enemy.IsDead) continue;
                float sqr = (enemy.transform.position - transform.position).sqrMagnitude;
                if (sqr <= bestSqr)
                {
                    bestSqr = sqr;
                    nearest = enemy.transform;
                }
            }
            return nearest;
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
