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
    /// 全部几何体程序化生成，不依赖外部模型文件。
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

            var root = new GameObject("World");
            context.Root = root.transform;

            BuildGround(root.transform, level);
            BuildPath(root.transform, level);
            Meadow(root.transform, level);
            EmberForge.Valley(root.transform, level);

            // --- 基地 ---
            var baseGo = new GameObject("BaseCore");
            baseGo.transform.SetParent(root.transform, false);
            baseGo.transform.position = level.BasePosition;
            VisualBuilder.BuildBaseVisual(baseGo.transform);
            var baseCore = baseGo.AddComponent<BaseCore>();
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

        private static void BuildGround(Transform parent, LevelConfig level)
        {
            float size = level.GroundSize;
            var ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
            ground.name = "Ground";
            ground.transform.SetParent(parent, false);
            ground.transform.position = new Vector3(0f, -0.25f, 0f);
            ground.transform.localScale = new Vector3(size, 0.5f, size);

            var renderer = ground.GetComponent<MeshRenderer>();
            if (renderer != null)
            {
                renderer.sharedMaterial = VisualBuilder.CreateMaterial(
                    new Color(.21f,.36f,.32f), 0.05f, 0.15f);
            }
        }

        private static void BuildPath(Transform parent, LevelConfig level)
        {
            var points = level.PathPoints;
            if (points == null || points.Length < 2) return;

            var go = new GameObject("Path");
            go.transform.SetParent(parent, false);

            var filter = go.AddComponent<MeshFilter>();
            filter.sharedMesh = BuildRibbonMesh(points, 2.4f);

            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = VisualBuilder.CreateMaterial(
                new Color(0.69f, 0.52f, 0.38f), 0.1f, 0.25f);
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        /// <summary>沿路径点生成一条带状网格。</summary>
        private static Mesh BuildRibbonMesh(Vector3[] points, float width)
        {
            var vertices = new List<Vector3>();
            var uvs = new List<Vector2>();
            var triangles = new List<int>();

            for (int i = 0; i < points.Length; i++)
            {
                Vector3 dir;
                if (i == 0) dir = points[1] - points[0];
                else if (i == points.Length - 1) dir = points[i] - points[i - 1];
                else dir = points[i + 1] - points[i - 1];

                dir.y = 0f;
                if (dir.sqrMagnitude < 0.0001f) dir = Vector3.forward;
                dir.Normalize();

                if(i>0 && i<points.Length-1)
                    dir=((points[i]-points[i-1]).normalized+(points[i+1]-points[i]).normalized).normalized;
                float half=width*.5f;
                if(i>0)half/=Mathf.Max(.55f,Vector3.Dot(dir,(points[i]-points[i-1]).normalized));
                Vector3 side = new Vector3(-dir.z, 0f, dir.x) * half;
                Vector3 p = points[i] + Vector3.up * 0.03f;

                vertices.Add(p - side);
                vertices.Add(p + side);
                uvs.Add(new Vector2(0f, i));
                uvs.Add(new Vector2(1f, i));

                if (i > 0)
                {
                    int a = (i - 1) * 2;
                    int b = (i - 1) * 2 + 1;
                    int c = i * 2;
                    int d = i * 2 + 1;
                    triangles.Add(a); triangles.Add(b); triangles.Add(c);
                    triangles.Add(b); triangles.Add(d); triangles.Add(c);
                }
            }

            var mesh = new Mesh { name = "PathRibbon" };
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>少量装饰物：让战场不显得空旷，同时不挡路径。</summary>
        static void Meadow(Transform root,LevelConfig level)
        {
            var p=EmberForge.Root(root,"Hearthwood",Vector3.zero);
            var rand=new System.Random(177);
            float Next()=> (float)rand.NextDouble();
            var path=level.PathPoints;
            for(int j=1;j<path.Length;j++){
                Vector3 delta=path[j]-path[j-1];
                Vector3 side=Vector3.Cross(Vector3.up,delta.normalized);
                int count=Mathf.CeilToInt(delta.magnitude/.9f);
                for(int i=0;i<count;i++){
                    Vector3 center=path[j-1]+delta*((i+.5f)/count);
                    for(int s=-1;s<=1;s+=2){
                        var at=center+side*s*1.18f;
                        var curb=EmberForge.Part(p,at.x,.014f,at.z,.2f,.084f,.94f,i%3==0?0x997456:0xC99560,4);
                        curb.localScale=new Vector3(.22f,.078f,.54f);
                        curb.localRotation=Quaternion.LookRotation(delta);
                    }
                    var q=center+side*(Next()-.5f);
                    var stone=EmberForge.Part(p,q.x,.035f,q.z,.44f,.017f,1,i%3==0?0xCA9361:0xBB8858,6);
                    stone.localScale=new Vector3(.48f,.016f,.29f);
                    stone.Rotate(0,Next()*110,0);
                }
            }
            for(int i=0;i<330;i++){
                float x=(Next()-.5f)*37,z=(Next()-.5f)*36;
                var at=new Vector3(x,0,z);
                if(IsNearPath(path,at,2.4f))continue;
                bool skip=false;
                foreach(var s in level.BuildSlots)if((s-at).sqrMagnitude<3)skip=true;
                if(skip || Vector3.Distance(level.HeroSpawnPosition,at)<2 || Vector3.Distance(level.BasePosition,at)<3)continue;
                float r=.24f+Next()*.73f;
                EmberForge.Part(p,x,.002f+Next()*.011f,z,r*1.44f,.006f,1,i%2==0?0x35664E:0x325940,7);
                if(i%4==0 && IsNearPath(path,at,4)==false){
                    EmberForge.Part(p,x,0,z,.14f,r,1,0x623D31,5);
                    for(int k=0;k<3;k++)
                        EmberForge.Part(p,x,r*(.42f+k*.7f),z,r*(1.12f-k*.23f),r*1.85f,0,k==2?0x78A052:0x1C634B,6);
                }else if(i%3==0){
                    EmberForge.Part(p,x,0,z,r*.82f,r*.62f,.54f,0x606979,6,12);
                    EmberForge.Part(p,x+r*.5f,0,z+.2f,r*.44f,r*.43f,.48f,0x788483,5);
                }else{
                    for(int k=-1;k<=1;k++)EmberForge.Part(p,x+.13f*k,0,z,.1f,.15f+Next()*.28f,0,i%7==0?0xF7B849:0x98B860,4,k*31);
                }
            }
            StaticBatchingUtility.Combine(p.gameObject);
        }

        private static bool IsNearPath(Vector3[] path, Vector3 point, float radius)
        {
            if (path == null) return false;
            float sqr = radius * radius;
            for (int i = 0; i < path.Length - 1; i++)
            {
                Vector3 a = path[i];
                Vector3 b = path[i + 1];
                Vector3 ab = b - a;
                ab.y = 0f;
                float lenSqr = ab.sqrMagnitude;
                if (lenSqr < 0.0001f) continue;
                float t = Mathf.Clamp01(Vector3.Dot(point - a, ab) / lenSqr);
                Vector3 closest = a + ab * t;
                if ((point - closest).sqrMagnitude <= sqr) return true;
            }
            return false;
        }

        private static void CreateBuildSlot(Transform parent, Vector3 position, BuildSystem buildSystem)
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
            if (padCollider != null) Object.Destroy(padCollider);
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
            // Unity 没有八面体图元，用旋转 45° 的立方体充当水晶棱柱（占位美术）
            var shardVisual = GameObject.CreatePrimitive(PrimitiveType.Cube);
            shardVisual.name = "ShardVisual";
            shardVisual.transform.SetParent(shardGo.transform, false);
            shardVisual.transform.localRotation = Quaternion.Euler(0f, 45f, 45f);
            shardVisual.transform.localScale = new Vector3(0.35f, 0.7f, 0.35f);
            var shardCollider = shardVisual.GetComponent<Collider>();
            if (shardCollider != null) Object.Destroy(shardCollider);
            var shardRenderer = shardVisual.GetComponent<MeshRenderer>();
            if (shardRenderer != null)
            {
                shardRenderer.sharedMaterial = VisualBuilder.CreateMaterial(
                    VisualBuilder.EffectLayer, 0.6f, 0.9f, VisualBuilder.EffectLayer * 0.35f);
            }
            var shard = shardGo.AddComponent<PickupShard>();
            shard.Initialize(hero != null ? hero.transform : null, basePos);
            context.Shards.Add(shard);

            // 交互元素二：可推动石鼓（刚体）
            var drumGo = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            drumGo.name = "PushableDrum";
            drumGo.transform.SetParent(parent, false);
            drumGo.transform.position = path[2] + new Vector3(3.0f, 0.9f, 0f);
            drumGo.transform.localScale = new Vector3(1.1f, 0.9f, 1.1f);
            var drumRenderer = drumGo.GetComponent<MeshRenderer>();
            if (drumRenderer != null)
            {
                drumRenderer.sharedMaterial = VisualBuilder.CreateMaterial(
                    new Color(0.52f, 0.44f, 0.36f), 0.2f, 0.3f);
            }
            for(int k=-1;k<=1;k++)EmberForge.Part(drumGo.transform,0,k*.71f,0,.55f,.1f,1,k==0?EmberForge.Gold:EmberForge.Iron,12);
            var drum = drumGo.AddComponent<PushableDrum>();
            drum.Initialize();
            context.Drums.Add(drum);

            // 交互元素三：共鸣水晶
            var crystalGo = new GameObject("ResonanceCrystal");
            crystalGo.transform.SetParent(parent, false);
            crystalGo.transform.position = path[3] + new Vector3(0f, 0f, 3.0f);
            EmberForge.Part(crystalGo.transform,0,0,0,.54f,.22f,.8f,EmberForge.Gold);
            EmberForge.Part(crystalGo.transform,0,.24f,0,.09f,.64f,5,EmberForge.Ice,5);
            EmberForge.Part(crystalGo.transform,0,.88f,0,.45f,.78f,0,EmberForge.Ice,5);
            var crystal = crystalGo.AddComponent<ResonanceCrystal>();
            crystal.Initialize(hero != null ? hero.transform : null);
            context.Crystals.Add(crystal);
        }
    }
}
