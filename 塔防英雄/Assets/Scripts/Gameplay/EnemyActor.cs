using Game.Art;
using Game.Core;
using Game.Data;
using UnityEngine;

namespace Game.Gameplay
{
    /// <summary>
    /// 敌人单位：沿路径巡逻推进、按仇恨半径追击英雄、低血量逃跑、攻击范围内的目标、死亡结算。
    /// 状态转移严格对应策划案 M-11 的状态表。
    /// </summary>
    // @trace MECH-011, MECH-012, MECH-013, ART-004
    public sealed class EnemyActor : PooledObject
    {
        [SerializeField] private EnemyConfig _config;

        private readonly StateMachine<EnemyState> _stateMachine =
            new StateMachine<EnemyState>(EnemyState.Patrol, EnemyState.Dead);

        private Vector3[] _pathPoints = System.Array.Empty<Vector3>();
        private int _pathIndex;
        private float _health;
        private float _attackCooldown;
        private float _slowRemaining;
        private float _slowFactor = 1f;
        private HeroController _hero;
        private TowerActor _blockingTower;
        private const float EscapeSeconds = .85f;
        private float _fleeTimer;
        private bool _escaped;
        private Vector3 _escapeHeading;
        private Vector3 _impactVelocity;
        private GameObject _visualRoot;
        private string _visualEnemyId;

        BossDuel duel;
        public BossDuel Boss => _config && _config.EnemyId=="boss" ? duel : null;

        // 对象池会复用同一引用。集火只属于标记时的这条命。
        internal uint SpawnVersion { get; private set; }
        public EnemyConfig Config => _config;
        public EnemyState State => _stateMachine.Current;
        public bool IsDead => _stateMachine.Is(EnemyState.Dead);
        public int CurrentHealth => Mathf.CeilToInt(_health);
        Transform frostFracture;
        public bool FrostFractured => _slowRemaining>0 && _config && _config.EnemyId=="brute";
        public float Armor => _config != null ? _config.Armor * (FrostFractured ? .5f : 1f) : 0f;

        void ClearSlow()
        {
            _slowRemaining=0f;
            _slowFactor=1f;
            if (frostFracture) frostFracture.gameObject.SetActive(false);
        }
        public float HealthRatio => _config != null ? Mathf.Clamp01(_health / _config.MaxHealth) : 0f;

        public void Initialize(EnemyConfig config, Vector3[] pathPoints, HeroController hero)
        {
            SpawnVersion++;
            ClearSlow();
            _config = config;
            _pathPoints = pathPoints ?? System.Array.Empty<Vector3>();
            _hero = hero;
            _impactVelocity = Vector3.zero;
            _escaped = false;
            _fleeTimer = 0f;
            _health = config != null ? config.MaxHealth : 1f;
            _pathIndex = 0;
            _stateMachine.Reset(EnemyState.Patrol);
            EnsureVisual(config);
            if (_config && _config.EnemyId=="boss" && duel==null) duel=new BossDuel(this);
            duel?.Reset();
            EnemyRegistry.Register(this);
            GameEvents.RaiseActorSpawned(ActorKind.Enemy, GetInstanceID());
            Diagnostics.LogVerbose($"[EnemyActor] 生成 {config.DisplayName}：出生点 ({transform.position.x:F1},{transform.position.z:F1})，路径点 {_pathPoints.Length} 个。");
        }

        /// <summary>
        /// 按敌人类型生成对应剪影与碰撞体。对象池复用同一实例时若类型不同才重建，
        /// 保证四种敌人剪影可分辨，同时让 Q 技能的范围判定能命中。
        /// </summary>
        internal void EnsureVisual(EnemyConfig config)
        {
            string enemyId = config != null ? config.EnemyId : "grunt";
            if (_visualRoot != null && _visualEnemyId == enemyId) return;

            if (_visualRoot != null) Destroy(_visualRoot);

            _visualRoot = new GameObject("Visual");
            _visualRoot.transform.SetParent(transform, false);
            VisualBuilder.BuildEnemyVisual(_visualRoot.transform, config);
            _visualEnemyId = enemyId;

            Vector3 scale = config != null ? config.VisualScale : Vector3.one;
            var capsule = GetComponent<CapsuleCollider>();
            if (capsule == null) capsule = gameObject.AddComponent<CapsuleCollider>();
            capsule.radius = Mathf.Max(0.3f, scale.x * 0.5f);
            capsule.height = Mathf.Max(1f, scale.y * 1.1f);
            capsule.center = new Vector3(0f, scale.y * 0.5f, 0f);
        }

