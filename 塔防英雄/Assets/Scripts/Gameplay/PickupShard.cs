using Game.Core;
using UnityEngine;

namespace Game.Gameplay
{
    /// <summary>
    /// 交互元素一：可拾取碎片。走到附近按 E 拾取，12 秒未拾取则自动磁吸飞向基地。
    /// </summary>
    // @trace MECH-014
    public sealed class PickupShard : MonoBehaviour
    {
        [SerializeField] private int _goldValue = 10;
        [SerializeField] private float _lifetime = 12f;
        [SerializeField] private float _pickupRadius = 1.5f;
        [SerializeField] private float _magnetRadius = 3.0f;
        [SerializeField] private float _magnetSpeed = 6f;

        private Transform _heroTransform;
        private Vector3 _basePosition;
        private float _age;
        private bool _collected;

        public int GoldValue => _goldValue;
        public bool CanPickUp { get; private set; }

        public void Initialize(Transform heroTransform, Vector3 basePosition)
        {
            _heroTransform = heroTransform;
            _basePosition = basePosition;
            _age = 0f;
            _collected = false;
        }

        private void Update()
        {
            CanPickUp = false;
            if (_collected || Time.timeScale <= 0f) return;
            // 关卡预加载时英雄尚未出战，浏览主菜单不消耗拾取时间。
            var hero = GameEconomy.Hero;
            if (!hero || !hero.isActiveAndEnabled || hero.transform != _heroTransform) return;

            _age += Time.deltaTime;

            // 磁吸兜底：超时后飞向基地
            if (_age >= _lifetime)
            {
                // 到达基地后收起过期晶片，避免在终点两侧来回穿越。仅手动拾取发放金币。
                if (MoveTowards(_basePosition, _magnetSpeed)) Destroy(gameObject);
                return;
            }

            if (hero.IsDead) return;

            float sqr = (transform.position - _heroTransform.position).sqrMagnitude;
            if (sqr <= _pickupRadius * _pickupRadius)
            {
                // 按 E 拾取
                CanPickUp = Application.isFocused;
                if (CanPickUp && Input.GetKeyDown(KeyCode.E))
                {
                    Collect();
                }
            }
            else if (sqr <= _magnetRadius * _magnetRadius)
            {
                MoveTowards(_heroTransform.position, _magnetSpeed * 0.6f);
            }

            // 轻微上下浮动，提升可读性
            transform.position = new Vector3(transform.position.x,
                Mathf.Sin(_age * 2.2f) * 0.12f + 0.5f,
                transform.position.z);
        }

        private bool MoveTowards(Vector3 target, float speed)
        {
            target.y = transform.position.y;
            transform.position = Vector3.MoveTowards(transform.position, target, speed * Time.deltaTime);
            return (target - transform.position).sqrMagnitude < .0001f;
        }

        private void Collect()
        {
            if (_collected) return;
            CanPickUp = false;
            _collected = true;
            GameEvents.RaiseShardPickedUp(_goldValue);
            GameEvents.RaiseGoldChanged(_goldValue);
            Destroy(gameObject);
        }
    }
}
