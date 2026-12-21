using System;
using System.Collections.Generic;
using UnityEngine;

namespace Game.Data
{
    /// <summary>一波敌人的组成配置。</summary>
    [Serializable]
    public sealed class WaveComposition
    {
        [SerializeField] private string _enemyId = "grunt";
        [SerializeField] private int _count = 6;
        [SerializeField] private float _spawnInterval = 0.8f;
        [SerializeField] private float _firstDelay = 0f;

        public string EnemyId => _enemyId;
        public int Count => _count;
        public float SpawnInterval => _spawnInterval;
        public float FirstDelay => _firstDelay;

        public WaveComposition() { }

        public WaveComposition(string enemyId, int count, float spawnInterval, float firstDelay)
        {
            _enemyId = enemyId;
            _count = count;
            _spawnInterval = spawnInterval;
            _firstDelay = firstDelay;
        }
    }

    /// <summary>单波配置。</summary>
    [Serializable]
    public sealed class WaveDefinition
    {
        [SerializeField] private string _label = "W1";
        [SerializeField] private WaveComposition[] _composition = Array.Empty<WaveComposition>();
        [SerializeField] private bool _isBreather = false;
        [SerializeField] private bool _isBoss = false;

        public string Label => _label;
        public WaveComposition[] Composition => _composition;
        public bool IsBreather => _isBreather;
        public bool IsBoss => _isBoss;

        public WaveDefinition() { }

        public WaveDefinition(string label, WaveComposition[] composition, bool isBreather, bool isBoss)
        {
            _label = label;
            _composition = composition ?? Array.Empty<WaveComposition>();
            _isBreather = isBreather;
            _isBoss = isBoss;
        }
    }

    /// <summary>
    /// 关卡配置：路径 waypoints、塔插槽、基地位置、敌人出生点、波次表。
    /// </summary>
    // @trace LEV-001, LEV-002, LEV-003, LEV-004
    [CreateAssetMenu(fileName = "LevelConfig", menuName = "EmberWatch/Level Config")]
    public sealed class LevelConfig : ScriptableObject
    {
        [Header("标识")]
        [SerializeField] private string _levelId = "L1";
        [SerializeField] private string _displayName = "余烬前哨";

        [Header("布局")]
        [SerializeField] private Vector3[] _pathPoints = Array.Empty<Vector3>();
        [SerializeField] private Vector3[] _buildSlots = Array.Empty<Vector3>();
        [SerializeField] private Vector3 _basePosition = new Vector3(0f, 0f, 0f);
        [SerializeField] private Vector3 _heroSpawnPosition = new Vector3(0f, 0f, 0f);
        [SerializeField] private float _groundSize = 36f;

        [Header("规则")]
        [SerializeField] private int _baseMaxHealth = 20;
        [SerializeField] private int _startingGold = 220;
        [SerializeField] private float _wavePreviewSeconds = 3f;

        [Header("波次表")]
        [SerializeField] private WaveDefinition[] _waves = Array.Empty<WaveDefinition>();

        public string LevelId => _levelId;
        public string DisplayName => _displayName;
        public Vector3[] PathPoints => _pathPoints;
        public Vector3[] BuildSlots => _buildSlots;
        public Vector3 BasePosition => _basePosition;
        public Vector3 HeroSpawnPosition => _heroSpawnPosition;
        public float GroundSize => _groundSize;
        public int BaseMaxHealth => _baseMaxHealth;
        public int StartingGold => _startingGold;
        public float WavePreviewSeconds => _wavePreviewSeconds;
        public WaveDefinition[] Waves => _waves;
        public int WaveCount => _waves?.Length ?? 0;

        public Vector3 GetSpawnPoint() => _pathPoints.Length > 0 ? _pathPoints[0] : Vector3.zero;

        /// <summary>
        /// 复算该关的难度波形，返回每波的总威胁值与难度系数 D。
        /// D = 该波总威胁值 ÷ 首波总威胁值（策划案 7.2 节口径）。
        /// </summary>
        public List<float> ComputeThreatValues(Func<string, Data.EnemyConfig> enemyLookup)
        {
            var result = new List<float>();
            if (_waves == null || enemyLookup == null) return result;

            foreach (var wave in _waves)
            {
                float total = 0f;
                if (wave.Composition != null)
                {
                    foreach (var comp in wave.Composition)
                    {
                        var cfg = enemyLookup(comp.EnemyId);
                        if (cfg == null) continue;
                        total += cfg.ThreatValue * comp.Count;
                    }
                }
                result.Add(total);
            }
            return result;
        }

        private void OnValidate()
        {
            _baseMaxHealth = Mathf.Max(1, _baseMaxHealth);
            _startingGold = Mathf.Max(0, _startingGold);
            _wavePreviewSeconds = Mathf.Max(0f, _wavePreviewSeconds);
            _groundSize = Mathf.Max(10f, _groundSize);

            if (_pathPoints == null || _pathPoints.Length < 2)
            {
                Debug.LogWarning("[LevelConfig] pathPoints needs at least 2 points on " + name);
            }
            if (string.IsNullOrWhiteSpace(_levelId))
            {
                Debug.LogWarning("[LevelConfig] levelId is empty on " + name);
            }
        }

        /// <summary>装配用：写入整张关卡数据。仅由编辑器生成数据资产时调用。</summary>
        public void Configure(string levelId, string displayName, Vector3[] pathPoints, Vector3[] buildSlots,
            Vector3 basePosition, Vector3 heroSpawnPosition, float groundSize,
            int baseMaxHealth, int startingGold, float wavePreviewSeconds, WaveDefinition[] waves)
        {
            _levelId = levelId;
            _displayName = displayName;
            _pathPoints = pathPoints ?? Array.Empty<Vector3>();
            _buildSlots = buildSlots ?? Array.Empty<Vector3>();
            _basePosition = basePosition;
            _heroSpawnPosition = heroSpawnPosition;
            _groundSize = groundSize;
            _baseMaxHealth = baseMaxHealth;
            _startingGold = startingGold;
            _wavePreviewSeconds = wavePreviewSeconds;
            _waves = waves ?? Array.Empty<WaveDefinition>();
            OnValidate();
        }

        /// <summary>
        /// 跨关卡统一的难度系数 D = 该波总威胁值 ÷ 72.0（L1 首波总威胁值，策划案 §7.2 口径）。
        /// 注意：与 <see cref="ComputeThreatValues"/> 不同，这里使用全局基准而非本关首波，
        /// 这样 L1/L2/L3 的难度可以直接横向比较。
        /// </summary>
        public List<float> ComputeDifficultyRatios(Func<string, EnemyConfig> enemyLookup)
        {
            var result = new List<float>();
            if (_waves == null || enemyLookup == null) return result;

            foreach (var wave in _waves)
            {
                float total = 0f;
                if (wave.Composition != null)
                {
                    foreach (var comp in wave.Composition)
                    {
                        var cfg = enemyLookup(comp.EnemyId);
                        if (cfg == null) continue;
                        total += cfg.ThreatValue * comp.Count;
                    }
                }
                result.Add(total / ContentTables.DifficultyBaseline);
            }
            return result;
        }
    }
}
