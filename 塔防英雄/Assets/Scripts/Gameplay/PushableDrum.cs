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

        private void Awake()
        {
            _body = GetComponent<Rigidbody>();
            if (_body == null) _body = gameObject.AddComponent<Rigidbody>();
            _body.mass = _mass;
            _body.drag = _drag;
            _body.angularDrag = 2f;
            _body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            _body.interpolation = RigidbodyInterpolation.Interpolate;
            _body.constraints = RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;
        }

        public void Initialize()
        {
            _body.velocity = Vector3.zero;
            _body.angularVelocity = Vector3.zero;
        }

        private void OnCollisionEnter(Collision collision)
        {
            if (collision.contactCount == 0 || !collision.collider.TryGetComponent<EnemyActor>(out var enemy) ||
                !enemy.isActiveAndEnabled || enemy.IsDead) return;

            var direction = -collision.GetContact(0).normal;
            direction.y = 0f;
            if (direction.sqrMagnitude < .01f) return;
            direction.Normalize();
            // 只结算实际接触的水平法向速度，忽略下落和擦边。
            float speed = Mathf.Abs(Vector3.Dot(collision.relativeVelocity, direction));
            if (speed < _minImpactSpeed) return;
            var point = collision.GetContact(0).point;
            enemy.TakeDamage(Mathf.RoundToInt(_collisionDamage), _body.position);
            if (enemy && enemy.isActiveAndEnabled && !enemy.IsDead)
                enemy.KnockBack(direction * _knockbackForce);
            GameEvents.RaiseSplashEffect(point, .85f);
        }

        public void Push(Vector3 direction, float targetSpeed)
        {
            if (!_body || targetSpeed <= 0f || direction.sqrMagnitude < .001f) return;
            direction.Normalize();
            float delta = targetSpeed - Vector3.Dot(_body.velocity, direction);
            if (delta > 0f)
                _body.AddForce(direction * Mathf.Min(delta, 56f * Time.fixedDeltaTime), ForceMode.VelocityChange);
        }
    }
}
