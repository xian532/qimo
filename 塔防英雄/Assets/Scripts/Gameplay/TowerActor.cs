using System.Collections.Generic;
using Game.Art;
using Game.Core;
using Game.Data;
using UnityEngine;

namespace Game.Gameplay
{
    /// <summary>
    /// 塔：索敌 → 冷却 → 结算伤害。箭塔单体、炮塔溅射、冰霜塔减速。
    /// 共鸣水晶触发时全场攻速 +30%。
    /// </summary>
    // @trace MECH-007, MECH-008, MECH-009, MECH-010, MECH-016
    public sealed class TowerActor : MonoBehaviour
    {
        [SerializeField] private TowerConfig _config;

        private float _cooldown;
        private int _level = 1;
        private float _attackSpeedMultiplier = 1f;
        private float _attackSpeedBuffRemaining;
        private const float CounterSeconds = 3f;
        private EnemyActor _focus;
        private uint _focusVersion;
        private float _focusUntil;
        private Transform _focusArrow;
        private readonly List<EnemyActor> _splashBuffer = new List<EnemyActor>();
        private int _health;
        private int _maxHealth = BaseDurability;

        /// <summary>塔的基础耐久。策划案未定义塔耐久，此处按「避免敌人卡死」的实现补全规则取值。</summary>
        private const int BaseDurability = 100;
        private const float DurabilityPerLevel = 1.5f;

        public TowerConfig Config => _config;
        public int Level => _level;
        public int EvolutionSchool => _config.Kind==TowerConfig.TowerKind.Cannon ? 0 :
            _config.Kind==TowerConfig.TowerKind.Arrow ? 1 : 2;
        public bool Evolved {get; private set;}
        public int EvolutionHits {get; private set;}
        int stormShots,volleyShots;
        // BuildSlot 在 Initialize 之后才装配造型，首次升级或射击时再取引用。
        CitadelSculpt sculpt;
        CitadelSculpt Sculpt => sculpt ? sculpt : (sculpt=GetComponent<CitadelSculpt>());
        public int Health => _health;
        public int MaxHealth => _maxHealth;
        public bool IsAlive => _config != null && _health > 0;
        public float AttackSpeedMultiplier => _attackSpeedMultiplier;
        public float ResonanceRemaining => Mathf.Max(0f, _attackSpeedBuffRemaining);
        float rallyUntil;
        Transform rallyMark;
        public float RallyRemaining=>Mathf.Max(0,rallyUntil-Time.time);
        internal void Rally()
        {
            rallyUntil=Time.time+5;
            if(!rallyMark)
            {
                rallyMark=Game.Art.EmberForge.Root(transform,"Rally",Vector3.up*(_config.VisualScale.y+1.68f));
                for(int s=-1;s<=1;s+=2)
                    Game.Art.EmberForge.Part(rallyMark,s*.38f,0,0,.125f,.57f,0,0xFFD57B,4,s*37);
            }
            rallyMark.gameObject.SetActive(true);
            GameEvents.RaiseAccent(BattleAccent.Rally,transform.position,scale:5,anchor:rallyMark);
        }
        Transform _bolt, _beacon;
        Vector3 _muzzle, _impact;
        float _flight;
        const float FlightTime = .16f;

        /// <summary>所属插槽：塔被摧毁时通知插槽清空，允许玩家重建。</summary>
        public BuildSlot OwnerSlot { get; set; }

        public void Initialize(TowerConfig config)
        {
            _config = config;
            _level = 1;
            _focus = null;
            Evolved=false;
            volleyShots=stormShots=EvolutionHits=0;
            if(sculpt) sculpt.SetRank(1,false);
            rallyUntil=0;
            if(rallyMark)rallyMark.gameObject.SetActive(false);
            if (_focusArrow) _focusArrow.gameObject.SetActive(false);
            _cooldown = 0f;
            RefreshDurability();
            TowerRegistry.Register(this);
        }

        /// <summary>按等级重算耐久并回满（升级即修复）。</summary>
        private void RefreshDurability()
        {
            _maxHealth = Mathf.Max(1, Mathf.RoundToInt(BaseDurability * Mathf.Pow(DurabilityPerLevel, _level - 1)));
            _health = _maxHealth;
        }

        internal void Repair(int amount)
        {
            if(IsAlive)_health=Mathf.Min(_maxHealth,_health+amount);
        }

