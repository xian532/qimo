using System.Collections.Generic;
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
        private readonly List<EnemyActor> _splashBuffer = new List<EnemyActor>();
        private int _health;
        private int _maxHealth = BaseDurability;

        /// <summary>塔的基础耐久。策划案未定义塔耐久，此处按「避免敌人卡死」的实现补全规则取值。</summary>
        private const int BaseDurability = 100;
        private const float DurabilityPerLevel = 1.5f;

        public TowerConfig Config => _config;
        public int Level => _level;
        public int Health => _health;
        public int MaxHealth => _maxHealth;
        public bool IsAlive => _config != null && _health > 0;
        public float AttackSpeedMultiplier => _attackSpeedMultiplier;

        /// <summary>所属插槽：塔被摧毁时通知插槽清空，允许玩家重建。</summary>
        public BuildSlot OwnerSlot { get; set; }

        public void Initialize(TowerConfig config)
        {
            _config = config;
            _level = 1;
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

        /// <summary>敌人攻击塔时调用（M-11：进入塔射程即停下打塔）。耐久归零则塔被摧毁。</summary>
        public void TakeDamage(int amount)
        {
            if (!IsAlive) return;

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

            if (_attackSpeedBuffRemaining > 0f)
            {
                _attackSpeedBuffRemaining -= Time.deltaTime;
                if (_attackSpeedBuffRemaining <= 0f) _attackSpeedMultiplier = 1f;
            }

            _cooldown -= Time.deltaTime * _attackSpeedMultiplier;
            if (_cooldown > 0f) return;

            var target = EnemyRegistry.FindNearest(transform.position, _config.AttackRange);
            if (target == null) return; // 无目标不空转

            _cooldown = _config.GetIntervalAtLevel(_level);
            Fire(target);
        }

        private void Fire(EnemyActor target)
        {
            Vector3 dest=target.transform.position+Vector3.up*(target.Config.VisualScale.y*.58f);
            var bolt=Game.Art.EmberForge.Part(transform,0,0,0,.09f,.53f,.3f,
                _config.SplashRadius>0?Game.Art.EmberForge.Fire:_config.SlowPercent>0?Game.Art.EmberForge.Ice:0xFFDC6B,5);
            Vector3 muzzle=transform.position+Vector3.up*(_config.VisualScale.y+1.18f);
            StartCoroutine(Flash(bolt,muzzle,dest,_config.SplashRadius>0));
            float damage = _config.GetDamageAtLevel(_level);
            int finalDamage = DamageResolver.Resolve(damage, 1f, 0f, 1f, target.Armor);

            if (_config.SplashRadius > 0f)
            {
                GameEvents.RaiseSplashEffect(target.transform.position, _config.SplashRadius);
                EnemyRegistry.FindWithin(target.transform.position, _config.SplashRadius, _splashBuffer);
                foreach (var enemy in _splashBuffer)
                {
                    float distance = Vector3.Distance(enemy.transform.position, target.transform.position);
                    int splashDamage = DamageResolver.ResolveSplash(
                        damage, 1f, 0f, 1f, enemy.Armor, distance, _config.SplashRadius, _config.SplashFallbackRatio);
                    enemy.TakeDamage(splashDamage, transform.position);
                }
            }
            else
            {
                
                target.TakeDamage(finalDamage, transform.position);
            }

            if (_config.SlowPercent > 0f)
            {
                GameEvents.RaiseIceEffect(target.transform.position, _config.AttackRange);
                target.ApplySlow(_config.SlowPercent, _config.SlowDuration);
            }
        }

        /// <summary>升级到下一级。返回升级费用；已满级返回 -1。</summary>
        private System.Collections.IEnumerator Flash(Transform spark,Vector3 from,Vector3 to,bool arc)
        {
            for(float a=0;a<1;a+=Time.deltaTime/.16f){
                spark.position=Vector3.Lerp(from,to,a)+Vector3.up*(arc?4*a*(1-a):0);
                spark.up=(to-from).normalized;
                yield return null;
            }
            Destroy(spark.gameObject);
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
            Game.Art.EmberForge.Part(transform,0,.32f+(_level-2)*.21f,0,.81f,.09f,1,Game.Art.EmberForge.Gold);
            RefreshDurability();
            GameEvents.RaiseTowerUpgraded(_config.TowerId);
        }

        /// <summary>共鸣水晶触发：全场塔攻速 +30%，持续 10 秒。</summary>
        public void ApplyResonanceBuff(float duration)
        {
            _attackSpeedMultiplier = 1.3f;
            _attackSpeedBuffRemaining = Mathf.Max(_attackSpeedBuffRemaining, duration);
        }
    }
}
