using System.Collections.Generic;
using Game.Art;
using Game.Core;
using Game.Data;
using UnityEngine;

namespace Game.Gameplay
{
    // 只保留本关的触发计数和二次伤害。额外伤害不会再次触发普攻或塔射击。
    internal sealed class RunCombat
    {
        public readonly RunBoons Boons=new RunBoons();
        readonly int[] hits=new int[RunBoons.Count];
        readonly Queue<Vector3> blasts=new Queue<Vector3>();
        readonly List<EnemyActor> blastTargets=new List<EnemyActor>();
        readonly List<EnemyActor> shockTargets=new List<EnemyActor>();
        bool draining;

        public int Hits(int id)=>hits[id];

        public void Reset()
        {
            Boons.Reset();
            System.Array.Clear(hits,0,hits.Length);
            blasts.Clear();
            blastTargets.Clear();
            shockTargets.Clear();
            ClearArcs();
        }

        public void OnBlade(EnemyActor enemy)
        {
            int rank=Boons.Rank(0);
            if(rank==0)return;
            hits[0]++;
            enemy.Ignite(4*rank,false);
        }

        // 与原溅射合成同一笔伤害。引爆只看本次炮击前的状态。
        public int OnShell(EnemyActor enemy)
        {
            int rank=Boons.Rank(2);
            if(rank==0)return 0;
            hits[2]++;
            bool hot=enemy.Burning;
            enemy.Ignite(4*rank,true);
            if(!hot)return 0;
            GameEvents.RaiseAccent(BattleAccent.Detonation,enemy.transform.position);
            GameEvents.RaiseSplashEffect(enemy.transform.position+Vector3.up*.5f,.9f);
            GameEvents.RaiseCombatCue("blast",enemy.transform.position+Vector3.up*.5f);
            return 10*rank;
        }

        public void OnKill(Vector3 position)
        {
            int rank=Boons.Rank(1);
            if(rank==0)return;
            // 敌人被回收后可能很快复用。连爆只排入死亡坐标，逐个处理而不递归。
            blasts.Enqueue(position);
            if(draining)return;
            draining=true;
            while(blasts.Count>0)
            {
                Vector3 center=blasts.Dequeue();
                hits[1]++;
                GameEvents.RaiseAccent(BattleAccent.DeathBurst,center,scale:2.5f);
                GameEvents.RaiseSplashEffect(center,2.5f);
                GameEvents.RaiseCombatCue("blast",center);
                EnemyRegistry.FindWithin(center,2.5f,blastTargets);
                foreach(var enemy in blastTargets)
                    enemy.TakeDamage(10*rank,center);
            }
            draining=false;
        }

        public int TowerBonus(TowerActor tower,HeroController hero)
        {
            int bonus=0;
            if(Boons.Rank(3)>0 && tower.Config.Kind==TowerConfig.TowerKind.Cannon)
            {
                hits[3]++;
                bonus+=6*Boons.Rank(3);
            }
            if(tower.RallyRemaining>0)bonus+=5*Boons.Rank(9);
            if(Boons.Rank(11)>0 && !hero.IsDead && (tower.transform.position-hero.transform.position).sqrMagnitude<=36)
            {
                hits[11]++;
                GameEvents.RaiseAccent(BattleAccent.Banner,tower.transform.position);
                bonus+=3*Boons.Rank(11);
            }
            return bonus;
        }

        public void OnParry(Vector3 position)
        {
            if(Boons.Rank(9)>0)
            {
                var towers=TowerRegistry.All;
                for(int i=0;i<towers.Count;i++)
                {
                    var tower=towers[i];
                    if(!tower || !tower.IsAlive || (tower.transform.position-position).sqrMagnitude>36)continue;
                    hits[9]++;
                    tower.Rally();
                }
            }
            int rank=Boons.Rank(8);
            if(rank==0)return;
            hits[8]++;
            GameEvents.RaiseAccent(BattleAccent.Shockwave,position,scale:4f);
            GameEvents.RaiseSplashEffect(position,4f);
            EnemyRegistry.FindWithin(position,4f,shockTargets);
            foreach(var enemy in shockTargets)
                if(enemy && !enemy.IsDead)enemy.TakeDamage(18*rank,position);
        }

        public void OnCounter()
        {
            if(Boons.Rank(10)==0)return;
            hits[10]++;
            var hero=GameEconomy.Hero;
            if(hero)GameEvents.RaiseAccent(BattleAccent.Breakthrough,hero.transform.position,hero.transform.forward);
        }

        public int QuakeBonus(EnemyActor enemy)
        {
            int rank=Boons.Rank(7);
            if(rank==0)return 0;
            hits[7]++;
            Vector3 at=enemy.transform.position+Vector3.up*.24f;
            DrawArc(at+Vector3.up*(1.5f+enemy.Config.VisualScale.y),at);
            return 16*rank;
        }

        // 连锁每跳从最近一次命中处重新索敌。本次已打过的目标不重复命中。
        readonly EnemyActor[] visited=new EnemyActor[4];
        public void Chain(EnemyActor first,int id)
        {
            int rank=Boons.Rank(id);
            if(rank==0)return;
            int damage=rank*(id==4?6:id==5?5:14);
            hits[id]+=Jump(first,damage,id==6?3:2);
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

        // 世界坐标固定在命中帧，不跟随已死亡或回池的目标。并发过多时复用最早的电弧。
        struct Arc { public LineRenderer line; public float until; }
        readonly Arc[] arcs=new Arc[16];
        int cursor;
        const float Lifetime=.21f;

        void DrawArc(Vector3 start,Vector3 end)
        {
            if(!GameEconomy.Waves)return;
            GameEvents.RaiseCombatCue("arc",end);
            GameEvents.RaiseAccent(BattleAccent.Lightning,start,end, Lifetime);
            ref Arc arc=ref arcs[cursor];
            cursor=(cursor+1)%arcs.Length;
            if(!arc.line)
            {
                var root=EmberForge.Root(GameEconomy.Waves.transform.parent,"Chain lightning",Vector3.zero);
                var line=arc.line=root.gameObject.AddComponent<LineRenderer>();
                line.useWorldSpace=true;
                line.positionCount=7;
                line.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
                line.receiveShadows=false;
                line.numCornerVertices=2;
                line.sharedMaterial=VisualBuilder.CreateUnlitMaterial(new Color32(128,230,255,255));
            }
            arc.until=Time.time+Lifetime;
            arc.line.enabled=true;
            arc.line.widthMultiplier=.105f;
            Vector3 across=Vector3.Cross(end-start,Vector3.up).normalized;
            if(across.sqrMagnitude<.1f)across=Vector3.right;
            for(int i=0;i<7;i++)
            {
                float t=i/6f;
                float zig=(i%2==0?1:-1)*Mathf.Sin(t*Mathf.PI);
                arc.line.SetPosition(i,Vector3.Lerp(start,end,t)+across*(zig*.19f)+Vector3.up*(.8f*t*(1-t)));
            }
        }

        public void Tick()
        {
            for(int i=0;i<arcs.Length;i++)
            {
                ref Arc arc=ref arcs[i];
                if(!arc.line || !arc.line.enabled)continue;
                float remaining=arc.until-Time.time;
                if(remaining<=0)arc.line.enabled=false;
                else arc.line.widthMultiplier=.105f*remaining/Lifetime;
            }
        }

        public void ClearArcs()
        {
            foreach(var arc in arcs)if(arc.line)arc.line.enabled=false;
        }
    }
}
