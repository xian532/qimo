using System.Collections.Generic;
using Game.Art;
using Game.Core;
using Game.Data;
using Game.Gameplay;
using Game.Presentation;
using UnityEngine;

namespace Game.Boot
{
    /// <summary>一次关卡装配产出的对象引用集合。</summary>
    public sealed class WorldContext
    {
        public Transform Root;
        public BaseCore Base;
        public BuildSystem Build;
        public WaveManager Waves;
        public SimpleObjectPool EnemyPool;
        public readonly List<PushableDrum> Drums = new List<PushableDrum>();
        public readonly List<ResonanceCrystal> Crystals = new List<ResonanceCrystal>();
        public readonly List<PickupShard> Shards = new List<PickupShard>();
    }

    /// <summary>
    /// 世界装配器：把关卡数据资产变成可玩的三维战场。
    /// 地形、防御塔、敌人和交互物共用程序化网格，英雄由引导层传入。
    /// </summary>
    // @trace ART-001, ART-002, ART-003, ART-004, LEV-001
    public static class WorldBuilder
    {
        /// <summary>按关卡配置装配战场。调用方负责销毁上一个 WorldContext.Root。</summary>
        public static WorldContext Build(LevelConfig level, HeroConfig heroConfig,
            EnemyConfig[] enemyConfigs, TowerConfig[] towerConfigs, HeroController hero)
        {
            var context = new WorldContext();
            if (level == null)
            {
                Debug.LogError("[WorldBuilder] level config is null.");
                return context;
            }

            Frontier.ApplyFog(level.LevelId);
            var map = Resources.Load<GameObject>("Battlefields/" + level.LevelId);
            var root = map ? Object.Instantiate(map) : CreateScenery(level);
            root.name = "World";
            context.Root = root.transform;

            var baseCore = root.GetComponentInChildren<BaseCore>(true);
            baseCore.Initialize(level.BaseMaxHealth);
            context.Base = baseCore;

            // --- 塔与插槽 ---
            var towerRoot = new GameObject("Towers");
            towerRoot.transform.SetParent(root.transform, false);
            context.Build = towerRoot.AddComponent<BuildSystem>();

            var towerConfigMap = new Dictionary<string, TowerConfig>();
            if (towerConfigs != null)
            {
                foreach (var cfg in towerConfigs)
                {
                    if (cfg != null) towerConfigMap[cfg.TowerId] = cfg;
                }
            }

            context.Build.Initialize(towerRoot.transform, towerConfigMap, level.StartingGold);

            var slots = new GameObject("BuildSlots");
            slots.transform.SetParent(root.transform, false);
            foreach (var slotPos in level.BuildSlots)
            {
                CreateBuildSlot(slots.transform, slotPos, context.Build);
            }

            // --- 敌人对象池 ---
            var poolGo = new GameObject("EnemyPool");
            poolGo.transform.SetParent(root.transform, false);
            var pool = poolGo.AddComponent<SimpleObjectPool>();
            var template = new GameObject("EnemyTemplate");
            template.transform.SetParent(poolGo.transform, false);
            var templateActor = template.AddComponent<EnemyActor>();
            template.SetActive(false);
            pool.Configure(templateActor);
            context.EnemyPool = pool;

            var enemyConfigMap = new Dictionary<string, EnemyConfig>();
            if (enemyConfigs != null)
            {
                foreach (var cfg in enemyConfigs)
                {
                    if (cfg != null) enemyConfigMap[cfg.EnemyId] = cfg;
                }
            }

            // --- 波次调度 ---
            var waveGo = new GameObject("WaveManager");
            waveGo.transform.SetParent(root.transform, false);
            var waves = waveGo.AddComponent<WaveManager>();
            waves.Initialize(level, pool, hero, enemyConfigMap);
            context.Waves = waves;

            // --- 交互元素 ---
            BuildInteractions(root.transform, level, hero, context);

            // --- 表现层 ---
            var effectGo = new GameObject("EffectSpawner");
            effectGo.transform.SetParent(root.transform, false);
            effectGo.AddComponent<EffectSpawner>();

            return context;
        }

        // Runtime fallback for maps without an authored prefab.
        public static GameObject CreateScenery(LevelConfig level)
        {
            var root = new GameObject(level.LevelId);
            BuildGround(root.transform, level);
            EmberForge.Valley(root.transform, level);
            BuildingCollider.AttachGate(root.transform.Find("Ember Gate"));
            var fort = EmberForge.Root(root.transform, "BaseCore", level.BasePosition);
            if (level.LevelId != "L3") VisualBuilder.BuildBaseVisual(fort);
            BuildingCollider.AttachBase(fort);
            fort.gameObject.AddComponent<BaseCore>();
            return root;
        }

