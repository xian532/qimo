using System.Collections.Generic;
using Game.Core;
using Game.Data;
using UnityEngine;

namespace Game.Gameplay
{
    /// <summary>
    /// 建造系统：插槽选中 → 幽灵预览 → 金币校验 → 落位；支持塔升级。
    /// </summary>
    // @trace MECH-007, NUM-005
    public sealed class BuildSystem : MonoBehaviour
    {
        [SerializeField] private Transform _towerRoot;

        private Dictionary<string, TowerConfig> _towerConfigs = new Dictionary<string, TowerConfig>();
        private readonly List<BuildSlot> _slots = new List<BuildSlot>();
        private HeroController _hero;

        public int Gold { get; private set; }
        public int Crystals { get; private set; }
        public BuildSlot SelectedSlot { get; private set; }
        public TowerConfig PendingTower { get; private set; }

        /// <summary>当前选中的待建造塔类型（建造模式）。</summary>
        public TowerConfig ChosenTower { get; private set; }

        public void Initialize(Transform towerRoot, Dictionary<string, TowerConfig> towerConfigs, int startingGold)
        {
            _towerRoot = towerRoot;
            _towerConfigs = towerConfigs ?? new Dictionary<string, TowerConfig>();
            Gold = startingGold;
            Crystals = 0;

            // 同步到运行期共享状态，HUD 直接读 GameEconomy，避免两套账本不一致
            GameEconomy.Gold = Gold;
            GameEconomy.Crystals = Crystals;
            GameEvents.RaiseCrystalTotalChanged(Crystals);
        }

        private void OnEnable()
        {
            GameEvents.GoldChanged += OnGoldChanged;
            GameEvents.CrystalChanged += OnCrystalChanged;
        }

        private void OnDisable()
        {
            GameEvents.GoldChanged -= OnGoldChanged;
            GameEvents.CrystalChanged -= OnCrystalChanged;
        }

        private void OnGoldChanged(int delta)
        {
            Gold = Mathf.Max(0, Gold + delta);
            GameEconomy.Gold = Gold;
        }

        private void OnCrystalChanged(int delta)
        {
            Crystals = Mathf.Max(0, Crystals + delta);
            GameEconomy.Crystals = Crystals;
            GameEvents.RaiseCrystalTotalChanged(Crystals);
        }

        public void RegisterSlot(BuildSlot slot)
        {
            if (slot != null && !_slots.Contains(slot)) _slots.Add(slot);
        }

        /// <summary>选择一个插槽并指定待建造的塔类型。</summary>
        public void SelectSlot(BuildSlot slot, TowerConfig towerConfig)
        {
            SelectedSlot = slot;
            PendingTower = towerConfig;
            foreach (var s in _slots)
            {
                s.SetPreview(null);
            }

            // 已有塔的插槽进入「升级模式」，把升级费用同步给 HUD
            GameEconomy.SelectedTowerCost = slot != null && slot.HasTower && slot.Tower != null
                ? slot.Tower.GetUpgradeCost()
                : -1;
        }

        /// <summary>选择待建造的塔类型（建造模式）。</summary>
        public void ChooseTowerType(TowerConfig config)
        {
            ClearSelection();
            ChosenTower = config;
        }

        public void ClearSelection()
        {
            SelectedSlot = null;
            PendingTower = null;
            GameEconomy.SelectedTowerCost = -1;
            foreach (var s in _slots)
            {
                s.SetPreview(null);
            }
        }

        /// <summary>在已选插槽上建造塔。返回是否成功。</summary>
        public bool TryBuild()
        {
            if (SelectedSlot == null || PendingTower == null) return false;
            if (SelectedSlot.HasTower) return false;
            if (Gold < PendingTower.BuildCost)
            {
                Debug.LogWarning($"[BuildSystem] not enough gold: need {PendingTower.BuildCost}, have {Gold}");
                return false;
            }

            GameEvents.RaiseGoldChanged(-PendingTower.BuildCost);
            var tower = SelectedSlot.BuildTower(PendingTower, _towerRoot);
            GameEvents.RaiseTowerBuilt(PendingTower.TowerId);
            ClearSelection();
            return tower != null;
        }

        /// <summary>升级已选插槽上的塔。</summary>
        public bool TryUpgradeSelected()
        {
            if (SelectedSlot == null || !SelectedSlot.HasTower) return false;

            var tower = SelectedSlot.Tower;
            if (tower == null) return false;

            int cost = tower.GetUpgradeCost();
            if (cost < 0) return false;
            if (Gold < cost)
            {
                Debug.LogWarning($"[BuildSystem] not enough gold: need {cost}, have {Gold}");
                return false;
            }

            GameEvents.RaiseGoldChanged(-cost);
            tower.Upgrade();
            GameEconomy.SelectedTowerCost = tower.GetUpgradeCost();
            return true;
        }

        public bool ConvertCrystals(HeroController hero)
        {
            if(Crystals<2 || !hero)return false;
            GameEvents.RaiseCrystalChanged(-2);
            hero.Progress.AddExperience(15);
            hero.Progress.Save();
            return true;
        }

        public IReadOnlyList<BuildSlot> Slots => _slots;
    }
}
