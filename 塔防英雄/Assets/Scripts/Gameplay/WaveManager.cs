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
    public sealed partial class WaveManager : MonoBehaviour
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
        // 在开战时决定两场不同的奇遇，查看预告或从暂停返回都不会重新抽取。
        enum Encounter { None, Supplies, Tailwind, Frost }
        Encounter first,second;
        static bool EliteWave(int index)=>index==3 || index==5;
        Encounter EventAt(int index)=>index==2?first:index==4?second:Encounter.None;
        public string NextWaveNotice=>Notice(_currentWaveIndex+1);
        public string CurrentNotice=>Notice(_currentWaveIndex);
        string Notice(int index)
        {
            if (_level && index >= 0 && index < WaveCount && _level.Waves[index].IsBoss)
            {
                var form = BossRoster.ForLevel(_level.LevelId);
                return BossRoster.Name(form) + "    ·    " + BossRoster.Brief(form) + (EliteWave(index) ? "    /    金冠先锋同行" : "");
            }
            if(EliteWave(index))return "金冠先锋    ·    精英生命翻倍，攻击 +50%，击败额外获得 30 金币";
            switch(EventAt(index))
            {
                case Encounter.Supplies:return "奇遇   军需车    ·    布防开始时获得 50 金币";
                case Encounter.Tailwind:return "奇遇   战歌    ·    开波时在场的塔攻速 +30%，持续 12 秒";
                case Encounter.Frost:return "奇遇   霜风    ·    前 6 名敌人入场时减速 45%，持续 4 秒";
                default:return "";
            }
        }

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
            var random=new System.Random(System.Guid.NewGuid().GetHashCode());
            first=(Encounter)random.Next(1,4);
            second=(Encounter)(1+((int)first+random.Next(2))%3);
            StartCoroutine(RunLevel());
        }

        private IEnumerator RunLevel()
        {
            if (_level == null) yield break;

            int waveCount = _level.WaveCount;
            for (int i = 0; i < waveCount; i++)
            {
                _currentWaveIndex = i;

                // 整备期到账，玩家可以在提前开波前使用补给。
                var encounter=EventAt(i);
                if(encounter==Encounter.Supplies)GameEvents.RaiseGoldChanged(50);
                if(encounter!=Encounter.None)Debug.Log($"[Encounter] 第 {i+1} 波  {encounter}");
                GameEvents.RaiseWavePreview(BuildPreviewText(i));
                GameEvents.RaiseBattleStateChanged(BattleState.WavePreview);
                Preparation=Mathf.Max(i==0?15f:7f,_level.WavePreviewSeconds);
                while(Preparation>0){yield return null;Preparation=Mathf.Max(0,Preparation-Time.deltaTime);}

                if(encounter==Encounter.Tailwind)
                    foreach(var tower in TowerRegistry.All)
                        if(tower && tower.IsAlive)tower.ApplyResonanceBuff(12f);
                GameEvents.RaiseWaveStarted(0, i);
                GameEvents.RaiseBattleStateChanged(BattleState.Fighting);
                Debug.Log($"[WaveManager] 第 {i + 1}/{waveCount} 波开始：{BuildPreviewText(i)}");

                _waveActive = true;
                yield return SpawnWave(i);
                Debug.Log($"[WaveManager] 第 {i + 1}/{waveCount} 波生成完毕，待清空 {_aliveEnemies} 个。");

                // 等待本波全部敌人清空
                int waitFrames = 0;
                // 玩家已暂停或打开成长页时，先保留结算，避免覆盖当前界面。
                while (_aliveEnemies > 0 || Time.timeScale<=0f)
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

                // 选完强化再进入下一波准备，最后一波直接结算。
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

            bool elitePending=EliteWave(waveIndex);
            int slowed=EventAt(waveIndex)==Encounter.Frost ? 6 : 0;
            foreach (var comp in wave.Composition)
            {
                if (!_enemyConfigs.TryGetValue(comp.EnemyId, out var config)) continue;

                for (int i = 0; i < comp.Count; i++)
                {
                    if (comp.FirstDelay > 0f && i == 0)
                    {
                        yield return new WaitForSeconds(comp.FirstDelay);
                    }

                    bool elite=elitePending && config.EnemyId!="boss";
                    var enemy=SpawnEnemy(config,elite);
                    if(elite)
                    {
                        elitePending=false;
                        Debug.Log($"[Elite] 第 {waveIndex+1} 波  {config.DisplayName} 生命 {enemy.MaxHealth}");
                    }
                    if(slowed>0)
                    {
                        slowed--;
                        enemy.ApplySlow(.45f,4f);
                        GameEvents.RaiseIceEffect(enemy.transform.position,1.2f);
                    }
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
            var boss=SpawnFromPool(config, false, BossForm.Lord);
            boss.transform.position=at;
            boss.transform.LookAt(_hero.transform.position);
            boss.Boss.Trial=true;
            PendingEnemyCount=0;
            _aliveEnemies=1;
            _waveActive=true;
            return boss;
        }

        private EnemyActor SpawnEnemy(EnemyConfig config,bool elite=false)
        {
            var form = config.EnemyId == "boss" ? BossRoster.ForLevel(_level.LevelId) : BossForm.Lord;
            return SpawnFromPool(config, elite, form);
        }

        private EnemyActor SpawnFromPool(EnemyConfig config, bool elite, BossForm form, Vector3? at = null, EnemyActor owner = null)
        {
            Vector3 spawn = at ?? _level.GetSpawnPoint();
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

            enemy.Initialize(config, _level.PathPoints, _hero, elite, form, owner);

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
                    string name = config.EnemyId == "boss" ? BossRoster.Name(BossRoster.ForLevel(_level.LevelId)) : config.DisplayName;
                    parts.Add($"{name} × {comp.Count}");
                }
            }

            string label = wave.IsBoss ? "首领与精英  " : EliteWave(waveIndex)?"金冠先锋  ":wave.IsBreather?"补给波  ":"";
            return $"{label}下一波 {waveIndex + 1}/{WaveCount}：{string.Join("、", parts)}";
        }

        private void OnEnable()
        {
            GameEvents.EnemyKilled += OnEnemyKilled;
            GameEvents.SummonRemoved += OnEnemyKilled;
            GameEvents.EnemyLeaked += OnEnemyLeaked;
        }

        private void OnDisable()
        {
            GameEvents.EnemyKilled -= OnEnemyKilled;
            GameEvents.SummonRemoved -= OnEnemyKilled;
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
