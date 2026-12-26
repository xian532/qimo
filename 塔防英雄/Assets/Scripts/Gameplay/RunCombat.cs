using System.Collections.Generic;
using Game.Core;
using Game.Data;
using UnityEngine;

namespace Game.Gameplay
{
    // 瞬时反馈只保存命中坐标，避免跟随已回池的敌人。选卡演出才跟随英雄。
    public readonly struct RogueEffect
    {
        public readonly BoonId Id;
        public readonly Fusion Synergy;
        public readonly int Rank;
        public readonly Vector3 Point;
        public readonly float Radius;
        public readonly Transform Owner;

        public static event System.Action<RogueEffect> Played;
        public static event System.Action Cleared;

        RogueEffect(BoonId id,Fusion synergy,int rank,Vector3 point,float radius,Transform owner)
        {
            Id=id; Synergy=synergy; Rank=rank; Point=point; Radius=radius; Owner=owner;
        }

        internal static void Play(BoonId id,int rank,Vector3 point,float radius=0,Transform owner=null)
            => Played?.Invoke(new RogueEffect(id,Fusion.None,rank,point,radius,owner));
        internal static void Fuse(Fusion fusion,Vector3 point,Transform owner=null)
            => Played?.Invoke(new RogueEffect(BoonId.Count,fusion,1,point,0,owner));
        internal static void Clear()=>Cleared?.Invoke();
    }

    // 只保留本关的触发计数和二次伤害。额外伤害不会再次触发普攻或塔射击。
    internal sealed class RunCombat
    {
        public readonly RunBoons Boons=new RunBoons();
        readonly int[] hits=new int[RunBoons.Count];
        readonly Queue<(Vector3 center,float radius,int damage)> blasts=new Queue<(Vector3,float,int)>();
        int meteorKills,bountyKills;
        readonly List<EnemyActor> blastTargets=new List<EnemyActor>();
        readonly List<EnemyActor> shockTargets=new List<EnemyActor>();
        bool draining;

        public int Hits(int id)=>hits[id];

        public void Reset()
        {
            Boons.Reset();
            System.Array.Clear(hits,0,hits.Length);
            meteorKills=bountyKills=0;
            draining=false;
            blasts.Clear();
            blastTargets.Clear();
            shockTargets.Clear();
            RogueEffect.Clear();
        }

        // 在事件发生时计数。查询面板数值或计算预览不会增加触发次数。
        public float Proc(BoonId id,Vector3 point,float radius=0)
        {
            int rank=Boons.Rank(id);
            if(rank==0)return 0;
            hits[(int)id]++;
            RogueEffect.Play(id,rank,point,radius);
            return Boons.Value(id);
        }

        public float Expand(BoonId id,Vector3 point,float radius)
        {
            float result=radius+Boons.Value(id);
            Proc(id,point,result);
            return result;
        }

        public int OnBlade(EnemyActor enemy,bool sweep)
        {
            int fire=(int)Proc(BoonId.BladeFire,enemy.transform.position);
            if(fire>0)enemy.Ignite(fire,false);
            int bonus=sweep?(int)Proc(BoonId.Finisher,enemy.transform.position):0;
            if(enemy.HealthRatio>=.8f)bonus+=(int)Proc(BoonId.Opener,enemy.transform.position);
            return bonus;
        }

        public void OnDash(Vector3 position)
        {
            if(Boons.Rank(BoonId.DashBolt)==0)return;
            var target=EnemyRegistry.FindNearest(position,6f);
            if(!target)return;
            var point=target.transform.position;
            DrawArc(point+Vector3.up*4,point+Vector3.up*.5f);
            target.TakeDamage((int)Proc(BoonId.DashBolt,point),position);
        }

        public int Incoming(EnemyActor enemy,int amount)
        {
            if(Boons.Rank(BoonId.Execute)==0 || enemy.HealthRatio>.3f)return amount;
            return Mathf.RoundToInt(amount*(1+Proc(BoonId.Execute,enemy.transform.position)*.01f));
        }

        // 与原溅射合成同一笔伤害。引爆只看本次炮击前的状态。
        public int OnShell(EnemyActor enemy)
        {
            int power=(int)Proc(BoonId.IgniteShell,enemy.transform.position);
            if(power==0)return 0;
            bool hot=enemy.Burning;
            enemy.Ignite(power,true);
            if(!hot)return 0;
            GameEvents.RaiseAccent(BattleAccent.Detonation,enemy.transform.position);
            GameEvents.RaiseSplashEffect(enemy.transform.position+Vector3.up*.5f,.9f);
            GameEvents.RaiseCombatCue("blast",enemy.transform.position+Vector3.up*.5f);
            return 10*Boons.Rank(BoonId.IgniteShell);
        }

