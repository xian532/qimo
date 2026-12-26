using Game.Art;
using Game.Core;
using Game.Data;
using UnityEngine;
using Move = Game.Data.BossMove;

namespace Game.Gameplay
{
    public sealed partial class BossDuel
    {
        public bool Dusk { get; private set; }
        public bool Rotating => sweepLeft > 0;
        public bool RitualBroken => Skill == Move.Ritual && recovery > 0 && interrupted;
        public bool Casting => Winding || Rotating;
        public float CastFraction => Rotating ? 1 - sweepLeft/sweepTime : Progress;
        public string Mantle => Dusk ? "暮" : "朝";
        string PriestLabel => Dusk ? (Phase==1?"暮 · 祷火":Phase==2?"暮 · 熔流":"暮 · 焚天") :
            Phase==1?"朝 · 祷火":Phase==2?"朝 · 熔流":"朝 · 焚天";
        float PriestLean => Winding ? (Skill==Move.Ritual ? 11 : Skill==Move.Cinderfall ? -18 : -8)*Progress :
            Rotating ? -6 : Exposed ? 21*Stagger-14*FollowThrough : 14*FollowThrough;
        int Spin => Dusk ? -1 : 1;

        const float SafeRing = 1.92f, BladeEnd = 6.4f, BladeHalf = .52f;
        const int MaxDrops = 5;
        float sweepLeft, sweepTime, sweepDegrees;
        Vector3 firstDirection;
        Transform wheel, activeFire;
        Transform[] sweepMarks;
        EnemyActor altar;
        uint altarLife;
        bool PillarUp => altar && altar.Summoner==actor && altar.SpawnVersion==altarLife && !altar.IsDead;

        // 陨雨所有落点共享一个结算时刻。相邻圆保持间距，玩家可横穿空隙。
        int drops;
        Vector3[] points;
        Transform[] fall, marks, clocks, embers;
        MeshRenderer[] circles;

        void PreparePriest(EnemySculpt model)
        {
            var all=EnemyRegistry.Active;
            for(int i=0;i<all.Count;i++)
            {
                var second=all[i];
                if (!second || second==actor || second.Boss==null || second.Boss.Form!=BossForm.Priest) continue;
                Dusk=!second.Boss.Dusk;
                break;
            }
            if (model) model.SetVesture(Dusk);
            if (wheel) return;
            PrepareLane();
            sweepMarks=new Transform[2];
            wheel=EmberForge.Root(root,"Solar wheel",Vector3.zero);
            activeFire=EmberForge.Root(wheel,"Burning spokes",Vector3.zero);
            var refuge=VisualBuilder.CreateUnlitMaterial(new Color32(120,237,215,246));
            var ember=VisualBuilder.CreateUnlitMaterial(new Color32(255,102,38,151));
            Flash(wheel,ring,refuge,.02f).localScale=Vector3.one*SafeRing;
            for(int side=0;side<2;side++)
            {
                var axis=EmberForge.Root(wheel,"Sweep path",Vector3.zero);
                axis.localRotation=Quaternion.Euler(0,180*side,0);
                var start=Vector3.forward*SafeRing;
                var scale=new Vector3(BladeHalf,1,BladeEnd-SafeRing);
                var fill=Flash(axis,lane,ember,0);
                fill.localPosition=start;
                fill.localScale=scale;
                var outline=Flash(axis,laneRim,red,.019f);
                outline.localPosition+=start;
                outline.localScale=scale;
                sweepMarks[side]=Flash(axis,arrows,countDodge,.045f);
                sweepMarks[side].localScale=new Vector3(.59f,1,1.54f);
                var blaze=EmberForge.Root(activeFire,"Flame",Vector3.zero);
                blaze.localRotation=axis.localRotation;
                var edge=Flash(blaze,lane,gold,.04f);
                edge.localPosition+=start;
                edge.localScale=new Vector3(.158f,1,BladeEnd-SafeRing);
                for(int j=0;j<10;j++)
                {
                    float z=Mathf.Lerp(SafeRing+.205f,BladeEnd-.205f,j/9f);
                    var shard=EmberForge.Part(blaze,0,0,z,.218f,j%2==0?.78f:.46f,0,EmberForge.Fire,5);
                    shard.GetComponent<MeshRenderer>().sharedMaterial=j%2==0 ? red : gold;
                }
            }
            wheel.gameObject.SetActive(false);
            points=new Vector3[MaxDrops];
            fall=new Transform[MaxDrops];
            marks=new Transform[MaxDrops];
            clocks=new Transform[MaxDrops];
            circles=new MeshRenderer[MaxDrops];
            embers=new Transform[MaxDrops];
            fall[0]=comet;
            for(int i=1;i<MaxDrops;i++)
            {
                marks[i]=EmberForge.Root(actor.transform,"Cinder mark",Vector3.zero);
                Flash(marks[i],circle,field.GetComponent<MeshRenderer>().sharedMaterial,0);
                circles[i]=Flash(marks[i],ring,red,.014f).GetComponent<MeshRenderer>();
                clocks[i]=Flash(marks[i],ring,countBright,.028f);
                fall[i]=Object.Instantiate(comet,actor.transform);
                embers[i]=Flash(actor.transform,ring,gold,.04f);
                marks[i].gameObject.SetActive(false);
                fall[i].gameObject.SetActive(false);
                embers[i].gameObject.SetActive(false);
            }
        }

