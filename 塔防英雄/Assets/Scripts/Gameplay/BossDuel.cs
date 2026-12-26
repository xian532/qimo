using Game.Art;
using Game.Core;
using Game.Data;
using Move = Game.Data.BossMove;
using UnityEngine;

namespace Game.Gameplay
{
    // 招式开始时固定落点和朝向。地面预警与伤害检测共用同一组尺寸。
    public sealed partial class BossDuel
    {
        public BossForm Form { get; private set; }
        public string Name => BossRoster.Name(Form);
        public string TargetName => Form == BossForm.Priest ? (Dusk ? "熔冠祭司 · 暮" : "熔冠祭司 · 朝") : Name;
        public int Phase => Form == BossForm.Lord ? (actor.HealthRatio <= .5f ? 2 : 1) :
            actor.HealthRatio <= 1f / 3 ? 3 : actor.HealthRatio <= 2f / 3 ? 2 : 1;
        public string PhaseLabel => Form == BossForm.Lord ? (Phase == 2 ? "狂怒" : "守势") :
            Form == BossForm.Priest ? PriestLabel :
            Form == BossForm.Matriarch ? (Phase == 1 ? "织巢" : Phase == 2 ? "孵群" : "狂猎") :
            Phase == 1 ? "岩甲" : Phase == 2 ? "熔裂" : "过热";
        public bool CoreOpen => Form == BossForm.Colossus && recovery > 0 && Skill == Move.Furnace;
        public bool CanParry => Skill != Move.Charge && Skill != Move.Web && Skill != Move.Hatch &&
            Skill != Move.FireWheel && Skill != Move.Ritual;
        public string AvoidHint => Skill == Move.Web ? "离开蛛网 · 空格突进" : "向两侧闪避";
        public string Objective => Skill switch
        {
            Move.Hatch => "击破卵囊阻止孵化",
            Move.FireWheel => Rotating ? "火线扫过 · 靠近青环内" : "进入青环内躲避",
            Move.Ritual => "击破祭柱或出圈",
            _ => null
        };
        public string Title => Skill switch
        {
            Move.FireWheel => Dusk ? "逆旋火线" : "顺旋火线",
            Move.Ritual => "聚焰祭柱",
            Move.Cinderfall => "熔星陨雨",
            Move.Web => "缚足蛛网",
            Move.Pounce => pounceIndex<=1 ? "猎食飞扑" : pounceIndex==2 ? "追猎二扑" : "噬咬三扑",
            Move.Hatch => "卵群孵化",
            Move.Hammer => "铸铁重拳",
            Move.Charge => "破城冲锋",
            Move.Furnace => "熔炉震地",
            Move.Sweep => "横扫",
            Move.Quake => "震地",
            _ => "天火"
        };
        public Move Skill { get; private set; }
        public bool Enraged { get; private set; }
        public bool Winding => remaining > 0;
        public bool Exposed => recovery > 0 && (parried || CoreOpen || interrupted);
        public float Progress => Winding ? 1 - remaining / duration : 0;
        public bool GoldWindow => CanParry && Winding && remaining <= HeroController.ParryWindow;
        int lastPhase;
        // 所有特效只在首次生成首领时创建。和警示区共用半径与朝向。
        const float BurstTime=.36f;
        float burst, burstRadius;
        readonly Material countBright, countDodge;
        readonly Transform impact, slash, shards, comet;
        readonly MeshRenderer rim;
        public bool Performing => Casting || recovery>0 || ram>0;
        // 动作提前收势，在预警归零那一帧抵达接触姿态。判定仍由计时器独立结算。
        float Release => !Winding || Form != BossForm.Colossus ? 0 :
            Mathf.SmoothStep(0,1,1-remaining/(Skill == Move.Furnace ? .16f : .115f));
        public float WindPose => Rotating ? 1 : Form == BossForm.Colossus ? Mathf.Min(1,Progress*1.22f)*(1-Release) : Progress;
        public float FollowPower => ram > 0 ? 1 : Winding ? Release : FollowThrough;
        float FollowThrough => Mathf.SmoothStep(0,1,burst/BurstTime);
        // 完美格挡时上身被盾面弹开，再低头进入破绽。仅偏移模型，攻击范围不动。
        float Stagger => Mathf.Clamp01(recovery*4);
        public float Lean => Form == BossForm.Priest ? PriestLean :
            Form == BossForm.Matriarch ? SpiderLean :
            Form == BossForm.Colossus ? ForgeLean :
            Winding ? (Skill==Move.Meteor?-9:-18)*Progress :
            Exposed ? 13*Stagger-25*FollowThrough : (Skill==Move.Quake?21:10)*FollowThrough;
        public float Twist => Skill == Move.Hammer ? 33*WindPose - 34*FollowPower :
            Skill==Move.Sweep ? (Winding?-36*Progress:(Exposed?11:34)*FollowThrough) : 0;
        public Vector3 Motion => Winding && Skill == Move.Pounce ? Vector3.up*(4.65f*Leap*(1-Leap)) :
            Skill == Move.Hammer ? Vector3.forward * (.36f*FollowPower-.08f*WindPose) :
            Winding && Skill==Move.Quake ? Vector3.up*(.48f*Progress*Progress) :
            Exposed ? Vector3.back*(.09f*Stagger+.13f*FollowThrough) :
            Vector3.forward*(Skill==Move.Sweep?.18f*FollowThrough:0);

