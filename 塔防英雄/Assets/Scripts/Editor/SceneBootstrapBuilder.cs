using System.Collections.Generic;
using System.IO;
using Game.Art;
using Game.Boot;
using Game.Data;
using Game.Gameplay;
using Game.Presentation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;

namespace Game.Editor
{
    /// <summary>
    /// 主场景生成器：用代码搭出可直接运行的场景，并把场景写进构建列表。
    /// 场景只包含「需要被引用到资产」的对象（相机、灯光、英雄、过场），
    /// 其余战场内容由引导层在运行期按关卡数据资产装配。
    /// </summary>
    // @trace MECH-018, MECH-020, ART-001, ART-003, AUD-002
    public static class SceneBootstrapBuilder
    {
        public const string ScenePath = "Assets/Scenes/Main.unity";

        [MenuItem("EmberWatch/1. 生成内容资产")]
        public static void CreateContentAssets()
        {
            ContentAssetBuilder.CreateAll();
        }

        [MenuItem("EmberWatch/2. 生成主场景并写入构建列表")]
        public static void BuildScene()
        {
            // 运行期禁止重建场景：NewScene(Single) 会冲掉正在运行的场景并强行退出 Play 模式。
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isPlaying)
            {
                Debug.LogWarning("[SceneBootstrapBuilder] 运行期不允许生成场景，请先退出 Play 模式。");
                return;
            }

            var heroConfig = AssetDatabase.LoadAssetAtPath<HeroConfig>("Assets/Settings/HeroConfig.asset");
            var templateMaterial = AssetDatabase.LoadAssetAtPath<Material>(ContentAssetBuilder.TemplateMaterialPath);
            var heroController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>("Assets/Animations/Hero.controller");
            var timelineAsset = AssetDatabase.LoadAssetAtPath<TimelineAsset>("Assets/Animations/IntroTimeline.playable");

            if (heroConfig == null)
            {
                Debug.LogError("[SceneBootstrapBuilder] 缺少 HeroConfig，请先执行「生成内容资产」。");
                return;
            }

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // ---------------- 主相机 ----------------
            var cameraGo = new GameObject("Main Camera");
            cameraGo.tag = "MainCamera";
            cameraGo.transform.position = new Vector3(0f, 14f, -16f);
            cameraGo.transform.rotation = Quaternion.Euler(55f, 0f, 0f);

            var camera = cameraGo.AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.14f, 0.11f, 0.20f);
            camera.fieldOfView = 55f;
            camera.nearClipPlane = 0.3f;
            camera.farClipPlane = 400f;
            camera.allowHDR = false;

            cameraGo.AddComponent<AudioListener>();
            var cameraRig = cameraGo.AddComponent<CameraRig>();

            // ---------------- 方向光 ----------------
            // 注意朝向：平行光的照射方向 = transform.forward，必须朝下（Y 为负），
            // 否则地面法线 (+Y) 与光方向同向，地面会完全不受光而变成纯黑。
            var lightGo = new GameObject("Directional Light");
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Directional;
            light.color = new Color(1f, 0.94f, 0.86f);
            light.intensity = 1.45f;
            light.shadows = LightShadows.Soft;
            lightGo.transform.rotation = Quaternion.Euler(50f, 45f, 0f);

            // ---------------- 英雄 ----------------
            var heroGo = new GameObject("Hero");
            var hero = heroGo.AddComponent<HeroController>();
            SetObjectRef(hero, "_config", heroConfig);

            VisualBuilder.BuildHeroVisual(heroGo.transform, heroConfig);
            AssignPaletteMaterials(heroGo.transform);

            var animator = heroGo.AddComponent<Animator>();
            if (heroController != null) animator.runtimeAnimatorController = heroController;
            heroGo.AddComponent<ActorAnimatorDriver>();

            var heroCollider = heroGo.AddComponent<CapsuleCollider>();
            heroCollider.radius = 0.5f;
            heroCollider.height = 1.8f;
            heroCollider.center = new Vector3(0f, 0.9f, 0f);