        void ClearPriest()
        {
            Dusk=false;
            altar=null;
            sweepLeft=0;
            if (!wheel) return;
            wheel.gameObject.SetActive(false);
            HideRain();
        }

        void HideRain()
        {
            for(int i=1;i<drops;i++)
            {
                marks[i].gameObject.SetActive(false);
                fall[i].gameObject.SetActive(false);
                embers[i].gameObject.SetActive(false);
            }
            drops=0;
        }

        void BeginRain(HeroController hero)
        {
            radius=1.56f;
            duration=Phase==3 ? 1.04f : 1.26f;
            center=hero.transform.position;
            center.y=0;
            points[0]=center;
            drops=1;
            float bound=GameEconomy.Waves ? GameEconomy.Waves.Level.GroundSize*.5f-.15f : 19;
            for(int i=0;i<8 && drops<Phase+2;i++)
            {
                float angle=i switch { 0=>90, 1=>-90, 2=>0, 3=>180, _=>45+90*(i-4) };
                var p=center+Quaternion.Euler(0,angle,0)*forward*(i<4?3.94f:5.51f);
                if (Mathf.Abs(p.x)>bound || Mathf.Abs(p.z)>bound) continue;
                points[drops++]=p;
            }
            for(int i=1;i<drops;i++)
            {
                marks[i].position=points[i]+Vector3.up*.134f;
                marks[i].localScale=new Vector3(radius,1,radius);
                clocks[i].localScale=Vector3.one*.03f;
                circles[i].sharedMaterial=red;
                marks[i].gameObject.SetActive(true);
            }
        }

        void DrawRain()
        {
            for(int i=0;i<drops;i++)
            {
                if (i>0)
                {
                    clocks[i].localScale=Vector3.one*Mathf.Max(.03f,Progress);
                    if (GoldWindow && circles[i].sharedMaterial!=gold) circles[i].sharedMaterial=gold;
                }
                if (remaining>.45f) continue;
                var star=fall[i];
                if (!star.gameObject.activeSelf) star.gameObject.SetActive(true);
                float t=remaining/.45f;
                star.SetPositionAndRotation(points[i]+Vector3.up*(.55f+6*t*t)-forward*(1.65f*t),
                    Quaternion.LookRotation(forward)*Quaternion.Euler(-16,360*t,0));
            }
        }

        void LandRain()
        {
            for(int i=1;i<drops;i++)
            {
                fall[i].gameObject.SetActive(false);
                marks[i].gameObject.SetActive(false);
                GameEvents.RaiseEnemyImpact(EnemyFlash.Meteor,points[i],forward,radius);
                embers[i].position=points[i]+Vector3.up*.19f;
                embers[i].gameObject.SetActive(true);
            }
        }

        void StartPriest(HeroController hero)
        {
            if(Skill==Move.FireWheel)
            {
                radius=BladeEnd;
                duration=Phase==3?1.07f:1.34f;
                sweepTime=Phase==3?1.84f:2.18f;
                sweepDegrees=Spin*(Phase==3?208:Phase==2?180:154);
                firstDirection=forward=Quaternion.Euler(0,-Spin*52,0)*forward;
            }
            else if(Skill==Move.Ritual)
            {
                var side=Vector3.Cross(Vector3.up,forward);
                var target=center+forward*2.08f+side*(Spin*1.17f);
                center=FreeGround(target,.54f);
                altar=GameEconomy.Waves.Summon(actor,BossRoster.Pillar,center);
                altarLife=altar ? altar.SpawnVersion : 0;
                radius=5.34f;
                duration=Phase==3?3.15f:3.68f;
            }
            else BeginRain(hero);
            remaining=duration;
            bool spinning=Skill==Move.FireWheel;
            FaceZone(center,forward,circle,ring,spinning?Vector3.one:new Vector3(radius,1,radius));
            if (spinning)
            {
                field.gameObject.SetActive(false);
                border.gameObject.SetActive(false);
                timer.gameObject.SetActive(false);
                foreach(var mark in sweepMarks)
                {
                    mark.localPosition=new Vector3(-Spin*.77f,.052f,4.76f);
                    mark.localRotation=Quaternion.Euler(0,Spin*90,0);
                    mark.gameObject.SetActive(true);
                }
                activeFire.gameObject.SetActive(false);
                wheel.gameObject.SetActive(true);
            }
        }

