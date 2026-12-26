using System.Collections.Generic;
using Game.Art;
using Game.Boot;
using Game.Data;
using Game.Gameplay;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace Game.Editor
{
    // Only draw scenery. Never initialize the campaign, player input, economy or waves.
    [InitializeOnLoad]
    internal static class BattlefieldPreview
    {
        const string Main = "Assets/Scenes/Main.unity";
        const string Menu = "EmberWatch/战场预览/";
        const string Key = "EmberWatch.Editor.Battlefield";
        static GameObject root;
        static readonly List<Renderer> hidden = new List<Renderer>();
        static int Level => SessionState.GetInt(Key, 0);

        static BattlefieldPreview()
        {
            AssemblyReloadEvents.beforeAssemblyReload += Clear;
            AssemblyReloadEvents.beforeAssemblyReload += RemoveBars;
            SceneView.duringSceneGui += DrawMapBar;
            EditorApplication.quitting += Clear;
            EditorApplication.playModeStateChanged += state =>
            {
                if (state == PlayModeStateChange.ExitingEditMode) Clear();
                if (state == PlayModeStateChange.EnteredEditMode) Queue();
            };
            EditorSceneManager.activeSceneChangedInEditMode += (_, next) => { Clear(); Queue(); };
            EditorSceneManager.sceneOpened += (_, mode) => Queue();
            EditorSceneManager.sceneClosing += (scene, _) => { if (root && scene.path == Main) Clear(); };
            PrefabStage.prefabStageOpened += _ => Clear();
            PrefabStage.prefabStageClosing += _ => Queue();
            EditorApplication.delayCall += Ensure;
        }

        static void Queue()
        {
            EditorApplication.delayCall -= Ensure;
            EditorApplication.delayCall += Ensure;
        }

        static bool Ready() => !EditorApplication.isPlayingOrWillChangePlaymode &&
            !Application.isPlaying && !BuildPipeline.isBuildingPlayer &&
            SceneManager.GetActiveScene().path == Main && PrefabStageUtility.GetCurrentPrefabStage() == null;

        [MenuItem(Menu + "第一关", false, 1)] static void First() => Select(0);
        [MenuItem(Menu + "第二关", false, 2)] static void Second() => Select(1);
        [MenuItem(Menu + "第三关", false, 3)] static void Third() => Select(2);
        [MenuItem(Menu + "刷新并聚焦", false, 20)] static void Refresh() => Select(Mathf.Max(0, Level));
        [MenuItem(Menu + "关闭预览", false, 21)] static void Off() => Select(-1);
        [MenuItem(Menu + "第一关", true)]
        [MenuItem(Menu + "第二关", true)]
        [MenuItem(Menu + "第三关", true)]
        [MenuItem(Menu + "刷新并聚焦", true)]
        [MenuItem(Menu + "关闭预览", true)]
        static bool CanSelect() => Ready();

        const string EditMenu = "EmberWatch/编辑地图/";
        [MenuItem(EditMenu + "第一关")] static void EditFirst() => EditMap("L1");
        [MenuItem(EditMenu + "第二关")] static void EditSecond() => EditMap("L2");
        [MenuItem(EditMenu + "第三关")] static void EditThird() => EditMap("L3");
        [MenuItem(EditMenu + "第一关", true)]
        [MenuItem(EditMenu + "第二关", true)]
        [MenuItem(EditMenu + "第三关", true)]
        static bool CanEdit() => !EditorApplication.isPlayingOrWillChangePlaymode && !EditorApplication.isCompiling;

        const string BarName = "EmberWatch-MapBar";
        const string MapFolder = "Assets/Resources/Battlefields/";
        static readonly string[] Titles = { "第一关", "第二关", "第三关" };

        static void DrawMapBar(SceneView view)
        {
            if (Event.current.type != EventType.Repaint) return;
            var host = view.rootVisualElement;
            var bar = host.Q<VisualElement>(BarName);
            var stage = PrefabStageUtility.GetCurrentPrefabStage();
            string path = stage != null ? stage.assetPath : SceneManager.GetActiveScene().path;
            bool visible = CanEdit() && !BuildPipeline.isBuildingPlayer &&
                (stage != null ? path.StartsWith(MapFolder, System.StringComparison.Ordinal) :
                path == Main || path == "Assets/Scenes/L1.unity" ||
                path == "Assets/Scenes/L2.unity" || path == "Assets/Scenes/L3.unity");
            if (!visible)
            {
                bar?.RemoveFromHierarchy();
                return;
            }
            if (bar != null && (string)bar.userData == path) return;
            bar?.RemoveFromHierarchy();
            bar = new VisualElement { name = BarName, userData = path };
            bar.style.position = Position.Absolute;
            bar.style.left = 12;
            bar.style.bottom = 14;
            bar.style.flexDirection = FlexDirection.Row;
            bar.style.alignItems = Align.Center;
            bar.style.backgroundColor = (Color)new Color32(30, 31, 37, 246);
            bar.style.paddingLeft = 9;
            bar.style.paddingRight = 4;
            bar.style.height = 34;
            var label = new Label(stage == null ? "编辑地图" : "编辑中");
            label.style.color = (Color)new Color32(251, 206, 127, 255);
            label.style.marginRight = 6;
            bar.Add(label);
            for (int i = 0; i < Titles.Length; i++)
            {
                string id = "L" + (i + 1);
                bool current = path == MapFolder + id + ".prefab";
                var tab = new Button(() => EditMap(id)) { name = id, text = Titles[i],
                    tooltip = current ? "重新聚焦地图" : "打开地图预制体，保存后实战生效" };
                tab.style.width = 58;
                tab.style.height = 24;
                if (current)
                {
                    tab.style.backgroundColor = (Color)new Color32(243, 188, 97, 255);
                    tab.style.color = (Color)new Color32(27, 29, 36, 255);
                }
                bar.Add(tab);
            }
            if (stage != null)
            {
                var back = new Button(() => StageUtility.GoToMainStage()) { text = "返回场景", name = "Back" };
                back.style.height = 24;
                back.style.width = 72;
                bar.Add(back);
            }
            host.Add(bar);
        }

        static void RemoveBars()
        {
            foreach (SceneView view in SceneView.sceneViews)
                view.rootVisualElement.Q<VisualElement>(BarName)?.RemoveFromHierarchy();
        }

        static void EditMap(string id)
        {
            if (!CanEdit()) return;
            string path = MapFolder + id + ".prefab";
            var stage = PrefabStageUtility.GetCurrentPrefabStage();
            if (stage == null || stage.assetPath != path) stage = PrefabStageUtility.OpenPrefab(path);
            if (stage == null || stage.assetPath != path || !SceneView.lastActiveSceneView) return;
            SessionState.SetInt(Key, id[1] - '1');
            SceneView.lastActiveSceneView.LookAt(Vector3.zero, Quaternion.Euler(58,0,0), 23f, false, true);
        }

        static void Select(int level)
        {
            if (!Ready()) return;
            SessionState.SetInt(Key, level);
            Clear();
            Ensure(true);
        }

        static void Ensure() => Ensure(false);
        static void Ensure(bool focus)
        {
            if (root || Level < 0 || !Ready() || Application.isBatchMode) return;
            if (EditorApplication.isUpdating || EditorApplication.isCompiling) { Queue(); return; }

            var boot = Object.FindObjectOfType<GameBootstrap>();
            if (!boot || boot.gameObject.scene != SceneManager.GetActiveScene()) return;
            var refs = new SerializedObject(boot);
            var levels = refs.FindProperty("_levels");
            if (Level >= levels.arraySize) return;
            var map = levels.GetArrayElementAtIndex(Level).objectReferenceValue as LevelConfig;
            if (!map) return;
            var hero = refs.FindProperty("_hero")?.objectReferenceValue as HeroController;
            var config = refs.FindProperty("_heroConfig")?.objectReferenceValue as HeroConfig;

            var random = Random.state;
            try
            {
                root = new GameObject("战场预览 · " + map.DisplayName) { hideFlags = HideFlags.HideAndDontSave };
                root.SetActive(false);
                var parent = root.transform;
                var prefab = Resources.Load<GameObject>("Battlefields/" + map.LevelId);
                var scenery = prefab ? Object.Instantiate(prefab) : WorldBuilder.CreateScenery(map);
                scenery.transform.SetParent(parent, false);
                foreach (var pos in map.BuildSlots) WorldBuilder.CreatePad(parent, pos);
                if (map.PathPoints.Length >= 4)
                {
                    var path = map.PathPoints;
                    RelicSculpt.Shard(EmberForge.Root(parent, "Shard", path[1]+new Vector3(2.6f,0,2.6f)));
                    var drum = EmberForge.Root(parent, "Drum", path[2]+new Vector3(3,.9f,0));
                    drum.localScale = new Vector3(1.1f,.9f,1.1f);
                    RelicSculpt.Drum(drum.gameObject);
                    RelicSculpt.Crystal(EmberForge.Root(parent, "Crystal", path[3]+Vector3.forward*3).gameObject);
                }
                var sun = EmberForge.Root(parent, "Preview light reference", Vector3.zero).gameObject.AddComponent<Light>();
                sun.enabled = false;
                if (!prefab && map.LevelId == "L2") root.AddComponent<IceCourt>().Build(null, sun);
                if (!prefab && map.LevelId == "L3") root.AddComponent<Caldera>().Build(new WorldContext
                    { Root = parent, Base = scenery.GetComponentInChildren<BaseCore>() }, sun);

                var knight = EmberForge.Root(parent, "Hero Preview", map.HeroSpawnPosition);
                knight.LookAt(map.PathPoints[0]);
                VisualBuilder.BuildHeroVisual(knight, config);
                foreach (var item in root.GetComponentsInChildren<Transform>(true))
                    item.gameObject.hideFlags = HideFlags.HideAndDontSave | HideFlags.NotEditable;
                foreach (var c in root.GetComponentsInChildren<Collider>(true)) c.enabled = false;
                foreach (var script in root.GetComponentsInChildren<MonoBehaviour>(true)) script.enabled = false;
                foreach (var ps in root.GetComponentsInChildren<ParticleSystem>(true)) ps.gameObject.SetActive(false);
                if (hero)
                    foreach (var r in hero.GetComponentsInChildren<Renderer>(true))
                        if (!r.forceRenderingOff) { hidden.Add(r); r.forceRenderingOff = true; }
                root.SetActive(true);
                var view = SceneView.lastActiveSceneView;
                if (view && (focus || !SessionState.GetBool(Key+".Framed", false)))
                {
                    view.LookAt(Vector3.zero, Quaternion.Euler(58,0,0), 19.5f, false, true);
                    SessionState.SetBool(Key+".Framed", true);
                }
                SceneView.RepaintAll();
                EditorApplication.QueuePlayerLoopUpdate();
            }
            catch (System.Exception error) { Clear(); Debug.LogException(error); }
            finally { Random.state = random; }
        }

        static void Clear()
        {
            foreach (var r in hidden) if (r) r.forceRenderingOff = false;
            hidden.Clear();
            if (!root) return;
            foreach (var terrain in root.GetComponentsInChildren<Landscape>(true)) terrain.ReleaseMeshes();
            Object.DestroyImmediate(root);
            root = null;
            SceneView.RepaintAll();
            EditorApplication.QueuePlayerLoopUpdate();
        }
    }
}
