using System.Collections.Generic;
using Game.Core;
using UnityEngine;

namespace Game.Gameplay
{
    /// <summary>
    /// 塔注册表：维护已建造的塔，供敌人查询阻挡目标。
    /// </summary>
    // @trace MECH-008
    public static class TowerRegistry
    {
        private static readonly List<TowerActor> _towers = new List<TowerActor>();

        public static IReadOnlyList<TowerActor> All => _towers;

        public static void Register(TowerActor tower)
        {
            if (tower == null) return;
            if (!_towers.Contains(tower)) _towers.Add(tower);
        }

        public static void Unregister(TowerActor tower)
        {
            if (tower == null) return;
            _towers.Remove(tower);
        }

        public static void Clear()
        {
            _towers.Clear();
        }

        /// <summary>找出位于指定位置攻击范围内的、阻止敌人通过的塔。</summary>
        public static TowerActor FindBlockingTower(Vector3 position, float range)
        {
            TowerActor best = null;
            float bestSqr = range * range;

            for (int i = 0; i < _towers.Count; i++)
            {
                var tower = _towers[i];
                if (tower == null || !tower.IsAlive) continue;
                float sqr = (tower.transform.position - position).sqrMagnitude;
                if (sqr <= bestSqr)
                {
                    bestSqr = sqr;
                    best = tower;
                }
            }
            return best;
        }
    }

    /// <summary>
    /// 敌人对象池注册：让敌人死亡时能找到所属的池进行归还。
    /// </summary>
    // @trace MECH-019
    public static class EnemyPoolRegistry
    {
        private static SimpleObjectPool _pool;

        public static void SetPool(SimpleObjectPool pool) => _pool = pool;
        public static SimpleObjectPool GetPool() => _pool;
    }
}