            // ---------------- 过场 Timeline 播放器 ----------------
            var directorGo = new GameObject("IntroTimeline");
            var director = directorGo.AddComponent<PlayableDirector>();
            if (timelineAsset != null)
            {
                director.playableAsset = timelineAsset;
                director.extrapolationMode = DirectorWrapMode.None;

                // 绑定两条动画轨道：镜头轨道绑主相机，英雄动画轨道绑剑
                foreach (var track in timelineAsset.GetOutputTracks())
                {
                    if (track is AnimationTrack animationTrack)
                    {
                        if (animationTrack.name.Contains("镜头")) director.SetGenericBinding(cameraGo, animationTrack);
                        else if (animationTrack.name.Contains("英雄"))
                        {
                            var sword = heroGo.transform.Find("Hero_Sword");
                            if (sword != null) director.SetGenericBinding(sword.gameObject, animationTrack);
                        }
                    }
                }
            }

            // ---------------- 引导层 ----------------
            var rootGo = new GameObject("GameRoot");
            var bootstrap = rootGo.AddComponent<GameBootstrap>();

            SetObjectRefs(bootstrap, "_levels", LoadAll<LevelConfig>("Assets/Settings", "LevelConfig_"));
            SetObjectRef(bootstrap, "_heroConfig", heroConfig);
            SetObjectRefs(bootstrap, "_enemyConfigs", LoadAll<EnemyConfig>("Assets/Settings", "EnemyConfig_"));
            SetObjectRefs(bootstrap, "_towerConfigs", LoadAll<TowerConfig>("Assets/Settings", "TowerConfig_"));
            SetObjectRef(bootstrap, "_materialTemplate", templateMaterial);
            SetObjectRef(bootstrap, "_heroAnimator", heroController);
            SetObjectRefs(bootstrap, "_sfxClips", LoadAll<AudioClip>("Assets/Audio", "sfx_"));
            SetObjectRef(bootstrap, "_musicClip", AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/bgm_ember_watch.wav"));
            SetObjectRef(bootstrap, "_cameraRig", cameraRig);
            SetObjectRef(bootstrap, "_hero", hero);
            SetObjectRef(bootstrap, "_introDirector", director);

            SceneCanvasEditor.Ensure(scene);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, ScenePath);

            // ---------------- 写入构建列表 ----------------
            var scenes = new List<EditorBuildSettingsScene>
            {
                new EditorBuildSettingsScene(ScenePath, true)
            };

            var sampleScene = "Assets/Scenes/SampleScene.unity";
            if (File.Exists(sampleScene)) scenes.Add(new EditorBuildSettingsScene(sampleScene, true));
            EditorBuildSettings.scenes = scenes.ToArray();

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log($"[SceneBootstrapBuilder] 场景已生成并写入构建列表: {ScenePath}（共 {scenes.Count} 个场景）");
        }

        /// <summary>把程序化生成的运行时材质替换为工程内材质资产，保证场景保存后引用不丢。</summary>
        private static void AssignPaletteMaterials(Transform root)
        {
            var mapping = new Dictionary<string, string>
            {
                { "Hero_Body", "EW_Hero" },
                { "Hero_Shoulder", "EW_Enemy" },
                { "Hero_Sword", "EW_Effect" }
            };

            var renderers = root.GetComponentsInChildren<MeshRenderer>(true);
            foreach (var renderer in renderers)
            {
                if (!mapping.TryGetValue(renderer.gameObject.name, out string materialName)) continue;
                var material = AssetDatabase.LoadAssetAtPath<Material>($"{ContentAssetBuilder.MaterialDir}/{materialName}.mat");
                if (material != null) renderer.sharedMaterial = material;
            }
        }

        private static T[] LoadAll<T>(string folder, string prefix) where T : Object
        {
            var guids = AssetDatabase.FindAssets($"{prefix} t:{typeof(T).Name}", new[] { folder });
            var list = new List<T>();
            foreach (var guid in guids)
            {
                var asset = AssetDatabase.LoadAssetAtPath<T>(AssetDatabase.GUIDToAssetPath(guid));
                if (asset != null) list.Add(asset);
            }
            list.Sort((a, b) => a.name.CompareTo(b.name));
            return list.ToArray();
        }

        private static void SetObjectRef(Object target, string property, Object value)
        {
            var so = new SerializedObject(target);
            var prop = so.FindProperty(property);
            if (prop == null)
            {
                Debug.LogError($"[SceneBootstrapBuilder] 找不到序列化字段 {property} on {target.GetType().Name}");
                return;
            }

            prop.objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetObjectRefs(Object target, string property, Object[] values)
        {
            var so = new SerializedObject(target);
            var prop = so.FindProperty(property);
            if (prop == null)
            {
                Debug.LogError($"[SceneBootstrapBuilder] 找不到序列化字段 {property} on {target.GetType().Name}");
                return;
            }

            prop.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++)
            {
                prop.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
