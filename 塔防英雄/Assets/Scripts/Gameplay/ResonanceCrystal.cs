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
        private GameObject _glowObject;

        public bool IsReady => _cooldownRemaining <= 0f;
        public float CooldownRatio => _cooldown <= 0f ? 0f : Mathf.Clamp01(_cooldownRemaining / _cooldown);

        public void Initialize(Transform heroTransform)
        {
            _heroTransform = heroTransform;
            _cooldownRemaining = 0f;
        }

        private void Update()
        {
            if (_cooldownRemaining > 0f)
            {
                _cooldownRemaining = Mathf.Max(0f, _cooldownRemaining - Time.deltaTime);
                UpdateGlow(false);
                return;
            }

            if (!CanInteract())
            {
                UpdateGlow(false);
                return;
            }

            float sqr = (transform.position - _heroTransform.position).sqrMagnitude;
            bool inRange = sqr <= _triggerRadius * _triggerRadius;
            UpdateGlow(inRange);

            if (inRange && Input.GetKeyDown(KeyCode.E))
            {
                Activate();
            }
        }

        private bool CanInteract()
        {
            var hero = GameEconomy.Hero;
            return Time.timeScale > 0f && Application.isFocused && hero &&
                   hero.isActiveAndEnabled && !hero.IsDead && hero.transform == _heroTransform;
        }

        private void Activate()
        {
            _cooldownRemaining = _cooldown;

            var towers = TowerRegistry.All;
            for (int i = 0; i < towers.Count; i++)
            {
                if (towers[i] != null) towers[i].ApplyResonanceBuff(_buffDuration);
            }

            GameEvents.RaiseResonanceActivated();
        }

        private void UpdateGlow(bool active)
        {
            if (_glowObject == null)
            {
                _glowObject = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                _glowObject.name = "ResonanceGlow";
                _glowObject.transform.SetParent(transform, false);
                _glowObject.transform.localScale = Vector3.one * 1.6f;

                var collider = _glowObject.GetComponent<Collider>();
                if (collider != null) Destroy(collider);

                var renderer = _glowObject.GetComponent<MeshRenderer>();
                if (renderer != null)
                {
                    renderer.sharedMaterial = VisualBuilder.CreateMaterial(
                        new Color(VisualBuilder.CrystalTeal.r, VisualBuilder.CrystalTeal.g, VisualBuilder.CrystalTeal.b, 0.35f),
                        0f, 0.8f);
                    renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
            }

            _glowObject.SetActive(active);
        }
    }
}