        /// <summary>敌人攻击塔时调用（M-11：进入塔射程即停下打塔）。耐久归零则塔被摧毁。</summary>
        public void TakeDamage(int amount)
        {
            if (!IsAlive) return;

            var hero=GameEconomy.Hero;
            if(amount>0 && hero)amount=Mathf.Max(1,amount-(int)hero.Combat.Proc(BoonId.Plating,transform.position));
            _health = Mathf.Max(0, _health - Mathf.Max(0, amount));
            if (_health > 0) return;

            // 塔被摧毁：注销、清空插槽、播倒塔特效
            TowerRegistry.Unregister(this);
            if (OwnerSlot != null) OwnerSlot.ClearTower(this);
            GameEvents.RaiseTowerDestroyed(transform.position);
            Destroy(gameObject);
        }

        private void OnDestroy()
        {
            TowerRegistry.Unregister(this);
        }

        private void Update()
        {
            if (_config == null || Time.timeScale<=0 || !IsAlive) return;
            if (_flight > 0) AnimateBolt();
            if(rallyMark && rallyMark.gameObject.activeSelf)
            {
                if(RallyRemaining<=0)rallyMark.gameObject.SetActive(false);
                else rallyMark.localRotation=Quaternion.Euler(0,Time.time*92,0);
            }

            if (_attackSpeedBuffRemaining > 0f)
            {
                _attackSpeedBuffRemaining -= Time.deltaTime;
                if (_attackSpeedBuffRemaining <= 0f)
                {
                    _attackSpeedMultiplier = 1f;
                    if (_beacon) _beacon.gameObject.SetActive(false);
                }
                else if (_beacon)
                {
                    _beacon.localRotation = Quaternion.Euler(0, 110f * Time.time, 0);
                    _beacon.localScale = Vector3.one * (.95f + .05f * Mathf.Cos(Time.time * 8));
                }
            }

            if (_focusArrow && (_focus || _focusArrow.gameObject.activeSelf)) UpdateFocusArrow();
            _cooldown -= Time.deltaTime * _attackSpeedMultiplier;
            if (_cooldown > 0f) return;

            var target = SelectTarget();
            if (target == null) return; // 无目标不空转

            _cooldown = _config.GetIntervalAtLevel(_level);
            var hero=GameEconomy.Hero;
            if(hero)_cooldown=hero.Combat.ShotInterval(this,_cooldown);
            Fire(target);
        }

        // 反击的集火期独立于水晶的加速计时，不延长射程，也不重置射击冷却。
        public EnemyActor FocusTarget
        {
            get
            {
                if (!IsAlive || !_focus || Time.time >= _focusUntil || _focus.SpawnVersion != _focusVersion ||
                    !_focus.isActiveAndEnabled || _focus.IsDead) return null;
                float range = _config.AttackRange;
                return (_focus.transform.position - transform.position).sqrMagnitude <= range * range ? _focus : null;
            }
        }

        private EnemyActor SelectTarget()
        {
            var priority = FocusTarget;
            if(priority)return priority;
            if(_config.Kind==TowerConfig.TowerKind.Frost)
            {
                // 反击集火优先。其余时间，冰塔先破除射程内尚未被拦截的突袭兵护甲。
                float best=_config.AttackRange*_config.AttackRange;
                var active=EnemyRegistry.Active;
                for(int i=0;i<active.Count;i++)
                {
                    var enemy=active[i];
                    if(!enemy || enemy.IsDead || !enemy.RaiderShield)continue;
                    float distance=(enemy.transform.position-transform.position).sqrMagnitude;
                    if(distance>best)continue;
                    best=distance;
                    priority=enemy;
                }
                if(priority)return priority;
            }
            return EnemyRegistry.FindNearest(transform.position,_config.AttackRange);
        }

        public void ApplyCounterFocus(EnemyActor victim)
        {
            if (!IsAlive) return;
            ApplyResonanceBuff(CounterSeconds);
            _focus = victim && victim.isActiveAndEnabled && !victim.IsDead ? victim : null;
            _focusVersion = _focus ? _focus.SpawnVersion : 0u;
            _focusUntil = Time.time + CounterSeconds;
            if (_focus && !_focusArrow)
            {
                // 独立于旋转的共鸣环，青色箭头只在塔可射击目标时亮起。
                _focusArrow = Game.Art.EmberForge.Part(transform, 0, _config.VisualScale.y + 2.03f, 0,
                    .21f, .6f, 0, Game.Art.EmberForge.Ice, 4);
                _focusArrow.name = "Counter focus";
            }
            if (_focusArrow) UpdateFocusArrow();
        }

