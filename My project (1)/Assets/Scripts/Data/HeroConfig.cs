using System;
using UnityEngine;

namespace Game.Data
{
    /// <summary>
    /// 英雄配置。策划案 8.3 节：生命、移速、普攻、技能三级成长与复活时间。
    /// </summary>
    // @trace MECH-001, MECH-002, MECH-003, MECH-004, MECH-005, MECH-006
    [CreateAssetMenu(fileName = "HeroConfig", menuName = "EmberWatch/Hero Config")]
    public sealed class HeroConfig : ScriptableObject
    {
        [Serializable]
        public sealed class AbilityLevel
        {
            [SerializeField] private float _radius = 2.5f;
            [SerializeField] private float _damage = 22f;
            [SerializeField] private float _cooldown = 8f;
            [SerializeField] private int _crystalCost = 0;
            [SerializeField] private float _duration = 0f;

            public float Radius => _radius;
            public float Damage => _damage;
            public float Cooldown => _cooldown;
            public int CrystalCost => _crystalCost;
            public float Duration => _duration;

            public AbilityLevel() { }

            public AbilityLevel(float radius, float damage, float cooldown, int crystalCost, float duration)
            {
                _radius = radius;
                _damage = damage;
                _cooldown = cooldown;
                _crystalCost = crystalCost;
                _duration = duration;
            }
        }

        [Header("生命与移动")]
        [SerializeField] private int _maxHealth = 200;
        [SerializeField] private float _moveSpeed = 5.5f;
        [SerializeField] private float _turnSpeedDegrees = 720f;
        [SerializeField] private float _knockbackSpeed = 7.0f;
        [SerializeField] private float _regenDelay = 4f;
        [SerializeField] private float _regenPerSecond = 3f;
        [SerializeField] private float _hitStunSeconds = 0.15f;
        [SerializeField] private float _respawnSeconds = 5f;

        [Header("普攻")]
        [SerializeField] private float _attackDamage = 16f;
        [SerializeField] private float _attackInterval = 0.6f;
        [SerializeField] private float _attackRange = 2.2f;

        [Header("技能 Q：裂地冲击")]
        [SerializeField] private AbilityLevel[] _novaLevels =
        {
            new AbilityLevel(2.5f, 22f, 8f, 0, 0f),
            new AbilityLevel(3.2f, 30f, 8f, 6, 0f),
            new AbilityLevel(3.8f, 38f, 6.5f, 12, 0f)
        };

        [HideInInspector] // Preserve serialized data from legacy hero assets.
        [SerializeField] private AbilityLevel[] _bulwarkLevels =
        {
            new AbilityLevel(0f, 0f, 20f, 0, 4f),
            new AbilityLevel(0f, 0f, 20f, 8, 4f),
            new AbilityLevel(0f, 0f, 18f, 14, 5f)
        };

        [Header("被动：守望光环")]
        [SerializeField] private float _auraRadius = 6f;
        [SerializeField] private float _auraAttackReduction = 0.15f;

        [Header("外观")]
        [SerializeField] private Vector3 _visualScale = new Vector3(0.9f, 1.8f, 0.9f);
        [SerializeField] private Color _bodyColor = new Color(0.91f, 0.51f, 0.23f);

        public int MaxHealth => _maxHealth;
        public float MoveSpeed => _moveSpeed;
        public float TurnSpeedDegrees => _turnSpeedDegrees;
        public float KnockbackSpeed => _knockbackSpeed;
        public float RegenDelay => _regenDelay;
        public float RegenPerSecond => _regenPerSecond;
        public float HitStunSeconds => _hitStunSeconds;
        public float RespawnSeconds => _respawnSeconds;
        public float AttackDamage => _attackDamage;
        public float AttackInterval => _attackInterval;
        public float AttackRange => _attackRange;
        public float AuraRadius => _auraRadius;
        public float AuraAttackReduction => _auraAttackReduction;
        public Vector3 VisualScale => _visualScale;
        public Color BodyColor => _bodyColor;

