using System.Collections;
using System.Collections.Generic;
using Game.Core;
using Game.Data;
using UnityEngine;

namespace Game.Gameplay
{
    /// <summary>
    /// 波次调度器：按关卡配置的波次表生成敌人，管理预告与结算。
    /// </summary>
    // @trace MECH-017, LEV-001, LEV-002, LEV-003
    public sealed class WaveManager : MonoBehaviour
    {
        [SerializeField] private LevelConfig _level;
        [SerializeField] private SimpleObjectPool _enemyPool;

        private Dictionary<string, EnemyConfig> _enemyConfigs = new Dictionary<string, EnemyConfig>();


        private int _currentWaveIndex = -1;
        private int _aliveEnemies;
        private bool _waveActive;
        private HeroController _hero;

        public LevelConfig Level => _level;
        public int CurrentWaveIndex => _currentWaveIndex;
        public int WaveCount => _level != null ? _level.WaveCount : 0;
        public bool WaveActive => _waveActive;
        public int AliveEnemyCount => _aliveEnemies;
        public int PendingEnemyCount { get; private set; }

        public void Initialize(LevelConfig level, SimpleObjectPool enemyPool, HeroController hero,
            Dictionary<string, EnemyConfig> enemyConfigs)
        {
            _level = level;
            _enemyPool = enemyPool;
            _hero = hero;
            _enemyConfigs = enemyConfigs ?? new Dictionary<string, EnemyConfig>();

            if (_enemyPool != null)
            {
                EnemyPoolRegistry.SetPool(_enemyPool);
                // 在关卡装配时准备栈顶敌人的外观，不激活、不注册、不发出生事件。
                if (_enemyPool.NextIdle is EnemyActor first && level && level.WaveCount > 0)
                {
                    var groups = level.Waves[0].Composition;
                    if (groups == null) return;
                    foreach (var group in groups)
                    {
                        if (group.Count <= 0 || !_enemyConfigs.TryGetValue(group.EnemyId, out var cfg) || !cfg) continue;
                        first.EnsureVisual(cfg);
                        break;
                    }
                }
            }
        }

        /// <summary>开始整关的波次循环。</summary>
        public float Preparation { get; private set; }
        public void CallNow(){
            if(Preparation<=0 || Time.timeScale<=0)return;
            GameEvents.RaiseGoldChanged(Mathf.Min(20,Mathf.CeilToInt(Preparation*2)));
            Preparation=0;
        }
        public void BeginLevel()
        {
            Debug.Log($"[WaveManager] BeginLevel：实例 {GetInstanceID()}，波次数 {(_level != null ? _level.WaveCount : 0)}。");
            _currentWaveIndex = -1;
            StartCoroutine(RunLevel());
        }

        private IEnumerator RunLevel()
        {
            if (_level == null) yield break;

            int waveCount = _level.WaveCount;
            for (int i = 0; i < waveCount; i++)
            {
                _currentWaveIndex = i;

                // 波次预告：提前 3 秒显示成分
                GameEvents.RaiseWavePreview(BuildPreviewText(i));
                GameEvents.RaiseBattleStateChanged(BattleState.WavePreview);
                Preparation=Mathf.Max(i==0?15f:7f,_level.WavePreviewSeconds);
                while(Preparation>0){yield return null;Preparation=Mathf.Max(0,Preparation-Time.deltaTime);}

                GameEvents.RaiseWaveStarted(0, i);
                GameEvents.RaiseBattleStateChanged(BattleState.Fighting);
                Debug.Log($"[WaveManager] 第 {i + 1}/{waveCount} 波开始：{BuildPreviewText(i)}");

                _waveActive = true;
                yield return SpawnWave(i);
                Debug.Log($"[WaveManager] 第 {i + 1}/{waveCount} 波生成完毕，待清空 {_aliveEnemies} 个。");

                // 等待本波全部敌人清空
                int waitFrames = 0;
                while (_aliveEnemies > 0)
                {
                    waitFrames++;
                    if (waitFrames % 120 == 0)
                    {
                        Diagnostics.LogVerbose($"[WaveManager] 第 {i + 1}/{waveCount} 波仍在等待：剩余 {_aliveEnemies} 个（已等待 {waitFrames} 帧）。");
                    }
                    yield return null;
                }

                _waveActive = false;
                GameEvents.RaiseWaveCleared(i);
                GameEvents.RaiseBattleStateChanged(BattleState.WaveSettled);
                Debug.Log($"[WaveManager] 第 {i + 1}/{waveCount} 波清空，进入结算。");

                // 波次结算奖励：30 + 10 × 波序号
                GameEvents.RaiseGoldChanged(30 + 10 * (i + 1));

                // 喘息窗：5 秒供玩家建造升级
                yield return new WaitForSeconds(1.2f);
            }

            Debug.Log("[WaveManager] 全部波次完成，判定胜利。");
            GameEvents.RaiseBattleStateChanged(BattleState.Victory);
        }

