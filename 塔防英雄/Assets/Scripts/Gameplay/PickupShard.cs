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

        public void Initialize(Transform heroTransform, Vector3 basePosition)
        {
            _heroTransform = heroTransform;
            _basePosition = basePosition;
            _age = 0f;
            _collected = false;
        }

        private void Update()
        {
            if (_collected) return;

            _age += Time.deltaTime;

            // 磁吸兜底：超时后飞向基地
            if (_age >= _lifetime)
            {
                MoveTowards(_basePosition, _magnetSpeed);
                return;
            }

            if (_heroTransform == null) return;

            float sqr = (transform.position - _heroTransform.position).sqrMagnitude;
            if (sqr <= _pickupRadius * _pickupRadius)
            {
                // 按 E 拾取
                if (Input.GetKeyDown(KeyCode.E))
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

        private void MoveTowards(Vector3 target, float speed)
        {
            Vector3 direction = target - transform.position;
            direction.y = 0f;
            if (direction.sqrMagnitude < 0.01f) return;
            transform.position += direction.normalized * speed * Time.deltaTime;
        }

        private void Collect()
        {
            _collected = true;
            GameEvents.RaiseShardPickedUp(_goldValue);
            GameEvents.RaiseGoldChanged(_goldValue);
            Destroy(gameObject);
        }
    }
}
