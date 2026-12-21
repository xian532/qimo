using UnityEngine;

namespace Game.Data
{
    /// <summary>
    /// 敌人配置。策划案 8.6 节的敌人四类属性表，数据全部落在资产里，玩法脚本不写死数字。
    /// </summary>
    // @trace NUM-006
    [CreateAssetMenu(fileName = "EnemyConfig", menuName = "EmberWatch/Enemy Config")]
    public sealed class EnemyConfig : ScriptableObject
    {
        [Header("标识")]
        [SerializeField] private string _enemyId = "grunt";
        [SerializeField] private string _displayName = "小怪";

        [Header("战斗属性")]
        [SerializeField] private int _maxHealth = 60;
        [SerializeField] private float _moveSpeed = 2.0f;
        [SerializeField] private float _armor = 0f;
        [SerializeField] private int _attackDamage = 8;
        [SerializeField] private float _attackInterval = 1.0f;
        [SerializeField] private float _attackRange = 1.2f;

        [Header("经济与惩罚")]
        [SerializeField] private int _goldReward = 5;
        [SerializeField] private int _crystalChancePercent = 0;
        [SerializeField] private int _crystalAmount = 0;
        [SerializeField] private int _baseDamage = 1;

        [Header("AI 行为")]
        [Tooltip("追击英雄的仇恨半径，0 表示不追击")]
        [SerializeField] private float _aggroRadius = 0f;
        [Tooltip("低血量逃跑的血线比例")]
        [SerializeField] private float _fleeHealthRatio = 0f;
        [Tooltip("逃跑时脱离路径的距离")]
        [SerializeField] private float _fleeDistance = 6f;

        [Header("外观")]
        [SerializeField] private Vector3 _visualScale = Vector3.one;
        [SerializeField] private Color _bodyColor = new Color(0.29f, 0.44f, 0.65f);

        public string EnemyId => _enemyId;
        public string DisplayName => _displayName;
        public int MaxHealth => _maxHealth;
        public float MoveSpeed => _moveSpeed;
        public float Armor => _armor;
        public int AttackDamage => _attackDamage;
        public float AttackInterval => _attackInterval;
        public float AttackRange => _attackRange;
        public int GoldReward => _goldReward;
        public int CrystalChancePercent => _crystalChancePercent;
        public int CrystalAmount => _crystalAmount;
        public int BaseDamage => _baseDamage;
        public float AggroRadius => _aggroRadius;
        public float FleeHealthRatio => _fleeHealthRatio;
        public float FleeDistance => _fleeDistance;
        public Vector3 VisualScale => _visualScale;
        public Color BodyColor => _bodyColor;

        /// <summary>威胁值：T = HP × 移动速度 ÷ 10，用于关卡难度波形复算。</summary>
        public float ThreatValue => _maxHealth * _moveSpeed / 10f;

        /// <summary>装配用：写入整张敌人数值表。仅由编辑器生成数据资产时调用。</summary>
        public void Configure(string enemyId, string displayName, int maxHealth, float moveSpeed, float armor,
            int attackDamage, float attackInterval, float attackRange, int goldReward,
            int crystalChancePercent, int crystalAmount, int baseDamage,
            float aggroRadius, float fleeHealthRatio, float fleeDistance,
            Vector3 visualScale, Color bodyColor)
        {
            _enemyId = enemyId;
            _displayName = displayName;
            _maxHealth = maxHealth;
            _moveSpeed = moveSpeed;
            _armor = armor;
            _attackDamage = attackDamage;
            _attackInterval = attackInterval;
            _attackRange = attackRange;
            _goldReward = goldReward;
            _crystalChancePercent = crystalChancePercent;
            _crystalAmount = crystalAmount;
            _baseDamage = baseDamage;
            _aggroRadius = aggroRadius;
            _fleeHealthRatio = fleeHealthRatio;
            _fleeDistance = fleeDistance;
            _visualScale = visualScale;
            _bodyColor = bodyColor;
            OnValidate();
        }

        private void OnValidate()
        {
            _maxHealth = Mathf.Max(1, _maxHealth);
            _moveSpeed = Mathf.Max(0.1f, _moveSpeed);
            _armor = Mathf.Max(0f, _armor);
            _attackDamage = Mathf.Max(0, _attackDamage);
            _attackInterval = Mathf.Max(0.05f, _attackInterval);
            _goldReward = Mathf.Max(0, _goldReward);
            _crystalChancePercent = Mathf.Clamp(_crystalChancePercent, 0, 100);
            _crystalAmount = Mathf.Max(0, _crystalAmount);
            _baseDamage = Mathf.Max(0, _baseDamage);
            _aggroRadius = Mathf.Max(0f, _aggroRadius);
            _fleeHealthRatio = Mathf.Clamp(_fleeHealthRatio, 0f, 0.9f);

            if (string.IsNullOrWhiteSpace(_enemyId))
            {
                Debug.LogWarning("[EnemyConfig] enemyId is empty on " + name);
            }
        }
    }
}
