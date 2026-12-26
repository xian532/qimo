using Game.Boot;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Game.Editor
{
    [CustomEditor(typeof(SceneCanvas))]
    public sealed class SceneCanvasEditor : UnityEditor.Editor
    {
        const string PrefabPath="Assets/WatchUI/Canvas.prefab";
        static readonly string[] Pages={"主菜单","操作说明","设置","存档卷册","战斗 HUD","技能库","装备锻造","本关强化","选择强化","战报结算","暂停"};
        bool showBindings;

        public static SceneCanvas Ensure(Scene scene)
        {
            foreach(var root in scene.GetRootGameObjects())
            {
                var existing=root.GetComponentInChildren<SceneCanvas>(true);
                if(existing)return existing;
            }
            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            if(!prefab)throw new System.IO.FileNotFoundException(PrefabPath);
            var instance=(GameObject)PrefabUtility.InstantiatePrefab(prefab,scene);
            return instance.GetComponent<SceneCanvas>();
        }

        [MenuItem("EmberWatch/UI/定位 Canvas")]
        static void Locate()
        {
            var scene=SceneManager.GetActiveScene();
            var ui=Object.FindObjectOfType<SceneCanvas>(true);
            if(!ui)
            {
                if(Application.isPlaying || scene.path!="Assets/Scenes/Main.unity")return;
                ui=Ensure(scene);
                Undo.RegisterCreatedObjectUndo(ui.gameObject,"添加界面");
                EditorSceneManager.MarkSceneDirty(scene);
            }
            EditorApplication.delayCall+=()=>{if(ui)Focus(ui);};
        }

        public static void Focus(SceneCanvas ui)
        {
            Selection.activeGameObject=ui.gameObject;
            EditorGUIUtility.PingObject(ui.gameObject);
            Canvas.ForceUpdateCanvases();
            var view=SceneView.lastActiveSceneView;
            if(!view)return;
            var rect=(RectTransform)ui.transform;
            var points=new Vector3[4];
            rect.GetWorldCorners(points);
            var extent=points[2]-points[0];
            float aspect=view.camera.aspect;
            float size=Mathf.Max(extent.y,extent.x/aspect)*.56f*Mathf.Min(1f,aspect);
            if(size>0)view.LookAt((points[0]+points[2])*.5f,Quaternion.identity,size,true,true);
            view.Repaint();
        }

        public override void OnInspectorGUI()
        {
            var ui=(SceneCanvas)target;
            EditorGUILayout.LabelField("界面预览",EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("选择页面后，展开 Hierarchy 中的 Canvas，选中控件修改 Rect Transform、Image 或 Text。运行时会填入真实数值。",MessageType.Info);
            using(new EditorGUI.DisabledScope(Application.isPlaying || EditorUtility.IsPersistent(ui)))
            {
                for(int i=0;i<Pages.Length;i+=3)
                {
                    using(new EditorGUILayout.HorizontalScope())
                    {
                        for(int j=i;j<Mathf.Min(i+3,Pages.Length);j++)
                            if(GUILayout.Button(Pages[j],GUILayout.Height(26)))Preview(ui,j);
                    }
                }
                if(GUILayout.Button("预览品质与隐藏融合",GUILayout.Height(26)))Preview(ui,8,true);
                if(GUILayout.Button("在场景中定位画布"))Focus(ui);
            }
            showBindings=EditorGUILayout.Foldout(showBindings,"控件引用",true);
            if(showBindings)DrawDefaultInspector();
        }

        static void Preview(SceneCanvas ui,int page,bool sample=false)
        {
            var objects=ui.GetComponentsInChildren<Transform>(true);
            var active=new bool[objects.Length];
            for(int i=0;i<objects.Length;i++)active[i]=objects[i].gameObject.activeSelf;
            Undo.RegisterFullObjectHierarchyUndo(ui.gameObject,"切换界面预览");
            var panel=ui.ShowPage(page);
            if(sample)
            {
                ui.PreviewFusionDraft();
                foreach(var graphic in panel.GetComponentsInChildren<UnityEngine.UI.Graphic>(true))
                    if(PrefabUtility.IsPartOfPrefabInstance(graphic))
                        PrefabUtility.RecordPrefabInstancePropertyModifications(graphic);
            }
            for(int i=0;i<objects.Length;i++)
            {
                var item=objects[i].gameObject;
                if(active[i]!=item.activeSelf && PrefabUtility.IsPartOfPrefabInstance(item))
                    PrefabUtility.RecordPrefabInstancePropertyModifications(item);
            }
            foreach(var layer in ui.GetComponentsInChildren<Canvas>(true))
                if(PrefabUtility.IsPartOfPrefabInstance(layer))PrefabUtility.RecordPrefabInstancePropertyModifications(layer);
            EditorSceneManager.MarkSceneDirty(ui.gameObject.scene);
            EditorGUIUtility.PingObject(panel.gameObject);
            SceneView.RepaintAll();
        }
    }
}