        private void OnDestroy()
        {
            duel?.Dispose();
            EnemyRegistry.Unregister(this);
        }

        public override void OnTakeFromPool()
        {
            _impactVelocity = Vector3.zero;
            // 池取出时强制重置，避免上一条命的残留（血量、路径索引、减速）
            _health = _config != null ? _config.MaxHealth : 1f;
            _pathIndex = 0;
            _attackCooldown = 0f;
            _slowRemaining = 0f;
            _slowFactor = 1f;
            _fleeTimer = 0f;
            _escaped = false;
            _blockingTower = null;
            // Dead 是终态，TryChange 无法从终态迁出；池化复用必须走强制复位，
            // 否则上一条命死过的实例会永远卡在 Dead 状态（原地不动也不会再死），
            // 导致波次存活计数永远无法归零，战斗在第一波就会软锁。
            _stateMachine.Reset(EnemyState.Patrol);
        }

        public override void OnReturnToPool()
        {
            SpawnVersion++;
            ClearSlow();
            _impactVelocity = Vector3.zero;
            duel?.Reset();
            EnemyRegistry.Unregister(this);
        }

        private void Update()
        {
            if (_config == null || IsDead || Time.timeScale<=0) return;

            UpdateSlow();
            if (_impactVelocity.sqrMagnitude > .0001f)
            {
                float duration = Mathf.Min(Time.deltaTime, _impactVelocity.magnitude / 24f);
                var next = Vector3.MoveTowards(_impactVelocity, Vector3.zero, 24f * duration);
                var at = transform.position + (_impactVelocity + next) * (.5f * duration);
                if (GameEconomy.Waves)
                {
                    float edge = GameEconomy.Waves.Level.GroundSize * .5f - .6f;
                    at.x = Mathf.Clamp(at.x, -edge, edge);
                    at.z = Mathf.Clamp(at.z, -edge, edge);
                }
                transform.position = at;
                _impactVelocity = next;
                return;
            }
            if (Boss!=null && Boss.Tick(_hero,Time.deltaTime)) return;
            UpdateStateMachine();

            switch (_stateMachine.Current)
            {
                case EnemyState.Patrol:
                    UpdatePatrol();
                    break;
                case EnemyState.Chasing:
                    UpdateChasing();
                    break;
                case EnemyState.Fleeing:
                    UpdateFleeing();
                    break;
                case EnemyState.Attacking:
                    UpdateAttacking();
                    break;
            }
        }

        float stride;
        private void LateUpdate(){
            if(!_visualRoot || IsDead)return;
            bool move=!_stateMachine.Is(EnemyState.Attacking) && !(Boss!=null && Boss.Performing);
            stride+=Time.deltaTime*(move?_config.MoveSpeed*5:3);
            float step=Mathf.Sin(stride);
            _visualRoot.transform.localPosition=Vector3.up*(Mathf.Abs(step)*(move?.07f:.017f)) + (Boss?.Motion ?? Vector3.zero);
            float lean=move?5:Mathf.Clamp01((_attackCooldown/_config.AttackInterval-.76f)*4)*16;
            if (Boss!=null && Boss.Performing) lean=Boss.Lean;
            _visualRoot.transform.localRotation=Quaternion.Euler(lean,Boss?.Twist??0,step*(move?5:1));
        }

