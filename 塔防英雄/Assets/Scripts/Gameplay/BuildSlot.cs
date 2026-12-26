using Game.Art;
using Game.Core;
using Game.Data;
using UnityEngine;

namespace Game.Gameplay
{
    /// <summary>
    /// 塔插槽：地基圆环，可被点击选中，显示建造预览与攻击范围。
    /// </summary>
    // @trace MECH-007, UI-002
    public sealed class BuildSlot : MonoBehaviour
    {
        [SerializeField] private float _clickRadius = 1.2f;

        private BuildSystem _buildSystem;
        private LineRenderer aim;
        void OnMouseOver(){
            if(!GameEconomy.Hero || !GameEconomy.Hero.enabled || Time.timeScale==0){OnMouseExit();return;}
            var choice=HasTower?Tower.Config:_buildSystem.ChosenTower;
            if(!choice){OnMouseExit();return;}
            if(!aim){
                aim=new GameObject("射程").AddComponent<LineRenderer>();
                aim.transform.SetParent(transform,false);
                aim.useWorldSpace=false;aim.loop=true;
                aim.positionCount=64;aim.widthMultiplier=.055f;
                aim.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
                for(int i=0;i<64;i++){
                    float a=i*Mathf.PI/32;
                    aim.SetPosition(i,new Vector3(Mathf.Cos(a),0,Mathf.Sin(a)));
                }
                aim.transform.localPosition=Vector3.up*.2f;
            }
            aim.enabled=true;
            aim.sharedMaterial=VisualBuilder.CreateUnlitMaterial(!HasTower && choice.BuildCost>_buildSystem.Gold ? VisualBuilder.MoltenRed : VisualBuilder.CrystalTeal);
            aim.transform.localScale=Vector3.one*choice.AttackRange;
        }
        void OnMouseExit(){if(aim)aim.enabled=false;}
        private GameObject _preview;
        private GameObject _rangeIndicator;

        public TowerActor Tower { get; private set; }
        public bool HasTower => Tower != null && Tower.IsAlive;

        public void Initialize(BuildSystem buildSystem)
        {
            _buildSystem = buildSystem;
            buildSystem.RegisterSlot(this);

            // 插槽的可点击半径由配置决定（碰撞体在关卡装配时创建）
            var capsule = GetComponent<CapsuleCollider>();
            if (capsule != null) capsule.radius = _clickRadius;
            else
            {
                var sphere = GetComponent<SphereCollider>();
                if (sphere != null) sphere.radius = _clickRadius;
            }
        }

        public TowerActor BuildTower(TowerConfig config, Transform parent)
        {
            if (HasTower) return null;

            var go = new GameObject($"Tower_{config.TowerId}");
            go.transform.SetParent(parent, false);
            go.transform.position = transform.position;

            var actor = go.AddComponent<TowerActor>();
            actor.Initialize(config);
            actor.OwnerSlot = this;

            // 程序化几何体：底座 + 主体 + 炮口
            VisualBuilder.BuildTowerVisual(go.transform, config);
            BuildingCollider.AttachTower(go.transform, config.VisualScale.y);

            Tower = actor;
            var picker=go.AddComponent<BoxCollider>();
            picker.center=new Vector3(0,1.45f,0);
            picker.size=new Vector3(1.6f,2.9f,1.6f);
            go.AddComponent<TowerPick>().slot=this;
            SetPreview(null);
            return actor;
        }

        /// <summary>塔被摧毁时由 TowerActor 调用，清空插槽以便玩家重建。</summary>
        public void ClearTower(TowerActor actor)
        {
            if (actor != null && Tower != actor) return;
            Tower = null;
            SetPreview(null);
        }

        /// <summary>显示建造幽灵预览与攻击范围圈。</summary>
        public void SetPreview(TowerConfig config)
        {
            if (config == null)
            {
                if (_preview != null) Destroy(_preview);
                _preview = null;
                if (_rangeIndicator != null) Destroy(_rangeIndicator);
                _rangeIndicator = null;
                return;
            }

            if (_preview == null)
            {
                _preview = new GameObject("Preview");
                _preview.transform.SetParent(transform, false);
                VisualBuilder.BuildTowerVisual(_preview.transform, config);
                VisualBuilder.SetGhostMode(_preview);
            }

            if (_rangeIndicator == null)
            {
                _rangeIndicator = new GameObject("RangeIndicator");
                _rangeIndicator.transform.SetParent(transform, false);
                VisualBuilder.BuildRangeRing(_rangeIndicator.transform, config.AttackRange);
            }

            _rangeIndicator.transform.localScale = Vector3.one * (config.AttackRange / 5f);
        }

        private void OnMouseDown()=>Pick();
        public void Pick(){
            if(Time.timeScale<=0 || !GameEconomy.Hero || !GameEconomy.Hero.enabled ||
               (UnityEngine.EventSystems.EventSystem.current && UnityEngine.EventSystems.EventSystem.current.IsPointerOverGameObject()))return;
            if (_buildSystem == null) return;

            if (HasTower)
            {
                // 点到已有塔：进入升级模式
                GameEconomy.Hero.ConsumeTowerClick();
                _buildSystem.SelectSlot(this, null);
                return;
            }

            // 点到空位：在建造模式下直接落塔
            var chosen = _buildSystem.ChosenTower;
            if (chosen == null) return;

            GameEconomy.Hero.ConsumeTowerClick();
            _buildSystem.SelectSlot(this, chosen);
            if(!_buildSystem.TryBuild())_buildSystem.ClearSelection();
        }
    }

    public class TowerPick:MonoBehaviour{
        public BuildSlot slot;
        void OnMouseDown(){ if(slot)slot.Pick(); }
    }
}