        /// <summary>装配用：写入英雄数值表与技能三级成长。仅由编辑器生成数据资产时调用。</summary>
        public void Configure(int maxHealth, float moveSpeed, float turnSpeedDegrees, float knockbackSpeed,
            float regenDelay, float regenPerSecond, float hitStunSeconds, float respawnSeconds,
            float attackDamage, float attackInterval, float attackRange,
            float auraRadius, float auraAttackReduction,
            AbilityLevel[] novaLevels, AbilityLevel[] bulwarkLevels,
            Vector3 visualScale, Color bodyColor)
        {
            _maxHealth = maxHealth;
            _moveSpeed = moveSpeed;
            _turnSpeedDegrees = turnSpeedDegrees;
            _knockbackSpeed = knockbackSpeed;
            _regenDelay = regenDelay;
            _regenPerSecond = regenPerSecond;
            _hitStunSeconds = hitStunSeconds;
            _respawnSeconds = respawnSeconds;
            _attackDamage = attackDamage;
            _attackInterval = attackInterval;
            _attackRange = attackRange;
            _auraRadius = auraRadius;
            _auraAttackReduction = auraAttackReduction;
            _novaLevels = novaLevels;
            _bulwarkLevels = bulwarkLevels;
            _visualScale = visualScale;
            _bodyColor = bodyColor;
            OnValidate();
        }

        /// <summary>取指定技能在指定等级的数据；等级超界时钳制到有效范围。</summary>
        public AbilityLevel GetAbilityLevel(AbilityKind kind, int level)
        {
            AbilityLevel[] source = kind == AbilityKind.Nova ? _novaLevels : _bulwarkLevels;
            if (source == null || source.Length == 0)
            {
                return new AbilityLevel();
            }

            int index = Mathf.Clamp(level - 1, 0, source.Length - 1);
            return source[index];
        }

        /// <summary>技能最高等级（策划案：Nova 三级 / Bulwark 三级）。</summary>
        public int GetMaxAbilityLevel(AbilityKind kind)
        {
            AbilityLevel[] source = kind == AbilityKind.Nova ? _novaLevels : _bulwarkLevels;
            if (source == null || source.Length == 0) return 1;
            return source.Length;
        }

        /// <summary>升到下一级所需的晶石；已满级返回 -1 表示不可升级。</summary>
        public int GetUpgradeCost(AbilityKind kind, int currentLevel)
        {
            int maxLevel = kind == AbilityKind.Nova ? _novaLevels.Length : _bulwarkLevels.Length;
            if (currentLevel >= maxLevel) return -1;
            return GetAbilityLevel(kind, currentLevel + 1).CrystalCost;
        }

        private void OnValidate()
        {
            _maxHealth = Mathf.Max(1, _maxHealth);
            _moveSpeed = Mathf.Max(0.1f, _moveSpeed);
            _turnSpeedDegrees = Mathf.Max(1f, _turnSpeedDegrees);
            _knockbackSpeed = Mathf.Max(_moveSpeed, _knockbackSpeed);
            _regenDelay = Mathf.Max(0f, _regenDelay);
            _regenPerSecond = Mathf.Max(0f, _regenPerSecond);
            _hitStunSeconds = Mathf.Max(0f, _hitStunSeconds);
            _respawnSeconds = Mathf.Max(0.5f, _respawnSeconds);
            _attackDamage = Mathf.Max(0f, _attackDamage);
            _attackInterval = Mathf.Max(0.05f, _attackInterval);
            _attackRange = Mathf.Max(0.1f, _attackRange);
            _auraRadius = Mathf.Max(0f, _auraRadius);
            _auraAttackReduction = Mathf.Clamp(_auraAttackReduction, 0f, 0.9f);
        }
    }

    public enum AbilityKind
    {
        Nova,
        Bulwark
    }
}