        private void UpdateFocusArrow()
        {
            var target = FocusTarget;
            bool visible = target != null;
            if (_focusArrow.gameObject.activeSelf != visible) _focusArrow.gameObject.SetActive(visible);
            if (!visible)
            {
                if (!_focus || Time.time >= _focusUntil || _focus.SpawnVersion != _focusVersion || _focus.IsDead) _focus = null;
                return;
            }
            var direction = target.transform.position - transform.position;
            direction.y = 0f;
            if (direction.sqrMagnitude > .0001f) _focusArrow.up = direction;
        }

        private void Fire(EnemyActor target)
        {
            // 伤害在发射帧判定，弹道只做表现，不持有可能已回池的目标。
            if (!_bolt)
            {
                _bolt=Game.Art.EmberForge.Part(transform,0,0,0,.09f,.53f,.3f,
                    _config.SplashRadius>0?Game.Art.EmberForge.Fire:_config.SlowPercent>0?Game.Art.EmberForge.Ice:0xFFDC6B,5);
                _bolt.name="Tower bolt";
            }
            _impact=target.transform.position+Vector3.up*(target.Config.VisualScale.y*.58f);
            var model=Sculpt;
            _muzzle=model ? model.Shoot(_impact) : transform.position+Vector3.up*(_config.VisualScale.y+1.18f);
            if(_config.Kind==TowerConfig.TowerKind.Cannon)GameEvents.RaiseCombatCue("cannon",_muzzle);
            _bolt.position=_muzzle;
            _bolt.up=(_impact-_muzzle).normalized;
            _bolt.gameObject.SetActive(true);
            _flight=FlightTime;
            var shot=_config.SplashRadius>0 ? (Evolved ? BattleAccent.MoltenShell : BattleAccent.Shell)
                : _config.SlowPercent>0 ? (Evolved ? BattleAccent.FrostField : BattleAccent.IceBolt)
                : Evolved && stormShots==2 ? BattleAccent.StormArrow : BattleAccent.Arrow;
            GameEvents.RaiseAccent(shot,_muzzle,_impact,FlightTime);
            float damage = _config.GetDamageAtLevel(_level);
            var hero=GameEconomy.Hero;
            var combat=hero ? hero.Combat : null;
            if(combat!=null)damage+=combat.TowerBonus(this,hero,_muzzle);
            if(_config.Kind==TowerConfig.TowerKind.Cannon && hero && hero.Boons.Rank(BoonId.Powder)>0)
                GameEvents.RaiseAccent(BattleAccent.Powder,_muzzle,_impact,hero.Boons.Rank(BoonId.Powder));
            float slowDuration=_config.SlowDuration;
            if(_config.SlowPercent>0 && combat!=null)slowDuration+=combat.Proc(BoonId.Winter,target.transform.position);

            if (_config.SplashRadius > 0f)
            {
                var center=target.transform.position;
                float radius=_config.SplashRadius+(Evolved?.75f:0);
                if(combat!=null)radius=combat.Expand(BoonId.BlastRadius,center,radius);
                if(Evolved)EvolutionHits++;
                GameEvents.RaiseSplashEffect(center,radius);
                GameEvents.RaiseCombatCue("blast",center);
                EnemyRegistry.FindWithin(center,radius,_splashBuffer);
                foreach (var enemy in _splashBuffer)
                {
                    if(!enemy || enemy.IsDead)continue;
                    float distance = Vector3.Distance(enemy.transform.position,center);
                    int splashDamage = DamageResolver.ResolveSplash(
                        damage, 1f, 0f, 1f, combat?.TowerArmor(enemy)??enemy.Armor, distance, radius, _config.SplashFallbackRatio);
                    if(combat!=null)
                    {
                        splashDamage+=combat.TowerImpact(enemy);
                        if(_config.Kind==TowerConfig.TowerKind.Cannon)
                        {
                            splashDamage+=combat.OnShell(enemy);
                            if(enemy==target)splashDamage+=(int)combat.Proc(BoonId.DirectHit,center);
                        }
                    }
                    enemy.TakeDamage(splashDamage, transform.position);
                }
                if(_config.Kind==TowerConfig.TowerKind.Cannon)combat?.ThunderShell(target);
            }
            else
            {
                var center=target.transform.position;
                if(target.RaiderShield && _config.Kind==TowerConfig.TowerKind.Frost)
                    target.ApplySlow(.55f,slowDuration+1);
                int finalDamage=DamageResolver.Resolve(damage,1f,0f,1f,combat?.TowerArmor(target)??target.Armor);
                if(combat!=null)
                {
                    finalDamage+=combat.TowerImpact(target);
                    if(_config.Kind==TowerConfig.TowerKind.Arrow)
                    {
                        if(combat.Boons.Rank(BoonId.Volley)>0 && ++volleyShots>=4)
                        {
                            volleyShots=0;
                            finalDamage+=(int)combat.Proc(BoonId.Volley,center);
                        }
                        if(combat.Boons.Has(Fusion.StormGuard))
                        {
                            target.ApplySlow(.25f,1.5f);
                            RogueEffect.Fuse(Fusion.StormGuard,center);
                        }
                    }
                }
                target.TakeDamage(finalDamage, transform.position);
                if(_config.Kind==TowerConfig.TowerKind.Arrow)
                {
                    combat?.Chain(target,BoonId.ArcArrow);
                    if(Evolved && ++stormShots>=3)
                    {
                        stormShots=0;
                        if(combat!=null && combat.StormArrow(target))EvolutionHits++;
                    }
                }
                if(_config.Kind==TowerConfig.TowerKind.Frost)combat?.Chain(target,BoonId.IceArc);
                if(Evolved && _config.Kind==TowerConfig.TowerKind.Frost)
                {
                    // 主目标即使阵亡，霜场仍留在命中位置。减速沿用防御破碎和取强规则。
                    EvolutionHits++;
                    GameEvents.RaiseIceEffect(center,3f/.35f);
                    EnemyRegistry.FindWithin(center,3f,_splashBuffer);
                    foreach(var enemy in _splashBuffer)enemy.ApplySlow(.4f,slowDuration);
                    return;
                }
            }

            if (_config.SlowPercent > 0f)
            {
                GameEvents.RaiseIceEffect(target.transform.position, 2f);
                target.ApplySlow(_config.SlowPercent,slowDuration);
            }
        }