        public void OnKill(Vector3 position,HeroController hero)
        {
            if(Boons.Rank(BoonId.Bounty)>0 && ++bountyKills>=4)
            {
                bountyKills=0;
                GameEvents.RaiseGoldChanged((int)Proc(BoonId.Bounty,position));
            }
            Heal(hero,BoonId.Siphon);

            // 只记录死亡坐标和本次伤害。连爆引发的新击杀在同一队列末尾处理。
            if(Boons.Rank(BoonId.DeathBurst)>0)
                blasts.Enqueue((position,2.5f,(int)Proc(BoonId.DeathBurst,position,2.5f)));
            if(Boons.Rank(BoonId.Meteor)>0 && ++meteorKills>=5)
            {
                meteorKills=0;
                blasts.Enqueue((position,4f,(int)Proc(BoonId.Meteor,position,4f)));
            }
            if(draining || blasts.Count==0)return;
            draining=true;
            try
            {
                while(blasts.Count>0)
                {
                    var (center,radius,damage)=blasts.Dequeue();
                    // 强化动画已绘制爆炸边界，密集连爆仍保留每个落点的短促火星。
                    GameEvents.RaiseCombatCue("blast",center);
                    EnemyRegistry.FindWithin(center,radius,blastTargets);
                    foreach(var enemy in blastTargets)
                        if(enemy && !enemy.IsDead)enemy.TakeDamage(damage,center);
                }
            }
            finally {draining=false;}
        }

        void Heal(HeroController hero,BoonId id)
        {
            if(Boons.Rank(id)>0 && !hero.IsDead && hero.CurrentHealth<hero.MaxHealth)
                hero.RestoreHealth((int)Proc(id,hero.transform.position));
        }

        public float TowerArmor(EnemyActor target)
        {
            float armor=target.Armor;
            return armor>0 ? Mathf.Max(0,armor-Proc(BoonId.Siege,target.transform.position)) : armor;
        }

        public int TowerImpact(EnemyActor target)
        {
            int bonus=target.IsElite || target.Boss!=null ? (int)Proc(BoonId.Hunt,target.transform.position) : 0;
            if(Boons.Has(Fusion.ColdFire) && target.Slowed)
            {
                bonus+=5;
                RogueEffect.Fuse(Fusion.ColdFire,target.transform.position);
            }
            return bonus;
        }

        public float ShotInterval(TowerActor tower,float interval)
        {
            bool triad=Boons.Has(Fusion.Triad);
            if(triad)RogueEffect.Fuse(Fusion.Triad,tower.transform.position);
            float speed=triad?1.1f:1f;
            if(tower.Config.Kind==TowerConfig.TowerKind.Arrow)speed*=1+Proc(BoonId.QuickBow,tower.transform.position)*.01f;
            return interval/speed;
        }

        public int TowerBonus(TowerActor tower,HeroController hero,Vector3 muzzle)
        {
            int bonus=0;
            switch(tower.Config.Kind)
            {
                case TowerConfig.TowerKind.Cannon: bonus+=(int)Proc(BoonId.Powder,muzzle);break;
                case TowerConfig.TowerKind.Arrow: bonus+=(int)Proc(BoonId.Arrowhead,muzzle);break;
                case TowerConfig.TowerKind.Frost: bonus+=(int)Proc(BoonId.FrostBolt,muzzle);break;
            }
            if(tower.RallyRemaining>0)bonus+=(int)Boons.Value(BoonId.Rally);
            if(Boons.Rank(BoonId.Banner)>0 && !hero.IsDead && (tower.transform.position-hero.transform.position).sqrMagnitude<=36)
            {
                bonus+=(int)Proc(BoonId.Banner,tower.transform.position);
            }
            return bonus;
        }