        private void UpdateStateMachine()
        {
            if (_stateMachine.Is(EnemyState.Dead)) return;

            // A wounded runner evades once, then commits to the remaining route.
            // Do not alternate between the overlapping escape and aggro radii.
            if (_escaped)
            {
                if (_fleeTimer <= 0f || !_hero || _hero.IsDead)
                {
                    _fleeTimer = 0f;
                    _stateMachine.TryChange(EnemyState.Patrol);
                }
                return;
            }
            if (_config.FleeHealthRatio > 0f && _hero && !_hero.IsDead &&
                HealthRatio <= _config.FleeHealthRatio &&
                (transform.position - _hero.transform.position).sqrMagnitude <= 16f)
            {
                _escaped = true;
                _fleeTimer = EscapeSeconds;
                _blockingTower = null;
                var away = transform.position - _hero.transform.position;
                away.y = 0f;
                _escapeHeading = away.sqrMagnitude > .001f ? away.normalized : -transform.forward;
                _stateMachine.TryChange(EnemyState.Fleeing);
                return;
            }

            // 攻击判定：有塔挡在射程内则攻击
            _blockingTower=null;
            if(_hero && !_hero.IsDead && (transform.position-_hero.transform.position).sqrMagnitude<=_config.AttackRange*_config.AttackRange){
                _stateMachine.TryChange(EnemyState.Attacking);return;
            }
            if(Boss!=null && Boss.Trial && _hero && !_hero.IsDead)
            {
                _stateMachine.TryChange(EnemyState.Chasing);
                return;
            }
            var tower = TowerRegistry.FindBlockingTower(transform.position, _config.AttackRange);
            if (tower != null)
            {
                _blockingTower = tower;
                _stateMachine.TryChange(EnemyState.Attacking);
                return;
            }

            // 追击判定：英雄进入仇恨半径
            if (_config.AggroRadius > 0f && _hero != null && !_hero.IsDead &&
                (transform.position - _hero.transform.position).sqrMagnitude <= _config.AggroRadius * _config.AggroRadius)
            {
                _stateMachine.TryChange(EnemyState.Chasing);
                return;
            }

            if (_stateMachine.Is(EnemyState.Attacking) || _stateMachine.Is(EnemyState.Chasing) ||
                _stateMachine.Is(EnemyState.Fleeing))
            {
                _stateMachine.TryChange(EnemyState.Patrol);
            }
        }

        private void UpdatePatrol()
        {
            if (_pathPoints.Length == 0) return;

            Vector3 target = _pathPoints[Mathf.Min(_pathIndex, _pathPoints.Length - 1)];
            MoveTowards(target, _config.MoveSpeed);

            if (HasReached(target))
            {
                if (_pathIndex >= _pathPoints.Length - 1)
                {
                    // 抵达终点：漏怪，扣基地血
                    LeakToBase();
                    return;
                }
                _pathIndex++;
            }
        }

        private void UpdateChasing()
        {
            if (_hero == null || _hero.IsDead)
            {
                _stateMachine.TryChange(EnemyState.Patrol);
                return;
            }

            float sqr = (transform.position - _hero.transform.position).sqrMagnitude;
            float leaveRadius = _config.AggroRadius * 1.5f;
            if (sqr > leaveRadius * leaveRadius && !(Boss!=null && Boss.Trial))
            {
                _stateMachine.TryChange(EnemyState.Patrol);
                return;
            }

            Vector3 heroPosition = _hero.transform.position;
            if (sqr <= _config.AttackRange * _config.AttackRange)
            {
                FaceTowards(heroPosition);
                _stateMachine.TryChange(EnemyState.Attacking);
                return;
            }
            MoveTowards(heroPosition, Boss!=null && Boss.Trial ? 2.7f : _config.MoveSpeed);
        }

        private void UpdateFleeing()
        {
            float duration = Mathf.Min(Time.deltaTime, _fleeTimer);
            _fleeTimer -= duration;
            Vector3 next = transform.position + _escapeHeading * (_config.MoveSpeed * 1.2f * _slowFactor * duration);
            if (GameEconomy.Waves)
            {
                float limit = GameEconomy.Waves.Level.GroundSize * .5f - .6f;
                next.x = Mathf.Clamp(next.x, -limit, limit);
                next.z = Mathf.Clamp(next.z, -limit, limit);
            }
            FaceTowards(next);
            transform.position = next;
            if (_fleeTimer <= 0f) _stateMachine.TryChange(EnemyState.Patrol);
        }

        private void UpdateAttacking()
        {
            Vector3 targetPosition;
            TowerActor tower = _blockingTower;

            if (tower != null && tower.IsAlive)
            {
                targetPosition = tower.transform.position;
            }
            else if (_hero != null && !_hero.IsDead &&
                     (transform.position - _hero.transform.position).sqrMagnitude <= _config.AttackRange * _config.AttackRange)
            {
                targetPosition = _hero.transform.position;
            }
            else
            {
                _stateMachine.TryChange(EnemyState.Patrol);
                return;
            }

            FaceTowards(targetPosition);
            if (Boss!=null && !tower) return;

            _attackCooldown -= Time.deltaTime;
            if (_attackCooldown > 0f) return;
            _attackCooldown = _config.AttackInterval;

            // 守望光环：英雄在附近时攻击力下降
            float reduction = _hero != null ? _hero.GetAuraAttackReduction(transform.position) : 0f;
            int damage = DamageResolver.Resolve(_config.AttackDamage, 1f - reduction, 0f, 1f, 0f);

            if (tower != null && tower.IsAlive)
            {
                tower.TakeDamage(damage);
            }
            else if (_hero != null)
            {
                _hero.ReceiveStrike(damage, transform.position);
            }
        }