        Transform Flash(Transform parent,Mesh mesh,Material mat,float y)
        {
            var t=EmberForge.Root(parent,"Ember arc",Vector3.up*y);
            t.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
            var r=t.gameObject.AddComponent<MeshRenderer>();
            r.sharedMaterial=mat;
            r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows=false;
            return t;
        }

        void BuildBurst()
        {
            Flash(slash,arc,red,0);
            Flash(slash,arc,gold,.055f).localScale=Vector3.one*.953f;
            Flash(shards,ring,red,0);
            for(int i=0;i<14;i++)
            {
                var axis=EmberForge.Root(shards,"Splinter",Vector3.zero);
                axis.localRotation=Quaternion.Euler(0,i*360f/14,0);
                float size=i%2==0 ? 1 : .55f;
                var spike=EmberForge.Part(axis,0,-.04f,.76f,.075f*size,size,.05f,EmberForge.Rock,5);
                spike.localRotation=Quaternion.Euler(9,0,0);
                EmberForge.Part(axis,0,0,.78f,.036f*size,.68f*size,0,EmberForge.Fire,4)
                    .GetComponent<MeshRenderer>().sharedMaterial=i%2==0?gold:red;
            }
            EmberForge.Part(comet,0,0,0,.54f,.62f,0,EmberForge.Iron,7).localRotation=Quaternion.Euler(180,0,0);
            EmberForge.Part(comet,0,0,0,.57f,.42f,.58f,EmberForge.Fire,7).GetComponent<MeshRenderer>().sharedMaterial=red;
            EmberForge.Part(comet,0,.4f,0,.34f,1.56f,0,EmberForge.Fire,6).GetComponent<MeshRenderer>().sharedMaterial=gold;
            for(int i=0;i<5;i++)
            {
                float a=i*72*Mathf.Deg2Rad;
                EmberForge.Part(comet,.39f*Mathf.Sin(a),.12f,.39f*Mathf.Cos(a),.14f,
                    .75f+.29f*(i%3),0,EmberForge.Fire,4).GetComponent<MeshRenderer>().sharedMaterial=red;
            }
        }

        void FallingStar()
        {
            if(Skill!=Move.Meteor || remaining>.44f)return;
            if(!comet.gameObject.activeSelf)comet.gameObject.SetActive(true);
            float fall=remaining/.44f;
            comet.SetPositionAndRotation(center+Vector3.up*(.65f+6*fall*fall)-forward*(1.9f*fall),
                Quaternion.LookRotation(forward)*Quaternion.Euler(-18,360*fall,0));
        }

        void DrawBurst(float dt)
        {
            if(burst<=0)return;
            burst=Mathf.Max(0,burst-dt);
            if(burst<=0)
            {
                impact.gameObject.SetActive(false);
                if (drops>0) HideRain();
                return;
            }
            float u=1-burst/BurstTime;
            float spread=burstRadius*(1-.5f*(1-u)*(1-u));
            for(int i=1;i<drops;i++) embers[i].localScale=Vector3.one*spread;
            if(Skill==Move.Sweep || Skill==Move.Hammer)
            {
                slash.localPosition=Vector3.up*(.62f+.26f*(1-u));
                slash.localRotation=Quaternion.Euler(3,Mathf.Lerp(-28,28,u),-6);
                slash.localScale=new Vector3(spread,1,spread);
            }
            else
            {
                float rise=Mathf.Sin(Mathf.PI*Mathf.Pow(u,.7f));
                shards.localScale=new Vector3(spread,rise*(Skill==Move.Meteor?1.25f:.93f),spread);
            }
        }