        private IEnumerator SpawnWave(int waveIndex)
        {
            var waves = _level.Waves;
            if (waveIndex < 0 || waveIndex >= waves.Length) yield break;

            var wave = waves[waveIndex];
            PendingEnemyCount = 0;
            if (wave.Composition == null) yield break;
            foreach (var group in wave.Composition)
                if (group.Count > 0 && _enemyConfigs.ContainsKey(group.EnemyId))
                    PendingEnemyCount += group.Count;

            foreach (var comp in wave.Composition)
            {
                if (!_enemyConfigs.TryGetValue(comp.EnemyId, out var config)) continue;

                for (int i = 0; i < comp.Count; i++)
                {
                    if (comp.FirstDelay > 0f && i == 0)
                    {
                        yield return new WaitForSeconds(comp.FirstDelay);
                    }

                    SpawnEnemy(config);
                    _aliveEnemies++;

                    // 只在后面还有敌人时等待，保留编队之间的间隔。
                    PendingEnemyCount--;
                    if (PendingEnemyCount > 0 && comp.SpawnInterval > 0f)
                    {
                        yield return new WaitForSeconds(comp.SpawnInterval);
                    }
                }
            }
        }

        public EnemyActor BeginTrial(Vector3 at)
        {
            if(!_enemyConfigs.TryGetValue("boss",out var config))return null;
            var boss=SpawnEnemy(config);
            boss.transform.position=at;
            boss.transform.LookAt(_hero.transform.position);
            boss.Boss.Trial=true;
            PendingEnemyCount=0;
            _aliveEnemies=1;
            _waveActive=true;
            return boss;
        }

        private EnemyActor SpawnEnemy(EnemyConfig config)
        {
            Vector3 spawn = _level.GetSpawnPoint();
            EnemyActor enemy = null;

            if (_enemyPool != null)
            {
                enemy = _enemyPool.Get(spawn, Quaternion.identity) as EnemyActor;
            }

            if (enemy == null)
            {
                var go = new GameObject($"Enemy_{config.EnemyId}");
                go.transform.position = spawn;
                enemy = go.AddComponent<EnemyActor>();
            }

            enemy.Initialize(config, _level.PathPoints, _hero);

            return enemy;
        }

        /// <summary>敌人死亡或漏怪时递减计数。</summary>
        public void NotifyEnemyRemoved()
        {
            _aliveEnemies = Mathf.Max(0, _aliveEnemies - 1);
            Diagnostics.LogVerbose($"[WaveManager] 减少存活计数 → {_aliveEnemies}（波次 {_currentWaveIndex + 1}）。");
        }

        private string BuildPreviewText(int waveIndex)
        {
            var waves = _level.Waves;
            if (waveIndex < 0 || waveIndex >= waves.Length) return string.Empty;

            var wave = waves[waveIndex];
            var parts = new List<string>();
            if (wave.Composition != null)
            {
                foreach (var comp in wave.Composition)
                {
                    if (!_enemyConfigs.TryGetValue(comp.EnemyId, out var config)) continue;
                    parts.Add($"{config.DisplayName} × {comp.Count}");
                }
            }

            string label = wave.IsBoss ? "【首领波】" : (wave.IsBreather ? "【喘息波】" : string.Empty);
            return $"{label}下一波 {waveIndex + 1}/{WaveCount}：{string.Join("、", parts)}";
        }

        private void OnEnable()
        {
            GameEvents.EnemyKilled += OnEnemyKilled;
            GameEvents.EnemyLeaked += OnEnemyLeaked;
        }

        private void OnDisable()
        {
            GameEvents.EnemyKilled -= OnEnemyKilled;
            GameEvents.EnemyLeaked -= OnEnemyLeaked;
        }

        private void OnEnemyKilled(int enemyId)
        {
            NotifyEnemyRemoved();
        }

        /// <summary>漏怪同样要让本波存活计数递减，否则波次循环会永久等待。</summary>
        private void OnEnemyLeaked(int enemyId)
        {
            NotifyEnemyRemoved();
        }
    }
}