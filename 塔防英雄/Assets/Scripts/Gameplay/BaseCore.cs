using System.Collections.Generic;
using Game.Core;
using UnityEngine;

namespace Game.Gameplay
{
    /// <summary>
    /// 基地核心：漏怪扣血，HP 归零触发失败。
    /// </summary>
    // @trace MECH-012
    public sealed class BaseCore : MonoBehaviour
    {
        [SerializeField] private int _maxHealth = 20;

        private int _health;
        private GameObject _crystalObject;

        public int CurrentHealth => _health;
        public int MaxHealth => _maxHealth;
        public bool IsDestroyed => _health <= 0;

        public void Initialize(int maxHealth)
        {
            _maxHealth = Mathf.Max(1, maxHealth);
            _health = _maxHealth;
            GameEvents.RaiseBaseHealthChanged(_health);
        }

        private void OnEnable()
        {
            GameEvents.BaseDamage += OnBaseDamage;
        }

        private void OnDisable()
        {
            GameEvents.BaseDamage -= OnBaseDamage;
        }

        /// <summary>漏怪扣血：收到增量伤害后结算，并对外广播绝对血量。</summary>
        private void OnBaseDamage(int amount)
        {
            _health = Mathf.Clamp(_health - Mathf.Max(0, amount), 0, _maxHealth);
            GameEvents.RaiseBaseHealthChanged(_health);
            Debug.Log($"[BaseCore] 基地受击 {_health}/{_maxHealth}（本次扣血 {amount}）。");

            if (_health <= 0)
            {
                Debug.Log("[BaseCore] 基地被摧毁，判定失败。");
                GameEvents.RaiseBattleStateChanged(BattleState.Defeat);
            }
        }
    }
}
