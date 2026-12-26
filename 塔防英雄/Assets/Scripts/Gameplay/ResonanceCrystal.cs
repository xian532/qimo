using Game.Art;
using Game.Core;
using UnityEngine;

namespace Game.Gameplay
{
    /// <summary>
    /// 交互元素三：共鸣水晶开关。站在 3u 内按 E 触发，全场塔攻速 +30%，持续 10 秒，CD 15 秒。
    /// </summary>
    // @trace MECH-016
    public sealed class ResonanceCrystal : MonoBehaviour
    {
        [SerializeField] private float _triggerRadius = 3f;
        [SerializeField] private float _buffDuration = 10f;
        [SerializeField] private float _cooldown = 15f;

        private Transform _heroTransform;
        private float _cooldownRemaining;
        private bool _lit;

        public bool IsReady => _cooldownRemaining <= 0f;
        public bool InReach { get; private set; }
        public int CooldownSeconds => Mathf.CeilToInt(_cooldownRemaining);
        public float BuffDuration => _buffDuration;
        public float CooldownRatio => _cooldown <= 0f ? 0f : Mathf.Clamp01(_cooldownRemaining / _cooldown);

        public void Initialize(Transform heroTransform)
        {
            _heroTransform = heroTransform;
            _cooldownRemaining = 0f;
        }

        private void Update()
        {
            // 指引与实际输入共用距离、焦点、死亡和暂停判定。冷却时只显示剩余时间。
            InReach = CanInteract() &&
                (transform.position - _heroTransform.position).sqrMagnitude <= _triggerRadius * _triggerRadius;
            _cooldownRemaining = Mathf.Max(0f, _cooldownRemaining - Time.deltaTime);
            bool ready = InReach && IsReady && TowerRegistry.All.Count > 0;
            if (ready && Input.GetKeyDown(KeyCode.E)) Activate();
            UpdateGlow(ready && IsReady);
        }

        private bool CanInteract()
        {
            var hero = GameEconomy.Hero;
            return Time.timeScale > 0f && Application.isFocused && hero &&
                   hero.isActiveAndEnabled && !hero.IsDead && hero.transform == _heroTransform;
        }

        private void Activate()
        {
            var towers = TowerRegistry.All;
            if (!IsReady || towers.Count == 0) return;
            _cooldownRemaining = _cooldown;
            for (int i = 0; i < towers.Count; i++)
            {
                if (towers[i] != null) towers[i].ApplyResonanceBuff(_buffDuration);
            }

            GameEvents.RaiseResonanceActivated();
        }

        private void UpdateGlow(bool active)
        {
            if (_lit == active) return;
            _lit = active;
            RelicSculpt.SetResonance(gameObject, active);
        }
    }
}
