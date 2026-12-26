using Game.Core;
using Game.Data;
using UnityEngine;

namespace Game.Gameplay
{
    // 召唤物参与索敌、集火和本波存活计数，独立退出，不发击杀收益、不漏到基地。
    public sealed partial class WaveManager
    {
        EnemyConfig egg, hatchling, pillar;

        static EnemyConfig TemporaryUnit(string id,string label,int health,float speed,int damage,
            float range,Vector3 size)
        {
            var config = ScriptableObject.CreateInstance<EnemyConfig>();
            config.hideFlags = HideFlags.DontSave;
            config.Configure(id,label,health,speed,0,damage,1.65f,range,
                0,0,0,0,12,0,0,size,Color.white);
            return config;
        }

        internal EnemyActor Summon(EnemyActor owner,string id,Vector3 position)
        {
            if (!owner || owner.IsDead || !owner.isActiveAndEnabled || owner.Boss == null) return null;
            EnemyConfig unit;
            switch(id)
            {
                case BossRoster.Egg:
                    if (!egg) egg = TemporaryUnit(id,"裂隙卵囊",30,0,0,0,new Vector3(1.04f,1.45f,1.04f));
                    unit=egg;
                    break;
                case BossRoster.Hatchling:
                    if (!hatchling) hatchling = TemporaryUnit(id,"裂隙幼蛛",26,3.65f,9,1.18f,new Vector3(.66f,.76f,.66f));
                    unit=hatchling;
                    break;
                case BossRoster.Pillar:
                    if (!pillar) pillar = TemporaryUnit(id,"聚焰祭柱",44,0,0,0,new Vector3(.98f,2.15f,.98f));
                    unit=pillar;
                    break;
                default: return null;
            }
            var boost=FullBossPressure ? PressureAt(CurrentWaveIndex) : default;
            var minion=SpawnFromPool(unit,false,BossForm.Lord,position,owner,boost);
            _aliveEnemies++;
            return minion;
        }

        void OnDestroy()
        {
            if (pillar) Destroy(pillar);
            if (egg) Destroy(egg);
            if (hatchling) Destroy(hatchling);
        }
    }

    public sealed partial class EnemyActor
    {
        public EnemyActor Summoner { get; private set; }
        public bool IsObjective => Summoner && _config.EnemyId != BossRoster.Hatchling;
        float summonLife;

        void TickSummon()
        {
            if (!Summoner || Summoner.IsDead || !Summoner.isActiveAndEnabled)
            {
                Dismiss();
                return;
            }
            if (_config.EnemyId != BossRoster.Hatchling) return;
            summonLife -= Time.deltaTime;
            if (summonLife <= 0) { Dismiss(); return; }
            if (!_hero || _hero.IsDead) return;
            var target=_hero.transform.position;
            if ((target-transform.position).sqrMagnitude > _config.AttackRange*_config.AttackRange)
            {
                _stateMachine.TryChange(EnemyState.Chasing);
                MoveTowards(target,marchSpeed);
            }
            else
            {
                _stateMachine.TryChange(EnemyState.Attacking);
                UpdateAttacking();
            }
        }

        internal void Dismiss()
        {
            if (IsDead || !isActiveAndEnabled) return;
            _stateMachine.TryChange(EnemyState.Dead);
            EnemyRegistry.Unregister(this);
            GameEvents.RaiseSummonRemoved(GetInstanceID());
            var pool=EnemyPoolRegistry.GetPool();
            if (pool) pool.Release(this);
            else Destroy(gameObject);
        }

        void DismissRetinue()
        {
            var units=EnemyRegistry.Active;
            for(int i=units.Count-1;i>=0;i--)
            {
                var unit=units[i];
                if (unit && unit.Summoner == this) unit.Dismiss();
            }
        }
    }
}