        private void UpdateSlow()
        {
            if (_slowRemaining > 0f)
            {
                _slowRemaining -= Time.deltaTime;
                if (_slowRemaining <= 0f) ClearSlow();
            }
        }

        // 敌人按路径直接更新 Transform，首领的预警落点不能被石鼓移走。
        internal void KnockBack(Vector3 velocity)
        {
            if (IsDead || Boss != null || !isActiveAndEnabled) return;
            velocity.y = 0;
            _impactVelocity = velocity;
        }

        public void ApplySlow(float percent, float duration)
        {
            if (IsDead || !isActiveAndEnabled || duration<=0 || percent<=0) return;
            // 减速不叠加，刷新取最强
            if (percent < 1f - _slowFactor - 0.0001f && _slowRemaining > 0f) return;
            _slowFactor = 1f - Mathf.Clamp(percent, 0f, 0.9f);
            _slowRemaining = Mathf.Max(_slowRemaining, duration);
            if (!FrostFractured) return;
            if (!frostFracture)
            {
                frostFracture=EmberForge.Root(transform,"Frost fracture",Vector3.zero);
                for (int i=-1;i<=1;i++)
                {
                    var shard=EmberForge.Part(frostFracture,i*.21f,1.74f,0,.105f,i==0?.44f:.30f,0,EmberForge.Ice,5);
                    shard.localRotation=Quaternion.Euler(0,0,-i*28);
                }
            }
            frostFracture.gameObject.SetActive(true);
        }

        public void TakeDamage(int amount, Vector3 sourcePosition)
        {
            if (IsDead || amount <= 0) return;

            _health -= amount;
            GameEvents.RaiseEnemyDamaged(GetInstanceID(), amount);
            GameEvents.RaiseActorDamaged(ActorKind.Enemy, _health, _config.MaxHealth);

            if (_health <= 0f)
            {
                Die();
            }
        }

        private void Die()
        {
            _stateMachine.TryChange(EnemyState.Dead);
            EnemyRegistry.Unregister(this);
            if (_hero) _hero.Earn(_config.EnemyId,transform.position);
            GameEvents.RaiseEnemyKilled(GetInstanceID());
            GameEvents.RaiseActorDied(ActorKind.Enemy);
            GameEvents.RaiseGoldChanged(_config.GoldReward);

            if (_config.CrystalChancePercent > 0 && _config.CrystalAmount > 0)
            {
                int roll = Random.Range(0, 100);
                if (roll < _config.CrystalChancePercent)
                {
                    GameEvents.RaiseCrystalChanged(_config.CrystalAmount);
                }
            }

            var pool = EnemyPoolRegistry.GetPool();
            if (pool != null) pool.Release(this);
            else Destroy(gameObject);
        }

        private void LeakToBase()
        {
            // 漏怪：向基地发起增量伤害，由 BaseCore 结算并广播绝对血量。
            // 注意：必须广播 EnemyLeaked 让 WaveManager 递减存活计数，
            // 否则本波永远等不到清空，波次循环会永久阻塞（战斗软锁）。
            Debug.Log($"[EnemyActor] 漏怪：{_config.DisplayName} 抵达终点，对基地造成 {_config.BaseDamage} 点伤害。");
            GameEvents.RaiseEnemyLeaked(GetInstanceID());
            GameEvents.RaiseBaseDamage(_config.BaseDamage);
            var pool = EnemyPoolRegistry.GetPool();
            if (pool != null) pool.Release(this);
            else Destroy(gameObject);
        }

        private void MoveTowards(Vector3 target, float speed)
        {
            Vector3 direction = target - transform.position;
            direction.y = 0f;
            if (direction.sqrMagnitude < 0.0001f) return;

            float effectiveSpeed = speed * _slowFactor;
            FaceTowards(target);
            transform.position = Vector3.MoveTowards(transform.position,
                transform.position + direction, effectiveSpeed * Time.deltaTime);
        }

        private void FaceTowards(Vector3 target)
        {
            Vector3 direction = target - transform.position;
            direction.y = 0f;
            if (direction.sqrMagnitude < 0.0001f) return;
            transform.rotation = Quaternion.LookRotation(direction, Vector3.up);
        }

        private bool HasReached(Vector3 target)
        {
            Vector3 delta = target - transform.position;
            delta.y = 0f;
            return delta.sqrMagnitude <= 0.16f;
        }
    }
}