        bool WheelHit(Vector3 delta,Vector3 axis)
        {
            float z=Mathf.Abs(Vector3.Dot(delta,axis));
            return z>=SafeRing && z<=BladeEnd && Mathf.Abs(delta.x*axis.z-delta.z*axis.x)<=BladeHalf;
        }

        void TurnWheel(HeroController hero,float dt)
        {
            float old=sweepDegrees*(1-sweepLeft/sweepTime);
            sweepLeft=Mathf.Max(0,sweepLeft-dt);
            float angle=sweepDegrees*(1-sweepLeft/sweepTime);
            forward=Quaternion.Euler(0,angle,0)*firstDirection;
            root.rotation=Quaternion.LookRotation(forward);
            activeFire.localScale=new Vector3(1,.91f+.17f*Mathf.Cos(Time.time*21),1);
            if (!struck && hero && !hero.IsDead)
            {
                // 每个分段远端转过的距离小于半条火线，低帧率下也不会从玩家身上跳过去。
                int slices=Mathf.Max(1,Mathf.CeilToInt(Mathf.Abs(angle-old)/3.5f));
                var delta=hero.transform.position-center;
                for(int i=0;i<=slices;i++)
                {
                    float a=Mathf.Lerp(old,angle,i/(float)slices);
                    if(!WheelHit(delta,Quaternion.Euler(0,a,0)*firstDirection))continue;
                    struck=true;
                    hero.TakeDamage(Power(hero,1.09f),actor.transform.position);
                    break;
                }
            }
            if (Rotating) return;
            root.gameObject.SetActive(false);
            wheel.gameObject.SetActive(false);
            recovery=.68f;
            cooldown=1.3f;
        }

        bool ResolvePriest(HeroController hero,float overdue)
        {
            if(Skill==Move.Cinderfall)
            {
                LandRain();
                return false;
            }
            if(Skill==Move.FireWheel)
            {
                recovery=0;
                sweepLeft=sweepTime;
                struck=false;
                root.gameObject.SetActive(true);
                foreach(var mark in sweepMarks) mark.gameObject.SetActive(false);
                activeFire.gameObject.SetActive(true);
                GameEvents.RaiseEnemyImpact(EnemyFlash.Wheel,center,new Vector3(SafeRing,BladeHalf,BladeEnd),sweepTime,activeFire);
                GameEvents.RaiseHeroAbilityUsed("slam");
                TurnWheel(hero,overdue);
                return true;
            }
            if(PillarUp) altar.Dismiss();
            altar=null;
            Burst(center,radius);
            if(hero && !hero.IsDead && Threatens(hero.transform.position))
                hero.TakeDamage(Power(hero,1.44f),center);
            return true;
        }

        bool NextPriest(HeroController hero,float sqrDistance,float dt)
        {
            if (sqrDistance>7.25f*7.25f) return false;
            if (cooldown<=0 && !AllyPreparing())
            {
                int index=(sequence+++(Dusk?2:0)+Phase-1)%3;
                Begin(hero,index==0?Move.FireWheel:index==1?Move.Ritual:Move.Cinderfall);
                return true;
            }
            if (TowerRegistry.FindBlockingTower(actor.transform.position,actor.Config.AttackRange))return false;
            var toHero=hero.transform.position-actor.transform.position;
            toHero.y=0;
            if(toHero.sqrMagnitude>.01f)actor.transform.rotation=Quaternion.LookRotation(toHero);

            // 同路进入战场时向两侧散开，避免两个浮空法袍重叠。不得横移穿入防御塔。
            var units=EnemyRegistry.Active;
            for(int i=0;i<units.Count;i++)
            {
                var other=units[i];
                if(!other || other==actor || other.Boss==null || other.Boss.Form!=BossForm.Priest)continue;
                var away=actor.transform.position-other.transform.position;
                if(away.sqrMagnitude>3.6f*3.6f)continue;
                var heading=Vector3.Cross(Vector3.up,actor.transform.forward);
                if (Mathf.Abs(Vector3.Dot(heading,away))>.05f)
                    heading*=Mathf.Sign(Vector3.Dot(heading,away));
                else heading*=Spin;
                float step=dt*1.33f;
                var next=actor.transform.position+heading*step;
                float bound=GameEconomy.Waves.Level.GroundSize*.5f-.72f;
                if (Mathf.Abs(next.x)<bound && Mathf.Abs(next.z)<bound &&
                    !Physics.SphereCast(actor.transform.position+Vector3.up*.93f,.69f,heading,out _,
                        step+.03f,WorldGeometry.SolidMask,QueryTriggerInteraction.Ignore))
                    actor.transform.position=next;
                return true;
            }
            return sqrDistance<4.5f*4.5f;
        }
    }
}