        private static void BuildGround(Transform parent, LevelConfig level)
        {
            float size = level.GroundSize;
            var ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
            ground.name = "Ground";
            ground.transform.SetParent(parent, false);
            ground.transform.position = new Vector3(0f, -0.25f, 0f);
            ground.transform.localScale = new Vector3(size, 0.5f, size);

            Landscape.Build(ground, level);
        }

        public static GameObject CreatePad(Transform parent, Vector3 position)
        {
            var go = new GameObject("BuildSlot");
            go.transform.SetParent(parent, false);
            go.transform.position = position;

            // 可见的地基环
            var pad = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            pad.name = "Pad";
            pad.transform.SetParent(go.transform, false);
            pad.transform.localPosition = new Vector3(0f, 0.08f, 0f);
            pad.transform.localScale = new Vector3(1.52f, 0.08f, 1.52f);
            var padCollider = pad.GetComponent<Collider>();
            if (padCollider != null) VisualBuilder.SafeDestroy(padCollider);
            var padRenderer = pad.GetComponent<MeshRenderer>();
            if (padRenderer != null)
            {
                padRenderer.sharedMaterial = VisualBuilder.CreateMaterial(
                    new Color(0.30f, 0.33f, 0.40f), 0.3f, 0.35f);
                padRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }

            // 鼠标拾取用的碰撞体（OnMouseDown 需要 Collider）
            EmberForge.Part(go.transform,0,.15f,0,.82f,.066f,1,EmberForge.Gold);
            EmberForge.Part(go.transform,0,.218f,0,.69f,.025f,1,EmberForge.Iron);
            for(int k=0;k<2;k++){
                var mark=EmberForge.Part(go.transform,0,.25f+k*.008f,0,.5f,.025f,1,0xFFDF8A,4);
                mark.localScale=new Vector3(.58f,.025f,.15f);
                mark.localRotation=Quaternion.Euler(0,k*90,0);
            }
            return go;
        }

        private static void CreateBuildSlot(Transform parent, Vector3 position, BuildSystem buildSystem)
        {
            var go = CreatePad(parent, position);
            var picker = go.AddComponent<CapsuleCollider>();
            picker.radius = 1.1f;
            picker.height = 0.6f;
            picker.center = new Vector3(0f, 0.3f, 0f);

            var slot = go.AddComponent<BuildSlot>();
            slot.Initialize(buildSystem);
        }

        private static void BuildInteractions(Transform parent, LevelConfig level, HeroController hero, WorldContext context)
        {
            Vector3[] path = level.PathPoints;
            if (path == null || path.Length < 4) return;

            Vector3 basePos = level.BasePosition;

            // 交互元素一：可拾取碎片
            var shardGo = new GameObject("PickupShard");
            shardGo.transform.SetParent(parent, false);
            shardGo.transform.position = path[1] + new Vector3(2.6f, 0f, 2.6f);
            RelicSculpt.Shard(shardGo.transform);
            var shard = shardGo.AddComponent<PickupShard>();
            shard.Initialize(hero != null ? hero.transform : null, basePos);
            context.Shards.Add(shard);

            // 交互元素二：可推动石鼓（刚体）
            var drumGo = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            drumGo.name = "PushableDrum";
            drumGo.transform.SetParent(parent, false);
            drumGo.transform.position = path[2] + new Vector3(3.0f, 0.9f, 0f);
            drumGo.transform.localScale = new Vector3(1.1f, 0.9f, 1.1f);
            RelicSculpt.Drum(drumGo);
            var drum = drumGo.AddComponent<PushableDrum>();
            drum.Initialize();
            context.Drums.Add(drum);

            // 交互元素三：共鸣水晶
            var crystalGo = new GameObject("ResonanceCrystal");
            crystalGo.transform.SetParent(parent, false);
            crystalGo.transform.position = path[3] + new Vector3(0f, 0f, 3.0f);
            RelicSculpt.Crystal(crystalGo);
            BuildingCollider.AttachCrystal(crystalGo.transform);
            var crystal = crystalGo.AddComponent<ResonanceCrystal>();
            crystal.Initialize(hero != null ? hero.transform : null);
            context.Crystals.Add(crystal);
        }
    }
}