        private void AnimateBolt()
        {
            _flight-=Time.deltaTime;
            if (_flight<=0)
            {
                _bolt.gameObject.SetActive(false);
                return;
            }
            float t=1-_flight/FlightTime;
            _bolt.position=Vector3.Lerp(_muzzle,_impact,t);
            if (_config.SplashRadius>0)
            {
                _bolt.position+=Vector3.up*(4*t*(1-t));
                _bolt.up=(_impact-_muzzle+Vector3.up*(4-8*t)).normalized;
            }
        }

        public int GetUpgradeCost()
        {
            if (_config == null) return -1;
            if (_level >= _config.MaxLevel) return -1;
            return _config.GetUpgradeCost(_level);
        }

        public bool CanUpgrade() => _config != null && _level < _config.MaxLevel;

        public void Upgrade()
        {
            if (!CanUpgrade()) return;
            _level++;
            RefreshDurability();
            RefreshEvolution();
            if(!Evolved && Sculpt) sculpt.SetRank(_level,false);
            GameEvents.RaiseTowerUpgraded(_config.TowerId);
        }

        // 满级和选卡两条路径都检查，重复调用不改变第三箭计数。
        public void RefreshEvolution()
        {
            if(Evolved || !IsAlive || _level<3)return;
            var hero=GameEconomy.Hero;
            if(!hero || hero.Progress.InTrial || hero.Boons.SchoolRank(EvolutionSchool)<2)return;
            Evolved=true;
            if(Sculpt) sculpt.SetRank(_level,true);
        }

        /// <summary>共鸣水晶触发：全场塔攻速 +30%，持续 10 秒。</summary>
        public void ApplyResonanceBuff(float duration)
        {
            if (!IsAlive || duration<=0) return;
            _attackSpeedMultiplier = 1.3f;
            _attackSpeedBuffRemaining = Mathf.Max(_attackSpeedBuffRemaining, duration);
            if (!_beacon)
            {
                _beacon=Game.Art.EmberForge.Root(transform,"Resonance",Vector3.up*(_config.VisualScale.y+.48f));
                for(int i=0;i<3;i++)
                {
                    var point=Quaternion.Euler(0,120*i,0)*Vector3.forward*1.03f;
                    var shard=Game.Art.EmberForge.Part(_beacon,point.x,0,point.z,.135f,.32f,0,Game.Art.EmberForge.Ice,4);
                    shard.localRotation=Quaternion.Euler(0,120*i,17);
                }
            }
            _beacon.gameObject.SetActive(true);
        }
    }
}