        // 双首领允许追击与普攻，错开蓄力，给玩家时间松盾再防。
        bool AllyPreparing()
        {
            if(Trial)return false;
            var list=EnemyRegistry.Active;
            for(int i=0;i<list.Count;i++)
            {
                var other=list[i];
                if(other && other!=actor && !other.IsDead && other.Boss!=null && other.Boss.Performing)
                    return true;
            }
            return false;
        }
        public bool Trial { get; set; }

        readonly EnemyActor actor;
        readonly Transform root, field, timer, border, crown;
        readonly Material red, gold;
        readonly Mesh fan, circle, arc, ring;
        const float HalfAngle = 63;
        float duration, remaining, recovery, cooldown, radius;
        int sequence;
        bool parried, interrupted;
        Vector3 center, forward;

        public BossDuel(EnemyActor owner)
        {
            actor = owner;
            root = EmberForge.Root(owner.transform, "Boss telegraph", Vector3.zero);
            red = VisualBuilder.CreateUnlitMaterial(new Color32(255,72,31,255));
            gold = VisualBuilder.CreateUnlitMaterial(new Color32(255,219,89,255));
            fan = Sector(HalfAngle, 0);
            circle = Sector(180, 0);
            arc = Sector(HalfAngle, .962f);
            ring = Sector(180, .962f);
            field = Layer("Danger", .00f, new Color32(231,45,14,84));
            border = Layer("Edge", .014f, new Color32(255,82,26,255));
            timer = Layer("Countdown", .028f, new Color32(255,215,110,255));
            countBright = timer.GetComponent<MeshRenderer>().sharedMaterial;
            countDodge = VisualBuilder.CreateUnlitMaterial(new Color32(255,155,134,255));
            crown = EmberForge.Root(owner.transform,"Fury",Vector3.zero);
            for(int i=0;i<8;i++)
            {
                float a=i*45*Mathf.Deg2Rad;
                var spike=EmberForge.Part(crown,1.16f*Mathf.Sin(a),.14f,1.16f*Mathf.Cos(a),
                    .12f,i%2==0?.72f:.42f,0,EmberForge.Fire,5);
                spike.GetComponent<MeshRenderer>().sharedMaterial=red;
            }
            rim=border.GetComponent<MeshRenderer>();
            impact=EmberForge.Root(owner.transform,"Impact",Vector3.zero);
            slash=EmberForge.Root(impact,"Crescent",Vector3.zero);
            shards=EmberForge.Root(impact,"Rupture",Vector3.zero);
            comet=EmberForge.Root(owner.transform,"Falling ember",Vector3.zero);
            BuildBurst();
            Reset();
        }

        Transform Layer(string name,float y,Color color)
        {
            var t=EmberForge.Root(root,name,Vector3.up*y);
            t.gameObject.AddComponent<MeshFilter>();
            var r=t.gameObject.AddComponent<MeshRenderer>();
            r.sharedMaterial=VisualBuilder.CreateUnlitMaterial(color);
            r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows=false;
            r.sortingOrder=y==0?1:2;
            return t;
        }

        static Mesh Sector(float halfAngle,float inner)
        {
            const int count=64;
            var vertices=new Vector3[(count+1)*2];
            var indices=new int[count*6];
            for(int i=0;i<=count;i++)
            {
                float a=Mathf.Lerp(-halfAngle,halfAngle,i/(float)count)*Mathf.Deg2Rad;
                Vector3 d=new Vector3(Mathf.Sin(a),0,Mathf.Cos(a));
                int k=i*2;
                vertices[k]=d*inner; vertices[k+1]=d;
                if(i==count)break;
                int j=i*6;
                indices[j]=k;indices[j+1]=k+1;indices[j+2]=k+3;
                indices[j+3]=k;indices[j+4]=k+3;indices[j+5]=k+2;
            }
            var mesh=new Mesh{name="Strike zone",vertices=vertices,triangles=indices};
            mesh.RecalculateBounds();
            return mesh;
        }

