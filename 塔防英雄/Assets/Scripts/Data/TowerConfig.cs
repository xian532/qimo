using UnityEngine;

namespace Game.Data
{
    /// <summary>
    /// 塔配置。策划案 8.2 节的塔数值表：三种塔 × 三级成长，数值全部在资产里。
    /// </summary>
    // @trace NUM-002
    [CreateAssetMenu(fileName = "TowerConfig", menuName = "EmberWatch/Tower Config")]
    public sealed class TowerConfig : ScriptableObject
    {
        public enum TowerKind
        {
            Arrow,
            Cannon,
            Frost
        }

        [Header("标识")]
        [SerializeField] private string _towerId = "arrow";
        [SerializeField] private string _displayName = "箭塔";
        [SerializeField] private TowerKind _kind = TowerKind.Arrow;

        [Header("经济")]
        [SerializeField] private int _buildCost = 100;

        [Header("战斗属性")]
        [SerializeField] private float _damageBase = 12f;
        [SerializeField] private float _attackInterval = 1.0f;
        [SerializeField] private float _attackRange = 8.0f;
        [SerializeField] private int _maxLevel = 3;

        [Header("特性")]
        [Tooltip("炮塔：溅射半径，0 表示无溅射")]
        [SerializeField] private float _splashRadius = 0f;
        [Tooltip("炮塔：溅射边缘伤害比例")]
        [SerializeField] private float _splashFallbackRatio = 0.5f;
        [Tooltip("冰霜塔：减速比例")]
        [SerializeField] private float _slowPercent = 0f;
        [Tooltip("冰霜塔：减速持续时间")]
        [SerializeField] private float _slowDuration = 1.5f;

        [Header("外观")]
        [SerializeField] private Vector3 _visualScale = new Vector3(1f, 2f, 1f);
        [SerializeField] private Color _bodyColor = new Color(0.29f, 0.44f, 0.65f);

        public string TowerId => _towerId;
        public string DisplayName => _displayName;
        public TowerKind Kind => _kind;
        public int BuildCost => _buildCost;
        public float DamageBase => _damageBase;
        public float AttackInterval => _attackInterval;
        public float AttackRange => _attackRange;
        public int MaxLevel => _maxLevel;
        public float SplashRadius => _splashRadius;
        public float SplashFallbackRatio => _splashFallbackRatio;
        public float SlowPercent => _slowPercent;
        public float SlowDuration => _slowDuration;
        public Vector3 VisualScale => _visualScale;
        public Color BodyColor => _bodyColor;

        /// <summary>装配用：写入整张塔数值表。仅由编辑器生成数据资产时调用。</summary>
        public void Configure(string towerId, string displayName, TowerKind kind, int buildCost,
            float damageBase, float attackInterval, float attackRange, int maxLevel,
            float splashRadius, float splashFallbackRatio, float slowPercent, float slowDuration,
            Vector3 visualScale, Color bodyColor)
        {
            _towerId = towerId;
            _displayName = displayName;
            _kind = kind;
            _buildCost = buildCost;
            _damageBase = damageBase;
            _attackInterval = attackInterval;
            _attackRange = attackRange;
            _maxLevel = maxLevel;
            _splashRadius = splashRadius;
            _splashFallbackRatio = splashFallbackRatio;
            _slowPercent = slowPercent;
            _slowDuration = slowDuration;
            _visualScale = visualScale;
            _bodyColor = bodyColor;
            OnValidate();
        }

        /// <summary>升级费用：基础造价 × 0.9 × (当前等级 − 1)。</summary>
        public int GetUpgradeCost(int currentLevel)
        {
            return Mathf.RoundToInt(_buildCost * 0.9f * Mathf.Max(0, currentLevel - 1));
        }

        /// <summary>指定等级的伤害倍率：L1 = 1.0，L2 = 1.5，L3 = 2.2。</summary>
        public float GetDamageRatio(int level)
        {
            switch (Mathf.Clamp(level, 1, _maxLevel))
            {
                case 1: return 1.0f;
                case 2: return 1.5f;
                default: return 2.2f;
            }
        }

        /// <summary>指定等级的攻击间隔倍率：L1 = 1.0，L2 = 0.9，L3 = 0.8。</summary>
        public float GetIntervalRatio(int level)
        {
            switch (Mathf.Clamp(level, 1, _maxLevel))
            {
                case 1: return 1.0f;
                case 2: return 0.9f;
                default: return 0.8f;
            }
        }

        public float GetDamageAtLevel(int level) => _damageBase * GetDamageRatio(level);
        public float GetIntervalAtLevel(int level) => _attackInterval * GetIntervalRatio(level);

        /// <summary>该等级下的理论 DPS，用于策划案 8.2 节的复算。</summary>
        public float GetDpsAtLevel(int level) => GetDamageAtLevel(level) / Mathf.Max(0.01f, GetIntervalAtLevel(level));

        private void OnValidate()
        {
            _buildCost = Mathf.Max(0, _buildCost);
            _damageBase = Mathf.Max(0.01f, _damageBase);
            _attackInterval = Mathf.Max(0.05f, _attackInterval);
            _attackRange = Mathf.Max(0.5f, _attackRange);
            _maxLevel = Mathf.Clamp(_maxLevel, 1, 3);
            _splashRadius = Mathf.Max(0f, _splashRadius);
            _splashFallbackRatio = Mathf.Clamp(_splashFallbackRatio, 0f, 1f);
            _slowPercent = Mathf.Clamp(_slowPercent, 0f, 0.9f);
            _slowDuration = Mathf.Max(0f, _slowDuration);

            if (string.IsNullOrWhiteSpace(_towerId))
            {
                Debug.LogWarning("[TowerConfig] towerId is empty on " + name);
            }
        }
    }
}
