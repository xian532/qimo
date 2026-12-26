using UnityEngine;

namespace Game.Presentation
{
    /// <summary>
    /// 角色动画状态机驱动器：把逻辑状态映射到 Animator 参数，驱动 Idle/Walk/Attack/Dead 四态。
    /// 步伐、起伏及挥砍均由 DawnGuard 在骨架上完成，角色根节点只受战斗逻辑驱动。
    /// </summary>
    // @trace MECH-020
    public sealed class ActorAnimatorDriver : MonoBehaviour
    {
        [SerializeField] private Animator _animator;

        private static readonly int SpeedHash = Animator.StringToHash("Speed");
        private static readonly int AttackHash = Animator.StringToHash("Attack");
        private static readonly int DeadHash = Animator.StringToHash("Dead");

        public void Initialize(Animator animator)
        {
            _animator = animator;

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
        }

        public void SetDead(bool dead)
        {
            if (_animator != null) _animator.SetBool(DeadHash, dead);
        }
    }
}