        public void Dispose()
        {
            Object.Destroy(fan);Object.Destroy(circle);Object.Destroy(arc);Object.Destroy(ring);
            if (threads) Object.Destroy(threads);
            if (arrows) Object.Destroy(arrows);
            if (lane) Object.Destroy(lane);
            if (laneRim) Object.Destroy(laneRim);
        }

        public void Reset(BossForm form = BossForm.Lord, EnemySculpt model = null)
        {
            Form = form;
            lastPhase = 1;
            Skill = Move.Sweep;
            ram = travel = 0;
            struck = false;
            obstruction = null;
            if (core) core.gameObject.SetActive(false);
            if (form == BossForm.Colossus) PrepareColossus(model);
            ClearBrood();
            ClearPriest();
            if (form == BossForm.Priest) PreparePriest(model);
            if (form == BossForm.Matriarch) PrepareMatriarch();
            // 蛛后的阶段标记沿用蛛丝色，避免和扑击落点混淆。
            for(int i=0;i<crown.childCount;i++)
                crown.GetChild(i).GetComponent<MeshRenderer>().sharedMaterial=form==BossForm.Matriarch?silk:red;
            root.gameObject.SetActive(false);
            crown.gameObject.SetActive(false);
            impact.gameObject.SetActive(false);
            comet.gameObject.SetActive(false);
            burst=0;
            Enraged=Trial=parried=interrupted=false;
            remaining=recovery=0;
            cooldown=.55f;
            sequence=0;
        }

        Vector3 FreeGround(Vector3 desired,float size)
        {
            float bound=GameEconomy.Waves.Level.GroundSize*.5f-size;
            for(int i=0;i<13;i++)
            {
                var at=desired;
                if(i>0)at+=Quaternion.Euler(0,i*137.5f,0)*Vector3.forward*(.55f+.13f*i);
                at.x=Mathf.Clamp(at.x,-bound,bound);
                at.z=Mathf.Clamp(at.z,-bound,bound);
                at.y=0;
                if(!Physics.CheckSphere(at+Vector3.up*(size+.05f),size,
                    WorldGeometry.SolidMask, QueryTriggerInteraction.Ignore))return at;
            }
            return actor.transform.position;
        }

        void InterruptChannel(float staggerTime=1.52f)
        {
            GameEvents.RaiseEnemyImpact(EnemyFlash.Break,Skill==Move.Ritual?center:actor.transform.position,forward,1);
            interrupted=true;
            remaining=0;
            root.gameObject.SetActive(false);
            recovery=staggerTime;
            cooldown=recovery+.44f;
            GameEvents.RaiseCombatCue("guard",actor.transform.position+Vector3.up);
        }

        void FaceZone(Vector3 at, Vector3 heading, Mesh fill, Mesh edge, Vector3 scale)
        {
            root.SetPositionAndRotation(at + Vector3.up * .134f, Quaternion.LookRotation(heading));
            field.gameObject.SetActive(true);
            border.gameObject.SetActive(true);
            timer.gameObject.SetActive(true);
            if (wheel) wheel.gameObject.SetActive(false);
            if (silkWarning) silkWarning.gameObject.SetActive(Skill==Move.Web);
            field.GetComponent<MeshFilter>().sharedMesh = fill;
            timer.GetComponent<MeshFilter>().sharedMesh = border.GetComponent<MeshFilter>().sharedMesh = edge;
            root.localScale = scale;
            root.gameObject.SetActive(true);
            rim.sharedMaterial = red;
            if (directionMark) directionMark.gameObject.SetActive(Skill == Move.Charge);
            timer.GetComponent<MeshRenderer>().sharedMaterial = CanParry ? countBright : countDodge;
            timer.localScale = Vector3.one * .03f;
            GameEvents.RaiseHeroAbilityUsed("windup");
        }

