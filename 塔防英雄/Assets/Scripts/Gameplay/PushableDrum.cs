using System.Collections.Generic;
using Game.Core;
using UnityEngine;

namespace Game.Gameplay
{
    /// <summary>
    /// 交互元素二：可推动石鼓。Rigidbody 刚体，可被英雄推动，撞到敌人造成伤害并击退。
    /// </summary>
    // @trace MECH-015
    public sealed class PushableDrum : MonoBehaviour
    {
        [SerializeField] private float _mass = 8f;
        [SerializeField] private float _drag = 2f;
        [SerializeField] private float _collisionDamage = 30f;
        [SerializeField] private float _knockbackForce = 6f;
        [SerializeField] private float _minImpactSpeed = 1.5f;

        private Rigidbody _body;
        private Vector3 _previousVelocity;

        private void Awake()
        {
            _body = GetComponent<Rigidbody>();
            if (_body == null) _body = gameObject.AddComponent<Rigidbody>();
            _body.mass = _mass;
            _body.drag = _drag;
            _body.angularDrag = 2f;
            _body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            _body.interpolation = RigidbodyInterpolation.Interpolate;
        }

        public void Initialize()
        {
            _previousVelocity = _body != null ? _body.velocity : Vector3.zero;
        }

        private void FixedUpdate()
        {
            if (_body == null) return;

            Vector3 velocity = _body.velocity;
            float speed = velocity.magnitude;

            if (speed >= _minImpactSpeed && _previousVelocity.magnitude < _minImpactSpeed)
            {
                // 速度刚跨过阈值，视为一次撞击
                ApplyImpactDamage(velocity.normalized);
            }

            _previousVelocity = velocity;
        }

        private void ApplyImpactDamage(Vector3 direction)
        {
            var hits = Physics.OverlapSphere(transform.position + direction * 0.6f, 0.9f);
            foreach (var hit in hits)
            {
                var enemy = hit.GetComponent<EnemyActor>();
                if (enemy == null) continue;

                enemy.TakeDamage(Mathf.RoundToInt(_collisionDamage), transform.position);

                // 击退
                var enemyBody = hit.GetComponent<Rigidbody>();
                if (enemyBody != null)
                {
                    enemyBody.AddForce(direction * _knockbackForce, ForceMode.Impulse);
                }
            }
        }

        /// <summary>英雄推石鼓：向推动方向施加力。</summary>
        public void Push(Vector3 direction, float force)
        {
            if (_body == null || direction.sqrMagnitude < 0.001f) return;
            _body.AddForce(direction.normalized * force, ForceMode.Impulse);
        }
    }
}