        public void OnParry(HeroController hero)
        {
            Vector3 position=hero.transform.position;
            Heal(hero,BoonId.ParryHeal);
            if(Boons.Rank(BoonId.Rally)>0 || Boons.Rank(BoonId.Repair)>0)
            {
                var towers=TowerRegistry.All;
                for(int i=0;i<towers.Count;i++)
                {
                    var tower=towers[i];
                    if(!tower || !tower.IsAlive || (tower.transform.position-position).sqrMagnitude>36)continue;
                    if(Boons.Rank(BoonId.Rally)>0)
                    {
                        Proc(BoonId.Rally,tower.transform.position);
                        tower.Rally();
                    }
                    if(tower.Health<tower.MaxHealth && Boons.Rank(BoonId.Repair)>0)
                        tower.Repair((int)Proc(BoonId.Repair,tower.transform.position));
                }
            }
            int damage=(int)Proc(BoonId.Shockwave,position,4f);
            if(damage==0)return;
            GameEvents.RaiseAccent(BattleAccent.Shockwave,position,scale:4f);
            GameEvents.RaiseSplashEffect(position,4f);
            EnemyRegistry.FindWithin(position,4f,shockTargets);
            foreach(var enemy in shockTargets)
                if(enemy && !enemy.IsDead)enemy.TakeDamage(damage,position);
        }

        public void OnCounter(HeroController hero)
        {
            if(Proc(BoonId.Counter,hero.transform.position)==0)return;
            GameEvents.RaiseAccent(BattleAccent.Breakthrough,hero.transform.position,hero.transform.forward);
        }

        public int QuakeBonus(EnemyActor enemy)
        {
            int damage=(int)Proc(BoonId.Quake,enemy.transform.position);
            if(damage==0)return 0;
            Vector3 at=enemy.transform.position+Vector3.up*.24f;
            DrawArc(at+Vector3.up*(1.5f+enemy.Config.VisualScale.y),at);
            return damage;
        }

        // 连锁每跳从最近一次命中处重新索敌。本次已打过的目标不重复命中。
        readonly EnemyActor[] visited=new EnemyActor[5];
        public void Chain(EnemyActor first,BoonId id)
        {
            int damage=(int)Boons.Value(id);
            int hops=id==BoonId.ArcCounter?3:id==BoonId.IceArc?1:2;
            if(damage>0)ChainHits(first,id,damage,hops);
            if((id==BoonId.ArcBlade || id==BoonId.ArcCounter) && Boons.Rank(BoonId.Tempest)>0)
                ChainHits(first,BoonId.Tempest,(int)Boons.Value(BoonId.Tempest),4);
        }

        void ChainHits(EnemyActor first,BoonId id,int damage,int hops)
        {
            var at=first.transform.position;
            int count=Jump(first,damage,hops);
            if(count==0)return;
            hits[(int)id]+=count;
            RogueEffect.Play(id,Boons.Rank(id),at);
        }

        public void ThunderShell(EnemyActor first)
        {
            if(!Boons.Has(Fusion.ThunderShell))return;
            var at=first.transform.position;
            if(Jump(first,10,2)>0)RogueEffect.Fuse(Fusion.ThunderShell,at);
        }

        // 风暴箭的独立一跳不要求选过跃电箭，也不计入其触发次数。
        public bool StormArrow(EnemyActor first)=>Jump(first,12,1)>0;

        int Jump(EnemyActor first,int damage,int hops)
        {
            int count=0;
            var enemies=EnemyRegistry.Active;
            var from=first.transform.position;
            float height=first.Config.VisualScale.y*.6f;
            visited[0]=first;
            for(int hop=1;hop<=hops;hop++)
            {
                EnemyActor next=null;
                float best=16f;
                for(int i=0;i<enemies.Count;i++)
                {
                    var candidate=enemies[i];
                    if(!candidate || candidate.IsDead)continue;
                    float distance=(candidate.transform.position-from).sqrMagnitude;
                    if(distance>best)continue;
                    bool used=false;
                    for(int j=0;j<hop;j++)
                        if(visited[j]==candidate){used=true;break;}
                    if(used)continue;
                    next=candidate;
                    best=distance;
                }
                if(!next)break;
                visited[hop]=next;
                var point=next.transform.position;
                float nextHeight=next.Config.VisualScale.y*.6f;
                DrawArc(from+Vector3.up*height,point+Vector3.up*nextHeight);
                count++;
                next.TakeDamage(damage,from);
                from=point;
                height=nextHeight;
            }
            System.Array.Clear(visited,0,visited.Length);
            return count;
        }

        // 电弧统一由 BattleLight 绘制，命中声与跳数不受视觉节流影响。
        static void DrawArc(Vector3 start,Vector3 end)
        {
            if(!GameEconomy.Waves)return;
            GameEvents.RaiseCombatCue("arc",end);
            GameEvents.RaiseAccent(BattleAccent.Lightning,start,end,.21f);
        }
    }
}