        void Begin(HeroController hero, Move move)
        {
            Skill=move;
            Vector3 diff=hero.transform.position-actor.transform.position;
            diff.y=0;
            forward=diff.sqrMagnitude>.001f ? diff.normalized : actor.transform.forward;
            actor.transform.rotation=Quaternion.LookRotation(forward);
            center=move==Move.Meteor ? hero.transform.position : actor.transform.position;
            center.y=0;
            interrupted=parried=false;
            if (Form == BossForm.Colossus)
            {
                StartColossus(diff.magnitude);
                return;
            }
            if (Form == BossForm.Matriarch)
            {
                StartBrood(hero,diff.magnitude);
                return;
            }
            if (Form == BossForm.Priest)
            {
                StartPriest(hero);
                return;
            }
            radius=move==Move.Sweep ? 3.65f : move==Move.Quake ? 3.45f : 2.05f;
            duration=move==Move.Meteor ? 1.15f : move==Move.Quake ? 1.05f : .86f;
            if(Enraged)duration*=.88f;
            remaining=duration;
            bool sweep=move==Move.Sweep;
            FaceZone(center,forward,sweep?fan:circle,sweep?arc:ring,new Vector3(radius,1,radius));
        }

        public bool Threatens(Vector3 position)
        {
            if (interrupted || Skill == Move.Hatch) return false;
            var delta=position-center;
            delta.y=0;
            if (Skill == Move.FireWheel) return WheelHit(delta,forward);
            if (Skill == Move.Cinderfall)
            {
                for (int i=1;i<drops;i++)
                {
                    var other=position-points[i];
                    if (other.x*other.x+other.z*other.z<=radius*radius) return true;
                }
            }
            if (Skill == Move.Charge)
            {
                float z = Vector3.Dot(delta,forward);
                return z >= 0 && z <= radius && Mathf.Abs(delta.x*forward.z - delta.z*forward.x) <= HalfLane;
            }
            if(delta.sqrMagnitude>radius*radius)return false;
            return (Skill!=Move.Sweep && Skill!=Move.Hammer) || delta.sqrMagnitude<.001f ||
                Vector3.Dot(delta.normalized,forward)>=Mathf.Cos(HalfAngle*Mathf.Deg2Rad);
        }

        void Burst(Vector3 at, float reach)
        {
            // Use the resolved footprint, including a charge stopped early by a building.
            switch (Skill)
            {
                case Move.Hammer: GameEvents.RaiseEnemyImpact(EnemyFlash.Hammer,at,forward,reach); break;
                case Move.Charge: GameEvents.RaiseEnemyImpact(EnemyFlash.Crash,at,forward,reach); break;
                case Move.Furnace: GameEvents.RaiseEnemyImpact(EnemyFlash.Furnace,at,forward,reach); break;
                case Move.Pounce: GameEvents.RaiseEnemyImpact(EnemyFlash.Leap,at,forward,reach); break;
                case Move.Cinderfall: GameEvents.RaiseEnemyImpact(EnemyFlash.Meteor,at,forward,reach); break;
                case Move.Ritual: GameEvents.RaiseEnemyImpact(EnemyFlash.Pillar,at,forward,reach); break;
            }
            burstRadius = reach;
            impact.SetPositionAndRotation(at+Vector3.up*.15f,Quaternion.LookRotation(forward));
            bool sweep=Skill==Move.Sweep || Skill==Move.Hammer;
            slash.gameObject.SetActive(sweep);
            shards.gameObject.SetActive(!sweep);
            burst=BurstTime;
            DrawBurst(0);
            impact.gameObject.SetActive(true);
            GameEvents.RaiseHeroAbilityUsed("slam");
        }

        int Power(HeroController hero,float strength) =>
            DamageResolver.Resolve(actor.Config.AttackDamage,strength,
                0,1-hero.GetAuraAttackReduction(actor.transform.position),0);

