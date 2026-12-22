using System;
using UnityEngine;

namespace Game.Core
{
    /// <summary>
    /// 事件总线：跨系统解耦通知，避免反向依赖与运行时查找。
    /// 依据 design-architecture.md：反向依赖一律用事件解耦。
    /// </summary>
    // @trace MECH-001
    public static class GameEvents
    {
        // --- 战斗 ---
        public static event Action<int, int> EnemyDamaged;          // (enemyId, damage)
        public static event Action<int> EnemyKilled;                // (enemyId)
        public static event Action<int> EnemyLeaked;                // (enemyId) 漏怪：抵达终点，未被击杀，不给击杀奖励
        public static event Action<ActorKind, float, float> ActorDamaged; // (kind, current, max)
        public static event Action<ActorKind> ActorDied;            // (kind)
        public static event Action<ActorKind> ActorRespawned;       // (kind)
        public static event Action<ActorKind, int> ActorSpawned;    // (kind, instanceId)

        // --- 经济 ---
        public static event Action<int> GoldChanged;                // (delta)
        public static event Action<int> CrystalChanged;             // (delta)
        public static event Action<int> CrystalTotalChanged;       // (total)

        // --- 关卡 ---
        public static event Action<int, int> WaveStarted;            // (levelIndex, waveIndex)
        public static event Action<int> WaveCleared;                // (waveIndex)
        public static event Action<string> WavePreview;             // (previewText)
        public static event Action<BattleState> BattleStateChanged;
        public static event Action<int> BaseHealthChanged;          // (current，绝对值)
        public static event Action<int> BaseDamage;                 // (amount，增量，由漏怪方发起)

        // --- 建造 ---
        public static event Action<string> TowerBuilt;               // (towerId)
        public static event Action<string> TowerUpgraded;            // (towerId)
        public static event Action<Vector3> TowerDestroyed;          // (position)

        // --- 交互 ---
        public static event Action<int> ShardPickedUp;              // (goldValue)
        public static event Action ResonanceActivated;             // 共鸣水晶触发
        public static event Action<string> HeroAbilityUsed;         // (abilityId)

        // --- 表现 ---
        public static event Action<Vector3, Vector3, int> MeleeSwing;    // (contact, forward, stage)
        public static event Action<Vector3, float> SplashEffect;    // (position, radius)
        public static event Action<Vector3, float> IceEffect;       // (position, radius)
        public static event Action<Vector3> HeroDeathEffect;
        public static event Action<int> ScoreAdded;                 // (amount)

        public static void RaiseEnemyDamaged(int enemyId, int damage) => EnemyDamaged?.Invoke(enemyId, damage);
        public static void RaiseEnemyKilled(int enemyId) => EnemyKilled?.Invoke(enemyId);
        public static void RaiseEnemyLeaked(int enemyId) => EnemyLeaked?.Invoke(enemyId);
        public static void RaiseActorDamaged(ActorKind kind, float current, float max) => ActorDamaged?.Invoke(kind, current, max);
        public static void RaiseActorDied(ActorKind kind) => ActorDied?.Invoke(kind);
        public static void RaiseActorRespawned(ActorKind kind) => ActorRespawned?.Invoke(kind);
        public static void RaiseActorSpawned(ActorKind kind, int instanceId) => ActorSpawned?.Invoke(kind, instanceId);
        public static void RaiseGoldChanged(int delta) => GoldChanged?.Invoke(delta);
        public static void RaiseCrystalChanged(int delta) => CrystalChanged?.Invoke(delta);
        public static void RaiseCrystalTotalChanged(int total) => CrystalTotalChanged?.Invoke(total);
        public static void RaiseWaveStarted(int levelIndex, int waveIndex) => WaveStarted?.Invoke(levelIndex, waveIndex);
        public static void RaiseWaveCleared(int waveIndex) => WaveCleared?.Invoke(waveIndex);
        public static void RaiseWavePreview(string previewText) => WavePreview?.Invoke(previewText);
        public static void RaiseBattleStateChanged(BattleState state) => BattleStateChanged?.Invoke(state);
        public static void RaiseBaseHealthChanged(int current) => BaseHealthChanged?.Invoke(current);
        public static void RaiseBaseDamage(int amount) => BaseDamage?.Invoke(amount);
        public static void RaiseTowerBuilt(string towerId) => TowerBuilt?.Invoke(towerId);
        public static void RaiseTowerUpgraded(string towerId) => TowerUpgraded?.Invoke(towerId);
        public static void RaiseTowerDestroyed(Vector3 position) => TowerDestroyed?.Invoke(position);
        public static void RaiseShardPickedUp(int goldValue) => ShardPickedUp?.Invoke(goldValue);
        public static void RaiseResonanceActivated() => ResonanceActivated?.Invoke();
        public static void RaiseHeroAbilityUsed(string abilityId) => HeroAbilityUsed?.Invoke(abilityId);
        public static void RaiseMeleeSwing(Vector3 contact, Vector3 forward, int stage) => MeleeSwing?.Invoke(contact, forward, stage);
        public static void RaiseSplashEffect(Vector3 position, float radius) => SplashEffect?.Invoke(position, radius);
        public static void RaiseIceEffect(Vector3 position, float radius) => IceEffect?.Invoke(position, radius);
        public static void RaiseHeroDeathEffect(Vector3 position) => HeroDeathEffect?.Invoke(position);
        public static void RaiseScoreAdded(int amount) => ScoreAdded?.Invoke(amount);

        /// <summary>清理所有订阅，用于退出关卡时防止跨场景残留。</summary>
        public static void ClearAll()
        {
            EnemyDamaged = null; EnemyKilled = null; EnemyLeaked = null;
            ActorDamaged = null; ActorDied = null; ActorRespawned = null; ActorSpawned = null;
            GoldChanged = null; CrystalChanged = null; CrystalTotalChanged = null;
            WaveStarted = null; WaveCleared = null; WavePreview = null;
            BattleStateChanged = null; BaseHealthChanged = null; BaseDamage = null;
            TowerBuilt = null; TowerUpgraded = null; TowerDestroyed = null;
            ShardPickedUp = null; ResonanceActivated = null; HeroAbilityUsed = null;
            MeleeSwing = null; SplashEffect = null; IceEffect = null;
            HeroDeathEffect = null; ScoreAdded = null;
        }
    }

    public enum ActorKind
    {
        Hero,
        Enemy,
        Base
    }

    public enum BattleState
    {
        Idle,
        Cutscene,
        WavePreview,
        Fighting,
        WaveSettled,
        Victory,
        Defeat,
        Paused
    }
}
