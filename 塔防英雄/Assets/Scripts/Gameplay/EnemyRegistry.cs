using System.Collections.Generic;
using UnityEngine;

namespace Game.Gameplay
{
    /// <summary>
    /// 敌人注册表：维护活跃敌人列表，供英雄索敌与塔索敌查询。
    /// 用静态列表避免运行时 FindObjectOfType 查找（架构规范硬约束）。
    /// </summary>
    // @trace MECH-008
    public static class EnemyRegistry
    {
        private static readonly List<EnemyActor> _active = new List<EnemyActor>();

        public static IReadOnlyList<EnemyActor> Active => _active;

        public static void Register(EnemyActor enemy)
        {
            if (enemy == null) return;
            if (!_active.Contains(enemy)) _active.Add(enemy);
        }

        public static void Unregister(EnemyActor enemy)
        {
            if (enemy == null) return;
            _active.Remove(enemy);
        }

        public static void Clear()
        {
            _active.Clear();
        }

        /// <summary>按实例 id 查找敌人。供引导层在生成事件里挂接世界血条。</summary>
        public static EnemyActor Find(int instanceId)
        {
            for (int i = 0; i < _active.Count; i++)
            {
                if (_active[i] != null && _active[i].GetInstanceID() == instanceId) return _active[i];
            }
            return null;
        }

        /// <summary>找出距给定位置最近且在射程内的敌人；无目标返回 null。</summary>
        public static EnemyActor FindNearest(Vector3 position, float range)
        {
            EnemyActor best = null;
            float bestSqr = range * range;

            for (int i = 0; i < _active.Count; i++)
            {
                var enemy = _active[i];
                if (enemy == null || enemy.IsDead) continue;
                float sqr = (enemy.transform.position - position).sqrMagnitude;
                if (sqr <= bestSqr)
                {
                    bestSqr = sqr;
                    best = enemy;
                }
            }
            return best;
        }

        /// <summary>找出半径内全部敌人，用于溅射与 AOE 技能。</summary>
        public static void FindWithin(Vector3 position, float radius, List<EnemyActor> results)
        {
            results.Clear();
            float sqr = radius * radius;
            for (int i = 0; i < _active.Count; i++)
            {
                var enemy = _active[i];
                if (enemy == null || enemy.IsDead) continue;
                if ((enemy.transform.position - position).sqrMagnitude <= sqr)
                {
                    results.Add(enemy);
                }
            }
        }
    }
}