        void Resolve(HeroController hero,float overdue)
        {
            root.gameObject.SetActive(false);
            remaining=0;
            recovery=Enraged?.42f:.6f;
            cooldown=recovery+(Enraged?.53f:.82f);
            comet.gameObject.SetActive(false);
            if (Skill == Move.Charge)
            {
                struck = false;
                ram = RamTime;
                recovery = 0;
                AdvanceRam(hero, overdue);
                return;
            }
            if (Form == BossForm.Matriarch && ResolveBrood(hero)) return;
            if (Form == BossForm.Priest && ResolvePriest(hero,overdue)) return;
            if (Skill == Move.Furnace)
            {
                recovery = 1.65f;
                cooldown = recovery + .48f;
                if (core) core.gameObject.SetActive(true);
            }
            Burst(center, radius);
            if(!hero || hero.IsDead || !Threatens(hero.transform.position))return;
            float power = Skill switch
            {
                Move.Quake => 1.45f, Move.Meteor => 1.2f,
                Move.Hammer => 1.08f, Move.Furnace => 1.35f, Move.Pounce => .91f,
                Move.Cinderfall => 1.16f,
                _ => 1
            };
            // 格挡引发的冲击波也能击杀首领并让它当帧回池。
            uint life = actor.SpawnVersion;
            bool blocked = hero.ReceiveTimedStrike(Power(hero,power),actor.transform.position,overdue);
            if (!blocked || actor.SpawnVersion != life || actor.IsDead) return;
            parried = true;
            pouncesLeft = 0;
            recovery = Mathf.Max(1.45f,recovery);
            cooldown = recovery + .5f;
        }

        // 返回 true 时由招式控制此帧，其他时间仍走普通追击、攻塔、推进逻辑。
        public bool Tick(HeroController hero,float dt)
        {
            DrawBurst(dt);
            if (WebActive)
            {
                webTime=Mathf.Max(0,webTime-dt);
                if (!WebActive) trap.gameObject.SetActive(false);
            }
            if(Phase > lastPhase)
            {
                lastPhase = Phase;
                Enraged=true;
                crown.gameObject.SetActive(true);
                sequence=0;
                GameEvents.RaiseHeroAbilityUsed("fury");
                GameEvents.RaiseSplashEffect(actor.transform.position,3);
            }
            if(Enraged)crown.Rotate(0,dt*(lastPhase == 3 ? 142 : 85),0);
            if(Rotating){TurnWheel(hero,dt);return true;}
            if(ram>0){AdvanceRam(hero,dt);return true;}
            if(Winding)
            {
                if ((Skill == Move.Hatch && !HasEggs()) || (Skill == Move.Ritual && !PillarUp))
                {
                    InterruptChannel();
                    return true;
                }
                bool wasGold=GoldWindow;
                remaining-=dt;
                // The windup can end between two rendered frames. Resolve at the scheduled contact.
                if(remaining<=0)Resolve(hero,-remaining);
                else
                {
                    if (Skill==Move.Pounce && !PositionLeap(Leap)) return true;
                    if (Skill==Move.Cinderfall) DrawRain();
                    FallingStar();
                    float fill = Mathf.Max(.03f,Progress);
                    timer.localScale=Skill==Move.Charge ? new Vector3(1,1,fill) : Vector3.one*fill;
                    if(!wasGold && GoldWindow)
                    {
                        rim.sharedMaterial=gold;
                        GameEvents.RaiseCombatCue("gold",center);
                    }
                }
                return true;
            }
            cooldown=Mathf.Max(0,cooldown-dt);
            if(recovery>0)
            {
                recovery=Mathf.Max(0,recovery-dt);
                if (CoreOpen && core)
                {
                    float pulse=1+.055f*Mathf.Sin(Time.time*17);
                    core.localScale=new Vector3(pulse,1,1);
                }
                if (recovery <= 0 && core) core.gameObject.SetActive(false);
                return true;
            }
            if(!hero || hero.IsDead)return false;
            float d=(hero.transform.position-actor.transform.position).sqrMagnitude;
            if (Form == BossForm.Priest) return NextPriest(hero,d,dt);
            if(cooldown>0)return false;
            if (Form == BossForm.Matriarch) return NextBrood(hero,d);
            if (Form == BossForm.Colossus)
            {
                if (d > actor.Config.AggroRadius * actor.Config.AggroRadius || AllyPreparing()) return false;
                Move strike = NextColossus(Mathf.Sqrt(d));
                // 远距离冲锋之后先追击，避免被远处的英雄反复引在原地。
                if (strike == Move.Charge && Skill == Move.Charge && sequence > 0 && d > 3.1f*3.1f)
                    return false;
                Begin(hero,strike);
                sequence++;
                return true;
            }
            Move next=Enraged && sequence%3==0 ? Move.Meteor :
                (sequence%2==0 ? Move.Sweep : Move.Quake);
            if(d>(next==Move.Meteor ? 81f : 2.7f*2.7f))return false;
            if(AllyPreparing())return false;
            Begin(hero,next);
            sequence++;
            return true;
        }
    }
}