using Game.Art;
using Game.Core;
using UnityEngine;

namespace Game.UI
{
    /// <summary>
    /// 世界空间敌人血条：跟随敌人显示血量比例。
    /// </summary>
    // @trace UI-002
    [DefaultExecutionOrder(80)]
    public sealed class WorldHealthBar : MonoBehaviour
    {
        [SerializeField] private Transform _target;
        [SerializeField] private float _offsetY = 1.6f;
        [SerializeField] private float _width = 0.9f;

        private Gameplay.EnemyActor _enemy;
        private HudController _hud;
        private Transform _fill;
        private GameObject _root;

        public void Initialize(Gameplay.EnemyActor enemy, HudController hud)
        {
            _hud = hud;
            _enemy = enemy;
            _target = enemy != null ? enemy.transform : null;

            _root = new GameObject("HealthBar");
            _root.transform.SetParent(transform, false);

            var background = CreateQuad(_root.transform, "Background", new Color(0.1f, 0.09f, 0.13f, 0.85f));
            background.transform.localScale = new Vector3(_width, 0.1f, 1f);

            var fillObject = CreateQuad(_root.transform, "Fill", new Color(0.85f, 0.26f, 0.18f));
            fillObject.transform.localScale = new Vector3(_width * 0.96f, 0.075f, 1f);
            _fill = fillObject.transform;

            // 始终朝向相机
            var billboard = _root.AddComponent<Billboard>();
            billboard.Target = Camera.main != null ? Camera.main.transform : null;
        }

        private static GameObject CreateQuad(Transform parent, string name, Color color)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);

            var meshRenderer = go.AddComponent<MeshRenderer>();
            var material = VisualBuilder.CreateUnlitMaterial(color);
            meshRenderer.sharedMaterial = material;

            var meshFilter = go.AddComponent<MeshFilter>();
            meshFilter.sharedMesh = BuildQuadMesh();

            return go;
        }

        static Mesh shared;
        private static Mesh BuildQuadMesh()
        {
            if(shared)return shared;
            var mesh = new Mesh { name = "QuadMesh" };
            mesh.vertices = new[]
            {
                new Vector3(-0.5f, -0.5f, 0f), new Vector3(0.5f, -0.5f, 0f),
                new Vector3(0.5f, 0.5f, 0f), new Vector3(-0.5f, 0.5f, 0f)
            };
            mesh.uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f) };
            mesh.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            mesh.RecalculateNormals();
            shared=mesh;
            return mesh;
        }

        private void LateUpdate()
        {
            if (_enemy == null || _fill == null) return;

            if (_target != null)
            {
                _offsetY=_enemy.Config.VisualScale.y*1.15f+(_enemy.IsElite?.74f:.32f);
                if (_enemy.Boss != null && _enemy.Boss.Form == Data.BossForm.Matriarch)
                    _offsetY=3.08f+_enemy.Boss.Motion.y;
                if (_enemy.Boss != null && _enemy.Boss.Form == Data.BossForm.Priest) _offsetY=4.18f;
                transform.position = _target.position + Vector3.up * _offsetY;
                bool boss = _enemy.Boss != null;
                var hero = GameEconomy.Hero;
                // 顶部会优先切到正在施法的祭司，另一位仍需显示头顶血条。
                bool focused = boss && hero && hero.ActionView && _hud && _hud.ShowsBoss(_enemy);
                // 可击破目标由 HUD 标注名称和剩余血量，避免双重血条。
                bool visible = !focused && !_enemy.IsObjective && (_enemy.IsElite || _enemy.HealthRatio < 1f || boss);
                if (_root.activeSelf != visible) _root.SetActive(visible);
                _root.transform.localScale=boss?new Vector3(2.3f,1.45f,1):
                    _enemy.IsElite?new Vector3(1.7f,1.5f,1):Vector3.one;
            }

            float ratio = _enemy.HealthRatio;
            var scale = _fill.localScale;
            // 以左端为锚点缩放，避免血条从中心收缩
            scale.x = _width * 0.96f * ratio;
            _fill.localScale = scale;
            _fill.localPosition = new Vector3(-(_width * 0.96f - scale.x) * 0.5f, 0f, -.02f);

            if (_enemy.IsDead)
            {
                Destroy(gameObject);
            }
        }
    }

    /// <summary>始终朝向相机的组件。</summary>
    public sealed class Billboard : MonoBehaviour
    {
        public Transform Target;

        private void LateUpdate()
        {
            if (Target == null) return;
            transform.rotation = Target.rotation;
        }
    }
}
