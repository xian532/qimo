using Game.Core;
using UnityEngine;

namespace Game.Presentation
{
    /// <summary>
    /// 角色动画状态机驱动器：把逻辑状态映射到 Animator 参数，驱动 Idle/Walk/Attack/Dead 四态。
    /// 无外部动画资源时由程序化摆动补足表现，Animator 本身仍保留完整状态机结构。
    /// </summary>
    // @trace MECH-020
    public sealed class ActorAnimatorDriver : MonoBehaviour
    {
        [SerializeField] private Animator _animator;
        [SerializeField] private float _bobAmplitude = 0.12f;
        [SerializeField] private float _bobFrequency = 9f;

        private float _stateHash;
        private float _attackTimer;
        private bool _dead;

        private static readonly int SpeedHash = Animator.StringToHash("Speed");
        private static readonly int AttackHash = Animator.StringToHash("Attack");
        private static readonly int DeadHash = Animator.StringToHash("Dead");

        private float _appliedOffsetY;

        public void Initialize(Animator animator)
        {
            _animator = animator;
            _appliedOffsetY = 0f;

            if (_animator != null)
            {
                _animator.SetFloat(SpeedHash, 0f);
                _animator.SetBool(DeadHash, false);
            }
        }

        /// <summary>由外部按逻辑状态驱动表现，状态机本身不反过来改逻辑状态。</summary>
        public void SetMoving(bool moving, float normalizedSpeed)
        {
            if (_animator == null) return;
            _animator.SetFloat(SpeedHash, moving ? Mathf.Clamp01(normalizedSpeed) : 0f);
        }

        public void TriggerAttack()
        {
            if (_animator == null) return;
            _animator.SetTrigger(AttackHash);
            _attackTimer = 0.25f;
        }

        public void SetDead(bool dead)
        {
            _dead = dead;
            if (_animator != null) _animator.SetBool(DeadHash, dead);
        }

        private void Update()
        {
            // 程序化步态起伏：状态机负责状态切换，程序化动画负责占位表现。
            // 注意：本组件与 HeroController 挂在同一物体上，绝不能把 localPosition 覆写成基准值，
            // 否则会把英雄每帧的位移清零（英雄动不了的根因）；这里只叠加「相对上一帧的起伏增量」。
            float targetOffset = 0f;
            if (_dead)
            {
                // 阵亡下沉：对应旧版 Dead 片段的 -0.35 偏移，改由驱动器做，不再写进动画片段
                targetOffset = -0.35f;
            }
            else if (_attackTimer > 0f)
            {
                _attackTimer -= Time.deltaTime;
                targetOffset = Mathf.Sin(Time.time * 12f) * 0.05f;
            }
            else
            {
                float speed = _animator != null ? _animator.GetFloat(SpeedHash) : 0f;
                if (speed > 0.05f)
                {
                    targetOffset = Mathf.Sin(Time.time * _bobFrequency) * _bobAmplitude * speed;
                }
            }

            float delta = targetOffset - _appliedOffsetY;
            if (Mathf.Abs(delta) > 0.00001f)
            {
                Vector3 p = transform.localPosition;
                p.y += delta;
                transform.localPosition = p;
                _appliedOffsetY = targetOffset;
            }
        }
    }
}
